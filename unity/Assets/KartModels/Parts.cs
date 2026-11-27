// Vertex-coloured geometry collector (port of Parts / PartSet in src/kart/model/util.js) + shape factories.
//
// HANDEDNESS: everything is authored in WEB space (right-handed, +X = driver's left, CCW front faces), exactly like
// the JS sources, so the model code reads 1:1 against the web version. The ONE place that converts to Unity space is
// Parts.BuildMesh(): vertices and normals get x -> -x (+X becomes the driver's right) and, because a mirror reverses
// winding while Unity's front face is clockwise, triangle winding is flipped there. The result is the web model
// un-mirrored (same side details, same driver-relative left/right) and not inside-out.
using System;
using System.Collections.Generic;
using UnityEngine;
using static DriftwoodGP.KartModels.ColorOps;

namespace DriftwoodGP.KartModels
{
    internal static class V
    {
        public static Vector3 v(double x, double y, double z) => new Vector3((float)x, (float)y, (float)z);
        public static Vector3 sc(double k) => new Vector3((float)k, (float)k, (float)k);
    }

    internal sealed class Parts
    {
        const int MAX_RB_SEG = 1;   // rounded boxes: 1 corner segment (108 tris) is the budget-friendly default

        readonly List<Geo> geos = new List<Geo>();
        readonly List<Col> colors = new List<Col>();

        public bool Empty => geos.Count == 0;

        /// <summary>Transforms everything collected so far (three.js: geometry.rotateY(...) on the merged geometry).</summary>
        public Parts ApplyAll(Matrix4x4 m) { foreach (var g in geos) g.Transform(m); return this; }

        public Parts Add(Geo g, Col color, Vector3? p = null, Vector3? r = null, Vector3? s = null)
        {
            Matrix4x4 m = Mx.Compose(p ?? Vector3.zero, r ?? Vector3.zero, s ?? Vector3.one);
            return AddMat(g, color, m);
        }

        public Parts AddMat(Geo g, Col color, Matrix4x4 m)
        {
            g.Transform(m);
            geos.Add(g); colors.Add(color);
            return this;
        }

        // ---- sugar ------------------------------------------------------------------------------
        public Parts Bx(double w, double h, double d, Col c, Vector3? p = null, Vector3? r = null, Vector3? s = null) => Add(Geo.Box(w, h, d), c, p, r, s);

        public Parts Rb(double w, double h, double d, Col c, Vector3? p = null, Vector3? r = null, double rad = 0.06, int seg = 1)
        {
            // thin plates / tiny trim do not need rounding: a plain box is 12 tris instead of 108
            if (Math.Min(w, Math.Min(h, d)) <= 0.1 || rad <= 0.02) return Add(Geo.Box(w, h, d), c, p, r);
            return Add(Geo.RoundedBox(w, h, d, Math.Min(seg, MAX_RB_SEG), rad), c, p, r);
        }

        public Parts Sp(double rad, Col c, Vector3? p = null, Vector3? s = null, int ws = 8, int hs = 6, Vector3? r = null) => Add(Geo.Sphere(rad, ws, hs), c, p, r, s);
        public Parts Dome(double rad, Col c, Vector3? p = null, Vector3? s = null, int ws = 10, int hs = 5, Vector3? r = null) => Add(Geo.Sphere(rad, ws, hs, 0, Math.PI * 2, 0, Math.PI / 2), c, p, r, s);
        /// <summary>Y-axis cylinder (radiusTop at +y).</summary>
        public Parts Cy(double rt, double rb, double h, Col c, Vector3? p = null, Vector3? r = null, int seg = 8, bool open = false) => Add(Geo.Cylinder(rt, rb, h, seg, open), c, p, r);
        /// <summary>Z-axis cylinder (radiusTop at +z).</summary>
        public Parts Cz(double rt, double rb, double len, Col c, Vector3? p = null, int seg = 8, bool open = false) => Add(Geo.Cylinder(rt, rb, len, seg, open), c, p, V.v(Math.PI / 2, 0, 0));
        /// <summary>X-axis cylinder (radiusTop at +x).</summary>
        public Parts Cx(double rt, double rb, double len, Col c, Vector3? p = null, int seg = 8, bool open = false) => Add(Geo.Cylinder(rt, rb, len, seg, open), c, p, V.v(0, 0, -Math.PI / 2));

        /// <summary>Cylinder from point a to point b.</summary>
        public Parts Tube(Vector3 a, Vector3 b, double rad, Col c, int seg = 6, bool open = true)
        {
            Vector3 d = b - a; float len = d.magnitude;
            if (len < 1e-5f) return this;
            Matrix4x4 m = Mx.FromUnitVectors(Vector3.up, d / len, (a + b) * 0.5f);
            return AddMat(Geo.Cylinder(rad, rad, len, seg, open), c, m);
        }

        public Parts Tor(double R, double tube, Col c, Vector3? p = null, Vector3? r = null, int rs = 5, int ts = 12, double arc = Math.PI * 2, Vector3? s = null) => Add(Geo.Torus(R, tube, rs, ts, arc), c, p, r, s);

        /// <summary>Merges everything into one Unity mesh (see the handedness note at the top of this file). Returns null when empty.</summary>
        public Mesh BuildMesh(string name)
        {
            if (geos.Count == 0) return null;
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            int vc = 0, ic = 0;
            foreach (var g in geos) { vc += g.p.Count; ic += g.i.Count; }
            var verts = new List<Vector3>(vc); var norms = new List<Vector3>(vc); var cols = new List<Color>(vc); var tris = new List<int>(ic);
            for (int k = 0; k < geos.Count; k++)
            {
                Geo g = geos[k];
                Color col = colors[k].ToVertexColor(linear);
                int baseIdx = verts.Count;
                for (int j = 0; j < g.p.Count; j++)
                {
                    Vector3 pp = g.p[j], nn = g.n[j];
                    verts.Add(new Vector3(-pp.x, pp.y, pp.z));      // web +X (driver's left) -> Unity -X
                    norms.Add(new Vector3(-nn.x, nn.y, nn.z));
                    cols.Add(col);
                }
                for (int t = 0; t < g.i.Count; t += 3)
                {                                                   // mirror flips winding; Unity front = clockwise: swap
                    tris.Add(baseIdx + g.i[t]); tris.Add(baseIdx + g.i[t + 2]); tris.Add(baseIdx + g.i[t + 1]);
                }
            }
            var mesh = new Mesh { name = name };
            if (vc > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0, true);
            mesh.UploadMeshData(false);
            geos.Clear(); colors.Clear();
            return mesh;
        }
    }

    /// <summary>Four part-sets, one per render material of a kart body (B = painted body, M = metal/chrome, Li = lights, Gl = glass).</summary>
    internal sealed class PartSet
    {
        public readonly Parts B = new Parts(), M = new Parts(), Li = new Parts(), Gl = new Parts();
        public void Both(Action<double> fn) { fn(1); fn(-1); }

        public PartMeshes Build(string key) => new PartMeshes
        {
            body = B.BuildMesh(key + ":body"), metal = M.BuildMesh(key + ":metal"),
            lights = Li.BuildMesh(key + ":lights"), glass = Gl.BuildMesh(key + ":glass"),
        };
    }

    /// <summary>Cached output of a PartSet (any member may be null).</summary>
    internal sealed class PartMeshes : IDestroyable
    {
        public Mesh body, metal, lights, glass;
        public void DestroyAll() { ModelCache.DestroyMesh(body); ModelCache.DestroyMesh(metal); ModelCache.DestroyMesh(lights); ModelCache.DestroyMesh(glass); }
    }

    // ---------------------------------------------------------------------------------------------
    // Shape factories (port of the second half of util.js)
    internal static class Shapes
    {
        public static List<Vector2> Chaikin(IList<Vector2> pts, int iterations = 1)
        {
            var p = new List<Vector2>(pts);
            for (int it = 0; it < iterations; it++)
            {
                var o = new List<Vector2>();
                for (int i = 0; i < p.Count; i++)
                {
                    Vector2 a = p[i], b = p[(i + 1) % p.Count];
                    o.Add(new Vector2(a.x * 0.75f + b.x * 0.25f, a.y * 0.75f + b.y * 0.25f));
                    o.Add(new Vector2(a.x * 0.25f + b.x * 0.75f, a.y * 0.25f + b.y * 0.75f));
                }
                p = o;
            }
            return p;
        }

        public static Vector2[] P2(params double[] xy)
        {
            var r = new Vector2[xy.Length / 2];
            for (int i = 0; i < r.Length; i++) r[i] = new Vector2((float)xy[i * 2], (float)xy[i * 2 + 1]);
            return r;
        }

        static Geo ExtrudeShape(IList<Vector2> shape, double depth, double bevel)
        {
            double bt = Math.Min(bevel, depth * 0.4);
            double d = depth - 2 * bt;
            Geo g = Geo.Extrude(shape, Math.Max(d, 0.001), bt, bt > 0);
            return g.Transform(Matrix4x4.Translate(new Vector3(0, 0, (float)(-d / 2))));
        }

        /// <summary>Profile points [z, y] (side view) extruded across X (centred), width = total x thickness.</summary>
        public static Geo SideExtrude(IList<Vector2> pts, double width, double bevel = 0.04, int smooth = 1)
        {
            var sp = smooth > 0 ? Chaikin(pts, smooth) : new List<Vector2>(pts);
            return ExtrudeShape(sp, width, bevel).RotateY(-Math.PI / 2);
        }

        /// <summary>Profile points [x, y] (front view) extruded along Z (centred).</summary>
        public static Geo FrontExtrude(IList<Vector2> pts, double depth, double bevel = 0.03, int smooth = 1)
        {
            var sp = smooth > 0 ? Chaikin(pts, smooth) : new List<Vector2>(pts);
            return ExtrudeShape(sp, depth, bevel);
        }

        /// <summary>Profile points [x, z] (top view) extruded vertically, centred about y = 0.</summary>
        public static Geo TopExtrude(IList<Vector2> pts, double height, double bevel = 0.03, int smooth = 0)
        {
            var sp = smooth > 0 ? Chaikin(pts, smooth) : new List<Vector2>(pts);
            return ExtrudeShape(sp, height, bevel).RotateX(Math.PI / 2);
        }

        /// <summary>Lathe about the Y axis. pts = (radius, y).</summary>
        public static Geo Lathe(IList<Vector2> pts, int seg = 12) => Geo.Lathe(pts, seg);

        /// <summary>Lathe whose axis is +Z. pts = (radius, z).</summary>
        public static Geo LatheZ(IList<Vector2> pts, int seg = 12) => Geo.Lathe(pts, seg).RotateX(Math.PI / 2);

        /// <summary>Wheel-arch fender: annular sector around the wheel axis (X). Angles from +Z towards +Y.</summary>
        public static Geo FenderGeo(double rin, double thick, double width, double a0, double a1, int n = 5)
        {
            var outer = new List<Vector2>(); var inner = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                double a = a0 + (a1 - a0) * ((double)i / n);
                outer.Add(new Vector2((float)(Math.Cos(a) * (rin + thick)), (float)(Math.Sin(a) * (rin + thick))));
                inner.Add(new Vector2((float)(Math.Cos(a) * rin), (float)(Math.Sin(a) * rin)));
            }
            inner.Reverse();
            outer.AddRange(inner);
            return SideExtrude(outer, width, 0, 0);
        }
    }
}
