// Shared menu building blocks: DOM helper, icons, stat bars, count-up numbers, toasts and modal dialogs.
import { nav, sfx } from './nav.js';

export { sfx };
export const uiRoot = () => document.getElementById('ui');

/** h('button', { class: 'mbtn', onclick, 'data-x': 1, style: {...} }, 'text' | Node | [..]) */
export function h(tag, props, ...kids) {
  const el = document.createElement(tag);
  if (props) for (const [k, v] of Object.entries(props)) {
    if (v == null || v === false) continue;
    if (k === 'class') el.className = v;
    else if (k === 'html') el.innerHTML = v;
    else if (k === 'text') el.textContent = v;
    else if (k === 'style' && typeof v === 'object') for (const [sk, sv] of Object.entries(v)) { if (sk.startsWith('--')) el.style.setProperty(sk, sv); else el.style[sk] = sv; }
    else if (k.startsWith('on') && typeof v === 'function') el.addEventListener(k.slice(2), v);
    else el.setAttribute(k, v === true ? '' : v);
  }
  const add = (k) => { if (k == null || k === false) return; if (Array.isArray(k)) k.forEach(add); else el.append(k.nodeType ? k : document.createTextNode(String(k))); };
  kids.forEach(add);
  return el;
}

export const ORD = ['1st', '2nd', '3rd', '4th', '5th', '6th', '7th', '8th'];
export const fmtCoins = (n) => Math.floor(n).toLocaleString('en-US');
export const fmtTime = (t) => {
  if (t == null || !isFinite(t)) return '--:--.--';
  const m = Math.floor(t / 60), s = t - m * 60;
  return `${m}:${s < 10 ? '0' : ''}${s.toFixed(2)}`;
};
export const fmtDelta = (d) => `${d >= 0 ? '+' : '-'}${Math.abs(d).toFixed(2)}`;
export const cap = (s) => s.charAt(0).toUpperCase() + s.slice(1);

// ---------------------------------------------------------------- icons (inline SVG, ink-outlined)
const S = 'stroke="#10243a" stroke-width="4" stroke-linejoin="round" stroke-linecap="round"';
export const TROPHY_COLORS = { gold: ['#ffd60a', '#ffb703'], silver: ['#e4ebf2', '#aebccb'], bronze: ['#f0a066', '#c9763c'] };
export function trophySVG(kind) {
  const c = TROPHY_COLORS[kind];
  if (!c) return `<svg viewBox="0 0 64 64" class="ico trophy empty"><path d="M18 10h28v14c0 9-6 15-14 15s-14-6-14-15z" fill="none" stroke="#10243a" stroke-opacity=".35" stroke-width="3.5" stroke-dasharray="5 5"/><path d="M26 52h12M32 39v13" stroke="#10243a" stroke-opacity=".35" stroke-width="3.5" stroke-dasharray="5 5" fill="none"/></svg>`;
  return `<svg viewBox="0 0 64 64" class="ico trophy ${kind}"><path d="M18 14H8c0 10 4 16 11 17M46 14h10c0 10-4 16-11 17" fill="none" ${S} stroke-width="5"/><path d="M16 8h32v16c0 10-7 17-16 17S16 34 16 24z" fill="${c[0]}" ${S}/><path d="M22 14v10c0 5 3 9 7 11" fill="none" stroke="#fff" stroke-opacity=".7" stroke-width="3.5" stroke-linecap="round"/><path d="M28 41h8v8h-8z" fill="${c[1]}" ${S}/><path d="M20 56h24l-3-7H23z" fill="${c[1]}" ${S}/></svg>`;
}
export const ICON = {
  trophy: (k = 'gold') => trophySVG(k),
  flag: `<svg viewBox="0 0 64 64" class="ico"><path d="M14 8v50" ${S} stroke-width="5" fill="none"/><path d="M14 10c10-6 16 6 28 0v26c-12 6-18-6-28 0z" fill="#fff" ${S}/><path d="M14 10c5-3 9-1 12 0v9c-4-1-8-3-12 0zM26 19c5 1 9 3 14 0v9c-5 3-9 1-14 0zM14 28c4-3 8-1 12 0v8c-4-1-8-3-12 0z" fill="#10243a"/></svg>`,
  stopwatch: `<svg viewBox="0 0 64 64" class="ico"><circle cx="32" cy="36" r="21" fill="#fff7e0" ${S}/><path d="M26 6h12M32 6v9M49 17l5-5" ${S} fill="none"/><path d="M32 36V22M32 36l9 6" ${S} stroke-width="5" fill="none"/><circle cx="32" cy="36" r="3" fill="#ff5a4f"/></svg>`,
  lock: `<svg viewBox="0 0 64 64" class="ico"><path d="M20 28V20a12 12 0 0 1 24 0v8" fill="none" ${S} stroke-width="6"/><rect x="12" y="27" width="40" height="30" rx="8" fill="#ffd60a" ${S}/><circle cx="32" cy="40" r="4.5" fill="#10243a"/><path d="M32 42v8" ${S} stroke-width="5"/></svg>`,
  coin: `<svg viewBox="0 0 64 64" class="ico"><circle cx="32" cy="32" r="24" fill="#ffc72c" ${S}/><circle cx="32" cy="32" r="14" fill="none" stroke="#d98a00" stroke-width="4"/><path d="M24 20c3-3 8-4 12-2" stroke="#fff" stroke-opacity=".85" stroke-width="4" fill="none" stroke-linecap="round"/></svg>`,
  wrench: `<svg viewBox="0 0 64 64" class="ico"><path d="M44 8a14 14 0 0 0-13 19L10 48a6 6 0 0 0 8 8l21-21a14 14 0 0 0 19-13l-9 6-8-2-2-8z" fill="#c9d3de" ${S}/></svg>`,
  gear: `<svg viewBox="0 0 64 64" class="ico"><path d="M27 6h10l2 8 6 3 7-4 7 7-4 7 3 6 8 2v10l-8 2-3 6 4 7-7 7-7-4-6 3-2 8H27l-2-8-6-3-7 4-7-7 4-7-3-6-8-2V27l8-2 3-6-4-7 7-7 7 4 6-3z" transform="translate(-4 0) scale(.94)" fill="#c9d3de" ${S}/><circle cx="32" cy="32" r="9" fill="#fff7e0" ${S}/></svg>`,
  garage: `<svg viewBox="0 0 64 64" class="ico"><path d="M6 28 32 8l26 20v28H6z" fill="#ffe08a" ${S}/><rect x="16" y="32" width="32" height="24" rx="3" fill="#16b8d9" ${S}/><path d="M16 40h32M16 48h32" ${S} stroke-width="3" fill="none"/></svg>`,
  play: `<svg viewBox="0 0 64 64" class="ico"><path d="M18 8 54 32 18 56z" fill="#ffd60a" ${S}/></svg>`,
  check: `<svg viewBox="0 0 64 64" class="ico"><path d="M12 34l14 14 26-30" fill="none" ${S} stroke-width="9"/></svg>`,
  star: `<svg viewBox="0 0 64 64" class="ico"><path d="M32 6l8 18 20 2-15 13 5 20-18-11-18 11 5-20L4 26l20-2z" fill="#ffd60a" ${S}/></svg>`,
  arrowL: `<svg viewBox="0 0 64 64" class="ico"><path d="M40 10 18 32l22 22" fill="none" ${S} stroke-width="9"/></svg>`,
  arrowR: `<svg viewBox="0 0 64 64" class="ico"><path d="M24 10l22 22-22 22" fill="none" ${S} stroke-width="9"/></svg>`,
  ghost: `<svg viewBox="0 0 64 64" class="ico"><path d="M12 56V30a20 20 0 0 1 40 0v26l-7-6-6 6-7-6-7 6-6-6z" fill="#fff" fill-opacity=".9" ${S}/><circle cx="25" cy="30" r="3.5" fill="#10243a"/><circle cx="39" cy="30" r="3.5" fill="#10243a"/></svg>`,
  kart: `<svg viewBox="0 0 64 64" class="ico"><path d="M8 40c0-8 6-12 14-14l8-8h12l6 10c6 1 8 5 8 12z" fill="#ff7a1a" ${S}/><circle cx="19" cy="46" r="8" fill="#2b2b33" ${S}/><circle cx="47" cy="46" r="8" fill="#2b2b33" ${S}/><circle cx="19" cy="46" r="2.5" fill="#fff"/><circle cx="47" cy="46" r="2.5" fill="#fff"/></svg>`,
  person: `<svg viewBox="0 0 64 64" class="ico"><circle cx="32" cy="22" r="13" fill="#ffd9a8" ${S}/><path d="M10 58c0-14 10-20 22-20s22 6 22 20z" fill="#16b8d9" ${S}/><path d="M18 18c0-10 8-12 14-12s14 2 14 12c-6-4-22-4-28 0z" fill="#ff5a4f" ${S}/></svg>`,
};

export function coinIcon(cls = '') { return h('span', { class: 'coin-i ' + cls }); }

// ---------------------------------------------------------------- stat bars
/** Segmented bar. value/bonus on a 1..10 scale; bonus shows as the highlighted (upgrade) part on top of value. */
export function statBar(label, value, bonus = 0, opts = {}) {
  const el = h('div', { class: 'stat' + (opts.cls ? ' ' + opts.cls : '') },
    h('span', { class: 'stat-l' }, label),
    h('div', { class: 'stat-bar' }, h('i', { class: 'base' }), h('i', { class: 'up' })),
    h('b', { class: 'stat-v' }));
  const base = el.querySelector('.base'), up = el.querySelector('.up'), v = el.querySelector('.stat-v');
  el.set = (val, bon = 0) => {
    base.style.width = Math.min(100, val * 10) + '%';
    up.style.left = Math.min(100, val * 10) + '%'; up.style.width = Math.max(0, Math.min(100 - val * 10, bon * 10)) + '%';
    v.textContent = (val + bon).toFixed(bon % 1 || val % 1 ? 1 : 0);
    el.classList.toggle('has-up', bon > 0);
  };
  el.set(value, bonus);
  return el;
}

// ---------------------------------------------------------------- numbers
/** Animate a number up. Returns { done: Promise, skip() }. `set(v)` is called each frame with the current integer. */
export function countUp(set, to, { from = 0, dur = 900, tick = true } = {}) {
  let raf = 0, finish, lastTick = -1;
  const done = new Promise(r => { finish = r; });
  const t0 = performance.now();
  const frame = (t) => {
    const k = Math.min(1, (t - t0) / dur), e = 1 - Math.pow(1 - k, 3);
    const v = Math.round(from + (to - from) * e);
    set(v);
    if (tick && v !== lastTick && (v - from) % 3 === 0 && k < 1) { lastTick = v; sfx('coin', { volume: 0.25, rate: 0.9 + k * 0.5 }); }
    if (k < 1) raf = requestAnimationFrame(frame); else finish();
  };
  if (to === from || dur <= 0) { set(to); finish(); } else raf = requestAnimationFrame(frame);
  return { done, skip() { cancelAnimationFrame(raf); set(to); finish(); } };
}

// ---------------------------------------------------------------- toast + modal
export function toast(text, kind = '') {
  const el = h('div', { class: 'mtoast ' + kind }, text);
  uiRoot().appendChild(el);
  setTimeout(() => el.classList.add('out'), 1700);
  setTimeout(() => el.remove(), 2100);
  return el;
}

/** Promise<boolean> confirm dialog on its own nav layer. */
export function confirmModal({ title, text, yes = 'Yes', no = 'Cancel', danger = false, defaultYes = false, icon = '' }) {
  return new Promise((resolve) => {
    let layer = null, closed = false;
    const close = (v) => { if (closed) return; closed = true; nav.remove(layer); wrap.classList.add('out'); setTimeout(() => wrap.remove(), 180); resolve(v); };
    const yesB = h('button', { class: 'mbtn nav ' + (danger ? 'coral' : 'leaf'), onclick: () => close(true), 'data-sfx': danger ? 'ui_select' : 'ui_select' }, yes);
    const noB = h('button', { class: 'mbtn nav sea', onclick: () => close(false), 'data-sfx': 'ui_back' }, no);
    if (defaultYes) yesB.dataset.default = ''; else noB.dataset.default = '';
    const wrap = h('div', { class: 'modal' }, h('div', { class: 'modal-card panel' },
      icon ? h('div', { class: 'modal-ico', html: icon }) : null,
      h('h2', null, title), h('p', null, text), h('div', { class: 'modal-btns' }, noB, yesB)));
    uiRoot().appendChild(wrap);
    layer = nav.push(wrap, { onBack: () => close(false), modal: true });
    nav.focusDefault(layer, true);
    sfx('ui_move', { volume: 0.5 });
  });
}

/** A horizontal slider (div) usable with mouse drag, arrow keys and gamepad. onInput(value 0..1) */
export function slider({ value = 0.5, step = 0.05, onInput, label = '' }) {
  const el = h('div', { class: 'slider nav', tabindex: '0', role: 'slider', 'data-adjust': '', 'aria-label': label, 'data-sfx': 'none' },
    h('div', { class: 'slider-track' }, h('i', { class: 'slider-fill' }), h('b', { class: 'slider-knob' })), h('span', { class: 'slider-v' }));
  const fill = el.querySelector('.slider-fill'), knob = el.querySelector('.slider-knob'), txt = el.querySelector('.slider-v'), track = el.querySelector('.slider-track');
  let v = value;
  const paint = () => { fill.style.width = v * 100 + '%'; knob.style.left = v * 100 + '%'; txt.textContent = Math.round(v * 100); el.setAttribute('aria-valuenow', Math.round(v * 100)); };
  const set = (nv, fromUser = true) => { nv = Math.min(1, Math.max(0, Math.round(nv / step) * step)); if (nv === v) return; v = nv; paint(); if (fromUser) { onInput?.(v); sfx('ui_move', { volume: 0.4, rate: 0.8 + v * 0.6 }); } };
  el.addEventListener('adjust', (e) => { e.preventDefault(); set(v + e.detail * step); });
  const fromPointer = (e) => { const r = track.getBoundingClientRect(); set((e.clientX - r.left) / r.width); };
  el.addEventListener('pointerdown', (e) => { el.setPointerCapture(e.pointerId); el.focus(); fromPointer(e); el._drag = true; });
  el.addEventListener('pointermove', (e) => { if (el._drag) fromPointer(e); });
  const up = () => { el._drag = false; };
  el.addEventListener('pointerup', up); el.addEventListener('pointercancel', up);
  el.setValue = (nv) => { v = nv; paint(); };
  paint();
  return el;
}
