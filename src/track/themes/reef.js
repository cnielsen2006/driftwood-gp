// reef theme: Wrecker's Reef - a pirate-wreck lagoon at golden hour. Turquoise water, coral, a giant beached shipwreck you drive
// over, a skull-mouthed treasure cave, rope bridges and shallow tidal flats.
//
// Driven by the track def: `features: { ship:{from,to,...}, cave:{from,to}, sheets:[{from,to}], bridge:{from,to} }` (metres along the lap)
// and `terrain.hills: [{ c:[x,z], r, h }]`. See src/data/tracks/wreckers_reef.js.
import * as THREE from 'three';
import { registerTheme, beach } from '../themes.js';
import { clamp, lerp, smoothstep } from '../../core/math.js';
import { Mesher } from '../geo.js';
import { frames, shell, rippleMaterial, timeUpdater, ambientParticles } from '../kit.js';
import { registerHazard } from '../hazards.js';

const h1 = (a, b = 0) => { const s = Math.sin(a * 127.1 + b * 311.7) * 43758.5453; return s - Math.floor(s); };
const V3 = (x = 0, y = 0, z = 0) => new THREE.Vector3(x, y, z);
const yawOf = (fr) => Math.atan2(fr.f.x, fr.f.z);
const pitchOf = (fr) => Math.asin(clamp(fr.f.y, -1, 1));
function shade(hex, k) { const c = new THREE.Color(hex); c.multiplyScalar(k); return c.getHex(); }
function mix(a, b, t) { return new THREE.Color(a).lerp(new THREE.Color(b), t).getHex(); }

// ---------------------------------------------------------------- prop builders
function jitterIco(detail, amp, seed) {
  const g = new THREE.IcosahedronGeometry(1, detail);
  const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) {
    const x = p.getX(i), y = p.getY(i), z = p.getZ(i);
    const k = 1 + (h1(Math.round(x * 50) + seed, Math.round(y * 50) + Math.round(z * 50)) - 0.5) * amp;
    p.setXYZ(i, x * k, y * k, z * k);
  }
  g.computeVertexNormals();
  return g;
}

function buildCoralStag(c1 = 0xff7a45, c2 = 0xffb070) {   // staghorn
  const m = new Mesher();
  const branch = (x, y, z, dx, dy, dz, len, r, depth) => {
    const ex = x + dx * len, ey = y + dy * len, ez = z + dz * len;
    m.tube({ x, y, z }, { x: ex, y: ey, z: ez }, r, r * 0.7, 4, depth ? c1 : c2);
    if (depth > 0) {
      for (let i = 0; i < 2; i++) {
        const a = (i ? 1 : -1) * (0.6 + 0.3 * h1(ex + i, depth));
        const nx = dx * Math.cos(a) - dz * Math.sin(a), nz = dx * Math.sin(a) + dz * Math.cos(a);
        const ny = clamp(dy * 0.8 + 0.25, 0.2, 0.95);
        const l = Math.hypot(nx, ny, nz);
        branch(ex, ey, ez, nx / l, ny / l, nz / l, len * 0.72, r * 0.72, depth - 1);
      }
    } else m.cone(r * 1.1, r * 2.2, 4, c2, { x: ex, y: ey + r, z: ez });
  };
  for (let k = 0; k < 3; k++) { const a = k * 2.1 + 0.3; branch(0, 0, 0, Math.cos(a) * 0.5, 0.9, Math.sin(a) * 0.5, 1.0, 0.2, 1); }
  return m.build();
}
function buildCoralBrain(c1 = 0xff6fa8, c2 = 0xffb0cc) {
  const m = new Mesher();
  m.add(jitterIco(1, 0.35, 3), { x: 0, y: 0.3, z: 0, sx: 1.4, sy: 0.9, sz: 1.3 }, (x, y) => (y > 0.7 ? c2 : c1));
  m.add(jitterIco(1, 0.35, 8), { x: 1.4, y: 0.1, z: 0.5, sx: 0.8, sy: 0.55, sz: 0.8 }, (x, y) => (y > 0.3 ? c2 : c1));
  m.add(jitterIco(0, 0.4, 5), { x: -1.1, y: 0.05, z: -0.7, sx: 0.65, sy: 0.5, sz: 0.65 }, c1);
  return m.build();
}
function buildCoralFan() {
  const m = new Mesher();
  for (let k = 0; k < 3; k++) {
    const a = k * 2.1, cx = Math.cos(a) * 0.5, cz = Math.sin(a) * 0.5;
    m.tube({ x: cx, y: 0, z: cz }, { x: cx, y: 0.6, z: cz }, 0.1, 0.08, 5, 0x8c3a9a);
    for (let r = 0; r < 4; r++) {
      const y0 = 0.6 + r * 0.38, w = 0.9 - r * 0.14 + 0.2;
      const c = r % 2 ? 0xc45ad0 : 0xa646b8;
      const p = (lx, ly) => ({ x: cx + Math.cos(a + 1.57) * lx, y: ly, z: cz + Math.sin(a + 1.57) * lx });
      m.tri(p(-w, y0), p(w, y0), p(0, y0 + 0.55), c); m.tri(p(w, y0), p(-w, y0), p(0, y0 + 0.55), c);
    }
  }
  return m.build();
}
function buildCoralTubes() {
  const m = new Mesher();
  for (let k = 0; k < 5; k++) {
    const a = k * 2.4, d = 0.15 + (k % 3) * 0.35, hgt = 0.9 + h1(k, 3) * 1.4;
    const x = Math.cos(a) * d, z = Math.sin(a) * d;
    m.cyl(0.2, 0.26, hgt, 5, k % 2 ? 0x35c9c2 : 0x2aa6c9, { x, y: hgt / 2, z });
    m.cyl(0.13, 0.19, 0.12, 5, 0xbff6ff, { x, y: hgt + 0.02, z });
  }
  return m.build();
}
function buildBarrel() {
  const m = new Mesher();
  m.cyl(0.62, 0.55, 1.2, 9, 0x8a5a30, { y: 0.6 });
  m.cyl(0.66, 0.66, 0.1, 9, 0x3a3a44, { y: 0.3 }); m.cyl(0.66, 0.66, 0.1, 9, 0x3a3a44, { y: 0.95 });
  m.cyl(0.56, 0.56, 0.05, 9, 0x6b4426, { y: 1.22 });
  return m.build();
}
function buildCrates() {
  const m = new Mesher();
  m.box(1.3, 1.1, 1.3, 0xa0733f, { y: 0.55, ry: 0.2 }); m.box(1.34, 0.14, 1.34, 0x6b4a2a, { y: 0.3, ry: 0.2 }); m.box(1.34, 0.14, 1.34, 0x6b4a2a, { y: 0.84, ry: 0.2 });
  m.box(1.1, 1.0, 1.1, 0xb98650, { x: 1.4, y: 0.5, z: 0.3, ry: -0.3 });
  m.box(0.95, 0.9, 0.95, 0x8d6236, { x: 0.5, y: 1.55, z: 0.1, ry: 0.7 });
  return m.build();
}
function buildChest() {
  const m = new Mesher();
  m.box(1.5, 0.8, 0.95, 0x7a4a28, { y: 0.4 });
  m.cyl(0.48, 0.48, 1.5, 8, 0x8d5a32, { y: 0.85, rz: Math.PI / 2 });
  m.box(1.56, 0.82, 0.1, 0xd9a520, { y: 0.4, z: 0.46 }); m.box(0.2, 0.3, 0.1, 0xffd24a, { y: 0.78, z: 0.5 });
  m.sphere(0.5, 0xffd23a, { x: 0.2, y: 0.9, z: 0.1 }, 6, 4);
  return m.build();
}
function buildCannon() {    // barrel points +z (faceTrack turns +z towards the road)
  const m = new Mesher();
  m.box(1.5, 0.5, 1.9, 0x8a5a30, { y: 0.55 });
  for (const sx of [-1, 1]) m.cyl(0.5, 0.5, 0.18, 10, 0x5a3a20, { x: sx * 0.8, y: 0.5, rz: Math.PI / 2 });
  m.tube({ x: 0, y: 0.95, z: -0.7 }, { x: 0, y: 1.15, z: 1.25 }, 0.36, 0.3, 9, 0x2b2b33);
  m.cyl(0.4, 0.4, 0.12, 9, 0x1b1b21, { x: 0, y: 1.08, z: 1.28, rx: Math.PI / 2 - 0.15 });
  m.sphere(0.38, 0x3a3a44, { y: 0.93, z: -0.78 }, 7, 5);
  for (let i = 0; i < 4; i++) m.sphere(0.22, 0x25252c, { x: 1.7 + (i % 2) * 0.4, y: 0.22 + (i > 1 ? 0.3 : 0), z: -0.4 + (i % 2) * 0.1 }, 6, 4);
  return m.build();
}
function buildAnchor() {
  const m = new Mesher(), c = 0x3b4048, c2 = 0x555b64;
  m.box(0.25, 3.0, 0.25, c, { y: 1.6, rz: 0.2 });
  m.box(1.6, 0.22, 0.22, c2, { x: -0.1, y: 2.7, rz: 0.2 });
  m.cyl(0.38, 0.38, 0.12, 8, c2, { x: -0.35, y: 3.2, rx: Math.PI / 2 });
  for (const s of [-1, 1]) { m.tube({ x: 0.1, y: 0.3, z: 0 }, { x: 0.1 + s * 1.0, y: 0.8, z: 0 }, 0.14, 0.12, 5, c); m.cone(0.3, 0.55, 4, c2, { x: 0.1 + s * 1.15, y: 1.0, z: 0, rz: -s * 0.9 }); }
  return m.build();
}
function buildSkullRock() {      // bone-white boulder with a grinning face (faceTrack: face looks +z)
  const m = new Mesher();
  const bone = (x, y) => (y > 1.3 ? 0xece3cb : 0xd6c9a8);
  m.add(jitterIco(1, 0.18, 11), { x: 0, y: 1.9, z: 0, sx: 2.1, sy: 1.9, sz: 2.1 }, bone);
  m.box(1.6, 0.9, 1.5, 0xd6c9a8, { y: 0.55, z: 0.4 });
  for (const s of [-1, 1]) {
    m.sphere(0.58, 0x1a1512, { x: s * 0.85, y: 2.15, z: 1.65 }, 6, 5);
    for (let k = 0; k < 3; k++) m.box(0.3, 0.55, 0.3, 0xf3ecd8, { x: (k - 1) * 0.5 + s * 0.0, y: 0.5, z: 1.35 + (s > 0 ? 0 : 0), ry: 0 });
  }
  m.cone(0.32, 0.6, 3, 0x1a1512, { y: 1.45, z: 1.85, rx: Math.PI });
  return m.build();
}
function buildPirateFlag() {
  const m = new Mesher();
  m.tube({ x: 0, y: 0, z: 0 }, { x: 0, y: 8.5, z: 0 }, 0.14, 0.1, 6, 0x5a3d26);
  const W = 3.2, Hh = 2.1, y0 = 6.2;
  const q = (x0, x1, y1, y2, col) => { m.quad({ x: x0 + 0.1, y: y1, z: 0 }, { x: x1 + 0.1, y: y1, z: 0 }, { x: x0 + 0.1, y: y2, z: 0 }, { x: x1 + 0.1, y: y2, z: 0 }, col, V3(0, 0, 1)); m.quad({ x: x0 + 0.1, y: y1, z: 0.02 }, { x: x1 + 0.1, y: y1, z: 0.02 }, { x: x0 + 0.1, y: y2, z: 0.02 }, { x: x1 + 0.1, y: y2, z: 0.02 }, col, V3(0, 0, -1)); };
  q(0, W, y0, y0 + Hh, 0x15151c);
  q(0.95, 2.25, y0 + 0.75, y0 + 1.7, 0xf4f0e0);          // skull
  q(1.15, 2.05, y0 + 0.45, y0 + 0.8, 0xf4f0e0);
  q(1.2, 1.5, y0 + 1.1, y0 + 1.4, 0x15151c); q(1.7, 2.0, y0 + 1.1, y0 + 1.4, 0x15151c);
  m.tube({ x: 0.7, y: y0 + 0.2, z: 0 }, { x: 2.5, y: y0 + 0.6, z: 0 }, 0.07, 0.07, 4, 0xf4f0e0);
  m.tube({ x: 0.7, y: y0 + 0.6, z: 0 }, { x: 2.5, y: y0 + 0.2, z: 0 }, 0.07, 0.07, 4, 0xf4f0e0);
  return m.build();
}
function buildWreckRibs() {     // skeleton of a sunken ship poking out of the water
  const m = new Mesher();
  const L = 15;
  m.box(0.5, 0.5, L, 0x4a3a2c, { y: -0.2 });
  for (let i = 0; i < 6; i++) {
    const z = -L / 2 + 1.2 + i * 2.5;
    for (const s of [-1, 1]) {
      const top = 3.2 - (i === 2 ? 1.6 : 0) - h1(i, s) * 1.4;
      let prev = { x: s * 0.1, y: -0.4, z };
      for (let k = 1; k <= 5; k++) {
        const t = k / 5, p = { x: s * Math.sin(t * 1.35) * 3.2, y: -0.4 + top * (1 - Math.cos(t * 1.35)) * 1.0 + t * 0.6, z };
        m.tube(prev, p, 0.2, 0.17, 5, k % 2 ? 0x5d4733 : 0x4d3a2b); prev = p;
      }
    }
  }
  m.tube({ x: 0, y: 0, z: L / 2 }, { x: 0.6, y: 3.2, z: L / 2 + 1.0 }, 0.26, 0.2, 5, 0x4d3a2b);
  return m.build();
}
function buildTentacle() {
  const m = new Mesher();
  const pts = []; const n = 9;
  for (let i = 0; i <= n; i++) { const t = i / n; pts.push({ x: Math.sin(t * 3.2) * 1.3, y: t * 6.5, z: Math.sin(t * 2.0) * 0.5 + t * t * 1.2 }); }
  for (let i = 0; i < n; i++) m.tube(pts[i], pts[i + 1], 0.55 * (1 - i / (n + 1)) + 0.06, 0.55 * (1 - (i + 1) / (n + 1)) + 0.06, 7, i % 2 ? 0x7a3f8f : 0x8c4aa3);
  for (let i = 1; i < n; i++) m.sphere(0.13 * (1 - i / n) + 0.04, 0xe8c9ee, { x: pts[i].x + 0.22, y: pts[i].y, z: pts[i].z + 0.3 }, 5, 4);
  return m.build();
}
function buildDriftLog() {
  const m = new Mesher();
  m.tube({ x: -2, y: 0.3, z: 0 }, { x: 2.2, y: 0.5, z: 0.3 }, 0.38, 0.32, 6, 0x9a8668);
  m.tube({ x: 0, y: 0.4, z: 0.1 }, { x: -0.6, y: 1.0, z: 1.1 }, 0.14, 0.1, 5, 0x8a7658);
  return m.build();
}
function buildPalmLeaning() { return beach.builders.palm.make(); }
function buildTorchPost() {
  const m = new Mesher();
  m.tube({ x: 0, y: 0, z: 0 }, { x: 0, y: 3.2, z: 0 }, 0.12, 0.1, 5, 0x5a3d26);
  m.cyl(0.3, 0.2, 0.4, 6, 0x3a3a44, { y: 3.35 });
  m.cone(0.3, 0.8, 6, 0xffb23a, { y: 3.9 }); m.cone(0.16, 0.6, 5, 0xfff0a0, { y: 3.85 });
  return m.build();
}

// ---------------------------------------------------------------- helpers for road-aligned structures
function boxAt(m, tr, fr, lat, up, w, h, d, col, ryExtra = 0, rzExtra = 0) {
  const p = tr.pointAt(fr, lat, V3(), up);
  m.box(w, h, d, col, { x: p.x, y: p.y, z: p.z, ry: yawOf(fr) + ryExtra, rx: -pitchOf(fr), rz: rzExtra });
}
function tubeAt(m, tr, fr0, lat0, up0, fr1, lat1, up1, r0, r1, seg, col) {
  m.tube(tr.pointAt(fr0, lat0, V3(), up0), tr.pointAt(fr1, lat1, V3(), up1), r0, r1, seg, col);
}

// ---------------------------------------------------------------- the shipwreck
function buildShip(tr, F, out) {
  const { from: s0, to: s1 } = F;
  const m = new Mesher();                     // lit, casts shadows
  const stern = new Mesher();                 // stern cabin roof: lit double-sided, no shadows (road below stays bright)
  const hullFrom = F.hullFrom ?? s0 + 28, sternFrom = F.sternFrom ?? s1 - 36;
  const woods = [0x96704a, 0x84603e, 0xa57d55, 0x8a6643];
  // --- hull sides: planks, ragged at the broken ends, holes near the top
  for (const sgn of [-1, 1]) {
    const frs = frames(tr, hullFrom, s1, 1.5), nJ = frs.length - 1, Lh = s1 - hullFrom;
    const Q = 12;
    const bulge = (up) => Math.max(0, 3.8 - 0.17 * (up + 3.3) * (up + 3.3));
    for (let q = 0; q < Q; q++) {
      const up0 = 2.0 - 1.0 * q, up1 = up0 - 1.0;
      const jitS = 3 + h1(q * 3.7, sgn) * 16 * (q < 6 ? 1 : 0.4), jitE = 0 + h1(q * 5.1, sgn + 4) * 5;
      for (let j = 0; j < nJ; j++) {
        const sj = (j / nJ) * Lh;
        if (sj < jitS || sj > Lh - jitE) continue;
        if (q < 4 && h1(Math.floor(j / 2) + q * 17, sgn * 3) < 0.12) continue;
        const a = frs[j], b = frs[j + 1];
        const col = shade(mix(woods[(Math.floor(j / 3) + q * 2) & 3], 0x4f5f4a, clamp((q - 5) / 8, 0, 0.7)), 0.9 + 0.2 * h1(Math.floor(j / 3), q + 9));
        const P = (fr, up) => tr.pointAt(fr, sgn * (fr.corridor + 0.5 + bulge(up)), V3(), up);
        m.quad(P(a, up0), P(a, up1), P(b, up0), P(b, up1), col, a.r.clone().multiplyScalar(sgn));
        if (q === 0) m.quad(P(a, up0 + 0.0), P(b, up0), tr.pointAt(a, sgn * (a.corridor - 0.1), V3(), up0), tr.pointAt(b, sgn * (b.corridor - 0.1), V3(), up0), 0x4a3320, V3(0, 1, 0));
      }
    }
  }
  // --- tall broken bulwark stanchions above the track's rails
  for (const sgn of [-1, 1]) for (let s = hullFrom + 2; s < s1 - 2; s += 2.6) {
    const fr = tr.frameAt(s), r = h1(s * 0.37, sgn), inStern = s >= sternFrom;
    const hgt = inStern ? 3.0 + r * 2.6 : (r < 0.25 ? 1.0 : 1.3 + r * 2.4);
    boxAt(m, tr, fr, sgn * (fr.corridor + 0.25), 0.9 + hgt / 2, 0.5, hgt, 2.3, woods[Math.floor(r * 4) & 3]);
    if (r > 0.5 && !inStern) boxAt(m, tr, fr, sgn * (fr.corridor + 0.25), 0.9 + hgt + 0.35, 0.34, 0.7, 0.35, 0x5a3d26, 0, 0.3 * (r - 0.7));
  }
  // --- ribs arching over the deck (broken)
  for (let s = hullFrom + 8; s < sternFrom - 2; s += 6.4) {
    const fr = tr.frameAt(s), c = fr.corridor + 0.25;
    for (const sgn of [-1, 1]) {
      const r = h1(s * 0.21, sgn), maxA = r < 0.18 ? 0.35 : r < 0.6 ? 0.62 : 0.9;     // how far up the arc survives
      let prev = tr.pointAt(fr, sgn * c, V3(), 0.9);
      for (let k = 1; k <= 8; k++) {
        const a = (k / 8) * maxA * Math.PI / 2;
        const p = tr.pointAt(fr, sgn * c * Math.cos(a) * 0.98, V3(), 0.9 + 7.4 * Math.sin(a));
        m.tube(prev, p, 0.28, 0.24, 5, k & 1 ? 0x6c4e32 : 0x5d4129); prev = p;
      }
      if (maxA > 0.85) m.sphere(0.34, 0x4a3320, { x: prev.x, y: prev.y, z: prev.z }, 5, 4);
    }
  }
  // --- stern cabin: walls with window gaps, roof planks with holes, beams
  const frsS = frames(tr, sternFrom, s1 - 4, 1.5);
  for (let j = 0; j < frsS.length - 1; j++) {
    const a = frsS[j], b = frsS[j + 1];
    const col = (k) => shade([0xb08658, 0xa07a50, 0x946e48][(j + k) % 3], 0.95 + 0.25 * h1(j, k));
    const up = 5.7;
    for (let k = 0; k < 6; k++) {
      const l0 = -a.corridor - 0.2 + (k / 6) * (2 * a.corridor + 0.4), l1 = -a.corridor - 0.2 + ((k + 1) / 6) * (2 * a.corridor + 0.4);
      if (h1(j * 0.5 + 3, k * 7 + 1) < 0.4 || (j < 4)) continue;            // missing roof planks
      const P = (fr, l) => tr.pointAt(fr, l * (fr.corridor + 0.2) / (a.corridor + 0.2), V3(), up + 0.6 * Math.sin((l / a.corridor) * 1.3));
      stern.quad(P(a, l0), P(a, l1), P(b, l0), P(b, l1), col(k), V3(0, 1, 0));
    }
  }
  for (let s = sternFrom + 3; s < s1 - 4; s += 7) {                          // roof beams + posts
    const fr = tr.frameAt(s), c = fr.corridor + 0.25;
    m.tube(tr.pointAt(fr, -c, V3(), 5.5), tr.pointAt(fr, c, V3(), 5.5), 0.3, 0.3, 5, 0x4a3320);
    for (const sgn of [-1, 1]) m.tube(tr.pointAt(fr, sgn * c, V3(), 0.9), tr.pointAt(fr, sgn * c, V3(), 5.6), 0.28, 0.28, 5, 0x5a3d26);
  }
  // --- masts, yard, torn sails, jolly roger, rigging
  const mast = (s, side, lean, hgt, broken) => {
    const fr = tr.frameAt(s), c = fr.corridor + 1.9;
    const base = tr.pointAt(fr, side * c, V3(), -5.0);
    const top = tr.pointAt(fr, side * (c - lean), V3(), hgt);
    m.tube(base, top, 0.62, 0.38, 8, 0x6a4a2e);
    for (let k = 1; k < 5; k++) { const p = base.clone().lerp(top, k / 5); m.tube(V3(p.x, p.y - 0.1, p.z).addScaledVector(fr.r, -0.7), V3(p.x, p.y + 0.1, p.z).addScaledVector(fr.r, 0.7), 0.3, 0.3, 5, 0x3a3a44); }
    return { fr, top, base, c };
  };
  const mA = F.mastA ?? s0 + 40;
  const A = mast(mA, -1, 1.0, 22, false);
  // yard arm spanning the road
  const yardY = 19.5, yardL = A.c + 9.5;
  const yL = tr.pointAt(A.fr, -yardL - 1.5, V3(), yardY - 0.4), yR = tr.pointAt(A.fr, yardL, V3(), yardY + 0.8);
  m.tube(yL, yR, 0.3, 0.26, 6, 0x5a3d26);
  // tattered sail strips hanging from the yard
  for (let k = 0; k < 5; k++) {
    const u = (k + 0.5) / 5, lat = lerp(-yardL, yardL * 0.9, u), w = 2.0 + h1(k, 7) * 0.8, bot = 8.4 + h1(k, 2) * 4.5;
    const fr = A.fr, top = yardY - 0.6;
    for (let r = 0; r < 4; r++) {
      const t0 = r / 4, t1 = (r + 1) / 4;
      const y0 = lerp(top, bot, t0), y1 = lerp(top, bot, t1);
      const bil = (t) => Math.sin(t * Math.PI) * 0.8;
      const jag = (t, side) => (t > 0.7 ? (h1(k * 4 + r, side) - 0.5) * 0.9 * (t - 0.7) / 0.3 : 0);
      const P = (t, y, x) => { const p = tr.pointAt(fr, lat + x, V3(), y); return p.addScaledVector(V3(fr.f.x, 0, fr.f.z), bil(t)); };
      const col = shade(mix(0xefe3c4, 0xb8a984, h1(k, r) * 0.6), 1);
      stern.quad(P(t0, y0, -w / 2 + jag(t0, 1)), P(t0, y0, w / 2 + jag(t0, 2)), P(t1, y1, -w / 2 + jag(t1, 1)), P(t1, y1, w / 2 + jag(t1, 2)), col, V3(0, 0, 1));
    }
  }
  // fore mast (leaning out, snapped) + jolly roger on the main mast top
  mast(F.mastB ?? s0 + 12, 1, -0.8, 13, true);
  // rigging lines from the main mast top down to the rails
  for (const k of [-1.5, 3.2, 8]) {
    const fr = tr.frameAt(mA + k * 2), c = fr.corridor + 0.4;
    m.tube(A.top, tr.pointAt(fr, -c, V3(), 0.9), 0.05, 0.05, 4, 0x2d2418);
  }
  // deck props: cannons, barrels, crates, helm
  for (let s = hullFrom + 12; s < sternFrom - 6; s += 13) for (const sgn of [-1, 1]) {
    const fr = tr.frameAt(s + (sgn > 0 ? 5 : 0));
    const p = tr.pointAt(fr, sgn * (fr.corridor + 0.1), V3(), 1.1);
    m.box(1.3, 0.6, 1.9, 0x5a3d26, { x: p.x, y: p.y + 0.1, z: p.z, ry: yawOf(fr) + Math.PI / 2 });
    const d = fr.r.clone().multiplyScalar(sgn);
    m.tube(V3(p.x - d.x * 0.7, p.y + 0.55, p.z - d.z * 0.7), V3(p.x + d.x * 1.3, p.y + 0.8, p.z + d.z * 1.3), 0.36, 0.3, 8, 0x2b2b33);
  }
  out.lit.push(m); out.soft.push(stern);
  {   // jolly roger at the main mast head
    const fr = A.fr, W = 4.2, Hh = 2.8, y0 = 22.2 - 0.5;
    const P = (lx, y) => V3(A.top.x + fr.r.x * lx, y, A.top.z + fr.r.z * lx).addScaledVector(V3(fr.f.x, 0, fr.f.z), 0.4);
    for (const n of [V3(fr.f.x, 0, fr.f.z), V3(-fr.f.x, 0, -fr.f.z)]) {
      const sh = n.x * fr.f.x + n.z * fr.f.z > 0 ? 0 : 0.03;
      const q = (x0, x1, y1, y2, col) => stern.quad(P(x0, y1), P(x1, y1), P(x0, y2), P(x1, y2), col, n);
      q(0.3, W, y0, y0 + Hh, 0x15151c);
      q(1.5, 3.0, y0 + 0.8, y0 + 2.0, 0xf4f0e0); q(1.8, 2.7, y0 + 0.4, y0 + 0.85, 0xf4f0e0);
      q(1.8, 2.15, y0 + 1.3, y0 + 1.7, 0x15151c); q(2.35, 2.7, y0 + 1.3, y0 + 1.7, 0x15151c);
    }
  }
}

// ---------------------------------------------------------------- skull-mouth treasure cave
function buildCave(tr, F, out) {
  const { from: s0, to: s1 } = F;
  const interior = new Mesher();     // unlit, baked colour
  const exterior = new Mesher();     // lit rock
  const bone = new Mesher();         // lit bone (skull)
  const frs = frames(tr, s0, s1, 1.5), nJ = frs.length - 1;
  const K = 16;
  const geomA = (fr) => fr.corridor + 3.4;
  const geomB = (j) => 8.8 + 0.9 * Math.sin(j * 0.23) + 0.6 * Math.sin(j * 0.61 + 1);
  const interiorRow = (fr, j) => {
    const A = geomA(fr), B = geomB(j), out = [];
    for (let k = 0; k <= K; k++) {
      const th = Math.PI * k / K, n = 1 + 0.05 * (h1(j * 0.5, k) - 0.5);
      out.push([-A * Math.cos(th) * n, k === 0 || k === K ? -0.4 : -0.4 + (B + 0.4) * Math.pow(Math.sin(th), 0.82) * (1 + 0.06 * (h1(j * 0.3, k * 3) - 0.5))]);
    }
    return out;
  };
  const extRow = (fr, j) => {
    const t = j / nJ, A = geomA(fr), B = geomB(j);
    const e = 0.38 + 0.62 * Math.pow(1 - t, 1.3);
    const A2 = A + 7 + 15 * e, B2 = B + 2.2 + 10 * e, out = [];
    for (let k = 0; k <= K; k++) {
      const th = Math.PI * k / K, lump = 1 + 0.16 * (h1(j * 0.18, k * 2.3) - 0.5) + 0.08 * Math.sin(j * 0.2 + k);
      out.push([-A2 * Math.cos(th) * (k === 0 || k === K ? 1 : lump), k === 0 || k === K ? -2.2 : -2.2 + (B2 + 2.2) * Math.pow(Math.sin(th), 0.9) * lump]);
    }
    return out;
  };
  // interior (facing the road axis)
  shell(interior, tr, frs, interiorRow, (k, j) => {
    const t = Math.sin(Math.PI * (k + 0.5) / K);
    const base = mix(0xc2a070, 0x6a553f, smoothstep(0.1, 0.95, t));
    const band = 0.88 + 0.22 * h1(Math.floor(j / 3), k * 5 + 1) + 0.08 * Math.sin(k * 2.1 + j * 0.15);
    return shade(base, band);
  }, 'in');
  // exterior rock
  shell(exterior, tr, frs, extRow, (k, j) => {
    const t = Math.sin(Math.PI * (k + 0.5) / K);
    const rock = mix(0x8d7558, 0xb19a76, h1(Math.floor(j / 2), k));
    return shade(mix(rock, 0x5f7f3e, smoothstep(0.55, 0.95, t) * h1(Math.floor(j / 2) + 4, k * 3)), 0.88 + 0.2 * h1(j, k * 7));
  }, 'out');
  // end caps: exit = rock rim, entrance = bone face of the skull
  const capRing = (fr, j, mesh, colFn, n) => {
    const a = interiorRow(fr, j), b = extRow(fr, j);
    for (let k = 0; k < K; k++) {
      const P = (arr, i) => tr.pointAt(fr, arr[i][0], V3(), arr[i][1]);
      mesh.quad(P(a, k), P(a, k + 1), P(b, k), P(b, k + 1), colFn(k), n);
    }
  };
  const f0 = frs[0], fN = frs[nJ];
  capRing(f0, 0, bone, (k) => shade(0xfff3d6, 0.94 + 0.1 * h1(k, 5)), f0.f.clone().multiplyScalar(-1));
  capRing(fN, nJ, exterior, (k) => shade(0x9b8564, 0.9 + 0.2 * h1(k, 2)), fN.f);

  // ---- skull features on the entrance face
  const A0 = geomA(f0), B0 = geomB(0);
  const fwd = V3(f0.f.x, 0, f0.f.z).normalize();
  const at = (lat, up, fw = 0) => tr.pointAt(f0, lat, V3(), up).addScaledVector(fwd, fw);
  const eyeUp = B0 + 3.6, ryaw = yawOf(f0);
  for (const s of [-1, 1]) {
    const e = at(s * (A0 * 0.62), eyeUp, -0.8);
    bone.ico(1, 0x2a2118, { x: e.x, y: e.y, z: e.z, sx: 3.1, sy: 3.4, sz: 1.6, ry: ryaw }, 1);
    interior.ico(1, 0xb6ff6a, { x: e.x - fwd.x * 2.0, y: e.y - 0.2, z: e.z - fwd.z * 2.0, sx: 1.0, sy: 1.25, sz: 0.8, ry: ryaw }, 1);
    bone.box(5.2, 1.0, 1.4, 0xf2e6c4, { x: e.x - fwd.x * 0.3, y: e.y + 2.3, z: e.z - fwd.z * 0.3, ry: ryaw, rz: s * 0.14 });          // brow
  }
  { const n = at(0, B0 + 3.0, -0.9); bone.cone(1.5, 3.2, 3, 0x2a2118, { x: n.x, y: n.y, z: n.z, ry: ryaw, rx: Math.PI }); }
  // teeth: upper row hangs from the arch, lower stumps on the floor either side of the road
  for (let lat = -A0 + 1.2; lat <= A0 - 0.8; lat += 2.35) {
    const archUp = B0 * Math.pow(Math.max(0, 1 - (lat / A0) ** 2), 0.41) - 0.2;
    const hgt = 2.2 + 0.9 * h1(lat, 3);
    const p = at(lat, archUp - hgt / 2, -1.0);
    bone.box(1.75, hgt, 1.5, shade(0xfffaec, 0.94 + 0.1 * h1(lat, 8)), { x: p.x, y: p.y, z: p.z, ry: ryaw, rz: 0.05 * Math.sin(lat) });
  }
  for (const s of [-1, 1]) for (let lat = f0.corridor + 0.9; lat <= A0 - 0.2; lat += 2.1) {
    const hgt = 1.4 + 1.1 * h1(lat, s + 9), p = at(s * lat, hgt / 2 - 0.3, -1.0);
    bone.box(1.5, hgt, 1.4, shade(0xfff6e0, 0.94 + 0.1 * h1(lat, 4)), { x: p.x, y: p.y, z: p.z, ry: ryaw });
  }

  // ---- cave contents (unlit): stalactites, gold piles, chests, gems, lanterns, coins
  const nrm = (x, z) => ({ x, z });
  for (let j = 2; j < nJ - 1; j += 1) {
    const fr = frs[j], A = geomA(fr), B = geomB(j);
    const r = h1(j, 41);
    if (r < 0.2) {   // stalactite
      const lat = (h1(j, 7) - 0.5) * 2 * A * 0.8, up = B * Math.pow(Math.max(0, 1 - (lat / A) ** 2), 0.41);
      const p = tr.pointAt(fr, lat, V3(), up - 0.1), len = 1.4 + h1(j, 9) * 2.4;
      interior.cone(0.55 + h1(j, 12) * 0.35, len, 5, shade(0x8a7458, 0.95 + 0.2 * h1(j, 3)), { x: p.x, y: p.y - len / 2, z: p.z, rx: Math.PI });
    }
  }
  const pile = (fr, lat, scale, seed) => {
    const p = tr.pointAt(fr, lat, V3(), -0.3);
    const gold = [0xffd23a, 0xe9a81c, 0xffe27a, 0xd48f12];
    const add = (dx, dz, sx, sy, sz, c) => interior.ico(1, c, { x: p.x + dx * scale, y: p.y + 0.15 * scale, z: p.z + dz * scale, sx: sx * scale, sy: sy * scale, sz: sz * scale, ry: seed }, 1);
    add(0, 0, 1.9, 1.3, 1.7, gold[0]); add(1.2, 0.5, 1.1, 0.8, 1.0, gold[1]); add(-1.0, -0.6, 1.0, 0.9, 1.0, gold[2]); add(0.3, -1.2, 0.8, 0.6, 0.8, gold[3]);
    for (let i = 0; i < 7; i++) {   // loose coins and gems on top
      const a = h1(seed, i) * 6.28, d = 0.5 + h1(i, seed) * 1.6;
      if (i % 3 === 0) interior.cone(0.28 * scale, 0.7 * scale, 4, [0xff4fd8, 0x4ff0ff, 0x5dff8a, 0xff4a5a][(i + Math.floor(seed)) & 3], { x: p.x + Math.cos(a) * d * scale, y: p.y + 1.2 * scale, z: p.z + Math.sin(a) * d * scale, rz: h1(i, 2) - 0.5 });
      else interior.cyl(0.32 * scale, 0.32 * scale, 0.1, 8, 0xfff0a0, { x: p.x + Math.cos(a) * d * scale, y: p.y + 0.9 * scale + h1(i, 3) * 0.5, z: p.z + Math.sin(a) * d * scale, rx: 0.5 + h1(i, 4) });
    }
  };
  let pi = 0;
  for (let j = 6; j < nJ - 4; j += 7 + (pi % 3)) {
    const fr = frs[j], side = pi & 1 ? 1 : -1;
    pile(fr, side * (fr.corridor + 1.6 + h1(j, 2) * 0.8), 1.1 + h1(j, 5) * 0.7, j * 0.37); pi++;
    if (pi % 2 === 0) {   // chest
      const p = tr.pointAt(fr, -side * (fr.corridor + 1.5), V3(), -0.3), yaw = yawOf(fr) + Math.PI / 2 * -side;
      interior.box(1.9, 0.9, 1.1, 0xb8742f, { x: p.x, y: p.y + 0.45, z: p.z, ry: yaw }); interior.cyl(0.55, 0.55, 1.9, 8, 0xc98638, { x: p.x, y: p.y + 0.95, z: p.z, ry: yaw, rz: Math.PI / 2, rx: 0 });
      interior.box(2.0, 0.95, 0.12, 0xffd24a, { x: p.x, y: p.y + 0.45, z: p.z, ry: yaw + 0.0 }); interior.sphere(0.7, 0xffd23a, { x: p.x, y: p.y + 1.2, z: p.z }, 6, 4);
    }
  }
  // crystal clusters (glowing gems) growing from the floor along both walls, leaning towards the road
  const gemCols = [[0xff4fd8, 0xffc0f4], [0x4ff0ff, 0xcaffff], [0x5dff8a, 0xd0ffe0], [0xff4a5a, 0xffc0c6], [0x7a8bff, 0xd0d6ff]];
  for (let j = 2; j < nJ - 1; j += 2) {
    const fr = frs[j];
    for (const side of [-1, 1]) {
      if (h1(j, side * 9 + 3) < 0.5) continue;
      const th = 0.04 + h1(j, side + 20) * 0.5;
      const A = geomA(fr), B = geomB(j);
      const lat = side * A * Math.cos(th) * 0.96, up = -0.4 + (B + 0.4) * Math.pow(Math.sin(th), 0.82);
      const [c0, c1] = gemCols[Math.floor(h1(j, side + 31) * 5)];
      const n = 4 + Math.floor(h1(j, 8) * 3);
      const base = tr.pointAt(fr, lat, V3(), up);
      interior.ico(1, shade(c0, 0.55), { x: base.x, y: base.y, z: base.z, sx: 1.6, sy: 0.7, sz: 1.6 }, 0);
      for (let i = 0; i < n; i++) {
        const len = 1.4 + h1(j + i, 4) * 2.2, lean = 0.25 + h1(i, j) * 0.45;
        const ox = (h1(i, 9 + j) - 0.5) * 1.8, oz = (h1(i + 3, 7 + j) - 0.5) * 1.8;
        const bx = base.x + fr.f.x * oz + fr.r.x * ox, bz = base.z + fr.f.z * oz + fr.r.z * ox;
        const sx = -side * lean * len, tip = { x: bx + fr.r.x * sx + fr.f.x * (h1(i, 2) - 0.5) * 0.6, y: base.y + len, z: bz + fr.r.z * sx + fr.f.z * (h1(i, 2) - 0.5) * 0.6 };
        interior.tube({ x: bx, y: base.y - 0.1, z: bz }, tip, 0.5, 0.05, 5, c0);
        interior.tube({ x: bx, y: base.y + len * 0.25, z: bz }, tip, 0.22, 0.04, 4, c1);
      }
    }
  }
  // hanging lanterns
  for (let j = 8; j < nJ - 3; j += 11) {
    const fr = frs[j], B = geomB(j), p = tr.pointAt(fr, 0, V3(), B - 0.8);
    interior.tube(V3(p.x, p.y + 0.8, p.z), V3(p.x, p.y - 1.4, p.z), 0.04, 0.04, 4, 0x2a2118);
    interior.sphere(0.5, 0xffd890, { x: p.x, y: p.y - 1.8, z: p.z }, 6, 5); interior.sphere(0.8, 0xffb860, { x: p.x, y: p.y - 1.8, z: p.z }, 6, 5);
  }
  out.lit.push(exterior); out.unlit.push(interior, bone);
}

// ---------------------------------------------------------------- rope bridge furniture
function buildBridge(tr, F, out) {
  const m = new Mesher();
  for (let s = F.from + 2; s < F.to - 1; s += 6) {
    const fr = tr.frameAt(s);
    for (const sgn of [-1, 1]) {
      const p = tr.pointAt(fr, sgn * (fr.corridor + 0.2), V3(), 0);
      m.tube(V3(p.x, p.y - 0.3, p.z), V3(p.x, p.y + 2.6, p.z), 0.2, 0.17, 6, 0x6a4a2e);
      m.sphere(0.26, 0x8a6a44, { x: p.x, y: p.y + 2.65, z: p.z }, 6, 4);
      // rope loop down to the next post
      const fr2 = tr.frameAt(s + 6), q = tr.pointAt(fr2, sgn * (fr2.corridor + 0.2), V3(), 0);
      let prev = V3(p.x, p.y + 2.4, p.z);
      for (let k = 1; k <= 4; k++) {
        const t = k / 4, sag = Math.sin(t * Math.PI) * 0.45;
        const c = V3(lerp(p.x, q.x, t), lerp(p.y, q.y, t) + 2.4 - sag, lerp(p.z, q.z, t));
        m.tube(prev, c, 0.07, 0.07, 4, 0xe6d3a0); prev = c;
      }
      const lowS = tr.pointAt(fr, sgn * (fr.corridor + 0.2), V3(), 1.2), lowE = tr.pointAt(fr2, sgn * (fr2.corridor + 0.2), V3(), 1.2);
      m.tube(lowS, lowE, 0.06, 0.06, 4, 0xd8c48c);
    }
  }
  out.lit.push(m);
}

// ---------------------------------------------------------------- shallow-water sheets
function sheetGeometry(tr, from, to) {
  const n = Math.max(2, Math.ceil((to - from) / 1.5));
  const pos = [], uv = [], idx = [], W = 6;
  for (let j = 0; j <= n; j++) {
    const fr = tr.frameAt(from + (to - from) * j / n);
    const c = fr.corridor + 0.4;
    for (const lat of [-c, -fr.hw, -fr.hw * 0.4, fr.hw * 0.4, fr.hw, c]) {
      const p = tr.pointAt(fr, lat, V3(), 0.14);
      pos.push(p.x, p.y, p.z); uv.push((lat / c + 1) / 2, j);
    }
    if (j < n) for (let k = 0; k < W - 1; k++) { const a = j * W + k; idx.push(a, a + 1, a + W, a + 1, a + W + 1, a + W); }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
  g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
  g.setIndex(idx);
  return g;
}

// ---------------------------------------------------------------- hazard: cannon_shot { s, lat, side=1, period=7, phase=0, radius=3, warn=1.3, flight=0.65 }
// A beach cannon lobs a ball at a marked spot on the road: red ring pulses while it aims, then the ball arcs in and spins whoever is there.
registerHazard('cannon_shot', (def, race) => {
  const tr = race.track, fr = tr.frameAt(def.s);
  const R = def.radius ?? 3, period = def.period ?? 7, phase = def.phase ?? 0, warn = def.warn ?? 1.3, flight = def.flight ?? 0.65;
  const target = tr.pointAt(fr, (def.lat ?? 0.4) * fr.hw, V3(), 0.06);
  const side = def.side ?? 1;
  const cp = tr.pointAt(fr, side * (fr.corridor + 8), V3(), 0); cp.y = Math.max(target.y - 1.0, 0.3);
  const muzzle = V3(cp.x, cp.y + 1.9, cp.z);
  const group = new THREE.Group();
  const spec = race.theme.builders.cannon;
  const cgeo = typeof spec === 'function' ? spec() : spec.make();
  const cmat = new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true });
  const cannon = new THREE.Mesh(cgeo, cmat); cannon.scale.setScalar(1.7); cannon.position.copy(cp); cannon.castShadow = true;
  cannon.rotation.y = Math.atan2(target.x - cp.x, target.z - cp.z);
  const ring = new THREE.Mesh(new THREE.RingGeometry(R * 0.78, R, 28), new THREE.MeshBasicMaterial({ color: 0xff3a2a, transparent: true, opacity: 0, depthWrite: false, toneMapped: false, side: THREE.DoubleSide, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 }));
  ring.rotation.x = -Math.PI / 2; ring.position.copy(target); ring.position.y += 0.05;
  const disc = new THREE.Mesh(new THREE.CircleGeometry(R * 0.78, 24), new THREE.MeshBasicMaterial({ color: 0xff5a3a, transparent: true, opacity: 0, depthWrite: false, toneMapped: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 }));
  disc.rotation.x = -Math.PI / 2; disc.position.copy(ring.position);
  const ball = new THREE.Mesh(new THREE.SphereGeometry(0.62, 10, 8), new THREE.MeshBasicMaterial({ color: 0x1c1c22 })); ball.visible = false;
  group.add(cannon, ring, disc, ball);
  let state = 'idle', prev = 'idle', tt = 0, cycleFired = -1;
  const e = {
    object3D: group,
    update(dt, race) {
      prev = state;
      if (race.phase === 'countdown') { state = 'idle'; return; }
      tt = (((race.time + phase) % period) + period) % period;
      state = tt >= period - flight ? 'fly' : tt >= period - flight - warn ? 'warn' : 'idle';
      if (prev === 'warn' && state === 'fly') {      // fire: muzzle smoke
        for (let n = 0; n < 14; n++) race.fx.emit({ layer: 'alpha', x: muzzle.x, y: muzzle.y, z: muzzle.z, vx: (Math.random() - 0.5) * 4, vy: 1 + Math.random() * 2, vz: (Math.random() - 0.5) * 4, life: 0.9, size0: 0.8, size1: 3, color0: 0xdadada, color1: 0x9a9a9a, a0: 0.6, a1: 0, drag: 1.2 });
      }
      if (state === 'fly') {
        const u = (tt - (period - flight)) / flight;
        ball.position.lerpVectors(muzzle, target, u); ball.position.y += Math.sin(u * Math.PI) * 9;
        race.fx.emit({ layer: 'alpha', x: ball.position.x, y: ball.position.y, z: ball.position.z, vx: 0, vy: 0.2, vz: 0, life: 0.5, size0: 0.5, size1: 1.0, color0: 0xcfcfcf, color1: 0x8a8a8a, a0: 0.4, a1: 0 });
      }
      if (prev === 'fly' && state !== 'fly') {        // impact
        for (let n = 0; n < 26; n++) { const a = Math.random() * 6.28, sp = 2 + Math.random() * 7; race.fx.emit({ layer: n % 3 ? 'alpha' : 'add', x: target.x, y: target.y + 0.2, z: target.z, vx: Math.cos(a) * sp, vy: 3 + Math.random() * 6, vz: Math.sin(a) * sp, life: 0.7, size0: 0.7, size1: n % 3 ? 2.4 : 0.2, color0: n % 3 ? 0xe9d6a0 : 0xffd060, color1: n % 3 ? 0xcdb98a : 0xff6a20, a0: 0.7, a1: 0, gravity: 8, drag: 0.6 }); }
        for (const k of race.karts) {
          if (k.respawnT >= 0) continue;
          const dx = k.pos.x - target.x, dz = k.pos.z - target.z;
          if (dx * dx + dz * dz < R * R && Math.abs(k.pos.y - target.y) < 3) { if (k.hit({ type: 'spin', duration: 1.0, source: 'cannonball' })) k.launch(5); }
        }
      }
    },
    updateVisual() {
      const w = state === 'warn' ? clamp((tt - (period - flight - warn)) / warn, 0, 1) : state === 'fly' ? 1 : 0;
      const pulse = 0.6 + 0.4 * Math.sin(performance.now() * 0.025);
      ring.material.opacity = state === 'idle' ? 0 : 0.35 + 0.55 * pulse;
      disc.material.opacity = state === 'idle' ? 0 : 0.12 + 0.3 * w;
      ring.scale.setScalar(state === 'warn' ? 1.35 - 0.35 * w : 1);
      ball.visible = state === 'fly';
    },
    dangers(out) { if (state !== 'idle') out.push({ x: target.x, z: target.z, r: R + 0.8, id: 'cannon' + def.s }); },
    dispose() { cgeo.dispose(); cmat.dispose(); ring.geometry.dispose(); ring.material.dispose(); disc.geometry.dispose(); disc.material.dispose(); ball.geometry.dispose(); ball.material.dispose(); },
  };
  return e;
});

// ---------------------------------------------------------------- theme
const _deep = new THREE.Color(), _tmp = new THREE.Color();

registerTheme({
  id: 'reef',
  name: "Wrecker's Reef",
  sky: {
    top: 0x1f6fcf, mid: 0x5fb6ee, horizon: 0xffe6bd, bottom: 0xe8d4aa,
    sunDir: [-0.62, 0.36, 0.56], sunColor: 0xffc98a, sunSize: 0.9991,
    clouds: { count: 20, minY: 110, maxY: 240, color: 0xfff1e0, shade: 0xb9b4cf },
  },
  fog: { color: 0xe8e0c6, near: 150, far: 880 },
  light: {
    sun: { color: 0xffddb0, intensity: 2.45 },
    hemi: { sky: 0xb4dcf6, ground: 0xe9c88f, intensity: 1.6 },
    shadow: { extent: 62 },
  },
  road: {
    asphalt: [0x5a5a66, 0x626070], line: 0xf6efd8, center: 0xf0c64a,
    kerb: [0xc23a2c, 0xf4ead0], wall: [0xb8905c, 0x9d7448], wallTop: 0x6b4a2e, wallHeight: 1.0,
    shoulder: [0xecd49a, 0xe4ca8e], skirt: 0xdcc58a,
    rampA: 0xe3a93c, rampB: 0xb8802d, rampSide: 0x6b4425,
    styles: {
      deck: { deckA: 0xb5844c, deckB: 0xa0703c, edge: 0x6a4527, rail: 0x94693f, railTop: 0xd6ae72, fascia: 0x4a2f1c },
      rope: { deckA: 0xc29b60, deckB: 0xae8650, edge: 0x6a4e30, rail: 0xd9c590, railTop: 0xf0e0b0, fascia: 0x5a4126 },
      shallow: { asphalt: [0x7c8c88, 0x86948f], line: 0xdfe9df, center: 0xe8d88a, kerb: [0xd9c08a, 0xefe0b4], wall: [0xe8d9b4, 0xd9c79c], wallTop: 0xf6ecd0, wallHeight: 0.8, shoulder: [0x9fb8a0, 0x95b09a], skirt: 0x9fb8a0 },
      cave: { asphalt: [0xc8a070, 0xd2aa78], line: 0xfff0b8, center: 0xffd24a, kerb: [0xd9a520, 0xf5d060], glowKerb: [0xffd24a, 0xe0a020], wall: [0x9a8064, 0x8a7258], wallTop: 0xb09270, wallHeight: 1.2, shoulder: [0xa88c62, 0x9c8258], skirt: 0x9c8258 },
    },
  },
  terrain: {
    cell: 5,
    pad: 120,
    height(x, z, env) {
      const sd = env.sdf(x, z);
      let h;
      if (sd < 0) {
        h = Math.max(-9, -0.3 + sd * 0.07);
        const mound = Math.max(0, env.fbm(x * 0.045 + 5, z * 0.045 - 3, 3) - 0.56) * 14;       // coral heads / sand bars in the lagoon
        h += mound * smoothstep(0, -6, sd) * smoothstep(-90, -14, sd);
        h = Math.min(h, 0.35);
      } else {
        const rise = Math.min(sd, 22) * 0.03;
        const inland = smoothstep(14, 70, sd);
        h = 0.05 + rise + inland * (0.8 + (env.fbm(x * 0.012 + 3, z * 0.012 - 5, 4) - 0.42) * 5.5 * env.duneScale);
      }
      const hills = env.track.def.terrain?.hills;
      if (hills) for (const H of hills) {
        const d = Math.hypot(x - H.c[0], z - H.c[1]) / H.r;
        if (d < 1.6) h += H.h * Math.pow(Math.max(0, 1 - d * d / 2.56), 1.5) * (0.85 + 0.3 * env.fbm(x * 0.05, z * 0.05, 3));
      }
      return h;
    },
    color(x, h, z, env, c) {
      const sd = env.sdf(x, z);
      const jit = (env.noise(x * 0.9, z * 0.9) - 0.5) * 0.05;
      if (h < -0.08) {
        c.set(0xeedca6).lerp(_deep.set(0x1f8fa8), clamp(-h / 4, 0, 1));
        const rf = smoothstep(0.55, 0.7, env.fbm(x * 0.06 + 9, z * 0.06 + 2, 2)) * (1 - clamp(-h / 6, 0, 1));
        c.lerp(_tmp.set(0xd88aa0), rf * 0.45);
      } else if (h > 5) {
        c.set(0xb08a62).lerp(_tmp.set(0xd8bf94), clamp((h - 5) / 18, 0, 1));
        c.lerp(_tmp.set(0x7ea04a), smoothstep(0.5, 0.7, env.fbm(x * 0.03, z * 0.03 + 8, 2)) * smoothstep(12, 6, h) * 0.8);
      } else {
        c.set(0xf5e2ae).lerp(_deep.set(0xd8bb82), 1 - smoothstep(0, 9, sd));
        const g = smoothstep(0.5, 0.63, env.fbm(x * 0.017 + 11, z * 0.017, 3)) * smoothstep(34, 74, sd);
        c.lerp(_tmp.set(0x9acb5a), g);
        if (h > 2.5) c.lerp(_tmp.set(0xb08a62), smoothstep(2.5, 6, h) * 0.8);
      }
      c.offsetHSL(0, 0, jit);
    },
  },
  water: { level: 0, shallow: 0x55f2da, deep: 0x0a73b8, foam: 0xffffff },
  props: [
    { kind: 'palm', per100: 9, off: [3.5, 55], scale: [0.85, 1.4], minH: 0.5, maxH: 4.5, minSd: 4, tilt: 0.1, gap: 5, clear: 3.5, sink: -0.2 },
    { kind: 'bush', per100: 5, off: [2.5, 35], scale: [0.8, 1.4], minH: 0.5, maxH: 4, minSd: 8, gap: 3, clear: 2.5, sink: -0.1 },
    { kind: 'rock', per100: 2.2, off: [3, 55], scale: [0.8, 2.0], minH: 0.3, gap: 6, clear: 3, sink: -0.2 },
    { kind: 'coralStag', per100: 7, off: [2.5, 70], scale: [0.9, 1.6], minH: -3.2, maxH: -0.25, gap: 3, clear: 2.2, sink: 0, bias: 1.1 },
    { kind: 'coralBrain', per100: 8, off: [2.5, 70], scale: [0.9, 1.7], minH: -3.2, maxH: -0.25, gap: 3, clear: 2.2, sink: 0, bias: 1.1 },
    { kind: 'coralFan', per100: 6, off: [2.5, 70], scale: [0.9, 1.5], minH: -3.2, maxH: -0.25, gap: 3, clear: 2.2, sink: 0, bias: 1.1 },
    { kind: 'coralTubes', per100: 5, off: [2.5, 70], scale: [0.9, 1.5], minH: -3.2, maxH: -0.25, gap: 3, clear: 2.2, sink: 0, bias: 1.1 },
    { kind: 'barrel', per100: 1.2, off: [3, 22], scale: [0.9, 1.2], minH: 0.4, maxH: 3.5, gap: 6, clear: 3, sink: -0.05 },
    { kind: 'crates', per100: 0.9, off: [3, 24], scale: [0.9, 1.2], minH: 0.4, maxH: 3.5, gap: 8, clear: 3, sink: -0.05 },
    { kind: 'cannon', per100: 1.7, off: [2.5, 14], scale: [1.0, 1.25], minH: 0.4, maxH: 4, faceTrack: true, gap: 9, clear: 2.6, sink: -0.05 },
    { kind: 'anchor', per100: 0.5, off: [4, 30], scale: [1.0, 1.5], minH: 0.4, maxH: 4, gap: 14, clear: 3, sink: -0.1 },
    { kind: 'skullRock', per100: 0.55, off: [6, 38], scale: [1.2, 1.9], minH: 0.4, maxH: 4, faceTrack: true, gap: 20, clear: 5, sink: -0.2 },
    { kind: 'flag', per100: 0.45, off: [3, 12], scale: [0.55, 0.75], minH: 0.4, maxH: 4, gap: 30, clear: 3, sink: -0.1 },
    { kind: 'wreckRibs', per100: 0.55, off: [18, 120], scale: [1.0, 1.8], maxH: -1.0, minH: -4.5, gap: 30, clear: 10, fixedY: 0.05, sides: 'right' },
    { kind: 'tentacle', per100: 0.4, off: [14, 100], scale: [1.0, 1.7], maxH: -1.2, minH: -5, gap: 40, clear: 8, fixedY: -0.4 },
    { kind: 'log', per100: 0.9, off: [3, 14], scale: [0.9, 1.4], minH: 0.4, maxH: 2.5, gap: 8, clear: 2.5, sink: -0.1 },
    { kind: 'torch', per100: 1.0, off: [1.6, 4], scale: [1, 1], minH: 0.4, maxH: 3.5, gap: 22, clear: 1.2, sink: -0.05 },
    { kind: 'buoy', per100: 1.6, off: [14, 120], scale: [0.9, 1.4], maxH: -1.6, minH: -5, gap: 10, clear: 6, fixedY: 0.05 },
  ],
  builders: {
    palm: { make: buildPalmLeaning, doubleSided: true },
    bush: beach.builders.bush, rock: beach.builders.rock, buoy: beach.builders.buoy, chevron: beach.builders.chevron,
    coralStag: { make: () => buildCoralStag(0xff7a45, 0xffb070), cast: false },
    coralBrain: { make: () => buildCoralBrain(), cast: false },
    coralFan: { make: buildCoralFan, cast: false },
    coralTubes: { make: buildCoralTubes, cast: false },
    barrel: buildBarrel, crates: buildCrates, chest: buildChest, cannon: buildCannon, anchor: buildAnchor,
    skullRock: buildSkullRock, flag: { make: buildPirateFlag, doubleSided: true }, wreckRibs: { make: buildWreckRibs, cast: false }, tentacle: { make: buildTentacle, cast: false }, log: buildDriftLog, torch: buildTorchPost,
  },

  decorate({ group, track, field, theme, rng }) {
    const F = track.def.features || {};
    const out = { lit: [], unlit: [], soft: [] };
    if (F.ship) buildShip(track, F.ship, out);
    if (F.cave) buildCave(track, F.cave, out);
    if (F.bridge) buildBridge(track, F.bridge, out);
    const add = (list, mat, name, cast) => {
      const m = new Mesher();
      let any = false;
      for (const mm of list) { m.pos.push(...mm.pos); m.col.push(...mm.col); any = true; }
      if (!any) return;
      const mesh = new THREE.Mesh(m.build(), mat); mesh.name = name; mesh.castShadow = cast; mesh.receiveShadow = false;
      group.add(mesh);
    };
    add(out.lit, new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true, side: THREE.DoubleSide }), 'reef_lit', true);
    add(out.soft, new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true, side: THREE.DoubleSide }), 'reef_soft', false);
    add(out.unlit, new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.DoubleSide, toneMapped: false }), 'reef_unlit', false);
    // shallow-water sheets over the road (ripples + sparkle)
    const mats = [];
    const ripple = rippleMaterial({ color: 0x74f0e6, deep: 0x1aa6c8, alpha: 0.32, sun: theme.sky.sunDir });
    ripple.side = THREE.DoubleSide; mats.push(ripple);
    for (const sh of F.sheets || []) {
      const mesh = new THREE.Mesh(sheetGeometry(track, sh.from, sh.to), ripple);
      mesh.renderOrder = 3; mesh.name = 'shallow_sheet'; mesh.frustumCulled = false;
      group.add(mesh);
    }
    // glitter motes over the lagoon (sun sparkle / sea spray)
    const amb = ambientParticles({ count: 220, box: [90, 14, 90], vel: [0.6, 0.35, 0.3], sway: 1.2, size: 0.22, colorA: 0xfff4d0, colorB: 0xcff8ff, alpha: 0.55, additive: true, seed: 8 });
    group.add(amb.points);
    return [timeUpdater(mats), (dt, t, cam) => amb.update(dt, t, cam)];
  },
});
