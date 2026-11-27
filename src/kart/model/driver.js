// Procedural seated driver figures. Origin = hip (seat point), forward = +Z, built at unit scale.
// Returns two vertex-coloured geometries: `torso` (body, arms, legs, shoulder props) and `head`
// (head + face + headgear, centred on the head so it can yaw). Characters are original.
import * as THREE from 'three';
import { Parts, shade, lighten, mix, latheZ } from './util.js';

export const HEAD_Y = 0.68;   // head centre above the hip
const HR = 0.21;              // head radius
const SHOULDER = [0.26, 0.39, 0];

const INK = 0x1c1620;
const WHITE = 0xffffff;
const GOLD = 0xe9c46a;

/** z of the head surface at (x, y) in head space (slightly squashed sphere). */
function hz(x, y, r = HR) { return Math.sqrt(Math.max(r * r - x * x - y * y, 0.0004)); }

function face(H, { skin, eye = INK, smile = 0x8a2b3a, cheeks = true, nose = true, r = HR }) {
  for (const s of [1, -1]) {
    const x = s * 0.075, y = 0.025;
    H.sp(0.034, eye, [x, y, hz(x, y, r) - 0.006], [1, 1.35, 0.55], 6, 4);
    H.sp(0.011, WHITE, [x + s * 0.008, y + 0.014, hz(x, y, r) + 0.006], [1, 1, 0.5], 4, 3);
    if (cheeks) H.sp(0.036, mix(skin, 0xff6b81, 0.4), [s * 0.125, -0.045, hz(s * 0.125, -0.045, r) - 0.012], [1, 0.8, 0.45], 5, 3);
  }
  if (nose) H.sp(0.032, shade(skin, 0.86), [0, -0.018, hz(0, -0.018, r) + 0.004], [1, 0.9, 0.9], 5, 3);
  H.tor(0.05, 0.0105, smile, [0, -0.04, hz(0, -0.075, r) - 0.004], [0, 0, Math.PI], 3, 6, Math.PI);
}

function tinyHead(H, skin, r = HR) {
  H.sp(r, skin, [0, 0, 0], [1, 0.97, 1], 10, 7);
  // ears
  for (const s of [1, -1]) H.sp(0.05, skin, [s * (r - 0.01), -0.005, -0.005], [0.55, 1, 0.8], 5, 3);
}

// ---- headgear ---------------------------------------------------------------------------------
const HATS = {
  cap(H, T, look) {
    const hair = 0x2a1a12;
    H.sp(0.15, hair, [0, 0.09, -0.2], [1, 1, 0.9], 8, 6);
    for (const s of [1, -1]) H.sp(0.1, hair, [s * 0.17, 0.04, -0.14], null, 7, 5);
    H.dome(0.236, look.helmet, [0, 0.065, -0.005], [1, 0.9, 1.02], 12, 5);
    H.rb(0.3, 0.032, 0.21, look.helmet, [0, 0.09, 0.24], [0.2, 0, 0], 0.03);
    H.rb(0.22, 0.034, 0.12, shade(look.helmet, 0.6), [0, 0.088, 0.225], [0.2, 0, 0], 0.015);
    H.sp(0.03, look.outfit, [0, 0.265, 0], null, 6, 4);
    H.tor(0.236, 0.015, look.outfit, [0, 0.12, 0], [Math.PI / 2, 0, 0], 3, 14, Math.PI * 2, [1, 1, 1]);
  },
  captain(H, T, look) {
    const white = 0xf5f5f0;
    H.cy(0.262, 0.222, 0.13, look.helmet, [0, 0.215, 0], null, 12);
    H.cy(0.224, 0.224, 0.045, 0x14213d, [0, 0.14, 0], null, 12);
    H.rb(0.32, 0.03, 0.18, 0x14213d, [0, 0.125, 0.22], [0.22, 0, 0], 0.03);
    H.sp(0.04, GOLD, [0, 0.215, 0.235], [1, 1, 0.5], 6, 4);
    H.sp(0.09, white, [0, -0.15, 0.1], [1.3, 0.95, 0.85], 8, 5);
    for (const s of [1, -1]) {
      H.sp(0.07, white, [s * 0.1, -0.1, 0.1], [1, 1, 0.8], 6, 4);
      H.sp(0.05, white, [s * 0.04, -0.05, hz(0.04, -0.05) + 0.005], [1.4, 0.7, 0.9], 6, 4);
      H.sp(0.045, white, [s * 0.078, 0.08, hz(0.078, 0.08) - 0.004], [1.5, 0.55, 0.7], 6, 4);
      H.sp(0.06, white, [s * 0.2, 0.04, -0.03], [0.7, 1, 1], 6, 4);
    }
    // gold buttons + epaulettes
    T.sp(0.028, GOLD, [-0.07, 0.35, 0.145], null, 6, 4);
    T.sp(0.028, GOLD, [0.07, 0.35, 0.145], null, 6, 4);
    T.sp(0.028, GOLD, [-0.07, 0.22, 0.152], null, 6, 4);
    T.sp(0.028, GOLD, [0.07, 0.22, 0.152], null, 6, 4);
    for (const s of [1, -1]) T.rb(0.14, 0.03, 0.12, GOLD, [s * 0.26, 0.47, 0], [0, 0, -s * 0.2], 0.012);
  },
  visor(H, T, look) {
    const hair = 0x3a2416;
    // messy hair
    H.sp(0.205, hair, [0, 0.07, -0.03], [1, 0.8, 1.02], 10, 5);
    const spikes = [[0, 0.2, 0.0, 0, 0], [0.1, 0.18, -0.04, 0.0, -0.4], [-0.1, 0.18, -0.04, 0.0, 0.4], [0.05, 0.17, -0.12, -0.5, -0.2], [-0.06, 0.17, -0.12, -0.5, 0.25], [0.16, 0.1, -0.08, -0.2, -0.9], [-0.16, 0.1, -0.08, -0.2, 0.9]];
    for (const [x, y, z, rx, rz] of spikes) H.add(new THREE.ConeGeometry(0.055, 0.16, 5), hair, [x, y + 0.04, z], [rx, 0, rz]);
    H.tor(0.205, 0.03, look.helmet, [0, 0.105, -0.005], [Math.PI / 2, 0, 0], 4, 14);
    H.rb(0.36, 0.028, 0.24, look.helmet, [0, 0.115, 0.255], [0.14, 0, 0], 0.03);
    H.rb(0.3, 0.03, 0.18, lighten(look.helmet, 0.35), [0, 0.1, 0.25], [0.14, 0, 0], 0.012);
    // zinc on the nose
    H.bx(0.07, 0.022, 0.01, WHITE, [0, -0.005, hz(0, -0.005) + 0.03], [0, 0, 0.0]);
    // board-short drawstring + shell necklace
    T.tor(0.15, 0.012, WHITE, [0, 0.5, 0.0], [Math.PI / 2, 0, 0], 3, 10);
    T.sp(0.03, GOLD, [0, 0.4, 0.148], [1, 1, 0.6], 6, 4);
  },
  diving(H, T, look) {
    const brass = mix(look.helmet, 0xe0a22e, 0.7);
    const R = 0.315, theta = 0.56;
    const shell = new THREE.SphereGeometry(R, 12, 9, 0, Math.PI * 2, theta, Math.PI - theta);
    shell.rotateX(Math.PI / 2);   // pole -> +Z : circular opening facing forward
    H.add(shell, brass, [0, 0.01, 0]);
    const zr = R * Math.cos(theta), rr = R * Math.sin(theta);
    H.tor(rr, 0.034, 0xffe6a3, [0, 0.01, zr], null, 4, 12);
    for (let i = 0; i < 6; i++) {
      const a = (i / 6) * Math.PI * 2 + 0.3;
      H.sp(0.02, lighten(brass, 0.45), [Math.cos(a) * (rr + 0.01), 0.01 + Math.sin(a) * (rr + 0.01), zr + 0.02], null, 4, 3);
    }
    H.sp(0.05, lighten(brass, 0.25), [0, R + 0.01, 0], [1, 0.8, 1], 6, 4);
    for (const s of [1, -1]) {
      H.cx(0.06, 0.06, 0.03, 0x24465c, [s * (R + 0.002), 0.03, 0.02], 8);
      H.tor(0.062, 0.012, lighten(brass, 0.25), [s * (R + 0.006), 0.03, 0.02], [0, Math.PI / 2, 0], 3, 8);
    }
    // collar + air hose
    T.cy(0.27, 0.3, 0.1, shade(brass, 0.85), [0, 0.5, 0], null, 12);
    T.tor(0.28, 0.028, 0xffe6a3, [0, 0.55, 0], [Math.PI / 2, 0, 0], 3, 12);
    T.tube([0.12, 0.55, -0.1], [0.2, 0.75, -0.42], 0.035, shade(brass, 0.7), 6);
    T.rb(0.12, 0.34, 0.012, shade(look.outfit, 0.5), [0.1, 0.27, 0.152], [0, 0, 0.5], 0.005);
    T.rb(0.12, 0.34, 0.012, shade(look.outfit, 0.5), [-0.1, 0.27, 0.152], [0, 0, -0.5], 0.005);
  },
  bun(H, T, look) {
    const hair = 0xdfe3ea;
    H.sp(0.228, hair, [0, 0.03, -0.055], [1, 1, 1], 12, 8);
    H.sp(0.1, hair, [0, 0.27, -0.07], null, 8, 6);
    H.tor(0.055, 0.02, hair, [0, 0.27, -0.07], [Math.PI / 2, 0, 0], 3, 8);
    H.tor(0.215, 0.028, look.helmet, [0, 0.105, -0.02], [Math.PI / 2 - 0.12, 0, 0], 4, 14);
    H.sp(0.05, look.helmet, [0.14, 0.17, 0.1], [1, 0.8, 1], 6, 4);
    // round spectacles
    for (const s of [1, -1]) H.tor(0.05, 0.009, 0x5a3e2b, [s * 0.078, 0.03, hz(s * 0.078, 0.03) + 0.012], null, 3, 10);
    H.tube([-0.03, 0.04, hz(0, 0.04) + 0.014], [0.03, 0.04, hz(0, 0.04) + 0.014], 0.008, 0x5a3e2b, 4);
    // pearl necklace + cardigan buttons
    T.tor(0.13, 0.016, WHITE, [0, 0.46, 0.015], [Math.PI / 2 - 0.35, 0, 0], 3, 12);
    T.sp(0.022, WHITE, [0, 0.27, 0.15], null, 5, 3);
    T.sp(0.022, WHITE, [0, 0.17, 0.15], null, 5, 3);
  },
  fullface(H, T, look) {
    // closed racing helmet; a friendly face is printed on the visor
    const shell = look.helmet;
    H.sp(0.268, shell, [0, 0.015, -0.01], [1, 1, 1.03], 14, 10);
    H.sp(0.15, shell, [0, -0.1, 0.1], [1.25, 0.8, 1.1], 8, 5);
    const visor = new THREE.SphereGeometry(0.275, 12, 6, Math.PI / 2 - 0.95, 1.9, 1.05, 0.78);
    H.add(visor, 0x15171f, [0, 0.015, -0.01], null, [1, 1, 1.03]);
    const vz = (x, y) => Math.sqrt(Math.max(0.275 * 0.275 - x * x - (y - 0.015) * (y - 0.015), 0.001)) * 1.03 - 0.01;
    for (const s of [1, -1]) H.sp(0.032, 0xcaf0ff, [s * 0.085, 0.03, vz(s * 0.085, 0.03) + 0.002], [1, 1.2, 0.5], 6, 4);
    H.tor(0.055, 0.011, 0xcaf0ff, [0, -0.025, vz(0, -0.08) + 0.002], [0, 0, Math.PI], 3, 8, Math.PI);
    // racing stripe, ear pods, chin vents
    H.add(new THREE.TorusGeometry(0.272, 0.02, 4, 14, Math.PI), WHITE, [0, 0.015, -0.01], [0, Math.PI / 2, 0]);
    for (const s of [1, -1]) {
      H.cx(0.07, 0.07, 0.04, shade(shell, 0.55), [s * 0.268, 0, -0.01], 8);
      H.bx(0.025, 0.012, 0.012, INK, [s * 0.04, -0.17, 0.235]);
    }
    H.bx(0.1, 0.014, 0.012, INK, [0, -0.2, 0.225]);
    H.rb(0.1, 0.05, 0.13, shade(shell, 0.7), [0, 0.28, -0.12], [-0.3, 0, 0], 0.02);   // rear spoiler lip
    // race-suit stripes
    T.bx(0.07, 0.4, 0.012, WHITE, [-0.13, 0.27, 0.152]);
    T.bx(0.07, 0.4, 0.012, WHITE, [0.13, 0.27, 0.152]);
    T.cy(0.07, 0.085, 0.09, shade(shell, 0.75), [0, 0.5, 0], null, 8);
  },
  bandana(H, T, look) {
    const hair = 0x1d1210;
    H.sp(0.13, hair, [0, 0.0, -0.17], [1.2, 1.1, 1], 8, 6);
    for (const s of [1, -1]) H.sp(0.1, hair, [s * 0.17, -0.02, -0.07], [0.8, 1.1, 1], 7, 5);
    H.sp(0.07, hair, [0.0, -0.06, -0.29], null, 6, 4);
    H.sp(0.06, hair, [0.0, -0.14, -0.33], null, 6, 4);
    H.dome(0.234, look.helmet, [0, 0.055, -0.01], [1, 0.95, 1.03], 12, 5, [-0.12, 0, 0]);
    H.tor(0.222, 0.018, shade(look.helmet, 0.8), [0, 0.1, -0.03], [Math.PI / 2 - 0.2, 0, 0], 3, 14);
    for (let i = 0; i < 5; i++) {
      const a = i * 1.25 + 0.5;
      H.sp(0.016, 0xc1121f, [Math.cos(a) * 0.1, 0.2 + 0.03 * (i % 2), Math.sin(a) * 0.1 - 0.02], null, 4, 3);
    }
    H.sp(0.05, look.helmet, [0, 0.07, -0.24], null, 6, 4);
    for (const s of [1, -1]) H.rb(0.05, 0.16, 0.018, look.helmet, [s * 0.04, -0.02, -0.27], [0.25, 0, s * 0.35], 0.008);
    H.tor(0.04, 0.009, GOLD, [0.205, -0.07, 0.0], [0, Math.PI / 2, 0], 3, 8);
    // parrot on the left shoulder
    const px = 0.3, py = 0.5, pz = -0.01;
    T.sp(0.075, 0xe63946, [px, py + 0.04, pz], [0.9, 1.25, 0.9], 8, 6);
    T.sp(0.055, 0xe63946, [px, py + 0.13, pz + 0.025], null, 8, 6);
    T.add(new THREE.ConeGeometry(0.026, 0.07, 5), 0xffb703, [px, py + 0.125, pz + 0.085], [Math.PI / 2, 0, 0]);
    T.sp(0.014, WHITE, [px + 0.03, py + 0.15, pz + 0.05], null, 4, 3);
    T.sp(0.007, INK, [px + 0.037, py + 0.15, pz + 0.056], null, 3, 2);
    T.sp(0.06, 0x219ebc, [px + 0.062, py + 0.04, pz - 0.005], [0.35, 1.2, 0.8], 6, 4);
    for (const [dx, col] of [[-0.02, 0x219ebc], [0, 0xffb703], [0.02, 0x2a9d8f]]) {
      T.rb(0.022, 0.018, 0.17, col, [px + dx, py - 0.04, pz - 0.14], [-0.4, 0, 0], 0.008);
    }
    // gold belt buckle + sash
    T.sp(0.04, GOLD, [0, 0.1, 0.155], [1, 0.8, 0.5], 6, 4);
  },
  antenna(H, T, look) { /* robot: handled in buildDriver */ },
};

function robotHead(H, T, look) {
  const metal = look.skin;
  H.rb(0.4, 0.34, 0.36, metal, [0, 0, 0], null, 0.07, 2);
  H.rb(0.34, 0.14, 0.05, 0x1b2430, [0, 0.035, 0.172], null, 0.03);
  for (const s of [1, -1]) {
    H.rb(0.075, 0.075, 0.03, 0x7dffd9, [s * 0.082, 0.037, 0.2], null, 0.015);
    H.cx(0.065, 0.065, 0.05, shade(metal, 0.7), [s * 0.215, 0, 0], 8);
    H.cx(0.03, 0.03, 0.06, 0xffd60a, [s * 0.235, 0, 0], 6);
  }
  for (let i = -1; i <= 1; i++) H.rb(0.03, 0.045, 0.02, 0x1b2430, [i * 0.055, -0.095, 0.178], null, 0.008);
  H.rb(0.2, 0.03, 0.2, shade(metal, 0.8), [0, 0.18, 0], null, 0.01);
  H.tube([0, 0.19, 0], [0.025, 0.36, -0.01], 0.014, shade(metal, 0.6), 5);
  H.sp(0.05, 0xff4d6d, [0.025, 0.38, -0.01], null, 7, 5);
  H.cy(0.08, 0.09, 0.07, shade(metal, 0.55), [0, -0.19, 0], null, 8);
  // torso extras: chest panel
  T.rb(0.26, 0.2, 0.025, 0x1b2430, [0, 0.3, 0.152], null, 0.02);
  T.sp(0.03, 0x7dffd9, [-0.07, 0.34, 0.168], [1, 1, 0.5], 6, 4);
  T.sp(0.03, 0xffd60a, [0, 0.34, 0.168], [1, 1, 0.5], 6, 4);
  T.sp(0.03, 0xff4d6d, [0.07, 0.34, 0.168], [1, 1, 0.5], 6, 4);
  T.bx(0.2, 0.025, 0.012, 0x7dffd9, [0, 0.25, 0.168]);
}

/** hands: { l: [x,y,z], r: [x,y,z] } hand centres in driver-local (hip) space. */
export function buildDriverGeometry(look0, hands) {
  // the diver's suit is a darker canvas so the brass helmet reads on its own
  const look = look0.hat === 'diving' ? { ...look0, outfit: shade(look0.outfit, 0.45) } : look0;
  const T = new Parts();
  const H = new Parts();
  const robot = look.hat === 'antenna';
  const pants = robot ? shade(look.skin, 0.65) : shade(look.outfit, look.hat === 'visor' ? 1.0 : 0.62);
  const sleeve = look.hat === 'visor' ? look.outfit : look.outfit;
  const forearm = robot ? shade(look.skin, 0.9) : (look.hat === 'fullface' || look.hat === 'diving' ? look.outfit : look.skin);
  const shoe = look.hat === 'cap' ? 0xf5f5f0 : 0x2f2a28;

  // body
  T.bx(0.42, 0.16, 0.3, pants, [0, 0.03, 0]);
  T.rb(0.44, 0.44, 0.3, look.outfit, [0, 0.27, 0], null, 0.1, 2);
  T.bx(0.455, 0.06, 0.315, robot ? 0x1b2430 : look.helmet, [0, 0.1, 0]);
  if (!robot) T.cy(0.07, 0.08, 0.1, look.skin, [0, 0.5, 0], null, 6);
  else T.cy(0.07, 0.08, 0.1, shade(look.skin, 0.55), [0, 0.5, 0], null, 6);

  for (const s of [1, -1]) {
    const sh = [s * SHOULDER[0], SHOULDER[1], 0];
    const hand = s > 0 ? hands.l : hands.r;
    const elbow = [(sh[0] + hand[0]) / 2 + s * 0.09, (sh[1] + hand[1]) / 2 - 0.12, (sh[2] + hand[2]) / 2 - 0.03];
    T.sp(0.085, sleeve, sh, null, 6, 4);
    T.tube(sh, elbow, 0.068, sleeve, 6, true);
    T.sp(0.064, robot ? shade(look.skin, 0.7) : sleeve, elbow, null, 5, 3);
    T.tube(elbow, hand, 0.058, forearm, 6, true);
    // legs
    const hip = [s * 0.11, 0.03, 0.0], knee = [s * 0.11, 0.05, 0.31], ankle = [s * 0.11, -0.09, 0.38];
    T.tube(hip, knee, 0.078, pants, 6, true);
    T.sp(0.078, pants, knee, null, 5, 3);
    T.tube(knee, ankle, 0.07, pants, 6, true);
    T.sp(1, shoe, [s * 0.11, -0.13, 0.44], [0.075, 0.05, 0.115], 6, 4);
  }

  if (robot) robotHead(H, T, look);
  else {
    if (look.hat !== 'fullface') { tinyHead(H, look.skin); face(H, { skin: look.skin, smile: look.hat === 'bun' ? 0xb23a48 : 0x8a2b3a }); }
    (HATS[look.hat] || HATS.cap)(H, T, look);
  }

  return { torso: T.build(), head: H.build() };
}
