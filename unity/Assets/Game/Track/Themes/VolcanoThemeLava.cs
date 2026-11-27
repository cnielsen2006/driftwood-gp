// Volcano theme: lava layout (shared by terrain carving, colouring and the ribbon meshes) and the animated lava ribbons (prepareLava / buildLavaRibbons).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class VolcanoTheme
    {
        public sealed class LavaPath { public List<Vector2> pts = new List<Vector2>(); public float w, flow; public bool gap; }

        /// <summary>All lava paths of a track (UNITY space) + a segment list for distance queries.</summary>
        public sealed class LavaLayout
        {
            public List<LavaPath> paths = new List<LavaPath>();
            float[] ax, az, bx, bz, sw; public int count;

            public void Finish()
            {
                var A = new List<float>(); var Az = new List<float>(); var B = new List<float>(); var Bz = new List<float>(); var W = new List<float>();
                foreach (var p in paths)
                {
                    // resample every ~3.5 m
                    var outp = new List<Vector2>();
                    for (int i = 0; i < p.pts.Count - 1; i++)
                    {
                        var a = p.pts[i]; var b = p.pts[i + 1]; float L = Vector2.Distance(a, b); int n = Mathf.Max(1, Mathf.RoundToInt(L / 3.5f));
                        for (int k = 0; k < n; k++) outp.Add(Vector2.Lerp(a, b, (float)k / n));
                    }
                    outp.Add(p.pts[p.pts.Count - 1]);
                    p.pts = outp;
                    for (int i = 0; i < outp.Count - 1; i++) { A.Add(outp[i].x); Az.Add(outp[i].y); B.Add(outp[i + 1].x); Bz.Add(outp[i + 1].y); W.Add(p.w); }
                }
                ax = A.ToArray(); az = Az.ToArray(); bx = B.ToArray(); bz = Bz.ToArray(); sw = W.ToArray(); count = ax.Length;
            }

            /// <summary>Distance from (x, z) to the nearest lava edge (negative inside) and that path's width.</summary>
            public void Dist(float x, float z, out float best, out float bw)
            {
                best = 1e9f; bw = 5f;
                for (int i = 0; i < count; i++)
                {
                    float dx = bx[i] - ax[i], dz = bz[i] - az[i], l2 = dx * dx + dz * dz; if (l2 == 0f) l2 = 1f;
                    float t = ((x - ax[i]) * dx + (z - az[i]) * dz) / l2; t = t < 0f ? 0f : t > 1f ? 1f : t;
                    float ex = x - (ax[i] + dx * t), ez = z - (az[i] + dz * t);
                    float d = Mathf.Sqrt(ex * ex + ez * ez) - sw[i] * 0.5f;
                    if (d < best) { best = d; bw = sw[i]; }
                }
            }
        }

        static readonly ConditionalWeakTable<TerrainEnv, LavaLayout> layouts = new ConditionalWeakTable<TerrainEnv, LavaLayout>();

        public static LavaLayout Lava(TerrainEnv env)
        {
            LavaLayout L; if (layouts.TryGetValue(env, out L)) return L;
            L = new LavaLayout(); var track = env.track; var T = env.def;
            var rivers = TrackExtra.Get<List<LavaRiverDef>>(T.extra, "rivers");
            if (rivers != null)
                foreach (var r in rivers)
                {
                    var p = new LavaPath { w = r.w, flow = r.flow };
                    for (float s = r.from; s <= r.to + 0.01f; s += 5f)
                    {
                        var fr = track.FrameAt(s); float lat = r.side * (fr.corridor + r.off + r.w * 0.5f);
                        p.pts.Add(new Vector2(fr.pos.x + fr.r.x * lat, fr.pos.z + fr.r.z * lat));
                    }
                    L.paths.Add(p);
                }
            var flows = TrackExtra.Get<List<LavaFlowDef>>(T.extra, "lava");
            if (flows != null)
                foreach (var l in flows)
                {
                    var p = new LavaPath { w = l.w, flow = l.fall ? 0.9f : 0.35f };
                    foreach (var q in l.pts) p.pts.Add(Coord.P(q.x, q.y));            // web (x, z) -> Unity
                    L.paths.Add(p);
                }
            // a lava river under every gap, running across the road from the volcano (left) side to the outside
            foreach (var g in track.gaps)
            {
                var fr = track.FrameAt((g.from + g.to) / 2f); var p = new LavaPath { w = (g.to - g.from) * 0.5f + 1.5f, flow = 0.5f, gap = true };
                for (float lat = -150f; lat <= 130f; lat += 7f) p.pts.Add(new Vector2(fr.pos.x + fr.r.x * lat, fr.pos.z + fr.r.z * lat));
                L.paths.Add(p);
            }
            L.Finish();
            layouts.Add(env, L);
            return L;
        }

        // ---------------------------------------------------------------- ribbons
        static void BuildLavaRibbons(DecorateContext ctx)
        {
            var group = ctx.group; var field = ctx.field;
            var L = Lava(field.env);
            var river = Kit.LavaMaterial(group, 0.4f, 1.6f, 1f); var fall = Kit.LavaMaterial(group, 1.1f, 1.6f, 1.15f);
            var glow = new List<GlowPt>();
            foreach (var p in L.paths)
            {
                int n = p.pts.Count;
                var ys = new float[n]; for (int i = 0; i < n; i++) ys[i] = field.Height(p.pts[i].x, p.pts[i].y);
                // smooth, then lift above the carved trough (more on steep reaches)
                for (int pass = 0; pass < 3; pass++)
                {
                    var ny = new float[n];
                    for (int i = 0; i < n; i++) ny[i] = (ys[Mathf.Max(0, i - 1)] + 2f * ys[i] + ys[Mathf.Min(n - 1, i + 1)]) / 4f;
                    ys = ny;
                }
                var pts = new RibbonPt[n];
                for (int i = 0; i < n; i++)
                {
                    var a = p.pts[Mathf.Max(0, i - 1)]; var b = p.pts[Mathf.Min(n - 1, i + 1)];
                    float dx = -(b.y - a.y), dz = b.x - a.x; float l = Mathf.Sqrt(dx * dx + dz * dz); if (l == 0f) l = 1f; dx /= l; dz /= l;
                    float slope = Mathf.Abs(ys[Mathf.Min(n - 1, i + 1)] - ys[Mathf.Max(0, i - 1)]) / Mathf.Max(1f, l);
                    pts[i] = new RibbonPt { x = p.pts[i].x, y = ys[i] + 0.55f + Mathf.Min(1.8f, slope * 1.4f), z = p.pts[i].y, w = p.w * 0.62f, dx = dx, dz = dz };
                }
                // river banks: tail the ends narrower so the ribbon blends into the ground
                pts[0].w *= 0.6f; pts[n - 1].w *= 0.7f;
                bool steep = false; for (int i = 1; i < n; i++) if (Mathf.Abs(pts[i].y - pts[i - 1].y) / 3.5f > 0.45f) { steep = true; break; }
                var mesh = Kit.Ribbon(pts, 7f, "lava"); Kit.Own(group, mesh);
                MeshUtil.Make("lava", group, mesh, steep || p.flow > 0.6f ? fall : river, false, false);
                for (int i = 0; i < n; i += 4) glow.Add(new GlowPt { x = pts[i].x, y = pts[i].y + 1.2f, z = pts[i].z, color = 0xff5a14, size = 5.5f + p.w * 0.5f, phase = (float)Hash3(i, p.w, 1) });
            }
            if (glow.Count > 0) Kit.Glow(group, glow, "lavaGlow", 0.12f, 40f, 420f);
        }
    }
}
