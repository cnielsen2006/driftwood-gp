// Kart / driver / cup roster (ports of src/data/karts.js, drivers.js, cups.js). Colours are sRGB hex ints (0xRRGGBB).
using System;
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    /// <summary>Look of a kart model: body type ("buggy", "roadster", "crab", "truck", "rocket", "rover") and three colours.</summary>
    public sealed class KartStyle
    {
        public string body; public int primary, secondary, accent;
        public KartStyle(string body, int primary, int secondary, int accent) { this.body = body; this.primary = primary; this.secondary = secondary; this.accent = accent; }
    }

    /// <summary>Look of a driver model: skin / outfit / helmet colours and a hat id ("cap", "captain", "visor", "diving", "antenna", "bun", "fullface", "bandana").</summary>
    public sealed class DriverLook
    {
        public int skin, outfit, helmet; public string hat;
        public DriverLook(int skin, int outfit, int helmet, string hat) { this.skin = skin; this.outfit = outfit; this.helmet = helmet; this.hat = hat; }
    }

    public sealed class KartStats { public float speed, accel, handling, weight; }

    public sealed class KartDef
    {
        public string id, name, blurb; public KartStats stats; public int price; public KartStyle style;
    }

    public sealed class AbilityDef { public string id, name, desc; }

    public sealed class DriverDef
    {
        public string id, name, blurb; public DriverLook look; public AbilityDef ability; public int price;
    }

    public sealed class CupUnlock { public string cup; public bool podium; }

    public sealed class CupDef
    {
        public string id, name; public string[] tracks; public CupUnlock unlock;
    }

    public static class Karts
    {
        static KartDef K(string id, string name, string blurb, float sp, float ac, float ha, float we, int price, KartStyle style)
        {
            return new KartDef { id = id, name = name, blurb = blurb, stats = new KartStats { speed = sp, accel = ac, handling = ha, weight = we }, price = price, style = style };
        }
        public static readonly KartDef[] All =
        {
            K("dune_hopper", "Dune Hopper", "A plucky little buggy. Does everything okay.", 5, 6, 6, 4, 0, new KartStyle("buggy", 0xff7a1a, 0xffe08a, 0x2b2b33)),
            K("tide_runner", "Tide Runner", "Light, twitchy and quick off the line.", 4, 9, 8, 2, 1500, new KartStyle("roadster", 0x16b8d9, 0xffffff, 0x0d3b66)),
            K("crab_cruiser", "Crab Cruiser", "Wide, heavy, and very hard to shove around.", 6, 4, 5, 9, 2500, new KartStyle("crab", 0xe63946, 0xffb4a2, 0x3d0c11)),
            K("tiki_truck", "Tiki Truck", "Monster wheels shrug off sand and rough stuff.", 6, 5, 4, 8, 4000, new KartStyle("truck", 0x7cb518, 0xf3de8a, 0x5c3d2e)),
            K("jet_shell", "Jet Shell", "Blistering top speed. Corners like a dropped piano.", 10, 3, 3, 6, 7000, new KartStyle("rocket", 0x9b5de5, 0xf15bb5, 0x1b1b3a)),
            K("moon_skipper", "Moon Skipper", "Prototype rover. Superb at everything, costs a fortune.", 8, 8, 8, 5, 15000, new KartStyle("rover", 0xe9ecef, 0xffd60a, 0x343a40)),
        };
        public static readonly string[] UpgradeKeys = { "speed", "accel", "handling" };
        public const int UpgradeMaxLevel = 4;   // each level adds +0.5 to that stat
        public static int UpgradeCost(int level) { return 400 * (level + 1) * (level + 1); }
        public static KartDef ById(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return All[i];
            return All[0];
        }
    }

    public static class Drivers
    {
        static DriverDef D(string id, string name, string blurb, DriverLook look, string abId, string abName, string abDesc, int price)
        {
            return new DriverDef { id = id, name = name, blurb = blurb, look = look, ability = new AbilityDef { id = abId, name = abName, desc = abDesc }, price = price };
        }
        public static readonly DriverDef[] All =
        {
            D("pepper", "Pepper Okoro", "Garage prodigy. Built her first engine out of a blender.", new DriverLook(0x8d5524, 0xff7a1a, 0xffd60a, "cap"), "overclock", "Overclock", "A long, fierce turbo burn.", 0),
            D("marlow", "Captain Marlow", "Retired lighthouse keeper. Knows every rock on the coast.", new DriverLook(0xf1c27d, 0x0d3b66, 0xffffff, "captain"), "foghorn", "Foghorn", "A blast that spins out everyone nearby.", 0),
            D("koa", "Koa Breaker", "Surfs at dawn, races at noon, naps by two.", new DriverLook(0xc68642, 0x16b8d9, 0xf15bb5, "visor"), "big_wave", "Big Wave", "Ride a wave forward, washing rivals aside.", 1000),
            D("fathom", "Dr. Fathom", "Marine biologist. Never takes the diving helmet off.", new DriverLook(0xe0ac69, 0xb08d57, 0xb08d57, "diving"), "ink_cloud", "Ink Cloud", "Squirts ink over the screens of everyone ahead.", 2000),
            D("zuzu", "ZUZU-9", "A smoothie-stand robot that developed a taste for speed.", new DriverLook(0xbfc9d1, 0x7cb518, 0xbfc9d1, "antenna"), "magnet", "Coin Magnet", "Pulls in coins and steals a rival's item.", 3000),
            D("nana", "Nana Brisa", "Seventy-three. Bakes on weekdays, drifts on weekends.", new DriverLook(0xffdbac, 0xf15bb5, 0x9b5de5, "bun"), "hot_pie", "Hot Pie Barrage", "Lobs three scalding pies down the track.", 4000),
            D("rook", "Rook Tanaka", "Stunt double. Has crashed professionally in forty films.", new DriverLook(0xf1c27d, 0x2b2b33, 0xe63946, "fullface"), "ghost_run", "Ghost Run", "Turns intangible and immune for a few seconds.", 5000),
            D("bibi", "Bibi Lagoon", "Treasure diver with a parrot and a questionable map.", new DriverLook(0x8d5524, 0x2a9d8f, 0xe9c46a, "bandana"), "parrot", "Polly Strike", "A homing parrot pesters the race leader.", 6000),
        };
        public static DriverDef ById(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return All[i];
            return All[0];
        }
        /// <summary>First name, or the second for "Dr." / "Captain" titles (web shortName).</summary>
        public static string ShortName(string n)
        {
            var p = n.Split(' ');
            return (p[0] == "Dr." || p[0] == "Captain") && p.Length > 1 ? p[1] : p[0];
        }
    }

    public static class Cups
    {
        public static readonly CupDef[] All =
        {
            new CupDef { id = "sandcastle", name = "Sandcastle Cup", tracks = new[] { "coconut_cove", "mossy_ruins", "lantern_pier" }, unlock = null },
            new CupDef { id = "tempest", name = "Tempest Cup", tracks = new[] { "cinder_peak", "glacier_bay", "wreckers_reef" }, unlock = new CupUnlock { cup = "sandcastle", podium = true } },
            new CupDef { id = "riptide", name = "Riptide Cup", tracks = new[] { "dune_dash", "firefly_hollow", "moonlit_marina" }, unlock = new CupUnlock { cup = "tempest", podium = true } },
            new CupDef { id = "maelstrom", name = "Maelstrom Cup", tracks = new[] { "ember_gorge", "frostbite_pass", "kraken_shoals" }, unlock = new CupUnlock { cup = "riptide", podium = true } },
            new CupDef { id = "starlight", name = "Starlight Cup", tracks = new[] { "sunset_strand", "temple_tangle", "carnival_quay" }, unlock = new CupUnlock { cup = "maelstrom", podium = true } },
            new CupDef { id = "postcard", name = "Postcard Cup", tracks = new[] { "pocket_putt", "santa_brisa", "redwood_run" }, unlock = new CupUnlock { cup = "starlight", podium = true } },
        };
        public static CupDef ById(string id)
        {
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return All[i];
            return All[0];
        }
        public static CupDef ForTrack(string trackId)
        {
            for (int i = 0; i < All.Length; i++) if (Array.IndexOf(All[i].tracks, trackId) >= 0) return All[i];
            return null;
        }
    }
}
