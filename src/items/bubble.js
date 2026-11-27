// Bubble Shield: blocks one hit, lasts 8 s.
import * as THREE from 'three';
import { Ring } from './fxkit.js';
import { cached } from './models.js';

export default {
  id: 'bubble',
  held() {
    const g = new THREE.Group();
    const s = new THREE.Mesh(cached('bubble:held:geo', () => new THREE.SphereGeometry(0.6, 12, 8)), cached('bubble:held:mat', () => new THREE.MeshBasicMaterial({ color: 0x9be9ff, transparent: true, opacity: 0.55 })));
    g.add(s); return g;
  },
  use(sys, kart) {
    kart.shield(8);
    sys.race._sfx(kart, 'shield_up', 1);
    const p = kart.pos;
    sys.add(new Ring({ x: p.x, y: p.y + 0.15, z: p.z, color: 0x9be9ff, r0: 1, r1: 4.5, life: 0.5 }));
    for (let i = 0; i < 18; i++) {
      const a = Math.random() * 6.28;
      sys.fx.emit({ layer: 'add', x: p.x + Math.cos(a) * 2, y: p.y + 0.3, z: p.z + Math.sin(a) * 2, vx: -Math.cos(a) * 2, vy: 2 + Math.random() * 2, vz: -Math.sin(a) * 2, life: 0.6, size0: 0.3, size1: 0.08, color0: 0xffffff, color1: 0x7fe3ff, a0: 1, a1: 0 });
    }
  },
};
