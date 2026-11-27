// Meta-game controller: rosters, starting races for every mode, crediting coins / records / trophies, championship state.
//
//   const meta = new Meta(game);           game.meta = meta
//   meta.draft                              { mode:'quick'|'tt'|'cup', track, laps, difficulty, cupId }  (menu selections in progress)
//   meta.cup                                the championship in progress (or null) - see Cup below
//   meta.startQuick() / startTimeTrial() / startCup(cupId, difficulty) / startNextCupRace() / quitCup()
//   meta.buildRivals({ playerKartId, playerDriverId, difficulty, seed })  -> 7 AI racer specs
//   meta.trackInfo(id) -> { id, name, theme, cup, available, locked, selectable }
// Events emitted on the global bus: 'meta:results' { race, results, meta }, 'meta:cup-finished' { cup }
import { CFG } from '../../config.js';
import { events } from '../../core/events.js';
import { save } from '../../core/save.js';
import { mulberry32 } from '../../core/math.js';
import { audio } from '../../core/audio.js';
import { KARTS, kartById } from '../../data/karts.js';
import { DRIVERS, driverById } from '../../data/drivers.js';
import { CUPS, cupById } from '../../data/cups.js';
import { TRACK_LIST, getTrackDef } from '../../data/tracks/index.js';
import { GhostRecorder, GhostPlayer } from '../../race/Ghost.js';
import { TimeTrialHud } from './ttHud.js';

const R = CFG.race;
export const CUP_BONUS = [300, 180, 110];          // coins for 1st / 2nd / 3rd overall
export const CUP_BONUS_DIFF = { easy: 0.8, normal: 1, hard: 1.3 };
export const DIFF_INFO = {
  easy: { name: 'Easy', blurb: 'Relaxed rivals. Great for learning the shortcuts.', color: 'leaf' },
  normal: { name: 'Normal', blurb: 'Fair fight. Rivals drift and use items.', color: 'sun' },
  hard: { name: 'Hard', blurb: 'Sharp rivals who rarely make mistakes.', color: 'coral' },
};
const shortName = (n) => { const p = n.split(' '); return /^(Dr.|Captain)$/.test(p[0]) && p[1] ? p[1] : p[0]; };
const hashStr = (s) => { let h = 2166136261; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 16777619); } return (h >>> 0) / 4294967295; };

export class Cup {
  constructor({ cupId, difficulty, tracks, rivals, player }) {
    this.cupId = cupId; this.difficulty = difficulty; this.tracks = tracks; this.rivals = rivals; this.player = player;
    this.index = 0;                  // race about to be / being run
    this.history = [];               // results per finished race
    this.totals = new Map();         // driverId -> { points, last, positions[] }
    this.coins = 0;                  // coins earned so far in this cup (race coins)
    this.final = null;               // set after the last race: { standings, place, trophy, bonus, unlocked }
    for (const r of [player, ...rivals]) this.totals.set(r.driverId, { points: 0, last: 0, positions: [] });
  }
  get def() { return cupById(this.cupId); }
  get raceCount() { return this.tracks.length; }
  get currentTrack() { return this.tracks[this.index]; }
  get racesDone() { return this.history.length; }
  get finished() { return this.history.length >= this.tracks.length; }
  addRace(results) {
    for (const e of results.entries) {
      const t = this.totals.get(e.driverId); if (!t) continue;
      t.points += e.points; t.last = e.points; t.positions.push(e.position);
    }
    this.history.push(results);
  }
  /** Sorted standings. `prevRank` is the rank before the latest race (for movement arrows). */
  standings() {
    const specs = [this.player, ...this.rivals];
    const rows = specs.map(s => {
      const t = this.totals.get(s.driverId);
      return { driverId: s.driverId, kartId: s.kartId, name: s.name, isPlayer: !!s.isPlayer, points: t.points, last: t.last, positions: t.positions.slice(), wins: t.positions.filter(p => p === 1).length };
    });
    const order = (a, b) => (b.points - a.points) || (b.wins - a.wins) || ((a.positions[a.positions.length - 1] || 9) - (b.positions[b.positions.length - 1] || 9)) || (a.isPlayer ? -1 : 1);
    rows.sort(order);
    rows.forEach((r, i) => { r.rank = i + 1; });
    const prev = rows.map(r => ({ ...r, points: r.points - r.last })).sort(order);
    rows.forEach(r => { r.prevRank = prev.findIndex(p => p.driverId === r.driverId) + 1; });
    return rows;
  }
}

export class Meta {
  constructor(game) {
    this.game = game;
    this.draft = { mode: 'quick', track: null, laps: 3, difficulty: 'normal', cupId: null };
    this.cup = null;
    this.noCredit = game.params.get('nocredit') === '1';
    events.on('results', (d) => this._onResults(d));
    events.on('race:dispose', (d) => this._onDispose(d));
  }

  // ---------------------------------------------------------------- queries
  trackInfo(id) {
    const t = TRACK_LIST.find(x => x.id === id);
    if (!t) return null;
    const locked = !!t.cup && !save.cupUnlocked(t.cup);
    return { ...t, locked, selectable: t.available && !locked };
  }
  selectableTracks() { return TRACK_LIST.map(t => this.trackInfo(t.id)); }
  cupTracks(cupId) { return cupById(cupId).tracks.filter(id => TRACK_LIST.find(t => t.id === id)?.available); }
  trackLaps(id) { return getTrackDef(id)?.laps || R.laps; }

  // ---------------------------------------------------------------- rosters
  playerSpec(kartId = save.selectedKart, driverId = save.selectedDriver, upgrades = save.upgradesFor(kartId)) {
    return { isPlayer: true, name: shortName(driverById(driverId).name), kartId, driverId, upgrades };
  }
  /** Seven rivals: every driver the player isn't using, on karts the player isn't using where possible. Deterministic per seed. */
  buildRivals({ playerKartId, playerDriverId, difficulty = 'normal', seed = 1 } = {}) {
    const rng = mulberry32((seed >>> 0) || 1);
    const drivers = DRIVERS.filter(d => d.id !== playerDriverId);
    const pool = KARTS.filter(k => k.id !== playerKartId);
    const kp = [...pool]; for (let i = kp.length - 1; i > 0; i--) { const j = Math.floor(rng() * (i + 1)); [kp[i], kp[j]] = [kp[j], kp[i]]; }
    const need = Math.max(0, R.racers - 1);
    return drivers.slice(0, need).map((d, i) => ({
      isPlayer: false, name: shortName(d.name), kartId: kp[i % kp.length].id, driverId: d.id, upgrades: {},
      ai: { difficulty, skill: 0.95 + hashStr(d.id) * 0.05 },
    }));
  }
  rosterFor(playerSpec, rivals) { return [playerSpec, ...rivals]; }

  // ---------------------------------------------------------------- starting races
  _begin(kind, opts, extraMeta = {}) {
    const g = this.game;
    g.startRace({ ...opts, meta: { kind, ...extraMeta } });
    return g.race;
  }

  startQuick({ track, laps, difficulty } = this.draft) {
    const p = this.playerSpec(), seed = (Math.random() * 1e9) | 0;
    const rivals = this.buildRivals({ playerKartId: p.kartId, playerDriverId: p.driverId, difficulty, seed });
    return this._begin('quick', { track, laps, difficulty, mode: 'race', racers: this.rosterFor(p, rivals), seed, playerKartId: p.kartId, playerDriverId: p.driverId, upgrades: p.upgrades });
  }

  startTimeTrial({ track } = this.draft) {
    const p = this.playerSpec();
    return this._begin('tt', { track, laps: this.trackLaps(track), difficulty: 'normal', mode: 'timetrial', racers: [p], playerKartId: p.kartId, playerDriverId: p.driverId, upgrades: p.upgrades });
  }

  startCup(cupId, difficulty) {
    const tracks = this.cupTracks(cupId);
    if (!tracks.length) return null;
    const p = this.playerSpec(), seed = (Math.random() * 1e9) | 0;
    const rivals = this.buildRivals({ playerKartId: p.kartId, playerDriverId: p.driverId, difficulty, seed });
    this.cup = new Cup({ cupId, difficulty, tracks, rivals, player: p });
    this.cup.seed = seed;
    return this.cup;
  }

  startNextCupRace() {
    const cup = this.cup; if (!cup || cup.finished) return null;
    const track = cup.currentTrack;
    const racers = this.rosterFor({ ...cup.player }, cup.rivals.map(r => ({ ...r })));
    return this._begin('cup', {
      track, difficulty: cup.difficulty, mode: 'race', racers, seed: cup.seed + cup.index * 101, playerKartId: cup.player.kartId, playerDriverId: cup.player.driverId, upgrades: cup.player.upgrades,
    }, { cupId: cup.cupId, raceIndex: cup.index });
  }

  quitCup() { this.cup = null; }

  /** Called by Game.startRace for every race (including restarts) once the race + HUD exist. */
  onRaceCreated(race, o) { if (o.meta?.kind === 'tt') this._setupTimeTrial(race, o.track); }

  // ---------------------------------------------------------------- time trial extras
  _setupTimeTrial(race, trackId) {
    const ghost = save.ghost(trackId);
    const rec = new GhostRecorder(race); race.addEntity(rec);
    let gp = null;
    if (ghost && ghost.laps === race.laps) { try { gp = new GhostPlayer(race, ghost); race.addEntity(gp); } catch (e) { console.warn('ghost failed to load', e); gp = null; } }
    const hud = new TimeTrialHud(this.game, race, { ghost: gp, records: save.records(trackId).tt, ghostData: ghost });
    race.__tt = { rec, gp, hud };
    race.addEntity({ updateVisual() { hud.update(); }, dispose() { hud.dispose(); } });
  }

  // ---------------------------------------------------------------- results (runs before the HUD's own 'results' listener)
  _onResults({ race, results }) {
    if (race !== this.game.race || race.__metaDone) return;
    race.__metaDone = true;
    const kind = this.game.raceMeta?.kind || 'quick';
    const p = results.player;
    const m = results.meta = { kind, coinsCollected: 0, coinBonus: 0, coinsAwarded: 0, credited: false, record: null, newGhost: false, cup: null };
    if (p) {
      m.coinsCollected = p.coinsCollected;
      m.coinBonus = kind === 'tt' ? 0 : p.coinBonus;
      m.coinsAwarded = m.coinsCollected + m.coinBonus;
      const lap = p.lapTimes?.length ? Math.min(...p.lapTimes) : (p.bestLap ?? 0);
      if (!this.noCredit) {
        if (m.coinsAwarded > 0) save.addCoins(m.coinsAwarded, 'race');
        m.credited = true;
        if (kind !== 'tt') save.noteRace(p.position);
        if (p.finished && p.time) {
          m.record = save.recordRun(results.track, kind === 'tt' ? 'tt' : 'race', { laps: results.laps, total: p.time, bestLap: lap });
          if (kind === 'tt' && m.record.newTime && race.__tt?.rec) {
            const g = race.__tt.rec.export({ time: p.time, lapTimes: p.lapTimes, laps: results.laps });
            m.newGhost = save.setGhost(results.track, g);
          }
        }
      }
      m.bestLap = lap;
    }
    if (kind === 'cup' && this.cup && !this.cup.finished) {
      const cup = this.cup;
      cup.coins += m.coinsAwarded;
      cup.addRace(results);
      m.cup = { raceIndex: cup.index, raceCount: cup.raceCount, last: cup.finished };
      cup.index++;
      if (cup.finished) this._finishCup(cup, m);
    }
    try { audio.playMusic('results'); } catch (e) { /* ignore */ }
    events.emit('meta:results', { race, results, meta: m });
  }

  _finishCup(cup, m) {
    const standings = cup.standings();
    const place = standings.find(s => s.isPlayer).rank;
    const bonus = place <= 3 ? Math.round(CUP_BONUS[place - 1] * (CUP_BONUS_DIFF[cup.difficulty] || 1)) : 40;
    let rec = { trophy: null, improved: false, unlocked: [] };
    if (!this.noCredit) { rec = save.recordCup(cup.cupId, cup.difficulty, place); save.addCoins(bonus, 'cup'); }
    cup.final = { standings, place, trophy: rec.trophy, improved: rec.improved, unlocked: rec.unlocked, bonus, credited: !this.noCredit };
    events.emit('meta:cup-finished', { cup });
  }

  _onDispose({ race }) { if (race.__resultsLayer) { race.__resultsLayer(); race.__resultsLayer = null; } }
}
