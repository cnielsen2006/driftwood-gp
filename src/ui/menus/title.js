// Title screen (logo, Play / Garage / Settings) and the mode-select screen.
import { save } from '../../core/save.js';
import { CUPS } from '../../data/cups.js';
import { TRACK_LIST } from '../../data/tracks/index.js';
import { defineScreen, header, hints, coinPill } from './screen.js';
import { h, ICON, fmtTime } from './ui.js';

const TILT = [-5, 3, -2, 5, -4, 2, -5, 4, -2];

export function buildLogo() {
  const word = 'DRIFTWOOD';
  const letters = [...word].map((ch, i) => h('span', { class: 'lg-l ' + (i < 5 ? 'a' : 'b'), style: { '--r': TILT[i] + 'deg', '--d': (i * 0.05).toFixed(2) + 's' } }, ch));
  return h('div', { class: 'logo pop', role: 'img', 'aria-label': 'Driftwood GP' },
    h('div', { class: 'logo-word' }, letters),
    h('div', { class: 'logo-line' },
      h('i', { class: 'logo-check' }), h('span', { class: 'logo-sub' }, 'GRAND PRIX'), h('b', { class: 'logo-gp' }, 'GP'), h('i', { class: 'logo-check' })),
    h('div', { class: 'logo-wave', html: `<svg viewBox="0 0 400 46" preserveAspectRatio="none"><path d="M0 26c28-18 54-18 82 0s54 18 82 0 54-18 82 0 54 18 82 0 54-18 72-6v26H0z" fill="#16b8d9" stroke="#10243a" stroke-width="5" stroke-linejoin="round"/><path d="M8 24c26-14 50-14 74 0s50 14 74 0 50-14 74 0 50 14 74 0 40-10 62-4" fill="none" stroke="#fff" stroke-width="5" stroke-linecap="round" stroke-dasharray="26 16"/></svg>` }));
}

export function registerTitle(game) {
  defineScreen(game, 'title', (g, data, ctx) => {
    const play = h('button', { class: 'mbtn nav sun xl pop', 'data-key': 'play', 'data-default': '', onclick: () => g.showScreen('mode') }, h('span', { class: 'btn-ico', html: ICON.play }), 'Play');
    const garage = h('button', { class: 'mbtn nav sea lg pop', 'data-key': 'garage', onclick: () => g.showScreen('garage') }, h('span', { class: 'btn-ico', html: ICON.garage }), 'Garage');
    const settings = h('button', { class: 'mbtn nav leaf lg pop', 'data-key': 'settings', onclick: () => g.showScreen('settings', { from: 'title' }) }, h('span', { class: 'btn-ico', html: ICON.gear }), 'Settings');
    const s = save.state.stats;
    const el = h('div', null,
      h('div', { class: 'title-top' }, h('span'), coinPill(ctx)),
      h('div', { class: 'title-main' },
        buildLogo(),
        h('nav', { class: 'title-btns' }, play, h('div', { class: 'title-row' }, garage, settings)),
        h('div', { class: 'title-stats pop' }, h('span', { html: ICON.trophy('gold') }), h('b', null, String(save.trophyCount())), ' trophies', h('i', null, '•'), h('b', null, String(s.races)), ' races', h('i', null, '•'), h('b', null, String(s.wins)), ' wins')),
      hints('move', 'select'));
    return { el, backdrop: { mode: 'diorama', x: 0.74, y: 0.52, zoom: 0.78, focus: 'kart', portrait: { x: 0.5, y: 0.8, zoom: 0.8 } }, onBack: null };
  });

  defineScreen(game, 'mode', (g, data, ctx) => {
    const trophies = save.trophyCount(), maxTrophies = CUPS.length * 3;
    const card = (key, cls, icon, title, blurb, foot, go) => h('button', { class: `card mode-card nav pop ${cls}`, 'data-key': key, onclick: go },
      h('div', { class: 'mode-ico', html: icon }), h('h2', null, title), h('p', null, blurb), h('div', { class: 'mode-foot' }, foot));
    const bestRaces = TRACK_LIST.map(t => save.records(t.id).tt.time).filter(Boolean).length;
    const cards = [
      card('cup', 'c-coral', ICON.trophy('gold'), 'Championship', 'Race a full cup against seven rivals and fight for the trophy.', h('span', null, h('b', null, `${trophies}`), ` / ${maxTrophies} trophies`), () => { g.meta.draft.mode = 'cup'; g.showScreen('cups'); }),
      card('quick', 'c-sea', ICON.flag, 'Quick Race', 'Pick any unlocked track, set the laps and difficulty, and go.', h('span', null, 'Any track • 1–5 laps'), () => { g.meta.draft.mode = 'quick'; g.showScreen('tracks', { mode: 'quick' }); }),
      card('tt', 'c-sun', ICON.stopwatch, 'Time Trial', 'Solo against the clock with three chilis. Beat your own ghost.', h('span', null, h('b', null, `${bestRaces}`), ` records set`), () => { g.meta.draft.mode = 'tt'; g.showScreen('tracks', { mode: 'tt' }); }),
    ];
    cards[0].dataset.default = '';
    const el = h('div', null, header(ctx, g, { title: 'Choose a mode', back: () => g.showScreen('title') }), h('div', { class: 'mode-grid' }, cards), hints('move', 'select', 'back'));
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: () => g.showScreen('title') };
  });
}
