// On-screen touch controls (steer left/right, drift, item, ability, brake, pause; throttle is automatic).
// Shown only on touch devices (coarse pointer / touch events) or with ?touch=1, and only while a race is on.
// Feeds Input via `input.touch` = { active, left, right, brake, drift, item, ability }, read in Input.poll().
import { h, ICON } from './menus/ui.js';

export function isTouchDevice(params) {
  try {
    if (params?.get('touch') === '1') return true;
    if (params?.get('touch') === '0') return false;
    return (window.matchMedia && window.matchMedia('(pointer: coarse)').matches) || (navigator.maxTouchPoints > 0 && 'ontouchstart' in window);
  } catch (e) { return false; }
}

export class TouchControls {
  constructor(input, root) {
    this.input = input; this.root = root;
    this.state = { active: false, left: false, right: false, brake: false, drift: false, item: false, ability: false };
    input.touch = this.state;
    const mk = (key, label, cls, html) => {
      const b = h('div', { class: 'tbtn ' + cls, 'data-k': key, role: 'button', 'aria-label': label }, html ? h('span', { html }) : null, h('em', null, label));
      const press = new Set();
      const set = (on) => { this.state[key] = on; b.classList.toggle('down', on); };
      b.addEventListener('pointerdown', (e) => { e.preventDefault(); try { b.setPointerCapture(e.pointerId); } catch (err) { /* synthetic pointer */ } press.add(e.pointerId); set(true); });
      const up = (e) => { press.delete(e.pointerId); if (!press.size) set(false); };
      b.addEventListener('pointerup', up); b.addEventListener('pointercancel', up); b.addEventListener('lostpointercapture', up);
      b.addEventListener('contextmenu', (e) => e.preventDefault());
      return b;
    };
    const pause = h('div', { class: 'tbtn t-pause', role: 'button', 'aria-label': 'Pause' }, h('span', null, 'II'));
    pause.addEventListener('pointerdown', (e) => { e.preventDefault(); input.edges.pause = true; });
    this.el = h('div', { class: 'touch', 'aria-hidden': 'false' },
      h('div', { class: 'touch-l' }, mk('left', 'Left', 't-left', ICON.arrowL), mk('right', 'Right', 't-right', ICON.arrowR)),
      h('div', { class: 'touch-r' }, mk('ability', 'Ability', 't-ab', ICON.star), mk('item', 'Item', 't-item', ''), mk('drift', 'Drift', 't-drift', ''), mk('brake', 'Brake', 't-brake', '')),
      h('div', { class: 'touch-auto' }, 'AUTO'), pause);
    this.el.style.display = 'none';
    root.prepend(this.el);
    this.el.addEventListener('touchstart', (e) => e.preventDefault(), { passive: false });
  }
  show() { this.state.active = true; this.el.style.display = ''; document.body.classList.add('touch-on'); }
  hide() {
    this.state.active = false; for (const k of ['left', 'right', 'brake', 'drift', 'item', 'ability']) this.state[k] = false;
    this.el.style.display = 'none'; document.body.classList.remove('touch-on');
    this.el.querySelectorAll('.down').forEach(b => b.classList.remove('down'));
  }
}
