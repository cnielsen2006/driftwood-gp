// Item + driver-ability definitions (port of src/data/items.js; data only - behaviour lives in Game/Items/*).
//
//   ItemData.All[i]      ItemDef { id, name, desc, icon, color, weights[8], uses, ai }
//     weights  roulette weight for race positions 1..8 (index 0 = leader). Leaders get defensive items, back markers strong ones.
//     uses     how many times the held item can be fired (triple chili = 3)
//     ai       hints for ItemAI: role, needsAhead / needsBehind (only worth using when a rival is ahead / behind), defensive (AI holds it
//              while leading), holdMax (seconds after which the AI fires it regardless)
//   ItemData.Abilities   keyed by the driver's `ability.id` (Drivers.All[i].ability.id), one use per race
//   ItemData.Roll(position, total, ctx, rng) -> item id (position 1-based; ctx adds sensible rerolls)
using System;
using DriftwoodGP.Data;

namespace DriftwoodGP.Data
{
    public sealed class ItemAiHint
    {
        public string role; public bool needsAhead, needsBehind, defensive; public float holdMax;
    }

    public sealed class ItemDef
    {
        public string id, name, desc, icon; public int color, uses = 1; public float[] weights; public ItemAiHint ai;
    }

    /// <summary>Driver ability as the items system sees it (name / colour / icon / AI role). Not to be confused with Data.AbilityDef (driver roster text).</summary>
    public sealed class AbilityInfo
    {
        public string id, name, icon; public int color; public ItemAiHint ai;
    }

    /// <summary>Inputs of the roulette rerolls (web: ctx of rollItem). rivalsAhead / rivalsBehind &lt; 0 = derive from the position.</summary>
    public struct RollContext
    {
        public int rivalsAhead, rivalsBehind; public bool shielded; public string last;
        public static RollContext Default { get { return new RollContext { rivalsAhead = -1, rivalsBehind = -1 }; } }
    }

    public static class ItemData
    {
        static ItemDef I(string id, string name, string desc, int color, int uses, float[] w, string role, bool needsAhead, bool needsBehind, bool defensive, float holdMax)
        {
            return new ItemDef { id = id, name = name, desc = desc, icon = id, color = color, uses = uses, weights = w, ai = new ItemAiHint { role = role, needsAhead = needsAhead, needsBehind = needsBehind, defensive = defensive, holdMax = holdMax } };
        }

        public static readonly ItemDef[] All =
        {
            I("chili", "Chili Turbo", "A strong boost for 2 seconds.", 0xff4a2a, 1, new float[] { 18, 18, 16, 12, 8, 6, 4, 3 }, "boost", false, false, false, 14),
            I("coconut", "Coconut Cannon", "A fast bouncing coconut. Hold brake to fire backwards.", 0x8a5a2b, 1, new float[] { 20, 18, 16, 14, 10, 8, 6, 4 }, "shoot", false, false, false, 18),
            I("gull", "Homing Gull", "A seagull that chases the racer ahead.", 0xf4f7fb, 1, new float[] { 0, 6, 10, 14, 16, 16, 14, 12 }, "homing", true, false, false, 10),
            I("crab", "Crab Trap", "Dropped behind you. Pinches and stops whoever hits it.", 0xff6a3d, 1, new float[] { 22, 20, 16, 10, 6, 4, 2, 1 }, "trap", false, true, true, 20),
            I("slick", "Sunscreen Slick", "A slippery puddle. Long uncontrolled slide.", 0xffd93d, 1, new float[] { 18, 16, 14, 10, 6, 4, 2, 1 }, "trap", false, true, true, 20),
            I("bubble", "Bubble Shield", "Blocks one hit. Lasts 8 seconds.", 0x7fe3ff, 1, new float[] { 14, 14, 12, 10, 8, 6, 6, 4 }, "shield", false, false, true, 22),
            I("jelly", "Jellyfish Zap", "Shocks every rival nearby and shrinks their speed.", 0xff7ad9, 1, new float[] { 4, 8, 10, 12, 12, 10, 8, 6 }, "area", false, false, false, 14),
            I("storm", "Sandstorm", "Everyone ahead is slowed and half blind for 4 seconds.", 0xe0b25a, 1, new float[] { 0, 2, 6, 10, 12, 14, 16, 16 }, "sweep", true, false, false, 12),
            I("triple", "Triple Chili", "Three small boosts.", 0xff2f6d, 3, new float[] { 4, 6, 10, 14, 16, 18, 20, 22 }, "boost", false, false, false, 20),
            I("anchor", "Anchor Drop", "Targets the leader. A giant anchor falls after a warning.", 0x4a6a8a, 1, new float[] { 0, 2, 4, 6, 10, 14, 18, 24 }, "strike", true, false, false, 6),
        };

        public static readonly string[] Ids = MakeIds();
        static string[] MakeIds() { var a = new string[All.Length]; for (int i = 0; i < a.Length; i++) a[i] = All[i].id; return a; }

        public static ItemDef ById(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < All.Length; i++) if (All[i].id == id) return All[i];
            return null;
        }
        public static int IndexOf(string id) { for (int i = 0; i < All.Length; i++) if (All[i].id == id) return i; return -1; }

        static AbilityInfo A(string id, string name, int color, string role, bool needsAhead)
        {
            return new AbilityInfo { id = id, name = name, icon = id, color = color, ai = new ItemAiHint { role = role, needsAhead = needsAhead } };
        }

        public static readonly AbilityInfo[] Abilities =
        {
            A("overclock", "Overclock", 0xff8a1a, "boost", false),
            A("foghorn", "Foghorn", 0x3b82f6, "area", false),
            A("big_wave", "Big Wave", 0x16b8d9, "sweep", true),
            A("ink_cloud", "Ink Cloud", 0x3a2a6a, "sweep", true),
            A("magnet", "Coin Magnet", 0xe63946, "steal", false),
            A("hot_pie", "Hot Pie Barrage", 0xe98a2b, "shoot", true),
            A("ghost_run", "Ghost Run", 0xb9c6ff, "shield", false),
            A("parrot", "Polly Strike", 0x3ecf5b, "homing", true),
        };

        public static AbilityInfo AbilityById(string id)
        {
            if (id == null) return null;
            for (int i = 0; i < Abilities.Length; i++) if (Abilities[i].id == id) return Abilities[i];
            return null;
        }
        public static AbilityInfo AbilityOfDriver(DriverDef d) { return d != null && d.ability != null ? AbilityById(d.ability.id) : null; }

        /// <summary>
        /// Pick an item for a racer in `position` (1 = leading) of `total`. `rng` returns [0,1). ctx: rivalsAhead / rivalsBehind / shielded / last (previous
        /// item id) - used to reroll useless results (no gull / sandstorm / anchor without somebody ahead, no traps without somebody behind, ...).
        /// </summary>
        public static string Roll(int position, int total, RollContext ctx, Func<double> rng)
        {
            int idx = Math.Min(7, Math.Max(0, (int)Math.Floor((position - 1) / (double)Math.Max(1, total - 1) * 7 + 0.5)));
            int rivalsAhead = ctx.rivalsAhead >= 0 ? ctx.rivalsAhead : position - 1;
            int rivalsBehind = ctx.rivalsBehind >= 0 ? ctx.rivalsBehind : total - position;
            double sum = 0; var w = RollWeights;
            for (int i = 0; i < All.Length; i++)
            {
                var it = All[i]; double x = it.weights[idx];
                if (it.ai.needsAhead && rivalsAhead < 1) x = 0;          // gull / sandstorm / anchor need somebody ahead (never when leading)
                if (it.ai.needsBehind && rivalsBehind < 1) x = 0;
                if (it.id == "bubble" && ctx.shielded) x = 0;
                if (it.id == "jelly" && total < 3) x *= 0.3;
                if (ctx.last != null && it.id == ctx.last) x *= 0.35;     // avoid immediate repeats
                w[i] = x; sum += x;
            }
            if (sum <= 0) return "chili";
            double r = rng() * sum;
            for (int i = 0; i < w.Length; i++) { r -= w[i]; if (r <= 0) return All[i].id; }
            return "chili";
        }
        [ThreadStatic] static double[] rollWeights;
        static double[] RollWeights { get { return rollWeights ?? (rollWeights = new double[All.Length]); } }
    }
}
