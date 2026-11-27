using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Tests
{
    /// <summary>Ghost sample codec (web byte layout, X-mirrored), the GhostTrack search helper and the GhostRecorder driven by a headless race.</summary>
    public class GhostTests
    {
        const double TAU = Math.PI * 2.0;

        [TearDown]
        public void TearDown() { Save.UseInMemory(); }

        static double AngDiff(double a, double b) { return Math.Abs(Math.Atan2(Math.Sin(a - b), Math.Cos(a - b))); }
        static int U16(byte[] b, int sample, int field) { int o = sample * 10 + field * 2; return b[o] | (b[o + 1] << 8); }
        static int Round(double v) { return (int)Math.Floor(v + 0.5); }

        /// <summary>A ghost that drives straight along +X at 20 m/s sampled at `hz`: sample i is at t = i / hz, dist = 20 t.</summary>
        static GhostTrack LinearGhost(int n = 101, float hz = 10f)
        {
            var list = new List<GhostSample>();
            for (int i = 0; i < n; i++) list.Add(new GhostSample { x = i * 0.5f, y = 1f, z = -3f, h = 0f, d = i * 20f / hz });
            var g = new GhostData { time = (n - 1) / hz, laps = 1, hz = hz, n = n, data = GhostCodec.Encode(list) };
            return new GhostTrack(g);
        }

        // ------------------------------------------------------------------ codec
        [Test]
        public void EncodeDecodeRoundTripsWithinTheQuantisation()
        {
            var rnd = new System.Random(1234); var list = new List<GhostSample>();
            Func<double, double, float> r = (lo, hi) => (float)(lo + rnd.NextDouble() * (hi - lo));
            for (int i = 0; i < 500; i++) list.Add(new GhostSample { x = r(-400, 400), y = r(-5, 60), z = r(-400, 400), h = r(-10, 10), d = r(-50, 3000) });
            list.Add(new GhostSample { x = 0, y = 0, z = 0, h = 0, d = 0 });
            list.Add(new GhostSample { x = 12.5f, y = 1f, z = -7.25f, h = (float)Math.PI, d = 100f });
            list.Add(new GhostSample { x = 1f, y = 1f, z = 1f, h = (float)TAU, d = 1f });
            list.Add(new GhostSample { x = 1f, y = 1f, z = 1f, h = -(float)Math.PI, d = 1f });
            string b64 = GhostCodec.Encode(list);
            Assert.AreEqual(list.Count * 10, Convert.FromBase64String(b64).Length, "10 bytes per sample");
            var s = GhostCodec.Decode(b64, list.Count);
            Assert.AreEqual(list.Count, s.n);
            for (int i = 0; i < list.Count; i++)
            {
                var o = list[i];
                Assert.AreEqual(o.x, s.x[i], 0.026, "x " + i); Assert.AreEqual(o.y, s.y[i], 0.026, "y " + i); Assert.AreEqual(o.z, s.z[i], 0.026, "z " + i);
                Assert.Less(AngDiff(o.h, s.h[i]), TAU / 65536.0 * 0.5 + 1e-4, "heading " + i);
                Assert.GreaterOrEqual(s.h[i], 0f); Assert.Less(s.h[i], (float)TAU + 1e-4f);
                Assert.AreEqual(o.d, s.d[i], 0.126, "dist " + i);
            }
            var again = GhostCodec.Encode(s);
            Assert.AreEqual(b64, again, "decoded samples re-encode to identical bytes");
        }

        [Test]
        public void StoredBytesFollowTheWebLayoutWithTheXAxisMirrored()
        {
            var zero = GhostCodec.Encode(new List<GhostSample> { new GhostSample() });
            var expected = new byte[] { 0x00, 0x7d, 0x00, 0x7d, 0x00, 0x7d, 0x00, 0x00, 0x90, 0x01 };   // 32000 x3, heading 0, dist (0+100)*4 = 400
            Assert.AreEqual(Convert.ToBase64String(expected), zero);

            var b = Convert.FromBase64String(GhostCodec.Encode(new List<GhostSample> { new GhostSample { x = 10f, y = 2f, z = -3f, h = 0.5f, d = 12.5f } }));
            Assert.AreEqual(31800, U16(b, 0, 0), "x_web = -10 -> (-10 + 1600) * 20");
            Assert.AreEqual(32040, U16(b, 0, 1)); Assert.AreEqual(31940, U16(b, 0, 2));
            Assert.AreEqual(Round((TAU - 0.5) / TAU * 65536.0), U16(b, 0, 3), "heading_web = -0.5 wrapped into [0, 2pi)");
            Assert.AreEqual(450, U16(b, 0, 4));

            var plus = Convert.FromBase64String(GhostCodec.Encode(new List<GhostSample> { new GhostSample { x = 100f }, new GhostSample { x = -100f } }));
            Assert.AreEqual(30000, U16(plus, 0, 0), "Unity +100 is web -100"); Assert.AreEqual(34000, U16(plus, 1, 0), "Unity -100 is web +100");
        }

        [Test]
        public void DecodesBytesWrittenByTheWebGame()
        {
            // what the web encoder writes for { x: -10, y: 2, z: -3, h: 1.0 rad, d: 12.5 }
            var bytes = new byte[10];
            Action<int, int> put = (o, v) => { bytes[o] = (byte)(v & 255); bytes[o + 1] = (byte)(v >> 8); };
            put(0, Round((-10 + 1600) * 20.0)); put(2, Round((2 + 1600) * 20.0)); put(4, Round((-3 + 1600) * 20.0)); put(6, Round(1.0 / TAU * 65536.0)); put(8, Round((12.5 + 100) * 4.0));
            var s = GhostCodec.Decode(Convert.ToBase64String(bytes), 1);
            Assert.AreEqual(1, s.n);
            Assert.AreEqual(10f, s.x[0], 0.03f, "web x -10 is Unity x +10"); Assert.AreEqual(2f, s.y[0], 0.03f); Assert.AreEqual(-3f, s.z[0], 0.03f); Assert.AreEqual(12.5f, s.d[0], 0.13f);
            Assert.Less(AngDiff(-1.0, s.h[0]), 1e-3, "web heading 1.0 is Unity heading -1.0");
        }

        [Test]
        public void ValuesOutsideTheRangeClampLikeTheWeb()
        {
            var s = GhostCodec.Decode(GhostCodec.Encode(new List<GhostSample> { new GhostSample { x = 5000f, y = -5000f, z = 5000f, d = 1e6f }, new GhostSample { x = -5000f, y = 5000f, z = -5000f, d = -500f } }), 2);
            Assert.AreEqual(1600f, s.x[0], 1e-3f, "web x -5000 clamps to 0"); Assert.AreEqual(-1676.75f, s.x[1], 1e-3f, "web x 5000 clamps to 65535");
            Assert.AreEqual(-1600f, s.y[0], 1e-3f); Assert.AreEqual(1676.75f, s.y[1], 1e-3f);
            Assert.AreEqual(1676.75f, s.z[0], 1e-3f); Assert.AreEqual(-1600f, s.z[1], 1e-3f);
            Assert.AreEqual(65535 / 4f - 100f, s.d[0], 1e-3f); Assert.AreEqual(-100f, s.d[1], 1e-3f);
        }

        [Test]
        public void EmptyShortAndGarbageBase64DoNotThrow()
        {
            Assert.AreEqual(0, GhostCodec.Decode("", 0).n); Assert.AreEqual(0, GhostCodec.Decode(null, 10).n);
            Assert.AreEqual(0, GhostCodec.Decode("AAAA", 5).n, "3 bytes is less than one sample");
            Assert.AreEqual(0, GhostCodec.Decode("AAAAAAAAAAAA", 5).n, "9 bytes is less than one sample");
            Assert.AreEqual(1, GhostCodec.Decode("AAAAAAAAAAAAAAAA", 5).n, "12 bytes = 1 sample and a remainder");
            Assert.AreEqual(0, GhostCodec.Decode("!!!!", 3).n); Assert.AreEqual(0, GhostCodec.Decode("not base64 at all", 3).n); Assert.AreEqual(0, GhostCodec.Decode("A", 1).n); Assert.AreEqual(0, GhostCodec.Decode("====", 1).n);
            Assert.DoesNotThrow(() => GhostCodec.Decode(new string('A', 10001), 100));
            Assert.AreEqual("", GhostCodec.Encode(new List<GhostSample>())); Assert.AreEqual("", GhostCodec.Encode((IList<GhostSample>)null)); Assert.AreEqual("", GhostCodec.Encode((GhostSamples)null));
            var empty = GhostCodec.Decode("", 0); Assert.AreEqual(0, empty.x.Length);
        }

        [Test]
        public void DecodeHonoursTheSampleCountAndUnpaddedInput()
        {
            var list = new List<GhostSample>(); for (int i = 0; i < 4; i++) list.Add(new GhostSample { x = i, d = i });
            string b64 = GhostCodec.Encode(list);
            StringAssert.EndsWith("==", b64, "40 bytes need two padding characters");
            Assert.AreEqual(2, GhostCodec.Decode(b64, 2).n); Assert.AreEqual(4, GhostCodec.Decode(b64, 0).n); Assert.AreEqual(4, GhostCodec.Decode(b64, 10).n);
            Assert.AreEqual(4, GhostCodec.Decode(b64.TrimEnd('='), 4).n, "atob-style input without padding");
            Assert.AreEqual(2, GhostCodec.Decode(GhostCodec.Encode(list, 2), 0).n, "count limits the encoded samples");
        }

        // ------------------------------------------------------------------ GhostTrack
        [Test]
        public void TimeAtInterpolatesALinearGhost()
        {
            var t = LinearGhost();
            Assert.AreEqual(101, t.n); Assert.AreEqual(10f, t.hz); Assert.AreEqual(10f, t.duration);
            Assert.AreEqual(5.0f, t.TimeAt(100f), 1e-4f, "20 m/s: 100 m after 5 s");
            Assert.AreEqual(2.5f, t.TimeAt(50f), 1e-4f);
            Assert.AreEqual(5.05f, t.TimeAt(101f), 1e-3f, "between samples");
            Assert.AreEqual(0.05f, t.TimeAt(1f), 1e-3f);
            Assert.AreEqual(0f, t.TimeAt(0f)); Assert.AreEqual(0f, t.TimeAt(-25f), "before the start");
            Assert.AreEqual(10f, t.TimeAt(200f), 1e-4f); Assert.AreEqual(10f, t.TimeAt(5000f), 1e-4f, "past the end = the last sample time");
        }

        [Test]
        public void GapIsPositiveWhenBehindAndNegativeWhenAhead()
        {
            var t = LinearGhost();
            Assert.AreEqual(1.5f, t.GapAt(100f, 6.5f), 1e-4f, "reached 100 m at 6.5 s, ghost at 5 s: 1.5 s behind");
            Assert.AreEqual(-1f, t.GapAt(100f, 4f), 1e-4f, "ahead of the ghost");
            Assert.AreEqual(0f, t.GapAt(50f, 2.5f), 1e-4f);
        }

        [Test]
        public void TimeAtUsesTheRunningMaximumSoReversingIsHarmless()
        {
            var d = new[] { 0f, 10f, 20f, 15f, 12f, 30f, 40f };
            var list = new List<GhostSample>(); foreach (var v in d) list.Add(new GhostSample { d = v });
            var t = new GhostTrack(new GhostData { time = 0.6, hz = 10, n = d.Length, data = GhostCodec.Encode(list) });
            float prev = -1f;
            for (float x = -5f; x <= 45f; x += 0.5f) { float tm = t.TimeAt(x); Assert.GreaterOrEqual(tm, prev - 1e-6f, "monotonic at " + x); prev = tm; }
            Assert.AreEqual(0.45f, t.TimeAt(25f), 1e-4f, "between the running maxima 20 (index 4) and 30 (index 5)");
            Assert.AreEqual(0.6f, t.TimeAt(40f), 1e-4f);
        }

        [Test]
        public void EmptyGhostTracksAreSafe()
        {
            var t = new GhostTrack(new GhostData { time = 5, hz = 15, n = 10, data = "" });
            Assert.AreEqual(0, t.n); Assert.AreEqual(0f, t.TimeAt(100f)); Assert.AreEqual(3f, t.GapAt(10f, 3f));
            Vector3 p; float h; t.PoseAt(1f, out p, out h); Assert.AreEqual(Vector3.zero, p); Assert.AreEqual(0f, h);
            var noHz = new GhostTrack(new GhostData { time = 5, hz = 0, n = 2, data = GhostCodec.Encode(new List<GhostSample> { new GhostSample(), new GhostSample { d = 15f } }) });
            Assert.AreEqual(15f, noHz.hz, "hz 0 falls back to 15"); Assert.AreEqual(1f / 15f, noHz.TimeAt(1000f), 1e-5f);
        }

        [Test]
        public void PoseAtInterpolatesPositionAndHeadingTheShortWay()
        {
            var list = new List<GhostSample>();
            for (int i = 0; i < 50; i++) list.Add(new GhostSample { x = i * 0.5f, y = 1f, z = -3f, h = i == 0 ? 6.2f : 0.1f, d = i });
            var t = new GhostTrack(new GhostData { time = 4.9, hz = 10, n = 50, data = GhostCodec.Encode(list) });
            Vector3 p; float h;
            t.PoseAt(2.55f, out p, out h);
            Assert.AreEqual(12.75f, p.x, 0.06f); Assert.AreEqual(1f, p.y, 0.03f); Assert.AreEqual(-3f, p.z, 0.03f);
            t.PoseAt(0.05f, out p, out h);
            Assert.AreEqual(0.25f, p.x, 0.06f);
            Assert.Less(AngDiff(h, (6.2 + (0.1 + TAU - 6.2) * 0.5)), 0.01, "6.2 -> 0.1 passes through 2pi, not through 3.15");
            t.PoseAt(-5f, out p, out h); Assert.AreEqual(0f, p.x, 0.03f, "clamped to the start");
            t.PoseAt(99f, out p, out h); Assert.AreEqual(49 * 0.5f, p.x, 0.06f, "clamped to the end");
        }

        // ------------------------------------------------------------------ recorder
        static Race SoloRace()
        {
            var race = new Race(new RaceOptions
            {
                track = "coconut_cove", mode = "timetrial", laps = 3, items = false, seed = 5,
                racers = new List<RacerSpec> { Roster.PlayerSpec("dune_hopper", "pepper", default(KartUpgrades)) },
            });
            race.SetAutopilot(true);
            return race;
        }

        [Test]
        public void RecorderCapturesAFullAutopilotRun()
        {
            var race = SoloRace();
            var rec = new GhostRecorder(race, 15f); race.AddEntity(rec);
            var p = race.player; Vector3 start = p.kart.pos; float startHeading = p.kart.heading, startDist = p.dist;

            race.Simulate(0.5f);
            Assert.AreEqual(RacePhase.Countdown, race.phase); Assert.AreEqual(0, rec.SampleCount, "nothing is recorded during the countdown");
            race.cdRemaining = 0.001f;
            float t = 0f;
            while (!p.finished && t < 400f) { race.Simulate(1f); t += 1f; }
            Assert.IsTrue(p.finished, "the autopilot completes the 3 laps");
            race.Simulate(0.1f);
            Assert.IsTrue(rec.Done); Assert.AreEqual(p.finishTime, rec.FinishTime, 1e-4f);

            int count = rec.SampleCount;
            race.Simulate(2f);
            Assert.AreEqual(count, rec.SampleCount, "nothing is recorded after the finish");

            var g = rec.Export(p.finishTime, p.lapTimes, race.laps);
            Assert.AreEqual(1, g.v); Assert.AreEqual(3, g.laps); Assert.AreEqual(15.0, g.hz); Assert.AreEqual(count, g.n);
            Assert.AreEqual("dune_hopper", g.kart); Assert.AreEqual("pepper", g.driver);
            Assert.AreEqual(p.finishTime, (float)g.time, 1e-4f); Assert.AreEqual(3, g.lapTimes.Count);
            double lapSum = 0; foreach (var l in g.lapTimes) lapSum += l;
            Assert.AreEqual(g.time, lapSum, 0.05, "the lap times add up to the race time");
            Assert.AreEqual(p.finishTime * 15f + 2f, g.n, 2.5f, "about 15 samples per second plus the final one");
            Assert.AreEqual(g.n * 10, Convert.FromBase64String(g.data).Length);

            var s = GhostCodec.Decode(g.data, g.n);
            Assert.AreEqual(g.n, s.n);
            Assert.AreEqual(start.x, s.x[0], 0.5f, "first sample is the grid position, back in Unity space (mirrored twice)"); Assert.AreEqual(start.z, s.z[0], 0.5f); Assert.AreEqual(start.y, s.y[0], 0.5f);
            Assert.Less(AngDiff(startHeading, s.h[0]), 0.1); Assert.AreEqual(startDist, s.d[0], 0.5f);
            float expectLast = race.laps * race.track.length;
            Assert.AreEqual(expectLast, s.d[s.n - 1], 3f, "the last sample is at the finish line (laps x track length)");
            for (int i = 1; i < s.n; i++) Assert.Less(Vector3.Distance(new Vector3(s.x[i], s.y[i], s.z[i]), new Vector3(s.x[i - 1], s.y[i - 1], s.z[i - 1])), 5f, "consecutive samples are 1/15 s apart (max ~60 m/s)");

            // the stored ghost plugs into the save and the search helper
            Save.UseInMemory();
            Assert.IsTrue(Save.Instance.SetGhost("coconut_cove", g));
            var track = new GhostTrack(Save.Instance.Ghost("coconut_cove"));
            Assert.AreEqual(g.n, track.n); Assert.AreEqual(p.finishTime, track.duration, 1e-3f);
            Assert.AreEqual(p.finishTime, track.TimeAt(1e6f), 0.15f, "the end of the ghost is the finish");
            Assert.AreEqual(g.lapTimes[0], track.TimeAt(race.track.length), 0.25, "lap 1 ends when the ghost has covered one track length");
            Assert.AreEqual(0f, track.GapAt(race.track.length, (float)g.lapTimes[0]), 0.25f);
            Vector3 pos; float heading; track.PoseAt(5f, out pos, out heading);
            Assert.Greater(Vector3.Distance(pos, start), 5f, "5 s into the run the kart has left the grid");
        }

        [Test]
        public void RecorderSamplesAtTheRequestedRate()
        {
            var race = SoloRace();
            var rec = new GhostRecorder(race, 10f); race.AddEntity(rec);
            race.cdRemaining = 0.001f;
            race.Simulate(5f);
            Assert.AreEqual(5 * 10, rec.SampleCount, 2, "10 Hz for 5 s");
            Assert.AreEqual(10f, rec.Hz); Assert.IsFalse(rec.Done);
            var g = rec.Export(0f, null, 3);
            Assert.AreEqual(10.0, g.hz); Assert.AreEqual(0, g.lapTimes.Count); Assert.AreEqual(0.0, g.time, "no time before the finish: the save will reject it");
        }

        [Test]
        public void RecorderRateIsClamped()
        {
            var race = SoloRace();
            Assert.AreEqual(1f, new GhostRecorder(race, 0f).Hz); Assert.AreEqual(60f, new GhostRecorder(race, 500f).Hz); Assert.AreEqual(15f, new GhostRecorder(race, float.NaN).Hz);
            Assert.AreEqual(15f, new GhostRecorder(race).Hz);
        }
    }
}
