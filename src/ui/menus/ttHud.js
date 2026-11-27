// Time-trial overlay (record, best lap, live lap time, live gap to the ghost, lap-split flashes). Lives in #ui next to the HUD.
import { events } from '../../core/events.js';
import { h, fmtTime, fmtDelta, ICON, sfx } from './ui.js';

export class TimeTrialHud {
  constructor(game, race, { ghost = null, records = {}, ghostData = null } = {}) {
    this.race = race; this.ghost = ghost; this.rec = records || {}; this.acc = 0;
    document.body.classList.add('mode-timetrial');
    const rec = records?.laps === race.laps ? records.time : null;
    this.el = h('div', { class: 'tt-hud' },
      h('div', { class: 'tt-title' }, 'TIME TRIAL', ghost ? h('span', { class: 'tt-ghost', html: ICON.ghost, title: 'Racing your best ghost' }) : null),
      h('div', { class: 'tt-row' }, h('span', null, 'RECORD'), h('b', { class: 'tt-rec' }, rec != null ? fmtTime(rec) : '--:--.--')),
      h('div', { class: 'tt-row' }, h('span', null, 'BEST LAP'), h('b', { class: 'tt-best' }, fmtTime(records?.bestLap))),
      h('div', { class: 'tt-row now' }, h('span', null, 'THIS LAP'), h('b', { class: 'tt-lap' }, '0:00.00')),
      h('div', { class: 'tt-row gap' }, h('span', null, ghost ? 'VS GHOST' : 'GHOST'), h('b', { class: 'tt-gap' }, ghost ? '0.00' : 'none yet')));
    this.flash = h('div', { class: 'tt-flash' });
    game.ui.append(this.el, this.flash);
    this.q = (s) => this.el.querySelector(s);
    this.unsubRes = events.on('results', (d) => { if (d.race === race) { clearTimeout(this._t); this.flash.classList.remove('show'); } });
    this.unsub = events.on('lap', (d) => {
      if (d.race !== race || !d.racer.isPlayer) return;
      const best = this.rec.bestLap, t = d.lapTime;
      const better = best == null || t < best;
      let txt = fmtTime(t);
      if (best != null) txt += `  (${fmtDelta(t - best)})`;
      this.show(txt, better ? 'good' : 'bad', better && best != null ? 'BEST LAP!' : `LAP ${d.lap}`);
      if (better) sfx('item_ready', { volume: 0.6 });
    });
  }
  show(text, cls, title) {
    const f = this.flash; f.className = 'tt-flash'; void f.offsetWidth;
    f.innerHTML = `<small>${title}</small><b>${text}</b>`; f.classList.add('show', cls);
    clearTimeout(this._t); this._t = setTimeout(() => f.classList.remove('show'), 2600);
  }
  update() {
    const r = this.race, p = r.player; if (!p) return;
    const now = performance.now(); if (now - this.acc < 90) return; this.acc = now;
    const lap = p.finished ? 0 : (r.phase === 'countdown' ? 0 : r.time - p.lapStart);
    this.q('.tt-lap').textContent = fmtTime(lap);
    if (this.ghost && r.phase === 'racing' && !p.finished) {
      const gap = this.ghost.gapAt(p.dist, r.time), el = this.q('.tt-gap');
      el.textContent = fmtDelta(gap); el.className = 'tt-gap ' + (gap <= 0 ? 'ahead' : 'behind');
    }
  }
  dispose() {
    this.unsub?.(); this.unsubRes?.(); clearTimeout(this._t);
    document.body.classList.remove('mode-timetrial');
    this.el.remove(); this.flash.remove();
  }
}
