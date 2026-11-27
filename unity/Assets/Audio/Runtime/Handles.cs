// Driftwood GP audio - handles returned by GameAudio.CreateEngine / CreateLoop (mirror of the web { update, stop } objects).
// A handle whose voice could not be allocated (audio not initialised, unknown name, no free slot) is a harmless no-op.
using System;

namespace DriftwoodGP.Audio
{
    public sealed class EngineHandle
    {
        EngineVoice voice;
        readonly GameAudio owner;
        readonly int generation;

        internal EngineHandle(GameAudio owner, EngineVoice voice, int generation) { this.owner = owner; this.voice = voice; this.generation = generation; }

        public bool IsActive => voice != null && owner != null && owner.Generation == generation && voice.State == RtVoice.Active;

        /// <summary>rpm and load are 0..1 (like the web engine); volume 0..2 and pan -1..1 are optional. Call every frame; smoothing is on the audio thread.</summary>
        public void Update(float rpm, float load, float volume = 1f, float pan = 0f)
        {
            try { var v = voice; if (v != null && owner.Generation == generation) v.SetParams(rpm, load, volume, pan); }
            catch (Exception e) { owner?.ReportError(e); }
        }

        public void Stop()
        {
            try { var v = voice; voice = null; if (v != null && owner.Generation == generation) v.Stop(); }
            catch (Exception e) { owner?.ReportError(e); }
        }
    }

    public sealed class LoopHandle
    {
        LoopVoice voice;
        readonly GameAudio owner;
        readonly int generation;

        internal LoopHandle(GameAudio owner, LoopVoice voice, int generation) { this.owner = owner; this.voice = voice; this.generation = generation; }

        public bool IsActive => voice != null && owner != null && owner.Generation == generation && voice.State == RtVoice.Active;

        /// <summary>volume 0..2 (loops are silent until the first Update), pan -1..1, rate 0.25..4 (shifts the loop's filters like the web version)</summary>
        public void Update(float volume = 1f, float pan = 0f, float rate = 1f)
        {
            try { var v = voice; if (v != null && owner.Generation == generation) v.SetParams(volume, pan, rate); }
            catch (Exception e) { owner?.ReportError(e); }
        }

        public void Stop()
        {
            try { var v = voice; voice = null; if (v != null && owner.Generation == generation) v.Stop(); }
            catch (Exception e) { owner?.ReportError(e); }
        }
    }

    /// <summary>snapshot returned by GameAudio.DebugState()</summary>
    public sealed class AudioDebugState
    {
        public bool Initialized;
        /// <summary>"none" (before Init), "running", "paused" or "error"</summary>
        public string ContextState = "none";
        public int ActiveVoices;       // sfx AudioSources currently playing
        public int Engines;
        public int Loops;
        public string Music;           // current tune id or null
        public float TempoScale = 1f;
        public bool Muted;
        public float MasterGain;
        public double Time;            // seconds since Init (real time)
        public int SampleRate;
        public int DspBufferSize;
        public bool MasterHooked;      // master comp/limiter runs on the AudioListener (covers sfx too)
        public int MasterHookCalls;    // OnAudioFilterRead blocks the listener hook has processed
        public int SfxClipsReady;
        public int MusicVoices;        // peak simultaneous synth voices on the music tracks
        public int MusicDropped;       // voices dropped because a track's pool was full (should stay 0)
        public int AudioCallbacks;     // OnAudioFilterRead blocks rendered so far
        public float LastPeak;
    }
}
