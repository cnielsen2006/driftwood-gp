// Balance probe (fast-forwarded, no rendering).
//   node tools/balance.mjs [--tracks a,b] [--diff easy,normal,hard] [--seeds 3] [--laps 3] [--json out.json]
// For every track x difficulty:
//   clean  = 8 AI, items off, no human -> mean lap time (laps 2+) and its spread   (pure difficulty / track pace)
//   field  = autopiloted player + 7 AI, items + rubber-banding on, several seeds    -> player finishing positions, item hits taken,
//            hazard hits on AI vs player, respawns/stuck counts, wall hits
// Exit code 1 if lap times are not ordered easy > normal > hard on some track, or a race fails to finish.
import { openGame } from './lib/browser.mjs';
import fs from 'node:fs';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const ALL = ['coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'];
const tracks = opt('tracks', ALL.join(',')).split(',');
const diffs = opt('diff', 'easy,normal,hard').split(',');
const seeds = Number(opt('seeds', 3));
const laps = Number(opt('laps', 3));
const pilot = opt('pilot', 'normal');
const skipField = args.includes('--no-field');

const g = await openGame({ query: 'mute=1&quality=low' });
const { page } = g;

const run = (cfg) => page.evaluate(async (cfg) => {
  const { Race, buildRoster } = await import('/src/race/Race.js');
  const { events } = await import('/src/core/events.js');
  const { AIDriver } = await import('/src/ai/AIDriver.js');
  const meta = window.__game.meta;
  const mk = (isHuman) => {
    // same roster the menus build: player on the starter kart, 7 rivals on the other karts
    const p = meta.playerSpec('dune_hopper', 'pepper', {});
    const rivals = meta.buildRivals({ playerKartId: 'dune_hopper', playerDriverId: 'pepper', difficulty: cfg.diff, seed: cfg.seed });
    return [p, ...rivals].map(r => (isHuman || !r.isPlayer ? r : { ...r, isPlayer: false, ai: { difficulty: cfg.diff } }));
  };
  const race = Race.create({ track: cfg.track, racers: mk(cfg.human), laps: cfg.laps, difficulty: cfg.diff, mode: 'race', autopilot: false, items: cfg.items, abilities: cfg.items, seed: cfg.seed, quality: { shadows: false, particles: false }, aspect: 16 / 9 });
  if (cfg.human) { const p = race.player; p.controller = new AIDriver(p.kart, race, { difficulty: cfg.pilot || 'normal', rubber: false, skill: 1, seed: 4242 }); p.autoCtl = true; }
  const stat = new Map(race.racers.map(r => [r.name, { hits: {}, aiHits: 0, respawn: 0, wall: 0, stuck: 0, lowT: 0 }]));
  const offs = [
    events.on('hit', (d) => { const s = stat.get(d.racer?.name); if (s && ['lava_burst', 'penguin', 'cannonball'].includes(d.source)) s.hits[d.source] = (s.hits[d.source] || 0) + 1; }),
    events.on('item:hit', (d) => { const s = stat.get(d.racer?.name); if (s && d.type !== 'slow') s.items = (s.items || 0) + 1; }),
    events.on('respawn', (d) => { const s = stat.get(d.racer?.name); if (s) s.respawn++; }),
    events.on('wall', (d) => { const s = stat.get(d.racer?.name); if (s) s.wall++; }),
  ];
  race.cdRemaining = 0.001;
  let t = 0;
  while (!race.results && t < 600) {
    race.simulate(0.5); t += 0.5;
    for (const r of race.racers) { const s = stat.get(r.name); if (!r.finished) { s.live = (s.live || 0) + 0.5; const k = r.kart; if (k.spinTime > 0 || k.stunTime > 0 || k.slideTime > 0 || k.respawnT >= 0) s.down = (s.down || 0) + 0.5; if (k.spinTime > 0 || k.stunTime > 0) { s.run = (s.run || 0) + 0.5; s.maxRun = Math.max(s.maxRun || 0, s.run); } else s.run = 0; } if (!r.finished && Math.abs(r.kart.vF) < 1 && race.phase !== 'countdown') { s.lowT += 0.5; if (s.lowT >= 3) { s.stuck++; s.lowT = 0; } } else s.lowT = 0; }
    if (race.racers.every(r => r.finished)) break;
  }
  for (const o of offs) o && o();
  const out = race.racers.map(r => ({ name: r.name, isPlayer: r.isPlayer, pos: r.position, finished: r.finished, time: r.finishTime, laps: r.lapTimes.slice(), kart: r.kartDef.id, ...stat.get(r.name) }));
  const items = race.items?.stats || null;
  race.dispose();
  return { simTime: t, racers: out, items };
}, cfg);

const mean = (a) => a.reduce((x, y) => x + y, 0) / (a.length || 1);
const sd = (a) => { const m = mean(a); return Math.sqrt(mean(a.map(x => (x - m) ** 2))); };
const summary = {}; let bad = 0;
for (const track of tracks) {
  summary[track] = {};
  for (const diff of diffs) {
    const clean = await run({ track, diff, laps, seed: 11, human: false, items: false });
    const lapT = clean.racers.flatMap(r => r.laps.slice(1));
    const unfinished = clean.racers.filter(r => !r.finished).length;
    if (unfinished) { console.log(`!! ${track} ${diff}: ${unfinished} AI did not finish (clean)`); bad++; }
    const entry = { clean: { lap: +mean(lapT).toFixed(2), sd: +sd(lapT).toFixed(2), fastest: +Math.min(...lapT).toFixed(2), slowest: +Math.max(...lapT).toFixed(2), finishAll: +mean(clean.racers.map(r => r.time ?? 0)).toFixed(1) } };
    if (!skipField) {
      const pos = [], hz = { ai: 0, player: 0 }, itemHits = { ai: 0, player: 0 }, dis = { ai: [], player: [] }, misc = { respawn: 0, stuck: 0, wall: 0, unfinishedAtResults: 0 }; const hzBy = {};
      for (let s = 1; s <= seeds; s++) {
        const f = await run({ track, diff, laps, seed: s * 7 + 3, human: true, items: true, pilot });
        for (const r of f.racers) {
          if (r.isPlayer) pos.push(r.pos);
          misc.respawn += r.respawn; misc.stuck += r.stuck; misc.wall += r.wall; if (!r.finished) misc.unfinishedAtResults++;
          for (const [src, n] of Object.entries(r.hits)) { hz[r.isPlayer ? 'player' : 'ai'] += n; hzBy[src] = hzBy[src] || { ai: 0, player: 0 }; hzBy[src][r.isPlayer ? 'player' : 'ai'] += n; }
          itemHits[r.isPlayer ? 'player' : 'ai'] += r.items || 0; dis[r.isPlayer ? 'player' : 'ai'].push((r.down || 0) / Math.max(1, r.live || 1));
        }
      }
      const avg = (a) => +(mean(a) * 100).toFixed(1); entry.field = { downPct: { ai: avg(dis.ai), player: avg(dis.player), aiMax: +(Math.max(...dis.ai) * 100).toFixed(1) }, playerPos: pos, hazardHits: hz, hazardBy: hzBy, itemHits, ...misc };
    }
    summary[track][diff] = entry;
    console.log(`${track.padEnd(14)} ${diff.padEnd(6)} lap ${entry.clean.lap.toFixed(2)} (sd ${entry.clean.sd}, ${entry.clean.fastest}-${entry.clean.slowest})` + (entry.field ? `  player pos ${JSON.stringify(entry.field.playerPos)} hz ${JSON.stringify(entry.field.hazardBy)} itemHits ${JSON.stringify(entry.field.itemHits)} down% ${JSON.stringify(entry.field.downPct)} respawn ${entry.field.respawn} stuck ${entry.field.stuck} unfin ${entry.field.unfinishedAtResults}` : ''));
  }
  const L = diffs.map(d => summary[track][d].clean.lap);
  const ordered = L.every((v, i) => i === 0 || v < L[i - 1] - 0.3);
  if (!ordered) { console.log(`!! ${track}: lap times not ordered by difficulty: ${diffs.map((d, i) => d + '=' + L[i]).join(' ')}`); bad++; }
}
if (opt('json')) fs.writeFileSync(opt('json'), JSON.stringify(summary, null, 1));
console.log(g.errors.length ? 'ERRORS:\n' + [...new Set(g.errors)].join('\n') : 'No page errors.');
await g.close();
process.exit(bad || g.errors.length ? 1 : 0);
