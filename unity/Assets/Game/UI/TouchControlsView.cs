// On-screen touch controls (port of src/ui/touch.js): steer left / right (touch scheme only; the tilt scheme steers with the device), drift, item,
// ability, brake / reverse and a pause button. Throttle is automatic. Shown only while a race is on and the scheme is Touch or Tilt.
//
// Input is read straight from the Input System's touchscreen (multi-touch, so steering + drift + item can be held together) and hit-tested against
// the buttons' layout rectangles; the buttons themselves are plain UI Toolkit elements (visuals only). In the editor / on Windows,
// `-touch` (or GameInput.mouseAsTouch) makes the left mouse button act as a finger so the layout can be tried and screenshotted.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    public sealed class TouchControlsView
    {
        sealed class TBtn { public string key; public VisualElement el; public bool down; public bool steering; public Color baseColor; }

        readonly GameInput input; readonly VisualElement host; readonly List<TBtn> btns = new List<TBtn>(); TBtn pauseBtn;
        VisualElement leftCluster, tiltTag, inner; public bool mouseAsTouch; bool visible;
        public bool Visible { get { return visible; } }

        public TouchControlsView(VisualElement panelRoot, GameInput input)
        {
            this.input = input;
            host = new VisualElement { name = "touch", pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute; host.style.left = 0; host.style.top = 0; host.style.right = 0; host.style.bottom = 0;
            panelRoot.Add(host);
            inner = new VisualElement { name = "touch-safe", pickingMode = PickingMode.Ignore }; inner.style.position = Position.Absolute; inner.style.left = 0; inner.style.top = 0; inner.style.right = 0; inner.style.bottom = 0;
            host.Add(inner); host.RegisterCallback<GeometryChangedEvent>(e => SafeArea.Apply(host, inner));      // buttons stay inside the notch / gesture-bar safe area
            leftCluster = new VisualElement { pickingMode = PickingMode.Ignore }; leftCluster.style.position = Position.Absolute; leftCluster.style.left = 0; leftCluster.style.top = 0; leftCluster.style.right = 0; leftCluster.style.bottom = 0;
            inner.Add(leftCluster);
            Add("left", "<", Hex.Srgb(0xfff7e0), 86f, 22f, null, null, 26f, true, leftCluster);
            Add("right", ">", Hex.Srgb(0xfff7e0), 86f, 122f, null, null, 26f, true, leftCluster);
            Add("ability", "Q", Hex.Srgb(0xffd60a), 86f, null, 24f, 262f, 22f, false, inner, "ABILITY");
            Add("item", "E", Hex.Srgb(0xfff7e0), 86f, null, 124f, 172f, 22f, false, inner, "ITEM");
            Add("drift", "DRIFT", Hex.Srgb(0xff5a4f), 106f, null, 22f, 22f, 20f, false, inner);
            Add("brake", "BRAKE", Hex.Srgb(0x16b8d9), 84f, null, 140f, 20f, 15f, false, inner);
            pauseBtn = Add("pause", "II", Hex.Srgb(0xfff7e0), 70f, null, null, null, 24f, false, inner);
            pauseBtn.el.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); pauseBtn.el.style.marginLeft = 112f; pauseBtn.el.style.top = 12f; pauseBtn.el.style.bottom = StyleKeyword.Auto; pauseBtn.el.style.right = StyleKeyword.Auto;
            host.style.display = DisplayStyle.None;
        }

        TBtn Add(string key, string label, Color bg, float size, float? left, float? right, float? bottom, float fontSize, bool steering, VisualElement parent, string caption = null)
        {
            var el = new VisualElement { name = "tbtn-" + key, pickingMode = PickingMode.Ignore };
            el.style.position = Position.Absolute; el.style.width = size; el.style.height = size;
            if (left.HasValue) el.style.left = left.Value; if (right.HasValue) el.style.right = right.Value; el.style.bottom = bottom ?? 24f;
            el.Border(4f, Ui.Ink, size / 2f); el.style.backgroundColor = new Color(bg.r, bg.g, bg.b, 0.78f);
            el.style.alignItems = Align.Center; el.style.justifyContent = Justify.Center;
            var l = Ui.Text(label, fontSize, bg.r > 0.9f && bg.g < 0.5f ? Color.white : Ui.Ink, true, bg.r > 0.9f && bg.g < 0.5f ? 1.5f : 0f); el.Add(l);
            if (caption != null) { var c = Ui.Text(caption, 9f, Ui.Ink); el.Add(c); }
            parent.Add(el);
            var b = new TBtn { key = key, el = el, steering = steering, baseColor = new Color(bg.r, bg.g, bg.b, 0.78f) }; btns.Add(b); return b;
        }

        public void Show(ControlScheme scheme)
        {
            visible = scheme != ControlScheme.KeyboardPad; host.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            leftCluster.style.display = scheme == ControlScheme.Touch ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void Hide() { visible = false; host.style.display = DisplayStyle.None; input.touch.Release(); foreach (var b in btns) b.down = false; }

        readonly List<Vector2> points = new List<Vector2>();

        /// <summary>Input System touch / mouse positions are screen pixels with the origin at the BOTTOM-left; RuntimePanelUtils.ScreenToPanel expects the origin at the
        /// TOP-left (like the panel), so y is flipped first. Without the flip a finger on a bottom button hit-tested the mirrored spot near the top of the screen.</summary>
        public static Vector2 ScreenToPanel(IPanel panel, Vector2 screenBottomLeft)
        {
            return RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenBottomLeft.x, Screen.height - screenBottomLeft.y));
        }

        void Collect()
        {
            points.Clear();
            var ts = Touchscreen.current;
            if (ts != null)
                foreach (var t in ts.touches) if (t.isInProgress) points.Add(t.position.ReadValue());
            if (mouseAsTouch && Mouse.current != null && Mouse.current.leftButton.isPressed) points.Add(Mouse.current.position.ReadValue());
        }

        /// <summary>Poll touches and publish the button state into GameInput.touch. Call once per frame while visible.</summary>
        public void Update()
        {
            if (!visible) return;
            var panel = host.panel; if (panel == null) return;
            Collect();
            var ts = input.touch;
            bool pausePrev = pauseBtn.down;
            foreach (var b in btns)
            {
                bool hit = false;
                if (b.el.resolvedStyle.display != DisplayStyle.None && b.el.visible && (!b.steering || leftCluster.resolvedStyle.display != DisplayStyle.None))
                {
                    var rect = b.el.worldBound; float grow = 14f; rect.xMin -= grow; rect.xMax += grow; rect.yMin -= grow; rect.yMax += grow;
                    if (b.el.parent == leftCluster && leftCluster.resolvedStyle.display == DisplayStyle.None) rect = Rect.zero;
                    foreach (var sp in points) { var pp = ScreenToPanel(panel, sp); if (rect.Contains(pp)) { hit = true; break; } }
                }
                if (b.down != hit)
                {
                    b.down = hit;
                    b.el.style.translate = new Translate(0f, hit ? 3f : 0f); b.el.Scl(hit ? 0.94f : 1f);
                    b.el.style.backgroundColor = hit ? new Color(Ui.Sun.r, Ui.Sun.g, Ui.Sun.b, 0.9f) : b.baseColor;
                }
            }
            foreach (var b in btns)
                switch (b.key)
                {
                    case "left": ts.left = b.down; break;
                    case "right": ts.right = b.down; break;
                    case "brake": ts.brake = b.down; break;
                    case "drift": ts.drift = b.down; break;
                    case "item": ts.item = b.down; break;
                    case "ability": ts.ability = b.down; break;
                }
            if (pauseBtn.down && !pausePrev) input.RequestPause();
        }
    }
}
