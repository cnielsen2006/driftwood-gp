// Save profile: localStorage key `driftwood-gp-save-v1`. Versioned, sanitised on load (never throws), resettable.
//
//   import { save } from './core/save.js';
//   save.state                       live profile object (treat as read-only; mutate through the methods below)
//   save.coins                       number            save.addCoins(n, why) / save.spendCoins(n) -> bool
//   save.ownsKart(id) / ownsDriver(id)                 price-0 items are always owned
//   save.buyKart(id) / buyDriver(id) -> { ok, reason?, cost? }
//   save.select('kart'|'driver', id) -> bool           save.selectedKart / selectedDriver
//   save.upgradeLevel(kartId, key) / upgradesFor(kartId) -> { speed, accel, handling } / nextUpgradeCost(kartId, key) -> number|null
//   save.buyUpgrade(kartId, key) -> { ok, reason?, cost?, level? }
//   save.cupResult(cupId, difficulty) -> { best, trophy } | null      save.cupUnlocked(cupId)
//   save.recordCup(cupId, difficulty, place) -> { trophy, improved, unlocked: [cupId...] }
//   save.records(trackId) -> { race: { bestLap, times: {laps: s} }, tt: { bestLap, time, laps } }
//   save.recordRun(trackId, 'race'|'tt', { laps, total, bestLap }) -> { newLap, newTime, prevLap, prevTime }
//   save.ghost(trackId) / setGhost(trackId, ghostObj) / clearGhost(trackId)
//   save.settings / setSetting(key, value)
//   save.reset()   save.snapshot() -> deep copy   save.persist()
// Every change emits `events.emit('save', { what })` on the global bus.
import { events } from './events.js';
import { KARTS, UPGRADE_KEYS, UPGRADE_MAX_LEVEL, upgradeCost, kartById } from '../data/karts.js';
import { DRIVERS, driverById } from '../data/drivers.js';
import { CUPS } from '../data/cups.js';

export const SAVE_KEY = 'driftwood-gp-save-v1';
export const SAVE_VERSION = 1;
export const DIFFICULTIES = ['easy', 'normal', 'hard'];
export const DEFAULT_SETTINGS = { master: 0.8, music: 0.6, sfx: 0.9, shadows: true, resScale: 1, quality: 'auto', autoLevel: 'high' };

const isObj = (o) => o && typeof o === 'object' && !Array.isArray(o);
const num = (v, d = 0, lo = -Infinity, hi = Infinity) => (typeof v === 'number' && isFinite(v) ? Math.min(hi, Math.max(lo, v)) : d);
const posOrNull = (v) => (typeof v === 'number' && isFinite(v) && v > 0 ? v : null);
const kartIds = new Set(KARTS.map(k => k.id)), driverIds = new Set(DRIVERS.map(d => d.id)), cupIds = new Set(CUPS.map(c => c.id));
const freeKarts = () => KARTS.filter(k => !k.price).map(k => k.id);
const freeDrivers = () => DRIVERS.filter(d => !d.price).map(d => d.id);
const TROPHY = ['gold', 'silver', 'bronze'];

export function defaultState() {
  return {
    v: SAVE_VERSION, coins: 0,
    owned: { karts: freeKarts(), drivers: freeDrivers() },
    selected: { kart: KARTS[0].id, driver: DRIVERS[0].id },
    upgrades: {}, cups: {}, unlockedCups: CUPS.filter(c => !c.unlock).map(c => c.id),
    records: {}, ghosts: {}, settings: { ...DEFAULT_SETTINGS },
    stats: { races: 0, wins: 0, coinsEarned: 0, cups: 0 }, created: Date.now(),
  };
}

/** Make any parsed value into a valid profile (unknown keys dropped, bad values replaced by defaults). */
export function sanitize(raw) {
  const d = defaultState();
  if (!isObj(raw)) return d;
  const s = d;
  s.coins = Math.floor(num(raw.coins, 0, 0, 1e9));
  if (isObj(raw.owned)) {
    const k = Array.isArray(raw.owned.karts) ? raw.owned.karts.filter(id => kartIds.has(id)) : [];
    const dr = Array.isArray(raw.owned.drivers) ? raw.owned.drivers.filter(id => driverIds.has(id)) : [];
    s.owned.karts = [...new Set([...s.owned.karts, ...k])];
    s.owned.drivers = [...new Set([...s.owned.drivers, ...dr])];
  }
  if (isObj(raw.selected)) {
    if (s.owned.karts.includes(raw.selected.kart)) s.selected.kart = raw.selected.kart;
    if (s.owned.drivers.includes(raw.selected.driver)) s.selected.driver = raw.selected.driver;
  }
  if (isObj(raw.upgrades)) {
    for (const id of Object.keys(raw.upgrades)) {
      if (!kartIds.has(id) || !isObj(raw.upgrades[id])) continue;
      const u = {}; for (const key of UPGRADE_KEYS) u[key] = Math.floor(num(raw.upgrades[id][key], 0, 0, UPGRADE_MAX_LEVEL));
      s.upgrades[id] = u;
    }
  }
  if (isObj(raw.cups)) {
    for (const c of Object.keys(raw.cups)) {
      if (!cupIds.has(c) || !isObj(raw.cups[c])) continue;
      for (const diff of DIFFICULTIES) {
        const r = raw.cups[c][diff]; if (!isObj(r)) continue;
        const best = Math.floor(num(r.best, 0, 1, 8)); if (!best) continue;
        (s.cups[c] ||= {})[diff] = { best, trophy: best <= 3 ? TROPHY[best - 1] : null, plays: Math.floor(num(r.plays, 1, 0, 1e6)) };
      }
    }
  }
  const un = new Set(s.unlockedCups);
  if (Array.isArray(raw.unlockedCups)) for (const c of raw.unlockedCups) if (cupIds.has(c)) un.add(c);
  s.unlockedCups = [...un];
  if (isObj(raw.records)) {
    for (const t of Object.keys(raw.records)) {
      const r = raw.records[t]; if (!isObj(r) || t.length > 40) continue;
      const times = {};
      if (isObj(r.race?.times)) for (const l of Object.keys(r.race.times)) { const v = posOrNull(r.race.times[l]); if (v && /^[1-9]$/.test(l)) times[l] = v; }
      s.records[t] = {
        race: { bestLap: posOrNull(r.race?.bestLap), times },
        tt: { bestLap: posOrNull(r.tt?.bestLap), time: posOrNull(r.tt?.time), laps: Math.floor(num(r.tt?.laps, 0, 0, 9)) || null },
      };
    }
  }
  if (isObj(raw.ghosts)) {
    for (const t of Object.keys(raw.ghosts)) {
      const g = raw.ghosts[t];
      if (!isObj(g) || typeof g.data !== 'string' || !posOrNull(g.time) || !(g.n > 1) || t.length > 40) continue;
      s.ghosts[t] = { v: 1, time: g.time, laps: Math.floor(num(g.laps, 3, 1, 9)), lapTimes: Array.isArray(g.lapTimes) ? g.lapTimes.map(x => num(x, 0, 0, 1e5)) : [],
        kart: kartIds.has(g.kart) ? g.kart : KARTS[0].id, driver: driverIds.has(g.driver) ? g.driver : DRIVERS[0].id, hz: num(g.hz, 15, 1, 60), n: Math.floor(g.n), data: g.data };
    }
  }
  if (isObj(raw.settings)) {
    const st = raw.settings;
    s.settings.master = num(st.master, DEFAULT_SETTINGS.master, 0, 1); s.settings.music = num(st.music, DEFAULT_SETTINGS.music, 0, 1); s.settings.sfx = num(st.sfx, DEFAULT_SETTINGS.sfx, 0, 1);
    s.settings.shadows = st.shadows !== false;
    s.settings.resScale = [0.5, 0.75, 1].includes(st.resScale) ? st.resScale : 1;
    s.settings.quality = ['auto', 'high', 'medium', 'low'].includes(st.quality) ? st.quality : 'auto';
    s.settings.autoLevel = ['high', 'medium', 'low'].includes(st.autoLevel) ? st.autoLevel : 'high';
  }
  if (isObj(raw.stats)) for (const k of Object.keys(s.stats)) s.stats[k] = Math.floor(num(raw.stats[k], 0, 0, 1e9));
  s.created = num(raw.created, s.created);
  return s;
}

// ---- storage (falls back to memory when localStorage is unavailable) ----
const mem = new Map();
const store = {
  get(k) { try { return localStorage.getItem(k); } catch (e) { return mem.get(k) ?? null; } },
  set(k, v) { try { localStorage.setItem(k, v); } catch (e) { mem.set(k, v); } },
  del(k) { try { localStorage.removeItem(k); } catch (e) { mem.delete(k); } },
};

class SaveStore {
  constructor() { this.state = defaultState(); this.corrupt = false; this.load(); }

  load() {
    let raw = null;
    try { raw = store.get(SAVE_KEY); } catch (e) { raw = null; }
    if (raw == null) { this.state = defaultState(); return; }
    try {
      const parsed = JSON.parse(raw);
      if (!isObj(parsed)) throw new Error('not an object');
      if (num(parsed.v, 0) > SAVE_VERSION) throw new Error('save is from a newer version');
      this.state = sanitize(this._migrate(parsed));
    } catch (e) {
      this.corrupt = true;
      try { store.set(SAVE_KEY + '.corrupt', String(raw).slice(0, 200000)); } catch (e2) { /* ignore */ }
      this.state = defaultState();
      this.persist();
    }
  }
  _migrate(p) { return p; }   // v1 is current; future versions upgrade `p` here

  persist() {
    try { store.set(SAVE_KEY, JSON.stringify(this.state)); } catch (e) { /* quota etc: keep playing */ }
  }
  _changed(what) { this.persist(); events.emit('save', { what, state: this.state }); }
  snapshot() { return JSON.parse(JSON.stringify(this.state)); }
  reset() {
    this.state = defaultState(); this.corrupt = false;
    store.del(SAVE_KEY + '.corrupt'); this.persist(); events.emit('save', { what: 'reset', state: this.state });
  }

  // ---- coins
  get coins() { return this.state.coins; }
  addCoins(n, why = '') {
    n = Math.floor(num(n, 0, -1e9, 1e9)); if (!n) return this.state.coins;
    this.state.coins = Math.max(0, this.state.coins + n);
    if (n > 0) this.state.stats.coinsEarned += n;
    this._changed('coins'); events.emit('coins', { delta: n, total: this.state.coins, why });
    return this.state.coins;
  }
  spendCoins(n) {
    n = Math.floor(n); if (n < 0 || n > this.state.coins) return false;
    this.state.coins -= n; this._changed('coins'); events.emit('coins', { delta: -n, total: this.state.coins, why: 'spend' });
    return true;
  }

  // ---- garage
  ownsKart(id) { return !kartById(id).price || this.state.owned.karts.includes(id); }
  ownsDriver(id) { return !driverById(id).price || this.state.owned.drivers.includes(id); }
  _buy(kind, id) {
    const def = kind === 'kart' ? KARTS.find(k => k.id === id) : DRIVERS.find(d => d.id === id);
    if (!def) return { ok: false, reason: 'unknown' };
    if (kind === 'kart' ? this.ownsKart(id) : this.ownsDriver(id)) return { ok: false, reason: 'owned' };
    if (!this.spendCoins(def.price)) return { ok: false, reason: 'coins', cost: def.price };
    (kind === 'kart' ? this.state.owned.karts : this.state.owned.drivers).push(id);
    this._changed('owned'); events.emit('purchase', { kind, id, cost: def.price });
    return { ok: true, cost: def.price };
  }
  buyKart(id) { return this._buy('kart', id); }
  buyDriver(id) { return this._buy('driver', id); }
  get selectedKart() { return this.state.selected.kart; }
  get selectedDriver() { return this.state.selected.driver; }
  select(kind, id) {
    if (kind === 'kart' ? !this.ownsKart(id) : !this.ownsDriver(id)) return false;
    this.state.selected[kind] = id; this._changed('selected'); return true;
  }
  upgradeLevel(kartId, key) { return this.state.upgrades[kartId]?.[key] || 0; }
  upgradesFor(kartId) { const o = {}; for (const k of UPGRADE_KEYS) o[k] = this.upgradeLevel(kartId, k); return o; }
  nextUpgradeCost(kartId, key) { const l = this.upgradeLevel(kartId, key); return l >= UPGRADE_MAX_LEVEL ? null : upgradeCost(l); }
  buyUpgrade(kartId, key) {
    if (!kartIds.has(kartId) || !UPGRADE_KEYS.includes(key)) return { ok: false, reason: 'unknown' };
    if (!this.ownsKart(kartId)) return { ok: false, reason: 'locked' };
    const cost = this.nextUpgradeCost(kartId, key);
    if (cost == null) return { ok: false, reason: 'max' };
    if (!this.spendCoins(cost)) return { ok: false, reason: 'coins', cost };
    const u = (this.state.upgrades[kartId] ||= { speed: 0, accel: 0, handling: 0 });
    u[key] = Math.min(UPGRADE_MAX_LEVEL, (u[key] || 0) + 1);
    this._changed('upgrades'); events.emit('upgrade', { kartId, key, level: u[key], cost });
    return { ok: true, cost, level: u[key] };
  }

  // ---- cups
  cupUnlocked(id) {
    const c = CUPS.find(x => x.id === id); if (!c) return false;
    return !c.unlock || this.state.unlockedCups.includes(id);
  }
  cupResult(cupId, diff) { return this.state.cups[cupId]?.[diff] || null; }
  recordCup(cupId, diff, place) {
    place = Math.floor(place);
    const rec = ((this.state.cups[cupId] ||= {})[diff] ||= { best: 99, trophy: null, plays: 0 });
    rec.plays++;
    const improved = place < rec.best;
    if (improved) { rec.best = place; rec.trophy = place <= 3 ? TROPHY[place - 1] : null; }
    if (rec.best === 99) rec.best = 8;
    const unlocked = [];
    if (place <= 3) for (const c of CUPS) {
      if (c.unlock && c.unlock.cup === cupId && c.unlock.podium && !this.state.unlockedCups.includes(c.id)) { this.state.unlockedCups.push(c.id); unlocked.push(c.id); }
    }
    this.state.stats.cups++;
    this._changed('cups');
    return { trophy: place <= 3 ? TROPHY[place - 1] : null, improved, unlocked };
  }
  trophyCount() { let n = 0; for (const c of Object.values(this.state.cups)) for (const r of Object.values(c)) if (r.trophy) n++; return n; }

  // ---- records + ghosts
  records(trackId) {
    return this.state.records[trackId] || { race: { bestLap: null, times: {} }, tt: { bestLap: null, time: null, laps: null } };
  }
  recordRun(trackId, kind, { laps, total, bestLap }) {
    const r = (this.state.records[trackId] ||= { race: { bestLap: null, times: {} }, tt: { bestLap: null, time: null, laps: null } });
    const out = { newLap: false, newTime: false, prevLap: null, prevTime: null };
    if (kind === 'tt') {
      out.prevLap = r.tt.bestLap; out.prevTime = r.tt.laps === laps ? r.tt.time : null;
      if (bestLap > 0 && (r.tt.bestLap == null || bestLap < r.tt.bestLap)) { r.tt.bestLap = bestLap; out.newLap = true; }
      if (total > 0 && (r.tt.time == null || r.tt.laps !== laps || total < r.tt.time)) { out.newTime = true; r.tt.time = total; r.tt.laps = laps; }
    } else {
      out.prevLap = r.race.bestLap; out.prevTime = r.race.times[laps] ?? null;
      if (bestLap > 0 && (r.race.bestLap == null || bestLap < r.race.bestLap)) { r.race.bestLap = bestLap; out.newLap = true; }
      if (total > 0 && (out.prevTime == null || total < out.prevTime)) { r.race.times[laps] = total; out.newTime = true; }
    }
    this._changed('records');
    return out;
  }
  ghost(trackId) { return this.state.ghosts[trackId] || null; }
  setGhost(trackId, g) {
    if (!g || typeof g.data !== 'string') return false;
    this.state.ghosts[trackId] = { v: 1, ...g };
    const s = sanitize({ ...this.state, ghosts: { [trackId]: this.state.ghosts[trackId] } }).ghosts[trackId];
    if (!s) { delete this.state.ghosts[trackId]; return false; }
    this.state.ghosts[trackId] = s; this._changed('ghost'); return true;
  }
  clearGhost(trackId) { delete this.state.ghosts[trackId]; this._changed('ghost'); }

  // ---- settings / stats
  get settings() { return this.state.settings; }
  setSetting(key, value) {
    const t = sanitize({ settings: { ...this.state.settings, [key]: value } }).settings;
    if (!(key in t)) return;
    this.state.settings[key] = t[key]; this._changed('settings');
  }
  noteRace(position) { this.state.stats.races++; if (position === 1) this.state.stats.wins++; this._changed('stats'); }
}

export const save = new SaveStore();
