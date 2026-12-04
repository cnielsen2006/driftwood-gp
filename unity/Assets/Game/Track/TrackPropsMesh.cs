// Geometry of the data-defined props (PropsDef, the JSON `props` block): measuring a part, estimating triangles and building one def into meshes.
//   PropGeo.Local(part, out lo, out hi)       the part's box in its own frame (false when the numbers are missing / not finite)       PropGeo.DefBounds(def, out lo, out hi)   the whole def, in def space
//   PropGeo.Tris(part)                        triangle estimate (quality independent; the validator sums it)                           PropGeo.ParseHex("#rrggbb", out hex)
//   var b = PropGeo.Build(def)                BuiltProp: lit (UNITY-space Mesher, ready for AppendTransformed), glow (emissive parts, drawn unlit) and halo sprites
// SPACE: the def is built in WEB space (Mesher.Web(): x = the viewer's right looking at the front from +z, y up, z toward the viewer = the front), exactly like the web theme prop
// builders, so Web() does the one x mirror and the result is not mirrored: sign text reads left to right for a viewer in front. Text advances along +x there.
// Round parts (cylinder, cone, sphere) are smoothed; boxes, roofs, wedges, arches, signs and every window / text quad stay flat shaded (two meshers, merged at the end).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public sealed class PropHalo { public Vector3 pos; public float size; public int color; }
    /// <summary>One built def: `lit` and `glow` are Unity-space Meshers (local origin at the def origin); halos are Unity-space positions.</summary>
    public sealed class BuiltProp { public Mesher lit, glow; public List<PropHalo> halos = new List<PropHalo>(); public int tris; }

    public static class PropGeo
    {
        const float D2R = Mathf.Deg2Rad, FaceOff = 0.04f;
        public const int MaxTextLen = 24, MaxTextLines = 3;
        public const int DefaultSides = 12;

        static bool Fin(float v) { return !float.IsNaN(v) && !float.IsInfinity(v); }

        public static bool ParseHex(string s, out int hex)
        {
            hex = 0xc8c8c8; if (s == null || s.Length != 7 || s[0] != '#') return false;
            int v = 0; for (int i = 1; i < 7; i++) { int c = s[i], d = c >= '0' && c <= '9' ? c - '0' : c >= 'a' && c <= 'f' ? c - 'a' + 10 : c >= 'A' && c <= 'F' ? c - 'A' + 10 : -1; if (d < 0) return false; v = v * 16 + d; }
            hex = v; return true;
        }
        static int Col(string s) { int h; ParseHex(s, out h); return h; }

        /// <summary>Extents (w, h, d) of the part's own box (base centre at the origin, y up); sphere: 2r or size; cylinder: 2 max(r, top). False when numbers are missing or not finite.</summary>
        public static bool Extents(PropPart p, out float w, out float h, out float d)
        {
            w = h = d = 0f;
            switch (p.shape)
            {
                case "cylinder": { if (!p.r.HasValue || !p.h.HasValue) return false; float rr = Mathf.Max(p.r.Value, p.top ?? 0f); w = d = 2f * rr; h = p.h.Value; break; }
                case "sphere":
                    if (p.size != null && p.size.Length == 3) { w = p.size[0]; h = p.size[1]; d = p.size[2]; }
                    else if (p.r.HasValue) { w = h = d = 2f * p.r.Value; } else return false;
                    break;
                case "sign": if (p.size == null || p.size.Length < 2) return false; w = p.size[0]; h = p.size[1]; d = p.size.Length > 2 ? p.size[2] : 0.2f; break;
                case "box": case "roof": case "wedge": case "arch": if (p.size == null || p.size.Length != 3) return false; w = p.size[0]; h = p.size[1]; d = p.size[2]; break;
                default: return false;
            }
            return Fin(w) && Fin(h) && Fin(d) && w >= 0f && h >= 0f && d >= 0f && p.at != null && p.at.Length == 3 && Fin(p.at[0]) && Fin(p.at[1]) && Fin(p.at[2]) && Fin(p.rot) && Fin(p.tilt);
        }

        /// <summary>The part's transform into def space: translate to `at`, yaw `rot` about y, then `tilt` about the part's x axis (web numbers).</summary>
        public static Matrix4x4 PartMatrix(PropPart p) { return new Xf { x = p.at[0], y = p.at[1], z = p.at[2], rx = p.tilt * D2R, ry = p.rot * D2R }.Matrix(); }

        /// <summary>Axis-aligned box of the part in def space (its 8 corners through PartMatrix).</summary>
        public static bool Local(PropPart p, out Vector3 lo, out Vector3 hi)
        {
            lo = hi = Vector3.zero; float w, h, d; if (!Extents(p, out w, out h, out d)) return false;
            var M = PartMatrix(p); lo = new Vector3(1e9f, 1e9f, 1e9f); hi = new Vector3(-1e9f, -1e9f, -1e9f);
            for (int i = 0; i < 8; i++)
            {
                var c = M.MultiplyPoint3x4(new Vector3((i & 1) == 0 ? -w / 2f : w / 2f, (i & 2) == 0 ? 0f : h, (i & 4) == 0 ? -d / 2f : d / 2f));
                lo = Vector3.Min(lo, c); hi = Vector3.Max(hi, c);
            }
            return true;
        }

        public static bool DefBounds(PropDef def, out Vector3 lo, out Vector3 hi)
        {
            lo = new Vector3(1e9f, 1e9f, 1e9f); hi = new Vector3(-1e9f, -1e9f, -1e9f); bool any = false;
            foreach (var p in def.parts) { Vector3 a, b; if (!Local(p, out a, out b)) continue; lo = Vector3.Min(lo, a); hi = Vector3.Max(hi, b); any = true; }
            if (!any) { lo = hi = Vector3.zero; }
            return any;
        }

        /// <summary>Arch dimensions: leg width, lintel height (defaults: 1 m clamped to a third of the width; 1.5 m clamped to a third of the height).</summary>
        public static void ArchDims(PropPart p, float w, float h, out float leg, out float beam)
        {
            leg = Mathf.Clamp(p.leg ?? Mathf.Min(1f, w / 3f), 0.05f, Mathf.Max(0.05f, w / 2.2f)); beam = Mathf.Clamp(p.beam ?? Mathf.Min(1.5f, h / 3f), 0.05f, Mathf.Max(0.05f, h * 0.8f));
        }

        public static int Lines(string text) { if (string.IsNullOrEmpty(text)) return 0; return text.Split('\n').Length; }

        /// <summary>Triangle estimate of a part (quality independent: a sphere counts 160, a cylinder 4 per side).</summary>
        public static int Tris(PropPart p)
        {
            int n = 0; int sides = p.sides > 0 ? Mathf.Clamp(p.sides, 3, 24) : DefaultSides; int bands = p.stripes != null ? Mathf.Clamp(p.stripes.count, 1, 64) : 1;
            switch (p.shape)
            {
                case "box": n = 12 * bands; break;
                case "cylinder": n = 4 * sides * (bands > 1 ? bands : 1); break;
                case "sphere": n = 160; break;
                case "roof": case "wedge": n = 12; break;
                case "arch": n = 36; break;
                case "sign": n = 12; break;
            }
            if (p.windows != null && p.shape == "box") n += 2 * Mathf.Clamp(p.windows.cols, 0, 64) * Mathf.Clamp(p.windows.rows, 0, 64) * (p.windows.faces == "front" ? 1 : p.windows.faces == "frontback" ? 2 : 4);
            if (!string.IsNullOrEmpty(p.text) && (p.shape == "sign" || p.shape == "arch")) n += Mathf.Min(p.text.Length, 72) * 30 * (p.both ? 2 : 1);
            return n;
        }
        public static int Tris(PropDef def) { int n = 0; foreach (var p in def.parts) n += Tris(p); return n; }

        // ---------------------------------------------------------------- solids (convex, built from faces; every triangle is turned to face away from the centroid)
        static Vector3[] Solid(Vector3[] v, int[][] faces)
        {
            var c = Vector3.zero; foreach (var p in v) c += p; c /= v.Length; var o = new List<Vector3>();
            foreach (var f in faces)
                for (int i = 1; i + 1 < f.Length; i++)
                {
                    Vector3 a = v[f[0]], b = v[f[i]], d = v[f[i + 1]]; var cr = Vector3.Cross(b - a, d - a);
                    if (cr.sqrMagnitude < 1e-14f) continue;
                    if (Vector3.Dot(cr, (a + b + d) / 3f - c) < 0f) { o.Add(a); o.Add(d); o.Add(b); } else { o.Add(a); o.Add(b); o.Add(d); }
                }
            return o.ToArray();
        }

        /// <summary>Roof / wedge solids in the part frame (base on y = 0, centred on x and z). gable: ridge along x; hip: ridge along the longer side; shed: high edge at the back (-z); wedge: high edge at the front (+z).</summary>
        static Vector3[] RoofTris(string kind, float w, float h, float d)
        {
            float x = w / 2f, z = d / 2f;
            var b = new[] { new Vector3(-x, 0, -z), new Vector3(x, 0, -z), new Vector3(x, 0, z), new Vector3(-x, 0, z) };     // b0 back-left, b1 back-right, b2 front-right, b3 front-left
            switch (kind)
            {
                case "shed": return Solid(new[] { b[0], b[1], b[2], b[3], new Vector3(-x, h, -z), new Vector3(x, h, -z) }, new[] { new[] { 0, 1, 2, 3 }, new[] { 0, 1, 5, 4 }, new[] { 4, 5, 2, 3 }, new[] { 0, 3, 4 }, new[] { 1, 2, 5 } });
                case "wedge": return Solid(new[] { b[0], b[1], b[2], b[3], new Vector3(-x, h, z), new Vector3(x, h, z) }, new[] { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 5, 4 }, new[] { 0, 1, 5, 4 }, new[] { 0, 3, 4 }, new[] { 1, 2, 5 } });
                case "hip":
                    if (d > w + 1e-4f)      // ridge along z: build the transposed roof and turn it a quarter
                    {
                        var t = RoofTris("hip", d, h, w); for (int i = 0; i < t.Length; i++) t[i] = new Vector3(t[i].z, t[i].y, -t[i].x); return t;
                    }
                    else
                    {
                        float r = (w - d) / 2f;
                        return Solid(new[] { b[0], b[1], b[2], b[3], new Vector3(-r, h, 0), new Vector3(r, h, 0) }, new[] { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 5, 4 }, new[] { 0, 1, 5, 4 }, new[] { 0, 3, 4 }, new[] { 1, 2, 5 } });
                    }
                default: return Solid(new[] { b[0], b[1], b[2], b[3], new Vector3(-x, h, 0), new Vector3(x, h, 0) }, new[] { new[] { 0, 1, 2, 3 }, new[] { 3, 2, 5, 4 }, new[] { 0, 1, 5, 4 }, new[] { 0, 3, 4 }, new[] { 1, 2, 5 } });      // gable
            }
        }

        // ---------------------------------------------------------------- the builder
        sealed class Ctx { public Mesher smooth, flat, glow; public List<PropHalo> halos; public Matrix4x4 M; public PropPart p; public int partIndex; public int hex; public Mesher Flat { get { return p.emissive ? glow : flat; } } }

        public static BuiltProp Build(PropDef def)
        {
            var smooth = Mesher.Web(); var flat = Mesher.Web(); flat.crease = 0f; var glow = Mesher.Web(); glow.crease = 0f; var halos = new List<PropHalo>();
            for (int i = 0; i < def.parts.Count; i++)
            {
                var p = def.parts[i]; float w, h, d; if (!Extents(p, out w, out h, out d)) continue;
                var c = new Ctx { smooth = smooth, flat = flat, glow = glow, halos = halos, M = PartMatrix(p), p = p, partIndex = i, hex = Col(p.color) };
                try { BuildPart(c, w, h, d); } catch (Exception) { /* a bad part never breaks the scene */ }
                if (p.emissive) { var mid = c.M.MultiplyPoint3x4(new Vector3(0f, h / 2f, 0f)); halos.Add(new PropHalo { pos = new Vector3(-mid.x, mid.y, mid.z), size = Mathf.Clamp(Mathf.Max(w, h, d) * 1.6f, 1f, 9f), color = c.hex }); }
            }
            var b = new BuiltProp { lit = new Mesher(), glow = new Mesher(), halos = halos };
            b.lit.AppendTransformed(smooth, Matrix4x4.identity, Color.white); b.lit.AppendTransformed(flat, Matrix4x4.identity, Color.white); b.glow.AppendTransformed(glow, Matrix4x4.identity, Color.white);
            b.tris = b.lit.Triangles + b.glow.Triangles; return b;
        }

        static Matrix4x4 L(Ctx c, Vector3 pos, Vector3 scale) { return c.M * Matrix4x4.TRS(pos, Quaternion.identity, scale); }

        static void BuildPart(Ctx c, float w, float h, float d)
        {
            var p = c.p; var tgt = c.Flat; var st = p.stripes;
            switch (p.shape)
            {
                case "box":
                    if (st != null && st.count > 1) StripedBox(c, w, h, d, tgt); else tgt.Add(Prim.Box(w, h, d), c.M * Matrix4x4.Translate(new Vector3(0, h / 2f, 0)), c.hex);
                    if (p.windows != null) Windows(c, w, h, d);
                    break;
                case "cylinder":
                {
                    int sides = p.sides > 0 ? Mathf.Clamp(p.sides, 3, 24) : DefaultSides; int seg = sides < 5 || Mesher.Tess <= 1 ? sides : Mathf.Min(24, sides * Mesher.Tess);
                    float r0 = p.r.Value, r1 = p.top ?? r0; var dst = p.emissive ? c.glow : c.smooth;
                    if (st != null && st.count > 1 && (st.axis ?? "y") == "y")
                        for (int k = 0; k < st.count; k++)
                        {
                            float t0 = (float)k / st.count, t1 = (float)(k + 1) / st.count;
                            dst.Add(Prim.Cylinder(Mathf.Lerp(r0, r1, t1), Mathf.Lerp(r0, r1, t0), h / st.count, seg), c.M * Matrix4x4.Translate(new Vector3(0, h * (t0 + t1) / 2f, 0)), k % 2 == 0 ? c.hex : Col(st.color));
                        }
                    else dst.Add(Prim.Cylinder(r1, r0, h, seg), c.M * Matrix4x4.Translate(new Vector3(0, h / 2f, 0)), c.hex);
                    break;
                }
                case "sphere":
                    (p.emissive ? c.glow : c.smooth).Add(Prim.Sphere(1f, Mesher.Tess <= 1 ? 8 : Mathf.Min(24, 8 * Mesher.Tess), Mesher.Tess <= 1 ? 6 : Mathf.Min(16, 6 * Mesher.Tess)), L(c, new Vector3(0, h / 2f, 0), new Vector3(w / 2f, h / 2f, d / 2f)), c.hex);
                    break;
                case "roof":
                    if (p.style == "flat") tgt.Add(Prim.Box(w, h, d), c.M * Matrix4x4.Translate(new Vector3(0, h / 2f, 0)), c.hex);
                    else tgt.Add(RoofTris(p.style ?? "gable", w, h, d), c.M, c.hex);
                    break;
                case "wedge": tgt.Add(RoofTris("wedge", w, h, d), c.M, c.hex); break;
                case "arch":
                {
                    float leg, beam; ArchDims(p, w, h, out leg, out beam); float lx = w / 2f - leg / 2f;
                    tgt.Add(Prim.Box(leg, h - beam, d), c.M * Matrix4x4.Translate(new Vector3(-lx, (h - beam) / 2f, 0)), c.hex);
                    tgt.Add(Prim.Box(leg, h - beam, d), c.M * Matrix4x4.Translate(new Vector3(lx, (h - beam) / 2f, 0)), c.hex);
                    tgt.Add(Prim.Box(w, beam, d), c.M * Matrix4x4.Translate(new Vector3(0, h - beam / 2f, 0)), c.hex);
                    if (!string.IsNullOrEmpty(p.text)) Label(c, p.text, 0f, h - beam / 2f, d / 2f, w - 0.6f, beam - 0.3f);
                    break;
                }
                case "sign":
                    tgt.Add(Prim.Box(w, h, d), c.M * Matrix4x4.Translate(new Vector3(0, h / 2f, 0)), c.hex);
                    if (!string.IsNullOrEmpty(p.text)) Label(c, p.text, 0f, h / 2f, d / 2f, w * 0.92f, h * 0.84f);
                    break;
            }
        }

        static void StripedBox(Ctx c, float w, float h, float d, Mesher tgt)
        {
            var st = c.p.stripes; int n = Mathf.Clamp(st.count, 2, 64); string ax = st.axis ?? "y"; int second = Col(st.color);
            for (int k = 0; k < n; k++)
            {
                float t0 = (float)k / n, t1 = (float)(k + 1) / n, mid = (t0 + t1) / 2f - 0.5f, len = 1f / n; int hex = k % 2 == 0 ? c.hex : second;
                if (ax == "x") tgt.Add(Prim.Box(w * len, h, d), c.M * Matrix4x4.Translate(new Vector3(w * mid, h / 2f, 0)), hex);
                else if (ax == "z") tgt.Add(Prim.Box(w, h, d * len), c.M * Matrix4x4.Translate(new Vector3(0, h / 2f, d * mid)), hex);
                else tgt.Add(Prim.Box(w, h * len, d), c.M * Matrix4x4.Translate(new Vector3(0, h * (t0 + t1) / 2f, 0)), hex);
            }
        }

        static float Hash(float a, float b, float s) { return (float)Prim.Hash3(a + s * 0.37f, b, s); }

        static void Quad(Ctx c, Mesher m, Vector3 a, Vector3 b, Vector3 cc, Vector3 dd, int hex, Vector3 n)
        {
            m.Quad(c.M.MultiplyPoint3x4(a), c.M.MultiplyPoint3x4(b), c.M.MultiplyPoint3x4(cc), c.M.MultiplyPoint3x4(dd), hex, c.M.MultiplyVector(n));
        }

        /// <summary>Window panes on the side faces of a box: cols x rows per face; the `lit` share glows (drawn in the glow mesher).</summary>
        static void Windows(Ctx c, float w, float h, float d)
        {
            var W = c.p.windows; int cols = Mathf.Clamp(W.cols, 0, 64), rows = Mathf.Clamp(W.rows, 0, 64); if (cols == 0 || rows == 0) return;
            int dark = Col(W.color), litc = Col(W.litColor); string faces = W.faces ?? "all"; int nf = faces == "front" ? 1 : faces == "frontback" ? 2 : 4;
            for (int f = 0; f < nf; f++)
            {
                // face f: front (+z), back (-z), right (+x), left (-x): normal n, tangent u (along the face), face width fw, centre of the face at height 0
                Vector3 n, u; float fw;
                switch (f) { case 0: n = Vector3.forward; u = Vector3.right; fw = w; break; case 1: n = Vector3.back; u = Vector3.left; fw = w; break; case 2: n = Vector3.right; u = Vector3.back; fw = d; break; default: n = Vector3.left; u = Vector3.forward; fw = d; break; }
                float half = (f < 2 ? d : w) / 2f + FaceOff; float cw = fw / cols, ch = h / rows, ww = cw * 0.6f, hh = ch * 0.55f;
                for (int r = 0; r < rows; r++)
                    for (int k = 0; k < cols; k++)
                    {
                        float cx = ((k + 0.5f) / cols - 0.5f) * fw, cy = (r + 0.5f) * ch; bool lit = W.lit > 0f && Hash(k * 7 + f, r * 13 + c.partIndex, 3f) < W.lit;
                        Vector3 ctr = n * half + u * cx + Vector3.up * cy, du = u * (ww / 2f), dv = Vector3.up * (hh / 2f);
                        Quad(c, lit ? c.glow : c.flat, ctr - du - dv, ctr + du - dv, ctr - du + dv, ctr + du + dv, lit ? litc : dark, n);
                    }
            }
        }

        // ---------------------------------------------------------------- text (PixelFont 5x7 glyphs as one quad per horizontal run of lit cells)
        /// <summary>Text centred on (cx, cy) of the +z face at depth z, fitted into maxW x maxH; `both` also writes it on the back (-z) face, read from behind.</summary>
        static void Label(Ctx c, string text, float cx, float cy, float z, float maxW, float maxH)
        {
            var lines = text.Split('\n'); if (lines.Length > MaxTextLines) Array.Resize(ref lines, MaxTextLines);
            int mc = 1; foreach (var s in lines) mc = Mathf.Max(mc, PixelFont.Cells(s)); int rows = 7 * lines.Length + 2 * (lines.Length - 1);
            float px = Mathf.Min(maxW / mc, maxH / rows); if (px <= 0f) return;
            int ink; if (!ParseHex(c.p.ink, out ink)) ink = Luma(c.hex) > 0.45f ? 0x1c1f26 : 0xffffff;
            var dst = c.p.emissive ? c.glow : c.flat; float top = cy + rows * px * 0.5f; float zf = z + FaceOff, zb = -(z + FaceOff);
            for (int i = 0; i < lines.Length; i++)
            {
                string s = lines[i]; if (s.Length > MaxTextLen) s = s.Substring(0, MaxTextLen); float wd = PixelFont.Cells(s) * px, y0 = top - (9 * i + 7) * px;
                TextRun(c, dst, s, new Vector3(cx - wd / 2f, y0, zf), Vector3.right, px, ink, Vector3.forward);
                if (c.p.both) TextRun(c, dst, s, new Vector3(cx + wd / 2f, y0, zb), Vector3.left, px, ink, Vector3.back);
            }
        }

        static float Luma(int hex) { return (0.2126f * ((hex >> 16) & 255) + 0.7152f * ((hex >> 8) & 255) + 0.0722f * (hex & 255)) / 255f; }

        /// <summary>Text as geometry. origin = bottom-left of the block as the reader sees it, `right` = the reading direction, up = +y; coordinates in part space.</summary>
        static void TextRun(Ctx c, Mesher m, string text, Vector3 origin, Vector3 right, float px, int color, Vector3 n)
        {
            int w = PixelFont.Cells(text); var mask = PixelFont.Mask(text, w, 7, 1f, 0f, 0f); var up = Vector3.up; Vector3 dy = up * px;
            for (int ry = 0; ry < 7; ry++)
            {
                float y0 = (6 - ry) * px; int x = 0;
                while (x < w)
                {
                    if (mask[ry * w + x] < 0.5f) { x++; continue; }
                    int e = x; while (e < w && mask[ry * w + e] >= 0.5f) e++;
                    Vector3 p00 = origin + right * (x * px) + up * y0, p10 = origin + right * (e * px) + up * y0;
                    Quad(c, m, p00, p10, p00 + dy, p10 + dy, color, n);
                    x = e;
                }
            }
        }
    }
}
