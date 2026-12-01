// Seaside theme, part 2: palms, trees, shrubs, rocks, street furniture, boats, sea lions and the lighthouse (Mesher.Web(), +Z = front / bow).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static partial class SeasideTheme
    {
        /// <summary>Palm frond (a folded, tapering leaf): from o in direction `ang` (about Y), out `len`, rising `rise` and drooping `droop` (copy of the beach palm leaf).</summary>
        static void Frond(Mesher m, Vector3 o, float ang, float len, float rise, float droop, float w, int col)
        {
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang); const int S = 4;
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
                m.Tri(a[0], a[1], b[1], col); m.Tri(a[0], b[1], b[0], col); m.Tri(a[1], a[2], b[2], col); m.Tri(a[1], b[2], b[1], col);
            }
        }

        /// <summary>Tall skinny fan palm (Washingtonia): a slender grey trunk 10.5-14 m tall, a round crown of fan fronds and a hanging skirt of dead fronds.</summary>
        static Mesher BuildFanPalm(int v)
        {
            var m = Mesher.Web(); float H = 10.5f + (v % 3) * 1.8f, bend = 0.5f + (v % 2) * 0.45f; const int segs = 5;
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++) { float t = (float)i / segs; pts[i] = V(bend * t * t, H * t, 0); }
            for (int i = 0; i < segs; i++) m.Tube(pts[i], pts[i + 1], 0.27f - i * 0.012f, 0.27f - (i + 1) * 0.012f, 5, (i & 1) != 0 ? 0x86766a : 0x76675a);
            var top = pts[segs]; int[] greens = { 0x4aa24a, 0x3a8a3a, 0x66b24c };
            for (int k = 0; k < 4; k++) { float a = k * 1.57f + 0.3f; m.Tube(top + V(0, -0.15f, 0), top + V(Mathf.Cos(a) * 1.0f, -2.5f - (k % 3) * 0.3f, Mathf.Sin(a) * 1.0f), 0.2f, 0.05f, 4, 0x8c6c3c); }
            const int N = 9;
            for (int k = 0; k < N; k++)
            {
                float a = ((float)k / N) * Mathf.PI * 2f + (k % 2) * 0.12f, droop = 1.6f + (k % 3) * 0.5f;
                Frond(m, top + V(0, 0.2f, 0), a, 3.0f, 0.9f + (k % 2) * 0.5f, droop, 0.7f, greens[k % 3]);
            }
            m.Sphere(0.42f, 0x6a8a3a, new Xf { x = top.x, y = top.y + 0.1f, z = top.z }, 5, 4);
            return m;
        }

        static Mesher BuildOak()
        {
            var m = Mesher.Web();
            m.Tube(V(0, -0.2f, 0), V(0.2f, 2.5f, 0), 0.46f, 0.3f, 6, 0x6a5238);
            m.Tube(V(0.2f, 2.2f, 0), V(1.4f, 3.6f, 0.4f), 0.2f, 0.12f, 5, 0x6a5238);
            Func<float, float, float, int> col = (x, y, z) => y > 4.5f ? 0x6f9448 : 0x4d6e38;
            m.Add(JitterIco(1, 0.35f, 3), new Xf { x = 0, y = 4.0f, z = 0, sx = 2.9f, sy = 2.0f, sz = 2.7f }, col);
            m.Add(JitterIco(0, 0.35f, 6), new Xf { x = 1.9f, y = 3.7f, z = 0.5f, sx = 1.8f, sy = 1.4f, sz = 1.7f }, col);
            m.Add(JitterIco(0, 0.35f, 9), new Xf { x = -1.7f, y = 3.5f, z = -0.6f, sx = 1.7f, sy = 1.3f, sz = 1.6f }, col);
            return m;
        }

        /// <summary>Monterey cypress: a gnarled leaning trunk with a flat-topped, wind-swept dark-green canopy.</summary>
        static Mesher BuildCypress()
        {
            var m = Mesher.Web();
            m.Tube(V(0, -0.3f, 0), V(0.6f, 2.6f, 0.2f), 0.5f, 0.34f, 6, 0x6b5a4a); m.Tube(V(0.6f, 2.5f, 0.2f), V(1.7f, 4.3f, 0f), 0.34f, 0.2f, 5, 0x6b5a4a); m.Tube(V(0.7f, 3.0f, 0.2f), V(-0.8f, 4.2f, 0.4f), 0.2f, 0.12f, 5, 0x6b5a4a);
            Func<float, float, float, int> col = (x, y, z) => y > 5.1f ? 0x4b8250 : 0x2e5a3b;
            m.Add(JitterIco(1, 0.35f, 4), new Xf { x = 2.0f, y = 4.9f, z = 0, sx = 3.3f, sy = 1.15f, sz = 2.3f }, col);
            m.Add(JitterIco(0, 0.35f, 8), new Xf { x = -0.5f, y = 4.5f, z = 0.4f, sx = 2.3f, sy = 1.0f, sz = 1.9f }, col);
            m.Add(JitterIco(0, 0.35f, 5), new Xf { x = 3.9f, y = 4.5f, z = -0.4f, sx = 1.9f, sy = 0.85f, sz = 1.5f }, col);
            m.Add(JitterIco(0, 0.35f, 2), new Xf { x = 1.2f, y = 5.9f, z = 0.2f, sx = 1.7f, sy = 0.85f, sz = 1.4f }, col);
            return m;
        }

        static Mesher BuildChaparral()
        {
            var m = Mesher.Web();
            m.Add(JitterIco(0, 0.5f, 3), new Xf { x = 0, y = 0.5f, z = 0, sx = 1.5f, sy = 0.85f, sz = 1.3f }, (x, y, z) => y > 0.7f ? 0xc3b25a : 0x8c9b4e);
            m.Add(JitterIco(0, 0.4f, 7), new Xf { x = 1.1f, y = 0.35f, z = 0.4f, sx = 0.9f, sy = 0.6f, sz = 0.9f }, (x, y, z) => y > 0.5f ? 0xd0bc62 : 0x9aa656);
            m.Add(JitterIco(0, 0.4f, 2), new Xf { x = -0.9f, y = 0.3f, z = -0.4f, sx = 0.8f, sy = 0.55f, sz = 0.8f }, 0x78914a);
            return m;
        }

        static Mesher BuildAgave()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 10; k++)
            {
                float a = k * 0.628f, r = 0.8f + (k % 3) * 0.2f, h = 0.8f + (k % 2) * 0.35f;
                m.Tube(V(0, 0.1f, 0), V(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), 0.2f, 0.03f, 4, (k & 1) != 0 ? 0x7fa894 : 0x6b9680);
            }
            m.Tube(V(0, 0.1f, 0), V(0, 1.2f, 0), 0.12f, 0.03f, 4, 0x6b9680);
            return m;
        }

        static Mesher BuildShoreRock()
        {
            var m = Mesher.Web();
            Func<float, float, float, int> shade = (x, y, z) => y < 0.05f ? 0x4f6f4a : (y > 0.4f ? 0xa89d89 : 0x7a6f5e);
            m.Add(JitterIco(1, 0.5f, 1), new Xf { x = 0, y = 0.55f, z = 0, sx = 1.8f, sy = 1.15f, sz = 1.5f, ry = 0.4f }, shade);
            m.Add(JitterIco(0, 0.5f, 5), new Xf { x = 1.6f, y = 0.3f, z = 0.6f, sx = 0.95f, sy = 0.7f, sz = 0.9f, ry = 1.1f }, shade);
            m.Add(JitterIco(0, 0.5f, 9), new Xf { x = -1.3f, y = 0.25f, z = -0.8f, sx = 0.75f, sy = 0.55f, sz = 0.7f }, shade);
            return m;
        }

        // ---------------------------------------------------------------- street furniture
        static Mesher BuildPlanter()
        {
            var m = Mesher.Web();
            m.Cyl(0.5f, 0.36f, 0.75f, 8, 0xb8532f, new Xf { y = 0.375f }); m.Cyl(0.56f, 0.56f, 0.12f, 8, 0xc9643c, new Xf { y = 0.78f });
            Boug(m, V(0, 1.15f, 0), 0.8f, 5); m.Cyl(0.46f, 0.46f, 0.06f, 8, 0x5a4a38, new Xf { y = 0.82f });
            return m;
        }

        /// <summary>Wrought-iron street lamp: a fluted base, a slim post with a curled arm and a glass lantern (3.9 m).</summary>
        static Mesher BuildLamp()
        {
            var m = Mesher.Web();
            m.Cyl(0.2f, 0.28f, 0.5f, 6, IRON, new Xf { y = 0.25f }); m.Tube(V(0, 0.4f, 0), V(0, 3.3f, 0), 0.07f, 0.05f, 5, IRON);
            m.Tube(V(0, 3.2f, 0), V(0.35f, 3.55f, 0), 0.04f, 0.04f, 4, IRON);
            m.Box(0.32f, 0.5f, 0.32f, 0xf6e9b4, new Xf { x = 0.35f, y = 3.4f });
            m.Cone(0.32f, 0.3f, 4, IRON, new Xf { x = 0.35f, y = 3.8f, ry = Mathf.PI / 4 }); m.Box(0.36f, 0.06f, 0.36f, IRON, new Xf { x = 0.35f, y = 3.14f });
            return m;
        }

        /// <summary>Sidewalk cafe: three round tables with chairs, two striped umbrellas (about 4 x 3 m, front = +z).</summary>
        static Mesher BuildCafe(int v)
        {
            var m = Mesher.Web(); int a = AWN[v % 5], b = AWN[(v + 2) % 5];
            for (int t = 0; t < 3; t++)
            {
                float tx = -1.5f + t * 1.5f, tz = (t == 1 ? 0.5f : -0.2f);
                m.Cyl(0.46f, 0.46f, 0.05f, 8, 0xf1e9d8, new Xf { x = tx, y = 0.78f, z = tz }); m.Tube(V(tx, 0, tz), V(tx, 0.76f, tz), 0.05f, 0.05f, 4, IRON);
                for (int c = 0; c < 2; c++) { float cz = tz + (c == 0 ? 0.75f : -0.75f); m.Box(0.4f, 0.06f, 0.4f, 0x7a5a3a, new Xf { x = tx, y = 0.46f, z = cz }); m.Box(0.4f, 0.4f, 0.05f, 0x7a5a3a, new Xf { x = tx, y = 0.7f, z = cz + (c == 0 ? 0.2f : -0.2f) }); }
            }
            for (int u = 0; u < 2; u++)
            {
                float ux = -0.75f + u * 1.5f, uz = 0.15f; int c1 = u == 0 ? a : b;
                m.Tube(V(ux, 0, uz), V(ux, 2.7f, uz), 0.04f, 0.04f, 4, 0xe9e2d0);
                for (int k = 0; k < 8; k++)
                {
                    float a0 = k * Mathf.PI / 4f, a1 = (k + 1) * Mathf.PI / 4f; var apex = V(ux, 3.05f, uz);
                    m.Tri(apex, V(ux + Mathf.Cos(a1) * 1.5f, 2.45f, uz + Mathf.Sin(a1) * 1.5f), V(ux + Mathf.Cos(a0) * 1.5f, 2.45f, uz + Mathf.Sin(a0) * 1.5f), (k & 1) != 0 ? TRIM : c1);
                }
            }
            return m;
        }

        /// <summary>Clipped hedge of dark-green blobs, 3 m long (along x), with a few bougainvillea flowers.</summary>
        static Mesher BuildHedge()
        {
            var m = Mesher.Web();
            Func<float, float, float, int> col = (x, y, z) => y > 0.6f ? 0x4f8f45 : 0x356f3a;
            m.Add(JitterIco(0, 0.3f, 5), new Xf { x = -0.9f, y = 0.5f, sx = 1.2f, sy = 0.62f, sz = 0.8f }, col); m.Add(JitterIco(0, 0.3f, 8), new Xf { x = 0.7f, y = 0.5f, sx = 1.3f, sy = 0.68f, sz = 0.85f }, col);
            m.Add(JitterIco(0, 0.3f, 3), new Xf { x = 0.1f, y = 0.85f, sx = 0.8f, sy = 0.45f, sz = 0.6f }, BOUG);
            return m;
        }

        // ---------------------------------------------------------------- boats
        /// <summary>Hull from stations (z, half beam, deck height): painted topsides (stripe, hull) and a dark bottom, a wood deck, a transom. Waterline at y = 0.</summary>
        static void Hull(Mesher m, float[] zs, float[] hw, float[] top, int stripe, int hull, int bottom, int deck)
        {
            int n = zs.Length; float[] k = { 1.0f, 0.97f, 0.85f, 0.5f };
            for (int i = 0; i < n - 1; i++)
                foreach (int sg in new[] { -1, 1 })
                {
                    Func<int, int, Vector3> P = (st, lv) =>
                    {
                        float yy = lv == 0 ? top[st] : lv == 1 ? top[st] - 0.3f : lv == 2 ? 0f : -0.45f;
                        return V(sg * hw[st] * k[lv], yy, zs[st]);
                    };
                    for (int lv = 0; lv < 3; lv++) m.Quad(P(i, lv), P(i + 1, lv), P(i, lv + 1), P(i + 1, lv + 1), lv == 0 ? stripe : lv == 1 ? hull : bottom, V(sg, 0, 0));
                }
            for (int i = 0; i < n - 1; i++) m.Quad(V(-hw[i], top[i], zs[i]), V(hw[i], top[i], zs[i]), V(-hw[i + 1], top[i + 1], zs[i + 1]), V(hw[i + 1], top[i + 1], zs[i + 1]), deck, V(0, 1, 0));
            m.Quad(V(-hw[0], top[0], zs[0]), V(hw[0], top[0], zs[0]), V(-hw[0] * 0.5f, -0.45f, zs[0]), V(hw[0] * 0.5f, -0.45f, zs[0]), hull, V(0, 0, -1));
        }

        /// <summary>Fishing boat (about 8 m): white or blue topsides, a wheelhouse, a mast with a boom, a bow rail and a pair of floats. Bow = +z.</summary>
        static Mesher BuildFishingBoat(int v)
        {
            var m = Mesher.Web(); int hull = (v & 1) == 0 ? 0xf2ede0 : 0x3a6ea5, stripe = (v & 1) == 0 ? 0x2f6f9a : 0xf2ede0;
            Hull(m, new[] { -3.6f, -2.2f, 0f, 2.0f, 3.2f, 4.0f }, new[] { 1.05f, 1.3f, 1.3f, 1.05f, 0.55f, 0.02f }, new[] { 0.85f, 0.78f, 0.7f, 0.82f, 1.1f, 1.45f }, stripe, hull, 0x8a2f2a, 0xb08a5a);
            m.Box(1.9f, 1.5f, 2.2f, 0xf6f1e4, new Xf { y = 1.45f, z = -0.9f }); m.Box(2.0f, 0.12f, 2.4f, 0x3f6f8a, new Xf { y = 2.25f, z = -0.9f });
            m.Box(1.95f, 0.5f, 0.05f, 0x3d4a52, new Xf { y = 1.7f, z = 0.22f }); m.Box(0.05f, 0.5f, 1.6f, 0x3d4a52, new Xf { x = 0.96f, y = 1.7f, z = -0.9f }); m.Box(0.05f, 0.5f, 1.6f, 0x3d4a52, new Xf { x = -0.96f, y = 1.7f, z = -0.9f });
            m.Tube(V(0, 0.8f, 1.5f), V(0, 5.0f, 1.3f), 0.08f, 0.05f, 5, 0x4a3a28); m.Tube(V(0, 3.6f, 1.35f), V(0, 3.5f, -2.2f), 0.04f, 0.04f, 4, 0x4a3a28);
            m.Tube(V(0.3f, 2.3f, -1.4f), V(0.3f, 3.1f, -1.4f), 0.07f, 0.06f, 4, 0x3a3a40);
            m.Sphere(0.3f, 0xe8542f, new Xf { x = 1.3f, y = 0.85f, z = -2.6f }, 6, 4); m.Sphere(0.3f, 0xf6f1e4, new Xf { x = -1.3f, y = 0.85f, z = -2.8f }, 6, 4);
            m.Box(0.12f, 0.35f, 0.4f, 0xd9462f, new Xf { y = 1.2f, z = 3.3f });
            return m;
        }

        /// <summary>Sailboat (about 9 m): slim white hull with a stripe, a tall mast, a mainsail and a jib. Bow = +z.</summary>
        static Mesher BuildSailboat(int v)
        {
            var m = Mesher.Web(); int stripe = (v & 1) == 0 ? 0x2f6f9a : 0xc4532d;
            Hull(m, new[] { -3.2f, -1.6f, 0f, 1.8f, 3.4f, 4.4f }, new[] { 0.8f, 1.0f, 1.0f, 0.78f, 0.4f, 0.02f }, new[] { 0.55f, 0.5f, 0.45f, 0.55f, 0.75f, 0.95f }, stripe, 0xf8f4ea, 0x2f4a6a, 0xb08a5a);
            m.Box(1.1f, 0.5f, 1.6f, 0xf8f4ea, new Xf { y = 0.85f, z = -0.8f });
            m.Tube(V(0, 0.5f, 0.6f), V(0, 9.6f, 0.5f), 0.09f, 0.05f, 5, 0xd8d8de); m.Tube(V(0, 1.3f, 0.45f), V(0, 1.3f, -2.9f), 0.05f, 0.05f, 4, 0xd8d8de);
            var n1 = V(1, 0, 0);
            T3(m, V(0.02f, 1.4f, 0.4f), V(0.02f, 9.2f, 0.45f), V(0.02f, 1.4f, -2.8f), 0xfaf5ea, n1); T3(m, V(-0.02f, 1.4f, 0.4f), V(-0.02f, 9.2f, 0.45f), V(-0.02f, 1.4f, -2.8f), 0xfaf5ea, -n1);
            T3(m, V(0.05f, 1.2f, 0.9f), V(0.05f, 8.4f, 0.6f), V(0.05f, 1.0f, 4.0f), 0xe9e3d3, n1); T3(m, V(-0.05f, 1.2f, 0.9f), V(-0.05f, 8.4f, 0.6f), V(-0.05f, 1.0f, 4.0f), 0xe9e3d3, -n1);
            m.Tube(V(0, 0.9f, -3.2f), V(0, 2.2f, -3.3f), 0.04f, 0.04f, 4, 0x3a3a40);
            return m;
        }

        // ---------------------------------------------------------------- sea lions
        /// <summary>A sea lion lying on a rock / raft (about 2 m long) at o, facing web yaw.</summary>
        static void SeaLion(Mesher m, Vector3 o, float yaw, float s, int v)
        {
            float c = Mathf.Cos(yaw), sn = Mathf.Sin(yaw); int body = (v & 1) == 0 ? 0x6a4e38 : 0x7b5b42, belly = 0x8a6a4c;
            Func<float, float, float, Vector3> W = (lx, ly, lz) => o + V(lx * c + lz * sn, ly, -lx * sn + lz * c) * s;
            var p = W(0, 0.32f, 0); m.Sphere(0.5f, body, new Xf { x = p.x, y = p.y, z = p.z, ry = yaw, sx = 0.95f * s, sy = 0.62f * s, sz = 1.7f * s }, 7, 5);
            p = W(0, 0.78f, 0.78f); m.Sphere(0.3f, body, new Xf { x = p.x, y = p.y, z = p.z, ry = yaw, s = s }, 6, 4);
            p = W(0, 0.74f, 1.15f); m.Cone(0.11f, 0.34f, 5, belly, new Xf { x = p.x, y = p.y, z = p.z, ry = yaw, rx = Mathf.PI / 2, s = s });
            p = W(0, 0.55f, 0.65f); m.Sphere(0.26f, belly, new Xf { x = p.x, y = p.y, z = p.z, ry = yaw, sx = 0.9f * s, sy = 1.1f * s, sz = 0.8f * s }, 5, 4);
            foreach (int sg in new[] { -1, 1 })
            {
                p = W(sg * 0.42f, 0.2f, 0.5f); m.Box(0.1f, 0.14f, 0.55f, body, new Xf { x = p.x, y = p.y, z = p.z, ry = yaw + sg * 0.4f, s = s });
                p = W(sg * 0.22f, 0.12f, -1.0f); m.Box(0.4f, 0.08f, 0.4f, body, new Xf { x = p.x, y = p.y, z = p.z, ry = yaw + sg * 0.5f, s = s });
            }
        }

        /// <summary>The sea lion of the crossing hazard (a penguin_cross model: faces +z, feet at y = 0).</summary>
        static Mesher BuildSeaLionModel() { var m = Mesher.Web(); SeaLion(m, V(0, 0, 0), 0f, 1.0f, 0); return m; }

        /// <summary>Floating timber raft on blue drums, with five sea lions; origin at the water line.</summary>
        static Mesher BuildLionRaft()
        {
            var m = Mesher.Web();
            for (int i = 0; i < 6; i++) m.Box(6.2f, 0.22f, 0.7f, (i & 1) != 0 ? 0x9c8666 : 0x8b7658, new Xf { y = 0.46f, z = -2.0f + i * 0.8f });
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) m.Cyl(0.5f, 0.5f, 1.2f, 8, 0x3f7fb0, new Xf { x = sx * 2.5f, y = 0.1f, z = sz * 1.7f, rz = Mathf.PI / 2 });
            m.Tube(V(2.8f, 0.5f, 2.0f), V(2.8f, 2.6f, 2.0f), 0.06f, 0.05f, 4, 0x4a3a28); m.Box(0.7f, 0.4f, 0.04f, 0xd9462f, new Xf { x = 3.15f, y = 2.4f, z = 2.0f });
            SeaLion(m, V(-1.8f, 0.58f, -0.8f), 0.6f, 1.0f, 0); SeaLion(m, V(0.2f, 0.58f, 0.6f), -0.5f, 0.9f, 1); SeaLion(m, V(1.6f, 0.58f, -1.2f), 1.5f, 1.05f, 2);
            SeaLion(m, V(-1.2f, 0.58f, 1.6f), -1.0f, 0.75f, 3); SeaLion(m, V(2.1f, 0.58f, 0.9f), 0.2f, 0.7f, 4);
            return m;
        }

        /// <summary>Rocky islet with three sea lions; origin at the water line (the rocks reach 2.3 m above it).</summary>
        static Mesher BuildLionRocks()
        {
            var m = Mesher.Web();
            Func<float, float, float, int> shade = (x, y, z) => y < 0.2f ? 0x4f6f4a : (y > 1.2f ? 0xa89d89 : 0x7a6f5e);
            m.Add(JitterIco(1, 0.45f, 11), new Xf { x = 0, y = 0.6f, z = 0, sx = 3.6f, sy = 1.7f, sz = 3.0f, ry = 0.5f }, shade);
            m.Add(JitterIco(1, 0.45f, 13), new Xf { x = 3.4f, y = 0.2f, z = 1.0f, sx = 2.2f, sy = 1.1f, sz = 1.9f, ry = 1.1f }, shade);
            m.Add(JitterIco(0, 0.45f, 17), new Xf { x = -2.8f, y = 0.1f, z = -1.4f, sx = 1.8f, sy = 0.9f, sz = 1.6f }, shade);
            SeaLion(m, V(0.2f, 1.95f, 0.2f), 0.4f, 1.1f, 0); SeaLion(m, V(-1.2f, 1.55f, -0.8f), -0.8f, 0.9f, 1); SeaLion(m, V(3.3f, 1.2f, 1.0f), 1.3f, 0.95f, 2);
            return m;
        }

        // ---------------------------------------------------------------- lighthouse + fountain
        /// <summary>Small white lighthouse on a rocky base with a keeper's cottage (about 14 m tall). Origin at the foot of the tower.</summary>
        static Mesher BuildLighthouse()
        {
            var m = Mesher.Web();
            Func<float, float, float, int> rock = (x, y, z) => y > 0.8f ? 0x9a8f7c : 0x6f6556;
            m.Add(JitterIco(1, 0.4f, 21), new Xf { y = 0.2f, sx = 5.4f, sy = 2.0f, sz = 5.0f }, rock);
            m.Add(JitterIco(0, 0.4f, 23), new Xf { x = 4.4f, y = -0.2f, z = -1.2f, sx = 2.6f, sy = 1.4f, sz = 2.2f }, rock);
            for (int i = 0; i < 4; i++) m.Cyl(1.9f - 0.38f * (i + 1), 1.9f - 0.38f * i, 2.4f, 10, (i & 1) == 0 ? 0xf6f2e8 : 0xe8d9c8, new Xf { y = 2.2f + i * 2.4f });
            m.Cyl(2.2f, 2.0f, 0.4f, 10, IRON, new Xf { y = 12.0f }); m.Cyl(2.2f, 2.2f, 0.12f, 10, IRON, new Xf { y = 12.3f });
            m.Cyl(1.15f, 1.15f, 1.7f, 10, 0xd6ecf0, new Xf { y = 13.1f }); m.Cyl(0.5f, 0.5f, 1.2f, 6, 0xfff0b0, new Xf { y = 13.1f });
            m.Cone(1.55f, 1.5f, 10, 0xc4532d, new Xf { y = 14.7f }); m.Tube(V(0, 15.4f, 0), V(0, 16.4f, 0), 0.06f, 0.04f, 4, IRON);
            m.Box(4.2f, 2.6f, 3.2f, 0xf6f2e8, new Xf { x = -4.6f, y = 1.6f, z = 1.6f }); m.Box(4.8f, 0.2f, 3.8f, 0xc4532d, new Xf { x = -4.6f, y = 3.0f, z = 1.6f });
            HipRoof(m, 4.2f, 3.2f, 2.9f, 1.4f, 0.4f, TILE_A, TILE_B, 3, -4.6f, 1.6f);
            var f = new Fc(V(-4.6f, 0, 3.2f), V(0, 0, 1)); Door(m, f, -0.9f, 0.9f, 1.8f, 0x2f6f73); Win(m, f, 0.9f, 0.8f, 0.9f, 1.0f, false);
            return m;
        }

        /// <summary>Three-tier stone fountain in a round basin of water with a ring of paving (origin at the centre, ground level).</summary>
        static Mesher BuildFountain()
        {
            var m = Mesher.Web();
            m.Cyl(15.5f, 15.5f, 0.2f, 28, 0xd3b88e, new Xf { y = 0.0f }); m.Cyl(12.5f, 12.5f, 0.24f, 28, 0xe2cfa6, new Xf { y = 0.02f }); m.Cyl(9.8f, 9.8f, 0.28f, 28, 0xd3b88e, new Xf { y = 0.04f });
            m.Cyl(6.6f, 6.6f, 1.0f, 20, 0xe2d8c0, new Xf { y = 0.5f }); m.Cyl(5.9f, 5.9f, 0.1f, 20, 0x5ccbd8, new Xf { y = 0.96f });
            m.Cyl(6.8f, 6.8f, 0.18f, 20, 0xf2ead6, new Xf { y = 1.05f });
            m.Cyl(0.7f, 0.9f, 2.0f, 8, 0xe2d8c0, new Xf { y = 1.9f }); m.Cyl(2.6f, 2.0f, 0.45f, 12, 0xe2d8c0, new Xf { y = 3.0f }); m.Cyl(2.2f, 2.2f, 0.08f, 12, 0x5ccbd8, new Xf { y = 3.25f });
            m.Cyl(0.35f, 0.5f, 1.4f, 8, 0xe2d8c0, new Xf { y = 3.9f }); m.Cyl(1.2f, 0.9f, 0.3f, 10, 0xe2d8c0, new Xf { y = 4.7f }); m.Sphere(0.5f, 0xf2ead6, new Xf { y = 5.2f }, 7, 5);
            m.Tube(V(0, 5.5f, 0), V(0, 7.4f, 0), 0.1f, 0.04f, 4, 0xdff6fb);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f; m.Tube(V(Mathf.Cos(a) * 0.4f, 5.1f, Mathf.Sin(a) * 0.4f), V(Mathf.Cos(a) * 1.5f, 4.3f, Mathf.Sin(a) * 1.5f), 0.04f, 0.07f, 4, 0xdff6fb);
                m.Tube(V(Mathf.Cos(a) * 2.1f, 3.1f, Mathf.Sin(a) * 2.1f), V(Mathf.Cos(a) * 2.6f, 1.2f, Mathf.Sin(a) * 2.6f), 0.04f, 0.07f, 4, 0xdff6fb);
            }
            for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3f + 0.3f; m.Box(1.8f, 0.5f, 0.6f, 0xcfc4ac, new Xf { x = Mathf.Cos(a) * 11.5f, y = 0.45f, z = Mathf.Sin(a) * 11.5f, ry = -a + Mathf.PI / 2 }); }
            return m;
        }
    }
}
