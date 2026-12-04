// Theme definition + registry (port of src/track/themes.js). To add a theme (jungle, night, volcano, ice, reef), write a file like
// BeachTheme.cs that builds a `Theme` and registers it:
//
//     static class JungleTheme { [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void Register() { Themes.Register(Create()); } ... }
//
// (ThemeRegistry also registers the built-in `beach` theme from its static constructor, so tests / editor code that never run the
// runtime-init hooks still see it; additional themes should register through the RuntimeInitializeOnLoadMethod above AND be touched by
// the code that needs them (Themes.Get("jungle") before the first race) - or simply call Themes.Register from ThemeRegistry's constructor.)
//
// COORDINATES: theme *data* that is a direction / position (sky.sunDir) is written with the web numbers verbatim and converted by the engine.
// Theme *functions* (terrain height / colour, props, decorate) run in UNITY space. env.Noise / env.Fbm work in WEB space: start the function with
// `float wx = -x;` and use wx wherever the web formula used x (fbm(wx * 0.011 + 3, z * 0.011 - 5)) - the terrain then is the exact mirror image of the
// web one (TrackTests checks it numerically). Explicit world coordinates inside functions (river paths, set pieces) must go through Coord.X / Coord.P.
// Prop builders return a Mesher created with Mesher.Web(): their bodies can be copied verbatim from the web builders (see BeachTheme.cs).
//
// Theme shape (colours are sRGB hex ints):
//   sky     { top, mid, horizon, bottom, sunDir{x,y,z}, sunColor, sunSize, clouds{count,minY,maxY,color,shade} | null }
//   fog     { color, near, far }
//   light   { sunColor, sunIntensity, hemiSky, hemiGround, hemiIntensity, shadowExtent }
//   road    { asphalt[2], line, center, kerb[2], wall[2+], wallTop?, wallHeight, jersey?, fence?, shoulder[2], skirt, rampA, rampB, rampSide, styles{ name: RoadStyle } }
//             wall: colours of the 4.5 m wall segments in turn (two for most themes); jersey = sloped concrete-barrier profile; fence = catch fence on top of
//             the walls (FenceDef, null = none, the default); RoadStyle.noFence switches it off for a range
//             RoadStyle with deck = true: planks + rails + piles (pier / bridge / shelf); deck = false: palette override of the road for that range
//   terrain { cell, pad, gapDepth, height(x,z,env), color(x,h,z,env) -> linear Color, post?(x,z,h,env,i,d) }
//             env = TerrainEnv { track, Noise, Fbm, Sdf (land > 0), duneScale, level, grid, rng }
//   water   { level, shallow, deep, foam, build? } | null
//   props   [PropRule { kind, per100, off[2] metres beyond the corridor edge, sides?, minH, maxH, minSd, maxSd, scale[2], tilt, gap, clear, faceTrack, sink, fixedY, bias }]
//   builders { kind: PropBuilder { make() -> Mesher (Web mode), glow?(), doubleSided, cast, unlit } }
//   decorate (optional) (DecorateContext) for anything bespoke; add EnvUpdater delegates to ctx.updaters (called every frame)
//   placeY   (optional) (track, field, x, z) -> the height explicit scenery placements stand on (null = terrain - 0.1)
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public sealed class CloudDef { public int count; public float minY = 110f, maxY = 240f; public int color = 0xffffff, shade = 0xe6eef7; }
    public sealed class SkyDef
    {
        public int top, mid, horizon, bottom = -1; public Vector3 sunDir; public int sunColor = 0xfff2c4; public float sunSize = 0.9992f; public CloudDef clouds;
    }
    public sealed class FogDef { public int color; public float near, far; }
    public sealed class LightDef
    {
        public int sunColor; public float sunIntensity; public int hemiSky, hemiGround; public float hemiIntensity; public float shadowExtent = 60f;
    }

    /// <summary>Road style: deck = true (planks, rails, piles) or a palette override (deck = false; only the set fields override the road palette).</summary>
    public sealed class RoadStyle
    {
        public bool deck;
        public int deckA, deckB, edge, rail, railTop, fascia; public bool piles = true; public float drop = 0.6f; public int[] glowEdge;
        // palette overrides
        public int[] asphalt, kerb, wall, shoulder, glowKerb; public int? line, center, wallTop, skirt, gapEdge;
        /// <summary>No catch fence on this range (when the road has one).</summary>
        public bool noFence;
    }

    /// <summary>Catch fence on top of the walls: posts every `spacing` m up to `height` above the road (the top `lean` m canted over the road), `cables` horizontal cables.</summary>
    public sealed class FenceDef { public float height = 3.5f, spacing = 4.5f, lean = 0.45f; public int cables = 4, post = 0x5c6168, cable = 0x30343a; }

    public sealed class RoadDef
    {
        public int[] asphalt, kerb, wall, shoulder; public int line, center; public int? wallTop; public float wallHeight = 1f; public int skirt = -1;
        public int rampA = 0xffc233, rampB = 0xf08a1c, rampSide = 0x8a4b1f; public int[] glowKerb; public int? gapEdge;
        /// <summary>Jersey barrier profile (sloped foot, 0.75 m wide at the base) instead of the plain 0.45 m wall.</summary>
        public bool jersey;
        /// <summary>Catch fence on the walls (null = none).</summary>
        public FenceDef fence;
        public Dictionary<string, RoadStyle> styles = new Dictionary<string, RoadStyle>();

        /// <summary>This road palette with a style's overrides applied (for palette-override styles).</summary>
        public RoadDef With(RoadStyle s)
        {
            var r = (RoadDef)MemberwiseClone();
            if (s.asphalt != null) r.asphalt = s.asphalt; if (s.kerb != null) r.kerb = s.kerb; if (s.wall != null) r.wall = s.wall; if (s.shoulder != null) r.shoulder = s.shoulder;
            if (s.glowKerb != null) r.glowKerb = s.glowKerb;
            if (s.line.HasValue) r.line = s.line.Value; if (s.center.HasValue) r.center = s.center.Value; if (s.wallTop.HasValue) r.wallTop = s.wallTop;
            if (s.skirt.HasValue) r.skirt = s.skirt.Value; if (s.gapEdge.HasValue) r.gapEdge = s.gapEdge;
            if (s.noFence) r.fence = null;
            return r;
        }
    }

    public sealed class WaterDef
    {
        public float level; public int shallow, deep, foam = 0xffffff;
        public Func<WaterBuildContext, GameObject> build;
    }
    public sealed class WaterBuildContext { public Theme theme; public TerrainField field; public TerrainMeshInfo terrain; public Track track; public Rng rng; public Transform parent; }

    public sealed class PropRule
    {
        public string kind; public float per100 = 4f; public float offMin, offMax; public string sides; public float? minH, maxH, minSd, maxSd;
        public float scaleMin = 1f, scaleMax = 1f, tilt, gap = 3f, clear = 3f, sink; public bool faceTrack; public float? fixedY; public float bias = 1.4f;
    }

    public sealed class PropBuilder
    {
        public Func<Mesher> make; public Func<Mesher> glow; public bool doubleSided, unlit; public bool cast = true;
    }

    public delegate void EnvUpdater(float dt, float time, Camera camera, Vector3 focus, bool hasFocus);

    public sealed class DecorateContext
    {
        public Transform group; public Track track; public TerrainField field; public Theme theme; public Rng rng; public List<EnvUpdater> updaters = new List<EnvUpdater>();
    }

    public sealed class TerrainTheme
    {
        public float cell = 5f, pad = 120f, gapDepth = 9f;
        public Func<float, float, TerrainEnv, float> height;
        /// <summary>Linear vertex colour at (x, h, z).</summary>
        public Func<float, float, float, TerrainEnv, Color> color;
        public Func<float, float, float, TerrainEnv, int, float, float> post;    // (x, z, h, env, i, d) -> h
    }

    public sealed class Theme
    {
        public string id, name;
        /// <summary>Music id for races on this theme; null = "race_" + id.</summary>
        public string music;
        public SkyDef sky; public FogDef fog; public LightDef light; public RoadDef road; public TerrainTheme terrain; public WaterDef water;
        public List<PropRule> props = new List<PropRule>(); public Dictionary<string, PropBuilder> builders = new Dictionary<string, PropBuilder>();
        public Action<DecorateContext> decorate;
        /// <summary>Optional: the height a JSON placement (scenery.placements) stands on at Unity (x, z), e.g. a raised sidewalk; null = terrain height - 0.1 (every theme but city).</summary>
        public Func<Track, TerrainField, float, float, float> placeY;
    }

    public static class Themes
    {
        static readonly Dictionary<string, Theme> map = new Dictionary<string, Theme>();
        static Themes() { Register(BeachTheme.Create()); Register(JungleTheme.Create()); Register(NightTheme.Create()); Register(VolcanoTheme.Create()); Register(IceTheme.Create()); Register(ReefTheme.Create());
            // Postcard Cup themes: one Register line each (minigolf, seaside, redwood)
            Register(SeasideTheme.Create());
            Register(RedwoodTheme.Create());
            Register(MiniGolfTheme.Create());
            Register(CityTheme.Create());          // Track Designer theme (JSON tracks only)
        }
        public static Theme Register(Theme t) { map[t.id] = t; return t; }
        public static Theme Get(string id) { Theme t; if (id != null && map.TryGetValue(id, out t)) return t; return map["beach"]; }
        public static bool Has(string id) { return id != null && map.ContainsKey(id); }
        public static IEnumerable<string> Ids { get { return map.Keys; } }
    }

    /// <summary>Colour helpers matching three.js Color operations (all in LINEAR working space): set(hex), lerp, offsetHSL.</summary>
    public static class ColorOps
    {
        public static Color Lerp(Color a, Color b, float t) { return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, 1f); }
        public static Color OffsetHSL(Color c, float dh, float ds, float dl)
        {
            float r = c.r, g = c.g, b = c.b;
            float max = Mathf.Max(r, g, b), min = Mathf.Min(r, g, b);
            float h = 0, s, l = (min + max) / 2f;
            if (max == min) { s = 0; }
            else
            {
                float d = max - min;
                s = l <= 0.5f ? d / (max + min) : d / (2f - max - min);
                if (max == r) h = (g - b) / d + (g < b ? 6f : 0f);
                else if (max == g) h = (b - r) / d + 2f;
                else h = (r - g) / d + 4f;
                h /= 6f;
            }
            h = ((h + dh) % 1f + 1f) % 1f; s = Mathf.Clamp01(s + ds); l = Mathf.Clamp01(l + dl);
            if (s == 0f) return new Color(l, l, l, 1f);
            float p = l <= 0.5f ? l * (1f + s) : l + s - l * s; float q = 2f * l - p;
            return new Color(Hue(q, p, h + 1f / 3f), Hue(q, p, h), Hue(q, p, h - 1f / 3f), 1f);
        }
        static float Hue(float p, float q, float t)
        {
            if (t < 0f) t += 1f; if (t > 1f) t -= 1f;
            if (t < 1f / 6f) return p + (q - p) * 6f * t;
            if (t < 1f / 2f) return q;
            if (t < 2f / 3f) return p + (q - p) * 6f * (2f / 3f - t);
            return p;
        }
    }
}
