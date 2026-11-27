// Driftwood GP audio - public facade. A faithful port of the web contract in src/core/audio.js:
//
//   GameAudio.Instance.Init()                          create the audio host (idempotent; safe to call from anywhere in play mode)
//   SetVolumes(master, music, sfx)                     each 0..1
//   PlayMusic(id)                                      ids: GameAudio.MusicIds. Crossfades from whatever is playing. Same id = no-op.
//   StopMusic(fade = 0.8f)
//   Sfx(name, volume = 1, pan = 0, rate = 1)           one-shot; names: GameAudio.SfxNames
//   CreateEngine() -> EngineHandle  { Update(rpm, load, volume = 1, pan = 0), Stop() }     rpm/load are 0..1
//   CreateLoop(name) -> LoopHandle  { Update(volume = 1, pan = 0, rate = 1), Stop() }       names: GameAudio.LoopNames
//   SetPaused(bool)                                    pauses everything including the music
//   StopAll()                                          stops engines, loops and sfx (not the music)
//   SetMusicTempoScale(scale)                          speed the current tune (1.12 on the final lap); reset to 1 when another tune starts
//   DebugState()                                       snapshot for logs / tests
//
// Everything is safe to call before Init(), with unknown names (warns once) and from any state: nothing here throws.
// Engines and loops are silent until their first Update(). A "-mute" command line argument forces the master volume to 0.
// Architecture: see AudioEngine (real-time mixer on the audio thread), SfxBank (cached sfx clips), AudioHost (Unity glue).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Audio
{
    public sealed class GameAudio
    {
        public static readonly string[] MusicIds = GameAudioNames.MusicIds;
        public static readonly string[] SfxNames = GameAudioNames.SfxNames;
        public static readonly string[] LoopNames = GameAudioNames.LoopNames;

        public static GameAudio Instance { get; private set; } = new GameAudio();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = new GameAudio(); }   // domain reload may be disabled in the editor

        AudioEngine engine;
        AudioHost host;
        SfxBank bank;
        bool initialized;
        float master = 0.8f, music = 0.6f, sfx = 0.9f;
        bool paused;
        string musicId;
        readonly bool muted;
        double initTime;
        int generation;
        bool errorLogged;
        readonly HashSet<string> warned = new HashSet<string>();

        /// <summary>incremented whenever the mixer is rebuilt; older handles become inert</summary>
        internal int Generation => generation;

        /// <summary>the real-time mixer (null before Init). Exposed for tools and tests.</summary>
        public AudioEngine Engine => engine;

        public GameAudio()
        {
            try { foreach (string a in Environment.GetCommandLineArgs()) if (a == "-mute" || a == "--mute") muted = true; }
            catch (Exception) { /* ignore */ }
        }

        // ------------------------------------------------------------------------------------------ lifecycle
        /// <summary>Create the mixer, the sfx cache and the host GameObject. Idempotent. Does nothing outside play mode.</summary>
        public void Init()
        {
            try
            {
                if (host != null) { host.SetPaused(paused); return; }     // already running
                if (!Application.isPlaying) return;
                int sr = Mathf.Max(8000, AudioSettings.outputSampleRate);
                BuildEngine(sr);
                bank = new SfxBank(SfxNames, sr);
                var go = new GameObject("DriftwoodGP.Audio");
                UnityEngine.Object.DontDestroyOnLoad(go);
                host = go.AddComponent<AudioHost>();
                host.Setup(this, engine, bank);
                ApplyVolumes();
                bank.StartBackgroundRender();
                initialized = true;
                initTime = Time.realtimeSinceStartupAsDouble;
            }
            catch (Exception e) { ReportError(e); }
        }

        /// <summary>
        /// Create only the real-time mixer, without any GameObject or AudioSource (EditMode tests, offline tools). Sfx are not played in this mode;
        /// music, engines and loops can be rendered by pulling Engine.Render(...).
        /// </summary>
        public void InitHeadless(int sampleRate = 48000)
        {
            try { BuildEngine(sampleRate); initialized = true; initTime = 0; ApplyVolumes(); }
            catch (Exception e) { ReportError(e); }
        }

        void BuildEngine(int sampleRate)
        {
            generation++;
            engine = new AudioEngine(sampleRate, ownMasterChain: true);
            engine.Paused = paused;
        }

        void ApplyVolumes()
        {
            float m = muted ? 0f : master;
            if (engine != null) engine.SetVolumes(m, music, sfx);
            if (host != null) host.SetBus(m * sfx);
        }

        internal void HostDestroyed(AudioHost h)
        {
            if (host == h) { host = null; if (engine != null && Application.isPlaying) { /* scene teardown / quit: nothing to do */ } }
        }

        internal void OnAudioConfigurationChanged(bool deviceWasChanged)
        {
            try
            {
                if (engine == null || host == null) return;
                int sr = Mathf.Max(8000, AudioSettings.outputSampleRate);
                if (sr == engine.SampleRate) { host.SetEngine(engine); return; }
                // the output rate changed (e.g. headphones plugged in): rebuild the mixer at the new rate and resume the music
                string resume = musicId; float tempo = engine.TempoScale;
                BuildEngine(sr);
                host.SetEngine(engine);
                host.RefreshHookEngine();
                ApplyVolumes();
                musicId = null;
                if (resume != null) { PlayMusic(resume); SetMusicTempoScale(tempo); }
            }
            catch (Exception e) { ReportError(e); }
        }

        internal void ReportError(Exception e)
        {
            if (errorLogged) return;
            errorLogged = true;
            try { Debug.LogWarning("[audio] error (ignored): " + e.GetType().Name + ": " + e.Message); } catch (Exception) { /* ignore */ }
        }

        void WarnOnce(string kind, string name)
        {
            string k = kind + ":" + name;
            if (!warned.Add(k)) return;
            try { Debug.LogWarning("[audio] unknown " + kind + " \"" + name + "\" ignored"); } catch (Exception) { /* ignore */ }
        }

        // ------------------------------------------------------------------------------------------ contract
        public void SetVolumes(float master, float music, float sfx)
        {
            try
            {
                if (Dsp.IsFinite(master)) this.master = Mathf.Clamp01(master);
                if (Dsp.IsFinite(music)) this.music = Mathf.Clamp01(music);
                if (Dsp.IsFinite(sfx)) this.sfx = Mathf.Clamp01(sfx);
                ApplyVolumes();
            }
            catch (Exception e) { ReportError(e); }
        }

        public void PlayMusic(string id)
        {
            try
            {
                Tune tune = FindTune(id);
                if (tune == null) { WarnOnce("music id", id); return; }
                if (engine == null) return;
                if (musicId == id) return;
                if (engine.PlayMusic(tune)) musicId = id;
            }
            catch (Exception e) { ReportError(e); }
        }

        static Tune FindTune(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < TuneData.All.Length; i++) if (TuneData.All[i].Id == id && Array.IndexOf(MusicIds, id) >= 0) return TuneData.All[i];
            return null;
        }

        public void StopMusic(float fade = 0.8f)
        {
            try { if (engine == null || musicId == null) return; engine.StopMusic(fade); musicId = null; }
            catch (Exception e) { ReportError(e); }
        }

        /// <summary>optional: speed the current tune. 1 = normal, 1.12 = final lap. Reset to 1 whenever a different tune starts.</summary>
        public void SetMusicTempoScale(float scale)
        {
            try { if (engine != null) engine.SetTempoScale(scale); }
            catch (Exception e) { ReportError(e); }
        }

        public void Sfx(string name, float volume = 1f, float pan = 0f, float rate = 1f)
        {
            try
            {
                int idx = name == null ? -1 : Array.IndexOf(SfxNames, name);
                if (idx < 0) { WarnOnce("sfx", name); return; }
                if (host == null || paused) return;
                host.PlaySfx(idx, volume, pan, rate);
            }
            catch (Exception e) { ReportError(e); }
        }

        public EngineHandle CreateEngine()
        {
            try
            {
                if (engine == null) return new EngineHandle(this, null, generation);
                return new EngineHandle(this, engine.AcquireEngine(), generation);
            }
            catch (Exception e) { ReportError(e); return new EngineHandle(this, null, generation); }
        }

        public LoopHandle CreateLoop(string name)
        {
            try
            {
                int k = name == null ? -1 : Array.IndexOf(LoopNames, name);
                if (k < 0) { WarnOnce("loop", name); return new LoopHandle(this, null, generation); }
                if (engine == null) return new LoopHandle(this, null, generation);
                return new LoopHandle(this, engine.AcquireLoop((LoopKind)k), generation);
            }
            catch (Exception e) { ReportError(e); return new LoopHandle(this, null, generation); }
        }

        public void SetPaused(bool pause)
        {
            try
            {
                paused = pause;
                if (engine != null) engine.Paused = pause;
                if (host != null) host.SetPaused(pause);
            }
            catch (Exception e) { ReportError(e); }
        }

        public void StopAll()
        {
            try
            {
                if (engine != null) engine.StopVoices();
                if (host != null) host.StopAllSfx();
            }
            catch (Exception e) { ReportError(e); }
        }

        public AudioDebugState DebugState()
        {
            var s = new AudioDebugState();
            try
            {
                s.Initialized = initialized;
                s.Muted = muted;
                s.MasterGain = muted ? 0f : master;
                if (engine != null)
                {
                    s.ContextState = paused ? "paused" : "running";
                    s.Engines = engine.ActiveEngines; s.Loops = engine.ActiveLoops;
                    s.Music = musicId; s.TempoScale = engine.TempoScale; s.SampleRate = engine.SampleRate;
                    s.MusicVoices = engine.PeakMusicVoices; s.MusicDropped = engine.MusicDropped; s.AudioCallbacks = engine.Callbacks; s.LastPeak = engine.LastPeak;
                }
                if (host != null)
                {
                    s.ActiveVoices = host.ActiveSfx; s.MasterHooked = host.HookActive; s.MasterHookCalls = host.HookCalls; s.SfxClipsReady = host.SfxClipsReady;
                    s.Time = Time.realtimeSinceStartupAsDouble - initTime;
                }
                if (Application.isPlaying) { try { AudioSettings.GetDSPBufferSize(out int len, out int _); s.DspBufferSize = len; } catch (Exception) { /* ignore */ } }
            }
            catch (Exception e) { ReportError(e); s.ContextState = "error"; }
            return s;
        }
    }
}
