// Command-line options for the built player AND for editor play-mode runs (tools/unity.sh passes them through).
//   -autostart                  jump straight into a race
//   -track <id>                 coconut_cove (default)       -laps <n>      -difficulty easy|normal|hard      -seed <n>
//   -autopilot                  the AI drives the player's kart
//   -seconds <n>                RACE seconds (sim time) over which the screenshots are spread (default 20)
//   -shots <dir>                write PNG screenshots + a stats line per shot into <dir>; -shotCount <n> (default 3)
//   -quitAfter                  quit when the shots are done (or after -seconds when there are no shots)
//   -simulate <s>               fast-forward the sim by <s> seconds (no rendering) before the shots
//   -skipCountdown              start racing immediately
//   -place <s,lat,speed>        teleport the player to lap distance s (m), lateral fraction lat, forward speed (m/s)
//   -places "s,lat,speed;s,lat,speed;..."   shot sequence: one shot per place (player placed, kart held, chase camera) - see ShotSequence.cs
//   -nohud                      hide the HUD overlay in the shot sequence (clean comparison shots)
//   -cams "x,y,z,lx,ly,lz;..."   free cameras for the sequence (a place and a cam with the same index share a shot; cam only = overview)
//   -cam <x,y,z,lx,ly,lz>       free camera at (x,y,z) looking at (lx,ly,lz) - UNITY world coordinates (use for view probes); implies a fixed camera
//   -screen <title|paused|results>  show a screen for the shots instead of a race
//   -touch                      show the touch controls on desktop (left mouse button = finger);   -tilt  force the tilt scheme (use [ ] keys to tilt)
//   -tiltRoll <deg>             fake device roll for the debug tilt path (screenshots of the tilt HUD)
//   -click <x,y>                after the first frames, click the screen at pixel (x, y) (origin bottom-left) with an injected mouse event (UI smoke test)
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

        public bool nohud, autostart, autopilot, quitAfter, skipCountdown, touch, tilt, uncapped, hasSeed, hasPlace, hasCam, hasTiltRoll, hasClick;
        public string track = "coconut_cove", difficulty = "normal", shotsDir, screen;
        public int laps, shotCount = 3, seed; public float seconds = 20f, simulate, tiltRoll;
        public float[] place, cam, click; public System.Collections.Generic.List<float[]> places, cams;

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
                    case "-touch": o.touch = true; break;
                    case "-tilt": o.tilt = true; break;
                    case "-uncapped": o.uncapped = true; break;
                    case "-track": if (arg(i) != null) o.track = arg(i); break;
                    case "-difficulty": if (arg(i) != null) o.difficulty = arg(i); break;
                    case "-shots": if (arg(i) != null) o.shotsDir = arg(i); break;
                    case "-screen": if (arg(i) != null) o.screen = arg(i); break;
                    case "-laps": int.TryParse(arg(i), out o.laps); break;
                    case "-shotCount": int.TryParse(arg(i), out o.shotCount); break;
                    case "-seed": if (int.TryParse(arg(i), out o.seed)) o.hasSeed = true; break;
                    case "-seconds": float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.seconds); break;
                    case "-simulate": float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.simulate); break;
                    case "-tiltRoll": if (float.TryParse(arg(i), NumberStyles.Float, CultureInfo.InvariantCulture, out o.tiltRoll)) o.hasTiltRoll = true; break;
                    case "-place": if (arg(i) != null) { o.place = Floats(arg(i)); o.hasPlace = o.place.Length >= 1; } break;
                    case "-click": if (arg(i) != null) { o.click = Floats(arg(i)); o.hasClick = o.click.Length >= 2; } break;
                    case "-nohud": o.nohud = true; break;
                    case "-places": if (arg(i) != null) o.places = FloatLists(arg(i)); break;
                    case "-cams": if (arg(i) != null) o.cams = FloatLists(arg(i)); break;
                    case "-cam": if (arg(i) != null) { o.cam = Floats(arg(i)); o.hasCam = o.cam.Length >= 6; } break;
                }
            }
            if (o.shotCount < 1) o.shotCount = 1;
            return o;
        }
    }
}
