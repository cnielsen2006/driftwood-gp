// Command-line options for the built player AND for editor play-mode runs (tools/unity.sh passes them through).
//   -autostart                  jump straight into a race
//   -track <id>                 coconut_cove (default)       -laps <n>      -seed <n>
//   -trackFile <path.json>      load a Track Designer JSON file, register it for this session only (nothing is saved) and race on it (with -autostart): look at a track without bundling it
//   -tier novice|amateur|pro    driver level of the -autostart race (its ladder rung for the track)    -difficulty junior|easy|normal|hard   a fixed level instead
//   -autopilot                  the AI drives the player's kart
//   -seconds <n>                RACE seconds (sim time) over which the screenshots are spread (default 20)
//   -shots <dir>                write PNG screenshots + a stats line per shot into <dir>; -shotCount <n> (default 3)
//   -quitAfter                  quit when the shots are done (or after -seconds when there are no shots)
//   -simulate <s>               fast-forward the sim by <s> seconds (no rendering) before the shots
//   -skipCountdown              start racing immediately
//   -place <s,lat,speed>        teleport the player to lap distance s (m), lateral fraction lat, forward speed (m/s)
//   -placeList <s1,s2,..>       one screenshot per lap distance (uses lat / speed of -place, default 0 / 18); sets -shotCount
//   -camList <cam;cam;..>       one screenshot per free camera (each x,y,z,lx,ly,lz, UNITY world coordinates); sets -shotCount
//   -places "s,lat,speed;s,lat,speed;..."   shot sequence: one shot per place (player placed, kart held, chase camera) - see ShotSequence.cs
//   -nohud                      hide the HUD overlay in the shot sequence (clean comparison shots)
//   -cams "x,y,z,lx,ly,lz;..."   free cameras for the sequence (a place and a cam with the same index share a shot; cam only = overview)
//   -cam <x,y,z,lx,ly,lz>       free camera at (x,y,z) looking at (lx,ly,lz) - UNITY world coordinates (use for view probes); implies a fixed camera
//   -screen <title|paused|results>  show a screen for the shots instead of a race
//   -touch                      show the touch controls on desktop (left mouse button = finger);   -tilt  force the tilt scheme (use [ ] keys to tilt)
//   -slider                     like -touch, with the steering slider instead of the arrow buttons
//   -visibleItems               item boxes show the item they hold (as the "Item boxes: Visible" setting does)
//   -tiltRoll <deg>             fake device roll for the debug tilt path (screenshots of the tilt HUD)
//   -click <x,y>                after the first frames, click the screen at pixel (x, y) (origin bottom-left) with an injected mouse event (UI smoke test)
//   -lineup [s]                 (with -autostart) stand the six karts in a row on the track at lap distance s (default 40) with a front-quarter camera: model / material check
//   -lineupFocus i[,angle[,dist[,height]]]   (with -lineup) close-up of kart i (0..5): angle in degrees from its nose (180 = from behind), camera distance / height in metres
//   -safeArea l,t,r,b           simulate a screen cut-out: safe-area insets in pixels (HUD, touch controls and menus keep clear of them); -notch is an alias
//   -noCredit                   races credit no coins / records (the web ?nocredit=1)
//   -script "<step>;<step>"     scripted menu run after boot (see UI/Menus/LaunchScript.cs): key:down;click:play;shot:name;wait:1 ...
//   -noSplash                   skip the start-up splash screen (it is also skipped in batch mode and for -autostart / -screen / -script / -shots runs); -splash forces it
//   -classicGfx                 the web game's plain look (flat shading, no surface detail / post-processing / ambient occlusion), for comparisons
//   -mobileTier                 use the mobile quality tier (cheaper URP asset, phone render-scale cap, 1024 shadows) on desktop: measure phone settings without a phone
//   -autoQuality                run the Auto quality monitor even in screenshot runs (normally only in interactive sessions)
//   -chunk <m>                  scenery chunk (grid cell) size in metres for the environment meshes (default 128; 0 = one mesh per kind, the old behaviour)
//   -lag <ms>                   sleep this long every frame (simulates a slow device; exercises the Auto quality fallback in a real player)
//   -uncapped                   vsync off (measure frame times)       -mute (no audio, default anyway)
// Unity's own -screen-width / -screen-height / -batchmode / -logFile work as usual.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace DriftwoodGP
{
    public sealed class LaunchOptions
    {
        public static LaunchOptions Current = Parse(Environment.GetCommandLineArgs());

        public bool visibleItems, autostart, autopilot, quitAfter, skipCountdown, touch, slider, tilt, uncapped, hasSeed, hasPlace, hasCam, hasTiltRoll, hasClick, lineup, nohud, noCredit, mobileTier, classicGfx, autoQuality, noSplash, splash;
        public float lineupS = 40f;
        public string track = "coconut_cove", difficulty = "normal", tier, shotsDir, screen, script, trackFile;
        public int laps, shotCount = 3, seed, lagMs; public float chunk = -1f; public float seconds = 20f, simulate, tiltRoll;
        public float[] place, cam, click, safeInsets, placeList, lineupFocus; public float[][] camList;
        public System.Collections.Generic.List<float[]> places, cams;

        static float[] Floats(string s)
        {
            var p = s.Split(','); var r = new float[p.Length];
            for (int i = 0; i < p.Length; i++) float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out r[i]);
            return r;
        }

        static List<float[]> FloatLists(string s) { var l = new List<float[]>(); foreach (var part in s.Split(';')) if (part.Trim().Length > 0) l.Add(Floats(part)); return l; }

        public static LaunchOptions Parse(string[] args)
        {
            var o = new LaunchOptions();
            Func<int, string> arg = i => i + 1 < args.Length ? args[i + 1] : null;
            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                switch (a)
                {
                    case "-autostart": o.autostart = true; break;
                    case "-autopilot": o.autopilot = true; break;
                    case "-quitAfter": o.quitAfter = true; break;
                    case "-skipCountdown": o.skipCountdown = true; break;
                    case "-visibleItems": o.visibleItems = true; break;
                    case "-touch": o.touch = true; break;
                    case "-slider": o.slider = true; break;
                    case "-tilt": o.tilt = true; break;
                    case "-uncapped": o.uncapped = true; break;
                    case "-safeArea": case "-notch": if (arg(i) != null) { var f = Floats(arg(i)); if (f.Length >= 4) o.safeInsets = f; } break;
                    case "-lineupFocus": if (i + 1 < args.Length) o.lineupFocus = Floats(args[++i]); break;
                    case "-lineup": o.lineup = true; if (i + 1 < args.Length && float.TryParse(args[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out o.lineupS)) { } break;
                    case "-noCredit": o.noCredit = true; break;
                    case "-noSplash": o.noSplash = true; break;
                    case "-splash": o.splash = true; break;
                    case "-mobileTier": o.mobileTier = true; break;
                    case "-classicGfx": o.classicGfx = true; break;
                    case "-autoQuality": o.autoQuality = true; break;
                    case "-chunk": float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.chunk); break;
                    case "-lag": int.TryParse(arg(i), out o.lagMs); break;
                    case "-script": if (arg(i) != null) o.script = arg(i); break;
                    case "-track": if (arg(i) != null) o.track = arg(i); break;
                    case "-trackFile": if (arg(i) != null) o.trackFile = arg(i); break;
                    case "-difficulty": if (arg(i) != null) o.difficulty = arg(i); break;
                    case "-tier": if (Tiers.IsTier(arg(i))) o.tier = arg(i); break;
                    case "-shots": if (arg(i) != null) o.shotsDir = arg(i); break;
                    case "-screen": if (arg(i) != null) o.screen = arg(i); break;
                    case "-laps": int.TryParse(arg(i), out o.laps); break;
                    case "-shotCount": int.TryParse(arg(i), out o.shotCount); break;
                    case "-seed": if (int.TryParse(arg(i), out o.seed)) o.hasSeed = true; break;
                    case "-seconds": float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.seconds); break;
                    case "-simulate": float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.simulate); break;
                    case "-tiltRoll": if (float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.tiltRoll)) o.hasTiltRoll = true; break;
                    case "-camList": if (arg(i) != null) { var parts = arg(i).Split(';'); o.camList = new float[parts.Length][]; for (int k = 0; k < parts.Length; k++) o.camList[k] = Floats(parts[k]); } break;
                    case "-placeList": if (arg(i) != null) o.placeList = Floats(arg(i)); break;
                    case "-place": if (arg(i) != null) { o.place = Floats(arg(i)); o.hasPlace = o.place.Length >= 1; } break;
                    case "-click": if (arg(i) != null) { o.click = Floats(arg(i)); o.hasClick = o.click.Length >= 2; } break;
                    case "-nohud": o.nohud = true; break;
                    case "-places": if (arg(i) != null) o.places = FloatLists(arg(i)); break;
                    case "-cams": if (arg(i) != null) o.cams = FloatLists(arg(i)); break;
                    case "-cam": if (arg(i) != null) { o.cam = Floats(arg(i)); o.hasCam = o.cam.Length >= 6; } break;
                }
            }
            if (o.placeList != null) o.shotCount = o.placeList.Length;
            if (o.camList != null) { o.shotCount = o.camList.Length; o.hasCam = true; o.cam = o.camList[0]; }
            if (o.shotCount < 1) o.shotCount = 1;
            return o;
        }
    }
}
