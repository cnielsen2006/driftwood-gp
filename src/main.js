// Boot + Game state machine. window.__game is the testing / integration surface.
//
// Game API for menu systems:
//   game.registerScreen(name, { show(game, data), hide(game) })   DOM screens live in game.ui (#ui)
//   game.showScreen(name, data, force?)   switch screen ('title' is the default; 'race' / 'paused' are managed by the game)
//   game.startRace(opts)             { track, laps, difficulty, mode, racers?, playerKartId, playerDriverId, upgrades, autopilot, quality, meta }
//                                    defaults come from the save profile (selected kart / driver / upgrades); meta = { kind:'quick'|'cup'|'tt', ... }
//   game.restartRace()               same options as the last race
//   game.endRace(nextScreen='title', data) dispose the race + HUD and go to a screen
//   game.pause() / game.resume()
//   game.raceMeta                    meta of the race in progress; game.meta = menu flow controller (src/ui/menus/flow.js)
//   game.applySettings()             push save.settings (volumes, shadows, resolution scale) into audio + renderer
//   events (core/events.js): 'screen' {name, prev}, 'coins', 'save', plus everything Race emits.
//   Menu screens live in src/ui/menus/ (registered by registerMenus); save profile in src/core/save.js.
import * as THREE from 'three';
import { Input } from './core/input.js';
import { audio } from './core/audio.js';
import { events } from './core/events.js';
import { save } from './core/save.js';
import { Race } from './race/Race.js';
import { HUD } from './ui/hud.js';
import { TouchControls, isTouchDevice } from './ui/touch.js';
import { registerMenus } from './ui/menus/index.js';
import { nav } from './ui/menus/nav.js';
import { TRACK_LIST } from './data/tracks/index.js';
import { AutoQuality, LEVELS, LEVEL_NAMES, PRESETS, levelOf } from './core/quality.js';
import { toast } from './ui/menus/ui.js';

class Game {
  constructor() {
    this.params = new URLSearchParams(location.search);
    this.canvas = document.getElementById('game');
    this.ui = document.getElementById('ui');
    this.ready = false;
    this.screen = null; this.screens = new Map();
    this.race = null; this.hud = null; this.lastOpts = null; this.paused = false;
    this.input = new Input(); this.input.attach(window);
    this.fps = 0; this._fpsAcc = 0; this._fpsN = 0;
    this.lowQuality = this.params.get('quality') === 'low';
    // automatic quality fallback (see core/quality.js). Off under automation (software GL is always slow) unless ?aqtest=1
    this.auq = new AutoQuality({ onDrop: (fps) => this._autoDrop(fps) });
    this.auq.enabled = false;

    const r = this.renderer = new THREE.WebGLRenderer({ canvas: this.canvas, antialias: !this.lowQuality, powerPreference: 'high-performance' });
    r.setPixelRatio(this.lowQuality ? 1 : Math.min(window.devicePixelRatio || 1, 2));
    r.shadowMap.enabled = this.params.get('shadows') !== '0';
    r.shadowMap.type = THREE.PCFShadowMap;
    r.setClearColor(0x8fd3f0);
    this._resize = () => {
      const w = window.innerWidth, h = window.innerHeight;
      r.setSize(w, h, false);
      this.race?.resize(w, h);
      this.backdrop?.resize(w, h);
    };
    window.addEventListener('resize', this._resize);
    this._resize();
    // hidden tab / minimised window: pause a live race (the audio would otherwise keep droning, and the sim would jump on return)
    document.addEventListener('visibilitychange', () => { if (document.hidden && this.race && !this.race.results && !this.paused) this.pause(); });

    this.meta = null; this.backdrop = null; this.raceMeta = null; this.touch = null;
    registerMenus(this);          // title, mode, tracks, select, garage, cups..., paused (src/ui/menus)
    const unlock = () => { try { audio.init(); this.syncMusic(); } catch (e) { /* audio is optional */ } };
    window.addEventListener('pointerdown', unlock, { once: true });
    window.addEventListener('keydown', unlock, { once: true });
    if (this.params.get('mute') === '1') { try { audio.setVolumes({ master: 0, music: 0, sfx: 0 }); } catch (e) { /* ignore */ } }

    this.debug = makeDebug(this);
    this._last = performance.now();
    requestAnimationFrame((t) => this._loop(t));
  }

  // ---------------------------------------------------------------- screens
  registerScreen(name, impl) { this.screens.set(name, impl); }
  showScreen(name, data, force = false) {
    const prev = this.screen;
    if (prev === name && !force) return;
    if (this.race && prev === 'race') this._teardownRace();
    const old = this.screens.get(prev); if (old?.hide) old.hide(this);
    this.screen = name;
    const s = this.screens.get(name); if (s?.show) s.show(this, data);
    events.emit('screen', { name, prev });
  }

  /** Start the menu music (after the first user gesture unlocks audio). */
  syncMusic() { if (!this.race) { try { audio.playMusic(this.screens.get(this.screen)?.instance?.music || 'menu'); } catch (e) { /* ignore */ } } }

  // ---------------------------------------------------------------- race lifecycle
  startRace(opts = {}) {
    const p = this.params;
    const sel = save.state.selected;
    const kartId = opts.playerKartId || sel.kart, driverId = opts.playerDriverId || sel.driver;
    const o = {
      track: opts.track || 'coconut_cove', laps: opts.laps || undefined, difficulty: opts.difficulty || 'normal', mode: opts.mode || 'race',
      playerKartId: kartId, playerDriverId: driverId, upgrades: opts.upgrades || save.upgradesFor(kartId),
      autopilot: !!opts.autopilot, racers: opts.racers, quality: opts.quality, seed: opts.seed ?? ((Math.random() * 1e9) | 0), meta: opts.meta || { kind: 'quick' },
    };
    this.lastOpts = { ...o };
    this.raceMeta = o.meta;
    if (this.race) this._teardownRace();
    try { audio.init(); } catch (e) { /* needs a gesture; fine */ }
    const qs = this.qualityState();
    const quality = { shadows: qs.shadows, shadowSize: this.lowQuality ? Math.min(1024, qs.shadowSize) : qs.shadowSize, particles: qs.particles, ...(o.quality || {}) };
    this.auq.reset();
    const racers = o.racers || this.meta.rosterFor(
      this.meta.playerSpec(kartId, driverId, o.upgrades),
      this.meta.buildRivals({ playerKartId: kartId, playerDriverId: driverId, difficulty: o.difficulty, seed: o.seed }));
    this.screen && this.screens.get(this.screen)?.hide?.(this);
    this.screen = 'race';
    this.race = Race.create({ track: o.track, racers, laps: o.laps, difficulty: o.difficulty, mode: o.mode, autopilot: o.autopilot, input: this.input, quality, seed: o.seed, aspect: window.innerWidth / window.innerHeight, pixelRatio: this.renderer.getPixelRatio() });
    this.race.resize(window.innerWidth, window.innerHeight);
    this.hud = new HUD(this.ui, { onAgain: () => this.restartRace(), onMenu: () => this.endRace('mode'), renderResults: (res, host) => this.renderResults(res, host) });
    this.hud.attach(this.race);
    this.meta.onRaceCreated(this.race, o);
    this.paused = false;
    if (isTouchDevice(this.params)) { this.touch ||= new TouchControls(this.input, this.ui); this.touch.show(); }
    const theme = this.race.theme.id;
    try { audio.playMusic('race_' + theme); } catch (e) { /* ignore */ }
    this._releaseMenuKeys();
    events.emit('screen', { name: 'race', prev: null });
    return this.race;
  }

  restartRace() { return this.startRace(this.lastOpts || {}); }

  endRace(next = 'title', data) {
    this._teardownRace();
    this.screen = null;
    this.showScreen(next, data);
  }

  _teardownRace() {
    // (quitting / restarting from the pause menu must also un-suspend the audio context, or the rest of the session is silent)
    try { audio.setPaused(false); audio.stopAll(); audio.stopMusic(0.3); } catch (e) { /* ignore */ }
    this.touch?.hide();
    this.hud?.dispose(); this.hud = null;
    this.race?.dispose(); this.race = null;
    this.renderer.renderLists.dispose();
    this.paused = false;
    this.screens.get('paused')?.hide?.(this);
  }

  /** What the quality settings resolve to right now: level (auto -> current auto level), shadows, shadow size, particle density, pixel ratio. */
  qualityState() {
    const s = save.settings, level = levelOf(s), P = PRESETS[level];
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    const shadows = this.params.get('shadows') === '0' ? false : !!s.shadows && P.shadows;
    return { level, auto: s.quality === 'auto', name: LEVEL_NAMES[level], shadows, shadowSize: P.shadowSize, particles: P.particles, ratio: this.lowQuality ? 1 : Math.max(0.5, dpr * s.resScale * P.res) };
  }
  _autoDrop(fps) {
    const s = save.settings; if (s.quality !== 'auto') return;
    const i = LEVELS.indexOf(levelOf(s)); if (i < 0 || i >= LEVELS.length - 1) return;
    save.setSetting('autoLevel', LEVELS[i + 1]);
    this.applySettings();
    try { toast(`Frame rate low: graphics set to ${LEVEL_NAMES[LEVELS[i + 1]]} (Auto)`, 'warn'); } catch (e) { /* ignore */ }
    events.emit('quality', { level: LEVELS[i + 1], fps });
  }

  pause() {
    if (!this.race || this.paused) return;
    this.paused = true; try { audio.setPaused(true); } catch (e) { /* ignore */ }
    this.screens.get('paused')?.show?.(this);
  }
  resume() {
    if (!this.paused) return;
    this.paused = false; try { audio.setPaused(false); } catch (e) { /* ignore */ }
    this.screens.get('paused')?.hide?.(this);
    this._last = performance.now();
    this._releaseMenuKeys();
  }
  /** Keys that were used to drive a menu (Enter / Space double as item / drift) must not leak into the race, nor stale edges (R, Esc). */
  _releaseMenuKeys() { this.input.keys.delete('Enter'); this.input.keys.delete('Space'); this.input.clearEdges(); }

  // ---------------------------------------------------------------- main loop
  _loop(now) {
    requestAnimationFrame((t) => this._loop(t));
    const raw = Math.max(0, (now - this._last) / 1000), dt = Math.min(0.25, raw);
    this._last = now;
    this._fpsAcc += dt; this._fpsN++;
    if (this._fpsAcc > 1) { this.fps = Math.round(this._fpsN / this._fpsAcc); this._fpsAcc = 0; this._fpsN = 0; }
    if (this.race) {
      if (this.input.consume('pause') && !this.race.results && !nav.top?.modal) { this.paused ? this.resume() : this.pause(); }   // (menu layers handle Esc themselves)
      this.input.edges.confirm = false;   // Enter/Space double as item/drift keys; don't let them leak to the next screen
      if (!this.paused) {
        if (this.auq.enabled && !document.hidden) this.auq.feed(raw);
        try {
          this.race.update(dt);
          this.hud?.update(dt);
        } catch (e) { console.error('race update failed', e); this.endRace('title'); return; }
      }
      if (this.race) this.race.render(this.renderer);
    } else {
      // menus: live 3D backdrop on the game canvas (see src/ui/menus/backdrop.js)
      this.input.clearEdges();
      if (this.backdrop) { try { this.backdrop.update(dt); this.backdrop.render(this.renderer); } catch (e) { console.error('backdrop failed', e); this.backdrop = null; } }
      else this.renderer.clear();
    }
  }
}

// ---------------------------------------------------------------- testing hooks
function makeDebug(game) {
  return {
    state() {
      return { screen: game.screen, paused: game.paused, fps: game.fps, coins: save.coins, race: game.race ? game.race.getState() : null };
    },
    startQuickRace(opts = {}) { game.startRace(opts); return true; },
    /** Save profile helpers: get() snapshot, reset(), grantCoins(n), set(patch) merges a partial profile (sanitised). */
    save: {
      get() { return save.snapshot(); },
      reset() { save.reset(); game.applySettings(); return save.snapshot(); },
      grantCoins(n = 1000) { return save.addCoins(n, 'debug'); },
      set(patch) { Object.assign(save.state, patch); save.persist(); events.emit('save', { what: 'debug', state: save.state }); return save.snapshot(); },
    },
    /** Menu flow: start a championship / time trial / quick race exactly like the menus do. */
    flow: {
      /** tracks (optional) overrides the cup's race list, e.g. ['coconut_cove','coconut_cove','coconut_cove'] while other tracks are missing. */
      startCup(cupId, difficulty = 'normal', tracks) { const c = game.meta.startCup(cupId, difficulty); if (c && tracks) c.tracks = tracks; if (c) game.meta.startNextCupRace(); return !!c; },
      nextCupRace() { return !!game.meta.startNextCupRace(); },
      startTimeTrial(track) { game.meta.draft.track = track; return !!game.meta.startTimeTrial({ track }); },
      startQuick(track, laps, difficulty = 'normal') { return !!game.meta.startQuick({ track, laps, difficulty }); },
      get cup() { return game.meta.cup; },
      /** Test helper: replace the cup's track list (e.g. to run a 3-race cup before all tracks exist). */
      setCupTracks(list) { if (game.meta.cup) game.meta.cup.tracks = list; return list; },
    },
    setAutopilot(on) { if (game.race) game.race.setAutopilot(!!on); return !!on; },
    /** Fast-forward the simulation without rendering (headless GL is slow). */
    simulate(seconds) { if (game.race) game.race.simulate(seconds); return game.race ? game.race.getState() : null; },
    /** Skip the countdown (testing). */
    skipCountdown() { if (game.race && game.race.phase === 'countdown') game.race.cdRemaining = 0.001; },
    /** Teleport the player's kart to lap distance s (metres), lateral fraction of half-width, with a forward speed (testing). */
    placePlayer(s, lat = 0, speed = 0) {
      const r = game.race; if (!r || !r.player) return false;
      const fr = r.track.frameAt(s), k = r.player.kart, pl = r.track.placement(s, lat * fr.hw);
      k.teleport(pl.pos, pl.heading);
      k.vel.set(Math.sin(pl.heading) * speed, 0, Math.cos(pl.heading) * speed); k.vF = speed;
      const p = r.player; p.dist = Math.floor(p.dist / r.track.length) * r.track.length + fr.s; p.sPrev = fr.s;
      p.cpIndex = 1; while (p.cpIndex < r.track.checkpointCount && r.track.checkpoints[p.cpIndex] <= fr.s) p.cpIndex++;
      r.camera.snap(k); return true;
    },
    /** Items (src/items): racerIndex defaults to the player. ability id optional (forces any of the 8 abilities). */
    giveItem(itemId, racerIndex) { return !!game.race?.items?.debugGive(itemId, racerIndex); },
    useItem(racerIndex) { return !!game.race?.items?.debugUse(racerIndex); },
    useAbility(racerIndex, abilityId) { return !!game.race?.items?.debugAbility(racerIndex, abilityId); },
    /** Quality: state(), set('auto'|'high'|'medium'|'low'), feed(seconds, fps) pushes fake frames through the auto monitor (works under automation). */
    quality: {
      state() { const q = game.qualityState(); return { ...q, setting: save.settings.quality, autoLevel: save.settings.autoLevel, ratio: +game.renderer.getPixelRatio().toFixed(3), shadowMap: game.renderer.shadowMap.enabled, fx: game.race ? { density: game.race.fx.density, enabled: game.race.fx.enabled } : null, sunShadow: game.race ? game.race.env.sun.castShadow : null }; },
      set(v) { save.setSetting('quality', v); game.applySettings(); return this.state(); },
      feed(seconds, fps) { const was = game.auq.enabled; game.auq.enabled = true; const dt = 1 / fps; let drops = 0; for (let t = 0; t < seconds; t += dt) if (game.auq.feed(dt)) drops++; game.auq.enabled = was; return { drops, state: this.state() }; },
    },
    gpu() { const i = game.renderer.info; return { geometries: i.memory.geometries, textures: i.memory.textures, programs: i.programs?.length ?? 0, calls: i.render.calls, triangles: i.render.triangles }; },
    get race() { return game.race; },
    get game() { return game; },
    tracks: TRACK_LIST,
  };
}

const game = new Game();
window.__game = game;

(async function boot() {
  const p = game.params;
  try {
    if (p.get('autostart') === '1') {
      game.startRace({
        track: p.get('track') || 'coconut_cove', laps: Number(p.get('laps')) || undefined, difficulty: p.get('difficulty') || 'normal',
        autopilot: p.get('autopilot') === '1', seed: Number(p.get('seed')) || 1,
      });
    } else game.showScreen(p.get('screen') || 'title');
  } catch (e) { console.error('boot failed', e); }
  game.ready = true;
})();
