// Seaside theme, part 1: roof / facade helpers and the town building builders (Mesher.Web(): +Z = the front, the side that faces the road; origin = centre of the footprint at
// ground level; every building has a foundation box that reaches 1.6 m below the origin, so it stands on a slope).
// Facade helpers work on an `Fc` (a face frame: origin, horizontal axis u, outward normal n): flat arched / rectangular overlays are drawn slightly in front of the wall.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static partial class SeasideTheme
    {
        // ---------------------------------------------------------------- palette
        static readonly int[] WALL = { 0xf8f2e6, 0xf3e6c8, 0xedd3a4, 0xf0cdb4, 0xf6ebbd, 0xeadfc4 };
        static readonly int[] DOOR = { 0x2f6f73, 0x2a4a7a, 0x56703a, 0x6a4328, 0x8a2f2a, 0x3d6f8a };
        static readonly int[] AWN = { 0xc4532d, 0x2f6f9a, 0x3a8a5a, 0xd6a12a, 0x8a3a6a };
        const int TILE_A = 0xc0472a, TILE_B = 0xac3a21, TRIM = 0xfbf7ee, IRON = 0x2a2a30, DARK = 0x3a2c28, GLASS = 0x6f93a6, PLINTH = 0xd2c7ae, BOUG = 0xd8287c, BOUG2 = 0xee5aa0, LEAFG = 0x3f8a3f, WOOD = 0x6a4328;

        // ---------------------------------------------------------------- geometry helpers
        /// <summary>Triangle with the winding fixed so that it faces `n` (web / right-handed, CCW seen from outside).</summary>
        static void T3(Mesher m, Vector3 a, Vector3 b, Vector3 c, int col, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) m.Tri(a, c, b, col); else m.Tri(a, b, c, col);
        }

        /// <summary>A face frame: point (x along u, y up, off along the outward normal n) relative to the face centre o.</summary>
        struct Fc
        {
            public Vector3 o, u, n;
            public Fc(Vector3 o, Vector3 n) { this.o = o; this.n = n; u = Vector3.Cross(Vector3.up, n); }
            public Vector3 P(float x, float y, float off = 0f) { return o + u * x + new Vector3(0f, y, 0f) + n * off; }
        }
        /// <summary>Front face (+z) of a body of depth d centred on the origin.</summary>
        static Fc Front(float d) { return new Fc(V(0, 0, d / 2), V(0, 0, 1)); }
        /// <summary>Side face (+x for sgn = 1, -x for -1) of a body of width w.</summary>
        static Fc SideF(float w, int sgn) { return new Fc(V(sgn * w / 2, 0, 0), V(sgn, 0, 0)); }
        static Fc BackF(float d) { return new Fc(V(0, 0, -d / 2), V(0, 0, -1)); }

        static void Rect(Mesher m, Fc f, float x0, float x1, float y0, float y1, float off, int col)
        {
            m.Quad(f.P(x0, y0, off), f.P(x1, y0, off), f.P(x0, y1, off), f.P(x1, y1, off), col, f.n);
        }

        /// <summary>Flat round-topped opening: a rectangle with a semicircle on top, w wide and h high from y0.</summary>
        static void Arch(Mesher m, Fc f, float cx, float y0, float w, float h, float off, int col)
        {
            float r = w * 0.5f, ys = Mathf.Max(y0, y0 + h - r);
            if (ys > y0) Rect(m, f, cx - r, cx + r, y0, ys, off, col);
            var c = f.P(cx, ys, off);
            for (int k = 0; k < 6; k++)
            {
                float a0 = Mathf.PI * k / 6f, a1 = Mathf.PI * (k + 1) / 6f;
                T3(m, c, f.P(cx + r * Mathf.Cos(a0), ys + r * Mathf.Sin(a0), off), f.P(cx + r * Mathf.Cos(a1), ys + r * Mathf.Sin(a1), off), col, f.n);
            }
        }

        /// <summary>Disc (polygon) of radius r on a face.</summary>
        static void Disc(Mesher m, Fc f, float cx, float cy, float r, float off, int col, int seg = 10)
        {
            var c = f.P(cx, cy, off);
            for (int k = 0; k < seg; k++)
            {
                float a0 = Mathf.PI * 2f * k / seg, a1 = Mathf.PI * 2f * (k + 1) / seg;
                T3(m, c, f.P(cx + r * Mathf.Cos(a0), cy + r * Mathf.Sin(a0), off), f.P(cx + r * Mathf.Cos(a1), cy + r * Mathf.Sin(a1), off), col, f.n);
            }
        }

        /// <summary>Window: pale frame + glass, arched or square, optional shutters (colour) either side.</summary>
        static void Win(Mesher m, Fc f, float cx, float y0, float w, float h, bool arched, int shut = -1, float off = 0.03f)
        {
            const float b = 0.13f;
            if (arched) { Arch(m, f, cx, y0 - b, w + 2 * b, h + 2 * b, off, TRIM); Arch(m, f, cx, y0, w, h, off + 0.02f, GLASS); }
            else { Rect(m, f, cx - w / 2 - b, cx + w / 2 + b, y0 - b, y0 + h + b, off, TRIM); Rect(m, f, cx - w / 2, cx + w / 2, y0, y0 + h, off + 0.02f, GLASS); }
            Rect(m, f, cx - 0.04f, cx + 0.04f, y0, y0 + h - (arched ? w * 0.5f : 0f), off + 0.04f, TRIM);                // mullion
            if (shut >= 0)
            {
                float sw = Mathf.Min(0.55f, w * 0.45f);
                Rect(m, f, cx - w / 2 - b - sw, cx - w / 2 - b, y0 - b, y0 + h * 0.86f, off + 0.01f, shut); Rect(m, f, cx + w / 2 + b, cx + w / 2 + b + sw, y0 - b, y0 + h * 0.86f, off + 0.01f, shut);
            }
        }

        static void Door(Mesher m, Fc f, float cx, float w, float h, int col, float off = 0.03f)
        {
            Arch(m, f, cx, 0.1f, w + 0.4f, h + 0.3f, off, TRIM); Arch(m, f, cx, 0.2f, w, h, off + 0.02f, col);
            Rect(m, f, cx - 0.04f, cx + 0.04f, 0.2f, 0.2f + h - w * 0.5f, off + 0.04f, DARK);
        }

        /// <summary>A box placed in face-frame coordinates (centre at P(cx, cy, off), w along u, d along the normal).</summary>
        static void FBox(Mesher m, Fc f, float cx, float cy, float off, float w, float h, float d, int col)
        {
            var p = f.P(cx, cy, off); m.Box(w, h, d, col, new Xf { x = p.x, y = p.y, z = p.z, ry = Mathf.Atan2(f.n.x, f.n.z) });
        }

        /// <summary>Wrought-iron balcony: slab + rail + pickets, projecting 1.0 m from the face, width w centred on cx, floor at y.</summary>
        static void Balcony(Mesher m, Fc f, float cx, float y, float w, int pickets = 0)
        {
            FBox(m, f, cx, y, 0.55f, w, 0.14f, 1.1f, 0xd9ceb6);
            FBox(m, f, cx, y + 0.95f, 1.05f, w, 0.06f, 0.06f, IRON);
            FBox(m, f, cx - w / 2, y + 0.5f, 0.55f, 0.06f, 0.95f, 1.0f, IRON); FBox(m, f, cx + w / 2, y + 0.5f, 0.55f, 0.06f, 0.95f, 1.0f, IRON);
            if (pickets <= 0) pickets = Mathf.Clamp(Mathf.RoundToInt(w / 0.8f), 3, 5);
            for (int i = 0; i < pickets; i++) FBox(m, f, cx - w / 2 + w * (i + 0.5f) / pickets, y + 0.5f, 1.05f, 0.04f, 0.9f, 0.04f, IRON);
        }

        /// <summary>Striped shop awning sloping out from the wall (stripes along u).</summary>
        static void Awning(Mesher m, Fc f, float x0, float x1, float yTop, float drop, float proj, int colA, int colB)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / 0.5f));
            for (int k = 0; k < n; k++)
            {
                float a = x0 + (x1 - x0) * k / n, b = x0 + (x1 - x0) * (k + 1) / n;
                m.Quad(f.P(a, yTop, 0.05f), f.P(b, yTop, 0.05f), f.P(a, yTop - drop, proj), f.P(b, yTop - drop, proj), (k & 1) == 0 ? colA : colB, f.n + Vector3.up);
            }
            Rect(m, f, x0, x1, yTop - drop - 0.28f, yTop - drop, proj, (n & 1) == 0 ? colB : colA);              // valance (front flap), vertical at the drip edge
        }

        /// <summary>Bougainvillea: a lumpy magenta mound (two tones) sitting at p.</summary>
        static void Boug(Mesher m, Vector3 p, float s, int seed)
        {
            m.Add(JitterIco(0, 0.5f, seed), new Xf { x = p.x, y = p.y, z = p.z, sx = s, sy = s * 0.75f, sz = s * 0.8f }, (x, y, z) => y > p.y + s * 0.15f ? BOUG2 : BOUG);
            if (s > 1.15f) m.Add(JitterIco(0, 0.4f, seed + 7), new Xf { x = p.x + s * 0.7f, y = p.y - s * 0.2f, z = p.z + s * 0.15f, sx = s * 0.6f, sy = s * 0.5f, sz = s * 0.6f }, BOUG);
        }

        static void Bands(Mesher m, Vector3 a0, Vector3 a1, Vector3 b0, Vector3 b1, int n, int c1, int c2, Vector3 nrm)
        {
            for (int k = 0; k < n; k++)
            {
                float t0 = (float)k / n, t1 = (float)(k + 1) / n;
                m.Quad(Vector3.Lerp(a0, b0, t0), Vector3.Lerp(a1, b1, t0), Vector3.Lerp(a0, b0, t1), Vector3.Lerp(a1, b1, t1), (k & 1) == 0 ? c1 : c2, nrm);
            }
        }

        /// <summary>Clay-tile hip roof over a w x d footprint (w >= d; w = d: pyramid): eaves at y (overhang `over`), ridge `rise` higher; centred on (ox, oz).</summary>
        static void HipRoof(Mesher m, float w, float d, float y, float rise, float over, int c1 = TILE_A, int c2 = TILE_B, int bands = 4, float ox = 0f, float oz = 0f)
        {
            float W = w / 2 + over, D = d / 2 + over, rl = Mathf.Max(0f, (w - d) / 2f), yr = y + rise;
            var o = V(ox, 0, oz);
            var e00 = V(-W, y, D) + o; var e10 = V(W, y, D) + o; var e01 = V(-W, y, -D) + o; var e11 = V(W, y, -D) + o;
            var r0 = V(-rl, yr, 0) + o; var r1 = V(rl, yr, 0) + o;
            Bands(m, e00, e10, r0, r1, bands, c1, c2, V(0, 1, 0.6f));
            Bands(m, e11, e01, r1, r0, bands, c1, c2, V(0, 1, -0.6f));
            Bands(m, e10, e11, r1, r1, bands, c1, c2, V(0.6f, 1, 0));
            Bands(m, e01, e00, r0, r0, bands, c1, c2, V(-0.6f, 1, 0));
            if (rl > 0.01f) m.Box(rl * 2f + 0.4f, 0.16f, 0.16f, c2, new Xf { x = ox, y = yr + 0.04f, z = oz });
        }

        /// <summary>Clay-tile gable roof: ridge along x (alongZ = false) or along z; wall plane at +-w/2 along the ridge, gable triangles in `gable`; centred on (ox, oz).</summary>
        static void GableRoof(Mesher m, float w, float d, float y, float rise, float over, int gable, bool alongZ = false, int c1 = TILE_A, int c2 = TILE_B, int bands = 4, float ox = 0f, float oz = 0f)
        {
            var o = V(ox, 0, oz);
            Func<float, float, float, Vector3> Pt = (a, yy, b) => (alongZ ? V(b, yy, a) : V(a, yy, b)) + o;        // (along the ridge, y, across)
            Func<float, float, float, Vector3> Nv = (a, yy, b) => alongZ ? V(b, yy, a) : V(a, yy, b);
            float W = w / 2 + over, D = d / 2 + over, yr = y + rise, hx = w / 2;
            Bands(m, Pt(-W, y, D), Pt(W, y, D), Pt(-W, yr, 0), Pt(W, yr, 0), bands, c1, c2, Nv(0, 1, 0.7f));
            Bands(m, Pt(W, y, -D), Pt(-W, y, -D), Pt(W, yr, 0), Pt(-W, yr, 0), bands, c1, c2, Nv(0, 1, -0.7f));
            T3(m, Pt(hx, y, d / 2), Pt(hx, y, -d / 2), Pt(hx, yr, 0), gable, Nv(1, 0, 0));
            T3(m, Pt(-hx, y, d / 2), Pt(-hx, y, -d / 2), Pt(-hx, yr, 0), gable, Nv(-1, 0, 0));
            m.Box(alongZ ? 0.18f : W * 2f, 0.16f, alongZ ? W * 2f : 0.18f, c2, new Xf { x = ox, y = yr + 0.04f, z = oz });
        }

        static void Plinth(Mesher m, float w, float d) { m.Box(w + 0.5f, 1.8f, d + 0.5f, PLINTH, new Xf { y = -0.7f }); }

        static void Chimney(Mesher m, float x, float y, float z, int wall) { m.Box(0.9f, 1.8f, 0.9f, wall, new Xf { x = x, y = y, z = z }); m.Box(1.15f, 0.18f, 1.15f, TILE_B, new Xf { x = x, y = y + 1.0f, z = z }); }

        // ---------------------------------------------------------------- town buildings
        /// <summary>Two-storey stucco house with a hip tile roof, arched door, wrought-iron balcony and a splash of bougainvillea (9 x 7.6 m).</summary>
        static Mesher BuildCasa(int v)
        {
            var m = Mesher.Web(); int wall = WALL[v % 6], door = DOOR[(v / 2) % 6], shut = DOOR[(v / 3 + 1) % 6];
            const float W = 9f, D = 7.6f, H = 6.2f;
            Plinth(m, W, D); m.Box(W, H, D, wall, new Xf { y = H / 2 });
            m.Box(W + 0.34f, 0.3f, D + 0.34f, TRIM, new Xf { y = H + 0.05f });
            HipRoof(m, W, D, H + 0.2f, 2.4f, 0.7f);
            var f = Front(D);
            Door(m, f, -2.4f, 1.5f, 2.7f, door); Win(m, f, 0.9f, 0.9f, 1.3f, 1.9f, true, shut); Win(m, f, 3.1f, 0.9f, 1.3f, 1.9f, true, shut);
            Win(m, f, -2.9f, 3.7f, 1.1f, 1.8f, true, shut); Win(m, f, 2.9f, 3.7f, 1.1f, 1.8f, true, shut); Win(m, f, 0f, 3.7f, 1.2f, 1.8f, true, shut); Balcony(m, f, 0f, 3.5f, 3.4f);
            foreach (int sg in new[] { -1, 1 }) { var s = SideF(W, sg); Win(m, s, -1.6f, 1.0f, 1.0f, 1.6f, false); Win(m, s, 1.6f, 1.0f, 1.0f, 1.6f, false); Win(m, s, -1.6f, 3.8f, 1.0f, 1.6f, false); Win(m, s, 1.6f, 3.8f, 1.0f, 1.6f, false); }
            Boug(m, V(-4.2f, 3.4f, 3.7f), 1.5f, v * 5 + 1); Boug(m, V(4.0f, 0.9f, 4.4f), 1.0f, v * 5 + 2);
            Chimney(m, 2.6f, H + 2.3f, -1.2f, wall);
            return m;
        }

        /// <summary>One-storey adobe bungalow with a three-arch loggia and a gable tile roof (10.5 x 7 m).</summary>
        static Mesher BuildCasaL(int v)
        {
            var m = Mesher.Web(); int wall = WALL[(v + 1) % 6], door = DOOR[(v / 2 + 2) % 6];
            const float W = 10.5f, D = 7f, H = 3.9f;
            Plinth(m, W, D); m.Box(W, H, D, wall, new Xf { y = H / 2 });
            GableRoof(m, W, D, H, 2.5f, 0.8f, wall);
            var f = Front(D);
            // loggia: dark recess + three arches on pilasters
            Rect(m, f, -3.6f, 3.6f, 0.15f, 3.1f, 0.03f, wall);
            for (int i = -1; i <= 1; i++) { Arch(m, f, i * 2.3f, 0.15f, 1.7f, 3.0f, 0.06f, 0x4a352c); Arch(m, f, i * 2.3f, 0.15f, 1.2f, 2.5f, 0.09f, 0x7c5c48); }
            for (int i = -2; i <= 2; i++) FBox(m, f, i * 1.15f + (i < 0 ? -0.0f : 0f), 1.7f, 0.2f, 0.34f, 3.2f, 0.34f, TRIM);
            Door(m, f, 0f, 1.1f, 2.1f, door, 0.12f);
            Win(m, f, -4.4f, 1.2f, 0.9f, 1.4f, true); Win(m, f, 4.4f, 1.2f, 0.9f, 1.4f, true);
            Boug(m, V(-4.9f, 0.9f, 4.0f), 1.1f, v * 3 + 4); Boug(m, V(5.0f, 2.8f, 3.6f), 1.3f, v * 3 + 6);
            Chimney(m, -3f, H + 2.6f, -1f, wall);
            foreach (int sg in new[] { -1, 1 }) Win(m, SideF(W, sg), 0f, 1.2f, 1.0f, 1.5f, false);
            return m;
        }

        /// <summary>Two-storey shopfront with a striped awning, arched display windows, a tile eave band and a Juliet balcony (8.6 x 7.4 m).</summary>
        static Mesher BuildShop(int v)
        {
            var m = Mesher.Web(); int wall = WALL[(v + 2) % 6], awA = AWN[v % 5], awB = TRIM, door = DOOR[(v / 2) % 6];
            const float W = 8.6f, D = 7.4f, H = 7.0f;
            Plinth(m, W, D); m.Box(W, H, D, wall, new Xf { y = H / 2 });
            m.Box(W + 0.3f, 0.35f, D + 0.3f, TRIM, new Xf { y = H + 0.05f });
            HipRoof(m, W, D, H + 0.2f, 1.6f, 0.5f);
            var f = Front(D);
            Arch(m, f, -2.3f, 0.15f, 2.6f, 2.9f, 0.03f, TRIM); Arch(m, f, -2.3f, 0.3f, 2.3f, 2.6f, 0.05f, GLASS);
            Arch(m, f, 2.3f, 0.15f, 2.6f, 2.9f, 0.03f, TRIM); Arch(m, f, 2.3f, 0.3f, 2.3f, 2.6f, 0.05f, GLASS);
            Door(m, f, 0f, 1.2f, 2.5f, door);
            Awning(m, f, -4.2f, 4.2f, 3.5f, 0.75f, 1.5f, awA, awB);
            // tile eave band between the floors
            Bands(m, V(-W / 2 - 0.3f, 4.1f, D / 2 + 0.05f), V(W / 2 + 0.3f, 4.1f, D / 2 + 0.05f), V(-W / 2 - 0.3f, 4.8f, D / 2 + 1.0f), V(W / 2 + 0.3f, 4.8f, D / 2 + 1.0f), 2, TILE_A, TILE_B, V(0, 0.5f, 1));
            Win(m, f, -2.6f, 5.1f, 1.0f, 1.5f, true, DOOR[(v + 3) % 6]); Win(m, f, 0f, 5.1f, 1.0f, 1.5f, true, DOOR[(v + 3) % 6]); Win(m, f, 2.6f, 5.1f, 1.0f, 1.5f, true, DOOR[(v + 3) % 6]);
            Balcony(m, f, 0f, 4.9f, 1.8f, 3);
            Boug(m, V(4.3f, 5.3f, 4.0f), 1.2f, v * 7 + 1);
            foreach (int sg in new[] { -1, 1 }) { var s = SideF(W, sg); Win(m, s, -1.5f, 1.0f, 1.0f, 1.6f, false); Win(m, s, 1.5f, 1.0f, 1.0f, 1.6f, false); Win(m, s, 0f, 4.8f, 1.0f, 1.5f, false); }
            return m;
        }

        /// <summary>Long two-storey building with a ground-floor arcade of four arches, an iron-balconied upper floor and a low gable tile roof (20 x 9.5 m).</summary>
        static Mesher BuildArcade(int v)
        {
            var m = Mesher.Web(); int wall = WALL[(v + 3) % 6], shut = DOOR[(v / 2) % 6];
            const float W = 20f, D = 9.5f, H = 8.2f;
            Plinth(m, W, D); m.Box(W, H, D, wall, new Xf { y = H / 2 });
            m.Box(W + 0.3f, 0.34f, D + 0.3f, TRIM, new Xf { y = 4.35f }); m.Box(W + 0.3f, 0.3f, D + 0.3f, TRIM, new Xf { y = H + 0.05f });
            GableRoof(m, W, D, H + 0.2f, 2.6f, 0.9f, wall);
            var f = Front(D);
            for (int i = 0; i < 4; i++)
            {
                float cx = -7.5f + i * 5f;
                Arch(m, f, cx, 0.15f, 3.6f, 3.9f, 0.04f, TRIM); Arch(m, f, cx, 0.15f, 3.2f, 3.6f, 0.07f, 0x4a352c); Arch(m, f, cx, 0.15f, 2.4f, 2.9f, 0.1f, 0x7c5c48);
                Win(m, f, cx, 5.2f, 1.3f, 2.0f, true, shut); Balcony(m, f, cx, 5.0f, 2.8f);
            }
            for (int i = 0; i <= 4; i++) FBox(m, f, -10f + i * 5f, 2.1f, 0.18f, 0.9f, 4.3f, 0.4f, TRIM);
            foreach (int sg in new[] { -1, 1 }) { var s = SideF(W, sg); Win(m, s, -2f, 1.0f, 1.0f, 1.6f, false); Win(m, s, 2f, 1.0f, 1.0f, 1.6f, false); Win(m, s, -2f, 5.2f, 1.0f, 1.8f, false); Win(m, s, 2f, 5.2f, 1.0f, 1.8f, false); }
            Boug(m, V(-9.6f, 5.2f, 5.0f), 1.5f, v * 11 + 1);
            Chimney(m, 6f, H + 2.9f, -1f, wall); Chimney(m, -6f, H + 2.9f, -1f, wall);
            return m;
        }

        /// <summary>Hillside villa: hip-roofed main house with a square bell tower (belfry arches, pyramid cap) at one corner and an arched loggia (10.5 x 9 m + tower).</summary>
        static Mesher BuildVilla(int v)
        {
            var m = Mesher.Web(); int wall = WALL[(v + 4) % 6], door = DOOR[(v / 2 + 1) % 6], shut = DOOR[(v + 2) % 6];
            const float W = 10f, D = 8.6f, H = 5.9f;
            Plinth(m, W, D); m.Box(W, H, D, wall, new Xf { y = H / 2 });
            m.Box(W + 0.34f, 0.3f, D + 0.34f, TRIM, new Xf { y = H + 0.05f });
            HipRoof(m, W, D, H + 0.2f, 2.2f, 0.7f);
            var f = Front(D);
            Door(m, f, 1.5f, 1.5f, 2.7f, door); Win(m, f, 4.0f, 0.9f, 1.3f, 1.9f, true, shut);
            Win(m, f, 1.5f, 3.6f, 1.1f, 1.8f, true, shut); Win(m, f, 4.0f, 3.6f, 1.1f, 1.8f, true, shut); Balcony(m, f, 2.8f, 3.4f, 4.2f);
            // tower on the left front corner
            const float TW = 3.8f, TH = 10.4f; float tx = -W / 2 - 0.2f, tz = D / 2 - TW / 2 + 0.6f;
            m.Box(TW, TH, TW, wall, new Xf { x = tx, y = TH / 2, z = tz }); m.Box(TW + 0.34f, 0.3f, TW + 0.34f, TRIM, new Xf { x = tx, y = TH, z = tz });
            var tf = new Fc(V(tx, 0, tz + TW / 2), V(0, 0, 1)); var ts = new Fc(V(tx + TW / 2, 0, tz), V(1, 0, 0)); var tl = new Fc(V(tx - TW / 2, 0, tz), V(-1, 0, 0));
            foreach (var fc in new[] { tf, ts, tl }) { Arch(m, fc, 0f, 7.3f, 1.5f, 2.4f, 0.03f, TRIM); Arch(m, fc, 0f, 7.4f, 1.1f, 2.0f, 0.06f, 0x3b2f2a); }
            Win(m, tf, 0f, 3.6f, 0.9f, 1.4f, true, shut);
            HipRoof(m, TW, TW, TH + 0.2f, 2.6f, 0.45f);
            m.Tube(V(tx, TH + 2.7f, tz), V(tx, TH + 3.7f, tz), 0.05f, 0.04f, 4, IRON);
            Boug(m, V(-0.5f, 1.0f, 4.7f), 1.2f, v * 13 + 2);
            foreach (int sg in new[] { 1 }) { var s = SideF(W, sg); Win(m, s, -1.5f, 1.0f, 1.0f, 1.6f, false); Win(m, s, 1.5f, 3.6f, 1.0f, 1.6f, false); }
            return m;
        }

        /// <summary>Hillside block: three stepped storeys with flat roofs, a terrace with a low wall and pots, and a tile hip roof on top (11.5 x 7.5 m).</summary>
        static Mesher BuildTerrace(int v)
        {
            var m = Mesher.Web(); int wall = WALL[(v + 5) % 6], wall2 = WALL[(v + 2) % 6], door = DOOR[(v + 1) % 6], shut = DOOR[(v / 2 + 3) % 6];
            float sgn = (v & 1) == 0 ? -1f : 1f, fx = sgn * 1.4f, tx = sgn * 2.4f;
            Plinth(m, 11.5f, 7.5f);
            m.Box(11.5f, 3.6f, 7.5f, wall, new Xf { y = 1.8f });                                            // storey 1
            m.Box(11.7f, 0.22f, 7.7f, TRIM, new Xf { y = 3.65f });
            m.Box(8.6f, 3.2f, 5.6f, wall2, new Xf { x = fx, y = 5.3f, z = -0.9f });                          // storey 2, set back
            m.Box(8.8f, 0.22f, 5.8f, TRIM, new Xf { x = fx, y = 7.0f, z = -0.9f });
            m.Box(5.0f, 2.8f, 4.0f, wall, new Xf { x = tx, y = 8.6f, z = -1.6f });                           // storey 3
            HipRoof(m, 5.0f, 4.0f, 10.0f, 1.5f, 0.5f, TILE_A, TILE_B, 3, tx, -1.6f);
            Fc f = Front(7.5f), f2 = new Fc(V(fx, 0, 1.9f), V(0, 0, 1)), f3 = new Fc(V(tx, 0, 0.4f), V(0, 0, 1));
            Door(m, f, -sgn * 3.6f, 1.4f, 2.5f, door); Win(m, f, sgn * 3.4f, 0.9f, 1.3f, 1.8f, true, shut); Win(m, f, 0.1f, 0.9f, 1.3f, 1.8f, true, shut);
            Win(m, f2, -2.2f, 3.9f, 1.0f, 1.8f, true, shut); Win(m, f2, 0f, 3.9f, 1.0f, 1.8f, true, shut); Win(m, f2, 2.2f, 3.9f, 1.0f, 1.8f, true, shut);
            Win(m, f3, -0.9f, 7.6f, 0.9f, 1.5f, true, shut); Win(m, f3, 1.1f, 7.6f, 0.9f, 1.5f, true, shut);
            FBox(m, f, 0f, 4.15f, -0.15f, 11.5f, 0.7f, 0.3f, wall);                                         // terrace parapet
            for (int i = 0; i < 3; i++) { m.Cyl(0.3f, 0.22f, 0.5f, 6, 0xb8532f, new Xf { x = -4.5f + i * 4.5f, y = 4.0f, z = 3.0f }); Boug(m, V(-4.5f + i * 4.5f, 4.5f, 3.0f), 0.55f, v + i * 17); }
            Boug(m, V(5.6f, 2.2f, 4.0f), 1.3f, v * 9 + 5);
            return m;
        }

        /// <summary>Cannery warehouse: corrugated metal walls (ribs in two tones, a painted base band), a pitched corrugated roof with a ridge vent, a stepped false front with a blank painted panel, a big sliding door, loading dock with a canopy and stack pipes (22 or 28 x 13 m).</summary>
        static Mesher BuildWarehouse(int v)
        {
            var m = Mesher.Web(); float W = (v & 1) == 0 ? 22f : 28f; const float D = 13f; float H = 7.4f + (v % 3) * 0.7f;
            int[][] pal = { new[] { 0x8fa8a6, 0x7a9593, 0x5f7573, 0xe8e2d0 }, new[] { 0xc2764f, 0xa9633f, 0x8a4f33, 0xf0e2c8 }, new[] { 0x9bb083, 0x83996d, 0x6a8057, 0xefe6cc }, new[] { 0x8fa9c4, 0x7893b0, 0x5e7a96, 0xece4d2 }, new[] { 0xd6b76a, 0xbf9c4e, 0x9d7f3a, 0xf4ead0 } };
            int[] c = pal[(v / 2) % 5];
            m.Box(W + 0.4f, 1.8f, D + 0.4f, 0x8a8478, new Xf { y = -0.7f });
            m.Box(W, H, D, c[0], new Xf { y = H / 2 });
            var f = Front(D);
            int n = Mathf.RoundToInt(W / 0.7f);
            for (int i = 0; i < n; i += 2) Rect(m, f, -W / 2 + i * W / n, -W / 2 + (i + 1) * W / n, 1.4f, H, 0.03f, c[1]);        // ribs
            Rect(m, f, -W / 2, W / 2, 0.15f, 1.4f, 0.04f, c[2]);                                                          // painted base band
            var sd = SideF(W, 1); var sl = SideF(W, -1);
            for (int i = 0; i < 8; i += 2) { Rect(m, sd, -D / 2 + i * D / 8, -D / 2 + (i + 1) * D / 8, 1.4f, H, 0.03f, c[1]); Rect(m, sl, -D / 2 + i * D / 8, -D / 2 + (i + 1) * D / 8, 1.4f, H, 0.03f, c[1]); }
            Rect(m, sd, -D / 2, D / 2, 0.15f, 1.4f, 0.04f, c[2]); Rect(m, sl, -D / 2, D / 2, 0.15f, 1.4f, 0.04f, c[2]);
            GableRoof(m, W, D, H, 3.0f, 0.5f, c[0], false, c[2], Kit.Shade(c[2], 1.18f), 8);
            m.Box(W * 0.6f, 0.5f, 1.1f, c[2], new Xf { y = H + 3.2f }); m.Box(W * 0.6f + 0.3f, 0.14f, 1.4f, c[1], new Xf { y = H + 3.5f });       // ridge vent
            // false front: a taller parapet over the front with a blank painted panel
            m.Box(W + 0.2f, 1.9f, 0.5f, c[0], new Xf { y = H + 0.95f, z = D / 2 - 0.1f }); m.Box(W + 0.4f, 0.22f, 0.7f, c[3], new Xf { y = H + 1.95f, z = D / 2 - 0.1f });
            Rect(m, f, -4.2f, 4.2f, H - 1.6f, H + 1.3f, 0.12f, c[3]); Rect(m, f, -3.9f, 3.9f, H - 1.35f, H + 1.05f, 0.14f, c[1]);
            // sliding door + dock
            float dx = (v & 2) == 0 ? -W * 0.2f : W * 0.2f;
            Rect(m, f, dx - 2.8f, dx + 2.8f, 0.4f, 5.4f, 0.06f, c[3]); Rect(m, f, dx - 2.55f, dx + 2.55f, 0.5f, 5.25f, 0.09f, 0x4a4036); Rect(m, f, dx - 2.4f, dx + 2.4f, 0.6f, 5.1f, 0.11f, 0x66584a);
            Rect(m, f, dx - 0.04f, dx + 0.04f, 0.6f, 5.1f, 0.14f, 0x4a4036);
            FBox(m, f, dx, 0.5f, 1.4f, 9f, 0.9f, 2.8f, 0x7b6c58);                                              // loading dock
            Awning(m, f, dx - 4.5f, dx + 4.5f, 5.9f, 0.9f, 2.8f, c[2], c[3]);
            foreach (float wxp in new[] { -W / 2 + 3.2f, -W / 6, W / 6, W / 2 - 3.2f }) if (Mathf.Abs(wxp - dx) > 4.6f) Win(m, f, wxp, 3.6f, 1.6f, 1.4f, false);
            m.Cyl(0.35f, 0.35f, 3.4f, 7, 0x6b6460, new Xf { x = W * 0.3f, y = H + 2.6f, z = -2.5f }); m.Cyl(0.5f, 0.38f, 0.5f, 7, 0x5a544f, new Xf { x = W * 0.3f, y = H + 4.4f, z = -2.5f });
            m.Cyl(0.2f, 0.2f, 5.0f, 6, 0x7a4a3a, new Xf { x = -W / 2 - 0.4f, y = 2.8f, z = 3f });          // down pipe
            m.Box(0.9f, 0.9f, 0.9f, 0xa0733f, new Xf { x = dx + 5.8f, y = 0.55f, z = 4.2f, ry = 0.3f }); m.Box(0.8f, 0.8f, 0.8f, 0xb98650, new Xf { x = dx + 6.2f, y = 1.4f, z = 4.1f, ry = -0.2f });
            return m;
        }

        /// <summary>Weathered board shack for the wharf (front +z): vertical boards, tin / shingle gable roof, door, window with a ledge, awning, crates and barrels (6.4 x 5 m).</summary>
        static Mesher BuildShack(int v)
        {
            var m = Mesher.Web(); int[] board = { 0x8d7b62, 0x7d6b54, 0x9b8a70, 0x6f7f86, 0x9aa58a }; int bc = board[v % 5], bc2 = Kit.Shade(bc, 0.82f);
            int[] roofs = { 0x727880, 0x9a5a3a, 0x6b5a48, 0x5f7a86 }; int rc = roofs[(v / 2) % 4], rc2 = Kit.Shade(rc, 0.84f);
            const float W = 6.4f, D = 5f, H = 3.3f;
            m.Box(W, H, D, bc, new Xf { y = H / 2 + 0.1f });
            var f = Front(D); int n = 10;
            for (int i = 0; i < n; i += 2) Rect(m, f, -W / 2 + i * W / n, -W / 2 + (i + 1) * W / n, 0.15f, H + 0.1f, 0.02f, bc2);
            GableRoof(m, W, D, H + 0.1f, 1.5f, 0.6f, bc, false, rc, rc2, 5);
            Rect(m, f, -1.6f, -0.4f, 0.15f, 2.4f, 0.05f, 0x4b3a2c);                                              // door
            Rect(m, f, 0.9f, 2.4f, 1.2f, 2.3f, 0.05f, 0x3d4a52); Rect(m, f, 0.8f, 2.5f, 1.05f, 1.2f, 0.1f, TRIM);   // window + ledge
            Awning(m, f, 0.5f, 2.9f, 2.6f, 0.6f, 1.2f, AWN[v % 5], TRIM);
            m.Box(0.8f, 0.8f, 0.8f, 0xa0733f, new Xf { x = 2.6f, y = 0.5f, z = 3.2f, ry = 0.3f }); m.Box(0.7f, 0.7f, 0.7f, 0xb98650, new Xf { x = 3.0f, y = 1.25f, z = 3.15f, ry = -0.2f });
            m.Cyl(0.4f, 0.36f, 0.8f, 8, 0x4a6f9a, new Xf { x = -2.7f, y = 0.55f, z = 3.0f }); m.Cyl(0.4f, 0.36f, 0.8f, 8, 0x8a5a30, new Xf { x = -3.2f, y = 0.55f, z = 3.7f });
            m.Tube(V(-3.4f, 0.1f, 1.8f), V(-3.4f, 3.7f, 1.8f), 0.05f, 0.04f, 4, 0x4a3a28);                         // fishing rod / pole with a pennant
            m.Quad(V(-3.4f, 3.6f, 1.8f), V(-3.4f, 3.6f, 2.6f), V(-3.4f, 3.2f, 1.8f), V(-3.4f, 3.2f, 2.45f), 0xd9462f, V(1, 0, 0));
            return m;
        }

        /// <summary>Open bait / fish stall: four posts, a striped canopy, a counter and crates (4.6 x 3.4 m).</summary>
        static Mesher BuildStall(int v)
        {
            var m = Mesher.Web();
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) m.Tube(V(sx * 2.1f, 0.1f, sz * 1.4f), V(sx * 2.1f, 3.0f, sz * 1.4f), 0.09f, 0.08f, 5, 0x8a7658);
            Awning(m, new Fc(V(0, 0.2f, -1.6f), V(0, 0, 1)), -2.5f, 2.5f, 3.1f, 0.4f, 3.7f, AWN[(v + 1) % 5], TRIM);
            m.Box(4.2f, 0.9f, 0.7f, 0x9b8a70, new Xf { y = 0.55f, z = 0.9f }); m.Box(4.3f, 0.1f, 0.9f, 0x6b5a48, new Xf { y = 1.05f, z = 0.9f });
            m.Box(1.1f, 0.5f, 0.8f, 0xa0733f, new Xf { x = -1.4f, y = 1.35f, z = 0.9f }); m.Box(1.0f, 0.5f, 0.8f, 0xb98650, new Xf { x = 0.2f, y = 1.35f, z = 0.9f, ry = 0.2f });
            m.Box(0.8f, 0.9f, 0.8f, 0xa0733f, new Xf { x = 1.9f, y = 0.55f, z = -0.7f });
            return m;
        }
    }
}
