// Save profile: JSON in Application.persistentDataPath/driftwood-gp-save-v1.json (port of the web save, src/core/save.js).
// Milestone 1 ships the slice the game needs: settings, coins, selected kart / driver, owned items, upgrade levels. The full schema (cups,
// records, ghosts, stats) is added by the meta milestone; unknown / missing fields always fall back to defaults and Load never throws.
//
//   Save.Instance.settings            live settings (volumes, quality, controls, tilt)       Save.Instance.Persist()
//   Save.Instance.coins / AddCoins    Save.Instance.selectedKart / selectedDriver
//   Save.Instance.UpgradesFor(kartId) -> KartUpgrades
// Every change emits Events.Bus "save" {name}.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    [Serializable]
    public sealed class SaveSettings
    {
        public float master = 0.8f, music = 0.6f, sfx = 0.9f;
        public bool shadows = true; public float resScale = 1f;
        public string quality = "auto", autoLevel = "high";
        // controls
        public string controlScheme = "auto";          // auto | tilt | touch | gamepad
        public float tiltSensitivity = 28f;             // device roll (degrees) for full lock
        public bool tiltInvert = false;
    }

    [Serializable]
    public sealed class UpgradeEntry { public string kart; public int speed, accel, handling; }

    [Serializable]
    public sealed class SaveData
    {
        public int v = 1; public int coins;
        public string selectedKart = "dune_hopper", selectedDriver = "pepper";
        public List<string> ownedKarts = new List<string>(), ownedDrivers = new List<string>();
        public List<UpgradeEntry> upgrades = new List<UpgradeEntry>();
        public SaveSettings settings = new SaveSettings();
    }

    public sealed class Save
    {
        public const string FileName = "driftwood-gp-save-v1.json";
        static Save instance;
        /// <summary>Lazily loaded singleton. Tests can replace it with Save.UseInMemory().</summary>
        public static Save Instance { get { return instance ?? (instance = Load()); } }
        public static Save UseInMemory() { instance = new Save { persistent = false, data = Sanitize(new SaveData()) }; return instance; }

        public SaveData data = new SaveData(); bool persistent = true;
        public SaveSettings settings { get { return data.settings; } }
        public int coins { get { return data.coins; } }
        public string selectedKart { get { return data.selectedKart; } }
        public string selectedDriver { get { return data.selectedDriver; } }

        static string PathFile { get { return System.IO.Path.Combine(Application.persistentDataPath, FileName); } }

        static SaveData Sanitize(SaveData d)
        {
            if (d == null) d = new SaveData();
            if (d.settings == null) d.settings = new SaveSettings();
            var s = d.settings;
            s.master = Mathf.Clamp01(s.master); s.music = Mathf.Clamp01(s.music); s.sfx = Mathf.Clamp01(s.sfx); s.resScale = Mathf.Clamp(s.resScale, 0.5f, 1f);
            s.tiltSensitivity = Mathf.Clamp(s.tiltSensitivity, 10f, 60f);
            if (Array.IndexOf(Quality.Levels, s.autoLevel) < 0) s.autoLevel = "high";
            if (s.quality != "auto" && Array.IndexOf(Quality.Levels, s.quality) < 0) s.quality = "auto";
            if (s.controlScheme != "auto" && s.controlScheme != "tilt" && s.controlScheme != "touch" && s.controlScheme != "gamepad") s.controlScheme = "auto";
            d.coins = Mathf.Clamp(d.coins, 0, 1000000000);
            foreach (var k in Karts.All) if (k.price == 0 && !d.ownedKarts.Contains(k.id)) d.ownedKarts.Add(k.id);
            foreach (var k in Drivers.All) if (k.price == 0 && !d.ownedDrivers.Contains(k.id)) d.ownedDrivers.Add(k.id);
            if (!d.ownedKarts.Contains(d.selectedKart)) d.selectedKart = "dune_hopper";
            if (!d.ownedDrivers.Contains(d.selectedDriver)) d.selectedDriver = "pepper";
            if (d.upgrades == null) d.upgrades = new List<UpgradeEntry>();
            return d;
        }

        static Save Load()
        {
            var s = new Save();
            try { if (File.Exists(PathFile)) s.data = JsonUtility.FromJson<SaveData>(File.ReadAllText(PathFile)); }
            catch (Exception e) { Debug.LogWarning("save load failed, using defaults: " + e.Message); }
            s.data = Sanitize(s.data);
            return s;
        }

        public void Persist()
        {
            if (!persistent) return;
            try { File.WriteAllText(PathFile, JsonUtility.ToJson(data, true)); }
            catch (Exception e) { Debug.LogWarning("save write failed: " + e.Message); }
        }

        void Changed(string what) { Events.Bus.Emit("save", new EvData { name = what }); }

        public void SetSetting(Action<SaveSettings> change) { change(data.settings); data.settings = Sanitize(data).settings; Persist(); Changed("settings"); }
        public void AddCoins(int n) { data.coins = Mathf.Max(0, data.coins + n); Persist(); Changed("coins"); }
        public bool OwnsKart(string id) { return data.ownedKarts.Contains(id); }
        public KartUpgrades UpgradesFor(string kartId)
        {
            foreach (var u in data.upgrades) if (u.kart == kartId) return new KartUpgrades { speed = u.speed, accel = u.accel, handling = u.handling };
            return default(KartUpgrades);
        }
        public void Reset() { data = Sanitize(new SaveData()); Persist(); Changed("reset"); }
    }
}
