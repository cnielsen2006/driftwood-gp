// Homer: a bird (seagull / parrot) that flies along the track towards its target kart and strikes it.
// It follows the track frame (s, lateral, altitude), so it bends around corners instead of cutting across the scenery.
import * as THREE from 'three';
import { Frame } from '../track/Track.js';
import { flapWings } from './models.js';

const _fr = new Frame(), _p = new THREE.Vector3();

export class Homer {
  /** opts: { kind:'gull'|'parrot', model:Object3D, hit:{type,duration}, speed, life, backward, feathers:[c0,c1] } */
  constructor(sys, owner, target, o) {
    this.sys = sys; this.owner = owner; this.target = target; this.kind = o.kind; this.itemId = o.itemId || o.kind;
    this.threat = true; this.done = false;
    this.model = o.model; this.object3D = new THREE.Group(); this.object3D.add(this.model);
    this.hit = o.hit; this.speedBase = o.speed ?? 46; this.life = o.life ?? 14; this.t = 0; this.feathers = o.feathers || [0xffffff, 0xcfd8e6];
    const tr = sys.track, ok = owner.q;
    const dir = target ? Math.sign(tr.deltaS(target.q.s, ok.s)) || 1 : 1;
    this.s = ok.s + dir * 3.5; this.lat = ok.lateral; this.alt = 1.2;
    this.pos = new THREE.Vector3(); this.prev = new THREE.Vector3(); this.yaw = owner.heading; this.roll = 0; this.dirSign = dir;
    this._place(); this.prev.copy(this.pos);
    this.object3D.position.copy(this.pos);
    this.lastS = this.s;
  }

  _place() {
    const tr = this.sys.track; tr.frameAt(this.s, _fr);
    tr.pointAt(_fr, this.lat, _p, 0);
    this.pos.set(_p.x, _p.y + this.alt, _p.z);
    this.groundY = _p.y;
  }
  distTo() { return this.target ? Math.abs(this.sys.track.deltaS(this.target.q.s, this.s)) : 0; }
  eta() { return this.distTo() / Math.max(10, this.speedBase); }

  update(dt, sys) {
    this.t += dt; this.life -= dt;
    const tg = this.target, tr = sys.track;
    if (this.life <= 0 || !tg) { this._poof(sys, false); return false; }
    this.prev.copy(this.pos);
    const ds = tr.deltaS(tg.q.s, this.s), dir = ds >= 0 ? 1 : -1;
    const speed = Math.max(this.speedBase, tg.vF + 20) * (Math.abs(ds) < 12 ? 0.9 : 1);
    const step = speed * dt;
    this.dirSign = dir;
    if (Math.abs(ds) <= step) this.s = tg.q.s; else this.s += dir * step;
    this.s = tr.wrapS(this.s);
    const L = tg.q.corridor - 1.2;
    const wantLat = Math.max(-L, Math.min(L, tg.q.lateral));
    const dl = wantLat - this.lat, maxL = (Math.abs(ds) < 25 ? 22 : 11) * dt;
    this.lat += Math.max(-maxL, Math.min(maxL, dl));
    // altitude: cruise high, swoop down onto the target
    const close = Math.abs(ds) < 14;
    const altT = close ? 0.9 : 1.7 + 0.35 * Math.sin(this.t * 5);
    this.alt += (altT - this.alt) * Math.min(1, 6 * dt);
    this._place();
    // trailing feathers
    if (Math.random() < 0.5) sys.fx.emit({ layer: 'alpha', x: this.pos.x, y: this.pos.y, z: this.pos.z, vx: (Math.random() - 0.5) * 1.5, vy: -0.5, vz: (Math.random() - 0.5) * 1.5, life: 0.5, size0: 0.22, size1: 0.06, color0: this.feathers[0], color1: this.feathers[1], a0: 0.85, a1: 0, gravity: 1.5 });
    if (!this.cried && Math.abs(ds) < 40) { this.cried = true; sys.race._sfx(tg, 'bird', 0.8); }
    // strike
    const dx = tg.pos.x - this.pos.x, dz = tg.pos.z - this.pos.z;
    if (dx * dx + dz * dz < 2.6 * 2.6 && Math.abs(tg.pos.y + 0.8 - this.pos.y) < 2.2) {
      if (tg.ghosted || tg.intangible) return true;                                         // passes through ghosts
      if (tg.invulnerable || sys.S(tg).grace > 0) return true;                              // wait until it can land
      const landed = sys.hit(tg, this.hit, this.owner, this.itemId);
      this._strike(sys, landed);
      return false;
    }
    return true;
  }

  _strike(sys, landed) {
    const p = this.pos, f = this.feathers;
    for (let i = 0; i < 26; i++) {
      const a = Math.random() * 6.28, sp = 2 + Math.random() * 7;
      sys.fx.emit({ layer: i % 3 ? 'alpha' : 'add', x: p.x, y: p.y, z: p.z, vx: Math.cos(a) * sp, vy: 1 + Math.random() * 5, vz: Math.sin(a) * sp, life: 0.9, size0: 0.32, size1: 0.1, color0: f[0], color1: f[1], a0: 0.95, a1: 0, gravity: 3, drag: 1.2 });
    }
    sys.fx.emit({ layer: 'add', x: p.x, y: p.y, z: p.z, life: 0.16, size0: 1.0, size1: 3.5, color0: 0xffffff, color1: 0xffe9a0, a0: 0.9, a1: 0 });
    sys.race._sfx(this.target, landed ? 'squish' : 'shield_pop', 0.8);
    this.done = true;
  }
  _poof(sys) {
    const p = this.pos;
    for (let i = 0; i < 12; i++) sys.fx.emit({ layer: 'alpha', x: p.x, y: p.y, z: p.z, vx: (Math.random() - 0.5) * 4, vy: Math.random() * 2, vz: (Math.random() - 0.5) * 4, life: 0.7, size0: 0.25, size1: 0.08, color0: this.feathers[0], color1: this.feathers[1], a0: 0.9, a1: 0, gravity: 2 });
    this.done = true;
  }

  visual(alpha, dt) {
    const o = this.object3D;
    o.position.lerpVectors(this.prev, this.pos, alpha);
    const dx = this.pos.x - this.prev.x, dz = this.pos.z - this.prev.z;
    if (dx * dx + dz * dz > 1e-6) this.yaw = Math.atan2(dx, dz);
    o.rotation.set(0, this.yaw, 0);
    this.model.rotation.z = Math.sin(this.t * 3) * 0.12;
    this.model.position.y = Math.sin(this.t * 14) * 0.06;
    flapWings(this.model, this.t * 22);
  }
  dispose() {}
}
