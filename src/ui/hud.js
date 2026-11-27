// In-race HUD (DOM). Created by Game for each race.
//   const hud = new HUD(rootEl, { onAgain, onMenu });  hud.attach(race);  hud.update(dt) each frame;  hud.dispose()
// Item slot rendering: hud.itemRenderer = (kart, el) => void  lets the items system draw real icons.
import { events } from '../core/events.js';
import { Minimap } from './minimap.js';
import { ItemHud } from './itemHud.js';

const ORD = ['1ST', '2ND', '3RD', '4TH', '5TH', '6TH', '7TH', '8TH'];
export const fmtTime = (t) => {
  if (t == null) return '--:--.--';
  const m = Math.floor(t / 60), s = t - m * 60;
  return `${m}:${s < 10 ? '0' : ''}${s.toFixed(2)}`;
};

export class HUD {
  constructor(root, handlers = {}) {
    this.root = root; this.handlers = handlers; this.race = null; this._unsubs = []; this._timers = [];
    this.itemRenderer = null;
    const el = this.el = document.createElement('div');
    el.className = 'hud';
    el.innerHTML = `
      <div class="hud-item sticker"><div class="hud-item-icon">?</div><div class="hud-item-label">ITEM</div></div>
      <div class="hud-coins sticker"><span class="coin-ico"></span><b class="hud-coin-n">0</b></div>
      <div class="hud-top sticker"><div class="hud-lap">LAP 1/3</div><div class="hud-time">0:00.00</div></div>
      <div class="hud-map"></div>
      <div class="hud-pos sticker"><span class="hud-pos-n">8TH</span><span class="hud-pos-of">/ 8</span></div>
      <div class="hud-speed sticker"><b class="hud-speed-n">0</b><span>km/h</span><i class="hud-speed-bar"><u></u></i></div>
      <div class="hud-count"></div>
      <div class="hud-wrong">WRONG WAY!</div>
      <div class="hud-toast"></div>
      <div class="hud-banner"></div>
      <div class="hud-fade"></div>
      <div class="hud-results"></div>`;
    root.appendChild(el);
    const q = (s) => el.querySelector(s);
    this.e = {
      itemIcon: q('.hud-item-icon'), coinN: q('.hud-coin-n'), lap: q('.hud-lap'), time: q('.hud-time'), map: q('.hud-map'),
      posN: q('.hud-pos-n'), posOf: q('.hud-pos-of'), speedN: q('.hud-speed-n'), speedBar: q('.hud-speed-bar u'), count: q('.hud-count'),
      wrong: q('.hud-wrong'), toast: q('.hud-toast'), banner: q('.hud-banner'), fade: q('.hud-fade'), results: q('.hud-results'), pos: q('.hud-pos'),
    };
    this._lastPos = 0; this._lastItem = null;
  }

  attach(race) {
    this.race = race;
    this.itemHud = new ItemHud(this, race);               // item slot / ability button / warnings / overlays (src/ui/itemHud.js)
    this.minimap = new Minimap(race.track, 160);
    this.e.map.appendChild(this.minimap.canvas);
    const mine = (d) => d.race === race;
    const on = (n, fn) => this._unsubs.push(events.on(n, (d) => { if (mine(d)) fn(d); }));
    on('countdown', (d) => this._count(String(d.n), 'cd-' + d.n));
    on('go', () => { this._count('GO!', 'cd-go'); this._later(900, () => { this.e.count.textContent = ''; this.e.count.className = 'hud-count'; }); });
    on('lap', (d) => {
      if (!d.racer.isPlayer) return;
      if (d.racer.lapsDone < race.laps) this._toast(d.final ? 'FINAL LAP!' : `LAP ${d.racer.lapsDone + 1}`, d.final ? 'gold' : '');
    });
    on('finish', (d) => { if (d.racer.isPlayer) this._banner(d.position); });
    on('wrongway', (d) => { if (d.racer.isPlayer) this.e.wrong.classList.toggle('on', d.on); });
    on('coin', (d) => { this.e.coinN.textContent = String(d.total); this.e.coinN.parentElement.classList.remove('pop'); void this.e.coinN.offsetWidth; this.e.coinN.parentElement.classList.add('pop'); });
    on('miniturbo', (d) => { if (d.kart.isPlayer) this._toast(['', 'MINI-TURBO', 'SUPER TURBO', 'ULTRA TURBO!'][d.tier] || 'TURBO', 'tier' + d.tier); });
    on('startboost', (d) => { if (d.kart.isPlayer) this._toast(d.perfect ? 'ROCKET START!' : 'GOOD START', 'gold'); });
    on('boostpad', (d) => { if (d.kart.isPlayer) this._toast('BOOST!', ''); });
    on('respawn', (d) => {
      if (!d.kart.isPlayer) return;
      this.e.fade.classList.add('on'); this._later(420, () => this.e.fade.classList.remove('on'));
    });
    on('results', (d) => this._results(d.results));
    this.update(0);
  }

  _later(ms, fn) { const t = setTimeout(fn, ms); this._timers.push(t); }
  _count(text, cls) { const c = this.e.count; c.className = 'hud-count'; void c.offsetWidth; c.textContent = text; c.classList.add('show', cls); }
  _toast(text, cls = '') {
    const t = this.e.toast; t.className = 'hud-toast'; void t.offsetWidth; t.textContent = text; t.classList.add('show'); if (cls) t.classList.add(cls);
    clearTimeout(this._toastT); this._toastT = setTimeout(() => t.classList.remove('show'), 1100); this._timers.push(this._toastT);
  }
  _banner(pos) {
    const b = this.e.banner; b.innerHTML = `<span>FINISH!</span><small>${ORD[pos - 1] || pos + 'th'} place</small>`; b.classList.add('show');
  }

  _results(res) {
    if (this.handlers.renderResults) {   // menu system's results panel (src/ui/menus/results.js)
      this.e.banner.classList.remove('show'); this.e.results.classList.add('show');
      this.handlers.renderResults(res, this.e.results); return;
    }
    const rows = res.entries.map(e => `
      <tr class="${e.isPlayer ? 'me' : ''}"><td class="p">${e.position}</td><td class="n">${e.name}${e.isPlayer ? ' <i>YOU</i>' : ''}</td>
      <td>${e.finished ? fmtTime(e.time) : 'DNF'}</td><td>${fmtTime(e.bestLap)}</td><td class="pts">+${e.points}</td></tr>`).join('');
    const p = res.player;
    const coinLine = p ? `<div class="res-coins"><span class="coin-ico"></span> ${p.coinsCollected} collected + ${p.coinBonus} finish bonus = <b>${p.coinsTotal}</b></div>` : '';
    this.e.results.innerHTML = `
      <div class="res-card">
        <h2>${res.trackName} <small>${res.laps} ${res.laps === 1 ? 'lap' : 'laps'}</small></h2>
        <table><thead><tr><th></th><th>Racer</th><th>Time</th><th>Best lap</th><th>Pts</th></tr></thead><tbody>${rows}</tbody></table>
        ${coinLine}
        <div class="res-btns"><button class="btn again">Race again</button><button class="btn alt menu">Menu</button></div>
      </div>`;
    this.e.results.classList.add('show');
    this.e.banner.classList.remove('show');
    const again = this.e.results.querySelector('.again'), menu = this.e.results.querySelector('.menu');
    again.onclick = () => this.handlers.onAgain?.();
    menu.onclick = () => this.handlers.onMenu?.();
    again.focus();
  }

  update(dt = 0) {
    const race = this.race; if (!race || !race.player) return;
    const p = race.player, k = p.kart, e = this.e;
    e.lap.textContent = `LAP ${Math.min(race.laps, p.lapsDone + 1)}/${race.laps}`;
    e.time.textContent = fmtTime(race.phase === 'countdown' ? 0 : (p.finished ? p.finishTime : race.time));
    if (p.position !== this._lastPos) {
      this._lastPos = p.position; e.posN.textContent = ORD[p.position - 1] || p.position + 'TH';
      e.pos.classList.remove('bump'); void e.pos.offsetWidth; e.pos.classList.add('bump');
    }
    e.posOf.textContent = `/ ${race.racers.length}`;
    const kmh = Math.round(Math.abs(k.vF) * 3.6);
    e.speedN.textContent = kmh;
    e.speedBar.style.width = Math.min(100, (Math.abs(k.vF) / 40) * 100) + '%';
    e.speedBar.parentElement.classList.toggle('boost', k.boosting);
    const id = k.heldItem ? (k.heldItem.id ?? 'item') : null;
    if (id !== this._lastItem) {
      this._lastItem = id;
      if (this.itemRenderer) this.itemRenderer(k, e.itemIcon);
      else e.itemIcon.textContent = id ? String(id).toUpperCase().slice(0, 3) : '?';
      e.itemIcon.parentElement.classList.toggle('has', !!id);
    }
    this.itemHud?.update(dt);
    if (this.minimap) this.minimap.draw(race);
  }

  dispose() {
    for (const u of this._unsubs) u();
    this.itemHud?.dispose();
    for (const t of this._timers) clearTimeout(t);
    this.el.remove();
  }
}
