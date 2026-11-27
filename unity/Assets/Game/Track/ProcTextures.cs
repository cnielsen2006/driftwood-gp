// Procedural textures: the boost-pad chevron and the start-gantry banner. The banner is composed by ComposeBanner (navy, chequered end flags, outlined
// yellow-orange lettering) from a text coverage mask; the editor script FontSetup rasterises "DRIFTWOOD GP" in the UI font (Baloo 2 ExtraBold) into that
// mask and bakes the result to Resources/Textures/DriftwoodBanner.png, which Banner() loads. Without the baked file the banner has no lettering.
using System;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ProcTextures
    {
        static Texture2D pad, banner;

        /// <summary>Boost pad: blue gradient with a yellow/orange chevron pointing up (= forward along the road; v increases forward). U clamps, V repeats.</summary>
        public static Texture2D Pad()
        {
            if (pad != null) return pad;
            const int W = 128;
            var px = new Color32[W * W];
            // chevron polygon in canvas coordinates (y down): (14,112) (64,40) (114,112) (114,78) (64,6) (14,78)
            float[] cx = { 14, 64, 114, 114, 64, 14 }, cy = { 112, 40, 112, 78, 6, 78 };
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1);
                    float g = u < 0.5f ? Mathf.Lerp(0f, 1f, u * 2f) : Mathf.Lerp(1f, 0f, (u - 0.5f) * 2f);
                    Color bg = Color.Lerp(new Color(0x12 / 255f, 0x32 / 255f, 0x7a / 255f), new Color(0x1b / 255f, 0x4f / 255f, 0xc4 / 255f), g);
                    if (x < 8 || x >= 120) bg = new Color(0x0b / 255f, 0x1f / 255f, 0x52 / 255f);
                    // inside chevron? (even-odd test)
                    bool inside = false;
                    for (int i = 0, j = 5; i < 6; j = i++)
                        if (((cy[i] > y) != (cy[j] > y)) && (x < (cx[j] - cx[i]) * (y - cy[i]) / (cy[j] - cy[i]) + cx[i])) inside = !inside;
                    if (inside)
                    {
                        float t = Mathf.Clamp01((y - 6f) / 106f);
                        bg = Color.Lerp(new Color(1f, 0xf6 / 255f, 0xa8 / 255f), new Color(1f, 0x9a / 255f, 0x1f / 255f), t);
                    }
                    px[(W - 1 - y) * W + x] = bg;          // canvas y is down; texture row 0 is the bottom
                }
            pad = new Texture2D(W, W, TextureFormat.RGBA32, true, false) { name = "pad", wrapModeU = TextureWrapMode.Clamp, wrapModeV = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 8 };
            pad.SetPixels32(px); pad.Apply(true); pad.hideFlags = HideFlags.HideAndDontSave;
            return pad;
        }

        public const string BannerResource = "Textures/DriftwoodBanner";
        public const int BannerW = 1024, BannerH = 128;

        /// <summary>Start gantry banner (1024x128), baked by FontSetup (see the header); falls back to the flags-only composition when the bake is missing.</summary>
        public static Texture2D Banner()
        {
            if (banner != null) return banner;
            var baked = Resources.Load<Texture2D>(BannerResource);
            if (baked != null) { banner = baked; return banner; }
            Debug.LogWarning("[ProcTextures] " + BannerResource + " missing (run DriftwoodGP.Editor.ProjectSetup.Run): start banner has no lettering");
            banner = new Texture2D(BannerW, BannerH, TextureFormat.RGBA32, true, false) { name = "banner", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            banner.SetPixels32(ComposeBanner(null)); banner.Apply(true); banner.hideFlags = HideFlags.HideAndDontSave;
            return banner;
        }

        /// <summary>Banner pixels (row 0 = BOTTOM, as Texture2D wants). mask = text coverage 0..1, BannerW x BannerH, row 0 = TOP; null = no lettering.
        /// Soft glyph edges, a 5 px dark outline (web: 10 px stroke centred on the edge) and a yellow-to-orange vertical gradient fill, like Track.js bannerTexture().</summary>
        public static Color32[] ComposeBanner(float[] mask)
        {
            const int W = BannerW, H = BannerH;
            var px = new Color32[W * H];
            Color navy = new Color(0x23 / 255f, 0x30 / 255f, 0x4a / 255f);
            float[] soft = null, outline = null;
            if (mask != null) { soft = Blur(mask, W, H, 1); outline = Dilate(soft, W, H, 5); }
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    Color c = navy;
                    int flagCols = 6;
                    for (int i = 0; i < 2; i++)
                    {
                        int fx = x - (i != 0 ? W - flagCols * 21 : 0);
                        if (fx >= 0 && fx < flagCols * 21) { int cxk = fx / 21, ry = y / 32; c = ((ry + cxk) & 1) != 0 ? Color.white : new Color(0x11 / 255f, 0x11 / 255f, 0x19 / 255f); }
                    }
                    if (soft != null)
                    {
                        float o = outline[y * W + x], a = soft[y * W + x];
                        c = Color.Lerp(c, new Color(0x0a / 255f, 0x0f / 255f, 0x1c / 255f), Mathf.Clamp01(o * 1.4f));
                        float gy = Mathf.Clamp01((y - 20f) / 90f);
                        Color fill = Color.Lerp(new Color(1f, 0xe0 / 255f, 0x66 / 255f), new Color(1f, 0x7a / 255f, 0x1a / 255f), gy);
                        c = Color.Lerp(c, fill, a);
                    }
                    px[(H - 1 - y) * W + x] = c;
                }
            return px;
        }

        static float[] Blur(float[] src, int w, int h, int r)
        {
            var o = new float[src.Length]; float n = (2 * r + 1) * (2 * r + 1);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    float s = 0;
                    for (int dy = -r; dy <= r; dy++) { int yy = Mathf.Clamp(y + dy, 0, h - 1); for (int dx = -r; dx <= r; dx++) s += src[yy * w + Mathf.Clamp(x + dx, 0, w - 1)]; }
                    o[y * w + x] = s / n;
                }
            return o;
        }

        static float[] Dilate(float[] src, int w, int h, int r)
        {
            var o = new float[src.Length];
            // separable max filter (square approximation of a disc is fine at this size)
            var tmp = new float[src.Length];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float m = 0; for (int dx = -r; dx <= r; dx++) m = Mathf.Max(m, src[y * w + Mathf.Clamp(x + dx, 0, w - 1)]); tmp[y * w + x] = m; }
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) { float m = 0; for (int dy = -r; dy <= r; dy++) m = Mathf.Max(m, tmp[Mathf.Clamp(y + dy, 0, h - 1) * w + x]); o[y * w + x] = m; }
            return o;
        }

        public static void Release()
        {
            if (pad != null) UnityEngine.Object.Destroy(pad); pad = null;
            if (banner != null && (banner.hideFlags & HideFlags.HideAndDontSave) != 0) UnityEngine.Object.Destroy(banner);       // the baked asset stays loaded
            banner = null;
        }
    }
}
