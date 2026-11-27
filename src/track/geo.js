// Mesher: collects vertex-coloured triangles (flat shaded) and merges them into one BufferGeometry.
// Used by Track (road, walls...) and by themes (props). Colours are sRGB hex numbers.
import * as THREE from 'three';

const _c = new THREE.Color();
const _m = new THREE.Matrix4();
const _q = new THREE.Quaternion();
const _e = new THREE.Euler();
const _p = new THREE.Vector3();
const _s = new THREE.Vector3();
const _v = new THREE.Vector3();
const colorCache = new Map();
function rgb(hex) {
  let c = colorCache.get(hex);
  if (!c) { _c.set(hex); c = [_c.r, _c.g, _c.b]; colorCache.set(hex, c); }
  return c;
}

export class Mesher {
  constructor() { this.pos = []; this.col = []; }
  get triangles() { return this.pos.length / 9; }

  tri(a, b, c, color) {
    const k = rgb(color);
    this.pos.push(a.x, a.y, a.z, b.x, b.y, b.z, c.x, c.y, c.z);
    this.col.push(k[0], k[1], k[2], k[0], k[1], k[2], k[0], k[1], k[2]);
  }

  /** Quad given as p00,p10,p01,p11 (two triangles p00,p10,p01 / p01,p10,p11). `n` = desired facing; winding is fixed to match. */
  quad(p00, p10, p01, p11, color, n) {
    if (n) {
      const ux = p10.x - p00.x, uy = p10.y - p00.y, uz = p10.z - p00.z;
      const vx = p01.x - p00.x, vy = p01.y - p00.y, vz = p01.z - p00.z;
      const nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
      if (nx * n.x + ny * n.y + nz * n.z < 0) { this.tri(p00, p01, p10, color); this.tri(p01, p11, p10, color); return; }
    }
    this.tri(p00, p10, p01, color); this.tri(p01, p10, p11, color);
  }

  /** Append a THREE geometry with a transform ({x,y,z,rx,ry,rz,sx,sy,sz} or Matrix4) and a flat colour (or colour(fn(x,y,z)) ). */
  add(geo, xf = {}, color = 0xffffff) {
    if (xf.isMatrix4) _m.copy(xf);
    else {
      _p.set(xf.x || 0, xf.y || 0, xf.z || 0);
      _e.set(xf.rx || 0, xf.ry || 0, xf.rz || 0, 'YXZ');
      _q.setFromEuler(_e);
      _s.set(xf.sx ?? xf.s ?? 1, xf.sy ?? xf.s ?? 1, xf.sz ?? xf.s ?? 1);
      _m.compose(_p, _q, _s);
    }
    const g = geo.index ? geo.toNonIndexed() : geo;
    const pa = g.attributes.position;
    const fn = typeof color === 'function';
    const k = fn ? null : rgb(color);
    for (let i = 0; i < pa.count; i++) {
      _v.fromBufferAttribute(pa, i).applyMatrix4(_m);
      this.pos.push(_v.x, _v.y, _v.z);
      if (fn) { const kk = rgb(color(_v.x, _v.y, _v.z, i)); this.col.push(kk[0], kk[1], kk[2]); }
      else this.col.push(k[0], k[1], k[2]);
    }
    if (g !== geo) g.dispose();
  }

  box(w, h, d, color, xf) { const g = new THREE.BoxGeometry(w, h, d); this.add(g, xf, color); g.dispose(); }
  cyl(rTop, rBot, h, seg, color, xf) { const g = new THREE.CylinderGeometry(rTop, rBot, h, seg, 1); this.add(g, xf, color); g.dispose(); }
  cone(r, h, seg, color, xf) { const g = new THREE.ConeGeometry(r, h, seg, 1); this.add(g, xf, color); g.dispose(); }
  sphere(r, color, xf, ws = 8, hs = 6) { const g = new THREE.SphereGeometry(r, ws, hs); this.add(g, xf, color); g.dispose(); }
  ico(r, color, xf, detail = 0) { const g = new THREE.IcosahedronGeometry(r, detail); this.add(g, xf, color); g.dispose(); }

  /** Tapered cylinder between two points. */
  tube(a, b, r0, r1, seg, color) {
    _p.set(b.x - a.x, b.y - a.y, b.z - a.z);
    const len = _p.length() || 1e-6;
    _p.multiplyScalar(1 / len);
    _q.setFromUnitVectors(new THREE.Vector3(0, 1, 0), _p);
    _m.compose(new THREE.Vector3((a.x + b.x) / 2, (a.y + b.y) / 2, (a.z + b.z) / 2), _q, new THREE.Vector3(1, 1, 1));
    const g = new THREE.CylinderGeometry(r1, r0, len, seg, 1);
    this.add(g, _m.clone(), color);
    g.dispose();
  }

  build() {
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.BufferAttribute(new Float32Array(this.pos), 3));
    g.setAttribute('color', new THREE.BufferAttribute(new Float32Array(this.col), 3));
    g.computeVertexNormals();
    g.computeBoundingSphere();
    return g;
  }
}

/** Dispose every geometry / material / texture under an object. */
export function disposeTree(root) {
  root.traverse((o) => {
    if (o.geometry) o.geometry.dispose();
    const mats = o.material ? (Array.isArray(o.material) ? o.material : [o.material]) : [];
    for (const m of mats) {
      for (const k of Object.keys(m)) { const v = m[k]; if (v && v.isTexture) v.dispose(); }
      if (m.uniforms) for (const k of Object.keys(m.uniforms)) { const v = m.uniforms[k].value; if (v && v.isTexture) v.dispose(); }
      m.dispose();
    }
    if (o.isInstancedMesh && o.dispose) o.dispose();
  });
}
