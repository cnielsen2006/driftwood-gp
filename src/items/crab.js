// Crab Trap: dropped behind the kart. A red crab in a wicker cage that pinches and stops whoever hits it.
import * as THREE from 'three';
import { buildCrabTrap, setClaws } from './models.js';
import { Trap } from './trap.js';
import { Ring } from './fxkit.js';

export default {
  id: 'crab',
  held() { const g = buildCrabTrap(); g.scale.setScalar(0.5); return g; },
  use(sys, kart) {
    const f = kart.forward;
    const pos = new THREE.Vector3(kart.pos.x - f.x * 2.9, kart.pos.y, kart.pos.z - f.z * 2.9);
    const m = buildCrabTrap();
    const trap = new Trap(sys, kart, pos, {
      kind: 'crab', model: m, radius: 1.35, life: 30, hit: { type: 'stun', duration: 1.5 }, exitTime: 0.55,
      onVisual(tr) { setClaws(m, tr.state === 'live' ? 0 : 1, tr.t); m.userData.crab.position.y = 0.45 + Math.sin(tr.t * 3) * 0.04; },
      onTrigger(sys, tr, victim, landed) {
        const p = tr.pos;
        sys.race._sfx(victim, 'squish', 1);
        sys.add(new Ring({ x: p.x, y: p.y + 0.2, z: p.z, color: 0xff6a3d, r0: 0.8, r1: 4.5, life: 0.4 }));
        for (let i = 0; i < 24; i++) {
          const a = Math.random() * 6.28, sp = 3 + Math.random() * 6;
          sys.fx.emit({ layer: 'add', x: p.x, y: p.y + 0.8, z: p.z, vx: Math.cos(a) * sp, vy: 2 + Math.random() * 5, vz: Math.sin(a) * sp, life: 0.6, size0: 0.4, size1: 0.07, color0: 0xffb089, color1: 0xff3b1a, a0: 1, a1: 0, gravity: 12 });
        }
      },
    });
    sys.add(trap);
    sys.race._sfx(kart, 'drop_trap', 0.9);
    for (let i = 0; i < 8; i++) sys.fx.emit({ layer: 'alpha', x: pos.x, y: pos.y + 0.2, z: pos.z, vx: (Math.random() - 0.5) * 4, vy: 1 + Math.random() * 2, vz: (Math.random() - 0.5) * 4, life: 0.6, size0: 0.5, size1: 1.6, color0: 0xe9d6a0, color1: 0xd9c48c, a0: 0.5, a1: 0, drag: 2 });
  },
};
