// Overclock (Pepper): a long, fierce turbo burn with a trail of sparks.
import { Ring } from '../fxkit.js';
import { flameBurst } from '../chili.js';

export const OVERCLOCK_TIME = 4.5;

export default {
  id: 'overclock',
  use(sys, kart) {
    kart.applyBoost(1.25, OVERCLOCK_TIME, { source: 'ability', kick: true });
    sys.race._sfx(kart, 'whoosh', 1);
    flameBurst(sys, kart, 34);
    const p = kart.pos;
    sys.add(new Ring({ x: p.x, y: p.y + 0.2, z: p.z, color: 0xff8a1a, r0: 1, r1: 7, life: 0.5 }));
    // sparks swirl around the kart while the burn lasts
    sys.add({
      t: 0,
      update(dt) {
        this.t += dt;
        const q = kart.visPos, f = kart.forward;
        for (let i = 0; i < 2; i++) {
          const a = Math.random() * 6.28, r = 0.9 + Math.random() * 0.6;
          sys.fx.emit({ layer: 'add', x: q.x + Math.cos(a) * r, y: q.y + 0.3 + Math.random() * 1.0, z: q.z + Math.sin(a) * r, vx: -f.x * 8 + (Math.random() - 0.5) * 2, vy: Math.random() * 2, vz: -f.z * 8 + (Math.random() - 0.5) * 2,
            life: 0.4, size0: 0.4, size1: 0.05, color0: 0xffe27a, color1: 0xff4a12, a0: 1, a1: 0 });
        }
        return this.t < OVERCLOCK_TIME && kart.boosting;
      },
    });
    if (kart === sys.race.cameraTarget) sys.race.camera.shake(0.25);
  },
};
