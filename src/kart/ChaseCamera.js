// Chase camera: follows a kart with yaw lag, speed FOV, drift offset, look-back, shake and ground clamp.
//   const cam = new ChaseCamera(aspect);  cam.camera (THREE.PerspectiveCamera)
//   cam.snap(kart); cam.update(dt, kart, track); cam.shake(amount); cam.setAspect(a)
import * as THREE from 'three';
import { CFG } from '../config.js';
import { clamp, damp, dampAngle, angleDiff } from '../core/math.js';
import { QueryResult } from '../track/Track.js';

const C = CFG.camera;
const _target = new THREE.Vector3(), _look = new THREE.Vector3(), _desired = new THREE.Vector3(), _off = new THREE.Vector3();

export class ChaseCamera {
  constructor(aspect = 16 / 9) {
    this.camera = new THREE.PerspectiveCamera(C.fov, aspect, 0.3, 2600);
    this.yaw = 0; this.fov = C.fov; this.dist = C.distance; this.back = 0; this.sideOff = 0; this.roll = 0;
    this.pos = new THREE.Vector3(); this.lookAt = new THREE.Vector3(); this.offset = new THREE.Vector3(); this.lookOff = new THREE.Vector3();
    this.shakeAmp = 0; this.time = 0; this.hint = -1; this.q = new QueryResult();
    this.pos.set(0, 5, -10);
    this.intro = 0;
  }
  setAspect(a) { this.camera.aspect = a; this.camera.updateProjectionMatrix(); }
  shake(a) { this.shakeAmp = Math.max(this.shakeAmp, a); }

  snap(kart) {
    this.yaw = kart.visHeading || kart.heading;
    this.fov = C.fov; this.dist = C.distance; this.back = 0; this.sideOff = 0;
    this._compute(1 / 60, kart, null, true);
  }

  update(dt, kart, track) { this._compute(dt, kart, track, false); }

  _compute(dt, kart, track, snap) {
    this.time += dt;
    const cam = this.camera;
    const speed = Math.max(0, kart.vF);
    const sf = clamp(speed / 30, 0, 1.2);
    const boost = kart.boostTime > 0 ? 1 : 0;
    // look back
    const lb = kart.control.lookBack ? 1 : 0;
    this.back = damp(this.back, lb, 10, dt);
    // yaw: blend kart heading with its velocity direction, then lag
    let aim = kart.visHeading;
    if (speed > 4) aim += clamp(angleDiff(Math.atan2(kart.vel.x, kart.vel.z), kart.visHeading), -0.6, 0.6) * 0.5;
    aim += kart.driftBlend * -kart.driftDir * 0.12;
    this.yaw = snap ? aim : dampAngle(this.yaw, aim, C.yawLag, dt);
    const yaw = this.yaw + this.back * Math.PI;
    const dist = (C.distance + 1.3 * sf + boost * 0.7) * (1 - 0.22 * this.back);
    const height = C.height + 0.5 * sf - 0.5 * this.back;
    this.sideOff = damp(this.sideOff, kart.drifting ? kart.driftDir * 0.9 * (1 - this.back) : 0, 5, dt);
    const sinY = Math.sin(yaw), cosY = Math.cos(yaw);
    // target point: slightly above the kart
    _target.copy(kart.visPos); _target.y += 0.8;
    _desired.set(_target.x - sinY * dist - cosY * this.sideOff * -1, _target.y + height, _target.z - cosY * dist + sinY * this.sideOff * -1);
    // keep above the road surface
    if (track) {
      track.query(_desired, this.hint, this.q); this.hint = this.q.index;
      if (Math.abs(this.q.lateral) < this.q.corridor + 1) _desired.y = Math.max(_desired.y, this.q.roadHeight + 1.1);
    }
    _desired.y = Math.max(_desired.y, kart.visPos.y + 0.9);
    // smooth the offset from the kart (not the world position) so speed never creates a trailing lag
    _off.subVectors(_desired, kart.visPos);
    if (snap) this.offset.copy(_off);
    else {
      const k = 1 - Math.exp(-C.posLag * dt);
      this.offset.x += (_off.x - this.offset.x) * k; this.offset.z += (_off.z - this.offset.z) * k;
      this.offset.y += (_off.y - this.offset.y) * (1 - Math.exp(-7 * dt));
    }
    this.pos.copy(kart.visPos).add(this.offset);
    // look-at: ahead of the kart (behind it when looking back)
    const la = C.lookAhead * (1 - 2 * this.back);
    _look.set(_target.x + Math.sin(this.yaw) * la, _target.y + 0.9 + 0.0, _target.z + Math.cos(this.yaw) * la);
    _look.sub(kart.visPos);
    if (snap) this.lookOff.copy(_look); else this.lookOff.lerp(_look, 1 - Math.exp(-14 * dt));
    this.lookAt.copy(kart.visPos).add(this.lookOff);
    // shake
    this.shakeAmp = damp(this.shakeAmp, 0, 6, dt);
    const sh = this.shakeAmp;
    cam.position.set(this.pos.x + (Math.random() - 0.5) * sh, this.pos.y + (Math.random() - 0.5) * sh, this.pos.z + (Math.random() - 0.5) * sh);
    cam.up.set(0, 1, 0);
    cam.lookAt(this.lookAt);
    // gentle roll into corners
    this.roll = damp(this.roll, clamp(kart.yawRate * 0.012, -0.05, 0.05) * (1 - this.back), 5, dt);
    cam.rotateZ(this.roll);
    const fovT = C.fov + C.fovSpeed * clamp(speed / 34, 0, 1.2) + C.fovBoost * boost;
    this.fov = snap ? fovT : damp(this.fov, fovT, 5, dt);
    if (Math.abs(cam.fov - this.fov) > 0.01) { cam.fov = this.fov; cam.updateProjectionMatrix(); }
  }
}
