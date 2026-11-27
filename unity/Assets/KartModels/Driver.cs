// Procedural seated driver figures (port of src/kart/model/driver.js). Origin = hip (seat point), forward = +Z, built at
// unit scale in WEB space (+X = the driver's left; Parts.BuildMesh() mirrors to Unity). Two meshes: `torso` (body, arms,
// legs, shoulder props) and `head` (head + face + headgear, centred on the head so it can yaw). Characters are original.
using System;
using System.Collections.Generic;
using UnityEngine;
using static DriftwoodGP.KartModels.ColorOps;
using static DriftwoodGP.KartModels.V;

namespace DriftwoodGP.KartModels
{
    internal struct Look { public Col skin, outfit, helmet; public string hat; }

    internal static class Driver
    {
        public const double HEAD_Y = 0.68;   // head centre above the hip
        const double HR = 0.21;              // head radius
        static readonly double[] SHOULDER = { 0.26, 0.39, 0 };

        static readonly Col INK = 0x1c1620;
        static readonly Col WHITE = 0xffffff;
        static readonly Col GOLD = 0xe9c46a;
        const double PI = Math.PI;

        /// <summary>z of the head surface at (x, y) in head space (slightly squashed sphere).</summary>
        static double hz(double x, double y, double r = HR) => Math.Sqrt(Math.Max(r * r - x * x - y * y, 0.0004));

        static void Face(Parts H, Col skin, Col smile, double r = HR)
        {
            foreach (double s in new[] { 1.0, -1.0 })
            {
                double x = s * 0.075, y = 0.025;
                H.Sp(0.034, INK, v(x, y, hz(x, y, r) - 0.006), v(1, 1.35, 0.55), 6, 4);
                H.Sp(0.011, WHITE, v(x + s * 0.008, y + 0.014, hz(x, y, r) + 0.006), v(1, 1, 0.5), 4, 3);
                H.Sp(0.036, mix(skin, 0xff6b81, 0.4), v(s * 0.125, -0.045, hz(s * 0.125, -0.045, r) - 0.012), v(1, 0.8, 0.45), 5, 3);
            }
            H.Sp(0.032, shade(skin, 0.86), v(0, -0.018, hz(0, -0.018, r) + 0.004), v(1, 0.9, 0.9), 5, 3);
            H.Tor(0.05, 0.0105, smile, v(0, -0.04, hz(0, -0.075, r) - 0.004), v(0, 0, PI), 3, 6, PI);
        }

        static void TinyHead(Parts H, Col skin, double r = HR)
        {
            H.Sp(r, skin, v(0, 0, 0), v(1, 0.97, 1), 10, 7);
            foreach (double s in new[] { 1.0, -1.0 }) H.Sp(0.05, skin, v(s * (r - 0.01), -0.005, -0.005), v(0.55, 1, 0.8), 5, 3);
        }

        // ---- headgear ---------------------------------------------------------------------------------
        static void Cap(Parts H, Parts T, Look look)
        {
            Col hair = 0x2a1a12;
            H.Sp(0.15, hair, v(0, 0.09, -0.2), v(1, 1, 0.9), 8, 6);
            foreach (double s in new[] { 1.0, -1.0 }) H.Sp(0.1, hair, v(s * 0.17, 0.04, -0.14), null, 7, 5);
            H.Dome(0.236, look.helmet, v(0, 0.065, -0.005), v(1, 0.9, 1.02), 12, 5);
            H.Rb(0.3, 0.032, 0.21, look.helmet, v(0, 0.09, 0.24), v(0.2, 0, 0), 0.03);
            H.Rb(0.22, 0.034, 0.12, shade(look.helmet, 0.6), v(0, 0.088, 0.225), v(0.2, 0, 0), 0.015);
            H.Sp(0.03, look.outfit, v(0, 0.265, 0), null, 6, 4);
            H.Tor(0.236, 0.015, look.outfit, v(0, 0.12, 0), v(PI / 2, 0, 0), 3, 14, PI * 2, v(1, 1, 1));
        }

        static void Captain(Parts H, Parts T, Look look)
        {
            Col white = 0xf5f5f0;
            H.Cy(0.262, 0.222, 0.13, look.helmet, v(0, 0.215, 0), null, 12);
            H.Cy(0.224, 0.224, 0.045, 0x14213d, v(0, 0.14, 0), null, 12);
            H.Rb(0.32, 0.03, 0.18, 0x14213d, v(0, 0.125, 0.22), v(0.22, 0, 0), 0.03);
            H.Sp(0.04, GOLD, v(0, 0.215, 0.235), v(1, 1, 0.5), 6, 4);
            H.Sp(0.09, white, v(0, -0.15, 0.1), v(1.3, 0.95, 0.85), 8, 5);
            foreach (double s in new[] { 1.0, -1.0 })
            {
                H.Sp(0.07, white, v(s * 0.1, -0.1, 0.1), v(1, 1, 0.8), 6, 4);
                H.Sp(0.05, white, v(s * 0.04, -0.05, hz(0.04, -0.05) + 0.005), v(1.4, 0.7, 0.9), 6, 4);
                H.Sp(0.045, white, v(s * 0.078, 0.08, hz(0.078, 0.08) - 0.004), v(1.5, 0.55, 0.7), 6, 4);
                H.Sp(0.06, white, v(s * 0.2, 0.04, -0.03), v(0.7, 1, 1), 6, 4);
            }
            // gold buttons + epaulettes
            T.Sp(0.028, GOLD, v(-0.07, 0.35, 0.145), null, 6, 4);
            T.Sp(0.028, GOLD, v(0.07, 0.35, 0.145), null, 6, 4);
            T.Sp(0.028, GOLD, v(-0.07, 0.22, 0.152), null, 6, 4);
            T.Sp(0.028, GOLD, v(0.07, 0.22, 0.152), null, 6, 4);
            foreach (double s in new[] { 1.0, -1.0 }) T.Rb(0.14, 0.03, 0.12, GOLD, v(s * 0.26, 0.47, 0), v(0, 0, -s * 0.2), 0.012);
        }

        static void Visor(Parts H, Parts T, Look look)
        {
            Col hair = 0x3a2416;
            // messy hair
            H.Sp(0.205, hair, v(0, 0.07, -0.03), v(1, 0.8, 1.02), 10, 5);
            double[][] spikes = {
                new[] { 0, 0.2, 0.0, 0, 0 }, new[] { 0.1, 0.18, -0.04, 0.0, -0.4 }, new[] { -0.1, 0.18, -0.04, 0.0, 0.4 },
                new[] { 0.05, 0.17, -0.12, -0.5, -0.2 }, new[] { -0.06, 0.17, -0.12, -0.5, 0.25 }, new[] { 0.16, 0.1, -0.08, -0.2, -0.9 }, new[] { -0.16, 0.1, -0.08, -0.2, 0.9 } };
            foreach (var sp in spikes) H.Add(Geo.Cone(0.055, 0.16, 5), hair, v(sp[0], sp[1] + 0.04, sp[2]), v(sp[3], 0, sp[4]));
            H.Tor(0.205, 0.03, look.helmet, v(0, 0.105, -0.005), v(PI / 2, 0, 0), 4, 14);
            H.Rb(0.36, 0.028, 0.24, look.helmet, v(0, 0.115, 0.255), v(0.14, 0, 0), 0.03);
            H.Rb(0.3, 0.03, 0.18, lighten(look.helmet, 0.35), v(0, 0.1, 0.25), v(0.14, 0, 0), 0.012);
            // zinc on the nose
            H.Bx(0.07, 0.022, 0.01, WHITE, v(0, -0.005, hz(0, -0.005) + 0.03), v(0, 0, 0.0));
            // board-short drawstring + shell necklace
            T.Tor(0.15, 0.012, WHITE, v(0, 0.5, 0.0), v(PI / 2, 0, 0), 3, 10);
            T.Sp(0.03, GOLD, v(0, 0.4, 0.148), v(1, 1, 0.6), 6, 4);
        }

        static void Diving(Parts H, Parts T, Look look)
        {
            Col brass = mix(look.helmet, 0xe0a22e, 0.7);
            double R = 0.315, theta = 0.56;
            Geo shell = Geo.Sphere(R, 12, 9, 0, PI * 2, theta, PI - theta);
            shell.RotateX(PI / 2);   // pole -> +Z : circular opening facing forward
            H.Add(shell, brass, v(0, 0.01, 0));
            double zr = R * Math.Cos(theta), rr = R * Math.Sin(theta);
            H.Tor(rr, 0.034, 0xffe6a3, v(0, 0.01, zr), null, 4, 12);
            for (int i = 0; i < 6; i++)
            {
                double a = ((double)i / 6) * PI * 2 + 0.3;
                H.Sp(0.02, lighten(brass, 0.45), v(Math.Cos(a) * (rr + 0.01), 0.01 + Math.Sin(a) * (rr + 0.01), zr + 0.02), null, 4, 3);
            }
            H.Sp(0.05, lighten(brass, 0.25), v(0, R + 0.01, 0), v(1, 0.8, 1), 6, 4);
            foreach (double s in new[] { 1.0, -1.0 })
            {
                H.Cx(0.06, 0.06, 0.03, 0x24465c, v(s * (R + 0.002), 0.03, 0.02), 8);
                H.Tor(0.062, 0.012, lighten(brass, 0.25), v(s * (R + 0.006), 0.03, 0.02), v(0, PI / 2, 0), 3, 8);
            }
            // collar + air hose
            T.Cy(0.27, 0.3, 0.1, shade(brass, 0.85), v(0, 0.5, 0), null, 12);
            T.Tor(0.28, 0.028, 0xffe6a3, v(0, 0.55, 0), v(PI / 2, 0, 0), 3, 12);
            T.Tube(v(0.12, 0.55, -0.1), v(0.2, 0.75, -0.42), 0.035, shade(brass, 0.7), 6);
            T.Rb(0.12, 0.34, 0.012, shade(look.outfit, 0.5), v(0.1, 0.27, 0.152), v(0, 0, 0.5), 0.005);
            T.Rb(0.12, 0.34, 0.012, shade(look.outfit, 0.5), v(-0.1, 0.27, 0.152), v(0, 0, -0.5), 0.005);
        }

        static void Bun(Parts H, Parts T, Look look)
        {
            Col hair = 0xdfe3ea;
            H.Sp(0.228, hair, v(0, 0.03, -0.055), v(1, 1, 1), 12, 8);
            H.Sp(0.1, hair, v(0, 0.27, -0.07), null, 8, 6);
            H.Tor(0.055, 0.02, hair, v(0, 0.27, -0.07), v(PI / 2, 0, 0), 3, 8);
            H.Tor(0.215, 0.028, look.helmet, v(0, 0.105, -0.02), v(PI / 2 - 0.12, 0, 0), 4, 14);
            H.Sp(0.05, look.helmet, v(0.14, 0.17, 0.1), v(1, 0.8, 1), 6, 4);
            // round spectacles
            foreach (double s in new[] { 1.0, -1.0 }) H.Tor(0.05, 0.009, 0x5a3e2b, v(s * 0.078, 0.03, hz(s * 0.078, 0.03) + 0.012), null, 3, 10);
            H.Tube(v(-0.03, 0.04, hz(0, 0.04) + 0.014), v(0.03, 0.04, hz(0, 0.04) + 0.014), 0.008, 0x5a3e2b, 4);
            // pearl necklace + cardigan buttons
            T.Tor(0.13, 0.016, WHITE, v(0, 0.46, 0.015), v(PI / 2 - 0.35, 0, 0), 3, 12);
            T.Sp(0.022, WHITE, v(0, 0.27, 0.15), null, 5, 3);
            T.Sp(0.022, WHITE, v(0, 0.17, 0.15), null, 5, 3);
        }

        static void Fullface(Parts H, Parts T, Look look)
        {
            // closed racing helmet; a friendly face is printed on the visor
            Col shell = look.helmet;
            H.Sp(0.268, shell, v(0, 0.015, -0.01), v(1, 1, 1.03), 14, 10);
            H.Sp(0.15, shell, v(0, -0.1, 0.1), v(1.25, 0.8, 1.1), 8, 5);
            Geo visor = Geo.Sphere(0.275, 12, 6, PI / 2 - 0.95, 1.9, 1.05, 0.78);
            H.Add(visor, 0x15171f, v(0, 0.015, -0.01), null, v(1, 1, 1.03));
            Func<double, double, double> vz = (x, y) => Math.Sqrt(Math.Max(0.275 * 0.275 - x * x - (y - 0.015) * (y - 0.015), 0.001)) * 1.03 - 0.01;
            foreach (double s in new[] { 1.0, -1.0 }) H.Sp(0.032, 0xcaf0ff, v(s * 0.085, 0.03, vz(s * 0.085, 0.03) + 0.002), v(1, 1.2, 0.5), 6, 4);
            H.Tor(0.055, 0.011, 0xcaf0ff, v(0, -0.025, vz(0, -0.08) + 0.002), v(0, 0, PI), 3, 8, PI);
            // racing stripe, ear pods, chin vents
            H.Add(Geo.Torus(0.272, 0.02, 4, 14, PI), WHITE, v(0, 0.015, -0.01), v(0, PI / 2, 0));
            foreach (double s in new[] { 1.0, -1.0 })
            {
                H.Cx(0.07, 0.07, 0.04, shade(shell, 0.55), v(s * 0.268, 0, -0.01), 8);
                H.Bx(0.025, 0.012, 0.012, INK, v(s * 0.04, -0.17, 0.235));
            }
            H.Bx(0.1, 0.014, 0.012, INK, v(0, -0.2, 0.225));
            H.Rb(0.1, 0.05, 0.13, shade(shell, 0.7), v(0, 0.28, -0.12), v(-0.3, 0, 0), 0.02);   // rear spoiler lip
            // race-suit stripes
            T.Bx(0.07, 0.4, 0.012, WHITE, v(-0.13, 0.27, 0.152));
            T.Bx(0.07, 0.4, 0.012, WHITE, v(0.13, 0.27, 0.152));
            T.Cy(0.07, 0.085, 0.09, shade(shell, 0.75), v(0, 0.5, 0), null, 8);
        }

        static void Bandana(Parts H, Parts T, Look look)
        {
            Col hair = 0x1d1210;
            H.Sp(0.13, hair, v(0, 0.0, -0.17), v(1.2, 1.1, 1), 8, 6);
            foreach (double s in new[] { 1.0, -1.0 }) H.Sp(0.1, hair, v(s * 0.17, -0.02, -0.07), v(0.8, 1.1, 1), 7, 5);
            H.Sp(0.07, hair, v(0.0, -0.06, -0.29), null, 6, 4);
            H.Sp(0.06, hair, v(0.0, -0.14, -0.33), null, 6, 4);
            H.Dome(0.234, look.helmet, v(0, 0.055, -0.01), v(1, 0.95, 1.03), 12, 5, v(-0.12, 0, 0));
            H.Tor(0.222, 0.018, shade(look.helmet, 0.8), v(0, 0.1, -0.03), v(PI / 2 - 0.2, 0, 0), 3, 14);
            for (int i = 0; i < 5; i++)
            {
                double a = i * 1.25 + 0.5;
                H.Sp(0.016, 0xc1121f, v(Math.Cos(a) * 0.1, 0.2 + 0.03 * (i % 2), Math.Sin(a) * 0.1 - 0.02), null, 4, 3);
            }
            H.Sp(0.05, look.helmet, v(0, 0.07, -0.24), null, 6, 4);
            foreach (double s in new[] { 1.0, -1.0 }) H.Rb(0.05, 0.16, 0.018, look.helmet, v(s * 0.04, -0.02, -0.27), v(0.25, 0, s * 0.35), 0.008);
            H.Tor(0.04, 0.009, GOLD, v(0.205, -0.07, 0.0), v(0, PI / 2, 0), 3, 8);
            // parrot on the left shoulder (web +X = the driver's left; the mirror at mesh-build time keeps it on the left)
            double px = 0.3, py = 0.5, pz = -0.01;
            T.Sp(0.075, 0xe63946, v(px, py + 0.04, pz), v(0.9, 1.25, 0.9), 8, 6);
            T.Sp(0.055, 0xe63946, v(px, py + 0.13, pz + 0.025), null, 8, 6);
            T.Add(Geo.Cone(0.026, 0.07, 5), 0xffb703, v(px, py + 0.125, pz + 0.085), v(PI / 2, 0, 0));
            T.Sp(0.014, WHITE, v(px + 0.03, py + 0.15, pz + 0.05), null, 4, 3);
            T.Sp(0.007, INK, v(px + 0.037, py + 0.15, pz + 0.056), null, 3, 2);
            T.Sp(0.06, 0x219ebc, v(px + 0.062, py + 0.04, pz - 0.005), v(0.35, 1.2, 0.8), 6, 4);
            foreach (var (dx, col) in new[] { (-0.02, (Col)0x219ebc), (0.0, (Col)0xffb703), (0.02, (Col)0x2a9d8f) })
                T.Rb(0.022, 0.018, 0.17, col, v(px + dx, py - 0.04, pz - 0.14), v(-0.4, 0, 0), 0.008);
            // gold belt buckle + sash
            T.Sp(0.04, GOLD, v(0, 0.1, 0.155), v(1, 0.8, 0.5), 6, 4);
        }

        static void RobotHead(Parts H, Parts T, Look look)
        {
            Col metal = look.skin;
            H.Rb(0.4, 0.34, 0.36, metal, v(0, 0, 0), null, 0.07, 2);
            H.Rb(0.34, 0.14, 0.05, 0x1b2430, v(0, 0.035, 0.172), null, 0.03);
            foreach (double s in new[] { 1.0, -1.0 })
            {
                H.Rb(0.075, 0.075, 0.03, 0x7dffd9, v(s * 0.082, 0.037, 0.2), null, 0.015);
                H.Cx(0.065, 0.065, 0.05, shade(metal, 0.7), v(s * 0.215, 0, 0), 8);
                H.Cx(0.03, 0.03, 0.06, 0xffd60a, v(s * 0.235, 0, 0), 6);
            }
            for (int i = -1; i <= 1; i++) H.Rb(0.03, 0.045, 0.02, 0x1b2430, v(i * 0.055, -0.095, 0.178), null, 0.008);
            H.Rb(0.2, 0.03, 0.2, shade(metal, 0.8), v(0, 0.18, 0), null, 0.01);
            H.Tube(v(0, 0.19, 0), v(0.025, 0.36, -0.01), 0.014, shade(metal, 0.6), 5);
            H.Sp(0.05, 0xff4d6d, v(0.025, 0.38, -0.01), null, 7, 5);
            H.Cy(0.08, 0.09, 0.07, shade(metal, 0.55), v(0, -0.19, 0), null, 8);
            // torso extras: chest panel
            T.Rb(0.26, 0.2, 0.025, 0x1b2430, v(0, 0.3, 0.152), null, 0.02);
            T.Sp(0.03, 0x7dffd9, v(-0.07, 0.34, 0.168), v(1, 1, 0.5), 6, 4);
            T.Sp(0.03, 0xffd60a, v(0, 0.34, 0.168), v(1, 1, 0.5), 6, 4);
            T.Sp(0.03, 0xff4d6d, v(0.07, 0.34, 0.168), v(1, 1, 0.5), 6, 4);
            T.Bx(0.2, 0.025, 0.012, 0x7dffd9, v(0, 0.25, 0.168));
        }

        /// <summary>hands: hand centres in driver-local (hip) space, web space (l = driver's left).</summary>
        public static void Build(Look look0, Vector3 handL, Vector3 handR, string key, out Mesh torso, out Mesh head)
        {
            // the diver's suit is a darker canvas so the brass helmet reads on its own
            Look look = look0;
            if (look.hat == "diving") look.outfit = shade(look0.outfit, 0.45);
            var T = new Parts();
            var H = new Parts();
            bool robot = look.hat == "antenna";
            Col pants = robot ? shade(look.skin, 0.65) : shade(look.outfit, look.hat == "visor" ? 1.0 : 0.62);
            Col sleeve = look.outfit;
            Col forearm = robot ? shade(look.skin, 0.9) : (look.hat == "fullface" || look.hat == "diving" ? look.outfit : look.skin);
            Col shoe = look.hat == "cap" ? 0xf5f5f0 : 0x2f2a28;

            // body
            T.Bx(0.42, 0.16, 0.3, pants, v(0, 0.03, 0));
            T.Rb(0.44, 0.44, 0.3, look.outfit, v(0, 0.27, 0), null, 0.1, 2);
            T.Bx(0.455, 0.06, 0.315, robot ? (Col)0x1b2430 : look.helmet, v(0, 0.1, 0));
            if (!robot) T.Cy(0.07, 0.08, 0.1, look.skin, v(0, 0.5, 0), null, 6);
            else T.Cy(0.07, 0.08, 0.1, shade(look.skin, 0.55), v(0, 0.5, 0), null, 6);

            foreach (double s in new[] { 1.0, -1.0 })
            {
                Vector3 sh = v(s * SHOULDER[0], SHOULDER[1], 0);
                Vector3 hand = s > 0 ? handL : handR;
                Vector3 elbow = v((sh.x + hand.x) / 2 + s * 0.09, (sh.y + hand.y) / 2 - 0.12, (sh.z + hand.z) / 2 - 0.03);
                T.Sp(0.085, sleeve, sh, null, 6, 4);
                T.Tube(sh, elbow, 0.068, sleeve, 6, true);
                T.Sp(0.064, robot ? shade(look.skin, 0.7) : sleeve, elbow, null, 5, 3);
                T.Tube(elbow, hand, 0.058, forearm, 6, true);
                // legs
                Vector3 hip = v(s * 0.11, 0.03, 0.0), knee = v(s * 0.11, 0.05, 0.31), ankle = v(s * 0.11, -0.09, 0.38);
                T.Tube(hip, knee, 0.078, pants, 6, true);
                T.Sp(0.078, pants, knee, null, 5, 3);
                T.Tube(knee, ankle, 0.07, pants, 6, true);
                T.Sp(1, shoe, v(s * 0.11, -0.13, 0.44), v(0.075, 0.05, 0.115), 6, 4);
            }

            if (robot) RobotHead(H, T, look);
            else
            {
                if (look.hat != "fullface") { TinyHead(H, look.skin); Face(H, look.skin, look.hat == "bun" ? (Col)0xb23a48 : (Col)0x8a2b3a); }
                switch (look.hat)
                {
                    case "captain": Captain(H, T, look); break;
                    case "visor": Visor(H, T, look); break;
                    case "diving": Diving(H, T, look); break;
                    case "bun": Bun(H, T, look); break;
                    case "fullface": Fullface(H, T, look); break;
                    case "bandana": Bandana(H, T, look); break;
                    default: Cap(H, T, look); break;
                }
            }
            torso = T.BuildMesh(key + ":torso");
            head = H.BuildMesh(key + ":head");
        }
    }
}
