// ItemSystem: item boxes, roulette, held items, projectiles / traps, driver abilities, hit handling and warnings.
//
//   race.items = new ItemSystem(race)  (Race creates it and registers it as an entity: update(dt) per sim step, updateVisual per frame)
//
// Public API
//   sys.giveItem(kart, id, uses?)       put an item straight in the slot (cancels any roulette)      -> bool
//   sys.useItem(kart, { force })        fire the held item (what the useItem button does)           -> bool
//   sys.useAbility(kart, { force, abilityId })  once-per-race driver ability                          -> bool
//   sys.hit(target, { type, duration, factor, force }, source, itemId)   status hit w/ shield/invuln/grace rules -> bool landed
//   sys.threatsFor(kart)                [{ kind:'gull'|'parrot'|'anchor', dist, time }] incoming attacks targeting `kart`
//   sys.describe(kart)                  { item, uses, rolling, ability, abilityUsed, effects:[...] } (debug / tests)
//   sys.rouletteOf(kart)                null | { shown, t, dur }
//   sys.enabled                         false in time-trial (no boxes, no abilities)
// Events on the global bus (all carry { race, kart/target, racer }):
//   'item:pickup' {kart, box}   'item:ready' {kart, item}   'item:use' {kart, item, uses}   'item:hit' {target, source, item, type}
//   'item:block' {target, source, item}   'ability:use' {kart, ability}
import * as THREE from 'three';
import { events } from '../core/events.js';
import { audio } from '../core/audio.js';
import { mulberry32, damp } from '../core/math.js';
import { ITEM_IDS, itemById, rollItem, abilityOfDriver, ABILITIES } from '../data/items.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';
import { canvasTexture, buildBubble, cached } from './models.js';
import { ITEM_MODULES, ABILITY_MODULES } from './registry.js';
import { ItemAI } from './ai.js';

const ROULETTE = 1.2;
const BOX_RESPAWN = 3.5;
const BOX_SHARE = 0.9;      // seconds after a pickup during which other karts at the same box still collect
const BOX_RADIUS = 2.1;
const _c = new THREE.Color(), _m = new THREE.Matrix4(), _q = new THREE.Quaternion(), _p = new THREE.Vector3(), _s = new THREE.Vector3(), _e = new THREE.Euler();

export const HIT_NAMES = {
  chili: 'CHILI', coconut: 'COCONUT', gull: 'SEAGULL', crab: 'CRAB TRAP', slick: 'SUNSCREEN', bubble: 'BUBBLE', jelly: 'JELLYFISH', storm: 'SANDSTORM',
  triple: 'CHILI', anchor: 'ANCHOR', overclock: 'OVERCLOCK', foghorn: 'FOGHORN', big_wave: 'BIG WAVE', ink_cloud: 'INK', magnet: 'MAGNET',
  hot_pie: 'HOT PIE', ghost_run: 'GHOST', parrot: 'PARROT',
};

function crateTexture() {
  return cached('crate:tex', () => canvasTexture(128, 128, (g, w, h) => {
    const grd = g.createLinearGradient(0, 0, w, h); grd.addColorStop(0, '#ffffff'); grd.addColorStop(1, '#d9d9d9');
    g.fillStyle = grd; g.fillRect(0, 0, w, h);
    // beveled frame
    g.lineWidth = 12; g.strokeStyle = 'rgba(0,0,0,0.38)'; g.strokeRect(6, 6, w - 12, h - 12);
    g.lineWidth = 4; g.strokeStyle = 'rgba(255,255,255,0.9)'; g.strokeRect(14, 14, w - 28, h - 28);
    g.font = '900 96px "Trebuchet MS", system-ui, sans-serif'; g.textAlign = 'center'; g.textBaseline = 'middle';
    g.lineJoin = 'round'; g.lineWidth = 14; g.strokeStyle = '#ffffff'; g.strokeText('?', w / 2, h / 2 + 6);
    g.fillStyle = '#17304f'; g.fillText('?', w / 2, h / 2 + 6);
  }));
}
function haloTexture() {
  return cached('crate:halo', () => canvasTexture(64, 64, (g, w, h) => {
    const r = g.createRadialGradient(w / 2, h / 2, 2, w / 2, h / 2, w / 2);
    r.addColorStop(0, 'rgba(255,255,255,0.85)'); r.addColorStop(0.45, 'rgba(255,255,255,0.35)'); r.addColorStop(1, 'rgba(255,255,255,0)');
    g.fillStyle = r; g.fillRect(0, 0, w, h);
  }));
}

export class ItemSystem {
  constructor(race, opts = {}) {
    this.race = race; this.track = race.track; this.fx = race.fx;
    this.mode = String(race.mode || 'race').toLowerCase();
    this.timeTrial = /trial/.test(this.mode);
    this.enabled = !this.timeTrial && race.opts.items !== false;
    this.abilitiesEnabled = !this.timeTrial && race.opts.abilities !== false;
    this.rng = mulberry32((race.opts.seed ?? 1) * 131 + 17);
    this.object3D = new THREE.Group(); this.object3D.name = 'items';
    this.group = this.object3D;
    this.ents = []; this.traps = []; this.t = 0; this.vt = 0;
    this.stat = new Map();
    this.ai = new Map();
    this._unsubs = [];
    this.stats = { pickups: 0, uses: 0, hits: 0, blocks: 0, byItem: {} };
    this.boxes = race.itemBoxes;
    this._buildBoxes();
    for (const k of race.karts) this._initKart(k);
    if (this.timeTrial) for (const r of race.racers) if (r.isPlayer) this.giveItem(r.kart, 'chili', 3, { silent: true });
  }

  // ------------------------------------------------------------------ per-kart state
  S(kart) {
    let s = this.stat.get(kart);
    if (!s) { s = { roulette: null, grace: 0, blind: 0, ink: 0, ghost: 0, magnet: 0, lastItem: null, useCool: 0, heldVis: null, heldId: null, heldT: 0, rollSeq: 0, hits: 0 }; this.stat.set(kart, s); }
    return s;
  }
  _initKart(k) {
    this.S(k);
    k.heldItem = k.heldItem || null; k.ghosted = false;
    k.abilityUsed = false;
    // nicer bubble than Kart's placeholder
    if (!k.shieldMesh) { const b = buildBubble(1.75); b.position.y = 0.8; b.visible = false; k.group.add(b); k.shieldMesh = b; }
    this._unsubs.push(k.events.on('shieldpop', () => this._bubblePop(k)));
  }
  aiFor(kart, driver) {
    let a = this.ai.get(kart);
    if (!a) { a = new ItemAI(this, kart, driver); this.ai.set(kart, a); }
    return a;
  }
  canTake(kart) { const s = this.S(kart); return !kart.heldItem && !s.roulette; }

  // ------------------------------------------------------------------ item boxes
  _buildBoxes() {
    const n = this.boxes.length;
    this.boxAnim = this.boxes.map((b, i) => ({ scale: 1, pop: 0, phase: i * 0.9 }));
    if (!this.enabled || !n) { this.crates = null; for (const b of this.boxes) { b.active = false; b.respawn = 0; } return; }
    const geo = cached('crate:geo', () => new RoundedBoxGeometry(1.85, 1.85, 1.85, 2, 0.25));
    const mat = new THREE.MeshBasicMaterial({ map: crateTexture(), color: 0xffffff });
    this.crates = new THREE.InstancedMesh(geo, mat, n);
    this.crates.frustumCulled = false; this.crates.name = 'item-crates';
    this.crates.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(n * 3).fill(1), 3);
    const hmat = new THREE.MeshBasicMaterial({ map: haloTexture(), transparent: true, depthWrite: false, blending: THREE.AdditiveBlending, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 });
    this.halos = new THREE.InstancedMesh(cached('halo:geo', () => new THREE.CircleGeometry(2.2, 20).rotateX(-Math.PI / 2)), hmat, n);
    this.halos.frustumCulled = false; this.halos.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(n * 3).fill(1), 3);
    this.halos.renderOrder = 4;
    this.object3D.add(this.crates, this.halos);
    this._boxMats = [mat, hmat];
    this._updateBoxVisual(0);
  }

  _updateBoxVisual(dt) {
    if (!this.crates) return;
    const t = this.vt;
    for (let i = 0; i < this.boxes.length; i++) {
      const b = this.boxes[i], a = this.boxAnim[i];
      const target = b.active ? 1 : 0;
      if (b.active) { a.pop = Math.min(1, a.pop + dt / 0.55); const k = a.pop, back = 1 + 2.4 * Math.pow(k - 1, 3) + 1.4 * Math.pow(k - 1, 2); a.scale = Math.max(0, k >= 1 ? 1 : back * k); }
      else { a.pop = 0; a.scale = damp(a.scale, 0, 24, dt); if (a.scale < 0.02) a.scale = 0; }
      const bob = Math.sin(t * 2.4 + a.phase) * 0.14;
      _p.set(b.pos.x, b.pos.y + bob, b.pos.z);
      _e.set(0.35 + Math.sin(t * 1.3 + a.phase) * 0.12, t * 1.7 + a.phase, 0.25, 'YXZ'); _q.setFromEuler(_e);
      const sc = a.scale; _s.set(sc, sc, sc);
      _m.compose(_p, _q, _s); this.crates.setMatrixAt(i, _m);
      _c.setHSL((t * 0.12 + i * 0.083) % 1, 1.0, 0.56); this.crates.setColorAt(i, _c); this.halos.setColorAt(i, _c);
      _p.set(b.pos.x, b.pos.y - 1.12, b.pos.z); _q.identity(); const hs = sc * (1 + 0.08 * Math.sin(t * 3 + a.phase)); _s.set(hs, 1, hs);
      _m.compose(_p, _q, _s); this.halos.setMatrixAt(i, _m);
    }
    this.crates.instanceMatrix.needsUpdate = true; this.halos.instanceMatrix.needsUpdate = true;
    if (this.crates.instanceColor) this.crates.instanceColor.needsUpdate = true;
    if (this.halos.instanceColor) this.halos.instanceColor.needsUpdate = true;
  }

  _boxStep(dt) {
    if (!this.enabled) return;
    const karts = this.race.karts;
    for (let i = 0; i < this.boxes.length; i++) {
      const b = this.boxes[i];
      // a box that was *just* broken can still be collected by karts arriving in the same pack (back markers are not starved)
      const fresh = !b.active && b.respawn > BOX_RESPAWN - BOX_SHARE;
      if (!b.active && !fresh) { b.respawn -= dt; if (b.respawn <= 0) { b.active = true; b.respawn = 0; this.boxAnim[i].pop = 0; } continue; }
      if (!b.active) b.respawn -= dt;
      for (const k of karts) {
        if (k.respawnT >= 0 || k.finished || !this.canTake(k)) continue;
        const dx = k.pos.x - b.pos.x, dz = k.pos.z - b.pos.z;
        if (dx * dx + dz * dz > BOX_RADIUS * BOX_RADIUS || Math.abs(k.pos.y + 0.6 - b.pos.y) > 2.6) continue;
        if (b.active) { b.active = false; b.respawn = BOX_RESPAWN; }
        this._pickup(k, b);
        if (!fresh) break;
      }
    }
  }

  _pickup(kart, box) {
    this.stats.pickups++;
    const S = this.S(kart);
    S.roulette = { t: 0, dur: ROULETTE, shown: ITEM_IDS[(this.rng() * ITEM_IDS.length) | 0], tick: 0, n: 0 };
    // burst
    const cols = [0xff5a4f, 0xffd60a, 0x35d07f, 0x16b8d9, 0xb36bff, 0xff7ad9];
    for (let i = 0; i < 26; i++) {
      const c = cols[i % cols.length], a = Math.random() * Math.PI * 2, u = Math.random() * 2 - 1, r = Math.sqrt(1 - u * u), sp = 3 + Math.random() * 6;
      this.fx.emit({ layer: 'add', x: box.pos.x, y: box.pos.y, z: box.pos.z, vx: Math.cos(a) * r * sp, vy: u * sp + 2, vz: Math.sin(a) * r * sp,
        life: 0.55 + Math.random() * 0.3, size0: 0.45, size1: 0.08, color0: c, color1: c, a0: 1, a1: 0, gravity: 9, drag: 1.2 });
    }
    this.fx.emit({ layer: 'add', x: box.pos.x, y: box.pos.y, z: box.pos.z, life: 0.22, size0: 1.2, size1: 4.5, color0: 0xffffff, color1: 0xfff2a0, a0: 0.9, a1: 0 });
    this.race._sfx(kart, 'item_box', 0.9);
    events.emit('item:pickup', { race: this.race, kart, racer: kart.racer, box });
  }

  // ------------------------------------------------------------------ roulette
  rouletteOf(kart) { const r = this.S(kart).roulette; return r ? { shown: r.shown, t: r.t, dur: r.dur } : null; }

  _rouletteStep(kart, dt) {
    const S = this.S(kart), r = S.roulette; if (!r) return;
    r.t += dt; r.tick += dt;
    const gap = 0.07 + 0.11 * (r.t / r.dur) * (r.t / r.dur);
    if (r.tick >= gap) {
      r.tick = 0; r.n++;
      let id; do { id = ITEM_IDS[(this.rng() * ITEM_IDS.length) | 0]; } while (id === r.shown);
      r.shown = id;
      if (kart === this.race.cameraTarget && kart.isPlayer) audio.sfx('item_roll', { volume: 0.55, rate: 0.9 + 0.5 * (r.t / r.dur) });
    }
    if (r.t >= r.dur) {
      S.roulette = null;
      const id = this.chooseItem(kart);
      this.giveItem(kart, id);
    }
  }

  /** Roulette outcome for this kart right now (position weighted + sensible rerolls). */
  chooseItem(kart) {
    const race = this.race, S = this.S(kart), total = race.racers.length, pos = kart.racer?.position ?? total;
    return rollItem(pos, total, { rivalsAhead: pos - 1, rivalsBehind: total - pos, shielded: kart.shielded, last: S.lastItem }, () => this.rng());
  }

  giveItem(kart, id, uses, { silent = false } = {}) {
    const def = itemById(id); if (!def) return false;
    const S = this.S(kart);
    S.roulette = null;
    kart.heldItem = { id, uses: uses ?? def.uses, max: uses ?? def.uses, since: this.t };
    S.lastItem = id;
    if (!silent) {
      this.race._sfx(kart, 'item_ready', 0.8);
      events.emit('item:ready', { race: this.race, kart, racer: kart.racer, item: id });
    }
    return true;
  }

  // ------------------------------------------------------------------ use
  useItem(kart, { force = false, backward } = {}) {
    const held = kart.heldItem; if (!held) return false;
    const S = this.S(kart);
    if (!force) {
      if (!kart.controllable || this.race.phase === 'countdown' || S.useCool > 0) return false;
    }
    const mod = ITEM_MODULES[held.id];
    if (!mod) { kart.heldItem = null; return false; }
    const c = kart.control;
    // fire backwards: AI sets control.fireBack; humans hold brake (without throttle) while pressing the item button
    const ctx = { held, backward: backward ?? (kart.racer?.controller && c.fireBack !== undefined ? !!c.fireBack : (c.brake > 0.5 && c.throttle < 0.5)) };
    if (mod.use(this, kart, ctx) === false) return false;
    held.uses--; S.useCool = held.id === 'triple' ? 0.35 : 0.15;
    const left = Math.max(0, held.uses);
    if (held.uses <= 0) { kart.heldItem = null; S.lastItem = held.id; }
    this.stats.uses++; this.stats.byItem[held.id] = (this.stats.byItem[held.id] || 0) + 1;
    events.emit('item:use', { race: this.race, kart, racer: kart.racer, item: held.id, uses: left });
    return true;
  }

  useAbility(kart, { force = false, abilityId } = {}) {
    if (!force && (!this.abilitiesEnabled || kart.abilityUsed || this.race.phase === 'countdown' || !kart.controllable)) return false;
    const def = abilityId ? ABILITIES[abilityId] : abilityOfDriver(kart.driverDef);
    const mod = def && ABILITY_MODULES[def.id]; if (!mod) return false;
    if (mod.use(this, kart) === false) return false;
    kart.abilityUsed = true;
    this.stats.abilities = (this.stats.abilities || 0) + 1;
    events.emit('ability:use', { race: this.race, kart, racer: kart.racer, ability: def.id });
    return true;
  }
  abilityOf(kart) { return abilityOfDriver(kart.driverDef); }

  // ------------------------------------------------------------------ hits
  /**
   * Apply a status hit. spec: { type:'spin'|'stun'|'slow'|'slide', duration, factor, grace }.
   * Returns true if it landed. Respects shield / invulnerable / ghost, and grants a short grace so nobody is chain-stunned.
   */
  hit(target, spec, source = null, item = null) {
    const S = this.S(target), info = { race: this.race, target, kart: target, racer: target.racer, source, item };
    if (target.ghosted || target.intangible) return false;
    if (target.respawnT >= 0 || target.invulnerable) return false;
    if (S.grace > 0 && spec.type !== 'slow') return false;
    const wasShield = target.shielded;
    const landed = target.hit({ type: spec.type, duration: spec.duration, factor: spec.factor, source: source?.name });
    if (!landed) {
      if (wasShield) { this.stats.blocks++; events.emit('item:block', info); }
      return false;
    }
    if (spec.type !== 'slow') S.grace = (spec.duration || 1.2) + (spec.grace ?? 1.0);
    S.hits++;
    this.stats.hits++;
    if (target === this.race.cameraTarget) this.race.camera.shake(spec.type === 'slow' ? 0.15 : 0.45);
    events.emit('item:hit', { ...info, type: spec.type });
    return true;
  }

  // ------------------------------------------------------------------ entities
  add(e) {
    this.ents.push(e);
    if (e.object3D) this.object3D.add(e.object3D);
    if (e.isTrap) this.traps.push(e);
    return e;
  }
  _remove(e) {
    if (e.object3D) this.object3D.remove(e.object3D);
    e.dispose?.(this);
    if (e.isTrap) { const i = this.traps.indexOf(e); if (i >= 0) this.traps.splice(i, 1); }
  }
  later(delay, fn) { return this.add({ t: delay, update(dt, sys) { this.t -= dt; if (this.t <= 0) { fn(sys); return false; } return true; } }); }

  threatsFor(kart) {
    const out = [];
    for (const e of this.ents) if (e.threat && e.target === kart && !e.done) out.push({ kind: e.kind, dist: e.distTo ? e.distTo() : 0, time: e.eta ? e.eta() : 0, entity: e });
    return out;
  }

  // ------------------------------------------------------------------ spatial helpers (AI + abilities)
  /** Rivals relative to `kart`: [{ kart, ds (+ = ahead along track), lat (+ = to kart's right... in lateral metres diff), d (3D distance) }] */
  rivals(kart, maxD = Infinity) {
    const out = [], tr = this.track;
    for (const o of this.race.karts) {
      if (o === kart || o.respawnT >= 0) continue;
      const ds = tr.deltaS(o.q.s, kart.q.s);
      const dx = o.pos.x - kart.pos.x, dz = o.pos.z - kart.pos.z, d = Math.hypot(dx, dz);
      if (d > maxD && Math.abs(ds) > maxD) continue;
      out.push({ kart: o, ds, lat: o.q.lateral - kart.q.lateral, d });
    }
    return out;
  }
  /** Racers (karts) ahead in race order. */
  ahead(kart) { const p = kart.racer?.position ?? 99; return this.race.racers.filter(r => r.position < p).map(r => r.kart); }
  leader() { return this.race.order?.[0]?.kart ?? this.race.karts[0]; }
  /** Kart directly in front in race order (null if leading). */
  kartAhead(kart) { const p = kart.racer?.position ?? 1; return this.race.racers.find(r => r.position === p - 1)?.kart || null; }
  kartBehind(kart) { const p = kart.racer?.position ?? 1; return this.race.racers.find(r => r.position === p + 1)?.kart || null; }
  isLeading(kart) { return (kart.racer?.position ?? 1) === 1; }

  /** Surface point (x,z) -> y using track query (reuses `q`). */
  surfaceAt(x, z, y, q, hint = -1) {
    _p.set(x, y, z); this.track.query(_p, hint, q); return q;
  }

  // ------------------------------------------------------------------ effects shared by modules
  _bubblePop(k) {
    const p = k.visPos;
    for (let i = 0; i < 24; i++) {
      const a = Math.random() * Math.PI * 2, u = Math.random() * 2 - 1, r = Math.sqrt(1 - u * u), sp = 3 + Math.random() * 4;
      this.fx.emit({ layer: 'add', x: p.x + Math.cos(a) * r * 1.4, y: p.y + 0.9 + u * 1.2, z: p.z + Math.sin(a) * r * 1.4, vx: Math.cos(a) * r * sp, vy: u * sp * 0.6 + 1, vz: Math.sin(a) * r * sp,
        life: 0.5, size0: 0.4, size1: 0.1, color0: 0xdff8ff, color1: 0x7fe3ff, a0: 0.95, a1: 0, drag: 2 });
    }
  }

  // ------------------------------------------------------------------ simulation step (entity contract)
  update(dt, race) {
    this.t += dt;
    const racing = race.phase !== 'countdown';
    for (const k of race.karts) {
      const S = this.S(k);
      if (S.grace > 0) S.grace -= dt;
      if (S.useCool > 0) S.useCool -= dt;
      if (S.blind > 0) S.blind -= dt;
      if (S.ink > 0) S.ink -= dt;
      if (S.ghost > 0) { S.ghost -= dt; if (S.ghost <= 0) { k.ghosted = false; k.intangible = false; } }
      if (racing) {
        if (S.roulette) this._rouletteStep(k, dt);
        if (k.pressed.useItem) this.useItem(k);
        if (k.pressed.ability) this.useAbility(k);
      }
    }
    if (racing) this._boxStep(dt);
    for (let i = this.ents.length - 1; i >= 0; i--) {
      const e = this.ents[i];
      if (e.update(dt, this) === false) { this.ents.splice(i, 1); this._remove(e); }
    }
  }

  // ------------------------------------------------------------------ per-frame visuals (entity contract)
  updateVisual(alpha, dt, race) {
    this.vt += dt;
    this._updateBoxVisual(dt);
    // sparkles around boxes near the camera
    if (this.crates && race.cameraTarget && Math.random() < 0.5) {
      const ct = race.cameraTarget.visPos;
      const b = this.boxes[(Math.random() * this.boxes.length) | 0];
      if (b.active && (b.pos.x - ct.x) ** 2 + (b.pos.z - ct.z) ** 2 < 70 * 70) {
        const a = Math.random() * 6.28, r = 0.9 + Math.random() * 0.5;
        this.fx.emit({ layer: 'add', x: b.pos.x + Math.cos(a) * r, y: b.pos.y + (Math.random() - 0.3) * 1.2, z: b.pos.z + Math.sin(a) * r, vy: 0.8, life: 0.7, size0: 0.28, size1: 0.02, color0: 0xffffff, color1: 0xfff2a0, a0: 1, a1: 0 });
      }
    }
    for (const e of this.ents) e.visual?.(alpha, dt, this);
    for (const k of race.karts) { this._heldVisual(k, dt); this._statusVisual(k, dt); }
  }

  /** Per-kart status visuals: bubble glints, anchor squash. */
  _statusVisual(kart, dt) {
    const S = this.S(kart), body = kart.model?.body;
    if (kart.shieldTime > 0 && Math.random() < 0.55) {
      const a = Math.random() * 6.28, u = Math.random() * 1.6 - 0.4, r = Math.sqrt(Math.max(0, 1 - u * u)) * 1.75, p = kart.visPos;
      this.fx.emit({ layer: 'add', x: p.x + Math.cos(a) * r, y: p.y + 0.8 + u * 1.75, z: p.z + Math.sin(a) * r, life: 0.45, size0: 0.32, size1: 0.02, color0: 0xffffff, color1: 0x9be9ff, a0: 1, a1: 0 });
    }
    if (body) {
      if (S.squash > 0) { S.squash -= dt; const k = Math.max(0, S.squash / 1.3); body.scale.y = 1 - 0.55 * Math.min(1, k * 3, (1 - k) * 8 + 0.0); }
      else if (body.scale.y !== 1) body.scale.y = 1;
    }
  }

  _heldVisual(kart, dt) {
    const S = this.S(kart), id = kart.heldItem?.id || null;
    if (id !== S.heldId) {
      if (S.heldVis) { kart.group.remove(S.heldVis); S.heldVis = null; }
      S.heldId = id;
      const mod = id && ITEM_MODULES[id];
      if (mod?.held) { const g = mod.held(); g.scale.multiplyScalar(0.42); S.heldVis = new THREE.Group(); S.heldVis.add(g); kart.group.add(S.heldVis); }
    }
    if (S.heldVis) {
      S.heldT += dt;
      S.heldVis.position.set(0, 1.0 + Math.sin(S.heldT * 4) * 0.05, -1.7);
      S.heldVis.rotation.y = S.heldT * 1.8;
    }
  }

  // ------------------------------------------------------------------ debug / state
  describe(kart) {
    const S = this.S(kart), fx = [];
    if (kart.boosting) fx.push('boost');
    if (kart.shielded) fx.push('shield');
    if (kart.spinning) fx.push('spin');
    if (kart.stunned) fx.push('stun');
    if (kart.slowTime > 0) fx.push('slow');
    if (kart.slideTime > 0) fx.push('slide');
    if (kart.invulnTime > 0) fx.push('invuln');
    if (kart.ghosted) fx.push('ghost');
    if (S.blind > 0) fx.push('blind');
    if (S.ink > 0) fx.push('ink');
    if (S.grace > 0) fx.push('grace');
    if (S.roulette) fx.push('rolling');
    const def = this.abilityOf(kart);
    return { item: kart.heldItem?.id ?? null, uses: kart.heldItem?.uses ?? 0, rolling: !!S.roulette, ability: def?.id ?? null, abilityUsed: !!kart.abilityUsed, effects: fx, hits: S.hits };
  }
  summary() {
    return { ...this.stats, entities: this.ents.length, traps: this.traps.length, boxesActive: this.boxes.filter(b => b.active).length, boxes: this.boxes.length };
  }

  debugGive(id, index) { const r = index == null ? this.race.player : this.race.racers[index]; return r ? this.giveItem(r.kart, id) : false; }
  debugUse(index) { const r = index == null ? this.race.player : this.race.racers[index]; return r ? this.useItem(r.kart, { force: true }) : false; }
  debugAbility(index, abilityId) { const r = index == null ? this.race.player : this.race.racers[index]; return r ? this.useAbility(r.kart, { force: true, abilityId }) : false; }

  dispose() {
    for (const u of this._unsubs) u();
    for (const e of this.ents) { if (e.object3D) this.object3D.remove(e.object3D); e.dispose?.(this); }
    this.ents.length = 0; this.traps.length = 0;
    for (const [k, S] of this.stat) { if (S.heldVis) k.group.remove(S.heldVis); }
    if (this.crates) { this.crates.dispose(); this.halos.dispose(); }
    for (const m of this._boxMats || []) m.dispose();
    this.object3D.removeFromParent();
  }
}
