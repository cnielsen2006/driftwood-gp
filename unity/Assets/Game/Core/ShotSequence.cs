// Screenshot sequence for the screenshot runner (editor play mode / player): -places "s,lat,speed;..." and / or -cams "x,y,z,lx,ly,lz;..." (see LaunchOptions).
// One PNG per entry (seq-01.png ...) plus a [SHOT] stats line. For a place the player's kart is teleported there (chase camera snaps behind it, the kart is held
// with speedScale 0 like the web lapshots tool); a cam index without a place is an overview from a free camera (UNITY world coordinates).
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ShotSequence
    {
        public static IEnumerator Run(Game game, Camera cam, string dir)
        {
            var o = LaunchOptions.Current; var race = game.race;
            if (race != null) { DebugHooks.SkipCountdown(); race.Simulate(o.simulate > 0f ? o.simulate : 1f); game.raceView.Tick(1f / 60f); }
            if (o.nohud && game.hud != null) game.hud.root.style.display = UnityEngine.UIElements.DisplayStyle.None;
            int n = Mathf.Max(o.places != null ? o.places.Count : 0, o.cams != null ? o.cams.Count : 0);
            PerfStats.Take();
            for (int i = 0; i < n; i++)
            {
                var p = o.places != null && i < o.places.Count ? o.places[i] : null; var c = o.cams != null && i < o.cams.Count ? o.cams[i] : null;
                if (race != null)
                {
                    if (p != null) { DebugHooks.PlacePlayer(p[0], p.Length > 1 ? p[1] : 0f, p.Length > 2 ? p[2] : 0f); race.player.kart.speedScale = 0f; }
                    game.raceView.freeCam = c != null;
                }
                for (int f = 0; f < 30; f++)
                {
                    if (c != null && c.Length >= 6) cam.transform.SetPositionAndRotation(new Vector3(c[0], c[1], c[2]), Quaternion.LookRotation(new Vector3(c[3] - c[0], c[4] - c[1], c[5] - c[2]), Vector3.up));
                    yield return null;
                }
                yield return new WaitForEndOfFrame();
                var stats = PerfStats.Take();
                string name = "seq-" + (i + 1).ToString("00") + ".png";
                if (dir != null)
                {
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Path.Combine(dir, name), tex.EncodeToPNG()); } catch (System.Exception e) { Debug.LogError("could not write " + name + ": " + e.Message); }
                    Object.Destroy(tex);
                }
                var sb = new StringBuilder("[SHOT] " + name);
                if (p != null) sb.Append(" place=" + string.Join(",", System.Array.ConvertAll(p, v => v.ToString(CultureInfo.InvariantCulture))));
                if (c != null) sb.Append(" cam=" + string.Join(",", System.Array.ConvertAll(c, v => v.ToString(CultureInfo.InvariantCulture))));
                sb.Append(' ').Append(stats.ToString());
                Debug.Log(sb.ToString());
            }
            Debug.Log("[SHOTS DONE] sequence of " + n);
        }
    }
}
