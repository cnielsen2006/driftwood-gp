// Coconut Cove - easy, flowing loop along a palm-lined shore, with a boardwalk pier across the bay.
// Coordinates: x east, z south (sea is south), y up. The lap runs counter-clockwise on the map (mostly left turns).
// Points: [x, y, z, roadWidth, bankDegrees]  (bank + leans right). Schema documented at the top of src/track/Track.js.
export default {
  id: 'coconut_cove',
  name: 'Coconut Cove',
  theme: 'beach',
  laps: 3,
  shoulder: 5,
  points: [
    [-105, 1.4, 110, 18, 0],     // start / finish straight (heading east, sea on the right)
    [-44, 1.4, 110, 18, 0],
    [22, 1.8, 112, 16, 0],
    [88, 1.8, 114, 16, 0],      // pier across the bay (see sections)
    [141, 2.2, 108, 16, -3],
    [185, 2.8, 97, 15, -8],     // tight U-turn on the east side (radius ~22 m)
    [205, 3.4, 88, 15, -14],
    [211, 4.0, 70, 15, -16],
    [202, 4.6, 53, 15, -14],
    [183, 5.2, 44, 15, -8],
    [145, 5.8, 42, 15, 0],      // straight with the jump
    [106, 6.4, 26, 15, 6],
    [64, 6.8, -7, 14, 8],
    [26, 6.2, -46, 14, 0],
    [-20, 5.2, -88, 14, -4],
    [-73, 4.2, -114, 14, -8],   // sweeping down the west side
    [-130, 3.2, -101, 14, -10],
    [-165, 2.6, -64, 14, -10],
    [-176, 2.1, -18, 15, -8],
    [-161, 1.7, 26, 15, 6],
    [-163, 1.5, 68, 16, -6],
    [-134, 1.4, 101, 17, -5],
  ],

  sections: [
    { from: 110, to: 220, style: 'pier', shoulder: 1.4 },
  ],

  boostPads: [
    { s: 53, lat: 0, len: 9, widthFrac: 0.38 },
    { s: 376, lat: 0, len: 9, widthFrac: 0.38 },       // out of the hairpin
    { s: 594, lat: 0.3, len: 9, widthFrac: 0.3 },
    { s: 809, lat: -0.3, len: 9, widthFrac: 0.3 },
  ],

  ramps: [
    { s: 449, lat: 0, len: 10, widthFrac: 0.55, height: 2.0 },   // the jump
  ],

  coins: [
    { s: 77, lat: -0.5, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 141, lat: 0, count: 8, spacing: 5, pattern: 'zigzag', amp: 0.45 },
    { s: 310, lat: -0.55, count: 6, spacing: 4, pattern: 'line' },       // inside line of the hairpin
    { s: 431, lat: 0, count: 6, spacing: 4.5, pattern: 'arc', height: 2.6 },
    { s: 616, lat: -0.55, count: 7, spacing: 4.5, pattern: 'line' },
    { s: 704, lat: 0.5, count: 6, spacing: 4, pattern: 'zigzag', amp: 0.3 },
    { s: 869, lat: 0, count: 8, spacing: 5, pattern: 'line' },
  ],

  itemBoxes: [
    { s: 165, count: 4, spread: 0.7 },
    { s: 398, count: 4, spread: 0.7 },
    { s: 649, count: 4, spread: 0.7 },
    { s: 902, count: 4, spread: 0.7 },
  ],

  hazards: [],

  terrain: {
    island: { n: 230, s: 52, e: 230, w: 230, radius: 100, wobble: 12 },
    bays: [{ c: [55, 141], r: 52 }],
    dunes: 1.0,
  },

  scenery: {
    density: 1,
    kinds: {},
    placements: [
      { kind: 'lighthouse', at: [-231, -165], scale: 1.6 },
    ],
    seed: 11,
  },
};
