// Cinder Peak - a lap around a smoking volcano: switchback climbs up the east flank, a lava-gap jump on the summit ridge and a plunging descent through a lava-burst chicane.
// Port of src/data/tracks/cinder_peak.js (counter-clockwise on the web map).
// GENERATED from src/data/tracks/cinder_peak.js by a one-off script: numbers are WEB coordinates (see TrackDef.cs), the Track engine mirrors x.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    public static class CinderPeak
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "cinder_peak", name = "Cinder Peak", theme = "volcano", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-30f, 5f, 140f, 18f, 0f), P(-18.83f, 5.01f, 140f, 17.96f, 0f), P(-7.67f, 5.02f, 140f, 17.91f, 0f),
                    P(3.5f, 5.04f, 140f, 17.85f, 0f), P(14.67f, 5.05f, 140f, 17.78f, 0f), P(25.83f, 5.06f, 140f, 17.71f, 0f),
                    P(37f, 5.08f, 140f, 17.63f, 0f), P(48.17f, 5.09f, 140f, 17.55f, 0f), P(59.33f, 5.11f, 140f, 17.47f, 0f),
                    P(70.5f, 5.12f, 140f, 17.39f, 0f), P(81.67f, 5.14f, 140f, 17.31f, 0f), P(92.83f, 5.15f, 140f, 17.23f, 0f),
                    P(99f, 5.15f, 140f, 17.19f, 0f), P(104f, 5.16f, 140f, 17.16f, 0f), P(112.97f, 5.3f, 139.12f, 17.11f, -2.68f),
                    P(121.6f, 5.49f, 136.5f, 17.07f, -4.95f), P(129.56f, 5.69f, 132.25f, 17.03f, -6.47f), P(136.53f, 5.89f, 126.53f, 17f, -7f),
                    P(142.25f, 6.1f, 119.56f, 16.93f, -6.47f), P(146.5f, 6.3f, 111.6f, 16.85f, -4.95f), P(149.12f, 6.48f, 102.97f, 16.75f, -2.68f),
                    P(150f, 6.84f, 94f, 16.63f, 0f), P(150f, 7.42f, 89f, 16.56f, 0f), P(150f, 8.21f, 82.67f, 16.47f, 0f),
                    P(150f, 9.73f, 71.33f, 16.3f, 0f), P(150f, 11.38f, 60f, 16.12f, 0f), P(150f, 13.1f, 48.67f, 15.94f, 0f),
                    P(150f, 14.85f, 37.33f, 15.76f, 0f), P(150f, 16.56f, 26f, 15.58f, 0f), P(150f, 18.18f, 14.67f, 15.42f, 0f),
                    P(150f, 19.68f, 3.33f, 15.27f, 0f), P(150f, 20.45f, -3f, 15.2f, 0f), P(150f, 21.01f, -8f, 15.15f, 0f),
                    P(149.58f, 21.22f, -12.29f, 15.1f, -3.83f), P(148.33f, 21.44f, -16.42f, 15.06f, -7.07f), P(146.29f, 21.68f, -20.22f, 15.03f, -9.24f),
                    P(143.56f, 21.93f, -23.56f, 15f, -10f), P(140.22f, 22.19f, -26.29f, 15f, -9.24f), P(136.42f, 22.46f, -28.33f, 15f, -7.07f),
                    P(132.29f, 22.73f, -29.58f, 15f, -3.83f), P(128f, 23.01f, -30f, 15f, 0f), P(120f, 23.54f, -30f, 15f, 0f),
                    P(115.71f, 23.83f, -29.58f, 15f, -3.83f), P(111.58f, 24.11f, -28.33f, 15f, -7.07f), P(107.78f, 24.38f, -26.29f, 15f, -9.24f),
                    P(104.44f, 24.65f, -23.56f, 15f, -10f), P(101.71f, 24.91f, -20.22f, 15f, -9.24f), P(99.67f, 25.15f, -16.42f, 15f, -7.07f),
                    P(98.42f, 25.39f, -12.29f, 15f, -3.83f), P(98f, 25.61f, -8f, 15f, 0f), P(98f, 25.88f, -3f, 15f, 0f),
                    P(98f, 26.26f, 2f, 15f, 0f), P(98f, 27.14f, 12f, 15f, 0f), P(98f, 28.1f, 22f, 15f, 0f),
                    P(98f, 29.03f, 32f, 15f, 0f), P(98f, 29.44f, 37f, 15f, 0f), P(98f, 29.8f, 42f, 15f, 0f),
                    P(97.58f, 29.93f, 46.29f, 15f, 3.83f), P(96.33f, 30.06f, 50.42f, 15f, 7.07f), P(94.29f, 30.2f, 54.22f, 15f, 9.24f),
                    P(91.56f, 30.35f, 57.56f, 15f, 10f), P(88.22f, 30.5f, 60.29f, 15f, 9.24f), P(84.42f, 30.66f, 62.33f, 15f, 7.07f),
                    P(80.29f, 30.83f, 63.58f, 15f, 3.83f), P(76f, 30.99f, 64f, 15f, 0f), P(68f, 31.3f, 64f, 15f, 0f),
                    P(63.71f, 31.47f, 63.58f, 15f, 3.83f), P(59.58f, 31.64f, 62.33f, 15f, 7.07f), P(55.78f, 31.8f, 60.29f, 15f, 9.24f),
                    P(52.44f, 31.95f, 57.56f, 15f, 10f), P(49.71f, 32.11f, 54.22f, 15f, 9.24f), P(47.67f, 32.25f, 50.42f, 15f, 7.07f),
                    P(46.42f, 32.39f, 46.29f, 15f, 3.83f), P(46f, 32.52f, 42f, 15f, 0f), P(46f, 32.78f, 37f, 15f, 0f),
                    P(46f, 33.18f, 32.39f, 15f, 0f), P(46f, 34.04f, 22.78f, 15f, 0f), P(46f, 34.48f, 18.17f, 15f, 0f),
                    P(46f, 34.97f, 13.17f, 15f, 0f), P(45.28f, 36.32f, 0.08f, 15f, -4f), P(43.14f, 37.75f, -12.86f, 15f, 0f),
                    P(42.06f, 38.31f, -17.74f, 15f, 0f), P(40.68f, 39.03f, -23.96f, 15f, 0f), P(38.21f, 40.34f, -35.05f, 15f, 0f),
                    P(36.83f, 41.07f, -41.27f, 15f, 0f), P(35.75f, 41.64f, -46.15f, 15f, 0f), P(33.21f, 43.59f, -63.32f, 15f, 3.46f),
                    P(33.19f, 45.43f, -80.69f, 15f, 3.46f), P(35.67f, 47.11f, -97.87f, 15f, 0f), P(38.11f, 48.1f, -108.99f, 15f, 0f),
                    P(38.79f, 48.35f, -114.83f, 15f, -2.74f), P(38.31f, 48.55f, -120.69f, 15f, -5.14f), P(36.68f, 48.77f, -126.33f, 15f, -6.93f),
                    P(33.97f, 49.01f, -131.55f, 15f, -7.88f), P(30.29f, 49.25f, -136.13f, 15f, -7.88f), P(25.77f, 49.49f, -139.89f, 14.98f, -6.93f),
                    P(20.6f, 49.72f, -142.69f, 14.96f, -5.14f), P(14.98f, 49.94f, -144.42f, 14.93f, -2.74f), P(9.13f, 50.13f, -145f, 14.9f, 0f),
                    P(4.13f, 50.22f, -145f, 14.87f, 0f), P(-1.98f, 50.28f, -145f, 14.84f, 0f), P(-13.1f, 50.39f, -145f, 14.77f, 0f),
                    P(-24.21f, 50.51f, -145f, 14.69f, 0f), P(-35.32f, 50.64f, -145f, 14.61f, 0f), P(-46.44f, 50.77f, -145f, 14.52f, 0f),
                    P(-57.55f, 50.91f, -145f, 14.44f, 0f), P(-68.66f, 51.04f, -145f, 14.36f, 0f), P(-79.78f, 51.16f, -145f, 14.28f, 0f),
                    P(-90.89f, 51.28f, -145f, 14.2f, 0f), P(-97f, 51.34f, -145f, 14.16f, 0f), P(-102f, 51.38f, -145f, 14.13f, 0f),
                    P(-109.41f, 51.31f, -144.27f, 14.09f, -3.06f), P(-116.54f, 51.17f, -142.11f, 14.06f, -5.66f), P(-123.11f, 51.01f, -138.6f, 14.03f, -7.39f),
                    P(-128.87f, 50.84f, -133.87f, 14f, -8f), P(-133.6f, 50.67f, -128.11f, 14f, -7.39f), P(-137.11f, 50.51f, -121.54f, 14f, -5.66f),
                    P(-139.27f, 50.36f, -114.41f, 14f, -3.06f), P(-140f, 50.23f, -107f, 14f, 0f), P(-140f, 49.75f, -102f, 14f, 0f),
                    P(-140f, 48.96f, -96.6f, 14f, 0f), P(-140f, 47.26f, -86.19f, 14f, 0f), P(-140f, 46.31f, -80.79f, 14f, 0f),
                    P(-140f, 45.42f, -75.79f, 14f, 0f), P(-139.35f, 44.08f, -68.14f, 14f, -6.06f), P(-137.4f, 42.82f, -60.71f, 14f, -6.06f),
                    P(-134.22f, 41.71f, -53.73f, 14f, 0f), P(-131.77f, 41.18f, -49.37f, 14f, 0f), P(-129.72f, 40.82f, -45.72f, 14f, 0f),
                    P(-125.22f, 39.9f, -37.72f, 14f, 0f), P(-120.72f, 38.91f, -29.72f, 14f, 0f), P(-118.67f, 38.46f, -26.09f, 14f, 0f),
                    P(-116.22f, 37.95f, -21.73f, 14f, 0f), P(-113.07f, 37.25f, -14.83f, 14f, 3.5f), P(-111.13f, 37.05f, -7.51f, 14f, 6.06f),
                    P(-110.44f, 37.16f, 0.04f, 14f, 7f), P(-111.03f, 37.27f, 7.6f, 14f, 6.06f), P(-112.88f, 37.37f, 14.95f, 14f, 3.5f),
                    P(-115.94f, 36.61f, 21.88f, 14f, 0f), P(-118.33f, 35.69f, 26.27f, 14f, 0f), P(-120.58f, 34.75f, 30.39f, 14f, 0f),
                    P(-125.22f, 32.71f, 38.91f, 14f, 0f), P(-129.86f, 30.81f, 47.41f, 14f, 0f), P(-132.11f, 30.01f, 51.54f, 14f, 0f),
                    P(-134.51f, 29.07f, 55.93f, 14f, 0f), P(-137.53f, 27.39f, 62.77f, 14f, -6.06f), P(-139.38f, 25.5f, 70.02f, 14f, -6.06f),
                    P(-140f, 23.51f, 77.47f, 14f, 0f), P(-140f, 22.19f, 82.47f, 14f, 0f), P(-140f, 21.24f, 86.15f, 14f, 0f),
                    P(-140f, 19.16f, 94.82f, 14f, 0f), P(-140f, 18.38f, 98.5f, 14f, 0f), P(-140f, 17.5f, 103.5f, 14f, 0f),
                    P(-139.3f, 16.35f, 110.62f, 14f, -3.44f), P(-137.22f, 15.06f, 117.47f, 14f, -6.36f), P(-133.85f, 13.68f, 123.78f, 14f, -8.31f),
                    P(-129.31f, 12.28f, 129.31f, 14f, -9f), P(-123.78f, 10.95f, 133.85f, 14.17f, -8.31f), P(-117.47f, 9.74f, 137.22f, 14.39f, -6.36f),
                    P(-110.62f, 8.86f, 139.3f, 14.65f, -3.44f), P(-103.5f, 8.33f, 140f, 14.94f, 0f), P(-98.5f, 7.92f, 140f, 15.17f, 0f),
                    P(-93f, 7.44f, 140f, 15.42f, 0f), P(-82.5f, 6.51f, 140f, 15.93f, 0f), P(-72f, 5.68f, 140f, 16.44f, 0f),
                    P(-61.5f, 5.35f, 140f, 16.93f, 0f), P(-51f, 5.26f, 140f, 17.37f, 0f), P(-40.5f, 5.15f, 140f, 17.74f, 0f),
                },
            };
            d.sections.Add(new SectionDef { from = 783f, to = 796f, gap = true, respawnBack = 70f });
            d.boostPads.Add(new PadDef { s = 96f, lat = 0f, len = 9f, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 396f, lat = 0f, len = 9f, widthFrac = 0.38f });
            d.boostPads.Add(new PadDef { s = 524f, lat = 0f, len = 9f, widthFrac = 0.38f });
            d.boostPads.Add(new PadDef { s = 736f, lat = 0f, len = 10f, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 1192f, lat = 0f, len = 9f, widthFrac = 0.4f });
            d.ramps.Add(new RampDef { s = 262f, lat = 0f, len = 10f, widthFrac = 0.55f, height = 1.7f });
            d.ramps.Add(new RampDef { s = 770f, lat = 0f, len = 13f, widthFrac = 0.7f, height = 3.4f });
            d.coins.Add(new CoinDef { s = 40f, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 222f, lat = 0f, count = 8, spacing = 5f, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 404f, lat = 0.4f, count = 6, spacing = 4f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 575f, lat = 0f, count = 8, spacing = 5f, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 768f, lat = 0f, count = 7, spacing = 4.5f, pattern = "arc", height = 3.4f });
            d.coins.Add(new CoinDef { s = 845f, lat = 0.5f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1012f, lat = 0f, count = 6, spacing = 4.5f, pattern = "arc", height = 2.4f });
            d.coins.Add(new CoinDef { s = 1096f, lat = 0.5f, count = 7, spacing = 4.5f, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 120f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 412f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 610f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 903f, count = 4, spread = 0.7f });
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 954f, lat = 0.6f }.N("period", 6f).N("phase", 0f));
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 1004f, lat = -0.6f }.N("period", 6f).N("phase", 2f));
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 1052f, lat = 0.6f }.N("period", 6f).N("phase", 4f));
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 1102f, lat = -0.6f }.N("period", 6f).N("phase", 1f));
            d.terrain.island = new IslandDef { n = 190f, s = 150f, e = 180f, w = 190f, radius = 90f, wobble = 10f };
            d.terrain.extra["volcano"] = new VolcanoDef { cx = -25f, cz = -10f, R = 330f, H = 150f, craterR = 34f, craterDepth = 20f };
            var rivers = new List<LavaRiverDef>();
            rivers.Add(new LavaRiverDef { from = 214f, to = 300f, side = -1, off = 7f, w = 5.5f });
            rivers.Add(new LavaRiverDef { from = 536f, to = 604f, side = -1, off = 7f, w = 6f });
            rivers.Add(new LavaRiverDef { from = 606f, to = 660f, side = 1, off = 7f, w = 5.5f });
            rivers.Add(new LavaRiverDef { from = 903f, to = 995f, side = -1, off = 7f, w = 6f });
            rivers.Add(new LavaRiverDef { from = 1046f, to = 1112f, side = 1, off = 7f, w = 5.5f });
            d.terrain.extra["rivers"] = rivers;
            var lava = new List<LavaFlowDef>();
            lava.Add(new LavaFlowDef { w = 6f, fall = true, pts = new[] { new Vector2(-42f, -30f), new Vector2(-62f, -48f), new Vector2(-82f, -64f), new Vector2(-96f, -86f), new Vector2(-108f, -108f) } });
            lava.Add(new LavaFlowDef { w = 5f, fall = true, pts = new[] { new Vector2(-8f, -42f), new Vector2(8f, -22f), new Vector2(14f, 4f), new Vector2(16f, 34f) } });
            lava.Add(new LavaFlowDef { w = 6f, fall = true, pts = new[] { new Vector2(40f, 164f), new Vector2(38f, 196f), new Vector2(34f, 232f), new Vector2(30f, 270f) } });
            d.terrain.extra["lava"] = lava;
            d.scenery.density = 1f;
            d.scenery.seed = 31;
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 758f, lat = 3.5f, scale = 1.9f, rot = 0.6f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 758f, lat = -3.5f, scale = 1.9f, rot = 2.1f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 806f, lat = 3.5f, scale = 1.7f, rot = 1.1f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 806f, lat = -3.5f, scale = 1.7f, rot = 0.2f });
            d.scenery.placements.Add(new PlacementDef { kind = "obsidian", s = 14f, lat = 6f, scale = 1.6f });
            d.scenery.placements.Add(new PlacementDef { kind = "obsidian", s = 1235f, lat = -7f, scale = 1.5f });
            return d;
        }
    }
}
