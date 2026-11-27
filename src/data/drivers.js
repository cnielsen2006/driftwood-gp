// Driver roster (all original characters). `look` drives the procedural driver model.
// `ability` is a once-per-race signature move (implemented in the items system, milestone 3+).
export const DRIVERS = [
  { id: 'pepper',  name: 'Pepper Okoro',    blurb: 'Garage prodigy. Built her first engine out of a blender.',
    look: { skin: 0x8d5524, outfit: 0xff7a1a, helmet: 0xffd60a, hat: 'cap' },
    ability: { id: 'overclock', name: 'Overclock', desc: 'A long, fierce turbo burn.' }, price: 0 },
  { id: 'marlow',  name: 'Captain Marlow',  blurb: 'Retired lighthouse keeper. Knows every rock on the coast.',
    look: { skin: 0xf1c27d, outfit: 0x0d3b66, helmet: 0xffffff, hat: 'captain' },
    ability: { id: 'foghorn', name: 'Foghorn', desc: 'A blast that spins out everyone nearby.' }, price: 0 },
  { id: 'koa',     name: 'Koa Breaker',     blurb: 'Surfs at dawn, races at noon, naps by two.',
    look: { skin: 0xc68642, outfit: 0x16b8d9, helmet: 0xf15bb5, hat: 'visor' },
    ability: { id: 'big_wave', name: 'Big Wave', desc: 'Ride a wave forward, washing rivals aside.' }, price: 1000 },
  { id: 'fathom',  name: 'Dr. Fathom',      blurb: 'Marine biologist. Never takes the diving helmet off.',
    look: { skin: 0xe0ac69, outfit: 0xb08d57, helmet: 0xb08d57, hat: 'diving' },
    ability: { id: 'ink_cloud', name: 'Ink Cloud', desc: 'Squirts ink over the screens of everyone ahead.' }, price: 2000 },
  { id: 'zuzu',    name: 'ZUZU-9',          blurb: 'A smoothie-stand robot that developed a taste for speed.',
    look: { skin: 0xbfc9d1, outfit: 0x7cb518, helmet: 0xbfc9d1, hat: 'antenna' },
    ability: { id: 'magnet', name: 'Coin Magnet', desc: 'Pulls in coins and steals a rival\'s item.' }, price: 3000 },
  { id: 'nana',    name: 'Nana Brisa',      blurb: 'Seventy-three. Bakes on weekdays, drifts on weekends.',
    look: { skin: 0xffdbac, outfit: 0xf15bb5, helmet: 0x9b5de5, hat: 'bun' },
    ability: { id: 'hot_pie', name: 'Hot Pie Barrage', desc: 'Lobs three scalding pies down the track.' }, price: 4000 },
  { id: 'rook',    name: 'Rook Tanaka',     blurb: 'Stunt double. Has crashed professionally in forty films.',
    look: { skin: 0xf1c27d, outfit: 0x2b2b33, helmet: 0xe63946, hat: 'fullface' },
    ability: { id: 'ghost_run', name: 'Ghost Run', desc: 'Turns intangible and immune for a few seconds.' }, price: 5000 },
  { id: 'bibi',    name: 'Bibi Lagoon',     blurb: 'Treasure diver with a parrot and a questionable map.',
    look: { skin: 0x8d5524, outfit: 0x2a9d8f, helmet: 0xe9c46a, hat: 'bandana' },
    ability: { id: 'parrot', name: 'Polly Strike', desc: 'A homing parrot pesters the race leader.' }, price: 6000 },
];

export const driverById = (id) => DRIVERS.find(d => d.id === id) || DRIVERS[0];
