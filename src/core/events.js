// Tiny event emitter. `events` is the global bus (Race emits on it); createEmitter() makes private ones.
//
// events.on(name, fn) -> unsubscribe function      events.once(name, fn)      events.off(name, fn)
// events.emit(name, data)                          events.clear()
// A throwing listener never breaks the emitter (the error is logged and the others still run).
export function createEmitter() {
  const map = new Map();
  const api = {
    on(name, fn) {
      let set = map.get(name);
      if (!set) map.set(name, (set = new Set()));
      set.add(fn);
      return () => api.off(name, fn);
    },
    once(name, fn) {
      const off = api.on(name, (d) => { off(); fn(d); });
      return off;
    },
    off(name, fn) { const s = map.get(name); if (s) s.delete(fn); },
    emit(name, data) {
      const s = map.get(name);
      if (!s || !s.size) return;
      for (const fn of [...s]) {
        try { fn(data); } catch (e) { console.error(`event "${name}" listener failed:`, e); }
      }
    },
    clear() { map.clear(); },
  };
  return api;
}

export const events = createEmitter();

/*
 Events emitted on the global bus by Race (data is an object; `racer` is the race's racer record, `kart` its Kart):
   'race:create' {race}  'race:dispose' {race}
   'countdown' {race, n}        n = 3,2,1       'go' {race}
   'lap' {race, racer, lap, lapTime, time, final}   lap = laps completed
   'finish' {race, racer, position, time}
   'position' {race, racer, from, to}              any racer's position changed
   'coin' {race, racer, kart, total, pos}          'bump' {race, a, b, strength}  (karts)
   'wall' {race, kart, strength}   'boostpad' {race, kart}   'boost' {race, kart, power, duration, source}
   'jump' {race, kart}   'land' {race, kart, impact}   'drift' {race, kart, tier}   'miniturbo' {race, kart, tier}
   'spinout' {race, kart}   'respawn' {race, kart}   'startboost' {race, kart, perfect}
   'wrongway' {race, racer, on}   'results' {race, results}
 Items (src/items): 'item:pickup' {race, kart, racer, box}  'item:ready' {kart, item}  'item:use' {kart, item, uses}
   'item:hit' {target, source, item, type}  'item:block' {target, source, item}  'ability:use' {kart, ability}
*/
