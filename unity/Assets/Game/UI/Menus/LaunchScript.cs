// LaunchScript: scripted menu / flow runs for screenshots and smoke tests, driven by the -script launch option (steps separated by ';', arguments by ':').
//   bash tools/shots.sh -script "screen:mode;wait:0.8;shot:mode;key:down;key:accept;wait:1;shot:next" -shots unity/Shots/x -quitAfter
// Steps:
//   wait:<s>               real seconds (frames keep rendering)           shot:<name>   PNG into the -shots directory (+ a [SHOT] log line)
//   screen:<name>          show a menu screen with believable state (title mode tracks tt select garage settings cups tier cupIntro cupStandings cupPodium designer; designerDemo = the Track Designer with a fake key, a canned chat and the sample track as its draft; designerConnect = its connect panel with a pretend signed-in Claude Code; both and plain designer use scratch key / choice files and never start Claude Code)
//   key:<action>           menu navigation press: up down left right accept back tabL tabR tab x y start
//   click:<key>            activate the control with that data key (play, garage, cup-sandcastle, diff-normal, go, start, continue, buy, up-speed ...)
//   focus:<key>            move focus there                                 settab: (none)    unlock | reset | coins:<n> | own  (save helpers)
//   quick | tt | cup:<cupId>[:<tier>]   start a race through the Meta flow (cup = start + intro, then click:start)      trackpick:<id>  laps:<n>  (draft)
//   tier:<novice|amateur|pro>   set the driver level         diff:<tier or easy|normal|hard>   override it for the next quick race
//   auto                   autopilot on     skip   skip the countdown    sim:<s>  simulate s seconds    results  simulate until the results are up
//   pause | resume | endrace:<screen>        tilt:<deg>   fake device roll (debug tilt)
//   notch:<l>,<t>,<r>,<b>  change the simulated safe area                 log:<text>     fullscreen   toggle fullscreen <-> window (what Alt+Enter does) and log the result
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class LaunchScript
    {
        public static IEnumerator Run(MonoBehaviour host, Game game, Camera cam, string dir)
        {
            var o = LaunchOptions.Current; var sys = MenuSystem.Instance; var nav = sys.nav; var meta = sys.meta;
            if (dir != null) { try { Directory.CreateDirectory(dir); } catch (Exception e) { Debug.LogError("shots dir: " + e.Message); dir = null; } }
            foreach (var raw in o.script.Split(';'))
            {
                string step = raw.Trim(); if (step.Length == 0) continue;
                int c = step.IndexOf(':'); string cmd = c < 0 ? step : step.Substring(0, c), arg = c < 0 ? "" : step.Substring(c + 1);
                float f; float.TryParse(arg, NumberStyles.Float, CultureInfo.InvariantCulture, out f);
                switch (cmd)
                {
                    case "wait": { float end = Time.realtimeSinceStartup + f; while (Time.realtimeSinceStartup < end) yield return null; yield return null; break; }
                    case "shot":
                        yield return new WaitForEndOfFrame();
                        if (dir != null)
                        {
                            var tex = ScreenCapture.CaptureScreenshotAsTexture(); string path = Path.Combine(dir, (arg.Length > 0 ? arg : "shot") + ".png");
                            try { File.WriteAllBytes(path, tex.EncodeToPNG()); Debug.Log("[SHOT] saved " + path + " " + tex.width + "x" + tex.height + " screen=" + game.screen); } catch (Exception e) { Debug.LogError("could not write " + path + ": " + e.Message); }
                            UnityEngine.Object.Destroy(tex);
                        }
                        break;
                    case "screen": MenuDebug.ShowScreen(game, arg); yield return null; break;
                    case "key": nav.Press(arg); yield return null; yield return null; break;
                    case "click": { var e = nav.ByKey(arg); if (e == null) Debug.LogWarning("[script] no control with key " + arg + " on screen " + game.screen); else { var ni = e.userData as NavInfo; if (ni != null) ni.Fire(); } yield return null; break; }
                    case "focus": { var e = nav.ByKey(arg); if (e != null) nav.Focus(e, true); yield return null; break; }
                    case "unlock": Save.Instance.state.unlockedCups.Clear(); foreach (var cp in Cups.All) Save.Instance.state.unlockedCups.Add(cp.id); Save.Instance.Persist(); break;
                    case "reset": Save.Instance.Reset(); break;
                    case "coins": { int n; int.TryParse(arg, out n); Save.Instance.state.coins = n; Save.Instance.Persist(); Events.Bus.Emit("coins", new EvData { n = 0, total = n, name = "debug" }); break; }
                    case "own": foreach (var k in Karts.All) if (!Save.Instance.state.ownedKarts.Contains(k.id)) Save.Instance.state.ownedKarts.Add(k.id); foreach (var d in Drivers.All) if (!Save.Instance.state.ownedDrivers.Contains(d.id)) Save.Instance.state.ownedDrivers.Add(d.id); Save.Instance.Persist(); break;
                    case "trackpick": meta.draft.track = arg; break;
                    case "laps": meta.draft.laps = Mathf.RoundToInt(f); break;
                    case "diff": meta.draft.difficulty = arg.Length > 0 ? arg : null; break;
                    case "tier": Save.Instance.SetTier(arg); break;
                    case "quick": meta.draft.mode = "quick"; meta.StartQuick(); yield return null; break;
                    case "tt": meta.draft.mode = "tt"; meta.StartTimeTrial(); yield return null; break;
                    case "cup": { var p = arg.Split(':'); meta.draft.cupId = p[0]; meta.StartCup(p[0], p.Length > 1 ? p[1] : null); game.ShowScreen("cupIntro", null, true); yield return null; break; }
                    case "auto": DebugHooks.SetAutopilot(true); break;
                    case "skip": DebugHooks.SkipCountdown(); break;
                    case "sim": DebugHooks.Simulate(f); yield return null; break;
                    case "results": { int guard = 0; while (game.race != null && game.race.results == null && guard++ < 600) { game.race.Simulate(1f); } if (game.raceView != null) game.raceView.Tick(1f / 60f); yield return null; yield return null; break; }
                    case "pause": game.Pause(); yield return null; break;
                    case "resume": game.Resume(); yield return null; break;
                    case "endrace": game.EndRace(arg.Length > 0 ? arg : "title"); yield return null; break;
                    case "tilt": game.input.tilt.SetDebugRoll(f); break;
                    case "notch": { var p = arg.Split(','); float[] v = new float[4]; for (int i = 0; i < 4 && i < p.Length; i++) float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]); MenuSystem.SafeAreaOverride = new Rect(v[0], v[3], Screen.width - v[0] - v[2], Screen.height - v[1] - v[3]); break; }
                    case "portrait": { var p = arg.Split(':'); var rt = (RenderTexture)(p[0] == "d" ? Portraits.Driver(p[1], p.Length > 2 ? p[2] : "dune_hopper") : Portraits.Kart(p[1], p.Length > 2 ? p[2] : "pepper")); yield return new WaitForEndOfFrame();
                        if (rt != null && dir != null) { var prev = RenderTexture.active; RenderTexture.active = rt; var t2 = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); t2.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t2.Apply(); RenderTexture.active = prev; File.WriteAllBytes(Path.Combine(dir, "portrait-" + p[0] + "-" + p[1] + ".png"), t2.EncodeToPNG()); } break; }
                    case "fullscreen": { WindowMode.Toggle(); float end = Time.realtimeSinceStartup + 1.2f; while (Time.realtimeSinceStartup < end) yield return null; Debug.Log("[script] fullscreen=" + Screen.fullScreen + " " + Screen.width + "x" + Screen.height); break; }
                    case "log": Debug.Log("[script] " + arg); break;
                    default: Debug.LogWarning("[script] unknown step " + step); break;
                }
            }
            Debug.Log("[SCRIPT DONE] screen=" + game.screen + " coins=" + Save.Instance.coins);
        }
    }
}
