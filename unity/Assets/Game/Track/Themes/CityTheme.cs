// Theme `city` - Downtown GP: a bright midday street circuit laid out through a city by closing off its streets. Dark asphalt with white edge lines and yellow
// centre dashes, concrete gutters, continuous Jersey barriers (plain concrete alternating with painted sponsor segments) right at the road edge under a
// catch fence of thin posts and cables; a raised sidewalk behind the barrier, then street-front buildings on both sides of the whole lap (glass and
// concrete towers, shops with awnings and signs, brick row houses, warehouses, parks, grandstands), closed-off side streets with crosswalks, water-filled
// barriers, tyre stacks, traffic lights and street-name signs, and a skyline of tall blocks on the horizon. Flat paved land, no sea.
// Everything is automatic; TrackDef.extra["city"] (CityDef, the JSON `city` block) only steers it: setback, zones by lap distance, cross streets, skyline.
//   CityTheme.cs           theme data (palette, road styles, fence), terrain, prop rules       CityThemeLayout.cs     the pure lot / street layout (CityPlan, testable headless)
//   CityThemeBuildings.cs  building meshes (towers, shops, row houses, warehouses, stands)     CityThemeProps.cs      street furniture builders + pixel-font sign text
//   CityThemeDeco.cs       decorate: sidewalks, side streets, buildings, parks, banners, overpass piers, skyline (merged + chunked meshes)
// SPACE: every builder here is UNITY space (new Mesher(), local origin on the ground, +z = the front / the side that faces the road, +x = the viewer's left
// when looking at the front); decorate places them with AppendTransformed. Track data (zones, cross streets) is lap distances, so nothing needs Coord.X.
// HEIGHTS: the ground sits 0.25 m under the road near it (terrain.post) and eases to the lap's median road level beyond; the sidewalk is 0.10 m above the
// road (SidewalkUp), so scatter props are lifted by `sink` = 0.33 to stand on it.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Data
{
    /// <summary>A stretch of the lap (metres) with one kind of street front on the left (lat &lt; 0) and / or right side.</summary>
    public sealed class CityZone { public float from, to; public string kind; public bool left = true, right = true; }
    /// <summary>The JSON `city` block (TrackDef.extra["city"]). crossStreets null = automatic, empty = none.</summary>
    public sealed class CityDef
    {
        public static readonly string[] Kinds = { "downtown", "shops", "rowhouses", "warehouse", "park", "grandstand", "open" };
        public const float MinSetback = 2f, MaxSetback = 12f, DefaultShoulder = 1f;
        public float setback = 3f;
        public List<CityZone> zones = new List<CityZone>();
        public List<float> crossStreets;
        public bool skyline = true;
    }
}

namespace DriftwoodGP
{
    public static partial class CityTheme
    {
        /// <summary>Sidewalk surface above the road centre height (the barrier foot sits on it).</summary>
        public const float SidewalkUp = 0.10f, WallThick = 0.45f;
        static float Hash(double a, double b = 0, double c = 0) { return DecoKit.Hash(a, b, c); }
        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static PropRule Rule(string kind, float per100, float offMin, float offMax, float scaleMin, float scaleMax, Action<PropRule> more = null)
        {
            var r = new PropRule { kind = kind, per100 = per100, offMin = offMin, offMax = offMax, scaleMin = scaleMin, scaleMax = scaleMax, sink = 0.33f, clear = 0.5f, bias = 1f };
            if (more != null) more(r); return r;
        }

        // ---------------------------------------------------------------- ground level (cached per track: the median road height of the lap, minus 0.25 m)
        static Track levelTrack; static float levelY;
        public static float Level(Track t)
        {
            if (t == levelTrack) return levelY;
            var ys = new List<float>(); for (int i = 0; i < t.N; i++) if (t.pierW[i] < 0.5f) ys.Add(t.py[i]);
            if (ys.Count == 0) for (int i = 0; i < t.N; i++) ys.Add(t.py[i]);
            ys.Sort(); levelY = ys[ys.Count / 2] - 0.25f; levelTrack = t; return levelY;
        }

        // ---------------------------------------------------------------- theme
        public static Theme Create()
        {
            var beach = BeachTheme.Create();
            var t = new Theme { id = "city", name = "Downtown GP", music = "race_volcano" };
            t.sky = new SkyDef
            {
                top = 0x2f78d2, mid = 0x86bdee, horizon = 0xe4edf2, bottom = 0xcfd6da,
                sunDir = new Vector3(0.42f, 0.78f, 0.38f), sunColor = 0xfff4dc, sunSize = 0.9993f,
                clouds = new CloudDef { count = 9, minY = 140, maxY = 260, color = 0xffffff, shade = 0xe8eef4 },
            };
            t.fog = new FogDef { color = 0xdbe4ea, near = 190, far = 980 };
            t.light = new LightDef { sunColor = 0xfff1d8, sunIntensity = 2.6f, hemiSky = 0xc6dbf0, hemiGround = 0xa09c94, hemiIntensity = 1.45f, shadowExtent = 62f };
            t.road = new RoadDef
            {
                asphalt = new[] { 0x4a4c52, 0x4f5157 }, line = 0xf4f4ee, center = 0xf2c230,
                kerb = new[] { 0x9a9892, 0xb4b2ab },                                                  // concrete gutter; red-white kerbs only with the `kerbs` / `brick` styles
                wall = new[] { 0xd2cdc3, 0x2f6cd4, 0xd2cdc3, 0xd8352c, 0xd2cdc3, 0xf2f0ea, 0xd2cdc3, 0x1f9a5a }, wallTop = 0xe2ded5, wallHeight = 1.1f, jersey = true,
                shoulder = new[] { 0x8e8c87, 0x8a8883 }, skirt = 0xb9b7b0,
                fence = new FenceDef { height = 3.5f, post = 0x5c6168, cable = 0x30343a, spacing = 4.5f, cables = 4, lean = 0.45f },
            };
            // start / finish "yard of bricks": red brick paving, red-white kerbs (the mortar lines are drawn by Decorate)
            t.road.styles["brick"] = new RoadStyle { asphalt = new[] { 0xa3482f, 0x9b432b }, line = 0xf4f0e6, center = 0xa3482f, kerb = new[] { 0xd8352c, 0xf6f4ee } };
            // pit-lane concrete slabs
            t.road.styles["concrete"] = new RoadStyle { asphalt = new[] { 0xbab7af, 0xb3b0a8 }, line = 0xf8f8f2, center = 0x3d4046, kerb = new[] { 0xd8352c, 0xf6f4ee }, shoulder = new[] { 0xa9a69e, 0xa4a199 } };
            // red-white racing kerbs for corner apexes / exits
            t.road.styles["kerbs"] = new RoadStyle { kerb = new[] { 0xd8352c, 0xf6f4ee } };
            // elevated concrete deck: asphalt deck, concrete parapets and fascia, no fence (Decorate adds concrete piers under every elevated city section)
            t.road.styles["overpass"] = new RoadStyle { deck = true, deckA = 0x4c4e54, deckB = 0x4f5157, edge = 0xf4f4ee, rail = 0xc9c5bc, railTop = 0xdedad1, fascia = 0xb0ada5, piles = false, drop = 1.0f, noFence = true };
            // the plain street without the catch fence (open views, e.g. along a park)
            t.road.styles["nofence"] = new RoadStyle { noFence = true };

            Color pave = Hex.Linear(0xb9b6ae), pave2 = Hex.Linear(0xa9a69f), block = Hex.Linear(0x5f6166), block2 = Hex.Linear(0x6c6e72), grass = Hex.Linear(0x6e9a48), grass2 = Hex.Linear(0x5d8a3e);
            t.terrain = new TerrainTheme
            {
                cell = 8f, pad = 380f, gapDepth = 9f,
                height = (x, z, env) => Level(env.track),
                // near the road the ground follows it 0.25 m lower (the sidewalk mesh covers it), easing to the lap's level 25-90 m out; decks and gaps keep the framework's fit
                post = (x, z, h, env, i, d) =>
                {
                    if (i < 0) return h;
                    var tr = env.track; float k = MathX.Smoothstep(0.3f, 0.7f, Mathf.Max(tr.pierW[i], tr.gapW[i]));
                    float near = tr.py[i] - 0.25f - Mathf.Abs(tr.tilt[i]) * tr.hw[i], mine = MathX.Lerp(near, Level(tr), MathX.Smoothstep(tr.corr[i] + 25f, tr.corr[i] + 90f, d));
                    if (d < tr.corr[i] + 2f) mine = Mathf.Min(mine, near);
                    return MathX.Lerp(mine, h, k);
                },
                color = (x, h, z, env) =>
                {
                    double wx = -x; TrackCoord tc; float dRoad = Kit.TrackCoords(env, x, z, out tc, 160f) ? tc.clear : 999f;
                    float n = (float)env.Fbm(wx * 0.02 + 4, z * 0.02 - 7, 3), n2 = (float)env.Fbm(wx * 0.011 - 9, z * 0.011 + 3, 3);
                    Color c = ColorOps.Lerp(block, block2, MathX.Smoothstep(0.35f, 0.7f, n));                             // city-block asphalt and roofs
                    c = ColorOps.Lerp(c, ColorOps.Lerp(grass2, grass, n), MathX.Smoothstep(0.6f, 0.68f, n2) * 0.9f);       // the odd park
                    c = ColorOps.Lerp(c, ColorOps.Lerp(pave, pave2, n), 1f - MathX.Smoothstep(14f, 40f, dRoad));           // pavement and concrete near the street
                    return ColorOps.OffsetHSL(c, 0f, 0f, (float)(env.Noise(wx * 0.7, z * 0.7) - 0.5) * 0.03f);
                },
            };
            t.water = null;

            // ---- sidewalk furniture (offsets are metres beyond the barrier face; the sidewalk is `setback` + 0.45 m wide, at least 2.45)
            t.props.Add(Rule("streetlight", 3.4f, 1.0f, 1.25f, 1f, 1f, r => { r.faceTrack = true; r.gap = 15f; }));
            t.props.Add(Rule("streetTree", 2.6f, 1.55f, 2.05f, 0.85f, 1.2f, r => { r.gap = 9f; }));
            t.props.Add(Rule("hydrant", 0.8f, 0.9f, 1.4f, 1f, 1f, r => { r.gap = 12f; }));
            t.props.Add(Rule("bench", 0.9f, 1.45f, 1.9f, 1f, 1f, r => { r.faceTrack = true; r.gap = 10f; }));
            t.props.Add(Rule("busStop", 0.3f, 1.25f, 1.4f, 1f, 1f, r => { r.faceTrack = true; r.gap = 60f; }));
            t.props.Add(Rule("billboard", 0.35f, 1.2f, 1.5f, 1f, 1f, r => { r.faceTrack = true; r.gap = 50f; }));
            t.props.Add(Rule("trafficLight", 0.3f, 1.0f, 1.2f, 1f, 1f, r => { r.faceTrack = true; r.gap = 40f; }));
            t.props.Add(Rule("tyreStack", 1.0f, 0.75f, 1.0f, 0.9f, 1.1f, r => { r.gap = 14f; r.clear = 0.4f; }));
            t.props.Add(Rule("waterBarrier", 0.8f, 0.85f, 1.05f, 1f, 1f, r => { r.faceTrack = true; r.gap = 14f; r.clear = 0.4f; }));
            t.props.Add(Rule("cone", 1.2f, 0.75f, 1.6f, 0.9f, 1.1f, r => { r.gap = 6f; r.clear = 0.4f; }));
            t.builders["streetlight"] = new PropBuilder { make = BuildStreetlight }; t.builders["streetTree"] = new PropBuilder { make = () => BuildStreetTree(0) };
            t.builders["hydrant"] = new PropBuilder { make = BuildHydrant }; t.builders["bench"] = new PropBuilder { make = BuildBench };
            t.builders["busStop"] = new PropBuilder { make = BuildBusStop, doubleSided = true }; t.builders["billboard"] = new PropBuilder { make = () => BuildBillboard(0) };
            t.builders["trafficLight"] = new PropBuilder { make = BuildTrafficLight }; t.builders["tyreStack"] = new PropBuilder { make = BuildTyreStack };
            t.builders["waterBarrier"] = new PropBuilder { make = BuildWaterBarrier }; t.builders["cone"] = new PropBuilder { make = BuildCone };
            t.builders["parkedCar"] = new PropBuilder { make = () => BuildCar(0) };
            t.builders["chevron"] = beach.builders["chevron"];
            // placement-only kinds built by Decorate (track-aligned, they reserve their footprint in the layout): the generic scatter sees an empty mesh
            foreach (var k in PlacedByDecorate) t.builders[k] = new PropBuilder { make = () => new Mesher() };
            t.decorate = Decorate; t.placeY = PlaceY;
            return t;
        }

        /// <summary>JSON placements stand on the sidewalk (within `setback` + 0.45 m of the barrier face), elsewhere on the ground.</summary>
        static float PlaceY(Track t, TerrainField field, float x, float z)
        {
            var cd = TrackExtra.Get<CityDef>(t.def.extra, "city"); float setback = cd != null && !float.IsNaN(cd.setback) ? Mathf.Clamp(cd.setback, CityDef.MinSetback, CityDef.MaxSetback) : 3f;
            float cl = field.NearestClearance(x, z);
            if (cl >= 0f && cl <= WallThick + setback && field.grid.Nearest(x, z, 60f)) { int i = field.grid.i; var fr = t.FrameAt(i * t.ds); float lat = (x - t.px[i]) * t.rx[i] + (z - t.pz[i]) * t.rz[i]; return t.HeightAt(fr, Mathf.Sign(lat) * fr.hw) + SidewalkUp - 0.02f; }
            return field.Height(x, z) - 0.02f;
        }

        /// <summary>Placement kinds that Decorate builds itself (facing / spanning the road): a grandstand, a single downtown tower, a sponsor banner arch over the road.</summary>
        public static readonly string[] PlacedByDecorate = { "grandstand", "tower", "banner" };
    }
}
