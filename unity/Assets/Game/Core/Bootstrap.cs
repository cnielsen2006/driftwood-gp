// Bootstrap: the single object in Assets/Scenes/Main.unity. Creates the camera, the UI Toolkit panel and the Game, honours the command-line
// options (LaunchOptions) and, when asked, runs the screenshot / stats scenario (ShotRunner). Everything else is built at runtime.
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace DriftwoodGP
{
    public sealed class Bootstrap : MonoBehaviour
    {
        [SerializeField] PanelSettings panelSettings;

        Game game; Menus.Splash splash; Camera cam; UIDocument doc; bool focusSeen;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            var o = LaunchOptions.Current;
            // scripted / screenshot runs (tools, smoke tests; their scripts reset the save, hand out coins ...) work on a scratch profile, never on the player's own
            if (o.script != null || o.shotsDir != null) Save.UseFile(Path.Combine(Application.temporaryCachePath, "driftwood-gp-scripted-save.json"));
            ErrorWatch.Start();
            Quality.SelectTier();
            Gfx.ConfigureMeshes();
            if (o.chunk >= 0f) MeshChunker.Cell = o.chunk;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = o.uncapped ? 0 : (Application.isMobilePlatform ? 0 : 1);
            Application.targetFrameRate = TargetFrameRate(Application.isMobilePlatform, o.uncapped);
            Screen.orientation = Application.isMobilePlatform ? ScreenOrientation.AutoRotation : Screen.orientation;
            if (Application.isMobilePlatform) { Screen.autorotateToLandscapeLeft = true; Screen.autorotateToLandscapeRight = true; Screen.autorotateToPortrait = false; Screen.autorotateToPortraitUpsideDown = false; }
            PerfStats.Init();
            cam = MakeCamera();
            Gfx.Init(cam, transform);
            var ui = new GameObject("UI"); ui.transform.SetParent(transform, false);
            doc = ui.AddComponent<UIDocument>();
            doc.panelSettings = panelSettings != null ? panelSettings : MakePanelSettings();
            doc.sortingOrder = 10;
        }

        /// <summary>Phones: a fixed 60 fps target (vSync off, Swappy frame pacing); desktop: vSync decides.</summary>
        public static int TargetFrameRate(bool mobile, bool uncapped) { return uncapped ? -1 : (mobile ? 60 : -1); }

        static PanelSettings MakePanelSettings()
        {
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1280, 720);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; ps.match = 0.5f;
            return ps;
        }

        Camera MakeCamera()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" }; go.transform.SetParent(transform, false);
            var c = go.AddComponent<Camera>(); go.AddComponent<AudioListener>();
            c.clearFlags = CameraClearFlags.Skybox; c.fieldOfView = Cfg.Camera.fov; c.nearClipPlane = 0.3f; c.farClipPlane = 2600f; c.allowHDR = false; c.allowMSAA = true;
            c.transform.position = new Vector3(0f, 5f, -10f);
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = false; data.antialiasing = AntialiasingMode.None; data.renderShadows = true; data.requiresDepthOption = CameraOverrideOption.Off; data.requiresColorOption = CameraOverrideOption.Off;
            return c;
        }

        IEnumerator Start()
        {
            // the UIDocument builds its root on enable; give the panel a frame to attach before screens add elements
            yield return null;
            var o = LaunchOptions.Current;
            GameAudio.Init();
            game = new Game(cam, doc.rootVisualElement);
            Gfx.Apply(game.QualityState());
            game.autoQualityEnabled = o.autoQuality || (!Application.isBatchMode && o.shotsDir == null && !o.autostart);
            game.ApplySettings();
            if (o.touch) game.input.SetScheme(ControlScheme.Touch);
            if (o.slider) game.input.SetScheme(ControlScheme.Slider);
            if (o.tilt) game.input.SetScheme(ControlScheme.Tilt);
            bool shots = o.shotsDir != null || o.quitAfter || o.script != null;
            if (o.autostart || o.screen == "paused" || o.screen == "results")
                game.StartRace(new StartRaceOptions { track = o.track, laps = o.laps, difficulty = o.tier != null ? Tiers.Difficulty(o.tier, o.track) : o.difficulty, autopilot = o.autopilot || o.screen == "results", seed = o.seed, hasSeed = o.hasSeed });
            else if (Menus.ScreenCatalog.IsMenuScreen(o.screen)) Menus.MenuDebug.ShowScreen(game, o.screen);
            else game.ShowScreen("title");
            game.ready = true;
            bool scripted = o.autostart || o.screen != null || shots || Application.isBatchMode;
            if (o.splash || (!o.noSplash && !scripted)) splash = new Menus.Splash(doc.rootVisualElement);
            Debug.Log("[Driftwood] ready screen=" + game.screen + " platform=" + Application.platform + " gfx=" + SystemInfo.graphicsDeviceType + " res=" + Screen.width + "x" + Screen.height);
            if (shots) StartCoroutine(ShotRunner.Run(this, game, cam));
        }

        void Update()
        {
            if (game == null) return;
            if (LaunchOptions.Current.lagMs > 0) System.Threading.Thread.Sleep(LaunchOptions.Current.lagMs);
            float dt = Time.unscaledDeltaTime;
            PerfStats.Sample(dt);
            if (splash != null)
            {
                splash.Tick(dt);            // the menus underneath stay frozen (and deaf to the skip key press) until the splash has gone
                if (splash.done) splash = null;
                return;
            }
            game.Update(dt);
        }

        void OnApplicationFocus(bool focus)
        {
            if (focus) { focusSeen = true; return; }
            if (game != null && focusSeen && !Application.isBatchMode && LaunchOptions.Current.shotsDir == null) game.OnFocusLost();
        }

        void OnDestroy() { if (game != null) { game.ready = false; Game.ClearInstance(game); } Menus.Portraits.Clear(); }

        void OnApplicationPause(bool paused) { if (game != null && !Application.isBatchMode) game.OnAppPause(paused); }
    }

    /// <summary>Screenshot + stats scenario driven by the command line (see LaunchOptions).</summary>
    public static class ShotRunner
    {
        public static IEnumerator Run(MonoBehaviour host, Game game, Camera cam)
        {
            var o = LaunchOptions.Current;
            string dir = o.shotsDir; if (dir != null) { try { Directory.CreateDirectory(dir); } catch (Exception e) { Debug.LogError("shots dir: " + e.Message); dir = null; } }
            for (int i = 0; i < 4; i++) yield return null;       // let layout / first frames settle
            if (o.script != null)
            {
                yield return Menus.LaunchScript.Run(host, game, cam, dir);
                Debug.Log("[SHOTS DONE] script errors=" + ErrorWatch.Count); if (ErrorWatch.Count > 0) Debug.Log("[FAIL] " + ErrorWatch.Count + " error / exception log(s): " + ErrorWatch.Summary());
                if (o.quitAfter) Quit(ErrorWatch.Count > 0 ? 1 : 0);
                yield break;
            }
            var race = game.race;
            if (race != null)
            {
                if (o.skipCountdown) DebugHooks.SkipCountdown();
                if (o.simulate > 0f) { race.Simulate(o.simulate); game.raceView.Tick(1f / 60f); }
                if (o.lineup) { var lc = DebugHooks.Lineup(o.lineupS); if (lc != null) { o.cam = lc; o.hasCam = true; } }
                if (o.hasPlace) DebugHooks.PlacePlayer(o.place[0], o.place.Length > 1 ? o.place[1] : 0f, o.place.Length > 2 ? o.place[2] : 0f);
                if (o.hasCam) { game.raceView.freeCam = true; }
                if (o.hasTiltRoll) { game.input.tilt.SetDebugRoll(o.tiltRoll); }
                if (o.screen == "paused") game.Pause();
                if (o.screen == "results") { race.Simulate(400f); game.raceView.Tick(1f / 60f); }
            }
            if (o.places != null || o.cams != null) { yield return ShotSequence.Run(game, cam, dir); if (o.quitAfter) Quit(0); yield break; }
            if (o.hasClick) yield return ClickAt(o.click[0], o.click[1]);
            PerfStats.Take();
            float t0 = race != null ? race.time : 0f; float startedAt = Time.realtimeSinceStartup;
            int count = o.shotCount;
            for (int i = 0; i < count; i++)
            {
                if (o.placeList != null && game.race != null) { DebugHooks.PlacePlayer(o.placeList[i], o.hasPlace && o.place.Length > 1 ? o.place[1] : 0f, o.hasPlace && o.place.Length > 2 ? o.place[2] : 18f); for (int f = 0; f < 30; f++) yield return null; }
                if (o.camList != null && game.race != null) { o.cam = o.camList[i]; game.raceView.freeCam = true; for (int f = 0; f < 30; f++) { ApplyCam(game, cam, o); yield return null; } }
                float target = o.placeList != null || o.camList != null ? 0f : t0 + o.seconds * (i + 1) / count;
                float guard = Time.realtimeSinceStartup + o.seconds * 6f + 60f;
                if (game.race != null && o.screen == null)
                {
                    while (game.race != null && game.race.time < target && game.race.results == null && Time.realtimeSinceStartup < guard)
                    {
                        if (o.hasCam) ApplyCam(game, cam, o);
                        yield return null;
                    }
                }
                else { for (int f = 0; f < 20; f++) yield return null; }
                if (o.hasCam) ApplyCam(game, cam, o);
                yield return new WaitForEndOfFrame();
                var stats = PerfStats.Take();
                string name = "shot-" + (i + 1) + ".png";
                if (dir != null) Save(Path.Combine(dir, name));
                var sb = new StringBuilder("[SHOT] " + name);
                if (game.race != null) { var p = game.race.player; sb.Append(" t=" + game.race.time.ToString("F1", CultureInfo.InvariantCulture) + " phase=" + game.race.phase + (p != null ? " pos=" + p.position + " lap=" + (p.lapsDone + 1) + " speed=" + p.kart.vF.ToString("F1", CultureInfo.InvariantCulture) : "")); }
                sb.Append(' ').Append(stats.ToString());
                Debug.Log(sb.ToString());
            }
            if (game.race != null) Debug.Log("[STATE] " + DebugHooks.State().Replace("\n", " "));
            int errors = ErrorWatch.Count;
            Debug.Log("[SHOTS DONE] realSeconds=" + (Time.realtimeSinceStartup - startedAt).ToString("F1", CultureInfo.InvariantCulture) + " errors=" + errors);
            if (errors > 0) Debug.Log("[FAIL] " + errors + " error / exception log(s): " + ErrorWatch.Summary());
            if (o.quitAfter) Quit(errors > 0 ? 1 : 0);
        }

        /// <summary>Inject a left mouse click at a screen pixel (origin bottom-left) through the Input System.</summary>
        static IEnumerator ClickAt(float x, float y)
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) { mouse = UnityEngine.InputSystem.InputSystem.AddDevice<UnityEngine.InputSystem.Mouse>(); }
            var pos = new Vector2(x, y);
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = pos });
            for (int i = 0; i < 3; i++) yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = pos, buttons = 1 });
            for (int i = 0; i < 3; i++) yield return null;
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(mouse, new UnityEngine.InputSystem.LowLevel.MouseState { position = pos, buttons = 0 });
            for (int i = 0; i < 20; i++) yield return null;
            Debug.Log("[CLICK] at " + x + "," + y + " -> screen=" + (Game.Instance != null ? Game.Instance.screen : "?"));
        }

        static void ApplyCam(Game game, Camera cam, LaunchOptions o)
        {
            var c = o.cam; cam.transform.SetPositionAndRotation(new Vector3(c[0], c[1], c[2]), Quaternion.LookRotation(new Vector3(c[3] - c[0], c[4] - c[1], c[5] - c[2]), Vector3.up));
        }

        static void Save(string path)
        {
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            try { File.WriteAllBytes(path, tex.EncodeToPNG()); Debug.Log("[SHOT] saved " + path + " " + tex.width + "x" + tex.height); }
            catch (Exception e) { Debug.LogError("could not write " + path + ": " + e.Message); }
            UnityEngine.Object.Destroy(tex);
        }

        static void Quit(int code)
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;      // PlayRun reports its own error count and sets the editor exit code
#else
            Application.Quit(code);
#endif
        }
    }
}
