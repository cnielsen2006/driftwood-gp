// Driver levels ("tiers"): Novice / Amateur / Pro. One profile-wide setting (SaveSettings.tier) instead of a difficulty picked per race.
//
// A tier is a LADDER, not one fixed difficulty: every race has a campaign stage 0..1 (its track's place in the cup order, first track of the first
// cup = 0, last track of the last cup = 1) and the rivals / assists are blended between the tier's first-race and last-race tune:
//
//   novice    junior  ->  noviceTop   (slow karts, gentle rivals that mostly spare the player; a little quicker and bolder by the last cup)
//   amateur   easy    ->  normal
//   pro       normal  ->  hard        (and the rivals' karts gain upgrade levels along the way, see RivalUpgradeLevel)
//
// The ladders meet end to end, so finishing one tier leads naturally into the next.
//
//   Tiers.Difficulty(tier, trackId)   -> "pro@0.60": a difficulty key Race / AIDriver / Cfg.AI.Get understand like "easy" / "normal" / "hard"
//   Tiers.Tune(tier, stage)           -> the blended AiTune            Tiers.Stage(trackId) -> 0..1
//   Tiers.RivalUpgradeLevel(tier, stage), Tiers.CupBonus(tier), Tiers.Name(tier), Tiers.Label(difficultyKey), Tiers.RecordKey(tier)
using System;
using System.Collections.Generic;
using System.Globalization;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static class Tiers
    {
        public const string Novice = "novice", Amateur = "amateur", Pro = "pro", Default = Amateur;
        public static readonly string[] Ids = { Novice, Amateur, Pro };

        public static bool IsTier(string s) { return s == Novice || s == Amateur || s == Pro; }
        public static string Name(string tier) { return tier == Novice ? "Novice" : tier == Pro ? "Pro" : "Amateur"; }
        public static string Blurb(string tier)
        {
            switch (tier)
            {
                case Novice: return "Slower karts and gentle rivals who go easy on you. For young and first-time racers.";
                case Pro: return "Sharp rivals with tuned karts who use every item. For seasoned racers.";
                default: return "A fair fight. Rivals drift, use items and get tougher cup by cup.";
            }
        }

        static AiTune From(string tier) { return tier == Novice ? Cfg.AI.junior : tier == Pro ? Cfg.AI.normal : Cfg.AI.easy; }
        static AiTune To(string tier) { return tier == Novice ? Cfg.AI.noviceTop : tier == Pro ? Cfg.AI.hard : Cfg.AI.normal; }

        /// <summary>The tune of a tier at a campaign stage (0 = first race of the first cup, 1 = last race of the last cup).</summary>
        public static AiTune Tune(string tier, float stage)
        {
            if (!IsTier(tier)) tier = Default;
            var t = AiTune.Lerp(From(tier), To(tier), Clamp01(stage));
            t.name = Key(tier, stage);
            return t;
        }

        /// <summary>Campaign stage of a track, 0..1 by its place in the cup order. Tracks outside every cup count as mid-campaign.
        /// The ramp runs over the first two cups (the ones the tiers were tuned on); every later cup is raced at the full stage.</summary>
        public static float Stage(string trackId)
        {
            int n = 0, at = -1;
            foreach (var c in Cups.All) foreach (var t in c.tracks) { if (t == trackId) at = n; n++; }
            n = System.Math.Min(n, RampTracks);
            return at < 0 || n < 2 ? 0.5f : System.Math.Min(1f, at / (float)(n - 1));
        }
        const int RampTracks = 6;

        public static string Key(string tier, float stage)
        {
            return tier + "@" + (Math.Round(Clamp01(stage) * 100f) / 100.0).ToString("0.00", CultureInfo.InvariantCulture);
        }

        /// <summary>Difficulty key of a race on that track at that tier.</summary>
        public static string Difficulty(string tier, string trackId) { return Key(IsTier(tier) ? tier : Default, Stage(trackId)); }

        public static bool TryParse(string key, out string tier, out float stage)
        {
            tier = null; stage = 0f;
            int at = key != null ? key.IndexOf('@') : -1; if (at <= 0) return false;
            string t = key.Substring(0, at); if (!IsTier(t)) return false;
            float s; if (!float.TryParse(key.Substring(at + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out s)) return false;
            tier = t; stage = Clamp01(s); return true;
        }

        static readonly Dictionary<string, AiTune> cache = new Dictionary<string, AiTune>();
        /// <summary>The tune of a "tier@stage" key, or null when the string is not one. Cached: the same key always gives the same object.</summary>
        public static AiTune TuneOfKey(string key)
        {
            AiTune t; if (cache.TryGetValue(key, out t)) return t;
            string tier; float stage; if (!TryParse(key, out tier, out stage)) return null;
            t = Tune(tier, stage); cache[key] = t; return t;
        }

        /// <summary>Upgrade level (every stat) of the rivals' karts: none for novices, one level by the second half of the campaign for amateurs,
        /// rising to two for pros. Keeps the garage upgrades worth buying as the cups go on.</summary>
        public static int RivalUpgradeLevel(string tier, float stage)
        {
            int max = tier == Pro ? 2 : tier == Amateur ? 1 : 0;
            return Math.Min(Karts.UpgradeMaxLevel, (int)Math.Floor(Clamp01(stage) * max + 0.5f));
        }

        /// <summary>Multiplier of the cup prize money.</summary>
        public static float CupBonus(string tier) { return tier == Novice ? 0.8f : tier == Pro ? 1.3f : 1f; }

        /// <summary>Display name of a race's difficulty key: "Novice" for "novice@0.40", "Easy" for the plain level names tests and tools use.</summary>
        public static string Label(string difficulty)
        {
            string tier; float stage;
            if (TryParse(difficulty, out tier, out stage)) return Name(tier);
            if (IsTier(difficulty)) return Name(difficulty);
            return string.IsNullOrEmpty(difficulty) ? "" : char.ToUpperInvariant(difficulty[0]) + difficulty.Substring(1);
        }

        /// <summary>Key of a tier's cup records in the save. The save keeps the web game's keys (easy / normal / hard) so profiles stay interchangeable
        /// and trophies won before tiers existed carry over: Easy (and Junior) -> Novice, Normal -> Amateur, Hard -> Pro.</summary>
        public static string RecordKey(string tierOrKey)
        {
            string tier; float stage; if (TryParse(tierOrKey, out tier, out stage)) tierOrKey = tier;
            switch (tierOrKey) { case Novice: case "junior": return "easy"; case Amateur: return "normal"; case Pro: return "hard"; default: return tierOrKey; }
        }

        static float Clamp01(float v) { return v < 0f ? 0f : v > 1f ? 1f : v; }
    }
}
