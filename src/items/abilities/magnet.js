// Coin Magnet (ZUZU-9): pulls in nearby coins and steals a rival's held item.
import * as THREE from 'three';
import { events } from '../../core/events.js';
import { Ring, Bolt } from '../fxkit.js';
import { CFG } from '../../config.js';

const COIN_RADIUS = 48, STEAL_RADIUS = 45;
const _a = new THREE.Vector3(), _b = new THREE.Vector3();

export default {
  id: 'magnet',
  use(sys, kart) {
    const race = sys.race, p = kart.pos;
    sys.race._sfx(kart, 'magnet', 1);
    sys.add(new Ring({ x: p.x, y: p.y + 0.3, z: p.z, color: 0xff4a5a, r0: 1, r1: 14, life: 0.6 }));
    sys.add(new Ring({ x: p.x, y: p.y + 0.4, z: p.z, color: 0x4a7aff, r0: 14, r1: 1, life: 0.6 }));
    // coins (only the human's kart banks coins)
    let pulled = 0;
    if (kart.isPlayer && race.coinMesh) {
      const coins = race.track.coins;
      for (let i = 0; i < coins.length; i++) {
        if (!race.coinState[i]) continue;
        const c = coins[i].pos, dx = c.x - p.x, dz = c.z - p.z;
        if (dx * dx + dz * dz > COIN_RADIUS * COIN_RADIUS) continue;
        race.coinState[i] = 0; race.coinsLeft--; kart.racer.coins += CFG.race.coinValue; pulled++;
        const cp = c.clone(), delay = Math.hypot(dx, dz) / 120;
        sys.add({ t: 0, update(dt) {
          this.t += dt; const k = Math.min(1, this.t / (0.25 + delay));
          const x = cp.x + (kart.visPos.x - cp.x) * k, y = cp.y + (kart.visPos.y + 1 - cp.y) * k, z = cp.z + (kart.visPos.z - cp.z) * k;
          sys.fx.emit({ layer: 'add', x, y, z, life: 0.2, size0: 0.55, size1: 0.1, color0: 0xffe066, color1: 0xffa800, a0: 1, a1: 0 });
          if (k >= 1) { events.emit('coin', { race, racer: kart.racer, kart, total: kart.racer.coins, pos: cp }); race._sfx(kart, 'coin', 0.5); return false; }
          return true;
        } });
      }
    }
    // steal an item: nearest rival holding one (prefer the ones ahead)
    let best = null, bd = 1e9;
    for (const r of sys.race.racers) {
      const k = r.kart;
      if (k === kart || !k.heldItem || k.ghosted || k.respawnT >= 0) continue;
      const d = Math.hypot(k.pos.x - p.x, k.pos.z - p.z) + (r.dist > (kart.racer?.dist ?? 0) ? 0 : 10);
      if (d < STEAL_RADIUS && d < bd) { bd = d; best = k; }
    }
    let stolen = null;
    if (best) {
      stolen = best.heldItem.id;
      const uses = best.heldItem.uses;
      best.heldItem = null;
      sys.add(new Bolt({ a: () => _a.set(best.visPos.x, best.visPos.y + 1.2, best.visPos.z), b: () => _b.set(kart.visPos.x, kart.visPos.y + 1.2, kart.visPos.z), life: 0.5, color0: 0xffffff, color1: 0xff5a6a, width: 0.45, jitter: 0.35 }));
      for (let i = 0; i < 18; i++) sys.fx.emit({ layer: 'add', x: best.pos.x, y: best.pos.y + 1, z: best.pos.z, vx: (kart.pos.x - best.pos.x) * 1.2 + (Math.random() - 0.5) * 5, vy: 2 + Math.random() * 3, vz: (kart.pos.z - best.pos.z) * 1.2 + (Math.random() - 0.5) * 5, life: 0.5, size0: 0.4, size1: 0.08, color0: 0xff8a8a, color1: 0x4a7aff, a0: 1, a1: 0 });
      sys.giveItem(kart, stolen, uses);
      events.emit('item:hit', { race, target: best, kart: best, racer: best.racer, source: kart, item: 'magnet', type: 'steal', stolen });
    }
    sys.lastMagnet = { pulled, stolen };
  },
};
