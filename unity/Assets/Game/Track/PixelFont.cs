// Tiny built-in pixel font, kept for neon signs on Lantern Pier (the start gantry now uses the UI font).
using System;
using UnityEngine;

namespace DriftwoodGP
{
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
}
