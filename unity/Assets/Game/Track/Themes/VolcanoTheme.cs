// Theme `volcano` - Cinder Peak (port of src/track/themes/volcano.js): a smoking volcano under a dark red-orange sky with ash haze. Obsidian road with
// glowing edge kerbs and cracks, lava rivers / falls beside the road (carved into the terrain, animated lava ribbons), a lava canyon under the road
// gap, basalt columns, charred trees, embers + falling ash, a smoke plume and crater eruptions (GPU ballistic bombs).
// Track-specific data lives in the track def (Data/Tracks/CinderPeak.cs): terrain.extra["volcano" | "rivers" | "lava"], sections [{ gap: true }]
// (a lava river is carved under every gap automatically).
//   VolcanoTheme.cs        theme data, terrain functions, prop builders
//   VolcanoThemeLava.cs    lava layout (shared by terrain carving / colouring / ribbons) + ribbon meshes
//   VolcanoThemeCrater.cs  crater lake / halo / smoke plume / eruption bombs, road cracks
// COORDINATES: terrain functions run in Unity space but use web numbers: `wx = -x` (see Theme.cs); the volcano centre in the def is a WEB position.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class VolcanoTheme
    {
        static double Hash3(double x, double y, double z) { return Prim.Hash3(x, y, z); }
        static double Rnd(double v) { return Math.Floor(v + 0.5); }      // JS Math.round
        static Vector3[] JitterIco(int detail, float amp, int seed) { return Prim.Jitter(Prim.IcoRaw(1f, detail), amp, seed); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        // a track file without terrain.volcano (custom tracks) must not crash the terrain: fall back to a generic mountain
        static readonly VolcanoDef DefaultVol = new VolcanoDef { cx = 0f, cz = 0f, R = 300f, H = 100f, craterR = 30f, craterDepth = 18f };
        static VolcanoDef Vol(TerrainEnv env) { return TrackExtra.Get<VolcanoDef>(env.def.extra, "volcano") ?? DefaultVol; }

        // ---------------------------------------------------------------- prop builders (web coordinates)
        static Mesher BuildBasalt()
        {
            var m = Mesher.Web();
            float[][] spec = { new[] { 0f, 0f, 4.6f, 0.62f }, new[] { 0.95f, 0.25f, 3.3f, 0.55f }, new[] { -0.85f, 0.5f, 2.6f, 0.5f }, new[] { 0.3f, -1.0f, 3.8f, 0.58f }, new[] { -0.4f, -0.95f, 1.7f, 0.45f }, new[] { 1.5f, -0.7f, 1.9f, 0.48f }, new[] { -1.45f, -0.1f, 1.5f, 0.45f } };
            for (int i = 0; i < spec.Length; i++)
            {
                float x = spec[i][0], z = spec[i][1], h = spec[i][2], r = spec[i][3];
                float tilt = (float)(Hash3(i, 3, 1) - 0.5) * 0.12f;
                m.Cyl(r * 0.96f, r, h, 6, (i & 1) != 0 ? 0x3a3541 : 0x322e39, new Xf { x = x, y = h / 2 - 0.2f, z = z, rx = tilt, rz = tilt * 0.7f, ry = i * 0.5f });
                m.Cyl(r * 0.9f, r * 0.96f, 0.18f, 6, 0x5b5360, new Xf { x = x, y = h - 0.2f + 0.05f, z = z, rx = tilt, rz = tilt * 0.7f, ry = i * 0.5f });
            }
            m.Ico(1.5f, 0x2a262e, new Xf { y = -0.1f, sy = 0.4f, sx = 1.8f, sz = 1.5f }, 0);
            return m;
        }

        static Mesher BuildCharred()
        {
            var m = Mesher.Web();
            int bark = 0x1d1618, bark2 = 0x2c2024;
            m.Tube(V(0, -0.2f, 0), V(0.15f, 3.2f, 0.05f), 0.38f, 0.22f, 6, bark);
            m.Tube(V(0.15f, 3.2f, 0.05f), V(0.05f, 5.2f, -0.1f), 0.22f, 0.07f, 5, bark2);
            float[][] br = { new[] { 1.5f, 2.4f, 0.2f, 2.6f }, new[] { -1.3f, 2.9f, 0.4f, 3.9f }, new[] { 0.6f, 3.6f, -1.3f, 4.4f }, new[] { -0.5f, 4.2f, -0.9f, 5.1f }, new[] { 1.0f, 4.3f, 0.6f, 5.5f } };
            foreach (var b in br)
            {
                float dx = b[0], y0 = b[1], dz = b[2], y1 = b[3]; float ox = 0.1f + dx * 0.08f;
                m.Tube(V(ox, y0, dz * 0.1f), V(ox + dx, y1, dz), 0.12f, 0.03f, 5, bark);
                m.Tube(V(ox + dx, y1, dz), V(ox + dx * 1.4f, y1 + 0.9f, dz * 1.3f), 0.05f, 0.015f, 4, bark2);
            }
            m.Ico(0.7f, 0x2a2024, new Xf { x = 0.8f, y = -0.1f, z = 0.5f, sy = 0.5f }, 0);
            return m;
        }

        static Mesher BuildBoulder()
        {
            var m = Mesher.Web();
            Func<int, int, int, Func<float, float, float, int>> shade = (bse, hi, seed) => (x, y, z) => Hash3(Rnd(x * 3), Rnd(y * 3) + seed, Rnd(z * 3)) > 0.93 ? 0x8a3a18 : y > 0.4f ? hi : bse;
            m.Add(JitterIco(1, 0.55f, 3), new Xf { x = 0, y = 0.6f, z = 0, sx = 1.9f, sy = 1.2f, sz = 1.6f, ry = 0.4f }, shade(0x2c2730, 0x4b4350, 1));
            m.Add(JitterIco(1, 0.5f, 8), new Xf { x = 1.7f, y = 0.35f, z = 0.6f, sx = 1.0f, sy = 0.75f, sz = 1.0f, ry = 1.1f }, shade(0x34303a, 0x554c5a, 2));
            m.Add(JitterIco(0, 0.5f, 5), new Xf { x = -1.4f, y = 0.3f, z = -0.9f, sx = 0.8f, sy = 0.6f, sz = 0.8f }, shade(0x2a262d, 0x483f4c, 3));
            return m;
        }

        static Mesher BuildEmberRock()           // unlit: glowing lava lumps
        {
            var m = Mesher.Web();
            Func<float, float, float, int> col = (x, y, z) => { double h = Hash3(Rnd(x * 4), Rnd(y * 4), Rnd(z * 4)); return h > 0.75 ? 0xffd060 : h > 0.4 ? 0xff7a1c : 0xd6410f; };
            m.Add(JitterIco(1, 0.5f, 11), new Xf { x = 0, y = 0.35f, z = 0, sx = 1.0f, sy = 0.55f, sz = 0.9f }, col);
            m.Add(JitterIco(0, 0.5f, 4), new Xf { x = 0.9f, y = 0.2f, z = 0.4f, sx = 0.55f, sy = 0.35f, sz = 0.5f }, col);
            m.Add(JitterIco(0, 0.5f, 2), new Xf { x = -0.7f, y = 0.18f, z = -0.5f, sx = 0.5f, sy = 0.3f, sz = 0.5f }, col);
            return m;
        }

        static Mesher BuildObsidian()
        {
            var m = Mesher.Web();
            float[][] spec = { new[] { 0f, 0f, 3.4f, 0.55f, 0.0f, 0.1f }, new[] { 0.8f, 0.3f, 2.3f, 0.4f, 0.3f, 0.2f }, new[] { -0.7f, -0.3f, 2.7f, 0.42f, -0.25f, 0.05f }, new[] { 0.1f, -0.9f, 1.7f, 0.32f, 0.1f, -0.3f } };
            for (int i = 0; i < spec.Length; i++)
            {
                float x = spec[i][0], z = spec[i][1], h = spec[i][2], r = spec[i][3], tx = spec[i][4], tz = spec[i][5];
                var top = V(x + tx * h * 0.5f, h, z + tz * h * 0.5f);
                m.Tube(V(x, -0.2f, z), top, r, r * 0.55f, 5, (i & 1) != 0 ? 0x241b36 : 0x1c1530);
                m.Cone(r * 0.55f, h * 0.3f, 5, 0x6a4ea8, new Xf { x = top.x + tx * h * 0.08f, y = h + h * 0.13f, z = top.z + tz * h * 0.08f });
            }
            m.Ico(0.9f, 0x2a2230, new Xf { y = 0.0f, sy = 0.4f, sx = 1.4f, sz = 1.2f }, 0);
            return m;
        }

        static Mesher BuildChevron()
        {
            var m = Mesher.Web();
            m.Tube(V(-0.9f, 0, 0), V(-0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x2a2428);
            m.Tube(V(0.9f, 0, 0), V(0.9f, 1.6f, 0), 0.07f, 0.07f, 5, 0x2a2428);
            m.Box(2.6f, 1.5f, 0.12f, 0xff8a1f, new Xf { y = 2.0f });
            m.Box(2.6f, 0.12f, 0.14f, 0x1a1418, new Xf { y = 2.8f }); m.Box(2.6f, 0.12f, 0.14f, 0x1a1418, new Xf { y = 1.2f });
            m.Box(1.2f, 0.2f, 0.16f, 0x1a1418, new Xf { x = 0.15f, y = 2.28f, z = 0.01f, rz = -0.8f });
            m.Box(1.2f, 0.2f, 0.16f, 0x1a1418, new Xf { x = 0.15f, y = 1.72f, z = 0.01f, rz = 0.8f });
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
            var t = new Theme { id = "volcano", name = "Cinder Peak" };
            t.sky = new SkyDef
            {
                top = 0x1b0b14, mid = 0x6b2218, horizon = 0xff8a3a, bottom = 0x3a1410,
                sunDir = new Vector3(0.55f, 0.22f, -0.75f), sunColor = 0xff7a38, sunSize = 0.9991f,
                clouds = new CloudDef { count = 16, minY = 110, maxY = 240, color = 0x6a4a48, shade = 0x2c1c20 },
            };
            t.fog = new FogDef { color = 0x7a3626, near = 60, far = 480 };
            t.light = new LightDef { sunColor = 0xffa468, sunIntensity = 1.75f, hemiSky = 0xff9a6c, hemiGround = 0x6a3a34, hemiIntensity = 1.55f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x4c4460, 0x544c68 }, line = 0xff9e4a, center = 0xffc462,
                kerb = new[] { 0xff6a1a, 0xffb040 }, glowKerb = new[] { 0xff6418, 0xffa938 },
                wall = new[] { 0x39313b, 0x453a44 }, wallTop = 0x6a4640, wallHeight = 1.2f,
                shoulder = new[] { 0x2c262a, 0x332c30 }, skirt = 0x2a2428, gapEdge = 0x2c2530,
                rampA = 0xff9a30, rampB = 0xd94a14, rampSide = 0x3a1e1a,
            };

            Color c0 = Hex.Linear(0x2d2830), c1 = Hex.Linear(0x5a5252), c2 = Hex.Linear(0x6c3a26), c3 = Hex.Linear(0x1c171c), c4 = Hex.Linear(0xc4501c), c5 = Hex.Linear(0xd8481a), c6 = Hex.Linear(0x7a2a14), c7 = Hex.Linear(0xff6a1a);
            t.terrain = new TerrainTheme
            {
                cell = 5, pad = 130,
                height = (x, z, env) =>
                {
                    var Vd = Vol(env); double wx = -x;
                    double dx = wx - Vd.cx, dz = z - Vd.cz, r = Math.Sqrt(dx * dx + dz * dz);
                    double n = env.Fbm(wx * 0.012 + 4, z * 0.012 - 2, 4);
                    double ang = Math.Atan2(dz, dx);
                    double h = Vd.H * Math.Pow(Math.Max(0, 1 - r / Vd.R), 2.2);
                    h *= 1 + 0.12 * Math.Sin(ang * 11 + n * 6) * MathX.Smoothstep(20.0, 90.0, r);
                    double cr = Vd.craterR;
                    if (r < cr) { double rim = Vd.H * Math.Pow(1 - cr / Vd.R, 2.2); h = rim - Vd.craterDepth * (1 - (r / cr) * (r / cr)); }
                    double plain = 2.5 + (n - 0.45) * 16;
                    h = Math.Max(h, plain) + (n - 0.45) * 7 * MathX.Smoothstep(0.0, 140.0, r);
                    h += 46 * MathX.Smoothstep(Vd.R * 0.92, Vd.R * 1.4, r) * (0.65 + env.Fbm(wx * 0.02, z * 0.02 + 9, 3));   // outer caldera wall
                    return (float)h;
                },
                post = (x, z, h, env, i, d) =>
                {
                    var L = Lava(env);
                    if (L.count == 0) return h;
                    float dist, w; L.Dist(x, z, out dist, out w);
                    if (dist < w * 1.6f + 9f) h -= 3.6f * (1f - MathX.Smoothstep(0f, w * 1.5f + 9f, dist));
                    return h;
                },
                color = (x, h, z, env) =>
                {
                    var Vd = Vol(env); double wx = -x;
                    double dx = wx - Vd.cx, dz = z - Vd.cz, r = Math.Sqrt(dx * dx + dz * dz);
                    double n = env.Fbm(wx * 0.03 + 9, z * 0.03, 3), n2 = env.Noise(wx * 0.4, z * 0.4);
                    Color c = ColorOps.Lerp(c0, c1, (float)(MathX.Smoothstep(0.4, 0.75, n) * 0.8));
                    c = ColorOps.Lerp(c, c2, (float)(MathX.Smoothstep(0.62, 0.8, env.Fbm(wx * 0.02 - 3, z * 0.02 + 1, 3)) * 0.55));
                    c = ColorOps.Lerp(c, c3, MathX.Smoothstep(40f, 130f, h) * 0.5f);
                    double ang = Math.Atan2(dz, dx);
                    double streak = MathX.Smoothstep(0.86, 1.0, Math.Sin(ang * 11 + env.Fbm(wx * 0.012 + 4, z * 0.012 - 2, 4) * 6)) * MathX.Smoothstep(45.0, 120.0, h) * MathX.Smoothstep(Vd.R * 0.9, Vd.R * 0.2, r);
                    c = ColorOps.Lerp(c, c4, (float)(streak * 0.85));
                    if (r < Vd.craterR * 1.3) c = ColorOps.Lerp(c, c5, (float)(0.55 * MathX.Smoothstep(Vd.craterR * 1.3, Vd.craterR, r)));
                    var L = Lava(env);
                    if (L.count > 0)
                    {
                        float dist, w; L.Dist(x, z, out dist, out w);
                        if (dist < w * 1.8f) c = ColorOps.Lerp(c, c6, 0.7f * (1f - MathX.Smoothstep(w * 0.2f, w * 1.8f, dist)));
                        if (dist < w * 0.5f) c = ColorOps.Lerp(c, c7, 0.8f);
                    }
                    return ColorOps.OffsetHSL(c, 0f, 0f, (float)(n2 - 0.5) * 0.05f);
                },
            };
            t.water = null;

            t.props.Add(Rule("basalt", 4.2f, 3, 44, 0.8f, 1.6f, r => { r.minH = 0.5f; r.gap = 8; r.clear = 3.8f; r.sink = -0.1f; r.tilt = 0.06f; }));
            t.props.Add(Rule("charred", 6.5f, 3.5f, 55, 0.8f, 1.5f, r => { r.minH = 0.5f; r.gap = 6; r.clear = 3.2f; r.sink = -0.2f; r.tilt = 0.12f; }));
            t.props.Add(Rule("boulder", 4.2f, 3, 50, 0.8f, 2.2f, r => { r.minH = 0.4f; r.gap = 6; r.clear = 3; r.sink = -0.25f; }));
            t.props.Add(Rule("ember", 3.0f, 3, 30, 0.8f, 1.7f, r => { r.minH = 0.4f; r.gap = 7; r.clear = 3; r.sink = -0.2f; }));
            t.props.Add(Rule("obsidian", 2.0f, 5, 40, 0.9f, 1.7f, r => { r.minH = 0.4f; r.gap = 9; r.clear = 4; r.sink = -0.1f; }));
            t.builders["basalt"] = new PropBuilder { make = BuildBasalt };
            t.builders["charred"] = new PropBuilder { make = BuildCharred, doubleSided = false };
            t.builders["boulder"] = new PropBuilder { make = BuildBoulder };
            t.builders["ember"] = new PropBuilder { make = BuildEmberRock, unlit = true };
            t.builders["obsidian"] = new PropBuilder { make = BuildObsidian };
            t.builders["chevron"] = new PropBuilder { make = BuildChevron };
            t.decorate = Decorate;
            return t;
        }

        static void Decorate(DecorateContext ctx)
        {
            var group = ctx.group;
            BuildLavaRibbons(ctx);
            BuildCrater(ctx);
            BuildRoadCracks(ctx);
            // embers rising + ash drifting down (web wind vectors, x mirrored)
            var embers = Kit.Ambient(group, new AmbientOpts { count = 900, box = new Vector3(90, 36, 90), vel = new Vector3(-1.0f, 2.8f, 0.6f), sway = 1.2f, size = 0.2f, colorA = 0xff8a2a, colorB = 0xffd070, alpha = 0.95f, additive = true, seed = 3 }, "embers");
            var ash = Kit.Ambient(group, new AmbientOpts { count = 700, box = new Vector3(80, 40, 80), vel = new Vector3(0.8f, -1.3f, 0.4f), sway = 0.9f, size = 0.3f, colorA = 0x9a8a86, colorB = 0x5a4c4a, alpha = 0.55f, additive = false, seed = 8 }, "ash");
            ctx.updaters.Add(embers.Update); ctx.updaters.Add(ash.Update);
        }
    }
}
