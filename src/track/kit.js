// Theme-building kit: road-aligned geometry helpers, animated shader materials and GPU ambient particles, shared by the
// Tempest Cup themes (volcano / ice / reef) and usable by any theme's `decorate()`.
//
//   frames(track, from, to, step)                    -> Frame[] along the lap (s metres, wraps)
//   P(track, fr, lat, up = 0)                        -> Vector3 at lateral offset `lat` metres (+right) from the centreline, `up` above the road surface
//   strip(mesher, track, frs, latA, latB, color, opts)  road-aligned flat strip (lift above the road, per-row colour function)
//   shell(mesher, track, frs, rowFn, colorFn, facing)  quads between consecutive profile rows (tunnel / hull / arch); rowFn(fr, j) -> [[lat, up], ...]
//   ribbonGeometry(pts, uvScale)                     triangle strip along [{x,y,z,w,nx,nz}] (centre + half width + horizontal direction of the width axis)
//   lavaMaterial(opts) / rippleMaterial(opts) / auroraMaterial(opts)   animated unlit shader materials (uniform uTime)
//   ambientParticles(opts)                           camera-following GPU particle volume (embers, ash, snow, bubbles); returns { points, update }
//   timeUpdater(materials)                           -> updater fn(dt, t) that advances every material's uTime (return it from decorate)
//   trackCoords(env, x, z)                           -> { i, s, lat (signed metres from centreline, + right), d, clear }  nearest track sample info
import * as THREE from 'three';
import { Frame } from './Track.js';
import { clamp, lerp, smoothstep } from '../core/math.js';

// ---------------------------------------------------------------- road-aligned geometry
export function frames(track, from, to, step = 1.5) {
  const out = [];
  const n = Math.max(1, Math.ceil((to - from) / step));
  for (let j = 0; j <= n; j++) out.push(track.frameAt(from + (to - from) * j / n, new Frame()));
  return out;
}

export function P(track, fr, lat, up = 0, out = new THREE.Vector3()) { return track.pointAt(fr, lat, out, up); }

const _up = new THREE.Vector3(0, 1, 0);
const _n = new THREE.Vector3();

/** Flat strip between lateral offsets latA / latB (numbers or fn(fr, j)). color: hex or fn(j). opts: { lift = 0.03, up } */
export function strip(m, track, frs, latA, latB, color, opts = {}) {
  const lift = opts.lift ?? 0.03, n = opts.up ?? _up;
  const la = typeof latA === 'function' ? latA : () => latA, lb = typeof latB === 'function' ? latB : () => latB;
  for (let j = 0; j < frs.length - 1; j++) {
    const a = frs[j], b = frs[j + 1];
    const c = typeof color === 'function' ? color(j) : color;
    if (c == null) continue;
    m.quad(track.pointAt(a, la(a, j), new THREE.Vector3(), lift), track.pointAt(a, lb(a, j), new THREE.Vector3(), lift),
      track.pointAt(b, la(b, j + 1), new THREE.Vector3(), lift), track.pointAt(b, lb(b, j + 1), new THREE.Vector3(), lift), c, n);
  }
}

/** Quads between consecutive profile rows. rowFn(fr, j) -> [[lat, up], ...] (same length every row). facing: 'in' (towards the road axis) | 'out'. */
export function shell(m, track, frs, rowFn, colorFn, facing = 'in') {
  let prev = null;
  const axis = new THREE.Vector3();
  frs.forEach((fr, j) => {
    const row = rowFn(fr, j).map(([lat, up]) => track.pointAt(fr, lat, new THREE.Vector3(), up));
    if (prev) {
      for (let k = 0; k < row.length - 1; k++) {
        const col = typeof colorFn === 'function' ? colorFn(k, j) : colorFn;
        if (col == null) continue;
        axis.copy(fr.pos); axis.y += 2.5;
        _n.set((prev[k].x + row[k + 1].x) / 2, (prev[k].y + row[k + 1].y) / 2, (prev[k].z + row[k + 1].z) / 2);
        const dir = facing === 'in' ? axis.clone().sub(_n) : _n.clone().sub(axis);
        m.quad(prev[k], prev[k + 1], row[k], row[k + 1], col, dir);
      }
    }
    prev = row;
  });
}

/** Ribbon geometry (position, uv, optional colour) along points [{x,y,z,w,dx,dz}] (w = half width; dx,dz = unit horizontal width axis). uv.x 0..1 across, uv.y metres/uvScale along. */
export function ribbonGeometry(pts, uvScale = 8) {
  const pos = [], uv = [], idx = [];
  let acc = 0;
  pts.forEach((p, i) => {
    if (i > 0) acc += Math.hypot(p.x - pts[i - 1].x, p.y - pts[i - 1].y, p.z - pts[i - 1].z);
    pos.push(p.x - p.dx * p.w, p.y, p.z - p.dz * p.w, p.x + p.dx * p.w, p.y, p.z + p.dz * p.w);
    uv.push(0, acc / uvScale, 1, acc / uvScale);
    if (i < pts.length - 1) { const a = i * 2; idx.push(a, a + 2, a + 1, a + 1, a + 2, a + 3); }
  });
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3));
  g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2));
  g.setIndex(idx);
  g.computeBoundingSphere();
  return g;
}

export function trackCoords(env, x, z, maxD = 80) {
  const g = env.grid, t = env.track;
  if (!g.nearest(x, z, maxD)) return null;
  const i = g.i, d = g.d;
  const lat = (x - t.px[i]) * t.rx[i] + (z - t.pz[i]) * t.rz[i];
  return { i, s: i * t.ds, lat, d, clear: d - t.corr[i] };
}

// ---------------------------------------------------------------- shader materials
const NOISE = /* glsl */`
float h21(vec2 p){ return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vn(vec2 p){ vec2 i = floor(p), f = fract(p); f = f * f * (3.0 - 2.0 * f);
  return mix(mix(h21(i), h21(i + vec2(1.0, 0.0)), f.x), mix(h21(i + vec2(0.0, 1.0)), h21(i + vec2(1.0, 1.0)), f.x), f.y); }
float fbm2(vec2 p){ return 0.55 * vn(p) + 0.28 * vn(p * 2.03 + 7.1) + 0.17 * vn(p * 4.1 + 3.7); }`;

const PLAIN_VS = /* glsl */`
varying vec2 vUv; varying vec3 vWorld;
#include <fog_pars_vertex>
void main() {
  vUv = uv;
  vec4 wp = modelMatrix * vec4(position, 1.0); vWorld = wp.xyz;
  vec4 mvPosition = viewMatrix * wp;
  gl_Position = projectionMatrix * mvPosition;
  #include <fog_vertex>
}`;

function shaderMat(uniforms, fs, extra = {}) {
  return new THREE.ShaderMaterial({
    uniforms: THREE.UniformsUtils.merge([THREE.UniformsLib.fog, { uTime: { value: 0 }, ...uniforms }]),
    vertexShader: PLAIN_VS, fragmentShader: fs, fog: true, toneMapped: false, ...extra,
  });
}

/** Molten lava: scrolling crust over hot glow. opts: hot, mid, crust (hex), scale (uv->noise), flow (uv.y per second), glow (brightness) */
export function lavaMaterial(o = {}) {
  const c = (h) => new THREE.Color(h);
  return shaderMat({
    uHot: { value: c(o.hot ?? 0xffe070) }, uMid: { value: c(o.mid ?? 0xff5a14) }, uCrust: { value: c(o.crust ?? 0x2a0c08) },
    uScale: { value: o.scale ?? 3.0 }, uFlow: { value: o.flow ?? 0.35 }, uGlow: { value: o.glow ?? 1.0 }, uWorld: { value: o.world ? 1 : 0 },
  }, /* glsl */`
uniform float uTime; uniform vec3 uHot; uniform vec3 uMid; uniform vec3 uCrust; uniform float uScale; uniform float uFlow; uniform float uGlow; uniform float uWorld;
varying vec2 vUv; varying vec3 vWorld;
#include <fog_pars_fragment>
${NOISE}
void main() {
  vec2 p = (uWorld > 0.5 ? vWorld.xz * 0.06 : vUv * vec2(1.0, 1.0)) * uScale;
  p.y -= uTime * uFlow;
  float n = fbm2(p + 1.6 * fbm2(p * 0.8 + vec2(0.0, uTime * 0.08)));
  float crack = smoothstep(0.50, 0.66, n);
  vec3 col = mix(uHot, uMid, smoothstep(0.15, 0.5, n));
  col = mix(col, uCrust, crack * 0.88);
  float edge = smoothstep(0.0, 0.18, vUv.x) * smoothstep(1.0, 0.82, vUv.x);   // darker crusted banks
  col = mix(uCrust * 1.6, col, uWorld > 0.5 ? 1.0 : mix(0.35, 1.0, edge));
  col *= uGlow * (0.92 + 0.08 * sin(uTime * 2.0 + n * 9.0));
  gl_FragColor = vec4(col, 1.0);
  #include <fog_fragment>
}`);
}

/** Animated translucent water sheet laid over a road section (shallow water): ripples + sparkle. opts: color, deep, alpha */
export function rippleMaterial(o = {}) {
  const c = (h) => new THREE.Color(h);
  return shaderMat({
    uColor: { value: c(o.color ?? 0x6ee8ea) }, uDeep: { value: c(o.deep ?? 0x1ea7c4) }, uAlpha: { value: o.alpha ?? 0.5 }, uSun: { value: new THREE.Vector3(...(o.sun ?? [-0.5, 0.6, 0.4])).normalize() },
  }, /* glsl */`
uniform float uTime; uniform vec3 uColor; uniform vec3 uDeep; uniform float uAlpha;
varying vec2 vUv; varying vec3 vWorld;
#include <fog_pars_fragment>
${NOISE}
void main() {
  vec2 p = vWorld.xz;
  float w = sin(p.x * 1.7 + uTime * 1.6) + sin(p.y * 1.3 - uTime * 1.2) + sin((p.x + p.y) * 2.3 + uTime * 2.1);
  float n = fbm2(p * 0.45 + vec2(uTime * 0.12, -uTime * 0.09));
  vec3 col = mix(uDeep, uColor, 0.45 + 0.4 * n);
  float sp = smoothstep(0.94, 1.0, sin(p.x * 3.1 + uTime * 2.3) * sin(p.y * 2.7 - uTime * 1.9));
  col += vec3(1.0) * sp * 0.5 + vec3(0.9, 1.0, 1.0) * smoothstep(1.6, 2.7, w) * 0.22;
  float edge = smoothstep(0.0, 0.1, vUv.x) * smoothstep(1.0, 0.9, vUv.x);
  gl_FragColor = vec4(col, uAlpha * (0.55 + 0.45 * edge) + sp * 0.2);
  #include <fog_fragment>
}`, { transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 });
}

/** Aurora curtain: additive vertical ribbon with drifting bands. uv.y = height 0..1. opts: colors [a, b, c] */
export function auroraMaterial(o = {}) {
  const cols = o.colors ?? [0x3dffa0, 0x37c8ff, 0xb25cff];
  return new THREE.ShaderMaterial({
    uniforms: { uTime: { value: 0 }, uA: { value: new THREE.Color(cols[0]) }, uB: { value: new THREE.Color(cols[1]) }, uC: { value: new THREE.Color(cols[2]) }, uSeed: { value: o.seed ?? 0 }, uInt: { value: o.intensity ?? 0.9 } },
    vertexShader: `varying vec2 vUv; void main(){ vUv = uv; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0); }`,
    fragmentShader: /* glsl */`
uniform float uTime; uniform vec3 uA; uniform vec3 uB; uniform vec3 uC; uniform float uSeed; uniform float uInt; varying vec2 vUv;
${NOISE}
void main() {
  float x = vUv.x * 9.0 + uSeed * 13.0;
  float rays = 0.55 + 0.45 * vn(vec2(x * 1.7 + uTime * 0.25, uTime * 0.12 + uSeed));
  float sway = vn(vec2(x * 0.6 - uTime * 0.18, uSeed * 3.0));
  float y = vUv.y;
  float bottom = smoothstep(0.0, 0.12, y);
  float top = pow(1.0 - y, 1.6);
  float a = bottom * top * rays * (0.6 + 0.8 * sway) * smoothstep(0.0, 0.12, vUv.x) * smoothstep(1.0, 0.88, vUv.x);
  vec3 col = mix(uA, uB, smoothstep(0.1, 0.7, y));
  col = mix(col, uC, smoothstep(0.65, 1.0, y) * 0.8);
  gl_FragColor = vec4(col * a * uInt, 1.0);
}`,
    transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false, toneMapped: false,
  });
}

/** Advance every material's uTime. Return this from decorate() so scenery.js calls it each frame. */
export function timeUpdater(mats) {
  return (dt, t) => { for (const m of mats) if (m.uniforms?.uTime) m.uniforms.uTime.value = t; };
}

// ---------------------------------------------------------------- ambient GPU particles
/**
 * A box of particles that wraps around the camera: embers, ash, snow, bubbles, dust motes.
 * opts: { count, box:[x,y,z], vel:[x,y,z] (m/s), sway (m, horizontal wobble), size (m), colorA, colorB, alpha, additive, fadeNear }
 * Returns { points, update(dt, t, camera, focus) }. Add `points` to the decorate group; return `update` (or the object) from decorate.
 */
export function ambientParticles(o = {}) {
  const count = o.count ?? 500, box = o.box ?? [80, 40, 80];
  const seed = new Float32Array(count * 4);
  let r = (o.seed ?? 5) * 9301 + 49297;
  const rnd = () => { r = (r * 9301 + 49297) % 233280; return r / 233280; };
  for (let i = 0; i < count * 4; i++) seed[i] = rnd();
  const pos = new Float32Array(count * 3);                // dummy (positions come from the shader)
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(pos, 3));
  g.setAttribute('seed', new THREE.BufferAttribute(seed, 4));
  g.boundingSphere = new THREE.Sphere(new THREE.Vector3(), 1e5);
  const mat = new THREE.ShaderMaterial({
    uniforms: {
      uTime: { value: 0 }, uCenter: { value: new THREE.Vector3() }, uBox: { value: new THREE.Vector3(...box) }, uVel: { value: new THREE.Vector3(...(o.vel ?? [0, -2, 0])) },
      uSway: { value: o.sway ?? 0.6 }, uSize: { value: o.size ?? 0.2 }, uScale: { value: 600 }, uA: { value: new THREE.Color(o.colorA ?? 0xffffff) }, uB: { value: new THREE.Color(o.colorB ?? 0xffffff) },
      uAlpha: { value: o.alpha ?? 0.8 }, uNear: { value: o.fadeNear ?? 2.5 },
    },
    vertexShader: /* glsl */`
attribute vec4 seed; uniform float uTime; uniform vec3 uCenter; uniform vec3 uBox; uniform vec3 uVel; uniform float uSway; uniform float uSize; uniform float uScale; uniform float uNear;
uniform vec3 uA; uniform vec3 uB; varying vec4 vColor; varying float vFade;
void main() {
  vec3 q = seed.xyz * uBox + uVel * uTime * (0.7 + 0.6 * seed.w);
  q.x += sin(uTime * (0.6 + seed.w) + seed.y * 20.0) * uSway; q.z += cos(uTime * (0.5 + seed.x) + seed.z * 20.0) * uSway;
  vec3 rel = mod(q - uCenter + 0.5 * uBox, uBox) - 0.5 * uBox;
  vec3 p = uCenter + rel;
  vec4 mv = viewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mv;
  float edge = 1.0 - smoothstep(0.65, 1.0, max(max(abs(rel.x) / (0.5 * uBox.x), abs(rel.y) / (0.5 * uBox.y)), abs(rel.z) / (0.5 * uBox.z)));
  vFade = edge * smoothstep(0.3, uNear, -mv.z);
  gl_PointSize = clamp(uSize * (0.6 + 0.8 * seed.w) * uScale / max(-mv.z, 0.1), 1.0, 64.0);
  vColor = vec4(mix(uA, uB, seed.x), 1.0);
}`,
    fragmentShader: /* glsl */`
uniform float uAlpha; varying vec4 vColor; varying float vFade;
void main() {
  float d = length(gl_PointCoord - 0.5) * 2.0;
  if (d > 1.0) discard;
  gl_FragColor = vec4(vColor.rgb, uAlpha * vFade * smoothstep(1.0, 0.3, d));
}`,
    transparent: true, depthWrite: false, blending: o.additive ? THREE.AdditiveBlending : THREE.NormalBlending, toneMapped: false,
  });
  const points = new THREE.Points(g, mat);
  points.frustumCulled = false; points.renderOrder = 7; points.name = 'ambient';
  const lead = box[1] * 0.25;
  return {
    points,
    update(dt, t, camera) {
      mat.uniforms.uTime.value = t;
      if (camera) {
        mat.uniforms.uCenter.value.copy(camera.position);
        const vh = (typeof window !== 'undefined' ? window.innerHeight : 720) * Math.min(typeof window !== 'undefined' ? window.devicePixelRatio || 1 : 1, 2);
        mat.uniforms.uScale.value = vh / (2 * Math.tan(THREE.MathUtils.degToRad(camera.fov || 64) / 2));
      }
    },
  };
}
