// Mesher: collects vertex-coloured, flat-shaded triangles and merges them into one Unity Mesh. Port of src/track/geo.js (Mesher).
// Used by Track meshes, scenery props, themes and kart models. Colours are sRGB hex ints (0xRRGGBB), stored LINEAR in the mesh
// (like three's Color.set(hex)); the Driftwood shaders read them as linear.
//
// COORDINATE / WINDING CONVENTION - the ONE place the web -> Unity mirroring happens for mesh code:
//   new Mesher()              Unity space. Inputs are Unity coordinates; a triangle (a, b, c) is front-facing iff
//                             cross(b - a, c - a) points toward the viewer (Unity: clockwise = front).  Quad(..., n) orients itself from `n`.
//   Mesher.Web()              WEB space. Inputs (positions, rotations, normals) are the web game's numbers verbatim (right-handed, +X = driver's left),
//                             triangles CCW-outward as in three.js. Every vertex is mirrored x -> -x on the way in AND each triangle's winding
//                             is flipped (two indices swapped): mirroring flips the apparent winding, and Unity's front-face rule is the same
//                             "cross points to the viewer" rule as three's, so the mirrored triangle needs the swap to stay outward facing.
//                             (docs/UNITY_PORT.md says the indices can stay unchanged - that is wrong; verify with any asymmetric prop.)
//                             Use Web() for prop builders copied from src/track/themes/*.js: palms, huts, lighthouse... can be ported verbatim.
// Both modes use the same primitives (Box, Cyl, Cone, Sphere, Ico, Tube, Tri, Quad, Add) and the same Xf transform
// ({x,y,z,rx,ry,rz,sx,sy,sz,s}, Euler order YXZ like three) - in Web() mode the Xf is a WEB transform.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>Transform for Mesher.Add / primitives: translation (x,y,z), Euler rotation (rx,ry,rz radians, order YXZ), scale (sx,sy,sz or uniform s). Unset scale = 1.</summary>
    public struct Xf
    {
        public float x, y, z, rx, ry, rz, sx, sy, sz, s;
        public Matrix4x4 Matrix()
        {
            float ux = sx != 0f ? sx : (s != 0f ? s : 1f), uy = sy != 0f ? sy : (s != 0f ? s : 1f), uz = sz != 0f ? sz : (s != 0f ? s : 1f);
            const float D = 57.29577951308232f;
            return Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(rx * D, ry * D, rz * D), new Vector3(ux, uy, uz));
        }
        public static Xf At(float x, float y, float z) { return new Xf { x = x, y = y, z = z }; }
    }

    public static class Hex
    {
        static readonly Dictionary<int, Color> cache = new Dictionary<int, Color>();
        /// <summary>sRGB hex (0xRRGGBB) -> linear Color (alpha 1).</summary>
        public static Color Linear(int hex)
        {
            Color c;
            if (cache.TryGetValue(hex, out c)) return c;
            float r = ((hex >> 16) & 255) / 255f, g = ((hex >> 8) & 255) / 255f, b = (hex & 255) / 255f;
            c = new Color(Mathf.GammaToLinearSpace(r), Mathf.GammaToLinearSpace(g), Mathf.GammaToLinearSpace(b), 1f);
            cache[hex] = c; return c;
        }
        /// <summary>sRGB hex -> sRGB Color (for UI / material "gamma" colours).</summary>
        public static Color Srgb(int hex, float a = 1f) { return new Color(((hex >> 16) & 255) / 255f, ((hex >> 8) & 255) / 255f, (hex & 255) / 255f, a); }
        public static int FromColor(Color c) { return (Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255) << 16) | (Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255) << 8) | Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255); }
        public static int Lerp(int a, int b, float t)
        {
            Color ca = Srgb(a), cb = Srgb(b); return FromColor(Color.Lerp(ca, cb, t));
        }
    }

    public sealed class Mesher
    {
        public readonly bool web;
        readonly List<Vector3> pos = new List<Vector3>(); readonly List<Color> col = new List<Color>();
        // per-vertex normals, parallel to pos; (0,0,0) = not computed yet (EnsureNormals fills those in)
        readonly List<Vector3> nrm = new List<Vector3>();
        // 1 = the vertex belongs to a shape that is round by construction (sphere, icosphere, jittered blob: Prim.IsRound): smoothed across EVERY edge of
        // that shape, whatever the angle (a squashed, jittered canopy blob has edges far sharper than any sensible crease angle)
        readonly List<byte> round = new List<byte>();
        byte pushRound;
        /// <summary>Default crease angle (degrees) of new Meshers: neighbouring faces that meet at less than this are shaded as one smooth surface
        /// (cylinders, spheres, cones, trunks and the jittered blobs of rocks / bushes / tree canopies read as round); sharper edges (boxes, steps, caps) stay crisp. 0 = flat shading everywhere (the web look).</summary>
        public static float DefaultCrease = 76f;
        /// <summary>Roundness multiplier for the segment counts of Cyl / Cone / Sphere / Tube (1 = the web game's counts). Set once at start-up from the quality tier.</summary>
        public static int Tess = 1;
        public float crease = DefaultCrease;
        public Mesher(bool webSpace = false) { web = webSpace; }
        public static Mesher Web() { return new Mesher(true); }

        public int Triangles { get { return pos.Count / 3; } }
        public int Vertices { get { return pos.Count; } }

        /// <summary>More segments for round shapes; square / triangular "cylinders" (posts, pyramids) keep their corners.</summary>
        static int Seg(int seg, int max = 24) { return seg < 5 || Tess <= 1 ? seg : Mathf.Min(max, seg * Tess); }

        void Push(Vector3 a, Vector3 b, Vector3 c, Color k)
        {
            if (web) { a.x = -a.x; b.x = -b.x; c.x = -c.x; pos.Add(a); pos.Add(c); pos.Add(b); }
            else { pos.Add(a); pos.Add(b); pos.Add(c); }
            col.Add(k); col.Add(k); col.Add(k);
            nrm.Add(Vector3.zero); nrm.Add(Vector3.zero); nrm.Add(Vector3.zero);
            round.Add(pushRound); round.Add(pushRound); round.Add(pushRound);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, int hex) { Push(a, b, c, Hex.Linear(hex)); }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, Color linear) { Push(a, b, c, linear); }

        /// <summary>Quad given as p00,p10,p01,p11 (two triangles p00,p10,p01 / p01,p10,p11). `n` = desired outward facing; the winding is fixed to match.</summary>
        public void Quad(Vector3 p00, Vector3 p10, Vector3 p01, Vector3 p11, int hex, Vector3? n = null)
        {
            var k = Hex.Linear(hex);
            if (n.HasValue)
            {
                var c = Vector3.Cross(p10 - p00, p01 - p00);
                if (Vector3.Dot(c, n.Value) < 0f) { Push(p00, p01, p10, k); Push(p01, p11, p10, k); return; }
            }
            Push(p00, p10, p01, k); Push(p01, p10, p11, k);
        }

        /// <summary>Append a non-indexed triangle list (3 vertices per triangle, outward = CCW right-handed cross) with transform + flat colour or colour(fn(x,y,z)).</summary>
        public void Add(Vector3[] tris, Xf xf, int hex) { AddImpl(tris, xf, hex, null); }
        public void Add(Vector3[] tris, Xf xf, Func<float, float, float, int> colorFn) { AddImpl(tris, xf, 0, colorFn); }
        public void Add(Vector3[] tris, Matrix4x4 m, int hex) { AddMatrix(tris, m, hex, null); }

        void AddImpl(Vector3[] tris, Xf xf, int hex, Func<float, float, float, int> fn) { AddMatrix(tris, xf.Matrix(), hex, fn); }

        void AddMatrix(Vector3[] tris, Matrix4x4 m, int hex, Func<float, float, float, int> fn)
        {
            Color k = fn == null ? Hex.Linear(hex) : default(Color);
            pushRound = (byte)(crease > 0.01f && Prim.IsRound(tris) ? 1 : 0);
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                var a = m.MultiplyPoint3x4(tris[i]); var b = m.MultiplyPoint3x4(tris[i + 1]); var c = m.MultiplyPoint3x4(tris[i + 2]);
                if (fn != null)
                {
                    // web / Unity colour callbacks receive the (input-space) position of each vertex
                    Color ka = Hex.Linear(fn(a.x, a.y, a.z)), kb = Hex.Linear(fn(b.x, b.y, b.z)), kc = Hex.Linear(fn(c.x, c.y, c.z));
                    PushColors(a, b, c, ka, kb, kc);
                }
                else Push(a, b, c, k);
            }
            pushRound = 0;
        }

        void PushColors(Vector3 a, Vector3 b, Vector3 c, Color ka, Color kb, Color kc)
        {
            if (web) { a.x = -a.x; b.x = -b.x; c.x = -c.x; pos.Add(a); pos.Add(c); pos.Add(b); col.Add(ka); col.Add(kc); col.Add(kb); }
            else { pos.Add(a); pos.Add(b); pos.Add(c); col.Add(ka); col.Add(kb); col.Add(kc); }
            nrm.Add(Vector3.zero); nrm.Add(Vector3.zero); nrm.Add(Vector3.zero);
            round.Add(pushRound); round.Add(pushRound); round.Add(pushRound);
        }

        public void Box(float w, float h, float d, int hex, Xf xf = default(Xf)) { Add(Prim.Box(w, h, d), xf, hex); }
        public void Cyl(float rTop, float rBot, float h, int seg, int hex, Xf xf = default(Xf)) { Add(Prim.Cylinder(rTop, rBot, h, Seg(seg)), xf, hex); }
        public void Cone(float r, float h, int seg, int hex, Xf xf = default(Xf)) { Add(Prim.Cylinder(0f, r, h, Seg(seg)), xf, hex); }
        public void Sphere(float r, int hex, Xf xf = default(Xf), int ws = 8, int hs = 6) { Add(Prim.Sphere(r, Seg(ws), Seg(hs, 16)), xf, hex); }
        public void Ico(float r, int hex, Xf xf = default(Xf), int detail = 0) { Add(Prim.Icosahedron(r, detail), xf, hex); }

        /// <summary>Tapered cylinder between two points (r0 at a, r1 at b).</summary>
        public void Tube(Vector3 a, Vector3 b, float r0, float r1, int seg, int hex)
        {
            var d = b - a; float len = d.magnitude; if (len < 1e-6f) len = 1e-6f;
            d /= len;
            var q = Quaternion.FromToRotation(Vector3.up, d);
            var m = Matrix4x4.TRS((a + b) * 0.5f, q, Vector3.one);
            Add(Prim.Cylinder(r1, r0, len, Seg(seg)), m, hex);
        }

        /// <summary>Append another Mesher's (already mirrored, Unity-space) triangles transformed by `m`, vertex colours multiplied by `tint`.
        /// Used to merge prop instances into one mesh. This Mesher must be a Unity-space one.</summary>
        public void AppendTransformed(Mesher src, Matrix4x4 m, Color tint)
        {
            // the source's normals are computed once per prop kind and only rotated per instance (much cheaper than smoothing the merged mesh)
            src.EnsureNormals();
            var nm = m.inverse.transpose;
            int n = src.pos.Count;
            for (int i = 0; i < n; i++)
            {
                pos.Add(m.MultiplyPoint3x4(src.pos[i]));
                var c = src.col[i]; col.Add(new Color(c.r * tint.r, c.g * tint.g, c.b * tint.b, 1f));
                var nn = nm.MultiplyVector(src.nrm[i]); nrm.Add(nn.sqrMagnitude > 1e-20f ? nn.normalized : Vector3.up); round.Add(0);
            }
        }

        public void Clear() { pos.Clear(); col.Clear(); nrm.Clear(); round.Clear(); }

        /// <summary>Fill in the normals of every vertex that has none yet: the face normal, averaged (area-weighted) with the other faces that share the
        /// vertex position and meet this face at less than the crease angle.</summary>
        public void EnsureNormals()
        {
            int n = pos.Count; int first = -1;
            for (int i = 0; i < n; i += 3) if (nrm[i] == Vector3.zero) { first = i; break; }
            if (first < 0) return;
            int faces = n / 3;
            var fa = new Vector3[faces]; var fu = new Vector3[faces];        // area-weighted and unit face normals
            for (int f = first / 3; f < faces; f++)
            {
                int i = f * 3; if (nrm[i] != Vector3.zero) continue;
                var c = Vector3.Cross(pos[i + 1] - pos[i], pos[i + 2] - pos[i]);
                fa[f] = c; fu[f] = c.sqrMagnitude > 1e-20f ? c.normalized : Vector3.up;
            }
            if (crease <= 0.01f)
            {
                for (int i = first; i < n; i++) if (nrm[i] == Vector3.zero) nrm[i] = fu[i / 3];
                return;
            }
            float cosCrease = Mathf.Cos(crease * Mathf.Deg2Rad);
            // vertices that share a position: chained through a hash of the quantised position (2 mm grid)
            var head = new Dictionary<long, int>(n - first); var next = new int[n]; var todo = new bool[n];
            for (int i = first; i < n; i++)
            {
                if (nrm[i] != Vector3.zero) continue;
                todo[i] = true;
                long key = Key(pos[i]); int h;
                next[i] = head.TryGetValue(key, out h) ? h : -1; head[key] = i;
            }
            for (int i = first; i < n; i++)
            {
                if (!todo[i]) continue;
                var p = pos[i]; var mine = fu[i / 3]; var sum = Vector3.zero; bool rnd = round[i] != 0;
                for (int j = head[Key(p)]; j >= 0; j = next[j])
                {
                    int f = j / 3;
                    if (!(rnd && round[j] != 0) && Vector3.Dot(fu[f], mine) < cosCrease) continue;
                    var d = pos[j] - p; if (d.sqrMagnitude > 1e-5f) continue;       // hash collision
                    sum += fa[f];
                }
                nrm[i] = sum.sqrMagnitude > 1e-20f ? sum.normalized : mine;
            }
        }

        static long Key(Vector3 p)
        {
            long x = (long)Math.Floor(p.x * 500.0 + 0.5), y = (long)Math.Floor(p.y * 500.0 + 0.5), z = (long)Math.Floor(p.z * 500.0 + 0.5);
            return (x * 73856093L) ^ (y * 19349663L) ^ (z * 83492791L);
        }

        /// <summary>Build the mesh (non-indexed, normals smoothed below the crease angle, 32-bit indices when needed). Returns null when empty.</summary>
        public Mesh Build(string name = null)
        {
            int n = pos.Count; if (n == 0) return null;
            EnsureNormals();
            var idx = new int[n];
            for (int i = 0; i < n; i++) idx[i] = i;
            var mesh = new Mesh();
            if (name != null) mesh.name = name;
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(pos); mesh.SetNormals(nrm); mesh.SetColors(col); mesh.SetIndices(idx, MeshTopology.Triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }

    /// <summary>Primitive triangle lists (non-indexed, outward = CCW right-handed cross), ports of the three.js geometries the web game uses.</summary>
    public static class Prim
    {
        static readonly Dictionary<string, Vector3[]> cache = new Dictionary<string, Vector3[]>();
        // triangle lists that are round by construction (weak keys: uncached jittered copies are not kept alive by this table)
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Vector3[], object> roundSet = new System.Runtime.CompilerServices.ConditionalWeakTable<Vector3[], object>();
        static readonly object RoundTag = new object();
        static Vector3[] Round(Vector3[] tris) { object o; if (!roundSet.TryGetValue(tris, out o)) roundSet.Add(tris, RoundTag); return tris; }
        /// <summary>True for the triangle lists of Sphere / Icosahedron / IcoRaw / Jitter: Mesher smooths those across all of their edges.</summary>
        public static bool IsRound(Vector3[] tris) { object o; return tris != null && roundSet.TryGetValue(tris, out o); }

        static void Emit(List<Vector3> o, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            var cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-14f) return;                // degenerate (cone apex rings)
            if (Vector3.Dot(cr, outward) < 0f) { o.Add(a); o.Add(c); o.Add(b); } else { o.Add(a); o.Add(b); o.Add(c); }
        }

        public static Vector3[] Box(float w, float h, float d)
        {
            string key = "box" + w + "," + h + "," + d; Vector3[] r;
            if (cache.TryGetValue(key, out r)) return r;
            var o = new List<Vector3>(36); float x = w / 2, y = h / 2, z = d / 2;
            Vector3 p000 = new Vector3(-x, -y, -z), p100 = new Vector3(x, -y, -z), p010 = new Vector3(-x, y, -z), p110 = new Vector3(x, y, -z);
            Vector3 p001 = new Vector3(-x, -y, z), p101 = new Vector3(x, -y, z), p011 = new Vector3(-x, y, z), p111 = new Vector3(x, y, z);
            Action<Vector3, Vector3, Vector3, Vector3, Vector3> face = (a, b, c, e, n) => { Emit(o, a, b, c, n); Emit(o, b, e, c, n); };
            face(p100, p110, p101, p111, Vector3.right);       // +x
            face(p000, p001, p010, p011, Vector3.left);        // -x
            face(p010, p011, p110, p111, Vector3.up);          // +y
            face(p000, p100, p001, p101, Vector3.down);        // -y
            face(p001, p101, p011, p111, Vector3.forward);     // +z
            face(p000, p010, p100, p110, Vector3.back);        // -z
            r = o.ToArray(); cache[key] = r; return r;
        }

        /// <summary>THREE.CylinderGeometry(radiusTop, radiusBottom, height, radialSegments, 1): axis +Y, top cap at +h/2.</summary>
        public static Vector3[] Cylinder(float rTop, float rBot, float h, int seg)
        {
            string key = "cyl" + rTop + "," + rBot + "," + h + "," + seg; Vector3[] r;
            if (cache.TryGetValue(key, out r)) return r;
            var o = new List<Vector3>(seg * 12); float hh = h / 2f;
            float slope = (rBot - rTop) / h;
            for (int i = 0; i < seg; i++)
            {
                float t0 = (float)i / seg * Mathf.PI * 2f, t1 = (float)(i + 1) / seg * Mathf.PI * 2f;
                float s0 = Mathf.Sin(t0), c0 = Mathf.Cos(t0), s1 = Mathf.Sin(t1), c1 = Mathf.Cos(t1);
                Vector3 top0 = new Vector3(rTop * s0, hh, rTop * c0), top1 = new Vector3(rTop * s1, hh, rTop * c1);
                Vector3 bot0 = new Vector3(rBot * s0, -hh, rBot * c0), bot1 = new Vector3(rBot * s1, -hh, rBot * c1);
                var n = new Vector3(Mathf.Sin((t0 + t1) / 2), slope, Mathf.Cos((t0 + t1) / 2));
                Emit(o, top0, bot0, top1, n); Emit(o, top1, bot0, bot1, n);
                if (rTop > 0f) Emit(o, new Vector3(0, hh, 0), top0, top1, Vector3.up);
                if (rBot > 0f) Emit(o, new Vector3(0, -hh, 0), bot0, bot1, Vector3.down);
            }
            r = o.ToArray(); cache[key] = r; return r;
        }

        /// <summary>THREE.SphereGeometry(radius, widthSegments, heightSegments).</summary>
        public static Vector3[] Sphere(float radius, int ws, int hs)
        {
            string key = "sph" + radius + "," + ws + "," + hs; Vector3[] r;
            if (cache.TryGetValue(key, out r)) return r;
            var grid = new Vector3[hs + 1, ws + 1];
            for (int iy = 0; iy <= hs; iy++)
            {
                float v = (float)iy / hs;
                for (int ix = 0; ix <= ws; ix++)
                {
                    float u = (float)ix / ws;
                    grid[iy, ix] = new Vector3(-radius * Mathf.Cos(u * Mathf.PI * 2f) * Mathf.Sin(v * Mathf.PI), radius * Mathf.Cos(v * Mathf.PI), radius * Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Sin(v * Mathf.PI));
                }
            }
            var o = new List<Vector3>();
            for (int iy = 0; iy < hs; iy++)
                for (int ix = 0; ix < ws; ix++)
                {
                    Vector3 a = grid[iy, ix + 1], b = grid[iy, ix], c = grid[iy + 1, ix], d = grid[iy + 1, ix + 1];
                    if (iy != 0) Emit(o, a, b, d, (a + b + d));
                    if (iy != hs - 1) Emit(o, b, c, d, (b + c + d));
                }
            r = Round(o.ToArray()); cache[key] = r; return r;
        }

        static readonly float[] IV =
        {
            -1, 1.618033988749895f, 0, 1, 1.618033988749895f, 0, -1, -1.618033988749895f, 0, 1, -1.618033988749895f, 0,
            0, -1, 1.618033988749895f, 0, 1, 1.618033988749895f, 0, -1, -1.618033988749895f, 0, 1, -1.618033988749895f,
            1.618033988749895f, 0, -1, 1.618033988749895f, 0, 1, -1.618033988749895f, 0, -1, -1.618033988749895f, 0, 1,
        };
        static readonly int[] II =
        {
            0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
            3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
        };

        /// <summary>THREE.IcosahedronGeometry(radius, detail): faces subdivided like PolyhedronGeometry and pushed onto the sphere.</summary>
        public static Vector3[] Icosahedron(float radius, int detail)
        {
            detail = IcoDetail(detail);
            string key = "ico" + radius + "," + detail; Vector3[] r;
            if (cache.TryGetValue(key, out r)) return r;
            r = IcoBuild(radius, detail); cache[key] = r; return r;
        }

        /// <summary>One more subdivision level for plain (un-jittered) icospheres when the meshes are built round (Mesher.Tess > 1).</summary>
        static int IcoDetail(int detail) { return Mesher.Tess > 1 ? Mathf.Min(3, detail + 1) : detail; }

        /// <summary>Uncached copy (for callers that jitter the vertices, e.g. rocks / bushes).</summary>
        public static Vector3[] IcoRaw(float radius, int detail) { return IcoBuild(radius, detail); }      // jittered blobs keep the web shape: finer facets + the same jitter would only get spikier; the crease angle rounds them

        static Vector3[] IcoBuild(float radius, int detail)
        {
            var o = new List<Vector3>();
            int cols = detail + 1;
            for (int f = 0; f < II.Length; f += 3)
            {
                Vector3 A = V(II[f]), B = V(II[f + 1]), C = V(II[f + 2]);
                var v = new Vector3[cols + 1][];
                for (int i = 0; i <= cols; i++)
                {
                    Vector3 aj = Vector3.Lerp(A, C, (float)i / cols), bj = Vector3.Lerp(B, C, (float)i / cols);
                    int rows = cols - i; v[i] = new Vector3[rows + 1];
                    for (int j = 0; j <= rows; j++) v[i][j] = (j == 0 && i == cols) ? aj : Vector3.Lerp(aj, bj, rows == 0 ? 0f : (float)j / rows);
                }
                for (int i = 0; i < cols; i++)
                    for (int j = 0; j < 2 * (cols - i) - 1; j++)
                    {
                        int k = j / 2;
                        Vector3 p, q, s;
                        if (j % 2 == 0) { p = v[i][k + 1]; q = v[i + 1][k]; s = v[i][k]; } else { p = v[i][k + 1]; q = v[i + 1][k + 1]; s = v[i + 1][k]; }
                        p = p.normalized * radius; q = q.normalized * radius; s = s.normalized * radius;
                        Emit(o, p, q, s, p + q + s);
                    }
            }
            return Round(o.ToArray());
        }
        static Vector3 V(int i) { return new Vector3(IV[i * 3], IV[i * 3 + 1], IV[i * 3 + 2]).normalized; }

        /// <summary>Jitter a unit-ish triangle list radially/per-axis with a position hash (web jitterIco): k = 1 + (hash3(round(x*50)+seed, round(y*50), round(z*50)) - 0.5) * amp.</summary>
        public static Vector3[] Jitter(Vector3[] tris, float amp, int seed)
        {
            var o = new Vector3[tris.Length];
            for (int i = 0; i < tris.Length; i++)
            {
                var p = tris[i];
                float k = 1f + (float)(Hash3(Math.Floor(p.x * 50.0 + 0.5) + seed, Math.Floor(p.y * 50.0 + 0.5), Math.Floor(p.z * 50.0 + 0.5)) - 0.5) * amp;
                o[i] = p * k;
            }
            if (Mesher.Tess > 1) o = SubdivideRadial(o);
            return Round(o);
        }

        /// <summary>Split every triangle of a blob around the origin into four; the new edge midpoints sit at the mean radius of the edge's two ends, so the
        /// lumps of a jittered icosphere stay where they are but bulge round between the vertices instead of meeting in flat facets (silhouettes too).</summary>
        static Vector3[] SubdivideRadial(Vector3[] t)
        {
            var o = new Vector3[t.Length * 4];
            for (int i = 0, k = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 a = t[i], b = t[i + 1], c = t[i + 2];
                Vector3 ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                o[k++] = a; o[k++] = ab; o[k++] = ca;
                o[k++] = ab; o[k++] = b; o[k++] = bc;
                o[k++] = ca; o[k++] = bc; o[k++] = c;
                o[k++] = ab; o[k++] = bc; o[k++] = ca;
            }
            return o;
        }
        static Vector3 Mid(Vector3 a, Vector3 b)
        {
            var m = a + b; float len = m.magnitude;
            return len > 1e-6f ? m * ((a.magnitude + b.magnitude) * 0.5f / len) : m * 0.5f;
        }
        public static double Hash3(double x, double y, double z)
        {
            double s = Math.Sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return s - Math.Floor(s);
        }
    }
}
