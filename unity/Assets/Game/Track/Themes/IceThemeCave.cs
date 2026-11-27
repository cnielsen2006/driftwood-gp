// Ice theme: the ice-cave tunnel (buildCave in ice.js): an unlit baked-colour interior arch (never dark) with glowing crystals and icicles, a snowy
// exterior mound and lips at both mouths. Built with Kit.Shell along the road frames of the cave section.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class IceTheme
    {
        sealed class Crystal { public int j, k, col; public float size; }

        static void BuildCave(Track track, Transform group, SpanDef cave)
        {
            const float step = 1.5f; const int K = 12;
            var frs = Kit.Frames(track, cave.from, cave.to, step); int J = frs.Length;
            Func<Frame, float> A = fr => fr.corridor + 0.6f;                        // half width of the interior
            Func<Frame, int, float> Hc = (fr, j) => 7.4f + 1.6f * Mathf.Sin(fr.s * 0.07f + 1.3f) + 0.8f * (float)Hash3(j, 3, 1);
            Func<int, int, float> wob = (j, k) => 1f + ((float)Hash3(j, k, 7) - 0.5f) * 0.14f * (k == 0 || k == K ? 0f : 1f);

            // crystals: j, k, colour, size  (also drives baked light pools on the nearby wall)
            var crystals = new List<Crystal>(); int[] pal = { 0x6af0ff, 0xb277ff, 0x8affd8, 0xff8ad8, 0x9fd4ff };
            for (int j = 4; j < J - 3; j += 4 + (int)(Hash3(j, 1, 2) * 3))
            {
                int side = Hash3(j, 5, 5) < 0.5 ? 0 : 1;
                int k = side != 0 ? K - 2 - (int)(Hash3(j, 2, 2) * 2) : 2 + (int)(Hash3(j, 2, 2) * 2);
                crystals.Add(new Crystal { j = j, k = k, col = pal[(int)(Hash3(j, 9, 9) * pal.Length)], size = 0.8f + (float)Hash3(j, 4, 4) * 1.1f });
                if (Hash3(j, 8, 8) < 0.5) crystals.Add(new Crystal { j = j + 1, k = K - k, col = pal[(int)(Hash3(j, 3, 3) * pal.Length)], size = 0.7f + (float)Hash3(j, 6, 6) });
            }
            var glow = new float[J * K * 3];                                        // baked tint
            foreach (var c in crystals)
            {
                var lc = Hex.Linear(c.col);
                for (int dj = -3; dj <= 3; dj++) for (int dk = -3; dk <= 3; dk++)
                    {
                        int jj = c.j + dj, kk = c.k + dk; if (jj < 0 || jj >= J || kk < 0 || kk >= K) continue;
                        float f = Mathf.Max(0f, 1f - Mathf.Sqrt(dj * dj + dk * dk) / 3.6f) * 0.55f;
                        int i = (jj * K + kk) * 3; glow[i] += lc.r * f; glow[i + 1] += lc.g * f; glow[i + 2] += lc.b * f;
                    }
            }

            var inner = new Mesher(); var outer = new Mesher();
            // interior arch (unlit, baked colours): ring k=0..K from the left wall base over the roof to the right wall base
            Func<Frame, int, Vector2[]> ringIn = (fr, j) =>
            {
                float a = A(fr), b = Hc(fr, j) - 0.9f; var row = new Vector2[K + 1];
                for (int k = 0; k <= K; k++) { float th = (float)k / K * Mathf.PI, w = wob(j, k); row[k] = new Vector2(-a * Mathf.Cos(th) * w, 0.9f + b * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.85f) * w); }
                return row;
            };
            Func<int, int, int> inCol = (k, j) =>
            {
                float t = Mathf.Sin((k + 0.5f) / K * Mathf.PI), u = (j + 0.5f) / J, dark = 1f - 0.18f * Mathf.Sin(u * Mathf.PI);
                int bse = Kit.Mix(Kit.Mix(0x3a8fd2, 0x6cc8ee, MathX.Smoothstep(0f, 0.35f, t)), 0xd9f4ff, MathX.Smoothstep(0.55f, 1f, t));
                bse = Kit.Shade(bse, (0.88f + 0.24f * (float)Hash3(j, k, 11)) * dark);
                int g = (j * K + k) * 3;
                if (glow[g] + glow[g + 1] + glow[g + 2] > 0f)
                {
                    var c = Hex.Linear(bse);
                    return Kit.ToHex(new Color(Mathf.Min(1f, c.r + glow[g] * 0.7f), Mathf.Min(1f, c.g + glow[g + 1] * 0.7f), Mathf.Min(1f, c.b + glow[g + 2] * 0.7f), 1f));
                }
                return bse;
            };
            Kit.Shell(inner, track, frs, ringIn, inCol, true);
            // crystals + icicles (web world-axis offsets: x mirrored)
            foreach (var c in crystals)
            {
                var fr = frs[c.j]; var rowc = ringIn(fr, c.j)[c.k];
                var bse = track.PointAt(fr, rowc.x, rowc.y); var axis = track.PointAt(fr, 0f, 2.6f + c.size);
                var dir = (axis - bse).normalized;
                for (int n = 0; n < 4; n++)
                {
                    var off = new Vector3(-((float)Hash3(c.j, n, 1) - 0.5f) * 1.2f, ((float)Hash3(c.j, n, 2) - 0.5f) * 0.9f, ((float)Hash3(c.j, n, 3) - 0.5f) * 1.2f);
                    var b = bse + off; float len = c.size * (0.8f + 0.9f * (float)Hash3(c.j, n, 4)) * (n == 0 ? 1.3f : 1f);
                    var tip = b + dir * len + new Vector3(-((float)Hash3(c.j, n, 5) - 0.5f) * 0.9f, 0f, ((float)Hash3(c.j, n, 6) - 0.5f) * 0.9f);
                    inner.Tube(b, tip, 0.2f * c.size, 0.02f, 5, (n & 1) != 0 ? Kit.Shade(c.col, 0.8f) : c.col);
                }
            }
            for (int j = 2; j < J - 1; j += 2)
            {
                var fr = frs[j];
                for (int n = 0; n < 2; n++)
                {
                    if (Hash3(j, n, 13) < 0.45) continue;
                    int kk = 4 + (int)(Hash3(j, n, 14) * 5); var lu = ringIn(fr, j)[kk];
                    var top = track.PointAt(fr, lu.x, lu.y - 0.2f); float len = 0.8f + (float)Hash3(j, n, 15) * 2.0f;
                    inner.Tube(top, new Vector3(top.x, top.y - len, top.z), 0.22f, 0.02f, 5, 0xe8f8ff);
                }
            }
            // exterior mound: ground skirt -> arch (offset outward) -> ground skirt, snow white on top, blue-grey rock low
            Func<Frame, int, Vector2[]> ringOut = (fr, j) =>
            {
                float a = A(fr) + 1.6f, b = Hc(fr, j) - 0.9f + 1.6f; var row = new List<Vector2>();
                row.Add(new Vector2(-(a + 15f), -2.6f)); row.Add(new Vector2(-(a + 8.5f), -0.6f)); row.Add(new Vector2(-(a + 4f), 0.9f));
                for (int k = 0; k <= K; k++) { float th = (float)k / K * Mathf.PI, w = wob(j, k + 40); row.Add(new Vector2(-a * Mathf.Cos(th) * w, 0.9f + b * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.85f) * w)); }
                row.Add(new Vector2(a + 4f, 0.9f)); row.Add(new Vector2(a + 8.5f, -0.6f)); row.Add(new Vector2(a + 15f, -2.6f));
                return row.ToArray();
            };
            Func<int, int, int> outCol = (k, j) => (k < 2 || k > K + 2) ? Kit.Mix(0xe8f1fb, 0xcfe0f2, (float)Hash3(j, k, 1)) : (k < 4 || k > K) ? Kit.Mix(0x8fa6c8, 0xaabbd6, (float)Hash3(j, k, 2)) : Kit.Mix(0xf6fbff, 0xdbeaf8, (float)Hash3(j, k, 3));
            Kit.Shell(outer, track, frs, ringOut, outCol, false);
            // lips at both mouths: connect interior ring to the exterior arch
            foreach (int j in new[] { 0, J - 1 })
            {
                var fr = frs[j]; var ri = ringIn(fr, j); var all = ringOut(fr, j); var n = fr.f * (j == 0 ? -1f : 1f);
                for (int k = 0; k < K; k++)
                {
                    Func<Vector2, Vector3> P = v => track.PointAt(fr, v.x, v.y);
                    outer.Quad(P(ri[k]), P(ri[k + 1]), P(all[3 + k]), P(all[3 + k + 1]), 0xf2fbff, n);
                }
            }
            var innerMesh = inner.Build("caveInner"); var outerMesh = outer.Build("caveOuter"); Kit.Own(group, innerMesh); Kit.Own(group, outerMesh);
            MeshUtil.Make("caveInner", group, innerMesh, DWMaterials.Unlit(null, true, false, 0f, 0f, "unlitcave"), false, false);
            MeshUtil.Make("caveOuter", group, outerMesh, DWMaterials.Lit(false, true), true, true);
        }
    }
}
