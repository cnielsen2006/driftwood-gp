using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Mossy Ruins (jungle) and Lantern Pier (night): geometry vs the web game, bridge-crossing queries, headless AI races, environment build.
    /// Web clean AI lap means (laps 2+, 8 AI, items off, seed 11): Mossy Ruins 49.1 / 45.4 / 41.6 s, Lantern Pier 40.1 / 36.7 / 34.6 s (easy / normal / hard).</summary>
    public class TracksATests
    {
        [Test]
        public void TracksAndThemesAreRegistered()
        {
            Assert.IsTrue(TrackRegistry.Has("mossy_ruins")); Assert.IsTrue(TrackRegistry.Has("lantern_pier"));
            Assert.IsTrue(TrackRegistry.Info("mossy_ruins").available); Assert.IsTrue(TrackRegistry.Info("lantern_pier").available);
            Assert.IsTrue(Themes.Has("jungle")); Assert.IsTrue(Themes.Has("night"));
            Assert.AreEqual("jungle", Themes.Get("jungle").id); Assert.AreEqual("night", Themes.Get("night").id);
        }

        [Test]
        public void LengthsMatchTheWebGame()
        {
            var m = new Track(TrackRegistry.Get("mossy_ruins")); var l = new Track(TrackRegistry.Get("lantern_pier"));
            Debug.Log("LEN mossy=" + m.length + " N=" + m.N + "  lantern=" + l.length + " N=" + l.N);
            Assert.AreEqual(1123.3f, m.length, 0.5f); Assert.AreEqual(958.9f, l.length, 0.5f);
            Assert.AreEqual(3, m.laps); Assert.AreEqual(3, l.laps);
            // web bounds (mirrored x): mossy x -172.03..214.04, z -112.67..99.48; lantern x -112.06..198.03, z -60.03..112.03
            Assert.AreEqual(-214.04f, m.bounds.minX, 0.2f); Assert.AreEqual(172.03f, m.bounds.maxX, 0.2f); Assert.AreEqual(-112.67f, m.bounds.minZ, 0.2f); Assert.AreEqual(99.48f, m.bounds.maxZ, 0.2f);
            Assert.AreEqual(-198.03f, l.bounds.minX, 0.2f); Assert.AreEqual(112.06f, l.bounds.maxX, 0.2f); Assert.AreEqual(-60.03f, l.bounds.minZ, 0.2f); Assert.AreEqual(112.03f, l.bounds.maxZ, 0.2f);
        }

        [Test]
        public void DeckSectionsAreElevatedAndTerrainIsLayeredOnMossyRuins()
        {
            var t = new Track(TrackRegistry.Get("mossy_ruins"));
            Assert.IsTrue(t.def.terrain.layered);
            Assert.AreEqual("bridge", t.StyleAt(675)); Assert.AreEqual("bridge", t.StyleAt(136)); Assert.AreEqual("default", t.StyleAt(300));
            Assert.Greater(t.pierW[(int)(675 / t.ds)], 0.5f); Assert.Less(t.pierW[(int)(300 / t.ds)], 0.5f);
            // the bridge deck sits well above the lower road it crosses (s ~ 69)
            float best = 1e9f, dy = 0f;     // closest approach of the bridge stretch (s 650-700) to the lower road (s 50-90)
            for (float s1 = 650f; s1 <= 700f; s1 += 1.5f) for (float s2 = 50f; s2 <= 90f; s2 += 1.5f)
                {
                    var a = t.FrameAt(s1); var b = t.FrameAt(s2); float d = Mathf.Sqrt((a.pos.x - b.pos.x) * (a.pos.x - b.pos.x) + (a.pos.z - b.pos.z) * (a.pos.z - b.pos.z));
                    if (d < best) { best = d; dy = a.pos.y - b.pos.y; }
                }
            Assert.Less(best, 4f, "the two roads cross"); Assert.Greater(dy, 5.5f, "the bridge is well above the lower road");
        }

        /// <summary>At every sample and several lateral offsets a point on the road surface must map back to its own sample. Hinted queries (what karts use: local
        /// search around the previous index) must NEVER jump onto the road crossing above / below; global searches (hint -1: teleports, respawns, which stay within
        /// 0.4 of the half width) must not either. (Same y-weighted nearest-segment rule as the web game: a global search from the very edge of the lower road
        /// right under the bridge can land on the deck, which no kart does.)</summary>
        [TestCase("mossy_ruins")]
        [TestCase("lantern_pier")]
        public void QueriesStayOnTheirOwnLevel(string id)
        {
            var t = new Track(TrackRegistry.Get(id)); var q = new QueryResult(); int badLocal = 0, badGlobal = 0, badEdge = 0;
            foreach (float lat in new[] { -0.8f, -0.4f, 0f, 0.4f, 0.8f })
                for (int i = 0; i < t.N; i += 1)
                {
                    var fr = t.FrameAt(i * t.ds); var p = t.PointAt(fr, lat * fr.hw, 0.45f);
                    t.Query(p, -1, q);
                    if (Mathf.Abs(t.DeltaS(q.s, i * t.ds)) > 3f) { if (Mathf.Abs(lat) > 0.5f) badEdge++; else badGlobal++; }
                    t.Query(p, i, q);
                    if (Mathf.Abs(t.DeltaS(q.s, i * t.ds)) > 3f) badLocal++;
                }
            Debug.Log("QUERY " + id + " hinted jumps=" + badLocal + " global jumps (|lat|<=0.4)=" + badGlobal + " global jumps at the road edge=" + badEdge);
            Assert.AreEqual(0, badLocal, "hinted queries stay on their own level"); Assert.AreEqual(0, badGlobal, "global queries near the centre stay on their own level");
        }

        static float Mean(Race race)
        {
            float sum = 0; int n = 0;
            foreach (var r in race.racers) for (int i = 1; i < r.lapTimes.Count; i++) { sum += r.lapTimes[i]; n++; }
            return sum / Mathf.Max(1, n);
        }

        [TestCase("mossy_ruins", "easy", 49.1f)]
        [TestCase("mossy_ruins", "normal", 45.4f)]
        [TestCase("mossy_ruins", "hard", 41.6f)]
        [TestCase("lantern_pier", "easy", 40.1f)]
        [TestCase("lantern_pier", "normal", 36.7f)]
        [TestCase("lantern_pier", "hard", 34.6f)]
        public void HeadlessRaceAllFinishWithoutRespawnsAtWebLapTimes(string track, string diff, float webLap)
        {
            var race = new Race(new RaceOptions { track = track, racers = Roster.AllAi(diff, 11), laps = 3, difficulty = diff, seed = 11, items = false });
            var respawns = new List<string>();
            var evc = new Dictionary<string, int>();
            foreach (var r in race.racers)
            {
                var rr = r; rr.kart.events.On("respawn", d => respawns.Add(rr.name + ":" + d.name));
                foreach (var en in new[] { "wall", "bump", "spinout" }) { var ename = en; rr.kart.events.On(ename, d => { string k = rr.name + ":" + ename + "@" + (int)rr.kart.q.s; int c; evc.TryGetValue(k, out c); evc[k] = c + 1; }); }
            }
            race.cdRemaining = 0.001f;
            float t = 0;
            while (race.results == null && t < 600f) { race.Simulate(0.5f); t += 0.5f; bool all = true; foreach (var r in race.racers) if (!r.finished) all = false; if (all) break; }
            int finished = 0; foreach (var r in race.racers) if (r.finished) finished++;
            float mean = Mean(race);
            Debug.Log("RACE " + track + " " + diff + " meanLap=" + mean.ToString("F2") + " (web " + webLap + ")  finished=" + finished + " respawns=" + respawns.Count + " time=" + t);
            var sb = new System.Text.StringBuilder();
            foreach (var r in race.racers) { sb.Append(System.Environment.NewLine + "  " + r.name.PadRight(10) + " " + r.kartDef.id.PadRight(14) + " laps"); foreach (var lt in r.lapTimes) sb.Append(" " + lt.ToString("F2")); }
            foreach (var kv in evc) sb.Append(System.Environment.NewLine + "  ev " + kv.Key + " x" + kv.Value);
            Debug.Log("LAPS " + track + " " + diff + sb);
            Assert.AreEqual(8, finished, "all 8 AI finish");
            Assert.AreEqual(0, respawns.Count, "no respawns / stuck recoveries: " + string.Join(",", respawns));
            foreach (var r in race.racers) Assert.AreEqual(3, r.lapsDone, r.name + " laps");
            Assert.AreEqual(webLap, mean, webLap * 0.03f, "seed-11 mean clean AI lap (laps 2+) within 3% of the web game (see SeedSweepMatchesTheWebGame for the 2% check)");
        }

        /// <summary>Mean clean lap over seeds 1-6 (the web balance probe's seed 11 alone is dominated by single kart-kart collisions, e.g. Lantern Pier hard).
        /// Web means over the same seeds: Lantern Pier hard 34.60, normal 36.49; Mossy Ruins hard 41.47.</summary>
        [TestCase("mossy_ruins", "easy", 49.1f)]
        [TestCase("mossy_ruins", "normal", 45.4f)]
        [TestCase("mossy_ruins", "hard", 41.6f)]
        [TestCase("lantern_pier", "easy", 40.1f)]
        [TestCase("lantern_pier", "normal", 36.7f)]
        [TestCase("lantern_pier", "hard", 34.6f)]
        public void SeedSweepMatchesTheWebGame(string track, string diff, float webLap)
        {
            var sb = new System.Text.StringBuilder(); float tot = 0;
            for (int seed = 1; seed <= 6; seed++)
            {
                var race = new Race(new RaceOptions { track = track, racers = Roster.AllAi(diff, seed), laps = 3, difficulty = diff, seed = seed, items = false });
                race.cdRemaining = 0.001f; float t = 0;
                while (race.results == null && t < 600f) { race.Simulate(0.5f); t += 0.5f; }
                float m = Mean(race); tot += m; sb.Append(" " + m.ToString("F2"));
            }
            Debug.Log("SWEEP " + track + " " + diff + " seeds1-6" + sb + " mean " + (tot / 6f).ToString("F2") + " (web " + webLap + ")");
            Assert.AreEqual(webLap, tot / 6f, webLap * 0.02f, "mean clean AI lap over 6 seeds within 2% of the web game");
        }

        /// <summary>The whole environment (terrain, props, road meshes, set pieces, glow sprites, shaders' materials) builds without errors or exceptions.</summary>
        [TestCase("mossy_ruins")]
        [TestCase("lantern_pier")]
        public void EnvironmentBuilds(string id)
        {
            var track = new Track(TrackRegistry.Get(id));
            var root = new GameObject("test");
            try
            {
                var env = SceneEnvironment.Build(track, Themes.Get(track.themeId), root.transform, new EnvOptions { shadows = false });
                Assert.NotNull(env.root);
                int meshes = 0, tris = 0; foreach (var mf in env.root.GetComponentsInChildren<MeshFilter>()) { meshes++; if (mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3; }
                Debug.Log("ENV " + id + " meshes=" + meshes + " tris=" + tris);
                Assert.Greater(meshes, 10);
                env.Update(0.016f, null, Vector3.zero, false); env.Update(0.016f, null, Vector3.zero, false);
            }
            finally { Object.DestroyImmediate(root); }
        }
    }
}
