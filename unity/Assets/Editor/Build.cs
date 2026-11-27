// Player builds (batch mode):
//   bash tools/unity.sh run DriftwoodGP.Editor.Build.Windows      -> unity/Builds/Windows/DriftwoodGP.exe
//   bash tools/unity.sh run DriftwoodGP.Editor.Build.Android      -> unity/Builds/Android/DriftwoodGP.apk   (IL2CPP, ARM64)
// Add -development to the command line for a Development build (profiler counters: batches / triangles in the screenshot stats; script debugging).
// Both run ProjectSetup first (idempotent), exit code 1 on failure.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace DriftwoodGP.Editor
{
    public static class Build
    {
        public const string WindowsExe = "Builds/Windows/DriftwoodGP.exe", AndroidApk = "Builds/Android/DriftwoodGP.apk";

        static bool Dev { get { return Array.IndexOf(Environment.GetCommandLineArgs(), "-development") >= 0; } }

        public static void Windows() { Run(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, WindowsExe); }
        public static void Android() { Run(BuildTarget.Android, BuildTargetGroup.Android, AndroidApk); }

        static void Run(BuildTarget target, BuildTargetGroup group, string path)
        {
            try
            {
                ProjectSetup.Run();
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var opts = new BuildPlayerOptions { scenes = new[] { ProjectSetup.ScenePath }, locationPathName = path, target = target, targetGroup = group, options = Dev ? BuildOptions.Development : BuildOptions.None };
                Debug.Log("[Build] " + target + " -> " + path + (Dev ? " (development)" : ""));
                var report = BuildPipeline.BuildPlayer(opts);
                var sum = report.summary;
                Debug.Log("[Build] result=" + sum.result + " size=" + (sum.totalSize / 1024 / 1024) + " MB time=" + sum.totalTime + " errors=" + sum.totalErrors + " warnings=" + sum.totalWarnings);
                if (sum.result != BuildResult.Succeeded) { EditorApplication.Exit(1); return; }
                if (File.Exists(path)) Debug.Log("[Build] output " + path + " " + new FileInfo(path).Length / 1024 / 1024 + " MB");
            }
            catch (Exception e)
            {
                Debug.LogError("[Build] failed: " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
