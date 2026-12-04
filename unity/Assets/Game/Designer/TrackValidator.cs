// Track Designer: the validator. `TrackValidator.Validate(def, simulate)` checks a TrackDef (hand written, from JSON, or a built-in) and returns a
// TrackReport: stats (length, tightest corner, slope, widths, self-gap ...), the list of bends / straights (so features can be placed at the right
// `s`), and a list of issues, each with a stable `code` and a message that says what to change. Errors make the track unplayable / unfair and block
// loading; warnings are advice. All thresholds live in TrackRules and were calibrated on the 18 built-in tracks (all of them: zero errors).
//
//   structure : id_invalid name_invalid theme_unknown laps_range points_count point_invalid width_range bank_range y_range shoulder_range feature_limits
//   geometry  : lap_length corner_too_tight corner_tight kink slope_steep slope_high width_jump sample_step track_build_failed
//   proximity : self_overlap self_close crossing_not_layered crossing_not_deck
//   start     : start_grid start_short
//   features  : s_out_of_range itembox_on_gap itembox_near_gap itembox_on_ramp itembox_kerb itembox_wrong_level itembox_float itembox_in_hazard item_boxes_few
//               item_rows_few item_rows_close coin_outside_road coin_gap_high coin_wrong_level coin_in_hazard respawn_bad gap_no_ramp gap_runup
//               feature_in_corner feature_overlap feature_off_road few_pads few_coins section_range
//   theme     : style_unknown surface_unknown hazard_unknown hazard_theme scenery_kind_unknown placement_kind_unknown terrain_island road_on_water
//   city      : city_theme city_setback_range city_zone_kind city_zone_range city_cross_range city_cross_corner (warning) city_shoulder (warning)
//   props     : props_defs_limit props_parts_limit props_place_limit props_triangles props_name_invalid props_name_taken props_empty_def props_shape_unknown props_style_unknown props_part_invalid
//               props_color_invalid props_size_range props_def_too_big props_def_unknown props_place_invalid props_scale_range props_over_invalid props_arch_clearance prop_on_road
//               props_option_ignored (warning) props_text_char (warning) props_unused_def (warning) prop_far (warning) prop_overlap (warning) prop_in_water (warning)
//   simulation: ai_dnf ai_respawns ai_slow ai_timeout
//   loading   : json_too_large json_malformed json_type json_limits json_unknown_key missing_field format_version path_invalid path_radius_clamped (see TrackJson)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Designer
{
    public sealed class TrackIssue
    {
        public string severity;     // "error" | "warning"
        public string code, message;
        public float s = -1f;       // lap distance the issue is about (-1 = whole track)
    }

    public sealed class TrackCorner
    {
        public float from, to, radius, angleDeg;       // radius = typical radius of the bend (mean over its tightest part); minRadius = its single tightest point
        public float minRadius;
        public string dir;          // "left" | "right"
    }

    public sealed class TrackReport
    {
        public bool ok;                         // no errors
        public string id, name, theme; public int laps;
        public List<TrackIssue> issues = new List<TrackIssue>();
        public float length, minRadius, maxSlopePct, minWidth, maxWidth, minSelfGap;
        public List<TrackCorner> corners = new List<TrackCorner>();      // every bend tighter than 120 m radius; `to` may exceed `length` when the bend runs over the start line
        public List<float[]> straights = new List<float[]>();           // [from, to] of straights >= 40 m (to may exceed `length`: the straight runs over the start line)
        public bool simulated; public int aiFinished, aiRespawns; public float aiLapSeconds;
        /// <summary>Straight road behind / ahead of the start line (m): the 8-kart grid occupies the first ~25 m behind it.</summary>
        public float startBehind, startAhead;
        /// <summary>Every measured number (calibration table): keys like maxStep, minRadiusRaw, maxWidthRate, bankMax ...</summary>
        public Dictionary<string, float> stats = new Dictionary<string, float>();

        public int ErrorCount { get { int n = 0; foreach (var i in issues) if (i.severity == "error") n++; return n; } }
        public int WarningCount { get { int n = 0; foreach (var i in issues) if (i.severity == "warning") n++; return n; } }
        public bool Has(string code) { foreach (var i in issues) if (i.code == code) return true; return false; }
        public bool HasError(string code) { foreach (var i in issues) if (i.code == code && i.severity == "error") return true; return false; }

        static string N(float v, int d = 0) { return v.ToString("F" + d, CultureInfo.InvariantCulture); }

        /// <summary>Compact human / LLM readable report.</summary>
        public string ToText()
        {
            var sb = new StringBuilder();
            sb.Append("TRACK ").Append(id ?? "?").Append(" \"").Append(name ?? "").Append("\" (").Append(theme ?? "?").Append(", ").Append(laps).Append(" laps): ")
              .Append(ok ? "OK" : "NOT OK").Append(" - ").Append(ErrorCount).Append(" errors, ").Append(WarningCount).Append(" warnings\n");
            if (length > 0f)
            {
                sb.Append("lap ").Append(N(length)).Append(" m | min corner radius ").Append(N(minRadius)).Append(" m | max slope ").Append(N(maxSlopePct, 1)).Append(" % | road width ")
                  .Append(N(minWidth, 1)).Append("-").Append(N(maxWidth, 1)).Append(" m | min gap between separate parts of the lap ").Append(minSelfGap > 9000f ? "n/a" : N(minSelfGap) + " m").Append('\n');
                sb.Append("start/finish line: ").Append(N(startBehind)).Append(" m of straight behind it, ").Append(N(startAhead)).Append(" m ahead\n");
                sb.Append("corners (radius < 120 m; s from-to, direction, radius, turn):");
                if (corners.Count == 0) sb.Append(" none");
                foreach (var c in corners) sb.Append("\n  s ").Append(N(c.from)).Append("-").Append(N(c.to)).Append(' ').Append(c.dir).Append(" R").Append(N(c.radius)).Append(" ").Append(N(c.angleDeg)).Append(" deg");
                sb.Append("\nstraights (>= 40 m; s from-to):");
                if (straights.Count == 0) sb.Append(" none");
                foreach (var s in straights) sb.Append("\n  s ").Append(N(s[0])).Append("-").Append(N(s[1])).Append(" (").Append(N(s[1] - s[0])).Append(" m)");
                sb.Append('\n');
            }
            if (issues.Count > 0)
            {
                sb.Append("issues:\n");
                foreach (var i in issues) if (i.severity == "error") sb.Append("  ERROR [").Append(i.code).Append("] ").Append(i.s >= 0f ? "s=" + N(i.s) + " " : "").Append(i.message).Append('\n');
                foreach (var i in issues) if (i.severity != "error") sb.Append("  warning [").Append(i.code).Append("] ").Append(i.s >= 0f ? "s=" + N(i.s) + " " : "").Append(i.message).Append('\n');
            }
            if (simulated) sb.Append("AI check (Pro level, 8 karts): ").Append(aiFinished).Append("/8 finished, ").Append(aiRespawns).Append(" respawns, lap time about ").Append(N(aiLapSeconds, 1)).Append(" s")
                .Append(stats.ContainsKey("aiWallContactPct") ? ", touching a barrier " + N(stats["aiWallContactPct"], 1) + " % of the time (" + N(stats["aiWallHitsPerLap"], 1) + " hard hits per kart and lap)" : "").Append('\n');
            else if (ok) sb.Append("AI check: not run\n");
            return sb.ToString();
        }

        public Dictionary<string, object> ToObject()
        {
            var o = new Dictionary<string, object>();
            o["id"] = id; o["name"] = name; o["theme"] = theme; o["ok"] = ok; o["errors"] = ErrorCount; o["warnings"] = WarningCount;
            o["length"] = length; o["minRadius"] = minRadius; o["maxSlopePct"] = maxSlopePct; o["minWidth"] = minWidth; o["maxWidth"] = maxWidth; o["minSelfGap"] = minSelfGap;
            o["startBehind"] = startBehind; o["startAhead"] = startAhead;
            var iss = new List<object>();
            foreach (var i in issues) iss.Add(new Dictionary<string, object> { { "severity", i.severity }, { "code", i.code }, { "message", i.message }, { "s", i.s } });
            o["issues"] = iss;
            var cs = new List<object>();
            foreach (var c in corners) cs.Add(new Dictionary<string, object> { { "from", c.from }, { "to", c.to }, { "radius", c.radius }, { "minRadius", c.minRadius }, { "angleDeg", c.angleDeg }, { "dir", c.dir } });
            o["corners"] = cs;
            var ss = new List<object>(); foreach (var s in straights) ss.Add(new[] { s[0], s[1] }); o["straights"] = ss;
            o["simulated"] = simulated;
            if (simulated) { o["aiFinished"] = aiFinished; o["aiRespawns"] = aiRespawns; o["aiLapSeconds"] = aiLapSeconds; }
            var st = new Dictionary<string, object>(); foreach (var kv in stats) st[kv.Key] = kv.Value; o["stats"] = st;
            return o;
        }
    }

    /// <summary>The calibrated thresholds (see the table in the Track Designer notes). Public so tests and the design guide can quote them.</summary>
    public static class TrackRules
    {
        // structure
        public const int MinPoints = 6, MaxNameLength = 28, MinLaps = 1, MaxLaps = 5;
        public const float MinWidth = 10f, MaxWidth = 24f, MaxBank = 20f, MinY = -10f, MaxY = 80f, MaxShoulder = 20f;
        // lap
        public const float LapMin = 500f, LapMax = 2200f, LapWarnMin = 700f, LapWarnMax = 1400f;
        // curvature
        public const float RadiusError = 9f, RadiusWarn = 12f, RadiusAdvice = 20f, KinkRadius = 7f;
        // slope (percent) / width
        public const float SlopeError = 35f, SlopeWarn = 16f, WidthRateError = 0.45f;
        // self proximity (gap = distance between road corridors, metres)
        public const float SelfSeparation = 60f, SelfGapError = 0f, SelfGapWarn = 8f, BridgeClearance = 4.5f;
        // start grid: needs this much straight (R > 150 m) behind / ahead of the line
        public const float StartRadius = 40f, StartBehindError = 8f, StartBehindWarn = 30f, StartAheadError = 12f, StartAheadWarn = 30f;
        // feature counts
        public const int MaxPads = 40, MaxRamps = 20, MaxCoinGroups = 60, MaxItemRows = 16, MaxSections = 30, MaxHazards = 12, MaxCoinCount = 40, MaxItemCount = 8;
        public const float RowGapWarn = 40f; public const int WetSamplesWarn = 20;
        // simulation
        public const int SimLaps = 2, AiRespawnLimit = 4; public const float AiMinAvgSpeed = 16f, SimWallSeconds = 30f;
    }

    public static class TrackValidator
    {
        const int Cap = 4;      // identical codes listed per report (the rest are counted)
        static string N(float v, int d = 0) { return v.ToString("F" + d, CultureInfo.InvariantCulture); }

        sealed class Acc
        {
            public readonly TrackReport rep; readonly Dictionary<string, int> counts = new Dictionary<string, int>(); readonly Dictionary<string, string> sev = new Dictionary<string, string>();
            public bool fatal;
            public Acc(TrackReport r) { rep = r; }
            public void Add(string severity, string code, string msg, float s = -1f)
            {
                int c; counts.TryGetValue(code, out c); counts[code] = c + 1; sev[code] = severity;
                if (c < Cap) rep.issues.Add(new TrackIssue { severity = severity, code = code, message = msg, s = s });
            }
            public void Error(string code, string msg, float s = -1f) { Add("error", code, msg, s); }
            public void Warn(string code, string msg, float s = -1f) { Add("warning", code, msg, s); }
            public void Finish()
            {
                foreach (var kv in counts) if (kv.Value > Cap) rep.issues.Add(new TrackIssue { severity = sev[kv.Key], code = kv.Key, message = "... and " + (kv.Value - Cap) + " more of the same kind (" + kv.Key + ")" });
                rep.ok = rep.ErrorCount == 0;
            }
        }

        /// <summary>Parse a track JSON file and validate it: loader findings and validator findings in one report. `def` is null when the file was unusable.</summary>
        public static TrackReport ValidateJson(string json, bool simulate, out TrackDef def)
        {
            var load = new List<TrackIssue>(); def = TrackJson.Read(json, load);
            TrackReport rep;
            if (def == null) { rep = new TrackReport(); rep.issues.AddRange(load); rep.ok = false; return rep; }
            rep = Validate(def, simulate);
            rep.issues.InsertRange(0, load); rep.ok = rep.ErrorCount == 0;
            return rep;
        }

        public static TrackReport Validate(TrackDef def, bool simulate = true)
        {
            var rep = new TrackReport(); var acc = new Acc(rep);
            if (def == null) { acc.Error("missing_field", "no track"); acc.Finish(); return rep; }
            rep.id = def.id; rep.name = def.name; rep.theme = def.theme; rep.laps = def.laps;
            Track t = null;
            try
            {
                Structure(def, acc);
                if (!acc.fatal)
                {
                    try { t = new Track(def); }
                    catch (Exception e) { acc.Error("track_build_failed", "the track could not be built from this data (" + e.GetType().Name + ": " + e.Message + "); check the control points and feature numbers"); }
                }
                if (t != null)
                {
                    Geometry(t, def, rep, acc); SelfProximity(t, def, rep, acc); Start(t, rep, acc);
                    Features(t, def, rep, acc); ThemeChecks(t, def, rep, acc); CityChecks(t, def, rep, acc); PropChecks(t, def, rep, acc); TerrainChecks(t, def, rep, acc);
                    if (simulate && acc.rep.ErrorCount == 0) Simulate(t, rep, acc);
                }
            }
            catch (Exception e) { acc.Error("validator_exception", "the validator hit an unexpected problem (" + e.GetType().Name + ": " + e.Message + ")"); }
            acc.Finish();
            return rep;
        }

        // ------------------------------------------------------------------ structure
        static bool IdOk(string id)
        {
            if (id == null || id.Length < 3 || id.Length > 32) return false;
            if (id[0] < 'a' || id[0] > 'z') return false;
            foreach (char c in id) if (!((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }

        static bool Fin(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }

        static void Structure(TrackDef d, Acc a)
        {
            if (!IdOk(d.id)) a.Error("id_invalid", "id \"" + d.id + "\" is not valid: use 3-32 characters, lowercase letters, digits and _, starting with a letter (like palm_loop)");
            if (string.IsNullOrWhiteSpace(d.name) || d.name.Length > TrackRules.MaxNameLength) a.Error("name_invalid", "name must be 1-" + TrackRules.MaxNameLength + " characters");
            if (!Themes.Has(d.theme)) a.Error("theme_unknown", "theme \"" + d.theme + "\" does not exist; use beach, jungle, night, volcano, ice, reef, seaside, redwood, minigolf or city");
            if (d.laps < TrackRules.MinLaps || d.laps > TrackRules.MaxLaps) a.Error("laps_range", "laps must be " + TrackRules.MinLaps + "-" + TrackRules.MaxLaps + " (got " + d.laps + ")");
            if (!Fin(d.shoulder) || d.shoulder < 0f || d.shoulder > TrackRules.MaxShoulder) a.Error("shoulder_range", "shoulder must be 0-" + TrackRules.MaxShoulder + " m (got " + d.shoulder + ")");
            var p = d.points;
            if (p == null || p.Length < TrackRules.MinPoints) { a.Error("points_count", "the track needs at least " + TrackRules.MinPoints + " control points (got " + (p == null ? 0 : p.Length) + ")"); a.fatal = true; return; }
            if (p.Length > TrackJson.MaxPoints) { a.Error("points_count", "the track has " + p.Length + " control points; the limit is " + TrackJson.MaxPoints); a.fatal = true; return; }
            for (int i = 0; i < p.Length; i++)
            {
                var c = p[i];
                if (!Fin(c.x) || !Fin(c.y) || !Fin(c.z) || !Fin(c.w) || !Fin(c.bank) || Mathf.Abs(c.x) > TrackJson.MaxCoord || Mathf.Abs(c.z) > TrackJson.MaxCoord)
                { a.Error("point_invalid", "control point " + i + " has a missing / non-finite / out-of-range number (coordinates must be within +-" + TrackJson.MaxCoord + ")"); a.fatal = true; return; }
                if (c.w < TrackRules.MinWidth || c.w > TrackRules.MaxWidth) a.Error("width_range", "control point " + i + " has road width " + N(c.w, 1) + " m; use " + TrackRules.MinWidth + "-" + TrackRules.MaxWidth + " m");
                if (Mathf.Abs(c.bank) > TrackRules.MaxBank) a.Error("bank_range", "control point " + i + " has bank " + N(c.bank, 1) + " deg; keep |bank| <= " + TrackRules.MaxBank);
                if (c.y < TrackRules.MinY || c.y > TrackRules.MaxY) a.Error("y_range", "control point " + i + " has height y=" + N(c.y, 1) + "; keep y between " + TrackRules.MinY + " and " + TrackRules.MaxY);
            }
            if (d.sections.Count > TrackRules.MaxSections) { a.Error("feature_limits", "too many sections (" + d.sections.Count + ", max " + TrackRules.MaxSections + ")"); a.fatal = true; }
            if (d.boostPads.Count > TrackRules.MaxPads) { a.Error("feature_limits", "too many boost pads (" + d.boostPads.Count + ", max " + TrackRules.MaxPads + ")"); a.fatal = true; }
            if (d.ramps.Count > TrackRules.MaxRamps) { a.Error("feature_limits", "too many ramps (" + d.ramps.Count + ", max " + TrackRules.MaxRamps + ")"); a.fatal = true; }
            if (d.coins.Count > TrackRules.MaxCoinGroups) { a.Error("feature_limits", "too many coin groups (" + d.coins.Count + ", max " + TrackRules.MaxCoinGroups + ")"); a.fatal = true; }
            if (d.itemBoxes.Count > TrackRules.MaxItemRows) { a.Error("feature_limits", "too many item box rows (" + d.itemBoxes.Count + ", max " + TrackRules.MaxItemRows + ")"); a.fatal = true; }
            if (d.hazards.Count > TrackRules.MaxHazards) { a.Error("feature_limits", "too many hazards (" + d.hazards.Count + ", max " + TrackRules.MaxHazards + ")"); a.fatal = true; }
            foreach (var c in d.coins)
            {
                if (c.count < 1 || c.count > TrackRules.MaxCoinCount) { a.Error("feature_limits", "a coin group has count " + c.count + "; use 1-" + TrackRules.MaxCoinCount); a.fatal = true; }
                if (!Fin(c.spacing) || c.spacing < 0.5f || c.spacing > 30f) { a.Error("feature_limits", "a coin group has spacing " + c.spacing + "; use 0.5-30 m"); a.fatal = true; }
            }
            foreach (var b in d.itemBoxes) if (b.count < 1 || b.count > TrackRules.MaxItemCount) { a.Error("feature_limits", "an item box row has count " + b.count + "; use 1-" + TrackRules.MaxItemCount); a.fatal = true; }
            var fl = new List<float>();
            foreach (var s in d.sections) { fl.Add(s.from); fl.Add(s.to); fl.Add(s.respawnBack); if (s.shoulder.HasValue) fl.Add(s.shoulder.Value); }
            foreach (var x in d.boostPads) { fl.Add(x.s); fl.Add(x.lat); fl.Add(x.len); fl.Add(x.widthFrac); }
            foreach (var x in d.ramps) { fl.Add(x.s); fl.Add(x.lat); fl.Add(x.len); fl.Add(x.widthFrac); fl.Add(x.height); }
            foreach (var x in d.coins) { fl.Add(x.s); fl.Add(x.lat); fl.Add(x.amp); fl.Add(x.height); }
            foreach (var x in d.itemBoxes) { fl.Add(x.s); fl.Add(x.spread); }
            foreach (var x in d.hazards) { fl.Add(x.s); fl.Add(x.lat); }
            foreach (var f in fl) if (!Fin(f) || Mathf.Abs(f) > 1e5f) { a.Error("point_invalid", "a feature has a non-finite or absurd number (" + f + ")"); a.fatal = true; break; }
        }

        // ------------------------------------------------------------------ geometry
        sealed class Run { public int from, to; public float peak; public int sign; }

        static List<Run> Runs(Track t, Func<int, bool> inside, int minLen, bool bySign)
        {
            int N = t.N; var res = new List<Run>(); int s0 = -1;
            for (int i = 0; i < N; i++) if (!inside(i)) { s0 = i; break; }
            if (s0 < 0) { res.Add(new Run { from = 0, to = N - 1, sign = 1 }); return res; }
            Run cur = null;
            for (int k = 1; k <= N; k++)
            {
                int i = (s0 + k) % N; bool ins = inside(i); int sg = t.curv[i] >= 0f ? 1 : -1;
                if (ins && cur != null && bySign && sg != cur.sign) { res.Add(cur); cur = null; }
                if (ins) { if (cur == null) cur = new Run { from = i, to = i, sign = sg }; else cur.to = i; float c = Mathf.Abs(t.curv[i]); if (c > cur.peak) cur.peak = c; }
                else if (cur != null) { res.Add(cur); cur = null; }
            }
            if (cur != null) res.Add(cur);
            if (bySign)         // the two tails of one bend (curvature dips just below the threshold where an arc meets its straights) belong to it: join same-direction runs <= 12 m apart
                for (int k = res.Count - 1; k > 0; k--)
                {
                    var p = res[k - 1]; var q = res[k];
                    if (p.sign == q.sign && ((q.from - p.to - 1 + t.N) % t.N) * t.ds <= 12f) { p.to = q.to; p.peak = Mathf.Max(p.peak, q.peak); res.RemoveAt(k); }
                }
            res.RemoveAll(r => ((r.to - r.from + t.N) % t.N) + 1 < minLen);
            return res;
        }

        static float Span(Track t, Run r) { return (((r.to - r.from + t.N) % t.N) + 1) * t.ds; }

        static void Geometry(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            int N = t.N; float ds = t.ds; rep.length = t.length;
            rep.stats["n"] = N; rep.stats["ds"] = ds;
            if (t.length < TrackRules.LapMin || t.length > TrackRules.LapMax) a.Error("lap_length", "the lap is " + N0(t.length) + " m long; it must be " + TrackRules.LapMin + "-" + TrackRules.LapMax + " m (aim for 800-1300 m)");
            else if (t.length < TrackRules.LapWarnMin || t.length > TrackRules.LapWarnMax) a.Warn("lap_length", "the lap is " + N0(t.length) + " m long; 700-1400 m plays best");
            // curvature (the smoothed curvature the AI uses) and the tightest spots
            float kmax = 1e-4f; int kAt = 0; float turn = 0f;
            for (int i = 0; i < N; i++) { float k = Mathf.Abs(t.curv[i]); if (k > kmax) { kmax = k; kAt = i; } turn += t.curv[i] * ds; }
            rep.minRadius = 1f / kmax; rep.stats["minRadiusAt"] = kAt * ds; rep.stats["netTurns"] = turn / (2f * Mathf.PI);
            float rawMax = 1e-4f; int rawAt = 0;
            for (int i = 0; i < N; i++)
            {
                float h = Mathf.Abs(MathX.WrapAngle(t.heading[(i + 2) % N] - t.heading[(i - 2 + N) % N])) / (4f * ds);
                if (h > rawMax) { rawMax = h; rawAt = i; }
            }
            rep.stats["minRadiusRaw"] = 1f / rawMax; rep.stats["minRadiusRawAt"] = rawAt * ds;
            // bends and straights
            float cThr = 1f / 120f;
            foreach (var r in Runs(t, i => Mathf.Abs(t.curv[i]) > cThr, 3, true))
            {
                float len = Span(t, r); float ang = 0f, core = 0f; int nc = 0, cnt = ((r.to - r.from + N) % N) + 1;
                for (int k = 0, i = r.from; k < cnt; k++, i = (i + 1) % N) { float cv = Mathf.Abs(t.curv[i]); ang += cv * ds; if (cv >= 0.8f * r.peak) { core += cv; nc++; } }
                rep.corners.Add(new TrackCorner { from = r.from * ds, to = r.from * ds + len, radius = nc > 0 ? nc / core : 1f / r.peak, minRadius = 1f / r.peak, angleDeg = ang * Mathf.Rad2Deg, dir = r.sign > 0 ? "left" : "right" });
            }
            rep.corners.Sort((x, y) => x.from.CompareTo(y.from));
            foreach (var r in Runs(t, i => Mathf.Abs(t.curv[i]) < 1f / 300f, 3, false))
            {
                float len = Span(t, r); if (len >= 40f) rep.straights.Add(new[] { r.from * ds, r.from * ds + len });
            }
            rep.straights.Sort((x, y) => x[0].CompareTo(y[0]));
            foreach (var c in rep.corners)
            {
                float s = t.WrapS(c.from);
                if (c.minRadius < TrackRules.RadiusError) a.Error("corner_too_tight", "corner at s=" + N0(c.from) + "-" + N0(c.to) + " has radius " + N0(c.minRadius) + " m; keep fillet radii >= " + N0(TrackRules.RadiusAdvice) + " m or widen the polygon around it", s);
                else if (c.minRadius < TrackRules.RadiusWarn) a.Warn("corner_tight", "corner at s=" + N0(c.from) + "-" + N0(c.to) + " has radius " + N0(c.minRadius) + " m; hairpins this tight are hard to drive (aim for >= " + N0(TrackRules.RadiusAdvice) + " m)", s);
            }
            if (rep.minRadius < TrackRules.RadiusError && !rep.HasError("corner_too_tight")) a.Error("corner_too_tight", "the road bends with radius " + N0(rep.minRadius) + " m near s=" + N0(kAt * ds) + "; keep radii >= " + N0(TrackRules.RadiusAdvice) + " m", kAt * ds);
            if (1f / rawMax < TrackRules.KinkRadius) a.Error("kink", "sharp kink near s=" + N0(rawAt * ds) + " (the road turns about " + N0(Mathf.Rad2Deg * rawMax * 4f * ds) + " deg within 6 m): control points are too close together or unevenly spaced there; space them 25-45 m apart and avoid sudden jogs", rawAt * ds);
            // slope
            float slMax = 0f; int slAt = 0;
            for (int i = 0; i < N; i++)
            {
                int j = (i + 2) % N, k = (i - 2 + N) % N; float h = Mathf.Sqrt(Sq(t.px[j] - t.px[k]) + Sq(t.pz[j] - t.pz[k])); if (h < 1e-3f) continue;
                float sl = Mathf.Abs(t.py[j] - t.py[k]) / h * 100f; if (sl > slMax) { slMax = sl; slAt = i; }
            }
            rep.maxSlopePct = slMax; rep.stats["maxSlopeAt"] = slAt * ds;
            if (slMax > TrackRules.SlopeError) a.Error("slope_steep", "the road climbs/descends " + N0(slMax) + " % near s=" + N0(slAt * ds) + "; keep slopes under " + N0(TrackRules.SlopeWarn) + " % (spread the height change over a longer distance)", slAt * ds);
            else if (slMax > TrackRules.SlopeWarn) a.Warn("slope_high", "the road climbs/descends " + N0(slMax) + " % near s=" + N0(slAt * ds) + "; steep for kart racing (aim for under " + N0(TrackRules.SlopeWarn) + " %)", slAt * ds);
            // width
            float wMin = 1e9f, wMax = 0f, wRate = 0f; int wAt = 0;
            for (int i = 0; i < N; i++)
            {
                float w = t.hw[i] * 2f; wMin = Mathf.Min(wMin, w); wMax = Mathf.Max(wMax, w);
                int j = (i + 4) % N; float rr = Mathf.Abs(t.hw[j] - t.hw[i]) * 2f / (4f * ds); if (rr > wRate) { wRate = rr; wAt = i; }
            }
            rep.minWidth = wMin; rep.maxWidth = wMax; rep.stats["maxWidthRate"] = wRate;
            if (wRate > TrackRules.WidthRateError) a.Error("width_jump", "the road width changes abruptly near s=" + N0(wAt * ds) + " (" + Fm(wRate, 2) + " m per m); change width gradually over 40+ m", wAt * ds);
            float maxStep = 0f; for (int i = 0; i < N; i++) { int j = (i + 1) % N; maxStep = Mathf.Max(maxStep, new Vector3(t.px[j] - t.px[i], t.py[j] - t.py[i], t.pz[j] - t.pz[i]).magnitude); }
            rep.stats["maxStep"] = maxStep;
            if (maxStep > 2.2f) a.Error("sample_step", "the road samples are " + Fm(maxStep, 2) + " m apart (a spline kink); smooth the control points");
            float bMin = 0f, bMax = 0f, yMin = 1e9f, yMax = -1e9f;
            foreach (var p in d.points) { bMin = Mathf.Min(bMin, p.bank); bMax = Mathf.Max(bMax, p.bank); yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y); }
            rep.stats["bankMin"] = bMin; rep.stats["bankMax"] = bMax; rep.stats["yMin"] = yMin; rep.stats["yMax"] = yMax;
        }

        static float Sq(float v) { return v * v; }
        static string N0(float v) { return v.ToString("F0", CultureInfo.InvariantCulture); }
        static string Fm(float v, int d) { return v.ToString("F" + d, CultureInfo.InvariantCulture); }

        // ------------------------------------------------------------------ self proximity (separate parts of the lap that come close)
        static void SelfProximity(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            int N = t.N; float ds = t.ds; float maxCorr = 0f; for (int i = 0; i < N; i++) maxCorr = Mathf.Max(maxCorr, t.corr[i]);
            float reach = 2f * maxCorr + 60f; float reach2 = reach * reach;
            int minSep = Mathf.CeilToInt(TrackRules.SelfSeparation / ds), flank = Mathf.CeilToInt(45f / ds);
            // every pair of far-apart samples whose corridors (road + shoulders) come within SelfGapWarn of each other: i, j, gap, dy
            var cand = new List<float[]>(); var centres = new List<int[]>();
            for (int i = 0; i < N; i++)
                for (int j = i + minSep; j < N; j++)
                {
                    if (N - (j - i) < minSep) continue;
                    float dx = t.px[i] - t.px[j], dz = t.pz[i] - t.pz[j], d2 = dx * dx + dz * dz; if (d2 > reach2) continue;
                    float dist = Mathf.Sqrt(d2), gap = dist - t.corr[i] - t.corr[j]; if (gap > 60f) continue;
                    float dy = Mathf.Abs(t.py[i] - t.py[j]);
                    cand.Add(new[] { i, j, gap, dy, dist }); if (dy >= TrackRules.BridgeClearance && gap <= TrackRules.SelfGapWarn) centres.Add(new[] { i, j });
                }
            float best = 1e9f; int bi = -1, bj = -1; var crossed = new HashSet<long>(); float crossDy = 0f;
            foreach (var c in cand)
            {
                int i = (int)c[0], j = (int)c[1]; float gap = c[2], dy = c[3];
                if (dy >= TrackRules.BridgeClearance)
                {
                    if (gap > TrackRules.SelfGapWarn) continue;
                    long key = (long)(i * ds / 40f) * 1000L + (long)(j * ds / 40f); if (!crossed.Add(key)) continue;
                    int up = t.py[i] > t.py[j] ? i : j, lo = up == i ? j : i; crossDy = Mathf.Max(crossDy, dy);
                    if (!d.terrain.layered) a.Error("crossing_not_layered", "the road crosses over itself at s=" + N0(up * ds) + " (over s=" + N0(lo * ds) + "): set terrain.layered to true so the terrain follows the lower road", up * ds);
                    else if (t.pierW[up] < 0.5f && !IsDeck(t, d, up * ds)) a.Error("crossing_not_deck", "the road at s=" + N0(up * ds) + " passes over s=" + N0(lo * ds) + " but is not a bridge: add a section covering it with elevated:true (or a deck style of the theme)", up * ds);
                    continue;
                }
                bool onApproach = false;       // the ramps of a bridge: close in plan, but part of a crossing that is high enough
                foreach (var ce in centres)
                    if ((CircDist(i, ce[0], N) <= flank && CircDist(j, ce[1], N) <= flank) || (CircDist(i, ce[1], N) <= flank && CircDist(j, ce[0], N) <= flank)) { onApproach = true; break; }
                if (onApproach) continue;
                if (gap < best) { best = gap; bi = i; bj = j; }
                if (gap > TrackRules.SelfGapWarn) continue;
                if (gap < TrackRules.SelfGapError) a.Error("self_overlap", "the road overlaps itself: s=" + N0(i * ds) + " and s=" + N0(j * ds) + " are only " + N0(c[4]) + " m apart (centre to centre); keep separate parts of the lap at least " + N0(2f * maxCorr + TrackRules.SelfGapWarn) + " m apart, or make a proper bridge (terrain.layered + an elevated section, 5+ m higher than the road below)", i * ds);
                else a.Warn("self_close", "s=" + N0(i * ds) + " and s=" + N0(j * ds) + " run close to each other (" + N0(gap) + " m between their shoulders); karts may cut across, aim for >= " + N0(TrackRules.SelfGapWarn) + " m", i * ds);
            }
            rep.minSelfGap = bi < 0 ? 9999f : best; rep.stats["crossings"] = crossed.Count; rep.stats["crossDy"] = crossDy;
            if (bi >= 0) { rep.stats["selfGapAtI"] = bi * ds; rep.stats["selfGapAtJ"] = bj * ds; }
        }

        static int CircDist(int a, int b, int n) { int d = Math.Abs(a - b); return Math.Min(d, n - d); }

        static bool IsDeck(Track t, TrackDef d, float s)
        {
            var theme = Themes.Get(t.themeId); float w = t.WrapS(s);
            foreach (var sec in d.sections)
            {
                if (w < sec.from || w > sec.to) continue;
                if (sec.elevated || sec.style == "pier") return true;
                RoadStyle rs; if (!string.IsNullOrEmpty(sec.style) && theme.road != null && theme.road.styles.TryGetValue(sec.style, out rs) && rs.deck) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ start grid
        static void Start(Track t, TrackReport rep, Acc a)
        {
            int N = t.N; float ds = t.ds; int max = Mathf.Min(N / 2, Mathf.CeilToInt(300f / ds));
            foreach (float radius in new[] { 40f, 60f, 100f, 150f })
            {
                float thr = 1f / radius;
                int back = 0; while (back < max && Mathf.Abs(t.curv[(N - back) % N]) <= thr) back++;
                int ahead = 0; while (ahead < max && Mathf.Abs(t.curv[ahead % N]) <= thr) ahead++;
                rep.stats["startBehindR" + (int)radius] = back * ds; rep.stats["startAheadR" + (int)radius] = ahead * ds;
                if (radius == TrackRules.StartRadius) { rep.startBehind = back * ds; rep.startAhead = ahead * ds; }
            }
            rep.stats["startWidth"] = t.hw[0] * 2f;
            if (rep.startBehind < TrackRules.StartBehindError) a.Error("start_grid", "only " + N0(rep.startBehind) + " m of road without a bend (radius < " + N0(TrackRules.StartRadius) + " m) behind the start line; the 8-kart grid sits up to 25 m behind the line (aim for 60+ m of straight): make the road before the line straight (for a path: make the edge into corners[0] longer)", 0f);
            else if (rep.startBehind < TrackRules.StartBehindWarn) a.Warn("start_short", "only " + N0(rep.startBehind) + " m of unbent road behind the start line; " + N0(TrackRules.StartBehindWarn) + "+ m is more comfortable", 0f);
            if (rep.startAhead < TrackRules.StartAheadError) a.Error("start_grid", "only " + N0(rep.startAhead) + " m of road without a bend (radius < " + N0(TrackRules.StartRadius) + " m) ahead of the start line; the first corner comes too soon (aim for 50+ m of straight)", 0f);
            else if (rep.startAhead < TrackRules.StartAheadWarn) a.Warn("start_short", "only " + N0(rep.startAhead) + " m of unbent road ahead of the start line; the first corner comes quickly (aim for 50+ m)", 0f);
        }

        // ------------------------------------------------------------------ features (the rules of Tests/EditMode/QaTrackTests.StaticTrackChecks + more)
        static void Features(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            float L = t.length; var q = new QueryResult();
            var circles = new List<Vector3>(); foreach (var h in t.hazards) circles.Add(new Vector3(h.pos.x, h.pos.z, h.def.Num("radius", 2.6f)));
            Func<float, float, float, bool> inHazard = (x, z, pad) => { foreach (var c in circles) if (Mathf.Sqrt((c.x - x) * (c.x - x) + (c.y - z) * (c.y - z)) < c.z + pad) return true; return false; };
            Func<float, float, bool> nearGap = (s, m) => { foreach (var g in t.gaps) if (t.DeltaS(s, g.from) > -m && t.DeltaS(s, g.to) < m) return true; return false; };
            Func<float, float, bool> onRamp = (s, lat) => { foreach (var r in t.ramps) { float dd = t.DeltaS(s, r.s0); if (dd >= -1.5f && dd <= r.len + 1.5f && lat >= r.l0 - 1f && lat <= r.l1 + 1f) return true; } return false; };

            // ranges of s
            for (int i = 0; i < d.boostPads.Count; i++) CheckS(a, "boost pad", d.boostPads[i].s, d.boostPads[i].s + d.boostPads[i].len, L);
            for (int i = 0; i < d.ramps.Count; i++) CheckS(a, "ramp", d.ramps[i].s, d.ramps[i].s + d.ramps[i].len, L);
            for (int i = 0; i < d.coins.Count; i++) CheckS(a, "coin group", d.coins[i].s, d.coins[i].s + (d.coins[i].count - 1) * d.coins[i].spacing, L);
            for (int i = 0; i < d.itemBoxes.Count; i++) CheckS(a, "item box row", d.itemBoxes[i].s, d.itemBoxes[i].s, L);
            for (int i = 0; i < d.hazards.Count; i++) CheckS(a, "hazard", d.hazards[i].s, d.hazards[i].s, L);
            for (int i = 0; i < d.sections.Count; i++)
            {
                var s = d.sections[i];
                if (!(s.from < s.to) || s.from < 0f || s.to > L + 1f) a.Error("section_range", "section " + i + " (" + N0(s.from) + "-" + N0(s.to) + ") must have from < to and lie within 0-" + N0(L) + " (the lap length)");
                if (s.respawnBack < 0f || s.respawnBack > 300f) a.Warn("section_range", "section " + i + " respawnBack " + N0(s.respawnBack) + " m is unusual (10-150 m)");
            }
            // item boxes
            foreach (var b in t.itemBoxes)
            {
                t.Query(b.pos, -1, q); var fr = t.FrameAt(b.s); string at = "item box at s=" + N0(b.s) + " lat=" + N(b.lat, 1);
                if (q.gap) a.Error("itembox_on_gap", at + " is over a gap", b.s);
                if (nearGap(b.s, 14f)) a.Error("itembox_near_gap", at + " is within 14 m of a gap", b.s);
                if (onRamp(b.s, b.lat)) a.Error("itembox_on_ramp", at + " is on a ramp; move the row at least 12 m away from every ramp", b.s);
                if (Mathf.Abs(b.lat) > fr.hw - 1.4f) a.Error("itembox_kerb", at + " is too near the kerb (road half-width " + N(fr.hw, 1) + " m); lower `spread`", b.s);
                if (Mathf.Abs(t.DeltaS(q.s, b.s)) > 2.5f) a.Error("itembox_wrong_level", at + " maps to s=" + N0(q.s) + " (it overlaps another part of the road)", b.s);
                if (Mathf.Abs(b.pos.y - q.roadHeight - 1.2f) > 0.35f) a.Error("itembox_float", at + " floats or sinks (y=" + N(b.pos.y, 2) + ", road " + N(q.roadHeight, 2) + ")", b.s);
                if (inHazard(b.pos.x, b.pos.z, 1.5f)) a.Error("itembox_in_hazard", at + " is inside a hazard circle", b.s);
            }
            if (t.itemBoxes.Count <= 6) a.Error("item_boxes_few", "the track has only " + t.itemBoxes.Count + " item boxes; it needs more than 6 (4 rows of 4 is typical)");
            var rows = new List<float>(); foreach (var r in d.itemBoxes) rows.Add(t.WrapS(r.s)); rows.Sort();
            if (rows.Count < 3) a.Warn("item_rows_few", "only " + rows.Count + " item box rows; use at least 3, spread around the lap (4 is typical)");
            float minRow = 1e9f; for (int i = 0; i < rows.Count; i++) { float g = i + 1 < rows.Count ? rows[i + 1] - rows[i] : rows[0] + L - rows[i]; if (rows.Count > 1) minRow = Mathf.Min(minRow, g); }
            rep.stats["minRowGap"] = rows.Count > 1 ? minRow : 0f; rep.stats["itemBoxes"] = t.itemBoxes.Count; rep.stats["itemRows"] = rows.Count;
            if (rows.Count > 1 && minRow < TrackRules.RowGapWarn) a.Warn("item_rows_close", "two item box rows are only " + N0(minRow) + " m apart; spread them out (>= " + N0(TrackRules.RowGapWarn) + " m)");
            // coins
            foreach (var c in t.coins)
            {
                t.Query(c.pos, -1, q); var fr = t.FrameAt(c.s); string at = "coin at s=" + N0(c.s) + " lat=" + N(c.lat, 1);
                if (Mathf.Abs(c.lat) > fr.hw) a.Error("coin_outside_road", at + " is outside the road (half-width " + N(fr.hw, 1) + " m); lower `lat` or `amp`", c.s);
                if (q.gap) { if (c.pos.y - q.roadHeight > 9f) a.Error("coin_gap_high", at + " is over a gap, too high to reach", c.s); }
                else if (Mathf.Abs(t.DeltaS(q.s, c.s)) > 2.5f) a.Error("coin_wrong_level", at + " maps to s=" + N0(q.s) + " (it overlaps another part of the road)", c.s);
                if (inHazard(c.pos.x, c.pos.z, 0.5f)) a.Error("coin_in_hazard", at + " is inside a hazard circle", c.s);
            }
            // respawn sanity (every 4 m, 3 lateral positions)
            int bad = 0;
            for (float s = 0; s < L; s += 4f)
                foreach (float f in new[] { -0.4f, 0f, 0.4f })
                {
                    float rs = t.RespawnS(s - 2f); var fr = t.FrameAt(rs); var pl = t.PlacementAt(rs, f * fr.hw); t.Query(pl.pos, -1, q);
                    string why = q.gap ? "gap" : q.surface == Surf.Ramp ? "ramp" : Mathf.Abs(t.DeltaS(q.s, rs)) > 3f ? "wrong level (maps to " + N0(q.s) + ")" : Mathf.Abs(pl.pos.y - q.roadHeight) > 0.3f ? "height" : null;
                    if (why != null) { bad++; a.Error("respawn_bad", "a kart respawning at s=" + N0(rs) + " lat=" + N((f * fr.hw), 1) + " would land on a " + why, rs); }
                }
            rep.stats["badRespawns"] = bad;
            // gaps need a ramp with run-up
            foreach (var g in t.gaps)
                foreach (float s in new[] { g.from + 1f, (g.from + g.to) / 2f, g.to - 1f })
                {
                    float rs = t.GapRespawn(s); var pl = t.PlacementAt(rs - 2f, 0f); t.Query(pl.pos, -1, q);
                    if (q.gap || q.surface == Surf.Ramp) { a.Error("gap_no_ramp", "the respawn point for the gap at s=" + N0(g.from) + "-" + N0(g.to) + " (s=" + N0(rs) + ") lies on a " + q.surface + "; set respawnBack so it is on plain road", g.from); continue; }
                    TrackRamp ramp = null; foreach (var r in t.ramps) { float dd = t.DeltaS(r.s0, rs); if (dd > 0f && dd < 120f) { ramp = r; break; } }
                    if (ramp == null) a.Error("gap_no_ramp", "the gap at s=" + N0(g.from) + "-" + N0(g.to) + " has no ramp within 120 m after its respawn point (s=" + N0(rs) + "): add a ramp ~40-60 m before the gap so karts can jump it", g.from);
                    else if (t.DeltaS(ramp.s0, rs) < 35f) a.Error("gap_runup", "the ramp before the gap at s=" + N0(g.from) + " is only " + N0(t.DeltaS(ramp.s0, rs)) + " m after the respawn point; karts need >= 35 m of run-up (raise respawnBack or move the ramp)", g.from);
                }
            // pads / ramps: not inside tight corners, not overlapping each other, inside the road
            var feats = new List<float[]>();   // s0, len, l0, l1, kind(0 pad, 1 ramp)
            foreach (var p in t.pads) feats.Add(new[] { p.s0, p.len, p.l0, p.l1, 0f });
            foreach (var r in t.ramps) feats.Add(new[] { r.s0, r.len, r.l0, r.l1, 1f });
            for (int i = 0; i < feats.Count; i++)
            {
                var f = feats[i]; string nm = f[4] > 0.5f ? "ramp" : "boost pad"; var fr = t.FrameAt(f[0] + f[1] * 0.5f);
                if (f[2] < -fr.hw - 0.5f || f[3] > fr.hw + 0.5f) a.Warn("feature_off_road", nm + " at s=" + N0(f[0]) + " sticks out of the road (width " + N(fr.hw * 2f, 1) + " m); lower `lat` or `widthFrac`", f[0]);
                foreach (var c in rep.corners) if (c.minRadius < (f[4] > 0.5f ? 40f : 15f) && t.DeltaS(f[0] + f[1] * 0.5f, (c.from + c.to) * 0.5f) < (c.to - c.from) * 0.5f + 2f && t.DeltaS(f[0] + f[1] * 0.5f, (c.from + c.to) * 0.5f) > -((c.to - c.from) * 0.5f + 2f))
                    a.Warn("feature_in_corner", nm + " at s=" + N0(f[0]) + " is inside the tight corner s=" + N0(c.from) + "-" + N0(c.to) + " (R " + N0(c.radius) + " m); put it on a straight", f[0]);
                for (int j = i + 1; j < feats.Count; j++)
                {
                    var g = feats[j]; float dd = Mathf.Abs(t.DeltaS(f[0] + f[1] * 0.5f, g[0] + g[1] * 0.5f));
                    if (dd < (f[1] + g[1]) * 0.5f + 2f && f[2] < g[3] && g[2] < f[3]) a.Warn("feature_overlap", "a " + nm + " at s=" + N0(f[0]) + " overlaps a " + (g[4] > 0.5f ? "ramp" : "boost pad") + " at s=" + N0(g[0]), f[0]);
                }
            }
            rep.stats["pads"] = t.pads.Count; rep.stats["ramps"] = t.ramps.Count; rep.stats["coinGroups"] = d.coins.Count; rep.stats["gaps"] = t.gaps.Count; rep.stats["hazards"] = t.hazards.Count;
            if (t.pads.Count < 2) a.Warn("few_pads", "only " + t.pads.Count + " boost pads; 3-6 make a lap more fun");
            if (d.coins.Count < 3) a.Warn("few_coins", "only " + d.coins.Count + " coin groups; 5-8 make a lap more fun");
        }

        static void CheckS(Acc a, string what, float s0, float s1, float L)
        {
            if (s0 < 0f || s0 >= L || s1 < 0f || s1 >= L + 1f) a.Error("s_out_of_range", what + " at s=" + N0(s0) + (s1 != s0 ? "-" + N0(s1) : "") + " is outside the lap (0 to " + N0(L) + " m); s counts metres along the lap from the start line", s0 >= 0f && s0 < L ? s0 : -1f);
        }

        // ------------------------------------------------------------------ theme tables
        static readonly Dictionary<string, string[]> HazardThemes = new Dictionary<string, string[]>
        {
            { "lava_burst", new[] { "volcano" } }, { "penguin_cross", new[] { "ice", "seaside" } }, { "cannon_shot", new[] { "reef", "beach" } },
        };

        static void ThemeChecks(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            if (!Themes.Has(d.theme)) return;
            var theme = Themes.Get(d.theme);
            for (int i = 0; i < d.sections.Count; i++)
            {
                var s = d.sections[i];
                if (!string.IsNullOrEmpty(s.style) && !theme.road.styles.ContainsKey(s.style))
                    a.Warn("style_unknown", "section " + i + " style \"" + s.style + "\" does not exist in the " + d.theme + " theme (it will use the plain road); known styles: " + (theme.road.styles.Count == 0 ? "none" : string.Join(", ", new List<string>(theme.road.styles.Keys).ToArray())));
                if (!string.IsNullOrEmpty(s.surface) && s.surface != "ice" && s.surface != "shallow") a.Error("surface_unknown", "section " + i + " surface \"" + s.surface + "\" is unknown; use \"ice\" or \"shallow\" (or leave it out)");
            }
            foreach (var h in d.hazards)
            {
                if (h.type == null || !Hazards.Has(h.type)) { a.Error("hazard_unknown", "hazard type \"" + h.type + "\" is unknown; use lava_burst, penguin_cross or cannon_shot", h.s); continue; }
                string[] ok; if (HazardThemes.TryGetValue(h.type, out ok) && Array.IndexOf(ok, d.theme) < 0) a.Warn("hazard_theme", h.type + " at s=" + N0(h.s) + " is made for the " + string.Join("/", ok) + " theme; it will look out of place on " + d.theme, h.s);
            }
            var kinds = new HashSet<string>(); foreach (var r in theme.props) kinds.Add(r.kind);
            foreach (var k in d.scenery.kinds.Keys) if (!kinds.Contains(k)) a.Warn("scenery_kind_unknown", "scenery kind \"" + k + "\" is not used by the " + d.theme + " theme (ignored); known kinds: " + string.Join(", ", new List<string>(kinds).ToArray()));
            foreach (var p in d.scenery.placements) if (p.kind != null && !theme.builders.ContainsKey(p.kind)) a.Warn("placement_kind_unknown", "placement kind \"" + p.kind + "\" does not exist in the " + d.theme + " theme (skipped); known kinds: " + string.Join(", ", new List<string>(theme.builders.Keys).ToArray()));
            var isl = d.terrain.island;
            if (isl.n < 0f || isl.s < 0f || isl.e < 0f || isl.w < 0f || isl.radius < 0f || isl.n > 1500f || isl.s > 1500f || isl.e > 1500f || isl.w > 1500f) a.Warn("terrain_island", "terrain.island margins should be 0-1500 m");
        }

        /// <summary>The `city` block (CityDef) and the street-circuit shoulder. A cross street inside a tight bend is only skipped by the theme, hence a warning.</summary>
        static void CityChecks(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            var cd = TrackExtra.Get<CityDef>(d.extra, "city"); float L = t.length;
            if (d.theme == "city" && d.shoulder > 2.5f) a.Warn("city_shoulder", "shoulder " + Fm(d.shoulder, 1) + " m puts the barriers " + Fm(d.shoulder, 1) + " m beyond the road edge; a street circuit has them at the edge: use shoulder 1 (0.9-1.5)");
            if (cd == null) return;
            if (d.theme != "city") { a.Warn("city_theme", "the city block only acts in the city theme (ignored on " + d.theme + ")"); return; }
            if (!Fin(cd.setback) || cd.setback < CityDef.MinSetback || cd.setback > CityDef.MaxSetback) a.Error("city_setback_range", "city.setback " + Fm(cd.setback, 1) + " m is out of range; use " + N0(CityDef.MinSetback) + "-" + N0(CityDef.MaxSetback) + " m (metres from the barrier to the building fronts)");
            for (int i = 0; i < cd.zones.Count; i++)
            {
                var z = cd.zones[i];
                if (z.kind == null || Array.IndexOf(CityDef.Kinds, z.kind) < 0) a.Error("city_zone_kind", "city.zones[" + i + "] kind \"" + z.kind + "\" is unknown; use " + string.Join(", ", CityDef.Kinds));
                if (!Fin(z.from) || !Fin(z.to) || !(z.from < z.to) || z.from < 0f || z.to > L + 1f) a.Error("city_zone_range", "city.zones[" + i + "] (" + N0(z.from) + "-" + N0(z.to) + ") must have from < to and lie within 0-" + N0(L) + " (the lap length)", z.from >= 0f && z.from < L ? z.from : -1f);
            }
            if (cd.crossStreets != null)
                foreach (float s in cd.crossStreets)
                {
                    if (!Fin(s) || s < 0f || s >= L) { a.Error("city_cross_range", "city.crossStreets value " + N0(s) + " is outside the lap (0 to " + N0(L) + " m)"); continue; }
                    float k = CityTheme.CurvMax(t, s, 12f);
                    if (k > 1f / 60f) a.Warn("city_cross_corner", "the cross street at s=" + N0(s) + " lies in a bend (radius " + N0(1f / k) + " m) and is skipped; put cross streets on straights (radius 60+ m within 12 m of s)", s);
                }
        }

        // ------------------------------------------------------------------ data-defined props (the `props` block)
        static bool NameOk(string n)
        {
            if (n == null || n.Length < 2 || n.Length > 32 || n[0] < 'a' || n[0] > 'z') return false;
            foreach (char c in n) if (!((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_')) return false;
            return true;
        }
        static bool ColorOk(string c) { int h; return PropGeo.ParseHex(c, out h); }
        static string Dim(float v) { return v.ToString("0.##", CultureInfo.InvariantCulture); }

        static void PropChecks(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            var P = TrackProps.Of(d); if (P == null) return;
            var theme = Themes.Has(d.theme) ? Themes.Get(d.theme) : null; float L = t.length;
            var kinds = new HashSet<string>(); if (theme != null) { foreach (var k in theme.builders.Keys) kinds.Add(k); foreach (var r in theme.props) kinds.Add(r.kind); }
            if (P.defs.Count > PropsDef.MaxDefs) a.Error("props_defs_limit", "props.defs has " + P.defs.Count + " defs; the limit is " + PropsDef.MaxDefs + ". Merge similar props or drop the least important ones");
            var good = new HashSet<string>(); var tris = new Dictionary<string, int>(); var names = new List<string>();
            foreach (var pd in P.defs)
            {
                string pre = "props.defs." + pd.name; bool ok = true; names.Add(pd.name);
                if (!NameOk(pd.name)) { a.Error("props_name_invalid", pre + ": the def name must match ^[a-z][a-zA-Z0-9_]{1,31}$ (lowercase first letter, then letters, digits or _; 2-32 characters; like timingTower)"); ok = false; }
                else if (kinds.Contains(pd.name)) { a.Error("props_name_taken", pre + ": \"" + pd.name + "\" is already a scenery kind of the " + d.theme + " theme; pick another name (for example " + pd.name + "2) or use the theme's own kind in scenery.placements"); ok = false; }
                if (pd.parts.Count == 0) { a.Error("props_empty_def", pre + ": the def has no parts; give it 1-" + PropsDef.MaxParts + " parts"); ok = false; }
                if (pd.parts.Count > PropsDef.MaxParts) { a.Error("props_parts_limit", pre + ": " + pd.parts.Count + " parts; the limit is " + PropsDef.MaxParts + ". Merge parts (one wide box instead of a row of boxes) or split the def in two"); ok = false; }
                for (int i = 0; i < pd.parts.Count && i < PropsDef.MaxParts + 1; i++) if (!PropPartChecks(pd.parts[i], pre + ".parts[" + i + "]", a)) ok = false;
                Vector3 lo, hi;
                if (ok && PropGeo.DefBounds(pd, out lo, out hi))
                {
                    float w = hi.x - lo.x, dp = hi.z - lo.z, h = hi.y - lo.y;
                    if (w > PropsDef.MaxWidth || dp > PropsDef.MaxWidth || h > PropsDef.MaxHeight) { a.Error("props_def_too_big", pre + ": the def measures " + Dim(w) + " x " + Dim(h) + " x " + Dim(dp) + " m (width x height x depth); the limit is " + Dim(PropsDef.MaxWidth) + " m wide and " + Dim(PropsDef.MaxHeight) + " m tall. Scale it down or move parts closer together"); ok = false; }
                }
                if (ok) { good.Add(pd.name); tris[pd.name] = PropGeo.Tris(pd); }
            }
            // placements
            long instances = 0, triangles = 0; var used = new HashSet<string>(); var valid = new List<int>();
            for (int i = 0; i < P.place.Count; i++)
            {
                var pl = P.place[i]; string pre = "props.place[" + i + "]"; bool ok = true;
                var def = P.Def(pl.def);
                if (def == null) { a.Error("props_def_unknown", pre + ": def \"" + pl.def + "\" is not defined in props.defs; defined: " + (names.Count == 0 ? "none" : string.Join(", ", names.ToArray()))); continue; }
                used.Add(pl.def);
                int modes = (pl.hasS ? 1 : 0) + (pl.hasAt ? 1 : 0) + (pl.hasRow ? 1 : 0);
                if (modes != 1) { a.Error("props_place_invalid", pre + ": give exactly one of s (with lat), at [x, z], or a row (from, to, step); this one has " + modes); ok = false; }
                if (!Fin(pl.scale) || pl.scale < PropsDef.MinScale || pl.scale > PropsDef.MaxScale) { a.Error("props_scale_range", pre + ": scale " + Dim(pl.scale) + " is out of range; use " + Dim(PropsDef.MinScale) + "-" + Dim(PropsDef.MaxScale)); ok = false; }
                if (!Fin(pl.rot) || (pl.lat.HasValue && !Fin(pl.lat.Value))) { a.Error("props_place_invalid", pre + ": rot / lat must be finite numbers"); ok = false; }
                long n = 1;
                if (pl.hasS) { if (!Fin(pl.s)) ok = false; else CheckS(a, pre, pl.s, pl.s, L); }
                if (pl.hasAt && (!Fin(pl.atX) || !Fin(pl.atZ) || Mathf.Abs(pl.atX) > TrackJson.MaxCoord || Mathf.Abs(pl.atZ) > TrackJson.MaxCoord)) { a.Error("props_place_invalid", pre + ": at must be finite and within +-" + TrackJson.MaxCoord); ok = false; }
                if (pl.hasRow)
                {
                    if (pl.side != "left" && pl.side != "right" && pl.side != "both") { a.Error("props_place_invalid", pre + ": side \"" + pl.side + "\" is unknown; use left, right or both"); ok = false; }
                    if (!Fin(pl.from) || !Fin(pl.to) || !Fin(pl.step) || pl.step < 1f || pl.to < pl.from) { a.Error("props_place_invalid", pre + ": a row needs from <= to and step >= 1 m (got " + Dim(pl.from) + " to " + Dim(pl.to) + " every " + Dim(pl.step) + ")"); ok = false; }
                    else { CheckS(a, pre + " row", pl.from, pl.to, L); n = (long)TrackProps.RowCount(pl) * TrackProps.RowSides(pl); }
                }
                if (pl.over)
                {
                    PropPart arch = null; foreach (var pt in def.parts) if (pt.shape == "arch") { arch = pt; break; }
                    if (!pl.hasS) { a.Error("props_over_invalid", pre + ": over needs a single placement by s (not at, not a row)"); ok = false; }
                    else if (arch == null) { a.Error("props_over_invalid", pre + ": only an arch may span the road; def \"" + pl.def + "\" has no arch part. Use an arch (a gate: two legs and a lintel) or drop over"); ok = false; }
                    else
                    {
                        float w, h, dd; float leg, beam; bool any = false; float clear = 1e9f;
                        foreach (var pt in def.parts) if (pt.shape == "arch" && PropGeo.Extents(pt, out w, out h, out dd)) { PropGeo.ArchDims(pt, w, h, out leg, out beam); clear = Mathf.Min(clear, (pt.at[1] + h - beam) * pl.scale); any = true; }
                        if (any && clear < PropsDef.OverClear) { a.Error("props_arch_clearance", pre + ": the arch's clear height over the road is " + Dim(clear) + " m; karts jump, so it must be at least " + Dim(PropsDef.OverClear) + " m (raise the arch's h, shrink its beam, or raise scale)"); ok = false; }
                    }
                }
                instances += n; int tr; if (tris.TryGetValue(pl.def, out tr)) triangles += (long)tr * n;
                if (ok && good.Contains(pl.def)) valid.Add(i);
            }
            foreach (var n2 in good) if (!used.Contains(n2)) a.Warn("props_unused_def", "props.defs." + n2 + ": the def is never placed (add it to props.place or delete it)");
            if (instances > PropsDef.MaxInstances) a.Error("props_place_limit", "props.place expands to " + instances + " placed props (rows count one per step and side); the limit is " + PropsDef.MaxInstances + ". Use a larger step, one side, or a shorter row");
            if (triangles > PropsDef.MaxTriangles) a.Error("props_triangles", "the props add up to about " + triangles + " triangles (estimated from their parts: box 12, cylinder 4 per side, sphere 160, window 2, text 30 per letter); the limit is " + PropsDef.MaxTriangles + ". Use fewer parts, fewer windows or fewer placements");
            rep.stats["propInstances"] = instances; rep.stats["propTriangles"] = triangles;
            if (instances > PropsDef.MaxInstances || valid.Count == 0) return;

            // footprints against the whole lap
            var sub = new PropsDef(); sub.defs = P.defs; foreach (int i in valid) sub.place.Add(P.place[i]);
            var inst = TrackProps.Instances(t, sub, PropsDef.MaxInstances + 1);
            TerrainField field = null; if (theme != null && theme.water != null) { try { field = TerrainField.Create(t, theme); } catch (Exception) { field = null; } }
            for (int k = 0; k < inst.Count; k++)
            {
                var o = inst[k]; int pi = P.place.IndexOf(o.place); string what = "props.place[" + pi + "] (def " + o.def.name + (float.IsNaN(o.s) ? "" : ", s=" + N0(o.s)) + ")";
                foreach (var b in o.pieces)
                {
                    float atS; float c = TrackProps.Clearance(t, b, out atS);
                    if (c < PropsDef.RoadMargin)
                    {
                        a.Error("prop_on_road", what + " stands on the drivable road: its footprint is " + (c < 0f ? "inside the corridor by " + Dim(-c) : "only " + Dim(c) + " from the corridor edge") + " m near s=" + N0(atS) + " (the road plus its shoulder; any part of the lap counts, not only the placement's own s). Move it outward: raise lat" + (o.over ? ", or widen the arch so its legs stand outside the corridor" : " or shrink the prop") + " (keep at least " + Dim(PropsDef.RoadMargin) + " m clear)", atS);
                        break;
                    }
                }
                if (TrackProps.RoadDistance(t, o.x, o.z) > PropsDef.FarDistance) a.Warn("prop_far", what + " is more than " + N0(PropsDef.FarDistance) + " m from the road, so it is invisible from the track; move it closer or delete it", float.IsNaN(o.s) ? -1f : o.s);
                if (field != null && field.Sdf(o.x, o.z) < 0f) a.Warn("prop_in_water", what + " stands in the sea (this theme has water there); move it onto land", float.IsNaN(o.s) ? -1f : o.s);
            }
            for (int i = 0; i < inst.Count; i++)
                for (int j = i + 1; j < inst.Count; j++)
                {
                    bool hit = false; foreach (var b1 in inst[i].pieces) { foreach (var b2 in inst[j].pieces) if (b1.Overlaps(b2, 0f)) { hit = true; break; } if (hit) break; }
                    if (hit) a.Warn("prop_overlap", "props.place[" + P.place.IndexOf(inst[i].place) + "] (def " + inst[i].def.name + ") and props.place[" + P.place.IndexOf(inst[j].place) + "] (def " + inst[j].def.name + ") overlap on the ground; move one or use a larger step", float.IsNaN(inst[i].s) ? -1f : inst[i].s);
                }
        }

        /// <summary>One part: shape, numbers, colours and options. False when the part cannot be built (errors were added).</summary>
        static bool PropPartChecks(PropPart p, string pre, Acc a)
        {
            bool ok = true; string shape = p.shape;
            if (Array.IndexOf(PropPart.Shapes, shape) < 0) { a.Error("props_shape_unknown", pre + ": shape \"" + shape + "\" is unknown; use " + string.Join(", ", PropPart.Shapes)); return false; }
            Action<string, float, float> dim = (what, v, min) =>
            {
                if (!Fin(v) || v < min || v > PropsDef.MaxDim) { a.Error("props_size_range", pre + ": " + what + " " + Dim(v) + " is out of range; every part dimension must be " + Dim(min) + "-" + Dim(PropsDef.MaxDim) + " m"); ok = false; }
            };
            switch (shape)
            {
                case "cylinder":
                    if (!p.r.HasValue || !p.h.HasValue) { a.Error("props_part_invalid", pre + ": a cylinder needs r (radius) and h (height); optional top (top radius, 0 = cone) and sides"); return false; }
                    dim("diameter 2r", 2f * p.r.Value, PropsDef.MinDim); dim("h", p.h.Value, PropsDef.MinDim);
                    if (p.top.HasValue && (!Fin(p.top.Value) || p.top.Value < 0f || p.top.Value * 2f > PropsDef.MaxDim)) { a.Error("props_size_range", pre + ": top (the top radius) must be 0-" + Dim(PropsDef.MaxDim / 2f) + " m"); ok = false; }
                    if (p.sides != 0 && (p.sides < 3 || p.sides > 24)) { a.Error("props_part_invalid", pre + ": sides must be 3-24 (or left out for 12)"); ok = false; }
                    break;
                case "sphere":
                    if (p.r.HasValue) dim("diameter 2r", 2f * p.r.Value, PropsDef.MinDim);
                    else if (p.size != null && p.size.Length == 3) for (int i = 0; i < 3; i++) dim("size[" + i + "]", p.size[i], PropsDef.MinDim);
                    else { a.Error("props_part_invalid", pre + ": a sphere needs r (radius), or size [w, h, d] for an ellipsoid"); return false; }
                    break;
                case "sign":
                    if (p.size == null || p.size.Length < 2) { a.Error("props_part_invalid", pre + ": a sign needs size [w, h] (optionally [w, h, thickness])"); return false; }
                    for (int i = 0; i < p.size.Length; i++) dim("size[" + i + "]", p.size[i], PropsDef.MinDim);
                    break;
                default:
                    if (p.size == null || p.size.Length != 3) { a.Error("props_part_invalid", pre + ": a " + shape + " needs size [w, h, d] (x, y, z extents in metres)"); return false; }
                    for (int i = 0; i < 3; i++) dim("size[" + i + "]", p.size[i], PropsDef.MinDim);
                    break;
            }
            if (p.at == null || p.at.Length != 3 || !Fin(p.at[0]) || !Fin(p.at[1]) || !Fin(p.at[2]) || Mathf.Abs(p.at[0]) > 1000f || Mathf.Abs(p.at[1]) > 1000f || Mathf.Abs(p.at[2]) > 1000f) { a.Error("props_size_range", pre + ": at must be [x, y, z] within +-1000 m"); ok = false; }
            if (!Fin(p.rot) || !Fin(p.tilt)) { a.Error("props_part_invalid", pre + ": rot / tilt must be finite numbers (degrees)"); ok = false; }
            if (!ColorOk(p.color)) { a.Error("props_color_invalid", pre + ": color \"" + p.color + "\" is not a colour; write it as #rrggbb (like #f4f1e8)"); ok = false; }
            if (shape == "roof" && Array.IndexOf(PropPart.RoofStyles, p.style) < 0) { a.Error("props_style_unknown", pre + ": roof style \"" + p.style + "\" is unknown; use " + string.Join(", ", PropPart.RoofStyles)); ok = false; }
            if (shape != "roof" && p.style != null) a.Warn("props_option_ignored", pre + ": style only applies to a roof (ignored on a " + shape + ")");
            if (p.windows != null)
            {
                var w = p.windows;
                if (shape != "box") a.Warn("props_option_ignored", pre + ": windows only apply to a box (ignored on a " + shape + ")");
                if (w.cols < 1 || w.rows < 1 || w.cols > 32 || w.rows > 32) { a.Error("props_part_invalid", pre + ".windows: cols and rows must be 1-32"); ok = false; }
                if (!ColorOk(w.color) || !ColorOk(w.litColor)) { a.Error("props_color_invalid", pre + ".windows: color / litColor must be #rrggbb"); ok = false; }
                if (!Fin(w.lit) || w.lit < 0f || w.lit > 1f) { a.Error("props_part_invalid", pre + ".windows: lit must be 0-1 (the share of windows that glow)"); ok = false; }
                if (w.faces != "all" && w.faces != "front" && w.faces != "frontback") { a.Error("props_part_invalid", pre + ".windows: faces must be all, front or frontback"); ok = false; }
            }
            if (p.stripes != null)
            {
                var st = p.stripes;
                if (shape != "box" && shape != "cylinder") a.Warn("props_option_ignored", pre + ": stripes only apply to a box or cylinder (ignored on a " + shape + ")");
                if (!ColorOk(st.color)) { a.Error("props_color_invalid", pre + ".stripes: color must be #rrggbb"); ok = false; }
                if (st.count < 2 || st.count > 64) { a.Error("props_part_invalid", pre + ".stripes: count must be 2-64"); ok = false; }
                if (st.axis != "x" && st.axis != "y" && st.axis != "z") { a.Error("props_part_invalid", pre + ".stripes: axis must be x, y or z"); ok = false; }
                else if (shape == "cylinder" && st.axis != "y") a.Warn("props_option_ignored", pre + ".stripes: a cylinder only stripes along y (axis ignored)");
            }
            if (p.ink != null && !ColorOk(p.ink)) { a.Error("props_color_invalid", pre + ": ink \"" + p.ink + "\" is not a colour; write it as #rrggbb"); ok = false; }
            if (p.text != null)
            {
                if (shape != "sign" && shape != "arch") a.Warn("props_option_ignored", pre + ": text only applies to a sign or an arch (ignored on a " + shape + ")");
                else
                {
                    var lines = p.text.Split('\n');
                    if (lines.Length > PropGeo.MaxTextLines) { a.Error("props_part_invalid", pre + ": text has " + lines.Length + " lines; the limit is " + PropGeo.MaxTextLines); ok = false; }
                    foreach (var ln in lines) if (ln.Length > PropGeo.MaxTextLen) { a.Error("props_part_invalid", pre + ": a text line has " + ln.Length + " characters; the limit is " + PropGeo.MaxTextLen); ok = false; break; }
                    foreach (char c in p.text) if (c != '\n' && c != ' ' && !((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '!' || c == '-' || c == '.' || c == '?')) { a.Warn("props_text_char", pre + ": text character '" + c + "' has no glyph in the pixel font (it stays blank); use A-Z, 0-9, ! - . ?"); break; }
                }
            }
            else if (p.both || p.ink != null) a.Warn("props_option_ignored", pre + ": ink / both need a text");
            if (shape == "arch" && p.size != null && p.size.Length == 3)
            {
                float leg, beam; PropGeo.ArchDims(p, p.size[0], p.size[1], out leg, out beam);
                if ((p.leg.HasValue && (p.leg.Value * 2.2f > p.size[0] || p.leg.Value < 0.05f)) || (p.beam.HasValue && (p.beam.Value >= p.size[1] || p.beam.Value < 0.05f))) { a.Error("props_part_invalid", pre + ": an arch needs leg < w / 2 and beam < h (leg " + Dim(leg) + ", beam " + Dim(beam) + " would result)"); ok = false; }
            }
            else if (shape != "arch" && (p.leg.HasValue || p.beam.HasValue)) a.Warn("props_option_ignored", pre + ": leg / beam only apply to an arch");
            return ok;
        }

        static void TerrainChecks(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            if (!Themes.Has(d.theme) || Themes.Get(d.theme).water == null) return;          // no sea in this theme: the road cannot be on water
            int wet = 0, first = -1; float minSd = 1e9f;
            try
            {
                var field = TerrainField.Create(t, Themes.Get(d.theme));
                for (int i = 0; i < t.N; i += 3)
                {
                    if (t.pierW[i] > 0.5f || t.gapFlag[i] != 0 || t.SurfaceAt(i * t.ds) == "shallow" || IsDeck(t, d, i * t.ds)) continue;
                    float sd = field.Sdf(t.px[i], t.pz[i]); minSd = Mathf.Min(minSd, sd);
                    if (sd < 0f) { wet++; if (first < 0) first = i; }
                }
            }
            catch (Exception) { return; }
            rep.stats["wetSamples"] = wet; rep.stats["minSdf"] = minSd > 1e8f ? 0f : minSd;
            if (wet > TrackRules.WetSamplesWarn) a.Warn("road_on_water", wet + " road samples (first at s=" + N0(first * t.ds) + ") lie in the sea or a bay; the road would drive on water. Move the track inland, shrink the bays, or make that stretch an elevated section (pier / deck)", first * t.ds);
        }

        // ------------------------------------------------------------------ simulation: 8 AI karts at the Pro level, fixed seed, no items
        static void Simulate(Track t, TrackReport rep, Acc a)
        {
            var factory = Race.ItemSystemFactory; Race race = null; int respawns = 0, wallHits = 0, wallN = 0, wallOn = 0;
            try
            {
                Race.ItemSystemFactory = null;
                string diff = Tiers.Key(Tiers.Pro, 0.5f);
                race = new Race(new RaceOptions { track = t, racers = Roster.AllAi(diff, 11), laps = TrackRules.SimLaps, difficulty = diff, seed = 11, items = false });
            }
            catch (Exception e) { a.Error("ai_dnf", "the AI race could not be started (" + e.GetType().Name + ": " + e.Message + ")"); return; }
            finally { Race.ItemSystemFactory = factory; }
            try
            {
                race.cameraTarget = null;       // silent
                foreach (var k in race.karts) { k.events.On("respawn", e => { respawns++; }); k.events.On("wall", e => { wallHits++; }); }
                race.cdRemaining = 0.001f;
                float cap = 60f + TrackRules.SimLaps * t.length / 12f, tm = 0f; var sw = System.Diagnostics.Stopwatch.StartNew(); bool timeout = false;
                while (tm < cap)
                {
                    for (int q = 0; q < 4; q++) { race.Simulate(0.25f); foreach (var k in race.karts) if (!k.finished) { wallN++; if (k.wallTime > 0f) wallOn++; } }       // (same fixed steps as one Simulate(1))
                    tm += 1f; bool all = true; foreach (var r in race.racers) if (!r.finished) { all = false; break; }
                    if (all) break;
                    if (sw.Elapsed.TotalSeconds > TrackRules.SimWallSeconds) { timeout = true; break; }
                }
                int fin = 0; float sum = 0f; int nl = 0; float worstS = 0f; string stuck = null;
                foreach (var r in race.racers)
                {
                    if (r.finished) { fin++; if (r.lapTimes.Count > 1) { sum += r.lapTimes[r.lapTimes.Count - 1]; nl++; } else if (r.lapTimes.Count == 1) { sum += r.lapTimes[0]; nl++; } }
                    else if (stuck == null) { stuck = r.name + " was at s=" + N0(r.s) + " on lap " + r.lap; worstS = r.s; }
                }
                rep.simulated = true; rep.aiFinished = fin; rep.aiRespawns = respawns; rep.aiLapSeconds = nl > 0 ? sum / nl : 0f; rep.stats["simSeconds"] = tm;
                rep.stats["aiWallHitsPerLap"] = wallHits / (float)(race.racers.Count * TrackRules.SimLaps);       // barrier contacts harder than 2.5 m/s, per kart and lap
                rep.stats["aiWallContactPct"] = wallN > 0 ? 100f * wallOn / wallN : 0f;                         // share of racing time a kart touches a barrier (sampled every 0.25 s)
                if (timeout) a.Warn("ai_timeout", "the AI simulation was stopped after " + TrackRules.SimWallSeconds + " s of real time");
                if (fin < race.racers.Count) a.Error("ai_dnf", (race.racers.Count - fin) + " of " + race.racers.Count + " AI karts did not finish " + TrackRules.SimLaps + " laps in " + N0(tm) + " s (" + stuck + "); the track probably has a wall-like corner, an impossible jump or a dead end for the AI - widen/soften the corner near s=" + N0(worstS), worstS);
                if (respawns > TrackRules.AiRespawnLimit) a.Error("ai_respawns", "the AI karts fell off / respawned " + respawns + " times in " + TrackRules.SimLaps + " laps (limit " + TrackRules.AiRespawnLimit + "); check gaps, ramps, narrow or banked corners and sections with water");
                if (fin > 0 && rep.aiLapSeconds > 1f && t.length / rep.aiLapSeconds < TrackRules.AiMinAvgSpeed) a.Warn("ai_slow", "the AI needs " + N(rep.aiLapSeconds, 1) + " s per lap (average " + N(t.length / rep.aiLapSeconds, 1) + " m/s): the track is slow or twisty, laps will drag");
            }
            finally { race.Dispose(); }
        }
    }
}
