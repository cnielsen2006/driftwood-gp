// ScaledLayer (resolution independence + safe area), Anim (tweens with the web's bouncy easing) and MenuFont (the one place the font is set).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace DriftwoodGP.Menus
{
    /// <summary>
    /// A full-size layer inside `parent` holding a logical canvas where 1em = 16 px, exactly like the web menus at a 16 px root size
    /// (--u: clamp(9px, min(1.25vw, 2.22vh), 64px)). The canvas is laid out at logical size and scaled to the real panel, so every screen keeps
    /// its proportions from 800x450 to 4K and on 20:9 phones. The screen safe area (notches) is respected.
    /// </summary>
    public sealed class ScaledLayer
    {
        public readonly VisualElement root, content;
        public float scale = 1f;            // panel px per logical px
        public Vector2 logicalSize;         // size of `content` in logical px
        public bool portrait;
        public event Action Changed;
        readonly bool safe; float lastW = -1f, lastH = -1f;

        public ScaledLayer(VisualElement parent, string name, bool safeArea = true)
        {
            safe = safeArea;
            root = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            root.style.position = Position.Absolute; root.style.left = 0; root.style.top = 0; root.style.right = 0; root.style.bottom = 0;
            content = new VisualElement { name = name + "-canvas", pickingMode = PickingMode.Ignore };
            content.style.position = Position.Absolute; content.style.left = 0; content.style.top = 0;
            content.style.transformOrigin = new TransformOrigin(0f, 0f);
            root.Add(content);
            parent.Add(root);
            root.RegisterCallback<GeometryChangedEvent>(e => Relayout());
            Relayout(parent.resolvedStyle.width, parent.resolvedStyle.height);
        }

        public void Relayout() { Relayout(root.resolvedStyle.width, root.resolvedStyle.height); }

        public void Relayout(float pw, float ph)
        {
            if (float.IsNaN(pw) || float.IsNaN(ph) || pw < 2f || ph < 2f) return;
            if (Mathf.Approximately(pw, lastW) && Mathf.Approximately(ph, lastH)) return;
            lastW = pw; lastH = ph;
            float l = 0, t = 0, r = 0, b = 0;
            if (safe)
            {
                var sa = MenuSystem.SafeAreaPx(); float sw = Mathf.Max(1f, Screen.width), sh = Mathf.Max(1f, Screen.height);
                l = sa.xMin / sw * pw; r = (sw - sa.xMax) / sw * pw; t = (sh - sa.yMax) / sh * ph; b = sa.yMin / sh * ph;
                l = Mathf.Max(0f, l); r = Mathf.Max(0f, r); t = Mathf.Max(0f, t); b = Mathf.Max(0f, b);
            }
            float iw = pw - l - r, ih = ph - t - b;
            portrait = ih > iw;
            float u = portrait ? Mathf.Clamp(0.034f * iw, 10f, 26f) : Mathf.Clamp(Mathf.Min(0.0125f * iw, 0.0222f * ih), 9f, 64f);
            scale = u / MK.U;
            content.style.left = l; content.style.top = t;
            content.style.width = iw / scale; content.style.height = ih / scale;
            content.style.scale = new Scale(new Vector3(scale, scale, 1f));
            logicalSize = new Vector2(iw / scale, ih / scale);
            // 48 dp touch targets, in logical px: dp -> screen px -> panel px -> logical px
            float dpi = Screen.dpi > 1f ? Screen.dpi : (Application.isMobilePlatform ? 420f : 96f);
            float screenPerPanel = Screen.width / pw;
            float minPx = 48f * (dpi / 160f);
            MK.MinTouch = MK.TouchUi ? minPx / Mathf.Max(0.01f, screenPerPanel) / scale : 0f;
            if (Changed != null) Changed();
        }

        public void Remove() { root.RemoveFromHierarchy(); }
    }

    // ----------------------------------------------------------------------------------------------------------------------------------------
    public sealed class Tween
    {
        public float delay, dur = 0.5f, t; public Func<float, float> ease; public Action<float> apply; public Action done; public bool dead;
        public void Cancel() { dead = true; }
    }

    public static class Anim
    {
        static readonly List<Tween> list = new List<Tween>();
        public static readonly Func<float, float> BackOut = Bezier(0.2f, 1.6f, 0.4f, 1f);
        public static readonly Func<float, float> OutCubic = x => 1f - Mathf.Pow(1f - x, 3f);
        public static readonly Func<float, float> Linear = x => x;

        /// <summary>CSS cubic-bezier(x1, y1, x2, y2) easing.</summary>
        public static Func<float, float> Bezier(float x1, float y1, float x2, float y2)
        {
            return x =>
            {
                if (x <= 0f) return 0f; if (x >= 1f) return 1f;
                float lo = 0f, hi = 1f, tt = x;
                for (int i = 0; i < 24; i++)
                {
                    float cx = 3f * (1 - tt) * (1 - tt) * tt * x1 + 3f * (1 - tt) * tt * tt * x2 + tt * tt * tt;
                    if (Mathf.Abs(cx - x) < 1e-4f) break;
                    if (cx < x) lo = tt; else hi = tt; tt = (lo + hi) * 0.5f;
                }
                return 3f * (1 - tt) * (1 - tt) * tt * y1 + 3f * (1 - tt) * tt * tt * y2 + tt * tt * tt;
            };
        }

        public static Tween Add(float dur, Action<float> apply, float delay = 0f, Func<float, float> ease = null, Action done = null)
        {
            var t = new Tween { dur = Mathf.Max(0.0001f, dur), delay = delay, apply = apply, ease = ease ?? OutCubic, done = done };
            list.Add(t); return t;
        }

        public static void Tick(float dt)
        {
            for (int i = 0; i < list.Count; i++)
            {
                var t = list[i]; if (t.dead) continue;
                float step = dt;
                if (t.delay > 0f) { t.delay -= dt; if (t.delay > 0f) continue; step = -t.delay; t.delay = 0f; }
                t.t += Mathf.Max(step, 0f) / t.dur;
                float k = Mathf.Clamp01(t.t);
                try { t.apply(t.ease(k)); } catch (Exception e) { Debug.LogError("tween failed: " + e); t.dead = true; }
                if (t.t >= 1f) { t.dead = true; try { if (t.done != null) t.done(); } catch (Exception e) { Debug.LogError("tween done failed: " + e); } }
            }
            list.RemoveAll(t => t.dead);
        }

        public static void Clear() { list.Clear(); }

        /// <summary>The web's popIn: from translateY(1.2em) scale(.7) rotate(-4deg) opacity 0 to rest, bouncy, staggered by index * 55 ms.</summary>
        public static void Pop(VisualElement el, int index, float dur = 0.5f)
        {
            float tilt = MK.TiltOf(el);
            el.style.opacity = 0f;
            Anim.Add(dur, k =>
            {
                float e = k;                       // eased already (BackOut)
                el.style.opacity = Mathf.Clamp01(k * 3f);
                el.style.translate = new Translate(0f, 19.2f * (1f - e));
                float s = Mathf.LerpUnclamped(0.7f, 1f, e); el.style.scale = new Scale(new Vector3(s, s, 1f));
                el.style.rotate = new Rotate(Angle.Degrees(tilt + -4f * (1f - e)));
            }, 0.055f * index, BackOut, () =>
            {
                el.style.opacity = StyleKeyword.Null; el.style.translate = StyleKeyword.Null; el.style.scale = StyleKeyword.Null; el.style.rotate = StyleKeyword.Null;
            });
            // hidden until its turn comes (the first apply runs after the delay)
        }

        /// <summary>Scale pulse (coin pill bump, position pop).</summary>
        public static void Bump(VisualElement el, float dur, float from)
        {
            float tilt = MK.TiltOf(el);
            Anim.Add(dur, k => { float s = Mathf.LerpUnclamped(from, 1f, k); el.style.scale = new Scale(new Vector3(s, s, 1f)); }, 0f, BackOut, () => el.style.scale = StyleKeyword.Null);
        }

        /// <summary>Horizontal shake (refused action).</summary>
        public static void Shake(VisualElement el)
        {
            Anim.Add(0.35f, k => { float x = Mathf.Sin(k * Mathf.PI * 5f) * (1f - k) * 6f; el.style.translate = new Translate(x, 0f); }, 0f, Linear, () => el.style.translate = StyleKeyword.Null);
        }
    }

    // ----------------------------------------------------------------------------------------------------------------------------------------
    /// <summary>
    /// The one place the menu font is chosen. Another agent adds a rounded bold font asset under Assets/Fonts; this looks for it (a Font or a TextCore
    /// FontAsset, in any Resources folder, or - in the editor - under Assets/Fonts) and sets it on the panel root, so every label (HUD included)
    /// inherits it. Nothing found = Unity's default font (all layouts are built to survive a wider / narrower font). To wire it explicitly call
    /// MenuFont.Use(font) / MenuFont.Use(fontAsset) before the game boots, or assign MenuFont.Provider.
    /// </summary>
    public static class MenuFont
    {
        public static Func<StyleFontDefinition?> Provider;
        static StyleFontDefinition? chosen; static bool resolved;

        public static void Use(Font f) { chosen = new StyleFontDefinition(FontDefinition.FromFont(f)); resolved = true; }
        public static void Use(UnityEngine.TextCore.Text.FontAsset f) { chosen = new StyleFontDefinition(FontDefinition.FromSDFFont(f)); resolved = true; }

        static StyleFontDefinition? Resolve()
        {
            if (Provider != null) { var p = Provider(); if (p.HasValue) return p; }
            try
            {
                var fa = Resources.LoadAll<UnityEngine.TextCore.Text.FontAsset>(""); if (fa != null && fa.Length > 0) return new StyleFontDefinition(FontDefinition.FromSDFFont(fa[0]));
                var fn = Resources.LoadAll<Font>(""); if (fn != null && fn.Length > 0) return new StyleFontDefinition(FontDefinition.FromFont(fn[0]));
#if UNITY_EDITOR
                var guids = UnityEditor.AssetDatabase.FindAssets("t:FontAsset", new[] { "Assets/Fonts" });
                if (guids.Length > 0) { var a = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.TextCore.Text.FontAsset>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0])); if (a != null) return new StyleFontDefinition(FontDefinition.FromSDFFont(a)); }
                guids = UnityEditor.AssetDatabase.FindAssets("t:Font", new[] { "Assets/Fonts" });
                if (guids.Length > 0) { var f = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0])); if (f != null) return new StyleFontDefinition(FontDefinition.FromFont(f)); }
#endif
            }
            catch (Exception e) { Debug.LogWarning("menu font lookup failed: " + e.Message); }
            return null;
        }

        /// <summary>Set the font on the root (inherited by everything below). Safe to call repeatedly.</summary>
        public static void Apply(VisualElement root)
        {
            if (!resolved) { chosen = Resolve(); resolved = true; }
            if (chosen.HasValue) root.style.unityFontDefinition = chosen.Value;
        }
    }
}
