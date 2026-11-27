// Free-form track-def blocks used by the Tempest Cup themes (volcano / ice / reef): typed versions of the JS object literals that live in
// TrackDef.extra / TerrainDef.extra. ALL positions in these classes are WEB coordinates (x east = driver's left); theme code converts
// with Coord.X / Coord.P where it needs Unity space. Distances are metres along the lap.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    /// <summary>terrain.volcano { c, R, H, crater {r, depth} }</summary>
    public sealed class VolcanoDef { public float cx, cz, R, H, craterR, craterDepth; }
    /// <summary>terrain.rivers [{ from, to, side (-1 left / volcano side, +1 right), off, w, flow }] - lava rivers parallel to the road.</summary>
    public sealed class LavaRiverDef { public float from, to, off = 11f, w = 5f, flow = 0.35f; public int side; }
    /// <summary>terrain.lava [{ pts: [[x, z], ...], w, fall }] - free lava polylines (web x, z).</summary>
    public sealed class LavaFlowDef { public Vector2[] pts; public float w = 5f; public bool fall; }
    /// <summary>terrain.hills [{ c: [x, z], r, h }]</summary>
    public sealed class HillDef { public float cx, cz, r, h; }
    /// <summary>A range along the lap: ice cave, reef cave / bridge / water sheets.</summary>
    public sealed class SpanDef { public float from, to; }
    public sealed class ShipDef { public float from, to, hullFrom, sternFrom, mastA, mastB; }
    /// <summary>features { ship, cave, bridge, sheets } of wreckers_reef.</summary>
    public sealed class ReefFeatures { public ShipDef ship; public SpanDef cave, bridge; public SpanDef[] sheets; }

    public static class HazardDefExt
    {
        public static HazardDef N(this HazardDef h, string key, float v) { h.num[key] = v; return h; }
        public static HazardDef S(this HazardDef h, string key, string v) { h.str[key] = v; return h; }
    }

    public static class TrackExtra
    {
        public static T Get<T>(Dictionary<string, object> dict, string key) where T : class { object o; return dict != null && dict.TryGetValue(key, out o) ? o as T : null; }
    }
}
