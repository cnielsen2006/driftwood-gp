// Temple Tangle - the hardest jungle track: a twisty technical lap winding between temple ruins (length 1222.3 m). The road never crosses itself (no bridge,
// no layered terrain, no gap). From the start line (s=0) a long straight under the sun gate (s=70) leads to a fast left-hand run beside the infield lake
// (s=205-370), then four linked esses (s=373-588, R34, torch-lit) climb to the temple hill, where the road turns into a notch and hairpins around the
// step pyramid (s=645-774, two R26 right-handers, serpent gate at s=615). A wide NW U-turn (s=853-943) is followed by a boost into the jump through the
// monkey gate (ramp s=990, gate s=1018) and the last left-hander (s=1060-1146) onto the start straight.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs); the Track engine mirrors x into Unity space. The control points are a fillet-rounded corner list
// (esses R34, pyramid hairpin R26, NW U-turn R28, last corner R55, sweepers R70-85), dense points, 2 decimals, pasted verbatim so no fillet code is needed here.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class TempleTangle
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "temple_tangle", name = "Temple Tangle", theme = "jungle", laps = 3, shoulder = 4f,
                points = new[]
                {
                    P(-70f, 2.43f, 105f, 16f, 0f), P(-43.59f, 2.66f, 105f, 16f, 0f), P(-17.19f, 2.9f, 105f, 16f, 0f),
                    P(9.22f, 3.13f, 105f, 16f, 0f), P(35.62f, 3.36f, 105f, 16f, 0f), P(62.03f, 3.57f, 105f, 16f, 0f),
                    P(73.52f, 3.66f, 103.79f, 16f, -3.15f), P(84.51f, 3.75f, 100.19f, 16f, -3.15f), P(94.5f, 3.83f, 94.39f, 16f, 0f),
                    P(109.99f, 3.95f, 83.06f, 16f, 0f), P(125.47f, 4.08f, 71.73f, 16f, 0f), P(140.59f, 4.21f, 57.53f, 16f, -1.66f),
                    P(151.82f, 4.34f, 40.09f, 16f, -2.35f), P(158.49f, 4.48f, 20.44f, 16f, -1.66f), P(160.21f, 4.63f, -0.23f, 16f, 0f),
                    P(159.59f, 4.75f, -15.76f, 16f, 0f), P(158.98f, 4.89f, -31.29f, 16f, 0f), P(156.57f, 5.04f, -46.92f, 16f, -2.47f),
                    P(150.72f, 5.2f, -61.61f, 16f, -2.47f), P(141.71f, 5.38f, -74.61f, 16f, 0f), P(137.52f, 5.45f, -79.4f, 15f, 0f),
                    P(131.04f, 5.56f, -85.14f, 15f, -2.94f), P(123.32f, 5.67f, -89.05f, 15f, -5.09f), P(114.87f, 5.79f, -90.89f, 15f, -5.88f),
                    P(106.22f, 5.91f, -90.53f, 15f, -5.09f), P(97.94f, 6.03f, -88f, 15f, -2.94f), P(90.57f, 6.16f, -83.46f, 15f, 0f),
                    P(85.36f, 6.26f, -79.26f, 15f, 0f), P(78.88f, 6.38f, -75.13f, 15f, 2.94f), P(71.63f, 6.5f, -72.57f, 15f, 5.09f),
                    P(64f, 6.62f, -71.71f, 15f, 5.88f), P(56.37f, 6.74f, -72.57f, 15f, 5.09f), P(49.12f, 6.87f, -75.13f, 15f, 2.94f),
                    P(42.64f, 7f, -79.26f, 15f, 0f), P(33.79f, 7.18f, -86.4f, 15f, 0f), P(27.2f, 7.31f, -90.57f, 15f, -2.94f),
                    P(19.85f, 7.44f, -93.13f, 15f, -5.09f), P(12.1f, 7.56f, -93.95f, 15f, -5.88f), P(4.37f, 7.69f, -92.98f, 15f, -5.09f),
                    P(-2.94f, 7.81f, -90.28f, 15f, -2.94f), P(-9.44f, 7.93f, -85.99f, 15f, 0f), P(-25.83f, 8.24f, -72.22f, 15f, 0f),
                    P(-31.02f, 8.34f, -66.85f, 15f, -3.93f), P(-34.99f, 8.43f, -60.52f, 15f, -5.56f), P(-37.57f, 8.52f, -53.51f, 15f, -3.93f),
                    P(-38.65f, 8.61f, -46.12f, 15f, 0f), P(-39.43f, 8.8f, -27.06f, 15.67f, 0f), P(-40.2f, 8.94f, -8f, 16.33f, 0f),
                    P(-40.98f, 9.03f, 11.06f, 17f, 0f), P(-42.09f, 9.04f, 17.58f, 17f, 3.85f), P(-44.81f, 9.06f, 23.61f, 17f, 6.66f),
                    P(-48.95f, 9.06f, 28.76f, 17f, 7.69f), P(-54.27f, 9.06f, 32.69f, 17f, 6.66f), P(-60.4f, 9.05f, 35.16f, 17f, 3.85f),
                    P(-66.96f, 9.03f, 36f, 17f, 0f), P(-91.55f, 8.9f, 36f, 17f, 0f), P(-116.14f, 8.67f, 36f, 17f, 0f),
                    P(-122.68f, 8.59f, 35.16f, 17f, 3.85f), P(-128.8f, 8.5f, 32.71f, 17f, 6.66f), P(-134.11f, 8.41f, 28.79f, 17f, 7.69f),
                    P(-138.26f, 8.31f, 23.67f, 17f, 6.66f), P(-140.98f, 8.2f, 17.66f, 17f, 3.85f), P(-142.11f, 8.09f, 11.16f, 17f, 0f),
                    P(-143.3f, 7.58f, -15.34f, 16.67f, 0f), P(-144.49f, 7f, -41.84f, 16.33f, 0f), P(-145.67f, 6.36f, -68.35f, 16f, 0f),
                    P(-146.72f, 6.2f, -74.76f, 16f, -3.1f), P(-149.21f, 6.04f, -80.77f, 16f, -5.58f), P(-153.02f, 5.87f, -86.04f, 16f, -6.96f),
                    P(-157.95f, 5.71f, -90.28f, 16f, -6.96f), P(-163.72f, 5.54f, -93.28f, 16f, -5.58f), P(-170.02f, 5.38f, -94.86f, 16f, -3.1f),
                    P(-176.53f, 5.21f, -94.95f, 16f, 0f), P(-179.23f, 5.15f, -94.67f, 16f, 0f), P(-186f, 4.97f, -93.1f, 16f, -3.57f),
                    P(-192.18f, 4.8f, -89.91f, 16f, -6.19f), P(-197.38f, 4.63f, -85.3f, 16f, -7.14f), P(-201.29f, 4.46f, -79.55f, 16f, -6.19f),
                    P(-203.66f, 4.3f, -73.02f, 16f, -3.57f), P(-204.34f, 4.14f, -66.1f, 16f, 0f), P(-203.75f, 3.62f, -42.6f, 16f, 0f),
                    P(-203.15f, 3.16f, -19.1f, 16f, 0f), P(-202.55f, 2.77f, 4.4f, 16f, 0f), P(-201.96f, 2.45f, 27.9f, 16f, 0f),
                    P(-201.36f, 2.21f, 51.4f, 16f, 0f), P(-199.19f, 2.11f, 65.36f, 16f, -1.82f), P(-193.54f, 2.03f, 78.3f, 16f, -3.15f),
                    P(-184.77f, 1.98f, 89.38f, 16f, -3.64f), P(-173.47f, 1.96f, 97.86f, 16f, -3.15f), P(-160.39f, 1.96f, 103.19f, 16f, -1.82f),
                    P(-146.38f, 1.99f, 105f, 16f, 0f), P(-120.92f, 2.09f, 105f, 16f, 0f), P(-95.46f, 2.24f, 105f, 16f, 0f)
                },
            };
            // no sections: plain jungle road all the way round (no bridge, gap, cave or elevated deck)
            d.boostPads.Add(new PadDef { s = 176, lat = 0.25f, len = 9, widthFrac = 0.36f });    // out of the first left, into the lake run
            d.boostPads.Add(new PadDef { s = 296, lat = -0.2f, len = 9, widthFrac = 0.36f });    // out of the lake sweeper
            d.boostPads.Add(new PadDef { s = 782, lat = 0, len = 9, widthFrac = 0.36f });        // out of the pyramid hairpin, up the west leg
            d.boostPads.Add(new PadDef { s = 952, lat = 0, len = 9, widthFrac = 0.36f });        // out of the NW U-turn, into the gate jump
            d.boostPads.Add(new PadDef { s = 1160, lat = -0.2f, len = 8, widthFrac = 0.36f });   // out of the last corner onto the start straight
            d.ramps.Add(new RampDef { s = 990, lat = 0, len = 10, widthFrac = 0.55f, height = 1.8f });   // the jump through the monkey gate
            d.coins.Add(new CoinDef { s = 20, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 225, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 330, lat = 0.4f, count = 5, spacing = 5, pattern = "line" });
            d.coins.Add(new CoinDef { s = 392, lat = 0, count = 9, spacing = 5, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 598, lat = 0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 693, lat = 0, count = 6, spacing = 5, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 800, lat = -0.4f, count = 7, spacing = 5, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1006, lat = 0, count = 7, spacing = 5, pattern = "arc", height = 3.0f });
            d.coins.Add(new CoinDef { s = 1165, lat = 0.3f, count = 5, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 250, 610, 810, 1185 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            d.terrain.island = new IslandDef { n = 140, s = 140, e = 140, w = 140, radius = 80, wobble = 6 };
            // theme-specific terrain feature (web coordinates, read by JungleTheme): a lake in the big east infield, beside the fast left-hand run
            d.terrain.extra["lake"] = new PoolDef { x = 100, z = 8, r = 22 };
            // set pieces built by JungleTheme.Decorate (web coordinates); every block is optional there
            var j = new JungleDef();
            j.gates.Add(new GateDef { s = 70, kind = "sun" }); j.gates.Add(new GateDef { s = 615, kind = "serpent" }); j.gates.Add(new GateDef { s = 1018, kind = "monkey" });
            j.pyramid = new PyramidDef { x = -95, z = -12, size = 30, tiers = 4 };     // in the pocket of the hairpin; its staircase (+x face) looks at the east leg
            j.statues.Add(new StatueDef { x = 20, z = 65, yaw = 0f, scale = 1.4f });      // faces south, towards the start straight
            j.torches.Add(new TorchRun { s0 = 372, s1 = 585, every = 24 }); j.torches.Add(new TorchRun { s0 = 640, s1 = 785, every = 22 }); j.torches.Add(new TorchRun { s0 = 985, s1 = 1055, every = 23 });
            j.shafts = 12;
            d.extra["jungle"] = j;
            d.scenery.density = 1; d.scenery.seed = 47;
            d.scenery.clearZones.Add(new ClearZone(-95, -12, 32)); d.scenery.clearZones.Add(new ClearZone(20, 65, 16)); d.scenery.clearZones.Add(new ClearZone(100, 8, 30));
            return d;
        }
    }
}
