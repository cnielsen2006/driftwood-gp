// MenuNav: one object drives keyboard, gamepad, mouse and touch for whatever layer is on top (port of src/ui/menus/nav.js).
//
//   var layer = nav.Push(rootElement, onBack, onTab, onAlt, escIgnore, modal);   nav.Remove(layer);
//   Focusable things are elements with the class "nav" (MK.MakeNav). Arrows / WASD / d-pad / left stick move focus spatially, Enter / Space / gamepad A
//   activate the focused element, Esc / Backspace / gamepad B call layer.onBack (Android's back button arrives as Escape), Tab / Q / E / PageUp / PageDown /
//   bumpers call layer.onTab(+-1). Elements whose NavInfo has `adjust` get left / right as adjust(-1 / +1) instead of moving (sliders, steppers).
//   Mouse hover focuses; touch and click activate directly through the elements' own pointer handling. nav.mode = "mouse" | "key" | "pad" | "touch".
//   nav.Press("up" | "down" | "left" | "right" | "accept" | "back" | "tabL" | "tabR" | "x" | "y" | "start") injects an action (scripted runs, tests).
//   TEXT FIELDS. While a TextField of the top layer has keyboard focus (TextEditing) the keyboard belongs to the field: Update ignores every key except Escape
//   (which blurs the field and moves focus to the layer's default control; the next Escape goes back as usual) and GameInput.Poll ignores the keyboard too.
//   Gamepad / pointer navigation is unchanged; a TextField made a "nav" element is reachable like a button (activating it focuses the field), Current()
//   reports it while its inner input has focus, and mouse hover does not pull focus out of it.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DriftwoodGP.Menus
{
    public sealed class NavLayer
    {
        public VisualElement root; public Action onBack; public Action<int> onTab; public Action<string> onAlt; public bool escIgnore, modal;
        public VisualElement last; public bool pendingFocus = true; public int waitFrames; public float armedAt; public string wantKey;
    }

    public sealed class MenuNav
    {
        public static MenuNav I;
        public readonly List<NavLayer> layers = new List<NavLayer>();
        public string mode = "mouse";
        public event Action<string> ModeChanged;
        public NavLayer Top { get { return layers.Count > 0 ? layers[layers.Count - 1] : null; } }
        public bool Active { get { return layers.Count > 0; } }

        /// <summary>True while a text field inside the top layer has keyboard focus.</summary>
        public bool TextEditing
        {
            get
            {
                var l = Top; if (l == null || l.root.panel == null) return false;
                var f = l.root.panel.focusController.focusedElement as VisualElement; if (f == null || !l.root.Contains(f)) return false;
                for (var e = f; e != null; e = e.parent) if (e is TextField) return true;
                return false;
            }
        }
        public static bool TextEditingNow { get { return I != null && I.TextEditing; } }

        /// <summary>Leave the text field: blur it and focus the nearest control that is not a text field (the Send button next to the chat box), else the layer's default.</summary>
        public void BlurText(NavLayer layer = null)
        {
            layer = layer ?? Top; if (layer == null || layer.root.panel == null) return;
            var f = layer.root.panel.focusController.focusedElement as VisualElement; var from = Current(layer); if (f != null) f.Blur();
            VisualElement best = null; float bestD = float.MaxValue;
            if (from != null)
            {
                var c = Bounds(from).center;
                foreach (var e in Items(layer)) { if (e == from || e.Q<TextField>() != null || e is TextField) continue; float d = (Bounds(e).center - c).sqrMagnitude; if (d < bestD) { bestD = d; best = e; } }
            }
            if (best != null) Focus(best, true); else FocusDefault(layer, true);
        }

        // pad + key repeat state
        bool padArmed;
        readonly Dictionary<string, bool> held = new Dictionary<string, bool>(); readonly Dictionary<string, float> next = new Dictionary<string, float>();
        static readonly string[] Dirs = { "left", "right", "up", "down" };

        public MenuNav() { I = this; mode = MK.TouchUi ? "touch" : "mouse"; }

        public void SetMode(string m)
        {
            if (mode == m) return;
            mode = m; if (ModeChanged != null) ModeChanged(m);
        }

        // ------------------------------------------------------------------ layers
        public NavLayer Push(VisualElement root, Action onBack = null, Action<int> onTab = null, Action<string> onAlt = null, bool escIgnore = false, bool modal = false)
        {
            var l = new NavLayer { root = root, onBack = onBack, onTab = onTab, onAlt = onAlt, escIgnore = escIgnore, modal = modal, armedAt = Time.unscaledTime };
            layers.Add(l); padArmed = false; return l;
        }

        public void Remove(NavLayer l)
        {
            if (l == null) return;
            int i = layers.IndexOf(l); if (i < 0) return;
            layers.RemoveAt(i); padArmed = false;
            var t = Top;
            if (t != null && t.root.panel != null && Current(t) == null)
            {
                var el = t.last != null && t.root.Contains(t.last) && IsShown(t.last) ? t.last : DefaultItem(t);
                if (el != null) Focus(el, true);
            }
        }

        public void Clear() { layers.Clear(); }

        // ------------------------------------------------------------------ queries
        public static bool IsShown(VisualElement e)
        {
            var ni = e.userData as NavInfo; if (ni != null && ni.disabled) return false;
            for (var p = e; p != null; p = p.parent)
            {
                if (p.resolvedStyle.display == DisplayStyle.None || p.resolvedStyle.visibility == Visibility.Hidden) return false;
            }
            var wb = e.worldBound; return wb.width > 1f && wb.height > 1f;
        }

        /// <summary>Rect of the element ignoring its own transform (focus / pop-in scale and rotation must not change which neighbour is "next").</summary>
        public static Rect Bounds(VisualElement e) { return e.parent != null ? e.parent.LocalToWorld(e.layout) : e.worldBound; }

        readonly List<VisualElement> itemBuf = new List<VisualElement>();
        public List<VisualElement> Items(NavLayer layer = null)
        {
            layer = layer ?? Top; itemBuf.Clear(); if (layer == null) return itemBuf;
            layer.root.Query<VisualElement>(className: "nav").ForEach(e => { if (IsShown(e)) itemBuf.Add(e); });
            return itemBuf;
        }

        public VisualElement DefaultItem(NavLayer layer = null)
        {
            layer = layer ?? Top; var list = Items(layer); if (list.Count == 0) return null;
            foreach (var e in list) { var n = e.userData as NavInfo; if (n != null && n.isDefault) return e; }
            foreach (var e in list) { var n = e.userData as NavInfo; if (n != null && n.selected && !n.noDefault) return e; }
            return list[0];
        }

        public VisualElement Current(NavLayer layer = null)
        {
            layer = layer ?? Top; if (layer == null || layer.root.panel == null) return null;
            var f = layer.root.panel.focusController.focusedElement as VisualElement;
            if (f == null || !layer.root.Contains(f)) return null;
            for (var e = f; e != null && e != layer.root; e = e.parent) if (e.ClassListContains("nav")) return e;       // a nav element whose inner part has the focus (TextField)
            return null;
        }

        public VisualElement ByKey(string key, NavLayer layer = null)
        {
            layer = layer ?? Top; if (layer == null) return null;
            VisualElement hit = null;
            layer.root.Query<VisualElement>(className: "nav").ForEach(e => { var n = e.userData as NavInfo; if (hit == null && n != null && n.key == key) hit = e; });
            return hit;
        }

        // ------------------------------------------------------------------ actions
        public void Focus(VisualElement el, bool silent = false)
        {
            if (el == null) return;
            el.Focus(); MK.ScrollIntoView(el);
            var t = Top; if (t != null && t.root.Contains(el)) t.last = el;
            if (!silent) MK.Sfx("ui_move");
        }

        public void HoverFocus(VisualElement el)
        {
            var t = Top; if (t == null || !t.root.Contains(el) || TextEditing || el.Q<TextField>() != null) return;      // hovering must not pull the focus out of a text field, nor into one (a click does that)
            var ni = el.userData as NavInfo; if (ni == null || ni.disabled) return;
            SetMode("mouse");
            if (Current(t) != el) Focus(el);
        }

        public void FocusDefault(NavLayer layer = null, bool silent = true) { var e = DefaultItem(layer); if (e != null) Focus(e, silent); }

        public bool Move(string dir)
        {
            var layer = Top; if (layer == null) return false;
            var cur = Current(layer);
            if (cur == null) { FocusDefault(layer, false); return true; }
            var ni = cur.userData as NavInfo;
            if ((dir == "left" || dir == "right") && ni != null && ni.adjust != null) { ni.adjust(dir == "left" ? -1 : 1); return true; }
            int dx = dir == "left" ? -1 : dir == "right" ? 1 : 0, dy = dir == "up" ? -1 : dir == "down" ? 1 : 0;
            var r = Bounds(cur); float cx = r.center.x, cy = r.center.y;
            VisualElement best = null; float bestScore = float.MaxValue;
            var items = Items(layer);
            foreach (var c in items)
            {
                if (c == cur) continue;
                var q = Bounds(c); float qx = q.center.x, qy = q.center.y;
                float px = (qx - cx) * dx, py = (qy - cy) * dy;
                float primary = dx != 0 ? px : py; if (primary < 3f) continue;
                float secondary = Mathf.Abs(dx != 0 ? qy - cy : qx - cx);
                bool overlap = dx != 0 ? (q.yMin < r.yMax - 2f && q.yMax > r.yMin + 2f) : (q.xMin < r.xMax - 2f && q.xMax > r.xMin + 2f);
                float score = primary + secondary * (overlap ? 0.6f : 3.2f);
                if (score < bestScore - 4f) { bestScore = score; best = c; }      // near-ties (a few px): first in layout order, like the web where equal widths tie exactly
            }
            if (best == null && dy != 0)
            {
                foreach (var c in items)
                {
                    if (c == cur) continue;
                    var q = Bounds(c); float score = (dy > 0 ? q.center.y : -q.center.y) + Mathf.Abs(q.center.x - cx) * 2f;
                    if (score < bestScore) { bestScore = score; best = c; }
                }
            }
            if (best != null) Focus(best);
            return true;
        }

        public void Activate()
        {
            var layer = Top; if (layer == null) return;
            var el = Current(layer) ?? DefaultItem(layer); if (el == null) return;
            var ni = el.userData as NavInfo; if (ni != null) ni.Fire();
        }

        public bool Back()
        {
            var layer = Top; if (layer == null || layer.onBack == null) return false;
            MK.Sfx("ui_back"); layer.onBack(); return true;
        }

        public bool Tab(int dir) { var l = Top; if (l != null && l.onTab != null) { l.onTab(dir); return true; } return false; }
        public void Alt(string n) { var l = Top; if (l != null && l.onAlt != null) l.onAlt(n); }

        /// <summary>Inject a navigation action (scripted runs and tests).</summary>
        public void Press(string action)
        {
            switch (action)
            {
                case "up": case "down": case "left": case "right": Move(action); break;
                case "accept": Activate(); break;
                case "back": Back(); break;
                case "tabL": Tab(-1); break;
                case "tabR": Tab(1); break;
                case "tab": if (!Tab(1)) Move("down"); break;
                case "x": case "y": case "start": Alt(action); break;
            }
        }

        // ------------------------------------------------------------------ per frame
        public void Update(float dt)
        {
            var layer = Top; if (layer == null) { padArmed = false; return; }
            if (layer.pendingFocus && layer.root.panel != null)
            {
                layer.waitFrames++;
                var d = layer.wantKey != null ? ByKey(layer.wantKey, layer) : null;
                if (d == null || !IsShown(d)) d = DefaultItem(layer);
                if (d != null) { Focus(d, true); layer.pendingFocus = false; }
                else if (layer.waitFrames > 60) layer.pendingFocus = false;
            }
            float now = Time.unscaledTime;
            var kb = Keyboard.current;
            if (kb != null && TextEditing)
            {
                if (kb.escapeKey.wasPressedThisFrame) { SetMode("key"); BlurText(layer); }
                held["kb:left"] = held["kb:right"] = held["kb:up"] = held["kb:down"] = false; kb = null;
            }
            if (kb != null)
            {
                bool any = false;
                Repeat("left", kb.leftArrowKey.isPressed || kb.aKey.isPressed, now, ref any);
                Repeat("right", kb.rightArrowKey.isPressed || kb.dKey.isPressed, now, ref any);
                Repeat("up", kb.upArrowKey.isPressed || kb.wKey.isPressed, now, ref any);
                Repeat("down", kb.downArrowKey.isPressed || kb.sKey.isPressed, now, ref any);
                if (!(kb.leftAltKey.isPressed || kb.rightAltKey.isPressed) /* Alt+Enter toggles fullscreen, never activates */ && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) { any = true; SetMode("key"); Activate(); }
                if (kb.escapeKey.wasPressedThisFrame && !layer.escIgnore) { any = true; SetMode("key"); Back(); }
                else if (kb.backspaceKey.wasPressedThisFrame) { any = true; SetMode("key"); Back(); }
                if (kb.tabKey.wasPressedThisFrame) { any = true; SetMode("key"); bool shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed; if (!Tab(shift ? -1 : 1)) Move(shift ? "up" : "down"); }
                if (kb.qKey.wasPressedThisFrame || kb.pageUpKey.wasPressedThisFrame) { any = true; SetMode("key"); Tab(-1); }
                if (kb.eKey.wasPressedThisFrame || kb.pageDownKey.wasPressedThisFrame) { any = true; SetMode("key"); Tab(1); }
                if (kb.xKey.wasPressedThisFrame) Alt("x"); if (kb.yKey.wasPressedThisFrame) Alt("y");
                if (any) SetMode("key");
            }
            var p = Gamepad.current;
            if (p != null)
            {
                Vector2 ls = p.leftStick.ReadValue();
                bool dl = p.dpad.left.isPressed || ls.x < -0.6f, dr = p.dpad.right.isPressed || ls.x > 0.6f, du = p.dpad.up.isPressed || ls.y > 0.6f, dd = p.dpad.down.isPressed || ls.y < -0.6f;
                bool a = p.buttonSouth.isPressed, b = p.buttonEast.isPressed, x = p.buttonWest.isPressed, y = p.buttonNorth.isPressed, lb = p.leftShoulder.isPressed, rb = p.rightShoulder.isPressed, st = p.startButton.isPressed;
                bool anyDown = dl || dr || du || dd || a || b || x || y || lb || rb || st;
                if (!padArmed) { if (!anyDown) padArmed = true; PadHeld(dl, dr, du, dd, a, b, x, y, lb, rb, st); }
                else
                {
                    if (anyDown) SetMode("pad");
                    bool any = false;
                    Repeat("left", dl, now, ref any, true); Repeat("right", dr, now, ref any, true); Repeat("up", du, now, ref any, true); Repeat("down", dd, now, ref any, true);
                    if (a && !H("a")) Activate();
                    if (b && !H("b")) Back();
                    if (x && !H("x")) Alt("x");
                    if (y && !H("y")) Alt("y");
                    if (lb && !H("lb")) Tab(-1);
                    if (rb && !H("rb")) Tab(1);
                    if (st && !H("start")) Alt("start");
                    PadHeld(dl, dr, du, dd, a, b, x, y, lb, rb, st, true);
                }
            }
        }

        bool H(string k) { bool v; return held.TryGetValue("pad:" + k, out v) && v; }
        void PadHeld(bool dl, bool dr, bool du, bool dd, bool a, bool b, bool x, bool y, bool lb, bool rb, bool st, bool dirsToo = false)
        {
            held["pad:a"] = a; held["pad:b"] = b; held["pad:x"] = x; held["pad:y"] = y; held["pad:lb"] = lb; held["pad:rb"] = rb; held["pad:start"] = st;
            if (!dirsToo) { held["pad:left"] = dl; held["pad:right"] = dr; held["pad:up"] = du; held["pad:down"] = dd; }
        }

        void Repeat(string dir, bool down, float now, ref bool any, bool pad = false)
        {
            string k = (pad ? "pad:" : "kb:") + dir; bool was; held.TryGetValue(k, out was);
            if (down)
            {
                any = true;
                if (!was) { Move(dir); next[k] = now + 0.38f; }
                else if (now >= next[k]) { Move(dir); next[k] = now + 0.12f; }
            }
            held[k] = down;
        }
    }
}
