using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DriftwoodGP.Tests
{
    /// <summary>Boots Assets/Scenes/Main.unity in play mode and drives the game through the debug hooks (the equivalent of the web smoke test).</summary>
    public class BootTests
    {
        int errors;
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; Debug.Log("[test] unexpected " + type + ": " + msg); } }

        [TearDown]
        public void KillBootstrap()
        {
            Application.logMessageReceived -= OnLog;
            // Bootstrap is DontDestroyOnLoad: remove it so the next test boots a clean Game
            foreach (var b in Object.FindObjectsByType<Bootstrap>()) Object.DestroyImmediate(b.gameObject);
        }

        IEnumerator Boot()
        {
            errors = 0; Application.logMessageReceived += OnLog;
            yield return SceneManager.LoadSceneAsync("Main");
            float t = 0; while (!DebugHooks.Ready && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(DebugHooks.Ready, "game became ready");
        }

        [UnityTest]
        public IEnumerator TitleThenQuickRaceRunsAndPauses()
        {
            yield return Boot();
            var g = DebugHooks.Game;
            Assert.AreEqual("title", g.screen);
            Assert.IsTrue(DebugHooks.StartQuickRace("coconut_cove", 2, "easy", autopilot: true, seed: 3));
            yield return null;
            Assert.AreEqual("race", g.screen); Assert.NotNull(g.race); Assert.NotNull(g.raceView); Assert.NotNull(g.hud);
            Assert.AreEqual(8, g.race.racers.Count);
            DebugHooks.SkipCountdown();
            for (int i = 0; i < 60; i++) yield return null;
            Assert.AreEqual(RacePhase.Racing, g.race.phase);
            DebugHooks.Simulate(20f);
            Assert.Greater(g.race.player.dist, 300f, "autopilot drives: 20 s of racing covers > 300 m; ctl=" + (g.race.player.controller != null) + " t=" + g.race.time + " vF=" + g.race.player.kart.vF + " surf=" + g.race.player.kart.surface + " resp=" + g.race.player.kart.respawnT + " phase=" + g.race.phase + " finished=" + g.race.player.finished);
            Assert.IsTrue(DebugHooks.State().Contains("\"phase\": \"racing\""));
            g.Pause(); Assert.IsTrue(g.paused); float t0 = g.race.time; yield return null; yield return null; Assert.AreEqual(t0, g.race.time, 1e-4f, "sim frozen while paused");
            g.Resume(); Assert.IsFalse(g.paused);
            Assert.IsTrue(DebugHooks.PlacePlayer(500f, 0f, 20f));
            Assert.AreEqual(500f, g.race.player.kart.q.s, 3f);
            g.EndRace("title"); yield return null;
            Assert.AreEqual("title", g.screen); Assert.IsNull(g.race);
            Assert.AreEqual(0, errors, "no errors / exceptions logged");
        }

        [UnityTest]
        public IEnumerator AudioIsLiveWithOneListenerAndFollowsTheGameState()
        {
            yield return Boot();
            var g = DebugHooks.Game; var A = DriftwoodGP.Audio.GameAudio.Instance;
            Assert.IsInstanceOf<SynthAudio>(GameAudio.Current, "the synth is registered in play mode");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length, "exactly one AudioListener (the game camera's)");
            Assert.IsTrue(A.DebugState().Initialized, "audio initialised at boot");
            for (int i = 0; i < 10; i++) yield return null;
            Assert.AreEqual("menu", A.DebugState().Music, "title music");
            DebugHooks.StartQuickRace("coconut_cove", 2, "easy", autopilot: true, seed: 3);
            DebugHooks.SkipCountdown();
            for (int i = 0; i < 30; i++) yield return null;
            var st = A.DebugState();
            Assert.AreEqual("race_beach", st.Music, "Coconut Cove plays the beach tune");
            Assert.GreaterOrEqual(st.Engines, 2, "player + nearby rivals have engine voices"); Assert.LessOrEqual(st.Engines, 4, "engine voices are capped (player + 3 nearest)");
            Assert.AreEqual(4, st.Loops, "skid / offroad / boost / wind loops");
            g.Pause(); Assert.AreEqual("paused", A.DebugState().ContextState, "pausing silences everything");
            g.Resume(); Assert.AreEqual("running", A.DebugState().ContextState);
            DebugHooks.Simulate(120f); yield return null;
            Assert.IsTrue(g.hud.ResultsShowing); Assert.AreEqual("results", A.DebugState().Music, "results tune");
            g.EndRace("title"); yield return null; yield return null;
            float wait = 0f; while (A.DebugState().Engines > 0 && wait < 3f) { wait += Time.unscaledDeltaTime; yield return null; }     // voices are released by the audio thread
            Debug.Log("[test] engines released after " + wait.ToString("F2") + " s");
            Assert.AreEqual("menu", A.DebugState().Music, "back to the menu tune"); Assert.AreEqual(0, A.DebugState().Engines, "engines stopped with the race");
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>().Length, "still exactly one AudioListener");
            Assert.AreEqual(0, errors, "no errors / exceptions logged");
        }

        [UnityTest]
        public IEnumerator RaceCanBeRestartedAndFinishesWithResults()
        {
            yield return Boot();
            var g = DebugHooks.Game;
            DebugHooks.StartQuickRace("coconut_cove", 1, "hard", autopilot: true, seed: 9);
            DebugHooks.SkipCountdown(); yield return null;
            DebugHooks.Simulate(120f); yield return null; yield return null;
            Assert.NotNull(g.race.results, "everyone finished a 1-lap race within 120 s");
            Assert.IsTrue(g.hud.ResultsShowing);
            g.RestartRace(); yield return null;
            Assert.IsNull(g.race.results); Assert.AreEqual(RacePhase.Countdown, g.race.phase);
            g.EndRace("title");
            Assert.AreEqual(0, errors, "no errors / exceptions logged");
        }
    }
}
