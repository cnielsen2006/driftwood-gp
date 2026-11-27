// Jungle set pieces (port of src/track/themes/jungle_deco.js): stone arch bridges over the lower road / river, temple gateways, step pyramid,
// statue head, torches, waterfall + upper river, god-rays and drifting fireflies. All stone is merged into one lit mesh, flames / gems into one
// unlit mesh. Driven by TrackDef.extra["jungle"] (JungleDef) and track.def.terrain.extra fall / river.
// The stone / glow builders are Mesher.Web() meshes: every number below is a WEB coordinate copied from the web code (frames come through WFrame).
// The waterfall sheet, rocks, river ribbon and god-rays are built from Unity-space grid positions / mirrored by hand (see comments).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static class JungleDeco
    {
        static readonly int[] STONE = { 0xa9a58d, 0x9b9780, 0xb5b097, 0x8f8c76, 0xa39f88 };
        static readonly int[] MOSS = { 0x5f8a3e, 0x6f9a48, 0x7aa850, 0x4f7a34 };
        const int TEAL = 0x2fb5a8, GOLD = 0xe0a13a;
        const float WATER_LEVEL = JungleTheme.WATER_LEVEL;

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }
        static float Hash(double a, double b = 0, double c = 0) { return DecoKit.Hash(a, b, c); }
        static int Col(int i, int j, float mossy = 0.25f)
        {
            float h = Hash(i, j, 3);
            return h < mossy ? MOSS[((int)(h * 40f)) % 4] : STONE[(int)(Hash(j, i, 9) * 5f)];
        }

        struct Halo { public float x, y, z, size, phase; public int color; public Halo(float x, float y, float z, int color, float size, float phase) { this.x = x; this.y = y; this.z = z; this.color = color; this.size = size; this.phase = phase; } }
        static GlowPt ToGlow(Halo h) { return new GlowPt(new Vector3(-h.x, h.y, h.z), h.color, h.size, h.phase); }

        /// <summary>A 3D hanging vine (tube segments + leaves) into mesher m.</summary>
        static void Vine(Mesher m, float x, float y, float z, float len, float seed = 0f)
        {
            float px = x, py = y, pz = z; const int n = 4;
            for (int k = 1; k <= n; k++)
            {
                float t = (float)k / n, nx = x + Mathf.Sin(t * 5f + seed) * 0.25f, nz = z + Mathf.Cos(t * 4f + seed) * 0.25f, ny = y - len * t;
                m.Tube(V(px, py, pz), V(nx, ny, nz), 0.05f, 0.04f, 4, 0x2f7a35);
                if (k % 2 == 0) m.Tri(V(nx, ny, nz), V(nx + 0.38f, ny - 0.15f, nz + 0.05f), V(nx + 0.05f, ny - 0.42f, nz + 0.32f), 0x5cb64e);
                px = nx; py = ny; pz = nz;
            }
        }

        /// <summary>Blocky stone surface from a parametric patch. Pf(u,v) -> point, nu x nv blocks, outward normal n.</summary>
        static void Blocks(Mesher m, Func<float, float, Vector3> Pf, int nu, int nv, Vector3 n, int seed, float mossBias = 0f)
        {
            for (int i = 0; i < nu; i++) for (int j = 0; j < nv; j++)
                {
                    int c = Col(i + seed, j, 0.14f + mossBias * (1f - (float)j / nv));
                    m.Quad(Pf((float)i / nu, (float)j / nv), Pf((float)(i + 1) / nu, (float)j / nv), Pf((float)i / nu, (float)(j + 1) / nv), Pf((float)(i + 1) / nu, (float)(j + 1) / nv), c, n);
                }
        }

        static int Round(float v) { return Mathf.FloorToInt(v + 0.5f); }

        public static void Decorate(DecorateContext ctx)
        {
            var track = ctx.track; var field = ctx.field; var theme = ctx.theme; var group = ctx.group;
            object o; JungleDef def = track.def.extra.TryGetValue("jungle", out o) ? o as JungleDef : null; if (def == null) def = new JungleDef();
            var stone = Mesher.Web(); var glow = Mesher.Web();
            var halos = new List<Halo>();
            Func<float, float, float> hAt = (x, z) => DecoKit.HeightWeb(field, x, z);

            // ---------------------------------------------------------------- torches
            Action<float, float, float, float, bool> torch = (x, y, z, h, halo) =>
            {
                stone.Tube(V(x, y - 0.2f, z), V(x, y + h, z), 0.11f, 0.08f, 5, 0x5a3f27);
                stone.Cyl(0.32f, 0.14f, 0.3f, 6, 0x6f6a58, new Xf { x = x, y = y + h + 0.1f, z = z });
                glow.Cone(0.26f, 0.75f, 5, 0xff8a1f, new Xf { x = x, y = y + h + 0.62f, z = z });
                glow.Cone(0.14f, 0.5f, 5, 0xffe27a, new Xf { x = x, y = y + h + 0.5f, z = z });
                if (halo) halos.Add(new Halo(x, y + h + 0.7f, z, 0xff8a2c, 3.4f, Hash(x, z, 1)));
            };

            // ---------------------------------------------------------------- stone arch bridges (road over road / river)
            foreach (var b in def.bridges)
            {
                float sc = b.s, half = b.half, tot = b.total, thick = b.thick, bse = b.bse;
                var frs = DecoKit.Frames(track, sc - tot, sc + tot, 1.5f);
                var c0 = frs[frs.Count / 2];
                float cb = c0.corridor + 0.45f;                       // deck half width incl. parapet
                float ycrown = c0.pos.y - thick;
                Func<float, float> soffit = ds => { float tt = Mathf.Min(1f, Mathf.Abs(ds) / half); return b.yS + (ycrown - b.yS) * (1f - tt * tt); };
                var down = V(0, -1, 0);
                Func<WFrame, float, float, Vector3> at = (fr, lat, y) => V(fr.pos.x + fr.r.x * lat, y, fr.pos.z + fr.r.z * lat);
                for (int j = 0; j < frs.Count - 1; j++)
                {
                    var a = frs[j]; var c = frs[j + 1];
                    float da = a.s - sc, dc = c.s - sc;
                    bool inA = Mathf.Abs(da) <= half + 1e-3f, inC = Mathf.Abs(dc) <= half + 1e-3f;
                    float topA = track.HeightAt(a.u, cb) - 0.6f, topC = track.HeightAt(c.u, cb) - 0.6f;
                    float topAl = track.HeightAt(a.u, -cb) - 0.6f, topCl = track.HeightAt(c.u, -cb) - 0.6f;
                    float yA = inA ? soffit(da) : bse, yC = inC ? soffit(dc) : bse;
                    // outer faces (stone block courses)
                    for (int side = 0; side < 2; side++)
                    {
                        float sg = side == 0 ? 1f : -1f, tA = side == 0 ? topA : topAl, tC = side == 0 ? topC : topCl;
                        int nv = Mathf.Max(1, Round(((tA + tC) / 2f - (yA + yC) / 2f) / 0.95f));
                        Blocks(stone, (u, v) => at(u < 0.5f ? a : c, sg * cb, MathX.Lerp(u < 0.5f ? yA : yC, u < 0.5f ? tA : tC, v)), 1, nv, V(a.r.x * sg, 0, a.r.z * sg), j * 3 + (sg > 0 ? 1 : 7), 0.35f);
                    }
                    // soffit (underside) - only where the deck is open
                    if (inA && inC)
                    {
                        const int nu = 6;
                        for (int i = 0; i < nu; i++)
                        {
                            float l0 = -cb + (2 * cb * i) / nu, l1 = -cb + (2 * cb * (i + 1)) / nu;
                            stone.Quad(at(a, l0, yA), at(a, l1, yA), at(c, l0, yC), at(c, l1, yC), Col(i + j * 5, j, 0.1f), down);
                        }
                        // voussoir band along both portal edges (protruding ring of lighter stones)
                        foreach (int sg in new[] { -1, 1 })
                        {
                            int cc = (j & 1) != 0 ? 0xd2ccb2 : 0xbab49a; float oo = cb + 0.3f;
                            stone.Quad(at(a, sg * oo, yA), at(a, sg * oo, yA + 0.65f), at(c, sg * oo, yC), at(c, sg * oo, yC + 0.65f), cc, V(a.r.x * sg, 0, a.r.z * sg));
                            stone.Quad(at(a, sg * cb, yA), at(a, sg * oo, yA), at(c, sg * cb, yC), at(c, sg * oo, yC), cc, down);
                            stone.Quad(at(a, sg * cb, yA + 0.65f), at(a, sg * oo, yA + 0.65f), at(c, sg * cb, yC + 0.65f), at(c, sg * oo, yC + 0.65f), cc, V(0, 1, 0));
                        }
                        if (j % 5 == 2) Vine(stone, a.pos.x + a.r.x * (Hash(j, 1) - 0.5f) * cb * 1.6f, yA, a.pos.z + a.r.z * (Hash(j, 1) - 0.5f) * cb * 1.6f, 1.2f + Hash(j, 2) * 1.3f, j);
                    }
                }
                // pier faces
                foreach (int sgn in new[] { -1, 1 })
                {
                    var fr = WFrame.At(track, sc + sgn * half);
                    var nrm = V(-fr.f.x * sgn, 0, -fr.f.z * sgn);
                    float yTop = soffit(sgn * half);
                    Blocks(stone, (u, v) => at(fr, -cb + 2 * cb * u, MathX.Lerp(bse + 3, yTop, v)), 8, Mathf.Max(2, Round((yTop - bse - 3) / 0.95f)), nrm, 41 + sgn, 0.7f);
                }
                // end pylons with torches
                foreach (int sgn in new[] { -1, 1 }) foreach (int side in new[] { -1, 1 })
                    {
                        var fr = WFrame.At(track, sc + sgn * tot);
                        float lat = side * (fr.corridor + 0.1f), y0 = track.HeightAt(fr.u, lat);
                        float yaw = fr.Yaw, x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
                        stone.Box(1.5f, 2.4f, 1.5f, STONE[1], new Xf { x = x, y = y0 + 1.0f, z = z, ry = yaw });
                        stone.Box(1.8f, 0.3f, 1.8f, STONE[2], new Xf { x = x, y = y0 + 2.3f, z = z, ry = yaw });
                        stone.Cone(1.1f, 0.7f, 4, MOSS[1], new Xf { x = x, y = y0 + 2.8f, z = z, ry = yaw + 0.785f });
                        glow.Box(0.7f, 0.22f, 0.05f, TEAL, new Xf { x = x + fr.f.x * 0.78f * -sgn, y = y0 + 1.4f, z = z + fr.f.z * 0.78f * -sgn, ry = yaw });
                        glow.Box(0.7f, 0.22f, 0.05f, TEAL, new Xf { x = x + fr.f.x * 0.78f * sgn, y = y0 + 1.4f, z = z + fr.f.z * 0.78f * sgn, ry = yaw });
                        torch(x + fr.r.x * side * 1.7f, y0 + 0.4f, z + fr.r.z * side * 1.7f, 1.8f, true);
                    }
            }

            // ---------------------------------------------------------------- temple gateways
            for (int gi = 0; gi < def.gates.Count; gi++)
            {
                var g = def.gates[gi];
                var fr = WFrame.At(track, g.s);
                float yaw = fr.Yaw, half = fr.corridor + 1.9f, yRef = fr.pos.y - 0.4f;
                string kind = g.kind ?? "sun";
                Action<float, float, float, float, float, float, int, float, float> gateBox = (lx, y, lz, w, h, d, color, rx, rz) =>
                    stone.Box(w, h, d, color, new Xf { x = fr.pos.x + fr.r.x * lx + Mathf.Sin(yaw) * lz, y = y, z = fr.pos.z + fr.r.z * lx + Mathf.Cos(yaw) * lz, ry = yaw, rx = rx, rz = rz });
                Action<float, float, float, float, float, float, int> gateGlow = (lx, y, lz, w, h, d, color) =>
                    glow.Box(w, h, d, color, new Xf { x = fr.pos.x + fr.r.x * lx + Mathf.Sin(yaw) * lz, y = y, z = fr.pos.z + fr.r.z * lx + Mathf.Cos(yaw) * lz, ry = yaw });
                int eyeCol = kind == "serpent" ? 0xbaff4a : 0x4af0dc;
                foreach (int sg in new[] { -1, 1 })
                {
                    float lx = sg * half, yb = yRef;
                    gateBox(lx, yb - 1.0f + 0.5f, 0, 3.2f, 2.6f, 3.2f, STONE[3], 0, 0);            // buried plinth
                    gateBox(lx, yb + 0.55f, 0, 3.0f, 0.5f, 3.0f, STONE[2], 0, 0);
                    for (int c = 0; c < 6; c++)
                    {
                        float w = 2.15f - c * 0.04f, cy = yb + 0.8f + c * 1.25f + 0.62f;
                        gateBox(lx, cy, 0, w, 1.2f, w, c < 2 && Hash(c, gi, sg) < 0.55f ? MOSS[c] : STONE[(c + gi + (sg > 0 ? 1 : 0)) % 5], 0, 0);
                        if (c == 2 || c == 4) gateBox(lx, cy, 0, w + 0.14f, 0.28f, w + 0.14f, c == 2 ? TEAL : GOLD, 0, 0);
                    }
                    float capY = yb + 0.8f + 6 * 1.25f + 0.3f;
                    gateBox(lx, capY, 0, 3.0f, 0.6f, 3.0f, STONE[0], 0, 0);
                    gateBox(lx, capY + 0.5f, 0, 2.5f, 0.4f, 2.5f, STONE[2], 0, 0);
                    // idol on the lintel above the pillar
                    float iy = yb + 9.3f + 2.0f + 0.6f;
                    gateBox(lx, iy, 0, 1.3f, 1.2f, 1.3f, STONE[4], 0, 0);
                    gateBox(lx, iy + 1.0f, 0, 1.1f, 0.9f, 1.1f, STONE[1], 0, 0);
                    foreach (int e in new[] { -1, 1 })
                    {
                        foreach (int f in new[] { -1, 1 }) gateGlow(lx + e * 0.28f, iy + 1.1f, f * 0.57f, 0.26f, 0.2f, 0.06f, eyeCol);
                        halos.Add(new Halo(fr.pos.x + fr.r.x * (lx + e * 0.28f), iy + 1.1f, fr.pos.z + fr.r.z * (lx + e * 0.28f), 0x4af0dc, 1.1f, gi + e));
                    }
                    if (kind == "monkey") { gateBox(lx + sg * 0.9f, iy + 0.3f, 0, 0.5f, 0.5f, 0.5f, STONE[4], 0, 0); gateBox(lx, iy + 1.65f, 0, 0.5f, 0.35f, 0.5f, MOSS[1], 0, 0); }
                    torch(fr.pos.x + fr.r.x * (lx - sg * 1.25f) + Mathf.Sin(yaw) * 0.0f, yb + 0.3f, fr.pos.z + fr.r.z * (lx - sg * 1.25f), 2.3f, true);
                }
                // lintel
                float ly = yRef + 9.3f + 0.75f, len = half * 2 + 3.0f;
                gateBox(0, ly, 0, len, 1.5f, 2.5f, STONE[2], 0, 0);
                foreach (var kc in new[] { new KeyValuePair<int, int>(-1, TEAL), new KeyValuePair<int, int>(1, GOLD) }) gateBox(0, ly, kc.Key * 1.27f, len * 0.8f, 0.2f, 0.06f, kc.Value, 0, 0);
                gateBox(0, ly + 0.97f, 0, len + 0.5f, 0.45f, 2.9f, STONE[0], 0, 0);
                for (int k = 0; k < 15; k++) foreach (int f in new[] { -1, 1 }) gateBox(-len / 2 + 0.6f + k * (len - 1.2f) / 14f, ly - 0.9f, f * 1.1f, 0.42f, 0.34f, 0.3f, STONE[(k + 1) % 5], 0, 0);
                for (int k = 0; k < 6; k++) gateBox(-len / 2 + 1.5f + k * (len - 3f) / 5f, ly + 1.2f, 0, 0.9f, 0.4f, 2.2f, k % 2 != 0 ? MOSS[k % 4] : STONE[k % 5], 0, 0);
                // medallion (both faces)
                foreach (int f in new[] { -1, 1 })
                {
                    float px = fr.pos.x + Mathf.Sin(yaw) * f * 1.3f, pz = fr.pos.z + Mathf.Cos(yaw) * f * 1.3f;
                    stone.Cyl(1.15f, 1.15f, 0.22f, 16, GOLD, new Xf { x = px, y = ly, z = pz, rx = Mathf.PI / 2f, ry = yaw });
                    glow.Cyl(0.62f, 0.62f, 0.26f, 12, eyeCol, new Xf { x = px, y = ly, z = pz, rx = Mathf.PI / 2f, ry = yaw });
                    for (int r = 0; r < 12; r++) { float a = (float)r / 12 * Mathf.PI * 2f; stone.Cone(0.12f, 0.55f, 3, GOLD, new Xf { x = px + fr.r.x * Mathf.Cos(a) * 1.45f, y = ly + Mathf.Sin(a) * 1.45f, z = pz + fr.r.z * Mathf.Cos(a) * 1.45f, rz = a - Mathf.PI / 2f, ry = yaw }); }
                }
                halos.Add(new Halo(fr.pos.x, ly, fr.pos.z, eyeCol, 4.2f, gi * 0.7f));
                if (kind == "serpent")        // coiled serpent along the lintel top
                {
                    float px = -len / 2 + 1.2f;
                    for (int k = 0; k < 22; k++)
                    {
                        float lx = -len / 2 + 1.2f + k * (len - 2.4f) / 21f, wob = Mathf.Sin(k * 0.9f) * 0.55f;
                        gateBox(lx, ly + 2.35f + Mathf.Abs(Mathf.Sin(k * 0.9f)) * 0.5f, wob, 0.95f, 0.6f, 0.8f, k % 2 != 0 ? 0x3a9a6a : 0xd9c04a, 0, 0);
                        px = lx;
                    }
                    gateBox(px + 0.9f, ly + 2.7f, 0, 1.0f, 0.8f, 0.9f, 0x3a9a6a, 0, 0);
                }
                // hanging vines
                for (int k = 0; k < 9; k++)
                {
                    float lx = -half - 0.6f + (k + Hash(k, gi)) * (2 * half + 1.2f) / 9f; int f = k % 2 != 0 ? 1 : -1;
                    Vine(stone, fr.pos.x + fr.r.x * lx + Mathf.Sin(yaw) * f * 1.35f, ly - 0.8f, fr.pos.z + fr.r.z * lx + Mathf.Cos(yaw) * f * 1.35f, 1.4f + Hash(k, gi, 4) * 2.6f, k + gi);
                }
            }

            // ---------------------------------------------------------------- step pyramid
            if (def.pyramid != null)
            {
                float pax = def.pyramid.x, paz = def.pyramid.z, S0 = def.pyramid.size;
                float gy = hAt(pax, paz) - 0.5f; int tiers = def.pyramid.tiers; const float th = 3.4f;
                for (int k = 0; k < tiers; k++)
                {
                    float s = S0 - k * 6, y = gy + k * th + th / 2;
                    if (k == 0) stone.Box(s + 1, 4, s + 1, STONE[3], new Xf { x = pax, y = gy - 1.2f, z = paz });
                    stone.Box(s, th, s, STONE[(k + 1) % 5], new Xf { x = pax, y = y, z = paz });
                    stone.Box(s + 0.5f, 0.4f, s + 0.5f, STONE[0], new Xf { x = pax, y = y + th / 2 - 0.2f, z = paz });
                    stone.Box(s - 0.6f, 0.26f, s - 0.6f, MOSS[k % 4], new Xf { x = pax, y = y + th / 2 + 0.13f, z = paz });
                    for (int q = 0; q < 6; q++)      // vines draped on the faces
                    {
                        int face = (int)(Hash(k, q, 5) * 4f); float t = (Hash(k, q, 6) - 0.5f) * s * 0.85f, e = s / 2 + 0.1f;
                        float px = pax + (face == 0 ? e : face == 1 ? -e : t), pz = paz + (face == 2 ? e : face == 3 ? -e : t);
                        Vine(stone, px, y + th / 2 - 0.2f, pz, 1.6f + Hash(k, q, 7) * 1.8f, k + q);
                    }
                }
                float top = gy + tiers * th, ss = S0 - tiers * 6 + 6;
                stone.Box(ss - 2, 3.4f, ss - 2, STONE[2], new Xf { x = pax, y = top + 1.7f, z = paz });
                stone.Cone((ss - 1) * 0.78f, 3.0f, 4, MOSS[0], new Xf { x = pax, y = top + 4.9f, z = paz, ry = Mathf.PI / 4f });
                glow.Box(ss - 1.9f, 1.0f, 0.15f, 0x4af0dc, new Xf { x = pax + (ss - 2) / 2 + 0.05f, y = top + 1.7f, z = paz, ry = Mathf.PI / 2f });
                halos.Add(new Halo(pax + (ss - 2) / 2 + 1, top + 1.7f, paz, 0x4af0dc, 5f, 2f));
                foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) torch(pax + sx * (ss / 2 + 0.2f), top + 0.1f, paz + sz * (ss / 2 + 0.2f), 2.0f, true);
                // staircase on the +x face
                float topHalf = (S0 - tiers * 6) / 2f + 0.6f, startX = S0 / 2f + 4f; int nSteps = tiers * 3 + 2; float rise = (tiers * th) / nSteps, run = (startX - topHalf) / nSteps;
                for (int k = 0; k < nSteps; k++)
                {
                    float hgt = (k + 1) * rise;
                    stone.Box(run + 0.08f, hgt, 6.2f, (k & 1) != 0 ? STONE[2] : STONE[0], new Xf { x = pax + startX - (k + 0.5f) * run, y = gy + hgt / 2, z = paz });
                }
                foreach (int sz in new[] { -1, 1 }) for (int k = 0; k < 3; k++) stone.Box(1.2f, 1.4f, 1.2f, STONE[k % 5], new Xf { x = pax + startX + 1.0f - k * 1.5f, y = gy + 0.65f + k * 1.5f, z = paz + sz * 3.8f });
            }

            // ---------------------------------------------------------------- giant stone head(s)
            foreach (var st in def.statues)
            {
                float x = st.x, z = st.z, y = hAt(x, z) - 1.5f, yaw = st.yaw, sc = st.scale;
                Func<float, float, float, Xf> o3 = (lx, ly, lz) => new Xf { x = x + (Mathf.Cos(yaw) * lx + Mathf.Sin(yaw) * lz) * sc, y = y + ly * sc, z = z + (-Mathf.Sin(yaw) * lx + Mathf.Cos(yaw) * lz) * sc, ry = yaw };
                Action<float, float, float, float, float, float, int> bx = (lx, ly, lz, w, h, d, c) => stone.Box(w * sc, h * sc, d * sc, c, o3(lx, ly, lz));
                bx(0, 1.5f, 0, 6, 3, 5.4f, STONE[3]);                // neck / shoulders buried
                bx(0, 5.2f, 0, 5, 5.2f, 4.6f, STONE[0]);             // head
                bx(0, 8.0f, -0.1f, 5.4f, 0.8f, 4.9f, STONE[2]);      // brow cap
                bx(0, 9.0f, 0, 5.2f, 1.2f, 4.6f, MOSS[0]);           // moss hair
                bx(0, 6.0f, 2.5f, 0.9f, 1.9f, 1.0f, STONE[2]);       // nose
                bx(0, 3.5f, 2.5f, 3.0f, 0.7f, 0.5f, STONE[1]);       // mouth slab
                bx(0, 4.2f, 2.4f, 0.4f, 0.3f, 0.3f, 0x2a2a22);
                foreach (int e in new[] { -1, 1 })
                {
                    bx(e * 1.4f, 6.6f, 2.35f, 1.5f, 0.4f, 0.6f, STONE[1]);   // brow
                    stone.Box(1.0f * sc, 0.8f * sc, 0.3f * sc, 0x1d1f18, o3(e * 1.4f, 6.1f, 2.4f));
                    glow.Box(0.5f * sc, 0.5f * sc, 0.2f * sc, 0x4af0dc, o3(e * 1.4f, 6.1f, 2.55f));
                    var p = o3(e * 1.4f, 6.1f, 3.0f); halos.Add(new Halo(p.x, p.y, p.z, 0x4af0dc, 2.4f * sc, e + 3));
                    bx(e * 2.7f, 5.4f, 0.4f, 0.6f, 1.6f, 1.6f, STONE[4]);    // ear
                }
                for (int k = 0; k < 5; k++) { var p = o3(-2.4f + k * 1.2f, 8.4f, 2.0f); Vine(stone, p.x, p.y, p.z, (2.2f + Hash(k, 3) * 2.4f) * sc, k); }
            }

            // ---------------------------------------------------------------- torches along selected stretches
            foreach (var run in def.torches)
            {
                int side = 1;
                for (float s = run.s0; s < run.s1; s += run.every)
                {
                    var fr = WFrame.At(track, s);
                    float lat = side * (fr.corridor + 1.1f);
                    torch(fr.pos.x + fr.r.x * lat, track.HeightAt(fr.u, side * fr.corridor) - 0.3f, fr.pos.z + fr.r.z * lat, 2.4f, true);
                    side = -side;
                }
            }

            // ---------------------------------------------------------------- merge stone + glow
            var ruins = DecoKit.LitMesh(stone, "ruins", group, true, true, true);
            DecoKit.GlowMesh(glow, "ruinsGlow", group);

            // ---------------------------------------------------------------- waterfall + upper river (built from the Unity-space terrain grid)
            object fo, ro; track.def.terrain.extra.TryGetValue("fall", out fo); track.def.terrain.extra.TryGetValue("river", out ro);
            var F = fo as FallDef; var sprayList = new List<GlowPt>();
            if (F != null)
            {
                var B = field.bounds; float cell = field.cell; float fxu = -F.x;          // fall centre x in Unity space
                int i0 = Mathf.CeilToInt((fxu - F.w / 2 - B.minX) / cell), i1 = Mathf.FloorToInt((fxu + F.w / 2 - B.minX) / cell);
                var rowsZ = new List<float>(); var rowsY = new List<float[]>();
                for (int j = Mathf.FloorToInt((F.z0 - F.ramp - 12 - B.minZ) / cell); j <= Mathf.CeilToInt((F.z0 + 10 - B.minZ) / cell); j++)
                {
                    float z = B.minZ + j * cell; var ys = new float[i1 - i0 + 1];
                    for (int i = i0; i <= i1; i++) ys[i - i0] = field.Height(B.minX + i * cell, z);
                    rowsZ.Add(z); rowsY.Add(ys);
                }
                // keep rows from the lip (first row whose height >= top - 2.4) down to the first row below the water
                int lip = -1;
                for (int k = 0; k < rowsY.Count && lip < 0; k++) { float mn = float.MaxValue; foreach (float y in rowsY[k]) mn = Mathf.Min(mn, y); if (mn >= F.height - 2.4f) lip = k; }
                if (lip < 0) lip = 0;
                int end = rowsY.Count - 1;
                for (int k = lip; k < rowsY.Count; k++) { bool all = true; foreach (float y in rowsY[k]) if (!(y < WATER_LEVEL + 0.1f)) { all = false; break; } if (all) { end = k; break; } }
                int nI = i1 - i0 + 1, nR = end - lip + 1;
                var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                for (int k = 0; k < nR; k++)
                    for (int q = 0; q < nI; q++)
                    {
                        float x = B.minX + (i0 + q) * cell;
                        pos.Add(new Vector3(x, Mathf.Max(rowsY[lip + k][q] + 0.7f, WATER_LEVEL + 0.05f), rowsZ[lip + k] + 0.5f));
                        uv.Add(new Vector2((float)q / Mathf.Max(1, nI - 1), 1f - (float)k / Mathf.Max(1, nR - 1)));
                    }
                for (int k = 0; k < nR - 1; k++) for (int q = 0; q < nI - 1; q++) { int a = k * nI + q; idx.Add(a); idx.Add(a + nI); idx.Add(a + 1); idx.Add(a + 1); idx.Add(a + nI); idx.Add(a + nI + 1); }
                var gm = new Mesh { name = "waterfall" }; gm.SetVertices(pos); gm.SetUVs(0, uv); gm.SetIndices(idx, MeshTopology.Triangles, 0); gm.RecalculateBounds();
                var fmat = DWMaterials.New("Driftwood/Waterfall", "waterfall");
                var sheet = MeshUtil.Make("waterfall", group, gm, fmat, false, false); DecoKit.Own(sheet, gm, fmat);
                // rock lip + side rocks
                float lipZ0 = rowsZ[lip]; var lipYs = rowsY[lip]; var rockM = new Mesher();
                for (int q = -1; q <= nI; q++)
                {
                    float x = B.minX + (i0 + q) * cell;
                    rockM.Add(Prim.Icosahedron(1f, 0), new Xf { x = x, y = lipYs[Mathf.Clamp(q, 0, nI - 1)] + 0.2f, z = lipZ0 - 1.2f, sx = 3.0f, sy = 1.6f, sz = 2.6f, ry = q }, ((q + 5) % 3 != 0) ? 0x7d8570 : 0x6d7a60);
                }
                float lastZ = rowsZ[end];
                for (int q = 0; q < 7; q++)
                    rockM.Add(Prim.Icosahedron(1f, 1), new Xf { x = -(F.x + (q - 3) * 4.6f + Hash(q, 2) * 2), y = WATER_LEVEL + 0.2f, z = lastZ + 1.5f + Hash(q, 4) * 4, sx = 2 + Hash(q, 5), sy = 1.1f, sz = 1.7f, ry = q }, (x, y, z) => y > WATER_LEVEL + 0.9f ? 0x6f9a48 : 0x7d8570);
                DecoKit.LitMesh(rockM, "fallRocks", group, true, true, false);
                // upper river ribbon over the plateau
                float lipZ = lipZ0 - 1.5f, ry0 = F.height - 0.8f; var rp = new List<DecoKit.RibbonPt>();
                for (int k = 0; k <= 14; k++) rp.Add(new DecoKit.RibbonPt { x = -(F.x + Mathf.Sin(k * 0.5f) * 2.5f), y = ry0, z = lipZ - k * 7, w = F.w * 0.5f + 0.5f, dx = 1, dz = 0 });
                var rm = DecoKit.Ribbon(rp, 8f); var rmat = DWMaterials.New("Driftwood/Ripple", "upperRiver");
                var rc = Hex.Linear(0x9be8c8); var rd = Hex.Linear(0x2a8f8a);
                rmat.SetVector("_Color", new Vector4(rc.r, rc.g, rc.b, 1f)); rmat.SetVector("_Deep", new Vector4(rd.r, rd.g, rd.b, 1f)); rmat.SetFloat("_Alpha", 0.78f);
                var river = MeshUtil.Make("upperRiver", group, rm, rmat, false, false); DecoKit.Own(river, rm, rmat);
                // mist + spray at the foot
                float fx = F.x, fz = lastZ + 4;
                for (int k = 0; k < 16; k++) sprayList.Add(new GlowPt(new Vector3(-(fx + (Hash(k, 1) - 0.5f) * F.w * 1.4f), WATER_LEVEL + 1.0f + Hash(k, 2) * 4.5f, fz + (Hash(k, 3) - 0.3f) * 9), 0x3d5650, 7 + Hash(k, 4) * 5, Hash(k, 5)));
                for (int k = 0; k < 14; k++) sprayList.Add(new GlowPt(new Vector3(-(fx + (Hash(k, 6) - 0.5f) * F.w * 0.9f), WATER_LEVEL + 0.5f + Hash(k, 7) * 3, fz - 1 + Hash(k, 8) * 4), 0xcfffe8, 1.4f + Hash(k, 9) * 1.4f, Hash(k, 10)));
            }

            // ---------------------------------------------------------------- halos (torches, gems, mist)
            {
                var hl = new List<GlowPt>(); foreach (var h in halos) hl.Add(ToGlow(h));
                Glow.Points(hl, new GlowOptions { twinkle = 0f, flicker = 0.22f, fogNear = 70f, fogFar = 300f, bias = 0.3f }, group, "torchHalos");
                if (sprayList.Count > 0) Glow.Points(sprayList, new GlowOptions { twinkle = 0.12f, fogNear = 120f, fogFar = 380f, bias = 0.3f }, group, "mist");
            }

            // ---------------------------------------------------------------- god-rays (web coordinates, mirrored when written)
            int nShafts = def.shafts;
            if (nShafts > 0)
            {
                var pos = new List<Vector3>(); var uv = new List<Vector2>(); var idx = new List<int>();
                var sun = theme.sky.sunDir.normalized;
                float leanX = -sun.x / sun.y, leanZ = -sun.z / sun.y;       // horizontal shift per metre of height (away from the sun), web space
                for (int k = 0; k < nShafts; k++)
                {
                    float s = (k + Hash(k, 9)) / nShafts * track.length; var fr = WFrame.At(track, s);
                    int side = k % 2 != 0 ? 1 : -1; float lat = side * (fr.corridor + 3 + Hash(k, 3) * 9);
                    float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat, y0 = Mathf.Max(hAt(x, z), fr.pos.y - 0.5f) - 0.2f, H = 19 + Hash(k, 5) * 6, w = 3.2f + Hash(k, 6) * 2.8f;
                    for (int p = 0; p < 2; p++)
                    {
                        float ang = p * Mathf.PI / 2f + Hash(k, 7) * 1.2f, dx = Mathf.Cos(ang), dz = Mathf.Sin(ang); int bse = pos.Count;
                        foreach (var hw in new[] { new Vector2(0, w * 0.55f), new Vector2(H, w * 1.1f) }) foreach (int sg in new[] { -1, 1 })
                            {
                                pos.Add(new Vector3(-(x + dx * hw.y * sg + leanX * hw.x), y0 + hw.x, z + dz * hw.y * sg + leanZ * hw.x));
                                uv.Add(new Vector2(sg > 0 ? 1 : 0, hw.x / H));
                            }
                        idx.Add(bse); idx.Add(bse + 1); idx.Add(bse + 2); idx.Add(bse + 1); idx.Add(bse + 3); idx.Add(bse + 2);
                    }
                }
                var sm = new Mesh { name = "godrays" }; sm.SetVertices(pos); sm.SetUVs(0, uv); sm.SetIndices(idx, MeshTopology.Triangles, 0); sm.RecalculateBounds();
                var smat = DWMaterials.New("Driftwood/Shaft", "godrays"); smat.SetFloat("_Bias", 0.3f);
                var go = MeshUtil.Make("godrays", group, sm, smat, false, false); DecoKit.Own(go, sm, smat);
            }

            // ---------------------------------------------------------------- fireflies / pollen (drift +x_web = -x_unity)
            var amb = Glow.Ambient(260, new Vector3(80, 16, 80), new Vector3(-0.15f, 0.3f, 0.05f), 1.6f, 0.26f, 0xfff2a0, 0xb6ff8a, 0.85f, 3, group);
            ctx.updaters.Add((dt, t, cam, focus, hasFocus) => amb.Update(cam));
        }
    }
}
