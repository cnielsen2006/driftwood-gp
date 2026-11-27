// Procedural canvas icons for the 10 items and 8 driver abilities (no emoji, no assets). Thick ink outlines, flat fills.
//   drawIcon(ctx2d, id, size)        draws into a size x size area at the canvas origin (clears it first)
//   iconURL(id, size = 96)           cached data URL (for <img> / CSS use)
const INK = '#10243a';

function shape(g, fill, lw = 5) {
  g.lineJoin = 'round'; g.lineCap = 'round';
  if (fill) { g.fillStyle = fill; g.fill(); }
  g.strokeStyle = INK; g.lineWidth = lw; g.stroke();
}
const circle = (g, x, y, r, fill, lw = 5) => { g.beginPath(); g.arc(x, y, r, 0, Math.PI * 2); shape(g, fill, lw); };
const ellipse = (g, x, y, rx, ry, rot, fill, lw = 5) => { g.beginPath(); g.ellipse(x, y, rx, ry, rot, 0, Math.PI * 2); shape(g, fill, lw); };
const poly = (g, pts, fill, lw = 5) => { g.beginPath(); pts.forEach(([x, y], i) => (i ? g.lineTo(x, y) : g.moveTo(x, y))); g.closePath(); shape(g, fill, lw); };
const line = (g, pts, col = INK, lw = 5) => { g.beginPath(); pts.forEach(([x, y], i) => (i ? g.lineTo(x, y) : g.moveTo(x, y))); g.strokeStyle = col; g.lineWidth = lw; g.lineCap = 'round'; g.lineJoin = 'round'; g.stroke(); };
const shine = (g, x, y, rx, ry, rot = 0, a = 0.75) => { g.save(); g.globalAlpha = a; g.beginPath(); g.ellipse(x, y, rx, ry, rot, 0, Math.PI * 2); g.fillStyle = '#fff'; g.fill(); g.restore(); };

function chili(g, ox = 0, oy = 0, s = 1, rot = 0) {
  g.save(); g.translate(50 + ox, 52 + oy); g.rotate(rot); g.scale(s, s); g.translate(-50, -52);
  g.beginPath(); g.moveTo(33, 30);
  g.bezierCurveTo(52, 22, 80, 36, 84, 72); g.bezierCurveTo(85, 84, 78, 88, 74, 80);
  g.bezierCurveTo(70, 56, 52, 50, 30, 48); g.bezierCurveTo(22, 44, 24, 32, 33, 30); g.closePath();
  shape(g, '#ff3b25', 5);
  g.beginPath(); g.moveTo(40, 34); g.bezierCurveTo(58, 32, 74, 44, 77, 62); g.strokeStyle = '#ff9d80'; g.lineWidth = 4; g.lineCap = 'round'; g.stroke();
  // stem
  g.beginPath(); g.moveTo(29, 31); g.bezierCurveTo(26, 20, 20, 16, 12, 18); g.bezierCurveTo(20, 20, 22, 26, 22, 36); g.closePath(); shape(g, '#2fb35a', 5);
  ellipse(g, 28, 40, 8, 12, -0.3, '#2fb35a', 5);
  g.restore();
}

const ICONS = {
  chili: (g) => chili(g),
  triple: (g) => { chili(g, -20, 6, 0.62, -0.35); chili(g, 20, 6, 0.62, 0.35); chili(g, 0, -4, 0.72, 0); },
  coconut: (g) => {
    circle(g, 50, 52, 32, '#8a5a2b', 5);
    ellipse(g, 50, 52, 24, 28, 0, '#a8743c', 0);
    circle(g, 50, 52, 32, null, 5);
    circle(g, 40, 46, 6, '#2a1608', 2); circle(g, 60, 46, 6, '#2a1608', 2); circle(g, 50, 62, 6, '#2a1608', 2);
    shine(g, 36, 30, 8, 4, -0.7, 0.55);
    line(g, [[64, 24], [78, 14]], '#2fb35a', 5);
  },
  gull: (g) => {
    ellipse(g, 50, 60, 30, 20, -0.1, '#ffffff', 5);
    g.beginPath(); g.moveTo(40, 52); g.bezierCurveTo(30, 28, 44, 10, 66, 12); g.bezierCurveTo(60, 24, 62, 38, 66, 54); g.closePath(); shape(g, '#e6edf6', 5);
    g.beginPath(); g.moveTo(58, 24); g.bezierCurveTo(62, 14, 70, 10, 76, 12); g.lineTo(66, 22); g.closePath(); shape(g, '#2c3442', 3);
    circle(g, 76, 50, 12, '#ffffff', 5);
    poly(g, [[86, 46], [98, 52], [86, 56]], '#ffa31a', 4);
    circle(g, 78, 47, 3.2, INK, 0); circle(g, 79, 46, 1.1, '#fff', 0);
    poly(g, [[22, 62], [6, 56], [10, 70]], '#c9d2de', 4);
  },
  crab: (g) => {
    for (const sx of [-1, 1]) {
      for (let i = 0; i < 3; i++) line(g, [[50 + sx * 18, 62 + i * 6], [50 + sx * 36, 70 + i * 6], [50 + sx * 40, 82 + i * 5]], INK, 5);
      g.beginPath(); g.moveTo(50 + sx * 22, 54); g.quadraticCurveTo(50 + sx * 36, 40, 50 + sx * 32, 24); shape(g, null, 10);
      line(g, [[50 + sx * 22, 54], [50 + sx * 36, 40], [50 + sx * 32, 24]], '#ff5a3a', 5);
      // claw
      g.beginPath(); g.moveTo(50 + sx * 26, 26); g.quadraticCurveTo(50 + sx * 44, 6, 50 + sx * 38, 22); g.quadraticCurveTo(50 + sx * 44, 28, 50 + sx * 30, 34); g.closePath(); shape(g, '#ff5a3a', 5);
      line(g, [[50 + sx * 14, 40], [50 + sx * 14, 28]], INK, 4); circle(g, 50 + sx * 14, 24, 6, '#fff', 3); circle(g, 50 + sx * 14, 24, 2.4, INK, 0);
    }
    ellipse(g, 50, 60, 28, 20, 0, '#ff5a3a', 5); shine(g, 40, 52, 10, 4, -0.3, 0.5);
    line(g, [[40, 66], [50, 70], [60, 66]], INK, 3);
  },
  slick: (g) => {
    g.beginPath(); g.moveTo(14, 58);
    g.bezierCurveTo(8, 40, 30, 36, 40, 42); g.bezierCurveTo(46, 26, 74, 28, 76, 44); g.bezierCurveTo(94, 42, 96, 66, 78, 72);
    g.bezierCurveTo(78, 86, 52, 90, 40, 80); g.bezierCurveTo(24, 88, 6, 76, 14, 58); g.closePath(); shape(g, '#ffd93d', 5);
    shine(g, 36, 56, 12, 5, -0.4, 0.7); shine(g, 62, 66, 7, 3, 0.2, 0.55);
    // glint star
    poly(g, [[64, 40], [67, 49], [76, 52], [67, 55], [64, 64], [61, 55], [52, 52], [61, 49]], '#ffffff', 3);
  },
  bubble: (g) => {
    circle(g, 50, 52, 34, 'rgba(150,230,255,0.75)', 5);
    g.save(); g.beginPath(); g.arc(50, 52, 30, 0, 6.3); g.clip();
    const gr = g.createRadialGradient(40, 40, 4, 50, 52, 34); gr.addColorStop(0, 'rgba(255,255,255,0.9)'); gr.addColorStop(1, 'rgba(90,200,255,0.1)');
    g.fillStyle = gr; g.fillRect(0, 0, 100, 100); g.restore();
    g.beginPath(); g.arc(50, 52, 24, 3.4, 4.5); g.strokeStyle = '#fff'; g.lineWidth = 5; g.lineCap = 'round'; g.stroke();
    circle(g, 32, 34, 4, '#fff', 0); circle(g, 78, 22, 7, 'rgba(150,230,255,0.8)', 4); circle(g, 76, 20, 2, '#fff', 0);
  },
  jelly: (g) => {
    for (let i = 0; i < 4; i++) { const x = 32 + i * 12; g.beginPath(); g.moveTo(x, 54); g.bezierCurveTo(x - 8, 66, x + 8, 74, x - 2, 90); strokeThick(g, '#ff9be3'); }
    g.beginPath(); g.moveTo(14, 54); g.bezierCurveTo(10, 14, 90, 14, 86, 54); g.quadraticCurveTo(76, 62, 66, 54); g.quadraticCurveTo(50, 64, 34, 54); g.quadraticCurveTo(24, 62, 14, 54); g.closePath(); shape(g, '#ff7ad9', 5);
    shine(g, 34, 30, 10, 5, -0.6, 0.6);
    poly(g, [[56, 20], [46, 38], [54, 38], [48, 52], [64, 32], [56, 32], [62, 20]], '#ffe14d', 3);
  },
  storm: (g) => {
    const bands = [[50, 22, 36], [50, 38, 30], [50, 52, 24], [50, 66, 17], [50, 80, 10]];
    bands.forEach(([x, y, w], i) => { g.beginPath(); g.ellipse(x + (i % 2 ? 4 : -4), y, w, 8, 0, 0, 6.3); shape(g, i % 2 ? '#d9a24a' : '#ecc97f', 4); });
    for (const [x, y] of [[16, 30], [86, 44], [20, 62], [82, 70]]) circle(g, x, y, 3, '#c79a4a', 0);
    line(g, [[10, 46], [24, 46]], '#d9a24a', 4); line(g, [[76, 28], [92, 28]], '#d9a24a', 4);
  },
  anchor: (g) => {
    line(g, [[50, 26], [50, 78]], INK, 14); line(g, [[50, 26], [50, 78]], '#7b97b8', 7);
    line(g, [[34, 38], [66, 38]], INK, 12); line(g, [[34, 38], [66, 38]], '#7b97b8', 6);
    g.beginPath(); g.arc(50, 18, 9, 0, 6.3); g.strokeStyle = INK; g.lineWidth = 11; g.stroke(); g.strokeStyle = '#a8c1de'; g.lineWidth = 5; g.stroke();
    g.beginPath(); g.arc(50, 58, 30, 0.1 * Math.PI, 0.9 * Math.PI); g.strokeStyle = INK; g.lineWidth = 14; g.lineCap = 'round'; g.stroke(); g.strokeStyle = '#7b97b8'; g.lineWidth = 8; g.stroke();
    poly(g, [[14, 62], [28, 62], [20, 76]], '#a8c1de', 4); poly(g, [[86, 62], [72, 62], [80, 76]], '#a8c1de', 4);
  },
  // ---- abilities
  overclock: (g) => {
    g.beginPath(); g.moveTo(50, 8); g.bezierCurveTo(70, 30, 84, 44, 78, 66); g.bezierCurveTo(74, 86, 58, 92, 50, 92); g.bezierCurveTo(30, 90, 18, 74, 24, 56); g.bezierCurveTo(28, 44, 36, 40, 38, 28); g.bezierCurveTo(44, 36, 46, 28, 50, 8); g.closePath(); shape(g, '#ff7a1a', 5);
    g.beginPath(); g.moveTo(50, 36); g.bezierCurveTo(62, 52, 68, 58, 64, 72); g.bezierCurveTo(60, 82, 50, 84, 46, 82); g.bezierCurveTo(36, 78, 34, 66, 40, 58); g.bezierCurveTo(44, 50, 48, 46, 50, 36); g.closePath(); shape(g, '#ffd23a', 3);
    poly(g, [[54, 52], [44, 68], [51, 68], [46, 80], [60, 62], [53, 62]], '#fff', 3);
  },
  foghorn: (g) => {
    poly(g, [[14, 40], [40, 40], [74, 20], [74, 80], [40, 60], [14, 60]], '#3b82f6', 5);
    g.fillStyle = '#10243a'; poly(g, [[14, 40], [26, 40], [26, 60], [14, 60]], '#ffd60a', 4);
    shine(g, 50, 36, 10, 3, -0.4, 0.5);
    for (let i = 0; i < 3; i++) { g.beginPath(); g.arc(70, 50, 12 + i * 10, -0.7, 0.7); g.strokeStyle = INK; g.lineWidth = 8; g.lineCap = 'round'; g.stroke(); g.strokeStyle = i % 2 ? '#fff' : '#9bd0ff'; g.lineWidth = 3.5; g.stroke(); }
  },
  big_wave: (g) => {
    g.beginPath(); g.moveTo(6, 82); g.bezierCurveTo(14, 40, 40, 16, 70, 18); g.bezierCurveTo(90, 20, 94, 44, 82, 50); g.bezierCurveTo(78, 40, 66, 38, 62, 46);
    g.bezierCurveTo(66, 60, 72, 74, 94, 82); g.closePath(); shape(g, '#16b8d9', 5);
    g.beginPath(); g.moveTo(26, 62); g.bezierCurveTo(32, 46, 46, 36, 62, 34); g.strokeStyle = '#9ef0ff'; g.lineWidth = 4; g.lineCap = 'round'; g.stroke();
    g.beginPath(); g.moveTo(70, 18); g.bezierCurveTo(90, 20, 94, 44, 82, 50); g.bezierCurveTo(84, 38, 78, 26, 64, 26); g.closePath(); shape(g, '#ffffff', 4);
    for (const [x, y] of [[84, 66], [74, 74], [90, 76]]) circle(g, x, y, 3.4, '#fff', 3);
  },
  ink_cloud: (g) => {
    g.beginPath(); g.moveTo(24, 62); g.bezierCurveTo(8, 56, 12, 36, 28, 38); g.bezierCurveTo(28, 18, 54, 12, 62, 30); g.bezierCurveTo(78, 22, 92, 40, 82, 54); g.bezierCurveTo(96, 62, 82, 78, 68, 70); g.bezierCurveTo(56, 82, 36, 78, 24, 62); g.closePath(); shape(g, '#5b3fa8', 5);
    shine(g, 38, 36, 8, 4, -0.5, 0.35);
    for (const [x, y, r] of [[28, 84, 6], [50, 90, 4.5], [72, 86, 7], [88, 80, 3.5]]) circle(g, x, y, r, '#2a1a55', 3);
    circle(g, 44, 52, 4, '#fff', 0); circle(g, 60, 52, 4, '#fff', 0);
  },
  magnet: (g) => {
    g.beginPath(); g.arc(50, 48, 28, Math.PI, 0); g.lineTo(78, 78); g.lineTo(58, 78); g.lineTo(58, 50); g.arc(50, 48, 8, 0, Math.PI, true); g.lineTo(42, 78); g.lineTo(22, 78); g.closePath(); shape(g, '#e63946', 5);
    poly(g, [[22, 66], [42, 66], [42, 80], [22, 80]], '#f4f7fb', 4); poly(g, [[58, 66], [78, 66], [78, 80], [58, 80]], '#f4f7fb', 4);
    shine(g, 36, 32, 9, 3.5, -0.8, 0.5);
    for (const [x, y] of [[20, 24], [80, 22], [50, 10]]) { line(g, [[x - 5, y], [x + 5, y]], '#ffd60a', 4); line(g, [[x, y - 5], [x, y + 5]], '#ffd60a', 4); }
  },
  hot_pie: (g) => {
    ellipse(g, 50, 70, 40, 14, 0, '#c9ccd4', 5);
    g.beginPath(); g.moveTo(14, 66); g.bezierCurveTo(14, 30, 86, 30, 86, 66); g.quadraticCurveTo(50, 80, 14, 66); g.closePath(); shape(g, '#f0b252', 5);
    line(g, [[28, 54], [50, 44], [72, 54]], '#b8681e', 5); line(g, [[40, 66], [50, 46], [60, 66]], '#b8681e', 4);
    circle(g, 50, 40, 6, '#d61f3f', 3);
    for (const x of [34, 50, 66]) { g.beginPath(); g.moveTo(x, 28); g.bezierCurveTo(x - 8, 20, x + 8, 12, x, 2); g.strokeStyle = '#fff'; g.lineWidth = 5; g.lineCap = 'round'; g.globalAlpha = 0.85; g.stroke(); g.globalAlpha = 1; }
  },
  ghost_run: (g) => {
    g.beginPath(); g.moveTo(18, 86); g.lineTo(18, 46); g.bezierCurveTo(18, 12, 82, 12, 82, 46); g.lineTo(82, 86); g.lineTo(70, 74); g.lineTo(58, 86); g.lineTo(46, 74); g.lineTo(34, 86); g.lineTo(18, 86); g.closePath(); shape(g, '#eef3ff', 5);
    ellipse(g, 38, 44, 6, 9, 0, INK, 0); ellipse(g, 62, 44, 6, 9, 0, INK, 0);
    ellipse(g, 50, 62, 6, 4, 0, INK, 0);
    shine(g, 34, 28, 8, 4, -0.6, 0.8);
    line(g, [[10, 36], [4, 30]], '#9fb4ff', 4); line(g, [[90, 36], [96, 30]], '#9fb4ff', 4);
  },
  parrot: (g) => {
    ellipse(g, 50, 64, 26, 28, 0, '#2fc65a', 5);
    ellipse(g, 50, 70, 16, 18, 0, '#ffd23a', 3);
    poly(g, [[34, 86], [46, 100], [54, 86]], '#1e88e5', 4); poly(g, [[48, 86], [60, 100], [66, 86]], '#e63946', 4);
    circle(g, 54, 34, 21, '#e63946', 5);
    poly(g, [[38, 18], [32, 4], [46, 12]], '#e63946', 4); poly(g, [[48, 14], [48, 0], [58, 10]], '#ffd23a', 3);
    circle(g, 58, 32, 8, '#fff', 3); circle(g, 60, 32, 3.5, INK, 0);
    g.beginPath(); g.moveTo(68, 36); g.bezierCurveTo(90, 32, 92, 54, 74, 52); g.bezierCurveTo(74, 46, 70, 44, 68, 44); g.closePath(); shape(g, '#ffe9a0', 4);
  },
};
function strokeThick(g, col) { g.strokeStyle = INK; g.lineWidth = 9; g.lineCap = 'round'; g.stroke(); g.strokeStyle = col; g.lineWidth = 4; g.stroke(); }

export function drawIcon(g, id, size = 96) {
  g.save(); g.clearRect(0, 0, size, size);
  g.scale(size / 100, size / 100);
  const fn = ICONS[id];
  if (fn) fn(g); else { g.beginPath(); g.arc(50, 50, 30, 0, 6.3); shape(g, '#ccc', 5); }
  g.restore();
}

const urlCache = new Map();
export function iconURL(id, size = 96) {
  const key = id + ':' + size;
  let u = urlCache.get(key);
  if (!u) {
    const c = document.createElement('canvas'); c.width = c.height = size;
    drawIcon(c.getContext('2d'), id, size);
    u = c.toDataURL('image/png'); urlCache.set(key, u);
  }
  return u;
}
export const ICON_IDS = Object.keys(ICONS);
