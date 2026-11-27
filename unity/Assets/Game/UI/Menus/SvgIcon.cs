// SvgIcon: a VisualElement that draws a tiny subset of SVG (path / circle / rect / ellipse with fill + stroke) through Painter2D, so the web game's
// inline icons (src/ui/menus/ui.js ICON) are reused verbatim as strings. Supported path commands: M L H V C S Q A Z (absolute and relative).
// Not supported: dashes (a dashed outline is drawn slightly faint instead), gradients, clip paths.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.Menus
{
    public sealed class SvgShape
    {
        public enum Kind { Path, Circle, Rect, Ellipse }
        public Kind kind;
        public List<char> ops = new List<char>(); public List<Vector2> pts = new List<Vector2>();   // ops: M L C Z (arcs / quads already converted to cubic beziers)
        public float cx, cy, rx, ry, x, y, w, h;
        public Color fill = Color.clear, stroke = Color.clear; public float strokeWidth = 0f;
        public float tx, ty, ts = 1f;      // translate / uniform scale (the web gear icon)
        public bool dashed;
    }

    public static class SvgParse
    {
        static float F(string s) { float v; float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v); return v; }

        public static Color ParseColor(string s, float opacity)
        {
            if (string.IsNullOrEmpty(s) || s == "none") return Color.clear;
            Color c;
            if (s[0] == '#' && ColorUtility.TryParseHtmlString(s, out c)) { c.a *= opacity; return c; }
            return Color.clear;
        }

        /// <summary>Parse an SVG fragment (a sequence of path / circle / rect / ellipse elements; an svg wrapper is ignored except for its viewBox).</summary>
        public static List<SvgShape> Parse(string svg, out Vector2 viewBox)
        {
            viewBox = new Vector2(64, 64);
            var list = new List<SvgShape>();
            int i = 0;
            while (true)
            {
                int lt = svg.IndexOf('<', i); if (lt < 0) break;
                int gt = svg.IndexOf('>', lt); if (gt < 0) break;
                string tag = svg.Substring(lt + 1, gt - lt - 1); i = gt + 1;
                if (tag.StartsWith("/")) continue;
                int sp = tag.IndexOfAny(new[] { ' ', '/' }); string name = sp < 0 ? tag : tag.Substring(0, sp);
                var attrs = Attrs(tag);
                if (name == "svg")
                {
                    string vb; if (attrs.TryGetValue("viewBox", out vb)) { var p = vb.Split(' '); if (p.Length == 4) viewBox = new Vector2(F(p[2]), F(p[3])); }
                    continue;
                }
                var sh = new SvgShape();
                string v;
                float op = attrs.TryGetValue("opacity", out v) ? F(v) : 1f;
                float fo = attrs.TryGetValue("fill-opacity", out v) ? F(v) : 1f, so = attrs.TryGetValue("stroke-opacity", out v) ? F(v) : 1f;
                sh.fill = attrs.TryGetValue("fill", out v) ? ParseColor(v, fo * op) : new Color(0, 0, 0, fo * op);
                sh.stroke = ParseColor(attrs.TryGetValue("stroke", out v) ? v : null, so * op);
                sh.strokeWidth = attrs.TryGetValue("stroke-width", out v) ? F(v) : (sh.stroke.a > 0f ? 1f : 0f);
                sh.dashed = attrs.ContainsKey("stroke-dasharray") && name == "path";
                string tr; if (attrs.TryGetValue("transform", out tr)) ParseTransform(tr, sh);
                switch (name)
                {
                    case "path": sh.kind = SvgShape.Kind.Path; ParsePath(attrs.TryGetValue("d", out v) ? v : "", sh); break;
                    case "circle": sh.kind = SvgShape.Kind.Circle; sh.cx = F(attrs["cx"]); sh.cy = F(attrs["cy"]); sh.rx = sh.ry = F(attrs["r"]); break;
                    case "ellipse": sh.kind = SvgShape.Kind.Ellipse; sh.cx = F(attrs["cx"]); sh.cy = F(attrs["cy"]); sh.rx = F(attrs["rx"]); sh.ry = F(attrs["ry"]); break;
                    case "rect":
                        sh.kind = SvgShape.Kind.Rect; sh.x = attrs.TryGetValue("x", out v) ? F(v) : 0; sh.y = attrs.TryGetValue("y", out v) ? F(v) : 0; sh.w = F(attrs["width"]); sh.h = F(attrs["height"]);
                        sh.rx = attrs.TryGetValue("rx", out v) ? F(v) : 0; break;
                    default: continue;
                }
                list.Add(sh);
            }
            return list;
        }

        static void ParseTransform(string t, SvgShape sh)
        {
            int a = t.IndexOf("translate(", StringComparison.Ordinal);
            if (a >= 0) { int b = t.IndexOf(')', a); var p = t.Substring(a + 10, b - a - 10).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries); sh.tx = F(p[0]); sh.ty = p.Length > 1 ? F(p[1]) : 0f; }
            a = t.IndexOf("scale(", StringComparison.Ordinal);
            if (a >= 0) { int b = t.IndexOf(')', a); sh.ts = F(t.Substring(a + 6, b - a - 6).Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries)[0]); }
        }

        static Dictionary<string, string> Attrs(string tag)
        {
            var d = new Dictionary<string, string>(); int i = 0;
            while (i < tag.Length)
            {
                int eq = tag.IndexOf('=', i); if (eq < 0) break;
                int ks = eq - 1; while (ks >= 0 && tag[ks] != ' ' && tag[ks] != '"') ks--;
                string key = tag.Substring(ks + 1, eq - ks - 1);
                int q1 = tag.IndexOf('"', eq), q2 = q1 < 0 ? -1 : tag.IndexOf('"', q1 + 1); if (q1 < 0 || q2 < 0) break;
                d[key] = tag.Substring(q1 + 1, q2 - q1 - 1); i = q2 + 1;
            }
            return d;
        }

        // ------------------------------------------------------------------ path data
        static void ParsePath(string d, SvgShape sh)
        {
            int i = 0; char cmd = 'M'; Vector2 cur = Vector2.zero, start = Vector2.zero, lastC = Vector2.zero; bool haveLastC = false;
            Func<float> num = () =>
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                int s = i; if (i < d.Length && (d[i] == '-' || d[i] == '+')) i++;
                bool dot = false;
                while (i < d.Length) { char c = d[i]; if (c >= '0' && c <= '9') i++; else if (c == '.' && !dot) { dot = true; i++; } else break; }
                return F(d.Substring(s, i - s));
            };
            while (i < d.Length)
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                if (i >= d.Length) break;
                char c = d[i];
                if (char.IsLetter(c)) { cmd = c; i++; }
                bool rel = char.IsLower(cmd); char up = char.ToUpperInvariant(cmd);
                Vector2 o = rel ? cur : Vector2.zero;
                switch (up)
                {
                    case 'M': { var p = new Vector2(num(), num()) + o; sh.ops.Add('M'); sh.pts.Add(p); cur = start = p; haveLastC = false; cmd = rel ? 'l' : 'L'; break; }
                    case 'L': { var p = new Vector2(num(), num()) + o; sh.ops.Add('L'); sh.pts.Add(p); cur = p; haveLastC = false; break; }
                    case 'H': { float x = num() + (rel ? cur.x : 0f); cur = new Vector2(x, cur.y); sh.ops.Add('L'); sh.pts.Add(cur); haveLastC = false; break; }
                    case 'V': { float y = num() + (rel ? cur.y : 0f); cur = new Vector2(cur.x, y); sh.ops.Add('L'); sh.pts.Add(cur); haveLastC = false; break; }
                    case 'C': { var a = new Vector2(num(), num()) + o; var b = new Vector2(num(), num()) + o; var p = new Vector2(num(), num()) + o; Cubic(sh, a, b, p); lastC = b; haveLastC = true; cur = p; break; }
                    case 'S': { var b = new Vector2(num(), num()) + o; var p = new Vector2(num(), num()) + o; var a = haveLastC ? cur * 2f - lastC : cur; Cubic(sh, a, b, p); lastC = b; haveLastC = true; cur = p; break; }
                    case 'Q': { var q = new Vector2(num(), num()) + o; var p = new Vector2(num(), num()) + o; Cubic(sh, cur + (q - cur) * (2f / 3f), p + (q - p) * (2f / 3f), p); cur = p; haveLastC = false; break; }
                    case 'A':
                        {
                            float rx = num(), ry = num(), rot = num(), fa = num(), fs = num(); var p = new Vector2(num(), num()) + o;
                            Arc(sh, cur, rx, ry, rot, fa != 0f, fs != 0f, p); cur = p; haveLastC = false; break;
                        }
                    case 'Z': sh.ops.Add('Z'); sh.pts.Add(start); cur = start; haveLastC = false; break;
                    default: i = d.Length; break;
                }
            }
        }

        static void Cubic(SvgShape sh, Vector2 a, Vector2 b, Vector2 p) { sh.ops.Add('C'); sh.pts.Add(a); sh.pts.Add(b); sh.pts.Add(p); }

        /// <summary>SVG endpoint arc -> cubic beziers (standard conversion, spec F.6.5).</summary>
        static void Arc(SvgShape sh, Vector2 p0, float rx, float ry, float rotDeg, bool large, bool sweep, Vector2 p1)
        {
            if (rx == 0f || ry == 0f || p0 == p1) { sh.ops.Add('L'); sh.pts.Add(p1); return; }
            rx = Mathf.Abs(rx); ry = Mathf.Abs(ry);
            float phi = rotDeg * Mathf.Deg2Rad, cp = Mathf.Cos(phi), sp = Mathf.Sin(phi);
            float dx = (p0.x - p1.x) / 2f, dy = (p0.y - p1.y) / 2f;
            float x1 = cp * dx + sp * dy, y1 = -sp * dx + cp * dy;
            float lam = (x1 * x1) / (rx * rx) + (y1 * y1) / (ry * ry);
            if (lam > 1f) { float s = Mathf.Sqrt(lam); rx *= s; ry *= s; }
            float num = rx * rx * ry * ry - rx * rx * y1 * y1 - ry * ry * x1 * x1, den = rx * rx * y1 * y1 + ry * ry * x1 * x1;
            float co = Mathf.Sqrt(Mathf.Max(0f, num / den)) * (large == sweep ? -1f : 1f);
            float cxp = co * rx * y1 / ry, cyp = -co * ry * x1 / rx;
            float cx = cp * cxp - sp * cyp + (p0.x + p1.x) / 2f, cy = sp * cxp + cp * cyp + (p0.y + p1.y) / 2f;
            Func<float, float, float, float, float> ang = (ux, uy, vx, vy) => Mathf.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
            float th1 = ang(1f, 0f, (x1 - cxp) / rx, (y1 - cyp) / ry);
            float dth = ang((x1 - cxp) / rx, (y1 - cyp) / ry, (-x1 - cxp) / rx, (-y1 - cyp) / ry);
            if (!sweep && dth > 0f) dth -= Mathf.PI * 2f; else if (sweep && dth < 0f) dth += Mathf.PI * 2f;
            int segs = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(dth) / (Mathf.PI / 2f) - 1e-4f)); float delta = dth / segs;
            float t = 4f / 3f * Mathf.Tan(delta / 4f);
            for (int s = 0; s < segs; s++)
            {
                float a1 = th1 + s * delta, a2 = a1 + delta;
                float c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1), c2 = Mathf.Cos(a2), s2 = Mathf.Sin(a2);
                Vector2 e1 = new Vector2(c1 - t * s1, s1 + t * c1), e2 = new Vector2(c2 + t * s2, s2 - t * c2), e3 = new Vector2(c2, s2);
                Func<Vector2, Vector2> map = u => new Vector2(cp * rx * u.x - sp * ry * u.y + cx, sp * rx * u.x + cp * ry * u.y + cy);
                Cubic(sh, map(e1), map(e2), map(e3));
            }
        }
    }

    /// <summary>Draws SVG shapes scaled to its box (preserving the viewBox aspect, centred). Not clickable.</summary>
    public sealed class SvgIcon : VisualElement
    {
        static readonly Dictionary<string, List<SvgShape>> cache = new Dictionary<string, List<SvgShape>>();
        static readonly Dictionary<string, Vector2> cacheVb = new Dictionary<string, Vector2>();
        readonly List<SvgShape> shapes; Vector2 vb = new Vector2(64, 64);
        /// <summary>Stretch the viewBox to the box (preserveAspectRatio="none"), used by the logo wave.</summary>
        public bool Stretch;

        public SvgIcon(string svg, float size = 0f)
        {
            pickingMode = PickingMode.Ignore;
            if (!cache.TryGetValue(svg, out shapes)) { Vector2 v; shapes = SvgParse.Parse(svg, out v); cache[svg] = shapes; cacheVb[svg] = v; }
            vb = cacheVb[svg];
            style.flexShrink = 0f;
            if (size > 0f) { style.width = size; style.height = size * vb.y / vb.x; }
            generateVisualContent += Draw;
        }

        public SvgIcon Box(float w, float h) { style.width = w; style.height = h; return this; }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect; if (r.width < 1f || r.height < 1f) return;
            float k = Mathf.Min(r.width / vb.x, r.height / vb.y), kx = Stretch ? r.width / vb.x : k, ky = Stretch ? r.height / vb.y : k;
            Vector2 off = Stretch ? new Vector2(r.x, r.y) : new Vector2(r.x + (r.width - vb.x * k) / 2f, r.y + (r.height - vb.y * k) / 2f);
            var kv = new Vector2(kx, ky);
            var p = mgc.painter2D; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            for (int n = 0; n < shapes.Count; n++)
            {
                var s = shapes[n];
                float sk = k * s.ts; Vector2 o = off + new Vector2(s.tx, s.ty) * k; Vector2 sv = kv * s.ts;
                p.BeginPath();
                switch (s.kind)
                {
                    case SvgShape.Kind.Path:
                        {
                            int pi = 0;
                            for (int c = 0; c < s.ops.Count; c++)
                                switch (s.ops[c])
                                {
                                    case 'M': p.MoveTo(o + Vector2.Scale(s.pts[pi++], sv)); break;
                                    case 'L': p.LineTo(o + Vector2.Scale(s.pts[pi++], sv)); break;
                                    case 'C': p.BezierCurveTo(o + Vector2.Scale(s.pts[pi], sv), o + Vector2.Scale(s.pts[pi + 1], sv), o + Vector2.Scale(s.pts[pi + 2], sv)); pi += 3; break;
                                    case 'Z': p.ClosePath(); pi++; break;
                                }
                            break;
                        }
                    case SvgShape.Kind.Circle: p.Arc(o + new Vector2(s.cx, s.cy) * sk, s.rx * sk, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); break;
                    case SvgShape.Kind.Ellipse: Ellipse(p, o + new Vector2(s.cx, s.cy) * sk, s.rx * sk, s.ry * sk); break;
                    case SvgShape.Kind.Rect: RoundRect(p, o + new Vector2(s.x, s.y) * sk, s.w * sk, s.h * sk, s.rx * sk); break;
                }
                if (s.fill.a > 0f) { p.fillColor = s.fill; p.Fill(FillRule.NonZero); }
                if (s.stroke.a > 0f && s.strokeWidth > 0f) { var sc = s.stroke; if (s.dashed) sc.a *= 0.8f; p.strokeColor = sc; p.lineWidth = s.strokeWidth * sk; p.Stroke(); }
            }
        }

        static void Ellipse(Painter2D p, Vector2 c, float rx, float ry)
        {
            const float K = 0.5522847498f;
            p.MoveTo(new Vector2(c.x + rx, c.y));
            p.BezierCurveTo(new Vector2(c.x + rx, c.y + K * ry), new Vector2(c.x + K * rx, c.y + ry), new Vector2(c.x, c.y + ry));
            p.BezierCurveTo(new Vector2(c.x - K * rx, c.y + ry), new Vector2(c.x - rx, c.y + K * ry), new Vector2(c.x - rx, c.y));
            p.BezierCurveTo(new Vector2(c.x - rx, c.y - K * ry), new Vector2(c.x - K * rx, c.y - ry), new Vector2(c.x, c.y - ry));
            p.BezierCurveTo(new Vector2(c.x + K * rx, c.y - ry), new Vector2(c.x + rx, c.y - K * ry), new Vector2(c.x + rx, c.y));
            p.ClosePath();
        }

        static void RoundRect(Painter2D p, Vector2 o, float w, float h, float r)
        {
            r = Mathf.Min(r, Mathf.Min(w, h) / 2f);
            if (r <= 0.01f) { p.MoveTo(o); p.LineTo(o + new Vector2(w, 0)); p.LineTo(o + new Vector2(w, h)); p.LineTo(o + new Vector2(0, h)); p.ClosePath(); return; }
            p.MoveTo(o + new Vector2(r, 0)); p.LineTo(o + new Vector2(w - r, 0)); p.ArcTo(o + new Vector2(w, 0), o + new Vector2(w, r), r);
            p.LineTo(o + new Vector2(w, h - r)); p.ArcTo(o + new Vector2(w, h), o + new Vector2(w - r, h), r);
            p.LineTo(o + new Vector2(r, h)); p.ArcTo(o + new Vector2(0, h), o + new Vector2(0, h - r), r);
            p.LineTo(o + new Vector2(0, r)); p.ArcTo(o, o + new Vector2(r, 0), r); p.ClosePath();
        }
    }
}
