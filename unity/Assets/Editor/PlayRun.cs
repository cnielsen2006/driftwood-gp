// Editor play-mode runs for screenshots / stats (real GPU, batch mode without -nographics):
//   bash tools/unity.sh raw -batchmode -executeMethod DriftwoodGP.Editor.PlayRun.Run -autostart -track coconut_cove -autopilot -seconds 20 -shots unity/Shots/run1 -quitAfter -screen-width 1280 -screen-height 720
// (tools/shots.sh wraps this.) The command-line options are those of LaunchOptions; the editor exits when the scenario ends.
// -resolution WxH sets the Game view size used for the captures (default 1280x720).
// FAILS (exit code 1, "[PlayRun] FAILED") when any Error / Exception / Assert is logged between entering play mode and leaving it, so a console full of
// red cannot go unnoticed (a screenshot run used to "pass" with a Development Console of mesh errors).
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DriftwoodGP.Editor
{
    [InitializeOnLoad]
    public static class PlayRun
    {
        const string Flag = "DriftwoodGP.PlayRun.Active", ErrCount = "DriftwoodGP.PlayRun.Errors", ErrFirst = "DriftwoodGP.PlayRun.FirstError";

        static PlayRun()
        {
            Application.logMessageReceived += OnLog;
            EditorApplication.playModeStateChanged += s =>
            {
                if (!SessionState.GetBool(Flag, false)) return;
                if (s == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.SetBool(Flag, false);
                    int errors = SessionState.GetInt(ErrCount, 0);
                    if (errors > 0) { Debug.Log("[PlayRun] FAILED: " + errors + " error / exception log(s) during the run, first: " + SessionState.GetString(ErrFirst, "")); EditorApplication.Exit(1); return; }
                    Debug.Log("[PlayRun] play mode ended, exiting (0 errors)");
                    EditorApplication.Exit(0);
                }
            };
        }

        static void OnLog(string msg, string stack, LogType type)
        {
            if (!SessionState.GetBool(Flag, false)) return;
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (stack != null && stack.Contains("UnityEditor.Search.")) return;     // the Search indexer throws once on batch-mode start-up (editor-internal, not our code)
            int n = SessionState.GetInt(ErrCount, 0) + 1; SessionState.SetInt(ErrCount, n);
            if (n == 1) SessionState.SetString(ErrFirst, type + ": " + (msg.Length > 300 ? msg.Substring(0, 300) : msg));
        }

        public static void Run()
        {
            if (!System.IO.File.Exists(ProjectSetup.ScenePath)) ProjectSetup.Run();
            EditorSceneManager.OpenScene(ProjectSetup.ScenePath);
            int w = 1280, h = 720;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == "-resolution") { var p = args[i + 1].Split('x'); int.TryParse(p[0], out w); int.TryParse(p[1], out h); }
            try { PlayModeWindow.SetCustomRenderingResolution((uint)w, (uint)h, "Driftwood " + w + "x" + h); } catch (Exception e) { Debug.LogWarning("[PlayRun] resolution: " + e.Message); }
            SessionState.SetInt(ErrCount, 0); SessionState.SetString(ErrFirst, "");
            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
        }
    }
}
