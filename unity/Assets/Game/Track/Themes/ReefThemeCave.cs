// Reef theme: the skull-mouth treasure cave (buildCave), the rope-bridge furniture (buildBridge) and the shallow-water sheets (sheetGeometry).
// UNITY space, built along the road frames; interior / bone / treasure are baked-colour UNLIT meshes (bright, no lights), the exterior rock is lit.
// Yaw offsets / roll angles authored in the web's right-handed frame flip sign (noted inline).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class ReefTheme
    {
        static void BuildCave(Track tr, SpanDef F, Mesher exterior, Mesher interiorAndBone)
        {
            float s0 = F.from, s1 = F.to;
            var interior = interiorAndBone; var bone = interiorAndBone;          // the web pushes both into the same unlit mesh
            var frs = Kit.Frames(tr, s0, s1, 1.5f); int nJ = frs.Length - 1; const int K = 16;
            Func<Frame, float> geomA = fr => fr.corridor + 3.4f;
            Func<int, float> geomB = j => 8.8f + 0.9f * Mathf.Sin(j * 0.23f) + 0.6f * Mathf.Sin(j * 0.61f + 1f);
            Func<Frame, int, Vector2[]> interiorRow = (fr, j) =>
            {
                float A = geomA(fr), B = geomB(j); var o = new Vector2[K + 1];
                for (int k = 0; k <= K; k++)
                {
                    float th = Mathf.PI * k / K, n = 1f + 0.05f * (F1(j * 0.5, k) - 0.5f);
                    o[k] = new Vector2(-A * Mathf.Cos(th) * n, k == 0 || k == K ? -0.4f : -0.4f + (B + 0.4f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.82f) * (1f + 0.06f * (F1(j * 0.3, k * 3) - 0.5f)));
                }
                return o;
            };
            Func<Frame, int, Vector2[]> extRow = (fr, j) =>
            {
                float t = (float)j / nJ, A = geomA(fr), B = geomB(j);
                float e = 0.38f + 0.62f * Mathf.Pow(1f - t, 1.3f);
                float A2 = A + 7f + 15f * e, B2 = B + 2.2f + 10f * e; var o = new Vector2[K + 1];
                for (int k = 0; k <= K; k++)
                {
                    float th = Mathf.PI * k / K, lump = 1f + 0.16f * (F1(j * 0.18, k * 2.3) - 0.5f) + 0.08f * Mathf.Sin(j * 0.2f + k);
                    o[k] = new Vector2(-A2 * Mathf.Cos(th) * (k == 0 || k == K ? 1f : lump), k == 0 || k == K ? -2.2f : -2.2f + (B2 + 2.2f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.9f) * lump);
                }
                return o;
            };
            // interior (facing the road axis)
            Kit.Shell(interior, tr, frs, interiorRow, (k, j) =>
            {
                float t = Mathf.Sin(Mathf.PI * (k + 0.5f) / K);
                int bse = Mix(0xc2a070, 0x6a553f, MathX.Smoothstep(0.1f, 0.95f, t));
                float band = 0.88f + 0.22f * F1(Math.Floor(j / 3.0), k * 5 + 1) + 0.08f * Mathf.Sin(k * 2.1f + j * 0.15f);
                return Shade(bse, band);
            }, true);
            // exterior rock
            Kit.Shell(exterior, tr, frs, extRow, (k, j) =>
            {
                float t = Mathf.Sin(Mathf.PI * (k + 0.5f) / K);
                int rock = Mix(0x8d7558, 0xb19a76, F1(Math.Floor(j / 2.0), k));
                return Shade(Mix(rock, 0x5f7f3e, MathX.Smoothstep(0.55f, 0.95f, t) * F1(Math.Floor(j / 2.0) + 4, k * 3)), 0.88f + 0.2f * F1(j, k * 7));
            }, false);
            // end caps: exit = rock rim, entrance = bone face of the skull
            Action<Frame, int, Mesher, Func<int, int>, Vector3> capRing = (fr, j, mesh, colFn, n) =>
            {
                var a = interiorRow(fr, j); var b = extRow(fr, j);
                Func<Vector2[], int, Vector3> P = (arr, i) => tr.PointAt(fr, arr[i].x, arr[i].y);
                for (int k = 0; k < K; k++) mesh.Quad(P(a, k), P(a, k + 1), P(b, k), P(b, k + 1), colFn(k), n);
            };
            var f0 = frs[0]; var fN = frs[nJ];
            capRing(f0, 0, bone, k => Shade(0xfff3d6, 0.94f + 0.1f * F1(k, 5)), -f0.f);
            capRing(fN, nJ, exterior, k => Shade(0x9b8564, 0.9f + 0.2f * F1(k, 2)), fN.f);

            // ---- skull features on the entrance face
            float A0 = geomA(f0), B0 = geomB(0);
            var fwd = new Vector3(f0.f.x, 0, f0.f.z).normalized;
            Func<float, float, float, Vector3> at = (lat, up, fw) => tr.PointAt(f0, lat, up) + fwd * fw;
            float eyeUp = B0 + 3.6f, ryaw = YawOf(f0);
            foreach (int s in new[] { -1, 1 })
            {
                var e = at(s * (A0 * 0.62f), eyeUp, -0.8f);
                bone.Ico(1f, 0x2a2118, new Xf { x = e.x, y = e.y, z = e.z, sx = 3.1f, sy = 3.4f, sz = 1.6f, ry = ryaw }, 1);
                interior.Ico(1f, 0xb6ff6a, new Xf { x = e.x - fwd.x * 2.0f, y = e.y - 0.2f, z = e.z - fwd.z * 2.0f, sx = 1.0f, sy = 1.25f, sz = 0.8f, ry = ryaw }, 1);
                bone.Box(5.2f, 1.0f, 1.4f, 0xf2e6c4, new Xf { x = e.x - fwd.x * 0.3f, y = e.y + 2.3f, z = e.z - fwd.z * 0.3f, ry = ryaw, rz = -s * 0.14f });          // brow (rz mirrored)
            }
            { var n = at(0, B0 + 3.0f, -0.9f); bone.Cone(1.5f, 3.2f, 3, 0x2a2118, new Xf { x = n.x, y = n.y, z = n.z, ry = ryaw, rx = Mathf.PI }); }
            // teeth: upper row hangs from the arch, lower stumps on the floor either side of the road
            for (float lat = -A0 + 1.2f; lat <= A0 - 0.8f; lat += 2.35f)
            {
                float archUp = B0 * Mathf.Pow(Mathf.Max(0f, 1f - (lat / A0) * (lat / A0)), 0.41f) - 0.2f;
                float hgt = 2.2f + 0.9f * F1(lat, 3);
                var p = at(lat, archUp - hgt / 2f, -1.0f);
                bone.Box(1.75f, hgt, 1.5f, Shade(0xfffaec, 0.94f + 0.1f * F1(lat, 8)), new Xf { x = p.x, y = p.y, z = p.z, ry = ryaw, rz = -0.05f * Mathf.Sin(lat) });
            }
            foreach (int s in new[] { -1, 1 })
                for (float lat = f0.corridor + 0.9f; lat <= A0 - 0.2f; lat += 2.1f)
                {
                    float hgt = 1.4f + 1.1f * F1(lat, s + 9); var p = at(s * lat, hgt / 2f - 0.3f, -1.0f);
                    bone.Box(1.5f, hgt, 1.4f, Shade(0xfff6e0, 0.94f + 0.1f * F1(lat, 4)), new Xf { x = p.x, y = p.y, z = p.z, ry = ryaw });
                }

            // ---- cave contents (unlit): stalactites, gold piles, chests, gems, lanterns, coins
            for (int j = 2; j < nJ - 1; j++)
            {
                var fr = frs[j]; float A = geomA(fr), B = geomB(j); float r = F1(j, 41);
                if (r < 0.2f)    // stalactite
                {
                    float lat = (F1(j, 7) - 0.5f) * 2f * A * 0.8f, up = B * Mathf.Pow(Mathf.Max(0f, 1f - (lat / A) * (lat / A)), 0.41f);
                    var p = tr.PointAt(fr, lat, up - 0.1f); float len = 1.4f + F1(j, 9) * 2.4f;
                    interior.Cone(0.55f + F1(j, 12) * 0.35f, len, 5, Shade(0x8a7458, 0.95f + 0.2f * F1(j, 3)), new Xf { x = p.x, y = p.y - len / 2f, z = p.z, rx = Mathf.PI });
                }
            }
            Action<Frame, float, float, float> pile = (fr, lat, scale, seed) =>
            {
                var p = tr.PointAt(fr, lat, -0.3f);
                int[] gold = { 0xffd23a, 0xe9a81c, 0xffe27a, 0xd48f12 };
                Action<float, float, float, float, float, int> add = (dx, dz, sx, sy, sz, c) => interior.Ico(1f, c, new Xf { x = p.x - dx * scale, y = p.y + 0.15f * scale, z = p.z + dz * scale, sx = sx * scale, sy = sy * scale, sz = sz * scale, ry = -seed }, 1);
                add(0, 0, 1.9f, 1.3f, 1.7f, gold[0]); add(1.2f, 0.5f, 1.1f, 0.8f, 1.0f, gold[1]); add(-1.0f, -0.6f, 1.0f, 0.9f, 1.0f, gold[2]); add(0.3f, -1.2f, 0.8f, 0.6f, 0.8f, gold[3]);
                for (int i = 0; i < 7; i++)   // loose coins and gems on top
                {
                    float a = F1(seed, i) * 6.28f, d = 0.5f + F1(i, seed) * 1.6f;
                    if (i % 3 == 0) interior.Cone(0.28f * scale, 0.7f * scale, 4, new[] { 0xff4fd8, 0x4ff0ff, 0x5dff8a, 0xff4a5a }[(i + (int)Math.Floor(seed)) & 3], new Xf { x = p.x - Mathf.Cos(a) * d * scale, y = p.y + 1.2f * scale, z = p.z + Mathf.Sin(a) * d * scale, rz = -(F1(i, 2) - 0.5f) });
                    else interior.Cyl(0.32f * scale, 0.32f * scale, 0.1f, 8, 0xfff0a0, new Xf { x = p.x - Mathf.Cos(a) * d * scale, y = p.y + 0.9f * scale + F1(i, 3) * 0.5f, z = p.z + Mathf.Sin(a) * d * scale, rx = 0.5f + F1(i, 4) });
                }
            };
            int pi = 0;
            for (int j = 6; j < nJ - 4; j += 7 + (pi % 3))
            {
                var fr = frs[j]; int side = (pi & 1) != 0 ? 1 : -1;
                pile(fr, side * (fr.corridor + 1.6f + F1(j, 2) * 0.8f), 1.1f + F1(j, 5) * 0.7f, j * 0.37f); pi++;
                if (pi % 2 == 0)   // chest
                {
                    var p = tr.PointAt(fr, -side * (fr.corridor + 1.5f), -0.3f); float yaw = YawOf(fr) + Mathf.PI / 2 * side;      // (web: * -side; yaw mirrored)
                    interior.Box(1.9f, 0.9f, 1.1f, 0xb8742f, new Xf { x = p.x, y = p.y + 0.45f, z = p.z, ry = yaw }); interior.Cyl(0.55f, 0.55f, 1.9f, 8, 0xc98638, new Xf { x = p.x, y = p.y + 0.95f, z = p.z, ry = yaw, rz = Mathf.PI / 2, rx = 0 });
                    interior.Box(2.0f, 0.95f, 0.12f, 0xffd24a, new Xf { x = p.x, y = p.y + 0.45f, z = p.z, ry = yaw + 0.0f }); interior.Sphere(0.7f, 0xffd23a, new Xf { x = p.x, y = p.y + 1.2f, z = p.z }, 6, 4);
                }
            }
            // crystal clusters (glowing gems) growing from the floor along both walls, leaning towards the road
            int[][] gemCols = { new[] { 0xff4fd8, 0xffc0f4 }, new[] { 0x4ff0ff, 0xcaffff }, new[] { 0x5dff8a, 0xd0ffe0 }, new[] { 0xff4a5a, 0xffc0c6 }, new[] { 0x7a8bff, 0xd0d6ff } };
            for (int j = 2; j < nJ - 1; j += 2)
            {
                var fr = frs[j];
                foreach (int side in new[] { -1, 1 })
                {
                    if (F1(j, side * 9 + 3) < 0.5f) continue;
                    float th = 0.04f + F1(j, side + 20) * 0.5f; float A = geomA(fr), B = geomB(j);
                    float lat = side * A * Mathf.Cos(th) * 0.96f, up = -0.4f + (B + 0.4f) * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.82f);
                    var gc = gemCols[(int)Math.Floor(H1(j, side + 31) * 5)]; int c0 = gc[0], c1 = gc[1];
                    int n = 4 + (int)Math.Floor(H1(j, 8) * 3);
                    var bse = tr.PointAt(fr, lat, up);
                    interior.Ico(1f, Shade(c0, 0.55f), new Xf { x = bse.x, y = bse.y, z = bse.z, sx = 1.6f, sy = 0.7f, sz = 1.6f }, 0);
                    for (int i = 0; i < n; i++)
                    {
                        float len = 1.4f + F1(j + i, 4) * 2.2f, lean = 0.25f + F1(i, j) * 0.45f;
                        float ox = (F1(i, 9 + j) - 0.5f) * 1.8f, oz = (F1(i + 3, 7 + j) - 0.5f) * 1.8f;
                        float bx = bse.x + fr.f.x * oz + fr.r.x * ox, bz = bse.z + fr.f.z * oz + fr.r.z * ox;
                        float sx = -side * lean * len;
                        var tip = new Vector3(bx + fr.r.x * sx + fr.f.x * (F1(i, 2) - 0.5f) * 0.6f, bse.y + len, bz + fr.r.z * sx + fr.f.z * (F1(i, 2) - 0.5f) * 0.6f);
                        interior.Tube(new Vector3(bx, bse.y - 0.1f, bz), tip, 0.5f, 0.05f, 5, c0);
                        interior.Tube(new Vector3(bx, bse.y + len * 0.25f, bz), tip, 0.22f, 0.04f, 4, c1);
                    }
                }
            }
            // hanging lanterns
            for (int j = 8; j < nJ - 3; j += 11)
            {
                var fr = frs[j]; float B = geomB(j); var p = tr.PointAt(fr, 0f, B - 0.8f);
                interior.Tube(new Vector3(p.x, p.y + 0.8f, p.z), new Vector3(p.x, p.y - 1.4f, p.z), 0.04f, 0.04f, 4, 0x2a2118);
                interior.Sphere(0.5f, 0xffd890, new Xf { x = p.x, y = p.y - 1.8f, z = p.z }, 6, 5); interior.Sphere(0.8f, 0xffb860, new Xf { x = p.x, y = p.y - 1.8f, z = p.z }, 6, 5);
            }
        }

        // ---------------------------------------------------------------- rope bridge furniture
        static void BuildBridge(Track tr, SpanDef F, Mesher m)
        {
            for (float s = F.from + 2f; s < F.to - 1f; s += 6f)
            {
                var fr = tr.FrameAt(s);
                foreach (int sgn in new[] { -1, 1 })
                {
                    var p = tr.PointAt(fr, sgn * (fr.corridor + 0.2f), 0f);
                    m.Tube(new Vector3(p.x, p.y - 0.3f, p.z), new Vector3(p.x, p.y + 2.6f, p.z), 0.2f, 0.17f, 6, 0x6a4a2e);
                    m.Sphere(0.26f, 0x8a6a44, new Xf { x = p.x, y = p.y + 2.65f, z = p.z }, 6, 4);
                    // rope loop down to the next post
                    var fr2 = tr.FrameAt(s + 6f); var q = tr.PointAt(fr2, sgn * (fr2.corridor + 0.2f), 0f);
                    var prev = new Vector3(p.x, p.y + 2.4f, p.z);
                    for (int k = 1; k <= 4; k++)
                    {
                        float t = k / 4f, sag = Mathf.Sin(t * Mathf.PI) * 0.45f;
                        var c = new Vector3(Mathf.Lerp(p.x, q.x, t), Mathf.Lerp(p.y, q.y, t) + 2.4f - sag, Mathf.Lerp(p.z, q.z, t));
                        m.Tube(prev, c, 0.07f, 0.07f, 4, 0xe6d3a0); prev = c;
                    }
                    var lowS = tr.PointAt(fr, sgn * (fr.corridor + 0.2f), 1.2f); var lowE = tr.PointAt(fr2, sgn * (fr2.corridor + 0.2f), 1.2f);
                    m.Tube(lowS, lowE, 0.06f, 0.06f, 4, 0xd8c48c);
                }
            }
        }

        // ---------------------------------------------------------------- shallow-water sheets
        static Mesh SheetGeometry(Track tr, float from, float to)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt((to - from) / 1.5f)); const int W = 6;
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int j = 0; j <= n; j++)
            {
                var fr = tr.FrameAt(from + (to - from) * j / n); float c = fr.corridor + 0.4f;
                foreach (float lat in new[] { -c, -fr.hw, -fr.hw * 0.4f, fr.hw * 0.4f, fr.hw, c })
                {
                    pos.Add(tr.PointAt(fr, lat, 0.14f)); uv.Add(new Vector2((lat / c + 1f) / 2f, j));
                }
                if (j < n) for (int k = 0; k < W - 1; k++) { int a = j * W + k; idx.Add(a); idx.Add(a + 1); idx.Add(a + W); idx.Add(a + 1); idx.Add(a + W + 1); idx.Add(a + W); }
            }
            var mesh = new Mesh { name = "shallowSheet" }; mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0); mesh.RecalculateBounds(); return mesh;
        }
    }
}
