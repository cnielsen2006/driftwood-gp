// Compares the Unity synth's exported WAVs (written by DriftwoodGP.Audio.Editor.AudioExport)
// with the web reference (<dir>/webref.json + <dir>/ref/*.wav, written by tools/audio_ref.mjs): levels, audible duration and coarse band energies.
//   node tools/audio_compare.mjs [--dir tools/out/audio] [--unity <dir with the Unity WAVs, default <dir>/unity>] [--md report.md]
import fs from 'node:fs';
import path from 'node:path';
import { readWav, levels, bandEnergies, audibleSeconds, mono, BAND_EDGES } from './lib/audioanalysis.mjs';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const dir = path.resolve(opt('dir', 'tools/out/audio'));
const udir = path.resolve(opt('unity', path.join(dir, 'unity')));
const ref = JSON.parse(fs.readFileSync(path.join(dir, 'webref.json'), 'utf8'));
const rows = [];
for (const it of ref.items) {
  const f = path.join(udir, it.key + '.wav');
  if (!fs.existsSync(f)) continue;
  const w = readWav(f);
  const win = it.win ? [Math.floor(it.win[0] * w.sr), Math.min(w.left.length, Math.floor(it.win[1] * w.sr))] : [0, w.left.length];
  const lv = levels(w.left, w.right, win[0], win[1]);
  const b = bandEnergies(mono(w.left, w.right), w.sr, win[0], win[1]);
  // band diff only over bands within 40 dB of the loudest reference band (the rest is reverb-tail / noise-floor territory)
  const diffs = [], top = Math.max(...it.bands);
  for (let i = 0; i < b.length; i++) if (it.bands[i] > top - 40) diffs.push(Math.abs(b[i] - it.bands[i]));
  rows.push({
    key: it.key, group: it.group, audWeb: it.win ? Math.min(it.audible, it.win[1]) : it.audible, audU: it.win ? Math.min(audibleSeconds(w.left, w.right, w.sr), it.win[1]) : audibleSeconds(w.left, w.right, w.sr),
    pkWeb: it.peak, pkU: lv.peak, rmsWeb: it.rmsDb, rmsU: lv.rmsDb, cold: it.cold ? it.cold.peak : null,
    bandMax: diffs.length ? Math.max(...diffs) : 0, bandMean: diffs.length ? diffs.reduce((a, c) => a + c, 0) / diffs.length : 0,
  });
}
const f = (x, n = 2) => (x == null ? '   -  ' : x.toFixed(n));
let out = 'item                        audible(s) web/unity   peak web/unity (cold)     rms dBFS web/unity   dRms   band dB mean/max\n';
for (const r of rows) {
  out += `${r.key.padEnd(26)}  ${f(r.audWeb).padStart(6)} ${f(r.audU).padStart(6)}      ${f(r.pkWeb, 3).padStart(6)} ${f(r.pkU, 3).padStart(6)} (${f(r.cold, 2)})   ${f(r.rmsWeb, 1).padStart(6)} ${f(r.rmsU, 1).padStart(6)}  ${f(r.rmsU - r.rmsWeb, 1).padStart(5)}   ${f(r.bandMean, 1).padStart(5)} / ${f(r.bandMax, 1).padStart(5)}\n`;
}
const grp = {};
for (const r of rows) (grp[r.group] ||= []).push(r);
out += '\nper group: mean |dRms| dB, mean |dPeak| dB, mean band diff dB, max band diff dB, max |dAudible| s\n';
for (const [g, rs] of Object.entries(grp)) {
  const m = a => a.reduce((x, y) => x + y, 0) / a.length;
  out += `${g.padEnd(8)} ${m(rs.map(r => Math.abs(r.rmsU - r.rmsWeb))).toFixed(2)}  ${m(rs.map(r => Math.abs(20 * Math.log10((r.pkU + 1e-9) / (r.pkWeb + 1e-9))))).toFixed(2)}  ${m(rs.map(r => r.bandMean)).toFixed(2)}  ${Math.max(...rs.map(r => r.bandMax)).toFixed(1)}  ${Math.max(...rs.map(r => Math.abs(r.audU - r.audWeb))).toFixed(3)}\n`;
}
console.log(out);
if (opt('md', null)) fs.writeFileSync(opt('md'), out);
