// `npm test`: runs every meaningful automated check headlessly (Chrome / Edge via playwright-core, software GL) and exits non-zero on failure.
//   node tools/test.mjs [--jobs 6] [--only name,name] [--skip name,name] [--fast] [--list]
// Steps run in parallel (each in its own browser + server on a free port); logs land in tools/out/test-logs/<step>.log.
// --fast drops the slowest steps (full championships, per-track mode matrix) for a ~2 minute smoke run.
import { spawn } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const jobs = Number(opt('jobs', Math.max(2, Math.min(6, Math.floor(os.cpus().length / 3)))));
const only = opt('only', '') ? opt('only').split(',') : null, skip = opt('skip', '') ? opt('skip').split(',') : [];
const fast = args.includes('--fast');
const E = (file, env = {}, extra = []) => ({ cmd: ['tools/e2e.mjs', file, ...extra], env });
const T1 = 'coconut_cove,mossy_ruins,lantern_pier', T2 = 'cinder_peak,glacier_bay,wreckers_reef';

const STEPS = [
  { name: 'trackcheck', cmd: ['tools/trackcheck.mjs'], desc: 'static track checks: item boxes, coins, respawn spots, gap respawns, geometry' },
  { name: 'terrain', cmd: ['tools/terraincheck.mjs', 'coconut_cove', 'mossy_ruins', 'lantern_pier', 'cinder_peak', 'glacier_bay', 'wreckers_reef'], desc: 'terrain never pokes through the road' },
  { name: 'smoke', cmd: ['tools/smoke.mjs', '--query', 'autostart=1&autopilot=1&track=coconut_cove&mute=1', '--seconds', '4', '--out', 'tools/out/test-smoke.png'], desc: 'boot, autostart race, no console errors' },
  { name: 'items', cmd: ['tools/itemtest.mjs'], desc: 'all 10 items + 8 abilities (assertions run in the page)' },
  { name: 'balance', cmd: ['tools/balance.mjs', '--seeds', '2'], desc: 'AI lap times easy > normal > hard on every track, all AI finish, field results' },
  { name: 'perf', cmd: ['tools/perf.mjs', '--menu', '--budget', '--step', '80'], desc: 'draw-call / triangle budgets per track and for the menu backdrop' },
  { name: 'xitems', ...E('tools/scen/xitems.mjs'), desc: 'items x track features: lava gap, bridge crossing, tunnel anchor' },
  { name: 'respawn', ...E('tools/scen/respawn.mjs'), desc: 'respawn spots all around every lap + falling into the lava gap: safe, grounded, drives on' },
  { name: 'quality', ...E('tools/scen/quality.mjs', {}, ['--query', 'mute=1']), desc: 'quality presets scale cost; Auto fallback; settings show Auto' },
  { name: 'robust', ...E('tools/scen/robust.mjs'), desc: 'pause / resume / restart / quit in every phase, resize, hidden tab, finish edge cases, 10x restarts per track (no GPU growth)' },
  { name: 'quick', ...E('tools/scen/quick.mjs'), desc: 'quick race through the menus' },
  { name: 'timetrial', ...E('tools/scen/tt.mjs'), desc: 'time trial through the flow: record + ghost saved and replayed' },
  { name: 'garage', ...E('tools/scen/garage.mjs'), desc: 'garage: buy / equip / upgrade, coin maths, upgrades reach the physics' },
  { name: 'settings-save', ...E('tools/scen/misc.mjs'), desc: 'corrupt / future saves, sanitising, reset, locked cups, quit confirmation' },
  { name: 'resolution', ...E('tools/scen/res.mjs'), desc: 'resolution scale + shadows settings apply and persist' },
  { name: 'gamepad', ...E('tools/scen/pad.mjs'), desc: 'gamepad menu navigation' },
  { name: 'touch', ...E('tools/scen/touch.mjs', {}, ['--touch']), desc: 'touch controls' },
  { name: 'mouse-audio', ...E('tools/scen/mouse_audio.mjs'), desc: 'mouse-only menu walk, sfx / music call sites' },
  { name: 'menus', ...E('tools/scen/walk.mjs'), desc: 'keyboard walk of the menus' },
  { name: 'leak', ...E('tools/scen/leak.mjs'), desc: 'menu <-> race cycles: no GPU geometry / texture growth' },
  { name: 'cup-easy', slow: true, ...E('tools/scen/cupfull.mjs', { DIFF: 'easy', SHOTS: '0' }), desc: 'Sandcastle + Tempest championships (easy): results, standings, coins once, trophy, unlock, persistence' },
  { name: 'cup-normal', slow: true, ...E('tools/scen/cupfull.mjs', { DIFF: 'normal', SHOTS: '0' }), desc: 'both championships (normal)' },
  { name: 'cup-hard', slow: true, ...E('tools/scen/cupfull.mjs', { DIFF: 'hard', SHOTS: '0' }), desc: 'both championships (hard)' },
  { name: 'modes-a', slow: true, ...E('tools/scen/modes.mjs', { TRACKS: T1 }), desc: 'time trial (ghost, 3 chilis, no boxes) + quick race 1 and 5 laps: Coconut Cove, Mossy Ruins, Lantern Pier' },
  { name: 'modes-b', slow: true, ...E('tools/scen/modes.mjs', { TRACKS: T2 }), desc: "same for Cinder Peak, Glacier Bay, Wrecker's Reef" },
];

if (args.includes('--list')) { for (const s of STEPS) console.log(`${s.name.padEnd(14)} ${s.slow ? '(slow) ' : ''}${s.desc}`); process.exit(0); }
const todo = STEPS.filter(s => (!only || only.includes(s.name)) && !skip.includes(s.name) && !(fast && s.slow));
const logDir = path.join(root, 'tools/out/test-logs'); fs.mkdirSync(logDir, { recursive: true });

const run = (step) => new Promise((resolve) => {
  const t0 = Date.now(), log = fs.createWriteStream(path.join(logDir, step.name + '.log'));
  const p = spawn(process.execPath, step.cmd, { cwd: root, env: { ...process.env, ...(step.env || {}) } });
  const killer = setTimeout(() => { log.write('\n[test runner] TIMEOUT\n'); p.kill(); }, 12 * 60 * 1000);
  p.stdout.pipe(log, { end: false }); p.stderr.pipe(log, { end: false });
  p.on('close', (code) => { clearTimeout(killer); log.end(); resolve({ step, code, secs: (Date.now() - t0) / 1000 }); });
  p.on('error', (e) => { log.end(); resolve({ step, code: 99, secs: 0, err: e.message }); });
});

const results = []; let next = 0; const t0 = Date.now();
console.log(`Running ${todo.length} steps, ${jobs} at a time (logs: tools/out/test-logs/)\n`);
await Promise.all(Array.from({ length: jobs }, async () => {
  while (next < todo.length) {
    const step = todo[next++];
    const r = await run(step); results.push(r);
    console.log(`${r.code === 0 ? 'PASS' : 'FAIL'}  ${step.name.padEnd(14)} ${r.secs.toFixed(0).padStart(4)} s  ${step.desc}`);
  }
}));
const failed = results.filter(r => r.code !== 0);
for (const r of failed) {
  const text = fs.readFileSync(path.join(logDir, r.step.name + '.log'), 'utf8').split('\n');
  const bad = text.filter(l => /CHECK FAILED|FAIL|!!|ERROR|Error|OVER BUDGET|pageerror|console\.error/.test(l)).slice(0, 12);
  console.log(`\n--- ${r.step.name} (exit ${r.code}) ---\n${bad.join('\n') || text.slice(-12).join('\n')}`);
}
console.log(`\n${results.length - failed.length}/${results.length} steps passed in ${((Date.now() - t0) / 1000).toFixed(0)} s${failed.length ? '  FAILED: ' + failed.map(r => r.step.name).join(', ') : ''}`);
process.exit(failed.length ? 1 : 0);
