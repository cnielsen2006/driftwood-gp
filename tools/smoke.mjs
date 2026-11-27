// Headless smoke test. Starts its own server on a free port, loads the game,
// optionally auto-starts a race with the player on autopilot, then reports.
//
//   node tools/smoke.mjs [--query "autostart=1&track=coconut_cove&autopilot=1"]
//                        [--seconds 20] [--out shot.png] [--shots 3]
//                        [--eval "window.__game.debug.state()"] [--width 1280] [--height 720]
//
// Exit code 1 if the page threw errors / logged console.error, or never became ready.
// Prints: console errors, window.__game.debug.state() JSON (if present), screenshot paths.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import path from 'node:path';

const args = process.argv.slice(2);
const opt = (name, def) => { const i = args.indexOf('--' + name); return i >= 0 ? args[i + 1] : def; };
const query = opt('query', 'autostart=1&autopilot=1');
const pagePath = opt('page', '');   // e.g. tools/modelviewer.html (page must set window.__game = { ready: true })
const seconds = Number(opt('seconds', 15));
const out = opt('out', 'smoke.png');
const shots = Number(opt('shots', 1));
const evalExpr = opt('eval', null);
const width = Number(opt('width', 1280)), height = Number(opt('height', 720));

const server = await startServer(0);   // free port
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try {
    browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] });
    break;
  } catch (e) { /* try next */ }
}
if (!browser) { console.error('Could not launch Chrome or Edge'); process.exit(2); }

const page = await browser.newPage({ viewport: { width, height } });
const errors = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error') errors.push('console.error: ' + m.text()); });
page.on('requestfailed', r => errors.push('requestfailed: ' + r.url()));
page.on('response', r => { if (r.status() >= 400 && !r.url().endsWith('favicon.ico')) errors.push(`http ${r.status()}: ${r.url()}`); });

let failed = false;
try {
  await page.goto(`http://127.0.0.1:${port}/${pagePath}?${query}`, { waitUntil: 'load' });
  await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 30000 });
  for (let i = 0; i < shots; i++) {
    await page.waitForTimeout((seconds * 1000) / shots);
    const file = shots === 1 ? out : out.replace(/(\.\w+)$/, `-${i + 1}$1`);
    await page.screenshot({ path: file });
    console.log('screenshot:', path.resolve(file));
  }
  const state = await page.evaluate(() => (window.__game.debug && window.__game.debug.state) ? window.__game.debug.state() : null);
  console.log('state:', JSON.stringify(state, null, 1));
  if (evalExpr) console.log('eval:', JSON.stringify(await page.evaluate(evalExpr), null, 1));
} catch (e) {
  failed = true;
  console.error('SMOKE FAILURE:', e.message);
  try { await page.screenshot({ path: out }); console.log('screenshot:', path.resolve(out)); } catch {}
}
if (errors.length) { console.log('ERRORS (' + errors.length + '):\n' + [...new Set(errors)].slice(0, 30).join('\n')); }
else console.log('No page errors.');
await browser.close();
server.close();
process.exit(failed || errors.length ? 1 : 0);
