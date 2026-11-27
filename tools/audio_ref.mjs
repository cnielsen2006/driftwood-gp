// Renders the web synth offline in headless Chrome (OfflineAudioContext, same mixer chain as audiotest.html) and writes
//   <out>/ref/<name>.wav (32-bit float stereo)   and   <out>/webref.json (levels + coarse band energies per item).
// The Unity side (DriftwoodGP.Audio.Editor.AudioExport) writes the same set under <out>/unity, and tools/audio_compare.mjs compares them.
//   node tools/audio_ref.mjs [--out unity/Shots/audio] [--sr 44100] [--unity-ref unity/Assets/Audio/Tests/Reference/web_levels.json]
// --unity-ref also writes the compact level table the EditMode tests compare against.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import { levels, bandEnergies, audibleSeconds, mono, BAND_EDGES } from './lib/audioanalysis.mjs';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const outDir = path.resolve(opt('out', 'unity/Shots/audio'));
const SR = Number(opt('sr', 44100));
fs.mkdirSync(path.join(outDir, 'ref'), { recursive: true });

function wav32(file, sr, L, R) {
  const n = L.length, b = Buffer.alloc(44 + n * 8);
  b.write('RIFF', 0); b.writeUInt32LE(36 + n * 8, 4); b.write('WAVE', 8); b.write('fmt ', 12); b.writeUInt32LE(16, 16);
  b.writeUInt16LE(3, 20); b.writeUInt16LE(2, 22); b.writeUInt32LE(sr, 24); b.writeUInt32LE(sr * 8, 28); b.writeUInt16LE(8, 32); b.writeUInt16LE(32, 34);
  b.write('data', 36); b.writeUInt32LE(n * 8, 40);
  for (let i = 0; i < n; i++) { b.writeFloatLE(L[i], 44 + i * 8); b.writeFloatLE(R[i], 48 + i * 8); }
  fs.writeFileSync(file, b);
}
const f32 = s => { const b = Buffer.from(s, 'base64'); return new Float32Array(b.buffer, b.byteOffset, b.length / 4).slice(); };

const server = await startServer(0);
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--autoplay-policy=no-user-gesture-required'] }); break; } catch (e) { /* next */ }
}
if (!browser) { console.error('no Chrome/Edge'); process.exit(2); }
const page = await browser.newPage();
page.on('pageerror', e => console.error('pageerror', e.message));
await page.goto(`http://127.0.0.1:${port}/tools/audio_ref.html`);
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 30000 });
const lists = await page.evaluate(() => window.__game.lists);

const items = [];
for (const id of lists.MUSIC_IDS) items.push({ key: 'music_' + id, group: 'music', name: id, spec: { kind: 'tune', id, bars: 16, sr: SR }, win: [0, 20] });
for (const name of lists.SFX_NAMES) items.push({ key: 'sfx_' + name, group: 'sfx', name, spec: { kind: 'sfx', name, sr: SR } });
for (const rpm of [0, 0.25, 0.5, 0.75, 1]) for (const load of [0.2, 1]) items.push({ key: `engine_r${rpm}_l${load}`, group: 'engine', name: `rpm ${rpm} load ${load}`, spec: { kind: 'engine', rpm, load, sr: SR }, win: [0.6, 1.6] });
items.push({ key: 'engine_sweep', group: 'engine', name: 'sweep', spec: { kind: 'engineSweep', sr: SR } });
for (const name of lists.LOOP_NAMES) items.push({ key: 'loop_' + name, group: 'loop', name, spec: { kind: 'loop', name, rate: 1, sr: SR }, win: [0.6, 1.8] });

// sfx are rendered 0.5 s into the stream ("live": the compressor is warm) and cropped; the cold-start numbers that
// tools/audiotest.html reports (sfx scheduled 10 ms after context start) are kept in `cold` for reference.
const SFX_AT = 0.5;
const result = { sr: SR, bandEdges: BAND_EDGES, sfxLeadIn: SFX_AT, items: [] };
for (const it of items) {
  let r = await page.evaluate(spec => window.__game.render(spec), it.group === 'sfx' ? { ...it.spec, at: SFX_AT } : it.spec);
  let L = f32(r.left), R = f32(r.right);
  let cold = null;
  if (it.group === 'sfx') {
    const c = await page.evaluate(spec => window.__game.render(spec), it.spec);
    cold = levels(f32(c.left), f32(c.right));
    L = L.slice(Math.floor(SFX_AT * r.sr)); R = R.slice(Math.floor(SFX_AT * r.sr));
  }
  wav32(path.join(outDir, 'ref', it.key + '.wav'), r.sr, L, R);
  const w = it.win ? [Math.floor(it.win[0] * r.sr), Math.min(L.length, Math.floor(it.win[1] * r.sr))] : [0, L.length];
  const lv = levels(L, R, w[0], w[1]);
  const m = mono(L, R);
  const rec = { key: it.key, group: it.group, name: it.name, seconds: +(L.length / r.sr).toFixed(3), audible: audibleSeconds(L, R, r.sr), win: it.win || null, ...lv, bands: bandEnergies(m, r.sr, w[0], w[1]) };
  if (cold) rec.cold = cold;
  result.items.push(rec);
  console.log(it.key.padEnd(26), 'aud', String(rec.audible).padStart(6), 'peak', String(rec.peak).padStart(6), 'rmsDb', String(rec.rmsDb).padStart(6), cold ? 'cold peak ' + cold.peak : '', rec.bands.join(' '));
}
fs.writeFileSync(path.join(outDir, 'webref.json'), JSON.stringify(result, null, 1));
const unityRef = opt('unity-ref', null);
if (unityRef) {
  const compact = { sampleRate: SR, bandEdges: BAND_EDGES, items: result.items.map(r => ({ key: r.key, group: r.group, audible: r.audible, peak: r.peak, rmsDb: r.rmsDb, coldPeak: r.cold ? r.cold.peak : 0, coldRmsDb: r.cold ? r.cold.rmsDb : 0, bands: r.bands })) };
  fs.mkdirSync(path.dirname(path.resolve(unityRef)), { recursive: true });
  fs.writeFileSync(path.resolve(unityRef), JSON.stringify(compact, null, 1));
}
await browser.close();
server.close();
