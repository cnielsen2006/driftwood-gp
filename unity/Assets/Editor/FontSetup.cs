// FontSetup: turns Assets/Fonts/Baloo2-ExtraBold.ttf (SIL OFL, see Assets/Fonts/README.txt) into everything the UI needs. Idempotent; called from ProjectSetup.Run
// (and runnable alone: tools/unity.sh run DriftwoodGP.Editor.FontSetup.Run).
//   Assets/Fonts/Baloo2-ExtraBold SDF.asset          UI Toolkit font asset (TextCore, dynamic SDF atlas, Latin pre-populated)
//   Assets/Settings/DriftwoodTheme.tss               default theme + a rule that applies the font to every element (inherited by all text)
//   Assets/Resources/Textures/DriftwoodBanner.png    the start gantry banner: "DRIFTWOOD GP" rasterised with the same font (FontEngine), see ProcTextures.ComposeBanner
// The font asset is also referenced by the theme, so it is included in player builds without any Resources / scene reference.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace DriftwoodGP.Editor
{
    public static class FontSetup
    {
        public const string TtfPath = "Assets/Fonts/Baloo2-ExtraBold.ttf", AssetPath = "Assets/Fonts/Baloo2-ExtraBold SDF.asset";
        public const string ThemePath = "Assets/Settings/DriftwoodTheme.tss", BannerPath = "Assets/Resources/Textures/DriftwoodBanner.png";
        const string Latin = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~ ×–—‘’“”•…";

        public static void Run()
        {
            Directory.CreateDirectory("Assets/Fonts"); Directory.CreateDirectory("Assets/Resources/Textures"); Directory.CreateDirectory("Assets/Settings");
            AssetDatabase.ImportAsset(TtfPath, ImportAssetOptions.ForceSynchronousImport);
            var font = AssetDatabase.LoadAssetAtPath<Font>(TtfPath);
            if (font == null) { Debug.LogError("[FontSetup] " + TtfPath + " not found"); return; }
            CreateFontAsset(font);
            WriteTheme();
            BakeBanner(font);
            BakeSignMasks(font);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[FontSetup] done");
        }

        // ---------------------------------------------------------------- UI Toolkit font asset
        static void CreateFontAsset(Font font)
        {
            var fa = AssetDatabase.LoadAssetAtPath<FontAsset>(AssetPath);
            string hash = System.BitConverter.ToString(System.Security.Cryptography.MD5.Create().ComputeHash(File.ReadAllBytes(TtfPath)));    // the .asset's importer userData remembers which TTF build it was made from
            var imp0 = fa != null ? AssetImporter.GetAtPath(AssetPath) : null;
            if (fa != null && fa.sourceFontFile == font && imp0 != null && imp0.userData == hash) return;      // up to date
            if (fa != null) AssetDatabase.DeleteAsset(AssetPath);
            fa = FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            fa.name = "Baloo2-ExtraBold SDF";
            string missing; fa.TryAddCharacters(Latin, out missing);
            if (!string.IsNullOrEmpty(missing)) Debug.LogWarning("[FontSetup] characters not in the font: " + missing);
            AssetDatabase.CreateAsset(fa, AssetPath);
            // the atlas texture(s) and the material are sub-assets of the font asset (like TextMesh Pro / the Font Asset Creator)
            if (fa.material != null) { fa.material.name = "Baloo2-ExtraBold SDF Material"; AssetDatabase.AddObjectToAsset(fa.material, fa); }
            foreach (var t in fa.atlasTextures) if (t != null) { t.name = "Baloo2-ExtraBold SDF Atlas"; AssetDatabase.AddObjectToAsset(t, fa); }
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            var imp = AssetImporter.GetAtPath(AssetPath); if (imp != null) { imp.userData = hash; imp.SaveAndReimport(); }
            Debug.Log("[FontSetup] created " + AssetPath);
        }

        // ---------------------------------------------------------------- theme
        static void WriteTheme()
        {
            string tss = "@import url(\"unity-theme://default\");\n\n/* Baloo 2 ExtraBold everywhere (text properties inherit; the explicit rule beats the default theme's per-control fonts). See Assets/Fonts/README.txt. */\n" +
                         "* { -unity-font-definition: url(\"/" + AssetPath + "\"); -unity-font-style: normal; }\n";
            if (!File.Exists(ThemePath) || File.ReadAllText(ThemePath) != tss) { File.WriteAllText(ThemePath, tss); AssetDatabase.ImportAsset(ThemePath, ImportAssetOptions.ForceSynchronousImport); }
        }

        // ---------------------------------------------------------------- neon sign text (Lantern Pier)
        public const string SignMaskPath = "Assets/Resources/Textures/NeonSignText.png";
        /// <summary>The 8 neon sign texts in the UI font: 1024x512 atlas of 512x128 tiles (canvas row order, grey = coverage), font size shrunk until the ink fits like the web canvas code
        /// (64 px down to 20 px in steps of 2 until it is at most 452 px wide), centred on y = 67 (web: middle baseline at ch / 2 + 3).</summary>
        static void BakeSignMasks(Font font)
        {
            const int W = 1024, H = 512, cw = 512, ch = 128;
            var texts = NightDeco.SignTexts(); var px = new Color32[W * H];
            for (int n = 0; n < texts.Length; n++)
            {
                float[] mask = null;
                for (int fs = 64; fs >= 20; fs -= 2)
                {
                    mask = RasterText(font, texts[n], fs, cw, ch, 67f); if (mask == null) break;
                    int minX = cw, maxX = -1; for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) if (mask[y * cw + x] > 0.04f) { if (x < minX) minX = x; if (x > maxX) maxX = x; }
                    if (maxX - minX + 1 <= cw - 60) break;
                }
                if (mask == null) { Debug.LogError("[FontSetup] sign text '" + texts[n] + "' could not be rasterised"); return; }
                int ox = (n % 2) * cw, oy = (n / 2) * ch;
                for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) { byte v = (byte)Mathf.RoundToInt(Mathf.Clamp01(mask[y * cw + x]) * 255f); px[(H - 1 - (oy + y)) * W + ox + x] = new Color32(v, v, v, 255); }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false, true); tex.SetPixels32(px);
            byte[] png = tex.EncodeToPNG(); Object.DestroyImmediate(tex);
            if (!File.Exists(SignMaskPath) || !Same(File.ReadAllBytes(SignMaskPath), png)) File.WriteAllBytes(SignMaskPath, png);
            AssetDatabase.ImportAsset(SignMaskPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(SignMaskPath);
            if (imp != null && (!imp.isReadable || imp.sRGBTexture || imp.mipmapEnabled || imp.textureCompression != TextureImporterCompression.Uncompressed))
            {
                imp.textureType = TextureImporterType.Default; imp.sRGBTexture = false; imp.isReadable = true; imp.mipmapEnabled = false; imp.wrapMode = TextureWrapMode.Clamp;
                imp.textureCompression = TextureImporterCompression.Uncompressed; imp.npotScale = TextureImporterNPOTScale.None; imp.SaveAndReimport();
            }
        }

        // ---------------------------------------------------------------- start gantry banner
        static void BakeBanner(Font font)
        {
            float[] mask = RasterText(font, "DRIFTWOOD GP", 84, ProcTextures.BannerW, ProcTextures.BannerH);
            if (mask == null) { Debug.LogError("[FontSetup] banner text could not be rasterised"); return; }
            var px = ProcTextures.ComposeBanner(mask);
            var tex = new Texture2D(ProcTextures.BannerW, ProcTextures.BannerH, TextureFormat.RGBA32, false, false);
            tex.SetPixels32(px);
            byte[] png = tex.EncodeToPNG(); Object.DestroyImmediate(tex);
            if (!File.Exists(BannerPath) || !Same(File.ReadAllBytes(BannerPath), png)) File.WriteAllBytes(BannerPath, png);
            AssetDatabase.ImportAsset(BannerPath, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(BannerPath);
            if (imp != null && (!imp.mipmapEnabled || imp.wrapMode != TextureWrapMode.Clamp || imp.anisoLevel != 4 || !imp.sRGBTexture || imp.textureCompression != TextureImporterCompression.Uncompressed))
            {
                imp.textureType = TextureImporterType.Default; imp.sRGBTexture = true; imp.mipmapEnabled = true; imp.wrapMode = TextureWrapMode.Clamp; imp.filterMode = FilterMode.Bilinear;
                imp.anisoLevel = 4; imp.textureCompression = TextureImporterCompression.Uncompressed; imp.alphaIsTransparency = false; imp.npotScale = TextureImporterNPOTScale.None;
                imp.SaveAndReimport();
            }
        }

        static bool Same(byte[] a, byte[] b) { if (a.Length != b.Length) return false; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false; return true; }

        /// <summary>Coverage mask (w x h, 0..1, row 0 = TOP) of `text` at `px` pixels per em, centred horizontally and (ink-wise) vertically around y = 70.
        /// Rasterised through a temporary SMOOTH (anti-aliased coverage) FontAsset, so it uses exactly the same glyph outlines as the UI font.</summary>
        static float[] RasterText(Font font, string text, int px, int w, int h, float centerY = 70f)
        {
            var tmp = FontAsset.CreateFontAsset(font, px, 4, GlyphRenderMode.SMOOTH, 1024, 512, AtlasPopulationMode.Dynamic, false);
            if (tmp == null) return null;
            string missing; tmp.TryAddCharacters(text, out missing);
            var atlas = tmp.atlasTexture; if (atlas == null || !atlas.isReadable) { Object.DestroyImmediate(tmp); return null; }
            int AW = atlas.width, bpp = atlas.format == TextureFormat.Alpha8 || atlas.format == TextureFormat.R8 ? 1 : 0;
            if (bpp == 0) { Debug.LogError("[FontSetup] unexpected glyph atlas format " + atlas.format); Object.DestroyImmediate(tmp); return null; }
            var raw = atlas.GetRawTextureData<byte>();
            // layout: pen advances by each glyph's advance (no kerning); y up from the baseline
            float pen = 0f; var place = new List<KeyValuePair<Glyph, float>>(); float minY = 1e9f, maxY = -1e9f;
            foreach (char ch in text)
            {
                if (ch == ' ') { pen += px * 0.28f; continue; }
                uint gi; Glyph g = null;
#pragma warning disable CS0618      // glyphLookupTable is the only accessor that exposes a glyph's atlas rectangle (TryGetGlyphMetrics has no rect); editor-time only
                if (!tmp.TryGetGlyphIndex(ch, out gi) || !tmp.glyphLookupTable.TryGetValue(gi, out g) || g == null) continue;
#pragma warning restore CS0618
                place.Add(new KeyValuePair<Glyph, float>(g, pen + g.metrics.horizontalBearingX));
                minY = Mathf.Min(minY, g.metrics.horizontalBearingY - g.metrics.height); maxY = Mathf.Max(maxY, g.metrics.horizontalBearingY);
                pen += g.metrics.horizontalAdvance;
            }
            if (place.Count == 0) { Object.DestroyImmediate(tmp); return null; }
            float left = place[0].Value, right = 0f;
            foreach (var kv in place) right = Mathf.Max(right, kv.Value + kv.Key.metrics.width);
            float ox = (w - (right - left)) / 2f - left;                      // centre the ink horizontally
            float baseline = centerY + (maxY + minY) / 2f;                          // ink centred on y = 70 (web banner: middle baseline at 70 of 128)
            var mask = new float[w * h];
            foreach (var kv in place)
            {
                var g = kv.Key; var r = g.glyphRect;
                for (int yy = 0; yy < r.height; yy++)
                {
                    int my = Mathf.RoundToInt(baseline - g.metrics.horizontalBearingY + yy);          // row from the top
                    if (my < 0 || my >= h) continue;
                    int ay = r.y + (r.height - 1 - yy);                                                  // atlas rows are bottom-up
                    for (int xx = 0; xx < r.width; xx++)
                    {
                        int mx = Mathf.RoundToInt(kv.Value + ox + xx); if (mx < 0 || mx >= w) continue;
                        float a = raw[ay * AW + r.x + xx] / 255f;
                        if (a > mask[my * w + mx]) mask[my * w + mx] = a;
                    }
                }
            }
            Object.DestroyImmediate(tmp);
            return mask;
        }
    }
}
