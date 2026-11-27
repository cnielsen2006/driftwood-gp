// Big Wave (Koa Breaker): a wave surges forward along the track, washing rivals aside. The user rides behind it with a boost.
import * as THREE from 'three';
import { Frame } from '../../track/Track.js';
import { buildWave } from '../models.js';

const _fr = new Frame(), _p = new THREE.Vector3();
const RANGE = 120;

class WaveEnt {
  constructor(sys, owner) {
    this.sys = sys; this.owner = owner; this.kind = 'wave'; this.itemId = 'big_wave';
    this.model = buildWave(); this.object3D = new THREE.Group(); this.object3D.add(this.model);
    this.s = owner.q.s + 4; this.traveled = 0; this.t = 0; this.hitSet = new Set([owner]);
    this.speed = Math.max(owner.vF, 18) + 12; this.pos = new THREE.Vector3(); this.yaw = 0; this.grow = 0;
    this._place();
  }
  _place() {
    const tr = this.sys.track; tr.frameAt(this.s, _fr);
    this.hw = _fr.hw + 3;
    this.pos.set(_fr.pos.x, _fr.pos.y, _fr.pos.z); this.yaw = Math.atan2(_fr.f.x, _fr.f.z);
  }
  update(dt, sys) {
    this.t += dt;
    const step = this.speed * dt; this.s = sys.track.wrapS(this.s + step); this.traveled += step;
    this._place();
    // spray along the crest
    for (let i = 0; i < 6; i++) {
      const lat = (Math.random() * 2 - 1) * this.hw;
      sys.track.pointAt(_fr, lat, _p, 2.4 + Math.random() * 1.2);
      sys.fx.emit({ layer: 'add', x: _p.x, y: _p.y, z: _p.z, vx: _fr.f.x * 6 + (Math.random() - 0.5) * 3, vy: 2 + Math.random() * 3, vz: _fr.f.z * 6 + (Math.random() - 0.5) * 3, life: 0.5, size0: 0.55, size1: 0.1, color0: 0xffffff, color1: 0x7fe8ff, a0: 0.9, a1: 0, gravity: 8 });
    }
    for (let i = 0; i < 4; i++) {
      const lat = (Math.random() * 2 - 1) * this.hw;
      sys.track.pointAt(_fr, lat, _p, 0.3);
      sys.fx.emit({ layer: 'alpha', x: _p.x - _fr.f.x * 2, y: _p.y, z: _p.z - _fr.f.z * 2, vx: 0, vy: 1, vz: 0, life: 0.6, size0: 0.9, size1: 2.2, color0: 0xcff6ff, color1: 0x7fe0f0, a0: 0.5, a1: 0 });
    }
    for (const k of sys.race.karts) {
      if (this.hitSet.has(k) || k.respawnT >= 0) continue;
      const ds = sys.track.deltaS(this.s, k.q.s);
      if (ds < -1 || ds > 5) continue;
      if (Math.abs(k.q.lateral) > this.hw) continue;
      this.hitSet.add(k);
      if (sys.hit(k, { type: 'slide', duration: 2.4, grace: 1.0 }, this.owner, 'big_wave')) {
        const side = k.q.lateral >= 0 ? 1 : -1, r = k.q.right;
        k.addImpulse(r.x * side * 9, 0, r.z * side * 9);
        k.vel.x *= 0.6; k.vel.z *= 0.6;
        sys.race._sfx(k, 'splash', 0.8);
        for (let i = 0; i < 30; i++) sys.fx.emit({ layer: 'add', x: k.pos.x, y: k.pos.y + 0.5, z: k.pos.z, vx: (Math.random() - 0.5) * 9 + r.x * side * 6, vy: 3 + Math.random() * 6, vz: (Math.random() - 0.5) * 9 + r.z * side * 6, life: 0.7, size0: 0.5, size1: 0.1, color0: 0xffffff, color1: 0x4fd8f2, a0: 1, a1: 0, gravity: 14 });
      }
    }
    return this.traveled < RANGE;
  }
  visual(alpha, dt) {
    const o = this.object3D;
    this.grow = Math.min(1, this.grow + dt * 3);
    const fade = this.traveled > RANGE - 20 ? Math.max(0.01, (RANGE - this.traveled) / 20) : 1;
    o.position.copy(this.pos); o.rotation.set(0, this.yaw, 0);
    o.scale.set(this.hw * 2, (0.6 + 0.4 * this.grow) * fade, 1);
    this.model.position.y = Math.sin(this.t * 6) * 0.1;
  }
  dispose() {}
}

export default {
  id: 'big_wave',
  use(sys, kart) {
    kart.applyBoost(0.95, 2.4, { source: 'ability', kick: true });
    sys.race._sfx(kart, 'wave', 1);
    sys.add(new WaveEnt(sys, kart));
    if (kart === sys.race.cameraTarget) sys.race.camera.shake(0.3);
  },
};
