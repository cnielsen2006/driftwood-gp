// TrackThumb: procedural track thumbnails - the track outline tinted by theme, drawn vector-sharp with Painter2D (port of src/ui/menus/thumbs.js).
// Unavailable tracks (no data yet) get a friendly wobbly loop with a "?".
//   var el = new TrackThumb(trackId);        // sized by the caller (aspect 16:10 is the design; other aspects crop like object-fit: cover)
//   var el = new TrackThumb(def);            // any TrackDef, registered or not (the Track Designer's draft); el.SetDef(other) redraws it in place
// A track with a `props` block gets a small mark per placed prop (footprint centre; computed once per def, so ordinary tracks pay nothing).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public sealed class ThemePal
    {
        public string name; public Color skyTop, skyBot, ground, ground2, road, accent; public string deco;
        public ThemePal(string name, int s0, int s1, int ground, int ground2, int road, int accent, string deco)
        {
            this.name = name; skyTop = Hex.Srgb(s0); skyBot = Hex.Srgb(s1); this.ground = Hex.Srgb(ground); this.ground2 = Hex.Srgb(ground2); this.road = Hex.Srgb(road); this.accent = Hex.Srgb(accent); this.deco = deco;
        }
    }

    public static class ThemePals
    {
        static readonly Dictionary<string, ThemePal> pals = new Dictionary<string, ThemePal>
        {
            { "beach", new ThemePal("Beach", 0x7fd8f5, 0xc9f0ff, 0xf4d58d, 0xe8c070, 0x6a7185, 0xff7a1a, "sun") },
            { "jungle", new ThemePal("Jungle", 0x4fb36a, 0xbfe58a, 0x2f8a3c, 0x256f31, 0x8a7a5a, 0xffd60a, "leaves") },
            { "night", new ThemePal("Night", 0x1b1646, 0x5a2a86, 0x2a2160, 0x1f1850, 0x4a4a78, 0xff4fd8, "stars") },
            { "volcano", new ThemePal("Volcano", 0x5a1a14, 0xe0501c, 0x3b2420, 0x2c1a17, 0x6d5a52, 0xffb703, "embers") },
            { "ice", new ThemePal("Ice", 0xb5e3ff, 0xf2fbff, 0xe4f4ff, 0xcfe8f7, 0x7da0bd, 0x16b8d9, "snow") },
            { "reef", new ThemePal("Reef", 0x0a6f93, 0x35c7c0, 0x0d8aa3, 0x0b6f86, 0x7a8fa0, 0xff8a5b, "bubbles") },
            { "minigolf", new ThemePal("Mini Golf", 0x6fc8f2, 0xd6f3ff, 0x3fae4a, 0x2f9440, 0x2c8a5a, 0xff4f6d, "sun") },
            { "seaside", new ThemePal("Seaside", 0x4fb4ee, 0xffe6c2, 0xf3e3c0, 0xe2c79a, 0x6f7480, 0xd9552b, "sun") },
            { "redwood", new ThemePal("Redwood", 0x8fbf9a, 0xe9f0c8, 0x4a3524, 0x3a2a1c, 0x7a6650, 0xff9f1c, "leaves") },
            { "city", new ThemePal("City", 0x3f86d8, 0xdbe8f2, 0x8e8c86, 0x6e7076, 0x45474c, 0xf2c230, "sun") },
        };
        public static ThemePal Get(string id) { ThemePal p; return id != null && pals.TryGetValue(id, out p) ? p : pals["beach"]; }
    }

    public sealed class TrackThumb : VisualElement
    {
        string trackId; ThemePal pal; Vector2[] pts, marks; readonly bool known; bool gray;
        const float W = 320f, H = 200f;

        public TrackThumb(string trackId)
        {
            this.trackId = trackId; pickingMode = PickingMode.Ignore; style.overflow = Overflow.Hidden;
            var info = TrackRegistry.Info(trackId); pal = ThemePals.Get(info != null ? info.theme : null);
            known = TrackRegistry.Has(trackId);
            pts = Outline(known ? TrackRegistry.Get(trackId) : null, 160); marks = known ? PropMarks(TrackRegistry.Get(trackId)) : null;
            generateVisualContent += Draw;
            if (!known)
            {
                var q = MK.Txt("?", 40f, MK.Sun, 0.5f); q.style.position = Position.Absolute; q.style.left = 0; q.style.right = 0; q.style.top = new StyleLength(new Length(22f, LengthUnit.Percent)); Add(q);
            }
        }

        /// <summary>A thumbnail of a track that need not be registered (null draws the "?" loop).</summary>
        public TrackThumb(TrackDef def)
        {
            pickingMode = PickingMode.Ignore; style.overflow = Overflow.Hidden; known = true; generateVisualContent += Draw; SetDef(def);
        }

        public void SetDef(TrackDef def)
        {
            trackId = def != null && def.id != null ? def.id : "draft"; pal = ThemePals.Get(def != null ? def.theme : null); pts = Outline(def, 160); marks = PropMarks(def); MarkDirtyRepaint();
        }

        /// <summary>Web (x, z) of every placed designer prop (null when the track has none).</summary>
        static Vector2[] PropMarks(TrackDef def)
        {
            var P = TrackProps.Of(def); if (P == null || P.place.Count == 0) return null;
            try { var l = new List<Vector2>(); foreach (var o in TrackProps.Instances(new Track(def), P, 150)) l.Add(new Vector2(-o.x, o.z)); return l.ToArray(); } catch (Exception) { return null; }
        }

        // ------------------------------------------------------------------ outline: three.js centripetal Catmull-Rom through the control points (x, z in web coordinates)
        static Vector2 Cr(Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, float t)
        {
            float dt0 = Mathf.Pow((p1 - p0).sqrMagnitude, 0.25f), dt1 = Mathf.Pow((p2 - p1).sqrMagnitude, 0.25f), dt2 = Mathf.Pow((p3 - p2).sqrMagnitude, 0.25f);
            if (dt1 < 1e-4f) dt1 = 1f; if (dt0 < 1e-4f) dt0 = dt1; if (dt2 < 1e-4f) dt2 = dt1;
            Vector2 t1 = ((p1 - p0) / dt0 - (p2 - p0) / (dt0 + dt1) + (p2 - p1) / dt1) * dt1;
            Vector2 t2 = ((p2 - p1) / dt1 - (p3 - p1) / (dt1 + dt2) + (p3 - p2) / dt2) * dt1;
            Vector2 c2 = -3f * p1 + 3f * p2 - 2f * t1 - t2, c3 = 2f * p1 - 2f * p2 + t1 + t2;
            return p1 + t1 * t + c2 * t * t + c3 * t * t * t;
        }

        public static Vector2[] Outline(TrackDef def, int n)
        {
            var o = new List<Vector2>();
            if (def != null && def.points != null && def.points.Length > 3)
            {
                int L = def.points.Length; var P = new Vector2[L]; for (int i = 0; i < L; i++) P[i] = new Vector2(def.points[i].x, def.points[i].z);
                for (int i = 0; i <= n; i++)
                {
                    float p = (float)i / n * L; int ip = Mathf.FloorToInt(p); float w = p - ip; if (ip >= L) { ip = L - 1; w = 1f; }
                    Func<int, Vector2> at = k => P[((k % L) + L) % L];
                    o.Add(Cr(at(ip - 1), at(ip), at(ip + 1), at(ip + 2), w));
                }
            }
            else
            {
                for (int i = 0; i < n; i++) { float a = (float)i / n * Mathf.PI * 2f; float r = 1f + 0.28f * Mathf.Sin(a * 3f + 1f) + 0.12f * Mathf.Cos(a * 5f); o.Add(new Vector2(Mathf.Cos(a) * r * 1.4f, Mathf.Sin(a) * r)); }
            }
            return o.ToArray();
        }

        // ------------------------------------------------------------------ drawing
        float k, ox, oy;
        Vector2 V(float x, float y) { return new Vector2(ox + x * k, oy + y * k); }

        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect; if (r.width < 2f || r.height < 2f) return;
            k = Mathf.Max(r.width / W, r.height / H); ox = r.x + (r.width - W * k) / 2f; oy = r.y + (r.height - H * k) / 2f;
            var p = mgc.painter2D; p.lineJoin = LineJoin.Round; p.lineCap = LineCap.Round;
            // sky
            int bands = 20;
            for (int i = 0; i < bands; i++)
            {
                float y0 = H * i / bands, y1 = H * (i + 1) / bands + 0.6f; p.fillColor = Color.Lerp(pal.skyTop, pal.skyBot, (i + 0.5f) / bands);
                Poly(p, new[] { V(-4, y0), V(W + 4, y0), V(W + 4, y1), V(-4, y1) }); p.Fill();
            }
            // ground blob
            Ellipse(p, W / 2f, H * 0.56f, W * 0.47f, H * 0.42f); p.fillColor = pal.ground; p.Fill(); p.strokeColor = pal.ground2; p.lineWidth = 5f * k; p.Stroke();
            Decorate(p);
            // outline fit
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
            foreach (var q in pts) { x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.y); z1 = Mathf.Max(z1, q.y); }
            float pad = 26f, sc = Mathf.Min((W - pad * 2f) / (x1 - x0), (H - pad * 2f) / (z1 - z0));
            float cx = (W - (x1 - x0) * sc) / 2f - x0 * sc, cy = (H - (z1 - z0) * sc) / 2f - z0 * sc;
            var line = new Vector2[pts.Length]; for (int i = 0; i < pts.Length; i++) line[i] = V(pts[i].x * sc + cx, pts[i].y * sc + cy);
            Stroke(p, line, new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.35f), 15f * k, V(0, 4) - V(0, 0));
            Stroke(p, line, MK.Ink, 15f * k, Vector2.zero);
            Stroke(p, line, MK.Paper, 10f * k, Vector2.zero);
            Stroke(p, line, pal.road, 6.5f * k, Vector2.zero);
            Dashed(p, line, new Color(1, 1, 1, 0.55f), 1.6f * k, 5f * k, 6f * k);
            if (marks != null) { p.fillColor = pal.accent; p.strokeColor = MK.Ink; p.lineWidth = 1.2f * k; foreach (var m in marks) { Circle(p, m.x * sc + cx, m.y * sc + cy, 2.4f); p.Fill(); p.Stroke(); } }
            // start / finish gate
            Vector2 s = line[0], t = line[Mathf.Min(2, line.Length - 1)]; float ang = Mathf.Atan2(t.y - s.y, t.x - s.x);
            Func<float, float, Vector2> G = (gx, gy) => s + new Vector2(Mathf.Cos(ang) * gx * k - Mathf.Sin(ang) * gy * k, Mathf.Sin(ang) * gx * k + Mathf.Cos(ang) * gy * k);
            Poly(p, new[] { G(-2.5f, -9f), G(2.5f, -9f), G(2.5f, 9f), G(-2.5f, 9f) }); p.fillColor = Color.white; p.Fill(); p.strokeColor = MK.Ink; p.lineWidth = 3f * k; p.Stroke();
            p.fillColor = MK.Ink;
            Poly(p, new[] { G(-2.5f, -9f), G(2.5f, -9f), G(2.5f, -3f), G(-2.5f, -3f) }); p.Fill();
            Poly(p, new[] { G(-2.5f, 3f), G(2.5f, 3f), G(2.5f, 9f), G(-2.5f, 9f) }); p.Fill();
        }

        void Poly(Painter2D p, Vector2[] v) { p.BeginPath(); p.MoveTo(v[0]); for (int i = 1; i < v.Length; i++) p.LineTo(v[i]); p.ClosePath(); }

        void Ellipse(Painter2D p, float cx, float cy, float rx, float ry, float rot = 0f)
        {
            p.BeginPath(); const int N = 40; float cr = Mathf.Cos(rot), sr = Mathf.Sin(rot);
            for (int i = 0; i <= N; i++)
            {
                float a = (float)i / N * Mathf.PI * 2f; float ex = Mathf.Cos(a) * rx, ey = Mathf.Sin(a) * ry; var q = V(cx + ex * cr - ey * sr, cy + ex * sr + ey * cr);
                if (i == 0) p.MoveTo(q); else p.LineTo(q);
            }
            p.ClosePath();
        }

        void Circle(Painter2D p, float cx, float cy, float r) { Ellipse(p, cx, cy, r, r); }

        void Stroke(Painter2D p, Vector2[] line, Color c, float w, Vector2 off)
        {
            p.strokeColor = c; p.lineWidth = w; p.BeginPath(); p.MoveTo(line[0] + off); for (int i = 1; i < line.Length; i++) p.LineTo(line[i] + off); p.ClosePath(); p.Stroke();
        }

        void Dashed(Painter2D p, Vector2[] line, Color c, float w, float dash, float gap)
        {
            p.strokeColor = c; p.lineWidth = w; float acc = 0f; bool on = true; float lim = dash;
            for (int i = 0; i < line.Length; i++)
            {
                Vector2 a = line[i], b = line[(i + 1) % line.Length]; float len = (b - a).magnitude; if (len < 1e-4f) continue; float pos = 0f;
                while (pos < len)
                {
                    float seg = Mathf.Min(lim - acc, len - pos);
                    if (on) { p.BeginPath(); p.MoveTo(a + (b - a) * (pos / len)); p.LineTo(a + (b - a) * ((pos + seg) / len)); p.Stroke(); }
                    pos += seg; acc += seg; if (acc >= lim - 1e-4f) { acc = 0f; on = !on; lim = on ? dash : gap; }
                }
            }
        }

        void Decorate(Painter2D p)
        {
            uint seed = (uint)(trackId.Length * 977 + 13); Func<float> R = () => { seed = (uint)((seed * 16807UL) % 2147483647UL); return seed / 2147483647f; };
            switch (pal.deco)
            {
                case "sun":
                    {
                        // soft glow (rings) + sun disc
                        for (int i = 6; i >= 1; i--) { Circle(p, W * 0.84f, H * 0.2f, 12f + i * 8f); p.fillColor = new Color(1f, 0.88f, 0.4f, 0.10f); p.Fill(); }
                        Circle(p, W * 0.84f, H * 0.2f, 17f); p.fillColor = MK.Sun; p.Fill(); p.strokeColor = MK.Ink; p.lineWidth = 4f * k; p.Stroke();
                        p.strokeColor = new Color(1, 1, 1, 0.55f); p.lineWidth = 5f * k;
                        for (int i = 0; i < 3; i++)
                        {
                            float y = H * (0.8f + i * 0.07f); p.BeginPath(); p.MoveTo(V(10 + i * 22, y)); p.BezierCurveTo(V(40 + i * 22, y - 8), V(60 + i * 22, y + 8), V(90 + i * 22, y)); p.Stroke();
                        }
                        break;
                    }
                case "leaves":
                    p.fillColor = new Color(20 / 255f, 90 / 255f, 40 / 255f, 0.55f);
                    for (int i = 0; i < 14; i++) { float x = R() * W, y = R() * H, s = 14 + R() * 26; Ellipse(p, x, y, s, s * 0.45f, R() * 3f); p.Fill(); }
                    p.fillColor = new Color(190 / 255f, 240 / 255f, 120 / 255f, 0.35f);
                    for (int i = 0; i < 8; i++) { float x = R() * W, y = R() * H, s = 8 + R() * 14; Ellipse(p, x, y, s, s * 0.4f, R() * 3f); p.Fill(); }
                    break;
                case "stars":
                    for (int i = 0; i < 46; i++) { p.fillColor = new Color(1, 1, 1, 0.4f + R() * 0.6f); float s = 1 + R() * 2.4f, x = R() * W, y = R() * H; Poly(p, new[] { V(x, y), V(x + s, y), V(x + s, y + s), V(x, y + s) }); p.Fill(); }
                    p.fillColor = new Color(1f, 79 / 255f, 216 / 255f, 0.35f); Circle(p, W * 0.16f, H * 0.82f, 30f); p.Fill();
                    p.fillColor = new Color(80 / 255f, 220 / 255f, 1f, 0.3f); Circle(p, W * 0.9f, H * 0.25f, 22f); p.Fill();
                    break;
                case "embers":
                    for (int i = 6; i >= 1; i--) { Ellipse(p, W * 0.5f, H * 1.05f, W * 0.1f * i, H * 0.12f * i); p.fillColor = new Color(1f, 0.66f, 0.16f, 0.14f); p.Fill(); }
                    for (int i = 0; i < 26; i++) { p.fillColor = new Color(1f, (160 + (int)(R() * 80)) / 255f, 40 / 255f, 0.4f + R() * 0.6f); Circle(p, R() * W, R() * H, 1 + R() * 2.4f); p.Fill(); }
                    break;
                case "snow":
                    p.fillColor = new Color(1, 1, 1, 0.95f);
                    for (int i = 0; i < 34; i++) { Circle(p, R() * W, R() * H, 1.4f + R() * 3f); p.Fill(); }
                    p.fillColor = new Color(120 / 255f, 190 / 255f, 230 / 255f, 0.35f);
                    Poly(p, new[] { V(0, H), V(W * 0.2f, H * 0.78f), V(W * 0.34f, H) }); p.Fill();
                    Poly(p, new[] { V(W * 0.7f, H), V(W * 0.86f, H * 0.74f), V(W, H) }); p.Fill();
                    break;
                case "bubbles":
                    for (int i = 0; i < 18; i++) { Circle(p, R() * W, R() * H, 3 + R() * 9); p.fillColor = new Color(1, 1, 1, 0.14f); p.Fill(); p.strokeColor = new Color(1, 1, 1, 0.65f); p.lineWidth = 2.5f * k; p.Stroke(); }
                    p.fillColor = new Color(1f, 138 / 255f, 91 / 255f, 0.5f);
                    for (int i = 0; i < 5; i++) { Ellipse(p, W * (0.1f + i * 0.2f), H * 0.96f, 14, 9); p.Fill(); }
                    break;
            }
        }
    }
}
