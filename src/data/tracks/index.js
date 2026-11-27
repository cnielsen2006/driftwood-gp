// Track registry. Add a track by importing its def and listing it in TRACKS.
// TRACK_LIST also lists planned tracks (available:false) so menus can show the full roster.
import coconut_cove from './coconut_cove.js';
import wreckers_reef from './wreckers_reef.js';

import glacier_bay from './glacier_bay.js';
import mossy_ruins from './mossy_ruins.js';
import lantern_pier from './lantern_pier.js';
import cinder_peak from './cinder_peak.js';

export const TRACKS = {
  coconut_cove,
  wreckers_reef,
  glacier_bay,
  mossy_ruins,
  lantern_pier,
  cinder_peak,
};

export const TRACK_LIST = [
  { id: 'coconut_cove', name: 'Coconut Cove', theme: 'beach', cup: 'sandcastle', available: true },
  { id: 'mossy_ruins', name: 'Mossy Ruins', theme: 'jungle', cup: 'sandcastle', available: false },
  { id: 'lantern_pier', name: 'Lantern Pier', theme: 'night', cup: 'sandcastle', available: false },
  { id: 'cinder_peak', name: 'Cinder Peak', theme: 'volcano', cup: 'tempest', available: false },
  { id: 'glacier_bay', name: 'Glacier Bay', theme: 'ice', cup: 'tempest', available: false },
  { id: 'wreckers_reef', name: "Wrecker's Reef", theme: 'reef', cup: 'tempest', available: false },
].map(t => ({ ...t, available: !!TRACKS[t.id] }));

export const getTrackDef = (id) => TRACKS[id] || TRACKS.coconut_cove;
export const trackIds = () => Object.keys(TRACKS);
