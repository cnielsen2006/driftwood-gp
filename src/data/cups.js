// Cups: ordered track lists + unlock rule. Menu / championship code reads this.
export const CUPS = [
  { id: 'sandcastle', name: 'Sandcastle Cup', tracks: ['coconut_cove', 'mossy_ruins', 'lantern_pier'], unlock: null },
  { id: 'tempest', name: 'Tempest Cup', tracks: ['cinder_peak', 'glacier_bay', 'wreckers_reef'], unlock: { cup: 'sandcastle', podium: true } },
];

export const cupById = (id) => CUPS.find(c => c.id === id) || CUPS[0];
export const cupForTrack = (trackId) => CUPS.find(c => c.tracks.includes(trackId)) || null;
