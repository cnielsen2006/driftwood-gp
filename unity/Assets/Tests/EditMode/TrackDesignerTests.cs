using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;
using DriftwoodGP.Menus;

namespace DriftwoodGP.Tests
{
    /// <summary>Track Designer: JSON format, path compiler, validator (calibrated on the 18 built-ins), the custom track store and the bundled sample.</summary>
    public class TrackDesignerTests
    {
        static readonly string[] AllTracks = QaTrackTests.AllTracks;
        static readonly CultureInfoHolder Ci = new CultureInfoHolder();
        sealed class CultureInfoHolder { public System.Globalization.CultureInfo C = System.Globalization.CultureInfo.InvariantCulture; }

        static string SampleText() { var ta = Resources.Load<TextAsset>("Tracks/sample_loop"); Assert.IsNotNull(ta, "Resources/Tracks/sample_loop.json"); return ta.text; }
        static TrackDef Sample() { var errs = new List<string>(); var d = TrackJson.FromJson(SampleText(), errs); Assert.IsNotNull(d, string.Join("; ", errs)); return d; }
        static string F(float v) { return v.ToString("R", Ci.C); }

        /// <summary>A rounded square lap (web coordinates, counter-clockwise = left turns), `half` m from the centre, fillet radius r.</summary>
        static string SquareJson(string id, float half, float r, string extra = "", string pathExtra = "")
        {
            string c(float x, float z) { return "{ \"x\": " + F(x) + ", \"z\": " + F(z) + ", \"r\": " + F(r) + ", \"y\": 2, \"w\": 16 }"; }
            return "{ \"format\": 1, \"id\": \"" + id + "\", \"name\": \"Square\", \"theme\": \"beach\", \"path\": { \"corners\": [" + c(half, half) + "," + c(half, -half) + "," + c(-half, -half) + "," + c(-half, half) + "]" + pathExtra + " }" + extra + " }";
        }

        // ================================================================== JSON round trip
        [TestCaseSource(nameof(AllTracks))]
        public void EveryBuiltInSurvivesAJsonRoundTrip(string id)
        {
            var a = TrackRegistry.Get(id); string json = TrackJson.ToJson(a);
            var errs = new List<string>(); var b = TrackJson.FromJson(json, errs);
            Assert.IsNotNull(b, id + ": " + string.Join("; ", errs)); Assert.AreEqual(0, errs.Count, id + ": " + string.Join("; ", errs));
            Assert.AreEqual(a.id, b.id); Assert.AreEqual(a.name, b.name); Assert.AreEqual(a.theme, b.theme); Assert.AreEqual(a.laps, b.laps); Assert.AreEqual(a.shoulder, b.shoulder, 1e-6f);
            Assert.AreEqual(a.points.Length, b.points.Length, id + " points");
            for (int i = 0; i < a.points.Length; i++)
            {
                var p = a.points[i]; var q = b.points[i];
                Assert.AreEqual(p.x, q.x, 1e-6f, id + " p" + i); Assert.AreEqual(p.y, q.y, 1e-6f); Assert.AreEqual(p.z, q.z, 1e-6f); Assert.AreEqual(p.w, q.w, 1e-6f); Assert.AreEqual(p.bank, q.bank, 1e-6f);
            }
            Assert.AreEqual(a.sections.Count, b.sections.Count, id + " sections");
            for (int i = 0; i < a.sections.Count; i++)
            {
                var s = a.sections[i]; var t = b.sections[i];
                Assert.AreEqual(s.from, t.from); Assert.AreEqual(s.to, t.to); Assert.AreEqual(s.style ?? "", t.style ?? ""); Assert.AreEqual(s.shoulder, t.shoulder); Assert.AreEqual(s.elevated, t.elevated);
                Assert.AreEqual(s.surface ?? "", t.surface ?? ""); Assert.AreEqual(s.gap, t.gap); Assert.AreEqual(s.respawnBack, t.respawnBack);
            }
            Assert.AreEqual(a.boostPads.Count, b.boostPads.Count); for (int i = 0; i < a.boostPads.Count; i++) { var s = a.boostPads[i]; var t = b.boostPads[i]; Assert.AreEqual(s.s, t.s); Assert.AreEqual(s.lat, t.lat); Assert.AreEqual(s.len, t.len); Assert.AreEqual(s.widthFrac, t.widthFrac); }
            Assert.AreEqual(a.ramps.Count, b.ramps.Count); for (int i = 0; i < a.ramps.Count; i++) { var s = a.ramps[i]; var t = b.ramps[i]; Assert.AreEqual(s.s, t.s); Assert.AreEqual(s.lat, t.lat); Assert.AreEqual(s.len, t.len); Assert.AreEqual(s.widthFrac, t.widthFrac); Assert.AreEqual(s.height, t.height); }
            Assert.AreEqual(a.coins.Count, b.coins.Count); for (int i = 0; i < a.coins.Count; i++) { var s = a.coins[i]; var t = b.coins[i]; Assert.AreEqual(s.s, t.s); Assert.AreEqual(s.lat, t.lat); Assert.AreEqual(s.count, t.count); Assert.AreEqual(s.spacing, t.spacing); Assert.AreEqual(s.pattern, t.pattern); Assert.AreEqual(s.amp, t.amp); Assert.AreEqual(s.height, t.height); }
            Assert.AreEqual(a.itemBoxes.Count, b.itemBoxes.Count); for (int i = 0; i < a.itemBoxes.Count; i++) { Assert.AreEqual(a.itemBoxes[i].s, b.itemBoxes[i].s); Assert.AreEqual(a.itemBoxes[i].count, b.itemBoxes[i].count); Assert.AreEqual(a.itemBoxes[i].spread, b.itemBoxes[i].spread); }
            Assert.AreEqual(a.hazards.Count, b.hazards.Count);
            for (int i = 0; i < a.hazards.Count; i++)
            {
                var s = a.hazards[i]; var t = b.hazards[i]; Assert.AreEqual(s.type, t.type); Assert.AreEqual(s.s, t.s); Assert.AreEqual(s.lat, t.lat);
                Assert.AreEqual(s.num.Count, t.num.Count); foreach (var kv in s.num) Assert.AreEqual(kv.Value, t.Num(kv.Key, -999f), id + " hazard num " + kv.Key);
                Assert.AreEqual(s.str.Count, t.str.Count); foreach (var kv in s.str) Assert.AreEqual(kv.Value, t.Str(kv.Key, null));
            }
            var ia = a.terrain.island; var ib = b.terrain.island;
            Assert.AreEqual(ia.n, ib.n); Assert.AreEqual(ia.s, ib.s); Assert.AreEqual(ia.e, ib.e); Assert.AreEqual(ia.w, ib.w); Assert.AreEqual(ia.radius, ib.radius); Assert.AreEqual(ia.wobble, ib.wobble);
            Assert.AreEqual(a.terrain.dunes, b.terrain.dunes); Assert.AreEqual(a.terrain.layered, b.terrain.layered); Assert.AreEqual(a.terrain.bays.Count, b.terrain.bays.Count);
            for (int i = 0; i < a.terrain.bays.Count; i++) { Assert.AreEqual(a.terrain.bays[i].cx, b.terrain.bays[i].cx); Assert.AreEqual(a.terrain.bays[i].cz, b.terrain.bays[i].cz); Assert.AreEqual(a.terrain.bays[i].r, b.terrain.bays[i].r); }
            var va = TrackExtra.Get<VolcanoDef>(a.terrain.extra, "volcano"); var vb = TrackExtra.Get<VolcanoDef>(b.terrain.extra, "volcano");
            if (va != null) { Assert.IsNotNull(vb); Assert.AreEqual(va.cx, vb.cx); Assert.AreEqual(va.cz, vb.cz); Assert.AreEqual(va.R, vb.R); Assert.AreEqual(va.H, vb.H); Assert.AreEqual(va.craterR, vb.craterR); Assert.AreEqual(va.craterDepth, vb.craterDepth); }
            var ha = TrackExtra.Get<List<HillDef>>(a.terrain.extra, "hills"); var hb = TrackExtra.Get<List<HillDef>>(b.terrain.extra, "hills");
            if (ha != null) { Assert.IsNotNull(hb); Assert.AreEqual(ha.Count, hb.Count); for (int i = 0; i < ha.Count; i++) { Assert.AreEqual(ha[i].cx, hb[i].cx); Assert.AreEqual(ha[i].cz, hb[i].cz); Assert.AreEqual(ha[i].r, hb[i].r); Assert.AreEqual(ha[i].h, hb[i].h); } }
            var sa = a.scenery; var sb = b.scenery;
            Assert.AreEqual(sa.density, sb.density); Assert.AreEqual(sa.seed, sb.seed); Assert.AreEqual(sa.signs, sb.signs); Assert.AreEqual(sa.kinds.Count, sb.kinds.Count); foreach (var kv in sa.kinds) Assert.AreEqual(kv.Value, sb.kinds[kv.Key]);
            Assert.AreEqual(sa.placements.Count, sb.placements.Count);
            for (int i = 0; i < sa.placements.Count; i++)
            {
                var s = sa.placements[i]; var t = sb.placements[i]; Assert.AreEqual(s.kind, t.kind); Assert.AreEqual(s.hasAt, t.hasAt); Assert.AreEqual(s.scale, t.scale); Assert.AreEqual(s.rot, t.rot);
                if (s.hasAt) { Assert.AreEqual(s.atX, t.atX); Assert.AreEqual(s.atZ, t.atZ); } else { Assert.AreEqual(s.s, t.s); Assert.AreEqual(s.lat, t.lat); }
            }
            Assert.AreEqual(sa.clearZones.Count, sb.clearZones.Count); for (int i = 0; i < sa.clearZones.Count; i++) { Assert.AreEqual(sa.clearZones[i].x, sb.clearZones[i].x); Assert.AreEqual(sa.clearZones[i].z, sb.clearZones[i].z); Assert.AreEqual(sa.clearZones[i].r, sb.clearZones[i].r); }
            Assert.AreEqual(new Track(a).length, new Track(b).length, 0.01f, id + " lap length");
        }

        [Test]
        public void ToJsonIsPrettyReadableAndMentionsWhatItDrops()
        {
            string json = TrackJson.ToJson(TrackRegistry.Get("pocket_putt"));
            StringAssert.Contains("\"dropped\"", json); StringAssert.Contains("minigolf", json); Assert.Greater(json.Split('\n').Length, 60, "one control point per line");
            Assert.AreEqual(MiniJson.Serialize(MiniJson.Parse(json)), MiniJson.Serialize(MiniJson.Parse(TrackJson.ToJson(TrackRegistry.Get("pocket_putt"), false))), "pretty and compact text hold the same data");
            CollectionAssert.DoesNotContain(TrackJson.Dropped(TrackRegistry.Get("coconut_cove")), "path");
        }

        [Test]
        public void ToJsonKeepsThePathBlockAndRecompilesIt()
        {
            var d = TrackJson.FromJson(SquareJson("sq_path", 200f, 40f, "", ", \"bank\": 0.1"), null); Assert.IsNotNull(d.extra["path"]);
            string json = TrackJson.ToJson(d); StringAssert.Contains("\"path\"", json); StringAssert.Contains("\"points\"", json);
            var e = TrackJson.FromJson(json, null); Assert.AreEqual(d.points.Length, e.points.Length);
            for (int i = 0; i < d.points.Length; i++) Assert.AreEqual(d.points[i].x, e.points[i].x, 1e-4f);
        }

        // ================================================================== validator on the built-ins (the calibration)
        [TestCaseSource(nameof(AllTracks))]
        public void EveryBuiltInValidatesWithoutErrors(string id)
        {
            var r = TrackValidator.Validate(TrackRegistry.Get(id), false);
            Assert.IsTrue(r.ok, id + ":\n" + r.ToText()); Assert.AreEqual(0, r.ErrorCount);
            Assert.Greater(r.length, 700f); Assert.Less(r.length, 1400f); Assert.Greater(r.minRadius, 9f); Assert.Greater(r.corners.Count, 2); Assert.Greater(r.straights.Count, 0);
            Assert.LessOrEqual(r.WarningCount, 5, id + " should have few warnings:\n" + r.ToText());
        }

        [TestCase("glacier_bay")] [TestCase("firefly_hollow")] [TestCase("redwood_run")] [TestCase("coconut_cove")]
        public void BuiltInsPassTheAiSimulation(string id)
        {
            var r = TrackValidator.Validate(TrackRegistry.Get(id), true);
            Assert.IsTrue(r.ok, r.ToText()); Assert.IsTrue(r.simulated); Assert.AreEqual(8, r.aiFinished); Assert.LessOrEqual(r.aiRespawns, 4); Assert.Greater(r.aiLapSeconds, 25f); Assert.Less(r.aiLapSeconds, 70f);
        }

        [Test]
        public void SimulationIsDeterministic()
        {
            var a = TrackValidator.Validate(TrackRegistry.Get("moonlit_marina"), true); var b = TrackValidator.Validate(TrackRegistry.Get("moonlit_marina"), true);
            Assert.AreEqual(a.aiLapSeconds, b.aiLapSeconds, 1e-4f); Assert.AreEqual(a.aiRespawns, b.aiRespawns);
        }

        // ================================================================== path compiler
        [Test]
        public void FilletedSquareHasTheExpectedLength()
        {
            var d = TrackJson.FromJson(SquareJson("sq_len", 200f, 40f), null); Assert.IsNotNull(d);
            float expect = 4f * (400f - 80f) + 2f * Mathf.PI * 40f;          // four straights + one full circle
            var spec = (PathSpec)d.extra["path"]; var res = TrackPath.Build(spec, new List<string>());
            Assert.AreEqual(expect, res.perimeter, expect * 0.004f, "compiled polyline"); Assert.AreEqual(expect, new Track(d).length, expect * 0.006f, "track length");
            foreach (var r in res.radius) Assert.AreEqual(40f, r, 1e-3f);
            Assert.GreaterOrEqual(d.points.Length, 6); Assert.LessOrEqual(d.points.Length, 400);
        }

        [Test]
        public void FilletRadiiAreClampedToFitTheirEdge()
        {
            var spec = new PathSpec(); foreach (var p in new[] { new Vector2(50, 50), new Vector2(50, -50), new Vector2(-50, -50), new Vector2(-50, 50) }) spec.corners.Add(new PathCorner { x = p.x, z = p.y, r = 80f });
            var notes = new List<string>(); var res = TrackPath.Build(spec, new List<string>(), notes);
            Assert.IsNotNull(res); Assert.AreEqual(4, notes.Count); foreach (var r in res.radius) { Assert.Less(r, 80f); Assert.AreEqual(48f, r, 0.5f, "(100 m edge - 4 m straight) / 2"); }
            var d = TrackJson.FromJson(SquareJson("sq_clamp", 50f, 80f), null); Assert.IsNotNull(d);
            var issues = new List<TrackIssue>(); TrackJson.Read(SquareJson("sq_clamp", 50f, 80f), issues); Assert.IsTrue(issues.Exists(i => i.code == "path_radius_clamped" && i.severity == "warning"));
        }

        [TestCase(30f)] [TestCase(40f)] [TestCase(60f)]
        public void TheValidatorMeasuresTheRequestedCornerRadius(float r)
        {
            var d = TrackJson.FromJson(SquareJson("sq_r" + (int)r, 220f, r), null); var rep = TrackValidator.Validate(d, false);
            Assert.AreEqual(4, rep.corners.Count, rep.ToText());
            foreach (var c in rep.corners) { Assert.AreEqual("left", c.dir); Assert.AreEqual(r, c.radius, r * 0.15f, "radius of the corner at s=" + c.from); Assert.AreEqual(90f, c.angleDeg, 12f); }
            Assert.AreEqual(r, rep.minRadius, r * 0.25f);
        }

        [Test]
        public void ClockwiseLapsTurnRightAndBankLeansIntoTheCorner()
        {
            var ccw = TrackJson.FromJson(SquareJson("sq_ccw", 200f, 40f, "", ", \"bank\": 0.2"), null);
            float min = 0, max = 0; foreach (var p in ccw.points) { min = Mathf.Min(min, p.bank); max = Mathf.Max(max, p.bank); }
            Assert.AreEqual(-5f, min, 0.1f, "bank * 1000 / r = 5 deg, left turns lean left (negative)"); Assert.AreEqual(0f, max, 1e-4f);
            string cw = "{ \"id\": \"sq_cw\", \"name\": \"Square\", \"theme\": \"beach\", \"path\": { \"bank\": 0.2, \"corners\": [ {\"x\":-200,\"z\":200,\"r\":40}, {\"x\":-200,\"z\":-200,\"r\":40}, {\"x\":200,\"z\":-200,\"r\":40}, {\"x\":200,\"z\":200,\"r\":40} ] } }";
            var d = TrackJson.FromJson(cw, null); min = 0; max = 0; foreach (var p in d.points) { min = Mathf.Min(min, p.bank); max = Mathf.Max(max, p.bank); }
            Assert.AreEqual(5f, max, 0.1f); Assert.AreEqual(0f, min, 1e-4f); Assert.AreEqual("right", TrackValidator.Validate(d, false).corners[0].dir);
            var big = TrackJson.FromJson(SquareJson("sq_bigbank", 200f, 20f, "", ", \"bank\": 0.9"), null); max = 0; foreach (var p in big.points) max = Mathf.Max(max, Mathf.Abs(p.bank)); Assert.AreEqual(16f, max, 0.1f, "bank is capped at 16 deg");
        }

        [Test]
        public void TheStartLineSitsInTheMiddleOfTheStraightIntoCornerZero()
        {
            var spec = ((PathSpec)TrackJson.FromJson(SquareJson("sq_start", 200f, 40f), null).extra["path"]);
            var res = TrackPath.Build(spec, new List<string>()); Assert.AreEqual(320f, res.startStraight, 0.01f); Assert.AreEqual(160f, res.startBehind, 0.01f);
            var p0 = res.points[0]; Assert.AreEqual(200f, p0.z, 0.01f, "on the edge corners[3] -> corners[0] (z = 200)"); Assert.AreEqual(0f, p0.x, 0.02f, "midpoint of x -160 .. +160");
            spec.startOffset = 100f; res = TrackPath.Build(spec, new List<string>()); Assert.AreEqual(260f, res.startBehind, 0.01f); Assert.AreEqual(100f, res.points[0].x, 0.02f);
            spec.startOffset = 5000f; res = TrackPath.Build(spec, new List<string>()); Assert.AreEqual(312f, res.startBehind, 0.01f, "clamped: at least 8 m of straight ahead of the line");
            spec.startOffset = -5000f; res = TrackPath.Build(spec, new List<string>()); Assert.AreEqual(30f, res.startBehind, 0.01f, "clamped: at least 30 m behind the line");
        }

        [Test]
        public void ThePathInterpolatesHeightAndWidthBetweenTheCorners()
        {
            var spec = new PathSpec(); float[] ys = { 2f, 8f, 8f, 2f };
            var xs = new[] { new Vector2(200, 200), new Vector2(200, -200), new Vector2(-200, -200), new Vector2(-200, 200) };
            for (int i = 0; i < 4; i++) spec.corners.Add(new PathCorner { x = xs[i].x, z = xs[i].y, r = 40f, y = ys[i], w = i == 0 ? 20f : 14f });
            var res = TrackPath.Build(spec, new List<string>()); float yMin = 99, yMax = -99, wMin = 99, wMax = 0;
            foreach (var p in res.points) { yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y); wMin = Mathf.Min(wMin, p.w); wMax = Mathf.Max(wMax, p.w); }
            Assert.AreEqual(2f, yMin, 0.05f); Assert.AreEqual(8f, yMax, 0.05f); Assert.AreEqual(14f, wMin, 0.05f); Assert.AreEqual(20f, wMax, 0.05f);
        }

        [Test]
        public void BrokenPathsAreRejectedWithAMessage()
        {
            var errs = new List<string>();
            Assert.IsNull(TrackPath.Compile(new PathSpec(), errs)); Assert.AreEqual(1, errs.Count);
            var spec = new PathSpec(); spec.corners.Add(new PathCorner { x = 0, z = 0 }); spec.corners.Add(new PathCorner { x = 0.2f, z = 0 }); spec.corners.Add(new PathCorner { x = 100, z = 100 });
            errs.Clear(); Assert.IsNull(TrackPath.Compile(spec, errs)); StringAssert.Contains("same point", errs[0]);
            spec = new PathSpec(); spec.corners.Add(new PathCorner { x = 0, z = 0 }); spec.corners.Add(new PathCorner { x = 200, z = 0 }); spec.corners.Add(new PathCorner { x = 0, z = 1 });
            errs.Clear(); Assert.IsNull(TrackPath.Compile(spec, errs)); StringAssert.Contains("turns back", errs[0]);
            var issues = new List<TrackIssue>(); Assert.IsNull(TrackJson.Read("{ \"id\": \"abc\", \"name\": \"x\", \"theme\": \"beach\", \"path\": { \"corners\": [ {\"x\":0,\"z\":0}, {\"x\":10,\"z\":0} ] } }", issues));
            Assert.IsTrue(issues.Exists(i => i.code == "path_invalid"));
        }

        // ================================================================== deliberately broken tracks -> expected codes
        static TrackReport Check(TrackDef d) { return TrackValidator.Validate(d, false); }
        static void ExpectError(TrackReport r, string code) { Assert.IsTrue(r.HasError(code), "expected error " + code + ":\n" + r.ToText()); Assert.IsFalse(r.ok); }

        [Test] public void TooTightCornerIsAnError()
        {
            var r = Check(TrackJson.FromJson(SquareJson("tight_sq", 200f, 6f), null)); ExpectError(r, "corner_too_tight");
            StringAssert.Contains("radius", r.issues.Find(i => i.code == "corner_too_tight").message);
            Assert.IsTrue(Check(TrackJson.FromJson(SquareJson("ok_sq", 200f, 40f), null)).issues.TrueForAll(i => i.code != "corner_too_tight"));
        }

        [Test] public void SelfCrossingAtTheSameLevelIsAnError()
        {
            string bow = "{ \"id\": \"bow_tie\", \"name\": \"Bow\", \"theme\": \"beach\", \"path\": { \"corners\": [ {\"x\":200,\"z\":200,\"r\":30}, {\"x\":-200,\"z\":-200,\"r\":30}, {\"x\":200,\"z\":-200,\"r\":30}, {\"x\":-200,\"z\":200,\"r\":30} ] } }";
            ExpectError(Check(TrackJson.FromJson(bow, null)), "self_overlap");
        }

        [Test] public void ABridgeNeedsLayeredTerrainAndADeckSection()
        {
            string bow = "{ \"id\": \"bridge_bow\", \"name\": \"Bow\", \"theme\": \"beach\", \"path\": { \"corners\": [ {\"x\":200,\"z\":200,\"r\":30,\"y\":2}, {\"x\":-200,\"z\":-200,\"r\":30,\"y\":2}, {\"x\":200,\"z\":-200,\"r\":30,\"y\":10}, {\"x\":-200,\"z\":200,\"r\":30,\"y\":10} ] } }";
            var d = TrackJson.FromJson(bow, null); var r = Check(d); Assert.IsFalse(r.HasError("self_overlap"), r.ToText()); ExpectError(r, "crossing_not_layered");
            d.terrain.layered = true; ExpectError(Check(d), "crossing_not_deck");
        }

        [Test] public void ItemBoxOnARampIsAnError()
        {
            var d = Sample(); Assert.IsTrue(Check(d).ok);
            d.ramps.Add(new RampDef { s = 598f, lat = 0f, len = 10f, widthFrac = 0.95f, height = 1.5f }); ExpectError(Check(d), "itembox_on_ramp");
        }

        [Test] public void UnknownThemeIsAnError() { var d = Sample(); d.theme = "lava_land"; ExpectError(Check(d), "theme_unknown"); }
        [Test] public void PadBeyondTheLapIsAnError() { var d = Sample(); d.boostPads.Add(new PadDef { s = 5000f }); ExpectError(Check(d), "s_out_of_range"); }
        [Test] public void PadAtNegativeSIsAnError() { var d = Sample(); d.boostPads.Add(new PadDef { s = -3f }); ExpectError(Check(d), "s_out_of_range"); }
        [Test] public void BadIdNameLapsAndHazardAreErrors()
        {
            var d = Sample(); d.id = "Bad Id!"; ExpectError(Check(d), "id_invalid");
            d = Sample(); d.name = new string('x', 40); ExpectError(Check(d), "name_invalid");
            d = Sample(); d.laps = 9; ExpectError(Check(d), "laps_range");
            d = Sample(); d.hazards.Add(new HazardDef { type = "meteor", s = 300f }); ExpectError(Check(d), "hazard_unknown");
            d = Sample(); d.sections.Add(new SectionDef { from = 100f, to = 200f, surface = "lava" }); ExpectError(Check(d), "surface_unknown");
            d = Sample(); d.sections.Add(new SectionDef { from = 300f, to = 200f }); ExpectError(Check(d), "section_range");
            d = Sample(); d.itemBoxes.Clear(); ExpectError(Check(d), "item_boxes_few");
        }

        [Test] public void WidthSlopeLengthAndStartProblemsAreCaught()
        {
            var d = Sample(); d.points[3].w = 40f; ExpectError(Check(d), "width_range");
            d = Sample(); d.points[5].y = 60f; ExpectError(Check(d), "slope_steep");
            d = Sample(); for (int i = 0; i < d.points.Length; i++) { d.points[i].x *= 0.2f; d.points[i].z *= 0.2f; } ExpectError(Check(d), "lap_length");
            var sq = TrackJson.FromJson(SquareJson("start_far", 200f, 40f, "", ", \"startOffset\": -1500"), null); Assert.IsFalse(Check(sq).HasError("start_grid"), "the clamp keeps 30 m behind the line");
            sq = TrackJson.FromJson(SquareJson("start_corner", 200f, 30f, "", ", \"startOffset\": 1500"), null); var sr = Check(sq);     // the line 8 m before the first corner
            Assert.Less(sr.startAhead, 20f, sr.ToText()); Assert.IsTrue(sr.Has("start_grid") || sr.Has("start_short"), sr.ToText());
        }

        [Test] public void AGapWithoutARampIsAnError()
        {
            var d = Sample(); d.sections.Add(new SectionDef { from = 400f, to = 440f, gap = true, respawnBack = 60f }); ExpectError(Check(d), "gap_no_ramp");
        }

        [Test] public void MalformedJsonIsReported()
        {
            TrackDef d; foreach (var text in new[] { "{ not json", "", "[1,2,3]", "{\"id\": \"abc\",}", "\"just a string\"", "{\"id\": \"a\" \"name\": \"b\"}" })
            {
                var r = TrackValidator.ValidateJson(text, false, out d); Assert.IsNull(d, text); Assert.IsFalse(r.ok); Assert.IsTrue(r.issues.Exists(i => i.code == "json_malformed"), text + ":\n" + r.ToText());
            }
            var errs = new List<string>(); Assert.IsNull(TrackJson.FromJson("{ nope", errs)); Assert.AreEqual(1, errs.Count);
        }

        [Test] public void MissingFieldsAreReported()
        {
            TrackDef d; var r = TrackValidator.ValidateJson("{ \"format\": 1 }", false, out d); Assert.IsNull(d);
            int missing = 0; foreach (var i in r.issues) if (i.code == "missing_field") missing++; Assert.GreaterOrEqual(missing, 4, r.ToText());
            r = TrackValidator.ValidateJson("{ \"id\": \"abc\", \"name\": \"x\", \"theme\": \"beach\" }", false, out d); Assert.IsNull(d); StringAssert.Contains("geometry", r.issues.Find(i => i.code == "missing_field").message);
            r = TrackValidator.ValidateJson("{ \"id\": \"abc\", \"name\": \"x\", \"theme\": \"beach\", \"points\": [[0,0,0,16,0],[10,0,0,16,0],[20,0,10,16,0]] }", false, out d);
            Assert.IsTrue(r.HasError("points_count"), r.ToText());
        }

        [Test] public void WrongTypesAndUnknownKeysGetAJsonPath()
        {
            var errs = new List<string>(); string json = SampleText().Replace("\"len\": 9", "\"len\": \"nine\"").Replace("\"format\": 1,", "\"format\": 1, \"colour\": 3,");
            var d = TrackJson.FromJson(json, errs); Assert.IsNotNull(d, "a wrong type must not make the file unusable");
            Assert.IsTrue(errs.Exists(e => e.StartsWith("boostPads[0].len: expected number")), string.Join("\n", errs)); Assert.IsTrue(errs.Exists(e => e.StartsWith("colour: unknown key")), string.Join("\n", errs));
            var rep = TrackValidator.ValidateJson(json, false, out d); Assert.IsTrue(rep.HasError("json_type")); Assert.IsFalse(rep.ok); Assert.IsTrue(rep.issues.Exists(i => i.code == "json_unknown_key" && i.severity == "warning"));
            errs.Clear(); TrackJson.FromJson("{ \"id\": \"abc_def\", \"name\": \"x\", \"theme\": \"beach\", \"points\": [[0,0,0,16,0],[1,2,3],\"x\"] }", errs);
            Assert.IsTrue(errs.Exists(e => e.StartsWith("points[1]:")) && errs.Exists(e => e.StartsWith("points[2]:")), string.Join("\n", errs));
        }

        [Test] public void HostileSizesAreRefusedNotCrashed()
        {
            TrackDef d; TrackReport r;
            r = TrackValidator.ValidateJson(new string(' ', 300 * 1024) + "{}", false, out d); Assert.IsNull(d); Assert.IsTrue(r.Has("json_too_large"));
            var sb = new StringBuilder("{ \"id\": \"big_pts\", \"name\": \"x\", \"theme\": \"beach\", \"points\": ["); for (int i = 0; i < 401; i++) sb.Append(i > 0 ? "," : "").Append("[").Append(i % 300).Append(",0,").Append(i / 2).Append(",16,0]"); sb.Append("] }");
            r = TrackValidator.ValidateJson(sb.ToString(), false, out d); Assert.IsTrue(r.Has("json_limits"), r.ToText());
            string text = SampleText(); int at = text.IndexOf("\"coins\": [", StringComparison.Ordinal); Assert.GreaterOrEqual(at, 0);
            var coins = new StringBuilder(); for (int i = 0; i < 250; i++) coins.Append(i > 0 ? "," : "").Append("{ \"s\": ").Append(i * 3).Append(" }");
            r = TrackValidator.ValidateJson(text.Substring(0, at) + "\"coins\": [" + coins + "], \"junk\": 1" + text.Substring(text.IndexOf("],", at, StringComparison.Ordinal) + 1), false, out d); Assert.IsTrue(r.Has("json_limits"), r.ToText());
            r = TrackValidator.ValidateJson(text.Replace("\"count\": 6, \"spacing\": 4.5, \"pattern\": \"line\"", "\"count\": 5000, \"spacing\": 4.5, \"pattern\": \"line\""), false, out d); ExpectError(r, "feature_limits");
            r = TrackValidator.ValidateJson(text.Replace("\"x\": 184", "\"x\": 1e9"), false, out d); Assert.IsTrue(r.Has("json_limits"), r.ToText());
            r = TrackValidator.ValidateJson(text.Replace("\"x\": 184", "\"x\": 1e999"), false, out d); Assert.IsTrue(r.Has("json_limits"), r.ToText());
            r = TrackValidator.ValidateJson(new string('[', 200) + new string(']', 200), false, out d); Assert.IsTrue(r.Has("json_malformed"));
            var many = new StringBuilder("{ \"id\": \"many_c\", \"name\": \"x\", \"theme\": \"beach\", \"path\": { \"corners\": ["); for (int i = 0; i < 100; i++) many.Append(i > 0 ? "," : "").Append("{ \"x\": ").Append(i * 10).Append(", \"z\": ").Append(i % 2 * 50).Append(" }"); many.Append("] } }");
            r = TrackValidator.ValidateJson(many.ToString(), false, out d); Assert.IsTrue(r.Has("path_invalid"), r.ToText());
        }

        // ================================================================== theme extras
        [Test] public void VolcanoTracksNeverMissTheirVolcano()
        {
            string json = SquareJson("lava_sq", 200f, 40f).Replace("\"theme\": \"beach\"", "\"theme\": \"volcano\"");
            var d = TrackJson.FromJson(json, null); var v = TrackExtra.Get<VolcanoDef>(d.terrain.extra, "volcano"); Assert.IsNotNull(v, "synthesised by the loader");
            Assert.AreEqual(0f, v.cx, 1f); Assert.AreEqual(0f, v.cz, 1f); Assert.Greater(v.R, 200f);
            Assert.IsTrue(TrackValidator.Validate(d, false).issues.TrueForAll(i => i.severity != "error" || i.code == "item_boxes_few"));
            d.terrain.extra.Remove("volcano");           // a hand-built def with no volcano at all: the theme falls back to a default one instead of throwing
            var t = new Track(d); var field = TerrainField.Create(t, Themes.Get("volcano")); float h = field.Height(10f, 10f); Assert.IsFalse(float.IsNaN(h));
            var col = Themes.Get("volcano").terrain.color(10f, h, 10f, field.env); Assert.IsFalse(float.IsNaN(col.r));
        }

        [Test] public void RedwoodAndSeasideJsonTracksGetNoLandmarkSets()
        {
            var r = TrackJson.FromJson(SquareJson("wood_sq", 200f, 40f).Replace("\"beach\"", "\"redwood\""), null); var rd = TrackExtra.Get<RedwoodDef>(r.extra, "redwood"); Assert.IsNotNull(rd); Assert.IsTrue(rd.none);
            var s = TrackJson.FromJson(SquareJson("sea_sq", 200f, 40f).Replace("\"beach\"", "\"seaside\""), null); var sd = TrackExtra.Get<SeasideDef>(s.extra, "seaside"); Assert.IsNotNull(sd); Assert.IsTrue(sd.none);
            Assert.IsFalse(new RedwoodDef().none, "the built-in Redwood Run keeps its set pieces"); CollectionAssert.IsEmpty(TrackJson.Dropped(r)); CollectionAssert.IsEmpty(TrackJson.Dropped(s));
            Assert.IsNull(TrackExtra.Get<JungleDef>(TrackJson.FromJson(SquareJson("jun_sq", 200f, 40f).Replace("\"beach\"", "\"jungle\""), null).extra, "jungle"), "jungle / night / minigolf fall back to their (empty) defaults");
        }

        // ================================================================== the store
        string dir;
        [SetUp] public void SetUp() { dir = Path.Combine(Application.temporaryCachePath, "tracks-test-" + Guid.NewGuid().ToString("N")); CustomTracks.DirOverride = dir; CustomTracks.Reload(); }
        [TearDown] public void TearDown() { CustomTracks.DirOverride = null; CustomTracks.Clear(); try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception) { /* ignore */ } }

        static TrackDef Edited(string id, string name) { var d = Sample(); d.id = id; d.name = name; return d; }

        [Test] public void SaveLoadDeleteAndReRegister()
        {
            int builtIns = 18; Assert.AreEqual(Path.Combine(dir, "x").Replace('\\', '/'), Path.Combine(CustomTracks.UserDir, "x").Replace('\\', '/'));
            string err; Assert.IsTrue(CustomTracks.Save(Edited("tmp_one", "Tmp One"), out err), err);
            Assert.IsTrue(File.Exists(Path.Combine(dir, "tmp_one.json"))); Assert.IsFalse(File.Exists(Path.Combine(dir, "tmp_one.json.tmp")), "atomic write leaves no temp file");
            Assert.IsTrue(CustomTracks.IsCustom("tmp_one")); Assert.IsTrue(CustomTracks.IsUser("tmp_one")); CollectionAssert.Contains(CustomTracks.UserIds, "tmp_one");
            Assert.IsTrue(TrackRegistry.Has("tmp_one")); var info = TrackRegistry.Info("tmp_one"); Assert.IsTrue(info.available); Assert.IsNull(info.cup); Assert.IsTrue(info.custom); Assert.AreEqual("Tmp One", info.name);
            Assert.GreaterOrEqual(TrackRegistry.List.IndexOf(info), builtIns, "custom tracks are listed after the built-ins");
            var meta = new Meta(null); var mt = meta.TrackInfo("tmp_one"); Assert.IsTrue(mt.selectable); Assert.IsFalse(mt.locked); Assert.IsTrue(mt.custom); Assert.AreEqual(3, meta.TrackLaps("tmp_one")); meta.Dispose();
            foreach (var cup in Cups.All) CollectionAssert.DoesNotContain(cup.tracks, "tmp_one");
            // edit under the same id: the old def is fully replaced
            var v2 = Edited("tmp_one", "Tmp One v2"); v2.laps = 5; v2.boostPads.Clear(); v2.boostPads.Add(new PadDef { s = 40f, lat = 0f });
            int listed = TrackRegistry.List.Count; Assert.IsTrue(CustomTracks.Save(v2, out err), err);
            Assert.AreEqual(listed, TrackRegistry.List.Count, "no duplicate entry"); Assert.AreEqual(5, TrackRegistry.Get("tmp_one").laps); Assert.AreEqual(1, TrackRegistry.Get("tmp_one").boostPads.Count); Assert.AreEqual("Tmp One v2", TrackRegistry.Info("tmp_one").name);
            // a fresh load from disk gives the same track
            CustomTracks.Reload(); Assert.IsTrue(TrackRegistry.Has("tmp_one")); Assert.AreEqual(5, TrackRegistry.Get("tmp_one").laps); Assert.IsTrue(CustomTracks.IsUser("tmp_one"));
            Assert.AreEqual(new Track(v2).length, new Track(TrackRegistry.Get("tmp_one")).length, 0.01f);
            Assert.IsTrue(CustomTracks.Delete("tmp_one")); Assert.IsFalse(File.Exists(Path.Combine(dir, "tmp_one.json"))); Assert.IsFalse(TrackRegistry.Has("tmp_one")); Assert.IsNull(TrackRegistry.Info("tmp_one")); Assert.IsFalse(CustomTracks.IsCustom("tmp_one"));
            Assert.IsFalse(CustomTracks.Delete("tmp_one"), "already gone");
        }

        [Test] public void BuiltInsCanNeverBeReplacedOrRemoved()
        {
            string err; var before = TrackRegistry.Get("coconut_cove"); var d = Edited("coconut_cove", "Hacked");
            Assert.IsFalse(CustomTracks.Save(d, out err)); StringAssert.Contains("built-in", err); Assert.AreSame(before, TrackRegistry.Get("coconut_cove")); Assert.AreEqual("Coconut Cove", TrackRegistry.Info("coconut_cove").name);
            Assert.IsFalse(TrackRegistry.RegisterCustom(d)); Assert.IsFalse(TrackRegistry.Unregister("coconut_cove")); Assert.IsFalse(CustomTracks.Delete("coconut_cove")); Assert.IsTrue(TrackRegistry.IsBuiltIn("pocket_putt")); Assert.IsFalse(TrackRegistry.IsBuiltIn("sample_loop"));
            Directory.CreateDirectory(dir); File.WriteAllText(Path.Combine(dir, "coconut_cove.json"), TrackJson.ToJson(d)); CustomTracks.Reload();
            Assert.AreSame(before, TrackRegistry.Get("coconut_cove"), "a user file with a built-in id is skipped"); Assert.IsFalse(CustomTracks.IsUser("coconut_cove"));
            Assert.AreEqual(18, TrackRegistry.Ids.Count - CustomTracks.BundledIds.Count);
        }

        [Test] public void SaveRefusesBrokenTracksAndBadIds()
        {
            string err; var bad = Edited("bad_one", "Bad"); bad.itemBoxes.Clear(); Assert.IsFalse(CustomTracks.Save(bad, out err)); StringAssert.Contains("item_boxes_few", err); Assert.IsFalse(TrackRegistry.Has("bad_one"));
            var evil = Edited("../evil", "Evil"); Assert.IsFalse(CustomTracks.Save(evil, out err)); Assert.IsFalse(File.Exists(Path.Combine(dir, "..", "evil.json")));
            Assert.IsFalse(CustomTracks.Save(null, out err));
            TrackReport rep; Assert.IsFalse(CustomTracks.SaveJson("{ nope", out rep, out err)); Assert.IsFalse(rep.ok);
            Assert.IsTrue(CustomTracks.SaveJson(TrackJson.ToJson(Edited("from_json", "From Json")), out rep, out err), err); Assert.IsTrue(TrackRegistry.Has("from_json"));
        }

        [Test] public void BrokenFilesAreSkippedWithAWarningNeverAnError()
        {
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "garbage.json"), "{ this is not json");
            File.WriteAllText(Path.Combine(dir, "errors.json"), TrackJson.ToJson(Edited("has_errors", "Errors")).Replace("\"laps\": 3", "\"laps\": 12"));
            File.WriteAllText(Path.Combine(dir, "good.json"), TrackJson.ToJson(Edited("good_one", "Good One")));
            File.WriteAllText(Path.Combine(dir, "huge.json"), new string(' ', 300 * 1024));
            File.WriteAllText(Path.Combine(dir, "readme.txt"), "ignored");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("skipped track file errors.json"));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("skipped track file garbage.json"));
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("skipped huge.json"));
            CustomTracks.Reload();
            Assert.IsTrue(TrackRegistry.Has("good_one")); Assert.IsFalse(TrackRegistry.Has("has_errors")); CollectionAssert.AreEqual(new[] { "good_one" }, CustomTracks.UserIds);
        }

        [Test] public void LoadAllIsIdempotentAndLoadsTheBundledSample()
        {
            Assert.IsTrue(TrackRegistry.Has("sample_loop")); Assert.IsTrue(CustomTracks.IsCustom("sample_loop")); Assert.IsFalse(CustomTracks.IsUser("sample_loop")); CollectionAssert.Contains(CustomTracks.BundledIds, "sample_loop");
            int n = TrackRegistry.List.Count; CustomTracks.LoadAll(); CustomTracks.LoadAll(); Assert.AreEqual(n, TrackRegistry.List.Count);
            Assert.IsFalse(CustomTracks.Delete("sample_loop"), "bundled tracks cannot be deleted");
            string err; var mine = Edited("sample_loop", "My Sample"); Assert.IsTrue(CustomTracks.Save(mine, out err), err); Assert.AreEqual("My Sample", TrackRegistry.Info("sample_loop").name);
            Assert.IsTrue(CustomTracks.Delete("sample_loop")); Assert.AreEqual("Sample Loop", TrackRegistry.Info("sample_loop").name, "deleting the player's copy brings the bundled track back");
        }

        // ================================================================== the bundled sample
        [Test] public void TheBundledSampleIsPerfectAndRaceable()
        {
            TrackDef d; var r = TrackValidator.ValidateJson(SampleText(), true, out d);
            Assert.IsTrue(r.ok, r.ToText()); Assert.AreEqual(0, r.issues.Count, "zero errors AND zero warnings:\n" + r.ToText()); Assert.IsTrue(r.simulated); Assert.AreEqual(8, r.aiFinished); Assert.AreEqual(0, r.aiRespawns);
            Assert.Greater(r.length, 900f); Assert.Less(r.length, 1200f); Assert.GreaterOrEqual(r.corners.Count, 6); Assert.GreaterOrEqual(r.minSelfGap, 20f); Assert.IsTrue(d.extra.ContainsKey("path"));
            StringAssert.Contains("OK", r.ToText()); Assert.IsNotNull(MiniJson.Parse(MiniJson.Serialize(r.ToObject(), true)));
            var race = new Race(new RaceOptions { track = d, laps = 1, difficulty = "normal", seed = 3, autopilot = true }); race.cdRemaining = 0.001f; race.Simulate(5f); Assert.Greater(race.player.dist, 10f); race.Dispose();
        }
    }
}
