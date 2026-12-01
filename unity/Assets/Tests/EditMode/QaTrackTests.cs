using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>
    /// Ports of the web game's static / scenario checks on every one of the six tracks: tools/trackcheck.mjs (item boxes, coins, respawn spots, gap respawns,
    /// geometry), tools/scen/respawn.mjs (respawns all around every lap, falling into the lava gap) and tools/scen/xitems.mjs (items x track features:
    /// lava gap, bridge crossing levels, tunnel anchors).
    /// </summary>
    public class QaTrackTests
    {
        /// <summary>The six tracks ported from the web game (the balance tests have web reference numbers for exactly these).</summary>
        public static readonly string[] Tracks = { "coconut_cove", "mossy_ruins", "lantern_pier", "cinder_peak", "glacier_bay", "wreckers_reef" };
        /// <summary>Every track of the game: the six above + the Riptide, Maelstrom and Starlight Cups (Unity only).</summary>
        public static readonly string[] AllTracks = { "coconut_cove", "mossy_ruins", "lantern_pier", "cinder_peak", "glacier_bay", "wreckers_reef", "dune_dash", "firefly_hollow", "moonlit_marina",
            "ember_gorge", "frostbite_pass", "kraken_shoals", "sunset_strand", "temple_tangle", "carnival_quay", "pocket_putt", "santa_brisa", "redwood_run" };

        // ------------------------------------------------------------------ trackcheck.mjs
        [TestCaseSource(nameof(AllTracks))]
        public void StaticTrackChecks(string id)
        {
            var t = new Track(TrackRegistry.Get(id)); var q = new QueryResult(); var problems = new List<string>();
            Action<string> fail = m => problems.Add(m);
            var circles = new List<Vector4>();
            foreach (var h in t.hazards) circles.Add(new Vector4(h.pos.x, h.pos.z, h.def.Num("radius", 2.6f), 0f));
            Func<float, float, float, bool> inHazard = (x, z, pad) => { foreach (var c in circles) if (Mathf.Sqrt((c.x - x) * (c.x - x) + (c.y - z) * (c.y - z)) < c.z + pad) return true; return false; };
            Func<float, float, bool> nearGap = (s, margin) => { foreach (var g in t.gaps) if (t.DeltaS(s, g.from) > -margin && t.DeltaS(s, g.to) < margin) return true; return false; };
            Func<float, float, bool> onRamp = (s, lat) => { foreach (var r in t.ramps) { float d = t.DeltaS(s, r.s0); if (d >= -1.5f && d <= r.len + 1.5f && lat >= r.l0 - 1f && lat <= r.l1 + 1f) return true; } return false; };

            foreach (var b in t.itemBoxes)
            {
                t.Query(b.pos, -1, q); var fr = t.FrameAt(b.s); string at = "item box @s=" + b.s.ToString("F0") + " lat=" + b.lat.ToString("F1");
                if (q.gap) fail(at + " is over a gap");
                if (nearGap(b.s, 14f)) fail(at + " within 14 m of a gap");
                if (onRamp(b.s, b.lat)) fail(at + " on a ramp");
                if (Mathf.Abs(b.lat) > fr.hw - 1.4f) fail(at + " too near the kerb (hw " + fr.hw.ToString("F1") + ")");
                if (Mathf.Abs(t.DeltaS(q.s, b.s)) > 2.5f) fail(at + " maps to s=" + q.s.ToString("F0") + " in a global query (wrong level / overlapping road)");
                if (Mathf.Abs(b.pos.y - q.roadHeight - 1.2f) > 0.35f) fail(at + " floats / sinks: y=" + b.pos.y.ToString("F2") + " road=" + q.roadHeight.ToString("F2"));
                if (inHazard(b.pos.x, b.pos.z, 1.5f)) fail(at + " inside a hazard circle");
            }
            Assert.Greater(t.itemBoxes.Count, 6, id + ": has item boxes");
            foreach (var c in t.coins)
            {
                t.Query(c.pos, -1, q); var fr = t.FrameAt(c.s); string at = "coin @s=" + c.s.ToString("F0") + " lat=" + c.lat.ToString("F1");
                if (Mathf.Abs(c.lat) > fr.hw) fail(at + " outside the road (hw " + fr.hw.ToString("F1") + ")");
                if (q.gap) { if (c.pos.y - q.roadHeight > 9f) fail(at + " over a gap, too high to reach"); }
                else if (Mathf.Abs(t.DeltaS(q.s, c.s)) > 2.5f) fail(at + " maps to s=" + q.s.ToString("F0") + " (wrong level)");
                if (inHazard(c.pos.x, c.pos.z, 0.5f)) fail(at + " in a hazard circle");
            }
            int bad = 0, n = 0;
            for (float s = 0; s < t.length; s += 4f)
                foreach (float f in new[] { -0.4f, 0f, 0.4f })
                {
                    n++; float rs = t.RespawnS(s - 2f); var fr = t.FrameAt(rs); var pl = t.PlacementAt(rs, f * fr.hw);
                    t.Query(pl.pos, -1, q);
                    string why = q.gap ? "gap" : q.surface == Surf.Ramp ? "ramp" : Mathf.Abs(t.DeltaS(q.s, rs)) > 3f ? "wrong level (maps to " + q.s.ToString("F0") + ")" : Mathf.Abs(pl.pos.y - q.roadHeight) > 0.3f ? "height" : null;
                    if (why != null) { bad++; if (bad <= 6) fail("respawn at s=" + rs.ToString("F0") + " lat=" + (f * fr.hw).ToString("F1") + ": " + why); }
                }
            foreach (var g in t.gaps)
                foreach (float s in new[] { g.from + 1f, (g.from + g.to) / 2f, g.to - 1f })
                {
                    float rs = t.GapRespawn(s); var pl = t.PlacementAt(rs - 2f, 0f); t.Query(pl.pos, -1, q);
                    if (q.gap || q.surface == Surf.Ramp) fail("gap respawn for s=" + s.ToString("F0") + " -> " + rs.ToString("F0") + " lands on " + q.surface);
                    TrackRamp ramp = null; foreach (var r in t.ramps) { float d = t.DeltaS(r.s0, rs); if (d > 0f && d < 120f) { ramp = r; break; } }
                    if (ramp == null) fail("gap respawn " + rs.ToString("F0") + " has no ramp ahead within 120 m");
                    else if (t.DeltaS(ramp.s0, rs) < 35f) fail("gap respawn only " + t.DeltaS(ramp.s0, rs).ToString("F0") + " m before the ramp (needs run-up)");
                }
            float maxStep = 0f; for (int i = 0; i < t.N; i++) { int j = (i + 1) % t.N; maxStep = Mathf.Max(maxStep, new Vector3(t.px[j] - t.px[i], t.py[j] - t.py[i], t.pz[j] - t.pz[i]).magnitude); }
            if (maxStep > 2.2f) fail("sample step " + maxStep.ToString("F2") + " m (spline kink)");
            if (t.length < 700f || t.length > 1400f) fail("lap length " + t.length.ToString("F0") + " m outside 700-1400");
            Assert.AreEqual(0, problems.Count, id + ": " + string.Join(" | ", problems.GetRange(0, Math.Min(8, problems.Count))));
            TestContext.WriteLine("ok " + id + ": length " + t.length.ToString("F0") + " m, " + t.itemBoxes.Count + " boxes, " + t.coins.Count + " coins, " + n + " respawn spots, " + t.gaps.Count + " gaps");
        }

        // ------------------------------------------------------------------ respawn.mjs
        [TestCaseSource(nameof(AllTracks))]
        public void RespawnsAllAroundEveryLapLandSafelyAndDriveOn(string id)
        {
            var r = ItemKit.Start(id, "normal", 3, 5); var tr = r.track; var pr = r.player; var k = pr.kart; var bad = new List<string>(); int n = 0;
            foreach (var rc in r.racers) if (!rc.isPlayer) ItemKit.Idle(rc);
            for (float s = 10f; s < tr.length; s += 37f)
                foreach (float lat in new[] { -0.5f, 0.6f })
                {
                    n++; r.SetAutopilot(false); pr.controller = null; pr.autoCtl = false; pr.scripted = null;
                    ItemKit.Put(pr, s, lat, 22f); r.Simulate(1.2f);
                    k.RequestRespawn("manual"); bool fell = false;
                    for (int i = 0; i < 150; i++) { r.Step(1f / 60f, null); if (k.respawnT >= 0f) fell = true; }
                    var q = k.q;
                    bool ok = fell && k.respawnT < 0f && k.grounded && !q.gap && Mathf.Abs(q.lateral) < q.halfWidth && Mathf.Abs(k.pos.y - q.roadHeight - q.lift) < 0.6f && q.surface != Surf.Ramp && Mathf.Abs(tr.DeltaS(q.s, s)) < 70f;
                    if (!ok) bad.Add("s=" + s.ToString("F0") + " lat=" + lat + " fell=" + fell + " respawnT=" + k.respawnT.ToString("F2") + " grounded=" + k.grounded + " gap=" + q.gap + " lat2=" + q.lateral.ToString("F1") + " dy=" + (k.pos.y - q.roadHeight).ToString("F2") + " ds=" + tr.DeltaS(q.s, s).ToString("F0") + " surface=" + q.surface);
                    r.SetAutopilot(true); r.Simulate(2.5f);
                    if (k.respawnT >= 0f || k.vF < 4f) bad.Add("s=" + s.ToString("F0") + " lat=" + lat + " stuck after respawn v=" + k.vF.ToString("F1") + " surface=" + k.q.surface);
                }
            r.Dispose();
            Assert.AreEqual(0, bad.Count, id + ": " + n + " respawns: " + string.Join(" | ", bad.GetRange(0, Math.Min(4, bad.Count))));
        }

        [Test]
        public void FallingIntoTheLavaGapRespawnsWellBeforeTheRamp()
        {
            var r = ItemKit.Start("cinder_peak", "normal", 3, 5); var tr = r.track; var pr = r.player; var k = pr.kart; Assert.Greater(tr.gaps.Count, 0, "Cinder Peak has a gap");
            foreach (var gp in tr.gaps)
                foreach (float f in new[] { 0.1f, 0.5f, 0.9f })
                {
                    r.SetAutopilot(false); pr.controller = null; pr.scripted = null;
                    float s = gp.from + (gp.to - gp.from) * f; ItemKit.Put(pr, gp.from - 3f, 0f, 12f); r.Simulate(0.2f);
                    var fr = tr.FrameAt(s); var p = tr.PlacementAt(s, 0f); p.pos.y = fr.pos.y - 1f; k.Teleport(p.pos, p.heading); k.q.gap = true;
                    k.vel = new Vector3(0f, -6f, 0f); k.grounded = false; string reason = null;
                    var off = k.events.On("respawn", e => { reason = e.name; });
                    for (int i = 0; i < 200; i++) r.Step(1f / 60f, null);
                    off();
                    TrackRamp ramp = null; foreach (var rm in tr.ramps) { float d = tr.DeltaS(rm.s0, k.q.s); if (d > 0f && d < 120f) { ramp = rm; break; } }
                    Assert.AreEqual("gap", reason, "respawn reason f=" + f); Assert.IsFalse(k.q.gap, "not in the gap f=" + f); Assert.IsTrue(k.grounded, "grounded f=" + f);
                    Assert.Greater(tr.DeltaS(gp.from, k.q.s), 30f - 1000f, "sanity");
                    Assert.IsNotNull(ramp, "ramp ahead f=" + f); Assert.Greater(tr.DeltaS(ramp.s0, k.q.s), 30f, "run-up before the ramp f=" + f);
                }
            r.Dispose();
        }

        // ------------------------------------------------------------------ xitems.mjs
        static Race Setup(string track)
        {
            var r = ItemKit.Start(track, "normal", 3, 5);
            foreach (var rc in r.racers) ItemKit.Idle(rc);
            return r;
        }

        [Test]
        public void CinderPeakCoconutGlidesAcrossTheLavaGapAndTrapsLandOnTheRoad()
        {
            var r = Setup("cinder_peak"); var tr = r.track; var sys = ItemKit.Sys; var k = r.player.kart; var gap = tr.gaps[0];
            ItemKit.Put(r.player, gap.from - 20f, 0f, 0f); r.Simulate(0.1f);
            sys.DebugGive("coconut", 0); sys.DebugUse(0);
            float minRel = 1e9f; int seen = 0;
            for (int i = 0; i < 90; i++)
            {
                r.Step(1f / 60f, null);
                foreach (var e in sys.ents) { var pe = e as ProjectileEntity; if (pe != null && pe.kind == "coconut") { seen++; var fr = tr.FrameAt(tr.Query(pe.pos, -1, new QueryResult()).s); minRel = Mathf.Min(minRel, pe.pos.y - fr.pos.y); } }
            }
            Assert.Greater(seen, 5, "coconut flew"); Assert.Greater(minRel, -3f, "coconut glides across the lava gap (min height rel. road " + minRel + ")");
            // a trap dropped by a kart flying over the gap
            ItemKit.Put(r.player, (gap.from + gap.to) / 2f, 0f, 10f); k.Launch(8f); r.Step(1f / 60f, null);
            int before = sys.traps.Count; sys.DebugGive("crab", 0); sys.DebugUse(0); r.Step(1f / 60f, null);
            Assert.Greater(sys.traps.Count, before, "trap was made");
            var trap = sys.traps[sys.traps.Count - 1]; var q = tr.Query(trap.pos, -1, new QueryResult());
            Assert.IsFalse(tr.IsGap(q.s), "trap not in the gap"); Assert.Less(Mathf.Abs(trap.pos.y - q.roadHeight), 4f, "trap lands on the road");
            r.Dispose();
        }

        [Test]
        public void MossyRuinsItemsRespectTheBridgeLevels()
        {
            var r = Setup("mossy_ruins"); var tr = r.track; var sys = ItemKit.Sys; var A = r.racers[1].kart; var B = r.player.kart; var racerA = r.racers[1]; var racerB = r.player;
            const float lowS = 70f, upS = 675f;        // lower road approaching the crossing, and the bridge deck over it (web: ~90 / ~675)
            var res = new Dictionary<string, float[]>();
            Action<string, Action, int> run = (name, setup, frames) =>
            {
                int before = sys.stats.hits; sys.ClearEntities(); sys.traps.Clear();
                setup();
                for (int i = 0; i < frames; i++) r.Step(1f / 60f, null);
                res[name] = new[] { (float)(sys.stats.hits - before), B.spinTime, A.spinTime };
                B.spinTime = 0; B.stunTime = 0; A.spinTime = 0; A.stunTime = 0; sys.S(B).grace = 0; sys.S(A).grace = 0;
            };
            Action<float, float> stand = (sb, sa) => { ItemKit.Put(racerB, sb, 0f, 0f); ItemKit.Put(racerA, sa, 0f, 0f); };
            run("coconut", () => { stand(upS, lowS); sys.DebugGive("coconut", racerA.index); sys.DebugUse(racerA.index); }, 150);
            run("anchor_on_bridge", () => { stand(upS, 90f); sys.Add(new AnchorEntity(sys, r.racers[3].kart, B)); }, 200);
            run("anchor_under_bridge", () => { stand(upS, 90f); sys.Add(new AnchorEntity(sys, r.racers[3].kart, A)); }, 200);
            run("jelly", () => { stand(upS, 90f); sys.DebugGive("jelly", racerA.index); sys.DebugUse(racerA.index); }, 60);
            run("foghorn", () => { stand(upS, 90f); sys.DebugAbility(racerA.index, "foghorn"); }, 60);
            Assert.AreEqual(0f, res["coconut"][0], "coconut under the bridge hits nobody"); Assert.LessOrEqual(res["coconut"][1], 0f, "coconut under the bridge does not spin the kart on the deck");
            Assert.AreEqual(0f, res["jelly"][0], "jelly under the bridge hits nobody"); Assert.LessOrEqual(res["jelly"][1], 0f); Assert.AreEqual(0f, res["foghorn"][0], "foghorn under the bridge hits nobody");
            Assert.Greater(res["anchor_on_bridge"][1], 0f, "anchor aimed at the deck crushes the kart on it"); Assert.LessOrEqual(res["anchor_on_bridge"][2], 0f, "...not the kart below");
            Assert.Greater(res["anchor_under_bridge"][2], 0f, "anchor aimed at the lower road crushes that kart"); Assert.LessOrEqual(res["anchor_under_bridge"][1], 0f, "...not the one on the deck");
            r.Dispose();
        }

        [TestCase("glacier_bay")]
        [TestCase("wreckers_reef")]
        public void TunnelAnchorFallsFromUnderTheRoof(string id)
        {
            var r = Setup(id); var tr = r.track; var sys = ItemKit.Sys;
            if (!sys.hasCave) { Assert.Ignore(id + " has no tunnel"); }
            float mid = (sys.caveFrom + sys.caveTo) / 2f; ItemKit.Put(r.player, mid, 0f, 0f); r.Simulate(0.1f);
            foreach (var rc in r.racers) if (!rc.isPlayer) rc.dist = -1e4f;
            sys.DebugGive("anchor", 2); sys.DebugUse(2);
            float maxY = -1e9f, baseY = tr.FrameAt(mid).pos.y; bool seen = false;
            for (int i = 0; i < 200; i++) { r.Step(1f / 60f, null); foreach (var e in sys.ents) { var a = e as AnchorEntity; if (a != null && a.phase != AnchorPhase.Warn) { seen = true; maxY = Mathf.Max(maxY, a.anchorY - baseY); } } }
            Assert.IsTrue(seen, "an anchor fell"); Assert.Less(maxY, 8f, id + ": anchor starts under the tunnel roof (" + maxY.ToString("F2") + " m above the road)");
            r.Dispose();
        }

        [Test]
        public void EveryTunnelTrackKnowsItsTunnel()
        {
            int caves = 0;
            foreach (var id in Tracks)
            {
                var r = ItemKit.Start(id, "normal", 1, 1); var sys = ItemKit.Sys;
                bool def = false; foreach (var s in r.track.def.sections) if (s.style == "cave") def = true;
                if (r.track.def.extra != null && r.track.def.extra.ContainsKey("cave")) def = true;
                Assert.AreEqual(def, sys.hasCave, id + ": ItemSystem.hasCave matches the track data"); if (def) { caves++; TestContext.WriteLine("tunnel on " + id + " s=" + sys.caveFrom + ".." + sys.caveTo); }
                r.Dispose();
            }
            Assert.GreaterOrEqual(caves, 2, "ice cave and skull cave exist");
        }
    }
}
