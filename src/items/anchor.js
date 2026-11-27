// Anchor Drop: targets the leader. A warning shadow tracks them, locks, then a giant anchor falls and crushes.
import * as THREE from 'three';
import { Frame, QueryResult } from '../track/Track.js';
import { buildAnchor, canvasTexture, cached } from './models.js';
import { Ring } from './fxkit.js';

const WARN = 1.9, LOCK_AT = WARN, FALL = 0.5, HEIGHT = 30, ROOF_HEIGHT = 6.2, RADIUS = 3.3;
const _fr = new Frame(), _p = new THREE.Vector3();

function targetTexture() {
  return cached('anchor:tex', () => canvasTexture(128, 128, (g) => {
    const r = g.createRadialGradient(64, 64, 6, 64, 64, 62);
    r.addColorStop(0, 'rgba(120,0,0,0.65)'); r.addColorStop(0.8, 'rgba(160,10,10,0.35)'); r.addColorStop(1, 'rgba(160,10,10,0)');
    g.fillStyle = r; g.beginPath(); g.arc(64, 64, 62, 0, 6.3); g.fill();
    g.strokeStyle = '#ff3b30'; g.lineWidth = 7; g.beginPath(); g.arc(64, 64, 52, 0, 6.3); g.stroke();
    g.lineWidth = 5; g.beginPath(); g.moveTo(64, 14); g.lineTo(64, 38); g.moveTo(64, 90); g.lineTo(64, 114); g.moveTo(14, 64); g.lineTo(38, 64); g.moveTo(90, 64); g.lineTo(114, 64); g.stroke();
    g.fillStyle = '#ffd60a'; g.beginPath(); g.arc(64, 64, 6, 0, 6.3); g.fill();
  }));
}

export class AnchorDrop {
  constructor(sys, owner, target) {
    this.sys = sys; this.owner = owner; this.target = target; this.kind = 'anchor'; this.itemId = 'anchor'; this.threat = true;
    this.t = 0; this.phase = 'warn'; this.lock = new THREE.Vector3(); this.q = new QueryResult();
    this.object3D = new THREE.Group();
    this.mat = new THREE.MeshBasicMaterial({ map: targetTexture(), transparent: true, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4, side: THREE.DoubleSide });
    this.shadow = new THREE.Mesh(cached('anchor:plane', () => new THREE.PlaneGeometry(2, 2).rotateX(-Math.PI / 2)), this.mat);
    this.shadow.renderOrder = 6; this.shadow.frustumCulled = false;
    this.anchor = buildAnchor(); this.anchor.visible = false;
    // a red light column over the target point: readable from far away at speed
    this.beamMat = new THREE.MeshBasicMaterial({ color: 0xff3b30, transparent: true, opacity: 0.3, depthWrite: false, blending: THREE.AdditiveBlending, side: THREE.DoubleSide });
    this.beam = new THREE.Mesh(cached('anchor:beam', () => new THREE.CylinderGeometry(0.9, 1.6, 40, 12, 1, true).translate(0, 20, 0)), this.beamMat);
    this.beam.frustumCulled = false; this.beam.renderOrder = 6;
    this.object3D.add(this.shadow, this.anchor, this.beam);
    this.predict(this.lock, 0.35); this.shadow.position.copy(this.lock);
    this.tick = 0; this.anchorY = 0; this.acc = 0; this.lastV = target.vF;
    this.H = HEIGHT;
  }
  /** Drop height: inside a tunnel (ice cave / skull cave) the anchor falls from just under the roof instead of through it. */
  _dropHeight() {
    const d = this.sys.track.def, c = d.cave || d.features?.cave, s = this.lock ? this.q.s : 0;
    return c && s >= c.from - 2 && s <= c.to + 2 ? ROOF_HEIGHT : HEIGHT;
  }
  /** Where the target will be in `lead` seconds, following the track (so it also works in corners). */
  predict(out, lead) {
    const tg = this.target, tr = this.sys.track;
    const s = tg.q.s + tg.vF * lead + 0.5 * (this.acc || 0) * lead * lead, lim = tg.q.corridor - 1.5;
    tr.frameAt(s, _fr);
    const lat = Math.max(-lim, Math.min(lim, tg.q.lateral));
    tr.pointAt(_fr, lat, _p, 0);
    return out.copy(_p);
  }
  distTo() { return 0; }
  eta() { return Math.max(0, WARN + FALL - this.t); }

  update(dt, sys) {
    this.t += dt;
    const tg = this.target;
    this.acc = this.acc * 0.9 + 0.1 * Math.max(-20, Math.min(20, (tg.vF - this.lastV) / dt)); this.lastV = tg.vF;
    if (this.phase === 'warn') {
      if (this.t < LOCK_AT) this.predict(this.lock, (WARN - this.t) + FALL);   // aim at where the target will be at impact; it locks when the anchor starts to fall (dodge sideways!)
      sys.track.query(this.lock, -1, this.q); this.lock.y = this.q.height;
      this.H = this._dropHeight(); this.beam.scale.y = this.H === HEIGHT ? 1 : (this.H + 0.3) / 40;
      this.tick += dt;
      if (this.tick > 0.3 - 0.15 * (this.t / WARN) && tg === sys.race.cameraTarget) { this.tick = 0; sys.race._sfx(tg, 'count_beep', 0.5); }
      if (this.t >= WARN) { this.phase = 'fall'; this.fallT = 0; this.anchor.visible = true; sys.race._sfx(tg, 'whoosh', 1); }
    } else if (this.phase === 'fall') {
      this.fallT += dt;
      const k = Math.min(1, this.fallT / FALL);
      this.anchorY = this.lock.y + this.H * (1 - k * k);
      if (this.fallT >= FALL) { this._impact(sys); this.phase = 'stuck'; this.stuckT = 0; this.anchorY = this.lock.y; this.threat = false; }
    } else {
      this.stuckT += dt;
      return this.stuckT < 1.3;
    }
    return true;
  }

  _impact(sys) {
    const p = this.lock;
    sys.race._sfx(this.target, 'explosion', 1);
    sys.race._sfx(this.target, 'squish', 0.8);
    sys.add(new Ring({ x: p.x, y: p.y + 0.25, z: p.z, color: 0xffffff, r0: 1, r1: 10, life: 0.5 }));
    sys.add(new Ring({ x: p.x, y: p.y + 0.3, z: p.z, color: 0xffd9a0, r0: 0.5, r1: 7, life: 0.4, filled: true, opacity: 0.4 }));
    for (let i = 0; i < 40; i++) {
      const a = Math.random() * 6.28, sp = 4 + Math.random() * 10;
      sys.fx.emit({ layer: 'alpha', x: p.x, y: p.y + 0.3, z: p.z, vx: Math.cos(a) * sp, vy: 1 + Math.random() * 5, vz: Math.sin(a) * sp, life: 1.0, size0: 0.8, size1: 3.0, color0: 0xe9d6a0, color1: 0xc9b480, a0: 0.7, a1: 0, drag: 2.2 });
      sys.fx.emit({ layer: 'add', x: p.x, y: p.y + 0.5, z: p.z, vx: Math.cos(a) * sp * 1.2, vy: 3 + Math.random() * 9, vz: Math.sin(a) * sp * 1.2, life: 0.6, size0: 0.35, size1: 0.05, color0: 0xfff0b0, color1: 0xff9a30, a0: 1, a1: 0, gravity: 22 });
    }
    sys.fx.emit({ layer: 'add', x: p.x, y: p.y + 0.5, z: p.z, life: 0.2, size0: 2, size1: 9, color0: 0xffffff, color1: 0xffd070, a0: 0.9, a1: 0 });
    const ct = sys.race.cameraTarget;
    if (ct && Math.hypot(ct.pos.x - p.x, ct.pos.z - p.z) < 60) sys.race.camera.shake(0.6);
    for (const k of sys.race.karts) {
      if (k === this.owner) continue;
      const dx = k.pos.x - p.x, dz = k.pos.z - p.z;
      if (dx * dx + dz * dz > (RADIUS + 0.9) * (RADIUS + 0.9) || Math.abs(k.pos.y - p.y) > 3) continue;
      if (sys.hit(k, { type: 'spin', duration: 1.8, grace: 0.8 }, this.owner, 'anchor')) sys.S(k).squash = 1.3;
    }
  }

  visual(alpha, dt) {
    if (this.phase === 'warn') {
      const k = this.t / WARN;
      this.shadow.position.lerp(this.lock, 1 - Math.exp(-18 * dt));
      this.shadow.position.y = this.lock.y + 0.12;
      const r = (9 - 5 * Math.min(1, k * 1.1)) * 0.5 + 0.4;
      this.shadow.scale.setScalar(r * (1 + 0.08 * Math.sin(this.t * (14 + 14 * k))) * 1.5);
      this.mat.opacity = 0.55 + 0.4 * (0.5 + 0.5 * Math.sin(this.t * (10 + 18 * k)));
      this.shadow.rotation.y = this.t * 1.5;
      this.beam.position.copy(this.shadow.position); this.beamMat.opacity = 0.18 + 0.22 * (0.5 + 0.5 * Math.sin(this.t * (10 + 18 * k)));
    } else if (this.phase === 'fall') {
      this.shadow.position.y = this.lock.y + 0.12; this.shadow.scale.setScalar(RADIUS * 0.9 * 1.5); this.mat.opacity = 0.9; this.beam.position.copy(this.shadow.position); this.beamMat.opacity = 0.5;
      this.anchor.position.set(this.lock.x, this.anchorY, this.lock.z); this.anchor.rotation.y = this.t * 3;
    } else {
      const k = this.stuckT / 1.3;
      this.anchor.position.set(this.lock.x, this.lock.y - Math.max(0, k - 0.6) * 5, this.lock.z);
      this.mat.opacity = Math.max(0, 0.9 - k * 2); this.shadow.scale.setScalar(RADIUS * 1.5 * (1 + k)); this.beam.visible = false;
    }
  }
  dispose() { this.mat.dispose(); this.beamMat.dispose(); }
}

export default {
  id: 'anchor',
  held() { const g = buildAnchor(); g.scale.setScalar(0.4); g.position.y = -0.6; return g; },
  use(sys, kart) {
    // the leader; if that is us, the best-placed rival
    let target = sys.leader();
    if (!target || target === kart) target = sys.race.order?.find(r => r.kart !== kart)?.kart;
    if (!target) return false;
    sys.add(new AnchorDrop(sys, kart, target));
    sys.race._sfx(kart, 'whoosh', 0.7);
    if (target.isPlayer) sys.race._sfx(target, 'horn', 0.5);
  },
};
