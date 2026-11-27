using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>The "junior" difficulty (Unity-only, for young players): slower karts for everyone, gentle rivals, short hits on the player.</summary>
    public class JuniorTests
    {
        static readonly string[] Tracks = { "coconut_cove", "mossy_ruins", "lantern_pier", "cinder_peak", "glacier_bay", "wreckers_reef" };

        static Race RunAi(string track, string diff, int seed, int laps = 2)
        {
            var race = new Race(new RaceOptions { track = track, racers = Roster.AllAi(diff, seed), laps = laps, difficulty = diff, seed = seed, items = false });
            race.cdRemaining = 0.001f;
            float t = 0;
            while (race.results == null && t < 900f) { race.Simulate(0.5f); t += 0.5f; bool all = true; foreach (var r in race.racers) if (!r.finished) all = false; if (all) break; }
            return race;
        }

        static float MeanLap(Race race)
        {
            float sum = 0; int n = 0;
            foreach (var r in race.racers) for (int i = 1; i < r.lapTimes.Count; i++) { sum += r.lapTimes[i]; n++; }
            return sum / Mathf.Max(1, n);
        }

        [Test]
        public void JuniorRivalsFinishEveryTrackAndAreClearlySlowerThanEasy()
        {
            var bad = new List<string>();
            foreach (var track in Tracks)
            {
                var j = RunAi(track, "junior", 11); var e = RunAi(track, "easy", 11);
                int fin = 0, respawns = 0; foreach (var r in j.racers) { if (r.finished) fin++; }
                float lj = MeanLap(j), le = MeanLap(e);
                Debug.Log("JUNIOR " + track + ": lap " + lj.ToString("F1") + " s (easy " + le.ToString("F1") + " s), finished " + fin + "/8, respawns " + respawns);
                if (fin != 8) bad.Add(track + ": only " + fin + " of 8 junior rivals finish");
                if (!(lj > le * 1.12f)) bad.Add(track + ": junior lap " + lj + " is not clearly slower than easy " + le);
                if (!(lj < le * 1.6f)) bad.Add(track + ": junior lap " + lj + " is unreasonably slow (stuck karts?) vs easy " + le);
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void EveryKartIsSlowerAndThePlayerGetsTheAssists()
        {
            var normal = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("normal"), difficulty = "normal", items = false });
            var junior = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.BuildDefault("junior"), difficulty = "junior", items = false });
            float k = Cfg.AI.junior.kartSpeed;
            Assert.Less(k, 0.95f);
            for (int i = 0; i < normal.karts.Count; i++)
                Assert.AreEqual(normal.karts[i].stats.maxSpeed * k, junior.karts[i].stats.maxSpeed, 1e-3f, "top speed of kart " + i);
            var p = junior.player.kart;
            Assert.AreEqual(Cfg.AI.junior.playerHit, p.hitScale, 1e-6f);
            Assert.GreaterOrEqual(p.stats.offroad, Cfg.AI.junior.playerOffroad);
            foreach (var kart in junior.karts) if (!kart.isPlayer) Assert.AreEqual(1f, kart.hitScale, "rivals take full-length hits");
            Assert.AreEqual(1f, normal.player.kart.hitScale, "other difficulties are untouched");
            // a spin on the player is shortened, explicit and default durations alike
            p.Hit("spin", 2f); Assert.AreEqual(2f * Cfg.AI.junior.playerHit, p.spinTime, 1e-4f);
            p.spinTime = 0f; p.invulnTime = 0f;
            p.Hit("stun"); Assert.AreEqual(1.2f * Cfg.AI.junior.playerHit, p.stunTime, 1e-4f);
        }

        sealed class ItemStats { public int aiUses, finished, stuck; public float disabled, racing; public bool results; }

        static ItemStats RunItems(string diff, int seed)
        {
            ItemSystem.Register();
            var st = new ItemStats(); var offs = new List<Action>();
            var race = new Race(new RaceOptions { track = "coconut_cove", laps = 3, difficulty = diff, autopilot = true, seed = seed });
            offs.Add(Events.Bus.On("item:use", d => { if (d.race == race && !d.kart.isPlayer) st.aiUses++; }));
            race.cdRemaining = 0.001f;
            var player = race.player.kart; var lastD = new float[race.racers.Count]; var lastT = new float[race.racers.Count]; var stuck = new HashSet<string>();
            while (race.results == null && race.time < 600f)
            {
                for (int i = 0; i < 12; i++)
                {
                    race.Simulate(1f / 6f);
                    if (race.phase != RacePhase.Countdown && !race.player.finished) { st.racing += 1f / 6f; if (player.spinTime > 0f || player.stunTime > 0f) st.disabled += 1f / 6f; }
                }
                for (int i = 0; i < race.racers.Count; i++)
                {
                    var r = race.racers[i];
                    if (r.finished || r.kart.respawnT >= 0f) { lastD[i] = r.dist; lastT[i] = race.time; continue; }
                    if (r.dist - lastD[i] > 6f) { lastD[i] = r.dist; lastT[i] = race.time; }
                    else if (race.time - lastT[i] > 14f) stuck.Add(r.name);
                }
            }
            foreach (var r in race.racers) if (r.finished) st.finished++;
            st.stuck = stuck.Count; st.results = race.results != null;
            foreach (var o in offs) o();
            return st;
        }

        [Test]
        public void JuniorRivalsUseFewerItemsAndRarelyStopThePlayer()
        {
            int usesJ = 0, usesE = 0; float disJ = 0, racJ = 0, disE = 0, racE = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var j = RunItems("junior", seed); var e = RunItems("easy", seed);
                Assert.IsTrue(j.results, "junior seed " + seed + ": results appear");   // (the autopilot is far quicker than junior rivals: the post-finish timeout ends the race before all of them are home)
                Assert.AreEqual(0, j.stuck, "junior seed " + seed + ": nobody stuck");
                usesJ += j.aiUses; usesE += e.aiUses; disJ += j.disabled; racJ += j.racing; disE += e.disabled; racE += e.racing;
            }
            float shareJ = disJ / Mathf.Max(1f, racJ), shareE = disE / Mathf.Max(1f, racE);
            Debug.Log("JUNIOR items over 4 races: rival uses " + usesJ + " (easy " + usesE + "), player spun/stunned " + (100f * shareJ).ToString("F1") + "% of the race (easy " + (100f * shareE).ToString("F1") + "%)");
            Assert.Greater(usesJ, 0, "junior rivals still use items now and then");
            Assert.Less(usesJ, usesE * 0.75f, "junior rivals use clearly fewer items than easy ones");
            Assert.Less(shareJ, shareE * 0.6f, "the junior player loses far less time to hits");
        }

        [Test]
        public void JuniorIsAKnownDifficultyEverywhere()
        {
            Assert.AreSame(Cfg.AI.junior, Cfg.AI.Get("junior"));
            Assert.Contains("junior", SaveCodec.Difficulties);
            Assert.AreEqual("junior", DriftwoodGP.Menus.Meta.Difficulties[0], "listed first (easiest)");
            Assert.AreEqual("Junior", DriftwoodGP.Menus.Meta.Diff("junior").name);
            Save.UseInMemory();
            Save.Instance.RecordCup("sandcastle", "junior", 1);
            Assert.NotNull(Save.Instance.CupResult("sandcastle", "junior"));
            Assert.AreEqual("gold", Save.Instance.CupResult("sandcastle", "junior").trophy);
            Save.UseInMemory();
        }
    }
}
