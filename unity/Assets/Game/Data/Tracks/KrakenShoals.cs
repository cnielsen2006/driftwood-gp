// Kraken Shoals - a lap across a chain of reef islets (reef theme): two shallow-water sandbars, a twisty rock garden down the east islet, a fast run along the open sea with a jump.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (the open sea is south), y up; the Track engine mirrors x into Unity space.
// The lap runs CLOCKWISE on the web map (mostly right turns, so positive banks): a long north shore, the east islet's zigzag, the south shore, then a diagonal back across the strait to the west islet.
// Lap ~1150 m. Landmarks (s): 0 start/finish (heading east along the north shore, ~80 m of straight behind it, ~185 m ahead) | 118-214 first sandbar (shallow water across the inlet) |
// 227-265 tight right hook round the north-east rocks | 286-412 chicane through the rocks (left, right, right, left) | 446-485 right-hand hairpin onto the south shore | 500 boost |
// 525 jump on the open-sea straight (492-574) | 626-704 second sandbar (shallow water, right-hander into the strait) | 724-803 fast left sweeper (R ~44 m) | 853-974 right sweepers round the west islet |
// 1005-1062 last right-hander (R ~37 m) | 1070-1150 straight to the line.
// The reef theme was written for Wrecker's Reef: this track only needs features.sheets (no ship / cave / bridge), the theme skips the absent ones.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class KrakenShoals
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "kraken_shoals", name = "Kraken Shoals", theme = "reef", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-93, 1.8f, -117, 18, 0),     // start / finish straight (heading east, north shore of the west islet); the grid sits on the straight behind it
                    P(-15, 1.5f, -115, 18, 0),
                    P(40, 0.4f, -108, 17, 2),      // the road steps down into the water: first sandbar
                    P(99, 0.15f, -100, 16, -3),    // sandbar 1 (shallow sheet), wide gentle bends
                    P(119, 0.2f, -102, 16, 4),
                    P(150, 0.7f, -96, 16, 9),      // out of the water and into the tight right hook round the north-east rocks (radius ~24 m)
                    P(167, 1.1f, -71, 15, 5),
                    P(171, 1.3f, -56, 15, -7),     // east islet: rock garden, a chicane heading south (left, right, right, left)
                    P(183, 1.7f, -37, 15, -1),
                    P(205, 2.1f, -9, 15, 9),       // right (radius ~23 m)
                    P(201, 2.5f, 23, 15, 6),
                    P(192, 2.5f, 40, 15, -7),      // left (radius ~30 m)
                    P(188, 2.3f, 68, 15, 1),
                    P(179, 1.9f, 99, 15, 9),    // right-hand hairpin (radius ~25 m) onto the south shore
                    P(149, 1.4f, 114, 16, 3),
                    P(56, 1.1f, 120, 17, 0),       // south shore straight along the open sea (jump), then the road turns up the strait
                    P(7, 0.2f, 93, 17, 6),         // second sandbar: right-hander across the strait (shallow sheet)
                    P(-13, 0.2f, 49, 17, 2),
                    P(-38, 0.7f, 12, 16, -6),      // fast left sweeper (radius ~44 m) up to the west islet
                    P(-79, 1.0f, -2, 16, -7),
                    P(-116, 1.1f, 6, 16, -2),
                    P(-155, 1.3f, 25, 16, 5),      // south shore of the west islet: a long right-hand sweep (radius ~37-50 m) round its west end
                    P(-186, 1.6f, 21, 16, 6),
                    P(-211, 1.8f, -5, 16, 4),
                    P(-220, 2.0f, -30, 16, 3),
                    P(-218, 2.0f, -58, 16, 0),     // west shore, heading north
                    P(-213, 1.9f, -87, 17, 5),     // last right-hander (radius ~37 m) back onto the start straight
                    P(-193, 1.8f, -108, 18, 3),
                },
            };
            d.sections.Add(new SectionDef { from = 118, to = 214, style = "shallow", surface = "shallow", shoulder = 3.5f });     // sandbar 1
            d.sections.Add(new SectionDef { from = 626, to = 704, style = "shallow", surface = "shallow", shoulder = 3.5f });     // sandbar 2
            d.boostPads.Add(new PadDef { s = 60, lat = 0, len = 9, widthFrac = 0.38f });           // start straight
            d.boostPads.Add(new PadDef { s = 372, lat = 0.35f, len = 9, widthFrac = 0.3f });       // inside line of the second rock-garden corner
            d.boostPads.Add(new PadDef { s = 500, lat = 0, len = 9, widthFrac = 0.38f });          // out of the hairpin, into the jump
            d.boostPads.Add(new PadDef { s = 806, lat = 0, len = 9, widthFrac = 0.38f });          // out of the fast sweeper
            d.ramps.Add(new RampDef { s = 525, lat = 0, len = 10, widthFrac = 0.55f, height = 2.0f });   // jump on the open-sea straight
            d.coins.Add(new CoinDef { s = 18, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 140, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.45f });      // across the first sandbar
            d.coins.Add(new CoinDef { s = 240, lat = 0.5f, count = 6, spacing = 4, pattern = "line" });                  // inside line of the north-east hook
            d.coins.Add(new CoinDef { s = 300, lat = -0.3f, count = 6, spacing = 4.5f, pattern = "zigzag", amp = 0.3f });
            d.coins.Add(new CoinDef { s = 392, lat = 0, count = 6, spacing = 4.5f, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 506, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });     // over the jump
            d.coins.Add(new CoinDef { s = 640, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.45f });      // across the second sandbar
            d.coins.Add(new CoinDef { s = 775, lat = -0.5f, count = 7, spacing = 4.5f, pattern = "line" });              // inside line of the left sweeper
            d.coins.Add(new CoinDef { s = 910, lat = -0.5f, count = 7, spacing = 4.5f, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 330, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 610, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 840, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 1095, count = 4, spread = 0.7f });
            // cannons on the beaches: all three sit well inland of the water, in the open (no blind corner), far from the jump landing (~540-580)
            d.hazards.Add(new HazardDef { type = "cannon_shot", s = 740, lat = 0.4f }.N("side", 1f).N("period", 7f).N("phase", 0f));       // east of the sweeper's outside line
            d.hazards.Add(new HazardDef { type = "cannon_shot", s = 870, lat = -0.4f }.N("side", -1f).N("period", 7f).N("phase", 3.5f));   // outside of the right sweeper, cannon on the sea coast
            d.hazards.Add(new HazardDef { type = "cannon_shot", s = 1000, lat = 0.4f }.N("side", 1f).N("period", 8f).N("phase", 1.5f));    // west shore straight
            // island = road bounds + these margins; the bays make the water: two inlets either side of sandbar 1 (north sea / inner lagoon), a pond in the west islet,
            // an inlet north-east of sandbar 2 and the open sea south-west of it
            d.terrain.island = new IslandDef { n = 60, s = 50, e = 70, w = 60, radius = 110, wobble = 8 };
            d.terrain.bays.Add(new BayDef(80, -165, 54));      // north sea, touching sandbar 1
            d.terrain.bays.Add(new BayDef(85, -15, 70));       // inner lagoon between the north shore and the diagonal
            d.terrain.bays.Add(new BayDef(35, 55, 48));        // the lagoon's arm reaching sandbar 2
            d.terrain.bays.Add(new BayDef(-10, 175, 62));      // open sea south-west of sandbar 2
            d.terrain.bays.Add(new BayDef(-135, -55, 42));     // pond inside the west islet
            d.terrain.dunes = 0.6f;
            var hills = new List<HillDef>();
            hills.Add(new HillDef { cx = 125f, cz = 62f, r = 34f, h = 13f });     // hill between the east islet and the lagoon
            hills.Add(new HillDef { cx = 85f, cz = -15f, r = 16f, h = 7f });      // rock islet in the lagoon
            hills.Add(new HillDef { cx = -130f, cz = -50f, r = 18f, h = 7f });    // rock islet in the pond
            d.terrain.extra["hills"] = hills;
            d.scenery.density = 1;
            d.scenery.seed = 47;
            d.scenery.placements.Add(new PlacementDef { kind = "flag", s = 12, lat = 3.5f, scale = 0.7f });
            d.scenery.placements.Add(new PlacementDef { kind = "flag", s = 12, lat = -3.5f, scale = 0.7f });
            d.scenery.placements.Add(new PlacementDef { kind = "anchor", s = 470, lat = 14, scale = 1.3f, rot = 0.6f });
            d.extra["features"] = new ReefFeatures
            {
                sheets = new[] { new SpanDef { from = 118f, to = 214f }, new SpanDef { from = 626f, to = 704f } },
            };
            return d;
        }
    }
}
