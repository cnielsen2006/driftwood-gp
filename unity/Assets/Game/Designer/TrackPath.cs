// Track Designer: compiles the high-level `path` block of a track JSON (a filleted polygon) into the control points a TrackDef needs.
//
// The recipe is the one documented at the top of Data/Tracks/PocketPutt.cs: every polygon vertex is rounded with a circular arc of radius r
// (clamped so that the two fillets of an edge fit on it), arcs are sampled every <= 22.5 deg, straights every ~31 m, y / width are interpolated
// along the lap between the corner values (smoothstep) and the road banks into every corner.
//
// COORDINATES are WEB coordinates like all track data (x east, z south, y up): a lap that runs counter-clockwise on the map turns left.
//
// START LINE RULE: the first control point (= the start / finish line, s = 0) lies on the straight that leads INTO corners[0], i.e. on the edge from
// the last corner to corner 0, between the end of the last corner's fillet and the start of corner 0's fillet. It sits in the middle of that
// straight, then `startOffset` metres further towards corner 0, and is clamped to keep >= min(30, half the straight) behind the line (the 8-kart
// grid needs ~25 m) and >= min(8, half the straight) ahead of it. So: put corners[0] at the first corner AFTER the start straight, and make the
// edge before it (last corner -> corner 0) at least ~110 m long (corner radii included) so there is a long straight on both sides of the line.
//
// BANK: the peak bank of a filleted corner is clamp(bank * 1000 / r, 0, 16) degrees (r = the radius actually used), leaning into the corner
// (left turns negative, right turns positive, like every track file), shaped by sin(pi * f) over the arc so it is 0 at both ends.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Designer
{
    /// <summary>One polygon vertex of a `path`: position (web x, z), fillet radius r (m; 0 = pass through without rounding), height y and road width w there.</summary>
    public sealed class PathCorner { public float x, z, r = 20f, y = 2f, w = 16f; }

    /// <summary>The parsed `path` block (kept in TrackDef.extra["path"] so the designer can keep editing the corners).</summary>
    public sealed class PathSpec
    {
        public List<PathCorner> corners = new List<PathCorner>();
        public float bank, startOffset;
    }

    /// <summary>Result of compiling a path: the control points plus what was actually built.</summary>
    public sealed class PathResult
    {
        public CtrlPoint[] points;
        /// <summary>The radius really used per corner (the requested one unless it had to be clamped; 0 for pass-through corners).</summary>
        public float[] radius;
        /// <summary>Length of the straight on which the start line sits, and how far behind the line it lies (m).</summary>
        public float startStraight, startBehind;
        /// <summary>Perimeter of the compiled polyline (the lap length is within ~1 % of it).</summary>
        public float perimeter;
    }

    public static class TrackPath
    {
        public const float ArcStepDeg = 22.5f, StraightStep = 31f, MinTurnDeg = 0.5f, MaxTurnDeg = 178f, MinStraight = 4f, MaxBankDeg = 16f;
        public const int MaxCorners = 60, MaxPoints = 400;

        /// <summary>Compile to control points; null when the path is unusable (reasons in `errors`). `notes` receives non-fatal remarks (clamped radii).</summary>
        public static CtrlPoint[] Compile(PathSpec spec, List<string> errors, List<string> notes = null)
        {
            var r = Build(spec, errors, notes); return r != null ? r.points : null;
        }

        sealed class Pt { public float x, z, d, bank; }

        public static PathResult Build(PathSpec spec, List<string> errors, List<string> notes = null)
        {
            if (errors == null) errors = new List<string>();
            if (spec == null || spec.corners == null || spec.corners.Count < 3) { errors.Add("path: needs at least 3 corners"); return null; }
            int n = spec.corners.Count;
            if (n > MaxCorners) { errors.Add("path: more than " + MaxCorners + " corners"); return null; }
            var V = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                var c = spec.corners[i];
                if (float.IsNaN(c.x) || float.IsNaN(c.z) || float.IsInfinity(c.x) || float.IsInfinity(c.z)) { errors.Add("path.corners[" + i + "]: x / z must be numbers"); return null; }
                V[i] = new Vector2(c.x, c.z);
            }
            var L = new float[n]; var D = new Vector2[n];       // edge i: corner i -> corner i+1
            for (int i = 0; i < n; i++)
            {
                var e = V[(i + 1) % n] - V[i]; L[i] = e.magnitude;
                if (L[i] < 1f) { errors.Add("path.corners[" + i + "] and [" + ((i + 1) % n) + "] are the same point (edge shorter than 1 m)"); return null; }
                D[i] = e / L[i];
            }
            // turn angle (signed: + = clockwise on the map = right turn) and the tangent length of each fillet
            var delta = new float[n]; var t = new float[n]; var half = new float[n];
            for (int i = 0; i < n; i++)
            {
                var din = D[(i + n - 1) % n]; var dout = D[i];
                float cross = din.x * dout.y - din.y * dout.x, dot = din.x * dout.x + din.y * dout.y;
                delta[i] = Mathf.Atan2(cross, dot);
                float phi = Mathf.Abs(delta[i]) * Mathf.Rad2Deg;
                if (phi > MaxTurnDeg) { errors.Add("path.corners[" + i + "]: the road turns back on itself (" + phi.ToString("F0") + " deg); add a corner in between"); return null; }
                float r = spec.corners[i].r;
                if (r > 0f && phi >= MinTurnDeg) { half[i] = Mathf.Tan(Mathf.Abs(delta[i]) * 0.5f); t[i] = r * half[i]; }
            }
            // make the two fillets of every edge fit: scale both down proportionally
            var scale = new float[n]; for (int i = 0; i < n; i++) scale[i] = 1f;
            for (int e = 0; e < n; e++)
            {
                int a = e, b = (e + 1) % n; float need = t[a] + t[b]; if (need <= 0f) continue;
                float avail = Mathf.Max(L[e] - MinStraight, L[e] * 0.5f); float f = avail / need;
                if (f < 1f) { scale[a] = Mathf.Min(scale[a], f); scale[b] = Mathf.Min(scale[b], f); }
            }
            var radius = new float[n];
            for (int i = 0; i < n; i++)
            {
                if (t[i] <= 0f) continue;
                float req = spec.corners[i].r; t[i] *= scale[i]; radius[i] = t[i] / half[i];
                if (scale[i] < 0.999f && notes != null) notes.Add("corner " + i + ": radius " + req.ToString("F0") + " m clamped to " + radius[i].ToString("F0") + " m to fit the neighbouring corners (move the corners further apart or lower r)");
            }

            // the start line: on the straight into corner 0
            int last = n - 1;
            float Ls = L[last] - t[last] - t[0];
            if (Ls < 2f) { errors.Add("path: no straight between corners[" + last + "] and corners[0] for the start line (edge " + L[last].ToString("F0") + " m, fillets use " + (t[last] + t[0]).ToString("F0") + " m); make that edge longer or lower the radii"); return null; }
            float back = Mathf.Clamp(Ls * 0.5f + spec.startOffset, Mathf.Min(30f, Ls * 0.5f), Ls - Mathf.Min(8f, Ls * 0.5f));
            // edge `last` runs corner[last] -> corner[0]: the fillet of corner[last] ends t[last] after corner[last], the fillet of corner 0 starts t[0] before corner 0
            Vector2 tOutLast = V[last] + D[last] * t[last];
            var startPos = tOutLast + D[last] * back;

            var pts = new List<Pt>(); var anchors = new float[n]; var arcMid = new int[n];
            pts.Add(new Pt { x = startPos.x, z = startPos.y });
            Action<Vector2, Vector2> straight = (A, B) =>
            {
                float len = (B - A).magnitude; int m = Mathf.Max(1, Mathf.CeilToInt(len / StraightStep));
                for (int k = 1; k < m; k++) { var p = Vector2.Lerp(A, B, k / (float)m); pts.Add(new Pt { x = p.x, z = p.y }); }
            };
            Vector2 prevEnd = startPos;
            for (int i = 0; i < n; i++)
            {
                var din = D[(i + n - 1) % n]; var dout = D[i];
                if (t[i] <= 0f)
                {
                    straight(prevEnd, V[i]); pts.Add(new Pt { x = V[i].x, z = V[i].y }); arcMid[i] = pts.Count - 1; prevEnd = V[i];
                    continue;
                }
                var tin = V[i] - din * t[i]; var tout = V[i] + dout * t[i];
                straight(prevEnd, tin);
                float sgn = delta[i] > 0f ? 1f : -1f; float R = radius[i];
                var nrm = new Vector2(-din.y, din.x) * sgn;                // towards the centre of the turn (same side as the rotation sign)
                var C = tin + nrm * R;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(delta[i]) * Mathf.Rad2Deg / ArcStepDeg));
                float peak = spec.bank > 0f ? Mathf.Clamp(spec.bank * 1000f / R, 0f, MaxBankDeg) * sgn : 0f;
                var off = tin - C;
                for (int k = 0; k <= steps; k++)
                {
                    float a = delta[i] * k / steps, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    var p = C + new Vector2(off.x * ca - off.y * sa, off.x * sa + off.y * ca);
                    pts.Add(new Pt { x = p.x, z = p.y, bank = peak * Mathf.Sin(Mathf.PI * k / steps) });
                    if (k == steps / 2) arcMid[i] = pts.Count - 1;
                }
                prevEnd = tout;
            }
            straight(prevEnd, startPos);       // the straight behind the line, back to the first point (the endpoint is the start itself)
            if (pts.Count > MaxPoints) { errors.Add("path: compiles to " + pts.Count + " control points (limit " + MaxPoints + "); use fewer or larger corners"); return null; }

            // cumulative distance along the closed polyline
            float perim = 0f; pts[0].d = 0f;
            for (int k = 1; k < pts.Count; k++) { perim += Mathf.Sqrt(Sq(pts[k].x - pts[k - 1].x) + Sq(pts[k].z - pts[k - 1].z)); pts[k].d = perim; }
            perim += Mathf.Sqrt(Sq(pts[0].x - pts[pts.Count - 1].x) + Sq(pts[0].z - pts[pts.Count - 1].z));
            for (int i = 0; i < n; i++) anchors[i] = pts[arcMid[i]].d;

            var res = new CtrlPoint[pts.Count];
            for (int k = 0; k < pts.Count; k++)
            {
                float d = pts[k].d; int j = 0;
                // segment j: anchors[j] <= d < anchors[j+1] (cyclic; before anchors[0] belongs to the wrap segment n-1 -> 0)
                float d0, d1; int ja, jb;
                if (d < anchors[0]) { ja = n - 1; jb = 0; d0 = anchors[n - 1] - perim; d1 = anchors[0]; }
                else
                {
                    while (j < n - 1 && anchors[j + 1] <= d) j++;
                    ja = j; jb = (j + 1) % n; d0 = anchors[ja]; d1 = jb == 0 ? anchors[0] + perim : anchors[jb];
                }
                float u = d1 > d0 ? Mathf.Clamp01((d - d0) / (d1 - d0)) : 0f; u = u * u * (3f - 2f * u);
                var ca2 = spec.corners[ja]; var cb2 = spec.corners[jb];
                float y = ca2.y + (cb2.y - ca2.y) * u, w = ca2.w + (cb2.w - ca2.w) * u;
                res[k] = new CtrlPoint(Round(pts[k].x), Round(y), Round(pts[k].z), Round(w), Round(pts[k].bank));
            }
            return new PathResult { points = res, radius = radius, startStraight = Ls, startBehind = back, perimeter = perim };
        }

        static float Sq(float v) { return v * v; }
        static float Round(float v) { return Mathf.Round(v * 100f) / 100f; }
    }
}
