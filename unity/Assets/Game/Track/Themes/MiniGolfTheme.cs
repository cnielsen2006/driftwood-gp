// Theme `minigolf` - Pocket Putt: the karts are toys on a miniature golf course, so the WORLD is ~50x life size. Putting-green felt road (two-tone mown stripes) with chunky
// red / white painted bumper rails, paving-stone "path" sections between the holes, a little red bridge over a blue pond; terrain = darker artificial-turf rough with
// sand bunkers, ponds and a low garden fence + hedge round the course; giant golf balls, hole cups with flag poles that vanish into the sky, putters, daisies, grass blades.
// Section styles used by the pocket_putt track def: 'path' (paving stones + brick edging), 'bridge' (red wooden deck over the pond; deck style without piles).
//   MiniGolfTheme.cs       theme data, terrain, prop builders         MiniGolfThemeDeco.cs  decorate: windmill, hollow log, castle gate, fence + hedge, giant props
//   MiniGolfThemeProps.cs  the bespoke giant landmarks (pencil, scorecard, ice-cream cone, soda can, sneaker, lighthouse, putters, tee marker, ducks)
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class MiniGolfTheme
    {
        static double Hash3(double x, double y, double z) { return Prim.Hash3(x, y, z); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        // ---------------------------------------------------------------- shared pieces
        /// <summary>A dimpled golf ball of radius r resting on the ground at (x, z) (sunk a little); `col` = base colour; dimples are darker patches of colour.</summary>
        static void Ball(Mesher m, float x, float z, float r, int col, int seed = 0, float lift = 0.88f)
        {
            float cy = r * lift; Vector3 c = new Vector3(x, cy, z);
            int lo = Kit.Shade(col, 0.82f), mid = Kit.Shade(col, 0.92f);
            Func<float, float, float, int> dimple = (px, py, pz) =>
            {
                float nx = (px - c.x) / r, ny = (py - c.y) / r, nz = (pz - c.z) / r;
                double hsh = Hash3(Math.Floor(nx * 3.2 + seed) + 11, Math.Floor(ny * 3.2) + 5, Math.Floor(nz * 3.2) - seed);
                return hsh < 0.34 ? lo : hsh < 0.62 ? mid : col;
            };
            m.Add(Prim.Icosahedron(r, 1), new Xf { x = x, y = cy, z = z, ry = seed * 0.7f }, dimple);
        }

        // ---------------------------------------------------------------- prop builders (web coordinates, ground at y = 0)
        static Mesher BuildBalls()           // a white ball with an orange and a pink one rolled up against it (white ~3.4 m across)
        {
            var m = Mesher.Web();
            Ball(m, 0f, 0f, 1.7f, 0xffffff, 1);
            Ball(m, 2.9f, 1.5f, 1.25f, 0xff9a2a, 2);
            Ball(m, -1.6f, 2.9f, 1.05f, 0xff5fae, 3);
            return m;
        }

        static Mesher BuildCup()             // a hole cup (white rim, dark hole) with a flag pole towering over it
        {
            var m = Mesher.Web();
            m.Cyl(3.6f, 3.9f, 0.6f, 14, 0xf4f1e8, new Xf { y = 0.2f });
            m.Cyl(2.7f, 2.7f, 0.66f, 14, 0x10181a, new Xf { y = 0.23f });
            float H = 30f;
            m.Tube(V(2.0f, 0f, 0f), V(2.0f, H, 0f), 0.2f, 0.12f, 5, 0xf2f2f2);
            m.Sphere(0.32f, 0xffd24a, new Xf { x = 2.0f, y = H + 0.2f }, 5, 4);
            Vector3 a = V(2.0f, H - 0.4f, 0f), b = V(2.0f, H - 5.2f, 0f), c = V(8.6f, H - 2.8f, 0.5f);
            m.Tri(a, b, c, 0xe8332c); m.Tri(a, c, b, 0xe8332c);
            m.Tri(V(2.0f, H - 1.4f, 0f), V(2.0f, H - 2.4f, 0f), V(5.6f, H - 1.9f, 0.3f), 0xfff3d0); m.Tri(V(2.0f, H - 1.4f, 0f), V(5.6f, H - 1.9f, 0.3f), V(2.0f, H - 2.4f, 0f), 0xfff3d0);
            return m;
        }

        static Mesher BuildPutter()          // a putter lying on the ground (about 30 m long at scale 1)
        {
            var m = Mesher.Web();
            m.Box(6.6f, 2.2f, 2.8f, 0xaab3bf, new Xf { y = 1.15f });
            m.Box(5.4f, 0.12f, 0.5f, 0xffffff, new Xf { y = 2.3f, z = 0.5f });
            m.Box(6.7f, 2.3f, 0.5f, 0x2a2d35, new Xf { y = 1.15f, z = -1.3f });
            m.Tube(V(2.2f, 1.4f, 0.4f), V(1.1f, 1.6f, 4f), 0.4f, 0.4f, 5, 0xc9d0d8);
            m.Tube(V(1.1f, 1.6f, 4f), V(0f, 2.1f, 22f), 0.34f, 0.34f, 6, 0xdde3ea);
            m.Tube(V(0f, 2.1f, 22f), V(-0.1f, 2.3f, 30f), 0.56f, 0.56f, 6, 0x1b1c20);
            m.Tube(V(-0.1f, 2.3f, 25f), V(-0.1f, 2.3f, 26.4f), 0.6f, 0.6f, 6, 0xe8332c);
            return m;
        }

        static Mesher BuildBlades()          // a clump of tall grass blades (2-3 m)
        {
            var m = Mesher.Web();
            int[] cols = { 0x4fc24a, 0x3aa83f, 0x66d457, 0x2f9a3c };
            for (int i = 0; i < 7; i++)
            {
                float a = i * 0.9f + 0.3f, r = 0.15f + 0.35f * (i % 3), lean = 0.18f + 0.1f * (i % 2), h = 2.0f + 0.5f * (i % 3);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                m.Cone(0.16f, h, 3, cols[i % 4], new Xf { x = x + Mathf.Cos(a) * lean * h * 0.5f, y = h * 0.49f, z = z + Mathf.Sin(a) * lean * h * 0.5f, rx = Mathf.Sin(a) * lean, rz = -Mathf.Cos(a) * lean });
            }
            return m;
        }

        static Mesher BuildDaisy()           // a giant garden daisy (about 7 m tall)
        {
            var m = Mesher.Web();
            m.Tube(V(0, 0, 0), V(0.4f, 6.4f, 0.3f), 0.22f, 0.15f, 5, 0x3aa84a);
            m.Box(2.2f, 0.12f, 0.8f, 0x3aa84a, new Xf { x = 0.9f, y = 2.4f, ry = 0.4f, rz = -0.4f });
            float tilt = 0.95f; Vector3 c = V(0.4f, 6.6f, 0.3f), n = V(0f, Mathf.Cos(tilt), Mathf.Sin(tilt)), e1 = V(1f, 0f, 0f), e2 = V(0f, Mathf.Sin(tilt), -Mathf.Cos(tilt));
            m.Cyl(0.95f, 0.95f, 0.5f, 8, 0xffc21a, new Xf { x = c.x, y = c.y, z = c.z, rx = tilt });
            for (int i = 0; i < 11; i++)
            {
                float a = i / 11f * Mathf.PI * 2f; Vector3 dir = Mathf.Cos(a) * e1 + Mathf.Sin(a) * e2;
                m.Tube(c + dir * 0.8f + n * 0.1f, c + dir * 3.5f + n * 0.1f, 0.55f, 0.08f, 4, i % 2 == 0 ? 0xffffff : 0xfff0f4);
            }
            return m;
        }

        static Mesher BuildChevron()         // corner board: wooden posts, orange board with white arrow bars
        {
            var m = Mesher.Web();
            m.Tube(V(-0.9f, 0, 0), V(-0.9f, 1.6f, 0), 0.08f, 0.08f, 5, 0xe8e2d0);
            m.Tube(V(0.9f, 0, 0), V(0.9f, 1.6f, 0), 0.08f, 0.08f, 5, 0xe8e2d0);
            m.Box(2.6f, 1.5f, 0.12f, 0xe8332c, new Xf { y = 2.0f });
            m.Box(2.6f, 0.12f, 0.14f, 0xffffff, new Xf { y = 2.8f }); m.Box(2.6f, 0.12f, 0.14f, 0xffffff, new Xf { y = 1.2f });
            m.Box(1.2f, 0.2f, 0.16f, 0xffffff, new Xf { x = 0.15f, y = 2.28f, z = 0.01f, rz = -0.8f });
            m.Box(1.2f, 0.2f, 0.16f, 0xffffff, new Xf { x = 0.15f, y = 1.72f, z = 0.01f, rz = 0.8f });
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
            var t = new Theme { id = "minigolf", name = "Pocket Putt", music = "race_beach" };
            t.sky = new SkyDef
            {
                top = 0x1d7ae6, mid = 0x5db3f4, horizon = 0xd9f1ff, bottom = 0xc6e6c8,
                sunDir = new Vector3(-0.46f, 0.78f, 0.42f), sunColor = 0xfff4d6, sunSize = 0.9992f,
                clouds = new CloudDef { count = 16, minY = 150, maxY = 270, color = 0xffffff, shade = 0xd8e8f8 },
            };
            t.fog = new FogDef { color = 0xcfe8f8, near = 240, far = 1250 };
            t.light = new LightDef { sunColor = 0xfff1d0, sunIntensity = 2.45f, hemiSky = 0xcde6ff, hemiGround = 0xa9d68c, hemiIntensity = 1.75f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x3fbc52, 0x35a947 }, line = 0xf6f9e6, center = 0xa8e08a,
                kerb = new[] { 0xfbf7ea, 0xe8e0c6 }, wall = new[] { 0xe8332c, 0xfaf6ea }, wallTop = 0xfff9ee, wallHeight = 1.5f,
                shoulder = new[] { 0x2c8f3f, 0x278539 }, skirt = 0x2a8a3b, rampA = 0xe0a85a, rampB = 0xc78a3e, rampSide = 0x7a4a22,
            };
            // paving stones + brick edging between the holes
            t.road.styles["path"] = new RoadStyle
            {
                asphalt = new[] { 0xd3ccbb, 0xc5bdab }, line = 0xf3efe2, center = 0xe6dfcd, kerb = new[] { 0xc4553b, 0xde6c4e },
                wall = new[] { 0xb94a33, 0xa13f2b }, wallTop = 0xe2cdb0, shoulder = new[] { 0x56b348, 0x4ea840 }, skirt = 0x4aa23d,
            };
            // the little red bridge: red planks, white rails, no piles
            t.road.styles["bridge"] = new RoadStyle { deck = true, deckA = 0xd23b2e, deckB = 0xc2332a, edge = 0xfaf6ea, rail = 0xe8332c, railTop = 0xfaf6ea, fascia = 0x8e2a22, piles = false, drop = 0.9f };

            Color turf0 = Hex.Linear(0x2f9a44), turf1 = Hex.Linear(0x3cb04f), garden = Hex.Linear(0x2a7c3c), sandA = Hex.Linear(0xf7e8b4), sandB = Hex.Linear(0xe6cf8c);
            Color bank = Hex.Linear(0x86d05a), bedA = Hex.Linear(0xcfc590), bedB = Hex.Linear(0x2a78ae), lip = Hex.Linear(0x57b94a);
            t.terrain = new TerrainTheme
            {
                cell = 6, pad = 260,
                height = (x, z, env) =>
                {
                    float sd = env.Sdf(x, z); double wx = -x;
                    double inland = MathX.Smoothstep(-2.0, 26.0, sd);
                    double h = 1.0 + inland * (env.Fbm(wx * 0.011 + 3, z * 0.011 - 5, 4) - 0.42) * 7.0 * env.duneScale;
                    h = Math.Max(0.55, h);
                    var md = TrackExtra.Get<MiniGolfDef>(env.def.extra, "minigolf");
                    if (md != null)
                    {
                        foreach (var p in md.ponds)
                        {
                            double dx = wx - p.x, dz = z - p.z, d = Math.Sqrt(dx * dx + dz * dz) / p.r;
                            if (d < 1.5) h = MathX.Lerp(h, -3.4, MathX.Smoothstep(1.35, 0.72, d));
                        }
                        foreach (var b in md.bunkers)
                        {
                            double dx = wx - b.x, dz = z - b.z, d = Math.Sqrt(dx * dx + dz * dz) / b.r;
                            if (d < 1.2) h -= 0.8 * MathX.Smoothstep(1.05, 0.3, d);
                        }
                    }
                    return (float)h;
                },
                color = (x, h, z, env) =>
                {
                    float sd = env.Sdf(x, z); double wx = -x;
                    double band = (int)Math.Floor((wx * 0.85 + z * 0.53) / 11.0) & 1;
                    Color c = ColorOps.Lerp(turf0, turf1, (float)(MathX.Smoothstep(0.35, 0.65, env.Fbm(wx * 0.04 + 9, z * 0.04, 2)) * 0.55 + band * 0.4));
                    c = ColorOps.Lerp(c, garden, (1f - MathX.Smoothstep(0f, 10f, sd)) * 0.85f);               // the garden beyond the fence
                    var md = TrackExtra.Get<MiniGolfDef>(env.def.extra, "minigolf");
                    if (md != null)
                    {
                        foreach (var b in md.bunkers)
                        {
                            double dx = wx - b.x, dz = z - b.z, d = Math.Sqrt(dx * dx + dz * dz) / b.r;
                            if (d < 1.12)
                            {
                                float s = (float)MathX.Smoothstep(1.02, 0.86, d);
                                c = ColorOps.Lerp(c, lip, (float)MathX.Smoothstep(1.12, 1.0, d) * 0.7f * (1f - s));
                                c = ColorOps.Lerp(c, ColorOps.Lerp(sandA, sandB, (float)env.Noise(wx * 0.5, z * 0.5) * 0.7f), s);
                            }
                        }
                    }
                    if (h < 0.55f)
                    {
                        c = ColorOps.Lerp(c, bank, Mathf.Clamp01((0.55f - h) / 0.5f) * 0.9f);
                        if (h < -0.05f) c = ColorOps.Lerp(bedA, bedB, Mathf.Clamp01(-h / 2.6f));
                    }
                    return ColorOps.OffsetHSL(c, 0f, 0f, (float)(env.Noise(wx * 0.9, z * 0.9) - 0.5) * 0.04f);
                },
            };
            t.water = new WaterDef { level = 0f, shallow = 0x62dcf4, deep = 0x1d84da, foam = 0xffffff };

            t.props.Add(Rule("blades", 8, 1.1f, 30, 0.8f, 1.5f, r => { r.minH = 0.6f; r.gap = 3; r.clear = 1.0f; r.sink = -0.05f; r.bias = 1.6f; }));
            t.props.Add(Rule("balls", 1.5f, 4.5f, 55, 1.3f, 2.4f, r => { r.minH = 0.7f; r.gap = 15; r.clear = 3.2f; r.sink = -0.05f; r.bias = 1.2f; }));
            t.props.Add(Rule("daisy", 2.2f, 6, 85, 0.9f, 1.7f, r => { r.minH = 0.7f; r.gap = 11; r.clear = 3.5f; r.sink = -0.05f; r.faceTrack = true; }));
            t.props.Add(Rule("cup", 0.7f, 10, 70, 0.9f, 1.3f, r => { r.minH = 0.9f; r.gap = 40; r.clear = 5; r.sink = -0.1f; }));
            t.props.Add(Rule("putter", 0.4f, 12, 60, 0.6f, 1.0f, r => { r.minH = 0.8f; r.gap = 50; r.clear = 7; r.sink = -0.05f; }));
            t.builders["blades"] = new PropBuilder { make = BuildBlades, cast = false, doubleSided = true };
            t.builders["balls"] = new PropBuilder { make = BuildBalls };
            t.builders["daisy"] = new PropBuilder { make = BuildDaisy, doubleSided = true, cast = false };
            t.builders["cup"] = new PropBuilder { make = BuildCup, doubleSided = true };
            t.builders["putter"] = new PropBuilder { make = BuildPutter };
            t.builders["chevron"] = new PropBuilder { make = BuildChevron };
            t.decorate = Decorate;
            return t;
        }
    }
}
