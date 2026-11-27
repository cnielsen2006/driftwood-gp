// Cheap emissive effects for the night / jungle themes (port of src/track/glow.js): additive glow sprites with GPU twinkle / flicker / pendulum
// sway, an analytic GPU fireworks system, a camera-following star dome, and a sway material for ordinary unlit meshes (lantern strings).
//
//   Glow.Points(list, opts, parent, name)      additive soft sprites (lamps, bulbs, halos, stars)           -> GameObject
//   Glow.SwayUnlit(mesh, amp, parent, name)    unlit vertex-colour mesh swaying about a pivot (uv1 = sway attributes)
//   Glow.Fireworks(bursts, seed, parent)       closed-form sparks that replay every `period` seconds
//   Glow.Stars(count, seed, parent)            star dome sprites; call Glow.Follow(go, camera) every frame
// ALL POSITIONS ARE UNITY WORLD SPACE (convert web numbers with Coord.P / Coord.X; a sway direction is a horizontal direction vector: mirror its x).
// Everything is one static mesh + one material per call (4 vertices per sprite); animation runs in the vertex shaders (Assets/Shaders/Resources/DW*.shader),
// driven by the global clock _DW_WaterTime that SceneEnvironment.Update advances. Colours are sRGB hex ints, stored linear (like three's Color.set).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>One glow sprite. size is the sprite diameter in metres (or px @720p when GlowOptions.atten is false).</summary>
    public struct GlowPt
    {
        public float x, y, z, size, phase, dx, dz, pivotY, swayPhase; public int color; public bool sway;
        public GlowPt(Vector3 p, int color, float size, float phase = float.NaN) { x = p.x; y = p.y; z = p.z; this.color = color; this.size = size; this.phase = phase; sway = false; dx = dz = pivotY = swayPhase = 0f; }
        public GlowPt Swaying(float dirX, float dirZ, float pivotY, float phase) { sway = true; dx = dirX; dz = dirZ; this.pivotY = pivotY; swayPhase = phase; return this; }
    }

    public sealed class GlowOptions
    {
        public bool sky;                     // far-plane layer drawn behind all scenery (stars, moon halo); the object should follow the camera
        public bool atten = true;            // size in metres (projected) instead of pixels
        public float twinkle = 0.15f, swayAmp = 0.06f, fogNear = 60f, fogFar = 420f, flicker = 0f, gain = 1f;
        /// <summary>Typical background brightness (display value 0..1) the sprites are added to: the web adds in sRGB-encoded space, see DW_OutAdd in DWFx.hlsl. Night ~0.08, daylight ~0.3.</summary>
        public float bias = 0.08f;
    }

    /// <summary>A firework burst replaying every `period` seconds (offset t0). Position is Unity world space.</summary>
    public sealed class Burst
    {
        public Vector3 pos; public int color = 0xffcc44, color2 = -1; public float t0, period = 9f, life = 2.3f, speed = 42f, size = 1.5f; public int count = 70; public string kind = "sphere";
    }

    public static class Glow
    {
        static readonly int Atten = Shader.PropertyToID("_Atten"), Twinkle = Shader.PropertyToID("_Twinkle"), SwayAmp = Shader.PropertyToID("_SwayAmp"), FogNear = Shader.PropertyToID("_FogNear"),
            FogFar = Shader.PropertyToID("_FogFar"), Flicker = Shader.PropertyToID("_Flicker"), Sky = Shader.PropertyToID("_Sky"), Gain = Shader.PropertyToID("_Gain"), Bias = Shader.PropertyToID("_Bias");
        static readonly Vector2[] Corners = { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };

        public const string GlowShader = "Driftwood/Glow", FireworkShader = "Driftwood/Firework", SwayShader = "Driftwood/SwayUnlit";

        static void Quads(int n, int[] idx)
        {
            for (int i = 0; i < n; i++) { int v = i * 4, t = i * 6; idx[t] = v; idx[t + 1] = v + 2; idx[t + 2] = v + 1; idx[t + 3] = v + 2; idx[t + 4] = v + 3; idx[t + 5] = v + 1; }
        }

        public static GameObject Points(IList<GlowPt> list, GlowOptions o, Transform parent, string name = "glow")
        {
            o = o ?? new GlowOptions();
            int n = list.Count;
            var pos = new Vector3[n * 4]; var col = new Color[n * 4]; var uv0 = new Vector4[n * 4]; var uv1 = new Vector4[n * 4]; var idx = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                var p = list[i]; var c = Hex.Linear(p.color);
                float phase = float.IsNaN(p.phase) ? (i * 0.6180339f) % 1f : p.phase;
                Vector4 sw = p.sway ? new Vector4(p.dx, p.pivotY, p.dz, p.swayPhase) : new Vector4(0f, 0f, 0f, phase * 6f);
                for (int k = 0; k < 4; k++)
                {
                    int v = i * 4 + k; pos[v] = new Vector3(p.x, p.y, p.z); col[v] = new Color(c.r, c.g, c.b, 1f);
                    uv0[v] = new Vector4(Corners[k].x, Corners[k].y, p.size, phase); uv1[v] = sw;
                }
            }
            Quads(n, idx);
            var mesh = new Mesh { name = name, indexFormat = n * 4 > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(pos); mesh.SetColors(col); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            if (n > 0) mesh.RecalculateBounds();
            if (o.sky) mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
            else { var b = mesh.bounds; b.Expand(40f); mesh.bounds = b; }
            var mat = DWMaterials.New(GlowShader, name);
            mat.SetFloat(Atten, o.atten ? 1f : 0f); mat.SetFloat(Twinkle, o.twinkle); mat.SetFloat(SwayAmp, o.swayAmp); mat.SetFloat(FogNear, o.fogNear); mat.SetFloat(FogFar, o.fogFar);
            mat.SetFloat(Flicker, o.flicker); mat.SetFloat(Sky, o.sky ? 1f : 0f); mat.SetFloat(Gain, o.gain); mat.SetFloat(Bias, o.bias);
            var go = MeshUtil.Make(name, parent, mesh, mat, false, false);
            if (o.sky) go.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
            DecoKit.Own(go, mesh, mat);
            return go;
        }

        /// <summary>Unlit vertex-colour mesh swaying like a pendulum. The mesh needs uv1 = (dirX, pivotY, dirZ, phase) per vertex (see SwayAttrs).</summary>
        public static GameObject SwayUnlit(Mesh mesh, float amp, Transform parent, string name = "sway")
        {
            var mat = DWMaterials.New(SwayShader, name); mat.SetFloat(SwayAmp, amp);
            var go = MeshUtil.Make(name, parent, mesh, mat, false, false);
            var b = mesh.bounds; b.Expand(2f); mesh.bounds = b;
            DecoKit.Own(go, mesh, mat);
            return go;
        }

        /// <summary>Fill uv1 sway attributes of vertices [from, to) of a mesh being assembled: direction (Unity space), pivot height, phase.</summary>
        public static void SwayAttrs(Vector4[] attrs, int from, int to, Vector3 dir, float pivotY, float phase)
        {
            var a = new Vector4(dir.x, pivotY, dir.z, phase);
            for (int v = from; v < to; v++) attrs[v] = a;
        }

        // ---------------------------------------------------------------- fireworks
        public static GameObject Fireworks(IList<Burst> bursts, int seed, Transform parent, string name = "fireworks", float bias = 0.08f)
        {
            float[] TR = { 0f, 0.07f, 0.15f };
            int sparks = 0; foreach (var b in bursts) sparks += b.count * TR.Length;
            var pos = new Vector3[sparks * 4]; var nrm = new Vector3[sparks * 4]; var uv0 = new Vector4[sparks * 4]; var uv1 = new Vector4[sparks * 4]; var uv2 = new Vector4[sparks * 4]; var idx = new int[sparks * 6];
            uint s = unchecked((uint)(seed * 7919 + 17));
            Func<double> rnd = () => { s = unchecked(s * 1664525u + 1013904223u); return s / 4294967296.0; };
            int w = 0;
            foreach (var b in bursts)
            {
                var c1 = Hex.Linear(b.color); var c2 = Hex.Linear(b.color2 >= 0 ? b.color2 : b.color);
                double ax = rnd() * Math.PI, ay = rnd() * Math.PI * 2;
                for (int k = 0; k < b.count; k++)
                {
                    double dx, dy, dz, sp = b.speed;
                    if (b.kind == "ring")
                    {
                        double a = (double)k / b.count * Math.PI * 2, x0 = Math.Cos(a), y0 = Math.Sin(a);
                        dx = x0; dy = y0 * Math.Cos(ax); dz = y0 * Math.Sin(ax); double ca = Math.Cos(ay), sa = Math.Sin(ay); double tx = dx * ca - dz * sa; dz = dx * sa + dz * ca; dx = tx;
                    }
                    else
                    {
                        double u = rnd() * 2 - 1, a = rnd() * Math.PI * 2, r = Math.Sqrt(1 - u * u); dx = r * Math.Cos(a); dy = u; dz = r * Math.Sin(a);
                        if (b.kind == "willow") sp *= 0.7; if (b.kind == "palm") { dy = Math.Abs(dy) * 0.7 + 0.25; sp *= 1.1; }
                    }
                    double mix = rnd(); double pk = b.kind == "sphere" ? sp * (0.55 + 0.45 * rnd()) : sp;
                    for (int t = 0; t < TR.Length; t++)
                    {
                        int i = w++;
                        var colv = new Vector4((float)(c1.r + (c2.r - c1.r) * mix), (float)(c1.g + (c2.g - c1.g) * mix), (float)(c1.b + (c2.b - c1.b) * mix), TR[t]);
                        float size = b.size * (1f - t * 0.22f);
                        for (int q = 0; q < 4; q++)
                        {
                            int v = i * 4 + q; pos[v] = b.pos; nrm[v] = new Vector3((float)dx, (float)dy, (float)dz);
                            uv0[v] = new Vector4(Corners[q].x, Corners[q].y, size, 0f); uv1[v] = new Vector4(b.t0, b.period, b.life, (float)pk); uv2[v] = colv;
                        }
                    }
                }
            }
            Quads(sparks, idx);
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetUVs(2, uv2); mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
            var mat = DWMaterials.New(FireworkShader, name); mat.SetFloat(Bias, bias);
            var go = MeshUtil.Make(name, parent, mesh, mat, false, false);
            DecoKit.Own(go, mesh, mat);
            return go;
        }

        // ---------------------------------------------------------------- star dome
        public static GameObject Stars(int count, int seed, Transform parent, string name = "stars")
        {
            const float R = 1500f;
            uint s = unchecked((uint)((long)seed * 2654435761L));
            Func<double> rnd = () => { s = unchecked(s * 1664525u + 1013904223u); return s / 4294967296.0; };
            int[] tint = { 0xffffff, 0xcfdcff, 0xffeedd, 0xbfd0ff };
            var list = new List<GlowPt>(count);
            for (int i = 0; i < count; i++)
            {
                double u = Math.Pow(rnd(), 0.8) * 0.97 + 0.03, a = rnd() * Math.PI * 2, r = Math.Sqrt(1 - u * u);
                bool big = rnd() < 0.06;
                int c = tint[(int)(rnd() * 4)]; float size = big ? 3.4f : 1.4f + (float)rnd() * 1.3f; float phase = (float)rnd();
                list.Add(new GlowPt(new Vector3((float)(r * Math.Cos(a)) * R, (float)u * R, (float)(r * Math.Sin(a)) * R), c, size, phase));
            }
            return Points(list, new GlowOptions { atten = false, twinkle = 0.35f, fogNear = 1e6f, fogFar = 2e6f, sky = true }, parent, name);
        }

        // ---------------------------------------------------------------- ambient particle volume (kit.js ambientParticles)
        public sealed class AmbientVolume
        {
            public GameObject go; Material mat;
            public AmbientVolume(GameObject go, Material mat) { this.go = go; this.mat = mat; }
            public void Update(Camera cam) { if (cam != null) { var p = cam.transform.position; mat.SetVector("_Center", new Vector4(p.x, p.y, p.z, 0f)); } }
        }

        /// <summary>A box of `count` seeded particles that wraps around the camera (fireflies, pollen). `vel` in Unity space (mirror x), size in metres, colours raw sRGB hex.</summary>
        public static AmbientVolume Ambient(int count, Vector3 box, Vector3 vel, float sway, float size, int colorA, int colorB, float alpha, int seed, Transform parent, float fadeNear = 2.5f, float bias = 0.3f)
        {
            long r = seed * 9301L + 49297L;
            Func<float> rnd = () => { r = (r * 9301L + 49297L) % 233280L; return r / 233280f; };
            var pos = new Vector3[count * 4]; var seeds = new Vector4[count * 4]; var corner = new Vector2[count * 4]; var idx = new int[count * 6];
            for (int i = 0; i < count; i++)
            {
                var sd = new Vector4(rnd(), rnd(), rnd(), rnd());
                for (int k = 0; k < 4; k++) { seeds[i * 4 + k] = sd; corner[i * 4 + k] = Corners[k]; }
            }
            Quads(count, idx);
            var mesh = new Mesh { name = "ambient", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetUVs(0, seeds); mesh.SetUVs(1, corner); mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(1e5f, 1e5f, 1e5f));
            var mat = DWMaterials.New("Driftwood/Ambient", "ambient");
            mat.SetVector("_Box", new Vector4(box.x, box.y, box.z, 0f)); mat.SetVector("_Vel", new Vector4(vel.x, vel.y, vel.z, 0f)); mat.SetFloat("_Sway", sway); mat.SetFloat("_Size", size);
            var a = Hex.Linear(colorA); var b = Hex.Linear(colorB);
            mat.SetVector("_ColA", new Vector4(a.r, a.g, a.b, 1f)); mat.SetVector("_ColB", new Vector4(b.r, b.g, b.b, 1f)); mat.SetFloat("_Alpha", alpha); mat.SetFloat("_NearFade", fadeNear); mat.SetFloat("_Bias", bias);
            var go = MeshUtil.Make("ambient", parent, mesh, mat, false, false);
            DecoKit.Own(go, mesh, mat);
            return new AmbientVolume(go, mat);
        }

        /// <summary>Keep a camera-centred sky object (stars, moon halo) on the camera.</summary>
        public static void Follow(GameObject go, Camera cam) { if (go != null && cam != null) go.transform.position = cam.transform.position; }
    }
}
