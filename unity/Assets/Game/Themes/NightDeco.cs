// Night funfair set pieces (port of src/track/themes/night_deco.js): stars + moon halo, lamps, swaying lantern strings, neon signs + arch gates, ferris
// wheel, carousel, roller coaster with a moving train, moored boats, lighthouse with a sweeping beam, moon glitter + light reflections on the sea,
// fireworks, and ONE warm point light that follows the camera focus. Lit geometry is merged into one mesh, emissive geometry into one unlit mesh;
// glow sprites are additive (Glow.cs). Driven by TrackDef.extra["night"] (NightDef).
// Geometry is built with Mesher.Web() from the WEB numbers (frames through WFrame); GameObject transforms / glow sprites are Unity space: a web rotation
// (ry, rz) becomes (-ry, -rz) and positions go through Coord.P (see DecoKit.cs).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static class NightDeco
    {
        static readonly int[] NEON = { 0xff4fa8, 0x3ae8ff, 0xffd23f, 0x8a6bff, 0x6dff9c, 0xff8a3a };
        const int WARM = 0xffd890;
        static readonly string[][] SIGNS =
        {
            new[] { "MOONLIT MIDWAY", "#ff4fa8", "#3ae8ff" }, new[] { "SALT & SPARKLE", "#3ae8ff", "#ffffff" }, new[] { "TOKEN TOWN", "#ffd23f", "#ff8a3a" }, new[] { "WHIRLIGIG", "#ff4fa8", "#ffd23f" },
            new[] { "GLIMMER WHEEL", "#8a6bff", "#3ae8ff" }, new[] { "FRIED DOUGH PALACE", "#ff8a3a", "#ffe066" }, new[] { "LUCKY LANTERN", "#ff5a5a", "#ffd23f" }, new[] { "PIER 9 ARCADE", "#6dff9c", "#3ae8ff" },
        };

        /// <summary>Resources path of the baked sign-text masks (FontSetup writes Assets/Resources/Textures/NeonSignText.png: 1024x512, the 8 sign texts in the UI font, 512x128 tiles, canvas row order).</summary>
        public const string MaskResource = "Textures/NeonSignText";
        public static string[] SignTexts() { var o = new string[SIGNS.Length]; for (int i = 0; i < o.Length; i++) o[i] = SIGNS[i][0]; return o; }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static float Hash(double a, double b = 0, double c = 0) { return DecoKit.Hash(a, b, c); }
        static Vector3 U(Vector3 w) { return new Vector3(-w.x, w.y, w.z); }       // web point -> Unity point

        struct Halo { public float x, y, z, size, phase; public int color; public Halo(float x, float y, float z, int color, float size, float phase) { this.x = x; this.y = y; this.z = z; this.color = color; this.size = size; this.phase = phase; } }
        static GlowPt G(Halo h) { return new GlowPt(new Vector3(-h.x, h.y, h.z), h.color, h.size, h.phase); }
        static List<GlowPt> G(List<Halo> l) { var o = new List<GlowPt>(l.Count); foreach (var h in l) o.Add(G(h)); return o; }

        // ---------------------------------------------------------------- textures
        static float[] Blur(float[] src, int w, int h, int r)
        {
            var tmp = new float[src.Length]; var o = new float[src.Length]; float inv = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                float s = 0; for (int k = -r; k <= r; k++) s += src[y * w + Mathf.Clamp(k, 0, w - 1)];
                for (int x = 0; x < w; x++) { tmp[y * w + x] = s * inv; s += src[y * w + Mathf.Min(w - 1, x + r + 1)] - src[y * w + Mathf.Max(0, x - r)]; }
            }
            for (int x = 0; x < w; x++)
            {
                float s = 0; for (int k = -r; k <= r; k++) s += tmp[Mathf.Clamp(k, 0, h - 1) * w + x];
                for (int y = 0; y < h; y++) { o[y * w + x] = s * inv; s += tmp[Mathf.Min(h - 1, y + r + 1) * w + x] - tmp[Mathf.Max(0, y - r) * w + x]; }
            }
            return o;
        }

        static Color Hx(string s) { int v = Convert.ToInt32(s.Substring(1), 16); return Hex.Srgb(v); }

        /// <summary>The neon sign atlas (1024x512, 2 x 4 signs of 512x128): dark panel, glowing frame, glowing text. Canvas rows are flipped into texture rows.</summary>
        static Texture2D SignAtlas()
        {
            const int W = 1024, H = 512, cw = 512, ch = 128;
            var maskTex = Resources.Load<Texture2D>(MaskResource); Color32[] tmask = maskTex != null && maskTex.isReadable ? maskTex.GetPixels32() : null;
            var px = new Color[W * H]; var bg = Hex.Srgb(0x080b22); for (int i = 0; i < px.Length; i++) px[i] = bg;
            var panel = Hex.Srgb(0x0a0d2c);
            for (int n = 0; n < SIGNS.Length; n++)
            {
                string text = SIGNS[n][0]; Color c1 = Hx(SIGNS[n][1]), c2 = Hx(SIGNS[n][2]);
                int ox = (n % 2) * cw, oy = (n / 2) * ch;
                // frame (5 px stroke around the rect inset 10 px)
                var frame = new float[cw * ch];
                for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++)
                    {
                        bool outer = x >= 8 && x < cw - 8 && y >= 8 && y < ch - 8, inner = x >= 13 && x < cw - 13 && y >= 13 && y < ch - 13;
                        if (outer && !inner) frame[y * cw + x] = 1f;
                    }
                var frameGlow = Blur(frame, cw, ch, 6);
                // text: the UI font (Baloo 2), rasterised at edit time by FontSetup (same glyph outlines as the HUD) and shrunk to fit like the web canvas code;
                // the tiny pixel font is only the fallback when that mask texture is missing
                float[] mask;
                if (tmask != null)
                {
                    mask = new float[cw * ch];
                    for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++) mask[y * cw + x] = tmask[(H - 1 - (oy + y)) * W + ox + x].r / 255f;
                }
                else
                {
                    string t = text.Replace('&', ' ');
                    float cells = PixelFont.Cells(text), cell = Mathf.Min(7f, (cw - 60f) / cells);
                    float offX = (cw - cells * cell) / 2f, offY = (ch - 7 * cell) / 2f + 3f;
                    mask = PixelFont.Mask(t, cw, ch, cell, offX, offY);
                    int amp = text.IndexOf('&');
                    if (amp >= 0)
                    {
                        string[] rows = { "01100", "10010", "10100", "01000", "10101", "10010", "01101" };
                        for (int ry = 0; ry < 7; ry++) for (int rx = 0; rx < 5; rx++)
                            {
                                if (rows[ry][rx] != '1') continue;
                                float x0 = offX + (amp * 6 + rx) * cell, y0 = offY + ry * cell;
                                for (int y = Mathf.Max(0, Mathf.FloorToInt(y0)); y <= Mathf.Min(ch - 1, Mathf.CeilToInt(y0 + cell)); y++)
                                    for (int x = Mathf.Max(0, Mathf.FloorToInt(x0)); x <= Mathf.Min(cw - 1, Mathf.CeilToInt(x0 + cell)); x++)
                                    {
                                        float cx = Mathf.Clamp01(Mathf.Min(x + 1, x0 + cell) - Mathf.Max(x, x0)), cy = Mathf.Clamp01(Mathf.Min(y + 1, y0 + cell) - Mathf.Max(y, y0));
                                        mask[y * cw + x] = Mathf.Max(mask[y * cw + x], cx * cy);
                                    }
                            }
                    }
                }
                var soft = Blur(mask, cw, ch, 1);
                var tglow = Blur(Blur(mask, cw, ch, 7), cw, ch, 5);
                for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++)
                    {
                        int i = y * cw + x;
                        Color c = (x >= 4 && x < cw - 4 && y >= 4 && y < ch - 4) ? panel : bg;
                        c += c2 * (frameGlow[i] * 0.9f + frame[i] * 0.55f) + c1 * (Mathf.Min(1f, tglow[i] * 3.2f) * 0.75f + soft[i]);
                        c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                        float wv = soft[i] * 0.85f; c = Color.Lerp(c, Color.white, wv);
                        px[(oy + y) * W + (ox + x)] = c;
                    }
            }
            var flipped = new Color32[W * H];
            for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) flipped[(H - 1 - y) * W + x] = px[y * W + x];
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "neonSigns", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
            tex.SetPixels32(flipped); tex.Apply(true); return tex;
        }

        /// <summary>Light streak for water reflections: white, alpha ramps up near the shore end then fades, soft at the sides. Texture v = 1 at the top row.</summary>
        static Texture2D StreakTexture()
        {
            const int W = 32, H = 128; var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float g = y / (float)(H - 1);            // canvas y (0 = top)
                float a = g < 0.18f ? g / 0.18f * 0.9f : 0.9f * (1f - (g - 0.18f) / 0.82f);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)(W - 1); float k = 1f - Mathf.Abs(2f * u - 1f);
                    px[(H - 1 - y) * W + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a * k) * 255f));
                }
            }
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true, false) { name = "streak", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px); tex.Apply(true); return tex;
        }

        // ---------------------------------------------------------------- instanced rigid meshes (gondolas): one merged mesh, translated on the CPU
        sealed class MovingMesh
        {
            readonly Mesh mesh; readonly Vector3[] baseV, cur; readonly int per, n;
            public MovingMesh(Mesher one, int n, Func<int, Color> tint, float yawWeb, Transform parent, string name, Material mat, bool cast, Bounds bounds)
            {
                this.n = n; per = one.Vertices;
                var all = new Mesher(); var rot = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, -yawWeb * Mathf.Rad2Deg, 0f), Vector3.one);
                for (int i = 0; i < n; i++) all.AppendTransformed(one, rot, tint != null ? tint(i) : Color.white);
                mesh = all.Build(name); mesh.MarkDynamic(); baseV = mesh.vertices; cur = new Vector3[baseV.Length]; mesh.bounds = bounds;
                var go = MeshUtil.Make(name, parent, mesh, mat, cast, false); DecoKit.Own(go, mesh);
            }
            public void Set(int i, Vector3 off) { for (int v = 0; v < per; v++) cur[i * per + v] = baseV[i * per + v] + off; }
            public void Apply() { mesh.SetVertices(cur); }
        }

        // ---------------------------------------------------------------- the decorate
        public static void Decorate(DecorateContext ctx)
        {
            var track = ctx.track; var field = ctx.field; var theme = ctx.theme; var group = ctx.group; var rng = ctx.rng;
            object o; NightDef D = track.def.extra.TryGetValue("night", out o) ? o as NightDef : null; if (D == null) D = new NightDef();
            var lit = Mesher.Web(); var glow = Mesher.Web(); var halos = new List<Halo>();
            Func<float, float, float> hAt = (x, z) => DecoKit.HeightWeb(field, x, z);
            var updaters = ctx.updaters;

            // ---------------------------------------------------------------- stars + moon halo
            var stars = Glow.Stars(750, 3, group, "stars");
            var md = theme.sky.sunDir.normalized;                                  // web
            var moon = Glow.Points(new[] { new GlowPt(new Vector3(-md.x * 1400f, md.y * 1400f, md.z * 1400f), 0x45609e, 150f, 0f) }, new GlowOptions { atten = false, twinkle = 0f, sky = true }, group, "moonHalo");
            updaters.Add((dt, t, cam, focus, hasFocus) => { Glow.Follow(stars, cam); Glow.Follow(moon, cam); });

            // ---------------------------------------------------------------- lamps along the road (+ boosted halos for the boardwalk lamps)
            int M = Mathf.Max(16, Mathf.RoundToInt(track.length / 0.75f));
            Func<float, bool> isDeck = s => { RoadStyle st; return theme.road.styles.TryGetValue(track.StyleAt(s), out st) && st.deck; };
            Action<float, float, float, float> lamp = (x, y, z, h) =>
            {
                lit.Cyl(0.3f, 0.36f, 0.5f, 6, 0x23284a, new Xf { x = x, y = y + 0.25f, z = z });
                lit.Tube(V(x, y + 0.4f, z), V(x, y + h - 0.3f, z), 0.09f, 0.07f, 5, 0x2b3050);
                lit.Cyl(0.26f, 0.2f, 0.22f, 6, 0x23284a, new Xf { x = x, y = y + h - 0.2f, z = z });
                lit.Cone(0.4f, 0.3f, 6, 0x23284a, new Xf { x = x, y = y + h + 0.4f, z = z });
                glow.Add(Prim.Icosahedron(1f, 1), new Xf { x = x, y = y + h + 0.05f, z = z, sx = 0.3f, sy = 0.34f, sz = 0.3f }, 0xfff0b8);
                halos.Add(new Halo(x, y + h + 0.05f, z, WARM, 3.6f, Hash(x, z)));
            };
            {
                int side = 1;
                for (float s = 6; s < track.length - 3; s += D.lampEvery)
                {
                    if (isDeck(s)) continue;
                    var fr = WFrame.At(track, s); float lat = side * (fr.corridor + 1.0f);
                    lamp(fr.pos.x + fr.r.x * lat, track.HeightAt(fr.u, side * fr.corridor) - 0.25f, fr.pos.z + fr.r.z * lat, 5.2f);
                    side = -side;
                }
                // boardwalk lamps already exist (Track piles): add emissive bulbs + halos at the same spots
                for (int j = 0; j < M; j += 8)
                {
                    if ((j / 8) % 3 != 0) continue;
                    var fr = WFrame.At(track, j * track.length / M);
                    if (!isDeck(fr.s)) continue;
                    foreach (int sg in new[] { -1, 1 })
                    {
                        float x = fr.pos.x + fr.r.x * sg * (fr.corridor + 0.3f), z = fr.pos.z + fr.r.z * sg * (fr.corridor + 0.3f), y = track.HeightAt(fr.u, sg * fr.corridor) + 3.6f;
                        glow.Add(Prim.Icosahedron(1f, 1), new Xf { x = x, y = y, z = z, s = 0.36f }, 0xfff4c8);
                        halos.Add(new Halo(x, y, z, WARM, 4.2f, Hash(x, z, 2)));
                    }
                }
            }

            // ---------------------------------------------------------------- lantern strings across the road (swaying)
            if (D.strings.Count > 0)
            {
                var sm = Mesher.Web(); var ranges = new List<float[]>(); var pts = new List<GlowPt>();
                int[] LANT = { 0xff4f6a, 0xffb02e, 0x3ae8ff, 0xff6fd0, 0xffe066, 0x8a6bff, 0x6dff9c };
                for (int si = 0; si < D.strings.Count; si++)
                {
                    var fr = WFrame.At(track, D.strings[si]);
                    float half = fr.corridor + 0.7f, yTop = fr.pos.y + 7.0f, sag = 1.0f; const int N = 13;
                    var fwd = new Vector3(fr.f.x, 0, fr.f.z).normalized;
                    int v0 = sm.Vertices;
                    foreach (int sg in new[] { -1, 1 })       // poles (static, lit)
                    {
                        float px = fr.pos.x + fr.r.x * sg * half, pz = fr.pos.z + fr.r.z * sg * half, py = track.HeightAt(fr.u, sg * fr.corridor) - 0.3f;
                        lit.Tube(V(px, py, pz), V(px, yTop + 0.3f, pz), 0.11f, 0.08f, 5, 0x2b3050);
                        lit.Sphere(0.2f, 0x23284a, new Xf { x = px, y = yTop + 0.35f, z = pz }, 5, 4);
                    }
                    Vector3? prev = null;
                    for (int k = 0; k < N; k++)
                    {
                        float u = (float)k / (N - 1), lat = -half + 2 * half * u, y = yTop - sag * (1 - (2 * u - 1) * (2 * u - 1));
                        var p = V(fr.pos.x + fr.r.x * lat, y, fr.pos.z + fr.r.z * lat);
                        if (prev.HasValue) sm.Tube(prev.Value, p, 0.035f, 0.035f, 3, 0x1a1e3a);
                        prev = p;
                        int c = LANT[(k + si * 3) % LANT.Length]; float ly = y - 0.55f;
                        sm.Tube(p, V(p.x, ly + 0.3f, p.z), 0.02f, 0.02f, 3, 0x1a1e3a);
                        sm.Add(Prim.Icosahedron(1f, 1), new Xf { x = p.x, y = ly, z = p.z, sx = 0.3f, sy = 0.38f, sz = 0.3f }, c);
                        sm.Cone(0.12f, 0.2f, 5, 0x1a1e3a, new Xf { x = p.x, y = ly + 0.4f, z = p.z });
                        pts.Add(new GlowPt(V(-p.x, ly, p.z), c, 2.2f, Hash(si, k)).Swaying(-fwd.x, fwd.z, yTop, si * 1.7f));
                    }
                    ranges.Add(new[] { v0, sm.Vertices, -fwd.x, yTop, fwd.z, si * 1.7f });
                }
                var mesh = sm.Build("lanternStrings");
                var attrs = new Vector4[mesh.vertexCount];
                foreach (var r in ranges) for (int v = (int)r[0]; v < (int)r[1]; v++) attrs[v] = new Vector4(r[2], r[3], r[4], r[5]);
                mesh.SetUVs(1, attrs);
                Glow.SwayUnlit(mesh, 0.05f, group, "lanternStrings");
                Glow.Points(pts, new GlowOptions { twinkle = 0.12f, swayAmp = 0.05f, fogNear = 90f, fogFar = 520f }, group, "lanternGlow");
            }

            // ---------------------------------------------------------------- neon signs + arch gates
            var signQuads = new List<float[]>();     // cx, cy, cz, fx, fz, w, h, i   (web)
            Action<float, float, float, float, float, float, float, int> addSign = (cx, cy, cz, fx, fz, w, h, i) => signQuads.Add(new[] { cx, cy, cz, fx, fz, w, h, i });
            foreach (var a in D.arches)
            {
                var fr = WFrame.At(track, a.s);
                float half = fr.corridor + 1.2f, yb = fr.pos.y - 0.3f, yaw = fr.Yaw;
                foreach (int sg in new[] { -1, 1 })
                {
                    float x = fr.pos.x + fr.r.x * sg * half, z = fr.pos.z + fr.r.z * sg * half;
                    lit.Box(0.9f, 9.4f, 0.9f, 0x23284a, new Xf { x = x, y = yb + 4.2f, z = z, ry = yaw });
                    lit.Box(1.5f, 0.5f, 1.5f, 0x3a4170, new Xf { x = x, y = yb + 0.1f, z = z, ry = yaw });
                    glow.Box(0.16f, 9.0f, 0.16f, sg > 0 ? 0x3ae8ff : 0xff4fa8, new Xf { x = x - fr.r.x * sg * 0.5f, y = yb + 4.2f, z = z - fr.r.z * sg * 0.5f, ry = yaw });
                    glow.Box(0.16f, 9.0f, 0.16f, sg > 0 ? 0x3ae8ff : 0xff4fa8, new Xf { x = x + fr.f.x * 0.46f, y = yb + 4.2f, z = z + fr.f.z * 0.46f, ry = yaw });
                }
                float cy = yb + 8.0f, W = half * 2 + 1.2f;
                lit.Box(W, 0.9f, 0.9f, 0x23284a, new Xf { x = fr.pos.x, y = cy, z = fr.pos.z, ry = yaw });
                glow.Box(W - 0.4f, 0.14f, 0.2f, 0xff4fa8, new Xf { x = fr.pos.x, y = cy - 0.55f, z = fr.pos.z, ry = yaw });
                glow.Box(W - 0.4f, 0.14f, 0.2f, 0x3ae8ff, new Xf { x = fr.pos.x, y = cy + 0.55f, z = fr.pos.z, ry = yaw });
                for (int k = 0; k < 17; k++) halos.Add(new Halo(fr.pos.x + fr.r.x * (-half + (W - 1.2f) * k / 16f), cy - 0.55f, fr.pos.z + fr.r.z * (-half + (W - 1.2f) * k / 16f), (k & 1) != 0 ? 0xff4fa8 : 0x3ae8ff, 1.5f, k));
                float sw = Mathf.Min(W - 1.0f, 17f), sh = sw / 4f;
                lit.Box(sw + 0.4f, sh + 0.4f, 0.3f, 0x0a0d2c, new Xf { x = fr.pos.x, y = cy + 0.5f + sh / 2 + 0.2f, z = fr.pos.z, ry = yaw });
                addSign(fr.pos.x - fr.f.x * 0.2f, cy + 0.5f + sh / 2 + 0.2f, fr.pos.z - fr.f.z * 0.2f, -fr.f.x, -fr.f.z, sw, sh, a.sign);       // faces oncoming traffic
                addSign(fr.pos.x + fr.f.x * 0.2f, cy + 0.5f + sh / 2 + 0.2f, fr.pos.z + fr.f.z * 0.2f, fr.f.x, fr.f.z, sw, sh, a.sign);
                halos.Add(new Halo(fr.pos.x, cy + 0.5f + sh / 2, fr.pos.z, NEON[a.sign % 6], Mathf.Min(14f, sw * 0.8f), a.s));
            }
            foreach (var sg in D.signs)
            {
                var fr = WFrame.At(track, sg.s);
                float lat = sg.lat, x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat, g = Mathf.Max(hAt(x, z), track.HeightAt(fr.u, Mathf.Sign(lat) * fr.corridor) - 0.5f);
                float w = sg.w, h = w / 4f, yaw = fr.Yaw, yc = g + sg.up;
                foreach (int e in new[] { -1, 1 }) lit.Tube(V(x + fr.r.x * e * (w / 2 - 0.5f), g - 0.3f, z + fr.r.z * e * (w / 2 - 0.5f)), V(x + fr.r.x * e * (w / 2 - 0.5f), yc - h / 2, z + fr.r.z * e * (w / 2 - 0.5f)), 0.12f, 0.1f, 5, 0x2b3050);
                lit.Box(w + 0.4f, h + 0.4f, 0.3f, 0x0a0d2c, new Xf { x = x, y = yc, z = z, ry = yaw });
                addSign(x - fr.f.x * 0.2f, yc, z - fr.f.z * 0.2f, -fr.f.x, -fr.f.z, w, h, sg.i);
                halos.Add(new Halo(x, yc, z, NEON[sg.i % 6], w * 0.8f, sg.s));
            }
            if (signQuads.Count > 0)
            {
                var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>(); var col = new List<Color>();
                foreach (var q in signQuads)
                {
                    int bse = pos.Count; float rx = q[4], rz = -q[3];       // right-hand axis of a sign that faces (fx, fz)  (web)
                    foreach (var uvq in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
                    {
                        float u = uvq.x, v = uvq.y;
                        pos.Add(new Vector3(-(q[0] + rx * u * q[5] / 2), q[1] + v * q[6] / 2, q[2] + rz * u * q[5] / 2));
                        int c = (int)q[7] % 2, row = (int)q[7] / 2;
                        uv.Add(new Vector2((c + (u + 1) / 2 * 0.998f + 0.001f) / 2f, 1f - (row + 1 - (v + 1) / 2 * 0.998f - 0.001f) / 4f)); col.Add(Color.white);
                    }
                    // web winding (b, b+1, b+2) (b+1, b+3, b+2) with the mirror's swap
                    idx.Add(bse); idx.Add(bse + 2); idx.Add(bse + 1); idx.Add(bse + 1); idx.Add(bse + 2); idx.Add(bse + 3);
                }
                var smesh = new Mesh { name = "neonSigns" }; smesh.SetVertices(pos); smesh.SetUVs(0, uv); smesh.SetColors(col); smesh.SetIndices(idx, MeshTopology.Triangles, 0); smesh.RecalculateBounds();
                var tex = SignAtlas(); var mat = DWMaterials.New(DWMaterials.UnlitShader, "neonSigns"); mat.SetTexture("_MainTex", tex); mat.SetFloat("_Fog", 1f);
                var go = MeshUtil.Make("neonSigns", group, smesh, mat, false, false); DecoKit.Own(go, smesh, mat, tex);
            }

            // ---------------------------------------------------------------- ferris wheel
            if (D.wheel != null)
            {
                var W = D.wheel; float R = W.r, yaw = W.yaw, rpm = W.rpm;
                float g0 = hAt(W.x, W.z), hubY = g0 + R + 3.2f, cyw = Mathf.Cos(yaw), syw = Mathf.Sin(yaw);
                var right = V(cyw, 0, -syw); var axis = V(syw, 0, cyw);            // web: wheel plane spanned by right & up; axis = along the hub shaft
                var wg = new GameObject("ferrisWheel"); wg.transform.SetParent(group, false);
                wg.transform.position = U(V(W.x, hubY, W.z));
                var rim = Mesher.Web(); var rimGlow = Mesher.Web(); var wpts = new List<GlowPt>();
                const int N = 40; int[] rimC = { 0xff4fa8, 0x3ae8ff, 0xffd23f, 0x8a6bff };
                Func<float, float, float, Vector3> P2 = (a, rr, z) => V(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr, z);
                for (int k = 0; k < N; k++)
                {
                    float a0 = ((float)k / N) * Mathf.PI * 2f, a1 = ((float)(k + 1) / N) * Mathf.PI * 2f;
                    foreach (float z in new[] { -0.9f, 0.9f })
                    {
                        rimGlow.Tube(P2(a0, R, z), P2(a1, R, z), 0.16f, 0.16f, 4, rimC[(k / 2) % 4]);
                        rim.Tube(P2(a0, R - 1.3f, z), P2(a1, R - 1.3f, z), 0.12f, 0.12f, 4, 0x3a4272);
                    }
                    if (k % 2 == 0) rim.Tube(P2(a0, R - 1.3f, -0.9f), P2(a0, R, 0.9f), 0.07f, 0.07f, 3, 0x2f365e);
                    if (k % 2 == 0) rim.Tube(P2(a0, R, -0.9f), P2(a0, R - 1.3f, 0.9f), 0.07f, 0.07f, 3, 0x2f365e);
                }
                for (int k = 0; k < 20; k++)
                {
                    float a = ((float)k / 20) * Mathf.PI * 2f;
                    foreach (float z in new[] { -0.9f, 0.9f }) rim.Tube(V(0, 0, z), P2(a, R - 1.3f, z), 0.08f, 0.06f, 3, 0x3a4272);
                }
                rim.Cyl(1.6f, 1.6f, 2.4f, 10, 0x2b3050, new Xf { rx = Mathf.PI / 2f });
                rimGlow.Cyl(0.9f, 0.9f, 2.6f, 8, 0xff4fa8, new Xf { rx = Mathf.PI / 2f });
                for (int k = 0; k < 80; k++) { float a = ((float)k / 80) * Mathf.PI * 2f; foreach (float z in new[] { -0.9f, 0.9f }) wpts.Add(new GlowPt(V(-Mathf.Cos(a) * (R + 0.35f), Mathf.Sin(a) * (R + 0.35f), z), rimC[k % 4], 1.9f, (float)k / 80)); }
                wpts.Add(new GlowPt(V(0, 0, 0), 0xff4fa8, 11f, 0.3f));
                for (int k = 0; k < 20; k++) { float a = ((float)k / 20) * Mathf.PI * 2f; var p = P2(a, R * 0.55f, 0); wpts.Add(new GlowPt(V(-p.x, p.y, p.z), 0xffe9a8, 1.3f, (float)k / 20)); }
                DecoKit.LitMesh(rim, "wheelRim", wg.transform, true, false, false);
                DecoKit.GlowMesh(rimGlow, "wheelRimGlow", wg.transform);
                Glow.Points(wpts, new GlowOptions { twinkle = 0.35f, fogNear = 100f, fogFar = 600f }, wg.transform, "wheelBulbs");
                // A-frame legs (static)
                var hubW = V(W.x, hubY, W.z);
                foreach (float z in new[] { -2.2f, 2.2f }) foreach (int sg in new[] { -1, 1 })
                    {
                        var top = hubW + axis * z;
                        var foot = V(W.x, g0 - 0.5f, W.z) + axis * (z * 1.9f) + right * (sg * R * 0.62f);
                        lit.Tube(foot, top, 0.42f, 0.3f, 6, 0x4a5290);
                        lit.Box(2.2f, 0.6f, 2.2f, 0x2b3050, new Xf { x = foot.x, y = g0 + 0.1f, z = foot.z, ry = yaw });
                    }
                lit.Tube(hubW + axis * -2.4f, hubW + axis * 2.4f, 0.5f, 0.5f, 6, 0x2b3050);
                foreach (int sg in new[] { -1, 1 })
                    lit.Tube(V(W.x, g0 - 0.5f, W.z) + axis * -4.2f + right * (sg * R * 0.62f), V(W.x, g0 - 0.5f, W.z) + axis * 4.2f + right * (sg * R * 0.62f), 0.25f, 0.25f, 4, 0x3a4272);
                // gondolas (hang vertically, translated each frame)
                var gm = Mesher.Web(); var gg = Mesher.Web();
                gm.Box(2.2f, 1.5f, 1.7f, 0xff4fa8, new Xf { y = -1.35f }); gm.Box(2.5f, 0.25f, 2.0f, 0xfff0f6, new Xf { y = -0.5f }); gm.Cone(1.45f, 0.7f, 4, 0x3ae8ff, new Xf { y = -0.1f, ry = Mathf.PI / 4f });
                gm.Tube(V(0, 0, 0), V(0, -0.7f, 0), 0.06f, 0.06f, 3, 0x2b3050);
                gg.Box(1.8f, 0.7f, 1.74f, 0xffe9a8, new Xf { y = -1.3f });
                const int NG = 16; var bounds = new Bounds(U(hubW), new Vector3(2 * R + 12, 2 * R + 12, 2 * R + 12));
                Func<int, Color> tint = i => ColorOps.Lerp(Hex.Linear(NEON[i % 4]), Color.white, 0.15f);
                var gMov = new MovingMesh(gm, NG, tint, yaw, group, "gondolas", DWMaterials.Lit(false, false), true, bounds);
                var gGlow = new MovingMesh(gg, NG, null, yaw, group, "gondolaGlow", DWMaterials.Unlit(), false, bounds);
                halos.Add(new Halo(W.x, hubY, W.z, 0xff4fa8, 16f, 0f));
                updaters.Add((dt, t, cam, focus, hasFocus) =>
                {
                    float rot = t * rpm;
                    wg.transform.rotation = Quaternion.Euler(0f, -yaw * Mathf.Rad2Deg, -rot * Mathf.Rad2Deg);
                    for (int i = 0; i < NG; i++)
                    {
                        float a = rot + ((float)i / NG) * Mathf.PI * 2f;
                        var pw = hubW + right * (Mathf.Cos(a) * R) + V(0, 1, 0) * (Mathf.Sin(a) * R); var pu = U(pw);
                        gMov.Set(i, pu); gGlow.Set(i, pu);
                    }
                    gMov.Apply(); gGlow.Apply();
                });
            }

            // ---------------------------------------------------------------- carousel
            if (D.carousel != null)
            {
                float cx = D.carousel.x, cz = D.carousel.z, g0 = hAt(cx, cz), R = D.carousel.r;
                lit.Cyl(R, R + 0.4f, 0.9f, 16, 0x3a4170, new Xf { x = cx, y = g0 + 0.45f, z = cz });
                glow.Cyl(R + 0.05f, R + 0.05f, 0.14f, 16, 0xff4fa8, new Xf { x = cx, y = g0 + 0.95f, z = cz });
                var cg = new GameObject("carousel"); cg.transform.SetParent(group, false); cg.transform.position = U(V(cx, g0, cz));
                var top = Mesher.Web(); var topGlow = Mesher.Web(); var cpts = new List<GlowPt>();
                top.Cyl(0.55f, 0.55f, 6.6f, 8, 0xe9d8ff, new Xf { y = 3.6f });
                for (int k = 0; k < 16; k++)
                {
                    float a0 = ((float)k / 16) * Mathf.PI * 2f, a1 = ((float)(k + 1) / 16) * Mathf.PI * 2f; int c = (k & 1) != 0 ? 0xff4fa8 : 0xfff0f6;
                    var p0 = V(Mathf.Cos(a0) * (R + 0.6f), 6.4f, Mathf.Sin(a0) * (R + 0.6f)); var p1 = V(Mathf.Cos(a1) * (R + 0.6f), 6.4f, Mathf.Sin(a1) * (R + 0.6f));
                    top.Tri(V(0, 8.9f, 0), p1, p0, c);
                    top.Tri(p0, p1, V(p0.x, 5.9f, p0.z), c); top.Tri(p1, V(p1.x, 5.9f, p1.z), V(p0.x, 5.9f, p0.z), c);
                    topGlow.Add(Prim.Icosahedron(1f, 0), new Xf { x = Mathf.Cos(a0) * (R + 0.7f), y = 5.85f, z = Mathf.Sin(a0) * (R + 0.7f), s = 0.22f }, (k & 1) != 0 ? 0xffe066 : 0x3ae8ff);
                    cpts.Add(new GlowPt(V(-Mathf.Cos(a0) * (R + 0.7f), 5.85f, Mathf.Sin(a0) * (R + 0.7f)), (k & 1) != 0 ? 0xffe066 : 0x3ae8ff, 1.8f, (float)k / 16));
                }
                top.Cone(0.4f, 1.4f, 6, 0xffd23f, new Xf { y = 9.3f });
                top.Cyl(R + 0.5f, R + 0.5f, 0.3f, 16, 0x6a4fa8, new Xf { y = 5.5f });
                for (int k = 0; k < 8; k++)      // poles + horses
                {
                    float a = ((float)k / 8) * Mathf.PI * 2f, x = Mathf.Cos(a) * (R - 1.7f), z = Mathf.Sin(a) * (R - 1.7f), yw = -a, hy = 1.9f + (k % 2) * 0.5f;
                    top.Tube(V(x, 1.0f, z), V(x, 5.6f, z), 0.07f, 0.07f, 4, 0xffd23f);
                    int hc = new[] { 0xfff0f6, 0xff9ad0, 0x9fe8ff, 0xffe9a8 }[k % 4];
                    float ca = Mathf.Cos(a + Mathf.PI / 2f), sa = Mathf.Sin(a + Mathf.PI / 2f);
                    top.Box(0.45f, 0.7f, 1.5f, hc, new Xf { x = x, y = hy + 0.9f, z = z, ry = yw + Mathf.PI / 2f });
                    top.Box(0.35f, 0.8f, 0.45f, hc, new Xf { x = x + ca * 0.8f, y = hy + 1.45f, z = z + sa * 0.8f, ry = yw + Mathf.PI / 2f });
                    top.Box(0.3f, 0.3f, 0.5f, hc, new Xf { x = x + ca * 1.15f, y = hy + 1.75f, z = z + sa * 1.15f, ry = yw + Mathf.PI / 2f });
                    foreach (float lz in new[] { -0.55f, 0.55f }) top.Box(0.18f, 0.7f, 0.2f, hc, new Xf { x = x + ca * lz, y = hy + 0.4f, z = z + sa * lz, ry = yw });
                }
                DecoKit.LitMesh(top, "carouselTop", cg.transform, true, false, false);
                DecoKit.GlowMesh(topGlow, "carouselGlow", cg.transform);
                Glow.Points(cpts, new GlowOptions { twinkle = 0.3f }, cg.transform, "carouselBulbs");
                updaters.Add((dt, t, cam, focus, hasFocus) => { cg.transform.rotation = Quaternion.Euler(0f, -t * 0.5f * Mathf.Rad2Deg, 0f); });
                halos.Add(new Halo(cx, g0 + 6.6f, cz, 0xff7ad0, 12f, 0.6f));
            }

            // ---------------------------------------------------------------- roller coaster silhouette
            if (D.coaster != null)
            {
                var CO = D.coaster; float len = CO.len, h = CO.h, yaw = CO.yaw;
                float g0 = hAt(CO.x, CO.z), cy = Mathf.Cos(yaw), sy = Mathf.Sin(yaw);
                Func<float, float, float, Vector3> loc = (u, v, y) => V(CO.x + cy * u - sy * v, g0 + y, CO.z + sy * u + cy * v);
                var ptsC = new List<Vector3>();
                float[][] prof = { new[] { 0f, 7f }, new[] { 14f, 9f }, new[] { 30f, h }, new[] { 46f, h + 2 }, new[] { 56f, 8f }, new[] { 70f, 6f }, new[] { 84f, 22f }, new[] { 100f, 12f }, new[] { 112f, 20f }, new[] { 126f, 7f }, new[] { 140f, 10f }, new[] { len, 7f } };
                for (int i = 0; i < prof.Length; i++) ptsC.Add(loc(prof[i][0], Mathf.Sin(i * 1.3f) * 6f, prof[i][1]));
                var curve = new CatmullRomOpen(ptsC);
                var CM = Mesher.Web(); var CG = Mesher.Web();
                int n = Mathf.RoundToInt(curve.Length / 2.2f); var pl = new List<Vector3>(); var pr = new List<Vector3>();
                for (int i = 0; i <= n; i++)
                {
                    float u = (float)i / n; var p = curve.GetPoint(u); var tg = curve.GetTangent(u); var side = new Vector3(-tg.z, 0, tg.x).normalized;
                    pl.Add(p - side * 0.8f); pr.Add(p + side * 0.8f);
                    if (i % 2 == 0) CM.Box(2.0f, 0.14f, 0.34f, 0x5160b8, new Xf { x = p.x, y = p.y - 0.15f, z = p.z, ry = Mathf.Atan2(side.x, side.z) });
                    if (i % 5 == 0 && p.y > g0 + 3)      // lattice supports
                    {
                        var bse = V(p.x, g0 - 0.5f, p.z);
                        foreach (float sd in new[] { -0.9f, 0.9f }) CM.Tube(V(bse.x + side.x * sd * 1.6f, bse.y, bse.z + side.z * sd * 1.6f), V(p.x + side.x * sd * 0.8f, p.y - 0.2f, p.z + side.z * sd * 0.8f), 0.2f, 0.15f, 4, 0x5a6ad0);
                        if ((i / 5) % 2 == 0) CM.Tube(V(bse.x - side.x * 1.4f, bse.y + (p.y - g0) * 0.35f, bse.z - side.z * 1.4f), V(bse.x + side.x * 1.4f, bse.y + (p.y - g0) * 0.7f, bse.z + side.z * 1.4f), 0.08f, 0.08f, 3, 0x5a6ad0);
                    }
                    if (i % 2 == 0) halos.Add(new Halo(p.x, p.y + 0.5f, p.z, i % 4 == 0 ? 0xffe9a8 : 0x3ae8ff, 2.1f, i * 0.13f));
                }
                for (int i = 0; i < n; i++) { CM.Tube(pl[i], pl[i + 1], 0.16f, 0.16f, 3, 0x7f8fe8); CM.Tube(pr[i], pr[i + 1], 0.16f, 0.16f, 3, 0x7f8fe8); }
                // station
                var st2 = loc(2, 0, 0); var st4 = loc(2, 4.1f, 0);
                CM.Box(14, 5, 8, 0x2b3050, new Xf { x = st2.x, y = g0 + 2.5f, z = st2.z, ry = -yaw });
                CG.Box(12, 1.2f, 0.1f, 0xff4fa8, new Xf { x = st4.x, y = g0 + 4.2f, z = st4.z, ry = -yaw });
                var cmGo = DecoKit.LitMesh(CM, "coaster", group, true, false, false);
                DecoKit.GlowMesh(CG, "coasterGlow", group);
                // lit train
                var carM = new Mesher(); carM.Box(1.6f, 0.8f, 2.4f, 0xffd9a0); var carMesh = carM.Build("coasterCar");
                var cars = new Transform[4]; var carRoot = new GameObject("coasterTrain"); carRoot.transform.SetParent(group, false); DecoKit.Own(carRoot, carMesh);
                for (int i = 0; i < 4; i++) cars[i] = MeshUtil.Make("car", carRoot.transform, carMesh, DWMaterials.Unlit(), false, false).transform;
                updaters.Add((dt, t, cam, focus, hasFocus) =>
                {
                    float bs = (t * 0.035f) % 1f;
                    for (int i = 0; i < 4; i++)
                    {
                        float u = Mathf.Min(0.999f, Mathf.Max(0f, bs - i * 0.006f));
                        var p = curve.GetPoint(u); var tg = curve.GetTangent(u);
                        cars[i].SetPositionAndRotation(U(V(p.x, p.y + 0.6f, p.z)), Quaternion.FromToRotation(Vector3.forward, U(tg)));
                    }
                });
            }

            // ---------------------------------------------------------------- moored boats + reflections
            var reflect = new List<float[]>();        // x, z, len, w, colour
            foreach (var b in D.boats)
            {
                float x = b.x, z = b.z, yaw = b.yaw;
                lit.Box(7, 1.2f, 2.4f, 0x3a4170, new Xf { x = x, y = 0.15f, z = z, ry = yaw }); lit.Box(6.4f, 0.3f, 2.6f, 0xf0f4ff, new Xf { x = x, y = 0.85f, z = z, ry = yaw });
                lit.Box(2.6f, 1.3f, 1.8f, 0x5a4f9a, new Xf { x = x + Mathf.Cos(yaw) * -0.6f, y = 1.7f, z = z - Mathf.Sin(yaw) * -0.6f, ry = yaw });
                lit.Tube(V(x, 0.8f, z), V(x, 8.4f, z), 0.1f, 0.07f, 4, 0x2b3050);
                glow.Add(Prim.Icosahedron(1f, 1), new Xf { x = x + Mathf.Cos(yaw) * 3.6f, y = 1.9f, z = z - Mathf.Sin(yaw) * 3.6f, s = 0.3f }, 0xff5a5a);
                glow.Add(Prim.Icosahedron(1f, 1), new Xf { x = x, y = 8.6f, z = z, s = 0.32f }, 0xfff0b8);
                for (int k = 0; k < 7; k++) { float t = -3 + k; glow.Add(Prim.Icosahedron(1f, 0), new Xf { x = x + Mathf.Cos(yaw) * t * 1.0f, y = 2.2f - Mathf.Abs(t) * 0.1f, z = z - Mathf.Sin(yaw) * t, s = 0.16f }, NEON[k % 6]); }
                halos.Add(new Halo(x + Mathf.Cos(yaw) * 3.6f, 1.9f, z - Mathf.Sin(yaw) * 3.6f, 0xff5a5a, 2.6f, 1)); halos.Add(new Halo(x, 8.6f, z, 0xfff0b8, 3.4f, 2));
                reflect.Add(new[] { x, z + 9f, 12f, 3f, 0xfff0b8 });
            }

            // ---------------------------------------------------------------- lighthouse
            if (D.lighthouse != null)
            {
                float x = D.lighthouse.x, z = D.lighthouse.z, g0 = hAt(x, z); const float Hh = 26f;
                for (int i = 0; i < 6; i++) lit.Cyl(2.7f - 1.2f * (i + 1) / 6f, 2.7f - 1.2f * i / 6f, Hh / 6f, 10, (i & 1) != 0 ? 0xf4f6ff : 0xff5a6a, new Xf { x = x, y = g0 + (i + 0.5f) * Hh / 6f, z = z });
                lit.Cyl(2.2f, 1.8f, 0.6f, 10, 0x2b3050, new Xf { x = x, y = g0 + Hh + 0.3f, z = z }); lit.Cone(1.9f, 1.6f, 10, 0xff5a6a, new Xf { x = x, y = g0 + Hh + 3.1f, z = z }); lit.Box(5, 1.2f, 5, 0x4a5290, new Xf { x = x, y = g0 + 0.6f, z = z });
                glow.Cyl(1.2f, 1.2f, 1.7f, 10, 0xfff3b8, new Xf { x = x, y = g0 + Hh + 1.45f, z = z });
                halos.Add(new Halo(x, g0 + Hh + 1.45f, z, 0xfff3b8, 12f, 0f));
                // two opposite beams (open cones, wide end far away): built in Unity space, axis -x / +x (the web beams point +x / -x)
                var bp = new List<Vector3>(); var bn = new List<Vector3>(); var buv = new List<Vector2>(); var bi = new List<int>();
                const int seg = 16; const float len = 190f, r0 = 0.6f, r1 = 13f; float slope = (r0 - r1) / len;
                for (int k = 0; k < 2; k++)
                {
                    float dir = k == 0 ? -1f : 1f; int b0 = bp.Count;
                    for (int ring = 0; ring < 2; ring++)
                        for (int s = 0; s <= seg; s++)
                        {
                            float ph = (float)s / seg * Mathf.PI * 2f, cp = Mathf.Cos(ph), sp = Mathf.Sin(ph), rad = ring == 0 ? r0 : r1;
                            bp.Add(V(dir * (ring == 0 ? 0f : len), rad * cp, rad * sp)); bn.Add(V(-dir * slope, cp, sp).normalized); buv.Add(new Vector2((float)s / seg, ring == 0 ? 0f : 1f));
                        }
                    for (int s = 0; s < seg; s++) { int a = b0 + s, b = b0 + s + 1, c = b0 + seg + 1 + s, d = b0 + seg + 2 + s; bi.Add(a); bi.Add(c); bi.Add(b); bi.Add(b); bi.Add(c); bi.Add(d); }
                }
                var bmesh = new Mesh { name = "beam" }; bmesh.SetVertices(bp); bmesh.SetNormals(bn); bmesh.SetUVs(0, buv); bmesh.SetIndices(bi, MeshTopology.Triangles, 0); bmesh.RecalculateBounds();
                var bmat = DWMaterials.New("Driftwood/Beam", "beam");
                var beam = MeshUtil.Make("lighthouseBeam", group, bmesh, bmat, false, false); DecoKit.Own(beam, bmesh, bmat);
                beam.transform.position = U(V(x, g0 + Hh + 1.45f, z));
                updaters.Add((dt, t, cam, focus, hasFocus) => { beam.transform.rotation = Quaternion.Euler(0f, -t * 0.45f * Mathf.Rad2Deg, 0f); });
            }

            // ---------------------------------------------------------------- merged lit / glow meshes
            DecoKit.LitMesh(lit, "funfairLit", group, true, true, false);
            if (glow.Triangles > 0) DecoKit.GlowMesh(glow, "funfairGlow", group);
            Glow.Points(G(halos), new GlowOptions { twinkle = 0.1f, fogNear = 100f, fogFar = 560f }, group, "halos");

            // ---------------------------------------------------------------- sea: moon glitter, light reflections
            {
                float coast = D.coastZ; var glitter = new List<GlowPt>();
                float mxz = Mathf.Sqrt(md.x * md.x + md.z * md.z); float mx = md.x / mxz, mz = md.z / mxz;
                for (int k = 0; k < 220; k++)
                {
                    float d = 18f + Mathf.Pow((float)rng.Next(), 0.8f) * 420f, wdt = 3f + d * 0.05f;
                    float px = D.moonX + mx * d + (-mz) * ((float)rng.Next() - 0.5f) * 2f * wdt, pz = coast + 6f + mz * d + mx * ((float)rng.Next() - 0.5f) * 2f * wdt;
                    float sz = 0.9f + (float)rng.Next() * 1.2f, ph = (float)rng.Next();
                    glitter.Add(new GlowPt(V(-px, 0.15f, pz), 0xcfdcff, sz, ph));
                }
                Glow.Points(glitter, new GlowOptions { twinkle = 0.9f, fogNear = 200f, fogFar = 700f }, group, "moonGlitter");
                // vertical streaks of the lamps / wheel on the water
                var lampX = new List<float>(); for (float s = 0; s < 250; s += 14) lampX.Add(WFrame.At(track, s).pos.x);
                for (int i = 0; i < lampX.Count; i++) reflect.Add(new[] { lampX[i], coast + 5 + (i % 3) * 2, 9f, 1.4f, WARM });
                if (D.wheel != null) for (int k = -3; k <= 3; k++) reflect.Add(new[] { D.wheel.x + k * 7, coast + 8 + Mathf.Abs(k) * 1.5f, 22f, 1.8f, NEON[(k + 3) % 4] });
                if (reflect.Count > 0)
                {
                    var pos = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color>(); var idx = new List<int>();
                    foreach (var r in reflect)
                    {
                        float rx = r[0], rz = r[1] + r[2] / 2f, len = r[2], w = r[3]; var c = Hex.Linear((int)r[4]); int b0 = pos.Count;
                        foreach (var uvq in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
                        {
                            pos.Add(new Vector3(-(rx + w * (uvq.x - 0.5f)), 0.12f, rz + len * (0.5f - uvq.y))); uv.Add(uvq); col.Add(c);
                        }
                        idx.Add(b0); idx.Add(b0 + 2); idx.Add(b0 + 1); idx.Add(b0 + 1); idx.Add(b0 + 2); idx.Add(b0 + 3);
                    }
                    var rmesh = new Mesh { name = "reflections" }; rmesh.SetVertices(pos); rmesh.SetUVs(0, uv); rmesh.SetColors(col); rmesh.SetIndices(idx, MeshTopology.Triangles, 0); rmesh.RecalculateBounds();
                    var tex = StreakTexture(); var mat = DWMaterials.New(DWMaterials.UnlitShader, "reflections");
                    mat.SetTexture("_MainTex", tex); mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                    mat.SetFloat("_ZWrite", 0f); mat.SetFloat("_Cull", 0f); mat.SetFloat("_Fog", 1f); mat.renderQueue = 3002;
                    var go = MeshUtil.Make("reflections", group, rmesh, mat, false, false); DecoKit.Own(go, rmesh, mat, tex);
                    updaters.Add((dt, t, cam, focus, hasFocus) => { mat.SetVector("_Color", new Vector4(1f, 1f, 1f, 0.62f + 0.18f * Mathf.Sin(t * 1.7f))); });
                }
            }

            // ---------------------------------------------------------------- fireworks over the sea and the park
            if (D.fireworks.Count > 0)
            {
                int[][] pal = { new[] { 0xff4fa8, 0xffd23f }, new[] { 0x3ae8ff, 0xffffff }, new[] { 0x8a6bff, 0xff4fa8 }, new[] { 0x6dff9c, 0xffd23f }, new[] { 0xffb02e, 0xff4f4f }, new[] { 0xffffff, 0x7fc8ff } };
                string[] kinds = { "sphere", "ring", "willow", "palm", "sphere", "ring" };
                var bursts = new List<Burst>();
                for (int i = 0; i < D.fireworks.Count; i++)
                {
                    var f = D.fireworks[i]; var c = pal[i % pal.Length];
                    bursts.Add(new Burst { pos = new Vector3(-f[0], f[1], f[2]), color = c[0], color2 = c[1], t0 = (i * 2.3f) % 13f, period = 11 + (i % 4), count = 80, speed = 105 + (i % 3) * 10, kind = kinds[i % kinds.Length], size = 3.4f, life = 2.8f });
                }
                Glow.Fireworks(bursts, 5, group);
            }

            // ---------------------------------------------------------------- one warm dynamic light that follows the camera focus
            if (D.followLight)
            {
                var col = Hex.Linear(0xffa860) * (D.followLightIntensity / Mathf.PI);
                Shader.SetGlobalVector("_DW_PtColor", Vector4.zero);
                updaters.Add((dt, t, cam, focus, hasFocus) =>
                {
                    if (!hasFocus) return;
                    Shader.SetGlobalVector("_DW_PtPos", new Vector4(focus.x, focus.y + 6.5f, focus.z, 46f));
                    Shader.SetGlobalVector("_DW_PtColor", new Vector4(col.r, col.g, col.b, 0f));
                });
                var holder = new GameObject("followLight"); holder.transform.SetParent(group, false);
                DecoKit.OnDestroyed(holder, () => Shader.SetGlobalVector("_DW_PtColor", Vector4.zero));
            }
        }
    }
}
