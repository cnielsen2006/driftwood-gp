// EditMode level tests: every tune (16 bars), sfx, loop and the engine at several rpm/load points is rendered offline through the web-style
// bus chain and checked for silence / clipping / NaN, and compared with the headless-Chrome render of the web synth (web_levels.json,
// produced by tools/audio_ref.mjs). The full level table is written to the test log and to unity/TestResults/audio_levels.txt.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace DriftwoodGP.Audio.Tests
{
    public class LevelTests
    {
        [Serializable] public class RefItem { public string key, group; public float audible, peak, rmsDb, coldPeak, coldRmsDb; public float[] bands; }
        [Serializable] public class RefFile { public int sampleRate; public RefItem[] items; }

        const int SR = 44100;

        static RefFile LoadRef()
        {
            string path = Path.Combine(Application.dataPath, "Audio/Tests/Reference/web_levels.json");
            return JsonUtility.FromJson<RefFile>(File.ReadAllText(path));
        }

        static float Db(float a, float b) => 20f * Mathf.Log10((a + 1e-9f) / (b + 1e-9f));

        [Test]
        public void EveryTuneSfxLoopAndEngineRendersCleanAndNearTheWebLevels()
        {
            RefFile web = LoadRef();
            var byKey = new Dictionary<string, RefItem>();
            foreach (RefItem r in web.items) byKey[r.key] = r;

            var table = new StringBuilder();
            table.AppendLine("level table (C# render vs web OfflineAudioContext render, " + SR + " Hz, default volumes master 0.8 / music 0.6 / sfx 0.9)");
            table.AppendLine("item                        aud web/C#(s)    peak web/C#  (web cold-start)    rms dBFS web/C#   dRms");
            var failures = new List<string>();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int count = 0;
            float[] musicPk = { 9, 0 }, musicRms = { 99, -99 };

            foreach (BenchItem it in AudioBench.Items())
            {
                Stereo s = it.Render(SR);
                Level lv = AudioBench.MeasureItem(it, s);
                RefItem w = byKey[it.Key];
                count++;
                table.AppendLine(it.Key.PadRight(26) + (w.audible.ToString("F2") + " /" + lv.AudibleSeconds.ToString("F2")).PadLeft(14) + "   "
                    + (w.peak.ToString("F3") + " /" + lv.Peak.ToString("F3")).PadLeft(14) + "   (" + (w.coldPeak > 0 ? w.coldPeak.ToString("F2") : "  - ") + ")        "
                    + (w.rmsDb.ToString("F1") + " /" + lv.RmsDb.ToString("F1")).PadLeft(14) + "   " + (lv.RmsDb - w.rmsDb).ToString("+0.0;-0.0").PadLeft(5));

                string at = it.Key + ": ";
                if (!OfflineRender.AllFinite(s)) failures.Add(at + "NaN/Infinity");
                if (!(lv.Peak < 1.0f)) failures.Add(at + "clips (peak " + lv.Peak + ")");
                if (!(lv.Peak > 0.05f)) failures.Add(at + "silent (peak " + lv.Peak + ")");
                if (!(lv.RmsDb > -45f)) failures.Add(at + "rms too low (" + lv.RmsDb + " dBFS)");

                float dRms = lv.RmsDb - w.rmsDb, dPk = Db(lv.Peak, w.peak);
                switch (it.Group)
                {
                    case "music":
                        // task reference: music peaks 0.46-0.82 and RMS about -19 dBFS
                        if (lv.Peak < 0.40f || lv.Peak > 0.90f) failures.Add(at + "music peak " + lv.Peak.ToString("F3") + " outside 0.40-0.90");
                        if (lv.RmsDb < -22f || lv.RmsDb > -16f) failures.Add(at + "music rms " + lv.RmsDb.ToString("F1") + " outside -22..-16 dBFS");
                        if (Mathf.Abs(dRms) > 1.0f) failures.Add(at + "rms differs from web by " + dRms.ToString("F1") + " dB");
                        if (Mathf.Abs(dPk) > 2.5f) failures.Add(at + "peak differs from web by " + dPk.ToString("F1") + " dB");
                        if (lv.AudibleSeconds < it.WinTo - 0.8f) failures.Add(at + "music ends early (" + lv.AudibleSeconds + " s)");
                        musicPk[0] = Mathf.Min(musicPk[0], lv.Peak); musicPk[1] = Mathf.Max(musicPk[1], lv.Peak);
                        musicRms[0] = Mathf.Min(musicRms[0], lv.RmsDb); musicRms[1] = Mathf.Max(musicRms[1], lv.RmsDb);
                        break;
                    case "sfx":
                        // live level (compressor warm); the web audiotest's 0.15-0.72 figures include Chrome's cold-start attenuation
                        if (lv.Peak < 0.15f || lv.Peak > 0.97f) failures.Add(at + "sfx peak " + lv.Peak.ToString("F3") + " outside 0.15-0.97");
                        if (Mathf.Abs(dRms) > 2.5f) failures.Add(at + "rms differs from web by " + dRms.ToString("F1") + " dB");
                        if (Mathf.Abs(dPk) > 3.5f) failures.Add(at + "peak differs from web by " + dPk.ToString("F1") + " dB");
                        if (Mathf.Abs((float)lv.AudibleSeconds - w.audible) > 0.2f) failures.Add(at + "duration " + lv.AudibleSeconds + " vs web " + w.audible);
                        break;
                    case "engine":
                        if (lv.Peak < 0.10f || lv.Peak > 0.40f) failures.Add(at + "engine peak " + lv.Peak.ToString("F3") + " outside 0.10-0.40");
                        if (Mathf.Abs(dRms) > 1.0f) failures.Add(at + "rms differs from web by " + dRms.ToString("F1") + " dB");
                        break;
                    case "loop":
                        if (lv.Peak < 0.10f || lv.Peak > 0.40f) failures.Add(at + "loop peak " + lv.Peak.ToString("F3") + " outside 0.10-0.40");
                        if (Mathf.Abs(dRms) > 1.2f) failures.Add(at + "rms differs from web by " + dRms.ToString("F1") + " dB");
                        break;
                }
            }
            table.AppendLine("music peak range " + musicPk[0].ToString("F3") + "-" + musicPk[1].ToString("F3") + ", rms range " + musicRms[0].ToString("F1") + " .. " + musicRms[1].ToString("F1") + " dBFS");
            table.AppendLine(count + " items rendered in " + sw.Elapsed.TotalSeconds.ToString("F1") + " s");
            string text = table.ToString();
            Debug.Log(text);
            try
            {
                string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "TestResults"));
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "audio_levels.txt"), text);
            }
            catch (Exception) { /* the log already has it */ }
            Assert.AreEqual(8 + 39 + 11 + 4, count);
            Assert.IsEmpty(failures, string.Join("\n", failures));
        }

        [Test]
        public void LevelsDoNotDependOnTheOutputSampleRate()
        {
            Tune menu = TuneData.All[0], volcano = TuneData.All[3];
            Level a = OfflineRender.Measure(OfflineRender.Tune(volcano, 44100, 6));
            foreach (int sr in new[] { 22050, 48000 })
            {
                Level b = OfflineRender.Measure(OfflineRender.Tune(volcano, sr, 6));
                Assert.AreEqual(a.RmsDb, b.RmsDb, 1.0f, "volcano rms at " + sr);
                Assert.AreEqual(a.Peak, b.Peak, 0.15f, "volcano peak at " + sr);
                Level c = OfflineRender.Measure(OfflineRender.Sfx("explosion", sr)), d = OfflineRender.Measure(OfflineRender.Sfx("explosion", 44100));
                Assert.AreEqual(d.RmsDb, c.RmsDb, 1.5f, "explosion rms at " + sr);
                Level e = OfflineRender.Measure(OfflineRender.EngineConst(sr, 0.5f, 0.5f)), f = OfflineRender.Measure(OfflineRender.EngineConst(44100, 0.5f, 0.5f));
                Assert.AreEqual(f.RmsDb, e.RmsDb, 1.0f, "engine rms at " + sr);
            }
            Assert.IsNotNull(menu);
        }

        [Test]
        public void TheRealTimeMixerMatchesTheOfflineChain()
        {
            // render the menu tune through the real-time AudioEngine (what OnAudioFilterRead runs) and compare with the offline render
            var engine = new AudioEngine(SR, ownMasterChain: true);
            engine.SetVolumes(0.8f, 0.6f, 0.9f);
            engine.PlayMusic(TuneData.All[0]);
            int n = 12 * SR;
            var L = new float[n]; var R = new float[n];
            for (int p = 0; p < n; p += 1024) engine.Render(L, R, p, Math.Min(1024, n - p));
            var live = new Stereo(n, SR) { L = L, R = R };
            Level lv = OfflineRender.Measure(live, 2 * SR, n);   // skip the 0.8 s crossfade-in
            Level off = OfflineRender.Measure(OfflineRender.Tune(TuneData.All[0], SR, 8), 2 * SR, 12 * SR);
            Assert.AreEqual(off.RmsDb, lv.RmsDb, 0.7f, "real-time vs offline rms");
            Assert.Less(lv.Peak, 1.0f);
            Assert.IsTrue(OfflineRender.AllFinite(live));
        }
    }
}
