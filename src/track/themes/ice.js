// Theme `ice` - Glacier Bay: a snowy coast at dusk. Violet-pink sky with aurora curtains and a few stars, falling snow, ice-sheet road sections
// (surface 'ice': slidier grip, see CFG.kart.surfaces), an ice-cave tunnel with a baked-glow interior + crystals (built in decorate from
// track.def.cave), icebergs, snowy pines, igloos, penguin colonies (animated instances) and a lamp-lit roadside.
//
// Section styles used by the glacier_bay track def: 'shelf' (raised ice shelf over water; deck style without piles), 'cave' (ice floor).
import * as THREE from 'three';
import { clamp, lerp, smoothstep } from '../../core/math.js';
import { registerTheme } from '../themes.js';
import { Mesher } from '../geo.js';
import { frames, shell, auroraMaterial, ambientParticles, timeUpdater, trackCoords } from '../kit.js';

const hash3 = (x, y, z) => { const s = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return s - Math.floor(s); };
const tmpC = new THREE.Color(), tmpC2 = new THREE.Color();
const mix = (a, b, t) => tmpC.set(a).lerp(tmpC2.set(b), clamp(t, 0, 1)).getHex();
const scaleHex = (a, f) => { tmpC.set(a); tmpC.r = Math.min(1, tmpC.r * f); tmpC.g = Math.min(1, tmpC.g * f); tmpC.b = Math.min(1, tmpC.b * f); return tmpC.getHex(); };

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

// ---------------------------------------------------------------- prop builders
function buildPine() {
  const m = new Mesher();
  m.cyl(0.26, 0.4, 1.8, 6, 0x5a3d2a, { y: 0.9 });
  const tiers = [[2.7, 2.6, 1.4], [2.2, 2.4, 2.9], [1.7, 2.2, 4.3], [1.15, 2.0, 5.6]];
  tiers.forEach(([r, h, yb], i) => {
    m.cone(r, h, 8, i & 1 ? 0x2f6e55 : 0x275f4b, { y: yb + h / 2, ry: i * 0.4 });
    m.cone(r * 0.72, h * 0.7, 8, 0xf6fbff, { y: yb + h * 0.34 + h * 0.35, ry: i * 0.4 });
  });
  m.cone(0.3, 0.9, 6, 0xf6fbff, { y: 7.2 });
  return m.build();
}

function buildRock() {
  const m = new Mesher();
  const shade = (base, hi) => (x, y) => (y > 0.3 ? hi : base);
  m.add(jitterIco(1, 0.5, 1), { x: 0, y: 0.55, z: 0, sx: 1.8, sy: 1.15, sz: 1.5, ry: 0.4 }, shade(0x6a7288, 0xf2f8ff));
  m.add(jitterIco(1, 0.5, 5), { x: 1.6, y: 0.3, z: 0.6, sx: 0.95, sy: 0.7, sz: 0.9, ry: 1.1 }, shade(0x5f677d, 0xe8f1fb));
  m.add(jitterIco(0, 0.5, 9), { x: -1.3, y: 0.25, z: -0.8, sx: 0.75, sy: 0.55, sz: 0.7 }, shade(0x737b90, 0xf2f8ff));
  return m.build();
}

function buildBerg() {          // iceberg; origin at the water line (instances sit at y = -0.25)
  const m = new Mesher();
  const above = (x, y, z) => (y > 0.25 ? mix(0xe9f6ff, 0xffffff, hash3(x * 3, y * 3, z * 3)) : mix(0x7fd2ea, 0x58b8da, clamp(-y / 3, 0, 1)));
  m.add(jitterIco(1, 0.42, 4), { x: 0, y: 1.2, z: 0, sx: 3.4, sy: 2.4, sz: 3.0, ry: 0.5 }, above);
  m.add(jitterIco(0, 0.4, 8), { x: 0.9, y: 3.0, z: 0.4, sx: 1.5, sy: 2.6, sz: 1.3, ry: 0.9 }, above);
  m.add(jitterIco(0, 0.4, 3), { x: -2.0, y: 0.6, z: -0.8, sx: 1.6, sy: 1.1, sz: 1.4 }, above);
  m.add(jitterIco(1, 0.35, 6), { x: 0, y: -1.6, z: 0, sx: 4.2, sy: 2.4, sz: 3.8, ry: 1.1 }, above);
  return m.build();
}

function buildFloe() {
  const m = new Mesher();
  const col = (x, y) => (y > 0.0 ? 0xeaf6ff : 0x8fdcee);
  m.add(jitterIco(1, 0.3, 2), { x: 0, y: -0.1, z: 0, sx: 3.2, sy: 0.45, sz: 2.8, ry: 0.3 }, col);
  m.add(jitterIco(0, 0.3, 7), { x: 2.5, y: -0.1, z: 1.5, sx: 1.4, sy: 0.3, sz: 1.2 }, col);
  return m.build();
}

function buildIgloo() {
  const m = new Mesher();
  const block = (x, y, z) => { const row = Math.floor(y / 0.55); return (row & 1) ? 0xf4f9ff : 0xdcebf8; };
  m.add(new THREE.SphereGeometry(2.6, 12, 7, 0, Math.PI * 2, 0, Math.PI / 2), { y: 0, sy: 0.95 }, block);
  m.add(new THREE.CylinderGeometry(1.0, 1.05, 1.7, 8, 1, false, 0, Math.PI), { x: 0, y: 0.85, z: 2.1, ry: Math.PI / 2, sx: 1, sy: 1, sz: 1.2 }, block);
  m.add(new THREE.SphereGeometry(1.0, 8, 4, 0, Math.PI * 2, 0, Math.PI / 2), { x: 0, y: 1.7, z: 2.1, sy: 0.4, sz: 1.2 }, block);
  m.box(1.3, 1.25, 0.2, 0x2b3550, { y: 0.62, z: 3.12 });
  m.box(0.5, 0.5, 0.12, 0xffc766, { x: 0, y: 0.45, z: 3.05 });       // warm glow inside the door
  m.box(0.14, 2.0, 0.14, 0x6a5238, { x: 2.6, y: 1.0, z: -1.4 });       // fishing pole
  m.box(0.7, 0.4, 0.05, 0xff6a4f, { x: 2.95, y: 1.9, z: -1.4 });
  return m.build();
}

export function buildPenguin() {   // faces +Z, ~1.1 m tall
  const m = new Mesher();
  const dark = 0x1d2335, belly = 0xf6f8ff, orange = 0xff9a2a;
  m.add(new THREE.SphereGeometry(0.42, 9, 7), { y: 0.52, sy: 1.25, sz: 0.9 }, dark);
  m.add(new THREE.SphereGeometry(0.34, 8, 6), { y: 0.5, z: 0.12, sy: 1.18, sz: 0.62 }, belly);
  m.sphere(0.25, dark, { y: 1.08, z: 0.02 }, 8, 6);
  m.cone(0.07, 0.24, 5, orange, { y: 1.04, z: 0.27, rx: Math.PI / 2 });
  m.sphere(0.04, 0xffffff, { x: 0.1, y: 1.12, z: 0.2 }, 4, 3); m.sphere(0.04, 0xffffff, { x: -0.1, y: 1.12, z: 0.2 }, 4, 3);
  m.box(0.08, 0.5, 0.26, dark, { x: 0.42, y: 0.62, z: 0, rz: -0.35 }); m.box(0.08, 0.5, 0.26, dark, { x: -0.42, y: 0.62, z: 0, rz: 0.35 });
  m.box(0.2, 0.06, 0.3, orange, { x: 0.17, y: 0.03, z: 0.12 }); m.box(0.2, 0.06, 0.3, orange, { x: -0.17, y: 0.03, z: 0.12 });
  return m.build();
}

function buildSpire() {          // cluster of ice crystals (lit)
  const m = new Mesher();
  const cols = [0x9fdcf5, 0xcdeffd, 0x7ec8ee];
  const spec = [[0, 0, 3.2, 0.5, 0.0, 0.0], [0.9, 0.3, 2.2, 0.38, 0.35, 0.15], [-0.8, -0.2, 2.6, 0.4, -0.3, 0.1], [0.2, -0.9, 1.6, 0.3, 0.1, -0.4], [-0.3, 0.9, 1.3, 0.3, 0.2, 0.4]];
  spec.forEach(([x, z, h, r, tx, tz], i) => {
    const top = { x: x + tx * h * 0.5, y: h, z: z + tz * h * 0.5 };
    m.tube({ x, y: -0.2, z }, top, r, r * 0.8, 6, cols[i % 3]);
    m.cone(r * 0.8, h * 0.28, 6, 0xe6f8ff, { x: top.x + tx * h * 0.07, y: h + h * 0.12, z: top.z + tz * h * 0.07 });
  });
  m.ico(0.9, 0xe9f4ff, { y: 0.1, sy: 0.5, sx: 1.6, sz: 1.5 }, 0);
  return m.build();
}

function buildLantern() {        // unlit: pole + glowing lamp
  const m = new Mesher();
  m.tube({ x: 0, y: 0, z: 0 }, { x: 0, y: 3.4, z: 0 }, 0.1, 0.08, 5, 0x3b4262);
  m.box(0.7, 0.14, 0.7, 0x3b4262, { y: 3.55 });
  m.box(0.5, 0.55, 0.5, 0xffe39a, { y: 3.9 });
  m.cone(0.45, 0.3, 4, 0x3b4262, { y: 4.3, ry: Math.PI / 4 });
  return m.build();
}

function buildChevron() {
  const m = new Mesher();
  m.tube({ x: -0.9, y: 0, z: 0 }, { x: -0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x3a3f55);
  m.tube({ x: 0.9, y: 0, z: 0 }, { x: 0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x3a3f55);
  m.box(2.6, 1.5, 0.12, 0xff7a3a, { y: 2.0 });
  m.box(2.6, 0.12, 0.14, 0xffffff, { y: 2.8 }); m.box(2.6, 0.12, 0.14, 0xffffff, { y: 1.2 });
  m.box(1.2, 0.2, 0.16, 0xfff6e8, { x: 0.15, y: 2.28, z: 0.01, rz: -0.8 });
  m.box(1.2, 0.2, 0.16, 0xfff6e8, { x: 0.15, y: 1.72, z: 0.01, rz: 0.8 });
  return m.build();
}

// ---------------------------------------------------------------- ice cave (decorate)
function buildCave(track, group, cave, field) {
  const L = cave.to - cave.from, step = 1.5;
  const frs = frames(track, cave.from, cave.to, step);
  const K = 12, J = frs.length;
  const A = (fr) => fr.corridor + 0.6;                       // half width of the interior
  const Hc = (fr, j) => 7.4 + 1.6 * Math.sin(fr.s * 0.07 + 1.3) + 0.8 * hash3(j, 3, 1);
  const sShape = (k) => Math.sin((k / K) * Math.PI);
  const wob = (j, k) => 1 + (hash3(j, k, 7) - 0.5) * 0.14 * (k === 0 || k === K ? 0 : 1);
  const mouth = (j) => Math.min(j, J - 1 - j);

  // crystals: j, k, colour, size  (also drives baked light pools on the nearby wall)
  const crystals = [];
  for (let j = 4; j < J - 3; j += 4 + (hash3(j, 1, 2) * 3 | 0)) {
    const side = hash3(j, 5, 5) < 0.5 ? 0 : 1;
    const k = side ? K - 2 - (hash3(j, 2, 2) * 2 | 0) : 2 + (hash3(j, 2, 2) * 2 | 0);
    const pal = [0x6af0ff, 0xb277ff, 0x8affd8, 0xff8ad8, 0x9fd4ff];
    crystals.push({ j, k, col: pal[(hash3(j, 9, 9) * pal.length) | 0], size: 0.8 + hash3(j, 4, 4) * 1.1 });
    if (hash3(j, 8, 8) < 0.5) crystals.push({ j: j + 1, k: K - k, col: pal[(hash3(j, 3, 3) * pal.length) | 0], size: 0.7 + hash3(j, 6, 6) });
  }
  const glow = new Float32Array(J * K * 3);                  // baked tint
  for (const c of crystals) {
    tmpC.set(c.col);
    for (let dj = -3; dj <= 3; dj++) for (let dk = -3; dk <= 3; dk++) {
      const jj = c.j + dj, kk = c.k + dk; if (jj < 0 || jj >= J || kk < 0 || kk >= K) continue;
      const f = Math.max(0, 1 - Math.hypot(dj, dk) / 3.6) * 0.55;
      const i = (jj * K + kk) * 3; glow[i] += tmpC.r * f; glow[i + 1] += tmpC.g * f; glow[i + 2] += tmpC.b * f;
    }
  }

  const inner = new Mesher(), outer = new Mesher();
  // interior arch (unlit, baked colours): ring k=0..K from the left wall base over the roof to the right wall base
  const ringIn = (fr, j) => {
    const a = A(fr), b = Hc(fr, j) - 0.9, row = [];
    for (let k = 0; k <= K; k++) {
      const th = (k / K) * Math.PI, w = wob(j, k);
      row.push([-a * Math.cos(th) * w, 0.9 + b * Math.pow(Math.sin(th), 0.85) * w]);
    }
    return row;
  };
  const inCol = (k, j) => {
    const t = sShape(k + 0.5) , u = (j + 0.5) / J, dark = 1 - 0.18 * Math.sin(u * Math.PI);
    let base = mix(mix(0x3a8fd2, 0x6cc8ee, smoothstep(0, 0.35, t)), 0xd9f4ff, smoothstep(0.55, 1, t));
    base = scaleHex(base, (0.88 + 0.24 * hash3(j, k, 11)) * dark);
    const g = (j * K + k) * 3; if (glow[g] + glow[g + 1] + glow[g + 2] > 0) {
      tmpC.set(base); tmpC.r = Math.min(1, tmpC.r + glow[g] * 0.7); tmpC.g = Math.min(1, tmpC.g + glow[g + 1] * 0.7); tmpC.b = Math.min(1, tmpC.b + glow[g + 2] * 0.7); return tmpC.getHex();
    }
    return base;
  };
  shell(inner, track, frs, ringIn, inCol, 'in');
  // crystals + icicles
  const P = (fr, lat, up) => track.pointAt(fr, lat, new THREE.Vector3(), up);
  for (const c of crystals) {
    const fr = frs[c.j], row = ringIn(fr, c.j), [lat, up] = row[c.k];
    const base = P(fr, lat, up), axis = P(fr, 0, 2.6 + c.size);
    const dir = axis.clone().sub(base).normalize();
    for (let n = 0; n < 4; n++) {
      const off = new THREE.Vector3((hash3(c.j, n, 1) - 0.5) * 1.2, (hash3(c.j, n, 2) - 0.5) * 0.9, (hash3(c.j, n, 3) - 0.5) * 1.2);
      const b = base.clone().add(off), len = c.size * (0.8 + 0.9 * hash3(c.j, n, 4)) * (n === 0 ? 1.3 : 1);
      const tip = b.clone().addScaledVector(dir, len).add(new THREE.Vector3((hash3(c.j, n, 5) - 0.5) * 0.9, 0, (hash3(c.j, n, 6) - 0.5) * 0.9));
      inner.tube(b, tip, 0.2 * c.size, 0.02, 5, n & 1 ? scaleHex(c.col, 0.8) : c.col);
    }
  }
  for (let j = 2; j < J - 1; j += 2) {
    const fr = frs[j];
    for (let n = 0; n < 2; n++) {
      if (hash3(j, n, 13) < 0.45) continue;
      const kk = 4 + ((hash3(j, n, 14) * 5) | 0), [lat, up] = ringIn(fr, j)[kk];
      const top = P(fr, lat, up - 0.2), len = 0.8 + hash3(j, n, 15) * 2.0;
      inner.tube(top, new THREE.Vector3(top.x, top.y - len, top.z), 0.22, 0.02, 5, 0xe8f8ff);
    }
  }
  // exterior mound: ground skirt -> arch (offset outward) -> ground skirt, snow white on top, blue-grey rock low
  const ringOut = (fr, j) => {
    const a = A(fr) + 1.6, b = Hc(fr, j) - 0.9 + 1.6, row = [];
    row.push([-(a + 15), -2.6], [-(a + 8.5), -0.6], [-(a + 4), 0.9]);
    for (let k = 0; k <= K; k++) { const th = (k / K) * Math.PI, w = wob(j, k + 40); row.push([-a * Math.cos(th) * w, 0.9 + b * Math.pow(Math.sin(th), 0.85) * w]); }
    row.push([a + 4, 0.9], [a + 8.5, -0.6], [a + 15, -2.6]);
    return row;
  };
  const outCol = (k, j) => (k < 2 || k > K + 2) ? mix(0xe8f1fb, 0xcfe0f2, hash3(j, k, 1)) : (k < 4 || k > K) ? mix(0x8fa6c8, 0xaabbd6, hash3(j, k, 2)) : mix(0xf6fbff, 0xdbeaf8, hash3(j, k, 3));
  shell(outer, track, frs, ringOut, outCol, 'out');
  // lips at both mouths: connect interior ring to the exterior arch
  for (const j of [0, J - 1]) {
    const fr = frs[j], ri = ringIn(fr, j), ro = ringOut(fr, j).slice(3, 3 + K + 1);
    const n = fr.f.clone().multiplyScalar(j === 0 ? -1 : 1);
    for (let k = 0; k < K; k++) outer.quad(P(fr, ...ri[k]), P(fr, ...ri[k + 1]), P(fr, ...ro[k]), P(fr, ...ro[k + 1]), 0xf2fbff, n);
  }
  const innerMesh = new THREE.Mesh(inner.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false }));
  innerMesh.name = 'caveInner';
  const outerMesh = new THREE.Mesh(outer.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }));
  outerMesh.name = 'caveOuter'; outerMesh.castShadow = true; outerMesh.receiveShadow = true;
  group.add(innerMesh, outerMesh);
}

// ---------------------------------------------------------------- penguin colonies (animated instances)
function buildPenguins(ctx) {
  const { track, field, group, rng } = ctx;
  const geo = buildPenguin();
  const mat = new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true });
  const L = track.length, list = [];
  const cave = track.def.cave, shelf = (track.def.sections || []).find(s => s.style === 'shelf');
  const skip = (s) => (cave && s > cave.from - 20 && s < cave.to + 20) || (shelf && s > shelf.from - 10 && s < shelf.to + 10);
  let colonies = 0, tries = 0;
  while (colonies < 16 && tries++ < 400) {
    const s = rng() * L; if (skip(s)) continue;
    const fr = track.frameAt(s), side = rng() < 0.5 ? -1 : 1;
    const lat = side * (fr.corridor + 3.5 + rng() * 9);
    const cx = fr.pos.x + fr.r.x * lat, cz = fr.pos.z + fr.r.z * lat;
    const h = field.height(cx, cz);
    if (h < 0.6 || field.nearestClearance(cx, cz) < 3) continue;
    const face = Math.atan2(-fr.r.x * side, -fr.r.z * side);
    const n = 3 + ((rng() * 3) | 0);
    for (let i = 0; i < n; i++) {
      const a = rng() * Math.PI * 2, r = 0.6 + rng() * 2.2;
      const x = cx + Math.cos(a) * r, z = cz + Math.sin(a) * r;
      list.push({ x, z, y: field.height(x, z) - 0.02, rot: face + (rng() - 0.5) * 1.6, sc: 0.85 + rng() * 0.45, ph: rng() * 6.28, walk: rng() < 0.45, ax: (rng() - 0.5) * 2, az: (rng() - 0.5) * 2, spd: 0.25 + rng() * 0.25 });
    }
    colonies++;
  }
  const im = new THREE.InstancedMesh(geo, mat, list.length);
  im.castShadow = true; im.frustumCulled = false; im.name = 'penguins';
  group.add(im);
  const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), e = new THREE.Euler(), p = new THREE.Vector3(), sv = new THREE.Vector3();
  return (dt, t) => {
    for (let i = 0; i < list.length; i++) {
      const o = list[i];
      let x = o.x, z = o.z, rot = o.rot, roll = Math.sin(t * 1.3 + o.ph) * 0.05, bob = 0;
      if (o.walk) {
        const u = Math.sin(t * o.spd + o.ph), du = Math.cos(t * o.spd + o.ph);
        x += o.ax * u * 2.4; z += o.az * u * 2.4;
        rot = Math.atan2(o.ax * du, o.az * du);
        roll = Math.sin(t * 7 + o.ph) * 0.24; bob = Math.abs(Math.sin(t * 7 + o.ph)) * 0.08;
      }
      e.set(0, rot, roll, 'YXZ'); q.setFromEuler(e);
      p.set(x, o.y + bob, z); sv.setScalar(o.sc);
      m4.compose(p, q, sv); im.setMatrixAt(i, m4);
    }
    im.instanceMatrix.needsUpdate = true;
  };
}

// ---------------------------------------------------------------- sky extras: aurora curtains + stars
function buildSky(ctx) {
  const { track, group } = ctx;
  const b = track.bounds, cx = (b.minX + b.maxX) / 2, cz = (b.minZ + b.maxZ) / 2;
  const mats = [];
  const curtains = [
    { a0: -2.6, a1: -0.9, r: 760, y0: 70, h: 260, seed: 0.2, cols: [0x39ffa8, 0x34c6ff, 0xa862ff] },
    { a0: -1.2, a1: 0.5, r: 820, y0: 90, h: 300, seed: 0.7, cols: [0x6affc0, 0x4db2ff, 0xd070ff] },
    { a0: 1.4, a1: 3.0, r: 780, y0: 80, h: 250, seed: 1.3, cols: [0x39ff8a, 0x3ad8ff, 0x9a5cff] },
    { a0: 3.2, a1: 4.6, r: 800, y0: 100, h: 280, seed: 1.9, cols: [0x7affd0, 0x42a8ff, 0xc060ff] },
  ];
  for (const c of curtains) {
    const N = 48, pos = [], uv = [], idx = [];
    for (let i = 0; i <= N; i++) {
      const u = i / N, ang = c.a0 + (c.a1 - c.a0) * u;
      const wig = Math.sin(u * 9 + c.seed * 5) * 40 + Math.sin(u * 23 + c.seed) * 12;
      const rr = c.r + wig, x = cx + Math.cos(ang) * rr, z = cz + Math.sin(ang) * rr;
      const yb = c.y0 + Math.sin(u * 6 + c.seed * 3) * 22;
      pos.push(x, yb, z, x + Math.cos(ang) * 40, yb + c.h, z + Math.sin(ang) * 40);
      uv.push(u, 0, u, 1);
      if (i < N) { const a = i * 2; idx.push(a, a + 1, a + 2, a + 1, a + 3, a + 2); }
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx);
    g.boundingSphere = new THREE.Sphere(new THREE.Vector3(cx, 200, cz), 2000);
    const mat = auroraMaterial({ colors: c.cols, seed: c.seed, intensity: 0.95 });
    mats.push(mat);
    const mesh = new THREE.Mesh(g, mat); mesh.renderOrder = 3; mesh.frustumCulled = false; mesh.name = 'aurora';
    group.add(mesh);
  }
  // stars on a dome that follows the camera
  const sp = [], rn = (i) => hash3(i, 1.3, 7.7);
  for (let i = 0; i < 360; i++) {
    const u = rn(i), v = rn(i + 500), th = u * Math.PI * 2, y = 0.12 + v * 0.88, r = Math.sqrt(1 - y * y);
    sp.push(Math.cos(th) * r * 1500, y * 1500, Math.sin(th) * r * 1500);
  }
  const sg = new THREE.BufferGeometry(); sg.setAttribute('position', new THREE.Float32BufferAttribute(sp, 3));
  const stars = new THREE.Points(sg, new THREE.PointsMaterial({ color: 0xeaf0ff, size: 2.4, sizeAttenuation: false, fog: false, transparent: true, opacity: 0.8, depthWrite: false, depthTest: false }));
  stars.renderOrder = -999; stars.frustumCulled = false; stars.name = 'stars';
  group.add(stars);
  const tick = timeUpdater(mats);
  return (dt, t, camera) => { tick(dt, t); if (camera) stars.position.copy(camera.position); };
}

registerTheme({
  id: 'ice',
  name: 'Glacier Bay',
  sky: {
    top: 0x161a52, mid: 0x5a4a98, horizon: 0xf0a8c0, bottom: 0x6a5b90,
    sunDir: [-0.78, 0.2, 0.5], sunColor: 0xffb98a, sunSize: 0.9994,
    clouds: { count: 9, minY: 150, maxY: 280, color: 0xffd6e0, shade: 0x9b8cc4 },
  },
  fog: { color: 0xc7a2c6, near: 110, far: 720 },
  light: {
    sun: { color: 0xffc8a0, intensity: 2.0 },
    hemi: { sky: 0xb4b8ff, ground: 0xf2ecff, intensity: 1.95 },
    shadow: { extent: 62 },
  },
  road: {
    asphalt: [0x717ea0, 0x7a87a8], line: 0xeef6ff, center: 0xffd86a,
    kerb: [0xe8506a, 0xf4f8ff], wall: [0xf1f7ff, 0xcfe2f6], wallTop: 0xffffff, wallHeight: 1.1,
    shoulder: [0xe4edf8, 0xd9e5f3], skirt: 0xdfe9f5,
    rampA: 0x8fe0ff, rampB: 0x57b9ee, rampSide: 0x3a6f9f,
    styles: {
      // raised ice shelf across the bay (deck style, no piles): glassy blue slab with a snow-bank rail
      shelf: { deckA: 0xa6e0f6, deckB: 0x9ddaf2, edge: 0xc9f1ff, rail: 0xeaf6ff, railTop: 0xffffff, fascia: 0x6fb8e0, piles: false, drop: 2.6 },
      // ice-cave floor (palette override): blue ice with glowing kerbs
      cave: { asphalt: [0x74bde6, 0x7cc4ea], line: 0xe8fbff, center: 0xcdf1ff, kerb: [0x4fc0ff, 0x7fe6ff], glowKerb: [0x5fd8ff, 0xc2f6ff], wall: [0x6ba6d8, 0x5b94cc], wallTop: 0xbfeaff, wallHeight: 1.1, shoulder: [0x8cc9ec, 0x84c2e8], skirt: 0x8cc9ec },
    },
  },
  terrain: {
    cell: 5,
    pad: 120,
    height(x, z, env) {
      const sd = env.sdf(x, z);
      if (sd < 0) return Math.max(-14, -0.4 + sd * 0.42);
      const coast = Math.min(sd, 22) * 0.032;
      const inland = smoothstep(14, 95, sd);
      let h = 0.4 + coast + inland * (env.fbm(x * 0.009 + 3, z * 0.009 - 5, 4) - 0.38) * 22;
      for (const hl of env.track.def.terrain?.hills || []) {
        const d = Math.hypot(x - hl.c[0], z - hl.c[1]) / hl.r;
        if (d < 1) { const k = 1 - d * d; h += hl.h * k * k * (0.85 + 0.3 * env.fbm(x * 0.03, z * 0.03, 2)); }
      }
      return h;
    },
    color(x, h, z, env, c) {
      const sd = env.sdf(x, z);
      if (h < -0.08) { c.set(0x9ccfe2).lerp(tmpC.set(0x14507c), clamp(-h / 2.4, 0, 1)); return; }
      const n = env.fbm(x * 0.05 + 9, z * 0.05, 3);
      c.set(0xf3f8ff).lerp(tmpC.set(0xc6d6f0), smoothstep(0.35, 0.7, n) * 0.7);
      c.lerp(tmpC.set(0xcfe5f2), 1 - smoothstep(0, 7, sd));                          // glazed shoreline
      const rock = smoothstep(11, 24, h) * smoothstep(0.45, 0.65, env.fbm(x * 0.021 + 4, z * 0.021, 3));
      c.lerp(tmpC.set(0x6f7890), rock * 0.8);
      c.offsetHSL(0, 0, (env.noise(x * 0.9, z * 0.9) - 0.5) * 0.035);
    },
  },
  water: { level: 0, shallow: 0x52c9e0, deep: 0x0a3f6e, foam: 0xf4ffff },
  props: [
    { kind: 'pine', per100: 13, off: [4, 75], scale: [0.85, 1.6], minH: 0.9, minSd: 5, gap: 5, clear: 3.8, sink: -0.1 },
    { kind: 'rock', per100: 3, off: [3, 55], scale: [0.8, 2.0], minH: 0.4, gap: 6, clear: 3, sink: -0.2 },
    { kind: 'spire', per100: 1.6, off: [5, 40], scale: [0.9, 1.6], minH: 0.6, gap: 10, clear: 4, sink: -0.1 },
    { kind: 'igloo', per100: 0.9, off: [12, 45], scale: [1.0, 1.25], minH: 0.8, minSd: 10, faceTrack: true, gap: 20, clear: 9, sink: -0.1 },
    { kind: 'lantern', per100: 3.4, off: [0.8, 1.8], scale: [1, 1], minH: 0.4, gap: 16, clear: 0.5, sink: -0.05, bias: 1, tilt: 0 },
    { kind: 'berg', per100: 2.6, off: [12, 170], scale: [0.8, 2.2], maxH: -2.0, minH: -9, gap: 16, clear: 7, fixedY: -0.25 },
    { kind: 'floe', per100: 5, off: [8, 140], scale: [0.8, 1.8], maxH: -0.6, minH: -9, gap: 8, clear: 4, fixedY: -0.05 },
  ],
  builders: {
    pine: buildPine, rock: buildRock, berg: buildBerg, floe: buildFloe, igloo: buildIgloo, penguin: buildPenguin, spire: buildSpire,
    lantern: { make: buildLantern, unlit: true }, chevron: buildChevron,
  },
  decorate(ctx) {
    const { group, track, field } = ctx;
    const updaters = [];
    // the sea reflects a bluer sky than the pink horizon (keeps the water from going muddy mauve at grazing angles)
    const sea = group.getObjectByName('water'); if (sea?.material?.uniforms?.uSky) sea.material.uniforms.uSky.value.set(0x6f8fd8);
    if (track.def.cave) buildCave(track, group, track.def.cave, field);
    updaters.push(buildPenguins(ctx));
    updaters.push(buildSky(ctx));
    const snow = ambientParticles({ count: 1100, box: [80, 40, 80], vel: [-1.4, -3.4, 0.9], sway: 0.7, size: 0.2, colorA: 0xffffff, colorB: 0xdbe9ff, alpha: 0.9, additive: false, seed: 4 });
    group.add(snow.points); updaters.push(snow.update);
    return updaters;
  },
});
