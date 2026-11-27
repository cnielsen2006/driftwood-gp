// Procedural textures (no assets): the boost-pad chevron, the start-gantry banner and a tiny bitmap font used to draw text into them.
using System;
using UnityEngine;

namespace DriftwoodGP
{
    /// <summary>5x7 bitmap font (A-Z, 0-9, a few symbols) used to rasterise text into procedural textures.</summary>
    public static class PixelFont
    {
        const string Glyphs =
            "A:01110,10001,10001,11111,10001,10001,10001|B:11110,10001,10001,11110,10001,10001,11110|C:01110,10001,10000,10000,10000,10001,01110|" +
            "D:11110,10001,10001,10001,10001,10001,11110|E:11111,10000,10000,11110,10000,10000,11111|F:11111,10000,10000,11110,10000,10000,10000|" +
            "G:01110,10001,10000,10111,10001,10001,01111|H:10001,10001,10001,11111,10001,10001,10001|I:01110,00100,00100,00100,00100,00100,01110|" +
            "J:00111,00010,00010,00010,00010,10010,01100|K:10001,10010,10100,11000,10100,10010,10001|L:10000,10000,10000,10000,10000,10000,11111|" +
            "M:10001,11011,10101,10101,10001,10001,10001|N:10001,11001,10101,10011,10001,10001,10001|O:01110,10001,10001,10001,10001,10001,01110|" +
            "P:11110,10001,10001,11110,10000,10000,10000|Q:01110,10001,10001,10001,10101,10010,01101|R:11110,10001,10001,11110,10100,10010,10001|" +
            "S:01111,10000,10000,01110,00001,00001,11110|T:11111,00100,00100,00100,00100,00100,00100|U:10001,10001,10001,10001,10001,10001,01110|" +
            "V:10001,10001,10001,10001,10001,01010,00100|W:10001,10001,10001,10101,10101,11011,10001|X:10001,10001,01010,00100,01010,10001,10001|" +
            "Y:10001,10001,01010,00100,00100,00100,00100|Z:11111,00001,00010,00100,01000,10000,11111|" +
            "0:01110,10001,10011,10101,11001,10001,01110|1:00100,01100,00100,00100,00100,00100,01110|2:01110,10001,00001,00010,00100,01000,11111|" +
            "3:11110,00001,00001,01110,00001,00001,11110|4:00010,00110,01010,10010,11111,00010,00010|5:11111,10000,11110,00001,00001,10001,01110|" +
            "6:00110,01000,10000,11110,10001,10001,01110|7:11111,00001,00010,00100,01000,01000,01000|8:01110,10001,10001,01110,10001,10001,01110|" +
            "9:01110,10001,10001,01111,00001,00010,01100|!:00100,00100,00100,00100,00100,00000,00100|-:00000,00000,00000,11111,00000,00000,00000|" +
            ".:00000,00000,00000,00000,00000,01100,01100|?:01110,10001,00001,00010,00100,00000,00100";

        static System.Collections.Generic.Dictionary<char, string[]> map;

        static void Init()
        {
            if (map != null) return;
            map = new System.Collections.Generic.Dictionary<char, string[]>();
            foreach (var g in Glyphs.Split('|')) map[g[0]] = g.Substring(2).Split(',');
        }

        /// <summary>Width in glyph cells of `text` (5 per glyph + 1 gap).</summary>
        public static int Cells(string text) { return text.Length * 6 - 1; }

        /// <summary>Coverage mask (w x h bytes, 0..255, row 0 = TOP) of `text` rendered with cell size `px` pixels, soft edges.</summary>
        public static float[] Mask(string text, int w, int h, float px, float offX, float offY)
        {
            Init();
            var m = new float[w * h];
            for (int ci = 0; ci < text.Length; ci++)
            {
                string[] rows; if (!map.TryGetValue(char.ToUpperInvariant(text[ci]), out rows)) continue;
                for (int ry = 0; ry < 7; ry++) for (int rx = 0; rx < 5; rx++)
                    {
                        if (rows[ry][rx] != '1') continue;
                        float x0 = offX + (ci * 6 + rx) * px, y0 = offY + ry * px;
                        int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0 - 1)), ix1 = Mathf.Min(w - 1, Mathf.CeilToInt(x0 + px + 1));
                        int iy0 = Mathf.Max(0, Mathf.FloorToInt(y0 - 1)), iy1 = Mathf.Min(h - 1, Mathf.CeilToInt(y0 + px + 1));
                        for (int y = iy0; y <= iy1; y++) for (int x = ix0; x <= ix1; x++)
                            {
                                float cx = Mathf.Clamp01(Mathf.Min(x + 1, x0 + px) - Mathf.Max(x, x0)), cy = Mathf.Clamp01(Mathf.Min(y + 1, y0 + px) - Mathf.Max(y, y0));
                                m[y * w + x] = Mathf.Max(m[y * w + x], cx * cy);
                            }
                    }
            }
            return m;
        }
    }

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

        /// <summary>Start gantry banner (1024x128): navy with chequered end flags and "DRIFTWOOD GP" in outlined yellow-orange letters.</summary>
        public static Texture2D Banner()
        {
            if (banner != null) return banner;
            const int W = 1024, H = 128;
            var px = new Color32[W * H];
            Color navy = new Color(0x23 / 255f, 0x30 / 255f, 0x4a / 255f);
            string text = "DRIFTWOOD GP";
            float cell = 10f;                                  // glyph cell size in pixels
            float tw = PixelFont.Cells(text) * cell, th = 7 * cell;
            var mask = PixelFont.Mask(text, W, H, cell, (W - tw) / 2f, (H - th) / 2f + 2f);
            // blur the mask slightly for soft glyph edges, then dilate for the outline
            var soft = Blur(mask, W, H, 1);
            var outline = Dilate(soft, W, H, 6);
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
                    float o = outline[y * W + x], a = soft[y * W + x];
                    c = Color.Lerp(c, new Color(0x0a / 255f, 0x0f / 255f, 0x1c / 255f), Mathf.Clamp01(o * 1.4f));
                    float gy = Mathf.Clamp01((y - 20f) / 90f);
                    Color fill = Color.Lerp(new Color(1f, 0xe0 / 255f, 0x66 / 255f), new Color(1f, 0x7a / 255f, 0x1a / 255f), gy);
                    c = Color.Lerp(c, fill, a);
                    px[(H - 1 - y) * W + x] = c;
                }
            banner = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "banner", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            banner.SetPixels32(px); banner.Apply(true); banner.hideFlags = HideFlags.HideAndDontSave;
            return banner;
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
            if (pad != null) UnityEngine.Object.Destroy(pad); if (banner != null) UnityEngine.Object.Destroy(banner); pad = banner = null;
        }
    }
}
