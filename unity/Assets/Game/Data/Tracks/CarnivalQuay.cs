// Carnival Quay - the grand finale of the last cup: a night-time harbour-front carnival lap (length 1081.1 m). The start / finish sits on the fast
// lantern-lit promenade (s=0, a 247 m straight ahead, 96 m of straight behind it); at its east end the road leaves the quay on to the plank pier and sweeps round one
// big banked 180-degree turn over the harbour (s=247-442, radius 62 m, apex at s=345), then runs a long straight pier home along the water (s=442-669, the jump
// ramp at s=535). Back on land the fairground chicane (s=669-805: right, hard left, right) leads to the west turn, a short climb north (s=876-916) and the
// north-west corner that feeds the promenade again. The road never crosses itself: no bridge, no gap. Elevated plank deck: s=158-684.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (the sea / harbour lies to the south and inside the east end of the lap, the funfair
// to the north). The lap runs clockwise on the web map (right turns) with a single left-hander in the chicane. The control points are a filleted
// polygon path (corner radii 62 / 44 / 40 / 28 m, chicane 28 m) generated offline, sampled every 22.5-30 degrees on the arcs and pasted verbatim.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class CarnivalQuay
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "carnival_quay", name = "Carnival Quay", theme = "night", laps = 3, shoulder = 3.2f,
                points = new[]
                {
                    P(-110f, 4.5f, -112f, 18f, 0f), P(-91.33f, 4.44f, -112f, 17.94f, 0f), P(-34f, 3.73f, -112f, 17.23f, 0f), P(23.33f, 3.05f, -112f, 16.55f, 0f),
                    P(80.67f, 3f, -112f, 16.5f, 0f), P(138f, 3f, -112f, 16.5f, 0f), P(161.73f, 3f, -107.28f, 16.5f, 2.67f), P(181.84f, 3f, -93.84f, 16.5f, 4.94f),
                    P(195.28f, 3f, -73.73f, 17f, 6.47f), P(200f, 3f, -50f, 17.5f, 7f), P(195.28f, 3f, -26.27f, 17.35f, 6.47f), P(181.84f, 3f, -6.16f, 17f, 4.94f),
                    P(161.73f, 3f, 7.28f, 16.65f, 2.67f), P(138f, 3f, 12f, 16.5f, 0f), P(81.4f, 3f, 12f, 16.43f, 0f), P(24.8f, 3f, 12f, 16.25f, 0f),
                    P(-31.8f, 3f, 12f, 16.07f, 0f), P(-88.4f, 3f, 12f, 16f, 0f), P(-99.12f, 3.03f, 9.87f, 15.97f, 2.5f), P(-108.2f, 3.09f, 3.8f, 15.88f, 0f),
                    P(-125.2f, 3.31f, -13.2f, 15.62f, 0f), P(-134.28f, 3.38f, -19.27f, 15.53f, -2.49f), P(-145f, 3.4f, -21.4f, 15.5f, -3.5f), P(-155.72f, 3.43f, -19.27f, 15.5f, -2.49f),
                    P(-164.8f, 3.52f, -13.2f, 15.5f, 0f), P(-181.8f, 3.78f, 3.8f, 15.5f, 0f), P(-190.88f, 3.87f, 9.87f, 15.5f, 2.5f), P(-201.6f, 3.9f, 12f, 15.5f, 0f),
                    P(-210f, 3.94f, 12f, 16f, 0f), P(-230f, 4.24f, 6.64f, 16.13f, 3.47f), P(-244.64f, 4.37f, -8f, 16.37f, 3.47f), P(-250f, 4.6f, -28f, 16.5f, 0f),
                    P(-250f, 4.8f, -68f, 17f, 0f), P(-244.11f, 4.95f, -90f, 17.37f, 3.46f), P(-228f, 4.99f, -106.11f, 17.62f, 3.46f), P(-206f, 4.92f, -112f, 18f, 0f),
                    P(-177f, 4.76f, -112f, 18f, 0f), P(-148.67f, 4.6f, -112f, 18f, 0f)
                },
            };
            // lit midway pavement on the promenade and the fairground side, plank pier (elevated, over the harbour water) from the east end of the promenade round the pier head and along the pier
            d.sections.Add(new SectionDef { from = 0, to = 158, style = "midway" });
            d.sections.Add(new SectionDef { from = 158, to = 684, style = "plank", elevated = true, shoulder = 1.6f });
            d.sections.Add(new SectionDef { from = 684, to = 1082, style = "midway" });
            d.boostPads.Add(new PadDef { s = 100, lat = -0.4f, len = 9, widthFrac = 0.3f });
            d.boostPads.Add(new PadDef { s = 205, lat = 0.25f, len = 9, widthFrac = 0.36f });
            d.boostPads.Add(new PadDef { s = 480, lat = 0f, len = 9, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 1030, lat = 0.3f, len = 9, widthFrac = 0.36f });
            d.ramps.Add(new RampDef { s = 535, lat = 0.1f, len = 10, widthFrac = 0.5f, height = 2.2f });      // the jump on the long pier run
            d.coins.Add(new CoinDef { s = 25, lat = -0.55f, count = 7, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 150, lat = 0.4f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 295, lat = 0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 497, lat = -0.35f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 525, lat = 0.1f, count = 7, spacing = 4.2f, pattern = "arc", height = 3f });
            d.coins.Add(new CoinDef { s = 628, lat = -0.3f, count = 6, spacing = 4f, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 762, lat = 0f, count = 5, spacing = 4f, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 905, lat = 0.3f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1000, lat = -0.3f, count = 7, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 60, 460, 605, 895 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            // the harbour: four bays carve the water round the pier head, the pier and the east end of the promenade; the quay, fairground and chicane lie on the island
            // (the water inside the pier-head turn is a boat basin; the northern funfair stands on the land beyond the promenade)
            d.terrain.bays.Add(new BayDef(138f, -50f, 100f));
            d.terrain.bays.Add(new BayDef(70f, 18f, 50f));
            d.terrain.bays.Add(new BayDef(5f, 18f, 50f));
            d.terrain.bays.Add(new BayDef(-45f, 18f, 48f));
            d.terrain.island = new IslandDef { n = 130, s = 22, e = 70, w = 80, radius = 55, wobble = 3 };
            // set pieces built by NightTheme.Decorate (web coordinates); the ferris wheel and carousel stand on the quay between the promenade and the harbour, the roller coaster and lighthouse on the northern land
            var n = new NightDef { coastZ = 34, moonX = 40 };
            n.wheel = new WheelDef { x = -100, z = -66, r = 22, yaw = 0.2f };
            n.carousel = new CarouselDef { x = -20, z = -64 };
            n.coaster = new CoasterDef { x = -235, z = -170, len = 150, h = 26, yaw = 0 };
            n.arches.Add(new ArchDef { s = 12, sign = 0 }); n.arches.Add(new ArchDef { s = 188, sign = 2 }); n.arches.Add(new ArchDef { s = 478, sign = 4 }); n.arches.Add(new ArchDef { s = 650, sign = 3 }); n.arches.Add(new ArchDef { s = 895, sign = 6 });
            n.signs.Add(new SignDef { s = 30, lat = -17f, i = 5, w = 9 }); n.signs.Add(new SignDef { s = 140, lat = 16f, i = 6, w = 8 }); n.signs.Add(new SignDef { s = 455, lat = -14.5f, i = 1, w = 8 }); n.signs.Add(new SignDef { s = 575, lat = 14.5f, i = 7, w = 8 }); n.signs.Add(new SignDef { s = 905, lat = -16f, i = 2, w = 8 }); n.signs.Add(new SignDef { s = 1030, lat = 17.5f, i = 3, w = 9 }); n.signs.Add(new SignDef { s = 1062, lat = -17.5f, i = 1, w = 9 });
            n.strings.AddRange(new float[] { 60, 125, 235, 400, 440, 520, 580, 705, 770, 840, 960, 1045 });
            n.boats.Add(new BoatDef { x = 138f, z = -48f, yaw = 0.1f }); n.boats.Add(new BoatDef { x = 72f, z = 52f, yaw = -0.12f }); n.boats.Add(new BoatDef { x = -5f, z = 50f, yaw = 0.08f }); n.boats.Add(new BoatDef { x = -48f, z = 48f, yaw = -0.2f });
            n.lighthouse = new LighthouseDef { x = 215, z = -190 };
            foreach (var f in new float[][] { new[] { -150f, 125f, -250f }, new[] { -30f, 150f, -260f }, new[] { 90f, 120f, -255f }, new[] { 215f, 105f, -215f }, new[] { 300f, 115f, -100f }, new[] { 250f, 120f, 90f }, new[] { 120f, 135f, 150f }, new[] { -20f, 125f, 130f }, new[] { -150f, 110f, 110f }, new[] { -280f, 115f, -20f } }) n.fireworks.Add(f);
            d.extra["night"] = n;
            d.scenery.density = 1; d.scenery.seed = 61;
            d.scenery.clearZones.Add(new ClearZone(-100, -66, 26)); d.scenery.clearZones.Add(new ClearZone(-20, -64, 12)); d.scenery.clearZones.Add(new ClearZone(215, -190, 10)); d.scenery.clearZones.Add(new ClearZone(-235, -170, 10)); d.scenery.clearZones.Add(new ClearZone(-197, -170, 10)); d.scenery.clearZones.Add(new ClearZone(-159, -170, 10)); d.scenery.clearZones.Add(new ClearZone(-121, -170, 10)); d.scenery.clearZones.Add(new ClearZone(-83, -170, 10));
            return d;
        }
    }
}
