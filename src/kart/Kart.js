// Kart: arcade physics (track-aware), drift / mini-turbo, status effects, visuals and FX emission.
//
// Conventions: heading = yaw about +Y; forward = (sin h, 0, cos h); right = (-cos h, 0, sin h). steer > 0 = turn right
// (heading decreases). kart.pos is the ground-contact point at the kart's centre. World-space velocity in kart.vel.
//
// CONTROL (set by player input or AIDriver each frame): kart.control = { steer, throttle, brake, drift, useItem, ability, lookBack }
//   kart.pressed.useItem / .ability are rising-edge flags valid for the current step.
//
// EXTENSION API FOR ITEMS (all safe to call at any time; hits respect shield / invulnerability)
//   kart.applyBoost(power = 1, duration = 1.2, { source })    top-speed + accel boost (power 1 ~ +30 % speed); stacks by max
//   kart.hit({ type: 'spin'|'stun'|'slow'|'slide', duration, factor, source, force }) -> bool landed   (generic entry point)
//   kart.spinOut(duration = 1.4)  kart.stun(duration)  kart.slow(factor, duration)  kart.slide(duration)
//   kart.shield(duration)  kart.popShield()  kart.shielded (bool)   kart.makeInvulnerable(duration)  kart.invulnerable (bool)
//   kart.intangible (bool, set by abilities: passes through kart-kart collisions)
//   kart.heldItem = null | { id, ...any }       (owned by the items system; HUD reads kart.heldItem?.id)
//   kart.launch(vy)  kart.addImpulse(x, y, z)  kart.teleport(pos, heading)  kart.requestRespawn(reason)
//   state: pos, vel, heading, speed (forward m/s), forward / right (Vector3, getters), grounded, drifting, driftTier, boosting,
//          surface, s (distance along lap), lateral, q (full track query), stats, kartDef, driverDef, name, isPlayer, index, racer
//   events (kart.events.on(name, fn)): boost, spinout, bump, wall, land, jump, drift, miniturbo, respawn, startboost, shieldpop, hit,
//          boostpad, stun, slow
import * as THREE from 'three';
import { CFG } from '../config.js';
import { clamp, lerp, damp, wrapAngle, angleDiff, dampAngle, lerpAngle, approach, TAU } from '../core/math.js';
import { createEmitter } from '../core/events.js';
import { makeControl } from '../core/input.js';
import { QueryResult } from '../track/Track.js';
import { buildKartModel } from './kartModel.js';

const K = CFG.kart;
const statMap = (v, r) => r[0] + (r[1] - r[0]) * clamp((v - 1) / 9, 0, 1);
const _v = new THREE.Vector3(), _v2 = new THREE.Vector3(), _m = new THREE.Matrix4();
const _X = new THREE.Vector3(), _Y = new THREE.Vector3(), _Z = new THREE.Vector3(), _UP = new THREE.Vector3(0, 1, 0);

export class Kart {
  constructor({ kartDef, driverDef, upgrades = {}, name = 'Racer', isPlayer = false, index = 0 }) {
    this.kartDef = kartDef; this.driverDef = driverDef; this.name = name; this.isPlayer = isPlayer; this.index = index;
    this.racer = null;
    const s = kartDef.stats, up = (k) => Math.min(10, s[k] + 0.5 * (upgrades[k] || 0));
    this.stats = {
      maxSpeed: statMap(up('speed'), K.speedRange),
      accel: statMap(up('accel'), K.accelRange),
      turn: statMap(up('handling'), K.turnRange),
      grip: statMap(up('handling'), K.gripRange),
      mass: statMap(s.weight, K.massRange),
      offroad: K.offroadByBody[kartDef.style?.body] ?? K.offroadSpeedMul,
    };
    this.model = buildKartModel(kartDef, driverDef);
    this.group = this.model.group;
    this.group.traverse(o => { if (o.isMesh) o.castShadow = true; });
    this.events = createEmitter();

    this.control = makeControl();
    this.pressed = { useItem: false, ability: false };
    this._prev = { useItem: false, ability: false, drift: false, thr: false };
    this.heldItem = null;
    this.abilityUsed = false;

    this.pos = new THREE.Vector3(); this.prevPos = new THREE.Vector3(); this.vel = new THREE.Vector3();
    this.heading = 0; this.prevHeading = 0; this.yawRate = 0;
    this.vF = 0; this.vS = 0;
    this.grounded = true; this.airTime = 0;
    this.q = new QueryResult(); this.qIndex = -1; this.track = null;
    this.surface = 'road';

    this.drifting = false; this.driftDir = 0; this.driftTime = 0; this.driftTier = 0; this.driftArmed = false; this.driftBlend = 0;
    this.boostTime = 0; this.boostPower = 0;
    this.spinTime = 0; this.spinDuration = 1; this.stunTime = 0; this.slowTime = 0; this.slowFactor = 1; this.slideTime = 0;
    this.shieldTime = 0; this.invulnTime = 0; this.intangible = false;
    this.bogTime = 0; this.padCooldown = 0; this.speedScale = 1;
    this.slipTime = 0; this.slipActive = false;
    this.preGoPress = null;
    this.respawnT = -1; this.safeS = 0; this.safeLat = 0; this.stuckTimer = 0;
    this.wallTime = 0; this.time = 0; this.frozen = false;
    this.finished = false;

    // visuals
    this.visPos = new THREE.Vector3(); this.visHeading = 0; this.visNormal = new THREE.Vector3(0, 1, 0);
    this.bounceY = 0; this.bounceV = 0; this.roll = 0; this.pitch = 0; this.visSteer = 0; this.spinAngle = 0; this.driftVis = 0;
    this.accelSmooth = 0; this._lastVF = 0;
    this.fxAcc = { dust: 0, spark: 0, flame: 0, smoke: 0 };
    this.shieldMesh = null;
    this.lastImpact = 0;
  }

  // ------------------------------------------------------------------ accessors
  get speed() { return this.vF; }
  get speedKmh() { return Math.abs(this.vF) * 3.6; }
  get position() { return this.pos; }
  get velocity() { return this.vel; }
  get forward() { return new THREE.Vector3(Math.sin(this.heading), 0, Math.cos(this.heading)); }
  get right() { return new THREE.Vector3(-Math.cos(this.heading), 0, Math.sin(this.heading)); }
  get s() { return this.q.s; }
  get lateral() { return this.q.lateral; }
  get boosting() { return this.boostTime > 0; }
  get shielded() { return this.shieldTime > 0; }
  get invulnerable() { return this.invulnTime > 0 || this.respawnT >= 0 || this.ghosted === true; }   // ghosted: set by the Ghost Run ability (src/items)
  get spinning() { return this.spinTime > 0; }
  get stunned() { return this.stunTime > 0; }
  get controllable() { return this.spinTime <= 0 && this.stunTime <= 0 && this.respawnT < 0; }
  emit(name, data = {}) { data.kart = this; this.events.emit(name, data); }

  // ------------------------------------------------------------------ placement
  place(track, pos, heading) {
    this.track = track;
    this.pos.copy(pos); this.prevPos.copy(pos); this.vel.set(0, 0, 0);
    this.heading = this.prevHeading = heading; this.yawRate = 0; this.vF = this.vS = 0;
    this.grounded = true; this.airTime = 0; this.qIndex = -1;
    track.query(this.pos, -1, this.q); this.qIndex = this.q.index;
    this.pos.y = this.q.height; this.prevPos.copy(this.pos);
    this.safeS = this.q.s; this.safeLat = this.q.lateral;
    this.visPos.copy(this.pos); this.visHeading = heading; this.visNormal.copy(this.q.normal);
    this._applyTransform();
  }

  teleport(pos, heading) {
    this.pos.copy(pos); this.prevPos.copy(pos); this.vel.set(0, 0, 0); this.heading = this.prevHeading = heading;
    this.vF = this.vS = 0; this.yawRate = 0; this.grounded = true; this.airTime = 0;
    this.endDrift(false);
    this.track.query(this.pos, -1, this.q); this.qIndex = this.q.index;
    this.visPos.copy(pos); this.visHeading = heading;
  }

  // ------------------------------------------------------------------ extension API
  applyBoost(power = 1, duration = 1.2, opts = {}) {
    const fresh = this.boostTime <= 0;
    this.boostPower = fresh ? power : Math.max(this.boostPower, power);
    this.boostTime = Math.max(this.boostTime, duration);
    if (this.grounded && (fresh || opts.kick)) {
      const f = this.forward, k = 2.5 * power;
      this.vel.x += f.x * k; this.vel.z += f.z * k;
    }
    this.emit('boost', { power, duration, source: opts.source || 'item' });
  }
  makeInvulnerable(d) { this.invulnTime = Math.max(this.invulnTime, d); }
  shield(d = 8) { this.shieldTime = Math.max(this.shieldTime, d); this._ensureShieldMesh(); }
  popShield() { if (this.shieldTime > 0) { this.shieldTime = 0; this.emit('shieldpop'); return true; } return false; }

  /** Returns true if the hit landed. Shield absorbs one hit; invulnerable karts ignore hits (unless `force`). */
  _canBeHit(force) {
    if (force) return true;
    if (this.invulnerable) return false;
    if (this.shieldTime > 0) { this.popShield(); return false; }
    return true;
  }
  hit({ type = 'spin', duration, factor, source, force = false } = {}) {
    if (!this._canBeHit(force)) return false;
    if (type === 'spin') this._spin(duration ?? 1.4);
    else if (type === 'stun') this._stun(duration ?? 1.2);
    else if (type === 'slow') this._slow(factor ?? 0.6, duration ?? 3);
    else if (type === 'slide') this._slide(duration ?? 2.2);
    else return false;
    this.emit('hit', { type, source });
    return true;
  }
  spinOut(duration = 1.4, opts) { return this.hit({ type: 'spin', duration, ...opts }); }
  stun(duration = 1.2, opts) { return this.hit({ type: 'stun', duration, ...opts }); }
  slow(factor = 0.6, duration = 3, opts) { return this.hit({ type: 'slow', factor, duration, ...opts }); }
  slide(duration = 2.2, opts) { return this.hit({ type: 'slide', duration, ...opts }); }
  _spin(d) { this.endDrift(false); this.spinTime = d; this.spinDuration = d; this.boostTime = Math.min(this.boostTime, 0.2); this.emit('spinout', { duration: d }); }
  _stun(d) { this.endDrift(false); this.stunTime = Math.max(this.stunTime, d); this.emit('stun', { duration: d }); }
  _slow(f, d) { this.slowFactor = Math.min(this.slowTime > 0 ? this.slowFactor : 1, f); this.slowTime = Math.max(this.slowTime, d); this.emit('slow', { factor: f, duration: d }); }
  _slide(d) { this.endDrift(false); this.slideTime = Math.max(this.slideTime, d); }
  launch(vy) { this.vel.y = vy; this.grounded = false; this.airTime = 0; }
  addImpulse(x, y, z) { this.vel.x += x; this.vel.y += y; this.vel.z += z; if (y > 1) this.grounded = false; }

  requestRespawn(reason = 'manual') {
    if (this.respawnT >= 0) return;
    this.respawnT = 0; this.endDrift(false);
    this.emit('respawn', { reason });
  }

  // ------------------------------------------------------------------ drift
  startDrift(dir) {
    this.drifting = true; this.driftDir = dir; this.driftTime = 0; this.driftTier = 0;
    this.emit('drift', { tier: 0, start: true });
  }
  endDrift(release = true) {
    if (!this.drifting) { this.driftArmed = false; return; }
    const tier = this.driftTier;
    this.drifting = false; this.driftArmed = false;
    if (release && tier > 0) {
      const mt = K.miniTurbo[tier - 1];
      this.applyBoost(mt.power, mt.duration, { source: 'miniturbo', kick: true });
      this.emit('miniturbo', { tier });
    }
    this.driftTime = 0; this.driftTier = 0;
  }

  // ------------------------------------------------------------------ GO
  onGo() {
    const c = this.control, p = this.preGoPress;
    if (c.throttle > 0.5 && p !== null) {
      if (p <= K.startBoostWindow) {
        const perfect = p <= K.startBoostPerfect;
        this.applyBoost(perfect ? 0.85 : 0.5, perfect ? 1.1 : 0.6, { source: 'start', kick: true });
        this.emit('startboost', { perfect });
      } else this.bogTime = 0.8;
    }
    this.preGoPress = null;
  }

  // ------------------------------------------------------------------ simulation step
  update(dt, ctx) {
    const track = this.track = ctx.track;
    const c = this.control;
    this.pressed.useItem = c.useItem && !this._prev.useItem;
    this.pressed.ability = c.ability && !this._prev.ability;
    const thrDown = c.throttle > 0.5;
    this.time += dt;
    this.prevPos.copy(this.pos); this.prevHeading = this.heading;

    // timers
    if (this.boostTime > 0) { this.boostTime -= dt; if (this.boostTime <= 0) this.boostPower = 0; }
    if (this.stunTime > 0) this.stunTime -= dt;
    if (this.slowTime > 0) { this.slowTime -= dt; if (this.slowTime <= 0) this.slowFactor = 1; }
    if (this.slideTime > 0) this.slideTime -= dt;
    if (this.shieldTime > 0) this.shieldTime -= dt;
    if (this.invulnTime > 0) this.invulnTime -= dt;
    if (this.bogTime > 0) this.bogTime -= dt;
    if (this.padCooldown > 0) this.padCooldown -= dt;
    if (this.spinTime > 0) { this.spinTime -= dt; if (this.spinTime <= 0) this.invulnTime = Math.max(this.invulnTime, 0.9); }

    // respawn sequence (fade out, teleport, fade in)
    if (this.respawnT >= 0) {
      this.respawnT += dt;
      this.vel.multiplyScalar(0.9); this.vF *= 0.9;
      if (this.respawnT >= 0.35 && !this._respawned) {
        this._respawned = true;
        const pl = track.placement(track.respawnS(this.safeS - 2), clamp(this.safeLat, -this.q.halfWidth * 0.4, this.q.halfWidth * 0.4));
        this.teleport(pl.pos, pl.heading);
        this.boostTime = 0; this.boostPower = 0; this.spinTime = 0; this.stunTime = 0; this.slideTime = 0; this.slowTime = 0;
        this.slipTime = 0; this.slipActive = false;
        this.invulnTime = 2.2;
      }
      if (this.respawnT >= 0.75) { this.respawnT = -1; this._respawned = false; }
      this._finishStep(c, thrDown);
      return;
    }

    if (ctx.frozen) {
      // countdown: track throttle timing for the start boost
      if (thrDown && !this._prev.thr) this.preGoPress = ctx.cdRemaining ?? 0;
      if (!thrDown) this.preGoPress = null;
      this.vel.set(0, 0, 0); this.vF = this.vS = 0;
      this.pos.y = this.q.height;
      this._finishStep(c, thrDown);
      return;
    }

    this._physics(dt, ctx, c);
    this._finishStep(c, thrDown);
  }

  _finishStep(c, thrDown) {
    this._prev.useItem = c.useItem; this._prev.ability = c.ability; this._prev.drift = c.drift; this._prev.thr = thrDown;
  }

  _physics(dt, ctx, c) {
    const track = this.track, st = this.stats, q = this.q;
    const control = this.controllable;
    const steerIn = control ? clamp(c.steer, -1, 1) : 0;
    const thr = control ? clamp(c.throttle, 0, 1) : 0;
    const brk = control ? clamp(c.brake, 0, 1) : 0;
    const grounded = this.grounded;
    const surf = grounded ? q.surface : 'air';
    const onSand = surf === 'sand';
    const SF = K.surfaces?.[surf] || null;                  // ice / shallow water: see CFG.kart.surfaces

    let sinH = Math.sin(this.heading), cosH = Math.cos(this.heading);
    let vF = this.vel.x * sinH + this.vel.z * cosH;
    let vS = -this.vel.x * cosH + this.vel.z * sinH;

    // ---- drift state machine
    if (grounded && control) {
      if (!this.drifting) {
        if (c.drift && !this._prev.drift && vF > K.driftMinSpeed - 1) {
          this.vel.y = K.hopSpeed; this.grounded = false; this.airTime = 0; this.driftArmed = true;
          this.emit('hop');
        }
        if (c.drift && this.driftArmed && Math.abs(steerIn) > 0.25 && vF > K.driftMinSpeed) this.startDrift(steerIn > 0 ? 1 : -1);
      }
    }
    if (!c.drift) this.driftArmed = false;
    if (this.drifting) {
      if (!c.drift || vF < K.driftMinSpeed * 0.6 || !control) this.endDrift(control && c.drift === false);
      else {
        const toward = clamp(steerIn * this.driftDir, -1, 1);
        this.driftTime += dt * (0.9 + 0.3 * toward);
        let tier = 0;
        for (let i = 0; i < K.driftTiers.length; i++) if (this.driftTime >= K.driftTiers[i]) tier = i + 1;
        if (tier !== this.driftTier) { this.driftTier = tier; this.emit('drift', { tier }); }
      }
    }
    this.driftBlend = damp(this.driftBlend, this.drifting ? 1 : 0, 9, dt);

    // ---- speed limits
    let speedMul = 1, accelMul = 1;
    const boosting = this.boostTime > 0;
    if (onSand) { speedMul = st.offroad; accelMul = K.offroadAccelMul; }
    if (SF) { speedMul *= SF.speed; accelMul *= SF.accel; }
    if (boosting) speedMul = lerp(speedMul, 1, 0.75);
    let vmax = st.maxSpeed * speedMul * this.speedScale;
    if (this.slowTime > 0) vmax *= this.slowFactor;
    if (boosting) vmax *= 1 + K.boostSpeedGain * this.boostPower;
    if (this.slipActive) vmax *= 1 + K.slipBonus;
    this.vmax = vmax;

    // ---- longitudinal
    if (grounded) {
      if (this.spinTime > 0) vF *= Math.exp(-2.4 * dt);
      else if (this.stunTime > 0) vF *= Math.exp(-6 * dt);
      else {
        if (thr > 0) {
          if (vF < 0) vF += K.brakeDecel * 0.8 * dt;
          else if (vF < vmax) {
            const x = vF / vmax;
            let a = st.accel * accelMul * (boosting ? K.boostAccelMul : 1) * (1 - x * x);
            if (this.bogTime > 0) a *= 0.4;
            vF += a * thr * dt;
          }
        }
        if (vF > vmax) vF = Math.max(vmax, vF - (onSand ? K.offroadDecel : K.overspeedDecel) * dt);
        if (brk > 0) {
          if (vF > 0.5) vF = Math.max(0, vF - K.brakeDecel * brk * (SF ? SF.brake : 1) * dt);
          else vF = Math.max(-K.reverseMax, vF - K.reverseAccel * brk * dt);
        } else if (thr === 0) {
          const drag = (K.coastDrag + 0.0012 * vF * vF) * (SF ? SF.coast : 1);
          vF = approach(vF, 0, drag * dt);
        }
        if (onSand && vF > 0) vF -= 2.2 * dt;
        if (SF?.drag && vF > 0) vF -= SF.drag * dt;
      }
    } else {
      vF *= Math.exp(-0.03 * dt);
    }

    // ---- steering / yaw
    const absV = Math.abs(vF);
    let turn = st.turn * (0.38 + 0.62 * clamp(absV / 6, 0, 1)) * (1 - 0.40 * clamp(absV / st.maxSpeed, 0, 1.15));
    if (this.slideTime > 0) turn *= 0.55;
    if (SF) turn *= SF.turn;
    let yawTarget;
    if (this.drifting) {
      const toward = clamp(steerIn * this.driftDir, -1, 1);
      const mix = toward >= 0 ? 0.7 + 0.65 * toward : 0.7 + 1.1 * toward;   // 1.35 tightest .. 0.7 neutral .. -0.4 full counter-steer (unwinds the slide)
      yawTarget = -this.driftDir * turn * K.driftYawScale * mix;
    } else yawTarget = -steerIn * turn * (vF >= -0.3 ? 1 : -1) * clamp(absV / 2.5, 0, 1);
    if (!grounded) yawTarget *= 0.55;
    if (this.spinTime > 0) yawTarget = 0;
    this.yawRate = damp(this.yawRate, yawTarget, grounded ? 16 : 6, dt);

    // rebuild world velocity from (vF, vS) in the old heading, rotate, re-project
    this.vel.x = sinH * vF - cosH * vS; this.vel.z = cosH * vF + sinH * vS;
    this.heading += this.yawRate * dt;
    sinH = Math.sin(this.heading); cosH = Math.cos(this.heading);
    vF = this.vel.x * sinH + this.vel.z * cosH;
    vS = -this.vel.x * cosH + this.vel.z * sinH;

    // ---- lateral grip
    if (grounded) {
      let grip = st.grip;
      if (this.drifting) grip = K.driftGrip;
      if (this.slideTime > 0) grip = 0.9;
      if (onSand) grip *= 0.75;
      if (SF) grip *= this.drifting ? SF.driftGrip : SF.grip;
      const before = Math.hypot(vF, vS);
      vS *= Math.exp(-grip * dt);
      const after = Math.hypot(vF, vS);
      if (after > 1e-3) vF *= lerp(1, before / after, this.drifting ? 0.97 : 0.55);
    }
    this.vF = vF; this.vS = vS;
    this.vel.x = sinH * vF - cosH * vS; this.vel.z = cosH * vF + sinH * vS;

    // ---- move
    this.pos.x += this.vel.x * dt; this.pos.z += this.vel.z * dt;
    track.query(this.pos, this.qIndex, q); this.qIndex = q.index;
    this._walls(dt, ctx);

    // ---- vertical
    const g = K.gravity, gy = q.height;
    if (this.grounded) {
      const yBall = this.pos.y + this.vel.y * dt - 0.5 * g * dt * dt;
      if (yBall > gy + 0.035) {
        this.grounded = false; this.airTime = 0;
        this.vel.y -= g * dt; this.pos.y = yBall;
      } else {
        this.vel.y = clamp((gy - this.pos.y) / dt, -40, 40);
        this.pos.y = gy;
      }
    } else {
      this.vel.y -= g * dt; this.pos.y += this.vel.y * dt; this.airTime += dt;
      if (this.pos.y <= gy && this.vel.y <= 0.5) {
        const impact = -this.vel.y;
        this.pos.y = gy; this.grounded = true;
        this.vel.y = q.tangent.y * this.vF;
        if (this.airTime > 0.22) {
          this.emit('land', { impact, airTime: this.airTime });
          this.bounceV -= Math.min(impact, 16) * 0.9;
          if (impact > 14) { this.vel.x *= 0.96; this.vel.z *= 0.96; }
        }
        this.airTime = 0;
      } else if (this.airTime > 0.22 && !this._jumpEmitted) { this._jumpEmitted = true; this.emit('jump'); }
    }
    if (this.grounded) this._jumpEmitted = false;

    // ---- surfaces
    if (this.grounded && q.surface === 'boost' && this.padCooldown <= 0) {
      this.padCooldown = 0.7;
      this.applyBoost(K.padBoost.power, K.padBoost.duration, { source: 'pad', kick: true });
      this.emit('boostpad');
    }
    if (this.grounded && q.surface !== 'sand' && Math.abs(q.lateral) < q.halfWidth * 0.9 && this.spinTime <= 0 && q.surface !== 'ramp' && !q.gap) { this.safeS = q.s; this.safeLat = q.lateral; }

    // ---- slipstream
    this._slipstream(dt, ctx);

    // ---- stuck / fall detection
    if (q.gap && this.pos.y < q.roadHeight - 2.5 && this.respawnT < 0) { this.safeS = track.gapRespawn(q.s); this.safeLat = 0; this.requestRespawn('gap'); }   // fell into the gap (lava / chasm)
    else if (this.pos.y < gy - K.fallDepth || this.airTime > K.maxAirTime) this.requestRespawn('fall');
    if (ctx.running && this.controllable && !this.finished && Math.abs(this.vF) < 1.2 && (c.throttle > 0.5 || c.brake > 0.5)) {
      this.stuckTimer += dt;
      if (this.stuckTimer > K.stuckTime) { this.stuckTimer = 0; this.requestRespawn('stuck'); }
    } else this.stuckTimer = Math.max(0, this.stuckTimer - dt * 2);
    this.surface = this.grounded ? q.surface : 'air';
  }

  _walls(dt) {
    const q = this.q, lim = q.corridor - K.radius, lat = q.lateral, a = Math.abs(lat);
    if (a <= lim) { this.wallTime = 0; return; }
    const side = lat > 0 ? 1 : -1, over = a - lim, rx = q.right.x * side, rz = q.right.z * side;
    this.pos.x -= rx * over; this.pos.z -= rz * over;
    const vn = this.vel.x * rx + this.vel.z * rz;           // outward speed
    const speed = Math.hypot(this.vel.x, this.vel.z);
    if (vn > 0) {
      this.vel.x -= rx * vn * (1 + K.wallBounce); this.vel.z -= rz * vn * (1 + K.wallBounce);
      const glance = speed > 0.1 ? vn / speed : 0;               // 0 = scrape, 1 = head on
      const loss = 1 - clamp(glance * 0.55, 0, 0.5);
      this.vel.x *= loss; this.vel.z *= loss;
      if (vn > 2.5) { this.lastImpact = vn; this.emit('wall', { strength: vn, side, point: this.pos }); this.bounceV += vn * 0.4; }
      if (this.drifting && vn > 5) this.endDrift(false);
    }
    const sc = 1 - K.wallScrape * dt;
    this.vel.x *= sc; this.vel.z *= sc;
    // gently align to the track so we never stick facing the wall
    const th = Math.atan2(q.tangent.x, q.tangent.z), d = angleDiff(th, this.heading);
    if (Math.abs(d) < 1.9 && speed > 2) this.heading += clamp(d, -1, 1) * Math.min(1, 2.6 * dt);
    this.wallTime += dt;
    track_requery(this);
  }

  _slipstream(dt, ctx) {
    let inDraft = false;
    if (this.vF > 12 && ctx.karts) {
      const f = this.forward, fx = f.x, fz = f.z, rx = -fz, rz = fx;   // right = (-cos, sin) = (-fz, fx)
      for (const o of ctx.karts) {
        if (o === this || o.respawnT >= 0 || o.vF < 10) continue;
        const dx = o.pos.x - this.pos.x, dz = o.pos.z - this.pos.z;
        const ahead = dx * fx + dz * fz;
        if (ahead < 2.5 || ahead > K.slipDistance || Math.abs(o.pos.y - this.pos.y) > 3) continue;   // (a kart on another level of a crossing gives no draft)
        if (Math.abs(dx * rx + dz * rz) < K.slipWidth) { inDraft = true; break; }
      }
    }
    if (inDraft) this.slipTime = Math.min(this.slipTime + dt, K.slipDelay + 3);
    else this.slipTime = Math.max(0, this.slipTime - dt * 2.5);
    this.slipActive = this.slipActive ? this.slipTime > 0.35 : this.slipTime >= K.slipDelay;
    this.inDraft = inDraft;
  }

  // ------------------------------------------------------------------ visuals
  _ensureShieldMesh() {
    if (this.shieldMesh) return;
    const m = new THREE.Mesh(new THREE.SphereGeometry(1.7, 16, 12), new THREE.MeshBasicMaterial({ color: 0x8be9ff, transparent: true, opacity: 0.28, depthWrite: false }));
    m.position.y = 0.8; m.visible = false;
    this.group.add(m); this.shieldMesh = m;
  }

  _applyTransform() {
    const g = this.group;
    g.position.copy(this.visPos);
    const h = this.visHeading + this.spinAngle;
    _Z.set(Math.sin(h), 0, Math.cos(h));
    const up = this.visNormal;
    _Z.addScaledVector(up, -_Z.dot(up)).normalize();
    _X.crossVectors(up, _Z).normalize();
    _Y.crossVectors(_Z, _X);
    _m.makeBasis(_X, _Y, _Z);
    g.quaternion.setFromRotationMatrix(_m);
  }

  /** Per-frame visual update. alpha = fixed-step interpolation factor. fx = ParticleSystem (optional). */
  updateVisual(alpha, dt, fx, camPos) {
    const q = this.q;
    this.visPos.lerpVectors(this.prevPos, this.pos, alpha);
    this.visHeading = lerpAngle(this.prevHeading, this.heading, alpha);
    // orientation follows the ground (smoothed); levels out in the air
    const target = this.grounded ? q.normal : _UP;
    this.visNormal.lerp(target, 1 - Math.exp(-(this.grounded ? 14 : 3) * dt)).normalize();
    // spin-out visual rotation
    if (this.spinTime > 0) {
      const t = 1 - this.spinTime / this.spinDuration;
      this.spinAngle = TAU * 2 * (1 - (1 - t) * (1 - t));
    } else this.spinAngle = 0;
    this._applyTransform();

    // body lean / pitch / bounce
    const yaw = this.yawRate;
    const rollT = clamp(yaw * 0.085, -0.22, 0.22) + (this.drifting ? this.driftDir * 0.02 : 0);
    this.roll = damp(this.roll, rollT, 9, dt);
    const accel = (this.vF - this._lastVF) / Math.max(dt, 1e-3); this._lastVF = this.vF;
    this.accelSmooth = damp(this.accelSmooth, clamp(accel, -40, 40), 6, dt);
    const pitchT = clamp(-this.accelSmooth * 0.0035, -0.1, 0.1) + (this.grounded ? 0 : clamp(-this.vel.y * 0.012, -0.2, 0.2) * 0);
    this.pitch = damp(this.pitch, pitchT, 8, dt);
    // spring
    this.bounceV += (-140 * this.bounceY - 11 * this.bounceV) * dt;
    this.bounceY += this.bounceV * dt;
    this.bounceY = clamp(this.bounceY, -0.25, 0.3);
    if (this.grounded && this.surface === 'sand' && this.vF > 4) this.bounceV += (Math.random() - 0.5) * 6;
    this.driftVis = damp(this.driftVis, this.drifting ? -this.driftDir * 0.32 : 0, 8, dt);
    const body = this.model.body;
    body.rotation.set(this.pitch, this.driftVis, this.roll, 'YXZ');
    body.position.y = this.bounceY * 0.5;
    if (this.model.driver) this.model.driver.rotation.z = damp(this.model.driver.rotation.z, clamp(this.yawRate * 0.12, -0.3, 0.3), 10, dt);
    // wheels
    const m = this.model, spin = this.vF * dt / (m.wheelRadius || 0.32);
    for (const w of Object.values(m.wheels)) w.rotation.x += spin;
    this.visSteer = damp(this.visSteer, clamp(this.control.steer, -1, 1) * (this.controllable ? 1 : 0), 14, dt);
    const sa = (this.drifting ? -this.driftDir * 0.5 : 0) * 0.3 - this.visSteer * 0.5;
    if (m.steer) { m.steer.fl.rotation.y = sa; m.steer.fr.rotation.y = sa; }

    // flicker when invulnerable after respawn; hide during respawn teleport
    if (this.respawnT >= 0) this.group.visible = (this.respawnT < 0.35 ? Math.floor(this.respawnT * 30) % 2 === 0 : true);
    else if (this.invulnTime > 0 && !this.shielded) this.group.visible = Math.floor(this.invulnTime * 14) % 2 === 0 || this.spinTime > 0;
    else this.group.visible = true;
    if (this.shieldMesh) {
      this.shieldMesh.visible = this.shieldTime > 0;
      if (this.shieldTime > 0) { const p = 1 + Math.sin(this.time * 6) * 0.05; this.shieldMesh.scale.setScalar(p); this.shieldMesh.material.opacity = this.shieldTime < 2 ? 0.12 + 0.16 * (Math.floor(this.time * 8) % 2) : 0.28; }
    }

    if (fx && (!camPos || camPos.distanceToSquared(this.visPos) < 100 * 100)) this._emitFx(dt, fx);
  }

  _emitFx(dt, fx) {
    this.group.updateMatrixWorld(true);
    const A = this.fxAcc, m = this.model, speed = Math.abs(this.vF);
    const f = this.forward;
    // boost flames at the exhausts
    if (this.boostTime > 0) {
      A.flame += dt * 90;
      while (A.flame >= 1) {
        A.flame -= 1;
        for (const ex of m.exhausts || []) {
          ex.getWorldPosition(_v);
          fx.emit({ layer: 'add', x: _v.x + (Math.random() - 0.5) * 0.1, y: _v.y + (Math.random() - 0.5) * 0.1, z: _v.z + (Math.random() - 0.5) * 0.1,
            vx: -f.x * (5 + Math.random() * 4) + (Math.random() - 0.5) * 1.2, vy: (Math.random() - 0.5) * 1.2, vz: -f.z * (5 + Math.random() * 4) + (Math.random() - 0.5) * 1.2,
            life: 0.22 + Math.random() * 0.12, size0: 0.55, size1: 0.1, color0: 0xffe27a, color1: 0xff4a12, a0: 0.95, a1: 0 });
        }
      }
    } else A.flame = 0;
    // slipstream: faint wind streaks along the sides
    if (this.slipActive && speed > 10) {
      A.slip = (A.slip || 0) + dt * 45;
      const r = this.right;
      while (A.slip >= 1) {
        A.slip -= 1;
        const side = Math.random() < 0.5 ? -1 : 1, o = 1.1 + Math.random() * 0.8;
        fx.emit({ layer: 'add', x: this.visPos.x + r.x * side * o + f.x * (1 + Math.random() * 2), y: this.visPos.y + 0.4 + Math.random() * 0.7, z: this.visPos.z + r.z * side * o + f.z * (1 + Math.random() * 2),
          vx: -f.x * speed * 0.55, vy: 0, vz: -f.z * speed * 0.55, life: 0.22, size0: 0.14, size1: 0.05, color0: 0xffffff, color1: 0xbfe6ff, a0: 0.6, a1: 0 });
      }
    } else A.slip = 0;
    const wheelsRear = [m.wheels.rl, m.wheels.rr];
    if (this.grounded && this.respawnT < 0) {
      // dust on sand
      if (this.q.surface === 'sand' && speed > 4) {
        A.dust += dt * (30 + speed);
        while (A.dust >= 1) {
          A.dust -= 1;
          const w = wheelsRear[(Math.random() * 2) | 0]; w.getWorldPosition(_v);
          fx.emit({ layer: 'alpha', x: _v.x, y: _v.y - 0.15, z: _v.z, vx: -f.x * 2 + (Math.random() - 0.5) * 3, vy: 1.2 + Math.random() * 1.5, vz: -f.z * 2 + (Math.random() - 0.5) * 3,
            life: 0.7 + Math.random() * 0.4, size0: 0.5, size1: 1.9, color0: 0xe9d6a0, color1: 0xd9c48c, a0: 0.5, a1: 0, drag: 1.5 });
        }
      } else A.dust = 0;
      // shallow water: spray; ice: powder kicked up while sliding
      const surfQ = this.q.surface;
      if ((surfQ === 'shallow' && speed > 3) || (surfQ === 'ice' && speed > 8 && Math.abs(this.vS) > 1.5)) {
        const water = surfQ === 'shallow';
        A.splash = (A.splash || 0) + dt * (water ? 26 + speed * 1.4 : 14 + Math.abs(this.vS) * 4);
        while (A.splash >= 1) {
          A.splash -= 1;
          const w = wheelsRear[(Math.random() * 2) | 0]; w.getWorldPosition(_v);
          fx.emit({ layer: water ? 'add' : 'alpha', x: _v.x, y: _v.y - 0.1, z: _v.z, vx: -f.x * 1.5 + (Math.random() - 0.5) * 4, vy: (water ? 2.5 : 1.2) + Math.random() * 2.5, vz: -f.z * 1.5 + (Math.random() - 0.5) * 4,
            life: water ? 0.5 + Math.random() * 0.3 : 0.55 + Math.random() * 0.3, size0: water ? 0.34 : 0.5, size1: water ? 0.12 : 1.5, color0: water ? 0xbff6ff : 0xffffff, color1: water ? 0x5ad0e8 : 0xdcefff, a0: water ? 0.65 : 0.5, a1: 0, gravity: water ? 9 : 0, drag: water ? 0.2 : 1.4 });
        }
      } else A.splash = 0;
      // drift: tyre smoke + sparks
      if (this.drifting) {
        const col = this.driftTier > 0 ? K.driftColors[this.driftTier - 1] : 0xfff2c0;
        A.spark += dt * (this.driftTier > 0 ? 80 : 26);
        A.smoke += dt * 28;
        while (A.spark >= 1) {
          A.spark -= 1;
          const w = wheelsRear[(Math.random() * 2) | 0]; w.getWorldPosition(_v);
          const side = -this.driftDir;       // sparks fly to the outside of the drift
          const r = this.right;
          fx.emit({ layer: 'add', x: _v.x, y: _v.y - 0.1, z: _v.z,
            vx: -f.x * 2 + r.x * side * (1 + Math.random() * 3) + (Math.random() - 0.5) * 2, vy: 2 + Math.random() * 3, vz: -f.z * 2 + r.z * side * (1 + Math.random() * 3) + (Math.random() - 0.5) * 2,
            life: 0.35 + Math.random() * 0.25, size0: this.driftTier > 0 ? 0.32 : 0.2, size1: 0.05, color0: col, color1: col, a0: 1, a1: 0, gravity: 9 });
        }
        while (A.smoke >= 1) {
          A.smoke -= 1;
          const w = wheelsRear[(Math.random() * 2) | 0]; w.getWorldPosition(_v);
          fx.emit({ layer: 'alpha', x: _v.x, y: _v.y - 0.1, z: _v.z, vx: (Math.random() - 0.5) * 1.5, vy: 0.8 + Math.random(), vz: (Math.random() - 0.5) * 1.5,
            life: 0.6, size0: 0.4, size1: 1.5, color0: 0xf3f3f3, color1: 0xcfcfcf, a0: 0.38, a1: 0 });
        }
      } else { A.spark = 0; A.smoke = 0; }
    }
  }

  dispose() {
    if (this.shieldMesh) { this.shieldMesh.geometry.dispose(); this.shieldMesh.material.dispose(); }
    this.model.dispose?.();
    this.group.removeFromParent();
    this.events.clear();
  }
}

function track_requery(k) { k.track.query(k.pos, k.qIndex, k.q); k.qIndex = k.q.index; }
