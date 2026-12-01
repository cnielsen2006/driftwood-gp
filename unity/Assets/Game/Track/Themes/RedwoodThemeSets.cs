// Redwood theme: decorate() and the bespoke set pieces. Everything here is built in UNITY space (frames, PointAt) with plain Meshers:
//   entrance arch (carved log posts + beam + a lettered sign) over the start straight | tunnel tree (a living giant, the road cut through an arch in it; interior baked unlit)
//   hollow fallen log (the road tunnels through it lengthwise, ribbed inside) | log ramp lip | cathedral-grove ring of giants round the hairpin | trestle bracing
//   creek ribbon + small waterfall + mossy rocks | canopy blobs overhead | god-rays, pollen motes, mist sprites.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class RedwoodTheme
    {
        const int TIMBER = 0x6a4630, TIMBER_D = 0x4e3322, TIMBER_L = 0x8a5e3a;

        /// <summary>Square beam between two points (box section w x h, length along a -> b).</summary>
        static void Beam(Mesher m, Vector3 a, Vector3 b, float w, float h, int hex)
        {
            var d = b - a; float len = d.magnitude; if (len < 1e-4f) return; d /= len;
            var up = Mathf.Abs(d.y) > 0.98f ? Vector3.forward : Vector3.up;
            m.Add(Prim.Box(w, h, len), Matrix4x4.TRS((a + b) * 0.5f, Quaternion.LookRotation(d, up), Vector3.one), hex);
        }

        // ================================================================ decorate
        static void Decorate(DecorateContext ctx)
        {
            var group = ctx.group; var track = ctx.track; var field = ctx.field;
            var def = TrackExtra.Get<RedwoodDef>(track.def.extra, "redwood") ?? new RedwoodDef();
            var lit = new Mesher(); var inner = new Mesher(); var mist = new List<GlowPt>();
            if (!def.none)       // Redwood Run's named set pieces sit at fixed lap distances: a Track Designer track gets none of them
            {
                BuildEntranceArch(track, group, def);
                BuildTunnelTree(track, def, lit, inner);
                BuildHollowLog(track, def, lit, inner);
                BuildLogRamp(track, def, lit);
                BuildGrove(track, field, def, lit);
                BuildTrestle(track, field, def, lit);
            }
            BuildCreek(ctx, lit, mist);
            DecoKit.LitMesh(lit, "redwood_lit", group, true, true, false);
            DecoKit.GlowMesh(inner, "redwood_inner", group);
            BuildCanopy(ctx);
            BuildShafts(ctx, def);
            BuildMist(ctx, mist);
            var pollen = Kit.Ambient(group, new AmbientOpts { count = 420, box = new Vector3(70, 30, 70), vel = new Vector3(-0.12f, 0.1f, 0.06f), sway = 1.3f, size = 0.11f, colorA = 0xfff0b0, colorB = 0xd8ffb4, alpha = 0.75f, additive = true, seed = 11 }, "pollen");
            ctx.updaters.Add(pollen.Update);
        }

        // ================================================================ entrance arch
        static Texture2D SignTexture()
        {
            const int W = 1024, H = 128; var px = new Color32[W * H];
            const float cell = 14f; var mask = PixelFont.Mask("REDWOOD RUN", W, H, cell, (W - 65 * cell) / 2f, (H - 7 * cell) / 2f);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float grain = 0.5f + 0.5f * Mathf.Sin(y * 0.9f + Mathf.Sin(x * 0.013f) * 3f + Hf(x / 37, y / 5) * 2f);
                    Color c = Color.Lerp(Hex.Srgb(0x8c5a30), Hex.Srgb(0xac7442), grain * 0.6f);
                    int e = Mathf.Min(Mathf.Min(x, W - 1 - x), Mathf.Min(y, H - 1 - y));
                    if (e < 7) c = Hex.Srgb(0x4a2c18); else if (e < 10) c = Hex.Srgb(0xc48c54);
                    float a = mask[y * W + x], sh = (y >= 3 && x >= 3) ? mask[(y - 3) * W + (x - 3)] : 0f;
                    c = Color.Lerp(c, Hex.Srgb(0xf2cc90), sh * (1f - a) * 0.75f);
                    c = Color.Lerp(c, Hex.Srgb(0x2a1608), a);
                    px[(H - 1 - y) * W + x] = c;
                }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "redwoodSign", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            tex.SetPixels32(px); tex.Apply(true); return tex;
        }

        static void BuildEntranceArch(Track track, Transform group, RedwoodDef def)
        {
            var fr = track.FrameAt(def.archS); float yaw = Mathf.Atan2(fr.f.x, fr.f.z);
            var g = new GameObject("entranceArch"); g.transform.SetParent(group, false);
            float half = fr.corridor + 3.4f; var m = new Mesher();          // local space: x = right, y = up from the road centre, z = forward
            foreach (int sg in new[] { -1, 1 })
            {
                float x = sg * half;
                m.Tube(V(x, -2.5f, 0), V(x, 14.6f, 0), 1.3f, 1.0f, 9, 0x8a5232);
                m.Cyl(1.9f, 2.2f, 1.0f, 9, 0x5a5348, new Xf { x = x, y = 0.0f });                               // stone footing
                for (int k = 0; k < 4; k++) m.Tube(V(x + Mathf.Sin(k * 1.6f) * 1.2f, 0.3f, Mathf.Cos(k * 1.6f) * 1.2f), V(x + Mathf.Sin(k * 1.6f) * 2.4f, -0.5f, Mathf.Cos(k * 1.6f) * 2.4f), 0.5f, 0.2f, 5, 0x6c3d28);   // root flares
                m.Tube(V(x, 9.8f, 0), V(x - sg * 3.8f, 14.2f, 0), 0.4f, 0.34f, 6, TIMBER_L);                      // knee braces
                m.Tube(V(x, 9.8f, 1.2f), V(x - sg * 3.2f, 14.0f, 1.2f), 0.3f, 0.26f, 6, TIMBER);
            }
            m.Tube(V(-half - 1.6f, 15.1f, 0), V(half + 1.6f, 15.1f, 0), 1.0f, 1.0f, 9, 0x8a5232);               // the top beam: a whole log
            m.Tube(V(-half, 9.5f, 0), V(half, 9.5f, 0), 0.5f, 0.5f, 7, TIMBER_L);                                  // cross-tie under the sign
            m.Box(half * 2f - 2.4f, 3.0f, 0.9f, 0x5a3a24, new Xf { y = 12.0f });                                    // sign backing
            m.Box(half * 2f + 4.0f, 0.3f, 2.6f, 0x5c4630, new Xf { y = 16.35f, rz = 0.0f });                       // shingled cap
            m.Box(half * 2f + 3.4f, 0.26f, 1.6f, 0x6e5a3e, new Xf { y = 16.8f, z = 0.5f, rx = -0.5f }); m.Box(half * 2f + 3.4f, 0.26f, 1.6f, 0x6e5a3e, new Xf { y = 16.8f, z = -0.5f, rx = 0.5f });
            for (int i = 0; i < 9; i++) m.Add(JitterIco(0, 0.4f, i), new Xf { x = (i - 4) * (half * 0.2f) + (Hf(i, 1) - 0.5f) * 1.2f, y = 15.9f + Hf(i, 2) * 0.25f, z = (Hf(i, 3) - 0.5f) * 0.5f, sx = 1.5f, sy = 0.55f, sz = 0.9f }, i % 2 == 0 ? MOSS : MOSS2);
            MeshUtil.MakeOwned("archFrame", g.transform, m.Build("arch"), DWMaterials.Lit(false, true), true, true);
            // the lettered boards (same quad layout as the start gantry's banner: one facing the karts, one the other way)
            var tex = SignTexture(); var mat = DWMaterials.New(DWMaterials.UnlitShader, "redwoodSign"); mat.SetTexture("_MainTex", tex); mat.SetFloat("_Fog", 1f); mat.SetFloat("_Cull", 2f);
            float bw = half * 2f - 2.8f, bh = 2.6f;
            foreach (int dirn in new[] { -1, 1 })
            {
                var q = new Mesh { name = "signBoard" };
                q.SetVertices(new[] { new Vector3(-bw / 2, -bh / 2, 0), new Vector3(bw / 2, -bh / 2, 0), new Vector3(-bw / 2, bh / 2, 0), new Vector3(bw / 2, bh / 2, 0) });
                q.SetUVs(0, new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
                q.SetColors(new[] { Color.white, Color.white, Color.white, Color.white });
                q.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0); q.RecalculateNormals(); q.RecalculateBounds();
                var go = MeshUtil.MakeOwned("signBoard", g.transform, q, mat, false, false);
                go.transform.localPosition = new Vector3(0f, 12.0f, dirn * 0.47f);
                if (dirn > 0) go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                if (dirn < 0) DecoKit.Own(go, mat, tex);
            }
            g.transform.position = fr.pos; g.transform.rotation = Quaternion.Euler(0f, yaw * Mathf.Rad2Deg, 0f);
        }

        // ================================================================ tunnel tree
        static void BuildTunnelTree(Track track, RedwoodDef def, Mesher lit, Mesher inner)
        {
            float sc = def.treeS, b = def.treeThick / 2f; var fc = track.FrameAt(sc);
            Vector3 f = new Vector3(fc.f.x, 0f, fc.f.z).normalized, r = new Vector3(fc.r.x, 0f, fc.r.z).normalized, o = new Vector3(fc.pos.x, 0f, fc.pos.z);
            float corr = 0f; foreach (var fr in Kit.Frames(track, sc - b - 3f, sc + b + 3f, 1.5f)) corr = Mathf.Max(corr, fr.corridor);
            float aIn = corr + 1.0f, Hc = 9.6f, cx = aIn + 1.8f;           // opening half width / height; the flat faces extend 1.8 m past the opening, then the end arcs (radius b) start
            float yb = fc.pos.y - 2.6f, yF = track.FrameAt(sc - b).pos.y, yB = track.FrameAt(sc + b).pos.y;
            // plan outline of the trunk: a stadium (flat front / back, round ends)
            var ol = new List<Vector3>(); int nF = Mathf.CeilToInt(2f * cx / 1.5f);
            for (int i = 0; i < nF; i++) ol.Add(new Vector3(-cx + 2f * cx * i / nF, -b, 0));
            for (int i = 0; i < 8; i++) { float ph = -Mathf.PI / 2 + Mathf.PI * i / 8; ol.Add(new Vector3(cx + b * Mathf.Cos(ph), b * Mathf.Sin(ph), 1)); }
            for (int i = 0; i < nF; i++) ol.Add(new Vector3(cx - 2f * cx * i / nF, b, 2));
            for (int i = 0; i < 8; i++) { float ph = Mathf.PI / 2 + Mathf.PI * i / 8; ol.Add(new Vector3(-cx + b * Mathf.Cos(ph), b * Mathf.Sin(ph), 1)); }
            int N = ol.Count; var nrm = new Vector2[N];
            for (int i = 0; i < N; i++)
            {
                int reg = (int)ol[i].z; if (reg == 0) nrm[i] = new Vector2(0, -1); else if (reg == 2) nrm[i] = new Vector2(0, 1);
                else { var p = new Vector2(ol[i].x - (ol[i].x > 0 ? cx : -cx), ol[i].y); nrm[i] = p.normalized; }
            }
            float[] lev = { 0f, 1.8f, 4.5f, 9f, 14f, 22f, 34f, 48f, 64f, 80f }; int NR = lev.Length;
            var ring = new Vector3[NR][];
            for (int j = 0; j < NR; j++)
            {
                ring[j] = new Vector3[N]; float hh = lev[j], tp = 1f - 0.22f * MathX.Smoothstep(8f, 80f, hh);
                for (int i = 0; i < N; i++)
                {
                    float u = ol[i].x, v = ol[i].y; int reg = (int)ol[i].z; bool inArch = reg != 1 && Mathf.Abs(u) < aIn + 0.3f;
                    float bot = yb;
                    if (inArch) { float yr = v < 0 ? yF : yB; bot = yr + Hc * Mathf.Sqrt(Mathf.Max(0f, 1f - (u / aIn) * (u / aIn))); }
                    float y = Mathf.Max(yb + hh, bot);
                    float disp = 0f;
                    if (!inArch) disp = ((i & 1) == 0 ? 0f : -0.55f) + 2.2f * Mathf.Exp(-hh / 4f) * (0.55f + 0.45f * Hf(i, 5));
                    float uu = (u + nrm[i].x * disp) * tp, vv = (v + nrm[i].y * disp) * tp;
                    ring[j][i] = o + r * uu + f * vv + Vector3.up * y;
                }
            }
            for (int j = 0; j < NR - 1; j++)
                for (int i = 0; i < N; i++)
                {
                    int i2 = (i + 1) % N; Vector3 p00 = ring[j][i], p10 = ring[j][i2], p01 = ring[j + 1][i], p11 = ring[j + 1][i2];
                    if ((p01 - p00).sqrMagnitude < 1e-4f && (p11 - p10).sqrMagnitude < 1e-4f) continue;          // collapsed under the arch
                    var n = r * nrm[i].x + f * nrm[i].y;
                    int[] pal = (i & 1) == 0 ? RIDGE : FURROW; int col = pal[(int)(Hf(i, j, 21) * pal.Length) % pal.Length];
                    if (lev[j] < 2.5f) col = Hf(i, 5, 7) > 0.55f ? Kit.Mix(col, MOSS, 0.6f) : Kit.Shade(col, 0.82f); else if (lev[j] > 20f) col = Kit.Mix(col, 0xc9784a, 0.22f);
                    lit.Quad(p00, p10, p01, p11, col, n);
                }
            Crown(lit, o + Vector3.up * yb, 80f, 2.3f, 21);
            // the vault: a baked-light interior (unlit) a little longer than the trunk so it hides the seam with the faces
            var frs = Kit.Frames(track, sc - b - 0.8f, sc + b + 0.8f, 1.5f); int J = frs.Length; const int K = 14;
            Func<Frame, int, Vector2[]> ringIn = (fr, j) =>
            {
                var row = new Vector2[K + 3]; row[0] = new Vector2(-aIn, -0.8f);
                for (int k = 0; k <= K; k++) { float th = Mathf.PI * k / K; row[1 + k] = new Vector2(-aIn * Mathf.Cos(th), Hc * Mathf.Sin(th) * (0.97f + 0.03f * Hf(j, k, 3))); }
                row[K + 2] = new Vector2(aIn, -0.8f); return row;
            };
            Func<int, int, int> inCol = (k, j) =>
            {
                float u = (j + 0.5f) / J, light = 1f - 0.55f * Mathf.Sin(u * Mathf.PI), wall = 1f - Mathf.Abs((k + 0.5f) / (K + 2f) - 0.5f) * 0.0f;
                int baseC = (k & 1) == 0 ? 0x7e4a2f : 0x754429;
                return Kit.Shade(baseC, (0.38f + 0.5f * light) * (0.97f + 0.06f * Hf(j, k, 11)) * wall);
            };
            Kit.Shell(inner, track, frs, ringIn, inCol, true);
        }

        // ================================================================ hollow log
        static void BuildHollowLog(Track track, RedwoodDef def, Mesher lit, Mesher inner)
        {
            var frs = Kit.Frames(track, def.logFrom, def.logTo, 1.5f); int J = frs.Length; const int K = 16;
            float corr = 0f; foreach (var fr in frs) corr = Mathf.Max(corr, fr.corridor);
            float a = corr + 0.85f, ro = a + 2.7f;
            Func<Frame, int, Vector2[]> ringIn = (fr, j) =>
            {
                float rr = a - ((j & 1) == 0 ? 0f : 0.32f);                         // rib relief
                var row = new Vector2[K + 3]; row[0] = new Vector2(-rr, -0.8f);
                for (int k = 0; k <= K; k++) { float th = Mathf.PI * k / K; row[1 + k] = new Vector2(-rr * Mathf.Cos(th), rr * Mathf.Sin(th) * 0.99f); }
                row[K + 2] = new Vector2(rr, -0.8f); return row;
            };
            Func<Frame, int, Vector2[]> ringOut = (fr, j) =>
            {
                float R = ro + 1.0f * (Hf(j, 4, 1) - 0.5f) + 1.6f * Mathf.Exp(-j * 0.55f) + 1.0f * Mathf.Exp(-(J - 1 - j) * 0.9f);
                var row = new Vector2[K + 3]; row[0] = new Vector2(-R, -1.9f);
                for (int k = 0; k <= K; k++) { float th = Mathf.PI * k / K, w = 1f + (Hf(j, k, 9) - 0.5f) * 0.1f; row[1 + k] = new Vector2(-R * Mathf.Cos(th) * w, 0.8f + R * Mathf.Sin(th) * 0.96f * w); }
                row[K + 2] = new Vector2(R, -1.9f); return row;
            };
            Func<int, int, int> inCol = (k, j) =>
            {
                float u = (j + 0.5f) / J, light = 1f - 0.5f * Mathf.Sin(u * Mathf.PI); bool rib = (j & 1) == 0;
                int baseC = rib ? 0x9a5c38 : 0x7a4830;
                if (k == 0 || k == K + 1) baseC = 0x4e3020;
                return Kit.Shade(baseC, (0.5f + 0.5f * light) * (((k & 1) == 0 ? 1.05f : 0.93f)) * (0.95f + 0.1f * Hf(j, k, 13)));
            };
            Func<int, int, int> outCol = (k, j) =>
            {
                int[] pal = (k & 1) == 0 ? RIDGE : FURROW; int col = pal[(int)(Hf(j, k, 17) * pal.Length) % pal.Length];
                if (k > 4 && k < K - 2 && Hf(j / 2, k / 2, 23) > 0.84f) col = Kit.Mix(col, MOSS, 0.55f);
                return col;
            };
            Kit.Shell(inner, track, frs, ringIn, inCol, true);
            Kit.Shell(lit, track, frs, ringOut, outCol, false);
            // broken branch stubs and a few knots on the bark
            for (int q = 0; q < 9; q++)
            {
                int j = 2 + (int)(Hf(q, 1, 31) * (J - 4)), k = 3 + (int)(Hf(q, 2, 31) * (K - 5)); var fr = frs[j]; var row = ringOut(fr, j)[1 + k];
                var P0 = track.PointAt(fr, row.x, row.y); var axis = track.PointAt(fr, 0f, 0.8f); var dir = (P0 - axis).normalized;
                float len = 1.6f + Hf(q, 3, 31) * 2.4f; var P1 = P0 + dir * len + Vector3.up * 0.4f;
                lit.Tube(P0 - dir * 0.4f, P1, 0.55f, 0.26f, 6, 0x6a3a26); lit.Cyl(0.27f, 0.27f, 0.08f, 6, 0xd8a870, new Xf { x = P1.x, y = P1.y, z = P1.z, rx = 0f });
            }
            // the cut ends: concentric growth rings between the inner and outer outlines
            int[] bands = { 0xc89a62, 0xb4864f, 0xcfa56e, 0xa8794a };
            foreach (int j in new[] { 0, J - 1 })
            {
                var fr = frs[j]; var ri = ringIn(fr, j); var ro2 = ringOut(fr, j); Vector3 n = fr.f * (j == 0 ? -1f : 1f);
                for (int q = 0; q < 4; q++)
                    for (int k = 0; k < ri.Length - 1; k++)
                    {
                        Func<int, int, Vector3> P = (qq, kk) => track.PointAt(fr, Mathf.Lerp(ri[kk].x, ro2[kk].x, qq / 4f), Mathf.Lerp(ri[kk].y, ro2[kk].y, qq / 4f));
                        inner.Quad(P(q, k), P(q, k + 1), P(q + 1, k), P(q + 1, k + 1), bands[(q + k / 6) % 4], n);
                    }
            }
        }

        // ================================================================ log ramp: a rolled lip log + stakes where the engine's wedge ends
        static void BuildLogRamp(Track track, RedwoodDef def, Mesher lit)
        {
            TrackRamp rp = null; foreach (var r in track.ramps) if (Mathf.Abs(track.DeltaS(r.s0, def.rampS)) < 4f) rp = r;
            if (rp == null) return;
            var fb = track.FrameAt(rp.s0 + rp.len + 0.5f);
            var pl = track.PointAt(fb, rp.l0 - 0.9f, rp.height - 0.75f); var pr = track.PointAt(fb, rp.l1 + 0.9f, rp.height - 0.75f);
            lit.Tube(pl, pr, 0.85f, 0.85f, 9, 0x8a5636);
            foreach (float lat in new[] { rp.l0 - 1.0f, rp.l1 + 1.0f }) { var p = track.PointAt(fb, lat, rp.height - 1.2f); lit.Tube(p, p + Vector3.up * 2.4f, 0.28f, 0.2f, 6, TIMBER_D); lit.Cone(0.3f, 0.5f, 6, TIMBER_L, new Xf { x = p.x, y = p.y + 2.6f, z = p.z }); }
        }

        // ================================================================ cathedral grove: a ring of giants round the hairpin
        static void BuildGrove(Track track, TerrainField field, RedwoodDef def, Mesher lit)
        {
            float hx = -def.hairX, hz = def.hairZ; int n = 16; float ringR = def.hairR + 25f;
            for (int i = 0; i < n; i++)
            {
                float ang = (float)i / n * 6.2832f + 0.35f, rr = ringR + (Hf(i, 1) - 0.5f) * 8f, x = hx + Mathf.Cos(ang) * rr, z = hz + Mathf.Sin(ang) * rr;
                float R = 4.8f + Hf(i, 2) * 2.4f;
                if (field.NearestClearance(x, z) < R * 1.55f + 1.5f) continue;
                float y = field.Height(x, z) - 0.3f; var c = new Vector3(x, y, z); float H = 82f + Hf(i, 3) * 24f;
                Trunk(lit, c, R, H, 16, 31 + i, 0.28f, 3 + i % 3, false, i % 5 == 0 ? (int)(Hf(i, 6) * 14f) : -1);
                Crown(lit, c, H, 1.5f, 31 + i);
            }
        }

        // ================================================================ trestle: heavy timber bents + bracing under the engine's deck
        static void BuildTrestle(Track track, TerrainField field, RedwoodDef def, Mesher lit)
        {
            Vector3 aPrev = Vector3.zero, bPrev = Vector3.zero, aTopPrev = Vector3.zero, bTopPrev = Vector3.zero; bool have = false;
            for (float s = def.bridgeFrom + 3f; s <= def.bridgeTo - 2f; s += 11f)
            {
                var fr = track.FrameAt(s); float half = fr.corridor - 1.5f;
                Vector3 aTop = track.PointAt(fr, -half, -0.75f), bTop = track.PointAt(fr, half, -0.75f);
                var aBot = new Vector3(aTop.x, Mathf.Min(field.Height(aTop.x, aTop.z) - 0.8f, aTop.y - 2f), aTop.z); var bBot = new Vector3(bTop.x, Mathf.Min(field.Height(bTop.x, bTop.z) - 0.8f, bTop.y - 2f), bTop.z);
                Beam(lit, aBot, aTop, 0.95f, 0.95f, TIMBER_D); Beam(lit, bBot, bTop, 0.95f, 0.95f, TIMBER_D);
                Beam(lit, aTop + Vector3.down * 0.15f, bTop + Vector3.down * 0.15f, 0.7f, 0.7f, TIMBER);                               // cap beam under the deck
                Vector3 aL = Vector3.Lerp(aBot, aTop, 0.3f), bL = Vector3.Lerp(bBot, bTop, 0.3f), aH = Vector3.Lerp(aBot, aTop, 0.88f), bH = Vector3.Lerp(bBot, bTop, 0.88f);
                Beam(lit, aL, bH, 0.42f, 0.42f, TIMBER_L); Beam(lit, bL, aH, 0.42f, 0.42f, TIMBER_L); Beam(lit, aL, bL, 0.5f, 0.5f, TIMBER);   // X bracing + strut
                if (have)       // diagonal braces between bents, both sides
                {
                    Beam(lit, Vector3.Lerp(aPrev, aTopPrev, 0.35f), Vector3.Lerp(aBot, aTop, 0.92f), 0.38f, 0.38f, TIMBER_L);
                    Beam(lit, Vector3.Lerp(bPrev, bTopPrev, 0.35f), Vector3.Lerp(bBot, bTop, 0.92f), 0.38f, 0.38f, TIMBER_L);
                }
                aPrev = aBot; bPrev = bBot; aTopPrev = aTop; bTopPrev = bTop; have = true;
            }
        }

        // ================================================================ creek, waterfall, rocks
        static void BuildCreek(DecorateContext ctx, Mesher lit, List<GlowPt> mist)
        {
            var track = ctx.track; var group = ctx.group; var creek = TrackExtra.Get<CreekDef>(track.def.terrain.extra, "creek"); if (creek == null) return;
            var env = ctx.field.env; float len = creek.Length; int n = Mathf.CeilToInt(len / 3f);
            var rp = new List<DecoKit.RibbonPt>();
            for (int i = 0; i <= n; i++)
            {
                float dep; Vector2 dir; var p = creek.PointAtU(len * i / n, out dep, out dir);
                float y = CreekBed(env, p.x, p.y, dep) + 0.7f;
                rp.Add(new DecoKit.RibbonPt { x = p.x, y = y, z = p.y, w = creek.half + 0.6f, dx = -dir.y, dz = dir.x });
            }
            var rm = DecoKit.Ribbon(rp, 8f); var rmat = Kit.RippleMaterial(group, 0x7aa896, 0x2a4a3e, 0.6f);
            var river = MeshUtil.Make("creek", group, rm, rmat, false, false); DecoKit.Own(river, rm);
            // waterfall: a sheet laid along the fall segment (follows the ground), with a foam pool and rocks round it
            if (creek.fallFrom >= 0 && creek.fallTo > creek.fallFrom)
            {
                float u0 = creek.CumAt(creek.fallFrom), u1 = creek.CumAt(creek.fallTo); int rows = 8; var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                for (int k = 0; k <= rows; k++)
                {
                    float u = Mathf.Lerp(u0, u1, (float)k / rows), dep; Vector2 dir; var p = creek.PointAtU(u, out dep, out dir);
                    float y = CreekBed(env, p.x, p.y, dep) + 1.0f; float w = creek.half + 0.2f + 0.4f * k / rows;
                    pos.Add(new Vector3(p.x - dir.y * w, y, p.y + dir.x * w)); pos.Add(new Vector3(p.x + dir.y * w, y, p.y - dir.x * w));
                    uv.Add(new Vector2(0f, 1f - (float)k / rows)); uv.Add(new Vector2(1f, 1f - (float)k / rows));
                    if (k < rows) { int a = k * 2; idx.Add(a); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 3); }
                }
                var gm = new Mesh { name = "waterfall" }; gm.SetVertices(pos); gm.SetUVs(0, uv); gm.SetIndices(idx, MeshTopology.Triangles, 0); gm.RecalculateBounds();
                var fmat = DWMaterials.New("Driftwood/Waterfall", "waterfall"); var sheet = MeshUtil.Make("waterfall", group, gm, fmat, false, false); DecoKit.Own(sheet, gm, fmat);
                float dd; Vector2 dr; var foot = creek.PointAtU(u1, out dd, out dr); float fy = CreekBed(env, foot.x, foot.y, dd) + 0.9f;
                for (int k = 0; k < 14; k++) mist.Add(new GlowPt(new Vector3(foot.x + (Hf(k, 1) - 0.5f) * 5f, fy + Hf(k, 2) * 3.2f, foot.y + (Hf(k, 3) - 0.5f) * 5f), k % 3 == 0 ? 0xdbe9e0 : 0x9db8a8, 2.2f + Hf(k, 4) * 2.6f, Hf(k, 5)));
                for (int q = 0; q < 9; q++)       // mossy boulders flanking the fall and the pool
                {
                    float a = q * 0.7f + 0.2f, rr = 3.6f + Hf(q, 1) * 3f; float dd2; Vector2 d2; var pc = creek.PointAtU(Mathf.Lerp(u0, u1, 0.5f), out dd2, out d2);
                    float x = pc.x + Mathf.Cos(a) * rr, z = pc.y + Mathf.Sin(a) * rr, y = ctx.field.Height(x, z) + 0.15f;
                    lit.Add(JitterIco(1, 0.5f, q + 4), new Xf { x = x, y = y, z = z, sx = 1.6f + Hf(q, 2), sy = 1.1f, sz = 1.4f + Hf(q, 3), ry = q }, (px, py, pz) => py > y + 0.4f ? MOSS : 0x6e6858);
                }
            }
            // ferns, sorrel litter and mossy boulders along both banks (the scatter rules only follow the road)
            var bank = new Mesher(); var fernSrc = BuildFerns(); var litSrc = BuildLitter(); var rockSrc = BuildBoulder();
            for (float u = 2f; u < len - 6f; u += 3.4f)
                for (int side = -1; side <= 1; side += 2)
                {
                    float dep; Vector2 dir; var p = creek.PointAtU(u, out dep, out dir); float w0 = 1.8f + dep * 0.35f, off = w0 + 0.4f + Hf(u * 0.37f, side, 1) * 5.5f;
                    float x = p.x - dir.y * off * side, z = p.y + dir.x * off * side, y = ctx.field.Height(x, z) - 0.03f; float h1 = Hf(u * 0.61f, side, 2), h2 = Hf(u * 0.43f, side, 3);
                    var M = Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, h2 * 360f, 0f), Vector3.one * (1.0f + h1 * 0.9f));
                    var tint = new Color(0.9f + h1 * 0.2f, 0.9f + h1 * 0.2f, 0.9f + h1 * 0.2f, 1f);
                    if (h2 < 0.55f) bank.AppendTransformed(fernSrc, M, tint); else if (h2 < 0.9f) bank.AppendTransformed(litSrc, M, tint); else bank.AppendTransformed(rockSrc, M * Matrix4x4.Scale(Vector3.one * 1.3f), tint);
                }
            DecoKit.LitMesh(bank, "creekBank", group, false, true, true);
        }

        // ================================================================ canopy: dark blobs far overhead (cast shadows: patches of light between them)
        static void BuildCanopy(DecorateContext ctx)
        {
            var track = ctx.track; var field = ctx.field; var m = new Mesher(); var b = track.bounds; const float step = 36f; int[] cols = { CANOPY_A, CANOPY_B, CANOPY_C };
            int count = 0;
            for (float x = b.minX - 100f; x <= b.maxX + 100f; x += step)
                for (float z = b.minZ - 100f; z <= b.maxZ + 100f; z += step)
                {
                    int ix = Mathf.RoundToInt(x / step), iz = Mathf.RoundToInt(z / step);
                    float px = x + (Hf(ix, iz, 1) - 0.5f) * 16f, pz = z + (Hf(ix, iz, 2) - 0.5f) * 16f;
                    if (!field.grid.Nearest(px, pz, 125f)) continue;
                    if (Hf(ix, iz, 3) < 0.22f) continue;                                                   // gaps
                    float y = field.Height(px, pz) + 52f + Hf(ix, iz, 4) * 16f, sc = 17f + Hf(ix, iz, 5) * 10f;
                    m.Add(JitterIco(1, 0.4f, count), new Xf { x = px, y = y, z = pz, sx = sc, sy = sc * 0.36f, sz = sc, ry = Hf(ix, iz, 6) * 6f }, cols[(ix * 7 + iz * 3 + 99) % 3]);
                    count++;
                }
            var mesh = m.Build("canopy"); if (mesh == null) return;
            var go = MeshChunker.Make("canopy", ctx.group, mesh, DWMaterials.Lit(true, false), true, false);
        }

        // ================================================================ god-rays (additive crossed quads, the engine's Shaft material), pollen is in Decorate
        static void BuildShafts(DecorateContext ctx, RedwoodDef def)
        {
            int n = def.shafts; if (n <= 0) return; var track = ctx.track; var field = ctx.field;
            var sd = ctx.theme.sky.sunDir; var sun = new Vector3(-sd.x, sd.y, sd.z).normalized; float lx = sun.x / sun.y, lz = sun.z / sun.y;     // horizontal shift per metre of height: toward the sun
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
            for (int k = 0; k < n; k++)
            {
                float s = (k + Hf(k, 9)) / n * track.length; var fr = track.FrameAt(s); int side = k % 2 != 0 ? 1 : -1;
                float lat = side * (fr.corridor + 2f + Hf(k, 3) * 16f), x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
                float y0 = Mathf.Max(field.Height(x, z), fr.pos.y - 0.5f) - 0.3f, H = 46f + Hf(k, 5) * 14f, w = 4.2f + Hf(k, 6) * 4.6f;
                for (int p = 0; p < 2; p++)
                {
                    float ang = p * Mathf.PI / 2f + Hf(k, 7) * 1.2f, dx = Mathf.Cos(ang), dz = Mathf.Sin(ang); int bse = pos.Count;
                    foreach (var hw in new[] { new Vector2(0f, w * 0.5f), new Vector2(H, w * 1.2f) })
                        foreach (int sg in new[] { -1, 1 })
                        {
                            pos.Add(new Vector3(x + dx * hw.y * sg + lx * hw.x, y0 + hw.x, z + dz * hw.y * sg + lz * hw.x));
                            uv.Add(new Vector2(sg > 0 ? 1f : 0f, hw.x / H));
                        }
                    idx.Add(bse); idx.Add(bse + 1); idx.Add(bse + 2); idx.Add(bse + 1); idx.Add(bse + 3); idx.Add(bse + 2);
                }
            }
            var sm = new Mesh { name = "godrays" }; sm.SetVertices(pos); sm.SetUVs(0, uv); sm.SetIndices(idx, MeshTopology.Triangles, 0); sm.RecalculateBounds();
            var smat = DWMaterials.New("Driftwood/Shaft", "godrays"); smat.SetFloat("_Bias", 0.42f);
            var go = MeshUtil.Make("godrays", ctx.group, sm, smat, false, false); DecoKit.Own(go, sm, smat);
        }

        // ================================================================ ground mist: big dim additive sprites hugging the forest floor
        static void BuildMist(DecorateContext ctx, List<GlowPt> mist)
        {
            var track = ctx.track; var field = ctx.field;
            for (int k = 0; k < 90; k++)
            {
                float s = (k + Hf(k, 1)) / 90f * track.length; var fr = track.FrameAt(s); float lat = (Hf(k, 2) - 0.5f) * 2f * (fr.corridor + 26f);
                float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
                mist.Add(new GlowPt(new Vector3(x, field.Height(x, z) + 1.2f + Hf(k, 3) * 2.5f, z), 0x2a3022, 20f + Hf(k, 4) * 16f, Hf(k, 5)));
            }
            Glow.Points(mist, new GlowOptions { twinkle = 0.06f, fogNear = 30f, fogFar = 220f, bias = 0.35f }, ctx.group, "mist");
        }
    }
}
