// Lantern Pier - a seaside boardwalk funfair at night (length 958.9 m). Fast seafront straight, then a staircase of tight 90-degree corners
// around the funfair (ferris wheel in the infield, roller-coaster silhouette to the north), a high boardwalk run and a jump.
// Port of src/data/tracks/lantern_pier.js. NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (the sea is south of the seafront
// straight at z ~ 112). The lap runs counter-clockwise on the web map (mostly left turns). The control points are the output of the web
// roundedPath() fillet helper for the corner list in the web file, pasted verbatim.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class LanternPier
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "lantern_pier", name = "Lantern Pier", theme = "night", laps = 3, shoulder = 3.2f,
                points = new[]
                {
                    P(-40f, 3f, 112f, 18f, 0f), P(-27.5f, 3f, 112f, 18f, 0f), P(-15f, 3f, 112f, 18f, 0f), P(-2.5f, 3f, 112f, 18f, 0f), P(10f, 3f, 112f, 18f, 0f),
                    P(22.5f, 3f, 112f, 18f, 0f), P(35f, 3f, 112f, 18f, 0f), P(47.5f, 3f, 112f, 18f, 0f), P(60f, 3f, 112f, 18f, 0f), P(72.67f, 3f, 112f, 17.94f, 0f),
                    P(85.33f, 3f, 112f, 17.86f, 0f), P(98f, 3f, 112f, 17.76f, 0f), P(110.67f, 3f, 112f, 17.65f, 0f), P(123.33f, 3f, 112f, 17.53f, 0f),
                    P(136f, 3f, 112f, 17.41f, 0f), P(148.67f, 3f, 112f, 17.3f, 0f), P(161.33f, 3f, 112f, 17.19f, 0f), P(169f, 3f, 112f, 17.13f, 0f),
                    P(174f, 3f, 112f, 17.1f, 0f), P(178.68f, 3f, 111.54f, 17.07f, -1.53f), P(183.18f, 3f, 110.17f, 17.04f, -2.83f),
                    P(187.33f, 3f, 107.96f, 17.02f, -3.7f), P(190.97f, 3f, 104.97f, 17f, -4f), P(193.96f, 3.01f, 101.33f, 16.89f, -3.7f),
                    P(196.17f, 3.02f, 97.18f, 16.75f, -2.83f), P(197.54f, 3.03f, 92.68f, 16.58f, -1.53f), P(198f, 3.04f, 88f, 16.4f, 0f),
                    P(198f, 3.05f, 83f, 16.18f, 0f), P(198f, 3.08f, 76.5f, 15.87f, 0f), P(198f, 3.11f, 65f, 15.31f, 0f), P(198f, 3.15f, 53.5f, 14.76f, 0f),
                    P(198f, 3.17f, 47f, 14.49f, 0f), P(198f, 3.18f, 42f, 14.3f, 0f), P(197.73f, 3.19f, 39.27f, 14.21f, -1.15f),
                    P(196.93f, 3.19f, 36.64f, 14.13f, -2.12f), P(195.64f, 3.2f, 34.22f, 14.06f, -2.77f), P(193.9f, 3.2f, 32.1f, 14f, -3f),
                    P(191.78f, 3.21f, 30.36f, 14f, -2.77f), P(189.36f, 3.23f, 29.07f, 14f, -2.12f), P(186.73f, 3.25f, 28.27f, 14f, -1.15f), P(184f, 3.27f, 28f, 14f, 0f),
                    P(179f, 3.31f, 28f, 14f, 0f), P(171.75f, 3.38f, 28f, 14f, 0f), P(159.5f, 3.5f, 28f, 14f, 0f), P(147.25f, 3.63f, 28f, 14f, 0f),
                    P(140f, 3.7f, 28f, 14f, 0f), P(135f, 3.74f, 28f, 14f, 0f), P(132.46f, 3.76f, 27.75f, 14f, 1.15f), P(130.03f, 3.77f, 27.01f, 14f, 2.12f),
                    P(127.78f, 3.79f, 25.81f, 14f, 2.77f), P(125.81f, 3.8f, 24.19f, 14f, 3f), P(124.19f, 3.82f, 22.22f, 14f, 2.77f),
                    P(122.99f, 3.84f, 19.97f, 14f, 2.12f), P(122.25f, 3.87f, 17.54f, 14f, 1.15f), P(122f, 3.9f, 15f, 14f, 0f), P(122f, 3.96f, 10f, 14f, 0f),
                    P(122f, 4.08f, 2.6f, 14f, 0f), P(122f, 4.29f, -9.8f, 14f, 0f), P(122f, 4.51f, -22.2f, 14f, 0f), P(122f, 4.72f, -34.6f, 14f, 0f),
                    P(122f, 4.84f, -42f, 14f, 0f), P(122f, 4.9f, -47f, 14f, 0f), P(121.75f, 4.93f, -49.54f, 14f, -1.15f), P(121.01f, 4.96f, -51.97f, 14f, -2.12f),
                    P(119.81f, 4.98f, -54.22f, 14f, -2.77f), P(118.19f, 5f, -56.19f, 14f, -3f), P(116.22f, 5.02f, -57.81f, 14.02f, -2.77f),
                    P(113.97f, 5.05f, -59.01f, 14.03f, -2.12f), P(111.54f, 5.08f, -59.75f, 14.06f, -1.15f), P(109f, 5.11f, -60f, 14.08f, 0f),
                    P(104f, 5.18f, -60f, 14.13f, 0f), P(96f, 5.31f, -60f, 14.22f, 0f), P(83f, 5.56f, -60f, 14.4f, 0f), P(70f, 5.82f, -60f, 14.59f, 0f),
                    P(57f, 6.07f, -60f, 14.77f, 0f), P(49f, 6.21f, -60f, 14.86f, 0f), P(44f, 6.28f, -60f, 14.91f, 0f), P(41.27f, 6.32f, -59.73f, 14.94f, -1.15f),
                    P(38.64f, 6.35f, -58.93f, 14.96f, -2.12f), P(36.22f, 6.38f, -57.64f, 14.98f, -2.77f), P(34.1f, 6.4f, -55.9f, 15f, -3f),
                    P(32.36f, 6.32f, -53.78f, 14.97f, -2.77f), P(31.07f, 6.21f, -51.36f, 14.92f, -2.12f), P(30.27f, 6.09f, -48.73f, 14.87f, -1.15f),
                    P(30f, 5.94f, -46f, 14.81f, 0f), P(30f, 5.65f, -41f, 14.69f, 0f), P(30f, 5.17f, -33.5f, 14.49f, 0f), P(30f, 4.7f, -26f, 14.29f, 0f),
                    P(30f, 4.41f, -21f, 14.17f, 0f), P(29.75f, 4.29f, -18.46f, 14.12f, 1.15f), P(29.01f, 4.17f, -16.03f, 14.07f, 2.12f),
                    P(27.81f, 4.08f, -13.78f, 14.03f, 2.77f), P(26.19f, 4f, -11.81f, 14f, 3f), P(24.22f, 3.98f, -10.19f, 14.01f, 2.77f),
                    P(21.97f, 3.97f, -8.99f, 14.02f, 2.12f), P(19.54f, 3.95f, -8.25f, 14.03f, 1.15f), P(17f, 3.93f, -8f, 14.05f, 0f), P(12f, 3.88f, -8f, 14.07f, 0f),
                    P(4.22f, 3.8f, -8f, 14.12f, 0f), P(-8.56f, 3.65f, -8f, 14.22f, 0f), P(-21.33f, 3.48f, -8f, 14.32f, 0f), P(-34.11f, 3.3f, -8f, 14.44f, 0f),
                    P(-46.89f, 3.11f, -8f, 14.55f, 0f), P(-59.67f, 2.93f, -8f, 14.67f, 0f), P(-72.44f, 2.76f, -8f, 14.78f, 0f), P(-85.22f, 2.6f, -8f, 14.87f, 0f),
                    P(-93f, 2.52f, -8f, 14.92f, 0f), P(-98f, 2.48f, -8f, 14.95f, 0f), P(-100.73f, 2.46f, -7.73f, 14.96f, -1.15f),
                    P(-103.36f, 2.44f, -6.93f, 14.98f, -2.12f), P(-105.78f, 2.42f, -5.64f, 14.99f, -2.77f), P(-107.9f, 2.4f, -3.9f, 15f, -3f),
                    P(-109.64f, 2.39f, -1.78f, 14.95f, -2.77f), P(-110.93f, 2.38f, 0.64f, 14.89f, -2.12f), P(-111.73f, 2.36f, 3.27f, 14.82f, -1.15f),
                    P(-112f, 2.35f, 6f, 14.74f, 0f), P(-112f, 2.32f, 11f, 14.58f, 0f), P(-112f, 2.29f, 14f, 14.47f, 0f), P(-112f, 2.27f, 17f, 14.37f, 0f),
                    P(-112f, 2.24f, 22f, 14.21f, 0f), P(-111.77f, 2.23f, 24.34f, 14.15f, -1.15f), P(-111.09f, 2.22f, 26.59f, 14.09f, -2.12f),
                    P(-109.98f, 2.21f, 28.67f, 14.04f, -2.77f), P(-108.49f, 2.2f, 30.49f, 14f, -3f), P(-106.67f, 2.2f, 31.98f, 14f, -2.77f),
                    P(-104.59f, 2.2f, 33.09f, 14f, -2.12f), P(-102.34f, 2.2f, 33.77f, 14f, -1.15f), P(-100f, 2.2f, 34f, 14f, 0f), P(-90f, 2.2f, 34f, 14f, 0f),
                    P(-87.66f, 2.2f, 34.23f, 14f, 1.15f), P(-85.41f, 2.2f, 34.91f, 14f, 2.12f), P(-83.33f, 2.2f, 36.02f, 14f, 2.77f), P(-81.51f, 2.2f, 37.51f, 14f, 3f),
                    P(-80.02f, 2.22f, 39.33f, 14f, 2.77f), P(-78.91f, 2.23f, 41.41f, 14f, 2.12f), P(-78.23f, 2.26f, 43.66f, 14f, 1.15f), P(-78f, 2.28f, 46f, 14f, 0f),
                    P(-78f, 2.35f, 51f, 14f, 0f), P(-78f, 2.4f, 55f, 14f, 0f), P(-78f, 2.45f, 59f, 14f, 0f), P(-78f, 2.52f, 64f, 14f, 0f),
                    P(-78.23f, 2.54f, 66.34f, 14f, 1.15f), P(-78.91f, 2.57f, 68.59f, 14f, 2.12f), P(-80.02f, 2.58f, 70.67f, 14f, 2.77f),
                    P(-81.51f, 2.6f, 72.49f, 14f, 3f), P(-83.33f, 2.61f, 73.98f, 14f, 2.77f), P(-85.41f, 2.62f, 75.09f, 14f, 2.12f),
                    P(-87.66f, 2.64f, 75.77f, 14f, 1.15f), P(-90f, 2.66f, 76f, 14f, 0f), P(-100f, 2.74f, 76f, 14f, 0f), P(-102.34f, 2.76f, 76.23f, 14f, -1.15f),
                    P(-104.59f, 2.78f, 76.91f, 14f, -2.12f), P(-106.67f, 2.79f, 78.02f, 14f, -2.77f), P(-108.49f, 2.8f, 79.51f, 14f, -3f),
                    P(-109.98f, 2.81f, 81.33f, 14.15f, -2.77f), P(-111.09f, 2.82f, 83.41f, 14.34f, -2.12f), P(-111.77f, 2.84f, 85.66f, 14.57f, -1.15f),
                    P(-112f, 2.86f, 88f, 14.83f, 0f), P(-112f, 2.91f, 94.5f, 15.64f, 0f), P(-111.66f, 2.94f, 97.91f, 16.06f, -1.53f),
                    P(-110.67f, 2.96f, 101.2f, 16.45f, -2.83f), P(-109.05f, 2.98f, 104.22f, 16.77f, -3.7f), P(-106.87f, 3f, 106.87f, 17f, -4f),
                    P(-104.22f, 3f, 109.05f, 17.03f, -3.7f), P(-101.2f, 3f, 110.67f, 17.06f, -2.83f), P(-97.91f, 3f, 111.66f, 17.11f, -1.53f),
                    P(-94.5f, 3f, 112f, 17.15f, 0f), P(-89.5f, 3f, 112f, 17.23f, 0f), P(-80.87f, 3f, 112f, 17.38f, 0f), P(-67.25f, 3f, 112f, 17.62f, 0f),
                    P(-53.62f, 3f, 112f, 17.85f, 0f)
                },
            };
            // plank boardwalk (seafront, high trestle run) alternating with the lit midway pavement
            d.sections.Add(new SectionDef { from = 0, to = 252, style = "plank", elevated = true, shoulder = 1.6f });
            d.sections.Add(new SectionDef { from = 252, to = 440, style = "midway" });
            d.sections.Add(new SectionDef { from = 440, to = 600, style = "plank", elevated = true, shoulder = 1.6f });
            d.sections.Add(new SectionDef { from = 600, to = 880, style = "midway" });
            d.sections.Add(new SectionDef { from = 880, to = 959, style = "plank", elevated = true, shoulder = 1.6f });
            d.boostPads.Add(new PadDef { s = 70, lat = -0.45f, len = 9, widthFrac = 0.3f });
            d.boostPads.Add(new PadDef { s = 482, lat = 0, len = 9, widthFrac = 0.36f });
            d.boostPads.Add(new PadDef { s = 640, lat = 0.2f, len = 9, widthFrac = 0.36f });
            d.boostPads.Add(new PadDef { s = 915, lat = 0, len = 9, widthFrac = 0.4f });
            d.ramps.Add(new RampDef { s = 138, lat = 0.1f, len = 10, widthFrac = 0.5f, height = 2.2f });      // the pier jump on the seafront straight
            d.coins.Add(new CoinDef { s = 22, lat = -0.55f, count = 7, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 128, lat = 0.1f, count = 7, spacing = 4.2f, pattern = "arc", height = 3.0f });
            d.coins.Add(new CoinDef { s = 175, lat = 0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 332, lat = 0, count = 6, spacing = 4, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 400, lat = 0.3f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 495, lat = 0, count = 8, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 630, lat = -0.4f, count = 7, spacing = 4.5f, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 765, lat = 0, count = 6, spacing = 3.5f, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 925, lat = 0, count = 8, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 100, 347, 515, 672 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            d.terrain.island = new IslandDef { n = 120, s = 16, e = 90, w = 90, radius = 50, wobble = 3 };
            // set pieces built by NightTheme.Decorate (web coordinates)
            var n = new NightDef { coastZ = 128, moonX = 20 };
            n.wheel = new WheelDef { x = 66, z = 58, r = 22, yaw = 0.2f };
            n.carousel = new CarouselDef { x = -46, z = 56 };
            n.coaster = new CoasterDef { x = -60, z = -112, len = 150, h = 26, yaw = 0 };
            n.arches.Add(new ArchDef { s = 102, sign = 0 }); n.arches.Add(new ArchDef { s = 347, sign = 2 }); n.arches.Add(new ArchDef { s = 500, sign = 4 }); n.arches.Add(new ArchDef { s = 655, sign = 3 });
            n.signs.Add(new SignDef { s = 186, lat = -17, i = 5, w = 9 }); n.signs.Add(new SignDef { s = 410, lat = 15, i = 6, w = 8 }); n.signs.Add(new SignDef { s = 555, lat = -15, i = 1, w = 8 });
            n.signs.Add(new SignDef { s = 720, lat = 15, i = 7, w = 8 }); n.signs.Add(new SignDef { s = 20, lat = -17, i = 1, w = 9 }); n.signs.Add(new SignDef { s = 840, lat = -14, i = 2, w = 8 });
            n.strings.AddRange(new float[] { 22, 62, 168, 200, 275, 395, 510, 640, 690, 800 });
            n.boats.Add(new BoatDef { x = 10, z = 146, yaw = 0.1f }); n.boats.Add(new BoatDef { x = 124, z = 156, yaw = -0.15f }); n.boats.Add(new BoatDef { x = -70, z = 152, yaw = 0.05f });
            n.lighthouse = new LighthouseDef { x = 250, z = 96 };
            foreach (var f in new float[][] { new[] { -60f, 120f, 270f }, new[] { 60f, 150f, 310f }, new[] { 170f, 125f, 280f }, new[] { 250f, 100f, 230f }, new[] { -150f, 110f, 215f },
                                              new[] { 30f, 125f, -240f }, new[] { 150f, 110f, -210f }, new[] { -100f, 115f, -240f }, new[] { 280f, 120f, -60f }, new[] { -210f, 105f, 30f } }) n.fireworks.Add(f);
            d.extra["night"] = n;
            d.scenery.density = 1; d.scenery.seed = 33;
            d.scenery.clearZones.Add(new ClearZone(66, 58, 26)); d.scenery.clearZones.Add(new ClearZone(-46, 56, 12)); d.scenery.clearZones.Add(new ClearZone(-60, -112, 10));
            return d;
        }
    }
}
