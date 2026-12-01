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
            if (simulated) sb.Append("AI check (Pro level, 8 karts): ").Append(aiFinished).Append("/8 finished, ").Append(aiRespawns).Append(" respawns, lap time about ").Append(N(aiLapSeconds, 1)).Append(" s\n");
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
                    Features(t, def, rep, acc); ThemeChecks(t, def, rep, acc); TerrainChecks(t, def, rep, acc);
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
            if (!Themes.Has(d.theme)) a.Error("theme_unknown", "theme \"" + d.theme + "\" does not exist; use beach, jungle, night, volcano, ice, reef, seaside, redwood or minigolf");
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

        static void TerrainChecks(Track t, TrackDef d, TrackReport rep, Acc a)
        {
            if (!Themes.Has(d.theme)) return;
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
            var factory = Race.ItemSystemFactory; Race race = null; int respawns = 0;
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
                foreach (var k in race.karts) k.events.On("respawn", e => { respawns++; });
                race.cdRemaining = 0.001f;
                float cap = 60f + TrackRules.SimLaps * t.length / 12f, tm = 0f; var sw = System.Diagnostics.Stopwatch.StartNew(); bool timeout = false;
                while (tm < cap)
                {
                    race.Simulate(1f); tm += 1f; bool all = true; foreach (var r in race.racers) if (!r.finished) { all = false; break; }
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
                if (timeout) a.Warn("ai_timeout", "the AI simulation was stopped after " + TrackRules.SimWallSeconds + " s of real time");
                if (fin < race.racers.Count) a.Error("ai_dnf", (race.racers.Count - fin) + " of " + race.racers.Count + " AI karts did not finish " + TrackRules.SimLaps + " laps in " + N0(tm) + " s (" + stuck + "); the track probably has a wall-like corner, an impossible jump or a dead end for the AI - widen/soften the corner near s=" + N0(worstS), worstS);
                if (respawns > TrackRules.AiRespawnLimit) a.Error("ai_respawns", "the AI karts fell off / respawned " + respawns + " times in " + TrackRules.SimLaps + " laps (limit " + TrackRules.AiRespawnLimit + "); check gaps, ramps, narrow or banked corners and sections with water");
                if (fin > 0 && rep.aiLapSeconds > 1f && t.length / rep.aiLapSeconds < TrackRules.AiMinAvgSpeed) a.Warn("ai_slow", "the AI needs " + N(rep.aiLapSeconds, 1) + " s per lap (average " + N(t.length / rep.aiLapSeconds, 1) + " m/s): the track is slow or twisty, laps will drag");
            }
            finally { race.Dispose(); }
        }
    }
}
