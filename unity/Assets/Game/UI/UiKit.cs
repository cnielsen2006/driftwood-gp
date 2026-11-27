// UI Toolkit helpers: the sticker look of styles/ui.css (paper cards, thick ink borders, bold outlined text) built in code.
// Font: every element inherits Baloo 2 ExtraBold (the web's rounded heavy display face) from Assets/Settings/DriftwoodTheme.tss, so the text helpers keep the
// regular font STYLE (no synthetic bold on top of an already heavy face).
// Panel units are CSS-like px at the 1280x720 reference resolution (PanelSettings scales with the screen).
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.UI
{
    public static class Ui
    {
        public static readonly Color Ink = Hex.Srgb(0x10243a), Paper = Hex.Srgb(0xfff7e0), Sun = Hex.Srgb(0xffd60a), Coral = Hex.Srgb(0xff5a4f), Sea = Hex.Srgb(0x16b8d9),
            Muted = Hex.Srgb(0x3b5675), Leaf = Hex.Srgb(0x1d8f5b), White = Color.white, Clear = new Color(0, 0, 0, 0);

        public static VisualElement Box(string name = null)
        {
            var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            return e;
        }

        public static T Abs<T>(this T e, float? left = null, float? top = null, float? right = null, float? bottom = null) where T : VisualElement
        {
            e.style.position = Position.Absolute;
            if (left.HasValue) e.style.left = left.Value; if (top.HasValue) e.style.top = top.Value;
            if (right.HasValue) e.style.right = right.Value; if (bottom.HasValue) e.style.bottom = bottom.Value;
            return e;
        }

        public static T Size<T>(this T e, float w, float h) where T : VisualElement { e.style.width = w; e.style.height = h; return e; }

        public static T Border<T>(this T e, float width, Color c, float radius = 0f) where T : VisualElement
        {
            e.style.borderTopWidth = width; e.style.borderRightWidth = width; e.style.borderBottomWidth = width; e.style.borderLeftWidth = width;
            e.style.borderTopColor = c; e.style.borderRightColor = c; e.style.borderBottomColor = c; e.style.borderLeftColor = c;
            e.style.borderTopLeftRadius = radius; e.style.borderTopRightRadius = radius; e.style.borderBottomLeftRadius = radius; e.style.borderBottomRightRadius = radius;
            return e;
        }

        public static T Pad<T>(this T e, float t, float r, float b, float l) where T : VisualElement
        {
            e.style.paddingTop = t; e.style.paddingRight = r; e.style.paddingBottom = b; e.style.paddingLeft = l; return e;
        }

        public static T Rot<T>(this T e, float deg) where T : VisualElement { e.style.rotate = new Rotate(new Angle(deg, AngleUnit.Degree)); return e; }
        public static T Scl<T>(this T e, float s) where T : VisualElement { e.style.scale = new Scale(new Vector3(s, s, 1f)); return e; }

        /// <summary>Paper card with thick ink border and a darker, thicker bottom edge standing in for the CSS 0 5px 0 ink shadow.</summary>
        public static VisualElement Sticker(float radius = 18f, float border = 4f)
        {
            var e = Box();
            e.style.backgroundColor = Paper;
            e.Border(border, Ink, radius);
            e.style.borderBottomWidth = border + 4f;
            return e;
        }

        public static Label Text(string text, float size, Color color, bool bold = true, float outline = 0f, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.color = color; l.style.unityTextAlign = align;
            l.style.unityFontStyleAndWeight = FontStyle.Normal;        // `bold` is kept for API compatibility: the theme font is already ExtraBold
            l.style.whiteSpace = WhiteSpace.NoWrap; l.style.marginTop = 0; l.style.marginBottom = 0; l.style.marginLeft = 0; l.style.marginRight = 0;
            l.style.paddingTop = 0; l.style.paddingBottom = 0; l.style.paddingLeft = 0; l.style.paddingRight = 0;
            if (outline > 0f) { l.style.unityTextOutlineWidth = outline; l.style.unityTextOutlineColor = Ink; }
            return l;
        }

        /// <summary>Chunky rounded button (clickable; also reachable with keyboard / gamepad through the screens).</summary>
        public static Button Btn(string text, Color bg, float size = 24f, System.Action onClick = null)
        {
            var b = new Button(() => { GameAudio.Sfx("ui_select", 0.8f, 0f, 1f); if (onClick != null) onClick(); }) { text = text };
            b.style.backgroundColor = bg; b.style.color = Color.white; b.style.fontSize = size; b.style.unityFontStyleAndWeight = FontStyle.Normal;
            b.Border(4f, Ink, 16f); b.style.borderBottomWidth = 10f;
            b.Pad(4f, 26f, 8f, 26f); b.style.marginTop = 6f; b.style.marginBottom = 6f; b.style.marginLeft = 0; b.style.marginRight = 0;
            b.style.unityTextOutlineWidth = 1.5f; b.style.unityTextOutlineColor = Ink;
            b.style.minWidth = 220f;
            return b;
        }

        public static string ClockText(float t)
        {
            if (t < 0f) return "--:--.--";
            int m = Mathf.FloorToInt(t / 60f); float s = t - m * 60f;
            return m + ":" + (s < 10f ? "0" : "") + s.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        }
        public static readonly string[] Ord = { "1ST", "2ND", "3RD", "4TH", "5TH", "6TH", "7TH", "8TH" };
        public static string OrdText(int pos) { return pos >= 1 && pos <= Ord.Length ? Ord[pos - 1] : pos + "TH"; }
    }
}
