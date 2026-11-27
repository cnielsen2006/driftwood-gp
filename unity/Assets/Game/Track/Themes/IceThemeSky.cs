// Ice theme: animated penguin colonies (buildPenguins), aurora curtains and the star dome (buildSky).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class IceTheme
    {
        sealed class Penguin { public float x, z, y, rot, sc, ph, ax, az, spd; public bool walk; public Transform tr; }

        static EnvUpdater BuildPenguins(DecorateContext ctx)
        {
            var track = ctx.track; var field = ctx.field; var group = ctx.group; var rng = ctx.rng;
            var mesh = BuildPenguin().Build("penguin"); Kit.Own(group, mesh);
            var mat = DWMaterials.Lit(false, false);
            float L = track.length; var list = new List<Penguin>();
            var cave = TrackExtra.Get<SpanDef>(track.def.extra, "cave"); SectionDef shelf = null;
            foreach (var s in track.def.sections) if (s.style == "shelf") { shelf = s; break; }
            Func<float, bool> skip = s => (cave != null && s > cave.from - 20f && s < cave.to + 20f) || (shelf != null && s > shelf.from - 10f && s < shelf.to + 10f);
            int colonies = 0, tries = 0;
            while (colonies < 16 && tries++ < 400)
            {
                float s = (float)(rng.Next() * L); if (skip(s)) continue;
                var fr = track.FrameAt(s); int side = rng.Next() < 0.5 ? -1 : 1;
                float lat = side * (fr.corridor + 3.5f + (float)rng.Next() * 9f);
                float cx = fr.pos.x + fr.r.x * lat, cz = fr.pos.z + fr.r.z * lat;
                float h = field.Height(cx, cz);
                if (h < 0.6f || field.NearestClearance(cx, cz) < 3f) continue;
                float face = Mathf.Atan2(-fr.r.x * side, -fr.r.z * side);          // Unity-space yaw facing the road
                int n = 3 + (int)(rng.Next() * 3);
                for (int i = 0; i < n; i++)
                {
                    float a = (float)(rng.Next() * Math.PI * 2), r = 0.6f + (float)rng.Next() * 2.2f;
                    float x = cx - Mathf.Cos(a) * r, z = cz + Mathf.Sin(a) * r;   // web: cx + cos(a) r  (x mirrored)
                    var p = new Penguin { x = x, z = z, y = field.Height(x, z) - 0.02f };
                    p.rot = face + ((float)rng.Next() - 0.5f) * 1.6f; p.sc = 0.85f + (float)rng.Next() * 0.45f; p.ph = (float)(rng.Next() * 6.28); p.walk = rng.Next() < 0.45;
                    p.ax = -((float)rng.Next() - 0.5f) * 2f; p.az = ((float)rng.Next() - 0.5f) * 2f; p.spd = 0.25f + (float)rng.Next() * 0.25f;
                    list.Add(p);
                }
                colonies++;
            }
            var root = new GameObject("penguins"); root.transform.SetParent(group, false);
            foreach (var p in list) { var go = MeshUtil.Make("penguin", root.transform, mesh, mat, true, false); p.tr = go.transform; }
            return (dt, t, cam, focus, hasFocus) =>
            {
                for (int i = 0; i < list.Count; i++)
                {
                    var o = list[i];
                    float x = o.x, z = o.z, rot = o.rot, roll = Mathf.Sin(t * 1.3f + o.ph) * 0.05f, bob = 0f;
                    if (o.walk)
                    {
                        float u = Mathf.Sin(t * o.spd + o.ph), du = Mathf.Cos(t * o.spd + o.ph);
                        x += o.ax * u * 2.4f; z += o.az * u * 2.4f;
                        rot = Mathf.Atan2(o.ax * du, o.az * du);
                        roll = Mathf.Sin(t * 7f + o.ph) * 0.24f; bob = Mathf.Abs(Mathf.Sin(t * 7f + o.ph)) * 0.08f;
                    }
                    o.tr.SetPositionAndRotation(new Vector3(x, o.y + bob, z), Quaternion.Euler(0f, rot * Mathf.Rad2Deg, -roll * Mathf.Rad2Deg));
                    o.tr.localScale = Vector3.one * o.sc;
                }
            };
        }

        // ---------------------------------------------------------------- sky extras: aurora curtains + stars
        static EnvUpdater BuildSky(DecorateContext ctx)
        {
            var track = ctx.track; var group = ctx.group; var b = track.bounds;
            float cxU = (b.minX + b.maxX) / 2f, cz = (b.minZ + b.maxZ) / 2f;                // Unity-space centre; web x = -x
            var curtains = new[]
            {
                new { a0 = -2.6f, a1 = -0.9f, r = 760f, y0 = 70f, h = 260f, seed = 0.2f, cols = new[] { 0x39ffa8, 0x34c6ff, 0xa862ff } },
                new { a0 = -1.2f, a1 = 0.5f, r = 820f, y0 = 90f, h = 300f, seed = 0.7f, cols = new[] { 0x6affc0, 0x4db2ff, 0xd070ff } },
                new { a0 = 1.4f, a1 = 3.0f, r = 780f, y0 = 80f, h = 250f, seed = 1.3f, cols = new[] { 0x39ff8a, 0x3ad8ff, 0x9a5cff } },
                new { a0 = 3.2f, a1 = 4.6f, r = 800f, y0 = 100f, h = 280f, seed = 1.9f, cols = new[] { 0x7affd0, 0x42a8ff, 0xc060ff } },
            };
            foreach (var c in curtains)
            {
                const int N = 48; var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                for (int i = 0; i <= N; i++)
                {
                    float u = (float)i / N, ang = c.a0 + (c.a1 - c.a0) * u;
                    float wig = Mathf.Sin(u * 9f + c.seed * 5f) * 40f + Mathf.Sin(u * 23f + c.seed) * 12f;
                    float rr = c.r + wig, x = cxU - Mathf.Cos(ang) * rr, z = cz + Mathf.Sin(ang) * rr;
                    float yb = c.y0 + Mathf.Sin(u * 6f + c.seed * 3f) * 22f;
                    pos.Add(new Vector3(x, yb, z)); pos.Add(new Vector3(x - Mathf.Cos(ang) * 40f, yb + c.h, z + Mathf.Sin(ang) * 40f));
                    uv.Add(new Vector2(u, 0f)); uv.Add(new Vector2(u, 1f));
                    if (i < N) { int a = i * 2; idx.Add(a); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 3); idx.Add(a + 2); }
                }
                var mesh = new Mesh { name = "aurora" }; mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0); mesh.bounds = new Bounds(new Vector3(cxU, 200f, cz), new Vector3(4000f, 4000f, 4000f));
                Kit.Own(group, mesh);
                MeshUtil.Make("aurora", group, mesh, Kit.AuroraMaterial(group, c.cols, c.seed, 0.95f), false, false);
            }
            // stars on a dome that follows the camera
            var sp = new List<Vector3>();
            for (int i = 0; i < 360; i++)
            {
                double u = Hash3(i, 1.3, 7.7), v = Hash3(i + 500, 1.3, 7.7), th = u * Math.PI * 2, y = 0.12 + v * 0.88, r = Math.Sqrt(1 - y * y);
                sp.Add(new Vector3(-(float)(Math.Cos(th) * r * 1500), (float)(y * 1500), (float)(Math.Sin(th) * r * 1500)));
            }
            var stars = Kit.FlatPoints(group, sp, 0xeaf0ff, 2.4f, 0.8f, "stars");
            return (dt, t, cam, focus, hasFocus) => { if (cam != null) stars.transform.position = cam.transform.position; };
        }
    }
}
