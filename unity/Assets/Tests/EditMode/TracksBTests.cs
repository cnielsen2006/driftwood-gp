using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine.TestTools;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Cinder Peak / Glacier Bay / Wrecker's Reef: geometry + terrain checked against numbers computed by the WEB game (TracksBWebRef), the lava gap
    /// respawn, ice / shallow surface behaviour, hazards hitting a parked kart, and headless 3-lap races (8 AI, items off, seed 11 - the web balance probe).</summary>
    public class TracksBTests
    {
        /// <summary>Scenery meshes are split into grid chunks named "<name>_<cell>" (MeshChunker): a set piece exists when any of its chunks does.</summary>
        static List<string> ChunkNames(HashSet<string> all, string prefix) { var l = new List<string>(); foreach (var a in all) if (a.StartsWith(prefix + "_")) l.Add(a); return l; }

        static readonly string[] Ids = { "cinder_peak", "glacier_bay", "wreckers_reef" };

        static double[][] Samples(string id) { return id == "cinder_peak" ? TracksBWebRef.CinderPeakSamples : id == "glacier_bay" ? TracksBWebRef.GlacierBaySamples : TracksBWebRef.WreckersReefSamples; }
        static double[][] Heights(string id) { return id == "cinder_peak" ? TracksBWebRef.CinderPeakHeights : id == "glacier_bay" ? TracksBWebRef.GlacierBayHeights : TracksBWebRef.WreckersReefHeights; }
        static double[][] Colors(string id) { return id == "cinder_peak" ? TracksBWebRef.CinderPeakColors : id == "glacier_bay" ? TracksBWebRef.GlacierBayColors : TracksBWebRef.WreckersReefColors; }

        [Test] public void AllThreeTracksAndThemesAreRegistered()
        {
            foreach (var id in Ids)
            {
                Assert.IsTrue(TrackRegistry.Has(id), id); Assert.IsTrue(TrackRegistry.Info(id).available, id);
                var t = new Track(TrackRegistry.Get(id)); Assert.IsTrue(Themes.Has(t.themeId), t.themeId); Assert.AreEqual(3, t.laps);
            }
        }

        [TestCase("cinder_peak", 1250)] [TestCase("glacier_bay", 1080)] [TestCase("wreckers_reef", 1244)]
        public void TrackLengthMatchesTheWeb(string id, int metres)
        {
            var t = new Track(TrackRegistry.Get(id));
            Assert.AreEqual(metres, t.length, 2f, "nominal length (the web game measures 1245.6 m for the reef: the spec rounds it)");
            Assert.AreEqual(id == "cinder_peak" ? TracksBWebRef.CinderPeakLength : id == "glacier_bay" ? TracksBWebRef.GlacierBayLength : TracksBWebRef.WreckersReefLength, t.length, 0.01f);
            Assert.AreEqual(id == "cinder_peak" ? TracksBWebRef.CinderPeakN : id == "glacier_bay" ? TracksBWebRef.GlacierBayN : TracksBWebRef.WreckersReefN, t.N);
        }

        [TestCase("cinder_peak")] [TestCase("glacier_bay")] [TestCase("wreckers_reef")]
        public void SamplesMatchTheWebTrack(string id)
        {
            var t = new Track(TrackRegistry.Get(id));
            foreach (var s in Samples(id))
            {
                int i = (int)s[0]; string m = id + " sample " + i;
                Assert.AreEqual(-s[1], t.px[i], 0.03, m + " x (mirrored)"); Assert.AreEqual(s[2], t.py[i], 0.03, m + " y"); Assert.AreEqual(s[3], t.pz[i], 0.03, m + " z");
                Assert.AreEqual(s[4], t.hw[i], 0.01, m + " hw"); Assert.AreEqual(s[5], t.bank[i], 0.001, m + " bank"); Assert.AreEqual(0.0, MathX.WrapAngle(-s[6] - t.heading[i]), 0.003, m + " heading negated");
                Assert.AreEqual(s[7], t.curv[i], 0.0008, m + " curvature"); Assert.AreEqual(s[8], t.profile.offset[i], 0.15, m + " AI offset"); Assert.AreEqual(s[9], t.profile.speed[i], 0.6, m + " AI speed");
            }
        }

        [TestCase("cinder_peak")] [TestCase("glacier_bay")] [TestCase("wreckers_reef")]
        public void TerrainIsTheMirrorImageOfTheWebTerrain(string id)
        {
            var t = new Track(TrackRegistry.Get(id)); var theme = Themes.Get(t.themeId); var field = TerrainField.Create(t, theme);
            foreach (var h in Heights(id))
            {
                float x = (float)-h[0], z = (float)h[1];
                Assert.AreEqual(h[2], field.Height(x, z), 0.08, id + " height at web (" + h[0] + ", " + h[1] + ")");
                Assert.AreEqual(h[3], field.Sdf(x, z), 0.08, id + " sdf at web (" + h[0] + ", " + h[1] + ")");
            }
            foreach (var c in Colors(id))
            {
                float x = (float)-c[0], z = (float)c[1]; float hh = field.Height(x, z);
                var col = theme.terrain.color(x, hh, z, field.env);
                Assert.AreEqual(c[2], col.r, 0.02, id + " colour r at web (" + c[0] + ", " + c[1] + ")"); Assert.AreEqual(c[3], col.g, 0.02, "g"); Assert.AreEqual(c[4], col.b, 0.02, "b");
            }
        }

        [TestCase("cinder_peak")] [TestCase("glacier_bay")] [TestCase("wreckers_reef")]
        public void TerrainStaysBelowTheRoadAcrossItsWidth(string id)        // web tools/terraincheck.mjs
        {
            var t = new Track(TrackRegistry.Get(id)); var field = TerrainField.Create(t, Themes.Get(t.themeId)); int bad = 0, n = 0; float worst = 0; string where = "";
            for (float s = 0; s < t.length; s += 2.5f)
            {
                var fr = t.FrameAt(s); if (t.IsGap(s)) continue;
                for (float lat = -fr.hw; lat <= fr.hw + 0.01f; lat += 2f)
                {
                    var p = t.PointAt(fr, lat, 0f); float d = field.Height(p.x, p.z) - p.y; n++;
                    if (d > 0.02f) { bad++; if (d > worst) { worst = d; where = "s=" + s + " lat=" + lat; } }
                }
            }
            Assert.AreEqual(0, bad, id + ": terrain pokes through the road at " + bad + "/" + n + " samples, worst " + worst + " m at " + where);
        }

        [Test] public void SectionsAndSurfacesFollowTheTrackDefs()
        {
            var cp = new Track(TrackRegistry.Get("cinder_peak"));
            Assert.AreEqual(1, cp.gaps.Count); Assert.IsTrue(cp.IsGap(790f)); Assert.IsFalse(cp.IsGap(760f)); Assert.AreEqual(713f, cp.GapRespawn(790f), 0.01f);
            var gb = new Track(TrackRegistry.Get("glacier_bay"));
            Assert.AreEqual("ice", gb.SurfaceAt(600f)); Assert.AreEqual("ice", gb.SurfaceAt(900f)); Assert.IsNull(gb.SurfaceAt(300f)); Assert.AreEqual("shelf", gb.StyleAt(600f)); Assert.AreEqual("cave", gb.StyleAt(900f));
            var wr = new Track(TrackRegistry.Get("wreckers_reef"));
            Assert.AreEqual("shallow", wr.SurfaceAt(250f)); Assert.AreEqual("shallow", wr.SurfaceAt(620f)); Assert.IsNull(wr.SurfaceAt(450f)); Assert.AreEqual("deck", wr.StyleAt(450f)); Assert.AreEqual("rope", wr.StyleAt(1050f));
            var q = new QueryResult(); var fr = gb.FrameAt(600f); gb.Query(fr.pos, -1, q); Assert.AreEqual(Surf.Ice, q.surface);
        }

        // ---------------------------------------------------------------- built environments (meshes + shaders)
        [TestCase("cinder_peak", "lava,craterLava,roadCracks,lavaGlow,craterGlow,embers,ash,bombs,blob")]
        [TestCase("glacier_bay", "caveInner,caveOuter,penguin,aurora,stars,snow")]
        [TestCase("wreckers_reef", "reef_lit,reef_soft,reef_unlit,shallow_sheet,glitter")]
        public void EnvironmentBuildsWithoutNaNsAndEverySetPieceExists(string id, string expected)
        {
            var track = new Track(TrackRegistry.Get(id)); var env = SceneEnvironment.Build(track, Themes.Get(track.themeId), null, new EnvOptions { shadows = false });
            try
            {
                var names = new HashSet<string>(); int meshes = 0;
                foreach (var mf in env.root.GetComponentsInChildren<MeshFilter>(true))
                {
                    names.Add(mf.gameObject.name); var m = mf.sharedMesh; Assert.NotNull(m, mf.gameObject.name); meshes++;
                    foreach (var v in m.vertices) { Assert.IsFalse(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z), "NaN / inf vertex in mesh '" + m.name + "' (" + mf.gameObject.name + ")"); }
                    var mr = mf.GetComponent<MeshRenderer>(); Assert.NotNull(mr.sharedMaterial, mf.gameObject.name); Assert.IsTrue(mr.sharedMaterial.shader.isSupported, "shader " + mr.sharedMaterial.shader.name + " compiles (" + mf.gameObject.name + ")");
                }
                foreach (var n in expected.Split(',')) Assert.IsTrue(names.Contains(n) || names.Overlaps(ChunkNames(names, n)), id + " builds '" + n + "' (has: " + string.Join(",", names) + ")");
                Assert.Greater(meshes, 10);
            }
            finally { LogAssert.ignoreFailingMessages = true; env.Dispose(); UnityEngine.Object.DestroyImmediate(env.root); LogAssert.ignoreFailingMessages = false; }
        }

        // ---------------------------------------------------------------- solo-kart helpers
        static Race Solo(string track, string difficulty = "normal")
        {
            var race = new Race(new RaceOptions { track = track, racers = new List<RacerSpec> { Roster.PlayerSpec("dune_hopper", "pepper", default(KartUpgrades)) }, items = false, difficulty = difficulty, seed = 5 });
            race.cdRemaining = 0.001f; race.Step(1f / 60f, null); return race;
        }

        static Kart PlaceKart(Race race, float s, float latFrac, float speed = 0f, float side = 0f, bool settle = true)
        {
            var tr = race.track; var fr = tr.FrameAt(s); var pl = tr.PlacementAt(s, latFrac * fr.hw); var k = race.player.kart;
            k.Teleport(pl.pos, pl.heading);
            if (settle) { k.vel = new Vector3(Mathf.Sin(pl.heading), 0f, Mathf.Cos(pl.heading)) * 8f; for (int i = 0; i < 10; i++) race.Step(1f / 60f, null); }       // (the teleport drops the kart 5 cm: let it settle onto the surface first)
            float sinH = Mathf.Sin(pl.heading), cosH = Mathf.Cos(pl.heading);
            k.vel = new Vector3(sinH * speed + cosH * side, 0f, cosH * speed - sinH * side); k.vF = speed; k.vS = side;
            return k;
        }

        // ---------------------------------------------------------------- lava gap
        [Test] public void KartDroppedIntoTheLavaGapRespawnsBeforeTheRamp()
        {
            var race = Solo("cinder_peak"); var k = race.player.kart; string reason = null;
            var off = Events.Bus.On("respawn", d => { if (d.kart == k && reason == null) reason = d.name; });
            PlaceKart(race, 789f, 0f, 6f, 0f, false);   // slow: the 13 m gap must swallow the kart (at racing speed it jumps)
            float t = 0; while (t < 4f && !(reason != null && k.respawnT < 0f && t > 0.9f)) { race.Step(1f / 60f, null); t += 1f / 60f; }
            off();
            Assert.AreEqual("gap", reason, "fell into the gap");
            Assert.AreEqual(-1f, k.respawnT, "respawn finished");
            float ramp = race.track.ramps.Find(r => r.def.height > 3f).s0;
            Assert.Less(race.track.DeltaS(k.q.s, ramp), -40f, "restarts well before the ramp (s=" + k.q.s + ", ramp " + ramp + ")");
            Assert.AreEqual(711f, k.q.s, 8f);
        }

        [Test] public void TheGapHasNoRoadAndTheKartFallsThroughIt()
        {
            var race = Solo("cinder_peak"); var q = new QueryResult(); var fr = race.track.FrameAt(789f);
            race.track.Query(fr.pos, -1, q); Assert.IsTrue(q.gap); Assert.AreEqual(Surf.Gap, q.surface); Assert.Less(q.height, fr.pos.y - 50f);
            race.track.Query(race.track.FrameAt(770f).pos, -1, q); Assert.IsFalse(q.gap);
        }

        // ---------------------------------------------------------------- surfaces
        static float LateralDecayRate(Race race, float s)
        {
            var k = PlaceKart(race, s, 0f, 20f, 4f); float v0 = k.vS;
            for (int i = 0; i < 12; i++) race.Step(1f / 60f, null);
            return -Mathf.Log(Mathf.Abs(k.vS) / v0) / 0.2f;
        }

        [Test] public void IceGripTurnAndBrakeMatchTheWebConfig()
        {
            var race = Solo("glacier_bay"); var K = Cfg.KartTune.surfaces["ice"];
            Assert.AreEqual(0.27f, K.grip); Assert.AreEqual(0.84f, K.turn); Assert.AreEqual(0.42f, K.brake); Assert.AreEqual(0.8f, K.accel); Assert.AreEqual(0.25f, K.coast);
            float road = LateralDecayRate(race, 120f), ice = LateralDecayRate(race, 620f);
            Assert.AreEqual(K.grip, ice / road, 0.03f, "lateral grip on ice is 0.27x (road " + road + " /s, ice " + ice + " /s)");
            Assert.AreEqual("ice", race.player.kart.surface);
            // steady turn
            Func<float, float> yaw = s => { var k = PlaceKart(race, s, 0f, 20f); var c = new Control { steer = 1f, throttle = 1f }; for (int i = 0; i < 20; i++) race.Step(1f / 60f, c); return Mathf.Abs(k.yawRate); };
            float yr = yaw(120f), yi = yaw(620f);
            Assert.AreEqual(K.turn, yi / yr, 0.04f, "turn rate on ice is 0.84x (road " + yr + ", ice " + yi + ")");
            // braking
            Func<float, float> brake = s => { var k = PlaceKart(race, s, 0f, 22f); var c = new Control { brake = 1f }; for (int i = 0; i < 12; i++) race.Step(1f / 60f, c); return 22f - k.vF; };
            float br = brake(120f), bi = brake(620f);
            Assert.AreEqual(K.brake, bi / br, 0.04f, "braking on ice is 0.42x (road " + br + ", ice " + bi + ")");
        }

        [Test] public void ShallowWaterDragsAndSlowsTheKart()
        {
            var race = Solo("wreckers_reef"); var K = Cfg.KartTune.surfaces["shallow"];
            Assert.AreEqual(0.87f, K.speed); Assert.AreEqual(2.6f, K.drag);
            var k = PlaceKart(race, 218f, 0f, race.player.kart.stats.maxSpeed); Assert.AreEqual("shallow", race.track.SurfaceAt(218f));
            var c = new Control { throttle = 1f }; for (int i = 0; i < 150; i++) race.Step(1f / 60f, c);
            Assert.AreEqual("shallow", k.surface, "still in the flats");
            float dry = k.stats.maxSpeed; Assert.Less(k.vF, dry * K.speed, "shallow top speed " + k.vF + " < 0.87 x dry " + dry); Assert.Greater(k.vF, dry * 0.7f, "... but drag (2.6 m/s^2) only costs a little");
        }

        // ---------------------------------------------------------------- hazards
        static void RunUntil(Race race, System.Func<bool> done, float max) { float t = 0; while (t < max && !done()) { race.Step(1f / 60f, null); t += 1f / 60f; } }

        static string FirstHitSource(Race race, Kart k, float max)
        {
            string src = null; var off = Events.Bus.On("hit", d => { if (d.kart == k && src == null) src = d.source; });
            RunUntil(race, () => src != null, max); off(); return src;
        }

        [Test] public void LavaBurstHitsAParkedKart()
        {
            var race = Solo("cinder_peak"); var hz = race.track.hazards[2]; Assert.AreEqual("lava_burst", hz.def.type);
            var k = PlaceKart(race, 0f, 0f); k.Teleport(hz.pos, k.heading);
            Assert.AreEqual("lava_burst", FirstHitSource(race, k, 8f)); Assert.Greater(k.spinTime, 0f);
        }

        [Test] public void LavaBurstPublishesDangersWhileActive()
        {
            var race = Solo("cinder_peak"); int max = 0; for (int i = 0; i < 60 * 8; i++) { race.Step(1f / 60f, null); max = Mathf.Max(max, race.dangers.Count); }
            Assert.GreaterOrEqual(max, 1, "a warning / burst phase publishes a danger circle");
        }

        [Test] public void PenguinCrossingHitsAParkedKart()
        {
            var race = Solo("glacier_bay"); var hz = race.track.hazards[0]; Assert.AreEqual("penguin_cross", hz.def.type);
            Assert.AreEqual(2, race.dangers.Count, "two penguins are always dangers");
            var fr = race.track.FrameAt(hz.def.s - 0.9f); var p = race.track.PointAt(fr, -1.3f * race.track.FrameAt(hz.def.s).hw, 0.05f);   // first bird waits at the left kerb
            var k = race.player.kart; k.Teleport(p, 0f);
            Assert.AreEqual("penguin", FirstHitSource(race, k, 3f));
        }

        [Test] public void CannonBallHitsAParkedKart()
        {
            var race = Solo("wreckers_reef"); var hz = race.track.hazards[1]; Assert.AreEqual("cannon_shot", hz.def.type);
            var k = race.player.kart; k.Teleport(hz.pos, 0f);
            Assert.AreEqual("cannonball", FirstHitSource(race, k, 9f));
        }

        // ---------------------------------------------------------------- full races (the web balance probe: 8 AI, items off, seed 11)
        public sealed class Stats { public int[] respawnGap = new int[8], respawnOther = new int[8], stuck = new int[8]; public float lowT0; public float[] lowT = new float[8]; public int hazardHits; }

        static Race RunRace(string track, string diff, Stats st, int seed = 11)
        {
            var race = new Race(new RaceOptions { track = track, racers = Roster.AllAi(diff, seed), laps = 3, difficulty = diff, seed = seed, items = false });
            race.cdRemaining = 0.001f;
            var off = new List<System.Action>
            {
                Events.Bus.On("respawn", d => { if (d.race != race) return; if (d.name == "gap") st.respawnGap[d.racer.index]++; else st.respawnOther[d.racer.index]++; }),
                Events.Bus.On("hit", d => { if (d.race == race && (d.source == "lava_burst" || d.source == "penguin" || d.source == "cannonball")) st.hazardHits++; }),
            };
            float t = 0;
            while (race.results == null && t < 600f)
            {
                race.Simulate(0.5f); t += 0.5f;
                for (int i = 0; i < race.racers.Count; i++)
                {
                    var r = race.racers[i];
                    if (!r.finished && Mathf.Abs(r.kart.vF) < 1f && race.phase != RacePhase.Countdown) { st.lowT[i] += 0.5f; if (st.lowT[i] >= 3f) { st.stuck[i]++; st.lowT[i] = 0f; } } else st.lowT[i] = 0f;
                }
                bool all = true; foreach (var r in race.racers) if (!r.finished) all = false; if (all) break;
            }
            foreach (var o in off) o();
            return race;
        }

        static float MeanLap(Race race)
        {
            float sum = 0; int n = 0; foreach (var r in race.racers) for (int i = 1; i < r.lapTimes.Count; i++) { sum += r.lapTimes[i]; n++; }
            return sum / Mathf.Max(1, n);
        }

        static int Sum(int[] a) { int s = 0; foreach (var v in a) s += v; return s; }

        [TestCase("cinder_peak", "easy", 52.3f)] [TestCase("cinder_peak", "normal", 46.9f)] [TestCase("cinder_peak", "hard", 43.0f)]
        [TestCase("glacier_bay", "easy", 46.5f)] [TestCase("glacier_bay", "normal", 42.4f)] [TestCase("glacier_bay", "hard", 39.6f)]
        [TestCase("wreckers_reef", "easy", 52.7f)] [TestCase("wreckers_reef", "normal", 48.1f)] [TestCase("wreckers_reef", "hard", 44.0f)]
        public void CleanRaceAllEightFinishWithWebLapTimes(string track, string diff, float webLap)
        {
            var st = new Stats(); var race = RunRace(track, diff, st);
            int finished = 0; foreach (var r in race.racers) if (r.finished) finished++;
            float mean = MeanLap(race);
            Debug.Log("RACE " + track + " " + diff + " meanLap=" + mean.ToString("F2") + " (web " + webLap + ") finished=" + finished + " gapRespawns=" + Sum(st.respawnGap) + " otherRespawns=" + Sum(st.respawnOther) + " stuck=" + Sum(st.stuck) + " hazardHits=" + st.hazardHits);
            Assert.AreEqual(8, finished, "all 8 AI finish");
            foreach (var r in race.racers) Assert.AreEqual(3, r.lapsDone, r.name + " laps");
            Assert.AreEqual(0, Sum(st.stuck), "no stuck karts");
            Assert.AreEqual(0, Sum(st.respawnGap), "the AI clears the lava gap every lap");
            Assert.AreEqual(webLap, mean, webLap * 0.02f, "mean clean AI lap (laps 2+) within 2% of the web game");
        }

        [Test] public void LapTimesAreOrderedByDifficultyOnAllThreeTracks()
        {
            foreach (var id in Ids)
            {
                float e = MeanLap(RunRace(id, "easy", new Stats())), n = MeanLap(RunRace(id, "normal", new Stats())), h = MeanLap(RunRace(id, "hard", new Stats()));
                Assert.Greater(e, n + 1.5f, id); Assert.Greater(n, h + 1.5f, id);
            }
        }
    }
}
