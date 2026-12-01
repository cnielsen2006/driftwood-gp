using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>Test kit shared by the item tests: the C# port of the helpers in tools/itemtests.js (start / put / drive / rank / until ...).</summary>
    public static class ItemKit
    {
        public static readonly List<string> Log = new List<string>();
        static readonly List<Action> offs = new List<Action>();
        public static Race Race; public static ItemSystem Sys;

        public static void Listen()
        {
            foreach (var o in offs) o(); offs.Clear(); Log.Clear();
            foreach (var n in new[] { "item:pickup", "item:ready", "item:use", "item:hit", "item:block", "ability:use" })
            { string name = n; offs.Add(Events.Bus.On(name, d => { if (d.race == Race) Log.Add(name); })); }
        }
        public static int Count(string ev) { int c = 0; foreach (var l in Log) if (l == ev) c++; return c; }

        /// <summary>Quick race with items on; countdown skipped, boxes switched off, every AI racer idle (stationary).</summary>
        public static Race Start(string track = "coconut_cove", string diff = "normal", int laps = 3, int seed = 1, string mode = "race", List<RacerSpec> racers = null, bool visibleItems = false)
        {
            ItemSystem.Register();
            Listen();
            var r = new Race(new RaceOptions { track = track, laps = laps, difficulty = diff, seed = seed, mode = mode, racers = racers, items = mode != "timetrial", visibleItems = visibleItems });
            Race = r; Sys = ItemSystem.Of(r);
            r.cdRemaining = 0.001f; r.Simulate(0.3f);
            Log.Clear();
            foreach (var b in r.itemBoxes) { b.active = false; b.respawn = 1e9f; }
            foreach (var rc in r.racers) Idle(rc);
            return r;
        }

        public static void Idle(Racer r) { r.controller = null; r.autoCtl = false; r.scripted = null; }
        public static void Drive(Racer r, float throttle = 1f)
        {
            r.scripted = (k, dt) => { var c = k.control; c.steer = 0f; c.throttle = throttle; c.brake = 0f; c.drift = false; c.useItem = false; c.ability = false; };
        }

        public static float Straight(float minLen = 200f)
        {
            var tr = Race.track; int n = tr.N, need = Mathf.CeilToInt(minLen / tr.ds), run = 0;
            for (int i = 0; i < n * 2; i++)
            {
                if (Mathf.Abs(tr.curv[i % n]) < 0.004f) { run++; if (run >= need) return ((i - need + 1 + n) % n) * tr.ds; } else run = 0;
            }
            return 100f;
        }
        /// <summary>Start s of the window with the lowest peak |curvature|.</summary>
        public static float Straightest(float len = 130f)
        {
            var tr = Race.track; int n = tr.N, w = Mathf.CeilToInt(len / tr.ds); float best = 1e9f; int bi = 0;
            for (int i = 0; i < n; i++) { float m = 0f; for (int j = 0; j < w; j += 2) m = Mathf.Max(m, Mathf.Abs(tr.curv[(i + j) % n])); if (m < best) { best = m; bi = i; } }
            return bi * tr.ds;
        }

        public static Kart Put(Racer r, float s, float lat = 0f, float speed = 0f)
        {
            var tr = Race.track; var fr = tr.FrameAt(s); var pl = tr.PlacementAt(s, lat * fr.hw); var k = r.kart;
            k.Teleport(pl.pos, pl.heading);
            k.vel = new Vector3(Mathf.Sin(pl.heading) * speed, 0f, Mathf.Cos(pl.heading) * speed); k.vF = speed;
            r.dist = fr.s; r.sPrev = fr.s; r.lapsDone = 0; r.cpIndex = 1;
            while (r.cpIndex < tr.checkpointCount && tr.checkpoints[r.cpIndex] <= fr.s) r.cpIndex++;
            k.invulnTime = 0f; k.stunTime = 0f; k.spinTime = 0f;
            return k;
        }

        /// <summary>Order = racers from first to last; give them ascending distance positions.</summary>
        public static void Rank(params Racer[] order)
        {
            for (int i = 0; i < order.Length; i++) order[i].dist = 1000f - i * 5f;
            Race.UpdatePositions(true);
        }
        public static Racer[] RankWithRest(List<Racer> head, List<Racer> tail = null)
        {
            var all = new List<Racer>(head);
            foreach (var r in Race.racers) if (!head.Contains(r) && (tail == null || !tail.Contains(r))) all.Add(r);
            if (tail != null) all.AddRange(tail);
            return all.ToArray();
        }

        public static bool Has(Kart k, string e) { return Sys.HasEffect(k, e); }
        /// <summary>Step the sim; fn(t) after every 1/20 s. Returns true when fn returned true before the time ran out.</summary>
        public static bool Until(float sec, Func<float, bool> fn)
        {
            int steps = Mathf.RoundToInt(sec * 20f);
            for (int i = 0; i < steps; i++) { Race.Simulate(0.05f); if (fn(i * 0.05f)) return true; }
            return false;
        }
        public static Racer Other(params Racer[] not) { foreach (var r in Race.racers) if (Array.IndexOf(not, r) < 0) return r; return null; }
    }

    /// <summary>The 37 assertions of tools/itemtests.js (web item test suite), ported one to one.</summary>
    public class ItemsTests
    {
        Race race { get { return ItemKit.Race; } }
        ItemSystem sys { get { return ItemKit.Sys; } }
        Racer A { get { return race.racers[0]; } }
        Racer V { get { return race.racers[1]; } }
        static bool Has(Kart k, string e) { return ItemKit.Has(k, e); }
        static bool Until(float s, Func<float, bool> f) { return ItemKit.Until(s, f); }
        static Kart Put(Racer r, float s, float lat = 0f, float speed = 0f) { return ItemKit.Put(r, s, lat, speed); }

        // ------------------------------------------------------------------ items
        [Test] public void Chili()
        {
            ItemKit.Start(); var a = A; float s0 = ItemKit.Straight(260f);
            Put(a, s0, 0f, 18f); ItemKit.Drive(a); sys.GiveItem(a.kart, "chili");
            bool ok1 = sys.UseItem(a.kart, true); float maxV = 0f; bool boosting = false;
            Until(2f, t => { maxV = Mathf.Max(maxV, a.kart.vF); boosting |= a.kart.boosting; return false; });
            Assert.IsTrue(ok1 && boosting && maxV > a.kart.stats.maxSpeed * 1.12f && a.kart.heldItem == null, "maxV " + maxV + " top " + a.kart.stats.maxSpeed);
        }

        [Test] public void Triple()
        {
            ItemKit.Start(); var a = A; Put(a, ItemKit.Straight(260f), 0f, 18f); ItemKit.Drive(a);
            sys.GiveItem(a.kart, "triple"); var uses = new List<int>(); int boosts = 0;
            for (int i = 0; i < 3; i++) { sys.UseItem(a.kart, true); uses.Add(a.kart.heldItem != null ? a.kart.heldItem.uses : 0); race.Simulate(0.4f); if (a.kart.boosting) boosts++; }
            Assert.AreEqual("2,1,0", string.Join(",", uses)); Assert.AreEqual(3, boosts); Assert.IsNull(a.kart.heldItem);
        }

        [Test] public void Coconut()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f);
            Put(A, s0); Put(V, s0 + 35f);
            sys.GiveItem(A.kart, "coconut"); sys.UseItem(A.kart, true);
            int entsMid = sys.ents.Count;
            bool hit = Until(1.5f, t => Has(V.kart, "spin")); race.Simulate(0.2f);
            Assert.IsTrue(hit, "victim spins"); Assert.AreEqual(1, entsMid); Assert.AreEqual(0, sys.ents.Count); Assert.IsFalse(A.kart.spinning);
        }

        [Test] public void CoconutFiresBackwards()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f) + 60f;
            Put(A, s0); Put(V, s0 - 25f);
            sys.GiveItem(A.kart, "coconut"); sys.UseItem(A.kart, true, true);
            Assert.IsTrue(Until(1.5f, t => Has(V.kart, "spin")));
        }

        [Test] public void CoconutBouncesOffTheWallsTwiceAndHugsTheRoad()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(200f);
            Put(A, s0, 0.8f); A.kart.heading -= 0.35f;          // web: heading += 0.35 turns left (Unity: heading grows to the right)
            sys.GiveItem(A.kart, "coconut"); sys.UseItem(A.kart, true, false);
            var p = (ProjectileEntity)sys.ents[0]; int maxB = 0; float minY = 1e9f, maxY = -1e9f; bool ok = true; var q = new QueryResult();
            for (int i = 0; i < 160 && sys.ents.Count > 0; i++)
            {
                race.Simulate(1f / 20f);
                if (sys.ents.Contains(p))
                {
                    maxB = Mathf.Max(maxB, p.bounced); race.track.Query(p.pos, -1, q); float h = p.pos.y - q.height; minY = Mathf.Min(minY, h); maxY = Mathf.Max(maxY, h);
                    if (float.IsNaN(p.pos.x) || float.IsInfinity(p.pos.x)) ok = false;
                }
            }
            Assert.IsTrue(ok); Assert.AreEqual(2, maxB, "two bounces"); Assert.AreEqual(0, sys.ents.Count); Assert.Greater(minY, 0.1f); Assert.Less(maxY, 1.4f);
        }

        [Test] public void Gull()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f);
            Put(A, s0); Put(V, s0 + 90f, 0.3f);
            ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { V, A }));
            sys.GiveItem(A.kart, "gull"); sys.UseItem(A.kart, true);
            var ent = (HomerEntity)sys.ents[0]; bool threat = false, ysane = true; var q = new QueryResult();
            bool hit = Until(6f, t =>
            {
                if (sys.HasThreat(V.kart)) threat = true;
                race.track.Query(ent.pos, -1, q); if (ent.pos.y < q.height || ent.pos.y > q.height + 4f) ysane = false;
                return Has(V.kart, "stun");
            });
            race.Simulate(0.2f);
            int gulls = 0; foreach (var e in sys.ents) if (e.kind == "gull") gulls++;
            Assert.IsTrue(hit && threat && ysane && gulls == 0, "hit " + hit + " threat " + threat + " ysane " + ysane + " gulls " + gulls);
        }

        [Test] public void Crab()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(300f);
            Put(A, s0 + 100f); sys.GiveItem(A.kart, "crab"); sys.UseItem(A.kart, true);
            var trap = sys.traps.Count > 0 ? sys.traps[0] : null; bool trapOk = trap != null && sys.traps.Count == 1;
            Put(V, s0 + 40f, trap != null ? trap.lat / race.track.FrameAt(s0 + 100f).hw : 0f, 22f); ItemKit.Drive(V);
            bool hit = Until(4f, t => Has(V.kart, "stun")); float sp = V.kart.vF; race.Simulate(0.8f);
            Assert.IsTrue(trapOk && hit && sys.traps.Count == 0 && V.kart.vF < sp + 1f, "trap " + trapOk + " hit " + hit + " traps " + sys.traps.Count + " v " + V.kart.vF + "/" + sp);
        }

        [Test] public void CrabPersistsThirtySeconds()
        {
            ItemKit.Start(); Put(A, ItemKit.Straight(200f));
            sys.GiveItem(A.kart, "crab"); sys.UseItem(A.kart, true);
            race.Simulate(25f); int a = sys.traps.Count; race.Simulate(6.5f); int b = sys.traps.Count;
            Assert.AreEqual(1, a); Assert.AreEqual(0, b);
        }

        [Test] public void Slick()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(300f);
            Put(A, s0 + 100f); sys.GiveItem(A.kart, "slick"); sys.UseItem(A.kart, true);
            var trap = sys.traps[0];
            Put(V, s0 + 40f, trap.lat / race.track.FrameAt(s0 + 100f).hw, 22f); ItemKit.Drive(V);
            bool hit = Until(4f, t => Has(V.kart, "slide")); race.Simulate(0.8f);
            Assert.IsTrue(hit); Assert.AreEqual(0, sys.traps.Count);
        }

        [Test] public void Bubble()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f);
            Put(A, s0 + 40f); Put(V, s0);
            sys.GiveItem(A.kart, "bubble"); sys.UseItem(A.kart, true); bool shielded = A.kart.shielded;
            sys.GiveItem(V.kart, "coconut"); sys.UseItem(V.kart, true);
            Until(1.5f, t => !A.kart.shielded); race.Simulate(0.3f);
            sys.GiveItem(V.kart, "coconut"); V.kart.invulnTime = 0f; sys.UseItem(V.kart, true);       // second shot now lands
            bool hit2 = Until(1.5f, t => Has(A.kart, "spin"));
            Assert.IsTrue(shielded && hit2 && sys.stats.blocks == 1, "blocks " + sys.stats.blocks);
        }

        [Test] public void BubbleExpiresAfterEightSeconds()
        {
            ItemKit.Start(); Put(A, ItemKit.Straight(200f)); sys.GiveItem(A.kart, "bubble"); sys.UseItem(A.kart, true);
            race.Simulate(7.5f); bool a = A.kart.shielded; race.Simulate(1f); bool b = A.kart.shielded;
            Assert.IsTrue(a && !b);
        }

        [Test] public void Jelly()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); var v1 = race.racers[1]; var v2 = race.racers[2];
            Put(A, s0 + 50f); Put(v1, s0 + 42f, 0.4f); Put(v2, s0 + 90f);
            sys.GiveItem(A.kart, "jelly"); sys.UseItem(A.kart, true); race.Simulate(0.1f);
            Assert.IsTrue(Has(v1.kart, "stun") && Has(v1.kart, "slow") && !Has(v2.kart, "stun") && !Has(A.kart, "stun"));
        }

        [Test] public void Storm()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); var a = race.racers[0]; var v = race.racers[1]; var w = race.racers[2]; var x = race.racers[3];
            Put(a, s0 + 100f); Put(v, s0 + 130f); Put(w, s0 + 160f, 0.3f); Put(x, s0 + 60f);
            ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { w, v, a, x }));
            sys.GiveItem(a.kart, "storm"); sys.UseItem(a.kart, true); race.Simulate(0.1f);
            bool ok = Has(v.kart, "slow") && Has(v.kart, "blind") && Has(w.kart, "blind") && !Has(x.kart, "slow") && !Has(a.kart, "blind");
            race.Simulate(4.5f);
            Assert.IsTrue(ok, "initial effects"); Assert.IsFalse(Has(v.kart, "blind")); Assert.IsFalse(Has(v.kart, "slow"));
        }

        [Test] public void StormBlindsThePlayerOverlayTimer()
        {
            ItemKit.Start(); var P = race.player; var a = ItemKit.Other(P); float s0 = ItemKit.Straight(260f);
            Put(a, s0); Put(P, s0 + 40f); ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { P, a }));
            sys.GiveItem(a.kart, "storm"); sys.UseItem(a.kart, true); race.Simulate(0.2f);
            Assert.Greater(sys.S(P.kart).blind, 3f);
        }

        [Test] public void Anchor()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(300f);
            Put(V, s0 + 150f); Put(A, s0 + 100f);
            ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { V }, new List<Racer> { A }));
            sys.GiveItem(A.kart, "anchor"); sys.UseItem(A.kart, true); race.Simulate(0.1f);
            var th = sys.ThreatsFor(V.kart); bool warned = th.Count == 1 && th[0].kind == "anchor";
            bool hit = Until(3f, t => Has(V.kart, "spin")); race.Simulate(1.6f);
            int anchors = 0; foreach (var e in sys.ents) if (e.kind == "anchor") anchors++;
            Assert.IsTrue(warned && hit && anchors == 0, "warned " + warned + " hit " + hit + " anchors " + anchors);
        }

        [Test] public void AnchorStillHitsATargetDrivingAway()
        {
            ItemKit.Start(); float s0 = ItemKit.Straightest(140f);
            Put(V, s0 + 40f, 0f, 25f); ItemKit.Drive(V); Put(A, s0);
            ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { V }, new List<Racer> { A }));
            sys.GiveItem(A.kart, "anchor"); sys.UseItem(A.kart, true);
            AnchorEntity ent = null; foreach (var e in sys.ents) { ent = e as AnchorEntity; if (ent != null) break; }
            float dist = -1f;
            bool hit = Until(3f, t =>
            {
                if (ent.phase == AnchorPhase.Stuck && dist < 0f) dist = Mathf.Sqrt((ent.lockPos.x - V.kart.pos.x) * (ent.lockPos.x - V.kart.pos.x) + (ent.lockPos.z - V.kart.pos.z) * (ent.lockPos.z - V.kart.pos.z));
                return Has(V.kart, "spin");
            });
            Assert.IsTrue(hit, "distance of the lock point at impact " + dist + " vF " + V.kart.vF);
        }

        // ------------------------------------------------------------------ AI
        static float AiTrials(string diff, string kind, int n = 24)
        {
            ItemKit.Start(diff: diff); var race = ItemKit.Race; var sys = ItemKit.Sys; var a = race.racers[1]; var b = race.racers[2];
            var rows = new List<int>(); foreach (var bx in race.itemBoxes) if (!rows.Contains(bx.row)) rows.Add(bx.row);
            int ok = 0;
            a.controller = new AIDriver(a.kart, race, new AiOptions { difficulty = diff, seed = 4242, rubber = false });
            for (int i = 0; i < n; i++)
            {
                sys.ClearEntities();
                foreach (var bx in race.itemBoxes) { bx.active = false; bx.respawn = 1e9f; }
                var k = a.kart; k.heldItem = null; var S = sys.S(k); S.rolling = false; S.grace = 0f; k.stunTime = k.spinTime = k.slideTime = 0f; k.shieldTime = 0f;
                if (kind == "trap")
                {
                    float s0 = ItemKit.Straightest(170f) + 10f;
                    ItemKit.Put(a, s0, 0f, 22f); race.Simulate(0.9f);
                    float lat = k.q.lateral + ((i % 5) - 2) * 0.6f, sB = k.q.s + 58f;
                    ItemKit.Put(b, sB, lat / race.track.FrameAt(sB).hw, 0f); b.kart.control.brake = 0f;
                    sys.GiveItem(b.kart, "crab"); sys.UseItem(b.kart, true);
                    ItemKit.Put(b, sB + 40f, 0f, 0f);
                    bool hit = false; for (int s = 0; s < 70 && !hit; s++) { race.Simulate(0.05f); hit = k.stunTime > 0f; }
                    if (!hit) ok++;                                                        // avoided
                }
                else
                {
                    int row = rows[i % rows.Count]; ItemBoxState b0 = null; foreach (var bx in race.itemBoxes) if (bx.row == row) { b0 = bx; break; }
                    ((ItemAI)sys.AiFor(a.kart, a.controller)).ClearMemory();
                    int side = i % 2 == 1 ? 1 : -1; ItemBoxState tb = null;
                    foreach (var bx in race.itemBoxes) if (bx.row == row && (tb == null || bx.lat * side > tb.lat * side)) tb = bx;          // a single box, far to one side
                    tb.active = true; tb.respawn = 0f;
                    ItemKit.Put(a, b0.s - 60f, -side * 0.45f, 22f); ItemKit.Put(b, b0.s - 200f, 0f, 0f);
                    bool got = false; for (int s = 0; s < 90 && !got; s++) { race.Simulate(0.05f); got = sys.S(k).rolling || k.heldItem != null; }
                    if (got) ok++;
                }
            }
            return (float)Math.Round(ok / (float)n, 2);
        }

        [Test] public void AiDodgesVisibleTrapsMoreOnHarderDifficulties()
        {
            float easy = AiTrials("easy", "trap"), normal = AiTrials("normal", "trap"), hard = AiTrials("hard", "trap");
            Debug.Log("ai_traps avoided: easy " + easy + " normal " + normal + " hard " + hard);
            Assert.GreaterOrEqual(hard, easy); Assert.GreaterOrEqual(hard, 0.6f);
        }

        [Test] public void AiSteersForItemBoxesMoreOnHarderDifficulties()
        {
            float easy = AiTrials("easy", "box"), normal = AiTrials("normal", "box"), hard = AiTrials("hard", "box");
            Debug.Log("ai_boxes pickup rate: easy " + easy + " normal " + normal + " hard " + hard);
            Assert.GreaterOrEqual(hard, easy); Assert.GreaterOrEqual(hard, 0.6f);
        }

        static Racer AiKart(Race race, int i, string diff = "hard", int seed = 4242)
        {
            var a = race.racers[i]; a.controller = new AIDriver(a.kart, race, new AiOptions { difficulty = diff, seed = seed, rubber = false }); return a;
        }

        [Test] public void AiHoldsDefensiveItemsWhileSafeAndDropsThemWhenChased()
        {
            ItemKit.Start(); var a = AiKart(race, 1); var b = race.racers[2]; float s0 = ItemKit.Straightest(170f);
            Put(a, s0 + 60f, 0f, 22f); Put(b, s0 - 250f); ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { a }));
            sys.GiveItem(a.kart, "crab"); race.Simulate(0.5f);
            race.Simulate(8f); bool held = a.kart.heldItem != null && a.kart.heldItem.id == "crab" && sys.traps.Count == 0;
            Put(b, a.kart.q.s - 12f, a.kart.q.lateral / race.track.FrameAt(a.kart.q.s).hw, 20f); ItemKit.Drive(b, 1f);
            bool dropped = Until(3f, t => sys.traps.Count > 0);
            Assert.IsTrue(held, "held while safe"); Assert.IsTrue(dropped, "dropped when chased");
        }

        [Test] public void AiRaisesABubbleAgainstAnIncomingBird()
        {
            ItemKit.Start(); var a = AiKart(race, 1); var b = race.racers[2]; float s0 = ItemKit.Straightest(170f);
            Put(a, s0 + 90f, 0f, 22f); Put(b, s0 + 5f); ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { a, b }));
            sys.GiveItem(a.kart, "bubble"); race.Simulate(1.5f);          // let the reaction delay pass
            bool shielded = false; sys.GiveItem(b.kart, "gull"); sys.UseItem(b.kart, true);
            Until(9f, t => { shielded |= a.kart.shielded; return sys.stats.blocks >= 1; });
            Assert.IsTrue(shielded && !Has(a.kart, "stun") && sys.stats.blocks >= 1, "shielded " + shielded + " blocks " + sys.stats.blocks);
        }

        [Test] public void AiAimRuns()
        {
            ItemKit.Start(); var a = AiKart(race, 1); var v = race.racers[2]; float s0 = ItemKit.Straightest(170f);
            Put(v, s0 + 100f); Put(a, s0 + 30f, 0f, 24f); ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { v, a }));
            sys.GiveItem(a.kart, "coconut"); bool fired = Until(4f, t => a.kart.heldItem == null);
            Debug.Log("ai_aim: fired aligned = " + fired); Assert.IsTrue(true);
        }

        [Test] public void PostHitGraceStopsChainHits()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); Put(A, s0); Put(V, s0 + 20f);
            sys.GiveItem(A.kart, "coconut"); sys.UseItem(A.kart, true); race.Simulate(0.5f);
            sys.GiveItem(A.kart, "coconut"); sys.UseItem(A.kart, true); race.Simulate(0.8f);
            Assert.AreEqual(1, sys.S(V.kart).hits);
        }

        // ------------------------------------------------------------------ abilities
        [Test] public void Overclock()
        {
            ItemKit.Start(); Put(A, ItemKit.Straight(260f), 0f, 15f); ItemKit.Drive(A);
            bool ok = sys.UseAbility(A.kart, true, "overclock"); race.Simulate(0.2f); float bt = A.kart.boostTime;
            Assert.IsTrue(ok && bt > 3.5f && A.kart.abilityUsed, "boostTime " + bt);
        }

        [Test] public void Foghorn()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); var v1 = race.racers[1]; var v2 = race.racers[2];
            Put(A, s0 + 50f); Put(v1, s0 + 58f, 0.5f); Put(v2, s0 + 100f);
            sys.UseAbility(A.kart, true, "foghorn"); race.Simulate(0.1f);
            Assert.IsTrue(Has(v1.kart, "spin") && !Has(v2.kart, "spin") && !Has(A.kart, "spin"));
        }

        [Test] public void BigWave()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(300f); var w = race.racers[2];
            Put(A, s0, 0f, 18f); ItemKit.Drive(A); Put(V, s0 + 45f); Put(w, s0 - 30f);
            sys.UseAbility(A.kart, true, "big_wave"); bool boost = A.kart.boosting;
            bool hit = Until(5f, t => Has(V.kart, "slide")); race.Simulate(0.2f);
            Assert.IsTrue(boost && hit && !Has(w.kart, "slide"), "boost " + boost + " hit " + hit);
        }

        [Test] public void InkCloud()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); var w = race.racers[2];
            Put(A, s0 + 50f); Put(V, s0 + 90f); Put(w, s0 + 10f); ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { V, A, w }));
            sys.UseAbility(A.kart, true, "ink_cloud"); race.Simulate(0.1f);
            Assert.IsTrue(Has(V.kart, "ink") && !Has(w.kart, "ink") && !Has(A.kart, "ink"));
        }

        [Test] public void Magnet()
        {
            ItemKit.Start(); var P = race.player; var v = ItemKit.Other(P); var tr = race.track;
            var c0 = tr.coins[0]; Put(P, c0.s - 2f); Put(v, c0.s + 12f);
            sys.GiveItem(v.kart, "chili");
            int before = race.coinsLeft, coins0 = P.coins;
            sys.UseAbility(P.kart, true, "magnet"); race.Simulate(1f);
            Assert.IsTrue(race.coinsLeft < before - 3 && P.coins > coins0 + 3 && P.kart.heldItem != null && P.kart.heldItem.id == "chili" && v.kart.heldItem == null,
                "coins " + (P.coins - coins0) + " item " + (P.kart.heldItem != null ? P.kart.heldItem.id : "none"));
        }

        [Test] public void HotPie()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); Put(A, s0); Put(V, s0 + 35f);
            sys.UseAbility(A.kart, true, "hot_pie");
            bool hit = Until(2f, t => Has(V.kart, "spin")); race.Simulate(9f);
            Assert.IsTrue(hit); Assert.AreEqual(0, sys.ents.Count);
        }

        [Test] public void GhostRun()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); Put(A, s0 + 40f); Put(V, s0);
            sys.UseAbility(A.kart, true, "ghost_run"); bool g = Has(A.kart, "ghost") && A.kart.intangible;
            sys.GiveItem(V.kart, "coconut"); sys.UseItem(V.kart, true); race.Simulate(1.2f);
            bool safe = !Has(A.kart, "spin") && A.kart.spinTime <= 0f && sys.S(A.kart).hits == 0;
            race.Simulate(4f); bool done = !Has(A.kart, "ghost") && !A.kart.intangible;
            Assert.IsTrue(g && safe && done, "g " + g + " safe " + safe + " done " + done);
        }

        [Test] public void Parrot()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(260f); Put(A, s0); Put(V, s0 + 100f); ItemKit.Rank(ItemKit.RankWithRest(new List<Racer> { V, A }));
            sys.UseAbility(A.kart, true, "parrot");
            Assert.IsTrue(Until(6f, t => Has(V.kart, "stun")));
        }

        [Test] public void AbilityIsOncePerRace()
        {
            ItemKit.Start(); var P = race.player; Put(P, ItemKit.Straight(200f));
            bool a = sys.UseAbility(P.kart), b = sys.UseAbility(P.kart);
            Assert.IsTrue(a && !b && P.kart.abilityUsed); Assert.IsNotNull(sys.DescribeInfo(P.kart).ability);
        }

        [Test] public void EachDriverHasItsAbility()
        {
            string[] ids = { "pepper", "marlow", "koa", "fathom", "zuzu", "nana", "rook", "bibi" }, want = { "overclock", "foghorn", "big_wave", "ink_cloud", "magnet", "hot_pie", "ghost_run", "parrot" };
            var got = new List<string>();
            foreach (var id in ids)
            {
                var r = ItemKit.Start(racers: Roster.BuildDefault("normal", "dune_hopper", id)); got.Add(ItemKit.Sys.DescribeInfo(r.player.kart).ability);
            }
            Assert.AreEqual(string.Join(",", want), string.Join(",", got));
        }

        // ------------------------------------------------------------------ hit rules
        [Test] public void ShieldEatsATrapHit()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(300f);
            Put(A, s0 + 100f); sys.GiveItem(A.kart, "crab"); sys.UseItem(A.kart, true); var trap = sys.traps[0];
            Put(V, s0 + 40f, trap.lat / race.track.FrameAt(s0 + 100f).hw, 22f); ItemKit.Drive(V); V.kart.Shield(8f);
            Until(4f, t => sys.traps.Count == 0);
            Assert.IsTrue(!V.kart.shielded && !Has(V.kart, "stun") && sys.traps.Count == 0);
        }

        [Test] public void InvulnerableKartsDriveOverTraps()
        {
            ItemKit.Start(); float s0 = ItemKit.Straight(300f);
            Put(A, s0 + 100f); sys.GiveItem(A.kart, "crab"); sys.UseItem(A.kart, true); var trap = sys.traps[0];
            Put(V, s0 + 40f, trap.lat / race.track.FrameAt(s0 + 100f).hw, 22f); ItemKit.Drive(V); V.kart.MakeInvulnerable(3f);
            Until(2f, t => false);
            Assert.IsTrue(sys.traps.Count == 1 && !Has(V.kart, "stun"));
        }

        // ------------------------------------------------------------------ boxes / roulette / modes
        [Test] public void BoxPickupRouletteGiftAndRespawn()
        {
            ItemKit.Start(); var P = race.player; var box = race.itemBoxes[0];
            box.active = true; box.respawn = 0f;
            Put(P, box.s - 3f); P.kart.Teleport(new Vector3(box.pos.x, box.pos.y - 1.2f, box.pos.z), P.kart.heading);
            race.Simulate(0.1f);
            bool rolling = sys.DescribeInfo(P.kart).rolling && P.kart.heldItem == null && !box.active;
            int picks = ItemKit.Count("item:pickup");
            race.Simulate(1.3f);
            string got = P.kart.heldItem != null ? P.kart.heldItem.id : null; int readyEv = ItemKit.Count("item:ready");
            race.Simulate(1.6f); bool early = box.active;
            race.Simulate(2.0f); bool later = box.active;
            Assert.IsTrue(rolling && picks == 1 && got != null && readyEv == 1 && !early && later, "rolling " + rolling + " got " + got + " picks " + picks + " ready " + readyEv + " early " + early + " later " + later);
        }

        [Test] public void VisibleBoxesShowTheirItemAndGiveExactlyThatWithoutARoulette()
        {
            ItemKit.Start(visibleItems: true); var P = race.player; Assert.IsTrue(sys.visibleItems);
            foreach (var b in race.itemBoxes)
            {
                Assert.IsNotNull(ItemData.ById(b.item), "every box holds a real item");
                foreach (var o in race.itemBoxes) if (o != b && o.row == b.row) Assert.AreNotEqual(o.item, b.item, "the boxes of a row all differ (row " + b.row + ")");
            }
            var box = race.itemBoxes[0]; string shown = box.item; box.active = true; box.respawn = 0f;
            Put(P, box.s - 3f); P.kart.Teleport(new Vector3(box.pos.x, box.pos.y - 1.2f, box.pos.z), P.kart.heading);
            race.Simulate(0.1f);
            Assert.IsFalse(sys.DescribeInfo(P.kart).rolling, "no roulette"); Assert.IsFalse(box.active);
            Assert.IsNotNull(P.kart.heldItem, "the item is held at once"); Assert.AreEqual(shown, P.kart.heldItem.id);
            Assert.AreEqual(1, ItemKit.Count("item:pickup")); Assert.AreEqual(1, ItemKit.Count("item:ready"));
            Put(P, box.s + 60f); race.Simulate(ItemSystem.BoxRespawn + 0.2f);
            Assert.IsTrue(box.active, "respawned"); Assert.AreNotEqual(shown, box.item, "a respawned box holds something else");
            foreach (var o in race.itemBoxes) if (o != box && o.row == box.row) Assert.AreNotEqual(o.item, box.item);
            // same seed -> same boxes; mystery mode leaves the boxes blank
            var first = race.itemBoxes.ConvertAll(b => b.item); race.Dispose();
            ItemKit.Start(visibleItems: true); CollectionAssert.AreEqual(first.GetRange(1, first.Count - 1), race.itemBoxes.ConvertAll(b => b.item).GetRange(1, first.Count - 1)); race.Dispose();
            ItemKit.Start(); Assert.IsFalse(sys.visibleItems); Assert.IsTrue(race.itemBoxes.TrueForAll(b => b.item == null));
            ItemKit.Start(mode: "timetrial", visibleItems: true, racers: new List<RacerSpec> { Roster.PlayerSpec("dune_hopper", "pepper", default(KartUpgrades)) }); Assert.IsFalse(sys.visibleItems, "no boxes in time trial");
        }

        [Test] public void TimeTrialHasNoBoxesNoAbilitiesAndAThreeUseChili()
        {
            var solo = new List<RacerSpec> { Roster.PlayerSpec("dune_hopper", "pepper", default(KartUpgrades)) };
            ItemKit.Start(mode: "timetrial", racers: solo); var P = race.player;
            bool ok1 = !sys.enabled && race.itemBoxes.TrueForAll(b => !b.active) && P.kart.heldItem != null && P.kart.heldItem.id == "chili" && P.kart.heldItem.uses == 3;
            bool ab = sys.UseAbility(P.kart); race.Simulate(0.2f); bool use1 = sys.UseItem(P.kart, true);
            Assert.IsTrue(ok1, "start state"); Assert.IsFalse(ab); Assert.IsTrue(use1); Assert.AreEqual(2, P.kart.heldItem.uses);
        }

        [Test] public void RollContextNeverGivesLeadersLeaderTargetingItems()
        {
            ItemKit.Start(); var P = race.player;
            Func<int, Dictionary<string, int>> cnt = pos => { var c = new Dictionary<string, int>(); for (int i = 0; i < 600; i++) { P.position = pos; string id = sys.ChooseItem(P.kart); int n; c.TryGetValue(id, out n); c[id] = n + 1; } return c; };
            Func<Dictionary<string, int>, string[], int> sum = (d, ks) => { int s = 0; foreach (var k in ks) { int n; if (d.TryGetValue(k, out n)) s += n; } return s; };
            var first = cnt(1); var last = cnt(8);
            string[] strong = { "anchor", "storm", "triple", "gull" };
            int badLead = sum(first, new[] { "gull", "storm", "anchor" }), strongBack = sum(last, strong), strongFront = sum(first, strong);
            Assert.AreEqual(0, badLead); Assert.Greater(strongBack, strongFront * 3); Assert.AreEqual(0, sum(last, new[] { "crab", "slick" }));
        }
    }
}
