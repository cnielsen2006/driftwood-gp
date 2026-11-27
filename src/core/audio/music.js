// Driftwood GP - tune compiler + step sequencer. Works against any AudioContext (live or offline).
//
// createSequencer(c, out, tune, startAt) -> { tick(), scale, active, ... }   (live: call tick() every ~25 ms)
// renderTune(c, out, tune, bars, tempoScale)                                 (offline: schedules everything up front)
// validateTunes() -> string[]                                                (empty = every bar/pattern has the right length)

import { INST, COMP, DRUM, mtof } from './synth.js';
import { TUNES } from './tunes.js';

export const LOOKAHEAD = 0.1;           // seconds scheduled ahead on the audio clock
export const TUNE_BARS = 16;

const PC = { c: 0, d: 2, e: 4, f: 5, g: 7, a: 9, b: 11 };
const QUAL = { '': [0, 4, 7], m: [0, 3, 7], 7: [0, 4, 7, 10], m7: [0, 3, 7, 10], maj7: [0, 4, 7, 11], sus: [0, 5, 7], dim: [0, 3, 6], 5: [0, 7, 12] };
const LV = { x: 1, X: 1.25, g: 0.5 }; // pattern char -> velocity multiplier

function parseNote(s) {
  const m = /^([a-g])(#|b)?(-?\d)$/.exec(s);
  if (!m) return null;
  return 12 * (Number(m[3]) + 1) + PC[m[1]] + (m[2] === '#' ? 1 : m[2] === 'b' ? -1 : 0);
}
function parseChord(sym) {
  const m = /^([A-G])(#|b)?(.*)$/.exec(sym);
  if (!m) return null;
  const q = QUAL[m[3]];
  if (!q) return null;
  const pc = ((PC[m[1].toLowerCase()] + (m[2] === '#' ? 1 : m[2] === 'b' ? -1 : 0)) % 12 + 12) % 12;
  return { pc, q };
}

const cache = new Map();
/** parse a tune once: per-bar chord voicing, bass root and lead events */
function compile(tune) {
  let cp = cache.get(tune);
  if (cp) return cp;
  const errors = [];
  const spb = tune.spb;
  const bars = [];
  for (const sec of ['A', 'B']) {
    const chords = tune.prog[sec].trim().split(/\s+/);
    if (chords.length !== 8) errors.push(`${sec}: prog needs 8 chords`);
    const phrases = tune.lead[sec];
    for (let i = 0; i < 8; i++) {
      const ch = parseChord(chords[i] || 'C') || parseChord('C');
      const root = 53 + (((ch.pc - 53) % 12) + 12) % 12;
      const bassRoot = 33 + (((ch.pc - 33) % 12) + 12) % 12;
      const bar = { sec, chord: ch, voicing: ch.q.map(n => root + n), bassRoot, lead: new Array(spb).fill(null), ext: null };
      bar.ext = [...bar.voicing, ...bar.voicing.map(n => n + 12)];
      const barStr = ((phrases[i >> 1] || '').split('|')[i & 1] || '').trim();
      let step = 0;
      for (const tok of barStr.split(/\s+/).filter(Boolean)) {
        const [n, l] = tok.split(':');
        const len = l ? Number(l) : 1;
        if (n !== 'r') {
          const midi = parseNote(n);
          if (midi == null) errors.push(`${sec} bar ${i + 1}: bad note "${tok}"`);
          else if (step < spb) bar.lead[step] = { midi, len };
        }
        step += len;
      }
      if (step !== spb) errors.push(`${sec} bar ${i + 1}: melody has ${step} steps, expected ${spb}`);
      bars.push(bar);
    }
  }
  for (const sec of ['A', 'B']) {
    for (const lane of ['comp', 'bass', 'arp']) {
      const p = tune[lane] && tune[lane][sec];
      if (typeof p === 'string' && p.length !== spb) errors.push(`${sec} ${lane} pattern length ${p.length} != ${spb}`);
    }
    for (const [lane, p] of Object.entries(tune.drums[sec] || {})) {
      if (!DRUM[lane]) errors.push(`${sec} unknown drum lane ${lane}`);
      if (p.length !== spb) errors.push(`${sec} drum ${lane} length ${p.length} != ${spb}`);
    }
  }
  cp = { bars, errors };
  cache.set(tune, cp);
  return cp;
}

export function validateTunes() {
  const all = [];
  for (const [id, tune] of Object.entries(TUNES)) {
    for (const e of compile(tune).errors) all.push(`${id}: ${e}`);
    const instNames = [tune.leadInst.A, tune.leadInst.B, tune.bass && tune.bass.inst, tune.arp && tune.arp.inst];
    for (const n of instNames) if (n && !INST[n]) all.push(`${id}: unknown instrument ${n}`);
    if (tune.comp && !COMP[tune.comp.inst]) all.push(`${id}: unknown comp ${tune.comp.inst}`);
  }
  return all;
}

export const stepSeconds = tune => 60 / (tune.bpm * 4);

/** schedule everything that happens on global step `g` at audio time `t` (sd = step duration in seconds) */
export function scheduleStep(c, out, tune, g, t, sd) {
  const cp = compile(tune);
  const spb = tune.spb;
  const barIdx = Math.floor(g / spb) % TUNE_BARS, step = g % spb;
  const bar = cp.bars[barIdx], sec = bar.sec, barInSec = barIdx % 8;
  const next = cp.bars[(barIdx + 1) % TUNE_BARS];
  const mix = tune.mix || {};
  const T = t + (step % 2 === 1 ? (tune.swing || 0) * sd : 0);

  // drums
  const dm = mix.drums ?? 0.6, lanes = tune.drums[sec] || {};
  for (const lane in lanes) {
    const ch = lanes[lane][step];
    if (ch && ch !== '.') DRUM[lane](c, out, T, dm * (LV[ch] ?? 1));
  }
  if (barInSec === 7 && tune.fill !== false && step >= spb - 4) {
    DRUM.snare(c, out, T, dm * (0.45 + 0.17 * (step - (spb - 4))));
  }
  if (step === 0 && barInSec === 0 && !(tune.crash === false)) DRUM.crash(c, out, T, dm * 0.8);

  // bass
  const bs = tune.bass && tune.bass[sec];
  if (bs) {
    const ch = bs[step];
    if (ch && ch !== '.') {
      let n = bar.bassRoot;
      if (ch === '5') n += 7; else if (ch === '8') n += 12; else if (ch === '3') n += bar.chord.q[1];
      else if (ch === 'b') n += 10; else if (ch === '2') n += 2; else if (ch === '~') n = next.bassRoot - 1;
      INST[tune.bass.inst](c, out, T, mtof(n), sd * 1.8, (mix.bass ?? 0.8) * (step % 4 === 0 ? 1 : 0.85));
    }
  }

  // chord comping
  const cs = tune.comp && tune.comp[sec];
  if (cs) {
    const ch = cs[step];
    if (ch && ch !== '.') COMP[tune.comp.inst](c, out, T, bar.voicing, sd * 2, (mix.comp ?? 0.5) * (LV[ch] ?? 1));
  }

  // pad (one sustained chord per bar)
  if (step === 0 && tune.pad && tune.pad[sec]) COMP.pad(c, out, T, bar.voicing, sd * spb, mix.pad ?? 0.4);

  // arpeggio
  const ar = tune.arp && tune.arp[sec];
  if (ar) {
    const ch = ar[step];
    if (ch && ch !== '.') {
      const note = bar.ext[Number(ch)];
      if (note != null) INST[tune.arp.inst](c, out, T, mtof(note + (tune.arp.oct || 0)), sd * 1.5, (mix.arp ?? 0.4) * (step % 4 === 0 ? 1 : 0.8));
    }
  }

  // lead
  const ev = bar.lead[step];
  if (ev) {
    const name = typeof tune.leadInst === 'string' ? tune.leadInst : tune.leadInst[sec];
    INST[name](c, out, T, mtof(ev.midi), ev.len * sd * 0.95, (mix.lead ?? 0.7) * (step % 4 === 0 ? 1 : 0.88));
  }
}

/** live sequencer: tick() schedules any steps that fall inside the lookahead window */
export function createSequencer(c, out, tune, startAt) {
  const s = {
    tune, g: 0, next: startAt, scale: 1, active: true,
    tick(lookahead = LOOKAHEAD) {
      if (!s.active) return;
      const now = c.currentTime;
      if (s.next < now - 0.25) s.next = now + 0.03; // fell behind (tab throttled): resync instead of bursting
      const base = stepSeconds(tune);
      while (s.next < now + lookahead) {
        const sd = base / s.scale;
        try { scheduleStep(c, out, tune, s.g, s.next, sd); } catch (e) { /* never let a bad note kill the clock */ }
        s.next += sd;
        s.g++;
      }
    },
  };
  return s;
}

/** offline: schedule `bars` bars from t=0. Returns the rendered length in seconds. */
export function renderTune(c, out, tune, bars = TUNE_BARS, tempoScale = 1) {
  const sd = stepSeconds(tune) / tempoScale;
  const steps = bars * tune.spb;
  for (let g = 0; g < steps; g++) scheduleStep(c, out, tune, g, 0.02 + g * sd, sd);
  return steps * sd;
}
