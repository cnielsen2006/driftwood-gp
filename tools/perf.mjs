// Render-cost probe (draw calls / triangles are what we can judge headless; software GL frame times mean nothing).
//   node tools/perf.mjs [--tracks a,b] [--step 60] [--quality low|default] [--menu] [--budget]
// --budget: exit 1 if a scene exceeds the budgets below (peak draw calls / peak triangles incl. the shadow pass / menu backdrop calls).
// Drives the camera kart along the lap every --step metres (placePlayer), renders, and reports calls/triangles (peak / mean) per track,
// plus shadow-caster counts and geometries/textures/programs. Also profiles the title-menu backdrop.
import { openGame } from './lib/browser.mjs';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const ALL = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'];
const tracks = opt('tracks', ALL.join(',')).split(',');
const step = Number(opt('step', 60));
const quality = opt('quality', 'default');
const query = 'mute=1' + (quality === 'low' ? '&quality=low' : '');
const g = await openGame({ query, width: 960, height: 540 });
const BUDGET = { calls: 200, tris: 520000, menuCalls: 110 };
let over = 0;
const { page } = g;
const raf = () => page.evaluate(() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r))));

if (args.includes('--menu') || !opt('tracks')) {
  await page.evaluate(() => window.__game.showScreen('title', null, true));
  await page.waitForTimeout(600); await raf();
  const m = await page.evaluate(() => window.__game.debug.gpu());
  console.log(`menu backdrop (title): calls ${m.calls}, tris ${m.triangles}, geometries ${m.geometries}, textures ${m.textures}, programs ${m.programs}`);
  if (args.includes('--budget') && m.calls > BUDGET.menuCalls) { over++; console.log(`  OVER BUDGET: menu backdrop ${m.calls} calls > ${BUDGET.menuCalls}`); }
}
const result = {};
for (const track of tracks) {
  await page.evaluate((t) => window.__game.startRace({ track: t, laps: 1, difficulty: 'normal', autopilot: false }), track);
  await page.evaluate(() => window.__game.debug.skipCountdown());
  const L = await page.evaluate(() => window.__game.race.track.length);
  const samples = [];
  for (let s = 20; s < L; s += step) {
    await page.evaluate((s) => window.__game.debug.placePlayer(s, 0, 20), s);
    await raf();
    samples.push({ s, ...(await page.evaluate(() => window.__game.debug.gpu())) });
  }
  const info = await page.evaluate(() => { const r = window.__game.race; let casters = 0, meshes = 0; r.scene.traverse(o => { if (o.isMesh || o.isInstancedMesh) { meshes++; if (o.castShadow) casters++; } }); return { meshes, casters, shadows: r.quality.shadows, lights: (() => { let n = 0; r.scene.traverse(o => { if (o.isLight) n++; }); return n; })() }; });
  const calls = samples.map(x => x.calls), tris = samples.map(x => x.triangles);
  const peak = samples.reduce((a, b) => (b.calls > a.calls ? b : a));
  const last = samples[samples.length - 1];
  result[track] = { peakCalls: Math.max(...calls), meanCalls: Math.round(calls.reduce((a, b) => a + b, 0) / calls.length), peakTris: Math.max(...tris), meanTris: Math.round(tris.reduce((a, b) => a + b, 0) / tris.length), peakAt: peak.s, ...info, geometries: last.geometries, textures: last.textures, programs: last.programs };
  const r = result[track];
  console.log(`${track.padEnd(14)} calls peak ${r.peakCalls} (s=${r.peakAt}) mean ${r.meanCalls} | tris peak ${(r.peakTris / 1000).toFixed(0)}k mean ${(r.meanTris / 1000).toFixed(0)}k | meshes ${r.meshes} casters ${r.casters} lights ${r.lights} | geo ${r.geometries} tex ${r.textures} prog ${r.programs}`);
}
if (args.includes('--budget')) for (const [t, r] of Object.entries(result)) { if (r.peakCalls > BUDGET.calls || r.peakTris > BUDGET.tris) { over++; console.log(`OVER BUDGET: ${t}: ${r.peakCalls} calls (max ${BUDGET.calls}), ${r.peakTris} tris (max ${BUDGET.tris})`); } }
console.log(g.errors.length ? 'ERRORS:\n' + [...new Set(g.errors)].join('\n') : 'No page errors.');
await g.close();
process.exit(g.errors.length || over ? 1 : 0);
