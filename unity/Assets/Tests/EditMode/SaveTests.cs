using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using DriftwoodGP.Data;

namespace DriftwoodGP.Tests
{
    /// <summary>The full save profile (port of src/core/save.js). Every test works on a temp file via Save.UseFile, never the real save.</summary>
    public class SaveTests
    {
        string dir, path;

        [SetUp]
        public void SetUp()
        {
            dir = Path.Combine(Path.GetTempPath(), "dwgp-save-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, Save.FileName);
        }

        [TearDown]
        public void TearDown()
        {
            Save.UseInMemory();
            try { Directory.Delete(dir, true); } catch (Exception) { /* ignore */ }
        }

        Save Fresh() { return Save.UseFile(path); }
        void WriteRaw(string text) { File.WriteAllText(path, text); }

        /// <summary>State as compact JSON without the creation timestamp (so two profiles can be compared).</summary>
        static string Sig(SaveState s) { var o = SaveCodec.ToObject(s); o.Remove("created"); return MiniJson.Serialize(o); }
        static string DefaultSig() { return Sig(SaveCodec.Default()); }

        sealed class Cap : IDisposable
        {
            public readonly List<string> saves = new List<string>();
            public readonly List<EvData> coins = new List<EvData>();
            readonly Action off1, off2;
            public Cap() { off1 = Events.Bus.On("save", d => saves.Add(d.name)); off2 = Events.Bus.On("coins", d => coins.Add(d)); }
            public void Dispose() { off1(); off2(); }
        }

        static GhostData MakeGhost(string kart = "tide_runner", string driver = "koa", double time = 93.38333, int samples = 4)
        {
            var list = new List<GhostSample>();
            for (int i = 0; i < samples; i++) list.Add(new GhostSample { x = i * 1.5f, y = 0.5f, z = -2f * i, h = 0.1f * i, d = i * 3f });
            return new GhostData { time = time, laps = 3, lapTimes = new List<double> { 31.1, 31.2, 31.08333 }, kart = kart, driver = driver, hz = 15, n = samples, data = GhostCodec.Encode(list) };
        }

        // ------------------------------------------------------------------ layout + round trip
        [Test]
        public void DefaultSaveHasExactlyTheWebKeyLayout()
        {
            var s = Fresh();
            Assert.IsFalse(s.corrupt);
            string json = SaveCodec.ToJson(s.state);
            StringAssert.StartsWith("{\"v\":1,\"coins\":0,\"owned\":{\"karts\":[\"dune_hopper\"],\"drivers\":[\"pepper\",\"marlow\"]},\"selected\":{\"kart\":\"dune_hopper\",\"driver\":\"pepper\"},"
                + "\"upgrades\":{},\"cups\":{},\"unlockedCups\":[\"sandcastle\"],\"records\":{},\"ghosts\":{},"
                + "\"settings\":{\"master\":0.8,\"music\":0.6,\"sfx\":0.9,\"shadows\":true,\"resScale\":1,\"quality\":\"auto\",\"autoLevel\":\"high\"", json);
            var root = (Dictionary<string, object>)MiniJson.Parse(json);
            Assert.AreEqual("v,coins,owned,selected,upgrades,cups,unlockedCups,records,ghosts,settings,stats,created", string.Join(",", new List<string>(root.Keys)));
            Assert.AreEqual("races,wins,coinsEarned,cups", string.Join(",", new List<string>(((Dictionary<string, object>)root["stats"]).Keys)));
            Assert.AreEqual("karts,drivers", string.Join(",", new List<string>(((Dictionary<string, object>)root["owned"]).Keys)));
            Assert.AreEqual("kart,driver", string.Join(",", new List<string>(((Dictionary<string, object>)root["selected"]).Keys)));
            Assert.Greater((double)root["created"], 1.5e12, "ms since the epoch");
        }

        [Test]
        public void MissingFileGivesDefaultsAndWritesNothingUntilTheFirstChange()
        {
            var s = Fresh();
            Assert.IsFalse(s.corrupt); Assert.AreEqual(path, s.FilePath);
            Assert.AreEqual(DefaultSig(), Sig(s.state));
            Assert.IsFalse(File.Exists(path));
            s.AddCoins(5);
            Assert.IsTrue(File.Exists(path));
            Assert.IsFalse(File.Exists(path + ".tmp"), "atomic write leaves no temp file");
        }

        [Test]
        public void EveryPartOfTheStateRoundTripsThroughTheFile()
        {
            var s = Fresh();
            s.AddCoins(30000, "test");
            Assert.IsTrue(s.BuyKart("tide_runner").ok); Assert.IsTrue(s.BuyDriver("koa").ok);
            Assert.IsTrue(s.Select("kart", "tide_runner")); Assert.IsTrue(s.Select("driver", "koa"));
            Assert.IsTrue(s.BuyUpgrade("tide_runner", "speed").ok); Assert.IsTrue(s.BuyUpgrade("tide_runner", "speed").ok); Assert.IsTrue(s.BuyUpgrade("tide_runner", "handling").ok);
            s.RecordCup("sandcastle", "normal", 2); s.RecordCup("sandcastle", "hard", 1); s.RecordCup("tempest", "easy", 5);
            s.RecordRun("coconut_cove", "race", 3, 95.25f, 31.5f); s.RecordRun("coconut_cove", "tt", 3, 90.125f, 30.25f); s.RecordRun("lantern_pier", "race", 2, 60f, 29f);
            Assert.IsTrue(s.SetGhost("coconut_cove", MakeGhost()));
            s.SetSetting(x => { x.master = 0.5f; x.music = 0.25f; x.sfx = 0.75f; x.shadows = false; x.resScale = 0.75f; x.quality = "low"; x.autoLevel = "medium"; x.controlScheme = "tilt"; x.tiltSensitivity = 35f; x.tiltInvert = true;
                x.tiltCurve = new[] { 0.1f, 0.05f, 0.4f, 0.2f, 0.9f, 0.95f }; x.buttonRamp = 0.45f; x.sliderTravel = 90f; x.sliderCurve = ResponseCurve.PresetPoints("quick"); x.sliderSide = "right"; x.itemBoxes = "visible"; });
            s.NoteRace(1); s.NoteRace(4);
            string before = SaveCodec.ToJson(s.state);
            Assert.AreEqual(before, File.ReadAllText(path), "the file is the compact JSON of the state");

            var r = Fresh();
            Assert.AreNotSame(s, r); Assert.IsFalse(r.corrupt);
            Assert.AreEqual(before, SaveCodec.ToJson(r.state));
            var st = r.state;
            Assert.AreEqual(25100, st.coins, "30000 - 1500 - 1000 - 400 - 1600 - 400");
            Assert.AreEqual(30000, st.stats.coinsEarned);
            CollectionAssert.AreEqual(new[] { "dune_hopper", "tide_runner" }, st.ownedKarts); CollectionAssert.AreEqual(new[] { "pepper", "marlow", "koa" }, st.ownedDrivers);
            Assert.AreEqual("tide_runner", r.selectedKart); Assert.AreEqual("koa", r.selectedDriver);
            Assert.AreEqual(2, r.UpgradeLevel("tide_runner", "speed")); Assert.AreEqual(0, r.UpgradeLevel("tide_runner", "accel")); Assert.AreEqual(1, r.UpgradeLevel("tide_runner", "handling"));
            Assert.AreEqual(2, r.UpgradesFor("tide_runner").speed);
            Assert.AreEqual(2, r.CupResult("sandcastle", "normal").best); Assert.AreEqual("silver", r.CupResult("sandcastle", "normal").trophy);
            Assert.AreEqual("gold", r.CupResult("sandcastle", "hard").trophy); Assert.IsNull(r.CupResult("tempest", "easy").trophy); Assert.IsNull(r.CupResult("sandcastle", "easy"));
            Assert.IsTrue(r.CupUnlocked("tempest")); Assert.AreEqual(3, st.stats.cups); Assert.AreEqual(2, r.TrophyCount());
            Assert.AreEqual(31.5, r.Records("coconut_cove").race.bestLap.Value); Assert.AreEqual(95.25, r.Records("coconut_cove").race.times[3]);
            Assert.AreEqual(30.25, r.Records("coconut_cove").tt.bestLap.Value); Assert.AreEqual(90.125, r.Records("coconut_cove").tt.time.Value); Assert.AreEqual(3, r.Records("coconut_cove").tt.laps);
            Assert.AreEqual(60.0, r.Records("lantern_pier").race.times[2]);
            var g = r.Ghost("coconut_cove");
            Assert.AreEqual(93.38333, g.time); Assert.AreEqual(3, g.laps); Assert.AreEqual(4, g.n); Assert.AreEqual(15.0, g.hz); Assert.AreEqual("tide_runner", g.kart); Assert.AreEqual("koa", g.driver);
            CollectionAssert.AreEqual(new[] { 31.1, 31.2, 31.08333 }, g.lapTimes); Assert.AreEqual(MakeGhost().data, g.data);
            var se = r.settings;
            Assert.AreEqual(0.5f, se.master); Assert.AreEqual(0.25f, se.music); Assert.AreEqual(0.75f, se.sfx); Assert.IsFalse(se.shadows); Assert.AreEqual(0.75f, se.resScale);
            Assert.AreEqual("low", se.quality); Assert.AreEqual("medium", se.autoLevel); Assert.AreEqual("tilt", se.controlScheme); Assert.AreEqual(35f, se.tiltSensitivity); Assert.IsTrue(se.tiltInvert);
            CollectionAssert.AreEqual(new[] { 0.1f, 0.05f, 0.4f, 0.2f, 0.9f, 0.95f }, se.tiltCurve); Assert.AreEqual(0.45f, se.buttonRamp); Assert.AreEqual(90f, se.sliderTravel);
            Assert.AreEqual("quick", ResponseCurve.PresetOf(se.sliderCurve)); Assert.AreEqual("right", se.sliderSide); Assert.AreEqual("visible", se.itemBoxes);
            Assert.AreEqual(2, st.stats.races); Assert.AreEqual(1, st.stats.wins);
            Assert.AreEqual(s.state.created, st.created);
        }

        [Test]
        public void HandWrittenWebSaveLoads()
        {
            WriteRaw("{\"v\":1,\"coins\":1234,"
                + "\"owned\":{\"karts\":[\"dune_hopper\",\"tide_runner\",\"bogus_kart\"],\"drivers\":[\"pepper\",\"marlow\",\"koa\",\"nobody\"]},"
                + "\"selected\":{\"kart\":\"tide_runner\",\"driver\":\"koa\"},"
                + "\"upgrades\":{\"tide_runner\":{\"speed\":2,\"accel\":9,\"handling\":-3},\"ghost_kart\":{\"speed\":1}},"
                + "\"cups\":{\"sandcastle\":{\"easy\":{\"best\":1,\"trophy\":\"gold\",\"plays\":4},\"normal\":{\"best\":6,\"trophy\":\"bronze\",\"plays\":2},\"hard\":{\"best\":\"x\"}},\"nonsense\":{\"easy\":{\"best\":1}}},"
                + "\"unlockedCups\":[\"sandcastle\",\"tempest\",\"fake\"],"
                + "\"records\":{\"coconut_cove\":{\"race\":{\"bestLap\":31.25,\"times\":{\"3\":95.5,\"5\":160,\"0\":1,\"10\":2,\"2\":-4}},\"tt\":{\"bestLap\":30.5,\"time\":91.75,\"laps\":3}},\"x\":5},"
                + "\"ghosts\":{\"coconut_cove\":{\"v\":1,\"time\":93.5,\"laps\":3,\"lapTimes\":[31,31.5,31],\"kart\":\"tide_runner\",\"driver\":\"koa\",\"hz\":15,\"n\":300,\"data\":\"AAAA\"},\"bad\":{\"v\":1,\"time\":0,\"n\":9,\"data\":\"AA\"}},"
                + "\"settings\":{\"master\":0.5,\"music\":1.5,\"sfx\":0.25,\"shadows\":false,\"resScale\":0.75,\"quality\":\"medium\",\"autoLevel\":\"low\"},"
                + "\"stats\":{\"races\":10,\"wins\":3,\"coinsEarned\":9000,\"cups\":2},\"created\":1700000000000}");
            var s = Fresh(); var st = s.state;
            Assert.IsFalse(s.corrupt);
            Assert.AreEqual(1234, st.coins);
            CollectionAssert.AreEqual(new[] { "dune_hopper", "tide_runner" }, st.ownedKarts); CollectionAssert.AreEqual(new[] { "pepper", "marlow", "koa" }, st.ownedDrivers);
            Assert.AreEqual("tide_runner", s.selectedKart); Assert.AreEqual("koa", s.selectedDriver);
            Assert.AreEqual(1, st.upgrades.Count, "unknown kart dropped");
            Assert.AreEqual(2, s.UpgradeLevel("tide_runner", "speed")); Assert.AreEqual(4, s.UpgradeLevel("tide_runner", "accel"), "clamped to the max level"); Assert.AreEqual(0, s.UpgradeLevel("tide_runner", "handling"));
            Assert.AreEqual(1, st.cups.Count); Assert.AreEqual(2, st.cups["sandcastle"].Count);
            Assert.AreEqual(1, s.CupResult("sandcastle", "easy").best); Assert.AreEqual("gold", s.CupResult("sandcastle", "easy").trophy); Assert.AreEqual(4, s.CupResult("sandcastle", "easy").plays);
            Assert.AreEqual(6, s.CupResult("sandcastle", "normal").best); Assert.IsNull(s.CupResult("sandcastle", "normal").trophy, "trophy is derived from best, not trusted");
            Assert.IsNull(s.CupResult("sandcastle", "hard"));
            CollectionAssert.AreEqual(new[] { "sandcastle", "tempest" }, st.unlockedCups);
            Assert.AreEqual(1, st.records.Count, "non-object record dropped");
            var rec = s.Records("coconut_cove");
            Assert.AreEqual(31.25, rec.race.bestLap.Value); Assert.AreEqual(2, rec.race.times.Count); Assert.AreEqual(95.5, rec.race.times[3]); Assert.AreEqual(160.0, rec.race.times[5]);
            Assert.AreEqual(30.5, rec.tt.bestLap.Value); Assert.AreEqual(91.75, rec.tt.time.Value); Assert.AreEqual(3, rec.tt.laps);
            Assert.AreEqual(1, st.ghosts.Count);
            var g = s.Ghost("coconut_cove");
            Assert.AreEqual(93.5, g.time); Assert.AreEqual(300, g.n); Assert.AreEqual("AAAA", g.data); Assert.AreEqual("tide_runner", g.kart); Assert.AreEqual(3, g.lapTimes.Count);
            Assert.AreEqual(0.5f, s.settings.master); Assert.AreEqual(1f, s.settings.music); Assert.AreEqual(0.25f, s.settings.sfx); Assert.IsFalse(s.settings.shadows);
            Assert.AreEqual(0.75f, s.settings.resScale); Assert.AreEqual("medium", s.settings.quality); Assert.AreEqual("low", s.settings.autoLevel);
            Assert.AreEqual("auto", s.settings.controlScheme, "Unity-only settings default when the web save has none"); Assert.AreEqual(28f, s.settings.tiltSensitivity); Assert.IsFalse(s.settings.tiltInvert);
            Assert.AreEqual("standard", ResponseCurve.PresetOf(s.settings.tiltCurve)); Assert.AreEqual("standard", ResponseCurve.PresetOf(s.settings.sliderCurve));
            Assert.AreEqual(0.3f, s.settings.buttonRamp); Assert.AreEqual(70f, s.settings.sliderTravel); Assert.AreEqual("left", s.settings.sliderSide);
            Assert.AreEqual(10, st.stats.races); Assert.AreEqual(3, st.stats.wins); Assert.AreEqual(9000, st.stats.coinsEarned); Assert.AreEqual(2, st.stats.cups);
            Assert.AreEqual(1700000000000L, st.created);
        }

        [Test]
        public void WrongTypesInsideAnObjectAreSanitisedLikeTheWebSaveNotTreatedAsCorrupt()
        {
            WriteRaw("{\"v\":\"one\",\"coins\":\"lots\",\"owned\":5,\"selected\":[],\"upgrades\":\"x\",\"cups\":[],\"unlockedCups\":\"all\",\"records\":7,\"ghosts\":null,\"settings\":3,\"stats\":\"s\",\"created\":\"yesterday\"}");
            var s = Fresh();
            Assert.IsFalse(s.corrupt);
            Assert.AreEqual(DefaultSig(), Sig(s.state));

            WriteRaw("{\"coins\":-50,\"owned\":{\"karts\":\"all\",\"drivers\":[1,null,{}]},\"selected\":{\"kart\":5},\"upgrades\":{\"tide_runner\":[]},"
                + "\"cups\":{\"sandcastle\":{\"easy\":{\"best\":\"1\"}}},\"records\":{\"coconut_cove\":{\"race\":\"x\",\"tt\":[]}},"
                + "\"ghosts\":{\"coconut_cove\":{\"data\":5,\"time\":\"9\",\"n\":\"3\"}},\"settings\":{\"master\":\"loud\",\"shadows\":\"no\",\"resScale\":2,\"quality\":9}}");
            s = Fresh(); var st = s.state;
            Assert.IsFalse(s.corrupt);
            Assert.AreEqual(0, st.coins); Assert.AreEqual(1, st.ownedKarts.Count); Assert.AreEqual(2, st.ownedDrivers.Count); Assert.AreEqual(0, st.upgrades.Count); Assert.AreEqual(0, st.cups.Count);
            Assert.AreEqual(0, st.ghosts.Count);
            Assert.IsFalse(s.Records("coconut_cove").race.bestLap.HasValue); Assert.AreEqual(1, st.records.Count, "an object entry with junk inside still becomes an empty record (as on the web)");
            Assert.AreEqual(0.8f, s.settings.master); Assert.IsTrue(s.settings.shadows, "only an explicit false turns shadows off"); Assert.AreEqual(1f, s.settings.resScale); Assert.AreEqual("auto", s.settings.quality);

            WriteRaw("{}");
            s = Fresh(); Assert.IsFalse(s.corrupt); Assert.AreEqual(DefaultSig(), Sig(s.state));
        }

        // ------------------------------------------------------------------ corrupt / future files
        [TestCase("this is not json")]
        [TestCase("{\"v\":1,\"coins\":50,\"owned\":{\"karts\":[\"dune_hopper\",\"tid")]
        [TestCase("[1,2,3]")]
        [TestCase("")]
        [TestCase("   \n ")]
        [TestCase("null")]
        [TestCase("42")]
        [TestCase("\"a string\"")]
        [TestCase("{\"v\":1,}")]
        [TestCase("{\"v\":1} trailing")]
        [TestCase("\u0001\u0002\u0003")]
        public void CorruptFilesGiveDefaultsAndABackupAndNeverThrow(string raw)
        {
            WriteRaw(raw);
            Save s = null;
            Assert.DoesNotThrow(() => s = Fresh());
            Assert.IsTrue(s.corrupt);
            Assert.IsTrue(File.Exists(path + ".corrupt"));
            Assert.AreEqual(raw, File.ReadAllText(path + ".corrupt"), "the raw text is kept for support");
            Assert.AreEqual(DefaultSig(), Sig(s.state));
            // the live file was replaced by a valid default save
            var again = Fresh();
            Assert.IsFalse(again.corrupt);
            Assert.AreEqual(DefaultSig(), Sig(again.state));
        }

        [Test]
        public void ATruncatedRealSaveIsCorruptAndTheBackupHoldsTheTruncatedText()
        {
            var s = Fresh(); s.AddCoins(777); s.SetGhost("coconut_cove", MakeGhost());
            string full = File.ReadAllText(path);
            string cut = full.Substring(0, full.Length / 2);
            WriteRaw(cut);
            var r = Fresh();
            Assert.IsTrue(r.corrupt); Assert.AreEqual(0, r.coins); Assert.AreEqual(cut, File.ReadAllText(path + ".corrupt"));
        }

        [Test]
        public void ACorruptBackupIsOverwrittenByTheNextCorruption()
        {
            WriteRaw("first garbage"); Fresh();
            Assert.AreEqual("first garbage", File.ReadAllText(path + ".corrupt"));
            WriteRaw("second garbage"); Fresh();
            Assert.AreEqual("second garbage", File.ReadAllText(path + ".corrupt"));
        }

        [TestCase("{\"v\":2,\"coins\":999}")]
        [TestCase("{\"v\":1.5,\"coins\":999}")]
        [TestCase("{\"v\":99,\"coins\":999,\"owned\":{\"karts\":[\"dune_hopper\",\"jet_shell\"]}}")]
        public void ASaveFromANewerVersionIsSetAsideNotLoaded(string raw)
        {
            WriteRaw(raw);
            var s = Fresh();
            Assert.IsTrue(s.corrupt); Assert.AreEqual(0, s.coins); Assert.AreEqual(1, s.state.v);
            Assert.AreEqual(raw, File.ReadAllText(path + ".corrupt"));
            Assert.AreEqual(DefaultSig(), Sig(s.state));
        }

        [Test]
        public void ResetRestoresDefaultsDeletesTheBackupAndPersists()
        {
            WriteRaw("garbage"); var s = Fresh();
            Assert.IsTrue(File.Exists(path + ".corrupt"));
            s.AddCoins(500); s.BuyKart("dune_hopper");
            using (var cap = new Cap())
            {
                s.Reset();
                CollectionAssert.AreEqual(new[] { "reset" }, cap.saves);
            }
            Assert.IsFalse(s.corrupt); Assert.IsFalse(File.Exists(path + ".corrupt")); Assert.AreEqual(0, s.coins);
            Assert.AreEqual(DefaultSig(), Sig(s.state));
            var again = Fresh(); Assert.IsFalse(again.corrupt); Assert.AreEqual(DefaultSig(), Sig(again.state));
        }

        // ------------------------------------------------------------------ coins
        [Test]
        public void AddCoinsMathAndStats()
        {
            var s = Fresh();
            Assert.AreEqual(100, s.AddCoins(100, "race")); Assert.AreEqual(100, s.state.stats.coinsEarned);
            using (var cap = new Cap())
            {
                Assert.AreEqual(100, s.AddCoins(0, "nothing"));
                CollectionAssert.IsEmpty(cap.saves); CollectionAssert.IsEmpty(cap.coins);
                Assert.AreEqual(160, s.AddCoins(60, "bonus"));
                Assert.AreEqual(1, cap.coins.Count); Assert.AreEqual(60, cap.coins[0].n); Assert.AreEqual(160, cap.coins[0].total); Assert.AreEqual("bonus", cap.coins[0].name);
                CollectionAssert.AreEqual(new[] { "coins" }, cap.saves);
            }
            Assert.AreEqual(160, s.state.stats.coinsEarned);
            Assert.AreEqual(120, s.AddCoins(-40)); Assert.AreEqual(160, s.state.stats.coinsEarned, "losing coins never counts as earned");
            Assert.AreEqual(0, s.AddCoins(-1000), "never negative"); Assert.AreEqual(0, s.coins);
            Assert.AreEqual(1000000000, s.AddCoins(int.MaxValue), "huge amounts are capped"); Assert.AreEqual(1000000000, s.state.stats.coinsEarned);
            Assert.AreEqual(1000000000, s.AddCoins(5)); Assert.AreEqual(1000000000, s.state.stats.coinsEarned);
            Assert.AreEqual(1000000000, Fresh().coins, "persisted");
        }

        [Test]
        public void SpendCoinsEdgeCases()
        {
            var s = Fresh(); s.AddCoins(100);
            using (var cap = new Cap())
            {
                Assert.IsFalse(s.SpendCoins(-1)); Assert.IsFalse(s.SpendCoins(101)); Assert.AreEqual(100, s.coins);
                CollectionAssert.IsEmpty(cap.saves, "a refused spend changes nothing and emits nothing");
                Assert.IsTrue(s.SpendCoins(0)); Assert.AreEqual(100, s.coins); CollectionAssert.IsEmpty(cap.saves);
                Assert.IsTrue(s.SpendCoins(30)); Assert.AreEqual(70, s.coins);
                Assert.AreEqual(1, cap.coins.Count); Assert.AreEqual(-30, cap.coins[0].n); Assert.AreEqual(70, cap.coins[0].total); Assert.AreEqual("spend", cap.coins[0].name);
                Assert.IsTrue(s.SpendCoins(70)); Assert.AreEqual(0, s.coins);
            }
            Assert.AreEqual(100, s.state.stats.coinsEarned, "spending does not touch coinsEarned");
            Assert.IsFalse(s.SpendCoins(1));
        }

        // ------------------------------------------------------------------ garage
        [TestCase("tide_runner", 1500)]
        [TestCase("crab_cruiser", 2500)]
        [TestCase("tiki_truck", 4000)]
        [TestCase("jet_shell", 7000)]
        [TestCase("moon_skipper", 15000)]
        public void BuyingAKartCostsItsPrice(string id, int price)
        {
            var s = Fresh();
            Assert.AreEqual(price, Karts.ById(id).price);
            Assert.IsFalse(s.OwnsKart(id));
            s.AddCoins(price - 1);
            string before = Sig(s.state);
            BuyResult r;
            using (var cap = new Cap())
            {
                r = s.BuyKart(id);
                CollectionAssert.IsEmpty(cap.saves, "a failed purchase emits nothing");
            }
            Assert.IsFalse(r.ok); Assert.AreEqual("coins", r.reason); Assert.AreEqual(price, r.cost);
            Assert.AreEqual(before, Sig(s.state), "not enough coins leaves the state unchanged");
            s.AddCoins(1);
            r = s.BuyKart(id);
            Assert.IsTrue(r.ok); Assert.IsNull(r.reason); Assert.AreEqual(price, r.cost);
            Assert.AreEqual(0, s.coins); Assert.IsTrue(s.OwnsKart(id));
            s.AddCoins(price);
            r = s.BuyKart(id);
            Assert.IsFalse(r.ok); Assert.AreEqual("owned", r.reason); Assert.AreEqual(price, s.coins, "cannot buy twice");
            Assert.AreEqual(1, s.state.ownedKarts.FindAll(x => x == id).Count);
        }

        [TestCase("koa", 1000)]
        [TestCase("fathom", 2000)]
        [TestCase("zuzu", 3000)]
        [TestCase("nana", 4000)]
        [TestCase("rook", 5000)]
        [TestCase("bibi", 6000)]
        public void BuyingADriverCostsItsPrice(string id, int price)
        {
            var s = Fresh();
            Assert.AreEqual(price, Drivers.ById(id).price);
            s.AddCoins(price - 1);
            string before = Sig(s.state);
            var r = s.BuyDriver(id);
            Assert.IsFalse(r.ok); Assert.AreEqual("coins", r.reason); Assert.AreEqual(price, r.cost); Assert.AreEqual(before, Sig(s.state));
            s.AddCoins(1);
            r = s.BuyDriver(id);
            Assert.IsTrue(r.ok); Assert.AreEqual(price, r.cost); Assert.AreEqual(0, s.coins); Assert.IsTrue(s.OwnsDriver(id));
            s.AddCoins(price); Assert.AreEqual("owned", s.BuyDriver(id).reason); Assert.AreEqual(price, s.coins);
        }

        [Test]
        public void BuyingUnknownOrFreeItemsIsRefused()
        {
            var s = Fresh(); s.AddCoins(99999);
            Assert.AreEqual("unknown", s.BuyKart("nope").reason); Assert.AreEqual("unknown", s.BuyDriver("nope").reason); Assert.AreEqual("unknown", s.BuyKart(null).reason);
            Assert.AreEqual("owned", s.BuyKart("dune_hopper").reason); Assert.AreEqual("owned", s.BuyDriver("pepper").reason); Assert.AreEqual("owned", s.BuyDriver("marlow").reason);
            Assert.AreEqual(99999, s.coins);
            Assert.IsTrue(s.OwnsKart("dune_hopper")); Assert.IsTrue(s.OwnsDriver("marlow")); Assert.IsFalse(s.OwnsKart("nope")); Assert.IsFalse(s.OwnsDriver(null));
        }

        [Test]
        public void SelectNeedsOwnership()
        {
            var s = Fresh(); s.AddCoins(5000);
            string before = Sig(s.state);
            using (var cap = new Cap())
            {
                Assert.IsFalse(s.Select("kart", "tide_runner")); Assert.IsFalse(s.Select("driver", "koa")); Assert.IsFalse(s.Select("kart", "nope")); Assert.IsFalse(s.Select("wheel", "dune_hopper"));
                CollectionAssert.IsEmpty(cap.saves);
            }
            Assert.AreEqual(before, Sig(s.state));
            Assert.IsTrue(s.Select("driver", "marlow")); Assert.AreEqual("marlow", s.selectedDriver);
            s.BuyKart("tide_runner"); Assert.IsTrue(s.Select("kart", "tide_runner"));
            var r = Fresh(); Assert.AreEqual("tide_runner", r.selectedKart); Assert.AreEqual("marlow", r.selectedDriver);
        }

        [Test]
        public void UpgradeCostsAreFourHundredTimesLevelPlusOneSquared()
        {
            var s = Fresh();
            int[] expected = { 400, 1600, 3600, 6400 };
            for (int l = 0; l < 4; l++) { Assert.AreEqual(expected[l], Karts.UpgradeCost(l)); }
            s.AddCoins(13000);      // the four levels cost 12000 in total
            int total = s.coins;
            for (int l = 0; l < 4; l++)
            {
                Assert.AreEqual(l, s.UpgradeLevel("dune_hopper", "speed"));
                Assert.AreEqual(expected[l], s.NextUpgradeCost("dune_hopper", "speed").Value);
                int before = s.coins;
                var r = s.BuyUpgrade("dune_hopper", "speed");
                Assert.IsTrue(r.ok, "level " + l); Assert.AreEqual(expected[l], r.cost); Assert.AreEqual(l + 1, r.level); Assert.AreEqual(before - expected[l], s.coins);
            }
            Assert.AreEqual(total - 12000, s.coins);
            Assert.AreEqual(Karts.UpgradeMaxLevel, s.UpgradeLevel("dune_hopper", "speed"));
            Assert.IsFalse(s.NextUpgradeCost("dune_hopper", "speed").HasValue, "no price at the maximum");
            s.AddCoins(100000); int rich = s.coins;
            var max = s.BuyUpgrade("dune_hopper", "speed");
            Assert.IsFalse(max.ok); Assert.AreEqual("max", max.reason); Assert.AreEqual(rich, s.coins); Assert.AreEqual(4, s.UpgradeLevel("dune_hopper", "speed"));
            var up = Fresh().UpgradesFor("dune_hopper");
            Assert.AreEqual(4, up.speed); Assert.AreEqual(0, up.accel); Assert.AreEqual(0, up.handling);
        }

        [Test]
        public void UpgradesRefuseLockedUnknownAndUnaffordable()
        {
            var s = Fresh(); s.AddCoins(399);
            string before = Sig(s.state);
            var r = s.BuyUpgrade("dune_hopper", "accel");
            Assert.IsFalse(r.ok); Assert.AreEqual("coins", r.reason); Assert.AreEqual(400, r.cost); Assert.AreEqual(before, Sig(s.state));
            s.AddCoins(100000); before = Sig(s.state);
            r = s.BuyUpgrade("jet_shell", "speed");
            Assert.IsFalse(r.ok); Assert.AreEqual("locked", r.reason, "a kart that is not owned cannot be upgraded");
            Assert.AreEqual("unknown", s.BuyUpgrade("nope", "speed").reason); Assert.AreEqual("unknown", s.BuyUpgrade("dune_hopper", "nitro").reason);
            Assert.AreEqual(before, Sig(s.state));
            Assert.AreEqual(0, s.UpgradeLevel("jet_shell", "speed")); Assert.AreEqual(400, s.NextUpgradeCost("jet_shell", "speed").Value);
            Assert.AreEqual(default(KartUpgrades).speed, s.UpgradesFor("nope").speed);
            s.BuyKart("jet_shell");
            r = s.BuyUpgrade("jet_shell", "handling"); Assert.IsTrue(r.ok); Assert.AreEqual(1, s.UpgradesFor("jet_shell").handling);
        }

        // ------------------------------------------------------------------ cups
        [TestCase(1, "gold")]
        [TestCase(2, "silver")]
        [TestCase(3, "bronze")]
        [TestCase(4, null)]
        [TestCase(8, null)]
        public void CupTrophiesFollowThePlace(int place, string trophy)
        {
            var s = Fresh();
            Assert.IsNull(s.CupResult("sandcastle", "normal"));
            var r = s.RecordCup("sandcastle", "normal", place);
            Assert.AreEqual(trophy, r.trophy); Assert.IsTrue(r.improved);
            var rec = s.CupResult("sandcastle", "normal");
            Assert.AreEqual(place, rec.best); Assert.AreEqual(trophy, rec.trophy); Assert.AreEqual(1, rec.plays);
            Assert.AreEqual(place <= 3, r.unlocked.Contains("tempest")); Assert.AreEqual(place <= 3, s.CupUnlocked("tempest"));
            Assert.AreEqual(place <= 3 ? 1 : 0, s.TrophyCount());
        }

        [Test]
        public void CupBestOnlyImprovesAndPlaysCount()
        {
            var s = Fresh();
            Assert.IsTrue(s.RecordCup("sandcastle", "hard", 5).improved);
            var worse = s.RecordCup("sandcastle", "hard", 7);
            Assert.IsFalse(worse.improved); Assert.IsNull(worse.trophy); Assert.AreEqual(5, s.CupResult("sandcastle", "hard").best); Assert.AreEqual(2, s.CupResult("sandcastle", "hard").plays);
            Assert.IsTrue(s.RecordCup("sandcastle", "hard", 3).improved); Assert.AreEqual("bronze", s.CupResult("sandcastle", "hard").trophy);
            Assert.IsFalse(s.RecordCup("sandcastle", "hard", 3).improved, "equal is not an improvement"); Assert.AreEqual(4, s.CupResult("sandcastle", "hard").plays);
            Assert.IsTrue(s.RecordCup("sandcastle", "hard", 1).improved); Assert.AreEqual("gold", s.CupResult("sandcastle", "hard").trophy);
            var after = s.RecordCup("sandcastle", "hard", 6);
            Assert.IsNull(after.trophy, "the result describes this run"); Assert.AreEqual("gold", s.CupResult("sandcastle", "hard").trophy, "the record keeps the best");
            Assert.IsNull(s.CupResult("sandcastle", "easy"), "difficulties are separate"); Assert.IsNull(s.CupResult("tempest", "hard"));
            Assert.AreEqual(6, s.state.stats.cups);
            Assert.AreEqual(1, s.TrophyCount());
            Assert.AreEqual(6, Fresh().CupResult("sandcastle", "hard").plays);
        }

        [Test]
        public void CupPlacesAreClampedToOneToEight()
        {
            var s = Fresh();
            s.RecordCup("sandcastle", "easy", 12); Assert.AreEqual(8, s.CupResult("sandcastle", "easy").best); Assert.IsNull(s.CupResult("sandcastle", "easy").trophy);
            s.RecordCup("sandcastle", "normal", 0); Assert.AreEqual(1, s.CupResult("sandcastle", "normal").best); Assert.AreEqual("gold", s.CupResult("sandcastle", "normal").trophy);
        }

        [Test]
        public void TempestUnlocksOnlyWithASandcastlePodiumAndOnlyOnce()
        {
            var s = Fresh();
            Assert.IsTrue(s.CupUnlocked("sandcastle")); Assert.IsFalse(s.CupUnlocked("tempest")); Assert.IsFalse(s.CupUnlocked("nope"));
            Assert.AreEqual(0, s.RecordCup("sandcastle", "easy", 4).unlocked.Count); Assert.IsFalse(s.CupUnlocked("tempest"));
            Assert.AreEqual(0, s.RecordCup("postcard", "easy", 1).unlocked.Count, "a Postcard podium (the last cup) unlocks nothing");
            CollectionAssert.AreEqual(new[] { "riptide" }, s.RecordCup("tempest", "easy", 1).unlocked, "a Tempest podium opens the Riptide Cup, and cannot unlock Tempest itself");
            Assert.IsFalse(s.CupUnlocked("tempest")); Assert.IsTrue(s.CupUnlocked("riptide"));
            var first = s.RecordCup("sandcastle", "easy", 3);
            CollectionAssert.AreEqual(new[] { "tempest" }, first.unlocked); Assert.IsTrue(s.CupUnlocked("tempest"));
            var second = s.RecordCup("sandcastle", "hard", 2);
            Assert.AreEqual(0, second.unlocked.Count, "already unlocked, not listed again");
            Assert.AreEqual(1, s.state.unlockedCups.FindAll(c => c == "tempest").Count);
            Assert.IsTrue(Fresh().CupUnlocked("tempest"), "persisted");
        }

        [Test]
        public void TrophyCountCountsEveryCupAndDifficulty()
        {
            var s = Fresh();
            s.RecordCup("sandcastle", "easy", 1); s.RecordCup("sandcastle", "normal", 2); s.RecordCup("sandcastle", "hard", 5); s.RecordCup("tempest", "easy", 3);
            Assert.AreEqual(3, s.TrophyCount());
        }

        // ------------------------------------------------------------------ records
        [Test]
        public void RaceRecordsTrackBestLapAndPerLapCountTimes()
        {
            var s = Fresh();
            var empty = s.Records("coconut_cove");
            Assert.IsFalse(empty.race.bestLap.HasValue); Assert.AreEqual(0, empty.race.times.Count); Assert.IsFalse(empty.tt.time.HasValue); Assert.AreEqual(0, empty.tt.laps);
            Assert.AreEqual(0, s.state.records.Count, "reading records does not create them");

            var a = s.RecordRun("coconut_cove", "race", 3, 95.5f, 31.5f);
            Assert.IsTrue(a.newLap); Assert.IsTrue(a.newTime); Assert.IsFalse(a.prevLap.HasValue); Assert.IsFalse(a.prevTime.HasValue);
            var b = s.RecordRun("coconut_cove", "race", 3, 96f, 32f);
            Assert.IsFalse(b.newLap); Assert.IsFalse(b.newTime); Assert.AreEqual(31.5, b.prevLap.Value); Assert.AreEqual(95.5, b.prevTime.Value);
            var c = s.RecordRun("coconut_cove", "race", 3, 94f, 31.75f);
            Assert.IsFalse(c.newLap); Assert.IsTrue(c.newTime); Assert.AreEqual(95.5, c.prevTime.Value);
            Assert.AreEqual(31.5, s.Records("coconut_cove").race.bestLap.Value); Assert.AreEqual(94.0, s.Records("coconut_cove").race.times[3]);
            var d = s.RecordRun("coconut_cove", "race", 5, 160f, 31f);
            Assert.IsTrue(d.newLap); Assert.AreEqual(31.5, d.prevLap.Value); Assert.IsTrue(d.newTime); Assert.IsFalse(d.prevTime.HasValue, "a different lap count has its own time");
            Assert.AreEqual(31.0, s.Records("coconut_cove").race.bestLap.Value); Assert.AreEqual(94.0, s.Records("coconut_cove").race.times[3]); Assert.AreEqual(160.0, s.Records("coconut_cove").race.times[5]);
            var e = s.RecordRun("coconut_cove", "race", 3, 0f, 0f);
            Assert.IsFalse(e.newLap); Assert.IsFalse(e.newTime, "zero / DNF times never count");
            Assert.IsFalse(s.Records("coconut_cove").tt.time.HasValue, "time trial records are separate");
            Assert.IsFalse(s.Records("lantern_pier").race.bestLap.HasValue, "tracks are separate");
            var again = Fresh().Records("coconut_cove");
            Assert.AreEqual(31.0, again.race.bestLap.Value); Assert.AreEqual(2, again.race.times.Count);
        }

        [Test]
        public void TimeTrialRecordsAndTheLapsDifferRule()
        {
            var s = Fresh();
            var a = s.RecordRun("coconut_cove", "tt", 3, 90f, 30f);
            Assert.IsTrue(a.newLap); Assert.IsTrue(a.newTime); Assert.IsFalse(a.prevLap.HasValue); Assert.IsFalse(a.prevTime.HasValue);
            var b = s.RecordRun("coconut_cove", "tt", 3, 91f, 29.5f);
            Assert.IsTrue(b.newLap); Assert.AreEqual(30.0, b.prevLap.Value); Assert.IsFalse(b.newTime); Assert.AreEqual(90.0, b.prevTime.Value);
            var tt = s.Records("coconut_cove").tt;
            Assert.AreEqual(29.5, tt.bestLap.Value); Assert.AreEqual(90.0, tt.time.Value); Assert.AreEqual(3, tt.laps);
            var c = s.RecordRun("coconut_cove", "tt", 5, 150f, 31f);
            Assert.IsFalse(c.newLap); Assert.AreEqual(29.5, c.prevLap.Value); Assert.IsFalse(c.prevTime.HasValue, "stored time is for 3 laps");
            Assert.IsTrue(c.newTime, "a run with a different lap count replaces the stored time even if slower");
            tt = s.Records("coconut_cove").tt; Assert.AreEqual(150.0, tt.time.Value); Assert.AreEqual(5, tt.laps); Assert.AreEqual(29.5, tt.bestLap.Value);
            var d = s.RecordRun("coconut_cove", "tt", 3, 95f, 32f);
            Assert.IsTrue(d.newTime); Assert.IsFalse(d.prevTime.HasValue); Assert.AreEqual(95.0, s.Records("coconut_cove").tt.time.Value); Assert.AreEqual(3, s.Records("coconut_cove").tt.laps);
            var e = s.RecordRun("coconut_cove", "tt", 3, 96f, 40f);
            Assert.IsFalse(e.newTime); Assert.IsFalse(e.newLap); Assert.AreEqual(95.0, e.prevTime.Value);
            Assert.IsFalse(s.Records("coconut_cove").race.bestLap.HasValue, "race records untouched by time trials");
            var f = s.RecordRun("coconut_cove", "tt", 3, 0f, 0f);
            Assert.IsFalse(f.newLap); Assert.IsFalse(f.newTime);
            Assert.AreEqual(95.0, Fresh().Records("coconut_cove").tt.time.Value);
        }

        [Test]
        public void FloatTimesAreStoredAsTheirShortestDecimal()
        {
            var s = Fresh();
            s.RecordRun("coconut_cove", "race", 3, 93.38333f, 31.5f);
            Assert.AreEqual(93.38333, s.Records("coconut_cove").race.times[3], "not 93.3833312988");
            StringAssert.Contains("\"times\":{\"3\":93.38333}", File.ReadAllText(path));
            s.RecordRun("coconut_cove", "tt", 3, 93.38333f, 31.5f);
            Assert.AreEqual(93.38333, s.Records("coconut_cove").tt.time.Value);
            Assert.AreEqual(93.38333, Fresh().Records("coconut_cove").tt.time.Value);
        }

        [Test]
        public void ARecordKeyListsLapCountsInAscendingOrderAndNullForAbsentTimes()
        {
            var s = Fresh();
            s.RecordRun("t", "race", 5, 160f, 31f); s.RecordRun("t", "race", 2, 60f, 30f);
            string json = SaveCodec.ToJson(s.state);
            StringAssert.Contains("\"records\":{\"t\":{\"race\":{\"bestLap\":30,\"times\":{\"2\":60,\"5\":160}},\"tt\":{\"bestLap\":null,\"time\":null,\"laps\":null}}}", json);
        }

        // ------------------------------------------------------------------ ghosts
        [Test]
        public void GhostSetGetClearAndPersistence()
        {
            var s = Fresh();
            Assert.IsNull(s.Ghost("coconut_cove"));
            var g = MakeGhost();
            Assert.IsTrue(s.SetGhost("coconut_cove", g));
            var stored = s.Ghost("coconut_cove");
            Assert.AreNotSame(g, stored, "a validated copy is stored");
            g.lapTimes.Add(1); g.time = 5;
            Assert.AreEqual(93.38333, s.Ghost("coconut_cove").time); Assert.AreEqual(3, s.Ghost("coconut_cove").lapTimes.Count);
            Assert.AreEqual(1, stored.v);
            var r = Fresh();
            Assert.AreEqual(93.38333, r.Ghost("coconut_cove").time); Assert.AreEqual(4, r.Ghost("coconut_cove").n);
            r.ClearGhost("coconut_cove");
            Assert.IsNull(r.Ghost("coconut_cove")); Assert.IsNull(Fresh().Ghost("coconut_cove"));
            r.ClearGhost("never_had_one");
        }

        [Test]
        public void BadGhostsAreRejectedAndTheOldOneStays()
        {
            var s = Fresh();
            Assert.IsTrue(s.SetGhost("coconut_cove", MakeGhost()));
            string before = Sig(s.state);
            using (var cap = new Cap())
            {
                Assert.IsFalse(s.SetGhost("coconut_cove", null));
                var noData = MakeGhost(); noData.data = null; Assert.IsFalse(s.SetGhost("coconut_cove", noData));
                Assert.IsFalse(s.SetGhost("coconut_cove", MakeGhost(time: 0))); Assert.IsFalse(s.SetGhost("coconut_cove", MakeGhost(time: -3)));
                Assert.IsFalse(s.SetGhost("coconut_cove", MakeGhost(time: double.NaN))); Assert.IsFalse(s.SetGhost("coconut_cove", MakeGhost(time: double.PositiveInfinity)));
                var n1 = MakeGhost(); n1.n = 1; Assert.IsFalse(s.SetGhost("coconut_cove", n1));
                var n0 = MakeGhost(); n0.n = 0; Assert.IsFalse(s.SetGhost("coconut_cove", n0));
                Assert.IsFalse(s.SetGhost(new string('x', 41), MakeGhost()), "track ids are limited to 40 characters");
                Assert.IsFalse(s.SetGhost(null, MakeGhost()));
                CollectionAssert.IsEmpty(cap.saves);
            }
            Assert.AreEqual(before, Sig(s.state));
            Assert.IsTrue(s.SetGhost(new string('x', 40), MakeGhost()), "exactly 40 is fine");
        }

        [Test]
        public void GhostFieldsAreClampedLikeTheWeb()
        {
            var s = Fresh();
            var g = MakeGhost(kart: "nope", driver: "nobody");
            g.hz = 500; g.laps = 20; g.lapTimes = new List<double> { -5, 1e9, 30, double.NaN };
            Assert.IsTrue(s.SetGhost("a", g));
            var a = s.Ghost("a");
            Assert.AreEqual(60.0, a.hz); Assert.AreEqual(9, a.laps); Assert.AreEqual("dune_hopper", a.kart); Assert.AreEqual("pepper", a.driver);
            CollectionAssert.AreEqual(new[] { 0.0, 1e5, 30.0, 0.0 }, a.lapTimes);
            g = MakeGhost(); g.hz = 0.1; g.laps = 0; Assert.IsTrue(s.SetGhost("b", g));
            Assert.AreEqual(1.0, s.Ghost("b").hz); Assert.AreEqual(1, s.Ghost("b").laps);
            g = MakeGhost(); g.hz = double.NaN; Assert.IsTrue(s.SetGhost("c", g)); Assert.AreEqual(15.0, s.Ghost("c").hz);
        }

        [Test]
        public void LargeGhostsRoundTripThroughTheFile()
        {
            var s = Fresh();
            var list = new List<GhostSample>();
            for (int i = 0; i < 6000; i++) list.Add(new GhostSample { x = (i % 400) * 0.37f - 70f, y = (i % 7) * 0.1f, z = i * 0.05f, h = (i % 63) * 0.1f, d = i * 0.5f });
            var g = new GhostData { time = 400, laps = 3, hz = 15, n = list.Count, data = GhostCodec.Encode(list), lapTimes = new List<double> { 130, 135, 135 } };
            Assert.IsTrue(s.SetGhost("one", g)); Assert.IsTrue(s.SetGhost("two", g));
            Assert.Greater(new FileInfo(path).Length, 100 * 1024);
            var r = Fresh();
            Assert.IsFalse(r.corrupt);
            Assert.AreEqual(g.data, r.Ghost("one").data); Assert.AreEqual(g.data, r.Ghost("two").data); Assert.AreEqual(6000, r.Ghost("two").n);
        }

        // ------------------------------------------------------------------ settings / stats / misc
        [Test]
        public void SettingsAreSanitisedOnEveryChange()
        {
            var s = Fresh(); var live = s.settings;
            using (var cap = new Cap())
            {
                s.SetSetting(x => { x.master = 2f; x.music = -1f; x.resScale = 0.6f; x.quality = "ultra"; x.autoLevel = "max"; x.controlScheme = "wheel"; x.tiltSensitivity = 100f; });
                CollectionAssert.AreEqual(new[] { "settings" }, cap.saves);
            }
            Assert.AreSame(live, s.settings, "callers holding the settings object keep a live view");
            Assert.AreEqual(1f, live.master); Assert.AreEqual(0f, live.music); Assert.AreEqual(1f, live.resScale); Assert.AreEqual("auto", live.quality); Assert.AreEqual("high", live.autoLevel);
            Assert.AreEqual("auto", live.controlScheme); Assert.AreEqual(60f, live.tiltSensitivity);
            s.SetSetting(x => { x.resScale = 0.5f; x.quality = "low"; x.autoLevel = "medium"; x.controlScheme = "gamepad"; x.tiltSensitivity = 5f; x.master = float.NaN; x.tiltInvert = true; });
            Assert.AreEqual(0.5f, live.resScale); Assert.AreEqual("low", live.quality); Assert.AreEqual("medium", live.autoLevel); Assert.AreEqual("gamepad", live.controlScheme);
            Assert.AreEqual(10f, live.tiltSensitivity); Assert.AreEqual(0.8f, live.master, "NaN falls back to the default"); Assert.IsTrue(live.tiltInvert);
            s.SetSetting(x => x.resScale = 0.75f); Assert.AreEqual(0.75f, live.resScale);
            var r = Fresh().settings;
            Assert.AreEqual(0.75f, r.resScale); Assert.AreEqual("low", r.quality); Assert.AreEqual("gamepad", r.controlScheme); Assert.AreEqual(10f, r.tiltSensitivity);
            // steering options: slider is a scheme; curves must be valid (else the default), ramp / travel clamp
            s.SetSetting(x => { x.controlScheme = "slider"; x.tiltCurve = new[] { 0.5f, 0.9f, 0.6f, 0.1f, 0.7f, 0.2f }; x.sliderCurve = null; x.buttonRamp = 9f; x.sliderTravel = 1f; });
            Assert.AreEqual("slider", live.controlScheme); Assert.AreEqual("standard", ResponseCurve.PresetOf(live.tiltCurve)); Assert.AreEqual("standard", ResponseCurve.PresetOf(live.sliderCurve));
            Assert.AreEqual(SaveCodec.ButtonRampMax, live.buttonRamp); Assert.AreEqual(SaveCodec.SliderTravelMin, live.sliderTravel);
            s.SetSetting(x => { x.buttonRamp = float.NaN; x.sliderTravel = 500f; }); Assert.AreEqual(0.3f, live.buttonRamp); Assert.AreEqual(SaveCodec.SliderTravelMax, live.sliderTravel);
            s.SetSetting(x => x.sliderSide = "right"); Assert.AreEqual("right", live.sliderSide);
            s.SetSetting(x => x.sliderSide = "middle"); Assert.AreEqual("left", live.sliderSide, "unknown side falls back to left");
            s.SetSetting(x => x.sliderSide = null); Assert.AreEqual("left", live.sliderSide);
        }

        [Test]
        public void StoredSteeringCurvesAreValidatedOnLoad()
        {
            WriteRaw("{\"v\":1,\"settings\":{\"controlScheme\":\"slider\",\"tiltCurve\":[0.2,0.1,0.5,0.4,0.8,0.7],\"sliderCurve\":[0.2,\"x\",0.5,0.4,0.8,0.7],"
                + "\"buttonRamp\":0.6,\"sliderTravel\":-5,\"sliderSide\":7}}");
            var st = Fresh().settings;
            Assert.AreEqual("slider", st.controlScheme);
            CollectionAssert.AreEqual(new[] { 0.2f, 0.1f, 0.5f, 0.4f, 0.8f, 0.7f }, st.tiltCurve);
            Assert.AreEqual("standard", ResponseCurve.PresetOf(st.sliderCurve), "a malformed curve falls back to the default");
            Assert.AreEqual(0.6f, st.buttonRamp, 1e-6f); Assert.AreEqual(SaveCodec.SliderTravelMin, st.sliderTravel); Assert.AreEqual("left", st.sliderSide, "a non-string side is ignored");
            WriteRaw("{\"v\":1,\"settings\":{\"tiltCurve\":[0.2,0.1,0.5],\"sliderCurve\":{\"a\":1}}}");
            st = Fresh().settings;
            Assert.AreEqual("standard", ResponseCurve.PresetOf(st.tiltCurve)); Assert.AreEqual("standard", ResponseCurve.PresetOf(st.sliderCurve));
        }

        [Test]
        public void NoteRaceCountsRacesAndWins()
        {
            var s = Fresh();
            using (var cap = new Cap())
            {
                s.NoteRace(1); s.NoteRace(2); s.NoteRace(1); s.NoteRace(8);
                CollectionAssert.AreEqual(new[] { "stats", "stats", "stats", "stats" }, cap.saves);
            }
            Assert.AreEqual(4, s.state.stats.races); Assert.AreEqual(2, s.state.stats.wins);
            Assert.AreEqual(4, Fresh().state.stats.races);
        }

        [Test]
        public void EveryChangeEmitsSaveWithItsName()
        {
            var s = Fresh();
            using (var cap = new Cap())
            {
                s.AddCoins(5000); s.BuyKart("tide_runner"); s.Select("kart", "tide_runner"); s.BuyUpgrade("tide_runner", "speed"); s.RecordCup("sandcastle", "easy", 1);
                s.RecordRun("coconut_cove", "race", 3, 90f, 30f); s.SetGhost("coconut_cove", MakeGhost()); s.ClearGhost("coconut_cove"); s.SetSetting(x => x.sfx = 0.5f); s.NoteRace(1); s.Reset();
                Assert.AreEqual("coins,coins,owned,selected,coins,upgrades,cups,records,ghost,ghost,settings,stats,reset", string.Join(",", cap.saves));
            }
        }

        [Test]
        public void PurchasesEmitTheirOwnEvents()
        {
            var s = Fresh(); s.AddCoins(10000);
            var log = new List<string>();
            var o1 = Events.Bus.On("purchase", d => log.Add("purchase " + d.type + " " + d.name + " " + d.n));
            var o2 = Events.Bus.On("upgrade", d => log.Add("upgrade " + d.name + " " + d.source + " " + d.n + " " + d.total));
            try { s.BuyKart("tide_runner"); s.BuyDriver("koa"); s.BuyUpgrade("tide_runner", "accel"); }
            finally { o1(); o2(); }
            CollectionAssert.AreEqual(new[] { "purchase kart tide_runner 1500", "purchase driver koa 1000", "upgrade tide_runner accel 1 400" }, log);
        }

        [Test]
        public void SnapshotIsADeepCopy()
        {
            var s = Fresh(); s.AddCoins(3000); s.BuyKart("tide_runner"); s.BuyUpgrade("tide_runner", "speed"); s.RecordCup("sandcastle", "easy", 2); s.RecordRun("c", "race", 3, 80f, 27f); s.SetGhost("c", MakeGhost());
            var snap = s.Snapshot();
            Assert.AreEqual(Sig(s.state), Sig(snap)); Assert.AreEqual(s.state.created, snap.created);
            snap.coins = 1; snap.ownedKarts.Add("x"); snap.upgrades["tide_runner"].speed = 4; snap.cups["sandcastle"]["easy"].best = 8; snap.records["c"].race.times[3] = 1; snap.ghosts["c"].lapTimes.Clear(); snap.settings.master = 0f;
            Assert.AreEqual(1100, s.coins); Assert.AreEqual(2, s.state.ownedKarts.Count); Assert.AreEqual(1, s.UpgradeLevel("tide_runner", "speed")); Assert.AreEqual(2, s.CupResult("sandcastle", "easy").best);
            Assert.AreEqual(80.0, s.Records("c").race.times[3]); Assert.AreEqual(3, s.Ghost("c").lapTimes.Count); Assert.AreEqual(0.8f, s.settings.master);
        }

        [Test]
        public void WritesAreAtomicAndCreateMissingFolders()
        {
            string nested = Path.Combine(Path.Combine(dir, "sub"), "deeper");
            string file = Path.Combine(nested, Save.FileName);
            var s = Save.UseFile(file);
            for (int i = 0; i < 5; i++) s.AddCoins(10);     // first write = Move, the rest = Replace
            Assert.IsTrue(File.Exists(file)); Assert.IsFalse(File.Exists(file + ".tmp"));
            Assert.DoesNotThrow(() => MiniJson.Parse(File.ReadAllText(file)));
            Assert.AreEqual(50, Save.UseFile(file).coins);
        }

        [Test]
        public void InMemorySavesNeverTouchTheDisk()
        {
            var s = Save.UseInMemory();
            Assert.IsNull(s.FilePath); Assert.AreSame(s, Save.Instance);
            s.AddCoins(10); s.Persist();
            Assert.AreEqual(10, s.coins);
            Assert.AreEqual(DefaultSig(), Sig(Save.UseInMemory().state), "a new in-memory save starts from the defaults");
        }

        [Test]
        public void UseFileReplacesTheSingleton()
        {
            var a = Save.UseFile(path); a.AddCoins(42);
            Assert.AreSame(a, Save.Instance);
            var b = Save.UseFile(path);
            Assert.AreNotSame(a, b); Assert.AreSame(b, Save.Instance); Assert.AreEqual(42, b.coins, "a simulated restart sees the persisted state");
        }
    }

    public class MiniJsonTests
    {
        [Test]
        public void ParsesEveryValueType()
        {
            var root = (Dictionary<string, object>)MiniJson.Parse(" {\"a\": 1, \"b\": [true, false, null, \"x\", 2.5], \"c\": {\"d\": -2.5e2, \"e\": {}}, \"f\": []} ");
            Assert.AreEqual(1.0, root["a"]);
            var b = (List<object>)root["b"];
            Assert.AreEqual(5, b.Count); Assert.AreEqual(true, b[0]); Assert.AreEqual(false, b[1]); Assert.IsNull(b[2]); Assert.AreEqual("x", b[3]); Assert.AreEqual(2.5, b[4]);
            var c = (Dictionary<string, object>)root["c"];
            Assert.AreEqual(-250.0, c["d"]); Assert.AreEqual(0, ((Dictionary<string, object>)c["e"]).Count); Assert.AreEqual(0, ((List<object>)root["f"]).Count);
            Assert.AreEqual(true, MiniJson.Parse("true")); Assert.IsNull(MiniJson.Parse("null")); Assert.AreEqual("s", MiniJson.Parse("\"s\"")); Assert.AreEqual(7.0, MiniJson.Parse("7"));
        }

        [Test]
        public void KeepsInsertionOrderAndLastDuplicateWins()
        {
            var d = (Dictionary<string, object>)MiniJson.Parse("{\"z\":1,\"a\":2,\"m\":3,\"a\":9}");
            Assert.AreEqual("z,a,m", string.Join(",", new List<string>(d.Keys)));
            Assert.AreEqual(9.0, d["a"]);
        }

        [Test]
        public void ParsesEscapesAndUnicode()
        {
            Assert.AreEqual("\"\\/\b\f\n\r\t\u00e9\ud83d\ude00", MiniJson.Parse("\"\\\"\\\\\\/\\b\\f\\n\\r\\t\\u00e9\\ud83d\\ude00\""));
            Assert.AreEqual("caf\u00e9 \u4e2d\u6587 \ud83d\ude00", MiniJson.Parse("\"caf\u00e9 \u4e2d\u6587 \ud83d\ude00\""));
            Assert.AreEqual("A", MiniJson.Parse("\"\\u0041\"")); Assert.AreEqual("\u00ff", MiniJson.Parse("\"\\u00FF\""));
            Assert.AreEqual("", MiniJson.Parse("\"\""));
        }

        [Test]
        public void ParsesNumbers()
        {
            Assert.AreEqual(0.0, MiniJson.Parse("0")); Assert.AreEqual(0.0, MiniJson.Parse("-0")); Assert.AreEqual(1000.0, MiniJson.Parse("1e3")); Assert.AreEqual(0.01, MiniJson.Parse("1E-2"));
            Assert.AreEqual(-12.5, MiniJson.Parse("-12.5")); Assert.AreEqual(1e21, MiniJson.Parse("1e+21")); Assert.AreEqual(123456789012345678.0, MiniJson.Parse("123456789012345678"));
            Assert.AreEqual(9007199254740991.0, MiniJson.Parse("9007199254740991")); Assert.AreEqual(1700000000000.0, MiniJson.Parse("1700000000000"));
            Assert.AreEqual(double.PositiveInfinity, MiniJson.Parse("1e999")); Assert.AreEqual(double.NegativeInfinity, MiniJson.Parse("-1e999"));
            Assert.AreEqual(93.38333, MiniJson.Parse("93.38333"));
        }

        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{")]
        [TestCase("}")]
        [TestCase("[")]
        [TestCase("[1,")]
        [TestCase("[1,]")]
        [TestCase("[,1]")]
        [TestCase("{\"a\":1,}")]
        [TestCase("{'a':1}")]
        [TestCase("{a:1}")]
        [TestCase("{\"a\" 1}")]
        [TestCase("{\"a\":}")]
        [TestCase("{1:2}")]
        [TestCase("[1 2]")]
        [TestCase("01")]
        [TestCase("-")]
        [TestCase("1.")]
        [TestCase(".5")]
        [TestCase("+1")]
        [TestCase("1e")]
        [TestCase("1e+")]
        [TestCase("--1")]
        [TestCase("tru")]
        [TestCase("nul")]
        [TestCase("True")]
        [TestCase("NaN")]
        [TestCase("Infinity")]
        [TestCase("\"abc")]
        [TestCase("\"a\nb\"")]
        [TestCase("\"a\tb\"")]
        [TestCase("\"\\x\"")]
        [TestCase("\"\\u12\"")]
        [TestCase("\"\\u12g4\"")]
        [TestCase("\"\\")]
        [TestCase("[1] x")]
        [TestCase("{} {}")]
        [TestCase("1 2")]
        [TestCase("// c\n1")]
        public void BadInputThrowsFormatException(string text)
        {
            Assert.Throws<FormatException>(() => MiniJson.Parse(text));
        }

        [Test]
        public void NullInputThrowsFormatException() { Assert.Throws<FormatException>(() => MiniJson.Parse(null)); }

        [Test]
        public void NestingIsLimitedWithoutOverflowingTheStack()
        {
            Assert.DoesNotThrow(() => MiniJson.Parse(new string('[', 40) + new string(']', 40)));
            Assert.DoesNotThrow(() => MiniJson.Parse(new string('[', MiniJson.MaxDepth) + new string(']', MiniJson.MaxDepth)));
            Assert.Throws<FormatException>(() => MiniJson.Parse(new string('[', MiniJson.MaxDepth + 1) + new string(']', MiniJson.MaxDepth + 1)));
            Assert.Throws<FormatException>(() => MiniJson.Parse(new string('[', 200000)));
            var sb = new StringBuilder(); for (int i = 0; i < 100; i++) sb.Append("{\"a\":"); sb.Append("1"); for (int i = 0; i < 100; i++) sb.Append('}');
            Assert.Throws<FormatException>(() => MiniJson.Parse(sb.ToString()));
        }

        [Test]
        public void SerializesScalarsLikeJsonStringify()
        {
            Assert.AreEqual("null", MiniJson.Serialize(null)); Assert.AreEqual("true", MiniJson.Serialize(true)); Assert.AreEqual("false", MiniJson.Serialize(false));
            Assert.AreEqual("5", MiniJson.Serialize(5)); Assert.AreEqual("-7", MiniJson.Serialize(-7)); Assert.AreEqual("1700000000000", MiniJson.Serialize(1700000000000L));
            Assert.AreEqual("1.5", MiniJson.Serialize(1.5)); Assert.AreEqual("0.1", MiniJson.Serialize(0.1)); Assert.AreEqual("100", MiniJson.Serialize(100.0)); Assert.AreEqual("0", MiniJson.Serialize(-0.0));
            Assert.AreEqual("-3", MiniJson.Serialize(-3.0)); Assert.AreEqual("93.38333", MiniJson.Serialize(93.38333)); Assert.AreEqual("0.8", MiniJson.Serialize(0.8f));
            Assert.AreEqual("93.38333", MiniJson.Serialize(93.38333f), "a float is written as its shortest decimal"); Assert.AreEqual("0.1", MiniJson.Serialize(0.1f)); Assert.AreEqual("3", MiniJson.Serialize(3f));
            Assert.AreEqual("null", MiniJson.Serialize(double.NaN)); Assert.AreEqual("null", MiniJson.Serialize(double.PositiveInfinity)); Assert.AreEqual("null", MiniJson.Serialize(double.NegativeInfinity));
            Assert.AreEqual("null", MiniJson.Serialize(float.NaN)); Assert.AreEqual("null", MiniJson.Serialize(float.PositiveInfinity));
            Assert.AreEqual("\"hi\"", MiniJson.Serialize("hi"));
            Assert.AreEqual("\"a\\\"b\\\\c\\n\\r\\t\\b\\f\\u0001\u00e9/\"", MiniJson.Serialize("a\"b\\c\n\r\t\b\f\u0001\u00e9/"));
        }

        [Test]
        public void DoublesRoundTripExactly()
        {
            double[] values = { 0.1, 1.0 / 3.0, 123456.789, 1e-10, 2.5e30, Math.PI, -Math.E, 93.38333, 31.123456, 1e15, 1e16, 123456789012345678.0, 5e-324, 1.7976931348623157e308, 0.30000000000000004 };
            foreach (double v in values)
            {
                string text = MiniJson.Serialize(v);
                Assert.AreEqual(v, (double)MiniJson.Parse(text), "value " + text);
                StringAssert.DoesNotContain(",", text);
            }
        }

        [Test]
        public void SerializesCollections()
        {
            var d = new Dictionary<string, object> { { "z", 1 }, { "a", new List<object> { 1, "two", null, 3.5 } }, { "m", new Dictionary<string, object>() } };
            Assert.AreEqual("{\"z\":1,\"a\":[1,\"two\",null,3.5],\"m\":{}}", MiniJson.Serialize(d));
            Assert.AreEqual("[1,2,3]", MiniJson.Serialize(new[] { 1, 2, 3 })); Assert.AreEqual("[\"a\",\"b\"]", MiniJson.Serialize(new List<string> { "a", "b" })); Assert.AreEqual("[]", MiniJson.Serialize(new List<int>()));
            Assert.AreEqual("{\"2\":1.5,\"10\":2}", MiniJson.Serialize(new Dictionary<int, double> { { 2, 1.5 }, { 10, 2 } }), "non-string keys are written as text");
            Assert.AreEqual("[1,2.5,3,4,5]", MiniJson.Serialize(new object[] { (short)1, 2.5f, (byte)3, 4u, 5UL }));
        }

        [Test]
        public void PrettyPrintingUsesTwoSpaceIndents()
        {
            var d = new Dictionary<string, object> { { "a", 1 }, { "b", new List<object> { 1, 2 } }, { "c", new Dictionary<string, object>() }, { "d", new List<object>() } };
            Assert.AreEqual("{\n  \"a\": 1,\n  \"b\": [\n    1,\n    2\n  ],\n  \"c\": {},\n  \"d\": []\n}", MiniJson.Serialize(d, true));
            Assert.AreEqual(MiniJson.Serialize(d), MiniJson.Serialize(MiniJson.Parse(MiniJson.Serialize(d, true))), "pretty output parses back to the same tree");
        }

        [Test]
        public void UnsupportedTypesThrow() { Assert.Throws<ArgumentException>(() => MiniJson.Serialize(new object())); }

        [Test]
        public void ParseAndSerializeRoundTripATree()
        {
            string text = "{\"s\":\"line1\\nline2 \\\"q\\\" \\u0007\",\"n\":[1,-2.5,3e-7,1e25],\"o\":{\"t\":true,\"f\":false,\"z\":null}}";
            var tree = MiniJson.Parse(text);
            Assert.AreEqual(MiniJson.Serialize(tree), MiniJson.Serialize(MiniJson.Parse(MiniJson.Serialize(tree))));
            Assert.AreEqual("line1\nline2 \"q\" \u0007", ((Dictionary<string, object>)tree)["s"]);
        }

        [Test]
        public void ParsesLargeDocumentsQuickly()
        {
            var sb = new StringBuilder("[");
            for (int i = 0; i < 4000; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append("{\"id\":").Append(i).Append(",\"name\":\"item ").Append(i).Append("\",\"vals\":[1.5,2,-3e2],\"s\":\"a\\\"b\\u00e9\\n\",\"ok\":true,\"none\":null}");
            }
            sb.Append(']');
            string big = sb.ToString();
            Assert.Greater(big.Length, 200000);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var list = (List<object>)MiniJson.Parse(big);
            string again = MiniJson.Serialize(list);
            watch.Stop();
            Assert.AreEqual(4000, list.Count);
            Assert.AreEqual(3999.0, ((Dictionary<string, object>)list[3999])["id"]);
            Assert.AreEqual(4000, ((List<object>)MiniJson.Parse(again)).Count);
            Assert.Less(watch.ElapsedMilliseconds, 3000, "linear time parse + write of 200 KB");

            string huge = "\"" + new string('x', 300000) + "\"";
            Assert.AreEqual(300000, ((string)MiniJson.Parse(huge)).Length);
        }
    }
}
