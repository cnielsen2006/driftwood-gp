// Little 3D portraits of karts / drivers for the cards, rendered once with the game's renderer into a render target
// and cached as data URLs.   portraits.init(renderer);   portraits.kart(kartId) / portraits.driver(driverId, kartId?) -> dataURL
import * as THREE from 'three';
import { buildKartModel } from '../../kart/kartModel.js';
import { kartById } from '../../data/karts.js';
import { driverById } from '../../data/drivers.js';

const W = 288, H = 216;
const cache = new Map();
let renderer = null, scene = null, cam = null, rt = null, out = null, pixels = null;

function ensure() {
  if (scene) return;
  scene = new THREE.Scene();
  scene.add(new THREE.HemisphereLight(0xdff3ff, 0xf3d9a2, 1.5));
  const sun = new THREE.DirectionalLight(0xfff0d0, 2.6); sun.position.set(-5, 8, 7); scene.add(sun);
  cam = new THREE.PerspectiveCamera(26, W / H, 0.1, 60);
  rt = new THREE.WebGLRenderTarget(W, H, { samples: 4, colorSpace: THREE.SRGBColorSpace });
  out = document.createElement('canvas'); out.width = W; out.height = H;
  pixels = new Uint8Array(W * H * 4);
}

function shoot(model, pos, look) {
  scene.add(model.group);
  cam.position.set(...pos); cam.lookAt(...look); cam.updateProjectionMatrix();
  const prevRT = renderer.getRenderTarget(), prevAlpha = renderer.getClearAlpha(), prevColor = renderer.getClearColor(new THREE.Color()).getHex();
  const prevVO = cam.view;
  renderer.setRenderTarget(rt); renderer.setClearColor(0x000000, 0); renderer.clear();
  renderer.render(scene, cam);
  renderer.readRenderTargetPixels(rt, 0, 0, W, H, pixels);
  renderer.setRenderTarget(prevRT); renderer.setClearColor(prevColor, prevAlpha);
  scene.remove(model.group);
  // flip vertically into the 2D canvas
  const ctx = out.getContext('2d'), img = ctx.createImageData(W, H);
  for (let y = 0; y < H; y++) img.data.set(pixels.subarray((H - 1 - y) * W * 4, (H - y) * W * 4), y * W * 4);
  ctx.putImageData(img, 0, 0);
  return out.toDataURL('image/png');
}

export const portraits = {
  init(r) { renderer = r; },
  ready() { return !!renderer; },
  kart(kartId, driverId = 'pepper') {
    const key = 'k:' + kartId + ':' + driverId;
    if (cache.has(key)) return cache.get(key);
    if (!renderer) return '';
    ensure();
    const m = buildKartModel(kartById(kartId), driverById(driverId));
    m.group.rotation.y = 0.62;
    const url = shoot(m, [0, 3.3, 7.4], [0, 0.62, 0]);
    m.dispose(); cache.set(key, url); return url;
  },
  driver(driverId, kartId = 'dune_hopper') {
    const key = 'd:' + driverId + ':' + kartId;
    if (cache.has(key)) return cache.get(key);
    if (!renderer) return '';
    ensure();
    const m = buildKartModel(kartById(kartId), driverById(driverId));
    m.group.rotation.y = 0.42;
    const url = shoot(m, [0.9, 1.62, 2.05], [0.0, 1.0, 0]);
    m.dispose(); cache.set(key, url); return url;
  },
  clear() { cache.clear(); },
};
