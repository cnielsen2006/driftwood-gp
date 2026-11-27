// Driftwood GP audio - the benchmark item list shared by the EditMode level tests, the WAV exporter and the web comparison
// (same items and windows as tools/audio_ref.mjs): every tune, every sfx, the engine at fixed points and a sweep, every loop.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace DriftwoodGP.Audio
{
    public sealed class BenchItem
    {
        public string Key, Group, Name;
        /// <summary>measurement window in seconds (to &lt; 0 = whole render)</summary>
        public double WinFrom, WinTo = -1;
        /// <summary>seconds to keep when exporting (to keep tune WAVs short)</summary>
        public double ExportSeconds = -1;
        public Func<int, Stereo> Render;
    }

    public static class AudioBench
    {
        public static List<BenchItem> Items()
        {
            var list = new List<BenchItem>();
            foreach (var tune in TuneData.All)
            {
                var t = tune;
                list.Add(new BenchItem { Key = "music_" + t.Id, Group = "music", Name = t.Id, WinFrom = 0, WinTo = 20, ExportSeconds = 20, Render = sr => OfflineRender.Tune(t, sr) });
            }
            foreach (string sfxName in GameAudioNames.SfxNames)
            {
                string n = sfxName;
                list.Add(new BenchItem { Key = "sfx_" + n, Group = "sfx", Name = n, Render = sr => OfflineRender.Sfx(n, sr) });
            }
            foreach (float rpm in new[] { 0f, 0.25f, 0.5f, 0.75f, 1f })
                foreach (float load in new[] { 0.2f, 1f })
                {
                    float r = rpm, l = load;
                    list.Add(new BenchItem
                    {
                        Key = "engine_r" + Fmt(r) + "_l" + Fmt(l), Group = "engine", Name = "rpm " + Fmt(r) + " load " + Fmt(l),
                        WinFrom = 0.6, WinTo = 1.6, Render = sr => OfflineRender.EngineConst(sr, r, l)
                    });
                }
            list.Add(new BenchItem { Key = "engine_sweep", Group = "engine", Name = "sweep", Render = sr => OfflineRender.EngineSweep(sr) });
            for (int k = 0; k < 4; k++)
            {
                var kind = (LoopKind)k;
                string n = GameAudioNames.LoopNames[k];
                list.Add(new BenchItem { Key = "loop_" + n, Group = "loop", Name = n, WinFrom = 0.6, WinTo = 1.8, Render = sr => OfflineRender.Loop(sr, kind) });
            }
            return list;
        }

        static string Fmt(float x) => x.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        public static Level MeasureItem(BenchItem it, Stereo s)
        {
            int from = (int)(it.WinFrom * s.Rate);
            int to = it.WinTo < 0 ? s.Length : Math.Min(s.Length, (int)(it.WinTo * s.Rate));
            var lv = OfflineRender.Measure(s, from, to);
            lv.AudibleSeconds = OfflineRender.Measure(s).AudibleSeconds;
            return lv;
        }

        /// <summary>32-bit float stereo WAV</summary>
        public static void WriteWav(string path, Stereo s, double maxSeconds = -1)
        {
            int n = s.Length;
            if (maxSeconds > 0) n = Math.Min(n, (int)(maxSeconds * s.Rate));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (var f = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (var w = new BinaryWriter(f))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 8); w.Write(Encoding.ASCII.GetBytes("WAVE"));
                w.Write(Encoding.ASCII.GetBytes("fmt ")); w.Write(16); w.Write((short)3); w.Write((short)2); w.Write(s.Rate); w.Write(s.Rate * 8); w.Write((short)8); w.Write((short)32);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 8);
                for (int i = 0; i < n; i++) { w.Write(s.L[i]); w.Write(s.R[i]); }
            }
        }
    }

    /// <summary>the id lists of the public contract (identical to src/core/audio.js)</summary>
    public static class GameAudioNames
    {
        public static readonly string[] MusicIds = { "menu", "race_beach", "race_jungle", "race_volcano", "race_night", "race_ice", "race_reef", "results" };
        public static readonly string[] SfxNames =
        {
            "ui_move", "ui_select", "ui_back", "ui_buy", "ui_error",
            "count_beep", "count_go", "lap", "final_lap", "finish", "position_up", "position_down",
            "coin", "item_box", "item_roll", "item_ready",
            "boost", "mini_turbo", "boost_pad", "jump", "land",
            "bump", "wall_hit", "spinout", "splash",
            "fire_shot", "explosion", "zap", "shield_up", "shield_pop", "drop_trap", "squish", "horn", "whoosh", "bird", "wave", "ink", "ghost", "magnet",
        };
        public static readonly string[] LoopNames = { "skid", "offroad", "boost_flame", "wind" };
    }
}
