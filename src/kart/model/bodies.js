// The six kart bodies. Each builder fills a PartSet (B = painted body, M = metal/chrome, Li = lights,
// Gl = glass) in kart space: origin on the ground between the wheels, forward = +Z, left = +X.
import * as THREE from 'three';
import { shade, lighten, mix, sideExtrude, topExtrude, frontExtrude, latheZ, lathe, fenderGeo } from './util.js';

const CHROME = 0xdfe5ec;
const STEEL = 0x59606b;
const HEADLIGHT = 0xfff2b3;
const TAIL = 0xff3b30;
const GLASS = 0x9fd8ff;
const PI = Math.PI;

/** Static layout per body: wheels, cockpit and exhaust points. (No geometry here.) */
export const LAYOUTS = {
  buggy: {
    R: 0.34, W: 0.30, tx: 0.70, zf: 0.84, zr: -0.80, driverScale: 0.88,
    hip: [0, 0.55, -0.22], wheel: [0, 0.90, 0.22], tilt: 0.85, wr: 0.15,
    exhausts: [[-0.2, 0.5, -1.33], [0.2, 0.5, -1.33]],
    tyre: { seg: 12, lugs: 10, lugH: 0.04, spokes: 5, hubR: 0.6 },
  },
  roadster: {
    R: 0.30, W: 0.26, tx: 0.68, zf: 0.82, zr: -0.78, driverScale: 0.86,
    hip: [0, 0.60, -0.2], wheel: [0, 0.94, 0.16], tilt: 0.95, wr: 0.145,
    exhausts: [[-0.3, 0.3, -1.3], [0.3, 0.3, -1.3]],
    tyre: { seg: 12, lugs: 12, lugH: 0.015, lugW: 0.8, spokes: 7, hubR: 0.72 },
  },
  crab: {
    R: 0.34, W: 0.32, tx: 0.74, zf: 0.80, zr: -0.78, driverScale: 0.88,
    hip: [0, 0.55, -0.02], wheel: [0, 0.90, 0.42], tilt: 0.8, wr: 0.155,
    exhausts: [[-0.3, 0.42, -1.3], [0.3, 0.42, -1.3]],
    tyre: { seg: 12, lugs: 9, lugH: 0.05, spokes: 4, hubR: 0.58 },
  },
  truck: {
    R: 0.46, W: 0.36, tx: 0.70, zf: 0.80, zr: -0.80, driverScale: 0.88,
    hip: [0, 0.86, -0.1], wheel: [0, 1.2, 0.34], tilt: 0.8, wr: 0.15,
    exhausts: [[-0.28, 0.62, -1.38], [0.28, 0.62, -1.38]],
    tyre: { seg: 12, rows: 2, lugs: 8, lugH: 0.075, spokes: 6, hubR: 0.55 },
  },
  rocket: {
    R: 0.30, W: 0.26, tx: 0.70, zf: 0.80, zr: -0.80, driverScale: 0.84,
    hip: [0, 0.74, -0.1], wheel: [0, 1.08, 0.3], tilt: 0.7, wr: 0.14,
    exhausts: [[0, 0.6, -1.38]],
    tyre: { seg: 12, lugs: 12, lugH: 0.02, lugW: 0.7, spokes: 3, hubR: 0.76 },
  },
  rover: {
    R: 0.32, W: 0.30, tx: 0.70, zf: 0.95, zr: -0.95, driverScale: 0.86,
    hip: [0, 0.80, -0.15], wheel: [0, 1.14, 0.32], tilt: 0.8, wr: 0.145,
    exhausts: [[-0.25, 0.62, -1.2], [0.25, 0.62, -1.2]],
    mid: true,
    tyre: { seg: 10, lugs: 9, lugH: 0.04, grooves: true, spokes: 6, hubR: 0.62 },
  },
};

/** Wheel styling per body (colours resolved against the kart palette). */
export function wheelStyle(name, c) {
  const L = LAYOUTS[name];
  const tyre = mix(c.accent, 0x15151b, 0.5);
  const base = { R: L.R, W: L.W, tyre, ...L.tyre };
  switch (name) {
    case 'roadster': return { ...base, hub: c.secondary, spoke: c.primary };
    case 'crab': return { ...base, hub: c.secondary, spoke: c.primary };
    case 'truck': return { ...base, hub: c.secondary, spoke: c.primary };
    case 'rocket': return { ...base, hub: c.secondary, spoke: 0xffffff };
    case 'rover': return { ...base, hub: c.secondary, spoke: 0xf1f3f5 };
    default: return { ...base, hub: c.secondary, spoke: c.primary };
  }
}

// ---------------------------------------------------------------------------------------------
function arc(S, c, L, front, rear, thick = 0.035, color) {
  const col = color ?? c.primary;
  for (const s of [1, -1]) {
    if (front) S.B.add(fenderGeo(L.R + 0.05, thick, L.W + 0.04, front[0], front[1]), col, [s * L.tx, L.R, L.zf]);
    if (rear) S.B.add(fenderGeo(L.R + 0.05, thick, L.W + 0.04, rear[0], rear[1]), col, [s * L.tx, L.R, L.zr]);
  }
}

function column(S, L, color = STEEL) {
  const [x, y, z] = L.wheel;
  S.M.tube([x, y - 0.02, z + 0.02], [x, y - 0.3, z + 0.3], 0.03, color, 6);
}

// ===============================================================================================
function buggy(S, c, L) {
  const { B, M, Li } = S;
  const cream = c.secondary, dark = c.accent, seat = shade(cream, 0.5);

  B.rb(0.92, 0.12, 2.0, dark, [0, 0.30, 0.0], null, 0.05);
  S.both(s => B.rb(0.16, 0.30, 1.5, c.primary, [s * 0.5, 0.50, -0.12], null, 0.07, 2));
  B.rb(0.6, 0.12, 0.5, seat, [0, 0.45, -0.22], null, 0.05);
  B.rb(0.6, 0.62, 0.12, seat, [0, 0.82, -0.5], [-0.12, 0, 0], 0.05);
  B.rb(0.62, 0.1, 0.14, mix(seat, 0xffffff, 0.2), [0, 1.14, -0.54], [-0.12, 0, 0], 0.04);     // headrest
  // cowl + hood
  B.rb(0.96, 0.34, 0.5, c.primary, [0, 0.54, 0.5], null, 0.08, 2);
  B.rb(0.82, 0.22, 0.52, c.primary, [0, 0.58, 0.93], [0.15, 0, 0], 0.08, 2);
  B.bx(0.18, 0.02, 0.46, cream, [0, 0.716, 0.5]);
  B.bx(0.18, 0.02, 0.5, cream, [0, 0.694, 0.93], [0.15, 0, 0]);
  // side stripes + number roundels
  S.both(s => {
    B.rb(0.02, 0.07, 1.4, cream, [s * 0.585, 0.52, -0.12], null, 0.008);
    B.cx(0.11, 0.11, 0.015, cream, [s * 0.59, 0.54, 0.2], 14);
    B.cx(0.075, 0.075, 0.02, c.primary, [s * 0.595, 0.54, 0.2], 12);
  });
  arc(S, c, L, [0.1, 1.9], [0.45, 2.85]);

  // front bumper + headlights
  M.tube([-0.5, 0.42, 1.17], [0.5, 0.42, 1.17], 0.04, CHROME, 6);
  S.both(s => {
    M.tube([s * 0.42, 0.42, 1.17], [s * 0.38, 0.5, 0.9], 0.03, CHROME, 5);
    M.sp(0.05, CHROME, [s * 0.5, 0.42, 1.17], null, 6, 4);
    M.cz(0.11, 0.11, 0.05, CHROME, [s * 0.28, 0.62, 1.12], 12);
    Li.sp(0.085, HEADLIGHT, [s * 0.28, 0.62, 1.14], [1, 1, 0.55], 8, 5);
  });

  // engine, intake, exhaust, spoiler
  B.rb(0.7, 0.36, 0.5, dark, [0, 0.60, -0.92], null, 0.06);
  M.rb(0.5, 0.06, 0.34, STEEL, [0, 0.8, -0.92], null, 0.02);
  S.both(s => {
    M.cy(0.085, 0.085, 0.15, CHROME, [s * 0.17, 0.9, -0.88], null, 10);
    M.cy(0.06, 0.06, 0.03, STEEL, [s * 0.17, 0.985, -0.88], null, 8);
    M.tube([s * 0.2, 0.5, -1.1], [s * 0.2, 0.5, -1.3], 0.06, CHROME, 8, false);
    M.cz(0.045, 0.045, 0.02, 0x15151b, [s * 0.2, 0.5, -1.31], 8);
    Li.bx(0.14, 0.07, 0.03, TAIL, [s * 0.3, 0.7, -1.18]);
    // spoiler
    B.rb(0.04, 0.2, 0.3, cream, [s * 0.53, 1.0, -1.1], null, 0.012);
    M.tube([s * 0.38, 0.55, -1.0], [s * 0.38, 0.98, -1.1], 0.025, CHROME, 5);
  });
  B.rb(1.0, 0.04, 0.3, c.primary, [0, 1.02, -1.1], [0.1, 0, 0], 0.015);

  // roll cage
  const tubeR = 0.038;
  const joints = [];
  const T = (a, b) => B.tube(a, b, tubeR, cream, 6);
  S.both(s => {
    const rbs = [s * 0.5, 0.62, -0.6], rt = [s * 0.42, 1.5, -0.5], fb = [s * 0.5, 0.66, 0.12], ft = [s * 0.4, 1.46, 0.1];
    T(rbs, rt); T(fb, ft); T(rt, ft); T([s * 0.5, 0.95, -0.58], [s * 0.5, 0.95, 0.12]);
    T(rt, [s * 0.4, 0.8, -1.0]);
    joints.push(rt, ft, fb, rbs);
  });
  T([-0.42, 1.5, -0.5], [0.42, 1.5, -0.5]); T([-0.4, 1.46, 0.1], [0.4, 1.46, 0.1]);
  T([0.5, 0.65, -0.6], [-0.42, 1.5, -0.5]); T([-0.5, 0.65, -0.6], [0.42, 1.5, -0.5]);
  for (const j of joints.filter((_, i) => i % 4 < 2)) B.sp(0.05, cream, j, null, 5, 3);

  // steering column + dash gauge
  column(S, L);
  M.cy(0.07, 0.07, 0.03, STEEL, [0, 0.71, 0.55], [0.4, 0, 0], 10);
}

// ===============================================================================================
function roadster(S, c, L) {
  const { B, M, Li, Gl } = S;
  const white = c.secondary, navy = c.accent;
  // main slab
  const prof = [
    [-1.15, 0.26], [-1.22, 0.46], [-1.1, 0.62], [-0.75, 0.66], [-0.5, 0.56], [-0.45, 0.50],
    [0.2, 0.50], [0.28, 0.62], [0.7, 0.58], [1.1, 0.45], [1.2, 0.36], [1.12, 0.26], [0.5, 0.23], [-0.6, 0.23],
  ];
  B.add(sideExtrude(prof, 0.98, 0.07, 1), c.primary);
  // cockpit rim
  S.both(s => B.rb(0.07, 0.07, 0.8, shade(c.primary, 0.85), [s * 0.455, 0.54, -0.1], null, 0.03));
  B.rb(0.62, 0.08, 0.5, shade(navy, 1.2), [0, 0.53, -0.2], null, 0.04);
  // tail hump / fairing behind the driver
  B.rb(0.56, 0.34, 0.8, c.primary, [0, 0.8, -0.78], [-0.1, 0, 0], 0.14, 2);
  B.rb(0.4, 0.08, 0.2, shade(navy, 1.4), [0, 0.97, -0.5], [-0.1, 0, 0], 0.03);   // headrest pad
  // shark fin
  B.add(sideExtrude([[-0.45, 0.86], [-0.55, 1.2], [-0.72, 1.22], [-1.12, 0.66], [-0.9, 0.6]], 0.05, 0.015, 0), white, [0, 0, 0]);
  // stripe
  B.rb(0.2, 0.02, 0.45, white, [0, 0.615, 0.49], [0.095, 0, 0], 0.008);
  B.rb(0.2, 0.02, 0.5, white, [0, 0.525, 0.9], [0.32, 0, 0], 0.008);
  B.rb(0.2, 0.02, 0.32, white, [0, 0.675, -1.0], [0.0, 0, 0], 0.008);
  B.rb(0.2, 0.03, 0.56, white, [0, 0.92, -0.72], [-0.1, 0, 0], 0.01);
  // door roundels
  S.both(s => {
    B.cx(0.13, 0.13, 0.014, white, [s * 0.495, 0.42, -0.05], 16);
    B.cx(0.085, 0.085, 0.018, navy, [s * 0.5, 0.42, -0.05], 12);
  });
  arc(S, c, L, [0.05, 2.7], [0.2, 3.0], 0.03);
  // front splitter + rear lip
  B.rb(1.3, 0.04, 0.34, white, [0, 0.2, 1.13], null, 0.015);
  S.both(s => B.rb(0.03, 0.12, 0.34, navy, [s * 0.64, 0.24, 1.13], null, 0.012));
  // windscreen
  Gl.rb(0.86, 0.26, 0.025, GLASS, [0, 0.76, 0.3], [-0.55, 0, 0], 0.01);
  S.both(s => M.tube([s * 0.43, 0.63, 0.22], [s * 0.43, 0.88, 0.37], 0.022, CHROME, 5));
  M.tube([-0.43, 0.88, 0.37], [0.43, 0.88, 0.37], 0.022, CHROME, 5);
  // lights, pipes
  S.both(s => {
    M.sp(0.1, CHROME, [s * 0.33, 0.56, 0.95], [1, 0.7, 1.2], 8, 5);
    Li.sp(0.075, HEADLIGHT, [s * 0.33, 0.59, 1.0], [1, 0.8, 1.2], 8, 6);
    M.tube([s * 0.3, 0.3, -1.1], [s * 0.3, 0.3, -1.27], 0.055, CHROME, 8, false);
    M.cz(0.04, 0.04, 0.02, 0x15151b, [s * 0.3, 0.3, -1.275], 8);
    Li.bx(0.2, 0.06, 0.03, TAIL, [s * 0.34, 0.5, -1.205]);
  });
  column(S, L);
}

// ===============================================================================================
function crab(S, c, L) {
  const { B, M, Li } = S;
  const pink = c.secondary, dark = c.accent;
  // tub + cowl
  B.rb(1.08, 0.24, 1.9, c.primary, [0, 0.41, 0.0], null, 0.1, 2);
  B.rb(1.14, 0.1, 1.9, dark, [0, 0.28, 0.0], null, 0.04);
  B.rb(0.94, 0.32, 0.66, c.primary, [0, 0.57, 0.64], [0.05, 0, 0], 0.1, 2);
  // shell dome behind the driver + rim + spots
  B.dome(1, c.primary, [0, 0.52, -0.8], [0.56, 0.55, 0.46], 12, 5);
  B.add(new THREE.TorusGeometry(1, 0.05, 4, 16), pink, [0, 0.53, -0.8], [PI / 2, 0, 0], [0.56, 0.46, 1]);
  const spots = [[0, 0.95, 0.1], [0.55, 0.78, -0.3], [-0.55, 0.78, -0.3], [0.3, 0.8, -0.7], [-0.3, 0.8, -0.7], [0, 0.65, -0.85]];
  for (const [x, y, z] of spots) {
    const d = new THREE.Vector3(x, y, z).normalize();
    B.sp(0.075, pink, [d.x * 0.57, 0.52 + d.y * 0.56, -0.8 + d.z * 0.47], [1, 0.6, 1], 5, 3);
  }
  // seat pad
  B.rb(0.58, 0.46, 0.1, shade(pink, 0.8), [0, 0.8, -0.3], [-0.1, 0, 0], 0.04);
  // face: mouth + teeth + lamps
  B.rb(0.62, 0.14, 0.05, dark, [0, 0.5, 0.98], null, 0.02);
  for (let i = -2; i <= 2; i++) B.bx(0.07, 0.07, 0.03, 0xffffff, [i * 0.115, 0.5 + (i % 2 ? 0.04 : 0.0) - 0.01, 1.005]);
  S.both(s => {
    M.cz(0.09, 0.09, 0.04, CHROME, [s * 0.4, 0.6, 0.975], 12);
    Li.sp(0.07, HEADLIGHT, [s * 0.4, 0.6, 0.99], [1, 1, 0.5], 8, 6);
    // eye stalks
    B.tube([s * 0.28, 0.66, 0.78], [s * 0.3, 1.0, 0.8], 0.04, pink, 6);
    B.sp(0.135, 0xffffff, [s * 0.3, 1.05, 0.82], null, 9, 7);
    B.sp(0.065, 0x1c1620, [s * 0.3, 1.06, 0.93], null, 7, 5);
    B.sp(0.02, 0xffffff, [s * 0.285, 1.09, 0.985], null, 4, 3);
    // claws
    const shoulder = [s * 0.34, 0.6, 0.7], elbow = [s * 0.38, 0.62, 0.96];
    B.tube(shoulder, elbow, 0.065, c.primary, 6, false);
    B.sp(0.085, c.primary, elbow, null, 7, 5);
    const claw = [[-0.14, 0], [0.14, 0], [0.24, 0.14], [0.22, 0.28], [0.1, 0.42], [0.05, 0.3], [0.0, 0.2], [-0.07, 0.3], [-0.12, 0.4], [-0.2, 0.34], [-0.24, 0.14]];
    B.add(topExtrude(claw, 0.15, 0.025, 0), c.primary, [s * 0.38, 0.62, 0.96], [0, -s * 0.25, 0], 1.0);
    const ty = (x, z) => [s * 0.38 + (x * Math.cos(-s * 0.25) + z * Math.sin(-s * 0.25)), 0.62, 0.96 + (-x * Math.sin(-s * 0.25) + z * Math.cos(-s * 0.25))];
    B.add(new THREE.ConeGeometry(0.04, 0.1, 5), pink, ty(0.1, 0.46), [PI / 2, -s * 0.25, 0]);
    B.add(new THREE.ConeGeometry(0.04, 0.1, 5), pink, ty(-0.15, 0.4), [PI / 2, -s * 0.25, 0]);
    // little legs between the wheels
    for (const z of [-0.18, 0.18]) {
      const a = [s * 0.54, 0.5, z], b = [s * 0.8, 0.62, z], d = [s * 0.92, 0.2, z + (z > 0 ? 0.04 : -0.04)];
      B.tube(a, b, 0.04, c.primary, 6); B.sp(0.05, c.primary, b, null, 5, 3);
      B.tube(b, d, 0.035, c.primary, 6); B.sp(0.04, dark, d, null, 5, 3);
    }
    // exhaust
    M.tube([s * 0.3, 0.42, -1.1], [s * 0.3, 0.42, -1.3], 0.06, CHROME, 8, false);
    M.cz(0.04, 0.04, 0.02, 0x15151b, [s * 0.3, 0.42, -1.305], 8);
    Li.bx(0.12, 0.06, 0.03, TAIL, [s * 0.4, 0.62, -1.24]);
  });
  B.rb(1.0, 0.13, 0.2, dark, [0, 0.33, 1.02], null, 0.05);
  arc(S, c, L, null, [0.7, 2.6], 0.035, shade(c.primary, 0.85));
  column(S, L);
}

// ===============================================================================================
function truck(S, c, L) {
  const { B, M, Li, Gl } = S;
  const tan = c.secondary, wood = c.accent, green = c.primary;
  const seat = shade(tan, 0.55);
  // chassis rails, axles, shocks
  S.both(s => {
    M.rb(0.13, 0.12, 2.4, STEEL, [s * 0.34, 0.62, 0], null, 0.03);
    for (const z of [L.zf, L.zr]) {
      M.tube([s * 0.42, 0.48, z], [s * 0.36, 0.78, z], 0.03, STEEL, 6);
      M.cy(0.065, 0.065, 0.22, mix(tan, 0xff7a1a, 0.4), [s * 0.395, 0.62, z], [0, 0, -s * 0.1], 8);
    }
  });
  for (const z of [L.zf, L.zr]) M.cx(0.055, 0.055, 1.0, STEEL, [0, 0.46, z], 8);
  M.cx(0.1, 0.1, 0.22, STEEL, [0, 0.46, L.zf], 8);
  M.cx(0.1, 0.1, 0.22, STEEL, [0, 0.46, L.zr], 8);
  // cab floor, sides, dash, hood
  B.rb(1.0, 0.14, 1.1, wood, [0, 0.70, -0.02], null, 0.04);
  S.both(s => B.rb(0.12, 0.36, 0.95, green, [s * 0.5, 0.93, -0.1], null, 0.05, 2));
  B.rb(0.9, 0.36, 0.34, green, [0, 0.95, 0.4], null, 0.08, 2);
  B.rb(1.02, 0.32, 0.64, green, [0, 0.92, 0.84], null, 0.1, 2);
  B.rb(0.62, 0.1, 0.1, tan, [0, 1.12, 0.45], [0.2, 0, 0], 0.03);
  B.rb(0.56, 0.12, 0.5, seat, [0, 0.8, -0.1], null, 0.05);
  // tiki mask grille
  B.rb(0.68, 0.46, 0.07, tan, [0, 0.9, 1.15], null, 0.025);
  B.rb(0.58, 0.07, 0.06, wood, [0, 1.07, 1.19], null, 0.02);
  B.rb(0.1, 0.22, 0.06, shade(tan, 0.7), [0, 0.9, 1.19], null, 0.02);
  B.rb(0.34, 0.09, 0.05, wood, [0, 0.74, 1.19], null, 0.02);
  for (const x of [-0.1, 0, 0.1]) B.bx(0.055, 0.055, 0.03, 0xffffff, [x, 0.74, 1.215]);
  S.both(s => {
    B.rb(0.15, 0.12, 0.05, wood, [s * 0.17, 0.97, 1.19], null, 0.02);
    Li.bx(0.06, 0.06, 0.02, 0xffb703, [s * 0.17, 0.97, 1.225]);
    M.cz(0.1, 0.1, 0.05, CHROME, [s * 0.4, 1.0, 1.1], 12);
    Li.sp(0.075, HEADLIGHT, [s * 0.4, 1.0, 1.12], [1, 1, 0.5], 8, 6);
  });
  B.rb(0.96, 0.13, 0.15, wood, [0, 0.66, 1.2], null, 0.04);
  // bed
  B.rb(1.0, 0.1, 0.8, wood, [0, 0.78, -0.88], null, 0.03);
  S.both(s => {
    B.rb(0.1, 0.3, 0.8, green, [s * 0.5, 0.96, -0.88], null, 0.04);
    // torches
    B.tube([s * 0.47, 1.05, -1.26], [s * 0.47, 1.55, -1.26], 0.028, wood, 5);
    Li.add(new THREE.ConeGeometry(0.06, 0.16, 6), 0xff9f1c, [s * 0.47, 1.62, -1.26]);
    Li.add(new THREE.ConeGeometry(0.035, 0.1, 5), 0xffe66d, [s * 0.47, 1.6, -1.26]);
    // roll bar + frame
    B.tube([s * 0.47, 1.1, -0.5], [s * 0.42, 1.72, -0.5], 0.04, tan, 6);
    B.tube([s * 0.42, 1.72, -0.5], [s * 0.4, 1.5, 0.3], 0.035, tan, 6);
    B.tube([s * 0.47, 1.12, 0.36], [s * 0.4, 1.5, 0.3], 0.035, tan, 6);
    B.sp(0.05, tan, [s * 0.42, 1.72, -0.5], null, 6, 4);
    // pipes
    M.tube([s * 0.28, 0.62, -1.15], [s * 0.28, 0.62, -1.36], 0.06, CHROME, 8, false);
    M.cz(0.04, 0.04, 0.02, 0x15151b, [s * 0.28, 0.62, -1.365], 8);
    Li.bx(0.16, 0.07, 0.03, TAIL, [s * 0.34, 0.95, -1.325]);
  });
  B.rb(1.0, 0.34, 0.09, green, [0, 0.95, -1.28], null, 0.04);
  B.rb(1.0, 0.4, 0.09, green, [0, 1.0, -0.48], null, 0.04);
  B.tube([-0.42, 1.72, -0.5], [0.42, 1.72, -0.5], 0.04, tan, 6);
  B.tube([-0.4, 1.5, 0.3], [0.4, 1.5, 0.3], 0.035, tan, 6);
  // surfboard
  const board = [[0, 0.5], [0.1, 0.32], [0.15, 0.0], [0.12, -0.3], [0.0, -0.5], [-0.12, -0.3], [-0.15, 0.0], [-0.1, 0.32]];
  B.add(frontExtrude(board, 0.05, 0.015, 1), tan, [0.12, 1.3, -0.93], [-0.28, 0, 0.0]);
  B.add(frontExtrude([[-0.035, 0.45], [0.035, 0.45], [0.04, -0.4], [-0.04, -0.4]], 0.07, 0.01, 0), green, [0.12, 1.3, -0.93], [-0.28, 0, 0.0]);
  // windscreen
  Gl.rb(0.86, 0.34, 0.025, GLASS, [0, 1.3, 0.34], [-0.28, 0, 0], 0.01);
  column(S, L);
}

// ===============================================================================================
function rocket(S, c, L) {
  const { B, M, Li, Gl } = S;
  const hy = 0.60, pink = c.secondary, dark = c.accent;
  B.add(latheZ([[0.2, -1.0], [0.3, -0.92], [0.35, -0.7], [0.37, -0.3], [0.37, 0.3], [0.34, 0.6], [0.28, 0.85]], 16), c.primary, [0, hy, 0]);
  B.add(latheZ([[0.28, 0.85], [0.22, 1.02], [0.13, 1.18], [0.0, 1.28]], 16), pink, [0, hy, 0]);
  B.add(new THREE.TorusGeometry(0.364, 0.03, 4, 16), pink, [0, hy, -0.55]);
  B.add(new THREE.TorusGeometry(0.376, 0.03, 4, 16), pink, [0, hy, -0.4]);
  B.add(new THREE.TorusGeometry(0.352, 0.03, 4, 16), pink, [0, hy, 0.6]);
  // belly pod
  B.rb(0.5, 0.14, 1.2, dark, [0, 0.27, 0.0], null, 0.06);
  // cockpit collar + canopy
  B.add(lathe([[0.37, -0.04], [0.355, 0.17], [0.28, 0.17], [0.285, -0.04]], 14), dark, [0, 0.86, -0.1]);
  M.tor(0.325, 0.022, CHROME, [0, 1.035, -0.1], [PI / 2, 0, 0], 4, 14);
  Gl.add(new THREE.SphereGeometry(1, 14, 8, 0, PI * 2, 0, PI / 2), GLASS, [0, 1.02, -0.1], null, [0.34, 0.66, 0.52]);
  // V tail
  S.both(s => {
    B.add(sideExtrude([[-0.25, 0], [-0.9, 0.62], [-1.18, 0.6], [-1.1, 0]], 0.05, 0.015, 0), pink, [s * 0.1, hy + 0.2, 0], [0, 0, -s * 0.55]);
    // wings / canards over the wheels
    B.add(topExtrude([[0.25, -0.25], [0.95, -0.78], [0.95, -1.02], [0.25, -1.0]], 0.05, 0.015, 0), pink, [s * 0.0, 0.67, 0], null, [s, 1, 1]);
    B.add(topExtrude([[0.25, 0.55], [0.88, 0.78], [0.88, 0.95], [0.25, 0.95]], 0.05, 0.015, 0), pink, [s * 0.0, 0.67, 0], null, [s, 1, 1]);
    B.rb(0.03, 0.14, 0.24, dark, [s * 0.93, 0.72, -0.9], null, 0.012);
    // axle struts
    for (const z of [L.zf, L.zr]) {
      M.tube([s * 0.26, 0.42, z], [s * 0.58, 0.3, z], 0.045, STEEL, 6);
    }
    Li.sp(0.065, HEADLIGHT, [s * 0.2, 0.62, 1.07], [1, 1, 0.8], 8, 6);
  });
  // nozzle + glow
  M.add(latheZ([[0.34, -1.34], [0.25, -1.1], [0.2, -0.98], [0.15, -1.0], [0.2, -1.14], [0.30, -1.34], [0.34, -1.34]], 14), CHROME, [0, hy, 0]);
  Li.cz(0.19, 0.19, 0.02, 0xffa733, [0, hy, -1.12], 12);
  // dash column
  column(S, L);
  M.cy(0.06, 0.06, 0.03, STEEL, [0, 0.97, 0.43], [0.5, 0, 0], 10);
}

// ===============================================================================================
function rover(S, c, L) {
  const { B, M, Li, Gl } = S;
  const yellow = c.secondary, dark = c.accent, white = c.primary;
  const seat = shade(dark, 1.3);
  // body
  B.rb(0.9, 0.26, 2.0, white, [0, 0.58, 0.0], null, 0.1, 2);
  B.rb(0.8, 0.1, 1.9, dark, [0, 0.42, 0.0], null, 0.04);
  S.both(s => {
    B.rb(0.1, 0.2, 1.1, white, [s * 0.45, 0.8, -0.12], null, 0.04);
    B.rb(0.02, 0.08, 1.7, yellow, [s * 0.46, 0.56, 0.0], null, 0.008);
  });
  B.rb(0.62, 0.1, 0.5, seat, [0, 0.76, -0.15], null, 0.04);
  B.rb(0.62, 0.55, 0.1, seat, [0, 1.0, -0.47], [-0.1, 0, 0], 0.04);
  B.rb(0.8, 0.3, 0.42, white, [0, 0.82, 0.52], null, 0.08, 2);
  B.rb(0.82, 0.22, 0.6, white, [0, 0.64, 1.02], [0.14, 0, 0], 0.08, 2);
  B.rb(0.9, 0.12, 0.12, yellow, [0, 0.5, 1.27], null, 0.04);
  for (let i = -3; i <= 3; i++) B.bx(0.055, 0.13, 0.02, dark, [i * 0.12, 0.5, 1.337], [0, 0, 0.5]);
  // light bar
  B.rb(0.64, 0.07, 0.07, dark, [0, 0.86, 1.04], null, 0.02);
  S.both(s => {
    Li.rb(0.16, 0.07, 0.04, HEADLIGHT, [s * 0.2, 0.86, 1.09], null, 0.02);
    M.cz(0.045, 0.045, 0.22, STEEL, [s * 0.2, 0.76, 1.0], 6);
  });
  // equipment box, solar panel, dish
  B.rb(0.8, 0.4, 0.55, white, [0, 0.95, -0.85], null, 0.07, 2);
  B.rb(0.82, 0.04, 0.57, yellow, [0, 1.16, -0.85], null, 0.015);
  Li.bx(0.08, 0.05, 0.02, 0x7dffd9, [-0.25, 0.97, -0.575]);
  Li.bx(0.08, 0.05, 0.02, 0xffd60a, [0.0, 0.97, -0.575]);
  Li.bx(0.08, 0.05, 0.02, 0xff4d6d, [0.25, 0.97, -0.575]);
  // solar panel (blue with grid)
  B.rb(0.86, 0.035, 0.46, 0x1d3557, [0, 1.28, -0.9], [0.2, 0, 0], 0.012);
  for (let i = -1; i <= 1; i++) B.bx(0.012, 0.014, 0.46, 0x8ecae6, [i * 0.21, 1.3, -0.9], [0.2, 0, 0]);
  B.bx(0.86, 0.014, 0.012, 0x8ecae6, [0, 1.3, -0.9], [0.2, 0, 0]);
  M.tube([0.3, 1.17, -0.9], [0.3, 1.5, -0.74], 0.025, STEEL, 5);
  const dp = [[0.0, 0.0], [0.07, 0.008], [0.14, 0.032], [0.21, 0.072], [0.28, 0.128], [0.28, 0.152], [0.21, 0.096], [0.14, 0.056], [0.07, 0.032], [0.0, 0.026]];
  M.add(lathe(dp, 14), 0xf1f3f5, [0.3, 1.5, -0.74], [0.7, 0, 0.0]);
  M.tube([0.3, 1.52, -0.74], [0.3, 1.68, -0.64], 0.012, STEEL, 4);
  M.sp(0.025, 0xff4d6d, [0.3, 1.69, -0.64], null, 5, 4);
  M.tube([-0.33, 1.15, -0.95], [-0.33, 1.8, -0.95], 0.012, STEEL, 4);
  M.sp(0.03, yellow, [-0.33, 1.8, -0.95], null, 5, 4);
  // suspension: rocker-bogie rails + legs
  S.both(s => {
    M.tube([s * 0.5, 0.5, L.zf], [s * 0.5, 0.5, L.zr], 0.04, STEEL, 6);
    for (const z of [L.zf, 0, L.zr]) {
      M.tube([s * 0.5, 0.5, z], [s * 0.57, L.R, z], 0.045, STEEL, 6);
      M.cx(0.07, 0.07, 0.1, dark, [s * 0.57, L.R, z], 8);
    }
    // thrusters
    M.cz(0.1, 0.07, 0.2, STEEL, [s * 0.25, 0.62, -1.08], 8);
    Li.cz(0.06, 0.06, 0.02, 0xffa733, [s * 0.25, 0.62, -1.18], 8);
  });
  // cage + windscreen
  const T = (a, b) => B.tube(a, b, 0.036, yellow, 6);
  S.both(s => {
    const rt = [s * 0.4, 1.55, -0.5], wt = [s * 0.4, 1.4, 0.3];
    T([s * 0.46, 0.9, -0.5], rt); T([s * 0.46, 0.96, 0.4], wt); T(rt, wt);
    B.sp(0.048, yellow, rt, null, 6, 4); B.sp(0.048, yellow, wt, null, 6, 4);
  });
  T([-0.4, 1.55, -0.5], [0.4, 1.55, -0.5]); T([-0.4, 1.4, 0.3], [0.4, 1.4, 0.3]);
  Gl.rb(0.8, 0.46, 0.02, GLASS, [0, 1.18, 0.38], [-0.4, 0, 0], 0.008);
  column(S, L);
}

export const BUILDERS = { buggy, roadster, crab, truck, rocket, rover };
