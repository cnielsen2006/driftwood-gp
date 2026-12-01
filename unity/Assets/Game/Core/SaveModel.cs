// Typed save model + codec. Mirrors the web profile in src/core/save.js key for key, so a web save loads here and vice versa:
//
//   { v, coins, owned:{karts[],drivers[]}, selected:{kart,driver}, upgrades:{kartId:{speed,accel,handling}},
//     cups:{cupId:{easy|normal|hard:{best,trophy,plays}}}, unlockedCups[],      (the Novice / Amateur / Pro tiers record under easy / normal / hard)
//     records:{trackId:{race:{bestLap,times:{"1".."9":s}}, tt:{bestLap,time,laps}}},
//     ghosts:{trackId:{v,time,laps,lapTimes[],kart,driver,hz,n,data}},
//     settings:{master,music,sfx,shadows,resScale,quality,autoLevel [+ Unity-only: controlScheme,tiltSensitivity,tiltInvert,tiltCurve[6],buttonRamp,
//               sliderTravel,sliderCurve[6],sliderSide,tier,unlockAll,itemBoxes]},
//     stats:{races,wins,coinsEarned,cups}, created (ms since the Unix epoch) }
//
// SaveCodec.Sanitize(parsedJson) is the port of the web `sanitize`: any parsed value becomes a valid SaveState (unknown ids dropped,
// numbers clamped, free karts / drivers always owned, trophies derived from the best place, ...). It never throws.
using System;
using System.Collections.Generic;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    [Serializable]
    public sealed class SaveSettings
    {
        public float master = 0.8f, music = 0.6f, sfx = 0.9f;
        public bool shadows = true; public float resScale = 1f;
        public string quality = "auto", autoLevel = "high";
        // controls (Unity only; the web save has no such keys and ignores them)
        public string controlScheme = "auto";          // auto | tilt | touch (arrow buttons) | slider | gamepad
        public float tiltSensitivity = 28f;             // device roll (degrees) for full lock
        public bool tiltInvert = false;
        public float[] tiltCurve = ResponseCurve.Default;      // tilt response curve: 3 points { x1,y1, x2,y2, x3,y3 } between (0,0) and (1,1) (SteerMath.cs)
        public float buttonRamp = 0.3f;                 // seconds a held arrow button takes to reach full lock (a tap gives a small turn)
        public float sliderTravel = 70f;                // steering slider: knob travel (panel px) from the centre for full lock
        public float[] sliderCurve = ResponseCurve.Default;    // slider response curve
        public string sliderSide = "left";              // left | right: right puts the slider bottom-right and the action buttons on the left
        // driver level (Unity only): "" until the player has picked one (the menus ask once), then novice | amateur | pro (Tiers.cs)
        public string tier = "";
        // "Unlock everything" (Unity only): every kart, driver and cup is available, without touching what the profile has really earned.
        // Turning it off again returns to the real progress.
        public bool unlockAll = false;
        // item boxes (Unity only): mystery = rainbow "?" crates with a roulette; visible = each box shows the item it holds inside a clear bubble
        public string itemBoxes = "mystery";
    }

    /// <summary>Purchased upgrade levels (0..Karts.UpgradeMaxLevel each) of one kart.</summary>
    public sealed class UpgradeLevels
    {
        public int speed, accel, handling;
        public int Get(string key) { switch (key) { case "speed": return speed; case "accel": return accel; case "handling": return handling; default: return 0; } }
        public void Set(string key, int v) { switch (key) { case "speed": speed = v; break; case "accel": accel = v; break; case "handling": handling = v; break; } }
        public KartUpgrades ToKartUpgrades() { return new KartUpgrades { speed = speed, accel = accel, handling = handling }; }
    }

    /// <summary>Best finishing place of a cup at one difficulty. trophy is derived from best ("gold"/"silver"/"bronze" for 1..3, else null).</summary>
    public sealed class CupRecord { public int best; public string trophy; public int plays; }

    public sealed class RaceRecord
    {
        public double? bestLap;
        public Dictionary<int, double> times = new Dictionary<int, double>();   // lap count (1..9) -> best total time
    }

    public sealed class TimeTrialRecord
    {
        public double? bestLap, time;
        public int laps;                                                        // lap count of `time`; 0 = no time recorded
    }

    public sealed class TrackRecords
    {
        public RaceRecord race = new RaceRecord();
        public TimeTrialRecord tt = new TimeTrialRecord();
    }

    /// <summary>A stored time-trial ghost (see GhostCodec for the sample layout of `data`).</summary>
    public sealed class GhostData
    {
        public int v = 1;
        public double time; public int laps = 3;
        public List<double> lapTimes = new List<double>();
        public string kart = "dune_hopper", driver = "pepper";
        public double hz = 15; public int n; public string data;
        public GhostData Clone()
        {
            var g = (GhostData)MemberwiseClone();
            g.lapTimes = lapTimes != null ? new List<double>(lapTimes) : new List<double>();
            return g;
        }
    }

    public sealed class SaveStats { public int races, wins, coinsEarned, cups; }

    public sealed class SaveState
    {
        public int v = SaveCodec.Version;
        public int coins;
        public List<string> ownedKarts = new List<string>(), ownedDrivers = new List<string>();
        public string selectedKart = "dune_hopper", selectedDriver = "pepper";
        public Dictionary<string, UpgradeLevels> upgrades = new Dictionary<string, UpgradeLevels>();
        public Dictionary<string, Dictionary<string, CupRecord>> cups = new Dictionary<string, Dictionary<string, CupRecord>>();
        public List<string> unlockedCups = new List<string>();
        public Dictionary<string, TrackRecords> records = new Dictionary<string, TrackRecords>();
        public Dictionary<string, GhostData> ghosts = new Dictionary<string, GhostData>();
        public SaveSettings settings = new SaveSettings();
        public SaveStats stats = new SaveStats();
        public long created;
    }

    public static class SaveCodec
    {
        public const int Version = 1;
        public const int MaxTrackIdLength = 40;
        public static readonly string[] Difficulties = { "easy", "normal", "hard" };   // record keys of the Novice / Amateur / Pro tiers (Tiers.RecordKey)
        static readonly string[] LoadKeys = { "easy", "normal", "hard", "junior" };
        public static readonly string[] Trophies = { "gold", "silver", "bronze" };
        static readonly string[] QualityIds = { "auto", "high", "medium", "low" }, LevelIds = { "high", "medium", "low" }, SchemeIds = { "auto", "tilt", "touch", "slider", "gamepad" };

        public static string TrophyFor(int place) { return place >= 1 && place <= 3 ? Trophies[place - 1] : null; }
        public static bool IsKartId(string id) { return Array.Exists(Karts.All, k => k.id == id); }
        public static bool IsDriverId(string id) { return Array.Exists(Drivers.All, d => d.id == id); }
        public static bool IsCupId(string id) { return Array.Exists(Cups.All, c => c.id == id); }
        public static long NowMs() { return DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); }

        /// <summary>A brand-new profile (web defaultState).</summary>
        public static SaveState Default()
        {
            var s = new SaveState { created = NowMs() };
            foreach (var k in Karts.All) if (k.price == 0) s.ownedKarts.Add(k.id);
            foreach (var d in Drivers.All) if (d.price == 0) s.ownedDrivers.Add(d.id);
            s.selectedKart = Karts.All[0].id; s.selectedDriver = Drivers.All[0].id;
            foreach (var c in Cups.All) if (c.unlock == null) s.unlockedCups.Add(c.id);
            return s;
        }

        // ------------------------------------------------------------------ small helpers
        static Dictionary<string, object> Obj(object o) { return o as Dictionary<string, object>; }
        static object Get(Dictionary<string, object> d, string key) { object v; return d != null && d.TryGetValue(key, out v) ? v : null; }
        /// <summary>Web `num`: a finite JSON number clamped to lo..hi, else the default.</summary>
        static bool AsDouble(object v, out double x)
        {
            x = 0;
            if (v is double) x = (double)v; else if (v is int) x = (int)v; else if (v is long) x = (long)v; else if (v is float) x = (float)v; else return false;
            return !double.IsNaN(x) && !double.IsInfinity(x);
        }
        static double Num(object v, double def, double lo, double hi)
        {
            double x; if (AsDouble(v, out x)) return Math.Min(hi, Math.Max(lo, x));
            return def;
        }
        static int Int(object v, double def, double lo, double hi) { return (int)Math.Floor(Num(v, def, lo, hi)); }
        /// <summary>Web `posOrNull`: a finite number greater than 0, else null.</summary>
        static double? PosOrNull(object v)
        {
            double x; if (AsDouble(v, out x) && x > 0) return x;
            return null;
        }
        static void AddIds(List<string> target, object src, Func<string, bool> valid)
        {
            var l = src as List<object>; if (l == null) return;
            foreach (var o in l) { var id = o as string; if (id != null && valid(id) && !target.Contains(id)) target.Add(id); }
        }
        static float F(float v, float def, float lo, float hi)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return def;
            return v < lo ? lo : v > hi ? hi : v;
        }

        public const float ButtonRampMin = 0.05f, ButtonRampMax = 1f, SliderTravelMin = 40f, SliderTravelMax = 120f;

        /// <summary>A stored response curve (JSON list of 6 numbers) -> float[]; null when it is not that shape (SanitizeSettings then uses the default).</summary>
        static float[] Curve(object v)
        {
            var l = v as List<object>; if (l == null || l.Count != ResponseCurve.Count * 2) return null;
            var r = new float[l.Count];
            for (int i = 0; i < l.Count; i++) { double x; if (!AsDouble(l[i], out x)) return null; r[i] = (float)x; }
            return r;
        }
        static List<object> CurveObj(float[] p) { var l = new List<object>(); foreach (var x in ResponseCurve.Sanitize(p)) l.Add(x); return l; }

        /// <summary>Clamp / validate a SaveSettings in place (web sanitize rules + the Unity-only control settings). Returns the same object.</summary>
        public static SaveSettings SanitizeSettings(SaveSettings s)
        {
            if (s == null) return new SaveSettings();
            var d = new SaveSettings();
            s.master = F(s.master, d.master, 0f, 1f); s.music = F(s.music, d.music, 0f, 1f); s.sfx = F(s.sfx, d.sfx, 0f, 1f);
            if (!(s.resScale == 0.5f || s.resScale == 0.75f || s.resScale == 1f)) s.resScale = 1f;
            if (Array.IndexOf(QualityIds, s.quality) < 0) s.quality = "auto";
            if (Array.IndexOf(LevelIds, s.autoLevel) < 0) s.autoLevel = "high";
            if (Array.IndexOf(SchemeIds, s.controlScheme) < 0) s.controlScheme = "auto";
            s.tiltSensitivity = F(s.tiltSensitivity, d.tiltSensitivity, 10f, 60f);
            s.tiltCurve = ResponseCurve.Sanitize(s.tiltCurve); s.sliderCurve = ResponseCurve.Sanitize(s.sliderCurve);
            s.buttonRamp = F(s.buttonRamp, d.buttonRamp, ButtonRampMin, ButtonRampMax); s.sliderTravel = F(s.sliderTravel, d.sliderTravel, SliderTravelMin, SliderTravelMax);
            if (s.sliderSide != "left" && s.sliderSide != "right") s.sliderSide = "left";
            if (s.itemBoxes != "visible") s.itemBoxes = "mystery";
            if (!Tiers.IsTier(s.tier)) s.tier = "";
            return s;
        }

        // ------------------------------------------------------------------ sanitize (parsed JSON -> SaveState)
        /// <summary>Port of the web `sanitize`. `parsed` is whatever MiniJson.Parse returned (anything that is not an object gives the defaults).</summary>
        public static SaveState Sanitize(object parsed)
        {
            var s = Default();
            var raw = Obj(parsed);
            if (raw == null) return s;
            s.coins = Int(Get(raw, "coins"), 0, 0, 1e9);

            var rawSettings = Obj(Get(raw, "settings")); bool unlockAll = rawSettings != null && Get(rawSettings, "unlockAll") is bool && (bool)Get(rawSettings, "unlockAll");
            var owned = Obj(Get(raw, "owned"));
            if (owned != null) { AddIds(s.ownedKarts, Get(owned, "karts"), IsKartId); AddIds(s.ownedDrivers, Get(owned, "drivers"), IsDriverId); }
            var sel = Obj(Get(raw, "selected"));
            if (sel != null)
            {
                var k = Get(sel, "kart") as string; if (k != null && (s.ownedKarts.Contains(k) || (unlockAll && IsKartId(k)))) s.selectedKart = k;
                var d = Get(sel, "driver") as string; if (d != null && (s.ownedDrivers.Contains(d) || (unlockAll && IsDriverId(d)))) s.selectedDriver = d;
            }

            var ups = Obj(Get(raw, "upgrades"));
            if (ups != null)
                foreach (var kv in ups)
                {
                    var u = Obj(kv.Value);
                    if (u == null || !IsKartId(kv.Key)) continue;
                    var lv = new UpgradeLevels();
                    foreach (var key in Karts.UpgradeKeys) lv.Set(key, Int(Get(u, key), 0, 0, Karts.UpgradeMaxLevel));
                    s.upgrades[kv.Key] = lv;
                }

            var cups = Obj(Get(raw, "cups"));
            if (cups != null)
                foreach (var kv in cups)
                {
                    var c = Obj(kv.Value);
                    if (c == null || !IsCupId(kv.Key)) continue;
                    foreach (var diff in LoadKeys)      // "junior" (the short-lived fourth level) folds into the Novice record
                    {
                        var r = Obj(Get(c, diff)); if (r == null) continue;
                        int best = Int(Get(r, "best"), 0, 1, 8); if (best == 0) continue;
                        Dictionary<string, CupRecord> perCup;
                        if (!s.cups.TryGetValue(kv.Key, out perCup)) s.cups[kv.Key] = perCup = new Dictionary<string, CupRecord>();
                        string key = Tiers.RecordKey(diff); int plays = Int(Get(r, "plays"), 1, 0, 1e6);
                        CupRecord old;
                        if (perCup.TryGetValue(key, out old)) { best = Math.Min(best, old.best); plays = (int)Math.Min(1e6, (double)plays + old.plays); }
                        perCup[key] = new CupRecord { best = best, trophy = TrophyFor(best), plays = plays };
                    }
                }
            AddIds(s.unlockedCups, Get(raw, "unlockedCups"), IsCupId);

            var recs = Obj(Get(raw, "records"));
            if (recs != null)
                foreach (var kv in recs)
                {
                    var r = Obj(kv.Value);
                    if (r == null || kv.Key.Length > MaxTrackIdLength) continue;
                    var race = Obj(Get(r, "race")); var tt = Obj(Get(r, "tt"));
                    var tr = new TrackRecords();
                    tr.race.bestLap = PosOrNull(Get(race, "bestLap"));
                    var times = Obj(Get(race, "times"));
                    if (times != null)
                        foreach (var t in times)
                        {
                            double? v = PosOrNull(t.Value);
                            if (v.HasValue && t.Key.Length == 1 && t.Key[0] >= '1' && t.Key[0] <= '9') tr.race.times[t.Key[0] - '0'] = v.Value;
                        }
                    tr.tt.bestLap = PosOrNull(Get(tt, "bestLap")); tr.tt.time = PosOrNull(Get(tt, "time"));
                    tr.tt.laps = Int(Get(tt, "laps"), 0, 0, 9);
                    s.records[kv.Key] = tr;
                }

            var ghosts = Obj(Get(raw, "ghosts"));
            if (ghosts != null)
                foreach (var kv in ghosts)
                {
                    var g = SanitizeGhost(kv.Key, Obj(kv.Value));
                    if (g != null) s.ghosts[kv.Key] = g;
                }

            var st = Obj(Get(raw, "settings"));
            if (st != null)
            {
                var d = s.settings;
                d.master = (float)Num(Get(st, "master"), d.master, 0, 1); d.music = (float)Num(Get(st, "music"), d.music, 0, 1); d.sfx = (float)Num(Get(st, "sfx"), d.sfx, 0, 1);
                d.shadows = !(Get(st, "shadows") is bool && !(bool)Get(st, "shadows"));      // web: st.shadows !== false
                d.resScale = (float)Num(Get(st, "resScale"), 1, double.MinValue, double.MaxValue);
                d.quality = Get(st, "quality") as string ?? d.quality; d.autoLevel = Get(st, "autoLevel") as string ?? d.autoLevel;
                d.controlScheme = Get(st, "controlScheme") as string ?? d.controlScheme;
                d.tiltSensitivity = (float)Num(Get(st, "tiltSensitivity"), d.tiltSensitivity, 10, 60);
                d.tiltInvert = Get(st, "tiltInvert") is bool && (bool)Get(st, "tiltInvert");
                d.tiltCurve = Curve(Get(st, "tiltCurve")); d.sliderCurve = Curve(Get(st, "sliderCurve"));
                d.buttonRamp = (float)Num(Get(st, "buttonRamp"), d.buttonRamp, ButtonRampMin, ButtonRampMax);
                d.sliderTravel = (float)Num(Get(st, "sliderTravel"), d.sliderTravel, SliderTravelMin, SliderTravelMax);
                d.sliderSide = Get(st, "sliderSide") as string ?? d.sliderSide;
                d.tier = Get(st, "tier") as string ?? d.tier; d.unlockAll = unlockAll;
                d.itemBoxes = Get(st, "itemBoxes") as string ?? d.itemBoxes;
                SanitizeSettings(d);
            }

            var stats = Obj(Get(raw, "stats"));
            if (stats != null)
            {
                s.stats.races = Int(Get(stats, "races"), 0, 0, 1e9); s.stats.wins = Int(Get(stats, "wins"), 0, 0, 1e9);
                s.stats.coinsEarned = Int(Get(stats, "coinsEarned"), 0, 0, 1e9); s.stats.cups = Int(Get(stats, "cups"), 0, 0, 1e9);
            }
            s.created = (long)Math.Floor(Num(Get(raw, "created"), s.created, 0, 4e15));
            return s;
        }

        /// <summary>Validate one stored ghost (object form); null when it must be dropped (web: data not a string, time not > 0, n not > 1, id too long).</summary>
        public static GhostData SanitizeGhost(string trackId, Dictionary<string, object> g)
        {
            if (g == null || trackId == null || trackId.Length > MaxTrackIdLength) return null;
            string data = Get(g, "data") as string; if (data == null) return null;
            double? time = PosOrNull(Get(g, "time")); if (!time.HasValue) return null;
            object nObj = Get(g, "n");
            double nVal = nObj is double ? (double)nObj : nObj is int ? (int)nObj : nObj is long ? (long)nObj : double.NaN;
            if (double.IsNaN(nVal) || !(nVal > 1)) return null;
            var o = new GhostData { v = 1, time = time.Value, data = data };
            o.laps = Int(Get(g, "laps"), 3, 1, 9);
            var lt = Get(g, "lapTimes") as List<object>;
            if (lt != null) foreach (var x in lt) o.lapTimes.Add(Num(x, 0, 0, 1e5));
            var kart = Get(g, "kart") as string; o.kart = kart != null && IsKartId(kart) ? kart : Karts.All[0].id;
            var driver = Get(g, "driver") as string; o.driver = driver != null && IsDriverId(driver) ? driver : Drivers.All[0].id;
            o.hz = Num(Get(g, "hz"), 15, 1, 60);
            o.n = (int)Math.Floor(Math.Min(1e8, nVal));       // (the web has no upper bound; decoding is limited by the data length anyway)
            return o;
        }

        /// <summary>Validate a typed ghost the same way as a loaded one; null when rejected. The result is a copy.</summary>
        public static GhostData SanitizeGhost(string trackId, GhostData g)
        {
            if (g == null) return null;
            return SanitizeGhost(trackId, GhostToObject(g));
        }

        // ------------------------------------------------------------------ SaveState -> dictionary tree
        static object Opt(double? v) { return v.HasValue ? (object)v.Value : null; }

        public static Dictionary<string, object> GhostToObject(GhostData g)
        {
            var lt = new List<object>(); if (g.lapTimes != null) foreach (var t in g.lapTimes) lt.Add(t);
            return new Dictionary<string, object>
            {
                { "v", 1 }, { "time", g.time }, { "laps", g.laps }, { "lapTimes", lt }, { "kart", g.kart }, { "driver", g.driver },
                { "hz", g.hz }, { "n", g.n }, { "data", g.data },
            };
        }

        /// <summary>The exact web key layout as a dictionary tree ready for MiniJson.Serialize. Absent times are null.</summary>
        public static Dictionary<string, object> ToObject(SaveState s)
        {
            var root = new Dictionary<string, object>();
            root["v"] = s.v; root["coins"] = s.coins;
            root["owned"] = new Dictionary<string, object> { { "karts", new List<string>(s.ownedKarts) }, { "drivers", new List<string>(s.ownedDrivers) } };
            root["selected"] = new Dictionary<string, object> { { "kart", s.selectedKart }, { "driver", s.selectedDriver } };

            var ups = new Dictionary<string, object>();
            foreach (var kv in s.upgrades) ups[kv.Key] = new Dictionary<string, object> { { "speed", kv.Value.speed }, { "accel", kv.Value.accel }, { "handling", kv.Value.handling } };
            root["upgrades"] = ups;

            var cups = new Dictionary<string, object>();
            foreach (var c in s.cups)
            {
                var per = new Dictionary<string, object>();
                foreach (var d in c.Value) per[d.Key] = new Dictionary<string, object> { { "best", d.Value.best }, { "trophy", d.Value.trophy }, { "plays", d.Value.plays } };
                cups[c.Key] = per;
            }
            root["cups"] = cups;
            root["unlockedCups"] = new List<string>(s.unlockedCups);

            var recs = new Dictionary<string, object>();
            foreach (var kv in s.records)
            {
                var r = kv.Value;
                var keys = new List<int>(r.race.times.Keys); keys.Sort();
                var times = new Dictionary<string, object>();
                foreach (int k in keys) times[k.ToString(System.Globalization.CultureInfo.InvariantCulture)] = r.race.times[k];
                recs[kv.Key] = new Dictionary<string, object>
                {
                    { "race", new Dictionary<string, object> { { "bestLap", Opt(r.race.bestLap) }, { "times", times } } },
                    { "tt", new Dictionary<string, object> { { "bestLap", Opt(r.tt.bestLap) }, { "time", Opt(r.tt.time) }, { "laps", r.tt.laps > 0 ? (object)r.tt.laps : null } } },
                };
            }
            root["records"] = recs;

            var ghosts = new Dictionary<string, object>();
            foreach (var kv in s.ghosts) ghosts[kv.Key] = GhostToObject(kv.Value);
            root["ghosts"] = ghosts;

            var st = s.settings;
            root["settings"] = new Dictionary<string, object>
            {
                { "master", st.master }, { "music", st.music }, { "sfx", st.sfx }, { "shadows", st.shadows }, { "resScale", st.resScale },
                { "quality", st.quality }, { "autoLevel", st.autoLevel },
                { "controlScheme", st.controlScheme }, { "tiltSensitivity", st.tiltSensitivity }, { "tiltInvert", st.tiltInvert },
                { "tiltCurve", CurveObj(st.tiltCurve) }, { "buttonRamp", st.buttonRamp }, { "sliderTravel", st.sliderTravel }, { "sliderCurve", CurveObj(st.sliderCurve) }, { "sliderSide", st.sliderSide },
                { "tier", st.tier }, { "unlockAll", st.unlockAll }, { "itemBoxes", st.itemBoxes },
            };
            root["stats"] = new Dictionary<string, object> { { "races", s.stats.races }, { "wins", s.stats.wins }, { "coinsEarned", s.stats.coinsEarned }, { "cups", s.stats.cups } };
            root["created"] = s.created;
            return root;
        }

        public static string ToJson(SaveState s, bool pretty = false) { return MiniJson.Serialize(ToObject(s), pretty); }
    }
}
