// Small math helpers shared across the game.
export const TAU = Math.PI * 2;
export const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
export const lerp = (a, b, t) => a + (b - a) * t;
export const sign = (v) => (v < 0 ? -1 : 1);
/** Frame-rate independent smoothing: move a toward b with rate lambda (1/s). */
export const damp = (a, b, lambda, dt) => a + (b - a) * (1 - Math.exp(-lambda * dt));
export const smoothstep = (a, b, v) => { const t = clamp((v - a) / (b - a || 1e-9), 0, 1); return t * t * (3 - 2 * t); };
export const approach = (v, target, maxDelta) => (v < target ? Math.min(v + maxDelta, target) : Math.max(v - maxDelta, target));
export const wrapAngle = (a) => { a %= TAU; if (a > Math.PI) a -= TAU; else if (a < -Math.PI) a += TAU; return a; };
/** Shortest signed difference a - b. */
export const angleDiff = (a, b) => wrapAngle(a - b);
export const lerpAngle = (a, b, t) => a + angleDiff(b, a) * t;
export const dampAngle = (a, b, lambda, dt) => a + angleDiff(b, a) * (1 - Math.exp(-lambda * dt));
export const rand = (a, b, rng = Math.random) => a + (b - a) * rng();

/** Deterministic PRNG (mulberry32). */
export function mulberry32(seed) {
  let a = seed >>> 0;
  return function () {
    a = (a + 0x6D2B79F5) >>> 0;
    let t = a;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Smooth 2D value noise in [0,1] and fbm; seeded and allocation-free after creation. */
export function makeNoise(seed = 1) {
  const SZ = 256;
  const perm = new Uint8Array(SZ * 2);
  const vals = new Float32Array(SZ);
  const rng = mulberry32(seed);
  for (let i = 0; i < SZ; i++) { perm[i] = i; vals[i] = rng(); }
  for (let i = SZ - 1; i > 0; i--) { const j = Math.floor(rng() * (i + 1)); const t = perm[i]; perm[i] = perm[j]; perm[j] = t; }
  for (let i = 0; i < SZ; i++) perm[i + SZ] = perm[i];
  const at = (ix, iz) => vals[perm[(perm[ix & 255] + iz) & 511]];
  const noise = (x, z) => {
    const ix = Math.floor(x), iz = Math.floor(z);
    const fx = x - ix, fz = z - iz;
    const u = fx * fx * (3 - 2 * fx), v = fz * fz * (3 - 2 * fz);
    const a = at(ix, iz), b = at(ix + 1, iz), c = at(ix, iz + 1), d = at(ix + 1, iz + 1);
    return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v;
  };
  const fbm = (x, z, oct = 4) => {
    let amp = 0.5, f = 1, sum = 0, norm = 0;
    for (let i = 0; i < oct; i++) { sum += noise(x * f, z * f) * amp; norm += amp; amp *= 0.5; f *= 2.03; }
    return sum / norm;
  };
  return { noise, fbm };
}
