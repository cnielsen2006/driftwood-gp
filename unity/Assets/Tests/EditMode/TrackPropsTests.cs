using System;
using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;

namespace DriftwoodGP.Tests
{
    /// <summary>Data-defined props (the JSON `props` block): parse + round trip, every shape's mesh, text that reads the right way round, placement (facing the road, rows, absolute),
    /// every limit / rule code, the over-the-road arch, the city layout keeping clear, and scene builds in three themes.</summary>
    public class TrackPropsTests
    {
        static string F(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        const string Rect = "{\"x\": 150, \"z\": -90, \"r\": 40, \"y\": 2, \"w\": 16}, {\"x\": 150, \"z\": 90, \"r\": 40, \"y\": 2, \"w\": 16}, {\"x\": -150, \"z\": 90, \"r\": 40, \"y\": 2, \"w\": 16}, {\"x\": -150, \"z\": -90, \"r\": 40, \"y\": 2, \"w\": 16}";
        // the city test circuit: a start straight along z = -100 and a return street 30 m south of it between x = 20 and 110
        const string Streets = "{\"x\": 150, \"z\": -100, \"r\": 15, \"y\": 2, \"w\": 14}, {\"x\": 150, \"z\": -20, \"r\": 12, \"y\": 2, \"w\": 14}, {\"x\": 110, \"z\": -20, \"r\": 12, \"y\": 2, \"w\": 14}, {\"x\": 110, \"z\": -70, \"r\": 12, \"y\": 2, \"w\": 14}, " +
            "{\"x\": 20, \"z\": -70, \"r\": 15, \"y\": 2, \"w\": 14}, {\"x\": 20, \"z\": 60, \"r\": 20, \"y\": 2, \"w\": 14}, {\"x\": -150, \"z\": 60, \"r\": 22, \"y\": 2, \"w\": 14}, {\"x\": -150, \"z\": -100, \"r\": 22, \"y\": 2, \"w\": 16}";

        static string Json(string theme, string props, string corners = Rect, string more = "")
        {
            return "{ \"format\": 1, \"id\": \"props_t\", \"name\": \"Props Test\", \"theme\": \"" + theme + "\", \"path\": { \"corners\": [" + corners + "] }, \"itemBoxes\": [{\"s\": 100, \"count\": 4, \"spread\": 0.6}, {\"s\": 400, \"count\": 4, \"spread\": 0.6}, {\"s\": 700, \"count\": 4, \"spread\": 0.6}]" + more +
                (props != null ? ", \"props\": " + props : "") + " }";
        }
        static string Part(string shape, string extra = "") { return "{\"shape\": \"" + shape + "\"" + (extra.Length > 0 ? ", " + extra : "") + "}"; }
        static string Def(string name, params string[] parts) { return "\"" + name + "\": {\"parts\": [" + string.Join(", ", parts) + "]}"; }
        static string Props(string defs, string place) { return "{\"defs\": {" + defs + "}, \"place\": [" + place + "]}"; }
        const string Box = "{\"shape\": \"box\", \"size\": [6, 4, 6], \"color\": \"#f4f1e8\"}";

        static TrackDef Load(string json, bool allowErrors = false)
        {
            var issues = new List<TrackIssue>(); var d = TrackJson.Read(json, issues);
            Assert.IsNotNull(d, string.Join("; ", issues.ConvertAll(i => i.code + " " + i.message).ToArray()));
            if (!allowErrors) foreach (var i in issues) Assert.AreNotEqual("error", i.severity, i.code + " " + i.message);
            return d;
        }
        static TrackReport Check(string json) { return TrackValidator.Validate(Load(json, true), false); }
        static TrackReport CheckProps(string defs, string place, string theme = "beach", string corners = Rect) { return Check(Json(theme, Props(defs, place), corners)); }

        /// <summary>The lap distance of the middle of a long straight (for placements that must face a straight road).</summary>
        static float StraightS(Track t)
        {
            for (float s = 0; s < t.length; s += 5f) { bool ok = true; for (float k = -30; k <= 30 && ok; k += 5) ok = Mathf.Abs(t.curv[(int)(t.WrapS(s + k) / t.ds) % t.N]) < 1e-4f; if (ok) return s; }
            Assert.Fail("no straight"); return 0f;
        }

        // ================================================================== parse + round trip
        const string Everything = "{\"defs\": {" +
            "\"timing\": {\"parts\": [" +
              "{\"shape\": \"box\", \"size\": [12, 8, 12], \"at\": [0, 0, 0], \"color\": \"#f4f1e8\", \"windows\": {\"cols\": 4, \"rows\": 2, \"color\": \"#2b3a55\", \"lit\": 0.5, \"litColor\": \"#ffd98a\", \"faces\": \"front\"}}," +
              "{\"shape\": \"roof\", \"size\": [16, 2.5, 16], \"at\": [0, 8, 0], \"color\": \"#2e6b4f\", \"style\": \"hip\", \"rot\": 45}," +
              "{\"shape\": \"cylinder\", \"r\": 0.3, \"top\": 0.1, \"h\": 6, \"sides\": 8, \"at\": [0, 10.5, 0], \"color\": \"#dddddd\", \"tilt\": 5, \"emissive\": true}," +
              "{\"shape\": \"sign\", \"size\": [6, 1.5], \"at\": [0, 3, 6.1], \"color\": \"#1f2430\", \"text\": \"TIMING\", \"ink\": \"#ffd24a\", \"both\": true}," +
              "{\"shape\": \"sphere\", \"r\": 1, \"at\": [0, 17, 0], \"color\": \"#ff0000\"}, {\"shape\": \"wedge\", \"size\": [2, 1, 3], \"at\": [0, 0, 7], \"color\": \"#888888\"}," +
              "{\"shape\": \"box\", \"size\": [2, 2, 2], \"at\": [5, 0, 0], \"color\": \"#ffffff\", \"stripes\": {\"color\": \"#ff0000\", \"count\": 4, \"axis\": \"x\"}}]}," +
            "\"flag\": {\"parts\": [{\"shape\": \"cylinder\", \"r\": 0.12, \"h\": 8, \"color\": \"#dddddd\"}]}," +
            "\"gate\": {\"parts\": [{\"shape\": \"arch\", \"size\": [34, 10, 1.6], \"color\": \"#e8392c\", \"leg\": 1.4, \"beam\": 2.6, \"text\": \"GO\"}]}}," +
            "\"place\": [{\"def\": \"timing\", \"s\": 40, \"lat\": 14, \"rot\": 10, \"scale\": 1.5}, {\"def\": \"timing\", \"at\": [0, 10], \"rot\": 90}, {\"def\": \"flag\", \"from\": 100, \"to\": 300, \"step\": 25, \"lat\": 6, \"side\": \"left\"}, {\"def\": \"gate\", \"s\": 10, \"over\": true}]}";

        [Test] public void ThePropsBlockParsesAndRoundTripsExactly()
        {
            var d = Load(Json("beach", Everything)); var P = TrackProps.Of(d); Assert.IsNotNull(P);
            Assert.AreEqual(3, P.defs.Count); Assert.AreEqual("timing", P.defs[0].name); Assert.AreEqual(7, P.defs[0].parts.Count); Assert.AreEqual(4, P.place.Count);
            var box = P.defs[0].parts[0]; Assert.AreEqual("box", box.shape); CollectionAssert.AreEqual(new[] { 12f, 8f, 12f }, box.size); Assert.AreEqual(4, box.windows.cols); Assert.AreEqual(0.5f, box.windows.lit); Assert.AreEqual("front", box.windows.faces);
            var roof = P.defs[0].parts[1]; Assert.AreEqual("hip", roof.style); Assert.AreEqual(45f, roof.rot);
            var cyl = P.defs[0].parts[2]; Assert.AreEqual(0.1f, cyl.top.Value); Assert.AreEqual(8, cyl.sides); Assert.IsTrue(cyl.emissive); Assert.AreEqual(5f, cyl.tilt);
            var sign = P.defs[0].parts[3]; Assert.AreEqual("TIMING", sign.text); Assert.AreEqual("#ffd24a", sign.ink); Assert.IsTrue(sign.both);
            Assert.AreEqual(4, P.defs[0].parts[6].stripes.count); Assert.AreEqual("x", P.defs[0].parts[6].stripes.axis); Assert.AreEqual(1.4f, P.defs[2].parts[0].leg.Value);
            Assert.IsTrue(P.place[0].hasS); Assert.AreEqual(14f, P.place[0].lat.Value); Assert.AreEqual(1.5f, P.place[0].scale); Assert.IsTrue(P.place[1].hasAt); Assert.AreEqual(0f, P.place[1].atX); Assert.AreEqual(10f, P.place[1].atZ);
            Assert.IsTrue(P.place[2].hasRow); Assert.AreEqual("left", P.place[2].side); Assert.AreEqual(25f, P.place[2].step); Assert.IsTrue(P.place[3].over);
            string text = TrackJson.ToJson(d); StringAssert.Contains("\"props\"", text); StringAssert.DoesNotContain("\"dropped\"", text);
            var e = Load(text); Assert.AreEqual(text, TrackJson.ToJson(e), "write -> read -> write gives the same text");
            var Q = TrackProps.Of(e); Assert.AreEqual(P.defs.Count, Q.defs.Count); Assert.AreEqual(P.place.Count, Q.place.Count);
            for (int i = 0; i < P.defs.Count; i++) { Assert.AreEqual(P.defs[i].name, Q.defs[i].name); Assert.AreEqual(P.defs[i].parts.Count, Q.defs[i].parts.Count); }
            CollectionAssert.AreEqual(P.defs[0].parts[0].size, Q.defs[0].parts[0].size); Assert.AreEqual(P.place[0].lat, Q.place[0].lat);
            var rep = TrackValidator.Validate(d, false); Assert.AreEqual(0, rep.ErrorCount, rep.ToText());
            Assert.IsNull(TrackProps.Of(Load(Json("beach", null))), "the block is optional"); StringAssert.DoesNotContain("\"props\"", TrackJson.ToJson(Load(Json("beach", null))));
        }

        [Test] public void MalformedPropsAreReportedWithPaths()
        {
            var issues = new List<TrackIssue>();
            TrackJson.Read(Json("beach", "{\"defs\": {\"a\": {\"parts\": [{\"shape\": \"box\", \"size\": [1, 2, 3, 4]}, {\"size\": [1, 1, 1]}, {\"shape\": \"box\", \"size\": [1,1,1], \"color\": 5, \"bogus\": 1}], \"x\": 1}}, \"place\": [{\"s\": 4}, {\"def\": \"aa\", \"at\": [1]}], \"oops\": 1}"), issues);
            Assert.IsTrue(issues.Exists(i => i.code == "json_type" && i.message.StartsWith("props.defs.a.parts[0].size")), "size");
            Assert.IsTrue(issues.Exists(i => i.code == "missing_field" && i.message.StartsWith("props.defs.a.parts[1]")), "shape");
            Assert.IsTrue(issues.Exists(i => i.code == "json_type" && i.message.StartsWith("props.defs.a.parts[2].color")), "colour type");
            Assert.IsTrue(issues.Exists(i => i.code == "json_unknown_key" && i.message.StartsWith("props.defs.a.parts[2].bogus")));
            Assert.IsTrue(issues.Exists(i => i.code == "json_unknown_key" && i.message.StartsWith("props.defs.a.x")));
            Assert.IsTrue(issues.Exists(i => i.code == "missing_field" && i.message.StartsWith("props.place[0]")), "def");
            Assert.IsTrue(issues.Exists(i => i.code == "json_type" && i.message.StartsWith("props.place[1].at")), "at");
            Assert.IsTrue(issues.Exists(i => i.code == "json_unknown_key" && i.message.StartsWith("props.oops")));
        }

        // ================================================================== the geometry
        static Mesh MeshOf(string partJson, out BuiltProp built)
        {
            var d = Load(Json("beach", Props(Def("x", partJson), "")), true); built = PropGeo.Build(TrackProps.Of(d).Def("x"));
            Assert.Greater(built.lit.Triangles + built.glow.Triangles, 0, partJson); return (built.lit.Triangles > 0 ? built.lit : built.glow).Build("t");
        }

        static void AssertBounds(string part, Vector3 min, Vector3 max, float tol = 0.06f)
        {
            BuiltProp b; var m = MeshOf(part, out b);
            try
            {
                var bb = m.bounds; Assert.AreEqual(min.x, bb.min.x, tol, part + " min.x"); Assert.AreEqual(min.y, bb.min.y, tol, part + " min.y"); Assert.AreEqual(min.z, bb.min.z, tol, part + " min.z");
                Assert.AreEqual(max.x, bb.max.x, tol, part + " max.x"); Assert.AreEqual(max.y, bb.max.y, tol, part + " max.y"); Assert.AreEqual(max.z, bb.max.z, tol, part + " max.z");
                var nrm = m.normals; Assert.AreEqual(m.vertexCount, nrm.Length); foreach (var n in nrm) Assert.IsFalse(float.IsNaN(n.x) || n.sqrMagnitude < 0.5f, "normals");
            }
            finally { UnityEngine.Object.DestroyImmediate(m); }
        }

        [Test] public void EveryShapeBuildsASaneMesh()
        {
            AssertBounds(Part("box", "\"size\": [4, 3, 2]"), new Vector3(-2, 0, -1), new Vector3(2, 3, 1));
            AssertBounds(Part("cylinder", "\"r\": 1, \"h\": 4"), new Vector3(-1, 0, -1), new Vector3(1, 4, 1));
            AssertBounds(Part("cylinder", "\"r\": 2, \"top\": 0, \"h\": 5"), new Vector3(-2, 0, -2), new Vector3(2, 5, 2));
            AssertBounds(Part("sphere", "\"r\": 1.5"), new Vector3(-1.5f, 0, -1.5f), new Vector3(1.5f, 3, 1.5f));
            AssertBounds(Part("sphere", "\"size\": [4, 2, 6]"), new Vector3(-2, 0, -3), new Vector3(2, 2, 3));
            foreach (var style in new[] { "gable", "hip", "shed", "flat" }) AssertBounds(Part("roof", "\"size\": [6, 2, 4], \"style\": \"" + style + "\""), new Vector3(-3, 0, -2), new Vector3(3, 2, 2));
            AssertBounds(Part("roof", "\"size\": [4, 2, 6], \"style\": \"hip\""), new Vector3(-2, 0, -3), new Vector3(2, 2, 3));
            AssertBounds(Part("wedge", "\"size\": [3, 1.5, 4]"), new Vector3(-1.5f, 0, -2), new Vector3(1.5f, 1.5f, 2));
            AssertBounds(Part("arch", "\"size\": [10, 6, 1]"), new Vector3(-5, 0, -0.5f), new Vector3(5, 6, 0.5f));
            AssertBounds(Part("sign", "\"size\": [3, 2]"), new Vector3(-1.5f, 0, -0.1f), new Vector3(1.5f, 2, 0.1f));
            AssertBounds(Part("box", "\"size\": [2, 2, 2], \"at\": [0, 3, 0], \"tilt\": 90"), new Vector3(-1, 2, 0), new Vector3(1, 4, 2), 0.1f);      // tilts about the base centre: the top swings toward +z
            AssertBounds(Part("box", "\"size\": [4, 2, 1], \"rot\": 90"), new Vector3(-0.5f, 0, -2), new Vector3(0.5f, 2, 2));
            AssertBounds(Part("box", "\"size\": [2, 2, 2], \"color\": \"#ff0000\", \"stripes\": {\"color\": \"#00ff00\", \"count\": 5}, \"windows\": {\"cols\": 2, \"rows\": 2}"), new Vector3(-1, 0, -1.05f), new Vector3(1, 2, 1.05f), 0.1f);
            AssertBounds(Part("cylinder", "\"r\": 1, \"h\": 4, \"stripes\": {\"color\": \"#00ff00\", \"count\": 4}"), new Vector3(-1, 0, -1), new Vector3(1, 4, 1));
            AssertBounds(Part("box", "\"size\": [2, 2, 2], \"emissive\": true"), new Vector3(-1, 0, -1), new Vector3(1, 2, 1));
        }

        [Test] public void AShedRoofIsHighAtTheBackAndAWedgeAtTheFront()
        {
            BuiltProp b; var shed = MeshOf(Part("roof", "\"size\": [4, 2, 4], \"style\": \"shed\""), out b); var wedge = MeshOf(Part("wedge", "\"size\": [4, 2, 4]"), out b);
            try
            {
                float topShed = 0, topWedge = 0; foreach (var v in shed.vertices) if (v.y > 1.9f) topShed = v.z; foreach (var v in wedge.vertices) if (v.y > 1.9f) topWedge = v.z;
                Assert.AreEqual(-2f, topShed, 0.01f, "a shed roof is high at the back (-z)"); Assert.AreEqual(2f, topWedge, 0.01f, "a wedge is high at the front (+z)");
            }
            finally { UnityEngine.Object.DestroyImmediate(shed); UnityEngine.Object.DestroyImmediate(wedge); }
        }

        [Test] public void APlusXPartAppearsOnTheViewersRightWhichIsMinusXInUnitySpace()
        {
            AssertBounds(Part("box", "\"size\": [2, 2, 2], \"at\": [5, 0, 0]"), new Vector3(-6, 0, -1), new Vector3(-4, 2, 1));
            AssertBounds(Part("box", "\"size\": [2, 2, 2], \"at\": [0, 0, 5]"), new Vector3(-1, 0, 4), new Vector3(1, 2, 6));
        }

        static void TextVerts(Mesh m, float zMin, out Vector3 topMean, out Vector3 allMean)
        {
            var all = new List<Vector3>(); foreach (var v in m.vertices) if (v.z > zMin) all.Add(v);
            Assert.Greater(all.Count, 6, "the text produced quads"); float top = float.MinValue; foreach (var v in all) top = Mathf.Max(top, v.y);
            topMean = Vector3.zero; allMean = Vector3.zero; int n = 0; foreach (var v in all) { allMean += v; if (v.y > top - 0.001f) { topMean += v; n++; } }
            allMean /= all.Count; topMean /= n;
        }

        [Test] public void SignTextIsNotMirrored()
        {
            // "L": the stem is the LEFT column, the foot runs to the right. A viewer in front (+z, looking along -z) has Unity's -x on their right, so the stem has the larger x.
            BuiltProp b; var m = MeshOf(Part("sign", "\"size\": [4, 2], \"color\": \"#ffffff\", \"text\": \"L\""), out b);
            try { Vector3 top, all; TextVerts(m, 0.12f, out top, out all); Assert.Greater(top.x, all.x + 0.05f, "the stem of an L is on the viewer's left (+x in Unity space)"); }
            finally { UnityEngine.Object.DestroyImmediate(m); }
            // "7": a full top bar, then a stroke down to the lower LEFT: the lowest cells are left of the top bar's centre
            var j = MeshOf(Part("sign", "\"size\": [4, 2], \"text\": \"7\""), out b);
            try
            {
                var vs = new List<Vector3>(); foreach (var v in j.vertices) if (v.z > 0.12f) vs.Add(v); float lo = float.MaxValue, hi = float.MinValue; foreach (var v in vs) { lo = Mathf.Min(lo, v.y); hi = Mathf.Max(hi, v.y); }
                float l0 = 1e9f, l1 = -1e9f, h0 = 1e9f, h1 = -1e9f; foreach (var v in vs) { if (v.y < lo + 0.001f) { l0 = Mathf.Min(l0, v.x); l1 = Mathf.Max(l1, v.x); } if (v.y > hi - 0.001f) { h0 = Mathf.Min(h0, v.x); h1 = Mathf.Max(h1, v.x); } }
                Assert.Greater((l0 + l1) / 2f, (h0 + h1) / 2f + 0.1f, "the foot of a 7 is on the viewer's LEFT = larger Unity x than the top bar's centre");
            }
            finally { UnityEngine.Object.DestroyImmediate(j); }
            var back = MeshOf(Part("sign", "\"size\": [4, 2], \"text\": \"L\", \"both\": true"), out b);
            try
            {
                var verts = new List<Vector3>(); foreach (var v in back.vertices) if (v.z < -0.12f) verts.Add(v); Assert.Greater(verts.Count, 6, "both: the back face has the text too");
                float top = float.MinValue; foreach (var v in verts) top = Mathf.Max(top, v.y); Vector3 tm = Vector3.zero, am = Vector3.zero; int n = 0; foreach (var v in verts) { am += v; if (v.y > top - 0.001f) { tm += v; n++; } }
                Assert.Less(tm.x / n, am.x / verts.Count - 0.05f, "read from behind (viewer at -z, right = +x) the stem is on the left = smaller x");
            }
            finally { UnityEngine.Object.DestroyImmediate(back); }
        }

        // ================================================================== placement
        [Test] public void SidePlacementsFaceTheRoadOnBothSidesAndTheTextReadsRight()
        {
            var d = Load(Json("beach", Props(Def("board", Part("sign", "\"size\": [6, 3], \"at\": [0, 1, 0], \"text\": \"L\", \"color\": \"#ffffff\""), Part("box", "\"size\": [8, 1, 3]")), "")));
            var t = new Track(d); float s = StraightS(t);
            var P = TrackProps.Of(d); foreach (var lat in new[] { 7f, -7f }) P.place.Add(new PropPlace { def = "board", hasS = true, s = s, lat = lat });
            P.place.Add(new PropPlace { def = "board", hasS = true, s = s + 12f, lat = 7f, rot = 90f });
            var inst = TrackProps.Instances(t, P); Assert.AreEqual(3, inst.Count);
            BuiltProp built = PropGeo.Build(P.Def("board")); var mesh = built.lit.Build("b");
            try
            {
                for (int k = 0; k < inst.Count; k++)
                {
                    var o = inst[k]; var F = new Vector3(Mathf.Sin(o.yaw), 0f, Mathf.Cos(o.yaw)); var fr = t.FrameAt(o.s);
                    var toRoad = (fr.pos - new Vector3(o.x, fr.pos.y, o.z)); toRoad.y = 0f;
                    if (k < 2) Assert.Greater(Vector3.Dot(F, toRoad.normalized), 0.99f, "inst " + k + " faces the road");
                    else Assert.AreEqual(0f, Vector3.Dot(F, toRoad.normalized), 0.05f, "rot 90 turns it a quarter away from the road");
                    if (k < 2)
                    {
                        // the front (the +z face of the 3 m deep box, z = 1.5) is `lat` m beyond the corridor edge
                        float gap = Mathf.Abs(Vector3.Dot(new Vector3(o.x, 0, o.z) - fr.pos, fr.r)) - fr.corridor - 1.5f; Assert.AreEqual(7f, gap, 0.05f, "lat = metres between the corridor edge and the front");
                    }
                    var right = Vector3.Cross(Vector3.up, -F); var M = Matrix4x4.TRS(new Vector3(o.x, 0, o.z), Quaternion.Euler(0f, o.yaw * Mathf.Rad2Deg, 0f), Vector3.one);
                    var vs = new List<Vector3>(); foreach (var v in mesh.vertices) if (v.z > 0.12f && v.y > 1.2f) vs.Add(M.MultiplyPoint3x4(v));          // the sign's text quads (the panel is 0.2 m thick)
                    Assert.Greater(vs.Count, 6);
                    float top = float.MinValue; foreach (var v in vs) top = Mathf.Max(top, v.y); Vector3 tm = Vector3.zero, am = Vector3.zero; int n = 0; foreach (var v in vs) { am += v; if (v.y > top - 0.001f) { tm += v; n++; } }
                    Assert.Less(Vector3.Dot(tm / n - am / vs.Count, right), -0.05f, "inst " + k + ": the stem of the L is on the viewer's left in final world space");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }
        }

        [Test] public void RowsExpandAndAbsolutePlacementsUseWebCoordinates()
        {
            var d = Load(Json("beach", Props(Def("pole", Part("cylinder", "\"r\": 0.2, \"h\": 6")), "{\"def\": \"pole\", \"from\": 100, \"to\": 200, \"step\": 25, \"lat\": 4, \"side\": \"both\"}, {\"def\": \"pole\", \"from\": 100, \"to\": 200, \"step\": 25, \"side\": \"right\"}, {\"def\": \"pole\", \"from\": 0, \"to\": 10, \"step\": 100, \"side\": \"left\"}, {\"def\": \"pole\", \"at\": [120, -60], \"rot\": 90}")));
            var t = new Track(d); var inst = TrackProps.Instances(t, TrackProps.Of(d));
            Assert.AreEqual(5 * 2 + 5 + 1 + 1, inst.Count, "5 steps x 2 sides + 5 on the right + 1 + the absolute one");
            var both = inst.GetRange(0, 10); for (int k = 0; k < 5; k++) { Assert.AreEqual(100f + 25f * k, both[2 * k].s, 0.01f); Assert.AreEqual(-1, both[2 * k].side); Assert.AreEqual(1, both[2 * k + 1].side); }
            foreach (var o in inst.GetRange(10, 5)) Assert.AreEqual(1, o.side);
            var abs = inst[inst.Count - 1]; Assert.AreEqual(-120f, abs.x, 1e-3f, "web x is mirrored into Unity space"); Assert.AreEqual(-60f, abs.z, 1e-3f); Assert.AreEqual(Coord.Angle(90f) * Mathf.Deg2Rad, abs.yaw, 1e-4f, "absolute rot: 0 faces +z, positive turns +z toward +x (web)");
            Assert.AreEqual(5, TrackProps.RowCount(new PropPlace { hasRow = true, from = 100, to = 200, step = 25 })); Assert.AreEqual(0, TrackProps.RowCount(new PropPlace { hasRow = true, from = 100, to = 50, step = 25 }));
        }

        // ================================================================== limits and rules
        static string Many(string fmt, int n, string sep = ", ") { var l = new List<string>(); for (int i = 0; i < n; i++) l.Add(fmt.Replace("{0}", i.ToString())); return string.Join(sep, l.ToArray()); }

        [Test] public void EveryLimitAndRuleHasItsCode()
        {
            Action<TrackReport, string> err = (r, code) => Assert.IsTrue(r.HasError(code), code + "\n" + r.ToText());
            string one = "{\"def\": \"aa\", \"s\": 50, \"lat\": 20}", spheres = Many("{\"shape\": \"sphere\", \"r\": 1, \"at\": [{0}, 0, 0]}", 40);
            err(CheckProps(Many("\"d{0}\": {\"parts\": [" + Box + "]}", 25), ""), "props_defs_limit");
            err(CheckProps(Def("aa", Many(Box, 41)), one), "props_parts_limit");
            err(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"from\": 0, \"to\": 400, \"step\": 2, \"lat\": 20, \"side\": \"both\"}"), "props_place_limit");
            var tri = CheckProps(Def("aa", spheres), "{\"def\": \"aa\", \"from\": 0, \"to\": 700, \"step\": 20, \"lat\": 20, \"side\": \"both\"}"); err(tri, "props_triangles"); StringAssert.Contains("estimated", tri.ToText());
            err(CheckProps(Def("Bad name", Box), ""), "props_name_invalid"); err(CheckProps(Def("1abc", Box), ""), "props_name_invalid"); err(CheckProps(Def("x", Box), ""), "props_name_invalid");
            err(CheckProps(Def("palm", Box), "{\"def\": \"palm\", \"s\": 50, \"lat\": 20}"), "props_name_taken"); err(CheckProps(Def("streetlight", Box), "", "city", Streets), "props_name_taken");
            err(CheckProps(Def("aa", Part("torus", "\"size\": [1, 1, 1]")), one), "props_shape_unknown");
            err(CheckProps(Def("aa", Part("roof", "\"size\": [4, 2, 4], \"style\": \"dome\"")), one), "props_style_unknown");
            err(CheckProps(Def("aa", Part("box", "\"size\": [4, 2, 4], \"color\": \"red\"")), one), "props_color_invalid");
            err(CheckProps(Def("aa", Part("box", "\"size\": [4, 2, 4], \"windows\": {\"cols\": 2, \"rows\": 2, \"color\": \"#12\"}")), one), "props_color_invalid");
            err(CheckProps(Def("aa", Part("box", "\"size\": [0.01, 2, 4]")), one), "props_size_range"); err(CheckProps(Def("aa", Part("box", "\"size\": [130, 2, 4]")), one), "props_size_range");
            err(CheckProps(Def("aa", Part("cylinder", "\"r\": 70, \"h\": 2")), one), "props_size_range");
            err(CheckProps(Def("aa", Part("box", "\"size\": [100, 2, 4], \"at\": [-80, 0, 0]"), Part("box", "\"size\": [100, 2, 4], \"at\": [80, 0, 0]")), one), "props_def_too_big");
            err(CheckProps(Def("aa", Part("box", "\"size\": [4, 100, 4]"), Part("box", "\"size\": [4, 100, 4], \"at\": [0, 100, 0]"), Part("box", "\"size\": [4, 20, 4], \"at\": [0, 190, 0]")), one), "props_def_too_big");
            err(CheckProps(Def("aa", Box), "{\"def\": \"nope\", \"s\": 50, \"lat\": 20}"), "props_def_unknown");
            err(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": 50, \"at\": [1, 2]}"), "props_place_invalid"); err(CheckProps(Def("aa", Box), "{\"def\": \"aa\"}"), "props_place_invalid");
            err(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": 50, \"lat\": 20, \"scale\": 9}"), "props_scale_range"); err(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": 50, \"lat\": 20, \"scale\": 0.1}"), "props_scale_range");
            err(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": 99999, \"lat\": 20}"), "s_out_of_range");
            err(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": 50, \"lat\": 20, \"over\": true}"), "props_over_invalid");
            err(CheckProps(Def("aa", Part("arch", "\"size\": [34, 10, 1.6]")), "{\"def\": \"aa\", \"at\": [0, 0], \"over\": true}"), "props_over_invalid");
            err(CheckProps(Def("aa", Part("arch", "\"size\": [34, 6, 1.6], \"beam\": 2")), "{\"def\": \"aa\", \"s\": 50, \"over\": true}"), "props_arch_clearance");
            err(CheckProps(Def("aa", Part("box", "")), one), "props_part_invalid"); err(CheckProps(Def("aa", Part("cylinder", "\"r\": 1")), one), "props_part_invalid");
            err(CheckProps(Def("aa"), one), "props_empty_def");
            // warnings
            var w = CheckProps(Def("aa", Part("box", "\"size\": [2, 2, 2], \"windows\": {\"cols\": 2, \"rows\": 1}, \"text\": \"HI\"")) + ", " + Def("unused", Box), "{\"def\": \"aa\", \"s\": 50, \"lat\": 20}");
            Assert.IsTrue(w.Has("props_option_ignored") && w.Has("props_unused_def"), w.ToText()); Assert.IsFalse(w.HasError("props_option_ignored"));
            var tc = CheckProps(Def("aa", Part("sign", "\"size\": [2, 1], \"text\": \"A:B\"")), one); Assert.IsTrue(tc.Has("props_text_char") && tc.ok, tc.ToText());
            var far = CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"at\": [-600, 300]}"); Assert.IsTrue(far.Has("prop_far") && !far.HasError("prop_far") && far.ok, far.ToText());
            var ov = CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"at\": [0, 130]}, {\"def\": \"aa\", \"at\": [2, 130]}"); Assert.IsTrue(ov.Has("prop_overlap") && ov.ok, ov.ToText());
            StringAssert.Contains("prop_overlap", ov.ToText(), "ToText lists the props findings like every other issue");
        }

        [Test] public void APropOnTheRoadIsAnErrorForTheWholeLapNotOnlyAtItsOwnS()
        {
            var t = new Track(Load(Json("beach", null))); float s = StraightS(t); var fr = t.FrameAt(s);
            // a prop standing ON the road: absolute placement at the centre line
            var web = new Vector2(-fr.pos.x, fr.pos.z); var on = CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"at\": [" + F(web.x) + ", " + F(web.y) + "]}");
            Assert.IsTrue(on.HasError("prop_on_road"), on.ToText()); StringAssert.Contains("prop_on_road", on.ToText()); Assert.IsFalse(on.ok);
            Assert.IsTrue(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": " + F(s) + ", \"lat\": 0}").HasError("prop_on_road"), "lat 0 leaves no gap to the walls");
            Assert.IsFalse(CheckProps(Def("aa", Box), "{\"def\": \"aa\", \"s\": " + F(s) + ", \"lat\": 4}").HasError("prop_on_road"), "4 m beyond the corridor is fine");
            // a deep prop whose own s is fine but whose far end reaches the return street 30 m away
            var st = new Track(Load(Json("city", null, Streets))); float s0 = 60f; bool hit = false;
            foreach (float lat in new[] { 3f, -3f })
            {
                var r = Check(Json("city", Props(Def("deep", "{\"shape\": \"box\", \"size\": [10, 8, 40]}"), "{\"def\": \"deep\", \"s\": " + F(s0) + ", \"lat\": " + F(lat) + "}"), Streets));
                foreach (var i in r.issues) if (i.code == "prop_on_road") { hit = true; StringAssert.Contains("near s=", i.message); Assert.Greater(Mathf.Abs(st.DeltaS(i.s, s0)), 20f, "the error names the s of the road it hits (" + i.s + "), not the placement's own s"); }
            }
            Assert.IsTrue(hit, "the return street 30 m away is part of the lap");
        }

        [Test] public void AnArchOverTheRoadWithItsLegsOutsideTheCorridorIsFine()
        {
            var d = Load(Json("beach", null)); var t = new Track(d); float s = StraightS(t);
            string arch = Part("arch", "\"size\": [34, 10, 1.6], \"color\": \"#e8392c\", \"leg\": 1.4, \"beam\": 2.6, \"text\": \"GO\""), place = "{\"def\": \"gate\", \"s\": " + F(s) + ", \"over\": true}";
            var ok = CheckProps(Def("gate", arch), place); Assert.AreEqual(0, ok.ErrorCount, ok.ToText());
            var narrow = CheckProps(Def("gate", Part("arch", "\"size\": [20, 10, 1.6]")), place); Assert.IsTrue(narrow.HasError("prop_on_road"), "legs inside the corridor\n" + narrow.ToText());
            var inst = TrackProps.Instances(t, TrackProps.Of(Load(Json("beach", Props(Def("gate", arch), place)))));
            Assert.AreEqual(1, inst.Count); Assert.AreEqual(2, inst[0].pieces.Count, "only the two legs are footprint"); var fr = t.FrameAt(s); var F2 = new Vector3(Mathf.Sin(inst[0].yaw), 0, Mathf.Cos(inst[0].yaw));
            Assert.Less(Vector3.Dot(F2, new Vector3(fr.f.x, 0, fr.f.z).normalized), -0.99f, "an over arch faces the oncoming kart");
            Assert.IsTrue(CheckProps(Def("gate", arch, Box), place).HasError("prop_on_road"), "a low part in the middle of the road");
        }

        [Test] public void APropInTheSeaIsWarned()
        {
            const string isl = ", \"terrain\": {\"island\": {\"n\": 10, \"s\": 10, \"e\": 10, \"w\": 10, \"radius\": 5, \"wobble\": 0}, \"bays\": []}";
            var d = Load(Json("beach", null, Rect, isl)); var t = new Track(d); var f = TerrainField.Create(t, Themes.Get("beach"));
            Vector2 p = Vector2.zero; bool found = false;
            for (float x = -300; x < 300 && !found; x += 10) for (float z = -200; z < 200 && !found; z += 10) if (f.Sdf(x, z) < -15f && TrackProps.RoadDistance(t, x, z) > 40f && TrackProps.RoadDistance(t, x, z) < 120f) { p = new Vector2(x, z); found = true; }
            Assert.IsTrue(found, "this island has sea around it");
            var r = Check(Json("beach", Props(Def("aa", Box), "{\"def\": \"aa\", \"at\": [" + F(-p.x) + ", " + F(p.y) + "]}"), Rect, isl));
            Assert.IsTrue(r.Has("prop_in_water") && !r.HasError("prop_in_water") && r.ok, r.ToText());
            Assert.IsFalse(Check(Json("city", Props(Def("aa", Box), "{\"def\": \"aa\", \"at\": [0, 0]}"), Streets)).Has("prop_in_water"), "no water in the city theme");
        }

        [Test] public void TheWorkedExamplesInTheDesignGuideValidateOnABeachTrack()
        {
            string guide = System.IO.File.ReadAllText(System.IO.Path.Combine(Application.dataPath, "Game/Designer/Resources/TrackDesignGuide.md"));
            foreach (var marker in new[] { "Timing tower with windows and a sign", "Gantry over the road" })
            {
                int i = guide.IndexOf(marker); Assert.GreaterOrEqual(i, 0, marker); int a = guide.IndexOf("```", i) + 3, b = guide.IndexOf("```", a); var lines = guide.Substring(a, b - a).Trim().Split('\n');
                string place = lines[lines.Length - 1].Trim(), def = string.Join("\n", lines, 0, lines.Length - 1).Trim().TrimEnd(',');
                Assert.IsTrue(place.StartsWith("{\"def\""), place); place = place.Replace("\"s\": 1180", "\"s\": 40");
                var r = CheckProps(def, place); Assert.AreEqual(0, r.ErrorCount, marker + " " + r.ToText()); Assert.IsFalse(r.Has("props_option_ignored") || r.Has("props_text_char"), r.ToText());
            }
        }

        // ================================================================== the scene
        const string SceneProps = "{\"defs\": {" +
            "\"timing\": {\"parts\": [{\"shape\": \"box\", \"size\": [8, 12, 8], \"color\": \"#f4f1e8\", \"windows\": {\"cols\": 3, \"rows\": 3, \"lit\": 0.5}}, {\"shape\": \"roof\", \"size\": [10, 3, 10], \"at\": [0, 12, 0], \"style\": \"hip\", \"color\": \"#2e6b4f\"}, {\"shape\": \"sign\", \"size\": [6, 1.5], \"at\": [0, 6, 4.1], \"text\": \"LAPS\", \"color\": \"#1f2430\"}, {\"shape\": \"sphere\", \"r\": 0.6, \"at\": [0, 15, 0], \"emissive\": true, \"color\": \"#ffd24a\"}]}," +
            "\"gate\": {\"parts\": [{\"shape\": \"arch\", \"size\": [34, 10, 1.6], \"color\": \"#e8392c\", \"text\": \"GO GO\"}]}," +
            "\"pole\": {\"parts\": [{\"shape\": \"cylinder\", \"r\": 0.12, \"h\": 8, \"top\": 0.1}, {\"shape\": \"box\", \"size\": [2, 1, 0.1], \"at\": [1, 6, 0], \"stripes\": {\"color\": \"#ffffff\", \"count\": 4, \"axis\": \"x\"}, \"color\": \"#e8392c\"}]}}, " +
            "\"place\": [{\"def\": \"timing\", \"s\": 0, \"lat\": 6}, {\"def\": \"timing\", \"s\": 0, \"lat\": -6}, {\"def\": \"gate\", \"s\": 40, \"over\": true}, {\"def\": \"pole\", \"from\": 20, \"to\": 110, \"step\": 18, \"lat\": 3, \"side\": \"both\"}]}";

        [TestCase("beach", Rect)] [TestCase("night", Rect)] [TestCase("city", Streets)]
        public void ATrackWithPropsBuildsItsSceneInDifferentThemes(string theme, string corners)
        {
            var d = Load(Json(theme, SceneProps, corners)); var rep = TrackValidator.Validate(d, false); Assert.AreEqual(0, rep.ErrorCount, rep.ToText());
            var track = new Track(d); var root = new GameObject("propsTest");
            try
            {
                var env = SceneEnvironment.Build(track, Themes.Get(theme), root.transform, new EnvOptions { shadows = false });
                var names = new List<string>(); int tris = 0;
                foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh != null && mf.name.StartsWith("prop_prop:")) { names.Add(mf.name); tris += (int)(mf.sharedMesh.GetIndexCount(0) / 3); }
                foreach (var def in new[] { "timing", "gate", "pole" }) Assert.IsTrue(names.Exists(n => n.StartsWith("prop_prop:" + def) && !n.Contains("_glow")), def + " built: " + string.Join(",", names.ToArray()));
                Assert.IsTrue(names.Exists(n => n.StartsWith("prop_prop:timing") && n.Contains("_glow")), "lit windows and the emissive ball draw in the glow mesh"); Assert.Greater(tris, 1000);
                Assert.IsNotNull(root.transform.Find("environment/props/propHalos"), "the emissive ball has a halo");
                env.Update(0.016f, null, Vector3.zero, false);
                var inst = TrackProps.Instances(track, TrackProps.Of(d)); Assert.AreEqual(2 + 1 + 6 * 2, inst.Count);
                var o = inst[0]; float gy = TrackProps.GroundY(track, env.field, env.theme, o); float h = env.field.Height(o.x, o.z);
                Assert.AreEqual(h, gy, 1.5f, "stands on the ground / sidewalk");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test] public void ABadDefNeverBreaksTheSceneBuild()
        {
            var d = Load(Json("beach", "{\"defs\": {\"a\": {\"parts\": [{\"shape\": \"box\"}, {\"shape\": \"torus\", \"size\": [1,1,1]}, {\"shape\": \"sign\", \"size\": [2, 1], \"text\": \"A:B\\nC\\nD\\nE\", \"color\": \"nope\"}]}}, \"place\": [{\"def\": \"aa\", \"s\": 50, \"lat\": 9}, {\"def\": \"ghost\", \"s\": 80}, {\"def\": \"aa\", \"s\": 5, \"over\": true}]}"), true);
            var track = new Track(d); var root = new GameObject("badProps");
            try { SceneEnvironment.Build(track, Themes.Get("beach"), root.transform, new EnvOptions { shadows = false }); }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test] public void CityBuildingsStayOutOfDesignerProps()
        {
            var d = Load(Json("city", "{\"defs\": {\"big\": {\"parts\": [{\"shape\": \"box\", \"size\": [30, 20, 30], \"color\": \"#ff00ff\"}]}}, \"place\": [{\"def\": \"big\", \"s\": 60, \"lat\": 2}, {\"def\": \"big\", \"s\": 60, \"lat\": -2}, {\"def\": \"big\", \"at\": [-60, 20]}]}", Streets));
            var t = new Track(d); var cd = TrackExtra.Get<CityDef>(d.extra, "city") ?? new CityDef(); var fps = TrackProps.Footprints(t, 1.5f); Assert.AreEqual(3, fps.Count);
            var free = CityTheme.Plan(t, cd, 7, null); var blocked = CityTheme.Plan(t, cd, 7, null, fps);
            int hitFree = 0; foreach (var lot in free.lots) foreach (var fp in fps) if (lot.box.Overlaps(fp, 0f)) { hitFree++; break; }
            Assert.Greater(hitFree, 0, "without the footprints generated buildings do stand where the props are");
            foreach (var lot in blocked.lots) foreach (var fp in fps) Assert.IsFalse(lot.box.Overlaps(fp, 0f), lot.kind + " at s=" + lot.s + " overlaps a designer prop");
            foreach (var st in blocked.streets) foreach (var fp in fps) Assert.IsFalse(st.box.Overlaps(fp, 0f), "a side street runs through a designer prop");
            Assert.Greater(blocked.lots.Count, 20, "the rest of the city is still built");
        }
    }
}
