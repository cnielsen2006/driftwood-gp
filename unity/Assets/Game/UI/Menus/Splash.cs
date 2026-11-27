// Splash screen: shown once at start-up in place of Unity's own splash (disabled in ProjectSetup). A retro sunset over the sea: the sun rises, the
// kart drives in on a streak of speed lines, the DRIFTWOOD GRAND PRIX logo pops in letter by letter, then everything fades into the title screen
// that is already built underneath. Any key / click / tap / pad button skips it. Everything is drawn from UI elements and two generated gradients.
//   var splash = new Splash(parentRoot); each frame: splash.Tick(dt); when splash.done the overlay has removed itself.
// Launch options: -noSplash skips it (it is also skipped in batch mode and for scripted / screenshot / autostart runs), -splash forces it.
using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using DriftwoodGP.UI;

namespace DriftwoodGP.Menus
{
    public sealed class Splash
    {
        public bool done;
        /// <summary>True while the overlay is up (and for a moment after a skip) so the game does not react to the same key press.</summary>
        public bool SwallowInput { get { return !done; } }

        const float FadeIn = 0.45f, Total = 3.9f, FadeOut = 0.5f, SkipFade = 0.22f;
        const string Word = "DRIFTWOOD";
        static readonly float[] Tilts = { -5, 3, -2, 5, -4, 2, -5, 4, -2 };

        readonly VisualElement root, sky, sea, sun, halo1, halo2, halo3, halo4, stripesHost, speedHost, fader, logo, subline, kartEl, tagline, vignette;
        readonly VisualElement[] stars, stripes, speed, letters;
        readonly float[] starPhase, speedRow, speedLen, speedDelay;
        readonly Texture2D skyTex, seaTex;
        float t, skipAt = -1f; bool kartTried; Texture kartTex;

        public Splash(VisualElement parent)
        {
            root = new VisualElement { name = "splash", pickingMode = PickingMode.Position };
            Fill(root); root.style.backgroundColor = Color.black; root.style.overflow = Overflow.Hidden;

            skyTex = Gradient(new[] { (0f, 0x1b1448), (0.30f, 0x4a2a86), (0.55f, 0xb8407e), (0.78f, 0xff6a5c), (0.92f, 0xffa24a), (1f, 0xffd26a) });
            seaTex = Gradient(new[] { (0f, 0x23a8c2), (0.18f, 0x167f9f), (0.6f, 0x0d4f7a), (1f, 0x0a2a55) });
            sky = Layer(); sky.style.backgroundImage = Background.FromTexture2D(skyTex); Stretch100(sky);
            root.Add(sky);

            var rnd = new System.Random(11);
            stars = new VisualElement[46]; starPhase = new float[stars.Length];
            for (int i = 0; i < stars.Length; i++)
            {
                var s = Layer(); s.style.backgroundColor = Color.white; s.userData = new Vector3((float)rnd.NextDouble(), (float)rnd.NextDouble() * 0.5f, 1.5f + (float)rnd.NextDouble() * 2.5f);
                stars[i] = s; starPhase[i] = (float)rnd.NextDouble() * 6.28f; root.Add(s);
            }

            halo4 = Disc(new Color(1f, 0.5f, 0.35f, 0.07f)); halo3 = Disc(new Color(1f, 0.55f, 0.35f, 0.09f)); halo2 = Disc(new Color(1f, 0.62f, 0.36f, 0.12f)); halo1 = Disc(new Color(1f, 0.72f, 0.38f, 0.18f));
            sun = Disc(Hex.Srgb(0xffd23f));
            root.Add(halo4); root.Add(halo3); root.Add(halo2); root.Add(halo1); root.Add(sun);

            sea = Layer(); sea.style.backgroundImage = Background.FromTexture2D(seaTex); Stretch100(sea);
            root.Add(sea);
            // a thin bright line where sky meets sea
            stripesHost = Layer(); root.Add(stripesHost);
            stripes = new VisualElement[10];
            for (int i = 0; i < stripes.Length; i++) { var s = Layer(); s.style.backgroundColor = new Color(1f, 0.82f, 0.42f, 0.85f - i * 0.05f); s.style.borderTopLeftRadius = 20; s.style.borderTopRightRadius = 20; s.style.borderBottomLeftRadius = 20; s.style.borderBottomRightRadius = 20; stripes[i] = s; stripesHost.Add(s); }

            speedHost = Layer(); root.Add(speedHost);
            speed = new VisualElement[14]; speedRow = new float[speed.Length]; speedLen = new float[speed.Length]; speedDelay = new float[speed.Length];
            for (int i = 0; i < speed.Length; i++)
            {
                var s = Layer(); s.style.backgroundColor = new Color(1f, 1f, 1f, 0.55f); s.style.borderTopLeftRadius = 4; s.style.borderTopRightRadius = 4; s.style.borderBottomLeftRadius = 4; s.style.borderBottomRightRadius = 4;
                speed[i] = s; speedRow[i] = 0.64f + (float)rnd.NextDouble() * 0.30f; speedLen[i] = 0.12f + (float)rnd.NextDouble() * 0.22f; speedDelay[i] = 0.95f + (float)rnd.NextDouble() * 0.35f; speedHost.Add(s);
            }

            kartEl = Layer(); kartEl.style.opacity = 0f; root.Add(kartEl);

            logo = new VisualElement { pickingMode = PickingMode.Ignore }; logo.style.position = Position.Absolute; logo.style.flexDirection = FlexDirection.Row; logo.style.alignItems = Align.Center; logo.style.justifyContent = Justify.Center;
            letters = new VisualElement[Word.Length];
            for (int i = 0; i < Word.Length; i++) { var l = MK.Title(Word[i].ToString(), 100f, i < 5 ? MK.Sun : MK.Paper, 0.15f, 0.09f); l.style.opacity = 0f; letters[i] = l; logo.Add(l); }
            root.Add(logo);

            subline = new VisualElement { pickingMode = PickingMode.Ignore }; subline.style.position = Position.Absolute; subline.style.flexDirection = FlexDirection.Row; subline.style.alignItems = Align.Center; subline.style.justifyContent = Justify.Center; subline.style.opacity = 0f;
            var chk1 = new CheckerView(7f); Chk(chk1); var chk2 = new CheckerView(7f); Chk(chk2);
            var sub = MK.Title("GRAND PRIX", 34f, Color.white, 0.16f, 0.08f); sub.style.letterSpacing = 8f; sub.style.marginLeft = 12f; sub.style.marginRight = 6f;
            var gp = MK.Row(0, Align.Center, Justify.Center); gp.style.width = 62f; gp.style.height = 62f; gp.style.marginLeft = 12f; gp.style.marginRight = 12f; gp.style.backgroundColor = MK.Coral; gp.Border(3.5f, MK.Ink, 60f); gp.style.borderBottomWidth = 6.2f;
            gp.style.rotate = new Rotate(Angle.Degrees(9f)); gp.Add(MK.Txt("GP", 29f, Color.white, 0.1f));
            subline.Add(chk1); subline.Add(sub); subline.Add(gp); subline.Add(chk2);
            root.Add(subline);

            tagline = MK.Txt("BEACH KART RACING", 18f, new Color(1f, 1f, 1f, 0.8f)); tagline.style.position = Position.Absolute; tagline.style.letterSpacing = 9f; tagline.style.opacity = 0f; root.Add(tagline);

            vignette = Layer(); Stretch100(vignette); vignette.style.backgroundImage = Background.FromTexture2D(Vignette());
            root.Add(vignette);

            fader = Layer(); fader.style.backgroundColor = Color.black; Stretch100(fader); fader.style.opacity = 1f; root.Add(fader);
            parent.Add(root);
            Layout(true);
        }

        // ------------------------------------------------------------------------------------------------------------------------------ frame
        public void Tick(float dt)
        {
            if (done) return;
            t += Mathf.Min(dt, 0.1f);
            if (root.parent != null && root.parent.IndexOf(root) != root.parent.childCount - 1) root.BringToFront();
            if (skipAt < 0f && t > 0.25f && AnyInput()) skipAt = t;
            if (!kartTried && t > 0.05f) { kartTried = true; TryKart(); }
            Portraits.Tick();

            float end = skipAt >= 0f ? skipAt + SkipFade : Total;
            float fade = t < FadeIn ? 1f - t / FadeIn : (skipAt >= 0f ? (t - skipAt) / SkipFade : Mathf.Clamp01((t - (Total - FadeOut)) / FadeOut));
            fader.style.opacity = Mathf.Clamp01(fade);
            if (skipAt >= 0f || t > Total - FadeOut) root.style.backgroundColor = Color.clear;           // the title screen shows through the fade
            if (t >= end) { done = true; root.RemoveFromHierarchy(); return; }
            Layout(false);
        }

        static bool AnyInput()
        {
            var kb = Keyboard.current; if (kb != null && kb.anyKey.wasPressedThisFrame) return true;
            var m = Mouse.current; if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) return true;
            var ts = Touchscreen.current; if (ts != null && ts.primaryTouch.press.wasPressedThisFrame) return true;
            var gp = Gamepad.current; if (gp != null) foreach (var c in gp.allControls) { var b = c as UnityEngine.InputSystem.Controls.ButtonControl; if (b != null && b.wasPressedThisFrame && !b.synthetic) return true; }
            return false;
        }

        void TryKart()
        {
            try
            {
                kartTex = Portraits.Kart("dune_hopper", "pepper");
                if (kartTex != null) MK2.SetImage(kartEl, kartTex);
            }
            catch (Exception) { kartTex = null; }
        }

        // ------------------------------------------------------------------------------------------------------------------------------ layout
        void Layout(bool first)
        {
            float w = root.resolvedStyle.width, h = root.resolvedStyle.height;
            if (float.IsNaN(w) || w < 8f) { w = Screen.width; h = Screen.height; }
            if (float.IsNaN(h) || h < 8f) h = Screen.height;
            float u = h / 720f, horizon = h * 0.60f, cx = w * 0.5f;

            sky.style.top = 0; sky.style.height = horizon + 2f; sky.style.width = w;
            sea.style.top = horizon; sea.style.height = h - horizon; sea.style.width = w;

            // stars twinkle in the upper sky
            for (int i = 0; i < stars.Length; i++)
            {
                var p = (Vector3)stars[i].userData; float tw = 0.5f + 0.5f * Mathf.Sin(t * 2.4f + starPhase[i]); float sz = p.z * u;
                stars[i].style.left = p.x * w; stars[i].style.top = p.y * horizon; stars[i].style.width = sz; stars[i].style.height = sz;
                stars[i].style.opacity = Mathf.Clamp01(t * 1.2f) * (0.25f + 0.75f * tw) * (1f - p.y * 1.3f);
            }

            // the sun rises out of the sea
            float rise = Anim.OutCubic(Mathf.Clamp01((t - 0.15f) / 1.5f));
            float d = h * 0.40f, sunY = Mathf.Lerp(horizon + d * 0.55f, horizon - d * 0.34f, rise);
            Place(sun, cx, sunY, d); float pulse = 1f + 0.02f * Mathf.Sin(t * 2.2f);
            Place(halo1, cx, sunY, d * 1.18f * pulse); Place(halo2, cx, sunY, d * 1.40f * pulse); Place(halo3, cx, sunY, d * 1.70f * pulse); Place(halo4, cx, sunY, d * 2.10f * pulse);
            sun.style.opacity = halo1.style.opacity = halo2.style.opacity = halo3.style.opacity = halo4.style.opacity = Mathf.Clamp01(t * 3f);

            // sun reflection: stripes that narrow and shimmer toward the viewer
            float refl = Mathf.Clamp01((rise - 0.25f) / 0.75f);
            for (int i = 0; i < stripes.Length; i++)
            {
                float f = (i + 0.5f) / stripes.Length, y = horizon + (h - horizon) * (0.012f + 0.82f * f * f), th = Mathf.Lerp(3f, 11f, f) * u;
                float wd = d * Mathf.Lerp(0.9f, 0.32f, f) * (1f + 0.10f * Mathf.Sin(t * 3.1f + i * 1.7f)) * refl;
                stripes[i].style.left = cx - wd * 0.5f + 5f * u * Mathf.Sin(t * 1.3f + i); stripes[i].style.top = y; stripes[i].style.width = wd; stripes[i].style.height = th;
            }

            // kart drives in from the left on speed lines, settles with a little bounce, then idles with a gentle bob
            float kk = Mathf.Clamp01((t - 0.95f) / 1.15f), kEase = 1f - Mathf.Pow(1f - kk, 3f);
            float kw = Mathf.Min(w * 0.24f, h * 0.44f), kh = kw * 0.75f;
            float kx = Mathf.Lerp(-kw * 0.6f, cx - kw * 0.5f, kEase);
            float bob = kk >= 1f ? Mathf.Sin((t - 2.1f) * 5f) * 2.2f * u : Mathf.Sin(t * 22f) * 2.5f * u * (1f - kk);
            float settle = kk >= 1f ? Mathf.Exp(-(t - 2.1f) * 6f) * Mathf.Sin((t - 2.1f) * 20f) * 6f * u : 0f;
            kartEl.style.left = kx; kartEl.style.top = horizon + (h - horizon) * 0.07f + bob + settle; kartEl.style.width = kw; kartEl.style.height = kh;
            kartEl.style.opacity = kartTex != null ? Mathf.Clamp01((t - 0.95f) * 6f) : 0f;
            float lineFade = Mathf.Clamp01(1.6f - kk * 1.0f) * Mathf.Clamp01((t - 0.9f) * 5f) * (kk >= 1f ? Mathf.Clamp01(1f - (t - 2.1f) * 3f) : 1f);
            for (int i = 0; i < speed.Length; i++)
            {
                float k = Mathf.Clamp01((t - speedDelay[i] + 0.2f) / 0.55f); float len = speedLen[i] * w;
                float x = Mathf.Lerp(-len, w + len, Anim.Linear(k)); if (k >= 1f) x = -len * 3f;
                speed[i].style.left = x; speed[i].style.top = h * speedRow[i]; speed[i].style.width = len; speed[i].style.height = Mathf.Max(2f, 4f * u);
                speed[i].style.opacity = lineFade * 0.9f;
            }

            // logo: letters pop in, tagline after
            float lp = 100f * u;
            logo.style.left = 0; logo.style.width = w; logo.style.top = h * 0.17f - lp * 0.5f; logo.style.height = lp * 1.2f;
            for (int i = 0; i < letters.Length; i++)
            {
                var l = letters[i]; l.style.fontSize = lp * 1.0f; float k = Mathf.Clamp01((t - 1.35f - i * 0.065f) / 0.55f), e = Anim.BackOut(k);
                float s = Mathf.LerpUnclamped(0.4f, 1f, e), r = Tilts[i];
                l.style.opacity = Mathf.Clamp01(k * 4f); l.style.marginLeft = l.style.marginRight = -lp * 0.015f;
                l.style.translate = new Translate(0f, -lp * 0.45f * (1f - e) - r * 0.06f * lp * 0.2f * e + (t > 2.4f ? Mathf.Sin(t * 3f + i * 0.6f) * 2f * u : 0f));
                l.style.scale = new Scale(new Vector3(s, s, 1f)); l.style.rotate = new Rotate(Angle.Degrees(Mathf.LerpUnclamped(r * 4f, r, e)));
            }
            float sk = Mathf.Clamp01((t - 2.15f) / 0.5f), se = Anim.BackOut(sk);
            subline.style.left = 0; subline.style.width = w; subline.style.top = h * 0.17f + lp * 0.62f; subline.style.height = 70f * u;
            subline.style.opacity = Mathf.Clamp01(sk * 4f); subline.style.scale = new Scale(new Vector3(Mathf.LerpUnclamped(0.7f, 1f, se) * u, Mathf.LerpUnclamped(0.7f, 1f, se) * u, 1f));
            float tk = Mathf.Clamp01((t - 2.5f) / 0.6f);
            tagline.style.left = 0; tagline.style.width = w; tagline.style.top = h * 0.955f; tagline.style.fontSize = 18f * u; tagline.style.opacity = tk;
            if (first) { fader.style.opacity = 1f; }
        }

        // ------------------------------------------------------------------------------------------------------------------------------ helpers
        static void Chk(VisualElement c) { c.style.width = 70f; c.style.height = 14f; c.Border(2f, MK.Ink, 3.5f); c.style.backgroundColor = Color.white; }

        static VisualElement Layer()
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; return e;
        }

        static void Fill(VisualElement e) { e.style.position = Position.Absolute; e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0; }
        static void Stretch100(VisualElement e) { e.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f)); }

        static VisualElement Disc(Color c)
        {
            var e = Layer(); e.style.backgroundColor = c;
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = new Length(50f, LengthUnit.Percent);
            return e;
        }

        static void Place(VisualElement e, float cx, float cy, float d) { e.style.left = cx - d * 0.5f; e.style.top = cy - d * 0.5f; e.style.width = d; e.style.height = d; }

        /// <summary>1 x 128 vertical gradient texture from (position 0..1, 0xRRGGBB) stops (sRGB), stretched over an element.</summary>
        static Texture2D Gradient((float, int)[] stops)
        {
            const int N = 128; var tex = new Texture2D(1, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[N];
            for (int y = 0; y < N; y++)
            {
                float f = 1f - y / (N - 1f);                      // texture row 0 is drawn at the bottom of the element: stop 0 is the top
                int j = 0; while (j < stops.Length - 2 && f > stops[j + 1].Item1) j++;
                float k = Mathf.Clamp01((f - stops[j].Item1) / Mathf.Max(1e-4f, stops[j + 1].Item1 - stops[j].Item1));
                px[y] = Color.Lerp(Hex.Srgb(stops[j].Item2), Hex.Srgb(stops[j + 1].Item2), k);
            }
            tex.SetPixels32(px); tex.Apply(false, true); return tex;
        }

        /// <summary>Soft dark edges (radial alpha) over the whole picture.</summary>
        static Texture2D Vignette()
        {
            const int N = 64; var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x / (N - 1f) - 0.5f) * 2f, dy = (y / (N - 1f) - 0.5f) * 2f, r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy);
                px[y * N + x] = new Color(0.02f, 0.01f, 0.08f, Mathf.Clamp01((r - 0.55f) * 0.85f));
            }
            tex.SetPixels32(px); tex.Apply(false, true); return tex;
        }
    }
}
