using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Menus;

namespace DriftwoodGP.Tests
{
    /// <summary>Driver levels (Tiers.cs): Novice / Amateur / Pro ladders that climb race by race through the cups, the profile setting and the cup records.</summary>
    public class TierTests
    {
        static readonly string[] Tracks = { "coconut_cove", "mossy_ruins", "lantern_pier", "cinder_peak", "glacier_bay", "wreckers_reef" };

        [Test]
        public void StagesFollowTheCupOrderFromZeroToOne()
        {
            for (int i = 0; i < Tracks.Length; i++) Assert.AreEqual(i / 5f, Tiers.Stage(Tracks[i]), 1e-5f, Tracks[i]);
            foreach (var cupId in new[] { "riptide", "maelstrom", "starlight", "postcard" }) foreach (var id in Cups.ById(cupId).tracks) Assert.AreEqual(1f, Tiers.Stage(id), 1e-5f, id + ": cups after the first two are raced at the full stage");
            Assert.AreEqual(0.5f, Tiers.Stage("not_a_track"), "tracks outside the cups count as mid-campaign");
            Assert.AreEqual("novice@0.00", Tiers.Difficulty("novice", "coconut_cove")); Assert.AreEqual("pro@1.00", Tiers.Difficulty("pro", "wreckers_reef"));
            Assert.AreEqual("amateur@0.60", Tiers.Difficulty("amateur", "cinder_peak")); Assert.AreEqual("amateur@0.40", Tiers.Difficulty("nonsense", "lantern_pier"), "unknown tiers fall back to the default");
            string tier; float stage;
            Assert.IsTrue(Tiers.TryParse("pro@0.60", out tier, out stage)); Assert.AreEqual("pro", tier); Assert.AreEqual(0.6f, stage, 1e-5f);
            Assert.IsFalse(Tiers.TryParse("normal", out tier, out stage)); Assert.IsFalse(Tiers.TryParse("expert@0.5", out tier, out stage)); Assert.IsFalse(Tiers.TryParse(null, out tier, out stage));
        }

        static void AssertSame(AiTune want, AiTune got, string what)
        {
            Assert.AreEqual(want.corner, got.corner, 1e-5f, what + " corner"); Assert.AreEqual(want.speed, got.speed, 1e-5f, what + " speed"); Assert.AreEqual(want.mistake, got.mistake, 1e-5f, what + " mistake");
            Assert.AreEqual(want.drift, got.drift, 1e-5f, what + " drift"); Assert.AreEqual(want.rubber, got.rubber, 1e-5f, what + " rubber"); Assert.AreEqual(want.kartSpeed, got.kartSpeed, 1e-5f, what + " kartSpeed");
            Assert.AreEqual(want.mercy, got.mercy, 1e-5f, what + " mercy"); Assert.AreEqual(want.playerHit, got.playerHit, 1e-5f, what + " playerHit"); Assert.AreEqual(want.aggr, got.aggr, 1e-5f, what + " aggr");
            Assert.AreEqual(want.aware, got.aware, 1e-5f, what + " aware"); Assert.AreEqual(want.itemDelayMin, got.itemDelayMin, 1e-5f, what + " itemDelayMin"); Assert.AreEqual(want.itemDelayMax, got.itemDelayMax, 1e-5f, what + " itemDelayMax");
        }

        [Test]
        public void LaddersRunFromLevelToLevelAndMeetEndToEnd()
        {
            AssertSame(Cfg.AI.junior, Tiers.Tune("novice", 0f), "novice start"); AssertSame(Cfg.AI.noviceTop, Tiers.Tune("novice", 1f), "novice end");
            AssertSame(Cfg.AI.easy, Tiers.Tune("amateur", 0f), "amateur start"); AssertSame(Cfg.AI.normal, Tiers.Tune("amateur", 1f), "amateur end");
            AssertSame(Cfg.AI.normal, Tiers.Tune("pro", 0f), "pro start"); AssertSame(Cfg.AI.hard, Tiers.Tune("pro", 1f), "pro end");
            // every rung is at least as demanding as the one before, within a tier and from the top of one tier to the bottom of the next
            var rungs = new List<AiTune>();
            foreach (var tier in Tiers.Ids) for (int i = 0; i <= 5; i++) rungs.Add(Tiers.Tune(tier, i / 5f));
            for (int i = 1; i < rungs.Count; i++)
            {
                var a = rungs[i - 1]; var b = rungs[i]; string at = "rung " + i;
                Assert.GreaterOrEqual(b.corner, a.corner - 1e-5f, at + " corner"); Assert.GreaterOrEqual(b.kartSpeed * b.speed, a.kartSpeed * a.speed - 1e-5f, at + " rival pace");
                Assert.GreaterOrEqual(b.kartSpeed, a.kartSpeed - 1e-5f, at + " kart speed"); Assert.LessOrEqual(b.mistake, a.mistake + 1e-5f, at + " mistakes");
                Assert.LessOrEqual(b.mercy, a.mercy + 1e-5f, at + " mercy"); Assert.GreaterOrEqual(b.playerHit, a.playerHit - 1e-5f, at + " hit length");
                Assert.GreaterOrEqual(b.aggr, a.aggr - 1e-5f, at + " item aggression"); Assert.LessOrEqual(b.itemDelayMax, a.itemDelayMax + 1e-5f, at + " item delay");
            }
            // only the novice ladder has assists
            foreach (var tier in new[] { "amateur", "pro" }) for (int i = 0; i <= 5; i++) { var t = Tiers.Tune(tier, i / 5f); Assert.AreEqual(1f, t.kartSpeed); Assert.AreEqual(0f, t.mercy); Assert.AreEqual(1f, t.playerHit); Assert.AreEqual(1f, t.catchUp); }
        }

        [Test]
        public void DifficultyKeysResolveEverywhereALevelNameDoes()
        {
            var t = Cfg.AI.Get("novice@0.40"); Assert.IsNotNull(t); Assert.AreSame(t, Cfg.AI.Get("novice@0.40"), "cached");
            Assert.AreEqual(Mathf.Lerp(Cfg.AI.junior.kartSpeed, Cfg.AI.noviceTop.kartSpeed, 0.4f), t.kartSpeed, 1e-5f);
            Assert.AreSame(Cfg.AI.normal, Cfg.AI.Get("expert@0.4"), "an unknown key is the normal level"); Assert.AreSame(Cfg.AI.hard, Cfg.AI.Get("hard"));
            Assert.AreEqual("Novice", Tiers.Label("novice@0.40")); Assert.AreEqual("Pro", Tiers.Label("pro")); Assert.AreEqual("Easy", Tiers.Label("easy")); Assert.AreEqual("", Tiers.Label(null));
            // a race at a tier key: every kart is scaled, the player gets the assists of that rung
            var race = new Race(new RaceOptions { track = "lantern_pier", racers = Roster.BuildDefault("novice@0.40"), difficulty = "novice@0.40", items = false });
            var plain = new Race(new RaceOptions { track = "lantern_pier", racers = Roster.BuildDefault("normal"), difficulty = "normal", items = false });
            for (int i = 0; i < race.karts.Count; i++) Assert.AreEqual(plain.karts[i].stats.maxSpeed * t.kartSpeed, race.karts[i].stats.maxSpeed, 1e-3f);
            Assert.AreEqual(t.playerHit, race.player.kart.hitScale, 1e-6f);
            foreach (var r in race.racers) if (!r.isPlayer) Assert.AreSame(t, ((AIDriver)r.controller).diff, "rivals drive at the rung");
            race.Dispose(); plain.Dispose();
        }

        static float MeanLap(string track, string diff, int seed = 11)
        {
            var race = new Race(new RaceOptions { track = track, racers = Roster.AllAi(diff, seed), laps = 2, difficulty = diff, seed = seed, items = false });
            race.cdRemaining = 0.001f; float t = 0;
            while (race.results == null && t < 900f) { race.Simulate(0.5f); t += 0.5f; bool all = true; foreach (var r in race.racers) if (!r.finished) all = false; if (all) break; }
            float sum = 0; int n = 0; int fin = 0;
            foreach (var r in race.racers) { if (r.finished) fin++; for (int i = 1; i < r.lapTimes.Count; i++) { sum += r.lapTimes[i]; n++; } }
            Assert.AreEqual(8, fin, diff + " on " + track + ": all eight finish");
            race.Dispose();
            return sum / Mathf.Max(1, n);
        }

        [Test]
        public void RivalsGetQuickerUpEveryLadderAndFromTierToTier()
        {
            var bad = new List<string>();
            foreach (var track in new[] { "coconut_cove", "cinder_peak" })
            {
                float n0 = MeanLap(track, "novice@0.00"), n1 = MeanLap(track, "novice@1.00"), a0 = MeanLap(track, "amateur@0.00"), a5 = MeanLap(track, "amateur@0.50"), p0 = MeanLap(track, "pro@0.00"), p1 = MeanLap(track, "pro@1.00");
                Debug.Log("TIERS " + track + ": novice " + n0.ToString("F1") + " -> " + n1.ToString("F1") + ", amateur " + a0.ToString("F1") + " -> " + a5.ToString("F1") + " -> " + p0.ToString("F1") + ", pro -> " + p1.ToString("F1"));
                float[] laps = { n0, n1, a0, a5, p0, p1 }; string[] names = { "novice start", "novice end", "amateur start", "amateur middle", "pro start", "pro end" };
                for (int i = 1; i < laps.Length; i++) if (!(laps[i] < laps[i - 1])) bad.Add(track + ": " + names[i] + " (" + laps[i] + ") is not quicker than " + names[i - 1] + " (" + laps[i - 1] + ")");
                if (!(n0 < p1 * 1.75f)) bad.Add(track + ": the slowest rung is unreasonably slow");
            }
            Assert.IsEmpty(bad, string.Join("; ", bad));
        }

        [Test]
        public void RivalKartsGainUpgradesAlongTheAmateurAndProLadders()
        {
            for (int i = 0; i <= 5; i++) Assert.AreEqual(0, Tiers.RivalUpgradeLevel("novice", i / 5f), "novice rivals never upgrade");
            CollectionAssert.AreEqual(new[] { 0, 0, 0, 1, 1, 1 }, new[] { 0, 1, 2, 3, 4, 5 }.Map(i => Tiers.RivalUpgradeLevel("amateur", i / 5f)));
            CollectionAssert.AreEqual(new[] { 0, 0, 1, 1, 2, 2 }, new[] { 0, 1, 2, 3, 4, 5 }.Map(i => Tiers.RivalUpgradeLevel("pro", i / 5f)));
            var player = Roster.PlayerSpec("dune_hopper", "pepper", new KartUpgrades { speed = 3 });
            var rivals = Roster.BuildRivals("dune_hopper", "pepper", "normal", 7);
            var field = Meta.Field(player, rivals, "pro", "wreckers_reef");
            Assert.AreEqual(8, field.Count); Assert.IsTrue(field[0].isPlayer); Assert.AreEqual(3, field[0].upgrades.speed, "the player's own upgrades are untouched");
            for (int i = 1; i < field.Count; i++)
            {
                Assert.AreEqual("pro@1.00", field[i].aiDifficulty); Assert.AreEqual(2, field[i].upgrades.speed); Assert.AreEqual(2, field[i].upgrades.accel); Assert.AreEqual(2, field[i].upgrades.handling);
                Assert.AreEqual(rivals[i - 1].driverId, field[i].driverId); Assert.AreEqual(0, rivals[i - 1].upgrades.speed, "the cup's rival list itself is not modified");
            }
            var fixedLevel = Meta.Field(player, rivals, "hard", "wreckers_reef");
            for (int i = 1; i < fixedLevel.Count; i++) { Assert.AreEqual("normal", fixedLevel[i].aiDifficulty, "a plain level name leaves the rivals as built"); Assert.AreEqual(0, fixedLevel[i].upgrades.speed); }
            Assert.AreEqual("pro@0.20", Meta.RaceDifficulty("pro", "mossy_ruins")); Assert.AreEqual("hard", Meta.RaceDifficulty("hard", "mossy_ruins")); Assert.AreEqual("normal", Meta.RaceDifficulty(null, "mossy_ruins"));
        }

        [Test]
        public void TheTierIsAProfileSettingThatStartsUnset()
        {
            var s = Save.UseInMemory();
            Assert.IsFalse(s.TierChosen); Assert.AreEqual("", s.settings.tier); Assert.AreEqual("amateur", s.Tier, "the default until one is picked");
            s.SetTier("expert"); Assert.IsFalse(s.TierChosen, "unknown ids are ignored");
            s.SetTier("novice"); Assert.IsTrue(s.TierChosen); Assert.AreEqual("novice", s.Tier);
            var back = SaveCodec.Sanitize(MiniJson.Parse(SaveCodec.ToJson(s.state, false))); Assert.AreEqual("novice", back.settings.tier, "round trip");
            var odd = SaveCodec.Sanitize(MiniJson.Parse("{\"settings\":{\"tier\":\"legend\"}}")); Assert.AreEqual("", odd.settings.tier, "an unknown tier asks again");
            var web = SaveCodec.Sanitize(MiniJson.Parse("{\"settings\":{\"master\":0.5}}")); Assert.AreEqual("", web.settings.tier, "a web save has none");
            s.Reset(); Assert.IsFalse(s.TierChosen, "a reset profile picks again");
            Save.UseInMemory();
        }

        [Test]
        public void CupRecordsAreKeptPerTierUnderTheWebGamesKeys()
        {
            Assert.AreEqual("easy", Tiers.RecordKey("novice")); Assert.AreEqual("normal", Tiers.RecordKey("amateur")); Assert.AreEqual("hard", Tiers.RecordKey("pro"));
            Assert.AreEqual("easy", Tiers.RecordKey("junior")); Assert.AreEqual("hard", Tiers.RecordKey("pro@0.60")); Assert.AreEqual("normal", Tiers.RecordKey("normal"));
            var s = Save.UseInMemory();
            s.RecordCup("sandcastle", "novice", 2); s.RecordCup("sandcastle", "pro", 1);
            Assert.AreEqual("silver", s.CupResult("sandcastle", "novice").trophy); Assert.AreSame(s.CupResult("sandcastle", "novice"), s.CupResult("sandcastle", "easy"));
            Assert.AreEqual("gold", s.CupResult("sandcastle", "pro").trophy); Assert.IsNull(s.CupResult("sandcastle", "amateur"), "tiers are separate");
            Assert.AreEqual(2, s.TrophyCount()); Assert.IsTrue(s.CupUnlocked("tempest"), "a podium at any tier opens the next cup");
            StringAssert.Contains("\"easy\":{\"best\":2", SaveCodec.ToJson(s.state, false)); StringAssert.DoesNotContain("novice\":{", SaveCodec.ToJson(s.state, false));
            // trophies from before the tiers carry over: Easy and Junior -> Novice (the better of the two), Normal -> Amateur, Hard -> Pro
            var old = SaveCodec.Sanitize(MiniJson.Parse("{\"cups\":{\"sandcastle\":{\"junior\":{\"best\":1,\"trophy\":\"gold\",\"plays\":3},\"easy\":{\"best\":4,\"trophy\":null,\"plays\":2},\"normal\":{\"best\":3,\"trophy\":\"bronze\",\"plays\":1}},"
                + "\"tempest\":{\"junior\":{\"best\":2,\"trophy\":\"silver\",\"plays\":1}}}}"));
            Assert.AreEqual(2, old.cups["sandcastle"].Count); Assert.AreEqual(1, old.cups["sandcastle"]["easy"].best); Assert.AreEqual("gold", old.cups["sandcastle"]["easy"].trophy); Assert.AreEqual(5, old.cups["sandcastle"]["easy"].plays);
            Assert.AreEqual("bronze", old.cups["sandcastle"]["normal"].trophy); Assert.AreEqual("silver", old.cups["tempest"]["easy"].trophy);
            Assert.IsFalse(old.cups["sandcastle"].ContainsKey("junior"));
            Assert.AreEqual(0.8f, Meta.CupBonusDiff("novice")); Assert.AreEqual(1f, Meta.CupBonusDiff("amateur")); Assert.AreEqual(1.3f, Meta.CupBonusDiff("pro"));
            Assert.AreEqual("Novice", Meta.Diff("novice").name); Assert.IsNotEmpty(Meta.Diff("pro").blurb);
            Save.UseInMemory();
        }
    }

    static class TierTestExt
    {
        public static int[] Map(this int[] a, System.Func<int, int> f) { var o = new int[a.Length]; for (int i = 0; i < a.Length; i++) o[i] = f(a[i]); return o; }
    }
}
