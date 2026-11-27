// Night funfair set pieces (decorate). Driven by track.def.night = { wheel, carousel, coaster, arches, signs, strings, lamps, boats,
// fireworks, lighthouse }. Lit geometry is merged into one mesh, emissive geometry into one unlit mesh; glow sprites are additive Points.
import * as THREE from 'three';
import { glowPoints, swayMesh, fireworks, stars } from '../glow.js';
import { Frame } from '../Track.js';
import { lerp } from '../../core/math.js';

const hash = (a, b = 0, c = 0) => { const s = Math.sin(a * 127.1 + b * 311.7 + c * 74.7) * 43758.5453; return s - Math.floor(s); };
const NEON = [0xff4fa8, 0x3ae8ff, 0xffd23f, 0x8a6bff, 0x6dff9c, 0xff8a3a];
const SIGNS = [
  ['MOONLIT MIDWAY', '#ff4fa8', '#3ae8ff'], ['SALT & SPARKLE', '#3ae8ff', '#ffffff'], ['TOKEN TOWN', '#ffd23f', '#ff8a3a'], ['WHIRLIGIG', '#ff4fa8', '#ffd23f'],
  ['GLIMMER WHEEL', '#8a6bff', '#3ae8ff'], ['FRIED DOUGH PALACE', '#ff8a3a', '#ffe066'], ['LUCKY LANTERN', '#ff5a5a', '#ffd23f'], ['PIER 9 ARCADE', '#6dff9c', '#3ae8ff'],
];

function signAtlas() {
  const W = 1024, H = 512, cw = 512, ch = 128;
  const c = document.createElement('canvas'); c.width = W; c.height = H;
  const x = c.getContext('2d');
  x.fillStyle = '#080b22'; x.fillRect(0, 0, W, H);
  SIGNS.forEach(([text, c1, c2], i) => {
    const ox = (i % 2) * cw, oy = Math.floor(i / 2) * ch;
    x.save(); x.translate(ox, oy);
    x.fillStyle = '#0a0d2c'; x.fillRect(4, 4, cw - 8, ch - 8);
    x.lineWidth = 5; x.strokeStyle = c2; x.shadowColor = c2; x.shadowBlur = 14; x.strokeRect(10, 10, cw - 20, ch - 20);
    let fs = 64; x.font = `bold ${fs}px "Baloo 2","Fredoka","Trebuchet MS",system-ui,sans-serif`;
    while (x.measureText(text).width > cw - 60 && fs > 20) { fs -= 2; x.font = `bold ${fs}px "Baloo 2","Fredoka","Trebuchet MS",system-ui,sans-serif`; }
    x.textAlign = 'center'; x.textBaseline = 'middle';
    x.shadowColor = c1; x.shadowBlur = 22; x.fillStyle = c1; x.fillText(text, cw / 2, ch / 2 + 3); x.fillText(text, cw / 2, ch / 2 + 3);
    x.shadowBlur = 0; x.fillStyle = '#fff6ff'; x.globalAlpha = 0.85; x.fillText(text, cw / 2, ch / 2 + 3); x.globalAlpha = 1;
    x.restore();
  });
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 8;
  return t;
}

function streakTexture() {
  const c = document.createElement('canvas'); c.width = 32; c.height = 128;
  const x = c.getContext('2d');
  const g = x.createLinearGradient(0, 0, 0, 128);
  g.addColorStop(0, 'rgba(255,255,255,0)'); g.addColorStop(0.18, 'rgba(255,255,255,0.9)'); g.addColorStop(1, 'rgba(255,255,255,0)');
  x.fillStyle = g; x.fillRect(0, 0, 32, 128);
  const h = x.createLinearGradient(0, 0, 32, 0);
  h.addColorStop(0, 'rgba(0,0,0,1)'); h.addColorStop(0.5, 'rgba(0,0,0,0)'); h.addColorStop(1, 'rgba(0,0,0,1)');
  x.globalCompositeOperation = 'destination-out'; x.fillStyle = h; x.fillRect(0, 0, 32, 128);
  const t = new THREE.CanvasTexture(c); t.colorSpace = THREE.SRGBColorSpace;
  return t;
}

export function decorateNight({ group, track, field, theme, rng, Mesher }) {
  const D = track.def.night || {};
  const lit = new Mesher(), glow = new Mesher();
  const halos = [];
  const updaters = [];
  const hAt = (x, z) => field.height(x, z);
  const addPts = (list, o) => { const p = glowPoints(list, o); group.add(p); updaters.push((dt, t, cam) => p.update(dt, t, cam)); return p; };
  const WARM = 0xffd890;

  // ---------------------------------------------------------------- stars + moon halo
  const st = stars({ count: 750 }); group.add(st); updaters.push((dt, t, cam) => st.update(dt, t, cam));
  const md = new THREE.Vector3(...theme.sky.sunDir).normalize();
  const moon = glowPoints([{ x: md.x * 1400, y: md.y * 1400, z: md.z * 1400, color: 0x45609e, size: 150, phase: 0 }], { atten: false, twinkle: 0, sky: true, depthTest: false, renderOrder: -950, name: 'moonHalo', frustumCulled: false });
  group.add(moon); updaters.push((dt, t, cam) => { moon.update(dt, t); if (cam) moon.position.copy(cam.position); });

  // ---------------------------------------------------------------- lamps along the road (+ boosted halos for the boardwalk lamps)
  const M = Math.max(16, Math.round(track.length / 0.75));
  const isDeck = (s) => { const n = track.styleAt(s); return !!theme.road.styles?.[n]?.deckA; };
  const lamp = (x, y, z, h = 5.2) => {
    lit.cyl(0.3, 0.36, 0.5, 6, 0x23284a, { x, y: y + 0.25, z });
    lit.tube({ x, y: y + 0.4, z }, { x, y: y + h - 0.3, z }, 0.09, 0.07, 5, 0x2b3050);
    lit.cyl(0.26, 0.2, 0.22, 6, 0x23284a, { x, y: y + h - 0.2, z });
    lit.cone(0.4, 0.3, 6, 0x23284a, { x, y: y + h + 0.4, z });
    glow.add(new THREE.IcosahedronGeometry(1, 1), { x, y: y + h + 0.05, z, sx: 0.3, sy: 0.34, sz: 0.3 }, 0xfff0b8);
    halos.push({ x, y: y + h + 0.05, z, color: WARM, size: 3.6, phase: hash(x, z) });
  };
  {
    let side = 1;
    for (let s = 6; s < track.length - 3; s += D.lampEvery ?? 24) {
      if (isDeck(s)) continue;
      const fr = track.frameAt(s, new Frame());
      const lat = side * (fr.corridor + 1.0);
      lamp(fr.pos.x + fr.r.x * lat, track.heightAt(fr, side * fr.corridor) - 0.25, fr.pos.z + fr.r.z * lat);
      side = -side;
    }
    // boardwalk lamps already exist (Track piles): add emissive bulbs + halos at the same spots
    for (let j = 0; j < M; j += 8) {
      if (((j / 8) | 0) % 3 !== 0) continue;
      const fr = track.frameAt(j * track.length / M, new Frame());
      if (!isDeck(fr.s)) continue;
      for (const sg of [-1, 1]) {
        const x = fr.pos.x + fr.r.x * sg * (fr.corridor + 0.3), z = fr.pos.z + fr.r.z * sg * (fr.corridor + 0.3), y = track.heightAt(fr, sg * fr.corridor) + 3.6;
        glow.add(new THREE.IcosahedronGeometry(1, 1), { x, y, z, s: 0.36 }, 0xfff4c8);
        halos.push({ x, y, z, color: WARM, size: 4.2, phase: hash(x, z, 2) });
      }
    }
  }

  // ---------------------------------------------------------------- lantern strings across the road (swaying)
  {
    const strings = D.strings || [];
    const sm = new Mesher(); const ranges = []; const pts = [];
    const LANT = [0xff4f6a, 0xffb02e, 0x3ae8ff, 0xff6fd0, 0xffe066, 0x8a6bff, 0x6dff9c];
    strings.forEach((s0, si) => {
      const fr = track.frameAt(s0, new Frame());
      const half = fr.corridor + 0.7, yTop = fr.pos.y + 7.0, sag = 1.0, N = 13;
      const fwd = new THREE.Vector3(fr.f.x, 0, fr.f.z).normalize();
      const v0 = sm.pos.length / 3;
      for (const sg of [-1, 1]) {      // poles (static, lit)
        const px = fr.pos.x + fr.r.x * sg * half, pz = fr.pos.z + fr.r.z * sg * half, py = track.heightAt(fr, sg * fr.corridor) - 0.3;
        lit.tube({ x: px, y: py, z: pz }, { x: px, y: yTop + 0.3, z: pz }, 0.11, 0.08, 5, 0x2b3050);
        lit.sphere(0.2, 0x23284a, { x: px, y: yTop + 0.35, z: pz }, 5, 4);
      }
      let prev = null;
      for (let k = 0; k < N; k++) {
        const u = k / (N - 1), lat = -half + 2 * half * u, y = yTop - sag * (1 - (2 * u - 1) ** 2);
        const p = { x: fr.pos.x + fr.r.x * lat, y, z: fr.pos.z + fr.r.z * lat };
        if (prev) sm.tube(prev, p, 0.035, 0.035, 3, 0x1a1e3a);
        prev = p;
        const c = LANT[(k + si * 3) % LANT.length], ly = y - 0.55;
        sm.tube(p, { x: p.x, y: ly + 0.3, z: p.z }, 0.02, 0.02, 3, 0x1a1e3a);
        sm.add(new THREE.IcosahedronGeometry(1, 1), { x: p.x, y: ly, z: p.z, sx: 0.3, sy: 0.38, sz: 0.3 }, c);
        sm.cone(0.12, 0.2, 5, 0x1a1e3a, { x: p.x, y: ly + 0.4, z: p.z });
        pts.push({ x: p.x, y: ly, z: p.z, color: c, size: 2.2, phase: hash(si, k), sway: { dx: fwd.x, dz: fwd.z, pivotY: yTop, phase: si * 1.7 } });
      }
      ranges.push([v0, sm.pos.length / 3, fwd, yTop, si * 1.7]);
    });
    if (ranges.length) {
      const g = sm.build();
      const attrs = new Float32Array((sm.pos.length / 3) * 4);
      for (const [a, b, fwd, yTop, ph] of ranges) for (let v = a; v < b; v++) { attrs[v * 4] = fwd.x; attrs[v * 4 + 1] = yTop; attrs[v * 4 + 2] = fwd.z; attrs[v * 4 + 3] = ph; }
      const mesh = swayMesh(g, new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false }), attrs, 0.05);
      mesh.name = 'lanternStrings'; group.add(mesh); updaters.push((dt, t) => mesh.update(dt, t));
      addPts(pts, { twinkle: 0.12, swayAmp: 0.05, fogNear: 90, fogFar: 520, name: 'lanternGlow' });
    }
  }

  // ---------------------------------------------------------------- neon signs + arch gates
  const signQuads = [];     // { c: Vector3 centre, f: forward unit (facing), w, h, i }
  const addSign = (cx, cy, cz, fx, fz, w, h, i) => signQuads.push({ cx, cy, cz, fx, fz, w, h, i });
  for (const a of D.arches || []) {
    const fr = track.frameAt(a.s, new Frame());
    const half = fr.corridor + 1.2, yb = fr.pos.y - 0.3, yaw = Math.atan2(fr.f.x, fr.f.z);
    for (const sg of [-1, 1]) {
      const x = fr.pos.x + fr.r.x * sg * half, z = fr.pos.z + fr.r.z * sg * half;
      lit.box(0.9, 9.4, 0.9, 0x23284a, { x, y: yb + 4.2, z, ry: yaw });
      lit.box(1.5, 0.5, 1.5, 0x3a4170, { x, y: yb + 0.1, z, ry: yaw });
      glow.box(0.16, 9.0, 0.16, sg > 0 ? 0x3ae8ff : 0xff4fa8, { x: x - fr.r.x * sg * 0.5, y: yb + 4.2, z: z - fr.r.z * sg * 0.5, ry: yaw });
      glow.box(0.16, 9.0, 0.16, sg > 0 ? 0x3ae8ff : 0xff4fa8, { x: x + fr.f.x * 0.46, y: yb + 4.2, z: z + fr.f.z * 0.46, ry: yaw });
    }
    const cy = yb + 8.0, W = half * 2 + 1.2;
    lit.box(W, 0.9, 0.9, 0x23284a, { x: fr.pos.x, y: cy, z: fr.pos.z, ry: yaw });
    glow.box(W - 0.4, 0.14, 0.2, 0xff4fa8, { x: fr.pos.x, y: cy - 0.55, z: fr.pos.z, ry: yaw });
    glow.box(W - 0.4, 0.14, 0.2, 0x3ae8ff, { x: fr.pos.x, y: cy + 0.55, z: fr.pos.z, ry: yaw });
    for (let k = 0; k < 17; k++) halos.push({ x: fr.pos.x + fr.r.x * (-half + (W - 1.2) * k / 16), y: cy - 0.55, z: fr.pos.z + fr.r.z * (-half + (W - 1.2) * k / 16), color: k & 1 ? 0xff4fa8 : 0x3ae8ff, size: 1.5, phase: k });
    const sw = Math.min(W - 1.0, 17), sh = sw / 4;
    lit.box(sw + 0.4, sh + 0.4, 0.3, 0x0a0d2c, { x: fr.pos.x, y: cy + 0.5 + sh / 2 + 0.2, z: fr.pos.z, ry: yaw });
    addSign(fr.pos.x - fr.f.x * 0.2, cy + 0.5 + sh / 2 + 0.2, fr.pos.z - fr.f.z * 0.2, -fr.f.x, -fr.f.z, sw, sh, a.sign ?? 0);      // faces oncoming traffic
    addSign(fr.pos.x + fr.f.x * 0.2, cy + 0.5 + sh / 2 + 0.2, fr.pos.z + fr.f.z * 0.2, fr.f.x, fr.f.z, sw, sh, a.sign ?? 0);
    halos.push({ x: fr.pos.x, y: cy + 0.5 + sh / 2, z: fr.pos.z, color: NEON[(a.sign ?? 0) % 6], size: Math.min(14, sw * 0.8), phase: a.s });
  }
  for (const sg of D.signs || []) {
    const fr = track.frameAt(sg.s, new Frame());
    const lat = sg.lat, x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat, g = Math.max(hAt(x, z), track.heightAt(fr, Math.sign(lat) * fr.corridor) - 0.5);
    const w = sg.w ?? 8, h = w / 4, yaw = Math.atan2(fr.f.x, fr.f.z);
    const yc = g + (sg.up ?? 6.5);
    for (const e of [-1, 1]) lit.tube({ x: x + fr.r.x * e * (w / 2 - 0.5), y: g - 0.3, z: z + fr.r.z * e * (w / 2 - 0.5) }, { x: x + fr.r.x * e * (w / 2 - 0.5), y: yc - h / 2, z: z + fr.r.z * e * (w / 2 - 0.5) }, 0.12, 0.1, 5, 0x2b3050);
    lit.box(w + 0.4, h + 0.4, 0.3, 0x0a0d2c, { x, y: yc, z, ry: yaw });
    addSign(x - fr.f.x * 0.2, yc, z - fr.f.z * 0.2, -fr.f.x, -fr.f.z, w, h, sg.i);
    halos.push({ x, y: yc, z, color: NEON[sg.i % 6], size: w * 0.8, phase: sg.s });
  }
  if (signQuads.length) {
    const pos = [], uv = [], idx = [];
    for (const q of signQuads) {
      const base = pos.length / 3, rx = q.fz, rz = -q.fx;       // right-hand axis of a sign that faces (fx, fz)
      for (const [u, v] of [[-1, -1], [1, -1], [-1, 1], [1, 1]]) {
        pos.push(q.cx + rx * u * q.w / 2, q.cy + v * q.h / 2, q.cz + rz * u * q.w / 2);
        const col = q.i % 2, row = Math.floor(q.i / 2);
        uv.push((col + (u + 1) / 2 * 0.998 + 0.001) / 2, 1 - (row + 1 - (v + 1) / 2 * 0.998 - 0.001 + 0) / 4 - 0.0);
      }
      idx.push(base, base + 1, base + 2, base + 1, base + 3, base + 2);
    }
    const g = new THREE.BufferGeometry();
    g.setAttribute('position', new THREE.Float32BufferAttribute(pos, 3)); g.setAttribute('uv', new THREE.Float32BufferAttribute(uv, 2)); g.setIndex(idx); g.computeBoundingSphere();
    const tex = signAtlas();
    const mesh = new THREE.Mesh(g, new THREE.MeshBasicMaterial({ map: tex, toneMapped: false }));
    mesh.name = 'neonSigns'; group.add(mesh);
  }

  // ---------------------------------------------------------------- ferris wheel
  if (D.wheel) {
    const { at, r: R = 22, yaw = 0, rpm = 0.07 } = D.wheel;
    const g0 = hAt(at[0], at[1]), hubY = g0 + R + 3.2, cy = Math.cos(yaw), sy = Math.sin(yaw);
    const right = new THREE.Vector3(cy, 0, -sy), axis = new THREE.Vector3(sy, 0, cy);       // wheel plane spanned by right & up; axis = along the hub shaft
    const W = new THREE.Group(); W.position.set(at[0], hubY, at[1]); W.rotation.y = yaw; group.add(W);
    // rotating part (local: x right, y up, z axis)
    const rim = new Mesher(), rimGlow = new Mesher(), wpts = [];
    const N = 40, rimC = [0xff4fa8, 0x3ae8ff, 0xffd23f, 0x8a6bff];
    const P2 = (a, rr, z) => ({ x: Math.cos(a) * rr, y: Math.sin(a) * rr, z });
    for (let k = 0; k < N; k++) {
      const a0 = (k / N) * Math.PI * 2, a1 = ((k + 1) / N) * Math.PI * 2;
      for (const z of [-0.9, 0.9]) {
        rimGlow.tube(P2(a0, R, z), P2(a1, R, z), 0.16, 0.16, 4, rimC[((k / 2) | 0) % 4]);
        rim.tube(P2(a0, R - 1.3, z), P2(a1, R - 1.3, z), 0.12, 0.12, 4, 0x3a4272);
      }
      if (k % 2 === 0) rim.tube(P2(a0, R - 1.3, -0.9), P2(a0, R, 0.9), 0.07, 0.07, 3, 0x2f365e);
      if (k % 2 === 0) rim.tube(P2(a0, R, -0.9), P2(a0, R - 1.3, 0.9), 0.07, 0.07, 3, 0x2f365e);
    }
    for (let k = 0; k < 20; k++) {
      const a = (k / 20) * Math.PI * 2;
      for (const z of [-0.9, 0.9]) rim.tube({ x: 0, y: 0, z }, P2(a, R - 1.3, z), 0.08, 0.06, 3, 0x3a4272);
    }
    rim.cyl(1.6, 1.6, 2.4, 10, 0x2b3050, { rx: Math.PI / 2 });
    rimGlow.cyl(0.9, 0.9, 2.6, 8, 0xff4fa8, { rx: Math.PI / 2 });
    for (let k = 0; k < 80; k++) { const a = (k / 80) * Math.PI * 2; for (const z of [-0.9, 0.9]) wpts.push({ x: Math.cos(a) * (R + 0.35), y: Math.sin(a) * (R + 0.35), z, color: rimC[k % 4], size: 1.9, phase: (k / 80) }); }
    wpts.push({ x: 0, y: 0, z: 0, color: 0xff4fa8, size: 11, phase: 0.3 });
    for (let k = 0; k < 20; k++) { const a = (k / 20) * Math.PI * 2; wpts.push({ ...P2(a, R * 0.55, 0), color: 0xffe9a8, size: 1.3, phase: k / 20 }); }
    const rimMesh = new THREE.Mesh(rim.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true })); rimMesh.castShadow = true; W.add(rimMesh);
    W.add(new THREE.Mesh(rimGlow.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false })));
    const wp = glowPoints(wpts, { twinkle: 0.35, fogNear: 100, fogFar: 600, name: 'wheelBulbs' }); W.add(wp);
    updaters.push((dt, t, cam) => wp.update(dt, t, cam));
    // A-frame legs (static)
    for (const z of [-2.2, 2.2]) for (const sg of [-1, 1]) {
      const top = right.clone().multiplyScalar(0).add(new THREE.Vector3(at[0], hubY, at[1])).addScaledVector(axis, z);
      const foot = new THREE.Vector3(at[0], g0 - 0.5, at[1]).addScaledVector(axis, z * 1.9).addScaledVector(right, sg * R * 0.62);
      lit.tube(foot, top, 0.42, 0.3, 6, 0x4a5290);
      lit.box(2.2, 0.6, 2.2, 0x2b3050, { x: foot.x, y: g0 + 0.1, z: foot.z, ry: yaw });
    }
    lit.tube(new THREE.Vector3(at[0], hubY, at[1]).addScaledVector(axis, -2.4), new THREE.Vector3(at[0], hubY, at[1]).addScaledVector(axis, 2.4), 0.5, 0.5, 6, 0x2b3050);
    for (const sg of [-1, 1]) lit.tube(new THREE.Vector3(at[0], g0 - 0.5, at[1]).addScaledVector(axis, -4.2).addScaledVector(right, sg * R * 0.62), new THREE.Vector3(at[0], g0 - 0.5, at[1]).addScaledVector(axis, 4.2).addScaledVector(right, sg * R * 0.62), 0.25, 0.25, 4, 0x3a4272);
    // gondolas (instanced, hang vertically)
    const gm = new Mesher(), gg = new Mesher();
    gm.box(2.2, 1.5, 1.7, 0xff4fa8, { y: -1.35 }); gm.box(2.5, 0.25, 2.0, 0xfff0f6, { y: -0.5 }); gm.cone(1.45, 0.7, 4, 0x3ae8ff, { y: -0.1, ry: Math.PI / 4 });
    gm.tube({ x: 0, y: 0, z: 0 }, { x: 0, y: -0.7, z: 0 }, 0.06, 0.06, 3, 0x2b3050);
    gg.box(1.8, 0.7, 1.74, 0xffe9a8, { y: -1.3 });
    const NG = 16, gMesh = new THREE.InstancedMesh(gm.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }), NG);
    const gGlow = new THREE.InstancedMesh(gg.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false }), NG);
    gMesh.frustumCulled = false; gGlow.frustumCulled = false; gMesh.castShadow = true; group.add(gMesh, gGlow);
    const m4 = new THREE.Matrix4(), q = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), yaw), col = new THREE.Color();
    for (let i = 0; i < NG; i++) { col.set(NEON[i % 4]).lerp(new THREE.Color(0xffffff), 0.15); gMesh.setColorAt(i, col); }
    const hub = new THREE.Vector3(at[0], hubY, at[1]);
    updaters.push((dt, t) => {
      const rot = t * rpm; W.rotation.z = rot;
      for (let i = 0; i < NG; i++) {
        const a = rot + (i / NG) * Math.PI * 2;
        const p = hub.clone().addScaledVector(right, Math.cos(a) * R).addScaledVector(new THREE.Vector3(0, 1, 0), Math.sin(a) * R);
        m4.compose(p, q, new THREE.Vector3(1, 1, 1)); gMesh.setMatrixAt(i, m4); gGlow.setMatrixAt(i, m4);
      }
      gMesh.instanceMatrix.needsUpdate = true; gGlow.instanceMatrix.needsUpdate = true;
    });
    halos.push({ x: at[0], y: hubY, z: at[1], color: 0xff4fa8, size: 16, phase: 0 });
  }

  // ---------------------------------------------------------------- carousel
  if (D.carousel) {
    const [cx, cz] = D.carousel.at, g0 = hAt(cx, cz), R = D.carousel.r ?? 7.5;
    lit.cyl(R, R + 0.4, 0.9, 16, 0x3a4170, { x: cx, y: g0 + 0.45, z: cz });
    glow.cyl(R + 0.05, R + 0.05, 0.14, 16, 0xff4fa8, { x: cx, y: g0 + 0.95, z: cz });
    const C = new THREE.Group(); C.position.set(cx, g0, cz); group.add(C);
    const top = new Mesher(), topGlow = new Mesher(), cpts = [];
    top.cyl(0.55, 0.55, 6.6, 8, 0xe9d8ff, { y: 3.6 });
    for (let k = 0; k < 16; k++) {
      const a0 = (k / 16) * Math.PI * 2, a1 = ((k + 1) / 16) * Math.PI * 2, c = k & 1 ? 0xff4fa8 : 0xfff0f6;
      const p0 = { x: Math.cos(a0) * (R + 0.6), y: 6.4, z: Math.sin(a0) * (R + 0.6) }, p1 = { x: Math.cos(a1) * (R + 0.6), y: 6.4, z: Math.sin(a1) * (R + 0.6) };
      top.tri({ x: 0, y: 8.9, z: 0 }, p1, p0, c);
      top.tri(p0, p1, { x: p0.x, y: 5.9, z: p0.z }, c); top.tri(p1, { x: p1.x, y: 5.9, z: p1.z }, { x: p0.x, y: 5.9, z: p0.z }, c);
      topGlow.add(new THREE.IcosahedronGeometry(1, 0), { x: Math.cos(a0) * (R + 0.7), y: 5.85, z: Math.sin(a0) * (R + 0.7), s: 0.22 }, k & 1 ? 0xffe066 : 0x3ae8ff);
      cpts.push({ x: Math.cos(a0) * (R + 0.7), y: 5.85, z: Math.sin(a0) * (R + 0.7), color: k & 1 ? 0xffe066 : 0x3ae8ff, size: 1.8, phase: k / 16 });
    }
    top.cone(0.4, 1.4, 6, 0xffd23f, { y: 9.3 });
    top.cyl(R + 0.5, R + 0.5, 0.3, 16, 0x6a4fa8, { y: 5.5 });
    for (let k = 0; k < 8; k++) {      // poles + horses
      const a = (k / 8) * Math.PI * 2, x = Math.cos(a) * (R - 1.7), z = Math.sin(a) * (R - 1.7), yaw = -a, hy = 1.9 + (k % 2) * 0.5;
      top.tube({ x, y: 1.0, z }, { x, y: 5.6, z }, 0.07, 0.07, 4, 0xffd23f);
      const hc = [0xfff0f6, 0xff9ad0, 0x9fe8ff, 0xffe9a8][k % 4];
      top.box(0.45, 0.7, 1.5, hc, { x, y: hy + 0.9, z, ry: yaw + Math.PI / 2 });
      top.box(0.35, 0.8, 0.45, hc, { x: x + Math.cos(a + Math.PI / 2) * 0.8, y: hy + 1.45, z: z + Math.sin(a + Math.PI / 2) * 0.8, ry: yaw + Math.PI / 2 });
      top.box(0.3, 0.3, 0.5, hc, { x: x + Math.cos(a + Math.PI / 2) * 1.15, y: hy + 1.75, z: z + Math.sin(a + Math.PI / 2) * 1.15, ry: yaw + Math.PI / 2 });
      for (const lz of [-0.55, 0.55]) top.box(0.18, 0.7, 0.2, hc, { x: x + Math.cos(a + Math.PI / 2) * lz, y: hy + 0.4, z: z + Math.sin(a + Math.PI / 2) * lz, ry: yaw });
    }
    const cm = new THREE.Mesh(top.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true })); cm.castShadow = true; C.add(cm);
    C.add(new THREE.Mesh(topGlow.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false })));
    const cp = glowPoints(cpts, { twinkle: 0.3, name: 'carouselBulbs' }); C.add(cp); updaters.push((dt, t, cam) => cp.update(dt, t, cam));
    updaters.push((dt, t) => { C.rotation.y = t * 0.5; });
    halos.push({ x: cx, y: g0 + 6.6, z: cz, color: 0xff7ad0, size: 12, phase: 0.6 });
  }

  // ---------------------------------------------------------------- roller coaster silhouette
  if (D.coaster) {
    const { at: [x0, z0], len = 150, h = 26, yaw = 0 } = D.coaster;
    const g0 = hAt(x0, z0), cy = Math.cos(yaw), sy = Math.sin(yaw);
    const loc = (u, v, y) => new THREE.Vector3(x0 + cy * u - sy * v, g0 + y, z0 + sy * u + cy * v);
    const ptsC = [];
    const prof = [[0, 7], [14, 9], [30, h], [46, h + 2], [56, 8], [70, 6], [84, 22], [100, 12], [112, 20], [126, 7], [140, 10], [len, 7]];
    prof.forEach(([u, y], i) => ptsC.push(loc(u, Math.sin(i * 1.3) * 6, y)));
    const curve = new THREE.CatmullRomCurve3(ptsC, false, 'centripetal');
    const CM = new Mesher(), CG = new Mesher();
    const n = Math.round(curve.getLength() / 2.2), pl = [], pr = [];
    for (let i = 0; i <= n; i++) {
      const u = i / n, p = curve.getPoint(u), tg = curve.getTangent(u), side = new THREE.Vector3(-tg.z, 0, tg.x).normalize();
      pl.push(p.clone().addScaledVector(side, -0.8)); pr.push(p.clone().addScaledVector(side, 0.8));
      if (i % 2 === 0) CM.box(2.0, 0.14, 0.34, 0x5160b8, { x: p.x, y: p.y - 0.15, z: p.z, ry: Math.atan2(side.x, side.z) });
      if (i % 5 === 0 && p.y > g0 + 3) {   // lattice supports
        const base = { x: p.x, y: g0 - 0.5, z: p.z };
        for (const sd of [-0.9, 0.9]) CM.tube({ x: base.x + side.x * sd * 1.6, y: base.y, z: base.z + side.z * sd * 1.6 }, { x: p.x + side.x * sd * 0.8, y: p.y - 0.2, z: p.z + side.z * sd * 0.8 }, 0.2, 0.15, 4, 0x5a6ad0);
        if ((i / 5) % 2 === 0) CM.tube({ x: base.x - side.x * 1.4, y: base.y + (p.y - g0) * 0.35, z: base.z - side.z * 1.4 }, { x: base.x + side.x * 1.4, y: base.y + (p.y - g0) * 0.7, z: base.z + side.z * 1.4 }, 0.08, 0.08, 3, 0x5a6ad0);
      }
      if (i % 2 === 0) halos.push({ x: p.x, y: p.y + 0.5, z: p.z, color: i % 4 === 0 ? 0xffe9a8 : 0x3ae8ff, size: 2.1, phase: i * 0.13 });
    }
    for (let i = 0; i < n; i++) { CM.tube(pl[i], pl[i + 1], 0.16, 0.16, 3, 0x7f8fe8); CM.tube(pr[i], pr[i + 1], 0.16, 0.16, 3, 0x7f8fe8); }
    // station
    CM.box(14, 5, 8, 0x2b3050, { x: loc(2, 0, 0).x, y: g0 + 2.5, z: loc(2, 0, 0).z, ry: -yaw });
    CG.box(12, 1.2, 0.1, 0xff4fa8, { x: loc(2, 4.1, 0).x, y: g0 + 4.2, z: loc(2, 4.1, 0).z, ry: -yaw });
    const cmM = new THREE.Mesh(CM.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true })); cmM.castShadow = true; cmM.name = 'coaster'; group.add(cmM);
    group.add(new THREE.Mesh(CG.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false })));
    // lit train
    const cars = new THREE.InstancedMesh(new THREE.BoxGeometry(1.6, 0.8, 2.4), new THREE.MeshBasicMaterial({ color: 0xffd9a0, toneMapped: false }), 4);
    cars.frustumCulled = false; group.add(cars);
    const mm = new THREE.Matrix4(), qq = new THREE.Quaternion(), up = new THREE.Vector3(0, 1, 0), v3 = new THREE.Vector3();
    updaters.push((dt, t) => {
      const base = (t * 0.035) % 1;
      for (let i = 0; i < 4; i++) {
        const u = Math.min(0.999, Math.max(0, base - i * 0.006));
        const p = curve.getPoint(u), tg = curve.getTangent(u);
        qq.setFromUnitVectors(new THREE.Vector3(0, 0, 1), tg);
        v3.copy(p); v3.y += 0.6; mm.compose(v3, qq, new THREE.Vector3(1, 1, 1)); cars.setMatrixAt(i, mm);
      }
      cars.instanceMatrix.needsUpdate = true;
    });
  }

  // ---------------------------------------------------------------- moored boats + reflections
  const reflect = [];
  for (const b of D.boats || []) {
    const [x, z] = b.at, yaw = b.yaw ?? 0;
    lit.box(7, 1.2, 2.4, 0x3a4170, { x, y: 0.15, z, ry: yaw }); lit.box(6.4, 0.3, 2.6, 0xf0f4ff, { x, y: 0.85, z, ry: yaw });
    lit.box(2.6, 1.3, 1.8, 0x5a4f9a, { x: x + Math.cos(yaw) * -0.6, y: 1.7, z: z - Math.sin(yaw) * -0.6, ry: yaw });
    lit.tube({ x, y: 0.8, z }, { x, y: 8.4, z }, 0.1, 0.07, 4, 0x2b3050);
    glow.add(new THREE.IcosahedronGeometry(1, 1), { x: x + Math.cos(yaw) * 3.6, y: 1.9, z: z - Math.sin(yaw) * 3.6, s: 0.3 }, 0xff5a5a);
    glow.add(new THREE.IcosahedronGeometry(1, 1), { x, y: 8.6, z, s: 0.32 }, 0xfff0b8);
    for (let k = 0; k < 7; k++) { const t = -3 + k; glow.add(new THREE.IcosahedronGeometry(1, 0), { x: x + Math.cos(yaw) * t * 1.0, y: 2.2 - Math.abs(t) * 0.1, z: z - Math.sin(yaw) * t, s: 0.16 }, NEON[k % 6]); }
    halos.push({ x: x + Math.cos(yaw) * 3.6, y: 1.9, z: z - Math.sin(yaw) * 3.6, color: 0xff5a5a, size: 2.6, phase: 1 }, { x, y: 8.6, z, color: 0xfff0b8, size: 3.4, phase: 2 });
    reflect.push({ x, z: z + 9, len: 12, w: 3, color: 0xfff0b8 });
  }

  // ---------------------------------------------------------------- lighthouse
  if (D.lighthouse) {
    const [x, z] = D.lighthouse.at, g0 = hAt(x, z), Hh = 26;
    for (let i = 0; i < 6; i++) lit.cyl(2.7 - 1.2 * (i + 1) / 6, 2.7 - 1.2 * i / 6, Hh / 6, 10, i & 1 ? 0xf4f6ff : 0xff5a6a, { x, y: g0 + (i + 0.5) * Hh / 6, z });
    lit.cyl(2.2, 1.8, 0.6, 10, 0x2b3050, { x, y: g0 + Hh + 0.3, z }); lit.cone(1.9, 1.6, 10, 0xff5a6a, { x, y: g0 + Hh + 3.1, z }); lit.box(5, 1.2, 5, 0x4a5290, { x, y: g0 + 0.6, z });
    glow.cyl(1.2, 1.2, 1.7, 10, 0xfff3b8, { x, y: g0 + Hh + 1.45, z });
    halos.push({ x, y: g0 + Hh + 1.45, z, color: 0xfff3b8, size: 12, phase: 0 });
    const bm = new THREE.ShaderMaterial({
      uniforms: {}, transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false, toneMapped: false,
      vertexShader: 'varying vec2 vUv; varying vec3 vN; varying vec3 vV; void main(){ vUv = uv; vN = normalize(normalMatrix * normal); vec4 mv = modelViewMatrix * vec4(position, 1.0); vV = normalize(-mv.xyz); gl_Position = projectionMatrix * mv; }',
      fragmentShader: 'varying vec2 vUv; varying vec3 vN; varying vec3 vV; void main(){ float f = pow(abs(dot(normalize(vN), normalize(vV))), 1.6); float a = f * pow(1.0 - vUv.y, 1.3) * smoothstep(0.0, 0.04, vUv.y); gl_FragColor = vec4(vec3(1.0, 0.95, 0.72) * a * 0.16, 1.0); }',
    });
    const beam = new THREE.Group(); beam.position.set(x, g0 + Hh + 1.45, z);
    for (let k = 0; k < 2; k++) {
      const pivot = new THREE.Group(); pivot.rotation.y = k * Math.PI;
      const cg = new THREE.CylinderGeometry(13, 0.6, 190, 16, 1, true);       // along +y, wide end at the top
      cg.translate(0, 95, 0); cg.rotateZ(-Math.PI / 2);                       // now along +x, wide end far away
      cg.rotateX(0);
      pivot.add(new THREE.Mesh(cg, bm)); beam.add(pivot);
    }
    beam.frustumCulled = false; group.add(beam); updaters.push((dt, t) => { beam.rotation.y = t * 0.45; });
  }

  // ---------------------------------------------------------------- merged lit / glow meshes
  const litMesh = new THREE.Mesh(lit.build(), new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true }));
  litMesh.castShadow = true; litMesh.receiveShadow = true; litMesh.name = 'funfairLit'; group.add(litMesh);
  if (glow.triangles) { const gm = new THREE.Mesh(glow.build(), new THREE.MeshBasicMaterial({ vertexColors: true, toneMapped: false })); gm.name = 'funfairGlow'; group.add(gm); }
  addPts(halos, { twinkle: 0.1, fogNear: 100, fogFar: 560, name: 'halos' });

  // ---------------------------------------------------------------- sea: moon glitter, light reflections
  {
    const coast = D.coastZ ?? 130, glitter = [];
    const dirx = -md.x, dirz = -md.z, hl = Math.hypot(dirx, dirz) || 1;     // glitter path runs from the shore toward the moon azimuth
    const mx = md.x / Math.hypot(md.x, md.z), mz = md.z / Math.hypot(md.x, md.z);
    for (let k = 0; k < 220; k++) {
      const d = 18 + Math.pow(rng(), 0.8) * 420, wdt = 3 + d * 0.05;
      const px = (D.moonX ?? 20) + mx * d + (-mz) * (rng() - 0.5) * 2 * wdt, pz = coast + 6 + mz * d + mx * (rng() - 0.5) * 2 * wdt;
      glitter.push({ x: px, y: 0.15, z: pz, color: 0xcfdcff, size: 0.9 + rng() * 1.2, phase: rng() });
    }
    addPts(glitter, { twinkle: 0.9, fogNear: 200, fogFar: 700, name: 'moonGlitter' });
    // vertical streaks of the lamps / wheel on the water
    const lampX = []; for (let s = 0; s < 250; s += 14) { const fr = track.frameAt(s, new Frame()); lampX.push(fr.pos.x); }
    lampX.forEach((x, i) => reflect.push({ x, z: coast + 5 + (i % 3) * 2, len: 9, w: 1.4, color: WARM }));
    if (D.wheel) { const [wx] = D.wheel.at; for (let k = -3; k <= 3; k++) reflect.push({ x: wx + k * 7, z: coast + 8 + Math.abs(k) * 1.5, len: 22, w: 1.8, color: NEON[(k + 3) % 4] }); }
    for (const b of D.reflectExtra || []) reflect.push(b);
    if (reflect.length) {
      const g = new THREE.PlaneGeometry(1, 1); g.rotateX(-Math.PI / 2);
      const mat = new THREE.MeshBasicMaterial({ map: streakTexture(), transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, toneMapped: false, opacity: 0.8 });
      const im = new THREE.InstancedMesh(g, mat, reflect.length);
      const m4 = new THREE.Matrix4(), c = new THREE.Color();
      reflect.forEach((r, i) => { m4.compose(new THREE.Vector3(r.x, 0.12, r.z + r.len / 2), new THREE.Quaternion(), new THREE.Vector3(r.w, 1, r.len)); im.setMatrixAt(i, m4); im.setColorAt(i, c.set(r.color)); });
      im.frustumCulled = false; im.renderOrder = 4; im.name = 'reflections'; group.add(im);
      updaters.push((dt, t) => { mat.opacity = 0.62 + 0.18 * Math.sin(t * 1.7); });
    }
  }

  // ---------------------------------------------------------------- fireworks over the sea and the park
  {
    const pal = [[0xff4fa8, 0xffd23f], [0x3ae8ff, 0xffffff], [0x8a6bff, 0xff4fa8], [0x6dff9c, 0xffd23f], [0xffb02e, 0xff4f4f], [0xffffff, 0x7fc8ff]];
    const kinds = ['sphere', 'ring', 'willow', 'palm', 'sphere', 'ring'];
    const bursts = [];
    (D.fireworks || []).forEach((f, i) => {
      const c = pal[i % pal.length];
      bursts.push({ x: f[0], y: f[1], z: f[2], color: c[0], color2: c[1], t0: (i * 2.3) % 13, period: 11 + (i % 4), count: 80, speed: 105 + (i % 3) * 10, kind: kinds[i % kinds.length], size: 3.4, life: 2.8 });
    });
    if (bursts.length) { const fw = fireworks(bursts, { seed: 5 }); group.add(fw); updaters.push((dt, t, cam) => fw.update(dt, t)); }
  }

  // ---------------------------------------------------------------- one warm dynamic light that follows the camera focus
  if (D.followLight !== false) {
    const L = new THREE.PointLight(0xffa860, D.followLightIntensity ?? 160, 46, 2);
    group.add(L);
    updaters.push((dt, t, cam, focus) => { if (focus) L.position.set(focus.x, focus.y + 6.5, focus.z); });
  }
  return updaters;
}
