// Sandstorm: everyone ahead is slowed and half blind for 4 s (the player gets a screen-space sand overlay in the HUD).
import * as THREE from 'three';
import { Ring } from './fxkit.js';
import { cached } from './models.js';

export const STORM_TIME = 4;

/** Swirling sand around a victim while its status timer `key` ('blind' | 'ink') is running. */
export function sandSwirl(sys, kart, time, { c0 = 0xe9c577, c1 = 0xc79a4a, rate = 70, key = 'blind' } = {}) {
  sys.add({
    t: 0, acc: 0,
    update(dt) {
      this.t += dt; this.acc += dt * rate;
      const S = sys.S(kart);
      if (S[key] <= 0 && this.t > 0.2) return false;
      const p = kart.visPos;
      while (this.acc >= 1) {
        this.acc -= 1;
        const a = Math.random() * 6.28 + this.t * 6, r = 1.4 + Math.random() * 1.4;
        sys.fx.emit({ layer: 'alpha', x: p.x + Math.cos(a) * r, y: p.y + 0.2 + Math.random() * 1.8, z: p.z + Math.sin(a) * r, vx: -Math.sin(a) * 7, vy: 0.6, vz: Math.cos(a) * 7, life: 0.55, size0: 0.55, size1: 1.5, color0: c0, color1: c1, a0: 0.7, a1: 0, drag: 0.5 });
      }
      return this.t < time + 0.3;
    },
  });
}

export function buildTornado() {
  const g = new THREE.Group();
  const mat = cached('tornado:mat', () => new THREE.MeshLambertMaterial({ color: 0xe0b25a, emissive: 0x7a5420, side: THREE.DoubleSide }));
  for (let i = 0; i < 5; i++) {
    const r = 0.14 + i * 0.12;
    const m = new THREE.Mesh(cached('tornado:geo' + i, () => new THREE.CylinderGeometry(r + 0.12, r, 0.22, 8, 1, true)), mat);
    m.position.y = 0.15 + i * 0.2; m.rotation.y = i * 0.5; g.add(m);
  }
  return g;
}

export default {
  id: 'storm',
  held: buildTornado,
  use(sys, kart) {
    const p = kart.pos, f = kart.forward;
    sys.race._sfx(kart, 'whoosh', 1);
    sys.add(new Ring({ x: p.x, y: p.y + 0.2, z: p.z, color: 0xe9c577, r0: 1, r1: 12, life: 0.6, additive: false, opacity: 0.6 }));
    // a rolling wall of sand blown forward
    for (let i = 0; i < 70; i++) {
      const spread = (Math.random() - 0.5) * 1.6, sp = 18 + Math.random() * 18;
      const ang = Math.atan2(f.x, f.z) + spread;
      sys.fx.emit({ layer: 'alpha', x: p.x + f.x * 1.5, y: p.y + 0.4 + Math.random() * 1.8, z: p.z + f.z * 1.5, vx: Math.sin(ang) * sp, vy: Math.random() * 2, vz: Math.cos(ang) * sp, life: 0.9, size0: 0.8, size1: 3.2, color0: 0xecc97f, color1: 0xc79a4a, a0: 0.75, a1: 0, drag: 1.3 });
    }
    const myDist = kart.racer?.dist ?? 0;
    for (const r of sys.race.racers) {
      const k = r.kart;
      if (k === kart || r.dist <= myDist) continue;
      if (sys.hit(k, { type: 'slow', factor: 0.68, duration: STORM_TIME }, kart, 'storm')) {
        sys.S(k).blind = STORM_TIME;
        sandSwirl(sys, k, STORM_TIME);
        sys.race._sfx(k, 'whoosh', 0.7);
      }
    }
  },
};
