// Glacier Bay - snowy coast at dusk. Clockwise lap (x east, z south; sea to the north / south): start straight on the north shore,
// down the east coast chicane, across a frozen ice shelf in the bay (slippery, with icebergs), then north through an ice-cave tunnel.
// Points: [x, y, z, roadWidth, bankDegrees]  (bank + leans right). Schema at the top of src/track/Track.js.
export default {
  id: 'glacier_bay',
  name: 'Glacier Bay',
  theme: 'ice',
  laps: 3,
  shoulder: 5,
  points: [
    [-90, 2.0, -100, 18, 0],
    [-20, 2.0, -104, 18, 0],
    [60, 2.6, -100, 16, 0],
    [115, 3.4, -88, 15, 5],
    [152, 5.0, -52, 15, 9],
    [162, 7.5, 3, 15, 4],
    [148, 8.5, 48, 14, -6],
    [156, 6.5, 88, 14, 4],
    [130, 3.5, 124, 15, 10],
    [100, 2.2, 160, 16, 8],
    [50, 2.0, 178, 16, 2],
    [0, 2.0, 142, 16, 10],
    [-50, 2.0, 162, 16, -10],
    [-110, 2.2, 152, 16, 0],
    [-155, 2.6, 118, 15, 8],
    [-182, 3.4, 70, 14, 6],
    [-185, 3.4, 20, 14, -4],
    [-172, 3.4, -25, 14, 4],
    [-175, 3.2, -65, 14, -3],
    [-150, 2.6, -95, 15, 5],
  ],
  sections: [
    // frozen ice shelf across the bay: slippery, raised over open water (no terrain under it)
    { from: 478, to: 722, style: 'shelf', surface: 'ice', elevated: true, shoulder: 1.2 },
    // ice-cave tunnel (roof + crystals built by the ice theme from `cave` below); the floor is ice too
    { from: 846, to: 976, style: 'cave', surface: 'ice', shoulder: 1.8 },
  ],
  cave: { from: 846, to: 976 },

  boostPads: [
    { s: 92, lat: 0, len: 9, widthFrac: 0.4 },
    { s: 446, lat: 0.2, len: 9, widthFrac: 0.34 },     // out of the east hairpin
    { s: 738, lat: -0.2, len: 9, widthFrac: 0.34 },    // off the ice shelf
    { s: 996, lat: 0, len: 9, widthFrac: 0.4 },        // out of the cave, onto the home straight
  ],

  ramps: [
    { s: 276, lat: 0, len: 10, widthFrac: 0.55, height: 1.9 },   // snow-bank jump on the east coast
  ],

  coins: [
    { s: 40, lat: -0.5, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 168, lat: 0.4, count: 6, spacing: 4, pattern: 'zigzag', amp: 0.3 },
    { s: 258, lat: 0, count: 6, spacing: 4.5, pattern: 'arc', height: 2.4 },
    { s: 395, lat: -0.5, count: 7, spacing: 4, pattern: 'line' },
    { s: 520, lat: 0, count: 8, spacing: 5, pattern: 'zigzag', amp: 0.5 },
    { s: 650, lat: 0.5, count: 7, spacing: 4.5, pattern: 'line' },
    { s: 868, lat: 0, count: 9, spacing: 5, pattern: 'line' },
    { s: 1040, lat: -0.4, count: 5, spacing: 4, pattern: 'line' },
  ],

  itemBoxes: [
    { s: 118, count: 4, spread: 0.7 },
    { s: 338, count: 4, spread: 0.7 },
    { s: 590, count: 4, spread: 0.7 },
    { s: 800, count: 4, spread: 0.7 },
  ],

  hazards: [
    // a slow penguin crossing on the home straight: waddles from kerb to kerb, karts that hit one spin out
    { type: 'penguin_cross', s: 150, lat0: -1.3, lat1: 1.3, period: 20, count: 2, model: 'penguin' },
  ],

  terrain: {
    island: { n: 55, s: 70, e: 55, w: 220, radius: 80, wobble: 9 },
    bays: [{ c: [75, 188], r: 58 }, { c: [-20, 170], r: 78 }, { c: [-100, 178], r: 58 }],
    dunes: 1.0,
    hills: [{ c: [-182, -4], r: 85, h: 20 }, { c: [-120, -20], r: 90, h: 38 }, { c: [-60, 30], r: 70, h: 16 }, { c: [60, 20], r: 60, h: 12 }],   // snowy hills (ice theme)
  },
  scenery: {
    density: 1,
    kinds: {},
    placements: [
      { kind: 'igloo', s: 58, lat: -17, scale: 1.35, rot: 0 },        // fishing igloo on the start straight (door faces the road)
      { kind: 'igloo', s: 20, lat: -26, scale: 1.0, rot: 0.3 },
      { kind: 'spire', s: 120, lat: 16, scale: 1.8, rot: 0.4 },
    ],
    seed: 23,
  },
};
