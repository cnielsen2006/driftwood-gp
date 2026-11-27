// Item entities (sim side): projectiles, traps, homing birds, the anchor strike, the big wave and the small effect entities (rings, domes,
// lightning, timers...). Ports of src/items/{projectile,trap,homing,anchor,fxkit}.js and the inline entities of the item / ability modules.
// Plain C# - the views (ItemViews.cs) create the GameObjects for each entity type when ItemSystem.EntityAdded fires.
//
// Contract: Update(dt, sys) -> false when finished (the system removes the entity). `kind` is the web entity kind ("coconut", "pie", "crab",
// "slick", "gull", "parrot", "anchor", "wave", ...), `threat` marks homing attacks / anchors that the HUD warns about, `target` is the victim.
using System;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public abstract class ItemEntity
    {
        public string kind, itemId; public bool threat, done; public Kart owner, target;
        public virtual bool IsTrap { get { return false; } }
        public virtual float DistTo() { return 0f; }
        public virtual float Eta() { return 0f; }
        public abstract bool Update(float dt, ItemSystem sys);
        public virtual void Dispose(ItemSystem sys) { }
    }

    public struct HitSpec
    {
        public string type; public float duration, factor, grace;
        public HitSpec(string type, float duration, float factor = -1f, float grace = -1f) { this.type = type; this.duration = duration; this.factor = factor; this.grace = grace; }
    }

    public struct TrailSpec { public bool has, add; public int color0, color1; public float size, life, a0; }

    // =================================================================================================== projectile
    /// <summary>Straight-line missile that follows the road surface height, bounces off the corridor walls and hits the first kart it touches (coconut, hot pie).</summary>
    public sealed class ProjectileEntity : ItemEntity
    {
        const float KartR = 1.0f;
        public Vector3 pos, prev; public float dirX, dirZ, speed, radius, hover, life, t, arm, hopPhase, gapY, visualScale = 1.3f; public bool hasGapY;
        public int bounces, bounced; public bool pie; public HitSpec hit; public TrailSpec trail;
        readonly QueryResult q = new QueryResult(); int qi = -1;

        public ProjectileEntity(ItemSystem sys, Kart owner, string kind, string itemId, Vector3 pos, float dirX, float dirZ, float speed, int bounces, float radius, HitSpec hit, TrailSpec trail, bool pie)
        {
            this.owner = owner; this.kind = kind; this.itemId = itemId ?? kind; this.pos = pos; prev = pos; this.dirX = dirX; this.dirZ = dirZ; this.speed = speed;
            this.bounces = bounces; this.radius = radius; hover = 0.6f; this.hit = hit; this.trail = trail; this.pie = pie; life = 8f; arm = 0.3f;
            hopPhase = sys.simRng.NextF() * 6f;
            sys.track.Query(this.pos, -1, q); qi = q.index;
            this.pos.y = q.height + hover; prev = this.pos;
        }

        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt; life -= dt; arm -= dt;
            if (life <= 0f) { Fizzle(sys); return false; }
            prev = pos;
            pos.x += dirX * speed * dt; pos.z += dirZ * speed * dt;
            sys.track.Query(pos, qi, q); qi = q.index;
            // walls
            float lim = q.corridor - 0.6f;
            if (Mathf.Abs(q.lateral) > lim)
            {
                float side = q.lateral > 0f ? 1f : -1f, nx = -q.right.x * side, nz = -q.right.z * side;     // inward normal
                float over = Mathf.Abs(q.lateral) - lim;
                pos.x += nx * over * 1.05f; pos.z += nz * over * 1.05f;
                float d = dirX * nx + dirZ * nz;
                if (d < 0f)
                {
                    if (bounced >= bounces) { Fizzle(sys); return false; }
                    bounced++;
                    dirX -= 2f * d * nx; dirZ -= 2f * d * nz;
                    float l = Mathf.Sqrt(dirX * dirX + dirZ * dirZ); if (l == 0f) l = 1f; dirX /= l; dirZ /= l;
                    hopPhase = 0f;
                    if (sys.fx != null)
                        for (int i = 0; i < 8; i++) sys.Emit(true, pos.x, pos.y, pos.z, (ItemSystem.R() - 0.5f) * 6f, 1f + ItemSystem.R() * 3f, (ItemSystem.R() - 0.5f) * 6f, 0.3f, 0.25f, 0.04f, 0xfff0a0, 0xff9a30, 1f, 0f, 9f);
                    sys.race.Sfx(owner, "wall_hit", 0.5f);
                }
                sys.track.Query(pos, qi, q); qi = q.index;
            }
            // follow the road with a bouncy hop
            hopPhase += dt;
            float hop = Mathf.Abs(Mathf.Sin(hopPhase * 7.5f)) * 0.35f;
            // over a gap (Cinder Peak lava jump) the track query reports a 60 m drop: glide across at the height we had instead of diving into the lava
            float gy = q.height;
            if (q.gap) { if (!hasGapY) { gapY = pos.y - hover; hasGapY = true; } gy = gapY; } else hasGapY = false;
            pos.y = gy + hover + hop;
            // trail
            if (trail.has && sys.fx != null && ItemSystem.R() < 0.8f)
            {
                float sz = trail.size > 0f ? trail.size : 0.35f;
                sys.Emit(trail.add, pos.x, pos.y - 0.1f, pos.z, (ItemSystem.R() - 0.5f) * 1.2f, 0.6f + ItemSystem.R(), (ItemSystem.R() - 0.5f) * 1.2f,
                    trail.life > 0f ? trail.life : 0.4f, sz, sz * 2.2f, trail.color0, trail.color1, trail.a0 > 0f ? trail.a0 : 0.55f, 0f);
            }
            // karts
            var ks = sys.race.karts;
            for (int n = 0; n < ks.Count; n++)
            {
                var k = ks[n];
                if (k == owner && arm > 0f) continue;
                if (k.respawnT >= 0f || k.ghosted || k.intangible || k.invulnerable) continue;
                if (sys.S(k).grace > 0f) continue;
                float dx = k.pos.x - pos.x, dz = k.pos.z - pos.z, rr = KartR + radius;
                if (dx * dx + dz * dz > rr * rr || Mathf.Abs(k.pos.y + 0.5f - pos.y) > 1.8f) continue;     // (not for karts on another level of a bridge crossing)
                Impact(sys, k);
                return false;
            }
            return true;
        }

        void Impact(ItemSystem sys, Kart k)
        {
            bool landed = sys.Hit(k, hit.type, hit.duration, hit.factor, owner, itemId, hit.grace);
            if (sys.fx != null)
            {
                int c0 = pie ? 0xffd27a : 0xffe9a0, c1 = pie ? 0xe0782a : 0xb4691f;
                for (int i = 0; i < 22; i++)
                {
                    float a = ItemSystem.R() * 6.28f, sp = 3f + ItemSystem.R() * 8f;
                    sys.Emit(true, pos.x, pos.y, pos.z, Mathf.Cos(a) * sp, 2f + ItemSystem.R() * 6f, Mathf.Sin(a) * sp, 0.5f, 0.4f, 0.06f, c0, c1, 1f, 0f, 14f);
                }
                for (int i = 0; i < 8; i++) sys.Emit(false, pos.x, pos.y, pos.z, (ItemSystem.R() - 0.5f) * 5f, 1f + ItemSystem.R() * 3f, (ItemSystem.R() - 0.5f) * 5f, 0.8f, 0.6f, 2.2f, pie ? 0xffe0b0 : 0xd8c9a8, 0xb9a98a, 0.55f, 0f, 0f, 2f);
                sys.Emit(true, pos.x, pos.y, pos.z, 0f, 0f, 0f, 0.18f, 1.0f, 4.0f, 0xffffff, 0xffd070, 0.9f, 0f);
            }
            sys.race.Sfx(k, landed ? "explosion" : "shield_pop", landed ? 0.8f : 0.6f);
            done = true;
        }

        void Fizzle(ItemSystem sys)
        {
            if (sys.fx != null)
                for (int i = 0; i < 10; i++) sys.Emit(true, pos.x, pos.y, pos.z, (ItemSystem.R() - 0.5f) * 6f, 1f + ItemSystem.R() * 3f, (ItemSystem.R() - 0.5f) * 6f, 0.4f, 0.35f, 0.05f, 0xffd9a0, 0x9a5a20, 1f, 0f, 9f);
            done = true;
        }
    }

    // =================================================================================================== trap
    public enum TrapState { Live, Exit }

    /// <summary>Stationary hazard dropped on the road (crab trap, sunscreen slick). Persists until something hits it or ~30 s pass. Karts that are invulnerable / ghosted /
    /// in post-hit grace drive over it harmlessly; a shielded kart pops its shield on it.</summary>
    public sealed class TrapEntity : ItemEntity
    {
        public Vector3 pos; public float radius, life, arm, t, exit, lat, s, exitTime; public TrapState state = TrapState.Live; public Kart victim;
        public HitSpec hit; public readonly QueryResult q = new QueryResult(); public bool slick;
        static readonly Frame fr = new Frame();
        public override bool IsTrap { get { return true; } }

        public TrapEntity(ItemSystem sys, Kart owner, Vector3 p, string kind, float radius, float life, HitSpec hit, float exitTime, bool slick)
        {
            this.owner = owner; this.kind = kind; itemId = kind; this.radius = radius; this.life = life; arm = 0.6f; this.hit = hit; this.exitTime = exitTime; this.slick = slick;
            var tr = sys.track; tr.Query(p, -1, q);
            if (q.gap)
            {                                       // dropped while flying over a gap: put it on the road just before the gap instead of in the lava
                float s0 = q.s; for (int n = 0; n < 40 && tr.IsGap(s0); n++) s0 -= 2f;
                tr.FrameAt(s0 - 2f, fr);
                float l = Mathf.Max(-fr.hw * 0.8f, Mathf.Min(fr.hw * 0.8f, q.lateral));
                p = tr.PointAt(fr, l, 0f); tr.Query(p, -1, q);
            }
            pos = new Vector3(p.x, q.height, p.z); lat = q.lateral; s = q.s;
        }

        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt;
            if (state == TrapState.Live)
            {
                life -= dt; arm -= dt;
                if (life <= 0f) { state = TrapState.Exit; exit = 0.4f; }
                else if (arm <= 0f)
                {
                    var ks = sys.race.karts;
                    for (int n = 0; n < ks.Count; n++)
                    {
                        var k = ks[n];
                        if (k.respawnT >= 0f || k.ghosted || k.intangible || k.invulnerable) continue;
                        if (sys.S(k).grace > 0f) continue;
                        if (k == owner && t < 1.6f) continue;
                        float dx = k.pos.x - pos.x, dz = k.pos.z - pos.z, rr = radius + 0.8f;
                        if (dx * dx + dz * dz > rr * rr || Mathf.Abs(k.pos.y - pos.y) > 1.6f) continue;      // (not for karts on another level of a bridge crossing)
                        bool landed = sys.Hit(k, hit.type, hit.duration, hit.factor, owner, itemId, hit.grace);
                        OnTrigger(sys, k, landed);
                        state = TrapState.Exit; exit = exitTime; victim = k;
                        break;
                    }
                }
            }
            else { exit -= dt; if (exit <= 0f) return false; }
            return true;
        }

        void OnTrigger(ItemSystem sys, Kart v, bool landed)
        {
            var p = pos;
            if (!slick)
            {
                sys.race.Sfx(v, "squish", 1f);
                sys.Add(new RingEntity(p.x, p.y + 0.2f, p.z, 0xff6a3d, 0.8f, 4.5f, 0.4f));
                if (sys.fx != null)
                    for (int i = 0; i < 24; i++)
                    {
                        float a = ItemSystem.R() * 6.28f, sp = 3f + ItemSystem.R() * 6f;
                        sys.Emit(true, p.x, p.y + 0.8f, p.z, Mathf.Cos(a) * sp, 2f + ItemSystem.R() * 5f, Mathf.Sin(a) * sp, 0.6f, 0.4f, 0.07f, 0xffb089, 0xff3b1a, 1f, 0f, 12f);
                    }
            }
            else
            {
                var vp = v.pos;
                sys.race.Sfx(v, "splash", 0.6f);
                if (landed)
                {
                    v.heading += (sys.simRng.Next() < 0.5 ? -1f : 1f) * 0.5f;
                    var r = v.right; float sg = (sys.simRng.Next() < 0.5 ? -1f : 1f) * 4f; v.AddImpulse(r.x * sg, 0f, r.z * sg);
                }
                if (sys.fx != null)
                    for (int i = 0; i < 20; i++)
                    {
                        float a = ItemSystem.R() * 6.28f, sp = 2f + ItemSystem.R() * 5f;
                        sys.Emit(false, vp.x, vp.y + 0.2f, vp.z, Mathf.Cos(a) * sp, 1f + ItemSystem.R() * 3f, Mathf.Sin(a) * sp, 0.7f, 0.35f, 0.2f, 0xffe066, 0xff9b21, 0.9f, 0f, 10f);
                    }
            }
        }
    }

    // =================================================================================================== homing bird
    /// <summary>A bird (seagull / parrot) that flies along the track towards its target kart and strikes it. It follows the track frame (s, lateral, altitude),
    /// so it bends around corners instead of cutting across the scenery.</summary>
    public sealed class HomerEntity : ItemEntity
    {
        public Vector3 pos, prev; public float s, lat, alt, speedBase, life, t, yaw, groundY; public int dirSign; public bool cried;
        public int feather0, feather1; public HitSpec hit; static readonly Frame fr = new Frame();

        public HomerEntity(ItemSystem sys, Kart owner, Kart target, string kind, HitSpec hit, float speed, int f0, int f1)
        {
            this.owner = owner; this.target = target; this.kind = kind; itemId = kind; threat = true; this.hit = hit; speedBase = speed; life = 14f; feather0 = f0; feather1 = f1;
            var tr = sys.track; trackRef = tr; var ok = owner.q;
            int dir = target != null ? (int)Mathf.Sign(tr.DeltaS(target.q.s, ok.s)) : 1; if (dir == 0) dir = 1;
            s = ok.s + dir * 3.5f; lat = ok.lateral; alt = 1.2f; yaw = owner.heading; dirSign = dir;
            Place(sys); prev = pos;
        }

        void Place(ItemSystem sys)
        {
            var tr = sys.track; tr.FrameAt(s, fr);
            var p = tr.PointAt(fr, lat, 0f);
            pos = new Vector3(p.x, p.y + alt, p.z); groundY = p.y;
        }
        public override float DistTo() { return target != null ? Mathf.Abs(trackRef.DeltaS(target.q.s, s)) : 0f; }
        public override float Eta() { return DistTo() / Mathf.Max(10f, speedBase); }
        Track trackRef;

        public override bool Update(float dt, ItemSystem sys)
        {
            trackRef = sys.track; t += dt; life -= dt;
            var tg = target; var tr = sys.track;
            if (life <= 0f || tg == null) { Poof(sys); return false; }
            prev = pos;
            float ds = tr.DeltaS(tg.q.s, s); int dir = ds >= 0f ? 1 : -1;
            float speed = Mathf.Max(speedBase, tg.vF + 20f) * (Mathf.Abs(ds) < 12f ? 0.9f : 1f);
            float step = speed * dt;
            dirSign = dir;
            if (Mathf.Abs(ds) <= step) s = tg.q.s; else s += dir * step;
            s = tr.WrapS(s);
            float L = tg.q.corridor - 1.2f;
            float wantLat = Mathf.Max(-L, Mathf.Min(L, tg.q.lateral));
            float dl = wantLat - lat, maxL = (Mathf.Abs(ds) < 25f ? 22f : 11f) * dt;
            lat += Mathf.Max(-maxL, Mathf.Min(maxL, dl));
            // altitude: cruise high, swoop down onto the target
            bool close = Mathf.Abs(ds) < 14f;
            float altT = close ? 0.9f : 1.7f + 0.35f * Mathf.Sin(t * 5f);
            alt += (altT - alt) * Mathf.Min(1f, 6f * dt);
            Place(sys);
            // trailing feathers
            if (sys.fx != null && ItemSystem.R() < 0.5f)
                sys.Emit(false, pos.x, pos.y, pos.z, (ItemSystem.R() - 0.5f) * 1.5f, -0.5f, (ItemSystem.R() - 0.5f) * 1.5f, 0.5f, 0.22f, 0.06f, feather0, feather1, 0.85f, 0f, 1.5f);
            if (!cried && Mathf.Abs(ds) < 40f) { cried = true; sys.race.Sfx(tg, "bird", 0.8f); }
            // strike
            float dx = tg.pos.x - pos.x, dz = tg.pos.z - pos.z;
            if (dx * dx + dz * dz < 2.6f * 2.6f && Mathf.Abs(tg.pos.y + 0.8f - pos.y) < 2.2f)       // (level check: a bird over the bridge does not strike the kart below)
            {
                if (tg.ghosted || tg.intangible) return true;                                       // passes through ghosts
                if (tg.invulnerable || sys.S(tg).grace > 0f) return true;                           // wait until it can land
                bool landed = sys.Hit(tg, hit.type, hit.duration, hit.factor, owner, itemId, hit.grace);
                Strike(sys, landed);
                return false;
            }
            return true;
        }

        void Strike(ItemSystem sys, bool landed)
        {
            if (sys.fx != null)
            {
                for (int i = 0; i < 26; i++)
                {
                    float a = ItemSystem.R() * 6.28f, sp = 2f + ItemSystem.R() * 7f;
                    sys.Emit(i % 3 == 0, pos.x, pos.y, pos.z, Mathf.Cos(a) * sp, 1f + ItemSystem.R() * 5f, Mathf.Sin(a) * sp, 0.9f, 0.32f, 0.1f, feather0, feather1, 0.95f, 0f, 3f, 1.2f);
                }
                sys.Emit(true, pos.x, pos.y, pos.z, 0f, 0f, 0f, 0.16f, 1.0f, 3.5f, 0xffffff, 0xffe9a0, 0.9f, 0f);
            }
            sys.race.Sfx(target, landed ? "squish" : "shield_pop", 0.8f);
            done = true;
        }

        void Poof(ItemSystem sys)
        {
            if (sys.fx != null)
                for (int i = 0; i < 12; i++) sys.Emit(false, pos.x, pos.y, pos.z, (ItemSystem.R() - 0.5f) * 4f, ItemSystem.R() * 2f, (ItemSystem.R() - 0.5f) * 4f, 0.7f, 0.25f, 0.08f, feather0, feather1, 0.9f, 0f, 2f);
            done = true;
        }
    }

    // =================================================================================================== anchor
    public enum AnchorPhase { Warn, Fall, Stuck }

    /// <summary>Anchor Drop: a warning marker tracks the target, locks, then a giant anchor falls and crushes. Inside tunnels it falls from just under the roof.</summary>
    public sealed class AnchorEntity : ItemEntity
    {
        public const float Warn = 1.9f, LockAt = Warn, Fall = 0.5f, Height = 30f, RoofHeight = 6.2f, Radius = 3.3f;
        public AnchorPhase phase = AnchorPhase.Warn; public Vector3 lockPos; public float t, fallT, stuckT, anchorY, H = Height, acc, lastV, tick;
        public readonly QueryResult q = new QueryResult(); static readonly Frame fr = new Frame();

        public AnchorEntity(ItemSystem sys, Kart owner, Kart target)
        {
            this.owner = owner; this.target = target; kind = "anchor"; itemId = "anchor"; threat = true;
            lastV = target.vF; Predict(sys, ref lockPos, 0.35f);
        }

        /// <summary>Drop height: inside a tunnel (ice cave / skull cave) the anchor falls from just under the roof instead of through it.</summary>
        float DropHeight(ItemSystem sys) { float s = q.s; return sys.hasCave && s >= sys.caveFrom - 2f && s <= sys.caveTo + 2f ? RoofHeight : Height; }

        /// <summary>Where the target will be in `lead` seconds, following the track (so it also works in corners).</summary>
        void Predict(ItemSystem sys, ref Vector3 o, float lead)
        {
            var tg = target; var tr = sys.track;
            float s = tg.q.s + tg.vF * lead + 0.5f * acc * lead * lead, lim = tg.q.corridor - 1.5f;
            tr.FrameAt(s, fr);
            float lat = Mathf.Max(-lim, Mathf.Min(lim, tg.q.lateral));
            o = tr.PointAt(fr, lat, 0f);
        }
        public override float Eta() { return Mathf.Max(0f, Warn + Fall - t); }

        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt;
            var tg = target;
            acc = acc * 0.9f + 0.1f * Mathf.Max(-20f, Mathf.Min(20f, (tg.vF - lastV) / dt)); lastV = tg.vF;
            if (phase == AnchorPhase.Warn)
            {
                if (t < LockAt) Predict(sys, ref lockPos, (Warn - t) + Fall);   // aim at where the target will be at impact; it locks when the anchor starts to fall (dodge sideways!)
                sys.track.Query(lockPos, -1, q); lockPos.y = q.height;
                H = DropHeight(sys);
                tick += dt;
                if (tick > 0.3f - 0.15f * (t / Warn) && tg == sys.race.cameraTarget) { tick = 0f; sys.race.Sfx(tg, "count_beep", 0.5f); }
                if (t >= Warn) { phase = AnchorPhase.Fall; fallT = 0f; sys.race.Sfx(tg, "whoosh", 1f); }
            }
            else if (phase == AnchorPhase.Fall)
            {
                fallT += dt;
                float k = Mathf.Min(1f, fallT / Fall);
                anchorY = lockPos.y + H * (1f - k * k);
                if (fallT >= Fall) { Impact(sys); phase = AnchorPhase.Stuck; stuckT = 0f; anchorY = lockPos.y; threat = false; }
            }
            else
            {
                stuckT += dt;
                return stuckT < 1.3f;
            }
            return true;
        }

        void Impact(ItemSystem sys)
        {
            var p = lockPos;
            sys.race.Sfx(target, "explosion", 1f); sys.race.Sfx(target, "squish", 0.8f);
            sys.Add(new RingEntity(p.x, p.y + 0.25f, p.z, 0xffffff, 1f, 10f, 0.5f));
            sys.Add(new RingEntity(p.x, p.y + 0.3f, p.z, 0xffd9a0, 0.5f, 7f, 0.4f) { filled = true, opacity = 0.4f });
            if (sys.fx != null)
            {
                for (int i = 0; i < 40; i++)
                {
                    float a = ItemSystem.R() * 6.28f, sp = 4f + ItemSystem.R() * 10f;
                    sys.Emit(false, p.x, p.y + 0.3f, p.z, Mathf.Cos(a) * sp, 1f + ItemSystem.R() * 5f, Mathf.Sin(a) * sp, 1.0f, 0.8f, 3.0f, 0xe9d6a0, 0xc9b480, 0.7f, 0f, 0f, 2.2f);
                    sys.Emit(true, p.x, p.y + 0.5f, p.z, Mathf.Cos(a) * sp * 1.2f, 3f + ItemSystem.R() * 9f, Mathf.Sin(a) * sp * 1.2f, 0.6f, 0.35f, 0.05f, 0xfff0b0, 0xff9a30, 1f, 0f, 22f);
                }
                sys.Emit(true, p.x, p.y + 0.5f, p.z, 0f, 0f, 0f, 0.2f, 2f, 9f, 0xffffff, 0xffd070, 0.9f, 0f);
            }
            var ct = sys.race.cameraTarget;
            if (ct != null && Mathf.Sqrt((ct.pos.x - p.x) * (ct.pos.x - p.x) + (ct.pos.z - p.z) * (ct.pos.z - p.z)) < 60f) sys.Shake(0.6f);
            var ks = sys.race.karts;
            for (int n = 0; n < ks.Count; n++)
            {
                var k = ks[n];
                if (k == owner) continue;
                float dx = k.pos.x - p.x, dz = k.pos.z - p.z;
                if (dx * dx + dz * dz > (Radius + 0.9f) * (Radius + 0.9f) || Mathf.Abs(k.pos.y - p.y) > 3f) continue;      // level-aware
                if (sys.Hit(k, "spin", 1.8f, -1f, owner, "anchor", 0.8f)) sys.S(k).squash = 1.3f;
            }
        }
    }

    // =================================================================================================== big wave (ability)
    public sealed class WaveEntity : ItemEntity
    {
        const float Range = 120f;
        public Vector3 pos; public float s, traveled, t, speed, yaw, grow, hw; public System.Collections.Generic.HashSet<Kart> hitSet = new System.Collections.Generic.HashSet<Kart>();
        static readonly Frame fr = new Frame();

        public WaveEntity(ItemSystem sys, Kart owner)
        {
            this.owner = owner; kind = "wave"; itemId = "big_wave"; s = owner.q.s + 4f; hitSet.Add(owner);
            speed = Mathf.Max(owner.vF, 18f) + 12f; Place(sys);
        }
        public float Fade { get { return traveled > Range - 20f ? Mathf.Max(0.01f, (Range - traveled) / 20f) : 1f; } }

        void Place(ItemSystem sys)
        {
            sys.track.FrameAt(s, fr);
            hw = fr.hw + 3f; pos = fr.pos; yaw = Mathf.Atan2(fr.f.x, fr.f.z);
        }

        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt;
            float step = speed * dt; s = sys.track.WrapS(s + step); traveled += step;
            Place(sys);
            // spray along the crest
            if (sys.fx != null)
            {
                for (int i = 0; i < 6; i++)
                {
                    float lat = (ItemSystem.R() * 2f - 1f) * hw;
                    var p = sys.track.PointAt(fr, lat, 2.4f + ItemSystem.R() * 1.2f);
                    sys.Emit(true, p.x, p.y, p.z, fr.f.x * 6f + (ItemSystem.R() - 0.5f) * 3f, 2f + ItemSystem.R() * 3f, fr.f.z * 6f + (ItemSystem.R() - 0.5f) * 3f, 0.5f, 0.55f, 0.1f, 0xffffff, 0x7fe8ff, 0.9f, 0f, 8f);
                }
                for (int i = 0; i < 4; i++)
                {
                    float lat = (ItemSystem.R() * 2f - 1f) * hw;
                    var p = sys.track.PointAt(fr, lat, 0.3f);
                    sys.Emit(false, p.x - fr.f.x * 2f, p.y, p.z - fr.f.z * 2f, 0f, 1f, 0f, 0.6f, 0.9f, 2.2f, 0xcff6ff, 0x7fe0f0, 0.5f, 0f);
                }
            }
            var ks = sys.race.karts;
            for (int n = 0; n < ks.Count; n++)
            {
                var k = ks[n];
                if (hitSet.Contains(k) || k.respawnT >= 0f) continue;
                float ds = sys.track.DeltaS(s, k.q.s);
                if (ds < -1f || ds > 5f) continue;
                if (Mathf.Abs(k.q.lateral) > hw) continue;
                hitSet.Add(k);
                if (sys.Hit(k, "slide", 2.4f, -1f, owner, "big_wave", 1.0f))
                {
                    float side = k.q.lateral >= 0f ? 1f : -1f; var r = k.q.right;
                    k.AddImpulse(r.x * side * 9f, 0f, r.z * side * 9f);
                    k.vel.x *= 0.6f; k.vel.z *= 0.6f;
                    sys.race.Sfx(k, "splash", 0.8f);
                    if (sys.fx != null)
                        for (int i = 0; i < 30; i++) sys.Emit(true, k.pos.x, k.pos.y + 0.5f, k.pos.z, (ItemSystem.R() - 0.5f) * 9f + r.x * side * 6f, 3f + ItemSystem.R() * 6f, (ItemSystem.R() - 0.5f) * 9f + r.z * side * 6f, 0.7f, 0.5f, 0.1f, 0xffffff, 0x4fd8f2, 1f, 0f, 14f);
                }
            }
            return traveled < Range;
        }
    }

    // =================================================================================================== small effect entities
    /// <summary>Flat ring that expands over the ground and fades out.</summary>
    public sealed class RingEntity : ItemEntity
    {
        public float x, y, z, r0, r1, life, t, opacity; public int color; public bool filled, additive = true;
        public RingEntity(float x, float y, float z, int color, float r0, float r1, float life) { kind = "ring"; this.x = x; this.y = y; this.z = z; this.color = color; this.r0 = r0; this.r1 = r1; this.life = life; opacity = 0.9f; }
        public override bool Update(float dt, ItemSystem sys) { t += dt; return t < life; }
    }

    /// <summary>Expanding translucent dome (shockwaves, ink clouds); follows a kart when `follow` is set.</summary>
    public sealed class DomeEntity : ItemEntity
    {
        public float x, y, z, r0, r1, life, t, opacity; public int color; public bool additive = true; public Kart follow;
        public DomeEntity(float x, float y, float z, int color, float r0, float r1, float life, float opacity) { kind = "dome"; this.x = x; this.y = y; this.z = z; this.color = color; this.r0 = r0; this.r1 = r1; this.life = life; this.opacity = opacity; }
        public override bool Update(float dt, ItemSystem sys) { t += dt; return t < life; }
    }

    /// <summary>Particle lightning bolt between two karts (re-rolled every step for flicker).</summary>
    public sealed class BoltEntity : ItemEntity
    {
        public Kart a, b; public float ay, by, life, t, width, jitter; public int color0, color1, segs;
        public BoltEntity(Kart a, float ay, Kart b, float by, float life = 0.35f, int color0 = 0xffffff, int color1 = 0xffe14d, float width = 0.5f, float jitter = 0.7f, int segs = 9)
        { kind = "bolt"; this.a = a; this.ay = ay; this.b = b; this.by = by; this.life = life; this.color0 = color0; this.color1 = color1; this.width = width; this.jitter = jitter; this.segs = segs; }
        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt;
            if (sys.fx != null)
            {
                var A = a.visPos; var B = b.visPos; float ya = A.y + ay, yb = B.y + by;
                for (int i = 0; i <= segs; i++)
                {
                    float u = (float)i / segs, edge = Mathf.Sin(u * Mathf.PI), j = jitter * edge;
                    sys.Emit(true, A.x + (B.x - A.x) * u + (ItemSystem.R() - 0.5f) * j * 2f, ya + (yb - ya) * u + (ItemSystem.R() - 0.5f) * j * 2f, A.z + (B.z - A.z) * u + (ItemSystem.R() - 0.5f) * j * 2f,
                        0f, 0f, 0f, 0.1f, width * (0.7f + 0.5f * edge), width * 0.3f, color0, color1, 1f, 0f);
                }
            }
            return t < life;
        }
    }

    /// <summary>Timed callback (spawn follow-up effects without owning a class).</summary>
    public sealed class TimerEntity : ItemEntity
    {
        float t; readonly Action<ItemSystem> fn;
        public TimerEntity(float delay, Action<ItemSystem> fn) { kind = "timer"; t = delay; this.fn = fn; }
        public override bool Update(float dt, ItemSystem sys) { t -= dt; if (t <= 0f) { fn(sys); return false; } return true; }
    }

    /// <summary>The jellyfish that pops up over the kart, pulses, then discharges (visual only).</summary>
    public sealed class JellyPopEntity : ItemEntity
    {
        public Kart kart; public float t;
        public JellyPopEntity(Kart k) { kind = "jellypop"; kart = k; }
        public override bool Update(float dt, ItemSystem sys) { t += dt; return t < 0.55f; }
    }

    /// <summary>Swirling sand / ink around a victim while its status timer (blind / ink) is running.</summary>
    public sealed class SwirlEntity : ItemEntity
    {
        readonly Kart kart; readonly float time, rate; readonly int c0, c1; readonly bool ink; float t, acc;
        public SwirlEntity(Kart kart, float time, int c0, int c1, float rate, bool ink) { kind = "swirl"; this.kart = kart; this.time = time; this.c0 = c0; this.c1 = c1; this.rate = rate; this.ink = ink; }
        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt; acc += dt * rate;
            var S = sys.S(kart); float left = ink ? S.ink : S.blind;
            if (left <= 0f && t > 0.2f) return false;
            var p = kart.visPos;
            while (acc >= 1f)
            {
                acc -= 1f;
                if (sys.fx == null) continue;
                float a = ItemSystem.R() * 6.28f + t * 6f, r = 1.4f + ItemSystem.R() * 1.4f;
                sys.Emit(false, p.x + Mathf.Cos(a) * r, p.y + 0.2f + ItemSystem.R() * 1.8f, p.z + Mathf.Sin(a) * r, -Mathf.Sin(a) * 7f, 0.6f, Mathf.Cos(a) * 7f, 0.55f, 0.55f, 1.5f, c0, c1, 0.7f, 0f, 0f, 0.5f);
            }
            return t < time + 0.3f;
        }
    }

    /// <summary>Sparks swirling around the kart while the Overclock burn lasts.</summary>
    public sealed class SparksEntity : ItemEntity
    {
        readonly Kart kart; float t; readonly float time;
        public SparksEntity(Kart k, float time) { kind = "sparks"; kart = k; this.time = time; }
        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt;
            if (sys.fx != null)
            {
                var q = kart.visPos; var f = kart.forward;
                for (int i = 0; i < 2; i++)
                {
                    float a = ItemSystem.R() * 6.28f, r = 0.9f + ItemSystem.R() * 0.6f;
                    sys.Emit(true, q.x + Mathf.Cos(a) * r, q.y + 0.3f + ItemSystem.R() * 1.0f, q.z + Mathf.Sin(a) * r, -f.x * 8f + (ItemSystem.R() - 0.5f) * 2f, ItemSystem.R() * 2f, -f.z * 8f + (ItemSystem.R() - 0.5f) * 2f, 0.4f, 0.4f, 0.05f, 0xffe27a, 0xff4a12, 1f, 0f);
                }
            }
            return t < time && kart.boosting;
        }
    }

    /// <summary>Ghost Run aura (the sphere itself is a view concern; this keeps the glints coming and ends with the status).</summary>
    public sealed class GhostAuraEntity : ItemEntity
    {
        public readonly Kart kart; public float t;
        public GhostAuraEntity(Kart k) { kind = "aura"; kart = k; }
        public float TimeLeft(ItemSystem sys) { return sys.S(kart).ghost; }
        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt;
            if (sys.fx != null)
            {
                var q = kart.visPos; float a = ItemSystem.R() * 6.28f;
                sys.Emit(true, q.x + Mathf.Cos(a) * 1.3f, q.y + 0.3f + ItemSystem.R() * 1.4f, q.z + Mathf.Sin(a) * 1.3f, 0f, 1.5f, 0f, 0.6f, 0.5f, 0.1f, 0xdbe6ff, 0x8fb0ff, 0.8f, 0f);
            }
            return sys.S(kart).ghost > 0f;
        }
    }

    /// <summary>A coin pulled towards the magnet user; banks the "coin" event when it arrives.</summary>
    public sealed class CoinPullEntity : ItemEntity
    {
        readonly Vector3 start; readonly Kart kart; readonly float delay; float t;
        public CoinPullEntity(Vector3 start, Kart kart, float delay) { kind = "coinpull"; this.start = start; this.kart = kart; this.delay = delay; }
        public override bool Update(float dt, ItemSystem sys)
        {
            t += dt; float k = Mathf.Min(1f, t / (0.25f + delay));
            if (sys.fx != null)
                sys.Emit(true, start.x + (kart.visPos.x - start.x) * k, start.y + (kart.visPos.y + 1f - start.y) * k, start.z + (kart.visPos.z - start.z) * k, 0f, 0f, 0f, 0.2f, 0.55f, 0.1f, 0xffe066, 0xffa800, 1f, 0f);
            if (k >= 1f)
            {
                Events.Bus.Emit("coin", new EvData { race = sys.race, racer = kart.racer, kart = kart, total = kart.racer.coins, pos = start });
                sys.race.Sfx(kart, "coin", 0.5f);
                return false;
            }
            return true;
        }
    }
}
