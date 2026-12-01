// Dune Dash - a faster, twistier beach lap: a chicane through the dunes, one long banked sweeper, a boardwalk pier across an inlet, two jumps.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (sea is south), y up; the Track engine mirrors x into Unity space.
// The lap runs CLOCKWISE on the web map (mostly right turns, so positive banks), a kidney outline: the south side bows inland around the inlet.
// Lap ~1045 m. Landmarks (s): 0 start/finish (heading east, north shore) | 90-250 dune chicane (right, then left) | 262 jump | 300-450 long banked
// sweeper (right, up to 15 deg) | 544-692 pier over the inlet (flat, y 1.5) | 740-860 west shore straight | 862 jump | 900-1045 climb back round to the start.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class DuneDash
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "dune_dash", name = "Dune Dash", theme = "beach", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-100, 3.0f, -100, 18, 0),    // start / finish straight (heading east, north shore); the grid sits on the straight behind it
                    P(-52, 3.0f, -100, 18, 0),
                    P(-8, 3.3f, -96, 17, 2),
                    P(24, 3.8f, -76, 16, 10),      // dune chicane: right-hander (radius ~25 m) ...
                    P(36, 4.3f, -42, 16, 6),
                    P(62, 4.8f, -14, 16, -10),     // ... then back left
                    P(100, 5.2f, -6, 16, -3),
                    P(140, 5.5f, -8, 16, 0),       // straight with the first jump
                    P(178, 6.0f, 6, 16, 10),       // the long sweeping banked curve around the east dunes (radius ~40-70 m)
                    P(201, 5.8f, 50, 16, 15),
                    P(190, 5.0f, 95, 16, 15),
                    P(148, 3.3f, 114, 16, 8),
                    P(95, 2.1f, 100, 16, 0),       // down to the shore
                    P(50, 1.5f, 88, 16, 0),        // pier over the inlet (see sections); the road bows inland (north) across it
                    P(5, 1.5f, 84, 16, 0),
                    P(-40, 1.5f, 90, 16, 0),
                    P(-85, 2.0f, 104, 16, 0),
                    P(-130, 2.6f, 108, 16, 0),
                    P(-165, 3.2f, 80, 16, 0),      // west shore, heading north
                    P(-185, 3.6f, 38, 16, 0),      // straight with the second jump
                    P(-188, 3.6f, -10, 16, 0),
                    P(-180, 3.4f, -62, 16, 0),
                    P(-146, 3.2f, -96, 17, 0),     // sweeping round to the start straight
                },
            };
            d.sections.Add(new SectionDef { from = 544, to = 692, style = "pier", shoulder = 1.4f });
            d.boostPads.Add(new PadDef { s = 232, lat = 0, len = 9, widthFrac = 0.38f });          // out of the chicane
            d.boostPads.Add(new PadDef { s = 352, lat = 0.35f, len = 9, widthFrac = 0.3f });       // inside line of the sweeper
            d.boostPads.Add(new PadDef { s = 700, lat = 0, len = 9, widthFrac = 0.38f });          // off the pier
            d.boostPads.Add(new PadDef { s = 835, lat = 0, len = 9, widthFrac = 0.38f });          // into the second jump
            d.ramps.Add(new RampDef { s = 262, lat = 0, len = 10, widthFrac = 0.55f, height = 2.0f });   // first jump
            d.ramps.Add(new RampDef { s = 862, lat = 0, len = 10, widthFrac = 0.55f, height = 2.0f });   // second jump
            d.coins.Add(new CoinDef { s = 70, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 160, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 246, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });
            d.coins.Add(new CoinDef { s = 372, lat = 0.5f, count = 7, spacing = 4.5f, pattern = "line" });      // inside line of the sweeper
            d.coins.Add(new CoinDef { s = 585, lat = 0, count = 8, spacing = 5, pattern = "line" });           // along the pier
            d.coins.Add(new CoinDef { s = 740, lat = 0.5f, count = 6, spacing = 4, pattern = "zigzag", amp = 0.3f });
            d.coins.Add(new CoinDef { s = 846, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });
            d.coins.Add(new CoinDef { s = 950, lat = 0.5f, count = 7, spacing = 4.5f, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 100, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 330, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 722, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 940, count = 4, spread = 0.7f });
            // island = road bounds + these margins; the two overlapping bays make an inlet that opens to the sea in the south (the pier crosses its head)
            d.terrain.island = new IslandDef { n = 230, s = 40, e = 230, w = 230, radius = 100, wobble = 12 };
            d.terrain.bays.Add(new BayDef(5, 98, 56));
            d.terrain.bays.Add(new BayDef(5, 150, 48));
            d.terrain.dunes = 1.3f;
            d.scenery.density = 1;
            d.scenery.seed = 23;
            d.scenery.placements.Add(new PlacementDef { kind = "lighthouse", hasAt = true, atX = 275, atZ = 70, scale = 1.6f });
            return d;
        }
    }
}
