// Triple Chili: three small boosts (one per press).
import { buildTripleChili } from './models.js';
import { flameBurst } from './chili.js';

export default {
  id: 'triple',
  held: buildTripleChili,
  use(sys, kart) {
    kart.applyBoost(0.75, 1.0, { source: 'item', kick: true });
    flameBurst(sys, kart, 12);
  },
};
