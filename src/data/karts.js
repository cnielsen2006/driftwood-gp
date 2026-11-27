// Kart roster. Stats are 1..10 design values; physics maps them to real numbers (see config.js).
// `style` drives the procedural model in src/kart/kartModel.js.
export const KARTS = [
  { id: 'dune_hopper',  name: 'Dune Hopper',  blurb: 'A plucky little buggy. Does everything okay.',
    stats: { speed: 5, accel: 6, handling: 6, weight: 4 }, price: 0,
    style: { body: 'buggy',   primary: 0xff7a1a, secondary: 0xffe08a, accent: 0x2b2b33 } },
  { id: 'tide_runner',  name: 'Tide Runner',  blurb: 'Light, twitchy and quick off the line.',
    stats: { speed: 4, accel: 9, handling: 8, weight: 2 }, price: 1500,
    style: { body: 'roadster', primary: 0x16b8d9, secondary: 0xffffff, accent: 0x0d3b66 } },
  { id: 'crab_cruiser', name: 'Crab Cruiser', blurb: 'Wide, heavy, and very hard to shove around.',
    stats: { speed: 6, accel: 4, handling: 5, weight: 9 }, price: 2500,
    style: { body: 'crab',    primary: 0xe63946, secondary: 0xffb4a2, accent: 0x3d0c11 } },
  { id: 'tiki_truck',   name: 'Tiki Truck',   blurb: 'Monster wheels shrug off sand and rough stuff.',
    stats: { speed: 6, accel: 5, handling: 4, weight: 8 }, price: 4000,
    style: { body: 'truck',   primary: 0x7cb518, secondary: 0xf3de8a, accent: 0x5c3d2e } },
  { id: 'jet_shell',    name: 'Jet Shell',    blurb: 'Blistering top speed. Corners like a dropped piano.',
    stats: { speed: 10, accel: 3, handling: 3, weight: 6 }, price: 7000,
    style: { body: 'rocket',  primary: 0x9b5de5, secondary: 0xf15bb5, accent: 0x1b1b3a } },
  { id: 'moon_skipper', name: 'Moon Skipper', blurb: 'Prototype rover. Superb at everything, costs a fortune.',
    stats: { speed: 8, accel: 8, handling: 8, weight: 5 }, price: 15000,
    style: { body: 'rover',   primary: 0xe9ecef, secondary: 0xffd60a, accent: 0x343a40 } },
];

export const UPGRADE_KEYS = ['speed', 'accel', 'handling'];
export const UPGRADE_MAX_LEVEL = 4;                 // each level adds +0.5 to that stat
export const upgradeCost = (level) => 400 * (level + 1) * (level + 1); // cost to go from `level` to level+1

export const kartById = (id) => KARTS.find(k => k.id === id) || KARTS[0];
