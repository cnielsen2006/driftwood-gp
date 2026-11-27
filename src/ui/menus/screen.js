// Screen scaffolding shared by every menu screen.
//
//   defineScreen(game, 'name', (game, data, ctx) => ({ el, onBack?, onTab?, onAlt?, backdrop?, music?, escIgnore?, dispose? }))
//     ctx.on(eventName, fn)   subscribe to the global bus for the lifetime of the screen
//     ctx.remember(el)        (internal) focus memory: elements with data-key are re-focused when the screen is shown again
//   header({ title, back, coins }) / hints([...]) / coinPill(ctx) / stagger(root)
import { events } from '../../core/events.js';
import { save } from '../../core/save.js';
import { audio } from '../../core/audio.js';
import { nav } from './nav.js';
import { h, ICON, fmtCoins, sfx } from './ui.js';

const memory = new Map();

export function stagger(root) {
  let i = 0;
  root.querySelectorAll('.pop').forEach(el => { el.style.setProperty('--i', i++); });
}

export function coinPill(ctx) {
  const n = h('b', null, fmtCoins(save.coins));
  const el = h('div', { class: 'coin-pill', title: 'Your coins' }, h('span', { class: 'coin-i' }), n);
  let shown = save.coins;
  ctx?.on('coins', ({ total }) => {
    shown = total; n.textContent = fmtCoins(total);
    el.classList.remove('bump'); void el.offsetWidth; el.classList.add('bump');
  });
  ctx?.on('save', ({ what }) => { if (what === 'reset') { n.textContent = fmtCoins(save.coins); } });
  return el;
}

/** Header row: back button (left), ribbon title, coin pill (right). */
export function header(ctx, game, { title, subtitle, back, coins = true, backLabel = 'Back' }) {
  const kids = [];
  if (back) kids.push(h('button', { class: 'mbtn nav sea back pop', 'data-key': 'back', 'data-sfx': 'ui_back', onclick: () => back() }, h('span', { class: 'arr', html: ICON.arrowL }), h('span', null, backLabel)));
  else kids.push(h('span', { class: 'head-spacer' }));
  kids.push(h('div', { class: 'ribbon-wrap pop' }, h('h1', { class: 'ribbon' }, title), subtitle ? h('div', { class: 'ribbon-sub' }, subtitle) : null));
  kids.push(coins ? coinPill(ctx) : h('span', { class: 'head-spacer' }));
  return h('header', { class: 'mhead' }, kids);
}

const KEYS = {
  move: ['<kbd>&uarr;</kbd><kbd>&darr;</kbd><kbd>&larr;</kbd><kbd>&rarr;</kbd>', '<kbd class="pad">D-pad</kbd>'],
  select: ['<kbd class="wide">Enter</kbd>', '<kbd class="pad a">A</kbd>'],
  back: ['<kbd class="wide">Esc</kbd>', '<kbd class="pad b">B</kbd>'],
  tab: ['<kbd>Q</kbd><kbd>E</kbd>', '<kbd class="pad">LB</kbd><kbd class="pad">RB</kbd>'],
  adjust: ['<kbd>&larr;</kbd><kbd>&rarr;</kbd>', '<kbd class="pad">&larr;&rarr;</kbd>'],
};
/** hints('move','select','back','tab') -> footer element (hidden on touch). */
export function hints(...names) {
  const parts = {
    move: 'Move', select: 'Select', back: 'Back', tab: 'Switch tab', adjust: 'Adjust',
  };
  const el = h('footer', { class: 'hints' });
  for (const n of names) {
    const [k, p] = KEYS[n];
    el.append(h('span', { class: 'hint' }, h('span', { class: 'hint-key', html: k }), h('span', { class: 'hint-pad', html: p }), h('em', null, parts[n])));
  }
  return el;
}

export function defineScreen(game, name, build, { music = 'menu' } = {}) {
  let inst = null, layer = null, unsubs = [], root = null;
  game.registerScreen(name, {
    show(g, data) {
      unsubs = [];
      const ctx = { on: (ev, fn) => { unsubs.push(events.on(ev, fn)); } };
      inst = build(g, data, ctx);
      root = inst.el; root.classList.add('menu', 'screen-' + name);
      g.ui.appendChild(root);
      stagger(root);
      layer = nav.push(root, { onBack: inst.onBack, onTab: inst.onTab, onAlt: inst.onAlt, escIgnore: inst.escIgnore });
      root.addEventListener('focusin', (e) => { const k = e.target?.dataset?.key; if (k) memory.set(name, k); });
      // focus: remembered element, else the declared default
      const want = memory.get(name);
      let el = want && root.querySelector(`[data-key="${CSS.escape(want)}"]`);
      if (!el || el.disabled || !el.getClientRects().length) el = null;
      if (el) nav.focus(el, { silent: true }); else nav.focusDefault(layer, true);
      inst.onShow?.();
      if (inst.backdrop !== false) g.setMenuBackdrop?.(inst.backdrop || {});
      if (inst.music !== false) { try { audio.playMusic(inst.music || music); } catch (e) { /* ignore */ } }
    },
    hide(g) {
      if (!inst) return;
      nav.remove(layer); layer = null;
      unsubs.forEach(u => u()); unsubs = [];
      try { inst.dispose?.(); } catch (e) { console.error(e); }
      root.remove(); inst = null; root = null;
    },
    get instance() { return inst; },
    get el() { return root; },
  });
}

export const forgetFocus = (name) => { if (name) memory.delete(name); else memory.clear(); };
export { sfx };
