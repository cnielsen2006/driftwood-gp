// Command-line front end of the Track Designer (used by tools/track.sh and by the Claude Code track-designer skill). Run through the batch wrapper:
//   bash tools/unity.sh run DriftwoodGP.Editor.TrackDesignerCli.Validate -trackFile my_track.json [-out report.json] [-nosim]
//   bash tools/unity.sh run DriftwoodGP.Editor.TrackDesignerCli.Export   -track coconut_cove -out coconut_cove.json
//   bash tools/unity.sh run DriftwoodGP.Editor.TrackDesignerCli.Stats    [-out stats.json] [-nosim]
// The text report is written to the Unity log between the marker lines  <<<TRACKDESIGNER-REPORT>>>  and  <<<END-TRACKDESIGNER-REPORT>>>  (tools/track.sh prints
// just that part); the JSON report goes to -out. Exit code: 0 ok, 1 the track has errors, 2 bad arguments / unexpected failure.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using DriftwoodGP.Data;
using DriftwoodGP.Designer;

namespace DriftwoodGP.Editor
{
    public static class TrackDesignerCli
    {
        public const string Begin = "<<<TRACKDESIGNER-REPORT>>>", End = "<<<END-TRACKDESIGNER-REPORT>>>";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }
        static bool Flag(string name) { return Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0; }

        static void Print(string text)
        {
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Debug.Log(Begin); Debug.Log(text.TrimEnd('\n')); Debug.Log(End);
        }

        static void Fail(string message) { Print("ERROR: " + message); EditorApplication.Exit(2); }

        static void WriteFile(string path, string text)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path)); if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }

        /// <summary>-trackFile path.json [-out report.json] [-nosim]: parse + validate (with the AI simulation unless -nosim). Exit 1 when there are errors.</summary>
        public static void Validate()
        {
            try
            {
                string file = Arg("-trackFile"), outPath = Arg("-out");
                if (file == null) { Fail("usage: Validate -trackFile <path.json> [-out <report.json>] [-nosim]"); return; }
                if (!File.Exists(file)) { Fail("file not found: " + file); return; }
                TrackDef def; var rep = TrackValidator.ValidateJson(File.ReadAllText(file, Encoding.UTF8), !Flag("-nosim"), out def);
                Print(rep.ToText());
                if (outPath != null) WriteFile(outPath, MiniJson.Serialize(rep.ToObject(), true));
                EditorApplication.Exit(rep.ok ? 0 : 1);
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>-track id -out path.json: write a built-in (or registered) track as format-1 JSON, the starting point for editing an existing track.</summary>
        public static void Export()
        {
            try
            {
                string id = Arg("-track"), outPath = Arg("-out");
                if (id == null || outPath == null) { Fail("usage: Export -track <id> -out <path.json>"); return; }
                if (!TrackRegistry.Has(id)) { Fail("unknown track id \"" + id + "\"; known: " + string.Join(", ", new List<string>(TrackRegistry.Ids).ToArray())); return; }
                var def = TrackRegistry.Get(id); var dropped = TrackJson.Dropped(def);
                WriteFile(outPath, TrackJson.ToJson(def, true));
                Print("exported " + id + " to " + outPath + (dropped.Count > 0 ? "\nnot representable in format 1 (dropped, the theme falls back to its defaults): " + string.Join(", ", dropped.ToArray()) : "\nnothing dropped"));
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message); }
        }

        /// <summary>[-out stats.json] [-nosim] [-ids a,b,c]: validator stats of every registered track (the calibration table).</summary>
        public static void Stats()
        {
            try
            {
                bool sim = !Flag("-nosim"); string only = Arg("-ids"); var ids = new List<string>();
                if (only != null) ids.AddRange(only.Split(',')); else foreach (var id in TrackRegistry.Ids) ids.Add(id);
                var sb = new StringBuilder(); var all = new List<object>(); int errors = 0;
                sb.AppendLine("id | length | minR | minRraw | slope% | width min-max | widthRate | selfGap | startBehind/Ahead | bank min/max | y min/max | AI lap s | respawns | err/warn");
                var details = new StringBuilder();
                foreach (var id in ids)
                {
                    if (!TrackRegistry.Has(id)) { sb.AppendLine(id + " | unknown"); continue; }
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    var r = TrackValidator.Validate(TrackRegistry.Get(id), sim); sw.Stop(); errors += r.ErrorCount;
                    Func<string, string> st = k => { float v; return r.stats.TryGetValue(k, out v) ? v.ToString("F1", Inv) : "-"; };
                    sb.AppendLine(id + " | " + r.length.ToString("F0", Inv) + " | " + r.minRadius.ToString("F1", Inv) + " | " + st("minRadiusRaw") + " | " + r.maxSlopePct.ToString("F1", Inv) + " | " + r.minWidth.ToString("F1", Inv) + "-" + r.maxWidth.ToString("F1", Inv)
                        + " | " + (r.stats.ContainsKey("maxWidthRate") ? r.stats["maxWidthRate"].ToString("F3", Inv) : "-") + " | " + (r.minSelfGap > 9000f ? "n/a" : r.minSelfGap.ToString("F1", Inv)) + " | " + r.startBehind.ToString("F0", Inv) + "/" + r.startAhead.ToString("F0", Inv)
                        + " | " + st("bankMin") + "/" + st("bankMax") + " | " + st("yMin") + "/" + st("yMax") + " | " + (r.simulated ? r.aiLapSeconds.ToString("F1", Inv) : "-") + " | " + (r.simulated ? r.aiRespawns.ToString(Inv) + " (" + r.aiFinished + "/8 fin)" : "-")
                        + " | " + r.ErrorCount + "/" + r.WarningCount + " (" + sw.ElapsedMilliseconds + " ms)");
                    details.AppendLine("-- " + id + ": crossings " + st("crossings") + " crossDy " + st("crossDy") + " wet " + st("wetSamples") + " minSdf " + st("minSdf") + " maxStep " + st("maxStep") + " minRowGap " + st("minRowGap") + " netTurns " + st("netTurns") + " badRespawns " + st("badRespawns") + " minRadiusAt " + st("minRadiusAt"));
                    foreach (var i in r.issues) details.AppendLine("   " + i.severity + " [" + i.code + "] " + (i.s >= 0f ? "s=" + i.s.ToString("F0", Inv) + " " : "") + i.message);
                    all.Add(r.ToObject());
                }
                string outPath = Arg("-out"); if (outPath != null) WriteFile(outPath, MiniJson.Serialize(all, true));
                Print(sb.ToString() + "\n" + details);
                EditorApplication.Exit(errors == 0 ? 0 : 1);
            }
            catch (Exception e) { Fail(e.GetType().Name + ": " + e.Message + "\n" + e.StackTrace); }
        }
    }
}
