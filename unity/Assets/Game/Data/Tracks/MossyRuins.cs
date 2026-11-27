// Mossy Ruins - twisty jungle figure-eight: the lap crosses itself at a mossy stone bridge (length 1123.3 m).
// Port of src/data/tracks/mossy_ruins.js. NUMBERS ARE WEB COORDINATES (see TrackDef.cs); the Track engine mirrors x into Unity space.
// The control points are the output of the web roundedPath() fillet helper (src/data/tracks/_fillet.js) for the corner list given in the web file
// (dense points, 2 decimals), pasted verbatim so no fillet code is needed here.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class MossyRuins
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "mossy_ruins", name = "Mossy Ruins", theme = "jungle", laps = 3, shoulder = 4f,
                points = new[]
                {
                    P(-90f, 1.3f, 3f, 15f, 0f), P(-79.71f, 1.28f, 1.11f, 15f, 0f), P(-69.42f, 1.24f, -0.79f, 15f, 0f), P(-64.05f, 1.23f, -1.78f, 15f, 0f),
                    P(-59.13f, 1.21f, -2.69f, 15f, 0f), P(-52.01f, 1.2f, -3.28f, 15f, 0f), P(-44.92f, 1.2f, -2.45f, 15f, 0f), P(-40.03f, 1.2f, -1.38f, 15f, 0f),
                    P(-32.46f, 1.2f, 0.27f, 15f, 0f), P(-20f, 1.2f, 3f, 15f, 0f), P(-8f, 1.2f, 2.4f, 15f, 0f), P(4f, 1.2f, 1.8f, 15f, 0f), P(16f, 1.2f, 1.2f, 15f, 0f),
                    P(28f, 1.2f, 0.6f, 15f, 0f), P(40f, 1.2f, 0f, 15f, 0f), P(50.73f, 1.24f, -1.86f, 15f, 0f), P(61.46f, 1.31f, -3.71f, 15f, 0f),
                    P(72.19f, 1.38f, -5.57f, 15f, 0f), P(78f, 1.42f, -6.58f, 15f, 0f), P(82.92f, 1.45f, -7.43f, 15f, 0f), P(88.85f, 1.48f, -7.86f, 15f, 0f),
                    P(94.76f, 1.5f, -7.1f, 15f, 0f), P(100.4f, 1.55f, -5.2f, 14.91f, 0f), P(104.95f, 1.6f, -3.14f, 14.8f, 0f), P(109.48f, 1.66f, -1.09f, 14.68f, 0f),
                    P(118.56f, 1.8f, 3.01f, 14.41f, 0f), P(123.09f, 1.86f, 5.06f, 14.27f, 0f), P(127.64f, 1.92f, 7.12f, 14.15f, 0f),
                    P(131.93f, 1.97f, 8.63f, 14.06f, 0f), P(136.41f, 2f, 9.36f, 14f, 0f), P(140.94f, 2.06f, 9.31f, 14f, 0f), P(145.92f, 2.14f, 8.81f, 14f, 0f),
                    P(152.13f, 2.26f, 8.19f, 14f, 0f), P(163.31f, 2.52f, 7.07f, 14f, 0f), P(169.52f, 2.68f, 6.45f, 14f, 0f), P(174.5f, 2.81f, 5.95f, 14f, 0f),
                    P(181.99f, 2.99f, 5.99f, 14f, 3.06f), P(189.3f, 3.16f, 7.57f, 14f, 5.66f), P(196.13f, 3.3f, 10.64f, 14f, 7.39f), P(202.18f, 3.4f, 15.06f, 14f, 8f),
                    P(207.18f, 3.45f, 20.64f, 14f, 7.39f), P(210.91f, 3.52f, 27.13f, 14f, 5.66f), P(213.22f, 3.6f, 34.25f, 14f, 3.06f), P(214f, 3.69f, 41.7f, 14f, 0f),
                    P(214f, 3.75f, 46.7f, 14f, 0f), P(214f, 3.8f, 50.29f, 14f, 0f), P(214f, 3.84f, 53.88f, 14f, 0f), P(214f, 3.91f, 58.88f, 14f, 0f),
                    P(213.19f, 4f, 66.47f, 14f, 3.47f), P(210.8f, 4.08f, 73.72f, 14f, 6.25f), P(206.93f, 4.15f, 80.3f, 14f, 7.8f), P(201.76f, 4.2f, 85.92f, 14f, 7.8f),
                    P(195.52f, 4.15f, 90.33f, 13.92f, 6.25f), P(188.49f, 4.09f, 93.31f, 13.81f, 3.47f), P(180.99f, 4f, 94.75f, 13.67f, 0f),
                    P(176.01f, 3.95f, 95.17f, 13.58f, 0f), P(170.22f, 3.88f, 95.65f, 13.47f, 0f), P(159.44f, 3.76f, 96.55f, 13.26f, 0f),
                    P(153.64f, 3.7f, 97.03f, 13.17f, 0f), P(148.66f, 3.66f, 97.44f, 13.09f, 0f), P(144.34f, 3.62f, 97.38f, 13.04f, 5.2f),
                    P(140.12f, 3.6f, 96.47f, 13f, 5.2f), P(136.15f, 3.55f, 94.75f, 13f, 0f), P(131.78f, 3.48f, 92.32f, 13f, 0f), P(127.04f, 3.38f, 89.69f, 13f, 0f),
                    P(122.29f, 3.27f, 87.05f, 13f, 0f), P(117.92f, 3.17f, 84.62f, 13f, 0f), P(114.2f, 3.1f, 82.98f, 13f, -3f), P(110.24f, 3.04f, 82.06f, 13f, -5.2f),
                    P(106.18f, 3f, 81.88f, 13f, -6f), P(102.16f, 2.97f, 82.44f, 13.07f, -5.2f), P(98.31f, 2.93f, 83.74f, 13.17f, -3f),
                    P(94.77f, 2.88f, 85.72f, 13.29f, 0f), P(90.65f, 2.82f, 88.55f, 13.46f, 0f), P(88.67f, 2.78f, 89.91f, 13.54f, 0f),
                    P(86.69f, 2.75f, 91.27f, 13.62f, 0f), P(82.57f, 2.69f, 94.11f, 13.78f, 0f), P(78.27f, 2.64f, 96.46f, 13.91f, 4.24f),
                    P(73.59f, 2.6f, 97.88f, 14f, 6f), P(68.71f, 2.58f, 98.33f, 14f, 4.24f), P(63.84f, 2.55f, 97.78f, 14f, 0f), P(58.96f, 2.52f, 96.71f, 14f, 0f),
                    P(56.05f, 2.49f, 96.07f, 14f, 0f), P(53.15f, 2.47f, 95.44f, 14f, 0f), P(48.26f, 2.44f, 94.37f, 14f, 0f), P(44.14f, 2.42f, 93.87f, 14f, -4.33f),
                    P(40f, 2.4f, 94.15f, 14f, -4.33f), P(35.98f, 2.38f, 95.21f, 14f, 0f), P(26.53f, 2.29f, 98.67f, 14f, 0f), P(23.74f, 2.26f, 99.37f, 14f, 3.06f),
                    P(20.86f, 2.24f, 99.46f, 14f, 5.66f), P(18.03f, 2.21f, 98.94f, 14f, 7.39f), P(15.37f, 2.2f, 97.84f, 14f, 8f), P(13f, 2.3f, 96.2f, 14f, 7.39f),
                    P(11.04f, 2.42f, 94.09f, 14f, 5.66f), P(9.56f, 2.57f, 91.62f, 14f, 3.06f), P(8.64f, 2.73f, 88.89f, 14f, 0f), P(7.56f, 3.05f, 84.01f, 14f, 0f),
                    P(5.76f, 3.64f, 75.93f, 14f, 0f), P(2.88f, 4.56f, 62.96f, 14f, 0f), P(0f, 5.2f, 50f, 14f, 0f), P(0f, 5.81f, 37.5f, 14f, 0f),
                    P(0f, 6.7f, 25f, 14f, 0f), P(0f, 7.59f, 12.5f, 14f, 0f), P(0f, 8.2f, 0f, 14f, 0f), P(0f, 7.59f, -12.5f, 14f, 0f), P(0f, 6.7f, -25f, 14f, 0f),
                    P(0f, 5.81f, -37.5f, 14f, 0f), P(0f, 5.2f, -50f, 14f, 0f), P(0f, 4.65f, -62.52f, 14f, 0f), P(0f, 3.85f, -75.04f, 14f, 0f),
                    P(0f, 3.34f, -82.56f, 14f, 0f), P(0f, 3.03f, -87.56f, 14f, 0f), P(-0.33f, 2.83f, -91.02f, 14f, -3.47f), P(-1.33f, 2.66f, -94.34f, 14f, -6.25f),
                    P(-2.94f, 2.51f, -97.42f, 14f, -7.8f), P(-5.11f, 2.4f, -100.13f, 14f, -7.8f), P(-7.76f, 2.42f, -102.37f, 14f, -6.25f),
                    P(-10.79f, 2.44f, -104.06f, 14f, -3.47f), P(-14.1f, 2.48f, -105.13f, 14f, 0f), P(-18.98f, 2.53f, -106.22f, 14f, 0f),
                    P(-26.1f, 2.61f, -107.8f, 14f, 0f), P(-33.23f, 2.69f, -109.38f, 14f, 0f), P(-38.11f, 2.74f, -110.47f, 14f, 0f),
                    P(-42.63f, 2.77f, -110.99f, 14f, -4.33f), P(-47.15f, 2.8f, -110.58f, 14f, -4.33f), P(-51.49f, 2.83f, -109.24f, 14f, 0f),
                    P(-56.09f, 2.88f, -107.29f, 14f, 0f), P(-63.82f, 2.97f, -104f, 14f, 0f), P(-71.55f, 3.07f, -100.72f, 14f, 0f), P(-76.14f, 3.13f, -98.76f, 14f, 0f),
                    P(-80.47f, 3.17f, -97.43f, 14f, 3.54f), P(-84.98f, 3.2f, -97.01f, 14f, 5f), P(-89.48f, 3.19f, -97.53f, 14f, 3.54f),
                    P(-93.78f, 3.17f, -98.95f, 14f, 0f), P(-98.34f, 3.15f, -101f, 14f, 0f), P(-102.52f, 3.12f, -102.88f, 14f, 0f), P(-111.28f, 3.07f, -106.82f, 14f, 0f),
                    P(-115.46f, 3.04f, -108.71f, 14f, 0f), P(-120.02f, 3.02f, -110.76f, 14f, 0f), P(-123.38f, 3.01f, -111.95f, 14f, -4.33f),
                    P(-126.89f, 3f, -112.59f, 14f, -4.33f), P(-130.45f, 2.98f, -112.65f, 14f, 0f), P(-135.44f, 2.94f, -112.33f, 14f, 0f),
                    P(-139.93f, 2.9f, -112.05f, 14f, 0f), P(-149.41f, 2.79f, -111.44f, 14f, 0f), P(-153.9f, 2.74f, -111.16f, 14f, 0f),
                    P(-158.89f, 2.69f, -110.84f, 14f, 0f), P(-161.86f, 2.66f, -110.32f, 14f, -4.34f), P(-164.64f, 2.64f, -109.19f, 14f, -7.82f),
                    P(-167.12f, 2.62f, -107.49f, 14f, -9.75f), P(-169.18f, 2.6f, -105.29f, 14f, -9.75f), P(-170.72f, 2.58f, -102.71f, 14f, -7.82f),
                    P(-171.68f, 2.56f, -99.86f, 14f, -4.34f), P(-172f, 2.53f, -96.87f, 14f, 0f), P(-172f, 2.48f, -91.87f, 14f, 0f), P(-172f, 2.41f, -86.44f, 14f, 0f),
                    P(-172f, 2.35f, -81f, 14f, 0f), P(-172f, 2.29f, -76f, 14f, 0f), P(-171.73f, 2.26f, -73.27f, 14f, -3.83f), P(-170.93f, 2.24f, -70.64f, 14f, -7.07f),
                    P(-169.64f, 2.22f, -68.22f, 14f, -9.24f), P(-167.9f, 2.2f, -66.1f, 14f, -10f), P(-165.78f, 2.19f, -64.36f, 14f, -9.24f),
                    P(-163.36f, 2.17f, -63.07f, 14f, -7.07f), P(-160.73f, 2.15f, -62.27f, 14f, -3.83f), P(-158f, 2.12f, -62f, 14f, 0f), P(-153f, 2.07f, -62f, 14f, 0f),
                    P(-149.43f, 2.03f, -62f, 14f, 0f), P(-145.86f, 2f, -62f, 14f, 0f), P(-140.86f, 1.94f, -62f, 14f, 0f), P(-136.57f, 1.9f, -61.54f, 14f, 2.6f),
                    P(-132.48f, 1.86f, -60.16f, 14f, 4.69f), P(-128.79f, 1.82f, -57.95f, 14f, 5.85f), P(-125.65f, 1.8f, -54.99f, 14f, 5.85f),
                    P(-123.22f, 1.78f, -51.43f, 14.04f, 4.69f), P(-121.61f, 1.76f, -47.43f, 14.1f, 2.6f), P(-120.89f, 1.73f, -43.17f, 14.17f, 0f),
                    P(-120.6f, 1.7f, -38.18f, 14.26f, 0f), P(-120.19f, 1.64f, -31.3f, 14.4f, 0f), P(-119.5f, 1.54f, -19.43f, 14.65f, 0f),
                    P(-119.09f, 1.49f, -12.55f, 14.78f, 0f), P(-118.8f, 1.45f, -7.56f, 14.87f, 0f), P(-118.38f, 1.44f, -4.98f, 14.91f, -3.06f),
                    P(-117.45f, 1.42f, -2.53f, 14.94f, -5.66f), P(-116.06f, 1.41f, -0.32f, 14.98f, -7.39f), P(-114.24f, 1.4f, 1.56f, 15f, -8f),
                    P(-112.09f, 1.39f, 3.04f, 15f, -7.39f), P(-109.68f, 1.38f, 4.06f, 15f, -5.66f), P(-107.11f, 1.37f, 4.57f, 15f, -3.06f),
                    P(-104.5f, 1.36f, 4.55f, 15f, 0f), P(-99.53f, 1.34f, 4.02f, 15f, 0f), P(-97.25f, 1.32f, 3.78f, 15f, 0f)
                },
            };
            // two stone arch bridges (the lap crosses over its own lower road at s~675; a low ford bridge crosses the river at s~136)
            d.sections.Add(new SectionDef { from = 114, to = 158, style = "bridge", shoulder = 1.2f, elevated = true });
            d.sections.Add(new SectionDef { from = 641, to = 709, style = "bridge", shoulder = 1.2f, elevated = true });
            d.boostPads.Add(new PadDef { s = 98, lat = 0, len = 9, widthFrac = 0.38f });         // out of the underpass, into the ford jump
            d.boostPads.Add(new PadDef { s = 396, lat = 0, len = 9, widthFrac = 0.36f });        // out of the big sweeper
            d.boostPads.Add(new PadDef { s = 602, lat = 0.25f, len = 9, widthFrac = 0.34f });    // up the climb to the bridge
            d.boostPads.Add(new PadDef { s = 1014, lat = 0, len = 8, widthFrac = 0.36f });       // out of the hairpin
            d.ramps.Add(new RampDef { s = 119, lat = 0, len = 10, widthFrac = 0.55f, height = 2.3f });   // the river jump (fly over the water with the falls behind)
            d.coins.Add(new CoinDef { s = 22, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 112, lat = 0, count = 7, spacing = 4.2f, pattern = "arc", height = 3.0f });
            d.coins.Add(new CoinDef { s = 300, lat = 0.55f, count = 8, spacing = 5, pattern = "line" });
            d.coins.Add(new CoinDef { s = 452, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 612, lat = 0, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 722, lat = -0.4f, count = 6, spacing = 4.5f, pattern = "arc", height = 2.2f });
            d.coins.Add(new CoinDef { s = 830, lat = 0, count = 7, spacing = 4.5f, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 952, lat = -0.55f, count = 7, spacing = 4, pattern = "line" });
            foreach (var s in new float[] { 200, 420, 738, 926 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            d.terrain.island = new IslandDef { n = 140, s = 140, e = 140, w = 140, radius = 80, wobble = 6 };
            d.terrain.layered = true;
            // theme-specific terrain features (web coordinates, read by JungleTheme)
            d.terrain.extra["river"] = new RiverDef { w = 8, pts = new[] { new[] { 46f, -62f }, new[] { 44f, -36f }, new[] { 46f, -12f }, new[] { 46f, 10f }, new[] { 58f, 30f }, new[] { 84f, 46f }, new[] { 100f, 44f } } };
            d.terrain.extra["pool"] = new PoolDef { x = 46, z = -78, r = 19 };
            d.terrain.extra["lake"] = new PoolDef { x = 102, z = 42, r = 17 };
            d.terrain.extra["fall"] = new FallDef { x = 46, z0 = -86, w = 18, height = 30, ramp = 10 };
            // set pieces built by JungleTheme.Decorate (web coordinates)
            var j = new JungleDef();
            j.bridges.Add(new BridgeDef { s = 675, half = 13, total = 34, yS = 5.2f, thick = 1.15f });
            j.bridges.Add(new BridgeDef { s = 136, half = 8, total = 22, yS = -0.3f, thick = 0.8f, bse = -5f });
            j.gates.Add(new GateDef { s = 52, kind = "sun" }); j.gates.Add(new GateDef { s = 608, kind = "serpent" }); j.gates.Add(new GateDef { s = 740, kind = "monkey" });
            j.pyramid = new PyramidDef { x = -62, z = -50, size = 34, tiers = 5 };
            j.statues.Add(new StatueDef { x = -199, z = -86, yaw = System.MathF.PI / 2f, scale = 1.5f });
            j.torches.Add(new TorchRun { s0 = 225, s1 = 300, every = 22 }); j.torches.Add(new TorchRun { s0 = 430, s1 = 560, every = 26 }); j.torches.Add(new TorchRun { s0 = 880, s1 = 1010, every = 20 });
            j.shafts = 12;
            d.extra["jungle"] = j;
            d.scenery.density = 1; d.scenery.seed = 21;
            d.scenery.clearZones.Add(new ClearZone(-62, -50, 30)); d.scenery.clearZones.Add(new ClearZone(-199, -86, 16)); d.scenery.clearZones.Add(new ClearZone(46, -78, 24));
            return d;
        }
    }
}
