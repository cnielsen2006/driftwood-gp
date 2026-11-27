// MenuKit (MK): the building blocks of the menus - UI Toolkit elements in the web game's rounded, bold "sticker" style (styles/menus.css).
//
// LAYOUT UNITS. Every menu is built on a logical canvas where 1em = 16 px (ScaledLayer scales the canvas to the real panel, so a screen looks the
// same from 800x450 to 4K and on phone aspect ratios); sizes below are the CSS ems of the web stylesheet times 16. Text sizes are in px.
// STATE STYLES (focus ring, press, tilt classes) live in Resources/DriftwoodMenus.uss; the font (Baloo 2) comes from the panel theme DriftwoodTheme.tss.
// NAVIGATION. Anything focusable is an element with the class "nav" and a NavInfo in userData (key, action, adjust...); MenuNav (MenuNav.cs)
// moves focus between them with keyboard / gamepad, mouse hover focuses, touch / click activate.
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    /// <summary>Per-focusable data (stored in VisualElement.userData).</summary>
    public sealed class NavInfo
    {
        public string key, sfx = "ui_select";
        public Action action; public Action<int> adjust;
        public bool isDefault, noDefault, selected, disabled;
        public Action onFocus;
        public void Fire() { if (disabled) return; if (sfx != null && sfx != "none") MK.Sfx(sfx); if (action != null) action(); }
    }

    public static class MK
    {
        public const float U = 16f;
        public static readonly Color Ink = Ui.Ink, Ink2 = Ui.Muted, Paper = Ui.Paper, Paper2 = Hex.Srgb(0xffedb8), Sun = Ui.Sun, Coral = Ui.Coral, Sea = Ui.Sea,
            Leaf = Hex.Srgb(0x35d07f), Plum = Hex.Srgb(0x9b5de5), Green = Hex.Srgb(0x1d8f5b), Gold = Hex.Srgb(0xb86e00), Red = Hex.Srgb(0xc0392b), Dash = Hex.Srgb(0xd3c9ad),
            White = Color.white, Clear = new Color(0, 0, 0, 0);
        public static StyleSheet Sheet;
        public static bool TouchUi;
        /// <summary>Minimum size (logical px) of a touch target: 48 dp, updated by ScaledLayer.</summary>
        public static float MinTouch;
        /// <summary>Outline width multiplier for bold stroked text (the web's -webkit-text-stroke): tune once here.</summary>
        public static float StrokeK = 1f;

        public static void Sfx(string name, float volume = 1f, float rate = 1f)
        {
            try { GameAudio.Sfx(name, volume, 0f, rate); } catch (Exception) { /* audio is optional */ }
        }

        // ------------------------------------------------------------------ containers / text
        public static VisualElement Div(string cls = null)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            if (cls != null) foreach (var c in cls.Split(' ')) if (c.Length > 0) e.AddToClassList(c);
            return e;
        }

        public static VisualElement Row(float gap = 0f, Align align = Align.Center, Justify justify = Justify.FlexStart)
        {
            var e = Div(); e.style.flexDirection = FlexDirection.Row; e.style.alignItems = align; e.style.justifyContent = justify;
            return e;
        }

        public static VisualElement Col(float gap = 0f, Align align = Align.Stretch)
        {
            var e = Div(); e.style.flexDirection = FlexDirection.Column; e.style.alignItems = align;
            return e;
        }

        public static T Fill<T>(this T e, float grow = 1f, float basis = 0f) where T : VisualElement { e.style.flexGrow = grow; e.style.flexShrink = 1f; e.style.flexBasis = basis; return e; }
        public static T Margin<T>(this T e, float t, float r, float b, float l) where T : VisualElement { e.style.marginTop = t; e.style.marginRight = r; e.style.marginBottom = b; e.style.marginLeft = l; return e; }
        public static T Gap<T>(this T e, float px) where T : VisualElement { return e; }
        public static T Hide<T>(this T e, bool hide) where T : VisualElement { e.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex; return e; }
        public static T Bg<T>(this T e, Color c) where T : VisualElement { e.style.backgroundColor = c; return e; }
        public static T Radius<T>(this T e, float r) where T : VisualElement { e.style.borderTopLeftRadius = r; e.style.borderTopRightRadius = r; e.style.borderBottomLeftRadius = r; e.style.borderBottomRightRadius = r; return e; }

        static readonly ConditionalWeakTable<VisualElement, object> tilts = new ConditionalWeakTable<VisualElement, object>();
        /// <summary>Tilt through a class (so the :focus rule in the stylesheet can override it); 0.1 degree steps, -6..6.</summary>
        public static T Tilt<T>(this T e, float deg) where T : VisualElement
        {
            int v = Mathf.Clamp(Mathf.RoundToInt(deg * 10f), -60, 60);
            e.AddToClassList("tilt-" + (v < 0 ? "m" + (-v) : "p" + v));
            tilts.Remove(e); tilts.Add(e, v / 10f);
            return e;
        }
        public static float TiltOf(VisualElement e) { object o; return tilts.TryGetValue(e, out o) ? (float)o : 0f; }

        public static Label Txt(string text, float px, Color color, float stroke = 0f, TextAnchor align = TextAnchor.MiddleCenter, bool wrap = false, bool bold = true)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            var s = l.style;
            s.fontSize = px; s.color = color; s.unityTextAlign = align; s.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
            s.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            s.marginTop = 0; s.marginBottom = 0; s.marginLeft = 0; s.marginRight = 0; s.paddingTop = 0; s.paddingBottom = 0; s.paddingLeft = 0; s.paddingRight = 0;
            if (stroke > 0f) { s.unityTextOutlineWidth = Mathf.Max(0.5f, stroke * px * 0.5f * StrokeK); s.unityTextOutlineColor = Ink; }
            return l;
        }

        /// <summary>Title text: white / coloured with the ink stroke and a hard drop shadow (the web's -webkit-text-stroke + text-shadow).</summary>
        public static Label Title(string text, float px, Color color, float stroke = 0.1f, float shadow = 0.07f, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var l = Txt(text, px, color, stroke, align);
            if (shadow > 0f) l.style.textShadow = new TextShadow { offset = new Vector2(0f, shadow * px), blurRadius = 0f, color = Ink };
            return l;
        }

        public static T Absolute<T>(this T e, float l, float t, float r, float b) where T : VisualElement
        {
            e.style.position = Position.Absolute; e.style.left = l; e.style.top = t; e.style.right = r; e.style.bottom = b; return e;
        }
        public static T Inset<T>(this T e) where T : VisualElement => e.Absolute(0, 0, 0, 0);

        // ------------------------------------------------------------------ focusables
        public static NavInfo Info(VisualElement e) { return e.userData as NavInfo; }

        /// <summary>Make `e` focusable by MenuNav (class "nav" + NavInfo + hover-to-focus + ring).</summary>
        public static T MakeNav<T>(this T e, string key, Action action, string sfx = "ui_select", Action<int> adjust = null) where T : VisualElement
        {
            e.AddToClassList("nav"); e.focusable = true; e.tabIndex = -1;
            e.userData = new NavInfo { key = key, action = action, sfx = sfx, adjust = adjust };
            e.RegisterCallback<PointerEnterEvent>(ev => { if (ev.pointerType == PointerType.mouse || ev.pointerType == PointerType.pen) MenuNav.I?.HoverFocus(e); });
            e.RegisterCallback<FocusInEvent>(ev => { var ni = e.userData as NavInfo; if (ni != null && ni.onFocus != null) ni.onFocus(); });
            return e;
        }

        public static T Default<T>(this T e) where T : VisualElement { var n = Info(e); if (n != null) n.isDefault = true; return e; }

        /// <summary>The white + ink outline that shows around the focused element (the web's box-shadow rings).</summary>
        public static void AddRing(VisualElement e, float radius, float w1, float w2, Color c1)
        {
            var a = Div("ring-a"); a.style.position = Position.Absolute; a.style.left = -w1; a.style.top = -w1; a.style.right = -w1; a.style.bottom = -w1;
            a.Border(w1, c1, radius + w1);
            var b = Div("ring-b"); b.style.position = Position.Absolute; b.style.left = -(w1 + w2); b.style.top = -(w1 + w2); b.style.right = -(w1 + w2); b.style.bottom = -(w1 + w2);
            b.Border(w2, Ink, radius + w1 + w2);
            e.Insert(0, b); e.Insert(1, a);
        }

        static void PlainButton(Button b)
        {
            b.text = ""; var s = b.style;
            s.marginTop = 0; s.marginBottom = 0; s.marginLeft = 0; s.marginRight = 0; s.paddingTop = 0; s.paddingBottom = 0; s.paddingLeft = 0; s.paddingRight = 0;
            s.borderTopWidth = 0; s.borderBottomWidth = 0; s.borderLeftWidth = 0; s.borderRightWidth = 0;
            s.backgroundColor = Clear; s.minHeight = StyleKeyword.Null; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.Center;
            s.unityTextAlign = TextAnchor.MiddleCenter; s.backgroundImage = StyleKeyword.None;
        }

        /// <summary>Chunky rounded button. font = px size; kind adds the class (.mbtn). Children: optional icon + label.</summary>
        public static Button Btn(string text, Color bg, float font, Action onClick, string key = null, VisualElement icon = null, string sfx = "ui_select", float? tilt = null)
        {
            var b = new Button(); PlainButton(b); b.AddToClassList("mbtn");
            var s = b.style;
            s.backgroundColor = bg;
            b.Border(font * 0.14f, Ink, font * 0.62f); s.borderBottomWidth = font * (0.14f + 0.17f);
            b.Pad(font * 0.3f, font * 0.85f, font * 0.42f - 0.17f * font * 0f, font * 0.85f);
            if (MinTouch > 0f) s.minHeight = MinTouch;
            if (icon != null) { icon.style.marginRight = font * 0.4f; b.Add(icon); }
            if (!string.IsNullOrEmpty(text)) b.Add(Txt(text, font, Ink, 0f));
            b.MakeNav(key, onClick, sfx);
            b.clicked += () => Info(b).Fire();
            AddRing(b, font * 0.62f, 4.5f, 3.5f, White);
            if (tilt.HasValue) b.Tilt(tilt.Value);
            return b;
        }

        /// <summary>Icon-only / small label buttons use the same look; this returns the label so callers can update the text later.</summary>
        public static Label BtnLabel(Button b) { return b.Q<Label>(); }

        /// <summary>A card: paper background, thick ink border + hard bottom shadow, focus ring. Content is added by the caller.</summary>
        public static Button Card(string key, Action onClick, float radius = 16f, float pad = 11.2f, string cls = "card", string sfx = "ui_select")
        {
            var c = new Button(); PlainButton(c); c.AddToClassList(cls); if (cls != "card") c.AddToClassList("card");
            var s = c.style; s.flexDirection = FlexDirection.Column; s.alignItems = Align.Stretch; s.justifyContent = Justify.FlexStart;
            s.backgroundColor = Paper; c.Border(3.2f, Ink, radius); s.borderBottomWidth = 3.2f + 4.5f;
            c.Pad(pad, pad, pad, pad);
            c.MakeNav(key, onClick, sfx);
            c.clicked += () => Info(c).Fire();
            AddRing(c, radius, 4.8f, 3.5f, Sun);
            return c;
        }

        public static VisualElement Panel(float radius = 17.6f)
        {
            var p = Div(); p.style.backgroundColor = Paper; p.Border(3.5f, Ink, radius); p.style.borderBottomWidth = 3.5f + 4.8f;
            p.pickingMode = PickingMode.Position;
            return p;
        }

        public static VisualElement Chip(string text, Color dot, float font = 13.6f, bool gold = false, bool good = false)
        {
            var c = Row(); c.style.alignSelf = Align.FlexStart;
            c.style.backgroundColor = gold ? Sun : good ? Hex.Srgb(0xc6f5dc) : White; c.Border(font * 0.14f, Ink, 40f);
            c.Pad(font * 0.1f, font * 0.7f, font * 0.18f + 1f, font * 0.7f);
            if (!gold && !good) { var d = Div(); d.style.width = font * 0.7f; d.style.height = font * 0.7f; d.style.backgroundColor = dot; d.Border(font * 0.1f, Ink, font); d.style.marginRight = font * 0.4f; c.Add(d); }
            c.Add(Txt(text, font, Ink));
            return c;
        }

        public static VisualElement CoinDot(float size)
        {
            var d = Div("coin-i"); d.style.width = size; d.style.height = size; d.style.flexShrink = 0f; d.style.backgroundColor = Hex.Srgb(0xffc72c); d.Border(Mathf.Max(1.5f, size * 0.13f), Ink, size);
            var hi = Div(); hi.style.position = Position.Absolute; hi.style.left = size * 0.18f; hi.style.top = size * 0.14f; hi.style.width = size * 0.3f; hi.style.height = size * 0.22f;
            hi.style.backgroundColor = Hex.Srgb(0xfff3a0); hi.Radius(size); d.Add(hi);
            return d;
        }

        public static Label Num(string text, float px, Color color, TextAnchor a = TextAnchor.MiddleRight)
        {
            var l = Txt(text, px, color, 0f, a); return l;
        }

        /// <summary>Little key cap (kbd) for the hint bar.</summary>
        public static VisualElement Kbd(string text, bool wide = false, Color? bg = null, float font = 13f, bool pad = false)
        {
            var k = Row(0, Align.Center, Justify.Center); k.style.minWidth = font * (wide ? 2.6f : 1.7f) * 0.95f; k.style.height = font * 1.25f;
            k.style.backgroundColor = bg ?? (pad ? Hex.Srgb(0xd6dfe9) : Paper); k.Border(font * 0.13f, Ink, pad ? font : font * 0.42f); k.style.borderBottomWidth = font * 0.26f;
            k.style.marginLeft = 1f; k.style.marginRight = 1f; k.style.paddingLeft = font * 0.4f; k.style.paddingRight = font * 0.4f;
            k.Add(Txt(text, font * 0.9f, Ink));
            return k;
        }

        public static VisualElement KbdArrow(int dir, float font = 13f)
        {
            var k = Kbd("", false, null, font); k.Clear();
            var ic = new SvgIcon(Icons.ArrowKey).Box(font * 0.9f, font * 0.9f);
            ic.style.rotate = new Rotate(Angle.Degrees(dir == 0 ? 0f : dir == 1 ? 90f : dir == 2 ? 180f : -90f));   // 0 left, 1 up, 2 right, 3 down
            k.Add(ic); return k;
        }

        // ------------------------------------------------------------------ small widgets
        /// <summary>Segmented stat bar: label, bar with base + bonus (striped yellow), value.</summary>
        public sealed class StatBarView : VisualElement
        {
            readonly VisualElement baseF, upF; readonly Label val; readonly VisualElement bar;
            public StatBarView(string label, float font)
            {
                pickingMode = PickingMode.Ignore; style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center;
                var l = Txt(label, font, Ink2, 0f, TextAnchor.MiddleLeft); l.style.width = font * 5.2f; Add(l);
                bar = Div(); bar.style.flexGrow = 1f; bar.style.height = font; bar.style.marginLeft = font * 0.6f; bar.style.marginRight = font * 0.6f;
                bar.style.backgroundColor = Hex.Srgb(0xd9d2bd); bar.Border(font * 0.14f, Ink, font); bar.style.overflow = Overflow.Hidden;
                baseF = Div(); baseF.style.position = Position.Absolute; baseF.style.top = 0; baseF.style.bottom = 0; baseF.style.left = 0; baseF.style.backgroundColor = Sea;
                var hi = Div(); hi.style.position = Position.Absolute; hi.style.left = 0; hi.style.right = 0; hi.style.top = 0; hi.style.height = new StyleLength(new Length(35f, LengthUnit.Percent)); hi.style.backgroundColor = new Color(1, 1, 1, 0.28f); baseF.Add(hi);
                upF = Div(); upF.style.position = Position.Absolute; upF.style.top = 0; upF.style.bottom = 0; upF.style.backgroundColor = Hex.Srgb(0xffb703);
                bar.Add(baseF); bar.Add(upF);
                for (int i = 1; i < 10; i++) { var t = Div(); t.style.position = Position.Absolute; t.style.top = 0; t.style.bottom = 0; t.style.width = Mathf.Max(1f, font * 0.1f); t.style.left = new StyleLength(new Length(i * 10f, LengthUnit.Percent)); t.style.backgroundColor = new Color(Ink.r, Ink.g, Ink.b, 0.55f); bar.Add(t); }
                Add(bar);
                val = Txt("", font, Ink, 0f, TextAnchor.MiddleRight); val.style.width = font * 2.4f; Add(val);
            }
            public void Set(float v, float bonus = 0f)
            {
                baseF.style.width = new StyleLength(new Length(Mathf.Min(100f, v * 10f), LengthUnit.Percent));
                upF.style.left = new StyleLength(new Length(Mathf.Min(100f, v * 10f), LengthUnit.Percent));
                upF.style.width = new StyleLength(new Length(Mathf.Max(0f, Mathf.Min(100f - v * 10f, bonus * 10f)), LengthUnit.Percent));
                float t = v + bonus; val.text = (Mathf.Abs(t - Mathf.Round(t)) > 1e-3f) ? t.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : Mathf.RoundToInt(t).ToString();
                val.style.color = bonus > 0f ? Gold : Ink;
            }
        }

        public static StatBarView StatBar(string label, float v, float bonus, float font = 15.2f) { var s = new StatBarView(label, font); s.Set(v, bonus); return s; }

        /// <summary>The coin pill of the headers (updates itself when the save's coins change; bumps).</summary>
        public static VisualElement CoinPill(ScreenCtx ctx, float font = 23.2f)
        {
            var el = Row(); el.pickingMode = PickingMode.Position; el.style.backgroundColor = Paper; el.Border(font * 0.14f, Ink, 40f); el.style.borderBottomWidth = font * 0.3f;
            el.Pad(font * 0.18f, font * 0.8f, font * 0.26f, font * 0.55f); el.Tilt(2f);
            var dot = CoinDot(font); dot.style.marginRight = font * 0.45f; el.Add(dot);
            var n = Txt(Fmt.Coins(Save.Instance.coins), font, Ink); el.Add(n);
            if (ctx != null) ctx.On("coins", d => { n.text = Fmt.Coins(d.total); Anim.Bump(el, 0.45f, 1.3f); });
            if (ctx != null) ctx.On("save", d => { if (d.name == "reset") n.text = Fmt.Coins(Save.Instance.coins); });
            return el;
        }

        /// <summary>A row of exclusive pill buttons (quality, difficulty...). onPick(value) is called on click; Set(value) updates the look in place.</summary>
        public sealed class PillRow : VisualElement
        {
            readonly List<Button> pills = new List<Button>(); readonly List<string> vals = new List<string>(); readonly List<Label> labels = new List<Label>();
            readonly Func<string, Color?> selColor; public string current; readonly float font;
            public PillRow(string keyPrefix, (string val, string label)[] items, string current, Action<string> onPick, float font, Func<string, Color?> selColor, bool equalWidth = false)
            {
                this.selColor = selColor; this.current = current; this.font = font; pickingMode = PickingMode.Ignore;
                style.flexDirection = FlexDirection.Row; style.flexWrap = equalWidth ? Wrap.NoWrap : Wrap.Wrap; style.alignItems = Align.Center; style.flexShrink = 0f;
                foreach (var it in items)
                {
                    string val = it.val; var b = new Button(); PlainButton(b); b.AddToClassList("pill");
                    b.Border(font * 0.14f, Ink, 40f); b.style.borderBottomWidth = font * 0.28f; b.Pad(font * 0.2f, font * 0.95f, font * 0.3f, font * 0.95f);
                    if (MinTouch > 0f) b.style.minHeight = MinTouch;
                    b.style.marginRight = font * 0.5f; b.style.marginBottom = font * 0.3f; b.style.flexShrink = 0f;
                    if (equalWidth) { b.style.flexGrow = 1f; b.style.flexBasis = 0f; b.style.paddingLeft = font * 0.3f; b.style.paddingRight = font * 0.3f; }
                    var lab = Txt(it.label, font, Ink); b.Add(lab); labels.Add(lab);
                    b.MakeNav(keyPrefix + "-" + val, () => { Set(val); onPick(val); }, "ui_select");
                    b.clicked += () => Info(b).Fire();
                    AddRing(b, font * 1.4f, font * 0.15f, font * 0.15f, White);
                    pills.Add(b); vals.Add(val); Add(b);
                }
                Set(current);
            }
            public void Set(string val)
            {
                current = val;
                for (int i = 0; i < pills.Count; i++)
                {
                    bool on = vals[i] == val; var sc = selColor != null ? selColor(vals[i]) : null; Color bg = on ? (sc ?? Sun) : Paper;
                    pills[i].style.backgroundColor = bg;
                    labels[i].style.color = Ink;
                    var ni = Info(pills[i]); if (ni != null) ni.selected = on;
                }
            }
        }

        public static PillRow Pills(string keyPrefix, (string val, string label)[] items, string current, Action<string> onPick, float font = 16f, Func<string, Color?> selColor = null, bool equalWidth = false)
        { return new PillRow(keyPrefix, items, current, onPick, font, selColor, equalWidth); }

        public static Button Tab(string key, string label, string iconSvg, bool selected, Action onClick, float font = 19.2f)
        {
            var b = new Button(); PlainButton(b); b.AddToClassList("tab");
            b.style.backgroundColor = selected ? Sun : Hex.Srgb(0xe6dcc0); b.Border(font * 0.14f, Ink, font); b.style.borderBottomLeftRadius = font * 0.4f; b.style.borderBottomRightRadius = font * 0.4f;
            b.style.borderBottomWidth = font * 0.28f; b.Pad(font * 0.18f, font * 0.9f, font * 0.28f, font * 0.6f);
            if (MinTouch > 0f) b.style.minHeight = MinTouch;
            if (iconSvg != null) { var ic = new SvgIcon(iconSvg).Box(font * 1.3f, font * 1.3f); ic.style.marginRight = font * 0.45f; b.Add(ic); }
            b.Add(Txt(label, font, selected ? Ink : Ink2));
            b.MakeNav(key, onClick, "ui_select"); b.clicked += () => Info(b).Fire(); Info(b).selected = selected;
            AddRing(b, font, font * 0.15f, font * 0.15f, White);
            return b;
        }

        /// <summary>Round arrow button of the stepper.</summary>
        public static Button StepBtn(bool right, Action onClick, float font)
        {
            var b = new Button(); PlainButton(b); b.AddToClassList("step-b");
            float sz = Mathf.Max(font * 1.5f, MinTouch > 0f ? MinTouch * 0.75f : 0f);
            b.style.width = sz; b.style.height = sz; b.style.backgroundColor = Sea; b.Border(font * 0.12f, Ink, sz); b.style.borderBottomWidth = font * 0.22f;
            var ic = new SvgIcon(right ? Icons.ArrowRWhite : Icons.ArrowLWhite).Box(sz * 0.55f, sz * 0.55f); b.Add(ic);
            b.clicked += () => { MK.Sfx("ui_move", 0.5f); onClick(); };
            return b;
        }

        // ------------------------------------------------------------------ slider
        public sealed class SliderView : VisualElement
        {
            readonly VisualElement fill, knob, track; readonly Label txt; float v, step; readonly Action<float> onInput; bool drag;
            public SliderView(float value, float step, Action<float> onInput, float font, string key)
            {
                this.step = step; this.onInput = onInput; v = value;
                style.flexDirection = FlexDirection.Row; style.alignItems = Align.Center; style.minWidth = font * 12f; style.flexGrow = 1f;
                style.paddingTop = font * 0.45f; style.paddingBottom = font * 0.45f; style.paddingLeft = font * 0.5f; style.paddingRight = font * 0.5f; this.Radius(font);
                if (MinTouch > 0f) style.minHeight = MinTouch;
                track = Div("slider-track"); track.style.flexGrow = 1f; track.style.height = font; track.style.backgroundColor = Hex.Srgb(0xd9d2bd); track.Border(font * 0.14f, Ink, font);
                track.style.marginLeft = font * 0.85f; track.style.marginRight = font * 0.85f;
                track.pickingMode = PickingMode.Ignore;
                fill = Div(); fill.style.position = Position.Absolute; fill.style.left = 0; fill.style.top = 0; fill.style.bottom = 0; fill.style.backgroundColor = Sea; fill.Radius(font);
                knob = Div("slider-knob"); knob.style.position = Position.Absolute; knob.style.width = font * 1.7f; knob.style.height = font * 1.7f; knob.style.marginLeft = -font * 0.85f; knob.style.marginTop = -font * 0.85f; knob.style.top = new StyleLength(new Length(50f, LengthUnit.Percent));
                knob.style.backgroundColor = Sun; knob.Border(font * 0.15f, Ink, font * 2f); knob.style.borderBottomWidth = font * 0.27f;
                track.Add(fill); track.Add(knob); Add(track);
                txt = Txt("", font, Ink, 0f, TextAnchor.MiddleRight); txt.style.width = font * 2.2f; Add(txt);
                this.MakeNav(key, null, "none", d => Nudge(d)); AddToClassList("slider"); pickingMode = PickingMode.Position;
                AddRing(this, font, font * 0.17f, font * 0.17f, Sun);
                RegisterCallback<PointerDownEvent>(e => { drag = true; this.CapturePointer(e.pointerId); Focus(); FromPointer(e.localPosition.x); e.StopPropagation(); });
                RegisterCallback<PointerMoveEvent>(e => { if (drag && this.HasPointerCapture(e.pointerId)) FromPointer(e.localPosition.x); });
                RegisterCallback<PointerUpEvent>(e => { drag = false; if (this.HasPointerCapture(e.pointerId)) this.ReleasePointer(e.pointerId); });
                RegisterCallback<PointerCaptureOutEvent>(e => drag = false);
                Paint();
            }
            void FromPointer(float localX)
            {
                var r = track.worldBound; var me = this.worldBound; float x0 = r.x - me.x, w = r.width;
                if (w < 2f) return; Set((localX - x0) / w);
            }
            void Paint()
            {
                fill.style.width = new StyleLength(new Length(v * 100f, LengthUnit.Percent));
                knob.style.left = new StyleLength(new Length(v * 100f, LengthUnit.Percent));
                txt.text = Mathf.RoundToInt(v * 100f).ToString();
            }
            public void Nudge(int d) { Set(v + d * step); }
            public void Set(float nv, bool user = true)
            {
                nv = Mathf.Clamp01(Mathf.Round(nv / step) * step);
                if (Mathf.Approximately(nv, v)) return;
                v = nv; Paint();
                if (user) { if (onInput != null) onInput(v); MK.Sfx("ui_move", 0.4f, 0.8f + v * 0.6f); }
            }
            public void SetValue(float nv) { v = nv; Paint(); }
        }

        // ------------------------------------------------------------------ misc
        public static string Cap(string s) { return string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        /// <summary>Scroll a ScrollView so `el` is visible (when it is inside one).</summary>
        public static void ScrollIntoView(VisualElement el)
        {
            for (var p = el.parent; p != null; p = p.parent)
            {
                var sv = p as ScrollView;
                if (sv != null) { sv.ScrollTo(el); return; }
            }
        }

        public static ScrollView Scroll(float padding)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.horizontalScrollerVisibility = ScrollerVisibility.Hidden; sv.verticalScrollerVisibility = ScrollerVisibility.Auto;
            sv.touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic; sv.scrollDecelerationRate = 0.135f; sv.elasticity = 0.1f;
            sv.mouseWheelScrollSize = 80f;
            sv.contentContainer.style.paddingTop = padding; sv.contentContainer.style.paddingBottom = padding; sv.contentContainer.style.paddingLeft = padding; sv.contentContainer.style.paddingRight = padding;
            sv.style.flexGrow = 1f; sv.style.flexShrink = 1f; sv.style.minHeight = 0f;
            sv.verticalScroller.style.width = 8f;
            return sv;
        }
    }

    public static class Fmt
    {
        public static string Coins(int n) { return Mathf.FloorToInt(n).ToString("N0", System.Globalization.CultureInfo.InvariantCulture); }
        public static string Time(float t)
        {
            if (t < 0f || float.IsNaN(t) || float.IsInfinity(t)) return "--:--.--";
            return Ui.ClockText(t);
        }
        public static string Time(double? t) { return t.HasValue ? Time((float)t.Value) : "--:--.--"; }
        public static string Delta(float d) { return (d >= 0f ? "+" : "-") + Mathf.Abs(d).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture); }
        public static readonly string[] Ord = { "1st", "2nd", "3rd", "4th", "5th", "6th", "7th", "8th" };
        public static string OrdOf(int pos) { return pos >= 1 && pos <= 8 ? Ord[pos - 1] : pos + "th"; }
    }
}
