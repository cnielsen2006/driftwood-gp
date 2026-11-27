using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Kart physics invariants, driven headlessly on Coconut Cove with a hand-written Control.</summary>
    public class KartTests
    {
        static Race Solo(string kart = "dune_hopper", int seed = 1)
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = new List<RacerSpec> { Roster.PlayerSpec(kart, "pepper", default(KartUpgrades)) }, laps = 3, seed = seed, items = false });
            race.cdRemaining = 0.001f; race.Step(Cfg.Sim.dt, new Control());   // GO
            return race;
        }

        static void Run(Race r, Control c, float seconds) { int n = Mathf.RoundToInt(seconds / Cfg.Sim.dt); for (int i = 0; i < n; i++) r.Step(Cfg.Sim.dt, c); }

        /// <summary>Steer back toward the centreline (a minimal pilot so long runs do not end in the wall); keeps the other control fields.</summary>
        static void Pilot(Race r, Control c)
        {
            var k = r.karts[0]; var tr = r.track; var ahead = tr.FrameAt(k.q.s + 10f);
            float desired = Mathf.Atan2(ahead.pos.x - k.pos.x, ahead.pos.z - k.pos.z);
            c.steer = Mathf.Clamp(MathX.AngleDiff(desired, k.heading) * 2.4f, -1f, 1f);
        }
        static void RunPiloted(Race r, Control c, float seconds) { int n = Mathf.RoundToInt(seconds / Cfg.Sim.dt); for (int i = 0; i < n; i++) { Pilot(r, c); r.Step(Cfg.Sim.dt, c); } }

        [Test]
        public void ThrottleAcceleratesToTopSpeedAndNoFurther()
        {
            var r = Solo(); var k = r.karts[0]; var c = new Control { throttle = 1f };
            float prev = 0f; bool boosted = false; k.events.On("boost", d => boosted = true);      // (the first boost pad is at s = 53)
            for (int i = 0; i < 60 * 8; i++)
            {
                Pilot(r, c); r.Step(Cfg.Sim.dt, c);
                Assert.IsFalse(float.IsNaN(k.vF) || float.IsNaN(k.pos.x), "no NaNs");
                if (i % 20 == 0 && i < 240) Assert.GreaterOrEqual(k.vF, prev - 0.01f, "speed grows while accelerating on the straight");
                if (i % 20 == 0) prev = k.vF;
                if (!boosted) Assert.LessOrEqual(k.vF, k.stats.maxSpeed * 1.001f, "never beyond top speed without a boost");
                Assert.LessOrEqual(k.vF, k.stats.maxSpeed * 1.35f, "even boosted: top speed x (1 + 0.3 power)");
            }
            Assert.Greater(k.vF, k.stats.maxSpeed * 0.85f, "reaches ~top speed");
        }

        [Test]
        public void SteeringRightMovesTheKartToTheRightAndSteeringLeftToTheLeft()
        {
            float baseLat, rightLat, leftLat, baseHead, rightHead, leftHead;
            { var r = Solo(); Run(r, new Control { throttle = 1f }, 2.0f); baseLat = r.karts[0].q.lateral; baseHead = r.karts[0].heading; }
            { var r = Solo(); Run(r, new Control { throttle = 1f, steer = 1f }, 2.0f); rightLat = r.karts[0].q.lateral; rightHead = r.karts[0].heading; }
            { var r = Solo(); Run(r, new Control { throttle = 1f, steer = -1f }, 2.0f); leftLat = r.karts[0].q.lateral; leftHead = r.karts[0].heading; }
            Assert.Greater(rightLat - baseLat, 1.5f, "steer + moves right of the track direction (lateral +)");
            Assert.Less(leftLat - baseLat, -1.5f, "steer - moves left");
            Assert.Greater(rightHead - baseHead, 0.1f, "Unity heading INCREASES when turning right");
            Assert.Less(leftHead - baseHead, -0.1f);
            Assert.AreEqual(rightLat - baseLat, -(leftLat - baseLat), 0.6f * Mathf.Abs(rightLat - baseLat), "left and right turn mirror each other");
        }

        [Test]
        public void ForwardAndRightVectorsAreConsistent()
        {
            var r = Solo(); var k = r.karts[0];
            Run(r, new Control { throttle = 1f }, 1.5f);
            var f = k.forward; var rt = k.right;
            Assert.AreEqual(0f, Vector3.Dot(f, rt), 1e-4f);
            Assert.AreEqual(1f, Vector3.Cross(Vector3.up, f).normalized.x * rt.x + Vector3.Cross(Vector3.up, f).normalized.z * rt.z, 1e-4f, "right = up x forward (Unity)");
            Assert.AreEqual(f.x, Mathf.Sin(k.heading), 1e-4f); Assert.AreEqual(f.z, Mathf.Cos(k.heading), 1e-4f);
            // moving along the track direction: velocity agrees with the heading
            Assert.Greater(Vector3.Dot(new Vector3(k.vel.x, 0, k.vel.z).normalized, f), 0.99f);
            Assert.Greater(Vector3.Dot(f, k.q.tangent), 0.9f, "kart drives along the track direction");
        }

        [Test]
        public void DriftStartsInTheSteeredDirectionAndTurnsTheKartThatWay()
        {
            foreach (int dir in new[] { 1, -1 })
            {
                var r = Solo(); var k = r.karts[0]; int turbo = 0;
                k.events.On("miniturbo", d => turbo++);
                RunPiloted(r, new Control { throttle = 1f }, 3.0f);
                // hop (drift press), then steer: the drift starts after landing in the steered direction (+1 = right, semantic)
                var c = new Control { throttle = 1f, drift = true, steer = 0.2f * dir }; r.Step(Cfg.Sim.dt, c);
                Run(r, c, 0.25f);
                float yaw0 = k.heading;
                c.steer = dir; Run(r, c, 0.2f);
                Assert.IsTrue(k.drifting, "drift started: vF=" + k.vF + " grounded=" + k.grounded); Assert.AreEqual(dir, k.driftDir, "driftDir is semantic (+1 right)");
                Run(r, c, 0.25f);
                Assert.AreEqual(dir, Mathf.Sign(k.heading - yaw0), "a right drift turns the Unity heading up, a left drift down");
                c.drift = false; r.Step(Cfg.Sim.dt, c);
                Assert.IsFalse(k.drifting); Assert.AreEqual(0, turbo, "released before the first tier: no mini turbo");
            }
        }

        [Test]
        public void AiDriftsChargeTiersAndReleaseMiniTurbos()
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.AllAi("normal", 4), seed = 4, difficulty = "normal", items = false });
            int turbos = 0, bad = 0; var tiers = new HashSet<int>();
            foreach (var k in race.karts) { var kk = k; kk.events.On("miniturbo", d => { turbos++; tiers.Add(d.tier); if (!kk.boosting) bad++; }); }
            race.cdRemaining = 0.001f; race.Simulate(90f);
            Assert.Greater(turbos, 8, "the AI drifts the corners and cashes in mini turbos"); Assert.AreEqual(0, bad, "every mini turbo boosts");
            Assert.IsTrue(tiers.Contains(1));
        }

        [Test]
        public void WallsContainTheKart()
        {
            var r = Solo(); var k = r.karts[0]; var c = new Control { throttle = 1f, steer = 1f };
            Run(r, new Control { throttle = 1f }, 1f);
            int walls = 0; k.events.On("wall", d => walls++);
            for (int i = 0; i < 60 * 8; i++) { r.Step(Cfg.Sim.dt, c); Assert.LessOrEqual(Mathf.Abs(k.q.lateral), k.q.corridor + 0.05f, "inside the corridor at step " + i); }
            Assert.Greater(walls, 0, "hit the wall at least once");
        }

        [Test]
        public void FallingRespawnsOnTheRoad()
        {
            var r = Solo(); var k = r.karts[0]; int respawns = 0; k.events.On("respawn", d => respawns++);
            RunPiloted(r, new Control { throttle = 1f }, 3f);
            k.Launch(100f); Run(r, new Control { throttle = 1f }, 6.5f);      // 6 s in the air = the web's maxAirTime fall respawn
            Assert.AreEqual(1, respawns); Run(r, new Control { throttle = 1f }, 1.2f);
            Assert.Less(k.respawnT, 0f, "respawn finished"); Assert.LessOrEqual(Mathf.Abs(k.q.lateral), k.q.halfWidth, "back on the road");
            Assert.IsTrue(k.invulnerable);
        }

        [Test]
        public void StartBoostRewardsThrottleTimedBeforeGo()
        {
            var race = new Race(new RaceOptions { track = "coconut_cove", racers = new List<RacerSpec> { Roster.PlayerSpec("dune_hopper", "pepper", default(KartUpgrades)) }, items = false });
            var k = race.karts[0]; int boosts = 0; bool perfect = false; k.events.On("startboost", d => { boosts++; perfect = d.perfect; });
            var c = new Control();
            while (race.cdRemaining > 0.2f) race.Step(Cfg.Sim.dt, c);       // wait until 0.2 s before GO
            c.throttle = 1f; Run(race, c, 0.5f);
            Assert.AreEqual(1, boosts); Assert.IsTrue(perfect, "pressed 0.2 s before GO = perfect (<= 0.28)");
        }

        [Test]
        public void HitsRespectShieldAndInvulnerability()
        {
            var r = Solo(); var k = r.karts[0];
            Assert.IsTrue(k.SpinOut(1f)); Assert.IsTrue(k.spinning);
            Run(r, new Control { throttle = 1f }, 1.2f);
            Assert.IsFalse(k.spinning); Assert.IsTrue(k.invulnerable, "post-spin grace");
            Assert.IsFalse(k.SpinOut(1f), "no chain stuns"); Assert.IsTrue(k.Hit("spin", 1f, -1f, null, true), "force overrides");
            k.Shield(5f); Run(r, new Control { throttle = 1f }, 2f); Run(r, new Control(), 2f);
            Assert.IsTrue(k.shielded);
        }

        [Test]
        public void SimulationIsDeterministic()
        {
            Race Make() { var r = new Race(new RaceOptions { track = "coconut_cove", racers = Roster.AllAi("normal", 5), seed = 5, difficulty = "normal", items = false }); r.cdRemaining = 0.001f; r.Simulate(25f); return r; }
            var a = Make(); var b = Make();
            for (int i = 0; i < a.karts.Count; i++) { Assert.AreEqual(a.karts[i].pos.x, b.karts[i].pos.x); Assert.AreEqual(a.karts[i].pos.z, b.karts[i].pos.z); Assert.AreEqual(a.karts[i].vF, b.karts[i].vF); }
        }

        [Test]
        public void StatsMapToTheWebRanges()
        {
            var hopper = new Kart(Karts.ById("dune_hopper"), Drivers.ById("pepper"), default(KartUpgrades), "t", false, 0);
            Assert.AreEqual(24f + 10f * 4f / 9f, hopper.stats.maxSpeed, 1e-3f);
            var jet = new Kart(Karts.ById("jet_shell"), Drivers.ById("pepper"), default(KartUpgrades), "t", false, 0);
            Assert.AreEqual(34f, jet.stats.maxSpeed, 1e-3f);
            var up = new Kart(Karts.ById("dune_hopper"), Drivers.ById("pepper"), new KartUpgrades { speed = 4 }, "t", false, 0);
            Assert.AreEqual(24f + 10f * 6f / 9f, up.stats.maxSpeed, 1e-3f, "+0.5 per upgrade level");
            Assert.AreEqual(0.72f, new Kart(Karts.ById("tiki_truck"), Drivers.ById("pepper"), default(KartUpgrades), "t", false, 0).stats.offroad, 1e-4f);
        }
    }
}
