// Runs the in-page item tests (tools/itemtests.js):  node tools/itemtest.mjs [name ...]   (no names = all)
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const want = process.argv.slice(2);
const server = await startServer(0);   // free port
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); break; } catch { /* next */ }
}
const page = await browser.newPage({ viewport: { width: 640, height: 360 } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error' && !/menus\.css|404/.test(m.text())) errors.push('console.error: ' + m.text()); });
await page.goto(`http://127.0.0.1:${port}/?autostart=1&mute=1&quality=low`, { waitUntil: 'load' });
await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 40000 });
await page.addScriptTag({ path: path.join(here, 'itemtests.js') });
await page.evaluate(() => window.ItemTests.init());
const names = want.length ? want : await page.evaluate(() => window.ItemTests.names);
let fails = 0;
for (const n of names) {
  const r = await page.evaluate((n) => window.ItemTests.run(n), n);
  if (!r.pass) fails++;
  console.log(`${r.pass ? 'PASS' : 'FAIL'}  ${n}  ${JSON.stringify(r.notes)}`);
}
console.log(errors.length ? 'ERRORS:\n' + [...new Set(errors)].join('\n') : 'No page errors.');
console.log(fails ? `${fails} FAILED` : 'ALL PASSED');
await browser.close(); server.close();
process.exit(fails || errors.length ? 1 : 0);
