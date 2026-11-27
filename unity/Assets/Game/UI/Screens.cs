// Minimal screens for milestone 1: title, pause (results live in the HUD). Full menus (mode, tracks, garage, cups, settings) come later and
// replace these through Game.RegisterScreen. A screen draws into game.ui and must remove everything it added in Hide().
using System;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.Data;

namespace DriftwoodGP.UI
{
    /// <summary>Optional: screens that want a per-frame callback while no race is running (keyboard / gamepad handling).</summary>
    public interface IUpdatableScreen { void Update(Game game, float dt); }

    /// <summary>Live 3D backdrop for the menus: Coconut Cove with a slow fly-by camera (no karts).</summary>
    public sealed class MenuBackdrop : IDisposable
    {
        readonly Camera cam; readonly Track track; readonly SceneEnvironment env; float s = 250f;

        public MenuBackdrop(Camera cam, string trackId = "coconut_cove")
        {
            this.cam = cam;
            track = new Track(TrackRegistry.Get(trackId));
            var q = Quality.Resolve(Save.Instance.settings, Application.isMobilePlatform, Mathf.Max(Screen.width, Screen.height));
            env = SceneEnvironment.Build(track, Themes.Get(track.themeId), null, new EnvOptions { shadows = q.shadows, shadowSize = q.shadowSize });
            env.SetShadows(q.shadows, q.shadowSize);
            cam.fieldOfView = 56f; Place(0f);
        }

        void Place(float dt)
        {
            s = track.WrapS(s + dt * 9f);
            var fr = track.FrameAt(s); var ahead = track.FrameAt(s + 40f);
            Vector3 p = track.PointAt(fr, fr.hw + 9f, 6.5f);
            Vector3 look = track.PointAt(ahead, -fr.hw * 0.3f, 1.5f);
            cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(look - p, Vector3.up));
        }

        public void Update(float dt) { Place(dt); env.Update(dt, cam, cam.transform.position, true); }
        public void Dispose() { env.Dispose(); }
    }

    public sealed class TitleScreen : IGameScreen, IUpdatableScreen
    {
        VisualElement root;

        public void Show(Game game, object data)
        {
            if (game.backdrop == null) game.backdrop = new MenuBackdrop(game.camera);
            root = new VisualElement { name = "title" };
            root.style.position = Position.Absolute; root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
            root.style.backgroundColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.35f);
            root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            var title = Ui.Text("DRIFTWOOD", 120f, Ui.Sun, true, 9f).Rot(-3f); title.style.marginBottom = -18f;
            var gp = Ui.Text("GP", 84f, Color.white, true, 8f).Rot(-3f);
            root.Add(title); root.Add(gp);
            var sub = Ui.Text("Coconut Cove  -  3 laps  -  8 racers", 22f, Color.white, true, 3f); sub.style.marginTop = 16f; sub.style.marginBottom = 14f; root.Add(sub);
            var go = Ui.Btn("Quick Race", Ui.Coral, 34f, () => game.StartRace(new StartRaceOptions())); go.name = "quick-race"; root.Add(go);
            var scheme = Ui.Text(GameInput.IsTouchDevice ? "Tilt your phone to steer  -  tap the buttons to drift, use items" : "Enter to race   -   Arrows / WASD steer, Space drift, E item, Esc pause", 16f, Color.white, true, 2f); scheme.style.marginTop = 10f; root.Add(scheme);
            game.ui.Add(root);
        }

        public void Update(Game game, float dt)
        {
            if (game.input.Consume("confirm")) game.StartRace(new StartRaceOptions());
        }

        public void Hide(Game game) { if (root != null) { root.RemoveFromHierarchy(); root = null; } }
    }

    public sealed class PauseScreen : IGameScreen
    {
        VisualElement root; Label sens; Button invert, schemeBtn;

        public void Show(Game game, object data)
        {
            Hide(game);
            root = new VisualElement { name = "paused" };
            root.style.position = Position.Absolute; root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
            root.style.backgroundColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.55f); root.style.alignItems = Align.Center; root.style.justifyContent = Justify.Center;
            var card = Ui.Sticker(26f, 5f).Pad(18f, 36f, 22f, 36f).Rot(-0.6f); card.style.alignItems = Align.Center; card.style.borderBottomWidth = 13f;
            card.Add(Ui.Text("PAUSED", 56f, Ui.Coral, true, 3f));
            card.Add(Ui.Btn("Resume", Ui.Coral, 28f, () => game.Resume()));
            card.Add(Ui.Btn("Restart", Ui.Sea, 24f, () => game.RestartRace()));
            var s = Save.Instance.settings;
            // controls: scheme, tilt sensitivity, invert, calibrate
            var ctl = Ui.Box(); ctl.style.alignItems = Align.Center; ctl.style.marginTop = 6f; ctl.pickingMode = PickingMode.Ignore;
            schemeBtn = Ui.Btn("Controls: " + SchemeName(s.controlScheme), Hex.Srgb(0x7cb518), 18f, () =>
            {
                string[] order = { "auto", "tilt", "touch", "gamepad" };
                string next = order[(Array.IndexOf(order, Save.Instance.settings.controlScheme) + 1) % order.Length];
                Save.Instance.SetSetting(x => x.controlScheme = next); schemeBtn.text = "Controls: " + SchemeName(next);
                game.input.SetScheme(GameInput.Resolve(next, TiltInput.SensorsAvailable, GameInput.IsTouchDevice));
                if (game.input.scheme == ControlScheme.Tilt && !game.input.tilt.running) game.input.tilt.Start();
                if (game.touch != null) game.touch.Show(game.input.scheme);
                game.hud.SetCompact(game.input.scheme != ControlScheme.KeyboardPad); game.hud.ShowTilt(game.input.scheme == ControlScheme.Tilt);
            });
            ctl.Add(schemeBtn);
            var row = Ui.Box(); row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center; row.pickingMode = PickingMode.Ignore;
            var minus = Ui.Btn("-", Hex.Srgb(0xb08d57), 22f, () => Adjust(game, +4f)); minus.style.minWidth = 54f;   // lower full-lock angle = more sensitive
            sens = Ui.Text("Tilt sensitivity " + SensText(s.tiltSensitivity), 18f, Ui.Ink); sens.style.marginLeft = 10f; sens.style.marginRight = 10f;
            var plus = Ui.Btn("+", Hex.Srgb(0xb08d57), 22f, () => Adjust(game, -4f)); plus.style.minWidth = 54f;
            row.Add(minus); row.Add(sens); row.Add(plus); ctl.Add(row);
            var row2 = Ui.Box(); row2.style.flexDirection = FlexDirection.Row; row2.pickingMode = PickingMode.Ignore;
            invert = Ui.Btn("Invert tilt: " + (s.tiltInvert ? "on" : "off"), Hex.Srgb(0xb08d57), 16f, () =>
            {
                Save.Instance.SetSetting(x => x.tiltInvert = !x.tiltInvert); invert.text = "Invert tilt: " + (Save.Instance.settings.tiltInvert ? "on" : "off"); game.input.tilt.ApplySettings(Save.Instance.settings);
            });
            invert.style.marginRight = 8f;
            var cal = Ui.Btn("Calibrate tilt", Hex.Srgb(0xb08d57), 16f, () => game.input.tilt.Calibrate());
            row2.Add(invert); row2.Add(cal); ctl.Add(row2);
            card.Add(ctl);
            card.Add(Ui.Btn("Quit to menu", Hex.Srgb(0x6b7d92), 20f, () => game.EndRace("title")));
            root.Add(card);
            game.ui.Add(root);
        }

        static string SchemeName(string s) { switch (s) { case "tilt": return "Tilt"; case "touch": return "Touch buttons"; case "gamepad": return "Gamepad / keys"; default: return "Auto"; } }
        static string SensText(float fullLock) { return Mathf.RoundToInt(100f * 28f / fullLock) + "%"; }
        void Adjust(Game game, float delta)
        {
            Save.Instance.SetSetting(x => x.tiltSensitivity = Mathf.Clamp(x.tiltSensitivity + delta, 12f, 52f));
            sens.text = "Tilt sensitivity " + SensText(Save.Instance.settings.tiltSensitivity); game.input.tilt.ApplySettings(Save.Instance.settings);
        }

        public void Hide(Game game) { if (root != null) { root.RemoveFromHierarchy(); root = null; } }
    }
}
