// Track pick for Quick Race and Time Trial (same screen, `data.mode` = 'quick' | 'tt').
import { save } from '../../core/save.js';
import { cupById } from '../../data/cups.js';
import { DIFF_INFO } from './flow.js';
import { defineScreen, header, hints } from './screen.js';
import { trackThumb, trackTheme } from './thumbs.js';
import { h, ICON, fmtTime, toast, sfx } from './ui.js';

export function trackCard(info, { onPick, record } = {}) {
  const pal = trackTheme(info.theme);
  const state = !info.available ? 'soon' : info.locked ? 'locked' : 'ok';
  const card = h('button', { class: `card track-card nav pop ${state}`, 'data-key': 'track-' + info.id, 'data-track': info.id, 'data-sfx': 'none', 'aria-label': info.name },
    h('div', { class: 'thumb' }, h('img', { src: trackThumb(info.id), alt: '', draggable: 'false' }),
      state !== 'ok' ? h('div', { class: 'thumb-lock' }, h('span', { html: state === 'soon' ? ICON.flag : ICON.lock }), h('b', null, state === 'soon' ? 'Coming soon' : 'Locked')) : null),
    h('div', { class: 'track-meta' }, h('h3', null, info.name), h('span', { class: 'chip', style: { '--chip': pal.accent } }, pal.name)),
    h('div', { class: 'track-rec' }, state === 'ok' ? (record != null ? [h('span', { html: ICON.stopwatch }), h('b', null, fmtTime(record))] : h('em', null, 'No record yet')) : (state === 'locked' ? h('em', null, 'Podium in ' + cupById(info.cup).name) : h('em', null, 'On its way'))));
  card.addEventListener('click', () => {
    if (state === 'ok') { sfx('ui_select'); onPick?.(info); }
    else { sfx('ui_error'); card.classList.remove('shake'); void card.offsetWidth; card.classList.add('shake'); toast(state === 'soon' ? `${info.name} is coming soon` : `Win a podium in the ${cupById(info.cup).name} to unlock`, 'warn'); }
  });
  return card;
}

export function registerTracks(game) {
  defineScreen(game, 'tracks', (g, data, ctx) => {
    const meta = g.meta, mode = data?.mode || meta.draft.mode || 'quick', tt = mode === 'tt';
    const draft = meta.draft; draft.mode = mode;
    const list = meta.selectableTracks();
    if (!draft.track || !list.find(t => t.id === draft.track && t.selectable)) draft.track = (list.find(t => t.selectable) || list[0])?.id;
    if (!draft.laps || draft.laps > 5) draft.laps = 3;
    const back = () => g.showScreen('mode');

    const grid = h('div', { class: 'track-grid' });
    const info = h('aside', { class: 'panel track-info pop' });
    const cards = new Map();
    const renderInfo = () => {
      const t = meta.trackInfo(draft.track); if (!t) { info.replaceChildren(h('p', null, 'No tracks available yet.')); return; }
      const rec = save.records(t.id), pal = trackTheme(t.theme);
      const laps = tt ? meta.trackLaps(t.id) : draft.laps;
      const raceBest = rec.race.times[laps], ttBest = rec.tt.laps === laps ? rec.tt.time : null;
      const ghost = save.ghost(t.id);
      info.replaceChildren(
        h('div', { class: 'ti-thumb' }, h('img', { src: trackThumb(t.id), alt: '' })),
        h('h2', null, t.name), h('span', { class: 'chip', style: { '--chip': pal.accent } }, pal.name),
        h('div', { class: 'ti-rows' },
          h('div', null, h('span', null, 'Best lap'), h('b', null, fmtTime(tt ? rec.tt.bestLap : rec.race.bestLap))),
          h('div', null, h('span', null, `Best ${laps}-lap race`), h('b', null, fmtTime(tt ? ttBest : raceBest))),
          tt ? h('div', null, h('span', null, 'Ghost'), h('b', { class: ghost ? 'yes' : '' }, ghost ? 'Saved' : 'None yet')) : null));
    };
    const markSelected = () => { for (const [id, el] of cards) { const on = id === draft.track; el.classList.toggle('selected', on); el.setAttribute('aria-pressed', String(on)); } };
    for (const t of list) {
      const c = trackCard(t, { record: tt ? save.records(t.id).tt.time : save.records(t.id).race.times[meta.trackLaps(t.id)], onPick: (inf) => { draft.track = inf.id; if (!tt) draft.laps = Math.min(5, draft.laps); markSelected(); renderInfo(); nextBtn.focus(); } });
      cards.set(t.id, c); grid.append(c);
    }
    if (cards.get(draft.track)) cards.get(draft.track).dataset.default = '';

    // options
    const opts = h('div', { class: 'opts' });
    let lapsEl = null, diffEl = null;
    if (!tt) {
      const val = h('b', { class: 'stepper-v' }, String(draft.laps));
      const setLaps = (d) => { const nv = Math.min(5, Math.max(1, draft.laps + d)); if (nv === draft.laps) return false; draft.laps = nv; val.textContent = String(nv); sfx('ui_move', { volume: 0.5, rate: 0.9 + nv * 0.08 }); renderInfo(); return true; };
      lapsEl = h('div', { class: 'stepper nav pop', tabindex: '0', 'data-adjust': '', 'data-key': 'laps', 'data-sfx': 'none', role: 'spinbutton' },
        h('span', { class: 'stepper-l' }, 'Laps'),
        h('button', { class: 'step-b', tabindex: '-1', 'aria-label': 'Fewer laps', html: ICON.arrowL, onclick: (e) => { e.stopPropagation(); setLaps(-1); } }), val,
        h('button', { class: 'step-b', tabindex: '-1', 'aria-label': 'More laps', html: ICON.arrowR, onclick: (e) => { e.stopPropagation(); setLaps(1); } }));
      lapsEl.addEventListener('adjust', (e) => { e.preventDefault(); setLaps(e.detail); });
      diffEl = h('div', { class: 'diff-pills pop' }, ['easy', 'normal', 'hard'].map(d => h('button', { class: `pill nav d-${DIFF_INFO[d].color}` + (d === draft.difficulty ? ' selected' : ''), 'data-key': 'diff-' + d, 'aria-pressed': String(d === draft.difficulty),
        onclick: () => { draft.difficulty = d; diffEl.querySelectorAll('.pill').forEach(p => { const on = p.dataset.key === 'diff-' + d; p.classList.toggle('selected', on); p.setAttribute('aria-pressed', String(on)); }); } }, DIFF_INFO[d].name)));
      opts.append(lapsEl, diffEl);
    }
    const nextBtn = h('button', { class: 'mbtn nav sun lg pop', 'data-key': 'next', onclick: () => {
      const t = meta.trackInfo(draft.track);
      if (!t || !t.selectable) { sfx('ui_error'); toast('Pick an available track first', 'warn'); return; }
      g.showScreen('select', { next: mode });
    } }, 'Choose racer', h('span', { class: 'arr', html: ICON.arrowR }));
    const side = h('div', { class: 'track-side' }, info, opts, nextBtn);
    const el = h('div', null, header(ctx, g, { title: tt ? 'Time Trial' : 'Quick Race', back }), h('div', { class: 'tracks-body' }, h('div', { class: 'track-scroll' }, grid), side), hints('move', 'select', 'back'));
    markSelected(); renderInfo();
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: back };
  });
}
