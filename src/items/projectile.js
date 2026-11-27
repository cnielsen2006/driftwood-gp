// Projectile: straight-line missile that follows the road surface height, bounces off the corridor walls
// (track queries) and hits the first kart it touches. Used by the coconut and the hot-pie barrage.
import * as THREE from 'three';
import { QueryResult } from '../track/Track.js';
import { events } from '../core/events.js';

const KART_R = 1.0;

export class Projectile {
  /**
   * opts: { kind, itemId, model:Object3D, pos:Vector3, dir:{x,z}, speed, bounces=2, radius=0.55, hover=0.6, hit:{type,duration..},
   *         life=8, trail:{ color0, color1, size }, spin=8, hitFx:'coconut'|'pie' }
   */
  constructor(sys, owner, o) {
    this.sys = sys; this.owner = owner; this.kind = o.kind; this.itemId = o.itemId || o.kind;
    this.object3D = new THREE.Group(); this.model = o.model; this.object3D.add(this.model);
    this.pos = o.pos.clone(); this.prev = o.pos.clone(); this.dir = { x: o.dir.x, z: o.dir.z };
    this.speed = o.speed; this.bounces = o.bounces ?? 2; this.bounced = 0; this.radius = o.radius ?? 0.55; this.hover = o.hover ?? 0.6;
    this.hitSpec = o.hit; this.life = o.life ?? 8; this.t = 0; this.trail = o.trail; this.spin = o.spin ?? 8; this.hitFx = o.hitFx || o.kind;
    this.q = new QueryResult(); this.qi = -1; this.hopPhase = Math.random() * 6; this.done = false; this.arm = 0.3;
    sys.track.query(this.pos, -1, this.q); this.qi = this.q.index;
    this.pos.y = this.q.height + this.hover; this.prev.copy(this.pos);
    this.object3D.position.copy(this.pos);
  }

  update(dt, sys) {
    this.t += dt; this.life -= dt; this.arm -= dt;
    if (this.life <= 0) { this._fizzle(sys); return false; }
    this.prev.copy(this.pos);
    this.pos.x += this.dir.x * this.speed * dt; this.pos.z += this.dir.z * this.speed * dt;
    const q = this.q;
    sys.track.query(this.pos, this.qi, q); this.qi = q.index;
    // walls
    const lim = q.corridor - 0.6;
    if (Math.abs(q.lateral) > lim) {
      const side = q.lateral > 0 ? 1 : -1, nx = -q.right.x * side, nz = -q.right.z * side;     // inward normal
      const over = Math.abs(q.lateral) - lim;
      this.pos.x += nx * over * 1.05; this.pos.z += nz * over * 1.05;
      const d = this.dir.x * nx + this.dir.z * nz;
      if (d < 0) {
        if (this.bounced >= this.bounces) { this._fizzle(sys, true); return false; }
        this.bounced++;
        this.dir.x -= 2 * d * nx; this.dir.z -= 2 * d * nz;
        const l = Math.hypot(this.dir.x, this.dir.z) || 1; this.dir.x /= l; this.dir.z /= l;
        this.hopPhase = 0;
        for (let i = 0; i < 8; i++) sys.fx.emit({ layer: 'add', x: this.pos.x, y: this.pos.y, z: this.pos.z, vx: (Math.random() - 0.5) * 6, vy: 1 + Math.random() * 3, vz: (Math.random() - 0.5) * 6, life: 0.3, size0: 0.25, size1: 0.04, color0: 0xfff0a0, color1: 0xff9a30, a0: 1, a1: 0, gravity: 9 });
        sys.race._sfx(this.owner, 'wall_hit', 0.5);
      }
      sys.track.query(this.pos, this.qi, q); this.qi = q.index;
    }
    // follow the road with a bouncy hop
    this.hopPhase += dt;
    const hop = Math.abs(Math.sin(this.hopPhase * 7.5)) * 0.35;
    // over a gap (Cinder Peak lava jump) the track query reports a 60 m drop: glide across at the height we had instead of diving into the lava
    let gy = q.height;
    if (q.gap) { if (this.gapY == null) this.gapY = this.pos.y - this.hover; gy = this.gapY; } else this.gapY = null;
    this.pos.y = gy + this.hover + hop;
    // trail
    if (this.trail && Math.random() < 0.8) {
      const T = this.trail;
      sys.fx.emit({ layer: T.layer || 'alpha', x: this.pos.x, y: this.pos.y - 0.1, z: this.pos.z, vx: (Math.random() - 0.5) * 1.2, vy: 0.6 + Math.random(), vz: (Math.random() - 0.5) * 1.2,
        life: T.life ?? 0.4, size0: T.size ?? 0.35, size1: (T.size ?? 0.35) * 2.2, color0: T.color0, color1: T.color1, a0: T.a0 ?? 0.55, a1: 0 });
    }
    // karts
    for (const k of sys.race.karts) {
      if (k === this.owner && this.arm > 0) continue;
      if (k.respawnT >= 0 || k.ghosted || k.intangible || k.invulnerable) continue;
      if (sys.S(k).grace > 0) continue;
      const dx = k.pos.x - this.pos.x, dz = k.pos.z - this.pos.z;
      const rr = KART_R + this.radius;
      if (dx * dx + dz * dz > rr * rr || Math.abs(k.pos.y + 0.5 - this.pos.y) > 1.8) continue;
      this._impact(sys, k);
      return false;
    }
    return true;
  }

  _impact(sys, k) {
    const landed = sys.hit(k, this.hitSpec, this.owner, this.itemId);
    const p = this.pos;
    const pie = this.hitFx === 'pie';
    const c0 = pie ? 0xffd27a : 0xffe9a0, c1 = pie ? 0xe0782a : 0xb4691f;
    for (let i = 0; i < 22; i++) {
      const a = Math.random() * 6.28, sp = 3 + Math.random() * 8;
      sys.fx.emit({ layer: 'add', x: p.x, y: p.y, z: p.z, vx: Math.cos(a) * sp, vy: 2 + Math.random() * 6, vz: Math.sin(a) * sp, life: 0.5, size0: 0.4, size1: 0.06, color0: c0, color1: c1, a0: 1, a1: 0, gravity: 14 });
    }
    for (let i = 0; i < 8; i++) sys.fx.emit({ layer: 'alpha', x: p.x, y: p.y, z: p.z, vx: (Math.random() - 0.5) * 5, vy: 1 + Math.random() * 3, vz: (Math.random() - 0.5) * 5, life: 0.8, size0: 0.6, size1: 2.2, color0: pie ? 0xffe0b0 : 0xd8c9a8, color1: 0xb9a98a, a0: 0.55, a1: 0, drag: 2 });
    sys.fx.emit({ layer: 'add', x: p.x, y: p.y, z: p.z, life: 0.18, size0: 1.0, size1: 4.0, color0: 0xffffff, color1: 0xffd070, a0: 0.9, a1: 0 });
    sys.race._sfx(k, landed ? 'explosion' : 'shield_pop', landed ? 0.8 : 0.6);
    this.done = true;
  }

  _fizzle(sys, wall = false) {
    const p = this.pos;
    for (let i = 0; i < 10; i++) sys.fx.emit({ layer: 'add', x: p.x, y: p.y, z: p.z, vx: (Math.random() - 0.5) * 6, vy: 1 + Math.random() * 3, vz: (Math.random() - 0.5) * 6, life: 0.4, size0: 0.35, size1: 0.05, color0: 0xffd9a0, color1: 0x9a5a20, a0: 1, a1: 0, gravity: 9 });
    this.done = true;
  }

  visual(alpha) {
    const o = this.object3D;
    o.position.lerpVectors(this.prev, this.pos, alpha);
    this.model.rotation.x += 0.35; this.model.rotation.z += 0.12;
  }

  dispose() { /* shared geometry / materials */ }
}
