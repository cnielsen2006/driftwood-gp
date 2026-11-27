// Vector icons of the 10 items and 8 driver abilities (port of src/ui/itemIcons.js: thick ink outlines, flat fills, no emoji, no assets).
// The web draws them on a 2D canvas in a 100x100 design box; here the same path commands are replayed onto UI Toolkit's Painter2D, so the icons
// stay crisp at any resolution (they are re-tessellated by the UI, not rasterised to a texture).
//   var el = new ItemIconElement("chili");  el.style.width = 66; el.style.height = 66;  el.SetIcon("coconut");
//   ItemIcons.Draw(painter, "gull", size)   for custom hosts
// Canvas semantics kept: save/restore + translate/rotate/scale, arc() joins the current sub-path with a line, shape() = fill then stroke (lw 0 = fill only).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    /// <summary>Canvas-2D-like wrapper over Painter2D: an affine transform stack and the path calls the icon code needs.</summary>
    public sealed class Cv
    {
        public readonly Painter2D p; public bool gray; float a = 1, b, c, d = 1, e, f; readonly Stack<float[]> st = new Stack<float[]>(); bool has; Vector2 cur;
        public Cv(Painter2D p) { this.p = p; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round; }

        public void Save() { st.Push(new[] { a, b, c, d, e, f }); }
        public void Restore() { var s = st.Pop(); a = s[0]; b = s[1]; c = s[2]; d = s[3]; e = s[4]; f = s[5]; }
        public void Translate(float x, float y) { e += a * x + c * y; f += b * x + d * y; }
        public void Rotate(float r)
        {
            float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
            float na = a * cs + c * sn, nb = b * cs + d * sn, nc = -a * sn + c * cs, nd = -b * sn + d * cs; a = na; b = nb; c = nc; d = nd;
        }
        public void Scale(float sx, float sy) { a *= sx; b *= sx; c *= sy; d *= sy; }
        float LineScale { get { return Mathf.Sqrt(Mathf.Abs(a * d - b * c)); } }
        Vector2 T(float x, float y) { return new Vector2(a * x + c * y + e, b * x + d * y + f); }

        public void BeginPath() { p.BeginPath(); has = false; }
        public void MoveTo(float x, float y) { cur = T(x, y); p.MoveTo(cur); has = true; }
        public void LineTo(float x, float y) { if (!has) { MoveTo(x, y); return; } cur = T(x, y); p.LineTo(cur); }
        public void Bezier(float x1, float y1, float x2, float y2, float x, float y) { cur = T(x, y); p.BezierCurveTo(T(x1, y1), T(x2, y2), cur); }
        public void Quad(float x1, float y1, float x, float y) { cur = T(x, y); p.QuadraticCurveTo(T(x1, y1), cur); }
        public void Close() { p.ClosePath(); }

        /// <summary>Canvas ellipse(): angles a0..a1 (radians, increasing = clockwise on screen unless ccw), joined to the current point by a line.</summary>
        public void EllipseArc(float x, float y, float rx, float ry, float rot, float a0, float a1, bool ccw = false)
        {
            float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            System.Func<float, Vector2> pt = t => { float px = rx * Mathf.Cos(t), py = ry * Mathf.Sin(t); return new Vector2(x + px * cr - py * sr, y + px * sr + py * cr); };
            System.Func<float, Vector2> dv = t => { float px = -rx * Mathf.Sin(t), py = ry * Mathf.Cos(t); return new Vector2(px * cr - py * sr, px * sr + py * cr); };
            float sweep = a1 - a0;
            if (!ccw) { while (sweep < 0f) sweep += Mathf.PI * 2f; if (sweep > Mathf.PI * 2f) sweep = Mathf.PI * 2f; }
            else { while (sweep > 0f) sweep -= Mathf.PI * 2f; if (sweep < -Mathf.PI * 2f) sweep = -Mathf.PI * 2f; }
            int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(sweep) / (Mathf.PI / 2f) - 1e-4f)); float step = sweep / n;
            var start = pt(a0); if (has) LineTo(start.x, start.y); else MoveTo(start.x, start.y);
            for (int i = 0; i < n; i++)
            {
                float t0 = a0 + step * i, t1 = t0 + step, k = 4f / 3f * Mathf.Tan((t1 - t0) / 4f);
                Vector2 p0 = pt(t0), p3 = pt(t1), d0 = dv(t0), d1 = dv(t1), c1 = p0 + k * d0, c2 = p3 - k * d1;
                Bezier(c1.x, c1.y, c2.x, c2.y, p3.x, p3.y);
            }
        }
        public void Arc(float x, float y, float r, float a0, float a1, bool ccw = false) { EllipseArc(x, y, r, r, 0f, a0, a1, ccw); }

        static Color Gr(Color c) { float l = c.r * 0.3f + c.g * 0.55f + c.b * 0.15f; return new Color(l, l, l, c.a); }
        public void Fill(Color col) { p.fillColor = gray ? Gr(col) : col; p.Fill(); }
        public void Stroke(Color col, float lw) { if (lw <= 0f) return; p.strokeColor = gray ? Gr(col) : col; p.lineWidth = lw * LineScale; p.Stroke(); }
    }

    public static class ItemIcons
    {
        static Color K(int hex, float al = 1f) { return Hex.Srgb(hex, al); }
        static readonly Color INK = Hex.Srgb(0x10243a);
        static readonly Color WHITE = Color.white;
        static readonly Color None = new Color(0, 0, 0, 0);

        // ------------------------------------------------------------------ canvas-style helpers (web: shape / circle / ellipse / poly / line / shine)
        static void Shape(Cv g, Color? fill, float lw = 5f) { if (fill.HasValue) g.Fill(fill.Value); g.Stroke(INK, lw); }
        static void Circle(Cv g, float x, float y, float r, Color? fill, float lw = 5f) { g.BeginPath(); g.Arc(x, y, r, 0f, Mathf.PI * 2f); g.Close(); Shape(g, fill, lw); }
        static void Ellipse(Cv g, float x, float y, float rx, float ry, float rot, Color? fill, float lw = 5f) { g.BeginPath(); g.EllipseArc(x, y, rx, ry, rot, 0f, Mathf.PI * 2f); g.Close(); Shape(g, fill, lw); }
        static void Poly(Cv g, Color? fill, float lw, params float[] xy) { g.BeginPath(); for (int i = 0; i < xy.Length; i += 2) { if (i == 0) g.MoveTo(xy[0], xy[1]); else g.LineTo(xy[i], xy[i + 1]); } g.Close(); Shape(g, fill, lw); }
        static void Line(Cv g, Color col, float lw, params float[] xy) { g.BeginPath(); for (int i = 0; i < xy.Length; i += 2) { if (i == 0) g.MoveTo(xy[0], xy[1]); else g.LineTo(xy[i], xy[i + 1]); } g.Stroke(col, lw); }
        static void Shine(Cv g, float x, float y, float rx, float ry, float rot = 0f, float a = 0.75f) { g.BeginPath(); g.EllipseArc(x, y, rx, ry, rot, 0f, Mathf.PI * 2f); g.Close(); g.Fill(new Color(1, 1, 1, a)); }
        static void StrokeThick(Cv g, Color col) { g.Stroke(INK, 9f); g.Stroke(col, 4f); }
        static void M(Cv g, float x, float y) { g.MoveTo(x, y); }
        static void B(Cv g, float a, float b, float c, float d, float e, float f) { g.Bezier(a, b, c, d, e, f); }

        static void Chili(Cv g, float ox = 0f, float oy = 0f, float s = 1f, float rot = 0f)
        {
            g.Save(); g.Translate(50f + ox, 52f + oy); g.Rotate(rot); g.Scale(s, s); g.Translate(-50f, -52f);
            g.BeginPath(); M(g, 33, 30);
            B(g, 52, 22, 80, 36, 84, 72); B(g, 85, 84, 78, 88, 74, 80); B(g, 70, 56, 52, 50, 30, 48); B(g, 22, 44, 24, 32, 33, 30); g.Close();
            Shape(g, K(0xff3b25), 5f);
            g.BeginPath(); M(g, 40, 34); B(g, 58, 32, 74, 44, 77, 62); g.Stroke(K(0xff9d80), 4f);
            // stem
            g.BeginPath(); M(g, 29, 31); B(g, 26, 20, 20, 16, 12, 18); B(g, 20, 20, 22, 26, 22, 36); g.Close(); Shape(g, K(0x2fb35a), 5f);
            Ellipse(g, 28, 40, 8, 12, -0.3f, K(0x2fb35a), 5f);
            g.Restore();
        }

        public static readonly string[] Ids = { "chili", "triple", "coconut", "gull", "crab", "slick", "bubble", "jelly", "storm", "anchor", "overclock", "foghorn", "big_wave", "ink_cloud", "magnet", "hot_pie", "ghost_run", "parrot" };

        /// <summary>Draw icon `id` into a size x size box at the origin of the painter's space.</summary>
        public static void Draw(Painter2D painter, string id, float size, bool gray = false)
        {
            var g = new Cv(painter) { gray = gray }; g.Save(); g.Scale(size / 100f, size / 100f);
            switch (id)
            {
                case "chili": Chili(g); break;
                case "triple": Chili(g, -20, 6, 0.62f, -0.35f); Chili(g, 20, 6, 0.62f, 0.35f); Chili(g, 0, -4, 0.72f, 0f); break;
                case "coconut":
                    Circle(g, 50, 52, 32, K(0x8a5a2b), 5); Ellipse(g, 50, 52, 24, 28, 0, K(0xa8743c), 0); Circle(g, 50, 52, 32, null, 5);
                    Circle(g, 40, 46, 6, K(0x2a1608), 2); Circle(g, 60, 46, 6, K(0x2a1608), 2); Circle(g, 50, 62, 6, K(0x2a1608), 2);
                    Shine(g, 36, 30, 8, 4, -0.7f, 0.55f); Line(g, K(0x2fb35a), 5, 64, 24, 78, 14); break;
                case "gull":
                    Ellipse(g, 50, 60, 30, 20, -0.1f, WHITE, 5);
                    g.BeginPath(); M(g, 40, 52); B(g, 30, 28, 44, 10, 66, 12); B(g, 60, 24, 62, 38, 66, 54); g.Close(); Shape(g, K(0xe6edf6), 5);
                    g.BeginPath(); M(g, 58, 24); B(g, 62, 14, 70, 10, 76, 12); g.LineTo(66, 22); g.Close(); Shape(g, K(0x2c3442), 3);
                    Circle(g, 76, 50, 12, WHITE, 5);
                    Poly(g, K(0xffa31a), 4, 86, 46, 98, 52, 86, 56);
                    Circle(g, 78, 47, 3.2f, INK, 0); Circle(g, 79, 46, 1.1f, WHITE, 0);
                    Poly(g, K(0xc9d2de), 4, 22, 62, 6, 56, 10, 70); break;
                case "crab": Crab(g); break;
                case "slick":
                    g.BeginPath(); M(g, 14, 58);
                    B(g, 8, 40, 30, 36, 40, 42); B(g, 46, 26, 74, 28, 76, 44); B(g, 94, 42, 96, 66, 78, 72);
                    B(g, 78, 86, 52, 90, 40, 80); B(g, 24, 88, 6, 76, 14, 58); g.Close(); Shape(g, K(0xffd93d), 5);
                    Shine(g, 36, 56, 12, 5, -0.4f, 0.7f); Shine(g, 62, 66, 7, 3, 0.2f, 0.55f);
                    Poly(g, WHITE, 3, 64, 40, 67, 49, 76, 52, 67, 55, 64, 64, 61, 55, 52, 52, 61, 49); break;
                case "bubble":
                    Circle(g, 50, 52, 34, K(0x96e6ff, 0.75f), 5);
                    for (int i = 0; i < 5; i++) Circle(g, 50 - 1.9f * i, 52 - 1.9f * i, 28f - 5.5f * i, new Color(1, 1, 1, 0.13f), 0);       // radial gradient (clip-free approximation)
                    g.BeginPath(); g.Arc(50, 52, 24, 3.4f, 4.5f); g.Stroke(WHITE, 5);
                    Circle(g, 32, 34, 4, WHITE, 0); Circle(g, 78, 22, 7, K(0x96e6ff, 0.8f), 4); Circle(g, 76, 20, 2, WHITE, 0); break;
                case "jelly":
                    for (int i = 0; i < 4; i++) { float x = 32 + i * 12; g.BeginPath(); M(g, x, 54); B(g, x - 8, 66, x + 8, 74, x - 2, 90); StrokeThick(g, K(0xff9be3)); }
                    g.BeginPath(); M(g, 14, 54); B(g, 10, 14, 90, 14, 86, 54); g.Quad(76, 62, 66, 54); g.Quad(50, 64, 34, 54); g.Quad(24, 62, 14, 54); g.Close(); Shape(g, K(0xff7ad9), 5);
                    Shine(g, 34, 30, 10, 5, -0.6f, 0.6f);
                    Poly(g, K(0xffe14d), 3, 56, 20, 46, 38, 54, 38, 48, 52, 64, 32, 56, 32, 62, 20); break;
                case "storm":
                    {
                        float[][] bands = { new float[] { 50, 22, 36 }, new float[] { 50, 38, 30 }, new float[] { 50, 52, 24 }, new float[] { 50, 66, 17 }, new float[] { 50, 80, 10 } };
                        for (int i = 0; i < bands.Length; i++) { var bd = bands[i]; g.BeginPath(); g.EllipseArc(bd[0] + (i % 2 == 1 ? 4 : -4), bd[1], bd[2], 8, 0, 0, Mathf.PI * 2f); g.Close(); Shape(g, i % 2 == 1 ? K(0xd9a24a) : K(0xecc97f), 4); }
                        float[][] dots = { new float[] { 16, 30 }, new float[] { 86, 44 }, new float[] { 20, 62 }, new float[] { 82, 70 } };
                        foreach (var d in dots) Circle(g, d[0], d[1], 3, K(0xc79a4a), 0);
                        Line(g, K(0xd9a24a), 4, 10, 46, 24, 46); Line(g, K(0xd9a24a), 4, 76, 28, 92, 28); break;
                    }
                case "anchor":
                    Line(g, INK, 14, 50, 26, 50, 78); Line(g, K(0x7b97b8), 7, 50, 26, 50, 78);
                    Line(g, INK, 12, 34, 38, 66, 38); Line(g, K(0x7b97b8), 6, 34, 38, 66, 38);
                    g.BeginPath(); g.Arc(50, 18, 9, 0, 6.3f); g.Stroke(INK, 11); g.Stroke(K(0xa8c1de), 5);
                    g.BeginPath(); g.Arc(50, 58, 30, 0.1f * Mathf.PI, 0.9f * Mathf.PI); g.Stroke(INK, 14); g.Stroke(K(0x7b97b8), 8);
                    Poly(g, K(0xa8c1de), 4, 14, 62, 28, 62, 20, 76); Poly(g, K(0xa8c1de), 4, 86, 62, 72, 62, 80, 76); break;
                // ---- abilities
                case "overclock":
                    g.BeginPath(); M(g, 50, 8); B(g, 70, 30, 84, 44, 78, 66); B(g, 74, 86, 58, 92, 50, 92); B(g, 30, 90, 18, 74, 24, 56); B(g, 28, 44, 36, 40, 38, 28); B(g, 44, 36, 46, 28, 50, 8); g.Close(); Shape(g, K(0xff7a1a), 5);
                    g.BeginPath(); M(g, 50, 36); B(g, 62, 52, 68, 58, 64, 72); B(g, 60, 82, 50, 84, 46, 82); B(g, 36, 78, 34, 66, 40, 58); B(g, 44, 50, 48, 46, 50, 36); g.Close(); Shape(g, K(0xffd23a), 3);
                    Poly(g, WHITE, 3, 54, 52, 44, 68, 51, 68, 46, 80, 60, 62, 53, 62); break;
                case "foghorn":
                    Poly(g, K(0x3b82f6), 5, 14, 40, 40, 40, 74, 20, 74, 80, 40, 60, 14, 60);
                    Poly(g, K(0xffd60a), 4, 14, 40, 26, 40, 26, 60, 14, 60);
                    Shine(g, 50, 36, 10, 3, -0.4f, 0.5f);
                    for (int i = 0; i < 3; i++) { g.BeginPath(); g.Arc(70, 50, 12 + i * 10, -0.7f, 0.7f); g.Stroke(INK, 8); g.Stroke(i % 2 == 1 ? WHITE : K(0x9bd0ff), 3.5f); }
                    break;
                case "big_wave":
                    g.BeginPath(); M(g, 6, 82); B(g, 14, 40, 40, 16, 70, 18); B(g, 90, 20, 94, 44, 82, 50); B(g, 78, 40, 66, 38, 62, 46);
                    B(g, 66, 60, 72, 74, 94, 82); g.Close(); Shape(g, K(0x16b8d9), 5);
                    g.BeginPath(); M(g, 26, 62); B(g, 32, 46, 46, 36, 62, 34); g.Stroke(K(0x9ef0ff), 4);
                    g.BeginPath(); M(g, 70, 18); B(g, 90, 20, 94, 44, 82, 50); B(g, 84, 38, 78, 26, 64, 26); g.Close(); Shape(g, WHITE, 4);
                    foreach (var d in new[] { new Vector2(84, 66), new Vector2(74, 74), new Vector2(90, 76) }) Circle(g, d.x, d.y, 3.4f, WHITE, 3); break;
                case "ink_cloud":
                    g.BeginPath(); M(g, 24, 62); B(g, 8, 56, 12, 36, 28, 38); B(g, 28, 18, 54, 12, 62, 30); B(g, 78, 22, 92, 40, 82, 54); B(g, 96, 62, 82, 78, 68, 70); B(g, 56, 82, 36, 78, 24, 62); g.Close(); Shape(g, K(0x5b3fa8), 5);
                    Shine(g, 38, 36, 8, 4, -0.5f, 0.35f);
                    foreach (var d in new[] { new Vector3(28, 84, 6), new Vector3(50, 90, 4.5f), new Vector3(72, 86, 7), new Vector3(88, 80, 3.5f) }) Circle(g, d.x, d.y, d.z, K(0x2a1a55), 3);
                    Circle(g, 44, 52, 4, WHITE, 0); Circle(g, 60, 52, 4, WHITE, 0); break;
                case "magnet":
                    g.BeginPath(); g.Arc(50, 48, 28, Mathf.PI, 0f); g.LineTo(78, 78); g.LineTo(58, 78); g.LineTo(58, 50); g.Arc(50, 48, 8, 0f, Mathf.PI, true); g.LineTo(42, 78); g.LineTo(22, 78); g.Close(); Shape(g, K(0xe63946), 5);
                    Poly(g, K(0xf4f7fb), 4, 22, 66, 42, 66, 42, 80, 22, 80); Poly(g, K(0xf4f7fb), 4, 58, 66, 78, 66, 78, 80, 58, 80);
                    Shine(g, 36, 32, 9, 3.5f, -0.8f, 0.5f);
                    foreach (var d in new[] { new Vector2(20, 24), new Vector2(80, 22), new Vector2(50, 10) }) { Line(g, K(0xffd60a), 4, d.x - 5, d.y, d.x + 5, d.y); Line(g, K(0xffd60a), 4, d.x, d.y - 5, d.x, d.y + 5); }
                    break;
                case "hot_pie":
                    Ellipse(g, 50, 70, 40, 14, 0, K(0xc9ccd4), 5);
                    g.BeginPath(); M(g, 14, 66); B(g, 14, 30, 86, 30, 86, 66); g.Quad(50, 80, 14, 66); g.Close(); Shape(g, K(0xf0b252), 5);
                    Line(g, K(0xb8681e), 5, 28, 54, 50, 44, 72, 54); Line(g, K(0xb8681e), 4, 40, 66, 50, 46, 60, 66);
                    Circle(g, 50, 40, 6, K(0xd61f3f), 3);
                    foreach (float x in new[] { 34f, 50f, 66f }) { g.BeginPath(); M(g, x, 28); B(g, x - 8, 20, x + 8, 12, x, 2); g.Stroke(new Color(1, 1, 1, 0.85f), 5); }
                    break;
                case "ghost_run":
                    g.BeginPath(); M(g, 18, 86); g.LineTo(18, 46); B(g, 18, 12, 82, 12, 82, 46); g.LineTo(82, 86); g.LineTo(70, 74); g.LineTo(58, 86); g.LineTo(46, 74); g.LineTo(34, 86); g.LineTo(18, 86); g.Close(); Shape(g, K(0xeef3ff), 5);
                    Ellipse(g, 38, 44, 6, 9, 0, INK, 0); Ellipse(g, 62, 44, 6, 9, 0, INK, 0); Ellipse(g, 50, 62, 6, 4, 0, INK, 0);
                    Shine(g, 34, 28, 8, 4, -0.6f, 0.8f);
                    Line(g, K(0x9fb4ff), 4, 10, 36, 4, 30); Line(g, K(0x9fb4ff), 4, 90, 36, 96, 30); break;
                case "parrot":
                    Ellipse(g, 50, 64, 26, 28, 0, K(0x2fc65a), 5); Ellipse(g, 50, 70, 16, 18, 0, K(0xffd23a), 3);
                    Poly(g, K(0x1e88e5), 4, 34, 86, 46, 100, 54, 86); Poly(g, K(0xe63946), 4, 48, 86, 60, 100, 66, 86);
                    Circle(g, 54, 34, 21, K(0xe63946), 5);
                    Poly(g, K(0xe63946), 4, 38, 18, 32, 4, 46, 12); Poly(g, K(0xffd23a), 3, 48, 14, 48, 0, 58, 10);
                    Circle(g, 58, 32, 8, WHITE, 3); Circle(g, 60, 32, 3.5f, INK, 0);
                    g.BeginPath(); M(g, 68, 36); B(g, 90, 32, 92, 54, 74, 52); B(g, 74, 46, 70, 44, 68, 44); g.Close(); Shape(g, K(0xffe9a0), 4); break;
                default: Circle(g, 50, 50, 30, K(0xcccccc), 5); break;
            }
            g.Restore();
        }

        static void Crab(Cv g)
        {
            for (int si = 0; si < 2; si++)
            {
                float sx = si == 0 ? -1f : 1f;
                for (int i = 0; i < 3; i++) Line(g, INK, 5, 50 + sx * 18, 62 + i * 6, 50 + sx * 36, 70 + i * 6, 50 + sx * 40, 82 + i * 5);
                g.BeginPath(); M(g, 50 + sx * 22, 54); g.Quad(50 + sx * 36, 40, 50 + sx * 32, 24); g.Stroke(INK, 10);
                Line(g, K(0xff5a3a), 5, 50 + sx * 22, 54, 50 + sx * 36, 40, 50 + sx * 32, 24);
                // claw
                g.BeginPath(); M(g, 50 + sx * 26, 26); g.Quad(50 + sx * 44, 6, 50 + sx * 38, 22); g.Quad(50 + sx * 44, 28, 50 + sx * 30, 34); g.Close(); Shape(g, K(0xff5a3a), 5);
                Line(g, INK, 4, 50 + sx * 14, 40, 50 + sx * 14, 28); Circle(g, 50 + sx * 14, 24, 6, WHITE, 3); Circle(g, 50 + sx * 14, 24, 2.4f, INK, 0);
            }
            Ellipse(g, 50, 60, 28, 20, 0, K(0xff5a3a), 5); Shine(g, 40, 52, 10, 4, -0.3f, 0.5f);
            Line(g, INK, 3, 40, 66, 50, 70, 60, 66);
        }
    }

    /// <summary>A VisualElement that paints one icon with Painter2D (design box 100x100 scaled to the element's size).</summary>
    public sealed class ItemIconElement : VisualElement
    {
        string id; bool gray;
        public ItemIconElement(string icon = null)
        {
            pickingMode = PickingMode.Ignore; id = icon;
            generateVisualContent += Paint;
        }
        public string Icon { get { return id; } }
        public bool Gray { get { return gray; } set { if (gray != value) { gray = value; MarkDirtyRepaint(); } } }
        public void SetIcon(string icon) { if (icon == id) return; id = icon; MarkDirtyRepaint(); }
        void Paint(MeshGenerationContext mgc)
        {
            if (id == null) return;
            float size = Mathf.Min(contentRect.width, contentRect.height); if (size <= 1f) return;
            ItemIcons.Draw(mgc.painter2D, id, size, gray);
        }
    }
}
