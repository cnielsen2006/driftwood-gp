// Championship screens: cup select, difficulty, pre-race track intro, standings between races, final podium ceremony.
import { save } from '../../core/save.js';
import { CUPS, cupById } from '../../data/cups.js';
import { TRACK_LIST } from '../../data/tracks/index.js';
import { kartById } from '../../data/karts.js';
import { driverById } from '../../data/drivers.js';
import { DIFF_INFO } from './flow.js';
import { defineScreen, header, hints } from './screen.js';
import { trackThumb, trackTheme } from './thumbs.js';
import { portraits } from './portraits.js';
import { h, ICON, trophySVG, fmtTime, fmtCoins, ORD, countUp, confirmModal, toast, sfx } from './ui.js';

const TROPHY_NAME = { gold: 'Gold trophy', silver: 'Silver trophy', bronze: 'Bronze trophy' };

export function registerChampionship(game) {
  // ------------------------------------------------------------------ cup select
  defineScreen(game, 'cups', (g, data, ctx) => {
    const meta = g.meta, back = () => g.showScreen('mode');
    const cards = CUPS.map((cup, ci) => {
      const unlocked = save.cupUnlocked(cup.id), avail = meta.cupTracks(cup.id);
      const playable = unlocked && avail.length > 0;
      const reqCup = cup.unlock ? cupById(cup.unlock.cup) : null;
      const tracks = cup.tracks.map(id => {
        const t = TRACK_LIST.find(x => x.id === id);
        return h('div', { class: 'cup-track' + (t?.available ? '' : ' soon') }, h('img', { src: trackThumb(id), alt: '', draggable: 'false' }), h('span', null, t?.name || id));
      });
      const trophies = ['easy', 'normal', 'hard'].map(d => {
        const r = save.cupResult(cup.id, d);
        return h('div', { class: 'cup-trophy' + (r?.trophy ? ' got' : '') }, h('span', { html: trophySVG(r?.trophy) }), h('em', null, DIFF_INFO[d].name));
      });
      const c = h('button', { class: `card cup-card nav pop ${ci === 0 ? 'c-sun' : 'c-plum'}` + (playable ? '' : ' locked'), 'data-key': 'cup-' + cup.id, 'data-sfx': 'none' },
        h('div', { class: 'cup-head' }, h('h2', null, cup.name), h('span', { class: 'chip' }, `${avail.length || cup.tracks.length} races`)),
        h('div', { class: 'cup-tracks' }, tracks),
        h('div', { class: 'cup-trophies' }, h('span', { class: 'cup-tl' }, 'Trophies'), trophies),
        !playable ? h('div', { class: 'cup-lock' }, h('span', { html: unlocked ? ICON.flag : ICON.lock }), h('b', null, unlocked ? 'Coming soon' : 'Locked'), h('em', null, unlocked ? 'Tracks are on their way' : `Finish on the podium in the ${reqCup?.name || 'previous cup'}`)) : null);
      c.addEventListener('click', () => {
        if (!playable) { sfx('ui_error'); c.classList.remove('shake'); void c.offsetWidth; c.classList.add('shake'); toast(unlocked ? 'No tracks available yet' : `Win a podium in the ${reqCup?.name} to unlock`, 'warn'); return; }
        sfx('ui_select'); meta.draft.cupId = cup.id; meta.draft.mode = 'cup'; g.showScreen('difficulty');
      });
      return c;
    });
    cards[0].dataset.default = '';
    const el = h('div', null, header(ctx, g, { title: 'Championship', subtitle: 'Pick a cup', back }), h('div', { class: 'cup-grid' }, cards), hints('move', 'select', 'back'));
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: back };
  });

  // ------------------------------------------------------------------ difficulty
  defineScreen(game, 'difficulty', (g, data, ctx) => {
    const meta = g.meta, cup = cupById(meta.draft.cupId), back = () => g.showScreen('cups');
    const cards = ['easy', 'normal', 'hard'].map((d, i) => {
      const info = DIFF_INFO[d], r = save.cupResult(cup.id, d);
      const c = h('button', { class: `card diff-card nav pop c-${info.color}`, 'data-key': 'diff-' + d, onclick: () => { meta.draft.difficulty = d; g.showScreen('select', { next: 'cup' }); } },
        h('div', { class: 'diff-bars' }, [0, 1, 2].map(k => h('i', { class: k <= i ? 'on' : '' }))),
        h('h2', null, info.name), h('p', null, info.blurb),
        h('div', { class: 'diff-trophy' }, h('span', { html: trophySVG(r?.trophy) }), h('em', null, r ? (r.trophy ? TROPHY_NAME[r.trophy] : `Best: ${ORD[r.best - 1] || r.best}`) : 'Not played')));
      if (d === (meta.draft.difficulty || 'normal')) c.dataset.default = '';
      return c;
    });
    const el = h('div', null, header(ctx, g, { title: 'Difficulty', subtitle: cup.name, back }), h('div', { class: 'diff-grid' }, cards), hints('move', 'select', 'back'));
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: back };
  });

  // ------------------------------------------------------------------ pre-race intro card
  defineScreen(game, 'cupIntro', (g, data, ctx) => {
    const meta = g.meta, cup = meta.cup;
    if (!cup) { queueMicrotask(() => g.showScreen('mode')); return { el: h('div'), onBack: null }; }
    const tinfo = meta.trackInfo(cup.currentTrack) || { id: cup.currentTrack, name: cup.currentTrack, theme: 'beach' };
    const pal = trackTheme(tinfo.theme), laps = meta.trackLaps(tinfo.id);
    const leave = async () => {
      if (cup.racesDone > 0) {
        const ok = await confirmModal({ title: 'Quit the championship?', text: 'You will forfeit this cup: standings and rewards are lost.', yes: 'Forfeit cup', no: 'Keep going', danger: true });
        if (!ok) return;
      }
      meta.quitCup(); g.showScreen(cup.racesDone > 0 ? 'mode' : 'select', { next: 'cup' });
    };
    const rivals = cup.rivals.map(r => h('div', { class: 'rival', title: r.name }, h('img', { src: portraits.driver(r.driverId), alt: r.name, draggable: 'false' }), h('span', null, r.name)));
    const start = h('button', { class: 'mbtn nav sun xl pop', 'data-key': 'start', 'data-default': '', onclick: () => meta.startNextCupRace() }, h('span', { class: 'btn-ico', html: ICON.flag }), 'Start race');
    const best = save.records(tinfo.id).race.times[laps];
    const el = h('div', null, header(ctx, g, { title: cup.def.name, subtitle: DIFF_INFO[cup.difficulty].name, back: leave }),
      h('div', { class: 'intro-wrap' },
        h('section', { class: 'panel intro-card pop' },
          h('div', { class: 'intro-badge' }, `Race ${cup.index + 1} of ${cup.raceCount}`),
          h('div', { class: 'intro-thumb' }, h('img', { src: trackThumb(tinfo.id), alt: '' })),
          h('h2', null, tinfo.name),
          h('div', { class: 'intro-chips' }, h('span', { class: 'chip', style: { '--chip': pal.accent } }, pal.name), h('span', { class: 'chip' }, `${laps} laps`), h('span', { class: 'chip' }, '8 racers'), best ? h('span', { class: 'chip gold' }, `Best ${fmtTime(best)}`) : null),
          h('div', { class: 'intro-rivals' }, h('em', null, 'Your rivals'), h('div', null, rivals)),
          start)),
      hints('move', 'select', 'back'));
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: leave };
  });

  // ------------------------------------------------------------------ standings between races
  defineScreen(game, 'cupStandings', (g, data, ctx) => {
    const meta = g.meta, cup = meta.cup;
    if (!cup) { queueMicrotask(() => g.showScreen('mode')); return { el: h('div'), onBack: null }; }
    const rows = cup.standings(), done = cup.racesDone;
    const counters = [];
    const body = rows.map((r, i) => {
      const mv = r.prevRank - r.rank;
      const cell = h('b', { class: 'tot' }, String(r.points - r.last));
      counters.push({ cell, from: r.points - r.last, to: r.points });
      return h('div', { class: 'st-row pop' + (r.isPlayer ? ' me' : ''), style: { '--i': i } },
        h('span', { class: 'rk' }, String(r.rank)),
        h('span', { class: 'mv ' + (mv > 0 ? 'up' : mv < 0 ? 'down' : '') }, mv > 0 ? `▲${mv}` : mv < 0 ? `▼${-mv}` : '–'),
        h('img', { class: 'st-img', src: portraits.driver(r.driverId), alt: '', draggable: 'false' }),
        h('span', { class: 'nm' }, r.name, r.isPlayer ? h('i', null, 'YOU') : null),
        h('span', { class: 'gain' }, r.last ? `+${r.last}` : ''),
        cell);
    });
    const finished = cup.finished;
    const go = h('button', { class: 'mbtn nav sun xl pop', 'data-key': 'continue', 'data-default': '', onclick: () => g.showScreen(finished ? 'cupPodium' : 'cupIntro') }, finished ? 'Final results' : 'Next race', h('span', { class: 'arr', html: ICON.arrowR }));
    const el = h('div', null, header(ctx, g, { title: 'Standings', subtitle: `${cup.def.name} • after race ${done} of ${cup.raceCount}`, back: null }),
      h('div', { class: 'st-wrap' }, h('section', { class: 'panel st-card pop' }, h('div', { class: 'st-head' }, h('span'), h('span'), h('span'), h('span', null, 'Racer'), h('span', null, 'Race'), h('span', null, 'Points')), h('div', { class: 'st-body' }, body)), go),
      hints('select'));
    const timers = counters.map((c, i) => setTimeout(() => { countUp(v => { c.cell.textContent = String(v); }, c.to, { from: c.from, dur: 700, tick: false }); }, 450 + i * 60));
    sfx('ui_move', { volume: 0.4 });
    return { el, backdrop: { mode: 'diorama', hero: false }, onBack: null, music: 'results', dispose: () => timers.forEach(clearTimeout) };
  });

  // ------------------------------------------------------------------ final podium
  defineScreen(game, 'cupPodium', (g, data, ctx) => {
    const meta = g.meta, cup = meta.cup;
    if (!cup || !cup.final) { queueMicrotask(() => g.showScreen('mode')); return { el: h('div'), onBack: null }; }
    const f = cup.final, me = f.standings.find(s => s.isPlayer);
    const slot = h('div', { class: 'podium-slot' });
    const place = f.place, podium = place <= 3;
    const headline = place === 1 ? 'Champion!' : podium ? 'On the podium!' : 'Race complete';
    const coinsEl = h('b', { class: 'rw-n' }, '0');
    const total = cup.coins + (f.credited ? f.bonus : 0);
    const unlocked = f.unlocked.map(id => h('div', { class: 'unlock-banner pop' }, h('span', { html: ICON.star }), h('div', null, h('b', null, `${cupById(id).name} unlocked!`), h('em', null, 'New tracks are open in Championship, Quick Race and Time Trial.'))));
    const done = () => { meta.quitCup(); g.showScreen('mode'); };
    const list = f.standings.map((s) => h('div', { class: 'fin-row' + (s.isPlayer ? ' me' : '') }, h('span', { class: 'rk' }, String(s.rank)), h('span', { class: 'nm' }, s.name, s.isPlayer ? h('i', null, 'YOU') : null), h('b', null, `${s.points} pts`)));
    const go = h('button', { class: 'mbtn nav sun xl pop', 'data-key': 'done', 'data-default': '', onclick: done }, 'Continue', h('span', { class: 'arr', html: ICON.arrowR }));
    const el = h('div', null,
      h('div', { class: 'podium-wrap' },
        h('section', { class: 'panel podium-card pop' },
          h('div', { class: 'pod-cup' }, h('span', { class: 'pod-trophy', html: trophySVG(f.trophy) }), h('div', null, h('h1', null, headline), h('p', null, podium ? `You finished ${ORD[place - 1]} in the ${cup.def.name} • ${TROPHY_NAME[f.trophy]}` : `You finished ${ORD[place - 1]} in the ${cup.def.name}. Try again!`))),
          h('div', { class: 'fin-list' }, list),
          h('div', { class: 'rewards' }, h('div', { class: 'rw' }, h('span', null, 'Race coins'), h('b', null, fmtCoins(cup.coins))), h('div', { class: 'rw' }, h('span', null, 'Cup bonus'), h('b', null, '+' + fmtCoins(f.bonus))),
            h('div', { class: 'rw total' }, h('span', { class: 'coin-i' }), h('span', null, 'Total'), coinsEl)),
          unlocked, go),
        slot),
      hints('select'));
    const c = countUp(v => { coinsEl.textContent = '+' + fmtCoins(v); }, total, { dur: 1400 });
    sfx(podium ? 'finish' : 'ui_move');
    // podium of the top three
    g.setMenuBackdrop({ mode: 'podium', slot });
    g.backdrop.setPodium(f.standings.slice(0, 3).map((s, i) => ({ kartId: s.kartId, driverId: s.driverId, place: i + 1, isPlayer: s.isPlayer })));
    return { el, backdrop: false, onBack: null, music: 'results', dispose: () => c.skip() };
  });
}
