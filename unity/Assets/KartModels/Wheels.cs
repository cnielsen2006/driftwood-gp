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

            // Tyre body: lathe around Y, then laid onto X.
            // R is the outer radius INCLUDING lug tops, so a wheel centred at y = R touches the ground exactly.
            double lugH0 = t.lugH;
            double Rt = R - lugH0 * 0.9;
            var pro = new List<Vector2> { new Vector2((float)(R * 0.58), (float)(-w * 0.92)), new Vector2((float)(Rt * 0.92), (float)-w), new Vector2((float)Rt, (float)(-w * 0.6)) };
            if (t.grooves) { pro.Add(new Vector2((float)(Rt * 0.94), (float)(-w * 0.25))); pro.Add(new Vector2((float)(Rt * 0.94), (float)(w * 0.25))); }
            pro.Add(new Vector2((float)Rt, (float)(w * 0.6))); pro.Add(new Vector2((float)(Rt * 0.92), (float)w)); pro.Add(new Vector2((float)(R * 0.58), (float)(w * 0.92)));
            P.Add(Geo.Lathe(pro, seg).RotateZ(-Math.PI / 2), o.tyre);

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

            // Hubs: recessed outer disc, centre cap, spokes (flat quads); plain inner disc.
            double hubR = R * t.hubR;
            double hx = w * 0.9;
            Action<double, double, Col, double, int> disc = (r, x, col, dir, seg2) => P.Add(Geo.Circle(r, seg2).RotateY(dir * Math.PI / 2), col, v(x, 0, 0));
            disc(hubR, hx, o.hub, 1, 10);
            disc(hubR, -hx, shade(o.hub, 0.6), -1, 8);
            P.Cx(R * 0.19, R * 0.14, 0.05, o.spoke, v(hx + 0.025, 0, 0), 6);
            int spokes = t.spokes;
            for (int i = 0; i < spokes; i++)
            {
                double a = ((double)i / spokes) * Math.PI * 2 + 0.3;
                double rc = hubR * 0.55;
                Geo q = Geo.Plane(0.07, hubR * 0.95).RotateY(Math.PI / 2);   // faces +Z; turn to face +X
                P.Add(q, o.spoke, v(hx + 0.006, rc * Math.Cos(a), rc * Math.Sin(a)), v(a, 0, 0));
            }

            if (side < 0) P.ApplyAll(Mx.RotY(Math.PI));
            return P.BuildMesh(name);
        }
    }
}
