// Theme `seaside` - Santa Brisa: a sunny Californian beach-front mission town in warm late-afternoon light. White stucco houses with red clay-tile roofs, arcades, wrought-iron
// balconies, tall skinny fan palms, magenta bougainvillea, striped awnings and string lights; a Spanish mission with twin bell towers and a courthouse clock tower; a timber
// wharf with weathered shacks over kelp-green water, moored fishing boats and sailboats, sea lions, a cannery row of corrugated warehouses with a covered crossover bridge and a
// small lighthouse on the rocky point. The road was laid on a smooth hill (HBase: y = hill + 1), so the streets climb the slope without embankments.
// Driven by the track def: TrackDef.extra["seaside"] (SeasideDef: zones, rows, set-piece positions, web coordinates / lap distances) and terrain.extra["hills"].
//   SeasideTheme.cs        theme data, terrain, prop rules       SeasideThemeKit.cs   roof / facade helpers + the town building builders
//   SeasideThemeNature.cs  palms, trees, rocks, boats, sea lions  SeasideThemeDeco.cs  decorate: street rows, mission, clock tower, fountain, cannery, wharf, lighthouse
// SPACE: prop builders are WEB space (Mesher.Web(), +Z = the front / the side facing the road); decorate places them in Unity space with AppendTransformed.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Data
{
    /// <summary>A street zone along the lap (metres): what kind of buildings stand there, and on which side (left = -1 = lat negative, right = +1).</summary>
    public sealed class SeasideZone { public float from, to; public string kind = "town"; public bool left = true, right = true; public float minSd = 12f; }
    /// <summary>A line of street props (palm / lamp / cafe / planter) along the lap; side 0 = both sides alternating.</summary>
    public sealed class SeasideRow { public string kind; public float from, to, step = 14f, off = 1.6f, jitter = 0.25f; public int side; }
    /// <summary>A placed object (web x, z; yaw = facing in degrees, 0 = towards +z / south).</summary>
    public sealed class SeasidePlace { public string kind; public float x, z, yaw, scale = 1f; }
    public sealed class SeasideDef
    {
        public float fountainX, fountainZ, missionX, missionZ, clockX, clockZ, lightX, lightZ, crossS;
        public List<SeasideZone> zones = new List<SeasideZone>(); public List<SeasideRow> rows = new List<SeasideRow>(); public List<float> strings = new List<float>();
        public List<SpanDef> platforms = new List<SpanDef>(); public List<float> piers = new List<float>();
        public List<SeasidePlace> boats = new List<SeasidePlace>(), lions = new List<SeasidePlace>();
        /// <summary>Track Designer tracks: no plaza / mission / clock tower / crossover / lighthouse (Santa Brisa's landmarks), only generic scenery.</summary>
        public bool none;
    }
}

namespace DriftwoodGP
{
    public static partial class SeasideTheme
    {
        static float Hash(double a, double b = 0, double c = 0) { return DecoKit.Hash(a, b, c); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static Vector3[] JitterIco(int detail, float amp, int seed) { return Prim.Jitter(Prim.IcoRaw(1f, detail), amp, seed); }

        /// <summary>The smooth coastal slope the town stands on (z = WEB z, y = metres): flat near the sea, rising to the plateau of the mission at z = -110. The track's road height is this + 1.</summary>
        public static float HBase(float zWeb)
        {
            float t = Mathf.Clamp01((125f - zWeb) / 235f);
            return 0.35f + 14.5f * t * t * (3f - 2f * t);
        }

        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax };
            if (more != null) more(r); return r;
        }

        // ---------------------------------------------------------------- theme
        public static Theme Create()
        {
            var beach = BeachTheme.Create();
            var t = new Theme { id = "seaside", name = "Santa Brisa", music = "race_reef" };
            t.sky = new SkyDef
            {
                top = 0x2a72d8, mid = 0x76b6f0, horizon = 0xffe4bc, bottom = 0xf3dcb8,
                sunDir = new Vector3(-0.6f, 0.4f, 0.55f), sunColor = 0xffd9a0, sunSize = 0.9992f,
                clouds = new CloudDef { count = 7, minY = 120, maxY = 250, color = 0xffffff, shade = 0xf4ece6 },
            };
            t.fog = new FogDef { color = 0xf0e0c4, near = 170, far = 940 };
            t.light = new LightDef { sunColor = 0xffd8a2, sunIntensity = 2.5f, hemiSky = 0xbcd8f2, hemiGround = 0xe9c996, hemiIntensity = 1.5f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x5a5862, 0x64616c }, line = 0xf5eedc, center = 0xf3c44a,
                kerb = new[] { 0xc4532d, 0xf8f1e2 }, wall = new[] { 0xf7f0e2, 0xede2cc }, wallTop = 0xc4532d, wallHeight = 0.9f,
                shoulder = new[] { 0xe4d0a6, 0xdbc79c }, skirt = 0xcdb88e, rampA = 0xf2b43a, rampB = 0xd9742b, rampSide = 0x7a4a2a,
            };
            // timber wharf: weathered planks, whitewashed rail (deck styles are implicitly raised over the water)
            t.road.styles["wharf"] = new RoadStyle { deck = true, deckA = 0x9a7f5b, deckB = 0x7a6347, edge = 0x5c4630, rail = 0xe0d6c0, railTop = 0x7a634a, fascia = 0x4a3a28 };
            // mission plaza: ochre pavers, terracotta kerbs
            t.road.styles["plaza"] = new RoadStyle
            {
                asphalt = new[] { 0xcb9772, 0xc08d68 }, line = 0xf6efe0, center = 0xf3d58a, kerb = new[] { 0xf6efe0, 0xc4532d },
                wall = new[] { 0xf7f0e2, 0xede2cc }, wallTop = 0xc4532d, shoulder = new[] { 0xe8d8b4, 0xdfcba2 }, skirt = 0xcdb88e,
            };

            Color seaShallow = Hex.Linear(0xbcc08a), seaDeep = Hex.Linear(0x1b6a58), lawn = Hex.Linear(0x93b552), beachDry = Hex.Linear(0xf2e1b4), beachWet = Hex.Linear(0xcbb88c);
            Color townA = Hex.Linear(0xdcc296), townB = Hex.Linear(0xcdb083), olive = Hex.Linear(0x8c9b4e), gold = Hex.Linear(0xc9b45c), dry = Hex.Linear(0xb59d5c), oakC = Hex.Linear(0x5d7440), rockC = Hex.Linear(0x8a7f6c);
            t.terrain = new TerrainTheme
            {
                cell = 6, pad = 100,
                height = (x, z, env) =>
                {
                    float sd = env.Sdf(x, z);
                    if (sd < 0f) return Mathf.Max(-12f, 0.03f + sd * 0.1f);
                    double wx = -x;
                    double h = HBase(z) - 0.32 * (1.0 - MathX.Smoothstep(0.0, 16.0, sd));
                    TrackCoord tc; double near = Kit.TrackCoords(env, x, z, out tc, 170f) ? tc.clear : 999.0;                 // streets, plaza and set pieces stand on the smooth slope; only the wild hills get lumpy
                    h += (env.Fbm(wx * 0.012 + 3, z * 0.012 - 5, 3) - 0.45) * 2.6 * MathX.Smoothstep(40.0, 130.0, sd) * MathX.Smoothstep(70.0, 170.0, near);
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
                    float sd = env.Sdf(x, z); double wx = -x; Color c;
                    float jit = (float)(env.Noise(wx * 0.9, z * 0.9) - 0.5) * 0.045f;
                    if (h < -0.08f) c = ColorOps.Lerp(seaShallow, seaDeep, Mathf.Clamp01(-h / 3.2f));
                    else
                    {
                        float dRoad = 999f; TrackCoord tc2;
                        if (Kit.TrackCoords(env, x, z, out tc2, 130f)) dRoad = tc2.clear;
                        float town = 1f - MathX.Smoothstep(36f, 120f, dRoad);                      // paving / ochre gardens round the streets, chaparral beyond
                        float n = (float)env.Fbm(wx * 0.04 + 9, z * 0.04, 3), n2 = (float)env.Fbm(wx * 0.017 + 4, z * 0.017 - 2, 3);
                        Color wild = ColorOps.Lerp(olive, gold, MathX.Smoothstep(0.38f, 0.66f, n));
                        wild = ColorOps.Lerp(wild, dry, MathX.Smoothstep(0.5f, 0.75f, n2) * 0.7f);
                        wild = ColorOps.Lerp(wild, oakC, MathX.Smoothstep(0.62f, 0.78f, (float)env.Fbm(wx * 0.06 - 5, z * 0.06 + 7, 2)) * 0.8f);
                        Color pave = ColorOps.Lerp(townA, townB, MathX.Smoothstep(0.35f, 0.7f, n));
                        pave = ColorOps.Lerp(pave, lawn, MathX.Smoothstep(0.56f, 0.7f, (float)env.Fbm(wx * 0.05 + 21, z * 0.05 - 9, 2)) * 0.8f);       // garden lawns between the paving
                        c = ColorOps.Lerp(wild, pave, town);
                        // sand strip along the shore (south side), wet near the water
                        float sand = 1f - MathX.Smoothstep(20f, 46f, sd);
                        if (z > 70f) c = ColorOps.Lerp(c, ColorOps.Lerp(beachWet, beachDry, MathX.Smoothstep(0f, 7f, sd)), sand);
                        // rocky point
                        double px = wx - 205, pz = z - 182, pr = Math.Sqrt(px * px + pz * pz);
                        c = ColorOps.Lerp(c, rockC, (float)(1.0 - MathX.Smoothstep(26.0, 54.0, pr)) * 0.85f);
                    }
                    return ColorOps.OffsetHSL(c, 0f, 0f, jit);
                },
            };
            t.water = new WaterDef { level = 0f, shallow = 0x56c394, deep = 0x125c56, foam = 0xf6fffa };

            // ---- generic scatter (the town itself is built by Decorate: street rows of houses, palms and lamps)
            t.props.Add(Rule("oak", 2.6f, 22, 150, 0.85f, 1.5f, r => { r.minH = 3f; r.minSd = 25; r.gap = 11; r.clear = 6; r.sink = -0.1f; }));
            t.props.Add(Rule("chaparral", 7.5f, 16, 160, 0.8f, 1.6f, r => { r.minH = 4f; r.minSd = 25; r.gap = 5; r.clear = 5; r.sink = -0.15f; r.bias = 1.0f; }));
            t.props.Add(Rule("agave", 1.6f, 10, 90, 0.8f, 1.4f, r => { r.minH = 3f; r.minSd = 22; r.gap = 9; r.clear = 5; r.sink = -0.05f; }));
            t.props.Add(Rule("cypress", 1.4f, 16, 150, 0.9f, 1.5f, r => { r.minH = 0.6f; r.maxH = 3f; r.minSd = 3; r.gap = 14; r.clear = 12; r.sink = -0.1f; r.tilt = 0.08f; }));
            t.props.Add(Rule("cypress", 3.2f, 6, 70, 0.9f, 1.6f, r => { r.minH = 0.5f; r.maxH = 9f; r.minSd = 2; r.maxSd = 30; r.gap = 9; r.clear = 8; r.sink = -0.2f; r.sides = "right"; }));
            t.props.Add(Rule("shoreRock", 3.4f, 4, 60, 0.8f, 1.9f, r => { r.minH = 0.0f; r.maxH = 2.2f; r.maxSd = 12; r.gap = 7; r.clear = 5; r.sink = -0.25f; r.sides = "right"; }));
            t.props.Add(Rule("shoreRock", 0.9f, 10, 120, 0.9f, 2.2f, r => { r.maxH = -0.7f; r.minH = -3.5f; r.gap = 10; r.clear = 10; r.fixedY = -0.35f; r.sides = "right"; }));
            t.props.Add(Rule("buoy", 1.0f, 16, 140, 0.9f, 1.3f, r => { r.maxH = -1.6f; r.minH = -6; r.gap = 12; r.clear = 12; r.fixedY = 0.05f; r.sides = "right"; }));
            t.props.Add(Rule("houseFar", 3.2f, 30, 120, 0.9f, 1.3f, r => { r.minH = 2.5f; r.maxH = 20f; r.minSd = 40; r.faceTrack = true; r.gap = 17; r.clear = 12; r.sink = -0.1f; }));
            t.builders["oak"] = new PropBuilder { make = BuildOak, doubleSided = true }; t.builders["chaparral"] = new PropBuilder { make = BuildChaparral };
            t.builders["agave"] = new PropBuilder { make = BuildAgave, doubleSided = true }; t.builders["cypress"] = new PropBuilder { make = BuildCypress };
            t.builders["shoreRock"] = new PropBuilder { make = BuildShoreRock }; t.builders["buoy"] = beach.builders["buoy"]; t.builders["chevron"] = beach.builders["chevron"]; t.builders["sealion"] = new PropBuilder { make = BuildSeaLionModel };
            t.builders["houseFar"] = new PropBuilder { make = () => BuildCasa(3), doubleSided = true };
            t.decorate = Decorate;
            return t;
        }
    }
}
