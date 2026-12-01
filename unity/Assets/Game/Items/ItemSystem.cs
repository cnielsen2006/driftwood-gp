// ItemSystem: item boxes, roulette, held items, projectiles / traps, driver abilities, hit handling and warnings.
// Port of src/items/ItemSystem.js. Plain C# (no scene objects): a whole race with items can be simulated headlessly. The render half lives in
// ItemViews.cs (ItemSystemView, created in Attach when a RaceView exists); particles reach the screen through the IItemFx sink.
//
//   Registration: Race.ItemSystemFactory is set automatically (RuntimeInitializeOnLoadMethod / InitializeOnLoadMethod); tests call ItemSystem.Register().
//   var sys = ItemSystem.Of(race);        // race.items as ItemSystem (null when none)
//
// Public API (web names in brackets)
//   sys.GiveItem(kart, id, uses = -1, silent = false)  put an item straight in the slot (cancels any roulette)         [giveItem]
//   sys.UseItem(kart, force, backward?)                fire the held item (what the useItem button does)               [useItem]
//   sys.UseAbility(kart, force, abilityId)             once-per-race driver ability                                    [useAbility]
//   sys.Hit(target, type, duration, factor, source, itemId, grace)   status hit with shield / invulnerable / grace rules -> landed [hit]
//   sys.ThreatsFor(kart, list)                         incoming homing attacks / anchors targeting `kart`              [threatsFor]
//   sys.Describe(kart) / sys.EffectsOf(kart, list) / sys.HasEffect(kart, "spin")   debug / tests                        [describe]
//   sys.Roulette(kart, out shown, out t, out dur)      true while the roulette runs                                    [rouletteOf]
//   sys.S(kart)                                        per-kart state: roulette, grace, blind (sandstorm), ink, ghost, hits, squash ...
//   sys.enabled / abilitiesEnabled                     false in time trial (no boxes, no abilities) or when RaceOptions.items == false
//   sys.ents / sys.traps / sys.stats                   live entities, traps, counters { pickups, uses, hits, blocks, abilities, byItem }
//   sys.EntityAdded / EntityRemoved                    for views; sys.fx = particle sink (null headless); sys.cameraShake = camera shake sink
// Events on the global bus (EvData: race, kart / target, racer, ...): "item:pickup" {kart, extra = ItemBoxState}  "item:ready" {kart, item}
//   "item:use" {kart, item, n = uses left}  "item:hit" {target, kart = target, sourceKart, item, type}  "item:block" {target, sourceKart, item}
//   "ability:use" {kart, name = item = ability id}.  Magnet steals report "item:hit" with type "steal" and name = stolen item id.
// Unity-space notes: all positions are Unity world positions; headings increase to the right (forward = (sin h, 0, cos h)).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    /// <summary>Particle sink used by the sim (web: sys.fx.emit). Null while headless.</summary>
    public interface IItemFx
    {
        void Emit(bool add, Vector3 p, Vector3 v, float life, float size0, float size1, int color0, int color1, float a0, float a1, float gravity, float drag);
    }

    public struct Threat { public string kind; public float dist, time; public ItemEntity entity; }
    public struct RivalInfo { public Kart kart; public float ds, lat, d; }

    /// <summary>Per-kart item state (web: sys.S(kart)).</summary>
    public sealed class KartItemState
    {
        public bool rolling; public float rollT, rollDur, rollTick; public int rollN; public string shown;
        public float grace, blind, ink, ghost, useCool, squash; public string lastItem; public int hits;
        public bool fireBack, fireBackSet;           // set by ItemAI (web: control.fireBack)
        public float heldT;
    }

    public sealed class ItemStats
    {
        public int pickups, uses, hits, blocks, abilities;
        public int[] byItem = new int[ItemData.All.Length];
    }

    [Serializable] public sealed class ItemInfoDto { public string item, ability; public int uses, hits; public bool rolling, abilityUsed; public string[] effects; }
    [Serializable] public sealed class ItemSummaryDto { public int pickups, uses, hits, blocks, abilities, entities, traps, boxesActive, boxes; public bool enabled; }

    public sealed class ItemSystem : IItemSystem, IRaceEntityView
    {
        public const float RouletteTime = 1.2f, BoxRespawn = 3.5f, BoxShare = 0.9f, BoxRadius = 2.1f;

        public readonly Race race; public readonly Track track;
        public readonly string mode; public readonly bool timeTrial, enabled, abilitiesEnabled;
        public readonly bool visibleItems;             // RaceOptions.visibleItems: boxes show the item they hold and give exactly that (no roulette)
        readonly Rng boxRng;                           // what the visible boxes hold (own stream: the roulette stream is untouched)
        public readonly Rng rng;                       // roulette stream (web: sys.rng)
        public readonly Rng simRng;                    // gameplay randomness that the web draws from Math.random (slick spin direction, bounce phase...)
        public IItemFx fx; public Action<float> cameraShake;
        public float t;
        public readonly List<ItemEntity> ents = new List<ItemEntity>();
        public readonly List<TrapEntity> traps = new List<TrapEntity>();
        public readonly ItemStats stats = new ItemStats();
        public readonly List<ItemBoxState> boxes;
        public bool hasCave; public float caveFrom, caveTo;
        public string lastMagnet; public int lastMagnetPulled;
        public event Action<ItemEntity> EntityAdded, EntityRemoved;

        KartItemState[] states = new KartItemState[16];
        readonly Dictionary<Kart, ItemAI> ai = new Dictionary<Kart, ItemAI>();
        readonly List<Action> unsubs = new List<Action>();
        readonly Func<double> rngFn;
        ItemSystemView view;

        // ------------------------------------------------------------------ registration
        public static void Register() { Race.ItemSystemFactory = r => new ItemSystem(r); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)] static void AutoRegister() { Register(); }
#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod] static void EditorRegister() { Register(); }
#endif

        public static ItemSystem Of(Race race) { return race != null ? race.items as ItemSystem : null; }

        // ------------------------------------------------------------------ construction
        public ItemSystem(Race race)
        {
            this.race = race; track = race.track; boxes = race.itemBoxes;
            mode = (race.mode ?? "race").ToLowerInvariant();
            timeTrial = mode.Contains("trial");
            enabled = !timeTrial && race.opts.items;
            abilitiesEnabled = !timeTrial && race.opts.items;
            rng = new Rng(unchecked(race.opts.seed * 131 + 17)); simRng = new Rng(unchecked(race.opts.seed * 7 + 3));
            rngFn = () => rng.Next();
            visibleItems = enabled && race.opts.visibleItems; boxRng = new Rng(unchecked(race.opts.seed * 53 + 29));
            if (visibleItems) for (int i = 0; i < boxes.Count; i++) boxes[i].item = RollBox(boxes[i]);
            FindCave();
            if (!enabled) for (int i = 0; i < boxes.Count; i++) { boxes[i].active = false; boxes[i].respawn = 0f; }
            foreach (var k in race.karts) InitKart(k);
            if (timeTrial) foreach (var r in race.racers) if (r.isPlayer) GiveItem(r.kart, "chili", 3, true);
        }

        /// <summary>Tunnel range of the track (a section with style "cave", or def.extra["cave"] = {from, to}): the anchor falls from just under the roof there.</summary>
        void FindCave()
        {
            var d = track.def; hasCave = false;
            if (d.sections != null) foreach (var s in d.sections) if (s.style == "cave") { hasCave = true; caveFrom = s.from; caveTo = s.to; return; }
            object o; if (d.extra != null && d.extra.TryGetValue("cave", out o) && o != null)
            {
                var dict = o as System.Collections.IDictionary;
                if (dict != null && dict.Contains("from") && dict.Contains("to")) { hasCave = true; caveFrom = Convert.ToSingle(dict["from"]); caveTo = Convert.ToSingle(dict["to"]); return; }
                var arr = o as float[]; if (arr != null && arr.Length >= 2) { hasCave = true; caveFrom = arr[0]; caveTo = arr[1]; }
            }
        }

        void InitKart(Kart k)
        {
            S(k); k.abilityUsed = false; k.ghosted = false;
            unsubs.Add(k.events.On("shieldpop", d => BubblePop(k)));
        }

        // ------------------------------------------------------------------ per-kart state
        public KartItemState S(Kart kart)
        {
            int i = kart.index;
            if (i >= states.Length) Array.Resize(ref states, Math.Max(i + 1, states.Length * 2));
            var s = states[i]; if (s == null) states[i] = s = new KartItemState();
            return s;
        }

        public ItemAI AiFor(Kart kart, AIDriver driver)
        {
            ItemAI a; if (!ai.TryGetValue(kart, out a)) { a = new ItemAI(this, kart, driver); ai[kart] = a; }
            return a;
        }
        IItemAI IItemSystem.AiFor(Kart kart, AIDriver driver) { return AiFor(kart, driver); }

        void BubblePop(Kart k)
        {
            if (fx == null) return;
            var p = k.visPos;
            for (int i = 0; i < 24; i++)
            {
                float a = R() * 6.28f, u = R() * 2f - 1f, r = Mathf.Sqrt(1f - u * u), sp = 3f + R() * 4f;
                Emit(true, p.x + Mathf.Cos(a) * r * 1.4f, p.y + 0.9f + u * 1.2f, p.z + Mathf.Sin(a) * r * 1.4f, Mathf.Cos(a) * r * sp, u * sp * 0.6f + 1f, Mathf.Sin(a) * r * sp, 0.5f, 0.4f, 0.1f, 0xdff8ff, 0x7fe3ff, 0.95f, 0f, 0f, 2f);
            }
        }

        public bool CanTake(Kart kart) { return kart.heldItem == null && !S(kart).rolling; }

        // ------------------------------------------------------------------ item boxes
        void BoxStep(float dt)
        {
            if (!enabled) return;
            var karts = race.karts;
            for (int i = 0; i < boxes.Count; i++)
            {
                var b = boxes[i];
                // a box that was *just* broken can still be collected by karts arriving in the same pack (back markers are not starved)
                bool fresh = !b.active && b.respawn > BoxRespawn - BoxShare;
                if (!b.active && !fresh) { b.respawn -= dt; if (b.respawn <= 0f) { b.active = true; b.respawn = 0f; if (visibleItems) b.item = RollBox(b); if (view != null) view.BoxRespawned(i); } continue; }
                if (!b.active) b.respawn -= dt;
                for (int n = 0; n < karts.Count; n++)
                {
                    var k = karts[n];
                    if (k.respawnT >= 0f || k.finished || !CanTake(k)) continue;
                    float dx = k.pos.x - b.pos.x, dz = k.pos.z - b.pos.z;
                    if (dx * dx + dz * dz > BoxRadius * BoxRadius || Mathf.Abs(k.pos.y + 0.6f - b.pos.y) > 2.6f) continue;
                    if (b.active) { b.active = false; b.respawn = BoxRespawn; }
                    Pickup(k, b);
                    if (!fresh) break;
                }
            }
        }

        static readonly int[] BurstCols = { 0xff5a4f, 0xffd60a, 0x35d07f, 0x16b8d9, 0xb36bff, 0xff7ad9 };

        void Pickup(Kart kart, ItemBoxState box)
        {
            stats.pickups++;
            var s = S(kart);
            if (box.item == null) { s.rolling = true; s.rollT = 0f; s.rollDur = RouletteTime; s.shown = ItemData.Ids[(int)(rng.Next() * ItemData.Ids.Length)]; s.rollTick = 0f; s.rollN = 0; }
            if (fx != null)
            {
                for (int i = 0; i < 26; i++)
                {
                    int c = BurstCols[i % BurstCols.Length]; float a = R() * Mathf.PI * 2f, u = R() * 2f - 1f, r = Mathf.Sqrt(1f - u * u), sp = 3f + R() * 6f;
                    Emit(true, box.pos.x, box.pos.y, box.pos.z, Mathf.Cos(a) * r * sp, u * sp + 2f, Mathf.Sin(a) * r * sp, 0.55f + R() * 0.3f, 0.45f, 0.08f, c, c, 1f, 0f, 9f, 1.2f);
                }
                Emit(true, box.pos.x, box.pos.y, box.pos.z, 0f, 0f, 0f, 0.22f, 1.2f, 4.5f, 0xffffff, 0xfff2a0, 0.9f, 0f);
            }
            race.Sfx(kart, "item_box", 0.9f);
            Events.Bus.Emit("item:pickup", new EvData { race = race, kart = kart, racer = kart.racer, extra = box });
            if (box.item != null) GiveItem(kart, box.item);       // visible box: what you saw is what you get, straight away
        }

        /// <summary>Visible-items mode: what a box holds until it is next broken. Every item is weighted by its mean roulette weight over all race positions
        /// (the box cannot know who will take it), and the boxes of one row all show different items, so a row is a real choice.</summary>
        string RollBox(ItemBoxState box)
        {
            var all = ItemData.All; double sum = 0; var w = new double[all.Length];
            for (int i = 0; i < all.Length; i++)
            {
                double x = 0; foreach (float v in all[i].weights) x += v; x /= all[i].weights.Length;
                if (all[i].id == box.item) x = 0;                                                                              // a respawned box always changes
                foreach (var o in boxes) if (o != box && o.row == box.row && o.item == all[i].id) { x = 0; break; }
                w[i] = x; sum += x;
            }
            if (sum <= 0) return all[(int)(boxRng.Next() * all.Length) % all.Length].id;
            double r = boxRng.Next() * sum;
            for (int i = 0; i < w.Length; i++) { r -= w[i]; if (r <= 0 && w[i] > 0) return all[i].id; }
            for (int i = w.Length - 1; i >= 0; i--) if (w[i] > 0) return all[i].id;
            return "chili";
        }

        // ------------------------------------------------------------------ roulette
        public bool Roulette(Kart kart, out string shown, out float t, out float dur)
        {
            var s = S(kart); shown = s.shown; t = s.rollT; dur = s.rollDur; return s.rolling;
        }

        void RouletteStep(Kart kart, float dt)
        {
            var s = S(kart); if (!s.rolling) return;
            s.rollT += dt; s.rollTick += dt;
            float u = s.rollT / s.rollDur, gap = 0.07f + 0.11f * u * u;
            if (s.rollTick >= gap)
            {
                s.rollTick = 0f; s.rollN++;
                string id; do { id = ItemData.Ids[(int)(rng.Next() * ItemData.Ids.Length)]; } while (id == s.shown);
                s.shown = id;
                if (kart == race.cameraTarget && kart.isPlayer) GameAudio.Sfx("item_roll", 0.55f, 0f, 0.9f + 0.5f * u);
            }
            if (s.rollT >= s.rollDur)
            {
                s.rolling = false;
                GiveItem(kart, ChooseItem(kart));
            }
        }

        /// <summary>Roulette outcome for this kart right now (position weighted + sensible rerolls).</summary>
        public string ChooseItem(Kart kart)
        {
            var s = S(kart); int total = race.racers.Count, pos = kart.racer != null ? kart.racer.position : total;
            return ItemData.Roll(pos, total, new RollContext { rivalsAhead = pos - 1, rivalsBehind = total - pos, shielded = kart.shielded, last = s.lastItem }, rngFn);
        }

        public bool GiveItem(Kart kart, string id, int uses = -1, bool silent = false)
        {
            var def = ItemData.ById(id); if (def == null) return false;
            var s = S(kart);
            s.rolling = false;
            int n = uses >= 0 ? uses : def.uses;
            kart.heldItem = new HeldItem { id = id, uses = n, max = n };
            s.lastItem = id; s.heldT = 0f;
            if (!silent)
            {
                race.Sfx(kart, "item_ready", 0.8f);
                Events.Bus.Emit("item:ready", new EvData { race = race, kart = kart, racer = kart.racer, item = id });
            }
            return true;
        }

        // ------------------------------------------------------------------ use
        /// <summary>Fire the held item. backward: null = decide from the controls (AI flag / human holds brake without throttle).</summary>
        public bool UseItem(Kart kart, bool force = false, bool? backward = null)
        {
            var held = kart.heldItem; if (held == null) return false;
            var s = S(kart);
            if (!force && (!kart.controllable || race.phase == RacePhase.Countdown || s.useCool > 0f)) return false;
            var c = kart.control;
            bool back;
            if (backward.HasValue) back = backward.Value;
            else if (kart.racer != null && kart.racer.controller != null && s.fireBackSet) back = s.fireBack;
            else back = c.brake > 0.5f && c.throttle < 0.5f;
            if (!ItemUse.UseItem(this, kart, held, back)) return false;
            held.uses--; s.useCool = held.id == "triple" ? 0.35f : 0.15f;
            int left = Math.Max(0, held.uses);
            if (held.uses <= 0) { kart.heldItem = null; s.lastItem = held.id; }
            stats.uses++; int ix = ItemData.IndexOf(held.id); if (ix >= 0) stats.byItem[ix]++;
            Events.Bus.Emit("item:use", new EvData { race = race, kart = kart, racer = kart.racer, item = held.id, n = left });
            return true;
        }

        public bool UseAbility(Kart kart, bool force = false, string abilityId = null)
        {
            if (!force && (!abilitiesEnabled || kart.abilityUsed || race.phase == RacePhase.Countdown || !kart.controllable)) return false;
            var def = abilityId != null ? ItemData.AbilityById(abilityId) : ItemData.AbilityOfDriver(kart.driverDef);
            if (def == null) return false;
            if (!ItemUse.UseAbility(this, kart, def.id)) return false;
            kart.abilityUsed = true; stats.abilities++;
            Events.Bus.Emit("ability:use", new EvData { race = race, kart = kart, racer = kart.racer, name = def.id, item = def.id });
            return true;
        }
        public AbilityInfo AbilityOf(Kart kart) { return ItemData.AbilityOfDriver(kart.driverDef); }

        // ------------------------------------------------------------------ hits
        /// <summary>
        /// Apply a status hit. type: spin | stun | slow | slide. duration / factor &lt; 0 = Kart defaults; grace &lt; 0 = default (1 s extra grace on top of the duration).
        /// Returns true if it landed. Respects shield / invulnerable / ghost / respawn and grants a short grace so nobody is chain-stunned (slow hits never do).
        /// </summary>
        public bool Hit(Kart target, string type, float duration, float factor, Kart source, string itemId, float grace = -1f)
        {
            var S_ = S(target);
            if (target.ghosted || target.intangible) return false;
            if (target.respawnT >= 0f || target.invulnerable) return false;
            if (S_.grace > 0f && type != "slow") return false;
            bool wasShield = target.shielded;
            bool landed = target.Hit(type, duration, factor, source != null ? source.name : null, false, source);
            if (!landed)
            {
                if (wasShield) { stats.blocks++; Events.Bus.Emit("item:block", new EvData { race = race, target = target, kart = target, racer = target.racer, sourceKart = source, item = itemId }); }
                return false;
            }
            if (type != "slow") S_.grace = (duration > 0f ? duration : 1.2f) + (grace >= 0f ? grace : 1f);
            S_.hits++; stats.hits++;
            if (target == race.cameraTarget) Shake(type == "slow" ? 0.15f : 0.45f);
            Events.Bus.Emit("item:hit", new EvData { race = race, target = target, kart = target, racer = target.racer, sourceKart = source, item = itemId, type = type });
            return true;
        }

        public void Shake(float amount) { if (cameraShake != null) cameraShake(amount); }
        public void ShakeFor(Kart k, float amount) { if (k == race.cameraTarget) Shake(amount); }

        // ------------------------------------------------------------------ entities
        public T Add<T>(T e) where T : ItemEntity
        {
            ents.Add(e);
            var tr = e as TrapEntity; if (tr != null) traps.Add(tr);
            if (EntityAdded != null) EntityAdded(e);
            return e;
        }
        void RemoveEntity(ItemEntity e)
        {
            var tr = e as TrapEntity; if (tr != null) traps.Remove(tr);
            if (EntityRemoved != null) EntityRemoved(e);
            e.Dispose(this);
        }
        public void Later(float delay, Action<ItemSystem> fn) { Add(new TimerEntity(delay, fn)); }
        /// <summary>Remove every live entity (tests / scenario resets).</summary>
        public void ClearEntities() { for (int i = ents.Count - 1; i >= 0; i--) { var e = ents[i]; ents.RemoveAt(i); RemoveEntity(e); } }

        static readonly List<Threat> tmpThreats = new List<Threat>();
        /// <summary>Incoming attacks aimed at `kart` into `into` (cleared first). Returns the count.</summary>
        public int ThreatsFor(Kart kart, List<Threat> into)
        {
            into.Clear();
            for (int i = 0; i < ents.Count; i++)
            {
                var e = ents[i];
                if (e.threat && e.target == kart && !e.done) into.Add(new Threat { kind = e.kind, dist = e.DistTo(), time = e.Eta(), entity = e });
            }
            return into.Count;
        }
        public List<Threat> ThreatsFor(Kart kart) { var l = new List<Threat>(); ThreatsFor(kart, l); return l; }
        public bool HasThreat(Kart kart) { for (int i = 0; i < ents.Count; i++) { var e = ents[i]; if (e.threat && e.target == kart && !e.done) return true; } return false; }

        // ------------------------------------------------------------------ spatial helpers (AI + abilities)
        /// <summary>Rivals relative to `kart` into `into` (cleared first): ds = metres ahead along the track (+ = ahead), lat = lateral offset difference, d = distance.</summary>
        public void Rivals(Kart kart, float maxD, List<RivalInfo> into)
        {
            into.Clear();
            var ks = race.karts;
            for (int i = 0; i < ks.Count; i++)
            {
                var o = ks[i];
                if (o == kart || o.respawnT >= 0f) continue;
                float ds = track.DeltaS(o.q.s, kart.q.s);
                float dx = o.pos.x - kart.pos.x, dz = o.pos.z - kart.pos.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > maxD && Mathf.Abs(ds) > maxD) continue;
                into.Add(new RivalInfo { kart = o, ds = ds, lat = o.q.lateral - kart.q.lateral, d = d });
            }
        }
        public Kart Leader() { return race.order.Count > 0 ? race.order[0].kart : race.karts[0]; }
        public Kart KartAhead(Kart kart)
        {
            int p = kart.racer != null ? kart.racer.position : 1;
            for (int i = 0; i < race.racers.Count; i++) if (race.racers[i].position == p - 1) return race.racers[i].kart;
            return null;
        }
        public Kart KartBehind(Kart kart)
        {
            int p = kart.racer != null ? kart.racer.position : 1;
            for (int i = 0; i < race.racers.Count; i++) if (race.racers[i].position == p + 1) return race.racers[i].kart;
            return null;
        }
        public bool IsLeading(Kart kart) { return (kart.racer != null ? kart.racer.position : 1) == 1; }

        // ------------------------------------------------------------------ cosmetic helpers
        public static float R() { return Fx.Rand(); }
        public void Emit(bool add, float x, float y, float z, float vx, float vy, float vz, float life, float size0, float size1, int c0, int c1, float a0, float a1, float gravity = 0f, float drag = 0f)
        {
            if (fx != null) fx.Emit(add, new Vector3(x, y, z), new Vector3(vx, vy, vz), life, size0, size1, c0, c1, a0, a1, gravity, drag);
        }

        // ------------------------------------------------------------------ simulation step (entity contract)
        public void Update(float dt, Race race_)
        {
            t += dt;
            bool racing = race.phase != RacePhase.Countdown;
            var ks = race.karts;
            for (int i = 0; i < ks.Count; i++)
            {
                var k = ks[i]; var s = S(k);
                if (s.grace > 0f) s.grace -= dt;
                if (s.useCool > 0f) s.useCool -= dt;
                if (s.blind > 0f) s.blind -= dt;
                if (s.ink > 0f) s.ink -= dt;
                if (s.squash > 0f) s.squash -= dt;
                if (s.ghost > 0f) { s.ghost -= dt; if (s.ghost <= 0f) { k.ghosted = false; k.intangible = false; } }
                if (racing)
                {
                    if (s.rolling) RouletteStep(k, dt);
                    if (k.pressedUseItem) UseItem(k);
                    if (k.pressedAbility) UseAbility(k);
                }
            }
            if (racing) BoxStep(dt);
            for (int i = ents.Count - 1; i >= 0; i--)
            {
                var e = ents[i];
                if (!e.Update(dt, this)) { ents.RemoveAt(i); RemoveEntity(e); }
            }
        }

        // ------------------------------------------------------------------ view hooks (IRaceEntityView)
        public void Attach(RaceView v) { view = new ItemSystemView(this, v); }
        public void UpdateVisual(float alpha, float dt, RaceView v) { if (view != null) view.Tick(alpha, dt); }
        public void Dispose()
        {
            if (view != null) { view.Dispose(); view = null; }
            Release(); fx = null; cameraShake = null;
        }

        // ------------------------------------------------------------------ debug / state
        public bool HasEffect(Kart k, string e)
        {
            var s = S(k);
            switch (e)
            {
                case "boost": return k.boosting;
                case "shield": return k.shielded;
                case "spin": return k.spinning;
                case "stun": return k.stunned;
                case "slow": return k.slowTime > 0f;
                case "slide": return k.slideTime > 0f;
                case "invuln": return k.invulnTime > 0f;
                case "ghost": return k.ghosted;
                case "blind": return s.blind > 0f;
                case "ink": return s.ink > 0f;
                case "grace": return s.grace > 0f;
                case "rolling": return s.rolling;
            }
            return false;
        }
        static readonly string[] EffectNames = { "boost", "shield", "spin", "stun", "slow", "slide", "invuln", "ghost", "blind", "ink", "grace", "rolling" };
        public void EffectsOf(Kart k, List<string> into) { into.Clear(); foreach (var e in EffectNames) if (HasEffect(k, e)) into.Add(e); }

        public ItemInfoDto DescribeInfo(Kart kart)
        {
            var s = S(kart); var fxs = new List<string>(); EffectsOf(kart, fxs); var def = AbilityOf(kart);
            return new ItemInfoDto { item = kart.heldItem != null ? kart.heldItem.id : null, uses = kart.heldItem != null ? kart.heldItem.uses : 0, rolling = s.rolling, ability = def != null ? def.id : null, abilityUsed = kart.abilityUsed, effects = fxs.ToArray(), hits = s.hits };
        }
        public string Describe(Kart kart) { return JsonUtility.ToJson(DescribeInfo(kart)); }

        public ItemSummaryDto SummaryInfo()
        {
            int active = 0; foreach (var b in boxes) if (b.active) active++;
            return new ItemSummaryDto { pickups = stats.pickups, uses = stats.uses, hits = stats.hits, blocks = stats.blocks, abilities = stats.abilities, entities = ents.Count, traps = traps.Count, boxesActive = active, boxes = boxes.Count, enabled = enabled };
        }
        public string Summary() { return JsonUtility.ToJson(SummaryInfo()); }

        // debug helpers (index null = the human player)
        Racer RacerAt(int index) { return index < 0 ? race.player : (index < race.racers.Count ? race.racers[index] : null); }
        public bool DebugGive(string id, int index = -1) { var r = RacerAt(index); return r != null && GiveItem(r.kart, id); }
        public bool DebugUse(int index = -1) { var r = RacerAt(index); return r != null && UseItem(r.kart, true); }
        public bool DebugAbility(int index = -1, string abilityId = null) { var r = RacerAt(index); return r != null && UseAbility(r.kart, true, abilityId); }

        public void Release()
        {
            foreach (var u in unsubs) u(); unsubs.Clear();
            for (int i = ents.Count - 1; i >= 0; i--) { var e = ents[i]; if (EntityRemoved != null) EntityRemoved(e); e.Dispose(this); }
            ents.Clear(); traps.Clear();
        }
    }
}
