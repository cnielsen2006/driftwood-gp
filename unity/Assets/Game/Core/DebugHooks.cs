// Debug / testing hooks equivalent to the web game's window.__game.debug: state, startQuickRace, setAutopilot, simulate, skipCountdown,
// placePlayer. Used by the screenshot runner, PlayMode tests and (via `unity.sh run`) scripted scenarios.
//   DebugHooks.Ready                     true once the title screen (or an auto-started race) is interactive
//   DebugHooks.State()                   JSON { screen, paused, fps, coins, race: { phase, time, track, racers: [...] } }
//   DebugHooks.StartQuickRace(track, laps, difficulty, autopilot)
//   DebugHooks.SetAutopilot(bool)   DebugHooks.Simulate(seconds)   DebugHooks.SkipCountdown()   DebugHooks.PlacePlayer(s, lat, speed)
using System;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    [Serializable]
    public sealed class DebugStateDto { public string screen; public bool paused; public float fps; public int coins; public RaceStateDto race; public bool hasRace; }

    public static class DebugHooks
    {
        public static Game Game { get { return Game.Instance; } }
        public static bool Ready { get { return Game.Instance != null && Game.Instance.ready; } }

        public static string State()
        {
            var g = Game; if (g == null) return "{}";
            var d = new DebugStateDto { screen = g.screen, paused = g.paused, fps = g.fps, coins = Save.Instance.coins, hasRace = g.race != null, race = g.race != null ? g.race.GetState() : null };
            return JsonUtility.ToJson(d, true);
        }

        public static bool StartQuickRace(string track = "coconut_cove", int laps = 0, string difficulty = "normal", bool autopilot = false, int seed = 1)
        {
            var g = Game; if (g == null) return false;
            g.StartRace(new StartRaceOptions { track = track, laps = laps, difficulty = difficulty, autopilot = autopilot, seed = seed, hasSeed = true });
            return true;
        }

        public static void SetAutopilot(bool on) { var g = Game; if (g != null && g.race != null) g.race.SetAutopilot(on); }

        /// <summary>Fast-forward the simulation without rendering.</summary>
        public static string Simulate(float seconds)
        {
            var g = Game; if (g == null || g.race == null) return State();
            g.race.Simulate(seconds);
            if (g.raceView != null) g.raceView.Tick(1f / 60f);
            return State();
        }

        public static void SkipCountdown() { var g = Game; if (g != null && g.race != null && g.race.phase == RacePhase.Countdown) g.race.cdRemaining = 0.001f; }

        static readonly string[] LineupDrivers = { "bibi", "zuzu", "rook", "fathom", "pepper", "koa" };      // tools/modelviewer.html row

        /// <summary>Stand the six kart models (real adapter + materials) in a row across the track at lap distance s; returns a front-quarter camera (x,y,z,lx,ly,lz).</summary>
        public static float[] Lineup(float s, float spacing = 3.3f)
        {
            var g = Game; if (g == null || g.race == null) return null;
            var tr = g.race.track; var parent = new GameObject("lineup").transform;
            var mid = tr.PlacementAt(s, 0f);
            float h = mid.heading; Vector3 fwd = new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h)), right = new Vector3(Mathf.Cos(h), 0f, -Mathf.Sin(h));
            for (int i = 0; i < Karts.All.Length; i++)
            {
                var m = KartModelSource.Build(Karts.All[i], Drivers.ById(LineupDrivers[i % LineupDrivers.Length]));
                float lat = (i - (Karts.All.Length - 1) / 2f) * spacing;
                var pl = tr.PlacementAt(s, lat);
                m.group.SetParent(parent, false); m.group.position = pl.pos;
                m.group.rotation = Quaternion.Euler(0f, (pl.heading - 0.55f) * Mathf.Rad2Deg, 0f);
            }
            Vector3 c = mid.pos + Vector3.up * 0.7f; Vector3 cam = c + fwd * 9.6f - right * 3.4f + Vector3.up * 2.6f;
            var focus = LaunchOptions.Current.lineupFocus;      // -lineupFocus i[,angleDeg[,dist[,height]]]: close-up of kart i, angle measured from its nose
            if (focus != null && focus.Length > 0)
            {
                int fi = Mathf.Clamp((int)focus[0], 0, Karts.All.Length - 1);
                float ang = (focus.Length > 1 ? focus[1] : 35f) * Mathf.Deg2Rad, dist = focus.Length > 2 ? focus[2] : 4.4f, hgt = focus.Length > 3 ? focus[3] : 1.7f;
                var pl = tr.PlacementAt(s, (fi - (Karts.All.Length - 1) / 2f) * spacing); float kh = pl.heading - 0.55f + ang;
                c = pl.pos + Vector3.up * 0.85f; cam = pl.pos + new Vector3(Mathf.Sin(kh), 0f, Mathf.Cos(kh)) * dist + Vector3.up * hgt;
            }
            return new[] { cam.x, cam.y, cam.z, c.x, c.y, c.z };
        }

        /// <summary>Teleport the player's kart to lap distance s (metres), lateral fraction of half-width, with a forward speed.</summary>
        public static bool PlacePlayer(float s, float lat = 0f, float speed = 0f)
        {
            var g = Game; if (g == null || g.race == null || g.race.player == null) return false;
            var r = g.race; var tr = r.track; var fr = tr.FrameAt(s); var k = r.player.kart; var pl = tr.PlacementAt(s, lat * fr.hw);
            k.Teleport(pl.pos, pl.heading);
            k.vel = new Vector3(Mathf.Sin(pl.heading) * speed, 0f, Mathf.Cos(pl.heading) * speed); k.vF = speed;
            var p = r.player; p.dist = Mathf.Floor(p.dist / tr.length) * tr.length + fr.s; p.sPrev = fr.s;
            p.cpIndex = 1; while (p.cpIndex < tr.checkpointCount && tr.checkpoints[p.cpIndex] <= fr.s) p.cpIndex++;
            k.UpdateVisual(1f, 1f / 60f);
            if (g.raceView != null) { g.raceView.chase.Snap(k); g.raceView.chase.Apply(g.raceView.cam); }
            return true;
        }

        // ---- items (Game/Items): debug equivalents of window.__game.debug.giveItem / useItem / useAbility; item info is part of State() (race.items summary + per-racer extra)
        public static bool GiveItem(string id, int racerIndex = -1) { var s = ItemSystem.Of(Game != null ? Game.race : null); return s != null && s.DebugGive(id, racerIndex); }
        public static bool UseItem(int racerIndex = -1) { var s = ItemSystem.Of(Game != null ? Game.race : null); return s != null && s.DebugUse(racerIndex); }
        public static bool UseAbility(string abilityId = null, int racerIndex = -1) { var s = ItemSystem.Of(Game != null ? Game.race : null); return s != null && s.DebugAbility(racerIndex, abilityId); }
    }
}
