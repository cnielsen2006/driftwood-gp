// Small reusable visual-effect entities for the items system (expanding rings / domes, particle lightning,
// glowing lines). Each follows the entity contract used by ItemSystem:
//   update(dt, sys) -> false when finished     visual(alpha, dt, sys)     dispose(sys)     object3D (optional)
import * as THREE from 'three';
import { ringGeometry, discGeometry, sphereGeometry } from './models.js';

/** Flat ring that expands over the ground (or any oriented plane) and fades out. */
export class Ring {
  constructor({ x, y, z, color = 0xffffff, r0 = 0.5, r1 = 8, life = 0.5, filled = false, opacity = 0.9, normal = null, additive = true }) {
    this.life = life; this.t = 0; this.r0 = r0; this.r1 = r1; this.opacity = opacity;
    this.mat = new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false, side: THREE.DoubleSide, blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending });
    this.object3D = new THREE.Mesh(filled ? discGeometry() : ringGeometry(), this.mat);
    this.object3D.position.set(x, y, z); this.object3D.renderOrder = 7; this.object3D.frustumCulled = false;
    if (normal) this.object3D.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), normal);
    this.object3D.scale.setScalar(r0);
  }
  update(dt) { this.t += dt; return this.t < this.life; }
  visual() {
    const k = Math.min(1, this.t / this.life), e = 1 - (1 - k) * (1 - k);
    this.object3D.scale.setScalar(this.r0 + (this.r1 - this.r0) * e);
    this.mat.opacity = this.opacity * (1 - k) * (1 - k * 0.3);
  }
  dispose() { this.mat.dispose(); }
}

/** Expanding translucent dome / sphere (shockwaves, ink clouds). */
export class Dome {
  constructor({ x, y, z, color = 0xffffff, r0 = 0.5, r1 = 8, life = 0.5, opacity = 0.5, additive = true, follow = null }) {
    this.life = life; this.t = 0; this.r0 = r0; this.r1 = r1; this.opacity = opacity; this.follow = follow;
    this.mat = new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false, blending: additive ? THREE.AdditiveBlending : THREE.NormalBlending });
    this.object3D = new THREE.Mesh(sphereGeometry(), this.mat);
    this.object3D.position.set(x, y, z); this.object3D.renderOrder = 7; this.object3D.frustumCulled = false;
    this.object3D.scale.setScalar(r0);
  }
  update(dt) { this.t += dt; return this.t < this.life; }
  visual() {
    const k = Math.min(1, this.t / this.life), e = 1 - (1 - k) * (1 - k);
    if (this.follow) this.object3D.position.set(this.follow.visPos.x, this.follow.visPos.y + 0.8, this.follow.visPos.z);
    this.object3D.scale.setScalar(this.r0 + (this.r1 - this.r0) * e);
    this.mat.opacity = this.opacity * (1 - k);
  }
  dispose() { this.mat.dispose(); }
}

/** Particle lightning bolt from a to b (re-rolled every step for flicker). a/b may be functions returning Vector3-likes. */
export class Bolt {
  constructor({ a, b, life = 0.35, color0 = 0xffffff, color1 = 0xffe14d, width = 0.5, jitter = 0.7, segs = 9 }) {
    Object.assign(this, { a, b, life, color0, color1, width, jitter, segs }); this.t = 0;
  }
  update(dt, sys) {
    this.t += dt;
    const A = typeof this.a === 'function' ? this.a() : this.a, B = typeof this.b === 'function' ? this.b() : this.b;
    const n = this.segs;
    for (let i = 0; i <= n; i++) {
      const u = i / n, edge = Math.sin(u * Math.PI);
      const j = this.jitter * edge;
      sys.fx.emit({ layer: 'add', x: A.x + (B.x - A.x) * u + (Math.random() - 0.5) * j * 2, y: A.y + (B.y - A.y) * u + (Math.random() - 0.5) * j * 2, z: A.z + (B.z - A.z) * u + (Math.random() - 0.5) * j * 2,
        life: 0.1, size0: this.width * (0.7 + 0.5 * edge), size1: this.width * 0.3, color0: this.color0, color1: this.color1, a0: 1, a1: 0 });
    }
    return this.t < this.life;
  }
}

/** Timed callback entity (spawn follow-up effects without owning a class). */
export class Timer {
  constructor(delay, fn) { this.t = delay; this.fn = fn; }
  update(dt, sys) { this.t -= dt; if (this.t <= 0) { this.fn(sys); return false; } return true; }
}
