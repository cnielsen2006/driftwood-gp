using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using DriftwoodGP.Menus;

namespace DriftwoodGP.Tests
{
    /// <summary>
    /// Everything about phones that can be checked without one: tilt steering end to end through the real input path with the debug roll injection (response, calibration from
    /// the pause menu, sensitivity, invert), sensors / screen-sleep only during races, app pause / resume, the Auto quality fallback chain, the desktop quit flow.
    /// </summary>
    public class QaMobileTests
    {
        int errors; string savePath; readonly List<string> errorTexts = new List<string>();
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; errorTexts.Add(type + ": " + msg); } }

        [SetUp] public void SetUpSave() { savePath = Path.Combine(Application.temporaryCachePath, "qa-mobile-save-" + Guid.NewGuid().ToString("N") + ".json"); Save.UseFile(savePath); }

        [TearDown]
        public void TearDownAll()
        {
            Application.logMessageReceived -= OnLog;
            foreach (var b in UnityEngine.Object.FindObjectsByType<Bootstrap>()) UnityEngine.Object.DestroyImmediate(b.gameObject);
            try { if (File.Exists(savePath)) File.Delete(savePath); } catch (Exception) { /* ignore */ }
            Save.UseInMemory(); Screen.sleepTimeout = SleepTimeout.SystemSetting; LaunchOptions.Current.tilt = false;
        }

        IEnumerator Boot()
        {
            errors = 0; errorTexts.Clear(); Application.logMessageReceived += OnLog;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return SceneManager.LoadSceneAsync("Main");
            float t = 0; while (!DebugHooks.Ready && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(DebugHooks.Ready); yield return null; yield return null;
        }

        static Game G { get { return DebugHooks.Game; } }
        static MenuSystem Sys { get { return MenuSystem.Instance; } }
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        static void Click(string key) { var e = Sys.nav.ByKey(key); Assert.IsNotNull(e, "no control '" + key + "' on screen " + G.screen); ((NavInfo)e.userData).Fire(); }
        static void Run(float seconds) { int n = Mathf.RoundToInt(seconds * 60f); for (int i = 0; i < n; i++) G.Update(1f / 60f); }

        /// <summary>A quick race on the tilt scheme (what a phone with a gyroscope gets), countdown skipped, straight start, no rivals in the way.</summary>
        void StartTiltRace()
        {
            Save.Instance.Reset(); LaunchOptions.Current.tilt = true;        // what a phone with a gyroscope resolves to
            MenuSystem.Instance.meta.StartQuick("coconut_cove", 3, "normal");
            DebugHooks.SkipCountdown(); Run(0.1f);
            foreach (var r in G.race.racers) if (!r.isPlayer) { r.controller = null; r.autoCtl = false; r.scripted = (k, dt) => { k.control.Clear(); }; }
        }

        // ------------------------------------------------------------------ tilt
        [UnityTest]
        public IEnumerator TiltSteersTheKartEndToEndAndCalibrationSensitivityAndInvertWork()
        {
            yield return Boot(); StartTiltRace(); yield return Frames(2);
            var tilt = G.input.tilt; var k = G.race.player.kart;
            Assert.AreEqual(ControlScheme.Tilt, G.input.scheme); Assert.IsTrue(tilt.running, "sensors on during a race");
            // straight: no steering, the kart auto-accelerates (touch / tilt scheme)
            tilt.SetDebugRoll(0f); Run(1.5f); Assert.Less(Mathf.Abs(tilt.steer), 0.05f); Assert.Greater(k.vF, 5f, "auto-accelerate");
            float h0 = k.heading;
            // 25 degrees to the right: steer response within a quarter of a second, kart turns right (heading increases)
            tilt.SetDebugRoll(25f); float tt = 0f; while (tilt.steer < 0.8f && tt < 1f) { G.Update(1f / 60f); tt += 1f / 60f; }
            Assert.Less(tt, 0.3f, "steer reaches 80% of the target within 0.3 s (" + tt.ToString("F2") + " s)");
            Run(1.0f); Assert.Greater(G.input.control.steer, 0.7f, "control.steer follows the tilt"); Assert.Greater(k.heading - h0, 0.15f, "kart turned right");
            // left
            tilt.SetDebugRoll(-25f); Run(0.5f); Assert.Less(tilt.steer, -0.7f); float h1 = k.heading; Run(1.0f); Assert.Less(k.heading, h1 - 0.1f, "kart turns left");
            // dead zone
            tilt.SetDebugRoll(1.2f); Run(0.5f); Assert.Less(Mathf.Abs(tilt.steer), 0.02f, "dead zone ~2 degrees");
            // sensitivity: a less sensitive setting (larger full lock) steers less for the same roll; more sensitive steers more
            tilt.SetDebugRoll(12f); Run(0.6f); float normal = tilt.steer;
            Save.Instance.SetSetting(x => x.tiltSensitivity = 52f); tilt.ApplySettings(Save.Instance.settings); Run(0.6f); float soft = tilt.steer;
            Save.Instance.SetSetting(x => x.tiltSensitivity = 14f); tilt.ApplySettings(Save.Instance.settings); Run(0.6f); float sharp = tilt.steer;
            Assert.Less(soft, normal); Assert.Greater(sharp, normal); Assert.Greater(sharp, 0.7f, "sharp setting is nearly full lock at 12 degrees");
            Save.Instance.SetSetting(x => x.tiltSensitivity = 28f); tilt.ApplySettings(Save.Instance.settings);
            // invert
            tilt.SetDebugRoll(20f); Run(0.6f); float pos = tilt.steer; Save.Instance.SetSetting(x => x.tiltInvert = true); tilt.ApplySettings(Save.Instance.settings); Run(0.6f);
            Assert.Greater(pos, 0.5f); Assert.Less(tilt.steer, -0.5f, "invert flips the direction"); Save.Instance.SetSetting(x => x.tiltInvert = false); tilt.ApplySettings(Save.Instance.settings); Run(0.6f);
            // calibration from the pause menu: hold the phone at 15 degrees, calibrate, that is straight ahead
            tilt.SetDebugRoll(15f); Run(0.6f); Assert.Greater(tilt.steer, 0.3f);
            G.Pause(); yield return Frames(6); Click("calibrate"); yield return Frames(4); G.Resume(); yield return Frames(4);
            Run(0.6f); Assert.Less(Mathf.Abs(tilt.steer), 0.05f, "calibrated: the current pose is straight ahead");
            tilt.SetDebugRoll(35f); Run(0.6f); Assert.Greater(tilt.steer, 0.4f, "20 degrees beyond the neutral steers right"); tilt.SetDebugRoll(-5f); Run(0.6f); Assert.Less(tilt.steer, -0.4f);
            Debug.Log("[QA] tilt: response " + tt.ToString("F2") + " s, normal/soft/sharp at 12 deg " + normal.ToString("F2") + "/" + soft.ToString("F2") + "/" + sharp.ToString("F2"));
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
        }

        [UnityTest]
        public IEnumerator SensorsAndScreenSleepAreOnlyForRaces()
        {
            yield return Boot();
            Assert.AreEqual(SleepTimeout.SystemSetting, Screen.sleepTimeout, "menus use the system sleep setting"); Assert.IsFalse(G.input.tilt.running, "sensors off in the menus");
            StartTiltRace(); yield return Frames(2);
            Assert.AreEqual(SleepTimeout.NeverSleep, Screen.sleepTimeout, "screen never sleeps during a race"); Assert.IsTrue(G.input.tilt.running);
            G.Pause(); yield return Frames(4); Assert.AreEqual(SleepTimeout.NeverSleep, Screen.sleepTimeout, "still awake while paused (calibrate needs the sensors)"); G.Resume();
            G.EndRace("mode"); yield return Frames(6);
            Assert.AreEqual(SleepTimeout.SystemSetting, Screen.sleepTimeout, "sleep setting restored after the race"); Assert.IsFalse(G.input.tilt.running, "sensors off again"); Assert.IsFalse(G.input.tilt.debugActive);
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
        }

        [UnityTest]
        public IEnumerator AppPauseResumePausesTheRaceTheAudioAndTheSensorsAndSaves()
        {
            yield return Boot(); StartTiltRace(); yield return Frames(2); Run(2f);
            var A = DriftwoodGP.Audio.GameAudio.Instance; Save.Instance.AddCoins(7, "test"); File.Delete(savePath);
            G.OnAppPause(true); yield return Frames(4);
            Assert.IsTrue(G.paused, "the race pauses when the app goes to the background"); Assert.AreEqual("paused", A.DebugState().ContextState, "audio paused"); Assert.IsTrue(File.Exists(savePath), "the save is written on pause");
            float t0 = G.race.time; Run(1f); Assert.AreEqual(t0, G.race.time, "sim frozen");
            G.OnAppPause(false); yield return Frames(4);
            Assert.IsTrue(G.paused, "the pause menu is still up after returning (the player resumes on purpose)"); Assert.AreEqual("paused", A.DebugState().ContextState, "audio stays paused with the race");
            G.Resume(); yield return Frames(4); Assert.AreEqual("running", A.DebugState().ContextState); Run(0.5f); Assert.Greater(G.race.time, t0);
            // menus: app pause silences the music, resume restores it
            G.EndRace("mode"); yield return Frames(6); G.OnAppPause(true); Assert.AreEqual("paused", A.DebugState().ContextState); G.OnAppPause(false); yield return Frames(2); Assert.AreEqual("running", A.DebugState().ContextState);
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
        }

        // ------------------------------------------------------------------ Auto quality chain
        [UnityTest]
        public IEnumerator AutoQualityFallbackDropsHighToMediumToLowAndTheRaceFollows()
        {
            yield return Boot(); Save.Instance.Reset(); Assert.AreEqual("auto", Save.Instance.settings.quality);
            G.autoQualityEnabled = true; MenuSystem.Instance.meta.StartQuick("mossy_ruins", 1, "normal"); yield return Frames(3);
            Assert.IsTrue(G.auq.enabled, "the monitor runs during races in the player"); Assert.AreEqual("high", Quality.LevelOf(Save.Instance.settings));
            var rv = G.raceView; var before = Quality.Resolve(Save.Instance.settings, false); Assert.IsTrue(before.shadows);
            DebugHooks.SkipCountdown(); DebugHooks.SetAutopilot(true);
            // 25 fps: the monitor (3 s grace, then 4 slow seconds) must drop one level and settle
            float t = 0f; while (Quality.LevelOf(Save.Instance.settings) == "high" && t < 20f) { G.Update(0.04f); t += 0.04f; }
            Assert.AreEqual("medium", Quality.LevelOf(Save.Instance.settings), "high -> medium after sustained slow frames (" + t.ToString("F1") + " s)"); Assert.Less(t, 14f);
            var med = G.QualityState(); Assert.AreEqual("medium", med.level); Assert.Less(med.particles, 1f); Assert.AreEqual(1024, med.shadowSize);
            t = 0f; while (Quality.LevelOf(Save.Instance.settings) == "medium" && t < 25f) { G.Update(0.04f); t += 0.04f; }
            Assert.AreEqual("low", Quality.LevelOf(Save.Instance.settings), "medium -> low"); var low = G.QualityState(); Assert.IsFalse(low.shadows, "shadows off at the lowest level"); Assert.Less(low.renderScale, 1f);
            Assert.AreEqual("auto", Save.Instance.settings.quality, "the setting stays Auto, only the remembered level drops");
            float t2 = 0f; while (t2 < 12f) { G.Update(0.04f); t2 += 0.04f; }
            Assert.AreEqual("low", Quality.LevelOf(Save.Instance.settings), "never drops below low");
            // a fast session does not drop; pause / hitches never count
            Save.Instance.SetSetting(x => x.autoLevel = "high"); G.auq.Reset(); G.Pause(); for (int i = 0; i < 400; i++) G.Update(0.04f); G.Resume(); Assert.AreEqual("high", Quality.LevelOf(Save.Instance.settings), "paused frames never count");
            for (int i = 0; i < 600; i++) G.Update(1f / 60f); Assert.AreEqual("high", Quality.LevelOf(Save.Instance.settings), "60 fps keeps the level");
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
        }

        [UnityTest]
        public IEnumerator MobileTierUsesTheCheaperSettings()
        {
            yield return Boot(); Save.Instance.Reset();
            var d = Quality.Resolve(Save.Instance.settings, false, 2400); var m = Quality.Resolve(Save.Instance.settings, true, 2400);
            Assert.AreEqual(2048, d.shadowSize); Assert.AreEqual(1024, m.shadowSize, "phone shadow map"); Assert.AreEqual(1f, d.renderScale); Assert.Less(m.renderScale, 0.81f, "2400x1080 renders at <= 1920 px wide");
            Assert.AreEqual(2, QualitySettings.count, "desktop + mobile tiers");
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
            yield return null;
        }

        // ------------------------------------------------------------------ desktop: Alt+Enter, quit from the title menu
        static Keyboard kb;
        IEnumerator Tap(Key key, params Key[] held)
        {
            var keys = new List<Key>(held) { key };
            InputSystem.QueueStateEvent(kb, new KeyboardState(keys.ToArray())); yield return null;
            InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator EscOnTheTitleAsksToQuitAndAltEnterDoesNotConfirm()
        {
            yield return Boot(); Assert.AreEqual("title", G.screen);
            kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>(); yield return Frames(3);
            Assert.IsNotNull(Sys.nav.ByKey("quit"), "the title has a Quit button on desktop");
            yield return Tap(Key.Escape); yield return Frames(6);
            Assert.IsNotNull(Sys.nav.ByKey("confirm-yes"), "Esc on the title asks whether to quit"); Click("confirm-no"); yield return Frames(6);
            Assert.AreEqual("title", G.screen, "'Stay' keeps the title");
            // Alt+Enter must toggle the window, not press Play
            yield return Tap(Key.Enter, Key.LeftAlt); yield return Frames(6);
            Assert.AreEqual("title", G.screen, "Alt+Enter is not a confirm");
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
        }
    }
}
