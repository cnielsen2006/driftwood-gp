// Item + driver-ability definitions (data only; behaviour lives in src/items/*).
//
//   ITEMS[i]   { id, name, desc, icon, color, weights[8], uses, ai }
//     weights  roulette weight for race positions 1..8 (index 0 = leader). Leaders get defensive items, back markers strong ones.
//     uses     how many times the held item can be fired (triple chili = 3)
//     ai       hints for src/items/ai.js:
//        role      'boost' | 'shoot' | 'homing' | 'trap' | 'shield' | 'area' | 'sweep' | 'strike'
//        needsAhead / needsBehind   the item is only worth using when a rival is ahead / behind
//        defensive true => AI holds it while leading and uses it when threatened / chased
//        holdMax   seconds after which the AI fires it regardless
//   ABILITIES  keyed by the driver's `ability.id` in drivers.js (one use per race)
//   rollItem(position, total, ctx, rng) -> item id (position 1-based; ctx adds sensible rerolls)
import { driverById } from './drivers.js';

export const ITEMS = [
  { id: 'chili', name: 'Chili Turbo', desc: 'A strong boost for 2 seconds.', icon: 'chili', color: '#ff4a2a', uses: 1,
    weights: [18, 18, 16, 12, 8, 6, 4, 3], ai: { role: 'boost', holdMax: 14 } },
  { id: 'coconut', name: 'Coconut Cannon', desc: 'A fast bouncing coconut. Hold brake to fire backwards.', icon: 'coconut', color: '#8a5a2b', uses: 1,
    weights: [20, 18, 16, 14, 10, 8, 6, 4], ai: { role: 'shoot', holdMax: 18 } },
  { id: 'gull', name: 'Homing Gull', desc: 'A seagull that chases the racer ahead.', icon: 'gull', color: '#f4f7fb', uses: 1,
    weights: [0, 6, 10, 14, 16, 16, 14, 12], ai: { role: 'homing', needsAhead: true, holdMax: 10 } },
  { id: 'crab', name: 'Crab Trap', desc: 'Dropped behind you. Pinches and stops whoever hits it.', icon: 'crab', color: '#ff6a3d', uses: 1,
    weights: [22, 20, 16, 10, 6, 4, 2, 1], ai: { role: 'trap', defensive: true, needsBehind: true, holdMax: 20 } },
  { id: 'slick', name: 'Sunscreen Slick', desc: 'A slippery puddle. Long uncontrolled slide.', icon: 'slick', color: '#ffd93d', uses: 1,
    weights: [18, 16, 14, 10, 6, 4, 2, 1], ai: { role: 'trap', defensive: true, needsBehind: true, holdMax: 20 } },
  { id: 'bubble', name: 'Bubble Shield', desc: 'Blocks one hit. Lasts 8 seconds.', icon: 'bubble', color: '#7fe3ff', uses: 1,
    weights: [14, 14, 12, 10, 8, 6, 6, 4], ai: { role: 'shield', defensive: true, holdMax: 22 } },
  { id: 'jelly', name: 'Jellyfish Zap', desc: 'Shocks every rival nearby and shrinks their speed.', icon: 'jelly', color: '#ff7ad9', uses: 1,
    weights: [4, 8, 10, 12, 12, 10, 8, 6], ai: { role: 'area', holdMax: 14 } },
  { id: 'storm', name: 'Sandstorm', desc: 'Everyone ahead is slowed and half blind for 4 seconds.', icon: 'storm', color: '#e0b25a', uses: 1,
    weights: [0, 2, 6, 10, 12, 14, 16, 16], ai: { role: 'sweep', needsAhead: true, holdMax: 12 } },
  { id: 'triple', name: 'Triple Chili', desc: 'Three small boosts.', icon: 'triple', color: '#ff2f6d', uses: 3,
    weights: [4, 6, 10, 14, 16, 18, 20, 22], ai: { role: 'boost', holdMax: 20 } },
  { id: 'anchor', name: 'Anchor Drop', desc: 'Targets the leader. A giant anchor falls after a warning.', icon: 'anchor', color: '#4a6a8a', uses: 1,
    weights: [0, 2, 4, 6, 10, 14, 18, 24], ai: { role: 'strike', needsAhead: true, holdMax: 6 } },
];

export const ITEM_IDS = ITEMS.map(i => i.id);
export const itemById = (id) => ITEMS.find(i => i.id === id) || null;

export const ABILITIES = {
  overclock: { id: 'overclock', name: 'Overclock', color: '#ff8a1a', icon: 'overclock', ai: { role: 'boost' } },
  foghorn:   { id: 'foghorn',   name: 'Foghorn',   color: '#3b82f6', icon: 'foghorn',   ai: { role: 'area' } },
  big_wave:  { id: 'big_wave',  name: 'Big Wave',  color: '#16b8d9', icon: 'big_wave',  ai: { role: 'sweep', needsAhead: true } },
  ink_cloud: { id: 'ink_cloud', name: 'Ink Cloud', color: '#3a2a6a', icon: 'ink_cloud', ai: { role: 'sweep', needsAhead: true } },
  magnet:    { id: 'magnet',    name: 'Coin Magnet', color: '#e63946', icon: 'magnet',  ai: { role: 'steal' } },
  hot_pie:   { id: 'hot_pie',   name: 'Hot Pie Barrage', color: '#e98a2b', icon: 'hot_pie', ai: { role: 'shoot', needsAhead: true } },
  ghost_run: { id: 'ghost_run', name: 'Ghost Run', color: '#b9c6ff', icon: 'ghost_run', ai: { role: 'shield' } },
  parrot:    { id: 'parrot',    name: 'Polly Strike', color: '#3ecf5b', icon: 'parrot',  ai: { role: 'homing', needsAhead: true } },
};
export const abilityById = (id) => ABILITIES[id] || null;
/** The ability def of a driver (by driver id or driver def). */
export function abilityOfDriver(driver) {
  const d = typeof driver === 'string' ? driverById(driver) : driver;
  return d?.ability ? (ABILITIES[d.ability.id] || null) : null;
}

/**
 * Pick an item for a racer in `position` (1 = leading) of `total`.
 * ctx: { leading, rivalsAhead, rivalsBehind, shielded, last (previous item id), mode } - used to reroll useless results.
 */
export function rollItem(position, total, ctx = {}, rng = Math.random) {
  const idx = Math.min(7, Math.max(0, Math.round(((position - 1) / Math.max(1, total - 1)) * 7)));
  const rivalsAhead = ctx.rivalsAhead ?? (position - 1);
  const rivalsBehind = ctx.rivalsBehind ?? (total - position);
  const w = ITEMS.map(it => {
    let x = it.weights[idx];
    if (it.ai.needsAhead && rivalsAhead < 1) x = 0;           // gull / sandstorm / anchor need somebody ahead (never when leading)
    if (it.ai.needsBehind && rivalsBehind < 1) x = 0;
    if (it.id === 'bubble' && ctx.shielded) x = 0;
    if (it.id === 'jelly' && total < 3) x *= 0.3;
    if (it.id === ctx.last) x *= 0.35;                          // avoid immediate repeats
    return x;
  });
  let sum = w.reduce((a, b) => a + b, 0);
  if (sum <= 0) return 'chili';
  let r = rng() * sum;
  for (let i = 0; i < w.length; i++) { r -= w[i]; if (r <= 0) return ITEMS[i].id; }
  return 'chili';
}
