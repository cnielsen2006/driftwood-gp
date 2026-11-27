using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    public class SimTests
    {
        [Test]
        public void HeadlessRaceFinishes()
        {
            foreach (var diff in new[] { "easy", "normal", "hard" })
            {
                var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.AllAi(diff, 11), laps = 3, difficulty = diff, seed = 11, items = false });
                race.cdRemaining = 0.001f;
                float t = 0;
                while (race.results == null && t < 600) { race.Simulate(0.5f); t += 0.5f; bool all = true; foreach (var r in race.racers) if (!r.finished) all = false; if (all) break; }
                var laps = new List<float>(); int fin = 0;
                foreach (var r in race.racers) { if (r.finished) fin++; for (int i = 1; i < r.lapTimes.Count; i++) laps.Add(r.lapTimes[i]); }
                float mean = 0; foreach (var l in laps) mean += l; mean /= Mathf.Max(1, laps.Count);
                Debug.Log("RACE " + diff + " finished=" + fin + " meanLap=" + mean.ToString("F2") + " t=" + t);
            }
        }
    }
}
