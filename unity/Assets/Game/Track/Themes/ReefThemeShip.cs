// Reef theme: the giant beached shipwreck you drive over (buildShip in reef.js) - planked hull sides, bulwark stanchions, ribs, the stern cabin, masts,
// yard, tattered sails, rigging, deck cannons and the jolly roger. Built along the road frames of the ship section in UNITY space (the web code verbatim:
// `lit` casts shadows, `soft` is the double-sided no-shadow mesh for cloth / roofs). Roll angles (rz) are negated vs the web (mirrored frame).
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class ReefTheme
    {
        static void BoxAt(Mesher m, Track tr, Frame fr, float lat, float up, float w, float h, float d, int col, float ryExtra = 0f, float rzExtra = 0f)
        {
            var p = tr.PointAt(fr, lat, up);
            m.Box(w, h, d, col, new Xf { x = p.x, y = p.y, z = p.z, ry = YawOf(fr) + ryExtra, rx = -PitchOf(fr), rz = rzExtra });
        }

        sealed class Mast { public Frame fr; public Vector3 top, bse; public float c; }

        static void BuildShip(Track tr, ShipDef F, Mesher m, Mesher stern)
        {
            float s0 = F.from, s1 = F.to;
            float hullFrom = F.hullFrom > 0f ? F.hullFrom : s0 + 28f, sternFrom = F.sternFrom > 0f ? F.sternFrom : s1 - 36f;
            int[] woods = { 0x96704a, 0x84603e, 0xa57d55, 0x8a6643 };
            // --- hull sides: planks, ragged at the broken ends, holes near the top
            foreach (int sgn in new[] { -1, 1 })
            {
                var frs = Kit.Frames(tr, hullFrom, s1, 1.5f); int nJ = frs.Length - 1; float Lh = s1 - hullFrom; const int Q = 12;
                Func<float, float> bulge = up => Mathf.Max(0f, 3.8f - 0.17f * (up + 3.3f) * (up + 3.3f));
                for (int q = 0; q < Q; q++)
                {
                    float up0 = 2.0f - 1.0f * q, up1 = up0 - 1.0f;
                    float jitS = 3f + F1(q * 3.7, sgn) * 16f * (q < 6 ? 1f : 0.4f), jitE = 0f + F1(q * 5.1, sgn + 4) * 5f;
                    for (int j = 0; j < nJ; j++)
                    {
                        float sj = (float)j / nJ * Lh;
                        if (sj < jitS || sj > Lh - jitE) continue;
                        if (q < 4 && H1(Math.Floor(j / 2.0) + q * 17, sgn * 3) < 0.12) continue;
                        var a = frs[j]; var b = frs[j + 1];
                        int col = Shade(Mix(woods[((int)Math.Floor(j / 3.0) + q * 2) & 3], 0x4f5f4a, Mathf.Clamp((q - 5) / 8f, 0f, 0.7f)), 0.9f + 0.2f * F1(Math.Floor(j / 3.0), q + 9));
                        Func<Frame, float, Vector3> P = (fr, up) => tr.PointAt(fr, sgn * (fr.corridor + 0.5f + bulge(up)), up);
                        m.Quad(P(a, up0), P(a, up1), P(b, up0), P(b, up1), col, a.r * sgn);
                        if (q == 0) m.Quad(P(a, up0 + 0.0f), P(b, up0), tr.PointAt(a, sgn * (a.corridor - 0.1f), up0), tr.PointAt(b, sgn * (b.corridor - 0.1f), up0), 0x4a3320, Vector3.up);
                    }
                }
            }
            // --- tall broken bulwark stanchions above the track's rails
            foreach (int sgn in new[] { -1, 1 })
                for (float s = hullFrom + 2f; s < s1 - 2f; s += 2.6f)
                {
                    var fr = tr.FrameAt(s); float r = F1(s * 0.37, sgn); bool inStern = s >= sternFrom;
                    float hgt = inStern ? 3.0f + r * 2.6f : (r < 0.25f ? 1.0f : 1.3f + r * 2.4f);
                    BoxAt(m, tr, fr, sgn * (fr.corridor + 0.25f), 0.9f + hgt / 2f, 0.5f, hgt, 2.3f, woods[(int)Math.Floor(r * 4) & 3]);
                    if (r > 0.5f && !inStern) BoxAt(m, tr, fr, sgn * (fr.corridor + 0.25f), 0.9f + hgt + 0.35f, 0.34f, 0.7f, 0.35f, 0x5a3d26, 0f, -0.3f * (r - 0.7f));
                }
            // --- ribs arching over the deck (broken)
            for (float s = hullFrom + 8f; s < sternFrom - 2f; s += 6.4f)
            {
                var fr = tr.FrameAt(s); float c = fr.corridor + 0.25f;
                foreach (int sgn in new[] { -1, 1 })
                {
                    float r = F1(s * 0.21, sgn), maxA = r < 0.18f ? 0.35f : r < 0.6f ? 0.62f : 0.9f;      // how far up the arc survives
                    var prev = tr.PointAt(fr, sgn * c, 0.9f);
                    for (int k = 1; k <= 8; k++)
                    {
                        float a = (k / 8f) * maxA * Mathf.PI / 2f;
                        var p = tr.PointAt(fr, sgn * c * Mathf.Cos(a) * 0.98f, 0.9f + 7.4f * Mathf.Sin(a));
                        m.Tube(prev, p, 0.28f, 0.24f, 5, (k & 1) != 0 ? 0x6c4e32 : 0x5d4129); prev = p;
                    }
                    if (maxA > 0.85f) m.Sphere(0.34f, 0x4a3320, new Xf { x = prev.x, y = prev.y, z = prev.z }, 5, 4);
                }
            }
            // --- stern cabin: walls with window gaps, roof planks with holes, beams
            var frsS = Kit.Frames(tr, sternFrom, s1 - 4f, 1.5f);
            for (int j = 0; j < frsS.Length - 1; j++)
            {
                var a = frsS[j]; var b = frsS[j + 1];
                int[] cb = { 0xb08658, 0xa07a50, 0x946e48 }; const float up = 5.7f;
                for (int k = 0; k < 6; k++)
                {
                    float l0 = -a.corridor - 0.2f + (k / 6f) * (2f * a.corridor + 0.4f), l1 = -a.corridor - 0.2f + ((k + 1) / 6f) * (2f * a.corridor + 0.4f);
                    if (H1(j * 0.5 + 3, k * 7 + 1) < 0.4 || j < 4) continue;            // missing roof planks
                    int col = Shade(cb[(j + k) % 3], 0.95f + 0.25f * F1(j, k));
                    Func<Frame, float, Vector3> P = (fr, l) => tr.PointAt(fr, l * (fr.corridor + 0.2f) / (a.corridor + 0.2f), up + 0.6f * Mathf.Sin((l / a.corridor) * 1.3f));
                    stern.Quad(P(a, l0), P(a, l1), P(b, l0), P(b, l1), col, Vector3.up);
                }
            }
            for (float s = sternFrom + 3f; s < s1 - 4f; s += 7f)                          // roof beams + posts
            {
                var fr = tr.FrameAt(s); float c = fr.corridor + 0.25f;
                m.Tube(tr.PointAt(fr, -c, 5.5f), tr.PointAt(fr, c, 5.5f), 0.3f, 0.3f, 5, 0x4a3320);
                foreach (int sgn in new[] { -1, 1 }) m.Tube(tr.PointAt(fr, sgn * c, 0.9f), tr.PointAt(fr, sgn * c, 5.6f), 0.28f, 0.28f, 5, 0x5a3d26);
            }
            // --- masts, yard, torn sails, jolly roger, rigging
            Func<float, int, float, float, Mast> mast = (s, side, lean, hgt) =>
            {
                var fr = tr.FrameAt(s); float c = fr.corridor + 1.9f;
                var bse = tr.PointAt(fr, side * c, -5.0f); var top = tr.PointAt(fr, side * (c - lean), hgt);
                m.Tube(bse, top, 0.62f, 0.38f, 8, 0x6a4a2e);
                for (int k = 1; k < 5; k++)
                {
                    var p = Vector3.Lerp(bse, top, k / 5f);
                    m.Tube(new Vector3(p.x, p.y - 0.1f, p.z) + fr.r * -0.7f, new Vector3(p.x, p.y + 0.1f, p.z) + fr.r * 0.7f, 0.3f, 0.3f, 5, 0x3a3a44);
                }
                return new Mast { fr = fr, top = top, bse = bse, c = c };
            };
            float mA = F.mastA > 0f ? F.mastA : s0 + 40f;
            var A = mast(mA, -1, 1.0f, 22f);
            // yard arm spanning the road
            float yardY = 19.5f, yardL = A.c + 9.5f;
            var yL = tr.PointAt(A.fr, -yardL - 1.5f, yardY - 0.4f); var yR = tr.PointAt(A.fr, yardL, yardY + 0.8f);
            m.Tube(yL, yR, 0.3f, 0.26f, 6, 0x5a3d26);
            // tattered sail strips hanging from the yard
            for (int k = 0; k < 5; k++)
            {
                float u = (k + 0.5f) / 5f, lat = Mathf.Lerp(-yardL, yardL * 0.9f, u), w = 2.0f + F1(k, 7) * 0.8f, bot = 8.4f + F1(k, 2) * 4.5f;
                var fr = A.fr; float top = yardY - 0.6f;
                for (int r = 0; r < 4; r++)
                {
                    float t0 = r / 4f, t1 = (r + 1) / 4f; float y0 = Mathf.Lerp(top, bot, t0), y1 = Mathf.Lerp(top, bot, t1);
                    Func<float, float> bil = t => Mathf.Sin(t * Mathf.PI) * 0.8f;
                    Func<float, int, float> jag = (t, side) => t > 0.7f ? (F1(k * 4 + r, side) - 0.5f) * 0.9f * (t - 0.7f) / 0.3f : 0f;
                    Func<float, float, float, Vector3> P = (t, y, x) => tr.PointAt(fr, lat + x, y) + new Vector3(fr.f.x, 0f, fr.f.z) * bil(t);
                    int col = Shade(Mix(0xefe3c4, 0xb8a984, F1(k, r) * 0.6f), 1f);
                    stern.Quad(P(t0, y0, -w / 2 + jag(t0, 1)), P(t0, y0, w / 2 + jag(t0, 2)), P(t1, y1, -w / 2 + jag(t1, 1)), P(t1, y1, w / 2 + jag(t1, 2)), col, new Vector3(0, 0, 1));
                }
            }
            // fore mast (leaning out, snapped)
            mast(F.mastB > 0f ? F.mastB : s0 + 12f, 1, -0.8f, 13f);
            // rigging lines from the main mast top down to the rails
            foreach (float k in new[] { -1.5f, 3.2f, 8f })
            {
                var fr = tr.FrameAt(mA + k * 2f); float c = fr.corridor + 0.4f;
                m.Tube(A.top, tr.PointAt(fr, -c, 0.9f), 0.05f, 0.05f, 4, 0x2d2418);
            }
            // deck props: cannons
            for (float s = hullFrom + 12f; s < sternFrom - 6f; s += 13f)
                foreach (int sgn in new[] { -1, 1 })
                {
                    var fr = tr.FrameAt(s + (sgn > 0 ? 5f : 0f));
                    var p = tr.PointAt(fr, sgn * (fr.corridor + 0.1f), 1.1f);
                    m.Box(1.3f, 0.6f, 1.9f, 0x5a3d26, new Xf { x = p.x, y = p.y + 0.1f, z = p.z, ry = YawOf(fr) + Mathf.PI / 2 });
                    var d = fr.r * sgn;
                    m.Tube(new Vector3(p.x - d.x * 0.7f, p.y + 0.55f, p.z - d.z * 0.7f), new Vector3(p.x + d.x * 1.3f, p.y + 0.8f, p.z + d.z * 1.3f), 0.36f, 0.3f, 8, 0x2b2b33);
                }
            {   // jolly roger at the main mast head
                var fr = A.fr; const float W = 4.2f, Hh = 2.8f; float y0 = 22.2f - 0.5f;
                Func<float, float, Vector3> P = (lx, y) => new Vector3(A.top.x + fr.r.x * lx, y, A.top.z + fr.r.z * lx) + new Vector3(fr.f.x, 0f, fr.f.z) * 0.4f;
                foreach (var n in new[] { new Vector3(fr.f.x, 0, fr.f.z), new Vector3(-fr.f.x, 0, -fr.f.z) })
                {
                    Action<float, float, float, float, int> q = (x0, x1, y1, y2, col) => stern.Quad(P(x0, y1), P(x1, y1), P(x0, y2), P(x1, y2), col, n);
                    q(0.3f, W, y0, y0 + Hh, 0x15151c);
                    q(1.5f, 3.0f, y0 + 0.8f, y0 + 2.0f, 0xf4f0e0); q(1.8f, 2.7f, y0 + 0.4f, y0 + 0.85f, 0xf4f0e0);
                    q(1.8f, 2.15f, y0 + 1.3f, y0 + 1.7f, 0x15151c); q(2.35f, 2.7f, y0 + 1.3f, y0 + 1.7f, 0x15151c);
                }
            }
        }
    }
}
