using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;

namespace DriftwoodGP.Tests
{
    /// <summary>The `city` theme (street circuit): registration, the JSON `city` block (read / write / validate, issue codes), the default shoulder, the pure building
    /// layout (never inside the corridor of the WHOLE lap, never overlapping), the scene build, and the -trackFile launch option.</summary>
    public class CityThemeTests
    {
        static string F(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }

        /// <summary>A twisty street circuit (web coordinates): 300 m start straight, a hairpin pair 40 m apart (R12), a parallel return street 30 m from the start
        /// straight, 90 degree corners R15-22. `city` = the JSON city block (null = none), `more` = extra root fields.</summary>
        static string Json(string id, string city = null, string more = "", float shoulder = -1f)
        {
            string c(float x, float z, float r) { return "{\"x\": " + F(x) + ", \"z\": " + F(z) + ", \"r\": " + F(r) + ", \"y\": 2, \"w\": 14}"; }
            return "{ \"format\": 1, \"id\": \"" + id + "\", \"name\": \"Test Streets\", \"theme\": \"city\"" + (shoulder >= 0f ? ", \"shoulder\": " + F(shoulder) : "") +
                ", \"path\": { \"corners\": [" + c(150, -100, 15) + "," + c(150, -20, 12) + "," + c(110, -20, 12) + "," + c(110, -70, 12) + "," + c(20, -70, 15) + "," + c(20, 60, 20) + "," + c(-150, 60, 22) + "," + c(-150, -100, 22) + "] }" +
                ", \"itemBoxes\": [{\"s\": 100, \"count\": 4, \"spread\": 0.6}, {\"s\": 420, \"count\": 4, \"spread\": 0.6}, {\"s\": 700, \"count\": 4, \"spread\": 0.6}]" +
                (city != null ? ", \"city\": " + city : "") + more + " }";
        }
        const string AllKinds = "{ \"setback\": 2.5, \"zones\": [ {\"from\": 0, \"to\": 120, \"kind\": \"downtown\"}, {\"from\": 120, \"to\": 260, \"kind\": \"rowhouses\", \"left\": false}, {\"from\": 120, \"to\": 260, \"kind\": \"park\", \"right\": false}, " +
            "{\"from\": 260, \"to\": 420, \"kind\": \"warehouse\"}, {\"from\": 420, \"to\": 560, \"kind\": \"shops\"}, {\"from\": 560, \"to\": 640, \"kind\": \"grandstand\"}, {\"from\": 640, \"to\": 700, \"kind\": \"open\"} ], " +
            "\"crossStreets\": [60, 330, 480, 145], \"skyline\": false }";

        static TrackDef Load(string json)
        {
            var issues = new List<TrackIssue>(); var d = TrackJson.Read(json, issues);
            Assert.IsNotNull(d, string.Join("; ", issues.ConvertAll(i => i.code + " " + i.message).ToArray()));
            foreach (var i in issues) Assert.AreNotEqual("error", i.severity, i.code + " " + i.message);
            return d;
        }

        // ================================================================== registration, defaults, other themes unchanged
        [Test] public void TheThemeRegistersWithItsStylesAndKinds()
        {
            Assert.IsTrue(Themes.Has("city")); var t = Themes.Get("city"); Assert.AreEqual("city", t.id); Assert.IsNull(t.water, "no sea");
            Assert.IsNotNull(t.road.fence); Assert.IsTrue(t.road.jersey); Assert.AreEqual(1.1f, t.road.wallHeight, 1e-4f); Assert.IsNotNull(t.decorate); Assert.IsNotNull(t.placeY, "placements stand on the sidewalk");
            foreach (var s in new[] { "brick", "concrete", "overpass", "nofence", "kerbs" }) Assert.IsTrue(t.road.styles.ContainsKey(s), s);
            Assert.IsTrue(t.road.styles["overpass"].deck && t.road.styles["overpass"].noFence); Assert.IsTrue(t.road.styles["nofence"].noFence);
            foreach (var k in new[] { "streetlight", "streetTree", "hydrant", "bench", "billboard", "tyreStack", "waterBarrier", "cone", "parkedCar", "busStop", "trafficLight", "grandstand", "tower", "banner" })
                Assert.IsTrue(t.builders.ContainsKey(k), k);
            var rules = new HashSet<string>(); foreach (var r in t.props) rules.Add(r.kind);
            foreach (var k in CityTheme.PlacedByDecorate) Assert.IsFalse(rules.Contains(k), k + " is placement-only");
            Assert.IsNull(t.road.With(t.road.styles["nofence"]).fence, "a noFence style switches the fence off");
            Assert.IsNotNull(Menus.ThemePals.Get("city")); Assert.AreEqual("City", Menus.ThemePals.Get("city").name);
        }

        [Test] public void OtherThemesKeepNoFenceAndThePlainWall()
        {
            foreach (var id in Themes.Ids)
            {
                if (id == "city") continue; var t = Themes.Get(id);
                Assert.IsNull(t.road.fence, id); Assert.IsNull(t.placeY, id + ": placements keep terrain height - 0.1"); Assert.IsFalse(t.road.jersey, id); Assert.AreEqual(2, t.road.wall.Length, id + ": two wall colours (segment colour = wall[(1 + j / 6) % 2], as before)");
                foreach (var kv in t.road.styles) Assert.IsFalse(kv.Value.noFence, id + "." + kv.Key);
            }
        }

        // ================================================================== JSON: with and without the city block
        [Test] public void ACityTrackWithoutTheBlockLoadsWithTheStreetShoulderAndValidates()
        {
            var d = Load(Json("city_plain")); Assert.AreEqual(CityDef.DefaultShoulder, d.shoulder, 1e-6f, "no shoulder field: the barriers sit at the road edge");
            Assert.IsNull(TrackExtra.Get<CityDef>(d.extra, "city")); CollectionAssert.IsEmpty(TrackJson.Dropped(d));
            var e = Load(TrackJson.ToJson(d)); Assert.AreEqual(d.shoulder, e.shoulder, 1e-6f); Assert.AreEqual(d.points.Length, e.points.Length); Assert.IsNull(TrackExtra.Get<CityDef>(e.extra, "city"));
            var r = TrackValidator.Validate(d, true); Assert.AreEqual(0, r.ErrorCount, r.ToText()); Assert.IsTrue(r.simulated); Assert.AreEqual(8, r.aiFinished, r.ToText());
            Assert.IsTrue(r.stats.ContainsKey("aiWallContactPct") && r.stats.ContainsKey("aiWallHitsPerLap"));
            Assert.AreEqual(5f, Load(Json("city_wide").Replace("\"city\"", "\"beach\"")).shoulder, 1e-6f, "other themes keep the 5 m default");
            Assert.AreEqual(2f, Load(Json("city_sh2", null, "", 2f)).shoulder, 1e-6f, "an explicit shoulder wins");
        }

        [Test] public void TheCityBlockRoundTripsAndValidates()
        {
            var d = Load(Json("city_zones", AllKinds)); var c = TrackExtra.Get<CityDef>(d.extra, "city"); Assert.IsNotNull(c);
            Assert.AreEqual(2.5f, c.setback, 1e-6f); Assert.AreEqual(7, c.zones.Count); Assert.IsFalse(c.skyline); CollectionAssert.AreEqual(new[] { 60f, 330f, 480f, 145f }, c.crossStreets);
            Assert.AreEqual("rowhouses", c.zones[1].kind); Assert.IsFalse(c.zones[1].left); Assert.IsTrue(c.zones[1].right);
            string json = TrackJson.ToJson(d); StringAssert.Contains("\"city\"", json); StringAssert.DoesNotContain("\"dropped\"", json);
            var e = Load(json); var c2 = TrackExtra.Get<CityDef>(e.extra, "city"); Assert.IsNotNull(c2);
            Assert.AreEqual(c.setback, c2.setback); Assert.AreEqual(c.skyline, c2.skyline); CollectionAssert.AreEqual(c.crossStreets, c2.crossStreets); Assert.AreEqual(c.zones.Count, c2.zones.Count);
            for (int i = 0; i < c.zones.Count; i++) { Assert.AreEqual(c.zones[i].from, c2.zones[i].from); Assert.AreEqual(c.zones[i].to, c2.zones[i].to); Assert.AreEqual(c.zones[i].kind, c2.zones[i].kind); Assert.AreEqual(c.zones[i].left, c2.zones[i].left); Assert.AreEqual(c.zones[i].right, c2.zones[i].right); }
            var r = TrackValidator.Validate(d, false); Assert.AreEqual(0, r.ErrorCount, r.ToText());
            Assert.IsTrue(r.Has("city_cross_corner"), "s=145 lies in the hairpin: warned and skipped\n" + r.ToText()); Assert.IsFalse(r.HasError("city_cross_corner"));
            var none = Load(Json("city_nocross", "{ \"crossStreets\": [] }")); Assert.IsNotNull(TrackExtra.Get<CityDef>(none.extra, "city").crossStreets);
            Assert.AreEqual(0, CityTheme.Plan(new Track(none), TrackExtra.Get<CityDef>(none.extra, "city"), 1, null).streets.Count, "[] = no cross streets");
            Assert.IsNull(TrackExtra.Get<CityDef>(Load(Json("city_auto", "{ \"setback\": 4 }")).extra, "city").crossStreets, "omitted = automatic");
        }

        [Test] public void CityBlockProblemsAreReportedWithTheirCodes()
        {
            string bad = "{ \"setback\": 30, \"zones\": [ {\"from\": 0, \"to\": 100, \"kind\": \"casino\"}, {\"from\": 200, \"to\": 150, \"kind\": \"shops\"}, {\"from\": 100, \"to\": 99999, \"kind\": \"park\"} ], \"crossStreets\": [-5, 99999] }";
            var r = TrackValidator.Validate(Load(Json("city_bad", bad)), false);
            foreach (var code in new[] { "city_setback_range", "city_zone_kind", "city_zone_range", "city_cross_range" }) Assert.IsTrue(r.HasError(code), code + "\n" + r.ToText());
            var w = TrackValidator.Validate(Load(Json("city_on_beach", "{ \"setback\": 3 }").Replace("\"theme\": \"city\"", "\"theme\": \"beach\"")), false);
            Assert.IsTrue(w.Has("city_theme") && !w.HasError("city_theme"), w.ToText());
            var sh = TrackValidator.Validate(Load(Json("city_verge", null, "", 5f)), false); Assert.IsTrue(sh.Has("city_shoulder") && !sh.HasError("city_shoulder"), sh.ToText());
            var issues = new List<TrackIssue>(); TrackJson.Read(Json("city_nokind", "{ \"zones\": [ {\"from\": 0, \"to\": 50} ], \"bogus\": 1 }"), issues);
            Assert.IsTrue(issues.Exists(i => i.code == "missing_field" && i.message.StartsWith("city.zones[0]")), "path-style message");
            Assert.IsTrue(issues.Exists(i => i.code == "json_unknown_key" && i.message.StartsWith("city.bogus")));
            issues.Clear(); TrackJson.Read(Json("city_type", "{ \"setback\": \"wide\", \"crossStreets\": 5 }"), issues);
            Assert.IsTrue(issues.Exists(i => i.code == "json_type" && i.message.StartsWith("city.setback"))); Assert.IsTrue(issues.Exists(i => i.code == "json_type" && i.message.StartsWith("city.crossStreets")));
        }

        // ================================================================== the layout never touches the road
        static IEnumerable<object[]> Layouts()
        {
            yield return new object[] { null, 1 }; yield return new object[] { null, 7 }; yield return new object[] { AllKinds, 3 };
            yield return new object[] { "{ \"setback\": 2, \"zones\": [ {\"from\": 0, \"to\": 2000, \"kind\": \"downtown\"} ] }", 11 };
            yield return new object[] { "{ \"setback\": 12, \"zones\": [ {\"from\": 0, \"to\": 2000, \"kind\": \"rowhouses\"} ] }", 5 };
        }

        [TestCaseSource(nameof(Layouts))]
        public void BuildingsNeverIntrudeIntoTheCorridorOrEachOther(string city, int seed)
        {
            var d = Load(Json("city_layout", city)); var t = new Track(d); var cd = TrackExtra.Get<CityDef>(d.extra, "city") ?? new CityDef();
            var placements = new List<PlacementDef> { new PlacementDef { kind = "grandstand", s = 40f, lat = -3f }, new PlacementDef { kind = "tower", s = 600f, lat = 6f }, new PlacementDef { kind = "banner", s = 250f } };
            var plan = CityTheme.Plan(t, cd, seed, placements);
            var plan2 = CityTheme.Plan(t, cd, seed, placements); Assert.AreEqual(plan.lots.Count, plan2.lots.Count, "deterministic"); for (int i = 0; i < plan.lots.Count; i++) Assert.AreEqual(plan.lots[i].box.c, plan2.lots[i].box.c);
            int front = 0;
            foreach (var lot in plan.lots)
            {
                float cl = CityTheme.Clearance(t, lot.box), need = lot.row == 4 ? 25f : Mathf.Min(1.5f, plan.setback) - 0.05f;
                Assert.GreaterOrEqual(cl, need, lot.kind + " row " + lot.row + " at s=" + lot.s + " side " + lot.side + " clears the barriers of the whole lap by only " + cl + " m");
                Assert.Greater(lot.w, 0f); Assert.Greater(lot.d, 0f); if (lot.row == 0) front++;
            }
            foreach (var st in plan.streets) Assert.GreaterOrEqual(CityTheme.Clearance(t, st.box), -0.2f, "side street at s=" + st.s);
            var boxes = new List<CityBox>(); foreach (var l in plan.lots) boxes.Add(l.box); foreach (var st in plan.streets) boxes.Add(st.box);
            for (int i = 0; i < boxes.Count; i++) for (int j = i + 1; j < boxes.Count; j++) Assert.IsFalse(boxes[i].Overlaps(boxes[j], -0.05f), "footprints " + i + " and " + j + " overlap");
            Assert.Greater(front, 20, "the street fronts are filled");
            if (city == null) Assert.Greater(plan.streets.Count, 0, "automatic side streets on the straights");
        }

        [Test] public void ClearanceMeasuresAgainstTheWholeLap()
        {
            var t = new Track(Load(Json("city_clear"))); var fr = t.FrameAt(50f);
            var on = new CityBox { c = new Vector2(fr.pos.x, fr.pos.z), yaw = 0f, hw = 2f, hd = 2f }; Assert.Less(CityTheme.Clearance(t, on), 0f, "a box on the road intrudes");
            var q = fr.pos - fr.r * (fr.corridor + CityTheme.WallThick + 5f + 2f); var off = new CityBox { c = new Vector2(q.x, q.z), yaw = Mathf.Atan2(-fr.r.x, -fr.r.z), hw = 2f, hd = 2f };      // left: open ground (the right side has the parallel street 30 m away)
            Assert.AreEqual(5f, CityTheme.Clearance(t, off), 0.3f);
        }

        [Test] public void JsonPlacementsStandOnTheSidewalk()
        {
            var t = new Track(Load(Json("city_place"))); var theme = Themes.Get("city"); var field = TerrainField.Create(t, theme); var fr = t.FrameAt(50f);
            var q = fr.pos - fr.r * (fr.corridor + 1.5f); float y = theme.placeY(t, field, q.x, q.z), walk = t.HeightAt(fr, -fr.hw) + CityTheme.SidewalkUp;
            Assert.AreEqual(walk, y, 0.05f, "on the sidewalk (" + walk + "), not on the terrain under it (" + field.Height(q.x, q.z) + ")");
            var far = fr.pos - fr.r * (fr.corridor + 40f); Assert.AreEqual(field.Height(far.x, far.z), theme.placeY(t, field, far.x, far.z), 0.05f, "beyond the sidewalk: the ground");
        }

        // ================================================================== the scene builds
        [Test] public void ACityTrackBuildsItsScene()
        {
            var d = Load(Json("city_scene", AllKinds, ", \"sections\": [{\"from\": 0, \"to\": 8, \"style\": \"brick\"}, {\"from\": 300, \"to\": 340, \"style\": \"nofence\"}], \"scenery\": {\"placements\": [{\"kind\": \"banner\", \"s\": 250}, {\"kind\": \"grandstand\", \"s\": 40, \"lat\": -3}]}"));
            var track = new Track(d); var root = new GameObject("cityTest");
            try
            {
                var env = SceneEnvironment.Build(track, Themes.Get("city"), root.transform, new EnvOptions { shadows = false });
                int tris = 0; foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null) tris += (int)(mf.sharedMesh.GetIndexCount(0) / 3);
                Assert.Greater(tris, 50000, "buildings, streets and furniture were built"); Assert.IsNotNull(root.transform.Find("environment/city_lit")); Assert.IsNotNull(root.transform.Find("environment/city_marks"));
                env.Update(0.016f, null, Vector3.zero, false);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        // ================================================================== -trackFile
        [Test] public void TheTrackFileLaunchOptionRegistersAJsonTrackForTheSession()
        {
            Assert.AreEqual("C:/x/my.json", LaunchOptions.Parse(new[] { "game", "-autostart", "-trackFile", "C:/x/my.json" }).trackFile);
            Assert.IsNull(LaunchOptions.Parse(new[] { "game" }).trackFile);
            string path = Path.Combine(Application.temporaryCachePath, "city-session-" + Guid.NewGuid().ToString("N") + ".json");
            File.WriteAllText(path, Json("city_session_tmp"));
            try
            {
                Assert.AreEqual("city_session_tmp", CustomTracks.LoadSession(path)); Assert.IsTrue(TrackRegistry.Has("city_session_tmp")); Assert.AreEqual("city", TrackRegistry.Info("city_session_tmp").theme);
                Assert.IsNull(CustomTracks.LoadSession(path + ".missing"));
                File.WriteAllText(path, "{ broken"); Assert.IsNull(CustomTracks.LoadSession(path), "an unusable file is skipped");
            }
            finally { CustomTracks.ClearSession(); File.Delete(path); }
            Assert.IsFalse(TrackRegistry.Has("city_session_tmp"));
        }

    }
}
