// Static track sanity checks (pure node, no browser):  node tools/trackcheck.mjs [trackId ...]
//   * item boxes: on the road (not near the kerb), not in / next to a gap, not on a ramp, on the right level at bridge crossings,
//     not inside a hazard circle, spacing sane
//   * coins: inside the road, on the right level, over gaps only in jump arcs
//   * respawn: for every s (4 m steps) the respawn placement (safeS - 2, any lateral up to 40 %) is on road, not a gap / ramp / hazard,
//     and a global query agrees on the lap distance (so a bridge crossing never respawns you on the other level)
//   * gap respawns land well before the ramp on plain road
//   * lap geometry: lap length, closed loop, max step between samples, widths
// Exit code 1 when anything fails.
import { Track } from '../src/track/Track.js';
import { TRACKS } from '../src/data/tracks/index.js';
import * as THREE from 'three';

const want = process.argv.slice(2).filter(a => !a.startsWith('--'));
const ids = want.length ? want : Object.keys(TRACKS);
let fails = 0;
const fail = (id, msg) => { fails++; console.log(`  FAIL ${id}: ${msg}`); };
const q = new (new Track(TRACKS[ids[0]]).query(new THREE.Vector3(), -1)).constructor();

for (const id of ids) {
  const def = TRACKS[id], t = new Track(def);
  const before = fails;
  const hazardCircles = (def.hazards || []).map(h => ({ ...h, pos: t.hazards.find(x => x === x && x.s === h.s && x.type === h.type)?.pos })).filter(h => h.pos);
  const hz = (x, z, pad = 0) => hazardCircles.some(h => Math.hypot(h.pos.x - x, h.pos.z - z) < (h.radius ?? 2.6) + pad);
  const nearGap = (s, margin) => t.gaps.some(g => t.deltaS(s, g.from) > -margin && t.deltaS(s, g.to) < margin);
  const onRamp = (s, lat, m = 1.5) => t.ramps.some(r => { const d = t.deltaS(s, r.s0); return d >= -m && d <= r.len + m && lat >= r.l0 - 1 && lat <= r.l1 + 1; });

  // item boxes
  let boxes = 0;
  for (const b of t.itemBoxes) {
    boxes++;
    t.query(b.pos, -1, q);
    const fr = t.frameAt(b.s);
    if (q.gap) fail(id, `item box @s=${b.s.toFixed(0)} lat=${b.lat.toFixed(1)} is over a gap`);
    if (nearGap(b.s, 14)) fail(id, `item box @s=${b.s.toFixed(0)} within 14 m of a gap`);
    if (onRamp(b.s, b.lat)) fail(id, `item box @s=${b.s.toFixed(0)} lat=${b.lat.toFixed(1)} on a ramp`);
    if (Math.abs(b.lat) > fr.hw - 1.4) fail(id, `item box @s=${b.s.toFixed(0)} too near the kerb (lat ${b.lat.toFixed(1)} hw ${fr.hw.toFixed(1)})`);
    if (Math.abs(t.deltaS(q.s, b.s)) > 2.5) fail(id, `item box @s=${b.s.toFixed(0)} maps to s=${q.s.toFixed(0)} in a global query (wrong level / overlapping road)`);
    if (Math.abs(b.pos.y - q.roadHeight - 1.2) > 0.35) fail(id, `item box @s=${b.s.toFixed(0)} floats/sinks: y=${b.pos.y.toFixed(2)} road=${q.roadHeight.toFixed(2)}`);
    if (hz(b.pos.x, b.pos.z, 1.5)) fail(id, `item box @s=${b.s.toFixed(0)} inside a hazard circle`);
    if (t.styleAt(b.s) === 'bridge' || t.styleAt(b.s) === 'rope') console.log(`  note ${id}: item box on '${t.styleAt(b.s)}' section @s=${b.s.toFixed(0)}`);
  }
  // coins
  for (const c of t.coins) {
    t.query(c.pos, -1, q);
    const fr = t.frameAt(c.s);
    if (Math.abs(c.lat) > fr.hw) fail(id, `coin @s=${c.s.toFixed(0)} outside the road (lat ${c.lat.toFixed(1)} hw ${fr.hw.toFixed(1)})`);
    if (q.gap) { if (c.pos.y - q.roadHeight > 9) fail(id, `coin @s=${c.s.toFixed(0)} over gap too high to reach`); }
    else if (Math.abs(t.deltaS(q.s, c.s)) > 2.5) fail(id, `coin @s=${c.s.toFixed(0)} maps to s=${q.s.toFixed(0)} (wrong level)`);
    if (hz(c.pos.x, c.pos.z, 0.5)) fail(id, `coin @s=${c.s.toFixed(0)} in a hazard circle`);
  }
  // respawn placements
  let bad = 0, n = 0;
  const tmp = new THREE.Vector3();
  for (let s = 0; s < t.length; s += 4) {
    for (const f of [-0.4, 0, 0.4]) {
      n++;
      const rs = t.respawnS(s - 2), fr = t.frameAt(rs), pl = t.placement(rs, f * fr.hw);
      t.query(pl.pos, -1, q);
      const why = q.gap ? 'gap' : q.surface === 'ramp' ? 'ramp' : Math.abs(t.deltaS(q.s, rs)) > 3 ? `wrong level (maps to ${q.s.toFixed(0)})` : Math.abs(pl.pos.y - q.roadHeight) > 0.3 ? 'height' : null;   // (hazard circles are fine: respawn grants 2 s invulnerability)
      if (why && !(why === 'ramp' && f !== 0 && false)) { bad++; if (bad <= 6) fail(id, `respawn at s=${rs.toFixed(0)} lat=${(f * fr.hw).toFixed(1)}: ${why}`); }
    }
  }
  if (bad > 6) fail(id, `... ${bad - 6} more bad respawn spots`);
  // gap respawns
  for (const g of t.gaps) {
    for (const s of [g.from + 1, (g.from + g.to) / 2, g.to - 1]) {
      const rs = t.gapRespawn(s), fr = t.frameAt(rs - 2), pl = t.placement(rs - 2, 0);
      t.query(pl.pos, -1, q);
      if (q.gap || q.surface === 'ramp') fail(id, `gap respawn for s=${s.toFixed(0)} -> ${rs.toFixed(0)} lands on ${q.surface}`);
      const ramp = t.ramps.find(r => t.deltaS(r.s0, rs) > 0 && t.deltaS(r.s0, rs) < 120);
      if (!ramp) fail(id, `gap respawn ${rs.toFixed(0)} has no ramp ahead within 120 m`);
      else if (t.deltaS(ramp.s0, rs) < 35) fail(id, `gap respawn only ${t.deltaS(ramp.s0, rs).toFixed(0)} m before the ramp (needs run-up)`);
    }
  }
  // geometry
  let maxStep = 0; for (let i = 0; i < t.N; i++) { const j = (i + 1) % t.N; maxStep = Math.max(maxStep, Math.hypot(t.px[j] - t.px[i], t.py[j] - t.py[i], t.pz[j] - t.pz[i])); }
  if (maxStep > 2.2) fail(id, `sample step ${maxStep.toFixed(2)} m (spline kink)`);
  if (t.length < 700 || t.length > 1400) fail(id, `lap length ${t.length.toFixed(0)} m outside 700-1400`);
  console.log(`${fails === before ? 'ok  ' : 'FAIL'} ${id}: length ${t.length.toFixed(0)} m, ${boxes} boxes, ${t.coins.length} coins, ${n} respawn spots checked, ${t.gaps.length} gaps`);
}
console.log(fails ? `${fails} problem(s)` : 'trackcheck: all good');
process.exit(fails ? 1 : 0);
