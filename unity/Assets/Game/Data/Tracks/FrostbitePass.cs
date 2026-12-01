// Frostbite Pass - a mountain-pass lap on a snowy island: a climb through two switchbacks, a wide frozen lake on the plateau, then a fast downhill run with a jump.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (north is -z), y up; the Track engine mirrors x into Unity space.
// The lap runs COUNTER-CLOCKWISE on the web map (mostly left turns, so negative banks; the one right-hander is the second switchback, +6 deg): east along the
// valley floor in the south, north up the east side, west across the plateau, south down the west side. The road never crosses or comes near itself (>= ~60 m apart).
// Lap ~1220 m. Landmarks (s): 0 start/finish (heading east, y 2; 80 m of straight behind the line for the grid, 120 m ahead) | 140-218 left sweeper onto the
// east side | 218-308 climb leg | 308-408 switchback 1 (left, radius ~25 m) | 408-454 short straight | 454-553 switchback 2 (right, radius ~25 m) | 553-648 leg
// north | 648-735 left sweeper onto the plateau (y ~12) | 740-912 FROZEN LAKE (surface "ice", glassy "shelf" slab; gentle S, then a left sweeper of radius ~45-55 m)
// | 920-1046 fast downhill straight, jump at 950 | 1046-1140 left sweeper | 1140-1220 straight back to the line.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    public static class FrostbitePass
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "frostbite_pass", name = "Frostbite Pass", theme = "ice", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-30f, 2f, 140f, 18f, 0f), P(40f, 2.1f, 140f, 18f, 0f),          // start / finish straight (heading east); the grid sits on the straight behind it
                    P(110f, 2.3f, 140f, 16f, -4f),                                      // left sweeper (radius ~45 m) up onto the east side ...
                    P(135f, 2.5f, 133.3f, 16f, -4f), P(153.3f, 2.7f, 115f, 16f, -4f), P(160f, 2.9f, 90f, 16f, -4f),
                    P(160f, 3.8f, 45f, 16f, 0f),                                        // ... and the first climbing leg (north)
                    P(160f, 4.6f, 0f, 16f, -8f), P(150.6f, 5f, -22.6f, 16f, -8f),      // switchback 1: a 180-degree left, radius ~25 m
                    P(128f, 5.5f, -32f, 16f, -8f), P(105.4f, 5.9f, -22.6f, 16f, -8f), P(96f, 6.3f, 0f, 16f, -8f),
                    P(100f, 6.9f, 45f, 16f, 6f), P(90.6f, 7.3f, 67.6f, 16f, 6f),       // switchback 2: a 180-degree right, radius ~25 m
                    P(68f, 7.8f, 77f, 16f, 6f), P(45.4f, 8.3f, 67.6f, 16f, 6f), P(36f, 8.7f, 45f, 16f, 6f),
                    P(36f, 9.9f, -5f, 16f, 0f),                                         // third leg, heading north
                    P(36f, 11f, -50f, 18f, -3f), P(28.6f, 11.4f, -77.5f, 18f, -3f),    // left sweeper (radius ~45 m) onto the plateau
                    P(8.5f, 11.7f, -97.6f, 18f, -3f), P(-19f, 12.1f, -105f, 18f, -3f),
                    P(-62f, 12.3f, -100f, 19f, 0f), P(-110f, 12.3f, -105f, 19f, 0f),   // frozen lake: a long, very gentle S (flat, y ~12.3), wider road
                    P(-140f, 12.2f, -97f, 19f, 0f), P(-162f, 12.2f, -75f, 19f, 0f),    // lake sweeper (left, radius ~45-55 m) ...
                    P(-170f, 11.1f, -45f, 19f, 0f),                                     // ... and off the ice onto the west side
                    P(-170f, 9.5f, -5f, 17f, 0f), P(-170f, 7.8f, 40f, 17f, 0f),        // fast downhill run (heading south) with the jump
                    P(-170f, 6.3f, 80f, 17f, -4f), P(-162f, 5.1f, 110f, 17f, -4f),     // left sweeper (radius ~50 m) back to the valley floor
                    P(-140f, 3.9f, 132f, 17f, -4f), P(-110f, 2.8f, 140f, 17f, -4f),
                },
            };
            // the frozen lake: slippery ice under a glassy "shelf" slab (not raised: the plateau terrain is under it); the narrow rim keeps the snowbanks close
            d.sections.Add(new SectionDef { from = 740f, to = 912f, style = "shelf", surface = "ice", shoulder = 2f });
            d.boostPads.Add(new PadDef { s = 235f, lat = 0.3f, len = 9f, widthFrac = 0.34f });         // up the first climbing leg
            d.boostPads.Add(new PadDef { s = 625f, lat = -0.2f, len = 9f, widthFrac = 0.34f });        // out of the third leg, into the plateau sweeper
            d.boostPads.Add(new PadDef { s = 775f, lat = 0.2f, len = 9f, widthFrac = 0.34f });         // across the lake
            d.boostPads.Add(new PadDef { s = 1145f, lat = 0f, len = 9f, widthFrac = 0.4f });           // out of the last sweeper, down the finishing straight
            d.ramps.Add(new RampDef { s = 950f, lat = 0f, len = 10f, widthFrac = 0.55f, height = 1.9f });   // the jump on the downhill straight
            d.coins.Add(new CoinDef { s = 30f, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 245f, lat = -0.5f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 345f, lat = -0.55f, count = 6, spacing = 4f, pattern = "line" });       // inside line of switchback 1
            d.coins.Add(new CoinDef { s = 412f, lat = 0f, count = 4, spacing = 4.5f, pattern = "line" });         // short straight between the switchbacks
            d.coins.Add(new CoinDef { s = 563f, lat = 0.4f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 745f, lat = 0f, count = 7, spacing = 5f, pattern = "zigzag", amp = 0.4f });   // onto the lake
            d.coins.Add(new CoinDef { s = 850f, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });      // inside line of the lake sweeper
            d.coins.Add(new CoinDef { s = 930f, lat = 0f, count = 6, spacing = 4.5f, pattern = "arc", height = 2.4f });  // over the jump
            d.coins.Add(new CoinDef { s = 1062f, lat = -0.5f, count = 6, spacing = 4f, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 110f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 275f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 805f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 1095f, count = 4, spread = 0.7f });
            // penguin crossings: on the start straight (clear view, well before the sweeper) and on the third leg (visible out of the switchback exit)
            d.hazards.Add(new HazardDef { type = "penguin_cross", s = 75f, lat = 0f }.N("lat0", -1.3f).N("lat1", 1.3f).N("period", 20f).N("count", 2f).S("model", "penguin"));
            d.hazards.Add(new HazardDef { type = "penguin_cross", s = 595f, lat = 0f }.N("lat0", -1.3f).N("lat1", 1.3f).N("period", 18f).N("phase", 6f).N("count", 2f).S("model", "penguin"));
            // island = road bounds + these margins (the road keeps well inland); one bay bites into the south coast below the start straight
            d.terrain.island = new IslandDef { n = 130f, s = 110f, e = 130f, w = 120f, radius = 110f, wobble = 10f };
            d.terrain.bays.Add(new BayDef(50f, 245f, 52f));
            d.terrain.dunes = 1f;
            var hills = new List<HillDef>();          // the mountain: a broad massif around the plateau, lower slopes beside the switchbacks, outliers beyond the loop
            hills.Add(new HillDef { cx = -60f, cz = -30f, r = 150f, h = 28f });
            hills.Add(new HillDef { cx = 115f, cz = 10f, r = 105f, h = 9f });
            hills.Add(new HillDef { cx = -20f, cz = 50f, r = 100f, h = 10f });
            hills.Add(new HillDef { cx = 150f, cz = -110f, r = 95f, h = 22f });
            hills.Add(new HillDef { cx = -200f, cz = -130f, r = 85f, h = 20f });
            hills.Add(new HillDef { cx = -250f, cz = 60f, r = 80f, h = 14f });
            d.terrain.extra["hills"] = hills;
            d.scenery.density = 1f;
            d.scenery.seed = 41;
            d.scenery.placements.Add(new PlacementDef { kind = "igloo", s = 60f, lat = 22f, scale = 1.3f, rot = 0.3f });       // south of the start straight
            d.scenery.placements.Add(new PlacementDef { kind = "spire", s = 356f, lat = 22f, scale = 1.8f, rot = 0.4f });      // outside switchback 1
            d.scenery.placements.Add(new PlacementDef { kind = "spire", s = 790f, lat = 18f, scale = 1.6f, rot = -0.3f });     // north shore of the lake
            d.scenery.placements.Add(new PlacementDef { kind = "igloo", s = 1000f, lat = 24f, scale = 1.2f, rot = -0.4f });    // beside the downhill run
            return d;
        }
    }
}
