// Mossy Ruins - twisty jungle figure-eight: the lap crosses itself at a mossy stone bridge.
import { roundedPath } from './_fillet.js';

const points = roundedPath([
  { x: -90, z: 3, r: 0, y: 1.3, w: 15 },
  { x: -52, z: -4, r: 36, y: 1.2, w: 15 },
  { x: -20, z: 3, r: 0, y: 1.2, w: 15 },
  { x: 40, z: 0, r: 0, y: 1.2, w: 15 },
  { x: 92, z: -9, r: 30, y: 1.5, w: 15 },
  { x: 134, z: 10, r: 26, y: 2.0, w: 14 },
  { x: 214, z: 2, r: 38, y: 3.4, w: 14, bank: 8 },
  { x: 214, z: 92, r: 36, y: 4.2, w: 14, bank: 8 },
  { x: 142, z: 98, r: 22, y: 3.6, w: 13, bank: 6 },
  { x: 106, z: 78, r: 22, y: 3.0, w: 13, bank: 6 },
  { x: 74, z: 100, r: 24, y: 2.6, w: 14, bank: 6 },
  { x: 42, z: 93, r: 22, y: 2.4, w: 14, bank: 5 },
  { x: 12, z: 104, r: 22, y: 2.2, w: 14, bank: 8 },
  { x: 0, z: 50, r: 0, y: 5.2, w: 14 },
  { x: 0, z: 0, r: 0, y: 8.2, w: 14 },
  { x: 0, z: -50, r: 0, y: 5.2, w: 14 },
  { x: 0, z: -102, r: 18, y: 2.4, w: 14, bank: 8 },
  { x: -45, z: -112, r: 22, y: 2.8, w: 14, bank: 5 },
  { x: -85, z: -95, r: 22, y: 3.2, w: 14, bank: 5 },
  { x: -125, z: -113, r: 22, y: 3.0, w: 14, bank: 5 },
  { x: -172, z: -110, r: 14, y: 2.6, w: 14, bank: 10 },
  { x: -172, z: -62, r: 14, y: 2.2, w: 14, bank: 10 },
  { x: -122, z: -62, r: 20, y: 1.8, w: 14, bank: 6 },
  { x: -118, z: 6, r: 22, y: 1.4, w: 15, bank: 8 },
]);

export default {
  id: 'mossy_ruins', name: 'Mossy Ruins', theme: 'jungle', laps: 3, shoulder: 4,
  points,

  // two stone arch bridges (the lap crosses over its own lower road at s~675; a low ford bridge crosses the river at s~136)
  sections: [
    { from: 114, to: 158, style: 'bridge', shoulder: 1.2, elevated: true },
    { from: 641, to: 709, style: 'bridge', shoulder: 1.2, elevated: true },
  ],

  boostPads: [
    { s: 98, lat: 0, len: 9, widthFrac: 0.38 },        // out of the underpass, into the ford jump
    { s: 396, lat: 0, len: 9, widthFrac: 0.36 },       // out of the big sweeper
    { s: 602, lat: 0.25, len: 9, widthFrac: 0.34 },    // up the climb to the bridge
    { s: 1014, lat: 0, len: 8, widthFrac: 0.36 },      // out of the hairpin
  ],

  ramps: [
    { s: 119, lat: 0, len: 10, widthFrac: 0.55, height: 2.3 },   // the river jump (fly over the water with the falls behind)
  ],

  coins: [
    { s: 22, lat: -0.5, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 112, lat: 0, count: 7, spacing: 4.2, pattern: 'arc', height: 3.0 },
    { s: 300, lat: 0.55, count: 8, spacing: 5, pattern: 'line' },
    { s: 452, lat: 0, count: 8, spacing: 5, pattern: 'zigzag', amp: 0.4 },
    { s: 612, lat: 0, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 722, lat: -0.4, count: 6, spacing: 4.5, pattern: 'arc', height: 2.2 },
    { s: 830, lat: 0, count: 7, spacing: 4.5, pattern: 'zigzag', amp: 0.35 },
    { s: 952, lat: -0.55, count: 7, spacing: 4, pattern: 'line' },
  ],

  itemBoxes: [
    { s: 200, count: 4, spread: 0.7 },
    { s: 420, count: 4, spread: 0.7 },
    { s: 738, count: 4, spread: 0.7 },
    { s: 926, count: 4, spread: 0.7 },
  ],

  hazards: [],

  terrain: {
    island: { n: 140, s: 140, e: 140, w: 140, radius: 80, wobble: 6 },
    layered: true,
    river: { w: 8, pts: [[46, -62], [44, -36], [46, -12], [46, 10], [58, 30], [84, 46], [100, 44]] },
    pool: { at: [46, -78], r: 19 },
    lake: { at: [102, 42], r: 17 },
    fall: { x: 46, z0: -86, w: 18, height: 30, ramp: 10 },
  },

  // set pieces built by themes/jungle_deco.js
  jungle: {
    bridges: [
      { s: 675, half: 13, total: 34, yS: 5.2, thick: 1.15 },
      { s: 136, half: 8, total: 22, yS: -0.3, thick: 0.8, base: -5 },
    ],
    gates: [{ s: 52, kind: 'sun' }, { s: 608, kind: 'serpent' }, { s: 740, kind: 'monkey' }],
    pyramid: { at: [-62, -50], size: 34, tiers: 5 },
    statues: [{ at: [-199, -86], yaw: Math.PI / 2, scale: 1.5 }],
    torches: [[225, 300, 22], [430, 560, 26], [880, 1010, 20]],
    shafts: 12,
  },

  scenery: {
    density: 1,
    kinds: {},
    seed: 21,
    clearZones: [{ at: [-62, -50], r: 30 }, { at: [-199, -86], r: 16 }, { at: [46, -78], r: 24 }],
    placements: [],
  },
};
