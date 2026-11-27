// Night theme ("Lantern Pier"): moonlit seaside funfair. Mostly emissive / unlit accents on dark blue lit geometry, a few additive glow
// sprites, no more than 2-3 dynamic lights. Bespoke set pieces (ferris wheel, carousel, coaster, signs, lantern strings, fireworks,
// stars, reflections) live in night_deco.js.
import * as THREE from 'three';
import { registerTheme } from '../themes.js';
import { Mesher } from '../geo.js';
import { clamp, lerp, smoothstep } from '../../core/math.js';
import { decorateNight } from './night_deco.js';

const hash3 = (x, y, z) => { const s = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return s - Math.floor(s); };

// ---------------------------------------------------------------- shared shapes
function awning(m, w, d, y0, y1, c1, c2, n = 6, z0 = -0.2) {
  // sloping striped awning above a booth front: from (y1, z0) at the back to (y0, z0 + d) at the front
  for (let k = 0; k < n; k++) {
    const x0 = -w / 2 + (w * k) / n, x1 = -w / 2 + (w * (k + 1)) / n, c = k & 1 ? c2 : c1;
    const a = { x: x0, y: y1, z: z0 }, b = { x: x1, y: y1, z: z0 }, p = { x: x0, y: y0, z: z0 + d }, q = { x: x1, y: y0, z: z0 + d };
    m.tri(a, p, b, c); m.tri(b, p, q, c);
    m.tri(p, { x: x0, y: y0 - 0.22, z: z0 + d }, q, c); m.tri(q, { x: x0, y: y0 - 0.22, z: z0 + d }, { x: x1, y: y0 - 0.22, z: z0 + d }, c);
  }
}

function stallBuilder(o) {
  return {
    make() {
      const m = new Mesher();
      m.box(5, 2.5, 3, o.body, { y: 1.25 });
      m.box(5.2, 0.2, 3.2, 0x1d2140, { y: 0.1 });
      m.box(4.2, 0.18, 1.0, 0x3b3358, { y: 1.15, z: 1.9 });                  // counter
      awning(m, 5.4, 1.9, 2.5, 3.35, o.a, o.b, 8, 0.0);
      m.tube({ x: -2.3, y: 0, z: 1.8 }, { x: -2.3, y: 2.55, z: 1.8 }, 0.07, 0.07, 4, 0x2b2f4a);
      m.tube({ x: 2.3, y: 0, z: 1.8 }, { x: 2.3, y: 2.55, z: 1.8 }, 0.07, 0.07, 4, 0x2b2f4a);
      m.box(3.4, 0.9, 0.12, o.signBack, { y: 4.0, z: -0.3 });                // sign board
      return m.build();
    },
    glow() {
      const m = new Mesher();
      m.box(3.8, 1.2, 0.06, o.window, { y: 1.7, z: 1.52 });                  // lit serving window
      m.box(3.0, 0.62, 0.08, o.sign, { y: 4.0, z: -0.22 });                  // neon sign panel
      for (let k = 0; k < 8; k++) m.add(new THREE.IcosahedronGeometry(1, 0), { x: -2.45 + k * 0.7, y: 2.25, z: 1.95, s: 0.12 }, k & 1 ? o.bulbA : o.bulbB);
      return m.build();
    },
    doubleSided: true, cast: false,
  };
}

function tentBuilder(c1, c2, trim) {
  return {
    make() {
      const m = new Mesher();
      const R = 3.6, N = 12, wallH = 2.3, apexY = 5.6;
      for (let k = 0; k < N; k++) {
        const a0 = (k / N) * Math.PI * 2, a1 = ((k + 1) / N) * Math.PI * 2, c = k & 1 ? c2 : c1;
        const p0 = { x: Math.cos(a0) * R, y: 0, z: Math.sin(a0) * R }, p1 = { x: Math.cos(a1) * R, y: 0, z: Math.sin(a1) * R };
        const t0 = { x: p0.x, y: wallH, z: p0.z }, t1 = { x: p1.x, y: wallH, z: p1.z };
        m.tri(p0, t0, p1, c); m.tri(p1, t0, t1, c);
        const e0 = { x: Math.cos(a0) * (R + 0.45), y: wallH - 0.1, z: Math.sin(a0) * (R + 0.45) }, e1 = { x: Math.cos(a1) * (R + 0.45), y: wallH - 0.1, z: Math.sin(a1) * (R + 0.45) };
        m.tri({ x: 0, y: apexY, z: 0 }, e1, e0, c);
        m.tri(t0, e0, t1, c === c1 ? c2 : c1); m.tri(t1, e0, e1, c === c1 ? c2 : c1);
      }
      m.box(1.6, 1.9, 0.12, 0x151a35, { y: 0.95, z: R - 0.02 });                // entrance
      m.tube({ x: 0, y: apexY, z: 0 }, { x: 0, y: apexY + 1.6, z: 0 }, 0.06, 0.04, 4, 0x2b2f4a);
      return m.build();
    },
    glow() {
      const m = new Mesher();
      for (let k = 0; k < 14; k++) { const a = (k / 14) * Math.PI * 2; m.add(new THREE.IcosahedronGeometry(1, 0), { x: Math.cos(a) * 4.05, y: 2.2, z: Math.sin(a) * 4.05, s: 0.17 }, k & 1 ? trim : 0xffffff); }
      m.box(1.1, 1.7, 0.06, 0xffd27a, { y: 0.95, z: 3.62 });
      m.cone(0.3, 0.55, 4, trim, { y: 7.35 });
      return m.build();
    },
    doubleSided: true, cast: false,
  };
}

function buildPopcorn() {
  const m = new Mesher();
  m.box(1.8, 1.0, 1.2, 0xb8323e, { y: 0.75 });
  m.box(1.9, 0.12, 1.3, 0xf3efe0, { y: 1.3 });
  m.cyl(0.07, 0.07, 0.5, 5, 0x2b2f4a, { x: -0.8, y: 0.25, z: 0.6 }); m.cyl(0.07, 0.07, 0.5, 5, 0x2b2f4a, { x: 0.8, y: 0.25, z: 0.6 });
  for (const sx of [-1, 1]) m.cyl(0.32, 0.32, 0.1, 8, 0x2b2f4a, { x: sx * 0.95, y: 0.32, z: -0.1, rz: Math.PI / 2 });
  m.cone(1.1, 0.7, 6, 0xf3efe0, { y: 2.45 });
  m.cyl(0.05, 0.05, 1.0, 4, 0x2b2f4a, { x: 0.8, y: 1.9, z: 0.5 }); m.cyl(0.05, 0.05, 1.0, 4, 0x2b2f4a, { x: -0.8, y: 1.9, z: 0.5 });
  return m.build();
}
function glowPopcorn() {
  const m = new Mesher();
  m.box(1.5, 0.9, 0.05, 0xffe3a0, { y: 1.9, z: 0.55 });
  for (let k = 0; k < 6; k++) m.add(new THREE.IcosahedronGeometry(1, 0), { x: -0.8 + k * 0.32, y: 2.75, z: 0.55, s: 0.1 }, k & 1 ? 0xff6fa8 : 0xffe066);
  return m.build();
}

function buildBalloons() {
  const m = new Mesher();
  const cols = [0xff5a7a, 0x4ad8ff, 0xffd23f, 0xa66bff, 0x6dff9c];
  for (let k = 0; k < 5; k++) {
    const a = k * 1.3, r = 0.35 + (k % 2) * 0.25, h = 2.3 + (k % 3) * 0.4;
    m.tube({ x: 0, y: 0.35, z: 0 }, { x: Math.cos(a) * r, y: h, z: Math.sin(a) * r }, 0.012, 0.012, 3, 0xcfd6ff);
  }
  m.cyl(0.35, 0.4, 0.6, 6, 0x23284a, { y: 0.3 });
  return m.build();
}
function glowBalloons() {
  const m = new Mesher();
  const cols = [0xff5a7a, 0x4ad8ff, 0xffd23f, 0xa66bff, 0x6dff9c];
  for (let k = 0; k < 5; k++) { const a = k * 1.3, r = 0.35 + (k % 2) * 0.25, h = 2.3 + (k % 3) * 0.4; m.add(new THREE.IcosahedronGeometry(1, 1), { x: Math.cos(a) * r, y: h + 0.4, z: Math.sin(a) * r, sx: 0.4, sy: 0.5, sz: 0.4 }, cols[k]); }
  return m.build();
}

function buildParkTree() {
  const m = new Mesher();
  m.tube({ x: 0, y: -0.2, z: 0 }, { x: 0.2, y: 3.4, z: 0 }, 0.28, 0.2, 5, 0x3a2c3e);
  const blobs = [[0, 5.0, 0, 2.6, 1.9], [1.6, 4.1, 0.6, 1.8, 1.3], [-1.5, 4.2, -0.7, 1.9, 1.3], [0.2, 6.5, 0.2, 1.8, 1.3]];
  blobs.forEach(([x, y, z, r, ry], i) => m.add(new THREE.IcosahedronGeometry(1, 0), { x, y, z, sx: r, sy: ry, sz: r, ry: i }, (px, py) => (py > y + ry * 0.2 ? 0x2d7068 : 0x1f4a50)));
  return m.build();
}
function glowParkTree() {
  const m = new Mesher();
  for (let k = 0; k < 14; k++) {
    const a = k * 2.4, r = 1.6 + (k % 3) * 0.55, y = 3.6 + (k * 0.37 % 2.6);
    m.add(new THREE.IcosahedronGeometry(1, 0), { x: Math.cos(a) * r + 0.2, y, z: Math.sin(a) * r, s: 0.11 }, k % 3 === 0 ? 0xff9ad0 : k % 3 === 1 ? 0xffe9a8 : 0x9fe8ff);
  }
  return m.build();
}

function buildChevron() {
  const m = new Mesher();
  m.tube({ x: -0.9, y: 0, z: 0 }, { x: -0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x2b2f4a);
  m.tube({ x: 0.9, y: 0, z: 0 }, { x: 0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x2b2f4a);
  m.box(2.7, 1.5, 0.12, 0x1d2140, { y: 2.0 });
  return m.build();
}
function glowChevron() {
  const m = new Mesher();
  m.box(2.45, 1.25, 0.05, 0xffb02e, { y: 2.0, z: 0.07 });
  m.box(1.2, 0.22, 0.06, 0x14183a, { x: 0.15, y: 2.28, z: 0.1, rz: -0.8 });
  m.box(1.2, 0.22, 0.06, 0x14183a, { x: 0.15, y: 1.72, z: 0.1, rz: 0.8 });
  return m.build();
}

// ---------------------------------------------------------------- terrain
const _c1 = new THREE.Color();
export const night = registerTheme({
  id: 'night',
  name: 'Moonlit Fair',
  sky: {
    top: 0x040a24, mid: 0x0a1a4c, horizon: 0x1c3874, bottom: 0x0a1432,
    sunDir: [-0.28, 0.34, 0.9], sunColor: 0xe3ecff, sunSize: 0.9994,   // the moon, low over the sea
    clouds: null,
  },
  fog: { color: 0x0f2150, near: 80, far: 560 },
  light: {
    sun: { color: 0xb4c6ff, intensity: 1.15 },
    hemi: { sky: 0x6f86e8, ground: 0x34306e, intensity: 1.55 },
    shadow: { extent: 60 },
  },
  road: {
    asphalt: [0x394270, 0x40497a], line: 0xe8eeff, center: 0xffd86a,
    kerb: [0xff4fa8, 0xffffff], glowKerb: [0xff5fb8, 0xeaf2ff],                      // lit kerbs: hot pink / white
    wall: [0x4a3f86, 0x3b4c96], wallTop: 0xffe08a, wallHeight: 1.0,
    shoulder: [0x242b58, 0x2a3262], skirt: 0x1d2350,
    rampA: 0xffc233, rampB: 0xff7a2e, rampSide: 0x4a3f86,
    styles: {
      plank: { deckA: 0xa8744a, deckB: 0x94633c, edge: 0x6a4730, rail: 0x6a4fa8, railTop: 0xffe08a, fascia: 0x3a2a1c, glowEdge: [0xffc24a, 0xff7a3a] },
      midway: { asphalt: [0x4a5488, 0x525c92], center: 0xffd86a, kerb: [0x3ae8ff, 0xffffff], glowKerb: [0x3ae8ff, 0xeaffff] },
    },
  },
  terrain: {
    cell: 5,
    pad: 80,
    height(x, z, env) {
      const sd = env.sdf(x, z);
      const land = 2.05 + (env.fbm(x * 0.03, z * 0.03, 2) - 0.5) * 0.35;
      return lerp(-5, land, smoothstep(-3.0, 1.5, sd));
    },
    color(x, h, z, env, c) {
      const sd = env.sdf(x, z);
      const n = env.noise(x * 0.4, z * 0.4), m2 = env.fbm(x * 0.04 + 3, z * 0.04, 3);
      if (h < 0.05) { c.set(0x2a3a70).lerp(_c1.set(0x0b1a46), clamp(-h / 4, 0, 1)); return; }
      c.set(0x3c4670).lerp(_c1.set(0x2b4a56), smoothstep(0.5, 0.7, m2) * 0.8);    // plaza stone with dark park grass patches
      c.lerp(_c1.set(0x6a6f96), 1 - smoothstep(0.0, 4.5, sd));                    // quay edge
      c.multiplyScalar(0.9 + 0.2 * n);
    },
  },
  water: { level: 0, shallow: 0x2a78b0, deep: 0x07163e, foam: 0xa8c8ff },
  props: [
    { kind: 'stallA', per100: 1.6, off: [3.4, 12], scale: [0.95, 1.15], minH: 1.0, faceTrack: true, gap: 10, clear: 3.2, sink: -0.05 },
    { kind: 'stallB', per100: 1.6, off: [3.4, 12], scale: [0.95, 1.15], minH: 1.0, faceTrack: true, gap: 10, clear: 3.2, sink: -0.05 },
    { kind: 'stallC', per100: 1.4, off: [3.4, 12], scale: [0.95, 1.15], minH: 1.0, faceTrack: true, gap: 10, clear: 3.2, sink: -0.05 },
    { kind: 'tentA', per100: 0.9, off: [6, 26], scale: [0.95, 1.3], minH: 1.0, gap: 16, clear: 5, sink: -0.05 },
    { kind: 'tentB', per100: 0.9, off: [6, 26], scale: [0.95, 1.3], minH: 1.0, gap: 16, clear: 5, sink: -0.05 },
    { kind: 'popcorn', per100: 1.4, off: [3, 12], scale: [1.0, 1.2], minH: 1.0, faceTrack: true, gap: 12, clear: 2.8, sink: -0.05 },
    { kind: 'balloons', per100: 2.6, off: [2.4, 9], scale: [1.0, 1.4], minH: 1.0, gap: 9, clear: 2.2, sink: -0.05 },
    { kind: 'parktree', per100: 3.6, off: [7, 34], scale: [0.9, 1.4], minH: 1.0, gap: 8, clear: 5, sink: -0.1, tilt: 0.05 },
  ],
  builders: {
    stallA: stallBuilder({ body: 0x35305e, a: 0xff4f93, b: 0xfff0f6, signBack: 0x241f47, window: 0xffc86a, sign: 0xff4fa8, bulbA: 0xffe066, bulbB: 0xff6fa8 }),
    stallB: stallBuilder({ body: 0x2a3d64, a: 0x2ed8e6, b: 0xf0ffff, signBack: 0x1d2a4e, window: 0xa9f0ff, sign: 0x3ae8ff, bulbA: 0xbaff7a, bulbB: 0x3ae8ff }),
    stallC: stallBuilder({ body: 0x4a3558, a: 0xffb02e, b: 0xfff4d6, signBack: 0x2c1f40, window: 0xffe08a, sign: 0xffa83a, bulbA: 0xff6a6a, bulbB: 0xffe066 }),
    tentA: tentBuilder(0xff5a8c, 0xfff0f4, 0xffd23f),
    tentB: tentBuilder(0x3ac6e0, 0xf0ffff, 0xff6fa8),
    popcorn: { make: buildPopcorn, glow: glowPopcorn, cast: false },
    balloons: { make: buildBalloons, glow: glowBalloons, cast: false },
    parktree: { make: buildParkTree, glow: glowParkTree, cast: false },
    chevron: { make: buildChevron, glow: glowChevron, cast: false },
  },
  decorate: decorateNight,
});
