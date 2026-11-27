// Theme registry + the `beach` theme. To add a theme (jungle, night, volcano, ice, reef):
//
//   import { registerTheme } from './themes.js';
//   registerTheme({ id: 'jungle', sky:{...}, fog:{...}, light:{...}, road:{...}, terrain:{ cell, height(x,z,env), color(x,h,z,env,Color) },
//                   water: {...}|null, props:[rules], builders:{ kind: () => BufferGeometry }, decorate?(ctx) });
//
// Theme shape (all colours are sRGB hex numbers):
//   sky     { top, mid, horizon, bottom, sunDir:[x,y,z], sunColor, sunSize, clouds:{count,minY,maxY,color,shade}|null }
//   fog     { color, near, far }
//   light   { sun:{color,intensity}, hemi:{sky,ground,intensity}, shadow:{extent} }
//   road    { asphalt:[a,b], line, center, kerb:[a,b], wall:[a,b], wallTop?, wallHeight, shoulder:[a,b], skirt,
//             rampA, rampB, rampSide, styles:{ name:{ deckA, deckB, edge, rail, railTop, fascia } } }
//   terrain { cell, pad, height(x,z,env)->metres, color(x,h,z,env,THREE.Color) }
//             env = { track, noise(x,z), fbm(x,z,oct), sdf(x,z) (land>0, from track.def.terrain island/bays), duneScale, level }
//   water   { level, shallow, deep, foam } | null
//   props   [{ kind, per100, off:[min,max] metres beyond the corridor edge, sides?, minH, maxH, minSd, maxSd, scale:[a,b],
//              tilt, gap, clear, faceTrack, sink, fixedY, bias }]   density rules; per100 = instances per 100 m of track
//   builders { kind: () => BufferGeometry   |   { make(), glow?(), doubleSided?, cast?, unlit? } }   vertex-coloured, built with Mesher;
//             glow() = second geometry drawn unlit (emissive lamps / windows) with the same instance transforms
//   decorate (optional) ({ group, track, field, theme, rng, Mesher }) for anything bespoke
//             may return an updater fn(dt, time, camera, focus) (or an array of them / objects with update) called every frame
//   terrain.post?(x, z, h, env, i, d) -> h   final height tweak (carve rivers...); env.grid = nearest-sample spatial hash; water.build?(ctx) -> Object3D custom water
//   see track/kit.js (road-aligned shells/strips, lava / ripple / aurora shaders, ambient particles) and track/hazards.js (lava_burst, penguin_cross)
import * as THREE from 'three';
import { clamp, smoothstep } from '../core/math.js';
import { Mesher } from './geo.js';

const THEMES = new Map();
export function registerTheme(theme) { THEMES.set(theme.id, theme); return theme; }
export function getTheme(id) { return THEMES.get(id) || THEMES.get('beach'); }
export function themeIds() { return [...THEMES.keys()]; }

// ---------------------------------------------------------------- prop builders (beach)
const hash3 = (x, y, z) => { const s = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return s - Math.floor(s); };

function leaf(m, o, ang, len, rise, droop, w, col) {
  const ca = Math.cos(ang), sa = Math.sin(ang), S = 5;
  const P = (lx, ly, lz) => ({ x: o.x + lx * ca + lz * sa, y: o.y + ly, z: o.z - lx * sa + lz * ca });
  const rows = [];
  for (let j = 0; j <= S; j++) {
    const t = j / S, x = len * t, y = rise * t - droop * t * t;
    const hw = w * Math.sin(Math.PI * Math.min(1, t * 0.92 + 0.07));
    rows.push([P(x, y - hw * 0.28, hw), P(x, y, 0), P(x, y - hw * 0.28, -hw)]);
  }
  for (let j = 0; j < S; j++) {
    const a = rows[j], b = rows[j + 1];
    m.tri(a[0], a[1], b[1], col); m.tri(a[0], b[1], b[0], col);
    m.tri(a[1], a[2], b[2], col); m.tri(a[1], b[2], b[1], col);
  }
}

function buildPalm() {
  const m = new Mesher();
  const segs = 6, H = 7.0, bend = 1.4;
  const pts = [];
  for (let i = 0; i <= segs; i++) { const t = i / segs; pts.push({ x: bend * t * t, y: H * t, z: 0 }); }
  for (let i = 0; i < segs; i++) m.tube(pts[i], pts[i + 1], 0.34 - i * 0.03, 0.34 - (i + 1) * 0.03, 5, i & 1 ? 0x8a5a2e : 0xa0703c);
  const top = pts[segs];
  const greens = [0x3e9c45, 0x2f8a3c, 0x57b24b];
  const N = 8;
  for (let k = 0; k < N; k++) {
    const a = (k / N) * Math.PI * 2 + (k % 2) * 0.15;
    const droop = 1.9 + (k % 3) * 0.5;
    leaf(m, { x: top.x, y: top.y + 0.15, z: top.z }, a, 3.7, 1.0 + (k % 2) * 0.5, droop, 0.62, greens[k % 3]);
  }
  for (let k = 0; k < 2; k++) {
    const a = k * 3.1;
    m.sphere(0.24, 0x5b3a1e, { x: top.x + Math.cos(a) * 0.35, y: top.y - 0.25, z: top.z + Math.sin(a) * 0.35 }, 5, 4);
  }
  return m.build();
}

function jitterIco(detail, amp, seed) {
  const g = new THREE.IcosahedronGeometry(1, detail);
  const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) {
    const x = p.getX(i), y = p.getY(i), z = p.getZ(i);
    const k = 1 + (hash3(Math.round(x * 50) + seed, Math.round(y * 50), Math.round(z * 50)) - 0.5) * amp;
    p.setXYZ(i, x * k, y * k, z * k);
  }
  g.computeVertexNormals();
  return g;
}

function buildRock() {
  const m = new Mesher();
  const shade = (base, hi) => (x, y) => (y > 0.35 ? hi : base);
  m.add(jitterIco(1, 0.5, 1), { x: 0, y: 0.55, z: 0, sx: 1.7, sy: 1.1, sz: 1.4, ry: 0.4 }, shade(0x8d8780, 0xb2aca2));
  m.add(jitterIco(1, 0.5, 5), { x: 1.5, y: 0.3, z: 0.6, sx: 0.9, sy: 0.7, sz: 0.9, ry: 1.1 }, shade(0x7f7a74, 0xa49e95));
  m.add(jitterIco(0, 0.5, 9), { x: -1.2, y: 0.25, z: -0.8, sx: 0.7, sy: 0.55, sz: 0.7 }, shade(0x938d86, 0xb8b2a8));
  return m.build();
}

function buildBush() {
  const m = new Mesher();
  m.add(jitterIco(1, 0.35, 3), { x: 0, y: 0.5, z: 0, sx: 1.3, sy: 0.85, sz: 1.2 }, (x, y) => (y > 0.7 ? 0x62b84e : 0x3f9440));
  m.add(jitterIco(0, 0.3, 7), { x: 1.0, y: 0.35, z: 0.3, sx: 0.8, sy: 0.6, sz: 0.8 }, (x, y) => (y > 0.5 ? 0x74c75a : 0x4aa044));
  m.add(jitterIco(0, 0.3, 2), { x: -0.8, y: 0.3, z: -0.4, sx: 0.7, sy: 0.55, sz: 0.7 }, 0x4aa044);
  return m.build();
}

function buildHut() {
  const m = new Mesher();
  const wood = 0xb98650, wall = 0xefd49b, thatch = 0xc9a23a, thatchD = 0xa9801f;
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) m.tube({ x: sx * 1.8, y: -0.1, z: sz * 1.8 }, { x: sx * 1.8, y: 1.1, z: sz * 1.8 }, 0.17, 0.17, 6, wood);
  m.box(4.4, 0.25, 4.4, wood, { y: 1.1 });
  m.box(3.5, 1.9, 3.5, wall, { y: 2.15 });
  m.box(0.9, 1.4, 0.1, 0x5a3a22, { x: 0, y: 1.95, z: 1.78 });
  m.box(0.8, 0.7, 0.1, 0x35b6c9, { x: 1.05, y: 2.5, z: 1.78 });
  m.box(0.8, 0.7, 0.1, 0x35b6c9, { x: -1.05, y: 2.5, z: 1.78 });
  m.cone(3.8, 2.4, 4, thatch, { y: 4.3, ry: Math.PI / 4 });
  m.cone(3.9, 0.7, 4, thatchD, { y: 3.4, ry: Math.PI / 4 });
  m.sphere(0.28, thatchD, { y: 5.55 });
  // steps + surfboard
  m.box(1.3, 0.2, 0.7, wood, { x: 0, y: 0.5, z: 2.7 });
  m.box(0.55, 2.4, 0.1, 0x16b8d9, { x: 2.35, y: 1.9, z: 1.2, rz: -0.14, rx: 0.0 });
  m.box(0.57, 0.4, 0.12, 0xffd60a, { x: 2.38, y: 2.2, z: 1.2, rz: -0.14 });
  return m.build();
}

function buildUmbrella() {
  const m = new Mesher();
  m.tube({ x: 0, y: 0, z: 0 }, { x: 0.12, y: 2.5, z: 0 }, 0.05, 0.05, 5, 0xe9e2d0);
  const apex = { x: 0.12, y: 2.95, z: 0 }, R = 1.9, N = 8;
  for (let k = 0; k < N; k++) {
    const a0 = (k / N) * Math.PI * 2, a1 = ((k + 1) / N) * Math.PI * 2;
    const p0 = { x: 0.12 + Math.cos(a0) * R, y: 2.35, z: Math.sin(a0) * R }, p1 = { x: 0.12 + Math.cos(a1) * R, y: 2.35, z: Math.sin(a1) * R };
    const col = k & 1 ? 0xffffff : 0xff5a4f;
    m.tri(apex, p1, p0, col);
    m.tri({ x: 0.12, y: 2.4, z: 0 }, p0, p1, 0xd8d0c0);
  }
  m.box(1.0, 0.05, 2.1, 0x2ec4b6, { x: 1.9, y: 0.04, z: 0.4, ry: 0.4 });
  m.box(1.0, 0.052, 0.5, 0xffffff, { x: 1.9, y: 0.045, z: 0.4, ry: 0.4 });
  return m.build();
}

function buildBuoy() {
  const m = new Mesher();
  m.cyl(0.55, 0.7, 0.6, 8, 0xe63946, { y: 0.15 });
  m.cyl(0.5, 0.55, 0.45, 8, 0xffffff, { y: 0.68 });
  m.cyl(0.4, 0.5, 0.4, 8, 0xe63946, { y: 1.1 });
  m.tube({ x: 0, y: 1.2, z: 0 }, { x: 0, y: 2.1, z: 0 }, 0.07, 0.05, 5, 0x33333d);
  m.sphere(0.2, 0xffe066, { y: 2.25 }, 6, 5);
  return m.build();
}

function buildTower() {   // lifeguard tower
  const m = new Mesher();
  const wood = 0xf4efe2, red = 0xe63946;
  for (const sx of [-1, 1]) for (const sz of [-1, 1]) m.tube({ x: sx * 1.0, y: 0, z: sz * 1.0 }, { x: sx * 0.8, y: 2.6, z: sz * 0.8 }, 0.13, 0.11, 5, 0xb98650);
  m.box(2.4, 0.2, 2.4, 0xb98650, { y: 2.6 });
  m.box(2.0, 1.4, 2.0, wood, { y: 3.4 });
  m.box(2.2, 0.15, 2.2, red, { y: 4.15 });
  m.cone(1.9, 0.9, 4, red, { y: 4.7, ry: Math.PI / 4 });
  m.box(0.9, 0.7, 0.08, 0x35b6c9, { y: 3.5, z: 1.02 });
  m.tube({ x: 1.3, y: 2.7, z: 1.2 }, { x: 1.3, y: 5.1, z: 1.2 }, 0.04, 0.04, 4, 0x333333);
  m.box(0.8, 0.5, 0.04, 0xffd60a, { x: 1.7, y: 4.85, z: 1.2 });
  m.box(2.2, 0.15, 1.5, 0xb98650, { y: 1.0, z: 1.8, rx: -0.55 });
  return m.build();
}

function buildSandcastle() {
  const m = new Mesher();
  const s1 = 0xe9cf8e, s2 = 0xd9bd78;
  m.cyl(1.9, 2.2, 1.6, 8, s1, { y: 0.8 });
  for (let k = 0; k < 6; k++) { const a = (k / 6) * Math.PI * 2; m.box(0.5, 0.45, 0.5, s2, { x: Math.cos(a) * 1.55, y: 1.85, z: Math.sin(a) * 1.55, ry: -a }); }
  for (const [x, z] of [[-2.4, 0.4], [2.4, -0.3]]) { m.cyl(0.7, 0.85, 2.1, 7, s2, { x, y: 1.05, z }); m.cone(0.9, 0.9, 7, 0xff5a4f, { x, y: 2.5, z }); }
  m.cone(1.2, 1.6, 8, s1, { y: 2.4 });
  m.tube({ x: 0, y: 3.0, z: 0 }, { x: 0, y: 4.0, z: 0 }, 0.04, 0.03, 4, 0x5b3a1e);
  m.box(0.6, 0.35, 0.03, 0xffd60a, { x: 0.3, y: 3.85, z: 0 });
  return m.build();
}

function buildLighthouse() {
  const m = new Mesher();
  const bands = 6, H = 26;
  for (let i = 0; i < bands; i++) {
    const t0 = i / bands, t1 = (i + 1) / bands;
    m.cyl(3.4 - 1.5 * t1, 3.4 - 1.5 * t0, H / bands, 10, i & 1 ? 0xffffff : 0xe63946, { y: (t0 + 0.5 / bands) * H });
  }
  m.cyl(2.5, 2.2, 0.6, 10, 0x2b2b33, { y: H + 0.3 });
  m.cyl(1.4, 1.4, 2.2, 10, 0xfff3b0, { y: H + 1.7 });
  m.cone(2.0, 1.8, 10, 0xe63946, { y: H + 3.7 });
  m.box(6, 1.2, 6, 0x8d8780, { y: 0.6 });
  return m.build();
}

function buildChevron() {
  const m = new Mesher();
  m.tube({ x: -0.9, y: 0, z: 0 }, { x: -0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x3a3a44);
  m.tube({ x: 0.9, y: 0, z: 0 }, { x: 0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x3a3a44);
  m.box(2.6, 1.5, 0.12, 0xffd23f, { y: 2.0 });
  m.box(2.6, 0.12, 0.14, 0x1a1a22, { y: 2.8 }); m.box(2.6, 0.12, 0.14, 0x1a1a22, { y: 1.2 });
  // chevron  ( < shape ) pointing toward -x of the board; mirrored by rotating the instance when needed
  m.box(1.2, 0.2, 0.16, 0x1a1a22, { x: 0.15, y: 2.28, z: 0.01, rz: -0.8 });
  m.box(1.2, 0.2, 0.16, 0x1a1a22, { x: 0.15, y: 1.72, z: 0.01, rz: 0.8 });
  return m.build();
}

// ---------------------------------------------------------------- beach theme
const _wet = new THREE.Color(), _deep = new THREE.Color(), _grass = new THREE.Color();

export const beach = registerTheme({
  id: 'beach',
  name: 'Sunny Shore',
  sky: {
    top: 0x2c82e0, mid: 0x62b6f0, horizon: 0xc3e8f8, bottom: 0xe4f3ef,
    sunDir: [-0.5, 0.62, 0.42], sunColor: 0xfff0c0, sunSize: 0.9993,
    clouds: { count: 16, minY: 120, maxY: 260, color: 0xffffff, shade: 0xdbe7f3 },
  },
  fog: { color: 0xc3e8f8, near: 160, far: 900 },
  light: {
    sun: { color: 0xfff0d6, intensity: 2.5 },
    hemi: { sky: 0xb6defa, ground: 0xf3dba6, intensity: 1.55 },
    shadow: { extent: 62 },
  },
  road: {
    asphalt: [0x4d5266, 0x565c72], line: 0xf6f3e8, center: 0xffd23f,
    kerb: [0xe63946, 0xf7f3e8], wall: [0xfff6e4, 0xff6b4a], wallHeight: 1.0,
    shoulder: [0xe9d199, 0xe2c88b], skirt: 0xdcc48a,
    rampA: 0xffc233, rampB: 0xf08a1c, rampSide: 0x8a4b1f,
    styles: {
      pier: { deckA: 0xb98350, deckB: 0xa27040, edge: 0x6a4425, rail: 0xf4ead2, railTop: 0xd9a066, fascia: 0x5a3d26 },
    },
  },
  terrain: {
    cell: 5,
    pad: 120,
    height(x, z, env) {
      const sd = env.sdf(x, z);
      if (sd < 0) return Math.max(-9, 0.05 + sd * 0.11);
      const beachRise = Math.min(sd, 26) * 0.034;
      const inland = smoothstep(18, 95, sd);
      const dune = (env.fbm(x * 0.011 + 3, z * 0.011 - 5, 4) - 0.42) * 8.5 * env.duneScale;
      return 0.05 + beachRise + inland * (1.2 + dune);
    },
    color(x, h, z, env, c) {
      const sd = env.sdf(x, z);
      const jit = (env.noise(x * 0.9, z * 0.9) - 0.5) * 0.05;
      if (h < -0.08) {
        c.set(0xe4d09c).lerp(_deep.set(0x2a8c9e), clamp(-h / 3.5, 0, 1));
      } else {
        c.set(0xf3dfa8).lerp(_wet.set(0xd3b77f), 1 - smoothstep(0, 9, sd));
        const g = smoothstep(0.5, 0.64, env.fbm(x * 0.017 + 11, z * 0.017, 3)) * smoothstep(40, 80, sd);
        c.lerp(_grass.set(0x9bcb5d), g);
      }
      c.offsetHSL(0, 0, jit);
    },
  },
  water: { level: 0, shallow: 0x4fe3d3, deep: 0x0b78c2, foam: 0xffffff },
  props: [
    { kind: 'palm', per100: 11, off: [3.5, 60], scale: [0.85, 1.4], minH: 0.45, minSd: 4, tilt: 0.1, gap: 5, clear: 3.5, sink: -0.2 },
    { kind: 'bush', per100: 7, off: [2.5, 35], scale: [0.8, 1.5], minH: 0.4, minSd: 6, gap: 3, clear: 2.5, sink: -0.1 },
    { kind: 'rock', per100: 2.6, off: [3, 55], scale: [0.8, 2.0], minH: 0.3, gap: 6, clear: 3, sink: -0.2 },
    { kind: 'rock', per100: 1.2, off: [10, 110], scale: [1.0, 2.6], maxH: -0.4, minH: -2.5, gap: 8, clear: 4, sink: -0.2, sides: 'right' },
    { kind: 'umbrella', per100: 1.6, off: [4, 26], scale: [0.9, 1.15], minH: 0.3, maxSd: 36, gap: 8, clear: 3.5, sink: -0.05 },
    { kind: 'sandcastle', per100: 0.7, off: [5, 25], scale: [0.9, 1.2], minH: 0.3, maxSd: 28, gap: 14, clear: 4, sink: -0.1 },
    { kind: 'hut', per100: 0.7, off: [12, 45], scale: [1.0, 1.25], minH: 0.6, minSd: 12, faceTrack: true, gap: 16, clear: 9, sink: -0.2 },
    { kind: 'tower', per100: 0.4, off: [9, 32], scale: [1.0, 1.1], minH: 0.3, maxSd: 40, faceTrack: true, gap: 40, clear: 6, sink: -0.2 },
    { kind: 'buoy', per100: 2.2, off: [14, 120], scale: [0.9, 1.4], maxH: -1.6, minH: -5, gap: 10, clear: 6, fixedY: 0.05, sides: 'right' },
  ],
  builders: {
    palm: { make: buildPalm, doubleSided: true },
    rock: buildRock, bush: buildBush, hut: buildHut, umbrella: buildUmbrella, buoy: buildBuoy,
    tower: buildTower, sandcastle: buildSandcastle, lighthouse: buildLighthouse, chevron: buildChevron,
  },
});
