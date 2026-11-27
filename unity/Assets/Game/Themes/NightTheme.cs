// The `night` theme (port of src/track/themes/night.js): "Lantern Pier" - moonlit seaside funfair. Mostly emissive / unlit accents on dark blue
// lit geometry (kerbs / deck edges use the engine's glowKerb / glowEdge unlit strips), a few additive glow sprites and ONE real light that follows
// the camera focus (NightDeco). Prop builders build Mesher.Web() meshes (web coordinates); each stall / tent has a `glow` twin drawn unlit.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    // ---------------------------------------------------------------- track data blocks (WEB coordinates), read by NightDeco
    public sealed class WheelDef { public float x, z, r = 22f, yaw, rpm = 0.07f; }
    public sealed class CarouselDef { public float x, z, r = 7.5f; }
    public sealed class CoasterDef { public float x, z, len = 150f, h = 26f, yaw; }
    public sealed class ArchDef { public float s; public int sign; }
    public sealed class SignDef { public float s, lat, w = 8f, up = 6.5f; public int i; }
    public sealed class BoatDef { public float x, z, yaw; }
    public sealed class LighthouseDef { public float x, z; }
    public sealed class NightDef
    {
        public float coastZ = 130f, moonX = 20f, lampEvery = 24f;
        public WheelDef wheel; public CarouselDef carousel; public CoasterDef coaster; public LighthouseDef lighthouse; public bool followLight = true; public float followLightIntensity = 160f;
        public List<ArchDef> arches = new List<ArchDef>(); public List<SignDef> signs = new List<SignDef>(); public List<float> strings = new List<float>();
        public List<BoatDef> boats = new List<BoatDef>(); public List<float[]> fireworks = new List<float[]>();
    }

    public static class NightTheme
    {
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static void Awning(Mesher m, float w, float d, float y0, float y1, int c1, int c2, int n = 6, float z0 = -0.2f)
        {
            // sloping striped awning above a booth front: from (y1, z0) at the back to (y0, z0 + d) at the front
            for (int k = 0; k < n; k++)
            {
                float x0 = -w / 2 + (w * k) / n, x1 = -w / 2 + (w * (k + 1)) / n; int c = (k & 1) != 0 ? c2 : c1;
                var a = V(x0, y1, z0); var b = V(x1, y1, z0); var p = V(x0, y0, z0 + d); var q = V(x1, y0, z0 + d);
                m.Tri(a, p, b, c); m.Tri(b, p, q, c);
                m.Tri(p, V(x0, y0 - 0.22f, z0 + d), q, c); m.Tri(q, V(x0, y0 - 0.22f, z0 + d), V(x1, y0 - 0.22f, z0 + d), c);
            }
        }

        sealed class StallColors { public int body, a, b, signBack, window, sign, bulbA, bulbB; }

        static PropBuilder Stall(StallColors o)
        {
            return new PropBuilder
            {
                make = () =>
                {
                    var m = Mesher.Web();
                    m.Box(5, 2.5f, 3, o.body, new Xf { y = 1.25f });
                    m.Box(5.2f, 0.2f, 3.2f, 0x1d2140, new Xf { y = 0.1f });
                    m.Box(4.2f, 0.18f, 1.0f, 0x3b3358, new Xf { y = 1.15f, z = 1.9f });                 // counter
                    Awning(m, 5.4f, 1.9f, 2.5f, 3.35f, o.a, o.b, 8, 0.0f);
                    m.Tube(V(-2.3f, 0, 1.8f), V(-2.3f, 2.55f, 1.8f), 0.07f, 0.07f, 4, 0x2b2f4a);
                    m.Tube(V(2.3f, 0, 1.8f), V(2.3f, 2.55f, 1.8f), 0.07f, 0.07f, 4, 0x2b2f4a);
                    m.Box(3.4f, 0.9f, 0.12f, o.signBack, new Xf { y = 4.0f, z = -0.3f });               // sign board
                    return m;
                },
                glow = () =>
                {
                    var m = Mesher.Web();
                    m.Box(3.8f, 1.2f, 0.06f, o.window, new Xf { y = 1.7f, z = 1.52f });                 // lit serving window
                    m.Box(3.0f, 0.62f, 0.08f, o.sign, new Xf { y = 4.0f, z = -0.22f });                 // neon sign panel
                    for (int k = 0; k < 8; k++) m.Add(Prim.Icosahedron(1f, 0), new Xf { x = -2.45f + k * 0.7f, y = 2.25f, z = 1.95f, s = 0.12f }, (k & 1) != 0 ? o.bulbA : o.bulbB);
                    return m;
                },
                doubleSided = true, cast = false,
            };
        }

        static PropBuilder Tent(int c1, int c2, int trim)
        {
            return new PropBuilder
            {
                make = () =>
                {
                    var m = Mesher.Web();
                    const float R = 3.6f, wallH = 2.3f, apexY = 5.6f; const int N = 12;
                    for (int k = 0; k < N; k++)
                    {
                        float a0 = ((float)k / N) * Mathf.PI * 2f, a1 = ((float)(k + 1) / N) * Mathf.PI * 2f; int c = (k & 1) != 0 ? c2 : c1;
                        var p0 = V(Mathf.Cos(a0) * R, 0, Mathf.Sin(a0) * R); var p1 = V(Mathf.Cos(a1) * R, 0, Mathf.Sin(a1) * R);
                        var t0 = V(p0.x, wallH, p0.z); var t1 = V(p1.x, wallH, p1.z);
                        m.Tri(p0, t0, p1, c); m.Tri(p1, t0, t1, c);
                        var e0 = V(Mathf.Cos(a0) * (R + 0.45f), wallH - 0.1f, Mathf.Sin(a0) * (R + 0.45f)); var e1 = V(Mathf.Cos(a1) * (R + 0.45f), wallH - 0.1f, Mathf.Sin(a1) * (R + 0.45f));
                        m.Tri(V(0, apexY, 0), e1, e0, c);
                        int alt = c == c1 ? c2 : c1;
                        m.Tri(t0, e0, t1, alt); m.Tri(t1, e0, e1, alt);
                    }
                    m.Box(1.6f, 1.9f, 0.12f, 0x151a35, new Xf { y = 0.95f, z = R - 0.02f });                // entrance
                    m.Tube(V(0, apexY, 0), V(0, apexY + 1.6f, 0), 0.06f, 0.04f, 4, 0x2b2f4a);
                    return m;
                },
                glow = () =>
                {
                    var m = Mesher.Web();
                    for (int k = 0; k < 14; k++) { float a = ((float)k / 14) * Mathf.PI * 2f; m.Add(Prim.Icosahedron(1f, 0), new Xf { x = Mathf.Cos(a) * 4.05f, y = 2.2f, z = Mathf.Sin(a) * 4.05f, s = 0.17f }, (k & 1) != 0 ? trim : 0xffffff); }
                    m.Box(1.1f, 1.7f, 0.06f, 0xffd27a, new Xf { y = 0.95f, z = 3.62f });
                    m.Cone(0.3f, 0.55f, 4, trim, new Xf { y = 7.35f });
                    return m;
                },
                doubleSided = true, cast = false,
            };
        }

        static Mesher BuildPopcorn()
        {
            var m = Mesher.Web();
            m.Box(1.8f, 1.0f, 1.2f, 0xb8323e, new Xf { y = 0.75f });
            m.Box(1.9f, 0.12f, 1.3f, 0xf3efe0, new Xf { y = 1.3f });
            m.Cyl(0.07f, 0.07f, 0.5f, 5, 0x2b2f4a, new Xf { x = -0.8f, y = 0.25f, z = 0.6f }); m.Cyl(0.07f, 0.07f, 0.5f, 5, 0x2b2f4a, new Xf { x = 0.8f, y = 0.25f, z = 0.6f });
            foreach (int sx in new[] { -1, 1 }) m.Cyl(0.32f, 0.32f, 0.1f, 8, 0x2b2f4a, new Xf { x = sx * 0.95f, y = 0.32f, z = -0.1f, rz = Mathf.PI / 2f });
            m.Cone(1.1f, 0.7f, 6, 0xf3efe0, new Xf { y = 2.45f });
            m.Cyl(0.05f, 0.05f, 1.0f, 4, 0x2b2f4a, new Xf { x = 0.8f, y = 1.9f, z = 0.5f }); m.Cyl(0.05f, 0.05f, 1.0f, 4, 0x2b2f4a, new Xf { x = -0.8f, y = 1.9f, z = 0.5f });
            return m;
        }
        static Mesher GlowPopcorn()
        {
            var m = Mesher.Web();
            m.Box(1.5f, 0.9f, 0.05f, 0xffe3a0, new Xf { y = 1.9f, z = 0.55f });
            for (int k = 0; k < 6; k++) m.Add(Prim.Icosahedron(1f, 0), new Xf { x = -0.8f + k * 0.32f, y = 2.75f, z = 0.55f, s = 0.1f }, (k & 1) != 0 ? 0xff6fa8 : 0xffe066);
            return m;
        }

        static Mesher BuildBalloons()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 5; k++)
            {
                float a = k * 1.3f, r = 0.35f + (k % 2) * 0.25f, h = 2.3f + (k % 3) * 0.4f;
                m.Tube(V(0, 0.35f, 0), V(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r), 0.012f, 0.012f, 3, 0xcfd6ff);
            }
            m.Cyl(0.35f, 0.4f, 0.6f, 6, 0x23284a, new Xf { y = 0.3f });
            return m;
        }
        static Mesher GlowBalloons()
        {
            var m = Mesher.Web(); int[] cols = { 0xff5a7a, 0x4ad8ff, 0xffd23f, 0xa66bff, 0x6dff9c };
            for (int k = 0; k < 5; k++) { float a = k * 1.3f, r = 0.35f + (k % 2) * 0.25f, h = 2.3f + (k % 3) * 0.4f; m.Add(Prim.Icosahedron(1f, 1), new Xf { x = Mathf.Cos(a) * r, y = h + 0.4f, z = Mathf.Sin(a) * r, sx = 0.4f, sy = 0.5f, sz = 0.4f }, cols[k]); }
            return m;
        }

        static Mesher BuildParkTree()
        {
            var m = Mesher.Web();
            m.Tube(V(0, -0.2f, 0), V(0.2f, 3.4f, 0), 0.28f, 0.2f, 5, 0x3a2c3e);
            float[][] blobs = { new[] { 0, 5.0f, 0, 2.6f, 1.9f }, new[] { 1.6f, 4.1f, 0.6f, 1.8f, 1.3f }, new[] { -1.5f, 4.2f, -0.7f, 1.9f, 1.3f }, new[] { 0.2f, 6.5f, 0.2f, 1.8f, 1.3f } };
            for (int i = 0; i < blobs.Length; i++)
            {
                float x = blobs[i][0], y = blobs[i][1], z = blobs[i][2], r = blobs[i][3], ry = blobs[i][4];
                m.Add(Prim.Icosahedron(1f, 0), new Xf { x = x, y = y, z = z, sx = r, sy = ry, sz = r, ry = i }, (px, py, pz) => py > y + ry * 0.2f ? 0x2d7068 : 0x1f4a50);
            }
            return m;
        }
        static Mesher GlowParkTree()
        {
            var m = Mesher.Web();
            for (int k = 0; k < 14; k++)
            {
                float a = k * 2.4f, r = 1.6f + (k % 3) * 0.55f, y = 3.6f + ((k * 0.37f) % 2.6f);
                m.Add(Prim.Icosahedron(1f, 0), new Xf { x = Mathf.Cos(a) * r + 0.2f, y = y, z = Mathf.Sin(a) * r, s = 0.11f }, k % 3 == 0 ? 0xff9ad0 : k % 3 == 1 ? 0xffe9a8 : 0x9fe8ff);
            }
            return m;
        }

        static Mesher BuildChevron()
        {
            var m = Mesher.Web();
            m.Tube(V(-0.9f, 0, 0), V(-0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x2b2f4a);
            m.Tube(V(0.9f, 0, 0), V(0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x2b2f4a);
            m.Box(2.7f, 1.5f, 0.12f, 0x1d2140, new Xf { y = 2.0f });
            return m;
        }
        static Mesher GlowChevron()
        {
            var m = Mesher.Web();
            m.Box(2.45f, 1.25f, 0.05f, 0xffb02e, new Xf { y = 2.0f, z = 0.07f });
            m.Box(1.2f, 0.22f, 0.06f, 0x14183a, new Xf { x = 0.15f, y = 2.28f, z = 0.1f, rz = -0.8f });
            m.Box(1.2f, 0.22f, 0.06f, 0x14183a, new Xf { x = 0.15f, y = 1.72f, z = 0.1f, rz = 0.8f });
            return m;
        }

        // ---------------------------------------------------------------- terrain
        static float Height(float x, float z, TerrainEnv env)
        {
            float wx = -x;
            float sd = env.Sdf(x, z);
            float land = 2.05f + ((float)env.Fbm(wx * 0.03, z * 0.03, 2) - 0.5f) * 0.35f;
            return MathX.Lerp(-5f, land, MathX.Smoothstep(-3.0f, 1.5f, sd));
        }

        static Color TerrainColor(float x, float h, float z, TerrainEnv env)
        {
            float wx = -x; float sd = env.Sdf(x, z);
            float n = (float)env.Noise(wx * 0.4, z * 0.4), m2 = (float)env.Fbm(wx * 0.04 + 3, z * 0.04, 3);
            if (h < 0.05f) return ColorOps.Lerp(Hex.Linear(0x2a3a70), Hex.Linear(0x0b1a46), MathX.Clamp(-h / 4f, 0f, 1f));
            Color c = ColorOps.Lerp(Hex.Linear(0x3c4670), Hex.Linear(0x2b4a56), MathX.Smoothstep(0.5f, 0.7f, m2) * 0.8f);    // plaza stone with dark park grass patches
            c = ColorOps.Lerp(c, Hex.Linear(0x6a6f96), 1f - MathX.Smoothstep(0.0f, 4.5f, sd));                                  // quay edge
            float k = 0.9f + 0.2f * n; return new Color(c.r * k, c.g * k, c.b * k, 1f);
        }

        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax };
            if (more != null) more(r); return r;
        }

        public static Theme Create()
        {
            var t = new Theme { id = "night", name = "Moonlit Fair" };
            t.sky = new SkyDef
            {
                top = 0x040a24, mid = 0x0a1a4c, horizon = 0x1c3874, bottom = 0x0a1432,
                sunDir = new Vector3(-0.28f, 0.34f, 0.9f), sunColor = 0xe3ecff, sunSize = 0.9994f,        // the moon, low over the sea (WEB numbers)
                clouds = null,
            };
            t.fog = new FogDef { color = 0x0f2150, near = 80, far = 560 };
            t.light = new LightDef { sunColor = 0xb4c6ff, sunIntensity = 1.15f, hemiSky = 0x6f86e8, hemiGround = 0x34306e, hemiIntensity = 1.55f, shadowExtent = 60f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x394270, 0x40497a }, line = 0xe8eeff, center = 0xffd86a,
                kerb = new[] { 0xff4fa8, 0xffffff }, glowKerb = new[] { 0xff5fb8, 0xeaf2ff },                       // lit kerbs: hot pink / white
                wall = new[] { 0x4a3f86, 0x3b4c96 }, wallTop = 0xffe08a, wallHeight = 1.0f,
                shoulder = new[] { 0x242b58, 0x2a3262 }, skirt = 0x1d2350, rampA = 0xffc233, rampB = 0xff7a2e, rampSide = 0x4a3f86,
            };
            t.road.styles["plank"] = new RoadStyle { deck = true, deckA = 0xa8744a, deckB = 0x94633c, edge = 0x6a4730, rail = 0x6a4fa8, railTop = 0xffe08a, fascia = 0x3a2a1c, glowEdge = new[] { 0xffc24a, 0xff7a3a } };
            t.road.styles["midway"] = new RoadStyle { asphalt = new[] { 0x4a5488, 0x525c92 }, center = 0xffd86a, kerb = new[] { 0x3ae8ff, 0xffffff }, glowKerb = new[] { 0x3ae8ff, 0xeaffff } };
            t.terrain = new TerrainTheme { cell = 5, pad = 80, height = Height, color = TerrainColor };
            t.water = new WaterDef { level = 0f, shallow = 0x2a78b0, deep = 0x07163e, foam = 0xa8c8ff };

            t.props.Add(Rule("stallA", 1.6f, 3.4f, 12, 0.95f, 1.15f, r => { r.minH = 1.0f; r.faceTrack = true; r.gap = 10; r.clear = 3.2f; r.sink = -0.05f; }));
            t.props.Add(Rule("stallB", 1.6f, 3.4f, 12, 0.95f, 1.15f, r => { r.minH = 1.0f; r.faceTrack = true; r.gap = 10; r.clear = 3.2f; r.sink = -0.05f; }));
            t.props.Add(Rule("stallC", 1.4f, 3.4f, 12, 0.95f, 1.15f, r => { r.minH = 1.0f; r.faceTrack = true; r.gap = 10; r.clear = 3.2f; r.sink = -0.05f; }));
            t.props.Add(Rule("tentA", 0.9f, 6, 26, 0.95f, 1.3f, r => { r.minH = 1.0f; r.gap = 16; r.clear = 5; r.sink = -0.05f; }));
            t.props.Add(Rule("tentB", 0.9f, 6, 26, 0.95f, 1.3f, r => { r.minH = 1.0f; r.gap = 16; r.clear = 5; r.sink = -0.05f; }));
            t.props.Add(Rule("popcorn", 1.4f, 3, 12, 1.0f, 1.2f, r => { r.minH = 1.0f; r.faceTrack = true; r.gap = 12; r.clear = 2.8f; r.sink = -0.05f; }));
            t.props.Add(Rule("balloons", 2.6f, 2.4f, 9, 1.0f, 1.4f, r => { r.minH = 1.0f; r.gap = 9; r.clear = 2.2f; r.sink = -0.05f; }));
            t.props.Add(Rule("parktree", 3.6f, 7, 34, 0.9f, 1.4f, r => { r.minH = 1.0f; r.gap = 8; r.clear = 5; r.sink = -0.1f; r.tilt = 0.05f; }));

            t.builders["stallA"] = Stall(new StallColors { body = 0x35305e, a = 0xff4f93, b = 0xfff0f6, signBack = 0x241f47, window = 0xffc86a, sign = 0xff4fa8, bulbA = 0xffe066, bulbB = 0xff6fa8 });
            t.builders["stallB"] = Stall(new StallColors { body = 0x2a3d64, a = 0x2ed8e6, b = 0xf0ffff, signBack = 0x1d2a4e, window = 0xa9f0ff, sign = 0x3ae8ff, bulbA = 0xbaff7a, bulbB = 0x3ae8ff });
            t.builders["stallC"] = Stall(new StallColors { body = 0x4a3558, a = 0xffb02e, b = 0xfff4d6, signBack = 0x2c1f40, window = 0xffe08a, sign = 0xffa83a, bulbA = 0xff6a6a, bulbB = 0xffe066 });
            t.builders["tentA"] = Tent(0xff5a8c, 0xfff0f4, 0xffd23f);
            t.builders["tentB"] = Tent(0x3ac6e0, 0xf0ffff, 0xff6fa8);
            t.builders["popcorn"] = new PropBuilder { make = BuildPopcorn, glow = GlowPopcorn, cast = false };
            t.builders["balloons"] = new PropBuilder { make = BuildBalloons, glow = GlowBalloons, cast = false };
            t.builders["parktree"] = new PropBuilder { make = BuildParkTree, glow = GlowParkTree, cast = false };
            t.builders["chevron"] = new PropBuilder { make = BuildChevron, glow = GlowChevron, cast = false };
            t.decorate = NightDeco.Decorate;
            return t;
        }
    }
}
