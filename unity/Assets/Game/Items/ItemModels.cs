// Procedural models for items, traps, projectiles and effects (port of src/items/models.js). All vertex-coloured, flat-shaded, toy-like.
// Built with Mesher.Web(): the builder code below uses the WEB numbers verbatim (see Mesher.cs for the mirroring); node transforms set on the
// resulting Transforms go through Web.Pos / Web.Rot, which convert web-space values to the Unity (mirrored) frame:
//   position (x, y, z) -> (-x, y, z);   euler rotation about X unchanged, about Y / Z negated.
// Meshes are cached for the life of the process (tiny); materials come from DWMaterials / ItemMats and are re-created when Unity destroys them.
// Local space of every model: +Z forward, +Y up, origin at the centre of the base.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>Web -> Unity conversions for node transforms of web-built hierarchies.</summary>
    public static class Web
    {
        public static Vector3 Pos(float x, float y, float z) { return new Vector3(-x, y, z); }
        public static Quaternion Rot(float rx, float ry, float rz) { return Quaternion.Euler(rx * Mathf.Rad2Deg, -ry * Mathf.Rad2Deg, -rz * Mathf.Rad2Deg); }
    }

    /// <summary>Triangle-list primitives that Mesher / Prim do not have (torus, partial sphere, open cylinder, extruded profile).</summary>
    public static class ItemPrims
    {
        static void Tri(List<Vector3> o, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            var cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(cr, outward) < 0f) { o.Add(a); o.Add(c); o.Add(b); } else { o.Add(a); o.Add(b); o.Add(c); }
        }

        /// <summary>THREE.TorusGeometry(radius, tube, radialSegments, tubularSegments, arc) in the XY plane (ring axis = +Z).</summary>
        public static Vector3[] Torus(float radius, float tube, int radial, int tubular, float arc = Mathf.PI * 2f)
        {
            var o = new List<Vector3>(); var g = new Vector3[radial + 1, tubular + 1]; var ctr = new Vector3[tubular + 1];
            for (int j = 0; j <= radial; j++)
                for (int i = 0; i <= tubular; i++)
                {
                    float u = (float)i / tubular * arc, v = (float)j / radial * Mathf.PI * 2f;
                    g[j, i] = new Vector3((radius + tube * Mathf.Cos(v)) * Mathf.Cos(u), (radius + tube * Mathf.Cos(v)) * Mathf.Sin(u), tube * Mathf.Sin(v));
                    ctr[i] = new Vector3(radius * Mathf.Cos(u), radius * Mathf.Sin(u), 0f);
                }
            for (int j = 1; j <= radial; j++)
                for (int i = 1; i <= tubular; i++)
                {
                    Vector3 a = g[j, i - 1], b = g[j - 1, i - 1], c = g[j - 1, i], d = g[j, i];
                    Tri(o, a, b, d, a - ctr[i - 1] + (d - ctr[i]));
                    Tri(o, b, c, d, b - ctr[i - 1] + (c - ctr[i]) + (d - ctr[i]));
                }
            return o.ToArray();
        }

        /// <summary>THREE.SphereGeometry(radius, ws, hs, 0, 2PI, 0, thetaLen): a cap (thetaLen = PI is the full sphere). Outward facing.</summary>
        public static Vector3[] SphereCap(float radius, int ws, int hs, float thetaLen)
        {
            var o = new List<Vector3>(); var g = new Vector3[hs + 1, ws + 1];
            for (int iy = 0; iy <= hs; iy++)
            {
                float v = (float)iy / hs;
                for (int ix = 0; ix <= ws; ix++)
                {
                    float u = (float)ix / ws;
                    g[iy, ix] = new Vector3(-radius * Mathf.Cos(u * Mathf.PI * 2f) * Mathf.Sin(v * thetaLen), radius * Mathf.Cos(v * thetaLen), radius * Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Sin(v * thetaLen));
                }
            }
            for (int iy = 0; iy < hs; iy++)
                for (int ix = 0; ix < ws; ix++)
                {
                    Vector3 a = g[iy, ix + 1], b = g[iy, ix], c = g[iy + 1, ix], d = g[iy + 1, ix + 1];
                    if (iy != 0) Tri(o, a, b, d, a + b + d);
                    if (thetaLen < Mathf.PI || iy != hs - 1) Tri(o, b, c, d, b + c + d);
                }
            return o.ToArray();
        }

        /// <summary>Open (capless) cylinder side wall, axis +Y; outward facing (double-sided materials show the inside).</summary>
        public static Vector3[] OpenCylinder(float rTop, float rBot, float h, int seg)
        {
            var o = new List<Vector3>(); float hh = h / 2f;
            for (int i = 0; i < seg; i++)
            {
                float t0 = (float)i / seg * Mathf.PI * 2f, t1 = (float)(i + 1) / seg * Mathf.PI * 2f;
                Vector3 t00 = new Vector3(rTop * Mathf.Sin(t0), hh, rTop * Mathf.Cos(t0)), t11 = new Vector3(rTop * Mathf.Sin(t1), hh, rTop * Mathf.Cos(t1));
                Vector3 b00 = new Vector3(rBot * Mathf.Sin(t0), -hh, rBot * Mathf.Cos(t0)), b11 = new Vector3(rBot * Mathf.Sin(t1), -hh, rBot * Mathf.Cos(t1));
                var n = new Vector3(Mathf.Sin((t0 + t1) / 2f), (rBot - rTop) / h, Mathf.Cos((t0 + t1) / 2f));
                Tri(o, t00, b00, t11, n); Tri(o, t11, b00, b11, n);
            }
            return o.ToArray();
        }

        /// <summary>Sample a cubic bezier into `pts` (first point not repeated when `skipFirst`).</summary>
        public static void Bezier(List<Vector2> pts, Vector2 p0, Vector2 p1, Vector2 p2, Vector2 p3, int segs)
        {
            for (int i = 1; i <= segs; i++)
            {
                float t = (float)i / segs, u = 1f - t;
                pts.Add(u * u * u * p0 + 3f * u * u * t * p1 + 3f * u * t * t * p2 + t * t * t * p3);
            }
        }

        static float Area(List<Vector2> p) { float a = 0f; for (int i = 0; i < p.Count; i++) { var u = p[i]; var v = p[(i + 1) % p.Count]; a += u.x * v.y - v.x * u.y; } return a * 0.5f; }
        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = (p.x - b.x) * (a.y - b.y) - (a.x - b.x) * (p.y - b.y), d2 = (p.x - c.x) * (b.y - c.y) - (b.x - c.x) * (p.y - c.y), d3 = (p.x - a.x) * (c.y - a.y) - (c.x - a.x) * (p.y - a.y);
            bool neg = d1 < 0f || d2 < 0f || d3 < 0f, pos = d1 > 0f || d2 > 0f || d3 > 0f; return !(neg && pos);
        }

        /// <summary>Ear-clipping triangulation of a simple polygon (index triples, counter-clockwise).</summary>
        public static List<int> Triangulate(List<Vector2> poly)
        {
            var idx = new List<int>(); int n = poly.Count; var tris = new List<int>();
            for (int i = 0; i < n; i++) idx.Add(i);
            if (Area(poly) < 0f) idx.Reverse();
            int guard = 0;
            while (idx.Count > 3 && guard++ < 5000)
            {
                bool clipped = false;
                for (int i = 0; i < idx.Count; i++)
                {
                    int ia = idx[(i + idx.Count - 1) % idx.Count], ib = idx[i], ic = idx[(i + 1) % idx.Count];
                    Vector2 a = poly[ia], b = poly[ib], c = poly[ic];
                    if ((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) <= 1e-9f) continue;    // reflex / degenerate
                    bool ear = true;
                    for (int j = 0; j < idx.Count && ear; j++) { int k = idx[j]; if (k == ia || k == ib || k == ic) continue; if (InTri(poly[k], a, b, c)) ear = false; }
                    if (!ear) continue;
                    tris.Add(ia); tris.Add(ib); tris.Add(ic); idx.RemoveAt(i); clipped = true; break;
                }
                if (!clipped) break;
            }
            if (idx.Count == 3) { tris.Add(idx[0]); tris.Add(idx[1]); tris.Add(idx[2]); }
            return tris;
        }

        /// <summary>Extrude a profile polygon (px = along Z, py = up Y) across X in [-w/2, w/2] (the web wave: ExtrudeGeometry + rotateY(-PI/2)). Outward facing, web space.</summary>
        public static Vector3[] ExtrudeProfile(List<Vector2> poly, float w)
        {
            var o = new List<Vector3>(); float hx = w / 2f; bool ccw = Area(poly) > 0f;
            Func3 P = (p, x) => new Vector3(x, p.y, p.x);
            var t = Triangulate(poly);
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 a = P(poly[t[i]], hx), b = P(poly[t[i + 1]], hx), c = P(poly[t[i + 2]], hx); Tri(o, a, b, c, Vector3.right);
                a = P(poly[t[i]], -hx); b = P(poly[t[i + 1]], -hx); c = P(poly[t[i + 2]], -hx); Tri(o, a, b, c, Vector3.left);
            }
            for (int i = 0; i < poly.Count; i++)
            {
                Vector2 u = poly[i], v = poly[(i + 1) % poly.Count], e = v - u; if (e.sqrMagnitude < 1e-12f) continue;
                Vector2 n2 = ccw ? new Vector2(e.y, -e.x) : new Vector2(-e.y, e.x); var n = new Vector3(0f, n2.y, n2.x);
                Vector3 a = P(u, -hx), b = P(u, hx), c = P(v, -hx), d = P(v, hx);
                Tri(o, a, b, c, n); Tri(o, b, d, c, n);
            }
            return o.ToArray();
        }
        delegate Vector3 Func3(Vector2 p, float x);
    }

    /// <summary>Materials used by the item views (cached; recreated when destroyed).</summary>
    public static class ItemMats
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static Material Make(string key, System.Action<Material> setup, string shader)
        {
            Material m; if (cache.TryGetValue(key, out m) && m != null) return m;
            m = DWMaterials.New(shader, key); setup(m); cache[key] = m; return m;
        }
        public static Material Solid { get { return DWMaterials.Lit(false, false); } }
        public static Material Shiny { get { return DWMaterials.LitEmissive(0x331a10); } }
        public static Material Glow { get { return DWMaterials.Unlit(null, true, false, 0f, 0f, "items:glow"); } }
        public static Material GlowOffset { get { return DWMaterials.Unlit(null, true, false, -3f, -3f, "items:glowoff"); } }
        /// <summary>Lit, optionally double sided, with a constant emission.</summary>
        public static Material LitEm(string key, bool doubleSided, int emissionHex)
        {
            return Make("items:lit:" + key, m => { m.SetFloat("_Cull", doubleSided ? 0f : 2f); m.SetFloat("_Receive", 0f); var c = Hex.Linear(emissionHex); m.SetVector("_Emission", new Vector4(c.r, c.g, c.b, 0f)); }, DWMaterials.LitShader);
        }
        /// <summary>Unlit alpha-blended (tint alpha = opacity), no depth write.</summary>
        public static Material Alpha(string key, bool doubleSided, float offset, int queue = 3001, Texture tex = null)
        {
            return Make("items:alpha:" + key, m =>
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.SetFloat("_Fog", 1f); m.SetFloat("_Cull", doubleSided ? 0f : 2f); m.SetFloat("_OffsetFactor", offset); m.SetFloat("_OffsetUnits", offset); m.renderQueue = queue;
                if (tex != null) m.SetTexture("_MainTex", tex);
            }, DWMaterials.UnlitShader);
        }
        public static Material Add(string key, bool doubleSided, float offset, int queue = 3002, Texture tex = null)
        {
            return Make("items:add:" + key, m =>
            {
                m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                m.SetFloat("_ZWrite", 0f); m.SetFloat("_Fog", 0f); m.SetFloat("_Cull", doubleSided ? 0f : 2f); m.SetFloat("_OffsetFactor", offset); m.SetFloat("_OffsetUnits", offset); m.renderQueue = queue;
                if (tex != null) m.SetTexture("_MainTex", tex);
            }, DWMaterials.UnlitShader);
        }
        public static Material Opaque(string key, Texture tex)
        {
            return Make("items:opaque:" + key, m => { m.SetFloat("_Fog", 1f); m.SetFloat("_Cull", 2f); if (tex != null) m.SetTexture("_MainTex", tex); }, DWMaterials.UnlitShader);
        }
        public static void Clear() { foreach (var m in cache.Values) if (m != null) ItemMem.Kill(m); cache.Clear(); }
    }

    /// <summary>A built model: the root plus the named parts the views animate.</summary>
    public sealed class ItemModel
    {
        public GameObject root; public Transform wingL, wingR, crab, shine, blob, claw0, claw1, jaw0, jaw1, body, rim;
        public Material instMat;      // per-instance material (bubble), destroyed with the model
        public void Destroy() { if (instMat != null) ItemMem.Kill(instMat); if (root != null) ItemMem.Kill(root); }
    }

    public static class ItemModels
    {
        static readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static Mesh MeshOf(string key, System.Action<Mesher> build)
        {
            Mesh m; if (meshes.TryGetValue(key, out m) && m != null) return m;
            var mesher = Mesher.Web(); build(mesher); m = mesher.Build("item:" + key); meshes[key] = m; return m;
        }
        static GameObject Part(string key, System.Action<Mesher> build, Material mat, Transform parent, bool cast = true)
        {
            var go = MeshUtil.Make(key, parent, MeshOf(key, build), mat, cast, false); return go;
        }
        static ItemModel NewModel(string name, Transform parent)
        {
            var go = new GameObject(name); if (parent != null) go.transform.SetParent(parent, false); return new ItemModel { root = go };
        }

        // ------------------------------------------------------------------ chili
        static void ChiliGeo(Mesher m)
        {
            var pts = new Vector3[8];
            for (int i = 0; i <= 7; i++) { float t = i / 7f; pts[i] = V(Mathf.Sin(t * 1.25f) * 0.18f * (t * 2f), -0.42f + t * 0.9f, 0f); }
            for (int i = 0; i < 7; i++)
            {
                float t = i / 7f, u = (i + 1) / 7f;
                float r0 = 0.21f * (1f - 0.1f * Mathf.Sin(t * 3f)) * (1f - t * 0.78f), r1 = 0.21f * (1f - u * 0.78f);
                m.Tube(pts[i], pts[i + 1], Mathf.Max(0.03f, r0), Mathf.Max(0.03f, r1), 8, i % 2 == 1 ? 0xf0261d : 0xff3a24);
            }
            for (int i = 0; i < 5; i++) m.Tube(V(pts[i].x - 0.07f, pts[i].y, 0.1f), V(pts[i + 1].x - 0.06f, pts[i + 1].y, 0.09f), 0.035f, 0.03f, 5, 0xff9a80);     // shiny highlight strip
            m.Sphere(0.035f, 0x8e1210, Xf.At(pts[7].x, pts[7].y + 0.02f, 0f));
            m.Cyl(0.07f, 0.06f, 0.2f, 7, 0x2aa84a, new Xf { x = pts[0].x - 0.02f, y = -0.5f, z = 0f, rz = 0.15f });                 // stem + cap
            m.Sphere(0.2f, 0x35c15a, new Xf { x = 0f, y = -0.42f, z = 0f, sy = 0.35f }, 8, 5);
            m.Cyl(0.03f, 0.05f, 0.22f, 6, 0x1d7d38, new Xf { x = -0.07f, y = -0.62f, z = 0f, rz = 0.55f });
        }
        public static ItemModel Chili(Transform parent = null)
        {
            var md = NewModel("chili", parent); Part("chili", ChiliGeo, ItemMats.Solid, md.root.transform); return md;
        }
        public static ItemModel TripleChili(Transform parent = null)
        {
            var md = NewModel("triple", parent);
            for (int i = 0; i < 3; i++)
            {
                int k = i - 1; var c = Chili(md.root.transform).root.transform;
                c.localPosition = Web.Pos(k * 0.38f, k == 0 ? 0.06f : 0f, 0f); c.localRotation = Web.Rot(0f, 0f, -k * 0.35f); c.localScale = Vector3.one * 0.85f;
            }
            return md;
        }

        // ------------------------------------------------------------------ coconut + pie
        public static ItemModel Coconut(Transform parent = null)
        {
            var md = NewModel("coconut", parent);
            Part("coconut", m =>
            {
                m.Ico(0.5f, 0x7a4a24, default(Xf), 1);
                m.Ico(0.43f, 0x9b6a38, new Xf { y = 0.1f, sy = 1.02f }, 1);                                       // lighter husk patches
                m.Cyl(0.505f, 0.505f, 0.07f, 14, 0x4d2c14, new Xf { y = 0f });                                    // dark band
                m.Cyl(0.505f, 0.505f, 0.07f, 14, 0x4d2c14, new Xf { rz = Mathf.PI / 2f });
                float[][] eyes = { new[] { 0f, 0.28f, 0.4f }, new[] { -0.16f, 0.18f, 0.43f }, new[] { 0.16f, 0.18f, 0.43f } };                  // three "eyes"
                foreach (var e in eyes) m.Sphere(0.075f, 0x1d1008, Xf.At(e[0], e[1], e[2]), 6, 4);
            }, ItemMats.Solid, md.root.transform);
            return md;
        }
        public static ItemModel Pie(Transform parent = null)
        {
            var md = NewModel("pie", parent);
            Part("pie", m =>
            {
                m.Cyl(0.52f, 0.4f, 0.22f, 14, 0xc9ccd4, new Xf { y = 0f });                                       // tin
                m.Cyl(0.46f, 0.46f, 0.12f, 14, 0xe29a3c, new Xf { y = 0.14f });                                   // crust
                m.Sphere(0.46f, 0xf0b252, new Xf { y = 0.17f, sy = 0.38f }, 14, 5);                               // dome
                for (int i = 0; i < 4; i++) m.Box(0.95f, 0.04f, 0.08f, 0xb8681e, new Xf { y = 0.34f, ry = i * Mathf.PI / 4f });
                m.Sphere(0.07f, 0xd61f3f, Xf.At(0f, 0.42f, 0f), 6, 4);                                            // cherry
                m.Sphere(0.06f, 0xd61f3f, Xf.At(0.2f, 0.36f, 0.1f), 6, 4);
            }, ItemMats.Solid, md.root.transform);
            return md;
        }

        // ------------------------------------------------------------------ gull / parrot
        struct BirdPal { public int body, belly, head, beak, tail, wing, tip, crest; }
        static readonly BirdPal GullPal = new BirdPal { body = 0xf7f9fc, belly = 0xffffff, head = 0xf7f9fc, beak = 0xffa31a, tail = 0xc9d2de, wing = 0xdde4ee, tip = 0x2c3442, crest = -1 };
        static readonly BirdPal ParrotPal = new BirdPal { body = 0x2fc65a, belly = 0xffd23a, head = 0xe63946, beak = 0xffe9a0, tail = 0x1e88e5, wing = 0x1fae4d, tip = 0xff6b1a, crest = 0xe63946 };

        static void BirdGeo(Mesher m, BirdPal P)
        {
            m.Sphere(0.42f, P.body, new Xf { y = 0f, z = 0f, sx = 0.8f, sy = 0.75f, sz = 1.2f }, 10, 8);
            m.Sphere(0.3f, P.belly, new Xf { y = -0.1f, z = 0.05f, sx = 0.75f, sy = 0.6f, sz = 1.0f }, 8, 6);
            m.Sphere(0.24f, P.head, new Xf { y = 0.32f, z = 0.38f }, 10, 8);
            m.Cone(0.09f, 0.3f, 6, P.beak, new Xf { y = 0.28f, z = 0.66f, rx = Mathf.PI / 2f });
            m.Sphere(0.045f, 0x101820, Xf.At(0.13f, 0.4f, 0.53f), 5, 4); m.Sphere(0.045f, 0x101820, Xf.At(-0.13f, 0.4f, 0.53f), 5, 4);
            m.Sphere(0.02f, 0xffffff, Xf.At(0.14f, 0.42f, 0.56f), 4, 3); m.Sphere(0.02f, 0xffffff, Xf.At(-0.12f, 0.42f, 0.56f), 4, 3);
            m.Box(0.34f, 0.05f, 0.5f, P.tail, new Xf { y = 0.02f, z = -0.62f, rx = 0.18f });
            if (P.crest >= 0) { m.Cone(0.07f, 0.3f, 5, P.crest, new Xf { y = 0.62f, z = 0.3f, rx = -0.5f }); m.Cone(0.06f, 0.24f, 5, P.crest, new Xf { y = 0.58f, z = 0.22f, rx = -0.9f, rz = 0.2f }); }
            m.Cyl(0.02f, 0.02f, 0.2f, 4, P.beak, new Xf { x = 0.12f, y = -0.4f, z = 0.02f }); m.Cyl(0.02f, 0.02f, 0.2f, 4, P.beak, new Xf { x = -0.12f, y = -0.4f, z = 0.02f });
        }
        static void WingGeo(Mesher m, BirdPal P)
        {
            // wing built outward along +X (mirrored by scale); root at origin
            m.Box(0.6f, 0.06f, 0.55f, P.wing, new Xf { x = 0.3f, z = 0f, rz = 0.05f });
            m.Box(0.55f, 0.05f, 0.5f, P.wing, new Xf { x = 0.85f, z = -0.06f, rz = 0.1f });
            m.Box(0.45f, 0.04f, 0.38f, P.tip, new Xf { x = 1.35f, z = -0.1f, rz = 0.15f });
            m.Cone(0.2f, 0.4f, 4, P.tip, new Xf { x = 1.7f, y = 0.07f, z = -0.16f, rz = -Mathf.PI / 2f });
        }
        static ItemModel Bird(BirdPal P, string key, Transform parent)
        {
            var md = NewModel(key, parent);
            Part(key + ":body", m => BirdGeo(m, P), ItemMats.Solid, md.root.transform);
            var wl = new GameObject("wingL").transform; var wr = new GameObject("wingR").transform; wl.SetParent(md.root.transform, false); wr.SetParent(md.root.transform, false);
            var a = Part(key + ":wing", m => WingGeo(m, P), ItemMats.Solid, wl); var b = Part(key + ":wing", m => WingGeo(m, P), ItemMats.Solid, wr);
            b.transform.localScale = new Vector3(-1f, 1f, 1f);
            wl.localPosition = Web.Pos(0.18f, 0.12f, 0.05f); wr.localPosition = Web.Pos(-0.18f, 0.12f, 0.05f);
            md.wingL = wl; md.wingR = wr; return md;
        }
        public static ItemModel Gull(Transform parent = null) { return Bird(GullPal, "gull", parent); }
        public static ItemModel Parrot(Transform parent = null) { return Bird(ParrotPal, "parrot", parent); }
        public static void FlapWings(ItemModel md, float t)
        {
            float a = Mathf.Sin(t) * 0.75f;
            md.wingL.localRotation = Web.Rot(0f, 0f, a); md.wingR.localRotation = Web.Rot(0f, 0f, -a);
        }

        // ------------------------------------------------------------------ crab trap
        public static ItemModel CrabTrap(Transform parent = null)
        {
            var md = NewModel("crabtrap", parent); var root = md.root.transform;
            Part("crab:cage", m =>
            {
                m.Cyl(1.15f, 1.2f, 0.16f, 18, 0x8a5a2c, new Xf { y = 0.08f });                                       // base ring
                m.Cyl(1.0f, 1.0f, 0.12f, 18, 0x6b4220, new Xf { y = 0.14f });
                for (int i = 0; i < 9; i++)                                                                           // dome ribs
                {
                    float a = (i / 9f) * Mathf.PI;
                    for (int s = 0; s < 6; s++)
                    {
                        float t0 = (s / 6f) * Mathf.PI / 2f, t1 = ((s + 1) / 6f) * Mathf.PI / 2f;
                        Vector3 p0 = V(Mathf.Cos(a) * Mathf.Cos(t0) * 1.05f, 0.15f + Mathf.Sin(t0) * 0.95f, Mathf.Sin(a) * Mathf.Cos(t0) * 1.05f), p1 = V(Mathf.Cos(a) * Mathf.Cos(t1) * 1.05f, 0.15f + Mathf.Sin(t1) * 0.95f, Mathf.Sin(a) * Mathf.Cos(t1) * 1.05f);
                        Vector3 q0 = V(-p0.x, p0.y, -p0.z), q1 = V(-p1.x, p1.y, -p1.z);
                        m.Tube(p0, p1, 0.045f, 0.045f, 5, 0xc8934a); m.Tube(q0, q1, 0.045f, 0.045f, 5, 0xc8934a);
                    }
                }
                for (int k = 1; k <= 2; k++) { float r = 1.05f * Mathf.Cos(k * 0.5f), y = 0.15f + Mathf.Sin(k * 0.5f) * 0.95f; m.Add(ItemPrims.Torus(r, 0.04f, 5, 18), new Xf { y = y, rx = Mathf.PI / 2f }, 0xa87534); }
            }, ItemMats.Solid, root);
            var crab = new GameObject("crab").transform; crab.SetParent(root, false); crab.localPosition = new Vector3(0f, 0.45f, 0f);
            Part("crab:body", m =>
            {
                m.Sphere(0.5f, 0xff4b2e, new Xf { y = 0f, sy = 0.55f, sz = 0.85f }, 12, 8);
                m.Sphere(0.34f, 0xff7a55, new Xf { y = 0.1f, sy = 0.4f, sz = 0.65f }, 10, 6);
                foreach (float s in new[] { -1f, 1f })                                                                 // eye stalks + legs
                {
                    m.Cyl(0.04f, 0.04f, 0.22f, 5, 0xe03a20, new Xf { x = 0.17f * s, y = 0.32f, z = 0.28f });
                    m.Sphere(0.1f, 0xffffff, Xf.At(0.17f * s, 0.46f, 0.3f), 7, 5); m.Sphere(0.05f, 0x101820, Xf.At(0.17f * s, 0.46f, 0.38f), 5, 4);
                    for (int i = 0; i < 3; i++) m.Tube(V(0.4f * s, 0f, 0.1f - i * 0.2f), V(0.8f * s, -0.25f, 0.2f - i * 0.28f), 0.05f, 0.035f, 5, 0xe03a20);
                }
            }, ItemMats.Solid, crab);
            for (int side = -1; side <= 1; side += 2)
            {
                var c = new GameObject("claw").transform; c.SetParent(crab, false);
                var arm = Part("crab:claw", m =>
                {
                    m.Tube(V(0f, 0f, 0f), V(0f, 0f, 0.5f), 0.07f, 0.06f, 6, 0xe03a20);
                    m.Sphere(0.2f, 0xff4b2e, new Xf { z = 0.6f, sx = 1.0f, sy = 0.7f, sz = 1.2f }, 8, 6);
                    m.Cone(0.11f, 0.38f, 6, 0xff7a55, new Xf { y = 0.07f, z = 0.88f, rx = Mathf.PI / 2f });
                }, ItemMats.Solid, c).transform;
                var jaw = Part("crab:jaw", m => m.Cone(0.11f, 0.38f, 6, 0xff7a55, new Xf { y = -0.07f, z = 0.88f, rx = Mathf.PI / 2f }), ItemMats.Solid, c).transform;
                c.localPosition = Web.Pos(side * 0.45f, 0.02f, 0.2f); c.localRotation = Web.Rot(0f, side * 0.55f, 0f);
                if (side < 0) { md.claw0 = arm; md.jaw0 = jaw; } else { md.claw1 = arm; md.jaw1 = jaw; }
            }
            md.crab = crab; return md;
        }
        /// <summary>Open (0) .. closed (1) animation of the crab claws.</summary>
        public static void SetClaws(ItemModel md, float closed, float t)
        {
            float w = (1f - closed) * (0.45f + 0.08f * Mathf.Sin(t * 5f));
            md.jaw0.localRotation = md.jaw1.localRotation = Quaternion.Euler(w * Mathf.Rad2Deg, 0f, 0f);
            md.claw0.localRotation = md.claw1.localRotation = Quaternion.Euler(-w * 0.4f * Mathf.Rad2Deg, 0f, 0f);
        }

        // ------------------------------------------------------------------ slick
        static Mesh slickMesh;
        public static ItemModel Slick(Transform parent = null)
        {
            var md = NewModel("slick", parent); var root = md.root.transform;
            if (slickMesh == null)
            {
                // wobbly blob disc (upward facing, vertex coloured: sunny centre, orange rim); web space -> mirrored like Mesher.Web
                const int seg = 28; var m = Mesher.Web();
                System.Func<float, float> R = a => 2.35f * (1f + 0.12f * Mathf.Sin(a * 3f + 1f) + 0.08f * Mathf.Sin(a * 5f + 2f) + 0.05f * Mathf.Sin(a * 2f));
                var c0 = Hex.Linear(0xffe066); var c1 = Hex.Linear(0xff9b21);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = (float)i / seg * Mathf.PI * 2f, a1 = (float)(i + 1) / seg * Mathf.PI * 2f; float r0 = R(a0), r1 = R(a1);
                    Vector3 a = V(0f, 0f, 0f), b = V(Mathf.Sin(a0) * r0, 0f, Mathf.Cos(a0) * r0), c = V(Mathf.Sin(a1) * r1, 0f, Mathf.Cos(a1) * r1);
                    // outward = +Y: web CCW seen from above
                    var cr = Vector3.Cross(b - a, c - a); if (cr.y < 0f) { var t = b; b = c; c = t; }
                    m.Tri(a, b, c, c0);
                }
                slickMesh = m.Build("item:slick");
                // outer vertices get the rim colour (the centre vertex keeps c0): rebuild colours by radius
                var vs = slickMesh.vertices; var cols = new Color[vs.Length];
                for (int i = 0; i < vs.Length; i++) { float r = Mathf.Sqrt(vs[i].x * vs[i].x + vs[i].z * vs[i].z); cols[i] = r < 0.01f ? c0 : c1; }
                slickMesh.colors = cols;
            }
            var blob = MeshUtil.Make("blob", root, slickMesh, ItemMats.Alpha("slick", true, -2f, 3000), false, false);
            blob.transform.localPosition = new Vector3(0f, 0.07f, 0f); md.blob = blob.transform;
            blob.AddComponent<TintOpacity>().SetOpacity(0.88f);
            var shine = Part("slick:shine", m =>
            {
                m.Cyl(0.8f, 0.8f, 0.02f, 14, 0xfff6c8, new Xf { x = -0.5f, z = 0.4f, sz = 0.55f, y = 0f });
                m.Cyl(0.35f, 0.35f, 0.02f, 10, 0xffffff, new Xf { x = 0.9f, z = -0.7f, sz = 0.6f });
                float[][] glints = { new[] { 1.3f, 0.9f, 0.34f }, new[] { -1.4f, -0.7f, 0.28f }, new[] { 0.1f, -1.4f, 0.24f } };
                foreach (var g in glints) { float x = g[0], z = g[1], s = g[2]; m.Box(s * 0.25f, 0.02f, s * 1.5f, 0xffffff, new Xf { x = x, z = z }); m.Box(s * 1.5f, 0.02f, s * 0.25f, 0xffffff, new Xf { x = x, z = z }); }
            }, ItemMats.GlowOffset, root, false);
            shine.transform.localPosition = new Vector3(0f, 0.1f, 0f); md.shine = shine.transform;
            var bottle = Part("slick:bottle", m =>
            {
                m.Cyl(0.18f, 0.2f, 0.6f, 8, 0xff7a1a, new Xf { y = 0.3f }); m.Cyl(0.1f, 0.18f, 0.12f, 8, 0xff7a1a, new Xf { y = 0.64f });
                m.Cyl(0.07f, 0.07f, 0.14f, 8, 0xffffff, new Xf { y = 0.76f }); m.Cyl(0.2f, 0.2f, 0.2f, 8, 0xfff2b0, new Xf { y = 0.28f });
                m.Sphere(0.07f, 0xff3d2e, Xf.At(0f, 0.28f, 0.2f), 5, 4);
            }, ItemMats.Solid, root).transform;
            bottle.localPosition = Web.Pos(0.5f, 0.05f, -0.2f); bottle.localRotation = Web.Rot(0f, 0.8f, 0.5f);
            return md;
        }

        // ------------------------------------------------------------------ jelly
        public static ItemModel Jelly(Transform parent = null)
        {
            var md = NewModel("jelly", parent); var root = md.root.transform;
            Part("jelly:bell", m => m.Add(ItemPrims.SphereCap(0.62f, 16, 10, Mathf.PI * 0.56f), default(Xf), 0xff7ad9), ItemMats.LitEm("jelly", false, 0xa0206a), root, false);
            Part("jelly:tent", m =>
            {
                for (int i = 0; i < 7; i++)
                {
                    float a = (i / 7f) * Mathf.PI * 2f, x = Mathf.Cos(a) * 0.38f, z = Mathf.Sin(a) * 0.38f; Vector3 prev = V(x, 0f, z);
                    for (int s = 1; s <= 4; s++)
                    {
                        Vector3 nxt = V(x * (1f - s * 0.1f) + Mathf.Sin(s * 1.7f + i) * 0.1f, -s * 0.28f, z * (1f - s * 0.1f) + Mathf.Cos(s * 1.3f + i) * 0.1f);
                        m.Tube(prev, nxt, 0.06f - s * 0.01f, 0.05f - s * 0.01f, 5, s % 2 == 1 ? 0xffb3ec : 0xff7ad9); prev = nxt;
                    }
                }
                m.Sphere(0.12f, 0xfff3a0, Xf.At(0.2f, 0.34f, 0.3f), 6, 4); m.Sphere(0.1f, 0xfff3a0, Xf.At(-0.25f, 0.3f, 0.28f), 6, 4);
                foreach (float s in new[] { -1f, 1f }) m.Sphere(0.06f, 0x101820, Xf.At(0.2f * s, 0.1f, 0.58f), 5, 4);
            }, ItemMats.Shiny, root);
            return md;
        }

        // ------------------------------------------------------------------ anchor
        public static ItemModel Anchor(Transform parent = null)
        {
            var md = NewModel("anchor", parent);
            var g = Part("anchor", m =>
            {
                const int steel = 0x56708f, dark = 0x34495e, light = 0x8aa4c2, rope = 0xd9b26f;
                m.Cyl(0.14f, 0.18f, 2.6f, 8, steel, new Xf { y = 1.3f });                                              // shank
                m.Cyl(0.07f, 0.07f, 1.5f, 6, dark, new Xf { y = 2.55f, rz = Mathf.PI / 2f });                          // stock (crossbar)
                m.Sphere(0.12f, dark, Xf.At(0.75f, 2.55f, 0f), 6, 4); m.Sphere(0.12f, dark, Xf.At(-0.75f, 2.55f, 0f), 6, 4);
                m.Add(ItemPrims.Torus(0.27f, 0.07f, 6, 14), new Xf { y = 2.95f }, light);
                m.Add(ItemPrims.Torus(0.95f, 0.15f, 7, 18, Mathf.PI * 1.02f), new Xf { y = 0.98f, rz = Mathf.PI * 1.0f - 0.01f }, steel);
                foreach (float s in new[] { -1f, 1f }) m.Cone(0.3f, 0.6f, 4, light, new Xf { x = s * 0.97f, y = 1.2f, rz = -s * 0.55f });      // flukes
                m.Sphere(0.2f, dark, Xf.At(0f, 0f, 0f), 7, 5);
                m.Tube(V(0f, 3.2f, 0f), V(0.2f, 3.5f, 0.1f), 0.06f, 0.06f, 5, rope);                                    // rope on ring
            }, ItemMats.Solid, md.root.transform);
            md.root.transform.localScale = Vector3.one * 1.35f; return md;
        }

        // ------------------------------------------------------------------ tornado (held sandstorm)
        public static ItemModel Tornado(Transform parent = null)
        {
            var md = NewModel("tornado", parent);
            for (int i = 0; i < 5; i++)
            {
                float r = 0.14f + i * 0.12f; int ii = i;
                var p = Part("tornado" + i, m => m.Add(ItemPrims.OpenCylinder(r + 0.12f, r, 0.22f, 8), default(Xf), 0xe0b25a), ItemMats.LitEm("tornado", true, 0x7a5420), md.root.transform, false);
                p.transform.localPosition = new Vector3(0f, 0.15f + ii * 0.2f, 0f); p.transform.localRotation = Web.Rot(0f, ii * 0.5f, 0f);
            }
            return md;
        }

        public static ItemModel HeldBubble(Transform parent = null)
        {
            var md = NewModel("heldbubble", parent);
            var go = Part("bubble:held", m => m.Add(Prim.Sphere(0.6f, 12, 8), default(Xf), 0x9be9ff), ItemMats.Alpha("heldbubble", false, 0f, 3001), md.root.transform, false);
            go.AddComponent<TintOpacity>().SetOpacity(0.55f); return md;
        }

        // ------------------------------------------------------------------ bubble shield (around a kart)
        public static ItemModel BubbleShield(Transform parent, float radius = 1.75f)
        {
            var md = NewModel("bubbleShield", parent); var root = md.root.transform; root.localPosition = new Vector3(0f, 0.8f, 0f);
            md.instMat = DWMaterials.New(DWMaterials.UnlitShader, "bubble");
            md.instMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); md.instMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            md.instMat.SetFloat("_ZWrite", 0f); md.instMat.SetFloat("_Fog", 0f); md.instMat.renderQueue = 3001; md.instMat.SetFloat("_Cull", 2f);
            var outer = MeshUtil.Make("outer", root, MeshOf("bubble:sphere", m => m.Add(Prim.Sphere(1f, 20, 14), default(Xf), 0x9be9ff)), md.instMat, false, false);
            outer.transform.localScale = Vector3.one * radius;
            var rim = MeshUtil.Make("rim", root, MeshOf("bubble:sphere", m => m.Add(Prim.Sphere(1f, 20, 14), default(Xf), 0x9be9ff)), ItemMats.Add("bubblerim", true, 0f, 3003), false, false);
            rim.transform.localScale = Vector3.one * radius * 1.06f; rim.AddComponent<TintOpacity>().Set(Hex.Linear(0xaef0ff), 0.42f);
            // glossy crescent highlights (flat arcs)
            var hi = Part("bubble:hi", m =>
            {
                m.Add(ItemPrims.Torus(0.72f, 0.045f, 4, 10, 1.2f), new Xf { x = -0.1f, y = 0.1f, z = 0.55f, ry = 0.2f, rz = 1.9f }, 0xffffff);
                m.Sphere(0.09f, 0xffffff, Xf.At(-0.38f, 0.62f, 0.52f), 5, 4); m.Sphere(0.05f, 0xffffff, Xf.At(-0.2f, 0.74f, 0.5f), 5, 4);
                m.Add(ItemPrims.Torus(0.6f, 0.03f, 4, 8, 0.8f), new Xf { x = 0.2f, y = -0.2f, z = -0.6f, ry = 2.9f, rz = 4.7f }, 0xd8f6ff);
            }, ItemMats.Glow, root, false);
            hi.transform.localScale = Vector3.one * radius;
            md.rim = outer.transform; return md;
        }

        // ------------------------------------------------------------------ wave
        static Mesh waveBody, waveFoam;
        public static ItemModel Wave(Transform parent = null)
        {
            var md = NewModel("wave", parent);
            if (waveBody == null)
            {
                var P = new List<Vector2> { new Vector2(-5.2f, 0f) };
                ItemPrims.Bezier(P, new Vector2(-5.2f, 0f), new Vector2(-3.6f, 0.2f), new Vector2(-2.4f, 2.4f), new Vector2(-0.4f, 3.2f), 10);
                ItemPrims.Bezier(P, new Vector2(-0.4f, 3.2f), new Vector2(0.8f, 3.7f), new Vector2(2.1f, 3.1f), new Vector2(2.4f, 2.2f), 10);
                ItemPrims.Bezier(P, new Vector2(2.4f, 2.2f), new Vector2(2.0f, 2.5f), new Vector2(1.2f, 2.3f), new Vector2(0.7f, 1.7f), 10);
                ItemPrims.Bezier(P, new Vector2(0.7f, 1.7f), new Vector2(0.3f, 1.2f), new Vector2(0.8f, 0.5f), new Vector2(1.4f, 0f), 10);
                waveBody = BakeShaded(ItemPrims.ExtrudeProfile(P, 1f), 0x17c2e8, 0x0a5a78, "item:wave");
                var F = new List<Vector2> { new Vector2(-0.9f, 3.1f) };
                ItemPrims.Bezier(F, new Vector2(-0.9f, 3.1f), new Vector2(0.2f, 3.9f), new Vector2(2.0f, 3.4f), new Vector2(2.5f, 2.2f), 8);
                ItemPrims.Bezier(F, new Vector2(2.5f, 2.2f), new Vector2(2.2f, 2.9f), new Vector2(1.0f, 3.0f), new Vector2(-0.1f, 2.7f), 8);
                waveFoam = BakeShaded(ItemPrims.ExtrudeProfile(F, 1.02f), 0xf4fdff, 0, "item:wavefoam");
            }
            var body = MeshUtil.Make("body", md.root.transform, waveBody, ItemMats.Alpha("wave", true, 0f, 3001), false, false); body.AddComponent<TintOpacity>().SetOpacity(0.82f);
            MeshUtil.Make("foam", md.root.transform, waveFoam, ItemMats.Alpha("wavefoam", true, -1f, 3002), false, false);
            md.body = body.transform; return md;
        }
        /// <summary>Lambert-ish shading baked into vertex colours for the unlit translucent meshes (web: MeshLambertMaterial + emissive).</summary>
        static Mesh BakeShaded(Vector3[] webTris, int color, int emissive, string name)
        {
            var m = Mesher.Web(); var ce = Hex.Linear(emissive); var c0 = Hex.Linear(color);
            for (int i = 0; i + 2 < webTris.Length; i += 3)
            {
                var n = Vector3.Cross(webTris[i + 1] - webTris[i], webTris[i + 2] - webTris[i]).normalized;
                float l = Mathf.Clamp01(Vector3.Dot(n, new Vector3(0.4f, 0.8f, 0.45f).normalized)); float k = emissive == 0 ? 1f : 0.55f + 0.5f * l;
                m.Tri(webTris[i], webTris[i + 1], webTris[i + 2], new Color(Mathf.Min(1f, c0.r * k + ce.r), Mathf.Min(1f, c0.g * k + ce.g), Mathf.Min(1f, c0.b * k + ce.b), 1f));
            }
            return m.Build(name);
        }

        // ------------------------------------------------------------------ shared effect meshes
        static Mesh ringMesh, discMesh, sphereMesh, planeMesh, beamMesh;
        public static Mesh RingMesh()
        {
            if (ringMesh != null) return ringMesh;
            // THREE.RingGeometry(0.82, 1.0, 40) rotated flat (facing up), double-sided material
            var m = new Mesher(); const int seg = 40; var tris = new List<Vector3>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = (float)i / seg * Mathf.PI * 2f, a1 = (float)(i + 1) / seg * Mathf.PI * 2f;
                Vector3 i0 = new Vector3(Mathf.Cos(a0) * 0.82f, 0f, Mathf.Sin(a0) * 0.82f), o0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), i1 = new Vector3(Mathf.Cos(a1) * 0.82f, 0f, Mathf.Sin(a1) * 0.82f), o1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                m.Quad(i0, o0, i1, o1, 0xffffff, Vector3.up);
            }
            return ringMesh = m.Build("item:ring");
        }
        public static Mesh DiscMesh()
        {
            if (discMesh != null) return discMesh;
            var m = new Mesher(); const int seg = 36;
            for (int i = 0; i < seg; i++)
            {
                float a0 = (float)i / seg * Mathf.PI * 2f, a1 = (float)(i + 1) / seg * Mathf.PI * 2f;
                Vector3 c = Vector3.zero, p0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), p1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                if (Vector3.Cross(p0 - c, p1 - c).y > 0f) m.Tri(c, p0, p1, 0xffffff); else m.Tri(c, p1, p0, 0xffffff);
            }
            return discMesh = m.Build("item:disc");
        }
        public static Mesh SphereMesh()
        {
            if (sphereMesh != null) return sphereMesh;
            var m = new Mesher(); m.Add(Prim.Sphere(1f, 18, 12), default(Xf), 0xffffff); return sphereMesh = m.Build("item:sphere");
        }
        /// <summary>Flat 2x2 square in XZ facing up (textured, anchor target marker).</summary>
        public static Mesh PlaneMesh()
        {
            if (planeMesh != null) return planeMesh;
            var mesh = new Mesh { name = "item:plane" };
            mesh.vertices = new[] { new Vector3(-1f, 0f, -1f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f), new Vector3(1f, 0f, -1f) };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return planeMesh = mesh;
        }
        /// <summary>Open cylinder 1.6 -> 0.9 radius, 40 tall (red light column of the anchor strike), origin at the base.</summary>
        public static Mesh BeamMesh()
        {
            if (beamMesh != null) return beamMesh;
            var m = new Mesher(); m.Add(ItemPrims.OpenCylinder(0.9f, 1.6f, 40f, 12), new Xf { y = 20f }, 0xffffff); return beamMesh = m.Build("item:beam");
        }

        public static void ClearMeshes() { foreach (var m in meshes.Values) if (m != null) ItemMem.Kill(m); meshes.Clear(); }
    }
}
