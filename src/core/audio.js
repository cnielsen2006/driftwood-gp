// Driftwood GP audio engine - everything is synthesised with WebAudio (no audio files).
// Everything is safe to call before init() / without a user gesture (calls are simply ignored). Nothing here throws.
//
// audio.init()                      create the AudioContext (call from a user gesture); idempotent
// audio.setVolumes({ master, music, sfx })   each 0..1
// audio.playMusic(id)               ids: MUSIC_IDS. Crossfades from whatever is playing. Same id = no-op.
// audio.stopMusic(fadeSeconds = 0.8)
// audio.sfx(name, { volume = 1, pan = 0, rate = 1 } = {})   one-shot; names: SFX_NAMES
// audio.createEngine()  -> { update({ rpm, load, volume = 1, pan = 0 }), stop() }   rpm/load are 0..1
// audio.createLoop(name) -> { update({ volume, pan = 0, rate = 1 }), stop() }       names: LOOP_NAMES
// audio.setPaused(bool)             suspend/resume everything (pause menu)
// audio.stopAll()                   kill all engines/loops/sfx (leaving a race)
//
// Additions (optional, appended):
// audio.setMusicTempoScale(scale)   speed the current tune (e.g. 1.12 on the final lap); reset to 1 when another tune starts
// audio.debugState()                { contextState, activeVoices, engines, loops, music, tempoScale, muted }
//
// Notes: engines and loops are silent until their first update() call. `?mute=1` forces master volume to 0.
// Code layout: audio/synth.js (instruments, sfx, engine, loops, mixer), audio/tunes.js (data), audio/music.js (sequencer).

import { buildMixer, playSfxVoice, SFX, buildEngine, buildLoop } from './audio/synth.js';
import { TUNES } from './audio/tunes.js';
import { createSequencer, LOOKAHEAD } from './audio/music.js';

export const MUSIC_IDS = ['menu', 'race_beach', 'race_jungle', 'race_volcano', 'race_night', 'race_ice', 'race_reef', 'results'];
export const SFX_NAMES = [
  'ui_move', 'ui_select', 'ui_back', 'ui_buy', 'ui_error',
  'count_beep', 'count_go', 'lap', 'final_lap', 'finish', 'position_up', 'position_down',
  'coin', 'item_box', 'item_roll', 'item_ready',
  'boost', 'mini_turbo', 'boost_pad', 'jump', 'land',
  'bump', 'wall_hit', 'spinout', 'splash',
  'fire_shot', 'explosion', 'zap', 'shield_up', 'shield_pop', 'drop_trap', 'squish', 'horn', 'whoosh', 'bird', 'wave', 'ink', 'ghost', 'magnet',
];
export const LOOP_NAMES = ['skid', 'offroad', 'boost_flame', 'wind'];

const MAX_VOICES = 24;
const SAME_SFX_GAP = 0.04;      // seconds between identical one-shots
const TICK_MS = 25;
const MUTE = (() => { try { return typeof location !== 'undefined' && /(?:^|[?&])mute=1(?:&|$)/.test(location.search || ''); } catch (e) { return false; } })();

const noopHandle = () => ({ update() {}, stop() {} });
const warned = new Set();
function warnOnce(kind, name) {
  const k = kind + ':' + String(name);
  if (warned.has(k)) return;
  warned.add(k);
  try { console.warn(`[audio] unknown ${kind} "${String(name)}" ignored`); } catch (e) { /* ignore */ }
}
const num = (x, d) => (typeof x === 'number' && isFinite(x) ? x : d);
const clamp01 = x => (x < 0 ? 0 : x > 1 ? 1 : x);

let ctx = null, mix = null, paused = false, failed = false;
let vols = { master: 0.8, music: 0.6, sfx: 0.9 };
let voices = [];                // { node, tail, end, name }
const lastPlayed = new Map();   // sfx name -> ctx time
const engines = new Set(), loops = new Set();
let timer = null, current = null, fading = [], tempoScale = 1, lastResume = 0;

function applyVolumes(smooth = true) {
  if (!ctx || !mix) return;
  const t = ctx.currentTime, tc = smooth ? 0.04 : 0.001;
  mix.master.gain.setTargetAtTime(MUTE ? 0 : vols.master, t, tc);
  mix.music.gain.setTargetAtTime(vols.music, t, tc);
  mix.sfx.gain.setTargetAtTime(vols.sfx, t, tc);
}

function killVoice(v) {
  try {
    const t = ctx.currentTime;
    v.node.gain.cancelScheduledValues(t);
    v.node.gain.setTargetAtTime(0, t, 0.008);
    setTimeout(() => { try { v.node.disconnect(); v.tail.disconnect(); } catch (e) { /* ignore */ } }, 80);
  } catch (e) { /* ignore */ }
}

function pruneVoices() {
  const now = ctx.currentTime;
  voices = voices.filter(v => v.end > now);
}

function tickAll() {
  if (!ctx) return;
  const look = typeof document !== 'undefined' && document.hidden ? 1.5 : LOOKAHEAD; // background tabs throttle timers
  if (current) current.seq.tick(look);
  if (!current) stopTimer();
}
function startTimer() { if (!timer) timer = setInterval(tickAll, TICK_MS); }
function stopTimer() { if (timer) { clearInterval(timer); timer = null; } }

function fadeOutTrack(tr, seconds) {
  if (!tr) return;
  tr.seq.active = false;
  const t = ctx.currentTime;
  tr.gain.gain.cancelScheduledValues(t);
  tr.gain.gain.setTargetAtTime(0, t, Math.max(0.02, seconds / 4));
  fading.push(tr);
  setTimeout(() => {
    try { tr.gain.disconnect(); } catch (e) { /* ignore */ }
    fading = fading.filter(x => x !== tr);
  }, (seconds + 1.5) * 1000);
}

function guard(fn, fallback) {
  return function (...args) {
    try { return fn.apply(this, args); } catch (e) {
      if (!failed) { failed = true; try { console.warn('[audio] error (audio disabled for this call):', e && e.message); } catch (e2) { /* ignore */ } }
      return typeof fallback === 'function' ? fallback() : fallback;
    }
  };
}

export const audio = {
  init: guard(function init() {
    if (ctx) {
      if (!paused && ctx.state !== 'running') ctx.resume().catch(() => {});
      return;
    }
    const AC = typeof window !== 'undefined' && (window.AudioContext || window.webkitAudioContext);
    if (!AC) return;
    ctx = new AC({ latencyHint: 'interactive' });
    mix = buildMixer(ctx, vols);
    applyVolumes(false);
    if (ctx.state !== 'running') ctx.resume().catch(() => {});
  }),

  setVolumes: guard(function setVolumes(v) {
    if (!v || typeof v !== 'object') return;
    if (v.master != null) vols.master = clamp01(num(v.master, vols.master));
    if (v.music != null) vols.music = clamp01(num(v.music, vols.music));
    if (v.sfx != null) vols.sfx = clamp01(num(v.sfx, vols.sfx));
    applyVolumes();
  }),

  playMusic: guard(function playMusic(id) {
    if (!ctx) return;
    const tune = TUNES[id];
    if (!tune || !MUSIC_IDS.includes(id)) { warnOnce('music id', id); return; }
    if (current && current.id === id) return;
    const now = ctx.currentTime;
    if (current) fadeOutTrack(current, 1.0);
    const gain = ctx.createGain();
    gain.gain.setValueAtTime(0.0001, now);
    gain.gain.linearRampToValueAtTime(tune.vol ?? 1, now + 0.8);
    gain.connect(mix.music);
    tempoScale = 1;
    current = { id, tune, gain, seq: createSequencer(ctx, gain, tune, now + 0.06) };
    current.seq.tick(LOOKAHEAD);
    startTimer();
  }),

  stopMusic: guard(function stopMusic(fadeSeconds = 0.8) {
    if (!ctx || !current) return;
    fadeOutTrack(current, Math.max(0.02, num(fadeSeconds, 0.8)));
    current = null;
    stopTimer();
  }),

  /** optional: speed the current tune. 1 = normal, 1.12 = final lap. Reset to 1 whenever a different tune starts. */
  setMusicTempoScale: guard(function setMusicTempoScale(scale) {
    tempoScale = Math.min(2, Math.max(0.5, num(scale, 1)));
    if (current) current.seq.scale = tempoScale;
  }),

  sfx: guard(function sfx(name, opts) {
    if (!ctx) return;
    if (!SFX[name]) { warnOnce('sfx', name); return; }
    if (paused) return;
    const now = ctx.currentTime;
    if (ctx.state !== 'running' && now - lastResume > 0.5) { lastResume = now; ctx.resume().catch(() => {}); }
    const prev = lastPlayed.get(name);
    if (prev !== undefined && now - prev < SAME_SFX_GAP && now >= prev) return;
    lastPlayed.set(name, now);
    pruneVoices();
    while (voices.length >= MAX_VOICES) killVoice(voices.shift());
    const v = playSfxVoice(ctx, mix.sfx, name, opts, now + 0.005);
    if (!v) return;
    v.name = name;
    voices.push(v);
    setTimeout(() => { try { v.node.disconnect(); v.tail.disconnect(); } catch (e) { /* ignore */ } }, (v.end - now + 0.3) * 1000);
  }),

  createEngine: guard(function createEngine() {
    if (!ctx) return noopHandle();
    const eng = buildEngine(ctx, mix.sfx);
    let dead = false;
    const h = {
      update: guard(function (p) { if (!dead) eng.update(p); }),
      stop: guard(function () { if (dead) return; dead = true; engines.delete(h); eng.stop(); }),
    };
    engines.add(h);
    return h;
  }, noopHandle),

  createLoop: guard(function createLoop(name) {
    if (!ctx) return noopHandle();
    if (!LOOP_NAMES.includes(name)) { warnOnce('loop', name); return noopHandle(); }
    const lp = buildLoop(ctx, mix.sfx, name);
    let dead = false;
    const h = {
      update: guard(function (p) { if (!dead) lp.update(p); }),
      stop: guard(function () { if (dead) return; dead = true; loops.delete(h); lp.stop(); }),
    };
    loops.add(h);
    return h;
  }, noopHandle),

  setPaused: guard(function setPaused(p) {
    paused = !!p;
    if (!ctx) return;
    if (paused) { if (ctx.state === 'running') ctx.suspend().catch(() => {}); }
    else if (ctx.state !== 'running') ctx.resume().catch(() => {});
  }),

  stopAll: guard(function stopAll() {
    for (const h of [...engines]) h.stop();
    for (const h of [...loops]) h.stop();
    if (ctx) { for (const v of voices) killVoice(v); }
    voices = [];
    lastPlayed.clear();
  }),

  debugState: guard(function debugState() {
    let active = 0;
    if (ctx) { const now = ctx.currentTime; active = voices.filter(v => v.end > now).length; }
    return {
      contextState: ctx ? ctx.state : 'none',
      activeVoices: active,
      engines: engines.size,
      loops: loops.size,
      music: current ? current.id : null,
      tempoScale,
      muted: MUTE,
      masterGain: mix ? +mix.master.gain.value.toFixed(3) : null,
      time: ctx ? ctx.currentTime : 0,
    };
  }, () => ({ contextState: 'error', activeVoices: 0 })),
};
