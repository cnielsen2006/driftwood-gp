// Hot Pie Barrage (Nana Brisa): lobs three scalding pies down the track in a fan.
import { buildPie } from '../models.js';
import { launch } from '../coconut.js';

export default {
  id: 'hot_pie',
  use(sys, kart) {
    const fan = [-0.2, 0, 0.2];
    fan.forEach((a, i) => {
      sys.later(i * 0.12, () => {
        if (kart.respawnT >= 0) return;
        launch(sys, kart, { kind: 'pie', itemId: 'hot_pie', hitFx: 'pie', model: buildPie(), dirAngle: a, speed: 50, bounces: 1, radius: 0.7,
          hit: { type: 'spin', duration: 1.3 }, trail: { layer: 'add', color0: 0xffd27a, color1: 0xe0562a, size: 0.38, a0: 0.8, life: 0.35 } });
        sys.race._sfx(kart, 'fire_shot', 0.7);
      });
    });
    const p = kart.pos;
    for (let i = 0; i < 12; i++) sys.fx.emit({ layer: 'add', x: p.x, y: p.y + 1.2, z: p.z, vx: (Math.random() - 0.5) * 5, vy: 2 + Math.random() * 3, vz: (Math.random() - 0.5) * 5, life: 0.5, size0: 0.4, size1: 0.06, color0: 0xffe9a0, color1: 0xe0782a, a0: 1, a1: 0, gravity: 6 });
  },
};
