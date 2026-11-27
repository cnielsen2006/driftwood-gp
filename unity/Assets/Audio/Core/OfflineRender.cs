// Driftwood GP audio - offline renders of every sound through the same bus structure as the web test bench (tools/audiotest.html):
//   tune  : synth -> tune.vol -> music bus (0.6) -> [dry + reverb send 0.2] -> master (0.8) -> comp -> limiter
//   sfx   : voice (x trim x volume) -> sfx bus (0.9) -> [dry + reverb send 0.1] -> master (0.8) -> comp -> limiter
// Pure C#, any thread. Used by the EditMode tests, the WAV exporter and the runtime sfx cache.
using System;

namespace DriftwoodGP.Audio
{
    public sealed class Stereo
    {
        public float[] L, R;
        public int Rate;
        public int Length => L.Length;
        public Stereo(int n, int rate) { L = new float[n]; R = new float[n]; Rate = rate; }
        public double Seconds => L.Length / (double)Rate;
    }

    public struct Level
    {
        public float Peak, Rms, RmsDb;
        public double AudibleSeconds;
    }

    public static class OfflineRender
    {
        public const float DefaultMaster = 0.8f, DefaultMusic = 0.6f, DefaultSfx = 0.9f;
        const int Block = 2048;

        // ------------------------------------------------------------------------------------------ music
        /// <summary>Raw mono output of the synth for the first `bars` bars (no bus gain, no master) plus a 2 s tail. Steps run from 0.02 s like the web renderTune.</summary>
        public static float[] TuneMono(Tune tune, int sr, int bars, double tempo, out double seconds)
        {
            double sd = tune.StepSeconds / tempo;
            seconds = bars * tune.Spb * sd;
            int n = (int)Math.Ceiling((seconds + 2.0) * sr);
            var synth = new Synth(sr, 192, 777u);
            var sink = new SynthSink(synth);
            var seq = new Sequencer(tune, 0.02) { Scale = tempo };
            long lastStep = (long)bars * tune.Spb;
            var buf = new float[n];
            int pos = 0;
            while (pos < n)
            {
                int m = Math.Min(Block, n - pos);
                double until = (synth.Clock + m) / (double)sr;
                while (seq.Step < lastStep && seq.Due(until)) seq.StepOnce(sink);   // only the requested number of bars
                synth.Render(buf, pos, m);
                pos += m;
            }
            return buf;
        }

        /// <summary>The tune as heard through the default volume chain.</summary>
        public static Stereo Tune(Tune tune, int sr, int bars = 16, double tempo = 1.0, bool master = true, float masterVol = DefaultMaster, float musicVol = DefaultMusic)
        {
            float[] m = TuneMono(tune, sr, bars, tempo, out _);
            int n = m.Length;
            var o = new Stereo(n, sr);
            var send = new float[n];
            float g = (float)(tune.Vol * musicVol);
            for (int i = 0; i < n; i++) { float x = m[i] * g; o.L[i] = x; o.R[i] = x; send[i] = x * 0.2f; }
            new Reverb(sr).Process(send, 0, o.L, o.R, 0, n);
            Finish(o, masterVol, master);
            return o;
        }

        static void Finish(Stereo o, float masterVol, bool master)
        {
            for (int i = 0; i < o.Length; i++) { o.L[i] *= masterVol; o.R[i] *= masterVol; }
            if (master) new MasterChain(o.Rate).Process(o.L, o.R, 0, o.Length);
        }

        // ------------------------------------------------------------------------------------------ sfx
        /// <summary>Render a one-shot until every chain has finished (max maxSeconds). Output is the raw recipe sum (no trim).</summary>
        public static float[] SfxRaw(string name, int sr, double rate = 1.0, double maxSeconds = 6.0, double startAt = 0.0)
        {
            if (!SfxRecipes.Table.TryGetValue(name, out var recipe)) return null;
            var synth = new Synth(sr, 96, 4242u);
            recipe(synth, startAt, rate);
            int cap = (int)((maxSeconds + startAt) * sr);
            var list = new float[cap];
            int pos = 0;
            while (pos < cap && !synth.Idle)
            {
                int m = Math.Min(Block, cap - pos);
                synth.Render(list, pos, m);
                pos += m;
            }
            var res = new float[pos];
            Array.Copy(list, res, pos);
            return res;
        }

        /// <summary>Clip data for runtime playback: mono, trim applied and x2 headroom (AudioSource volume = bus gain x volume / 2).</summary>
        public static float[] SfxClipData(string name, int sr)
        {
            float[] raw = SfxRaw(name, sr, 1.0);
            if (raw == null) return null;
            float trim = SfxRecipes.Trim.TryGetValue(name, out float t) ? t : 1f;
            int tail = (int)(0.02 * sr);
            var res = new float[raw.Length + tail];
            float k = trim * 2f;
            for (int i = 0; i < raw.Length; i++) res[i] = raw[i] * k;
            // 3 ms fade at the very end so a truncated tail can never click
            int fade = Math.Min(res.Length, (int)(0.004 * sr));
            for (int i = 0; i < fade; i++) res[res.Length - 1 - i] *= (float)i / fade;
            return res;
        }

        /// <summary>
        /// The sfx as heard through the web chain: trim, sfx bus, reverb send, master comp/limiter. It is played leadIn seconds into the stream
        /// (live behaviour: Chrome's compressor attenuates anything that starts within ~50 ms of context creation, which is what the web
        /// audiotest measures; pass leadIn = 0 to reproduce that cold-start number) and the lead-in is cropped from the result.
        /// </summary>
        public static Stereo Sfx(string name, int sr, double rate = 1.0, float volume = 1f, double seconds = 3.0, bool master = true,
            float masterVol = DefaultMaster, float sfxVol = DefaultSfx, double leadIn = 0.5)
        {
            double at = leadIn + 0.01;
            float[] raw = SfxRaw(name, sr, rate, seconds, at);
            if (raw == null) return null;
            int lead = (int)(leadIn * sr);
            int n = (int)Math.Ceiling((seconds + leadIn) * sr);
            var o = new Stereo(n, sr);
            var send = new float[n];
            float trim = SfxRecipes.Trim.TryGetValue(name, out float t) ? t : 1f;
            float g = Dsp.Clamp(volume, 0f, 2f) * trim * sfxVol;
            for (int i = 0; i < n && i < raw.Length; i++) { float x = raw[i] * g; o.L[i] = x; o.R[i] = x; send[i] = x * 0.1f; }
            new Reverb(sr).Process(send, 0, o.L, o.R, 0, n);
            Finish(o, masterVol, master);
            if (lead == 0) return o;
            var c = new Stereo(n - lead, sr);
            Array.Copy(o.L, lead, c.L, 0, c.Length);
            Array.Copy(o.R, lead, c.R, 0, c.Length);
            return c;
        }

        // ------------------------------------------------------------------------------------------ engine / loops
        /// <summary>Engine for `seconds`; the param callback is invoked at 60 Hz with the time and returns (rpm, load).</summary>
        public static Stereo Engine(int sr, double seconds, Func<double, (float rpm, float load)> param, double stopAt = 2.1, bool master = true,
            float volume = 1f, float pan = 0f)
        {
            int n = (int)Math.Ceiling(seconds * sr);
            var o = new Stereo(n, sr);
            var v = new EngineVoice(sr, 99u);
            v.Begin();
            Drive(v, o, sr, n, stopAt, t => { var p = param(t); v.SetParams(p.rpm, p.load, volume, pan); }, v.Stop);
            ApplySfxBus(o, master);
            return o;
        }

        public static Stereo EngineConst(int sr, float rpm, float load, double seconds = 2.4) => Engine(sr, seconds, t => (rpm, load));

        /// <summary>the sweep used by tools/audiotest.html levelEngine()</summary>
        public static Stereo EngineSweep(int sr) => Engine(sr, 2.6, t => { double ph = Math.Min(1.0, t / 2.0); return ((float)Math.Min(1.0, ph * 1.4), ph > 0.5 ? 1f : 0.2f); });

        public static Stereo Loop(int sr, LoopKind kind, float rate = 1f, double seconds = 2.4, bool master = true)
        {
            int n = (int)Math.Ceiling(seconds * sr);
            var o = new Stereo(n, sr);
            var v = new LoopVoice(sr, kind, 55u + (uint)kind);
            v.Begin();
            Drive(v, o, sr, n, 2.1, t => v.SetParams(1f, 0f, rate), v.Stop);
            ApplySfxBus(o, master);
            return o;
        }

        static void Drive(RtVoice v, Stereo o, int sr, int n, double stopAt, Action<double> update, Action stop)
        {
            int pos = 0, step = Math.Max(1, sr / 60);
            bool stopped = false;
            double t = 0.01;
            while (pos < n)
            {
                if (!stopped && pos / (double)sr >= stopAt) { stop(); stopped = true; }
                update(pos / (double)sr);
                int m = Math.Min(step, n - pos);
                v.Render(o.L, o.R, pos, m);
                pos += m;
                t += 1.0 / 60;
            }
        }

        static void ApplySfxBus(Stereo o, bool master)
        {
            for (int i = 0; i < o.Length; i++) { o.L[i] *= DefaultSfx; o.R[i] *= DefaultSfx; }
            Finish(o, DefaultMaster, master);
        }

        // ------------------------------------------------------------------------------------------ analysis
        public static Level Measure(Stereo s, int from = 0, int to = -1)
        {
            if (to < 0 || to > s.Length) to = s.Length;
            double sum = 0; float peak = 0; int last = 0;
            for (int i = from; i < to; i++)
            {
                float a = Math.Abs(s.L[i]), b = Math.Abs(s.R[i]);
                if (a > peak) peak = a; if (b > peak) peak = b;
                sum += s.L[i] * (double)s.L[i] + s.R[i] * (double)s.R[i];
                if (a > 0.01f || b > 0.01f) last = i + 1;   // "audible until" = last sample above -40 dBFS (same threshold as tools/lib/audioanalysis.mjs)
            }
            double rms = Math.Sqrt(sum / Math.Max(1, 2 * (to - from)));
            return new Level { Peak = peak, Rms = (float)rms, RmsDb = rms > 1e-9 ? (float)(20 * Math.Log10(rms)) : -180f, AudibleSeconds = last / (double)s.Rate };
        }

        public static bool AllFinite(Stereo s)
        {
            for (int i = 0; i < s.Length; i++) if (!Dsp.IsFinite(s.L[i]) || !Dsp.IsFinite(s.R[i])) return false;
            return true;
        }
    }
}
