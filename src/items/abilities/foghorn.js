// Foghorn (Captain Marlow): a blast that spins out everyone nearby.
import { Ring, Dome, Timer } from '../fxkit.js';

export const FOGHORN_RADIUS = 22;

export default {
  id: 'foghorn',
  use(sys, kart) {
    const p = kart.pos;
    sys.race._sfx(kart, 'horn', 1);
    for (let i = 0; i < 4; i++) {
      sys.add(new Timer(i * 0.11, () => {
        sys.add(new Ring({ x: kart.pos.x, y: kart.pos.y + 0.3, z: kart.pos.z, color: i % 2 ? 0x9bd0ff : 0xffffff, r0: 1, r1: FOGHORN_RADIUS, life: 0.55 }));
        sys.add(new Dome({ x: kart.pos.x, y: kart.pos.y + 1, z: kart.pos.z, color: 0xbfe0ff, r0: 1.5, r1: FOGHORN_RADIUS * 0.75, life: 0.45, opacity: 0.18 }));
      }));
    }
    if (kart === sys.race.cameraTarget) sys.race.camera.shake(0.5);
    for (let i = 0; i < 30; i++) {
      const a = Math.random() * 6.28, sp = 10 + Math.random() * 14;
      sys.fx.emit({ layer: 'add', x: p.x, y: p.y + 1, z: p.z, vx: Math.cos(a) * sp, vy: Math.random() * 3, vz: Math.sin(a) * sp, life: 0.45, size0: 0.5, size1: 0.1, color0: 0xffffff, color1: 0x7fb8ff, a0: 0.9, a1: 0, drag: 1.5 });
    }
    for (const k of sys.race.karts) {
      if (k === kart || k.respawnT >= 0) continue;
      const dx = k.pos.x - p.x, dz = k.pos.z - p.z;
      if (dx * dx + dz * dz > FOGHORN_RADIUS * FOGHORN_RADIUS || Math.abs(k.pos.y - p.y) > 5) continue;
      sys.hit(k, { type: 'spin', duration: 1.5 }, kart, 'foghorn');
    }
  },
};
