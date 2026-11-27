// The six kart bodies (port of src/kart/model/bodies.js). Each builder fills a PartSet (B = painted body, M = metal /
// chrome, Li = lights, Gl = glass) in WEB kart space: origin on the ground between the wheels, forward = +Z, +X = the
// driver's left. Parts.BuildMesh() converts to Unity space (see Parts.cs), so these read 1:1 against the JS.
using System;
using System.Collections.Generic;
using UnityEngine;
using static DriftwoodGP.KartModels.ColorOps;
using static DriftwoodGP.KartModels.V;

namespace DriftwoodGP.KartModels
{
    internal struct Palette { public Col primary, secondary, accent; }

    internal sealed class TyreSpec
    {
        public int seg = 12, rows = 1, lugs = 10, spokes = 5;
        public double lugH = 0.035, lugW = 0.66, hubR = 0.6;
        public bool grooves;
    }

    /// <summary>Static layout per body: wheels, cockpit and exhaust points (no geometry).</summary>
    internal sealed class Layout
    {
        public double R, W, tx, zf, zr, driverScale, tilt, wr;
        public Vector3 hip, wheel;       // web space
        public Vector3[] exhausts;       // web space
        public bool mid;
        public TyreSpec tyre;
    }

    internal sealed class WheelStyle
    {
        public double R, W;
        public Col tyre, hub, spoke;
        public TyreSpec t;
    }

    internal static class Bodies
    {
        static readonly Col CHROME = 0xdfe5ec;
        static readonly Col STEEL = 0x59606b;
        static readonly Col HEADLIGHT = 0xfff2b3;
        static readonly Col TAIL = 0xff3b30;
        static readonly Col GLASS = 0x9fd8ff;
        const double PI = Math.PI;

        public static readonly Dictionary<string, Layout> LAYOUTS = new Dictionary<string, Layout>
        {
            ["buggy"] = new Layout
            {
                R = 0.34, W = 0.30, tx = 0.70, zf = 0.84, zr = -0.80, driverScale = 0.88,
                hip = v(0, 0.55, -0.22), wheel = v(0, 0.90, 0.22), tilt = 0.85, wr = 0.15,
                exhausts = new[] { v(-0.2, 0.5, -1.33), v(0.2, 0.5, -1.33) },
                tyre = new TyreSpec { seg = 12, lugs = 10, lugH = 0.04, spokes = 5, hubR = 0.6 },
            },
            ["roadster"] = new Layout
            {
                R = 0.30, W = 0.26, tx = 0.68, zf = 0.82, zr = -0.78, driverScale = 0.86,
                hip = v(0, 0.60, -0.2), wheel = v(0, 0.94, 0.16), tilt = 0.95, wr = 0.145,
                exhausts = new[] { v(-0.3, 0.3, -1.3), v(0.3, 0.3, -1.3) },
                tyre = new TyreSpec { seg = 12, lugs = 12, lugH = 0.015, lugW = 0.8, spokes = 7, hubR = 0.72 },
            },
            ["crab"] = new Layout
            {
                R = 0.34, W = 0.32, tx = 0.74, zf = 0.80, zr = -0.78, driverScale = 0.88,
                hip = v(0, 0.55, -0.02), wheel = v(0, 0.90, 0.42), tilt = 0.8, wr = 0.155,
                exhausts = new[] { v(-0.3, 0.42, -1.3), v(0.3, 0.42, -1.3) },
                tyre = new TyreSpec { seg = 12, lugs = 9, lugH = 0.05, spokes = 4, hubR = 0.58 },
            },
            ["truck"] = new Layout
            {
                R = 0.46, W = 0.36, tx = 0.70, zf = 0.80, zr = -0.80, driverScale = 0.88,
                hip = v(0, 0.86, -0.1), wheel = v(0, 1.2, 0.34), tilt = 0.8, wr = 0.15,
                exhausts = new[] { v(-0.28, 0.62, -1.38), v(0.28, 0.62, -1.38) },
                tyre = new TyreSpec { seg = 12, rows = 2, lugs = 8, lugH = 0.075, spokes = 6, hubR = 0.55 },
            },
            ["rocket"] = new Layout
            {
                R = 0.30, W = 0.26, tx = 0.70, zf = 0.80, zr = -0.80, driverScale = 0.84,
                hip = v(0, 0.74, -0.1), wheel = v(0, 1.08, 0.3), tilt = 0.7, wr = 0.14,
                exhausts = new[] { v(0, 0.6, -1.38) },
                tyre = new TyreSpec { seg = 12, lugs = 12, lugH = 0.02, lugW = 0.7, spokes = 3, hubR = 0.76 },
            },
            ["rover"] = new Layout
            {
                R = 0.32, W = 0.30, tx = 0.70, zf = 0.95, zr = -0.95, driverScale = 0.86,
                hip = v(0, 0.80, -0.15), wheel = v(0, 1.14, 0.32), tilt = 0.8, wr = 0.145,
                exhausts = new[] { v(-0.25, 0.62, -1.2), v(0.25, 0.62, -1.2) },
                mid = true,
                tyre = new TyreSpec { seg = 10, lugs = 9, lugH = 0.04, grooves = true, spokes = 6, hubR = 0.62 },
            },
        };

        public static readonly Dictionary<string, Action<PartSet, Palette, Layout>> BUILDERS = new Dictionary<string, Action<PartSet, Palette, Layout>>
        {
            ["buggy"] = Buggy, ["roadster"] = Roadster, ["crab"] = Crab, ["truck"] = Truck, ["rocket"] = Rocket, ["rover"] = Rover,
        };

        /// <summary>Wheel styling per body (colours resolved against the kart palette).</summary>
        public static WheelStyle WheelStyleFor(string name, Palette c)
        {
            Layout L = LAYOUTS[name];
            var ws = new WheelStyle { R = L.R, W = L.W, t = L.tyre, tyre = mix(c.accent, 0x15151b, 0.5), hub = c.secondary, spoke = c.primary };
            if (name == "rocket") ws.spoke = 0xffffff;
            else if (name == "rover") ws.spoke = 0xf1f3f5;
            return ws;
        }

        // ---------------------------------------------------------------------------------------------
        static void Arc(PartSet S, Palette c, Layout L, double[] front, double[] rear, double thick = 0.035, Col? color = null)
        {
            Col col = color ?? c.primary;
            foreach (double s in new[] { 1.0, -1.0 })
            {
                if (front != null) S.B.Add(Shapes.FenderGeo(L.R + 0.05, thick, L.W + 0.04, front[0], front[1]), col, v(s * L.tx, L.R, L.zf));
                if (rear != null) S.B.Add(Shapes.FenderGeo(L.R + 0.05, thick, L.W + 0.04, rear[0], rear[1]), col, v(s * L.tx, L.R, L.zr));
            }
        }

        static void Column(PartSet S, Layout L)
        {
            double x = L.wheel.x, y = L.wheel.y, z = L.wheel.z;
            S.M.Tube(v(x, y - 0.02, z + 0.02), v(x, y - 0.3, z + 0.3), 0.03, STEEL, 6);
        }

        // ===============================================================================================
        static void Buggy(PartSet S, Palette c, Layout L)
        {
            var B = S.B; var M = S.M; var Li = S.Li;
            Col cream = c.secondary, dark = c.accent, seat = shade(cream, 0.5);

            B.Rb(0.92, 0.12, 2.0, dark, v(0, 0.30, 0.0), null, 0.05);
            S.Both(s => B.Rb(0.16, 0.30, 1.5, c.primary, v(s * 0.5, 0.50, -0.12), null, 0.07, 2));
            B.Rb(0.6, 0.12, 0.5, seat, v(0, 0.45, -0.22), null, 0.05);
            B.Rb(0.6, 0.62, 0.12, seat, v(0, 0.82, -0.5), v(-0.12, 0, 0), 0.05);
            B.Rb(0.62, 0.1, 0.14, mix(seat, 0xffffff, 0.2), v(0, 1.14, -0.54), v(-0.12, 0, 0), 0.04);     // headrest
            // cowl + hood
            B.Rb(0.96, 0.34, 0.5, c.primary, v(0, 0.54, 0.5), null, 0.08, 2);
            B.Rb(0.82, 0.22, 0.52, c.primary, v(0, 0.58, 0.93), v(0.15, 0, 0), 0.08, 2);
            B.Bx(0.18, 0.02, 0.46, cream, v(0, 0.716, 0.5));
            B.Bx(0.18, 0.02, 0.5, cream, v(0, 0.694, 0.93), v(0.15, 0, 0));
            // side stripes + number roundels
            S.Both(s =>
            {
                B.Rb(0.02, 0.07, 1.4, cream, v(s * 0.585, 0.52, -0.12), null, 0.008);
                B.Cx(0.11, 0.11, 0.015, cream, v(s * 0.59, 0.54, 0.2), 14);
                B.Cx(0.075, 0.075, 0.02, c.primary, v(s * 0.595, 0.54, 0.2), 12);
            });
            Arc(S, c, L, new[] { 0.1, 1.9 }, new[] { 0.45, 2.85 });

            // front bumper + headlights
            M.Tube(v(-0.5, 0.42, 1.17), v(0.5, 0.42, 1.17), 0.04, CHROME, 6);
            S.Both(s =>
            {
                M.Tube(v(s * 0.42, 0.42, 1.17), v(s * 0.38, 0.5, 0.9), 0.03, CHROME, 5);
                M.Sp(0.05, CHROME, v(s * 0.5, 0.42, 1.17), null, 6, 4);
                M.Cz(0.11, 0.11, 0.05, CHROME, v(s * 0.28, 0.62, 1.12), 12);
                Li.Sp(0.085, HEADLIGHT, v(s * 0.28, 0.62, 1.14), v(1, 1, 0.55), 8, 5);
            });

            // engine, intake, exhaust, spoiler
            B.Rb(0.7, 0.36, 0.5, dark, v(0, 0.60, -0.92), null, 0.06);
            M.Rb(0.5, 0.06, 0.34, STEEL, v(0, 0.8, -0.92), null, 0.02);
            S.Both(s =>
            {
                M.Cy(0.085, 0.085, 0.15, CHROME, v(s * 0.17, 0.9, -0.88), null, 10);
                M.Cy(0.06, 0.06, 0.03, STEEL, v(s * 0.17, 0.985, -0.88), null, 8);
                M.Tube(v(s * 0.2, 0.5, -1.1), v(s * 0.2, 0.5, -1.3), 0.06, CHROME, 8, false);
                M.Cz(0.045, 0.045, 0.02, 0x15151b, v(s * 0.2, 0.5, -1.31), 8);
                Li.Bx(0.14, 0.07, 0.03, TAIL, v(s * 0.3, 0.7, -1.18));
                // spoiler
                B.Rb(0.04, 0.2, 0.3, cream, v(s * 0.53, 1.0, -1.1), null, 0.012);
                M.Tube(v(s * 0.38, 0.55, -1.0), v(s * 0.38, 0.98, -1.1), 0.025, CHROME, 5);
            });
            B.Rb(1.0, 0.04, 0.3, c.primary, v(0, 1.02, -1.1), v(0.1, 0, 0), 0.015);

            // roll cage
            double tubeR = 0.038;
            var joints = new List<Vector3>();
            Action<Vector3, Vector3> T = (a, b) => B.Tube(a, b, tubeR, cream, 6);
            S.Both(s =>
            {
                Vector3 rbs = v(s * 0.5, 0.62, -0.6), rt = v(s * 0.42, 1.5, -0.5), fb = v(s * 0.5, 0.66, 0.12), ft = v(s * 0.4, 1.46, 0.1);
                T(rbs, rt); T(fb, ft); T(rt, ft); T(v(s * 0.5, 0.95, -0.58), v(s * 0.5, 0.95, 0.12));
                T(rt, v(s * 0.4, 0.8, -1.0));
                joints.Add(rt); joints.Add(ft); joints.Add(fb); joints.Add(rbs);
            });
            T(v(-0.42, 1.5, -0.5), v(0.42, 1.5, -0.5)); T(v(-0.4, 1.46, 0.1), v(0.4, 1.46, 0.1));
            T(v(0.5, 0.65, -0.6), v(-0.42, 1.5, -0.5)); T(v(-0.5, 0.65, -0.6), v(0.42, 1.5, -0.5));
            for (int i = 0; i < joints.Count; i++) if (i % 4 < 2) B.Sp(0.05, cream, joints[i], null, 5, 3);

            // steering column + dash gauge
            Column(S, L);
            M.Cy(0.07, 0.07, 0.03, STEEL, v(0, 0.71, 0.55), v(0.4, 0, 0), 10);
        }

        // ===============================================================================================
        static void Roadster(PartSet S, Palette c, Layout L)
        {
            var B = S.B; var M = S.M; var Li = S.Li; var Gl = S.Gl;
            Col white = c.secondary, navy = c.accent;
            // main slab
            var prof = Shapes.P2(
                -1.15, 0.26, -1.22, 0.46, -1.1, 0.62, -0.75, 0.66, -0.5, 0.56, -0.45, 0.50,
                0.2, 0.50, 0.28, 0.62, 0.7, 0.58, 1.1, 0.45, 1.2, 0.36, 1.12, 0.26, 0.5, 0.23, -0.6, 0.23);
            B.Add(Shapes.SideExtrude(prof, 0.98, 0.07, 1), c.primary);
            // cockpit rim
            S.Both(s => B.Rb(0.07, 0.07, 0.8, shade(c.primary, 0.85), v(s * 0.455, 0.54, -0.1), null, 0.03));
            B.Rb(0.62, 0.08, 0.5, shade(navy, 1.2), v(0, 0.53, -0.2), null, 0.04);
            // tail hump / fairing behind the driver
            B.Rb(0.56, 0.34, 0.8, c.primary, v(0, 0.8, -0.78), v(-0.1, 0, 0), 0.14, 2);
            B.Rb(0.4, 0.08, 0.2, shade(navy, 1.4), v(0, 0.97, -0.5), v(-0.1, 0, 0), 0.03);   // headrest pad
            // shark fin
            B.Add(Shapes.SideExtrude(Shapes.P2(-0.45, 0.86, -0.55, 1.2, -0.72, 1.22, -1.12, 0.66, -0.9, 0.6), 0.05, 0.015, 0), white, v(0, 0, 0));
            // stripe
            B.Rb(0.2, 0.02, 0.45, white, v(0, 0.615, 0.49), v(0.095, 0, 0), 0.008);
            B.Rb(0.2, 0.02, 0.5, white, v(0, 0.525, 0.9), v(0.32, 0, 0), 0.008);
            B.Rb(0.2, 0.02, 0.32, white, v(0, 0.675, -1.0), v(0.0, 0, 0), 0.008);
            B.Rb(0.2, 0.03, 0.56, white, v(0, 0.92, -0.72), v(-0.1, 0, 0), 0.01);
            // door roundels
            S.Both(s =>
            {
                B.Cx(0.13, 0.13, 0.014, white, v(s * 0.495, 0.42, -0.05), 16);
                B.Cx(0.085, 0.085, 0.018, navy, v(s * 0.5, 0.42, -0.05), 12);
            });
            Arc(S, c, L, new[] { 0.05, 2.7 }, new[] { 0.2, 3.0 }, 0.03);
            // front splitter + rear lip
            B.Rb(1.3, 0.04, 0.34, white, v(0, 0.2, 1.13), null, 0.015);
            S.Both(s => B.Rb(0.03, 0.12, 0.34, navy, v(s * 0.64, 0.24, 1.13), null, 0.012));
            // windscreen
            Gl.Rb(0.86, 0.26, 0.025, GLASS, v(0, 0.76, 0.3), v(-0.55, 0, 0), 0.01);
            S.Both(s => M.Tube(v(s * 0.43, 0.63, 0.22), v(s * 0.43, 0.88, 0.37), 0.022, CHROME, 5));
            M.Tube(v(-0.43, 0.88, 0.37), v(0.43, 0.88, 0.37), 0.022, CHROME, 5);
            // lights, pipes
            S.Both(s =>
            {
                M.Sp(0.1, CHROME, v(s * 0.33, 0.56, 0.95), v(1, 0.7, 1.2), 8, 5);
                Li.Sp(0.075, HEADLIGHT, v(s * 0.33, 0.59, 1.0), v(1, 0.8, 1.2), 8, 6);
                M.Tube(v(s * 0.3, 0.3, -1.1), v(s * 0.3, 0.3, -1.27), 0.055, CHROME, 8, false);
                M.Cz(0.04, 0.04, 0.02, 0x15151b, v(s * 0.3, 0.3, -1.275), 8);
                Li.Bx(0.2, 0.06, 0.03, TAIL, v(s * 0.34, 0.5, -1.205));
            });
            Column(S, L);
        }

        // ===============================================================================================
        static void Crab(PartSet S, Palette c, Layout L)
        {
            var B = S.B; var M = S.M; var Li = S.Li;
            Col pink = c.secondary, dark = c.accent;
            // tub + cowl
            B.Rb(1.08, 0.24, 1.9, c.primary, v(0, 0.41, 0.0), null, 0.1, 2);
            B.Rb(1.14, 0.1, 1.9, dark, v(0, 0.28, 0.0), null, 0.04);
            B.Rb(0.94, 0.32, 0.66, c.primary, v(0, 0.57, 0.64), v(0.05, 0, 0), 0.1, 2);
            // shell dome behind the driver + rim + spots
            B.Dome(1, c.primary, v(0, 0.52, -0.8), v(0.56, 0.55, 0.46), 12, 5);
            B.Add(Geo.Torus(1, 0.05, 4, 16), pink, v(0, 0.53, -0.8), v(PI / 2, 0, 0), v(0.56, 0.46, 1));
            double[][] spots = { new[] { 0, 0.95, 0.1 }, new[] { 0.55, 0.78, -0.3 }, new[] { -0.55, 0.78, -0.3 }, new[] { 0.3, 0.8, -0.7 }, new[] { -0.3, 0.8, -0.7 }, new[] { 0, 0.65, -0.85 } };
            foreach (var sp in spots)
            {
                Vector3 d = v(sp[0], sp[1], sp[2]).normalized;
                B.Sp(0.075, pink, v(d.x * 0.57, 0.52 + d.y * 0.56, -0.8 + d.z * 0.47), v(1, 0.6, 1), 5, 3);
            }
            // seat pad
            B.Rb(0.58, 0.46, 0.1, shade(pink, 0.8), v(0, 0.8, -0.3), v(-0.1, 0, 0), 0.04);
            // face: mouth + teeth + lamps
            B.Rb(0.62, 0.14, 0.05, dark, v(0, 0.5, 0.98), null, 0.02);
            for (int i = -2; i <= 2; i++) B.Bx(0.07, 0.07, 0.03, 0xffffff, v(i * 0.115, 0.5 + (Math.Abs(i) % 2 == 1 ? 0.04 : 0.0) - 0.01, 1.005));
            S.Both(s =>
            {
                M.Cz(0.09, 0.09, 0.04, CHROME, v(s * 0.4, 0.6, 0.975), 12);
                Li.Sp(0.07, HEADLIGHT, v(s * 0.4, 0.6, 0.99), v(1, 1, 0.5), 8, 6);
                // eye stalks
                B.Tube(v(s * 0.28, 0.66, 0.78), v(s * 0.3, 1.0, 0.8), 0.04, pink, 6);
                B.Sp(0.135, 0xffffff, v(s * 0.3, 1.05, 0.82), null, 9, 7);
                B.Sp(0.065, 0x1c1620, v(s * 0.3, 1.06, 0.93), null, 7, 5);
                B.Sp(0.02, 0xffffff, v(s * 0.285, 1.09, 0.985), null, 4, 3);
                // claws
                Vector3 shoulder = v(s * 0.34, 0.6, 0.7), elbow = v(s * 0.38, 0.62, 0.96);
                B.Tube(shoulder, elbow, 0.065, c.primary, 6, false);
                B.Sp(0.085, c.primary, elbow, null, 7, 5);
                var claw = Shapes.P2(-0.14, 0, 0.14, 0, 0.24, 0.14, 0.22, 0.28, 0.1, 0.42, 0.05, 0.3, 0.0, 0.2, -0.07, 0.3, -0.12, 0.4, -0.2, 0.34, -0.24, 0.14);
                B.Add(Shapes.TopExtrude(claw, 0.15, 0.025, 0), c.primary, v(s * 0.38, 0.62, 0.96), v(0, -s * 0.25, 0), V.sc(1.0));
                Func<double, double, Vector3> ty = (x, z) => v(s * 0.38 + (x * Math.Cos(-s * 0.25) + z * Math.Sin(-s * 0.25)), 0.62, 0.96 + (-x * Math.Sin(-s * 0.25) + z * Math.Cos(-s * 0.25)));
                B.Add(Geo.Cone(0.04, 0.1, 5), pink, ty(0.1, 0.46), v(PI / 2, -s * 0.25, 0));
                B.Add(Geo.Cone(0.04, 0.1, 5), pink, ty(-0.15, 0.4), v(PI / 2, -s * 0.25, 0));
                // little legs between the wheels
                foreach (double z in new[] { -0.18, 0.18 })
                {
                    Vector3 a = v(s * 0.54, 0.5, z), b = v(s * 0.8, 0.62, z), d = v(s * 0.92, 0.2, z + (z > 0 ? 0.04 : -0.04));
                    B.Tube(a, b, 0.04, c.primary, 6); B.Sp(0.05, c.primary, b, null, 5, 3);
                    B.Tube(b, d, 0.035, c.primary, 6); B.Sp(0.04, dark, d, null, 5, 3);
                }
                // exhaust
                M.Tube(v(s * 0.3, 0.42, -1.1), v(s * 0.3, 0.42, -1.3), 0.06, CHROME, 8, false);
                M.Cz(0.04, 0.04, 0.02, 0x15151b, v(s * 0.3, 0.42, -1.305), 8);
                Li.Bx(0.12, 0.06, 0.03, TAIL, v(s * 0.4, 0.62, -1.24));
            });
            B.Rb(1.0, 0.13, 0.2, dark, v(0, 0.33, 1.02), null, 0.05);
            Arc(S, c, L, null, new[] { 0.7, 2.6 }, 0.035, shade(c.primary, 0.85));
            Column(S, L);
        }

        // ===============================================================================================
        static void Truck(PartSet S, Palette c, Layout L)
        {
            var B = S.B; var M = S.M; var Li = S.Li; var Gl = S.Gl;
            Col tan = c.secondary, wood = c.accent, green = c.primary;
            Col seat = shade(tan, 0.55);
            // chassis rails, axles, shocks
            S.Both(s =>
            {
                M.Rb(0.13, 0.12, 2.4, STEEL, v(s * 0.34, 0.62, 0), null, 0.03);
                foreach (double z in new[] { L.zf, L.zr })
                {
                    M.Tube(v(s * 0.42, 0.48, z), v(s * 0.36, 0.78, z), 0.03, STEEL, 6);
                    M.Cy(0.065, 0.065, 0.22, mix(tan, 0xff7a1a, 0.4), v(s * 0.395, 0.62, z), v(0, 0, -s * 0.1), 8);
                }
            });
            foreach (double z in new[] { L.zf, L.zr }) M.Cx(0.055, 0.055, 1.0, STEEL, v(0, 0.46, z), 8);
            M.Cx(0.1, 0.1, 0.22, STEEL, v(0, 0.46, L.zf), 8);
            M.Cx(0.1, 0.1, 0.22, STEEL, v(0, 0.46, L.zr), 8);
            // cab floor, sides, dash, hood
            B.Rb(1.0, 0.14, 1.1, wood, v(0, 0.70, -0.02), null, 0.04);
            S.Both(s => B.Rb(0.12, 0.36, 0.95, green, v(s * 0.5, 0.93, -0.1), null, 0.05, 2));
            B.Rb(0.9, 0.36, 0.34, green, v(0, 0.95, 0.4), null, 0.08, 2);
            B.Rb(1.02, 0.32, 0.64, green, v(0, 0.92, 0.84), null, 0.1, 2);
            B.Rb(0.62, 0.1, 0.1, tan, v(0, 1.12, 0.45), v(0.2, 0, 0), 0.03);
            B.Rb(0.56, 0.12, 0.5, seat, v(0, 0.8, -0.1), null, 0.05);
            // tiki mask grille
            B.Rb(0.68, 0.46, 0.07, tan, v(0, 0.9, 1.15), null, 0.025);
            B.Rb(0.58, 0.07, 0.06, wood, v(0, 1.07, 1.19), null, 0.02);
            B.Rb(0.1, 0.22, 0.06, shade(tan, 0.7), v(0, 0.9, 1.19), null, 0.02);
            B.Rb(0.34, 0.09, 0.05, wood, v(0, 0.74, 1.19), null, 0.02);
            foreach (double x in new[] { -0.1, 0, 0.1 }) B.Bx(0.055, 0.055, 0.03, 0xffffff, v(x, 0.74, 1.215));
            S.Both(s =>
            {
                B.Rb(0.15, 0.12, 0.05, wood, v(s * 0.17, 0.97, 1.19), null, 0.02);
                Li.Bx(0.06, 0.06, 0.02, 0xffb703, v(s * 0.17, 0.97, 1.225));
                M.Cz(0.1, 0.1, 0.05, CHROME, v(s * 0.4, 1.0, 1.1), 12);
                Li.Sp(0.075, HEADLIGHT, v(s * 0.4, 1.0, 1.12), v(1, 1, 0.5), 8, 6);
            });
            B.Rb(0.96, 0.13, 0.15, wood, v(0, 0.66, 1.2), null, 0.04);
            // bed
            B.Rb(1.0, 0.1, 0.8, wood, v(0, 0.78, -0.88), null, 0.03);
            S.Both(s =>
            {
                B.Rb(0.1, 0.3, 0.8, green, v(s * 0.5, 0.96, -0.88), null, 0.04);
                // torches
                B.Tube(v(s * 0.47, 1.05, -1.26), v(s * 0.47, 1.55, -1.26), 0.028, wood, 5);
                Li.Add(Geo.Cone(0.06, 0.16, 6), 0xff9f1c, v(s * 0.47, 1.62, -1.26));
                Li.Add(Geo.Cone(0.035, 0.1, 5), 0xffe66d, v(s * 0.47, 1.6, -1.26));
                // roll bar + frame
                B.Tube(v(s * 0.47, 1.1, -0.5), v(s * 0.42, 1.72, -0.5), 0.04, tan, 6);
                B.Tube(v(s * 0.42, 1.72, -0.5), v(s * 0.4, 1.5, 0.3), 0.035, tan, 6);
                B.Tube(v(s * 0.47, 1.12, 0.36), v(s * 0.4, 1.5, 0.3), 0.035, tan, 6);
                B.Sp(0.05, tan, v(s * 0.42, 1.72, -0.5), null, 6, 4);
                // pipes
                M.Tube(v(s * 0.28, 0.62, -1.15), v(s * 0.28, 0.62, -1.36), 0.06, CHROME, 8, false);
                M.Cz(0.04, 0.04, 0.02, 0x15151b, v(s * 0.28, 0.62, -1.365), 8);
                Li.Bx(0.16, 0.07, 0.03, TAIL, v(s * 0.34, 0.95, -1.325));
            });
            B.Rb(1.0, 0.34, 0.09, green, v(0, 0.95, -1.28), null, 0.04);
            B.Rb(1.0, 0.4, 0.09, green, v(0, 1.0, -0.48), null, 0.04);
            B.Tube(v(-0.42, 1.72, -0.5), v(0.42, 1.72, -0.5), 0.04, tan, 6);
            B.Tube(v(-0.4, 1.5, 0.3), v(0.4, 1.5, 0.3), 0.035, tan, 6);
            // surfboard
            var board = Shapes.P2(0, 0.5, 0.1, 0.32, 0.15, 0.0, 0.12, -0.3, 0.0, -0.5, -0.12, -0.3, -0.15, 0.0, -0.1, 0.32);
            B.Add(Shapes.FrontExtrude(board, 0.05, 0.015, 1), tan, v(0.12, 1.3, -0.93), v(-0.28, 0, 0.0));
            B.Add(Shapes.FrontExtrude(Shapes.P2(-0.035, 0.45, 0.035, 0.45, 0.04, -0.4, -0.04, -0.4), 0.07, 0.01, 0), green, v(0.12, 1.3, -0.93), v(-0.28, 0, 0.0));
            // windscreen
            Gl.Rb(0.86, 0.34, 0.025, GLASS, v(0, 1.3, 0.34), v(-0.28, 0, 0), 0.01);
            Column(S, L);
        }

        // ===============================================================================================
        static void Rocket(PartSet S, Palette c, Layout L)
        {
            var B = S.B; var M = S.M; var Li = S.Li; var Gl = S.Gl;
            double hy = 0.60; Col pink = c.secondary, dark = c.accent;
            B.Add(Shapes.LatheZ(Shapes.P2(0.2, -1.0, 0.3, -0.92, 0.35, -0.7, 0.37, -0.3, 0.37, 0.3, 0.34, 0.6, 0.28, 0.85), 16), c.primary, v(0, hy, 0));
            B.Add(Shapes.LatheZ(Shapes.P2(0.28, 0.85, 0.22, 1.02, 0.13, 1.18, 0.0, 1.28), 16), pink, v(0, hy, 0));
            B.Add(Geo.Torus(0.364, 0.03, 4, 16), pink, v(0, hy, -0.55));
            B.Add(Geo.Torus(0.376, 0.03, 4, 16), pink, v(0, hy, -0.4));
            B.Add(Geo.Torus(0.352, 0.03, 4, 16), pink, v(0, hy, 0.6));
            // belly pod
            B.Rb(0.5, 0.14, 1.2, dark, v(0, 0.27, 0.0), null, 0.06);
            // cockpit collar + canopy
            B.Add(Shapes.Lathe(Shapes.P2(0.37, -0.04, 0.355, 0.17, 0.28, 0.17, 0.285, -0.04), 14), dark, v(0, 0.86, -0.1));
            M.Tor(0.325, 0.022, CHROME, v(0, 1.035, -0.1), v(PI / 2, 0, 0), 4, 14);
            Gl.Add(Geo.Sphere(1, 14, 8, 0, PI * 2, 0, PI / 2), GLASS, v(0, 1.02, -0.1), null, v(0.34, 0.66, 0.52));
            // V tail
            S.Both(s =>
            {
                B.Add(Shapes.SideExtrude(Shapes.P2(-0.25, 0, -0.9, 0.62, -1.18, 0.6, -1.1, 0), 0.05, 0.015, 0), pink, v(s * 0.1, hy + 0.2, 0), v(0, 0, -s * 0.55));
                // wings / canards over the wheels
                B.Add(Shapes.TopExtrude(Shapes.P2(0.25, -0.25, 0.95, -0.78, 0.95, -1.02, 0.25, -1.0), 0.05, 0.015, 0), pink, v(s * 0.0, 0.67, 0), null, v(s, 1, 1));
                B.Add(Shapes.TopExtrude(Shapes.P2(0.25, 0.55, 0.88, 0.78, 0.88, 0.95, 0.25, 0.95), 0.05, 0.015, 0), pink, v(s * 0.0, 0.67, 0), null, v(s, 1, 1));
                B.Rb(0.03, 0.14, 0.24, dark, v(s * 0.93, 0.72, -0.9), null, 0.012);
                // axle struts
                foreach (double z in new[] { L.zf, L.zr }) M.Tube(v(s * 0.26, 0.42, z), v(s * 0.58, 0.3, z), 0.045, STEEL, 6);
                Li.Sp(0.065, HEADLIGHT, v(s * 0.2, 0.62, 1.07), v(1, 1, 0.8), 8, 6);
            });
            // nozzle + glow
            M.Add(Shapes.LatheZ(Shapes.P2(0.34, -1.34, 0.25, -1.1, 0.2, -0.98, 0.15, -1.0, 0.2, -1.14, 0.30, -1.34, 0.34, -1.34), 14), CHROME, v(0, hy, 0));
            Li.Cz(0.19, 0.19, 0.02, 0xffa733, v(0, hy, -1.12), 12);
            // dash column
            Column(S, L);
            M.Cy(0.06, 0.06, 0.03, STEEL, v(0, 0.97, 0.43), v(0.5, 0, 0), 10);
        }

        // ===============================================================================================
        static void Rover(PartSet S, Palette c, Layout L)
        {
            var B = S.B; var M = S.M; var Li = S.Li; var Gl = S.Gl;
            Col yellow = c.secondary, dark = c.accent, white = c.primary;
            Col seat = shade(dark, 1.3);
            // body
            B.Rb(0.9, 0.26, 2.0, white, v(0, 0.58, 0.0), null, 0.1, 2);
            B.Rb(0.8, 0.1, 1.9, dark, v(0, 0.42, 0.0), null, 0.04);
            S.Both(s =>
            {
                B.Rb(0.1, 0.2, 1.1, white, v(s * 0.45, 0.8, -0.12), null, 0.04);
                B.Rb(0.02, 0.08, 1.7, yellow, v(s * 0.46, 0.56, 0.0), null, 0.008);
            });
            B.Rb(0.62, 0.1, 0.5, seat, v(0, 0.76, -0.15), null, 0.04);
            B.Rb(0.62, 0.55, 0.1, seat, v(0, 1.0, -0.47), v(-0.1, 0, 0), 0.04);
            B.Rb(0.8, 0.3, 0.42, white, v(0, 0.82, 0.52), null, 0.08, 2);
            B.Rb(0.82, 0.22, 0.6, white, v(0, 0.64, 1.02), v(0.14, 0, 0), 0.08, 2);
            B.Rb(0.9, 0.12, 0.12, yellow, v(0, 0.5, 1.27), null, 0.04);
            for (int i = -3; i <= 3; i++) B.Bx(0.055, 0.13, 0.02, dark, v(i * 0.12, 0.5, 1.337), v(0, 0, 0.5));
            // light bar
            B.Rb(0.64, 0.07, 0.07, dark, v(0, 0.86, 1.04), null, 0.02);
            S.Both(s =>
            {
                Li.Rb(0.16, 0.07, 0.04, HEADLIGHT, v(s * 0.2, 0.86, 1.09), null, 0.02);
                M.Cz(0.045, 0.045, 0.22, STEEL, v(s * 0.2, 0.76, 1.0), 6);
            });
            // equipment box, solar panel, dish
            B.Rb(0.8, 0.4, 0.55, white, v(0, 0.95, -0.85), null, 0.07, 2);
            B.Rb(0.82, 0.04, 0.57, yellow, v(0, 1.16, -0.85), null, 0.015);
            Li.Bx(0.08, 0.05, 0.02, 0x7dffd9, v(-0.25, 0.97, -0.575));
            Li.Bx(0.08, 0.05, 0.02, 0xffd60a, v(0.0, 0.97, -0.575));
            Li.Bx(0.08, 0.05, 0.02, 0xff4d6d, v(0.25, 0.97, -0.575));
            // solar panel (blue with grid)
            B.Rb(0.86, 0.035, 0.46, 0x1d3557, v(0, 1.28, -0.9), v(0.2, 0, 0), 0.012);
            for (int i = -1; i <= 1; i++) B.Bx(0.012, 0.014, 0.46, 0x8ecae6, v(i * 0.21, 1.3, -0.9), v(0.2, 0, 0));
            B.Bx(0.86, 0.014, 0.012, 0x8ecae6, v(0, 1.3, -0.9), v(0.2, 0, 0));
            M.Tube(v(0.3, 1.17, -0.9), v(0.3, 1.5, -0.74), 0.025, STEEL, 5);
            var dp = Shapes.P2(0.0, 0.0, 0.07, 0.008, 0.14, 0.032, 0.21, 0.072, 0.28, 0.128, 0.28, 0.152, 0.21, 0.096, 0.14, 0.056, 0.07, 0.032, 0.0, 0.026);
            M.Add(Shapes.Lathe(dp, 14), 0xf1f3f5, v(0.3, 1.5, -0.74), v(0.7, 0, 0.0));
            M.Tube(v(0.3, 1.52, -0.74), v(0.3, 1.68, -0.64), 0.012, STEEL, 4);
            M.Sp(0.025, 0xff4d6d, v(0.3, 1.69, -0.64), null, 5, 4);
            M.Tube(v(-0.33, 1.15, -0.95), v(-0.33, 1.8, -0.95), 0.012, STEEL, 4);
            M.Sp(0.03, yellow, v(-0.33, 1.8, -0.95), null, 5, 4);
            // suspension: rocker-bogie rails + legs
            S.Both(s =>
            {
                M.Tube(v(s * 0.5, 0.5, L.zf), v(s * 0.5, 0.5, L.zr), 0.04, STEEL, 6);
                foreach (double z in new[] { L.zf, 0, L.zr })
                {
                    M.Tube(v(s * 0.5, 0.5, z), v(s * 0.57, L.R, z), 0.045, STEEL, 6);
                    M.Cx(0.07, 0.07, 0.1, dark, v(s * 0.57, L.R, z), 8);
                }
                // thrusters
                M.Cz(0.1, 0.07, 0.2, STEEL, v(s * 0.25, 0.62, -1.08), 8);
                Li.Cz(0.06, 0.06, 0.02, 0xffa733, v(s * 0.25, 0.62, -1.18), 8);
            });
            // cage + windscreen
            Action<Vector3, Vector3> T = (a, b) => B.Tube(a, b, 0.036, yellow, 6);
            S.Both(s =>
            {
                Vector3 rt = v(s * 0.4, 1.55, -0.5), wt = v(s * 0.4, 1.4, 0.3);
                T(v(s * 0.46, 0.9, -0.5), rt); T(v(s * 0.46, 0.96, 0.4), wt); T(rt, wt);
                B.Sp(0.048, yellow, rt, null, 6, 4); B.Sp(0.048, yellow, wt, null, 6, 4);
            });
            T(v(-0.4, 1.55, -0.5), v(0.4, 1.55, -0.5)); T(v(-0.4, 1.4, 0.3), v(0.4, 1.4, 0.3));
            Gl.Rb(0.8, 0.46, 0.02, GLASS, v(0, 1.18, 0.38), v(-0.4, 0, 0), 0.008);
            Column(S, L);
        }
    }
}
