// Procedural kart + driver models for Driftwood GP (all original, no assets).
//
// buildKartModel(kartDef, driverDef) -> {
//   group:    THREE.Group   root. Origin on the ground, centred between the wheels. Forward = +Z, up = +Y.
//                           Roughly 1.6 wide (x), 2.4 long (z), 1.3 tall incl. driver. Caller positions/rotates it.
//   body:     THREE.Object3D chassis + driver; caller may tilt/offset it for lean, squash and bounce.
//   wheels:   { fl, fr, rl, rr }  each an Object3D whose rotation.x spins the wheel.
//   steer:    { fl, fr }          parents of the front wheels; rotation.y steers.
//   driver:   THREE.Object3D      driver figure (caller may animate head/arms).
//   exhausts: THREE.Object3D[]    empty objects at exhaust tips (particle emit points, facing -Z).
//   wheelRadius: number
//   dispose(): void
// }
//
// Optional extras (callers need none of them):
//   head:          THREE.Object3D  the driver's head pivot (yaw it to look around)
//   steeringWheel: THREE.Object3D  the visible steering wheel (rotation.z turns it)
//   extraWheels:   THREE.Mesh[]    decorative wheels (rover middle axle); they auto-follow the rear wheel spin
//   animate(dt, { steer, speed }): eases head yaw + steering wheel towards `steer` (-1..1, +1 = left,
//                  the same sign as steer.fl.rotation.y). Cosmetic only.
//   info:          { body, triangles, drawCalls }
//
// Shared geometries/materials are ref-counted in src/kart/model/util.js, so dispose() on one kart never
// frees something another kart still uses. Everything is vertex-coloured and merged per material.
import * as THREE from 'three';
import { acquire, release, Parts, PartSet, hex, triCount } from './model/util.js';
import { LAYOUTS, BUILDERS, wheelStyle } from './model/bodies.js';
import { buildWheelGeometry } from './model/wheels.js';
import { buildDriverGeometry, HEAD_Y } from './model/driver.js';

const DEFAULT_STYLE = { body: 'buggy', primary: 0xff7a1a, secondary: 0xffe08a, accent: 0x2b2b33 };
const DEFAULT_LOOK = { skin: 0xf1c27d, outfit: 0x3366cc, helmet: 0xffffff, hat: 'cap' };

// ---- shared materials (one bundle, ref-counted) -------------------------------------------------
function makeEnvTexture() {
  // Tiny procedural sky/sand gradient so chrome has something to reflect (no scene environment needed).
  const W = 64, H = 32;
  const data = new Uint8Array(W * H * 4);
  for (let j = 0; j < H; j++) {
    const v = j / (H - 1);                       // 0 = down, 1 = up
    for (let i = 0; i < W; i++) {
      const u = i / W;
      let r, g, b;
      if (v > 0.5) { const t = (v - 0.5) * 2; r = 0.86 - 0.5 * t; g = 0.93 - 0.3 * t; b = 1.0 - 0.1 * t; }
      else { const t = (0.5 - v) * 2; r = 0.9 - 0.35 * t; g = 0.8 - 0.4 * t; b = 0.6 - 0.35 * t; }
      const du = Math.min(Math.abs(u - 0.3), 1 - Math.abs(u - 0.3)), dv = v - 0.78;
      const sun = Math.exp(-(du * du * 90 + dv * dv * 60));
      r += sun; g += sun * 0.95; b += sun * 0.8;
      const k = (j * W + i) * 4;
      data[k] = Math.min(255, r * 255); data[k + 1] = Math.min(255, g * 255); data[k + 2] = Math.min(255, b * 255); data[k + 3] = 255;
    }
  }
  const tex = new THREE.DataTexture(data, W, H, THREE.RGBAFormat);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.mapping = THREE.EquirectangularReflectionMapping;
  tex.magFilter = THREE.LinearFilter; tex.minFilter = THREE.LinearFilter;
  tex.wrapS = THREE.RepeatWrapping;
  tex.needsUpdate = true;
  return tex;
}

function makeMaterials() {
  const envTex = makeEnvTexture();
  return {
    body: new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.5, metalness: 0.05 }),
    soft: new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.75, metalness: 0 }),
    rubber: new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.9, metalness: 0 }),
    metal: new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.28, metalness: 0.85, envMap: envTex, envMapIntensity: 1.0 }),
    lights: new THREE.MeshBasicMaterial({ vertexColors: true }),
    glass: new THREE.MeshStandardMaterial({ vertexColors: true, roughness: 0.05, metalness: 0, transparent: true, opacity: 0.3, depthWrite: false }),
    envTex,
  };
}

// ---- helpers --------------------------------------------------------------------------------------
const HAND_ANGLE = 0.62;   // rad above horizontal on the wheel rim (the "10 and 2" grip)

function handTargets(L) {
  const k = L.driverScale;
  const eul = new THREE.Euler(L.tilt, 0, 0);
  const wp = new THREE.Vector3(...L.wheel), hip = new THREE.Vector3(...L.hip);
  const one = (s) => new THREE.Vector3(s * L.wr * Math.cos(HAND_ANGLE), L.wr * Math.sin(HAND_ANGLE), 0)
    .applyEuler(eul).add(wp).sub(hip).divideScalar(k).toArray();
  return { l: one(1), r: one(-1) };
}

function buildSteeringWheelGeometry(L, skin, color) {
  const P = new Parts();
  const R = L.wr;
  P.tor(R, 0.024, color, null, null, 5, 14);
  P.cy(0.035, 0.035, 0.05, color, [0, 0, 0], [PI2, 0, 0], 8);
  for (let i = 0; i < 3; i++) {
    const a = (i / 3) * Math.PI * 2 + Math.PI / 2;
    P.bx(0.026, R, 0.02, color, [Math.cos(a) * R * 0.5, Math.sin(a) * R * 0.5, 0], [0, 0, a - Math.PI / 2]);
  }
  for (const s of [1, -1]) P.sp(0.056, skin, [s * R * Math.cos(HAND_ANGLE), R * Math.sin(HAND_ANGLE), 0], null, 7, 5);
  return P.build();
}
const PI2 = Math.PI / 2;

// ---------------------------------------------------------------------------------------------------
export function buildKartModel(kartDef, driverDef) {
  const st = { ...DEFAULT_STYLE, ...(kartDef?.style || {}) };
  const name = LAYOUTS[st.body] ? st.body : 'buggy';
  const L = LAYOUTS[name];
  const look = { ...DEFAULT_LOOK, ...(driverDef?.look || {}) };
  const c = {
    primary: new THREE.Color(st.primary), secondary: new THREE.Color(st.secondary), accent: new THREE.Color(st.accent),
  };

  const held = [];
  const get = (key, factory) => { held.push(key); return acquire(key, factory); };
  const mats = get('mats', makeMaterials);

  // geometries (cached by body + colours)
  const geo = get(`kb:${name}:${hex(c.primary)}${hex(c.secondary)}${hex(c.accent)}`, () => {
    const S = new PartSet();
    BUILDERS[name](S, c, L);
    return S.build();
  });
  const ws = wheelStyle(name, c);
  const wkey = `${name}:${hex(ws.tyre)}${hex(ws.hub)}${hex(ws.spoke)}`;
  const wgeo = { 1: get(`kw:${wkey}:l`, () => buildWheelGeometry(ws, 1)), '-1': get(`kw:${wkey}:r`, () => buildWheelGeometry(ws, -1)) };
  const hands = handTargets(L);
  const drv = get(`kd:${name}:${hex(look.skin)}${hex(look.outfit)}${hex(look.helmet)}:${look.hat}`, () => buildDriverGeometry(look, hands));
  const swGeo = get(`ks:${name}:${hex(look.skin)}${hex(c.accent)}`, () => buildSteeringWheelGeometry(L, new THREE.Color(look.skin), new THREE.Color(0x2b2b33)));

  const mk = (g, m, shadow = true) => { const o = new THREE.Mesh(g, m); o.castShadow = shadow; return o; };

  const group = new THREE.Group();
  const body = new THREE.Group();
  group.add(body);
  if (geo.body) body.add(mk(geo.body, mats.body));
  if (geo.metal) body.add(mk(geo.metal, mats.metal));
  if (geo.lights) body.add(mk(geo.lights, mats.lights, false));
  if (geo.glass) { const g = mk(geo.glass, mats.glass, false); g.renderOrder = 2; body.add(g); }

  // steering wheel
  const wheelRig = new THREE.Group();
  wheelRig.position.set(...L.wheel);
  wheelRig.rotation.x = L.tilt;
  const steeringWheel = mk(swGeo, mats.soft);
  wheelRig.add(steeringWheel);
  body.add(wheelRig);

  // driver
  const driver = new THREE.Group();
  driver.position.set(...L.hip);
  driver.scale.setScalar(L.driverScale);
  driver.add(mk(drv.torso, mats.soft));
  const head = new THREE.Group();
  head.position.set(0, HEAD_Y, 0);
  head.add(mk(drv.head, mats.soft));
  driver.add(head);
  body.add(driver);

  // exhausts
  const exhausts = L.exhausts.map(p => { const o = new THREE.Object3D(); o.position.set(...p); body.add(o); return o; });

  // wheels
  const { R, tx, zf, zr } = L;
  const wheel = (x, z) => { const m = mk(x > 0 ? wgeo[1] : wgeo['-1'], mats.rubber); m.position.set(x, R, z); return m; };
  const front = (x) => { const pivot = new THREE.Group(); pivot.position.set(x, R, zf); const m = mk(x > 0 ? wgeo[1] : wgeo['-1'], mats.rubber); pivot.add(m); group.add(pivot); return { pivot, m }; };
  const fl = front(tx), fr = front(-tx);
  const rl = wheel(tx, zr), rr = wheel(-tx, zr);
  group.add(rl, rr);

  const extraWheels = [];
  if (L.mid) {
    for (const s of [1, -1]) {
      const m = wheel(s * tx, 0);
      const src = s > 0 ? rl : rr;
      const sync = () => {
        if (m.rotation.x !== src.rotation.x) {
          m.rotation.x = src.rotation.x; m.updateMatrix();
          m.matrixWorld.multiplyMatrices(group.matrixWorld, m.matrix);
        }
      };
      m.onBeforeRender = sync; m.onBeforeShadow = sync;
      group.add(m); extraWheels.push(m);
    }
  }

  // info
  let triangles = 0, drawCalls = 0;
  group.traverse(o => { if (o.isMesh) { drawCalls++; triangles += triCount(o.geometry); } });

  let headYaw = 0, wheelTurn = 0;
  const animate = (dt, { steer = 0 } = {}) => {
    const k = 1 - Math.exp(-Math.min(dt, 0.1) * 10);
    headYaw += (steer * 0.5 - headYaw) * k;
    wheelTurn += (-steer * 1.6 - wheelTurn) * k;
    head.rotation.y = headYaw;
    head.rotation.z = -headYaw * 0.12;
    steeringWheel.rotation.z = wheelTurn;
    for (const m of extraWheels) m.rotation.x = rl.rotation.x;
  };

  let disposed = false;
  return {
    group, body, driver, exhausts,
    wheels: { fl: fl.m, fr: fr.m, rl, rr },
    steer: { fl: fl.pivot, fr: fr.pivot },
    wheelRadius: R,
    head, steeringWheel, extraWheels, animate,
    info: { body: name, triangles, drawCalls },
    dispose() {
      if (disposed) return;
      disposed = true;
      held.forEach(release);
    },
  };
}
