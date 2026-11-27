// Scripted browser probe for visual checks:  node tools/probe.mjs --query "autostart=1" --steps steps.json [--width 1280 --height 720]
// steps: [{ "eval": "js" }, { "wait": ms }, { "down": "ArrowUp" }, { "up": "ArrowUp" }, { "shot": "tools/out/a.png" }, { "log": "js" }]
// `eval`/`log` run in the page (log prints the JSON result). Errors from the page are reported at the end.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import fs from 'node:fs';
import path from 'node:path';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const query = opt('query', 'autostart=1');
const steps = JSON.parse(fs.readFileSync(opt('steps'), 'utf8'));
const width = Number(opt('width', 1280)), height = Number(opt('height', 720));
const server = await startServer(0);   // free port
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); break; } catch { /* next */ }
}
const page = await browser.newPage({ viewport: { width, height } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
const warnings = [];
page.on('console', m => { if (m.type() === 'error') errors.push('console.error: ' + m.text()); else if (m.type() === 'warning') warnings.push(m.text()); });
await page.goto(`http://127.0.0.1:${port}/?${query}`, { waitUntil: 'load' });
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 30000 });
for (const s of steps) {
  if (s.eval) await page.evaluate(s.eval);
  if (s.log) console.log('log:', JSON.stringify(await page.evaluate(s.log)));
  if (s.wait) await page.waitForTimeout(s.wait);
  if (s.down) await page.keyboard.down(s.down);
  if (s.up) await page.keyboard.up(s.up);
  if (s.press) await page.keyboard.press(s.press);
  if (s.shot) { fs.mkdirSync(path.dirname(s.shot), { recursive: true }); await page.screenshot({ path: s.shot }); console.log('shot:', path.resolve(s.shot)); }
}
if (warnings.length) console.log('WARNINGS:\n' + [...new Set(warnings)].slice(0, 10).join('\n'));
console.log(errors.length ? 'ERRORS:\n' + [...new Set(errors)].join('\n') : 'No page errors.');
await browser.close(); server.close();
process.exit(errors.length ? 1 : 0);
