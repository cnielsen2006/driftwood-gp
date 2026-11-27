// Coconut Cannon: fast bouncing projectile (hold brake to fire backwards). Spins out the first kart it hits.
import * as THREE from 'three';
import { buildCoconut } from './models.js';
import { Projectile } from './projectile.js';

export function launch(sys, kart, { scale = 1.3, dirAngle = 0, backward = false, speed = 56, kind = 'coconut', model = buildCoconut(), hit, bounces = 2, trail, itemId, hitFx, radius = 0.55 } = {}) {
  const sgn = backward ? -1 : 1, a = kart.heading + dirAngle + (backward ? Math.PI : 0);
  const dir = { x: Math.sin(a), z: Math.cos(a) };
  const f = kart.forward;
  const pos = new THREE.Vector3(kart.pos.x + f.x * 2.3 * sgn, kart.pos.y + 0.6, kart.pos.z + f.z * 2.3 * sgn);
  model.scale.setScalar(scale); const p = new Projectile(sys, kart, { kind, itemId, model, pos, dir, speed: speed + (backward ? 0 : Math.max(0, kart.vF) * 0.25), bounces, hit, trail, hitFx, radius });
  sys.add(p);
  return p;
}

export default {
  id: 'coconut',
  held: buildCoconut,
  use(sys, kart, ctx) {
    launch(sys, kart, { backward: ctx.backward, hit: { type: 'spin', duration: 1.4 },
      trail: { color0: 0xd8c9a8, color1: 0xb9a98a, size: 0.3 } });
    sys.race._sfx(kart, 'fire_shot', 0.9);
    const f = kart.forward, s = ctx.backward ? -1 : 1;
    for (let i = 0; i < 8; i++) sys.fx.emit({ layer: 'add', x: kart.pos.x + f.x * 2.2 * s, y: kart.pos.y + 0.7, z: kart.pos.z + f.z * 2.2 * s, vx: f.x * s * (4 + Math.random() * 6) + (Math.random() - 0.5) * 3, vy: Math.random() * 2, vz: f.z * s * (4 + Math.random() * 6) + (Math.random() - 0.5) * 3, life: 0.25, size0: 0.5, size1: 0.1, color0: 0xfff0b0, color1: 0xff9a30, a0: 1, a1: 0 });
  },
};
