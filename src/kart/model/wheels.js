// Tyre + hub geometry (vertex coloured, axis = X, outer face towards +X; right wheels are turned 180deg).
import * as THREE from 'three';
import { Parts, lathe, shade, lighten } from './util.js';

/**
 * o: { R, W, seg, rows, lugs, lugH, lugW, tyre, hub, spoke, spokes, hubR, grooves, cap }
 * side: +1 (left wheel, outside = +X) or -1 (right wheel, outside = -X).
 */
export function buildWheelGeometry(o, side) {
  const { R, W } = o;
  const w = W / 2;
  const P = new Parts();
  const seg = o.seg || 12;

  // Tyre body: lathe around Y, then laid onto X.
  // R is the outer radius INCLUDING lug tops, so a wheel centred at y = R touches the ground exactly.
  const lugH0 = o.lugH || 0.035;
  const Rt = R - lugH0 * 0.9;
  const pro = [[R * 0.58, -w * 0.92], [Rt * 0.92, -w], [Rt, -w * 0.6]];
  if (o.grooves) pro.push([Rt * 0.94, -w * 0.25], [Rt * 0.94, w * 0.25]);
  pro.push([Rt, w * 0.6], [Rt * 0.92, w], [R * 0.58, w * 0.92]);
  const tyre = lathe(pro, seg);
  tyre.rotateZ(-Math.PI / 2);
  P.add(tyre, o.tyre);

  // Tread lugs (visible spin).
  const lugCol = lighten(o.tyre, 0.07);
  const rows = o.rows || 1, lugs = o.lugs || 10;
  const lugH = o.lugH || 0.035;
  const circ = 2 * Math.PI * R;
  for (let row = 0; row < rows; row++) {
    const xOff = rows === 1 ? 0 : (row === 0 ? -1 : 1) * W * 0.22;
    const lw = rows === 1 ? W * (o.lugW || 0.66) : W * 0.3;
    const phase = row * Math.PI / lugs;
    for (let i = 0; i < lugs; i++) {
      const a = phase + (i / lugs) * Math.PI * 2;
      const hl = lugH + 0.015;
      const rc = R - hl / 2;
      P.add(new THREE.BoxGeometry(lw, hl, (circ / lugs) * 0.46), lugCol, [xOff, rc * Math.cos(a), rc * Math.sin(a)], [a, 0, 0]);
    }
  }

  // Hubs: recessed outer disc, centre cap, spokes (flat quads); plain inner disc.
  const hubR = R * (o.hubR || 0.6);
  const hx = w * 0.9;
  const disc = (r, x, col, dir, seg2 = 10) => { const g = new THREE.CircleGeometry(r, seg2); g.rotateY(dir * Math.PI / 2); P.add(g, col, [x, 0, 0]); };
  disc(hubR, hx, o.hub, 1);
  disc(hubR, -hx, shade(o.hub, 0.6), -1, 8);
  P.cx(R * 0.19, R * 0.14, 0.05, o.spoke, [hx + 0.025, 0, 0], 6);
  const spokes = o.spokes || 5;
  for (let i = 0; i < spokes; i++) {
    const a = (i / spokes) * Math.PI * 2 + 0.3;
    const rc = hubR * 0.55;
    const q = new THREE.PlaneGeometry(0.07, hubR * 0.95);   // faces +Z; turn to face +X
    q.rotateY(Math.PI / 2);
    P.add(q, o.spoke, [hx + 0.006, rc * Math.cos(a), rc * Math.sin(a)], [a, 0, 0]);
  }

  const g = P.build();
  if (side < 0) g.rotateY(Math.PI);
  return g;
}
