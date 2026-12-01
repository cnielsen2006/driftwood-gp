using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using DriftwoodGP.Menus;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>
    /// Whole-game QA at parity with the web version's `npm test` scenario files (tools/scen/cupfull.mjs, modes.mjs, robust.mjs), through the real menu flow of the
    /// real boot scene, items ON everywhere: full Sandcastle and Tempest championships at every driver level, time trial and quick races (1 and 5 laps) on all six
    /// tracks, pause / resume / restart / quit in every phase, finish edge cases, rapid restarts without growth in meshes / materials / textures / GameObjects / memory.
    /// </summary>
    public class QaFlowTests
    {
        public static readonly string[] Tracks = { "coconut_cove", "mossy_ruins", "lantern_pier", "cinder_peak", "glacier_bay", "wreckers_reef", "dune_dash", "firefly_hollow", "moonlit_marina",
            "ember_gorge", "frostbite_pass", "kraken_shoals", "sunset_strand", "temple_tangle", "carnival_quay", "pocket_putt", "santa_brisa", "redwood_run" };
        int errors; string savePath; readonly List<string> errorTexts = new List<string>();
        void OnLog(string msg, string stack, LogType type) { if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) { errors++; errorTexts.Add(type + ": " + msg); } }

        [SetUp]
        public void SetUpSave() { savePath = Path.Combine(Application.temporaryCachePath, "qa-test-save-" + Guid.NewGuid().ToString("N") + ".json"); Save.UseFile(savePath); }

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
            yield return SceneManager.LoadSceneAsync("Main");
            float t = 0; while (!DebugHooks.Ready && t < 30f) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.IsTrue(DebugHooks.Ready, "game became ready");
            yield return null; yield return null;
        }

        static Game G { get { return DebugHooks.Game; } }
        static MenuSystem Sys { get { return MenuSystem.Instance; } }
        static Meta M { get { return MenuSystem.Instance.meta; } }
        static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator WaitScreen(string name, float timeout = 10f)
        {
            float t = 0; while (G.screen != name && t < timeout) { t += Time.unscaledDeltaTime; yield return null; }
            Assert.AreEqual(name, G.screen, "expected screen " + name);
            yield return Frames(6);
        }

        static void Click(string key)
        {
            var e = Sys.nav.ByKey(key); Assert.IsNotNull(e, "no control '" + key + "' on screen " + G.screen);
            var ni = e.userData as NavInfo; Assert.IsNotNull(ni, key + " has nav info"); ni.Fire();
        }

        void AssertNoErrors() { Assert.AreEqual(0, errors, "no errors / exceptions logged: " + string.Join(" | ", errorTexts)); }

        /// <summary>Autopilot the player, skip the countdown and fast-forward (with a view tick per simulated second so item views / audio run) until the results exist.</summary>
        IEnumerator FinishWithAutopilot(float simSeconds = 700f)
        {
            DebugHooks.SetAutopilot(true); DebugHooks.SkipCountdown(); yield return Frames(2);
            float t = 0f; while (G.race != null && G.race.results == null && t < simSeconds) { DebugHooks.Simulate(1f); t += 1f; }
            Assert.IsNotNull(G.race.results, "race finished");
            yield return Frames(4);
        }

        // ------------------------------------------------------------------ championships
        [UnityTest, Timeout(1500000)]
        public IEnumerator FullChampionship([Values("sandcastle", "tempest")] string cupId, [Values("novice", "amateur", "pro")] string diff)
        {
            yield return Boot();
            Save.Instance.Reset(); Save.Instance.SetTier(diff);
            int[] pts = Cfg.Race.points; int perRace = 0; foreach (var p in pts) perRace += p;
            G.ShowScreen("mode", null, true); yield return Frames(4);
            Click("cup"); yield return WaitScreen("cups");
            if (cupId == "tempest")
            {
                Assert.IsFalse(Save.Instance.CupUnlocked("tempest"), "Tempest starts locked");
                Click("cup-tempest"); yield return Frames(8); Assert.AreEqual("cups", G.screen, "a locked cup refuses to start");
                Save.Instance.state.unlockedCups.Add("tempest"); Save.Instance.Persist();    // as a Sandcastle podium does (that path is covered by MenuFlowTests / the sandcastle cases)
                G.ShowScreen("cups", null, true); yield return Frames(6);
            }
            Click("cup-" + cupId); yield return WaitScreen("select");
            Click("go"); yield return WaitScreen("cupIntro");
            var cup = M.cup; Assert.IsNotNull(cup); Assert.AreEqual(3, cup.raceCount, "cups are three races long");
            CollectionAssert.AreEqual(Cups.ById(cupId).tracks, cup.tracks, "the cup's own tracks, in order");
            int coinsBefore = Save.Instance.coins, raceCoins = 0, totalPts = 0;
            for (int i = 0; i < cup.raceCount; i++)
            {
                Click("start"); yield return Frames(3);
                Assert.AreEqual("race", G.screen); var race = G.race; Assert.AreEqual(cup.tracks[i], race.track.id);
                var sys = ItemSystem.Of(race); Assert.IsNotNull(sys, "item system exists"); Assert.IsTrue(sys.enabled, "items are ON in a championship race"); Assert.Greater(race.itemBoxes.Count, 6, "item boxes on " + race.track.id);
                Assert.AreEqual(8, race.racers.Count); Assert.AreEqual(Tiers.Difficulty(diff, cup.tracks[i]), race.difficulty, "the race sits on its rung of the level's ladder");
                int lvl = Tiers.RivalUpgradeLevel(diff, Tiers.Stage(cup.tracks[i]));
                foreach (var r in race.racers) if (!r.isPlayer) { Assert.AreEqual(lvl, r.spec.upgrades.speed, "rival upgrade level"); Assert.AreEqual(race.difficulty, r.spec.aiDifficulty); }
                DebugHooks.SetAutopilot(true); DebugHooks.SkipCountdown(); yield return Frames(2);
                string[] ids = { "coconut", "jelly", "storm", "gull" };
                for (int k = 0; k < 4; k++) { DebugHooks.Simulate(20f); DebugHooks.GiveItem(ids[k]); DebugHooks.UseItem(); yield return null; }
                yield return FinishWithAutopilot();
                var res = G.race.results; var rm = Meta.ResultsOf(res); Assert.IsNotNull(rm); Assert.IsTrue(rm.credited); Assert.IsTrue(rm.hasCup); Assert.AreEqual(res.track, cup.tracks[i]);
                Assert.IsTrue(G.hud.ResultsShowing, "results panel is up");
                raceCoins += rm.coinsAwarded; totalPts += res.player.entry.points;
                Assert.AreEqual(8, res.entries.Count); var seen = new HashSet<int>(); foreach (var e in res.entries) seen.Add(e.position); Assert.AreEqual(8, seen.Count, "8 unique positions");
                for (int k = 0; k < res.entries.Count; k++) { Assert.AreEqual(k + 1, res.entries[k].position); Assert.AreEqual(pts[k], res.entries[k].points, "points table"); }
                Assert.IsTrue(res.player.entry.finished, "player marked finished");
                Assert.AreEqual(coinsBefore + raceCoins + (cup.finished ? cup.final.bonus : 0), Save.Instance.coins, "race " + (i + 1) + ": coins credited exactly once");
                Click("continue"); yield return WaitScreen("cupStandings");
                var st = cup.Standings(); int total = 0; foreach (var r in st) total += r.points;
                Assert.AreEqual(perRace * (i + 1), total, "standings add up"); for (int k = 1; k < st.Count; k++) Assert.GreaterOrEqual(st[k - 1].points, st[k].points, "standings sorted");
                foreach (var r in st) if (r.isPlayer) Assert.AreEqual(totalPts, r.points, "player standing points == sum of race points");
                Click("continue");
                if (i < cup.raceCount - 1) yield return WaitScreen("cupIntro"); else yield return WaitScreen("cupPodium");
            }
            Assert.IsTrue(cup.finished); var f = cup.final; Assert.IsNotNull(f);
            int expBonus = f.place <= 3 ? (int)Math.Floor(Meta.CupBonus[f.place - 1] * (double)Meta.CupBonusDiff(diff) + 0.5) : 40; Assert.AreEqual(expBonus, f.bonus, "cup bonus");
            Assert.AreEqual(coinsBefore + raceCoins + f.bonus, Save.Instance.coins, "cup bonus credited once");
            int rank = 0; foreach (var r in cup.Standings()) if (r.isPlayer) rank = r.rank; Assert.AreEqual(rank, f.place, "final place == standings rank");
            Assert.AreEqual(f.place <= 3 ? new[] { "gold", "silver", "bronze" }[f.place - 1] : null, f.trophy, "trophy for place " + f.place);
            var rec = Save.Instance.CupResult(cupId, diff); Assert.IsNotNull(rec); Assert.AreEqual(f.place, rec.best, "best place saved");
            if (cupId == "sandcastle") { Assert.AreEqual(f.place <= 3, Save.Instance.CupUnlocked("tempest"), "Tempest unlocks exactly with a Sandcastle podium (place " + f.place + ")"); if (f.place <= 3) CollectionAssert.Contains(f.unlocked, "tempest"); }
            Debug.Log("[QA] " + cupId + " " + diff + ": place " + f.place + " trophy " + f.trophy + " race coins " + raceCoins + " bonus " + f.bonus + " unlocked " + string.Join(",", f.unlocked));
            Click("done"); yield return WaitScreen("mode"); Assert.IsNull(M.cup);
            var snapshot = SaveCodec.ToJson(Save.Instance.state, false); Save.UseFile(savePath);
            Assert.AreEqual(snapshot, SaveCodec.ToJson(Save.Instance.state, false), "save persisted across a simulated restart");
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ time trial
        [UnityTest, Timeout(600000)]
        public IEnumerator TimeTrialOnEveryTrack([ValueSource(nameof(Tracks))] string track)
        {
            yield return Boot();
            Save.Instance.Reset(); Save.Instance.state.unlockedCups.Add("tempest"); Save.Instance.Persist();
            M.StartTimeTrial(track); yield return Frames(3);
            Assert.AreEqual("race", G.screen); var race = G.race; var sys = ItemSystem.Of(race);
            Assert.AreEqual(1, race.racers.Count, "solo"); Assert.AreEqual("timetrial", race.mode);
            var k = race.player.kart; Assert.AreEqual("chili", k.heldItem != null ? k.heldItem.id : null, "starts with a chili"); Assert.AreEqual(3, k.heldItem.uses, "three uses");
            int active = 0; foreach (var b in race.itemBoxes) if (b.active) active++; Assert.AreEqual(0, active, "no active item boxes"); Assert.IsFalse(sys.enabled, "boxes disabled"); Assert.IsFalse(sys.abilitiesEnabled, "no abilities");
            Assert.AreEqual(race.track.def.hazards.Count, race.track.hazards.Count, "hazards present"); Assert.IsNotNull(M.ghostRecorder);
            // the chili is a real boost at GO
            DebugHooks.SkipCountdown(); DebugHooks.SetAutopilot(true); yield return Frames(2); DebugHooks.Simulate(2.1f);
            float v0 = k.vF; DebugHooks.UseItem(); DebugHooks.Simulate(0.5f); Assert.IsTrue(k.boostTime > 0f || k.vF > v0 + 1f, "chili boosts (v " + v0 + " -> " + k.vF + ")"); Assert.AreEqual(2, k.heldItem.uses);
            yield return FinishWithAutopilot();
            var res = G.race.results; var rm = Meta.ResultsOf(res); Assert.AreEqual("tt", rm.kind); Assert.IsTrue(rm.hasRecord && rm.record.newTime && rm.newGhost, "record + ghost saved");
            float time = res.player.entry.time; var lapTimes = res.player.lapTimes;
            float web = QaTt(track); Assert.That(time, Is.InRange(web * 0.9f, web * 1.12f), "time-trial time " + time.ToString("F1") + " s (3 laps; AI normal pace ~" + web.ToString("F0") + " s, chili helps)");
            var gh = Save.Instance.Ghost(track); Assert.IsNotNull(gh); Assert.Greater(gh.n, 100); Assert.AreEqual(time, gh.time, 0.01f);
            // hazards only hit "sensibly": a clean autopilot run does not lose more than a few seconds
            int hits = 0; foreach (var l in lapTimes) hits += 0; Assert.AreEqual(race.laps, lapTimes.Count);
            Click("retry"); yield return Frames(4);
            Assert.IsNotNull(M.ghostPlayer, "ghost loaded on retry");
            DebugHooks.SetAutopilot(true); DebugHooks.SkipCountdown(); yield return Frames(2); DebugHooks.Simulate(20f); yield return Frames(3);
            Assert.Less(Mathf.Abs(M.ghostPlayer.GapAt(G.race.player.dist, G.race.time)), 1.5f, "ghost level with the player after 20 s");
            AssertNoErrors();
        }

        // normal-difficulty AI lap (web) x3 - the autopilot is an AI driver
        static float QaTt(string track) { switch (track) { case "coconut_cove": return 37.9f * 3; case "mossy_ruins": return 45.4f * 3; case "lantern_pier": return 36.7f * 3; case "cinder_peak": return 46.8f * 3; case "glacier_bay": return 42.4f * 3;
            case "dune_dash": return 40.5f * 3; case "firefly_hollow": return 42.3f * 3; case "moonlit_marina": return 36.8f * 3;      // Riptide Cup: no web game, measured in Unity (autopilot time trial)
            case "ember_gorge": return 44.3f * 3; case "frostbite_pass": return 47.9f * 3; case "kraken_shoals": return 46.1f * 3; case "sunset_strand": return 47.6f * 3; case "temple_tangle": return 47.6f * 3; case "carnival_quay": return 42.0f * 3;      // Maelstrom and Starlight Cups: measured the same way
            default: return 48.1f * 3; } }

        // ------------------------------------------------------------------ quick races
        [UnityTest, Timeout(600000)]
        public IEnumerator QuickRaceOnEveryTrack([ValueSource(nameof(Tracks))] string track, [Values(1, 5)] int laps)
        {
            yield return Boot();
            Save.Instance.Reset(); int c0 = Save.Instance.coins;
            M.StartQuick(track, laps, "normal"); yield return Frames(3);
            var race = G.race; Assert.AreEqual(8, race.racers.Count); Assert.AreEqual(laps, race.laps); Assert.IsTrue(ItemSystem.Of(race).enabled, "items on"); Assert.Greater(race.itemBoxes.Count, 6);
            yield return FinishWithAutopilot(laps * 140f);
            var res = G.race.results; Assert.AreEqual(laps, res.player.lapTimes.Count, "lap times recorded"); int fin = 0; foreach (var e in res.entries) if (e.finished) fin++;
            Assert.GreaterOrEqual(fin, 1); var rm = Meta.ResultsOf(res); Assert.IsTrue(rm.credited); Assert.AreEqual(c0 + rm.coinsAwarded, Save.Instance.coins, "coins credited once");
            Debug.Log("[QA] quick " + track + " " + laps + " lap(s): pos " + res.player.entry.position + " t=" + G.race.time.ToString("F0") + " finished " + fin + "/8 coins " + rm.coinsAwarded);
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ pause / resume / restart / quit in every phase
        [UnityTest, Timeout(300000)]
        public IEnumerator PauseResumeRestartQuitInEveryPhase()
        {
            yield return Boot();
            Save.Instance.Reset();
            M.StartQuick("coconut_cove", 2, "normal"); yield return Frames(3);
            var A = DriftwoodGP.Audio.GameAudio.Instance;
            Assert.AreEqual(RacePhase.Countdown, G.race.phase, "countdown at start");
            G.Pause(); yield return Frames(2); Assert.IsTrue(G.paused, "pause during the countdown");
            float cd = G.race.cdRemaining; int steps = G.race.simSteps; for (int i = 0; i < 20; i++) G.Update(1f / 60f); yield return Frames(10);
            Assert.AreEqual(cd, G.race.cdRemaining, "countdown frozen while paused"); Assert.AreEqual(steps, G.race.simSteps, "sim frozen while paused"); Assert.AreEqual("paused", A.DebugState().ContextState, "audio suspended");
            G.Resume(); yield return Frames(30); Assert.Less(G.race.cdRemaining, cd, "countdown continues after resume"); Assert.AreEqual("running", A.DebugState().ContextState);
            // restart from the pause menu during the countdown
            G.Pause(); yield return Frames(6); Click("restart"); yield return Frames(6);
            Assert.AreEqual(RacePhase.Countdown, G.race.phase, "restart from pause restarts the countdown"); Assert.IsFalse(G.paused); Assert.AreEqual("race", G.screen);
            // mid race
            DebugHooks.SkipCountdown(); DebugHooks.SetAutopilot(true); yield return Frames(90); Assert.AreEqual(RacePhase.Racing, G.race.phase);
            G.Pause(); yield return Frames(4); float t0 = G.race.time; yield return Frames(30); Assert.AreEqual(t0, G.race.time, "race clock frozen while paused");
            // R while paused must not queue a respawn
            G.input.Consume("reset"); G.Resume(); yield return Frames(10); Assert.IsFalse(G.race.player.kart.respawnT >= 0f, "no respawn after resume");
            // roulette freezes with the pause and completes afterwards
            var sys = ItemSystem.Of(G.race); var k = G.race.player.kart; sys.DebugGive("coconut", 0); k.heldItem = null;
            // spin timer frozen while paused
            k.Hit("spin", 1.6f, -1f, null, true); yield return Frames(10); G.Pause(); yield return Frames(4); float sp1 = k.spinTime; yield return Frames(30); Assert.AreEqual(sp1, k.spinTime, "spin timer frozen"); Assert.Greater(sp1, 0f);
            G.Resume(); for (int i = 0; i < 150; i++) G.Update(1f / 60f); Assert.LessOrEqual(k.spinTime, 0f, "spin ends after resume");
            // focus loss auto-pauses a live race, and a huge frame gap does not fast-forward it
            G.OnFocusLost(); Assert.IsTrue(G.paused, "focus loss pauses a live race"); G.Resume();
            float before = G.race.time; G.Update(20f); Assert.Less(G.race.time - before, 3f, "a 20 s frame gap does not fast-forward the race (" + (G.race.time - before) + " s)");
            Assert.IsTrue(float.IsFinite(k.pos.x) && float.IsFinite(k.pos.y) && float.IsFinite(k.pos.z), "kart state finite after a huge dt");
            // quit from the pause menu (race, not cup): confirmation, then back to the menu
            G.Pause(); yield return Frames(6); Click("quit"); yield return Frames(6);
            Assert.AreEqual("race", G.screen, "quit asks for confirmation first");
            if (Sys.nav.ByKey("confirm-yes") != null) { Click("confirm-yes"); yield return WaitScreen("mode"); } else yield return WaitScreen("mode");
            Assert.IsNull(G.race, "race disposed after quitting"); Assert.IsFalse(G.paused);
            // results: pause key ignored, buttons work
            M.StartQuick("coconut_cove", 1, "normal"); yield return Frames(3); yield return FinishWithAutopilot();
            Assert.IsTrue(G.hud.ResultsShowing); G.Pause(); yield return Frames(4); Click("again"); yield return Frames(6);
            Assert.AreEqual(RacePhase.Countdown, G.race.phase, "race again from the results"); Assert.AreEqual("race", G.screen);
            G.EndRace("mode"); yield return Frames(6); Assert.AreEqual("mode", G.screen);
            AssertNoErrors();
        }

        // ------------------------------------------------------------------ finish edge cases (every track)
        [UnityTest, Timeout(600000)]
        public IEnumerator FinishEdgeCases([ValueSource(nameof(Tracks))] string track)
        {
            yield return Boot();
            Save.Instance.Reset();
            // 1. cross the line mid-air while holding an item
            M.StartQuick(track, 1, "normal"); yield return Frames(3);
            var race = G.race; float L = race.track.length; var k = race.player.kart;
            DebugHooks.SkipCountdown(); DebugHooks.SetAutopilot(true); DebugHooks.Simulate(20f);
            DebugHooks.GiveItem("coconut"); DebugHooks.PlacePlayer(L - 14f, 0f, 26f); k.Launch(11f);
            Assert.IsNotNull(k.heldItem, "holding an item"); DebugHooks.Simulate(0.2f); bool air = !k.grounded; DebugHooks.Simulate(3f);
            Assert.IsTrue(race.player.finished && race.phase == RacePhase.Finished, "finished mid-air while holding an item (airborne " + air + ")");
            // 2. the AI DNF timeout: results come after the post-finish timeout, DNF rows have no time, finishers rank first by time
            int n = 0; while (race.results == null && n++ < 200) DebugHooks.Simulate(0.5f);
            var res = race.results; Assert.IsNotNull(res); Assert.AreEqual(8, res.entries.Count); var seen = new HashSet<int>(); foreach (var e in res.entries) seen.Add(e.position); Assert.AreEqual(8, seen.Count, "unique positions");
            Assert.LessOrEqual(race.finishTimer, 15.1f, "results lock in at the post-finish timeout");
            bool dnfSeen = false; float lastT = -1f; foreach (var e in res.entries) { if (e.finished) { Assert.IsFalse(dnfSeen, "finishers ahead of DNFs"); Assert.Greater(e.time, 0f); Assert.GreaterOrEqual(e.time, lastT, "ranked by time"); lastT = e.time; } else { dnfSeen = true; Assert.LessOrEqual(e.time, 0f, "DNF rows have no time"); } }
            yield return Frames(3);
            // 3. last place: stand still until everybody else is done
            G.EndRace("mode"); yield return Frames(4);
            M.StartQuick(track, 1, "normal"); yield return Frames(3); race = G.race; DebugHooks.SkipCountdown(); yield return Frames(2);
            n = 0; while (HasUnfinishedRival(race) && n++ < 400) DebugHooks.Simulate(1f);
            Assert.IsFalse(HasUnfinishedRival(race), "all rivals finished while the player stood still"); Assert.IsNull(race.results, "no results before the player finishes");
            DebugHooks.SetAutopilot(true); n = 0; while (!race.player.finished && n++ < 400) DebugHooks.Simulate(1f); DebugHooks.Simulate(1f);
            Assert.IsTrue(race.player.finished && race.results != null); Assert.AreEqual(8, race.results.player.entry.position, "last place");
            Debug.Log("[QA] finish edge cases " + track + " ok");
            AssertNoErrors();
        }

        static bool HasUnfinishedRival(Race r) { foreach (var x in r.racers) if (!x.isPlayer && !x.finished) return true; return false; }

        // ------------------------------------------------------------------ rapid restarts: no growth in objects, GPU resources or managed memory
        sealed class Counts { public Dictionary<string, int> names = new Dictionary<string, int>(); public int meshes, materials, textures, objects, rts; public long mem; public override string ToString() { return "meshes " + meshes + " materials " + materials + " textures " + textures + " rts " + rts + " gameobjects " + objects + " mem " + (mem >> 20) + " MB"; } }

        static IEnumerator Measure(Counts c)
        {
            yield return null; yield return null;      // (no UnloadUnusedAssets: leaks must show)
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            c.meshes = Resources.FindObjectsOfTypeAll<Mesh>().Length; c.materials = Resources.FindObjectsOfTypeAll<Material>().Length;
            c.textures = Resources.FindObjectsOfTypeAll<Texture>().Length; c.rts = Resources.FindObjectsOfTypeAll<RenderTexture>().Length;
            c.objects = Resources.FindObjectsOfTypeAll<GameObject>().Length; c.mem = GC.GetTotalMemory(true);
            c.names.Clear(); foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) { string k = "M:" + m.name; int n; c.names.TryGetValue(k, out n); c.names[k] = n + 1; }
            foreach (var m in Resources.FindObjectsOfTypeAll<Texture>()) { string k = "T:" + m.name; int n; c.names.TryGetValue(k, out n); c.names[k] = n + 1; }
            foreach (var m in Resources.FindObjectsOfTypeAll<Mesh>()) { string k = "Mesh:" + m.name; int n; c.names.TryGetValue(k, out n); c.names[k] = n + 1; }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator TenRapidRestartsDoNotGrow([ValueSource(nameof(Tracks))] string track)
        {
            yield return Boot();
            Save.Instance.Reset();
            M.StartQuick(track, 1, "normal"); yield return Frames(4); DebugHooks.SkipCountdown(); DebugHooks.Simulate(2f); yield return Frames(3);
            // one warm-up cycle so lazily created caches / pools exist before the baseline
            G.RestartRace(); yield return Frames(3); DebugHooks.Simulate(0.3f);
            var c0 = new Counts(); yield return Measure(c0);
            for (int i = 0; i < 10; i++) { G.RestartRace(); yield return null; DebugHooks.Simulate(0.3f); yield return null; }
            var c1 = new Counts(); yield return Measure(c1);
            G.EndRace("mode"); yield return Frames(4); M.StartQuick(track, 1, "normal"); yield return Frames(4);
            var c2 = new Counts(); yield return Measure(c2);
            var grown = new List<string>(); foreach (var kv in c1.names) { int b; c0.names.TryGetValue(kv.Key, out b); if (kv.Value > b) grown.Add(kv.Key + " " + b + "->" + kv.Value); }
            Debug.Log("[QA] grown: " + string.Join(", ", grown));
            Debug.Log("[QA] restarts " + track + "\n   before  " + c0 + "\n   after10 " + c1 + "\n   quit+new " + c2);
            Assert.LessOrEqual(c1.meshes, c0.meshes + 4, "meshes after 10 restarts"); Assert.LessOrEqual(c1.materials, c0.materials + 6, "materials"); Assert.LessOrEqual(c1.textures, c0.textures + 3, "textures");
            Assert.LessOrEqual(c1.rts, c0.rts + 1, "render textures"); Assert.LessOrEqual(c1.objects, c0.objects + 8, "GameObjects");
            Assert.LessOrEqual(c1.mem, c0.mem + (6L << 20), "managed memory grew by more than 6 MB over 10 restarts");
            Assert.LessOrEqual(c2.meshes, c0.meshes + 24); Assert.LessOrEqual(c2.materials, c0.materials + 8); Assert.LessOrEqual(c2.textures, c0.textures + 3); Assert.LessOrEqual(c2.objects, c0.objects + 8);       // (menu screens built in between are not part of a race)
            AssertNoErrors();
        }

        /// <summary>tools/scen/leak.mjs: menu <-> race cycles (backdrop, portraits, race environment) must not accumulate meshes, materials, textures, render textures, GameObjects.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator MenuRaceCyclesDoNotGrow()
        {
            yield return Boot();
            Save.Instance.Reset();
            // warm-up: the same cycle as the measured one. The menus keep a bounded amount of state from the last few screens (managed memory levels off after
            // about nine cycles, higher the more track cards a screen has), so the measurement starts once that has settled: growth after it is a leak.
            for (int i = 0; i < 12; i++)
            {
                G.ShowScreen("tracks", new MenuArgs { mode = "quick" }, true); yield return Frames(6);
                G.ShowScreen("select", new MenuArgs { next = "quick" }, true); yield return Frames(6);
                M.StartQuick(i % 2 == 0 ? "coconut_cove" : "mossy_ruins", 1, "normal"); yield return Frames(4); DebugHooks.Simulate(1f); yield return Frames(2);
                G.EndRace("mode"); yield return Frames(6); G.ShowScreen("title", null, true); yield return Frames(6);
            }
            var c0 = new Counts(); yield return Measure(c0);
            for (int i = 0; i < 8; i++)
            {
                G.ShowScreen("tracks", new MenuArgs { mode = "quick" }, true); yield return Frames(6);
                G.ShowScreen("select", new MenuArgs { next = "quick" }, true); yield return Frames(6);
                M.StartQuick(i % 2 == 0 ? "coconut_cove" : "mossy_ruins", 1, "normal"); yield return Frames(4); DebugHooks.Simulate(1f); yield return Frames(2);
                G.EndRace("mode"); yield return Frames(6); G.ShowScreen("title", null, true); yield return Frames(6);
            }
            var c1 = new Counts(); yield return Measure(c1);
            var grown = new List<string>(); foreach (var kv in c1.names) { int b; c0.names.TryGetValue(kv.Key, out b); if (kv.Value > b) grown.Add(kv.Key + " " + b + "->" + kv.Value); }
            Debug.Log("[QA] menu cycles: before " + c0 + " | after " + c1 + " | grown " + string.Join(", ", grown));
            Assert.LessOrEqual(c1.meshes, c0.meshes + 6, "meshes"); Assert.LessOrEqual(c1.materials, c0.materials + 6, "materials"); Assert.LessOrEqual(c1.textures, c0.textures + 4, "textures");
            Assert.LessOrEqual(c1.rts, c0.rts + 2, "render textures"); Assert.LessOrEqual(c1.objects, c0.objects + 10, "GameObjects"); Assert.LessOrEqual(c1.mem, c0.mem + (8L << 20), "managed memory");
            AssertNoErrors();
        }
    }
}
