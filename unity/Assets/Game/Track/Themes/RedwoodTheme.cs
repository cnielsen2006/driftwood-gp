// Theme `redwood` - Redwood Run: the floor of a giant-sequoia grove. Colossal fluted cinnamon-red trunks (6-14 m across, buttressed, their tops lost in a dark canopy and pale mist),
// a packed reddish-brown forest road between mossy log rails, a russet duff floor with fern patches, a ferny creek gully with a small waterfall, god-rays slanting between the trunks.
// Set pieces (see RedwoodThemeSets.cs): carved entrance arch over the start line, a drive-through TUNNEL TREE, a hollow fallen LOG the road tunnels through, a log ramp, the
// cathedral-grove ring of giants round the hairpin + the Grandfather tree, a trestle bridge over the creek, the ranger cabin (a placement), motes, mist and the canopy.
// Section style used by the redwood_run track: 'trestle' (raised timber deck over the gully; elevated section so the creek gully carves under it).
//   RedwoodTheme.cs  theme data, terrain, creek, small prop builders   RedwoodThemeTrees.cs  the sequoia builders + trunk generator   RedwoodThemeSets.cs  decorate / set pieces
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Data
{
    /// <summary>Set-piece positions of the redwood_run track (distances in metres along the lap; the hairpin centre is a WEB position).</summary>
    public sealed class RedwoodDef
    {
        public float archS = -3.5f, treeS = 345f, treeThick = 12f, logFrom = 722f, logTo = 762f, rampS = 592f, bridgeFrom = 975f, bridgeTo = 1030f;
        public float hairX, hairZ, hairR = 32f; public int shafts = 30;
        /// <summary>Track Designer tracks: no named set pieces (arch, tunnel tree, hollow log, log ramp, grove, trestle); only the generic forest.</summary>
        public bool none;
    }

    /// <summary>The creek: a polyline (WEB coordinates) with the depth of its gully under the forest floor at each vertex (fallFrom/fallTo = the vertices of the small waterfall).</summary>
    public sealed class CreekDef
    {
        public float[] x, z, depth; public float half = 1.6f; public int fallFrom = -1, fallTo = -1;
        float[] ux, cum; bool ready;
        void Prep()
        {
            if (ready) return;
            ux = new float[x.Length]; cum = new float[x.Length];
            for (int i = 0; i < x.Length; i++) { ux[i] = -x[i]; if (i > 0) cum[i] = cum[i - 1] + Mathf.Sqrt((ux[i] - ux[i - 1]) * (ux[i] - ux[i - 1]) + (z[i] - z[i - 1]) * (z[i] - z[i - 1])); }
            ready = true;
        }
        public int Count { get { return x.Length; } }
        /// <summary>Vertex i in UNITY space.</summary>
        public Vector2 Pt(int i) { Prep(); return new Vector2(ux[i], z[i]); }
        public float Length { get { Prep(); return cum[cum.Length - 1]; } }
        /// <summary>Point at arc length u (UNITY space x, z) with the gully depth and the unit direction of travel there.</summary>
        public Vector2 PointAtU(float u, out float dep, out Vector2 dir)
        {
            Prep(); int i = 0; u = Mathf.Clamp(u, 0f, cum[cum.Length - 1]);
            while (i < x.Length - 2 && cum[i + 1] < u) i++;
            float l = Mathf.Max(1e-4f, cum[i + 1] - cum[i]), t = Mathf.Clamp01((u - cum[i]) / l);
            dep = depth[i] + (depth[i + 1] - depth[i]) * t; dir = new Vector2(ux[i + 1] - ux[i], z[i + 1] - z[i]).normalized;
            return new Vector2(ux[i] + (ux[i + 1] - ux[i]) * t, z[i] + (z[i + 1] - z[i]) * t);
        }
        /// <summary>Arc length of vertex i.</summary>
        public float CumAt(int i) { Prep(); return cum[i]; }
        /// <summary>Nearest point of the polyline to (px, pz) (UNITY space): distance, arc length of that point, gully depth there.</summary>
        public float Nearest(float px, float pz, out float u, out float dep)
        {
            Prep(); float best = float.MaxValue; u = 0f; dep = 0f;
            for (int i = 0; i < x.Length - 1; i++)
            {
                float ax = ux[i], az = z[i], dx = ux[i + 1] - ax, dz = z[i + 1] - az, l2 = dx * dx + dz * dz; if (l2 < 1e-6f) continue;
                float t = Mathf.Clamp01(((px - ax) * dx + (pz - az) * dz) / l2);
                float qx = ax + dx * t, qz = az + dz * t, d2 = (px - qx) * (px - qx) + (pz - qz) * (pz - qz);
                if (d2 < best) { best = d2; u = cum[i] + Mathf.Sqrt(l2) * t; dep = depth[i] + (depth[i + 1] - depth[i]) * t; }
            }
            return Mathf.Sqrt(best);
        }
    }
}

namespace DriftwoodGP
{
    public static partial class RedwoodTheme
    {
        static double Hash3(double x, double y, double z) { return Prim.Hash3(x, y, z); }
        static float Hf(double a, double b = 0, double c = 0) { return (float)Prim.Hash3(a, b, c); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector3[] JitterIco(int detail, float amp, int seed) { return Prim.Jitter(Prim.IcoRaw(1f, detail), amp, seed); }

        // ---------------------------------------------------------------- palette (sRGB hex)
        static readonly int[] RIDGE = { 0xae603a, 0xb66a40, 0xa45a38, 0xbc7048 };       // sunlit bark ridges
        static readonly int[] FURROW = { 0x8a4228, 0x7e3c26, 0x924a2f };                // shaded furrows
        const int BARK_DARK = 0x4a2a1e, MOSS = 0x5d7a3a, MOSS2 = 0x6f8d42, CHAR = 0x241812, WOOD_CUT = 0xc79a62;
        const int CANOPY_A = 0x0e2216, CANOPY_B = 0x14301f, CANOPY_C = 0x0a1c12;

        // ---------------------------------------------------------------- terrain: the forest floor follows the lap's elevation (ridge / valley), then the creek gully is carved into it
        /// <summary>Smooth ground level around (x, z): the Gaussian-weighted mean of the road heights nearby (log-sum-exp style so it never underflows far from the road).</summary>
        static float Ybar(TerrainEnv env, float x, float z)
        {
            var t = env.track; const int stride = 3; float dmin2 = float.MaxValue;
            for (int i = 0; i < t.N; i += stride) { float dx = t.px[i] - x, dz = t.pz[i] - z, d2 = dx * dx + dz * dz; if (d2 < dmin2) dmin2 = d2; }
            double sw = 0, sy = 0; const float inv = 1f / (75f * 75f);
            for (int i = 0; i < t.N; i += stride) { float dx = t.px[i] - x, dz = t.pz[i] - z, d2 = dx * dx + dz * dz; double w = Math.Exp(-(d2 - dmin2) * inv); sw += w; sy += w * t.py[i]; }
            return (float)(sy / sw);
        }

        static float ForestFloor(TerrainEnv env, float x, float z, out float ybar)
        {
            double wx = -x; ybar = Ybar(env, x, z);
            return ybar - 1.2f + ((float)env.Fbm(wx * 0.011 + 3, z * 0.011 - 5, 4) - 0.45f) * 5.2f + ((float)env.Fbm(wx * 0.045 + 8, z * 0.045 - 2, 3) - 0.5f) * 1.7f;
        }

        static float TerrainHeight(float x, float z, TerrainEnv env)
        {
            float ybar; float h = ForestFloor(env, x, z, out ybar);
            var creek = TrackExtra.Get<CreekDef>(env.def.extra, "creek");
            if (creek != null)
            {
                float u, dep; float d = creek.Nearest(x, z, out u, out dep);
                if (d < 40f)
                {
                    float w0 = 1.8f + dep * 0.35f, bed = ybar - 1.2f - dep;
                    float channel = bed + Mathf.Max(0f, d - w0) * 0.85f;
                    h = d < w0 + 5f ? Mathf.Lerp(h, channel, 1f - MathX.Smoothstep(w0, w0 + 5f, d)) : Mathf.Min(h, channel);
                }
            }
            return h;
        }

        /// <summary>Height of the creek bed at arc length u (the ground level there minus the gully depth).</summary>
        public static float CreekBed(TerrainEnv env, float x, float z, float dep) { return Ybar(env, x, z) - 1.2f - dep; }

        static Color TerrainColor(float x, float h, float z, TerrainEnv env, Color duffA, Color duffB, Color fernC, Color mossC, Color needle, Color wet, Color pebble)
        {
            double wx = -x;
            float n1 = (float)env.Fbm(wx * 0.05 + 9, z * 0.05 + 2, 3), n2 = (float)env.Noise(wx * 0.9, z * 0.9);
            Color c = ColorOps.Lerp(duffA, duffB, MathX.Smoothstep(0.32f, 0.7f, n1));
            c = ColorOps.Lerp(c, needle, (float)MathX.Smoothstep(0.55, 0.75, env.Fbm(wx * 0.11 + 4, z * 0.11 - 7, 2)) * 0.5f);
            float fern = (float)MathX.Smoothstep(0.50, 0.66, env.Fbm(wx * 0.032 + 11, z * 0.032 - 4, 3));
            c = ColorOps.Lerp(c, fernC, fern * 0.8f);
            var creek = TrackExtra.Get<CreekDef>(env.def.extra, "creek");
            if (creek != null)
            {
                float u, dep; float d = creek.Nearest(x, z, out u, out dep);
                if (d < 22f)
                {
                    float w0 = 1.8f + dep * 0.35f;
                    c = ColorOps.Lerp(c, mossC, (1f - MathX.Smoothstep(w0, w0 + 14f, d)) * 0.8f);
                    c = ColorOps.Lerp(c, pebble, (1f - MathX.Smoothstep(w0 - 0.4f, w0 + 1.2f, d)) * 0.65f);
                    c = ColorOps.Lerp(c, wet, (1f - MathX.Smoothstep(0f, w0, d)) * 0.5f);
                }
            }
            return ColorOps.OffsetHSL(c, 0f, 0f, (n2 - 0.5f) * 0.07f);
        }

        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax };
            if (more != null) more(r); return r;
        }

        // ---------------------------------------------------------------- theme
        public static Theme Create()
        {
            var t = new Theme { id = "redwood", name = "Redwood Run", music = "race_jungle" };
            t.sky = new SkyDef
            {
                top = 0x2e4a38, mid = 0x7f9a74, horizon = 0xd3dcb4, bottom = 0xd3dcb4,
                sunDir = new Vector3(-0.34f, 0.74f, 0.58f), sunColor = 0xffeab0, sunSize = 0.99998f, clouds = null,
            };
            t.fog = new FogDef { color = 0xd3dcb4, near = 14, far = 168 };
            t.light = new LightDef { sunColor = 0xfff0c4, sunIntensity = 2.0f, hemiSky = 0xb0d4a8, hemiGround = 0x966a48, hemiIntensity = 1.95f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0xaa6a48, 0xb2724f }, line = 0xc8ad80, center = 0xaa6a48,
                kerb = new[] { 0x6a4a2c, 0x5a4b2a }, wall = new[] { 0x7a5636, 0x4f5c2e }, wallTop = 0x946a3e, wallHeight = 0.9f,
                shoulder = new[] { 0x7a5636, 0x70502f }, skirt = 0x5a4028, rampA = 0xb06c40, rampB = 0x8a4e2e, rampSide = 0x5a3620,
            };
            // trestle bridge: heavy timber deck, log rails, dark fascia, wooden piles (added by the engine) + the bracing built in decorate
            t.road.styles["trestle"] = new RoadStyle { deck = true, deckA = 0xa4603e, deckB = 0x94563a, edge = 0x5a3a24, rail = 0x7a5232, railTop = 0xa87648, fascia = 0x4a2e1e, piles = false, drop = 1.3f };

            Color duffA = Hex.Linear(0x6e4a2e), duffB = Hex.Linear(0x56391f), fernC = Hex.Linear(0x3f6a2c), mossC = Hex.Linear(0x4f6e32), needle = Hex.Linear(0x93653a), wet = Hex.Linear(0x3a2a1a), pebble = Hex.Linear(0x7a7060);
            t.terrain = new TerrainTheme
            {
                cell = 5, pad = 130,
                height = TerrainHeight,
                color = (x, h, z, env) => TerrainColor(x, h, z, env, duffA, duffB, fernC, mossC, needle, wet, pebble),
            };
            t.water = null;

            // giants: three sizes beside the road (diameters ~6-8 / 9-12 / 11-15 m), cheap silhouettes in the haze, a few dead snags
            t.props.Add(Rule("rwSmall", 7.5f, 0.6f, 20, 0.95f, 1.15f, r => { r.gap = 8; r.clear = 5.2f; r.sink = -0.2f; r.bias = 1.1f; }));
            t.props.Add(Rule("rwMid", 6.0f, 3, 44, 0.95f, 1.3f, r => { r.gap = 12; r.clear = 8.2f; r.sink = -0.2f; r.bias = 1.0f; }));
            t.props.Add(Rule("rwMid2", 2.5f, 3, 44, 0.95f, 1.3f, r => { r.gap = 12; r.clear = 8.2f; r.sink = -0.2f; r.bias = 1.0f; r.faceTrack = true; }));
            t.props.Add(Rule("rwBig", 3.6f, 7, 70, 1.0f, 1.3f, r => { r.gap = 17; r.clear = 10.8f; r.sink = -0.2f; r.bias = 1.0f; }));
            t.props.Add(Rule("rwFar", 12f, 40, 135, 0.9f, 1.5f, r => { r.gap = 11; r.clear = 34f; r.sink = -0.5f; r.bias = 1.0f; }));
            t.props.Add(Rule("rwSnag", 0.9f, 8, 55, 0.9f, 1.3f, r => { r.gap = 20; r.clear = 6.5f; r.sink = -0.2f; }));
            // forest floor: fern clumps, sorrel + mushroom litter, mossy boulders, stumps, cut logs, fallen logs, rhododendron
            t.props.Add(Rule("ferns", 30, 0.4f, 26, 1.0f, 1.8f, r => { r.gap = 2.2f; r.clear = 0.6f; r.sink = -0.05f; r.bias = 1.25f; }));
            t.props.Add(Rule("litter", 22, 0.4f, 22, 1.3f, 2.1f, r => { r.gap = 2.5f; r.clear = 0.5f; r.sink = -0.03f; r.bias = 1.3f; }));
            t.props.Add(Rule("boulder", 3.4f, 1.5f, 40, 0.8f, 2.0f, r => { r.gap = 7; r.clear = 1.8f; r.sink = -0.3f; }));
            t.props.Add(Rule("stump", 2.2f, 1.5f, 30, 0.8f, 1.5f, r => { r.gap = 9; r.clear = 2.6f; r.sink = -0.2f; }));
            t.props.Add(Rule("cutlogs", 1.3f, 1.2f, 10, 0.9f, 1.2f, r => { r.gap = 16; r.clear = 1.8f; r.sink = -0.1f; }));
            t.props.Add(Rule("fallen", 1.7f, 2.5f, 36, 0.8f, 1.4f, r => { r.gap = 12; r.clear = 3.4f; r.sink = -0.1f; }));
            t.props.Add(Rule("rhodo", 3.0f, 1.5f, 22, 0.9f, 1.5f, r => { r.gap = 5; r.clear = 1.6f; r.sink = -0.1f; }));
            t.builders["rwSmall"] = new PropBuilder { make = BuildSmall };
            t.builders["rwMid"] = new PropBuilder { make = BuildMid };
            t.builders["rwMid2"] = new PropBuilder { make = BuildMid2, cast = false };
            t.builders["rwBig"] = new PropBuilder { make = BuildBig, cast = false };
            t.builders["rwFar"] = new PropBuilder { make = BuildFar, cast = false };
            t.builders["rwSnag"] = new PropBuilder { make = BuildSnag };
            t.builders["grandfather"] = new PropBuilder { make = BuildGrandfather };
            t.builders["ferns"] = new PropBuilder { make = BuildFerns, doubleSided = true, cast = false };
            t.builders["litter"] = new PropBuilder { make = BuildLitter, doubleSided = true, cast = false };
            t.builders["boulder"] = new PropBuilder { make = BuildBoulder };
            t.builders["stump"] = new PropBuilder { make = BuildStump };
            t.builders["cutlogs"] = new PropBuilder { make = BuildCutLogs };
            t.builders["fallen"] = new PropBuilder { make = BuildFallen };
            t.builders["rhodo"] = new PropBuilder { make = BuildRhodo, cast = false };
            t.builders["cabin"] = new PropBuilder { make = BuildCabin };
            t.builders["chevron"] = new PropBuilder { make = BuildTrailSign };
            t.decorate = Decorate;
            return t;
        }

        // ---------------------------------------------------------------- small prop builders (web coordinates, origin on the ground)
        /// <summary>A leaning fern frond: arching strip from the origin, two-tone about its midrib, lighter at the tip.</summary>
        static void Frond(Mesher m, float ang, float len, float lift, float wid, int dark, int light, int tip)
        {
            const int N = 3; float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang), px = -sa, pz = ca;
            Vector3 prevC = V(0, 0.08f, 0), prevL = prevC, prevR = prevC;
            for (int k = 1; k <= N; k++)
            {
                float t = (float)k / N, r = len * t * 0.92f, y = 0.1f + lift * Mathf.Sin(t * Mathf.PI * 0.85f) * (1f - 0.3f * t) - 0.18f * len * t * t;
                float w = wid * Mathf.Sin(Mathf.PI * (0.18f + 0.82f * t)) * 0.5f;
                var c = V(ca * r, Mathf.Max(0.04f, y), sa * r); var l = c + V(px, 0, pz) * w + V(0, 0.03f, 0); var rr = c - V(px, 0, pz) * w + V(0, 0.03f, 0);
                int cl = k == N ? tip : light, cd = k == N ? tip : dark;
                m.Quad(prevL, prevC, l, c, cl, Vector3.up); m.Quad(prevC, prevR, c, rr, cd, Vector3.up);
                prevC = c; prevL = l; prevR = rr;
            }
        }

        static Mesher BuildFerns()
        {
            var m = Mesher.Web(); int n = 8;
            int[][] pal = { new[] { 0x2f6a2a, 0x3f8035, 0x7fb04a }, new[] { 0x2a5e2a, 0x3a7634, 0x6fa646 }, new[] { 0x36702c, 0x479040, 0x8cbc52 } };
            for (int i = 0; i < n; i++)
            {
                float a = i * (Mathf.PI * 2f / n) + Hf(i, 1) * 0.5f; var p = pal[i % 3];
                Frond(m, a, 1.0f + Hf(i, 2) * 0.55f, 0.55f + Hf(i, 3) * 0.3f, 0.52f, p[0], p[1], p[2]);
            }
            // a second, shorter ring + a few upright young fronds (croziers)
            for (int i = 0; i < 3; i++) Frond(m, i * 2.1f + 0.4f, 0.55f + Hf(i, 5) * 0.2f, 0.7f, 0.4f, 0x356d2c, 0x4a9040, 0x9ccc5c);
            return m;
        }

        static Mesher BuildLitter()           // redwood sorrel (clover leaves), a few mushrooms, twigs
        {
            var m = Mesher.Web();
            for (int i = 0; i < 6; i++)
            {
                float a = Hf(i, 1) * 6.283f, r = 0.25f + Hf(i, 2) * 1.0f, cx = Mathf.Cos(a) * r, cz = Mathf.Sin(a) * r;
                for (int l = 0; l < 3; l++)       // three heart-ish leaflets per stalk
                {
                    float la = l * 2.094f + Hf(i, 3) * 3f, lx = cx + Mathf.Cos(la) * 0.17f, lz = cz + Mathf.Sin(la) * 0.17f;
                    var c = V(lx, 0.16f + Hf(i, 4) * 0.05f, lz); var u = V(Mathf.Cos(la), 0, Mathf.Sin(la)) * 0.15f; var s = V(-Mathf.Sin(la), 0, Mathf.Cos(la)) * 0.12f;
                    int col = (i + l) % 2 == 0 ? 0x5aa83a : 0x78c04a;
                    m.Tri(c, c + u + s, c + u - s, col); m.Tri(c, c - u * 0.5f + s, c + u + s, 0x4a9232); m.Tri(c, c + u - s, c - u * 0.5f - s, 0x4a9232);
                    m.Tri(V(cx, 0.02f, cz), c + u * 0.2f, c - u * 0.3f, 0x3a6a2a);
                }
                if (i % 3 == 0) { var f = V(cx + 0.1f, 0.3f, cz); m.Tri(f, f + V(0.07f, 0.04f, 0.0f), f + V(0.0f, 0.04f, 0.07f), 0xf6f0f2); }
            }
            int[] cap = { 0xd2492a, 0xe5b84a, 0xc9743a };
            for (int i = 0; i < 3; i++)
            {
                float a = 1.1f + i * 2.1f + Hf(i, 9), r = 0.6f + Hf(i, 8) * 0.7f; float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r, h = 0.16f + Hf(i, 7) * 0.12f, cr = 0.15f + Hf(i, 6) * 0.1f;
                m.Cyl(0.035f, 0.05f, h, 5, 0xe9dfc8, new Xf { x = x, y = h / 2, z = z });
                m.Cone(cr, 0.12f + Hf(i, 5) * 0.06f, 6, cap[i], new Xf { x = x, y = h + 0.04f, z = z });
                m.Cyl(cr * 0.9f, cr * 0.9f, 0.015f, 6, 0xf0e4c4, new Xf { x = x, y = h - 0.005f, z = z });
            }
            m.Tube(V(-0.9f, 0.06f, 0.4f), V(-0.3f, 0.05f, 0.7f), 0.03f, 0.025f, 4, 0x5a3c26);
            m.Tube(V(0.8f, 0.05f, -0.5f), V(1.3f, 0.07f, -0.2f), 0.025f, 0.02f, 4, 0x4a3220);
            return m;
        }

        static Mesher BuildBoulder()          // mossy boulder cluster
        {
            var m = Mesher.Web();
            Func<int, int, Func<float, float, float, int>> shade = (bse, top) => (x, y, z) => y > 0.18f ? Kit.Mix(top, MOSS2, Mathf.Clamp01((y - 0.18f) * 1.2f)) : bse;
            m.Add(JitterIco(1, 0.5f, 3), new Xf { y = 0.35f, sx = 1.5f, sy = 0.95f, sz = 1.25f, ry = 0.5f }, shade(0x6e6656, MOSS));
            m.Add(JitterIco(1, 0.5f, 7), new Xf { x = 1.25f, y = 0.18f, z = 0.5f, sx = 0.8f, sy = 0.55f, sz = 0.75f, ry = 1.4f }, shade(0x645d4e, MOSS));
            m.Add(JitterIco(0, 0.5f, 11), new Xf { x = -1.0f, y = 0.14f, z = -0.7f, sx = 0.6f, sy = 0.4f, sz = 0.55f }, shade(0x70685a, MOSS2));
            return m;
        }

        static Mesher BuildStump()            // sawn-off sequoia stump with a ring-patterned top and flared roots
        {
            var m = Mesher.Web(); int n = 10; float R = 1.0f, h = 1.1f;
            for (int k = 0; k < n; k++)
            {
                float a0 = (float)k / n * 6.2832f, a1 = (float)(k + 1) / n * 6.2832f, f0 = 1f + 0.28f * (k % 2 == 0 ? 1f : 0f), f1 = 1f + 0.28f * ((k + 1) % 2 == 0 ? 1f : 0f);
                var b0 = V(Mathf.Sin(a0) * R * 1.25f * f0, -0.15f, Mathf.Cos(a0) * R * 1.25f * f0); var b1 = V(Mathf.Sin(a1) * R * 1.25f * f1, -0.15f, Mathf.Cos(a1) * R * 1.25f * f1);
                var t0 = V(Mathf.Sin(a0) * R, h, Mathf.Cos(a0) * R); var t1 = V(Mathf.Sin(a1) * R, h, Mathf.Cos(a1) * R);
                var mid = (b0 + b1 + t0 + t1) * 0.25f; var o = V(mid.x, 0, mid.z);
                m.Quad(b0, b1, t0, t1, k % 2 == 0 ? 0x8f5236 : 0x6d3b27, o);
                // top: two concentric rings of pale wood
                var c0 = V(Mathf.Sin(a0) * R * 0.62f, h + 0.01f, Mathf.Cos(a0) * R * 0.62f); var c1 = V(Mathf.Sin(a1) * R * 0.62f, h + 0.01f, Mathf.Cos(a1) * R * 0.62f);
                m.Quad(t0, t1, c0, c1, 0xa77a4a, Vector3.up);
                m.Tri(V(0, h + 0.01f, 0), c1, c0, 0xc79a62);
            }
            return m;
        }

        static Mesher BuildCutLogs()          // a little stack of split rounds
        {
            var m = Mesher.Web();
            float[][] spec = { new[] { -0.55f, 0.32f, 0f }, new[] { 0.55f, 0.32f, 0f }, new[] { 0f, 0.92f, 0f }, new[] { -0.2f, 0.32f, 0.85f } };
            for (int i = 0; i < spec.Length; i++)
            {
                float x = spec[i][0], y = spec[i][1], z = spec[i][2];
                m.Cyl(0.32f, 0.32f, 2.2f, 7, i % 2 == 0 ? 0x7f4a2f : 0x92573a, new Xf { x = x, y = y, z = z, rx = Mathf.PI / 2 });
                m.Cyl(0.27f, 0.27f, 0.02f, 7, WOOD_CUT, new Xf { x = x, y = y, z = z + 1.1f, rx = Mathf.PI / 2 });
                m.Cyl(0.27f, 0.27f, 0.02f, 7, 0xb58a56, new Xf { x = x, y = y, z = z - 1.1f, rx = Mathf.PI / 2 });
            }
            return m;
        }

        static Mesher BuildFallen()           // a rotting fallen log, mossy on top
        {
            var m = Mesher.Web();
            m.Cyl(0.7f, 0.82f, 9.0f, 7, 0x6a3f2c, new Xf { y = 0.62f, rz = Mathf.PI / 2 });
            m.Cyl(0.72f, 0.72f, 0.03f, 7, 0xa87c4c, new Xf { x = 4.5f, y = 0.62f, rz = Mathf.PI / 2 });
            for (int i = 0; i < 6; i++)
                m.Ico(0.55f + Hf(i, 1) * 0.3f, i % 2 == 0 ? MOSS : MOSS2, new Xf { x = -3.6f + i * 1.45f + Hf(i, 2) * 0.4f, y = 1.18f + Hf(i, 3) * 0.1f, z = (Hf(i, 4) - 0.5f) * 0.3f, sx = 1.5f, sy = 0.5f, sz = 1.0f }, 0);
            m.Tube(V(-1f, 0.7f, 0.5f), V(-1.4f, 0.3f, 1.4f), 0.14f, 0.07f, 4, 0x5a3624);
            m.Tube(V(2.2f, 0.9f, -0.4f), V(2.5f, 0.45f, -1.2f), 0.12f, 0.06f, 4, 0x5a3624);
            return m;
        }

        static Mesher BuildRhodo()            // rhododendron thicket: dark glossy leaves + pink flower trusses
        {
            var m = Mesher.Web();
            for (int i = 0; i < 6; i++)
            {
                float a = i * 1.05f, r = i == 0 ? 0f : 0.9f + Hf(i, 1) * 0.5f;
                m.Add(JitterIco(0, 0.45f, i + 2), new Xf { x = Mathf.Cos(a) * r, y = 0.9f + Hf(i, 2) * 0.5f, z = Mathf.Sin(a) * r, sx = 1.0f, sy = 0.8f, sz = 1.0f, ry = a }, i % 2 == 0 ? 0x2c5a30 : 0x376a38);
            }
            for (int i = 0; i < 9; i++)
            {
                float a = i * 0.72f + 0.3f, r = 0.7f + Hf(i, 3) * 0.8f;
                m.Ico(0.2f + Hf(i, 4) * 0.08f, i % 3 == 0 ? 0xf0a0c4 : 0xe0709e, new Xf { x = Mathf.Cos(a) * r, y = 1.2f + Hf(i, 5) * 0.6f, z = Mathf.Sin(a) * r }, 0);
            }
            return m;
        }

        static Mesher BuildTrailSign()        // carved wooden arrow board on two posts (the engine puts these on the outside of tight corners; the board's face is the road side)
        {
            var m = Mesher.Web();
            m.Box(0.22f, 2.4f, 0.22f, 0x4e3220, new Xf { x = -0.9f, y = 1.2f }); m.Box(0.22f, 2.4f, 0.22f, 0x4e3220, new Xf { x = 0.9f, y = 1.2f });
            m.Box(2.6f, 1.2f, 0.14f, 0x8a5a34, new Xf { y = 1.95f }); m.Box(2.8f, 0.14f, 0.18f, 0x5a3a22, new Xf { y = 2.6f }); m.Box(2.8f, 0.14f, 0.18f, 0x5a3a22, new Xf { y = 1.3f });
            m.Box(1.4f, 0.2f, 0.16f, 0xf0d9a0, new Xf { x = 0.2f, y = 2.2f, z = 0.01f, rz = -0.7f }); m.Box(1.4f, 0.2f, 0.16f, 0xf0d9a0, new Xf { x = 0.2f, y = 1.7f, z = 0.01f, rz = 0.7f });
            m.Box(1.0f, 0.2f, 0.16f, 0xf0d9a0, new Xf { x = -0.45f, y = 1.95f, z = 0.01f });
            return m;
        }

        // ranger cabin: log walls (stacked rounds), shingled gable roof, stone chimney, porch, lit windows, firewood. ~4 x 7 m footprint, faces +Z (web) = the road when placed with rot 0.
        static Mesher BuildCabin()
        {
            var m = Mesher.Web();
            float W = 8.0f, D = 6.0f, wallH = 3.0f; int courses = 8; float cr = 0.2f, step = wallH / courses;
            m.Box(W + 1.0f, 0.5f, D + 1.0f, 0x5a5348, new Xf { y = 0.15f });                                  // stone footing
            for (int i = 0; i < courses; i++)
            {
                float y = 0.4f + (i + 0.5f) * step * 0.98f; int c = i % 2 == 0 ? 0x7e4c2f : 0x6c3f27;
                m.Cyl(cr, cr, W + 0.6f, 5, c, new Xf { y = y, z = D / 2, rz = Mathf.PI / 2 }); m.Cyl(cr, cr, W + 0.6f, 5, c, new Xf { y = y, z = -D / 2, rz = Mathf.PI / 2 });
                m.Cyl(cr, cr, D + 0.6f, 5, c, new Xf { x = W / 2, y = y, rx = Mathf.PI / 2 }); m.Cyl(cr, cr, D + 0.6f, 5, c, new Xf { x = -W / 2, y = y, rx = Mathf.PI / 2 });
            }
            m.Box(W - 0.2f, wallH, D - 0.2f, 0x4a2c1c, new Xf { y = 0.4f + wallH / 2 });                          // dark core between the log courses
            // gable roof: two sloped slabs + gable ends
            float rise = 2.2f, run = D / 2 + 0.9f, len = Mathf.Sqrt(rise * rise + run * run), ang = Mathf.Atan2(rise, run);
            for (int sd = -1; sd <= 1; sd += 2)
            {
                m.Box(W + 1.6f, 0.2f, len, 0x5c4630, new Xf { y = 0.4f + wallH + rise / 2, z = sd * run / 2, rx = sd * ang });
                for (int r = 0; r < 5; r++)     // shingle courses
                {
                    float f = (r + 0.5f) / 5f;
                    m.Box(W + 1.7f, 0.07f, len / 5f * 0.9f, (r % 2 == 0) ? 0x6e5a3e : 0x5a4a32, new Xf { y = 0.4f + wallH + rise * (1f - f) + 0.12f, z = sd * run * f, rx = sd * ang });
                }
            }
            m.Box(0.3f, 0.3f, W + 1.8f, 0x4a3620, new Xf { y = 0.4f + wallH + rise + 0.1f, rz = 0f, ry = Mathf.PI / 2 });
            for (int sd = -1; sd <= 1; sd += 2) { m.Tri(V(sd * (W / 2 - 0.05f), 0.4f + wallH, -D / 2), V(sd * (W / 2 - 0.05f), 0.4f + wallH, D / 2), V(sd * (W / 2 - 0.05f), 0.4f + wallH + rise, 0), 0x6c3f27); }
            // chimney
            m.Box(1.1f, 5.4f, 1.1f, 0x7a7466, new Xf { x = -W / 2 - 0.2f, y = 2.8f, z = 0.4f }); m.Box(1.4f, 0.3f, 1.4f, 0x5c564a, new Xf { x = -W / 2 - 0.2f, y = 5.6f, z = 0.4f });
            // door + windows (warm light inside), porch
            m.Box(1.1f, 2.1f, 0.18f, 0x3a2416, new Xf { x = 0.8f, y = 1.45f, z = D / 2 + 0.1f });
            for (int sd = -1; sd <= 1; sd += 2) { m.Box(0.95f, 0.85f, 0.14f, 0xffd37a, new Xf { x = sd * 2.2f + (sd > 0 ? 0.2f : -1.3f), y = 1.9f, z = D / 2 + 0.12f }); m.Box(1.15f, 1.05f, 0.1f, 0x3a2416, new Xf { x = sd * 2.2f + (sd > 0 ? 0.2f : -1.3f), y = 1.9f, z = D / 2 + 0.05f }); }
            m.Box(W + 0.4f, 0.18f, 2.0f, 0x8a5c38, new Xf { y = 0.55f, z = D / 2 + 1.2f });
            for (int sd = -1; sd <= 1; sd += 2) m.Tube(V(sd * (W / 2 - 0.3f), 0.5f, D / 2 + 2.0f), V(sd * (W / 2 - 0.3f), 3.3f, D / 2 + 2.0f), 0.17f, 0.15f, 5, 0x6a3f27);
            m.Box(W + 0.6f, 0.22f, 0.3f, 0x5c4630, new Xf { y = 3.4f, z = D / 2 + 2.0f });
            // a bench, a stack of firewood, an axe stump
            m.Box(1.8f, 0.1f, 0.5f, 0x8a6a42, new Xf { x = -2.4f, y = 1.0f, z = D / 2 + 1.5f }); m.Box(0.12f, 0.5f, 0.4f, 0x5a3c26, new Xf { x = -3.1f, y = 0.75f, z = D / 2 + 1.5f }); m.Box(0.12f, 0.5f, 0.4f, 0x5a3c26, new Xf { x = -1.7f, y = 0.75f, z = D / 2 + 1.5f });
            for (int r = 0; r < 3; r++) for (int c = 0; c < 5 - r; c++) m.Cyl(0.17f, 0.17f, 1.1f, 5, (r + c) % 2 == 0 ? 0x8a5232 : 0x76442a, new Xf { x = W / 2 + 0.9f + r * 0.0f, y = 0.4f + r * 0.3f, z = -1.0f + c * 0.36f + r * 0.18f, rz = Mathf.PI / 2 });
            m.Cyl(0.45f, 0.5f, 0.6f, 7, 0x8a5c38, new Xf { x = 3.6f, y = 0.3f, z = D / 2 + 1.8f }); m.Box(0.1f, 0.5f, 0.1f, 0x5a3c26, new Xf { x = 3.6f, y = 0.9f, z = D / 2 + 1.8f });
            return m;
        }
    }
}
