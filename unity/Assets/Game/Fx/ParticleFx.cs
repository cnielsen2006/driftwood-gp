// Small pooled particle system (soft round sprites, two layers: additive glow and normal alpha). Port of src/fx/particles.js.
//
//   var fx = new ParticleFx(parent, max: 1600);
//   fx.Emit(add: true, pos, vel, life: 0.5f, size0: 0.3f, size1: 0.05f, color0: 0xffd060, color1: 0xff3010, a0: 1, a1: 0, gravity: 0, drag: 0);
//   fx.Burst(...)   random directions around a base velocity
//   fx.Update(dt);  fx.Clear();  fx.Dispose();     fx.enabled / fx.density (0..1 quality) / fx.Count
// Size is the sprite diameter in metres. Colours are sRGB hex ints, interpolated (linear) over the particle's life. Positions are UNITY space.
// Rendering: the CPU writes 4 vertices per live particle (centre, colour, corner, size) into a dynamic mesh per layer; Driftwood/Particle
// billboards them in the vertex shader. No per-frame allocations.
using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DriftwoodGP
{
    public sealed class ParticleFx : IDisposable
    {
        sealed class Layer
        {
            public int max, next, live;
            public Vector3[] pos, vel; public float[] life, maxLife, s0, s1, a0, a1, grav, drag; public Color[] c0, c1;
            public Vector3[] vPos; public Color[] vCol; public Vector2[] vCorner, vSize; public Mesh mesh; public GameObject go;
        }

        readonly Layer[] layers = new Layer[2];   // 0 = alpha, 1 = additive
        readonly GameObject root;
        public bool enabled = true;
        public float density = 1f;                // 0..1 fraction of Emit calls that spawn a particle

        public ParticleFx(Transform parent, int max = 1600)
        {
            root = new GameObject("particles"); if (parent != null) root.transform.SetParent(parent, false);
            for (int k = 0; k < 2; k++) layers[k] = MakeLayer(max, k == 1);
        }

        Layer MakeLayer(int max, bool additive)
        {
            var L = new Layer { max = max };
            L.pos = new Vector3[max]; L.vel = new Vector3[max]; L.life = new float[max]; L.maxLife = new float[max];
            L.s0 = new float[max]; L.s1 = new float[max]; L.a0 = new float[max]; L.a1 = new float[max]; L.grav = new float[max]; L.drag = new float[max];
            L.c0 = new Color[max]; L.c1 = new Color[max];
            L.vPos = new Vector3[max * 4]; L.vCol = new Color[max * 4]; L.vCorner = new Vector2[max * 4]; L.vSize = new Vector2[max * 4];
            var corners = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            for (int i = 0; i < max; i++) for (int c = 0; c < 4; c++) L.vCorner[i * 4 + c] = corners[c];
            var idx = new int[max * 6];
            for (int i = 0; i < max; i++)
            {
                int v = i * 4, t = i * 6;
                // Unity front face = clockwise as seen by the camera: (0,2,1) (2,3,1) with corners (-1,-1) (1,-1) (-1,1) (1,1)
                idx[t] = v; idx[t + 1] = v + 2; idx[t + 2] = v + 1; idx[t + 3] = v + 2; idx[t + 4] = v + 3; idx[t + 5] = v + 1;
            }
            L.mesh = new Mesh { name = additive ? "fxAdd" : "fxAlpha" };
            L.mesh.indexFormat = IndexFormat.UInt32; L.mesh.MarkDynamic();
            L.mesh.SetVertices(L.vPos); L.mesh.SetColors(L.vCol); L.mesh.SetUVs(0, L.vCorner); L.mesh.SetUVs(1, L.vSize);
            L.mesh.SetIndices(idx, MeshTopology.Triangles, 0, false);
            L.mesh.bounds = new Bounds(Vector3.zero, new Vector3(20000f, 20000f, 20000f));
            L.go = MeshUtil.Make(additive ? "add" : "alpha", root.transform, L.mesh, DWMaterials.Particle(additive), false, false);
            return L;
        }

        public int Count { get { return layers[0].live + layers[1].live; } }

        /// <summary>Spawn one particle. add = additive glow layer, else normal alpha.</summary>
        public void Emit(bool add, Vector3 p, Vector3 v, float life = 0.6f, float size0 = 0.3f, float size1 = -1f, int color0 = 0xffffff, int color1 = -1,
            float a0 = 1f, float a1 = 0f, float gravity = 0f, float drag = 0f)
        {
            if (!enabled || (density < 1f && Fx.Rand() > density)) return;
            var L = layers[add ? 1 : 0];
            int i = L.next; L.next = (L.next + 1) % L.max;
            L.life[i] = life; L.maxLife[i] = life; L.pos[i] = p; L.vel[i] = v;
            L.s0[i] = size0; L.s1[i] = size1 >= 0f ? size1 : size0;
            L.c0[i] = Hex.Linear(color0); L.c1[i] = Hex.Linear(color1 >= 0 ? color1 : color0);
            L.a0[i] = a0; L.a1[i] = a1; L.grav[i] = gravity; L.drag[i] = drag;
        }

        /// <summary>`count` particles with randomised velocity: base v + random in a sphere of `spread` m/s.</summary>
        public void Burst(bool add, Vector3 p, Vector3 v, int count, float spread, float jitterPos, float life, float size0, float size1, int color0, int color1, float a0 = 1f, float a1 = 0f, float gravity = 0f, float drag = 0f)
        {
            for (int k = 0; k < count; k++)
            {
                float a = Fx.Rand() * Mathf.PI * 2f, u = Fx.Rand() * 2f - 1f, r = Mathf.Sqrt(1f - u * u), m = Fx.Rand() * spread;
                var pp = new Vector3(p.x + (Fx.Rand() - 0.5f) * jitterPos, p.y + (Fx.Rand() - 0.5f) * jitterPos, p.z + (Fx.Rand() - 0.5f) * jitterPos);
                var vv = new Vector3(v.x + Mathf.Cos(a) * r * m, v.y + u * m, v.z + Mathf.Sin(a) * r * m);
                Emit(add, pp, vv, life * (0.7f + Fx.Rand() * 0.6f), size0, size1, color0, color1, a0, a1, gravity, drag);
            }
        }

        public void Update(float dt)
        {
            for (int k = 0; k < 2; k++)
            {
                var L = layers[k]; int n = 0;
                for (int i = 0; i < L.max; i++)
                {
                    if (L.life[i] <= 0f) continue;
                    L.life[i] -= dt;
                    if (L.life[i] <= 0f) continue;
                    float t = 1f - L.life[i] / L.maxLife[i];
                    float dg = Mathf.Max(0f, 1f - L.drag[i] * dt);
                    var v = L.vel[i]; v.x *= dg; v.y = v.y * dg - L.grav[i] * dt; v.z *= dg; L.vel[i] = v;
                    var p = L.pos[i]; p.x += v.x * dt; p.y += v.y * dt; p.z += v.z * dt; L.pos[i] = p;
                    float size = L.s0[i] + (L.s1[i] - L.s0[i]) * t;
                    var c0 = L.c0[i]; var c1 = L.c1[i];
                    var col = new Color(c0.r + (c1.r - c0.r) * t, c0.g + (c1.g - c0.g) * t, c0.b + (c1.b - c0.b) * t, L.a0[i] + (L.a1[i] - L.a0[i]) * t);
                    int b = n * 4;
                    for (int c = 0; c < 4; c++) { L.vPos[b + c] = p; L.vCol[b + c] = col; L.vSize[b + c] = new Vector2(size, 0f); }
                    n++;
                }
                L.live = n;
                L.mesh.SetVertices(L.vPos, 0, n * 4); L.mesh.SetColors(L.vCol, 0, n * 4); L.mesh.SetUVs(1, L.vSize, 0, n * 4);
                L.mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * 6, MeshTopology.Triangles), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers);
            }
        }

        public void Clear() { foreach (var L in layers) { Array.Clear(L.life, 0, L.life.Length); L.live = 0; } }

        public void Dispose()
        {
            foreach (var L in layers) if (L != null && L.mesh != null) UnityEngine.Object.Destroy(L.mesh);
            if (root != null) UnityEngine.Object.Destroy(root);
        }
    }
}
