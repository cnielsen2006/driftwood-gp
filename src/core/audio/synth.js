// Driftwood GP - WebAudio synthesis kit. Everything here takes an explicit (AudioContext | OfflineAudioContext)
// plus an output node and a start time, so the same code runs live and in offline renders (see tools/audiotest.html).
//
// Exports: mtof, buildMixer, INST (melodic voices), COMP (chord voices), DRUM, SFX (one-shot recipes), SFX_TRIM,
//          playSfxVoice, buildEngine, buildLoop.

const EPS = 0.0001;
const clamp = (x, a, b) => (x < a ? a : x > b ? b : x);
const num = (x, d) => (typeof x === 'number' && isFinite(x) ? x : d);
export const mtof = m => 440 * Math.pow(2, (m - 69) / 12);

// ---------------------------------------------------------------------------------------------- basics
const noiseCache = new WeakMap();
function getNoise(c) {
  let b = noiseCache.get(c);
  if (!b) {
    const len = Math.floor(c.sampleRate * 2);
    b = c.createBuffer(1, len, c.sampleRate);
    const d = b.getChannelData(0);
    for (let i = 0; i < len; i++) d[i] = Math.random() * 2 - 1;
    noiseCache.set(c, b);
  }
  return b;
}
function noiseSrc(c, t, dur) {
  const s = c.createBufferSource();
  s.buffer = getNoise(c);
  s.loop = true;
  s.start(t, Math.random() * 1.5);
  s.stop(t + dur);
  return s;
}
function gainNode(c, out, v = 1) {
  const g = c.createGain();
  g.gain.value = v;
  if (out) g.connect(out);
  return g;
}
function osc(c, type, f, t0, t1) {
  const o = c.createOscillator();
  o.type = type;
  o.frequency.value = f;
  o.start(t0);
  o.stop(t1);
  return o;
}
function filt(c, type, f, q = 0.7) {
  const n = c.createBiquadFilter();
  n.type = type;
  n.frequency.value = f;
  n.Q.value = q;
  return n;
}
/** percussive envelope: fast attack, exponential decay */
function perc(p, t, peak, decay, a = 0.003) {
  p.setValueAtTime(EPS, t);
  p.linearRampToValueAtTime(Math.max(peak, EPS * 2), t + a);
  p.exponentialRampToValueAtTime(EPS, t + a + decay);
}
/** gated envelope: attack, hold, exponential release */
function gate(p, t, peak, a, dur, r = 0.05) {
  a = Math.min(a, dur * 0.5);
  p.setValueAtTime(EPS, t);
  p.linearRampToValueAtTime(Math.max(peak, EPS * 2), t + a);
  p.setValueAtTime(Math.max(peak, EPS * 2), t + dur);
  p.exponentialRampToValueAtTime(EPS, t + dur + r);
}

// ---------------------------------------------------------------------------------------------- primitives for sfx
/** o: { type, f, f2, gd, dur, vol, a, env:'perc'|'gate', r, lp, q, vib:[hz, depthHz] } */
export function tone(c, out, t, o) {
  const a = o.a ?? 0.003, dur = o.dur, vol = o.vol ?? 0.4;
  const end = t + (o.env === 'gate' ? dur + (o.r ?? 0.05) : a + dur) + 0.03;
  const os = c.createOscillator();
  os.type = o.type || 'sine';
  os.frequency.setValueAtTime(o.f, t);
  if (o.f2) os.frequency.exponentialRampToValueAtTime(o.f2, t + (o.gd ?? dur) + a);
  const g = c.createGain();
  if (o.env === 'gate') gate(g.gain, t, vol, a, dur, o.r ?? 0.05); else perc(g.gain, t, vol, dur, a);
  if (o.lp) { const f = filt(c, 'lowpass', o.lp, o.q ?? 0.7); os.connect(f); f.connect(g); } else os.connect(g);
  g.connect(out);
  if (o.vib) {
    const l = osc(c, 'sine', o.vib[0], t, end);
    const lg = gainNode(c, null, o.vib[1]);
    l.connect(lg); lg.connect(os.frequency);
  }
  os.start(t); os.stop(end);
}
/** two-operator FM bell/pluck. o: { fc, ratio, idx, idx2, dur, vol, a, type } */
export function fm(c, out, t, o) {
  const a = o.a ?? 0.002, dur = o.dur, fc = o.fc, mf = fc * (o.ratio ?? 2);
  const end = t + a + dur + 0.03;
  const car = osc(c, o.type || 'sine', fc, t, end);
  const mod = osc(c, 'sine', mf, t, end);
  const mg = c.createGain();
  mg.gain.setValueAtTime((o.idx ?? 2) * mf, t);
  mg.gain.exponentialRampToValueAtTime(Math.max((o.idx2 ?? 0.1) * mf, 1), t + dur * 0.8);
  mod.connect(mg); mg.connect(car.frequency);
  const g = c.createGain();
  perc(g.gain, t, o.vol ?? 0.3, dur, a);
  car.connect(g); g.connect(out);
}
/** filtered noise burst. o: { dur, vol, type, f, f2, q, a } */
export function nburst(c, out, t, o) {
  const dur = o.dur, a = o.a ?? 0.002;
  const s = noiseSrc(c, t, dur + a + 0.05);
  const f = filt(c, o.type || 'bandpass', o.f ?? 2000, o.q ?? 1);
  if (o.f2) f.frequency.exponentialRampToValueAtTime(o.f2, t + dur + a);
  const g = c.createGain();
  perc(g.gain, t, o.vol ?? 0.4, dur, a);
  s.connect(f); f.connect(g); g.connect(out);
}

// ---------------------------------------------------------------------------------------------- mixer
function makeImpulse(c, seconds, decay) {
  const len = Math.floor(c.sampleRate * seconds);
  const b = c.createBuffer(2, len, c.sampleRate);
  for (let ch = 0; ch < 2; ch++) {
    const d = b.getChannelData(ch);
    for (let i = 0; i < len; i++) d[i] = (Math.random() * 2 - 1) * Math.pow(1 - i / len, decay);
  }
  return b;
}
/**
 * master -> comp (gentle) -> limiter -> destination, with music and sfx buses and a small shared reverb send.
 * Returns { master, music, sfx, comp, limiter }.
 */
export function buildMixer(c, vols = {}) {
  const master = gainNode(c, null, vols.master ?? 0.8);
  const comp = c.createDynamicsCompressor();
  comp.threshold.value = -14; comp.knee.value = 14; comp.ratio.value = 3; comp.attack.value = 0.006; comp.release.value = 0.2;
  const limiter = c.createDynamicsCompressor();
  limiter.threshold.value = -5; limiter.knee.value = 0; limiter.ratio.value = 20; limiter.attack.value = 0.001; limiter.release.value = 0.09;
  master.connect(comp); comp.connect(limiter); limiter.connect(c.destination);
  const music = gainNode(c, master, vols.music ?? 0.6);
  const sfx = gainNode(c, master, vols.sfx ?? 0.9);
  const verb = c.createConvolver();
  verb.buffer = makeImpulse(c, 1.3, 3.2);
  const ret = gainNode(c, master, 0.5);
  verb.connect(ret);
  const mSend = gainNode(c, verb, 0.2); music.connect(mSend);
  const sSend = gainNode(c, verb, 0.1); sfx.connect(sSend);
  return { master, music, sfx, comp, limiter };
}

// ---------------------------------------------------------------------------------------------- melodic instruments
// signature: (c, out, t, freq, dur, vel)
/** detuned saw voice with filter envelope; the base for lead/brass/fiddle/reed */
function sawVoice(c, out, t, f, dur, v, o) {
  const r = o.r ?? 0.08, end = t + dur + r + 0.03;
  const lp = filt(c, 'lowpass', Math.min(f * o.lpA, 9000), o.q ?? 1);
  lp.frequency.setValueAtTime(Math.min(f * o.lpA, 9000), t);
  lp.frequency.exponentialRampToValueAtTime(Math.min(f * o.lpB, 9000), t + (o.fa ?? 0.12));
  const g = c.createGain();
  gate(g.gain, t, v * (o.gain ?? 0.3), o.a ?? 0.01, dur, r);
  const det = o.det ?? 6;
  const a = osc(c, 'sawtooth', f, t, end), b = osc(c, 'sawtooth', f, t, end);
  a.detune.value = det; b.detune.value = -det;
  a.connect(lp); b.connect(lp);
  if (o.sq) { const s = osc(c, 'square', f, t, end); const sg = gainNode(c, lp, o.sq); s.connect(sg); }
  lp.connect(g); g.connect(out);
  if (o.vib) {
    const l = osc(c, 'sine', o.vibHz ?? 5.5, t, end);
    const lg = gainNode(c, null, f * o.vib);
    l.connect(lg); lg.connect(a.frequency); lg.connect(b.frequency);
  }
}

export const INST = {
  /** ukulele-ish nylon pluck */
  pluck(c, out, t, f, dur, v) {
    const lp = filt(c, 'lowpass', Math.min(f * 7, 5000), 0.8);
    lp.frequency.setValueAtTime(Math.min(f * 7, 5000), t);
    lp.frequency.exponentialRampToValueAtTime(f * 1.6, t + 0.22);
    const g = c.createGain(); perc(g.gain, t, v * 0.42, 0.34, 0.002);
    const a = osc(c, 'sawtooth', f, t, t + 0.42), b = osc(c, 'triangle', f, t, t + 0.42);
    a.connect(lp); b.connect(lp); lp.connect(g); g.connect(out);
  },
  marimba(c, out, t, f, dur, v) {
    const dec = clamp(0.95 - f / 1700, 0.16, 0.6);
    const g = c.createGain(); perc(g.gain, t, v * 0.5, dec, 0.002);
    osc(c, 'sine', f, t, t + dec + 0.05).connect(g);
    const g2 = c.createGain(); perc(g2.gain, t, v * 0.2, 0.07, 0.001);
    osc(c, 'sine', f * 4, t, t + 0.1).connect(g2);
    g.connect(out); g2.connect(out);
  },
  steel(c, out, t, f, dur, v) {
    fm(c, out, t, { fc: f, ratio: 2, idx: 1.5, idx2: 0.2, dur: clamp(dur * 1.1 + 0.25, 0.3, 0.7), vol: v * 0.42, a: 0.004 });
    const g = c.createGain(); perc(g.gain, t, v * 0.12, 0.25, 0.004);
    osc(c, 'sine', f * 3, t, t + 0.3).connect(g); g.connect(out);
  },
  flute(c, out, t, f, dur, v) {
    const end = t + dur + 0.14;
    const g = c.createGain(); gate(g.gain, t, v * 0.34, 0.05, dur, 0.1);
    const a = osc(c, 'sine', f, t, end), b = osc(c, 'triangle', f, t, end);
    const bg = gainNode(c, g, 0.22); a.connect(g); b.connect(bg);
    const l = osc(c, 'sine', 5.1, t, end), lg = gainNode(c, null, f * 0.006);
    l.connect(lg); lg.connect(a.frequency); lg.connect(b.frequency);
    g.connect(out);
    const ns = noiseSrc(c, t, dur + 0.15), bp = filt(c, 'bandpass', f * 2, 2.5), ng = c.createGain();
    perc(ng.gain, t, v * 0.05, Math.min(dur, 0.5), 0.03);
    ns.connect(bp); bp.connect(ng); ng.connect(out);
  },
  bell(c, out, t, f, dur, v) {
    fm(c, out, t, { fc: f, ratio: 3.5, idx: 2.2, idx2: 0.08, dur: 1.0, vol: v * 0.3, a: 0.001 });
    const g = c.createGain(); perc(g.gain, t, v * 0.1, 0.7, 0.001);
    osc(c, 'sine', f * 2, t, t + 0.8).connect(g); g.connect(out);
  },
  glass(c, out, t, f, dur, v) {
    fm(c, out, t, { fc: f, ratio: 4.01, idx: 1.4, idx2: 0.05, dur: 0.7, vol: v * 0.28, a: 0.001 });
    const g = c.createGain(); perc(g.gain, t, v * 0.12, 0.4, 0.001);
    osc(c, 'triangle', f, t, t + 0.5).connect(g); g.connect(out);
  },
  lead: (c, out, t, f, d, v) => sawVoice(c, out, t, f, d, v, { det: 8, lpA: 9, lpB: 3.5, fa: 0.2, a: 0.008, r: 0.12, q: 3, gain: 0.26 }),
  grit: (c, out, t, f, d, v) => sawVoice(c, out, t, f, d, v, { det: 14, lpA: 8, lpB: 3, fa: 0.15, a: 0.005, r: 0.08, q: 5, sq: 0.4, gain: 0.22 }),
  brass: (c, out, t, f, d, v) => sawVoice(c, out, t, f, d, v, { det: 5, lpA: 2, lpB: 6, fa: 0.07, a: 0.035, r: 0.1, q: 1.2, sq: 0.25, gain: 0.24 }),
  fiddle: (c, out, t, f, d, v) => sawVoice(c, out, t, f, d, v, { det: 3, lpA: 5, lpB: 5, a: 0.05, r: 0.1, q: 0.8, vib: 0.005, vibHz: 5.8, gain: 0.26 }),
  reed: (c, out, t, f, d, v) => sawVoice(c, out, t, f, d, v, { det: 12, lpA: 6, lpB: 5, a: 0.02, r: 0.07, q: 1.5, sq: 0.5, vib: 0.003, vibHz: 6.2, gain: 0.22 }),
  arpy(c, out, t, f, dur, v) {
    const lp = filt(c, 'lowpass', Math.min(f * 7, 7000), 2);
    lp.frequency.setValueAtTime(Math.min(f * 7, 7000), t);
    lp.frequency.exponentialRampToValueAtTime(f * 1.5, t + 0.14);
    const g = c.createGain(); perc(g.gain, t, v * 0.3, 0.18, 0.002);
    const a = osc(c, 'sawtooth', f, t, t + 0.25); a.detune.value = 7;
    const b = osc(c, 'square', f, t, t + 0.25); b.detune.value = -7;
    a.connect(lp); b.connect(lp); lp.connect(g); g.connect(out);
  },
  // ---- basses
  sub(c, out, t, f, dur, v) {
    const g = c.createGain(); gate(g.gain, t, v * 0.6, 0.008, Math.max(dur, 0.1), 0.08);
    const end = t + Math.max(dur, 0.1) + 0.12;
    osc(c, 'sine', f, t, end).connect(g);
    const g2 = gainNode(c, g, 0.25); osc(c, 'triangle', f * 2, t, end).connect(g2);
    g.connect(out);
  },
  upright(c, out, t, f, dur, v) {
    const lp = filt(c, 'lowpass', f * 8, 0.8);
    lp.frequency.setValueAtTime(f * 9, t); lp.frequency.exponentialRampToValueAtTime(f * 2.5, t + 0.2);
    const g = c.createGain(); perc(g.gain, t, v * 0.7, 0.4, 0.004);
    osc(c, 'triangle', f, t, t + 0.5).connect(lp);
    const s = osc(c, 'sine', f, t, t + 0.5); s.connect(lp);
    lp.connect(g); g.connect(out);
  },
  growl(c, out, t, f, dur, v) {
    const lp = filt(c, 'lowpass', f * 10, 5);
    lp.frequency.setValueAtTime(f * 12, t); lp.frequency.exponentialRampToValueAtTime(f * 3, t + 0.14);
    const d = Math.max(dur, 0.08), end = t + d + 0.1;
    const g = c.createGain(); gate(g.gain, t, v * 0.42, 0.004, d, 0.06);
    osc(c, 'sawtooth', f, t, end).connect(lp);
    const sq = osc(c, 'square', f * 0.5, t, end); const sg = gainNode(c, lp, 0.8); sq.connect(sg);
    lp.connect(g); g.connect(out);
  },
  synbass(c, out, t, f, dur, v) {
    const lp = filt(c, 'lowpass', f * 8, 3);
    lp.frequency.setValueAtTime(f * 10, t); lp.frequency.exponentialRampToValueAtTime(f * 2.5, t + 0.16);
    const d = Math.max(dur, 0.1), end = t + d + 0.1;
    const g = c.createGain(); gate(g.gain, t, v * 0.5, 0.005, d, 0.07);
    const a = osc(c, 'sawtooth', f, t, end); a.detune.value = 6;
    a.connect(lp);
    const s = osc(c, 'sine', f, t, end); const sg = gainNode(c, g, 0.6); s.connect(sg);
    lp.connect(g); g.connect(out);
  },
};

// ---------------------------------------------------------------------------------------------- chord voices
// signature: (c, out, t, notes[midi], dur, vel)
export const COMP = {
  uke(c, out, t, notes, dur, v) {
    notes.forEach((n, i) => INST.pluck(c, out, t + i * 0.007, mtof(n), 0.3, v * (0.75 + 0.1 * i)));
  },
  stab(c, out, t, notes, dur, v) {
    const lp = filt(c, 'lowpass', 2600, 1.5);
    lp.frequency.setValueAtTime(3000, t); lp.frequency.exponentialRampToValueAtTime(500, t + 0.2);
    const g = c.createGain(); perc(g.gain, t, v * 0.16, 0.2, 0.004);
    notes.forEach(n => {
      const f = mtof(n);
      const a = osc(c, 'sawtooth', f, t, t + 0.3); a.detune.value = 9;
      const b = osc(c, 'sawtooth', f, t, t + 0.3); b.detune.value = -9;
      a.connect(lp); b.connect(lp);
    });
    lp.connect(g); g.connect(out);
  },
  organ(c, out, t, notes, dur, v) {
    const d = Math.min(dur, 0.22);
    const g = c.createGain(); gate(g.gain, t, v * 0.1, 0.006, d, 0.04);
    const lp = filt(c, 'lowpass', 4200, 0.6); lp.connect(g); g.connect(out);
    notes.forEach(n => {
      const f = mtof(n), end = t + d + 0.08;
      osc(c, 'square', f, t, end).connect(lp);
      const h = gainNode(c, lp, 0.45); osc(c, 'sine', f * 2, t, end).connect(h);
      const h3 = gainNode(c, lp, 0.25); osc(c, 'sine', f * 3, t, end).connect(h3);
    });
  },
  reedhit(c, out, t, notes, dur, v) {
    const d = Math.min(dur, 0.16);
    const lp = filt(c, 'lowpass', 2200, 1);
    const g = c.createGain(); gate(g.gain, t, v * 0.15, 0.012, d, 0.05);
    lp.connect(g); g.connect(out);
    notes.forEach(n => {
      const f = mtof(n), end = t + d + 0.09;
      const a = osc(c, 'sawtooth', f, t, end); a.detune.value = 10;
      const b = osc(c, 'square', f, t, end); b.detune.value = -10;
      a.connect(lp); const bg = gainNode(c, lp, 0.5); b.connect(bg);
    });
  },
  /** sustained pad, played once per bar */
  pad(c, out, t, notes, dur, v) {
    const end = t + dur + 0.6;
    const lp = filt(c, 'lowpass', 1300, 0.6);
    const g = c.createGain();
    const peak = v * 0.2 / Math.sqrt(notes.length);
    g.gain.setValueAtTime(EPS, t);
    g.gain.linearRampToValueAtTime(peak, t + Math.min(0.3, dur * 0.4));
    g.gain.setValueAtTime(peak, t + dur * 0.9);
    g.gain.exponentialRampToValueAtTime(EPS, end - 0.02);
    notes.forEach(n => {
      const f = mtof(n);
      const a = osc(c, 'sawtooth', f, t, end); a.detune.value = 8;
      const b = osc(c, 'triangle', f, t, end); b.detune.value = -6;
      const ag = gainNode(c, lp, 0.5); a.connect(ag); b.connect(lp);
    });
    lp.connect(g); g.connect(out);
  },
};

// ---------------------------------------------------------------------------------------------- drums
// signature: (c, out, t, vel)
export const DRUM = {
  kick(c, out, t, v) {
    const o = c.createOscillator(); o.type = 'sine';
    o.frequency.setValueAtTime(155, t); o.frequency.exponentialRampToValueAtTime(46, t + 0.12);
    const g = c.createGain(); perc(g.gain, t, v * 0.95, 0.3, 0.002);
    o.connect(g); g.connect(out); o.start(t); o.stop(t + 0.36);
    nburst(c, out, t, { dur: 0.02, vol: v * 0.2, type: 'highpass', f: 2500 });
  },
  kicks(c, out, t, v) { // soft, rounder
    const o = c.createOscillator(); o.type = 'sine';
    o.frequency.setValueAtTime(115, t); o.frequency.exponentialRampToValueAtTime(52, t + 0.1);
    const g = c.createGain(); perc(g.gain, t, v * 0.8, 0.22, 0.003);
    o.connect(g); g.connect(out); o.start(t); o.stop(t + 0.28);
  },
  snare(c, out, t, v) {
    nburst(c, out, t, { dur: 0.17, vol: v * 0.5, type: 'highpass', f: 1400, q: 0.7 });
    const o = c.createOscillator(); o.type = 'triangle';
    o.frequency.setValueAtTime(210, t); o.frequency.exponentialRampToValueAtTime(150, t + 0.08);
    const g = c.createGain(); perc(g.gain, t, v * 0.45, 0.1, 0.002);
    o.connect(g); g.connect(out); o.start(t); o.stop(t + 0.14);
  },
  clap(c, out, t, v) {
    const s = noiseSrc(c, t, 0.3), bp = filt(c, 'bandpass', 1500, 1.2), g = c.createGain();
    g.gain.setValueAtTime(EPS, t);
    [0, 0.011, 0.022].forEach(d => {
      g.gain.linearRampToValueAtTime(v * 0.55, t + d + 0.001);
      g.gain.exponentialRampToValueAtTime(v * 0.12, t + d + 0.009);
    });
    g.gain.linearRampToValueAtTime(v * 0.5, t + 0.024);
    g.gain.exponentialRampToValueAtTime(EPS, t + 0.2);
    s.connect(bp); bp.connect(g); g.connect(out);
  },
  rim(c, out, t, v) {
    const g = c.createGain(); perc(g.gain, t, v * 0.35, 0.04, 0.001);
    osc(c, 'triangle', 1700, t, t + 0.07).connect(g); g.connect(out);
    nburst(c, out, t, { dur: 0.02, vol: v * 0.2, type: 'highpass', f: 3500 });
  },
  hat(c, out, t, v) { nburst(c, out, t, { dur: 0.04, vol: v * 0.2, type: 'highpass', f: 7500 }); },
  ohat(c, out, t, v) { nburst(c, out, t, { dur: 0.22, vol: v * 0.18, type: 'highpass', f: 6500 }); },
  shaker(c, out, t, v) { nburst(c, out, t, { dur: 0.07, vol: v * 0.16, type: 'bandpass', f: 5800, q: 1.2, a: 0.012 }); },
  tomhi(c, out, t, v) { // conga-ish
    const o = c.createOscillator(); o.type = 'sine';
    o.frequency.setValueAtTime(420, t); o.frequency.exponentialRampToValueAtTime(300, t + 0.06);
    const g = c.createGain(); perc(g.gain, t, v * 0.5, 0.16, 0.001);
    o.connect(g); g.connect(out); o.start(t); o.stop(t + 0.22);
    nburst(c, out, t, { dur: 0.012, vol: v * 0.15, type: 'bandpass', f: 1800, q: 1 });
  },
  tomlo(c, out, t, v) {
    const o = c.createOscillator(); o.type = 'sine';
    o.frequency.setValueAtTime(260, t); o.frequency.exponentialRampToValueAtTime(150, t + 0.09);
    const g = c.createGain(); perc(g.gain, t, v * 0.65, 0.24, 0.002);
    o.connect(g); g.connect(out); o.start(t); o.stop(t + 0.3);
  },
  clave(c, out, t, v) {
    const g = c.createGain(); perc(g.gain, t, v * 0.4, 0.05, 0.001);
    osc(c, 'sine', 2400, t, t + 0.08).connect(g); g.connect(out);
  },
  cow(c, out, t, v) {
    const bp = filt(c, 'bandpass', 830, 1.5), g = c.createGain();
    perc(g.gain, t, v * 0.3, 0.14, 0.001);
    osc(c, 'square', 540, t, t + 0.2).connect(bp);
    osc(c, 'square', 810, t, t + 0.2).connect(bp);
    bp.connect(g); g.connect(out);
  },
  crash(c, out, t, v) { nburst(c, out, t, { dur: 1.1, vol: v * 0.22, type: 'highpass', f: 5200, a: 0.004 }); },
};

// ---------------------------------------------------------------------------------------------- sfx
// recipe: (c, out, t, r) -> duration in seconds. r = playback rate (pitch up / time down).
export const SFX = {
  ui_move(c, o, t, r) {
    tone(c, o, t, { type: 'triangle', f: 700 * r, f2: 860 * r, dur: 0.06 / r, vol: 0.4 });
    return 0.12 / r;
  },
  ui_select(c, o, t, r) {
    tone(c, o, t, { type: 'square', f: 660 * r, dur: 0.07 / r, vol: 0.16, lp: 3200 });
    tone(c, o, t + 0.065 / r, { type: 'square', f: 990 * r, dur: 0.13 / r, vol: 0.16, lp: 3600 });
    tone(c, o, t + 0.065 / r, { type: 'sine', f: 1980 * r, dur: 0.2 / r, vol: 0.12 });
    return 0.32 / r;
  },
  ui_back(c, o, t, r) {
    tone(c, o, t, { type: 'triangle', f: 720 * r, f2: 430 * r, dur: 0.11 / r, vol: 0.4 });
    tone(c, o, t, { type: 'sine', f: 360 * r, f2: 215 * r, dur: 0.12 / r, vol: 0.2 });
    return 0.2 / r;
  },
  ui_buy(c, o, t, r) {
    fm(c, o, t, { fc: 1568 * r, ratio: 3.5, idx: 1.5, idx2: 0.05, dur: 0.5 / r, vol: 0.34 });
    fm(c, o, t + 0.09 / r, { fc: 2093 * r, ratio: 3.5, idx: 1.5, idx2: 0.05, dur: 0.7 / r, vol: 0.34 });
    nburst(c, o, t, { dur: 0.03, vol: 0.18, type: 'highpass', f: 4000 });
    return 0.9 / r;
  },
  ui_error(c, o, t, r) {
    tone(c, o, t, { type: 'square', f: 150 * r, dur: 0.08 / r, vol: 0.3, lp: 900, env: 'gate', r: 0.02 });
    tone(c, o, t + 0.11 / r, { type: 'square', f: 130 * r, dur: 0.15 / r, vol: 0.3, lp: 800, env: 'gate', r: 0.04 });
    return 0.35 / r;
  },
  count_beep(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 440 * r, dur: 0.2 / r, vol: 0.55, env: 'gate', a: 0.006, r: 0.05 });
    tone(c, o, t, { type: 'triangle', f: 880 * r, dur: 0.2 / r, vol: 0.14, env: 'gate', r: 0.05 });
    return 0.3 / r;
  },
  count_go(c, o, t, r) {
    tone(c, o, t, { type: 'sawtooth', f: 880 * r, dur: 0.5 / r, vol: 0.2, lp: 3000, env: 'gate', a: 0.008, r: 0.12 });
    tone(c, o, t, { type: 'sine', f: 1320 * r, dur: 0.5 / r, vol: 0.28, env: 'gate', r: 0.12 });
    tone(c, o, t, { type: 'sine', f: 1760 * r, dur: 0.4 / r, vol: 0.18, env: 'gate', r: 0.12 });
    tone(c, o, t, { type: 'sine', f: 440 * r, f2: 880 * r, dur: 0.08 / r, vol: 0.3 });
    return 0.7 / r;
  },
  lap(c, o, t, r) {
    [1047, 1319, 1568].forEach((f, i) => {
      tone(c, o, t + i * 0.075 / r, { type: 'triangle', f: f * r, dur: 0.2 / r, vol: 0.34 });
      fm(c, o, t + i * 0.075 / r, { fc: f * 2 * r, ratio: 3.5, idx: 1, idx2: 0.05, dur: 0.3 / r, vol: 0.1 });
    });
    return 0.6 / r;
  },
  final_lap(c, o, t, r) {
    [784, 784, 1047, 1319, 1568].forEach((f, i) => {
      const last = i === 4;
      tone(c, o, t + i * 0.085 / r, { type: 'sawtooth', f: f * r, dur: (last ? 0.3 : 0.07) / r, vol: 0.2, lp: 3500, env: 'gate', a: 0.006, r: 0.08 });
      tone(c, o, t + i * 0.085 / r, { type: 'sine', f: f * 2 * r, dur: (last ? 0.3 : 0.07) / r, vol: 0.1, env: 'gate', r: 0.08 });
    });
    return 0.8 / r;
  },
  finish(c, o, t, r) {
    [523, 659, 784, 1047].forEach((f, i) => {
      tone(c, o, t + i * 0.1 / r, { type: 'sawtooth', f: f * r, dur: 0.12 / r, vol: 0.18, lp: 3200, env: 'gate', r: 0.06 });
    });
    [1047, 1319, 1568].forEach(f => {
      tone(c, o, t + 0.42 / r, { type: 'sawtooth', f: f * r, dur: 0.6 / r, vol: 0.12, lp: 3500, env: 'gate', a: 0.01, r: 0.3 });
      tone(c, o, t + 0.42 / r, { type: 'sine', f: f * 2 * r, dur: 0.6 / r, vol: 0.08, env: 'gate', r: 0.3 });
    });
    fm(c, o, t + 0.42 / r, { fc: 2093 * r, ratio: 3.5, idx: 1.2, idx2: 0.05, dur: 1.0 / r, vol: 0.14 });
    nburst(c, o, t + 0.42 / r, { dur: 0.8 / r, vol: 0.1, type: 'highpass', f: 6000 });
    return 1.5 / r;
  },
  position_up(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 600 * r, f2: 900 * r, dur: 0.08 / r, vol: 0.4 });
    tone(c, o, t + 0.08 / r, { type: 'sine', f: 900 * r, f2: 1250 * r, dur: 0.12 / r, vol: 0.4 });
    return 0.28 / r;
  },
  position_down(c, o, t, r) {
    tone(c, o, t, { type: 'triangle', f: 520 * r, f2: 380 * r, dur: 0.1 / r, vol: 0.35 });
    tone(c, o, t + 0.1 / r, { type: 'triangle', f: 400 * r, f2: 270 * r, dur: 0.14 / r, vol: 0.3 });
    return 0.3 / r;
  },
  coin(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 1319 * r, dur: 0.07 / r, vol: 0.4 });
    tone(c, o, t + 0.06 / r, { type: 'sine', f: 1760 * r, dur: 0.3 / r, vol: 0.4 });
    tone(c, o, t + 0.06 / r, { type: 'sine', f: 3520 * r, dur: 0.2 / r, vol: 0.1 });
    return 0.45 / r;
  },
  item_box(c, o, t, r) {
    [784, 988, 1175, 1568, 1976].forEach((f, i) => {
      tone(c, o, t + i * 0.045 / r, { type: 'triangle', f: f * r, dur: 0.14 / r, vol: 0.28 });
      tone(c, o, t + i * 0.045 / r, { type: 'sine', f: f * 2 * r, dur: 0.1 / r, vol: 0.08 });
    });
    nburst(c, o, t, { dur: 0.35 / r, vol: 0.12, type: 'highpass', f: 5000, a: 0.12 });
    return 0.6 / r;
  },
  item_roll(c, o, t, r) {
    tone(c, o, t, { type: 'square', f: 1500 * r, dur: 0.02 / r, vol: 0.2, lp: 4000 });
    nburst(c, o, t, { dur: 0.015 / r, vol: 0.2, type: 'bandpass', f: 3000, q: 1.5 });
    return 0.07 / r;
  },
  item_ready(c, o, t, r) {
    fm(c, o, t, { fc: 1319 * r, ratio: 3.5, idx: 1.4, idx2: 0.05, dur: 0.4 / r, vol: 0.34 });
    fm(c, o, t + 0.1 / r, { fc: 1760 * r, ratio: 3.5, idx: 1.4, idx2: 0.05, dur: 0.6 / r, vol: 0.34 });
    return 0.8 / r;
  },
  boost(c, o, t, r) {
    nburst(c, o, t, { dur: 0.7 / r, vol: 0.55, type: 'bandpass', f: 300 * r, f2: 3200 * r, q: 1.5, a: 0.08 });
    tone(c, o, t, { type: 'sawtooth', f: 120 * r, f2: 480 * r, dur: 0.6 / r, vol: 0.22, lp: 1400 });
    tone(c, o, t, { type: 'sine', f: 60 * r, f2: 200 * r, dur: 0.5 / r, vol: 0.4 });
    return 0.9 / r;
  },
  mini_turbo(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 500 * r, f2: 1800 * r, dur: 0.16 / r, vol: 0.35 });
    tone(c, o, t, { type: 'sawtooth', f: 200 * r, f2: 800 * r, dur: 0.18 / r, vol: 0.14, lp: 2000 });
    nburst(c, o, t, { dur: 0.2 / r, vol: 0.4, type: 'bandpass', f: 1500 * r, f2: 4000 * r, q: 1.2, a: 0.01 });
    return 0.32 / r;
  },
  boost_pad(c, o, t, r) {
    tone(c, o, t, { type: 'sawtooth', f: 260 * r, f2: 1300 * r, dur: 0.34 / r, vol: 0.2, lp: 3000 });
    tone(c, o, t, { type: 'sine', f: 520 * r, f2: 2600 * r, dur: 0.34 / r, vol: 0.22 });
    nburst(c, o, t, { dur: 0.3 / r, vol: 0.2, type: 'highpass', f: 3000, a: 0.03 });
    fm(c, o, t + 0.12 / r, { fc: 2400 * r, ratio: 3.5, idx: 1, idx2: 0.05, dur: 0.3 / r, vol: 0.14 });
    return 0.55 / r;
  },
  jump(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 220 * r, f2: 660 * r, dur: 0.2 / r, vol: 0.5, vib: [28, 40] });
    tone(c, o, t, { type: 'triangle', f: 440 * r, f2: 1320 * r, dur: 0.15 / r, vol: 0.12 });
    return 0.32 / r;
  },
  land(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 150 * r, f2: 45 * r, dur: 0.18 / r, vol: 0.75 });
    nburst(c, o, t, { dur: 0.15 / r, vol: 0.4, type: 'lowpass', f: 900 * r, f2: 200 * r });
    return 0.28 / r;
  },
  bump(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 200 * r, f2: 90 * r, dur: 0.12 / r, vol: 0.6 });
    nburst(c, o, t, { dur: 0.08 / r, vol: 0.32, type: 'bandpass', f: 700 * r, q: 0.8 });
    return 0.22 / r;
  },
  wall_hit(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 130 * r, f2: 50 * r, dur: 0.25 / r, vol: 0.75 });
    nburst(c, o, t, { dur: 0.22 / r, vol: 0.55, type: 'bandpass', f: 1100 * r, f2: 300 * r });
    tone(c, o, t, { type: 'square', f: 90 * r, f2: 60 * r, dur: 0.15 / r, vol: 0.2, lp: 600 });
    nburst(c, o, t, { dur: 0.06 / r, vol: 0.22, type: 'highpass', f: 2500 });
    return 0.38 / r;
  },
  spinout(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 1100 * r, f2: 220 * r, dur: 0.75 / r, vol: 0.32, vib: [9, 90] });
    nburst(c, o, t, { dur: 0.7 / r, vol: 0.28, type: 'bandpass', f: 2600 * r, f2: 1400 * r, q: 4, a: 0.02 });
    return 0.9 / r;
  },
  splash(c, o, t, r) {
    nburst(c, o, t, { dur: 0.5 / r, vol: 0.55, type: 'bandpass', f: 1500 * r, f2: 500 * r, q: 0.9, a: 0.01 });
    nburst(c, o, t, { dur: 0.25 / r, vol: 0.24, type: 'highpass', f: 3500 });
    for (let i = 0; i < 5; i++) {
      const f = (500 + Math.random() * 600) * r;
      tone(c, o, t + (0.05 + i * 0.07) / r, { type: 'sine', f, f2: f * 1.7, dur: 0.06 / r, vol: 0.14 });
    }
    return 0.7 / r;
  },
  fire_shot(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 420 * r, f2: 90 * r, dur: 0.22 / r, vol: 0.62 });
    nburst(c, o, t, { dur: 0.15 / r, vol: 0.38, type: 'bandpass', f: 1800 * r, f2: 500 * r });
    tone(c, o, t, { type: 'triangle', f: 800 * r, f2: 200 * r, dur: 0.1 / r, vol: 0.16 });
    return 0.32 / r;
  },
  explosion(c, o, t, r) {
    nburst(c, o, t, { dur: 0.95 / r, vol: 0.85, type: 'lowpass', f: 3000 * r, f2: 150 * r, q: 0.7, a: 0.005 });
    tone(c, o, t, { type: 'sine', f: 90 * r, f2: 30 * r, dur: 0.8 / r, vol: 0.85 });
    nburst(c, o, t, { dur: 0.3 / r, vol: 0.3, type: 'bandpass', f: 800 * r });
    return 1.1 / r;
  },
  zap(c, o, t, r) {
    tone(c, o, t, { type: 'sawtooth', f: 1800 * r, f2: 300 * r, dur: 0.4 / r, vol: 0.26, vib: [55, 500], lp: 5000 });
    nburst(c, o, t, { dur: 0.35 / r, vol: 0.3, type: 'highpass', f: 3500 });
    tone(c, o, t, { type: 'square', f: 90 * r, dur: 0.3 / r, vol: 0.14, lp: 400 });
    return 0.5 / r;
  },
  shield_up(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 300 * r, f2: 1200 * r, dur: 0.5 / r, vol: 0.32, a: 0.1 });
    fm(c, o, t + 0.25 / r, { fc: 1760 * r, ratio: 3.5, idx: 1.2, idx2: 0.05, dur: 0.5 / r, vol: 0.22 });
    tone(c, o, t, { type: 'triangle', f: 600 * r, f2: 2400 * r, dur: 0.4 / r, vol: 0.12, vib: [14, 30] });
    return 0.85 / r;
  },
  shield_pop(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 1500 * r, f2: 350 * r, dur: 0.08 / r, vol: 0.55 });
    nburst(c, o, t, { dur: 0.06 / r, vol: 0.38, type: 'highpass', f: 2500 });
    nburst(c, o, t, { dur: 0.15 / r, vol: 0.16, type: 'bandpass', f: 5000 * r });
    return 0.22 / r;
  },
  drop_trap(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 480 * r, f2: 200 * r, dur: 0.16 / r, vol: 0.55 });
    tone(c, o, t + 0.08 / r, { type: 'sine', f: 90 * r, dur: 0.1 / r, vol: 0.4 });
    nburst(c, o, t + 0.08 / r, { dur: 0.08 / r, vol: 0.22, type: 'lowpass', f: 600 * r });
    return 0.3 / r;
  },
  squish(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 320 * r, f2: 90 * r, dur: 0.18 / r, vol: 0.55, vib: [32, 40] });
    nburst(c, o, t, { dur: 0.16 / r, vol: 0.38, type: 'bandpass', f: 500 * r, f2: 200 * r, q: 3 });
    tone(c, o, t + 0.12 / r, { type: 'triangle', f: 160 * r, f2: 60 * r, dur: 0.1 / r, vol: 0.3 });
    return 0.3 / r;
  },
  horn(c, o, t, r) {
    tone(c, o, t, { type: 'square', f: 349 * r, f2: 340 * r, dur: 0.3 / r, vol: 0.16, lp: 1800, env: 'gate', a: 0.012, r: 0.06 });
    tone(c, o, t, { type: 'square', f: 438 * r, f2: 428 * r, dur: 0.3 / r, vol: 0.16, lp: 1800, env: 'gate', a: 0.012, r: 0.06 });
    tone(c, o, t, { type: 'sine', f: 175 * r, dur: 0.3 / r, vol: 0.2, env: 'gate', r: 0.06 });
    return 0.42 / r;
  },
  whoosh(c, o, t, r) {
    nburst(c, o, t, { dur: 0.3 / r, vol: 0.45, type: 'bandpass', f: 400 * r, f2: 2800 * r, q: 0.8, a: 0.15 });
    nburst(c, o, t + 0.18 / r, { dur: 0.3 / r, vol: 0.32, type: 'bandpass', f: 2800 * r, f2: 500 * r, q: 0.8, a: 0.02 });
    return 0.62 / r;
  },
  bird(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 1700 * r, f2: 2500 * r, dur: 0.1 / r, vol: 0.32, vib: [40, 80] });
    tone(c, o, t + 0.1 / r, { type: 'sine', f: 2500 * r, f2: 1500 * r, dur: 0.14 / r, vol: 0.32, vib: [38, 80] });
    tone(c, o, t + 0.28 / r, { type: 'sine', f: 1800 * r, f2: 2300 * r, dur: 0.1 / r, vol: 0.3, vib: [40, 70] });
    tone(c, o, t + 0.26 / r, { type: 'sawtooth', f: 1300 * r, f2: 1000 * r, dur: 0.22 / r, vol: 0.1, lp: 2600 });
    return 0.58 / r;
  },
  wave(c, o, t, r) {
    nburst(c, o, t, { dur: 0.9 / r, vol: 0.5, type: 'bandpass', f: 300 * r, f2: 1100 * r, q: 0.5, a: 0.7 / r });
    nburst(c, o, t + 0.5 / r, { dur: 1.0 / r, vol: 0.28, type: 'lowpass', f: 800 * r, f2: 250 * r, a: 0.3 / r });
    return 1.9 / r;
  },
  ink(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 420 * r, f2: 130 * r, dur: 0.22 / r, vol: 0.55 });
    nburst(c, o, t, { dur: 0.35 / r, vol: 0.36, type: 'lowpass', f: 1200 * r, f2: 300 * r });
    tone(c, o, t + 0.05 / r, { type: 'sine', f: 900 * r, f2: 300 * r, dur: 0.12 / r, vol: 0.16 });
    return 0.5 / r;
  },
  ghost(c, o, t, r) {
    tone(c, o, t, { type: 'sine', f: 500 * r, f2: 260 * r, dur: 0.85 / r, vol: 0.3, a: 0.12, vib: [6, 25] });
    tone(c, o, t, { type: 'sine', f: 508 * r, f2: 262 * r, dur: 0.85 / r, vol: 0.24, a: 0.12, vib: [6.6, 25] });
    tone(c, o, t, { type: 'triangle', f: 250 * r, f2: 130 * r, dur: 0.85 / r, vol: 0.14, a: 0.12 });
    nburst(c, o, t, { dur: 0.7 / r, vol: 0.08, type: 'bandpass', f: 1200 * r, q: 5, a: 0.25 });
    return 1.05 / r;
  },
  magnet(c, o, t, r) {
    tone(c, o, t, { type: 'sawtooth', f: 160 * r, f2: 520 * r, dur: 0.45 / r, vol: 0.22, vib: [18, 40], lp: 1200 });
    tone(c, o, t, { type: 'sine', f: 320 * r, f2: 1040 * r, dur: 0.45 / r, vol: 0.26 });
    tone(c, o, t + 0.38 / r, { type: 'sine', f: 1760 * r, dur: 0.25 / r, vol: 0.28 });
    return 0.72 / r;
  },
};

/** per-sfx loudness trim (measured offline so every one-shot peaks in a similar range) */
export const SFX_TRIM = { ui_move: 3.06, ui_select: 1.19, ui_back: 2.43, ui_buy: 1, ui_error: 0.95, count_beep: 0.72, count_go: 0.84, lap: 0.91, final_lap: 1.3, finish: 1.02, position_up: 0.9, position_down: 0.97, coin: 1, item_box: 1.17, item_roll: 2.61, item_ready: 1.06, boost: 1.67, mini_turbo: 2.59, boost_pad: 1.82, jump: 2.46, land: 2.46, bump: 3.14, wall_hit: 2.31, spinout: 1.88, splash: 2.08, fire_shot: 2.4, explosion: 1.21, zap: 2.35, shield_up: 1.09, shield_pop: 2.26, drop_trap: 0.82, squish: 1.13, horn: 0.71, whoosh: 1.35, bird: 0.92, wave: 1.12, ink: 1.6, ghost: 0.64, magnet: 1.08 };

/**
 * Create one sfx voice on `bus` starting at `t`. Returns { node, end } or null for unknown names.
 * node = the voice's output gain (disconnect it to kill the voice).
 */
export function playSfxVoice(c, bus, name, opts, t) {
  const recipe = SFX[name];
  if (!recipe) return null;
  opts = opts || {};
  const rate = clamp(num(opts.rate, 1), 0.25, 4);
  const vol = clamp(num(opts.volume, 1), 0, 2) * (SFX_TRIM[name] ?? 1);
  const pan = clamp(num(opts.pan, 0), -1, 1);
  const vg = gainNode(c, null, vol);
  let head = vg;
  if (pan !== 0 && c.createStereoPanner) {
    const p = c.createStereoPanner(); p.pan.value = pan; vg.connect(p); head = p;
  }
  head.connect(bus);
  const dur = num(recipe(c, vg, t, rate), 1);
  return { node: vg, tail: head, end: t + dur + 0.1 };
}

// ---------------------------------------------------------------------------------------------- engine voice
/**
 * Small buzzy kart motor. update(p, t = c.currentTime) is cheap and click-free; stop(t) fades and frees.
 * Starts silent until the first update().
 */
export function buildEngine(c, out) {
  const t0 = c.currentTime, FAR = t0 + 36000;
  const oA = osc(c, 'sawtooth', 55, t0, FAR), oB = osc(c, 'square', 55, t0, FAR), oS = osc(c, 'triangle', 27, t0, FAR);
  const lfo = osc(c, 'sine', 27, t0, FAR);
  const mix = gainNode(c, null, 1);
  oA.connect(gainNode(c, mix, 0.5));
  oB.connect(gainNode(c, mix, 0.2));
  oS.connect(gainNode(c, mix, 0.6));
  const lp = filt(c, 'lowpass', 500, 2.2);
  const amp = gainNode(c, null, 1);
  const lg = gainNode(c, amp.gain, 0.24); lfo.connect(lg);
  const outG = gainNode(c, null, 0);
  mix.connect(lp); lp.connect(amp); amp.connect(outG);
  let panner = null, head = outG;
  if (c.createStereoPanner) { panner = c.createStereoPanner(); outG.connect(panner); head = panner; }
  head.connect(out);
  let rs = 0, wob = 0, stopped = false, last = { rpm: 0, load: 0, volume: 0, pan: 0 };
  return {
    update(p, t = c.currentTime) {
      if (stopped || !p) return;
      const rpm = clamp(num(p.rpm, last.rpm), 0, 1), load = clamp(num(p.load, last.load), 0, 1);
      const vol = clamp(num(p.volume, 1), 0, 2), pan = clamp(num(p.pan, 0), -1, 1);
      last = { rpm, load, volume: vol, pan };
      rs += (rpm - rs) * 0.4;
      wob = clamp(wob * 0.9 + (Math.random() - 0.5) * 0.004, -0.007, 0.007);
      const f = 55 * Math.pow(4, rs) * (1 + wob);
      oA.frequency.setTargetAtTime(f, t, 0.05);
      oB.frequency.setTargetAtTime(f * 1.0145, t, 0.05);
      oS.frequency.setTargetAtTime(f * 0.5, t, 0.05);
      lfo.frequency.setTargetAtTime(f * 0.5, t, 0.05);
      lp.frequency.setTargetAtTime(380 + load * 1500 + rs * 1000, t, 0.06);
      outG.gain.setTargetAtTime(vol * 0.2 * (0.6 + 0.4 * load) * (0.75 + 0.25 * rs), t, 0.05);
      if (panner) panner.pan.setTargetAtTime(pan, t, 0.05);
    },
    stop(t = c.currentTime) {
      if (stopped) return;
      stopped = true;
      outG.gain.cancelScheduledValues(t);
      outG.gain.setTargetAtTime(0, t, 0.03);
      const end = t + 0.25;
      [oA, oB, oS, lfo].forEach(o => { try { o.stop(end); } catch (e) { /* already stopped */ } });
      oA.onended = () => { try { head.disconnect(); outG.disconnect(); amp.disconnect(); lp.disconnect(); mix.disconnect(); } catch (e) { /* ignore */ } };
    },
  };
}

// ---------------------------------------------------------------------------------------------- continuous loops
/** name: skid | offroad | boost_flame | wind. update(p, t) / stop(t). Silent until first update(). */
export function buildLoop(c, out, name) {
  const t0 = c.currentTime, FAR = t0 + 36000;
  const src = c.createBufferSource();
  src.buffer = getNoise(c); src.loop = true; src.start(t0, Math.random() * 1.5); src.stop(FAR);
  const outG = gainNode(c, null, 0);
  const sources = [src];
  let level = 0.5, onRate = null;
  switch (name) {
    case 'skid': {
      const hp = filt(c, 'highpass', 1000, 0.7), bp = filt(c, 'bandpass', 2300, 7), amp = gainNode(c, outG, 4.5);
      src.connect(hp); hp.connect(bp); bp.connect(amp);
      const sq = osc(c, 'triangle', 1850, t0, FAR), sqg = gainNode(c, outG, 0.05);
      const l = osc(c, 'sine', 7, t0, FAR), lg = gainNode(c, sq.frequency, 40);
      l.connect(lg); sq.connect(sqg);
      sources.push(sq, l);
      level = 0.14;
      onRate = (r, t) => { bp.frequency.setTargetAtTime(2300 * r, t, 0.08); sq.frequency.setTargetAtTime(1850 * r, t, 0.08); };
      break;
    }
    case 'offroad': {
      const lp = filt(c, 'lowpass', 450, 0.7), amp = gainNode(c, outG, 1.4);
      const l = osc(c, 'sine', 12, t0, FAR), lg = gainNode(c, amp.gain, 0.6);
      l.connect(lg);
      src.connect(lp); lp.connect(amp);
      const bp = filt(c, 'bandpass', 1500, 1), hiss = gainNode(c, outG, 0.18);
      src.connect(bp); bp.connect(hiss);
      sources.push(l);
      level = 0.22;
      onRate = (r, t) => { lp.frequency.setTargetAtTime(450 * r, t, 0.08); l.frequency.setTargetAtTime(12 * r, t, 0.08); };
      break;
    }
    case 'boost_flame': {
      const bp = filt(c, 'bandpass', 800, 0.5), amp = gainNode(c, outG, 1.6);
      const l = osc(c, 'sine', 24, t0, FAR), lg = gainNode(c, amp.gain, 0.3);
      l.connect(lg);
      src.connect(bp); bp.connect(amp);
      const hp = filt(c, 'highpass', 2800, 0.7), hiss = gainNode(c, outG, 0.3);
      src.connect(hp); hp.connect(hiss);
      const rum = osc(c, 'triangle', 70, t0, FAR), rg = gainNode(c, outG, 0.16);
      rum.connect(rg);
      sources.push(l, rum);
      level = 0.2;
      onRate = (r, t) => { bp.frequency.setTargetAtTime(800 * r, t, 0.08); rum.frequency.setTargetAtTime(70 * r, t, 0.08); };
      break;
    }
    default: { // wind
      const bp = filt(c, 'bandpass', 650, 0.8), amp = gainNode(c, outG, 2.2);
      const l = osc(c, 'sine', 0.27, t0, FAR), lf = gainNode(c, bp.frequency, 250), la = gainNode(c, amp.gain, 0.5);
      l.connect(lf); l.connect(la);
      src.connect(bp); bp.connect(amp);
      sources.push(l);
      level = 0.14;
      onRate = (r, t) => { bp.frequency.setTargetAtTime(650 * r, t, 0.1); };
    }
  }
  let panner = null, head = outG;
  if (c.createStereoPanner) { panner = c.createStereoPanner(); outG.connect(panner); head = panner; }
  head.connect(out);
  let stopped = false, lastRate = 1;
  return {
    update(p, t = c.currentTime) {
      if (stopped || !p) return;
      const vol = clamp(num(p.volume, 1), 0, 2), rate = clamp(num(p.rate, 1), 0.25, 4), pan = clamp(num(p.pan, 0), -1, 1);
      outG.gain.setTargetAtTime(vol * level, t, 0.06);
      if (panner) panner.pan.setTargetAtTime(pan, t, 0.05);
      if (onRate && Math.abs(rate - lastRate) > 0.01) { lastRate = rate; onRate(rate, t); }
    },
    stop(t = c.currentTime) {
      if (stopped) return;
      stopped = true;
      outG.gain.cancelScheduledValues(t);
      outG.gain.setTargetAtTime(0, t, 0.03);
      const end = t + 0.25;
      sources.forEach(o => { try { o.stop(end); } catch (e) { /* ignore */ } });
      src.onended = () => { try { head.disconnect(); outG.disconnect(); } catch (e) { /* ignore */ } };
    },
  };
}
