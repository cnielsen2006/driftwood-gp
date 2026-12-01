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
        public bool custom;          // a Track Designer track (bundled JSON or player made): cup = null, listed after the built-ins
    }

    public static class TrackRegistry
    {
        static readonly Dictionary<string, TrackDef> defs = new Dictionary<string, TrackDef>();
        static readonly List<string> order = new List<string>();
        static readonly HashSet<string> builtIn = new HashSet<string>();     // the ids of the data files above: never replaced or removed
        public static readonly List<TrackInfo> List = new List<TrackInfo>
        {
            new TrackInfo { id = "coconut_cove", name = "Coconut Cove", theme = "beach", cup = "sandcastle" },
            new TrackInfo { id = "mossy_ruins", name = "Mossy Ruins", theme = "jungle", cup = "sandcastle" },
            new TrackInfo { id = "lantern_pier", name = "Lantern Pier", theme = "night", cup = "sandcastle" },
            new TrackInfo { id = "cinder_peak", name = "Cinder Peak", theme = "volcano", cup = "tempest" },
            new TrackInfo { id = "glacier_bay", name = "Glacier Bay", theme = "ice", cup = "tempest" },
            new TrackInfo { id = "wreckers_reef", name = "Wrecker's Reef", theme = "reef", cup = "tempest" },
            new TrackInfo { id = "dune_dash", name = "Dune Dash", theme = "beach", cup = "riptide" },
            new TrackInfo { id = "firefly_hollow", name = "Firefly Hollow", theme = "jungle", cup = "riptide" },
            new TrackInfo { id = "moonlit_marina", name = "Moonlit Marina", theme = "night", cup = "riptide" },
            new TrackInfo { id = "ember_gorge", name = "Ember Gorge", theme = "volcano", cup = "maelstrom" },
            new TrackInfo { id = "frostbite_pass", name = "Frostbite Pass", theme = "ice", cup = "maelstrom" },
            new TrackInfo { id = "kraken_shoals", name = "Kraken Shoals", theme = "reef", cup = "maelstrom" },
            new TrackInfo { id = "sunset_strand", name = "Sunset Strand", theme = "beach", cup = "starlight" },
            new TrackInfo { id = "temple_tangle", name = "Temple Tangle", theme = "jungle", cup = "starlight" },
            new TrackInfo { id = "carnival_quay", name = "Carnival Quay", theme = "night", cup = "starlight" },
            new TrackInfo { id = "pocket_putt", name = "Pocket Putt", theme = "minigolf", cup = "postcard" },
            new TrackInfo { id = "santa_brisa", name = "Santa Brisa", theme = "seaside", cup = "postcard" },
            new TrackInfo { id = "redwood_run", name = "Redwood Run", theme = "redwood", cup = "postcard" },
        };

        static TrackRegistry()
        {
            Register(CoconutCove.Create());
            Register(MossyRuins.Create());
            Register(LanternPier.Create());
            Register(CinderPeak.Create()); Register(GlacierBay.Create()); Register(WreckersReef.Create());
            Register(DuneDash.Create()); Register(FireflyHollow.Create()); Register(MoonlitMarina.Create());
            Register(EmberGorge.Create()); Register(FrostbitePass.Create()); Register(KrakenShoals.Create());
            Register(SunsetStrand.Create()); Register(TempleTangle.Create()); Register(CarnivalQuay.Create());
            // Postcard Cup: one Register line each (PocketPutt, SantaBrisa, RedwoodRun)
            Register(SantaBrisa.Create());
            Register(RedwoodRun.Create());
            Register(PocketPutt.Create());
            foreach (var t in List) builtIn.Add(t.id);
        }

        public static bool IsBuiltIn(string id) { return id != null && builtIn.Contains(id); }

        /// <summary>Track Designer tracks (Designer/CustomTracks.cs): register or fully replace the custom track `def.id`; it is listed after the built-ins with cup = null
        /// (selectable in Quick Race / Time Trial, never in a cup). False (nothing changed) for a built-in id.</summary>
        public static bool RegisterCustom(TrackDef def)
        {
            if (def == null || def.id == null || builtIn.Contains(def.id)) return false;
            if (!defs.ContainsKey(def.id)) order.Add(def.id);
            defs[def.id] = def;
            var info = Info(def.id); if (info == null) { info = new TrackInfo { id = def.id }; List.Add(info); }
            info.name = def.name; info.theme = def.theme; info.cup = null; info.available = true; info.custom = true;
            return true;
        }

        /// <summary>Remove a custom track again. False for built-ins and unknown ids.</summary>
        public static bool Unregister(string id)
        {
            if (id == null || builtIn.Contains(id) || !defs.ContainsKey(id)) return false;
            defs.Remove(id); order.Remove(id); List.RemoveAll(t => t.id == id);
            return true;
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
