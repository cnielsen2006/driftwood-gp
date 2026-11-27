// Theme-building kit (port of src/track/kit.js): road-aligned geometry helpers, animated shader materials and GPU ambient particles, shared by
// the Tempest Cup themes (volcano / ice / reef) and usable by any theme's decorate().
//
//   Kit.Frames(track, from, to, step)                  -> Frame[] along the lap (s metres, wraps)
//   Kit.P(track, fr, lat, up)                          -> Vector3 at lateral offset `lat` metres (+right) from the centreline, `up` above the road
//   Kit.Strip(mesher, track, frs, latA, latB, color, lift)   road-aligned flat strip (per-row colour function)
//   Kit.Shell(mesher, track, frs, rowFn, colorFn, facingIn)  quads between consecutive profile rows (tunnel / hull / arch); rowFn(fr, j) -> Vector2[] {lat, up}
//   Kit.Ribbon(pts, uvScale)                           triangle-strip Mesh along RibbonPt[] (centre + half width + horizontal direction of the width axis)
//   Kit.LavaMaterial / RippleMaterial / AuroraMaterial animated unlit shader materials (Assets/Shaders: Driftwood/Lava, Ripple, Aurora);
//                                                      they read the global clock _DW_WaterTime that SceneEnvironment.Update advances (so there is no TimeUpdater)
//   Kit.Ambient(opts) / Kit.Glow(list, opts) / Kit.Bombs(...)   GPU point volumes (Driftwood/KitPoints): embers, ash, snow, bubbles, halos, eruption bombs
//   Kit.TrackCoords(env, x, z)                         nearest track sample info
//   Kit.Mix / Kit.Shade / Kit.ToHex                    three.js-style colour maths on sRGB hex ints (linear lerp / scale, like THREE.Color)
//
// SPACE: everything here is UNITY space (tracks, frames, meshes) - theme code that wants web-style `fr.r` / pointAt maths just works because
// the Track already mirrored everything; explicit WEB positions from track data go through Coord.X / Coord.P first.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>Owns materials / meshes created by decorate() code and destroys them when the environment's root is destroyed.</summary>
    public sealed class KitOwner : MonoBehaviour
    {
        public readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        void OnDestroy() { foreach (var o in owned) if (o != null) Destroy(o); owned.Clear(); }
    }

    /// <summary>Point of a lava / water ribbon: centre, half width and the unit horizontal direction of the width axis.</summary>
    public struct RibbonPt { public float x, y, z, w, dx, dz; }

    public struct TrackCoord { public int i; public float s, lat, d, clear; }

    public sealed class AmbientOpts
    {
        public int count = 500; public Vector3 box = new Vector3(80, 40, 80), vel = new Vector3(0, -2, 0);
        public float sway = 0.6f, size = 0.2f, alpha = 0.8f, fadeNear = 2.5f; public int colorA = 0xffffff, colorB = 0xffffff; public bool additive; public int seed = 5;
    }

    public struct GlowPt { public float x, y, z, size, phase; public int color; }

    public static class Kit
    {
        public const string LavaShader = "Driftwood/Lava", RippleShader = "Driftwood/Ripple", AuroraShader = "Driftwood/Aurora", PointsShader = "Driftwood/KitPoints";

        // ---------------------------------------------------------------- ownership
        public static void Own(Transform group, UnityEngine.Object o)
        {
            if (group == null || o == null) return;
            var t = group.Find("kitOwner"); KitOwner k;
            if (t == null) { var go = new GameObject("kitOwner"); go.transform.SetParent(group, false); k = go.AddComponent<KitOwner>(); }
            else k = t.GetComponent<KitOwner>();
            k.owned.Add(o);
        }

        // ---------------------------------------------------------------- colour maths (three.js: linear working space, 8-bit hex out)
        static float ToSrgb(float c) { c = Mathf.Clamp01(c); return c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f; }
        public static int ToHex(Color lin) { return (Mathf.RoundToInt(ToSrgb(lin.r) * 255f) << 16) | (Mathf.RoundToInt(ToSrgb(lin.g) * 255f) << 8) | Mathf.RoundToInt(ToSrgb(lin.b) * 255f); }
        /// <summary>THREE.Color(a).lerp(Color(b), t).getHex().</summary>
        public static int Mix(int a, int b, float t) { return ToHex(ColorOps.Lerp(Hex.Linear(a), Hex.Linear(b), Mathf.Clamp01(t))); }
        /// <summary>THREE.Color(hex).multiplyScalar(k).getHex() (components clamp at white).</summary>
        public static int Shade(int hex, float k) { var c = Hex.Linear(hex); return ToHex(new Color(c.r * k, c.g * k, c.b * k, 1f)); }

        // ---------------------------------------------------------------- road-aligned geometry
        public static Frame[] Frames(Track track, float from, float to, float step = 1.5f)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt((to - from) / step));
            var o = new Frame[n + 1];
            for (int j = 0; j <= n; j++) o[j] = track.FrameAt(from + (to - from) * j / n, new Frame());
            return o;
        }

        public static Vector3 P(Track track, Frame fr, float lat, float up = 0f) { return track.PointAt(fr, lat, up); }

        /// <summary>Flat strip between lateral offsets latA / latB (functions of (frame, row)). color: fn(row) -> hex (-1 = skip).</summary>
        public static void Strip(Mesher m, Track track, Frame[] frs, Func<Frame, int, float> latA, Func<Frame, int, float> latB, Func<int, int> color, float lift = 0.03f)
        {
            for (int j = 0; j < frs.Length - 1; j++)
            {
                var a = frs[j]; var b = frs[j + 1];
                int c = color(j); if (c < 0) continue;
                m.Quad(track.PointAt(a, latA(a, j), lift), track.PointAt(a, latB(a, j), lift), track.PointAt(b, latA(b, j + 1), lift), track.PointAt(b, latB(b, j + 1), lift), c, Vector3.up);
            }
        }

        /// <summary>Quads between consecutive profile rows. rowFn(fr, j) -> Vector2[] {lat, up} (same length every row). facingIn: towards the road axis, else away.
        /// colorFn(k, j) -> hex, or -1 to skip the quad.</summary>
        public static void Shell(Mesher m, Track track, Frame[] frs, Func<Frame, int, Vector2[]> rowFn, Func<int, int, int> colorFn, bool facingIn = true)
        {
            Vector3[] prev = null;
            for (int j = 0; j < frs.Length; j++)
            {
                var fr = frs[j]; var rr = rowFn(fr, j); var row = new Vector3[rr.Length];
                for (int k = 0; k < rr.Length; k++) row[k] = track.PointAt(fr, rr[k].x, rr[k].y);
                if (prev != null)
                {
                    var axis = fr.pos; axis.y += 2.5f;
                    for (int k = 0; k < row.Length - 1; k++)
                    {
                        int col = colorFn(k, j); if (col < 0) continue;
                        var mid = new Vector3((prev[k].x + row[k + 1].x) / 2f, (prev[k].y + row[k + 1].y) / 2f, (prev[k].z + row[k + 1].z) / 2f);
                        var dir = facingIn ? axis - mid : mid - axis;
                        m.Quad(prev[k], prev[k + 1], row[k], row[k + 1], col, dir);
                    }
                }
                prev = row;
            }
        }

        /// <summary>Ribbon mesh (position, uv, white vertex colour): uv.x 0..1 across, uv.y metres / uvScale along.</summary>
        public static Mesh Ribbon(IList<RibbonPt> pts, float uvScale = 8f, string name = "ribbon")
        {
            var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>(); float acc = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                var p = pts[i];
                if (i > 0) { var q = pts[i - 1]; acc += Mathf.Sqrt((p.x - q.x) * (p.x - q.x) + (p.y - q.y) * (p.y - q.y) + (p.z - q.z) * (p.z - q.z)); }
                pos.Add(new Vector3(p.x - p.dx * p.w, p.y, p.z - p.dz * p.w)); pos.Add(new Vector3(p.x + p.dx * p.w, p.y, p.z + p.dz * p.w));
                uv.Add(new Vector2(0f, acc / uvScale)); uv.Add(new Vector2(1f, acc / uvScale));
                if (i < pts.Count - 1) { int a = i * 2; idx.Add(a); idx.Add(a + 2); idx.Add(a + 1); idx.Add(a + 1); idx.Add(a + 2); idx.Add(a + 3); }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(pos); mesh.SetUVs(0, uv); mesh.SetTriangles(idx, 0);
            var cols = new Color[pos.Count]; for (int i = 0; i < cols.Length; i++) cols[i] = Color.white; mesh.SetColors(cols);
            mesh.RecalculateBounds(); return mesh;
        }

        /// <summary>Nearest-track-sample info at (x, z) (Unity space): sample index, lap distance, signed lateral metres (+ right), distance and clearance beyond the corridor edge.</summary>
        public static bool TrackCoords(TerrainEnv env, float x, float z, out TrackCoord c, float maxD = 80f)
        {
            c = default(TrackCoord); var g = env.grid; var t = env.track;
            if (!g.Nearest(x, z, maxD)) return false;
            int i = g.i; c.i = i; c.d = g.d; c.s = i * t.ds; c.lat = (x - t.px[i]) * t.rx[i] + (z - t.pz[i]) * t.rz[i]; c.clear = g.d - t.corr[i];
            return true;
        }

        // ---------------------------------------------------------------- shader materials (all unlit, read the global clock)
        static Material NewMat(Transform owner, string shader, string name)
        {
            var m = DWMaterials.New(shader, name); Own(owner, m); return m;
        }

        /// <summary>Molten lava: scrolling crust over hot glow. hot / mid / crust hex colours; scale (uv -> noise), flow (uv.y per second), glow (brightness), world (pattern in world space).</summary>
        public static Material LavaMaterial(Transform owner, float flow = 0.35f, float scale = 3f, float glow = 1f, bool world = false, int hot = 0xffe070, int mid = 0xff5a14, int crust = 0x2a0c08)
        {
            var m = NewMat(owner, LavaShader, "lava");
            DWMaterials.SetColor(m, "_Hot", hot); DWMaterials.SetColor(m, "_Mid", mid); DWMaterials.SetColor(m, "_Crust", crust);
            m.SetFloat("_Scale", scale); m.SetFloat("_Flow", flow); m.SetFloat("_Glow", glow); m.SetFloat("_World", world ? 1f : 0f);
            return m;
        }

        /// <summary>Animated translucent water sheet over a road section (shallow water).</summary>
        public static Material RippleMaterial(Transform owner, int color = 0x6ee8ea, int deep = 0x1ea7c4, float alpha = 0.5f)
        {
            var m = NewMat(owner, RippleShader, "ripple");
            DWMaterials.SetColor(m, "_Color", color); DWMaterials.SetColor(m, "_Deep", deep); m.SetFloat("_Alpha", alpha);
            return m;
        }

        /// <summary>Aurora curtain: additive vertical ribbon with drifting bands. colors = [a, b, c].</summary>
        public static Material AuroraMaterial(Transform owner, int[] colors, float seed = 0f, float intensity = 0.9f)
        {
            var m = NewMat(owner, AuroraShader, "aurora");
            DWMaterials.SetColor(m, "_ColA", colors[0]); DWMaterials.SetColor(m, "_ColB", colors[1]); DWMaterials.SetColor(m, "_ColC", colors[2]);
            m.SetFloat("_Seed", seed); m.SetFloat("_Int", intensity); m.renderQueue = 3003;
            return m;
        }

        // ---------------------------------------------------------------- GPU point volumes
        static Material PointsMat(Transform owner, float mode, bool additive, string name)
        {
            var m = NewMat(owner, PointsShader, name);
            m.SetFloat("_Mode", mode); m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            return m;
        }

        /// <summary>Mesh of `n` camera-facing quads: position (per quad), corner, seed (uv1), colour.</summary>
        static Mesh QuadCloud(int n, Func<int, Vector3> pos, Func<int, Vector4> seed, Func<int, Color> color, string name)
        {
            var P = new Vector3[n * 4]; var C = new Vector2[n * 4]; var S = new Vector4[n * 4]; var K = new Color[n * 4]; var I = new int[n * 6];
            var cor = new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) };
            for (int i = 0; i < n; i++)
            {
                Vector3 p = pos != null ? pos(i) : Vector3.zero; Vector4 s = seed != null ? seed(i) : Vector4.zero; Color c = color != null ? color(i) : Color.white;
                for (int k = 0; k < 4; k++) { P[i * 4 + k] = p; C[i * 4 + k] = cor[k]; S[i * 4 + k] = s; K[i * 4 + k] = c; }
                int v = i * 4, t = i * 6; I[t] = v; I[t + 1] = v + 2; I[t + 2] = v + 1; I[t + 3] = v + 2; I[t + 4] = v + 3; I[t + 5] = v + 1;
            }
            var mesh = new Mesh { name = name };
            if (n * 4 > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = P; mesh.SetUVs(0, new List<Vector2>(C)); mesh.SetUVs(1, new List<Vector4>(S)); mesh.colors = K; mesh.triangles = I;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2e5f, 2e5f, 2e5f));
            return mesh;
        }

        /// <summary>A box of particles that wraps around the camera: embers, ash, snow, bubbles, dust motes. Add the returned object's updater (env updaters list).</summary>
        public sealed class Cloud { public GameObject go; public Material mat; public EnvUpdater Update; }

        public static Cloud Ambient(Transform group, AmbientOpts o, string name = "ambient")
        {
            // web LCG: r = (r * 9301 + 49297) % 233280
            double r = o.seed * 9301 + 49297; Func<float> rnd = () => { r = (r * 9301 + 49297) % 233280; return (float)(r / 233280); };
            var seeds = new Vector4[o.count]; for (int i = 0; i < o.count; i++) seeds[i] = new Vector4(rnd(), rnd(), rnd(), rnd());
            var mesh = QuadCloud(o.count, null, i => seeds[i], null, name); Own(group, mesh);
            var mat = PointsMat(group, 0f, o.additive, name);
            mat.SetVector("_Box", o.box); mat.SetVector("_Vel", o.vel); mat.SetFloat("_Sway", o.sway); mat.SetFloat("_Size", o.size);
            DWMaterials.SetColor(mat, "_ColA", o.colorA); DWMaterials.SetColor(mat, "_ColB", o.colorB); mat.SetFloat("_Alpha", o.alpha); mat.SetFloat("_Near", o.fadeNear);
            mat.renderQueue = 3004;
            var go = MeshUtil.Make(name, group, mesh, mat, false, false); go.GetComponent<MeshRenderer>().allowOcclusionWhenDynamic = false;
            var cloud = new Cloud { go = go, mat = mat };
            cloud.Update = (dt, t, cam, focus, hasFocus) => { if (cam != null) mat.SetVector("_Center", cam.transform.position); };
            return cloud;
        }

        /// <summary>Soft additive halos at fixed WORLD positions (lava glow, crater halo). fogNear / fogFar = camera distance over which they fade out.</summary>
        public static GameObject Glow(Transform group, IList<GlowPt> list, string name = "glow", float twinkle = 0.12f, float fogNear = 40f, float fogFar = 420f)
        {
            var mesh = QuadCloud(list.Count, i => new Vector3(list[i].x, list[i].y, list[i].z), i => new Vector4(list[i].size, list[i].phase, 0f, 0f), i => Hex.Linear(list[i].color), name);
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(2e5f, 2e5f, 2e5f)); Own(group, mesh);
            var mat = PointsMat(group, 2f, true, name);
            mat.SetFloat("_Twinkle", twinkle); mat.SetFloat("_FogNear", fogNear); mat.SetFloat("_FogFar", fogFar); mat.renderQueue = 3008;
            return MeshUtil.Make(name, group, mesh, mat, false, false);
        }

        /// <summary>Flat constant-pixel-size points (THREE.Points with sizeAttenuation false), drawn without depth test: the ice theme's star dome. Object-space positions.</summary>
        public static GameObject FlatPoints(Transform group, IList<Vector3> pos, int color, float px, float alpha, string name = "points")
        {
            var mesh = QuadCloud(pos.Count, i => pos[i], i => new Vector4(px, 0f, 0f, 0f), i => Hex.Linear(color), name); Own(group, mesh);
            var mat = PointsMat(group, 3f, false, name); mat.SetFloat("_Alpha", alpha); mat.SetFloat("_ZTest", (float)UnityEngine.Rendering.CompareFunction.Always); mat.renderQueue = 2999;
            return MeshUtil.Make(name, group, mesh, mat, false, false);
        }

        /// <summary>Ballistic glowing eruption bombs launched in bursts from `centre` (volcano crater).</summary>
        public static GameObject Bombs(Transform group, Vector3 centre, int count = 90, string name = "bombs")
        {
            var seeds = new Vector4[count];
            for (int i = 0; i < count; i++) seeds[i] = new Vector4((float)Prim.Hash3(i, 0, 9) , (float)Prim.Hash3(i, 1, 9), (float)Prim.Hash3(i, 2, 9), (float)Prim.Hash3(i, 3, 9));
            var mesh = QuadCloud(count, null, i => seeds[i], null, name); Own(group, mesh);
            var mat = PointsMat(group, 1f, true, name); mat.SetVector("_Center", centre); mat.renderQueue = 3012;
            return MeshUtil.Make(name, group, mesh, mat, false, false);
        }
    }
}
