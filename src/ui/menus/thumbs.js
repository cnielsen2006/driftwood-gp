// Procedural track thumbnails: the track outline (same projection as the minimap) tinted by theme, drawn to a canvas.
//   trackThumb(trackId) -> dataURL (cached)        trackTheme(themeId) -> palette
import * as THREE from 'three';
import { TRACKS, TRACK_LIST } from '../../data/tracks/index.js';

export const THEME_PAL = {
  beach:   { name: 'Beach',   sky: ['#7fd8f5', '#c9f0ff'], ground: '#f4d58d', ground2: '#e8c070', road: '#6a7185', accent: '#ff7a1a', deco: 'sun' },
  jungle:  { name: 'Jungle',  sky: ['#4fb36a', '#bfe58a'], ground: '#2f8a3c', ground2: '#256f31', road: '#8a7a5a', accent: '#ffd60a', deco: 'leaves' },
  night:   { name: 'Night',   sky: ['#1b1646', '#5a2a86'], ground: '#2a2160', ground2: '#1f1850', road: '#4a4a78', accent: '#ff4fd8', deco: 'stars' },
  volcano: { name: 'Volcano', sky: ['#5a1a14', '#e0501c'], ground: '#3b2420', ground2: '#2c1a17', road: '#6d5a52', accent: '#ffb703', deco: 'embers' },
  ice:     { name: 'Ice',     sky: ['#b5e3ff', '#f2fbff'], ground: '#e4f4ff', ground2: '#cfe8f7', road: '#7da0bd', accent: '#16b8d9', deco: 'snow' },
  reef:    { name: 'Reef',    sky: ['#0a6f93', '#35c7c0'], ground: '#0d8aa3', ground2: '#0b6f86', road: '#7a8fa0', accent: '#ff8a5b', deco: 'bubbles' },
};
export const trackTheme = (id) => THEME_PAL[id] || THEME_PAL.beach;

const cache = new Map();
const rng = (seed) => () => (seed = (seed * 16807) % 2147483647) / 2147483647;

function outline(def, n = 160) {
  if (def?.points?.length > 3) {
    const curve = new THREE.CatmullRomCurve3(def.points.map(p => new THREE.Vector3(p[0], 0, p[2])), true, 'centripetal');
    return curve.getPoints(n).map(v => [v.x, v.z]);
  }
  // unknown track: a friendly wobbly loop
  const pts = []; for (let i = 0; i < n; i++) { const a = i / n * Math.PI * 2; const r = 1 + 0.28 * Math.sin(a * 3 + 1) + 0.12 * Math.cos(a * 5); pts.push([Math.cos(a) * r * 1.4, Math.sin(a) * r]); }
  return pts;
}

function decorate(c, pal, W, H, R) {
  const kind = pal.deco;
  c.save();
  if (kind === 'sun') {
    const g = c.createRadialGradient(W * 0.84, H * 0.2, 4, W * 0.84, H * 0.2, 60); g.addColorStop(0, '#fffbe0'); g.addColorStop(0.4, '#ffe066'); g.addColorStop(1, 'rgba(255,224,102,0)');
    c.fillStyle = g; c.fillRect(0, 0, W, H);
    c.fillStyle = '#ffd60a'; c.beginPath(); c.arc(W * 0.84, H * 0.2, 17, 0, 7); c.fill(); c.lineWidth = 4; c.strokeStyle = '#10243a'; c.stroke();
    c.strokeStyle = 'rgba(255,255,255,.55)'; c.lineWidth = 5; c.lineCap = 'round';
    for (let i = 0; i < 3; i++) { c.beginPath(); const y = H * (0.8 + i * 0.07); c.moveTo(10 + i * 22, y); c.bezierCurveTo(40 + i * 22, y - 8, 60 + i * 22, y + 8, 90 + i * 22, y); c.stroke(); }
  } else if (kind === 'leaves') {
    c.fillStyle = 'rgba(20,90,40,.55)';
    for (let i = 0; i < 14; i++) { const x = R() * W, y = R() * H, s = 14 + R() * 26; c.beginPath(); c.ellipse(x, y, s, s * 0.45, R() * 3, 0, 7); c.fill(); }
    c.fillStyle = 'rgba(190,240,120,.35)';
    for (let i = 0; i < 8; i++) { const x = R() * W, y = R() * H, s = 8 + R() * 14; c.beginPath(); c.ellipse(x, y, s, s * 0.4, R() * 3, 0, 7); c.fill(); }
  } else if (kind === 'stars') {
    for (let i = 0; i < 46; i++) { c.fillStyle = `rgba(255,255,255,${0.4 + R() * 0.6})`; const s = 1 + R() * 2.4; c.fillRect(R() * W, R() * H, s, s); }
    c.fillStyle = 'rgba(255,79,216,.35)'; c.beginPath(); c.arc(W * 0.16, H * 0.82, 30, 0, 7); c.fill();
    c.fillStyle = 'rgba(80,220,255,.3)'; c.beginPath(); c.arc(W * 0.9, H * 0.25, 22, 0, 7); c.fill();
  } else if (kind === 'embers') {
    const g = c.createRadialGradient(W * 0.5, H * 1.05, 10, W * 0.5, H * 1.05, W * 0.7); g.addColorStop(0, 'rgba(255,170,40,.75)'); g.addColorStop(1, 'rgba(255,90,20,0)');
    c.fillStyle = g; c.fillRect(0, 0, W, H);
    for (let i = 0; i < 26; i++) { c.fillStyle = `rgba(255,${160 + (R() * 80) | 0},40,${0.4 + R() * 0.6})`; c.beginPath(); c.arc(R() * W, R() * H, 1 + R() * 2.4, 0, 7); c.fill(); }
  } else if (kind === 'snow') {
    c.fillStyle = 'rgba(255,255,255,.95)';
    for (let i = 0; i < 34; i++) { c.beginPath(); c.arc(R() * W, R() * H, 1.4 + R() * 3, 0, 7); c.fill(); }
    c.fillStyle = 'rgba(120,190,230,.35)'; c.beginPath(); c.moveTo(0, H); c.lineTo(W * 0.2, H * 0.78); c.lineTo(W * 0.34, H); c.fill();
    c.beginPath(); c.moveTo(W * 0.7, H); c.lineTo(W * 0.86, H * 0.74); c.lineTo(W, H); c.fill();
  } else if (kind === 'bubbles') {
    c.lineWidth = 2.5; c.strokeStyle = 'rgba(255,255,255,.65)'; c.fillStyle = 'rgba(255,255,255,.14)';
    for (let i = 0; i < 18; i++) { c.beginPath(); c.arc(R() * W, R() * H, 3 + R() * 9, 0, 7); c.fill(); c.stroke(); }
    c.fillStyle = 'rgba(255,138,91,.5)'; for (let i = 0; i < 5; i++) { c.beginPath(); c.ellipse(W * (0.1 + i * 0.2), H * 0.96, 14, 9, 0, 0, 7); c.fill(); }
  }
  c.restore();
}

/** Returns a data URL (320x200). `locked` desaturates; unknown/unavailable tracks get a "?" loop. */
export function trackThumb(trackId, { w = 320, h = 200 } = {}) {
  const key = `${trackId}|${w}`;
  if (cache.has(key)) return cache.get(key);
  const info = TRACK_LIST.find(t => t.id === trackId);
  const def = TRACKS[trackId];
  const pal = trackTheme(info?.theme || def?.theme);
  const cv = document.createElement('canvas'); cv.width = w; cv.height = h;
  const c = cv.getContext('2d');
  const g = c.createLinearGradient(0, 0, 0, h); g.addColorStop(0, pal.sky[0]); g.addColorStop(1, pal.sky[1]);
  c.fillStyle = g; c.fillRect(0, 0, w, h);
  // ground blob
  c.fillStyle = pal.ground; c.beginPath(); c.ellipse(w / 2, h * 0.56, w * 0.47, h * 0.42, 0, 0, 7); c.fill();
  c.lineWidth = 5; c.strokeStyle = pal.ground2; c.stroke();
  decorate(c, pal, w, h, rng(trackId.length * 977 + 13));

  const pts = outline(def);
  let x0 = 1e9, x1 = -1e9, z0 = 1e9, z1 = -1e9;
  for (const [x, z] of pts) { x0 = Math.min(x0, x); x1 = Math.max(x1, x); z0 = Math.min(z0, z); z1 = Math.max(z1, z); }
  const pad = 26, sc = Math.min((w - pad * 2) / (x1 - x0), (h - pad * 2) / (z1 - z0));
  const ox = (w - (x1 - x0) * sc) / 2 - x0 * sc, oy = (h - (z1 - z0) * sc) / 2 - z0 * sc;
  const P = (p) => [p[0] * sc + ox, p[1] * sc + oy];
  const path = () => { c.beginPath(); pts.forEach((p, i) => { const [x, y] = P(p); i ? c.lineTo(x, y) : c.moveTo(x, y); }); c.closePath(); };
  c.lineJoin = 'round'; c.lineCap = 'round';
  c.save(); c.translate(0, 4); path(); c.strokeStyle = 'rgba(16,36,58,.35)'; c.lineWidth = 15; c.stroke(); c.restore();
  path(); c.strokeStyle = '#10243a'; c.lineWidth = 15; c.stroke();
  path(); c.strokeStyle = '#fff7e0'; c.lineWidth = 10; c.stroke();
  path(); c.strokeStyle = pal.road; c.lineWidth = 6.5; c.stroke();
  path(); c.strokeStyle = 'rgba(255,255,255,.55)'; c.lineWidth = 1.6; c.setLineDash([5, 6]); c.stroke(); c.setLineDash([]);
  // start / finish gate
  const [sx, sy] = P(pts[0]), [nx, ny] = P(pts[2]);
  const ang = Math.atan2(ny - sy, nx - sx);
  c.save(); c.translate(sx, sy); c.rotate(ang);
  c.fillStyle = '#fff'; c.strokeStyle = '#10243a'; c.lineWidth = 3; c.fillRect(-2.5, -9, 5, 18); c.strokeRect(-2.5, -9, 5, 18);
  c.fillStyle = '#10243a'; c.fillRect(-2.5, -9, 5, 6); c.fillRect(-2.5, 3, 5, 6);
  c.restore();
  if (!def) {
    c.font = '800 70px "Baloo 2", "Trebuchet MS", sans-serif'; c.textAlign = 'center'; c.textBaseline = 'middle';
    c.lineWidth = 9; c.strokeStyle = '#10243a'; c.strokeText('?', w / 2, h / 2 + 2); c.fillStyle = '#ffd60a'; c.fillText('?', w / 2, h / 2 + 2);
  }
  const url = cv.toDataURL('image/png');
  if (def || !info) cache.set(key, url);   // unavailable tracks are re-rendered once they land
  return url;
}
