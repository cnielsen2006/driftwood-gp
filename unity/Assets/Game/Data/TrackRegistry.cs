// Track registry (port of src/data/tracks/index.js). Add a track: write a `static TrackDef Create()` data file (web coordinates, see
// TrackDef.cs) and call TrackRegistry.Register(def) from the static constructor below (or from your own [RuntimeInitializeOnLoadMethod]).
// TrackRegistry.List also lists planned tracks with available=false so menus can show the full roster.
using System;
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public sealed class TrackInfo
    {
        public string id, name, theme, cup; public bool available;
    }

    public static class TrackRegistry
    {
        static readonly Dictionary<string, TrackDef> defs = new Dictionary<string, TrackDef>();
        static readonly List<string> order = new List<string>();
        public static readonly List<TrackInfo> List = new List<TrackInfo>
        {
            new TrackInfo { id = "coconut_cove", name = "Coconut Cove", theme = "beach", cup = "sandcastle" },
            new TrackInfo { id = "mossy_ruins", name = "Mossy Ruins", theme = "jungle", cup = "sandcastle" },
            new TrackInfo { id = "lantern_pier", name = "Lantern Pier", theme = "night", cup = "sandcastle" },
            new TrackInfo { id = "cinder_peak", name = "Cinder Peak", theme = "volcano", cup = "tempest" },
            new TrackInfo { id = "glacier_bay", name = "Glacier Bay", theme = "ice", cup = "tempest" },
            new TrackInfo { id = "wreckers_reef", name = "Wrecker's Reef", theme = "reef", cup = "tempest" },
        };

        static TrackRegistry()
        {
            Register(CoconutCove.Create());
            Register(MossyRuins.Create());
            Register(LanternPier.Create());
            // The other three tracks are registered as unavailable (List above, available stays false) until their data + theme are ported:
            //   Register(CinderPeak.Create());  Register(GlacierBay.Create());  Register(WreckersReef.Create());
        }

        public static void Register(TrackDef def)
        {
            if (!defs.ContainsKey(def.id)) order.Add(def.id);
            defs[def.id] = def;
            foreach (var t in List) if (t.id == def.id) t.available = true;
        }

        public static TrackDef Get(string id)
        {
            TrackDef d;
            if (id != null && defs.TryGetValue(id, out d)) return d;
            return defs["coconut_cove"];
        }
        public static bool Has(string id) { return id != null && defs.ContainsKey(id); }
        public static IReadOnlyList<string> Ids { get { return order; } }
        public static TrackInfo Info(string id) { foreach (var t in List) if (t.id == id) return t; return null; }
    }
}
