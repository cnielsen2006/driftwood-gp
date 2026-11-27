// Generates src/data/tracks/cinder_peak.js: filleted plan (corners) + elevation keyframes -> control points, plus the s-based feature lists.
//   node tools/gen_cinder_peak.mjs   (then node tools/trackinfo.mjs cinder_peak to inspect). Edit the C[] polygon, KF0[] elevations and the template at the bottom.
import { roundedPath } from '../src/data/tracks/_fillet.js';
import { Track } from '../src/track/Track.js';
import fs from 'node:fs';
const C = [
  { x: -30, z: 140, r: 0, y: 5, w: 18, bank: 0 },
  { x: 150, z: 140, r: 46, y: 5, w: 17, bank: 7 },
  { x: 150, z: -30, r: 22, y: 5, w: 15, bank: 10 },
  { x: 98, z: -30, r: 22, y: 5, w: 15, bank: 10 },
  { x: 98, z: 64, r: 22, y: 5, w: 15, bank: 10 },
  { x: 46, z: 64, r: 22, y: 5, w: 15, bank: 10 },
  { x: 46, z: 0, r: 120, y: 5, w: 15, bank: 4 },
  { x: 30, z: -72, r: 120, y: 5, w: 15, bank: 4 },
  { x: 46, z: -145, r: 38, y: 5, w: 15, bank: 8 },
  { x: -140, z: -145, r: 38, y: 5, w: 14, bank: 8 },
  { x: -140, z: -64, r: 45, y: 5, w: 14, bank: 7 },
  { x: -104, z: 0, r: 45, y: 5, w: 14, bank: 7 },
  { x: -140, z: 66, r: 45, y: 5, w: 14, bank: 7 },
  { x: -140, z: 140, r: 50, y: 5, w: 14, bank: 9 },
];
const pts = roundedPath(C, { straightStep: 12, arcStep: 0.2 });
const tmp = new Track({ id: 'x', points: pts });
const vs = C.map(c => { let bi = 0, bd = 1e9; for (let i = 0; i < tmp.N; i++) { const d = Math.hypot(tmp.px[i]-c.x, tmp.pz[i]-c.z); if (d < bd) { bd = d; bi = i; } } return bi * tmp.ds; });
console.log('length(flat)', tmp.length.toFixed(0), 'vertex s', vs.map(v => v.toFixed(0)).join(' '));
// elevation keyframes: [s, y]
const L = tmp.length;
const KF0 = [[0,5],[135,5.2],[204,7],[308,25],[389,31],[435,36],[515,39.5],[666,59],[720,61.5],[831,63],[890,61.5],[945,50.5],[990,45],[1020,45.5],[1060,36],[1110,21],[1160,10],[1205,5.5],[1250,5]];
const KF = KF0.map(([a, y]) => [a, +(5 + (y - 5) * 0.8).toFixed(2)]);
const yAt = (s) => { s = ((s % L) + L) % L; for (let i = 0; i < KF.length - 1; i++) { const [a, ya] = KF[i], [b, yb] = KF[i+1]; if (s >= a && s <= b) { const t = (s - a) / (b - a); const m = 0.5 - 0.5 * Math.cos(Math.PI * t); return ya + (yb - ya) * (0.8 * t + 0.2 * m); } } return KF[KF.length-1][1]; };
let acc = 0; const out = [];
for (let i = 0; i < pts.length; i++) {
  if (i > 0) acc += Math.hypot(pts[i][0]-pts[i-1][0], pts[i][2]-pts[i-1][2]);
  const p = pts[i]; out.push([p[0], +yAt(acc).toFixed(2), p[2], p[3], p[4]]);
}
fs.writeFileSync('tools/out/_cinder_points.json', JSON.stringify(out));
console.log(out.length, 'points written');

// ---- write the def
const rows = []; for (let i = 0; i < out.length; i += 3) rows.push('    ' + out.slice(i, i + 3).map(p => `[${p.join(', ')}]`).join(', ') + ',');
const def = `// Cinder Peak - a lap around a smoking volcano: switchback climbs up the east flank, a lava-gap jump on the summit ridge and a plunging
// descent through a lava-burst chicane. Counter-clockwise on the map (x east, z south; the volcano sits inside the loop).
// The control points were generated from a filleted plan (corners r22-50) plus an elevation profile (tools/gen_cinder_peak.mjs); edit s-based
// features below, not the points, unless you regenerate. Points: [x, y, z, roadWidth, bankDegrees]  (bank + leans right). Schema: Track.js.
export default {
  id: 'cinder_peak',
  name: 'Cinder Peak',
  theme: 'volcano',
  laps: 3,
  shoulder: 5,
  points: [
${rows.join('\n')}
  ],

  sections: [
    // the lava gap on the summit ridge: no road, a lava canyon below; falling in = respawn well before the ramp
    { from: 783, to: 796, gap: true, respawnBack: 70 },
  ],

  boostPads: [
    { s: 96, lat: 0, len: 9, widthFrac: 0.4 },
    { s: 396, lat: 0, len: 9, widthFrac: 0.38 },       // out of the first hairpin
    { s: 524, lat: 0, len: 9, widthFrac: 0.38 },       // out of the second hairpin
    { s: 736, lat: 0, len: 10, widthFrac: 0.4 },       // run-up to the lava jump
    { s: 1192, lat: 0, len: 9, widthFrac: 0.4 },       // out of the plunge, onto the start straight
  ],

  ramps: [
    { s: 262, lat: 0, len: 10, widthFrac: 0.55, height: 1.7 },   // crest jump on the first climb
    { s: 770, lat: 0, len: 13, widthFrac: 0.7, height: 3.4 },    // the lava-gap ramp
  ],

  coins: [
    { s: 40, lat: -0.5, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 222, lat: 0, count: 8, spacing: 5, pattern: 'zigzag', amp: 0.45 },
    { s: 404, lat: 0.4, count: 6, spacing: 4, pattern: 'line' },
    { s: 575, lat: 0, count: 8, spacing: 5, pattern: 'zigzag', amp: 0.4 },
    { s: 768, lat: 0, count: 7, spacing: 4.5, pattern: 'arc', height: 3.4 },    // arc over the lava gap
    { s: 845, lat: 0.5, count: 5, spacing: 4.5, pattern: 'line' },
    { s: 1012, lat: 0, count: 6, spacing: 4.5, pattern: 'arc', height: 2.4 },   // over the descent crest
    { s: 1096, lat: 0.5, count: 7, spacing: 4.5, pattern: 'line' },
  ],

  itemBoxes: [
    { s: 120, count: 4, spread: 0.7 },
    { s: 412, count: 4, spread: 0.7 },
    { s: 610, count: 4, spread: 0.7 },
    { s: 903, count: 4, spread: 0.7 },
  ],

  // lava geysers at the road edge on the plunge (telegraphed by a glowing patch); AI steers around them
  hazards: [
    { type: 'lava_burst', s: 954, lat: 0.78, period: 6.0, phase: 0.0 },
    { type: 'lava_burst', s: 1004, lat: -0.78, period: 6.0, phase: 2.0 },
    { type: 'lava_burst', s: 1052, lat: 0.78, period: 6.0, phase: 4.0 },
    { type: 'lava_burst', s: 1102, lat: -0.78, period: 6.0, phase: 1.0 },
  ],

  // volcano cone + lava rivers (world polylines, carved into the terrain; ribbons built by the theme); falls = vertical sheets
  terrain: {
    island: { n: 190, s: 150, e: 180, w: 190, radius: 90, wobble: 10 },
    volcano: { c: [-25, -10], R: 330, H: 150, crater: { r: 34, depth: 20 } },
    // lava rivers running parallel to the road (side -1 = left / volcano side, +1 = right), carved into the ground
    rivers: [
      { from: 214, to: 300, side: -1, off: 7, w: 5.5 },
      { from: 536, to: 604, side: -1, off: 7, w: 6 },
      { from: 606, to: 660, side: 1, off: 7, w: 5.5 },
      { from: 903, to: 995, side: -1, off: 7, w: 6 },
      { from: 1046, to: 1112, side: 1, off: 7, w: 5.5 },
    ],
    // free lava flows down the cone / over the road embankment (fall: true = steep, faster)
    lava: [
      { pts: [[-42, -30], [-62, -48], [-82, -64], [-96, -86], [-108, -108]], w: 6, fall: true },
      { pts: [[-8, -42], [8, -22], [14, 4], [16, 34]], w: 5, fall: true },
      { pts: [[40, 164], [38, 196], [34, 232], [30, 270]], w: 6, fall: true },
    ],
  },

  scenery: {
    density: 1,
    kinds: {},
    placements: [   // basalt gate flanking the lava-jump ramp, obsidian spires at the start
      { kind: 'basalt', s: 758, lat: 3.5, scale: 1.9, rot: 0.6 }, { kind: 'basalt', s: 758, lat: -3.5, scale: 1.9, rot: 2.1 },
      { kind: 'basalt', s: 806, lat: 3.5, scale: 1.7, rot: 1.1 }, { kind: 'basalt', s: 806, lat: -3.5, scale: 1.7, rot: 0.2 },
      { kind: 'obsidian', s: 14, lat: 6, scale: 1.6 }, { kind: 'obsidian', s: 1235, lat: -7, scale: 1.5 },
    ],
    clearZones: [],
    seed: 31,
  },
};
`;
fs.writeFileSync('src/data/tracks/cinder_peak.js', def);
console.log('def written');
