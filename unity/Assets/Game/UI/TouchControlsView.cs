// On-screen touch controls (port of src/ui/touch.js): steer left / right arrows (touch scheme: a tap turns a little, holding builds up to full lock),
// or a steering slider (slider scheme: drag the knob, the further from the centre the sharper the turn), drift, item, ability, brake / reverse and a
// pause button; the tilt scheme steers with the device. Throttle is automatic. Shown only while a race is on and the scheme is Touch, Slider or Tilt.
//
// Input is read straight from the Input System's touchscreen (multi-touch, so steering + drift + item can be held together) and hit-tested against
// the buttons' layout rectangles; the buttons themselves are plain UI Toolkit elements (visuals only). The slider follows ONE finger by touch id from
// the moment it lands on (or near) the slider until it lifts, wherever it moves, and that finger never presses a button. Settings sliderSide "right"
// puts the slider bottom-right and mirrors the action buttons to the left (Mirrored). In the editor / on Windows,
// `-touch` / `-slider` (mouseAsTouch) make the left mouse button act as a finger so the layout can be tried and screenshotted.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    public sealed class TouchControlsView
    {
        sealed class TBtn { public string key; public VisualElement el; public bool down; public bool steering; public Color baseColor; public float? left, right; }
        struct Pt { public int id; public Vector2 pos; }

        const float KnobSize = 84f, TrackPad = 6f, TrackBorder = 4f;
        const int NoFinger = int.MinValue, MouseFinger = -1;
        static readonly Color KnobRest = Hex.Srgb(0xfff7e0), KnobFull = Hex.Srgb(0xffd60a);

        readonly GameInput input; readonly VisualElement host; readonly List<TBtn> btns = new List<TBtn>(); TBtn pauseBtn;
        VisualElement leftCluster, sliderCluster, sliderTrack, sliderKnob, inner; public bool mouseAsTouch; bool visible;
        float travel = 70f, knobVis; int sliderFinger = NoFinger; bool sliderRight; ControlScheme scheme = ControlScheme.KeyboardPad;
        public bool Visible { get { return visible; } }
        /// <summary>The slider knob's offset as drawn (panel px, + = right): follows the finger, springs back to the centre when it lifts.</summary>
        public float KnobOffset { get { return knobVis; } }

        public TouchControlsView(VisualElement panelRoot, GameInput input)
        {
            this.input = input;
            host = new VisualElement { name = "touch", pickingMode = PickingMode.Ignore };
            host.style.position = Position.Absolute; host.style.left = 0; host.style.top = 0; host.style.right = 0; host.style.bottom = 0;
            panelRoot.Add(host);
            inner = new VisualElement { name = "touch-safe", pickingMode = PickingMode.Ignore }; inner.style.position = Position.Absolute; inner.style.left = 0; inner.style.top = 0; inner.style.right = 0; inner.style.bottom = 0;
            host.Add(inner); host.RegisterCallback<GeometryChangedEvent>(e => SafeArea.Apply(host, inner));      // buttons stay inside the notch / gesture-bar safe area
            leftCluster = Fill(); inner.Add(leftCluster);
            Add("left", "<", Hex.Srgb(0xfff7e0), 86f, 22f, null, null, 26f, true, leftCluster);
            Add("right", ">", Hex.Srgb(0xfff7e0), 86f, 122f, null, null, 26f, true, leftCluster);
            BuildSlider();
            Add("ability", "Q", Hex.Srgb(0xffd60a), 86f, null, 24f, 262f, 22f, false, inner, "ABILITY");
            Add("item", "E", Hex.Srgb(0xfff7e0), 86f, null, 124f, 172f, 22f, false, inner, "ITEM");
            Add("drift", "DRIFT", Hex.Srgb(0xff5a4f), 106f, null, 22f, 22f, 20f, false, inner);
            Add("brake", "BRAKE", Hex.Srgb(0x16b8d9), 84f, null, 140f, 20f, 15f, false, inner);
            pauseBtn = Add("pause", "II", Hex.Srgb(0xfff7e0), 70f, null, null, null, 24f, false, inner);
            pauseBtn.el.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); pauseBtn.el.style.marginLeft = 112f; pauseBtn.el.style.top = 12f; pauseBtn.el.style.bottom = StyleKeyword.Auto; pauseBtn.el.style.right = StyleKeyword.Auto;
            host.style.display = DisplayStyle.None;
        }

        static VisualElement Fill(string name = null)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute;
            e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0; return e;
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
            var b = new TBtn { key = key, el = el, steering = steering, baseColor = new Color(bg.r, bg.g, bg.b, 0.78f), left = left, right = right }; btns.Add(b); return b;
        }

        /// <summary>Slider scheme with the slider on the right: the slider and the action buttons (drift / brake / item / ability) swap sides, mirrored.
        /// Everything else (arrow buttons, tilt, the pause button) keeps the normal layout.</summary>
        public bool Mirrored { get { return scheme == ControlScheme.Slider && sliderRight; } }

        void ApplyLayout()
        {
            bool m = Mirrored;
            foreach (var b in btns)
            {
                if (b == pauseBtn || b.steering) continue;
                float? l = m ? b.right : b.left, r = m ? b.left : b.right;
                b.el.style.left = l.HasValue ? (StyleLength)l.Value : StyleKeyword.Auto; b.el.style.right = r.HasValue ? (StyleLength)r.Value : StyleKeyword.Auto;
            }
            if (m) { sliderTrack.style.left = StyleKeyword.Auto; sliderTrack.style.right = 22f; }
            else { sliderTrack.style.left = 22f; sliderTrack.style.right = StyleKeyword.Auto; }
        }

        // ------------------------------------------------------------------ steering slider
        void BuildSlider()
        {
            sliderCluster = Fill("slider-cluster"); inner.Add(sliderCluster);
            float h = KnobSize + 2f * (TrackPad + TrackBorder);
            sliderTrack = new VisualElement { name = "tslider", pickingMode = PickingMode.Ignore };
            sliderTrack.style.position = Position.Absolute; sliderTrack.style.left = 22f; sliderTrack.style.bottom = 26f; sliderTrack.style.height = h;
            sliderTrack.Border(TrackBorder, Ui.Ink, h / 2f); sliderTrack.style.backgroundColor = new Color(1f, 0.97f, 0.88f, 0.5f);
            foreach (var right in new[] { false, true })
            {
                var chev = Ui.Text(right ? ">" : "<", 30f, new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.7f), true); chev.style.position = Position.Absolute; chev.style.top = 0; chev.style.bottom = 0;
                chev.style.unityTextAlign = TextAnchor.MiddleCenter; chev.style.width = 26f; if (right) chev.style.right = 12f; else chev.style.left = 12f; sliderTrack.Add(chev);
            }
            var tick = new VisualElement { pickingMode = PickingMode.Ignore }; tick.style.position = Position.Absolute; tick.style.width = 4f; tick.style.top = 12f; tick.style.bottom = 12f;
            tick.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); tick.style.marginLeft = -2f; tick.style.backgroundColor = new Color(Ui.Ink.r, Ui.Ink.g, Ui.Ink.b, 0.35f); sliderTrack.Add(tick);
            sliderKnob = new VisualElement { name = "tslider-knob", pickingMode = PickingMode.Ignore }; sliderKnob.style.position = Position.Absolute;
            sliderKnob.style.width = KnobSize; sliderKnob.style.height = KnobSize; sliderKnob.style.top = TrackPad;
            sliderKnob.style.left = new StyleLength(new Length(50f, LengthUnit.Percent)); sliderKnob.style.marginLeft = -KnobSize / 2f;
            sliderKnob.Border(4f, Ui.Ink, KnobSize / 2f); sliderKnob.style.borderBottomWidth = 7f;
            sliderKnob.style.alignItems = Align.Center; sliderKnob.style.justifyContent = Justify.Center;
            sliderKnob.Add(Ui.Text("< >", 20f, Ui.Ink, true)); sliderTrack.Add(sliderKnob);
            sliderCluster.Add(sliderTrack);
            SetTravel(travel); PaintKnob();
        }

        void SetTravel(float t) { travel = Mathf.Max(1f, t); sliderTrack.style.width = 2f * travel + KnobSize + 2f * (TrackPad + TrackBorder); }

        /// <summary>Slider travel (panel px from the centre for full lock; the track grows / shrinks with it) and side from the settings.</summary>
        public void ApplySettings(SaveSettings s) { SetTravel(s.sliderTravel); sliderRight = s.sliderSide == "right"; ApplyLayout(); }

        void ReleaseSlider(bool snap)
        {
            sliderFinger = NoFinger; input.touch.sliderHeld = false; input.touch.sliderOffset = 0f;
            if (snap) { knobVis = 0f; PaintKnob(); }
        }

        void PaintKnob()
        {
            sliderKnob.style.translate = new Translate(knobVis, 0f);
            float u = Mathf.Clamp01(Mathf.Abs(knobVis) / travel); var c = Color.Lerp(KnobRest, KnobFull, u); c.a = 0.92f;
            sliderKnob.style.backgroundColor = c;
        }

        /// <summary>Claim a finger that lands on (or near) the track and follow it until it lifts. Returns the claimed finger's id (or NoFinger).</summary>
        int UpdateSlider(IPanel panel, float dt)
        {
            if (sliderCluster.resolvedStyle.display == DisplayStyle.None) { if (sliderFinger != NoFinger) ReleaseSlider(true); return NoFinger; }
            int found = -1;
            if (sliderFinger != NoFinger)
            {
                for (int i = 0; i < points.Count; i++) if (points[i].id == sliderFinger) { found = i; break; }
                if (found < 0) ReleaseSlider(false);
            }
            if (sliderFinger == NoFinger)
            {
                var grab = sliderTrack.worldBound; grab.xMin -= 30f; grab.xMax += 30f; grab.yMin -= 60f; grab.yMax += 30f;     // generous: a thumb lands roughly
                for (int i = 0; i < points.Count; i++) if (grab.Contains(ScreenToPanel(panel, points[i].pos))) { found = i; sliderFinger = points[i].id; break; }
            }
            if (sliderFinger != NoFinger && found >= 0)
            {
                float off = Mathf.Clamp(ScreenToPanel(panel, points[found].pos).x - sliderTrack.worldBound.center.x, -travel, travel);
                input.touch.sliderHeld = true; input.touch.sliderOffset = off; knobVis = off;
            }
            else knobVis = Mathf.Abs(knobVis) < 0.5f ? 0f : knobVis * Mathf.Exp(-22f * dt);     // spring back to the centre
            PaintKnob();
            return sliderFinger;
        }

        // ------------------------------------------------------------------ show / hide
        public void Show(ControlScheme scheme)
        {
            this.scheme = scheme; ApplyLayout();
            visible = scheme != ControlScheme.KeyboardPad; host.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            leftCluster.style.display = scheme == ControlScheme.Touch ? DisplayStyle.Flex : DisplayStyle.None;
            sliderCluster.style.display = scheme == ControlScheme.Slider ? DisplayStyle.Flex : DisplayStyle.None;
            ReleaseSlider(true);
        }

        public void Hide() { visible = false; host.style.display = DisplayStyle.None; input.touch.Release(); foreach (var b in btns) b.down = false; ReleaseSlider(true); }

        readonly List<Pt> points = new List<Pt>();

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
                foreach (var t in ts.touches) if (t.isInProgress) points.Add(new Pt { id = t.touchId.ReadValue(), pos = t.position.ReadValue() });
            if (mouseAsTouch && Mouse.current != null && Mouse.current.leftButton.isPressed) points.Add(new Pt { id = MouseFinger, pos = Mouse.current.position.ReadValue() });
        }

        /// <summary>Poll touches and publish the button / slider state into GameInput.touch. Call once per frame while visible.</summary>
        public void Update()
        {
            if (!visible) return;
            var panel = host.panel; if (panel == null) return;
            Collect();
            var ts = input.touch;
            int sliderId = UpdateSlider(panel, Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            bool pausePrev = pauseBtn.down;
            foreach (var b in btns)
            {
                bool hit = false;
                if (b.el.resolvedStyle.display != DisplayStyle.None && b.el.visible && (!b.steering || leftCluster.resolvedStyle.display != DisplayStyle.None))
                {
                    var rect = b.el.worldBound; float grow = 14f; rect.xMin -= grow; rect.xMax += grow; rect.yMin -= grow; rect.yMax += grow;
                    if (b.el.parent == leftCluster && leftCluster.resolvedStyle.display == DisplayStyle.None) rect = Rect.zero;
                    foreach (var sp in points)
                    {
                        if (sliderId != NoFinger && sp.id == sliderId) continue;      // the steering finger never presses a button
                        if (rect.Contains(ScreenToPanel(panel, sp.pos))) { hit = true; break; }
                    }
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
