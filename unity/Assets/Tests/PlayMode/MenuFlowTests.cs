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
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>
    /// The scripted flows of tools/scen/*.mjs against the real menus: quick race coins once, a full cup through the podium (any number of available tracks),
    /// garage purchase + upgrades feeding the race physics, time trial record + ghost, quit mid-cup forfeits, keyboard-only and pointer-only walks.
    /// </summary>
    public class MenuFlowTests
    {
        int errors; string savePath; readonly List<string> errorTexts = new List<string>();
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; errorTexts.Add(type + ": " + msg); } }

        [SetUp]
        public void SetUpSave()
        {
            savePath = Path.Combine(Application.temporaryCachePath, "menu-test-save-" + Guid.NewGuid().ToString("N") + ".json");
            Save.UseFile(savePath);
        }

        [TearDown]
        public void TearDownAll()
        {
            Application.logMessageReceived -= OnLog;
            foreach (var b in UnityEngine.Object.FindObjectsByType<Bootstrap>()) UnityEngine.Object.DestroyImmediate(b.gameObject);
            try { if (File.Exists(savePath)) File.Delete(savePath); } catch (Exception) { /* ignore */ }
            Save.UseInMemory();
        }

        IEnumerator Boot()
        {
            errors = 0; errorTexts.Clear(); Application.logMessageReceived += OnLog;
            // batch-mode editor windows are never focused: let injected key / mouse events through anyway
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            yield return SceneManager.LoadSceneAsync("Main");
            float t = 0; while (!DebugHooks.Ready && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(DebugHooks.Ready, "game became ready");
            yield return null; yield return null;
        }

        static Game G { get { return DebugHooks.Game; } }
        static MenuSystem Sys { get { return MenuSystem.Instance; } }
        static Meta M { get { return MenuSystem.Instance.meta; } }

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator WaitScreen(string name, float timeout = 10f)
        {
            float t = 0; while (G.screen != name && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(name, G.screen, "expected screen " + name);
            yield return Frames(6);       // layout + first focus
        }

        /// <summary>Activate the control with this data key on the top nav layer (what a click / Enter on it does).</summary>
        static void Click(string key)
        {
            var e = Sys.nav.ByKey(key); Assert.IsNotNull(e, "no control '" + key + "' on screen " + G.screen);
            var ni = e.userData as NavInfo; Assert.IsNotNull(ni, key + " has nav info"); ni.Fire();
        }

        IEnumerator FinishRaceWithAutopilot(float cap = 700f)
        {
            DebugHooks.SetAutopilot(true); DebugHooks.SkipCountdown(); yield return Frames(2);
            int guard = 0; while (G.race != null && G.race.results == null && guard++ < 700) DebugHooks.Simulate(1f);
            Assert.IsNotNull(G.race.results, "race finished");
            yield return Frames(4);
        }

        void AssertNoErrors() { Assert.AreEqual(0, errors, "no errors / exceptions logged: " + string.Join(" | ", errorTexts)); }

        // ------------------------------------------------------------------ quick race
        [UnityTest]
        public IEnumerator QuickRaceCreditsCoinsExactlyOnce()
        {
            yield return Boot();
            Assert.AreEqual("title", G.screen);
            M.draft.mode = "quick"; M.draft.track = "coconut_cove"; M.draft.laps = 1; M.draft.difficulty = "normal";
            int before = Save.Instance.coins;
            M.StartQuick(); yield return Frames(2);
            Assert.AreEqual("race", G.screen); Assert.AreEqual(8, G.race.racers.Count); Assert.AreEqual(1, G.race.laps);
            yield return FinishRaceWithAutopilot();
            var res = G.race.results; var rm = Meta.ResultsOf(res);
            Assert.IsNotNull(rm, "meta processed the results"); Assert.IsTrue(rm.credited); Assert.AreEqual("quick", rm.kind);
            Assert.AreEqual(res.player.coinsCollected + res.player.coinBonus, rm.coinsAwarded);
            Assert.AreEqual(before + rm.coinsAwarded, Save.Instance.coins, "coins credited");
            Assert.AreEqual(1, Save.Instance.state.stats.races);
            // the HUD results panel is up with its own nav layer; more frames / a second results event must not credit again
            yield return Frames(30); Events.Bus.Emit("results", new EvData { race = G.race, results = res });
            Assert.AreEqual(before + rm.coinsAwarded, Save.Instance.coins, "credited once");
            Assert.IsNotNull(Sys.nav.ByKey("again"), "race-again button on the results panel");
            Assert.IsTrue(Sys.nav.Active, "results panel owns the keys");
            Click("menu"); yield return WaitScreen("mode");
            Assert.AreEqual(before + rm.coinsAwarded, Save.Instance.coins, "still credited once after leaving");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ full cup
        [UnityTest]
        public IEnumerator FullCupThroughThePodiumUnlocksTempestAndPersists()
        {
            yield return Boot();
            Save.Instance.Reset();
            var expectedTracks = M.CupTracks("sandcastle"); Assert.Greater(expectedTracks.Count, 0, "at least one Sandcastle track is available");
            int attempts = 0; Cup cup = null; bool podium = false;
            Save.Instance.SetTier("novice");     // (its cup records live under the web game's "easy" key)
            while (attempts++ < 4 && !podium)
            {
                G.ShowScreen("mode", null, true); yield return Frames(4);
                Click("cup"); yield return WaitScreen("cups");
                Click("cup-sandcastle"); yield return WaitScreen("select");
                Assert.AreEqual("novice", Save.Instance.Tier);
                Click("go"); yield return WaitScreen("cupIntro");
                cup = M.cup; Assert.IsNotNull(cup); Assert.AreEqual(expectedTracks.Count, cup.raceCount, "cup has one race per available track"); Assert.AreEqual("novice", cup.difficulty, "the cup is raced at the player's level");
                int coinsBefore = Save.Instance.coins; int raceCoins = 0;
                var coinLog = new List<string>(); var offCoins = Events.Bus.On("coins", d => coinLog.Add(d.name + ":" + d.n));
                for (int i = 0; i < cup.raceCount; i++)
                {
                    Assert.AreEqual(cup.tracks[i], cup.currentTrack);
                    Click("start"); yield return Frames(3);
                    Assert.AreEqual("race", G.screen); Assert.AreEqual(cup.tracks[i], G.race.track.id); Assert.AreEqual(8, G.race.racers.Count);
                    yield return FinishRaceWithAutopilot();
                    var res = G.race.results; var rm = Meta.ResultsOf(res); Assert.IsTrue(rm.credited); Assert.IsTrue(rm.hasCup);
                    raceCoins += rm.coinsAwarded;
                    Assert.AreEqual(coinsBefore + raceCoins + (cup.finished ? cup.final.bonus : 0), Save.Instance.coins, "race coins credited once, plus the cup bonus when this was the last race (race " + (i + 1) + "): before=" + coinsBefore + " awarded=" + rm.coinsAwarded + " collected=" + res.player.coinsCollected + " bonus=" + res.player.coinBonus + " pos=" + res.player.entry.position + " coinEvents=" + string.Join(",", coinLog));
                    int[] pts = Cfg.Race.points; for (int k = 0; k < res.entries.Count; k++) { Assert.AreEqual(k + 1, res.entries[k].position); Assert.AreEqual(pts[k], res.entries[k].points); }
                    Click("continue"); yield return WaitScreen("cupStandings");
                    var st = cup.Standings(); int total = 0; foreach (var r in st) total += r.points; int sumPts = 0; foreach (var p in pts) sumPts += p;
                    Assert.AreEqual(sumPts * (i + 1), total, "standings add up");
                    for (int k = 1; k < st.Count; k++) Assert.GreaterOrEqual(st[k - 1].points, st[k].points, "standings sorted");
                    Click("continue");
                    if (i < cup.raceCount - 1) yield return WaitScreen("cupIntro"); else yield return WaitScreen("cupPodium");
                }
                Assert.IsTrue(cup.finished); Assert.IsNotNull(cup.final);
                var f = cup.final; podium = f.place <= 3;
                Assert.AreEqual(f.place <= 3 ? new[] { "gold", "silver", "bronze" }[f.place - 1] : null, f.trophy);
                int expBonus = f.place <= 3 ? (int)Math.Floor(Meta.CupBonus[f.place - 1] * (double)Meta.CupBonusDiff("easy") + 0.5) : 40; Assert.AreEqual(expBonus, f.bonus);
                Assert.AreEqual(coinsBefore + raceCoins + f.bonus, Save.Instance.coins, "cup bonus credited once"); offCoins();
                var rec = Save.Instance.CupResult("sandcastle", "easy"); Assert.IsNotNull(rec); Assert.AreEqual(f.place, rec.best);
                Assert.AreEqual(podium, Save.Instance.CupUnlocked("tempest"), "Tempest unlocks exactly with a Sandcastle podium");
                if (podium) CollectionAssert.Contains(f.unlocked, "tempest");
                Click("done"); yield return WaitScreen("mode");
                Assert.IsNull(M.cup, "cup cleared after the ceremony");
                // a simulated restart: reload the save from disk
                var snapshot = SaveCodec.ToJson(Save.Instance.state, false);
                Save.UseFile(savePath);
                Assert.AreEqual(snapshot, SaveCodec.ToJson(Save.Instance.state, false), "save persisted across a simulated restart");
                Assert.AreEqual(podium, Save.Instance.CupUnlocked("tempest"));
            }
            Assert.IsTrue(podium, "the autopilot reached the podium at the novice level within 4 attempts");
            // the Tempest cup is open but has no available track in this branch: it must say so instead of starting
            G.ShowScreen("cups", null, true); yield return Frames(6);
            var tempestAvail = M.CupTracks("tempest");
            if (tempestAvail.Count == 0) { Click("cup-tempest"); yield return Frames(6); Assert.AreEqual("cups", G.screen, "a cup without available tracks refuses to start"); }
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ quit mid cup
        [UnityTest]
        public IEnumerator QuittingMidCupForfeitsTheCup()
        {
            yield return Boot();
            Save.Instance.Reset();
            M.StartCup("sandcastle", "normal"); G.ShowScreen("cupIntro", null, true); yield return Frames(6);
            int coins = Save.Instance.coins;
            Click("start"); yield return Frames(3);
            DebugHooks.SkipCountdown(); DebugHooks.Simulate(8f); yield return Frames(2);
            G.Pause(); yield return Frames(6);
            Assert.IsTrue(G.paused); Assert.IsNotNull(Sys.nav.ByKey("quit"), "pause menu has the quit button");
            Click("quit"); yield return Frames(6);
            Assert.IsNotNull(Sys.nav.ByKey("confirm-yes"), "the forfeit confirmation is up");
            Click("confirm-no"); yield return Frames(6);
            Assert.IsNotNull(M.cup, "'keep racing' keeps the cup");
            Click("quit"); yield return Frames(6); Click("confirm-yes"); yield return WaitScreen("mode");
            Assert.IsNull(M.cup, "cup forfeited"); Assert.IsNull(G.race);
            Assert.AreEqual(coins, Save.Instance.coins, "nothing credited for a forfeited race");
            Assert.IsNull(Save.Instance.CupResult("sandcastle", "normal"), "no trophy / result recorded");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ garage
        [UnityTest]
        public IEnumerator GaragePurchaseAndUpgradesFeedRaceStats()
        {
            yield return Boot();
            Save.Instance.Reset(); Save.Instance.AddCoins(20000, "test");
            G.ShowScreen("garage", null, true); yield return Frames(8);
            int c0 = Save.Instance.coins;
            var card = Sys.nav.ByKey("kart-tide_runner"); Assert.IsNotNull(card); Sys.nav.Focus(card, true); yield return Frames(4);
            Click("kart-tide_runner"); yield return Frames(4);                 // locked: click moves to the buy button
            Click("buy"); yield return Frames(4);
            Assert.IsTrue(Save.Instance.OwnsKart("tide_runner")); Assert.AreEqual("tide_runner", Save.Instance.selectedKart, "bought kart is equipped");
            Assert.AreEqual(c0 - 1500, Save.Instance.coins, "kart price");
            Click("up-speed"); yield return Frames(2); Click("up-speed"); yield return Frames(2); Click("up-accel"); yield return Frames(2);
            Assert.AreEqual(2, Save.Instance.UpgradeLevel("tide_runner", "speed")); Assert.AreEqual(1, Save.Instance.UpgradeLevel("tide_runner", "accel"));
            Assert.AreEqual(c0 - 1500 - (400 + 1600) - 400, Save.Instance.coins, "upgrade coin maths 400 * (level + 1)^2");
            // not enough coins: nothing changes
            Save.Instance.state.coins = 100; Save.Instance.Persist(); G.ShowScreen("garage", null, true); yield return Frames(8);
            Click("up-handling"); yield return Frames(3);
            Assert.AreEqual(100, Save.Instance.coins); Assert.AreEqual(0, Save.Instance.UpgradeLevel("tide_runner", "handling"));
            // the upgrades reach the race
            M.draft.track = "coconut_cove"; M.draft.laps = 1; M.StartQuick(); yield return Frames(2);
            var k = G.race.player.kart; Assert.AreEqual("tide_runner", k.kartDef.id);
            Func<float, float[], float> map = (v, r) => r[0] + (r[1] - r[0]) * Mathf.Clamp01((v - 1f) / 9f);
            Assert.AreEqual(map(4 + 1.0f, Cfg.KartTune.speedRange), k.stats.maxSpeed, 1e-4f, "speed upgrades"); Assert.AreEqual(map(9 + 0.5f, Cfg.KartTune.accelRange), k.stats.accel, 1e-4f, "accel upgrade");
            Assert.AreEqual(map(8f, Cfg.KartTune.turnRange), k.stats.turn, 1e-4f, "handling untouched");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ time trial
        [UnityTest]
        public IEnumerator TimeTrialRecordsTimeAndReplaysTheGhost()
        {
            yield return Boot();
            Save.Instance.Reset();
            M.StartTimeTrial("coconut_cove"); yield return Frames(3);
            Assert.AreEqual("race", G.screen); Assert.AreEqual(1, G.race.racers.Count, "time trial is solo"); Assert.AreEqual("timetrial", G.race.mode);
            Assert.IsNotNull(M.ghostRecorder, "ghost recorder attached"); Assert.IsNull(M.ghostPlayer, "no ghost yet"); Assert.IsNotNull(M.ttHud);
            yield return FinishRaceWithAutopilot();
            var rm = Meta.ResultsOf(G.race.results); Assert.AreEqual("tt", rm.kind); Assert.IsTrue(rm.hasRecord); Assert.IsTrue(rm.record.newTime); Assert.IsTrue(rm.newGhost, "ghost saved");
            Assert.AreEqual(0, rm.coinBonus, "no finish bonus in time trial");
            var sv = Save.Instance; var rec = sv.Records("coconut_cove").tt; var gh = sv.Ghost("coconut_cove");
            Assert.IsNotNull(gh); Assert.Greater(gh.n, 100); Assert.Greater(rec.time.Value, 30.0); Assert.AreEqual(rec.time.Value, gh.time, 0.01);
            Assert.AreEqual(G.race.laps, gh.laps); Assert.AreEqual(G.race.laps, gh.lapTimes.Count);
            // retry: the ghost replays and stays level with an identical autopilot run
            Click("retry"); yield return Frames(4);
            Assert.IsNotNull(M.ghostPlayer, "ghost loaded on retry");
            DebugHooks.SetAutopilot(true); DebugHooks.SkipCountdown(); yield return Frames(2);
            DebugHooks.Simulate(20f); yield return Frames(3);
            float gap = M.ghostPlayer.GapAt(G.race.player.dist, G.race.time);
            Assert.Less(Mathf.Abs(gap), 1.5f, "ghost level with an identical run after 20 s (gap " + gap + ")");
            Assert.IsTrue(M.ghostPlayer.Visible, "ghost kart is drawn");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ keyboard-only walk (real key events)
        static string FocusKey() { var c = Sys.nav.Current(); var ni = c != null ? c.userData as NavInfo : null; return ni != null ? ni.key : "none"; }
        static Keyboard kb;
        IEnumerator KeyTap(Key key)
        {
            InputSystem.QueueStateEvent(kb, new KeyboardState(key)); yield return null;          // one frame down (the menus repeat a held key after 380 ms)
            InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return null; yield return null;
        }

        [UnityTest]
        public IEnumerator KeyboardOnlyWalkOfEveryScreen()
        {
            yield return Boot();
            Save.Instance.Reset(); Save.Instance.AddCoins(2000, "test");
            kb = Keyboard.current ?? InputSystem.AddDevice<Keyboard>();
            Func<bool> focused = () => Sys.nav.Current() != null;
            yield return WaitScreen("title"); Assert.IsTrue(focused(), "title has a focused control");
            yield return KeyTap(Key.Enter); yield return WaitScreen("tier");                 // Play: a new profile picks its driver level first
            Assert.IsTrue(focused(), "the level screen has a focused control"); Assert.IsFalse(Save.Instance.TierChosen);
            yield return KeyTap(Key.Escape); yield return WaitScreen("title");
            yield return KeyTap(Key.Enter); yield return WaitScreen("tier");
            yield return KeyTap(Key.LeftArrow); yield return KeyTap(Key.Enter); yield return WaitScreen("mode");     // Amateur has the focus: one left = Novice
            Assert.IsTrue(Save.Instance.TierChosen); Assert.AreEqual("novice", Save.Instance.Tier);
            Assert.IsTrue(focused());
            yield return KeyTap(Key.RightArrow); yield return KeyTap(Key.Enter); yield return WaitScreen("tracks");      // Quick Race
            Assert.IsTrue(focused(), "tracks has a focused control");
            yield return KeyTap(Key.DownArrow); yield return KeyTap(Key.RightArrow); yield return KeyTap(Key.LeftArrow);
            Assert.IsTrue(focused());
            yield return KeyTap(Key.Escape); yield return WaitScreen("mode");
            yield return KeyTap(Key.RightArrow); yield return KeyTap(Key.Enter); yield return WaitScreen("tracks");   // Time Trial (cards: cup, quick, tt)
            Assert.AreEqual("tt", M.draft.mode);
            yield return KeyTap(Key.Escape); yield return WaitScreen("mode");
            yield return KeyTap(Key.LeftArrow); yield return KeyTap(Key.LeftArrow); yield return KeyTap(Key.Enter); yield return WaitScreen("cups");
            yield return KeyTap(Key.Enter); yield return WaitScreen("select");
            Assert.IsTrue(focused(), "select has a focused control");
            yield return KeyTap(Key.E); yield return KeyTap(Key.DownArrow); yield return KeyTap(Key.Q);              // switch tab and back
            yield return KeyTap(Key.Escape); yield return WaitScreen("cups");
            yield return KeyTap(Key.Escape); yield return WaitScreen("mode");
            yield return KeyTap(Key.Escape); yield return WaitScreen("title");
            yield return KeyTap(Key.Enter); yield return WaitScreen("mode");                 // Play again: the level is chosen, no more question
            yield return KeyTap(Key.Escape); yield return WaitScreen("title");
            yield return KeyTap(Key.DownArrow);
            yield return KeyTap(Key.Enter); yield return WaitScreen("garage");  // Garage
            Assert.IsTrue(focused());
            yield return KeyTap(Key.DownArrow); yield return KeyTap(Key.Tab);
            yield return KeyTap(Key.Escape); yield return WaitScreen("title");
            yield return KeyTap(Key.DownArrow); yield return KeyTap(Key.RightArrow); yield return KeyTap(Key.Enter); yield return WaitScreen("settings");
            Assert.IsTrue(focused(), "settings has a focused control");
            for (int i = 0; i < 6; i++) yield return KeyTap(Key.DownArrow);
            yield return KeyTap(Key.RightArrow); yield return KeyTap(Key.LeftArrow);
            yield return KeyTap(Key.Escape); yield return WaitScreen("title");
            // race -> pause with Esc -> navigate -> resume, results panel by keys
            M.draft.track = "coconut_cove"; M.draft.laps = 1; M.StartQuick(); yield return Frames(3);
            DebugHooks.SkipCountdown(); DebugHooks.SetAutopilot(true); DebugHooks.Simulate(6f); yield return Frames(3);
            yield return KeyTap(Key.Escape); yield return Frames(6);
            Assert.IsTrue(G.paused, "Esc pauses"); Assert.IsTrue(focused(), "pause menu has focus");
            yield return KeyTap(Key.DownArrow); yield return KeyTap(Key.UpArrow);
            yield return KeyTap(Key.Escape); yield return Frames(6);
            Assert.IsFalse(G.paused, "Esc resumes (and does not immediately pause again)");
            int guard = 0; while (G.race.results == null && guard++ < 700) DebugHooks.Simulate(1f); yield return Frames(6);
            Assert.IsTrue(focused(), "results panel has focus");
            yield return KeyTap(Key.Enter); yield return Frames(6);                                                       // default: Race again
            Assert.AreEqual("race", G.screen); Assert.IsNull(G.race.results, "Enter on the results panel restarted");
            InputSystem.QueueStateEvent(kb, new KeyboardState()); yield return Frames(2);
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ pointer-only walk (injected mouse clicks)
        /// <summary>A pointer click on the control: it must be reachable (the topmost element under its centre belongs to it), hover focuses it, the click activates it.</summary>
        IEnumerator MouseClickOn(string key)
        {
            var e = Sys.nav.ByKey(key); Assert.IsNotNull(e, "no control '" + key + "' on " + G.screen);
            MK.ScrollIntoView(e); yield return Frames(2);
            var hit = e.panel.Pick(e.worldBound.center);
            Assert.IsTrue(hit != null && (hit == e || e.Contains(hit)), "'" + key + "' is reachable by a pointer on " + G.screen + " (hit: " + (hit != null ? hit.name + "/" + hit.GetType().Name : "nothing") + ")");
            Sys.nav.HoverFocus(e); yield return Frames(1);
            Assert.AreSame(e, Sys.nav.Current(), "hover focuses '" + key + "'");
            var ni = e.userData as NavInfo; ni.Fire(); yield return Frames(3);
        }

        [UnityTest]
        public IEnumerator PointerOnlyWalkOfEveryScreen()
        {
            yield return Boot();
            Save.Instance.Reset(); Save.Instance.AddCoins(2000, "test");
            yield return WaitScreen("title");
            yield return MouseClickOn("play"); yield return WaitScreen("tier");
            yield return MouseClickOn("tier-amateur"); yield return WaitScreen("mode"); Assert.AreEqual("amateur", Save.Instance.settings.tier);
            yield return MouseClickOn("tier"); yield return WaitScreen("tier");                 // the level button on the mode screen
            yield return MouseClickOn("back"); yield return WaitScreen("mode"); Assert.AreEqual("amateur", Save.Instance.Tier, "backing out changes nothing");
            yield return MouseClickOn("quick"); yield return WaitScreen("tracks");
            yield return MouseClickOn("track-coconut_cove"); yield return Frames(4);
            Assert.AreEqual("coconut_cove", M.draft.track, "clicking a track selects it");
            yield return MouseClickOn("tier-pro"); yield return Frames(2); Assert.AreEqual("pro", Save.Instance.Tier, "the level pills set the profile's level");
            yield return MouseClickOn("tier-amateur"); Assert.AreEqual("amateur", Save.Instance.Tier);
            yield return MouseClickOn("next"); yield return WaitScreen("select");
            yield return MouseClickOn("tab-drivers"); yield return Frames(6);
            yield return MouseClickOn("tab-karts"); yield return Frames(6);
            yield return MouseClickOn("back"); yield return WaitScreen("tracks");
            yield return MouseClickOn("back"); yield return WaitScreen("mode");
            yield return MouseClickOn("cup"); yield return WaitScreen("cups");
            yield return MouseClickOn("cup-sandcastle"); yield return WaitScreen("select");
            yield return MouseClickOn("go"); yield return WaitScreen("cupIntro");
            yield return MouseClickOn("back"); yield return WaitScreen("select");        // 0 races done: leaving the intro needs no confirmation
            Assert.IsNull(M.cup);
            yield return MouseClickOn("back"); yield return WaitScreen("cups");
            yield return MouseClickOn("back"); yield return WaitScreen("mode");
            yield return MouseClickOn("back"); yield return WaitScreen("title");
            yield return MouseClickOn("garage"); yield return WaitScreen("garage");
            yield return MouseClickOn("kart-tide_runner"); yield return Frames(4);
            yield return MouseClickOn("buy"); yield return Frames(4);
            Assert.IsTrue(Save.Instance.OwnsKart("tide_runner"), "bought with the pointer");
            yield return MouseClickOn("back"); yield return WaitScreen("title");
            yield return MouseClickOn("settings"); yield return WaitScreen("settings");
            yield return MouseClickOn("quality-low"); yield return Frames(3); Assert.AreEqual("low", Save.Instance.settings.quality);
            yield return MouseClickOn("quality-auto");
            yield return MouseClickOn("back"); yield return WaitScreen("title");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ settings / layout
        /// <summary>After the player's finish, Enter / Esc skip the wait for the rivals: the results come up at once, and the key does nothing else (no restart, no pause, no leaving).</summary>
        [UnityTest]
        public IEnumerator EnterOrEscAfterTheFinishSkipsStraightToTheResults([Values(Key.Enter, Key.Escape)] Key key)
        {
            yield return Boot();
            Save.Instance.Reset();
            if (kb == null || !kb.added) kb = InputSystem.AddDevice<Keyboard>();
            M.StartQuick("coconut_cove", 1, "normal"); yield return Frames(3);
            var race = G.race; DebugHooks.SkipCountdown(); DebugHooks.SetAutopilot(true); DebugHooks.Simulate(31f);      // a lap is ~38 s: the rivals are a few seconds from the line when the player is put over it
            DebugHooks.PlacePlayer(race.track.length - 14f, 0f, 26f); DebugHooks.Simulate(2f); yield return Frames(2);
            Assert.IsTrue(race.player.finished, "player over the line"); Assert.AreEqual(RacePhase.Finished, race.phase); Assert.IsNull(race.results, "rivals still racing"); Assert.IsFalse(G.hud.ResultsShowing);
            yield return KeyTap(key); yield return Frames(3);
            Assert.AreSame(race, G.race, "same race (not restarted, not left)"); Assert.AreEqual("race", G.screen); Assert.IsFalse(G.paused, "not paused");
            Assert.IsNotNull(race.results, "results built"); Assert.IsTrue(G.hud.ResultsShowing, "results on screen"); Assert.AreEqual(8, race.results.entries.Count);
            Assert.AreEqual(1, race.results.player.entry.position, "the player keeps the win");
            int done = 0; foreach (var e in race.results.entries) if (e.finished) done++; Assert.Greater(done, 1, "rivals raced on to the line during the fast-forward");
            G.EndRace("title"); yield return Frames(4);
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator SettingsShowTheTiltControlsOnlyWhenTiltIsAvailable()
        {
            yield return Boot();
            G.ShowScreen("settings", null, true); yield return Frames(8);
            bool shown = Sys.nav.ByKey("calibrate") != null;
            Assert.AreEqual(SettingsPanel.TiltShown(G), shown, "tilt controls follow sensor availability / the fake-tilt option");
            G.input.tilt.SetDebugRoll(10f); G.ShowScreen("settings", null, true); yield return Frames(8);
            Assert.IsNotNull(Sys.nav.ByKey("calibrate"), "fake tilt turns them on"); Assert.IsNotNull(Sys.nav.ByKey("scheme-tilt")); Assert.IsNotNull(Sys.nav.ByKey("tilt-sens")); Assert.IsNotNull(Sys.nav.ByKey("invert-on"));
            Click("invert-on"); Assert.IsTrue(Save.Instance.settings.tiltInvert);
            float s0 = Save.Instance.settings.tiltSensitivity; Sys.nav.Focus(Sys.nav.ByKey("tilt-sens"), true); Sys.nav.Press("right"); Assert.Less(Save.Instance.settings.tiltSensitivity, s0, "right = more sensitive");
            Click("calibrate");
            // tilt response curve: presets, and the editor itself is adjustable with the pad / keys
            Assert.IsNotNull(Sys.nav.ByKey("curve-tilt"), "the tilt curve editor"); Assert.IsNotNull(Sys.nav.ByKey("tilt-curve-standard"));
            Click("tilt-curve-progressive"); Assert.AreEqual("progressive", ResponseCurve.PresetOf(Save.Instance.settings.tiltCurve));
            Assert.AreEqual("progressive", ResponseCurve.PresetOf(G.input.tilt.steering.settings.points), "applied to the live tilt steering");
            Sys.nav.Focus(Sys.nav.ByKey("curve-tilt"), true); Sys.nav.Press("right"); yield return Frames(2);
            Assert.AreEqual("custom", ResponseCurve.PresetOf(Save.Instance.settings.tiltCurve), "nudging a point makes the curve custom");
            Assert.IsTrue(ResponseCurve.IsValid(Save.Instance.settings.tiltCurve));
            // the other schemes show their own options instead
            Click("scheme-touch"); yield return Frames(4); Assert.AreEqual("touch", Save.Instance.settings.controlScheme);
            Assert.IsNull(Sys.nav.ByKey("calibrate"), "tilt options hidden for the arrow buttons"); Assert.IsNotNull(Sys.nav.ByKey("button-ramp"));
            Sys.nav.Focus(Sys.nav.ByKey("button-ramp"), true); Sys.nav.Press("right"); Assert.AreEqual(0.35f, Save.Instance.settings.buttonRamp, 1e-4f, "hold for full turn +0.05 s");
            Assert.AreEqual(0.35f, G.input.buttons.rampTime, 1e-4f, "applied to the input");
            Click("scheme-slider"); yield return Frames(4); Assert.AreEqual("slider", Save.Instance.settings.controlScheme);
            Assert.IsNull(Sys.nav.ByKey("button-ramp")); Assert.IsNotNull(Sys.nav.ByKey("slider-sens")); Assert.IsNotNull(Sys.nav.ByKey("curve-slider"));
            Sys.nav.Focus(Sys.nav.ByKey("slider-sens"), true); Sys.nav.Press("right"); Assert.Less(Save.Instance.settings.sliderTravel, 70f, "right = more sensitive = shorter travel");
            Assert.IsNotNull(Sys.nav.ByKey("slider-side-left")); Click("slider-side-right"); Assert.AreEqual("right", Save.Instance.settings.sliderSide);
            Click("slider-curve-quick"); Assert.AreEqual("quick", ResponseCurve.PresetOf(Save.Instance.settings.sliderCurve)); Assert.AreEqual("quick", ResponseCurve.PresetOf(G.input.sliderCurve));
            Click("scheme-gamepad"); yield return Frames(4); Assert.IsNull(Sys.nav.ByKey("slider-sens")); Assert.IsNull(Sys.nav.ByKey("curve-tilt"));
            G.input.tilt.ClearDebug();
            AssertNoErrors();
        }

        [UnityTest]
        public IEnumerator ScreensStayInsideTheSafeAreaAndCanvasFitsEveryAspect()
        {
            yield return Boot();
            MenuSystem.SafeAreaOverride = new Rect(120f, 20f, Screen.width - 240f, Screen.height - 40f);
            string[] names = { "title", "mode", "tracks", "garage", "settings", "cups" };
            foreach (var n in names)
            {
                MenuDebug.ShowScreen(G, n); yield return Frames(10);
                var layer = Sys.ScreenByName(n == "tt" ? "tracks" : n).Layer; Assert.IsNotNull(layer, n);
                var rb = layer.content.worldBound; float pw = G.ui.resolvedStyle.width;
                Assert.GreaterOrEqual(rb.xMin, 120f / Screen.width * pw - 1f, n + ": left safe inset respected");
                Assert.LessOrEqual(rb.xMax, pw - 120f / Screen.width * pw + 2.5f, n + ": right safe inset respected");
            }
            MenuSystem.SafeAreaOverride = null;
            AssertNoErrors();
        }
    }
}
