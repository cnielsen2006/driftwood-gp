// AIDriver: writes into kart.control every sim step. Used for the 7 rivals and for the player's autopilot.
//   const ai = new AIDriver(kart, race, { difficulty:'normal', skill:0.5..1, lineBias:-1..1, rubber:true });
//   ai.update(dt)          // call once per sim step before kart.update
// Behaviour: pure pursuit on a racing line (track.profile.offset), speed from track.profile.speed (pre-braked),
// drifts long corners, dodges karts ahead/alongside, recovers when stuck, mild rubber-banding.
// Items: override `decideItem(kart)` (called when the kart holds an item) or set kart.control.useItem yourself.
import { CFG } from '../config.js';
import { clamp, angleDiff, lerp, mulberry32 } from '../core/math.js';

export class AIDriver {
  constructor(kart, race, opts = {}) {
    this.kart = kart; this.race = race; this.track = race.track;
    this.diff = CFG.ai[opts.difficulty] || CFG.ai.normal;
    const rng = this.rng = mulberry32(opts.seed ?? (kart.index * 7919 + 13));
    this.skill = opts.skill ?? (0.93 + rng() * 0.07);
    this.lineBias = opts.lineBias ?? (rng() - 0.5) * 0.5;      // fraction of half-width to prefer
    this.rubber = opts.rubber ?? true;
    this.driftAppetite = this.diff.drift * (0.75 + rng() * 0.25);
    this.avoid = 0; this.avoidTimer = 0;
    this.stuckTimer = 0; this.reverseTimer = 0; this.reverseDir = 1;
    this.driftCool = 0; this.driftHold = 0; this.driftDir = 0; this.exitT = 0; this.exiting = false;
    this.itemTimer = 0; this.itemDelay = this._rollItemDelay();
    this.mistakeTimer = 1 + rng() * 6; this.mistakeOff = 0; this.mistakeFor = 0;
    this.startPress = this._rollStartPress();
    this.speedMul = 1;
    this.enabled = true;
  }

  _rollItemDelay() { const [a, b] = this.diff.itemDelay; return a + this.rng() * (b - a); }
  _rollStartPress() {
    // seconds before GO at which the AI presses throttle; inside (0, 0.28) = perfect start boost
    const r = this.rng(), d = this.diff;
    if (r < 0.45 * (1 - d.mistake * 4)) return 0.05 + this.rng() * 0.2;
    if (r < 0.8) return 0.3 + this.rng() * 0.25;
    return -0.15 - this.rng() * 0.25;                          // late
  }

  /** Items agent hook: return true to fire the held item this step. */
  decideItem(kart, dt) {
    const ia = this._itemAI();
    if (ia) return ia.decideItem(dt);                    // src/items/ai.js: situational item use scaled by difficulty
    this.itemTimer += dt;
    if (this.itemTimer < this.itemDelay) return false;
    this.itemTimer = 0; this.itemDelay = this._rollItemDelay();
    return true;
  }

  _itemAI() { return this.itemAI || (this.itemAI = this.race.items ? this.race.items.aiFor(this.kart, this) : null); }

  update(dt) {
    const k = this.kart, c = k.control, track = this.track, race = this.race;
    const P = track.profile, N = track.N, ds = track.ds, q = k.q;
    const ctrl = { steer: 0, throttle: 0, brake: 0, drift: false };
    c.useItem = false; c.ability = false; c.lookBack = false;

    // ---- countdown
    if (race.phase === 'countdown') {
      c.steer = 0; c.brake = 0; c.drift = false;
      c.throttle = race.cdRemaining <= this.startPress ? 1 : 0;
      return c;
    }
    if (!k.controllable) { c.steer = 0; c.throttle = 0; c.brake = 0; c.drift = false; return c; }

    const i = q.index, speed = k.vF;
    const ahead = (n) => (i + Math.round(n / ds)) % N;

    // ---- stuck recovery (reverse out, then drive on)
    if (this.reverseTimer > 0) {
      this.reverseTimer -= dt;
      const th = Math.atan2(q.tangent.x, q.tangent.z), d = angleDiff(th, k.heading);
      c.throttle = 0; c.brake = 1; c.drift = false;
      c.steer = clamp(d * 2, -1, 1);                            // reversing flips steering, so +d rotates heading toward the track
      if (this.reverseTimer <= 0) this.stuckTimer = 0;
      return c;
    }
    if (race.phase === 'racing' && Math.abs(speed) < 1.5 && !k.finished) {
      this.stuckTimer += dt;
      if (this.stuckTimer > 1.0) { this.reverseTimer = 0.9; this.reverseDir = 1; this.stuckTimer = 0; }
    } else this.stuckTimer = Math.max(0, this.stuckTimer - dt);

    // ---- target on the racing line
    const look = clamp(5.5 + Math.abs(speed) * 0.3, 6, 17);
    const ti = ahead(look);
    const hw = track.hw[ti];
    this.mistakeTimer -= dt;
    if (this.mistakeTimer <= 0) {
      if (this.rng() < this.diff.mistake * 3) { this.mistakeFor = 0.6 + this.rng() * 0.6; this.mistakeOff = (this.rng() - 0.5) * hw * 0.9; }
      this.mistakeTimer = 2 + this.rng() * 4;
    }
    if (this.mistakeFor > 0) this.mistakeFor -= dt; else this.mistakeOff = 0;
    this._avoidance(dt, k, hw);
    let off = P.offset[ti] * this.skill + this.lineBias * hw * 0.5 + this.avoid + this.mistakeOff;
    const ih = this._itemAI()?.steerHint(dt);            // chase item boxes, dodge traps, weave when blinded
    if (ih) off += (ih.lat - off) * ih.w;
    off = clamp(off, -(hw - 2.0), hw - 2.0);
    const tx =track.px[ti] + track.rx[ti] * off, tz = track.pz[ti] + track.rz[ti] * off;
    const desired = Math.atan2(tx - k.pos.x, tz - k.pos.z);
    const err = angleDiff(desired, k.heading);

    // ---- drifting
    const kapAhead = this._avgCurv(i, 6, 20);
    const kapNow = P.curvature[(i + Math.round(5 / ds)) % N];
    this.driftCool -= dt;
    if (!k.drifting) {
      if (this.driftCool <= 0 && Math.abs(kapAhead) > 0.046 - 0.012 * this.driftAppetite && speed > 15 && k.grounded && Math.abs(err) < 0.5) {
        this.driftDir = kapAhead < 0 ? 1 : -1;      // right turn has negative curvature
        this.driftHold = 0.2;
      } else this.driftDir = 0;
    }
    let wantDrift = false;
    if (k.drifting) {
      const same = Math.sign(kapNow) === -k.driftDir;
      wantDrift = !(Math.abs(kapNow) < 0.028 || !same) || k.driftTime < 0.5;
      
      if ((q.lateral - off) * k.driftDir > 1.5 && k.driftTime > 0.3) wantDrift = false;   // cutting inside: bail out, grip back
      // unwind the slide before releasing (otherwise the kart cuts inside and the mini-turbo drives it into the wall)
      const slipD = -Math.atan2(k.vS, Math.max(k.vF, 1)) * k.driftDir;
      this.exiting = false;
      if (!wantDrift && slipD > 0.13 && this.exitT < 1.0 && k.driftTime > 0.3) { this.exitT += dt; wantDrift = true; this.exiting = true; }
      if (!wantDrift) { this.driftCool = 1.2; this.exitT = 0; }
    } else if (this.driftDir) wantDrift = true;
    ctrl.drift = wantDrift;

    // ---- steering
    let steer;
    if (k.drifting || (this.driftDir && wantDrift)) {
      const d = k.drifting ? k.driftDir : this.driftDir;
      // feed-forward: pick the drift "mix" that makes the path match the corner, then correct from the lateral error
      const v = Math.max(speed, 5);
      const turnEff = k.stats.turn * (0.38 + 0.62 * Math.min(1, v / 6)) * (1 - 0.4 * Math.min(1.15, v / k.stats.maxSpeed));
      const mixT = clamp(Math.abs(v * kapNow) / (turnEff * CFG.kart.driftYawScale) * 1.05, 0.1, 1.45);
      const latErr = off - q.lateral;
      steer = k.drifting ? d * (mixT - 0.7) / 0.65 + clamp(latErr * 0.2, -0.8, 0.8) : d * 0.9;
      if (this.exiting) steer = -d;
    } else steer = clamp(-err * 2.4, -1, 1);
    ctrl.steer = steer;

    // ---- speed
    let vt = P.speed[i] * Math.sqrt(k.stats.turn / 2.55) * this.skill * (this.diff.corner ?? 1);
    if (k.drifting) vt *= 1.12;
    const cap = k.stats.maxSpeed * this.diff.speed;
    vt = Math.min(vt, cap * 1.08);
    this._rubber(k);
    const over = speed - vt;
    ctrl.throttle = over < 1.0 ? 1 : 0;
    ctrl.brake = over > 3 ? clamp((over - 3) / 8, 0.35, 1) : 0;
    if (k.drifting) { ctrl.brake = 0; ctrl.throttle = 1; }
    if (Math.abs(err) > 1.2 && speed > 8) { ctrl.brake = Math.max(ctrl.brake, 0.5); ctrl.throttle = 0; }

    c.steer = ctrl.steer; c.throttle = ctrl.throttle; c.brake = ctrl.brake; c.drift = ctrl.drift;
    if (k.heldItem && this.decideItem(k, dt)) c.useItem = true;
    if (!k.abilityUsed && this._itemAI()?.decideAbility(dt)) c.ability = true;
    return c;
  }

  _avgCurv(i, from, to) {
    const P = this.track.profile, N = this.track.N, ds = this.track.ds;
    let s = 0, n = 0;
    for (let d = from; d <= to; d += 3) { s += P.curvature[(i + Math.round(d / ds)) % N]; n++; }
    return s / n;
  }

  _avoidance(dt, k, hw) {
    this.avoidTimer -= dt;
    if (this.avoidTimer > 0) return;
    this.avoidTimer = 0.12;
    let target = 0;
    const f = k.forward, r = k.right;
    for (const o of this.race.karts) {
      if (o === k || o.respawnT >= 0) continue;
      const dx = o.pos.x - k.pos.x, dz = o.pos.z - k.pos.z;
      const fwd = dx * f.x + dz * f.z, lat = dx * r.x + dz * r.z;
      if (fwd > -2.5 && fwd < 15 && Math.abs(lat) < 2.8 && Math.abs(o.pos.y - k.pos.y) < 3) {   // (not for karts on the other level of a bridge crossing)
        const dir = lat > 0.3 ? -1 : lat < -0.3 ? 1 : (k.index % 2 ? 1 : -1);
        const room = dir > 0 ? hw - 2 - (k.q.lateral) : hw - 2 + (k.q.lateral);
        target = dir * Math.min(3.2, Math.max(0, room)) * (1 - Math.abs(fwd) / 18);
        if (Math.abs(target) < 0.3) target = -dir * 2;
        break;
      }
    }
    // hazard circles published by track hazards (race.dangers = [{x,z,r}]): steer around them like a slow kart
    if (target === 0 && this.race.dangers) for (const d of this.race.dangers) {
      const dx = d.x - k.pos.x, dz = d.z - k.pos.z;
      const fwd = dx * f.x + dz * f.z, lat = dx * r.x + dz * r.z;
      if (fwd < 30 && fwd > -1 && this._hazardMissed(d, fwd)) continue;
      if (fwd > -1 && fwd < 24 && Math.abs(lat) < d.r + 1.4) {
        const dir = lat > 0.3 ? -1 : lat < -0.3 ? 1 : (k.index % 2 ? 1 : -1);
        const room = dir > 0 ? hw - 2 - (k.q.lateral) : hw - 2 + (k.q.lateral);
        target = dir * Math.min(d.r + 1.5, Math.max(0, room)) * (1 - Math.max(0, fwd) / 28);
        if (Math.abs(target) < 0.3) target = -dir * 1.5;
        break;
      }
    }
    this.avoid += (target - this.avoid) * 0.6;
  }

  /** Per approach, a rival may simply not notice a hazard (so geysers / cannons / penguins now and then catch the AI too). Decided once per hazard visit. */
  _hazardMissed(d, fwd) {
    const key = d.id ?? (Math.round(d.x / 4) * 7919 + Math.round(d.z / 4));
    const seen = this._hz || (this._hz = new Map());
    let e = seen.get(key);
    if (!e || (e.last - fwd > 40 || this.race.time - e.t > 6)) { e = { miss: this.rng() < (this.diff.hazardBlind ?? 0) * (d.blindScale ?? 1), t: this.race.time, last: fwd }; seen.set(key, e); }   // new visit (the hazard is far behind again / long ago)
    e.last = fwd; e.t = this.race.time;
    return e.miss;
  }

  _rubber(k) {
    let mul = 1;
    const race = this.race;
    if (this.rubber && race.humanLeadRef) {
      const gap = (k.racer?.dist ?? 0) - race.humanLeadRef.dist;   // + means AI ahead of the human
      const r = this.diff.rubber;
      mul = 1 - clamp(gap / 120, -1, 1) * r;
    }
    this.speedMul += (mul - this.speedMul) * 0.05;
    k.speedScale = this.diff.speed * this.skill * this.speedMul;
  }
}
