// The `beach` theme (port of the beach section of src/track/themes.js): Sunny Shore - palms, huts, umbrellas, sandcastles, lifeguard towers,
// rocks, buoys and a lighthouse. Prop builders are copied from the web code and build a Mesher.Web() (web coordinates, mirrored on output).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static class BeachTheme
    {
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        // ---------------------------------------------------------------- prop builders (web coordinates)
        static void Leaf(Mesher m, Vector3 o, float ang, float len, float rise, float droop, float w, int col)
        {
            float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang); const int S = 5;
            Func<float, float, float, Vector3> P = (lx, ly, lz) => new Vector3(o.x + lx * ca + lz * sa, o.y + ly, o.z - lx * sa + lz * ca);
            var rows = new Vector3[S + 1][];
            for (int j = 0; j <= S; j++)
            {
                float t = (float)j / S, x = len * t, y = rise * t - droop * t * t;
                float hw = w * Mathf.Sin(Mathf.PI * Mathf.Min(1f, t * 0.92f + 0.07f));
                rows[j] = new[] { P(x, y - hw * 0.28f, hw), P(x, y, 0), P(x, y - hw * 0.28f, -hw) };
            }
            for (int j = 0; j < S; j++)
            {
                var a = rows[j]; var b = rows[j + 1];
                m.Tri(a[0], a[1], b[1], col); m.Tri(a[0], b[1], b[0], col);
                m.Tri(a[1], a[2], b[2], col); m.Tri(a[1], b[2], b[1], col);
            }
        }

        static Mesher BuildPalm()
        {
            var m = Mesher.Web();
            const int segs = 6; const float H = 7.0f, bend = 1.4f;
            var pts = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++) { float t = (float)i / segs; pts[i] = V(bend * t * t, H * t, 0); }
            for (int i = 0; i < segs; i++) m.Tube(pts[i], pts[i + 1], 0.34f - i * 0.03f, 0.34f - (i + 1) * 0.03f, 5, (i & 1) != 0 ? 0x8a5a2e : 0xa0703c);
            var top = pts[segs];
            int[] greens = { 0x3e9c45, 0x2f8a3c, 0x57b24b };
            const int N = 8;
            for (int k = 0; k < N; k++)
            {
                float a = ((float)k / N) * Mathf.PI * 2f + (k % 2) * 0.15f;
                float droop = 1.9f + (k % 3) * 0.5f;
                Leaf(m, V(top.x, top.y + 0.15f, top.z), a, 3.7f, 1.0f + (k % 2) * 0.5f, droop, 0.62f, greens[k % 3]);
            }
            for (int k = 0; k < 2; k++)
            {
                float a = k * 3.1f;
                m.Sphere(0.24f, 0x5b3a1e, Xf.At(top.x + Mathf.Cos(a) * 0.35f, top.y - 0.25f, top.z + Mathf.Sin(a) * 0.35f), 5, 4);
            }
            return m;
        }

        static Vector3[] JitterIco(int detail, float amp, int seed) { return Prim.Jitter(Prim.IcoRaw(1f, detail), amp, seed); }

        static Mesher BuildRock()
        {
            var m = Mesher.Web();
            Func<int, int, Func<float, float, float, int>> shade = (b, hi) => (x, y, z) => y > 0.35f ? hi : b;
            m.Add(JitterIco(1, 0.5f, 1), new Xf { x = 0, y = 0.55f, z = 0, sx = 1.7f, sy = 1.1f, sz = 1.4f, ry = 0.4f }, shade(0x8d8780, 0xb2aca2));
            m.Add(JitterIco(1, 0.5f, 5), new Xf { x = 1.5f, y = 0.3f, z = 0.6f, sx = 0.9f, sy = 0.7f, sz = 0.9f, ry = 1.1f }, shade(0x7f7a74, 0xa49e95));
            m.Add(JitterIco(0, 0.5f, 9), new Xf { x = -1.2f, y = 0.25f, z = -0.8f, sx = 0.7f, sy = 0.55f, sz = 0.7f }, shade(0x938d86, 0xb8b2a8));
            return m;
        }

        static Mesher BuildBush()
        {
            var m = Mesher.Web();
            m.Add(JitterIco(1, 0.35f, 3), new Xf { x = 0, y = 0.5f, z = 0, sx = 1.3f, sy = 0.85f, sz = 1.2f }, (x, y, z) => y > 0.7f ? 0x62b84e : 0x3f9440);
            m.Add(JitterIco(0, 0.3f, 7), new Xf { x = 1.0f, y = 0.35f, z = 0.3f, sx = 0.8f, sy = 0.6f, sz = 0.8f }, (x, y, z) => y > 0.5f ? 0x74c75a : 0x4aa044);
            m.Add(JitterIco(0, 0.3f, 2), new Xf { x = -0.8f, y = 0.3f, z = -0.4f, sx = 0.7f, sy = 0.55f, sz = 0.7f }, 0x4aa044);
            return m;
        }

        static Mesher BuildHut()
        {
            var m = Mesher.Web();
            int wood = 0xb98650, wall = 0xefd49b, thatch = 0xc9a23a, thatchD = 0xa9801f;
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) m.Tube(V(sx * 1.8f, -0.1f, sz * 1.8f), V(sx * 1.8f, 1.1f, sz * 1.8f), 0.17f, 0.17f, 6, wood);
            m.Box(4.4f, 0.25f, 4.4f, wood, new Xf { y = 1.1f });
            m.Box(3.5f, 1.9f, 3.5f, wall, new Xf { y = 2.15f });
            m.Box(0.9f, 1.4f, 0.1f, 0x5a3a22, new Xf { x = 0, y = 1.95f, z = 1.78f });
            m.Box(0.8f, 0.7f, 0.1f, 0x35b6c9, new Xf { x = 1.05f, y = 2.5f, z = 1.78f });
            m.Box(0.8f, 0.7f, 0.1f, 0x35b6c9, new Xf { x = -1.05f, y = 2.5f, z = 1.78f });
            m.Cone(3.8f, 2.4f, 4, thatch, new Xf { y = 4.3f, ry = Mathf.PI / 4 });
            m.Cone(3.9f, 0.7f, 4, thatchD, new Xf { y = 3.4f, ry = Mathf.PI / 4 });
            m.Sphere(0.28f, thatchD, new Xf { y = 5.55f });
            // steps + surfboard
            m.Box(1.3f, 0.2f, 0.7f, wood, new Xf { x = 0, y = 0.5f, z = 2.7f });
            m.Box(0.55f, 2.4f, 0.1f, 0x16b8d9, new Xf { x = 2.35f, y = 1.9f, z = 1.2f, rz = -0.14f, rx = 0.0f });
            m.Box(0.57f, 0.4f, 0.12f, 0xffd60a, new Xf { x = 2.38f, y = 2.2f, z = 1.2f, rz = -0.14f });
            return m;
        }

        static Mesher BuildUmbrella()
        {
            var m = Mesher.Web();
            m.Tube(V(0, 0, 0), V(0.12f, 2.5f, 0), 0.05f, 0.05f, 5, 0xe9e2d0);
            var apex = V(0.12f, 2.95f, 0); const float R = 1.9f; const int N = 8;
            for (int k = 0; k < N; k++)
            {
                float a0 = ((float)k / N) * Mathf.PI * 2f, a1 = ((float)(k + 1) / N) * Mathf.PI * 2f;
                var p0 = V(0.12f + Mathf.Cos(a0) * R, 2.35f, Mathf.Sin(a0) * R); var p1 = V(0.12f + Mathf.Cos(a1) * R, 2.35f, Mathf.Sin(a1) * R);
                int col = (k & 1) != 0 ? 0xffffff : 0xff5a4f;
                m.Tri(apex, p1, p0, col);
                m.Tri(V(0.12f, 2.4f, 0), p0, p1, 0xd8d0c0);
            }
            m.Box(1.0f, 0.05f, 2.1f, 0x2ec4b6, new Xf { x = 1.9f, y = 0.04f, z = 0.4f, ry = 0.4f });
            m.Box(1.0f, 0.052f, 0.5f, 0xffffff, new Xf { x = 1.9f, y = 0.045f, z = 0.4f, ry = 0.4f });
            return m;
        }

        static Mesher BuildBuoy()
        {
            var m = Mesher.Web();
            m.Cyl(0.55f, 0.7f, 0.6f, 8, 0xe63946, new Xf { y = 0.15f });
            m.Cyl(0.5f, 0.55f, 0.45f, 8, 0xffffff, new Xf { y = 0.68f });
            m.Cyl(0.4f, 0.5f, 0.4f, 8, 0xe63946, new Xf { y = 1.1f });
            m.Tube(V(0, 1.2f, 0), V(0, 2.1f, 0), 0.07f, 0.05f, 5, 0x33333d);
            m.Sphere(0.2f, 0xffe066, new Xf { y = 2.25f }, 6, 5);
            return m;
        }

        static Mesher BuildTower()   // lifeguard tower
        {
            var m = Mesher.Web();
            int wood = 0xf4efe2, red = 0xe63946;
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) m.Tube(V(sx * 1.0f, 0, sz * 1.0f), V(sx * 0.8f, 2.6f, sz * 0.8f), 0.13f, 0.11f, 5, 0xb98650);
            m.Box(2.4f, 0.2f, 2.4f, 0xb98650, new Xf { y = 2.6f });
            m.Box(2.0f, 1.4f, 2.0f, wood, new Xf { y = 3.4f });
            m.Box(2.2f, 0.15f, 2.2f, red, new Xf { y = 4.15f });
            m.Cone(1.9f, 0.9f, 4, red, new Xf { y = 4.7f, ry = Mathf.PI / 4 });
            m.Box(0.9f, 0.7f, 0.08f, 0x35b6c9, new Xf { y = 3.5f, z = 1.02f });
            m.Tube(V(1.3f, 2.7f, 1.2f), V(1.3f, 5.1f, 1.2f), 0.04f, 0.04f, 4, 0x333333);
            m.Box(0.8f, 0.5f, 0.04f, 0xffd60a, new Xf { x = 1.7f, y = 4.85f, z = 1.2f });
            m.Box(2.2f, 0.15f, 1.5f, 0xb98650, new Xf { y = 1.0f, z = 1.8f, rx = -0.55f });
            return m;
        }

        static Mesher BuildSandcastle()
        {
            var m = Mesher.Web();
            int s1 = 0xe9cf8e, s2 = 0xd9bd78;
            m.Cyl(1.9f, 2.2f, 1.6f, 8, s1, new Xf { y = 0.8f });
            for (int k = 0; k < 6; k++) { float a = ((float)k / 6) * Mathf.PI * 2f; m.Box(0.5f, 0.45f, 0.5f, s2, new Xf { x = Mathf.Cos(a) * 1.55f, y = 1.85f, z = Mathf.Sin(a) * 1.55f, ry = -a }); }
            foreach (var xz in new[] { new Vector2(-2.4f, 0.4f), new Vector2(2.4f, -0.3f) }) { m.Cyl(0.7f, 0.85f, 2.1f, 7, s2, new Xf { x = xz.x, y = 1.05f, z = xz.y }); m.Cone(0.9f, 0.9f, 7, 0xff5a4f, new Xf { x = xz.x, y = 2.5f, z = xz.y }); }
            m.Cone(1.2f, 1.6f, 8, s1, new Xf { y = 2.4f });
            m.Tube(V(0, 3.0f, 0), V(0, 4.0f, 0), 0.04f, 0.03f, 4, 0x5b3a1e);
            m.Box(0.6f, 0.35f, 0.03f, 0xffd60a, new Xf { x = 0.3f, y = 3.85f, z = 0 });
            return m;
        }

        static Mesher BuildLighthouse()
        {
            var m = Mesher.Web();
            const int bands = 6; const float H = 26f;
            for (int i = 0; i < bands; i++)
            {
                float t0 = (float)i / bands, t1 = (float)(i + 1) / bands;
                m.Cyl(3.4f - 1.5f * t1, 3.4f - 1.5f * t0, H / bands, 10, (i & 1) != 0 ? 0xffffff : 0xe63946, new Xf { y = (t0 + 0.5f / bands) * H });
            }
            m.Cyl(2.5f, 2.2f, 0.6f, 10, 0x2b2b33, new Xf { y = H + 0.3f });
            m.Cyl(1.4f, 1.4f, 2.2f, 10, 0xfff3b0, new Xf { y = H + 1.7f });
            m.Cone(2.0f, 1.8f, 10, 0xe63946, new Xf { y = H + 3.7f });
            m.Box(6, 1.2f, 6, 0x8d8780, new Xf { y = 0.6f });
            return m;
        }

        static Mesher BuildChevron()
        {
            var m = Mesher.Web();
            m.Tube(V(-0.9f, 0, 0), V(-0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x3a3a44);
            m.Tube(V(0.9f, 0, 0), V(0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x3a3a44);
            m.Box(2.6f, 1.5f, 0.12f, 0xffd23f, new Xf { y = 2.0f });
            m.Box(2.6f, 0.12f, 0.14f, 0x1a1a22, new Xf { y = 2.8f }); m.Box(2.6f, 0.12f, 0.14f, 0x1a1a22, new Xf { y = 1.2f });
            // chevron  ( < shape ) pointing toward -x of the board; mirrored by rotating the instance when needed
            m.Box(1.2f, 0.2f, 0.16f, 0x1a1a22, new Xf { x = 0.15f, y = 2.28f, z = 0.01f, rz = -0.8f });
            m.Box(1.2f, 0.2f, 0.16f, 0x1a1a22, new Xf { x = 0.15f, y = 1.72f, z = 0.01f, rz = 0.8f });
            return m;
        }

        // ---------------------------------------------------------------- theme
        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax };
            if (more != null) more(r); return r;
        }

        public static Theme Create()
        {
            var t = new Theme { id = "beach", name = "Sunny Shore" };
            t.sky = new SkyDef
            {
                top = 0x2c82e0, mid = 0x62b6f0, horizon = 0xc3e8f8, bottom = 0xe4f3ef,
                sunDir = new Vector3(-0.5f, 0.62f, 0.42f), sunColor = 0xfff0c0, sunSize = 0.9993f,       // WEB numbers (x east = driver's left); mirrored by the engine
                clouds = new CloudDef { count = 16, minY = 120, maxY = 260, color = 0xffffff, shade = 0xdbe7f3 },
            };
            t.fog = new FogDef { color = 0xc3e8f8, near = 160, far = 900 };
            t.light = new LightDef { sunColor = 0xfff0d6, sunIntensity = 2.5f, hemiSky = 0xb6defa, hemiGround = 0xf3dba6, hemiIntensity = 1.55f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x4d5266, 0x565c72 }, line = 0xf6f3e8, center = 0xffd23f,
                kerb = new[] { 0xe63946, 0xf7f3e8 }, wall = new[] { 0xfff6e4, 0xff6b4a }, wallHeight = 1.0f,
                shoulder = new[] { 0xe9d199, 0xe2c88b }, skirt = 0xdcc48a, rampA = 0xffc233, rampB = 0xf08a1c, rampSide = 0x8a4b1f,
            };
            t.road.styles["pier"] = new RoadStyle { deck = true, deckA = 0xb98350, deckB = 0xa27040, edge = 0x6a4425, rail = 0xf4ead2, railTop = 0xd9a066, fascia = 0x5a3d26 };

            Color wet = Hex.Linear(0xd3b77f), deep = Hex.Linear(0x2a8c9e), grass = Hex.Linear(0x9bcb5d), sandC = Hex.Linear(0xf3dfa8), shoreC = Hex.Linear(0xe4d09c);
            t.terrain = new TerrainTheme
            {
                cell = 5, pad = 120,
                height = (x, z, env) =>
                {
                    float sd = env.Sdf(x, z);
                    if (sd < 0f) return Mathf.Max(-9f, 0.05f + sd * 0.11f);
                    float beachRise = Mathf.Min(sd, 26f) * 0.034f;
                    float inland = MathX.Smoothstep(18f, 95f, sd);
                    float wx = -x;       // web x (see Theme.cs)
                    float dune = ((float)env.Fbm(wx * 0.011 + 3, z * 0.011 - 5, 4) - 0.42f) * 8.5f * env.duneScale;
                    return 0.05f + beachRise + inland * (1.2f + dune);
                },
                color = (x, h, z, env) =>
                {
                    float sd = env.Sdf(x, z);
                    float wx = -x;
                    float jit = ((float)env.Noise(wx * 0.9, z * 0.9) - 0.5f) * 0.05f;
                    Color c;
                    if (h < -0.08f) c = ColorOps.Lerp(shoreC, deep, MathX.Clamp(-h / 3.5f, 0f, 1f));
                    else
                    {
                        c = ColorOps.Lerp(sandC, wet, 1f - MathX.Smoothstep(0f, 9f, sd));
                        float g = MathX.Smoothstep(0.5f, 0.64f, (float)env.Fbm(wx * 0.017 + 11, z * 0.017, 3)) * MathX.Smoothstep(40f, 80f, sd);
                        c = ColorOps.Lerp(c, grass, g);
                    }
                    return ColorOps.OffsetHSL(c, 0f, 0f, jit);
                },
            };
            t.water = new WaterDef { level = 0f, shallow = 0x4fe3d3, deep = 0x0b78c2, foam = 0xffffff };

            t.props.Add(Rule("palm", 11, 3.5f, 60, 0.85f, 1.4f, r => { r.minH = 0.45f; r.minSd = 4; r.tilt = 0.1f; r.gap = 5; r.clear = 3.5f; r.sink = -0.2f; }));
            t.props.Add(Rule("bush", 7, 2.5f, 35, 0.8f, 1.5f, r => { r.minH = 0.4f; r.minSd = 6; r.gap = 3; r.clear = 2.5f; r.sink = -0.1f; }));
            t.props.Add(Rule("rock", 2.6f, 3, 55, 0.8f, 2.0f, r => { r.minH = 0.3f; r.gap = 6; r.clear = 3; r.sink = -0.2f; }));
            t.props.Add(Rule("rock", 1.2f, 10, 110, 1.0f, 2.6f, r => { r.maxH = -0.4f; r.minH = -2.5f; r.gap = 8; r.clear = 4; r.sink = -0.2f; r.sides = "right"; }));
            t.props.Add(Rule("umbrella", 1.6f, 4, 26, 0.9f, 1.15f, r => { r.minH = 0.3f; r.maxSd = 36; r.gap = 8; r.clear = 3.5f; r.sink = -0.05f; }));
            t.props.Add(Rule("sandcastle", 0.7f, 5, 25, 0.9f, 1.2f, r => { r.minH = 0.3f; r.maxSd = 28; r.gap = 14; r.clear = 4; r.sink = -0.1f; }));
            t.props.Add(Rule("hut", 0.7f, 12, 45, 1.0f, 1.25f, r => { r.minH = 0.6f; r.minSd = 12; r.faceTrack = true; r.gap = 16; r.clear = 9; r.sink = -0.2f; }));
            t.props.Add(Rule("tower", 0.4f, 9, 32, 1.0f, 1.1f, r => { r.minH = 0.3f; r.maxSd = 40; r.faceTrack = true; r.gap = 40; r.clear = 6; r.sink = -0.2f; }));
            t.props.Add(Rule("buoy", 2.2f, 14, 120, 0.9f, 1.4f, r => { r.maxH = -1.6f; r.minH = -5; r.gap = 10; r.clear = 6; r.fixedY = 0.05f; r.sides = "right"; }));

            t.builders["palm"] = new PropBuilder { make = BuildPalm, doubleSided = true };
            t.builders["rock"] = new PropBuilder { make = BuildRock };
            t.builders["bush"] = new PropBuilder { make = BuildBush };
            t.builders["hut"] = new PropBuilder { make = BuildHut };
            t.builders["umbrella"] = new PropBuilder { make = BuildUmbrella };
            t.builders["buoy"] = new PropBuilder { make = BuildBuoy };
            t.builders["tower"] = new PropBuilder { make = BuildTower };
            t.builders["sandcastle"] = new PropBuilder { make = BuildSandcastle };
            t.builders["lighthouse"] = new PropBuilder { make = BuildLighthouse };
            t.builders["chevron"] = new PropBuilder { make = BuildChevron };
            return t;
        }
    }
}
