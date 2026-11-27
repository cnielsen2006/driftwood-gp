// Trap: a stationary hazard dropped on the road. Persists until something hits it or ~30 s pass.
// Karts that are invulnerable / ghosted / in post-hit grace drive over it harmlessly; a shielded kart pops its shield on it.
import * as THREE from 'three';
import { QueryResult } from '../track/Track.js';

export class Trap {
  /** opts: { kind, itemId, model, radius, life=30, arm=0.6, hit, onTrigger(sys, trap, kart, landed), onTick(sys, trap, dt), exitTime=0.4 } */
  constructor(sys, owner, pos, o) {
    this.sys = sys; this.owner = owner; this.kind = o.kind; this.itemId = o.itemId || o.kind; this.isTrap = true;
    this.model = o.model; this.object3D = new THREE.Group(); this.object3D.add(this.model);
    this.radius = o.radius; this.life = o.life ?? 30; this.arm = o.arm ?? 0.6; this.hit = o.hit; this.o = o;
    this.q = new QueryResult(); sys.track.query(pos, -1, this.q);
    if (this.q.gap) {                                          // dropped while flying over a gap: put it on the road just before the gap instead of in the lava
      const tr = sys.track; let s = this.q.s; for (let n = 0; n < 40 && tr.isGap(s); n++) s -= 2;
      const fr = tr.frameAt(s - 2), lat = Math.max(-fr.hw * 0.8, Math.min(fr.hw * 0.8, this.q.lateral));
      pos = tr.pointAt(fr, lat, new THREE.Vector3(), 0); sys.track.query(pos, -1, this.q);
    }
    this.pos = new THREE.Vector3(pos.x, this.q.height, pos.z);
    this.lat = this.q.lateral; this.s = this.q.s;
    this.object3D.position.copy(this.pos);
    this.object3D.rotation.y = Math.random() * 6.28;
    this.t = 0; this.state = 'live'; this.exit = 0; this.scale = 0;
    this.align();
  }
  align() { const n = this.q.normal; this.object3D.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), n); this.object3D.rotateY(this.yaw0 ??= Math.random() * 6.28); }

  update(dt, sys) {
    this.t += dt;
    if (this.state === 'live') {
      this.life -= dt; this.arm -= dt;
      this.o.onTick?.(sys, this, dt);
      if (this.life <= 0) { this.state = 'exit'; this.exit = 0.4; this.o.onExpire?.(sys, this); }
      else if (this.arm <= -0.0) {
        for (const k of sys.race.karts) {
          if (k.respawnT >= 0 || k.ghosted || k.intangible || k.invulnerable) continue;
          if (sys.S(k).grace > 0) continue;
          if (k === this.owner && this.t < 1.6) continue;
          const dx = k.pos.x - this.pos.x, dz = k.pos.z - this.pos.z, rr = this.radius + 0.8;
          if (dx * dx + dz * dz > rr * rr || Math.abs(k.pos.y - this.pos.y) > 1.6) continue;
          const landed = sys.hit(k, this.hit, this.owner, this.itemId);
          this.o.onTrigger?.(sys, this, k, landed);
          this.state = 'exit'; this.exit = this.o.exitTime ?? 0.4; this.victim = k;
          break;
        }
      }
    } else { this.exit -= dt; if (this.exit <= 0) return false; }
    return true;
  }

  visual(alpha, dt) {
    const o = this.object3D;
    let target = this.state === 'live' ? 1 : 0;
    if (this.state === 'live' && this.life < 3) target = 0.85 + 0.15 * Math.sin(this.t * 14);      // blink when about to expire
    this.scale += (target - this.scale) * Math.min(1, (this.state === 'live' ? 9 : 16) * dt);
    const pop = this.t < 0.3 ? 1 + 0.35 * Math.sin((this.t / 0.3) * Math.PI) : 1;
    o.scale.setScalar(Math.max(0.001, this.scale * pop));
    this.o.onVisual?.(this, dt);
  }
  dispose() {}
}
