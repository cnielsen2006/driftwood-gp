// Seaside theme, part 3: the mission, the courthouse clock tower, the cannery crossover bridge (bespoke Web builders) and Decorate: street rows of houses / palms / lamps / cafes,
// string lights across the streets, wharf platforms with shacks, finger piers, boats, sea lions, the fountain and the lighthouse. Everything lit goes into ONE merged mesh
// (chunked per 128 m cell by MeshChunker), the string-light bulbs into one unlit mesh.
using System;
using System.Collections.Generic;
using UnityEngine;
using DriftwoodGP.Data;

namespace DriftwoodGP
{
    public static partial class SeasideTheme
    {
        // ---------------------------------------------------------------- bespoke buildings (Web builders; origin = centre of the front face at ground level, +z = front)
        /// <summary>Corrugated rib strips on a face (every other strip of width `wRib` in colour c).</summary>
        static void Ribs(Mesher m, Fc f, float x0, float x1, float y0, float y1, float wRib, int c, float off = 0.03f)
        {
            int n = Mathf.Max(2, Mathf.RoundToInt((x1 - x0) / wRib));
            for (int i = 0; i < n; i += 2) Rect(m, f, x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n, y0, y1, off, c);
        }

        /// <summary>A bell tower stage: arched belfry openings on three faces, cornice, pyramid tile cap with a finial.</summary>
        static void BellTower(Mesher m, float cx, float cz, float w, float y0, float h, int stone)
        {
            m.Box(w, h, w, stone, new Xf { x = cx, y = y0 + h / 2, z = cz });
            m.Box(w + 0.7f, 0.45f, w + 0.7f, TRIM, new Xf { x = cx, y = y0 + 0.1f, z = cz }); m.Box(w + 0.7f, 0.45f, w + 0.7f, TRIM, new Xf { x = cx, y = y0 + h, z = cz });
            var faces = new[] { new Fc(V(cx, 0, cz + w / 2), V(0, 0, 1)), new Fc(V(cx + w / 2, 0, cz), V(1, 0, 0)), new Fc(V(cx - w / 2, 0, cz), V(-1, 0, 0)), new Fc(V(cx, 0, cz - w / 2), V(0, 0, -1)) };
            foreach (var fc in faces)
            {
                Arch(m, fc, 0f, y0 + 0.7f, w * 0.48f, h - 1.3f, 0.03f, TRIM); Arch(m, fc, 0f, y0 + 0.85f, w * 0.48f - 0.4f, h - 1.6f, 0.06f, 0x2b2220);
                Rect(m, fc, -0.05f, 0.05f, y0 + 0.85f, y0 + 1.5f, 0.1f, 0x3f342e);
            }
            m.Sphere(0.38f, 0xc9a03a, new Xf { x = cx, y = y0 + h * 0.45f, z = cz }, 6, 4);                      // the bell
            HipRoof(m, w, w, y0 + h + 0.25f, w * 0.75f, 0.45f, TILE_A, TILE_B, 4, cx, cz);
            m.Tube(V(cx, y0 + h + 0.25f + w * 0.75f, cz), V(cx, y0 + h + 1.8f + w * 0.75f, cz), 0.07f, 0.05f, 4, IRON); m.Box(0.6f, 0.08f, 0.08f, IRON, new Xf { x = cx, y = y0 + h + 1.3f + w * 0.75f, z = cz });
        }

        /// <summary>Spanish mission church with twin bell towers, a pedimented portal and rose window, a cloister arcade wing and a chapel wing (about 67 m wide, 26 m tall).</summary>
        static Mesher BuildMission()
        {
            var m = Mesher.Web(); const int SAND = 0xe9dcc2, SAND2 = 0xe0cdac, STONE = 0xcdbf9f; const float FL = 0.45f;
            m.Box(34f, 3.2f, 42f, STONE, new Xf { y = -1.15f, z = -19f }); m.Box(40f, 2.4f, 16f, STONE, new Xf { x = 20f, y = -0.75f, z = -7f }); m.Box(20f, 2.4f, 14f, STONE, new Xf { x = -21f, y = -0.75f, z = -6f });
            for (int i = 0; i < 3; i++) m.Box(14f + i * 1.6f, FL - 0.15f * i, 1.0f, 0xdcd2bb, new Xf { y = (FL - 0.15f * i) / 2f, z = 1.0f + i });
            // facade
            m.Box(16f, 13.2f, 2.4f, SAND, new Xf { y = FL + 6.6f, z = -1.2f });
            m.Box(16.9f, 0.5f, 3.0f, TRIM, new Xf { y = FL + 13.45f, z = -1.2f });
            T3(m, V(-8.6f, FL + 13.7f, -0.15f), V(8.6f, FL + 13.7f, -0.15f), V(0, FL + 17.6f, -0.15f), TRIM, V(0, 0, 1)); T3(m, V(-7.9f, FL + 13.7f, 0.02f), V(7.9f, FL + 13.7f, 0.02f), V(0, FL + 16.9f, 0.02f), SAND, V(0, 0, 1));
            var f = new Fc(V(0, FL, 0), V(0, 0, 1));
            Arch(m, f, 0f, 0f, 5.2f, 8.6f, 0.05f, TRIM); Arch(m, f, 0f, 0f, 4.2f, 7.7f, 0.08f, 0x4a3426); Arch(m, f, 0f, 0f, 3.3f, 6.6f, 0.11f, 0x7a5236); Rect(m, f, -0.05f, 0.05f, 0f, 4.4f, 0.14f, 0x4a3426);
            foreach (int sg in new[] { -1, 1 }) { m.Cyl(0.4f, 0.45f, 7.4f, 8, TRIM, new Xf { x = sg * 3.1f, y = FL + 3.7f, z = 0.55f }); m.Box(1.1f, 0.4f, 1.1f, TRIM, new Xf { x = sg * 3.1f, y = FL + 7.6f, z = 0.55f }); }
            m.Box(8.2f, 0.75f, 1.5f, TRIM, new Xf { y = FL + 8.15f, z = 0.4f });
            Arch(m, f, 0f, 9.5f, 1.8f, 2.8f, 0.05f, 0xcdbf9f); m.Cyl(0.3f, 0.3f, 1.6f, 6, 0xf2ead6, new Xf { y = FL + 10.4f, z = 0.2f }); m.Sphere(0.25f, 0xf2ead6, new Xf { y = FL + 11.3f, z = 0.2f }, 5, 4);
            Disc(m, f, 0f, 12.2f, 1.3f, 0.05f, TRIM, 12); Disc(m, f, 0f, 12.2f, 1.0f, 0.08f, 0x3b2f2a, 12); Disc(m, f, 0f, 12.2f, 0.34f, 0.11f, TRIM, 8);
            foreach (int sg in new[] { -1, 1 }) { Win(m, f, sg * 5.9f, 2.0f, 1.0f, 3.2f, true); Win(m, f, sg * 5.9f, 7.4f, 1.0f, 3.2f, true); }
            // towers
            foreach (int sg in new[] { -1, 1 })
            {
                float cx = sg * 11.25f;
                m.Box(6.5f, 15.8f, 7.0f, SAND2, new Xf { x = cx, y = FL + 7.9f, z = -3.0f });
                m.Box(7.2f, 0.4f, 7.7f, TRIM, new Xf { x = cx, y = FL + 7.5f, z = -3.0f }); m.Box(7.2f, 0.4f, 7.7f, TRIM, new Xf { x = cx, y = FL + 11.8f, z = -3.0f });
                var tf = new Fc(V(cx, FL, 0.5f), V(0, 0, 1)); var ts = new Fc(V(cx + sg * 3.25f, FL, -3.0f), V(sg, 0, 0));
                Arch(m, tf, 0f, 2.4f, 1.0f, 3.0f, 0.04f, 0x3b2f2a); Arch(m, tf, 0f, 8.4f, 1.0f, 2.6f, 0.04f, 0x3b2f2a); Rect(m, tf, -2.6f, 2.6f, 5.3f, 5.5f, 0.04f, TRIM);
                Arch(m, ts, 0f, 2.4f, 1.0f, 3.0f, 0.04f, 0x3b2f2a); Arch(m, ts, 0f, 8.4f, 1.0f, 2.6f, 0.04f, 0x3b2f2a);
                BellTower(m, cx, -3.0f, 5.6f, FL + 15.7f, 4.6f, SAND2);
            }
            // nave
            m.Box(15.4f, 12.0f, 28.0f, SAND, new Xf { y = FL + 6.0f, z = -16.4f });
            GableRoof(m, 28f, 15.4f, FL + 12.0f, 4.4f, 0.7f, SAND, true, TILE_A, TILE_B, 5, 0f, -16.4f);
            foreach (int sg in new[] { -1, 1 }) { var s = new Fc(V(sg * 7.7f, FL, -16.4f), V(sg, 0, 0)); for (int i = -1; i <= 1; i++) Win(m, s, i * 7f, 3.5f, 1.3f, 4.2f, true); }
            // cloister arcade wing (right)
            m.Box(24f, 7.8f, 11f, SAND, new Xf { x = 26.5f, y = FL + 3.9f, z = -6f }); m.Box(24.6f, 0.4f, 11.6f, TRIM, new Xf { x = 26.5f, y = FL + 7.9f, z = -6f });
            GableRoof(m, 24f, 11f, FL + 8.1f, 2.0f, 0.8f, SAND, false, TILE_A, TILE_B, 4, 26.5f, -6f);
            var wf = new Fc(V(26.5f, FL, -0.5f), V(0, 0, 1));
            for (int i = 0; i < 7; i++) { float cx = -9f + i * 3f; Arch(m, wf, cx, 0f, 2.5f, 4.3f, 0.04f, TRIM); Arch(m, wf, cx, 0f, 2.1f, 4.0f, 0.07f, 0x4a352c); Arch(m, wf, cx, 0f, 1.5f, 3.2f, 0.1f, 0x7c5c48); Win(m, wf, cx, 5.4f, 0.8f, 1.5f, true); }
            for (int i = 0; i <= 7; i++) FBox(m, wf, -10.5f + i * 3f, 2.2f, 0.18f, 0.6f, 4.4f, 0.4f, TRIM);
            // chapel wing (left)
            m.Box(14f, 6.4f, 10f, SAND, new Xf { x = -21.5f, y = FL + 3.2f, z = -5.5f });
            GableRoof(m, 14f, 10f, FL + 6.4f, 2.8f, 0.7f, SAND, false, TILE_A, TILE_B, 4, -21.5f, -5.5f);
            var cf = new Fc(V(-21.5f, FL, -0.5f), V(0, 0, 1)); Arch(m, cf, 0f, 0f, 2.4f, 4.0f, 0.04f, 0x5a3a26); for (int i = -1; i <= 1; i += 2) { Win(m, cf, i * 4.2f, 1.6f, 1.1f, 2.6f, true); }
            m.Box(2.4f, 3.4f, 1.6f, SAND2, new Xf { x = -21.5f, y = FL + 10.6f, z = -3f }); Arch(m, new Fc(V(-21.5f, 0, -2.2f), V(0, 0, 1)), 0f, FL + 9.4f, 1.1f, 2.0f, 0.03f, 0x2b2220);
            HipRoof(m, 2.4f, 1.6f, FL + 12.3f, 1.5f, 0.3f, TILE_A, TILE_B, 3, -21.5f, -3f);
            Boug(m, V(-12.5f, FL + 1.1f, 1.4f), 1.4f, 31); Boug(m, V(12.4f, FL + 1.1f, 1.4f), 1.4f, 35); Boug(m, V(15.6f, FL + 1.0f, 0.4f), 1.3f, 37);
            return m;
        }

        /// <summary>Courthouse-style building: a long arcaded hall with a pedimented central pavilion and a tall clock tower with a tile-capped belfry (about 52 m wide, 31 m tall).</summary>
        static Mesher BuildClockTower()
        {
            var m = Mesher.Web(); const int WALLC = 0xf4ead4, STONE = 0xcdbf9f; const float FL = 0.45f;
            m.Box(40f, 3f, 24f, STONE, new Xf { y = -1.05f, z = -9f });
            for (int i = 0; i < 3; i++) m.Box(12f + i * 1.4f, FL - 0.15f * i, 1.0f, 0xdcd2bb, new Xf { y = (FL - 0.15f * i) / 2f, z = 3.8f + i });
            // main hall (two storeys) + arcade
            m.Box(34f, 10.4f, 14f, WALLC, new Xf { y = FL + 5.2f, z = -7f }); m.Box(34.6f, 0.4f, 14.6f, TRIM, new Xf { y = FL + 10.5f, z = -7f }); m.Box(34.6f, 0.34f, 14.6f, TRIM, new Xf { y = FL + 4.9f, z = -7f });
            HipRoof(m, 34f, 14f, FL + 10.7f, 3.0f, 1.0f, TILE_A, TILE_B, 5, 0f, -7f);
            var f = new Fc(V(0, FL, 0), V(0, 0, 1));
            for (int i = 0; i < 8; i++)
            {
                float cx = -14f + i * 4f; if (Mathf.Abs(cx) < 6f) continue;
                Arch(m, f, cx, 0f, 3.2f, 4.5f, 0.04f, TRIM); Arch(m, f, cx, 0f, 2.8f, 4.2f, 0.07f, 0x4a352c); Arch(m, f, cx, 0f, 2.0f, 3.2f, 0.1f, 0x7c5c48);
                Win(m, f, cx, 6.0f, 1.3f, 2.8f, true, DOOR[1]); Balcony(m, f, cx, 5.8f, 2.6f);
            }
            for (int i = 0; i <= 8; i++) { float cx = -16f + i * 4f; if (Mathf.Abs(cx) < 5.2f) continue; FBox(m, f, cx, 2.3f, 0.18f, 0.8f, 4.6f, 0.4f, TRIM); }
            // central pavilion
            m.Box(11f, 13.4f, 4.0f, WALLC, new Xf { y = FL + 6.7f, z = 1.8f }); m.Box(11.8f, 0.5f, 4.8f, TRIM, new Xf { y = FL + 13.55f, z = 1.8f });
            T3(m, V(-6.0f, FL + 13.8f, 1.8f), V(6.0f, FL + 13.8f, 1.8f), V(0, FL + 16.4f, 1.8f), WALLC, V(0, 0, 1)); T3(m, V(-6.1f, FL + 13.8f, 1.78f), V(6.1f, FL + 13.8f, 1.78f), V(0, FL + 16.6f, 1.78f), TRIM, V(0, 0, 1));
            var pf = new Fc(V(0, FL, 3.8f), V(0, 0, 1));
            Arch(m, pf, 0f, 0f, 5.2f, 6.6f, 0.04f, TRIM); Arch(m, pf, 0f, 0f, 4.4f, 6.0f, 0.07f, 0x4a352c); Arch(m, pf, 0f, 0f, 3.2f, 4.6f, 0.1f, 0x7a5236);
            Win(m, pf, -3.8f, 1.8f, 1.0f, 2.6f, true); Win(m, pf, 3.8f, 1.8f, 1.0f, 2.6f, true);
            Win(m, pf, -3.2f, 8.2f, 1.2f, 2.8f, true, DOOR[1]); Win(m, pf, 0f, 8.2f, 1.2f, 2.8f, true, DOOR[1]); Win(m, pf, 3.2f, 8.2f, 1.2f, 2.8f, true, DOOR[1]); Balcony(m, pf, 0f, 7.9f, 9.0f);
            foreach (int sg in new[] { -1, 1 }) { m.Cyl(0.35f, 0.4f, 6.6f, 8, TRIM, new Xf { x = sg * 2.9f, y = FL + 3.3f, z = 4.3f }); }
            m.Box(7.6f, 0.6f, 1.2f, TRIM, new Xf { y = FL + 6.9f, z = 4.2f });
            // clock tower
            const float TZ = -3.5f; const float TW = 7.6f;
            m.Box(TW, 19.2f, TW, WALLC, new Xf { y = FL + 10.2f + 9.6f, z = TZ }); m.Box(TW + 0.7f, 0.5f, TW + 0.7f, TRIM, new Xf { y = FL + 29.6f, z = TZ }); m.Box(TW + 0.5f, 0.4f, TW + 0.5f, TRIM, new Xf { y = FL + 19.2f, z = TZ });
            var faces = new[] { new Fc(V(0, 0, TZ + TW / 2), V(0, 0, 1)), new Fc(V(TW / 2, 0, TZ), V(1, 0, 0)), new Fc(V(-TW / 2, 0, TZ), V(-1, 0, 0)), new Fc(V(0, 0, TZ - TW / 2), V(0, 0, -1)) };
            foreach (var fc0 in faces)
            {
                var fc = new Fc(fc0.o + V(0, FL, 0), fc0.n);
                Disc(m, fc, 0f, 22.3f, 2.4f, 0.04f, TRIM, 16); Disc(m, fc, 0f, 22.3f, 2.0f, 0.07f, 0xfaf6ea, 16);
                Rect(m, fc, -0.08f, 0.08f, 22.3f, 23.9f, 0.1f, 0x2a2a30); Rect(m, fc, 0f, 1.2f, 22.22f, 22.38f, 0.1f, 0x2a2a30);
                for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2f; Disc(m, fc, Mathf.Cos(a) * 1.65f, 22.3f + Mathf.Sin(a) * 1.65f, 0.15f, 0.1f, 0x2a2a30, 5); }
                Arch(m, fc, -1.4f, 25.2f, 1.5f, 3.6f, 0.04f, TRIM); Arch(m, fc, -1.4f, 25.3f, 1.1f, 3.2f, 0.07f, 0x2b2220);
                Arch(m, fc, 1.4f, 25.2f, 1.5f, 3.6f, 0.04f, TRIM); Arch(m, fc, 1.4f, 25.3f, 1.1f, 3.2f, 0.07f, 0x2b2220);
                Win(m, fc, 0f, 13.4f, 1.1f, 2.4f, true, DOOR[1]); Win(m, fc, 0f, 16.2f, 1.1f, 1.6f, true);
            }
            HipRoof(m, TW, TW, FL + 29.8f, 4.6f, 0.7f, TILE_A, TILE_B, 5, 0f, TZ);
            m.Box(2.0f, 2.4f, 2.0f, WALLC, new Xf { y = FL + 35.4f, z = TZ }); HipRoof(m, 2.0f, 2.0f, FL + 36.6f, 2.0f, 0.3f, TILE_A, TILE_B, 4, 0f, TZ);
            m.Tube(V(0, FL + 38.6f, TZ), V(0, FL + 41.6f, TZ), 0.06f, 0.04f, 4, IRON); m.Box(1.3f, 0.8f, 0.04f, 0xd9462f, new Xf { x = 0.7f, y = FL + 41.0f, z = TZ });
            // side wings
            foreach (int sg in new[] { -1, 1 })
            {
                float cx = sg * 24f;
                m.Box(14f, 6.4f, 10f, WALLC, new Xf { x = cx, y = FL + 3.2f, z = -4f }); m.Box(14.6f, 0.4f, 10.6f, TRIM, new Xf { x = cx, y = FL + 6.5f, z = -4f });
                HipRoof(m, 14f, 10f, FL + 6.7f, 2.2f, 0.8f, TILE_A, TILE_B, 4, cx, -4f);
                var wf = new Fc(V(cx, FL, 1f), V(0, 0, 1));
                for (int i = -1; i <= 1; i++) { Arch(m, wf, i * 4f, 0f, 2.6f, 3.9f, 0.04f, TRIM); Arch(m, wf, i * 4f, 0f, 2.2f, 3.6f, 0.07f, 0x4a352c); }
                for (int i = 0; i < 4; i++) FBox(m, wf, -6f + i * 4f, 1.9f, 0.15f, 0.6f, 3.9f, 0.4f, TRIM);
            }
            return m;
        }

        /// <summary>The cannery crossover: two tall corrugated warehouse blocks either side of the street and a covered, windowed gallery between them, 7.8 m over the road (local x across the street, z along it).</summary>
        static Mesher BuildCrossover(float half)
        {
            var m = Mesher.Web(); const float YB = 7.8f, BH = 3.6f, BD = 6.2f; int c0 = 0x8a9ea0, c1 = 0x798c8e, c2 = 0x6a7a7c;
            foreach (int sg in new[] { -1, 1 })
            {
                float cx = sg * (half + 8f);
                m.Box(16.4f, 1.8f, 13.4f, 0x8a8478, new Xf { x = cx, y = -0.7f });
                m.Box(16f, 12.8f, 13f, sg < 0 ? 0xa86a4a : c0, new Xf { x = cx, y = 6.4f });
                var fs = new Fc(V(sg * half, 0, 0), V(-sg, 0, 0));
                Ribs(m, fs, -6.5f, 6.5f, 0.4f, 12.8f, 0.7f, sg < 0 ? 0x94593c : c1);
                GableRoof(m, 16f, 13f, 12.8f, 2.0f, 0.5f, sg < 0 ? 0xa86a4a : c0, true, c2, c1, 6, cx, 0f);
                Win(m, fs, -3.5f, 3.2f, 1.6f, 1.4f, false); Win(m, fs, 3.5f, 3.2f, 1.6f, 1.4f, false);
                Rect(m, fs, -2.3f, 2.3f, 0.4f, 4.4f, 0.06f, 0x4a4036);
                for (int row = 0; row < 2; row++) for (int col = 0; col < 4; col++) Win(m, fs, -4.8f + col * 3.2f, 5.6f + row * 3.4f, 1.3f, 1.5f, false);
                foreach (int zs in new[] { -1, 1 })
                {
                    var fz2 = new Fc(V(cx, 0, zs * 6.5f), V(0, 0, zs));
                    Ribs(m, fz2, -8f, 8f, 1.4f, 12.8f, 0.7f, sg < 0 ? 0x94593c : c1); Rect(m, fz2, -8f, 8f, 0.15f, 1.4f, 0.04f, c2);
                    for (int row = 0; row < 3; row++) for (int col = 0; col < 3; col++) Win(m, fz2, -4.8f + col * 4.8f, 3.2f + row * 3.0f, 1.3f, 1.5f, false);
                }
            }
            m.Box(half * 2f + 0.6f, BH, BD, 0x8aa0a2, new Xf { y = YB + BH / 2f });
            foreach (int sg in new[] { -1, 1 })
            {
                var fz = new Fc(V(0, 0, sg * BD / 2f), V(0, 0, sg));
                Ribs(m, fz, -half, half, YB + 0.1f, YB + BH, 0.7f, c1);
                for (int i = 0; i < 6; i++) { float wx = -half + 2.2f + i * ((half * 2f - 4.4f) / 5f); Rect(m, fz, wx - 0.8f, wx + 0.8f, YB + 1.3f, YB + 2.5f, 0.08f, 0x2f3b40); Rect(m, fz, wx - 0.68f, wx + 0.68f, YB + 1.42f, YB + 2.38f, 0.1f, 0x6f93a6); }
            }
            GableRoof(m, half * 2f + 0.6f, BD, YB + BH, 1.0f, 0.4f, 0x8aa0a2, false, 0x6a7a7c, 0x798c8e, 5);
            m.Box(half * 2f + 0.6f, 0.35f, 0.5f, IRON, new Xf { y = YB - 0.2f, z = -BD / 2f + 0.5f }); m.Box(half * 2f + 0.6f, 0.35f, 0.5f, IRON, new Xf { y = YB - 0.2f, z = BD / 2f - 0.5f });
            foreach (int sg in new[] { -1, 1 })
            {
                m.Tube(V(sg * (half - 0.2f), YB - 0.1f, -BD / 2f + 0.6f), V(sg * (half - 2.6f), YB - 2.4f, -BD / 2f + 0.6f), 0.14f, 0.12f, 5, 0x7a4a3a); m.Tube(V(sg * (half - 0.2f), YB - 0.1f, BD / 2f - 0.6f), V(sg * (half - 2.6f), YB - 2.4f, BD / 2f - 0.6f), 0.14f, 0.12f, 5, 0x7a4a3a);
                m.Tube(V(sg * (half + 0.5f), 4.6f, -BD / 2f + 0.6f), V(sg * (half + 0.5f), YB, -BD / 2f + 0.6f), 0.12f, 0.12f, 5, 0x7a4a3a);
            }
            m.Tube(V(-half - 1.5f, YB + BH + 1.3f, 0), V(half + 1.5f, YB + BH + 1.3f, 0), 0.1f, 0.1f, 5, 0x7a4a3a);
            return m;
        }

        // ---------------------------------------------------------------- placement helpers
        static void Put(Mesher dst, Mesher src, float ux, float y, float uz, float yaw, float scale, float tint)
        {
            dst.AppendTransformed(src, new Xf { x = ux, y = y, z = uz, ry = yaw, s = scale }.Matrix(), new Color(tint, tint * 0.99f, tint * 0.97f, 1f));
        }
        /// <summary>Place a Web builder at WEB (x, z) facing `degWeb` (0 = +z / south).</summary>
        static void PutWeb(Mesher dst, Mesher src, float xWeb, float y, float zWeb, float degWeb, float scale = 1f) { Put(dst, src, -xWeb, y, zWeb, -degWeb * Mathf.Deg2Rad, scale, 1f); }

        sealed class Circles
        {
            public readonly List<Vector3> list = new List<Vector3>();      // x, z, r (Unity space)
            public void Add(float x, float z, float r) { list.Add(new Vector3(x, z, r)); }
            public bool Hit(float x, float z, float r) { foreach (var c in list) { float dx = c.x - x, dz = c.y - z; if (dx * dx + dz * dz < (c.z + r) * (c.z + r)) return true; } return false; }
        }

        // ---------------------------------------------------------------- decorate
        static void Decorate(DecorateContext ctx)
        {
            var track = ctx.track; var field = ctx.field; var group = ctx.group;
            var D = TrackExtra.Get<SeasideDef>(track.def.extra, "seaside") ?? new SeasideDef();
            var lit = new Mesher(); var glow = new Mesher(); var circles = new Circles();
            var cache = new Dictionary<string, Mesher>();
            Func<string, int, Mesher> Src = (kind, v) =>
            {
                string key = kind + v; Mesher s;
                if (cache.TryGetValue(key, out s)) return s;
                switch (kind)
                {
                    case "casa": s = BuildCasa(v); break; case "casal": s = BuildCasaL(v); break; case "shop": s = BuildShop(v); break; case "arcade": s = BuildArcade(v); break;
                    case "villa": s = BuildVilla(v); break; case "terrace": s = BuildTerrace(v); break; case "warehouse": s = BuildWarehouse(v); break;
                    case "shack": s = BuildShack(v); break; case "stall": s = BuildStall(v); break; case "palm": s = BuildFanPalm(v); break; case "lamp": s = BuildLamp(); break;
                    case "cafe": s = BuildCafe(v); break; case "planter": s = BuildPlanter(); break; case "fishing": s = BuildFishingBoat(v); break; case "sail": s = BuildSailboat(v); break;
                    default: s = BuildPlanter(); break;
                }
                cache[key] = s; return s;
            };
            Func<string, float[]> Dim = kind =>
            {
                switch (kind)
                {
                    case "casa": return new[] { 9f, 7.6f }; case "casal": return new[] { 10.5f, 7f }; case "shop": return new[] { 8.6f, 7.4f }; case "arcade": return new[] { 20f, 9.5f };
                    case "villa": return new[] { 11.2f, 8.6f }; case "terrace": return new[] { 11.5f, 7.5f }; case "warehouse": return new[] { 24f, 13f };
                    default: return new[] { 8f, 8f };
                }
            };
            Func<float, float, float> Ground = (x, z) => field.Height(x, z);

            // ---- bespoke sites: reserve their footprints before the street rows are laid
            foreach (var cz in track.def.scenery.clearZones) circles.Add(-cz.x, cz.z, cz.r);
            Frame crossFr = track.FrameAt(D.crossS); float crossHalf = crossFr.corridor + 0.5f + 4.0f;
            circles.Add(crossFr.pos.x + crossFr.r.x * (crossHalf + 8f), crossFr.pos.z + crossFr.r.z * (crossHalf + 8f), 12f); circles.Add(crossFr.pos.x - crossFr.r.x * (crossHalf + 8f), crossFr.pos.z - crossFr.r.z * (crossHalf + 8f), 12f);

            // ---- the town: rows of houses facing the street
            foreach (var zn in D.zones)
                foreach (int side in new[] { -1, 1 })
                {
                    if ((side < 0 && !zn.left) || (side > 0 && !zn.right)) continue;
                    float s = zn.from + Hash(zn.from, side, 1) * 3f; int idx = 0;
                    while (s < zn.to - 4f && idx < 400)
                    {
                        idx++;
                        float h1 = Hash(s, side, 11), h2 = Hash(s, side, 12), h3 = Hash(s, side, 13);
                        string kind; float gap, setback = 3.4f;
                        switch (zn.kind)
                        {
                            case "boulevard": kind = h1 < 0.4f ? "arcade" : h1 < 0.82f ? "shop" : "casa"; gap = 0.4f + h2 * 1.4f; setback = 5.0f; break;
                            case "cannery": kind = "warehouse"; gap = 0.8f + h2 * 2.0f; setback = 4.0f; break;
                            default: kind = h1 < 0.26f ? "casa" : h1 < 0.44f ? "casal" : h1 < 0.62f ? "villa" : h1 < 0.88f ? "terrace" : "shop"; gap = 2.0f + h2 * 5.0f; setback = 3.4f + h3 * 2.0f; break;
                        }
                        int v = (int)(h3 * 977f); var dim = Dim(kind); float sc = 0.94f + 0.14f * h2; float w = dim[0] * sc, d = dim[1] * sc;
                        if (kind == "warehouse") { v = ((int)(h1 * 50f) % 4) * 2 + ((int)(h3 * 9f) & 1); w = ((v & 1) == 0 ? 22f : 28f); sc = 1f; d = 13f; }
                        float sMid = s + w / 2f; if (sMid >= zn.to) break;
                        var fr = track.FrameAt(sMid); float off = fr.corridor + 0.5f + setback + d / 2f;
                        float cx = fr.pos.x + fr.r.x * side * off, cz = fr.pos.z + fr.r.z * side * off, yaw = Mathf.Atan2(-fr.r.x * side, -fr.r.z * side);
                        float ca = Mathf.Cos(yaw), sa = Mathf.Sin(yaw); bool ok = true; float ground = -99f, rad = 0.5f * Mathf.Sqrt(w * w + d * d) * 0.82f;
                        foreach (var lc in new[] { new Vector2(0, 0), new Vector2(-w / 2, -d / 2), new Vector2(w / 2, -d / 2), new Vector2(-w / 2, d / 2), new Vector2(w / 2, d / 2) })
                        {
                            float px = cx + lc.x * ca + lc.y * sa, pz = cz - lc.x * sa + lc.y * ca;
                            if (field.NearestClearance(px, pz) < 1.8f || field.Sdf(px, pz) < zn.minSd) { ok = false; break; }
                            float hh = Ground(px, pz); if (hh < 0.35f) { ok = false; break; } ground = Mathf.Max(ground, hh);
                        }
                        if (ok && circles.Hit(cx, cz, rad)) ok = false;
                        if (ok)
                        {
                            Put(lit, Src(kind, v), cx, ground + 0.12f, cz, yaw, sc, 0.93f + h1 * 0.12f); circles.Add(cx, cz, rad);
                            s += w + gap;
                        }
                        else s += 3.5f;
                    }
                }

            // ---- rows of palms / lamps / planters / cafes along the streets
            foreach (var r in D.rows)
            {
                int i = 0;
                for (float s = r.from + Hash(r.from, 3) * r.step * 0.5f; s < r.to; s += r.step * (1f + (Hash(s, i, 5) - 0.5f) * 2f * r.jitter))
                {
                    i++;
                    foreach (int side in new[] { -1, 1 })
                    {
                        if (r.side != 0 && side != r.side) continue;
                        if (r.side == 0 && r.kind != "palm" && ((i & 1) == 0) != (side < 0)) continue;
                        float ss = s + (side > 0 && r.kind == "palm" ? r.step * 0.5f : 0f); if (ss >= r.to) continue;
                        if (r.kind == "planter" && Hash(ss, side, 9) < 0.45f) continue;
                        var fr = track.FrameAt(ss); float lat = side * (fr.corridor + 0.45f + r.off + (Hash(ss, side, 4) - 0.5f) * 0.6f);
                        float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat; float h = Ground(x, z);
                        if (h < 0.35f || field.NearestClearance(x, z) < 0.4f) continue;
                        if (r.kind == "planter" && circles.Hit(x, z, 0.1f)) continue;
                        float yaw = Mathf.Atan2(-fr.r.x * side, -fr.r.z * side); int v = (int)(Hash(ss, side, 8) * 97f);
                        if (r.kind == "palm") { Put(lit, Src("palm", v), x, h - 0.1f, z, Hash(ss, side, 6) * 6.28f, 0.92f + 0.2f * Hash(ss, side, 7), 1f); }
                        else if (r.kind == "lamp") Put(lit, Src("lamp", 0), x, h - 0.05f, z, yaw, 1f, 1f);
                        else if (r.kind == "cafe") Put(lit, Src("cafe", v), x, h, z, yaw, 1f, 1f);
                        else Put(lit, Src("planter", 0), x, h - 0.05f, z, yaw, 0.9f + 0.3f * Hash(ss, side, 7), 1f);
                    }
                }
            }

            // ---- string lights across the streets
            foreach (float ss in D.strings)
            {
                var fr = track.FrameAt(ss); float half = fr.corridor + 0.95f, yTop = fr.pos.y + 6.4f; var fwd = new Vector3(fr.f.x, 0f, fr.f.z).normalized;
                foreach (int sg in new[] { -1, 1 })
                {
                    float px = fr.pos.x + fr.r.x * sg * half, pz = fr.pos.z + fr.r.z * sg * half, py = Ground(px, pz) - 0.3f;
                    lit.Tube(new Vector3(px, py, pz), new Vector3(px, yTop + 0.3f, pz), 0.11f, 0.08f, 5, 0x5a4636); lit.Sphere(0.18f, IRON, new Xf { x = px, y = yTop + 0.35f, z = pz }, 5, 4);
                    lit.Box(0.7f, 0.12f, 0.12f, 0x5a4636, new Xf { x = px, y = yTop - 0.6f, z = pz, ry = Mathf.Atan2(-fr.r.z, fr.r.x) });
                }
                int[] bulbs = { 0xfff0b0, 0xffd27a, 0xffffff, 0xffe39a };
                foreach (float fo in new[] { -1.1f, 1.1f })
                {
                    Vector3? prev = null; const int N = 15;
                    for (int k = 0; k < N; k++)
                    {
                        float u = (float)k / (N - 1), lat = -half + 2f * half * u, y = yTop - 1.0f * (1f - (2f * u - 1f) * (2f * u - 1f)) - (fo > 0 ? 0.2f : 0f);
                        var p = fr.pos + fr.r * lat + fwd * fo; p.y = y;
                        if (prev.HasValue) lit.Tube(prev.Value, p, 0.03f, 0.03f, 3, 0x2a2a30);
                        glow.Box(0.2f, 0.26f, 0.2f, bulbs[(k + (fo > 0 ? 1 : 0)) % 4], new Xf { x = p.x, y = p.y - 0.14f, z = p.z, ry = k * 0.7f });
                        prev = p;
                    }
                }
            }

            // ---- the plaza: fountain, ring of palms and planters
            if (!D.none)
            {
                float fx = -D.fountainX, fz = D.fountainZ, fh = Ground(fx, fz);
                Put(lit, BuildFountain(), fx, fh, fz, 0f, 1f, 1f);
                for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3f + 0.5f; Put(lit, Src("palm", k), fx + Mathf.Cos(a) * 14.2f, fh - 0.05f, fz + Mathf.Sin(a) * 14.2f, k * 1.3f, 1f, 1f); }
                for (int k = 0; k < 6; k++) { float a = k * Mathf.PI / 3f + 0.1f; Put(lit, Src("planter", 0), fx + Mathf.Cos(a) * 9.5f, fh + 0.05f, fz + Mathf.Sin(a) * 9.5f, a, 1f, 1f); }
                var hedge = BuildHedge();
                for (int k = 0; k < 12; k++) { float a = k * Mathf.PI / 6f + 0.26f; Put(lit, hedge, fx + Mathf.Cos(a) * 16.5f, fh - 0.05f, fz + Mathf.Sin(a) * 16.5f, -a + Mathf.PI / 2f, 0.95f, 1f); }
                for (int k = -5; k <= 5; k++) { if (Mathf.Abs(k) < 2) continue; float px = -D.missionX + k * 4.6f, pz = D.missionZ + 7.0f; Put(lit, hedge, px, Ground(px, pz) - 0.05f, pz, 0f, 1.0f, 1f); }
            }

            // ---- bespoke landmarks
            if (!D.none) {
            PutWeb(lit, BuildMission(), D.missionX, Ground(-D.missionX, D.missionZ) - 0.05f, D.missionZ, 0f);
            for (int k = -1; k <= 1; k += 2) { float px = -D.missionX + k * 15.5f, pz = D.missionZ + 8f; Put(lit, Src("palm", 2 + k), px, Ground(px, pz) - 0.1f, pz, k, 1.05f, 1f); }
            PutWeb(lit, BuildClockTower(), D.clockX, Ground(-D.clockX, D.clockZ + 3f) + 0.05f, D.clockZ, 0f);
            {
                var cb = BuildCrossover(crossHalf); float cyaw = Mathf.Atan2(crossFr.f.x, crossFr.f.z);
                Put(lit, cb, crossFr.pos.x, crossFr.pos.y - 0.15f, crossFr.pos.z, cyaw, 1f, 1f);
            }
            PutWeb(lit, BuildLighthouse(), D.lightX, Ground(-D.lightX, D.lightZ) - 0.6f, D.lightZ, 20f);
            }
            foreach (var b in D.boats) PutWeb(lit, Src(b.kind, (int)(Hash(b.x, b.z) * 9f)), b.x, 0.02f, b.z, b.yaw, b.scale);
            foreach (var l in D.lions) PutWeb(lit, l.kind == "raft" ? BuildLionRaft() : BuildLionRocks(), l.x, l.kind == "raft" ? 0.02f : -0.4f, l.z, l.yaw, l.scale);

            // ---- wharf: timber platforms beside the deck with weathered shacks, finger piers into the harbour
            foreach (var pl in D.platforms)
            {
                const float W0 = 0.3f, W1 = 9.3f; float ds = 1.5f; int n = Mathf.CeilToInt((pl.to - pl.from) / ds);
                for (int j = 0; j < n; j++)
                {
                    float sa = pl.from + j * ds, sb = sa + ds; var fa = track.FrameAt(sa); var fb = track.FrameAt(sb);
                    float mx = (fa.pos.x + fb.pos.x) * 0.5f + fa.r.x * (fa.corridor + 4.8f), mz = (fa.pos.z + fb.pos.z) * 0.5f + fa.r.z * (fa.corridor + 4.8f);
                    if (Ground(mx, mz) > 0.2f) continue;
                    float ya = fa.pos.y - 0.06f, yb = fb.pos.y - 0.06f; int col = (j & 1) != 0 ? 0x9c8666 : 0x8b7658;
                    var a0 = fa.pos + fa.r * (fa.corridor + W0); var a1 = fa.pos + fa.r * (fa.corridor + W1); var b0 = fb.pos + fb.r * (fb.corridor + W0); var b1 = fb.pos + fb.r * (fb.corridor + W1);
                    a0.y = a1.y = ya; b0.y = b1.y = yb;
                    lit.Quad(a0, a1, b0, b1, col, Vector3.up);
                    lit.Quad(a1, a1 - Vector3.up * 0.7f, b1, b1 - Vector3.up * 0.7f, 0x4a3a28, fa.r);
                    if (j % 4 == 0) foreach (float lw in new[] { W1 - 0.3f, 4.8f, W0 + 0.3f }) { var pp = fa.pos + fa.r * (fa.corridor + lw); lit.Tube(new Vector3(pp.x, -6f, pp.z), new Vector3(pp.x, ya, pp.z), 0.34f, 0.3f, 6, 0x5a3d26); }
                }
                float sx = pl.from + 3.2f; int q = 0;
                while (sx + 3.2f < pl.to)
                {
                    q++; bool stall = Hash(sx, 3) < 0.28f; float w = stall ? 4.6f : 6.4f, d = stall ? 3.4f : 5.0f;
                    var fr = track.FrameAt(sx + w / 2f); float lat = fr.corridor + 1.5f + d / 2f; float x = fr.pos.x + fr.r.x * lat, z = fr.pos.z + fr.r.z * lat;
                    if (Ground(x, z) < 0.2f) Put(lit, Src(stall ? "stall" : "shack", q), x, fr.pos.y - 0.04f, z, Mathf.Atan2(-fr.r.x, -fr.r.z), 1f, 0.95f + Hash(sx, 5) * 0.1f);
                    sx += w + 1.2f + Hash(sx, 6) * 1.5f;
                }
            }
            foreach (float ps in D.piers)
            {
                var fr = track.FrameAt(ps); const float L0 = 0.2f, L1 = 13.5f, PW = 1.3f;
                var fwd = new Vector3(fr.f.x, 0f, fr.f.z).normalized; float y = fr.pos.y - 0.12f;
                for (int j = 0; j < 9; j++)
                {
                    float la = L0 + (L1 - L0) * j / 9f, lb = L0 + (L1 - L0) * (j + 1) / 9f; Vector3 pa = fr.pos - fr.r * (fr.corridor + la), pb = fr.pos - fr.r * (fr.corridor + lb); pa.y = pb.y = y;
                    lit.Quad(pa - fwd * PW, pa + fwd * PW, pb - fwd * PW, pb + fwd * PW, (j & 1) != 0 ? 0x9c8666 : 0x8b7658, Vector3.up);
                    if (j % 3 == 2) foreach (int sg in new[] { -1, 1 }) { var pp = pb + fwd * sg * (PW - 0.1f); lit.Tube(new Vector3(pp.x, -6f, pp.z), new Vector3(pp.x, y, pp.z), 0.2f, 0.18f, 5, 0x5a3d26); }
                }
                var end = fr.pos - fr.r * (fr.corridor + L1); lit.Tube(new Vector3(end.x, y, end.z), new Vector3(end.x, y + 2.6f, end.z), 0.06f, 0.05f, 4, 0x4a3a28); lit.Sphere(0.2f, 0xfff0b0, new Xf { x = end.x, y = y + 2.7f, z = end.z }, 5, 4);
                var bp = fr.pos - fr.r * (fr.corridor + L1 + 2.2f) + fwd * 3.2f; var bsrc = Src("fishing", (int)ps); lit.AppendTransformed(bsrc, new Xf { x = bp.x, y = 0.02f, z = bp.z, ry = Mathf.Atan2(fwd.x, fwd.z) + 0.15f }.Matrix(), Color.white);
            }

            // ---- build the meshes
            var litMat = DWMaterials.Lit(true, Gfx.Enhanced);
            var mesh = lit.Build("seaside_lit"); if (mesh != null) MeshChunker.Make("seaside_lit", group, mesh, litMat, true, false);
            if (glow.Triangles > 0) DecoKit.GlowMesh(glow, "seaside_bulbs", group);
        }
    }
}
