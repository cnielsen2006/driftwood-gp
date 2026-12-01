// Redwood theme: the sequoia builders. One fluted, buttressed trunk generator (Trunk) used by the scatter props (small / mid / big / far / snag), the Grandfather tree and
// the cathedral-grove ring built in decorate. The trunks are tall columns (60-95 m, tops far out of frame) with a dark crown blob cluster on top.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class RedwoodTheme
    {
        static readonly float[] ROWS_FULL = { -1.6f, 0f, 2.2f, 6f, 12f, 24f, 40f, 58f };
        static readonly float[] ROWS_LOW = { -1.0f, 0f, 3f, 12f, 34f, 58f };

        /// <summary>Fluted, buttressed trunk. c = centre of the base; R = radius above the flare; H = height; seg = radial segments (even: ridge / furrow pairs); flare = relative
        /// extra radius at the ground (buttress lobes add a bit more); scarK >= 0 burns a dark hollow into the sector of quads from that index; burn 0..1 chars the whole trunk.</summary>
        static void Trunk(Mesher m, Vector3 c, float R, float H, int seg, int seed, float flare, int lobes, bool low = false, int scarK = -1, float burn = 0f)
        {
            var src = low ? ROWS_LOW : ROWS_FULL; var rows = new List<float>();
            foreach (float y in src) if (y < H * 0.93f) rows.Add(y);
            rows.Add(H); int nr = rows.Count; var ring = new Vector3[nr][]; float phi = Hf(seed, 3) * 6.283f;
            for (int j = 0; j < nr; j++)
            {
                float y = rows[j], yy = Mathf.Max(0f, y), taper = 1f - 0.5f * Mathf.Pow(yy / H, 1.1f), fl = 1f + flare * Mathf.Exp(-yy / 3.2f), lobeA = flare * 0.7f * Mathf.Exp(-yy / 4.5f);
                float ox = Mathf.Sin(yy * 0.05f + seed) * 0.012f * yy, oz = Mathf.Cos(yy * 0.043f + seed * 1.7f) * 0.012f * yy;
                ring[j] = new Vector3[seg];
                for (int k = 0; k < seg; k++)
                {
                    float th = (float)k / seg * 6.2832f, lobe = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(lobes * th + phi)), 2f);
                    float fur = (k & 1) == 0 ? 1f : 0.925f - 0.03f * Hf(seed, k);
                    float r = R * taper * fl * (1f + lobeA * lobe) * fur;
                    if (scarK >= 0 && y > 0.1f && y < 5.2f && ((k - scarK + seg) % seg) < 4) r *= 0.78f;
                    ring[j][k] = c + V(ox + Mathf.Sin(th) * r, y, oz + Mathf.Cos(th) * r);
                }
            }
            for (int j = 0; j < nr - 1; j++)
                for (int k = 0; k < seg; k++)
                {
                    int k2 = (k + 1) % seg; Vector3 p00 = ring[j][k], p10 = ring[j][k2], p01 = ring[j + 1][k], p11 = ring[j + 1][k2];
                    var mid = (p00 + p10 + p01 + p11) * 0.25f; var n = V(mid.x - c.x, 0f, mid.z - c.z);
                    float y0 = rows[j], hsh = Hf(seed * 7 + k, j, 4);
                    int[] pal = (k & 1) == 0 ? RIDGE : FURROW; int col = pal[(int)(hsh * pal.Length) % pal.Length];
                    if (y0 < 2.5f)
                    {
                        if (Hf(seed, k, 5) > 0.55f) col = Kit.Mix(col, MOSS, 0.7f * (1f - Mathf.Max(0f, y0) / 2.6f)); else col = Kit.Shade(col, 0.82f);
                    }
                    else if (y0 > 20f) col = Kit.Mix(col, 0xc9784a, 0.22f);
                    if (scarK >= 0 && y0 > 0.1f && y0 < 5.2f && ((k - scarK + seg) % seg) < 3) col = (k & 1) == 0 ? 0x2a1a12 : CHAR;
                    if (burn > 0f) col = Kit.Mix(col, (k & 1) == 0 ? 0x3a2a20 : CHAR, burn);
                    m.Quad(p00, p10, p01, p11, col, n);
                }
        }

        /// <summary>Dark canopy blobs at the top of a trunk (c = base of the trunk, so the crown sits at c.y + H).</summary>
        static void Crown(Mesher m, Vector3 c, float H, float S, int seed)
        {
            int[] cols = { CANOPY_A, CANOPY_B, CANOPY_C };
            for (int i = 0; i < 3; i++)
            {
                float a = i * 1.9f + Hf(seed, i) * 2f, r = i == 0 ? 0f : (4f + Hf(seed, i, 2) * 4f) * S;
                float sc = (i == 0 ? 8.5f : 5.5f + Hf(seed, i, 3) * 2.5f) * S;
                m.Add(JitterIco(0, 0.35f, seed + i), new Xf { x = c.x + Mathf.Cos(a) * r, y = c.y + H - (i == 0 ? 3f : 6f + i * 2.5f) * S, z = c.z + Mathf.Sin(a) * r, sx = sc, sy = sc * 0.5f, sz = sc, ry = a }, cols[(seed + i) % 3]);
            }
        }

        static Mesher BuildSmall() { var m = Mesher.Web(); Trunk(m, Vector3.zero, 3.2f, 58f, 12, 1, 0.28f, 3); Crown(m, Vector3.zero, 58f, 0.9f, 1); return m; }
        static Mesher BuildMid() { var m = Mesher.Web(); Trunk(m, Vector3.zero, 4.6f, 76f, 14, 2, 0.28f, 4); Crown(m, Vector3.zero, 76f, 1.2f, 2); return m; }
        static Mesher BuildMid2() { var m = Mesher.Web(); Trunk(m, Vector3.zero, 4.4f, 72f, 14, 5, 0.3f, 3, false, 13); Crown(m, Vector3.zero, 72f, 1.2f, 5); return m; }     // with a fire-scarred hollow at the base
        static Mesher BuildBig() { var m = Mesher.Web(); Trunk(m, Vector3.zero, 5.6f, 90f, 16, 3, 0.3f, 5); Crown(m, Vector3.zero, 90f, 1.5f, 3); return m; }
        static Mesher BuildFar() { var m = Mesher.Web(); Trunk(m, Vector3.zero, 4.4f, 78f, 8, 4, 0.15f, 3, true); m.Add(JitterIco(0, 0.3f, 4), new Xf { y = 74f, sx = 10f, sy = 5f, sz = 10f }, CANOPY_B); return m; }

        static Mesher BuildSnag()             // dead, charred snag with a broken top and a few stub limbs
        {
            var m = Mesher.Web(); Trunk(m, Vector3.zero, 2.6f, 36f, 10, 6, 0.22f, 2, false, -1, 0.55f);
            m.Cone(1.3f, 3.2f, 6, 0x3a2a20, new Xf { y = 37.5f, rz = 0.2f });
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.1f + 0.5f, y = 14f + i * 6f; var b = V(Mathf.Sin(a) * 1.5f, y, Mathf.Cos(a) * 1.5f);
                m.Tube(b, b + V(Mathf.Sin(a) * 4.5f, 2.2f, Mathf.Cos(a) * 4.5f), 0.45f, 0.18f, 5, 0x30221a);
            }
            return m;
        }

        static Mesher BuildGrandfather()      // the great tree in the middle of the hairpin: the widest, with a burnt-out hollow facing the road and heavy limbs high up
        {
            var m = Mesher.Web(); const float R = 6.2f, H = 98f;
            Trunk(m, Vector3.zero, R, H, 20, 9, 0.3f, 6, false, 18);
            // a ring of low roots / buttress spurs
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.047f + 0.3f; float r0 = R * 1.1f;
                m.Tube(V(Mathf.Sin(a) * r0, 1.2f, Mathf.Cos(a) * r0), V(Mathf.Sin(a) * (R * 2.0f), -0.3f, Mathf.Cos(a) * (R * 2.0f)), 1.5f, 0.6f, 6, i % 2 == 0 ? 0x6e3d28 : 0x7c4630);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i * 1.26f + 0.6f, y = 55f + i * 6f; var b = V(Mathf.Sin(a) * R * 0.55f, y, Mathf.Cos(a) * R * 0.55f);
                m.Tube(b, b + V(Mathf.Sin(a) * 14f, 7f, Mathf.Cos(a) * 14f), 1.7f, 0.5f, 6, 0x6e3d28);
            }
            Crown(m, Vector3.zero, H, 2.3f, 9);
            return m;
        }
    }
}
