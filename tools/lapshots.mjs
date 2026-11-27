// Screenshots at chosen points of a lap (driving camera) and free-camera views.
//   node tools/lapshots.mjs --track mossy_ruins --s 0,100,200 [--lat 0] [--speed 20] [--out tools/out/mr] [--width 1280 --height 720]
//                           [--free "x,y,z,lx,ly,lz;x,y,z,lx,ly,lz"] [--query "difficulty=normal"] [--fov 64] [--back 1]
// Writes <out>-<s>.png / <out>-free<n>.png and prints gpu stats + page errors.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const track = opt('track', 'coconut_cove');
const sList = opt('s', '') ? opt('s', '').split(',').map(Number) : [];
const free = opt('free', '') ? opt('free', '').split(';').map(v => v.split(',').map(Number)) : [];
const lat = Number(opt('lat', 0)), speed = Number(opt('speed', 18));
const out = opt('out', `tools/out/${track}`);
const width = Number(opt('width', 1280)), height = Number(opt('height', 720));
const query = opt('query', '');
const port = 6800 + Math.floor(Math.random() * 90);
const server = await startServer(port);
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); break; } catch { /* next */ }
}
const page = await browser.newPage({ viewport: { width, height } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error') errors.push('console.error: ' + m.text()); });
await page.goto(`http://127.0.0.1:${port}/?autostart=1&track=${track}&mute=1&${query}`, { waitUntil: 'load' });
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 30000 });
fs.mkdirSync(path.dirname(out), { recursive: true });
await page.evaluate(() => { const d = window.__game.debug; d.skipCountdown(); d.simulate(1); });
for (const s of sList) {
  await page.evaluate(([s, lat, speed]) => { const g = window.__game; g.paused = false; g.debug.placePlayer(s, lat, speed); g.race.player.kart.speedScale = 0; }, [s, lat, speed]);
  await page.waitForTimeout(450);
  const file = `${out}-${String(s).padStart(4, '0')}.png`;
  await page.screenshot({ path: file });
  console.log('shot:', path.resolve(file));
}
let n = 0;
for (const f of free) {
  await page.evaluate(([x, y, z, lx, ly, lz, fov, nofog]) => {
    const g = window.__game, cam = g.race.camera.camera;
    g.paused = true; document.querySelectorAll('.screen').forEach(e => e.remove());
    cam.position.set(x, y, z); cam.lookAt(lx, ly, lz); if (fov) { cam.fov = fov; cam.updateProjectionMatrix(); }
    g.race.env.sky.position.copy(cam.position);
    if (nofog) g.race.scene.fog = null;
  }, [...f, Number(opt('fov', 0)), opt('nofog', '') === '1']);
  if (opt('evalfree', '')) await page.evaluate(opt('evalfree', ''));
  await page.waitForTimeout(500);
  const file = `${out}-free${++n}.png`;
  await page.screenshot({ path: file });
  console.log('shot:', path.resolve(file));
}
console.log('gpu:', JSON.stringify(await page.evaluate(() => window.__game.debug.gpu())));
console.log(errors.length ? 'ERRORS:\n' + [...new Set(errors)].join('\n') : 'No page errors.');
await browser.close(); server.close();
