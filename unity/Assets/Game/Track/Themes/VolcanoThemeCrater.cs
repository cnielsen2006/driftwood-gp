// Volcano theme: crater lava lake + glow halo, swelling smoke plume, GPU eruption bombs (buildCrater) and glowing cracks in the road (buildRoadCracks).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class VolcanoTheme
    {
        static void BuildCrater(DecorateContext ctx)
        {
            var group = ctx.group; var track = ctx.track; var field = ctx.field;
            var Vd = TrackExtra.Get<VolcanoDef>(track.def.terrain.extra, "volcano"); if (Vd == null) return;
            Vector2 c = Coord.P(Vd.cx, Vd.cz); float cx = c.x, cz = c.y, cr = Vd.craterR;
            float cy = field.Height(cx, cz);
            // lava lake in the crater
            var lakeMat = Kit.LavaMaterial(group, 0.05f, 1.0f, 1.15f, true, 0xffe070, 0xff5a14, 0x3a120c);
            var lakeMesh = Hazards.DiscMesh(cr * 0.78f, 24, 0f, "craterLava"); Kit.Own(group, lakeMesh);
            var lake = MeshUtil.Make("craterLava", group, lakeMesh, lakeMat, false, false); lake.transform.position = new Vector3(cx, cy + 2.4f, cz);
            // big glow over the crater + haze (web: x + 6 -> Unity x - 6)
            Kit.Glow(group, new[]
            {
                new GlowPt { x = cx, y = cy + 14, z = cz, color = 0xff5a1a, size = 70, phase = 0.1f },
                new GlowPt { x = cx, y = cy + 40, z = cz, color = 0xff3a10, size = 120, phase = 0.6f },
                new GlowPt { x = cx - 6, y = cy + 90, z = cz - 6, color = 0xb02a10, size = 140, phase = 0.3f },
            }, "craterGlow", 0.1f, 400f, 3000f);

            // smoke plume: lit blobs rising and swelling in the wind
            const int N = 26;
            var pm = new Mesher(); pm.Add(Prim.Jitter(Prim.IcoRaw(1f, 1), 0.35f, 21), default(Xf), 0xffffff);
            var plumeMesh = pm.Build("plume"); Kit.Own(group, plumeMesh);
            var plumeMat = DWMaterials.Lit(false, false);
            var blobs = new Transform[N]; var seeds = new float[N, 5]; var mpb = new MaterialPropertyBlock(); var rends = new MeshRenderer[N];
            var plumeGroup = new GameObject("plume"); plumeGroup.transform.SetParent(group, false);
            for (int i = 0; i < N; i++)
            {
                seeds[i, 0] = (float)i / N; seeds[i, 1] = (float)(Hash3(i, 1, 1) * 6.28); seeds[i, 2] = (float)((Hash3(i, 2, 2) - 0.5) * 14); seeds[i, 3] = (float)((Hash3(i, 3, 3) - 0.5) * 14);
                var go = MeshUtil.Make("blob", plumeGroup.transform, plumeMesh, plumeMat, false, false); blobs[i] = go.transform; rends[i] = go.GetComponent<MeshRenderer>();
            }
            Color pa = Hex.Linear(0x2b2326), pb = Hex.Linear(0x6f6468), pc = Hex.Linear(0x8a3418);
            ctx.updaters.Add((dt, t, cam, focus, hasFocus) =>
            {
                for (int i = 0; i < N; i++)
                {
                    float ph = seeds[i, 0], rx = seeds[i, 1], ox = seeds[i, 2], oz = seeds[i, 3];
                    float u = (t / 26f + ph) % 1f;
                    float sc = (9f + 44f * Mathf.Pow(u, 0.8f)) * (1f - MathX.Smoothstep(0.88f, 1f, u)) * MathX.Smoothstep(0f, 0.06f, u);
                    bool on = sc > 0.02f; if (rends[i].enabled != on) rends[i].enabled = on;
                    if (!on) continue;
                    // web offsets: x + 90 u^2 (east) -> Unity x - 90 u^2 ; euler angles negated for the mirrored space
                    blobs[i].SetPositionAndRotation(new Vector3(cx - ox - 90f * u * u, cy + 10f + 230f * u, cz + oz - 40f * u), Quaternion.Euler(-(rx + t * 0.05f) * Mathf.Rad2Deg, (rx * 2f + t * 0.04f) * Mathf.Rad2Deg, 0f));
                    blobs[i].localScale = new Vector3(sc, sc * 0.8f, sc);
                    Color col = ColorOps.Lerp(pa, pb, MathX.Smoothstep(0.1f, 0.8f, u)); col = ColorOps.Lerp(col, pc, (1f - MathX.Smoothstep(0f, 0.25f, u)) * 0.6f);
                    mpb.SetVector("_Color", new Vector4(col.r, col.g, col.b, 1f)); rends[i].SetPropertyBlock(mpb);
                }
            });

            // eruption bombs: ballistic glowing blobs launched in bursts
            Kit.Bombs(group, new Vector3(cx, cy, cz), 90);
        }

        // ---------------------------------------------------------------- glowing cracks in the road
        static void BuildRoadCracks(DecorateContext ctx)
        {
            var group = ctx.group; var track = ctx.track; var rng = ctx.rng;
            var m = new Mesher(); float L = track.length;
            Func<float, bool> skip = s =>
            {
                if (track.IsGap(s)) return true;
                foreach (var r in track.ramps) { float d = track.DeltaS(s, r.s0); if (d > -6f && d < r.len + 6f) return true; }
                foreach (var r in track.pads) { float d = track.DeltaS(s, r.s0); if (d > -6f && d < r.len + 6f) return true; }
                return false;
            };
            Action<float, int, float, bool> crack = (s0, side, len, hot) =>
            {
                float hw = track.FrameAt(s0).hw;
                float s = s0, lat = side * hw * (0.93f - (float)Hash3(s0, side, 5) * 0.1f);       // (web: Math.random)
                int n = 5 + (int)(rng.Next() * 3); float w = 0.07f + (float)rng.Next() * 0.07f;
                var pts = new List<Vector2>();
                for (int i = 0; i < n; i++)
                {
                    pts.Add(new Vector2(s, lat));
                    s += len / n * (0.7f + (float)rng.Next() * 0.6f);
                    float k1 = 0.05f + (float)rng.Next() * 0.09f; float k2 = i < 2 ? 1f : (rng.Next() < 0.5 ? 1f : -0.5f);
                    lat -= side * hw * k1 * k2; lat = Mathf.Clamp(lat, -hw * 0.97f, hw * 0.97f);
                }
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    var fa = track.FrameAt(pts[i].x); var fb = track.FrameAt(pts[i + 1].x); float la = pts[i].y, lb = pts[i + 1].y;
                    int col = hot ? 0xffc34a : 0xff6a1c;
                    // a quad between the two points, thickened across the road
                    m.Quad(track.PointAt(fa, la - w, 0.035f), track.PointAt(fa, la + w, 0.035f), track.PointAt(fb, lb - w, 0.035f), track.PointAt(fb, lb + w, 0.035f), col, Vector3.up);
                }
            };
            for (float s = 8f; s < L - 8f; s += 5f + (float)rng.Next() * 9f)
            {
                if (skip(s)) continue;
                int side = rng.Next() < 0.5 ? -1 : 1;
                float len = 4f + (float)rng.Next() * 9f; bool hot = rng.Next() < 0.2;
                crack(s, side, len, hot);
                if (rng.Next() < 0.25) crack(s + 2f, -side, 3f + (float)rng.Next() * 5f, false);
            }
            var mesh = m.Build("roadCracks"); if (mesh == null) return; Kit.Own(group, mesh);
            MeshUtil.Make("roadCracks", group, mesh, DWMaterials.Unlit(null, true, false, -3f, -3f, "cracks"), false, false);
        }
    }
}
