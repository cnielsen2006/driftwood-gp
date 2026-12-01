// Minigolf theme: the bespoke giant landmarks of the course. Every builder returns a UNITY-space Mesher in local coordinates (origin on the ground, +z = front / toe / tip,
// +x = right) that the decorate code appends (rotated + scaled) into the one lit set-piece mesh: pencil + scorecard (bus sized), dropped ice-cream cone, soda can, sneaker,
// lighthouse, flag cups with a pole that vanishes into the sky, tee marker, rubber ducks, the big ball.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP
{
    public static partial class MiniGolfTheme
    {
        static void BigBall(Mesher m, float x, float z, float r, int col, int seed, float lift = 0.9f)
        {
            float cy = r * lift; Vector3 c = new Vector3(x, cy, z);
            int lo = Kit.Shade(col, 0.8f), mid = Kit.Shade(col, 0.91f);
            Func<float, float, float, int> dimple = (px, py, pz) =>
            {
                float nx = (px - c.x) / r, ny = (py - c.y) / r, nz = (pz - c.z) / r;
                double hsh = Hash3(Math.Floor(nx * 5.0 + seed) + 11, Math.Floor(ny * 5.0) + 5, Math.Floor(nz * 5.0) - seed);
                return hsh < 0.3 ? lo : hsh < 0.58 ? mid : col;
            };
            m.Add(Prim.Icosahedron(r, 2), new Xf { x = x, y = cy, z = z, ry = seed * 0.7f }, dimple);
        }

        /// <summary>The hole: white rim, dark cup, a pole of height H with a pennant, scaled by sc.</summary>
        static Mesher BuildFlagCup(float sc, float H)
        {
            var m = new Mesher();
            float R = 3.9f * sc;
            m.Cyl(R + 0.5f, R + 0.7f, 0.7f, 18, 0xf6f3ea, new Xf { y = 0.25f });
            m.Cyl(R - 0.8f, R - 0.8f, 0.76f, 18, 0x0d1514, new Xf { y = 0.28f });
            m.Tube(new Vector3(R * 0.25f, -0.2f, 0f), new Vector3(R * 0.25f, H, 0f), 0.62f * sc, 0.26f * sc, 8, 0xf4f4f4);
            m.Sphere(0.7f * sc, 0xffd24a, new Xf { x = R * 0.25f, y = H + 0.4f }, 8, 6);
            float px = R * 0.25f; float fw = 17f * sc, fh = 10.5f * sc;
            Vector3 a = new Vector3(px, H - 1f, 0f), b = new Vector3(px, H - 1f - fh, 0f), c = new Vector3(px + fw, H - 1f - fh * 0.5f, 1.2f);
            m.Tri(a, b, c, 0xe8332c); m.Tri(a, c, b, 0xe8332c);
            Vector3 a2 = new Vector3(px, H - 1f - fh * 0.3f, 0f), b2 = new Vector3(px, H - 1f - fh * 0.62f, 0f), c2 = new Vector3(px + fw * 0.62f, H - 1f - fh * 0.5f, 0.8f);
            m.Tri(a2, b2, c2, 0xfff3d0); m.Tri(a2, c2, b2, 0xfff3d0);
            return m;
        }

        static Mesher BuildPencil()          // lying on the ground, ~27 m long, tip towards +z
        {
            var m = new Mesher(); float R = 1.2f;
            Xf at(float z) { return new Xf { y = R * 0.95f, z = z, rx = Mathf.PI / 2 }; }
            m.Cyl(R, R, 20f, 6, 0xffc92c, at(0f));
            foreach (float z in new[] { -7f, -1f, 5f }) m.Cyl(R + 0.04f, R + 0.04f, 0.9f, 6, 0xf08a1c, at(z));
            m.Cyl(R * 1.03f, R * 1.03f, 2.4f, 6, 0xc9ced6, at(-11.2f));                 // ferrule
            m.Cyl(R * 0.97f, R * 0.97f, 1.8f, 6, 0xff7f9c, at(-13.3f));                 // eraser
            m.Cone(R, 4f, 6, 0xf2d3a0, new Xf { y = R * 0.95f, z = 12f, rx = Mathf.PI / 2 });
            m.Cone(0.5f, 1.8f, 6, 0x2c2c33, new Xf { y = R * 0.95f, z = 13.3f, rx = Mathf.PI / 2 });
            return m;
        }

        static Mesher BuildScorecard()       // a ~13 x 19 m card: green header, ruled lines, scribbled scores
        {
            var m = new Mesher(); float W = 13f, L = 19f;
            m.Box(W, 0.5f, L, 0xfaf6e6, new Xf { y = 0.25f });
            m.Box(W, 0.06f, 3f, 0x2d8f4e, new Xf { y = 0.53f, z = L / 2 - 1.5f });
            m.Box(W - 1.6f, 0.07f, 0.7f, 0xfaf6e6, new Xf { y = 0.58f, z = L / 2 - 1.5f });
            for (int i = 0; i < 9; i++) m.Box(W - 0.8f, 0.06f, 0.16f, 0x3f74b8, new Xf { y = 0.53f, z = L / 2 - 4f - i * 1.7f });
            for (int j = 0; j < 4; j++) m.Box(0.16f, 0.06f, L - 4.2f, 0xd9534f, new Xf { y = 0.53f, x = -W / 2 + 2.2f + j * 2.9f, z = -1.8f });
            for (int i = 0; i < 9; i++) for (int j = 0; j < 4; j++)
                {
                    if (Hash3(i, j, 4) < 0.35) continue;
                    m.Box(0.5f, 0.07f, 1.0f, 0x2a2d3a, new Xf { y = 0.58f, x = -W / 2 + 3.6f + j * 2.9f + ((float)Hash3(i, j, 5) - 0.5f) * 0.6f, z = L / 2 - 4.8f - i * 1.7f, ry = ((float)Hash3(i, j, 6) - 0.5f) * 0.8f });
                }
            return m;
        }

        static Mesher BuildIceCream()        // a waffle cone lying on its side (tip towards +z), the pink scoop spilled in front of the mouth
        {
            var m = new Mesher(); float R = 4.6f; Vector3 a = new Vector3(0f, 4.6f, -9f), b = new Vector3(0f, 0.25f, 9f);
            int n = 9;
            for (int i = 0; i < n; i++)
            {
                float u0 = i / (float)n, u1 = (i + 1) / (float)n;
                m.Tube(a + (b - a) * u0, a + (b - a) * u1, Mathf.Max(0.25f, R * (1f - u0)), Mathf.Max(0.25f, R * (1f - u1)), 10, (i & 1) != 0 ? 0xe9b36a : 0xd3913f);
            }
            m.Cyl(R * 0.9f, R * 0.9f, 0.3f, 10, 0x5b3a1e, new Xf { y = 4.6f, z = -9.1f, rx = Mathf.PI / 2 - 0.24f });
            BigBall(m, 0.6f, -13.5f, 4.9f, 0xff9ec4, 4, 0.93f);
            m.Cyl(7.4f, 7.4f, 0.22f, 14, 0xffb7d3, new Xf { x = 0.6f, y = 0.1f, z = -14.5f });
            m.Cyl(4.0f, 4.0f, 0.3f, 12, 0xffa6cb, new Xf { x = 3.5f, y = 0.12f, z = -8.2f });
            m.Sphere(1.05f, 0xd7263d, new Xf { x = 0.6f, y = 9.6f, z = -13.5f }, 8, 6);
            return m;
        }

        static Mesher BuildCan()             // an upright soda can, ~15 m tall
        {
            var m = new Mesher();
            m.Cyl(3.8f, 4.2f, 0.7f, 18, 0xc9ced6, new Xf { y = 0.35f });
            m.Cyl(4.2f, 4.2f, 13f, 18, 0xdd2230, new Xf { y = 7.2f });
            m.Cyl(4.26f, 4.26f, 4.2f, 18, 0xffffff, new Xf { y = 8.4f });
            m.Cyl(4.3f, 4.3f, 1.3f, 18, 0x1a4fb8, new Xf { y = 8.4f });
            m.Cyl(3.7f, 4.2f, 0.9f, 18, 0xc9ced6, new Xf { y = 14.15f });
            m.Cyl(3.5f, 3.5f, 0.3f, 18, 0xdfe3e8, new Xf { y = 14.7f });
            m.Box(1.6f, 0.2f, 2.8f, 0xaab0b8, new Xf { y = 14.95f, z = -0.4f });
            m.Cyl(0.9f, 0.9f, 0.3f, 10, 0xaab0b8, new Xf { y = 15.0f, z = 0.9f });
            return m;
        }

        static Mesher BuildSneaker()         // a white-and-blue trainer, ~28 m long, toe towards +z
        {
            var m = new Mesher();
            m.Box(10.2f, 2.2f, 27f, 0xfdfdfd, new Xf { y = 1.1f, z = 0f });
            m.Box(10.3f, 0.7f, 27.1f, 0xe8332c, new Xf { y = 0.35f });
            m.Sphere(5.1f, 0xfdfdfd, new Xf { y = 3.0f, z = 8.0f, sy = 0.62f, sz = 1.25f }, 12, 8);
            m.Box(8.8f, 6.4f, 14f, 0x3d7bf0, new Xf { y = 5.4f, z = -3.2f });
            m.Box(8.4f, 3.4f, 6.6f, 0x2f66d0, new Xf { y = 10.0f, z = -7.2f });
            m.Box(5.2f, 7.4f, 1.1f, 0xfdfdfd, new Xf { y = 8.4f, z = 3.2f, rx = -0.5f });
            for (int i = 0; i < 5; i++) m.Box(6.6f, 0.65f, 1.0f, 0xffffff, new Xf { y = 8.4f - i * 0.15f + 0.9f, z = 2.6f + i * 1.15f, rx = -0.25f });
            foreach (int sg in new[] { -1, 1 })
            {
                m.Box(0.4f, 3.6f, 10f, 0xff9a2a, new Xf { x = sg * 4.45f, y = 5.3f, z = -3.2f, rx = 0.1f });
                m.Box(0.45f, 2.0f, 2.0f, 0xffffff, new Xf { x = sg * 4.5f, y = 8.0f, z = -9.2f });
            }
            m.Box(6.2f, 2.4f, 0.7f, 0x6f95e8, new Xf { y = 11.9f, z = -10.6f });
            return m;
        }

        static Mesher BuildLighthouse(float scale, out float lampY)      // tapered red / white tower with gallery, lantern room and a red cap; the beacon beams are separate
        {
            var m = new Mesher(); float y = 0f;
            m.Cyl(9.4f, 10f, 3f, 16, 0x8e949e, new Xf { y = 1.5f }); y = 3f;
            float rb = 7.4f, rt = 4.9f; int bands = 7; float bh = 6.4f;
            for (int i = 0; i < bands; i++)
            {
                float r0 = rb + (rt - rb) * i / bands, r1 = rb + (rt - rb) * (i + 1) / bands;
                m.Cyl(r1, r0, bh, 16, (i & 1) == 0 ? 0xe8332c : 0xfaf6ea, new Xf { y = y + bh / 2 }); y += bh;
            }
            m.Box(2.6f, 4.4f, 0.6f, 0x3a2a22, new Xf { y = 5.2f, z = 7.5f });
            for (int i = 1; i < bands - 1; i++) m.Box(1.4f, 2.4f, 0.5f, 0x24385e, new Xf { y = 3f + i * bh + 3f, z = rb + 0.1f - i * 0.4f });
            m.Cyl(6.8f, 6.8f, 0.9f, 16, 0x2e3138, new Xf { y = y + 0.45f });
            for (int i = 0; i < 12; i++) { float a = i / 12f * Mathf.PI * 2f; m.Box(0.35f, 1.5f, 0.35f, 0x2e3138, new Xf { x = Mathf.Sin(a) * 6.5f, y = y + 1.65f, z = Mathf.Cos(a) * 6.5f }); }
            m.Cyl(6.6f, 6.6f, 0.3f, 16, 0xe8332c, new Xf { y = y + 2.3f });
            y += 0.9f;
            m.Cyl(3.4f, 3.4f, 5f, 12, 0xfff2a8, new Xf { y = y + 2.5f });
            for (int i = 0; i < 6; i++) { float a = i / 6f * Mathf.PI * 2f; m.Box(0.45f, 5.2f, 0.45f, 0x2e3138, new Xf { x = Mathf.Sin(a) * 3.5f, y = y + 2.5f, z = Mathf.Cos(a) * 3.5f }); }
            lampY = y + 2.5f; y += 5f;
            m.Cone(4.8f, 4.4f, 12, 0xe8332c, new Xf { y = y + 2.2f }); m.Sphere(0.6f, 0xffd24a, new Xf { y = y + 4.6f }, 6, 5);
            return m;
        }

        static Mesher BuildTee()             // tee marker: two coloured balls on pegs 14 m apart, a wooden sign between them
        {
            var m = new Mesher();
            foreach (int sg in new[] { -1, 1 })
            {
                m.Cone(0.5f, 2.2f, 6, 0x9a6a3a, new Xf { x = sg * 7f, y = 1.1f });
                BigBall(m, sg * 7f, 0f, 1.7f, sg < 0 ? 0xff9a2a : 0x2f8cff, 3 + sg, 2.0f);
            }
            m.Box(0.5f, 4f, 0.5f, 0x7a4a22, new Xf { y = 2f }); m.Box(4.2f, 3.2f, 0.4f, 0xfaf6ea, new Xf { y = 4.6f }); m.Box(4.6f, 0.4f, 0.5f, 0xe8332c, new Xf { y = 6.4f });
            m.Box(0.55f, 2.2f, 0.5f, 0xe8332c, new Xf { y = 4.6f, x = 0.3f, z = -0.1f });
            return m;
        }

        static Mesher BuildDuck()            // a rubber duck, ~7 m long, beak towards +z
        {
            var m = new Mesher();
            m.Sphere(2.5f, 0xffd21e, new Xf { y = 1.5f, sx = 1f, sy = 0.78f, sz = 1.3f }, 12, 8);
            m.Sphere(1.55f, 0xffd21e, new Xf { y = 4.2f, z = 1.6f }, 10, 8);
            m.Box(1.5f, 0.55f, 1.8f, 0xff8a1c, new Xf { y = 3.9f, z = 3.3f });
            m.Sphere(0.28f, 0x14171e, new Xf { x = 0.85f, y = 4.7f, z = 2.7f }, 5, 4); m.Sphere(0.28f, 0x14171e, new Xf { x = -0.85f, y = 4.7f, z = 2.7f }, 5, 4);
            m.Sphere(1.4f, 0xffbe10, new Xf { x = 2.1f, y = 2.0f, z = -0.4f, sx = 0.4f, sy = 0.7f, sz = 1.1f }, 6, 5); m.Sphere(1.4f, 0xffbe10, new Xf { x = -2.1f, y = 2.0f, z = -0.4f, sx = 0.4f, sy = 0.7f, sz = 1.1f }, 6, 5);
            m.Cone(0.8f, 1.6f, 5, 0xffd21e, new Xf { y = 2.9f, z = -3.4f, rx = -0.9f });
            return m;
        }
    }
}
