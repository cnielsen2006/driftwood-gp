// contact sheet: node tools/sheet.mjs out.png cols width img1 img2 ...   (contact sheet of screenshots, handy for reviewing many at once)
import { launchBrowser } from './lib/browser.mjs';
import fs from 'node:fs';
const [out, cols, w, ...imgs] = process.argv.slice(2);
const c = Number(cols), W = Number(w);
const html = `<body style="margin:0;background:#222;display:grid;grid-template-columns:repeat(${c},${W}px);gap:4px">` + imgs.map(f => `<div style="position:relative"><img style="width:${W}px;display:block" src="data:image/png;base64,${fs.readFileSync(f).toString('base64')}"><span style="position:absolute;left:4px;top:2px;color:#fff;font:12px monospace;background:#000a">${f.split(/[\/]/).pop()}</span></div>`).join('') + '</body>';
const b = await launchBrowser(); const p = await b.newPage({ viewport: { width: c * W + (c - 1) * 4, height: 400 } });
await p.setContent(html); await p.waitForTimeout(300); await p.screenshot({ path: out, fullPage: true }); await b.close();
