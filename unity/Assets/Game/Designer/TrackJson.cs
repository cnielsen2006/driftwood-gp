// Track Designer: the JSON track format (version 1) <-> TrackDef. Field names mirror TrackDef exactly (see docs / Resources/TrackDesignGuide.md).
//
//   var errors = new List<string>(); TrackDef def = TrackJson.FromJson(text, errors);     // null only when the file is unusable
//   string json = TrackJson.ToJson(def);                                                   // always writes `points` (+ the `path` block when the def came from one)
//
// The reader is TOLERANT: a wrong type / unknown key / out-of-range number produces an issue with a JSON path ("points[3].w: expected number") and
// never throws. Read() returns the same findings as TrackIssue records (stable `code`s) for the validator:
//   json_too_large  json_malformed  json_type  json_limits  json_unknown_key (warning)  missing_field  format_version  path_invalid  path_radius_clamped (warning)
// Limits: file <= 256 KB, <= 400 control points, lists <= 200 entries, |coordinate| <= 2000, no NaN / Infinity.
// Theme extras other than volcano + hills + the `city` block are not part of format 1: ToJson lists them under "dropped" and a re-import falls back to the theme defaults.
// City tracks: the optional root `city` block (CityDef: setback, zones, crossStreets, skyline) round-trips; a city track without `shoulder` gets CityDef.DefaultShoulder (1 m).
// The optional root `props` block (PropsDef: data-defined scenery, `defs` of primitive parts + `place` list) round-trips; checks live in TrackValidator.PropChecks.
// A volcano track without terrain.volcano gets a default VolcanoDef synthesised from the track bounds (so it can never crash the theme).
using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Designer
{
    public static class TrackJson
    {
        public const int FormatVersion = 1, MaxBytes = 256 * 1024, MaxPoints = 400, MaxList = 200, MaxCoord = 2000;

        // ------------------------------------------------------------------ reading
        /// <summary>Parse + convert. `errors` (optional) receives one "path: message" string per finding. Null only when the file is unusable.</summary>
        public static TrackDef FromJson(string json, List<string> errors)
        {
            var issues = new List<TrackIssue>(); var def = Read(json, issues);
            if (errors != null) foreach (var i in issues) errors.Add(i.message);
            return def;
        }

        /// <summary>Like FromJson, with structured findings (severity error | warning + code).</summary>
        public static TrackDef Read(string json, List<TrackIssue> issues)
        {
            if (issues == null) issues = new List<TrackIssue>();
            if (json == null) { issues.Add(Issue("error", "json_malformed", "(file): no text")); return null; }
            if (json.Length > MaxBytes) { issues.Add(Issue("error", "json_too_large", "(file): " + (json.Length / 1024) + " KB; the limit is " + (MaxBytes / 1024) + " KB")); return null; }
            object tree;
            try { tree = MiniJson.Parse(json); }
            catch (Exception e) { issues.Add(Issue("error", "json_malformed", "(file): " + e.Message)); return null; }
            return ReadObject(tree, issues);
        }

        /// <summary>FromJson for an already parsed MiniJson tree.</summary>
        public static TrackDef FromObject(object tree, List<string> errors)
        {
            var issues = new List<TrackIssue>(); var def = ReadObject(tree, issues);
            if (errors != null) foreach (var i in issues) errors.Add(i.message);
            return def;
        }

        static TrackIssue Issue(string sev, string code, string msg) { return new TrackIssue { severity = sev, code = code, message = msg }; }

        sealed class Rd
        {
            public readonly List<TrackIssue> issues;
            public Rd(List<TrackIssue> l) { issues = l; }
            public void Err(string code, string path, string msg) { issues.Add(Issue("error", code, path + ": " + msg)); }
            public void Warn(string code, string path, string msg) { issues.Add(Issue("warning", code, path + ": " + msg)); }
            public static string P(string path, string key) { return path.Length == 0 ? key : path + "." + key; }
            public static string P(string path, int i) { return path + "[" + i + "]"; }
            public Dictionary<string, object> Obj(object o, string path) { var d = o as Dictionary<string, object>; if (d == null) Err("json_type", path, "expected object"); return d; }
            public List<object> Arr(object o, string path)
            {
                var l = o as List<object>; if (l == null) { Err("json_type", path, "expected array"); return null; }
                if (l.Count > MaxList) { Err("json_limits", path, l.Count + " entries; the limit is " + MaxList); return null; }
                return l;
            }
            public bool Num(object o, string path, out float v, float lim = 1e6f)
            {
                v = 0f; if (!(o is double)) { Err("json_type", path, "expected number"); return false; }
                double d = (double)o; if (double.IsNaN(d) || double.IsInfinity(d) || Math.Abs(d) > lim) { Err("json_limits", path, "number out of range (|value| <= " + lim + ")"); return false; }
                v = (float)d; return true;
            }
            public float F(Dictionary<string, object> d, string key, string path, float def, float lim = 1e6f)
            {
                object o; if (!d.TryGetValue(key, out o) || o == null) return def; float v; return Num(o, P(path, key), out v, lim) ? v : def;
            }
            public float? FN(Dictionary<string, object> d, string key, string path, float lim = 1e6f)
            {
                object o; if (!d.TryGetValue(key, out o) || o == null) return null; float v; if (Num(o, P(path, key), out v, lim)) return v; return null;
            }
            public int I(Dictionary<string, object> d, string key, string path, int def, float lim = 1e6f)
            {
                float v = F(d, key, path, def, lim); if (v != Mathf.Floor(v)) { Err("json_type", P(path, key), "expected an integer"); return Mathf.RoundToInt(v); }
                return (int)v;
            }
            public bool B(Dictionary<string, object> d, string key, string path, bool def)
            {
                object o; if (!d.TryGetValue(key, out o) || o == null) return def; if (o is bool) return (bool)o; Err("json_type", P(path, key), "expected true or false"); return def;
            }
            public string S(Dictionary<string, object> d, string key, string path, string def)
            {
                object o; if (!d.TryGetValue(key, out o) || o == null) return def; var s = o as string; if (s != null) return s; Err("json_type", P(path, key), "expected a string"); return def;
            }
            public void Keys(Dictionary<string, object> d, string path, params string[] known)
            {
                foreach (var k in d.Keys) if (Array.IndexOf(known, k) < 0) Warn("json_unknown_key", P(path, k), "unknown key (ignored)");
            }
        }

        /// <summary>Convert a parsed JSON tree to a TrackDef, appending findings to `issues`.</summary>
        public static TrackDef ReadObject(object tree, List<TrackIssue> issues)
        {
            if (issues == null) issues = new List<TrackIssue>();
            var rd = new Rd(issues);
            var root = tree as Dictionary<string, object>;
            if (root == null) { rd.Err("json_malformed", "(file)", "the top-level value must be an object { ... }"); return null; }
            rd.Keys(root, "", "format", "id", "name", "theme", "laps", "shoulder", "notes", "points", "path", "sections", "boostPads", "ramps", "coins", "itemBoxes", "hazards", "terrain", "scenery", "city", "props", "dropped");
            var def = new TrackDef();
            int fmt = rd.I(root, "format", "", FormatVersion);
            if (fmt != FormatVersion) rd.Err("format_version", "format", "this game reads track format " + FormatVersion + ", the file says " + fmt);
            def.id = rd.S(root, "id", "", null); def.name = rd.S(root, "name", "", null); string theme = rd.S(root, "theme", "", null); if (theme != null) def.theme = theme;
            if (def.id == null) rd.Err("missing_field", "id", "required (lowercase letters, digits and _, 3-32 characters, starting with a letter)");
            if (def.name == null) rd.Err("missing_field", "name", "required (the track's display name, at most 28 characters)");
            if (theme == null) rd.Err("missing_field", "theme", "required (beach, jungle, night, volcano, ice, reef, seaside, redwood, minigolf or city)");
            if (theme == "city") def.shoulder = CityDef.DefaultShoulder;      // a street circuit has its barriers at the road edge
            def.laps = rd.I(root, "laps", "", def.laps, 100f); def.shoulder = rd.F(root, "shoulder", "", def.shoulder, 100f);
            string notes = rd.S(root, "notes", "", null); if (!string.IsNullOrEmpty(notes)) def.extra["notes"] = notes;

            // geometry: path wins over points
            object po, pathObj; bool hasPoints = root.TryGetValue("points", out po) && po != null, hasPath = root.TryGetValue("path", out pathObj) && pathObj != null;
            if (!hasPoints && !hasPath) { rd.Err("missing_field", "points", "the track needs geometry: either `points` or a `path` block"); return null; }
            if (hasPath) { def.points = ReadPath(rd, def, root["path"]); if (def.points == null && hasPoints) { /* fall back to the raw points when the path is broken */ def.extra.Remove("path"); def.points = ReadPoints(rd, po); } }
            else def.points = ReadPoints(rd, po);
            if (def.points == null || def.points.Length < 3) { if (def.points != null) rd.Err("points_count", "points", "needs at least 6 control points"); return null; }

            ReadSections(rd, def, root); ReadFeatures(rd, def, root); ReadTerrain(rd, def, root); ReadScenery(rd, def, root); ReadCity(rd, def, root); ReadProps(rd, def, root);
            EnsureThemeExtras(def);
            return def;
        }

        static CtrlPoint[] ReadPoints(Rd rd, object o)
        {
            var l = rd.Arr(o, "points"); if (l == null) return null;
            if (l.Count > MaxPoints) { rd.Err("json_limits", "points", l.Count + " control points; the limit is " + MaxPoints); return null; }
            var res = new List<CtrlPoint>(); bool ok = true;
            for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("points", i); var a = l[i] as List<object>;
                if (a == null || a.Count < 4 || a.Count > 5) { rd.Err("json_type", p, "expected [x, y, z, width, bankDeg]"); ok = false; continue; }
                float x, y, z, w, b = 0f; bool good = rd.Num(a[0], p + ".x", out x, MaxCoord) & rd.Num(a[1], p + ".y", out y, MaxCoord) & rd.Num(a[2], p + ".z", out z, MaxCoord) & rd.Num(a[3], p + ".w", out w, 500f);
                if (a.Count > 4) good &= rd.Num(a[4], p + ".bank", out b, 90f);
                if (!good) { ok = false; continue; }
                res.Add(new CtrlPoint(x, y, z, w, b));
            }
            return ok ? res.ToArray() : null;
        }

        static CtrlPoint[] ReadPath(Rd rd, TrackDef def, object o)
        {
            var d = rd.Obj(o, "path"); if (d == null) return null;
            rd.Keys(d, "path", "corners", "bank", "startOffset");
            var spec = new PathSpec(); object co; d.TryGetValue("corners", out co);
            var l = rd.Arr(co, "path.corners"); if (l == null) { if (co == null) rd.Err("missing_field", "path.corners", "the path needs a corners list"); return null; }
            bool ok = true;
            for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("path.corners", i); var c = rd.Obj(l[i], p); if (c == null) { ok = false; continue; }
                rd.Keys(c, p, "x", "z", "r", "y", "w");
                object xo, zo; if (!c.TryGetValue("x", out xo) || !c.TryGetValue("z", out zo)) { rd.Err("missing_field", p, "a corner needs x and z"); ok = false; continue; }
                float x, z; if (!(rd.Num(xo, p + ".x", out x, MaxCoord) & rd.Num(zo, p + ".z", out z, MaxCoord))) { ok = false; continue; }
                spec.corners.Add(new PathCorner { x = x, z = z, r = rd.F(c, "r", p, 20f, 1000f), y = rd.F(c, "y", p, 2f, MaxCoord), w = rd.F(c, "w", p, 16f, 500f) });
            }
            spec.bank = rd.F(d, "bank", "path", 0f, 100f); spec.startOffset = rd.F(d, "startOffset", "path", 0f, 2000f);
            if (!ok) return null;
            var errs = new List<string>(); var notes = new List<string>();
            var pts = TrackPath.Compile(spec, errs, notes);
            foreach (var e in errs) rd.Err("path_invalid", "path", e.StartsWith("path") ? e.Substring(e.IndexOf(':') + 1).Trim() : e);
            foreach (var n in notes) rd.Warn("path_radius_clamped", "path", n);
            if (pts == null) return null;
            def.extra["path"] = spec;
            return pts;
        }

        static void ReadSections(Rd rd, TrackDef def, Dictionary<string, object> root)
        {
            object o;
            if (root.TryGetValue("sections", out o) && o != null)
            {
                var l = rd.Arr(o, "sections"); if (l != null) for (int i = 0; i < l.Count; i++)
                {
                    string p = Rd.P("sections", i); var d = rd.Obj(l[i], p); if (d == null) continue;
                    rd.Keys(d, p, "from", "to", "style", "shoulder", "elevated", "surface", "gap", "respawnBack");
                    var s = new SectionDef { from = rd.F(d, "from", p, 0f), to = rd.F(d, "to", p, 0f), style = rd.S(d, "style", p, null), shoulder = rd.FN(d, "shoulder", p, 100f), elevated = rd.B(d, "elevated", p, false), surface = rd.S(d, "surface", p, null), gap = rd.B(d, "gap", p, false) };
                    s.respawnBack = rd.F(d, "respawnBack", p, 60f);
                    if (!d.ContainsKey("from") || !d.ContainsKey("to")) rd.Err("missing_field", p, "a section needs from and to (metres along the lap)");
                    def.sections.Add(s);
                }
            }
        }

        static void ReadFeatures(Rd rd, TrackDef def, Dictionary<string, object> root)
        {
            object o; List<object> l;
            if (root.TryGetValue("boostPads", out o) && o != null && (l = rd.Arr(o, "boostPads")) != null) for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("boostPads", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "s", "lat", "len", "widthFrac");
                if (!d.ContainsKey("s")) rd.Err("missing_field", p, "a boost pad needs s");
                def.boostPads.Add(new PadDef { s = rd.F(d, "s", p, 0f), lat = rd.F(d, "lat", p, 0f), len = rd.F(d, "len", p, 8f), widthFrac = rd.F(d, "widthFrac", p, 0.4f) });
            }
            if (root.TryGetValue("ramps", out o) && o != null && (l = rd.Arr(o, "ramps")) != null) for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("ramps", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "s", "lat", "len", "widthFrac", "height");
                if (!d.ContainsKey("s")) rd.Err("missing_field", p, "a ramp needs s");
                def.ramps.Add(new RampDef { s = rd.F(d, "s", p, 0f), lat = rd.F(d, "lat", p, 0f), len = rd.F(d, "len", p, 9f), widthFrac = rd.F(d, "widthFrac", p, 0.5f), height = rd.F(d, "height", p, 1.4f) });
            }
            if (root.TryGetValue("coins", out o) && o != null && (l = rd.Arr(o, "coins")) != null) for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("coins", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "s", "lat", "count", "spacing", "pattern", "amp", "height");
                if (!d.ContainsKey("s")) rd.Err("missing_field", p, "a coin group needs s");
                def.coins.Add(new CoinDef { s = rd.F(d, "s", p, 0f), lat = rd.F(d, "lat", p, 0f), count = rd.I(d, "count", p, 5, 10000f), spacing = rd.F(d, "spacing", p, 4f), pattern = rd.S(d, "pattern", p, "line"), amp = rd.F(d, "amp", p, 0.5f), height = rd.F(d, "height", p, 2.2f) });
            }
            if (root.TryGetValue("itemBoxes", out o) && o != null && (l = rd.Arr(o, "itemBoxes")) != null) for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("itemBoxes", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "s", "count", "spread");
                if (!d.ContainsKey("s")) rd.Err("missing_field", p, "an item box row needs s");
                def.itemBoxes.Add(new ItemRowDef { s = rd.F(d, "s", p, 0f), count = rd.I(d, "count", p, 4, 10000f), spread = rd.F(d, "spread", p, 0.7f) });
            }
            if (root.TryGetValue("hazards", out o) && o != null && (l = rd.Arr(o, "hazards")) != null) for (int i = 0; i < l.Count; i++)
            {
                string p = Rd.P("hazards", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "type", "s", "lat", "num", "str");
                var h = new HazardDef { type = rd.S(d, "type", p, null), s = rd.F(d, "s", p, 0f), lat = rd.F(d, "lat", p, 0f) };
                if (h.type == null) rd.Err("missing_field", p, "a hazard needs a type (lava_burst, penguin_cross or cannon_shot)");
                object no, so;
                if (d.TryGetValue("num", out no) && no != null) { var nd = rd.Obj(no, Rd.P(p, "num")); if (nd != null) foreach (var kv in nd) { float v; if (rd.Num(kv.Value, Rd.P(Rd.P(p, "num"), kv.Key), out v)) h.num[kv.Key] = v; } }
                if (d.TryGetValue("str", out so) && so != null) { var sd = rd.Obj(so, Rd.P(p, "str")); if (sd != null) foreach (var kv in sd) { var sv = kv.Value as string; if (sv != null) h.str[kv.Key] = sv; else rd.Err("json_type", Rd.P(Rd.P(p, "str"), kv.Key), "expected a string"); } }
                def.hazards.Add(h);
            }
        }

        static void ReadTerrain(Rd rd, TrackDef def, Dictionary<string, object> root)
        {
            object o; if (!root.TryGetValue("terrain", out o) || o == null) return;
            var t = rd.Obj(o, "terrain"); if (t == null) return;
            rd.Keys(t, "terrain", "island", "bays", "dunes", "layered", "volcano", "hills");
            def.terrain.dunes = rd.F(t, "dunes", "terrain", 1f, 100f); def.terrain.layered = rd.B(t, "layered", "terrain", false);
            object io; if (t.TryGetValue("island", out io) && io != null)
            {
                var d = rd.Obj(io, "terrain.island");
                if (d != null)
                {
                    rd.Keys(d, "terrain.island", "n", "s", "e", "w", "radius", "wobble"); var isl = def.terrain.island;
                    isl.n = rd.F(d, "n", "terrain.island", isl.n, 5000f); isl.s = rd.F(d, "s", "terrain.island", isl.s, 5000f); isl.e = rd.F(d, "e", "terrain.island", isl.e, 5000f); isl.w = rd.F(d, "w", "terrain.island", isl.w, 5000f);
                    isl.radius = rd.F(d, "radius", "terrain.island", isl.radius, 5000f); isl.wobble = rd.F(d, "wobble", "terrain.island", isl.wobble, 1000f);
                }
            }
            object bo; if (t.TryGetValue("bays", out bo) && bo != null)
            {
                var l = rd.Arr(bo, "terrain.bays"); if (l != null) for (int i = 0; i < l.Count; i++)
                {
                    string p = Rd.P("terrain.bays", i); var a = l[i] as List<object>; float x, z, r;
                    if (a == null || a.Count != 3) { rd.Err("json_type", p, "expected [cx, cz, r]"); continue; }
                    if (rd.Num(a[0], p + ".cx", out x, MaxCoord) & rd.Num(a[1], p + ".cz", out z, MaxCoord) & rd.Num(a[2], p + ".r", out r, MaxCoord)) def.terrain.bays.Add(new BayDef(x, z, r));
                }
            }
            object vo; if (t.TryGetValue("volcano", out vo) && vo != null)
            {
                var d = rd.Obj(vo, "terrain.volcano");
                if (d != null)
                {
                    rd.Keys(d, "terrain.volcano", "cx", "cz", "R", "H", "craterR", "craterDepth");
                    def.terrain.extra["volcano"] = new VolcanoDef { cx = rd.F(d, "cx", "terrain.volcano", 0f, MaxCoord), cz = rd.F(d, "cz", "terrain.volcano", 0f, MaxCoord), R = Mathf.Max(20f, rd.F(d, "R", "terrain.volcano", 300f, 5000f)), H = rd.F(d, "H", "terrain.volcano", 100f, 1000f),
                        craterR = Mathf.Max(1f, rd.F(d, "craterR", "terrain.volcano", 30f, 1000f)), craterDepth = rd.F(d, "craterDepth", "terrain.volcano", 18f, 1000f) };
                }
            }
            object ho; if (t.TryGetValue("hills", out ho) && ho != null)
            {
                var l = rd.Arr(ho, "terrain.hills"); var hills = new List<HillDef>();
                if (l != null) for (int i = 0; i < l.Count; i++)
                {
                    string p = Rd.P("terrain.hills", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "cx", "cz", "r", "h");
                    hills.Add(new HillDef { cx = rd.F(d, "cx", p, 0f, MaxCoord), cz = rd.F(d, "cz", p, 0f, MaxCoord), r = rd.F(d, "r", p, 60f, 2000f), h = rd.F(d, "h", p, 10f, 500f) });
                }
                if (hills.Count > 0) def.terrain.extra["hills"] = hills;
            }
        }

        static void ReadScenery(Rd rd, TrackDef def, Dictionary<string, object> root)
        {
            object o; if (!root.TryGetValue("scenery", out o) || o == null) return;
            var sc = rd.Obj(o, "scenery"); if (sc == null) return;
            rd.Keys(sc, "scenery", "density", "seed", "signs", "kinds", "placements", "clearZones");
            def.scenery.density = rd.F(sc, "density", "scenery", 1f, 100f); def.scenery.seed = rd.I(sc, "seed", "scenery", 1, 1000000f); def.scenery.signs = rd.B(sc, "signs", "scenery", true);
            object ko; if (sc.TryGetValue("kinds", out ko) && ko != null)
            {
                var d = rd.Obj(ko, "scenery.kinds");
                if (d != null) { if (d.Count > MaxList) rd.Err("json_limits", "scenery.kinds", d.Count + " entries; the limit is " + MaxList); else foreach (var kv in d) { float v; if (rd.Num(kv.Value, Rd.P("scenery.kinds", kv.Key), out v, 100f)) def.scenery.kinds[kv.Key] = v; } }
            }
            object po; if (sc.TryGetValue("placements", out po) && po != null)
            {
                var l = rd.Arr(po, "scenery.placements"); if (l != null) for (int i = 0; i < l.Count; i++)
                {
                    string p = Rd.P("scenery.placements", i); var d = rd.Obj(l[i], p); if (d == null) continue; rd.Keys(d, p, "kind", "at", "s", "lat", "scale", "rot");
                    var pl = new PlacementDef { kind = rd.S(d, "kind", p, null), s = rd.F(d, "s", p, 0f), lat = rd.F(d, "lat", p, 0f), scale = rd.F(d, "scale", p, 1f, 100f), rot = rd.F(d, "rot", p, 0f, 1000f) };
                    if (pl.kind == null) { rd.Err("missing_field", p, "a placement needs a kind"); continue; }
                    object ao; if (d.TryGetValue("at", out ao) && ao != null)
                    {
                        var a = ao as List<object>; float x, z;
                        if (a == null || a.Count != 2) { rd.Err("json_type", p + ".at", "expected [x, z]"); continue; }
                        if (!(rd.Num(a[0], p + ".at.x", out x, MaxCoord) & rd.Num(a[1], p + ".at.z", out z, MaxCoord))) continue;
                        pl.hasAt = true; pl.atX = x; pl.atZ = z;
                    }
                    def.scenery.placements.Add(pl);
                }
            }
            object zo; if (sc.TryGetValue("clearZones", out zo) && zo != null)
            {
                var l = rd.Arr(zo, "scenery.clearZones"); if (l != null) for (int i = 0; i < l.Count; i++)
                {
                    string p = Rd.P("scenery.clearZones", i); var a = l[i] as List<object>; float x, z, r;
                    if (a == null || a.Count != 3) { rd.Err("json_type", p, "expected [x, z, r]"); continue; }
                    if (rd.Num(a[0], p + ".x", out x, MaxCoord) & rd.Num(a[1], p + ".z", out z, MaxCoord) & rd.Num(a[2], p + ".r", out r, MaxCoord)) def.scenery.clearZones.Add(new ClearZone(x, z, r));
                }
            }
        }

        // ------------------------------------------------------------------ the `props` block
        static float[] Vec(Rd rd, Dictionary<string, object> d, string key, string path, int min, int max, string what)
        {
            object o; if (!d.TryGetValue(key, out o) || o == null) return null;
            string p = Rd.P(path, key); var a = o as List<object>;
            if (a == null || a.Count < min || a.Count > max) { rd.Err("json_type", p, "expected " + what); return null; }
            var v = new float[a.Count]; for (int i = 0; i < a.Count; i++) if (!rd.Num(a[i], p + "[" + i + "]", out v[i], 100000f)) return null;
            return v;
        }

        /// <summary>The optional `props` block: `defs` (name -> { parts: [...] }) and `place` ([...]). Limits, shapes and colours are checked by the validator.</summary>
        static void ReadProps(Rd rd, TrackDef def, Dictionary<string, object> root)
        {
            object o; if (!root.TryGetValue("props", out o) || o == null) return;
            var d = rd.Obj(o, "props"); if (d == null) return;
            rd.Keys(d, "props", "defs", "place");
            var P = new PropsDef(); object dobj, pobj;
            if (d.TryGetValue("defs", out dobj) && dobj != null)
            {
                var dd = rd.Obj(dobj, "props.defs");
                if (dd != null)
                {
                    if (dd.Count > MaxList) rd.Err("json_limits", "props.defs", dd.Count + " entries; the limit is " + MaxList);
                    else foreach (var kv in dd)
                    {
                        string p = Rd.P("props.defs", kv.Key); var one = rd.Obj(kv.Value, p); if (one == null) continue;
                        rd.Keys(one, p, "parts"); var pd = new PropDef { name = kv.Key }; object po;
                        if (one.TryGetValue("parts", out po) && po != null)
                        {
                            var l = rd.Arr(po, p + ".parts");
                            if (l != null) for (int i = 0; i < l.Count; i++) { var part = ReadPart(rd, l[i], Rd.P(p + ".parts", i)); if (part != null) pd.parts.Add(part); }
                        }
                        else rd.Err("missing_field", p, "a def needs a parts list");
                        P.defs.Add(pd);
                    }
                }
            }
            if (d.TryGetValue("place", out pobj) && pobj != null)
            {
                var l = rd.Arr(pobj, "props.place");
                if (l != null) for (int i = 0; i < l.Count; i++) { var pl = ReadPlace(rd, l[i], Rd.P("props.place", i)); if (pl != null) P.place.Add(pl); }
            }
            def.extra["props"] = P;
        }

        static PropPart ReadPart(Rd rd, object o, string p)
        {
            var d = rd.Obj(o, p); if (d == null) return null;
            rd.Keys(d, p, "shape", "size", "at", "rot", "tilt", "color", "r", "h", "top", "sides", "style", "windows", "emissive", "stripes", "text", "ink", "both", "leg", "beam");
            var pt = new PropPart { shape = rd.S(d, "shape", p, null) };
            if (pt.shape == null) { rd.Err("missing_field", p, "a part needs a shape (" + string.Join(", ", PropPart.Shapes) + ")"); return null; }
            pt.size = Vec(rd, d, "size", p, 2, 3, "[w, h, d] (a sign: [w, h] or [w, h, thickness])");
            var at = Vec(rd, d, "at", p, 3, 3, "[x, y, z]"); if (at != null) pt.at = at;
            pt.rot = rd.F(d, "rot", p, 0f, 100000f); pt.tilt = rd.F(d, "tilt", p, 0f, 100000f); pt.color = rd.S(d, "color", p, pt.color);
            pt.r = rd.FN(d, "r", p, 100000f); pt.h = rd.FN(d, "h", p, 100000f); pt.top = rd.FN(d, "top", p, 100000f); pt.sides = rd.I(d, "sides", p, 0, 1000f);
            pt.style = rd.S(d, "style", p, pt.shape == "roof" ? "gable" : null); pt.emissive = rd.B(d, "emissive", p, false);
            pt.text = rd.S(d, "text", p, null); pt.ink = rd.S(d, "ink", p, null); pt.both = rd.B(d, "both", p, false); pt.leg = rd.FN(d, "leg", p, 100000f); pt.beam = rd.FN(d, "beam", p, 100000f);
            object wo, so;
            if (d.TryGetValue("windows", out wo) && wo != null)
            {
                string wp = Rd.P(p, "windows"); var w = rd.Obj(wo, wp);
                if (w != null)
                {
                    rd.Keys(w, wp, "cols", "rows", "color", "litColor", "lit", "faces"); var pw = new PropWindows();
                    pw.cols = rd.I(w, "cols", wp, pw.cols, 1000f); pw.rows = rd.I(w, "rows", wp, pw.rows, 1000f); pw.color = rd.S(w, "color", wp, pw.color); pw.litColor = rd.S(w, "litColor", wp, pw.litColor); pw.faces = rd.S(w, "faces", wp, pw.faces);
                    object lo; if (w.TryGetValue("lit", out lo) && lo != null) { if (lo is bool) pw.lit = (bool)lo ? 1f : 0f; else { float v; if (rd.Num(lo, Rd.P(wp, "lit"), out v, 1000f)) pw.lit = v; } }
                    pt.windows = pw;
                }
            }
            if (d.TryGetValue("stripes", out so) && so != null)
            {
                string sp = Rd.P(p, "stripes"); var s = rd.Obj(so, sp);
                if (s != null) { rd.Keys(s, sp, "color", "count", "axis"); var ps = new PropStripes(); ps.color = rd.S(s, "color", sp, ps.color); ps.count = rd.I(s, "count", sp, ps.count, 1000f); ps.axis = rd.S(s, "axis", sp, ps.axis); pt.stripes = ps; }
            }
            return pt;
        }

        static PropPlace ReadPlace(Rd rd, object o, string p)
        {
            var d = rd.Obj(o, p); if (d == null) return null;
            rd.Keys(d, p, "def", "s", "lat", "at", "from", "to", "step", "side", "rot", "scale", "over");
            var pl = new PropPlace { def = rd.S(d, "def", p, null) };
            if (pl.def == null) { rd.Err("missing_field", p, "a placement needs a def (the name of one of props.defs)"); return null; }
            pl.hasS = d.ContainsKey("s") && d["s"] != null; if (pl.hasS) pl.s = rd.F(d, "s", p, 0f);
            pl.lat = rd.FN(d, "lat", p, 100000f); pl.rot = rd.F(d, "rot", p, 0f, 100000f); pl.scale = rd.F(d, "scale", p, 1f, 100000f); pl.over = rd.B(d, "over", p, false);
            var at = Vec(rd, d, "at", p, 2, 2, "[x, z]"); if (at != null) { pl.hasAt = true; pl.atX = at[0]; pl.atZ = at[1]; }
            bool hf = d.ContainsKey("from") && d["from"] != null, ht = d.ContainsKey("to") && d["to"] != null;
            if (hf || ht)
            {
                pl.hasRow = true; pl.from = rd.F(d, "from", p, 0f); pl.to = rd.F(d, "to", p, 0f); pl.step = rd.F(d, "step", p, pl.step); pl.side = rd.S(d, "side", p, pl.side);
                if (!hf || !ht) rd.Err("missing_field", p, "a row needs from, to (metres along the lap) and step");
            }
            return pl;
        }

        /// <summary>The optional `city` block (any theme may carry it; only the city theme uses it, the validator warns otherwise). Kinds and ranges are checked by the validator.</summary>
        static void ReadCity(Rd rd, TrackDef def, Dictionary<string, object> root)
        {
            object o; if (!root.TryGetValue("city", out o) || o == null) return;
            var d = rd.Obj(o, "city"); if (d == null) return;
            rd.Keys(d, "city", "setback", "zones", "crossStreets", "skyline");
            var cd = new CityDef { setback = rd.F(d, "setback", "city", 3f, 1000f), skyline = rd.B(d, "skyline", "city", true) };
            object zo; if (d.TryGetValue("zones", out zo) && zo != null)
            {
                var l = rd.Arr(zo, "city.zones"); if (l != null) for (int i = 0; i < l.Count; i++)
                {
                    string p = Rd.P("city.zones", i); var z = rd.Obj(l[i], p); if (z == null) continue;
                    rd.Keys(z, p, "from", "to", "kind", "left", "right");
                    if (!z.ContainsKey("from") || !z.ContainsKey("to") || !z.ContainsKey("kind")) { rd.Err("missing_field", p, "a zone needs from, to (metres along the lap) and kind (" + string.Join(", ", CityDef.Kinds) + ")"); continue; }
                    cd.zones.Add(new CityZone { from = rd.F(z, "from", p, 0f), to = rd.F(z, "to", p, 0f), kind = rd.S(z, "kind", p, "shops"), left = rd.B(z, "left", p, true), right = rd.B(z, "right", p, true) });
                }
            }
            object co; if (d.TryGetValue("crossStreets", out co) && co != null)
            {
                var l = rd.Arr(co, "city.crossStreets"); if (l != null) { cd.crossStreets = new List<float>(); for (int i = 0; i < l.Count; i++) { float v; if (rd.Num(l[i], Rd.P("city.crossStreets", i), out v)) cd.crossStreets.Add(v); } }
            }
            def.extra["city"] = cd;
        }

        /// <summary>Volcano tracks without terrain.volcano get a default one (centred on the track bounds) so the volcano theme can never dereference null data.</summary>
        public static void EnsureThemeExtras(TrackDef def)
        {
            if (def == null || def.points == null || def.points.Length == 0) return;
            // themes that would otherwise fall back to the set pieces of their own built-in track (redwood: Redwood Run's arch / tree / log / trestle at fixed lap distances;
            // seaside: Santa Brisa's plaza, mission, clock tower, crossover, lighthouse) get an explicit "no landmarks" stub. jungle / night / minigolf default to empty sets already.
            if (def.theme == "redwood" && !def.extra.ContainsKey("redwood")) def.extra["redwood"] = new RedwoodDef { none = true };
            if (def.theme == "seaside" && !def.extra.ContainsKey("seaside")) def.extra["seaside"] = new SeasideDef { none = true };
            if (def.theme != "volcano" || def.terrain.extra.ContainsKey("volcano")) return;
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            foreach (var p in def.points) { x0 = Mathf.Min(x0, p.x); x1 = Mathf.Max(x1, p.x); z0 = Mathf.Min(z0, p.z); z1 = Mathf.Max(z1, p.z); }
            float hx = (x1 - x0) * 0.5f, hz = (z1 - z0) * 0.5f, m = Mathf.Min(hx, hz);
            def.terrain.extra["volcano"] = new VolcanoDef { cx = (x0 + x1) * 0.5f, cz = (z0 + z1) * 0.5f, R = Mathf.Clamp(Mathf.Max(hx, hz) * 1.6f, 220f, 420f), H = 100f, craterR = Mathf.Clamp(m * 0.25f, 12f, 34f), craterDepth = 18f };
        }

        // ------------------------------------------------------------------ writing
        /// <summary>Names of theme extras that format 1 cannot carry (they are dropped by ToJson / ToObject).</summary>
        public static List<string> Dropped(TrackDef def)
        {
            var l = new List<string>();
            foreach (var kv in def.extra)
            {
                if (kv.Key == "notes" || kv.Key == "path" || kv.Value is CityDef || kv.Value is PropsDef) continue;
                if ((kv.Value is RedwoodDef && ((RedwoodDef)kv.Value).none) || (kv.Value is SeasideDef && ((SeasideDef)kv.Value).none)) continue;      // the loader's "no landmarks" stubs
                l.Add(kv.Key);
            }
            foreach (var k in def.terrain.extra.Keys) if (k != "volcano" && k != "hills" && !l.Contains(k)) l.Add(k);
            return l;
        }

        public static Dictionary<string, object> ToObject(TrackDef def)
        {
            var o = new Dictionary<string, object>();
            o["format"] = FormatVersion; o["id"] = def.id; o["name"] = def.name; o["theme"] = def.theme; o["laps"] = def.laps; o["shoulder"] = def.shoulder;
            object notes; if (def.extra.TryGetValue("notes", out notes) && notes is string) o["notes"] = notes;
            var pts = new List<object>(); if (def.points != null) foreach (var p in def.points) pts.Add(new[] { p.x, p.y, p.z, p.w, p.bank }); o["points"] = pts;
            object po; var ps = def.extra.TryGetValue("path", out po) ? po as PathSpec : null;
            if (ps != null)
            {
                var cs = new List<object>();
                foreach (var c in ps.corners) cs.Add(new Dictionary<string, object> { { "x", c.x }, { "z", c.z }, { "r", c.r }, { "y", c.y }, { "w", c.w } });
                var pd = new Dictionary<string, object> { { "corners", cs } }; if (ps.bank != 0f) pd["bank"] = ps.bank; if (ps.startOffset != 0f) pd["startOffset"] = ps.startOffset;
                o["path"] = pd;
            }
            var secs = new List<object>();
            foreach (var s in def.sections)
            {
                var d = new Dictionary<string, object> { { "from", s.from }, { "to", s.to } };
                if (!string.IsNullOrEmpty(s.style)) d["style"] = s.style; if (s.shoulder.HasValue) d["shoulder"] = s.shoulder.Value; if (s.elevated) d["elevated"] = true;
                if (!string.IsNullOrEmpty(s.surface)) d["surface"] = s.surface; if (s.gap) d["gap"] = true; if (s.gap || s.respawnBack != 60f) d["respawnBack"] = s.respawnBack;
                secs.Add(d);
            }
            o["sections"] = secs;
            var pads = new List<object>(); foreach (var p in def.boostPads) pads.Add(new Dictionary<string, object> { { "s", p.s }, { "lat", p.lat }, { "len", p.len }, { "widthFrac", p.widthFrac } }); o["boostPads"] = pads;
            var ramps = new List<object>(); foreach (var r in def.ramps) ramps.Add(new Dictionary<string, object> { { "s", r.s }, { "lat", r.lat }, { "len", r.len }, { "widthFrac", r.widthFrac }, { "height", r.height } }); o["ramps"] = ramps;
            var coins = new List<object>();
            foreach (var c in def.coins)
            {
                var d = new Dictionary<string, object> { { "s", c.s }, { "lat", c.lat }, { "count", c.count }, { "spacing", c.spacing }, { "pattern", c.pattern ?? "line" }, { "amp", c.amp }, { "height", c.height } };
                coins.Add(d);
            }
            o["coins"] = coins;
            var boxes = new List<object>(); foreach (var b in def.itemBoxes) boxes.Add(new Dictionary<string, object> { { "s", b.s }, { "count", b.count }, { "spread", b.spread } }); o["itemBoxes"] = boxes;
            var hz = new List<object>();
            foreach (var h in def.hazards)
            {
                var d = new Dictionary<string, object> { { "type", h.type }, { "s", h.s }, { "lat", h.lat } };
                var nm = new Dictionary<string, object>(); foreach (var kv in h.num) nm[kv.Key] = kv.Value; if (nm.Count > 0) d["num"] = nm;
                var sm = new Dictionary<string, object>(); foreach (var kv in h.str) sm[kv.Key] = kv.Value; if (sm.Count > 0) d["str"] = sm;
                hz.Add(d);
            }
            o["hazards"] = hz;
            var T = def.terrain; var isl = T.island;
            var td = new Dictionary<string, object>();
            td["island"] = new Dictionary<string, object> { { "n", isl.n }, { "s", isl.s }, { "e", isl.e }, { "w", isl.w }, { "radius", isl.radius }, { "wobble", isl.wobble } };
            var bays = new List<object>(); foreach (var b in T.bays) bays.Add(new[] { b.cx, b.cz, b.r }); td["bays"] = bays;
            td["dunes"] = T.dunes; td["layered"] = T.layered;
            object vo; var vol = T.extra.TryGetValue("volcano", out vo) ? vo as VolcanoDef : null;
            if (vol != null) td["volcano"] = new Dictionary<string, object> { { "cx", vol.cx }, { "cz", vol.cz }, { "R", vol.R }, { "H", vol.H }, { "craterR", vol.craterR }, { "craterDepth", vol.craterDepth } };
            object ho; var hills = T.extra.TryGetValue("hills", out ho) ? ho as List<HillDef> : null;
            if (hills != null && hills.Count > 0) { var hl = new List<object>(); foreach (var h in hills) hl.Add(new Dictionary<string, object> { { "cx", h.cx }, { "cz", h.cz }, { "r", h.r }, { "h", h.h } }); td["hills"] = hl; }
            o["terrain"] = td;
            var S = def.scenery; var sd = new Dictionary<string, object> { { "density", S.density }, { "seed", S.seed }, { "signs", S.signs } };
            var kinds = new Dictionary<string, object>(); foreach (var kv in S.kinds) kinds[kv.Key] = kv.Value; sd["kinds"] = kinds;
            var pls = new List<object>();
            foreach (var p in S.placements)
            {
                var d = new Dictionary<string, object> { { "kind", p.kind } };
                if (p.hasAt) d["at"] = new[] { p.atX, p.atZ }; else { d["s"] = p.s; d["lat"] = p.lat; }
                d["scale"] = p.scale; d["rot"] = p.rot; pls.Add(d);
            }
            sd["placements"] = pls;
            var cz = new List<object>(); foreach (var c in S.clearZones) cz.Add(new[] { c.x, c.z, c.r }); sd["clearZones"] = cz;
            o["scenery"] = sd;
            object cyo; var city = def.extra.TryGetValue("city", out cyo) ? cyo as CityDef : null;
            if (city != null)
            {
                var cd = new Dictionary<string, object> { { "setback", city.setback } };
                var zs = new List<object>(); foreach (var z in city.zones) zs.Add(new Dictionary<string, object> { { "from", z.from }, { "to", z.to }, { "kind", z.kind }, { "left", z.left }, { "right", z.right } }); cd["zones"] = zs;
                if (city.crossStreets != null) { var cs = new List<object>(); foreach (var v in city.crossStreets) cs.Add(v); cd["crossStreets"] = cs; }
                cd["skyline"] = city.skyline; o["city"] = cd;
            }
            object pro; var props = def.extra.TryGetValue("props", out pro) ? pro as PropsDef : null;
            if (props != null) o["props"] = PropsToObject(props);
            var dropped = Dropped(def); if (dropped.Count > 0) o["dropped"] = dropped;
            return o;
        }

        /// <summary>The `props` block as a JSON tree (only non-default fields are written, so a re-read gives the same block).</summary>
        public static Dictionary<string, object> PropsToObject(PropsDef P)
        {
            var defs = new Dictionary<string, object>();
            foreach (var pd in P.defs)
            {
                var parts = new List<object>();
                foreach (var pt in pd.parts)
                {
                    var d = new Dictionary<string, object> { { "shape", pt.shape } };
                    if (pt.size != null) d["size"] = pt.size;
                    if (pt.at != null && (pt.at[0] != 0f || pt.at[1] != 0f || pt.at[2] != 0f)) d["at"] = pt.at;
                    if (pt.rot != 0f) d["rot"] = pt.rot; if (pt.tilt != 0f) d["tilt"] = pt.tilt;
                    d["color"] = pt.color;
                    if (pt.r.HasValue) d["r"] = pt.r.Value; if (pt.h.HasValue) d["h"] = pt.h.Value; if (pt.top.HasValue) d["top"] = pt.top.Value; if (pt.sides != 0) d["sides"] = pt.sides;
                    if (pt.style != null) d["style"] = pt.style;
                    if (pt.windows != null)
                    {
                        var w = new Dictionary<string, object> { { "cols", pt.windows.cols }, { "rows", pt.windows.rows }, { "color", pt.windows.color } };
                        if (pt.windows.lit != 0f) { w["lit"] = pt.windows.lit; w["litColor"] = pt.windows.litColor; }
                        if (pt.windows.faces != "all") w["faces"] = pt.windows.faces;
                        d["windows"] = w;
                    }
                    if (pt.emissive) d["emissive"] = true;
                    if (pt.stripes != null) d["stripes"] = new Dictionary<string, object> { { "color", pt.stripes.color }, { "count", pt.stripes.count }, { "axis", pt.stripes.axis } };
                    if (pt.text != null) d["text"] = pt.text; if (pt.ink != null) d["ink"] = pt.ink; if (pt.both) d["both"] = true;
                    if (pt.leg.HasValue) d["leg"] = pt.leg.Value; if (pt.beam.HasValue) d["beam"] = pt.beam.Value;
                    parts.Add(d);
                }
                defs[pd.name] = new Dictionary<string, object> { { "parts", parts } };
            }
            var place = new List<object>();
            foreach (var pl in P.place)
            {
                var d = new Dictionary<string, object> { { "def", pl.def } };
                if (pl.hasS) d["s"] = pl.s; if (pl.hasAt) d["at"] = new[] { pl.atX, pl.atZ };
                if (pl.hasRow) { d["from"] = pl.from; d["to"] = pl.to; d["step"] = pl.step; d["side"] = pl.side; }
                if (pl.lat.HasValue) d["lat"] = pl.lat.Value; if (pl.rot != 0f) d["rot"] = pl.rot; if (pl.scale != 1f) d["scale"] = pl.scale; if (pl.over) d["over"] = true;
                place.Add(d);
            }
            return new Dictionary<string, object> { { "defs", defs }, { "place", place } };
        }

        /// <summary>`props` pretty-printed: one line per def and per placement.</summary>
        static string PrettyProps(Dictionary<string, object> props)
        {
            var sb = new StringBuilder("{"); var defs = (Dictionary<string, object>)props["defs"]; var place = (List<object>)props["place"];
            sb.Append("\n    \"defs\": {"); bool first = true;
            foreach (var kv in defs) { sb.Append(first ? "\n      " : ",\n      "); first = false; sb.Append(MiniJson.Serialize(kv.Key)).Append(": ").Append(MiniJson.Serialize(kv.Value)); }
            sb.Append(defs.Count > 0 ? "\n    }" : "}").Append(",\n    \"place\": [");
            for (int i = 0; i < place.Count; i++) sb.Append(i == 0 ? "\n      " : ",\n      ").Append(MiniJson.Serialize(place[i]));
            return sb.Append(place.Count > 0 ? "\n    ]\n  }" : "]\n  }").ToString();
        }

        /// <summary>The track as JSON text. pretty: one entry per line (one control point per line), easy to read and to diff.</summary>
        public static string ToJson(TrackDef def, bool pretty = true)
        {
            var o = ToObject(def);
            if (!pretty) return MiniJson.Serialize(o, false);
            var sb = new StringBuilder("{"); bool first = true;
            foreach (var kv in o)
            {
                sb.Append(first ? "\n  " : ",\n  "); first = false;
                sb.Append(MiniJson.Serialize(kv.Key)).Append(": ");
                var list = kv.Value as List<object>; var dict = kv.Value as Dictionary<string, object>;
                if (list != null && list.Count > 0)
                {
                    sb.Append("[");
                    for (int i = 0; i < list.Count; i++) sb.Append(i == 0 ? "\n    " : ",\n    ").Append(MiniJson.Serialize(list[i]));
                    sb.Append("\n  ]");
                }
                else if (kv.Key == "props" && dict != null) sb.Append(PrettyProps(dict));
                else if (dict != null && dict.Count > 0)
                {
                    sb.Append("{"); bool f2 = true;
                    foreach (var kv2 in dict) { sb.Append(f2 ? "\n    " : ",\n    "); f2 = false; sb.Append(MiniJson.Serialize(kv2.Key)).Append(": ").Append(MiniJson.Serialize(kv2.Value)); }
                    sb.Append("\n  }");
                }
                else sb.Append(MiniJson.Serialize(kv.Value));
            }
            return sb.Append("\n}\n").ToString();
        }
    }
}
