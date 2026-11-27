// Extra primitive triangle lists for theme prop builders: THREE.SphereGeometry with a theta range (domes) and THREE.CylinderGeometry with an angle
// range (half barrels / arches). Same conventions as Prim (non-indexed, outward = CCW right-handed cross, WEB-space ready for Mesher.Web()).
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ThemePrims
    {
        static void Emit(List<Vector3> o, Vector3 a, Vector3 b, Vector3 c, Vector3 outward)
        {
            var cr = Vector3.Cross(b - a, c - a);
            if (cr.sqrMagnitude < 1e-14f) return;
            if (Vector3.Dot(cr, outward) < 0f) { o.Add(a); o.Add(c); o.Add(b); } else { o.Add(a); o.Add(b); o.Add(c); }
        }

        /// <summary>THREE.SphereGeometry(r, ws, hs, 0, 2PI, thetaStart, thetaLength) - e.g. thetaLength = PI/2 for an open dome (no bottom cap).</summary>
        public static Vector3[] Dome(float radius, int ws, int hs, float thetaLength = Mathf.PI / 2f, float thetaStart = 0f)
        {
            var grid = new Vector3[hs + 1, ws + 1];
            for (int iy = 0; iy <= hs; iy++)
            {
                float v = (float)iy / hs, th = thetaStart + v * thetaLength;
                for (int ix = 0; ix <= ws; ix++)
                {
                    float u = (float)ix / ws;
                    grid[iy, ix] = new Vector3(-radius * Mathf.Cos(u * Mathf.PI * 2f) * Mathf.Sin(th), radius * Mathf.Cos(th), radius * Mathf.Sin(u * Mathf.PI * 2f) * Mathf.Sin(th));
                }
            }
            float thetaEnd = thetaStart + thetaLength;
            var o = new List<Vector3>();
            for (int iy = 0; iy < hs; iy++)
                for (int ix = 0; ix < ws; ix++)
                {
                    Vector3 a = grid[iy, ix + 1], b = grid[iy, ix], c = grid[iy + 1, ix], d = grid[iy + 1, ix + 1];
                    if (iy != 0 || thetaStart > 0f) Emit(o, a, b, d, a + b + d);
                    if (iy != hs - 1 || thetaEnd < Mathf.PI) Emit(o, b, c, d, b + c + d);
                }
            return o.ToArray();
        }

        /// <summary>THREE.CylinderGeometry(rTop, rBot, h, seg, 1, false, thetaStart, thetaLength) with end caps (fan from the axis).</summary>
        public static Vector3[] CylinderArc(float rTop, float rBot, float h, int seg, float thetaStart, float thetaLength)
        {
            var o = new List<Vector3>(); float hh = h / 2f, slope = (rBot - rTop) / h;
            for (int i = 0; i < seg; i++)
            {
                float t0 = thetaStart + (float)i / seg * thetaLength, t1 = thetaStart + (float)(i + 1) / seg * thetaLength;
                float s0 = Mathf.Sin(t0), c0 = Mathf.Cos(t0), s1 = Mathf.Sin(t1), c1 = Mathf.Cos(t1);
                Vector3 top0 = new Vector3(rTop * s0, hh, rTop * c0), top1 = new Vector3(rTop * s1, hh, rTop * c1);
                Vector3 bot0 = new Vector3(rBot * s0, -hh, rBot * c0), bot1 = new Vector3(rBot * s1, -hh, rBot * c1);
                var n = new Vector3(Mathf.Sin((t0 + t1) / 2), slope, Mathf.Cos((t0 + t1) / 2));
                Emit(o, top0, bot0, top1, n); Emit(o, top1, bot0, bot1, n);
                if (rTop > 0f) Emit(o, new Vector3(0, hh, 0), top0, top1, Vector3.up);
                if (rBot > 0f) Emit(o, new Vector3(0, -hh, 0), bot0, bot1, Vector3.down);
            }
            return o.ToArray();
        }
    }
}
