// Keyboard + gamepad input. poll(dt) returns the shared per-kart control object:
//   { steer(-1 left..+1 right), throttle(0..1), brake(0..1), drift, useItem, ability, lookBack }
// Edge-triggered actions (pause, reset, confirm) are read with input.consume('pause'|'reset'|'confirm').
import { clamp, approach } from './math.js';

export function makeControl() {
  return { steer: 0, throttle: 0, brake: 0, drift: false, useItem: false, ability: false, lookBack: false };
}

const KEYS = {
  left: ['ArrowLeft', 'KeyA'], right: ['ArrowRight', 'KeyD'],
  throttle: ['ArrowUp', 'KeyW'], brake: ['ArrowDown', 'KeyS'],
  drift: ['Space', 'ShiftLeft', 'ShiftRight'],
  useItem: ['KeyE', 'ControlLeft', 'ControlRight', 'Enter'],
  ability: ['KeyQ'], lookBack: ['KeyC'],
};
const EDGE = { Escape: 'pause', KeyP: 'pause', KeyR: 'reset', Enter: 'confirm', Space: 'confirm' };
const PREVENT = new Set(['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', 'Space', 'Tab']);

export class Input {
  constructor() {
    this.keys = new Set();
    this.control = makeControl();
    this.edges = { pause: false, reset: false, confirm: false };
    this.steerKb = 0;
    this.enabled = true;
    this.gamepadConnected = false;
    this._attached = null;
    this._kd = (e) => {
      if (e.target && /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName)) return;
      if (PREVENT.has(e.code)) e.preventDefault();
      if (!e.repeat) { this.keys.add(e.code); const ed = EDGE[e.code]; if (ed) this.edges[ed] = true; }
    };
    this._ku = (e) => { this.keys.delete(e.code); };
    this._blur = () => { this.keys.clear(); };
  }

  attach(target = window) {
    this.detach();
    target.addEventListener('keydown', this._kd);
    target.addEventListener('keyup', this._ku);
    window.addEventListener('blur', this._blur);
    this._attached = target;
  }
  detach() {
    if (!this._attached) return;
    this._attached.removeEventListener('keydown', this._kd);
    this._attached.removeEventListener('keyup', this._ku);
    window.removeEventListener('blur', this._blur);
    this._attached = null;
  }

  _down(list) { for (const k of list) if (this.keys.has(k)) return true; return false; }

  /** Read and clear an edge-triggered action. */
  consume(name) { const v = this.edges[name]; this.edges[name] = false; return v; }
  clearEdges() { this.edges.pause = this.edges.reset = this.edges.confirm = false; }

  _pad() {
    if (typeof navigator === 'undefined' || !navigator.getGamepads) return null;
    const pads = navigator.getGamepads();
    for (const p of pads) if (p && p.connected) return p;
    return null;
  }

  poll(dt) {
    const c = this.control;
    if (!this.enabled) { Object.assign(c, makeControl()); return c; }
    // keyboard
    const T = this.touch && this.touch.active ? this.touch : null;   // on-screen buttons (src/ui/touch.js)
    const target = clamp((this._down(KEYS.right) ? 1 : 0) - (this._down(KEYS.left) ? 1 : 0) + (T ? (T.right ? 1 : 0) - (T.left ? 1 : 0) : 0), -1, 1);
    const rate = target === 0 ? 14 : (Math.sign(target) !== Math.sign(this.steerKb) && this.steerKb !== 0 ? 18 : 9);
    this.steerKb = approach(this.steerKb, target, rate * dt);
    let steer = this.steerKb;
    let throttle = this._down(KEYS.throttle) ? 1 : 0;
    let brake = this._down(KEYS.brake) ? 1 : 0;
    let drift = this._down(KEYS.drift);
    let useItem = this._down(KEYS.useItem);
    let ability = this._down(KEYS.ability);
    let lookBack = this._down(KEYS.lookBack);
    // gamepad
    const p = this._pad();
    this.gamepadConnected = !!p;
    if (p) {
      const dz = (v) => (Math.abs(v) < 0.14 ? 0 : (v - Math.sign(v) * 0.14) / 0.86);
      const ax = dz(p.axes[0] || 0);
      if (ax !== 0) steer = clamp(ax, -1, 1);
      const b = (i) => (p.buttons[i] ? p.buttons[i].value : 0);
      throttle = Math.max(throttle, b(7), b(0));
      brake = Math.max(brake, b(6), b(1));
      drift = drift || b(5) > 0.5 || b(2) > 0.5;
      useItem = useItem || b(3) > 0.5 || b(4) > 0.5;
      ability = ability || b(10) > 0.5;
      lookBack = lookBack || b(11) > 0.5;
      if (b(9) > 0.5 && !this._padStart) this.edges.pause = true;
      this._padStart = b(9) > 0.5;
      if (b(0) > 0.5 && !this._padA) this.edges.confirm = true;
      this._padA = b(0) > 0.5;
    }
    if (T) { if (!T.brake) throttle = 1; brake = Math.max(brake, T.brake ? 1 : 0); drift = drift || T.drift; useItem = useItem || T.item; ability = ability || T.ability; }
    c.steer = steer; c.throttle = throttle; c.brake = brake;
    c.drift = drift; c.useItem = useItem; c.ability = ability; c.lookBack = lookBack;
    return c;
  }
}
