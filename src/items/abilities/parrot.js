// Polly Strike (Bibi Lagoon): a homing parrot pesters the race leader (or the best-placed rival if you lead).
import { buildParrot } from '../models.js';
import { Homer } from '../homing.js';
import { pickHomingTarget } from '../gull.js';

export default {
  id: 'parrot',
  use(sys, kart) {
    const target = pickHomingTarget(sys, kart, true);
    if (!target) return false;
    const m = buildParrot(); m.scale.setScalar(1.25);
    sys.add(new Homer(sys, kart, target, { kind: 'parrot', itemId: 'parrot', model: m, hit: { type: 'stun', duration: 1.5 }, speed: 52, feathers: [0x3ecf5b, 0xe63946] }));
    sys.race._sfx(kart, 'bird', 1);
    if (target.isPlayer) sys.race._sfx(target, 'bird', 0.9);
  },
};
