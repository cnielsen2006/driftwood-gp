// Chili Turbo: strong boost for 2 s.
import { buildChili } from './models.js';

export function flameBurst(sys, kart, n = 18) {
  const f = kart.forward, p = kart.pos;
  for (let i = 0; i < n; i++) {
    sys.fx.emit({ layer: 'add', x: p.x - f.x * 1.2 + (Math.random() - 0.5) * 0.8, y: p.y + 0.5 + Math.random() * 0.4, z: p.z - f.z * 1.2 + (Math.random() - 0.5) * 0.8,
      vx: -f.x * (6 + Math.random() * 8) + (Math.random() - 0.5) * 2, vy: Math.random() * 2, vz: -f.z * (6 + Math.random() * 8) + (Math.random() - 0.5) * 2,
      life: 0.4 + Math.random() * 0.25, size0: 0.8, size1: 0.15, color0: 0xffe27a, color1: 0xff3a10, a0: 1, a1: 0 });
  }
}

export default {
  id: 'chili',
  held: buildChili,
  use(sys, kart) {
    kart.applyBoost(1.0, 2.0, { source: 'item', kick: true });
    flameBurst(sys, kart, 20);
    if (kart === sys.race.cameraTarget) sys.race.camera.shake(0.18);
  },
};
