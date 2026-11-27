// Jungle set pieces (decorate): stone arch bridges over the lower road / river, temple gateways, step pyramid, statue head,
// torches, waterfall + upper river, god-rays, drifting fireflies. All stone is merged into one lit mesh, flames/gems into one unlit mesh.
// Driven by track.def.jungle = { bridges:[{ s, half, total, yS, thick }], gates:[{ s, kind }], pyramid:{ at, size }, statues:[{ at, yaw }],
//                                torches:[[s0, s1, every]], shafts:n } and track.def.terrain.fall / river.
import * as THREE from 'three';
import { frames, P, ribbonGeometry, rippleMaterial, timeUpdater, ambientParticles } from '../kit.js';
import { glowPoints } from '../glow.js';
import { Frame } from '../Track.js';
import { smoothstep, lerp } from '../../core/math.js';

const hash = (a, b = 0, c = 0) => { const s = Math.sin(a * 127.1 + b * 311.7 + c * 74.7) * 43758.5453; return s - Math.floor(s); };
const STONE = [0xa9a58d, 0x9b9780, 0xb5b097, 0x8f8c76, 0xa39f88];
const MOSS = [0x5f8a3e, 0x6f9a48, 0x7aa850, 0x4f7a34];
const TEAL = 0x2fb5a8, GOLD = 0xe0a13a;
const WATER_LEVEL = -0.6;

const V3 = (x, y, z) => new THREE.Vector3(x, y, z);
const col = (i, j, mossy = 0.25) => { const h = hash(i, j, 3); return h < mossy ? MOSS[(h * 40 | 0) % 4] : STONE[(hash(j, i, 9) * 5) | 0]; };

/** A 3D hanging vine (tube segments + leaves) into mesher m. */
function vine(m, x, y, z, len, seed = 0) {
  let px = x, py = y, pz = z; const n = 4;
  for (let k = 1; k <= n; k++) {
    const t = k / n, nx = x + Math.sin(t * 5 + seed) * 0.25, nz = z + Math.cos(t * 4 + seed) * 0.25, ny = y - len * t;
    m.tube({ x: px, y: py, z: pz }, { x: nx, y: ny, z: nz }, 0.05, 0.04, 4, 0x2f7a35);
    if (k % 2 === 0) m.tri({ x: nx, y: ny, z: nz }, { x: nx + 0.38, y: ny - 0.15, z: nz + 0.05 }, { x: nx + 0.05, y: ny - 0.42, z: nz + 0.32 }, 0x5cb64e);
    px = nx; py = ny; pz = nz;
  }
}

/** Blocky stone surface from a parametric patch. P(u,v)->Vector3, nu x nv blocks, outward normal n. */
function blocks(m, Pf, nu, nv, n, seed, mossBias = 0) {
  for (let i = 0; i < nu; i++) for (let j = 0; j < nv; j++) {
    const c = col(i + seed, j, 0.14 + mossBias * (1 - j / nv));
    m.quad(Pf(i / nu, j / nv), Pf((i + 1) / nu, j / nv), Pf(i / nu, (j + 1) / nv), Pf((i + 1) / nu, (j + 1) / nv), c, n);
  }
}

export function decorateJungle({ group, track, field, theme, rng, Mesher }) {
  const def = track.def.jungle || {};
  const stone = new Mesher(), glow = new Mesher();
  const halos = [];     // torch / gem halos for glowPoints
  const updaters = [];
  const hAt = (x, z) => field.height(x, z);

  // ---------------------------------------------------------------- torches
  const torch = (x, y, z, h = 2.3, halo = true) => {
    stone.tube({ x, y: y - 0.2, z }, { x, y: y + h, z }, 0.11, 0.08, 5, 0x5a3f27);
    stone.cyl(0.32, 0.14, 0.3, 6, 0x6f6a58, { x, y: y + h + 0.1, z });
    glow.cone(0.26, 0.75, 5, 0xff8a1f, { x, y: y + h + 0.62, z });
    glow.cone(0.14, 0.5, 5, 0xffe27a, { x, y: y + h + 0.5, z });
    if (halo) halos.push({ x, y: y + h + 0.7, z, color: 0xff8a2c, size: 3.4, phase: hash(x, z, 1) });
  };

  // ---------------------------------------------------------------- stone arch bridges (road over road / river)
  for (const b of def.bridges || []) {
    const sc = b.s, half = b.half ?? 13, tot = b.total ?? 34, thick = b.thick ?? 1.15, base = b.base ?? -4.5;
    const frs = frames(track, sc - tot, sc + tot, 1.5);
    const c0 = frs[Math.floor(frs.length / 2)];
    const cb = c0.corridor + 0.45;                         // deck half width incl. parapet
    const ycrown = c0.pos.y - thick;
    const soffit = (ds) => { const t = Math.min(1, Math.abs(ds) / half); return b.yS + (ycrown - b.yS) * (1 - t * t); };
    const down = V3(0, -1, 0);
    const at = (fr, lat, y) => V3(fr.pos.x + fr.r.x * lat, y, fr.pos.z + fr.r.z * lat);
    for (let j = 0; j < frs.length - 1; j++) {
      const a = frs[j], c = frs[j + 1];
      const da = a.s - sc, dc = c.s - sc;
      const inA = Math.abs(da) <= half + 1e-3, inC = Math.abs(dc) <= half + 1e-3;
      const topA = track.heightAt(a, cb) - 0.6, topC = track.heightAt(c, cb) - 0.6;
      const topAl = track.heightAt(a, -cb) - 0.6, topCl = track.heightAt(c, -cb) - 0.6;
      const yA = inA ? soffit(da) : base, yC = inC ? soffit(dc) : base;
      // outer faces (stone block courses)
      for (const [sg, tA, tC] of [[1, topA, topC], [-1, topAl, topCl]]) {
        const nv = Math.max(1, Math.round(((tA + tC) / 2 - (yA + yC) / 2) / 0.95));
        blocks(stone, (u, v) => at(u < 0.5 ? a : c, sg * cb, lerp(u < 0.5 ? yA : yC, u < 0.5 ? tA : tC, v)), 1, nv, V3(a.r.x * sg, 0, a.r.z * sg), j * 3 + (sg > 0 ? 1 : 7), 0.35);
      }
      // soffit (underside) – only where the deck is open
      if (inA && inC) {
        const nu = 6;
        for (let i = 0; i < nu; i++) {
          const l0 = -cb + (2 * cb * i) / nu, l1 = -cb + (2 * cb * (i + 1)) / nu;
          stone.quad(at(a, l0, yA), at(a, l1, yA), at(c, l0, yC), at(c, l1, yC), col(i + j * 5, j, 0.1), down);
        }
        // voussoir band along both portal edges (protruding ring of lighter stones)
        for (const sg of [-1, 1]) {
          const cc = (j & 1) ? 0xd2ccb2 : 0xbab49a, o = cb + 0.3;
          stone.quad(at(a, sg * o, yA), at(a, sg * o, yA + 0.65), at(c, sg * o, yC), at(c, sg * o, yC + 0.65), cc, V3(a.r.x * sg, 0, a.r.z * sg));
          stone.quad(at(a, sg * cb, yA), at(a, sg * o, yA), at(c, sg * cb, yC), at(c, sg * o, yC), cc, down);
          stone.quad(at(a, sg * cb, yA + 0.65), at(a, sg * o, yA + 0.65), at(c, sg * cb, yC + 0.65), at(c, sg * o, yC + 0.65), cc, V3(0, 1, 0));
        }
        if (j % 5 === 2) vine(stone, a.pos.x + a.r.x * (hash(j, 1) - 0.5) * cb * 1.6, yA, a.pos.z + a.r.z * (hash(j, 1) - 0.5) * cb * 1.6, 1.2 + hash(j, 2) * 1.3, j);
      }
    }
    // pier faces
    for (const sgn of [-1, 1]) {
      const fr = track.frameAt(sc + sgn * half, new Frame());
      const nrm = V3(-fr.f.x * sgn, 0, -fr.f.z * sgn);
      const yTop = soffit(sgn * half);
      blocks(stone, (u, v) => at(fr, -cb + 2 * cb * u, lerp(base + 3, yTop, v)), 8, Math.max(2, Math.round((yTop - base - 3) / 0.95)), nrm, 41 + sgn, 0.7);
    }
    // end pylons with torches
    for (const sgn of [-1, 1]) for (const side of [-1, 1]) {
      const fr = track.frameAt(sc + sgn * tot, new Frame());
      const lat = side * (fr.corridor + 0.1), y0 = track.heightAt(fr, lat);
      const yaw = Math.atan2(fr.f.x, fr.f.z), x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
      stone.box(1.5, 2.4, 1.5, STONE[1], { x, y: y0 + 1.0, z, ry: yaw });
      stone.box(1.8, 0.3, 1.8, STONE[2], { x, y: y0 + 2.3, z, ry: yaw });
      stone.cone(1.1, 0.7, 4, MOSS[1], { x, y: y0 + 2.8, z, ry: yaw + 0.785 });
      glow.box(0.7, 0.22, 0.05, TEAL, { x: x + fr.f.x * 0.78 * -sgn, y: y0 + 1.4, z: z + fr.f.z * 0.78 * -sgn, ry: yaw });
      glow.box(0.7, 0.22, 0.05, TEAL, { x: x + fr.f.x * 0.78 * sgn, y: y0 + 1.4, z: z + fr.f.z * 0.78 * sgn, ry: yaw });
      torch(x + fr.r.x * side * 1.7, y0 + 0.4, z + fr.r.z * side * 1.7, 1.8);
    }
  }

  // ---------------------------------------------------------------- temple gateways
  const gateBox = (fr, yaw, lx, y, lz, w, h, d, color, extra = {}) =>
    stone.box(w, h, d, color, { x: fr.pos.x + fr.r.x * lx + Math.sin(yaw) * lz, y, z: fr.pos.z + fr.r.z * lx + Math.cos(yaw) * lz, ry: yaw, ...extra });
  const gateGlow = (fr, yaw, lx, y, lz, w, h, d, color) =>
    glow.box(w, h, d, color, { x: fr.pos.x + fr.r.x * lx + Math.sin(yaw) * lz, y, z: fr.pos.z + fr.r.z * lx + Math.cos(yaw) * lz, ry: yaw });
  const gates = def.gates || [];
  gates.forEach((g, gi) => {
    const fr = track.frameAt(g.s, new Frame());
    const yaw = Math.atan2(fr.f.x, fr.f.z), half = fr.corridor + 1.9;
    const yRef = fr.pos.y - 0.4;
    const kind = g.kind || 'sun';
    for (const sg of [-1, 1]) {
      const lx = sg * half, yb = yRef;
      gateBox(fr, yaw, lx, yb - 1.0 + 0.5, 0, 3.2, 2.6 + 0, 3.2, STONE[3]);            // buried plinth
      gateBox(fr, yaw, lx, yb + 0.55, 0, 3.0, 0.5, 3.0, STONE[2]);
      for (let c = 0; c < 6; c++) {
        const w = 2.15 - c * 0.04, cy = yb + 0.8 + c * 1.25 + 0.62;
        gateBox(fr, yaw, lx, cy, 0, w, 1.2, w, c < 2 && hash(c, gi, sg) < 0.55 ? MOSS[c] : STONE[(c + gi + (sg > 0)) % 5]);
        if (c === 2 || c === 4) gateBox(fr, yaw, lx, cy, 0, w + 0.14, 0.28, w + 0.14, c === 2 ? TEAL : GOLD);
      }
      const capY = yb + 0.8 + 6 * 1.25 + 0.3;
      gateBox(fr, yaw, lx, capY, 0, 3.0, 0.6, 3.0, STONE[0]);
      gateBox(fr, yaw, lx, capY + 0.5, 0, 2.5, 0.4, 2.5, STONE[2]);
      // idol on the lintel above the pillar
      const iy = yb + 9.3 + 2.0 + 0.6;
      gateBox(fr, yaw, lx, iy, 0, 1.3, 1.2, 1.3, STONE[4]);
      gateBox(fr, yaw, lx, iy + 1.0, 0, 1.1, 0.9, 1.1, STONE[1]);
      for (const e of [-1, 1]) {
        for (const f of [-1, 1]) gateGlow(fr, yaw, lx + e * 0.28, iy + 1.1, f * 0.57, 0.26, 0.2, 0.06, kind === 'serpent' ? 0xbaff4a : 0x4af0dc);
        halos.push({ x: fr.pos.x + fr.r.x * (lx + e * 0.28), y: iy + 1.1, z: fr.pos.z + fr.r.z * (lx + e * 0.28), color: 0x4af0dc, size: 1.1, phase: gi + e });
      }
      if (kind === 'monkey') { gateBox(fr, yaw, lx + sg * 0.9, iy + 0.3, 0, 0.5, 0.5, 0.5, STONE[4]); gateBox(fr, yaw, lx, iy + 1.65, 0, 0.5, 0.35, 0.5, MOSS[1]); }
      torch(fr.pos.x + fr.r.x * (lx - sg * 1.25) + Math.sin(yaw) * 0.0, yb + 0.3, fr.pos.z + fr.r.z * (lx - sg * 1.25), 2.3);
    }
    // lintel
    const ly = yRef + 9.3 + 0.75;
    const len = half * 2 + 3.0;
    gateBox(fr, yaw, 0, ly, 0, len, 1.5, 2.5, STONE[2]);
    for (const [k, c] of [[-1, TEAL], [1, GOLD]]) gateBox(fr, yaw, 0, ly + (k > 0 ? 0.0 : 0.0), k * 1.27, len * 0.8, 0.2, 0.06, c);
    gateBox(fr, yaw, 0, ly + 0.97, 0, len + 0.5, 0.45, 2.9, STONE[0]);
    for (let k = 0; k < 15; k++) for (const f of [-1, 1]) gateBox(fr, yaw, -len / 2 + 0.6 + k * (len - 1.2) / 14, ly - 0.9, f * 1.1, 0.42, 0.34, 0.3, STONE[(k + 1) % 5]);
    for (let k = 0; k < 6; k++) gateBox(fr, yaw, -len / 2 + 1.5 + k * (len - 3) / 5, ly + 1.2, 0, 0.9, 0.4, 2.2, k % 2 ? MOSS[k % 4] : STONE[k % 5]);
    // medallion (both faces)
    for (const f of [-1, 1]) {
      const px = fr.pos.x + Math.sin(yaw) * f * 1.3, pz = fr.pos.z + Math.cos(yaw) * f * 1.3;
      stone.cyl(1.15, 1.15, 0.22, 16, GOLD, { x: px, y: ly, z: pz, rx: Math.PI / 2, ry: yaw });
      glow.cyl(0.62, 0.62, 0.26, 12, kind === 'serpent' ? 0xbaff4a : 0x4af0dc, { x: px, y: ly, z: pz, rx: Math.PI / 2, ry: yaw });
      for (let r = 0; r < 12; r++) { const a = r / 12 * Math.PI * 2; stone.cone(0.12, 0.55, 3, GOLD, { x: px + fr.r.x * Math.cos(a) * 1.45, y: ly + Math.sin(a) * 1.45, z: pz + fr.r.z * Math.cos(a) * 1.45, rz: a - Math.PI / 2, ry: yaw }); }
    }
    halos.push({ x: fr.pos.x, y: ly, z: fr.pos.z, color: kind === 'serpent' ? 0xbaff4a : 0x4af0dc, size: 4.2, phase: gi * 0.7 });
    if (kind === 'serpent') {        // coiled serpent along the lintel top
      let px = -len / 2 + 1.2;
      for (let k = 0; k < 22; k++) {
        const lx = -len / 2 + 1.2 + k * (len - 2.4) / 21, wob = Math.sin(k * 0.9) * 0.55;
        gateBox(fr, yaw, lx, ly + 2.35 + Math.abs(Math.sin(k * 0.9)) * 0.5, wob, 0.95, 0.6, 0.8, k % 2 ? 0x3a9a6a : 0xd9c04a);
        px = lx;
      }
      gateBox(fr, yaw, px + 0.9, ly + 2.7, 0, 1.0, 0.8, 0.9, 0x3a9a6a);
    }
    // hanging vines
    for (let k = 0; k < 9; k++) {
      const lx = -half - 0.6 + (k + hash(k, gi)) * (2 * half + 1.2) / 9, f = k % 2 ? 1 : -1;
      vine(stone, fr.pos.x + fr.r.x * lx + Math.sin(yaw) * f * 1.35, ly - 0.8, fr.pos.z + fr.r.z * lx + Math.cos(yaw) * f * 1.35, 1.4 + hash(k, gi, 4) * 2.6, k + gi);
    }
  });

  // ---------------------------------------------------------------- step pyramid
  if (def.pyramid) {
    const { at: pa, size: S0 = 34 } = def.pyramid;
    const gy = hAt(pa[0], pa[1]) - 0.5;
    const tiers = def.pyramid.tiers ?? 5, th = 3.4;
    for (let k = 0; k < tiers; k++) {
      const s = S0 - k * 6, y = gy + k * th + th / 2;
      if (k === 0) stone.box(s + 1, 4, s + 1, STONE[3], { x: pa[0], y: gy - 1.2, z: pa[1] });
      stone.box(s, th, s, STONE[(k + 1) % 5], { x: pa[0], y, z: pa[1] });
      stone.box(s + 0.5, 0.4, s + 0.5, STONE[0], { x: pa[0], y: y + th / 2 - 0.2, z: pa[1] });
      stone.box(s - 0.6, 0.26, s - 0.6, MOSS[k % 4], { x: pa[0], y: y + th / 2 + 0.13, z: pa[1] });
      for (let q = 0; q < 6; q++) {     // vines draped on the faces
        const face = (hash(k, q, 5) * 4) | 0, t = (hash(k, q, 6) - 0.5) * s * 0.85, e = s / 2 + 0.1;
        const px = pa[0] + (face === 0 ? e : face === 1 ? -e : t), pz = pa[1] + (face === 2 ? e : face === 3 ? -e : t);
        vine(stone, px, y + th / 2 - 0.2, pz, 1.6 + hash(k, q, 7) * 1.8, k + q);
      }
    }
    const top = gy + tiers * th, ss = S0 - tiers * 6 + 6;
    stone.box(ss - 2, 3.4, ss - 2, STONE[2], { x: pa[0], y: top + 1.7, z: pa[1] });
    stone.cone((ss - 1) * 0.78, 3.0, 4, MOSS[0], { x: pa[0], y: top + 4.9, z: pa[1], ry: Math.PI / 4 });
    glow.box(ss - 1.9, 1.0, 0.15, 0x4af0dc, { x: pa[0] + (ss - 2) / 2 + 0.05, y: top + 1.7, z: pa[1], ry: Math.PI / 2 });
    halos.push({ x: pa[0] + (ss - 2) / 2 + 1, y: top + 1.7, z: pa[1], color: 0x4af0dc, size: 5, phase: 2 });
    for (const sx of [-1, 1]) for (const sz of [-1, 1]) torch(pa[0] + sx * (ss / 2 + 0.2), top + 0.1, pa[1] + sz * (ss / 2 + 0.2), 2.0);
    // staircase on the +x face
    const topHalf = (S0 - tiers * 6) / 2 + 0.6, startX = S0 / 2 + 4, nSteps = tiers * 3 + 2, rise = (tiers * th) / nSteps, run = (startX - topHalf) / nSteps;
    for (let k = 0; k < nSteps; k++) {
      const hgt = (k + 1) * rise;
      stone.box(run + 0.08, hgt, 6.2, k & 1 ? STONE[2] : STONE[0], { x: pa[0] + startX - (k + 0.5) * run, y: gy + hgt / 2, z: pa[1] });
    }
    for (const sz of [-1, 1]) for (let k = 0; k < 3; k++) { stone.box(1.2, 1.4, 1.2, STONE[k % 5], { x: pa[0] + startX + 1.0 - k * 1.5, y: gy + 0.65 + k * 1.5, z: pa[1] + sz * 3.8 }); }
  }

  // ---------------------------------------------------------------- giant stone head(s)
  for (const st of def.statues || []) {
    const [x, z] = st.at, y = hAt(x, z) - 1.5, yaw = st.yaw ?? 0, sc = st.scale ?? 1;
    const o = (lx, ly, lz) => ({ x: x + (Math.cos(yaw) * lx + Math.sin(yaw) * lz) * sc, y: y + ly * sc, z: z + (-Math.sin(yaw) * lx + Math.cos(yaw) * lz) * sc });
    const bx = (lx, ly, lz, w, h, d, c) => stone.box(w * sc, h * sc, d * sc, c, { ...o(lx, ly, lz), ry: yaw });
    bx(0, 1.5, 0, 6, 3, 5.4, STONE[3]);               // neck / shoulders buried
    bx(0, 5.2, 0, 5, 5.2, 4.6, STONE[0]);             // head
    bx(0, 8.0, -0.1, 5.4, 0.8, 4.9, STONE[2]);        // brow cap
    bx(0, 9.0, 0, 5.2, 1.2, 4.6, MOSS[0]);            // moss hair
    bx(0, 6.0, 2.5, 0.9, 1.9, 1.0, STONE[2]);         // nose
    bx(0, 3.5, 2.5, 3.0, 0.7, 0.5, STONE[1]);         // mouth slab
    bx(0, 4.2, 2.4, 0.4, 0.3, 0.3, 0x2a2a22);
    for (const e of [-1, 1]) {
      bx(e * 1.4, 6.6, 2.35, 1.5, 0.4, 0.6, STONE[1]); // brow
      stone.box(1.0 * sc, 0.8 * sc, 0.3 * sc, 0x1d1f18, { ...o(e * 1.4, 6.1, 2.4), ry: yaw });
      glow.box(0.5 * sc, 0.5 * sc, 0.2 * sc, 0x4af0dc, { ...o(e * 1.4, 6.1, 2.55), ry: yaw });
      const p = o(e * 1.4, 6.1, 3.0); halos.push({ x: p.x, y: p.y, z: p.z, color: 0x4af0dc, size: 2.4 * sc, phase: e + 3 });
      bx(e * 2.7, 5.4, 0.4, 0.6, 1.6, 1.6, STONE[4]); // ear
    }
    for (let k = 0; k < 5; k++) { const p = o(-2.4 + k * 1.2, 8.4, 2.0); vine(stone, p.x, p.y, p.z, (2.2 + hash(k, 3) * 2.4) * sc, k); }
  }

  // ---------------------------------------------------------------- torches along selected stretches
  for (const [s0, s1, every] of def.torches || []) {
    let side = 1;
    for (let s = s0; s < s1; s += every) {
      const fr = track.frameAt(s, new Frame());
      const lat = side * (fr.corridor + 1.1);
      torch(fr.pos.x + fr.r.x * lat, track.heightAt(fr, side * fr.corridor) - 0.3, fr.pos.z + fr.r.z * lat, 2.4);
      side = -side;
    }
  }

  // ---------------------------------------------------------------- merge stone + glow
  const stoneMesh = new THREE.Mesh(stone.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true, side: THREE.DoubleSide }));
  stoneMesh.castShadow = true; stoneMesh.receiveShadow = true; stoneMesh.name = 'ruins';
  group.add(stoneMesh);
  if (glow.triangles) { const gm = new THREE.Mesh(glow.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false })); gm.name = 'ruinsGlow'; group.add(gm); }

  // ---------------------------------------------------------------- waterfall + upper river
  const T = track.def.terrain || {};
  const F = T.fall;
  const waterMats = [];
  let sprayList = [];
  if (F) {
    const B = field.bounds, cell = field.cell;
    const i0 = Math.ceil((F.x - F.w / 2 - B.minX) / cell), i1 = Math.floor((F.x + F.w / 2 - B.minX) / cell);
    const rows = [];
    for (let j = Math.floor((F.z0 - (F.ramp ?? 14) - 12 - B.minZ) / cell); j <= Math.ceil((F.z0 + 10 - B.minZ) / cell); j++) {
      const z = B.minZ + j * cell, ys = [];
      for (let i = i0; i <= i1; i++) ys.push(hAt(B.minX + i * cell, z));
      rows.push({ z, ys });
    }
    // keep rows from the lip (first row whose height >= top - 2.2) down to the first row below the water
    let lip = rows.findIndex(r => Math.min(...r.ys) >= F.height - 2.4);
    if (lip < 0) lip = 0;
    let end = rows.length - 1;
    for (let k = lip; k < rows.length; k++) if (rows[k].ys.every(y => y < WATER_LEVEL + 0.1)) { end = k; break; }
    const sel = rows.slice(lip, end + 1);
    const pos = [], uv = [], idx = [];
    const nI = i1 - i0 + 1;
    sel.forEach((r, k) => {
      for (let q = 0; q < nI; q++) {
        const x = B.minX + (i0 + q) * cell;
        pos.push(x, Math.max(r.ys[q] + 0.7, WATER_LEVEL + 0.05), r.z + 0.5);
        uv.push(q / (nI - 1), 1 - k / (sel.length - 1));
      }
    });
    for (let k = 0; k < sel.length - 1; k++) for (let q = 0; q < nI - 1; q++) { const a = k * nI + q; idx.push(a, a + nI, a + 1, a + 1, a + nI, a + nI + 1); }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); g.computeBoundingSphere();
    const fm = waterfallMaterial(); waterMats.push(fm);
    const sheet = new THREE.Mesh(g, fm); sheet.name = 'waterfall'; sheet.renderOrder = 3; group.add(sheet);
    // rock lip + side rocks
    const lipRow = sel[0], rockM = new Mesher();
    for (let q = -1; q <= nI; q++) {
      const x = B.minX + (i0 + q) * cell;
      rockM.add(new THREE.IcosahedronGeometry(1, 0), { x, y: (lipRow.ys[Math.min(Math.max(q, 0), nI - 1)] ?? F.height) + 0.2, z: lipRow.z - 1.2, sx: 3.0, sy: 1.6, sz: 2.6, ry: q }, (q + 5) % 3 ? 0x7d8570 : 0x6d7a60);
    }
    const lastRow = sel[sel.length - 1];
    for (let q = 0; q < 7; q++) rockM.add(new THREE.IcosahedronGeometry(1, 1), { x: F.x + (q - 3) * 4.6 + hash(q, 2) * 2, y: WATER_LEVEL + 0.2, z: lastRow.z + 1.5 + hash(q, 4) * 4, sx: 2 + hash(q, 5), sy: 1.1, sz: 1.7, ry: q }, (x, y) => (y > WATER_LEVEL + 0.9 ? 0x6f9a48 : 0x7d8570));
    const rocks = new THREE.Mesh(rockM.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }));
    rocks.castShadow = true; rocks.name = 'fallRocks'; group.add(rocks);
    // upper river ribbon over the plateau
    const lipZ = lipRow.z - 1.5, y = F.height - 0.8, pts = [];
    for (let k = 0; k <= 14; k++) pts.push({ x: F.x + Math.sin(k * 0.5) * 2.5, y, z: lipZ - k * 7, w: F.w * 0.5 + 0.5, dx: 1, dz: 0 });
    const rm = rippleMaterial({ color: 0x9be8c8, deep: 0x2a8f8a, alpha: 0.78, sun: theme.sky.sunDir }); waterMats.push(rm);
    const river = new THREE.Mesh(ribbonGeometry(pts, 8), rm); river.name = 'upperRiver'; river.renderOrder = 3; group.add(river);
    // mist + spray at the foot
    const fx = F.x, fz = lastRow.z + 4;
    for (let k = 0; k < 16; k++) sprayList.push({ x: fx + (hash(k, 1) - 0.5) * F.w * 1.4, y: WATER_LEVEL + 1.0 + hash(k, 2) * 4.5, z: fz + (hash(k, 3) - 0.3) * 9, color: 0x3d5650, size: 7 + hash(k, 4) * 5, phase: hash(k, 5) });
    for (let k = 0; k < 14; k++) sprayList.push({ x: fx + (hash(k, 6) - 0.5) * F.w * 0.9, y: WATER_LEVEL + 0.5 + hash(k, 7) * 3, z: fz - 1 + hash(k, 8) * 4, color: 0xcfffe8, size: 1.4 + hash(k, 9) * 1.4, phase: hash(k, 10) });
    // small rainbow-ish sheen arc (very faint, additive)
    updaters.push(timeUpdater(waterMats));
  }

  // ---------------------------------------------------------------- halos (torches, gems, mist)
  {
    const flickerPts = glowPoints(halos, { twinkle: 0.0, flicker: 0.22, fogNear: 70, fogFar: 300, name: 'torchHalos' });
    group.add(flickerPts); updaters.push((dt, t, cam) => flickerPts.update(dt, t, cam));
    if (sprayList.length) {
      const mist = glowPoints(sprayList, { twinkle: 0.12, fogNear: 120, fogFar: 380, name: 'mist' });
      group.add(mist); updaters.push((dt, t, cam) => mist.update(dt, t, cam));
    }
  }

  // ---------------------------------------------------------------- god-rays
  const nShafts = def.shafts ?? 12;
  if (nShafts) {
    const mat = shaftMaterial();
    const m = new Mesher();   // not used for UV quads: build geometry directly
    const pos = [], uv = [], idx = [];
    const sun = new THREE.Vector3(...theme.sky.sunDir).normalize();
    const lean = new THREE.Vector2(-sun.x / sun.y, -sun.z / sun.y);        // horizontal shift per metre of height (away from the sun)
    for (let k = 0; k < nShafts; k++) {
      const s = (k + hash(k, 9)) / nShafts * track.length, fr = track.frameAt(s, new Frame());
      const side = k % 2 ? 1 : -1, lat = side * (fr.corridor + 3 + hash(k, 3) * 9);
      const x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat, y0 = Math.max(hAt(x, z), fr.pos.y - 0.5) - 0.2, H = 19 + hash(k, 5) * 6, w = 3.2 + hash(k, 6) * 2.8;
      for (let p = 0; p < 2; p++) {
        const ang = p * Math.PI / 2 + hash(k, 7) * 1.2, dx = Math.cos(ang), dz = Math.sin(ang), base = pos.length / 3;
        for (const [hy, ww] of [[0, w * 0.55], [H, w * 1.1]]) for (const sg of [-1, 1]) {
          pos.push(x + dx * ww * sg + lean.x * hy, y0 + hy, z + dz * ww * sg + lean.y * hy);
          uv.push(sg > 0 ? 1 : 0, hy / H);
        }
        idx.push(base, base + 1, base + 2, base + 1, base + 3, base + 2);
      }
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); g.computeBoundingSphere();
    const mesh = new THREE.Mesh(g, mat); mesh.name = 'godrays'; mesh.renderOrder = 5; mesh.frustumCulled = false;
    group.add(mesh); updaters.push((dt, t) => { mat.uniforms.uTime.value = t; });
  }

  // ---------------------------------------------------------------- fireflies / pollen
  const amb = ambientParticles({ count: 260, box: [80, 16, 80], vel: [0.15, 0.3, 0.05], sway: 1.6, size: 0.26, colorA: 0xfff2a0, colorB: 0xb6ff8a, alpha: 0.85, additive: true, seed: 3 });
  group.add(amb.points); updaters.push(amb.update);
  return updaters;
}

// ---------------------------------------------------------------- shaders
const NOISE = /* glsl */`
float h21(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vn(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
  return mix(mix(h21(i), h21(i + vec2(1.0, 0.0)), f.x), mix(h21(i + vec2(0.0, 1.0)), h21(i + vec2(1.0, 1.0)), f.x), f.y); }`;

function waterfallMaterial() {
  return new THREE.ShaderMaterial({
    uniforms: THREE.UniformsUtils.merge([THREE.UniformsLib.fog, { uTime: { value: 0 } }]),
    vertexShader: `varying vec2 vUv;
#include <fog_pars_vertex>
void main() { vUv = uv; vec4 mvPosition = modelViewMatrix * vec4(position, 1.0); gl_Position = projectionMatrix * mvPosition;
#include <fog_vertex>
}`,
    fragmentShader: `uniform float uTime; varying vec2 vUv;
#include <fog_pars_fragment>
${NOISE}
void main() {
  float sx = vUv.x * 14.0;
  float a = vn(vec2(sx, vUv.y * 2.2 + uTime * 1.7));
  float b = vn(vec2(sx * 2.3 + 4.0, vUv.y * 5.5 + uTime * 3.1));
  float w = smoothstep(0.32, 0.85, a * 0.6 + b * 0.5);
  vec3 col = mix(vec3(0.46, 0.82, 0.86), vec3(1.0), w);
  float edge = smoothstep(0.0, 0.1, vUv.x) * smoothstep(1.0, 0.9, vUv.x);
  float foam = smoothstep(0.16, 0.0, vUv.y) + smoothstep(0.93, 1.0, vUv.y) * 0.5;
  col = mix(col, vec3(1.0), clamp(foam, 0.0, 1.0));
  float alpha = (0.62 + 0.38 * w) * (0.55 + 0.45 * edge);
  gl_FragColor = vec4(col, alpha);
#include <fog_fragment>
}`,
    transparent: true, depthWrite: false, side: THREE.DoubleSide, fog: true, toneMapped: false,
  });
}

function shaftMaterial() {
  return new THREE.ShaderMaterial({
    uniforms: { uTime: { value: 0 } },
    vertexShader: `varying vec2 vUv; varying float vDepth; void main() { vUv = uv; vec4 mv = modelViewMatrix * vec4(position, 1.0); vDepth = -mv.z; gl_Position = projectionMatrix * mv; }`,
    fragmentShader: `uniform float uTime; varying vec2 vUv; varying float vDepth;
${NOISE}
void main() {
  float across = smoothstep(0.0, 0.5, vUv.x) * smoothstep(1.0, 0.5, vUv.x);
  float along = smoothstep(0.0, 0.22, vUv.y) * (1.0 - smoothstep(0.55, 1.0, vUv.y) * 0.65);
  float shimmer = 0.75 + 0.25 * vn(vec2(vUv.x * 5.0 + uTime * 0.3, vUv.y * 3.0 - uTime * 0.5));
  float near = smoothstep(2.0, 14.0, vDepth), far = 1.0 - smoothstep(110.0, 260.0, vDepth);
  float a = across * across * along * shimmer * near * far * 0.2;
  gl_FragColor = vec4(vec3(1.0, 0.93, 0.66) * a, 1.0);
}`,
    transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false, toneMapped: false,
  });
}
