using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Full headless races with items (port of tools/itemrace.mjs): everyone on AI incl. the player's autopilot, every difficulty, several seeds.</summary>
    public class ItemsRaceTests
    {
        sealed class Stats
        {
            public int finished, pickups, ready, uses, aiUses, playerUses, hits, blocks, abilities, aiAbilities, respawns, stuck;
            public readonly Dictionary<string, int> use = new Dictionary<string, int>(), abil = new Dictionary<string, int>(), hit = new Dictionary<string, int>();
            public float raceTime, playerDisabled, playerRacing; public bool results;
            public void Bump(Dictionary<string, int> d, string k) { int n; d.TryGetValue(k ?? "?", out n); d[k ?? "?"] = n + 1; }
        }

        static Stats RunRace(string diff, int seed, string track = "coconut_cove", int laps = 3)
        {
            ItemSystem.Register();
            var st = new Stats(); Race race = null; var offs = new List<Action>();
            var race0 = new Race(new RaceOptions { track = track, laps = laps, difficulty = diff, autopilot = true, seed = seed });
            race = race0;
            Func<EvData, bool> mine = d => d.race == race0;
            offs.Add(Events.Bus.On("item:pickup", d => { if (mine(d)) st.pickups++; }));
            offs.Add(Events.Bus.On("item:ready", d => { if (mine(d)) st.ready++; }));
            offs.Add(Events.Bus.On("item:use", d => { if (!mine(d)) return; st.uses++; if (d.kart.isPlayer) st.playerUses++; else st.aiUses++; st.Bump(st.use, d.item); }));
            offs.Add(Events.Bus.On("item:hit", d => { if (mine(d)) { st.hits++; st.Bump(st.hit, d.item); } }));
            offs.Add(Events.Bus.On("item:block", d => { if (mine(d)) st.blocks++; }));
            offs.Add(Events.Bus.On("ability:use", d => { if (!mine(d)) return; st.abilities++; if (!d.kart.isPlayer) st.aiAbilities++; st.Bump(st.abil, d.name); }));
            offs.Add(Events.Bus.On("respawn", d => { if (mine(d)) st.respawns++; }));
            race.cdRemaining = 0.001f;
            var lastD = new float[race.racers.Count]; var lastT = new float[race.racers.Count]; var stuck = new HashSet<string>();
            var player = race.player.kart;
            while (race.results == null && race.time < 420f)
            {
                for (int i = 0; i < 12; i++)
                {
                    race.Simulate(1f / 6f);
                    if (race.phase != RacePhase.Countdown && !race.player.finished) { st.playerRacing += 1f / 6f; if (player.spinTime > 0f || player.stunTime > 0f) st.playerDisabled += 1f / 6f; }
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
            st.stuck = stuck.Count; st.raceTime = race.time; st.results = race.results != null;
            foreach (var o in offs) o();
            return st;
        }

        static string Fmt(Dictionary<string, int> d) { var l = new List<string>(); foreach (var kv in d) l.Add(kv.Key + ":" + kv.Value); l.Sort(); return string.Join(" ", l); }

        [Test]
        public void ThreeLapRacesAtEveryDifficultyFinishWithItemsInUse()
        {
            var allUse = new Dictionary<string, int>(); var allAbil = new Dictionary<string, int>();
            float disabled = 0f, racing = 0f; int races = 0;
            foreach (var diff in new[] { "easy", "normal", "hard" })
                for (int seed = 1; seed <= 3; seed++)
                {
                    var st = RunRace(diff, seed); races++;
                    Debug.Log("ITEMRACE [" + diff + " seed " + seed + "] race " + st.raceTime.ToString("F0") + "s results=" + st.results + " finished=" + st.finished + "/8 stuck=" + st.stuck +
                        "\n   pickups " + st.pickups + " ready " + st.ready + " use " + st.uses + " (ai " + st.aiUses + ", player " + st.playerUses + ") hits " + st.hits + " blocks " + st.blocks + " abilities " + st.abilities + " (ai " + st.aiAbilities + ") respawns " + st.respawns +
                        "\n   uses " + Fmt(st.use) + "  hits " + Fmt(st.hit) + "  abilities " + Fmt(st.abil) + "  player disabled " + (100f * st.playerDisabled / Mathf.Max(1f, st.playerRacing)).ToString("F1") + "%");
                    Assert.IsTrue(st.results, diff + " " + seed + ": results appear"); Assert.AreEqual(8, st.finished, diff + " " + seed + ": all finish"); Assert.AreEqual(0, st.stuck, diff + " " + seed + ": nobody stuck");
                    Assert.Greater(st.aiUses, 0, diff + " " + seed + ": AI use items"); Assert.Greater(st.pickups, 8, "boxes are picked up"); Assert.Greater(st.hits, 0, "items hit somebody");
                    foreach (var kv in st.use) { int n; allUse.TryGetValue(kv.Key, out n); allUse[kv.Key] = n + kv.Value; }
                    foreach (var kv in st.abil) { int n; allAbil.TryGetValue(kv.Key, out n); allAbil[kv.Key] = n + kv.Value; }
                    disabled += st.playerDisabled; racing += st.playerRacing;
                }
            foreach (var id in ItemData.Ids) Assert.Greater(allUse.ContainsKey(id) ? allUse[id] : 0, 0, "item used somewhere: " + id);
            foreach (var a in ItemData.Abilities) Assert.Greater(allAbil.ContainsKey(a.id) ? allAbil[a.id] : 0, 0, "ability used somewhere: " + a.id);
            float share = disabled / Mathf.Max(1f, racing);
            Debug.Log("ITEMRACE total over " + races + " races: uses " + Fmt(allUse) + " | abilities " + Fmt(allAbil) + " | player spun/stunned " + (100f * share).ToString("F1") + "% of racing time (web ~5-8%)");
            Assert.Greater(share, 0.02f); Assert.Less(share, 0.14f);
        }

        [Test]
        public void StepsAllocateLittleMemoryWhileItemsRun()
        {
            ItemSystem.Register();
            var race = new Race(new RaceOptions { track = "coconut_cove", laps = 3, difficulty = "normal", autopilot = true, seed = 5 });
            race.cdRemaining = 0.001f; race.Simulate(20f);             // warm up (JIT, pools, first entities)
            long before = GC.GetTotalMemory(false); int gc0 = GC.CollectionCount(0);
            race.Simulate(30f);
            long grown = GC.GetTotalMemory(false) - before; int steps = 30 * 60;
            Debug.Log("ITEMS alloc: " + grown + " bytes managed growth over " + steps + " steps (" + (grown / (float)steps).ToString("F1") + " B/step), gen0 collections " + (GC.CollectionCount(0) - gc0));
            Assert.Less(grown / (float)steps, 600f, "a handful of event / entity objects per item use only");
        }

        [Test]
        public void RacesAreDeterministicPerSeed()
        {
            var a = RunRace("normal", 4, laps: 2); var b = RunRace("normal", 4, laps: 2);
            Assert.AreEqual(a.uses, b.uses); Assert.AreEqual(a.hits, b.hits); Assert.AreEqual(a.pickups, b.pickups); Assert.AreEqual(Fmt(a.use), Fmt(b.use));
        }
    }
}
