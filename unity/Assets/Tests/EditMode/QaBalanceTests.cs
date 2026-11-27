using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>
    /// Balance parity with the web game (tools/balance.mjs): AI lap times per track x difficulty (web numbers measured with `node tools/balance.mjs --seeds 3`:
    /// clean = 8 AI, no items, seed 11; items = 8 AI with items on, mean over seeds 1-6 from the same web build), difficulty ordering, everybody finishes, the
    /// field spreads out, hazards hit AI karts now and then and items hurt them.
    /// </summary>
    public class QaBalanceTests
    {
        static readonly string[] Tracks = QaTrackTests.Tracks, Diffs = { "easy", "normal", "hard" };
        // web clean AI lap (laps 2+, seed 11): [track][easy, normal, hard]
        static readonly Dictionary<string, float[]> WebClean = new Dictionary<string, float[]>
        {
            { "coconut_cove", new[] { 41.39f, 37.91f, 34.91f } }, { "mossy_ruins", new[] { 49.06f, 45.43f, 42.00f } }, { "lantern_pier", new[] { 40.09f, 36.68f, 34.59f } },
            { "cinder_peak", new[] { 52.33f, 46.81f, 43.18f } }, { "glacier_bay", new[] { 46.53f, 42.35f, 39.55f } }, { "wreckers_reef", new[] { 52.73f, 48.11f, 44.11f } },
        };

        // web, items ON, 8 AI, mean lap (laps 2+) over seeds 1-6 (same probe with items: true): [track][easy, normal, hard]
        static readonly Dictionary<string, float[]> WebItems = new Dictionary<string, float[]>
        {
            { "coconut_cove", new[] { 44.02f, 41.64f, 38.51f } }, { "mossy_ruins", new[] { 51.54f, 48.29f, 45.63f } }, { "lantern_pier", new[] { 42.67f, 40.36f, 38.23f } },
            { "cinder_peak", new[] { 54.63f, 50.26f, 47.07f } }, { "glacier_bay", new[] { 49.68f, 46.29f, 43.82f } }, { "wreckers_reef", new[] { 56.00f, 51.43f, 48.71f } },
        };

        const string NL = "\n";
        sealed class Run { public float lap, finishMean, spread; public int finished, hazardHits, itemHits, respawns, stuck, playerPos; public bool results; }

        static float MeanLap(Race race)
        {
            float sum = 0f; int n = 0; foreach (var r in race.racers) for (int i = 1; i < r.lapTimes.Count; i++) { sum += r.lapTimes[i]; n++; }
            return n > 0 ? sum / n : 0f;
        }

        static Run Go(string track, string diff, int seed, bool items, bool humanAutopilot)
        {
            ItemSystem.Register();
            var race = new Race(new RaceOptions { track = track, racers = humanAutopilot ? null : Roster.AllAi(diff, seed), laps = 3, difficulty = diff, seed = seed, items = items, autopilot = humanAutopilot });
            var run = new Run(); var offs = new List<Action>();
            offs.Add(Events.Bus.On("hit", d => { if (d.racer != null && d.racer.kart != null && (d.source == "lava_burst" || d.source == "penguin" || d.source == "cannonball") && d.racer.kart != null) run.hazardHits++; }));
            offs.Add(Events.Bus.On("item:hit", d => { if (d.race == race) run.itemHits++; }));
            offs.Add(Events.Bus.On("respawn", d => { if (d.race == race) run.respawns++; }));
            race.cdRemaining = 0.001f; float t = 0f;
            while (race.results == null && t < 600f) { race.Simulate(0.5f); t += 0.5f; }
            foreach (var o in offs) o();
            run.results = race.results != null; run.lap = MeanLap(race);
            float mn = 1e9f, mx = 0f, sum = 0f; foreach (var r in race.racers) { if (r.finished) run.finished++; float ft = r.finished ? r.finishTime : 999f; mn = Mathf.Min(mn, ft); mx = Mathf.Max(mx, ft); sum += ft; }
            run.finishMean = sum / race.racers.Count; run.spread = mx - mn; if (race.player != null) run.playerPos = race.player.position;
            race.Dispose();
            return run;
        }

        [Test]
        public void CleanAiLapTimesMatchTheWebGameOnAllSixTracksAndAreOrderedByDifficulty()
        {
            var sb = new StringBuilder("clean AI lap (laps 2+, seed 11, no items): unity vs web\n"); var bad = new List<string>();
            foreach (var track in Tracks)
            {
                var laps = new float[3];
                for (int d = 0; d < 3; d++)
                {
                    var r = Go(track, Diffs[d], 11, false, false); laps[d] = r.lap; float web = WebClean[track][d]; float pct = (r.lap / web - 1f) * 100f;
                    sb.Append(string.Format("  {0,-14} {1,-6} unity {2,6:F2}  web {3,6:F2}  {4:+0.0;-0.0}%  finished {5}/8\n", track, Diffs[d], r.lap, web, pct, r.finished));
                    if (Mathf.Abs(pct) > 4f) bad.Add(track + " " + Diffs[d] + " " + pct.ToString("F1") + "%");
                    if (r.finished != 8) bad.Add(track + " " + Diffs[d] + " only " + r.finished + " finished");
                }
                if (!(laps[0] > laps[1] + 0.3f && laps[1] > laps[2] + 0.3f)) bad.Add(track + " lap times not ordered easy > normal > hard: " + string.Join(" ", laps));
            }
            Debug.Log(sb.ToString()); TestContext.WriteLine(sb.ToString());
            Assert.AreEqual(0, bad.Count, "lap-time parity: " + string.Join("; ", bad));
        }

        /// <summary>Items on, everyone on AI: lap times a touch slower than clean (items hit), still near the web's numbers for the same set-up.</summary>
        [Test]
        public void AiRacesWithItemsOnFinishWithASaneSpreadAndHazardsHitAiKartsSometimes()
        {
            var sb = new StringBuilder("AI field with items on (mean of seeds 1-3): lap / finish mean / finish spread / item hits / hazard hits\n"); var bad = new List<string>(); int hazardsTotal = 0;
            foreach (var track in Tracks)
                foreach (var diff in Diffs)
                {
                    float lap = 0, fin = 0, spr = 0; int ih = 0, hz = 0, rs = 0;
                    for (int seed = 1; seed <= 3; seed++)
                    {
                        var r = Go(track, diff, seed, true, false);
                        if (r.finished != 8) bad.Add(track + " " + diff + " seed " + seed + ": " + r.finished + "/8 finished");
                        lap += r.lap / 3f; fin += r.finishMean / 3f; spr += r.spread / 3f; ih += r.itemHits; hz += r.hazardHits; rs += r.respawns;
                    }
                    hazardsTotal += hz;
                    sb.Append(string.Format("  {0,-14} {1,-6} lap {2,6:F2}  finish {3,6:F1}  spread {4,5:F1}  itemHits {5,3}  hazardHits {6,2}  respawns {7}\n", track, diff, lap, fin, spr, ih, hz, rs));
                    if (spr < 1.5f || spr > 40f) bad.Add(track + " " + diff + " finishing spread " + spr.ToString("F1") + " s");
                    if (ih < 20) bad.Add(track + " " + diff + " only " + ih + " item hits");
                    if (rs > 6) bad.Add(track + " " + diff + " " + rs + " respawns in 3 races");
                }
            Debug.Log(sb.ToString()); TestContext.WriteLine(sb.ToString());
            Assert.Greater(hazardsTotal, 0, "hazards (lava, penguins, cannons) catch an AI kart now and then");
            Assert.AreEqual(0, bad.Count, string.Join("; ", bad));
        }

        [Test]
        public void AiLapTimesWithItemsOnMatchTheWebGame()
        {
            var sb = new StringBuilder("AI lap with items on (mean of seeds 1-6): unity vs web" + NL); var bad = new List<string>();
            foreach (var track in Tracks)
                for (int d = 0; d < 3; d++)
                {
                    float lap = 0f; for (int seed = 1; seed <= 6; seed++) lap += Go(track, Diffs[d], seed, true, false).lap / 6f;
                    float web = WebItems[track][d], pct = (lap / web - 1f) * 100f;
                    sb.Append(string.Format("  {0,-14} {1,-6} unity {2,6:F2}  web {3,6:F2}  {4:+0.0;-0.0}%" + NL, track, Diffs[d], lap, web, pct));
                    if (Mathf.Abs(pct) > 3.5f) bad.Add(track + " " + Diffs[d] + " " + pct.ToString("F1") + "%");
                }
            Debug.Log(sb.ToString()); TestContext.WriteLine(sb.ToString());
            Assert.AreEqual(0, bad.Count, "with items on: " + string.Join("; ", bad));
        }

        /// <summary>The player's autopilot among 7 rivals with items and rubber-banding: the results appear when the player finishes (like the web), nobody respawns repeatedly.</summary>
        [Test]
        public void AutopilotPlayerFieldRacesOnEveryTrack()
        {
            var sb = new StringBuilder("autopilot player + 7 AI, items on: positions per seed\n"); var bad = new List<string>();
            foreach (var track in Tracks)
                foreach (var diff in Diffs)
                {
                    var pos = new List<int>();
                    for (int seed = 1; seed <= 3; seed++)
                    {
                        var r = Go(track, diff, seed * 7 + 3, true, true); pos.Add(r.playerPos);
                        if (!r.results || r.playerPos < 1 || r.finished < 1) bad.Add(track + " " + diff + " seed " + seed + ": race did not end with the player finishing");
                        if (r.respawns > 4) bad.Add(track + " " + diff + " seed " + seed + ": " + r.respawns + " respawns");
                    }
                    sb.Append("  " + track.PadRight(14) + " " + diff.PadRight(6) + " " + string.Join(",", pos) + "\n");
                }
            Debug.Log(sb.ToString()); TestContext.WriteLine(sb.ToString());
            Assert.AreEqual(0, bad.Count, string.Join("; ", bad));
        }
    }
}
