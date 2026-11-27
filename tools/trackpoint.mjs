// helper: node tools/trackpoint.mjs <track> "s,lat,up;..."  -> web x,y,z of the road point (lat metres + right, up above road)
import { Track } from '../src/track/Track.js';
import { getTrackDef } from '../src/data/tracks/index.js';
import * as THREE from 'three';
const t = new Track(getTrackDef(process.argv[2]));
const v = new THREE.Vector3();
console.log(process.argv[3].split(';').map(p => { const [s, lat, up] = p.split(',').map(Number); const fr = t.frameAt(s); t.pointAt(fr, lat, v, up); return [v.x, v.y, v.z].map(n => +n.toFixed(2)).join(','); }).join(';'));
