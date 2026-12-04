// City theme, part 3: the building meshes. BuildLot(lot, ctx) writes one lot in LOCAL Unity space (origin = footprint centre on the ground, +z = the front
// that faces the street, x across the frontage, `sink` m of wall below y = 0 for sloping ground) into ctx.local / ctx.localGlass, which Decorate appends
// (rotated, tinted) into the merged city meshes. Detail is vertex-coloured quads laid a few centimetres in front of the walls, never textures:
//   towers     glass curtain walls (one glass band per floor + mullions) or a concrete grid (dark glass behind spandrels and piers), lobby, parapet, roof plant
//   shops      shopfront glass, striped awning, sign board with pixel-font lettering, framed upper windows, cornice
//   rowhouses  brick units with stoops, white-trimmed windows, cornices, chimneys      warehouse  corrugated ribs, roller doors, clerestory, sign band
//   grandstand concrete tiers with seat rows and a crowd, side screens, roof on columns, sponsor fascia      park  lawn, path, trees, benches, lamp
//   filler / skyline  plain boxes with a window grid (second row, horizon)
// Glass goes into a separate mesh (specular material) so the towers catch the sun.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static partial class CityTheme
    {
        /// <summary>Scratch meshers + shared prop sources for BuildLot.</summary>
        sealed class LotCtx { public Mesher local = new Mesher { crease = 0f }, localGlass = new Mesher { crease = 0f }; public Mesher[] trees; public Mesher bench, lamp; }

        /// <summary>A building face: o = bottom centre at y = 0, n = outward normal, r = the viewer's right (Unity: cross(up, -n)), half = half width.</summary>
        struct Fc
        {
            public Vector3 o, n, r; public float half;
            public Fc(Vector3 o, Vector3 n, float half) { this.o = o; this.n = n; r = Vector3.Cross(Vector3.up, -n); this.half = half; }
            public Vector3 P(float u, float v, float off) { return o + r * u + Vector3.up * v + n * off; }
        }
        static Fc[] Faces(float hw, float hd, float cx = 0f, float cz = 0f)
        {
            return new[] { new Fc(V(cx, 0, cz + hd), V(0, 0, 1), hw), new Fc(V(cx + hw, 0, cz), V(1, 0, 0), hd), new Fc(V(cx, 0, cz - hd), V(0, 0, -1), hw), new Fc(V(cx - hw, 0, cz), V(-1, 0, 0), hd) };
        }
        static void Rect(Mesher m, Fc f, float u0, float u1, float v0, float v1, float off, int col) { m.Quad(f.P(u0, v0, off), f.P(u1, v0, off), f.P(u0, v1, off), f.P(u1, v1, off), col, f.n); }
        static void Body(Mesher m, float w, float d, float y0, float y1, int col, float cx = 0f, float cz = 0f) { m.Box(w, y1 - y0, d, col, new Xf { x = cx, y = (y0 + y1) * 0.5f, z = cz }); }
        static int Pick(int[] a, int v) { return a[((v % a.Length) + a.Length) % a.Length]; }

        static readonly int[] GlassCols = { 0x5d7fa3, 0x6b8fb5, 0x4f6f92, 0x7aa0bf, 0x5a8a8c, 0x7d8fa0 }, MullCols = { 0xd9dde0, 0x9ea6ae, 0x3c4450, 0xc8c2b6 };
        static readonly int[] ConcCols = { 0xcfc9bd, 0xb8b2a6, 0xd8d2c4, 0xa9a296, 0xe0dbd0, 0xc2b8a8 }, WinDark = { 0x2c3846, 0x34404c, 0x3a4650 };
        static readonly int[] ShopCols = { 0xe8d9b8, 0xc96f4a, 0x6fa3a0, 0xd9a441, 0x8aa0b8, 0xb0473a, 0xe6e2da, 0x9a7e6a, 0xd7b9a0, 0x7f9a6a };
        static readonly int[] AwnA = { 0xd8352c, 0x2a8a4a, 0x2f6cd4, 0xf2c230, 0x25272b, 0xe07a1f }, Bricks = { 0x9b4a34, 0x8a3f2e, 0xa65a3e, 0x7e3a2c, 0xb06a4a, 0x96503c };
        static readonly int[] WareCols = { 0xa7b0b6, 0x8f9aa2, 0xb9a58a, 0x7d8b7a, 0xc4beb2, 0x9aa7a0 }, DoorCols = { 0x1f3a2a, 0x25272b, 0x7a2a22, 0x23355a };
        static readonly string[] ShopWords = { "CAFE", "DELI", "PIZZA", "BOOKS", "BAKERY", "DINER", "TOYS", "FLOWERS", "BIKES", "RECORDS", "NOODLES", "SHOES", "BAR", "GROCERY", "DONUTS", "HARDWARE" };
        static readonly string[] WareWords = { "DEPOT", "FREIGHT", "STORAGE", "MILL WORKS", "PARTS", "PRINTING" };
        const int TRIM = 0xefe9dc, IRON = 0x2f3338;

        static void LotBuild(CityLot lot, LotCtx c, float sink)
        {
            switch (lot.kind)
            {
                case "downtown": Tower(c, lot, sink); break;
                case "shops": Shop(c, lot, sink); break;
                case "rowhouses": RowHouses(c, lot, sink); break;
                case "warehouse": Warehouse(c, lot, sink); break;
                case "grandstand": Grandstand(c, lot, sink); break;
                case "park": Park(c, lot); break;
                default: Filler(c.local, c.localGlass, lot.w, lot.d, lot.h, lot.variant, sink, false); break;
            }
        }

        static void Parapet(Mesher m, float w, float d, float y, float ph, int col, float cx = 0f, float cz = 0f)
        {
            m.Box(w, ph, 0.3f, col, new Xf { x = cx, y = y + ph * 0.5f, z = cz + d * 0.5f - 0.15f }); m.Box(w, ph, 0.3f, col, new Xf { x = cx, y = y + ph * 0.5f, z = cz - d * 0.5f + 0.15f });
            m.Box(0.3f, ph, d - 0.6f, col, new Xf { x = cx + w * 0.5f - 0.15f, y = y + ph * 0.5f, z = cz }); m.Box(0.3f, ph, d - 0.6f, col, new Xf { x = cx - w * 0.5f + 0.15f, y = y + ph * 0.5f, z = cz });
        }

        static void RoofPlant(Mesher m, float w, float d, float y, int v, int n)
        {
            for (int k = 0; k < n; k++)
            {
                float hx = Hash(v, k, 1) - 0.5f, hz = Hash(v, k, 2) - 0.5f, bw = 1.4f + 2.2f * Hash(v, k, 3), bd = 1.2f + 1.8f * Hash(v, k, 4), bh = 0.9f + 1.4f * Hash(v, k, 5);
                m.Box(bw, bh, bd, k % 2 == 0 ? 0xb9bcbf : 0x9da2a6, new Xf { x = hx * (w - bw - 1.5f), y = y + bh * 0.5f, z = hz * (d - bd - 1.5f) });
            }
        }

        /// <summary>Plain block with a window grid on all four faces (second row, skyline): dark glass behind spandrel bands every `band` m and piers every 2.6 m.</summary>
        static void Filler(Mesher m, Mesher glass, float w, float d, float h, int v, float sink, bool skyline)
        {
            int body = Pick(ConcCols, v), win = Pick(WinDark, v / 3); float band = skyline ? 7.2f : 3.5f, hw = w * 0.5f, hd = d * 0.5f;
            if (Hash(v, 9) < 0.35f) { body = Pick(MullCols, v); win = Pick(GlassCols, v); }
            Body(m, w, d, -sink, h, body);
            foreach (var f in Faces(hw, hd))
            {
                float y0 = skyline ? 4f : 3.6f, y1 = h - 1.2f; if (y1 <= y0 + 2f) continue;
                Rect(glass, f, -f.half + 0.6f, f.half - 0.6f, y0, y1, 0.02f, win);
                for (float y = y0; y < y1 - 0.5f; y += band) Rect(m, f, -f.half + 0.6f, f.half - 0.6f, y, y + (skyline ? 2.4f : 1.05f), 0.06f, body);
                if (!skyline) { int n = Mathf.Max(1, Mathf.RoundToInt((2f * f.half - 1.2f) / 2.6f)); for (int i = 0; i <= n; i++) { float u = -f.half + 0.6f + (2f * f.half - 1.2f) * i / n; Rect(m, f, u - 0.22f, u + 0.22f, y0, y1, 0.12f, body); } }
            }
            if (!skyline) { Parapet(m, w, d, h, 0.9f, body); RoofPlant(m, w, d, h, v, 1 + v % 2); }
        }

        static void Tower(LotCtx c, CityLot lot, float sink)
        {
            Mesher m = c.local, g = c.localGlass; float W = lot.w, D = lot.d, H = lot.h; int v = lot.variant, style = v % 3;
            int body = style == 1 ? Pick(ConcCols, v / 3) : Pick(MullCols, v / 3), glassC = Pick(GlassCols, v / 7), pod = Kit.Shade(Pick(ConcCols, v / 5), 0.82f);
            const float POD = 5.4f, FL = 3.6f;
            Body(m, W, D, -sink, POD, pod);
            float inset = style == 2 ? 0.8f : 0.4f, sw = W - 2f * inset, sd = D - 2f * inset;
            Body(m, sw, sd, POD, style == 2 ? H - 7f : H, body);
            // lobby: dark glass behind slim mullions, a canopy over the door
            var fr = Faces(W * 0.5f, D * 0.5f)[0];
            Rect(g, fr, -fr.half + 1f, fr.half - 1f, 0.25f, POD - 0.9f, 0.03f, 0x26323c);
            for (float u = -fr.half + 1f; u <= fr.half - 0.9f; u += 2.2f) Rect(m, fr, u - 0.08f, u + 0.08f, 0.25f, POD - 0.9f, 0.06f, 0x9aa2aa);
            m.Box(W * 0.45f, 0.25f, 2.4f, 0x3a4048, new Xf { y = POD - 1.0f, z = D * 0.5f + 1.1f });
            m.Box(W + 0.2f, 0.4f, D + 0.2f, Kit.Shade(pod, 0.9f), new Xf { y = POD - 0.1f });
            float top = style == 2 ? H - 7f : H - 1.4f;
            foreach (var f in Faces(sw * 0.5f, sd * 0.5f))
            {
                float u0 = -f.half + 0.4f, u1 = f.half - 0.4f;
                if (style != 1)
                {
                    int k = 0;
                    for (float y = POD + 0.3f; y + FL <= top + 0.1f; y += FL, k++) Rect(g, f, u0, u1, y + 0.9f, y + FL - 0.15f, 0.03f, k % 5 == (v & 3) ? Kit.Shade(glassC, 1.12f) : glassC);
                    int n = Mathf.Max(2, Mathf.RoundToInt((u1 - u0) / 2.4f));
                    for (int i = 0; i <= n; i++) { float u = u0 + (u1 - u0) * i / n; Rect(m, f, u - 0.09f, u + 0.09f, POD + 0.3f, top, 0.07f, Pick(MullCols, v / 5 + 1)); }
                }
                else
                {
                    Rect(g, f, u0, u1, POD + 0.3f, top, 0.02f, Pick(WinDark, v));
                    for (float y = POD + 0.3f; y < top - 0.5f; y += FL) Rect(m, f, u0, u1, y, y + 1.15f, 0.07f, body);
                    int n = Mathf.Max(2, Mathf.RoundToInt((u1 - u0) / 2.0f));
                    for (int i = 0; i <= n; i++) { float u = u0 + (u1 - u0) * i / n; Rect(m, f, u - 0.28f, u + 0.28f, POD + 0.3f, top, 0.14f, body); }
                }
            }
            if (style == 2)
            {
                // a glass crown: set back, banded, with a slim spire
                float cw = sw * 0.62f, cd = sd * 0.62f; Body(m, cw, cd, H - 7f, H + 3f, body);
                foreach (var f in Faces(cw * 0.5f, cd * 0.5f)) for (float y = H - 6.5f; y < H + 2.5f; y += 1.8f) Rect(g, f, -f.half + 0.3f, f.half - 0.3f, y, y + 1.2f, 0.03f, Kit.Shade(glassC, 1.18f));
                m.Tube(V(0, H + 3f, 0), V(0, H + 12f, 0), 0.25f, 0.06f, 5, 0xd9dde0);
            }
            else
            {
                Parapet(m, sw, sd, H, 1.1f, Kit.Shade(body, 0.92f)); RoofPlant(m, sw, sd, H, v, 2 + v % 2);
                if (H > 48f) m.Tube(V(sw * 0.2f, H, -sd * 0.15f), V(sw * 0.2f, H + 9f, -sd * 0.15f), 0.12f, 0.05f, 4, 0x9aa2aa);
            }
        }

        static void Shop(LotCtx c, CityLot lot, float sink)
        {
            Mesher m = c.local, g = c.localGlass; float w = lot.w, d = lot.d, h = lot.h, hw = w * 0.5f; int v = lot.variant;
            int floors = Mathf.Max(1, Mathf.RoundToInt((h - 4.4f) / 3.3f) + 1), body = Pick(ShopCols, v), trim = (v & 1) == 0 ? TRIM : Kit.Shade(body, 0.8f);
            Body(m, w, d, -sink, h, body);
            var f = Faces(hw, d * 0.5f)[0];
            // ground floor: pilasters, shop window, door, stall riser
            Rect(m, f, -hw, -hw + 0.5f, 0f, 4.4f, 0.05f, trim); Rect(m, f, hw - 0.5f, hw, 0f, 4.4f, 0.05f, trim);
            Rect(m, f, -hw + 0.5f, hw - 0.5f, 0f, 0.5f, 0.05f, trim);
            Rect(g, f, -hw + 0.8f, hw - 0.8f, 0.5f, 3.15f, 0.03f, 0x2f3d48);
            float du = (v & 2) == 0 ? hw - 1.6f : -hw + 1.6f; Rect(m, f, du - 0.6f, du + 0.6f, 0.05f, 2.7f, 0.06f, Pick(DoorCols, v / 2));
            // awning (striped, sloping out 1.3 m) with a valance
            int a = Pick(AwnA, v / 3), b = 0xf4f1e8; int n = Mathf.Max(2, Mathf.RoundToInt((w - 1.2f) / 0.55f));
            for (int i = 0; i < n; i++)
            {
                float u0 = -hw + 0.6f + (w - 1.2f) * i / n, u1 = -hw + 0.6f + (w - 1.2f) * (i + 1) / n; int col = (i & 1) == 0 ? a : b;
                m.Quad(f.P(u0, 2.75f, 1.3f), f.P(u1, 2.75f, 1.3f), f.P(u0, 3.35f, 0.02f), f.P(u1, 3.35f, 0.02f), col, f.n + Vector3.up);
                Rect(m, new Fc(f.o + f.n * 1.3f, f.n, hw), u0, u1, 2.45f, 2.75f, 0f, col);
            }
            // sign board with the shop's name
            string word = ShopWords[((v / 5) % ShopWords.Length + ShopWords.Length) % ShopWords.Length]; int sign = Pick(AwnA, v / 3 + 2), ink = sign == 0xf2c230 ? 0x25272b : 0xffffff;
            Rect(m, f, -hw + 0.9f, hw - 0.9f, 3.5f, 4.25f, 0.12f, sign);
            float px = Mathf.Min(0.085f, (w - 2.4f) / PixelFont.Cells(word)); float tw = TextWidth(word, px);
            Text(m, word, f.P(-tw * 0.5f, 3.875f - 3.5f * px, 0.14f), f.r, Vector3.up, px, ink, f.n);
            // upper floors: framed windows
            int nw = Mathf.Max(1, Mathf.FloorToInt((w - 1f) / 2.6f)); float sp = (w - 1f) / nw;
            for (int k = 1; k < floors; k++)
            {
                float y = 4.4f + (k - 1) * 3.3f;
                for (int i = 0; i < nw; i++) { float u = -hw + 0.5f + sp * (i + 0.5f); Rect(m, f, u - 0.66f, u + 0.66f, y + 0.75f, y + 2.6f, 0.04f, trim); Rect(g, f, u - 0.52f, u + 0.52f, y + 0.88f, y + 2.47f, 0.07f, 0x3a4a58); }
            }
            foreach (var fs in new[] { Faces(hw, d * 0.5f)[1], Faces(hw, d * 0.5f)[3] })
                for (int k = 1; k < floors; k++) for (int i = 0; i < 2; i++) { float y = 4.4f + (k - 1) * 3.3f, u = (i == 0 ? -1f : 1f) * d * 0.22f; Rect(g, fs, u - 0.5f, u + 0.5f, y + 0.9f, y + 2.4f, 0.03f, 0x3a4a58); }
            m.Box(w + 0.3f, 0.4f, 0.6f, trim, new Xf { y = h - 0.2f, z = d * 0.5f - 0.15f });
            m.Box(w, 0.9f, 0.25f, body, new Xf { y = h + 0.45f, z = d * 0.5f - 0.12f });
            RoofPlant(m, w, d, h, v, 1);
            if (v % 5 == 0) { float tx = (Hash(v, 6) - 0.5f) * (w - 3f); for (int k = 0; k < 4; k++) m.Tube(V(tx + (k & 1) * 1.4f - 0.7f, h, -d * 0.2f + (k >> 1) * 1.4f - 0.7f), V(tx + (k & 1) * 1.4f - 0.7f, h + 1.8f, -d * 0.2f + (k >> 1) * 1.4f - 0.7f), 0.06f, 0.06f, 4, IRON); m.Cyl(1.0f, 1.0f, 2.0f, 8, 0x8a6a4a, new Xf { x = tx, y = h + 2.8f, z = -d * 0.2f }); m.Cone(1.1f, 0.8f, 8, 0x5a4636, new Xf { x = tx, y = h + 4.2f, z = -d * 0.2f }); }
        }

        static void RowHouses(LotCtx c, CityLot lot, float sink)
        {
            Mesher m = c.local, g = c.localGlass; int v = lot.variant, units = Mathf.Max(1, Mathf.RoundToInt(lot.w / 6.2f)); float uw = lot.w / units, d = lot.d;
            int floors = Mathf.Max(2, Mathf.RoundToInt((lot.h - 1f) / 3.2f));
            for (int i = 0; i < units; i++)
            {
                float cx = -lot.w * 0.5f + uw * (i + 0.5f), hu = floors * 3.2f + 1.0f + (Hash(v, i, 3) < 0.4f ? 0.6f : 0f); int brick = Pick(Bricks, v + i * 3), door = Pick(DoorCols, v + i);
                Body(m, uw, d, -sink, hu, brick, cx);
                var f = new Fc(V(cx, 0, d * 0.5f), V(0, 0, 1), uw * 0.5f); float du = ((v + i) & 1) == 0 ? uw * 0.5f - 1.25f : -uw * 0.5f + 1.25f, wu = -du * 0.55f;
                for (int k = 0; k < 3; k++) m.Box(1.7f, 0.2f * (k + 1), 0.45f, 0xb9b2a6, new Xf { x = cx - du, y = 0.1f * (k + 1), z = d * 0.5f + 1.35f - 0.45f * k });     // stoop (local x mirrored: the viewer's right is -x)
                Rect(m, f, du - 0.62f, du + 0.62f, 0.6f, 3.25f, 0.04f, TRIM); Rect(m, f, du - 0.5f, du + 0.5f, 0.6f, 2.75f, 0.07f, door); Rect(g, f, du - 0.5f, du + 0.5f, 2.85f, 3.15f, 0.07f, 0x3a4a58);
                Rect(m, f, wu - 0.75f, wu + 0.75f, 1.0f, 2.9f, 0.04f, TRIM); Rect(g, f, wu - 0.6f, wu + 0.6f, 1.12f, 2.78f, 0.07f, 0x34424e);
                for (int k = 1; k < floors; k++)
                {
                    float y = 0.6f + 3.2f * k;
                    foreach (float u in new[] { -uw * 0.24f, uw * 0.24f })
                    {
                        Rect(m, f, u - 0.62f, u + 0.62f, y + 0.4f, y + 2.35f, 0.04f, TRIM); Rect(g, f, u - 0.5f, u + 0.5f, y + 0.52f, y + 2.23f, 0.07f, 0x34424e);
                        Rect(m, f, u - 0.72f, u + 0.72f, y + 2.35f, y + 2.6f, 0.1f, 0xd8d2c4);
                    }
                }
                m.Box(uw + 0.05f, 0.5f, 0.55f, Kit.Shade(brick, 0.75f), new Xf { x = cx, y = hu - 0.25f, z = d * 0.5f - 0.05f });
                m.Box(uw, 0.25f, 0.3f, TRIM, new Xf { x = cx, y = hu - 0.62f, z = d * 0.5f + 0.02f });
                m.Box(0.8f, 1.5f, 0.8f, Kit.Shade(brick, 0.9f), new Xf { x = cx + uw * 0.3f, y = hu + 0.75f, z = -d * 0.3f });
            }
        }

        static void Warehouse(LotCtx c, CityLot lot, float sink)
        {
            Mesher m = c.local, g = c.localGlass; float w = lot.w, d = lot.d, H = lot.h, hw = w * 0.5f; int v = lot.variant, body = Pick(WareCols, v), rib = Kit.Shade(body, 0.86f);
            Body(m, w, d, -sink, H, body);
            var faces = Faces(hw, d * 0.5f); var f = faces[0];
            for (float u = -hw + 0.3f; u < hw - 0.6f; u += 0.9f) Rect(m, f, u, u + 0.45f, 0.6f, H - 0.4f, 0.03f, rib);
            foreach (var fs in new[] { faces[1], faces[3] }) for (float u = -fs.half + 0.3f; u < fs.half - 0.6f; u += 0.9f) Rect(m, fs, u, u + 0.45f, 0.6f, H - 0.4f, 0.03f, rib);
            Rect(m, f, -hw, hw, 0f, 0.6f, 0.05f, 0x6a6e72);
            int doors = w > 21f ? 2 : 1;
            for (int k = 0; k < doors; k++)
            {
                float du = doors == 1 ? -hw * 0.3f : (k == 0 ? -hw * 0.5f : hw * 0.2f);
                Rect(m, f, du - 2.4f, du + 2.4f, 0f, 4.9f, 0.06f, 0x3a3e44); Rect(m, f, du - 2.15f, du + 2.15f, 0.05f, 4.6f, 0.08f, 0xb9bcbf);
                for (int s = 1; s < 8; s++) Rect(m, f, du - 2.15f, du + 2.15f, 0.05f + s * 0.57f, 0.1f + s * 0.57f, 0.09f, 0x8d9094);
            }
            float pd = hw - 1.6f; Rect(m, f, pd - 0.5f, pd + 0.5f, 0f, 2.3f, 0.07f, Pick(DoorCols, v));
            Rect(g, f, -hw + 1f, hw - 1f, H - 1.9f, H - 1.2f, 0.08f, 0x3a4652);
            string word = WareWords[((v / 3) % WareWords.Length + WareWords.Length) % WareWords.Length]; float px = Mathf.Min(0.1f, (w - 4f) / PixelFont.Cells(word)), tw = TextWidth(word, px);
            int band = (v & 1) == 0 ? 0x23355a : 0x7a2a22; Rect(m, f, -tw * 0.5f - 0.5f, tw * 0.5f + 0.5f, 5.3f, 5.5f + 7f * px + 0.2f, 0.1f, band);
            Text(m, word, f.P(-tw * 0.5f, 5.4f + 0.1f, 0.12f), f.r, Vector3.up, px, 0xf4f1e8, f.n);
            Parapet(m, w, d, H, 0.6f, Kit.Shade(body, 0.92f));
            for (int k = 0; k < 3; k++) m.Box(2.2f, 0.5f, 3.2f, 0xc9d6dc, new Xf { x = (k - 1) * w * 0.28f, y = H + 0.25f, z = -d * 0.1f });
            m.Cyl(0.5f, 0.5f, 1.4f, 8, 0x9da2a6, new Xf { x = w * 0.3f, y = H + 0.7f, z = d * 0.25f });
        }

        static void Grandstand(LotCtx c, CityLot lot, float sink)
        {
            Mesher m = c.local; float w = lot.w, d = lot.d, hw = w * 0.5f, hd = d * 0.5f; int v = lot.variant;
            const int ROWS = 7; const float TREAD = 1.3f, RISE = 0.62f, BASE = 1.7f; const int CONC = 0xcdcac3;
            int seatA = Pick(new[] { 0x2f6cd4, 0xd8352c, 0x2a8a4a, 0xf2c230 }, v), seatB = Kit.Shade(seatA, 0.8f);
            for (int k = 0; k < ROWS; k++)
            {
                float zf = hd - 0.6f - k * TREAD, yt = BASE + k * RISE;
                Body(m, w, zf + hd, -sink, yt, CONC, 0f, (zf - hd) * 0.5f);
                m.Quad(V(-hw + 0.3f, yt + 0.02f, zf - TREAD + 0.15f), V(hw - 0.3f, yt + 0.02f, zf - TREAD + 0.15f), V(-hw + 0.3f, yt + 0.02f, zf - 0.55f), V(hw - 0.3f, yt + 0.02f, zf - 0.55f), (k & 1) == 0 ? seatA : seatB, Vector3.up);
                for (float x = -hw + 0.6f; x < hw - 0.6f; x += 0.55f)
                {
                    float hh = Hash(x * 3.1f + v, k, 7); if (hh < 0.22f) continue;
                    int shirt = Pick(new[] { 0xd8352c, 0xf2f0ea, 0x2f6cd4, 0xf2c230, 0x2a8a4a, 0x25272b, 0xe07a1f, 0x8a4fc0 }, (int)(hh * 97f)), skin = Pick(new[] { 0xe8b48a, 0xc68a5e, 0x8a5a3a, 0xf0c8a0 }, (int)(hh * 53f));
                    float z = zf - 0.5f, y = yt + 0.02f;
                    m.Quad(V(x + 0.2f, y, z), V(x - 0.2f, y, z), V(x + 0.2f, y + 0.75f, z), V(x - 0.2f, y + 0.75f, z), shirt, Vector3.forward);
                    m.Quad(V(x + 0.11f, y + 0.77f, z), V(x - 0.11f, y + 0.77f, z), V(x + 0.11f, y + 1.02f, z), V(x - 0.11f, y + 1.02f, z), skin, Vector3.forward);
                }
            }
            float topY = BASE + (ROWS - 1) * RISE, roofY = topY + 4.2f;
            m.Box(w, roofY - topY + 0.2f, 0.3f, CONC, new Xf { y = (roofY + topY) * 0.5f, z = -hd + 0.15f });
            foreach (int sg in new[] { -1, 1 }) m.Box(0.3f, roofY - 0.2f, d, Kit.Shade(CONC, 0.9f), new Xf { x = sg * (hw + 0.15f), y = (roofY - 0.2f) * 0.5f, z = 0f });
            for (float x = -hw + 0.5f; x <= hw - 0.4f; x += Mathf.Max(6f, (w - 1f) / Mathf.Max(1, Mathf.RoundToInt((w - 1f) / 8f)))) m.Box(0.35f, roofY - topY, 0.35f, 0x8e949a, new Xf { x = x, y = (roofY + topY) * 0.5f, z = -hd + 0.6f });
            m.Box(w + 1.2f, 0.3f, d + 1.2f, 0xe8eaec, new Xf { y = roofY + 0.15f, z = 0.6f });
            int fasc = Pick(PrBoardFace, v / 3), fink = Pick(PrBoardInk, v / 3); m.Box(w + 1.2f, 1.2f, 0.25f, fasc, new Xf { y = roofY - 0.35f, z = hd + 1.2f });
            string sp = Sponsors[((v / 7) % Sponsors.Length + Sponsors.Length) % Sponsors.Length]; float px = Mathf.Min(0.13f, (w - 2f) / PixelFont.Cells(sp)), tw = TextWidth(sp, px);
            var ff = new Fc(V(0, 0, hd + 1.33f), V(0, 0, 1), hw);
            Text(m, sp, ff.P(-tw * 0.5f, roofY - 0.35f - 3.5f * px, 0f), ff.r, Vector3.up, px, fink, ff.n);
            m.Box(w, BASE, 0.62f, fasc, new Xf { y = BASE * 0.5f, z = hd - 0.31f });
            Text(m, sp, ff.P(-tw * 0.5f, BASE * 0.5f - 3.5f * px, -1.32f), ff.r, Vector3.up, px, fink, ff.n);
        }

        static void Park(LotCtx c, CityLot lot)
        {
            Mesher m = c.local; float hw = lot.w * 0.5f, hd = lot.d * 0.5f; int v = lot.variant;
            m.Quad(V(-hw, 0.05f, -hd), V(hw, 0.05f, -hd), V(-hw, 0.05f, hd), V(hw, 0.05f, hd), (v & 1) == 0 ? 0x6e9a48 : 0x649043, Vector3.up);
            float px0 = (Hash(v, 1) - 0.5f) * (lot.w - 6f);
            m.Quad(V(px0 - 1f, 0.08f, -hd), V(px0 + 1f, 0.08f, -hd), V(px0 - 1f, 0.08f, hd), V(px0 + 1f, 0.08f, hd), 0xcbbf9e, Vector3.up);
            foreach (var f in Faces(hw, hd)) m.Box(2f * f.half, 0.16f, 0.2f, 0xa9a69e, new Xf { x = f.o.x - f.n.x * 0.1f, y = 0.08f, z = f.o.z - f.n.z * 0.1f, ry = Mathf.Atan2(f.n.x, f.n.z) });
            int nt = Mathf.Max(2, Mathf.RoundToInt(lot.w / 6.5f));
            for (int k = 0; k < nt; k++)
            {
                float x = -hw + 2.5f + (lot.w - 5f) * (k + 0.5f) / nt + (Hash(v, k, 2) - 0.5f) * 2f, z = -hd + 2.5f + (lot.d - 6f) * Hash(v, k, 3);
                if (Mathf.Abs(x - px0) < 2.2f) x += 3f; if (x > hw - 2f) continue;
                float sc = 1.2f + 0.5f * Hash(v, k, 4);
                m.AppendTransformed(c.trees[k % c.trees.Length], new Xf { x = x, y = 0f, z = z, ry = Hash(v, k, 5) * 6.28f, s = sc }.Matrix(), Color.white);
            }
            for (int k = 0; k < 2; k++) { float x = px0 + (k == 0 ? -3f : 3f); if (Mathf.Abs(x) < hw - 1.5f) m.AppendTransformed(c.bench, new Xf { x = x, y = 0.05f, z = hd - 1.6f }.Matrix(), Color.white); }
            m.AppendTransformed(c.lamp, new Xf { x = px0 + 1.8f, z = hd - 3.5f }.Matrix(), Color.white);
        }
    }
}
