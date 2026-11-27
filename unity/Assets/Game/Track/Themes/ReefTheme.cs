// Theme `reef` - Wrecker's Reef (port of src/track/themes/reef.js): a pirate-wreck lagoon at golden hour. Turquoise water, coral, a giant beached shipwreck
// you drive over, a skull-mouthed treasure cave, rope bridges and shallow tidal flats.
// Driven by the track def: TrackDef.extra["features"] (ReefFeatures: ship / cave / sheets / bridge, metres along the lap) and terrain.extra["hills"].
//   ReefTheme.cs        theme data, terrain, prop builders, decorate        ReefThemeShip.cs  the wreck        ReefThemeCave.cs  skull cave, rope bridge, water sheets
// SPACE: prop builders are WEB space (Mesher.Web()); the set pieces (ship, cave, bridge) are built from the Track's frames in UNITY space with plain Mesher:
// code is the web code verbatim except that roll angles (rz) and yaw offsets that were authored in the web's right-handed frame flip sign (noted inline).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class ReefTheme
    {
        static double H1(double a, double b = 0) { double s = Math.Sin(a * 127.1 + b * 311.7) * 43758.5453; return s - Math.Floor(s); }
        static float F1(double a, double b = 0) { return (float)H1(a, b); }
        static double Rnd(double v) { return Math.Floor(v + 0.5); }      // JS Math.round
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static float YawOf(Frame fr) { return Mathf.Atan2(fr.f.x, fr.f.z); }
        static float PitchOf(Frame fr) { return Mathf.Asin(Mathf.Clamp(fr.f.y, -1f, 1f)); }
        static int Shade(int hex, float k) { return Kit.Shade(hex, k); }
        static int Mix(int a, int b, float t) { return Kit.Mix(a, b, t); }

        // ---------------------------------------------------------------- prop builders (web coordinates)
        static Vector3[] JitterIco(int detail, float amp, int seed)
        {
            var p = Prim.IcoRaw(1f, detail);
            for (int i = 0; i < p.Length; i++)
            {
                float k = 1f + (F1(Rnd(p[i].x * 50) + seed, Rnd(p[i].y * 50) + Rnd(p[i].z * 50)) - 0.5f) * amp;
                p[i] = p[i] * k;
            }
            return p;
        }

        static void StagBranch(Mesher m, int c1, int c2, float x, float y, float z, float dx, float dy, float dz, float len, float r, int depth)
        {
            float ex = x + dx * len, ey = y + dy * len, ez = z + dz * len;
            m.Tube(V(x, y, z), V(ex, ey, ez), r, r * 0.7f, 4, depth != 0 ? c1 : c2);
            if (depth > 0)
            {
                for (int i = 0; i < 2; i++)
                {
                    float a = (i != 0 ? 1f : -1f) * (0.6f + 0.3f * F1(ex + i, depth));
                    float nx = dx * Mathf.Cos(a) - dz * Mathf.Sin(a), nz = dx * Mathf.Sin(a) + dz * Mathf.Cos(a);
                    float ny = Mathf.Clamp(dy * 0.8f + 0.25f, 0.2f, 0.95f);
                    float l = Mathf.Sqrt(nx * nx + ny * ny + nz * nz);
                    StagBranch(m, c1, c2, ex, ey, ez, nx / l, ny / l, nz / l, len * 0.72f, r * 0.72f, depth - 1);
                }
            }
            else m.Cone(r * 1.1f, r * 2.2f, 4, c2, new Xf { x = ex, y = ey + r, z = ez });
        }
        static Mesher BuildCoralStag(int c1 = 0xff7a45, int c2 = 0xffb070)   // staghorn
        {
            var m = Mesher.Web();
            for (int k = 0; k < 3; k++) { float a = k * 2.1f + 0.3f; StagBranch(m, c1, c2, 0, 0, 0, Mathf.Cos(a) * 0.5f, 0.9f, Mathf.Sin(a) * 0.5f, 1.0f, 0.2f, 1); }
            return m;
        }
        static Mesher BuildCoralBrain(int c1 = 0xff6fa8, int c2 = 0xffb0cc)
        {
            var m = Mesher.Web();
            m.Add(JitterIco(1, 0.35f, 3), new Xf { x = 0, y = 0.3f, z = 0, sx = 1.4f, sy = 0.9f, sz = 1.3f }, (x, y, z) => y > 0.7f ? c2 : c1);
            m.Add(JitterIco(1, 0.35f, 8), new Xf { x = 1.4f, y = 0.1f, z = 0.5f, sx = 0.8f, sy = 0.55f, sz = 0.8f }, (x, y, z) => y > 0.3f ? c2 : c1);
            m.Add(JitterIco(0, 0.4f, 5), new Xf { x = -1.1f, y = 0.05f, z = -0.7f, sx = 0.65f, sy = 0.5f, sz = 0.65f }, c1);
            return m;
        }
        static Mesher BuildCoralFan()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 3; k++)
            {
                float a = k * 2.1f, cx = Mathf.Cos(a) * 0.5f, cz = Mathf.Sin(a) * 0.5f;
                m.Tube(V(cx, 0, cz), V(cx, 0.6f, cz), 0.1f, 0.08f, 5, 0x8c3a9a);
                for (int r = 0; r < 4; r++)
                {
                    float y0 = 0.6f + r * 0.38f, w = 0.9f - r * 0.14f + 0.2f; int c = r % 2 != 0 ? 0xc45ad0 : 0xa646b8;
                    Func<float, float, Vector3> p = (lx, ly) => V(cx + Mathf.Cos(a + 1.57f) * lx, ly, cz + Mathf.Sin(a + 1.57f) * lx);
                    m.Tri(p(-w, y0), p(w, y0), p(0, y0 + 0.55f), c); m.Tri(p(w, y0), p(-w, y0), p(0, y0 + 0.55f), c);
                }
            }
            return m;
        }
        static Mesher BuildCoralTubes()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 5; k++)
            {
                float a = k * 2.4f, d = 0.15f + (k % 3) * 0.35f, hgt = 0.9f + F1(k, 3) * 1.4f;
                float x = Mathf.Cos(a) * d, z = Mathf.Sin(a) * d;
                m.Cyl(0.2f, 0.26f, hgt, 5, k % 2 != 0 ? 0x35c9c2 : 0x2aa6c9, new Xf { x = x, y = hgt / 2, z = z });
                m.Cyl(0.13f, 0.19f, 0.12f, 5, 0xbff6ff, new Xf { x = x, y = hgt + 0.02f, z = z });
            }
            return m;
        }
        static Mesher BuildBarrel()
        {
            var m = Mesher.Web();
            m.Cyl(0.62f, 0.55f, 1.2f, 9, 0x8a5a30, new Xf { y = 0.6f });
            m.Cyl(0.66f, 0.66f, 0.1f, 9, 0x3a3a44, new Xf { y = 0.3f }); m.Cyl(0.66f, 0.66f, 0.1f, 9, 0x3a3a44, new Xf { y = 0.95f });
            m.Cyl(0.56f, 0.56f, 0.05f, 9, 0x6b4426, new Xf { y = 1.22f });
            return m;
        }
        static Mesher BuildCrates()
        {
            var m = Mesher.Web();
            m.Box(1.3f, 1.1f, 1.3f, 0xa0733f, new Xf { y = 0.55f, ry = 0.2f }); m.Box(1.34f, 0.14f, 1.34f, 0x6b4a2a, new Xf { y = 0.3f, ry = 0.2f }); m.Box(1.34f, 0.14f, 1.34f, 0x6b4a2a, new Xf { y = 0.84f, ry = 0.2f });
            m.Box(1.1f, 1.0f, 1.1f, 0xb98650, new Xf { x = 1.4f, y = 0.5f, z = 0.3f, ry = -0.3f });
            m.Box(0.95f, 0.9f, 0.95f, 0x8d6236, new Xf { x = 0.5f, y = 1.55f, z = 0.1f, ry = 0.7f });
            return m;
        }
        static Mesher BuildCannon()      // barrel points +z (faceTrack turns +z towards the road)
        {
            var m = Mesher.Web();
            m.Box(1.5f, 0.5f, 1.9f, 0x8a5a30, new Xf { y = 0.55f });
            foreach (int sx in new[] { -1, 1 }) m.Cyl(0.5f, 0.5f, 0.18f, 10, 0x5a3a20, new Xf { x = sx * 0.8f, y = 0.5f, rz = Mathf.PI / 2 });
            m.Tube(V(0, 0.95f, -0.7f), V(0, 1.15f, 1.25f), 0.36f, 0.3f, 9, 0x2b2b33);
            m.Cyl(0.4f, 0.4f, 0.12f, 9, 0x1b1b21, new Xf { x = 0, y = 1.08f, z = 1.28f, rx = Mathf.PI / 2 - 0.15f });
            m.Sphere(0.38f, 0x3a3a44, new Xf { y = 0.93f, z = -0.78f }, 7, 5);
            for (int i = 0; i < 4; i++) m.Sphere(0.22f, 0x25252c, new Xf { x = 1.7f + (i % 2) * 0.4f, y = 0.22f + (i > 1 ? 0.3f : 0f), z = -0.4f + (i % 2) * 0.1f }, 6, 4);
            return m;
        }
        static Mesher BuildAnchor()
        {
            var m = Mesher.Web(); int c = 0x3b4048, c2 = 0x555b64;
            m.Box(0.25f, 3.0f, 0.25f, c, new Xf { y = 1.6f, rz = 0.2f });
            m.Box(1.6f, 0.22f, 0.22f, c2, new Xf { x = -0.1f, y = 2.7f, rz = 0.2f });
            m.Cyl(0.38f, 0.38f, 0.12f, 8, c2, new Xf { x = -0.35f, y = 3.2f, rx = Mathf.PI / 2 });
            foreach (int s in new[] { -1, 1 }) { m.Tube(V(0.1f, 0.3f, 0), V(0.1f + s * 1.0f, 0.8f, 0), 0.14f, 0.12f, 5, c); m.Cone(0.3f, 0.55f, 4, c2, new Xf { x = 0.1f + s * 1.15f, y = 1.0f, z = 0, rz = -s * 0.9f }); }
            return m;
        }
        static Mesher BuildSkullRock()   // bone-white boulder with a grinning face (faceTrack: face looks +z)
        {
            var m = Mesher.Web();
            Func<float, float, float, int> bone = (x, y, z) => y > 1.3f ? 0xece3cb : 0xd6c9a8;
            m.Add(JitterIco(1, 0.18f, 11), new Xf { x = 0, y = 1.9f, z = 0, sx = 2.1f, sy = 1.9f, sz = 2.1f }, bone);
            m.Box(1.6f, 0.9f, 1.5f, 0xd6c9a8, new Xf { y = 0.55f, z = 0.4f });
            foreach (int s in new[] { -1, 1 })
            {
                m.Sphere(0.58f, 0x1a1512, new Xf { x = s * 0.85f, y = 2.15f, z = 1.65f }, 6, 5);
                for (int k = 0; k < 3; k++) m.Box(0.3f, 0.55f, 0.3f, 0xf3ecd8, new Xf { x = (k - 1) * 0.5f, y = 0.5f, z = 1.35f, ry = 0 });
            }
            m.Cone(0.32f, 0.6f, 3, 0x1a1512, new Xf { y = 1.45f, z = 1.85f, rx = Mathf.PI });
            return m;
        }
        static Mesher BuildPirateFlag()
        {
            var m = Mesher.Web();
            m.Tube(V(0, 0, 0), V(0, 8.5f, 0), 0.14f, 0.1f, 6, 0x5a3d26);
            const float W = 3.2f, Hh = 2.1f, y0 = 6.2f;
            Action<float, float, float, float, int> q = (x0, x1, y1, y2, col) =>
            {
                m.Quad(V(x0 + 0.1f, y1, 0), V(x1 + 0.1f, y1, 0), V(x0 + 0.1f, y2, 0), V(x1 + 0.1f, y2, 0), col, V(0, 0, 1));
                m.Quad(V(x0 + 0.1f, y1, 0.02f), V(x1 + 0.1f, y1, 0.02f), V(x0 + 0.1f, y2, 0.02f), V(x1 + 0.1f, y2, 0.02f), col, V(0, 0, -1));
            };
            q(0, W, y0, y0 + Hh, 0x15151c);
            q(0.95f, 2.25f, y0 + 0.75f, y0 + 1.7f, 0xf4f0e0);          // skull
            q(1.15f, 2.05f, y0 + 0.45f, y0 + 0.8f, 0xf4f0e0);
            q(1.2f, 1.5f, y0 + 1.1f, y0 + 1.4f, 0x15151c); q(1.7f, 2.0f, y0 + 1.1f, y0 + 1.4f, 0x15151c);
            m.Tube(V(0.7f, y0 + 0.2f, 0), V(2.5f, y0 + 0.6f, 0), 0.07f, 0.07f, 4, 0xf4f0e0);
            m.Tube(V(0.7f, y0 + 0.6f, 0), V(2.5f, y0 + 0.2f, 0), 0.07f, 0.07f, 4, 0xf4f0e0);
            return m;
        }
        static Mesher BuildWreckRibs()   // skeleton of a sunken ship poking out of the water
        {
            var m = Mesher.Web(); const float L = 15f;
            m.Box(0.5f, 0.5f, L, 0x4a3a2c, new Xf { y = -0.2f });
            for (int i = 0; i < 6; i++)
            {
                float z = -L / 2 + 1.2f + i * 2.5f;
                foreach (int s in new[] { -1, 1 })
                {
                    float top = 3.2f - (i == 2 ? 1.6f : 0f) - F1(i, s) * 1.4f;
                    var prev = V(s * 0.1f, -0.4f, z);
                    for (int k = 1; k <= 5; k++)
                    {
                        float t = k / 5f; var p = V(s * Mathf.Sin(t * 1.35f) * 3.2f, -0.4f + top * (1f - Mathf.Cos(t * 1.35f)) * 1.0f + t * 0.6f, z);
                        m.Tube(prev, p, 0.2f, 0.17f, 5, (k % 2) != 0 ? 0x5d4733 : 0x4d3a2b); prev = p;
                    }
                }
            }
            m.Tube(V(0, 0, L / 2), V(0.6f, 3.2f, L / 2 + 1.0f), 0.26f, 0.2f, 5, 0x4d3a2b);
            return m;
        }
        static Mesher BuildTentacle()
        {
            var m = Mesher.Web(); const int n = 9; var pts = new Vector3[n + 1];
            for (int i = 0; i <= n; i++) { float t = (float)i / n; pts[i] = V(Mathf.Sin(t * 3.2f) * 1.3f, t * 6.5f, Mathf.Sin(t * 2.0f) * 0.5f + t * t * 1.2f); }
            for (int i = 0; i < n; i++) m.Tube(pts[i], pts[i + 1], 0.55f * (1f - (float)i / (n + 1)) + 0.06f, 0.55f * (1f - (float)(i + 1) / (n + 1)) + 0.06f, 7, (i % 2) != 0 ? 0x7a3f8f : 0x8c4aa3);
            for (int i = 1; i < n; i++) m.Sphere(0.13f * (1f - (float)i / n) + 0.04f, 0xe8c9ee, new Xf { x = pts[i].x + 0.22f, y = pts[i].y, z = pts[i].z + 0.3f }, 5, 4);
            return m;
        }
        static Mesher BuildDriftLog()
        {
            var m = Mesher.Web();
            m.Tube(V(-2, 0.3f, 0), V(2.2f, 0.5f, 0.3f), 0.38f, 0.32f, 6, 0x9a8668);
            m.Tube(V(0, 0.4f, 0.1f), V(-0.6f, 1.0f, 1.1f), 0.14f, 0.1f, 5, 0x8a7658);
            return m;
        }
        static Mesher BuildTorchPost()
        {
            var m = Mesher.Web();
            m.Tube(V(0, 0, 0), V(0, 3.2f, 0), 0.12f, 0.1f, 5, 0x5a3d26);
            m.Cyl(0.3f, 0.2f, 0.4f, 6, 0x3a3a44, new Xf { y = 3.35f });
            m.Cone(0.3f, 0.8f, 6, 0xffb23a, new Xf { y = 3.9f }); m.Cone(0.16f, 0.6f, 5, 0xfff0a0, new Xf { y = 3.85f });
            return m;
        }

        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax };
            if (more != null) more(r); return r;
        }

        // ---------------------------------------------------------------- theme
        public static Theme Create()
        {
            var beach = BeachTheme.Create();             // palm / bush / rock / buoy / chevron are the beach builders
            var t = new Theme { id = "reef", name = "Wrecker's Reef" };
            t.sky = new SkyDef
            {
                top = 0x1f6fcf, mid = 0x5fb6ee, horizon = 0xffe6bd, bottom = 0xe8d4aa,
                sunDir = new Vector3(-0.62f, 0.36f, 0.56f), sunColor = 0xffc98a, sunSize = 0.9991f,
                clouds = new CloudDef { count = 20, minY = 110, maxY = 240, color = 0xfff1e0, shade = 0xb9b4cf },
            };
            t.fog = new FogDef { color = 0xe8e0c6, near = 150, far = 880 };
            t.light = new LightDef { sunColor = 0xffddb0, sunIntensity = 2.45f, hemiSky = 0xb4dcf6, hemiGround = 0xe9c88f, hemiIntensity = 1.6f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x5a5a66, 0x626070 }, line = 0xf6efd8, center = 0xf0c64a,
                kerb = new[] { 0xc23a2c, 0xf4ead0 }, wall = new[] { 0xb8905c, 0x9d7448 }, wallTop = 0x6b4a2e, wallHeight = 1.0f,
                shoulder = new[] { 0xecd49a, 0xe4ca8e }, skirt = 0xdcc58a, rampA = 0xe3a93c, rampB = 0xb8802d, rampSide = 0x6b4425,
            };
            t.road.styles["deck"] = new RoadStyle { deck = true, deckA = 0xb5844c, deckB = 0xa0703c, edge = 0x6a4527, rail = 0x94693f, railTop = 0xd6ae72, fascia = 0x4a2f1c };
            t.road.styles["rope"] = new RoadStyle { deck = true, deckA = 0xc29b60, deckB = 0xae8650, edge = 0x6a4e30, rail = 0xd9c590, railTop = 0xf0e0b0, fascia = 0x5a4126 };
            t.road.styles["shallow"] = new RoadStyle { asphalt = new[] { 0x7c8c88, 0x86948f }, line = 0xdfe9df, center = 0xe8d88a, kerb = new[] { 0xd9c08a, 0xefe0b4 }, wall = new[] { 0xe8d9b4, 0xd9c79c }, wallTop = 0xf6ecd0, shoulder = new[] { 0x9fb8a0, 0x95b09a }, skirt = 0x9fb8a0 };
            t.road.styles["cave"] = new RoadStyle { asphalt = new[] { 0xc8a070, 0xd2aa78 }, line = 0xfff0b8, center = 0xffd24a, kerb = new[] { 0xd9a520, 0xf5d060 }, glowKerb = new[] { 0xffd24a, 0xe0a020 }, wall = new[] { 0x9a8064, 0x8a7258 }, wallTop = 0xb09270, shoulder = new[] { 0xa88c62, 0x9c8258 }, skirt = 0x9c8258 };

            Color dry0 = Hex.Linear(0xeedca6), dry1 = Hex.Linear(0x1f8fa8), pink = Hex.Linear(0xd88aa0), hill0 = Hex.Linear(0xb08a62), hill1 = Hex.Linear(0xd8bf94), green0 = Hex.Linear(0x7ea04a);
            Color sand0 = Hex.Linear(0xf5e2ae), sand1 = Hex.Linear(0xd8bb82), grass = Hex.Linear(0x9acb5a);
            t.terrain = new TerrainTheme
            {
                cell = 5, pad = 120,
                height = (x, z, env) =>
                {
                    float sd = env.Sdf(x, z); double wx = -x; double h;
                    if (sd < 0f)
                    {
                        h = Math.Max(-9.0, -0.3 + sd * 0.07);
                        double mound = Math.Max(0.0, env.Fbm(wx * 0.045 + 5, z * 0.045 - 3, 3) - 0.56) * 14;       // coral heads / sand bars in the lagoon
                        h += mound * MathX.Smoothstep(0.0, -6.0, sd) * MathX.Smoothstep(-90.0, -14.0, sd);
                        h = Math.Min(h, 0.35);
                    }
                    else
                    {
                        double rise = Math.Min(sd, 22f) * 0.03, inland = MathX.Smoothstep(14.0, 70.0, sd);
                        h = 0.05 + rise + inland * (0.8 + (env.Fbm(wx * 0.012 + 3, z * 0.012 - 5, 4) - 0.42) * 5.5 * env.duneScale);
                    }
                    var hills = TrackExtra.Get<List<HillDef>>(env.def.extra, "hills");
                    if (hills != null)
                        foreach (var H in hills)
                        {
                            double dx = wx - H.cx, dz = z - H.cz, d = Math.Sqrt(dx * dx + dz * dz) / H.r;
                            if (d < 1.6) h += H.h * Math.Pow(Math.Max(0, 1 - d * d / 2.56), 1.5) * (0.85 + 0.3 * env.Fbm(wx * 0.05, z * 0.05, 3));
                        }
                    return (float)h;
                },
                color = (x, h, z, env) =>
                {
                    float sd = env.Sdf(x, z); double wx = -x;
                    float jit = (float)(env.Noise(wx * 0.9, z * 0.9) - 0.5) * 0.05f; Color c;
                    if (h < -0.08f)
                    {
                        c = ColorOps.Lerp(dry0, dry1, Mathf.Clamp01(-h / 4f));
                        float rf = (float)MathX.Smoothstep(0.55, 0.7, env.Fbm(wx * 0.06 + 9, z * 0.06 + 2, 2)) * (1f - Mathf.Clamp01(-h / 6f));
                        c = ColorOps.Lerp(c, pink, rf * 0.45f);
                    }
                    else if (h > 5f)
                    {
                        c = ColorOps.Lerp(hill0, hill1, Mathf.Clamp01((h - 5f) / 18f));
                        c = ColorOps.Lerp(c, green0, (float)MathX.Smoothstep(0.5, 0.7, env.Fbm(wx * 0.03, z * 0.03 + 8, 2)) * MathX.Smoothstep(12f, 6f, h) * 0.8f);
                    }
                    else
                    {
                        c = ColorOps.Lerp(sand0, sand1, 1f - MathX.Smoothstep(0f, 9f, sd));
                        float g = (float)MathX.Smoothstep(0.5, 0.63, env.Fbm(wx * 0.017 + 11, z * 0.017, 3)) * MathX.Smoothstep(34f, 74f, sd);
                        c = ColorOps.Lerp(c, grass, g);
                        if (h > 2.5f) c = ColorOps.Lerp(c, hill0, MathX.Smoothstep(2.5f, 6f, h) * 0.8f);
                    }
                    return ColorOps.OffsetHSL(c, 0f, 0f, jit);
                },
            };
            t.water = new WaterDef { level = 0f, shallow = 0x55f2da, deep = 0x0a73b8, foam = 0xffffff };

            t.props.Add(Rule("palm", 9, 3.5f, 55, 0.85f, 1.4f, r => { r.minH = 0.5f; r.maxH = 4.5f; r.minSd = 4; r.tilt = 0.1f; r.gap = 5; r.clear = 3.5f; r.sink = -0.2f; }));
            t.props.Add(Rule("bush", 5, 2.5f, 35, 0.8f, 1.4f, r => { r.minH = 0.5f; r.maxH = 4; r.minSd = 8; r.gap = 3; r.clear = 2.5f; r.sink = -0.1f; }));
            t.props.Add(Rule("rock", 2.2f, 3, 55, 0.8f, 2.0f, r => { r.minH = 0.3f; r.gap = 6; r.clear = 3; r.sink = -0.2f; }));
            foreach (var kind in new[] { "coralStag:7", "coralBrain:8", "coralFan:6", "coralTubes:5" })
            {
                var kv = kind.Split(':'); float per = float.Parse(kv[1]);
                float s0 = kv[0] == "coralStag" || kv[0] == "coralBrain" ? 0.9f : 0.9f, s1 = kv[0] == "coralBrain" ? 1.7f : kv[0] == "coralStag" ? 1.6f : 1.5f;
                t.props.Add(Rule(kv[0], per, 2.5f, 70, s0, s1, r => { r.minH = -3.2f; r.maxH = -0.25f; r.gap = 3; r.clear = 2.2f; r.sink = 0; r.bias = 1.1f; }));
            }
            t.props.Add(Rule("barrel", 1.2f, 3, 22, 0.9f, 1.2f, r => { r.minH = 0.4f; r.maxH = 3.5f; r.gap = 6; r.clear = 3; r.sink = -0.05f; }));
            t.props.Add(Rule("crates", 0.9f, 3, 24, 0.9f, 1.2f, r => { r.minH = 0.4f; r.maxH = 3.5f; r.gap = 8; r.clear = 3; r.sink = -0.05f; }));
            t.props.Add(Rule("cannon", 1.7f, 2.5f, 14, 1.0f, 1.25f, r => { r.minH = 0.4f; r.maxH = 4; r.faceTrack = true; r.gap = 9; r.clear = 2.6f; r.sink = -0.05f; }));
            t.props.Add(Rule("anchor", 0.5f, 4, 30, 1.0f, 1.5f, r => { r.minH = 0.4f; r.maxH = 4; r.gap = 14; r.clear = 3; r.sink = -0.1f; }));
            t.props.Add(Rule("skullRock", 0.55f, 6, 38, 1.2f, 1.9f, r => { r.minH = 0.4f; r.maxH = 4; r.faceTrack = true; r.gap = 20; r.clear = 5; r.sink = -0.2f; }));
            t.props.Add(Rule("flag", 0.45f, 3, 12, 0.55f, 0.75f, r => { r.minH = 0.4f; r.maxH = 4; r.gap = 30; r.clear = 3; r.sink = -0.1f; }));
            t.props.Add(Rule("wreckRibs", 0.55f, 18, 120, 1.0f, 1.8f, r => { r.maxH = -1.0f; r.minH = -4.5f; r.gap = 30; r.clear = 10; r.fixedY = 0.05f; r.sides = "right"; }));
            t.props.Add(Rule("tentacle", 0.4f, 14, 100, 1.0f, 1.7f, r => { r.maxH = -1.2f; r.minH = -5; r.gap = 40; r.clear = 8; r.fixedY = -0.4f; }));
            t.props.Add(Rule("log", 0.9f, 3, 14, 0.9f, 1.4f, r => { r.minH = 0.4f; r.maxH = 2.5f; r.gap = 8; r.clear = 2.5f; r.sink = -0.1f; }));
            t.props.Add(Rule("torch", 1.0f, 1.6f, 4, 1, 1, r => { r.minH = 0.4f; r.maxH = 3.5f; r.gap = 22; r.clear = 1.2f; r.sink = -0.05f; }));
            t.props.Add(Rule("buoy", 1.6f, 14, 120, 0.9f, 1.4f, r => { r.maxH = -1.6f; r.minH = -5; r.gap = 10; r.clear = 6; r.fixedY = 0.05f; }));

            t.builders["palm"] = new PropBuilder { make = beach.builders["palm"].make, doubleSided = true };
            t.builders["bush"] = beach.builders["bush"]; t.builders["rock"] = beach.builders["rock"]; t.builders["buoy"] = beach.builders["buoy"]; t.builders["chevron"] = beach.builders["chevron"];
            t.builders["coralStag"] = new PropBuilder { make = () => BuildCoralStag(), cast = false };
            t.builders["coralBrain"] = new PropBuilder { make = () => BuildCoralBrain(), cast = false };
            t.builders["coralFan"] = new PropBuilder { make = BuildCoralFan, cast = false };
            t.builders["coralTubes"] = new PropBuilder { make = BuildCoralTubes, cast = false };
            t.builders["barrel"] = new PropBuilder { make = BuildBarrel }; t.builders["crates"] = new PropBuilder { make = BuildCrates };
            t.builders["cannon"] = new PropBuilder { make = BuildCannon }; t.builders["anchor"] = new PropBuilder { make = BuildAnchor };
            t.builders["skullRock"] = new PropBuilder { make = BuildSkullRock }; t.builders["flag"] = new PropBuilder { make = BuildPirateFlag, doubleSided = true };
            t.builders["wreckRibs"] = new PropBuilder { make = BuildWreckRibs, cast = false }; t.builders["tentacle"] = new PropBuilder { make = BuildTentacle, cast = false };
            t.builders["log"] = new PropBuilder { make = BuildDriftLog }; t.builders["torch"] = new PropBuilder { make = BuildTorchPost };
            t.decorate = Decorate;
            return t;
        }

        static void Decorate(DecorateContext ctx)
        {
            var group = ctx.group; var track = ctx.track; var F = TrackExtra.Get<ReefFeatures>(track.def.extra, "features");
            var lit = new Mesher(); var soft = new Mesher(); var unlit = new Mesher();
            if (F != null)
            {
                if (F.ship != null) BuildShip(track, F.ship, lit, soft);
                if (F.cave != null) BuildCave(track, F.cave, lit, unlit);
                if (F.bridge != null) BuildBridge(track, F.bridge, lit);
            }
            Action<Mesher, Material, string, bool> add = (m, mat, name, cast) =>
            {
                var mesh = m.Build(name); if (mesh == null) return; Kit.Own(group, mesh);
                MeshChunker.Make(name, group, mesh, mat, cast, false);
            };
            add(lit, DWMaterials.Lit(true, false), "reef_lit", true);
            add(soft, DWMaterials.Lit(true, false), "reef_soft", false);
            add(unlit, DWMaterials.Unlit(null, true, true, 0f, 0f, "unlitreef"), "reef_unlit", false);
            // shallow-water sheets over the road (ripples + sparkle)
            if (F != null && F.sheets != null)
            {
                var ripple = Kit.RippleMaterial(group, 0x74f0e6, 0x1aa6c8, 0.32f);
                foreach (var sh in F.sheets)
                {
                    var mesh = SheetGeometry(track, sh.from, sh.to); Kit.Own(group, mesh);
                    MeshUtil.Make("shallow_sheet", group, mesh, ripple, false, false);
                }
            }
            // glitter motes over the lagoon (sun sparkle / sea spray)
            var amb = Kit.Ambient(group, new AmbientOpts { count = 220, box = new Vector3(90, 14, 90), vel = new Vector3(-0.6f, 0.35f, 0.3f), sway = 1.2f, size = 0.22f, colorA = 0xfff4d0, colorB = 0xcff8ff, alpha = 0.55f, additive = true, seed = 8 }, "glitter");
            ctx.updaters.Add(amb.Update);
        }
    }
}
