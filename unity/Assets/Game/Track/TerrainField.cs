// Terrain height field that hugs the road, plus its mesh (port of createField / buildTerrainMesh in src/track/scenery.js).
// All coordinates are UNITY space; the island sdf / noise are evaluated so the terrain is the exact mirror image of the web game's
// (TerrainEnv.Noise / Fbm take WEB-space x: write `float wx = -x;` at the top of a theme function and use wx wherever the web formula used x; the island e/w extents are swapped).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    /// <summary>Nearest track sample lookup (spatial hash).</summary>
    public sealed class SampleGrid
    {
        readonly Track track; readonly float cell; readonly Dictionary<int, List<int>> map = new Dictionary<int, List<int>>();
        public int i = -1; public float d = float.PositiveInfinity;
        public SampleGrid(Track track, float cell = 24f)
        {
            this.track = track; this.cell = cell;
            for (int n = 0; n < track.N; n++)
            {
                int k = Key(Mathf.FloorToInt(track.px[n] / cell), Mathf.FloorToInt(track.pz[n] / cell));
                List<int> a; if (!map.TryGetValue(k, out a)) map[k] = a = new List<int>(); a.Add(n);
            }
        }
        static int Key(int ix, int iz) { return (ix + 4096) * 8192 + (iz + 4096); }
        /// <summary>Sets this.i / this.d (nearest sample index and distance); false if none within maxD. level 0 / 1 = only ground / only elevated (pier, bridge) samples; -1 = all.</summary>
        public bool Nearest(float x, float z, float maxD, int level = -1)
        {
            var t = track;
            int cx = Mathf.FloorToInt(x / cell), cz = Mathf.FloorToInt(z / cell);
            int maxR = Mathf.CeilToInt(maxD / cell);
            float best = float.PositiveInfinity; int bi = -1;
            for (int r = 0; r <= maxR; r++)
            {
                for (int dx = -r; dx <= r; dx++) for (int dz = -r; dz <= r; dz++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                        List<int> a; if (!map.TryGetValue(Key(cx + dx, cz + dz), out a)) continue;
                        for (int n = 0; n < a.Count; n++)
                        {
                            int i2 = a[n]; float ex = t.px[i2] - x, ez = t.pz[i2] - z; float d2 = ex * ex + ez * ez;
                            if (d2 < best && (level < 0 || (t.pierW[i2] > 0.5f ? 1 : 0) == level)) { best = d2; bi = i2; }
                        }
                    }
                if (bi >= 0 && Mathf.Sqrt(best) <= r * cell) break;
            }
            i = bi; d = Mathf.Sqrt(best);
            return bi >= 0 && d <= maxD;
        }
    }

    /// <summary>What theme terrain functions receive (web: env).</summary>
    public sealed class TerrainEnv
    {
        public Track track; public ValueNoise noiseField; public Func<float, float, float> sdf; public float duneScale = 1f, level; public Rng rng; public SampleGrid grid;
        public TerrainDef def;
        /// <summary>Value noise / fbm in WEB space: pass wx = -x (Unity x) wherever the web formula used x, so the terrain is the exact mirror image.</summary>
        public float Wx(float xUnity) { return -xUnity; }
        public double Noise(double x, double z) { return noiseField.Noise(x, z); }
        public double Fbm(double x, double z, int oct = 4) { return noiseField.Fbm(x, z, oct); }
        public float Sdf(float x, float z) { return sdf(x, z); }
    }

    public sealed class TerrainMeshInfo { public Mesh mesh; public float[] hs; public int vx, vz; }

    public sealed class TerrainField
    {
        public TerrainEnv env; public Func<float, float, float> Height, Sdf; public Func<float, float, float> NearestClearance;
        public TrackBounds bounds; public float cell; public SampleGrid grid;

        public static TerrainField Create(Track track, Theme theme)
        {
            var T = track.def.terrain; var TT = theme.terrain;
            var noise = new ValueNoise(track.def.scenery.seed * 97 + 3);
            var b = track.bounds;
            var isl = T.island;
            // web: x0 = minX - w (west), x1 = maxX + e (east). Unity mirrors x, so the web "e" side is now at -x.
            float x0 = b.minX - isl.e, x1 = b.maxX + isl.w, z0 = b.minZ - isl.n, z1 = b.maxZ + isl.s;
            float cx = (x0 + x1) / 2f, cz = (z0 + z1) / 2f, hx = (x1 - x0) / 2f, hz = (z1 - z0) / 2f;
            float R = Mathf.Min(isl.radius, hx - 1f, hz - 1f);
            var bays = T.bays;
            Func<float, float, float> sdf = (x, z) =>
            {
                float qx = Mathf.Abs(x - cx) - (hx - R), qz = Mathf.Abs(z - cz) - (hz - R);
                float sd = -(Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qz, 0f) * Mathf.Max(qz, 0f)) + Mathf.Min(Mathf.Max(qx, qz), 0f) - R);
                float wx = -x;       // web x
                sd += isl.wobble * ((float)noise.Fbm(wx * 0.012 + 7.3, z * 0.012 - 3.1, 3) - 0.5f) * 2f;
                for (int i = 0; i < bays.Count; i++)
                {
                    float bx = -bays[i].cx, bz = bays[i].cz;     // web -> Unity
                    float d = Mathf.Sqrt((x - bx) * (x - bx) + (z - bz) * (z - bz)) - bays[i].r + ((float)noise.Fbm(wx * 0.03, z * 0.03, 2) - 0.5f) * 6f;
                    if (d < sd) sd = d;
                }
                return sd;
            };
            var env = new TerrainEnv { track = track, noiseField = noise, sdf = sdf, duneScale = T.dunes, level = theme.water != null ? theme.water.level : 0f, rng = new Rng(7), def = T };
            var grid = env.grid = new SampleGrid(track);
            bool layered = T.layered;
            float cell = TT.cell, pad = TT.pad;
            var bounds = new TrackBounds { minX = x0 - pad, maxX = x1 + pad, minZ = z0 - pad, maxZ = z1 + pad };
            var t = track;

            Func<float, float, float> height = (x, z) =>
            {
                float bse = TT.height(x, z, env);
                if (!grid.Nearest(x, z, 80f)) return TT.post != null ? TT.post(x, z, bse, env, -1, 999f) : bse;
                int i = grid.i; float d = grid.d;
                float cover = t.corr[i] + 1.5f * cell + 1.0f;
                float under = t.py[i] - 1.0f - Mathf.Abs(t.tilt[i]) * t.hw[i];
                float bw = MathX.Clamp(14f + 1.4f * Mathf.Abs(bse - under), 14f, 48f);
                float bl = (1f - MathX.Smoothstep(cover, cover + bw, d)) * (1f - t.pierW[i]);
                float h = MathX.Lerp(bse, under, bl);
                if (d < cover && h > under) h = under;
                // layered tracks (a road crossing over another): also fit the nearest sample of the other level and keep the lower surface
                if (layered)
                {
                    int lvl = t.pierW[i] > 0.5f ? 0 : 1;
                    if (grid.Nearest(x, z, 80f, lvl))
                    {
                        int i2 = grid.i; float d2 = grid.d, cover2 = t.corr[i2] + 1.5f * cell + 1.0f;
                        float under2 = t.py[i2] - 1.0f - Mathf.Abs(t.tilt[i2]) * t.hw[i2];
                        float bw2 = MathX.Clamp(14f + 1.4f * Mathf.Abs(bse - under2), 14f, 48f);
                        float h2 = MathX.Lerp(bse, under2, (1f - MathX.Smoothstep(cover2, cover2 + bw2, d2)) * (1f - t.pierW[i2]));
                        if (d2 < cover2 && h2 > under2) h2 = under2;
                        if (h2 < h) h = h2;
                    }
                }
                // gap sections (no road): carve a canyon beneath
                float gw = t.gapW[i];
                if (gw > 0f)
                {
                    float floor = under - TT.gapDepth;
                    h = MathX.Lerp(h, floor + MathX.Smoothstep(cover - 1f, cover + 10f, d) * Mathf.Max(0f, bse - floor), gw);
                }
                return TT.post != null ? TT.post(x, z, h, env, i, d) : h;
            };
            Func<float, float, float> clearance = (x, z) => grid.Nearest(x, z, 60f) ? grid.d - t.corr[grid.i] : 999f;
            return new TerrainField { env = env, Height = height, Sdf = sdf, NearestClearance = clearance, bounds = bounds, cell = cell, grid = grid };
        }

        /// <summary>Append triangle (a, b, c) wound clockwise as seen from above (+Y), i.e. facing up.</summary>
        static void Tri(int[] idx, ref int q, Vector3[] pos, int a, int b, int c)
        {
            float area2 = (pos[b].x - pos[a].x) * (pos[c].z - pos[a].z) - (pos[b].z - pos[a].z) * (pos[c].x - pos[a].x);
            if (area2 < 0f) { idx[q++] = a; idx[q++] = b; idx[q++] = c; } else { idx[q++] = a; idx[q++] = c; idx[q++] = b; }
        }

        public TerrainMeshInfo BuildMesh(Theme theme)
        {
            var B = bounds; float c = cell;
            int nx = Mathf.CeilToInt((B.maxX - B.minX) / c), nz = Mathf.CeilToInt((B.maxZ - B.minZ) / c);
            int vx = nx + 1, vz = nz + 1;
            var pos = new Vector3[vx * vz]; var col = new Color[vx * vz]; var hs = new float[vx * vz];
            for (int j = 0; j < vz; j++)
                for (int i = 0; i < vx; i++)
                {
                    float x = B.maxX - (nx - i) * c, z = B.minZ + j * c; int k = j * vx + i;     // grid anchored at +X so it is the exact mirror image of the web game's grid (anchored at its -X)
                    float h = Height(x, z); hs[k] = h; pos[k] = new Vector3(x, h, z);
                    col[k] = theme.terrain.color(x, h, z, env);
                }
            var idx = new int[nx * nz * 6]; int q = 0;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int L = j * vx + i, R = L + 1, Ld = L + vx, Rd = Ld + 1;
                    // web cell index i_w = nx - 1 - i; web diagonals: even = b-d (here L-Rd), odd = a-e (here R-Ld). Orientation: Unity front faces are clockwise seen from +Y.
                    bool even = (((nx - 1 - i) + j) & 1) == 0;
                    if (even) { Tri(idx, ref q, pos, L, Rd, R); Tri(idx, ref q, pos, L, Ld, Rd); }
                    else { Tri(idx, ref q, pos, R, Ld, L); Tri(idx, ref q, pos, R, Rd, Ld); }
                }
            var mesh = new Mesh { name = "terrain", indexFormat = pos.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(pos); mesh.SetColors(col); mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return new TerrainMeshInfo { mesh = mesh, hs = hs, vx = vx, vz = vz };
        }
    }
}
