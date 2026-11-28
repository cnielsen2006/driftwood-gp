using NUnit.Framework;
using DriftwoodGP.Data;
using DriftwoodGP.Menus;

namespace DriftwoodGP.Tests
{
    /// <summary>The "Unlock everything" setting: every kart, driver and cup is open while it is on, the real progress is never touched, and it survives a reload.</summary>
    public class UnlockAllTests
    {
        [Test]
        public void EverythingOpensWithoutChangingTheRealProgress()
        {
            var s = Save.UseInMemory(); s.AddCoins(1000, "test");
            KartDef locked = null; foreach (var k in Karts.All) if (k.price > 0) { locked = k; break; }
            DriverDef lockedDriver = null; foreach (var d in Drivers.All) if (d.price > 0) { lockedDriver = d; break; }
            Assert.IsNotNull(locked); Assert.IsNotNull(lockedDriver);
            Assert.IsFalse(s.OwnsKart(locked.id)); Assert.IsFalse(s.OwnsDriver(lockedDriver.id)); Assert.IsFalse(s.CupUnlocked("tempest"));
            Assert.IsFalse(s.Select("kart", locked.id), "cannot select an unowned kart normally");
            int owned = s.state.ownedKarts.Count, ownedD = s.state.ownedDrivers.Count, cups = s.state.unlockedCups.Count;

            s.SetUnlockAll(true);
            foreach (var k in Karts.All) Assert.IsTrue(s.OwnsKart(k.id), k.id);
            foreach (var d in Drivers.All) Assert.IsTrue(s.OwnsDriver(d.id), d.id);
            foreach (var c in Cups.All) Assert.IsTrue(s.CupUnlocked(c.id), c.id);
            Assert.IsTrue(s.Select("kart", locked.id)); Assert.IsTrue(s.Select("driver", lockedDriver.id));
            Assert.IsFalse(s.OwnsKart("not_a_kart"), "unknown ids stay unknown");
            Assert.AreEqual(1000, s.coins, "no coins spent"); Assert.AreEqual(owned, s.state.ownedKarts.Count); Assert.AreEqual(ownedD, s.state.ownedDrivers.Count); Assert.AreEqual(cups, s.state.unlockedCups.Count);
            Assert.IsFalse(Meta.Current != null && Meta.Current.TrackInfo("cinder_peak").locked);

            s.SetUnlockAll(false);
            Assert.IsFalse(s.OwnsKart(locked.id)); Assert.IsFalse(s.OwnsDriver(lockedDriver.id)); Assert.IsFalse(s.CupUnlocked("tempest"));
            Assert.AreEqual(Karts.All[0].id, s.selectedKart, "a kart that was only available through the option is put back"); Assert.AreEqual(Drivers.All[0].id, s.selectedDriver);
            Save.UseInMemory();
        }

        [Test]
        public void TheSettingSurvivesAReloadAndKeepsTheSelection()
        {
            var s = Save.UseInMemory(); s.SetUnlockAll(true);
            KartDef locked = null; foreach (var k in Karts.All) if (k.price > 0) { locked = k; break; }
            Assert.IsTrue(s.Select("kart", locked.id));
            var back = SaveCodec.Sanitize(MiniJson.Parse(SaveCodec.ToJson(s.state, false)));
            Assert.IsTrue(back.settings.unlockAll); Assert.AreEqual(locked.id, back.selectedKart, "the unlocked selection is kept on reload");
            var off = SaveCodec.Sanitize(MiniJson.Parse("{\"selected\":{\"kart\":\"" + locked.id + "\"},\"settings\":{}}"));
            Assert.IsFalse(off.settings.unlockAll); Assert.AreEqual(Karts.All[0].id, off.selectedKart, "without the option an unowned selection is dropped as before");
            s.Reset(); Assert.IsFalse(s.UnlockAll, "a save reset turns it off");
            Save.UseInMemory();
        }
    }
}
