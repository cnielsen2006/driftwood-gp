// Offline track designer aid: node tools/trackview.mjs <trackId> [--out tools/out/<id>-map.png] [--scale N]
// Prints length / curvature / AI speed stats / self-overlap report and draws a top-down map PNG
// (road width, AI speed colouring, pads, ramps, boxes, coins, 100 m ticks, section styles).
import { Track } from '../src/track/Track.js';
import { startServer } from './serve.js';
import { chromium } from 'playwright-core';
import path from 'node:path';
import { pathToFileURL } from 'node:url';

const args = process.argv.slice(2);
const id = args[0];
const opt = (n, d) => { const i = args.indexOf('--' + n); return i >= 0 ? args[i + 1] : d; };
const out = opt('out', `tools/out/${id}-map.png`);
const def = (await import(pathToFileURL(path.resolve(`src/data/tracks/${id}.js`)).href + '?t=' + Date.now())).default;
const t = new Track(def);
const { N, ds } = t;
let maxK = 0, maxKi = 0; for (let i = 0; i < N; i++) { const k = Math.abs(t.curv[i]); if (k > maxK) { maxK = k; maxKi = i; } }
// lap time estimate with the AI line speed (normal difficulty-ish factor)
let T = 0; for (let i = 0; i < N; i++) T += ds / Math.min(t.profile.speed[i] * 0.93, 30 * 0.93);
console.log(`id=${id} length=${t.length.toFixed(1)} m  N=${N}  minRadius=${(1 / maxK).toFixed(1)} m at s=${(maxKi * ds).toFixed(0)}  estLap~${T.toFixed(1)}s`);
console.log('bounds', JSON.stringify(t.bounds));
// overlaps (non-adjacent samples within road width)
const over = [];
for (let i = 0; i < N; i++) for (let j = i + 1; j < N; j++) {
  const gap = Math.min(j - i, N - (j - i)) * ds;
  if (gap < 60) continue;
  const d = Math.hypot(t.px[i] - t.px[j], t.pz[i] - t.pz[j]);
  const lim = t.corr[i] + t.corr[j] + 3;
  if (d < lim) over.push({ i, j, d, dy: Math.abs(t.py[i] - t.py[j]) });
}
if (over.length) {
  // cluster
  const groups = []; for (const o of over) { const g = groups.find(g => Math.abs(g.i - o.i) < 40 && Math.abs(g.j - o.j) < 40); if (g) { g.minD = Math.min(g.minD, o.d); g.minDy = Math.min(g.minDy, o.dy); g.n++; } else groups.push({ i: o.i, j: o.j, minD: o.d, minDy: o.dy, n: 1 }); }
  for (const g of groups) console.log(`OVERLAP s=${(g.i * ds).toFixed(0)} <-> s=${(g.j * ds).toFixed(0)} minDist=${g.minD.toFixed(1)} minDy=${g.minDy.toFixed(1)}`);
} else console.log('no overlaps');
// corner table
{
  const rows = []; let cur = null;
  for (let i = 0; i < N; i++) {
    const k = t.curv[i];
    if (Math.abs(k) > 1 / 70) { if (!cur || Math.sign(k) !== cur.sign) { cur = { sign: Math.sign(k), i0: i, i1: i, kmax: Math.abs(k) }; rows.push(cur); } else { cur.i1 = i; cur.kmax = Math.max(cur.kmax, Math.abs(k)); } }
    else cur = null;
  }
  console.log('corners (s0-s1, radius, dir):', rows.map(r => `${(r.i0 * ds).toFixed(0)}-${(r.i1 * ds).toFixed(0)} R${(1 / r.kmax).toFixed(0)}${r.sign > 0 ? 'L' : 'R'}`).join('  '));
}
// max slope
let maxSlope = 0; for (let i = 0; i < N; i++) maxSlope = Math.max(maxSlope, Math.abs(t.fy[i]));
console.log('max slope', (maxSlope * 100).toFixed(1) + '%', ' width min/max', (Math.min(...t.hw) * 2).toFixed(1), (Math.max(...t.hw) * 2).toFixed(1));

const data = {
  N, ds, px: Array.from(t.px), pz: Array.from(t.pz), py: Array.from(t.py), hw: Array.from(t.hw), sp: Array.from(t.profile.speed), style: t.styleName,
  pads: t.pads.map(p => p.s0), ramps: t.ramps.map(r => r.s0), boxes: t.itemBoxes.map(b => [b.pos.x, b.pos.z]), coins: t.coins.map(c => [c.pos.x, c.pos.z]),
  rx: Array.from(t.rx), rz: Array.from(t.rz), name: id, length: t.length,
};
const html = `<html><body style="margin:0;background:#1b2230"><canvas id=c width=1400 height=900></canvas><script>
const D=${JSON.stringify(data)};const c=document.getElementById('c'),x=c.getContext('2d');
let x0=1e9,x1=-1e9,z0=1e9,z1=-1e9;for(let i=0;i<D.N;i++){x0=Math.min(x0,D.px[i]);x1=Math.max(x1,D.px[i]);z0=Math.min(z0,D.pz[i]);z1=Math.max(z1,D.pz[i]);}
const m=50,sc=Math.min((1400-2*m)/(x1-x0),(900-2*m)/(z1-z0));const X=v=>m+(v-x0)*sc,Z=v=>m+(v-z0)*sc;
// grid
x.strokeStyle='#2a3447';x.lineWidth=1;x.fillStyle='#667';x.font='11px sans-serif';
for(let gx=Math.ceil(x0/50)*50;gx<=x1;gx+=50){x.beginPath();x.moveTo(X(gx),0);x.lineTo(X(gx),900);x.stroke();x.fillText(gx,X(gx)+2,10);}
for(let gz=Math.ceil(z0/50)*50;gz<=z1;gz+=50){x.beginPath();x.moveTo(0,Z(gz));x.lineTo(1400,Z(gz));x.stroke();x.fillText(gz,2,Z(gz)-2);}
// road
for(let pass=0;pass<2;pass++){for(let i=0;i<D.N;i++){const j=(i+1)%D.N;const elev=D.style[i]!=='default';if((pass===0)===elev)continue;
x.strokeStyle=pass===0?'#556':'#8a7';x.lineWidth=Math.max(2,D.hw[i]*2*sc);x.lineCap='butt';x.beginPath();x.moveTo(X(D.px[i]),Z(D.pz[i]));x.lineTo(X(D.px[j]),Z(D.pz[j]));x.stroke();}}
for(let i=0;i<D.N;i++){const j=(i+1)%D.N;const v=Math.min(1,D.sp[i]/32);x.strokeStyle='hsl('+(v*120)+',90%,55%)';x.lineWidth=3;x.beginPath();x.moveTo(X(D.px[i]),Z(D.pz[i]));x.lineTo(X(D.px[j]),Z(D.pz[j]));x.stroke();}
// ticks
x.fillStyle='#fff';x.font='bold 12px sans-serif';
for(let s=0;s<D.length;s+=100){const i=Math.round(s/D.ds)%D.N;x.beginPath();x.arc(X(D.px[i]),Z(D.pz[i]),4,0,7);x.fill();x.fillText(s,X(D.px[i])+6,Z(D.pz[i])-6);}
x.fillStyle='#f0f';for(const s of D.pads){const i=Math.round(s/D.ds)%D.N;x.fillRect(X(D.px[i])-4,Z(D.pz[i])-4,8,8);}
x.fillStyle='#fa0';for(const s of D.ramps){const i=Math.round(s/D.ds)%D.N;x.fillRect(X(D.px[i])-5,Z(D.pz[i])-5,10,10);}
x.fillStyle='#0ff';for(const b of D.boxes){x.fillRect(X(b[0])-2,Z(b[1])-2,4,4);}
x.fillStyle='#ff0';for(const b of D.coins){x.fillRect(X(b[0])-1,Z(b[1])-1,2,2);}
// start arrow
x.fillStyle='#f55';x.font='bold 16px sans-serif';x.fillText('START ('+D.name+' '+D.length.toFixed(0)+'m)',X(D.px[0])+8,Z(D.pz[0])+18);
// height profile
x.fillStyle='#223';x.fillRect(0,820,1400,80);x.strokeStyle='#4f8';x.beginPath();let ymin=1e9,ymax=-1e9;for(const v of D.py){ymin=Math.min(ymin,v);ymax=Math.max(ymax,v);}
for(let i=0;i<D.N;i++){const px=i/D.N*1400,py=895-(D.py[i]-ymin)/(ymax-ymin||1)*70;i?x.lineTo(px,py):x.moveTo(px,py);}x.stroke();x.fillStyle='#8f8';x.fillText('y '+ymin.toFixed(1)+'..'+ymax.toFixed(1),4,835);
</script></body></html>`;
const port = 6200 + Math.floor(Math.random() * 500);
const server = await startServer(port);
import fs from 'node:fs';
fs.mkdirSync('tools/out', { recursive: true });
fs.writeFileSync('tools/out/_view.html', html);
let browser;
for (const channel of ['chrome', 'msedge']) { try { browser = await chromium.launch({ channel, headless: true }); break; } catch { /* next */ } }
const page = await browser.newPage({ viewport: { width: 1400, height: 900 } });
await page.goto(`http://127.0.0.1:${port}/tools/out/_view.html`);
await page.screenshot({ path: out });
console.log('map:', path.resolve(out));
await browser.close(); server.close();
