// Small pooled particle system (soft round point sprites, two layers: 'add' = additive glow, 'alpha' = normal blend).
//
//   const fx = new ParticleSystem({ max: 1500 });   scene.add(fx.object);
//   fx.emit({ layer:'add', x,y,z, vx,vy,vz, life:0.5, size0:0.3, size1:0.05, color0:0xffd060, color1:0xff3010,
//             a0:1, a1:0, gravity:0, drag:0 });                       // everything optional except position
//   fx.burst(opts, count, { speed, spread, up })                    // random directions around opts' velocity
//   fx.setViewport(pixelHeight, fovDegrees)   // each frame (point size is in metres, scaled to pixels)
//   fx.update(dt);  fx.clear();  fx.dispose();
// Size is the sprite diameter in metres. Colours are sRGB hex numbers, interpolated over the particle's life.
import * as THREE from 'three';

const VS = /* glsl */`
attribute float size; attribute vec4 pcolor; varying vec4 vColor; uniform float uScale;
void main() {
  vColor = pcolor;
  vec4 mv = modelViewMatrix * vec4(position, 1.0);
  gl_Position = projectionMatrix * mv;
  gl_PointSize = clamp(size * uScale / max(-mv.z, 0.1), 0.0, 256.0);
}`;
const FS = /* glsl */`
varying vec4 vColor;
void main() {
  float d = length(gl_PointCoord - 0.5) * 2.0;
  if (d > 1.0) discard;
  float a = vColor.a * smoothstep(1.0, 0.35, d);
  gl_FragColor = vec4(vColor.rgb, a);
  #include <colorspace_fragment>
}`;

const _c0 = new THREE.Color(), _c1 = new THREE.Color();

class Layer {
  constructor(max, additive) {
    this.max = max; this.next = 0; this.live = 0;
    this.pos = new Float32Array(max * 3); this.col = new Float32Array(max * 4); this.size = new Float32Array(max);
    this.vel = new Float32Array(max * 3);
    this.life = new Float32Array(max); this.maxLife = new Float32Array(max);
    this.s0 = new Float32Array(max); this.s1 = new Float32Array(max);
    this.c0 = new Float32Array(max * 3); this.c1 = new Float32Array(max * 3);
    this.a0 = new Float32Array(max); this.a1 = new Float32Array(max);
    this.grav = new Float32Array(max); this.drag = new Float32Array(max);
    this.geo = new THREE.BufferGeometry();
    this.posAttr = new THREE.BufferAttribute(this.pos, 3).setUsage(THREE.DynamicDrawUsage);
    this.colAttr = new THREE.BufferAttribute(this.col, 4).setUsage(THREE.DynamicDrawUsage);
    this.sizeAttr = new THREE.BufferAttribute(this.size, 1).setUsage(THREE.DynamicDrawUsage);
    this.geo.setAttribute('position', this.posAttr);
    this.geo.setAttribute('pcolor', this.colAttr);
    this.geo.setAttribute('size', this.sizeAttr);
    this.uniforms = { uScale: { value: 600 } };
    this.mat = new THREE.ShaderMaterial({
      uniforms: this.uniforms, vertexShader: VS, fragmentShader: FS, transparent: true, depthWrite: false,
      blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending,
    });
    this.points = new THREE.Points(this.geo, this.mat);
    this.points.frustumCulled = false; this.points.renderOrder = additive ? 6 : 5;
  }
}

export class ParticleSystem {
  constructor({ max = 1500 } = {}) {
    this.object = new THREE.Group(); this.object.name = 'particles';
    this.layers = { add: new Layer(max, true), alpha: new Layer(max, false) };
    this.object.add(this.layers.alpha.points, this.layers.add.points);
    this.enabled = true;
    this.density = 1;               // 0..1: fraction of emit() calls that spawn a particle (quality setting)
  }

  setViewport(pixelHeight, fovDeg) {
    const s = pixelHeight / (2 * Math.tan(THREE.MathUtils.degToRad(fovDeg) / 2));
    this.layers.add.uniforms.uScale.value = s; this.layers.alpha.uniforms.uScale.value = s;
  }

  emit(o) {
    if (!this.enabled || (this.density < 1 && Math.random() > this.density)) return;
    const L = this.layers[o.layer || 'alpha'];
    const i = L.next; L.next = (L.next + 1) % L.max;
    const life = o.life ?? 0.6;
    L.life[i] = life; L.maxLife[i] = life;
    L.pos[i * 3] = o.x; L.pos[i * 3 + 1] = o.y; L.pos[i * 3 + 2] = o.z;
    L.vel[i * 3] = o.vx || 0; L.vel[i * 3 + 1] = o.vy || 0; L.vel[i * 3 + 2] = o.vz || 0;
    L.s0[i] = o.size0 ?? 0.3; L.s1[i] = o.size1 ?? L.s0[i];
    _c0.set(o.color0 ?? 0xffffff); _c1.set(o.color1 ?? o.color0 ?? 0xffffff);
    L.c0[i * 3] = _c0.r; L.c0[i * 3 + 1] = _c0.g; L.c0[i * 3 + 2] = _c0.b;
    L.c1[i * 3] = _c1.r; L.c1[i * 3 + 1] = _c1.g; L.c1[i * 3 + 2] = _c1.b;
    L.a0[i] = o.a0 ?? 1; L.a1[i] = o.a1 ?? 0;
    L.grav[i] = o.gravity ?? 0; L.drag[i] = o.drag ?? 0;
  }

  /** Emit `count` particles with randomised velocity: base (vx,vy,vz) + random in a sphere of `spread` m/s. */
  burst(o, count, spread = 3, jitterPos = 0) {
    for (let k = 0; k < count; k++) {
      const a = Math.random() * Math.PI * 2, u = Math.random() * 2 - 1, r = Math.sqrt(1 - u * u), m = Math.random() * spread;
      this.emit({
        ...o,
        x: o.x + (Math.random() - 0.5) * jitterPos, y: o.y + (Math.random() - 0.5) * jitterPos, z: o.z + (Math.random() - 0.5) * jitterPos,
        vx: (o.vx || 0) + Math.cos(a) * r * m, vy: (o.vy || 0) + u * m, vz: (o.vz || 0) + Math.sin(a) * r * m,
        life: (o.life ?? 0.6) * (0.7 + Math.random() * 0.6),
      });
    }
  }

  update(dt) {
    for (const key of ['add', 'alpha']) {
      const L = this.layers[key];
      let live = 0;
      for (let i = 0; i < L.max; i++) {
        if (L.life[i] <= 0) { L.size[i] = 0; L.col[i * 4 + 3] = 0; continue; }
        L.life[i] -= dt;
        if (L.life[i] <= 0) { L.size[i] = 0; L.col[i * 4 + 3] = 0; continue; }
        live++;
        const k = 1 - L.life[i] / L.maxLife[i];
        const dg = Math.max(0, 1 - L.drag[i] * dt);
        L.vel[i * 3] *= dg; L.vel[i * 3 + 1] = L.vel[i * 3 + 1] * dg - L.grav[i] * dt; L.vel[i * 3 + 2] *= dg;
        L.pos[i * 3] += L.vel[i * 3] * dt; L.pos[i * 3 + 1] += L.vel[i * 3 + 1] * dt; L.pos[i * 3 + 2] += L.vel[i * 3 + 2] * dt;
        L.size[i] = L.s0[i] + (L.s1[i] - L.s0[i]) * k;
        const o = i * 3, q = i * 4;
        L.col[q] = L.c0[o] + (L.c1[o] - L.c0[o]) * k;
        L.col[q + 1] = L.c0[o + 1] + (L.c1[o + 1] - L.c0[o + 1]) * k;
        L.col[q + 2] = L.c0[o + 2] + (L.c1[o + 2] - L.c0[o + 2]) * k;
        L.col[q + 3] = L.a0[i] + (L.a1[i] - L.a0[i]) * k;
      }
      L.live = live;
      L.posAttr.needsUpdate = true; L.colAttr.needsUpdate = true; L.sizeAttr.needsUpdate = true;
    }
  }

  get count() { return this.layers.add.live + this.layers.alpha.live; }

  clear() { for (const L of Object.values(this.layers)) { L.life.fill(0); L.size.fill(0); L.col.fill(0); } }

  dispose() {
    for (const L of Object.values(this.layers)) { L.geo.dispose(); L.mat.dispose(); }
    this.object.removeFromParent();
  }
}
