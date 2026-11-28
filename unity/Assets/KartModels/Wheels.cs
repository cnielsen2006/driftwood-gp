// Tyre + hub geometry (port of src/kart/model/wheels.js): axis = X, outer face towards the wheel's own outside
// (web +X for left wheels, web -X for right wheels; Parts.BuildMesh() mirrors, so in Unity the left wheel faces -X).
using System;
using System.Collections.Generic;
using UnityEngine;
using static DriftwoodGP.KartModels.ColorOps;
using static DriftwoodGP.KartModels.V;

namespace DriftwoodGP.KartModels
{
    internal static class Wheels
    {
        /// <summary>side: +1 (left wheel, outside = web +X) or -1 (right wheel).</summary>
        public static Mesh Build(WheelStyle o, int side, string name)
        {
            double R = o.R, W = o.W;
            double w = W / 2;
            var P = new Parts();
            TyreSpec t = o.t;
            int seg = t.seg;

            // Tyre body: lathe around Y, then laid onto X. A balloon ("donut") section: bulging sidewalls, rounded shoulders, flat tread.
            // R is the outer radius INCLUDING lug tops, so a wheel centred at y = R touches the ground exactly.
            double lugH0 = t.lugH;
            double Rt = R - lugH0 * 0.9;
            var pro = new List<Vector2>();
            Action<double, double> A = (r, x) => pro.Add(new Vector2((float)r, (float)x));
            A(R * 0.50, -w * 0.80); A(R * 0.66, -w * 0.97); A(Rt * 0.86, -w); A(Rt * 0.965, -w * 0.82); A(Rt, -w * 0.5);
            if (t.grooves) { A(Rt * 0.94, -w * 0.22); A(Rt * 0.94, w * 0.22); }
            A(Rt, w * 0.5); A(Rt * 0.965, w * 0.82); A(Rt * 0.86, w); A(R * 0.66, w * 0.97); A(R * 0.50, w * 0.80);
            P.Add(Geo.Lathe(pro, seg).RotateZ(-Math.PI / 2), o.tyre);
            // cream whitewall: a band just proud of the outer sidewall
            if (t.whitewall)
            {
                const double e = 0.007;
                var band = new List<Vector2> { new Vector2((float)(Rt * 0.9), (float)(w * 0.95 + e)), new Vector2((float)(Rt * 0.86), (float)(w + e)), new Vector2((float)(R * 0.64), (float)(w * 0.95 + e)) };
                P.Add(Geo.Lathe(band, seg).RotateZ(-Math.PI / 2), o.wall);
            }

            // Tread lugs (visible spin).
            Col lugCol = lighten(o.tyre, 0.07);
            int rows = t.rows, lugs = t.lugs;
            double lugH = t.lugH;
            double circ = 2 * Math.PI * R;
            for (int row = 0; row < rows; row++)
            {
                double xOff = rows == 1 ? 0 : (row == 0 ? -1 : 1) * W * 0.22;
                double lw = rows == 1 ? W * t.lugW : W * 0.3;
                double phase = row * Math.PI / lugs;
                for (int i = 0; i < lugs; i++)
                {
                    double a = phase + ((double)i / lugs) * Math.PI * 2;
                    double hl = lugH + 0.015;
                    double rc = R - hl / 2;
                    P.Add(Geo.Box(lw, hl, (circ / lugs) * 0.46), lugCol, v(xOff, rc * Math.Cos(a), rc * Math.Sin(a)), v(a, 0, 0));
                }
            }

            // Hubs: recessed outer disc with a rim lip, domed centre cap, spokes (flat quads); plain inner disc.
            double hubR = R * t.hubR;
            double hx = w * 0.86;
            Action<double, double, Col, double, int> disc = (r, x, col, dir, seg2) => P.Add(Geo.Circle(r, seg2).RotateY(dir * Math.PI / 2), col, v(x, 0, 0));
            disc(hubR, hx, o.hub, 1, 12);
            disc(hubR, -hx, shade(o.hub, 0.6), -1, 8);
            if (t.rim) P.Add(Geo.Torus(hubR * 0.94, 0.024, 3, seg), lighten(o.hub, 0.25), v(hx, 0, 0), v(0, Math.PI / 2, 0));
            P.Sp(R * 0.2, o.cap, v(hx + 0.012, 0, 0), v(0.55, 1, 1), 6, 4);
            int spokes = t.spokes;
            for (int i = 0; i < spokes; i++)
            {
                double a = ((double)i / spokes) * Math.PI * 2 + 0.3;
                double rc = hubR * 0.52;
                Geo q = Geo.Plane(0.1, hubR * 0.86).RotateY(Math.PI / 2);   // faces +Z; turn to face +X
                P.Add(q, o.spoke, v(hx + 0.006, rc * Math.Cos(a), rc * Math.Sin(a)), v(a, 0, 0));
            }

            if (side < 0) P.ApplyAll(Mx.RotY(Math.PI));
            return P.BuildMesh(name);
        }
    }
}
