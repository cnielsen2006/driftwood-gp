// Lantern Pier - a seaside boardwalk funfair at night. Fast seafront straight, then a staircase of tight 90-degree corners
// around the funfair (ferris wheel in the infield, roller-coaster silhouette to the north), a high boardwalk run and a jump.
// Coordinates: x east, z south (the sea is south of the seafront straight at z ~ 112). The lap runs counter-clockwise (mostly left turns).
import { roundedPath } from './_fillet.js';

const points = roundedPath([
  { x: -40, z: 112, r: 0, y: 3.0, w: 18 },                 // start / finish, seafront boardwalk heading east
  { x: 60, z: 112, r: 0, y: 3.0, w: 18 },
  { x: 198, z: 112, r: 24, y: 3.0, w: 17, bank: 4 },       // end of the straight: braking, left
  { x: 198, z: 28, r: 14, y: 3.2, w: 14, bank: 3 },        // midway: left
  { x: 122, z: 28, r: 13, y: 3.8, w: 14, bank: 3 },        // right (chicane of 90s)
  { x: 122, z: -60, r: 13, y: 5.0, w: 14, bank: 3 },       // left onto the high boardwalk
  { x: 30, z: -60, r: 14, y: 6.4, w: 15, bank: 3 },        // left, crest above the fair
  { x: 30, z: -8, r: 13, y: 4.0, w: 14, bank: 3 },         // right, downhill
  { x: -112, z: -8, r: 14, y: 2.4, w: 15, bank: 3 },       // left
  { x: -112, z: 34, r: 12, y: 2.2, w: 14, bank: 3 },       // dogleg through the arcade: left,
  { x: -78, z: 34, r: 12, y: 2.2, w: 14, bank: 3 },        // right,
  { x: -78, z: 76, r: 12, y: 2.6, w: 14, bank: 3 },        // right,
  { x: -112, z: 76, r: 12, y: 2.8, w: 14, bank: 3 },       // left
  { x: -112, z: 112, r: 20, y: 3.0, w: 17, bank: 4 },      // left back onto the seafront
]);

export default {
  id: 'lantern_pier', name: 'Lantern Pier', theme: 'night', laps: 3, shoulder: 3.2,
  points,

  // plank boardwalk (seafront, high trestle run) alternating with the lit midway pavement
  sections: [
    { from: 0, to: 252, style: 'plank', elevated: true, shoulder: 1.6 },
    { from: 252, to: 440, style: 'midway' },
    { from: 440, to: 600, style: 'plank', elevated: true, shoulder: 1.6 },
    { from: 600, to: 880, style: 'midway' },
    { from: 880, to: 959, style: 'plank', elevated: true, shoulder: 1.6 },
  ],

  boostPads: [
    { s: 70, lat: -0.45, len: 9, widthFrac: 0.3 },
    { s: 482, lat: 0, len: 9, widthFrac: 0.36 },
    { s: 640, lat: 0.2, len: 9, widthFrac: 0.36 },
    { s: 915, lat: 0, len: 9, widthFrac: 0.4 },
  ],

  ramps: [
    { s: 138, lat: 0.1, len: 10, widthFrac: 0.5, height: 2.2 },      // the pier jump on the seafront straight
  ],

  coins: [
    { s: 22, lat: -0.55, count: 7, spacing: 4.5, pattern: 'line' },
    { s: 128, lat: 0.1, count: 7, spacing: 4.2, pattern: 'arc', height: 3.0 },
    { s: 175, lat: 0.5, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 332, lat: 0, count: 6, spacing: 4, pattern: 'zigzag', amp: 0.4 },
    { s: 400, lat: 0.3, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 495, lat: 0, count: 8, spacing: 4.5, pattern: 'line' },
    { s: 630, lat: -0.4, count: 7, spacing: 4.5, pattern: 'zigzag', amp: 0.35 },
    { s: 765, lat: 0, count: 6, spacing: 3.5, pattern: 'zigzag', amp: 0.35 },
    { s: 925, lat: 0, count: 8, spacing: 4.5, pattern: 'line' },
  ],

  itemBoxes: [
    { s: 100, count: 4, spread: 0.7 },
    { s: 347, count: 4, spread: 0.7 },
    { s: 515, count: 4, spread: 0.7 },
    { s: 672, count: 4, spread: 0.7 },
  ],

  hazards: [],

  terrain: { island: { n: 120, s: 16, e: 90, w: 90, radius: 50, wobble: 3 } },

  // set pieces built by themes/night_deco.js
  night: {
    coastZ: 128, moonX: 20,
    wheel: { at: [66, 58], r: 22, yaw: 0.2 },
    carousel: { at: [-46, 56] },
    coaster: { at: [-60, -112], len: 150, h: 26, yaw: 0 },
    arches: [{ s: 102, sign: 0 }, { s: 347, sign: 2 }, { s: 500, sign: 4 }, { s: 655, sign: 3 }],
    signs: [
      { s: 186, lat: -17, i: 5, w: 9 }, { s: 410, lat: 15, i: 6, w: 8 }, { s: 555, lat: -15, i: 1, w: 8 },
      { s: 720, lat: 15, i: 7, w: 8 }, { s: 20, lat: -17, i: 1, w: 9 }, { s: 840, lat: -14, i: 2, w: 8 },
    ],
    strings: [22, 62, 168, 200, 275, 395, 510, 640, 690, 800],
    boats: [{ at: [10, 146], yaw: 0.1 }, { at: [124, 156], yaw: -0.15 }, { at: [-70, 152], yaw: 0.05 }],
    lighthouse: { at: [250, 96] },
    fireworks: [
      [-60, 120, 270], [60, 150, 310], [170, 125, 280], [250, 100, 230], [-150, 110, 215],
      [30, 125, -240], [150, 110, -210], [-100, 115, -240], [280, 120, -60], [-210, 105, 30],
    ],
  },

  scenery: {
    density: 1,
    kinds: {},
    seed: 33,
    clearZones: [{ at: [66, 58], r: 26 }, { at: [-46, 56], r: 12 }, { at: [-60, -112], r: 10 }],
    placements: [],
  },
};
