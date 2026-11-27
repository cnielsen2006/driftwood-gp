// Meta: the meta-game controller (port of src/ui/menus/flow.js; `game.meta` in the web game): rosters, starting races for every mode, crediting coins /
// records / trophies exactly once, the championship state, and the time-trial extras (ghost recorder + player + HUD).
//
//   var meta = MenuSystem.Instance.meta
//   meta.draft                                      menu selections in progress { mode "quick" | "tt" | "cup", track, laps, difficulty, cupId }
//   meta.cup                                        the championship in progress (or null)
//   meta.StartQuick() / StartTimeTrial() / StartCup(cupId, difficulty) / StartNextCupRace() / QuitCup()
//   meta.TrackInfo(id) -> MetaTrack { id, name, theme, cup, available, locked, selectable }     meta.CupTracks(cupId)     meta.TrackLaps(id)
//   meta.PlayerSpec() / BuildRivals(...)            roster helpers (rivals are stable for a whole cup)
//   Meta.ResultsOf(results) -> ResultsMeta          what the meta layer computed for a race result (coins awarded, records, ghost, cup progress)
// Events on the global bus: "meta:results" { race, results }, "meta:cup-finished".  Coins / records are credited from the "results" event (before the HUD
// shows its panel) and only once per race; LaunchOptions.noCredit (-noCredit) turns crediting off like the web's ?nocredit=1.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    public sealed class RaceMeta { public string kind = "quick"; public string cupId; public int raceIndex; }

    public sealed class MetaDraft { public string mode = "quick", track, difficulty = "normal", cupId; public int laps = 3; }

    public sealed class MetaTrack { public string id, name, theme, cup; public bool available, locked, selectable; }

    public sealed class DiffInfo { public string id, name, blurb, color; }

    public sealed class CupFinal { public List<StandRow> standings; public int place; public string trophy; public bool improved, credited; public List<string> unlocked = new List<string>(); public int bonus; }

    public sealed class StandRow
    {
        public string driverId, kartId, name; public bool isPlayer; public int points, last, wins, rank, prevRank; public List<int> positions = new List<int>();
    }

    public sealed class ResultsMeta
    {
        public string kind = "quick"; public int coinsCollected, coinBonus, coinsAwarded; public bool credited, newGhost; public RunRecord record; public bool hasRecord; public float bestLap;
        public bool hasCup; public int cupRaceIndex, cupRaceCount; public bool cupLast;
    }

    public sealed class Cup
    {
        public readonly string cupId, difficulty; public readonly List<string> tracks; public readonly List<RacerSpec> rivals; public readonly RacerSpec player;
        public int index, coins, seed; public CupFinal final;
        public readonly List<RaceResults> history = new List<RaceResults>();
        readonly Dictionary<string, int[]> pts = new Dictionary<string, int[]>();            // driverId -> { points, last }
        readonly Dictionary<string, List<int>> positions = new Dictionary<string, List<int>>();

        public Cup(string cupId, string difficulty, List<string> tracks, List<RacerSpec> rivals, RacerSpec player)
        {
            this.cupId = cupId; this.difficulty = difficulty; this.tracks = tracks; this.rivals = rivals; this.player = player;
            Init(player); foreach (var r in rivals) Init(r);
        }
        void Init(RacerSpec s) { pts[s.driverId] = new int[2]; positions[s.driverId] = new List<int>(); }

        public CupDef def { get { return Cups.ById(cupId); } }
        public int raceCount { get { return tracks.Count; } }
        public string currentTrack { get { return tracks[Mathf.Min(index, tracks.Count - 1)]; } }
        public int racesDone { get { return history.Count; } }
        public bool finished { get { return history.Count >= tracks.Count; } }

        public void AddRace(RaceResults results)
        {
            foreach (var e in results.entries)
            {
                int[] t; if (!pts.TryGetValue(e.driverId, out t)) continue;
                t[0] += e.points; t[1] = e.points; positions[e.driverId].Add(e.position);
            }
            history.Add(results);
        }

        static int Cmp(StandRow a, StandRow b)
        {
            int c = b.points - a.points; if (c != 0) return c;
            c = b.wins - a.wins; if (c != 0) return c;
            int la = a.positions.Count > 0 ? a.positions[a.positions.Count - 1] : 9, lb = b.positions.Count > 0 ? b.positions[b.positions.Count - 1] : 9;
            c = la - lb; if (c != 0) return c;
            return a.isPlayer ? -1 : 1;
        }

        static void StableSort(List<StandRow> rows)
        {
            for (int i = 1; i < rows.Count; i++) { var x = rows[i]; int j = i - 1; while (j >= 0 && Cmp(rows[j], x) > 0) { rows[j + 1] = rows[j]; j--; } rows[j + 1] = x; }
        }

        /// <summary>Sorted standings; prevRank is the rank before the latest race (movement arrows).</summary>
        public List<StandRow> Standings()
        {
            var rows = new List<StandRow>();
            var specs = new List<RacerSpec> { player }; specs.AddRange(rivals);
            foreach (var s in specs)
            {
                var t = pts[s.driverId]; var pos = positions[s.driverId]; int wins = 0; foreach (var p in pos) if (p == 1) wins++;
                rows.Add(new StandRow { driverId = s.driverId, kartId = s.kartId, name = s.name, isPlayer = s.isPlayer, points = t[0], last = t[1], positions = new List<int>(pos), wins = wins });
            }
            StableSort(rows);
            for (int i = 0; i < rows.Count; i++) rows[i].rank = i + 1;
            var prev = new List<StandRow>();
            foreach (var r in rows) prev.Add(new StandRow { driverId = r.driverId, isPlayer = r.isPlayer, points = r.points - r.last, wins = r.wins, positions = r.positions });
            StableSort(prev);
            foreach (var r in rows) { r.prevRank = prev.FindIndex(p => p.driverId == r.driverId) + 1; }
            return rows;
        }
    }

    public sealed class Meta : IDisposable
    {
        public const string Sandcastle = "sandcastle";
        public static readonly int[] CupBonus = { 300, 180, 110 };      // coins for 1st / 2nd / 3rd overall
        public static float CupBonusDiff(string d) { return d == "junior" ? 0.6f : d == "easy" ? 0.8f : d == "hard" ? 1.3f : 1f; }
        public static readonly string[] Difficulties = { "junior", "easy", "normal", "hard" };
        public static DiffInfo Diff(string d)
        {
            switch (d)
            {
                case "junior": return new DiffInfo { id = d, name = "Junior", blurb = "Slower karts and gentle rivals. For young racers.", color = "sea" };
                case "easy": return new DiffInfo { id = d, name = "Easy", blurb = "Relaxed rivals. Great for learning the shortcuts.", color = "leaf" };
                case "hard": return new DiffInfo { id = d, name = "Hard", blurb = "Sharp rivals who rarely make mistakes.", color = "coral" };
                default: return new DiffInfo { id = "normal", name = "Normal", blurb = "Fair fight. Rivals drift and use items.", color = "sun" };
            }
        }

        public static Meta Current { get { return MenuSystem.Instance != null ? MenuSystem.Instance.meta : null; } }

        public readonly Game game;
        public readonly MetaDraft draft = new MetaDraft();
        public Cup cup;
        public bool noCredit;
        readonly HashSet<Race> credited = new HashSet<Race>();
        readonly List<Action> unsubs = new List<Action>();
        static readonly ConditionalWeakTable<RaceResults, ResultsMeta> table = new ConditionalWeakTable<RaceResults, ResultsMeta>();
        public GhostRecorder ghostRecorder; public GhostPlayer ghostPlayer; public TimeTrialHud ttHud;

        public Meta(Game g)
        {
            game = g; noCredit = LaunchOptions.Current.noCredit;
            unsubs.Add(Events.Bus.On("results", OnResults));
            unsubs.Add(Events.Bus.On("race:dispose", d => OnDispose(d.race)));
            unsubs.Add(Events.Bus.On("screen", OnScreen));
        }

        public void Dispose() { foreach (var u in unsubs) u(); unsubs.Clear(); }
        public void Tick(float dt) { }

        public static ResultsMeta ResultsOf(RaceResults r) { ResultsMeta m; return r != null && table.TryGetValue(r, out m) ? m : null; }

        // ---------------------------------------------------------------- queries
        public MetaTrack TrackInfo(string id)
        {
            var t = TrackRegistry.Info(id); if (t == null) return null;
            bool locked = !string.IsNullOrEmpty(t.cup) && !Save.Instance.CupUnlocked(t.cup);
            return new MetaTrack { id = t.id, name = t.name, theme = t.theme, cup = t.cup, available = t.available, locked = locked, selectable = t.available && !locked };
        }

        public List<MetaTrack> SelectableTracks()
        {
            var l = new List<MetaTrack>(); foreach (var t in TrackRegistry.List) l.Add(TrackInfo(t.id)); return l;
        }

        /// <summary>Tracks of a cup that exist (available) right now, in cup order.</summary>
        public List<string> CupTracks(string cupId)
        {
            var l = new List<string>(); foreach (var id in Cups.ById(cupId).tracks) { var t = TrackRegistry.Info(id); if (t != null && t.available) l.Add(id); }
            return l;
        }

        public int TrackLaps(string id) { return TrackRegistry.Has(id) ? TrackRegistry.Get(id).laps : Cfg.Race.laps; }

        // ---------------------------------------------------------------- rosters
        public RacerSpec PlayerSpec(string kartId = null, string driverId = null, KartUpgrades? upgrades = null)
        {
            var save = Save.Instance; kartId = kartId ?? save.selectedKart; driverId = driverId ?? save.selectedDriver;
            var s = Roster.PlayerSpec(kartId, driverId, upgrades ?? save.UpgradesFor(kartId)); return s;
        }

        /// <summary>Seven rivals: every driver the player isn't using, on karts the player isn't using where possible. Deterministic per seed.</summary>
        public List<RacerSpec> BuildRivals(string playerKartId, string playerDriverId, string difficulty = "normal", int seed = 1)
        {
            return Roster.BuildRivals(playerKartId, playerDriverId, difficulty, seed);
        }

        static int NewSeed() { return UnityEngine.Random.Range(1, 1000000000); }

        // ---------------------------------------------------------------- starting races
        Race Begin(StartRaceOptions o, RaceMeta rm)
        {
            o.meta = rm; game.StartRace(o); return game.race;
        }

        public Race StartQuick() { return StartQuick(draft.track, draft.laps, draft.difficulty); }
        public Race StartQuick(string track, int laps, string difficulty)
        {
            var p = PlayerSpec(); int seed = NewSeed();
            var rivals = BuildRivals(p.kartId, p.driverId, difficulty, seed);
            var racers = new List<RacerSpec> { p }; racers.AddRange(rivals);
            return Begin(new StartRaceOptions { track = track, laps = laps, difficulty = difficulty, mode = "race", racers = racers, seed = seed, hasSeed = true, playerKartId = p.kartId, playerDriverId = p.driverId, upgrades = p.upgrades }, new RaceMeta { kind = "quick" });
        }

        public Race StartTimeTrial() { return StartTimeTrial(draft.track); }
        public Race StartTimeTrial(string track)
        {
            var p = PlayerSpec();
            return Begin(new StartRaceOptions { track = track, laps = TrackLaps(track), difficulty = "normal", mode = "timetrial", racers = new List<RacerSpec> { p }, playerKartId = p.kartId, playerDriverId = p.driverId, upgrades = p.upgrades }, new RaceMeta { kind = "tt" });
        }

        public Cup StartCup(string cupId, string difficulty)
        {
            var tracks = CupTracks(cupId); if (tracks.Count == 0) return null;
            var p = PlayerSpec(); int seed = NewSeed();
            var rivals = BuildRivals(p.kartId, p.driverId, difficulty, seed);
            cup = new Cup(cupId, difficulty, tracks, rivals, p) { seed = seed };
            return cup;
        }

        public Race StartNextCupRace()
        {
            var c = cup; if (c == null || c.finished) return null;
            var racers = new List<RacerSpec> { Copy(c.player) }; foreach (var r in c.rivals) racers.Add(Copy(r));
            return Begin(new StartRaceOptions { track = c.currentTrack, difficulty = c.difficulty, mode = "race", racers = racers, seed = c.seed + c.index * 101, hasSeed = true, playerKartId = c.player.kartId, playerDriverId = c.player.driverId, upgrades = c.player.upgrades },
                new RaceMeta { kind = "cup", cupId = c.cupId, raceIndex = c.index });
        }

        static RacerSpec Copy(RacerSpec s) { return new RacerSpec { name = s.name, kartId = s.kartId, driverId = s.driverId, isPlayer = s.isPlayer, upgrades = s.upgrades, aiDifficulty = s.aiDifficulty, aiSkill = s.aiSkill }; }

        public void QuitCup() { cup = null; }

        // ---------------------------------------------------------------- time trial extras (set up when the race screen is up)
        void OnScreen(EvData d)
        {
            if (d.name != "race" || game.race == null) return;
            var rm = game.raceMeta as RaceMeta; if (rm == null || rm.kind != "tt") return;
            SetupTimeTrial(game.race, game.lastOpts != null ? game.lastOpts.track : game.race.track.id);
        }

        void SetupTimeTrial(Race race, string trackId)
        {
            var ghost = Save.Instance.Ghost(trackId);
            ghostRecorder = new GhostRecorder(race); race.AddEntity(ghostRecorder);
            ghostPlayer = null;
            if (ghost != null && ghost.laps == race.laps)
            {
                try { ghostPlayer = new GhostPlayer(race, ghost); race.AddEntity(ghostPlayer); }
                catch (Exception e) { Debug.LogWarning("ghost failed to load: " + e.Message); ghostPlayer = null; }
            }
            ttHud = new TimeTrialHud(race, ghostPlayer, Save.Instance.Records(trackId).tt, ghost != null);
            if (game.hud != null) game.hud.AddModule(ttHud);
        }

        void OnDispose(Race race)
        {
            if (race != null) credited.Remove(race);
            ResultsPanel.Release(race);
            if (game.race == null || race == game.race) { ghostRecorder = null; ghostPlayer = null; ttHud = null; }
        }

        // ---------------------------------------------------------------- results (runs before the HUD's own "results" listener)
        void OnResults(EvData d)
        {
            var race = d.race; if (race == null || race != game.race || credited.Contains(race)) return;
            credited.Add(race);
            var res = d.results; var rm = game.raceMeta as RaceMeta; string kind = rm != null ? rm.kind : "quick";
            var p = res.player; var m = new ResultsMeta { kind = kind };
            table.Remove(res); table.Add(res, m);
            if (p != null)
            {
                var e = p.entry; var save = Save.Instance;
                m.coinsCollected = p.coinsCollected;
                m.coinBonus = kind == "tt" ? 0 : p.coinBonus;
                m.coinsAwarded = m.coinsCollected + m.coinBonus;
                float lap = p.lapTimes != null && p.lapTimes.Count > 0 ? Mathf.Min(p.lapTimes.ToArray()) : (e.bestLap > 0f ? e.bestLap : 0f);
                if (!noCredit)
                {
                    if (m.coinsAwarded > 0) save.AddCoins(m.coinsAwarded, "race");
                    m.credited = true;
                    if (kind != "tt") save.NoteRace(e.position);
                    if (e.finished && e.time > 0f)
                    {
                        m.record = save.RecordRun(res.track, kind == "tt" ? "tt" : "race", res.laps, e.time, lap); m.hasRecord = true;
                        if (kind == "tt" && m.record.newTime && ghostRecorder != null)
                        {
                            var g = ghostRecorder.Export(e.time, p.lapTimes, res.laps);
                            m.newGhost = save.SetGhost(res.track, g);
                        }
                    }
                }
                m.bestLap = lap;
            }
            if (kind == "cup" && cup != null && !cup.finished)
            {
                var c = cup; c.coins += m.coinsAwarded; c.AddRace(res);
                m.hasCup = true; m.cupRaceIndex = c.index; m.cupRaceCount = c.raceCount; m.cupLast = c.finished;
                c.index++;
                if (c.finished) FinishCup(c);
            }
            try { GameAudio.PlayMusic("results"); } catch (Exception) { /* optional */ }
            Events.Bus.Emit("meta:results", new EvData { race = race, results = res });
        }

        /// <summary>Add a race result to the cup in progress without going through a live race (debug screens, tests). `credit` = write the cup reward to the save.</summary>
        public void FeedCupResults(RaceResults res, bool credit)
        {
            var c = cup; if (c == null || c.finished) return;
            c.AddRace(res); c.index++; if (c.finished) FinishCup(c, credit);
        }

        void FinishCup(Cup c, bool credit = true)
        {
            var standings = c.Standings();
            int place = 8; foreach (var s in standings) if (s.isPlayer) place = s.rank;
            int bonus = place <= 3 ? (int)Math.Floor(CupBonus[place - 1] * (double)CupBonusDiff(c.difficulty) + 0.5) : 40;
            var rec = new CupRecordResult { unlocked = new List<string>(), trophy = SaveCodec.TrophyFor(place) };
            bool pay = credit && !noCredit;
            if (pay) { rec = Save.Instance.RecordCup(c.cupId, c.difficulty, place); Save.Instance.AddCoins(bonus, "cup"); }
            c.final = new CupFinal { standings = standings, place = place, trophy = rec.trophy, improved = rec.improved, unlocked = rec.unlocked ?? new List<string>(), bonus = bonus, credited = pay };
            Events.Bus.Emit("meta:cup-finished", new EvData { name = c.cupId });
        }
    }
}
