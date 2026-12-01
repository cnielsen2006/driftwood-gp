// Race: the headless simulation - track, karts, AI, laps, standings, countdown, finish and results. Plain C# (no scene objects),
// port of the sim half of src/race/Race.js (the item system and ghost are later milestones; their hooks are below).
// The view half (environment, kart models, camera, particles, coins mesh, audio voices) is RaceView (MonoBehaviour), which
// subscribes to the events below and to Race.EntityAdded.
//
//   var race = new Race(new RaceOptions { track = "coconut_cove", laps = 3, difficulty = "normal", seed = 1 });
//   each frame:  race.Update(dt, humanControl, resetPressed);      (0..N fixed 60 Hz steps internally)
//   headless:    race.Simulate(seconds);  race.cdRemaining = 0.001f (skip countdown);  race.GetState()
//
// Phases: Countdown -> Racing -> Finished (player done; `race.results` appears when everyone finished or after a timeout).
// Extension points for other systems:
//   race.AddEntity(e)  e = IRaceEntity { Update(dt, race) } (optionally also IRaceEntityView for rendering: Attach / UpdateVisual / Dispose)
//   race.karts / race.racers / race.player (Racer) / race.itemBoxes (data rows from the track) / race.track / race.dangers
//   Race.ItemSystemFactory (Func<Race, IItemSystem>)  - set by the items module; the system is added as an entity and exposed as race.items
//   Race.HazardSpawner (Action<Race>)                 - set by the hazards module; called once after the racers exist
//   events (global bus, see Events.cs): countdown go lap finish position coin bump wall boostpad boost jump land drift miniturbo spinout respawn startboost wrongway results
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;
using R = DriftwoodGP.Cfg.Race;

namespace DriftwoodGP
{
    public enum RacePhase { Countdown, Racing, Finished }

    /// <summary>One entry of the starting grid (web: racer spec).</summary>
    public sealed class RacerSpec
    {
        public string name, kartId, driverId; public bool isPlayer; public KartUpgrades upgrades; public string aiDifficulty; public float aiSkill = -1f;
    }

    public sealed class RaceOptions
    {
        public object track = "coconut_cove";                 // string id | TrackDef | Track
        public List<RacerSpec> racers;                         // null => default 8 (BuildRoster)
        public int laps;                                       // 0 => track default
        public string difficulty = "normal", mode = "race";
        public bool autopilot;
        public int seed = 1;
        public bool items = true;                              // false (time trial): no item boxes / abilities
        public bool visibleItems;                              // true: every box shows the item it holds (in a clear bubble) and gives exactly that, no roulette
    }

    /// <summary>Per-racer record (web: race.racers[i]).</summary>
    public sealed class Racer
    {
        public int id, index, position, gridSlot, lapsDone, cpIndex, lap, finishOrder, coins, points;
        public string name; public bool isPlayer; public Kart kart; public KartDef kartDef; public DriverDef driverDef; public RacerSpec spec;
        public AIDriver controller; public bool autoCtl, afterFinish;
        public Action<Kart, float> scripted;      // optional scripted control (tests / scenario runs): wins over the AI controller and human input
        public float dist, sPrev, s, finishTime = -1f, lapStart, bestLap = -1f, wrongT;
        public bool finished, wrongWay;
        public List<float> lapTimes = new List<float>();
    }

    public sealed class ItemBoxState { public int row, index; public float s, lat; public Vector3 pos; public bool active = true; public float respawn; public string item; /* visible-items mode: the item this box holds (null = mystery box) */ }

    public sealed class RaceResultEntry
    {
        public int racerId, position, points, coins; public string name, driverId, kartId; public bool isPlayer, finished; public float time = -1f, bestLap = -1f;
    }

    public sealed class PlayerResult
    {
        public RaceResultEntry entry; public int coinsCollected, coinBonus, coinsTotal; public List<float> lapTimes;
    }

    public sealed class RaceResults
    {
        public string track, trackName, difficulty, mode; public int laps;
        public List<RaceResultEntry> entries = new List<RaceResultEntry>();
        public PlayerResult player;
    }

    /// <summary>Simulation-side entity (hazards, item system, ...).</summary>
    public interface IRaceEntity { void Update(float dt, Race race); }

    /// <summary>Optional render side of an entity; RaceView calls Attach once (with the view's root Transform) and UpdateVisual every frame.</summary>
    public interface IRaceEntityView
    {
        void Attach(RaceView view);
        void UpdateVisual(float alpha, float dt, RaceView view);
        void Dispose();
    }

    /// <summary>The items system as seen by Race / AI / HUD (implemented in milestone 3).</summary>
    public interface IItemSystem : IRaceEntity
    {
        IItemAI AiFor(Kart kart, AIDriver ai);
        string Summary();
        string Describe(Kart kart);
    }

    public sealed class Race
    {
        public static Func<Race, IItemSystem> ItemSystemFactory;
        public static Action<Race> HazardSpawner = Hazards.Spawn;   // default: Hazards.Spawn (Track/Hazards.cs); other modules register hazard types with Hazards.Register
        public static event Action<Race> Created;

        const float SIM = Cfg.Sim.dt;

        public readonly RaceOptions opts;
        public bool disposed;
        public string mode, difficulty; public int laps;
        public RacePhase phase = RacePhase.Countdown;
        public float time, cdRemaining = R.countdown; int lastCount = 4;
        float acc; public float alpha = 1f; public int frame, simSteps;
        public RaceResults results; public float finishTimer; public int finishCount;
        readonly List<IRaceEntity> entities = new List<IRaceEntity>(); readonly List<IRaceEntity> pendingRemove = new List<IRaceEntity>();
        readonly List<Action> unsubs = new List<Action>();
        readonly Dictionary<int, float> bumpCool = new Dictionary<int, float>();
        public Racer humanLeadRef;

        public readonly Track track;
        public List<ItemBoxState> itemBoxes = new List<ItemBoxState>();
        public List<TrackHazard> hazards;
        public byte[] coinState; public int coinsLeft;
        public List<Racer> racers = new List<Racer>(); public List<Kart> karts = new List<Kart>();
        public Racer player; public Kart cameraTarget;
        public List<Racer> order = new List<Racer>();
        public IItemSystem items;
        public List<Danger> dangers = new List<Danger>();
        public bool autopilot;
        readonly StepContext ctx = new StepContext();

        public event Action<IRaceEntity> EntityAdded, EntityRemoved;

        public Race(RaceOptions o)
        {
            opts = o ?? new RaceOptions();
            mode = opts.mode ?? "race"; difficulty = opts.difficulty ?? "normal"; laps = opts.laps;
            if (opts.track is Track) { track = (Track)opts.track; }
            else
            {
                TrackDef def = opts.track as TrackDef;
                if (def == null) def = TrackRegistry.Get(opts.track as string);
                track = new Track(def);
            }
            if (laps <= 0) laps = track.laps > 0 ? track.laps : R.laps;

            hazards = track.hazards;
            foreach (var b in track.itemBoxes) itemBoxes.Add(new ItemBoxState { row = b.row, index = b.index, s = b.s, lat = b.lat, pos = b.pos });
            coinState = new byte[track.coins.Count]; for (int i = 0; i < coinState.Length; i++) coinState[i] = 1; coinsLeft = coinState.Length;

            var specs = opts.racers != null && opts.racers.Count > 0 ? opts.racers : Roster.BuildDefault(difficulty);
            CreateRacers(specs);
            foreach (var r in racers) if (r.isPlayer) { player = r; break; }
            if (ItemSystemFactory != null) { items = ItemSystemFactory(this); AddEntity(items); }          // the system itself decides what is enabled (opts.items = false, time trial)
            if (HazardSpawner != null) HazardSpawner(this);
            humanLeadRef = player;
            cameraTarget = player != null ? player.kart : karts[0];
            if (opts.autopilot) SetAutopilot(true);
            UpdatePositions(true);
            Events.Bus.Emit("race:create", new EvData { race = this });
            if (Created != null) Created(this);
        }

        // ------------------------------------------------------------------ setup
        void CreateRacers(List<RacerSpec> specs)
        {
            var rng = new Rng((uint)(opts.seed * 31 + 7));
            var ai = new List<RacerSpec>(); var human = new List<RacerSpec>();
            foreach (var s in specs) (s.isPlayer ? human : ai).Add(s);
            for (int i = ai.Count - 1; i > 0; i--) { int j = (int)Math.Floor(rng.Next() * (i + 1)); var t = ai[i]; ai[i] = ai[j]; ai[j] = t; }
            var ord = new List<RacerSpec>(ai);
            foreach (var h in human) ord.Insert(Math.Min(R.playerGridSlot, ord.Count), h);
            for (int slot = 0; slot < ord.Count; slot++)
            {
                var spec = ord[slot];
                var kartDef = Karts.ById(spec.kartId); var driverDef = Drivers.ById(spec.driverId);
                var kart = new Kart(kartDef, driverDef, spec.upgrades, spec.name ?? driverDef.name, spec.isPlayer, slot);
                var assist = Cfg.AI.Get(difficulty);                 // whole-race assists of the difficulty (only "junior" has any)
                kart.stats.maxSpeed *= assist.kartSpeed;
                if (spec.isPlayer) { kart.hitScale = assist.playerHit; kart.stats.offroad = Mathf.Max(kart.stats.offroad, assist.playerOffroad); }
                int row = slot / 2, col = slot % 2;
                float s = -(6f + row * 6.2f);
                var fr = track.FrameAt(s);
                float lat = (col != 0 ? 1f : -1f) * fr.hw * 0.34f;
                var pl = track.PlacementAt(s, lat, 0.05f);
                kart.Place(track, pl.pos, pl.heading);
                var racer = new Racer
                {
                    id = slot, index = slot, name = kart.name, isPlayer = spec.isPlayer, kart = kart, kartDef = kartDef, driverDef = driverDef, spec = spec,
                    position = slot + 1, gridSlot = slot, dist = s, sPrev = track.WrapS(s), lapsDone = 0, cpIndex = 1, lap = 1,
                };
                kart.racer = racer;
                if (!spec.isPlayer) racer.controller = new AIDriver(kart, this, new AiOptions { difficulty = spec.aiDifficulty ?? difficulty, skill = spec.aiSkill, seed = slot * 977 + 5 });
                racers.Add(racer); karts.Add(kart); order.Add(racer);
                HookKart(racer);
            }
        }

        void HookKart(Racer racer)
        {
            var k = racer.kart; var ev = k.events;
            string[] names = { "boost", "boostpad", "jump", "land", "drift", "miniturbo", "spinout", "respawn", "startboost", "wall", "stun", "slow", "shieldpop", "hit", "hop" };
            foreach (var n in names)
            {
                string name = n;
                ev.On(name, d => { var c = d.Clone(); c.race = this; c.racer = racer; c.kart = k; Events.Bus.Emit(name, c); });
            }
            unsubs.Add(ev.On("wall", d => Sfx(k, "wall_hit", MathX.Clamp(d.strength / 12f, 0.3f, 1f))));
            unsubs.Add(ev.On("land", d => Sfx(k, "land", MathX.Clamp(d.impact / 14f, 0.3f, 1f))));
            unsubs.Add(ev.On("jump", d => Sfx(k, "jump", 0.8f)));
            unsubs.Add(ev.On("boost", d => { if (d.source == "miniturbo" || d.source == "pad" || d.source == "start") return; Sfx(k, "boost", 0.9f); }));
            unsubs.Add(ev.On("boostpad", d => Sfx(k, "boost_pad", 1f)));
            unsubs.Add(ev.On("miniturbo", d => Sfx(k, "mini_turbo", 1f)));
            unsubs.Add(ev.On("startboost", d => Sfx(k, "boost", 1f)));
            unsubs.Add(ev.On("spinout", d => Sfx(k, "spinout", 1f)));
            unsubs.Add(ev.On("shieldpop", d => Sfx(k, "shield_pop", 1f)));
            unsubs.Add(ev.On("respawn", d => { if (racer.isPlayer) Sfx(k, "splash", 0.6f); }));
        }

        /// <summary>Play a one-shot, attenuated / panned relative to the camera (listener) kart.</summary>
        public void Sfx(Kart kart, string name, float volume = 1f)
        {
            var rf = cameraTarget; if (rf == null || quiet) return;
            float vol = volume, pan = 0f;
            if (kart != rf)
            {
                float dx = kart.pos.x - rf.pos.x, dz = kart.pos.z - rf.pos.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > 55f) return;
                vol *= MathX.Clamp(1f - d / 55f, 0f, 1f) * 0.7f;
                var r = rf.right; pan = MathX.Clamp((dx * r.x + dz * r.z) / 30f, -1f, 1f);
            }
            GameAudio.Sfx(name, vol, pan, 1f);
        }

        // ------------------------------------------------------------------ public API
        public void AddEntity(IRaceEntity e) { entities.Add(e); if (EntityAdded != null) EntityAdded(e); }
        public void RemoveEntity(IRaceEntity e) { if (!pendingRemove.Contains(e)) pendingRemove.Add(e); if (!stepping) FlushRemovals(); }
        public IReadOnlyList<IRaceEntity> Entities { get { return entities; } }
        bool stepping;
        void FlushRemovals()
        {
            for (int i = 0; i < pendingRemove.Count; i++) { entities.Remove(pendingRemove[i]); if (EntityRemoved != null) EntityRemoved(pendingRemove[i]); }
            pendingRemove.Clear();
        }

        public void SetAutopilot(bool on)
        {
            var p = player; if (p == null) return;
            autopilot = on;
            if (on) { if (p.controller == null || !p.autoCtl) { p.controller = new AIDriver(p.kart, this, new AiOptions { difficulty = "normal", rubber = false, skill = 1f, seed = 4242 }); p.autoCtl = true; } }
            else if (p.autoCtl && !p.finished) { p.controller = null; p.autoCtl = false; }
        }

        public void SetCameraTarget(Kart k) { cameraTarget = k; }

        // ------------------------------------------------------------------ frame update
        /// <summary>Advance by real time dt: 0..N fixed 60 Hz steps. `human` drives the player's kart (null = idle).</summary>
        public void Update(float dt, Control human = null, bool resetPressed = false)
        {
            if (disposed) return;
            dt = Mathf.Min(dt, Cfg.Sim.maxFrame);
            if (resetPressed && player != null && phase != RacePhase.Countdown) player.kart.RequestRespawn("manual");
            acc += dt;
            int guard = 0;
            while (acc >= SIM && guard++ < 20) { Step(SIM, human); acc -= SIM; }
            alpha = acc / SIM;
            frame++;
        }

        /// <summary>Advance the simulation without rendering (testing / fast-forward).</summary>
        public void Simulate(float seconds)
        {
            int n = Mathf.RoundToInt(seconds / SIM);
            for (int i = 0; i < n && !disposed; i++) Step(SIM, null);
            alpha = 1f;
        }

        // ------------------------------------------------------------------ fixed step
        public void Step(float dt, Control human)
        {
            simSteps++;
            stepping = true;
            bool frozen = false;
            if (phase == RacePhase.Countdown)
            {
                frozen = true;
                cdRemaining -= dt;
                int n = Mathf.CeilToInt(cdRemaining);
                if (n < lastCount && n >= 1 && n <= 3) { lastCount = n; Events.Bus.Emit("countdown", new EvData { race = this, n = n }); GameAudio.Sfx("count_beep", 0.8f, 0f, 1f); }
                if (cdRemaining <= 0f)
                {
                    phase = RacePhase.Racing; time = 0f; frozen = false;
                    foreach (var k in karts) k.OnGo();
                    Events.Bus.Emit("go", new EvData { race = this });
                    GameAudio.Sfx("count_go", 1f, 0f, 1f);
                }
            }
            else time += dt;

            // controls
            for (int i = 0; i < racers.Count; i++)
            {
                var r = racers[i]; var k = r.kart;
                if (r.scripted != null) r.scripted(k, dt);
                else if (r.controller != null) r.controller.Update(dt);
                else if (human != null && r.isPlayer) k.control.CopyFrom(human);
                else k.control.Clear();
            }
            ctx.track = track; ctx.karts = karts; ctx.frozen = frozen; ctx.running = phase != RacePhase.Countdown; ctx.cdRemaining = cdRemaining; ctx.race = this; ctx.time = time;
            for (int i = 0; i < karts.Count; i++) karts[i].Update(dt, ctx);
            if (!frozen) Collide(dt);
            for (int i = 0; i < entities.Count; i++) entities[i].Update(dt, this);
            stepping = false;
            if (pendingRemove.Count > 0) FlushRemovals();
            Progress(dt);
            Coins();
            if (phase == RacePhase.Racing || phase == RacePhase.Finished) UpdatePositions(false);
            CheckFinish(dt);
        }

        void Collide(float dt)
        {
            var ks = karts; float rr = Cfg.KartTune.radius * 2f;
            for (int i = 0; i < ks.Count; i++) for (int j = i + 1; j < ks.Count; j++)
            {
                var a = ks[i]; var b = ks[j];
                if (a.respawnT >= 0f || b.respawnT >= 0f || a.intangible || b.intangible) continue;
                float dx = b.pos.x - a.pos.x, dz = b.pos.z - a.pos.z;
                float d2 = dx * dx + dz * dz;
                if (d2 >= rr * rr || Mathf.Abs(b.pos.y - a.pos.y) > 1.6f) continue;
                float d = Mathf.Sqrt(d2); if (d == 0f) d = 0.001f;
                float nx = dx / d, nz = dz / d, overlap = rr - d;
                float ma = a.stats.mass, mb = b.stats.mass, tot = ma + mb;
                a.pos.x -= nx * overlap * (mb / tot); a.pos.z -= nz * overlap * (mb / tot);
                b.pos.x += nx * overlap * (ma / tot); b.pos.z += nz * overlap * (ma / tot);
                float vn = (b.vel.x - a.vel.x) * nx + (b.vel.z - a.vel.z) * nz;
                if (vn < 0f)
                {
                    float jimp = -(1f + 0.35f) * vn / (1f / ma + 1f / mb);
                    a.vel.x -= nx * jimp / ma; a.vel.z -= nz * jimp / ma;
                    b.vel.x += nx * jimp / mb; b.vel.z += nz * jimp / mb;
                    int key = i * 16 + j; float last; if (!bumpCool.TryGetValue(key, out last)) last = -1f;
                    if (-vn > 1.5f && time - last > 0.3f)
                    {
                        bumpCool[key] = time;
                        Events.Bus.Emit("bump", new EvData { race = this, a = a, b = b, strength = -vn, pos = new Vector3((a.pos.x + b.pos.x) / 2f, Mathf.Max(a.pos.y, b.pos.y) + 0.5f, (a.pos.z + b.pos.z) / 2f) });
                        var rf = cameraTarget;
                        Sfx(a == rf ? a : b, "bump", MathX.Clamp(-vn / 10f, 0.3f, 1f));
                    }
                }
            }
        }

        void Progress(float dt)
        {
            float L = track.length; int CP = track.checkpointCount;
            for (int n = 0; n < racers.Count; n++)
            {
                var r = racers[n]; var k = r.kart;
                float d = track.DeltaS(k.q.s, r.sPrev);
                if (Mathf.Abs(d) > L / 3f) d = 0f;
                r.sPrev = k.q.s;
                if (phase == RacePhase.Countdown) continue;
                r.dist += d;
                // ordered checkpoints; the line counts only after all gates
                while (r.cpIndex < CP && r.dist >= r.lapsDone * L + track.checkpoints[r.cpIndex]) r.cpIndex++;
                if (r.cpIndex >= CP && r.dist >= (r.lapsDone + 1) * L && !r.finished)
                {
                    r.lapsDone++; r.cpIndex = 1;
                    float lapTime = time - r.lapStart; r.lapStart = time; r.lapTimes.Add(lapTime);
                    if (r.bestLap < 0f || lapTime < r.bestLap) r.bestLap = lapTime;
                    r.lap = Mathf.Min(laps, r.lapsDone + 1);
                    Events.Bus.Emit("lap", new EvData { race = this, racer = r, kart = k, lap = r.lapsDone, lapTime = lapTime, time = time, final = r.lapsDone == laps - 1 });
                    if (r.isPlayer && r.lapsDone < laps) Sfx(k, r.lapsDone == laps - 1 ? "final_lap" : "lap", 1f);
                    if (r.isPlayer && r.lapsDone == laps - 1) GameAudio.SetMusicTempoScale(1.12f);
                    if (r.lapsDone >= laps) FinishRacer(r);
                }
                r.s = k.q.s;
                // wrong way
                if (r.isPlayer && phase == RacePhase.Racing)
                {
                    float along = k.vel.x * k.q.tangent.x + k.vel.z * k.q.tangent.z;
                    float sp = Mathf.Sqrt(k.vel.x * k.vel.x + k.vel.z * k.vel.z);
                    bool bad = sp > 3f && along < -0.35f * sp;
                    r.wrongT = bad ? r.wrongT + dt : Mathf.Max(0f, r.wrongT - dt * 2f);
                    bool on = r.wrongT > R.wrongWayTime;
                    if (on != r.wrongWay) { r.wrongWay = on; Events.Bus.Emit("wrongway", new EvData { race = this, racer = r, on = on }); }
                }
                else r.wrongWay = false;
            }
        }

        void FinishRacer(Racer r)
        {
            if (r.finished) return;
            r.finished = true; r.finishTime = time; r.finishOrder = ++finishCount; r.kart.finished = true;
            r.position = r.finishOrder;
            Events.Bus.Emit("finish", new EvData { race = this, racer = r, kart = r.kart, position = r.finishOrder, time = r.finishTime });
            if (r.isPlayer)
            {
                Sfx(r.kart, "finish", 1f);
                phase = RacePhase.Finished; finishTimer = 0f;
                if (r.controller == null) { r.controller = new AIDriver(r.kart, this, new AiOptions { difficulty = "normal", rubber = false, skill = 0.95f, seed = 99 }); r.autoCtl = true; r.afterFinish = true; }
            }
        }

        void Coins()
        {
            var p = player;
            if (p == null || coinState.Length == 0 || phase == RacePhase.Countdown) return;
            var k = p.kart; var coins = track.coins;
            for (int i = 0; i < coins.Count; i++)
            {
                if (coinState[i] == 0) continue;
                var c = coins[i].pos;
                float dx = c.x - k.pos.x, dz = c.z - k.pos.z;
                if (dx * dx + dz * dz < 2.6f * 2.6f && Mathf.Abs(c.y - (k.pos.y + 0.8f)) < 2.4f)
                {
                    coinState[i] = 0; coinsLeft--; p.coins += R.coinValue;
                    Events.Bus.Emit("coin", new EvData { race = this, racer = p, kart = k, total = p.coins, pos = c });
                    Sfx(k, "coin", 0.7f);
                }
            }
        }

        static double OrderKey(Racer r) { return r.finished ? 1e9 - r.finishTime : r.dist; }

        public void UpdatePositions(bool silent)
        {
            // insertion sort by (key desc, index asc): 8 elements, no allocation
            for (int i = 1; i < order.Count; i++)
            {
                var x = order[i]; double kx = OrderKey(x); int j = i - 1;
                while (j >= 0 && (OrderKey(order[j]) < kx || (OrderKey(order[j]) == kx && order[j].index > x.index))) { order[j + 1] = order[j]; j--; }
                order[j + 1] = x;
            }
            for (int i = 0; i < order.Count; i++)
            {
                var r = order[i]; int pos = i + 1;
                if (r.position != pos)
                {
                    int from = r.position; r.position = pos;
                    if (!silent)
                    {
                        Events.Bus.Emit("position", new EvData { race = this, racer = r, from = from, to = pos });
                        if (r.isPlayer && phase == RacePhase.Racing) Sfx(r.kart, pos < from ? "position_up" : "position_down", 0.6f);
                    }
                }
            }
        }

        void CheckFinish(float dt)
        {
            if (results != null) return;
            bool everyone = true; foreach (var r in racers) if (!r.finished) { everyone = false; break; }
            if (phase == RacePhase.Finished) finishTimer += dt;
            if (everyone || (phase == RacePhase.Finished && finishTimer > R.postFinishTimeout)) BuildResults();
        }

        bool quiet;      // SkipToResults: no sound effects while the rest of the race is fast-forwarded
        /// <summary>The player has finished and does not want to watch the rivals come in: simulate the rest of the race at once (silently) until the
        /// results are built - the same results waiting would have given. False when there is nothing to skip (still racing, or results already up).</summary>
        public bool SkipToResults()
        {
            if (disposed || phase != RacePhase.Finished || results != null) return false;
            quiet = true;
            try { int guard = Mathf.CeilToInt((R.postFinishTimeout + 1f) / SIM); while (results == null && !disposed && guard-- > 0) Step(SIM, null); }
            finally { quiet = false; }
            if (results == null && !disposed) BuildResults();
            acc = 0f; alpha = 1f;
            return results != null;
        }

        void BuildResults()
        {
            UpdatePositions(true);
            var res = new RaceResults { track = track.id, trackName = track.name, laps = laps, difficulty = difficulty, mode = mode };
            for (int i = 0; i < order.Count; i++)
            {
                var r = order[i];
                int points = i < R.points.Length ? R.points[i] : 0;
                r.points = points;
                res.entries.Add(new RaceResultEntry
                {
                    racerId = r.id, name = r.name, isPlayer = r.isPlayer, driverId = r.driverDef.id, kartId = r.kartDef.id, position = i + 1,
                    time = r.finished ? r.finishTime : -1f, finished = r.finished, bestLap = r.bestLap, points = points, coins = r.coins,
                });
            }
            RaceResultEntry pe = null; foreach (var e in res.entries) if (e.isPlayer) { pe = e; break; }
            if (pe != null)
            {
                int bonus = pe.position - 1 < R.finishBonusCoins.Length ? R.finishBonusCoins[pe.position - 1] : 0;
                res.player = new PlayerResult { entry = pe, coinsCollected = pe.coins, coinBonus = bonus, coinsTotal = pe.coins + bonus, lapTimes = new List<float>(player.lapTimes) };
            }
            results = res;
            Events.Bus.Emit("results", new EvData { race = this, results = res });
        }

        // ------------------------------------------------------------------ state for HUD / tests / debug hooks
        public RaceStateDto GetState()
        {
            var s = new RaceStateDto
            {
                phase = phase.ToString().ToLowerInvariant(), time = (float)Math.Round(time, 2), track = track.id, laps = laps, countdown = Mathf.Max(0f, cdRemaining),
                resultsReady = results != null, simSteps = simSteps, coinsLeft = coinsLeft,
                items = items != null ? items.Summary() : "",
            };
            foreach (var r in racers)
            {
                s.racers.Add(new RacerStateDto
                {
                    name = r.name, isPlayer = r.isPlayer, position = r.position, lap = r.finished ? laps : Mathf.Min(laps, r.lapsDone + 1), lapsDone = r.lapsDone,
                    s = r.kart.q.s, dist = r.dist, speed = r.kart.vF, finished = r.finished, finishTime = r.finishTime, bestLap = r.bestLap,
                    item = r.kart.heldItem != null ? r.kart.heldItem.id : "", coins = r.coins, drifting = r.kart.drifting, surface = r.kart.surface,
                    respawning = r.kart.respawnT >= 0f, extra = items != null ? items.Describe(r.kart) : "",
                });
            }
            return s;
        }

        // ------------------------------------------------------------------ teardown
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Events.Bus.Emit("race:dispose", new EvData { race = this });
            foreach (var u in unsubs) u();
            unsubs.Clear();
            foreach (var e in entities.ToArray()) { entities.Remove(e); if (EntityRemoved != null) EntityRemoved(e); }
            foreach (var k in karts) k.events.Clear();
            racers.Clear(); karts.Clear();
        }
    }

    [Serializable]
    public sealed class RacerStateDto
    {
        public string name, item, surface, extra; public bool isPlayer, finished, drifting, respawning;
        public int position, lap, lapsDone, coins; public float s, dist, speed, finishTime, bestLap;
    }

    [Serializable]
    public sealed class RaceStateDto
    {
        public string phase, track, items; public float time, countdown; public int laps, simSteps, coinsLeft; public bool resultsReady;
        public List<RacerStateDto> racers = new List<RacerStateDto>();
    }
}
