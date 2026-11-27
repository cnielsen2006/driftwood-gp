// Settings screen (also reused inside the pause menu) and the pause screen.
import { save, DEFAULT_SETTINGS } from '../../core/save.js';
import { defineScreen, header, hints } from './screen.js';
import { nav } from './nav.js';
import { h, ICON, slider, confirmModal, toast, sfx } from './ui.js';

const CONTROLS = {
  Keyboard: [
    ['Steer', '<kbd>&larr;</kbd><kbd>&rarr;</kbd> or <kbd>A</kbd><kbd>D</kbd>'], ['Accelerate', '<kbd>&uarr;</kbd> or <kbd>W</kbd>'], ['Brake / reverse', '<kbd>&darr;</kbd> or <kbd>S</kbd>'],
    ['Drift (hold, release for turbo)', '<kbd class="wide">Space</kbd> or <kbd class="wide">Shift</kbd>'], ['Use item', '<kbd>E</kbd> <kbd class="wide">Ctrl</kbd> <kbd class="wide">Enter</kbd>'],
    ['Driver ability', '<kbd>Q</kbd>'], ['Look back', '<kbd>C</kbd>'], ['Reset kart', '<kbd>R</kbd>'], ['Pause', '<kbd class="wide">Esc</kbd> or <kbd>P</kbd>'],
  ],
  Gamepad: [
    ['Steer', '<kbd class="pad">Left stick</kbd>'], ['Accelerate', '<kbd class="pad a">A</kbd> or <kbd class="pad">RT</kbd>'], ['Brake / reverse', '<kbd class="pad b">B</kbd> or <kbd class="pad">LT</kbd>'],
    ['Drift', '<kbd class="pad">RB</kbd> or <kbd class="pad x">X</kbd>'], ['Use item', '<kbd class="pad y">Y</kbd> or <kbd class="pad">LB</kbd>'], ['Driver ability', '<kbd class="pad">L3</kbd>'],
    ['Look back', '<kbd class="pad">R3</kbd>'], ['Pause', '<kbd class="pad">Start</kbd>'], ['Menus', '<kbd class="pad">D-pad</kbd> move &middot; <kbd class="pad a">A</kbd> select &middot; <kbd class="pad b">B</kbd> back'],
  ],
  Touch: [
    ['Steer', 'Left / right arrows, bottom left'], ['Accelerate', 'Automatic'], ['Brake', 'Brake button'], ['Drift', 'Drift button (hold, release for turbo)'],
    ['Use item', 'Item button'], ['Driver ability', 'Ability button'], ['Pause', 'Pause button, top centre'],
  ],
};

export function buildSettingsPanel(game, { compact = false } = {}) {
  const root = h('div', { class: 'settings' + (compact ? ' compact' : '') });
  let controlsTab = 'Keyboard';
  const apply = () => game.applySettings?.();

  const pills = (items, current, onPick, key) => h('div', { class: 'pills' }, items.map(([val, label]) => {
    const b = h('button', { class: 'pill nav' + (val === current ? ' selected' : ''), 'aria-pressed': String(val === current), 'data-key': `${key}-${val}`, onclick: () => { onPick(val); render(); } }, label);
    return b;
  }));

  function render() {
    const focusKey = document.activeElement?.dataset?.key;
    const st = save.settings;
    root.replaceChildren();
    const audioCard = h('section', { class: 'panel set-card' },
      h('h3', null, 'Sound'),
      ...[['master', 'Master'], ['music', 'Music'], ['sfx', 'Effects']].map(([k, label]) =>
        h('div', { class: 'set-row' }, h('label', null, label), (() => { const s = slider({ value: st[k], label, onInput: (v) => { save.setSetting(k, v); apply(); } }); s.dataset.key = 'vol-' + k; return s; })())));
    const gfx = h('section', { class: 'panel set-card' },
      h('h3', null, 'Graphics'),
      h('div', { class: 'set-row' }, h('label', null, 'Quality'), pills([['auto', 'Auto'], ['high', 'High'], ['medium', 'Medium'], ['low', 'Low']], st.quality, (v) => { save.setSetting('quality', v); apply(); }, 'quality')),
      h('div', { class: 'set-row' }, h('label', null, 'Shadows'), pills([[true, 'On'], [false, 'Off']], st.shadows, (v) => { save.setSetting('shadows', v); apply(); }, 'shadows')),
      h('div', { class: 'set-row' }, h('label', null, 'Resolution'), pills([[0.5, '50%'], [0.75, '75%'], [1, '100%']], st.resScale, (v) => { save.setSetting('resScale', v); apply(); }, 'res')),
      h('p', { class: 'set-note' }, st.quality === 'auto' ? `Auto lowers the graphics if the frame rate drops (now: ${game.qualityState?.().name || 'High'}). Shadows and resolution below are upper limits.` : 'Lower the quality, resolution or shadows if the game runs slowly.'));
    const reset = h('button', { class: 'mbtn nav coral sm', 'data-key': 'reset', 'data-sfx': 'none', onclick: async () => {
      sfx('ui_select');
      const ok = await confirmModal({ title: 'Reset all progress?', text: 'This deletes your coins, karts, drivers, upgrades, trophies, records and ghosts. It cannot be undone.', yes: 'Reset everything', no: 'Keep my save', danger: true });
      if (ok) { save.reset(); apply(); sfx('ui_error'); toast('Save reset'); render(); nav.focusDefault(nav.top, true); }
    } }, 'Reset save…');
    const left = h('div', { class: 'set-col' }, audioCard, gfx, h('div', { class: 'set-reset' }, reset));
    const tabs = h('div', { class: 'tabs' }, Object.keys(CONTROLS).map(name => h('button', { class: 'tab nav' + (name === controlsTab ? ' selected' : ''), 'data-key': 'ctl-' + name, 'aria-pressed': String(name === controlsTab), onclick: () => { controlsTab = name; render(); } }, name)));
    const rows = CONTROLS[controlsTab].map(([a, k]) => h('div', { class: 'ctl-row' }, h('span', null, a), h('div', { html: k })));
    const right = h('section', { class: 'panel set-card controls' }, h('h3', null, 'Controls'), tabs, h('div', { class: 'ctl-list' }, rows));
    root.append(left, right);
    if (focusKey) { const el = root.querySelector(`[data-key="${CSS.escape(focusKey)}"]`); if (el) nav.focus(el, { silent: true }); }
  }
  render();
  root.cycleTab = (d) => {
    const names = Object.keys(CONTROLS); controlsTab = names[(names.indexOf(controlsTab) + d + names.length) % names.length]; render();
    const t = root.querySelector('.tab.selected'); if (t) nav.focus(t, { silent: true });
  };
  return root;
}

export function registerSettings(game) {
  defineScreen(game, 'settings', (g, data, ctx) => {
    const from = data?.from || 'title';
    const back = () => g.showScreen(from === 'mode' ? 'mode' : 'title');
    const panel = buildSettingsPanel(g);
    const el = h('div', null, header(ctx, g, { title: 'Settings', back }), panel, hints('move', 'adjust', 'select', 'back'));
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: back, onTab: (d) => panel.cycleTab(d) };
  });

  // ---- pause (managed by Game.pause()/resume(); Esc is handled by the game loop)
  let inst = null;
  game.registerScreen('paused', {
    show(g) {
      const state = { view: 'main' };
      const el = h('div', { class: 'modal pause' });
      g.ui.appendChild(el);
      const meta = g.raceMeta || {};
      const main = () => {
        state.view = 'main';
        const resume = h('button', { class: 'mbtn nav leaf lg', 'data-default': '', onclick: () => g.resume() }, 'Resume');
        const restart = h('button', { class: 'mbtn nav sun lg', onclick: () => g.restartRace() }, 'Restart race');
        const settings = h('button', { class: 'mbtn nav sea lg', onclick: () => sub() }, 'Settings');
        const quit = h('button', { class: 'mbtn nav coral lg', 'data-sfx': 'none', onclick: async () => {
          sfx('ui_select');
          const cup = meta.kind === 'cup';
          const ok = await confirmModal({
            title: cup ? 'Quit the championship?' : 'Quit this race?',
            text: cup ? 'You will forfeit this cup: standings, progress and rewards are lost.' : (meta.kind === 'tt' ? 'Your run will not be saved.' : 'Coins collected in this race will be lost.'),
            yes: cup ? 'Forfeit cup' : 'Quit race', no: 'Keep racing', danger: true });
          if (ok) { if (cup) g.meta.quitCup(); g.endRace(cup ? 'mode' : (meta.kind === 'tt' ? 'tracks' : 'mode'), meta.kind === 'tt' ? { mode: 'tt' } : meta.kind === 'quick' ? { mode: 'quick' } : undefined); }
        } }, meta.kind === 'cup' ? 'Forfeit cup' : 'Quit');
        el.replaceChildren(h('div', { class: 'modal-card panel pause-card' }, h('h2', null, 'Paused'),
          h('div', { class: 'pause-sub' }, meta.kind === 'cup' ? `${g.meta.cup?.def.name || 'Championship'} • race ${(g.meta.cup?.index ?? 0) + 1} / ${g.meta.cup?.raceCount ?? 3}` : meta.kind === 'tt' ? 'Time Trial' : 'Quick Race'),
          h('div', { class: 'pause-btns' }, resume, restart, settings, quit)));
        el.querySelectorAll('.mbtn').forEach((b, i) => { b.classList.add('pop'); b.style.setProperty('--i', i); });
        nav.focusDefault(layer, true);
      };
      const sub = () => {
        state.view = 'settings';
        const panel = buildSettingsPanel(g, { compact: true });
        const back = h('button', { class: 'mbtn nav sea', 'data-default': '', 'data-sfx': 'ui_back', onclick: () => main() }, 'Back');
        el.replaceChildren(h('div', { class: 'modal-card panel pause-card wide' }, h('h2', null, 'Settings'), panel, h('div', { class: 'pause-foot' }, back)));
        nav.focusDefault(layer, true);
      };
      const layer = nav.push(el, { onBack: () => (state.view === 'settings' ? main() : g.resume()), onAlt: (n) => { if (n === 'start') g.resume(); } });
      main();
      inst = { el, layer };
    },
    hide() { if (!inst) return; nav.remove(inst.layer); inst.el.remove(); inst = null; },
  });
}
