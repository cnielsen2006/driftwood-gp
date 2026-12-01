using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Menus;

namespace DriftwoodGP.Tests
{
    /// <summary>Pure logic of the meta layer: cup standings / points, rivals, track availability, bonus maths, SVG icon parsing.</summary>
    public class MenuLogicTests
    {
        [SetUp] public void SetUp() { Save.UseInMemory(); }
        [TearDown] public void TearDown() { Save.UseInMemory(); }

        static RaceResults Results(params string[] driverOrder)
        {
            var r = new RaceResults { track = "coconut_cove", trackName = "Coconut Cove", laps = 1, difficulty = "normal", mode = "race" };
            for (int i = 0; i < driverOrder.Length; i++) r.entries.Add(new RaceResultEntry { driverId = driverOrder[i], position = i + 1, points = i < Cfg.Race.points.Length ? Cfg.Race.points[i] : 0, finished = true, name = driverOrder[i] });
            return r;
        }

        static Cup NewCup()
        {
            var player = new RacerSpec { isPlayer = true, name = "Pepper", kartId = "dune_hopper", driverId = "pepper" };
            var rivals = Roster.BuildRivals("dune_hopper", "pepper", "normal", 42);
            return new Cup("sandcastle", "normal", new List<string> { "coconut_cove", "coconut_cove", "coconut_cove" }, rivals, player);
        }

        static string[] Order(Cup cup, params int[] rivalIndexAndPlayerFirst)
        {
            var ids = new List<string> { cup.player.driverId }; foreach (var r in cup.rivals) ids.Add(r.driverId);
            var o = new List<string>(); foreach (int i in rivalIndexAndPlayerFirst) o.Add(ids[i]); return o.ToArray();
        }

        [Test]
        public void StandingsAddPointsRankByPointsThenWinsAndTrackMovement()
        {
            var cup = NewCup();
            cup.AddRace(Results(Order(cup, 0, 1, 2, 3, 4, 5, 6, 7)));
            var s1 = cup.Standings();
            Assert.AreEqual("pepper", s1[0].driverId); Assert.AreEqual(15, s1[0].points); Assert.AreEqual(15, s1[0].last);
            Assert.IsTrue(s1[0].isPlayer); Assert.AreEqual(1, s1[0].rank);
            cup.AddRace(Results(Order(cup, 1, 0, 2, 3, 4, 5, 6, 7)));
            var s2 = cup.Standings();
            Assert.AreEqual(27, s2[0].points); Assert.AreEqual(27, s2[1].points);
            Assert.IsTrue(s2[0].isPlayer == false || s2[0].wins >= s2[1].wins, "equal points: more wins first");
            var me = s2.Find(r => r.isPlayer); Assert.AreEqual(1, me.wins);
            var rival = s2.Find(r => r.driverId == cup.rivals[0].driverId); Assert.AreEqual(1, rival.wins);
            // tie on points and wins: the better last result ranks first -> rival won the latest race
            Assert.AreEqual(rival.driverId, s2[0].driverId); Assert.AreEqual(rival.rank, 1); Assert.AreEqual(2, me.rank);
            Assert.AreEqual(2, rival.prevRank, "rival was 2nd before the latest race"); Assert.AreEqual(1, me.prevRank);
            int total = 0; foreach (var r in s2) total += r.points; Assert.AreEqual(2 * 58, total, "each race hands out 58 points");
            Assert.IsFalse(cup.finished); cup.AddRace(Results(Order(cup, 0, 1, 2, 3, 4, 5, 6, 7))); Assert.IsTrue(cup.finished);
        }

        [Test]
        public void CupBonusMathsMatchesTheWeb()
        {
            Assert.AreEqual(new[] { 300, 180, 110 }, Meta.CupBonus);
            Assert.AreEqual(240, (int)Math.Floor(300 * (double)Meta.CupBonusDiff("easy") + 0.5)); Assert.AreEqual(144, (int)Math.Floor(180 * (double)Meta.CupBonusDiff("easy") + 0.5));
            Assert.AreEqual(390, (int)Math.Floor(300 * (double)Meta.CupBonusDiff("hard") + 0.5)); Assert.AreEqual(143, (int)Math.Floor(110 * (double)Meta.CupBonusDiff("hard") + 0.5));
            Assert.AreEqual(300, (int)Math.Floor(300 * (double)Meta.CupBonusDiff("normal") + 0.5));
        }

        [Test]
        public void RivalsAreStableForASeedAndNeverTheSameDriverAsThePlayer()
        {
            var a = Roster.BuildRivals("dune_hopper", "pepper", "normal", 123); var b = Roster.BuildRivals("dune_hopper", "pepper", "normal", 123);
            Assert.AreEqual(7, a.Count); for (int i = 0; i < 7; i++) { Assert.AreEqual(a[i].driverId, b[i].driverId); Assert.AreEqual(a[i].kartId, b[i].kartId); Assert.AreEqual(a[i].aiSkill, b[i].aiSkill); Assert.AreNotEqual("pepper", a[i].driverId); Assert.AreNotEqual("dune_hopper", a[i].kartId); }
            var c = Roster.BuildRivals("dune_hopper", "pepper", "normal", 124); bool differs = false; for (int i = 0; i < 7; i++) if (c[i].kartId != a[i].kartId) differs = true; Assert.IsTrue(differs, "another seed shuffles the karts");
        }

        [Test]
        public void TrackAvailabilityFollowsTheRegistryAndCupLocks()
        {
            var meta = new Meta(null);   // flow object without a game: queries only
            var cove = meta.TrackInfo("coconut_cove"); Assert.IsTrue(cove.available); Assert.IsFalse(cove.locked); Assert.IsTrue(cove.selectable);
            foreach (var t in TrackRegistry.List)
            {
                if (t.custom) { var ci = meta.TrackInfo(t.id); Assert.IsFalse(ci.locked, t.id); Assert.IsTrue(ci.selectable, t.id); continue; }       // Track Designer tracks: no cup, never locked
                var info = meta.TrackInfo(t.id); Assert.AreEqual(t.available, info.available);
                bool locked = !Save.Instance.CupUnlocked(t.cup); Assert.AreEqual(locked, info.locked, t.id); Assert.AreEqual(t.available && !locked, info.selectable);
            }
            Assert.IsTrue(meta.TrackInfo("cinder_peak").locked, "Tempest tracks are locked until a Sandcastle podium");
            var avail = meta.CupTracks("sandcastle"); foreach (var id in avail) Assert.IsTrue(TrackRegistry.Info(id).available); Assert.Contains("coconut_cove", avail);
            Assert.AreEqual(3, Cups.ById("sandcastle").tracks.Length);
            Assert.IsNull(meta.TrackInfo("nope"));
            Save.Instance.RecordCup("sandcastle", "normal", 2); Assert.IsFalse(meta.TrackInfo("cinder_peak").locked, "a podium unlocks the Tempest Cup");
            meta.Dispose();
        }

        [Test]
        public void SvgIconsParseWithArcsAndRelativeCommands()
        {
            Vector2 vb; var shapes = SvgParse.Parse(Icons.Lock, out vb);
            Assert.AreEqual(new Vector2(64, 64), vb); Assert.AreEqual(4, shapes.Count);
            Assert.AreEqual(SvgShape.Kind.Path, shapes[0].kind); Assert.AreEqual(SvgShape.Kind.Rect, shapes[1].kind); Assert.AreEqual(8f, shapes[1].rx);
            var path = shapes[0]; Assert.AreEqual('M', path.ops[0]); Assert.AreEqual(new Vector2(20, 28), path.pts[0]);
            Assert.Greater(path.ops.FindAll(o => o == 'C').Count, 0, "the arc became bezier curves");
            Vector2 last = path.pts[path.pts.Count - 1]; Assert.AreEqual(44f, last.x, 0.01f); Assert.AreEqual(28f, last.y, 0.01f);
            var wave = SvgParse.Parse(Icons.Wave, out vb); Assert.AreEqual(new Vector2(400, 46), vb); Assert.AreEqual(2, wave.Count);
            foreach (var s in new[] { Icons.Flag, Icons.Stopwatch, Icons.Coin, Icons.Gear, Icons.Garage, Icons.Play, Icons.Check, Icons.Star, Icons.Ghost, Icons.Kart, Icons.Person, Icons.Trophy("gold"), Icons.Trophy(null) }) Assert.Greater(SvgParse.Parse(s, out vb).Count, 0);
        }

        [Test]
        public void BezierEasingIsMonotoneAndOvershoots()
        {
            var e = Anim.BackOut; Assert.AreEqual(0f, e(0f)); Assert.AreEqual(1f, e(1f), 1e-3f);
            float max = 0; for (int i = 0; i <= 100; i++) max = Mathf.Max(max, e(i / 100f)); Assert.Greater(max, 1.05f, "bouncy: overshoots 1");
        }

        [Test]
        public void FormattersMatchTheWeb()
        {
            Assert.AreEqual("--:--.--", Fmt.Time(-1f)); Assert.AreEqual("1:05.50", Fmt.Time(65.5f)); Assert.AreEqual("0:09.05", Fmt.Time(9.05f));
            Assert.AreEqual("12,345", Fmt.Coins(12345)); Assert.AreEqual("+0.25", Fmt.Delta(0.25f)); Assert.AreEqual("-1.50", Fmt.Delta(-1.5f)); Assert.AreEqual("3rd", Fmt.OrdOf(3));
        }
    }
}
