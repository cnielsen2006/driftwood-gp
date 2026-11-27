// Environment builder: terrain heightfield that hugs the road, water, sky dome, clouds, lights, instanced props.
// Everything is driven by a theme object (see themes.js) + the track def's `terrain` and `scenery` blocks.
//
//   const env = buildEnvironment(track, theme, { shadowSize: 2048 });
//   scene.add(env.group); env.mount(scene);        // lights + fog
//   env.update(dt, time, camera, focusPosition);   // each frame
//   env.dispose();
import * as THREE from 'three';
import { clamp, lerp, smoothstep, makeNoise, mulberry32 } from '../core/math.js';
import { Mesher, disposeTree } from './geo.js';

// ---------------------------------------------------------------- nearest track sample (spatial hash)
class SampleGrid {
  constructor(track, cell = 24) {
    this.track = track; this.cell = cell; this.map = new Map();
    for (let i = 0; i < track.N; i++) {
      const k = this._key(Math.floor(track.px[i] / cell), Math.floor(track.pz[i] / cell));
      let a = this.map.get(k); if (!a) this.map.set(k, (a = [])); a.push(i);
    }
    this.i = -1; this.d = Infinity;
  }
  _key(ix, iz) { return (ix + 4096) * 8192 + (iz + 4096); }
  /** Sets this.i / this.d (nearest sample index and distance); returns false if none within maxD. */
  nearest(x, z, maxD, level = -1) {      // level 0 / 1 = only ground / only elevated (pier, bridge) samples
    const { track: t, cell } = this;
    const cx = Math.floor(x / cell), cz = Math.floor(z / cell);
    const maxR = Math.ceil(maxD / cell);
    let best = Infinity, bi = -1;
    for (let r = 0; r <= maxR; r++) {
      for (let dx = -r; dx <= r; dx++) for (let dz = -r; dz <= r; dz++) {
        if (Math.max(Math.abs(dx), Math.abs(dz)) !== r) continue;
        const a = this.map.get(this._key(cx + dx, cz + dz));
        if (!a) continue;
        for (const i of a) { const d2 = (t.px[i] - x) ** 2 + (t.pz[i] - z) ** 2; if (d2 < best && (level < 0 || (t.pierW[i] > 0.5 ? 1 : 0) === level)) { best = d2; bi = i; } }
      }
      if (bi >= 0 && Math.sqrt(best) <= r * cell) break;
    }
    this.i = bi; this.d = Math.sqrt(best);
    return bi >= 0 && this.d <= maxD;
  }
}

// ---------------------------------------------------------------- terrain field
export function createField(track, theme) {
  const T = track.def.terrain || {};
  const TT = theme.terrain;
  const { noise, fbm } = makeNoise((track.def.scenery?.seed ?? 1) * 97 + 3);
  const b = track.bounds;
  const isl = { n: 200, s: 100, e: 200, w: 200, radius: 100, wobble: 10, ...(T.island || {}) };
  const x0 = b.minX - isl.w, x1 = b.maxX + isl.e, z0 = b.minZ - isl.n, z1 = b.maxZ + isl.s;
  const cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, hx = (x1 - x0) / 2, hz = (z1 - z0) / 2;
  const R = Math.min(isl.radius, hx - 1, hz - 1);
  const bays = T.bays || [];
  const sdf = (x, z) => {
    const qx = Math.abs(x - cx) - (hx - R), qz = Math.abs(z - cz) - (hz - R);
    let sd = -(Math.hypot(Math.max(qx, 0), Math.max(qz, 0)) + Math.min(Math.max(qx, qz), 0) - R);
    sd += isl.wobble * (fbm(x * 0.012 + 7.3, z * 0.012 - 3.1, 3) - 0.5) * 2;
    for (const bay of bays) {
      const d = Math.hypot(x - bay.c[0], z - bay.c[1]) - bay.r + (fbm(x * 0.03, z * 0.03, 2) - 0.5) * 6;
      if (d < sd) sd = d;
    }
    return sd;
  };
  const env = { track, noise, fbm, sdf, duneScale: T.dunes ?? 1, level: theme.water?.level ?? 0, rng: mulberry32(7) };
  const grid = env.grid = new SampleGrid(track);
  const layered = !!T.layered;      // track.def.terrain.layered: the lap crosses over itself (terrain must fit the lower road under the bridge)
  const cell = TT.cell ?? 5;
  const pad = TT.pad ?? 120;
  const bounds = { minX: x0 - pad, maxX: x1 + pad, minZ: z0 - pad, maxZ: z1 + pad };

  const height = (x, z) => {
    const base = TT.height(x, z, env);
    if (!grid.nearest(x, z, 80)) return TT.post ? TT.post(x, z, base, env, -1, 999) : base;
    const i = grid.i, d = grid.d, t = track;
    const cover = t.corr[i] + 1.5 * cell + 1.0;
    const under = t.py[i] - 1.0 - Math.abs(t.tilt[i]) * t.hw[i];
    const bw = clamp(14 + 1.4 * Math.abs(base - under), 14, 48);
    const bl = (1 - smoothstep(cover, cover + bw, d)) * (1 - t.pierW[i]);
    let h = lerp(base, under, bl);
    if (d < cover && h > under) h = under;
    // layered tracks (a road crossing over another): also fit the nearest sample of the other level and keep the lower surface
    if (layered) {
      const lvl = t.pierW[i] > 0.5 ? 0 : 1;
      if (grid.nearest(x, z, 80, lvl)) {
        const i2 = grid.i, d2 = grid.d, cover2 = t.corr[i2] + 1.5 * cell + 1.0;
        const under2 = t.py[i2] - 1.0 - Math.abs(t.tilt[i2]) * t.hw[i2];
        const bw2 = clamp(14 + 1.4 * Math.abs(base - under2), 14, 48);
        let h2 = lerp(base, under2, (1 - smoothstep(cover2, cover2 + bw2, d2)) * (1 - t.pierW[i2]));
        if (d2 < cover2 && h2 > under2) h2 = under2;
        if (h2 < h) h = h2;
      }
    }
    // gap sections (no road): carve a canyon beneath
    const gw = t.gapW[i];
    if (gw > 0) {
      const floor = under - (TT.gapDepth ?? 9);
      h = lerp(h, floor + smoothstep(cover - 1, cover + 10, d) * Math.max(0, base - floor), gw);
    }
    return TT.post ? TT.post(x, z, h, env, i, d) : h;
  };
  const nearestClearance = (x, z) => (grid.nearest(x, z, 60) ? grid.d - track.corr[grid.i] : 999);
  return { env, height, sdf, nearestClearance, bounds, cell, grid };
}

function buildTerrainMesh(field, theme) {
  const { bounds: B, cell, height, env } = field;
  const nx = Math.ceil((B.maxX - B.minX) / cell), nz = Math.ceil((B.maxZ - B.minZ) / cell);
  const vx = nx + 1, vz = nz + 1;
  const pos = new Float32Array(vx * vz * 3), col = new Float32Array(vx * vz * 3);
  const hs = new Float32Array(vx * vz);
  const c = new THREE.Color();
  for (let j = 0; j < vz; j++) for (let i = 0; i < vx; i++) {
    const x = B.minX + i * cell, z = B.minZ + j * cell, k = j * vx + i;
    const h = height(x, z);
    hs[k] = h;
    pos[k * 3] = x; pos[k * 3 + 1] = h; pos[k * 3 + 2] = z;
    theme.terrain.color(x, h, z, env, c);
    col[k * 3] = c.r; col[k * 3 + 1] = c.g; col[k * 3 + 2] = c.b;
  }
  const idx = new Uint32Array(nx * nz * 6);
  let q = 0;
  for (let j = 0; j < nz; j++) for (let i = 0; i < nx; i++) {
    const a = j * vx + i, b = a + 1, d = a + vx, e = d + 1;
    // alternate diagonals for a less regular look
    if (((i + j) & 1) === 0) { idx[q++] = a; idx[q++] = d; idx[q++] = b; idx[q++] = b; idx[q++] = d; idx[q++] = e; }
    else { idx[q++] = a; idx[q++] = d; idx[q++] = e; idx[q++] = a; idx[q++] = e; idx[q++] = b; }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('color', new THREE.BufferAttribute(col, 3));
  g.setIndex(new THREE.BufferAttribute(idx, 1));
  g.computeVertexNormals();
  g.computeBoundingSphere();
  const mesh = new THREE.Mesh(g, new THREE.MeshLambertMaterial({ vertexColors: true }));
  mesh.receiveShadow = true; mesh.name = 'terrain';
  return { mesh, hs, vx, vz };
}

// ---------------------------------------------------------------- water
const WATER_VS = /* glsl */`
varying vec3 vWorld;
#include <fog_pars_vertex>
void main() {
  vec4 wp = modelMatrix * vec4(position, 1.0);
  vWorld = wp.xyz;
  vec4 mvPosition = viewMatrix * wp;
  gl_Position = projectionMatrix * mvPosition;
  #include <fog_vertex>
}`;
const WATER_FS = /* glsl */`
uniform float uTime; uniform vec3 uShallow; uniform vec3 uDeep; uniform vec3 uFoam; uniform vec3 uSunDir; uniform vec3 uSky;
uniform sampler2D uDepth; uniform vec4 uBounds; uniform float uDepthMin; uniform float uDepthRange; uniform float uHasDepth;
varying vec3 vWorld;
#include <fog_pars_fragment>
void main() {
  vec2 uv = (vWorld.xz - uBounds.xy) / uBounds.zw;
  float depth = 30.0;
  if (uHasDepth > 0.5 && uv.x >= 0.0 && uv.x <= 1.0 && uv.y >= 0.0 && uv.y <= 1.0) depth = texture2D(uDepth, uv).r * uDepthRange + uDepthMin;
  if (depth < -0.02) discard;
  vec2 p = vWorld.xz; float t = uTime;
  vec3 N = normalize(vec3(
    0.10 * (sin(p.x * 0.35 + t * 1.1) + 0.6 * sin(p.x * 0.9 - p.y * 0.5 + t * 1.7) + 0.3 * sin((p.x + p.y) * 1.7 + t * 2.3)),
    1.0,
    0.10 * (cos(p.y * 0.31 + t * 0.9) + 0.6 * sin(p.y * 0.8 + p.x * 0.4 - t * 1.4) + 0.3 * cos((p.x - p.y) * 1.5 + t * 2.0))));
  vec3 V = normalize(cameraPosition - vWorld);
  float fres = pow(1.0 - max(dot(N, V), 0.0), 3.0);
  vec3 base = mix(uShallow, uDeep, smoothstep(0.2, 7.0, depth));
  vec3 col = mix(base, uSky, fres * 0.5);
  vec3 R = reflect(-V, N);
  float spec = pow(max(dot(R, uSunDir), 0.0), 120.0);
  col += vec3(1.0, 0.95, 0.8) * spec * 0.9;
  float sp = sin(p.x * 1.3 + t * 1.9) * sin(p.y * 1.1 - t * 1.5);
  col += vec3(0.5) * smoothstep(0.82, 1.0, sp) * 0.18;
  float wave = sin(depth * 3.4 - t * 1.2 + 0.9 * sin(p.x * 0.21 + p.y * 0.17));
  float foam = (1.0 - smoothstep(0.1, 1.6, depth)) * (0.25 + 0.75 * smoothstep(0.35, 0.95, wave * 0.5 + 0.5));
  foam += 1.0 - smoothstep(0.0, 0.3, depth);
  foam = clamp(foam, 0.0, 1.0);
  col = mix(col, uFoam, foam);
  float alpha = mix(0.38, 0.93, smoothstep(0.0, 2.8, depth));
  alpha = max(alpha, foam * 0.92);
  gl_FragColor = vec4(col, alpha);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
  #include <fog_fragment>
}`;

function buildWater(theme, field, terrain) {
  const W = theme.water;
  const B = field.bounds, sx = B.maxX - B.minX, sz = B.maxZ - B.minZ;
  const dMin = -3, dRange = 15;
  const data = new Uint8Array(terrain.vx * terrain.vz);
  for (let k = 0; k < data.length; k++) data[k] = Math.round(clamp((W.level - terrain.hs[k] - dMin) / dRange, 0, 1) * 255);
  const tex = new THREE.DataTexture(data, terrain.vx, terrain.vz, THREE.RedFormat, THREE.UnsignedByteType);
  tex.minFilter = THREE.LinearFilter; tex.magFilter = THREE.LinearFilter; tex.needsUpdate = true;
  const sun = new THREE.Vector3(...theme.sky.sunDir).normalize();
  const uniforms = THREE.UniformsUtils.merge([THREE.UniformsLib.fog, {
    uTime: { value: 0 }, uShallow: { value: new THREE.Color(W.shallow) }, uDeep: { value: new THREE.Color(W.deep) },
    uFoam: { value: new THREE.Color(W.foam ?? 0xffffff) }, uSunDir: { value: sun }, uSky: { value: new THREE.Color(theme.sky.horizon) },
    uDepth: { value: tex }, uBounds: { value: new THREE.Vector4(B.minX, B.minZ, sx, sz) },
    uDepthMin: { value: dMin }, uDepthRange: { value: dRange }, uHasDepth: { value: 1 },
  }]);
  const mat = new THREE.ShaderMaterial({ uniforms, vertexShader: WATER_VS, fragmentShader: WATER_FS, transparent: true, depthWrite: false, fog: true });
  const mesh = new THREE.Mesh(new THREE.PlaneGeometry(9000, 9000), mat);
  mesh.rotation.x = -Math.PI / 2; mesh.position.set((B.minX + B.maxX) / 2, W.level, (B.minZ + B.maxZ) / 2);
  mesh.name = 'water'; mesh.renderOrder = 2; mesh.frustumCulled = false;
  return mesh;
}

// ---------------------------------------------------------------- sky + clouds
const SKY_VS = /* glsl */`varying vec3 vDir; void main(){ vDir = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }`;
const SKY_FS = /* glsl */`
uniform vec3 uTop; uniform vec3 uMid; uniform vec3 uHorizon; uniform vec3 uBottom; uniform vec3 uSunDir; uniform vec3 uSunColor; uniform float uSunSize;
varying vec3 vDir;
void main() {
  vec3 d = normalize(vDir);
  float h = d.y;
  vec3 col = mix(uHorizon, uMid, smoothstep(0.0, 0.28, h));
  col = mix(col, uTop, smoothstep(0.25, 0.85, h));
  col = mix(col, uBottom, smoothstep(0.0, -0.25, h));
  float sd = max(dot(d, uSunDir), 0.0);
  float disc = smoothstep(uSunSize, uSunSize + 0.0006, sd);
  float glow = pow(sd, 48.0) * 0.45 + pow(sd, 6.0) * 0.12;
  col += uSunColor * (glow + disc * 1.5);
  gl_FragColor = vec4(col, 1.0);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
}`;

function buildSky(theme) {
  const S = theme.sky;
  const sun = new THREE.Vector3(...S.sunDir).normalize();
  const mat = new THREE.ShaderMaterial({
    uniforms: {
      uTop: { value: new THREE.Color(S.top) }, uMid: { value: new THREE.Color(S.mid) }, uHorizon: { value: new THREE.Color(S.horizon) },
      uBottom: { value: new THREE.Color(S.bottom ?? S.horizon) }, uSunDir: { value: sun }, uSunColor: { value: new THREE.Color(S.sunColor ?? 0xfff2c4) },
      uSunSize: { value: S.sunSize ?? 0.9992 },
    },
    vertexShader: SKY_VS, fragmentShader: SKY_FS, side: THREE.BackSide, depthWrite: false, depthTest: false, fog: false,
  });
  const mesh = new THREE.Mesh(new THREE.SphereGeometry(1, 32, 18), mat);
  mesh.scale.setScalar(1800); mesh.renderOrder = -1000; mesh.frustumCulled = false; mesh.name = 'sky';
  return mesh;
}

function buildClouds(theme, rng) {
  const C = theme.sky.clouds;
  if (!C) return null;
  const m = new Mesher();
  for (let n = 0; n < C.count; n++) {
    const ang = rng() * Math.PI * 2, rad = lerp(260, 1100, Math.sqrt(rng())), y = lerp(C.minY ?? 110, C.maxY ?? 240, rng());
    const cx = Math.cos(ang) * rad, cz = Math.sin(ang) * rad, big = lerp(0.8, 1.7, rng());
    const puffs = 4 + Math.floor(rng() * 4);
    for (let p = 0; p < puffs; p++) {
      const r = lerp(14, 30, rng()) * big;
      const col = p % 3 === 0 ? C.shade ?? 0xe6eef7 : C.color ?? 0xffffff;
      m.ico(1, col, { x: cx + (p - puffs / 2) * 20 * big + (rng() - 0.5) * 12, y: y + (rng() - 0.3) * 8, z: cz + (rng() - 0.5) * 22, sx: r * 1.5, sy: r * 0.62, sz: r }, 1);
    }
  }
  const mesh = new THREE.Mesh(m.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true, fog: true }));
  mesh.name = 'clouds'; mesh.frustumCulled = false;
  return mesh;
}

// ---------------------------------------------------------------- props
const _m4 = new THREE.Matrix4(), _q = new THREE.Quaternion(), _e = new THREE.Euler(), _p = new THREE.Vector3(), _s = new THREE.Vector3(), _c = new THREE.Color();

function scatterProps(track, theme, field, rng) {
  const group = new THREE.Group(); group.name = 'props';
  const sc = track.def.scenery || {};
  const density = sc.density ?? 1;
  const L = track.length;
  const clearZones = sc.clearZones || [];   // [{ at:[x,z], r }]: no scattered props inside (set pieces, water, ruins)
  const lists = new Map();   // kind -> [{x,y,z,rot,scale,tilt}]
  const push = (kind, o) => { let a = lists.get(kind); if (!a) lists.set(kind, (a = [])); a.push(o); };

  for (const rule of theme.props || []) {
    if (!theme.builders[rule.kind]) continue;
    const mul = sc.kinds?.[rule.kind] ?? 1;
    const target = Math.round(L / 100 * (rule.per100 ?? 4) * density * mul);
    const gap = rule.gap ?? 3, hash = new Map();
    let placed = 0, tries = 0;
    while (placed < target && tries < target * 12) {
      tries++;
      const s = rng() * L, fr = track.frameAt(s);
      const side = rule.sides === 'left' ? -1 : rule.sides === 'right' ? 1 : (rng() < 0.5 ? -1 : 1);
      const off = lerp(rule.off[0], rule.off[1], Math.pow(rng(), rule.bias ?? 1.4));
      const lat = side * (fr.corridor + off);
      const x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
      const h = field.height(x, z), sd = field.sdf(x, z);
      if (rule.minH != null && h < rule.minH) continue;
      if (rule.maxH != null && h > rule.maxH) continue;
      if (rule.minSd != null && sd < rule.minSd) continue;
      if (rule.maxSd != null && sd > rule.maxSd) continue;
      if (field.nearestClearance(x, z) < (rule.clear ?? 3)) continue;
      if (clearZones.some(c => (x - c.at[0]) ** 2 + (z - c.at[1]) ** 2 < (c.r + (rule.clear ?? 3)) ** 2)) continue;
      const key = Math.floor(x / gap) * 100003 + Math.floor(z / gap);
      if (hash.has(key)) continue;
      hash.set(key, 1);
      const scale = lerp(rule.scale?.[0] ?? 1, rule.scale?.[1] ?? 1, rng());
      let rot = rng() * Math.PI * 2;
      if (rule.faceTrack) rot = Math.atan2(-fr.r.x * side, -fr.r.z * side) + (rng() - 0.5) * 0.4;
      push(rule.kind, { x, y: rule.fixedY ?? (h + (rule.sink ?? 0)), z, rot, scale, tilt: (rng() - 0.5) * (rule.tilt ?? 0), seed: rng() });
      placed++;
    }
  }
  // auto corner signs (chevron boards on the outside of tight corners)
  if (theme.builders.chevron && sc.signs !== false) {
    const step = Math.round(14 / track.ds);
    for (let i = 0; i < track.N; i += step) {
      const k = track.curv[i];
      if (Math.abs(k) < 0.02) continue;
      const side = k > 0 ? 1 : -1;       // left turn (k>0) -> outside is right
      const fr = track.frameAt(i * track.ds);
      const lat = side * (fr.corridor + 1.6);
      const x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
      push('chevron', { x, y: field.height(x, z) - 0.1, z, rot: Math.atan2(-fr.r.x * side, -fr.r.z * side), scale: 1, tilt: 0, seed: 0.5, flip: -side });
    }
  }
  // explicit placements
  for (const pl of sc.placements || []) {
    if (!theme.builders[pl.kind]) continue;
    let x, z;
    if (pl.at) { x = pl.at[0]; z = pl.at[1]; }
    else { const fr = track.frameAt(pl.s); const lat = (pl.lat >= 0 ? 1 : -1) * (fr.corridor + Math.abs(pl.lat)); x = fr.pos.x + fr.r.x * lat; z = fr.pos.z + fr.r.z * lat; }
    push(pl.kind, { x, y: field.height(x, z) - 0.1, z, rot: pl.rot ?? 0, scale: pl.scale ?? 1, tilt: 0, seed: 0.5 });
  }

  for (const [kind, list] of lists) {
    const spec = theme.builders[kind];
    // builder = () => geometry, or { make: () => geometry, doubleSided?, cast? }
    const built = typeof spec === 'function' ? { geometry: spec() } : { ...spec, geometry: spec.make() };
    const geo = built.geometry;
    const side = built.doubleSided ? THREE.DoubleSide : THREE.FrontSide;
    // `unlit: true` = emissive-style prop (crystals, lava rock, lamps): flat vertex colours, no lighting, no shadows
    const mat = built.unlit ? new THREE.MeshBasicMaterial({ vertexColors: true, side, toneMapped: false })
      : new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true, side });
    const chunks = [list];   // (tried spatial chunking for culling: fog range shows most props anyway, so it only added draw calls)
    for (const part of chunks) {
      const im = new THREE.InstancedMesh(geo, mat, part.length);
      part.forEach((o, i) => {
        _e.set(o.tilt || 0, o.rot, (o.tilt || 0) * 0.7, 'YXZ'); _q.setFromEuler(_e);
        _p.set(o.x, o.y, o.z); _s.setScalar(o.scale);
        _m4.compose(_p, _q, _s); im.setMatrixAt(i, _m4);
        const v = 0.86 + o.seed * 0.28;
        im.setColorAt(i, _c.setRGB(v, v * (0.96 + o.seed * 0.08), v));
      });
      im.instanceMatrix.needsUpdate = true; if (im.instanceColor) im.instanceColor.needsUpdate = true;
      im.castShadow = built.unlit ? false : built.cast !== false; im.receiveShadow = false; im.name = 'prop_' + kind;
      im.computeBoundingSphere();
      group.add(im);
      if (built.glow) {   // builder { make, glow }: second geometry drawn unlit (lamps, windows, neon) with the same instance transforms
        const gm = new THREE.InstancedMesh(built.glow(), new THREE.MeshBasicMaterial({ vertexColors: true, side, toneMapped: false }), part.length);
        gm.instanceMatrix.copy(im.instanceMatrix); if (im.instanceColor) gm.instanceColor = im.instanceColor;
        gm.castShadow = false; gm.receiveShadow = false; gm.name = 'prop_' + kind + '_glow';
        gm.boundingSphere = im.boundingSphere; gm.frustumCulled = im.frustumCulled;
        group.add(gm);
      }
    }
  }
  return group;
}

// ---------------------------------------------------------------- main entry
export function buildEnvironment(track, theme, opts = {}) {
  const group = new THREE.Group(); group.name = 'environment';
  const rng = mulberry32((track.def.scenery?.seed ?? 1) * 7919 + 5);
  const field = createField(track, theme);
  const terrain = buildTerrainMesh(field, theme);
  group.add(terrain.mesh);
  let water = null;
  if (theme.water) { water = theme.water.build ? theme.water.build({ theme, field, terrain, track, rng }) : buildWater(theme, field, terrain); if (water) group.add(water); }
  group.add(track.buildMeshes(theme, field.height));
  group.add(scatterProps(track, theme, field, rng));
  const sky = buildSky(theme); group.add(sky);
  const clouds = buildClouds(theme, rng); if (clouds) group.add(clouds);
  // decorate may return an updater (or an array of them / objects with update): called every frame as fn(dt, time, camera, focus)
  const updaters = [];
  if (theme.decorate) for (const u of [].concat(theme.decorate({ group, track, field, theme, rng, Mesher }) || [])) updaters.push(typeof u === 'function' ? u : u.update.bind(u));

  // lights
  const L = theme.light;
  const hemi = new THREE.HemisphereLight(L.hemi.sky, L.hemi.ground, L.hemi.intensity);
  const sun = new THREE.DirectionalLight(L.sun.color, L.sun.intensity);
  const sunDir = new THREE.Vector3(...theme.sky.sunDir).normalize();
  const extent = L.shadow?.extent ?? 60;
  sun.castShadow = opts.shadows !== false;
  const ss = opts.shadowSize ?? 2048;
  sun.shadow.mapSize.set(ss, ss);
  Object.assign(sun.shadow.camera, { left: -extent, right: extent, top: extent, bottom: -extent, near: 1, far: 420 });
  sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.35;
  sun.shadow.camera.updateProjectionMatrix();
  group.add(sun, sun.target, hemi);
  const fog = new THREE.Fog(theme.fog.color, theme.fog.near, theme.fog.far);

  let time = 0;
  const env = {
    group, field, theme, sun, hemi, fog, sky, water, clouds,
    height: field.height,
    /** Shadows on/off and map size, live (quality setting). Toggling castShadow makes three rebuild the lit programs once. */
    setShadows(on, size) {
      const sz = size ?? ss;
      if (sun.castShadow !== on) sun.castShadow = on;
      if (sun.shadow.mapSize.x !== sz) { sun.shadow.mapSize.set(sz, sz); if (sun.shadow.map) { sun.shadow.map.dispose(); sun.shadow.map = null; } }
      if (!on && sun.shadow.map) { sun.shadow.map.dispose(); sun.shadow.map = null; }
    },
    /** Apply fog / background to a scene. */
    mount(scene) { scene.fog = fog; scene.background = new THREE.Color(theme.fog.color); },
    update(dt, t, camera, focus) {
      time += dt;
      track.update(dt);
      if (water?.material?.uniforms?.uTime) water.material.uniforms.uTime.value = time;
      if (camera) sky.position.copy(camera.position);
      if (clouds) clouds.rotation.y += dt * 0.004;
      for (const u of updaters) u(dt, time, camera, focus);
      if (focus) {
        const sx = Math.round(focus.x), sy = Math.round(focus.y), sz = Math.round(focus.z);
        sun.target.position.set(sx, sy, sz);
        sun.position.set(sx + sunDir.x * 180, sy + sunDir.y * 180, sz + sunDir.z * 180);
        sun.target.updateMatrixWorld();
      }
    },
    dispose() {
      if (sun.shadow.map) { sun.shadow.map.dispose(); sun.shadow.map = null; }
      sun.dispose(); hemi.dispose();
      disposeTree(group); track.group = null;
    },
  };
  return env;
}
