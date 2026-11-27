// Registers every menu screen with the game and wires the 3D backdrop + settings.
//   registerMenus(game)  -> sets game.meta, game.backdrop (lazy), game.setMenuBackdrop(cfg), game.applySettings(), game.renderResults
// Screens: title, mode, settings, tracks (quick / time trial), select, garage, cups, difficulty, cupIntro, cupStandings, cupPodium, paused.
import { save } from '../../core/save.js';
import { audio } from '../../core/audio.js';
import { Meta } from './flow.js';
import { Backdrop } from './backdrop.js';
import { portraits } from './portraits.js';
import { KARTS } from '../../data/karts.js';
import { DRIVERS } from '../../data/drivers.js';
import { registerTitle } from './title.js';
import { registerSettings } from './settings.js';
import { registerTracks } from './tracks.js';
import { registerGarage } from './garage.js';
import { registerChampionship } from './championship.js';
import { renderResults } from './results.js';
import { nav } from './nav.js';

export function registerMenus(game) {
  game.meta = new Meta(game);
  portraits.init(game.renderer);
  nav.start();

  game.setMenuBackdrop = (cfg0 = {}) => {
    const portrait = window.innerHeight > window.innerWidth * 1.05, cfg = portrait && cfg0.portrait ? { ...cfg0, ...cfg0.portrait } : cfg0;
    const bd = game.backdrop || (game.backdrop = new Backdrop(game));
    bd.show(cfg.mode || 'diorama'); bd.setHero(cfg.hero !== false);
    bd.slot = cfg.slot || null;
    if (cfg.mode !== 'podium') {
      const [k, d] = Array.isArray(cfg.kart) ? cfg.kart : [save.selectedKart, save.selectedDriver];
      bd.setKart(k, d);
    }
    bd.setView({ x: cfg.x ?? 0.5, y: cfg.y ?? 0.5, zoom: cfg.zoom ?? 1, focus: cfg.focus || 'kart' });
    bd.setShadows(game.renderer.shadowMap.enabled);
  };

  game.applySettings = () => {
    const s = save.settings, q = game.qualityState();
    try { audio.setVolumes({ master: s.master, music: s.music, sfx: s.sfx }); } catch (e) { /* ignore */ }
    const r = game.renderer;
    if (Math.abs(r.getPixelRatio() - q.ratio) > 1e-3) { r.setPixelRatio(q.ratio); r.setSize(window.innerWidth, window.innerHeight, false); game.race?.resize(window.innerWidth, window.innerHeight); }
    if (r.shadowMap.enabled !== q.shadows) { r.shadowMap.enabled = q.shadows; r.shadowMap.needsUpdate = true; game.backdrop?.refreshMaterials(); }
    game.backdrop?.setShadows(q.shadows);
    game.race?.applyQuality({ shadows: q.shadows, shadowSize: game.lowQuality ? Math.min(1024, q.shadowSize) : q.shadowSize, particles: q.particles });
    if (game.race) game.race.opts.pixelRatio = r.getPixelRatio();
    game.auq.enabled = s.quality === 'auto' && (!navigator.webdriver || game.params.get('aqtest') === '1');
  };

  game.renderResults = (res, host) => renderResults(game, res, host);

  registerTitle(game);
  registerSettings(game);
  registerTracks(game);
  registerGarage(game);
  registerChampionship(game);

  // warm the card portraits one per idle slice so opening the garage is instant
  const todo = [...KARTS.map(k => () => portraits.kart(k.id, save.selectedDriver)), ...DRIVERS.map(d => () => portraits.driver(d.id))];
  const step = () => { const f = todo.shift(); if (!f) return; try { f(); } catch (e) { /* ignore */ } setTimeout(step, 40); };
  setTimeout(step, 600);
  game.applySettings();
}
