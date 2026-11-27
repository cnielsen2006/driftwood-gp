// MenuParts: shared screen furniture - header (back button, ribbon title, coin pill), key / pad hints, stepper, count-up numbers, track thumbnails,
// checkered strip. Ported from src/ui/menus/screen.js + ui.js.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using DriftwoodGP.UI;
using DriftwoodGP.Data;

namespace DriftwoodGP.Menus
{
    public static class Parts
    {
        public static T Popp<T>(this T e) where T : VisualElement { e.AddToClassList("pop"); return e; }

        /// <summary>Header row: back button (left), ribbon title (centre), coin pill (right).</summary>
        public static VisualElement Header(ScreenCtx ctx, string title, Action back, string subtitle = null, bool coins = true, string backLabel = "Back")
        {
            var h = MK.Row(0, Align.FlexStart); h.style.flexShrink = 0f; h.style.marginBottom = 0f;
            var left = MK.Row(0, Align.FlexStart, Justify.FlexStart).Fill(1f, 0f);
            if (back != null)
            {
                var ic = new SvgIcon(Icons.ArrowL).Box(20f, 20f);
                var b = MK.Btn(backLabel, MK.Sea, 20f, back, "back", ic, "ui_back"); b.style.paddingLeft = 11f; b.Popp(); left.Add(b);
            }
            var mid = MK.Col(0, Align.Center); mid.style.flexShrink = 0f; mid.Popp();
            var rib = MK.Row(0, Align.Center, Justify.Center); rib.style.backgroundColor = MK.Coral; rib.Border(1.6f, MK.Ink, 19f); rib.style.borderBottomWidth = 1.6f + 1.9f; rib.Pad(5.4f, 28f, 8f, 28f); rib.Tilt(-1.5f);
            rib.Add(MK.Title(title, 38.4f, Color.white, 0.11f, 0f));
            mid.Add(rib);
            if (!string.IsNullOrEmpty(subtitle)) { var s = MK.Txt(subtitle, 16.8f, Color.white, 0.12f); s.style.marginTop = 8f; s.style.textShadow = new TextShadow { offset = new Vector2(0, 1.4f), color = MK.Ink }; mid.Add(s); }
            var right = MK.Row(0, Align.FlexStart, Justify.FlexEnd).Fill(1f, 0f);
            if (coins) { var cp = MK.CoinPill(ctx); cp.Popp(); right.Add(cp); }
            h.Add(left); h.Add(mid); h.Add(right);
            return h;
        }

        // ------------------------------------------------------------------ hints
        public static VisualElement Hints(ScreenCtx ctx, params string[] names)
        {
            var bar = MK.Row(0, Align.Center, Justify.Center); bar.style.flexWrap = Wrap.Wrap; bar.style.flexShrink = 0f; bar.style.marginTop = StyleKeyword.Auto;
            var keys = new List<VisualElement>(); var pads = new List<VisualElement>();
            foreach (var n in names)
            {
                var pill = MK.Row(0, Align.Center); pill.style.backgroundColor = new Color(MK.Ink.r, MK.Ink.g, MK.Ink.b, 0.78f); pill.Radius(40f); pill.Pad(3.4f, 13.6f, 4.4f, 13.6f);
                pill.style.marginLeft = 9.6f; pill.style.marginRight = 9.6f; pill.style.marginTop = 3f;
                var k = MK.Row(); var p = MK.Row(); p.style.display = DisplayStyle.None;
                string label;
                switch (n)
                {
                    case "move": label = "Move"; k.Add(MK.KbdArrow(1, 13f)); k.Add(MK.KbdArrow(3, 13f)); k.Add(MK.KbdArrow(0, 13f)); k.Add(MK.KbdArrow(2, 13f)); p.Add(MK.Kbd("D-pad", true, null, 13f, true)); break;
                    case "select": label = "Select"; k.Add(MK.Kbd("Enter", true)); p.Add(MK.Kbd("A", false, Hex.Srgb(0x8ef0b8), 13f, true)); break;
                    case "back": label = "Back"; k.Add(MK.Kbd("Esc", true)); p.Add(MK.Kbd("B", false, Hex.Srgb(0xff9a92), 13f, true)); break;
                    case "tab": label = "Switch tab"; k.Add(MK.Kbd("Q")); k.Add(MK.Kbd("E")); p.Add(MK.Kbd("LB", false, null, 13f, true)); p.Add(MK.Kbd("RB", false, null, 13f, true)); break;
                    default: label = "Adjust"; k.Add(MK.KbdArrow(0, 13f)); k.Add(MK.KbdArrow(2, 13f)); p.Add(MK.KbdArrow(0, 13f)); p.Add(MK.KbdArrow(2, 13f)); break;
                }
                k.style.marginRight = 8f; p.style.marginRight = 8f;
                pill.Add(k); pill.Add(p); pill.Add(MK.Txt(label, 14.4f, Color.white, 0f, TextAnchor.MiddleLeft, false, false));
                keys.Add(k); pads.Add(p); bar.Add(pill);
            }
            Action<string> apply = m =>
            {
                bool pad = m == "pad";
                bar.style.display = m == "touch" ? DisplayStyle.None : DisplayStyle.Flex;
                foreach (var k in keys) k.style.display = pad ? DisplayStyle.None : DisplayStyle.Flex;
                foreach (var p in pads) p.style.display = pad ? DisplayStyle.Flex : DisplayStyle.None;
            };
            apply(MenuNav.I != null ? MenuNav.I.mode : "mouse");
            ctx.OnMode(apply);
            return bar;
        }

        // ------------------------------------------------------------------ stepper ("Laps  < 3 >")
        public sealed class Stepper : VisualElement
        {
            public Label value; Action<int> step;
            public Stepper(string key, string label, float font, Action<int> onStep, string startValue)
            {
                step = onStep;
                style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; style.backgroundColor = MK.Paper; this.Border(font * 0.17f, MK.Ink, font); style.borderBottomWidth = font * 0.37f;
                this.Pad(font * 0.3f, font * 0.7f, font * 0.35f, font); pickingMode = PickingMode.Position;
                if (MK.MinTouch > 0f) style.minHeight = MK.MinTouch;
                var l = MK.Txt(label, font, MK.Ink2, 0f, TextAnchor.MiddleLeft); l.style.flexGrow = 1f; Add(l);
                var bl = MK.StepBtn(false, () => onStep(-1), font); bl.style.marginRight = font * 0.6f; Add(bl);
                value = MK.Txt(startValue, font * 1.3f, MK.Ink); value.style.minWidth = font * 1.2f; Add(value);
                var br = MK.StepBtn(true, () => onStep(1), font); br.style.marginLeft = font * 0.6f; Add(br);
                this.MakeNav(key, null, "none", d => onStep(d)); AddToClassList("stepper");
                MK.AddRing(this, font, font * 0.15f, font * 0.15f, MK.Sun);
            }
        }

        // ------------------------------------------------------------------ count-up numbers
        public sealed class CountHandle { public Tween tween; Action skip; public void Skip() { if (skip != null) skip(); } public Action SkipAction { set { skip = value; } } }

        /// <summary>Animate a number up (cubic ease-out); coin ticks play while it runs. Skip() jumps to the end.</summary>
        public static CountHandle CountUp(Action<int> set, int to, int from = 0, float dur = 0.9f, bool tick = true, float delay = 0f)
        {
            var h = new CountHandle(); int lastTick = int.MinValue;
            if (to == from || dur <= 0f) { set(to); return h; }
            set(from);
            h.tween = Anim.Add(dur, k =>
            {
                int v = Mathf.RoundToInt(from + (to - from) * k); set(v);
                if (tick && v != lastTick && (v - from) % 3 == 0 && k < 1f) { lastTick = v; MK.Sfx("coin", 0.25f, 0.9f + k * 0.5f); }
            }, delay, Anim.OutCubic);
            h.SkipAction = () => { if (h.tween != null) h.tween.Cancel(); set(to); };
            return h;
        }

        // ------------------------------------------------------------------ icon helpers
        public static SvgIcon Icon(string svg, float px) { return new SvgIcon(svg).Box(px, px); }
        public static SvgIcon Trophy(string kind, float px) { return new SvgIcon(Icons.Trophy(kind)).Box(px, px); }

        public static VisualElement Spacer(float h) { var e = MK.Div(); e.style.height = h; e.style.flexShrink = 0f; return e; }
    }

    /// <summary>Checkered strip (logo flags).</summary>
    public sealed class CheckerView : VisualElement
    {
        readonly float tile;
        public CheckerView(float tile) { this.tile = tile; pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }
        void Draw(MeshGenerationContext mgc)
        {
            var r = contentRect; var p = mgc.painter2D; if (r.width < 1f) return;
            int cols = Mathf.CeilToInt(r.width / tile), rows = Mathf.Max(1, Mathf.CeilToInt(r.height / tile));
            p.fillColor = MK.Ink;
            for (int y = 0; y < rows; y++)
                for (int x = 0; x < cols; x++)
                {
                    if (((x + y) & 1) != 0) continue;
                    float x0 = r.x + x * tile, y0 = r.y + y * tile, x1 = Mathf.Min(r.xMax, x0 + tile), y1 = Mathf.Min(r.yMax, y0 + tile);
                    p.BeginPath(); p.MoveTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x1, y0)); p.LineTo(new Vector2(x1, y1)); p.LineTo(new Vector2(x0, y1)); p.ClosePath(); p.Fill();
                }
        }
    }
}
