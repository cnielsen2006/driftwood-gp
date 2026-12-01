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
using UnityEngine.UIElements;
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
            Save.UseInMemory(); Screen.sleepTimeout = SleepTimeout.SystemSetting; LaunchOptions.Current.tilt = false; LaunchOptions.Current.touch = false; LaunchOptions.Current.slider = false;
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
        void StartTiltRace() { StartRace("tilt"); }

        /// <summary>The same race on another touch scheme: "tilt" | "touch" (arrow buttons) | "slider" (forced like the -tilt / -touch / -slider options).</summary>
        void StartRace(string scheme, Action<SaveSettings> settings = null)
        {
            Save.Instance.Reset(); if (settings != null) Save.Instance.SetSetting(settings); G.ApplySettings();
            LaunchOptions.Current.tilt = scheme == "tilt"; LaunchOptions.Current.touch = scheme == "touch"; LaunchOptions.Current.slider = scheme == "slider";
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
            Assert.AreEqual(4096, d.shadowSize); Assert.AreEqual(1024, m.shadowSize, "phone shadow map"); Assert.AreEqual(1f, d.renderScale); Assert.Less(m.renderScale, 0.81f, "2400x1080 renders at <= 1920 px wide");
            Assert.AreEqual(2, QualitySettings.count, "desktop + mobile tiers");
            Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
            yield return null;
        }

        // ------------------------------------------------------------------ on-screen buttons pressed by a (virtual) finger
        static Touchscreen touchscreen;

        /// <summary>Screen pixel (origin bottom-left, the way the Input System reports touches) at the centre of an on-screen button, worked out from its
        /// laid-out rectangle and the panel scale only - not through TouchControlsView's own conversion, which is what is under test.</summary>
        static Vector2 ButtonScreenCentre(string key) { return ElementScreenCentre("tbtn-" + key); }

        static Vector2 ElementScreenCentre(string name)
        {
            var el = G.ui.Q(name); Assert.IsNotNull(el, "no touch control '" + name + "'");
            var c = el.worldBound.center; return new Vector2(c.x * PanelToScreen.x, Screen.height - c.y * PanelToScreen.y);
        }

        /// <summary>Screen pixels per panel unit.</summary>
        static Vector2 PanelToScreen { get { var root = G.ui.panel.visualTree; return new Vector2(Screen.width / root.layout.width, Screen.height / root.layout.height); } }

        /// <summary>Put finger 1 down at pos (or lift it when pos is null) and let two frames run.</summary>
        static IEnumerator Finger(Vector2? pos) { return Finger(1, pos, pos.HasValue ? UnityEngine.InputSystem.TouchPhase.Began : UnityEngine.InputSystem.TouchPhase.Ended); }

        static IEnumerator Finger(int id, Vector2? pos, UnityEngine.InputSystem.TouchPhase phase)
        {
            InputSystem.QueueStateEvent(touchscreen, new UnityEngine.InputSystem.LowLevel.TouchState { touchId = id, phase = phase, position = pos ?? Vector2.zero });
            yield return Frames(2);
        }

        IEnumerator AddTouchscreen() { touchscreen = InputSystem.AddDevice<Touchscreen>(); touchscreen.MakeCurrent(); yield return Frames(3); }

        [UnityTest]
        public IEnumerator SteeringSliderFollowsTheFingerAndSpringsBack()
        {
            yield return Boot(); StartRace("slider", x => x.sliderCurve = ResponseCurve.PresetPoints("linear"));
            yield return AddTouchscreen();
            try
            {
                var k = G.race.player.kart; float travel = Save.Instance.settings.sliderTravel; const UnityEngine.InputSystem.TouchPhase Moved = UnityEngine.InputSystem.TouchPhase.Moved;
                Assert.AreEqual(ControlScheme.Slider, G.input.scheme); Assert.IsTrue(G.touch.Visible);
                Assert.AreEqual(DisplayStyle.Flex, G.ui.Q("slider-cluster").resolvedStyle.display, "the slider is shown"); Assert.AreEqual(DisplayStyle.None, G.ui.Q("tbtn-left").parent.resolvedStyle.display, "no arrow buttons");
                Assert.AreEqual(2f * travel + 104f, G.ui.Q("tslider").layout.width, 2f, "the track is as long as the travel (layout snaps to device pixels)");
                var c = ElementScreenCentre("tslider"); var ps = PanelToScreen;
                yield return Finger(1, c, UnityEngine.InputSystem.TouchPhase.Began);
                Assert.IsTrue(G.input.touch.sliderHeld, "a finger on the slider grabs it"); Assert.Less(Mathf.Abs(G.input.touch.sliderOffset), 2f); Assert.Less(Mathf.Abs(G.input.control.steer), 0.05f);
                yield return Finger(1, c + new Vector2(travel * 0.5f * ps.x, 0f), Moved); yield return Frames(1);
                Assert.AreEqual(travel * 0.5f, G.input.touch.sliderOffset, 2f); Assert.That(G.input.control.steer, Is.InRange(0.35f, 0.6f), "half way = about half lock (linear curve)");
                yield return Finger(1, c + new Vector2(travel * 2f * ps.x, 40f * ps.y), Moved); yield return Frames(1);
                Assert.AreEqual(travel, G.input.touch.sliderOffset, 0.5f, "clamped at the travel; the finger may wander up off the track"); Assert.Greater(G.input.control.steer, 0.99f);
                Assert.AreEqual(travel, G.touch.KnobOffset, 0.5f, "the knob follows the finger");
                float h0 = k.heading; Run(1f); Assert.Greater(k.heading - h0, 0.15f, "kart turned right");
                // a second finger presses drift while the first keeps steering
                yield return Finger(2, ButtonScreenCentre("drift"), UnityEngine.InputSystem.TouchPhase.Began);
                Assert.IsTrue(G.input.touch.drift); Assert.IsTrue(G.input.touch.sliderHeld);
                yield return Finger(2, null, UnityEngine.InputSystem.TouchPhase.Ended); Assert.IsFalse(G.input.touch.drift);
                // left
                yield return Finger(1, c - new Vector2(travel * ps.x, 0f), Moved); yield return Frames(1); Assert.Less(G.input.control.steer, -0.99f);
                // lift: straight again, the knob springs back to the centre
                yield return Finger(1, null, UnityEngine.InputSystem.TouchPhase.Ended); yield return Frames(1);
                Assert.IsFalse(G.input.touch.sliderHeld); Assert.AreEqual(0f, G.input.control.steer, 0.01f);
                float t = 0f; while (Mathf.Abs(G.touch.KnobOffset) > 0.5f && t < 2f) { t += Time.unscaledDeltaTime; yield return null; }
                Assert.Less(Mathf.Abs(G.touch.KnobOffset), 0.5f, "knob back in the centre");
                // a finger far from the slider does not grab it
                yield return Finger(3, new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), UnityEngine.InputSystem.TouchPhase.Began); Assert.IsFalse(G.input.touch.sliderHeld);
                yield return Finger(3, null, UnityEngine.InputSystem.TouchPhase.Ended);
                Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
            }
            finally { InputSystem.RemoveDevice(touchscreen); touchscreen = null; }
        }

        [UnityTest]
        public IEnumerator SliderOnTheRightMirrorsTheButtonsToTheLeft()
        {
            yield return Boot(); StartRace("slider", x => x.sliderSide = "right");
            yield return AddTouchscreen();
            try
            {
                float W = G.ui.panel.visualTree.layout.width;
                Func<string, float> cx = n => G.ui.Q(n).worldBound.center.x;
                Assert.IsTrue(G.touch.Mirrored);
                Assert.Greater(cx("tslider"), W * 0.6f, "slider on the right"); Assert.Greater(G.ui.Q("tslider").worldBound.xMax, W - 40f, "against the right edge");
                foreach (var key in new[] { "drift", "brake", "item", "ability" }) Assert.Less(cx("tbtn-" + key), W * 0.4f, key + " moved to the left");
                Assert.Less(cx("tbtn-drift"), cx("tbtn-brake"), "mirrored: drift is now the outermost button");
                Assert.AreEqual(W * 0.5f + 112f + 35f, cx("tbtn-pause"), 2f, "pause stays put");
                // fingers still find everything where it is drawn
                var c = ElementScreenCentre("tslider"); float travel = Save.Instance.settings.sliderTravel;
                yield return Finger(1, c, UnityEngine.InputSystem.TouchPhase.Began);
                yield return Finger(1, c - new Vector2(travel * PanelToScreen.x, 0f), UnityEngine.InputSystem.TouchPhase.Moved); yield return Frames(1);
                Assert.IsTrue(G.input.touch.sliderHeld); Assert.Less(G.input.control.steer, -0.99f, "left on the right-hand slider steers left");
                yield return Finger(2, ButtonScreenCentre("drift"), UnityEngine.InputSystem.TouchPhase.Began);
                Assert.IsTrue(G.input.touch.drift, "drift button pressed where it is drawn (left)"); Assert.IsTrue(G.input.touch.sliderHeld);
                yield return Finger(2, null, UnityEngine.InputSystem.TouchPhase.Ended); yield return Finger(1, null, UnityEngine.InputSystem.TouchPhase.Ended);
                // switching back to the left (pause menu setting) restores the normal layout live
                Save.Instance.SetSetting(x => x.sliderSide = "left"); G.ApplySettings(); yield return Frames(2);
                Assert.IsFalse(G.touch.Mirrored); Assert.Less(cx("tslider"), W * 0.4f); Assert.Greater(cx("tbtn-drift"), W * 0.6f);
                Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
            }
            finally { InputSystem.RemoveDevice(touchscreen); touchscreen = null; }
        }

        [UnityTest]
        public IEnumerator ArrowButtonsTapForASmallTurnAndHoldForFullLock()
        {
            yield return Boot(); StartRace("touch", x => x.buttonRamp = 1f);       // slow ramp: the real frames between the touch events add little
            yield return AddTouchscreen();
            try
            {
                Assert.AreEqual(ControlScheme.Touch, G.input.scheme); Assert.AreEqual(1f, G.input.buttons.rampTime);
                Assert.AreEqual(DisplayStyle.Flex, G.ui.Q("tilt").resolvedStyle.display, "the steering indicator shows how far the arrows have turned");
                yield return Finger(ButtonScreenCentre("right"));
                Assert.IsTrue(G.input.touch.right); float v0 = G.input.buttons.value;
                Run(0.1f); float tap = G.input.buttons.value;
                Assert.AreEqual(v0 + 0.1f, tap, 0.02f, "0.1 s of a 1 s ramp"); Assert.Less(tap, 0.5f, "a short press is a partial turn");
                Run(1f); Assert.AreEqual(1f, G.input.buttons.value, "held: full lock"); Assert.Greater(G.input.control.steer, 0.99f);
                yield return Finger(null); Assert.IsFalse(G.input.touch.right);
                Run(0.6f); Assert.AreEqual(0f, G.input.buttons.value, "released: back to straight"); Assert.AreEqual(0f, G.input.control.steer, 0.01f);
                Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
            }
            finally { InputSystem.RemoveDevice(touchscreen); touchscreen = null; }
        }

        static string Pressed() { var t = G.input.touch; return (t.drift ? "drift " : "") + (t.item ? "item " : "") + (t.ability ? "ability " : "") + (t.brake ? "brake " : "") + (t.left ? "left " : "") + (t.right ? "right " : ""); }

        [UnityTest]
        public IEnumerator OnScreenButtonsRespondToAFingerWhereTheyAreDrawn()
        {
            yield return Boot(); StartTiltRace();        // tilt scheme: drift / item / ability / brake / pause buttons (no steering arrows)
            touchscreen = InputSystem.AddDevice<Touchscreen>(); touchscreen.MakeCurrent(); yield return Frames(3);
            try
            {
                Assert.IsTrue(G.touch.Visible, "touch controls are shown on the tilt scheme");
                foreach (var key in new[] { "drift", "item", "ability", "brake" })
                {
                    yield return Finger(ButtonScreenCentre(key));
                    Assert.AreEqual(key + " ", Pressed(), "a finger on the " + key + " button presses exactly that button");
                    yield return Finger(null);
                    Assert.AreEqual("", Pressed(), "lifting the finger releases " + key);
                }
                // the mirrored spot (same x, y flipped) is where the old hit test looked: it must press nothing
                var d = ButtonScreenCentre("drift"); yield return Finger(new Vector2(d.x, Screen.height - d.y));
                Assert.AreEqual("", Pressed(), "a finger at the top right does not press the bottom-right drift button"); yield return Finger(null);
                // the pause button (top centre)
                Assert.IsFalse(G.paused);
                yield return Finger(ButtonScreenCentre("pause")); yield return Finger(null); yield return Frames(2);
                Assert.IsTrue(G.paused, "the on-screen pause button pauses the race");
                Assert.AreEqual(0, errors, string.Join(" | ", errorTexts));
            }
            finally { InputSystem.RemoveDevice(touchscreen); touchscreen = null; }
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
