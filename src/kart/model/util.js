// Shared helpers for the procedural kart models: ref-counted resource cache, a vertex-coloured
// geometry collector (Parts) and a few shape factories. Owned by kartModel.js and friends.
import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { RoundedBoxGeometry } from 'three/addons/geometries/RoundedBoxGeometry.js';

// ---------------------------------------------------------------------------------------------
// Ref-counted cache. Shared geometries / materials live here; a kart acquires on build and
// releases on dispose, so nothing still used by another kart is ever freed.
const CACHE = new Map();

function disposeValue(v) {
  if (!v) return;
  if (typeof v.dispose === 'function') { v.dispose(); return; }
  if (Array.isArray(v)) { v.forEach(disposeValue); return; }
  if (typeof v === 'object' && !v.isObject3D) Object.values(v).forEach(disposeValue);
}

export function acquire(key, factory) {
  let e = CACHE.get(key);
  if (!e) { e = { value: factory(), refs: 0 }; CACHE.set(key, e); }
  e.refs++;
  return e.value;
}

export function release(key) {
  const e = CACHE.get(key);
  if (!e) return;
  if (--e.refs <= 0) { disposeValue(e.value); CACHE.delete(key); }
}

// ---------------------------------------------------------------------------------------------
// Colours
export const toColor = (c) => (c && c.isColor ? c : new THREE.Color(c));
export function shade(c, f) { return toColor(c).clone().multiplyScalar(f); }
export function lighten(c, t) { return toColor(c).clone().lerp(new THREE.Color(1, 1, 1), t); }
export function mix(a, b, t) { return toColor(a).clone().lerp(toColor(b), t); }
export const hex = (c) => toColor(c).getHexString();

// ---------------------------------------------------------------------------------------------
const ZERO = [0, 0, 0];
const MAX_RB_SEG = 1;   // rounded boxes: 1 corner segment (108 tris) is the budget-friendly default
const _v = new THREE.Vector3();
const _q = new THREE.Quaternion();
const _e = new THREE.Euler();
const _s = new THREE.Vector3();
const _up = new THREE.Vector3(0, 1, 0);

function flipWinding(g) {
  for (const name of Object.keys(g.attributes)) {
    const a = g.attributes[name];
    const n = a.itemSize;
    const arr = a.array;
    for (let t = 0; t < a.count; t += 3) {
      for (let k = 0; k < n; k++) {
        const i1 = (t + 1) * n + k, i2 = (t + 2) * n + k;
        const tmp = arr[i1]; arr[i1] = arr[i2]; arr[i2] = tmp;
      }
    }
  }
}

/** Collects geometry baked with vertex colours; build() merges it into one BufferGeometry. */
export class Parts {
  constructor() { this.geos = []; }

  add(geo, color, p, r, s) {
    const sv = typeof s === 'number' ? _s.set(s, s, s) : (s ? _s.set(s[0], s[1], s[2]) : _s.set(1, 1, 1));
    const pv = p || ZERO, rv = r || ZERO;
    const m = new THREE.Matrix4().compose(_v.set(pv[0], pv[1], pv[2]), _q.setFromEuler(_e.set(rv[0], rv[1], rv[2], 'YXZ')), sv);
    return this.addMat(geo, color, m);
  }

  addMat(geo, color, m) {
    let g = geo;
    if (geo.index) { g = geo.toNonIndexed(); geo.dispose(); }
    for (const name of Object.keys(g.attributes)) if (name !== 'position' && name !== 'normal') g.deleteAttribute(name);
    g.applyMatrix4(m);
    if (m.determinant() < 0) flipWinding(g);
    const c = toColor(color);
    const n = g.attributes.position.count;
    const arr = new Float32Array(n * 3);
    for (let i = 0; i < n; i++) { arr[i * 3] = c.r; arr[i * 3 + 1] = c.g; arr[i * 3 + 2] = c.b; }
    g.setAttribute('color', new THREE.BufferAttribute(arr, 3));
    this.geos.push(g);
    return this;
  }

  // ---- sugar -------------------------------------------------------------------------------
  bx(w, h, d, c, p, r, s) { return this.add(new THREE.BoxGeometry(w, h, d), c, p, r, s); }
  rb(w, h, d, c, p, r, rad = 0.06, seg = 1) {
    // thin plates / tiny trim do not need rounding: a plain box is 12 tris instead of 108
    if (Math.min(w, h, d) <= 0.1 || rad <= 0.02) return this.add(new THREE.BoxGeometry(w, h, d), c, p, r);
    return this.add(new RoundedBoxGeometry(w, h, d, Math.min(seg, MAX_RB_SEG), rad), c, p, r);
  }
  sp(rad, c, p, s, ws = 8, hs = 6, r) { return this.add(new THREE.SphereGeometry(rad, ws, hs), c, p, r, s); }
  dome(rad, c, p, s, ws = 10, hs = 5, r) { return this.add(new THREE.SphereGeometry(rad, ws, hs, 0, Math.PI * 2, 0, Math.PI / 2), c, p, r, s); }
  /** Y-axis cylinder (radiusTop at +y). */
  cy(rt, rb, h, c, p, r, seg = 8, open = false) { return this.add(new THREE.CylinderGeometry(rt, rb, h, seg, 1, open), c, p, r); }
  /** Z-axis cylinder (radiusTop at +z). */
  cz(rt, rb, len, c, p, seg = 8, open = false) { return this.add(new THREE.CylinderGeometry(rt, rb, len, seg, 1, open), c, p, [Math.PI / 2, 0, 0]); }
  /** X-axis cylinder (radiusTop at +x). */
  cx(rt, rb, len, c, p, seg = 8, open = false) { return this.add(new THREE.CylinderGeometry(rt, rb, len, seg, 1, open), c, p, [0, 0, -Math.PI / 2]); }
  /** Cylinder from point a to point b. */
  tube(a, b, rad, c, seg = 6, open = true) {
    const va = new THREE.Vector3(...a), vb = new THREE.Vector3(...b);
    const d = vb.clone().sub(va); const len = d.length();
    if (len < 1e-5) return this;
    const q = new THREE.Quaternion().setFromUnitVectors(_up, d.normalize());
    const m = new THREE.Matrix4().compose(va.add(vb).multiplyScalar(0.5), q, new THREE.Vector3(1, 1, 1));
    return this.addMat(new THREE.CylinderGeometry(rad, rad, len, seg, 1, open), c, m);
  }
  tor(R, tube, c, p, r, rs = 5, ts = 12, arc = Math.PI * 2, s) { return this.add(new THREE.TorusGeometry(R, tube, rs, ts, arc), c, p, r, s); }

  get empty() { return this.geos.length === 0; }

  build() {
    if (!this.geos.length) return null;
    const g = mergeGeometries(this.geos, false);
    this.geos.forEach(x => x.dispose());
    this.geos = [];
    g.computeBoundingSphere();
    g.computeBoundingBox();
    return g;
  }
}

/** Four part-sets, one per render material of a kart body. */
export class PartSet {
  constructor() { this.B = new Parts(); this.M = new Parts(); this.Li = new Parts(); this.Gl = new Parts(); }
  both(fn) { fn(1); fn(-1); }
  build() { return { body: this.B.build(), metal: this.M.build(), lights: this.Li.build(), glass: this.Gl.build() }; }
}

// ---------------------------------------------------------------------------------------------
// Shape factories
export function chaikin(pts, iterations = 1) {
  let p = pts;
  for (let it = 0; it < iterations; it++) {
    const out = [];
    for (let i = 0; i < p.length; i++) {
      const a = p[i], b = p[(i + 1) % p.length];
      out.push([a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25]);
      out.push([a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75]);
    }
    p = out;
  }
  return p;
}

function polyShape(pts) {
  const s = new THREE.Shape();
  pts.forEach(([x, y], i) => (i ? s.lineTo(x, y) : s.moveTo(x, y)));
  s.closePath();
  return s;
}

function extrude(shape, depth, bevel) {
  const bt = Math.min(bevel, depth * 0.4);
  const d = depth - 2 * bt;
  const geo = new THREE.ExtrudeGeometry(shape, {
    depth: Math.max(d, 0.001), bevelEnabled: bt > 0, bevelThickness: bt, bevelSize: bt, bevelOffset: -bt,
    bevelSegments: 1, curveSegments: 1,
  });
  geo.translate(0, 0, -d / 2);
  return geo;
}

/** Profile points [z, y] (side view) extruded across X (centred), width = total x thickness. */
export function sideExtrude(pts, width, bevel = 0.04, smooth = 1) {
  const sp = smooth ? chaikin(pts, smooth) : pts;
  const geo = extrude(polyShape(sp), width, bevel);
  geo.rotateY(-Math.PI / 2);
  return geo;
}

/** Profile points [x, y] (front view) extruded along Z (centred). */
export function frontExtrude(pts, depth, bevel = 0.03, smooth = 1) {
  const sp = smooth ? chaikin(pts, smooth) : pts;
  return extrude(polyShape(sp), depth, bevel);
}

/** Profile points [x, z] (top view) extruded vertically, centred about y = 0. */
export function topExtrude(pts, height, bevel = 0.03, smooth = 0) {
  const sp = smooth ? chaikin(pts, smooth) : pts;
  const geo = extrude(polyShape(sp), height, bevel);
  geo.rotateX(Math.PI / 2);
  return geo;
}

/** Lathe about the Y axis. pts = [radius, y]. */
export function lathe(pts, seg = 12) {
  return new THREE.LatheGeometry(pts.map(([r, y]) => new THREE.Vector2(r, y)), seg);
}

/** Lathe whose axis is +Z. pts = [radius, z]. */
export function latheZ(pts, seg = 12) {
  const g = lathe(pts, seg);
  g.rotateX(Math.PI / 2);
  return g;
}

/** Wheel-arch fender: annular sector around the wheel axis (X). Angles from +Z towards +Y. */
export function fenderGeo(Rin, thick, width, a0, a1, n = 5) {
  const outer = [], inner = [];
  for (let i = 0; i <= n; i++) {
    const a = a0 + (a1 - a0) * (i / n);
    outer.push([Math.cos(a) * (Rin + thick), Math.sin(a) * (Rin + thick)]);
    inner.push([Math.cos(a) * Rin, Math.sin(a) * Rin]);
  }
  return sideExtrude([...outer, ...inner.reverse()], width, 0, 0);
}

export function triCount(geo) {
  if (!geo) return 0;
  return (geo.index ? geo.index.count : geo.attributes.position.count) / 3;
}
