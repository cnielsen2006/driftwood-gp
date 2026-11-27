// Theme `ice` - Glacier Bay (port of src/track/themes/ice.js): a snowy coast at dusk. Violet-pink sky with aurora curtains and a few stars, falling snow,
// ice-sheet road sections (surface 'ice': slidier grip, see Cfg.KartTune.surfaces), an ice-cave tunnel with a baked-glow interior + crystals (built in
// decorate from track.def.extra["cave"]), icebergs, snowy pines, igloos, penguin colonies (animated) and a lamp-lit roadside.
// Section styles used by the glacier_bay track def: 'shelf' (raised ice shelf over water; deck style without piles), 'cave' (ice floor).
//   IceTheme.cs       theme data, terrain, prop builders         IceThemeCave.cs  ice cave tunnel        IceThemeSky.cs  penguin colonies, aurora, stars
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class IceTheme
    {
        static double Hash3(double x, double y, double z) { return Prim.Hash3(x, y, z); }
        static double Rnd(double v) { return Math.Floor(v + 0.5); }      // JS Math.round
        static Vector3[] JitterIco(int detail, float amp, int seed) { return Prim.Jitter(Prim.IcoRaw(1f, detail), amp, seed); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        // ---------------------------------------------------------------- prop builders (web coordinates)
        static Mesher BuildPine()
        {
            var m = Mesher.Web();
            m.Cyl(0.26f, 0.4f, 1.8f, 6, 0x5a3d2a, new Xf { y = 0.9f });
            float[][] tiers = { new[] { 2.7f, 2.6f, 1.4f }, new[] { 2.2f, 2.4f, 2.9f }, new[] { 1.7f, 2.2f, 4.3f }, new[] { 1.15f, 2.0f, 5.6f } };
            for (int i = 0; i < tiers.Length; i++)
            {
                float r = tiers[i][0], h = tiers[i][1], yb = tiers[i][2];
                m.Cone(r, h, 8, (i & 1) != 0 ? 0x2f6e55 : 0x275f4b, new Xf { y = yb + h / 2, ry = i * 0.4f });
                m.Cone(r * 0.72f, h * 0.7f, 8, 0xf6fbff, new Xf { y = yb + h * 0.34f + h * 0.35f, ry = i * 0.4f });
            }
            m.Cone(0.3f, 0.9f, 6, 0xf6fbff, new Xf { y = 7.2f });
            return m;
        }

        static Mesher BuildRock()
        {
            var m = Mesher.Web();
            Func<int, int, Func<float, float, float, int>> shade = (bse, hi) => (x, y, z) => y > 0.3f ? hi : bse;
            m.Add(JitterIco(1, 0.5f, 1), new Xf { x = 0, y = 0.55f, z = 0, sx = 1.8f, sy = 1.15f, sz = 1.5f, ry = 0.4f }, shade(0x6a7288, 0xf2f8ff));
            m.Add(JitterIco(1, 0.5f, 5), new Xf { x = 1.6f, y = 0.3f, z = 0.6f, sx = 0.95f, sy = 0.7f, sz = 0.9f, ry = 1.1f }, shade(0x5f677d, 0xe8f1fb));
            m.Add(JitterIco(0, 0.5f, 9), new Xf { x = -1.3f, y = 0.25f, z = -0.8f, sx = 0.75f, sy = 0.55f, sz = 0.7f }, shade(0x737b90, 0xf2f8ff));
            return m;
        }

        static Mesher BuildBerg()          // iceberg; origin at the water line (instances sit at y = -0.25)
        {
            var m = Mesher.Web();
            Func<float, float, float, int> above = (x, y, z) => y > 0.25f ? Kit.Mix(0xe9f6ff, 0xffffff, (float)Hash3(x * 3, y * 3, z * 3)) : Kit.Mix(0x7fd2ea, 0x58b8da, Mathf.Clamp01(-y / 3f));
            m.Add(JitterIco(1, 0.42f, 4), new Xf { x = 0, y = 1.2f, z = 0, sx = 3.4f, sy = 2.4f, sz = 3.0f, ry = 0.5f }, above);
            m.Add(JitterIco(0, 0.4f, 8), new Xf { x = 0.9f, y = 3.0f, z = 0.4f, sx = 1.5f, sy = 2.6f, sz = 1.3f, ry = 0.9f }, above);
            m.Add(JitterIco(0, 0.4f, 3), new Xf { x = -2.0f, y = 0.6f, z = -0.8f, sx = 1.6f, sy = 1.1f, sz = 1.4f }, above);
            m.Add(JitterIco(1, 0.35f, 6), new Xf { x = 0, y = -1.6f, z = 0, sx = 4.2f, sy = 2.4f, sz = 3.8f, ry = 1.1f }, above);
            return m;
        }

        static Mesher BuildFloe()
        {
            var m = Mesher.Web();
            Func<float, float, float, int> col = (x, y, z) => y > 0.0f ? 0xeaf6ff : 0x8fdcee;
            m.Add(JitterIco(1, 0.3f, 2), new Xf { x = 0, y = -0.1f, z = 0, sx = 3.2f, sy = 0.45f, sz = 2.8f, ry = 0.3f }, col);
            m.Add(JitterIco(0, 0.3f, 7), new Xf { x = 2.5f, y = -0.1f, z = 1.5f, sx = 1.4f, sy = 0.3f, sz = 1.2f }, col);
            return m;
        }

        static Mesher BuildIgloo()
        {
            var m = Mesher.Web();
            Func<float, float, float, int> block = (x, y, z) => { int row = (int)Math.Floor(y / 0.55); return (row & 1) != 0 ? 0xf4f9ff : 0xdcebf8; };
            m.Add(ThemePrims.Dome(2.6f, 12, 7), new Xf { y = 0, sy = 0.95f }, block);
            m.Add(ThemePrims.CylinderArc(1.0f, 1.05f, 1.7f, 8, 0f, Mathf.PI), new Xf { x = 0, y = 0.85f, z = 2.1f, ry = Mathf.PI / 2, sx = 1, sy = 1, sz = 1.2f }, block);
            m.Add(ThemePrims.Dome(1.0f, 8, 4), new Xf { x = 0, y = 1.7f, z = 2.1f, sy = 0.4f, sz = 1.2f }, block);
            m.Box(1.3f, 1.25f, 0.2f, 0x2b3550, new Xf { y = 0.62f, z = 3.12f });
            m.Box(0.5f, 0.5f, 0.12f, 0xffc766, new Xf { x = 0, y = 0.45f, z = 3.05f });       // warm glow inside the door
            m.Box(0.14f, 2.0f, 0.14f, 0x6a5238, new Xf { x = 2.6f, y = 1.0f, z = -1.4f });     // fishing pole
            m.Box(0.7f, 0.4f, 0.05f, 0xff6a4f, new Xf { x = 2.95f, y = 1.9f, z = -1.4f });
            return m;
        }

        public static Mesher BuildPenguin()    // faces +Z, ~1.1 m tall
        {
            var m = Mesher.Web();
            int dark = 0x1d2335, belly = 0xf6f8ff, orange = 0xff9a2a;
            m.Add(Prim.Sphere(0.42f, 9, 7), new Xf { y = 0.52f, sy = 1.25f, sz = 0.9f }, dark);
            m.Add(Prim.Sphere(0.34f, 8, 6), new Xf { y = 0.5f, z = 0.12f, sy = 1.18f, sz = 0.62f }, belly);
            m.Sphere(0.25f, dark, new Xf { y = 1.08f, z = 0.02f }, 8, 6);
            m.Cone(0.07f, 0.24f, 5, orange, new Xf { y = 1.04f, z = 0.27f, rx = Mathf.PI / 2 });
            m.Sphere(0.04f, 0xffffff, new Xf { x = 0.1f, y = 1.12f, z = 0.2f }, 4, 3); m.Sphere(0.04f, 0xffffff, new Xf { x = -0.1f, y = 1.12f, z = 0.2f }, 4, 3);
            m.Box(0.08f, 0.5f, 0.26f, dark, new Xf { x = 0.42f, y = 0.62f, z = 0, rz = -0.35f }); m.Box(0.08f, 0.5f, 0.26f, dark, new Xf { x = -0.42f, y = 0.62f, z = 0, rz = 0.35f });
            m.Box(0.2f, 0.06f, 0.3f, orange, new Xf { x = 0.17f, y = 0.03f, z = 0.12f }); m.Box(0.2f, 0.06f, 0.3f, orange, new Xf { x = -0.17f, y = 0.03f, z = 0.12f });
            return m;
        }

        static Mesher BuildSpire()           // cluster of ice crystals (lit)
        {
            var m = Mesher.Web();
            int[] cols = { 0x9fdcf5, 0xcdeffd, 0x7ec8ee };
            float[][] spec = { new[] { 0f, 0f, 3.2f, 0.5f, 0.0f, 0.0f }, new[] { 0.9f, 0.3f, 2.2f, 0.38f, 0.35f, 0.15f }, new[] { -0.8f, -0.2f, 2.6f, 0.4f, -0.3f, 0.1f }, new[] { 0.2f, -0.9f, 1.6f, 0.3f, 0.1f, -0.4f }, new[] { -0.3f, 0.9f, 1.3f, 0.3f, 0.2f, 0.4f } };
            for (int i = 0; i < spec.Length; i++)
            {
                float x = spec[i][0], z = spec[i][1], h = spec[i][2], r = spec[i][3], tx = spec[i][4], tz = spec[i][5];
                var top = V(x + tx * h * 0.5f, h, z + tz * h * 0.5f);
                m.Tube(V(x, -0.2f, z), top, r, r * 0.8f, 6, cols[i % 3]);
                m.Cone(r * 0.8f, h * 0.28f, 6, 0xe6f8ff, new Xf { x = top.x + tx * h * 0.07f, y = h + h * 0.12f, z = top.z + tz * h * 0.07f });
            }
            m.Ico(0.9f, 0xe9f4ff, new Xf { y = 0.1f, sy = 0.5f, sx = 1.6f, sz = 1.5f }, 0);
            return m;
        }

        static Mesher BuildLantern()         // unlit: pole + glowing lamp
        {
            var m = Mesher.Web();
            m.Tube(V(0, 0, 0), V(0, 3.4f, 0), 0.1f, 0.08f, 5, 0x3b4262);
            m.Box(0.7f, 0.14f, 0.7f, 0x3b4262, new Xf { y = 3.55f });
            m.Box(0.5f, 0.55f, 0.5f, 0xffe39a, new Xf { y = 3.9f });
            m.Cone(0.45f, 0.3f, 4, 0x3b4262, new Xf { y = 4.3f, ry = Mathf.PI / 4 });
            return m;
        }

        static Mesher BuildChevron()
        {
            var m = Mesher.Web();
            m.Tube(V(-0.9f, 0, 0), V(-0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x3a3f55);
            m.Tube(V(0.9f, 0, 0), V(0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x3a3f55);
            m.Box(2.6f, 1.5f, 0.12f, 0xff7a3a, new Xf { y = 2.0f });
            m.Box(2.6f, 0.12f, 0.14f, 0xffffff, new Xf { y = 2.8f }); m.Box(2.6f, 0.12f, 0.14f, 0xffffff, new Xf { y = 1.2f });
            m.Box(1.2f, 0.2f, 0.16f, 0xfff6e8, new Xf { x = 0.15f, y = 2.28f, z = 0.01f, rz = -0.8f });
            m.Box(1.2f, 0.2f, 0.16f, 0xfff6e8, new Xf { x = 0.15f, y = 1.72f, z = 0.01f, rz = 0.8f });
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
            var t = new Theme { id = "ice", name = "Glacier Bay" };
            t.sky = new SkyDef
            {
                top = 0x161a52, mid = 0x5a4a98, horizon = 0xf0a8c0, bottom = 0x6a5b90,
                sunDir = new Vector3(-0.78f, 0.2f, 0.5f), sunColor = 0xffb98a, sunSize = 0.9994f,
                clouds = new CloudDef { count = 9, minY = 150, maxY = 280, color = 0xffd6e0, shade = 0x9b8cc4 },
            };
            t.fog = new FogDef { color = 0xc7a2c6, near = 110, far = 720 };
            t.light = new LightDef { sunColor = 0xffc8a0, sunIntensity = 2.0f, hemiSky = 0xb4b8ff, hemiGround = 0xf2ecff, hemiIntensity = 1.95f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x717ea0, 0x7a87a8 }, line = 0xeef6ff, center = 0xffd86a,
                kerb = new[] { 0xe8506a, 0xf4f8ff }, wall = new[] { 0xf1f7ff, 0xcfe2f6 }, wallTop = 0xffffff, wallHeight = 1.1f,
                shoulder = new[] { 0xe4edf8, 0xd9e5f3 }, skirt = 0xdfe9f5, rampA = 0x8fe0ff, rampB = 0x57b9ee, rampSide = 0x3a6f9f,
            };
            // raised ice shelf across the bay (deck style, no piles): glassy blue slab with a snow-bank rail
            t.road.styles["shelf"] = new RoadStyle { deck = true, deckA = 0xa6e0f6, deckB = 0x9ddaf2, edge = 0xc9f1ff, rail = 0xeaf6ff, railTop = 0xffffff, fascia = 0x6fb8e0, piles = false, drop = 2.6f };
            // ice-cave floor (palette override): blue ice with glowing kerbs
            t.road.styles["cave"] = new RoadStyle
            {
                asphalt = new[] { 0x74bde6, 0x7cc4ea }, line = 0xe8fbff, center = 0xcdf1ff, kerb = new[] { 0x4fc0ff, 0x7fe6ff }, glowKerb = new[] { 0x5fd8ff, 0xc2f6ff },
                wall = new[] { 0x6ba6d8, 0x5b94cc }, wallTop = 0xbfeaff, shoulder = new[] { 0x8cc9ec, 0x84c2e8 }, skirt = 0x8cc9ec,
            };

            Color seaShallow = Hex.Linear(0x9ccfe2), seaDeep = Hex.Linear(0x14507c), snow = Hex.Linear(0xf3f8ff), snow2 = Hex.Linear(0xc6d6f0), glaze = Hex.Linear(0xcfe5f2), rockC = Hex.Linear(0x6f7890);
            t.terrain = new TerrainTheme
            {
                cell = 5, pad = 120,
                height = (x, z, env) =>
                {
                    float sd = env.Sdf(x, z);
                    if (sd < 0f) return Mathf.Max(-14f, -0.4f + sd * 0.42f);
                    double wx = -x;
                    float coast = Mathf.Min(sd, 22f) * 0.032f;
                    float inland = MathX.Smoothstep(14f, 95f, sd);
                    double h = 0.4 + coast + inland * (env.Fbm(wx * 0.009 + 3, z * 0.009 - 5, 4) - 0.38) * 22;
                    var hills = TrackExtra.Get<List<HillDef>>(env.def.extra, "hills");
                    if (hills != null)
                        foreach (var hl in hills)
                        {
                            double dx = wx - hl.cx, dz = z - hl.cz, d = Math.Sqrt(dx * dx + dz * dz) / hl.r;
                            if (d < 1) { double k = 1 - d * d; h += hl.h * k * k * (0.85 + 0.3 * env.Fbm(wx * 0.03, z * 0.03, 2)); }
                        }
                    return (float)h;
                },
                color = (x, h, z, env) =>
                {
                    float sd = env.Sdf(x, z); double wx = -x;
                    if (h < -0.08f) return ColorOps.Lerp(seaShallow, seaDeep, Mathf.Clamp01(-h / 2.4f));
                    double n = env.Fbm(wx * 0.05 + 9, z * 0.05, 3);
                    Color c = ColorOps.Lerp(snow, snow2, (float)(MathX.Smoothstep(0.35, 0.7, n) * 0.7));
                    c = ColorOps.Lerp(c, glaze, 1f - MathX.Smoothstep(0f, 7f, sd));                          // glazed shoreline
                    double rock = MathX.Smoothstep(11.0, 24.0, h) * MathX.Smoothstep(0.45, 0.65, env.Fbm(wx * 0.021 + 4, z * 0.021, 3));
                    c = ColorOps.Lerp(c, rockC, (float)(rock * 0.8));
                    return ColorOps.OffsetHSL(c, 0f, 0f, (float)(env.Noise(wx * 0.9, z * 0.9) - 0.5) * 0.035f);
                },
            };
            t.water = new WaterDef { level = 0f, shallow = 0x52c9e0, deep = 0x0a3f6e, foam = 0xf4ffff };

            t.props.Add(Rule("pine", 13, 4, 75, 0.85f, 1.6f, r => { r.minH = 0.9f; r.minSd = 5; r.gap = 5; r.clear = 3.8f; r.sink = -0.1f; }));
            t.props.Add(Rule("rock", 3, 3, 55, 0.8f, 2.0f, r => { r.minH = 0.4f; r.gap = 6; r.clear = 3; r.sink = -0.2f; }));
            t.props.Add(Rule("spire", 1.6f, 5, 40, 0.9f, 1.6f, r => { r.minH = 0.6f; r.gap = 10; r.clear = 4; r.sink = -0.1f; }));
            t.props.Add(Rule("igloo", 0.9f, 12, 45, 1.0f, 1.25f, r => { r.minH = 0.8f; r.minSd = 10; r.faceTrack = true; r.gap = 20; r.clear = 9; r.sink = -0.1f; }));
            t.props.Add(Rule("lantern", 3.4f, 0.8f, 1.8f, 1, 1, r => { r.minH = 0.4f; r.gap = 16; r.clear = 0.5f; r.sink = -0.05f; r.bias = 1; r.tilt = 0; }));
            t.props.Add(Rule("berg", 2.6f, 12, 170, 0.8f, 2.2f, r => { r.maxH = -2.0f; r.minH = -9; r.gap = 16; r.clear = 7; r.fixedY = -0.25f; }));
            t.props.Add(Rule("floe", 5, 8, 140, 0.8f, 1.8f, r => { r.maxH = -0.6f; r.minH = -9; r.gap = 8; r.clear = 4; r.fixedY = -0.05f; }));
            t.builders["pine"] = new PropBuilder { make = BuildPine };
            t.builders["rock"] = new PropBuilder { make = BuildRock };
            t.builders["berg"] = new PropBuilder { make = BuildBerg };
            t.builders["floe"] = new PropBuilder { make = BuildFloe };
            t.builders["igloo"] = new PropBuilder { make = BuildIgloo };
            t.builders["penguin"] = new PropBuilder { make = BuildPenguin };
            t.builders["spire"] = new PropBuilder { make = BuildSpire };
            t.builders["lantern"] = new PropBuilder { make = BuildLantern, unlit = true };
            t.builders["chevron"] = new PropBuilder { make = BuildChevron };
            t.decorate = Decorate;
            return t;
        }

        static void Decorate(DecorateContext ctx)
        {
            var group = ctx.group; var track = ctx.track;
            // the sea reflects a bluer sky than the pink horizon (keeps the water from going muddy mauve at grazing angles)
            var sea = group.Find("water");
            if (sea != null) { var mr = sea.GetComponent<MeshRenderer>(); if (mr != null && mr.sharedMaterial != null) DWMaterials.SetColor(mr.sharedMaterial, "_Sky", 0x6f8fd8); }
            var cave = TrackExtra.Get<SpanDef>(track.def.extra, "cave");
            if (cave != null) BuildCave(track, group, cave);
            ctx.updaters.Add(BuildPenguins(ctx));
            ctx.updaters.Add(BuildSky(ctx));
            var snowFx = Kit.Ambient(group, new AmbientOpts { count = 1100, box = new Vector3(80, 40, 80), vel = new Vector3(1.4f, -3.4f, 0.9f), sway = 0.7f, size = 0.2f, colorA = 0xffffff, colorB = 0xdbe9ff, alpha = 0.9f, additive = false, seed = 4 }, "snow");
            ctx.updaters.Add(snowFx.Update);
        }
    }
}
