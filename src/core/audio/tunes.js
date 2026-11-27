// Driftwood GP - original tunes (all melodies composed for this project).
//
// Every tune is 16 bars: an 8-bar A section then an 8-bar B section, looping.
// spb = steps per bar (16 = sixteenth-note grid in 4/4, 12 = sixteenth grid in 6/8). bpm counts quarter notes.
//
// prog:   one chord symbol per bar, 8 per section (C, Am, F#m, Bb, G7, Dm7, Cmaj7, Gsus, Ddim, E5 ...)
// lead:   4 phrases per section, each phrase = 2 bars separated by '|'.
//         token = note[:steps] e.g. "e5:2" (default 1 step); "r:4" is a rest. Every bar must add up to spb steps.
// comp / bass / arp / drums: per-section step patterns (one bar, spb characters).
//   drum chars:  x normal, X accent, g ghost, . rest      bass chars: 1 root, 5 fifth, 8 octave, 3 third, b b7, 2 second, ~ approach, . rest
//   arp chars: digit = index into the chord tones (0,1,2 + octave copies), . rest
//   comp: instrument = COMP name; arp / bass / lead: INST name.

const P = (...bars) => bars.join(' | ');

// ------------------------------------------------------------------ menu: breezy ukulele / marimba groove (C major)
const menu = (() => {
  const a1 = P('e5:2 g5:2 c6:4 g5:2 e5:2 g5:2 a5:2', 'a5:3 g5:1 e5:4 c5:2 e5:2 d5:2 c5:2');
  const a2 = P('f5:2 a5:2 c6:4 a5:2 f5:2 a5:2 c6:2', 'b5:3 a5:1 g5:4 d5:2 g5:2 b5:4');
  const a3 = P('d6:2 c6:2 a5:4 f5:2 a5:2 d6:2 c6:2', 'b5:2 a5:2 g5:4 r:4 d5:2 g5:2');
  const b1 = P('a5:1 r:1 a5:2 c6:2 a5:2 f5:2 a5:2 c6:2 a5:2', 'b5:1 r:1 b5:2 d6:2 b5:2 g5:2 b5:2 d6:2 b5:2');
  const b2 = P('g5:2 b5:2 e6:4 d6:2 b5:2 g5:2 b5:2', 'c6:2 e6:2 a5:4 c6:2 b5:2 a5:2 e5:2');
  const b3 = P('d6:1 r:1 d6:2 f6:2 d6:2 a5:2 d6:2 f6:2 d6:2', 'g5:2 b5:2 d6:2 g6:4 f6:2 d6:2 b5:2');
  const b4 = P('e6:4 c6:2 g5:2 e6:2 c6:2 g5:2 e5:2', 'c6:4 g5:2 e5:2 c5:4 r:4');
  return {
    bpm: 104, spb: 16, swing: 0.14, vol: 0.62,
    prog: { A: 'C Am F G C Am Dm G', B: 'F G Em Am Dm G C C' },
    lead: { A: [a1, a2, a1, a3], B: [b1, b2, b3, b4] }, leadInst: { A: 'marimba', B: 'marimba' },
    comp: { inst: 'uke', A: 'x..x..x.x..x..x.', B: 'x.xx.xx.x.xx.xx.' },
    bass: { inst: 'upright', A: '1.....5.1.....5.', B: '1...5...1.5.8...' },
    pad: { inst: 'pad', A: false, B: true },
    drums: {
      A: { kicks: 'x.....x...x.....', rim: '....x.......x...', shaker: 'xgxgxgxgxgxgxgxg' },
      B: { kicks: 'x...x.x.x...x.x.', rim: '....x.......x...', shaker: 'xgxgxgxgxgxgxgxg', tomhi: '..........x...x.' },
    },
    mix: { drums: 0.6, bass: 0.8, comp: 0.5, lead: 0.75, pad: 0.4 },
  };
})();

// ------------------------------------------------------------------ race_beach: surf / calypso, steel-drum lead (G major, 3+3+2 feel)
const race_beach = (() => {
  const a1 = P('d5:3 g5:3 b5:2 d6:3 b5:3 g5:2', 'a5:3 b5:3 g5:2 d5:3 e5:3 g5:2');
  const a2 = P('e5:3 g5:3 c6:2 e6:3 c6:3 g5:2', 'd6:3 c6:3 b5:2 g5:3 a5:3 b5:2');
  const a3 = P('d5:3 g5:3 b5:2 d6:3 b5:3 g5:2', 'e5:3 g5:3 b5:2 e6:3 d6:3 b5:2');
  const a4 = P('c6:3 b5:3 a5:2 e5:3 a5:3 c6:2', 'd6:3 c6:3 a5:2 f#5:3 a5:3 d6:2');
  const b1 = P('g5:2 e6:6 d6:2 c6:2 b5:2 g5:2', 'a5:2 f#6:6 e6:2 d6:2 c6:2 a5:2');
  const b2 = P('b5:2 g6:6 f#6:2 e6:2 d6:2 b5:2', 'g5:2 e6:6 d6:2 b5:2 g5:2 e5:2');
  const b3 = P('e6:3 e6:3 d6:2 c6:3 b5:3 g5:2', 'a5:3 a5:3 f#5:2 a5:3 d6:3 f#6:2');
  const b4 = P('g6:4 d6:2 b5:2 g5:4 b5:2 d6:2', 'a5:3 f#5:3 d5:2 r:4 a4:2 d5:2');
  return {
    bpm: 126, spb: 16, swing: 0.08, vol: 0.5,
    prog: { A: 'G G C C G Em Am D', B: 'C D G Em C D G D' },
    lead: { A: [a1, a2, a3, a4], B: [b1, b2, b3, b4] }, leadInst: { A: 'steel', B: 'steel' },
    comp: { inst: 'uke', A: '..x...x...x...x.', B: 'x..x..x.x..x..x.' },
    bass: { inst: 'upright', A: '1..1..5.1..1..5.', B: '1.5.1.5.8.5.1.5.' },
    pad: { inst: 'pad', A: false, B: true },
    drums: {
      A: { kick: 'x...x...x...x...', snare: '....x.......x...', hat: 'x.g.x.g.x.g.x.g.', shaker: 'gxgxgxgxgxgxgxgx' },
      B: { kick: 'x...x..xx...x...', snare: '....x.......x...', hat: 'x.x.x.x.x.x.x.x.', shaker: 'gxgxgxgxgxgxgxgx', tomhi: '...........x.x..' },
    },
    mix: { drums: 0.6, bass: 0.8, comp: 0.55, lead: 0.7, pad: 0.35 },
  };
})();

// ------------------------------------------------------------------ race_jungle: percussive pentatonic, marimba then flute (A minor pentatonic)
const race_jungle = (() => {
  const a1 = P('a4:2 c5:2 e5:2 a5:2 g5:2 e5:2 c5:2 e5:2', 'a5:3 g5:1 e5:2 d5:2 e5:4 r:4');
  const a2 = P('c5:2 e5:2 g5:2 c6:2 g5:2 e5:2 g5:2 e5:2', 'd5:2 g5:2 a5:2 d6:2 a5:2 g5:2 d5:4');
  const a3 = P('e5:2 g5:2 a5:2 e6:2 d6:2 a5:2 g5:2 e5:2', 'g5:4 a5:2 g5:2 e5:2 d5:2 c5:2 d5:2');
  const b1 = P('e6:6 d6:2 c6:4 a5:4', 'g5:4 a5:2 c6:2 d6:8');
  const b2 = P('e6:4 g6:4 e6:4 d6:4', 'c6:2 d6:2 e6:2 d6:2 c6:4 a5:4');
  const b3 = P('e6:6 g6:2 e6:4 d6:4', 'd6:4 c6:2 a5:2 g5:8');
  const b4 = P('a5:4 c6:4 e6:4 a6:4', 'g6:2 e6:2 d6:2 c6:2 a5:8');
  return {
    bpm: 112, spb: 16, swing: 0.06, vol: 0.44,
    prog: { A: 'Am Am C G Am Am Em G', B: 'C G C C Em G Am Am' },
    lead: { A: [a1, a2, a1, a3], B: [b1, b2, b3, b4] }, leadInst: { A: 'marimba', B: 'flute' },
    bass: { inst: 'sub', A: '1.....1...5...1.', B: '1..1..1.5..5..8.' },
    pad: { inst: 'pad', A: false, B: true },
    arp: { inst: 'marimba', oct: 0, A: '0.1.2.1.0.1.2.1.', B: '0...2...1...2...' },
    drums: {
      A: { kick: 'x.......x.x.....', tomhi: '.x..x..x..x..x..', tomlo: 'x..x..x.....x...', clave: 'x..x..x...x...x.', shaker: 'xgxgxgxgxgxgxgxg' },
      B: { kick: 'x...x...x...x...', tomhi: '..x...x.x...x.x.', tomlo: '....x.......x...', clave: 'x..x..x...x...x.', shaker: 'xgxgxgxgxgxgxgxg' },
    },
    mix: { drums: 0.6, bass: 0.75, arp: 0.4, lead: 0.7, pad: 0.4 },
  };
})();

// ------------------------------------------------------------------ race_volcano: driving D minor, heavy bass
const race_volcano = (() => {
  const a1 = P('d5:2 d5:2 f5:2 a5:2 g5:2 f5:2 d5:2 f5:2', 'a5:4 g5:2 f5:2 e5:2 f5:2 d5:4');
  const a2 = P('bb5:2 bb5:2 a5:2 g5:2 f5:4 d5:4', 'e5:2 g5:2 c6:2 g5:2 e5:2 g5:2 c6:4');
  const a3 = P('g5:2 bb5:2 d6:2 bb5:2 g5:4 d5:4', 'e5:2 a5:2 c#6:2 e6:2 c#6:2 a5:2 e5:2 c#5:2');
  const b1 = P('f6:4 d6:2 f6:2 bb5:4 d6:4', 'e6:4 c6:2 e6:2 g5:4 c6:4');
  const b2 = P('d6:2 f6:2 a6:4 f6:2 d6:2 a5:4', 'd6:4 c6:2 bb5:2 a5:8');
  const b3 = P('d6:2 d6:2 f6:4 d6:2 bb5:2 d6:4', 'c6:2 e6:2 g6:4 e6:2 c6:2 g5:4');
  const b4 = P('c#6:2 e6:2 a6:4 e6:2 c#6:2 a5:4', 'a5:2 c#6:2 e6:2 g6:2 f#6:2 e6:2 d6:2 c#6:2');
  return {
    bpm: 148, spb: 16, swing: 0, vol: 0.37,
    prog: { A: 'Dm Dm Bb C Dm Dm Gm A', B: 'Bb C Dm Dm Bb C A A' },
    lead: { A: [a1, a2, a1, a3], B: [b1, b2, b3, b4] }, leadInst: { A: 'grit', B: 'brass' },
    comp: { inst: 'stab', A: 'x..x..x.x..x..x.', B: 'x..xx..x..x.x...' },
    bass: { inst: 'growl', A: '1.11.1.11.11.1.1', B: '1.1.1.1.8.8.5.5.' },
    pad: { inst: 'pad', A: false, B: true },
    drums: {
      A: { kick: 'x...x...x...x.x.', snare: '....x.......x...', clap: '....x.......x...', hat: 'x.x.x.x.x.x.x.x.', ohat: '.......x.......x' },
      B: { kick: 'x.xxx...x.xxx...', snare: '....x.......x...', clap: '....x.......x...', hat: 'xxxxxxxxxxxxxxxx', tomlo: '............x.x.' },
    },
    mix: { drums: 0.75, bass: 0.9, comp: 0.4, lead: 0.6, pad: 0.3 },
  };
})();

// ------------------------------------------------------------------ race_night: synthwave funfair (A minor / C major)
const race_night = (() => {
  const a1 = P('e5:2 a5:2 c6:2 e6:2 d6:4 c6:4', 'c6:2 a5:2 f5:2 a5:2 c6:4 r:4');
  const a2 = P('e5:2 g5:2 c6:2 e6:2 d6:2 c6:2 g5:4', 'b5:2 d6:2 g6:4 f6:2 d6:2 b5:4');
  const a3 = P('f6:4 e6:2 d6:2 a5:4 d6:4', 'g#5:2 b5:2 e6:4 b5:2 g#5:2 e5:4');
  const b1 = P('a5:4 c6:4 f6:4 e6:2 d6:2', 'd6:4 b5:4 g5:4 b5:2 d6:2');
  const b2 = P('e6:6 d6:2 c6:4 g5:4', 'a5:2 c6:2 e6:4 a6:4 g6:4');
  const b3 = P('f6:3 e6:1 d6:2 c6:2 a5:4 c6:4', 'b5:2 d6:2 g6:2 d6:2 b5:2 g5:2 d5:4');
  const b4 = P('g5:2 b5:2 e6:4 d6:2 b5:2 g5:4', 'g#5:2 b5:2 e6:2 g#6:2 f#6:2 e6:2 d6:2 b5:2');
  return {
    bpm: 112, spb: 16, swing: 0, vol: 0.36,
    prog: { A: 'Am F C G Am F Dm E', B: 'F G C Am F G Em E' },
    lead: { A: [a1, a2, a1, a3], B: [b1, b2, b3, b4] }, leadInst: { A: 'lead', B: 'lead' },
    comp: { inst: 'organ', A: '..x...x...x...x.', B: 'x..x..x.x..x..x.' },
    bass: { inst: 'synbass', A: '1.1.1.1.1.1.1.1.', B: '1.1.8.1.1.1.8.1.' },
    pad: { inst: 'pad', A: true, B: true },
    arp: { inst: 'arpy', oct: 0, A: '0121012101210121', B: '0212021302120213' },
    drums: {
      A: { kick: 'x...x...x...x...', clap: '....x.......x...', hat: 'x.x.x.x.x.x.x.x.', ohat: '..x...x...x...x.' },
      B: { kick: 'x...x...x...x...', clap: '....x.......x..x', hat: 'xxxxxxxxxxxxxxxx', ohat: '..x...x...x...x.', tomhi: '..............xx' },
    },
    mix: { drums: 0.65, bass: 0.8, comp: 0.35, lead: 0.6, pad: 0.35, arp: 0.35 },
  };
})();

// ------------------------------------------------------------------ race_ice: sparkling bells, lighter (F major)
const race_ice = (() => {
  const a1 = P('a5:2 c6:2 f6:4 e6:2 c6:2 a5:4', 'e6:2 c6:2 a5:2 c6:2 e6:6 r:2');
  const a2 = P('d6:2 f6:2 bb6:4 a6:2 f6:2 d6:4', 'e6:2 g6:2 c7:4 g6:2 e6:2 c6:4');
  const a3 = P('c6:2 f6:2 a6:4 g6:2 f6:2 c6:4', 'd6:2 f6:2 a6:4 f6:2 d6:2 a5:4');
  const a4 = P('bb5:2 d6:2 f6:2 bb6:2 a6:2 f6:2 d6:4', 'g6:2 e6:2 c6:2 e6:2 d6:2 c6:2 g5:4');
  const b1 = P('a6:2 f6:2 d6:2 f6:2 a6:2 f6:2 d6:2 f6:2', 'bb6:2 f6:2 d6:2 f6:2 bb6:2 f6:2 d6:2 f6:2');
  const b2 = P('a6:2 f6:2 c6:2 f6:2 a6:2 f6:2 c6:2 f6:2', 'g6:2 e6:2 c6:2 e6:2 g6:2 e6:2 c6:2 e6:2');
  const b3 = P('d6:4 f6:4 a6:4 d7:4', 'd7:4 bb6:4 f6:4 d6:4');
  const b4 = P('e6:4 g6:4 c7:4 g6:4', 'e7:2 d7:2 c7:2 g6:2 e6:2 g6:2 c6:4');
  return {
    bpm: 120, spb: 16, swing: 0.05, vol: 0.67,
    prog: { A: 'F Am Bb C F Dm Bb C', B: 'Dm Bb F C Dm Bb C C' },
    lead: { A: [a1, a2, a3, a4], B: [b1, b2, b3, b4] }, leadInst: { A: 'bell', B: 'glass' },
    bass: { inst: 'sub', A: '1.......5.......', B: '1...1...5...5...' },
    pad: { inst: 'pad', A: true, B: true },
    arp: { inst: 'pluck', oct: 12, A: '0.1.2.1.0.1.2.1.', B: '0.1.2.3.2.1.0.1.' },
    drums: {
      A: { kicks: 'x.....x.x.......', rim: '....x.......x...', shaker: 'xgxgxgxgxgxgxgxg', hat: 'g.g.g.g.g.g.g.g.' },
      B: { kicks: 'x...x...x...x...', rim: '....x.......x...', shaker: 'xxxxxxxxxxxxxxxx', hat: 'g.g.g.g.g.g.g.g.' },
    },
    mix: { drums: 0.45, bass: 0.6, lead: 0.65, pad: 0.4, arp: 0.35 },
  };
})();

// ------------------------------------------------------------------ race_reef: swashbuckling 6/8 (D minor, relief into F major)
const race_reef = (() => {
  const a1 = P('d5:4 e5:2 f5:6', 'a5:4 g5:2 f5:2 e5:2 d5:2');
  const a2 = P('e5:4 g5:2 c6:6', 'bb5:2 a5:2 g5:2 a5:6');
  const a3 = P('d5:4 e5:2 f5:6', 'g5:4 bb5:2 d6:6');
  const a4 = P('c#6:4 e6:2 a5:6', 'a5:2 g5:2 f#5:2 e5:2 c#5:2 e5:2');
  const b1 = P('a5:4 c6:2 f6:6', 'e6:4 c6:2 g5:6');
  const b2 = P('d6:4 f6:2 bb6:6', 'bb5:2 d6:2 g6:2 d6:2 bb5:2 g5:2');
  const b3 = P('a5:2 c6:2 f6:2 a6:6', 'g6:4 e6:2 c6:6');
  const b4 = P('e6:4 c#6:2 e6:6', 'a6:2 g6:2 f#6:2 e6:2 d6:2 c#6:2');
  return {
    bpm: 150, spb: 12, swing: 0, vol: 0.58,
    prog: { A: 'Dm Dm C C Dm Gm A A', B: 'F C Bb Gm F C A A' },
    lead: { A: [a1, a2, a3, a4], B: [b1, b2, b3, b4] }, leadInst: { A: 'reed', B: 'fiddle' },
    comp: { inst: 'reedhit', A: '..x.x...x.x.', B: '..x.x.x.x.x.' },
    bass: { inst: 'upright', A: '1.....5.....', B: '1.....5...5.' },
    drums: {
      A: { kick: 'x.....x.....', tomhi: '..x...x.x...', shaker: 'x.x.x.x.x.x.' },
      B: { kick: 'x.....x...x.', snare: '......x...x.', hat: 'x.x.x.x.x.x.', cow: '......x.....' },
    },
    mix: { drums: 0.6, bass: 0.85, comp: 0.5, lead: 0.65 },
  };
})();

// ------------------------------------------------------------------ results: short triumphant loop (C major)
const results = (() => {
  const a1 = P('c5:2 e5:2 g5:4 c6:2 b5:2 g5:4', 'd5:2 g5:2 b5:4 d6:2 c6:2 b5:4');
  const a2 = P('e5:2 a5:2 c6:4 e6:2 d6:2 c6:4', 'e5:2 g5:2 b5:4 e6:4 d6:2 b5:2');
  const a3 = P('f5:2 a5:2 c6:4 f6:2 e6:2 c6:4', 'g5:2 c6:2 e6:4 g6:8');
  const a4 = P('f6:2 e6:2 d6:2 c6:2 a5:4 c6:4', 'b5:2 d6:2 g6:4 f6:2 d6:2 b5:4');
  const b1 = P('c6:2 f6:2 a6:4 g6:2 f6:2 c6:4', 'd6:2 g6:2 b6:4 a6:2 g6:2 d6:4');
  const b2 = P('e6:2 g6:2 c7:4 b6:2 g6:2 e6:4', 'a5:2 c6:2 e6:4 a6:4 g6:2 e6:2');
  const b3 = P('f6:4 a6:4 c7:4 a6:4', 'g6:4 f6:2 e6:2 d6:4 b5:4');
  const b4 = P('c6:2 e6:2 g6:2 c7:6 g6:2 e6:2', 'c7:8 r:4 g5:2 c6:2');
  return {
    bpm: 132, spb: 16, swing: 0, vol: 0.38,
    prog: { A: 'C G Am Em F C F G', B: 'F G C Am F G C C' },
    lead: { A: [a1, a2, a3, a4], B: [b1, b2, b3, b4] }, leadInst: { A: 'brass', B: 'brass' },
    comp: { inst: 'stab', A: '..x...x...x...x.', B: 'x.x.x.x.x.x.x.x.' },
    bass: { inst: 'synbass', A: '1.1.1.8.1.1.1.8.', B: '1.8.1.8.1.8.1.8.' },
    pad: { inst: 'pad', A: true, B: true },
    drums: {
      A: { kick: 'x...x...x...x...', snare: '....x..x....x...', hat: 'x.x.x.x.x.x.x.x.' },
      B: { kick: 'x...x...x...x.x.', snare: '....x...x...x.xx', hat: 'xxxxxxxxxxxxxxxx', clap: '....x.......x...' },
    },
    mix: { drums: 0.6, bass: 0.75, comp: 0.45, lead: 0.7, pad: 0.35 },
  };
})();

export const TUNES = { menu, race_beach, race_jungle, race_volcano, race_night, race_ice, race_reef, results };
