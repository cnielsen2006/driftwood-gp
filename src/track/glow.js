// Cheap emissive effects for night / jungle themes: additive glow sprites, swaying strings, GPU fireworks, star field.
// Every helper returns an object3D (add it to the decorate group) and, when animated, the same object has update(dt, t, camera).
//
//   glowPoints(list, opts)   additive soft sprites. list = [{ x, y, z, color, size, phase?, sway?:{dx,dz,pivotY} }]  (size in metres)
//                            opts: { sky = false (draw in the opaque pass before scenery: stars), atten = true (size in metres vs pixels@720p), twinkle = 0.15, fogNear, fogFar, additive = true,
//                                    swayAmp = 0.06 (rad), flicker = 0 (fast random flicker, torches) }
//   swayMesh(geometry, material, swayAttrs)  applies the same pendulum sway to a normal (basic / lambert) mesh via onBeforeCompile
//   fireworks(bursts, opts)  analytic GPU fireworks (no CPU update): bursts = [{ x, y, z, color, color2?, t0, period, count, speed, kind }]
//   stars(opts)              camera-following star dome (twinkling points)
//   glowTexture / shared time handled by the returned update() functions.
import * as THREE from 'three';

const _sz = new THREE.Vector2();
const TIME = { value: 0 };     // shared clock for onBeforeCompile materials (advanced by any update() below)

const POINT_VS = /* glsl */`
attribute vec3 aColor; attribute float aSize; attribute vec4 aSway; attribute float aPhase;
uniform float uTime; uniform float uScale; uniform float uPx; uniform float uAtten; uniform float uTwinkle; uniform float uSwayAmp;
uniform float uFogNear; uniform float uFogFar; uniform float uFlicker;
varying vec3 vColor; varying float vFade;
void main() {
  vec3 p = position;
  float ang = sin(uTime * 1.25 + aSway.w) * uSwayAmp;
  p.xz += aSway.xz * (aSway.y - p.y) * ang;
  vec4 mv = modelViewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mv;
  float tw = 1.0 + uTwinkle * sin(uTime * (2.0 + aPhase * 3.0) + aPhase * 40.0);
  tw *= 1.0 + uFlicker * (sin(uTime * 17.0 + aPhase * 90.0) * 0.5 + sin(uTime * 9.3 + aPhase * 33.0) * 0.5);
  float depth = max(-mv.z, 0.1);
  float s = uAtten > 0.5 ? aSize * uScale / depth : aSize * uPx;
  gl_PointSize = clamp(s * tw, 1.5, uAtten > 0.5 ? 110.0 : 300.0);
  vColor = aColor * tw;
  vFade = 1.0 - smoothstep(uFogNear, uFogFar, depth);
}`;
const POINT_FS = /* glsl */`
varying vec3 vColor; varying float vFade;
void main() {
  float d = length(gl_PointCoord - 0.5) * 2.0;
  if (d > 1.0) discard;
  float halo = pow(1.0 - d, 2.2);
  float core = smoothstep(0.32, 0.0, d);
  gl_FragColor = vec4(vColor * (halo * 0.85 + core * 0.9) * vFade, 1.0);
}`;

function fillAttrs(list) {
  const n = list.length;
  const pos = new Float32Array(n * 3), col = new Float32Array(n * 3), size = new Float32Array(n), sway = new Float32Array(n * 4), phase = new Float32Array(n);
  const c = new THREE.Color();
  list.forEach((o, i) => {
    pos[i * 3] = o.x; pos[i * 3 + 1] = o.y; pos[i * 3 + 2] = o.z;
    c.set(o.color ?? 0xffffff); col[i * 3] = c.r; col[i * 3 + 1] = c.g; col[i * 3 + 2] = c.b;
    size[i] = o.size ?? 1;
    phase[i] = o.phase ?? ((i * 0.6180339) % 1);
    if (o.sway) { sway[i * 4] = o.sway.dx; sway[i * 4 + 1] = o.sway.pivotY; sway[i * 4 + 2] = o.sway.dz; sway[i * 4 + 3] = o.sway.phase ?? phase[i] * 6; }
  });
  return { pos, col, size, sway, phase };
}

export function glowPoints(list, o = {}) {
  const A = fillAttrs(list);
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(A.pos, 3));
  g.setAttribute('aColor', new THREE.BufferAttribute(A.col, 3));
  g.setAttribute('aSize', new THREE.BufferAttribute(A.size, 1));
  g.setAttribute('aSway', new THREE.BufferAttribute(A.sway, 4));
  g.setAttribute('aPhase', new THREE.BufferAttribute(A.phase, 1));
  g.computeBoundingSphere();
  if (o.depthTest === false) g.boundingSphere.radius = 1e5;
  const mat = new THREE.ShaderMaterial({
    uniforms: {
      uTime: { value: 0 }, uScale: { value: 600 }, uPx: { value: 1 }, uAtten: { value: o.atten === false ? 0 : 1 }, uTwinkle: { value: o.twinkle ?? 0.15 },
      uSwayAmp: { value: o.swayAmp ?? 0.06 }, uFogNear: { value: o.fogNear ?? 60 }, uFogFar: { value: o.fogFar ?? 420 }, uFlicker: { value: o.flicker ?? 0 },
    },
    vertexShader: POINT_VS, fragmentShader: POINT_FS, transparent: !o.sky, depthWrite: false, depthTest: o.depthTest !== false,
    blending: o.additive === false ? THREE.NormalBlending : THREE.AdditiveBlending, toneMapped: false, fog: false,
  });
  const pts = new THREE.Points(g, mat);
  pts.frustumCulled = o.frustumCulled !== false; pts.renderOrder = o.renderOrder ?? 8; pts.name = o.name || 'glow';
  pts.onBeforeRender = (renderer, scene, camera) => {
    renderer.getDrawingBufferSize(_sz);
    mat.uniforms.uScale.value = _sz.y * 0.5 * camera.projectionMatrix.elements[5];
    mat.uniforms.uPx.value = _sz.y / 720;
  };
  pts.update = (dt, t) => { mat.uniforms.uTime.value = t; TIME.value = t; };
  return pts;
}

/** Sway (pendulum about a pivot height) for a regular mesh. `attrs` = Float32Array(4 per vertex): dirX, pivotY, dirZ, phase. */
export function swayMesh(geometry, material, attrs, amp = 0.06) {
  geometry.setAttribute('aSway', new THREE.BufferAttribute(attrs, 4));
  material.onBeforeCompile = (shader) => {
    shader.uniforms.uTime = TIME; shader.uniforms.uSwayAmp = { value: amp };
    shader.vertexShader = 'attribute vec4 aSway; uniform float uTime; uniform float uSwayAmp;\n' + shader.vertexShader.replace('#include <begin_vertex>',
      `#include <begin_vertex>
       transformed.xz += aSway.xz * (aSway.y - position.y) * sin(uTime * 1.25 + aSway.w) * uSwayAmp;`);
  };
  const mesh = new THREE.Mesh(geometry, material);
  mesh.update = (dt, t) => { TIME.value = t; };
  return mesh;
}

// ---------------------------------------------------------------- fireworks
const FW_VS = /* glsl */`
attribute vec3 aOrigin; attribute vec3 aDir; attribute vec4 aTime; attribute vec4 aColor;   // aTime: t0, period, life, speed ; aColor: rgb + trail offset
attribute float aSize;
uniform float uTime; uniform float uScale; varying vec4 vCol;
void main() {
  float age = mod(uTime - aTime.x, aTime.y) - aColor.w;     // trail copies lag behind
  float life = aTime.z;
  float k = 2.6;
  float travel = (1.0 - exp(-k * max(age, 0.0))) / k * aTime.w;
  vec3 p = aOrigin + aDir * travel;
  p.y -= 9.0 * max(age, 0.0) * max(age, 0.0) * 0.5;
  float u = clamp(age / life, 0.0, 1.0);
  float alive = step(0.0, age) * step(age, life);
  float flash = 1.0 + 2.2 * exp(-age * 7.0);
  float fade = pow(1.0 - u, 1.6) * (0.6 + 0.4 * sin(age * 38.0 + aSize * 50.0 + 3.0 * u * 6.0));
  vec4 mv = modelViewMatrix * vec4(p, 1.0);
  gl_Position = projectionMatrix * mv;
  gl_PointSize = alive > 0.5 ? clamp(aSize * uScale / max(-mv.z, 1.0) * (0.55 + 0.45 * (1.0 - u)) * (1.0 + 0.5 * flash), 2.0, 48.0) : 0.0;
  vCol = vec4(aColor.rgb * flash * (1.0 - aColor.w * 4.0) * 2.4, fade * alive);
}`;
const FW_FS = /* glsl */`
varying vec4 vCol;
void main() {
  float d = length(gl_PointCoord - 0.5) * 2.0;
  if (d > 1.0 || vCol.a <= 0.001) discard;
  float a = pow(1.0 - d, 1.8) + smoothstep(0.3, 0.0, d);
  gl_FragColor = vec4(vCol.rgb * a * vCol.a, 1.0);
}`;

/**
 * bursts: [{ x, y, z, color, color2?, t0, period, life = 2.2, count = 70, speed = 42, kind: 'sphere'|'ring'|'willow'|'palm' }]
 * Each burst replays every `period` seconds (offset t0). Positions are world space. 3 trail copies per spark.
 */
export function fireworks(bursts, o = {}) {
  const TR = [0, 0.07, 0.15];
  let n = 0; for (const b of bursts) n += (b.count ?? 70) * TR.length;
  const org = new Float32Array(n * 3), dir = new Float32Array(n * 3), tm = new Float32Array(n * 4), col = new Float32Array(n * 4), size = new Float32Array(n);
  const c1 = new THREE.Color(), c2 = new THREE.Color();
  let seed = (o.seed ?? 7) * 7919 + 17; const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
  let w = 0;
  for (const b of bursts) {
    c1.set(b.color ?? 0xffcc44); c2.set(b.color2 ?? b.color ?? 0xffcc44);
    const cnt = b.count ?? 70, kind = b.kind ?? 'sphere', life = b.life ?? 2.3;
    const ax = rnd() * Math.PI, ay = rnd() * Math.PI * 2;                // ring orientation
    for (let k = 0; k < cnt; k++) {
      let dx, dy, dz, sp = b.speed ?? 42;
      if (kind === 'ring') { const a = (k / cnt) * Math.PI * 2; const x0 = Math.cos(a), y0 = Math.sin(a); dx = x0; dy = y0 * Math.cos(ax); dz = y0 * Math.sin(ax); const ca = Math.cos(ay), sa = Math.sin(ay); const tx = dx * ca - dz * sa; dz = dx * sa + dz * ca; dx = tx; }
      else { const u = rnd() * 2 - 1, a = rnd() * Math.PI * 2, r = Math.sqrt(1 - u * u); dx = r * Math.cos(a); dy = u; dz = r * Math.sin(a); if (kind === 'willow') { sp *= 0.7; } if (kind === 'palm') { dy = Math.abs(dy) * 0.7 + 0.25; sp *= 1.1; } }
      const mix = rnd(); const pk = kind === 'sphere' ? sp * (0.55 + 0.45 * rnd()) : sp;
      for (let t = 0; t < TR.length; t++) {
        const i = w++;
        org[i * 3] = b.x; org[i * 3 + 1] = b.y; org[i * 3 + 2] = b.z;
        dir[i * 3] = dx; dir[i * 3 + 1] = dy; dir[i * 3 + 2] = dz;
        tm[i * 4] = b.t0 ?? 0; tm[i * 4 + 1] = b.period ?? 9; tm[i * 4 + 2] = life; tm[i * 4 + 3] = pk;
        col[i * 4] = c1.r + (c2.r - c1.r) * mix; col[i * 4 + 1] = c1.g + (c2.g - c1.g) * mix; col[i * 4 + 2] = c1.b + (c2.b - c1.b) * mix; col[i * 4 + 3] = TR[t];
        size[i] = (b.size ?? 1.5) * (1 - t * 0.22);
      }
    }
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(n * 3), 3));
  g.setAttribute('aOrigin', new THREE.BufferAttribute(org, 3)); g.setAttribute('aDir', new THREE.BufferAttribute(dir, 3));
  g.setAttribute('aTime', new THREE.BufferAttribute(tm, 4)); g.setAttribute('aColor', new THREE.BufferAttribute(col, 4)); g.setAttribute('aSize', new THREE.BufferAttribute(size, 1));
  g.boundingSphere = new THREE.Sphere(new THREE.Vector3(), 1e5);
  const mat = new THREE.ShaderMaterial({ uniforms: { uTime: { value: 0 }, uScale: { value: 600 } }, vertexShader: FW_VS, fragmentShader: FW_FS, transparent: false, depthWrite: false, depthTest: false, blending: THREE.AdditiveBlending, toneMapped: false, fog: false });
  const pts = new THREE.Points(g, mat);
  pts.frustumCulled = false; pts.renderOrder = -500; pts.name = 'fireworks';     // drawn right after the sky, behind all scenery
  pts.onBeforeRender = (renderer, scene, camera) => { renderer.getDrawingBufferSize(_sz); mat.uniforms.uScale.value = _sz.y * 0.5 * camera.projectionMatrix.elements[5]; };
  pts.update = (dt, t) => { mat.uniforms.uTime.value = t; };
  return pts;
}

// ---------------------------------------------------------------- star dome
export function stars(o = {}) {
  const n = o.count ?? 700, R = 1500;
  let seed = (o.seed ?? 3) * 2654435761 >>> 0; const rnd = () => { seed = (seed * 1664525 + 1013904223) >>> 0; return seed / 4294967296; };
  const list = [];
  const tint = [0xffffff, 0xcfdcff, 0xffeedd, 0xbfd0ff];
  for (let i = 0; i < n; i++) {
    const u = Math.pow(rnd(), 0.8) * 0.97 + 0.03, a = rnd() * Math.PI * 2, r = Math.sqrt(1 - u * u);   // upper hemisphere (y = u)
    const big = rnd() < 0.06;
    list.push({ x: r * Math.cos(a) * R, y: u * R, z: r * Math.sin(a) * R, color: tint[(rnd() * 4) | 0], size: big ? 3.4 : 1.4 + rnd() * 1.3, phase: rnd() });
  }
  const pts = glowPoints(list, { atten: false, twinkle: o.twinkle ?? 0.35, fogNear: 1e6, fogFar: 2e6, depthTest: false, renderOrder: -900, name: 'stars', frustumCulled: false, sky: true });
  const up = pts.update;
  pts.update = (dt, t, camera) => { up(dt, t); if (camera) pts.position.copy(camera.position); };
  return pts;
}
