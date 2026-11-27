// Sunscreen Slick: a puddle dropped behind the kart. Whoever drives through it slides, out of control.
import * as THREE from 'three';
import { buildSlick } from './models.js';
import { Trap } from './trap.js';
import { Ring } from './fxkit.js';

export default {
  id: 'slick',
  held() { const g = buildSlick(); g.scale.setScalar(0.3); g.position.y = -0.2; return g; },
  use(sys, kart) {
    const f = kart.forward;
    const pos = new THREE.Vector3(kart.pos.x - f.x * 3.3, kart.pos.y, kart.pos.z - f.z * 3.3);
    const m = buildSlick();
    const trap = new Trap(sys, kart, pos, {
      kind: 'slick', model: m, radius: 2.1, life: 30, hit: { type: 'slide', duration: 2.6, grace: 0.6 }, exitTime: 0.5,
      onVisual(tr) { m.userData.shine.visible = Math.floor(tr.t * 2.5) % 2 === 0 || tr.state !== 'live'; },
      onTrigger(sys, tr, victim, landed) {
        const p = victim.pos;
        sys.race._sfx(victim, 'splash', 0.6);
        if (landed) { victim.heading += (Math.random() < 0.5 ? -1 : 1) * 0.5; const r = victim.right, sg = (Math.random() < 0.5 ? -1 : 1) * 4; victim.addImpulse(r.x * sg, 0, r.z * sg); }
        for (let i = 0; i < 20; i++) {
          const a = Math.random() * 6.28, sp = 2 + Math.random() * 5;
          sys.fx.emit({ layer: 'alpha', x: p.x, y: p.y + 0.2, z: p.z, vx: Math.cos(a) * sp, vy: 1 + Math.random() * 3, vz: Math.sin(a) * sp, life: 0.7, size0: 0.35, size1: 0.2, color0: 0xffe066, color1: 0xff9b21, a0: 0.9, a1: 0, gravity: 10 });
        }
      },
    });
    sys.add(trap);
    sys.race._sfx(kart, 'drop_trap', 0.9);
    sys.add(new Ring({ x: pos.x, y: pos.y + 0.2, z: pos.z, color: 0xffe066, r0: 0.5, r1: 3.2, life: 0.35 }));
  },
};
