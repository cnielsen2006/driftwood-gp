// Scripted item scenarios for screenshot / smoke runs (the Unity counterpart of the SC table in tools/itemshots.mjs).
//   bash tools/shots.sh -autostart -skipCountdown -itemScenario coconut -seconds 1.6 -shotCount 4 -shots unity/Shots/coconut -quitAfter
//   -itemScenario <name>       boxes roulette chili triple coconut gull crab slick bubble jelly storm storm_victim anchor overclock foghorn big_wave
//                              ink_cloud magnet hot_pie ghost_run parrot warn_gull   (placement + scripted use at fixed race times; the player drives straight)
//   -giveItem <id>             put an item in the player's slot when the race starts      -useItemAt <sec>   fire it at that race time
//   -useAbilityAt <sec> [id]   fire the player's driver ability (or the named one) at that race time
// The scenario runs as a Race entity: it waits for GO, performs the setup once (teleports with speeds, rankings, held items), then fires its timed actions.
// Nothing here is used by normal play; it is only attached when one of the options is on the command line.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ItemScenarios
    {
        static string Arg(string name) { var a = Environment.GetCommandLineArgs(); for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1]; return null; }
        static bool Has(string name) { foreach (var s in Environment.GetCommandLineArgs()) if (s == name) return true; return false; }
        static float F(string s, float d) { float v; return s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : d; }

        public static void AttachIfRequested(Race race, ItemSystem sys)
        {
            string scenario = Arg("-itemScenario"), give = Arg("-giveItem");
            string useAt = Arg("-useItemAt"), abAt = Arg("-useAbilityAt");
            if (scenario == null && give == null && useAt == null && abAt == null) return;
            var runner = new ScenarioRunner(race, sys);
            if (scenario != null) runner.Scenario(scenario);
            if (give != null) runner.At(0f, () => sys.GiveItem(race.player.kart, give));
            if (useAt != null) runner.At(F(useAt, 1f), () => sys.UseItem(race.player.kart, true));
            if (abAt != null) { string id = Arg("-abilityId"); runner.At(F(abAt, 1f), () => sys.UseAbility(race.player.kart, true, id)); }
            string shotAt = Arg("-itemShots"), dir = Arg("-shots"); if (shotAt != null && dir != null) { var l = new List<float>(); foreach (var p in shotAt.Split(',')) l.Add(F(p, 0f)); runner.Shots(l, dir); }
            race.AddEntity(runner);
        }

        sealed class Step { public float t; public Action fn; public bool done; }

        sealed class ScenarioRunner : IRaceEntity
        {
            readonly Race race; readonly ItemSystem sys; readonly List<Step> steps = new List<Step>(); Action setup; bool didSetup; float t, raceT; readonly float delay = F(Arg("-itemDelay"), 1.3f); List<float> shotTimes; string shotDir; int shotN;
            public void Shots(List<float> times, string dir) { shotTimes = times; shotDir = dir; try { System.IO.Directory.CreateDirectory(dir); } catch (Exception) { } }
            public ScenarioRunner(Race r, ItemSystem s) { race = r; sys = s; }
            public void At(float time, Action fn) { steps.Add(new Step { t = time, fn = fn }); }

            public void Update(float dt, Race r)
            {
                if (race.phase == RacePhase.Countdown) return;
                raceT += dt; if (raceT < delay) return;          // let the GO banner fade first
                if (!didSetup) { didSetup = true; foreach (var rc in race.racers) { rc.controller = null; rc.autoCtl = false; rc.scripted = null; } race.autopilot = false; if (setup != null) setup(); SnapCamera(); }
                t += dt;
                foreach (var s in steps) if (!s.done && t >= s.t) { s.done = true; s.fn(); }
                while (shotTimes != null && shotN < shotTimes.Count && t >= shotTimes[shotN]) { shotN++; string file = System.IO.Path.Combine(shotDir, "item-" + shotN + ".png"); ScreenCapture.CaptureScreenshot(file); Debug.Log("[ITEMSHOT] " + file + " t=" + t.ToString("F2")); }
            }

            // ---- helpers (web: ItemTests.helpers)
            Racer P { get { return race.player; } }
            List<Racer> Others() { var l = new List<Racer>(); foreach (var r in race.racers) if (r != race.player) l.Add(r); return l; }
            float Straight(float minLen)
            {
                var tr = race.track; int n = tr.N, need = Mathf.CeilToInt(minLen / tr.ds), run = 0;
                for (int i = 0; i < n * 2; i++) { if (Mathf.Abs(tr.curv[i % n]) < 0.004f) { run++; if (run >= need) return ((i - need + 1 + n) % n) * tr.ds; } else run = 0; }
                return 100f;
            }
            void Put(Racer r, float s, float lat = 0f, float speed = 0f)
            {
                var tr = race.track; var fr = tr.FrameAt(s); var pl = tr.PlacementAt(s, lat * fr.hw); var k = r.kart;
                k.Teleport(pl.pos, pl.heading); k.vel = new Vector3(Mathf.Sin(pl.heading) * speed, 0f, Mathf.Cos(pl.heading) * speed); k.vF = speed;
                r.dist = fr.s; r.sPrev = fr.s; r.lapsDone = 0; r.cpIndex = 1; while (r.cpIndex < tr.checkpointCount && tr.checkpoints[r.cpIndex] <= fr.s) r.cpIndex++;
                k.invulnTime = 0f; k.stunTime = 0f; k.spinTime = 0f; k.UpdateVisual(1f, 1f / 60f);
            }
            void Drive(Racer r, float throttle = 1f)
            {
                r.scripted = (k, dt) => { var c = k.control; c.steer = 0f; c.throttle = throttle; c.brake = 0f; c.drift = false; c.useItem = false; c.ability = false; };
            }
            void Rank(params Racer[] order)
            {
                for (int i = 0; i < order.Length; i++) order[i].dist = 1000f - i * 5f;
                race.UpdatePositions(true);
            }
            Racer[] RankRest(params Racer[] head)
            {
                var all = new List<Racer>(head); foreach (var r in race.racers) if (!all.Contains(r)) all.Add(r); return all.ToArray();
            }
            void SnapCamera() { var g = Game.Instance; if (g != null && g.raceView != null && race.player != null) { race.player.kart.UpdateVisual(1f, 1f / 60f); g.raceView.chase.Snap(race.player.kart); g.raceView.chase.Apply(g.raceView.cam); } }
            void Give(Racer r, string id) { sys.GiveItem(r.kart, id); }
            void Use(Racer r) { sys.UseItem(r.kart, true); }
            void Ability(Racer r, string id) { sys.UseAbility(r.kart, true, id); }
            void AllBoxes() { foreach (var b in race.itemBoxes) { b.active = true; b.respawn = 0f; } }
            void NoBoxes() { foreach (var b in race.itemBoxes) { b.active = false; b.respawn = 1e9f; } }

            public void Scenario(string name)
            {
                var P_ = P; var oth = Others(); var A = oth[0]; var B = oth[1];
                switch (name)
                {
                    case "boxes": setup = () => { var b = race.itemBoxes[4]; Put(P_, b.s - 38f, 0f, 24f); Drive(P_); AllBoxes(); }; break;
                    case "roulette": setup = () => { NoBoxes(); var b = race.itemBoxes[5]; b.active = true; Put(P_, b.s - 14f, b.lat / race.track.FrameAt(b.s).hw, 22f); Drive(P_); }; break;
                    case "chili": setup = () => { NoBoxes(); Put(P_, Straight(260f), 0f, 20f); Drive(P_); Give(P_, "chili"); }; At(0.5f, () => Use(P_)); break;
                    case "triple": setup = () => { NoBoxes(); Put(P_, Straight(260f), 0f, 20f); Drive(P_); Give(P_, "triple"); }; At(0.5f, () => Use(P_)); break;
                    case "coconut": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 20f); Drive(P_); Put(A, s0 + 40f); Give(P_, "coconut"); }; At(0.4f, () => Use(P_)); break;
                    case "gull": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 18f); Drive(P_); Put(A, s0 + 46f, 0f, 8f); Drive(A, 0.4f); Rank(RankRest(A, P_)); Give(P_, "gull"); }; At(0.4f, () => Use(P_)); break;
                    case "warn_gull": setup = () => { NoBoxes(); float s0 = Straight(300f); Put(P_, s0 + 100f, 0f, 20f); Drive(P_); Put(A, s0, 0f, 20f); Drive(A); Rank(RankRest(P_, A)); Give(A, "gull"); }; At(0.3f, () => Use(A)); break;
                    case "crab":
                    case "slick":
                        setup = () =>
                        {
                            NoBoxes(); float s0 = Straight(300f); Put(A, s0 + 100f); Give(A, name); Use(A);
                            float tl = sys.traps[0].lat / race.track.FrameAt(s0 + 100f).hw; Put(P_, s0 + 58f, tl, 20f); Drive(P_);
                        }; break;
                    case "bubble": setup = () => { NoBoxes(); Put(P_, Straight(260f), 0f, 20f); Drive(P_); Give(P_, "bubble"); }; At(0.4f, () => Use(P_)); break;
                    case "jelly": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 16f); Drive(P_); Put(A, s0 + 9f, 0.5f, 10f); Drive(A, 0.6f); Put(B, s0 + 6f, -0.5f, 10f); Drive(B, 0.6f); Give(P_, "jelly"); }; At(0.4f, () => Use(P_)); break;
                    case "storm": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 20f); Drive(P_); Put(A, s0 + 25f, 0.3f, 20f); Drive(A); Put(B, s0 + 40f, -0.3f, 20f); Drive(B); Rank(RankRest(B, A, P_)); Give(P_, "storm"); }; At(0.4f, () => Use(P_)); break;
                    case "storm_victim": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0 + 30f, 0f, 20f); Drive(P_); Put(A, s0, 0f, 20f); Drive(A); Rank(RankRest(P_, A)); Give(A, "storm"); Use(A); }; break;
                    case "anchor": setup = () => { NoBoxes(); float s0 = Straight(300f); Put(P_, s0 + 70f, 0f, 22f); Drive(P_); Put(A, s0, 0f, 18f); Drive(A); Rank(RankRest(P_)); Give(A, "anchor"); Use(A); }; break;
                    case "overclock": setup = () => { NoBoxes(); Put(P_, Straight(260f), 0f, 20f); Drive(P_); }; At(0.4f, () => Ability(P_, "overclock")); break;
                    case "foghorn": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 15f); Drive(P_); Put(A, s0 + 10f, 0.5f, 14f); Drive(A, 0.6f); Put(B, s0 + 7f, -0.5f, 14f); Drive(B, 0.6f); }; At(0.4f, () => Ability(P_, "foghorn")); break;
                    case "big_wave": setup = () => { NoBoxes(); float s0 = Straight(300f); Put(P_, s0, 0f, 20f); Drive(P_); Put(A, s0 + 50f, 0.2f, 14f); Drive(A, 0.5f); }; At(0.4f, () => Ability(P_, "big_wave")); break;
                    case "ink_cloud": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0 + 40f, 0f, 20f); Drive(P_); Put(A, s0, 0f, 20f); Drive(A); Rank(RankRest(P_, A)); }; At(0.3f, () => Ability(A, "ink_cloud")); break;
                    case "magnet":
                        setup = () => { NoBoxes(); var c0 = race.track.coins[0]; Put(P_, c0.s - 6f, 0f, 18f); Drive(P_); Put(A, c0.s + 8f, 0.2f, 18f); Drive(A, 0.7f); Give(A, "storm"); };
                        At(0.3f, () => Ability(P_, "magnet")); break;
                    case "hot_pie": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 20f); Drive(P_); Put(A, s0 + 45f); }; At(0.4f, () => Ability(P_, "hot_pie")); break;
                    case "ghost_run": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 20f); Drive(P_); Put(A, s0 + 6f, 0.25f, 20f); Drive(A, 0.9f); }; At(0.4f, () => Ability(P_, "ghost_run")); break;
                    case "parrot": setup = () => { NoBoxes(); float s0 = Straight(260f); Put(P_, s0, 0f, 18f); Drive(P_); Put(A, s0 + 80f); Rank(RankRest(A, P_)); }; At(0.4f, () => Ability(P_, "parrot")); break;
                    default: Debug.LogWarning("[ItemScenarios] unknown scenario " + name); break;
                }
            }
        }
    }
}
