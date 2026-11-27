// Driftwood GP audio - editor utility that renders every sound offline and writes listenable WAV files:
//   bash tools/unity.sh run DriftwoodGP.Audio.Editor.AudioExport.Run [-sr 44100] [-audioOut <dir>]
// Output (default unity/Shots/audio/): music_<tune>.wav (first 20 s), sfx_<name>.wav, loop_<name>.wav, engine_sweep.wav and the engine at fixed
// rpm/load points, plus levels.txt. Everything goes through the same web-style bus chain (volumes 0.8/0.6/0.9, reverb send, comp + limiter),
// i.e. exactly what the web version's audiotest bench renders. tools/audio_compare.mjs compares these files with the headless-Chrome render.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace DriftwoodGP.Audio.Editor
{
    public static class AudioExport
    {
        static string Arg(string name, string def)
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return def;
        }

        public static void Run()
        {
            int code = 0;
            try
            {
                int sr = int.Parse(Arg("-sr", "44100"));
                string outDir = Arg("-audioOut", Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Shots", "audio")));
                Directory.CreateDirectory(outDir);
                var table = new StringBuilder();
                table.AppendLine("item                        audible(s)   peak    rms dBFS");
                var sw = Stopwatch.StartNew();
                int n = 0;
                foreach (BenchItem it in AudioBench.Items())
                {
                    Stereo s = it.Render(sr);
                    if (!OfflineRender.AllFinite(s)) throw new Exception(it.Key + ": NaN/Infinity in render");
                    Level lv = AudioBench.MeasureItem(it, s);
                    AudioBench.WriteWav(Path.Combine(outDir, it.Key + ".wav"), s, it.ExportSeconds);
                    table.AppendLine(it.Key.PadRight(26) + lv.AudibleSeconds.ToString("F2").PadLeft(8) + lv.Peak.ToString("F3").PadLeft(9) + lv.RmsDb.ToString("F1").PadLeft(10));
                    n++;
                }
                File.WriteAllText(Path.Combine(outDir, "levels.txt"), table.ToString());
                UnityEngine.Debug.Log("[AudioExport] wrote " + n + " WAV files to " + outDir + " in " + sw.Elapsed.TotalSeconds.ToString("F1") + " s\n" + table);
            }
            catch (Exception e)
            {
                UnityEngine.Debug.LogError("[AudioExport] failed: " + e);
                code = 1;
            }
            if (Application.isBatchMode && code != 0) EditorApplication.Exit(code);
        }
    }
}
