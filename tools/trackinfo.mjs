// Track layout analysis + plan-view plot.  node tools/trackinfo.mjs <trackId> [--png tools/out/<id>-plan.png]
// Prints lap length, width range, max grade, min corner radius, closest approach of non-adjacent road (overlap check),
// and where the sections / pads / ramps / hazards are. The plot colours: road by elevation, sections by surface, markers for features.
import { Track } from '../src/track/Track.js';
import { TRACKS } from '../src/data/tracks/index.js';
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const id = args[0] || 'coconut_cove';
const pngIdx = args.indexOf('--png');
const png = pngIdx >= 0 ? args[pngIdx + 1] : `tools/out/${id}-plan.png`;
const def = TRACKS[id];
const t = new Track(def);
const N = t.N, ds = t.ds;
let maxGrade = 0, maxGradeS = 0, minR = 1e9, minRs = 0;
for (let i = 0; i < N; i++) {
  const g = Math.abs(t.fy[i]); if (g > maxGrade) { maxGrade = g; maxGradeS = i * ds; }
  const k = Math.abs(t.curv[i]); if (k > 1e-4 && 1 / k < minR) { minR = 1 / k; minRs = i * ds; }
}
// closest approach of samples that are > 60 m apart along the lap
let minGap = 1e9, ga = 0, gb = 0;
for (let i = 0; i < N; i += 2) for (let j = i + 1; j < N; j += 2) {
  const sd = Math.min((j - i) * ds, (N - (j - i)) * ds); if (sd < 70) continue;
  const d = Math.hypot(t.px[i] - t.px[j], t.pz[i] - t.pz[j]);
  const need = t.corr[i] + t.corr[j];
  if (d - need < minGap) { minGap = d - need; ga = i * ds; gb = j * ds; }
}
let yMin = 1e9, yMax = -1e9; for (let i = 0; i < N; i++) { yMin = Math.min(yMin, t.py[i]); yMax = Math.max(yMax, t.py[i]); }
console.log(`${id}: length ${t.length.toFixed(0)} m, points ${def.points.length}, width ${Math.min(...def.points.map(p => p[3]))}-${Math.max(...def.points.map(p => p[3]))}`);
console.log(`  elevation ${yMin.toFixed(1)}..${yMax.toFixed(1)}, max grade ${(maxGrade * 100).toFixed(0)}% at s=${maxGradeS.toFixed(0)}, min radius ${minR.toFixed(0)} m at s=${minRs.toFixed(0)}`);
console.log(`  closest approach of far-apart road edges (corridor to corridor): ${minGap.toFixed(1)} m between s=${ga.toFixed(0)} and s=${gb.toFixed(0)}`);
console.log('  sections:', (def.sections || []).map(s => `${s.from}-${s.to} ${s.style || ''}${s.surface ? '/' + s.surface : ''}${s.gap ? '/gap' : ''}`).join(' | '));
console.log('  pads:', t.pads.map(p => p.s0.toFixed(0)).join(' '), ' ramps:', t.ramps.map(p => p.s0.toFixed(0)).join(' '), ' hazards:', (def.hazards || []).map(h => `${h.type}@${h.s}`).join(' '));
// s of each control point
console.log('  control point s:', def.points.map((p, k) => { let bi = 0, bd = 1e9; for (let i = 0; i < N; i++) { const d = Math.hypot(t.px[i] - p[0], t.pz[i] - p[2]); if (d < bd) { bd = d; bi = i; } } return `${k}:${(bi * ds).toFixed(0)}`; }).join(' '));
// corner list
const corners = []; let cur = null;
for (let i = 0; i < N; i++) {
  const k = t.curv[i];
  if (Math.abs(k) > 0.012) { if (!cur || Math.sign(k) !== cur.sign) { cur = { sign: Math.sign(k), s0: i * ds, s1: i * ds, kmax: Math.abs(k) }; corners.push(cur); } cur.s1 = i * ds; cur.kmax = Math.max(cur.kmax, Math.abs(k)); }
  else cur = null;
}
console.log('  corners:', corners.filter(c => c.s1 - c.s0 > 8).map(c => `${c.sign > 0 ? 'L' : 'R'}@${c.s0.toFixed(0)}-${c.s1.toFixed(0)} r${(1 / c.kmax).toFixed(0)}`).join(' '));

// plot
const b = t.bounds, pad = 40, W = 900, S = (W - 2 * pad) / Math.max(b.maxX - b.minX, b.maxZ - b.minZ);
const H = Math.round((b.maxZ - b.minZ) * S + 2 * pad);
const X = (x) => pad + (x - b.minX) * S, Z = (z) => pad + (z - b.minZ) * S;
let svg = `<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" style="background:#223"><rect width="100%" height="100%" fill="#1b2230"/>`;
for (let i = 0; i < N; i++) {
  const j = (i + 1) % N, u = (t.py[i] - yMin) / Math.max(1, yMax - yMin);
  const surf = t.surfNames[t.surfIdx[i]], gap = t.gapFlag[i];
  const col = gap ? '#f44' : surf === 'ice' ? '#8df' : surf === 'shallow' ? '#4e8' : `hsl(${40 - u * 40}, 80%, ${35 + u * 35}%)`;
  svg += `<line x1="${X(t.px[i])}" y1="${Z(t.pz[i])}" x2="${X(t.px[j])}" y2="${Z(t.pz[j])}" stroke="${col}" stroke-width="${Math.max(2, t.hw[i] * 2 * S)}" stroke-linecap="round"/>`;
}
const mark = (s, c, txt) => { const fr = t.frameAt(s); svg += `<circle cx="${X(fr.pos.x)}" cy="${Z(fr.pos.z)}" r="4" fill="${c}"/><text x="${X(fr.pos.x) + 6}" y="${Z(fr.pos.z) - 5}" fill="#fff" font-size="11" font-family="sans-serif">${txt}</text>`; };
for (let s = 0; s < t.length; s += 100) mark(s, '#fff', String(s));
for (const p of t.pads) mark(p.s0, '#3af', '');
for (const r of t.ramps) mark(r.s0, '#fd3', 'R');
for (const h of def.hazards || []) mark(h.s, '#f0f', h.type[0]);
for (const r of def.itemBoxes || []) mark(r.s, '#0f8', '');
svg += '</svg>';
fs.mkdirSync(path.dirname(png), { recursive: true });
const browser = await chromium.launch({ channel: 'chrome', headless: true }).catch(() => chromium.launch({ channel: 'msedge', headless: true }));
const page = await browser.newPage({ viewport: { width: W, height: H } });
await page.setContent(`<body style="margin:0">${svg}</body>`);
await page.screenshot({ path: png });
await browser.close();
console.log('plot:', path.resolve(png));
