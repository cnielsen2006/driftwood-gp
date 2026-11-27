// Scenario runner: node tools/e2e.mjs <scenario.mjs> [--width 1280 --height 720] [--query "mute=1"] [--touch]
// The scenario module exports `default async function (t)` with helpers:
//   t.page, t.eval(expr|fn, arg), t.state(), t.key('Enter'), t.keys(['ArrowDown','Enter']), t.click(selector|text), t.shot(name), t.wait(ms),
//   t.waitFor(fnOrExpr, timeout), t.screen(), t.check(cond, message), t.log(...)
// Screenshots go to tools/out/<name>.png. Exit code 1 on page errors or failed checks.
import { chromium } from 'playwright-core';
import { startServer } from './serve.js';
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const scenario = args.find(a => !a.startsWith('--') && a.endsWith('.mjs'));
const width = Number(opt('width', 1280)), height = Number(opt('height', 720));
const query = opt('query', 'mute=1&quality=low');
const touch = args.includes('--touch');
const outDir = path.resolve(opt('out', 'tools/out'));
fs.mkdirSync(outDir, { recursive: true });

const server = await startServer(0);   // free port
const port = server.address().port;
let browser;
for (const channel of ['chrome', 'msedge']) {
  try { browser = await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); break; } catch { /* next */ }
}
const context = await browser.newContext({ viewport: { width, height }, hasTouch: touch, isMobile: touch, deviceScaleFactor: 1 });
const page = await context.newPage();
const errors = [], failed = [];
page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
page.on('console', m => { if (m.type() === 'error') errors.push('console.error: ' + m.text()); });
page.on('requestfailed', r => errors.push('requestfailed: ' + r.url()));
page.on('response', r => { if (r.status() >= 400 && !r.url().endsWith('favicon.ico')) errors.push(`http ${r.status()}: ${r.url()}`); });

const t = {
  page, outDir, port,
  url: (q = query) => `http://127.0.0.1:${port}/?${q}`,
  async open(q = query) { await page.goto(t.url(q), { waitUntil: 'load' }); await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 30000 }); await t.wait(300); },
  eval: (f, a) => page.evaluate(f, a),
  state: () => page.evaluate(() => window.__game.debug.state()),
  screen: () => page.evaluate(() => window.__game.screen),
  key: async (k, wait = 120) => { await page.keyboard.press(k); await t.wait(wait); },
  keys: async (list, wait = 120) => { for (const k of list) await t.key(k, wait); },
  async click(sel, wait = 200) { if (/^[.#\[]/.test(sel)) await page.click(sel); else await page.getByText(sel, { exact: false }).first().click(); await t.wait(wait); },
  wait: (ms) => page.waitForTimeout(ms),
  async waitFor(f, timeout = 15000, arg) { await page.waitForFunction(f, arg, { timeout }); },
  async shot(name) { const file = path.join(outDir, name.endsWith('.png') ? name : name + '.png'); await page.screenshot({ path: file }); console.log('shot:', file); return file; },
  focused: () => page.evaluate(() => { const a = document.activeElement; return a && a !== document.body ? (a.dataset.key || a.className + ':' + (a.textContent || '').trim().slice(0, 24)) : null; }),
  check(cond, msg) { if (!cond) { failed.push(msg); console.log('CHECK FAILED:', msg); } else console.log('ok:', msg); },
  log: (...a) => console.log(...a.map(x => (typeof x === 'string' ? x : JSON.stringify(x)))),
};

try {
  const mod = await import(pathToFileURL(path.resolve(scenario)).href);
  await mod.default(t);
} catch (e) { console.error('SCENARIO ERROR:', e.stack || e.message); failed.push('scenario threw'); try { await page.screenshot({ path: path.join(outDir, 'error.png') }); } catch { /* ignore */ } }
if (errors.length) console.log('PAGE ERRORS (' + errors.length + '):\n' + [...new Set(errors)].slice(0, 20).join('\n')); else console.log('No page errors.');
if (failed.length) console.log('FAILED CHECKS:', failed);
await browser.close(); server.close();
process.exit(errors.length || failed.length ? 1 : 0);
