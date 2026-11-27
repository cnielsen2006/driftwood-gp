// Track: closed spline -> uniformly spaced samples (1.5 m), surface queries, features (pads, ramps, coins,
// item boxes), AI racing-line profile and (browser only) road / wall / pad / ramp meshes.
//
// TRACK DEF SCHEMA (see src/data/tracks/coconut_cove.js for a full example). Distances `s` are metres along the lap,
// `lat` is a fraction of the road half-width (-1 left .. +1 right, 0 = centre).
//   { id, name, theme, laps,
//     points: [[x, y, z, width, bankDeg], ...]       closed centripetal Catmull-Rom; width in metres; bank + = lean right
//     shoulder: 5                                      drivable sand beyond the kerb before the wall (metres)
//     sections: [{ from, to, style:'pier', shoulder?, elevated? }]   per-range road style (theme.road.styles[style])
//                  also: surface:'ice'|'shallow' (kart grip/drag, CFG.kart.surfaces; query().surface), gap:true (no road, falling = respawn
//                  `respawnBack` metres before `from`; query().gap), and a style object WITHOUT deckA = palette override for that range
//                  (asphalt/line/kerb/wall/shoulder..., `glowKerb:[a,b]` = emissive kerbs, `gapEdge`)
//     boostPads: [{ s, lat=0, len=8, widthFrac=0.4 }]
//     ramps:     [{ s, lat=0, len=9, widthFrac=0.5, height=1.4 }]
//     coins:     [{ s, lat=0, count=5, spacing=4, pattern:'line'|'arc'|'zigzag', amp=0.5 }]
//     itemBoxes: [{ s, count=4, spread=0.7 }]          rows across the road (data only; the items system makes them)
//     hazards:   [{ type, s, lat, ...custom }]         data only
//     terrain:   { island:{n,s,e,w,radius,wobble}, bays:[{c:[x,z], r}], dunes,
//                  layered: true }                    the lap crosses over itself (bridge): terrain fits the lower road under it (elevated sections
//                                                      = style with elevated:true or 'pier'); theme-specific keys (river, fall...) are free-form
//     deck styles (theme.road.styles[name] with deckA): piles:false = no wooden piles/lamps (stone bridge); glowEdge:[a,b]|hex = lit edge strips
//     scenery:   { density, kinds:{kind:mult}, placements:[{kind,s,lat(metres from corridor edge, +right),scale,rot}] , seed,
//                  clearZones:[{ at:[x,z], r }] }     no scattered props inside these circles (set pieces)
//   }
import * as THREE from 'three';
import { clamp, lerp, wrapAngle, smoothstep } from '../core/math.js';
import { Mesher, disposeTree } from './geo.js';

export const SAMPLE_SPACING = 1.5;

function catmull(p0, p1, p2, p3, t) {
  const t2 = t * t, t3 = t2 * t;
  return 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3);
}

export class Frame {
  constructor() {
    this.pos = new THREE.Vector3();     // centreline point
    this.f = new THREE.Vector3();       // 3D forward unit
    this.r = new THREE.Vector3();       // horizontal right unit (y = 0)
    this.n = new THREE.Vector3();       // surface normal
    this.tilt = 0; this.hw = 8; this.sh = 5; this.corridor = 13; this.bank = 0; this.s = 0; this.index = 0;
  }
}

export class QueryResult {
  constructor() {
    this.index = 0; this.t = 0; this.s = 0; this.lateral = 0; this.height = 0; this.roadHeight = 0; this.lift = 0;
    this.tilt = 0; this.halfWidth = 8; this.corridor = 13; this.surface = 'road'; this.pad = null; this.ramp = null;
    this.bank = 0; this.gap = false;
    this.normal = new THREE.Vector3(0, 1, 0); this.tangent = new THREE.Vector3(0, 0, 1); this.right = new THREE.Vector3(1, 0, 0);
  }
}

export class Track {
  constructor(def) {
    this.def = def;
    this.id = def.id; this.name = def.name; this.themeId = def.theme || 'beach';
    this.laps = def.laps || 3;
    this._buildSamples();
    this._buildStyles();
    this._buildFeatures();
    this._buildProfile();
    this.group = null; this.padTex = null;
  }

  wrapS(s) { const L = this.length; return ((s % L) + L) % L; }
  /** Signed shortest distance a - b along the lap. */
  deltaS(a, b) { const L = this.length; let d = (a - b) % L; if (d > L / 2) d -= L; else if (d < -L / 2) d += L; return d; }

  // ---------------------------------------------------------------- samples
  _buildSamples() {
    const P = this.def.points, n = P.length;
    const curve = new THREE.CatmullRomCurve3(P.map(p => new THREE.Vector3(p[0], p[1], p[2])), true, 'centripetal');
    const WV = P.map(p => p[3]), BV = P.map(p => (p[4] || 0) * Math.PI / 180);
    const scalar = (arr, u) => {
      const i = Math.floor(u), f = u - i, g = (k) => arr[(((i + k) % n) + n) % n];
      return catmull(g(-1), g(0), g(1), g(2), f);
    };
    const K = 64 * n;
    const dense = new Float64Array((K + 1) * 3), cum = new Float64Array(K + 1);
    const tmp = new THREE.Vector3();
    for (let k = 0; k <= K; k++) {
      curve.getPoint(k / K, tmp);
      dense[k * 3] = tmp.x; dense[k * 3 + 1] = tmp.y; dense[k * 3 + 2] = tmp.z;
      if (k > 0) cum[k] = cum[k - 1] + Math.hypot(dense[k * 3] - dense[k * 3 - 3], dense[k * 3 + 1] - dense[k * 3 - 2], dense[k * 3 + 2] - dense[k * 3 - 1]);
    }
    const L = cum[K];
    const N = Math.max(16, Math.round(L / SAMPLE_SPACING));
    const ds = L / N;
    this.length = L; this.N = N; this.ds = ds;
    const F = () => new Float32Array(N);
    const px = this.px = F(), py = this.py = F(), pz = this.pz = F();
    const hw = this.hw = F(), bank = this.bank = F();
    let k = 0;
    for (let i = 0; i < N; i++) {
      const target = i * ds;
      while (k < K - 1 && cum[k + 1] < target) k++;
      const fr = (target - cum[k]) / ((cum[k + 1] - cum[k]) || 1);
      const u = (k + fr) / K;
      curve.getPoint(u, tmp);
      px[i] = tmp.x; py[i] = tmp.y; pz[i] = tmp.z;
      hw[i] = Math.max(3, scalar(WV, u * n)) / 2;
      bank[i] = scalar(BV, u * n);
    }
    // frames
    const fx = this.fx = F(), fy = this.fy = F(), fz = this.fz = F();
    const rx = this.rx = F(), rz = this.rz = F(), tilt = this.tilt = F();
    const nx = this.nx = F(), ny = this.ny = F(), nz = this.nz = F();
    const heading = this.heading = F();
    for (let i = 0; i < N; i++) {
      const a = (i + N - 1) % N, b = (i + 1) % N;
      let tx = px[b] - px[a], ty = py[b] - py[a], tz = pz[b] - pz[a];
      const tl = Math.hypot(tx, ty, tz) || 1; tx /= tl; ty /= tl; tz /= tl;
      fx[i] = tx; fy[i] = ty; fz[i] = tz;
      heading[i] = Math.atan2(tx, tz);
      // r0 = f x up = (-fz, 0, fx)
      let r0x = -tz, r0z = tx; const r0l = Math.hypot(r0x, r0z) || 1; r0x /= r0l; r0z /= r0l;
      // n0 = r0 x f
      const n0x = 0 * tz - r0z * ty, n0y = r0z * tx - r0x * tz, n0z = r0x * ty - 0 * tx;
      const cb = Math.cos(bank[i]), sb = Math.sin(bank[i]);
      const rX = r0x * cb - n0x * sb, rY = -n0y * sb, rZ = r0z * cb - n0z * sb;
      const hl = Math.hypot(rX, rZ) || 1;
      rx[i] = rX / hl; rz[i] = rZ / hl; tilt[i] = rY / hl;
      nx[i] = n0x * cb + r0x * sb; ny[i] = n0y * cb; nz[i] = n0z * cb + r0z * sb;
      const nl = Math.hypot(nx[i], ny[i], nz[i]) || 1; nx[i] /= nl; ny[i] /= nl; nz[i] /= nl;
    }
    // curvature (+ = left turn), smoothed
    const kraw = F();
    for (let i = 0; i < N; i++) kraw[i] = wrapAngle(heading[(i + 1) % N] - heading[(i + N - 1) % N]) / (2 * ds);
    this.curv = F();
    for (let i = 0; i < N; i++) { let s = 0; for (let j = -3; j <= 3; j++) s += kraw[(i + j + N) % N]; this.curv[i] = s / 7; }
    // bounding box
    let x0 = 1e9, x1 = -1e9, z0 = 1e9, z1 = -1e9;
    for (let i = 0; i < N; i++) { x0 = Math.min(x0, px[i]); x1 = Math.max(x1, px[i]); z0 = Math.min(z0, pz[i]); z1 = Math.max(z1, pz[i]); }
    this.bounds = { minX: x0, maxX: x1, minZ: z0, maxZ: z1 };
  }

  _buildStyles() {
    const { N, ds, def } = this;
    this.styleName = new Array(N).fill('default');
    const baseSh = def.shoulder ?? 5;
    const sh = new Float32Array(N).fill(baseSh);
    const pier = new Float32Array(N);
    // per-section surface type (kart grip / drag) and gap flags (no road: falling = respawn)
    this.surfNames = [null];                       // index 0 = none (plain road)
    this.surfIdx = new Uint8Array(N);
    this.gapFlag = new Uint8Array(N);
    this.gaps = [];
    for (const sec of def.sections || []) {
      let si = 0;
      if (sec.surface) { si = this.surfNames.indexOf(sec.surface); if (si < 0) si = this.surfNames.push(sec.surface) - 1; }
      if (sec.gap) this.gaps.push({ from: sec.from, to: sec.to, respawnBack: sec.respawnBack ?? 60 });
      for (let i = 0; i < N; i++) {
        const s = i * ds;
        if (s >= sec.from && s <= sec.to) {
          if (sec.style) this.styleName[i] = sec.style;
          if (si) this.surfIdx[i] = si;
          if (sec.gap) this.gapFlag[i] = 1;
          if (sec.shoulder != null) sh[i] = sec.shoulder;
          if (sec.elevated || sec.style === 'pier') pier[i] = 1;
        }
      }
    }
    // gapW: 1 inside a gap, ramps to 0 over 6 samples either side (terrain carving)
    this.gapW = new Float32Array(N);
    for (let i = 0; i < N; i++) if (this.gapFlag[i]) for (let j = -6; j <= 6; j++) { const k = (i + j + N) % N; this.gapW[k] = Math.max(this.gapW[k], 1 - Math.abs(j) / 7); }
    const blur = (arr, r, passes) => {
      for (let p = 0; p < passes; p++) {
        const src = Float32Array.from(arr);
        for (let i = 0; i < N; i++) { let s = 0; for (let j = -r; j <= r; j++) s += src[(i + j + N) % N]; arr[i] = s / (2 * r + 1); }
      }
    };
    blur(sh, 8, 2); blur(pier, 12, 2);
    this.sh = sh; this.pierW = pier;
    this.corr = new Float32Array(N);
    for (let i = 0; i < N; i++) this.corr[i] = this.hw[i] + sh[i];
  }

  styleAt(s) { return this.styleName[Math.floor(this.wrapS(s) / this.ds) % this.N]; }
  /** Section surface name at s ('ice', 'shallow', ... or null for plain road). */
  surfaceAt(s) { return this.surfNames[this.surfIdx[Math.floor(this.wrapS(s) / this.ds) % this.N]]; }
  isGap(s) { return this.gapFlag[Math.floor(this.wrapS(s) / this.ds) % this.N] === 1; }
  /** Where a kart that fell into the gap at s should restart (lap distance, well before the ramp so it can build speed). */
  gapRespawn(s) {
    for (const g of this.gaps) if (this.deltaS(s, g.from) >= -2 && this.deltaS(s, g.to) <= 2) return g.from - g.respawnBack;
    return s - 30;
  }

  /** Lap distance to respawn at when the last safe spot was near `s`: steps back off ramps and gaps (never respawn mid-ramp). */
  respawnS(s) {
    for (let k = 0; k < 25; k++) {
      const onRamp = this.ramps.some(r => { const d = this.deltaS(s, r.s0); return d >= -1.5 && d <= r.len + 1.5; });
      if (!onRamp && !this.isGap(s)) break;
      s -= 3;
    }
    return s;
  }

  // ---------------------------------------------------------------- frames & queries
  frameAt(s, out = new Frame()) {
    const N = this.N;
    const f = this.wrapS(s) / this.ds;
    const i = Math.floor(f) % N, t = f - Math.floor(f), j = (i + 1) % N;
    const L = (a) => a[i] + (a[j] - a[i]) * t;
    out.pos.set(L(this.px), L(this.py), L(this.pz));
    out.f.set(L(this.fx), L(this.fy), L(this.fz)).normalize();
    let rx = L(this.rx), rz = L(this.rz); const rl = Math.hypot(rx, rz) || 1;
    out.r.set(rx / rl, 0, rz / rl);
    out.n.set(L(this.nx), L(this.ny), L(this.nz)).normalize();
    out.tilt = L(this.tilt); out.hw = L(this.hw); out.sh = L(this.sh); out.corridor = out.hw + out.sh;
    out.bank = L(this.bank); out.s = this.wrapS(s); out.index = i;
    return out;
  }

  /** Height of the drivable surface at lateral offset `lat` metres (+ right) from the centreline of frame `fr`. */
  heightAt(fr, lat) {
    const a = Math.abs(lat);
    if (a <= fr.hw) return fr.pos.y + fr.tilt * lat;
    return fr.pos.y + fr.tilt * Math.sign(lat) * fr.hw - 0.06 * (a - fr.hw);
  }
  pointAt(fr, lat, out = new THREE.Vector3(), lift = 0) {
    return out.set(fr.pos.x + fr.r.x * lat, this.heightAt(fr, lat) + lift, fr.pos.z + fr.r.z * lat);
  }

  /** Nearest-surface query. `hint` = previous index (local search); omit for a global search. Reuse `out`. */
  query(pos, hint = -1, out = new QueryResult()) {
    const { N, px, py, pz } = this;
    let best = -1, bestD = Infinity, bestT = 0;
    const seg = (i) => {
      const j = i + 1 === N ? 0 : i + 1;
      const ax = px[i], az = pz[i], dx = px[j] - ax, dz = pz[j] - az;
      const l2 = dx * dx + dz * dz || 1e-9;
      let t = ((pos.x - ax) * dx + (pos.z - az) * dz) / l2; t = t < 0 ? 0 : t > 1 ? 1 : t;
      const cx = ax + dx * t, cz = az + dz * t, cy = py[i] + (py[j] - py[i]) * t;
      const ey = pos.y - cy;
      const d = (pos.x - cx) * (pos.x - cx) + (pos.z - cz) * (pos.z - cz) + ey * ey * 0.25;
      if (d < bestD) { bestD = d; best = i; bestT = t; }
    };
    if (hint >= 0) for (let k = -10; k <= 10; k++) seg(((hint + k) % N + N) % N);
    if (best < 0 || bestD > 900) for (let i = 0; i < N; i++) seg(i);
    const i = best, j = (i + 1) % N, t = bestT;
    const L = (a) => a[i] + (a[j] - a[i]) * t;
    const cx = L(px), cz = L(pz), cy = L(py);
    let rx = L(this.rx), rz = L(this.rz); const rl = Math.hypot(rx, rz) || 1; rx /= rl; rz /= rl;
    const lat = (pos.x - cx) * rx + (pos.z - cz) * rz;
    const hw = L(this.hw), sh = L(this.sh), tilt = L(this.tilt);
    const a = Math.abs(lat);
    const road = a <= hw ? cy + tilt * lat : cy + tilt * Math.sign(lat) * hw - 0.06 * (a - hw);
    out.index = i; out.t = t; out.s = (i + t) * this.ds; out.lateral = lat;
    out.halfWidth = hw; out.corridor = hw + sh; out.tilt = tilt; out.bank = L(this.bank);
    out.roadHeight = road; out.lift = 0; out.pad = null; out.ramp = null;
    out.right.set(rx, 0, rz);
    out.tangent.set(L(this.fx), L(this.fy), L(this.fz)).normalize();
    out.normal.set(L(this.nx), L(this.ny), L(this.nz)).normalize();
    let surface = a <= hw ? 'road' : 'sand';
    for (const r of this.ramps) {
      const d = this.deltaS(out.s, r.s0);
      if (d >= 0 && d <= r.len && lat >= r.l0 && lat <= r.l1) {
        out.lift = r.height * (d / r.len); out.ramp = r; surface = 'ramp'; break;
      }
    }
    if (surface === 'road') {
      for (const p of this.pads) {
        const d = this.deltaS(out.s, p.s0);
        if (d >= 0 && d <= p.len && lat >= p.l0 && lat <= p.l1) { out.pad = p; surface = 'boost'; break; }
      }
    }
    if (surface === 'road' && this.surfIdx[i]) surface = this.surfNames[this.surfIdx[i]];   // ice, shallow, ...
    out.surface = surface;
    out.height = road + out.lift;
    out.gap = false;
    if (this.gapFlag[i] && this.gapFlag[j]) { out.gap = true; out.surface = 'gap'; out.height = road - 60; out.lift = 0; out.ramp = null; out.pad = null; }
    return out;
  }

  /** World transform for a grid / respawn slot: s along lap, lat in metres. Returns {pos, heading, frame}. */
  placement(s, lat = 0, lift = 0.05) {
    const fr = this.frameAt(s);
    const pos = this.pointAt(fr, lat, new THREE.Vector3(), lift);
    return { pos, heading: Math.atan2(fr.f.x, fr.f.z), frame: fr };
  }

  // ---------------------------------------------------------------- features
  _buildFeatures() {
    const def = this.def;
    this.pads = (def.boostPads || []).map(p => {
      const fr = this.frameAt(p.s), len = p.len ?? 8, half = (p.widthFrac ?? 0.4) * fr.hw;
      const c = (p.lat || 0) * fr.hw;
      return { s0: this.wrapS(p.s), len, l0: c - half, l1: c + half, def: p };
    });
    this.ramps = (def.ramps || []).map(r => {
      const fr = this.frameAt(r.s), len = r.len ?? 9, half = (r.widthFrac ?? 0.5) * fr.hw;
      const c = (r.lat || 0) * fr.hw;
      return { s0: this.wrapS(r.s), len, l0: c - half, l1: c + half, height: r.height ?? 1.4, def: r };
    });
    this.coins = [];
    for (const c of def.coins || []) {
      const count = c.count ?? 5, sp = c.spacing ?? 4, amp = c.amp ?? 0.5;
      for (let k = 0; k < count; k++) {
        const s = c.s + k * sp, fr = this.frameAt(s);
        let lat = (c.lat || 0) * fr.hw, y = 0.9;
        if (c.pattern === 'zigzag') lat += Math.sin(k * 1.6) * amp * fr.hw;
        if (c.pattern === 'arc') y += Math.sin((k / Math.max(1, count - 1)) * Math.PI) * (c.height ?? 2.2);
        const pos = this.pointAt(fr, lat, new THREE.Vector3(), y);
        // coins over a ramp ride up with it
        let lift = 0;
        for (const r of this.ramps) { const d = this.deltaS(fr.s, r.s0); if (d >= 0 && d <= r.len && lat >= r.l0 && lat <= r.l1) lift = r.height * d / r.len; }
        pos.y += lift;
        this.coins.push({ s: fr.s, lat, pos });
      }
    }
    this.itemBoxes = [];
    (def.itemBoxes || []).forEach((row, ri) => {
      const count = row.count ?? 4, spread = row.spread ?? 0.7;
      for (let k = 0; k < count; k++) {
        const fr = this.frameAt(row.s);
        const lat = count === 1 ? 0 : ((k / (count - 1)) * 2 - 1) * spread * fr.hw;
        this.itemBoxes.push({ row: ri, index: k, s: fr.s, lat, pos: this.pointAt(fr, lat, new THREE.Vector3(), 1.2) });
      }
    });
    this.hazards = (def.hazards || []).map(h => {
      const fr = this.frameAt(h.s);
      return { ...h, pos: this.pointAt(fr, (h.lat || 0) * fr.hw, new THREE.Vector3(), 0) };
    });
    // checkpoints (gate 0 = start/finish line)
    const spacing = 90;
    this.checkpointCount = Math.max(3, Math.round(this.length / spacing));
    this.checkpoints = [];
    for (let k = 0; k < this.checkpointCount; k++) this.checkpoints.push(k * this.length / this.checkpointCount);
  }

  // ---------------------------------------------------------------- AI profile
  _buildProfile() {
    const { N, ds, curv, hw } = this;
    const offset = new Float32Array(N), speed = new Float32Array(N);
    const A_LAT = 17, DECEL = 15;
    const at = (a, i) => a[((i % N) + N) % N];
    const ahead = Math.round(25 / ds);
    // wider smoothing for line offset
    const cs = new Float32Array(N);
    for (let i = 0; i < N; i++) { let s = 0; for (let j = -10; j <= 10; j++) s += at(curv, i + j); cs[i] = s / 21; }
    for (let i = 0; i < N; i++) {
      const o = -(cs[i] * 1.0 - 0.45 * at(cs, i + ahead)) * 38;
      offset[i] = clamp(o, -1, 1) * Math.max(0, hw[i] - 2.6);
    }
    for (let i = 0; i < N; i++) {
      const k = Math.max(Math.abs(at(curv, i)), Math.abs(cs[i]) * 0.8, 1e-4);
      speed[i] = Math.min(60, Math.sqrt((this.surfNames[this.surfIdx[i]] === 'ice' ? A_LAT * 0.6 : A_LAT) / k));
    }
    // the AI must carry speed over gaps (it never brakes into / across them)
    for (const g of this.gaps) for (let s = g.from - 45; s <= g.to + 12; s += ds) speed[Math.floor(this.wrapS(s) / ds) % N] = 60;
    for (let pass = 0; pass < 3; pass++) {
      for (let i = N * 2; i >= 0; i--) {
        const a = i % N, b = (i + 1) % N;
        speed[a] = Math.min(speed[a], Math.sqrt(speed[b] * speed[b] + 2 * DECEL * ds));
      }
    }
    this.profile = { offset, speed, curvature: cs };
  }

  // ---------------------------------------------------------------- meshes (browser)
  update(dt) { if (this.padTex) { this.padTex.offset.y -= dt * 0.9; if (this.padTex.offset.y < -64) this.padTex.offset.y += 64; } }

  dispose() { if (this.group) { disposeTree(this.group); this.group = null; } this.padTex = null; }

  /**
   * Build all track geometry for `theme` (theme.road palette). `groundH(x,z)` = terrain height, used for embankment skirts.
   * Returns a THREE.Group (also kept in this.group).
   */
  buildMeshes(theme, groundH = () => -100) {
    const R = theme.road;
    const group = new THREE.Group(); group.name = 'track';
    const L = this.length;
    const step = 0.75, M = Math.max(16, Math.round(L / step));
    const frames = [];
    for (let j = 0; j <= M; j++) frames.push(this.frameAt((j % M) * L / M, new Frame()));
    const KW = 0.9, WALL_H = R.wallHeight ?? 1.0;
    const V = () => new THREE.Vector3();
    const road = new Mesher(), walls = new Mesher(), skirt = new Mesher(), glow = new Mesher(), palCache = {};
    const up = new THREE.Vector3(0, 1, 0);
    const pt = (fr, lat, lift = 0) => this.pointAt(fr, lat, V(), lift);

    const rowOf = (fr) => {
      const hw = fr.hw, c = fr.corridor;
      const lats = [-hw - KW, -hw, -hw + 0.35, -hw + 0.65, -0.12, 0.12, hw - 0.65, hw - 0.35, hw, hw + KW];
      return {
        road: lats.map(l => pt(fr, l)),
        shL: [pt(fr, -c), pt(fr, -hw - KW)], shR: [pt(fr, hw + KW), pt(fr, c)],
        wl: [pt(fr, -c), pt(fr, -c, WALL_H), pt(fr, -c - 0.45, WALL_H), pt(fr, -c - 0.45)],
        wr: [pt(fr, c), pt(fr, c, WALL_H), pt(fr, c + 0.45, WALL_H), pt(fr, c + 0.45)],
      };
    };
    let prev = rowOf(frames[0]);
    const firstRow = prev;
    for (let j = 0; j < M; j++) {
      const fr = frames[j];
      const cur = j + 1 === M ? firstRow : rowOf(frames[j + 1]);
      const style = this.styleAt(fr.s);
      const sdAll = style !== 'default' ? R.styles?.[style] : null;
      const sd = sdAll && sdAll.deckA ? sdAll : null;                       // deck-type style (planks + rails + piles)
      const Rr = sdAll && !sdAll.deckA ? (palCache[style] ||= { ...R, ...sdAll }) : R;   // palette-override style (ice sheet, shallows...)
      const a = prev, b = cur;
      const gapNow = this.isGap(fr.s), gapNext = this.isGap(frames[j + 1].s);
      if (gapNow && gapNext) { prev = cur; continue; }                      // no road across a gap
      if (gapNext) this._gapFace(walls, b, fr.f, Rr);                       // broken road edge facing the gap
      if (gapNow) this._gapFace(walls, a, fr.f.clone().multiplyScalar(-1), Rr);
      if (sd) {
        const plank = (j & 1) ? sd.deckA : sd.deckB;
        const cols = [sd.edge, plank, sd.edge, plank, plank, plank, sd.edge, plank, sd.edge];
        // sd.glowEdge: [a, b] (or one colour) = emissive light strips along both road edges of a deck style (separate unlit mesh)
        const ge = sd.glowEdge ? (Array.isArray(sd.glowEdge) ? sd.glowEdge[((j / 3) | 0) & 1] : sd.glowEdge) : null;
        if (ge != null) { cols[0] = ge; cols[8] = ge; }
        for (let k = 0; k < 9; k++) (ge != null && (k === 0 || k === 8) ? glow : road).quad(a.road[k], a.road[k + 1], b.road[k], b.road[k + 1], cols[k], up);
        road.quad(a.shL[0], a.shL[1], b.shL[0], b.shL[1], sd.edge, up);
        road.quad(a.shR[0], a.shR[1], b.shR[0], b.shR[1], sd.edge, up);
      } else {
        const g = (j >> 2) & 1;
        const asph = g ? Rr.asphalt[1] : Rr.asphalt[0];
        const glowK = Rr.glowKerb;                                           // emissive kerbs (separate unlit mesh): [a, b]
        const kerb = ((j / 3) | 0) & 1 ? (glowK ? glowK[0] : Rr.kerb[0]) : (glowK ? glowK[1] : Rr.kerb[1]);
        const dash = g ? asph : Rr.center;
        const cols = [kerb, asph, Rr.line, asph, dash, asph, Rr.line, asph, kerb];
        for (let k = 0; k < 9; k++) (glowK && (k === 0 || k === 8) ? glow : road).quad(a.road[k], a.road[k + 1], b.road[k], b.road[k + 1], cols[k], up);
        const sc = Rr.shoulder[(j >> 1) & 1];
        road.quad(a.shL[0], a.shL[1], b.shL[0], b.shL[1], sc, up);
        road.quad(a.shR[0], a.shR[1], b.shR[0], b.shR[1], sc, up);
      }
      // walls (inner face, top, outer face)
      const wc = ((j / 6) | 0) & 1 ? Rr.wall[0] : Rr.wall[1];
      const wtop = Rr.wallTop ?? wc;
      const wcol = sd ? sd.rail : wc;
      const drop = sd ? (sd.drop ?? 0.6) : 0;          // fascia depth under the deck edge (style.drop overrides)
      const fakeNL = new THREE.Vector3(), fakeNR = new THREE.Vector3();
      fakeNL.copy(fr.r); fakeNR.copy(fr.r).multiplyScalar(-1);
      // left wall: road is on its right side -> inner face normal = +r ; right wall inner normal = -r
      walls.quad(a.wl[0], a.wl[1], b.wl[0], b.wl[1], wcol, fr.r);
      walls.quad(a.wl[1], a.wl[2], b.wl[1], b.wl[2], sd ? sd.railTop : wtop, up);
      walls.quad(a.wl[2], a.wl[3], b.wl[2], b.wl[3], wcol, fakeNR);
      walls.quad(a.wr[0], a.wr[1], b.wr[0], b.wr[1], wcol, fakeNR);
      walls.quad(a.wr[1], a.wr[2], b.wr[1], b.wr[2], sd ? sd.railTop : wtop, up);
      walls.quad(a.wr[2], a.wr[3], b.wr[2], b.wr[3], wcol, fr.r);
      if (drop) {
        const dl0 = a.wl[3].clone(), dl1 = b.wl[3].clone();
        walls.quad(dl0, dl0.clone().setY(dl0.y - drop), dl1, dl1.clone().setY(dl1.y - drop), sd.fascia, fakeNR);
        const dr0 = a.wr[3].clone(), dr1 = b.wr[3].clone();
        walls.quad(dr0, dr0.clone().setY(dr0.y - drop), dr1, dr1.clone().setY(dr1.y - drop), sd.fascia, fr.r);
      }
      // embankment skirts outside the wall (skipped over water / cliffs)
      if (!sd) {
        const sk = [];
        for (const [row, sgn] of [[a, -1], [b, -1], [a, 1], [b, 1]]) {
          const inner = sgn < 0 ? row.wl[3] : row.wr[3];
          const fr2 = row === a ? fr : frames[j + 1];
          const ox = inner.x + fr2.r.x * sgn * 7, oz = inner.z + fr2.r.z * sgn * 7;
          const H = groundH(ox, oz);
          const valid = H >= inner.y - 3.8;
          sk.push({ inner, outer: new THREE.Vector3(ox, Math.max(H - 0.4, inner.y - 3.5), oz), valid });
        }
        if (sk[0].valid && sk[1].valid) skirt.quad(sk[0].inner, sk[0].outer, sk[1].inner, sk[1].outer, Rr.skirt ?? Rr.shoulder[0], up.clone().add(fr.r.clone().multiplyScalar(-1)));
        if (sk[2].valid && sk[3].valid) skirt.quad(sk[2].inner, sk[2].outer, sk[3].inner, sk[3].outer, Rr.skirt ?? Rr.shoulder[0], up.clone().add(fr.r));
      }
      prev = cur;
    }
    const lambert = new THREE.MeshLambertMaterial({ vertexColors: true });
    const roadMesh = new THREE.Mesh(road.build(), lambert);
    roadMesh.receiveShadow = true; roadMesh.name = 'road';
    const wallMesh = new THREE.Mesh(walls.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }));
    wallMesh.castShadow = true; wallMesh.receiveShadow = true; wallMesh.name = 'walls';
    const skirtMesh = new THREE.Mesh(skirt.build(), lambert.clone());
    skirtMesh.receiveShadow = true; skirtMesh.name = 'skirt';
    group.add(roadMesh, wallMesh, skirtMesh);
    if (glow.triangles > 0) { const gm = new THREE.Mesh(glow.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false })); gm.name = 'glowKerb'; group.add(gm); }

    group.add(this._buildStartLine(theme));
    group.add(this._buildGantry(theme));
    const pads = this._buildPads(); if (pads) group.add(pads);
    const ramps = this._buildRamps(theme); if (ramps) group.add(ramps);
    const piles = this._buildPiles(theme, frames); if (piles) group.add(piles);
    this.group = group;
    return group;
  }

  /** Vertical broken-edge face of the road where a gap begins / ends. `row` = mesh row, `n` = outward normal. */
  _gapFace(mesh, row, n, Rr) {
    const p0 = row.road[0], p1 = row.road[9], d = 3.2;
    const col = Rr.gapEdge ?? Rr.wall[1];
    mesh.quad(p0, p1, new THREE.Vector3(p0.x, p0.y - d, p0.z), new THREE.Vector3(p1.x, p1.y - d, p1.z), col, n);
  }

  _buildStartLine() {
    const m = new Mesher();
    const hw = this.frameAt(0).hw, ncol = Math.max(4, Math.floor(hw * 2));
    const rows = 4, rowLen = 0.6, w = (hw * 2) / ncol;
    const up = new THREE.Vector3(0, 1, 0);
    const frs = []; for (let k = 0; k <= rows; k++) frs.push(this.frameAt(-rowLen * rows / 2 + k * rowLen));
    for (let r = 0; r < rows; r++) for (let c = 0; c < ncol; c++) {
      const l0 = -hw + c * w, l1 = l0 + w;
      const col = (r + c) & 1 ? 0x1a1a22 : 0xffffff;
      m.quad(this.pointAt(frs[r], l0, undefined, 0.02), this.pointAt(frs[r], l1, undefined, 0.02), this.pointAt(frs[r + 1], l0, undefined, 0.02), this.pointAt(frs[r + 1], l1, undefined, 0.02), col, up);
    }
    const mesh = new THREE.Mesh(m.build(), new THREE.MeshLambertMaterial({ vertexColors: true, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }));
    mesh.receiveShadow = true; mesh.name = 'startline';
    return mesh;
  }

  _buildGantry() {
    const fr = this.frameAt(0);
    const g = new THREE.Group(); g.name = 'gantry';
    const yaw = Math.atan2(fr.f.x, fr.f.z);
    const half = fr.corridor + 0.9;
    const m = new Mesher();
    for (const sgn of [-1, 1]) {
      m.box(0.9, 8.2, 0.9, 0xf4f1e6, { x: sgn * half, y: 4.1 });
      m.box(1.1, 0.5, 1.1, 0xe63946, { x: sgn * half, y: 0.25 });
      m.box(1.1, 0.5, 1.1, 0xe63946, { x: sgn * half, y: 7.9 });
    }
    m.box(half * 2 + 1.1, 1.4, 0.9, 0x23304a, { y: 7.6 });
    const mesh = new THREE.Mesh(m.build(), new THREE.MeshLambertMaterial({ vertexColors: true }));
    mesh.castShadow = true;
    g.add(mesh);
    const tex = bannerTexture();
    for (const dirn of [1, -1]) {
      const plane = new THREE.Mesh(new THREE.PlaneGeometry(half * 2 - 0.2, 1.25), new THREE.MeshBasicMaterial({ map: tex, toneMapped: false }));
      plane.position.set(0, 7.6, dirn * 0.47); if (dirn < 0) plane.rotation.y = Math.PI;
      g.add(plane);
    }
    g.position.copy(fr.pos); g.rotation.y = yaw;
    // keep the gantry level (banking at the line is ~0)
    return g;
  }

  _buildPads() {
    if (!this.pads.length) return null;
    const tex = this.padTex = padTexture();
    const pos = [], uv = [], idx = [];
    for (const p of this.pads) {
      const K = Math.max(2, Math.round(p.len / 0.75));
      const base = pos.length / 3;
      for (let k = 0; k <= K; k++) {
        const fr = this.frameAt(p.s0 + p.len * k / K);
        for (const [l, u] of [[p.l0, 0], [p.l1, 1]]) {
          const v = this.pointAt(fr, l, undefined, 0.04);
          pos.push(v.x, v.y, v.z); uv.push(u, (p.len * k / K) / 4);
        }
        if (k < K) { const a = base + k * 2; idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
      }
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
    g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
    g.setIndex(idx);
    const mat = new THREE.MeshBasicMaterial({ map: tex, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3, toneMapped: false });
    const mesh = new THREE.Mesh(g, mat); mesh.name = 'pads';
    return mesh;
  }

  _buildRamps(theme) {
    if (!this.ramps.length) return null;
    const m = new Mesher();
    const cA = theme.road.rampA ?? 0xffc233, cB = theme.road.rampB ?? 0xf08a1c, cSide = theme.road.rampSide ?? 0x8a4b1f;
    const up = new THREE.Vector3(0, 1, 0);
    for (const r of this.ramps) {
      const K = Math.max(2, Math.round(r.len / 0.75));
      const fr = [];
      for (let k = 0; k <= K; k++) fr.push(this.frameAt(r.s0 + r.len * k / K));
      const top = (k, l) => this.pointAt(fr[k], l, undefined, r.height * (k / K) + 0.02);
      const bot = (k, l) => this.pointAt(fr[k], l, undefined, 0.02);
      for (let k = 0; k < K; k++) {
        m.quad(top(k, r.l0), top(k, r.l1), top(k + 1, r.l0), top(k + 1, r.l1), k & 1 ? cA : cB, up);
        m.quad(bot(k, r.l0), top(k, r.l0), bot(k + 1, r.l0), top(k + 1, r.l0), cSide, fr[k].r.clone().multiplyScalar(-1));
        m.quad(bot(k, r.l1), top(k, r.l1), bot(k + 1, r.l1), top(k + 1, r.l1), cSide, fr[k].r);
      }
      m.quad(bot(K, r.l0), bot(K, r.l1), top(K, r.l0), top(K, r.l1), 0x4a3320, fr[K].f);
    }
    const mesh = new THREE.Mesh(m.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }));
    mesh.castShadow = true; mesh.receiveShadow = true; mesh.name = 'ramps';
    return mesh;
  }

  _buildPiles(theme, frames) {
    const m = new Mesher(); let any = false;
    const wood = 0x5a3d26, woodB = 0x7a5233;
    for (let j = 0; j < frames.length - 1; j += 8) {
      const fr = frames[j];
      const pst = theme.road.styles?.[this.styleAt(fr.s)];
      if (!pst?.deckA || pst.piles === false) continue;      // style.piles === false: deck without wooden piles / lamps (stone bridge, steel deck...)
      any = true;
      const yaw = Math.atan2(fr.f.x, fr.f.z);
      for (const sgn of [-1, 1]) {
        const x = fr.pos.x + fr.r.x * sgn * (fr.corridor - 0.5), z = fr.pos.z + fr.r.z * sgn * (fr.corridor - 0.5);
        const deck = this.heightAt(fr, sgn * (fr.corridor - 0.5));
        m.tube({ x, y: -6, z }, { x, y: deck - 0.2, z }, 0.42, 0.36, 8, wood);
        m.box(0.9, 0.18, 0.9, woodB, { x, y: deck - 0.55, z, ry: yaw });
      }
      m.box(fr.corridor * 2, 0.3, 0.5, woodB, { x: fr.pos.x, y: fr.pos.y - 0.45 + fr.tilt * 0, z: fr.pos.z, ry: yaw });
      if (((j / 8) | 0) % 3 === 0) {
        for (const sgn of [-1, 1]) {
          const x = fr.pos.x + fr.r.x * sgn * (fr.corridor + 0.3), z = fr.pos.z + fr.r.z * sgn * (fr.corridor + 0.3);
          const y = this.heightAt(fr, sgn * fr.corridor);
          m.tube({ x, y, z }, { x, y: y + 3.4, z }, 0.09, 0.09, 6, 0x3a3a44);
          m.sphere(0.3, 0xfff2a8, { x, y: y + 3.6, z });
        }
      }
    }
    if (!any) return null;
    const mesh = new THREE.Mesh(m.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }));
    mesh.castShadow = true; mesh.name = 'piles';
    return mesh;
  }
}

// ---------------------------------------------------------------- canvas textures
function bannerTexture() {
  const c = document.createElement('canvas'); c.width = 1024; c.height = 128;
  const x = c.getContext('2d');
  x.fillStyle = '#23304a'; x.fillRect(0, 0, 1024, 128);
  for (let i = 0; i < 2; i++) for (let r = 0; r < 4; r++) for (let k = 0; k < 6; k++) {
    x.fillStyle = (r + k) & 1 ? '#ffffff' : '#111119';
    x.fillRect((i ? 1024 - 6 * 21 : 0) + k * 21, r * 32, 21, 32);
  }
  x.font = 'bold 84px "Baloo 2","Fredoka","Trebuchet MS",system-ui,sans-serif';
  x.textAlign = 'center'; x.textBaseline = 'middle';
  x.lineWidth = 10; x.strokeStyle = '#0a0f1c'; x.strokeText('DRIFTWOOD GP', 512, 70);
  const gr = x.createLinearGradient(0, 20, 0, 110); gr.addColorStop(0, '#ffe066'); gr.addColorStop(1, '#ff7a1a');
  x.fillStyle = gr; x.fillText('DRIFTWOOD GP', 512, 70);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4;
  return t;
}

function padTexture() {
  const c = document.createElement('canvas'); c.width = 128; c.height = 128;
  const x = c.getContext('2d');
  const g = x.createLinearGradient(0, 0, 128, 0);
  g.addColorStop(0, '#12327a'); g.addColorStop(0.5, '#1b4fc4'); g.addColorStop(1, '#12327a');
  x.fillStyle = g; x.fillRect(0, 0, 128, 128);
  x.fillStyle = '#0b1f52'; x.fillRect(0, 0, 8, 128); x.fillRect(120, 0, 8, 128);
  // chevron pointing up (= forward along the road)
  x.beginPath(); x.moveTo(14, 112); x.lineTo(64, 40); x.lineTo(114, 112); x.lineTo(114, 78); x.lineTo(64, 6); x.lineTo(14, 78); x.closePath();
  const cg = x.createLinearGradient(0, 6, 0, 112); cg.addColorStop(0, '#fff6a8'); cg.addColorStop(1, '#ff9a1f');
  x.fillStyle = cg; x.fill();
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace;
  t.wrapS = THREE.ClampToEdgeWrapping; t.wrapT = THREE.RepeatWrapping; t.anisotropy = 8;
  return t;
}
