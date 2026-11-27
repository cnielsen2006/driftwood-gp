using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Coconut Cove track queries, checked against reference values computed by the WEB game (src/track/Track.js, three.js) for the
    /// same def: positions are mirrored (x -> -x), headings negated, semantic quantities (lat, bank, tilt, curvature) identical.</summary>
    public class TrackTests
    {
        static Track MakeTrack() { return new Track(TrackRegistry.Get("coconut_cove")); }

        // i, x, y, z, hw, bank, heading, rx, rz, tilt, curv, offset, speed   (all WEB values)
        static readonly double[][] Samples =
        {
            new[] { 0, -105, 1.4, 110, 9, 0, 1.425439, -0.1448461, 0.9894542, 0, 0.007620755, -1.774257, 42.98421 },
            new[] { 7, -94.5466, 1.394169, 110.919, 9.047166, 0.005531347, 1.531698, -0.03909328, 0.9992356, -0.005531401, 0.007337916, -1.490641, 48.13246 },
            new[] { 100, 44.87926, 1.811548, 113.0368, 7.925966, 0.002017762, 1.518494, -0.0522811, 0.9986324, -0.002017763, 0.0000521172, 0.2176266, 60 },
            new[] { 250, 182.4454, 5.212739, 43.86671, 7.5, -0.1374328, -1.792231, 0.2226061, -0.9749085, 0.1382703, 0.02149695, -3.950631, 28.12134 },
            new[] { 400, -0.4293887, 5.62635, -72.03349, 7, -0.04487304, -2.319562, 0.6801853, -0.7330403, 0.0448969, 0.003559206, -0.2910782, 54.3936 },
            new[] { 555, -175.6717, 2.211152, -29.10513, 7.404203, -0.1632258, -0.09995791, -0.9951719, -0.09814713, 0.1646825, 0.01186145, -1.63648, 33.13799 },
        };

        [Test]
        public void GeometryMatchesWebGame()
        {
            var t = MakeTrack();
            Assert.AreEqual(672, t.N); Assert.AreEqual(11, t.checkpointCount);
            Assert.AreEqual(1007.99926f, t.length, 0.01f);
            Assert.AreEqual(176.07436f, t.bounds.maxX, 0.01f); Assert.AreEqual(-211.05235f, t.bounds.minX, 0.01f);     // mirrored
            Assert.AreEqual(-114.4191f, t.bounds.minZ, 0.01f); Assert.AreEqual(114.19583f, t.bounds.maxZ, 0.01f);
            foreach (var s in Samples)
            {
                int i = (int)s[0];
                string m = "sample " + i;
                Assert.AreEqual(-s[1], t.px[i], 0.02, m + " x (mirrored)"); Assert.AreEqual(s[2], t.py[i], 0.02, m + " y"); Assert.AreEqual(s[3], t.pz[i], 0.02, m + " z");
                Assert.AreEqual(s[4], t.hw[i], 0.01, m + " half width"); Assert.AreEqual(s[5], t.bank[i], 0.001, m + " bank (semantic)");
                Assert.AreEqual(-s[6], t.heading[i], 0.002, m + " heading is negated"); Assert.AreEqual(-s[7], t.rx[i], 0.002, m + " right.x mirrored"); Assert.AreEqual(s[8], t.rz[i], 0.002, m + " right.z");
                Assert.AreEqual(s[9], t.tilt[i], 0.002, m + " tilt (semantic)"); Assert.AreEqual(s[10], t.curv[i], 0.0008, m + " curvature (+ = left, semantic)");
                Assert.AreEqual(s[11], t.profile.offset[i], 0.15, m + " AI line offset (+ = right, semantic)"); Assert.AreEqual(s[12], t.profile.speed[i], 0.6, m + " AI speed profile");
            }
        }

        [Test]
        public void QueriesMatchWebGame()
        {
            var t = MakeTrack(); var q = new QueryResult();
            // (web x, y, z) -> expected s, lateral (+ = right), road height
            double[][] cases =
            {
                new[] { -60, 1.4, 112, 45.0034, 1.7797, 1.3698 }, new[] { 150, 3, 100, 256.9922, -6.1200, 1.8890 }, new[] { -10, 5, -80, 612.4620, -0.3474, 5.3965 },
                new[] { 88, 2, 120, 192.9120, 5.9963, 1.7987 }, new[] { 20, 1.8, 112.3, 125.1069, 0.3614, 1.7934 },
            };
            foreach (var c in cases)
            {
                t.Query(new Vector3((float)-c[0], (float)c[1], (float)c[2]), -1, q);
                Assert.AreEqual(c[3], q.s, 0.05, "s"); Assert.AreEqual(c[4], q.lateral, 0.05, "lateral (+ right)"); Assert.AreEqual(c[5], q.height, 0.03, "height"); Assert.AreEqual("road", q.surface);
            }
        }

        [Test]
        public void StartStraightRunsEastWithTheSeaOnTheRight()
        {
            var t = MakeTrack(); var fr = t.FrameAt(0f);
            // web: the lap starts heading east (+x web = -x in Unity space) with the sea (south, +z) on the driver's RIGHT. Same in Unity.
            Assert.Less(fr.f.x, -0.9f, "forward points along -x in Unity space (= web east)");
            Assert.Greater(fr.r.z, 0.9f, "driver's right points toward +z (south, the sea side)");
            var right = t.PointAt(fr, 30f);
            Assert.Greater(right.z, fr.pos.z + 25f, "30 m to the driver's right is well south of the centreline");
            // and the bay (web centre (55, 141), Unity (-55, 141)) lies to the right of the pier
            var q = new QueryResult(); t.Query(new Vector3(-55f, 0f, 141f), -1, q);
            Assert.Greater(q.lateral, 20f, "the bay is on the right of the track");
        }

        [Test]
        public void LapRunsTheSameWayRound()
        {
            var t = MakeTrack();
            // web: counter-clockwise on the map = mostly LEFT turns (curvature + = left). Unity keeps that semantic.
            float turnLeft = 0; for (int i = 0; i < t.N; i++) turnLeft -= MathX.WrapAngle(t.heading[(i + 1) % t.N] - t.heading[i]);   // Unity headings grow to the right
            Assert.AreEqual(2f * Mathf.PI, turnLeft, 0.2f, "net turning is one full LEFT turn");
            float curvSum = 0; for (int i = 0; i < t.N; i++) curvSum += t.curv[i];
            Assert.Greater(curvSum, 0f);
        }

        [Test]
        public void FeaturesMatchWebGame()
        {
            var t = MakeTrack();
            Assert.AreEqual(4, t.pads.Count); Assert.AreEqual(1, t.ramps.Count);
            Assert.AreEqual(-3.4398f, t.pads[0].l0, 0.01f); Assert.AreEqual(3.4398f, t.pads[0].l1, 0.01f);
            Assert.AreEqual(0f, t.pads[2].l0, 0.01f); Assert.AreEqual(4.2f, t.pads[2].l1, 0.01f);      // lat +0.3: to the RIGHT (semantic)
            Assert.AreEqual(-4.27f, t.pads[3].l0, 0.01f); Assert.AreEqual(0f, t.pads[3].l1, 0.01f);
            Assert.AreEqual(2f, t.ramps[0].height, 1e-4f);
            Assert.AreEqual(47, t.coins.Count);
            Assert.AreEqual(77f, t.coins[0].s, 0.01f); Assert.AreEqual(-4.4015f, t.coins[0].lat, 0.01f);
            Assert.AreEqual(27.948f, t.coins[0].pos.x, 0.05f); Assert.AreEqual(2.378f, t.coins[0].pos.y, 0.02f); Assert.AreEqual(105.946f, t.coins[0].pos.z, 0.05f);   // web x -27.948, mirrored
            Assert.AreEqual(16, t.itemBoxes.Count);
            Assert.AreEqual(-60.0935f, t.itemBoxes[0].pos.x, 0.05f); Assert.AreEqual(3.009f, t.itemBoxes[0].pos.y, 0.02f);
        }

        [Test]
        public void SurfaceDetection()
        {
            var t = MakeTrack(); var q = new QueryResult(); var fr = t.FrameAt(300f);
            t.Query(t.PointAt(fr, 0f), -1, q); Assert.AreEqual("road", q.surface);
            t.Query(t.PointAt(fr, fr.hw + 2f), -1, q); Assert.AreEqual("sand", q.surface);
            var pf = t.FrameAt(t.pads[1].s0 + 3f); t.Query(t.PointAt(pf, 0f), -1, q); Assert.AreEqual("boost", q.surface); Assert.IsNotNull(q.pad);
            var rf = t.FrameAt(t.ramps[0].s0 + 5f); t.Query(t.PointAt(rf, 0f), -1, q); Assert.AreEqual("ramp", q.surface); Assert.AreEqual(1f, q.lift, 0.05f);   // halfway up a 2 m ramp
            Assert.AreEqual("pier", t.StyleAt(150f)); Assert.AreEqual("default", t.StyleAt(300f));
        }

        // terrain field references from the web game (createField): web (x, z) -> height, sdf
        static readonly double[][] Field =
        {
            new[] { 0, 300, -9, -130.8947 }, new[] { 0, 200, -3.6445, -33.5859 }, new[] { 0, 0, 1.2708, 100.7991 }, new[] { -100, 200, -3.4332, -31.6653 }, new[] { 100, 250, -9, -83.4124 },
            new[] { -300, -100, 4.1039, 100.7318 }, new[] { 200, -50, 3.7727, 188.0157 }, new[] { 55, 141, -5.6564, -51.8768 }, new[] { 40, 120, -2.8696, -26.5956 }, new[] { 0, -300, 1.7785, 45.7247 },
            new[] { 300, 0, 3.6231, 143.0294 }, new[] { -60, -200, 2.817, 142.9913 },
        };

        [Test]
        public void TerrainFieldIsTheMirrorImageOfTheWebTerrain()
        {
            var t = MakeTrack(); var f = TerrainField.Create(t, Themes.Get("beach"));
            Assert.AreEqual(-561.0524f, f.bounds.minX, 0.1f); Assert.AreEqual(526.0744f, f.bounds.maxX, 0.1f);
            Assert.AreEqual(-464.4191f, f.bounds.minZ, 0.1f); Assert.AreEqual(286.1958f, f.bounds.maxZ, 0.1f);
            foreach (var c in Field)
            {
                float x = (float)-c[0], z = (float)c[1];
                Assert.AreEqual(c[3], f.Sdf(x, z), 0.3, "sdf at web (" + c[0] + "," + c[1] + ")");
                Assert.AreEqual(c[2], f.Height(x, z), 0.08, "height at web (" + c[0] + "," + c[1] + ")");
            }
        }
    }
}
