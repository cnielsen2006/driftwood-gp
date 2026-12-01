// Minigolf theme: decorate. Everything solid is merged into ONE lit mesh (chunked by MeshChunker): the windmill (the road runs through its base; the sails are a separate
// object turned by an updater), the hollow-log tunnel, the castle gate, the garden fence + hedge round the course, the giant landmarks, the grass-blade fringe along the
// paving-stone paths and the lily pads. Driven by TrackDef.extra["minigolf"] (MiniGolfDef).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class MiniGolfTheme
    {
        static readonly Color White = Color.white;

        static void Decorate(DecorateContext ctx)
        {
            var group = ctx.group; var track = ctx.track;
            var def = TrackExtra.Get<MiniGolfDef>(track.def.extra, "minigolf"); if (def == null) return;
            var lit = new Mesher();
            foreach (var p in def.pieces)
            {
                switch (p.kind)
                {
                    case "windmill": BuildWindmill(ctx, lit, p.s); break;
                    case "log": BuildLog(track, lit, p.s, p.len); break;
                    case "castle": BuildCastle(track, lit, p.s); break;
                    case "ducks": PlaceDucks(ctx, lit, p); break;
                    default: PlaceGiant(ctx, lit, p); break;
                }
            }
            BuildLawn(ctx);
            BuildFence(ctx, lit);
            BuildFringe(ctx, lit, def);
            BuildLilies(ctx, lit, def);
            var mesh = lit.Build("minigolf_lit");
            if (mesh != null) MeshChunker.Make("minigolf_lit", group, mesh, DWMaterials.Lit(true, false), true, false);
        }

        /// <summary>An endless flat lawn just under the flat garden terrain, so the water plane never shows beyond the edge of the terrain mesh.</summary>
        static void BuildLawn(DecorateContext ctx)
        {
            var b = ctx.track.bounds; const float H = 6000f; var col = Hex.Linear(0x2d8441);
            var q = new Mesh { name = "lawn" };
            q.SetVertices(new[] { new Vector3(-H, 0f, -H), new Vector3(H, 0f, -H), new Vector3(-H, 0f, H), new Vector3(H, 0f, H) });
            q.SetNormals(new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up }); q.SetColors(new[] { col, col, col, col });
            q.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0); q.bounds = new Bounds(Vector3.zero, new Vector3(2f * H, 1f, 2f * H));
            Kit.Own(ctx.group, q);
            var go = MeshUtil.Make("lawn", ctx.group, q, DWMaterials.Lit(false, false), false, false);
            go.transform.position = new Vector3((b.minX + b.maxX) / 2f, 0.9f, (b.minZ + b.maxZ) / 2f);
        }

        static Matrix4x4 FrameMatrix(Frame fr) { return Matrix4x4.TRS(fr.pos, Quaternion.Euler(0f, Mathf.Atan2(fr.f.x, fr.f.z) * Mathf.Rad2Deg, 0f), Vector3.one); }

        // ---------------------------------------------------------------- giant landmarks at web (x, z)
        static void PlaceGiant(DecorateContext ctx, Mesher lit, MgPiece p)
        {
            var field = ctx.field; float ux = Coord.X(p.x);
            float gy = Mathf.Min(field.Height(ux, p.z), Mathf.Min(field.Height(ux + 6f, p.z), field.Height(ux - 6f, p.z + 6f)));
            var pos = new Vector3(ux, gy - 0.25f, p.z); float yaw = Coord.Angle(p.yaw) * Mathf.Rad2Deg; float sc = p.scale;
            Mesher src = null;
            switch (p.kind)
            {
                case "cupflag": src = BuildFlagCup(p.scale, p.h); sc = 1f; break;
                case "bigball": src = new Mesher(); BigBall(src, 0f, 0f, 5.2f, 0xffffff, 7); BigBall(src, 8.2f, 3.6f, 1.6f, 0xff9a2a, 9); break;
                case "putter": src = BuildPutter(); sc = p.scale * 1.35f; break;
                case "scorecard": src = BuildScorecard(); break;
                case "pencil": src = BuildPencil(); break;
                case "cone": src = BuildIceCream(); break;
                case "can": src = BuildCan(); break;
                case "sneaker": src = BuildSneaker(); break;
                case "tee": src = BuildTee(); break;
                case "lighthouse":
                    {
                        float lampY; src = BuildLighthouse(sc, out lampY);
                        var beams = new Mesher();
                        beams.Box(2.2f, 1.6f, 34f, 0xfff7b8, new Xf { z = 18f }); beams.Box(2.2f, 1.6f, 34f, 0xfff7b8, new Xf { z = -18f });
                        var go = DecoKit.GlowMesh(beams, "beacon", ctx.group);
                        if (go != null)
                        {
                            var at = pos + Vector3.up * lampY * sc; go.transform.position = at;
                            ctx.updaters.Add((dt, t, cam, focus, hasFocus) => { go.transform.rotation = Quaternion.Euler(0f, t * 55f, 0f); });
                        }
                        break;
                    }
            }
            if (src != null) lit.AppendTransformed(src, Matrix4x4.TRS(pos, Quaternion.Euler(0f, yaw, 0f), Vector3.one * sc), White);
        }

        /// <summary>Two rubber ducks floating in the pond at the piece's position.</summary>
        static void PlaceDucks(DecorateContext ctx, Mesher lit, MgPiece p)
        {
            var duck = BuildDuck(); float ux = Coord.X(p.x);
            Vector2[] offs = { new Vector2(14f, 12f) * p.scale, new Vector2(-10f, -16f) * p.scale };
            for (int i = 0; i < offs.Length; i++)
            {
                var pos = new Vector3(ux - offs[i].x, -0.15f, p.z + offs[i].y);
                lit.AppendTransformed(duck, Matrix4x4.TRS(pos, Quaternion.Euler(0f, 40f + i * 130f + p.yaw * 20f, 0f), Vector3.one * (0.9f + 0.25f * i) * p.scale), White);
            }
        }

        static void BuildLilies(DecorateContext ctx, Mesher lit, MiniGolfDef def)
        {
            var field = ctx.field; var rng = new Rng(901); var m = new Mesher();
            foreach (var pond in def.ponds)
            {
                int placed = 0, tries = 0;
                while (placed < 11 && tries++ < 200)
                {
                    float a = (float)(rng.Next() * Math.PI * 2), r = (float)Math.Sqrt(rng.Next()) * pond.r * 0.78f;
                    float x = Coord.X(pond.x) + Mathf.Cos(a) * r, z = pond.z + Mathf.Sin(a) * r;
                    if (field.Height(x, z) > -0.5f || field.NearestClearance(x, z) < 5f) continue;
                    float rad = 1.6f + (float)rng.Next() * 1.8f;
                    m.Cyl(rad, rad, 0.12f, 9, (placed & 1) == 0 ? 0x3fae4a : 0x4cc055, new Xf { x = x, y = 0.1f, z = z });
                    if (placed % 3 == 0) { m.Cone(0.55f, 0.9f, 6, 0xff7fb0, new Xf { x = x, y = 0.55f, z = z }); m.Cone(0.55f, 0.9f, 6, 0xffb3d1, new Xf { x = x + 0.2f, y = 0.5f, z = z + 0.1f, ry = 0.5f }); }
                    placed++;
                }
            }
            lit.AppendTransformed(m, Matrix4x4.identity, White);
        }

        /// <summary>Tall grass blades along both sides of the paving-stone path sections.</summary>
        static void BuildFringe(DecorateContext ctx, Mesher lit, MiniGolfDef def)
        {
            var track = ctx.track; var field = ctx.field; var src = BuildBlades(); var rng = new Rng(311);
            foreach (var span in def.paths)
                for (float s = span.from + 3f; s < span.to - 3f; s += 5.5f + (float)rng.Next() * 2f)
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (rng.Next() < 0.2) continue;
                        var fr = track.FrameAt(s); float lat = side * (fr.corridor + 0.9f + (float)rng.Next() * 2.8f);
                        float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat; float y = field.Height(x, z) - 0.05f;
                        float sc = 0.9f + (float)rng.Next() * 0.6f;
                        lit.AppendTransformed(src, Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(0f, (float)rng.Next() * 360f, 0f), Vector3.one * sc), White);
                    }
        }

        // ---------------------------------------------------------------- garden fence + hedge round the course
        static void BuildFence(DecorateContext ctx, Mesher lit)
        {
            var track = ctx.track; var field = ctx.field; var b = track.bounds;
            float cx = (b.minX + b.maxX) / 2f, cz = (b.minZ + b.maxZ) / 2f; const int N = 190; const float SD = 8f;
            var pts = new Vector3[N];
            for (int i = 0; i < N; i++)
            {
                float a = i / (float)N * Mathf.PI * 2f, dx = Mathf.Cos(a), dz = Mathf.Sin(a), r = 60f;
                while (r < 1200f && field.Sdf(cx + dx * r, cz + dz * r) >= SD) r += 6f;
                float r0 = r - 6f, r1 = r;
                for (int k = 0; k < 8; k++) { float rm = (r0 + r1) / 2f; if (field.Sdf(cx + dx * rm, cz + dz * rm) < SD) r1 = rm; else r0 = rm; }
                float x = cx + dx * r1, z = cz + dz * r1; pts[i] = new Vector3(x, field.Height(x, z), z);
            }
            int[] hedge = { 0x2f7a35, 0x358a3c, 0x2a6e31, 0x3d9443 };
            for (int i = 0; i < N; i++)
            {
                Vector3 p0 = pts[i], p1 = pts[(i + 1) % N]; Vector3 d = p1 - p0; d.y = 0f; float len = d.magnitude; if (len < 0.1f) continue; Vector3 dn = d / len;
                Vector3 outv = new Vector3(dn.z, 0f, -dn.x);                                        // one side of the fence line
                Vector3 mid = (p0 + p1) * 0.5f; if (Vector3.Dot(outv, mid - new Vector3(cx, 0f, cz)) < 0f) outv = -outv;     // pointing away from the course
                // pickets: a white board with a pointed top
                int n = Mathf.Max(2, Mathf.RoundToInt(len / 1.6f));
                for (int k = 0; k < n; k++)
                {
                    float u0 = k / (float)n, u1 = (k + 0.78f) / (float)n; Vector3 q0 = Vector3.Lerp(p0, p1, u0), q1 = Vector3.Lerp(p0, p1, u1);
                    float h = 6.2f + (float)Hash3(i, k, 2) * 0.5f; int col = (k & 1) != 0 ? 0xfbfaf4 : 0xf1efe3;
                    Vector3 a0 = q0 + Vector3.down * 0.4f, a1 = q1 + Vector3.down * 0.4f;
                    m_Quad(lit, a0, a1, q0 + Vector3.up * h, q1 + Vector3.up * h, col, -outv);
                    lit.Tri(q0 + Vector3.up * h, q1 + Vector3.up * h, Vector3.Lerp(q0, q1, 0.5f) + Vector3.up * (h + 1.2f), col);
                    lit.Tri(q0 + Vector3.up * h, Vector3.Lerp(q0, q1, 0.5f) + Vector3.up * (h + 1.2f), q1 + Vector3.up * h, col);
                }
                // two rails + a post at every node
                lit.Box(len + 0.3f, 0.7f, 0.35f, 0xd9d3bf, new Xf { x = mid.x - outv.x * 0.25f, y = mid.y + 1.8f, z = mid.z - outv.z * 0.25f, ry = Mathf.Atan2(dn.x, dn.z) });
                lit.Box(len + 0.3f, 0.7f, 0.35f, 0xd9d3bf, new Xf { x = mid.x - outv.x * 0.25f, y = mid.y + 4.4f, z = mid.z - outv.z * 0.25f, ry = Mathf.Atan2(dn.x, dn.z) });
                lit.Box(0.9f, 7.6f, 0.9f, 0xffffff, new Xf { x = p0.x, y = p0.y + 3.4f, z = p0.z });
                lit.Sphere(0.62f, 0xe8332c, new Xf { x = p0.x, y = p0.y + 7.9f, z = p0.z }, 6, 4);
                // the hedge behind it
                Vector3 hp = mid + outv * 4.2f; hp.y = field.Height(hp.x, hp.z);
                lit.Box(len + 1.2f, 11f, 5.4f, hedge[i & 3], new Xf { x = hp.x, y = hp.y + 5.1f, z = hp.z, ry = Mathf.Atan2(dn.x, dn.z) });
                lit.Ico(3.4f, hedge[(i + 1) & 3], new Xf { x = hp.x, y = hp.y + 11.2f, z = hp.z, sx = 1.5f, sy = 0.75f, sz = 0.9f, ry = Mathf.Atan2(dn.x, dn.z) }, 0);
            }
        }

        static void m_Quad(Mesher m, Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11, int hex, Vector3 n) { m.Quad(p00, p10, p01, p11, hex, n); m.Quad(p00, p10, p01, p11, hex, -n); }

        // ---------------------------------------------------------------- windmill: the road runs through its base
        static void BuildWindmill(DecorateContext ctx, Mesher lit, float s0)
        {
            var track = ctx.track; var fr = track.FrameAt(s0); var group = ctx.group;
            float W = fr.corridor + 2.7f, D = 18f;
            const int BRICK = 0xd4503a, BRICK2 = 0xbd4230, WHITE = 0xf8f2e2, CREAM = 0xf7eed6, BLUE = 0x2f6fd0, WOOD = 0x6b4a2e, DARK = 0x3b2a22, ROOF = 0xa8261f, CLOTH = 0xfbf5e4;
            var m = new Mesher();
            foreach (int sg in new[] { -1, 1 })
            {
                float cx = sg * (W + 7f);
                m.Box(14f, 17.5f, D, BRICK, new Xf { x = cx, y = 4.75f });
                m.Box(4.4f, 4.4f, D - 0.2f, BRICK2, new Xf { x = sg * (W - 0.3f), y = 9f, rz = Mathf.PI / 4 });
                foreach (int fz in new[] { -1, 1 })
                {
                    m.Box(4.8f, 6.4f, 0.4f, WHITE, new Xf { x = cx, y = 7.6f, z = fz * (D / 2 + 0.1f) });
                    m.Box(3.8f, 5.4f, 0.5f, 0x27406a, new Xf { x = cx, y = 7.6f, z = fz * (D / 2 + 0.15f) });
                }
                m.Box(0.5f, 8f, D + 0.4f, WHITE, new Xf { x = sg * (W + 14f), y = 4.2f });
            }
            m.Box(2 * W + 0.4f, 4.5f, D, BRICK2, new Xf { y = 11.25f });
            m.Box(2 * (W + 14f) + 0.8f, 0.9f, D + 1.2f, WHITE, new Xf { y = 13.95f });
            Func<float, float> hs = y => 15.5f - 6f * (y - 13.5f) / 27.5f;
            const float R2 = 1.41421f;
            m.Cyl(9.5f * R2, 15.5f * R2, 27.5f, 4, CREAM, new Xf { y = 27.25f, ry = Mathf.PI / 4 });
            m.Cyl((hs(20f) + 0.35f) * R2, (hs(20f) + 0.35f) * R2, 1.4f, 4, BLUE, new Xf { y = 20f, ry = Mathf.PI / 4 });
            m.Cyl((hs(34f) + 0.35f) * R2, (hs(34f) + 0.35f) * R2, 1.4f, 4, BLUE, new Xf { y = 34f, ry = Mathf.PI / 4 });
            float hw26 = hs(26f);
            foreach (int sg in new[] { -1, 1 })
            {
                m.Box(4.2f, 6f, 0.4f, WHITE, new Xf { y = 25f, z = sg * (hw26 + 0.1f) }); m.Box(3.2f, 5f, 0.5f, 0x27406a, new Xf { y = 25f, z = sg * (hw26 + 0.15f) });
                m.Box(0.4f, 6f, 4.2f, WHITE, new Xf { y = 25f, x = sg * (hw26 + 0.1f) }); m.Box(0.5f, 5f, 3.2f, 0x27406a, new Xf { y = 25f, x = sg * (hw26 + 0.15f) });
            }
            m.Box(2f * 11.6f + 1.4f, 0.8f, 2f * 11.6f + 1.4f, WHITE, new Xf { y = 41.4f });
            m.Cone(16.8f, 12f, 4, ROOF, new Xf { y = 47.4f, ry = Mathf.PI / 4 });
            m.Sphere(0.9f, 0xffd24a, new Xf { y = 53.9f }, 6, 5);
            float hubY = 30f, hubZ = -(hs(30f) + 5f);
            m.Box(1.9f, 1.9f, 5.2f, DARK, new Xf { y = hubY, z = hubZ + 2.5f });
            lit.AppendTransformed(m, FrameMatrix(fr), White);

            // the sails (turned by the updater)
            var arm = new Mesher();
            arm.Box(0.9f, 21f, 0.9f, WOOD, new Xf { y = 10.5f });
            arm.Box(0.5f, 14.2f, 0.5f, WOOD, new Xf { x = 5.8f, y = 13.1f, z = 0.2f });
            arm.Box(5.4f, 0.5f, 0.5f, WOOD, new Xf { x = 3.1f, y = 6.0f, z = 0.2f });
            arm.Box(5.4f, 0.5f, 0.5f, WOOD, new Xf { x = 3.1f, y = 20.2f, z = 0.2f });
            for (int r = 0; r < 5; r++) arm.Box(5.4f, 0.3f, 0.4f, WOOD, new Xf { x = 3.1f, y = 8.4f + r * 2.7f, z = 0.2f });
            arm.Box(5.2f, 13.8f, 0.14f, CLOTH, new Xf { x = 3.1f, y = 13.1f, z = 0.35f });
            arm.Box(5.2f, 2.2f, 0.18f, 0xe8332c, new Xf { x = 3.1f, y = 18.9f, z = 0.4f });
            var sails = new Mesher();
            for (int i = 0; i < 4; i++) sails.AppendTransformed(arm, Matrix4x4.Rotate(Quaternion.Euler(0f, 0f, i * 90f)), White);
            sails.Cyl(2.4f, 2.4f, 2.2f, 10, 0xe8332c, new Xf { rx = Mathf.PI / 2 });
            sails.Cone(1.7f, 2.4f, 8, 0xffd24a, new Xf { z = -1.9f, rx = -Mathf.PI / 2 });
            var mesh = sails.Build("windmill_sails"); if (mesh == null) return;
            Kit.Own(group, mesh);
            var go = MeshUtil.Make("windmill_sails", group, mesh, DWMaterials.Lit(true, false), true, false);
            Matrix4x4 fm = FrameMatrix(fr); Vector3 hub = fm.MultiplyPoint3x4(new Vector3(0f, hubY, hubZ)); Quaternion baseRot = Quaternion.Euler(0f, Mathf.Atan2(fr.f.x, fr.f.z) * Mathf.Rad2Deg, 0f);
            go.transform.SetPositionAndRotation(hub, baseRot);
            ctx.updaters.Add((dt, t, cam, focus, hasFocus) => { go.transform.rotation = baseRot * Quaternion.Euler(0f, 0f, t * 24f); });
        }

        // ---------------------------------------------------------------- hollow log tunnel over the road
        static void BuildLog(Track track, Mesher lit, float s0, float len)
        {
            const float step = 1.5f; const int K = 14; const float HI = 11.5f, T = 1.9f;
            var frs = Kit.Frames(track, s0, s0 + len, step); int J = frs.Length;
            Func<Frame, int, float, Vector2[]> ring = (fr, j, th) =>
            {
                float a = fr.corridor + 2.6f + th, hgt = HI + th * 0.9f; var row = new Vector2[K + 3];
                row[0] = new Vector2(-a, -3f);
                for (int k = 0; k <= K; k++)
                {
                    float ang = (float)k / K * Mathf.PI; float w = 1f + ((float)Hash3(j, k, 7) - 0.5f) * (th > 0f ? 0.07f : 0.025f) * ((k == 0 || k == K) ? 0f : 1f);
                    row[k + 1] = new Vector2(-a * Mathf.Cos(ang) * w, hgt * Mathf.Sin(ang) * w);
                }
                row[K + 2] = new Vector2(a, -3f);
                return row;
            };
            var inner = new Mesher(); var outer = new Mesher();
            Func<int, int, int> inCol = (k, j) => Kit.Mix(0x5b3b20, 0x7d5632, (float)Hash3(j, k, 11)) ;
            Func<int, int, int> outCol = (k, j) =>
            {
                if ((j % 9) == 0) return 0x6b4222;
                if (k >= 3 && k <= K - 1 && Hash3(j / 2, k, 3) < 0.13) return Kit.Mix(0x5e9a3f, 0x7ab648, (float)Hash3(j, k, 5));
                return Kit.Mix(0x8a5a2f, 0xa06c3a, (float)Hash3(j, k, 9));
            };
            Kit.Shell(inner, track, frs, (fr, j) => ring(fr, j, 0f), inCol, true);
            Kit.Shell(outer, track, frs, (fr, j) => ring(fr, j, T), outCol, false);
            foreach (int end in new[] { 0, J - 1 })
            {
                var fr = frs[end]; var ri = ring(fr, end, 0f); var ro = ring(fr, end, T); Vector3 n = fr.f * (end == 0 ? -1f : 1f);
                for (int k = 0; k < ri.Length - 1; k++)
                {
                    int col = (k & 1) != 0 ? 0xe2b47a : 0xcf9a5e; if (k == 0 || k == ri.Length - 2) col = 0x8a5a2f;
                    outer.Quad(track.PointAt(fr, ri[k].x, ri[k].y), track.PointAt(fr, ri[k + 1].x, ri[k + 1].y), track.PointAt(fr, ro[k].x, ro[k].y), track.PointAt(fr, ro[k + 1].x, ro[k + 1].y), col, n);
                }
            }
            // branch stubs on the top
            for (int i = 1; i <= 3; i++)
            {
                var fr = frs[Mathf.Min(J - 1, i * J / 4)]; int sg = (i & 1) != 0 ? 1 : -1;
                Vector3 b0 = track.PointAt(fr, sg * 4f, HI * 0.97f + T * 0.9f - 0.4f), b1 = b0 + new Vector3(fr.r.x * sg * 2.8f, 3.4f, fr.r.z * sg * 2.8f);
                outer.Tube(b0, b1, 0.9f, 0.45f, 6, 0x7a4c2a); outer.Ico(1.5f, 0x5fae45, new Xf { x = b1.x, y = b1.y + 0.6f, z = b1.z }, 1);
            }
            lit.AppendTransformed(inner, Matrix4x4.identity, White); lit.AppendTransformed(outer, Matrix4x4.identity, White);
        }

        // ---------------------------------------------------------------- castle gate over the road
        static void BuildCastle(Track track, Mesher lit, float s0)
        {
            var fr = track.FrameAt(s0); float inner = fr.corridor + 3.1f, T = inner + 7f;
            const int STONE = 0xe9d9ad, STONE2 = 0xd3bf86, ROOF = 0xd23b3b, DARK = 0x2a2f45, RED = 0xe8332c;
            var m = new Mesher();
            foreach (int sg in new[] { -1, 1 })
            {
                float cx = sg * T;
                m.Cyl(7.1f, 7.7f, 36f, 14, STONE, new Xf { x = cx, y = 16f });
                m.Cyl(8.0f, 8.0f, 1.4f, 14, STONE2, new Xf { x = cx, y = 31.8f });
                m.Cyl(7.9f, 7.9f, 1.0f, 14, STONE2, new Xf { x = cx, y = 8.5f });
                m.Cone(9.0f, 13f, 14, sg < 0 ? ROOF : 0x2f6fd0, new Xf { x = cx, y = 41.5f });
                m.Tube(new Vector3(cx, 47f, 0f), new Vector3(cx, 56f, 0f), 0.22f, 0.14f, 5, 0xf2f2f2); m.Sphere(0.5f, 0xffd24a, new Xf { x = cx, y = 56.2f }, 6, 4);
                Vector3 a = new Vector3(cx, 55.5f, 0f), b = new Vector3(cx, 51.5f, 0f), c = new Vector3(cx - sg * 6.2f, 53.5f, 0.5f);
                m.Tri(a, b, c, 0xffd24a); m.Tri(a, c, b, 0xffd24a);
                m.Box(0.7f, 3.8f, 2.0f, DARK, new Xf { x = cx - sg * 7.05f, y = 13f }); m.Box(0.7f, 3.8f, 2.0f, DARK, new Xf { x = cx - sg * 7.05f, y = 22f }); m.Box(0.7f, 3.8f, 2.0f, DARK, new Xf { x = cx - sg * 7.05f, y = 28.5f });
                foreach (int fz in new[] { -1, 1 }) { m.Box(1.2f, 3.4f, 0.7f, DARK, new Xf { x = cx, y = 16f, z = fz * 7.1f }); m.Box(1.2f, 3.4f, 0.7f, DARK, new Xf { x = cx, y = 25f, z = fz * 7.1f }); }
                m.Box(4.2f, 4.2f, 6.8f, STONE2, new Xf { x = sg * (inner - 0.2f), y = 9f, rz = Mathf.PI / 4 });
            }
            m.Box(2f * (T - 5f), 10.5f, 7f, STONE, new Xf { y = 14.25f });
            for (int i = 0; i < 7; i++) m.Box(2.8f, 2.4f, 7.2f, STONE, new Xf { x = -(T - 9f) + i * 2f * (T - 9f) / 6f, y = 20.7f });
            foreach (int fz in new[] { -1, 1 })
            {
                m.Box(9f, 4.4f, 0.35f, RED, new Xf { y = 14.6f, z = fz * 3.65f }); m.Box(9.8f, 0.5f, 0.45f, 0xffd24a, new Xf { y = 17.0f, z = fz * 3.65f }); m.Box(9.8f, 0.5f, 0.45f, 0xffd24a, new Xf { y = 12.2f, z = fz * 3.65f });
                m.Box(2.2f, 2.2f, 0.45f, 0xffd24a, new Xf { y = 14.6f, z = fz * 3.7f, rz = Mathf.PI / 4 });
            }
            for (float x = -12f; x <= 12.01f; x += 1.5f) m.Box(0.34f, 2.4f, 0.34f, DARK, new Xf { x = x, y = 7.8f, z = -1.2f });
            m.Box(25f, 0.3f, 0.36f, DARK, new Xf { y = 8.5f, z = -1.2f }); m.Box(25f, 0.3f, 0.36f, DARK, new Xf { y = 7.2f, z = -1.2f });
            lit.AppendTransformed(m, FrameMatrix(fr), White);
        }
    }
}
