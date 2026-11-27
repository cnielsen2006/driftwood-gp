// Time-trial ghosts: record the player's transform at ~15 Hz, store it compactly (5 x uint16 per sample, base64),
// replay it as a translucent kart.
//
//   const rec = new GhostRecorder(race, { hz: 15 }); race.addEntity(rec);   ...later: rec.export({ lapTimes, time }) -> save-ready object
//   const gp = new GhostPlayer(race, ghostSave); race.addEntity(gp);        gp.gapAt(playerDist) -> seconds the player is behind the ghost (+) / ahead (-)
//
// Sample layout (little endian uint16): x, y, z = (v + 1600) * 20  (5 cm resolution), heading = rad/2pi * 65536, dist = (d + 100) * 4 (25 cm).
import * as THREE from 'three';
import { buildKartModel } from '../kart/kartModel.js';
import { kartById } from '../data/karts.js';
import { driverById } from '../data/drivers.js';

const STRIDE = 5, TAU = Math.PI * 2;
const q16 = (v) => Math.max(0, Math.min(65535, Math.round(v)));

export function encodeSamples(samples) {
  const buf = new ArrayBuffer(samples.length * STRIDE * 2), dv = new DataView(buf);
  samples.forEach((s, i) => {
    const o = i * STRIDE * 2;
    dv.setUint16(o, q16((s.x + 1600) * 20), true); dv.setUint16(o + 2, q16((s.y + 1600) * 20), true); dv.setUint16(o + 4, q16((s.z + 1600) * 20), true);
    dv.setUint16(o + 6, q16((((s.h % TAU) + TAU) % TAU) / TAU * 65536) & 0xffff, true); dv.setUint16(o + 8, q16((s.d + 100) * 4), true);
  });
  const bytes = new Uint8Array(buf); let bin = '';
  for (let i = 0; i < bytes.length; i += 0x2000) bin += String.fromCharCode.apply(null, bytes.subarray(i, i + 0x2000));
  return btoa(bin);
}

export function decodeSamples(b64, n) {
  const bin = atob(b64), bytes = new Uint8Array(bin.length);
  for (let i = 0; i < bin.length; i++) bytes[i] = bin.charCodeAt(i);
  const dv = new DataView(bytes.buffer), count = Math.min(n || Infinity, Math.floor(bytes.length / (STRIDE * 2)));
  const out = { n: count, x: new Float32Array(count), y: new Float32Array(count), z: new Float32Array(count), h: new Float32Array(count), d: new Float32Array(count) };
  for (let i = 0; i < count; i++) {
    const o = i * STRIDE * 2;
    out.x[i] = dv.getUint16(o, true) / 20 - 1600; out.y[i] = dv.getUint16(o + 2, true) / 20 - 1600; out.z[i] = dv.getUint16(o + 4, true) / 20 - 1600;
    out.h[i] = dv.getUint16(o + 6, true) / 65536 * TAU; out.d[i] = dv.getUint16(o + 8, true) / 4 - 100;
  }
  return out;
}

export class GhostRecorder {
  constructor(race, { hz = 15 } = {}) {
    this.race = race; this.hz = hz; this.samples = []; this.next = 0; this.done = false; this.finishTime = null;
  }
  _sample(t) {
    const p = this.race.player, k = p.kart;
    this.samples.push({ x: k.pos.x, y: k.pos.y, z: k.pos.z, h: k.heading, d: p.dist });
  }
  update(dt, race) {
    if (this.done) return;
    const p = race.player; if (!p) return;
    if (race.phase === 'countdown') return;
    if (p.finished) { this._sample(); this.done = true; this.finishTime = p.finishTime; return; }
    while (race.time >= this.next) { this._sample(); this.next += 1 / this.hz; }
  }
  /** Save-ready ghost. `time` is the player's total race time. */
  export({ time, lapTimes = [], laps = 3 } = {}) {
    const p = this.race.player;
    return {
      time: time ?? this.finishTime, laps, lapTimes: lapTimes.slice(), kart: p.kartDef.id, driver: p.driverDef.id, hz: this.hz, n: this.samples.length,
      data: encodeSamples(this.samples),
    };
  }
}

export class GhostPlayer {
  constructor(race, ghost) {
    this.race = race; this.ghost = ghost; this.hz = ghost.hz || 15;
    this.s = decodeSamples(ghost.data, ghost.n);
    this.duration = ghost.time;
    // running max of dist so it is searchable even if the ghost reversed / respawned
    this.dmax = new Float32Array(this.s.n); let m = -1e9;
    for (let i = 0; i < this.s.n; i++) { m = Math.max(m, this.s.d[i]); this.dmax[i] = m; }
    this.model = buildKartModel(kartById(ghost.kart), driverById(ghost.driver));
    this.object3D = this.model.group;
    this.mats = [];
    this.model.group.traverse(o => {
      if (!o.isMesh) return;
      o.castShadow = false;
      const m = o.material.clone(); m.transparent = true; m.opacity = 0.42; m.depthWrite = false;
      if (m.emissive) { m.emissive.setHex(0x3ec5ff); m.emissiveIntensity = 0.5; }
      if (m.color && !m.vertexColors) m.color.setHex(0x9fe3ff);
      o.material = m; o.renderOrder = 5; this.mats.push(m);
    });
    this.lastD = 0; this.fade = 1; this.wheelSpin = 0;
    this._place(0);
  }
  _place(t) {
    const s = this.s, f = Math.max(0, Math.min(s.n - 1, t * this.hz)), i = Math.floor(f), j = Math.min(s.n - 1, i + 1), a = f - i;
    const g = this.model.group, L = (arr) => arr[i] + (arr[j] - arr[i]) * a;
    const px = L(s.x), py = L(s.y), pz = L(s.z);
    let dh = s.h[j] - s.h[i]; if (dh > Math.PI) dh -= TAU; else if (dh < -Math.PI) dh += TAU;
    const moved = Math.hypot(px - g.position.x, pz - g.position.z);
    g.position.set(px, py, pz); g.rotation.y = s.h[i] + dh * a;
    this.wheelSpin += moved / (this.model.wheelRadius || 0.32);
    for (const w of Object.values(this.model.wheels)) w.rotation.x = this.wheelSpin;
    return f;
  }
  updateVisual(alpha, dt, race) {
    const t = race.phase === 'countdown' ? 0 : race.time + alpha / 60;
    this._place(t);
    const over = t - this.duration;
    this.fade = over > 0 ? Math.max(0, 1 - over / 1.5) : 1;
    for (const m of this.mats) m.opacity = 0.42 * this.fade;
    this.model.group.visible = this.fade > 0.01;
  }
  /** Time at which the ghost reached total distance d (seconds). */
  timeAt(d) {
    const dm = this.dmax, n = this.s.n; if (!n) return 0;
    if (d <= dm[0]) return 0;
    if (d >= dm[n - 1]) return (n - 1) / this.hz;
    let lo = 0, hi = n - 1; while (hi - lo > 1) { const mid = (lo + hi) >> 1; if (dm[mid] <= d) lo = mid; else hi = mid; }
    const a = (d - dm[lo]) / ((dm[hi] - dm[lo]) || 1);
    return (lo + a) / this.hz;
  }
  /** + when the player is behind the ghost (slower), - when ahead. */
  gapAt(dist, time) { return time - this.timeAt(dist); }
  dispose() {
    for (const m of this.mats) m.dispose();
    this.model.dispose();
  }
}
