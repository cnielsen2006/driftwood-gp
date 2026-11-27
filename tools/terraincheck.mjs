// Node check: terrain must stay below the road surface across the road width (no terrain poking through the road).
//   node tools/terraincheck.mjs mossy_ruins lantern_pier
import { Track } from '../src/track/Track.js';
import { getTheme } from '../src/track/themes/index.js';
import { createField } from '../src/track/scenery.js';
import { getTrackDef } from '../src/data/tracks/index.js';
import * as THREE from 'three';
let failed = 0;
for (const id of process.argv.slice(2)) {
  const def = getTrackDef(id), track = new Track(def), theme = getTheme(track.themeId);
  const field = createField(track, theme);
  let bad = 0, worst = 0, n = 0, minGap = 1e9; const spots = [];
  const v = new THREE.Vector3();
  for (let s = 0; s < track.length; s += 2.5) {
    const fr = track.frameAt(s);
    for (let lat = -fr.hw; lat <= fr.hw + 0.01; lat += 2) {
      track.pointAt(fr, lat, v);
      const h = field.height(v.x, v.z);
      const d = h - v.y; n++;
      if (d > 0.02) { bad++; worst = Math.max(worst, d); if (spots.length < 8) spots.push(`s=${s.toFixed(0)} lat=${lat.toFixed(1)} terrain ${d.toFixed(2)} above road`); }
    }
  }
  console.log(`${id}: samples=${n} terrainAboveRoad=${bad} worst=${worst.toFixed(2)} m`, spots.join(' | '));
  if (bad) failed++;
}
process.exit(failed ? 1 : 0);
