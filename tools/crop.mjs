// node tools/crop.mjs in.png out.png x y w h [scale]   (zoomed crop of a 1280-wide screenshot)
import { launchBrowser } from './lib/browser.mjs';
import fs from 'node:fs';
const [inp, out, x, y, w, h, sc = 2] = process.argv.slice(2);
const b = await launchBrowser(); const p = await b.newPage({ viewport: { width: Number(w) * sc, height: Number(h) * sc } });
await p.setContent(`<body style="margin:0;overflow:hidden"><div style="width:${w * sc}px;height:${h * sc}px;background:url(data:image/png;base64,${fs.readFileSync(inp).toString('base64')}) -${x * sc}px -${y * sc}px / ${1280 * sc}px auto no-repeat"></div></body>`);
await p.screenshot({ path: out }); await b.close();
