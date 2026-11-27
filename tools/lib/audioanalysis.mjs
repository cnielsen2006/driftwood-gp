// Small audio analysis helpers shared by tools/audio_ref.mjs and tools/audio_compare.mjs: levels + coarse band energies.
import fs from 'node:fs';

export const BAND_EDGES = [0, 100, 200, 400, 800, 1600, 3200, 6400, 12800, 24000];
export const db = x => (x > 1e-12 ? 10 * Math.log10(x) : -120);

function fft(re, im) {
  const n = re.length;
  for (let i = 1, j = 0; i < n; i++) {
    let bit = n >> 1;
    for (; j & bit; bit >>= 1) j ^= bit;
    j ^= bit;
    if (i < j) { [re[i], re[j]] = [re[j], re[i]]; [im[i], im[j]] = [im[j], im[i]]; }
  }
  for (let len = 2; len <= n; len <<= 1) {
    const ang = -2 * Math.PI / len, wr = Math.cos(ang), wi = Math.sin(ang);
    for (let i = 0; i < n; i += len) {
      let cr = 1, ci = 0;
      for (let k = 0; k < len / 2; k++) {
        const a = i + k, b = a + len / 2, tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
        re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
        const ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
      }
    }
  }
}

/** mono = Float32Array; returns band powers in dB (absolute, per-sample power units) via Welch averaging. */
export function bandEnergies(mono, sr, from = 0, to = mono.length) {
  const N = 4096, hop = N / 2, win = new Float32Array(N);
  for (let i = 0; i < N; i++) win[i] = 0.5 - 0.5 * Math.cos(2 * Math.PI * i / N);
  let wsum = 0;
  for (let i = 0; i < N; i++) wsum += win[i] * win[i];
  const nb = BAND_EDGES.length - 1, acc = new Float64Array(nb);
  const re = new Float64Array(N), im = new Float64Array(N);
  let frames = 0;
  for (let s = from; s + N <= to; s += hop) {
    for (let i = 0; i < N; i++) { re[i] = mono[s + i] * win[i]; im[i] = 0; }
    fft(re, im);
    for (let k = 1; k < N / 2; k++) {
      const f = k * sr / N;
      const p = (re[k] * re[k] + im[k] * im[k]) * 2 / (N * wsum);
      for (let b = 0; b < nb; b++) if (f >= BAND_EDGES[b] && f < BAND_EDGES[b + 1]) { acc[b] += p; break; }
    }
    frames++;
  }
  return Array.from(acc, v => +db(frames ? v / frames : 0).toFixed(1));
}

export function levels(left, right, from = 0, to = left.length) {
  let peak = 0, sum = 0, n = 0;
  for (let i = from; i < to; i++) {
    const a = Math.abs(left[i]), b = Math.abs(right[i]);
    if (a > peak) peak = a;
    if (b > peak) peak = b;
    sum += left[i] * left[i] + right[i] * right[i]; n += 2;
  }
  const rms = Math.sqrt(sum / Math.max(1, n));
  return { peak: +peak.toFixed(4), rms: +rms.toFixed(5), rmsDb: +db(rms * rms).toFixed(1) };
}

/** seconds until the last sample above `thresh` (default -40 dBFS), a cheap "audible duration" */
export function audibleSeconds(left, right, sr, thresh = 0.01) {
  for (let i = left.length - 1; i >= 0; i--) if (Math.abs(left[i]) > thresh || Math.abs(right[i]) > thresh) return +((i + 1) / sr).toFixed(3);
  return 0;
}

export function mono(left, right) {
  const m = new Float32Array(left.length);
  for (let i = 0; i < m.length; i++) m[i] = 0.5 * (left[i] + right[i]);
  return m;
}

/** read a 16/24/32-bit PCM or float WAV into { sr, left, right } */
export function readWav(file) {
  const b = fs.readFileSync(file);
  let p = 12, fmt = null, data = null;
  while (p + 8 <= b.length) {
    const id = b.toString('ascii', p, p + 4), sz = b.readUInt32LE(p + 4);
    if (id === 'fmt ') fmt = { tag: b.readUInt16LE(p + 8), ch: b.readUInt16LE(p + 10), sr: b.readUInt32LE(p + 12), bits: b.readUInt16LE(p + 22) };
    if (id === 'data') { data = b.subarray(p + 8, p + 8 + sz); break; }
    p += 8 + sz + (sz & 1);
  }
  if (!fmt || !data) throw new Error('bad wav ' + file);
  const bps = fmt.bits / 8, n = Math.floor(data.length / (bps * fmt.ch));
  const L = new Float32Array(n), R = new Float32Array(n);
  for (let i = 0; i < n; i++) {
    for (let c = 0; c < Math.min(2, fmt.ch); c++) {
      const o = (i * fmt.ch + c) * bps;
      let v;
      if (fmt.tag === 3) v = data.readFloatLE(o);
      else if (fmt.bits === 16) v = data.readInt16LE(o) / 32768;
      else if (fmt.bits === 24) v = data.readIntLE(o, 3) / 8388608;
      else v = data.readInt32LE(o) / 2147483648;
      if (c === 0) { L[i] = v; if (fmt.ch === 1) R[i] = v; } else R[i] = v;
    }
  }
  return { sr: fmt.sr, left: L, right: R };
}
