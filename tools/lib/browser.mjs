// Shared helper for the image tools (sheet.mjs, crop.mjs): launches headless Chrome or Edge through playwright-core.
import { chromium } from 'playwright-core';

export async function launchBrowser() {
  for (const channel of ['chrome', 'msedge']) {
    try { return await chromium.launch({ channel, headless: true }); } catch { /* next */ }
  }
  throw new Error('Could not launch Chrome or Edge');
}
