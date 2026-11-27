// Jellyfish Zap: shocks every rival within a radius (stun + shrinking speed).
import * as THREE from 'three';
import { buildJelly } from './models.js';
import { Ring, Dome, Bolt } from './fxkit.js';

const RADIUS = 16;
const _a = new THREE.Vector3(), _b = new THREE.Vector3();

export default {
  id: 'jelly',
  held() { const g = buildJelly(); g.scale.setScalar(0.8); g.position.y = 0.2; return g; },
  radius: RADIUS,
  use(sys, kart) {
    const p = kart.pos;
    // the jellyfish pops up over the kart, pulses, then discharges
    const jm = buildJelly(); jm.scale.setScalar(1.15);
    sys.add({
      object3D: jm, t: 0,
      update(dt) { this.t += dt; return this.t < 0.55; },
      visual() {
        jm.position.set(kart.visPos.x, kart.visPos.y + 2.6 + this.t * 0.8, kart.visPos.z);
        const s = 1.15 * (1 + 0.2 * Math.sin(this.t * 28)) * (this.t > 0.4 ? 1 + (this.t - 0.4) * 6 : 1);
        jm.scale.set(s, 1.15, s); jm.rotation.y = this.t * 6;
      },
    });
    sys.race._sfx(kart, 'zap', 1);
    sys.add(new Dome({ x: p.x, y: p.y + 1, z: p.z, color: 0xff7ad9, r0: 1, r1: RADIUS, life: 0.5, opacity: 0.4, follow: kart }));
    sys.add(new Dome({ x: p.x, y: p.y + 1, z: p.z, color: 0xfff3a0, r0: 0.5, r1: RADIUS * 0.8, life: 0.35, opacity: 0.35, follow: kart }));
    sys.add(new Ring({ x: p.x, y: p.y + 0.2, z: p.z, color: 0xffee70, r0: 1, r1: RADIUS, life: 0.5 }));
    sys.add(new Ring({ x: p.x, y: p.y + 0.25, z: p.z, color: 0xff7ad9, r0: 1, r1: RADIUS * 0.7, life: 0.4 }));
    for (let i = 0; i < 40; i++) {
      const a = Math.random() * 6.28, sp = 6 + Math.random() * 10;
      sys.fx.emit({ layer: 'add', x: p.x, y: p.y + 1, z: p.z, vx: Math.cos(a) * sp, vy: Math.random() * 4, vz: Math.sin(a) * sp, life: 0.5, size0: 0.4, size1: 0.06, color0: 0xfff3a0, color1: 0xff7ad9, a0: 1, a1: 0, drag: 1.5 });
    }
    if (kart === sys.race.cameraTarget) sys.race.camera.shake(0.3);
    for (const k of sys.race.karts) {
      if (k === kart || k.respawnT >= 0) continue;
      const dx = k.pos.x - p.x, dz = k.pos.z - p.z;
      if (dx * dx + dz * dz > RADIUS * RADIUS || Math.abs(k.pos.y - p.y) > 5) continue;
      // lightning to the victim even if the shield eats the hit
      sys.add(new Bolt({ a: () => _a.set(kart.visPos.x, kart.visPos.y + 1.4, kart.visPos.z), b: () => _b.set(k.visPos.x, k.visPos.y + 0.9, k.visPos.z), life: 0.4 }));
      if (sys.hit(k, { type: 'stun', duration: 0.8, grace: 0.9 }, kart, 'jelly')) {
        k.hit({ type: 'slow', factor: 0.55, duration: 2.6, force: true });
        sys.race._sfx(k, 'zap', 0.7);
        for (let i = 0; i < 18; i++) sys.fx.emit({ layer: 'add', x: k.pos.x + (Math.random() - 0.5) * 1.4, y: k.pos.y + 0.3 + Math.random() * 1.2, z: k.pos.z + (Math.random() - 0.5) * 1.4, vx: (Math.random() - 0.5) * 4, vy: 2 + Math.random() * 3, vz: (Math.random() - 0.5) * 4, life: 0.45, size0: 0.3, size1: 0.05, color0: 0xffffff, color1: 0xffe14d, a0: 1, a1: 0, gravity: 8 });
      }
    }
  },
};
