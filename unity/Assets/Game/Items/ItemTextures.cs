// Procedural textures of the items system (no assets): the "?" item crate face, the crate halo glow, the anchor target marker, the HUD overlays.
// Drawn per pixel from distance functions (anti-aliased). All are sRGB textures created once and cached; hideFlags keep them out of scenes.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static class ItemTextures
    {
        static Texture2D crate, halo, target, vignette, sand, sandVignette;

        static Texture2D Make(string name, int w, int h, Color32[] px, bool mips, TextureWrapMode wrap = TextureWrapMode.Clamp)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mips, false) { name = name, wrapMode = wrap, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            t.SetPixels32(px); t.Apply(mips); t.hideFlags = HideFlags.HideAndDontSave; return t;
        }

        static float DistSeg(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy, t = l2 > 0f ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0f;
            float cx = ax + dx * t - px, cy = ay + dy * t - py; return Mathf.Sqrt(cx * cx + cy * cy);
        }
        static float Cover(float d, float r) { return Mathf.Clamp01(r - d + 0.5f); }      // 1 px anti-aliased edge

        /// <summary>Straight-alpha "source over" of colour c (alpha a) onto dst.</summary>
        static Color Over(Color dst, Color c, float a)
        {
            a *= c.a; float oa = a + dst.a * (1f - a); if (oa <= 0f) return new Color(0, 0, 0, 0);
            return new Color((c.r * a + dst.r * dst.a * (1f - a)) / oa, (c.g * a + dst.g * dst.a * (1f - a)) / oa, (c.b * a + dst.b * dst.a * (1f - a)) / oa, oa);
        }

        // ------------------------------------------------------------------ crate face
        public static Texture2D Crate()
        {
            if (crate != null) return crate;
            const int W = 128; var px = new Color32[W * W];
            // "?" as a poly-line: hook arc (centre 64,52 r17 from 180 to 450 deg), then the stem; dot below
            var path = new List<Vector2>();
            for (int i = 0; i <= 20; i++) { float a = Mathf.Lerp(180f, 440f, i / 20f) * Mathf.Deg2Rad; path.Add(new Vector2(64f + 17f * Mathf.Cos(a), 52f + 17f * Mathf.Sin(a))); }
            path.Add(new Vector2(64f, 76f)); path.Add(new Vector2(64f, 84f));
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float g = Mathf.Clamp01((fx + fy) / (2f * W)); float v = Mathf.Lerp(1f, 0xd9 / 255f, g);
                    var c = new Color(v, v, v, 1f);
                    float edge = Mathf.Min(Mathf.Min(fx, W - fx), Mathf.Min(fy, W - fy));          // distance to the nearest edge
                    if (edge < 12f) c = Over(c, new Color(0, 0, 0, 0.38f), Mathf.Clamp01(12f - edge + 0.5f));
                    if (edge > 12f && edge < 16f) c = Over(c, new Color(1, 1, 1, 0.9f), Mathf.Clamp01(Mathf.Min(edge - 12f, 16f - edge) + 0.5f));
                    float d = DistSeg(fx, fy, 64f, 100f, 64f, 100f) - 1.5f;                       // dot
                    for (int i = 0; i + 1 < path.Count; i++) d = Mathf.Min(d, DistSeg(fx, fy, path[i].x, path[i].y, path[i + 1].x, path[i + 1].y));
                    c = Over(c, Color.white, Cover(d, 15f));                                       // white outline (round join)
                    c = Over(c, new Color(0x17 / 255f, 0x30 / 255f, 0x4f / 255f, 1f), Cover(d, 8.5f));
                    px[(W - 1 - y) * W + x] = c;
                }
            return crate = Make("item_crate", W, W, px, true);
        }

        /// <summary>Soft round glow (white, alpha falling off to the rim) used for the additive halo under each box.</summary>
        public static Texture2D Halo()
        {
            if (halo != null) return halo;
            const int W = 64; var px = new Color32[W * W];
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    float r = Mathf.Sqrt((x + 0.5f - 32f) * (x + 0.5f - 32f) + (y + 0.5f - 32f) * (y + 0.5f - 32f));
                    float u = Mathf.Clamp01((r - 2f) / 30f), a = u < 0.45f ? Mathf.Lerp(0.85f, 0.35f, u / 0.45f) : Mathf.Lerp(0.35f, 0f, (u - 0.45f) / 0.55f);
                    px[y * W + x] = new Color(1f, 1f, 1f, a);
                }
            return halo = Make("item_halo", W, W, px, false);
        }

        /// <summary>Anchor strike marker: dark red radial fill, red ring, cross ticks, yellow centre dot (alpha texture).</summary>
        public static Texture2D Target()
        {
            if (target != null) return target;
            const int W = 128; var px = new Color32[W * W];
            for (int y = 0; y < W; y++)
                for (int x = 0; x < W; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f, r = Mathf.Sqrt((fx - 64f) * (fx - 64f) + (fy - 64f) * (fy - 64f));
                    Color c = new Color(0, 0, 0, 0);
                    float inside = Cover(r, 62f);
                    float u = Mathf.Clamp01((r - 6f) / 56f);                                         // radial gradient 6..62
                    var gc = u < 0.8f ? Color.Lerp(new Color(120 / 255f, 0, 0, 0.65f), new Color(160 / 255f, 10 / 255f, 10 / 255f, 0.35f), u / 0.8f) : Color.Lerp(new Color(160 / 255f, 10 / 255f, 10 / 255f, 0.35f), new Color(160 / 255f, 10 / 255f, 10 / 255f, 0f), (u - 0.8f) / 0.2f);
                    c = Over(c, gc, inside);
                    var red = new Color(1f, 0x3b / 255f, 0x30 / 255f, 1f);
                    c = Over(c, red, Cover(Mathf.Abs(r - 52f), 3.5f));
                    float t = Mathf.Min(Mathf.Min(DistSeg(fx, fy, 64, 14, 64, 38), DistSeg(fx, fy, 64, 90, 64, 114)), Mathf.Min(DistSeg(fx, fy, 14, 64, 38, 64), DistSeg(fx, fy, 90, 64, 114, 64)));
                    c = Over(c, red, Cover(t, 2.5f));
                    c = Over(c, new Color(1f, 0xd6 / 255f, 0x0a / 255f, 1f), Cover(r, 6f));
                    px[(W - 1 - y) * W + x] = c;
                }
            return target = Make("item_target", W, W, px, true);
        }

        /// <summary>HUD danger vignette: transparent centre, red edges (web: inset box-shadow 0 0 120px 30px rgba(255,40,30,.55)).</summary>
        public static Texture2D Vignette()
        {
            if (vignette != null) return vignette;
            const int W = 128, H = 72; var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float ex = Mathf.Min(x + 0.5f, W - x - 0.5f) / (W * 0.5f), ey = Mathf.Min(y + 0.5f, H - y - 0.5f) / (H * 0.5f);
                    float e = Mathf.Min(ex, ey * 1.0f); float a = Mathf.Clamp01(1f - e / 0.32f); a = a * a * 0.8f;
                    px[y * W + x] = new Color(1f, 40 / 255f, 30 / 255f, a);
                }
            return vignette = Make("item_vignette", W, H, px, false);
        }

        /// <summary>Sand overlay tile (512x256, repeats): translucent tan with horizontal wind streaks and grains (web itemHud.sandBackground).</summary>
        public static Texture2D Sand()
        {
            if (sand != null) return sand;
            const int W = 512, H = 256; var px = new Color[W * H]; var rng = new Rng(77);
            var baseC = new Color(214 / 255f, 170 / 255f, 96 / 255f, 0.55f);
            for (int i = 0; i < px.Length; i++) px[i] = baseC;
            for (int i = 0; i < 70; i++)
            {
                int y = (int)(rng.Next() * H), x = (int)(rng.Next() * W), w = 60 + (int)(rng.Next() * 260), hgt = 1 + (int)(rng.Next() * 5);
                var c = new Color((240 - (float)rng.Next() * 40) / 255f, (200 - (float)rng.Next() * 40) / 255f, (130 - (float)rng.Next() * 40) / 255f, 0.12f + (float)rng.Next() * 0.28f);
                for (int yy = y; yy < y + hgt && yy < H; yy++) for (int xx = x; xx < x + w; xx++) { int ix = xx % W; px[yy * W + ix] = Over(px[yy * W + ix], c, 1f); }
            }
            for (int i = 0; i < 700; i++)
            {
                int x = (int)(rng.Next() * W), y = (int)(rng.Next() * H), s = 1 + (int)(rng.Next() * 2);
                var c = new Color(1f, (225 - (float)rng.Next() * 60) / 255f, (150 - (float)rng.Next() * 60) / 255f, (float)rng.Next() * 0.55f);
                for (int yy = y; yy < y + s && yy < H; yy++) for (int xx = x; xx < x + s && xx < W; xx++) px[yy * W + xx] = Over(px[yy * W + xx], c, 1f);
            }
            var c32 = new Color32[px.Length]; for (int i = 0; i < px.Length; i++) c32[i] = px[i];
            return sand = Make("item_sand", W, H, c32, false, TextureWrapMode.Repeat);
        }

        /// <summary>Sand overlay shading (radial, denser at the edges): rgba(226,184,110,.3) centre -> rgba(206,156,78,.68) at 80 %.</summary>
        public static Texture2D SandVignette()
        {
            if (sandVignette != null) return sandVignette;
            const int W = 128, H = 72; var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float dx = (x + 0.5f - W * 0.5f) / (W * 0.5f), dy = (y + 0.5f - H * 0.55f) / (H * 0.5f), r = Mathf.Sqrt(dx * dx + dy * dy) / 1.2f;
                    float u = Mathf.Clamp01(r / 0.8f);
                    px[y * W + x] = Color.Lerp(new Color(226 / 255f, 184 / 255f, 110 / 255f, 0.3f), new Color(206 / 255f, 156 / 255f, 78 / 255f, 0.68f), u);
                }
            return sandVignette = Make("item_sandvig", W, H, px, false);
        }

        public static void Release()
        {
            foreach (var t in new[] { crate, halo, target, vignette, sand, sandVignette }) if (t != null) ItemMem.Kill(t);
            crate = halo = target = vignette = sand = sandVignette = null;
        }
    }
}

namespace DriftwoodGP
{
    /// <summary>Destroy that also works in EditMode tests.</summary>
    static class ItemMem
    {
        public static void Kill(UnityEngine.Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(o); else UnityEngine.Object.DestroyImmediate(o);
        }
    }
}
