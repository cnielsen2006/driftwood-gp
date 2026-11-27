// Procedural models for items, traps and projectiles. All vertex-coloured, flat-shaded, toy-like.
// Geometry/material instances are cached at module level and shared by every race (never disposed per race;
// they are tiny). Builders return a fresh THREE.Group each call; animated parts are exposed in `group.userData`.
// Local space: +Z forward, +Y up, origin at the centre of the base.
import * as THREE from 'three';
import { Mesher } from '../track/geo.js';

const cache = new Map();
const once = (key, fn) => { let v = cache.get(key); if (!v) { v = fn(); cache.set(key, v); } return v; };

export const MAT = {
  get solid() { return once('m:solid', () => new THREE.MeshLambertMaterial({ vertexColors: true })); },
  get glow() { return once('m:glow', () => new THREE.MeshBasicMaterial({ vertexColors: true })); },
  get shiny() { return once('m:shiny', () => new THREE.MeshLambertMaterial({ vertexColors: true, emissive: 0x331a10 })); },
};
const geoOf = (key, build) => once('g:' + key, () => { const m = new Mesher(); build(m); return m.build(); });
const mesh = (key, build, mat = MAT.solid, cast = true) => {
  const m = new THREE.Mesh(geoOf(key, build), mat); m.castShadow = cast; return m;
};
const V = (x, y, z) => ({ x, y, z });

// ------------------------------------------------------------------------------------------------ chili
function chiliGeo(m) {
  // curved pepper: tapered tube segments along a bent path, + green stem
  const pts = [];
  for (let i = 0; i <= 7; i++) { const t = i / 7; pts.push(V(Math.sin(t * 1.25) * 0.18 * (t * 2), -0.42 + t * 0.9, 0)); }
  for (let i = 0; i < 7; i++) {
    const t = i / 7, u = (i + 1) / 7;
    const r0 = 0.21 * (1 - 0.1 * Math.sin(t * 3)) * (1 - t * 0.78), r1 = 0.21 * (1 - u * 0.78);
    m.tube(pts[i], pts[i + 1], Math.max(0.03, r0), Math.max(0.03, r1), 8, i % 2 ? 0xf0261d : 0xff3a24);
  }
  // shiny highlight strip
  for (let i = 0; i < 5; i++) m.tube(V(pts[i].x - 0.07, pts[i].y, 0.1), V(pts[i + 1].x - 0.06, pts[i + 1].y, 0.09), 0.035, 0.03, 5, 0xff9a80);
  m.sphere(0.035, 0x8e1210, V(pts[7].x, pts[7].y + 0.02, 0));
  // stem + cap
  m.cyl(0.07, 0.06, 0.2, 7, 0x2aa84a, { x: pts[0].x - 0.02, y: -0.5, z: 0, rz: 0.15 });
  m.sphere(0.2, 0x35c15a, { x: -0.0, y: -0.42, z: 0, sy: 0.35 }, 8, 5);
  m.cyl(0.03, 0.05, 0.22, 6, 0x1d7d38, { x: -0.07, y: -0.62, z: 0, rz: 0.55 });
}
export function buildChili() {
  const g = new THREE.Group(); g.add(mesh('chili', chiliGeo));
  g.children[0].rotation.set(0, 0, 0); return g;
}
export function buildTripleChili() {
  const g = new THREE.Group();
  [-1, 0, 1].forEach((k, i) => { const c = buildChili(); c.position.set(k * 0.38, k === 0 ? 0.06 : 0, 0); c.rotation.z = -k * 0.35; c.scale.setScalar(0.85); g.add(c); });
  return g;
}

// ------------------------------------------------------------------------------------------------ coconut + pie
export function buildCoconut() {
  const g = new THREE.Group();
  g.add(mesh('coconut', (m) => {
    m.ico(0.5, 0x7a4a24, {}, 1);
    m.ico(0.43, 0x9b6a38, { y: 0.1, sy: 1.02 }, 1);               // lighter husk patches
    m.cyl(0.505, 0.505, 0.07, 14, 0x4d2c14, { rx: 0, y: 0.0 });          // dark band
    m.cyl(0.505, 0.505, 0.07, 14, 0x4d2c14, { rz: Math.PI / 2, rx: 0 });
    // three "eyes"
    for (const [x, y, z] of [[0, 0.28, 0.4], [-0.16, 0.18, 0.43], [0.16, 0.18, 0.43]]) m.sphere(0.075, 0x1d1008, V(x, y, z), 6, 4);
  }));
  return g;
}
export function buildPie() {
  const g = new THREE.Group();
  g.add(mesh('pie', (m) => {
    m.cyl(0.52, 0.4, 0.22, 14, 0xc9ccd4, { y: 0 });                        // tin
    m.cyl(0.46, 0.46, 0.12, 14, 0xe29a3c, { y: 0.14 });                    // crust
    m.sphere(0.46, 0xf0b252, { y: 0.17, sy: 0.38 }, 14, 5);                // dome
    for (let i = 0; i < 4; i++) { m.box(0.95, 0.04, 0.08, 0xb8681e, { y: 0.34, ry: i * Math.PI / 4 }); }
    m.sphere(0.07, 0xd61f3f, V(0, 0.42, 0), 6, 4);                          // cherry
    m.sphere(0.06, 0xd61f3f, V(0.2, 0.36, 0.1), 6, 4);
  }));
  return g;
}

// ------------------------------------------------------------------------------------------------ gull / parrot
function birdGeo(m, P) {
  m.sphere(0.42, P.body, { y: 0, z: 0, sx: 0.8, sy: 0.75, sz: 1.2 }, 10, 8);
  m.sphere(0.3, P.belly, { y: -0.1, z: 0.05, sx: 0.75, sy: 0.6, sz: 1.0 }, 8, 6);
  m.sphere(0.24, P.head, { y: 0.32, z: 0.38 }, 10, 8);
  m.cone(0.09, 0.3, 6, P.beak, { y: 0.28, z: 0.66, rx: Math.PI / 2 });
  m.sphere(0.045, 0x101820, V(0.13, 0.4, 0.53), 5, 4); m.sphere(0.045, 0x101820, V(-0.13, 0.4, 0.53), 5, 4);
  m.sphere(0.02, 0xffffff, V(0.14, 0.42, 0.56), 4, 3); m.sphere(0.02, 0xffffff, V(-0.12, 0.42, 0.56), 4, 3);
  m.box(0.34, 0.05, 0.5, P.tail, { y: 0.02, z: -0.62, rx: 0.18 });
  if (P.crest) { m.cone(0.07, 0.3, 5, P.crest, { y: 0.62, z: 0.3, rx: -0.5 }); m.cone(0.06, 0.24, 5, P.crest, { y: 0.58, z: 0.22, rx: -0.9, rz: 0.2 }); }
  m.cyl(0.02, 0.02, 0.2, 4, P.beak, { x: 0.12, y: -0.4, z: 0.02 }); m.cyl(0.02, 0.02, 0.2, 4, P.beak, { x: -0.12, y: -0.4, z: 0.02 });
}
function wingGeo(m, P, side) {
  // wing built outward along +X (mirrored by scale); root at origin
  m.box(0.6, 0.06, 0.55, P.wing, { x: 0.3, z: 0, rz: 0.05 });
  m.box(0.55, 0.05, 0.5, P.wing, { x: 0.85, z: -0.06, rz: 0.1 });
  m.box(0.45, 0.04, 0.38, P.tip, { x: 1.35, z: -0.1, rz: 0.15 });
  m.cone(0.2, 0.4, 4, P.tip, { x: 1.7, y: 0.07, z: -0.16, rz: -Math.PI / 2 });
}
const GULL = { body: 0xf7f9fc, belly: 0xffffff, head: 0xf7f9fc, beak: 0xffa31a, tail: 0xc9d2de, wing: 0xdde4ee, tip: 0x2c3442, crest: null };
const PARROT = { body: 0x2fc65a, belly: 0xffd23a, head: 0xe63946, beak: 0xffe9a0, tail: 0x1e88e5, wing: 0x1fae4d, tip: 0xff6b1a, crest: 0xe63946 };
function buildBird(P, key, scale) {
  const g = new THREE.Group();
  const body = mesh(key + ':body', (m) => birdGeo(m, P));
  const wl = new THREE.Group(), wr = new THREE.Group();
  const wing = geoOf(key + ':wing', (m) => wingGeo(m, P));
  const a = new THREE.Mesh(wing, MAT.solid), b = new THREE.Mesh(wing, MAT.solid); b.scale.x = -1;
  a.castShadow = b.castShadow = true;
  wl.add(a); wr.add(b); wl.position.set(0.18, 0.12, 0.05); wr.position.set(-0.18, 0.12, 0.05);
  g.add(body, wl, wr); g.userData.wingL = wl; g.userData.wingR = wr; g.scale.setScalar(scale);
  return g;
}
export const buildGull = () => buildBird(GULL, 'gull', 1.0);
export const buildParrot = () => buildBird(PARROT, 'parrot', 1.0);
export function flapWings(g, t) {
  const a = Math.sin(t) * 0.75;
  g.userData.wingL.rotation.z = a; g.userData.wingR.rotation.z = -a;
}

// ------------------------------------------------------------------------------------------------ crab trap
export function buildCrabTrap() {
  const g = new THREE.Group();
  g.add(mesh('crab:cage', (m) => {
    m.cyl(1.15, 1.2, 0.16, 18, 0x8a5a2c, { y: 0.08 });                                  // base ring
    m.cyl(1.0, 1.0, 0.12, 18, 0x6b4220, { y: 0.14 });
    for (let i = 0; i < 9; i++) {                                                        // dome ribs
      const a = (i / 9) * Math.PI;
      for (let s = 0; s < 6; s++) {
        const t0 = (s / 6) * Math.PI / 2, t1 = ((s + 1) / 6) * Math.PI / 2;
        const p = (t) => V(Math.cos(a) * Math.cos(t) * 1.05, 0.15 + Math.sin(t) * 0.95, Math.sin(a) * Math.cos(t) * 1.05);
        const q = (t) => V(-Math.cos(a) * Math.cos(t) * 1.05, 0.15 + Math.sin(t) * 0.95, -Math.sin(a) * Math.cos(t) * 1.05);
        m.tube(p(t0), p(t1), 0.045, 0.045, 5, 0xc8934a); m.tube(q(t0), q(t1), 0.045, 0.045, 5, 0xc8934a);
      }
    }
    for (let k = 1; k <= 2; k++) { const r = 1.05 * Math.cos(k * 0.5), y = 0.15 + Math.sin(k * 0.5) * 0.95; const gg = new THREE.TorusGeometry(r, 0.04, 5, 18); m.add(gg, { y, rx: Math.PI / 2 }, 0xa87534); gg.dispose(); }
  }));
  const crab = new THREE.Group();
  crab.add(mesh('crab:body', (m) => {
    m.sphere(0.5, 0xff4b2e, { y: 0.0, sy: 0.55, sz: 0.85 }, 12, 8);
    m.sphere(0.34, 0xff7a55, { y: 0.1, sy: 0.4, sz: 0.65 }, 10, 6);
    for (const s of [-1, 1]) {                                    // eye stalks
      m.cyl(0.04, 0.04, 0.22, 5, 0xe03a20, { x: 0.17 * s, y: 0.32, z: 0.28 });
      m.sphere(0.1, 0xffffff, V(0.17 * s, 0.46, 0.3), 7, 5); m.sphere(0.05, 0x101820, V(0.17 * s, 0.46, 0.38), 5, 4);
      for (let i = 0; i < 3; i++) { m.tube(V(0.4 * s, 0, 0.1 - i * 0.2), V(0.8 * s, -0.25, 0.2 - i * 0.28), 0.05, 0.035, 5, 0xe03a20); }   // legs
    }
  }));
  const claw = (side) => {
    const c = new THREE.Group();
    c.add(mesh('crab:claw', (m) => {
      m.tube(V(0, 0, 0), V(0.0, 0.0, 0.5), 0.07, 0.06, 6, 0xe03a20);
      m.sphere(0.2, 0xff4b2e, { z: 0.6, sx: 1.0, sy: 0.7, sz: 1.2 }, 8, 6);
      m.cone(0.11, 0.38, 6, 0xff7a55, { y: 0.07, z: 0.88, rx: Math.PI / 2 });
    }));
    const jaw = mesh('crab:jaw', (m) => m.cone(0.11, 0.38, 6, 0xff7a55, { y: -0.07, z: 0.88, rx: Math.PI / 2 }));
    jaw.userData.jaw = true; c.add(jaw); c.userData.jaw = jaw;
    c.position.set(side * 0.45, 0.02, 0.2); c.rotation.y = side * 0.55;
    return c;
  };
  const cl = claw(-1), cr = claw(1);
  crab.add(cl, cr); crab.position.y = 0.45;
  g.add(crab);
  g.userData.claws = [cl, cr]; g.userData.crab = crab;
  return g;
}
/** Open (0) .. closed (1) animation of crab claws. */
export function setClaws(g, closed, t = 0) {
  const w = (1 - closed) * (0.45 + 0.08 * Math.sin(t * 5));
  for (const c of g.userData.claws) { c.userData.jaw.rotation.x = w; c.children[0].rotation.x = -w * 0.4; }
}

// ------------------------------------------------------------------------------------------------ slick
export function buildSlick() {
  const g = new THREE.Group();
  const geo = once('slick:geo', () => {
    // wobbly blob disc
    const seg = 28, pos = [], col = [], idx = [];
    const R = (a) => 2.35 * (1 + 0.12 * Math.sin(a * 3 + 1) + 0.08 * Math.sin(a * 5 + 2) + 0.05 * Math.sin(a * 2));
    const c0 = new THREE.Color(0xffe066), c1 = new THREE.Color(0xff9b21);
    pos.push(0, 0, 0); col.push(c0.r, c0.g, c0.b);
    for (let i = 0; i < seg; i++) { const a = (i / seg) * Math.PI * 2, r = R(a); pos.push(Math.sin(a) * r, 0, Math.cos(a) * r); col.push(c1.r, c1.g, c1.b); }
    for (let i = 0; i < seg; i++) idx.push(0, 1 + i, 1 + ((i + 1) % seg));    // upward facing: ensure CCW from above
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); geo.setAttribute('color', new THREE.Float32BufferAttribute(col, 3));
    geo.setIndex(idx); geo.computeVertexNormals();
    // flip winding if normals point down
    if (geo.attributes.normal.getY(0) < 0) { idx.length = 0; for (let i = 0; i < seg; i++) idx.push(0, 1 + ((i + 1) % seg), 1 + i); geo.setIndex(idx); geo.computeVertexNormals(); }
    return geo;
  });
  const mat = once('slick:mat', () => new THREE.MeshBasicMaterial({ vertexColors: true, transparent: true, opacity: 0.88, depthWrite: false, polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2 }));
  const blob = new THREE.Mesh(geo, mat); blob.position.y = 0.07; blob.renderOrder = 2;
  g.add(blob);
  // glossy highlights + glints + little bottle
  const shine = mesh('slick:shine', (m) => {
    m.cyl(0.8, 0.8, 0.02, 14, 0xfff6c8, { x: -0.5, z: 0.4, sz: 0.55, y: 0.0 });
    m.cyl(0.35, 0.35, 0.02, 10, 0xffffff, { x: 0.9, z: -0.7, sz: 0.6 });
    for (const [x, z, s] of [[1.3, 0.9, 0.34], [-1.4, -0.7, 0.28], [0.1, -1.4, 0.24]]) {
      m.box(s * 0.25, 0.02, s * 1.5, 0xffffff, { x, z }); m.box(s * 1.5, 0.02, s * 0.25, 0xffffff, { x, z });
    }
  }, MAT.glow, false);
  shine.position.y = 0.1; shine.renderOrder = 3; g.add(shine);
  const bottle = mesh('slick:bottle', (m) => {
    m.cyl(0.18, 0.2, 0.6, 8, 0xff7a1a, { y: 0.3 }); m.cyl(0.1, 0.18, 0.12, 8, 0xff7a1a, { y: 0.64 });
    m.cyl(0.07, 0.07, 0.14, 8, 0xffffff, { y: 0.76 }); m.cyl(0.2, 0.2, 0.2, 8, 0xfff2b0, { y: 0.28 });
    m.sphere(0.07, 0xff3d2e, V(0, 0.28, 0.2), 5, 4);
  });
  bottle.position.set(0.5, 0.05, -0.2); bottle.rotation.z = 0.5; bottle.rotation.y = 0.8;
  g.add(bottle); g.userData.blob = blob; g.userData.shine = shine;
  return g;
}

// ------------------------------------------------------------------------------------------------ jellyfish
export function buildJelly() {
  const g = new THREE.Group();
  const bell = new THREE.Mesh(once('jelly:bell', () => new THREE.SphereGeometry(0.62, 16, 10, 0, Math.PI * 2, 0, Math.PI * 0.56)),
    once('jelly:bellmat', () => new THREE.MeshLambertMaterial({ color: 0xff7ad9, emissive: 0xa0206a, transparent: true, opacity: 0.85 })));
  bell.castShadow = false;
  const tent = mesh('jelly:tent', (m) => {
    for (let i = 0; i < 7; i++) {
      const a = (i / 7) * Math.PI * 2, x = Math.cos(a) * 0.38, z = Math.sin(a) * 0.38;
      let prev = V(x, 0, z);
      for (let s = 1; s <= 4; s++) { const nxt = V(x * (1 - s * 0.1) + Math.sin(s * 1.7 + i) * 0.1, -s * 0.28, z * (1 - s * 0.1) + Math.cos(s * 1.3 + i) * 0.1); m.tube(prev, nxt, 0.06 - s * 0.01, 0.05 - s * 0.01, 5, s % 2 ? 0xffb3ec : 0xff7ad9); prev = nxt; }
    }
    m.sphere(0.12, 0xfff3a0, V(0.2, 0.34, 0.3), 6, 4); m.sphere(0.1, 0xfff3a0, V(-0.25, 0.3, 0.28), 6, 4);
    for (const s of [-1, 1]) { m.sphere(0.06, 0x101820, V(0.2 * s, 0.1, 0.58), 5, 4); }
  }, MAT.shiny);
  g.add(bell, tent);
  return g;
}

// ------------------------------------------------------------------------------------------------ anchor
export function buildAnchor() {
  const g = new THREE.Group();
  g.add(mesh('anchor', (m) => {
    const steel = 0x56708f, dark = 0x34495e, light = 0x8aa4c2, rope = 0xd9b26f;
    m.cyl(0.14, 0.18, 2.6, 8, steel, { y: 1.3 });                          // shank
    m.cyl(0.07, 0.07, 1.5, 6, dark, { y: 2.55, rz: Math.PI / 2 });         // stock (crossbar)
    m.sphere(0.12, dark, V(0.75, 2.55, 0), 6, 4); m.sphere(0.12, dark, V(-0.75, 2.55, 0), 6, 4);
    const ring = new THREE.TorusGeometry(0.27, 0.07, 6, 14); m.add(ring, { y: 2.95, rx: 0 }, light); ring.dispose();
    const arc = new THREE.TorusGeometry(0.95, 0.15, 7, 18, Math.PI * 1.02); m.add(arc, { y: 0.98, rz: Math.PI * 1.0 - 0.01, rx: 0 }, steel); arc.dispose();
    // flukes
    for (const s of [-1, 1]) { m.cone(0.3, 0.6, 4, light, { x: s * 0.97, y: 1.2, rz: -s * 0.55 }); }
    m.sphere(0.2, dark, V(0, 0.0, 0), 7, 5);
    // rope wrapped on ring
    m.tube(V(0, 3.2, 0), V(0.2, 3.5, 0.1), 0.06, 0.06, 5, rope);
  }));
  g.scale.setScalar(1.35);
  return g;
}

// ------------------------------------------------------------------------------------------------ bubble shield
export function buildBubble(radius = 1.7) {
  const outer = new THREE.Mesh(once('bubble:geo', () => new THREE.SphereGeometry(1, 20, 14)),
    new THREE.MeshBasicMaterial({ color: 0x9be9ff, transparent: true, opacity: 0.28, depthWrite: false }));
  outer.scale.setScalar(radius);
  const rim = new THREE.Mesh(once('bubble:geo'), once('bubble:rim', () => new THREE.MeshBasicMaterial({ color: 0xaef0ff, transparent: true, opacity: 0.42, depthWrite: false, side: THREE.BackSide, blending: THREE.AdditiveBlending })));
  rim.scale.setScalar(1.06); outer.add(rim);
  const hi = mesh('bubble:hi', (m) => {
    // glossy crescent highlights (flat arcs)
    const a = new THREE.TorusGeometry(0.72, 0.045, 4, 10, 1.2); m.add(a, { x: -0.1, y: 0.1, z: 0.55, ry: 0.2, rz: 1.9 }, 0xffffff); a.dispose();
    m.sphere(0.09, 0xffffff, V(-0.38, 0.62, 0.52), 5, 4); m.sphere(0.05, 0xffffff, V(-0.2, 0.74, 0.5), 5, 4);
    const b = new THREE.TorusGeometry(0.6, 0.03, 4, 8, 0.8); m.add(b, { x: 0.2, y: -0.2, z: -0.6, ry: 2.9, rz: 4.7 }, 0xd8f6ff); b.dispose();
  }, MAT.glow, false);
  outer.add(hi); hi.scale.setScalar(1.0);
  return outer;
}

// ------------------------------------------------------------------------------------------------ wave
export function buildWave() {
  const g = new THREE.Group();
  const geo = once('wave:geo', () => {
    // profile in (z, y): a curling crest; extruded along X over a width of 1 (scaled to road width)
    const s = new THREE.Shape();
    s.moveTo(-5.2, 0); s.bezierCurveTo(-3.6, 0.2, -2.4, 2.4, -0.4, 3.2);
    s.bezierCurveTo(0.8, 3.7, 2.1, 3.1, 2.4, 2.2); s.bezierCurveTo(2.0, 2.5, 1.2, 2.3, 0.7, 1.7);
    s.bezierCurveTo(0.3, 1.2, 0.8, 0.5, 1.4, 0); s.lineTo(-5.2, 0);
    const e = new THREE.ExtrudeGeometry(s, { depth: 1, bevelEnabled: false, steps: 1, curveSegments: 10 });
    e.translate(0, 0, -0.5); e.rotateY(-Math.PI / 2); e.computeVertexNormals();
    return e;
  });
  const body = new THREE.Mesh(geo, once('wave:mat', () => new THREE.MeshLambertMaterial({ color: 0x17c2e8, emissive: 0x0a5a78, transparent: true, opacity: 0.82 })));
  const foam = new THREE.Mesh(once('wave:foamgeo', () => {
    const s = new THREE.Shape();
    s.moveTo(-0.9, 3.1); s.bezierCurveTo(0.2, 3.9, 2.0, 3.4, 2.5, 2.2); s.bezierCurveTo(2.2, 2.9, 1.0, 3.0, -0.1, 2.7); s.lineTo(-0.9, 3.1);
    const e = new THREE.ExtrudeGeometry(s, { depth: 1.02, bevelEnabled: false, curveSegments: 8 });
    e.translate(0, 0, -0.51); e.rotateY(-Math.PI / 2); return e;
  }), once('wave:foammat', () => new THREE.MeshBasicMaterial({ color: 0xf4fdff })));
  g.add(body, foam); g.userData.body = body;
  return g;
}

// ------------------------------------------------------------------------------------------------ misc shared geometry for effects
export function ringGeometry() { return once('ring', () => new THREE.RingGeometry(0.82, 1.0, 40, 1).rotateX(-Math.PI / 2)); }
export function discGeometry() { return once('disc', () => new THREE.CircleGeometry(1, 36).rotateX(-Math.PI / 2)); }
export function sphereGeometry() { return once('sph', () => new THREE.SphereGeometry(1, 18, 12)); }

/** Canvas texture helper. */
export function canvasTexture(w, h, draw) {
  const c = document.createElement('canvas'); c.width = w; c.height = h; draw(c.getContext('2d'), w, h);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t;
}
export const cached = once;
