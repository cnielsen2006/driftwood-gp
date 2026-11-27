// ItemAI: item / ability decisions and item-aware steering for AIDriver-controlled karts (rivals and the player's autopilot).
//
//   const ai = sys.aiFor(kart, aiDriver)
//   ai.decideItem(dt)     -> bool   fire the held item this step (may also hold brake to fire backwards)
//   ai.decideAbility(dt)  -> bool   fire the driver's ability this step
//   ai.steerHint(dt)      -> null | { lat, w }   lateral target (metres from the centreline) and blend weight 0..1
// Difficulty scales reaction delay (CFG.ai[*].itemDelay), aggression (how readily it fires) and awareness (how often it
// notices boxes / traps): hard mostly does, easy rarely does.
import { CFG } from '../config.js';
import { clamp, mulberry32 } from '../core/math.js';
import { itemById, abilityOfDriver } from '../data/items.js';

const LEVELS = {
  easy:   { aggr: 0.45, aware: 0.12, aim: 3.0 },
  normal: { aggr: 0.75, aware: 0.55, aim: 2.5 },
  hard:   { aggr: 1.0, aware: 0.92, aim: 2.1 },
};

export class ItemAI {
  constructor(sys, kart, driver) {
    this.sys = sys; this.kart = kart; this.driver = driver;
    const name = Object.keys(CFG.ai).find(k => CFG.ai[k] === driver?.diff) || 'normal';
    this.name = name; this.L = LEVELS[name] || LEVELS.normal;
    this.rng = mulberry32(kart.index * 7907 + 31);
    this.heldFor = 0; this.lastHeld = null; this.delay = 1; this.cool = 0; this.think = 0; this.scanT = 0; this.rv = [];
    this.abilityThink = 1; this.seen = new WeakMap(); this.rowSeen = new Map(); this.hintLat = 0; this.hintW = 0; this.hintT = 0;
    this.noise = this.rng() * 6;
  }

  _delay() { const [a, b] = driverDelay(this.driver); return a + this.rng() * (b - a); }

  _scan(dt) {
    this.scanT -= dt;
    if (this.scanT > 0) return;
    this.scanT = 0.15;
    this.rv = this.sys.rivals(this.kart, 140);
  }

  /** Mean absolute curvature over the next ~35 m: < 0.02 counts as a straight. */
  _curve() {
    const tr = this.sys.track, P = tr.profile, N = tr.N, ds = tr.ds, i = this.kart.q.index;
    let m = 0;
    for (let d = 4; d <= 36; d += 4) m = Math.max(m, Math.abs(P.curvature[(i + Math.round(d / ds)) % N]));
    return m;
  }
  _straight() { return this._curve() < 0.02 && this.kart.grounded && !this.kart.drifting; }

  _progress() {
    const r = this.kart.racer, race = this.sys.race;
    return clamp((r?.dist ?? 0) / Math.max(1, race.laps * this.sys.track.length), 0, 1);
  }

  // ------------------------------------------------------------------ items
  decideItem(dt) {
    const k = this.kart, held = k.heldItem;
    if (!held) { this.heldFor = 0; this.lastHeld = null; return false; }
    if (held !== this.lastHeld) { this.lastHeld = held; this.heldFor = 0; this.delay = this._delay(); this.cool = 0; this.think = 0; }
    this.heldFor += dt; this.cool -= dt; this.think -= dt;
    if (this.heldFor < this.delay || this.cool > 0 || this.think > 0) return false;
    if (!k.controllable || this.sys.race.phase === 'countdown') return false;
    this.think = 0.18;
    this._scan(0.2);
    if (!this._want(held)) return false;
    if (this.rng() > 0.35 + 0.65 * this.L.aggr) return false;        // hesitation: easy AI often lets a good moment slip
    this.cool = held.id === 'triple' ? 1.5 : 0.5;
    return true;
  }

  _want(held) {
    const k = this.kart, sys = this.sys, def = itemById(held.id), id = held.id;
    const t = this.heldFor, lead = sys.isLeading(k);
    const late = t > def.ai.holdMax * (1.35 - 0.45 * this.L.aggr);
    const rv = this.rv, aim = this.L.aim;
    const ahead = rv.filter(r => r.ds > 3 && r.ds < 140), behind = rv.filter(r => r.ds < -3 && r.ds > -140);
    switch (id) {
      case 'chili': case 'triple': {
        if (k.boosting && k.boostTime > 0.4) return false;
        if (id === 'triple' && held.uses < held.max && !this._straight() && !late) return false;
        return this._straight() || (late && k.grounded);
      }
      case 'coconut': {
        const fwd = ahead.find(r => r.ds > 6 && r.ds < 55 && Math.abs(r.lat) < aim);
        if (fwd && this._curve() < 0.03) { k.control.fireBack = false; return true; }
        const back = behind.find(r => -r.ds > 5 && -r.ds < 32 && Math.abs(r.lat) < aim - 0.4);
        if (back && this.L.aggr > 0.7 && this._curve() < 0.03) { k.control.fireBack = true; return true; }
        k.control.fireBack = false;
        return late && ahead.some(r => r.ds < 70);
      }
      case 'gull': return !!sys.kartAhead(k) && (ahead.length > 0 || late);
      case 'crab': case 'slick': {
        const close = behind.find(r => -r.ds > 3 && -r.ds < 30 && Math.abs(r.lat) < 8);
        if (close) return true;
        return !lead && late;
      }
      case 'bubble': {
        const threats = sys.threatsFor(k);
        if (threats.length && threats.some(th => th.kind === 'anchor' ? th.time < 1.4 : th.dist < 70)) return true;
        if (sys.traps.some(tp => tp.owner !== k && Math.abs(sys.track.deltaS(tp.s, k.q.s)) < 12 && Math.abs(tp.lat - k.q.lateral) < 3.5) && this.L.aware > 0.4) return true;
        if (lead && t > 4 && behind.some(r => -r.ds < 18) && this.L.aggr > 0.7) return true;       // leaders: pre-empt a chaser
        return late;
      }
      case 'jelly': {
        const near = rv.filter(r => r.d < 14).length;
        return near >= (this.L.aggr > 0.9 ? 1 : 2) || (late && near >= 1);
      }
      case 'storm': return ahead.length >= 2 || (ahead.length >= 1 && late) || (this.L.aggr > 0.9 && ahead.length >= 1 && t > 3);
      case 'anchor': return !lead;
      default: return true;
    }
  }

  // ------------------------------------------------------------------ abilities
  decideAbility(dt) {
    const k = this.kart, sys = this.sys;
    if (k.abilityUsed || !sys.abilitiesEnabled || !k.controllable || sys.race.phase !== 'racing' || sys.race.time < 5) return false;
    this.abilityThink -= dt;
    if (this.abilityThink > 0) return false;
    this.abilityThink = 0.4;
    const def = abilityOfDriver(k.driverDef); if (!def) return false;
    this._scan(0.2);
    const rv = this.rv, lead = sys.isLeading(k), prog = this._progress();
    const late = prog > 0.5 + (1 - this.L.aggr) * 0.3;
    const ahead = rv.filter(r => r.ds > 3 && r.ds < 140), near = rv.filter(r => r.d < 20);
    let ok = false;
    switch (def.id) {
      case 'overclock': ok = this._straight() && (!lead || late) && (prog > 0.12 || !lead); break;
      case 'foghorn': ok = near.length >= (this.L.aggr > 0.9 ? 1 : 2) || (late && near.length >= 1); break;
      case 'big_wave': ok = ahead.some(r => r.ds > 6 && r.ds < 80) && this._curve() < 0.03 && (ahead.length >= 2 || late); break;
      case 'ink_cloud': ok = ahead.length >= 2 || (late && ahead.length >= 1); break;
      case 'magnet': ok = rv.some(r => r.d < 42 && r.kart.heldItem) || (late && prog > 0.8); break;
      case 'hot_pie': ok = ahead.some(r => r.ds > 6 && r.ds < 55 && Math.abs(r.lat) < 4) && this._curve() < 0.03; break;
      case 'ghost_run': {
        const th = sys.threatsFor(k);
        ok = th.some(x => x.kind !== 'anchor' || x.time < 1.3) || (late && near.length >= 2) || (prog > 0.85 && !lead);
        break;
      }
      case 'parrot': ok = !lead && late; break;
      default: ok = false;
    }
    if (!ok && prog > 0.9) ok = true;                                // use it or lose it on the final stretch
    if (!ok) return false;
    return this.rng() < 0.4 + 0.6 * this.L.aggr;
  }

  // ------------------------------------------------------------------ steering hints
  /** Lateral target (+ weight) to chase item boxes when empty-handed, dodge visible traps, and wobble when blinded. */
  steerHint(dt) {
    const k = this.kart, sys = this.sys, tr = sys.track, S = sys.S(k), q = k.q;
    this.noise += dt;
    let lat = null, w = 0;
    // traps ahead
    let best = null, bd = 1e9;
    for (const tp of sys.traps) {
      if (tp.state !== 'live') continue;
      const ds = tr.deltaS(tp.s, q.s);
      if (ds < 1.5 || ds > 34) continue;
      let seen = this.seen.get(tp);
      if (seen === undefined) { seen = this.rng() < this.L.aware; this.seen.set(tp, seen); }
      if (!seen || tp.owner === k && tp.t < 2) continue;
      const need = tp.radius + 2.0;
      if (Math.abs(tp.lat - q.lateral) > need + 1.2) continue;
      if (ds < bd) { bd = ds; best = tp; }
    }
    if (best) {
      const room = q.halfWidth - 2.2, side = (q.lateral >= best.lat ? 1 : -1);
      let want = best.lat + side * (best.radius + 2.2);
      if (Math.abs(want) > room) want = best.lat - side * (best.radius + 2.2);
      lat = clamp(want, -room, room); w = 1;
    } else if (S.roulette == null && !k.heldItem && this.L.aware > 0.1) {
      // item boxes ahead
      let pick = null, pd = 1e9;
      for (let i = 0; i < sys.boxes.length; i++) {
        const b = sys.boxes[i]; if (!b.active) continue;
        const ds = tr.deltaS(b.s, q.s);
        if (ds < 5 || ds > 55) continue;
        let want = this.rowSeen.get(b.row);
        if (want === undefined || (want.pass !== Math.floor((k.racer?.dist ?? 0) / tr.length))) { want = { go: this.rng() < this.L.aware, pass: Math.floor((k.racer?.dist ?? 0) / tr.length) }; this.rowSeen.set(b.row, want); }
        if (!want.go) continue;
        const cost = Math.abs(b.lat - q.lateral) * 2.2 + ds * 0.25;
        if (cost < pd) { pd = cost; pick = b; }
      }
      if (pick && Math.abs(pick.lat - q.lateral) < 8) { lat = pick.lat; w = 0.9; }
    }
    // blinded (sandstorm / ink): weave randomly
    if (S.blind > 0 || S.ink > 0) {
      const wob = Math.sin(this.noise * 2.7) * 3.2 + Math.sin(this.noise * 5.1) * 1.5;
      if (lat == null) { lat = q.lateral + wob; w = 0.55; } else lat += wob * 0.3;
    }
    if (lat == null) return null;
    return { lat, w };
  }
}

function driverDelay(driver) {
  const d = driver?.diff?.itemDelay;
  return d && d.length === 2 ? d : [1.5, 4];
}
