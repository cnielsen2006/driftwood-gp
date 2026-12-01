// Sunset Strand - the hardest beach lap, for the final cup: a boot-shaped circuit with a long shoreline straight, two pier crossings, a dune-ridge climb with a crest jump,
// a tight hairpin round a lighthouse headland and a run of esses.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (sea is south), y up; the Track engine mirrors x into Unity space.
// The lap runs CLOCKWISE on the web map (north up): west along the south shore, north up the west coast (the "shaft" of the boot), back south, then east along the foot and round its toe.
// Lap ~1226 m. Landmarks (s): 0 start/finish (heading west on the shoreline straight; ~85 m of straight behind it for the grid, ~145 m ahead) | 177-242 heel sweeper (right, R~40) |
// 268-360 pier over the west cove (flat, y 1.6) | 360-440 climb over the dune ridge (y 1.6 -> 4.3), 424 jump just before the crest | 497-582 hairpin round the lighthouse headland (right, R~22) |
// 587-809 esses (left, right, left, right) into a left-hander | 822 jump | 866-962 pier over the inlet (flat) | 984-1137 two right-hand sweepers round the toe, back onto the straight.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class SunsetStrand
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "sunset_strand", name = "Sunset Strand", theme = "beach", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(55, 1.6f, 100, 18, 0),       // start / finish straight (heading west, sea on the left); the grid sits on the straight behind it
                    P(-45, 1.6f, 100, 17, 0),
                    P(-110, 1.6f, 100, 17, 0),
                    P(-138, 1.6f, 93, 16, 9),      // heel: right-hand sweeper (radius ~40 m) up onto the west coast
                    P(-158, 1.6f, 72, 16, 8),
                    P(-165, 1.6f, 45, 16, 3),
                    P(-166, 1.6f, 10, 16, 0),      // pier over the west cove (see sections), dead straight
                    P(-166, 1.6f, -30, 16, 0),
                    P(-166, 1.7f, -70, 16, 0),
                    P(-160, 4.3f, -141, 16, 0),    // climb over the dune ridge; the jump sits just before the crest
                    P(-157, 4.1f, -162, 16, 0),
                    P(-149, 3.4f, -212, 16, 13),   // hairpin round the headland (radius ~22 m, lighthouse in the middle) ...
                    P(-138, 3.3f, -223, 16, 13),
                    P(-124, 3.3f, -227, 16, 13),
                    P(-110, 3.3f, -223, 16, 13),
                    P(-99, 3.3f, -212, 16, 13),    // ... and back south
                    P(-94, 3.2f, -190, 16, -7),    // esses: left ...
                    P(-80, 2.9f, -160, 16, 10),    // ... right ...
                    P(-80, 2.7f, -144, 16, 10),
                    P(-94, 2.4f, -114, 16, -11),   // ... left ...
                    P(-94, 2.2f, -98, 16, -10),
                    P(-80, 1.9f, -68, 16, 7),      // ... right
                    P(-79, 1.8f, -60, 16, 0),
                    P(-73, 1.7f, -39, 16, -10),    // left-hander onto the foot of the boot
                    P(-58, 1.7f, -24, 16, -10),
                    P(-37, 1.6f, -18, 16, -4),
                    P(3, 1.6f, -18, 16, 0),        // straight with the second jump
                    P(63, 1.6f, -18, 16, 0),       // pier over the inlet (see sections)
                    P(161, 1.6f, -12, 16, 11),     // round the toe: two right-handers (radius ~27 m, then ~36 m) ...
                    P(176, 1.6f, 3, 16, 9),
                    P(182, 1.6f, 24, 16, 4),
                    P(182, 1.6f, 58, 17, 4),
                    P(176, 1.6f, 79, 17, 10),
                    P(161, 1.6f, 94, 17, 10),
                    P(140, 1.6f, 100, 17, 3),      // ... and out onto the shoreline straight
                },
            };
            d.sections.Add(new SectionDef { from = 268, to = 360, style = "pier", shoulder = 1.4f });    // west cove
            d.sections.Add(new SectionDef { from = 866, to = 962, style = "pier", shoulder = 1.4f });    // inlet
            d.boostPads.Add(new PadDef { s = 70, lat = 0, len = 9, widthFrac = 0.38f });           // down the shoreline straight
            d.boostPads.Add(new PadDef { s = 396, lat = 0, len = 9, widthFrac = 0.38f });          // up the ridge, into the jump
            d.boostPads.Add(new PadDef { s = 594, lat = 0.3f, len = 9, widthFrac = 0.3f });        // out of the hairpin
            d.boostPads.Add(new PadDef { s = 802, lat = 0, len = 9, widthFrac = 0.38f });          // out of the left-hander, into the second jump
            d.boostPads.Add(new PadDef { s = 1046, lat = 0.3f, len = 9, widthFrac = 0.3f });       // between the two toe corners
            d.ramps.Add(new RampDef { s = 424, lat = 0, len = 10, widthFrac = 0.55f, height = 2.0f });   // crest jump
            d.ramps.Add(new RampDef { s = 822, lat = 0, len = 10, widthFrac = 0.55f, height = 2.0f });   // jump before the inlet pier
            d.coins.Add(new CoinDef { s = 28, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 135, lat = 0, count = 7, spacing = 5, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 300, lat = 0, count = 8, spacing = 5, pattern = "line" });           // along the west pier
            d.coins.Add(new CoinDef { s = 432, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });
            d.coins.Add(new CoinDef { s = 538, lat = 0.55f, count = 6, spacing = 4, pattern = "line" });      // inside line of the hairpin
            d.coins.Add(new CoinDef { s = 640, lat = 0, count = 9, spacing = 5, pattern = "zigzag", amp = 0.4f });   // through the esses
            d.coins.Add(new CoinDef { s = 895, lat = 0, count = 8, spacing = 5, pattern = "line" });           // along the inlet pier
            d.coins.Add(new CoinDef { s = 1062, lat = -0.4f, count = 5, spacing = 4, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1100, lat = 0.5f, count = 6, spacing = 4, pattern = "line" });      // inside line of the last corner
            d.itemBoxes.Add(new ItemRowDef { s = 100, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 385, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 700, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 1010, count = 4, spread = 0.7f });
            // island = road bounds + these margins (thin all round, so the sea hugs the road); the west cove opens to the west sea, and the inlet
            // (three overlapping bays: the pier crosses the first, the big one swallows the whole north-east corner) opens to the north and east,
            // which leaves the island an L / boot shape with the lighthouse on the headland inside the hairpin
            d.terrain.island = new IslandDef { n = 40, s = 45, e = 45, w = 50, radius = 100, wobble = 12 };
            d.terrain.bays.Add(new BayDef(-195, -18, 46));
            d.terrain.bays.Add(new BayDef(80, -48, 48));
            d.terrain.bays.Add(new BayDef(108, -105, 50));
            d.terrain.bays.Add(new BayDef(150, -200, 100));
            d.terrain.dunes = 1.4f;
            d.scenery.density = 1;
            d.scenery.seed = 37;
            d.scenery.placements.Add(new PlacementDef { kind = "lighthouse", hasAt = true, atX = -124, atZ = -198, scale = 1.3f });
            return d;
        }
    }
}
