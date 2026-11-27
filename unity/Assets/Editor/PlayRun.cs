// Editor play-mode runs for screenshots / stats (real GPU, batch mode without -nographics):
//   bash tools/unity.sh raw -batchmode -executeMethod DriftwoodGP.Editor.PlayRun.Run -autostart -track coconut_cove -autopilot -seconds 20 -shots unity/Shots/run1 -quitAfter -screen-width 1280 -screen-height 720
// (tools/shots.sh wraps this.) The command-line options are those of LaunchOptions; the editor exits when the scenario ends.
// -resolution WxH sets the Game view size used for the captures (default 1280x720).
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DriftwoodGP.Editor
{
    [InitializeOnLoad]
    public static class PlayRun
    {
        const string Flag = "DriftwoodGP.PlayRun.Active";

        static PlayRun()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (!SessionState.GetBool(Flag, false)) return;
                if (s == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.SetBool(Flag, false);
                    Debug.Log("[PlayRun] play mode ended, exiting");
                    EditorApplication.Exit(0);
                }
            };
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
            SessionState.SetBool(Flag, true);
            EditorApplication.EnterPlaymode();
        }
    }
}
