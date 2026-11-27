// Homing Gull: a seagull that follows the track to the racer directly ahead (or the nearest rival if leading).
import { buildGull } from './models.js';
import { Homer } from './homing.js';

export function pickHomingTarget(sys, kart, preferLeader = false) {
  if (preferLeader) {
    const lead = sys.leader();
    if (lead && lead !== kart) return lead;
    return sys.kartBehind(kart);
  }
  const ahead = sys.kartAhead(kart);
  if (ahead) return ahead;
  const rv = sys.rivals(kart, 400).sort((a, b) => Math.abs(a.ds) - Math.abs(b.ds))[0];
  return rv ? rv.kart : null;
}

export default {
  id: 'gull',
  held: buildGull,
  use(sys, kart) {
    const target = pickHomingTarget(sys, kart);
    if (!target) return false;
    const m = buildGull(); m.scale.setScalar(1.25);
    sys.add(new Homer(sys, kart, target, { kind: 'gull', model: m, hit: { type: 'stun', duration: 1.4 }, speed: 47, feathers: [0xffffff, 0xcfd8e6] }));
    sys.race._sfx(kart, 'bird', 0.9);
    if (target.isPlayer) sys.race._sfx(target, 'bird', 0.9);
  },
};
