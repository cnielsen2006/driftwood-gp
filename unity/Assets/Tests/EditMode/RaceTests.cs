using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Headless full races on Coconut Cove (the equivalent of the web balance probe: 8 AI, items off, seed 11). Web clean lap means:
    /// easy 41.4, normal 37.9, hard 34.9 s (docs/DESIGN.md).</summary>
    public class RaceTests
    {
        static Race RunRace(string diff, int seed, int laps = 3)
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.AllAi(diff, seed), laps = laps, difficulty = diff, seed = seed, items = false });
            race.cdRemaining = 0.001f;
            float t = 0;
            while (race.results == null && t < 600f) { race.Simulate(0.5f); t += 0.5f; bool all = true; foreach (var r in race.racers) if (!r.finished) all = false; if (all) break; }
            return race;
        }

        static float MeanLap(Race race)
        {
            float sum = 0; int n = 0;
            foreach (var r in race.racers) for (int i = 1; i < r.lapTimes.Count; i++) { sum += r.lapTimes[i]; n++; }
            return sum / Mathf.Max(1, n);
        }

        [TestCase("easy", 41.4f)]
        [TestCase("normal", 37.9f)]
        [TestCase("hard", 34.9f)]
        public void AllEightFinishWithWebLapTimes(string diff, float webLap)
        {
            var race = RunRace(diff, 11);
            int finished = 0; foreach (var r in race.racers) if (r.finished) finished++;
            Assert.AreEqual(8, finished, "all 8 AI finish");
            Assert.NotNull(race.results);
            float mean = MeanLap(race);
            Debug.Log("RACE " + diff + " meanLap=" + mean.ToString("F2") + " (web " + webLap + ")");
            Assert.AreEqual(webLap, mean, 1.2f, "mean clean AI lap (laps 2+) matches the web game");
            foreach (var r in race.racers) Assert.AreEqual(3, r.lapsDone, r.name + " laps");
        }

        [Test]
        public void LapTimesAreOrderedByDifficulty()
        {
            float easy = MeanLap(RunRace("easy", 11)), normal = MeanLap(RunRace("normal", 11)), hard = MeanLap(RunRace("hard", 11));
            Assert.Greater(easy, normal + 1.5f); Assert.Greater(normal, hard + 1.5f);
        }

        [Test]
        public void SkippingTheWaitAfterTheFinishGivesTheSameResultsAsWaiting()
        {
            System.Func<Race> start = () => { var r = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("normal"), laps = 1, difficulty = "normal", seed = 3, autopilot = true, items = true }); r.cdRemaining = 0.001f; return r; };
            var waited = start(); waited.Simulate(400f); Assert.NotNull(waited.results);
            var skipped = start();
            Assert.IsFalse(skipped.SkipToResults(), "nothing to skip during the countdown"); skipped.Simulate(5f); Assert.IsFalse(skipped.SkipToResults(), "nothing to skip while the player is racing");
            Assert.IsNull(skipped.results);
            int guard = 0; while (!skipped.player.finished && guard++ < 60 * 400) skipped.Step(1f / 60f, null);
            Assert.AreEqual(RacePhase.Finished, skipped.phase);
            if (skipped.results == null) { int before = skipped.simSteps; Assert.IsTrue(skipped.SkipToResults(), "skips"); Assert.LessOrEqual(skipped.simSteps - before, Mathf.CeilToInt((Cfg.Race.postFinishTimeout + 1f) * 60f), "bounded fast-forward"); }
            Assert.NotNull(skipped.results); Assert.IsFalse(skipped.SkipToResults(), "only once");
            Assert.AreEqual(waited.results.entries.Count, skipped.results.entries.Count);
            for (int i = 0; i < waited.results.entries.Count; i++)
            {
                var a = waited.results.entries[i]; var b = skipped.results.entries[i];
                Assert.AreEqual(a.racerId, b.racerId, "same order at place " + (i + 1)); Assert.AreEqual(a.finished, b.finished); Assert.AreEqual(a.time, b.time, 1e-4f); Assert.AreEqual(a.points, b.points);
            }
            Assert.AreEqual(waited.results.player.coinsTotal, skipped.results.player.coinsTotal);
            waited.Dispose(); skipped.Dispose();
        }

        [Test]
        public void ResultsArePointsAndCoinBonusAndUniquePositions()
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("normal"), difficulty = "normal", seed = 3, autopilot = true, items = false });
            race.cdRemaining = 0.001f; race.Simulate(400f);
            Assert.NotNull(race.results, "results lock in"); var res = race.results;
            Assert.AreEqual(8, res.entries.Count);
            var seen = new HashSet<int>(); foreach (var e in res.entries) { Assert.IsTrue(seen.Add(e.position)); Assert.AreEqual(Cfg.Race.points[e.position - 1], e.points); }
            Assert.NotNull(res.player); Assert.AreEqual(Cfg.Race.finishBonusCoins[res.player.entry.position - 1], res.player.coinBonus);
            Assert.AreEqual(res.player.coinsCollected + res.player.coinBonus, res.player.coinsTotal);
            Assert.AreEqual(3, res.player.lapTimes.Count, "three recorded laps");
            Assert.Greater(res.player.coinsCollected, 10, "the autopilot picks up coins along the line");
        }

        [Test]
        public void EventsFireInOrder()
        {
            var log = new List<string>();
            var offs = new List<System.Action>
            {
                Events.Bus.On("countdown", d => log.Add("c" + d.n)), Events.Bus.On("go", d => log.Add("go")),
                Events.Bus.On("lap", d => { if (d.racer.isPlayer) log.Add("lap" + d.lap); }), Events.Bus.On("finish", d => { if (d.racer.isPlayer) log.Add("fin"); }), Events.Bus.On("results", d => log.Add("res")),
            };
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("easy"), seed = 2, autopilot = true, laps = 2, items = false });
            race.Simulate(300f);
            foreach (var o in offs) o();
            Assert.AreEqual("c3,c2,c1,go,lap1,lap2,fin,res", string.Join(",", log));
        }

        [Test]
        public void EntitiesRunEachStepAndCanBeRemoved()
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("easy"), items = false });
            var e = new CountingEntity(); race.AddEntity(e);
            race.Simulate(1f); Assert.AreEqual(60, e.count);
            race.RemoveEntity(e); race.Simulate(1f); Assert.AreEqual(60, e.count);
        }

        sealed class CountingEntity : IRaceEntity { public int count; public void Update(float dt, Race race) { count++; } }

        [Test]
        public void ItemBoxesAreExposedAsDataForTheItemsAgent()
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("easy"), items = true });
            Assert.AreEqual(16, race.itemBoxes.Count); Assert.IsTrue(race.itemBoxes[0].active);
            Assert.AreEqual(race.track.itemBoxes[5].pos, race.itemBoxes[5].pos);
        }

        [Test]
        public void RosterBuilderMatchesTheMenuFlow()
        {
            var rivals = Roster.BuildRivals("dune_hopper", "pepper", "normal", 11);
            Assert.AreEqual(7, rivals.Count);
            foreach (var r in rivals) { Assert.AreNotEqual("pepper", r.driverId); Assert.AreNotEqual("dune_hopper", r.kartId); Assert.GreaterOrEqual(r.aiSkill, 0.95f); Assert.LessOrEqual(r.aiSkill, 1f); }
            Assert.AreEqual("Marlow", rivals[0].name, "short name drops the title");
        }

        [Test]
        public void SeedsAndMathMatchTheWebImplementation()
        {
            var r = new Rng(1); Assert.AreEqual(0.62707394, r.Next(), 1e-7); Assert.AreEqual(0.00273572, r.Next(), 1e-7); Assert.AreEqual(0.52744704, r.Next(), 1e-7);
            var r2 = new Rng(12345); Assert.AreEqual(0.97972827, r2.Next(), 1e-7); Assert.AreEqual(0.30675226, r2.Next(), 1e-7);
            var n = new ValueNoise(1 * 97 + 3);
            Assert.AreEqual(0.55877847, n.Noise(1.5, 2.25), 1e-6); Assert.AreEqual(0.30122889, n.Noise(-3.2, 7.7), 1e-6);
            Assert.AreEqual(0.53105145, n.Fbm(0.3, 0.6, 4), 1e-6); Assert.AreEqual(0.47559867, n.Fbm(-5.5, 9.1, 3), 1e-6);
            Assert.AreEqual(0.55877847, new ValueNoise(1 * 97 + 3).Noise(1.5, 2.25), 1e-6, "web-space noise");
        }
    }
}
