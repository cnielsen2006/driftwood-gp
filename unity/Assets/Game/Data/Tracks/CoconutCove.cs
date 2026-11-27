// Coconut Cove - easy, flowing loop along a palm-lined shore, with a boardwalk pier across the bay.
// Port of src/data/tracks/coconut_cove.js. NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (sea is south), y up;
// the Track engine mirrors x into Unity space. The lap runs counter-clockwise on the web map (mostly left turns).
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class CoconutCove
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "coconut_cove", name = "Coconut Cove", theme = "beach", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-105, 1.4f, 110, 18, 0),    // start / finish straight (heading east, sea on the right)
                    P(-44, 1.4f, 110, 18, 0),
                    P(22, 1.8f, 112, 16, 0),
                    P(88, 1.8f, 114, 16, 0),      // pier across the bay (see sections)
                    P(141, 2.2f, 108, 16, -3),
                    P(185, 2.8f, 97, 15, -8),     // tight U-turn on the east side (radius ~22 m)
                    P(205, 3.4f, 88, 15, -14),
                    P(211, 4.0f, 70, 15, -16),
                    P(202, 4.6f, 53, 15, -14),
                    P(183, 5.2f, 44, 15, -8),
                    P(145, 5.8f, 42, 15, 0),      // straight with the jump
                    P(106, 6.4f, 26, 15, 6),
                    P(64, 6.8f, -7, 14, 8),
                    P(26, 6.2f, -46, 14, 0),
                    P(-20, 5.2f, -88, 14, -4),
                    P(-73, 4.2f, -114, 14, -8),   // sweeping down the west side
                    P(-130, 3.2f, -101, 14, -10),
                    P(-165, 2.6f, -64, 14, -10),
                    P(-176, 2.1f, -18, 15, -8),
                    P(-161, 1.7f, 26, 15, 6),
                    P(-163, 1.5f, 68, 16, -6),
                    P(-134, 1.4f, 101, 17, -5),
                },
            };
            d.sections.Add(new SectionDef { from = 110, to = 220, style = "pier", shoulder = 1.4f });
            d.boostPads.Add(new PadDef { s = 53, lat = 0, len = 9, widthFrac = 0.38f });
            d.boostPads.Add(new PadDef { s = 376, lat = 0, len = 9, widthFrac = 0.38f });          // out of the hairpin
            d.boostPads.Add(new PadDef { s = 594, lat = 0.3f, len = 9, widthFrac = 0.3f });
            d.boostPads.Add(new PadDef { s = 809, lat = -0.3f, len = 9, widthFrac = 0.3f });
            d.ramps.Add(new RampDef { s = 449, lat = 0, len = 10, widthFrac = 0.55f, height = 2.0f });   // the jump
            d.coins.Add(new CoinDef { s = 77, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 141, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 310, lat = -0.55f, count = 6, spacing = 4, pattern = "line" });      // inside line of the hairpin
            d.coins.Add(new CoinDef { s = 431, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });
            d.coins.Add(new CoinDef { s = 616, lat = -0.55f, count = 7, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 704, lat = 0.5f, count = 6, spacing = 4, pattern = "zigzag", amp = 0.3f });
            d.coins.Add(new CoinDef { s = 869, lat = 0, count = 8, spacing = 5, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 165, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 398, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 649, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 902, count = 4, spread = 0.7f });
            d.terrain.island = new IslandDef { n = 230, s = 52, e = 230, w = 230, radius = 100, wobble = 12 };
            d.terrain.bays.Add(new BayDef(55, 141, 52));
            d.terrain.dunes = 1.0f;
            d.scenery.density = 1;
            d.scenery.seed = 11;
            d.scenery.placements.Add(new PlacementDef { kind = "lighthouse", hasAt = true, atX = -231, atZ = -165, scale = 1.6f });
            return d;
        }
    }
}
