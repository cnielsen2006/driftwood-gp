// Indexed triangle geometry in WEB (three.js) space: right-handed, +X = driver's left, counter-clockwise front faces.
// These are faithful ports of the three.js geometry classes the web kart models use (Box, RoundedBox, Sphere,
// Cylinder/Cone, Torus, Lathe, Circle, Plane, Extrude), so shapes, segment counts and normals match the web version.
// Nothing in here knows about Unity handedness: Parts.BuildMesh() is the single place that converts to Unity space.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.KartModels
{
    /// <summary>Roundness of the kart / driver models: multiplies the segment counts of the round shapes (cylinders, spheres, tori, lathes, rounded-box corners).
    /// 1 = the web game's counts. Set once before the first model is built (the game does it from its quality tier); models are cached.</summary>
    public static class KartDetail
    {
        public static int Tess = 1;
        internal static int T(int n, int max = 32) { return n < 5 || Tess <= 1 ? n : Math.Min(max, n * Tess); }
    }

    internal sealed class Geo
    {
        public readonly List<Vector3> p = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<int> i = new List<int>();

        public int TriCount => i.Count / 3;

        /// <summary>Like applyMatrix4 in three.js: positions by m, normals by the normal matrix, winding flipped if det &lt; 0.</summary>
        public Geo Transform(Matrix4x4 m)
        {
            Matrix4x4 nm = m.inverse.transpose;
            for (int k = 0; k < p.Count; k++)
            {
                p[k] = m.MultiplyPoint3x4(p[k]);
                Vector3 v = nm.MultiplyVector(n[k]);
                n[k] = v.sqrMagnitude > 0 ? v.normalized : v;
            }
            if (m.determinant < 0)
                for (int t = 0; t < i.Count; t += 3) { int tmp = i[t + 1]; i[t + 1] = i[t + 2]; i[t + 2] = tmp; }
            return this;
        }
        public Geo RotateX(double a) => Transform(Mx.RotX(a));
        public Geo RotateY(double a) => Transform(Mx.RotY(a));
        public Geo RotateZ(double a) => Transform(Mx.RotZ(a));

        // ---- three.js geometry ports ---------------------------------------------------------------
        public static Geo Box(double w, double h, double d) => BoxSeg(w, h, d, 1, 1, 1);

        public static Geo BoxSeg(double width, double height, double depth, int ws, int hs, int ds)
        {
            var g = new Geo();
            // u, v, w are axis indices (0=x,1=y,2=z)
            void Plane(int u, int v, int w, int udir, int vdir, double pw, double ph, double pd, int gx, int gy)
            {
                double segW = pw / gx, segH = ph / gy, wh = pw / 2, hh = ph / 2, dh = pd / 2;
                int nv = g.p.Count;
                for (int iy = 0; iy <= gy; iy++)
                {
                    double y = iy * segH - hh;
                    for (int ix = 0; ix <= gx; ix++)
                    {
                        double x = ix * segW - wh;
                        var pos = new float[3]; pos[u] = (float)(x * udir); pos[v] = (float)(y * vdir); pos[w] = (float)dh;
                        var nrm = new float[3]; nrm[w] = pd > 0 ? 1 : -1;
                        g.p.Add(new Vector3(pos[0], pos[1], pos[2]));
                        g.n.Add(new Vector3(nrm[0], nrm[1], nrm[2]));
                    }
                }
                int gx1 = gx + 1;
                for (int iy = 0; iy < gy; iy++)
                    for (int ix = 0; ix < gx; ix++)
                    {
                        int a = nv + ix + gx1 * iy, b = nv + ix + gx1 * (iy + 1), c = nv + (ix + 1) + gx1 * (iy + 1), dd = nv + (ix + 1) + gx1 * iy;
                        g.i.Add(a); g.i.Add(b); g.i.Add(dd);
                        g.i.Add(b); g.i.Add(c); g.i.Add(dd);
                    }
            }
            Plane(2, 1, 0, -1, -1, depth, height, width, ds, hs);
            Plane(2, 1, 0, 1, -1, depth, height, -width, ds, hs);
            Plane(0, 2, 1, 1, 1, width, depth, height, ws, ds);
            Plane(0, 2, 1, 1, -1, width, depth, -height, ws, ds);
            Plane(0, 1, 2, 1, -1, width, height, depth, ws, hs);
            Plane(0, 1, 2, -1, -1, width, height, -depth, ws, hs);
            return g;
        }

        /// <summary>three/addons RoundedBoxGeometry (per-vertex rounded normals).</summary>
        public static Geo RoundedBox(double width, double height, double depth, int segments, double radius)
        {
            if (KartDetail.Tess > 1) segments = Math.Min(8, segments * KartDetail.Tess);
            int total = segments * 2 + 1;
            radius = Math.Min(Math.Min(width / 2, height / 2), Math.Min(depth / 2, radius));
            Geo g = BoxSeg(1, 1, 1, total, total, total);
            if (total == 1) return g;
            double half = 0.5 / total;
            double bx = width / 2 - radius, by = height / 2 - radius, bz = depth / 2 - radius;
            for (int k = 0; k < g.p.Count; k++)
            {
                Vector3 ps = g.p[k];
                double nx = ps.x - Math.Sign(ps.x) * half, ny = ps.y - Math.Sign(ps.y) * half, nz = ps.z - Math.Sign(ps.z) * half;
                double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= len; ny /= len; nz /= len;
                g.p[k] = new Vector3((float)(bx * Math.Sign(ps.x) + nx * radius), (float)(by * Math.Sign(ps.y) + ny * radius), (float)(bz * Math.Sign(ps.z) + nz * radius));
                g.n[k] = new Vector3((float)nx, (float)ny, (float)nz);
            }
            return g;
        }

        public static Geo Sphere(double radius, int ws, int hs, double phiStart = 0, double phiLength = Math.PI * 2, double thetaStart = 0, double thetaLength = Math.PI)
        {
            ws = KartDetail.T(Math.Max(3, ws)); hs = KartDetail.T(Math.Max(2, hs), 20);
            double thetaEnd = Math.Min(thetaStart + thetaLength, Math.PI);
            var g = new Geo();
            var grid = new List<int[]>();
            int index = 0;
            for (int iy = 0; iy <= hs; iy++)
            {
                var row = new int[ws + 1];
                double v = (double)iy / hs;
                for (int ix = 0; ix <= ws; ix++)
                {
                    double u = (double)ix / ws;
                    double phi = phiStart + u * phiLength, th = thetaStart + v * thetaLength;
                    var pos = new Vector3((float)(-radius * Math.Cos(phi) * Math.Sin(th)), (float)(radius * Math.Cos(th)), (float)(radius * Math.Sin(phi) * Math.Sin(th)));
                    g.p.Add(pos);
                    g.n.Add(pos.sqrMagnitude > 0 ? pos.normalized : Vector3.up);
                    row[ix] = index++;
                }
                grid.Add(row);
            }
            for (int iy = 0; iy < hs; iy++)
                for (int ix = 0; ix < ws; ix++)
                {
                    int a = grid[iy][ix + 1], b = grid[iy][ix], c = grid[iy + 1][ix], d = grid[iy + 1][ix + 1];
                    if (iy != 0 || thetaStart > 0) { g.i.Add(a); g.i.Add(b); g.i.Add(d); }
                    if (iy != hs - 1 || thetaEnd < Math.PI) { g.i.Add(b); g.i.Add(c); g.i.Add(d); }
                }
            return g;
        }

        /// <summary>CylinderGeometry with heightSegments = 1 (radiusTop at +y).</summary>
        public static Geo Cylinder(double rt, double rb, double height, int radial, bool open = false)
        {
            radial = KartDetail.T(radial);
            var g = new Geo();
            double halfH = height / 2;
            double slope = (rb - rt) / height;
            var rows = new int[2][];
            int index = 0;
            for (int y = 0; y <= 1; y++)
            {
                var row = new int[radial + 1];
                double v = y;
                double radius = v * (rb - rt) + rt;
                for (int x = 0; x <= radial; x++)
                {
                    double th = (double)x / radial * Math.PI * 2;
                    double s = Math.Sin(th), c = Math.Cos(th);
                    g.p.Add(new Vector3((float)(radius * s), (float)(-v * height + halfH), (float)(radius * c)));
                    g.n.Add(new Vector3((float)s, (float)slope, (float)c).normalized);
                    row[x] = index++;
                }
                rows[y] = row;
            }
            for (int x = 0; x < radial; x++)
            {
                int a = rows[0][x], b = rows[1][x], c = rows[1][x + 1], d = rows[0][x + 1];
                if (rt > 0) { g.i.Add(a); g.i.Add(b); g.i.Add(d); }
                if (rb > 0) { g.i.Add(b); g.i.Add(c); g.i.Add(d); }
            }
            if (!open)
            {
                if (rt > 0) Cap(g, true, rt, halfH, radial, ref index);
                if (rb > 0) Cap(g, false, rb, halfH, radial, ref index);
            }
            return g;
        }

        static void Cap(Geo g, bool top, double radius, double halfH, int radial, ref int index)
        {
            double sign = top ? 1 : -1;
            int centerStart = index;
            for (int x = 1; x <= radial; x++) { g.p.Add(new Vector3(0, (float)(halfH * sign), 0)); g.n.Add(new Vector3(0, (float)sign, 0)); index++; }
            int centerEnd = index;
            for (int x = 0; x <= radial; x++)
            {
                double th = (double)x / radial * Math.PI * 2;
                g.p.Add(new Vector3((float)(radius * Math.Sin(th)), (float)(halfH * sign), (float)(radius * Math.Cos(th))));
                g.n.Add(new Vector3(0, (float)sign, 0));
                index++;
            }
            for (int x = 0; x < radial; x++)
            {
                int c = centerStart + x, i = centerEnd + x;
                if (top) { g.i.Add(i); g.i.Add(i + 1); g.i.Add(c); }
                else { g.i.Add(i + 1); g.i.Add(i); g.i.Add(c); }
            }
        }

        public static Geo Cone(double radius, double height, int radial) => Cylinder(0, radius, height, radial, false);

        public static Geo Torus(double radius, double tube, int radial, int tubular, double arc = Math.PI * 2)
        {
            radial = KartDetail.T(radial, 12); tubular = KartDetail.T(tubular);
            var g = new Geo();
            for (int j = 0; j <= radial; j++)
            {
                double v = (double)j / radial * Math.PI * 2;
                for (int i = 0; i <= tubular; i++)
                {
                    double u = (double)i / tubular * arc;
                    var vert = new Vector3((float)((radius + tube * Math.Cos(v)) * Math.Cos(u)), (float)((radius + tube * Math.Cos(v)) * Math.Sin(u)), (float)(tube * Math.Sin(v)));
                    var center = new Vector3((float)(radius * Math.Cos(u)), (float)(radius * Math.Sin(u)), 0);
                    g.p.Add(vert); g.n.Add((vert - center).normalized);
                }
            }
            for (int j = 1; j <= radial; j++)
                for (int i = 1; i <= tubular; i++)
                {
                    int a = (tubular + 1) * j + i - 1, b = (tubular + 1) * (j - 1) + i - 1, c = (tubular + 1) * (j - 1) + i, d = (tubular + 1) * j + i;
                    g.i.Add(a); g.i.Add(b); g.i.Add(d);
                    g.i.Add(b); g.i.Add(c); g.i.Add(d);
                }
            return g;
        }

        /// <summary>LatheGeometry about Y; pts = (radius, y).</summary>
        public static Geo Lathe(IList<Vector2> pts, int segments = 12)
        {
            segments = KartDetail.T(segments);
            var g = new Geo();
            int np = pts.Count;
            var init = new Vector3[np];
            Vector3 prev = Vector3.zero;
            for (int j = 0; j < np; j++)
            {
                if (j == 0)
                {
                    float dx = pts[1].x - pts[0].x, dy = pts[1].y - pts[0].y;
                    var nrm = new Vector3(dy, -dx, 0);
                    prev = nrm;
                    init[j] = nrm.normalized;
                }
                else if (j == np - 1) init[j] = prev.normalized;
                else
                {
                    float dx = pts[j + 1].x - pts[j].x, dy = pts[j + 1].y - pts[j].y;
                    var nrm = new Vector3(dy, -dx, 0);
                    var cur = nrm;
                    nrm += prev;
                    init[j] = nrm.normalized;
                    prev = cur;
                }
            }
            for (int i = 0; i <= segments; i++)
            {
                double phi = (double)i / segments * Math.PI * 2;
                float sin = (float)Math.Sin(phi), cos = (float)Math.Cos(phi);
                for (int j = 0; j < np; j++)
                {
                    g.p.Add(new Vector3(pts[j].x * sin, pts[j].y, pts[j].x * cos));
                    g.n.Add(new Vector3(init[j].x * sin, init[j].y, init[j].x * cos));
                }
            }
            for (int i = 0; i < segments; i++)
                for (int j = 0; j < np - 1; j++)
                {
                    int bse = j + i * np;
                    int a = bse, b = bse + np, c = bse + np + 1, d = bse + 1;
                    g.i.Add(a); g.i.Add(b); g.i.Add(d);
                    g.i.Add(c); g.i.Add(d); g.i.Add(b);
                }
            return g;
        }

        public static Geo Circle(double radius, int segments)
        {
            var g = new Geo();
            segments = KartDetail.T(segments);
            g.p.Add(Vector3.zero); g.n.Add(new Vector3(0, 0, 1));
            for (int s = 0; s <= segments; s++)
            {
                double a = (double)s / segments * Math.PI * 2;
                g.p.Add(new Vector3((float)(radius * Math.Cos(a)), (float)(radius * Math.Sin(a)), 0)); g.n.Add(new Vector3(0, 0, 1));
            }
            for (int k = 1; k <= segments; k++) { g.i.Add(k); g.i.Add(k + 1); g.i.Add(0); }
            return g;
        }

        public static Geo Plane(double w, double h)
        {
            var g = new Geo();
            for (int iy = 0; iy < 2; iy++)
            {
                double y = iy * h - h / 2;
                for (int ix = 0; ix < 2; ix++) { g.p.Add(new Vector3((float)(ix * w - w / 2), (float)-y, 0)); g.n.Add(new Vector3(0, 0, 1)); }
            }
            g.i.AddRange(new[] { 0, 2, 1, 2, 3, 1 });
            return g;
        }

        // ---- ExtrudeGeometry (single shape, no holes, steps = 1, bevelSegments = 1) ----------------
        /// <summary>
        /// Port of ExtrudeGeometry for a hole-free polygon: bevelSize = bt, bevelOffset = -bt.
        /// Flat-shaded (computeVertexNormals on a non-indexed geometry). Cap triangulation uses ear clipping
        /// (earcut in three.js): triangle counts match, the cap triangle layout may differ.
        /// </summary>
        public static Geo Extrude(IList<Vector2> shape, double depth, double bt, bool bevelEnabled)
        {
            int bevelSegments = bevelEnabled ? 1 : 0;
            double bevelSize = bevelEnabled ? bt : 0, bevelThickness = bevelEnabled ? bt : 0, bevelOffset = bevelEnabled ? -bt : 0;

            var vertices = new List<double[]>();
            foreach (var s in shape) vertices.Add(new double[] { s.x, s.y });
            MergeOverlapping(vertices);                                  // closePath adds a closing point; three merges overlaps
            if (SignedArea(vertices) >= 0) vertices.Reverse();            // three makes the contour clockwise
            var contour = vertices;
            int vlen = contour.Count;

            var mov = new double[vlen][];
            for (int k = 0; k < vlen; k++)
                mov[k] = BevelVec(contour[k], contour[(k + vlen - 1) % vlen], contour[(k + 1) % vlen]);

            var ph = new List<double[]>();   // placeholder vertices x,y,z
            double[] Scale(double[] pt, double[] vec, double size) => new[] { pt[0] + vec[0] * size, pt[1] + vec[1] * size };

            var contracted = new List<Vector2>();
            List<int[]> faces;
            if (bevelSegments == 0)
            {
                faces = Triangulate(ToV2(contour));
            }
            else
            {
                for (int b = 0; b < bevelSegments; b++)
                {
                    double t = (double)b / bevelSegments;
                    double z = bevelThickness * Math.Cos(t * Math.PI / 2);
                    double bs = bevelSize * Math.Sin(t * Math.PI / 2) + bevelOffset;
                    for (int k = 0; k < vlen; k++)
                    {
                        var vert = Scale(contour[k], mov[k], bs);
                        ph.Add(new[] { vert[0], vert[1], -z });
                        if (t == 0) contracted.Add(new Vector2((float)vert[0], (float)vert[1]));
                    }
                }
                faces = Triangulate(contracted);
            }

            double bsFull = bevelSize + bevelOffset;
            for (int k = 0; k < vlen; k++)
            {
                var vert = bevelEnabled ? Scale(contour[k], mov[k], bsFull) : contour[k];
                ph.Add(new[] { vert[0], vert[1], 0 });
            }
            for (int k = 0; k < vlen; k++)
            {
                var vert = bevelEnabled ? Scale(contour[k], mov[k], bsFull) : contour[k];
                ph.Add(new[] { vert[0], vert[1], depth });
            }
            for (int b = bevelSegments - 1; b >= 0; b--)
            {
                double t = (double)b / bevelSegments;
                double z = bevelThickness * Math.Cos(t * Math.PI / 2);
                double bs = bevelSize * Math.Sin(t * Math.PI / 2) + bevelOffset;
                for (int k = 0; k < vlen; k++)
                {
                    var vert = Scale(contour[k], mov[k], bs);
                    ph.Add(new[] { vert[0], vert[1], depth + z });
                }
            }

            var tri = new List<int>();     // indices into ph, 3 per triangle
            int topLayer = 1 + bevelSegments * 2;   // steps (= 1) + 2 * bevelSegments
            foreach (var f in faces) { tri.Add(f[2]); tri.Add(f[1]); tri.Add(f[0]); }
            foreach (var f in faces) { tri.Add(f[0] + vlen * topLayer); tri.Add(f[1] + vlen * topLayer); tri.Add(f[2] + vlen * topLayer); }
            int bands = 1 + bevelSegments * 2;
            for (int ii = vlen - 1; ii >= 0; ii--)
            {
                int j = ii, k = ii - 1; if (k < 0) k = vlen - 1;
                for (int s = 0; s < bands; s++)
                {
                    int s1 = vlen * s, s2 = vlen * (s + 1);
                    int a = j + s1, b = k + s1, c = k + s2, d = j + s2;
                    tri.Add(a); tri.Add(b); tri.Add(d);
                    tri.Add(b); tri.Add(c); tri.Add(d);
                }
            }

            var g = new Geo();
            for (int t = 0; t < tri.Count; t += 3)
            {
                var a = ToV3(ph[tri[t]]); var b2 = ToV3(ph[tri[t + 1]]); var c2 = ToV3(ph[tri[t + 2]]);
                var nrm = Vector3.Cross(b2 - a, c2 - a);
                nrm = nrm.sqrMagnitude > 1e-20f ? nrm.normalized : Vector3.zero;
                int baseIdx = g.p.Count;
                g.p.Add(a); g.p.Add(b2); g.p.Add(c2);
                g.n.Add(nrm); g.n.Add(nrm); g.n.Add(nrm);
                g.i.Add(baseIdx); g.i.Add(baseIdx + 1); g.i.Add(baseIdx + 2);
            }
            return g;
        }

        static Vector3 ToV3(double[] a) => new Vector3((float)a[0], (float)a[1], (float)a[2]);
        static List<Vector2> ToV2(List<double[]> pts) { var l = new List<Vector2>(pts.Count); foreach (var q in pts) l.Add(new Vector2((float)q[0], (float)q[1])); return l; }

        static double SignedArea(List<double[]> pts)
        {
            double a = 0;
            for (int p = pts.Count - 1, q = 0; q < pts.Count; p = q++) a += pts[p][0] * pts[q][1] - pts[q][0] * pts[p][1];
            return a * 0.5;     // > 0 = counter-clockwise
        }

        static void MergeOverlapping(List<double[]> pts)
        {
            const double TH = 1e-10, THSQ = TH * TH;
            if (pts.Count < 2) return;
            var prev = pts[0];
            for (int i = 1; i <= pts.Count; i++)
            {
                int ci = i % pts.Count;
                var cur = pts[ci];
                double dx = cur[0] - prev[0], dy = cur[1] - prev[1];
                double sc = Math.Max(Math.Max(Math.Abs(cur[0]), Math.Abs(cur[1])), Math.Max(Math.Abs(prev[0]), Math.Abs(prev[1])));
                if (dx * dx + dy * dy <= THSQ * sc * sc) { pts.RemoveAt(ci); i--; if (pts.Count < 2) return; continue; }
                prev = cur;
            }
        }

        const double EPS = 2.220446049250313e-16;

        static double[] BevelVec(double[] inPt, double[] inPrev, double[] inNext)
        {
            double tx, ty, shrink;
            double vpx = inPt[0] - inPrev[0], vpy = inPt[1] - inPrev[1];
            double vnx = inNext[0] - inPt[0], vny = inNext[1] - inPt[1];
            double vplen2 = vpx * vpx + vpy * vpy;
            double col = vpx * vny - vpy * vnx;
            if (Math.Abs(col) > EPS)
            {
                double vplen = Math.Sqrt(vplen2), vnlen = Math.Sqrt(vnx * vnx + vny * vny);
                double ppx = inPrev[0] - vpy / vplen, ppy = inPrev[1] + vpx / vplen;
                double pnx = inNext[0] - vny / vnlen, pny = inNext[1] + vnx / vnlen;
                double sf = ((pnx - ppx) * vny - (pny - ppy) * vnx) / (vpx * vny - vpy * vnx);
                tx = ppx + vpx * sf - inPt[0]; ty = ppy + vpy * sf - inPt[1];
                double l2 = tx * tx + ty * ty;
                if (l2 <= 2) return new[] { tx, ty };
                shrink = Math.Sqrt(l2 / 2);
            }
            else
            {
                bool eq = false;
                if (vpx > EPS) { if (vnx > EPS) eq = true; }
                else if (vpx < -EPS) { if (vnx < -EPS) eq = true; }
                else if (Math.Sign(vpy) == Math.Sign(vny)) eq = true;
                if (eq) { tx = -vpy; ty = vpx; shrink = Math.Sqrt(vplen2); }
                else { tx = vpx; ty = vpy; shrink = Math.Sqrt(vplen2 / 2); }
            }
            return new[] { tx / shrink, ty / shrink };
        }

        /// <summary>Ear-clipping triangulation of a simple polygon. Returns CCW (y up) index triples; collinear points are dropped like earcut does.</summary>
        static List<int[]> Triangulate(List<Vector2> pts)
        {
            var res = new List<int[]>();
            int n = pts.Count;
            if (n < 3) return res;
            var idx = new List<int>(n);
            for (int k = 0; k < n; k++) idx.Add(k);
            double area = 0;
            for (int p = n - 1, q = 0; q < n; p = q++) area += (double)pts[p].x * pts[q].y - (double)pts[q].x * pts[p].y;
            if (area < 0) idx.Reverse();   // make CCW

            double Cross(int a, int b, int c) =>
                ((double)pts[b].x - pts[a].x) * ((double)pts[c].y - pts[a].y) - ((double)pts[b].y - pts[a].y) * ((double)pts[c].x - pts[a].x);

            double scale = 0;
            foreach (var q in pts) scale = Math.Max(scale, Math.Max(Math.Abs(q.x), Math.Abs(q.y)));
            double eps = 1e-9 * Math.Max(scale * scale, 1e-6);

            bool Inside(int a, int b, int c, int pIdx)
            {
                double c1 = Cross(a, b, pIdx), c2 = Cross(b, c, pIdx), c3 = Cross(c, a, pIdx);
                return c1 >= -eps && c2 >= -eps && c3 >= -eps;
            }

            int guard = 0;
            while (idx.Count > 3 && guard++ < 10000)
            {
                bool clipped = false;
                int m = idx.Count;
                for (int e = 0; e < m; e++)
                {
                    int a = idx[(e + m - 1) % m], b = idx[e], c = idx[(e + 1) % m];
                    double cr = Cross(a, b, c);
                    if (Math.Abs(cr) <= eps) { idx.RemoveAt(e); clipped = true; break; }      // collinear / duplicate: drop
                    if (cr < 0) continue;                                                   // reflex
                    bool ok = true;
                    for (int q = 0; q < m && ok; q++)
                    {
                        int o = idx[q];
                        if (o == a || o == b || o == c) continue;
                        if ((pts[o] - pts[a]).sqrMagnitude < 1e-14f || (pts[o] - pts[b]).sqrMagnitude < 1e-14f || (pts[o] - pts[c]).sqrMagnitude < 1e-14f) continue;
                        if (Inside(a, b, c, o)) ok = false;
                    }
                    if (!ok) continue;
                    res.Add(new[] { a, b, c });
                    idx.RemoveAt(e); clipped = true; break;
                }
                if (!clipped)
                {   // degenerate input: clip the most convex vertex to make progress
                    int best = 0; double bestCr = double.MinValue; int m2 = idx.Count;
                    for (int e = 0; e < m2; e++) { double cr = Cross(idx[(e + m2 - 1) % m2], idx[e], idx[(e + 1) % m2]); if (cr > bestCr) { bestCr = cr; best = e; } }
                    res.Add(new[] { idx[(best + m2 - 1) % m2], idx[best], idx[(best + 1) % m2] });
                    idx.RemoveAt(best);
                }
            }
            if (idx.Count == 3 && Math.Abs(Cross(idx[0], idx[1], idx[2])) > eps) res.Add(new[] { idx[0], idx[1], idx[2] });
            return res;
        }
    }

    /// <summary>Matrix helpers with three.js conventions (right-handed rotations, Euler order YXZ as Parts uses).</summary>
    internal static class Mx
    {
        public static Matrix4x4 RotX(double a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); var m = Matrix4x4.identity; m[1, 1] = c; m[1, 2] = -s; m[2, 1] = s; m[2, 2] = c; return m; }
        public static Matrix4x4 RotY(double a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); var m = Matrix4x4.identity; m[0, 0] = c; m[0, 2] = s; m[2, 0] = -s; m[2, 2] = c; return m; }
        public static Matrix4x4 RotZ(double a) { float c = (float)Math.Cos(a), s = (float)Math.Sin(a); var m = Matrix4x4.identity; m[0, 0] = c; m[0, 1] = -s; m[1, 0] = s; m[1, 1] = c; return m; }

        /// <summary>T * R(YXZ) * S, like Matrix4.compose(position, quaternion.setFromEuler(x, y, z, 'YXZ'), scale) in three.js.</summary>
        public static Matrix4x4 Compose(Vector3 p, Vector3 r, Vector3 s)
        {
            Matrix4x4 R = RotY(r.y) * RotX(r.x) * RotZ(r.z);
            for (int row = 0; row < 3; row++) { R[row, 0] *= s.x; R[row, 1] *= s.y; R[row, 2] *= s.z; }
            R[0, 3] = p.x; R[1, 3] = p.y; R[2, 3] = p.z;
            return R;
        }

        /// <summary>Rotation taking unit vector 'from' to unit vector 'to' (axis-angle), translated to p.</summary>
        public static Matrix4x4 FromUnitVectors(Vector3 from, Vector3 to, Vector3 p)
        {
            float c = Vector3.Dot(from, to);
            Vector3 k;
            float ang;
            if (c < -0.999999f) { k = new Vector3(0, 0, 1); ang = Mathf.PI; }
            else
            {
                k = Vector3.Cross(from, to); float sl = k.magnitude;
                if (sl < 1e-8f) { k = new Vector3(0, 0, 1); ang = 0; } else { k /= sl; ang = Mathf.Atan2(sl, c); }
            }
            float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
            Vector3 Rot(Vector3 v) => v * cs + Vector3.Cross(k, v) * sn + k * (Vector3.Dot(k, v) * (1 - cs));
            Vector3 cx = Rot(new Vector3(1, 0, 0)), cy = Rot(new Vector3(0, 1, 0)), cz = Rot(new Vector3(0, 0, 1));
            var m = Matrix4x4.identity;
            m[0, 0] = cx.x; m[1, 0] = cx.y; m[2, 0] = cx.z;
            m[0, 1] = cy.x; m[1, 1] = cy.y; m[2, 1] = cy.z;
            m[0, 2] = cz.x; m[1, 2] = cz.y; m[2, 2] = cz.z;
            m[0, 3] = p.x; m[1, 3] = p.y; m[2, 3] = p.z;
            return m;
        }
    }
}
