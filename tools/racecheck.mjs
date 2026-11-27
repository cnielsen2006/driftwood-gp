// Fast-forwarded full races on a track at several difficulties; reports finish times, respawns, wall hits, stuck karts.
//   node tools/racecheck.mjs --track mossy_ruins [--diff easy,normal,hard] [--laps 3]
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const track = opt('track', 'coconut_cove'), diffs = opt('diff', 'easy,normal,hard').split(','), laps = Number(opt('laps', 3));
const server = await startServer(0);   // free port
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist'] }); break; } catch { /* next */ }
}
const page = await browser.newPage({ viewport: { width: 640, height: 360 } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error') errors.push('console.error: ' + m.text()); });
await page.goto(`http://127.0.0.1:${port}/?mute=1`, { waitUntil: 'load' });
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 30000 });
for (const diff of diffs) {
  const res = await page.evaluate(async ([track, diff, laps]) => {
    const { events } = await import('/src/core/events.js');
    const g = window.__game;
    g.debug.startQuickRace({ track, laps, difficulty: diff, autopilot: true });
    const race = g.race;
    const stat = new Map(race.racers.map(r => [r.name, { respawn: 0, wall: 0, hardWall: 0, reasons: {}, stuck: 0, lowT: 0, where: [] }]));
    const offR = events.on('respawn', (d) => { const s = stat.get(d.racer.name); if (!s) return; s.respawn++; s.reasons[d.reason] = (s.reasons[d.reason] || 0) + 1; s.where.push(+d.racer.kart.q.s.toFixed(0)); });
    const offW = events.on('wall', (d) => { const s = stat.get(d.racer.name); if (!s) return; s.wall++; if (d.strength > 8) s.hardWall++; });
    g.debug.skipCountdown();
    let t = 0; const lows = new Map();
    while (!race.racers.every(r => r.finished) && t < 500) {  // keep going past the results timeout so slower AI can finish too
      for (let k = 0; k < 20; k++) {
        race.simulate(0.5); t += 0.5;
        for (const r of race.racers) { const s = stat.get(r.name); if (!r.finished && Math.abs(r.kart.vF) < 1.0 && race.phase !== 'countdown') { s.lowT += 0.5; } else s.lowT = Math.max(0, s.lowT - 0.5); if (s.lowT >= 3) { s.stuck++; s.lowT = 0; s.where.push('stuck@' + r.kart.q.s.toFixed(0)); } }
        if (race.racers.every(r => r.finished)) break;
      }
    }
    offR && offR(); offW && offW();
    const st = race.getState();
    return { diff, simTime: +t.toFixed(1), results: !!race.results, racers: st.racers.map(r => ({ name: r.name, pos: r.position, fin: r.finished, time: r.finishTime, best: r.bestLap, ...stat.get(r.name) })) };
  }, [track, diff, laps]);
  const fin = res.racers.filter(r => r.fin);
  console.log(`== ${track} ${res.diff}: results=${res.results} finished=${fin.length}/8 simTime=${res.simTime}`);
  for (const r of res.racers.sort((a, b) => a.pos - b.pos)) console.log(`  ${String(r.pos).padStart(2)} ${r.name.padEnd(8)} fin=${r.fin ? r.time : 'NO'} bestLap=${r.best} respawn=${r.respawn}(${JSON.stringify(r.reasons)}) walls=${r.wall} hard=${r.hardWall} stuck=${r.stuck} ${r.where.length ? 'at ' + r.where.join(',') : ''}`);
}
console.log(errors.length ? 'ERRORS:\n' + [...new Set(errors)].join('\n') : 'No page errors.');
await browser.close(); server.close();
