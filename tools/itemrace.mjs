// Full-race soak test with everyone on AI (incl. the player's autopilot):
//   node tools/itemrace.mjs [--difficulty easy|normal|hard|all] [--track coconut_cove] [--laps 3] [--seeds 1]
// Fast-forwards with race.simulate(); reports finishes, stuck racers, and item / ability usage counts from the event bus.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const diffs = opt('difficulty', 'all') === 'all' ? ['easy', 'normal', 'hard'] : [opt('difficulty')];
const track = opt('track', 'coconut_cove'), laps = Number(opt('laps', 3)), seeds = Number(opt('seeds', 1));
const server = await startServer(0);   // free port
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); break; } catch { /* next */ }
}
const page = await browser.newPage({ viewport: { width: 640, height: 360 } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error' && !/404/.test(m.text())) errors.push('console.error: ' + m.text()); });
await page.goto(`http://127.0.0.1:${port}/?autostart=1&mute=1&quality=low`, { waitUntil: 'load' });
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 40000 });
await page.evaluate(async () => {
  const m = await import('/src/core/events.js');
  window.__cnt = null;
  const bump = (o, k) => { o[k] = (o[k] || 0) + 1; };
  for (const n of ['item:pickup', 'item:ready', 'item:use', 'item:hit', 'item:block', 'ability:use', 'respawn']) {
    m.events.on(n, (d) => {
      const c = window.__cnt; if (!c) return;
      const who = (d.kart || d.target)?.isPlayer ? 'player' : 'ai';
      bump(c, n); bump(c, n + ':' + who);
      if (n === 'item:use') bump(c.use, d.item);
      if (n === 'item:hit') bump(c.hit, d.item);
      if (n === 'ability:use') bump(c.abil, d.ability);
    });
  }
});
let bad = 0;
for (const diff of diffs) for (let seed = 1; seed <= seeds; seed++) {
  const r = await page.evaluate(({ diff, track, laps, seed }) => {
    const D = window.__game.debug;
    D.startQuickRace({ track, laps, difficulty: diff, autopilot: true, seed });
    const race = window.__game.race; D.skipCountdown();
    window.__cnt = { use: {}, hit: {}, abil: {} };
    const last = race.racers.map(r => ({ d: r.dist, t: 0 })); let stuck = [], t0 = performance.now();
    while (!race.results && race.time < 420) {
      race.simulate(2);
      race.racers.forEach((r, i) => {
        if (r.finished || r.kart.respawnT >= 0) { last[i] = { d: r.dist, t: race.time }; return; }
        if (r.dist - last[i].d > 6) last[i] = { d: r.dist, t: race.time };
        else if (race.time - last[i].t > 14 && !stuck.includes(r.name)) stuck.push(r.name);
      });
    }
    const st = race.getState();
    return { time: race.time, wall: ((performance.now() - t0) / 1000).toFixed(1), results: !!race.results, finished: race.racers.filter(r => r.finished).length, stuck, cnt: window.__cnt, items: st.items,
      order: race.results ? race.results.entries.map(e => `${e.position}.${e.name}${e.isPlayer ? '*' : ''}`).join(' ') : null };
  }, { diff, track, laps, seed });
  const c = r.cnt;
  console.log(`[${diff} seed ${seed}] race ${r.time.toFixed(0)}s (wall ${r.wall}s) results=${r.results} finished=${r.finished}/8 stuck=${JSON.stringify(r.stuck)}`);
  console.log(`   pickups ${c['item:pickup'] || 0} (ai ${c['item:pickup:ai'] || 0}) ready ${c['item:ready'] || 0} use ${c['item:use'] || 0} (ai ${c['item:use:ai'] || 0}, player ${c['item:use:player'] || 0}) hits ${c['item:hit'] || 0} blocks ${c['item:block'] || 0} abilities ${c['ability:use'] || 0} (ai ${c['ability:use:ai'] || 0}) respawns ${c['respawn'] || 0}`);
  console.log(`   uses ${JSON.stringify(c.use)}  hits ${JSON.stringify(c.hit)}  abilities ${JSON.stringify(c.abil)}`);
  console.log(`   order ${r.order}`);
  if (!r.results || r.finished < 8 || r.stuck.length || !(c['item:use:ai'] > 0)) bad++;
}
console.log(errors.length ? 'ERRORS:\n' + [...new Set(errors)].join('\n') : 'No page errors.');
await browser.close(); server.close();
process.exit(bad || errors.length ? 1 : 0);
