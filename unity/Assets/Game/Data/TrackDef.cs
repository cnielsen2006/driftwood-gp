// Track definition data (port of the plain-object schema documented at the top of src/track/Track.js).
//
// COORDINATES: track data files are written with the WEB numbers verbatim (x east = driver's left, right-handed) so they can be
// diffed against src/data/tracks/*.js. The engine converts to Unity space ONCE, where it consumes them:
//   - Track (points, bays, placements, clearZones, island e/w) mirrors x -> -x; heading and "lat" semantics are unchanged.
//   - Free-form extras (TrackDef.extra, TerrainDef.extra, HazardDef.extra) are NOT converted: theme / hazard code that reads
//     positions out of them must call Coord.X(x) / Coord.P(x, z) itself.
// Distances `s` are metres along the lap, `lat` is a fraction of the road half-width (-1 left .. +1 right, 0 = centre) unless stated.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    /// <summary>Web-space -> Unity-space helpers (mirror x).</summary>
    public static class Coord
    {
        public static float X(float webX) { return -webX; }
        public static double X(double webX) { return -webX; }
        public static Vector3 P(float x, float y, float z) { return new Vector3(-x, y, z); }
        public static Vector2 P(float x, float z) { return new Vector2(-x, z); }
        /// <summary>Heading / yaw / rotation about Y or Z taken from web data.</summary>
        public static float Angle(float webAngle) { return -webAngle; }
    }

    /// <summary>[x, y, z, roadWidth, bankDegrees]  (bank + leans right).</summary>
    public struct CtrlPoint
    {
        public float x, y, z, w, bank;
        public CtrlPoint(float x, float y, float z, float w, float bank) { this.x = x; this.y = y; this.z = z; this.w = w; this.bank = bank; }
    }

    public sealed class SectionDef
    {
        public float from, to;
        public string style;          // theme.road.styles[style]: deck-type (has deckA) or palette override
        public float? shoulder;       // drivable shoulder override in this range
        public bool elevated;         // raised over water (no terrain under it); style 'pier' is implicitly elevated
        public string surface;        // 'ice' | 'shallow' (CFG.kart.surfaces)
        public bool gap;              // no road: falling = respawn `respawnBack` metres before `from`
        public float respawnBack = 60f;
    }

    public sealed class PadDef { public float s, lat, len = 8f, widthFrac = 0.4f; }
    public sealed class RampDef { public float s, lat, len = 9f, widthFrac = 0.5f, height = 1.4f; }
    public sealed class CoinDef { public float s, lat, spacing = 4f, amp = 0.5f, height = 2.2f; public int count = 5; public string pattern = "line"; }
    public sealed class ItemRowDef { public float s, spread = 0.7f; public int count = 4; }

    /// <summary>Data-only hazard record; type-specific numbers go into `num` / `str` (e.g. period, phase, lat0, lat1, count).</summary>
    public sealed class HazardDef
    {
        public string type; public float s, lat;
        public Dictionary<string, float> num = new Dictionary<string, float>();
        public Dictionary<string, string> str = new Dictionary<string, string>();
        public float Num(string k, float d) { float v; return num.TryGetValue(k, out v) ? v : d; }
        public string Str(string k, string d) { string v; return str.TryGetValue(k, out v) ? v : d; }
    }

    public sealed class IslandDef { public float n = 200, s = 100, e = 200, w = 200, radius = 100, wobble = 10; }
    public sealed class BayDef { public float cx, cz, r; public BayDef(float cx, float cz, float r) { this.cx = cx; this.cz = cz; this.r = r; } }

    public sealed class TerrainDef
    {
        public IslandDef island = new IslandDef();
        public List<BayDef> bays = new List<BayDef>();
        public float dunes = 1f;
        public bool layered;          // the lap crosses over itself (bridge): terrain fits the lower road under it
        public Dictionary<string, object> extra = new Dictionary<string, object>();   // theme-specific (volcano, rivers, lava, hills...), web coordinates
    }

    public sealed class PlacementDef
    {
        public string kind;
        public bool hasAt; public float atX, atZ;     // world position (web coordinates)
        public float s, lat;                          // OR lap distance + metres beyond the corridor edge (+ right)
        public float scale = 1f, rot;                 // rot = web yaw (negated on conversion)
    }

    public sealed class ClearZone { public float x, z, r; public ClearZone(float x, float z, float r) { this.x = x; this.z = z; this.r = r; } }

    public sealed class SceneryDef
    {
        public float density = 1f;
        public Dictionary<string, float> kinds = new Dictionary<string, float>();
        public List<PlacementDef> placements = new List<PlacementDef>();
        public List<ClearZone> clearZones = new List<ClearZone>();
        public int seed = 1;
        public bool signs = true;
    }

    public sealed class TrackDef
    {
        public string id, name, theme = "beach";
        public int laps = 3;
        public float shoulder = 5f;
        public CtrlPoint[] points;
        public List<SectionDef> sections = new List<SectionDef>();
        public List<PadDef> boostPads = new List<PadDef>();
        public List<RampDef> ramps = new List<RampDef>();
        public List<CoinDef> coins = new List<CoinDef>();
        public List<ItemRowDef> itemBoxes = new List<ItemRowDef>();
        public List<HazardDef> hazards = new List<HazardDef>();
        public TerrainDef terrain = new TerrainDef();
        public SceneryDef scenery = new SceneryDef();
        public Dictionary<string, object> extra = new Dictionary<string, object>();   // theme-specific blocks (cave, night, ...), web coordinates
    }
}
