// In-race results panel (rendered into the HUD's results host): positions, times, points, coin count-up, records, next actions.
import { nav, sfx } from './nav.js';
import { portraits } from './portraits.js';
import { h, ICON, ORD, fmtTime, fmtCoins, fmtDelta, countUp } from './ui.js';

function actions(game, res) {
  const kind = res.meta?.kind || 'quick', meta = game.meta;
  const btn = (cls, label, fn, extra = {}) => h('button', { class: `mbtn nav ${cls} pop`, onclick: fn, ...extra }, label);
  if (kind === 'cup') {
    const cup = meta.cup;
    return [btn('sun lg', cup?.finished ? 'See final results' : 'Standings', () => game.endRace('cupStandings'), { 'data-default': '' })];
  }
  if (kind === 'tt') {
    return [
      btn('sun lg', 'Retry', () => game.restartRace(), { 'data-default': '' }),
      btn('sea', 'Tracks', () => game.endRace('tracks', { mode: 'tt' })),
      btn('coral', 'Menu', () => game.endRace('mode')),
    ];
  }
  return [
    btn('sun lg', 'Race again', () => game.restartRace(), { 'data-default': '' }),
    btn('sea', 'Tracks', () => game.endRace('tracks', { mode: 'quick' })),
    btn('coral', 'Menu', () => game.endRace('mode')),
  ];
}

export function renderResults(game, res, host) {
  const m = res.meta || { kind: 'quick' };
  const kind = m.kind, p = res.player;
  const tt = kind === 'tt';
  const timers = [];
  host.replaceChildren();

  let body;
  if (tt) {
    const rec = m.record || {};
    const laps = (p?.lapTimes || []).map((t, i) => h('div', { class: 'lap-row' + (t === m.bestLap ? ' best' : '') }, h('span', null, `Lap ${i + 1}`), h('b', null, fmtTime(t)), t === m.bestLap ? h('i', null, 'BEST') : null));
    body = h('div', { class: 'tt-res' },
      h('div', { class: 'tt-big' }, h('small', null, 'Total time'), h('b', null, fmtTime(p?.time)),
        rec.newTime ? h('span', { class: 'badge-new' }, rec.prevTime != null ? 'NEW RECORD!' : 'FIRST RECORD!') : null,
        rec.prevTime != null ? h('em', { class: rec.newTime ? 'good' : 'bad' }, `${fmtDelta(p.time - rec.prevTime)} vs best ${fmtTime(rec.prevTime)}`) : null),
      h('div', { class: 'lap-list' }, laps),
      h('div', { class: 'tt-notes' },
        rec.newLap ? h('span', { class: 'chip gold' }, 'New best lap!') : h('span', { class: 'chip' }, `Best lap ${fmtTime(Math.min(rec.prevLap ?? Infinity, m.bestLap ?? Infinity))}`),
        m.newGhost ? h('span', { class: 'chip good' }, h('span', { html: ICON.ghost }), 'Ghost saved') : null));
  } else {
    const rows = res.entries.map((e, i) => h('div', { class: 'rs-row pop' + (e.isPlayer ? ' me' : ''), style: { '--i': i } },
      h('span', { class: 'rk r' + e.position }, String(e.position)),
      h('img', { class: 'rs-img', src: portraits.driver(e.driverId), alt: '', draggable: 'false' }),
      h('span', { class: 'nm' }, e.name, e.isPlayer ? h('i', null, 'YOU') : null),
      h('span', { class: 'tm' }, e.finished ? fmtTime(e.time) : 'DNF'),
      h('span', { class: 'bl' }, fmtTime(e.bestLap)),
      h('b', { class: 'pt' }, e.points ? `+${e.points}` : '')));
    body = h('div', { class: 'rs-table' },
      h('div', { class: 'rs-head' }, h('span'), h('span'), h('span', null, 'Racer'), h('span', null, 'Time'), h('span', null, 'Best lap'), h('span', null, kind === 'cup' ? 'Points' : 'Pts')), rows);
  }

  // coins
  let coinsBox = null;
  if (p) {
    const n = h('b', { class: 'cn' }, '0');
    coinsBox = h('div', { class: 'rs-coins pop' }, h('span', { class: 'coin-i big' }),
      h('div', { class: 'cc' }, h('span', null, `${p.coinsCollected} collected`), m.coinBonus ? h('span', null, `+ ${m.coinBonus} finish bonus`) : null),
      h('div', { class: 'cn-wrap' }, '+', n));
    const c = countUp(v => { n.textContent = fmtCoins(v); }, m.coinsAwarded, { dur: 1100 });
    timers.push(() => c.skip());
  }

  const title = h('div', { class: 'rs-title' },
    h('span', { class: 'rs-pos', style: { '--c': p ? '' : '' } }, p ? ORD[p.position - 1] : ''),
    h('div', null, h('h2', null, res.trackName), h('small', null, `${tt ? 'Time Trial' : kind === 'cup' ? `Race ${(m.cup?.raceIndex ?? 0) + 1} of ${m.cup?.raceCount ?? ''}` : 'Quick Race'} • ${res.laps} ${res.laps === 1 ? 'lap' : 'laps'}`)));
  const btns = h('div', { class: 'rs-btns' }, actions(game, res));
  const card = h('div', { class: 'panel rs-card res-' + kind }, title, body, coinsBox, btns);
  host.append(card);
  card.querySelectorAll('.pop').forEach((el, i) => el.style.setProperty('--i', i));
  const layer = nav.push(host, { escIgnore: true });
  nav.focusDefault(layer, true);
  const release = () => { timers.forEach(t => t()); nav.remove(layer); };
  if (game.race) game.race.__resultsLayer = release;
  sfx(p && p.position <= 3 ? 'finish' : 'ui_move', { volume: 0.7 });
}
