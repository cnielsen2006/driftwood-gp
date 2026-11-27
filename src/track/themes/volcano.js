// Theme `volcano` - Cinder Peak: a smoking volcano under a dark red-orange sky with ash haze. Obsidian road with glowing edge kerbs and
// cracks, lava rivers / falls beside the road (carved into the terrain, animated lava ribbons), a lava canyon under the road gap,
// basalt columns, charred trees, embers + falling ash, a smoke plume and crater eruptions (GPU ballistic bombs).
// Track-specific data lives in the track def: terrain.volcano {c, R, H, crater}, terrain.rivers [{from,to,side,off,w}] (parallel to the road),
// terrain.lava [{pts:[[x,z],...], w, fall?}] (free polylines), and sections [{gap:true}] (a lava river is carved under every gap automatically).
import * as THREE from 'three';
import { clamp, lerp, smoothstep } from '../../core/math.js';
import { registerTheme } from '../themes.js';
import { Mesher } from '../geo.js';
import { lavaMaterial, ribbonGeometry, ambientParticles, timeUpdater } from '../kit.js';
import { glowPoints } from '../glow.js';

const hash3 = (x, y, z) => { const s = Math.sin(x * 127.1 + y * 311.7 + z * 74.7) * 43758.5453; return s - Math.floor(s); };
const tmpC = new THREE.Color(), tmpC2 = new THREE.Color();
const mixHex = (a, b, t) => tmpC.set(a).lerp(tmpC2.set(b), clamp(t, 0, 1)).getHex();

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

// ---------------------------------------------------------------- lava layout (shared by terrain carving, colouring and ribbon meshes)
function prepareLava(env) {
  if (env._lava) return env._lava;
  const track = env.track, T = track.def.terrain || {};
  const paths = [];
  for (const r of T.rivers || []) {
    const pts = [];
    for (let s = r.from; s <= r.to + 0.01; s += 5) {
      const fr = track.frameAt(s), lat = r.side * (fr.corridor + (r.off ?? 11) + (r.w ?? 5) * 0.5);
      pts.push({ x: fr.pos.x + fr.r.x * lat, z: fr.pos.z + fr.r.z * lat });
    }
    paths.push({ pts, w: r.w ?? 5, flow: r.flow ?? 0.35 });
  }
  for (const l of T.lava || []) paths.push({ pts: l.pts.map(p => ({ x: p[0], z: p[1] })), w: l.w ?? 5, flow: l.fall ? 0.9 : 0.35 });
  // a lava river under every gap, running across the road from the volcano (left) side to the outside
  for (const g of track.gaps) {
    const fr = track.frameAt((g.from + g.to) / 2), pts = [];
    for (let lat = -150; lat <= 130; lat += 7) pts.push({ x: fr.pos.x + fr.r.x * lat, z: fr.pos.z + fr.r.z * lat });
    // pts run from left (-r) to right (+r); for the ridge heading west the volcano is on the left
    paths.push({ pts, w: (g.to - g.from) * 0.5 + 1.5, flow: 0.5, gap: true });
  }
  // resample every ~3.5 m, record segments
  const segs = [];
  for (const p of paths) {
    const out = [];
    for (let i = 0; i < p.pts.length - 1; i++) {
      const a = p.pts[i], b = p.pts[i + 1], L = Math.hypot(b.x - a.x, b.z - a.z), n = Math.max(1, Math.round(L / 3.5));
      for (let k = 0; k < n; k++) out.push({ x: lerp(a.x, b.x, k / n), z: lerp(a.z, b.z, k / n) });
    }
    out.push(p.pts[p.pts.length - 1]);
    p.pts = out;
    for (let i = 0; i < out.length - 1; i++) segs.push({ ax: out[i].x, az: out[i].z, bx: out[i + 1].x, bz: out[i + 1].z, w: p.w });
  }
  const dist = (x, z) => {
    let best = 1e9, bw = 5;
    for (const s of segs) {
      const dx = s.bx - s.ax, dz = s.bz - s.az, l2 = dx * dx + dz * dz || 1;
      let t = ((x - s.ax) * dx + (z - s.az) * dz) / l2; t = t < 0 ? 0 : t > 1 ? 1 : t;
      const d = Math.hypot(x - (s.ax + dx * t), z - (s.az + dz * t)) - s.w * 0.5;
      if (d < best) { best = d; bw = s.w; }
    }
    return { d: best, w: bw };
  };
  return (env._lava = { paths, segs, dist });
}

// ---------------------------------------------------------------- prop builders
function buildBasalt() {
  const m = new Mesher();
  const spec = [[0, 0, 4.6, 0.62], [0.95, 0.25, 3.3, 0.55], [-0.85, 0.5, 2.6, 0.5], [0.3, -1.0, 3.8, 0.58], [-0.4, -0.95, 1.7, 0.45], [1.5, -0.7, 1.9, 0.48], [-1.45, -0.1, 1.5, 0.45]];
  spec.forEach(([x, z, h, r], i) => {
    const tilt = (hash3(i, 3, 1) - 0.5) * 0.12;
    m.cyl(r * 0.96, r, h, 6, i & 1 ? 0x3a3541 : 0x322e39, { x, y: h / 2 - 0.2, z, rx: tilt, rz: tilt * 0.7, ry: i * 0.5 });
    m.cyl(r * 0.9, r * 0.96, 0.18, 6, 0x5b5360, { x, y: h - 0.2 + 0.05, z, rx: tilt, rz: tilt * 0.7, ry: i * 0.5 });
  });
  m.ico(1.5, 0x2a262e, { y: -0.1, sy: 0.4, sx: 1.8, sz: 1.5 }, 0);
  return m.build();
}

function buildCharred() {
  const m = new Mesher();
  const bark = 0x1d1618, bark2 = 0x2c2024;
  m.tube({ x: 0, y: -0.2, z: 0 }, { x: 0.15, y: 3.2, z: 0.05 }, 0.38, 0.22, 6, bark);
  m.tube({ x: 0.15, y: 3.2, z: 0.05 }, { x: 0.05, y: 5.2, z: -0.1 }, 0.22, 0.07, 5, bark2);
  const br = [[1.5, 2.4, 0.2, 2.6], [-1.3, 2.9, 0.4, 3.9], [0.6, 3.6, -1.3, 4.4], [-0.5, 4.2, -0.9, 5.1], [1.0, 4.3, 0.6, 5.5]];
  for (const [dx, y0, dz, y1] of br) {
    const ox = 0.1 + dx * 0.08;
    m.tube({ x: ox, y: y0, z: dz * 0.1 }, { x: ox + dx, y: y1, z: dz }, 0.12, 0.03, 5, bark);
    m.tube({ x: ox + dx, y: y1, z: dz }, { x: ox + dx * 1.4, y: y1 + 0.9, z: dz * 1.3 }, 0.05, 0.015, 4, bark2);
  }
  m.ico(0.7, 0x2a2024, { x: 0.8, y: -0.1, z: 0.5, sy: 0.5 }, 0);
  return m.build();
}

function buildBoulder() {
  const m = new Mesher();
  const shade = (base, hi, seed) => (x, y, z) => (hash3(Math.round(x * 3), Math.round(y * 3) + seed, Math.round(z * 3)) > 0.93 ? 0x8a3a18 : y > 0.4 ? hi : base);
  m.add(jitterIco(1, 0.55, 3), { x: 0, y: 0.6, z: 0, sx: 1.9, sy: 1.2, sz: 1.6, ry: 0.4 }, shade(0x2c2730, 0x4b4350, 1));
  m.add(jitterIco(1, 0.5, 8), { x: 1.7, y: 0.35, z: 0.6, sx: 1.0, sy: 0.75, sz: 1.0, ry: 1.1 }, shade(0x34303a, 0x554c5a, 2));
  m.add(jitterIco(0, 0.5, 5), { x: -1.4, y: 0.3, z: -0.9, sx: 0.8, sy: 0.6, sz: 0.8 }, shade(0x2a262d, 0x483f4c, 3));
  return m.build();
}

function buildEmberRock() {           // unlit: glowing lava lumps
  const m = new Mesher();
  const col = (x, y, z) => { const h = hash3(Math.round(x * 4), Math.round(y * 4), Math.round(z * 4)); return h > 0.75 ? 0xffd060 : h > 0.4 ? 0xff7a1c : 0xd6410f; };
  m.add(jitterIco(1, 0.5, 11), { x: 0, y: 0.35, z: 0, sx: 1.0, sy: 0.55, sz: 0.9 }, col);
  m.add(jitterIco(0, 0.5, 4), { x: 0.9, y: 0.2, z: 0.4, sx: 0.55, sy: 0.35, sz: 0.5 }, col);
  m.add(jitterIco(0, 0.5, 2), { x: -0.7, y: 0.18, z: -0.5, sx: 0.5, sy: 0.3, sz: 0.5 }, col);
  return m.build();
}

function buildObsidian() {
  const m = new Mesher();
  const spec = [[0, 0, 3.4, 0.55, 0.0, 0.1], [0.8, 0.3, 2.3, 0.4, 0.3, 0.2], [-0.7, -0.3, 2.7, 0.42, -0.25, 0.05], [0.1, -0.9, 1.7, 0.32, 0.1, -0.3]];
  spec.forEach(([x, z, h, r, tx, tz], i) => {
    const top = { x: x + tx * h * 0.5, y: h, z: z + tz * h * 0.5 };
    m.tube({ x, y: -0.2, z }, top, r, r * 0.55, 5, i & 1 ? 0x241b36 : 0x1c1530);
    m.cone(r * 0.55, h * 0.3, 5, 0x6a4ea8, { x: top.x + tx * h * 0.08, y: h + h * 0.13, z: top.z + tz * h * 0.08 });
  });
  m.ico(0.9, 0x2a2230, { y: 0.0, sy: 0.4, sx: 1.4, sz: 1.2 }, 0);
  return m.build();
}

function buildChevron() {
  const m = new Mesher();
  m.tube({ x: -0.9, y: 0, z: 0 }, { x: -0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x2a2428);
  m.tube({ x: 0.9, y: 0, z: 0 }, { x: 0.9, y: 1.6, z: 0 }, 0.07, 0.07, 5, 0x2a2428);
  m.box(2.6, 1.5, 0.12, 0xff8a1f, { y: 2.0 });
  m.box(2.6, 0.12, 0.14, 0x1a1418, { y: 2.8 }); m.box(2.6, 0.12, 0.14, 0x1a1418, { y: 1.2 });
  m.box(1.2, 0.2, 0.16, 0x1a1418, { x: 0.15, y: 2.28, z: 0.01, rz: -0.8 });
  m.box(1.2, 0.2, 0.16, 0x1a1418, { x: 0.15, y: 1.72, z: 0.01, rz: 0.8 });
  return m.build();
}

// ---------------------------------------------------------------- decorate pieces
function buildLavaRibbons(ctx, mats) {
  const { group, field, track } = ctx;
  const L = prepareLava(field.env);
  const river = lavaMaterial({ flow: 0.4, scale: 1.6 }), fall = lavaMaterial({ flow: 1.1, scale: 1.6, glow: 1.15 });
  mats.push(river, fall);
  const glow = [];
  for (const p of L.paths) {
    const raw = p.pts.map(q => field.height(q.x, q.z));
    // smooth, then lift above the carved trough (more on steep reaches)
    let ys = raw.slice();
    for (let pass = 0; pass < 3; pass++) ys = ys.map((_, i) => (ys[Math.max(0, i - 1)] + 2 * ys[i] + ys[Math.min(ys.length - 1, i + 1)]) / 4);
    const pts = p.pts.map((q, i) => {
      const a = p.pts[Math.max(0, i - 1)], b = p.pts[Math.min(p.pts.length - 1, i + 1)];
      let dx = -(b.z - a.z), dz = b.x - a.x; const l = Math.hypot(dx, dz) || 1; dx /= l; dz /= l;
      const slope = Math.abs(ys[Math.min(ys.length - 1, i + 1)] - ys[Math.max(0, i - 1)]) / Math.max(1, l);
      return { x: q.x, y: ys[i] + 0.55 + Math.min(1.8, slope * 1.4), z: q.z, w: p.w * 0.62, dx, dz };
    });
    // river banks: tail the ends narrower so the ribbon blends into the ground
    pts[0].w *= 0.6; pts[pts.length - 1].w *= 0.7;
    const steep = pts.some((q, i) => i > 0 && Math.abs(q.y - pts[i - 1].y) / 3.5 > 0.45);
    const mesh = new THREE.Mesh(ribbonGeometry(pts, 7), steep || p.flow > 0.6 ? fall : river);
    mesh.name = 'lava'; mesh.frustumCulled = false; mesh.renderOrder = 1;
    group.add(mesh);
    for (let i = 0; i < pts.length; i += 4) glow.push({ x: pts[i].x, y: pts[i].y + 1.2, z: pts[i].z, color: 0xff5a14, size: 5.5 + p.w * 0.5, phase: hash3(i, p.w, 1) });
  }
  if (glow.length) { const g = glowPoints(glow, { twinkle: 0.12, fogNear: 40, fogFar: 420, name: 'lavaGlow' }); group.add(g); return g.update; }
  return null;
}

function buildCrater(ctx, mats) {
  const { group, track, field } = ctx;
  const V = track.def.terrain?.volcano; if (!V) return [];
  const [cx, cz] = V.c, cr = V.crater?.r ?? 30;
  const cy = field.height(cx, cz);
  const updaters = [];
  // lava lake in the crater
  const lakeMat = lavaMaterial({ flow: 0.05, scale: 1.0, world: true, glow: 1.15, crust: 0x3a120c });
  mats.push(lakeMat);
  const lake = new THREE.Mesh(new THREE.CircleGeometry(cr * 0.78, 24), lakeMat);
  lake.rotation.x = -Math.PI / 2; lake.position.set(cx, cy + 2.4, cz); lake.name = 'craterLava';
  group.add(lake);
  // big glow over the crater + haze
  const halo = glowPoints([
    { x: cx, y: cy + 14, z: cz, color: 0xff5a1a, size: 70, phase: 0.1 }, { x: cx, y: cy + 40, z: cz, color: 0xff3a10, size: 120, phase: 0.6 },
    { x: cx + 6, y: cy + 90, z: cz - 6, color: 0xb02a10, size: 140, phase: 0.3 },
  ], { twinkle: 0.1, fogNear: 400, fogFar: 3000, name: 'craterGlow' });
  halo.material.uniforms.uAtten.value = 1;
  group.add(halo); updaters.push(halo.update);

  // smoke plume: lit blobs rising and swelling in the wind
  const N = 26, geo = jitterIco(1, 0.35, 21);
  const plume = new THREE.InstancedMesh(geo, new THREE.MeshLambertMaterial({ flatShading: true }), N);
  plume.frustumCulled = false; plume.castShadow = false; plume.name = 'plume';
  const m4 = new THREE.Matrix4(), q = new THREE.Quaternion(), e = new THREE.Euler(), p = new THREE.Vector3(), s3 = new THREE.Vector3(), c = new THREE.Color();
  const seeds = Array.from({ length: N }, (_, i) => ({ ph: i / N, rx: hash3(i, 1, 1) * 6.28, ox: (hash3(i, 2, 2) - 0.5) * 14, oz: (hash3(i, 3, 3) - 0.5) * 14 }));
  group.add(plume);
  updaters.push((dt, t) => {
    for (let i = 0; i < N; i++) {
      const o = seeds[i], u = (t / 26 + o.ph) % 1;
      const sc = (9 + 44 * Math.pow(u, 0.8)) * (1 - smoothstep(0.88, 1, u)) * smoothstep(0, 0.06, u);
      p.set(cx + o.ox + 90 * u * u, cy + 10 + 230 * u, cz + o.oz - 40 * u);
      e.set(o.rx + t * 0.05, o.rx * 2 + t * 0.04, 0); q.setFromEuler(e);
      s3.set(sc, sc * 0.8, sc);
      m4.compose(p, q, s3); plume.setMatrixAt(i, m4);
      c.set(0x2b2326).lerp(tmpC2.set(0x6f6468), smoothstep(0.1, 0.8, u)).lerp(tmpC2.set(0x8a3418), (1 - smoothstep(0, 0.25, u)) * 0.6);
      plume.setColorAt(i, c);
    }
    plume.instanceMatrix.needsUpdate = true; plume.instanceColor.needsUpdate = true;
  });

  // eruption bombs: ballistic glowing blobs launched in bursts
  const B = 90, pos = new Float32Array(B * 3), seed = new Float32Array(B * 4);
  for (let i = 0; i < B; i++) for (let k = 0; k < 4; k++) seed[i * 4 + k] = hash3(i, k, 9);
  const bg = new THREE.BufferGeometry();
  bg.setAttribute('position', new THREE.BufferAttribute(pos, 3)); bg.setAttribute('seed', new THREE.BufferAttribute(seed, 4));
  bg.boundingSphere = new THREE.Sphere(new THREE.Vector3(cx, cy, cz), 1e5);
  const bm = new THREE.ShaderMaterial({
    uniforms: { uTime: { value: 0 }, uC: { value: new THREE.Vector3(cx, cy, cz) }, uScale: { value: 600 } },
    vertexShader: /* glsl */`
attribute vec4 seed; uniform float uTime; uniform vec3 uC; uniform float uScale; varying float vA; varying float vH;
void main() {
  float T = 11.0;
  float age = mod(uTime + 3.0, T) - seed.y * 1.2;
  float life = 6.5;
  float ang = seed.x * 6.2831; float hs = 9.0 + seed.w * 30.0; float vy = 50.0 + seed.z * 38.0;
  vec3 p = uC + vec3(cos(ang) * hs * age, vy * age - 4.5 * age * age, sin(ang) * hs * age);
  float u = clamp(age / life, 0.0, 1.0);
  float alive = step(0.0, age) * step(age, life);
  vec4 mv = viewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mv;
  gl_PointSize = alive > 0.5 ? clamp((6.0 + seed.w * 7.0) * uScale / max(-mv.z, 1.0), 2.0, 60.0) : 0.0;
  vA = alive * (1.0 - smoothstep(0.55, 1.0, u)); vH = 1.0 - u;
}`,
    fragmentShader: /* glsl */`
varying float vA; varying float vH;
void main() { float d = length(gl_PointCoord - 0.5) * 2.0; if (d > 1.0 || vA < 0.01) discard;
  vec3 col = mix(vec3(0.9, 0.18, 0.04), vec3(1.0, 0.78, 0.25), vH * vH);
  gl_FragColor = vec4(col * (pow(1.0 - d, 1.3) + 0.5) * vA, 1.0); }`,
    transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, toneMapped: false,
  });
  const bombs = new THREE.Points(bg, bm); bombs.frustumCulled = false; bombs.renderOrder = 8; bombs.name = 'bombs';
  bombs.onBeforeRender = (r, sc, cam) => { bm.uniforms.uScale.value = r.getDrawingBufferSize(new THREE.Vector2()).y * 0.5 * cam.projectionMatrix.elements[5]; };
  group.add(bombs);
  updaters.push((dt, t) => { bm.uniforms.uTime.value = t; });
  return updaters;
}

function buildRoadCracks(ctx) {
  const { group, track, rng } = ctx;
  const m = new Mesher();
  const L = track.length, up = new THREE.Vector3(0, 1, 0);
  const skip = (s) => track.isGap(s) || track.ramps.some(r => track.deltaS(s, r.s0) > -6 && track.deltaS(s, r.s0) < r.len + 6) || track.pads.some(r => track.deltaS(s, r.s0) > -6 && track.deltaS(s, r.s0) < r.len + 6);
  const crack = (s0, side, len, hot) => {
    const hw = track.frameAt(s0).hw;
    let s = s0, lat = side * hw * (0.93 - Math.random() * 0.1);
    const n = 5 + ((rng() * 3) | 0), w = 0.07 + rng() * 0.07;
    const pts = [];
    for (let i = 0; i < n; i++) { pts.push([s, lat]); s += len / n * (0.7 + rng() * 0.6); lat -= side * hw * (0.05 + rng() * 0.09) * (i < 2 ? 1 : (rng() < 0.5 ? 1 : -0.5)); lat = clamp(lat, -hw * 0.97, hw * 0.97); }
    for (let i = 0; i < pts.length - 1; i++) {
      const [sa, la] = pts[i], [sb, lb] = pts[i + 1];
      const fa = track.frameAt(sa), fb = track.frameAt(sb);
      const P = (fr, l) => track.pointAt(fr, l, new THREE.Vector3(), 0.035);
      const col = hot ? 0xffc34a : 0xff6a1c;
      // a quad between the two points, thickened across the road
      m.quad(P(fa, la - w), P(fa, la + w), P(fb, lb - w), P(fb, lb + w), col, up);
    }
  };
  for (let s = 8; s < L - 8; s += 5 + rng() * 9) {
    if (skip(s)) continue;
    const side = rng() < 0.5 ? -1 : 1;
    crack(s, side, 4 + rng() * 9, rng() < 0.2);
    if (rng() < 0.25) crack(s + 2, -side, 3 + rng() * 5, false);
  }
  const mat = new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false, polygonOffset: true, polygonOffsetFactor: -3, polygonOffsetUnits: -3 });
  const mesh = new THREE.Mesh(m.build(), mat); mesh.name = 'roadCracks'; mesh.renderOrder = 1;
  group.add(mesh);
}

// ---------------------------------------------------------------- the theme
registerTheme({
  id: 'volcano',
  name: 'Cinder Peak',
  sky: {
    top: 0x1b0b14, mid: 0x6b2218, horizon: 0xff8a3a, bottom: 0x3a1410,
    sunDir: [0.55, 0.22, -0.75], sunColor: 0xff7a38, sunSize: 0.9991,
    clouds: { count: 16, minY: 110, maxY: 240, color: 0x6a4a48, shade: 0x2c1c20 },
  },
  fog: { color: 0x7a3626, near: 60, far: 480 },
  light: {
    sun: { color: 0xffa468, intensity: 1.75 },
    hemi: { sky: 0xff9a6c, ground: 0x6a3a34, intensity: 1.55 },
    shadow: { extent: 62 },
  },
  road: {
    asphalt: [0x4c4460, 0x544c68], line: 0xff9e4a, center: 0xffc462,
    kerb: [0xff6a1a, 0xffb040], glowKerb: [0xff6418, 0xffa938],
    wall: [0x39313b, 0x453a44], wallTop: 0x6a4640, wallHeight: 1.2,
    shoulder: [0x2c262a, 0x332c30], skirt: 0x2a2428, gapEdge: 0x2c2530,
    rampA: 0xff9a30, rampB: 0xd94a14, rampSide: 0x3a1e1a,
    styles: {},
  },
  terrain: {
    cell: 5,
    pad: 130,
    height(x, z, env) {
      const V = env.track.def.terrain.volcano;
      const dx = x - V.c[0], dz = z - V.c[1], r = Math.hypot(dx, dz);
      const n = env.fbm(x * 0.012 + 4, z * 0.012 - 2, 4);
      const ang = Math.atan2(dz, dx);
      let h = V.H * Math.pow(Math.max(0, 1 - r / V.R), 2.2);
      h *= 1 + 0.12 * Math.sin(ang * 11 + n * 6) * smoothstep(20, 90, r);
      const cr = V.crater.r;
      if (r < cr) { const rim = V.H * Math.pow(1 - cr / V.R, 2.2); h = rim - V.crater.depth * (1 - (r / cr) ** 2); }
      const plain = 2.5 + (n - 0.45) * 16;
      h = Math.max(h, plain) + (n - 0.45) * 7 * smoothstep(0, 140, r);
      h += 46 * smoothstep(V.R * 0.92, V.R * 1.4, r) * (0.65 + env.fbm(x * 0.02, z * 0.02 + 9, 3));   // outer caldera wall
      return h;
    },
    post(x, z, h, env) {
      const L = prepareLava(env);
      if (!L.segs.length) return h;
      const { d, w } = L.dist(x, z);
      if (d < w * 1.6 + 9) h -= 3.6 * (1 - smoothstep(0, w * 1.5 + 9, d));
      return h;
    },
    color(x, h, z, env, c) {
      const V = env.track.def.terrain.volcano;
      const dx = x - V.c[0], dz = z - V.c[1], r = Math.hypot(dx, dz);
      const n = env.fbm(x * 0.03 + 9, z * 0.03, 3), n2 = env.noise(x * 0.4, z * 0.4);
      c.set(0x2d2830).lerp(tmpC.set(0x5a5252), smoothstep(0.4, 0.75, n) * 0.8);
      c.lerp(tmpC.set(0x6c3a26), smoothstep(0.62, 0.8, env.fbm(x * 0.02 - 3, z * 0.02 + 1, 3)) * 0.55);
      c.lerp(tmpC.set(0x1c171c), smoothstep(40, 130, h) * 0.5);
      const ang = Math.atan2(dz, dx);
      const streak = smoothstep(0.86, 1, Math.sin(ang * 11 + env.fbm(x * 0.012 + 4, z * 0.012 - 2, 4) * 6)) * smoothstep(45, 120, h) * smoothstep(V.R * 0.9, V.R * 0.2, r);
      c.lerp(tmpC.set(0xc4501c), streak * 0.85);
      if (r < V.crater.r * 1.3) c.lerp(tmpC.set(0xd8481a), 0.55 * smoothstep(V.crater.r * 1.3, V.crater.r, r));
      const L = prepareLava(env);
      if (L.segs.length) {
        const { d, w } = L.dist(x, z);
        if (d < w * 1.8) c.lerp(tmpC.set(0x7a2a14), 0.7 * (1 - smoothstep(w * 0.2, w * 1.8, d)));
        if (d < w * 0.5) c.lerp(tmpC.set(0xff6a1a), 0.8);
      }
      c.offsetHSL(0, 0, (n2 - 0.5) * 0.05);
    },
  },
  water: null,
  props: [
    { kind: 'basalt', per100: 4.2, off: [3, 44], scale: [0.8, 1.6], minH: 0.5, gap: 8, clear: 3.8, sink: -0.1, tilt: 0.06 },
    { kind: 'charred', per100: 6.5, off: [3.5, 55], scale: [0.8, 1.5], minH: 0.5, gap: 6, clear: 3.2, sink: -0.2, tilt: 0.12 },
    { kind: 'boulder', per100: 4.2, off: [3, 50], scale: [0.8, 2.2], minH: 0.4, gap: 6, clear: 3, sink: -0.25 },
    { kind: 'ember', per100: 3.0, off: [3, 30], scale: [0.8, 1.7], minH: 0.4, gap: 7, clear: 3, sink: -0.2 },
    { kind: 'obsidian', per100: 2.0, off: [5, 40], scale: [0.9, 1.7], minH: 0.4, gap: 9, clear: 4, sink: -0.1 },
  ],
  builders: {
    basalt: buildBasalt, charred: { make: buildCharred, doubleSided: false }, boulder: buildBoulder,
    ember: { make: buildEmberRock, unlit: true }, obsidian: buildObsidian, chevron: buildChevron,
  },
  decorate(ctx) {
    const { group, track } = ctx;
    const updaters = [], mats = [];
    const lavaGlow = buildLavaRibbons(ctx, mats); if (lavaGlow) updaters.push(lavaGlow);
    updaters.push(...buildCrater(ctx, mats));
    buildRoadCracks(ctx);
    updaters.push(timeUpdater(mats));
    // embers rising + ash drifting down
    const embers = ambientParticles({ count: 900, box: [90, 36, 90], vel: [1.0, 2.8, 0.6], sway: 1.2, size: 0.2, colorA: 0xff8a2a, colorB: 0xffd070, alpha: 0.95, additive: true, seed: 3 });
    const ash = ambientParticles({ count: 700, box: [80, 40, 80], vel: [-0.8, -1.3, 0.4], sway: 0.9, size: 0.3, colorA: 0x9a8a86, colorB: 0x5a4c4a, alpha: 0.55, additive: false, seed: 8 });
    group.add(embers.points, ash.points); updaters.push(embers.update, ash.update);
    return updaters;
  },
});
