// Starting-grid rosters: the default 8-racer field (web buildRoster in Race.js) and the menu flow's rival builder (buildRivals in
// src/ui/menus/flow.js: every driver the player isn't using, on karts the player isn't using where possible, deterministic per seed).
using System;
using System.Collections.Generic;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static class Roster
    {
        /// <summary>Default 8-racer field: the player plus 7 AI from the roster.</summary>
        public static List<RacerSpec> BuildDefault(string difficulty = "normal", string playerKartId = "dune_hopper", string playerDriverId = "pepper", KartUpgrades upgrades = default(KartUpgrades), int count = Cfg.Race.racers)
        {
            var list = new List<RacerSpec> { new RacerSpec { isPlayer = true, name = Drivers.ShortName(Drivers.ById(playerDriverId).name), kartId = playerKartId, driverId = playerDriverId, upgrades = upgrades } };
            var others = new List<DriverDef>(); foreach (var d in Drivers.All) if (d.id != playerDriverId) others.Add(d);
            for (int i = 0; i < count - 1; i++)
            {
                var d = others[i % others.Count];
                list.Add(new RacerSpec { isPlayer = false, name = Drivers.ShortName(d.name), kartId = Karts.All[(i + 1) % Karts.All.Length].id, driverId = d.id, aiDifficulty = difficulty });
            }
            return list;
        }

        public static RacerSpec PlayerSpec(string kartId, string driverId, KartUpgrades upgrades)
        {
            return new RacerSpec { isPlayer = true, name = Drivers.ShortName(Drivers.ById(driverId).name), kartId = kartId, driverId = driverId, upgrades = upgrades };
        }

        static double HashStr(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h = unchecked(h * 16777619u); }
            return h / 4294967295.0;
        }

        /// <summary>Seven rivals (flow.js buildRivals).</summary>
        public static List<RacerSpec> BuildRivals(string playerKartId, string playerDriverId, string difficulty = "normal", int seed = 1)
        {
            var rng = new Rng(seed != 0 ? (uint)seed : 1u);
            var drivers = new List<DriverDef>(); foreach (var d in Drivers.All) if (d.id != playerDriverId) drivers.Add(d);
            var kp = new List<KartDef>(); foreach (var k in Karts.All) if (k.id != playerKartId) kp.Add(k);
            for (int i = kp.Count - 1; i > 0; i--) { int j = (int)Math.Floor(rng.Next() * (i + 1)); var t = kp[i]; kp[i] = kp[j]; kp[j] = t; }
            int need = Math.Max(0, Cfg.Race.racers - 1);
            var list = new List<RacerSpec>();
            for (int i = 0; i < Math.Min(need, drivers.Count); i++)
            {
                var d = drivers[i];
                list.Add(new RacerSpec { isPlayer = false, name = Drivers.ShortName(d.name), kartId = kp[i % kp.Count].id, driverId = d.id, aiDifficulty = difficulty, aiSkill = (float)(0.95 + HashStr(d.id) * 0.05) });
            }
            return list;
        }

        /// <summary>Roster the balance probe uses for the "clean" run: all 8 racers AI (the player spec included).</summary>
        public static List<RacerSpec> AllAi(string difficulty, int seed)
        {
            var list = new List<RacerSpec> { PlayerSpec("dune_hopper", "pepper", default(KartUpgrades)) };
            list.AddRange(BuildRivals("dune_hopper", "pepper", difficulty, seed));
            list[0].isPlayer = false; list[0].aiDifficulty = difficulty; list[0].aiSkill = -1f;
            return list;
        }
    }
}
