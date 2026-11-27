// Race: owns the THREE.Scene, track + environment, karts, AI, camera, particles; runs the fixed-step simulation.
//
//   const race = Race.create({ track:'coconut_cove'|def|Track, racers?:[...], laps, difficulty, mode, autopilot, input, quality });
//   each frame:  race.update(dt);  race.render(renderer);       (update runs 0..N fixed 60 Hz steps internally)
//   race.resize(w, h);   race.dispose();   // dispose is leak-free: a new race can be created straight after
//
// racers spec: [{ name, kartId, driverId, isPlayer, upgrades:{speed,accel,handling}, ai:{ difficulty, skill } }]  (omit => default 8)
// Phases: 'countdown' -> 'racing' -> 'finished' (player done; `race.results` appears when everyone finished or after a timeout).
// Extension points for other systems:
//   race.addEntity(e)   e = { update(dt, race)?, updateVisual?(alpha, dt, race), object3D?, dispose?() }  (object3D is added to the scene)
//   race.karts / race.racers / race.player (racer) / race.itemBoxes (data rows from the track) / race.track / race.scene / race.fx
//   events (global bus, see core/events.js): countdown go lap finish position coin bump wall boostpad boost jump land drift miniturbo
//   spinout respawn startboost wrongway results
import * as THREE from 'three';
import { CFG } from '../config.js';
import { clamp, lerp, mulberry32 } from '../core/math.js';
import { events } from '../core/events.js';
import { audio } from '../core/audio.js';
import { Track } from '../track/Track.js';
import { getTrackDef } from '../data/tracks/index.js';
import { getTheme } from '../track/themes/index.js';
import { buildEnvironment } from '../track/scenery.js';
import { disposeTree } from '../track/geo.js';
import { Kart } from '../kart/Kart.js';
import { ChaseCamera } from '../kart/ChaseCamera.js';
import { AIDriver } from '../ai/AIDriver.js';
import { spawnHazards } from '../track/hazards.js';
import { ParticleSystem } from '../fx/particles.js';
import { ItemSystem } from '../items/ItemSystem.js';
import { KARTS, kartById } from '../data/karts.js';
import { DRIVERS, driverById } from '../data/drivers.js';

const SIM = CFG.sim.dt;
const R = CFG.race;

const shortName = (n) => { const p = n.split(' '); return /^(Dr.|Captain)$/.test(p[0]) && p[1] ? p[1] : p[0]; };

/** Default 8-racer field: the player plus 7 AI from the roster. */
export function buildRoster({ playerKartId = 'dune_hopper', playerDriverId = 'pepper', upgrades = {}, count = R.racers, difficulty = 'normal', seed = 1 } = {}) {
  const rng = mulberry32(seed);
  const racers = [{ isPlayer: true, name: shortName(driverById(playerDriverId).name), kartId: playerKartId, driverId: playerDriverId, upgrades }];
  const others = DRIVERS.filter(d => d.id !== playerDriverId);
  const kartPool = KARTS.map(k => k.id);
  for (let i = 0; i < count - 1; i++) {
    const d = others[i % others.length];
    racers.push({ isPlayer: false, name: shortName(d.name), kartId: kartPool[(i + 1) % kartPool.length], driverId: d.id, upgrades: {}, ai: { difficulty } });
  }
  return racers;
}

export class Race {
  static create(opts) { return new Race(opts); }

  constructor(opts = {}) {
    this.opts = opts;
    this.disposed = false;
    this.mode = opts.mode || 'race';
    this.difficulty = opts.difficulty || 'normal';
    this.laps = opts.laps || null;
    this.input = opts.input || null;
    this.quality = { shadows: true, shadowSize: 2048, particles: true, ...(opts.quality || {}) };
    this.phase = 'countdown';
    this.time = 0; this.cdRemaining = R.countdown; this._lastCount = 4;
    this.acc = 0; this.alpha = 1; this.frame = 0; this.simSteps = 0;
    this.results = null; this.finishTimer = 0; this.finishCount = 0;
    this.entities = new Set(); this._unsubs = [];
    this.bumpCool = new Map();
    this.engines = new Map(); this.loops = null;
    this.humanLeadRef = null;

    // ---- track + scene
    if (opts.track instanceof Track) { this.track = opts.track; this._ownTrack = false; }
    else { const def = typeof opts.track === 'string' || !opts.track ? getTrackDef(opts.track) : opts.track; this.track = new Track(def); this._ownTrack = true; }
    const track = this.track;
    this.laps = this.laps || track.laps || R.laps;
    this.theme = getTheme(track.themeId);
    this.scene = new THREE.Scene();
    this.env = buildEnvironment(track, this.theme, { shadows: this.quality.shadows, shadowSize: this.quality.shadowSize });
    this.scene.add(this.env.group);
    this.env.mount(this.scene);
    this.fx = new ParticleSystem({ max: 1600 });
    this.applyQuality();
    this.scene.add(this.fx.object);
    this.camera = new ChaseCamera(opts.aspect || 16 / 9);

    // ---- features exposed as data (items agent builds on these)
    this.itemBoxes = track.itemBoxes.map(b => ({ ...b, pos: b.pos.clone(), active: true, respawn: 0 }));
    this.hazards = track.hazards;
    this._buildCoins();

    // ---- racers
    const specs = opts.racers && opts.racers.length ? opts.racers : buildRoster({ difficulty: this.difficulty });
    this.racers = []; this.karts = [];
    this._createRacers(specs);
    this.player = this.racers.find(r => r.isPlayer) || null;
    this.items = new ItemSystem(this);                    // boxes, roulette, items, driver abilities (src/items/ItemSystem.js)
    this.addEntity(this.items);
    spawnHazards(this);                                  // timed / moving track hazards (lava bursts, penguins...): see track/hazards.js
    this.humanLeadRef = this.player;
    if (this.player) { this.camera.snap(this.player.kart); this.cameraTarget = this.player.kart; }
    else { this.cameraTarget = this.karts[0]; this.camera.snap(this.karts[0]); }
    if (opts.autopilot) this.setAutopilot(true);
    this._updatePositions(true);
    this._wireAudio();
    events.emit('race:create', { race: this });
  }

  // ------------------------------------------------------------------ setup
  _createRacers(specs) {
    const track = this.track, n = specs.length;
    // grid order: AI shuffled, player placed at the configured slot
    const rng = mulberry32((this.opts.seed ?? 1) * 31 + 7);
    const ai = specs.filter(s => !s.isPlayer), human = specs.filter(s => s.isPlayer);
    for (let i = ai.length - 1; i > 0; i--) { const j = Math.floor(rng() * (i + 1)); [ai[i], ai[j]] = [ai[j], ai[i]]; }
    const order = [...ai];
    human.forEach(h => order.splice(Math.min(R.playerGridSlot, order.length), 0, h));
    order.forEach((spec, slot) => {
      const kartDef = kartById(spec.kartId), driverDef = driverById(spec.driverId);
      const kart = new Kart({ kartDef, driverDef, upgrades: spec.upgrades || {}, name: spec.name || driverDef.name, isPlayer: !!spec.isPlayer, index: slot });
      const row = Math.floor(slot / 2), col = slot % 2;
      const s = -(6 + row * 6.2);
      const fr = track.frameAt(s);
      const lat = (col ? 1 : -1) * fr.hw * 0.34;
      const pl = track.placement(s, lat, 0.05);
      kart.place(track, pl.pos, pl.heading);
      const racer = {
        id: slot, index: slot, name: kart.name, isPlayer: !!spec.isPlayer, kart, kartDef, driverDef, spec,
        controller: null, position: slot + 1, gridSlot: slot,
        dist: s, sPrev: track.wrapS(s), lapsDone: 0, cpIndex: 1, lap: 1,
        finished: false, finishTime: null, finishOrder: 0, lapTimes: [], lapStart: 0, bestLap: null, coins: 0, points: 0,
        wrongWay: false, wrongT: 0,
      };
      kart.racer = racer;
      if (!spec.isPlayer) racer.controller = new AIDriver(kart, this, { difficulty: spec.ai?.difficulty || this.difficulty, skill: spec.ai?.skill, seed: slot * 977 + 5 });
      this.scene.add(kart.group);
      this.racers.push(racer); this.karts.push(kart);
      this._hookKart(racer);
    });
  }

  _buildCoins() {
    const coins = this.track.coins;
    this.coinState = new Uint8Array(coins.length).fill(1);
    this.coinsLeft = coins.length;
    if (!coins.length) { this.coinMesh = null; return; }
    const g = new THREE.CylinderGeometry(0.62, 0.62, 0.14, 16); g.rotateX(Math.PI / 2);
    const rim = new THREE.CylinderGeometry(0.5, 0.5, 0.18, 16); rim.rotateX(Math.PI / 2);
    const mat = new THREE.MeshLambertMaterial({ color: 0xffc72c, emissive: 0x7a4a00 });
    this.coinMesh = new THREE.InstancedMesh(g, mat, coins.length);
    this.coinMesh.frustumCulled = false; this.coinMesh.name = 'coins';
    this.scene.add(this.coinMesh);
    this._coinM = new THREE.Matrix4(); this._coinQ = new THREE.Quaternion(); this._coinP = new THREE.Vector3(); this._coinS = new THREE.Vector3(1, 1, 1);
    rim.dispose();
    this._updateCoins(0);
  }

  _updateCoins(t) {
    if (!this.coinMesh) return;
    const coins = this.track.coins, cam = this.camera.camera.position;
    for (let i = 0; i < coins.length; i++) {
      const c = coins[i];
      if (!this.coinState[i]) { this._coinS.setScalar(0); }
      else {
        const pop = clamp(1, 0, 1);
        this._coinS.setScalar(pop);
      }
      this._coinQ.setFromAxisAngle(THREE.Object3D.DEFAULT_UP, t * 3.2 + i * 0.7);
      this._coinP.copy(c.pos); this._coinP.y += Math.sin(t * 2.4 + i) * 0.08;
      this._coinM.compose(this._coinP, this._coinQ, this._coinS);
      this.coinMesh.setMatrixAt(i, this._coinM);
    }
    this.coinMesh.instanceMatrix.needsUpdate = true;
  }

  _hookKart(racer) {
    const k = racer.kart, ev = k.events;
    const fwd = (name, extra) => ev.on(name, (d) => events.emit(name, { race: this, racer, kart: k, ...d, ...(extra || {}) }));
    for (const n of ['boost', 'boostpad', 'jump', 'land', 'drift', 'miniturbo', 'spinout', 'respawn', 'startboost', 'wall', 'stun', 'slow', 'shieldpop', 'hit']) fwd(n);
    const cam = () => this.cameraTarget === k;
    this._unsubs.push(
      ev.on('wall', (d) => { if (cam()) { this.camera.shake(Math.min(0.5, d.strength * 0.03)); } this._sfx(k, 'wall_hit', clamp(d.strength / 12, 0.3, 1)); this._sparksAt(k, d.strength); }),
      ev.on('land', (d) => { if (cam()) this.camera.shake(Math.min(0.35, d.impact * 0.02)); this._sfx(k, 'land', clamp(d.impact / 14, 0.3, 1)); this._landDust(k, d.impact); }),
      ev.on('jump', () => this._sfx(k, 'jump', 0.8)),
      ev.on('boost', (d) => { if (d.source === 'miniturbo' || d.source === 'pad' || d.source === 'start') return; this._sfx(k, 'boost', 0.9); }),
      ev.on('boostpad', () => this._sfx(k, 'boost_pad', 1)),
      ev.on('miniturbo', () => this._sfx(k, 'mini_turbo', 1)),
      ev.on('startboost', () => this._sfx(k, 'boost', 1)),
      ev.on('spinout', () => { this._sfx(k, 'spinout', 1); if (cam()) this.camera.shake(0.4); }),
      ev.on('shieldpop', () => this._sfx(k, 'shield_pop', 1)),
      ev.on('respawn', () => { if (racer.isPlayer) this._sfx(k, 'splash', 0.6); }),
    );
  }

  _wireAudio() {
    try {
      this.loops = {};
      if (this.player) {
        const names = ['skid', 'offroad', 'boost_flame', 'wind'];
        for (const n of names) this.loops[n] = audio.createLoop(n);
      }
    } catch (e) { this.loops = null; }
  }

  _sfx(kart, name, volume = 1) {
    const ref = this.cameraTarget;
    if (!ref) return;
    let vol = volume, pan = 0;
    if (kart !== ref) {
      const dx = kart.pos.x - ref.pos.x, dz = kart.pos.z - ref.pos.z, d = Math.hypot(dx, dz);
      if (d > 55) return;
      vol *= clamp(1 - d / 55, 0, 1) * 0.7;
      const r = ref.right; pan = clamp((dx * r.x + dz * r.z) / 30, -1, 1);
    }
    audio.sfx(name, { volume: vol, pan });
  }

  _sparksAt(k, strength) {
    const f = k.forward, r = k.right, side = k.q.lateral > 0 ? 1 : -1;
    for (let i = 0; i < Math.min(14, 4 + strength); i++) {
      this.fx.emit({ layer: 'add', x: k.pos.x + r.x * side * 0.9, y: k.pos.y + 0.5, z: k.pos.z + r.z * side * 0.9,
        vx: f.x * 3 + (Math.random() - 0.5) * 6 - r.x * side * 2, vy: 1 + Math.random() * 3, vz: f.z * 3 + (Math.random() - 0.5) * 6 - r.z * side * 2,
        life: 0.35, size0: 0.28, size1: 0.04, color0: 0xfff0a0, color1: 0xff8a20, a0: 1, a1: 0, gravity: 10 });
    }
  }
  _landDust(k, impact) {
    const n = Math.min(14, 4 + impact);
    for (let i = 0; i < n; i++) {
      const a = Math.random() * Math.PI * 2;
      this.fx.emit({ layer: 'alpha', x: k.pos.x, y: k.pos.y + 0.1, z: k.pos.z, vx: Math.cos(a) * 3, vy: 0.8, vz: Math.sin(a) * 3,
        life: 0.6, size0: 0.6, size1: 2.2, color0: 0xe9d6a0, color1: 0xd9c48c, a0: 0.5, a1: 0, drag: 2 });
    }
  }

  // ------------------------------------------------------------------ public API
  addEntity(e) { this.entities.add(e); if (e.object3D) this.scene.add(e.object3D); return e; }
  removeEntity(e) { this.entities.delete(e); if (e.object3D) this.scene.remove(e.object3D); e.dispose?.(); }

  setAutopilot(on) {
    const p = this.player; if (!p) return;
    this.autopilot = !!on;
    if (on) { if (!p.controller || !p.autoCtl) { p.controller = new AIDriver(p.kart, this, { difficulty: 'normal', rubber: false, skill: 1, seed: 4242 }); p.autoCtl = true; } }
    else if (p.autoCtl && !p.finished) { p.controller = null; p.autoCtl = false; }
  }

  /** Apply (a patch of) the quality settings live: { shadows, shadowSize, particles: bool | 0..1 density }. */
  applyQuality(q = {}) {
    Object.assign(this.quality, q);
    const dens = typeof this.quality.particles === 'number' ? this.quality.particles : (this.quality.particles ? 1 : 0);
    this.fx.enabled = dens > 0; this.fx.density = Math.min(1, dens);
    this.env.setShadows?.(this.quality.shadows !== false, this.quality.shadowSize);
  }

  setCameraTarget(kart) { this.cameraTarget = kart; this.camera.snap(kart); }
  resize(w, h) { this.camera.setAspect(w / h); this._vh = h; }

  // ------------------------------------------------------------------ frame update
  update(dt) {
    if (this.disposed) return;
    dt = Math.min(dt, CFG.sim.maxFrame);
    const player = this.player;
    let humanCtl = null;
    if (this.input) {
      humanCtl = this.input.poll(dt);
      if (this.input.consume('reset') && player && this.phase !== 'countdown') player.kart.requestRespawn('manual');
    }
    this.acc += dt;
    let guard = 0;
    while (this.acc >= SIM && guard++ < 20) { this._step(SIM, humanCtl); this.acc -= SIM; }
    this.alpha = this.acc / SIM;
    this._frame(dt);
  }

  /** Advance the simulation without rendering (testing / fast-forward). */
  simulate(seconds) {
    const n = Math.round(seconds / SIM);
    for (let i = 0; i < n && !this.disposed; i++) this._step(SIM, null);
    this.alpha = 1;
  }

  render(renderer) { renderer.render(this.scene, this.camera.camera); }

  // ------------------------------------------------------------------ fixed step
  _step(dt, humanCtl) {
    this.simSteps++;
    const track = this.track;
    // phase timeline
    let frozen = false;
    if (this.phase === 'countdown') {
      frozen = true;
      this.cdRemaining -= dt;
      const n = Math.ceil(this.cdRemaining);
      if (n < this._lastCount && n >= 1 && n <= 3) { this._lastCount = n; events.emit('countdown', { race: this, n }); audio.sfx('count_beep', { volume: 0.8, rate: 1 }); }
      if (this.cdRemaining <= 0) {
        this.phase = 'racing'; this.time = 0; frozen = false;
        for (const k of this.karts) k.onGo();
        events.emit('go', { race: this });
        audio.sfx('count_go', { volume: 1 });
      }
    } else this.time += dt;

    // controls
    for (const r of this.racers) {
      const k = r.kart;
      if (r.controller) r.controller.update(dt);
      else if (humanCtl) Object.assign(k.control, humanCtl);
      else { const c = k.control; c.steer = 0; c.throttle = 0; c.brake = 0; c.drift = false; c.useItem = false; c.ability = false; c.lookBack = false; }
    }
    const ctx = { track, karts: this.karts, frozen, running: this.phase !== 'countdown', cdRemaining: this.cdRemaining, race: this, time: this.time };
    for (const k of this.karts) k.update(dt, ctx);
    if (!frozen) this._collide(dt);
    for (const e of this.entities) e.update?.(dt, this);
    this._progress(dt);
    this._coins();
    if (this.phase === 'racing' || this.phase === 'finished') this._updatePositions(false);
    this._checkFinish(dt);
  }

  _collide(dt) {
    const ks = this.karts, rr = CFG.kart.radius * 2;
    for (let i = 0; i < ks.length; i++) for (let j = i + 1; j < ks.length; j++) {
      const a = ks[i], b = ks[j];
      if (a.respawnT >= 0 || b.respawnT >= 0 || a.intangible || b.intangible) continue;
      const dx = b.pos.x - a.pos.x, dz = b.pos.z - a.pos.z;
      const d2 = dx * dx + dz * dz;
      if (d2 >= rr * rr || Math.abs(b.pos.y - a.pos.y) > 1.6) continue;
      const d = Math.sqrt(d2) || 0.001, nx = dx / d, nz = dz / d, overlap = rr - d;
      const ma = a.stats.mass, mb = b.stats.mass, tot = ma + mb;
      a.pos.x -= nx * overlap * (mb / tot); a.pos.z -= nz * overlap * (mb / tot);
      b.pos.x += nx * overlap * (ma / tot); b.pos.z += nz * overlap * (ma / tot);
      const vn = (b.vel.x - a.vel.x) * nx + (b.vel.z - a.vel.z) * nz;
      if (vn < 0) {
        const jimp = -(1 + 0.35) * vn / (1 / ma + 1 / mb);
        a.vel.x -= nx * jimp / ma; a.vel.z -= nz * jimp / ma;
        b.vel.x += nx * jimp / mb; b.vel.z += nz * jimp / mb;
        const key = i * 16 + j, last = this.bumpCool.get(key) ?? -1;
        if (-vn > 1.5 && this.time - last > 0.3) {
          this.bumpCool.set(key, this.time);
          events.emit('bump', { race: this, a, b, strength: -vn });
          const ref = this.cameraTarget;
          if (a === ref || b === ref) this.camera.shake(Math.min(0.4, -vn * 0.04));
          this._sfx(a === ref ? a : b, 'bump', clamp(-vn / 10, 0.3, 1));
          const mx = (a.pos.x + b.pos.x) / 2, mz = (a.pos.z + b.pos.z) / 2, my = Math.max(a.pos.y, b.pos.y) + 0.5;
          for (let n = 0; n < 6; n++) this.fx.emit({ layer: 'add', x: mx, y: my, z: mz, vx: (Math.random() - 0.5) * 6, vy: 1 + Math.random() * 3, vz: (Math.random() - 0.5) * 6, life: 0.3, size0: 0.25, size1: 0.04, color0: 0xffffff, color1: 0xffd060, a0: 1, a1: 0, gravity: 8 });
        }
      }
    }
  }

  _progress(dt) {
    const track = this.track, L = track.length, CP = track.checkpointCount;
    for (const r of this.racers) {
      const k = r.kart;
      let d = track.deltaS(k.q.s, r.sPrev);
      if (Math.abs(d) > L / 3) d = 0;
      r.sPrev = k.q.s;
      if (this.phase === 'countdown') continue;
      r.dist += d;
      // ordered checkpoints; the line counts only after all gates
      while (r.cpIndex < CP && r.dist >= r.lapsDone * L + track.checkpoints[r.cpIndex]) r.cpIndex++;
      if (r.cpIndex >= CP && r.dist >= (r.lapsDone + 1) * L && !r.finished) {
        r.lapsDone++; r.cpIndex = 1;
        const lapTime = this.time - r.lapStart; r.lapStart = this.time; r.lapTimes.push(lapTime);
        if (r.bestLap == null || lapTime < r.bestLap) r.bestLap = lapTime;
        r.lap = Math.min(this.laps, r.lapsDone + 1);
        events.emit('lap', { race: this, racer: r, lap: r.lapsDone, lapTime, time: this.time, final: r.lapsDone === this.laps - 1 });
        if (r.isPlayer && r.lapsDone < this.laps) this._sfx(k, r.lapsDone === this.laps - 1 ? 'final_lap' : 'lap', 1);
        if (r.isPlayer && r.lapsDone === this.laps - 1) { try { audio.setMusicTempoScale?.(1.12); } catch (e) { /* optional */ } }
        if (r.lapsDone >= this.laps) this._finishRacer(r);
      }
      r.s = k.q.s;
      // wrong way
      if (r.isPlayer && this.phase === 'racing') {
        const along = k.vel.x * k.q.tangent.x + k.vel.z * k.q.tangent.z;
        const sp = Math.hypot(k.vel.x, k.vel.z);
        const bad = sp > 3 && along < -0.35 * sp;
        r.wrongT = bad ? r.wrongT + dt : Math.max(0, r.wrongT - dt * 2);
        const on = r.wrongT > R.wrongWayTime;
        if (on !== r.wrongWay) { r.wrongWay = on; events.emit('wrongway', { race: this, racer: r, on }); }
      } else r.wrongWay = false;
    }
  }

  _finishRacer(r) {
    if (r.finished) return;
    r.finished = true; r.finishTime = this.time; r.finishOrder = ++this.finishCount; r.kart.finished = true;
    r.position = r.finishOrder;
    events.emit('finish', { race: this, racer: r, position: r.finishOrder, time: r.finishTime });
    if (r.isPlayer) {
      this._sfx(r.kart, 'finish', 1);
      this.phase = 'finished'; this.finishTimer = 0;
      if (!r.controller) { r.controller = new AIDriver(r.kart, this, { difficulty: 'normal', rubber: false, skill: 0.95, seed: 99 }); r.autoCtl = true; r.afterFinish = true; }
    }
  }

  _coins() {
    const p = this.player;
    if (!p || !this.coinMesh || this.phase === 'countdown') return;
    const k = p.kart, coins = this.track.coins;
    for (let i = 0; i < coins.length; i++) {
      if (!this.coinState[i]) continue;
      const c = coins[i].pos;
      const dx = c.x - k.pos.x, dz = c.z - k.pos.z;
      if (dx * dx + dz * dz < 2.6 * 2.6 && Math.abs(c.y - (k.pos.y + 0.8)) < 2.4) {
        this.coinState[i] = 0; this.coinsLeft--; p.coins += R.coinValue;
        events.emit('coin', { race: this, racer: p, kart: k, total: p.coins, pos: c });
        this._sfx(k, 'coin', 0.7);
        for (let n = 0; n < 6; n++) this.fx.emit({ layer: 'add', x: c.x, y: c.y, z: c.z, vx: (Math.random() - 0.5) * 4, vy: 1 + Math.random() * 3, vz: (Math.random() - 0.5) * 4, life: 0.4, size0: 0.3, size1: 0.05, color0: 0xffe066, color1: 0xffa800, a0: 1, a1: 0, gravity: 6 });
      }
    }
  }

  _updatePositions(silent) {
    const key = (r) => (r.finished ? 1e9 - r.finishTime : r.dist);
    const order = [...this.racers].sort((a, b) => (key(b) - key(a)) || (a.index - b.index));
    order.forEach((r, i) => {
      const pos = i + 1;
      if (r.position !== pos) {
        const from = r.position; r.position = pos;
        if (!silent) {
          events.emit('position', { race: this, racer: r, from, to: pos });
          if (r.isPlayer && this.phase === 'racing') this._sfx(r.kart, pos < from ? 'position_up' : 'position_down', 0.6);
        }
      }
    });
    this.order = order;
  }

  _checkFinish(dt) {
    if (this.results) return;
    const everyone = this.racers.every(r => r.finished);
    if (this.phase === 'finished') this.finishTimer += dt;
    const noHuman = !this.player;
    if (everyone || (this.phase === 'finished' && this.finishTimer > R.postFinishTimeout) || (noHuman && everyone)) this._buildResults();
  }

  _buildResults() {
    this._updatePositions(true);
    const order = this.order;
    const entries = order.map((r, i) => {
      const pos = i + 1;
      const points = R.points[i] ?? 0;
      r.points = points;
      return { racerId: r.id, name: r.name, isPlayer: r.isPlayer, driverId: r.driverDef.id, kartId: r.kartDef.id, position: pos, time: r.finished ? r.finishTime : null, finished: r.finished, bestLap: r.bestLap, points, coins: r.coins };
    });
    const pe = entries.find(e => e.isPlayer) || null;
    const bonus = pe ? (R.finishBonusCoins[pe.position - 1] ?? 0) : 0;
    this.results = {
      track: this.track.id, trackName: this.track.name, laps: this.laps, difficulty: this.difficulty, mode: this.mode, entries,
      player: pe && { ...pe, coinsCollected: pe.coins, coinBonus: bonus, coinsTotal: pe.coins + bonus, lapTimes: this.player.lapTimes.slice() },
    };
    events.emit('results', { race: this, results: this.results });
  }

  // ------------------------------------------------------------------ per-frame visuals
  _frame(dt) {
    this.frame++;
    const camTarget = this.cameraTarget;
    const camPos = this.camera.camera.position;
    for (const k of this.karts) k.updateVisual(this.alpha, dt, this.fx, camPos);
    // shadow LOD: rivals more than ~40 m from the camera stop casting (their shadow is a few pixels; saves ~14 draw calls each in the shadow pass)
    if (this.quality.shadows) for (const k of this.karts) {
      const near = k === camTarget || (k.visPos.x - camPos.x) ** 2 + (k.visPos.z - camPos.z) ** 2 < 1600;
      if (k._shadowNear !== near) { k._shadowNear = near; (k._casters ||= (() => { const a = []; k.group.traverse(o => { if (o.isMesh && o.castShadow) a.push(o); }); return a; })()).forEach(o => { o.castShadow = near; }); }
    }
    if (camTarget) this.camera.update(dt, camTarget, this.track);
    const vh = this._vh || 720;
    this.fx.setViewport(vh * (this.opts.pixelRatio || 1), this.camera.camera.fov);
    this.fx.update(dt);
    this.env.update(dt, this.time, this.camera.camera, camTarget ? camTarget.visPos : null);
    this._updateCoins(performance.now() / 1000);
    for (const e of this.entities) e.updateVisual?.(this.alpha, dt, this);
    this._audioFrame(dt);
  }

  _audioFrame(dt) {
    const ref = this.cameraTarget; if (!ref) return;
    const r = ref.right, duck = this.results ? 0.25 : 1;      // results panel up: let the music take over
    const want = new Set([ref]);
    // engines for the camera kart + the 3 nearest rivals
    const near = this.karts.filter(k => k !== ref).map(k => ({ k, d: Math.hypot(k.pos.x - ref.pos.x, k.pos.z - ref.pos.z) })).filter(o => o.d < 60).sort((a, b) => a.d - b.d).slice(0, 3);
    near.forEach(o => want.add(o.k));
    for (const k of want) {
      let e = this.engines.get(k);
      if (!e) { e = audio.createEngine(); this.engines.set(k, e); }
      const d = k === ref ? 0 : Math.hypot(k.pos.x - ref.pos.x, k.pos.z - ref.pos.z);
      const vmax = Math.max(10, k.stats.maxSpeed * 1.1);
      const rpm = clamp(0.12 + 0.88 * Math.abs(k.vF) / vmax + (k.boosting ? 0.1 : 0) + (k.grounded ? 0 : 0.15), 0, 1);
      const pan = k === ref ? 0 : clamp(((k.pos.x - ref.pos.x) * r.x + (k.pos.z - ref.pos.z) * r.z) / 30, -1, 1);
      e.update({ rpm, load: clamp(k.control.throttle, 0, 1), volume: (k === ref ? 1 : clamp(1 - d / 60, 0, 1) * 0.55) * duck, pan });
    }
    for (const [k, e] of this.engines) if (!want.has(k)) { e.stop(); this.engines.delete(k); }
    if (this.loops && this.player) {
      const k = this.player.kart;
      this.loops.skid.update({ volume: (k.drifting || k.slideTime > 0 ? 0.7 : 0) * duck, rate: 1 });
      this.loops.offroad.update({ volume: (k.grounded && k.surface === 'sand' && k.vF > 3 ? clamp(k.vF / 25, 0, 1) : 0) * duck });
      this.loops.boost_flame.update({ volume: (k.boosting ? 0.8 : 0) * duck });
      this.loops.wind.update({ volume: clamp((k.vF - 12) / 25, 0, 1) * 0.6 * duck, rate: 0.8 + k.vF / 60 });
    }
  }

  // ------------------------------------------------------------------ state for HUD / tests
  getState() {
    const order = this.order || this.racers;
    return {
      phase: this.phase, time: +this.time.toFixed(2), track: this.track.id, laps: this.laps, countdown: Math.max(0, +this.cdRemaining.toFixed(2)),
      resultsReady: !!this.results, simSteps: this.simSteps, particles: this.fx.count, coinsLeft: this.coinsLeft, items: this.items ? this.items.summary() : null,
      racers: this.racers.map(r => ({
        name: r.name, isPlayer: r.isPlayer, position: r.position, lap: r.finished ? this.laps : Math.min(this.laps, r.lapsDone + 1), lapsDone: r.lapsDone,
        s: +r.kart.q.s.toFixed(1), dist: +r.dist.toFixed(1), speed: +r.kart.vF.toFixed(1), finished: r.finished, finishTime: r.finishTime == null ? null : +r.finishTime.toFixed(2),
        item: r.kart.heldItem ? r.kart.heldItem.id ?? true : null, ...(this.items ? this.items.describe(r.kart) : {}), coins: r.coins, drifting: r.kart.drifting, surface: r.kart.surface, respawning: r.kart.respawnT >= 0, bestLap: r.bestLap == null ? null : +r.bestLap.toFixed(2),
      })),
    };
  }

  // ------------------------------------------------------------------ teardown
  dispose() {
    if (this.disposed) return;
    this.disposed = true;
    events.emit('race:dispose', { race: this });
    for (const u of this._unsubs) u();
    for (const e of [...this.entities]) this.removeEntity(e);
    for (const e of this.engines.values()) e.stop();
    this.engines.clear();
    if (this.loops) for (const l of Object.values(this.loops)) l.stop();
    for (const k of this.karts) k.dispose();
    if (this.coinMesh) { this.coinMesh.geometry.dispose(); this.coinMesh.material.dispose(); this.coinMesh.dispose?.(); }
    this.fx.dispose();
    this.env.dispose();
    this.scene.clear();
    this.racers.length = 0; this.karts.length = 0;
  }
}
