// City theme street furniture: streetlights, street trees, hydrants, benches, bus stops, billboards, traffic lights, tyre stacks, water barriers, cones, parked cars,
// road-closed barricades, street-name signs and the sponsor banner arch. Every builder returns a UNITY-space Mesher (local origin on the ground at the prop's foot, +y up,
// +z = the front = the side that faces the race track, +x = the viewer's LEFT when looking at the front from +z). Text is real geometry: Text() turns the 5x7 PixelFont
// glyphs into one quad per horizontal run of lit cells; text that reads left-to-right for a viewer at +z therefore advances along -x (and along +x for a viewer at -z).
// Sponsor / street names are invented (no real brands). Poles and bases reach 0.3 m below y = 0 so the props can sit slightly sunk into the sidewalk.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static partial class CityTheme
    {
        public static readonly string[] Sponsors = { "TURBO TACO", "NITRO NUTS", "PISTON POP", "BOLT BURGER", "ZOOMBREW", "SPARKY SODA", "GRIDLOCK GUM", "DRIFTWOOD GP", "HOTLAP HOT", "REVUP RADIO" };
        public static readonly string[] StreetNames = { "MAIN ST", "5TH AVE", "ELM ST", "MARKET ST", "PINE AVE", "HARBOR ST", "OAK ST", "2ND AVE", "UNION ST", "MILL RD", "LAKE ST", "BAY AVE" };

        // sponsor board / banner colours: face, ink (text + accent stripes)
        static readonly int[] PrBoardFace = { 0xe8392c, 0x1f6fd0, 0xf2c230, 0x2a9d5c, 0x7a3fc0, 0xf27a1a, 0x1f2430, 0x16a3b7 };
        static readonly int[] PrBoardInk = { 0xfff3c8, 0xffffff, 0x1f2430, 0xffffff, 0xffe27a, 0xffffff, 0xffd24a, 0xffffff };
        static readonly int[] PrCarCols = { 0xc8302a, 0xf0f0ec, 0xb4b9c0, 0x233a6b, 0xf2c230, 0x25272b, 0x1f8f8a, 0xe07a1f, 0x3f7a4a };
        static readonly int[] PrLeaf = { 0x5f8f3a, 0x4f7f34, 0x6d9a44, 0x588a3c, 0x74a24a };

        public static float TextWidth(string text, float px) { return PixelFont.Cells(text) * px; }

        /// <summary>Pixel-font text as geometry. origin = bottom-left corner of the text block, right / up = unit reading directions, px = one glyph cell in metres, normal = the facing of the quads.</summary>
        public static void Text(Mesher m, string text, Vector3 origin, Vector3 right, Vector3 up, float px, int color, Vector3 normal)
        {
            if (string.IsNullOrEmpty(text)) return;
            int w = PixelFont.Cells(text); var mask = PixelFont.Mask(text, w, 7, 1f, 0f, 0f);
            Vector3 dy = up * px;
            for (int ry = 0; ry < 7; ry++)
            {
                float y0 = (6 - ry) * px; int x = 0;
                while (x < w)
                {
                    if (mask[ry * w + x] < 0.5f) { x++; continue; }
                    int e = x; while (e < w && mask[ry * w + e] >= 0.5f) e++;
                    Vector3 p00 = origin + right * (x * px) + up * y0, p10 = origin + right * (e * px) + up * y0;
                    m.Quad(p00, p10, p00 + dy, p10 + dy, color, normal);
                    x = e;
                }
            }
        }

        // ---------- small helpers ----------
        static int PrMod(int v, int n) { return ((v % n) + n) % n; }
        static void PrBox(Mesher m, float x, float y, float z, float w, float h, float d, int hex) { m.Box(w, h, d, hex, new Xf { x = x, y = y, z = z }); }
        static void PrTri(Mesher m, Vector3 a, Vector3 b, Vector3 c, int hex, Vector3 n) { if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f) m.Tri(a, c, b, hex); else m.Tri(a, b, c, hex); }

        /// <summary>One line of text centred on (cx, cy) at depth z, readable from the front (+z viewer, advances along -x) or the back (-z viewer, advances along +x).</summary>
        static void PrLabel(Mesher m, string text, float cx, float cy, float z, float px, int color, bool front)
        {
            float w = TextWidth(text, px), h = 7f * px;
            if (front) Text(m, text, V(cx + w * 0.5f, cy - h * 0.5f, z), V(-1f, 0f, 0f), V(0f, 1f, 0f), px, color, V(0f, 0f, 1f));
            else Text(m, text, V(cx - w * 0.5f, cy - h * 0.5f, z), V(1f, 0f, 0f), V(0f, 1f, 0f), px, color, V(0f, 0f, -1f));
        }

        /// <summary>Text fitted into maxW x maxH centred on (cx, cy); split = break a two-word name into two lines (bigger letters). sides: 1 = front at zF, 2 = back at zB, 3 = both.</summary>
        static void PrFit(Mesher m, string text, float cx, float cy, float zF, float zB, int sides, float maxW, float maxH, float pxMax, int color, bool split)
        {
            if (string.IsNullOrEmpty(text)) return;
            int sp = text.IndexOf(' ');
            string[] ln = split && sp > 0 && sp < text.Length - 1 ? new[] { text.Substring(0, sp), text.Substring(sp + 1) } : new[] { text };
            int mc = 1; foreach (var s in ln) mc = Math.Max(mc, PixelFont.Cells(s));
            int rows = 7 * ln.Length + 2 * (ln.Length - 1);
            float px = Mathf.Min(pxMax, Mathf.Min(maxW / mc, maxH / rows)), top = cy + rows * px * 0.5f;
            for (int i = 0; i < ln.Length; i++)
            {
                float yc = top - (9 * i + 3.5f) * px;
                if ((sides & 1) != 0) PrLabel(m, ln[i], cx, yc, zF, px, color, true);
                if ((sides & 2) != 0) PrLabel(m, ln[i], cx, yc, zB, px, color, false);
            }
        }

        /// <summary>Prism along x between x0 and x1 with the polygon `zy` (z, y pairs, convex) as its cross-section.</summary>
        static void PrExtrudeX(Mesher m, float x0, float x1, float[] zy, int hex)
        {
            int n = zy.Length / 2; float cz = 0f, cy = 0f;
            for (int i = 0; i < n; i++) { cz += zy[i * 2]; cy += zy[i * 2 + 1]; }
            cz /= n; cy /= n;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n; float az = zy[i * 2], ay = zy[i * 2 + 1], bz = zy[j * 2], by = zy[j * 2 + 1];
                float nz = by - ay, ny = -(bz - az);
                if (nz * ((az + bz) * 0.5f - cz) + ny * ((ay + by) * 0.5f - cy) < 0f) { nz = -nz; ny = -ny; }
                m.Quad(V(x0, ay, az), V(x1, ay, az), V(x0, by, bz), V(x1, by, bz), hex, V(0f, ny, nz));
            }
            for (int i = 1; i + 1 < n; i++)
            {
                PrTri(m, V(x0, zy[1], zy[0]), V(x0, zy[i * 2 + 1], zy[i * 2]), V(x0, zy[i * 2 + 3], zy[i * 2 + 2]), hex, V(-1f, 0f, 0f));
                PrTri(m, V(x1, zy[1], zy[0]), V(x1, zy[i * 2 + 1], zy[i * 2]), V(x1, zy[i * 2 + 3], zy[i * 2 + 2]), hex, V(1f, 0f, 0f));
            }
        }

        // ---------- streetlight ----------
        static Mesher BuildStreetlight()
        {
            var m = new Mesher();
            m.Tube(V(0f, -0.3f, 0f), V(0f, 8f, 0f), 0.14f, 0.09f, 8, 0x4a5058);
            m.Cyl(0.2f, 0.27f, 0.7f, 8, 0x3c4147, new Xf { y = 0.35f });
            m.Tube(V(0f, 7.55f, 0f), V(0f, 8.1f, 1.6f), 0.06f, 0.05f, 6, 0x4a5058);
            m.Box(0.55f, 0.14f, 1.1f, 0xc9ced4, new Xf { y = 8.14f, z = 1.65f });
            m.Box(0.4f, 0.02f, 0.95f, 0xfff3c8, new Xf { y = 8.06f, z = 1.65f });
            m.Box(0.4f, 0.04f, 0.4f, 0x9aa0a8, new Xf { y = 8.23f, z = 1.4f });
            return m;
        }

        // ---------- street tree ----------
        static void PrBlob(Mesher m, float x, float y, float z, float sx, float sy, float sz, int col, int seed)
        {
            int lo = Hex.Lerp(col, 0x1e3a1a, 0.28f), hi = Hex.Lerp(col, 0xd2ec8c, 0.22f); float yl = y - sy * 0.35f, yh = y + sy * 0.3f;
            m.Add(Prim.Jitter(Prim.IcoRaw(1f, 0), 0.22f, seed), new Xf { x = x, y = y, z = z, sx = sx, sy = sy, sz = sz }, (px, py, pz) => py < yl ? lo : py > yh ? hi : col);
        }

        static Mesher BuildStreetTree(int v)
        {
            var m = new Mesher(); int k = PrMod(v, PrLeaf.Length), c1 = PrLeaf[k], c2 = PrLeaf[(k + 1) % PrLeaf.Length], s = PrMod(v, 97) * 5;
            m.Box(1.4f, 0.05f, 1.4f, 0x2e3035, new Xf { y = 0.025f });
            m.Tube(V(0f, -0.3f, 0f), V(0f, 2.4f, 0f), 0.2f, 0.14f, 5, 0x6b4a2f);
            m.Tube(V(0f, 1.9f, 0f), V(0.75f, 3.2f, 0.2f), 0.09f, 0.06f, 4, 0x6b4a2f);
            m.Tube(V(0f, 2.0f, 0f), V(-0.7f, 3.1f, -0.2f), 0.09f, 0.06f, 4, 0x6b4a2f);
            PrBlob(m, 0f, 4.5f, 0f, 1.55f, 1.4f, 1.5f, c1, s + 1);
            PrBlob(m, -0.95f, 3.85f, 0.35f, 1.0f, 0.9f, 1.0f, c2, s + 2);
            PrBlob(m, 0.95f, 3.95f, -0.3f, 1.0f, 0.9f, 1.0f, c1, s + 3);
            return m;
        }

        // ---------- fire hydrant ----------
        static Mesher BuildHydrant()
        {
            var m = new Mesher(); int red = 0xc8302a, dk = 0xa8221d; float h = Mathf.PI / 2f;
            m.Cyl(0.22f, 0.24f, 0.12f, 6, red, new Xf { y = 0.06f });
            m.Cyl(0.15f, 0.17f, 0.5f, 6, red, new Xf { y = 0.37f });
            m.Cyl(0.06f, 0.16f, 0.16f, 6, red, new Xf { y = 0.7f });
            m.Cyl(0.19f, 0.19f, 0.05f, 6, dk, new Xf { y = 0.6f });
            m.Box(0.52f, 0.11f, 0.11f, red, new Xf { y = 0.45f }); m.Box(0.14f, 0.14f, 0.44f, red, new Xf { y = 0.42f, z = 0.06f });
            m.Box(0.6f, 0.08f, 0.08f, dk, new Xf { y = 0.45f, sx = 1f }); m.Box(0.16f, 0.16f, 0.06f, dk, new Xf { y = 0.42f, z = 0.29f });
            return m;
        }

        // ---------- park bench ----------
        static Mesher BuildBench()
        {
            var m = new Mesher(); int wood = 0x8a5a34, iron = 0x2f3338;
            foreach (float z in new[] { -0.12f, 0.02f, 0.16f }) PrBox(m, 0f, 0.45f, z, 1.8f, 0.04f, 0.12f, wood);
            foreach (float y in new[] { 0.64f, 0.78f, 0.92f }) PrBox(m, 0f, y, -0.23f, 1.8f, 0.1f, 0.04f, wood);
            foreach (float x in new[] { -0.8f, 0f, 0.8f })
            {
                PrBox(m, x, 0.225f, 0.2f, 0.05f, 0.45f, 0.05f, iron);
                PrBox(m, x, 0.5f, -0.23f, 0.05f, 1.0f, 0.05f, iron);
                PrBox(m, x, 0.43f, 0f, 0.05f, 0.03f, 0.5f, iron);
            }
            foreach (float x in new[] { -0.88f, 0.88f }) PrBox(m, x, 0.66f, 0f, 0.05f, 0.04f, 0.48f, iron);
            return m;
        }

        // ---------- bus stop ----------
        static Mesher BuildBusStop()
        {
            var m = new Mesher(); int fr = 0x3a3f46, glass = 0x9fc2cf;
            foreach (float x in new[] { -1.65f, 1.65f }) foreach (float z in new[] { -0.05f, -1.25f }) PrBox(m, x, 1.3f, z, 0.08f, 2.6f, 0.08f, fr);
            PrBox(m, 0f, 2.65f, -0.65f, 3.6f, 0.1f, 1.5f, 0x30343a);
            PrBox(m, 0f, 2.72f, -0.65f, 3.2f, 0.04f, 1.1f, 0xd5dade);
            PrBox(m, 0f, 1.5f, -1.25f, 3.3f, 2.0f, 0.04f, glass);
            PrBox(m, -1.65f, 1.5f, -0.65f, 0.04f, 2.0f, 1.2f, glass);
            PrBox(m, 0f, 0.48f, -1.25f, 3.3f, 0.06f, 0.08f, fr);
            PrBox(m, 0f, 2.52f, -1.25f, 3.3f, 0.06f, 0.08f, fr);
            PrBox(m, -1.65f, 0.48f, -0.65f, 0.08f, 0.06f, 1.2f, fr);
            PrBox(m, 0f, 2.0f, -1.27f, 1.2f, 0.9f, 0.02f, 0xe8edf0);
            PrBox(m, 0f, 2.0f, -1.28f, 1.1f, 0.8f, 0.02f, 0x2f7fc0);
            PrBox(m, 0.1f, 0.47f, -0.85f, 1.8f, 0.05f, 0.4f, 0x8a5a34);
            foreach (float x in new[] { -0.7f, 0.9f }) PrBox(m, x, 0.22f, -0.85f, 0.05f, 0.44f, 0.36f, fr);
            m.Tube(V(2.1f, -0.3f, 0f), V(2.1f, 2.9f, 0f), 0.04f, 0.04f, 6, fr);
            PrBox(m, 2.1f, 2.7f, 0.0f, 0.5f, 0.5f, 0.03f, 0xf2f2ee);
            PrBox(m, 2.1f, 2.7f, 0.0f, 0.42f, 0.42f, 0.04f, 0x2060b8);
            PrBox(m, 2.1f, 2.68f, 0.0f, 0.3f, 0.16f, 0.05f, 0xf2f2ee);
            PrBox(m, 2.1f, 2.58f, 0.0f, 0.3f, 0.03f, 0.06f, 0x2060b8);
            return m;
        }

        // ---------- billboard ----------
        static Mesher BuildBillboard(int v)
        {
            var m = new Mesher(); int k = PrMod(v, PrBoardFace.Length), face = PrBoardFace[k], ink = PrBoardInk[k];
            foreach (float x in new[] { -2.2f, 2.2f }) m.Cyl(0.13f, 0.15f, 5.1f, 8, 0x6c7078, new Xf { x = x, y = 2.25f, z = -0.05f });
            PrBox(m, 0f, 3.5f, 0.15f, 6.0f, 3.0f, 0.25f, 0x30343a);
            PrBox(m, 0f, 3.5f, 0.285f, 5.7f, 2.7f, 0.02f, face);
            PrBox(m, 0f, 4.7f, 0.30f, 5.7f, 0.1f, 0.02f, ink);
            PrBox(m, 0f, 2.3f, 0.30f, 5.7f, 0.1f, 0.02f, ink);
            PrFit(m, Sponsors[PrMod(v, Sponsors.Length)], 0f, 3.5f, 0.315f, 0f, 1, 5.0f, 1.85f, 0.2f, ink, true);
            PrBox(m, 0f, 1.95f, 0.45f, 5.4f, 0.06f, 0.5f, 0x6c7078);
            foreach (float x in new[] { -1.8f, 0f, 1.8f })
            {
                PrBox(m, x, 5.1f, 0.4f, 0.1f, 0.1f, 0.7f, 0x8a8f96);
                PrBox(m, x, 5.08f, 0.82f, 0.3f, 0.08f, 0.2f, 0xfff3c8);
            }
            return m;
        }

        // ---------- traffic light ----------
        static void PrSignalHead(Mesher m, float x, float y, float z)
        {
            m.Box(0.35f, 1.0f, 0.3f, 0x2c3a2c, new Xf { x = x, y = y, z = z });
            float h = Mathf.PI / 2f, zf = z + 0.165f; int[] cols = { 0xe8392c, 0x5a4a20, 0x1e3a24 }; float[] oy = { 0.3f, 0f, -0.3f };
            for (int i = 0; i < 3; i++)
            {
                m.Cyl(0.11f, 0.11f, 0.04f, 8, cols[i], new Xf { x = x, y = y + oy[i], z = zf, rx = h });
                PrBox(m, x, y + oy[i] + 0.13f, z + 0.2f, 0.28f, 0.03f, 0.12f, 0x1b1f20);
            }
        }

        static Mesher BuildTrafficLight()
        {
            var m = new Mesher();
            m.Tube(V(0f, -0.3f, 0f), V(0f, 4.2f, 0f), 0.1f, 0.07f, 6, 0x3a3f46);
            m.Cyl(0.15f, 0.19f, 0.5f, 6, 0x30343a, new Xf { y = 0.25f });
            PrSignalHead(m, 0f, 3.65f, 0.2f);
            m.Tube(V(0f, 3.1f, 0f), V(0f, 3.1f, 1.8f), 0.05f, 0.05f, 4, 0x3a3f46);
            PrBox(m, 0f, 3.05f, 1.8f, 0.05f, 0.1f, 0.05f, 0x3a3f46);
            PrSignalHead(m, 0f, 2.5f, 1.8f);
            return m;
        }

        // ---------- tyre stack ----------
        static Mesher BuildTyreStack()
        {
            var m = new Mesher(); int[] n = { 4, 5, 4 };
            for (int s = 0; s < 3; s++)
            {
                float x = (s - 1) * 0.7f;
                float hs = n[s] * 0.25f;
                m.Cyl(0.33f, 0.33f, hs, 6, 0x222326, new Xf { x = x, y = hs * 0.5f });
                for (int i = 1 - s % 2; i < n[s]; i += 2) m.Cyl(0.338f, 0.338f, 0.1f, 6, 0xf2f2ee, new Xf { x = x, y = 0.125f + i * 0.25f });
                m.Cyl(0.17f, 0.17f, 0.01f, 4, 0x111214, new Xf { x = x, y = hs + 0.005f });
            }
            return m;
        }

        // ---------- water-filled road barrier ----------
        static Mesher BuildWaterBarrier()
        {
            var m = new Mesher(); float[] prof = { -0.25f, 0f, 0.25f, 0f, 0.25f, 0.5f, 0.14f, 0.9f, -0.14f, 0.9f, -0.25f, 0.5f };
            for (int i = 0; i < 2; i++)
            {
                float c = i == 0 ? -1f : 1f; int body = i == 0 ? 0xd8352c : 0xf2f2ee, band = i == 0 ? 0xf2f2ee : 0xd8352c;
                PrExtrudeX(m, c - 0.99f, c + 0.99f, prof, body);
                PrBox(m, c, 0.3f, 0.26f, 1.9f, 0.12f, 0.02f, band);
                PrBox(m, c, 0.3f, -0.26f, 1.9f, 0.12f, 0.02f, band);
                m.Cyl(0.08f, 0.08f, 0.03f, 8, 0x30343a, new Xf { x = c + 0.5f, y = 0.9f });
            }
            return m;
        }

        // ---------- traffic cone ----------
        static Mesher BuildCone()
        {
            var m = new Mesher();
            m.Box(0.45f, 0.04f, 0.45f, 0x1e1f22, new Xf { y = 0.02f });
            m.Cyl(0.04f, 0.17f, 0.66f, 8, 0xf27a1a, new Xf { y = 0.37f });
            m.Cyl(0.104f, 0.132f, 0.14f, 8, 0xf2f2ee, new Xf { y = 0.33f });
            return m;
        }

        // ---------- parked car ----------
        static Mesher BuildCar(int v)
        {
            var m = new Mesher(); int k = PrMod(v, PrCarCols.Length), body = PrCarCols[k], glass = 0x1d2a33, dark = 0x16171a; float h = Mathf.PI / 2f;
            PrBox(m, 0f, 0.525f, 0f, 1.8f, 0.65f, 4.3f, body);
            PrBox(m, 0f, 1.15f, -0.2f, 1.56f, 0.6f, 2.4f, body);
            PrBox(m, 0f, 1.1f, -0.2f, 1.6f, 0.34f, 2.1f, glass);
            PrBox(m, 0f, 1.1f, 1.01f, 1.4f, 0.34f, 0.04f, glass);
            PrBox(m, 0f, 1.1f, -1.41f, 1.4f, 0.34f, 0.04f, glass);
            PrBox(m, 0f, 0.3f, 2.12f, 1.84f, 0.16f, 0.14f, 0x2a2b2e);
            PrBox(m, 0f, 0.3f, -2.12f, 1.84f, 0.16f, 0.14f, 0x2a2b2e);
            PrBox(m, 0f, 0.6f, 2.16f, 0.7f, 0.18f, 0.04f, 0x1b1c1f);
            foreach (float x in new[] { -0.6f, 0.6f })
            {
                PrBox(m, x, 0.68f, 2.165f, 0.38f, 0.16f, 0.05f, 0xfff3c8);
                PrBox(m, x, 0.7f, -2.165f, 0.38f, 0.14f, 0.05f, 0xd8201c);
            }
            PrBox(m, 0f, 0.52f, -2.165f, 0.5f, 0.12f, 0.03f, 0xf2f2ee);
            if (k == 4) PrBox(m, 0f, 1.52f, -0.2f, 0.5f, 0.14f, 0.2f, 0xfff3c8);
            foreach (float x in new[] { -0.84f, 0.84f }) foreach (float z in new[] { -1.35f, 1.35f })
                {
                    m.Cyl(0.33f, 0.33f, 0.24f, 6, dark, new Xf { x = x, y = 0.33f, z = z, rz = h });
                    m.Cyl(0.16f, 0.16f, 0.02f, 4, 0xbfc3c8, new Xf { x = x * 1.147f, y = 0.33f, z = z, rz = h });
                }
            return m;
        }

        // ---------- road closed barricade ----------
        static void PrStripes(Mesher m, float x0, float x1, float y0, float y1, float z, float pitch, float wid, int hex, bool front)
        {
            float hh = y1 - y0; Vector3 n = V(0f, 0f, front ? 1f : -1f);
            for (float a = x0 - hh; a < x1; a += pitch)
            {
                float b0 = Mathf.Clamp(a, x0, x1), b1 = Mathf.Clamp(a + wid, x0, x1), t0 = Mathf.Clamp(a + hh, x0, x1), t1 = Mathf.Clamp(a + hh + wid, x0, x1);
                if (b1 - b0 < 1e-4f && t1 - t0 < 1e-4f) continue;
                m.Quad(V(b0, y0, z), V(b1, y0, z), V(t0, y1, z), V(t1, y1, z), hex, n);
            }
        }

        static Mesher BuildRoadClosedSign()
        {
            var m = new Mesher(); int white = 0xf2f2ee, red = 0xd8352c;
            foreach (float x in new[] { -0.72f, 0.72f })
            {
                m.Tube(V(x, 0f, 0f), V(x, 1.45f, 0f), 0.03f, 0.03f, 4, white);
                m.Tube(V(x, 1.0f, 0f), V(x, 0f, 0.6f), 0.03f, 0.03f, 4, white);
                m.Tube(V(x, 1.0f, 0f), V(x, 0f, -0.6f), 0.03f, 0.03f, 4, white);
                PrBox(m, x, 0.02f, 0f, 0.06f, 0.04f, 1.3f, 0x3a3f46);
            }
            PrBox(m, 0f, 1.275f, 0f, 1.6f, 0.25f, 0.04f, white);
            PrBox(m, 0f, 0.875f, 0f, 1.6f, 0.5f, 0.04f, white);
            PrBox(m, 0f, 0.425f, 0f, 1.6f, 0.25f, 0.04f, white);
            PrStripes(m, -0.8f, 0.8f, 1.15f, 1.4f, 0.025f, 0.3f, 0.15f, red, true); PrStripes(m, -0.8f, 0.8f, 1.15f, 1.4f, -0.025f, 0.3f, 0.15f, red, false);
            PrStripes(m, -0.8f, 0.8f, 0.3f, 0.55f, 0.025f, 0.3f, 0.15f, red, true); PrStripes(m, -0.8f, 0.8f, 0.3f, 0.55f, -0.025f, 0.3f, 0.15f, red, false);
            PrFit(m, "ROAD CLOSED", 0f, 0.875f, 0.025f, -0.025f, 3, 1.45f, 0.44f, 0.05f, red, true);
            return m;
        }

        // ---------- street name sign ----------
        static Mesher BuildStreetSign(string name, bool pole = true)
        {
            var m = new Mesher();
            if (pole) m.Tube(V(0f, -0.3f, 0f), V(0f, 2.66f, 0f), 0.045f, 0.045f, 6, 0x3a3f46);
            else m.Tube(V(0f, 2.96f, 0f), V(0f, 3.45f, 0f), 0.03f, 0.03f, 4, 0x3a3f46);         // a hanger (the blade hangs from a mast arm)
            PrBox(m, 0f, 2.8f, 0f, 2.0f, 0.32f, 0.03f, 0xf2f2ee);
            PrBox(m, 0f, 2.8f, 0f, 1.94f, 0.26f, 0.034f, 0x1f6b3a);
            PrFit(m, name ?? "", 0f, 2.8f, 0.022f, -0.022f, 3, 1.8f, 0.2f, 0.04f, 0xffffff, false);
            return m;
        }

        // ---------- sponsor banner arch ----------
        static void PrPylon(Mesher m, float x, float clearY, float topY)
        {
            int col = 0xd8dade;
            foreach (float dx in new[] { -0.21f, 0.21f }) foreach (float dz in new[] { -0.21f, 0.21f })
                    PrBox(m, x + dx, (clearY - 0.3f) * 0.5f, dz, 0.08f, clearY + 0.3f, 0.08f, col);
            PrBox(m, x, 0f, 0f, 0.8f, 0.4f, 0.8f, 0x9a9ea6);
            int lv = 0;
            for (float y0 = 0f; y0 < clearY - 0.05f; y0 += 1.2f, lv++)
            {
                float y1 = Mathf.Min(y0 + 1.2f, clearY), s = (lv & 1) == 0 ? 1f : -1f;
                foreach (float dz in new[] { -0.21f, 0.21f })
                {
                    PrBox(m, x, y1 - 0.025f, dz, 0.5f, 0.05f, 0.05f, col);
                    m.Tube(V(x - 0.21f * s, y0, dz), V(x + 0.21f * s, y1, dz), 0.025f, 0.025f, 4, col);
                }
            }
            PrBox(m, x, (clearY + topY) * 0.5f, 0f, 0.5f, topY - clearY, 0.5f, col);
            PrBox(m, x, topY + 0.05f, 0f, 0.62f, 0.1f, 0.62f, 0x9a9ea6);
        }

        static Mesher BuildBannerArch(float half, float clearY, int v)
        {
            var m = new Mesher(); int k = PrMod(v, PrBoardFace.Length), face = PrBoardFace[k], ink = PrBoardInk[k];
            float top = clearY + 1.6f, bw = Mathf.Max(0.5f, 2f * half - 0.5f), pw = Mathf.Max(0.5f, 2f * half - 0.7f), cy = clearY + 0.8f;
            PrPylon(m, -half, clearY, top + 0.35f); PrPylon(m, half, clearY, top + 0.35f);
            PrBox(m, 0f, cy, 0f, bw, 1.6f, 0.5f, 0x6c7078);
            PrBox(m, 0f, clearY + 0.04f, 0f, bw, 0.08f, 0.56f, 0xd8dade);
            PrBox(m, 0f, top - 0.04f, 0f, bw, 0.08f, 0.56f, 0xd8dade);
            foreach (float s in new[] { 1f, -1f })
            {
                PrBox(m, 0f, cy, 0.27f * s, pw, 1.3f, 0.04f, face);
                PrBox(m, 0f, clearY + 0.2f, 0.272f * s, pw, 0.08f, 0.045f, ink);
                PrBox(m, 0f, clearY + 1.4f, 0.272f * s, pw, 0.08f, 0.045f, ink);
            }
            PrFit(m, Sponsors[PrMod(v, Sponsors.Length)], 0f, cy, 0.30f, -0.30f, 3, Mathf.Max(1f, pw - 0.6f), 0.95f, 0.17f, ink, false);
            return m;
        }
    }
}
