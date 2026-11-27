// Ink Cloud (Dr. Fathom): squirts ink over the screens of everyone ahead (screen ink splats for the player, steering noise for AI).
import { events } from '../../core/events.js';
import { Ring, Dome } from '../fxkit.js';
import { sandSwirl } from '../storm.js';

export const INK_TIME = 4.5;

export default {
  id: 'ink_cloud',
  use(sys, kart) {
    const p = kart.pos, f = kart.forward;
    sys.race._sfx(kart, 'ink', 1);
    sys.add(new Dome({ x: p.x + f.x * 2, y: p.y + 1, z: p.z + f.z * 2, color: 0x2a1a55, r0: 0.6, r1: 7, life: 0.7, opacity: 0.6, additive: false }));
    sys.add(new Ring({ x: p.x, y: p.y + 0.2, z: p.z, color: 0x7a4cff, r0: 1, r1: 9, life: 0.5 }));
    for (let i = 0; i < 70; i++) {
      const spread = (Math.random() - 0.5) * 1.8, sp = 12 + Math.random() * 20, ang = Math.atan2(f.x, f.z) + spread;
      sys.fx.emit({ layer: 'alpha', x: p.x + f.x * 1.5, y: p.y + 0.6 + Math.random() * 1.5, z: p.z + f.z * 1.5, vx: Math.sin(ang) * sp, vy: Math.random() * 3, vz: Math.cos(ang) * sp, life: 1.0, size0: 0.8, size1: 3.4, color0: 0x3a2870, color1: 0x120a2a, a0: 0.9, a1: 0, drag: 1.4 });
    }
    for (const r of sys.race.racers) {
      const k = r.kart;
      if (k === kart || r.dist <= (kart.racer?.dist ?? 0) || k.ghosted || k.respawnT >= 0) continue;
      sys.S(k).ink = INK_TIME;
      sandSwirl(sys, k, INK_TIME, { c0: 0x3a2870, c1: 0x120a2a, rate: 55, key: 'ink' });
      sys.race._sfx(k, 'ink', 0.7);
      sys.stats.hits++;
      // ink applies no kart status, but still reports through 'item:hit' for the HUD / stats
      events.emit('item:hit', { race: sys.race, target: k, kart: k, racer: k.racer, source: kart, item: 'ink_cloud', type: 'ink' });
    }
  },
};
