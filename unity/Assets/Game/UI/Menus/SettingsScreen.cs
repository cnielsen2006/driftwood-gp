// Settings screen (also embedded in the pause menu) and the pause menu itself; port of src/ui/menus/settings.js plus the Android additions:
// control scheme (Auto / Tilt / Buttons / Slider / Gamepad) and the chosen scheme's options: tilt sensitivity, invert, Calibrate, a live tilt indicator and
// a response-curve editor (tilt is offered on devices with motion sensors, and in the editor / Windows when the fake-tilt debug option is on: -tilt /
// -tiltRoll or the [ ] keys); the arrow buttons' hold-for-full-turn time; the slider's sensitivity, side (left / right) and response curve.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public sealed class SettingsPanel : VisualElement
    {
        readonly Game g; readonly ScreenCtx ctx; readonly bool compact; string helpTab; VisualElement tiltMark;
        static readonly string[] HelpTabs = { "Keyboard", "Gamepad", "Touch" };

        public static bool TiltShown(Game g) { return TiltInput.SensorsAvailable || LaunchOptions.Current.tilt || LaunchOptions.Current.hasTiltRoll || g.input.tilt.debugActive; }
        public static bool SchemeShown(Game g) { return TiltShown(g) || GameInput.IsTouchDevice || LaunchOptions.Current.touch || LaunchOptions.Current.slider; }

        public SettingsPanel(Game g, ScreenCtx ctx, bool compact)
        {
            this.g = g; this.ctx = ctx; this.compact = compact; pickingMode = PickingMode.Ignore; style.flexShrink = 0f;
            helpTab = GameInput.IsTouchDevice ? "Touch" : "Keyboard";
            style.flexDirection = FlexDirection.Row; style.alignItems = Align.FlexStart; if (compact) style.flexDirection = FlexDirection.Column;
            Build();
        }

        public void CycleTab(int d)
        {
            int i = Array.IndexOf(HelpTabs, helpTab); helpTab = HelpTabs[((i + d) % HelpTabs.Length + HelpTabs.Length) % HelpTabs.Length]; Build("ctl-" + helpTab);
        }

        void Apply() { g.ApplySettings(); }

        VisualElement Card(string title, float tilt)
        {
            var c = MK.Panel(); c.style.flexShrink = 0f; c.style.paddingTop = 12.8f; c.style.paddingBottom = 16f; c.style.paddingLeft = 19.2f; c.style.paddingRight = 19.2f; if (!compact) c.Tilt(tilt);
            if (compact) { c.style.borderBottomWidth = 3f; c.style.borderTopWidth = 3f; c.style.borderLeftWidth = 3f; c.style.borderRightWidth = 3f; }
            var h = MK.Title(title, 24f, MK.Coral, 0.08f, 0f, TextAnchor.MiddleLeft); h.style.marginBottom = 4.8f; c.Add(h); return c;
        }

        VisualElement SetRow(string label, VisualElement control)
        {
            var r = MK.Row(); r.style.minHeight = 38f; r.style.marginTop = 2f; r.style.flexShrink = 0f;
            var l = MK.Txt(label, 17.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, true); l.style.width = 122f; l.style.flexShrink = 0f; r.Add(l);
            control.style.flexGrow = 1f; control.style.flexBasis = 0f; control.style.minWidth = 0f; r.Add(control); return r;
        }

        void Build(string focusKey = null)
        {
            var nav = MenuSystem.Instance.nav; var save = Save.Instance; var st = save.settings;
            if (focusKey == null) { var cur = nav.Current(); var ni = cur != null ? cur.userData as NavInfo : null; if (ni != null && IsMine(cur)) focusKey = ni.key; }
            Clear();
            var left = MK.Col(0, Align.Stretch); left.style.flexGrow = 1f; left.style.flexBasis = 0f; left.style.minWidth = 0f; if (compact) { left.style.alignSelf = Align.Stretch; left.style.flexBasis = StyleKeyword.Auto; left.style.flexShrink = 0f; left.style.flexGrow = 0f; }
            // driver level (not in the pause menu: a race in progress keeps the level it started with)
            if (!compact)
            {
                var lv = Card("Driver level", 0.4f); lv.Popp(); lv.style.marginBottom = 17.6f;
                Label lvNote = null;
                lv.Add(SetRow("Level", MK.Pills("tier", new[] { (Tiers.Novice, "Novice"), (Tiers.Amateur, "Amateur"), (Tiers.Pro, "Pro") }, save.Tier, v => { save.SetTier(v); lvNote.text = Tiers.Blurb(v); }, 17.6f, v => v == Tiers.Novice ? MK.Leaf : v == Tiers.Pro ? MK.Coral : MK.Sun)));
                lvNote = MK.Txt(Tiers.Blurb(save.Tier), 13.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); lvNote.style.marginTop = 6.4f; lv.Add(lvNote);
                left.Add(lv);
                // unlock everything: try every kart, driver and cup without earning them; switching it off returns to the real progress
                var ua = Card("Unlock everything", -0.4f); ua.Popp(); ua.style.marginBottom = 17.6f;
                Label uaNote = null;
                Func<bool, string> uaText = on => on ? "All karts, drivers and cups are open. Your real progress is kept: switch this off to go back to it." : "Try every kart, driver and cup without earning them first. Your real progress is not touched.";
                ua.Add(SetRow("Unlock all", MK.Pills("unlockall", new[] { ("on", "On"), ("off", "Off") }, save.UnlockAll ? "on" : "off", v => { save.SetUnlockAll(v == "on"); uaNote.text = uaText(v == "on"); }, 17.6f, v => v == "on" ? MK.Leaf : (Color?)null)));
                uaNote = MK.Txt(uaText(save.UnlockAll), 13.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); uaNote.style.marginTop = 6.4f; ua.Add(uaNote);
                left.Add(ua);
            }
            // item boxes: mystery crates with a roulette, or every box showing the item it holds (read at the start of a race)
            var ib = Card("Item boxes", 0.4f); ib.Popp(); ib.style.marginBottom = compact ? 10f : 17.6f;
            Label ibNote = null;
            Func<string, string> ibText = v => (v == "visible" ? "Every box shows the item inside its bubble, and you get exactly that item." : "Rainbow ? crates: a roulette picks your item, and racers further back get stronger ones.") + (g.race != null ? " Changes apply from the next race." : "");
            ib.Add(SetRow("Boxes", MK.Pills("itemboxes", new[] { ("mystery", "Mystery ?"), ("visible", "Visible") }, st.itemBoxes, v => { save.SetSetting(x => x.itemBoxes = v); ibNote.text = ibText(v); }, 17.6f)));
            ibNote = MK.Txt(ibText(st.itemBoxes), 13.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); ibNote.style.marginTop = 6.4f; ib.Add(ibNote);
            left.Add(ib);
            // sound
            var audio = Card("Sound", -0.5f); audio.Popp();
            foreach (var (k, label) in new[] { ("master", "Master"), ("music", "Music"), ("sfx", "Effects") })
            {
                string key = k; float val = key == "master" ? st.master : key == "music" ? st.music : st.sfx;
                var s = new MK.SliderView(val, 0.05f, v => { save.SetSetting(x => { if (key == "master") x.master = v; else if (key == "music") x.music = v; else x.sfx = v; }); Apply(); }, 17.6f, "vol-" + key);
                audio.Add(SetRow(label, s));
            }
            left.Add(audio);
            // graphics
            var gfx = Card("Graphics", 0.5f); gfx.Popp(); gfx.style.marginTop = compact ? 10f : 17.6f;
            gfx.Add(SetRow("Quality", MK.Pills("quality", new[] { ("auto", "Auto"), ("high", "High"), ("medium", "Medium"), ("low", "Low") }, st.quality, v => { save.SetSetting(x => x.quality = v); Apply(); RefreshNote(); }, 17.6f)));
            gfx.Add(SetRow("Shadows", MK.Pills("shadows", new[] { ("on", "On"), ("off", "Off") }, st.shadows ? "on" : "off", v => { save.SetSetting(x => x.shadows = v == "on"); Apply(); }, 17.6f)));
            string resNow = st.resScale <= 0.5f ? "0.5" : st.resScale <= 0.75f ? "0.75" : "1";
            gfx.Add(SetRow("Resolution", MK.Pills("res", new[] { ("0.5", "50%"), ("0.75", "75%"), ("1", "100%") }, resNow, v => { save.SetSetting(x => x.resScale = float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)); Apply(); }, 17.6f)));
            note = MK.Txt("", 13.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); note.style.marginTop = 6.4f; gfx.Add(note); RefreshNote();
            left.Add(gfx);
            // control scheme + tilt
            if (SchemeShown(g)) left.Add(ControlsCard());
            // reset
            var reset = MK.Btn("Reset save…", MK.Coral, 18.4f, () => AskReset(), "reset", null, "none"); reset.style.alignSelf = Align.FlexStart; reset.style.marginTop = 17.6f; reset.Popp();
            left.Add(reset);
            Add(left);
            if (!compact)
            {
                var gap = MK.Div(); gap.style.width = 25.6f; gap.style.flexShrink = 0f; Add(gap);
                Add(HelpCard());
            }
            if (focusKey != null) schedule.Execute(() => { var e = nav.ByKey(focusKey); if (e != null && MenuNav.IsShown(e)) nav.Focus(e, true); });
        }

        Label note;
        void RefreshNote()
        {
            var st = Save.Instance.settings;
            note.text = st.quality == "auto" ? "Auto lowers the graphics if the frame rate drops (now: " + Quality.LevelName(g.QualityState().level) + "). Shadows and resolution below are upper limits." : "Lower the quality, resolution or shadows if the game runs slowly.";
        }

        bool IsMine(VisualElement e) { return this.Contains(e); }

        void AskReset()
        {
            MK.Sfx("ui_select");
            MenuSystem.Confirm("Reset all progress?", "This deletes your coins, karts, drivers, upgrades, trophies, records and ghosts. It cannot be undone.", ok =>
            {
                if (!ok) return;
                Save.Instance.Reset(); Apply(); MK.Sfx("ui_error"); MenuSystem.Toast("Save reset"); Build(); MenuSystem.Instance.nav.FocusDefault(MenuSystem.Instance.nav.Top, true);
            }, "Reset everything", "Keep my save", true);
        }

        // ------------------------------------------------------------------ controls (scheme + the chosen scheme's options)
        /// <summary>Which scheme's options the Steering card shows: the picked one, or for "auto" what it resolves to on this device
        /// ("tilt" also when only the fake-tilt debug option makes tilt available).</summary>
        public static string OptionsFor(Game g)
        {
            string s = Save.Instance.settings.controlScheme;
            if (s != "auto") return s;
            switch (GameInput.Resolve(s, TiltInput.SensorsAvailable, GameInput.IsTouchDevice))
            {
                case ControlScheme.Tilt: return "tilt";
                case ControlScheme.Touch: return "touch";
                case ControlScheme.Slider: return "slider";
                default: return TiltShown(g) ? "tilt" : "gamepad";
            }
        }

        VisualElement Note(string text) { var n = MK.Txt(text, 13.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, false); n.style.marginTop = 6.4f; return n; }

        VisualElement ControlsCard()
        {
            var save = Save.Instance; var st = save.settings;
            var c = Card("Steering", -0.5f); c.Popp(); c.style.marginTop = compact ? 10f : 17.6f;
            c.Add(SetRow("Controls", MK.Pills("scheme", new[] { ("auto", "Auto"), ("tilt", "Tilt"), ("touch", "Buttons"), ("slider", "Slider"), ("gamepad", "Keys / pad") }, st.controlScheme,
                v => { save.SetSetting(x => x.controlScheme = v); ApplyScheme(g); Build("scheme-" + v); }, 16f)));
            string opts = OptionsFor(g);
            if (opts == "touch")
            {
                c.Add(Note("Tap an arrow for a small correction, hold it to turn harder."));
                Parts.Stepper ramp = null;
                Func<string> txt = () => Save.Instance.settings.buttonRamp.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " s";
                ramp = new Parts.Stepper("button-ramp", "Hold for full turn", 17.6f, d =>
                {
                    save.SetSetting(x => x.buttonRamp = Mathf.Round(Mathf.Clamp(x.buttonRamp + d * 0.05f, SaveCodec.ButtonRampMin, SaveCodec.ButtonRampMax) * 100f) / 100f);
                    g.input.ApplySettings(save.settings); ramp.value.text = txt(); MK.Sfx("ui_move", 0.5f);
                }, txt());
                ramp.style.marginTop = 8f; c.Add(ramp);
            }
            else if (opts == "slider")
            {
                c.Add(Note("Drag the slider knob: the further from the centre, the sharper the turn. Let go to drive straight."));
                Parts.Stepper sens = null;
                Func<string> txt = () => Mathf.RoundToInt(100f * 70f / Save.Instance.settings.sliderTravel) + "%";
                sens = new Parts.Stepper("slider-sens", "Slider sensitivity", 17.6f, d =>
                {
                    save.SetSetting(x => x.sliderTravel = Mathf.Clamp(x.sliderTravel - d * 10f, SaveCodec.SliderTravelMin, SaveCodec.SliderTravelMax)); g.ApplySettings(); sens.value.text = txt(); MK.Sfx("ui_move", 0.5f);
                }, txt());
                sens.style.marginTop = 8f; c.Add(sens);
                c.Add(SetRow("Slider side", MK.Pills("slider-side", new[] { ("left", "Left"), ("right", "Right") }, st.sliderSide,
                    v => { save.SetSetting(x => x.sliderSide = v); g.ApplySettings(); }, 17.6f)));
                c.Add(Note("Right puts the slider under your right thumb and the drift / brake / item / ability buttons on the left."));
                c.Add(CurveSection("slider", "SLIDER", () => Save.Instance.settings.sliderCurve, p => { save.SetSetting(x => x.sliderCurve = p); g.input.ApplySettings(save.settings); }, null));
            }
            else if (opts == "tilt" && !TiltShown(g)) c.Add(Note("This device has no motion sensor: the arrow buttons are used instead."));
            if (opts == "tilt" && TiltShown(g))
            {
                Parts.Stepper sens = null;
                Func<string> txt = () => Mathf.RoundToInt(100f * 28f / Save.Instance.settings.tiltSensitivity) + "%";
                sens = new Parts.Stepper("tilt-sens", "Tilt sensitivity", 17.6f, d =>
                {
                    save.SetSetting(x => x.tiltSensitivity = Mathf.Clamp(x.tiltSensitivity - d * 4f, 12f, 52f)); g.input.tilt.ApplySettings(save.settings); sens.value.text = txt(); MK.Sfx("ui_move", 0.5f);
                }, txt());
                sens.style.marginTop = 8f; c.Add(sens);
                c.Add(SetRow("Invert tilt", MK.Pills("invert", new[] { ("off", "Off"), ("on", "On") }, st.tiltInvert ? "on" : "off", v => { save.SetSetting(x => x.tiltInvert = v == "on"); g.input.tilt.ApplySettings(save.settings); }, 17.6f)));
                var cal = MK.Row(); cal.style.marginTop = 8f;
                var calBtn = MK.Btn("Calibrate", MK.Sea, 19.2f, () => { g.input.tilt.Calibrate(); MenuSystem.Toast("Tilt calibrated: hold the phone the way you like to drive", "good"); }, "calibrate", Parts.Icon(Icons.Tilt, 22f), "ui_select");
                cal.Add(calBtn);
                var meter = MK.Col(0, Align.Center); meter.style.marginLeft = 16f; meter.style.flexGrow = 1f;
                meter.Add(MK.Txt("TILT TO STEER", 12.8f, MK.Ink2));
                var bar = MK.Div(); bar.style.width = 200f; bar.style.height = 14f; bar.style.marginTop = 4f; bar.style.backgroundColor = new Color(1f, 0.97f, 0.88f, 1f); bar.Border(3f, MK.Ink, 8f);
                var tick = MK.Div(); tick.style.position = Position.Absolute; tick.style.top = 0; tick.style.width = 3f; tick.style.height = 8f; tick.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); tick.style.backgroundColor = MK.Ink; bar.Add(tick);
                tiltMark = MK.Div(); tiltMark.style.position = Position.Absolute; tiltMark.style.top = -4f; tiltMark.style.width = 18f; tiltMark.style.height = 18f; tiltMark.style.marginLeft = -9f; tiltMark.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); tiltMark.style.backgroundColor = MK.Sun; tiltMark.Border(3f, MK.Ink, 9f); bar.Add(tiltMark);
                meter.Add(bar); cal.Add(meter); c.Add(cal);
                // sensors are only on while this panel is open (battery); in a race they already run
                if (g.race == null) { g.input.tilt.Start(); ctx.Own(() => { if (g.race == null) g.input.tilt.Stop(); }); }
                bar.schedule.Execute(() =>
                {
                    var tl = g.input.tilt; float steer = tl.steer;
                    if (g.race == null && (tl.running || tl.debugActive)) steer = tl.Update(Time.unscaledDeltaTime);
                    tiltMark.style.marginLeft = -9f + Mathf.Clamp(steer, -1f, 1f) * 90f;
                }).Every(16);
                c.Add(CurveSection("tilt", "TILT", () => Save.Instance.settings.tiltCurve, p => { save.SetSetting(x => x.tiltCurve = p); g.input.tilt.ApplySettings(save.settings); },
                    () => g.input.tilt.running || g.input.tilt.debugActive ? g.input.tilt.steering.inputFraction : -1f));
            }
            return c;
        }

        /// <summary>"Response curve": preset pills over a CurveEditor. Dragging a point makes the curve custom (no pill lit); a pill replaces the curve.
        /// live (optional) feeds the editor's live marker (0..1, negative hides it).</summary>
        VisualElement CurveSection(string id, string xLabel, Func<float[]> get, Action<float[]> set, Func<float> live)
        {
            var col = MK.Col(0, Align.Stretch); col.style.marginTop = 10f; col.style.flexShrink = 0f;
            var h = MK.Txt("Response curve", 17.6f, MK.Ink2, 0f, TextAnchor.MiddleLeft, false, true); col.Add(h);
            col.Add(Note("Across: how far you " + (id == "tilt" ? "tilt" : "push the slider") + ". Up: how hard the kart turns. Drag the points, or pick a preset."));
            var items = new (string, string)[ResponseCurve.Presets.Length];
            for (int i = 0; i < items.Length; i++) items[i] = (ResponseCurve.Presets[i].id, ResponseCurve.Presets[i].label);
            CurveEditor ed = null; MK.PillRow pills = null;
            pills = MK.Pills(id + "-curve", items, ResponseCurve.PresetOf(get()), v => { var p = ResponseCurve.PresetPoints(v); set(p); ed.SetPoints(p); }, 15.2f);
            pills.style.marginTop = 6f; col.Add(pills);
            ed = new CurveEditor(get(), p => { set(p); pills.Set(ResponseCurve.PresetOf(p)); }, "curve-" + id, xLabel); ed.style.marginTop = 6f; col.Add(ed);
            if (live != null) ed.schedule.Execute(() => ed.SetLive(live())).Every(16);
            return col;
        }

        /// <summary>Apply a changed control scheme to the running game (same as the milestone-1 pause menu did).</summary>
        public static void ApplyScheme(Game g)
        {
            var st = Save.Instance.settings;
            var scheme = GameInput.Resolve(st.controlScheme, TiltInput.SensorsAvailable, GameInput.IsTouchDevice);
            if (g.race == null) return;
            g.input.SetScheme(scheme);
            if (scheme == ControlScheme.Tilt && !g.input.tilt.running) g.input.tilt.Start();
            if (g.touch != null) g.touch.Show(scheme);
            if (g.hud != null) { g.hud.SetCompact(scheme != ControlScheme.KeyboardPad); g.hud.ShowSteer(scheme); }
        }

        // ------------------------------------------------------------------ controls help
        static readonly Dictionary<string, string[][]> Help = new Dictionary<string, string[][]>
        {
            { "Keyboard", new[] {
                new[] { "Steer", "[<][>] or [A][D]" }, new[] { "Accelerate", "[^] or [W]" }, new[] { "Brake / reverse", "[v] or [S]" },
                new[] { "Drift (hold, release for turbo)", "[Space] or [Shift]" }, new[] { "Use item", "[E] [Ctrl] [Enter]" }, new[] { "Driver ability", "[Q]" },
                new[] { "Look back", "[C]" }, new[] { "Reset kart", "[R]" }, new[] { "Pause", "[Esc] or [P]" } } },
            { "Gamepad", new[] {
                new[] { "Steer", "{Left stick}" }, new[] { "Accelerate", "{A} or {RT}" }, new[] { "Brake / reverse", "{B} or {LT}" },
                new[] { "Drift", "{RB} or {X}" }, new[] { "Use item", "{Y} or {LB}" }, new[] { "Driver ability", "{L3}" },
                new[] { "Look back", "{R3}" }, new[] { "Pause", "{Start}" }, new[] { "Menus", "{D-pad} move  {A} select  {B} back" } } },
            { "Touch", new[] {
                new[] { "Steer", "Tilt the phone, the arrows (tap / hold) or the slider" }, new[] { "Accelerate", "Automatic" }, new[] { "Brake", "Brake button" }, new[] { "Drift", "Drift button (hold, release for turbo)" },
                new[] { "Use item", "Item button" }, new[] { "Driver ability", "Ability button" }, new[] { "Pause", "Pause button, top centre" } } },
        };

        static VisualElement Caps(string spec)
        {
            var row = MK.Row(); row.style.justifyContent = Justify.FlexEnd; row.style.flexWrap = Wrap.Wrap;
            int i = 0;
            while (i < spec.Length)
            {
                char c = spec[i];
                if (c == '[' || c == '{')
                {
                    char close = c == '[' ? ']' : '}'; int j = spec.IndexOf(close, i); string t = spec.Substring(i + 1, j - i - 1); i = j + 1;
                    VisualElement k;
                    if (c == '[' && (t == "<" || t == ">" || t == "^" || t == "v")) k = MK.KbdArrow(t == "<" ? 0 : t == "^" ? 1 : t == ">" ? 2 : 3, 15f);
                    else if (c == '{') k = MK.Kbd(t, t.Length > 2, t == "A" ? Hex.Srgb(0x8ef0b8) : t == "B" ? Hex.Srgb(0xff9a92) : t == "X" ? Hex.Srgb(0x8fe3f5) : t == "Y" ? Hex.Srgb(0xffe66b) : (Color?)null, 15f, true);
                    else k = MK.Kbd(t, t.Length > 1, null, 15f);
                    row.Add(k);
                }
                else
                {
                    int j = i; while (j < spec.Length && spec[j] != '[' && spec[j] != '{') j++;
                    string t = spec.Substring(i, j - i).Trim(); i = j;
                    if (t.Length > 0) { var l = MK.Txt(t, 15.2f, MK.Ink, 0f, TextAnchor.MiddleRight, false, false); l.style.marginLeft = 4f; l.style.marginRight = 4f; row.Add(l); }
                }
            }
            return row;
        }

        VisualElement HelpCard()
        {
            var c = Card("Controls", 0.5f); c.Popp(); c.style.flexGrow = 1.05f; c.style.flexBasis = 0f; c.style.minWidth = 0f;
            var tabs = MK.Row(); tabs.style.marginBottom = 9.6f;
            foreach (var name in HelpTabs)
            {
                string nm = name; var t = MK.Tab("ctl-" + nm, nm, null, nm == helpTab, () => { helpTab = nm; Build("ctl-" + nm); }, 17.6f); t.style.marginRight = 9.6f; tabs.Add(t);
            }
            c.Add(tabs);
            bool first = true;
            foreach (var row in Help[helpTab])
            {
                var r = MK.Row(0, Align.Center, Justify.SpaceBetween); r.style.paddingTop = 4.5f; r.style.paddingBottom = 4.5f; if (!first) { r.style.borderTopWidth = 1.6f; r.style.borderTopColor = MK.Dash; }
                first = false;
                var l = MK.Txt(row[0], 15.7f, MK.Ink2, 0f, TextAnchor.MiddleLeft, true, true); l.style.flexGrow = 1f; l.style.flexBasis = 0f; l.style.minWidth = 0f; r.Add(l);
                var caps = Caps(row[1]); caps.style.flexGrow = 1.2f; caps.style.flexBasis = 0f; caps.style.minWidth = 0f; r.Add(caps);
                c.Add(r);
            }
            return c;
        }
    }

    public static class SettingsScreen
    {
        public static ScreenInst Build(Game g, MenuArgs args, ScreenCtx ctx)
        {
            string from = args.from ?? "title";
            Action back = () => g.ShowScreen(from == "mode" ? "mode" : "title");
            var panel = new SettingsPanel(g, ctx, false);
            var sc = MK.Scroll(16f); sc.style.flexGrow = 1f; sc.Add(panel);
            var wrap = MK.Div(); wrap.style.flexGrow = 1f; wrap.style.minHeight = 0f; wrap.style.marginTop = 8f; wrap.style.marginLeft = -16f; wrap.style.marginRight = -16f; wrap.style.flexDirection = FlexDirection.Column; wrap.Add(sc);
            var el = MK.Div();
            el.Add(Parts.Header(ctx, "Settings", back)); el.Add(wrap); el.Add(Parts.Hints(ctx, "move", "adjust", "select", "back"));
            return new ScreenInst { el = el, onBack = back, onTab = d => panel.CycleTab(d), backdrop = BackdropCfg.Plain };
        }
    }

    /// <summary>The pause menu (Game.Pause / Resume show and hide it): Resume, Restart, Settings, Calibrate (tilt), Quit / Forfeit.</summary>
    public sealed class PauseMenu : IGameScreen
    {
        ScaledLayer layer; NavLayer nav; ScreenCtx ctx; string view = "main"; VisualElement card; Game g;

        public void Show(Game game, object data)
        {
            Hide(game); g = game; var sys = MenuSystem.Instance;
            ctx = new ScreenCtx(); layer = new ScaledLayer(g.ui, "pause");
            var dim = MK.Div(); dim.Inset(); dim.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.55f); dim.pickingMode = PickingMode.Position; layer.root.Insert(0, dim);      // full-screen dim, also behind a notch
            var wrap = MK.Div(); wrap.Inset(); wrap.style.alignItems = Align.Center; wrap.style.justifyContent = Justify.Center; wrap.pickingMode = PickingMode.Position;
            wrap.AddToClassList("menu"); layer.content.Add(wrap); card = null; holder = wrap;
            nav = sys.nav.Push(layer.root, () => { if (view == "settings") Main(); else g.Resume(); }, null, n => { if (n == "start") g.Resume(); });
            Main(); nav.pendingFocus = true;
        }

        VisualElement holder;

        void Main()
        {
            view = "main"; if (card != null) card.RemoveFromHierarchy();
            var meta = g.raceMeta as RaceMeta ?? new RaceMeta(); var mm = MenuSystem.Instance.meta;
            card = MK.Panel(); card.style.width = 416f; card.style.paddingTop = 20.8f; card.style.paddingBottom = 24f; card.style.paddingLeft = 26f; card.style.paddingRight = 26f; card.style.alignItems = Align.Stretch; card.Tilt(-0.8f);
            card.Add(MK.Title("Paused", 32f, MK.Coral, 0.08f, 0f));
            string sub = meta.kind == "cup" ? (mm.cup != null ? mm.cup.def.name : "Championship") + " • race " + ((mm.cup != null ? mm.cup.index : 0) + 1) + " / " + (mm.cup != null ? mm.cup.raceCount : 3) : meta.kind == "tt" ? "Time Trial" : "Quick Race";
            var s = MK.Txt(sub, 16.8f, MK.Ink2); s.style.marginTop = -3f; s.style.marginBottom = 12.8f; card.Add(s);
            var col = MK.Col(0, Align.Stretch);
            var resume = MK.Btn("Resume", MK.Leaf, 27.2f, () => g.Resume(), "resume", null, "ui_select"); resume.Default().Popp();
            var restart = MK.Btn("Restart race", MK.Sun, 27.2f, () => g.RestartRace(), "restart", null, "ui_select"); restart.Popp();
            var settings = MK.Btn("Settings", MK.Sea, 27.2f, () => Settings(), "settings", null, "ui_select"); settings.Popp();
            var quit = MK.Btn(meta.kind == "cup" ? "Forfeit cup" : "Quit", MK.Coral, 27.2f, () => AskQuit(meta), "quit", null, "none"); quit.Popp();
            var items = new List<VisualElement> { resume, restart, settings };
            if (SettingsPanel.TiltShown(g) && g.input.scheme == ControlScheme.Tilt)
            {
                var cal = MK.Btn("Calibrate tilt", MK.Plum, 22f, () => { g.input.tilt.Calibrate(); MenuSystem.Toast("Tilt calibrated", "good"); }, "calibrate", Parts.Icon(Icons.Tilt, 24f), "ui_select"); cal.Popp(); items.Add(cal);
            }
            items.Add(quit);
            foreach (var b in items) { b.style.marginTop = 6f; b.style.marginBottom = 6f; col.Add(b); }
            card.Add(col); holder.Add(card);
            int pi = 0; foreach (var b in items) Anim.Pop(b, pi++);
            var cardNow = card;
            Anim.Add(0.45f, k => { float sc = Mathf.LerpUnclamped(0.6f, 1f, k); cardNow.style.scale = new Scale(new Vector3(sc, sc, 1f)); cardNow.style.opacity = Mathf.Clamp01(k * 3f); }, 0f, Anim.BackOut, () => cardNow.style.scale = StyleKeyword.Null);
            nav.pendingFocus = true; nav.waitFrames = 0;
        }

        void Settings()
        {
            view = "settings"; if (card != null) card.RemoveFromHierarchy();
            card = MK.Panel(); card.style.width = 576f; card.style.maxHeight = new StyleLength(new Length(94f, LengthUnit.Percent)); card.style.paddingTop = 16f; card.style.paddingBottom = 19f; card.style.paddingLeft = 24f; card.style.paddingRight = 24f; card.Tilt(-0.5f);
            card.Add(MK.Title("Settings", 32f, MK.Coral, 0.08f, 0f));
            var panel = new SettingsPanel(g, ctx, true);
            var sc = MK.Scroll(8f); sc.style.flexGrow = 1f; sc.style.flexShrink = 1f; sc.Add(panel); sc.style.height = 340f; sc.style.flexGrow = 0f; sc.style.flexShrink = 0f; card.Add(sc);
            var foot = MK.Row(0, Align.Center, Justify.Center); foot.style.marginTop = 12f;
            var back = MK.Btn("Back", MK.Sea, 24f, () => Main(), "back", null, "ui_back"); back.Default(); foot.Add(back); card.Add(foot);
            holder.Add(card); nav.pendingFocus = true; nav.waitFrames = 0;
        }

        void AskQuit(RaceMeta meta)
        {
            MK.Sfx("ui_select"); bool cup = meta.kind == "cup";
            MenuSystem.Confirm(cup ? "Quit the championship?" : "Quit this race?",
                cup ? "You will forfeit this cup: standings, progress and rewards are lost." : (meta.kind == "tt" ? "Your run will not be saved." : "Coins collected in this race will be lost."),
                ok =>
                {
                    if (!ok) return;
                    if (cup) MenuSystem.Instance.meta.QuitCup();
                    if (meta.kind == "quick" && meta.returnTo == "designer") { g.EndRace("designer"); return; }      // test drive of a Track Designer track
                    g.EndRace(cup ? "mode" : (meta.kind == "tt" ? "tracks" : "mode"), meta.kind == "tt" ? new MenuArgs { mode = "tt" } : meta.kind == "quick" ? new MenuArgs { mode = "quick" } : null);
                }, cup ? "Forfeit cup" : "Quit race", "Keep racing", true);
        }

        public void Hide(Game game)
        {
            if (layer == null) return;
            var sys = MenuSystem.Instance; if (sys != null) sys.nav.Remove(nav);
            if (ctx != null) ctx.Dispose(); ctx = null; nav = null; layer.Remove(); layer = null; card = null; holder = null;
        }
    }
}
