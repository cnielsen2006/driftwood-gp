// Tiny event emitter (port of src/core/events.js). `Events.Bus` is the global bus (Race emits on it); `new Emitter()` makes private ones.
//   var off = Events.Bus.On("lap", d => ...);  off();   Events.Bus.Emit("lap", new EvData { race = r, ... });
// A throwing listener never breaks the emitter (the exception is logged and the others still run).
//
// Events emitted on the global bus by Race (data is an EvData; `racer` is the race's Racer record, `kart` its Kart):
//   "race:create" {race}  "race:dispose" {race}
//   "countdown" {race, n}  n = 3,2,1       "go" {race}
//   "lap" {race, racer, lap, lapTime, time, final}   lap = laps completed
//   "finish" {race, racer, position, time}
//   "position" {race, racer, from, to}              any racer's position changed
//   "coin" {race, racer, kart, total, pos}          "bump" {race, a, b, strength}  (karts)
//   "wall" {race, kart, strength}   "boostpad" {race, kart}   "boost" {race, kart, power, duration, source}
//   "jump" {race, kart}   "land" {race, kart, impact}   "drift" {race, kart, tier}   "miniturbo" {race, kart, tier}
//   "spinout" {race, kart}   "respawn" {race, kart}   "startboost" {race, kart, perfect}
//   "wrongway" {race, racer, on}   "results" {race, results}
//   "screen" {name, prev}   (Game)       "save" {name}
// Items (src/items, later milestone): "item:pickup" "item:ready" "item:use" "item:hit" "item:block" "ability:use"
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>Fat event payload; each event fills the fields listed above. Add fields as new events need them.</summary>
    public sealed class EvData
    {
        public Race race;
        public Racer racer;
        public Kart kart, a, b, target, sourceKart;
        public int n, lap, position, from, to, total, tier, side;
        public float lapTime, time, strength, impact, airTime, power, duration;
        public bool final, perfect, on, start;
        public string source, name, type, item;
        public Vector3 pos;
        public RaceResults results;
        public object extra;
        public EvData Clone() { return (EvData)MemberwiseClone(); }
    }

    public sealed class Emitter
    {
        readonly Dictionary<string, List<Action<EvData>>> map = new Dictionary<string, List<Action<EvData>>>();

        public Action On(string name, Action<EvData> fn)
        {
            List<Action<EvData>> l;
            if (!map.TryGetValue(name, out l)) map[name] = l = new List<Action<EvData>>();
            l.Add(fn);
            return () => Off(name, fn);
        }
        public Action Once(string name, Action<EvData> fn)
        {
            Action off = null;
            off = On(name, d => { off(); fn(d); });
            return off;
        }
        public void Off(string name, Action<EvData> fn) { List<Action<EvData>> l; if (map.TryGetValue(name, out l)) l.Remove(fn); }
        public void Emit(string name, EvData data = null)
        {
            List<Action<EvData>> l;
            if (!map.TryGetValue(name, out l) || l.Count == 0) return;
            if (data == null) data = new EvData();
            var copy = l.ToArray();   // listeners may unsubscribe while we iterate; events are infrequent so the copy is fine
            for (int i = 0; i < copy.Length; i++)
            {
                try { copy[i](data); }
                catch (Exception e) { Debug.LogError("event \"" + name + "\" listener failed: " + e); }
            }
        }
        public void Clear() { map.Clear(); }
    }

    public static class Events
    {
        public static readonly Emitter Bus = new Emitter();
    }
}
