// Menu navigation: one object drives keyboard, gamepad and mouse for whatever DOM layer is on top.
//
//   const layer = nav.push(rootEl, { onBack, onTab(dir), onAlt(name), escIgnore, modal });   nav.remove(layer)
//   Focusable things are elements with class `nav` (buttons, cards, sliders). Arrow keys / WASD / d-pad / left stick move focus
//   spatially, Enter / Space / gamepad A click the focused element, Esc / Backspace / gamepad B call layer.onBack,
//   Tab / Q / E / PageUp / PageDown / bumpers call layer.onTab(+-1). Elements with `data-adjust` get a CustomEvent('adjust',
//   { detail: -1|1 }) on left/right instead of moving focus (sliders, steppers); call preventDefault() in it when handled.
//   Mouse hover focuses `.nav` elements. `nav.mode` is 'mouse' | 'key' | 'pad' | 'touch' and is mirrored in <html data-input>.
import { audio } from '../../core/audio.js';

export const sfx = (name, opts) => { try { audio.sfx(name, opts); } catch (e) { /* audio is optional */ } };

const DIRS = { left: [-1, 0], right: [1, 0], up: [0, -1], down: [0, 1] };
const KEYMAP = {
  ArrowLeft: 'left', KeyA: 'left', ArrowRight: 'right', KeyD: 'right', ArrowUp: 'up', KeyW: 'up', ArrowDown: 'down', KeyS: 'down',
};

class Nav {
  constructor() {
    this.layers = [];
    this.mode = 'mouse';
    this.pad = { held: {}, next: {}, armed: false, connected: false };
    this._started = false;
  }

  start() {
    if (this._started) return; this._started = true;
    window.addEventListener('keydown', (e) => this._key(e), true);
    window.addEventListener('keyup', (e) => { if (this.top && (e.code === 'Space' || e.code === 'Enter') && !this._typing(e)) e.preventDefault(); }, true);
    window.addEventListener('pointermove', (e) => this._setMode(e.pointerType === 'touch' ? 'touch' : 'mouse'), true);
    window.addEventListener('pointerdown', (e) => this._setMode(e.pointerType === 'touch' ? 'touch' : 'mouse'), true);
    const tick = () => { requestAnimationFrame(tick); try { this._pollPad(); } catch (e) { /* ignore */ } };
    requestAnimationFrame(tick);
  }

  get top() { return this.layers[this.layers.length - 1] || null; }

  _setMode(m) {
    if (this.mode === m) return;
    this.mode = m; document.documentElement.dataset.input = m;
  }

  push(root, opts = {}) {
    this.start();
    const layer = { root, onBack: opts.onBack || null, onTab: opts.onTab || null, onAlt: opts.onAlt || null, escIgnore: !!opts.escIgnore, modal: !!opts.modal, last: null, armedAt: performance.now() };
    this.layers.push(layer);
    this._hover(layer);
    this.pad.armed = false;      // a held gamepad button from the previous screen must not trigger anything here
    return layer;
  }
  remove(layer) {
    const i = this.layers.indexOf(layer); if (i < 0) return;
    this.layers.splice(i, 1);
    this.pad.armed = false;
    const t = this.top;
    if (t && t.root.isConnected && !t.root.contains(document.activeElement)) this.focus(t.last && t.root.contains(t.last) ? t.last : this.defaultItem(t), { silent: true });
  }
  clear() { this.layers.length = 0; }

  _hover(layer) {
    layer.root.addEventListener('pointerover', (e) => {
      if (e.pointerType !== 'mouse' && e.pointerType !== 'pen') return;
      const el = e.target.closest?.('.nav'); if (!el || el.disabled || !layer.root.contains(el) || this.top !== layer) return;
      if (document.activeElement !== el) this.focus(el);
    });
    layer.root.addEventListener('click', (e) => {
      const el = e.target.closest?.('.nav'); if (!el || el.disabled) return;
      const s = el.dataset.sfx; if (s === 'none') return;
      sfx(s || 'ui_select');
    }, true);
  }

  items(layer = this.top) {
    if (!layer) return [];
    return [...layer.root.querySelectorAll('.nav')].filter(el => !el.disabled && el.getAttribute('aria-hidden') !== 'true' && !el.closest('[inert]') && el.getClientRects().length > 0);
  }
  defaultItem(layer = this.top) {
    const list = this.items(layer);
    return list.find(el => el.dataset.default !== undefined) || list.find(el => el.matches('.selected, [aria-pressed="true"], [aria-checked="true"]') && !el.dataset.noDefault) || list[0] || null;
  }

  focus(el, { silent = false } = {}) {
    if (!el) return;
    try { el.focus({ preventScroll: true }); } catch (e) { el.focus(); }
    try { el.scrollIntoView({ block: 'nearest', inline: 'nearest' }); } catch (e) { /* ignore */ }
    const t = this.top; if (t && t.root.contains(el)) t.last = el;
    if (!silent) sfx('ui_move');
  }
  focusDefault(layer = this.top, silent = true) { const el = this.defaultItem(layer); if (el) this.focus(el, { silent }); return el; }

  current(layer = this.top) {
    const a = document.activeElement;
    return layer && a && a !== document.body && layer.root.contains(a) && a.classList.contains('nav') ? a : null;
  }

  move(dir) {
    const layer = this.top; if (!layer) return false;
    const cur = this.current(layer);
    if (!cur) { this.focusDefault(layer, false); return true; }
    if ((dir === 'left' || dir === 'right') && cur.hasAttribute('data-adjust')) {
      const ev = new CustomEvent('adjust', { detail: dir === 'left' ? -1 : 1, cancelable: true, bubbles: false });
      cur.dispatchEvent(ev);
      if (ev.defaultPrevented) return true;
    }
    const [dx, dy] = DIRS[dir];
    const r = cur.getBoundingClientRect(), cx = r.left + r.width / 2, cy = r.top + r.height / 2;
    let best = null, bestScore = Infinity;
    for (const c of this.items(layer)) {
      if (c === cur) continue;
      const q = c.getBoundingClientRect(), qx = q.left + q.width / 2, qy = q.top + q.height / 2;
      const px = (qx - cx) * dx, py = (qy - cy) * dy;
      const primary = dx ? px : py; if (primary < 3) continue;
      const secondary = Math.abs(dx ? qy - cy : qx - cx);
      const overlap = dx ? (q.top < r.bottom - 2 && q.bottom > r.top + 2) : (q.left < r.right - 2 && q.right > r.left + 2);
      const score = primary + secondary * (overlap ? 0.6 : 3.2);
      if (score < bestScore) { bestScore = score; best = c; }
    }
    if (!best && dy) {   // wrap vertically
      for (const c of this.items(layer)) {
        if (c === cur) continue;
        const q = c.getBoundingClientRect(), qx = q.left + q.width / 2, qy = q.top + q.height / 2;
        const score = (dy > 0 ? qy : -qy) + Math.abs(qx - cx) * 2;
        if (score < bestScore) { bestScore = score; best = c; }
      }
    }
    if (best) this.focus(best);
    else if (dx) { /* edge */ }
    return true;
  }

  activate() {
    const layer = this.top; if (!layer) return;
    const el = this.current(layer) || this.defaultItem(layer);
    if (el) el.click();
  }
  back() {
    const layer = this.top; if (!layer || !layer.onBack) return false;
    sfx('ui_back');
    layer.onBack();
    return true;
  }
  tab(dir) { const l = this.top; if (l?.onTab) { l.onTab(dir); return true; } return false; }

  _typing(e) { return e.target && /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName); }

  _key(e) {
    const layer = this.top; if (!layer || this._typing(e)) return;
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    const code = e.code;
    this._setMode('key');
    const dir = KEYMAP[code];
    if (dir) { e.preventDefault(); e.stopPropagation(); this.move(dir); return; }
    if (code === 'Enter' || code === 'Space' || code === 'NumpadEnter') {
      e.preventDefault(); e.stopPropagation();
      if (!e.repeat) this.activate();
      return;
    }
    if (code === 'Escape' || code === 'Backspace') {
      if (layer.escIgnore && code === 'Escape') return;   // the pause screen's Esc is handled by the game loop
      e.preventDefault(); e.stopPropagation(); if (!e.repeat) this.back(); return;   // stopPropagation: the game's own Esc/pause handler must not also see it
    }
    if (code === 'Tab') { e.preventDefault(); if (!e.repeat) this.tab(e.shiftKey ? -1 : 1) || this.move(e.shiftKey ? 'up' : 'down'); return; }
    if (code === 'KeyQ' || code === 'PageUp') { e.preventDefault(); if (!e.repeat) this.tab(-1); return; }
    if (code === 'KeyE' || code === 'PageDown') { e.preventDefault(); if (!e.repeat) this.tab(1); return; }
    if (code === 'KeyX' || code === 'KeyY') { if (!e.repeat) layer.onAlt?.(code === 'KeyX' ? 'x' : 'y'); }
  }

  // ---- gamepad
  _pollPad() {
    const layer = this.top;
    const pads = navigator.getGamepads ? navigator.getGamepads() : [];
    let p = null; for (const q of pads) if (q && q.connected) { p = q; break; }
    this.pad.connected = !!p;
    if (!p || !layer) return;
    const b = (i) => !!(p.buttons[i] && p.buttons[i].pressed);
    const ax = p.axes[0] || 0, ay = p.axes[1] || 0;
    const now = {
      left: b(14) || ax < -0.6, right: b(15) || ax > 0.6, up: b(12) || ay < -0.6, down: b(13) || ay > 0.6,
      a: b(0), b: b(1), x: b(2), y: b(3), lb: b(4), rb: b(5), start: b(9),
    };
    const any = Object.values(now).some(Boolean);
    if (!this.pad.armed) { if (!any) this.pad.armed = true; this.pad.held = now; return; }
    if (any) this._setMode('pad');
    const t = performance.now(), held = this.pad.held;
    for (const d of ['left', 'right', 'up', 'down']) {
      if (now[d]) {
        if (!held[d]) { this.move(d); this.pad.next[d] = t + 380; }
        else if (t >= this.pad.next[d]) { this.move(d); this.pad.next[d] = t + 120; }
      }
    }
    const edge = (k) => now[k] && !held[k];
    if (edge('a')) this.activate();
    if (edge('b')) this.back();
    if (edge('x')) layer.onAlt?.('x');
    if (edge('y')) layer.onAlt?.('y');
    if (edge('lb')) this.tab(-1);
    if (edge('rb')) this.tab(1);
    if (edge('start')) layer.onAlt?.('start');
    this.pad.held = now;
  }
}

export const nav = new Nav();
