// Ember Gorge - a fast canyon blast round the foot of a volcano: long flowing sweepers, one tight hairpin, two jumps and lava rivers beside the road.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south, y up; the Track engine mirrors x into Unity space.
// The lap runs CLOCKWISE on the web map (mostly right turns, so positive banks): a teardrop outline, broad in the east, with the hairpin at its western tip.
// The volcano (terrain.extra["volcano"]) sits inside the loop, east of centre; the road keeps to its foot, dipping to the valley floor at the hairpin and
// climbing the north-west diagonal towards the flank, so the terrain closes in on both sides like a gorge.
// Lap ~1148 m. Landmarks (s): 0 start/finish (heading west along the south edge; the grid sits on the straight behind it) | 70 pad | 111-205 two lazy
// bends into the hairpin | 219-319 hairpin at the west tip (right, ~25 m radius, 176 deg) | 331-408 flowing left sweeper up the diagonal | 424 pad |
// 450 jump | 528-619 long right sweeper onto the north run | 622 pad | 640 jump | 717-838 first east sweeper (right, 880 pad on its exit) |
// 940-1051 final long right sweeper back to the start straight. Lava bursts at 168, 375, 770 and 985.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    public static class EmberGorge
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "ember_gorge", name = "Ember Gorge", theme = "volcano", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(30, 11.0f, 131, 18, 0),          // start / finish straight (heading west); the grid sits on the straight behind it
                    P(-30, 11.0f, 131, 18, 0),
                    P(-88, 10.5f, 126, 17, -3),        // two lazy bends (radius 70-100 m) swing the road towards the hairpin
                    P(-128, 9.5f, 111, 17, -4),
                    P(-160, 8.0f, 100, 16, -2),
                    P(-190, 6.5f, 97, 16, 2),          // hairpin entry: a right-hander of ~176 degrees round a 27 m circle centred (-190, 70), valley floor
                    P(-203.5f, 5.8f, 93.4f, 16, 6),
                    P(-213.4f, 5.4f, 83.5f, 16, 9),
                    P(-217, 5.2f, 70, 16, 10),         // west tip of the lap
                    P(-213.4f, 5.2f, 56.5f, 16, 9),
                    P(-203.5f, 5.6f, 46.6f, 16, 6),
                    P(-190, 6.0f, 43, 16, 2),          // hairpin exit, heading east
                    P(-155, 6.4f, 42, 17, 0),
                    P(-115, 7.8f, 28, 17, -5),         // flowing left sweeper up the north-west diagonal (radius ~70 m)
                    P(-78, 10.0f, -8, 17, -6),
                    P(-48, 13.5f, -54, 17, -3),        // straight with the first jump
                    P(-20, 16.0f, -98, 17, 2),
                    P(22, 18.0f, -126, 18, 5),         // long right sweeper onto the north run (radius ~75 m)
                    P(70, 18.5f, -134, 18, 2),
                    P(125, 18.0f, -134, 18, 0),        // north run, straight with the second jump
                    P(170, 17.0f, -118, 17, 8),        // east end: first right sweeper (radius ~80 m) ...
                    P(205, 15.5f, -80, 16, 12),
                    P(218, 14.0f, -30, 16, 6),
                    P(212, 13.0f, 22, 16, 0),
                    P(196, 12.5f, 72, 16, 8),          // ... then the second, longer one back round to the south edge
                    P(162, 12.0f, 112, 17, 8),
                    P(118, 11.5f, 130, 18, 2),
                },
            };
            d.boostPads.Add(new PadDef { s = 70, lat = 0, len = 9, widthFrac = 0.4f });            // out of the start
            d.boostPads.Add(new PadDef { s = 424, lat = 0, len = 9, widthFrac = 0.38f });          // into the first jump
            d.boostPads.Add(new PadDef { s = 622, lat = 0, len = 9, widthFrac = 0.38f });          // into the second jump
            d.boostPads.Add(new PadDef { s = 880, lat = 0.35f, len = 9, widthFrac = 0.3f });       // inside line out of the east sweeper
            d.ramps.Add(new RampDef { s = 450, lat = 0, len = 10, widthFrac = 0.55f, height = 1.8f });   // first jump
            d.ramps.Add(new RampDef { s = 640, lat = 0, len = 10, widthFrac = 0.55f, height = 1.8f });   // second jump
            d.coins.Add(new CoinDef { s = 40, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 150, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 352, lat = 0.4f, count = 6, spacing = 4, pattern = "line" });
            d.coins.Add(new CoinDef { s = 446, lat = 0, count = 7, spacing = 4.5f, pattern = "arc", height = 2.6f });     // over the first jump
            d.coins.Add(new CoinDef { s = 560, lat = 0, count = 8, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 636, lat = 0, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });     // over the second jump
            d.coins.Add(new CoinDef { s = 790, lat = 0.5f, count = 7, spacing = 4.5f, pattern = "line" });      // inside line of the east sweeper
            d.coins.Add(new CoinDef { s = 965, lat = 0.5f, count = 7, spacing = 4.5f, pattern = "line" });      // inside line of the final sweeper
            d.itemBoxes.Add(new ItemRowDef { s = 120, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 345, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 575, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 890, count = 4, spread = 0.7f });
            // lava geysers on the outside edge of the wide bends (visible from far down the straights before them), well clear of the jumps' landings
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 168, lat = 0.6f }.N("period", 6f).N("phase", 0f));
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 375, lat = 0.6f }.N("period", 6f).N("phase", 2f));
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 770, lat = -0.6f }.N("period", 6f).N("phase", 4f));
            d.hazards.Add(new HazardDef { type = "lava_burst", s = 985, lat = -0.6f }.N("period", 6f).N("phase", 1f));
            // island = road bounds + these margins (the road spans x -217..218, z -134..131); the volcano sits inside the loop, east of centre
            d.terrain.island = new IslandDef { n = 170f, s = 170f, e = 170f, w = 160f, radius = 90f, wobble = 10f };
            d.terrain.extra["volcano"] = new VolcanoDef { cx = 55f, cz = 0f, R = 300f, H = 110f, craterR = 30f, craterDepth = 18f };
            var rivers = new List<LavaRiverDef>();       // side -1 = left of the driver, +1 = right
            rivers.Add(new LavaRiverDef { from = 360f, to = 430f, side = -1, off = 7f, w = 5.5f });
            rivers.Add(new LavaRiverDef { from = 500f, to = 598f, side = 1, off = 7f, w = 6f });
            rivers.Add(new LavaRiverDef { from = 668f, to = 722f, side = -1, off = 7f, w = 5.5f });
            rivers.Add(new LavaRiverDef { from = 770f, to = 860f, side = 1, off = 7f, w = 6f });
            rivers.Add(new LavaRiverDef { from = 945f, to = 1035f, side = -1, off = 7f, w = 5.5f });
            d.terrain.extra["rivers"] = rivers;
            var lava = new List<LavaFlowDef>();          // three lava falls down the flanks inside the loop (all stay > 35 m from the road)
            lava.Add(new LavaFlowDef { w = 6f, fall = true, pts = new[] { new Vector2(18f, -10f), new Vector2(10f, -17f), new Vector2(-2f, -14f), new Vector2(-14f, -11f), new Vector2(-21f, -25f) } });
            lava.Add(new LavaFlowDef { w = 5f, fall = true, pts = new[] { new Vector2(65f, -37f), new Vector2(62f, -50f), new Vector2(73f, -59f), new Vector2(82f, -69f), new Vector2(72f, -84f) } });
            lava.Add(new LavaFlowDef { w = 6f, fall = true, pts = new[] { new Vector2(86f, 22f), new Vector2(94f, 33f), new Vector2(108f, 36f), new Vector2(121f, 39f), new Vector2(126f, 55f) } });
            d.terrain.extra["lava"] = lava;
            d.scenery.density = 1;
            d.scenery.seed = 47;
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 436, lat = 3.5f, scale = 1.8f, rot = 0.5f });      // columns flanking the first jump
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 436, lat = -3.5f, scale = 1.8f, rot = 2.0f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 472, lat = 3.5f, scale = 1.6f, rot = 1.2f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 472, lat = -3.5f, scale = 1.6f, rot = 0.3f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 626, lat = 3.5f, scale = 1.8f, rot = 0.9f });      // ... and the second
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 626, lat = -3.5f, scale = 1.8f, rot = 1.7f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 662, lat = 3.5f, scale = 1.6f, rot = 2.4f });
            d.scenery.placements.Add(new PlacementDef { kind = "basalt", s = 662, lat = -3.5f, scale = 1.6f, rot = 0.1f });
            d.scenery.placements.Add(new PlacementDef { kind = "obsidian", s = 20, lat = 6f, scale = 1.6f });
            d.scenery.placements.Add(new PlacementDef { kind = "obsidian", s = 1126, lat = -7f, scale = 1.5f });
            return d;
        }
    }
}
