// Save profile: JSON in Application.persistentDataPath/driftwood-gp-save-v1.json (port of src/core/save.js; same schema, see SaveModel.cs).
//
//   Save.Instance                         lazily loaded singleton        Save.UseInMemory()  tests, nothing touches disk
//   Save.UseFile(path)                    load that file and make it the singleton (tests / simulated restarts)
//   s.state                               the live SaveState (read-only by convention; mutate through the methods below)
//   s.settings / SetSetting(x => ...)     s.coins / AddCoins(n, why) / SpendCoins(n)
//   s.OwnsKart / OwnsDriver / BuyKart / BuyDriver / Select("kart"|"driver", id) / selectedKart / selectedDriver
//   s.UpgradeLevel / UpgradesFor / NextUpgradeCost / BuyUpgrade
//   s.CupUnlocked / CupResult / RecordCup / TrophyCount
//   s.Records(trackId) / RecordRun(trackId, "race"|"tt", laps, total, bestLap)
//   s.Ghost(trackId) / SetGhost / ClearGhost         s.NoteRace(position)
//   s.Snapshot() deep copy      s.Reset()      s.Persist()      s.corrupt      s.FilePath
//
// Load never throws: no file -> defaults (nothing is written until the first change); unparsable text, a non-object, or a save written by a
// newer version (v > 1) -> the raw text is copied to <file>.corrupt (overwritten), `corrupt` is set, defaults are used and persisted.
// Writes are atomic (<file>.tmp then File.Replace / Move). Every change persists and emits Events.Bus "save" {name = what} with what in
// coins | owned | selected | upgrades | cups | records | ghost | settings | stats | reset. Coin changes additionally emit "coins"
// {n = delta, total, name = why}; purchases emit "purchase" {type = "kart"|"driver", name = id, n = cost} and "upgrade"
// {name = kartId, source = key, n = new level, total = cost}.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    /// <summary>Outcome of a purchase. reason (when !ok): "unknown" | "owned" | "coins" | "locked" | "max". cost is the price (set for ok and for "coins"); level the new upgrade level.</summary>
    public struct BuyResult { public bool ok; public string reason; public int cost, level; }

    public struct CupRecordResult { public string trophy; public bool improved; public List<string> unlocked; }

    /// <summary>Outcome of RecordRun. prevLap / prevTime are the records before this run (null = none; tt prevTime is null when the stored time was for a different lap count).</summary>
    public struct RunRecord { public bool newLap, newTime; public double? prevLap, prevTime; }

    public sealed class Save
    {
        public const string FileName = "driftwood-gp-save-v1.json";
        const int MaxCoins = 1000000000;
        static Save instance;

        /// <summary>Lazily loaded singleton. Tests can replace it with Save.UseInMemory() / Save.UseFile(path).</summary>
        public static Save Instance { get { return instance ?? (instance = Load(DefaultPath)); } }
        public static string DefaultPath { get { return Path.Combine(Application.persistentDataPath, FileName); } }
        public static Save UseInMemory() { instance = new Save { persistent = false, state = SaveCodec.Default() }; return instance; }
        public static Save UseFile(string path) { instance = Load(path); return instance; }

        public SaveState state = SaveCodec.Default();
        /// <summary>True when the file on disk was unreadable / from a newer version and has been set aside as FilePath + ".corrupt".</summary>
        public bool corrupt;
        public string FilePath { get; private set; }
        bool persistent = true;

        public SaveSettings settings { get { return state.settings; } }
        public int coins { get { return state.coins; } }
        public string selectedKart { get { return state.selectedKart; } }
        public string selectedDriver { get { return state.selectedDriver; } }

        // ------------------------------------------------------------------ load / persist
        static Save Load(string path)
        {
            var s = new Save { FilePath = path };
            string raw = null;
            try { if (File.Exists(path)) raw = File.ReadAllText(path); }
            catch (Exception e) { Debug.LogWarning("save read failed, using defaults: " + e.Message); raw = null; }
            if (raw == null) return s;
            try
            {
                object parsed = MiniJson.Parse(raw);
                var obj = parsed as Dictionary<string, object>;
                if (obj == null) throw new FormatException("save is not a JSON object");
                object v; obj.TryGetValue("v", out v);
                if (v is double && (double)v > SaveCodec.Version) throw new FormatException("save is from a newer version");
                s.state = SaveCodec.Sanitize(parsed);
            }
            catch (Exception e)
            {
                Debug.LogWarning("save is unusable (" + e.Message + "); starting fresh, the old file is kept as .corrupt");
                s.corrupt = true;
                try { File.Copy(path, path + ".corrupt", true); }
                catch (Exception) { try { File.WriteAllText(path + ".corrupt", raw); } catch (Exception) { /* ignore */ } }
                s.state = SaveCodec.Default();
                s.Persist();
            }
            return s;
        }

        /// <summary>Write the profile to disk (atomic). Failures are logged, never thrown (keep playing).</summary>
        public void Persist()
        {
            if (!persistent || string.IsNullOrEmpty(FilePath)) return;
            string tmp = FilePath + ".tmp";
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(tmp, SaveCodec.ToJson(state, false), new UTF8Encoding(false));
                try
                {
                    if (File.Exists(FilePath)) File.Replace(tmp, FilePath, null); else File.Move(tmp, FilePath);
                }
                catch (Exception)
                {
                    File.Copy(tmp, FilePath, true);      // platforms where Replace / Move is unavailable
                    try { File.Delete(tmp); } catch (Exception) { /* ignore */ }
                }
            }
            catch (Exception e) { Debug.LogWarning("save write failed: " + e.Message); }
        }

        void Changed(string what) { Persist(); Events.Bus.Emit("save", new EvData { name = what }); }

        public SaveState Snapshot() { return SaveCodec.Sanitize(MiniJson.Parse(SaveCodec.ToJson(state, false))); }

        public void Reset()
        {
            state = SaveCodec.Default(); corrupt = false;
            if (!string.IsNullOrEmpty(FilePath)) { try { if (File.Exists(FilePath + ".corrupt")) File.Delete(FilePath + ".corrupt"); } catch (Exception) { /* ignore */ } }
            Changed("reset");
        }

        // ------------------------------------------------------------------ settings / stats
        public void SetSetting(Action<SaveSettings> change)
        {
            change(state.settings);
            SaveCodec.SanitizeSettings(state.settings);
            Changed("settings");
        }

        public void NoteRace(int position)
        {
            state.stats.races = Math.Min(MaxCoins, state.stats.races + 1);
            if (position == 1) state.stats.wins = Math.Min(MaxCoins, state.stats.wins + 1);
            Changed("stats");
        }

        // ------------------------------------------------------------------ coins
        /// <summary>Add (or, if negative, remove) coins; the total never goes below 0. Returns the new total.</summary>
        public int AddCoins(int n, string why = "")
        {
            n = Math.Max(-MaxCoins, Math.Min(MaxCoins, n));
            if (n == 0) return state.coins;
            state.coins = (int)Math.Max(0L, Math.Min((long)MaxCoins, (long)state.coins + n));
            if (n > 0) state.stats.coinsEarned = (int)Math.Min((long)MaxCoins, (long)state.stats.coinsEarned + n);
            Changed("coins");
            Events.Bus.Emit("coins", new EvData { n = n, total = state.coins, name = why ?? "" });
            return state.coins;
        }

        public bool SpendCoins(int n)
        {
            if (n < 0 || n > state.coins) return false;
            if (n == 0) return true;
            state.coins -= n;
            Changed("coins");
            Events.Bus.Emit("coins", new EvData { n = -n, total = state.coins, name = "spend" });
            return true;
        }

        // ------------------------------------------------------------------ garage
        static KartDef FindKart(string id) { foreach (var k in Karts.All) if (k.id == id) return k; return null; }
        static DriverDef FindDriver(string id) { foreach (var d in Drivers.All) if (d.id == id) return d; return null; }

        /// <summary>"Unlock everything" is on: every kart, driver and cup counts as owned / open (the real progress is kept underneath).</summary>
        public bool UnlockAll { get { return state.settings.unlockAll; } }
        public bool OwnsKart(string id) { var k = FindKart(id); return k != null && (UnlockAll || k.price == 0 || state.ownedKarts.Contains(id)); }
        public bool OwnsDriver(string id) { var d = FindDriver(id); return d != null && (UnlockAll || d.price == 0 || state.ownedDrivers.Contains(id)); }

        /// <summary>Switch "Unlock everything" on or off. Switching it off puts a kart / driver the profile does not really own back to the defaults.</summary>
        public void SetUnlockAll(bool on)
        {
            if (on == UnlockAll) return;
            state.settings.unlockAll = on;
            if (!on)
            {
                if (!OwnsKart(state.selectedKart)) state.selectedKart = Karts.All[0].id;
                if (!OwnsDriver(state.selectedDriver)) state.selectedDriver = Drivers.All[0].id;
                Changed("selected");
            }
            Changed("settings");
        }

        public BuyResult BuyKart(string id) { return Buy("kart", id); }
        public BuyResult BuyDriver(string id) { return Buy("driver", id); }

        BuyResult Buy(string kind, string id)
        {
            bool isKart = kind == "kart";
            int price;
            if (isKart) { var k = FindKart(id); if (k == null) return new BuyResult { reason = "unknown" }; price = k.price; }
            else { var d = FindDriver(id); if (d == null) return new BuyResult { reason = "unknown" }; price = d.price; }
            if (isKart ? OwnsKart(id) : OwnsDriver(id)) return new BuyResult { reason = "owned" };
            if (!SpendCoins(price)) return new BuyResult { reason = "coins", cost = price };
            (isKart ? state.ownedKarts : state.ownedDrivers).Add(id);
            Changed("owned");
            Events.Bus.Emit("purchase", new EvData { type = kind, name = id, n = price });
            return new BuyResult { ok = true, cost = price };
        }

        /// <summary>kind = "kart" | "driver". False (and no change) when the item is not owned or the kind is unknown.</summary>
        public bool Select(string kind, string id)
        {
            if (kind == "kart") { if (!OwnsKart(id)) return false; state.selectedKart = id; }
            else if (kind == "driver") { if (!OwnsDriver(id)) return false; state.selectedDriver = id; }
            else return false;
            Changed("selected");
            return true;
        }

        public int UpgradeLevel(string kartId, string key)
        {
            UpgradeLevels u; return kartId != null && state.upgrades.TryGetValue(kartId, out u) ? u.Get(key) : 0;
        }
        public KartUpgrades UpgradesFor(string kartId)
        {
            UpgradeLevels u; return kartId != null && state.upgrades.TryGetValue(kartId, out u) ? u.ToKartUpgrades() : default(KartUpgrades);
        }
        /// <summary>Price of the next level of that upgrade; null at the maximum level.</summary>
        public int? NextUpgradeCost(string kartId, string key)
        {
            int l = UpgradeLevel(kartId, key);
            return l >= Karts.UpgradeMaxLevel ? (int?)null : Karts.UpgradeCost(l);
        }

        public BuyResult BuyUpgrade(string kartId, string key)
        {
            if (FindKart(kartId) == null || Array.IndexOf(Karts.UpgradeKeys, key) < 0) return new BuyResult { reason = "unknown" };
            if (!OwnsKart(kartId)) return new BuyResult { reason = "locked" };
            int? cost = NextUpgradeCost(kartId, key);
            if (!cost.HasValue) return new BuyResult { reason = "max" };
            if (!SpendCoins(cost.Value)) return new BuyResult { reason = "coins", cost = cost.Value };
            UpgradeLevels u;
            if (!state.upgrades.TryGetValue(kartId, out u)) state.upgrades[kartId] = u = new UpgradeLevels();
            int level = Math.Min(Karts.UpgradeMaxLevel, u.Get(key) + 1);
            u.Set(key, level);
            Changed("upgrades");
            Events.Bus.Emit("upgrade", new EvData { name = kartId, source = key, n = level, total = cost.Value });
            return new BuyResult { ok = true, cost = cost.Value, level = level };
        }

        // ------------------------------------------------------------------ cups
        public bool CupUnlocked(string id)
        {
            foreach (var c in Cups.All) if (c.id == id) return UnlockAll || c.unlock == null || state.unlockedCups.Contains(id);
            return false;
        }

        /// <summary>The player's driver level (Tiers.Ids); Tiers.Default until one has been picked (TierChosen).</summary>
        public string Tier { get { return Tiers.IsTier(state.settings.tier) ? state.settings.tier : Tiers.Default; } }
        public bool TierChosen { get { return Tiers.IsTier(state.settings.tier); } }
        public void SetTier(string tier) { if (Tiers.IsTier(tier) && tier != state.settings.tier) SetSetting(x => x.tier = tier); }

        /// <summary>Best result of a cup at a tier (novice / amateur / pro, or its record key easy / normal / hard), or null when never finished.</summary>
        public CupRecord CupResult(string cupId, string diff)
        {
            diff = Tiers.RecordKey(diff);
            Dictionary<string, CupRecord> per; CupRecord r;
            return cupId != null && diff != null && state.cups.TryGetValue(cupId, out per) && per.TryGetValue(diff, out r) ? r : null;
        }

        /// <summary>Record a finished cup (place 1..8, clamped). Finishing on the podium unlocks the cups that list this cup as their podium requirement.</summary>
        public CupRecordResult RecordCup(string cupId, string diff, int place)
        {
            place = Math.Max(1, Math.Min(8, place)); diff = Tiers.RecordKey(diff);
            Dictionary<string, CupRecord> per;
            if (!state.cups.TryGetValue(cupId, out per)) state.cups[cupId] = per = new Dictionary<string, CupRecord>();
            CupRecord rec;
            if (!per.TryGetValue(diff, out rec)) per[diff] = rec = new CupRecord { best = 99, trophy = null, plays = 0 };
            rec.plays++;
            bool improved = place < rec.best;
            if (improved) { rec.best = place; rec.trophy = SaveCodec.TrophyFor(place); }
            if (rec.best == 99) rec.best = 8;
            var unlocked = new List<string>();
            if (place <= 3)
                foreach (var c in Cups.All)
                    if (c.unlock != null && c.unlock.cup == cupId && c.unlock.podium && !state.unlockedCups.Contains(c.id)) { state.unlockedCups.Add(c.id); unlocked.Add(c.id); }
            state.stats.cups = Math.Min(MaxCoins, state.stats.cups + 1);
            Changed("cups");
            return new CupRecordResult { trophy = SaveCodec.TrophyFor(place), improved = improved, unlocked = unlocked };
        }

        public int TrophyCount()
        {
            int n = 0;
            foreach (var c in state.cups.Values) foreach (var r in c.Values) if (r.trophy != null) n++;
            return n;
        }

        // ------------------------------------------------------------------ records + ghosts
        /// <summary>Records of a track (an empty, unsaved default when there are none yet).</summary>
        public TrackRecords Records(string trackId)
        {
            TrackRecords r; return trackId != null && state.records.TryGetValue(trackId, out r) ? r : new TrackRecords();
        }

        /// <summary>Record a finished run. kind = "tt" (time trial) or anything else = race. Times are seconds; values &lt;= 0 never count.</summary>
        public RunRecord RecordRun(string trackId, string kind, int laps, float total, float bestLap)
        {
            double tot = MiniJson.FromFloat(total), best = MiniJson.FromFloat(bestLap);
            TrackRecords r;
            if (!state.records.TryGetValue(trackId, out r)) state.records[trackId] = r = new TrackRecords();
            var o = new RunRecord();
            if (kind == "tt")
            {
                var tt = r.tt;
                o.prevLap = tt.bestLap; o.prevTime = tt.laps == laps ? tt.time : null;
                if (best > 0 && (!tt.bestLap.HasValue || best < tt.bestLap.Value)) { tt.bestLap = best; o.newLap = true; }
                if (tot > 0 && (!tt.time.HasValue || tt.laps != laps || tot < tt.time.Value)) { o.newTime = true; tt.time = tot; tt.laps = laps; }
            }
            else
            {
                var race = r.race;
                double prev;
                o.prevLap = race.bestLap; o.prevTime = race.times.TryGetValue(laps, out prev) ? (double?)prev : null;
                if (best > 0 && (!race.bestLap.HasValue || best < race.bestLap.Value)) { race.bestLap = best; o.newLap = true; }
                if (tot > 0 && (!o.prevTime.HasValue || tot < o.prevTime.Value)) { race.times[laps] = tot; o.newTime = true; }
            }
            Changed("records");
            return o;
        }

        public GhostData Ghost(string trackId)
        {
            GhostData g; return trackId != null && state.ghosts.TryGetValue(trackId, out g) ? g : null;
        }

        /// <summary>Store a ghost (a validated copy). False when it is invalid (no data, time not &gt; 0, n not &gt; 1, id longer than 40); the previous ghost then stays.</summary>
        public bool SetGhost(string trackId, GhostData g)
        {
            var clean = SaveCodec.SanitizeGhost(trackId, g);
            if (clean == null) return false;
            state.ghosts[trackId] = clean;
            Changed("ghost");
            return true;
        }

        public void ClearGhost(string trackId)
        {
            if (trackId != null) state.ghosts.Remove(trackId);
            Changed("ghost");
        }
    }
}
