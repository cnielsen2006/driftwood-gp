// Shared helper for headless-browser tools: starts the static server on a free port and launches Chrome/Edge with software GL.
//   const { page, errors, close, port } = await openGame({ query, width, height, touch });
// `errors` collects page errors / console.error / failed requests (favicon excluded).
import { chromium } from 'playwright-core';
import { startServer } from '../serve.js';

export async function launchBrowser() {
  for (const channel of ['chrome', 'msedge']) {
    try { return await chromium.launch({ channel, headless: true, args: ['--use-angle=swiftshader', '--enable-unsafe-swiftshader', '--ignore-gpu-blocklist', '--autoplay-policy=no-user-gesture-required'] }); } catch { /* next */ }
  }
  throw new Error('Could not launch Chrome or Edge');
}

export async function openGame({ query = 'mute=1&quality=low', width = 640, height = 360, touch = false, wait = true } = {}) {
  const server = await startServer(0);
  const port = server.address().port;
  const browser = await launchBrowser();
  const context = await browser.newContext({ viewport: { width, height }, hasTouch: touch, isMobile: touch, deviceScaleFactor: 1 });
  const page = await context.newPage();
  const errors = [];
  page.on('pageerror', e => errors.push('pageerror: ' + (e.stack || e.message)));
  page.on('console', m => { if (m.type() === 'error') errors.push('console.error: ' + m.text()); });
  page.on('requestfailed', r => errors.push('requestfailed: ' + r.url()));
  page.on('response', r => { if (r.status() >= 400 && !r.url().endsWith('favicon.ico')) errors.push(`http ${r.status()}: ${r.url()}`); });
  const open = async (q = query) => {
    await page.goto(`http://127.0.0.1:${port}/?${q}`, { waitUntil: 'load' });
    if (wait) await page.waitForFunction(() => window.__game && window.__game.ready, null, { timeout: 40000 });
  };
  await open();
  return { page, errors, port, open, close: async () => { await browser.close(); server.close(); } };
}
