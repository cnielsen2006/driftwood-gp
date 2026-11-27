// ItemHud: item slot (icon, roulette animation, use-count), driver-ability button, incoming-attack warning, hit messages
// and screen-space overlays (sandstorm sand, ink splats, hit flash). Owned by the items system; HUD just creates it:
//   hud.itemHud = new ItemHud(hud, race);  hud.itemHud.update(dt);  hud.itemHud.dispose();
import { events } from '../core/events.js';
import { itemById, abilityOfDriver } from '../data/items.js';
import { drawIcon } from './itemIcons.js';

const SHORT = { chili: 'CHILI', coconut: 'COCONUT', gull: 'GULL', crab: 'CRAB TRAP', slick: 'SLICK', bubble: 'BUBBLE', jelly: 'JELLY', storm: 'SANDSTORM', triple: 'TRIPLE', anchor: 'ANCHOR' };
const HIT_TEXT = {
  coconut: 'COCONUT!', gull: 'SEAGULL ATTACK!', parrot: 'PARROT PECK!', crab: 'CRAB PINCH!', slick: 'SLIPPED!', jelly: 'ZAPPED!', storm: 'SANDSTORM!',
  anchor: 'ANCHORED!', foghorn: 'FOGHORNED!', big_wave: 'WIPED OUT!', ink_cloud: 'INKED!', hot_pie: 'PIE FACE!', magnet: 'ITEM STOLEN!',
};
const THREAT_TEXT = { gull: 'SEAGULL INBOUND!', parrot: 'PARROT INBOUND!', anchor: 'ANCHOR INCOMING!' };

function sandBackground() {
  const c = document.createElement('canvas'); c.width = 512; c.height = 256;
  const g = c.getContext('2d');
  g.fillStyle = 'rgba(214,170,96,0.55)'; g.fillRect(0, 0, 512, 256);
  for (let i = 0; i < 70; i++) {                                  // horizontal wind streaks
    const y = Math.random() * 256, x = Math.random() * 512, w = 60 + Math.random() * 260;
    g.fillStyle = `rgba(${240 - Math.random() * 40},${200 - Math.random() * 40},${130 - Math.random() * 40},${0.12 + Math.random() * 0.28})`;
    g.fillRect(x, y, w, 1 + Math.random() * 5); g.fillRect(x - 512, y, w, 1 + Math.random() * 5);
  }
  for (let i = 0; i < 700; i++) { g.fillStyle = `rgba(255,${225 - Math.random() * 60 | 0},${150 - Math.random() * 60 | 0},${Math.random() * 0.55})`; g.fillRect(Math.random() * 512, Math.random() * 256, 1 + Math.random() * 2, 1 + Math.random() * 2); }
  return c.toDataURL('image/png');
}

export class ItemHud {
  constructor(hud, race) {
    this.hud = hud; this.race = race; this._unsubs = []; this._timers = [];
    const el = hud.el;
    this.slot = el.querySelector('.hud-item');
    this.slot.classList.add('ih');
    hud.itemRenderer = () => {};                                   // we draw the slot ourselves
    this.canvas = document.createElement('canvas'); this.canvas.className = 'ih-icon'; this.canvas.width = this.canvas.height = 128;
    this.badge = document.createElement('b'); this.badge.className = 'ih-count';
    this.slot.append(this.canvas, this.badge);
    this.label = this.slot.querySelector('.hud-item-label');
    this.g = this.canvas.getContext('2d');

    // ability button
    this.ab = document.createElement('div'); this.ab.className = 'hud-ability sticker';
    this.ab.innerHTML = '<canvas width="96" height="96"></canvas><i class="ab-key">Q</i><span class="ab-name"></span>';
    this.abCanvas = this.ab.querySelector('canvas'); this.abName = this.ab.querySelector('.ab-name');
    el.appendChild(this.ab);

    // warning + hit message + overlays
    this.warn = document.createElement('div'); this.warn.className = 'hud-warn';
    this.warn.innerHTML = '<div class="tri"><b>!</b></div><span></span>'; this.warnText = this.warn.querySelector('span');
    this.msg = document.createElement('div'); this.msg.className = 'hud-hitmsg';
    this.danger = document.createElement('div'); this.danger.className = 'fx-danger';
    this.flash = document.createElement('div'); this.flash.className = 'fx-flash';
    this.sand = document.createElement('div'); this.sand.className = 'fx-sand'; this.sand.style.backgroundImage = `url(${sandBackground()})`;
    this.inkCanvas = document.createElement('canvas'); this.inkCanvas.className = 'fx-ink';
    // overlays sit under the HUD stickers: insert first so they are drawn beneath them
    el.prepend(this.danger, this.sand, this.inkCanvas, this.flash);
    el.append(this.warn, this.msg);

    this._key = ''; this._lastShown = null; this._shownT = 0; this._abKey = ''; this._inkSeen = 0; this._blindSeen = 0;
    const mine = (d) => d.race === race;
    const on = (n, fn) => this._unsubs.push(events.on(n, (d) => { if (mine(d)) fn(d); }));
    const me = () => race.player?.kart;
    on('item:hit', (d) => {
      const p = me(); if (!p) return;
      if (d.target === p) {
        this._msg(HIT_TEXT[d.item] || 'HIT!', 'hm-bad');
        this._flash(d.item === 'jelly' ? '#ffe14d' : d.item === 'ink_cloud' ? '#2a1a55' : '#ffffff');
      } else if (d.source === p && d.type !== 'slow') this._msg(`HIT ${String(d.target.name).toUpperCase()}!`, 'hm-good', true);
    });
    on('item:block', (d) => { if (d.target === me()) this._msg('BLOCKED!', 'hm-good'); });
    on('item:ready', (d) => { if (d.kart === me()) { this.slot.classList.remove('got'); void this.slot.offsetWidth; this.slot.classList.add('got'); } });
    on('ability:use', (d) => { if (d.kart === me()) this._msg(String(d.ability).replace('_', ' ').toUpperCase() + '!', 'hm-abil'); });
    this._seenWarn = null;
    this.update(0);
  }

  _later(ms, fn) { const t = setTimeout(fn, ms); this._timers.push(t); }
  _msg(text, cls = '', small = false) {
    const m = this.msg; m.className = 'hud-hitmsg'; void m.offsetWidth; m.textContent = text; m.classList.add('show', cls); if (small) m.classList.add('hm-small');
  }
  _flash(color) { const f = this.flash; f.style.background = color; f.classList.remove('on'); void f.offsetWidth; f.classList.add('on'); }

  _splat() {
    const c = this.inkCanvas, w = c.width = window.innerWidth, h = c.height = window.innerHeight, g = c.getContext('2d');
    g.clearRect(0, 0, w, h);
    const n = 8 + (Math.random() * 3 | 0), U = Math.min(w, h);
    for (let i = 0; i < n; i++) {
      const x = w * (0.06 + Math.random() * 0.88), y = h * (0.08 + Math.random() * 0.8), r = U * (0.07 + Math.random() * 0.11);
      const col = i % 3 ? '#1b0f3a' : '#2a1858';
      g.fillStyle = col;
      const blob = (bx, by, br) => { g.beginPath(); g.arc(bx, by, br, 0, 6.3); g.fill(); };
      blob(x, y, r);
      for (let k = 0; k < 7; k++) { const a = Math.random() * 6.3, d = r * (0.45 + Math.random() * 0.55); blob(x + Math.cos(a) * d, y + Math.sin(a) * d, r * (0.35 + Math.random() * 0.4)); }
      for (let k = 0; k < 6; k++) { const a = Math.random() * 6.3, d = r * (1.3 + Math.random() * 1.0); blob(x + Math.cos(a) * d, y + Math.sin(a) * d, r * (0.07 + Math.random() * 0.12)); }
      // dripping tail: tapered, round-ended
      const dl = r * (1.0 + Math.random() * 1.6), dw = r * (0.16 + Math.random() * 0.1), dx = x + (Math.random() - 0.5) * r * 0.8;
      g.beginPath(); g.moveTo(dx - dw, y); g.lineTo(dx - dw * 0.5, y + dl); g.arc(dx, y + dl, dw * 0.5, Math.PI, 0, true); g.lineTo(dx + dw, y); g.closePath(); g.fill();
      g.fillStyle = 'rgba(200,170,255,0.22)'; g.beginPath(); g.ellipse(x - r * 0.3, y - r * 0.35, r * 0.28, r * 0.13, -0.6, 0, 6.3); g.fill();
    }
  }

  update(dt) {
    const race = this.race, p = race.player; if (!p) return;
    const k = p.kart, sys = race.items; if (!sys) return;
    const S = sys.S(k);

    // ---- item slot
    const rl = sys.rouletteOf(k), held = k.heldItem;
    let id = null, key = '';
    if (rl) { id = rl.shown; key = 'r:' + id; } else if (held) { id = held.id; key = 'h:' + id; }
    if (rl) {
      if (id !== this._lastShown) { this._lastShown = id; this._shownT = 0; }
      this._shownT += dt;
      this._drawSlot(id, Math.max(0, 1 - this._shownT / 0.07));
    } else if (key !== this._key) { this._lastShown = null; this._drawSlot(id, 0); }
    this._key = rl ? key + this._shownT : key;
    this.slot.classList.toggle('rolling', !!rl);
    this.slot.classList.toggle('has', !!held && !rl);
    const def = held && !rl ? itemById(held.id) : null;
    this.label.textContent = rl ? 'ROLLING...' : def ? (SHORT[def.id] || def.name.toUpperCase()) : (sys.enabled ? 'ITEM' : 'NO ITEMS');
    const n = held && !rl && held.max > 1 ? held.uses : 0;
    this.badge.textContent = n ? '×' + n : ''; this.badge.style.display = n ? '' : 'none';

    // ---- ability button
    const ad = abilityOfDriver(k.driverDef);
    const abState = !ad || !sys.abilitiesEnabled ? 'none' : k.abilityUsed ? 'used' : 'ready';
    if (abState + (ad?.id || '') !== this._abKey) {
      this._abKey = abState + (ad?.id || '');
      this.ab.className = 'hud-ability sticker ' + abState;
      if (ad) { drawIcon(this.abCanvas.getContext('2d'), ad.icon, 96); this.abName.textContent = abState === 'used' ? 'USED' : ad.name.toUpperCase(); }
    }

    // ---- incoming attack warning
    const th = sys.threatsFor(k);
    if (th.length) {
      th.sort((a, b) => (a.kind === 'anchor' ? 0 : 1) - (b.kind === 'anchor' ? 0 : 1) || a.dist - b.dist);
      const t = th[0], e = t.entity;
      let txt = THREAT_TEXT[t.kind] || 'INCOMING!';
      if (t.kind !== 'anchor') txt += ` ${Math.round(t.dist)}m` + (e && e.dirSign < 0 ? ' BEHIND' : '');
      if (this.warnText.textContent !== txt) this.warnText.textContent = txt;
      if (!this._warnOn) { this._warnOn = true; this.warn.classList.add('on'); this.danger.classList.add('on'); }
    } else if (this._warnOn) { this._warnOn = false; this.warn.classList.remove('on'); this.danger.classList.remove('on'); }

    // ---- sandstorm / ink overlays
    const blind = Math.max(0, S.blind);
    if (blind > 0 && this._blindSeen <= 0) this.sand.style.backgroundPosition = '0 0';
    this._blindSeen = blind;
    const sandA = blind > 0 ? Math.min(1, (4 - blind) * 4 + 0.15, blind * 1.4) : 0;
    this.sand.style.opacity = sandA > 0.01 ? (sandA * 0.8).toFixed(3) : '0';
    this.sand.classList.toggle('on', sandA > 0.01);
    const ink = Math.max(0, S.ink);
    if (ink > 0 && this._inkSeen <= 0) this._splat();
    this._inkSeen = ink;
    this.inkCanvas.style.opacity = ink > 0 ? Math.min(1, ink * 0.9, (4.5 - ink) * 6 + 0.2).toFixed(3) : '0';
  }

  _drawSlot(id, slide) {
    const g = this.g, W = 128;
    g.clearRect(0, 0, W, W);
    if (!id) return;
    g.save();
    g.translate(0, -slide * 34); g.globalAlpha = 1 - slide * 0.5;
    drawIcon(g, id, W);
    g.restore();
  }

  dispose() {
    for (const u of this._unsubs) u();
    for (const t of this._timers) clearTimeout(t);
    for (const e of [this.ab, this.warn, this.msg, this.danger, this.flash, this.sand, this.inkCanvas, this.canvas, this.badge]) e.remove();
    this.slot.classList.remove('ih', 'rolling', 'has', 'got');
  }
}
