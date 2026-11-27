// Wrecker's Reef - pirate-wreck lagoon. Tempest Cup, hard. Counter-clockwise lap (mostly left turns), coordinates: x east, z south.
//   start straight -> tidal flats (shallow water) -> boarding ramp, deck and broken stern of a giant wreck -> cannon beach + ford ->
//   skull-mouth treasure cave -> rope bridge over the inlet -> long final sweeping drift corner back to the start.
// Points: [x, y, z, roadWidth, bankDegrees]  (bank + leans right).
export default {
  id: 'wreckers_reef',
  name: "Wrecker's Reef",
  theme: 'reef',
  laps: 3,
  shoulder: 5,
  points: [
    [-53, 1.6, 149, 20, -4],      // start / finish (heading east)
    [10, 1.6, 143, 19, 0],
    [73, 1.4, 127, 18, 0],
    [122, 0.8, 104, 17, 6],       // tidal flats begin
    [156, 0.15, 72, 16, -6],
    [185, 0.15, 33, 16, -8],
    [187, 0.2, -11, 16, 3],
    [187, 1.2, -45, 15, 0],       // boarding ramp, then the wreck (heading north)
    [187, 6.8, -89, 15, 0],
    [187, 6.8, -132, 15, 0],
    [185, 2.6, -171, 15, 0],
    [168, 1.6, -203, 16, -8],
    [122, 1.0, -231, 16, -6],     // north side, heading west
    [78, 0.25, -216, 16, 8],
    [28, 1.2, -231, 16, -6],
    [-33, 1.8, -221, 15, 0],
    [-92, 2.2, -213, 14, -8],
    [-136, 2.4, -181, 14, -10],   // skull cave (heading south)
    [-147, 2.2, -127, 14, 0],
    [-145, 2.2, -74, 14, 0],
    [-141, 2.0, -25, 13, 0],      // rope bridge
    [-141, 2.0, 33, 13, 0],
    [-141, 1.8, 89, 16, -4],      // final long sweeping corner: one smooth ~60 m radius left-hander (points sit on a circle, centre (-81, 89)),
    [-136.4, 1.7, 112, 17, -9],   // ~90 degrees and ~95 m of arc = about 3 s of drift at racing speed (enough for a full purple mini-turbo)
    [-123.4, 1.6, 131.4, 17.5, -11],
    [-104, 1.6, 144.4, 18, -11],
    [-81, 1.6, 149, 19, -8],
  ],

  sections: [
    { from: 214, to: 338, surface: 'shallow', style: 'shallow', shoulder: 3.5 },           // tidal flats
    { from: 366, to: 498, style: 'deck', elevated: true, shoulder: 1.4 },                  // boarding ramp, deck, broken stern
    { from: 598, to: 648, surface: 'shallow', style: 'shallow', shoulder: 3.5 },           // ford
    { from: 915, to: 995, style: 'cave', shoulder: 1.8 },                                  // skull-mouth treasure cave
    { from: 1024, to: 1092, style: 'rope', elevated: true, shoulder: 1.4 },                // rope bridge over the inlet
  ],
  features: {
    ship: { from: 366, to: 498, hullFrom: 392, sternFrom: 452, mastA: 404, mastB: 378 },
    cave: { from: 915, to: 995 },
    bridge: { from: 1024, to: 1092 },
    sheets: [{ from: 214, to: 338 }, { from: 598, to: 648 }],
  },
  boostPads: [
    { s: 62, lat: 0, len: 9, widthFrac: 0.38 },
    { s: 334, lat: 0, len: 10, widthFrac: 0.4 },        // up the boarding ramp
    { s: 548, lat: 0.3, len: 9, widthFrac: 0.3 },
    { s: 998, lat: 0, len: 9, widthFrac: 0.38 },        // out of the cave, onto the bridge
    { s: 1222, lat: -0.3, len: 9, widthFrac: 0.3 },     // exit of the long final corner
  ],
  ramps: [
    { s: 742, lat: 0, len: 10, widthFrac: 0.55, height: 2.0 },   // beach jump
  ],
  coins: [
    { s: 90, lat: -0.5, count: 6, spacing: 4.5, pattern: 'line' },
    { s: 236, lat: 0, count: 8, spacing: 5, pattern: 'zigzag', amp: 0.45 },
    { s: 402, lat: 0, count: 8, spacing: 4.5, pattern: 'line' },
    { s: 526, lat: 0.4, count: 6, spacing: 4, pattern: 'line' },
    { s: 610, lat: 0, count: 7, spacing: 4.5, pattern: 'zigzag', amp: 0.4 },
    { s: 722, lat: 0, count: 6, spacing: 4.5, pattern: 'arc', height: 2.6 },
    { s: 926, lat: 0, count: 10, spacing: 5, pattern: 'zigzag', amp: 0.5 },
    { s: 1036, lat: 0, count: 8, spacing: 5, pattern: 'line' },
    { s: 1135, lat: -0.5, count: 9, spacing: 4.5, pattern: 'line' },
  ],
  itemBoxes: [
    { s: 150, count: 4, spread: 0.7 },
    { s: 540, count: 4, spread: 0.7 },
    { s: 790, count: 4, spread: 0.7 },
    { s: 1130, count: 4, spread: 0.7 },
  ],
  hazards: [   // beach cannons lob balls at marked spots on the road (red ring = incoming)
    { type: 'cannon_shot', s: 690, lat: 0.45, side: 1, period: 7, phase: 0 },
    { type: 'cannon_shot', s: 772, lat: -0.45, side: -1, period: 7, phase: 3.5 },
    { type: 'cannon_shot', s: 880, lat: 0.4, side: 1, period: 8, phase: 1.5 },
  ],
  terrain: {
    island: { n: 90, s: 80, e: 90, w: 90, radius: 120, wobble: 8 },
    bays: [{ c: [20, -40], r: 105 }, { c: [-141, 8], r: 46 }, { c: [80, -220], r: 34 }, { c: [162, 70], r: 40 }],
    hills: [{ c: [-182, -128], r: 70, h: 22 }, { c: [-200, -165], r: 45, h: 14 }],
    dunes: 0.6,
  },
  scenery: {
    density: 1, kinds: {}, seed: 31,
    placements: [],
    clearZones: [   // no scattered props around the big set pieces
      { at: [187, -90], r: 34 }, { at: [187, -125], r: 34 }, { at: [185, -160], r: 30 },
      { at: [-147, -115], r: 32 }, { at: [-145, -85], r: 32 }, { at: [-143, -55], r: 32 },
    ],
  },
};
