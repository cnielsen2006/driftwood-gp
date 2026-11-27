// Track hazards: moving / timed obstacles that hurt karts through the Kart hit API.
//
// Track defs list them as data (`hazards: [{ type, s, lat, ...custom }]`, see Track.js); Race calls `spawnHazards(race)` once after
// the racers exist and each hazard becomes a race entity (race.addEntity). To add a hazard type:
//   registerHazard('name', (def, race) => ({ update(dt, race)?, updateVisual?(alpha, dt, race), object3D?, dispose?() }))
// Hazards that karts / the AI should steer around publish circles in `race.dangers` ({ x, z, r }) each step (cleared by spawnHazards'
// per-step collector below), which AIDriver._avoidance reads.
//
// Built-in types:
// (danger entries may carry a stable `id` (the AI decides once per approach whether it notices that hazard) and `blindScale` (x its chance of missing it))
//   lava_burst    { s, lat, period=6, phase=0, warn=1.1, burst=0.9, radius=2.6 }   geyser on the road edge: glow telegraph then eruption (spins karts)
//   penguin_cross { s, lat0=-1.3, lat1=1.3, period=16, phase=0, count=2, model='penguin' }   slow waddling crossing (model = theme builder)
import * as THREE from 'three';
import { Mesher } from './geo.js';
import { clamp, lerp } from '../core/math.js';

const REG = new Map();
export function registerHazard(type, factory) { REG.set(type, factory); }

export function spawnHazards(race) {
  race.dangers = [];
  const made = [];
  for (const h of race.track.hazards || []) {
    const f = REG.get(h.type);
    if (!f) continue;
    const e = f(h, race);
    if (e) { race.addEntity(e); made.push(e); }
  }
  // collector entity: rebuild race.dangers once per sim step from every hazard's `dangers()` output
  if (made.length) race.addEntity({
    update() { const d = race.dangers; d.length = 0; for (const e of made) if (e.dangers) e.dangers(d); },
  });
}

const _v = new THREE.Vector3();

// ---------------------------------------------------------------- lava burst
let burstGeo = null;
function burstGeometry() {
  if (burstGeo) return burstGeo;
  const m = new Mesher();
  // fiery column: wide hot base to narrow bright core (additive, so colours are "light")
  m.cyl(0.45, 1.0, 1, 10, 0xff5a10, { y: 0.5 });
  m.cyl(0.2, 0.55, 1, 8, 0xffc23a, { y: 0.5 });
  burstGeo = m.build();
  return burstGeo;
}

registerHazard('lava_burst', (def, race) => {
  const track = race.track;
  const fr = track.frameAt(def.s);
  const lat = (def.lat ?? 0.8) * fr.hw;
  const pos = track.pointAt(fr, lat, new THREE.Vector3(), 0.06);
  const R = def.radius ?? 2.6, period = def.period ?? 6, phase = def.phase ?? 0, warn = def.warn ?? 1.1, burst = def.burst ?? 0.9;
  const group = new THREE.Group(); group.position.copy(pos);
  const disc = new THREE.Mesh(new THREE.CircleGeometry(R, 20), new THREE.MeshBasicMaterial({ color: 0xff4a10, transparent: true, opacity: 0, depthWrite: false, toneMapped: false, polygonOffset: true, polygonOffsetFactor: -4, polygonOffsetUnits: -4 }));
  disc.rotation.x = -Math.PI / 2; disc.position.y = 0.02;
  const col = new THREE.Mesh(burstGeometry(), new THREE.MeshBasicMaterial({ color: 0xffffff, vertexColors: true, transparent: true, opacity: 0.9, blending: THREE.AdditiveBlending, depthWrite: false, toneMapped: false }));
  col.visible = false;
  group.add(disc, col);
  const hitSet = new Set();
  let state = 'idle', lastCycle = -1, tInCycle = 0;
  const e = {
    object3D: group,
    update(dt, race) {
      const t = race.phase === 'countdown' ? 0 : race.time + phase;
      tInCycle = ((t % period) + period) % period;
      const cycle = Math.floor(t / period);
      const eruptStart = period - warn - burst, burstStart = period - burst;
      state = tInCycle >= burstStart ? 'burst' : tInCycle >= eruptStart ? 'warn' : 'idle';
      if (cycle !== lastCycle) { lastCycle = cycle; hitSet.clear(); }
      if (state === 'burst') {
        // fountain particles + hits
        for (let n = 0; n < 5; n++) race.fx.emit({ layer: 'add', x: pos.x + (Math.random() - 0.5) * R * 0.7, y: pos.y + 0.3, z: pos.z + (Math.random() - 0.5) * R * 0.7,
          vx: (Math.random() - 0.5) * 4, vy: 9 + Math.random() * 9, vz: (Math.random() - 0.5) * 4, life: 0.8 + Math.random() * 0.5, size0: 0.55, size1: 0.1, color0: 0xffd36a, color1: 0xff3a08, a0: 1, a1: 0, gravity: 14 });
        for (const k of race.karts) {
          if (hitSet.has(k) || k.respawnT >= 0) continue;
          const dx = k.pos.x - pos.x, dz = k.pos.z - pos.z;
          if (dx * dx + dz * dz < (R * 0.9) ** 2 && Math.abs(k.pos.y - pos.y) < 3) {
            hitSet.add(k);
            if (k.hit({ type: 'spin', duration: 1.2, source: 'lava_burst' })) k.launch(7);
          }
        }
      } else if (state === 'warn' && Math.random() < 0.5) {
        race.fx.emit({ layer: 'add', x: pos.x + (Math.random() - 0.5) * R, y: pos.y + 0.2, z: pos.z + (Math.random() - 0.5) * R, vx: 0, vy: 2 + Math.random() * 2, vz: 0, life: 0.6, size0: 0.35, size1: 0.05, color0: 0xffb030, color1: 0xff3000, a0: 0.9, a1: 0, gravity: 0 });
      }
    },
    updateVisual() {
      const w = state === 'warn' ? clamp((tInCycle - (period - warn - burst)) / warn, 0, 1) : 0;
      disc.material.opacity = state === 'burst' ? 0.9 : state === 'warn' ? 0.25 + 0.5 * w * (0.6 + 0.4 * Math.sin(performance.now() * 0.02)) : 0;
      disc.visible = state !== 'idle';
      col.visible = state === 'burst';
      if (state === 'burst') {
        const b = clamp((tInCycle - (period - burst)) / burst, 0, 1);
        const h = (b < 0.25 ? b / 0.25 : 1 - (b - 0.25) / 0.75 * 0.7) * 9;
        col.scale.set(R * 0.9 * (1 - b * 0.4), Math.max(0.1, h), R * 0.9 * (1 - b * 0.4));
      }
    },
    dangers(out) { if (state !== 'idle') out.push({ x: pos.x, z: pos.z, r: R + 0.6, id: 'lava' + def.s }); },
    dispose() { disc.geometry.dispose(); disc.material.dispose(); col.material.dispose(); },
  };
  return e;
});

// ---------------------------------------------------------------- penguin crossing
registerHazard('penguin_cross', (def, race) => {
  const track = race.track, theme = race.theme;
  const spec = theme.builders?.[def.model || 'penguin'];
  if (!spec) return null;
  const geo = typeof spec === 'function' ? spec() : spec.make();
  const fr = track.frameAt(def.s);
  const count = def.count ?? 2, period = def.period ?? 16, phase = def.phase ?? 0;
  const lat0 = (def.lat0 ?? -1.25) * fr.hw, lat1 = (def.lat1 ?? 1.25) * fr.hw;
  const mat = new THREE.MeshLambertMaterial({ vertexColors: true, flatShading: true });
  const group = new THREE.Group();
  const birds = [];
  for (let i = 0; i < count; i++) {
    const mesh = new THREE.Mesh(geo, mat); mesh.castShadow = true; mesh.scale.setScalar(1.25);
    group.add(mesh);
    birds.push({ mesh, off: i * 1.6, sOff: (i % 2 ? 1 : -1) * (0.9 + i * 0.35), flat: 0, pos: new THREE.Vector3() });
  }
  const walk = (t, off) => {
    // out and back: lingers at each kerb for a moment
    const u = (((t + off) / period) % 1 + 1) % 1;
    const tri = u < 0.5 ? u * 2 : 2 - u * 2;                 // 0..1..0
    return clamp((tri - 0.12) / 0.76, 0, 1);
  };
  let t0 = 0;
  const e = {
    object3D: group,
    update(dt, race) {
      const t = (race.phase === 'countdown' ? 0 : race.time) + phase; t0 = t;
      for (const b of birds) {
        const u = walk(t, b.off * 0.35);
        const lat = lerp(lat0, lat1, u);
        const f2 = track.frameAt(def.s + b.sOff);
        track.pointAt(f2, lat, b.pos, 0.05);
        if (b.flat > 0) b.flat -= dt;
        else for (const k of race.karts) {
          if (k.respawnT >= 0) continue;
          const dx = k.pos.x - b.pos.x, dz = k.pos.z - b.pos.z;
          if (dx * dx + dz * dz < 1.7 * 1.7 && Math.abs(k.pos.y - b.pos.y) < 1.6) {
            if (k.hit({ type: 'spin', duration: 0.9, source: 'penguin' })) { b.flat = 1.6; }
          }
        }
      }
    },
    updateVisual(alpha, dt) {
      for (let i = 0; i < birds.length; i++) {
        const b = birds[i], m = b.mesh, u = walk(t0 + dt, b.off * 0.35), moving = u > 0.003 && u < 0.997;
        m.position.copy(b.pos);
        const f2 = track.frameAt(def.s + b.sOff);
        const dir = Math.atan2(f2.r.x, f2.r.z) * 1;           // face along +right (walking out) ...
        const lastU = b.lastU ?? u; b.lastU = u;
        const dirSign = u >= lastU ? 1 : -1;
        m.rotation.set(0, dir + (dirSign < 0 ? Math.PI : 0), moving ? Math.sin(t0 * 9 + i * 1.7) * 0.22 : 0, 'YXZ');
        m.position.y += moving ? Math.abs(Math.sin(t0 * 9 + i * 1.7)) * 0.12 : 0;
        m.scale.set(1.25, b.flat > 0 ? 0.35 : 1.25, 1.25);
      }
    },
    dangers(out) { birds.forEach((b, i) => out.push({ x: b.pos.x, z: b.pos.z, r: 2.4, id: 'peng' + def.s + '_' + i, blindScale: 0.35 })); },
    dispose() { geo.dispose(); mat.dispose(); },
  };
  return e;
});
