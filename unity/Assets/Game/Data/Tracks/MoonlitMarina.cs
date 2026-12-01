// Moonlit Marina - a fast night-time harbour circuit (length 960.3 m). The start / finish quay and one wide banked sweeper are on land;
// the rest of the lap is a comb of four long plank piers over the water, linked by tight 90-degree corners (two back-to-back right-handers
// round each pier head, two left-handers over the water between the middle piers). The road never crosses itself: no bridge, no gap.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (land and the quay to the north, z < -60; the harbour sea to the south). The lap runs clockwise on the
// web map (mostly right turns): east along the quay, the sweeper, down pier 4, up pier 3, down pier 2, up pier 1 (the jump) and back to the quay.
// The control points are a filleted rectangle-comb path (corner radius 22 m, sweeper 55 m) generated offline and pasted verbatim.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class MoonlitMarina
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "moonlit_marina", name = "Moonlit Marina", theme = "night", laps = 3, shoulder = 3.2f,
                points = new[]
                {
                    P(-12f, 3.29f, -80f, 18f, 0f), P(-1.04f, 3.37f, -80f, 18.35f, 0f), P(9.92f, 3.43f, -80f, 18.71f, 0f), P(20.88f, 3.48f, -80f, 19.06f, 0f), P(31.84f, 3.5f, -80f, 19.41f, 0f),
                    P(42.8f, 3.49f, -80f, 19.77f, 0f), P(50f, 3.47f, -80f, 20f, 0f), P(57.18f, 3.44f, -79.53f, 20f, 2.07f), P(64.24f, 3.4f, -78.13f, 20f, 4f), P(71.05f, 3.35f, -75.81f, 20f, 5.66f),
                    P(77.5f, 3.3f, -72.63f, 20f, 6.93f), P(83.48f, 3.24f, -68.63f, 20f, 7.73f), P(88.89f, 3.19f, -63.89f, 20f, 8f), P(93.63f, 3.14f, -58.48f, 20f, 7.73f), P(97.63f, 3.09f, -52.5f, 20f, 6.93f),
                    P(100.81f, 3.05f, -46.05f, 20f, 5.66f), P(103.13f, 3.02f, -39.24f, 20f, 4f), P(104.53f, 3.01f, -32.18f, 20f, 2.07f), P(105f, 3f, -25f, 20f, 0f), P(105f, 3f, -17.8f, 19.74f, 0f),
                    P(105f, 3f, -6.3f, 19.32f, 0f), P(105f, 3f, 5.2f, 18.91f, 0f), P(105f, 3f, 16.69f, 18.49f, 0f), P(105f, 3f, 28.19f, 18.07f, 0f), P(105f, 3f, 39.69f, 17.66f, 0f),
                    P(105f, 3f, 51.19f, 17.24f, 0f), P(105f, 3f, 62.69f, 16.82f, 0f), P(105f, 3f, 74.19f, 16.41f, 0f), P(105f, 3f, 85.68f, 15.99f, 0f), P(105f, 3f, 97.18f, 15.57f, 0f),
                    P(105f, 3f, 108.68f, 15.16f, 0f), P(105f, 3f, 113f, 15f, 0f), P(104.58f, 3f, 117.29f, 15f, 1.15f), P(103.33f, 3f, 121.42f, 15f, 2.12f), P(101.29f, 3f, 125.22f, 15f, 2.77f),
                    P(98.56f, 3f, 128.56f, 15f, 3f), P(95.22f, 3f, 131.29f, 15f, 2.77f), P(91.42f, 3f, 133.33f, 15f, 2.12f), P(87.29f, 3f, 134.58f, 15f, 1.15f), P(83f, 3f, 135f, 15f, 0f),
                    P(78.68f, 3f, 135f, 15f, 0f), P(66.32f, 3f, 135f, 15f, 0f), P(62f, 3f, 135f, 15f, 0f), P(57.71f, 3f, 134.58f, 15f, 1.15f), P(53.58f, 3f, 133.33f, 15f, 2.12f),
                    P(49.78f, 3f, 131.29f, 15f, 2.77f), P(46.44f, 3f, 128.56f, 15f, 3f), P(43.71f, 3f, 125.22f, 15f, 2.77f), P(41.67f, 3f, 121.42f, 15f, 2.12f), P(40.42f, 3f, 117.29f, 15f, 1.15f),
                    P(40f, 3f, 113f, 15f, 0f), P(40f, 3f, 108.68f, 15f, 0f), P(40f, 3f, 96.21f, 15f, 0f), P(40f, 3f, 83.74f, 15f, 0f), P(40f, 3f, 71.26f, 15f, 0f),
                    P(40f, 3f, 58.79f, 15f, 0f), P(40f, 3f, 46.32f, 15f, 0f), P(40f, 3f, 42f, 15f, 0f), P(39.58f, 3f, 37.71f, 15f, -1.15f), P(38.33f, 3f, 33.58f, 15f, -2.12f),
                    P(36.29f, 3f, 29.78f, 15f, -2.77f), P(33.56f, 3f, 26.44f, 15f, -3f), P(30.22f, 3f, 23.71f, 15f, -2.77f), P(26.42f, 3f, 21.67f, 15f, -2.12f), P(22.29f, 3f, 20.42f, 15f, -1.15f),
                    P(18f, 3f, 20f, 15f, 0f), P(13.68f, 3f, 20f, 15f, 0f), P(1.32f, 3f, 20f, 15f, 0f), P(-3f, 3f, 20f, 15f, 0f), P(-7.29f, 3f, 20.42f, 15f, -1.15f),
                    P(-11.42f, 3f, 21.67f, 15f, -2.12f), P(-15.22f, 3f, 23.71f, 15f, -2.77f), P(-18.56f, 3f, 26.44f, 15f, -3f), P(-21.29f, 3f, 29.78f, 15f, -2.77f), P(-23.33f, 3f, 33.58f, 15f, -2.12f),
                    P(-24.58f, 3f, 37.71f, 15f, -1.15f), P(-25f, 3f, 42f, 15f, 0f), P(-25f, 3f, 46.32f, 15f, 0f), P(-25f, 3f, 58.79f, 15f, 0f), P(-25f, 3f, 71.26f, 15f, 0f),
                    P(-25f, 3f, 83.74f, 15f, 0f), P(-25f, 3f, 96.21f, 15f, 0f), P(-25f, 3f, 108.68f, 15f, 0f), P(-25f, 3f, 113f, 15f, 0f), P(-25.42f, 3f, 117.29f, 15f, 1.15f),
                    P(-26.67f, 3f, 121.42f, 15f, 2.12f), P(-28.71f, 3f, 125.22f, 15f, 2.77f), P(-31.44f, 3f, 128.56f, 15f, 3f), P(-34.78f, 3f, 131.29f, 15f, 2.77f), P(-38.58f, 3f, 133.33f, 15f, 2.12f),
                    P(-42.71f, 3f, 134.58f, 15f, 1.15f), P(-47f, 3f, 135f, 15f, 0f), P(-51.32f, 3f, 135f, 15f, 0f), P(-63.68f, 3f, 135f, 15f, 0f), P(-68f, 3f, 135f, 15f, 0f),
                    P(-72.29f, 3f, 134.58f, 15f, 1.15f), P(-76.42f, 3f, 133.33f, 15f, 2.12f), P(-80.22f, 3f, 131.29f, 15f, 2.77f), P(-83.56f, 3f, 128.56f, 15f, 3f), P(-86.29f, 3f, 125.22f, 15f, 2.77f),
                    P(-88.33f, 3f, 121.42f, 15f, 2.12f), P(-89.58f, 3f, 117.29f, 15f, 1.15f), P(-90f, 3f, 113f, 15f, 0f), P(-90f, 3f, 108.68f, 15.08f, 0f), P(-90f, 3f, 96.19f, 15.29f, 0f),
                    P(-90f, 3f, 83.7f, 15.51f, 0f), P(-90f, 3f, 71.21f, 15.73f, 0f), P(-90f, 3f, 58.72f, 15.95f, 0f), P(-90f, 3f, 46.23f, 16.17f, 0f), P(-90f, 3f, 33.74f, 16.39f, 0f),
                    P(-90f, 3f, 21.26f, 16.61f, 0f), P(-90f, 3f, 8.77f, 16.83f, 0f), P(-90f, 3f, -3.72f, 17.05f, 0f), P(-90f, 3f, -16.21f, 17.27f, 0f), P(-90f, 3f, -28.7f, 17.49f, 0f),
                    P(-90f, 3f, -41.19f, 17.71f, 0f), P(-90f, 3f, -53.68f, 17.92f, 0f), P(-90f, 3f, -58f, 18f, 0f), P(-89.58f, 3f, -62.29f, 18f, 1.15f), P(-88.33f, 3f, -66.42f, 18f, 2.12f),
                    P(-86.29f, 3f, -70.22f, 18f, 2.77f), P(-83.56f, 3f, -73.56f, 18f, 3f), P(-80.22f, 3f, -76.29f, 18f, 2.77f), P(-76.42f, 3f, -78.33f, 18f, 2.12f), P(-72.29f, 3f, -79.58f, 18f, 1.15f),
                    P(-68f, 3f, -80f, 18f, 0f), P(-63.68f, 3f, -80f, 18f, 0f), P(-53.34f, 3.02f, -80f, 18f, 0f), P(-43.01f, 3.07f, -80f, 18f, 0f), P(-32.67f, 3.13f, -80f, 18f, 0f),
                    P(-22.34f, 3.21f, -80f, 18f, 0f)
                },
            };
            // lit quay pavement on land, plank piers (elevated, over the harbour water) in between
            d.sections.Add(new SectionDef { from = 0, to = 124, style = "midway" });
            d.sections.Add(new SectionDef { from = 124, to = 862, style = "plank", elevated = true, shoulder = 1.6f });
            d.sections.Add(new SectionDef { from = 862, to = 961, style = "midway" });
            d.boostPads.Add(new PadDef { s = 20, lat = -0.4f, len = 9, widthFrac = 0.3f });
            d.boostPads.Add(new PadDef { s = 110, lat = 0.3f, len = 9, widthFrac = 0.36f });
            d.boostPads.Add(new PadDef { s = 195, lat = 0f, len = 9, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 395, lat = 0.15f, len = 9, widthFrac = 0.36f });
            d.boostPads.Add(new PadDef { s = 560, lat = -0.2f, len = 9, widthFrac = 0.36f });
            d.boostPads.Add(new PadDef { s = 775, lat = 0.1f, len = 9, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 858, lat = 0f, len = 9, widthFrac = 0.36f });
            d.ramps.Add(new RampDef { s = 810, lat = 0.1f, len = 10, widthFrac = 0.5f, height = 2.2f });      // the jump on the long pier run
            d.coins.Add(new CoinDef { s = 15, lat = -0.55f, count = 7, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 170, lat = 0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 262, lat = 0f, count = 6, spacing = 4f, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 385, lat = -0.3f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 545, lat = -0.3f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 580, lat = 0f, count = 6, spacing = 4f, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 705, lat = 0.3f, count = 7, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 795, lat = 0.1f, count = 7, spacing = 4.2f, pattern = "arc", height = 3f });
            d.coins.Add(new CoinDef { s = 838, lat = -0.4f, count = 6, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 45, 240, 420, 745 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            // the harbour: three bays carve the water around the piers; the island (quay, funfair) lies to the north
            d.terrain.bays.Add(new BayDef(-90f, 55f, 110f));
            d.terrain.bays.Add(new BayDef(105f, 55f, 110f));
            d.terrain.bays.Add(new BayDef(7.5f, 80f, 110f));
            d.terrain.island = new IslandDef { n = 95, s = 16, e = 75, w = 75, radius = 50, wobble = 3 };
            // set pieces built by NightTheme.Decorate (web coordinates); wheel / carousel / coaster / lighthouse stand on the northern quay land
            var n = new NightDef { coastZ = 150, moonX = 0 };
            n.wheel = new WheelDef { x = 45, z = -145, r = 22, yaw = 0.2f };
            n.carousel = new CarouselDef { x = -60, z = -118 };
            n.coaster = new CoasterDef { x = -140, z = -145, len = 150, h = 26, yaw = 0 };
            n.arches.Add(new ArchDef { s = 12, sign = 0 }); n.arches.Add(new ArchDef { s = 205, sign = 2 }); n.arches.Add(new ArchDef { s = 395, sign = 4 }); n.arches.Add(new ArchDef { s = 575, sign = 3 }); n.arches.Add(new ArchDef { s = 770, sign = 6 });
            n.signs.Add(new SignDef { s = 30, lat = -17, i = 5, w = 9 }); n.signs.Add(new SignDef { s = 165, lat = -16, i = 1, w = 8 }); n.signs.Add(new SignDef { s = 255, lat = 13, i = 6, w = 8 }); n.signs.Add(new SignDef { s = 590, lat = -13, i = 7, w = 8 }); n.signs.Add(new SignDef { s = 720, lat = 14, i = 2, w = 8 }); n.signs.Add(new SignDef { s = 925, lat = -17, i = 1, w = 9 }); n.signs.Add(new SignDef { s = 945, lat = 16, i = 3, w = 8 });
            n.strings.AddRange(new float[] { 20, 80, 175, 260, 400, 560, 730, 930 });
            n.boats.Add(new BoatDef { x = -57f, z = 70f, yaw = 0.08f }); n.boats.Add(new BoatDef { x = 7f, z = 90f, yaw = -0.12f }); n.boats.Add(new BoatDef { x = 72f, z = 75f, yaw = 0.05f }); n.boats.Add(new BoatDef { x = 165f, z = 105f, yaw = -0.2f });
            n.lighthouse = new LighthouseDef { x = 150, z = -75 };
            foreach (var f in new float[][] { new[] { -120f, 120f, 250f }, new[] { 0f, 150f, 290f }, new[] { 120f, 125f, 260f }, new[] { 230f, 100f, 190f }, new[] { -220f, 110f, 170f }, new[] { 60f, 130f, -250f }, new[] { -150f, 115f, -230f }, new[] { 190f, 110f, -120f }, new[] { -50f, 140f, 320f }, new[] { 150f, 135f, -300f } }) n.fireworks.Add(f);
            d.extra["night"] = n;
            d.scenery.density = 1; d.scenery.seed = 47;
            d.scenery.clearZones.Add(new ClearZone(45, -145, 26)); d.scenery.clearZones.Add(new ClearZone(-60, -118, 12)); d.scenery.clearZones.Add(new ClearZone(-140, -145, 10)); d.scenery.clearZones.Add(new ClearZone(-100, -145, 10)); d.scenery.clearZones.Add(new ClearZone(-60, -145, 10)); d.scenery.clearZones.Add(new ClearZone(-20, -145, 10)); d.scenery.clearZones.Add(new ClearZone(150, -75, 10));
            return d;
        }
    }
}
