// Compose web / Unity screenshot pairs side by side (web left, Unity right) for visual comparison.
//   node tools/sidebyside.mjs <outDir> <webA.png> <unityA.png> [<webB.png> <unityB.png> ...]     writes <outDir>/pair-01.png ...
import { chromium } from 'playwright-core';
import fs from 'node:fs';
import path from 'node:path';

const [out, ...files] = process.argv.slice(2);
fs.mkdirSync(out, { recursive: true });
let browser;
for (const channel of ['chrome', 'msedge']) { try { browser = await chromium.launch({ channel, headless: true }); break; } catch { /* next */ } }
const page = await browser.newPage({ viewport: { width: 1920, height: 540 } });
const data = (f) => 'data:image/png;base64,' + fs.readFileSync(f).toString('base64');
for (let i = 0; i + 1 < files.length; i += 2) {
  await page.setContent(`<body style="margin:0;background:#000;display:flex"><img src="${data(files[i])}" style="width:960px;height:540px"><img src="${data(files[i + 1])}" style="width:960px;height:540px"></body>`);
  await page.waitForFunction(() => [...document.images].every(im => im.complete));
  const file = path.join(out, `pair-${String(i / 2 + 1).padStart(2, '0')}.png`);
  await page.screenshot({ path: file });
  console.log(file);
}
await browser.close();
