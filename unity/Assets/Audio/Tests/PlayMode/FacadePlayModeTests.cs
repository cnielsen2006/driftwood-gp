// PlayMode test: boots the facade in a (camera-less) scene, plays music + sfx + an engine + a loop for a couple of seconds and checks
// that the AudioSources are really playing, the real-time mixer is being pulled, the master-limiter listener hook was installed,
// and that nothing logged an error or threw.
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace DriftwoodGP.Audio.PlayModeTests
{
    public class FacadePlayModeTests
    {
        static AudioSource FindPlayingWithClip(string clipName)
        {
            foreach (AudioSource s in Object.FindObjectsByType<AudioSource>())
                if (s.isPlaying && s.clip != null && s.clip.name == clipName) return s;
            return null;
        }

        [UnityTest]
        public IEnumerator FacadeBootsAndPlaysMusicSfxEngineAndLoop()
        {
            GameAudio audio = GameAudio.Instance;
            audio.Init();
            audio.Init();                        // idempotent: still one host
            yield return null;
            int hosts = 0;
            foreach (GameObject go in Object.FindObjectsByType<GameObject>()) if (go.name == "DriftwoodGP.Audio") hosts++;
            Assert.AreEqual(1, hosts, "exactly one audio host");

            audio.SetVolumes(0.8f, 0.6f, 0.9f);
            audio.PlayMusic("race_beach");
            audio.PlayMusic("race_beach");       // same id: no-op
            audio.Sfx("coin");
            EngineHandle engine = audio.CreateEngine();
            LoopHandle loop = audio.CreateLoop("wind");
            Assert.IsTrue(engine.IsActive);
            Assert.IsTrue(loop.IsActive);

            float start = Time.realtimeSinceStartup;
            int frame = 0;
            while (Time.realtimeSinceStartup - start < 2.6f)
            {
                float t = Time.realtimeSinceStartup - start;
                engine.Update(0.5f + 0.4f * Mathf.Sin(t * 2f), 0.7f, 1f, 0.2f);
                loop.Update(0.8f, -0.3f, 1f + 0.2f * Mathf.Sin(t));
                if (frame++ % 40 == 0) audio.Sfx("lap");
                yield return null;
            }

            // mixer + sfx sources
            audio.Sfx("explosion");
            audio.Sfx("jump", 1f, 0.5f, 1.2f);
            audio.Sfx("jump", 1f, 0.5f, 1.2f);   // inside the 40 ms same-name gate: dropped
            yield return null;
            AudioSource boom = FindPlayingWithClip("sfx_explosion");
            Assert.IsNotNull(boom, "an AudioSource is playing the explosion clip");
            Assert.AreEqual(1f, boom.pitch, 1e-4f);
            AudioSource jump = FindPlayingWithClip("sfx_jump");
            Assert.IsNotNull(jump);
            Assert.AreEqual(1.2f, jump.pitch, 1e-3f);
            Assert.AreEqual(0.5f, jump.panStereo, 1e-3f);
            AudioSource rt = FindPlayingWithClip("dgp_rt");
            Assert.IsNotNull(rt, "the real-time mixer source is playing");

            AudioDebugState d = audio.DebugState();
            Debug.Log("[PlayMode] debug state: initialized=" + d.Initialized + " music=" + d.Music + " engines=" + d.Engines + " loops=" + d.Loops + " sfxVoices=" + d.ActiveVoices
                + " clips=" + d.SfxClipsReady + " hooked=" + d.MasterHooked + " hookCalls=" + d.MasterHookCalls + " callbacks=" + d.AudioCallbacks + " peak=" + d.LastPeak.ToString("F3")
                + " sr=" + d.SampleRate + " dsp=" + d.DspBufferSize + " musicVoicesPeak=" + d.MusicVoices + " dropped=" + d.MusicDropped);
            Assert.IsTrue(d.Initialized);
            Assert.AreEqual("running", d.ContextState);
            Assert.AreEqual("race_beach", d.Music);
            Assert.AreEqual(1, d.Engines);
            Assert.AreEqual(1, d.Loops);
            Assert.GreaterOrEqual(d.ActiveVoices, 2);
            Assert.Greater(d.SfxClipsReady, 0, "the background sfx synthesis produced clips");
            Assert.AreEqual(0, d.MusicDropped, "no music voice was dropped");
            if (d.AudioCallbacks == 0) TestContext.Progress.WriteLine("[PlayMode] WARNING: OnAudioFilterRead was never called (no audio device in batch mode?) - the mixer is exercised by the EditMode tests instead");
            else { Assert.Greater(d.LastPeak, 0f, "the mixer produced sound"); Assert.Greater(d.MasterHookCalls, 0, "the listener hook processed the final mix"); }

            // master limiter hook: a listener fallback appears when the scene has none
            float wait = Time.realtimeSinceStartup;
            while (!audio.DebugState().MasterHooked && Time.realtimeSinceStartup - wait < 3f) yield return null;
            Assert.IsTrue(audio.DebugState().MasterHooked, "master comp/limiter hooked onto an AudioListener");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length);

            // pause / stopAll semantics
            audio.SetPaused(true);
            yield return null;
            Assert.AreEqual("paused", audio.DebugState().ContextState);
            audio.Sfx("coin");                   // ignored while paused
            audio.SetPaused(false);
            yield return null;
            Assert.AreEqual("running", audio.DebugState().ContextState);
            audio.StopAll();
            float w2 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - w2 < 0.6f) yield return null;
            d = audio.DebugState();
            Assert.AreEqual(0, d.Engines);
            Assert.AreEqual(0, d.Loops);
            Assert.AreEqual(0, d.ActiveVoices, "StopAll stops the sfx voices");
            Assert.AreEqual("race_beach", d.Music, "StopAll leaves the music");
            engine.Update(1f, 1f); engine.Stop(); loop.Stop();   // stale handles are harmless

            audio.StopMusic(0.1f);
            yield return null;
            Assert.IsNull(audio.DebugState().Music);
        }

        [UnityTest]
        public IEnumerator ARealListenerReplacesTheFallbackAndKeepsTheMasterHook()
        {
            GameAudio audio = GameAudio.Instance;
            audio.Init();
            yield return null;
            Assert.IsTrue(audio.DebugState().MasterHooked);
            // the game adds its camera + listener later: the fallback must disappear and the hook must follow
            LogAssert.ignoreFailingMessages = true;       // Unity itself logs "2 audio listeners" for the frames both exist
            var cam = new GameObject("TestCamera");
            cam.AddComponent<AudioListener>();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 0.8f) yield return null;
            LogAssert.ignoreFailingMessages = false;
            AudioListener[] listeners = Object.FindObjectsByType<AudioListener>();
            Assert.AreEqual(1, listeners.Length, "only the game's listener is left");
            Assert.AreEqual(cam, listeners[0].gameObject);
            Assert.IsTrue(audio.DebugState().MasterHooked);
            // the game's listener goes away again (scene change): the host puts a fallback back at once
            LogAssert.ignoreFailingMessages = true;
            Object.Destroy(cam);
            float t1 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t1 < 0.4f) yield return null;
            LogAssert.ignoreFailingMessages = false;
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length);
            Assert.IsTrue(audio.DebugState().MasterHooked);
            yield return null;
        }
    }
}
