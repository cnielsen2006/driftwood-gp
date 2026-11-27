// Live 3D backdrop for the menus, drawn on the game canvas whenever no race is running.
//   backdrop.show('diorama' | 'podium')       diorama: kart on a turntable on a little beach island; podium: top-3 ceremony
//   backdrop.setKart(kartId, driverId)        swaps the turntable kart (pop animation)
//   backdrop.setPodium([{ kartId, driverId, place }])
//   backdrop.setView({ x, y, zoom, focus })   where the hero sits on screen (0..1 fractions), zoom, 'kart' | 'driver'
//   backdrop.update(dt) / render(renderer) / resize(w, h) / setShadows(on)
import * as THREE from 'three';
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js';
import { buildKartModel } from '../../kart/kartModel.js';
import { kartById } from '../../data/karts.js';
import { driverById } from '../../data/drivers.js';

const lamb = (color, extra) => new THREE.MeshLambertMaterial({ color, ...(extra || {}) });
const rnd = (seed) => () => (seed = (seed * 16807) % 2147483647) / 2147483647;

/** Merge every plain mesh under `group` that shares a look (material colour / side / map) into one mesh: fewer draw calls for static dressing. */
function bake(group, skip = () => false) {
  group.updateMatrixWorld(true);
  const inv = new THREE.Matrix4().copy(group.matrixWorld).invert(), buckets = new Map(), gone = [], rel = new THREE.Matrix4();
  group.traverse(o => {
    if (!o.isMesh || skip(o) || Array.isArray(o.material)) return;
    const m = o.material, key = [m.type, m.color && m.color.getHex(), m.side, m.map && m.map.uuid, o.castShadow ? 1 : 0].join('|');
    let b = buckets.get(key); if (!b) buckets.set(key, (b = { mat: m, geos: [], cast: o.castShadow }));
    const g = (o.geometry.index ? o.geometry.toNonIndexed() : o.geometry.clone());
    g.applyMatrix4(rel.multiplyMatrices(inv, o.matrixWorld));
    for (const n of Object.keys(g.attributes)) if (!(n === 'position' || n === 'normal' || (n === 'uv' && m.map))) g.deleteAttribute(n);
    b.geos.push(g); gone.push(o);
  });
  for (const o of gone) o.removeFromParent();
  for (const b of buckets.values()) { const mesh = new THREE.Mesh(mergeGeometries(b.geos, false), b.mat); mesh.castShadow = b.cast; group.add(mesh); }
  return group;
}

function skyDome() {
  const g = new THREE.SphereGeometry(300, 24, 16);
  const pos = g.attributes.position, col = new Float32Array(pos.count * 3), c = new THREE.Color();
  const stops = [[-1, 0x2fa3c4], [-0.05, 0x7ad6ea], [0.0, 0xe9fbff], [0.18, 0xb4e7fa], [0.55, 0x6cc0ee], [1, 0x3f93e0]];
  for (let i = 0; i < pos.count; i++) {
    const y = pos.getY(i) / 300;
    let a = stops[0], b = stops[stops.length - 1];
    for (let k = 0; k < stops.length - 1; k++) if (y >= stops[k][0] && y <= stops[k + 1][0]) { a = stops[k]; b = stops[k + 1]; break; }
    const t = (y - a[0]) / (b[0] - a[0] || 1);
    c.setHex(a[1]).lerp(new THREE.Color(b[1]), Math.min(1, Math.max(0, t)));
    col.set([c.r, c.g, c.b], i * 3);
  }
  g.setAttribute('color', new THREE.BufferAttribute(col, 3));
  return new THREE.Mesh(g, new THREE.MeshBasicMaterial({ vertexColors: true, side: THREE.BackSide, fog: false, depthWrite: false }));
}

function radialSprite(inner, outer, size) {
  const cv = document.createElement('canvas'); cv.width = cv.height = 128;
  const c = cv.getContext('2d'), g = c.createRadialGradient(64, 64, 4, 64, 64, 62);
  g.addColorStop(0, inner); g.addColorStop(0.35, outer); g.addColorStop(1, 'rgba(255,255,255,0)');
  c.fillStyle = g; c.fillRect(0, 0, 128, 128);
  const tex = new THREE.CanvasTexture(cv); tex.colorSpace = THREE.SRGBColorSpace;
  const s = new THREE.Sprite(new THREE.SpriteMaterial({ map: tex, transparent: true, depthWrite: false, fog: false }));
  s.scale.setScalar(size); return s;
}

function plankTexture() {
  const cv = document.createElement('canvas'); cv.width = cv.height = 256;
  const c = cv.getContext('2d'), R = rnd(7);
  c.fillStyle = '#b98f5a'; c.fillRect(0, 0, 256, 256);
  const n = 8;
  for (let i = 0; i < n; i++) {
    const y = i * 256 / n, shade = 0.9 + R() * 0.18;
    c.fillStyle = `rgb(${(185 * shade) | 0},${(143 * shade) | 0},${(90 * shade) | 0})`; c.fillRect(0, y + 2, 256, 256 / n - 4);
    c.strokeStyle = 'rgba(90,55,25,.35)'; c.lineWidth = 1.5;
    for (let k = 0; k < 3; k++) { c.beginPath(); const yy = y + 6 + R() * (256 / n - 12); c.moveTo(0, yy); c.bezierCurveTo(80, yy + R() * 4 - 2, 170, yy + R() * 4 - 2, 256, yy); c.stroke(); }
    c.fillStyle = '#5a3a1c'; c.fillRect(0, y, 256, 3);
    c.fillStyle = '#7a5530'; c.beginPath(); c.arc(20 + R() * 20, y + 256 / n / 2, 2.4, 0, 7); c.arc(236 - R() * 20, y + 256 / n / 2, 2.4, 0, 7); c.fill();
  }
  const t = new THREE.CanvasTexture(cv); t.colorSpace = THREE.SRGBColorSpace; t.anisotropy = 4; return t;
}

function stripeTexture(a, b, n = 8) {
  const cv = document.createElement('canvas'); cv.width = 256; cv.height = 8;
  const c = cv.getContext('2d');
  for (let i = 0; i < n; i++) { c.fillStyle = i % 2 ? b : a; c.fillRect(i * 256 / n, 0, 256 / n + 1, 8); }
  const t = new THREE.CanvasTexture(cv); t.colorSpace = THREE.SRGBColorSpace; return t;
}

function leafGeometry(len = 3.4, w = 0.9, droop = 1.3) {
  const g = new THREE.PlaneGeometry(w, len, 2, 8);
  const p = g.attributes.position;
  for (let i = 0; i < p.count; i++) {
    const t = (p.getY(i) + len / 2) / len;                    // 0 base .. 1 tip
    const x = p.getX(i) * Math.sin(Math.PI * Math.min(1, t * 0.9 + 0.1)) * 1.1;
    p.setXYZ(i, x, t * len, -t * t * droop - Math.abs(p.getX(i)) * 0.4);
  }
  g.rotateX(0); g.computeVertexNormals(); return g;
}

function makePalm(scale = 1, lean = 0.2) {
  const g = new THREE.Group(), trunkMat = lamb(0xa0703c), top = new THREE.Vector3();
  const segs = 7, H = 5.2;
  let prev = new THREE.Vector3(0, 0, 0);
  for (let i = 0; i < segs; i++) {
    const t = (i + 1) / segs, next = new THREE.Vector3(lean * t * t * H, H * t, 0);
    const len = prev.distanceTo(next), r0 = 0.3 - i * 0.02, r1 = 0.3 - (i + 1) * 0.02;
    const m = new THREE.Mesh(new THREE.CylinderGeometry(r1, r0, len, 7), i % 2 ? lamb(0x8a5a2e) : trunkMat);
    m.position.copy(prev).add(next).multiplyScalar(0.5);
    m.rotation.z = -Math.atan2(next.x - prev.x, next.y - prev.y);
    m.castShadow = true; g.add(m); prev = next;
  }
  top.copy(prev);
  const greens = [0x3e9c45, 0x2f8a3c, 0x57b24b], leafG = leafGeometry();
  for (let k = 0; k < 9; k++) {
    const m = new THREE.Mesh(leafG, lamb(greens[k % 3], { side: THREE.DoubleSide }));
    m.position.copy(top); m.position.y += 0.1;
    m.rotation.set(Math.PI / 2 - 0.35 - (k % 2) * 0.25, 0, 0, 'YXZ'); m.rotation.y = (k / 9) * Math.PI * 2;
    m.castShadow = true; g.add(m);
  }
  for (let k = 0; k < 3; k++) { const c = new THREE.Mesh(new THREE.SphereGeometry(0.22, 8, 6), lamb(0x6b4423)); c.position.set(top.x + Math.cos(k * 2.1) * 0.28, top.y - 0.15, Math.sin(k * 2.1) * 0.28); g.add(c); }
  g.scale.setScalar(scale);
  return g;
}

function makeUmbrella() {
  const g = new THREE.Group();
  const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 2.6, 6), lamb(0xf2efe6)); pole.position.y = 1.3; g.add(pole);
  const cone = new THREE.Mesh(new THREE.ConeGeometry(1.35, 0.7, 12, 1, true), new THREE.MeshLambertMaterial({ map: stripeTexture('#ff5a4f', '#fff7e0', 12), side: THREE.DoubleSide }));
  cone.position.y = 2.55; cone.castShadow = true; g.add(cone);
  const knob = new THREE.Mesh(new THREE.SphereGeometry(0.09, 8, 6), lamb(0xffd60a)); knob.position.y = 2.93; g.add(knob);
  g.rotation.z = 0.12; return g;
}

function makeCrab() {
  const g = new THREE.Group(), red = lamb(0xe63946);
  const body = new THREE.Mesh(new THREE.SphereGeometry(0.28, 10, 8), red); body.scale.set(1.2, 0.62, 0.9); body.position.y = 0.22; body.castShadow = true; g.add(body);
  for (const s of [-1, 1]) {
    const claw = new THREE.Mesh(new THREE.SphereGeometry(0.12, 8, 6), red); claw.position.set(s * 0.42, 0.34, 0.22); claw.scale.set(1.2, 0.9, 1); g.add(claw);
    const arm = new THREE.Mesh(new THREE.CylinderGeometry(0.03, 0.03, 0.22, 5), red); arm.position.set(s * 0.33, 0.28, 0.12); arm.rotation.z = s * 1.0; g.add(arm);
    const eye = new THREE.Mesh(new THREE.SphereGeometry(0.055, 6, 5), lamb(0xffffff)); eye.position.set(s * 0.1, 0.45, 0.22); g.add(eye);
    const stalk = new THREE.Mesh(new THREE.CylinderGeometry(0.02, 0.02, 0.14, 4), red); stalk.position.set(s * 0.1, 0.36, 0.22); g.add(stalk);
    const pupil = new THREE.Mesh(new THREE.SphereGeometry(0.03, 5, 4), lamb(0x10243a)); pupil.position.set(s * 0.1, 0.46, 0.27); g.add(pupil);
    for (let k = 0; k < 3; k++) { const leg = new THREE.Mesh(new THREE.CylinderGeometry(0.018, 0.018, 0.3, 4), red); leg.position.set(s * 0.34, 0.12, -0.05 - k * 0.1); leg.rotation.z = s * 0.9; g.add(leg); }
  }
  return g;
}

function makeGull() {
  const g = new THREE.Group(), white = new THREE.MeshBasicMaterial({ color: 0xffffff, side: THREE.DoubleSide });
  const body = new THREE.Mesh(new THREE.SphereGeometry(0.16, 6, 5), white); body.scale.set(0.7, 0.6, 1.4); g.add(body);
  const wingG = new THREE.PlaneGeometry(0.9, 0.28, 1, 1); wingG.translate(0.45, 0, 0);
  const wl = new THREE.Mesh(wingG, white), wr = new THREE.Mesh(wingG, white); wr.rotation.y = Math.PI;
  wl.rotation.x = wr.rotation.x = -Math.PI / 2; g.add(wl, wr); g.userData = { wl, wr };
  const beak = new THREE.Mesh(new THREE.ConeGeometry(0.04, 0.12, 4), new THREE.MeshBasicMaterial({ color: 0xffb703 })); beak.rotation.x = Math.PI / 2; beak.position.z = 0.26; g.add(beak);
  return g;
}

export class Backdrop {
  constructor(game) {
    this.game = game; this.t = 0; this.mode = 'diorama';
    const scene = this.scene = new THREE.Scene();
    scene.fog = new THREE.Fog(0xc9f1fb, 38, 120);
    scene.add(skyDome());
    this.camera = new THREE.PerspectiveCamera(34, window.innerWidth / window.innerHeight, 0.1, 600);
    this.W = window.innerWidth; this.H = window.innerHeight;

    scene.add(new THREE.HemisphereLight(0xdff3ff, 0xf3d9a2, 1.25));
    const sun = this.sun = new THREE.DirectionalLight(0xfff0d0, 2.4);
    sun.position.set(-7, 11, 8); sun.castShadow = true;
    sun.shadow.mapSize.set(1024, 1024);
    Object.assign(sun.shadow.camera, { left: -9, right: 9, top: 9, bottom: -9, near: 1, far: 40 });
    sun.shadow.bias = -0.0006; sun.shadow.normalBias = 0.03;
    scene.add(sun, sun.target);
    const glow = radialSprite('rgba(255,252,225,1)', 'rgba(255,230,140,.55)', 70); glow.position.set(-60, 52, -150); scene.add(glow);

    this.podiumSlots = [];
    this._buildWorld();
    this.hero = new THREE.Group(); this.hero.position.y = 0.76; this.turn.add(this.hero);
    this.heroModel = null; this.pop = 1; this.heroSpin = 0;
    this.view = { x: 0.5, y: 0.5, zoom: 1, focus: 'kart' };
    this.cur = { x: 0.5, y: 0.5, zoom: 1, ty: 1.0, yaw: 0 };
    this.kartKey = ''; this.slot = null; this.heroOn = true;
  }

  _buildWorld() {
    const scene = this.scene, R = rnd(11);
    // water
    const water = new THREE.Mesh(new THREE.CircleGeometry(220, 48), new THREE.MeshStandardMaterial({ color: 0x19b4d4, roughness: 0.32, metalness: 0.05 }));
    water.rotation.x = -Math.PI / 2; water.position.y = -0.3; water.receiveShadow = true; scene.add(water);
    this.ripples = [];
    for (let i = 0; i < 4; i++) {
      const m = new THREE.Mesh(new THREE.RingGeometry(6.6, 7.1, 56), new THREE.MeshBasicMaterial({ color: 0xffffff, transparent: true, opacity: 0.5, depthWrite: false, side: THREE.DoubleSide }));
      m.rotation.x = -Math.PI / 2; m.position.y = -0.27; scene.add(m); this.ripples.push({ m, off: i / 4 });
    }
    // island (lathe with vertex colours: dry sand -> wet sand at the shore)
    const prof = [[0.001, 0.55], [4.4, 0.55], [5.3, 0.46], [6.1, 0.18], [6.8, -0.12], [7.3, -0.4]].map(p => new THREE.Vector2(p[0], p[1]));
    const ig = new THREE.LatheGeometry(prof, 56);
    const ip = ig.attributes.position, ic = new Float32Array(ip.count * 3), c = new THREE.Color();
    for (let i = 0; i < ip.count; i++) {
      const r = Math.hypot(ip.getX(i), ip.getZ(i));
      c.setHex(0xf6dc96); if (r > 5.2) c.lerp(new THREE.Color(0xd9b46c), Math.min(1, (r - 5.2) / 1.4));
      ic.set([c.r, c.g, c.b], i * 3);
    }
    ig.setAttribute('color', new THREE.BufferAttribute(ic, 3));
    const island = new THREE.Mesh(ig, new THREE.MeshLambertMaterial({ vertexColors: true })); island.receiveShadow = true; scene.add(island);
    this.island = island;
    // turntable
    this.turn = new THREE.Group(); this.turn.position.y = 0.55; scene.add(this.turn);
    const tt = new THREE.Mesh(new THREE.CylinderGeometry(2.05, 2.2, 0.22, 40), [lamb(0x8a5a2e), new THREE.MeshLambertMaterial({ map: plankTexture() }), lamb(0x8a5a2e)]);
    tt.position.y = 0.11; tt.receiveShadow = true; tt.castShadow = true; this.turn.add(tt);
    const rim = new THREE.Mesh(new THREE.TorusGeometry(2.08, 0.07, 6, 48), lamb(0xffd60a)); rim.rotation.x = Math.PI / 2; rim.position.y = 0.22; this.turn.add(rim);
    this.ttMesh = tt;
    // dressing
    const palmA = makePalm(1.15, 0.22); palmA.position.set(-5.2, 0.4, -3.4); palmA.rotation.y = 0.4; scene.add(bake(palmA));
    const palmB = makePalm(0.95, -0.2); palmB.position.set(3.4, 0.35, -6.2); palmB.rotation.y = 2.2; scene.add(bake(palmB));
    const palmC = makePalm(0.7, 0.18); palmC.position.set(-6.2, 0.2, 2.2); palmC.rotation.y = 1.1; scene.add(bake(palmC));
    const umb = makeUmbrella(); umb.position.set(-5.6, 0.35, -0.4); scene.add(bake(umb));
    const towel = new THREE.Mesh(new THREE.BoxGeometry(1.5, 0.04, 0.8), new THREE.MeshLambertMaterial({ map: stripeTexture('#16b8d9', '#ffffff', 6) })); towel.position.set(-2.6, 0.57, 4.3); towel.rotation.y = -0.4; towel.receiveShadow = true; scene.add(towel);
    const ball = new THREE.Mesh(new THREE.SphereGeometry(0.34, 14, 10), new THREE.MeshLambertMaterial({ map: stripeTexture('#ffd60a', '#ff5a4f', 8) })); ball.position.set(-4.4, 0.88, 3.4); ball.castShadow = true; scene.add(ball); this.ball = ball;
    const board = new THREE.Mesh(new THREE.BoxGeometry(0.34, 2.2, 0.08), lamb(0x16b8d9)); board.position.set(-3.9, 1.5, -3.3); board.rotation.set(0.12, 0.5, -0.22); board.castShadow = true; scene.add(board);
    const stripe = new THREE.Mesh(new THREE.BoxGeometry(0.1, 2.0, 0.09), lamb(0xffd60a)); stripe.position.copy(board.position); stripe.rotation.copy(board.rotation); scene.add(stripe);
    const rockG = new THREE.Group(); scene.add(rockG);
    for (let i = 0; i < 6; i++) { const rock = new THREE.Mesh(new THREE.IcosahedronGeometry(0.25 + R() * 0.35, 0), lamb(0x8d97a3)); const a = -Math.PI / 2 + (R() - 0.5) * 3.2; rock.position.set(Math.cos(a) * 5.9, 0.35, Math.sin(a) * 5.9); rock.rotation.set(R() * 3, R() * 3, 0); rock.castShadow = true; rockG.add(rock); }
    bake(rockG);
    this.crab = makeCrab(); this.crab.position.set(0, 0.55, 3.9); scene.add(this.crab); bake(this.crab, o => o === this.crab.children[0]);   // (children[0] = body, hops)
    // far islands + sailboat
    const isles = new THREE.Group(); scene.add(isles);
    for (const [x, z, s] of [[-34, -52, 1.6], [30, -64, 2.2], [58, -40, 1.1]]) {
      const isle = new THREE.Mesh(new THREE.ConeGeometry(6 * s, 7 * s, 9), lamb(0x4aa35a)); isle.position.set(x, 2.5 * s - 0.3, z); isles.add(isle);
      const base = new THREE.Mesh(new THREE.CylinderGeometry(7.5 * s, 8.4 * s, 1.2, 12), lamb(0xf0d58f)); base.position.set(x, 0, z); isles.add(base);
    }
    bake(isles);
    const boat = new THREE.Group();
    const hull = new THREE.Mesh(new THREE.BoxGeometry(2.4, 0.5, 0.9), lamb(0xff5a4f)); hull.position.y = 0.2; boat.add(hull);
    const mast = new THREE.Mesh(new THREE.CylinderGeometry(0.05, 0.05, 3.2, 5), lamb(0xf2efe6)); mast.position.y = 1.9; boat.add(mast);
    const sail = new THREE.Mesh(new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(0, 0.6, 0), new THREE.Vector3(0, 3.3, 0), new THREE.Vector3(1.5, 0.6, 0)]), new THREE.MeshLambertMaterial({ color: 0xfff7e0, side: THREE.DoubleSide }));
    sail.geometry.computeVertexNormals(); sail.position.x = -0.35; boat.add(sail);
    bake(boat); boat.position.set(-22, -0.1, -22); scene.add(boat); this.boat = boat;
    // clouds
    this.clouds = [];
    for (let i = 0; i < 7; i++) {
      const g = new THREE.Group(), mat = new THREE.MeshBasicMaterial({ color: 0xffffff, fog: false });
      for (let k = 0; k < 4; k++) { const s = new THREE.Mesh(new THREE.IcosahedronGeometry(3 + R() * 2.4, 1), mat); s.position.set(k * 4.2 - 6, R() * 1.4, R() * 2); s.scale.y = 0.62; g.add(s); }
      bake(g); g.position.set(-120 + R() * 240, 30 + R() * 22, -90 - R() * 70); scene.add(g); this.clouds.push({ g, v: 0.8 + R() * 1.2 });
    }
    // gulls
    this.gulls = [];
    for (let i = 0; i < 4; i++) { const gl = makeGull(); gl.scale.setScalar(1.2); scene.add(gl); this.gulls.push({ g: gl, r: 10 + i * 2.8, y: 6.5 + i * 0.9, sp: 0.18 + i * 0.03, ph: i * 1.7 }); }
    // podium (hidden until needed)
    this.podium = new THREE.Group(); this.podium.visible = false; scene.add(this.podium);
    const heights = [1.7, 1.15, 0.7], xs = [0, -2.5, 2.5], cols = [0xffd60a, 0xd7e0ea, 0xe0925a];   // 1st centre, 2nd left, 3rd right
    heights.forEach((hgt, i) => {
      const cv = document.createElement('canvas'); cv.width = cv.height = 128;
      const cx = cv.getContext('2d'); cx.fillStyle = '#' + cols[i].toString(16).padStart(6, '0'); cx.fillRect(0, 0, 128, 128);
      cx.font = '800 96px "Baloo 2","Trebuchet MS",sans-serif'; cx.textAlign = 'center'; cx.textBaseline = 'middle'; cx.lineWidth = 12; cx.strokeStyle = '#10243a'; cx.strokeText(String(i + 1), 64, 70); cx.fillStyle = '#fff'; cx.fillText(String(i + 1), 64, 70);
      const tex = new THREE.CanvasTexture(cv); tex.colorSpace = THREE.SRGBColorSpace;
      const side = lamb(cols[i]);
      const b = new THREE.Mesh(new THREE.BoxGeometry(2.1, hgt, 2.1), [side, side, lamb(0xfff7e0), side, new THREE.MeshLambertMaterial({ map: tex }), side]);
      b.position.set(xs[i], hgt / 2, 0); b.castShadow = b.receiveShadow = true; this.podium.add(b);
      this.podiumSlots.push({ x: xs[i], h: hgt, model: null, place: i + 1 });
    });
    const conf = this.confetti = new THREE.InstancedMesh(new THREE.BoxGeometry(0.16, 0.02, 0.26), new THREE.MeshBasicMaterial({ color: 0xffffff }), 160);
    conf.frustumCulled = false; conf.visible = false;
    const palette = [0xffd60a, 0xff5a4f, 0x16b8d9, 0x35d07f, 0x9b5de5, 0xf15bb5].map(h => new THREE.Color(h));
    this.confData = [];
    for (let i = 0; i < 160; i++) { conf.setColorAt(i, palette[i % palette.length]); this.confData.push({ x: (R() - 0.5) * 12, y: R() * 9, z: (R() - 0.5) * 6 + 1, vy: 1.4 + R() * 1.6, sp: R() * 6, rx: R() * 6, rz: R() * 6, sx: 1 + R() * 2 }); }
    scene.add(conf);
    this._m = new THREE.Matrix4(); this._q = new THREE.Quaternion(); this._e = new THREE.Euler(); this._p = new THREE.Vector3(); this._s = new THREE.Vector3(1, 1, 1);
  }

  // ---------------------------------------------------------------- content
  show(mode = 'diorama') {
    this.mode = mode;
    const pod = mode === 'podium';
    this.podium.visible = pod; this.confetti.visible = pod;
    this.turn.visible = this.heroOn && !pod; this.crab.visible = !pod;
  }
  setHero(on) { this.heroOn = on; this.turn.visible = on && this.mode !== 'podium'; }

  setKart(kartId, driverId) {
    const key = kartId + '|' + driverId;
    if (key === this.kartKey && this.heroModel) return;
    const sameKart = this.kartKey.split('|')[0] === kartId;
    this.kartKey = key;
    this._clearHero();
    this.heroModel = buildKartModel(kartById(kartId), driverById(driverId));
    this.heroModel.group.scale.setScalar(1.15);
    this.hero.add(this.heroModel.group);
    this.pop = sameKart ? 0.82 : 0.5;
  }
  _clearHero() { if (this.heroModel) { this.hero.remove(this.heroModel.group); this.heroModel.dispose(); this.heroModel = null; } }

  setPodium(list) {
    for (const s of this.podiumSlots) { if (s.model) { this.podium.remove(s.model.group); s.model.dispose(); s.model = null; } }
    list.slice(0, 3).forEach((e) => {
      const slot = this.podiumSlots[e.place - 1]; if (!slot) return;
      const m = buildKartModel(kartById(e.kartId), driverById(e.driverId));
      m.group.position.set(slot.x, slot.h, 0.1); m.group.rotation.y = (slot.place === 2 ? 0.45 : slot.place === 3 ? -0.45 : 0);
      m.group.scale.setScalar(1.05); this.podium.add(m.group); slot.model = m; slot.pop = 0; slot.isPlayer = !!e.isPlayer;
    });
  }

  setView(v) { Object.assign(this.view, v); }
  setShadows(on) { this.sun.castShadow = !!on; }
  refreshMaterials() { this.scene.traverse(o => { const m = o.material; if (m) (Array.isArray(m) ? m : [m]).forEach(x => { x.needsUpdate = true; }); }); }
  resize(w, h) { this.W = w; this.H = h; this.camera.aspect = w / h; this.camera.updateProjectionMatrix(); }

  // ---------------------------------------------------------------- per-frame
  update(dt) {
    dt = Math.min(dt, 0.1); this.t += dt; const t = this.t;
    const k = 1 - Math.exp(-dt * 5.5), v = this.view, c = this.cur;
    if (this.slot && this.slot.isConnected) {       // fit the hero into a DOM element (the layout decides where the 3D goes)
      const r = this.slot.getBoundingClientRect();
      if (r.width > 8 && r.height > 8) {
        const W = this.W, H = this.H, kk = this.mode === 'podium' ? { h: 1.22, w: 0.52 } : { h: 1.2, w: 0.8 };
        v.x = (r.left + r.width / 2) / W; v.y = (r.top + r.height * (this.mode === 'podium' ? 0.5 : 0.47)) / H;
        v.zoom = Math.max(0.35, Math.min(3, kk.h * r.height / H, kk.w * r.width / H));
      }
    }
    c.x += (v.x - c.x) * k; c.y += (v.y - c.y) * k; c.zoom += (v.zoom - c.zoom) * k;
    const ty = v.focus === 'driver' ? 1.95 : 1.32;
    c.ty += (ty - c.ty) * k;
    c.zf = (c.zf ?? 1) + ((v.focus === 'driver' ? 1.5 : 1) - (c.zf ?? 1)) * k;

    // ambient life
    for (const r of this.ripples) { const p = (t * 0.14 + r.off) % 1; r.m.scale.setScalar(1 + p * 5.5); r.m.material.opacity = 0.5 * (1 - p) * Math.min(1, p * 6); }
    for (const cl of this.clouds) { cl.g.position.x += cl.v * dt; if (cl.g.position.x > 150) cl.g.position.x = -150; }
    for (const g of this.gulls) { const a = t * g.sp + g.ph; g.g.position.set(Math.cos(a) * g.r, g.y + Math.sin(t * 0.9 + g.ph) * 0.5, Math.sin(a) * g.r - 6); g.g.rotation.y = -a; const f = Math.sin(t * 7 + g.ph) * 0.55; g.g.userData.wl.rotation.z = f; g.g.userData.wr.rotation.z = -f; }
    this.boat.position.x = -22 + Math.sin(t * 0.07) * 14; this.boat.position.y = -0.1 + Math.sin(t * 1.3) * 0.05; this.boat.rotation.z = Math.sin(t * 1.1) * 0.04; this.boat.rotation.y = 0.3;
    this.crab.position.x = Math.sin(t * 0.5) * 1.8; this.crab.rotation.y = Math.cos(t * 0.5) > 0 ? 0.25 : -0.25 + Math.PI * 0; this.crab.children[0].position.y = 0.22 + Math.abs(Math.sin(t * 9)) * 0.02;
    this.ball.rotation.y = t * 0.3; this.ball.position.y = 0.88 + Math.sin(t * 1.4) * 0.02;

    if (this.mode === 'podium') this._updatePodium(dt); else this._updateDiorama(dt);
    this._applyCamera();
  }

  _updateDiorama(dt) {
    this.turn.rotation.y += dt * 0.5;
    this.pop += (1 - this.pop) * (1 - Math.exp(-dt * 11)); const p = this.pop;
    if (this.heroModel) {
      const s = 1.15 * (1 + (1 - p) * -0.6 + Math.sin(Math.max(0, (p - 0.5)) * Math.PI * 2) * 0.05);
      this.heroModel.group.scale.setScalar(Math.max(0.2, s));
      this.heroModel.body.position.y = Math.sin(this.t * 9) * 0.008;
      this.heroModel.animate?.(dt, { steer: Math.sin(this.t * 0.8) * 0.8 });
    }
    this.sun.position.set(-7, 11, 8); this.sun.target.position.set(0, 0.8, 0);
  }

  _updatePodium(dt) {
    for (const s of this.podiumSlots) {
      if (!s.model) continue;
      s.pop = Math.min(1, (s.pop ?? 0) + dt * 1.6);
      const rise = Math.min(1, Math.max(0, s.pop * 1.4 - (4 - s.place) * 0.12));
      const hop = s.place === 1 ? Math.abs(Math.sin(this.t * 3.2)) * 0.22 : Math.abs(Math.sin(this.t * 2.6 + s.place)) * 0.07;
      s.model.group.position.y = s.h + hop; s.model.group.scale.setScalar(1.05 * (0.4 + 0.6 * rise));
      s.model.group.rotation.y += (Math.sin(this.t * 0.9 + s.place) * 0.35 + (s.place === 2 ? 0.45 : s.place === 3 ? -0.45 : 0) - s.model.group.rotation.y) * Math.min(1, dt * 3);
      s.model.animate?.(dt, { steer: Math.sin(this.t * 1.7 + s.place) * 0.9 });
    }
    const conf = this.confetti, D = this.confData, m = this._m;
    for (let i = 0; i < D.length; i++) {
      const d = D[i]; d.y -= d.vy * dt; if (d.y < -0.3) d.y = 9 + Math.random() * 2;
      this._p.set(d.x + Math.sin(this.t * 1.3 + d.sp) * d.sx * 0.6, d.y, d.z);
      this._e.set(d.rx + this.t * 2.5 * (d.sp % 2 + 1), 0, d.rz + this.t * 1.7); this._q.setFromEuler(this._e);
      m.compose(this._p, this._q, this._s); conf.setMatrixAt(i, m);
    }
    conf.instanceMatrix.needsUpdate = true;
    this.sun.position.set(-6, 10, 9); this.sun.target.position.set(0, 1, 0);
  }

  _applyCamera() {
    const cam = this.camera, c = this.cur, t = this.t, aspect = this.W / this.H;
    const podium = this.mode === 'podium';
    const fovV = THREE.MathUtils.degToRad(cam.fov);
    // the visible height at the hero is (podium ? 4.6 : 4.25) / zoom world units; zoom is capped so the hero's width fits too
    const visH = podium ? 4.6 : 4.25, heroW = podium ? 8.6 : 4.6;
    const zoom = Math.min(c.zoom, 0.92 * aspect * visH / heroW) * (podium ? 1 : (c.zf ?? 1));
    const dist = (visH / (2 * Math.tan(fovV / 2))) / zoom;
    const az = podium ? Math.sin(t * 0.3) * 0.12 : 0.55 + Math.sin(t * 0.21) * 0.22;
    const ty = podium ? 1.7 : c.ty;
    const el = podium ? 0.2 : 0.2 + Math.sin(t * 0.33) * 0.03;
    cam.position.set(Math.sin(az) * Math.cos(el) * dist, ty + Math.sin(el) * dist, Math.cos(az) * Math.cos(el) * dist);
    cam.lookAt(0, ty, 0);
    cam.setViewOffset(this.W, this.H, (0.5 - c.x) * this.W, (0.5 - c.y) * this.H, this.W, this.H);
  }

  render(renderer) { renderer.render(this.scene, this.camera); }

  dispose() {
    this._clearHero();
    for (const s of this.podiumSlots) s.model?.dispose();
    this.scene.traverse(o => { o.geometry?.dispose?.(); const m = o.material; if (m) (Array.isArray(m) ? m : [m]).forEach(x => { x.map?.dispose?.(); x.dispose(); }); });
  }
}
