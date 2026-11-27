// Screenshots of every item / ability in action:  node tools/itemshots.mjs [scenario ...]   -> tools/out/item-<name>-<n>.png
// The game loop is paused and stepped manually (race.update + hud.update at 60 Hz) so shots are deterministic.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const OUT = path.join(here, 'out'); fs.mkdirSync(OUT, { recursive: true });
const want = process.argv.slice(2);

// Each scenario: setup (page JS, may use H = ItemTests.helpers, P = player racer, others = AI racers), then [seconds, shotName?] steps.
const SC = {
  boxes: { setup: `const b = race.itemBoxes[4]; H.put(P, b.s - 38, 0, 24); H.drive(P); race.camera.snap(P.kart); for (const bb of race.itemBoxes) { bb.active = true; bb.respawn = 0; }`, steps: [[0.2, 'a'], [1.0, 'b']] },
  roulette: { setup: `const b = race.itemBoxes[5]; b.active = true; H.put(P, b.s - 14, b.lat / race.track.frameAt(b.s).hw, 22); H.drive(P); race.camera.snap(P.kart);`, steps: [[0.75, 'burst'], [0.5, 'roll'], [0.9, 'got']] },
  chili: { setup: `const s0 = H.straight(260); H.put(P, s0, 0, 20); H.drive(P); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'chili');`, steps: [[0.2, 'held'], ['use', 0], [0.35, 'boost'], [0.8, 'boost2']] },
  triple: { setup: `const s0 = H.straight(260); H.put(P, s0, 0, 20); H.drive(P); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'triple');`, steps: [[0.2, 'held'], ['use', 0], [0.3, 'one']] },
  coconut: { setup: `const s0 = H.straight(260), A = others[0]; H.put(P, s0, 0, 20); H.drive(P); H.put(A, s0 + 40, 0, 0); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'coconut');`, steps: [[0.2, 'held'], ['use', 0], [0.12, 'fly'], [0.22, 'impact'], [0.4, 'after']] },
  gull: { setup: `const s0 = H.straight(260), A = others[0]; H.put(P, s0, 0, 18); H.drive(P); H.put(A, s0 + 46, 0, 8); H.drive(A, 0.4); H.rank([A, P, ...others.slice(1)]); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'gull');`, steps: [[0.2, 'held'], ['use', 0], [0.25, 'fly'], [0.4, 'fly2'], [0.5, 'near'], [0.4, 'strike'], [0.4, 'after']] },
  crab: { setup: `const s0 = H.straight(300), A = others[0]; H.put(A, s0 + 100, 0, 0); race.items.giveItem(A.kart, 'crab'); race.items.useItem(A.kart, {force:true}); const tl = race.items.traps[0].lat / race.track.frameAt(s0 + 100).hw; H.put(P, s0 + 58, tl, 20); H.drive(P); race.camera.snap(P.kart); race.simulate(0.3);`, steps: [[0.4, 'approach'], [0.4, 'near'], [0.3, 'close'], [0.2, 'brink'], [0.3, 'hit'], [0.6, 'after']] },
  slick: { setup: `const s0 = H.straight(300), A = others[0]; H.put(A, s0 + 100, 0, 0); race.items.giveItem(A.kart, 'slick'); race.items.useItem(A.kart, {force:true}); const tl = race.items.traps[0].lat / race.track.frameAt(s0 + 100).hw; H.put(P, s0 + 58, tl, 20); H.drive(P); race.camera.snap(P.kart); race.simulate(0.3);`, steps: [[0.4, 'approach'], [0.4, 'near'], [0.3, 'close'], [0.2, 'brink'], [0.35, 'hit'], [0.7, 'slide']] },
  bubble: { setup: `const s0 = H.straight(260); H.put(P, s0, 0, 20); H.drive(P); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'bubble');`, steps: [[0.2, 'held'], ['use', 0], [0.2, 'up'], [1.0, 'on']] },
  jelly: { setup: `const s0 = H.straight(260), [A, B] = others; H.put(P, s0, 0, 16); H.drive(P); H.put(A, s0 + 9, 0.5, 10); H.drive(A, 0.6); H.put(B, s0 + 6, -0.5, 10); H.drive(B, 0.6); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'jelly');`, steps: [[0.2, 'held'], ['use', 0], [0.15, 'zap'], [0.3, 'zap2'], [0.8, 'after']] },
  storm: { setup: `const s0 = H.straight(260), [A, B] = others; H.put(P, s0, 0, 20); H.drive(P); H.put(A, s0 + 25, 0.3, 20); H.drive(A); H.put(B, s0 + 40, -0.3, 20); H.drive(B); H.rank([B, A, P, ...others.slice(2)]); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'storm');`, steps: [[0.2, 'held'], ['use', 0], [0.25, 'blast'], [0.7, 'swirl']] },
  storm_victim: { setup: `const s0 = H.straight(260), [A] = others; H.put(P, s0 + 30, 0, 20); H.drive(P); H.put(A, s0, 0, 20); H.drive(A); H.rank([P, A, ...others.slice(1)]); race.camera.snap(P.kart); race.items.giveItem(A.kart, 'storm'); race.items.useItem(A.kart, {force:true});`, steps: [[0.3, 'in'], [1.2, 'blind'], [2.4, 'clearing']] },
  anchor: { setup: `const s0 = H.straight(300), [A] = others; H.put(P, s0 + 70, 0, 22); H.drive(P); H.put(A, s0, 0, 18); H.drive(A); H.rank([P, ...others]); race.camera.snap(P.kart); race.items.giveItem(A.kart, 'anchor'); race.items.useItem(A.kart, {force:true});`, steps: [[0.4, 'warn'], [0.9, 'warn2'], [0.85, 'fall'], [0.3, 'impact'], [0.5, 'after']] },
  overclock: { setup: `const s0 = H.straight(260); H.put(P, s0, 0, 20); H.drive(P); race.camera.snap(P.kart);`, steps: [['ability', 'overclock'], [0.35, 'burn'], [1.0, 'burn2']] },
  foghorn: { setup: `const s0 = H.straight(260), [A, B] = others; H.put(P, s0, 0, 15); H.drive(P); H.put(A, s0 + 10, 0.5, 14); H.drive(A, 0.6); H.put(B, s0 + 7, -0.5, 14); H.drive(B, 0.6); race.camera.snap(P.kart);`, steps: [['ability', 'foghorn'], [0.15, 'blast'], [0.4, 'blast2'], [0.8, 'after']] },
  big_wave: { setup: `const s0 = H.straight(300), [A] = others; H.put(P, s0, 0, 20); H.drive(P); H.put(A, s0 + 50, 0.2, 14); H.drive(A, 0.5); race.camera.snap(P.kart);`, steps: [['ability', 'big_wave'], [0.4, 'wave'], [1.2, 'wave2'], [1.5, 'wash']] },
  ink_cloud: { setup: `const s0 = H.straight(260), [A] = others; H.put(P, s0 + 40, 0, 20); H.drive(P); H.put(A, s0, 0, 20); H.drive(A); H.rank([P, A, ...others.slice(1)]); race.camera.snap(P.kart);`, steps: [['abilityOther', 'ink_cloud'], [0.4, 'splat'], [2.0, 'splat2'], [2.4, 'fade']] },
  magnet: { setup: `const tr = race.track, c0 = tr.coins[0]; H.put(P, c0.s - 6, 0, 18); H.drive(P); const A = others[0]; H.put(A, c0.s + 8, 0.2, 18); H.drive(A, 0.7); race.items.giveItem(A.kart, 'storm'); race.camera.snap(P.kart);`, steps: [['ability', 'magnet'], [0.2, 'pull'], [0.5, 'pull2']] },
  hot_pie: { setup: `const s0 = H.straight(260), [A] = others; H.put(P, s0, 0, 20); H.drive(P); H.put(A, s0 + 45, 0, 0); race.camera.snap(P.kart);`, steps: [['ability', 'hot_pie'], [0.25, 'pies'], [0.35, 'impact'], [0.4, 'after']] },
  ghost_run: { setup: `const s0 = H.straight(260), [A] = others; H.put(P, s0, 0, 20); H.drive(P); H.put(A, s0 + 6, 0.25, 20); H.drive(A, 0.9); race.camera.snap(P.kart);`, steps: [['ability', 'ghost_run'], [0.4, 'ghost'], [1.5, 'ghost2']] },
  parrot: { setup: `const s0 = H.straight(260), [A] = others; H.put(P, s0, 0, 18); H.drive(P); H.put(A, s0 + 80, 0, 0); H.rank([A, P, ...others.slice(1)]); race.camera.snap(P.kart);`, steps: [['ability', 'parrot'], [0.5, 'fly'], [1.2, 'fly2'], [1.5, 'peck']] },
  gull_close: { setup: `const s0 = H.straight(260), A = others[0]; H.put(P, s0, 0, 0); H.put(A, s0 + 90, 0, 0); H.rank([A, P, ...others.slice(1)]); race.camera.snap(P.kart); race.items.giveItem(P.kart, 'gull'); race.items.useItem(P.kart, {force:true});`, steps: [[0.12, 'a'], [0.12, 'b'], [0.2, 'c']] },
  parrot_close: { setup: `const s0 = H.straight(260), A = others[0]; H.put(P, s0, 0, 0); H.put(A, s0 + 90, 0, 0); H.rank([A, P, ...others.slice(1)]); race.camera.snap(P.kart); race.items.useAbility(P.kart, {force:true, abilityId:'parrot'});`, steps: [[0.12, 'a'], [0.12, 'b'], [0.2, 'c']] },
  warn_gull: { setup: `const s0 = H.straight(300), [A] = others; H.put(P, s0 + 100, 0, 20); H.drive(P); H.put(A, s0, 0, 20); H.drive(A); H.rank([P, A, ...others.slice(1)]); race.camera.snap(P.kart); race.items.giveItem(A.kart, 'gull'); race.items.useItem(A.kart, {force:true});`, steps: [[0.8, 'warn'], [1.2, 'warn2']] },
};

const port = 6500 + Math.floor(Math.random() * 400);
const server = await startServer(port);
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); break; } catch { /* next */ }
}
const page = await browser.newPage({ viewport: { width: 1280, height: 720 } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error' && !/menus\.css|404/.test(m.text())) errors.push('console.error: ' + m.text()); });
await page.goto(`http://127.0.0.1:${port}/?autostart=1&mute=1`, { waitUntil: 'load' });
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 40000 });
await page.addScriptTag({ path: path.join(here, 'itemtests.js') });
await page.evaluate(() => window.ItemTests.init());

for (const name of want.length ? want : Object.keys(SC)) {
  const sc = SC[name]; if (!sc) { console.log('unknown scenario', name); continue; }
  await page.evaluate(`(() => {
    const H = ItemTests.helpers, race = H.start(); window.__game.paused = true;
    window.__sc = { race, H, P: race.player, others: race.racers.filter(r => !r.isPlayer) };
    window.__step = (sec) => { const n = Math.max(1, Math.round(sec * 60)); for (let i = 0; i < n; i++) { race.update(1 / 60); window.__game.hud && window.__game.hud.update(1 / 60); } };
    const { P, others } = window.__sc;
    ${sc.setup}
  })()`);
  let n = 0;
  for (const [a, b] of sc.steps) {
    if (a === 'use') { await page.evaluate(() => { const { race, P } = window.__sc; race.items.useItem(P.kart, { force: true }); }); continue; }
    if (a === 'ability') { await page.evaluate((id) => { const { race, P } = window.__sc; race.items.useAbility(P.kart, { force: true, abilityId: id }); }, b); continue; }
    if (a === 'abilityOther') { await page.evaluate((id) => { const { race, others } = window.__sc; race.items.useAbility(others[0].kart, { force: true, abilityId: id }); }, b); continue; }
    await page.evaluate((s) => window.__step(s), a);
    await page.waitForTimeout(260);
    const file = path.join(OUT, `item-${name}-${++n}-${b}.png`);
    await page.screenshot({ path: file });
    console.log('shot:', path.relative(process.cwd(), file));
  }
}
console.log(errors.length ? 'ERRORS:\n' + [...new Set(errors)].join('\n') : 'No page errors.');
await browser.close(); server.close();
process.exit(errors.length ? 1 : 0);
