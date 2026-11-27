// Driftwood GP audio - the real-time mixer (pure C#, no Unity API): music tracks rendered by the step sequencer (crossfade, tempo scale),
// engine voices and loop voices, music/sfx bus gains, the music reverb send and (optionally) the master comp -> limiter.
// Render() is meant to run inside OnAudioFilterRead; it never allocates and never blocks. The main thread talks to it through
// a single-producer command ring and volatile parameter fields. Everything here also runs offline (tests, WAV export).
using System;
using System.Threading;

namespace DriftwoodGP.Audio
{
    public sealed class MusicTrack
    {
        public readonly Synth Synth;
        public readonly SynthSink Sink;
        public Sequencer Seq;
        public Tune Tune;
        public bool InUse;
        // gain state (audio thread)
        public int Mode;                // 0 = fade in, 1 = hold, 2 = fade out
        public long Age;                // samples since start of the current mode
        public double Gain;
        public double FadeDecay;        // per-sample multiplier while fading out
        public long FadeLimit;          // samples after which a fading track is released
        public double Vol = 1.0;
        public readonly float[] Buf;

        public MusicTrack(int sampleRate, int maxBlock, int voices, uint seed)
        {
            Synth = new Synth(sampleRate, voices, seed);
            Sink = new SynthSink(Synth);
            Buf = new float[maxBlock];
        }
    }

    public sealed class AudioEngine
    {
        public const int MaxBlock = 1024;
        public const int MaxEngines = 16;
        public const int LoopsPerKind = 8;
        public const double MusicLeadIn = 0.06;     // web: sequencer starts 60 ms after playMusic

        public readonly int SampleRate;

        // ---- main-thread -> audio-thread parameters
        volatile float master = 0.8f, musicVol = 0.6f, sfxVol = 0.9f;
        volatile float tempoScale = 1f;
        volatile bool paused;
        volatile bool applyMaster;

        // ---- audio-thread state
        readonly MusicTrack[] tracks = new MusicTrack[3];
        MusicTrack current;
        readonly EngineVoice[] engines = new EngineVoice[MaxEngines];
        readonly LoopVoice[][] loops = new LoopVoice[4][];
        readonly float[] L = new float[MaxBlock], R = new float[MaxBlock], M = new float[MaxBlock];
        readonly float[] vL = new float[MaxBlock], vR = new float[MaxBlock];
        readonly Reverb reverb;
        readonly MasterChain masterChain;
        float gMaster, gMusic, gSfx;
        bool gInit;

        // ---- command ring (single producer = main thread, single consumer = audio thread)
        struct Cmd { public int Type; public Tune Tune; public Sequencer Seq; public float A; }
        const int CmdCap = 32;
        readonly Cmd[] cmds = new Cmd[CmdCap];
        int cmdHead, cmdTail;            // head written by producer, tail by consumer
        const int CmdPlay = 1, CmdStop = 2, CmdKill = 3;

        // ---- diagnostics (written by the audio thread, read anywhere)
        public volatile string CurrentMusicId;
        public volatile int Callbacks;
        public volatile float LastPeak;
        public volatile int MusicDropped;
        public volatile int PeakMusicVoices;
        /// <summary>number of tunes started so far (a same-id PlayMusic must not change it)</summary>
        public volatile int MusicStarts;
        /// <summary>music tracks currently sounding (2+ during a crossfade)</summary>
        public volatile int ActiveMusicTracks;

        public AudioEngine(int sampleRate, bool ownMasterChain = false)
        {
            SampleRate = sampleRate;
            for (int i = 0; i < tracks.Length; i++) tracks[i] = new MusicTrack(sampleRate, MaxBlock, 160, 1000u + (uint)i);
            for (int i = 0; i < engines.Length; i++) engines[i] = new EngineVoice(sampleRate, 7001u + (uint)i * 31u);
            for (int k = 0; k < 4; k++)
            {
                loops[k] = new LoopVoice[LoopsPerKind];
                for (int i = 0; i < LoopsPerKind; i++) loops[k][i] = new LoopVoice(sampleRate, (LoopKind)k, 9001u + (uint)(k * 17 + i * 5));
            }
            reverb = new Reverb(sampleRate);
            masterChain = new MasterChain(sampleRate);
            applyMaster = ownMasterChain;
        }

        // ------------------------------------------------------------------------------------------ main-thread API
        public float Master { get => master; }
        public float MusicVolume { get => musicVol; }
        public float SfxVolume { get => sfxVol; }
        public bool Paused { get => paused; set => paused = value; }
        /// <summary>true: this mixer applies the master comp/limiter itself (no listener hook available)</summary>
        public bool ApplyMasterChain { get => applyMaster; set => applyMaster = value; }
        public float TempoScale { get => tempoScale; }

        public void SetVolumes(float masterV, float musicV, float sfxV)
        {
            master = Dsp.Clamp01(Dsp.Num(masterV, master));
            musicVol = Dsp.Clamp01(Dsp.Num(musicV, musicVol));
            sfxVol = Dsp.Clamp01(Dsp.Num(sfxV, sfxVol));
        }

        public void SetTempoScale(float s) { tempoScale = Dsp.Clamp(Dsp.Num(s, 1f), 0.5f, 2f); }

        public bool PlayMusic(Tune tune) { tempoScale = 1f; return Push(CmdPlay, tune, 0f, new Sequencer(tune, 0.0)); }
        public bool StopMusic(float fadeSeconds) { return Push(CmdStop, null, Dsp.Clamp(Dsp.Num(fadeSeconds, 0.8f), 0.02f, 30f), null); }
        /// <summary>hard stop of every music track (used when the engine is reconfigured)</summary>
        public bool KillMusic() { return Push(CmdKill, null, 0f, null); }

        bool Push(int type, Tune tune, float a, Sequencer seq)
        {
            int head = Volatile.Read(ref cmdHead), tail = Volatile.Read(ref cmdTail);
            if (head - tail >= CmdCap) return false;
            cmds[head % CmdCap] = new Cmd { Type = type, Tune = tune, Seq = seq, A = a };
            Volatile.Write(ref cmdHead, head + 1);
            return true;
        }

        public EngineVoice AcquireEngine()
        {
            for (int i = 0; i < engines.Length; i++) if (engines[i].State == RtVoice.Free) { engines[i].Begin(); return engines[i]; }
            return null;
        }

        public LoopVoice AcquireLoop(LoopKind kind)
        {
            var arr = loops[(int)kind];
            for (int i = 0; i < arr.Length; i++) if (arr[i].State == RtVoice.Free) { arr[i].Begin(); return arr[i]; }
            return null;
        }

        public void StopVoices()
        {
            for (int i = 0; i < engines.Length; i++) if (engines[i].State == RtVoice.Active) engines[i].Stop();
            for (int k = 0; k < 4; k++) for (int i = 0; i < loops[k].Length; i++) if (loops[k][i].State == RtVoice.Active) loops[k][i].Stop();
        }

        public int ActiveEngines { get { int n = 0; for (int i = 0; i < engines.Length; i++) if (engines[i].State == RtVoice.Active) n++; return n; } }
        public int ActiveLoops { get { int n = 0; for (int k = 0; k < 4; k++) for (int i = 0; i < loops[k].Length; i++) if (loops[k][i].State == RtVoice.Active) n++; return n; } }

        // ------------------------------------------------------------------------------------------ audio thread
        void DrainCommands()
        {
            int tail = cmdTail, head = Volatile.Read(ref cmdHead);
            while (tail < head)
            {
                Cmd c = cmds[tail % CmdCap];
                tail++;
                switch (c.Type)
                {
                    case CmdPlay: StartTrack(c.Tune, c.Seq); break;
                    case CmdStop: FadeOut(current, c.A); current = null; CurrentMusicId = null; break;
                    case CmdKill:
                        for (int i = 0; i < tracks.Length; i++) { tracks[i].InUse = false; tracks[i].Synth.Clear(); }
                        current = null; CurrentMusicId = null;
                        break;
                }
            }
            Volatile.Write(ref cmdTail, tail);
        }

        void FadeOut(MusicTrack t, float seconds)
        {
            if (t == null) return;
            if (t.Seq != null) t.Seq.Active = false;
            t.Mode = 2; t.Age = 0;
            double tc = Math.Max(0.02, seconds / 4.0);
            t.FadeDecay = Math.Exp(-1.0 / (tc * SampleRate));
            t.FadeLimit = (long)((seconds + 1.5) * SampleRate);
        }

        void StartTrack(Tune tune, Sequencer seq)
        {
            if (tune == null || seq == null) return;
            if (current != null && current.Tune == tune) return;
            if (current != null) FadeOut(current, 1.0f);
            MusicTrack slot = null;
            for (int i = 0; i < tracks.Length; i++) if (!tracks[i].InUse) { slot = tracks[i]; break; }
            if (slot == null)
            {   // all busy fading: steal the one that has faded the longest
                long best = -1;
                for (int i = 0; i < tracks.Length; i++) if (tracks[i] != current && tracks[i].Age > best) { best = tracks[i].Age; slot = tracks[i]; }
            }
            slot.Synth.Clear();
            slot.Tune = tune;
            seq.Next = slot.Synth.Clock / (double)SampleRate + MusicLeadIn;     // the Sequencer was built on the main thread: no allocation here
            slot.Seq = seq;
            slot.Vol = tune.Vol;
            slot.Mode = 0; slot.Age = 0; slot.Gain = 0.0001; slot.InUse = true;
            current = slot;
            CurrentMusicId = tune.Id;
            MusicStarts++;
        }

        static float Peak(float[] a, int n) { float p = 0; for (int i = 0; i < n; i++) { float v = a[i] < 0 ? -a[i] : a[i]; if (v > p) p = v; } return p; }

        /// <summary>Overwrite L/R scratch with the next n frames of the mix (n &lt;= MaxBlock) and return them via outL/outR (valid until next call).</summary>
        public void Render(float[] outL, float[] outR, int offset, int n)
        {
            int done = 0;
            while (done < n)
            {
                int m = Math.Min(MaxBlock, n - done);
                RenderBlock(m);
                Array.Copy(L, 0, outL, offset + done, m);
                Array.Copy(R, 0, outR, offset + done, m);
                done += m;
            }
        }

        /// <summary>interleaved render for OnAudioFilterRead (any channel count)</summary>
        public void RenderInterleaved(float[] data, int frames, int channels)
        {
            int done = 0;
            while (done < frames)
            {
                int m = Math.Min(MaxBlock, frames - done);
                RenderBlock(m);
                int o = done * channels;
                if (channels == 1) for (int i = 0; i < m; i++) data[o + i] = 0.5f * (L[i] + R[i]);
                else
                    for (int i = 0; i < m; i++)
                    {
                        int p = o + i * channels;
                        data[p] = L[i]; data[p + 1] = R[i];
                        for (int c = 2; c < channels; c++) data[p + c] = 0f;
                    }
                done += m;
            }
        }

        public void ProcessMaster(float[] outL, float[] outR, int off, int n) { masterChain.Process(outL, outR, off, n); }

        readonly float[] mL = new float[MaxBlock], mR = new float[MaxBlock];
        /// <summary>master comp -> limiter on an interleaved buffer (used by the listener hook so every AudioSource goes through it)</summary>
        public void ProcessMasterInterleaved(float[] data, int frames, int channels)
        {
            if (channels < 1) return;
            int done = 0;
            while (done < frames)
            {
                int m = Math.Min(MaxBlock, frames - done);
                int o = done * channels;
                if (channels == 1) for (int i = 0; i < m; i++) { mL[i] = data[o + i]; mR[i] = mL[i]; }
                else for (int i = 0; i < m; i++) { mL[i] = data[o + i * channels]; mR[i] = data[o + i * channels + 1]; }
                masterChain.Process(mL, mR, 0, m);
                if (channels == 1) for (int i = 0; i < m; i++) data[o + i] = 0.5f * (mL[i] + mR[i]);
                else for (int i = 0; i < m; i++) { data[o + i * channels] = mL[i]; data[o + i * channels + 1] = mR[i]; }
                done += m;
            }
        }

        public string CurrentMusic => CurrentMusicId;

        void RenderBlock(int n)
        {
            Callbacks++;
            Array.Clear(L, 0, n); Array.Clear(R, 0, n);
            DrainCommands();
            if (paused) { LastPeak = 0f; return; }

            // smoothed bus gains (tc 40 ms like applyVolumes)
            float tM = master, tMu = musicVol, tS = sfxVol;
            if (!gInit) { gMaster = tM; gMusic = tMu; gSfx = tS; gInit = true; }
            float a = (float)(1.0 - Math.Exp(-n / (SampleRate * 0.04)));
            float mStart = gMaster, muStart = gMusic, sStart = gSfx;
            gMaster += (tM - gMaster) * a; gMusic += (tMu - gMusic) * a; gSfx += (tS - gSfx) * a;
            float inv = 1f / n;

            // ---- music tracks -> mono bus M
            Array.Clear(M, 0, n);
            bool anyMusic = false;
            if (current != null) current.Seq.ScaleV = tempoScale;
            int voices = 0;
            for (int ti = 0; ti < tracks.Length; ti++)
            {
                MusicTrack t = tracks[ti];
                if (!t.InUse) continue;
                anyMusic = true;
                Array.Clear(t.Buf, 0, n);
                t.Seq.Advance(t.Sink, (t.Synth.Clock + n) / (double)SampleRate);
                t.Synth.Render(t.Buf, 0, n);
                voices += t.Synth.ActiveCount;
                MusicDropped = t.Synth.Dropped;
                double g = t.Gain;
                if (t.Mode == 0)
                {
                    long fadeLen = (long)(0.8 * SampleRate);
                    for (int i = 0; i < n; i++)
                    {
                        long age = t.Age + i;
                        double fr = age >= fadeLen ? 1.0 : (double)age / fadeLen;
                        g = 0.0001 + (t.Vol - 0.0001) * fr;
                        M[i] += t.Buf[i] * (float)g;
                    }
                    t.Age += n;
                    if (t.Age >= fadeLen) { t.Mode = 1; t.Age = 0; g = t.Vol; }
                }
                else if (t.Mode == 1)
                {
                    g = t.Vol;
                    float gf = (float)g;
                    for (int i = 0; i < n; i++) M[i] += t.Buf[i] * gf;
                }
                else
                {
                    for (int i = 0; i < n; i++) { M[i] += t.Buf[i] * (float)g; g *= t.FadeDecay; }
                    t.Age += n;
                    if (t.Age > t.FadeLimit) { t.InUse = false; t.Synth.Clear(); }
                }
                t.Gain = g;
            }
            if (voices > PeakMusicVoices) PeakMusicVoices = voices;
            int tracksOn = 0; for (int ti = 0; ti < tracks.Length; ti++) if (tracks[ti].InUse) tracksOn++;
            ActiveMusicTracks = tracksOn;

            // ---- dry music + reverb send (send is post music-bus gain, return 0.5 -> master)
            if (anyMusic)
            {
                for (int i = 0; i < n; i++)
                {
                    float f = (float)i * inv;
                    float g = muStart + (gMusic - muStart) * f;
                    float x = M[i] * g;
                    L[i] = x; R[i] = x; M[i] = x * 0.2f;
                }
                reverb.Process(M, 0, L, R, 0, n);
            }
            else
            {   // keep the reverb tail ringing out
                Array.Clear(M, 0, n);
                reverb.Process(M, 0, L, R, 0, n);
            }

            // ---- engines + loops -> sfx bus
            Array.Clear(vL, 0, n); Array.Clear(vR, 0, n);
            for (int i = 0; i < engines.Length; i++) if (engines[i].State != RtVoice.Free) engines[i].Render(vL, vR, 0, n);
            for (int k = 0; k < 4; k++) for (int i = 0; i < loops[k].Length; i++) if (loops[k][i].State != RtVoice.Free) loops[k][i].Render(vL, vR, 0, n);
            for (int i = 0; i < n; i++)
            {
                float f = (float)i * inv;
                float g = sStart + (gSfx - sStart) * f;
                L[i] += vL[i] * g; R[i] += vR[i] * g;
            }

            // ---- master gain (+ own comp/limiter when no listener hook is available)
            for (int i = 0; i < n; i++)
            {
                float f = (float)i * inv;
                float g = mStart + (gMaster - mStart) * f;
                L[i] *= g; R[i] *= g;
            }
            if (applyMaster) masterChain.Process(L, R, 0, n);
            float pk = Math.Max(Peak(L, n), Peak(R, n));
            LastPeak = pk;
        }
    }
}
