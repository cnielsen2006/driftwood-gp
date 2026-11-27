// Driftwood GP audio - the MonoBehaviour host GameAudio creates on demand (DontDestroyOnLoad). It owns
//   * a dummy looping AudioSource whose OnAudioFilterRead pulls the real-time mix (music tracks, engines, loops) from AudioEngine,
//   * the pool of AudioSources that play the cached sfx clips (max 24 voices, 40 ms same-name gate, pitch = rate, pan = panStereo),
//   * the master comp/limiter hook that rides on the scene's AudioListener so *everything* (sfx included) passes through it.
using System;
using UnityEngine;

namespace DriftwoodGP.Audio
{
    /// <summary>the web mixer's master comp -> limiter, applied to the final mix of the AudioListener it is attached to</summary>
    [AddComponentMenu("")]
    internal sealed class ListenerMasterHook : MonoBehaviour
    {
        [System.NonSerialized] public AudioEngine Engine;
        [System.NonSerialized] public int Calls;
        void OnAudioFilterRead(float[] data, int channels)
        {
            var e = Engine;
            if (e == null || channels < 1) return;
            try { e.ProcessMasterInterleaved(data, data.Length / channels, channels); Calls++; }
            catch (Exception) { Engine = null; }      // never spam the log from the audio thread; the host notices in Update()
        }
    }

    [AddComponentMenu("")]
    internal sealed class AudioHost : MonoBehaviour
    {
        public const int MaxVoices = 24;
        public const double SameSfxGap = 0.04;

        GameAudio owner;
        volatile AudioEngine engine;
        SfxBank bank;
        AudioSource dummy;
        AudioClip dummyClip;

        AudioSource[] pool;
        float[] volScale, fadeMul;
        double[] startTime, lastPlayed;
        bool[] active, fading;
        float busTarget, busCur = -1f;
        bool paused;
        double nextListenerCheck;
        ListenerMasterHook hook;
        AudioListener hookListener;
        GameObject fallback;

        public int ActiveSfx { get { int n = 0; if (active != null) for (int i = 0; i < active.Length; i++) if (active[i]) n++; return n; } }
        public bool MasterHooked => hook != null;
        public int SfxClipsReady => bank != null ? bank.Ready : 0;
        public int HookCalls => hook != null ? hook.Calls : 0;

        public void Setup(GameAudio owner, AudioEngine engine, SfxBank bank)
        {
            this.owner = owner; this.bank = bank;
            pool = new AudioSource[MaxVoices];
            volScale = new float[MaxVoices]; fadeMul = new float[MaxVoices]; startTime = new double[MaxVoices];
            active = new bool[MaxVoices]; fading = new bool[MaxVoices];
            lastPlayed = new double[GameAudioNames.SfxNames.Length];
            for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = -10;
            for (int i = 0; i < MaxVoices; i++)
            {
                var go = new GameObject("sfx" + i);
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.dopplerLevel = 0f; s.bypassEffects = true; s.priority = 64;
                pool[i] = s;
            }
            // dummy source: gives OnAudioFilterRead a running voice; the callback overwrites the whole buffer
            dummy = gameObject.AddComponent<AudioSource>();
            dummyClip = AudioClip.Create("dgp_rt", 1024, 1, Mathf.Max(8000, engine.SampleRate), false);
            var one = new float[1024]; for (int i = 0; i < one.Length; i++) one[i] = 1f;
            dummyClip.SetData(one, 0);
            dummy.clip = dummyClip; dummy.loop = true; dummy.playOnAwake = false; dummy.spatialBlend = 0f; dummy.volume = 1f;
            dummy.priority = 0; dummy.bypassEffects = true; dummy.bypassListenerEffects = true; dummy.bypassReverbZones = true; dummy.ignoreListenerPause = true;
            this.engine = engine;
            CheckListener();        // a listener must exist before the first source plays
            dummy.Play();
        }

        public void SetEngine(AudioEngine e) { engine = e; if (dummy != null) dummy.Play(); }

        volatile bool audioThreadFailed;

        void OnAudioFilterRead(float[] data, int channels)
        {
            var e = engine;
            if (e == null || channels < 1) return;
            try { e.RenderInterleaved(data, data.Length / channels, channels); }
            catch (Exception)
            {
                Array.Clear(data, 0, data.Length);
                engine = null; audioThreadFailed = true;   // silence instead of an exception per callback; reported once from Update()
            }
        }

        void OnEnable() { AudioSettings.OnAudioConfigurationChanged += OnConfigChanged; }
        void OnDisable() { AudioSettings.OnAudioConfigurationChanged -= OnConfigChanged; }
        void OnConfigChanged(bool deviceWasChanged) { owner?.OnAudioConfigurationChanged(deviceWasChanged); }

        void OnDestroy()
        {
            bank?.Cancel();
            if (owner != null) owner.HostDestroyed(this);
        }

        // ------------------------------------------------------------------------------------------ sfx voices
        public void SetBus(float target) { busTarget = target; if (busCur < 0f) busCur = target; }

        public void PlaySfx(int idx, float volume, float pan, float rate)
        {
            if (pool == null || paused || (uint)idx >= (uint)lastPlayed.Length) return;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - lastPlayed[idx] < SameSfxGap && now >= lastPlayed[idx]) return;
            AudioClip clip = bank.GetClip(idx);
            if (clip == null) return;
            lastPlayed[idx] = now;
            int slot = -1; double oldest = double.MaxValue; int oldestSlot = 0;
            for (int i = 0; i < MaxVoices; i++)
            {
                if (!active[i]) { slot = i; break; }
                if (startTime[i] < oldest) { oldest = startTime[i]; oldestSlot = i; }
            }
            if (slot < 0) slot = oldestSlot;       // all 24 busy: steal the oldest, like the web voice limit
            AudioSource s = pool[slot];
            if (s.isPlaying) s.Stop();
            s.clip = clip;
            s.pitch = Mathf.Clamp(Dsp.Num(rate, 1f), 0.25f, 3f);
            s.panStereo = Mathf.Clamp(Dsp.Num(pan, 0f), -1f, 1f);
            volScale[slot] = Mathf.Clamp(Dsp.Num(volume, 1f), 0f, 2f) * 0.5f;   // clips carry x2 headroom
            fadeMul[slot] = 1f; fading[slot] = false; active[slot] = true; startTime[slot] = now;
            s.volume = Mathf.Clamp01(busCur * volScale[slot]);
            s.Play();
        }

        public void StopAllSfx()
        {
            if (pool == null) return;
            for (int i = 0; i < MaxVoices; i++)
                if (active[i]) { if (paused) { pool[i].Stop(); active[i] = false; } else fading[i] = true; }
            for (int i = 0; i < lastPlayed.Length; i++) lastPlayed[i] = -10;
        }

        public void SetPaused(bool p)
        {
            if (pool == null || p == paused) { paused = p; return; }
            paused = p;
            for (int i = 0; i < MaxVoices; i++)
            {
                if (!active[i]) continue;
                if (p) pool[i].Pause(); else pool[i].UnPause();
            }
            if (!p && dummy != null && !dummy.isPlaying) dummy.Play();
        }

        // ------------------------------------------------------------------------------------------ per frame
        void Update()
        {
            if (pool == null) return;
            if (audioThreadFailed) { audioThreadFailed = false; owner?.ReportError(new InvalidOperationException("exception on the audio thread, real-time mixer disabled")); }
            double now = Time.realtimeSinceStartupAsDouble;
            float dt = Time.unscaledDeltaTime;
            bank.Pump(4);

            if (busCur < 0f) busCur = busTarget;
            busCur += (busTarget - busCur) * (1f - Mathf.Exp(-dt / 0.04f));
            for (int i = 0; i < MaxVoices; i++)
            {
                if (!active[i]) continue;
                AudioSource s = pool[i];
                if (!paused && !s.isPlaying) { active[i] = false; continue; }
                if (fading[i])
                {
                    fadeMul[i] -= dt / 0.03f;
                    if (fadeMul[i] <= 0f) { s.Stop(); active[i] = false; fading[i] = false; continue; }
                }
                s.volume = Mathf.Clamp01(busCur * volScale[i] * fadeMul[i]);
            }
            if (!paused && dummy != null && !dummy.isPlaying) dummy.Play();      // survives audio reconfiguration / focus loss

            bool listenerGone = fallback == null && (hookListener == null || !hookListener.isActiveAndEnabled);    // the game's listener was destroyed or disabled
            if (listenerGone || now >= nextListenerCheck) { nextListenerCheck = now + 0.25; CheckListener(); }
            var e = engine;
            if (e != null) e.ApplyMasterChain = !HookActive;   // without a hook the mixer limits its own output (sfx clips are then unlimited)
        }

        /// <summary>
        /// Keep the master comp/limiter hooked onto the scene's AudioListener. If the scene has none, a fallback listener is created
        /// immediately (Unity logs an error every frame while a source plays without any listener) and removed again as soon as the game adds its own.
        /// </summary>
        void CheckListener()
        {
            if (fallback == null && hook != null && hookListener != null && hookListener.isActiveAndEnabled) return;    // fast path, no allocation
            AudioListener real = null;
            foreach (var l in FindObjectsByType<AudioListener>())
                if (l != null && l.isActiveAndEnabled && (fallback == null || l.gameObject != fallback)) { real = l; break; }
            if (real != null)
            {
                if (fallback != null) { Destroy(fallback); fallback = null; }
                if (hookListener != real) { hook = null; AttachHook(real); }
                return;
            }
            if (fallback == null)
            {
                fallback = new GameObject("DriftwoodGP.AudioListenerFallback");
                fallback.transform.SetParent(transform, false);
                AttachHook(fallback.AddComponent<AudioListener>());
            }
            else if (hook == null) AttachHook(fallback.GetComponent<AudioListener>());
        }

        void AttachHook(AudioListener l)
        {
            if (l == null) return;
            var h = l.GetComponent<ListenerMasterHook>();
            if (h == null) h = l.gameObject.AddComponent<ListenerMasterHook>();
            h.Engine = engine;
            hook = h; hookListener = l;
        }

        public void RefreshHookEngine() { if (hook != null) hook.Engine = engine; }

        /// <summary>true when the master chain is applied by the listener hook (the mixer then must not apply it again)</summary>
        public bool HookActive => hook != null && hookListener != null && hookListener.isActiveAndEnabled;
    }
}
