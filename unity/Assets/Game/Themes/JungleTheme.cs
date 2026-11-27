// The `jungle` theme (port of src/track/themes/jungle.js): "Mossy Ruins" - dense mist-green jungle, overgrown stone ruins, rivers, dappled warm light.
// Track-specific data lives in the track def (data/tracks/MossyRuins.cs): terrain.extra river / pool / lake / fall, scenery.clearZones and
// TrackDef.extra["jungle"] (bridges, gates, pyramid, statues, torches - read by JungleDeco). Prop builders are copied from the web code and build
// Mesher.Web() meshes (web coordinates). Terrain functions run in Unity space: `wx = -x` is the web x (see Theme.cs).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    // ---------------------------------------------------------------- track data blocks (WEB coordinates)
    public sealed class RiverDef { public float w = 8f; public float[][] pts; }
    public sealed class PoolDef { public float x, z, r; }
    public sealed class FallDef { public float x, z0, w, height, ramp = 14f; }
    public sealed class BridgeDef { public float s, half = 13f, total = 34f, yS, thick = 1.15f, bse = -4.5f; }
    public sealed class GateDef { public float s; public string kind = "sun"; }
    public sealed class PyramidDef { public float x, z, size = 34f; public int tiers = 5; }
    public sealed class StatueDef { public float x, z, yaw, scale = 1f; }
    public sealed class TorchRun { public float s0, s1, every; }
    public sealed class JungleDef
    {
        public List<BridgeDef> bridges = new List<BridgeDef>(); public List<GateDef> gates = new List<GateDef>(); public PyramidDef pyramid;
        public List<StatueDef> statues = new List<StatueDef>(); public List<TorchRun> torches = new List<TorchRun>(); public int shafts = 12;
    }

    public static class JungleTheme
    {
        public const float WATER_LEVEL = -0.6f;
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static float Hash3(double x, double y, double z) { return (float)Prim.Hash3(x, y, z); }

        // ---------------------------------------------------------------- shared shape helpers
        static readonly Dictionary<string, Vector3[]> icoCache = new Dictionary<string, Vector3[]>();
        static Vector3[] IcoGeo(int detail, int seed, float amp = 0.35f)
        {
            string key = detail + ":" + seed + ":" + amp; Vector3[] g;
            if (!icoCache.TryGetValue(key, out g)) icoCache[key] = g = Prim.Jitter(Prim.IcoRaw(1f, detail), amp, seed);
            return g;
        }

        /// <summary>Lumpy leafy blob with a 3-tone vertical gradient. pal = [dark, mid, light].</summary>
        static void Blob(Mesher m, float cx, float cy, float cz, float rx, float ry, float rz, int[] pal, int detail = 1, int seed = 0, float rot = 0f, float amp = 0.35f)
        {
            m.Add(IcoGeo(detail, seed, amp), new Xf { x = cx, y = cy, z = cz, sx = rx, sy = ry, sz = rz, ry = rot }, (x, y, z) => y > cy + ry * 0.3f ? pal[2] : y > cy - ry * 0.25f ? pal[1] : pal[0]);
        }

        static void Leaf(Mesher m, Vector3 o, float ang, float len, float rise, float droop, float w, int col, int S = 4)
        {
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            Func<float, float, float, Vector3> P = (lx, ly, lz) => new Vector3(o.x + lx * ca + lz * sa, o.y + ly, o.z - lx * sa + lz * ca);
            var rows = new Vector3[S + 1][];
            for (int j = 0; j <= S; j++)
            {
                float t = (float)j / S, x = len * t, y = rise * t - droop * t * t;
                float hw = w * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 0.92f + 0.07f));
                rows[j] = new[] { P(x, y - hw * 0.3f, hw), P(x, y, 0), P(x, y - hw * 0.3f, -hw) };
            }
            for (int j = 0; j < S; j++)
            {
                var a = rows[j]; var b = rows[j + 1];
                m.Tri(a[0], a[1], b[1], col); m.Tri(a[0], b[1], b[0], col);
                m.Tri(a[1], a[2], b[2], col); m.Tri(a[1], b[2], b[1], col);
            }
        }

        static readonly int[] GREEN_A = { 0x2a6e34, 0x3c8f3e, 0x63b84c };
        static readonly int[] GREEN_B = { 0x1f6a3c, 0x2f8a46, 0x4fae55 };
        static readonly int[] GREEN_C = { 0x3b7d2a, 0x55a238, 0x86cc54 };
        static readonly int[] BARK = { 0x6a4a30, 0x7d5a3a };
        static readonly int[] STONE = { 0xa9a58d, 0x9b9780, 0xb5b097, 0x8f8c76 };
        static readonly int[] MOSS = { 0x5f8a3e, 0x6f9a48, 0x7aa850 };

        static void Vine(Mesher m, float x, float y, float z, float len, int col = 0x2f7a35, float r = 0.05f)
        {
            float px = x, py = y, pz = z; const int n = 3;
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n, nx = x + Mathf.Sin(t * 5f + x) * 0.25f, nz = z + Mathf.Cos(t * 4f + z) * 0.25f, ny = y - len * t;
                m.Tube(V(px, py, pz), V(nx, ny, nz), r, r * 0.8f, 3, col);
                if (k % 2 == 1) m.Tri(V(nx, ny, nz), V(nx + 0.35f, ny - 0.15f, nz + 0.05f), V(nx + 0.05f, ny - 0.4f, nz + 0.3f), 0x56b04a);
                px = nx; py = ny; pz = nz;
            }
        }

        // ---------------------------------------------------------------- builders (web coordinates)
        static Mesher BuildCanopyTree()
        {
            var m = Mesher.Web();
            var pts = new[] { V(0, -0.2f, 0), V(0.35f, 3.4f, 0.1f), V(0.9f, 6.8f, 0), V(1.2f, 9.8f, -0.2f) };
            var rad = new[] { 0.95f, 0.72f, 0.55f, 0.42f };
            for (int i = 0; i < 3; i++) m.Tube(pts[i], pts[i + 1], rad[i], rad[i + 1], 7, BARK[i & 1]);
            for (int k = 0; k < 4; k++)        // buttress roots
            {
                float a = k * 1.7f + 0.4f;
                m.Tube(V(Mathf.Cos(a) * 1.9f, -0.15f, Mathf.Sin(a) * 1.9f), V(Mathf.Cos(a) * 0.35f, 2.2f, Mathf.Sin(a) * 0.35f), 0.22f, 0.12f, 4, BARK[0]);
            }
            float cx = 1.2f, cz = -0.2f;
            Blob(m, cx, 11.6f, cz, 4.6f, 2.0f, 4.6f, GREEN_A, 1, 1);
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.257f + 0.3f, r = 4.3f + (k % 2) * 1.0f;
                Blob(m, cx + Mathf.Cos(a) * r, 10.2f + (k % 3) * 0.55f, cz + Mathf.Sin(a) * r, 3.3f, 1.4f, 3.3f, k % 2 != 0 ? GREEN_B : GREEN_A, 0, k + 3);
            }
            Blob(m, cx + 0.6f, 13.4f, cz - 0.4f, 2.8f, 1.3f, 2.8f, GREEN_C, 0, 9);
            for (int k = 0; k < 2; k++) { float a = k * 3.1f + 0.9f; Vine(m, cx + Mathf.Cos(a) * 4.8f, 10.3f, cz + Mathf.Sin(a) * 4.8f, 4.5f + k * 2); }
            return m;
        }

        static Mesher BuildSlimTree()
        {
            var m = Mesher.Web();
            var pts = new[] { V(0, -0.2f, 0), V(-0.3f, 4.5f, 0.2f), V(0.2f, 9f, 0), V(0.5f, 13.6f, -0.3f) };
            var rad = new[] { 0.5f, 0.38f, 0.3f, 0.22f };
            for (int i = 0; i < 3; i++) m.Tube(pts[i], pts[i + 1], rad[i], rad[i + 1], 6, BARK[(i + 1) & 1]);
            Blob(m, 0.5f, 14.4f, -0.3f, 2.6f, 1.6f, 2.6f, GREEN_C, 0, 4);
            Blob(m, -1.6f, 13.0f, 0.6f, 1.9f, 1.1f, 1.9f, GREEN_B, 0, 5);
            Blob(m, 2.0f, 12.6f, -1.2f, 1.9f, 1.1f, 1.9f, GREEN_A, 0, 6);
            Blob(m, 0.4f, 11.4f, 1.8f, 1.7f, 1.0f, 1.7f, GREEN_B, 0, 7);
            Vine(m, -1.0f, 12.5f, 0.9f, 5.5f);
            return m;
        }

        static Mesher BuildBamboo()
        {
            var m = Mesher.Web();
            int[] cols = { 0x93bf45, 0x7fa83a, 0xa6cf55 };
            for (int k = 0; k < 4; k++)
            {
                float a = ((float)k / 4) * Mathf.PI * 2f + (k % 2) * 0.4f, r = 0.35f + (k % 3) * 0.25f, h = 7 + (k * 37 % 5);
                float bx = Mathf.Cos(a) * r, bz = Mathf.Sin(a) * r, lean = 0.5f + (k % 3) * 0.3f;
                var top = V(bx + Mathf.Cos(a) * lean, h, bz + Mathf.Sin(a) * lean);
                var mid = V(bx + Mathf.Cos(a) * lean * 0.3f, h * 0.5f, bz + Mathf.Sin(a) * lean * 0.3f);
                m.Tube(V(bx, -0.1f, bz), mid, 0.17f, 0.15f, 4, cols[k % 3]);
                m.Tube(mid, top, 0.15f, 0.1f, 4, cols[(k + 1) % 3]);
                foreach (float t in new[] { 0.3f, 0.65f }) m.Cyl(0.19f, 0.19f, 0.07f, 4, 0x5c7a28, new Xf { x = bx + (top.x - bx) * t, y = h * t, z = bz + (top.z - bz) * t });
                Blob(m, top.x, top.y + 0.2f, top.z, 0.9f, 0.55f, 0.9f, GREEN_C, 0, k);
            }
            return m;
        }

        static Mesher BuildFern()
        {
            var m = Mesher.Web();
            int[] cols = { 0x2f8a3a, 0x3fa044, 0x57b94d };
            for (int k = 0; k < 7; k++) Leaf(m, V(0, 0.1f, 0), ((float)k / 7) * Mathf.PI * 2f + (k % 2) * 0.2f, 1.7f + (k % 3) * 0.3f, 0.7f + (k % 2) * 0.3f, 1.0f + (k % 3) * 0.2f, 0.3f, cols[k % 3], 2);
            return m;
        }

        static Mesher BuildGiantLeaf()
        {
            var m = Mesher.Web();
            int[] cols = { 0x2a8a43, 0x35a34d, 0x4cba55 };
            for (int k = 0; k < 4; k++)
            {
                float a = k * 1.65f + 0.3f, lean = 0.9f + (k % 2) * 0.5f, h = 2.1f + (k % 3) * 0.6f;
                float bx = Mathf.Cos(a) * 0.3f, bz = Mathf.Sin(a) * 0.3f, tx = bx + Mathf.Cos(a) * lean, tz = bz + Mathf.Sin(a) * lean;
                m.Tube(V(bx, 0, bz), V(tx, h, tz), 0.07f, 0.05f, 4, 0x4f8a3a);
                // heart-shaped blade, tilted outward and drooping at the tip
                float dx = Mathf.Cos(a), dz = Mathf.Sin(a), px = -dz, pz = dx, L = 1.9f + (k % 2) * 0.5f, W = 1.25f + (k % 3) * 0.25f;
                Func<float, float, float, Vector3> at = (f, s, drop) => V(tx + dx * f * L + px * s * W, h + 0.35f - drop, tz + dz * f * L + pz * s * W);
                Vector3 bas = at(0, 0, 0), tip = at(1, 0, 0.8f);
                Vector3 l1 = at(0.15f, -1, 0.1f), l2 = at(0.55f, -1, 0.35f), l3 = at(0.85f, -0.45f, 0.6f);
                Vector3 r1 = at(0.15f, 1, 0.1f), r2 = at(0.55f, 1, 0.35f), r3 = at(0.85f, 0.45f, 0.6f);
                int c = cols[k % 3], c2 = cols[(k + 1) % 3]; Vector3 mid = at(0.5f, 0, 0.2f);
                m.Tri(bas, l1, l2, c); m.Tri(bas, l2, mid, c); m.Tri(mid, l2, l3, c); m.Tri(mid, l3, tip, c);
                m.Tri(bas, mid, r2, c2); m.Tri(bas, r2, r1, c2); m.Tri(mid, tip, r3, c2); m.Tri(mid, r3, r2, c2);
            }
            return m;
        }

        static Func<Mesher> BuildBush(bool flowers)
        {
            return () =>
            {
                var m = Mesher.Web();
                Blob(m, 0, 0.55f, 0, 1.4f, 0.9f, 1.3f, GREEN_C, 1, 3);
                Blob(m, 1.0f, 0.4f, 0.3f, 0.9f, 0.65f, 0.85f, GREEN_A, 0, 7);
                Blob(m, -0.9f, 0.35f, -0.4f, 0.8f, 0.6f, 0.8f, GREEN_B, 0, 2);
                if (flowers)
                {
                    int[] cols = { 0xff5fa0, 0xff9a3c, 0xffd23f, 0xff5fa0, 0xffffff };
                    for (int k = 0; k < 5; k++)
                    {
                        float a = k * 1.3f, r = 0.6f + (k % 3) * 0.35f;
                        m.Add(IcoGeo(0, 11), new Xf { x = Mathf.Cos(a) * r, y = 0.95f + (k % 2) * 0.25f, z = Mathf.Sin(a) * r * 0.9f, s = 0.2f }, cols[k % 5]);
                    }
                }
                return m;
            };
        }

        static Mesher BuildPalm()
        {
            var m = Mesher.Web();
            const int segs = 6; const float H = 5.6f;
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++) { float t = (float)i / segs; pts[i] = V(1.1f * t * t, H * t, 0.2f * t); }
            for (int i = 0; i < segs; i++) m.Tube(pts[i], pts[i + 1], 0.26f - i * 0.025f, 0.26f - (i + 1) * 0.025f, 5, (i & 1) != 0 ? 0x7a5a38 : 0x8d6a42);
            var top = pts[segs]; int[] gr = { 0x2f8a3c, 0x45a548, 0x5cb852 };
            for (int k = 0; k < 8; k++) Leaf(m, V(top.x, top.y + 0.1f, top.z), ((float)k / 8) * Mathf.PI * 2f, 2.9f, 0.9f + (k % 2) * 0.4f, 1.6f + (k % 3) * 0.4f, 0.5f, gr[k % 3]);
            return m;
        }

        static Mesher BuildBoulder()
        {
            var m = Mesher.Web();
            Func<int, int, Func<float, float, float, int>> shade = (b, hi) => (x, y, z) => y > 0.55f ? hi : b;
            m.Add(IcoGeo(1, 21, 0.5f), new Xf { x = 0, y = 0.6f, z = 0, sx = 1.8f, sy = 1.2f, sz = 1.5f, ry = 0.4f }, shade(0x8a8f7c, 0x6c9a48));
            m.Add(IcoGeo(1, 25, 0.5f), new Xf { x = 1.6f, y = 0.35f, z = 0.7f, sx = 1.0f, sy = 0.75f, sz = 0.95f, ry = 1.1f }, shade(0x7d8272, 0x74a14c));
            m.Add(IcoGeo(0, 29, 0.5f), new Xf { x = -1.3f, y = 0.3f, z = -0.8f, sx = 0.8f, sy = 0.6f, sz = 0.8f }, shade(0x969a86, 0x6c9a48));
            return m;
        }

        static void StoneBlock(Mesher m, float w, float h, float d, float x, float y, float z, float ry, int seed, float mossy = 0.3f)
        {
            bool moss = Hash3(seed, 3, 7) < mossy;
            m.Box(w, h, d, STONE[(seed * 7) % 4], new Xf { x = x, y = y, z = z, ry = ry });
            if (moss) m.Box(w * 0.96f, 0.18f, d * 0.96f, MOSS[seed % 3], new Xf { x = x, y = y + h / 2 + 0.02f, z = z, ry = ry });
        }

        static Mesher BuildPillar()
        {
            var m = Mesher.Web();
            StoneBlock(m, 2.2f, 0.5f, 2.2f, 0, 0.25f, 0, 0, 1, 0.5f);
            for (int i = 0; i < 4; i++) m.Cyl(0.78f - i * 0.02f, 0.84f - i * 0.02f, 0.95f, 8, STONE[i & 3], new Xf { x = 0, y = 0.95f + i * 0.95f, z = 0, ry = i * 0.4f });
            m.Cone(0.8f, 0.9f, 6, MOSS[1], new Xf { y = 4.8f, ry = 0.6f });       // broken, mossy top
            Vine(m, 0.7f, 4.4f, 0.2f, 3.0f); Vine(m, -0.5f, 3.8f, -0.6f, 2.2f);
            // fallen drum
            m.Cyl(0.8f, 0.8f, 1.2f, 8, STONE[2], new Xf { x = 2.3f, y = 0.78f, z = 0.6f, rz = Mathf.PI / 2f, ry = 0.7f });
            m.Add(IcoGeo(0, 4, 0.4f), new Xf { x = 2.3f, y = 1.5f, z = 0.5f, sx = 0.8f, sy = 0.25f, sz = 0.5f }, MOSS[0]);
            return m;
        }

        static Mesher BuildRuinWall()
        {
            var m = Mesher.Web();
            for (int i = 0; i < 5; i++) StoneBlock(m, 1.4f, 1.05f, 1.1f, -3 + i * 1.5f, 0.52f, 0, 0, i + 3, 0.5f);
            for (int i = 0; i < 3; i++) StoneBlock(m, 1.4f, 1.0f, 1.1f, -2.2f + i * 1.5f, 1.55f, 0.02f, 0, i + 11, 0.7f);
            StoneBlock(m, 1.4f, 0.9f, 1.1f, -0.7f, 2.55f, 0, 0.05f, 17, 0.8f);
            m.Add(IcoGeo(0, 3, 0.5f), new Xf { x = 3.4f, y = 0.35f, z = 1.2f, sx = 0.9f, sy = 0.5f, sz = 0.8f }, STONE[1]);
            Vine(m, -1.5f, 2.9f, 0.6f, 2.8f);
            Blob(m, 1.3f, 2.1f, 0.2f, 1.1f, 0.4f, 0.8f, GREEN_B, 0, 5);
            return m;
        }

        static Mesher BuildSteps()
        {
            var m = Mesher.Web();
            for (int i = 0; i < 5; i++)
            {
                m.Box(4.6f - i * 0.2f, 0.36f, 1.1f, STONE[i & 3], new Xf { x = 0, y = 0.18f + i * 0.36f, z = -i * 0.8f });
                if (i % 2 != 0) m.Box(4.4f - i * 0.2f, 0.08f, 1.0f, MOSS[i % 3], new Xf { x = 0, y = 0.38f + i * 0.36f, z = -i * 0.8f });
            }
            m.Box(1.0f, 1.2f, 1.0f, STONE[0], new Xf { x = -2.6f, y = 0.6f, z = 0.2f }); m.Box(1.0f, 1.2f, 1.0f, STONE[0], new Xf { x = 2.6f, y = 0.6f, z = 0.2f });
            m.Cone(0.7f, 0.5f, 4, MOSS[0], new Xf { x = -2.6f, y = 1.45f, z = 0.2f, ry = 0.8f }); m.Cone(0.7f, 0.5f, 4, MOSS[0], new Xf { x = 2.6f, y = 1.45f, z = 0.2f, ry = 0.8f });
            return m;
        }

        static Mesher BuildTotem()
        {
            var m = Mesher.Web();
            int[] cols = { 0xb1ab90, 0x2fb5a8, 0xe0a13a, 0xc95a3a, 0xb1ab90 };
            float y = 0;
            for (int i = 0; i < 5; i++)
            {
                float h = i == 4 ? 0.7f : 0.8f;
                m.Box(1.15f - (i == 4 ? 0.3f : 0f), h, 1.15f - (i == 4 ? 0.3f : 0f), cols[i], new Xf { y = y + h / 2, ry = i * 0.12f });
                if (i > 0 && i < 4)
                {
                    m.Box(0.34f, 0.2f, 0.1f, 0x241a10, new Xf { x = -0.25f, y = y + h * 0.6f, z = 0.6f, ry = i * 0.12f }); m.Box(0.34f, 0.2f, 0.1f, 0x241a10, new Xf { x = 0.25f, y = y + h * 0.6f, z = 0.6f, ry = i * 0.12f });
                    m.Box(0.5f, 0.12f, 0.1f, 0x241a10, new Xf { y = y + h * 0.25f, z = 0.6f, ry = i * 0.12f });
                }
                y += h;
            }
            m.Cone(0.6f, 0.8f, 4, 0x2fb5a8, new Xf { y = y + 0.4f, ry = 0.78f });
            m.Box(1.5f, 0.3f, 1.5f, STONE[1], new Xf { y = 0.12f });
            return m;
        }

        static Mesher BuildChevron()
        {
            var m = Mesher.Web();
            m.Tube(V(-0.9f, 0, 0), V(-0.9f, 1.7f, 0), 0.09f, 0.09f, 5, 0x6a4a30);
            m.Tube(V(0.9f, 0, 0), V(0.9f, 1.7f, 0), 0.09f, 0.09f, 5, 0x6a4a30);
            m.Box(2.7f, 1.45f, 0.14f, 0xf2a23a, new Xf { y = 2.05f });
            m.Box(2.8f, 0.12f, 0.18f, 0x6a4a30, new Xf { y = 2.84f }); m.Box(2.8f, 0.12f, 0.18f, 0x6a4a30, new Xf { y = 1.28f });
            m.Box(1.2f, 0.2f, 0.17f, 0x3a2414, new Xf { x = 0.15f, y = 2.32f, z = 0.01f, rz = -0.8f });
            m.Box(1.2f, 0.2f, 0.17f, 0x3a2414, new Xf { x = 0.15f, y = 1.78f, z = 0.01f, rz = 0.8f });
            Blob(m, -1.2f, 2.9f, 0.1f, 0.5f, 0.25f, 0.4f, GREEN_A, 0, 2);
            return m;
        }

        static Mesher BuildReeds()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 5; k++)
            {
                float a = k * 2.4f, r = 0.2f + (k % 4) * 0.22f, h = 1.3f + (k % 3) * 0.5f;
                float bx = Mathf.Cos(a) * r, bz = Mathf.Sin(a) * r;
                m.Tube(V(bx, 0, bz), V(bx + Mathf.Cos(a) * 0.4f, h, bz + Mathf.Sin(a) * 0.4f), 0.05f, 0.02f, 3, k % 2 != 0 ? 0x5fa545 : 0x77bd52);
                if (k % 3 == 0) m.Cone(0.09f, 0.3f, 4, 0x6b4a2c, new Xf { x = bx + Mathf.Cos(a) * 0.4f, y = h, z = bz + Mathf.Sin(a) * 0.4f });
            }
            return m;
        }

        static Mesher BuildLily()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 4; k++) { float a = k * 1.9f; m.Cyl(0.55f, 0.55f, 0.03f, 7, k % 2 != 0 ? 0x3f9a45 : 0x55b24c, new Xf { x = Mathf.Cos(a) * (0.9f + k * 0.4f), y = 0, z = Mathf.Sin(a) * (0.9f + k * 0.4f) }); }
            m.Cone(0.2f, 0.3f, 5, 0xff7fb4, new Xf { x = 0.1f, y = 0.17f, z = 0.1f });
            return m;
        }

        // ---------------------------------------------------------------- terrain
        static float DistSeg(float px, float pz, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz; if (l2 == 0f) l2 = 1f;
            float t = MathX.Clamp(((px - ax) * dx + (pz - az) * dz) / l2, 0f, 1f);
            return Mathf.Sqrt((px - ax - dx * t) * (px - ax - dx * t) + (pz - az - dz * t) * (pz - az - dz * t));
        }
        /// <summary>Distance to the polyline, all in WEB coordinates.</summary>
        public static float RiverDist(float wx, float z, float[][] pts)
        {
            float d = 1e9f;
            for (int i = 0; i < pts.Length - 1; i++) d = Mathf.Min(d, DistSeg(wx, z, pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1]));
            return d;
        }

        static T Extra<T>(TerrainEnv env, string key) where T : class { object o; return env.def != null && env.def.extra.TryGetValue(key, out o) ? o as T : null; }

        public static float Height(float x, float z, TerrainEnv env)
        {
            float wx = -x;        // web x
            float sd = env.Sdf(x, z);
            float h = 1.5f + ((float)env.Fbm(wx * 0.017 + 4, z * 0.017 - 9, 4) - 0.5f) * 8f + ((float)env.Fbm(wx * 0.06, z * 0.06, 2) - 0.5f) * 1.6f;
            h = Mathf.Max(h, 0.45f);
            // surrounding jungle mountains (hide the horizon, hold the fog)
            float ring = MathX.Smoothstep(78f, 6f, sd);
            h += ring * (20f + 34f * (float)env.Fbm(wx * 0.012 + 20, z * 0.012, 3));
            // waterfall cliff + plateau
            var F = Extra<FallDef>(env, "fall");
            if (F != null)
            {
                float u = F.z0 - z, v = wx - F.x;                      // u: distance north of the pool's cliff foot, v: across
                float mask = 1f - MathX.Smoothstep(F.w * 1.15f, F.w * 2.3f, Mathf.Abs(v) + ((float)env.Fbm(wx * 0.04, z * 0.04, 2) - 0.5f) * 14f);
                float top = F.height + ((float)env.Fbm(wx * 0.06, z * 0.06, 3) - 0.5f) * 4.0f;
                float rise = MathX.Smoothstep(0f, F.ramp, u);
                float plateau = MathX.Lerp(h, top, rise);
                h = MathX.Lerp(h, Mathf.Max(h, plateau), mask * MathX.Smoothstep(-6f, 2f, u));
                // upper river bed on the plateau, reaching the lip
                float chan = (1f - MathX.Smoothstep(F.w * 0.5f, F.w * 0.5f + 5f, Mathf.Abs(v))) * MathX.Smoothstep(F.ramp - 2f, F.ramp + 4f, u);
                h = MathX.Lerp(h, F.height - 1.6f, chan * 0.95f);
            }
            // river + pools
            var R = Extra<RiverDef>(env, "river");
            if (R != null)
            {
                float dr = RiverDist(wx, z, R.pts), w = R.w;
                h = MathX.Lerp(h, -3.2f, 1f - MathX.Smoothstep(w * 0.5f, w * 0.5f + 7f, dr));
            }
            foreach (var key in new[] { "lake", "pool" })
            {
                var L = Extra<PoolDef>(env, key); if (L == null) continue;
                float d = Mathf.Sqrt((wx - L.x) * (wx - L.x) + (z - L.z) * (z - L.z)) + ((float)env.Fbm(wx * 0.05, z * 0.05, 2) - 0.5f) * 6f - L.r;
                h = MathX.Lerp(h, -3.6f, 1f - MathX.Smoothstep(-3f, 9f, d));
            }
            return h;
        }

        static Color C(int hex) { return Hex.Linear(hex); }

        static Color TerrainColor(float x, float h, float z, TerrainEnv env)
        {
            float wx = -x;
            float slope = Mathf.Sqrt(Sq(Height(x + 5, z, env) - Height(x - 5, z, env)) + Sq(Height(x, z + 5, env) - Height(x, z - 5, env))) / 10f;
            float n1 = (float)env.Fbm(wx * 0.045 + 5, z * 0.045 + 2, 3);
            float patch = (float)env.Noise(wx * 0.28, z * 0.28);
            Color c = ColorOps.Lerp(C(0x2f6a2c), C(0x4f8a34), MathX.Smoothstep(0.35f, 0.7f, n1));
            c = ColorOps.Lerp(c, C(0x6b5a34), MathX.Smoothstep(0.62f, 0.8f, (float)env.Fbm(wx * 0.03 - 8, z * 0.03, 3)) * 0.55f);   // leaf litter / dirt
            if (h > 9f) c = ColorOps.Lerp(c, C(0x6f8a60), MathX.Smoothstep(9f, 20f, h) * 0.8f);
            if (h > 30f) c = ColorOps.Lerp(c, C(0x9aa58a), MathX.Smoothstep(30f, 44f, h) * 0.5f);
            if (h < 0.55f) c = ColorOps.Lerp(c, C(0x6e6a40), MathX.Smoothstep(0.55f, -0.3f, h) * 0.8f);                    // wet banks
            if (h < -0.7f) c = ColorOps.Lerp(c, C(0x486b57), MathX.Clamp((-0.7f - h) / 2f, 0f, 1f));                          // river bed
            if (slope > 0.22f)     // rock faces with mossy streaks
            {
                float streak = (float)env.Noise(wx * 0.9, z * 0.12 + wx * 0.05);
                c = ColorOps.Lerp(c, C(streak > 0.6f ? 0x6a8a52 : streak > 0.3f ? 0x8b9082 : 0x6d7468), MathX.Smoothstep(0.22f, 0.8f, slope) * 0.95f);
            }
            // dappled sun patches
            float dap = MathX.Smoothstep(0.55f, 0.78f, patch);
            float k = 0.84f + 0.34f * dap; c = new Color(c.r * k, c.g * k, c.b * k, 1f);
            if (dap > 0.01f) c = ColorOps.Lerp(c, C(0xdde68a), 0.12f * dap);
            return c;
        }
        static float Sq(float v) { return v * v; }

        // ---------------------------------------------------------------- theme
        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax };
            if (more != null) more(r); return r;
        }

        public static Theme Create()
        {
            var t = new Theme { id = "jungle", name = "Mossy Jungle" };
            t.sky = new SkyDef
            {
                top = 0x3b95ad, mid = 0x86c9b0, horizon = 0xcfe7bb, bottom = 0xa7cf9c,
                sunDir = new Vector3(-0.32f, 0.8f, 0.28f), sunColor = 0xfff0b0, sunSize = 0.9995f,        // WEB numbers (mirrored by the engine)
                clouds = new CloudDef { count = 7, minY = 150, maxY = 260, color = 0xf3fff0, shade = 0xcfe6d2 },
            };
            t.fog = new FogDef { color = 0xa5d1a6, near = 42, far = 290 };
            t.light = new LightDef { sunColor = 0xffe6b0, sunIntensity = 2.8f, hemiSky = 0xb9e6cf, hemiGround = 0x4b7a30, hemiIntensity = 1.3f, shadowExtent = 64f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0xa28a60, 0xaa9266 }, line = 0xe9e0c2, center = 0xc4ae7c,
                kerb = new[] { 0xe2dcc0, 0x5f9a46 }, wall = new[] { 0xaaa68e, 0x7d9c5c }, wallTop = 0xc9c4a8, wallHeight = 1.0f,
                shoulder = new[] { 0x5f8a3a, 0x567f34 }, skirt = 0x4d7230, rampA = 0xd9b36a, rampB = 0x9b7440, rampSide = 0x4f3a22,
            };
            t.road.styles["bridge"] = new RoadStyle { deck = true, deckA = 0xb3ae96, deckB = 0xa29d86, edge = 0xcbc5a8, rail = 0x9eb072, railTop = 0xc9c4a8, fascia = 0x8a8670, piles = false };
            t.terrain = new TerrainTheme { cell = 5, pad = 70, height = Height, color = TerrainColor };
            t.water = new WaterDef { level = WATER_LEVEL, shallow = 0x79d6a6, deep = 0x1f6e68, foam = 0xe6fff0 };

            t.props.Add(Rule("canopy", 7.5f, 4.5f, 46, 1.0f, 1.65f, r => { r.minH = 0.3f; r.gap = 7.5f; r.clear = 5; r.sink = -0.2f; r.tilt = 0.05f; }));
            t.props.Add(Rule("slim", 10, 3.6f, 42, 0.85f, 1.35f, r => { r.minH = 0.3f; r.gap = 4.5f; r.clear = 3.6f; r.sink = -0.2f; r.tilt = 0.07f; }));
            t.props.Add(Rule("bamboo", 4, 4, 32, 0.9f, 1.4f, r => { r.minH = 0.3f; r.gap = 5; r.clear = 3.8f; r.sink = -0.1f; r.tilt = 0.04f; }));
            t.props.Add(Rule("palm", 3.5f, 3.5f, 26, 0.9f, 1.3f, r => { r.minH = 0.3f; r.gap = 5; r.clear = 3.2f; r.sink = -0.2f; r.tilt = 0.1f; }));
            t.props.Add(Rule("fern", 29, 2.0f, 16, 0.9f, 1.7f, r => { r.minH = 0.2f; r.gap = 2.1f; r.clear = 1.7f; r.sink = -0.05f; r.bias = 1.1f; }));
            t.props.Add(Rule("giantleaf", 12, 2.4f, 24, 0.9f, 1.5f, r => { r.minH = 0.2f; r.gap = 3.4f; r.clear = 3.2f; r.sink = -0.05f; }));
            t.props.Add(Rule("bush", 7, 2.4f, 24, 0.8f, 1.5f, r => { r.minH = 0.3f; r.gap = 3; r.clear = 2.3f; r.sink = -0.1f; }));
            t.props.Add(Rule("flowerbush", 3.5f, 2.6f, 18, 0.9f, 1.4f, r => { r.minH = 0.3f; r.gap = 4; r.clear = 2.4f; r.sink = -0.1f; }));
            t.props.Add(Rule("boulder", 3.2f, 3, 40, 0.8f, 2.0f, r => { r.minH = 0.2f; r.gap = 6; r.clear = 3; r.sink = -0.25f; }));
            t.props.Add(Rule("pillar", 2.0f, 5, 34, 0.9f, 1.3f, r => { r.minH = 0.3f; r.gap = 12; r.clear = 4.4f; r.sink = -0.1f; r.tilt = 0.1f; }));
            t.props.Add(Rule("ruinwall", 1.8f, 5, 30, 0.9f, 1.3f, r => { r.minH = 0.3f; r.gap = 12; r.clear = 4.6f; r.sink = -0.1f; r.faceTrack = true; }));
            t.props.Add(Rule("steps", 0.8f, 6, 24, 1.0f, 1.4f, r => { r.minH = 0.3f; r.gap = 20; r.clear = 5; r.sink = -0.1f; r.faceTrack = true; }));
            t.props.Add(Rule("totem", 1.2f, 3.4f, 14, 0.9f, 1.25f, r => { r.minH = 0.3f; r.gap = 24; r.clear = 3.2f; r.sink = -0.1f; r.faceTrack = true; }));
            t.props.Add(Rule("reeds", 14, 8, 70, 0.9f, 1.5f, r => { r.minH = -1.0f; r.maxH = 0.45f; r.gap = 2.4f; r.clear = 3; r.fixedY = WATER_LEVEL - 0.1f; }));
            t.props.Add(Rule("lily", 18, 8, 70, 0.9f, 1.5f, r => { r.minH = -3; r.maxH = -0.8f; r.gap = 3; r.clear = 3; r.fixedY = WATER_LEVEL + 0.03f; }));

            t.builders["canopy"] = new PropBuilder { make = BuildCanopyTree, doubleSided = true };
            t.builders["slim"] = new PropBuilder { make = BuildSlimTree, doubleSided = true };
            t.builders["bamboo"] = new PropBuilder { make = BuildBamboo, cast = false };
            t.builders["palm"] = new PropBuilder { make = BuildPalm, doubleSided = true, cast = false };
            t.builders["fern"] = new PropBuilder { make = BuildFern, doubleSided = true, cast = false };
            t.builders["giantleaf"] = new PropBuilder { make = BuildGiantLeaf, doubleSided = true, cast = false };
            t.builders["bush"] = new PropBuilder { make = BuildBush(false), cast = false };
            t.builders["flowerbush"] = new PropBuilder { make = BuildBush(true), cast = false };
            t.builders["boulder"] = new PropBuilder { make = BuildBoulder };
            t.builders["pillar"] = new PropBuilder { make = BuildPillar };
            t.builders["ruinwall"] = new PropBuilder { make = BuildRuinWall };
            t.builders["steps"] = new PropBuilder { make = BuildSteps };
            t.builders["totem"] = new PropBuilder { make = BuildTotem };
            t.builders["chevron"] = new PropBuilder { make = BuildChevron };
            t.builders["reeds"] = new PropBuilder { make = BuildReeds, cast = false };
            t.builders["lily"] = new PropBuilder { make = BuildLily, cast = false };
            t.decorate = JungleDeco.Decorate;
            return t;
        }
    }
}
