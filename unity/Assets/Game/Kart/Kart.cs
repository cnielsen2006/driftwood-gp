// Kart: arcade physics (track-aware), drift / mini-turbo, status effects. Plain C# (no scene objects) - port of the sim half of
// src/kart/Kart.js. The visual half lives in KartView (MonoBehaviour); the smoothed visual STATE (visPos, roll, bounce...) is
// computed here in UpdateVisual so the camera and tests work headlessly.
//
// Conventions (UNITY space): heading = yaw about +Y; forward = (sin h, 0, cos h); right = (cos h, 0, -sin h). Heading INCREASES when
// turning right (the web game's decreases). steer > 0 = turn right. kart.pos is the ground-contact point at the kart's centre.
// Semantic quantities (vF forward speed, vS lateral speed + = right, lateral, driftDir + = right) are unchanged from the web game.
//
// CONTROL (set by player input or AIDriver each step): kart.control (Control). kart.pressed.useItem / .ability are rising-edge flags.
//
// EXTENSION API FOR ITEMS (all safe to call at any time; hits respect shield / invulnerability)
//   kart.ApplyBoost(power = 1, duration = 1.2, source: "item", kick)   top-speed + accel boost (power 1 ~ +30 % speed); stacks by max
//   kart.Hit(type: "spin"|"stun"|"slow"|"slide", duration, factor, source, force) -> bool landed   (generic entry point)
//   kart.SpinOut(duration)  Stun(duration)  Slow(factor, duration)  Slide(duration)
//   kart.Shield(duration)  PopShield()  shielded   MakeInvulnerable(duration)  invulnerable
//   kart.intangible (bool, set by abilities: passes through kart-kart collisions)     kart.ghosted (Ghost Run ability)
//   kart.heldItem = null | HeldItem { id, uses, max }       (owned by the items system; HUD reads kart.heldItem?.id)
//   kart.Launch(vy)  AddImpulse(x, y, z)  Teleport(pos, heading)  RequestRespawn(reason)
//   state: pos, vel, heading, vF (forward m/s), forward / right, grounded, drifting, driftTier, boosting, surface, s, lateral, q (track query),
//          stats, kartDef, driverDef, name, isPlayer, index, racer
//   events (kart.events.On(name, fn)): boost, spinout, bump, wall, land, jump, hop, drift, miniturbo, respawn, startboost, shieldpop, hit, boostpad, stun, slow
using System;
using UnityEngine;
using DriftwoodGP.Data;
using K = DriftwoodGP.Cfg.KartTune;

namespace DriftwoodGP
{
    public sealed class HeldItem { public string id; public int uses = 1, max = 1; }

    public sealed class KartStatBlock { public float maxSpeed, accel, turn, grip, mass, offroad; }

    /// <summary>Per-step context handed to Kart.Update.</summary>
    public sealed class StepContext
    {
        public Track track; public System.Collections.Generic.List<Kart> karts; public bool frozen, running; public float cdRemaining, time; public Race race;
    }

    public sealed class Kart
    {
        public readonly KartDef kartDef; public readonly DriverDef driverDef; public readonly string name; public readonly bool isPlayer; public readonly int index;
        public Racer racer;
        public readonly KartStatBlock stats = new KartStatBlock();
        public readonly Emitter events = new Emitter();

        public Control control = new Control();
        public bool pressedUseItem, pressedAbility;
        bool prevUseItem, prevAbility, prevDrift, prevThr;
        public HeldItem heldItem; public bool abilityUsed; public bool ghosted;

        public Vector3 pos, prevPos, vel;
        public float heading, prevHeading, yawRate, vF, vS;
        public bool grounded = true; public float airTime;
        public QueryResult q = new QueryResult(); public int qIndex = -1; public Track track;
        public string surface = Surf.Road;

        public bool drifting; public int driftDir; public float driftTime; public int driftTier; public bool driftArmed; public float driftBlend;
        public float boostTime, boostPower, spinTime, spinDuration = 1f, stunTime, slowTime, slowFactor = 1f, slideTime, shieldTime, invulnTime;
        public bool intangible;
        public float bogTime, padCooldown, speedScale = 1f, hitScale = 1f, slipTime; public bool slipActive, inDraft;
        public float preGoPress = -1f; bool hasPreGo;
        public float respawnT = -1f, safeS, safeLat, stuckTimer, wallTime, time; public bool frozen, finished;
        public float vmax, lastImpact;
        bool respawned, jumpEmitted;

        // visual state (smoothed; filled by UpdateVisual)
        public Vector3 visPos, visNormal = Vector3.up; public float visHeading;
        public float bounceY, bounceV, roll, pitch, visSteer, spinAngle, driftVis, driverRoll, accelSmooth, lastVF, wheelSteer;

        public Kart(KartDef kartDef, DriverDef driverDef, KartUpgrades upgrades, string name, bool isPlayer, int index)
        {
            this.kartDef = kartDef; this.driverDef = driverDef; this.name = name; this.isPlayer = isPlayer; this.index = index;
            var s = kartDef.stats;
            Func<string, float> up = key => Mathf.Min(10f, (key == "speed" ? s.speed : key == "accel" ? s.accel : s.handling) + 0.5f * upgrades.Get(key));
            stats.maxSpeed = StatMap(up("speed"), K.speedRange);
            stats.accel = StatMap(up("accel"), K.accelRange);
            stats.turn = StatMap(up("handling"), K.turnRange);
            stats.grip = StatMap(up("handling"), K.gripRange);
            stats.mass = StatMap(s.weight, K.massRange);
            stats.offroad = K.OffroadByBody(kartDef.style != null ? kartDef.style.body : null);
        }

        static float StatMap(float v, float[] r) { return r[0] + (r[1] - r[0]) * MathX.Clamp((v - 1f) / 9f, 0f, 1f); }

        // ------------------------------------------------------------------ accessors
        public float speed { get { return vF; } }
        public float speedKmh { get { return Mathf.Abs(vF) * 3.6f; } }
        public Vector3 forward { get { return new Vector3(Mathf.Sin(heading), 0f, Mathf.Cos(heading)); } }
        public Vector3 right { get { return new Vector3(Mathf.Cos(heading), 0f, -Mathf.Sin(heading)); } }
        public float s { get { return q.s; } }
        public float lateral { get { return q.lateral; } }
        public bool boosting { get { return boostTime > 0f; } }
        public bool shielded { get { return shieldTime > 0f; } }
        public bool invulnerable { get { return invulnTime > 0f || respawnT >= 0f || ghosted; } }
        public bool spinning { get { return spinTime > 0f; } }
        public bool stunned { get { return stunTime > 0f; } }
        public bool controllable { get { return spinTime <= 0f && stunTime <= 0f && respawnT < 0f; } }
        public void Emit(string name, EvData d = null) { if (d == null) d = new EvData(); d.kart = this; events.Emit(name, d); }

        // ------------------------------------------------------------------ placement
        public void Place(Track tr, Vector3 p, float h)
        {
            track = tr;
            pos = p; prevPos = p; vel = Vector3.zero;
            heading = prevHeading = h; yawRate = 0; vF = vS = 0; grounded = true; airTime = 0; qIndex = -1;
            tr.Query(pos, -1, q); qIndex = q.index;
            pos.y = q.height; prevPos = pos;
            safeS = q.s; safeLat = q.lateral;
            visPos = pos; visHeading = h; visNormal = q.normal;
        }

        public void Teleport(Vector3 p, float h)
        {
            pos = p; prevPos = p; vel = Vector3.zero; heading = prevHeading = h;
            vF = vS = 0; yawRate = 0; grounded = true; airTime = 0;
            EndDrift(false);
            track.Query(pos, -1, q); qIndex = q.index;
            visPos = p; visHeading = h;
        }

        // ------------------------------------------------------------------ extension API
        public void ApplyBoost(float power = 1f, float duration = 1.2f, string source = "item", bool kick = false)
        {
            bool fresh = boostTime <= 0f;
            boostPower = fresh ? power : Mathf.Max(boostPower, power);
            boostTime = Mathf.Max(boostTime, duration);
            if (grounded && (fresh || kick)) { var f = forward; float k = 2.5f * power; vel.x += f.x * k; vel.z += f.z * k; }
            Emit("boost", new EvData { power = power, duration = duration, source = source });
        }
        public void MakeInvulnerable(float d) { invulnTime = Mathf.Max(invulnTime, d); }
        public void Shield(float d = 8f) { shieldTime = Mathf.Max(shieldTime, d); }
        public bool PopShield() { if (shieldTime > 0f) { shieldTime = 0f; Emit("shieldpop"); return true; } return false; }

        bool CanBeHit(bool force)
        {
            if (force) return true;
            if (invulnerable) return false;
            if (shieldTime > 0f) { PopShield(); return false; }
            return true;
        }
        /// <summary>Returns true if the hit landed. Shield absorbs one hit; invulnerable karts ignore hits (unless `force`). duration/factor &lt; 0 = default.</summary>
        public bool Hit(string type = "spin", float duration = -1f, float factor = -1f, string source = null, bool force = false, Kart sourceKart = null)
        {
            if (!CanBeHit(force)) return false;
            if (hitScale != 1f)       // junior difficulty: hits on the player are shorter (defaults resolved here so they scale too)
                duration = (duration >= 0f ? duration : type == "spin" ? 1.4f : type == "stun" ? 1.2f : type == "slow" ? 3f : 2.2f) * hitScale;
            if (type == "spin") DoSpin(duration >= 0f ? duration : 1.4f);
            else if (type == "stun") DoStun(duration >= 0f ? duration : 1.2f);
            else if (type == "slow") DoSlow(factor >= 0f ? factor : 0.6f, duration >= 0f ? duration : 3f);
            else if (type == "slide") DoSlide(duration >= 0f ? duration : 2.2f);
            else return false;
            Emit("hit", new EvData { type = type, source = source, sourceKart = sourceKart });
            return true;
        }
        public bool SpinOut(float duration = 1.4f, string source = null) { return Hit("spin", duration, -1f, source); }
        public bool Stun(float duration = 1.2f, string source = null) { return Hit("stun", duration, -1f, source); }
        public bool Slow(float factor = 0.6f, float duration = 3f, string source = null) { return Hit("slow", duration, factor, source); }
        public bool Slide(float duration = 2.2f, string source = null) { return Hit("slide", duration, -1f, source); }
        void DoSpin(float d) { EndDrift(false); spinTime = d; spinDuration = d; boostTime = Mathf.Min(boostTime, 0.2f); Emit("spinout", new EvData { duration = d }); }
        void DoStun(float d) { EndDrift(false); stunTime = Mathf.Max(stunTime, d); Emit("stun", new EvData { duration = d }); }
        void DoSlow(float f, float d) { slowFactor = Mathf.Min(slowTime > 0f ? slowFactor : 1f, f); slowTime = Mathf.Max(slowTime, d); Emit("slow", new EvData { power = f, duration = d }); }
        void DoSlide(float d) { EndDrift(false); slideTime = Mathf.Max(slideTime, d); }
        public void Launch(float vy) { vel.y = vy; grounded = false; airTime = 0f; }
        public void AddImpulse(float x, float y, float z) { vel.x += x; vel.y += y; vel.z += z; if (y > 1f) grounded = false; }

        public void RequestRespawn(string reason = "manual")
        {
            if (respawnT >= 0f) return;
            respawnT = 0f; EndDrift(false);
            Emit("respawn", new EvData { name = reason });
        }

        // ------------------------------------------------------------------ drift
        void StartDrift(int dir)
        {
            drifting = true; driftDir = dir; driftTime = 0f; driftTier = 0;
            Emit("drift", new EvData { tier = 0, start = true });
        }
        public void EndDrift(bool release = true)
        {
            if (!drifting) { driftArmed = false; return; }
            int tier = driftTier;
            drifting = false; driftArmed = false;
            if (release && tier > 0)
            {
                ApplyBoost(K.miniTurboPower[tier - 1], K.miniTurboDuration[tier - 1], "miniturbo", true);
                Emit("miniturbo", new EvData { tier = tier });
            }
            driftTime = 0f; driftTier = 0;
        }

        // ------------------------------------------------------------------ GO
        public void OnGo()
        {
            var c = control;
            if (c.throttle > 0.5f && hasPreGo)
            {
                float p = preGoPress;
                if (p <= K.startBoostWindow)
                {
                    bool perfect = p <= K.startBoostPerfect;
                    ApplyBoost(perfect ? 0.85f : 0.5f, perfect ? 1.1f : 0.6f, "start", true);
                    Emit("startboost", new EvData { perfect = perfect });
                }
                else bogTime = 0.8f;
            }
            hasPreGo = false;
        }

        // ------------------------------------------------------------------ simulation step
        public void Update(float dt, StepContext ctx)
        {
            track = ctx.track;
            var c = control;
            pressedUseItem = c.useItem && !prevUseItem;
            pressedAbility = c.ability && !prevAbility;
            bool thrDown = c.throttle > 0.5f;
            time += dt;
            prevPos = pos; prevHeading = heading;

            // timers
            if (boostTime > 0f) { boostTime -= dt; if (boostTime <= 0f) boostPower = 0f; }
            if (stunTime > 0f) stunTime -= dt;
            if (slowTime > 0f) { slowTime -= dt; if (slowTime <= 0f) slowFactor = 1f; }
            if (slideTime > 0f) slideTime -= dt;
            if (shieldTime > 0f) shieldTime -= dt;
            if (invulnTime > 0f) invulnTime -= dt;
            if (bogTime > 0f) bogTime -= dt;
            if (padCooldown > 0f) padCooldown -= dt;
            if (spinTime > 0f) { spinTime -= dt; if (spinTime <= 0f) invulnTime = Mathf.Max(invulnTime, 0.9f); }

            // respawn sequence (fade out, teleport, fade in)
            if (respawnT >= 0f)
            {
                respawnT += dt;
                vel *= 0.9f; vF *= 0.9f;
                if (respawnT >= 0.35f && !respawned)
                {
                    respawned = true;
                    var pl = ctx.track.PlacementAt(ctx.track.RespawnS(safeS - 2f), MathX.Clamp(safeLat, -q.halfWidth * 0.4f, q.halfWidth * 0.4f));
                    Teleport(pl.pos, pl.heading);
                    boostTime = 0f; boostPower = 0f; spinTime = 0f; stunTime = 0f; slideTime = 0f; slowTime = 0f;
                    slipTime = 0f; slipActive = false;
                    invulnTime = 2.2f;
                }
                if (respawnT >= 0.75f) { respawnT = -1f; respawned = false; }
                FinishStep(c, thrDown);
                return;
            }

            if (ctx.frozen)
            {
                // countdown: track throttle timing for the start boost
                if (thrDown && !prevThr) { preGoPress = ctx.cdRemaining; hasPreGo = true; }
                if (!thrDown) hasPreGo = false;
                vel = Vector3.zero; vF = vS = 0f;
                pos.y = q.height;
                FinishStep(c, thrDown);
                return;
            }

            Physics(dt, ctx, c);
            FinishStep(c, thrDown);
        }

        void FinishStep(Control c, bool thrDown) { prevUseItem = c.useItem; prevAbility = c.ability; prevDrift = c.drift; prevThr = thrDown; }

        void Physics(float dt, StepContext ctx, Control c)
        {
            var tr = track; var st = stats;
            bool control = controllable;
            float steerIn = control ? MathX.Clamp(c.steer, -1f, 1f) : 0f;
            float thr = control ? MathX.Clamp(c.throttle, 0f, 1f) : 0f;
            float brk = control ? MathX.Clamp(c.brake, 0f, 1f) : 0f;
            bool groundedNow = grounded;
            string surf = groundedNow ? q.surface : Surf.Air;
            bool onSand = surf == Surf.Sand;
            SurfaceTune SF = null; if (surf != Surf.Road && surf != Surf.Sand && surf != Surf.Air) K.surfaces.TryGetValue(surf, out SF);   // ice / shallow water

            float sinH = Mathf.Sin(heading), cosH = Mathf.Cos(heading);
            float lvF = vel.x * sinH + vel.z * cosH;
            float lvS = vel.x * cosH - vel.z * sinH;          // + = right

            // ---- drift state machine
            if (groundedNow && control)
            {
                if (!drifting)
                {
                    if (c.drift && !prevDrift && lvF > K.driftMinSpeed - 1f)
                    {
                        vel.y = K.hopSpeed; grounded = false; airTime = 0f; driftArmed = true;
                        Emit("hop");
                    }
                    if (c.drift && driftArmed && Mathf.Abs(steerIn) > 0.25f && lvF > K.driftMinSpeed) StartDrift(steerIn > 0f ? 1 : -1);
                }
            }
            if (!c.drift) driftArmed = false;
            if (drifting)
            {
                if (!c.drift || lvF < K.driftMinSpeed * 0.6f || !control) EndDrift(control && !c.drift);
                else
                {
                    float toward = MathX.Clamp(steerIn * driftDir, -1f, 1f);
                    driftTime += dt * (0.9f + 0.3f * toward);
                    int tier = 0;
                    for (int i = 0; i < K.driftTiers.Length; i++) if (driftTime >= K.driftTiers[i]) tier = i + 1;
                    if (tier != driftTier) { driftTier = tier; Emit("drift", new EvData { tier = tier }); }
                }
            }
            driftBlend = MathX.Damp(driftBlend, drifting ? 1f : 0f, 9f, dt);

            // ---- speed limits
            float speedMul = 1f, accelMul = 1f;
            bool boosting = boostTime > 0f;
            if (onSand) { speedMul = st.offroad; accelMul = K.offroadAccelMul; }
            if (SF != null) { speedMul *= SF.speed; accelMul *= SF.accel; }
            if (boosting) speedMul = MathX.Lerp(speedMul, 1f, 0.75f);
            float vmaxL = st.maxSpeed * speedMul * speedScale;
            if (slowTime > 0f) vmaxL *= slowFactor;
            if (boosting) vmaxL *= 1f + K.boostSpeedGain * boostPower;
            if (slipActive) vmaxL *= 1f + K.slipBonus;
            vmax = vmaxL;

            // ---- longitudinal
            if (groundedNow)
            {
                if (spinTime > 0f) lvF *= Mathf.Exp(-2.4f * dt);
                else if (stunTime > 0f) lvF *= Mathf.Exp(-6f * dt);
                else
                {
                    if (thr > 0f)
                    {
                        if (lvF < 0f) lvF += K.brakeDecel * 0.8f * dt;
                        else if (lvF < vmaxL)
                        {
                            float x = lvF / vmaxL;
                            float a = st.accel * accelMul * (boosting ? K.boostAccelMul : 1f) * (1f - x * x);
                            if (bogTime > 0f) a *= 0.4f;
                            lvF += a * thr * dt;
                        }
                    }
                    if (lvF > vmaxL) lvF = Mathf.Max(vmaxL, lvF - (onSand ? K.offroadDecel : K.overspeedDecel) * dt);
                    if (brk > 0f)
                    {
                        if (lvF > 0.5f) lvF = Mathf.Max(0f, lvF - K.brakeDecel * brk * (SF != null ? SF.brake : 1f) * dt);
                        else lvF = Mathf.Max(-K.reverseMax, lvF - K.reverseAccel * brk * dt);
                    }
                    else if (thr == 0f)
                    {
                        float drag = (K.coastDrag + 0.0012f * lvF * lvF) * (SF != null ? SF.coast : 1f);
                        lvF = MathX.Approach(lvF, 0f, drag * dt);
                    }
                    if (onSand && lvF > 0f) lvF -= 2.2f * dt;
                    if (SF != null && SF.drag > 0f && lvF > 0f) lvF -= SF.drag * dt;
                }
            }
            else lvF *= Mathf.Exp(-0.03f * dt);

            // ---- steering / yaw (Unity: heading increases to the right, so right steer = positive yaw)
            float absV = Mathf.Abs(lvF);
            float turn = st.turn * (0.38f + 0.62f * MathX.Clamp(absV / 6f, 0f, 1f)) * (1f - 0.40f * MathX.Clamp(absV / st.maxSpeed, 0f, 1.15f));
            if (slideTime > 0f) turn *= 0.55f;
            if (SF != null) turn *= SF.turn;
            float yawTarget;
            if (drifting)
            {
                float toward = MathX.Clamp(steerIn * driftDir, -1f, 1f);
                float mix = toward >= 0f ? 0.7f + 0.65f * toward : 0.7f + 1.1f * toward;   // 1.35 tightest .. 0.7 neutral .. -0.4 full counter-steer
                yawTarget = driftDir * turn * K.driftYawScale * mix;
            }
            else yawTarget = steerIn * turn * (lvF >= -0.3f ? 1f : -1f) * MathX.Clamp(absV / 2.5f, 0f, 1f);
            if (!groundedNow) yawTarget *= 0.55f;
            if (spinTime > 0f) yawTarget = 0f;
            yawRate = MathX.Damp(yawRate, yawTarget, groundedNow ? 16f : 6f, dt);

            // rebuild world velocity from (vF, vS) in the old heading, rotate, re-project
            vel.x = sinH * lvF + cosH * lvS; vel.z = cosH * lvF - sinH * lvS;
            heading += yawRate * dt;
            sinH = Mathf.Sin(heading); cosH = Mathf.Cos(heading);
            lvF = vel.x * sinH + vel.z * cosH;
            lvS = vel.x * cosH - vel.z * sinH;

            // ---- lateral grip
            if (groundedNow)
            {
                float grip = st.grip;
                if (drifting) grip = K.driftGrip;
                if (slideTime > 0f) grip = 0.9f;
                if (onSand) grip *= 0.75f;
                if (SF != null) grip *= drifting ? SF.driftGrip : SF.grip;
                float before = Mathf.Sqrt(lvF * lvF + lvS * lvS);
                lvS *= Mathf.Exp(-grip * dt);
                float after = Mathf.Sqrt(lvF * lvF + lvS * lvS);
                if (after > 1e-3f) lvF *= MathX.Lerp(1f, before / after, drifting ? 0.97f : 0.55f);
            }
            vF = lvF; vS = lvS;
            vel.x = sinH * lvF + cosH * lvS; vel.z = cosH * lvF - sinH * lvS;

            // ---- move
            pos.x += vel.x * dt; pos.z += vel.z * dt;
            tr.Query(pos, qIndex, q); qIndex = q.index;
            Walls(dt);

            // ---- vertical
            float g = K.gravity, gy = q.height;
            if (grounded)
            {
                float yBall = pos.y + vel.y * dt - 0.5f * g * dt * dt;
                if (yBall > gy + 0.035f) { grounded = false; airTime = 0f; vel.y -= g * dt; pos.y = yBall; }
                else { vel.y = MathX.Clamp((gy - pos.y) / dt, -40f, 40f); pos.y = gy; }
            }
            else
            {
                vel.y -= g * dt; pos.y += vel.y * dt; airTime += dt;
                if (pos.y <= gy && vel.y <= 0.5f)
                {
                    float impact = -vel.y;
                    pos.y = gy; grounded = true;
                    vel.y = q.tangent.y * vF;
                    if (airTime > 0.22f)
                    {
                        Emit("land", new EvData { impact = impact, airTime = airTime });
                        bounceV -= Mathf.Min(impact, 16f) * 0.9f;
                        if (impact > 14f) { vel.x *= 0.96f; vel.z *= 0.96f; }
                    }
                    airTime = 0f;
                }
                else if (airTime > 0.22f && !jumpEmitted) { jumpEmitted = true; Emit("jump"); }
            }
            if (grounded) jumpEmitted = false;

            // ---- surfaces
            if (grounded && q.surface == Surf.Boost && padCooldown <= 0f)
            {
                padCooldown = 0.7f;
                ApplyBoost(K.padBoostPower, K.padBoostDuration, "pad", true);
                Emit("boostpad");
            }
            if (grounded && q.surface != Surf.Sand && Mathf.Abs(q.lateral) < q.halfWidth * 0.9f && spinTime <= 0f && q.surface != Surf.Ramp && !q.gap) { safeS = q.s; safeLat = q.lateral; }

            // ---- slipstream
            Slipstream(dt, ctx);

            // ---- stuck / fall detection
            if (q.gap && pos.y < q.roadHeight - 2.5f && respawnT < 0f) { safeS = tr.GapRespawn(q.s); safeLat = 0f; RequestRespawn("gap"); }   // fell into the gap (lava / chasm)
            else if (pos.y < gy - K.fallDepth || airTime > K.maxAirTime) RequestRespawn("fall");
            if (ctx.running && controllable && !finished && Mathf.Abs(vF) < 1.2f && (c.throttle > 0.5f || c.brake > 0.5f))
            {
                stuckTimer += dt;
                if (stuckTimer > K.stuckTime) { stuckTimer = 0f; RequestRespawn("stuck"); }
            }
            else stuckTimer = Mathf.Max(0f, stuckTimer - dt * 2f);
            surface = grounded ? q.surface : Surf.Air;
        }

        void Walls(float dt)
        {
            float lim = q.corridor - K.radius, lat = q.lateral, a = Mathf.Abs(lat);
            if (a <= lim) { wallTime = 0f; return; }
            float side = lat > 0f ? 1f : -1f, over = a - lim, rx = q.right.x * side, rz = q.right.z * side;
            pos.x -= rx * over; pos.z -= rz * over;
            float vn = vel.x * rx + vel.z * rz;                    // outward speed
            float spd = Mathf.Sqrt(vel.x * vel.x + vel.z * vel.z);
            if (vn > 0f)
            {
                vel.x -= rx * vn * (1f + K.wallBounce); vel.z -= rz * vn * (1f + K.wallBounce);
                float glance = spd > 0.1f ? vn / spd : 0f;         // 0 = scrape, 1 = head on
                float loss = 1f - MathX.Clamp(glance * 0.55f, 0f, 0.5f);
                vel.x *= loss; vel.z *= loss;
                if (vn > 2.5f) { lastImpact = vn; Emit("wall", new EvData { strength = vn, side = (int)side, pos = pos }); bounceV += vn * 0.4f; }
                if (drifting && vn > 5f) EndDrift(false);
            }
            float sc = 1f - K.wallScrape * dt;
            vel.x *= sc; vel.z *= sc;
            // gently align to the track so we never stick facing the wall
            float th = Mathf.Atan2(q.tangent.x, q.tangent.z), d = MathX.AngleDiff(th, heading);
            if (Mathf.Abs(d) < 1.9f && spd > 2f) heading += MathX.Clamp(d, -1f, 1f) * Mathf.Min(1f, 2.6f * dt);
            wallTime += dt;
            track.Query(pos, qIndex, q); qIndex = q.index;
        }

        void Slipstream(float dt, StepContext ctx)
        {
            bool draft = false;
            if (vF > 12f && ctx.karts != null)
            {
                var f = forward; float fx = f.x, fz = f.z, rx = fz, rz = -fx;
                for (int i = 0; i < ctx.karts.Count; i++)
                {
                    var o = ctx.karts[i];
                    if (o == this || o.respawnT >= 0f || o.vF < 10f) continue;
                    float dx = o.pos.x - pos.x, dz = o.pos.z - pos.z;
                    float ahead = dx * fx + dz * fz;
                    if (ahead < 2.5f || ahead > K.slipDistance || Mathf.Abs(o.pos.y - pos.y) > 3f) continue;   // (a kart on another level of a crossing gives no draft)
                    if (Mathf.Abs(dx * rx + dz * rz) < K.slipWidth) { draft = true; break; }
                }
            }
            if (draft) slipTime = Mathf.Min(slipTime + dt, K.slipDelay + 3f);
            else slipTime = Mathf.Max(0f, slipTime - dt * 2.5f);
            slipActive = slipActive ? slipTime > 0.35f : slipTime >= K.slipDelay;
            inDraft = draft;
        }

        // ------------------------------------------------------------------ visual state (smoothed; the view just applies it)
        /// <summary>Per-frame visual state update. alpha = fixed-step interpolation factor. Never touches scene objects.</summary>
        public void UpdateVisual(float alpha, float dt)
        {
            visPos = Vector3.Lerp(prevPos, pos, alpha);
            visHeading = MathX.LerpAngle(prevHeading, heading, alpha);
            // orientation follows the ground (smoothed); levels out in the air
            Vector3 target = grounded ? q.normal : Vector3.up;
            visNormal = Vector3.Lerp(visNormal, target, 1f - Mathf.Exp(-(grounded ? 14f : 3f) * dt)).normalized;
            // spin-out visual rotation
            if (spinTime > 0f) { float t = 1f - spinTime / spinDuration; spinAngle = MathX.TAU * 2f * (1f - (1f - t) * (1f - t)); }
            else spinAngle = 0f;

            // body lean / pitch / bounce (euler angles in the UNITY local frame of the model: x pitch, y yaw, z roll)
            float yaw = yawRate;
            float rollT = MathX.Clamp(yaw * 0.085f, -0.22f, 0.22f) - (drifting ? driftDir * 0.02f : 0f);
            roll = MathX.Damp(roll, rollT, 9f, dt);
            float accel = (vF - lastVF) / Mathf.Max(dt, 1e-3f); lastVF = vF;
            accelSmooth = MathX.Damp(accelSmooth, MathX.Clamp(accel, -40f, 40f), 6f, dt);
            float pitchT = MathX.Clamp(-accelSmooth * 0.0035f, -0.1f, 0.1f);
            pitch = MathX.Damp(pitch, pitchT, 8f, dt);
            // spring
            bounceV += (-140f * bounceY - 11f * bounceV) * dt;
            bounceY += bounceV * dt;
            bounceY = MathX.Clamp(bounceY, -0.25f, 0.3f);
            if (grounded && surface == Surf.Sand && vF > 4f) bounceV += (Fx.Rand() - 0.5f) * 6f;
            driftVis = MathX.Damp(driftVis, drifting ? driftDir * 0.32f : 0f, 8f, dt);
            driverRoll = MathX.Damp(driverRoll, MathX.Clamp(yawRate * 0.12f, -0.3f, 0.3f), 10f, dt);
            visSteer = MathX.Damp(visSteer, MathX.Clamp(control.steer, -1f, 1f) * (controllable ? 1f : 0f), 14f, dt);
            wheelSteer = (drifting ? driftDir * 0.5f : 0f) * 0.3f + visSteer * 0.5f;
        }

        /// <summary>Visible flag logic: flicker when invulnerable after respawn; hidden during the respawn teleport.</summary>
        public bool VisibleFlicker()
        {
            if (respawnT >= 0f) return respawnT < 0.35f ? ((int)Mathf.Floor(respawnT * 30f)) % 2 == 0 : true;
            if (invulnTime > 0f && !shielded) return ((int)Mathf.Floor(invulnTime * 14f)) % 2 == 0 || spinTime > 0f;
            return true;
        }
    }

    /// <summary>Tiny non-deterministic random helper for purely cosmetic randomness (particles, bounce jitter).</summary>
    public static class Fx
    {
        static readonly System.Random rnd = new System.Random(12345);
        public static float Rand() { return (float)rnd.NextDouble(); }
    }

    /// <summary>Upgrade levels (0..4 each) applied to a kart's stats (+0.5 per level).</summary>
    public struct KartUpgrades
    {
        public int speed, accel, handling;
        public int Get(string key) { return key == "speed" ? speed : key == "accel" ? accel : handling; }
    }
}
