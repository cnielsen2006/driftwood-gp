// Ghost Run (Rook Tanaka): intangible + immune for a few seconds (passes through karts, shrugs off every hit).
import * as THREE from 'three';
import { Ring } from '../fxkit.js';

export const GHOST_TIME = 4.5;

export default {
  id: 'ghost_run',
  use(sys, kart) {
    const S = sys.S(kart);
    S.ghost = GHOST_TIME; kart.ghosted = true; kart.intangible = true;
    sys.race._sfx(kart, 'ghost', 1);
    const aura = new THREE.Mesh(new THREE.SphereGeometry(1.6, 18, 12), new THREE.MeshBasicMaterial({ color: 0xaecbff, transparent: true, opacity: 0.24, depthWrite: false, blending: THREE.AdditiveBlending }));
    aura.position.y = 0.8; kart.group.add(aura);
    const p = kart.pos;
    sys.add(new Ring({ x: p.x, y: p.y + 0.2, z: p.z, color: 0xc8d8ff, r0: 1, r1: 6, life: 0.5 }));
    sys.add({
      t: 0,
      update(dt) {
        this.t += dt;
        const q = kart.visPos;
        const a = Math.random() * 6.28;
        sys.fx.emit({ layer: 'add', x: q.x + Math.cos(a) * 1.3, y: q.y + 0.3 + Math.random() * 1.4, z: q.z + Math.sin(a) * 1.3, vx: 0, vy: 1.5, vz: 0, life: 0.6, size0: 0.5, size1: 0.1, color0: 0xdbe6ff, color1: 0x8fb0ff, a0: 0.8, a1: 0 });
        const left = S.ghost;
        aura.material.opacity = (left < 1.2 ? 0.1 + 0.12 * (Math.floor(this.t * 10) % 2) : 0.24 + 0.06 * Math.sin(this.t * 8));
        aura.scale.setScalar(1 + 0.05 * Math.sin(this.t * 6));
        if (left <= 0) { kart.group.remove(aura); aura.geometry.dispose(); aura.material.dispose(); return false; }
        return true;
      },
      dispose() { if (aura.parent) kart.group.remove(aura); },
    });
  },
};
