// Jungle theme ("Mossy Ruins"): dense mist-green jungle, overgrown stone ruins, rivers, dappled warm light.
// Track-specific data lives in the track def: terrain.river / terrain.lake / terrain.fall, scenery.clearZones, ruins/gates/bridges
// (see jungle_deco.js, which reads track.def.jungle).
import * as THREE from 'three';
import { registerTheme } from '../themes.js';
import { Mesher } from '../geo.js';
import { clamp, lerp, smoothstep } from '../../core/math.js';
import { decorateJungle } from './jungle_deco.js';

const hash3 = (x, y, z) => { const s = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return s - Math.floor(s); };

// ---------------------------------------------------------------- shared shape helpers
const _icoCache = new Map();
function icoGeo(detail, seed, amp = 0.35) {
  const key = detail + ':' + seed + ':' + amp;
  let g = _icoCache.get(key);
  if (g) return g;
  g = new THREE.IcosahedronGeometry(1, detail);
  const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) {
    const x = p.getX(i), y = p.getY(i), z = p.getZ(i);
    const k = 1 + (hash3(Math.round(x * 50) + seed, Math.round(y * 50), Math.round(z * 50)) - 0.5) * amp;
    p.setXYZ(i, x * k, y * k, z * k);
  }
  g.computeVertexNormals();
  _icoCache.set(key, g);
  return g;
}

/** Lumpy leafy blob with a 3-tone vertical gradient. pal = [dark, mid, light]. */
function blob(m, cx, cy, cz, rx, ry, rz, pal, detail = 1, seed = 0, rot = 0, amp = 0.35) {
  m.add(icoGeo(detail, seed, amp), { x: cx, y: cy, z: cz, sx: rx, sy: ry, sz: rz, ry: rot },
    (x, y) => (y > cy + ry * 0.3 ? pal[2] : y > cy - ry * 0.25 ? pal[1] : pal[0]));
}

function leaf(m, o, ang, len, rise, droop, w, col, S = 4) {
  const ca = Math.cos(ang), sa = Math.sin(ang);
  const P = (lx, ly, lz) => ({ x: o.x + lx * ca + lz * sa, y: o.y + ly, z: o.z - lx * sa + lz * ca });
  const rows = [];
  for (let j = 0; j <= S; j++) {
    const t = j / S, x = len * t, y = rise * t - droop * t * t;
    const hw = w * Math.sin(Math.PI * Math.min(1, t * 0.92 + 0.07));
    rows.push([P(x, y - hw * 0.3, hw), P(x, y, 0), P(x, y - hw * 0.3, -hw)]);
  }
  for (let j = 0; j < S; j++) {
    const a = rows[j], b = rows[j + 1];
    m.tri(a[0], a[1], b[1], col); m.tri(a[0], b[1], b[0], col);
    m.tri(a[1], a[2], b[2], col); m.tri(a[1], b[2], b[1], col);
  }
}

const GREEN_A = [0x2a6e34, 0x3c8f3e, 0x63b84c];
const GREEN_B = [0x1f6a3c, 0x2f8a46, 0x4fae55];
const GREEN_C = [0x3b7d2a, 0x55a238, 0x86cc54];
const BARK = [0x6a4a30, 0x7d5a3a];
const STONE = [0xa9a58d, 0x9b9780, 0xb5b097, 0x8f8c76];
const MOSS = [0x5f8a3e, 0x6f9a48, 0x7aa850];

function vine(m, x, y, z, len, col = 0x2f7a35, r = 0.05) {
  let px = x, py = y, pz = z;
  const n = 3;
  for (let k = 1; k <= n; k++) {
    const t = k / n, nx = x + Math.sin(t * 5 + x) * 0.25, nz = z + Math.cos(t * 4 + z) * 0.25, ny = y - len * t;
    m.tube({ x: px, y: py, z: pz }, { x: nx, y: ny, z: nz }, r, r * 0.8, 3, col);
    if (k % 2 === 1) m.tri({ x: nx, y: ny, z: nz }, { x: nx + 0.35, y: ny - 0.15, z: nz + 0.05 }, { x: nx + 0.05, y: ny - 0.4, z: nz + 0.3 }, 0x56b04a);
    px = nx; py = ny; pz = nz;
  }
}

// ---------------------------------------------------------------- builders
function buildCanopyTree() {
  const m = new Mesher();
  const pts = [{ x: 0, y: -0.2, z: 0 }, { x: 0.35, y: 3.4, z: 0.1 }, { x: 0.9, y: 6.8, z: 0 }, { x: 1.2, y: 9.8, z: -0.2 }];
  const rad = [0.95, 0.72, 0.55, 0.42];
  for (let i = 0; i < 3; i++) m.tube(pts[i], pts[i + 1], rad[i], rad[i + 1], 7, BARK[i & 1]);
  for (let k = 0; k < 4; k++) {        // buttress roots
    const a = k * 1.7 + 0.4;
    m.tube({ x: Math.cos(a) * 1.9, y: -0.15, z: Math.sin(a) * 1.9 }, { x: Math.cos(a) * 0.35, y: 2.2, z: Math.sin(a) * 0.35 }, 0.22, 0.12, 4, BARK[0]);
  }
  const cx = 1.2, cz = -0.2;
  blob(m, cx, 11.6, cz, 4.6, 2.0, 4.6, GREEN_A, 1, 1);
  for (let k = 0; k < 5; k++) {
    const a = k * 1.257 + 0.3, r = 4.3 + (k % 2) * 1.0;
    blob(m, cx + Math.cos(a) * r, 10.2 + (k % 3) * 0.55, cz + Math.sin(a) * r, 3.3, 1.4, 3.3, k % 2 ? GREEN_B : GREEN_A, 0, k + 3);
  }
  blob(m, cx + 0.6, 13.4, cz - 0.4, 2.8, 1.3, 2.8, GREEN_C, 0, 9);
  for (let k = 0; k < 2; k++) { const a = k * 3.1 + 0.9; vine(m, cx + Math.cos(a) * 4.8, 10.3, cz + Math.sin(a) * 4.8, 4.5 + k * 2); }
  return m.build();
}

function buildSlimTree() {
  const m = new Mesher();
  const pts = [{ x: 0, y: -0.2, z: 0 }, { x: -0.3, y: 4.5, z: 0.2 }, { x: 0.2, y: 9, z: 0 }, { x: 0.5, y: 13.6, z: -0.3 }];
  const rad = [0.5, 0.38, 0.3, 0.22];
  for (let i = 0; i < 3; i++) m.tube(pts[i], pts[i + 1], rad[i], rad[i + 1], 6, BARK[(i + 1) & 1]);
  blob(m, 0.5, 14.4, -0.3, 2.6, 1.6, 2.6, GREEN_C, 0, 4);
  blob(m, -1.6, 13.0, 0.6, 1.9, 1.1, 1.9, GREEN_B, 0, 5);
  blob(m, 2.0, 12.6, -1.2, 1.9, 1.1, 1.9, GREEN_A, 0, 6);
  blob(m, 0.4, 11.4, 1.8, 1.7, 1.0, 1.7, GREEN_B, 0, 7);
  vine(m, -1.0, 12.5, 0.9, 5.5);
  return m.build();
}

function buildBamboo() {
  const m = new Mesher();
  const cols = [0x93bf45, 0x7fa83a, 0xa6cf55];
  for (let k = 0; k < 4; k++) {
    const a = (k / 4) * Math.PI * 2 + (k % 2) * 0.4, r = 0.35 + (k % 3) * 0.25, h = 7 + (k * 37 % 5);
    const bx = Math.cos(a) * r, bz = Math.sin(a) * r, lean = 0.5 + (k % 3) * 0.3;
    const top = { x: bx + Math.cos(a) * lean, y: h, z: bz + Math.sin(a) * lean };
    const mid = { x: bx + Math.cos(a) * lean * 0.3, y: h * 0.5, z: bz + Math.sin(a) * lean * 0.3 };
    m.tube({ x: bx, y: -0.1, z: bz }, mid, 0.17, 0.15, 4, cols[k % 3]);
    m.tube(mid, top, 0.15, 0.1, 4, cols[(k + 1) % 3]);
    for (const t of [0.3, 0.65]) m.cyl(0.19, 0.19, 0.07, 4, 0x5c7a28, { x: bx + (top.x - bx) * t, y: h * t, z: bz + (top.z - bz) * t });
    blob(m, top.x, top.y + 0.2, top.z, 0.9, 0.55, 0.9, GREEN_C, 0, k);
  }
  return m.build();
}

function buildFern() {
  const m = new Mesher();
  const cols = [0x2f8a3a, 0x3fa044, 0x57b94d];
  for (let k = 0; k < 7; k++) leaf(m, { x: 0, y: 0.1, z: 0 }, (k / 7) * Math.PI * 2 + (k % 2) * 0.2, 1.7 + (k % 3) * 0.3, 0.7 + (k % 2) * 0.3, 1.0 + (k % 3) * 0.2, 0.3, cols[k % 3], 2);
  return m.build();
}

function buildGiantLeaf() {
  const m = new Mesher();
  const cols = [0x2a8a43, 0x35a34d, 0x4cba55];
  for (let k = 0; k < 4; k++) {
    const a = k * 1.65 + 0.3, lean = 0.9 + (k % 2) * 0.5, h = 2.1 + (k % 3) * 0.6;
    const bx = Math.cos(a) * 0.3, bz = Math.sin(a) * 0.3, tx = bx + Math.cos(a) * lean, tz = bz + Math.sin(a) * lean;
    m.tube({ x: bx, y: 0, z: bz }, { x: tx, y: h, z: tz }, 0.07, 0.05, 4, 0x4f8a3a);
    // heart-shaped blade, tilted outward and drooping at the tip
    const dx = Math.cos(a), dz = Math.sin(a), px = -dz, pz = dx, L = 1.9 + (k % 2) * 0.5, W = 1.25 + (k % 3) * 0.25;
    const at = (f, s, drop) => ({ x: tx + dx * f * L + px * s * W, y: h + 0.35 - drop, z: tz + dz * f * L + pz * s * W });
    const base = at(0, 0, 0), tip = at(1, 0, 0.8);
    const l1 = at(0.15, -1, 0.1), l2 = at(0.55, -1, 0.35), l3 = at(0.85, -0.45, 0.6);
    const r1 = at(0.15, 1, 0.1), r2 = at(0.55, 1, 0.35), r3 = at(0.85, 0.45, 0.6);
    const c = cols[k % 3];
    m.tri(base, l1, l2, c); m.tri(base, l2, at(0.5, 0, 0.2), c); m.tri(at(0.5, 0, 0.2), l2, l3, c); m.tri(at(0.5, 0, 0.2), l3, tip, c);
    m.tri(base, at(0.5, 0, 0.2), r2, cols[(k + 1) % 3]); m.tri(base, r2, r1, cols[(k + 1) % 3]); m.tri(at(0.5, 0, 0.2), tip, r3, cols[(k + 1) % 3]); m.tri(at(0.5, 0, 0.2), r3, r2, cols[(k + 1) % 3]);
  }
  return m.build();
}

function buildBush(flowers) {
  return () => {
    const m = new Mesher();
    blob(m, 0, 0.55, 0, 1.4, 0.9, 1.3, GREEN_C, 1, 3);
    blob(m, 1.0, 0.4, 0.3, 0.9, 0.65, 0.85, GREEN_A, 0, 7);
    blob(m, -0.9, 0.35, -0.4, 0.8, 0.6, 0.8, GREEN_B, 0, 2);
    if (flowers) {
      const cols = [0xff5fa0, 0xff9a3c, 0xffd23f, 0xff5fa0, 0xffffff];
      for (let k = 0; k < 5; k++) {
        const a = k * 1.3, r = 0.6 + (k % 3) * 0.35;
        m.add(icoGeo(0, 11), { x: Math.cos(a) * r, y: 0.95 + (k % 2) * 0.25, z: Math.sin(a) * r * 0.9, s: 0.2 }, cols[k % 5]);
      }
    }
    return m.build();
  };
}

function buildPalm() {
  const m = new Mesher();
  const segs = 6, H = 5.6;
  const pts = [];
  for (let i = 0; i <= segs; i++) { const t = i / segs; pts.push({ x: 1.1 * t * t, y: H * t, z: 0.2 * t }); }
  for (let i = 0; i < segs; i++) m.tube(pts[i], pts[i + 1], 0.26 - i * 0.025, 0.26 - (i + 1) * 0.025, 5, i & 1 ? 0x7a5a38 : 0x8d6a42);
  const top = pts[segs];
  for (let k = 0; k < 8; k++) leaf(m, { x: top.x, y: top.y + 0.1, z: top.z }, (k / 8) * Math.PI * 2, 2.9, 0.9 + (k % 2) * 0.4, 1.6 + (k % 3) * 0.4, 0.5, [0x2f8a3c, 0x45a548, 0x5cb852][k % 3]);
  return m.build();
}

function buildBoulder() {
  const m = new Mesher();
  const shade = (base, hi) => (x, y) => (y > 0.55 ? hi : base);
  m.add(icoGeo(1, 21, 0.5), { x: 0, y: 0.6, z: 0, sx: 1.8, sy: 1.2, sz: 1.5, ry: 0.4 }, shade(0x8a8f7c, 0x6c9a48));
  m.add(icoGeo(1, 25, 0.5), { x: 1.6, y: 0.35, z: 0.7, sx: 1.0, sy: 0.75, sz: 0.95, ry: 1.1 }, shade(0x7d8272, 0x74a14c));
  m.add(icoGeo(0, 29, 0.5), { x: -1.3, y: 0.3, z: -0.8, sx: 0.8, sy: 0.6, sz: 0.8 }, shade(0x969a86, 0x6c9a48));
  return m.build();
}

function stoneBlock(m, w, h, d, x, y, z, ry, seed, mossy = 0.3) {
  const moss = hash3(seed, 3, 7) < mossy;
  m.box(w, h, d, STONE[(seed * 7) % 4 | 0], { x, y, z, ry });
  if (moss) m.box(w * 0.96, 0.18, d * 0.96, MOSS[seed % 3 | 0], { x, y: y + h / 2 + 0.02, z, ry });
}

function buildPillar() {
  const m = new Mesher();
  stoneBlock(m, 2.2, 0.5, 2.2, 0, 0.25, 0, 0, 1, 0.5);
  for (let i = 0; i < 4; i++) m.cyl(0.78 - i * 0.02, 0.84 - i * 0.02, 0.95, 8, STONE[i & 3], { x: 0, y: 0.95 + i * 0.95, z: 0, ry: i * 0.4 });
  m.cone(0.8, 0.9, 6, MOSS[1], { y: 4.8, ry: 0.6 });       // broken, mossy top
  vine(m, 0.7, 4.4, 0.2, 3.0); vine(m, -0.5, 3.8, -0.6, 2.2);
  // fallen drum
  m.cyl(0.8, 0.8, 1.2, 8, STONE[2], { x: 2.3, y: 0.78, z: 0.6, rz: Math.PI / 2, ry: 0.7 });
  m.add(icoGeo(0, 4, 0.4), { x: 2.3, y: 1.5, z: 0.5, sx: 0.8, sy: 0.25, sz: 0.5 }, MOSS[0]);
  return m.build();
}

function buildRuinWall() {
  const m = new Mesher();
  for (let i = 0; i < 5; i++) stoneBlock(m, 1.4, 1.05, 1.1, -3 + i * 1.5, 0.52, 0, 0, i + 3, 0.5);
  for (let i = 0; i < 3; i++) stoneBlock(m, 1.4, 1.0, 1.1, -2.2 + i * 1.5, 1.55, 0.02, 0, i + 11, 0.7);
  stoneBlock(m, 1.4, 0.9, 1.1, -0.7, 2.55, 0, 0.05, 17, 0.8);
  m.add(icoGeo(0, 3, 0.5), { x: 3.4, y: 0.35, z: 1.2, sx: 0.9, sy: 0.5, sz: 0.8 }, STONE[1]);
  vine(m, -1.5, 2.9, 0.6, 2.8);
  blob(m, 1.3, 2.1, 0.2, 1.1, 0.4, 0.8, GREEN_B, 0, 5);
  return m.build();
}

function buildSteps() {
  const m = new Mesher();
  for (let i = 0; i < 5; i++) { m.box(4.6 - i * 0.2, 0.36, 1.1, STONE[i & 3], { x: 0, y: 0.18 + i * 0.36, z: -i * 0.8 }); if (i % 2) m.box(4.4 - i * 0.2, 0.08, 1.0, MOSS[i % 3], { x: 0, y: 0.38 + i * 0.36, z: -i * 0.8 }); }
  m.box(1.0, 1.2, 1.0, STONE[0], { x: -2.6, y: 0.6, z: 0.2 }); m.box(1.0, 1.2, 1.0, STONE[0], { x: 2.6, y: 0.6, z: 0.2 });
  m.cone(0.7, 0.5, 4, MOSS[0], { x: -2.6, y: 1.45, z: 0.2, ry: 0.8 }); m.cone(0.7, 0.5, 4, MOSS[0], { x: 2.6, y: 1.45, z: 0.2, ry: 0.8 });
  return m.build();
}

function buildTotem() {
  const m = new Mesher();
  const cols = [0xb1ab90, 0x2fb5a8, 0xe0a13a, 0xc95a3a, 0xb1ab90];
  let y = 0;
  for (let i = 0; i < 5; i++) {
    const h = i === 4 ? 0.7 : 0.8;
    m.box(1.15 - (i === 4 ? 0.3 : 0), h, 1.15 - (i === 4 ? 0.3 : 0), cols[i], { y: y + h / 2, ry: i * 0.12 });
    if (i > 0 && i < 4) { m.box(0.34, 0.2, 0.1, 0x241a10, { x: -0.25, y: y + h * 0.6, z: 0.6, ry: i * 0.12 }); m.box(0.34, 0.2, 0.1, 0x241a10, { x: 0.25, y: y + h * 0.6, z: 0.6, ry: i * 0.12 }); m.box(0.5, 0.12, 0.1, 0x241a10, { y: y + h * 0.25, z: 0.6, ry: i * 0.12 }); }
    y += h;
  }
  m.cone(0.6, 0.8, 4, 0x2fb5a8, { y: y + 0.4, ry: 0.78 });
  m.box(1.5, 0.3, 1.5, STONE[1], { y: 0.12 });
  return m.build();
}

function buildChevron() {
  const m = new Mesher();
  m.tube({ x: -0.9, y: 0, z: 0 }, { x: -0.9, y: 1.7, z: 0 }, 0.09, 0.09, 5, 0x6a4a30);
  m.tube({ x: 0.9, y: 0, z: 0 }, { x: 0.9, y: 1.7, z: 0 }, 0.09, 0.09, 5, 0x6a4a30);
  m.box(2.7, 1.45, 0.14, 0xf2a23a, { y: 2.05 });
  m.box(2.8, 0.12, 0.18, 0x6a4a30, { y: 2.84 }); m.box(2.8, 0.12, 0.18, 0x6a4a30, { y: 1.28 });
  m.box(1.2, 0.2, 0.17, 0x3a2414, { x: 0.15, y: 2.32, z: 0.01, rz: -0.8 });
  m.box(1.2, 0.2, 0.17, 0x3a2414, { x: 0.15, y: 1.78, z: 0.01, rz: 0.8 });
  blob(m, -1.2, 2.9, 0.1, 0.5, 0.25, 0.4, GREEN_A, 0, 2);
  return m.build();
}

function buildReeds() {
  const m = new Mesher();
  for (let k = 0; k < 5; k++) {
    const a = k * 2.4, r = 0.2 + (k % 4) * 0.22, h = 1.3 + (k % 3) * 0.5;
    const bx = Math.cos(a) * r, bz = Math.sin(a) * r;
    m.tube({ x: bx, y: 0, z: bz }, { x: bx + Math.cos(a) * 0.4, y: h, z: bz + Math.sin(a) * 0.4 }, 0.05, 0.02, 3, k % 2 ? 0x5fa545 : 0x77bd52);
    if (k % 3 === 0) m.cone(0.09, 0.3, 4, 0x6b4a2c, { x: bx + Math.cos(a) * 0.4, y: h, z: bz + Math.sin(a) * 0.4 });
  }
  return m.build();
}

function buildLily() {
  const m = new Mesher();
  for (let k = 0; k < 4; k++) { const a = k * 1.9; m.cyl(0.55, 0.55, 0.03, 7, k % 2 ? 0x3f9a45 : 0x55b24c, { x: Math.cos(a) * (0.9 + k * 0.4), y: 0, z: Math.sin(a) * (0.9 + k * 0.4) }); }
  m.cone(0.2, 0.3, 5, 0xff7fb4, { x: 0.1, y: 0.17, z: 0.1 });
  return m.build();
}

// ---------------------------------------------------------------- terrain
const _c1 = new THREE.Color(), _c2 = new THREE.Color();
function distSeg(px, pz, ax, az, bx, bz) {
  const dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz || 1;
  const t = clamp(((px - ax) * dx + (pz - az) * dz) / l2, 0, 1);
  return Math.hypot(px - ax - dx * t, pz - az - dz * t);
}

export function riverDist(x, z, pts) {
  let d = 1e9;
  for (let i = 0; i < pts.length - 1; i++) d = Math.min(d, distSeg(x, z, pts[i][0], pts[i][1], pts[i + 1][0], pts[i + 1][1]));
  return d;
}

const WATER_LEVEL = -0.6;

export const jungle = registerTheme({
  id: 'jungle',
  name: 'Mossy Jungle',
  sky: {
    top: 0x3b95ad, mid: 0x86c9b0, horizon: 0xcfe7bb, bottom: 0xa7cf9c,
    sunDir: [-0.32, 0.8, 0.28], sunColor: 0xfff0b0, sunSize: 0.9995,
    clouds: { count: 7, minY: 150, maxY: 260, color: 0xf3fff0, shade: 0xcfe6d2 },
  },
  fog: { color: 0xa5d1a6, near: 42, far: 290 },
  light: {
    sun: { color: 0xffe6b0, intensity: 2.8 },
    hemi: { sky: 0xb9e6cf, ground: 0x4b7a30, intensity: 1.3 },
    shadow: { extent: 64 },
  },
  road: {
    asphalt: [0xa28a60, 0xaa9266], line: 0xe9e0c2, center: 0xc4ae7c,
    kerb: [0xe2dcc0, 0x5f9a46], wall: [0xaaa68e, 0x7d9c5c], wallTop: 0xc9c4a8, wallHeight: 1.0,
    shoulder: [0x5f8a3a, 0x567f34], skirt: 0x4d7230,
    rampA: 0xd9b36a, rampB: 0x9b7440, rampSide: 0x4f3a22,
    styles: {
      bridge: { deckA: 0xb3ae96, deckB: 0xa29d86, edge: 0xcbc5a8, rail: 0x9eb072, railTop: 0xc9c4a8, fascia: 0x8a8670, piles: false },
    },
  },
  terrain: {
    cell: 5,
    pad: 70,
    height(x, z, env) {
      const T = env.track.def.terrain || {};
      const sd = env.sdf(x, z);
      let h = 1.5 + (env.fbm(x * 0.017 + 4, z * 0.017 - 9, 4) - 0.5) * 8 + (env.fbm(x * 0.06, z * 0.06, 2) - 0.5) * 1.6;
      h = Math.max(h, 0.45);
      // surrounding jungle mountains (hide the horizon, hold the fog)
      const ring = smoothstep(78, 6, sd);
      h += ring * (20 + 34 * env.fbm(x * 0.012 + 20, z * 0.012, 3));
      // waterfall cliff + plateau
      const F = T.fall;
      if (F) {
        const u = F.z0 - z, v = x - F.x;                       // u: distance north of the pool's cliff foot, v: across
        const mask = 1 - smoothstep(F.w * 1.15, F.w * 2.3, Math.abs(v) + (env.fbm(x * 0.04, z * 0.04, 2) - 0.5) * 14);
        const top = F.height + (env.fbm(x * 0.06, z * 0.06, 3) - 0.5) * 4.0;
        const rise = smoothstep(0, F.ramp ?? 14, u);
        const plateau = lerp(h, top, rise);
        h = lerp(h, Math.max(h, plateau), mask * smoothstep(-6, 2, u));
        // upper river bed on the plateau, reaching the lip
        const chan = (1 - smoothstep(F.w * 0.5, F.w * 0.5 + 5, Math.abs(v))) * smoothstep((F.ramp ?? 14) - 2, (F.ramp ?? 14) + 4, u);
        h = lerp(h, F.height - 1.6, chan * 0.95);
      }
      // river + pools
      if (T.river) {
        const dr = riverDist(x, z, T.river.pts);
        const w = T.river.w ?? 8;
        h = lerp(h, -3.2, 1 - smoothstep(w * 0.5, w * 0.5 + 7, dr));
      }
      for (const L of [].concat(T.lake || [], T.pool || [])) {
        const d = Math.hypot(x - L.at[0], z - L.at[1]) + (env.fbm(x * 0.05, z * 0.05, 2) - 0.5) * 6 - L.r;
        h = lerp(h, -3.6, 1 - smoothstep(-3, 9, d));
      }
      return h;
    },
    color(x, h, z, env, c) {
      const hf = jungle.terrain.height;
      const slope = Math.hypot(hf(x + 5, z, env) - hf(x - 5, z, env), hf(x, z + 5, env) - hf(x, z - 5, env)) / 10;
      const n1 = env.fbm(x * 0.045 + 5, z * 0.045 + 2, 3);
      const patch = env.noise(x * 0.28, z * 0.28);
      c.set(0x2f6a2c).lerp(_c1.set(0x4f8a34), smoothstep(0.35, 0.7, n1));
      c.lerp(_c1.set(0x6b5a34), smoothstep(0.62, 0.8, env.fbm(x * 0.03 - 8, z * 0.03, 3)) * 0.55);   // leaf litter / dirt
      if (h > 9) c.lerp(_c1.set(0x6f8a60), smoothstep(9, 20, h) * 0.8);
      if (h > 30) c.lerp(_c1.set(0x9aa58a), smoothstep(30, 44, h) * 0.5);
      if (h < 0.55) c.lerp(_c1.set(0x6e6a40), smoothstep(0.55, -0.3, h) * 0.8);                   // wet banks
      if (h < -0.7) c.lerp(_c1.set(0x486b57), clamp((-0.7 - h) / 2, 0, 1));                        // river bed
      if (slope > 0.22) {   // rock faces with mossy streaks
        const streak = env.noise(x * 0.9, z * 0.12 + x * 0.05);
        c.lerp(_c1.set(streak > 0.6 ? 0x6a8a52 : streak > 0.3 ? 0x8b9082 : 0x6d7468), smoothstep(0.22, 0.8, slope) * 0.95);
      }
      // dappled sun patches
      const dap = smoothstep(0.55, 0.78, patch);
      c.multiplyScalar(0.84 + 0.34 * dap);
      if (dap > 0.01) c.lerp(_c2.set(0xdde68a), 0.12 * dap);
    },
  },
  water: { level: WATER_LEVEL, shallow: 0x79d6a6, deep: 0x1f6e68, foam: 0xe6fff0 },
  props: [
    { kind: 'canopy', per100: 7.5, off: [4.5, 46], scale: [1.0, 1.65], minH: 0.3, gap: 7.5, clear: 5, sink: -0.2, tilt: 0.05 },
    { kind: 'slim', per100: 10, off: [3.6, 42], scale: [0.85, 1.35], minH: 0.3, gap: 4.5, clear: 3.6, sink: -0.2, tilt: 0.07 },
    { kind: 'bamboo', per100: 4, off: [4, 32], scale: [0.9, 1.4], minH: 0.3, gap: 5, clear: 3.8, sink: -0.1, tilt: 0.04 },
    { kind: 'palm', per100: 3.5, off: [3.5, 26], scale: [0.9, 1.3], minH: 0.3, gap: 5, clear: 3.2, sink: -0.2, tilt: 0.1 },
    { kind: 'fern', per100: 29, off: [2.0, 16], scale: [0.9, 1.7], minH: 0.2, gap: 2.1, clear: 1.7, sink: -0.05, bias: 1.1 },
    { kind: 'giantleaf', per100: 12, off: [2.4, 24], scale: [0.9, 1.5], minH: 0.2, gap: 3.4, clear: 3.2, sink: -0.05 },
    { kind: 'bush', per100: 7, off: [2.4, 24], scale: [0.8, 1.5], minH: 0.3, gap: 3, clear: 2.3, sink: -0.1 },
    { kind: 'flowerbush', per100: 3.5, off: [2.6, 18], scale: [0.9, 1.4], minH: 0.3, gap: 4, clear: 2.4, sink: -0.1 },
    { kind: 'boulder', per100: 3.2, off: [3, 40], scale: [0.8, 2.0], minH: 0.2, gap: 6, clear: 3, sink: -0.25 },
    { kind: 'pillar', per100: 2.0, off: [5, 34], scale: [0.9, 1.3], minH: 0.3, gap: 12, clear: 4.4, sink: -0.1, tilt: 0.1 },
    { kind: 'ruinwall', per100: 1.8, off: [5, 30], scale: [0.9, 1.3], minH: 0.3, gap: 12, clear: 4.6, sink: -0.1, faceTrack: true },
    { kind: 'steps', per100: 0.8, off: [6, 24], scale: [1.0, 1.4], minH: 0.3, gap: 20, clear: 5, sink: -0.1, faceTrack: true },
    { kind: 'totem', per100: 1.2, off: [3.4, 14], scale: [0.9, 1.25], minH: 0.3, gap: 24, clear: 3.2, sink: -0.1, faceTrack: true },
    { kind: 'reeds', per100: 14, off: [8, 70], scale: [0.9, 1.5], minH: -1.0, maxH: 0.45, gap: 2.4, clear: 3, fixedY: WATER_LEVEL - 0.1 },
    { kind: 'lily', per100: 18, off: [8, 70], scale: [0.9, 1.5], minH: -3, maxH: -0.8, gap: 3, clear: 3, fixedY: WATER_LEVEL + 0.03 },
  ],
  builders: {
    canopy: { make: buildCanopyTree, doubleSided: true },
    slim: { make: buildSlimTree, doubleSided: true },
    bamboo: { make: buildBamboo, cast: false },
    palm: { make: buildPalm, doubleSided: true, cast: false },
    fern: { make: buildFern, doubleSided: true, cast: false },
    giantleaf: { make: buildGiantLeaf, doubleSided: true, cast: false },
    bush: { make: buildBush(false), cast: false }, flowerbush: { make: buildBush(true), cast: false },
    boulder: buildBoulder, pillar: buildPillar, ruinwall: buildRuinWall, steps: buildSteps, totem: buildTotem, chevron: buildChevron,
    reeds: { make: buildReeds, cast: false }, lily: { make: buildLily, cast: false },
  },
  decorate: decorateJungle,
});
