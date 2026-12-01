// Firefly Hollow - technical jungle L-boomerang: a chicane, a long climb up the east side to a hairpin on the hilltop, then a fast downhill run
// with a jump back along the south arm (length 1081.4 m). The road never crosses itself (no bridge, no layered terrain), unlike Mossy Ruins.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs); the Track engine mirrors x into Unity space. The control points are a fillet-rounded corner list
// (chicane R30, east corner R38, hairpin R30, other corners R36 / R90 bends), dense points, 2 decimals, pasted verbatim so no fillet code is needed here.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class FireflyHollow
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "firefly_hollow", name = "Firefly Hollow", theme = "jungle", laps = 3, shoulder = 4f,
                points = new[]
                {
                    P(-70f, 1.5f, -110f, 15f, 0f), P(-41.64f, 1.5f, -110f, 15f, 0f), P(-13.5f, 1.5f, -110f, 15f, 0f),
                    P(14.64f, 1.5f, -110f, 14f, 0f), P(19.67f, 1.5f, -110f, 14f, 0.55f), P(26.93f, 1.51f, -109.11f, 14f, 6.31f),
                    P(33.75f, 1.52f, -106.49f, 14f, 4.52f), P(38.14f, 1.52f, -103.64f, 14f, 0f), P(60.46f, 1.58f, -86.2f, 14f, 0f),
                    P(61.26f, 1.58f, -85.58f, 14f, -0.55f), P(67.53f, 1.59f, -81.81f, 14f, -6.31f), P(74.52f, 1.6f, -79.67f, 14f, -4.52f),
                    P(79.73f, 1.61f, -79.22f, 14f, 0f), P(107.84f, 1.65f, -79.22f, 14f, 0f), P(135.94f, 1.7f, -79.22f, 14f, 0f),
                    P(152f, 1.94f, -79.22f, 14f, 0.14f), P(159.04f, 2.12f, -78.56f, 14f, 2.05f), P(165.84f, 2.34f, -76.61f, 14f, 3.67f),
                    P(172.16f, 2.61f, -73.43f, 14f, 4.79f), P(177.78f, 2.91f, -69.14f, 14f, 5.26f), P(182.5f, 3.22f, -63.88f, 14f, 5f),
                    P(186.17f, 3.52f, -57.83f, 14f, 4.05f), P(188.66f, 3.82f, -51.21f, 14f, 2.55f), P(189.88f, 4.13f, -44.25f, 14f, 0.7f),
                    P(190f, 4.26f, -41.22f, 14f, 0f), P(190f, 5.46f, -13.17f, 14f, 0f), P(190f, 6.66f, 14.87f, 14f, 0f),
                    P(190f, 7.87f, 42.91f, 14f, 0f), P(190f, 9.07f, 70.95f, 14f, 0f), P(190f, 10.18f, 99f, 14f, 0f),
                    P(190f, 10.28f, 102f, 15f, 0.22f), P(189.18f, 10.49f, 108.95f, 15f, 3.2f), P(186.78f, 10.65f, 115.53f, 15f, 5.5f),
                    P(182.91f, 10.76f, 121.37f, 15f, 6.61f), P(177.8f, 10.84f, 126.15f, 15f, 6.3f), P(171.71f, 10.9f, 129.62f, 15f, 4.63f),
                    P(164.99f, 10.94f, 131.58f, 15f, 1.98f), P(160f, 10.95f, 132f, 14f, 0f), P(160f, 10.95f, 132f, 15f, 0.22f),
                    P(153.05f, 10.96f, 131.18f, 15f, 3.2f), P(146.47f, 10.95f, 128.78f, 15f, 5.5f), P(140.63f, 10.92f, 124.91f, 15f, 6.61f),
                    P(135.85f, 10.88f, 119.8f, 15f, 6.3f), P(132.38f, 10.83f, 113.71f, 15f, 4.63f), P(130.42f, 10.76f, 106.99f, 15f, 1.98f),
                    P(130f, 10.7f, 102f, 14f, 0f), P(130f, 10.4f, 74f, 14f, 0f), P(130f, 10.11f, 46f, 14f, 0f),
                    P(130f, 9.89f, 26f, 14f, -0.16f), P(129.31f, 9.8f, 18.98f, 14f, -2.27f), P(127.26f, 9.72f, 12.22f, 14f, -4.04f),
                    P(123.93f, 9.63f, 6f, 14f, -5.19f), P(119.46f, 9.54f, 0.54f, 14f, -5.55f), P(114f, 9.45f, -3.93f, 14f, -5.07f),
                    P(107.78f, 9.36f, -7.26f, 14f, -3.82f), P(101.02f, 9.26f, -9.31f, 14f, -1.98f), P(94f, 9.16f, -10f, 14f, 0f),
                    P(65.37f, 8.71f, -10f, 14f, 0f), P(51.05f, 8.43f, -10f, 14f, -0.17f), P(43.73f, 8.24f, -9.7f, 14f, -2f),
                    P(36.45f, 8.01f, -8.81f, 14f, -1.84f), P(29.28f, 7.74f, -7.33f, 14f, 0f), P(1.79f, 6.34f, -0.47f, 14f, 0f),
                    P(-25.69f, 4.83f, 6.38f, 14f, 0f), P(-46.31f, 3.89f, 11.52f, 14f, 0.17f), P(-53.48f, 3.65f, 13f, 14f, 2f),
                    P(-60.76f, 3.45f, 13.89f, 14f, 1.84f), P(-68.08f, 3.28f, 14.19f, 14f, 0f), P(-96.65f, 2.74f, 14.19f, 14f, 0f),
                    P(-114f, 2.48f, 14.19f, 14f, 0.16f), P(-121.02f, 2.4f, 13.5f, 14f, 2.27f), P(-127.78f, 2.33f, 11.45f, 14f, 4.04f),
                    P(-134f, 2.28f, 8.13f, 14f, 5.19f), P(-139.46f, 2.25f, 3.65f, 14f, 5.55f), P(-143.93f, 2.21f, -1.81f, 14f, 5.07f),
                    P(-147.26f, 2.17f, -8.03f, 14f, 3.82f), P(-149.31f, 2.13f, -14.78f, 14f, 1.98f), P(-150f, 2.09f, -21.81f, 14f, 0f),
                    P(-150f, 1.94f, -49.91f, 14f, 0f), P(-150f, 1.8f, -74f, 14f, 0.16f), P(-149.31f, 1.77f, -81.02f, 14f, 2.27f),
                    P(-147.26f, 1.73f, -87.78f, 14f, 4.04f), P(-143.93f, 1.69f, -94f, 14f, 5.19f), P(-139.46f, 1.65f, -99.46f, 14f, 5.55f),
                    P(-134f, 1.61f, -103.93f, 14f, 5.07f), P(-127.78f, 1.58f, -107.26f, 15f, 3.82f), P(-121.02f, 1.55f, -109.31f, 15f, 1.98f),
                    P(-114f, 1.53f, -110f, 15f, 0f), P(-85.86f, 1.5f, -110f, 15f, 0f)
                },
            };
            // no sections: plain jungle road all the way round (no bridge, gap, cave or elevated deck)
            d.boostPads.Add(new PadDef { s = 330, lat = 0.25f, len = 9, widthFrac = 0.34f });    // up the climb
            d.boostPads.Add(new PadDef { s = 545, lat = 0, len = 9, widthFrac = 0.36f });        // out of the hilltop hairpin
            d.boostPads.Add(new PadDef { s = 740, lat = 0, len = 9, widthFrac = 0.36f });        // into the downhill jump
            d.boostPads.Add(new PadDef { s = 1045, lat = -0.2f, len = 8, widthFrac = 0.36f });   // out of the last corner onto the start straight
            d.ramps.Add(new RampDef { s = 772, lat = 0, len = 10, widthFrac = 0.55f, height = 1.8f });   // the downhill jump
            d.coins.Add(new CoinDef { s = 18, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 104, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 170, lat = 0.4f, count = 5, spacing = 5, pattern = "line" });
            d.coins.Add(new CoinDef { s = 345, lat = -0.5f, count = 6, spacing = 5, pattern = "line" });
            d.coins.Add(new CoinDef { s = 405, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.2f });
            d.coins.Add(new CoinDef { s = 535, lat = 0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 670, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 786, lat = 0, count = 7, spacing = 5, pattern = "arc", height = 3.0f });
            d.coins.Add(new CoinDef { s = 830, lat = -0.4f, count = 4, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 940, lat = 0, count = 6, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 1048, lat = 0.3f, count = 5, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 200, 385, 575, 850 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            d.terrain.island = new IslandDef { n = 140, s = 140, e = 140, w = 140, radius = 80, wobble = 6 };
            // theme-specific terrain feature (web coordinates, read by JungleTheme): a hollow pond in the big infield, well clear of the road
            d.terrain.extra["lake"] = new PoolDef { x = -10, z = 88, r = 20 };
            // set pieces built by JungleTheme.Decorate (web coordinates); every block is optional there
            var j = new JungleDef();
            j.gates.Add(new GateDef { s = 45, kind = "sun" }); j.gates.Add(new GateDef { s = 345, kind = "monkey" }); j.gates.Add(new GateDef { s = 575, kind = "serpent" });
            j.pyramid = new PyramidDef { x = -85, z = 88, size = 28, tiers = 4 };
            j.statues.Add(new StatueDef { x = 70, z = 70, yaw = System.MathF.PI, scale = 1.4f });      // faces north, towards the return leg
            j.torches.Add(new TorchRun { s0 = 500, s1 = 610, every = 24 }); j.torches.Add(new TorchRun { s0 = 850, s1 = 960, every = 22 });
            j.shafts = 12;
            d.extra["jungle"] = j;
            d.scenery.density = 1; d.scenery.seed = 33;
            d.scenery.clearZones.Add(new ClearZone(-85, 88, 32)); d.scenery.clearZones.Add(new ClearZone(70, 70, 16)); d.scenery.clearZones.Add(new ClearZone(-10, 88, 24));
            return d;
        }
    }
}
