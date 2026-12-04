// Game: boot-time state machine (port of src/main.js). Owns input, the current Race + RaceView + HUD, the screens and the menu backdrop.
//
// API for menu systems:
//   game.RegisterScreen(name, IGameScreen)   screens draw into game.ui (the UI Toolkit panel root)
//   game.ShowScreen(name, data, force)       switch screen ("title" is the default; "race" / "paused" are managed by the game)
//   game.StartRace(StartRaceOptions)         { track, laps, difficulty, mode, racers, playerKartId, playerDriverId, upgrades, autopilot, seed, meta }
//                                            defaults come from the save profile (selected kart / driver / upgrades)
//   game.RestartRace()                       same options as the last race
//   game.EndRace(nextScreen = "title", data) dispose the race + HUD and go to a screen
//   game.Pause() / game.Resume()
//   game.raceMeta                            meta of the race in progress (menu flow controller, later milestone)
//   game.ApplySettings()                     push Save settings (volumes, shadows, quality, steering) into audio + renderer + input
//   events (Events.Bus): "screen" {name, prev}, "save", plus everything Race emits.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.Data;
using DriftwoodGP.UI;

namespace DriftwoodGP
{
    public interface IGameScreen
    {
        void Show(Game game, object data);
        void Hide(Game game);
    }

    public sealed class StartRaceOptions
    {
        public string track = "coconut_cove", difficulty = "normal", mode = "race", playerKartId, playerDriverId;
        public int laps, seed; public bool hasSeed; public bool autopilot, items = true;
        public KartUpgrades? upgrades; public List<RacerSpec> racers; public object meta;
        public StartRaceOptions Clone() { return (StartRaceOptions)MemberwiseClone(); }
    }

    public sealed class Game
    {
        public static Game Instance { get; private set; }
        public static void ClearInstance(Game g) { if (Instance == g) Instance = null; }

        public readonly Camera camera; public readonly VisualElement ui; public readonly GameInput input = new GameInput();
        public Race race; public RaceView raceView; public HudView hud; public TouchControlsView touch; public MenuBackdrop backdrop;
        public StartRaceOptions lastOpts; public object raceMeta;
        public bool paused, ready;
        public string screen;
        public float fps; float fpsAcc; int fpsN;
        public readonly AutoQuality auq;
        public bool autoQualityEnabled;
        readonly Dictionary<string, IGameScreen> screens = new Dictionary<string, IGameScreen>();
        public IGameScreen CurrentScreen { get { IGameScreen s; return screen != null && screens.TryGetValue(screen, out s) ? s : null; } }
        public readonly Rng seedRng = new Rng(unchecked((uint)Environment.TickCount));

        public Game(Camera camera, VisualElement uiRoot)
        {
            Instance = this; this.camera = camera; ui = uiRoot;
            Designer.CustomTracks.LoadAll();      // bundled + player-made Track Designer tracks, registered before any menu lists tracks
            var lo = LaunchOptions.Current;
            if (lo.trackFile != null) { string id = Designer.CustomTracks.LoadSession(lo.trackFile); if (id != null) lo.track = id; }      // -trackFile: race on a JSON file without saving it
            auq = new AutoQuality(onDrop: AutoDrop);
            auq.enabled = false;
            RegisterScreens();
        }

        void RegisterScreens()
        {
            Menus.MenuSystem.Register(this);      // title, mode, tracks, select, garage, cups..., settings, paused (UI/Menus)
        }

        // ---------------------------------------------------------------- screens
        public void RegisterScreen(string name, IGameScreen impl) { screens[name] = impl; }

        public void ShowScreen(string name, object data = null, bool force = false)
        {
            string prev = screen;
            if (prev == name && !force) return;
            if (race != null && prev == "race") TeardownRace();
            IGameScreen old; if (prev != null && screens.TryGetValue(prev, out old)) old.Hide(this);
            screen = name;
            IGameScreen s; if (screens.TryGetValue(name, out s)) s.Show(this, data);
            if (race == null) SyncMusic(name);
            Events.Bus.Emit("screen", new EvData { name = name, type = prev });
        }

        /// <summary>Menu music (web main.js syncMusic): the "results" screen has its own tune, everything else plays "menu".</summary>
        static void SyncMusic(string screenName) { try { GameAudio.PlayMusic(screenName == "results" ? "results" : "menu"); } catch (Exception) { /* optional */ } }

        // ---------------------------------------------------------------- settings / quality
        public Quality.State QualityState() { return Quality.Resolve(Save.Instance.settings, Quality.Mobile, Mathf.Max(Screen.width, Screen.height)); }

        public void ApplySettings()
        {
            var s = Save.Instance.settings;
            GameAudio.SetVolumes(s.master, s.music, s.sfx);
            var q = QualityState();
            Quality.ApplyRenderScale(q.renderScale);
            Gfx.Apply(q);
            if (raceView != null) raceView.SetQuality(q.shadows, q.shadowSize, q.particles);
            input.ApplySettings(s);
            if (touch != null) touch.ApplySettings(s);
        }

        void AutoDrop(float fpsNow)
        {
            var s = Save.Instance.settings; if (s.quality != "auto") return;
            int i = Array.IndexOf(Quality.Levels, Quality.LevelOf(s)); if (i < 0 || i >= Quality.Levels.Length - 1) return;
            string next = Quality.Levels[i + 1];
            Save.Instance.SetSetting(x => x.autoLevel = next);
            ApplySettings();
            Debug.Log("[Driftwood] auto quality: " + fpsNow.ToString("F0") + " fps -> " + next);
            Events.Bus.Emit("quality", new EvData { name = next, strength = fpsNow });
        }

        ControlScheme ResolveScheme()
        {
            if (LaunchOptions.Current.tilt) return ControlScheme.Tilt;          // command-line overrides (debug: -touch / -tilt)
            if (LaunchOptions.Current.touch) return ControlScheme.Touch;
            if (LaunchOptions.Current.slider) return ControlScheme.Slider;
            return GameInput.Resolve(Save.Instance.settings.controlScheme, TiltInput.SensorsAvailable, GameInput.IsTouchDevice);
        }

        // ---------------------------------------------------------------- race lifecycle
        public Race StartRace(StartRaceOptions opts = null)
        {
            opts = opts == null ? new StartRaceOptions() : opts.Clone();
            var save = Save.Instance;
            string kartId = opts.playerKartId ?? save.selectedKart, driverId = opts.playerDriverId ?? save.selectedDriver;
            opts.playerKartId = kartId; opts.playerDriverId = driverId;
            if (!opts.hasSeed) { opts.seed = (int)(seedRng.Next() * 1e9); opts.hasSeed = true; }
            lastOpts = opts.Clone(); raceMeta = opts.meta;
            if (race != null) TeardownRace();
            if (backdrop != null) { backdrop.Dispose(); backdrop = null; }
            try { GameAudio.Init(); } catch (Exception) { /* optional */ }
            var upgrades = opts.upgrades ?? save.UpgradesFor(kartId);
            var racers = opts.racers;
            if (racers == null)
            {
                if (opts.mode == "timetrial") racers = new List<RacerSpec> { Roster.PlayerSpec(kartId, driverId, upgrades) };
                else { racers = new List<RacerSpec> { Roster.PlayerSpec(kartId, driverId, upgrades) }; racers.AddRange(Roster.BuildRivals(kartId, driverId, opts.difficulty, opts.seed)); }
            }
            var screenPrev = screen;
            IGameScreen cur = CurrentScreen; if (cur != null) cur.Hide(this);
            screen = "race";
            race = new Race(new RaceOptions { track = opts.track, racers = racers, laps = opts.laps, difficulty = opts.difficulty, mode = opts.mode, autopilot = opts.autopilot, seed = opts.seed, items = opts.items && opts.mode != "timetrial", visibleItems = save.settings.itemBoxes == "visible" || LaunchOptions.Current.visibleItems });
            var qs = QualityState();
            Quality.ApplyRenderScale(qs.renderScale);
            Gfx.Apply(qs);
            raceView = RaceView.Create(race, camera, new RaceViewOptions { shadows = qs.shadows, shadowSize = qs.shadowSize, particles = qs.particles, propDensity = qs.propDensity });
            hud = new HudView(ui, new HudHandlers { onAgain = () => RestartRace(), onMenu = () => EndRace("title"), renderResults = (res, host) => Menus.MenuSystem.RenderResults(this, res, host) });
            hud.Attach(race);
            var scheme = ResolveScheme();
            input.SetScheme(scheme);
            input.ApplySettings(save.settings);
            if (scheme == ControlScheme.Tilt) { input.tilt.Start(); }
            hud.SetCompact(scheme != ControlScheme.KeyboardPad);
            hud.ShowSteer(scheme);
            if (touch == null) touch = new TouchControlsView(ui, input) { mouseAsTouch = LaunchOptions.Current.touch || LaunchOptions.Current.slider };
            touch.ApplySettings(save.settings);
            touch.Show(scheme);
            if (scheme != ControlScheme.KeyboardPad || Application.isMobilePlatform) Screen.sleepTimeout = SleepTimeout.NeverSleep;      // a phone must not dim mid-race (tilt, touch or a paired pad)
            paused = false; auq.Reset(); auq.enabled = autoQualityEnabled;
            GameAudio.SetVolumes(save.settings.master, save.settings.music, save.settings.sfx);
            try { GameAudio.PlayMusic(Themes.Get(race.track.themeId).music ?? "race_" + race.track.themeId); } catch (Exception) { /* optional */ }
            ReleaseMenuKeys();
            Events.Bus.Emit("screen", new EvData { name = "race", type = screenPrev });
            return race;
        }

        public Race RestartRace() { return StartRace(lastOpts != null ? lastOpts : new StartRaceOptions()); }

        public void EndRace(string next = "title", object data = null)
        {
            TeardownRace();
            screen = null;
            ShowScreen(next, data);
        }

        void TeardownRace()
        {
            try { GameAudio.SetPaused(false); GameAudio.StopAll(); GameAudio.StopMusic(0.3f); } catch (Exception) { /* optional */ }
            if (touch != null) touch.Hide();
            input.tilt.Stop(); input.tilt.ClearDebug(); input.SetScheme(ControlScheme.KeyboardPad);
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (hud != null) { hud.Dispose(); hud = null; }
            if (raceView != null) { raceView.Dispose(); raceView = null; }
            if (race != null) { race.Dispose(); race = null; }
            paused = false;
            IGameScreen p; if (screens.TryGetValue("paused", out p)) p.Hide(this);
            DWMaterials.ClearCache();
        }

        public void Pause()
        {
            if (race == null || paused || race.results != null) return;      // nothing to pause once the results are up
            paused = true; try { GameAudio.SetPaused(true); } catch (Exception) { /* optional */ }
            IGameScreen p; if (screens.TryGetValue("paused", out p)) p.Show(this, null);
        }

        public void Resume()
        {
            if (!paused) return;
            paused = false; try { GameAudio.SetPaused(false); } catch (Exception) { /* optional */ }
            IGameScreen p; if (screens.TryGetValue("paused", out p)) p.Hide(this);
            ReleaseMenuKeys();
        }

        /// <summary>Keys that drove a menu (Enter / Space double as item / drift) must not leak into the race, nor stale edges (R, Esc).</summary>
        void ReleaseMenuKeys() { input.ClearEdges(); }

        // ---------------------------------------------------------------- main loop (called by Bootstrap every frame)
        public void Update(float rawDt)
        {
            float dt = Mathf.Min(Cfg.Sim.maxFrame, rawDt);
            fpsAcc += dt; fpsN++;
            if (fpsAcc > 1f) { fps = Mathf.Round(fpsN / fpsAcc); fpsAcc = 0f; fpsN = 0; }
            var control = input.Poll(dt);
            bool menuOn = Menus.MenuSystem.Tick(this, dt);      // menus: navigation, tweens; true when a menu layer (pause menu, results panel) owned the keys this frame
            if (touch != null && touch.Visible) touch.Update();
            if (race != null)
            {
                bool resultsUp = hud != null && hud.ResultsShowing;
                bool pausePressed = input.Consume("pause"), confirm = input.Consume("confirm");
                if (menuOn) { /* the pause menu / results panel handle Esc, Enter and the pad themselves */ }
                else if (resultsUp)
                {
                    if (pausePressed) { EndRace("title"); return; }
                    if (confirm) { RestartRace(); return; }
                }
                else if (!paused && race.phase == RacePhase.Finished && race.results == null && (pausePressed || confirm)) race.SkipToResults();      // Enter / Esc (pad A / Start, the touch pause button) after the finish: straight to the results
                else if (pausePressed) { if (paused) Resume(); else Pause(); }
                else if (paused && confirm && !Menus.MenuSystem.CapturesInput) Resume();
                if (!paused && race != null)
                {
                    if (auq.enabled) auq.Feed(rawDt);
                    race.Update(dt, control, input.Consume("reset"));
                    raceView.Tick(dt);
                    hud.Update(dt);
                    if (input.scheme == ControlScheme.Tilt || input.tilt.debugActive) { hud.ShowSteer(ControlScheme.Tilt); hud.SetTiltValue(input.tilt.steer); }
                    else if (input.scheme == ControlScheme.Touch) hud.SetTiltValue(control.steer);      // the arrows: shows how far a tap / hold has turned
                }
                else if (paused) { input.Consume("reset"); }
            }
            else
            {
                var us = CurrentScreen as IUpdatableScreen;
                if (us != null) us.Update(this, dt);
                input.ClearEdges();
                if (backdrop != null) backdrop.Update(dt);
            }
        }

        /// <summary>Window lost focus / app backgrounded: pause a live race (the sim would otherwise jump on return).</summary>
        public void OnFocusLost() { Pause(); }

        public bool appPaused;
        /// <summary>Android / iOS app pause (home button, call, screen off): pause a live race, silence the audio, switch the motion sensors off and write the save; resume restores them.</summary>
        public void OnAppPause(bool pausedApp)
        {
            if (!ready) return;
            appPaused = pausedApp;
            if (pausedApp)
            {
                try { Save.Instance.Persist(); } catch (Exception e) { Debug.LogWarning("save on pause failed: " + e.Message); }
                OnFocusLost();
                try { GameAudio.SetPaused(true); } catch (Exception) { /* optional */ }
                input.tilt.Suspend();
            }
            else
            {
                try { GameAudio.SetPaused(paused); } catch (Exception) { /* optional */ }
                input.tilt.ResumeSensors();
                input.ClearEdges(); auq.Reset();
            }
        }

        public static void QuitApplication()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
