// Redwood Run - a forest road on the floor of a giant-sequoia grove (length 1182 m, 3 laps). The lap runs COUNTER-CLOCKWISE on the web map: east along the valley floor (start / finish
// straight, the carved entrance arch spans the road just behind the line), a fast left sweeper (s=112-290) onto the east side, a climb up the east ridge through the TUNNEL TREE (s=338, a living giant with the road
// cut through it), the cathedral-grove HAIRPIN round the Grandfather tree (s=455-565, left, radius 32 m, ridge crest y~13.6), a downhill straight with the LOG RAMP jump (s=592) and a right-hander
// (R45, s=635-700), the west leg with its esses and the HOLLOW LOG tunnel (s=722-762), a left (R40, s=880-950) onto the south-bound leg that crosses the creek gully on a TRESTLE bridge
// (s=975-1030, small waterfall just upstream), then the last left (R40) back onto the start straight. The road never crosses itself (>= 70 m apart).
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs); the Track engine mirrors x into Unity space. The control points are a fillet-rounded corner list (hairpin R32, corners R40-R45,
// sweepers R75-R120), 2 decimals, pasted verbatim from a throwaway generator; y climbs from 3 (valley) to 13.6 (ridge) and back, width 14 in the two tunnels.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class RedwoodRun
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "redwood_run", name = "Redwood Run", theme = "redwood", laps = 3, shoulder = 3.5f,
                points = new[]
                {
                    P(-60.0f, 3.00f, 130.0f, 17.0f, 0.0f), P(-23.6f, 3.00f, 130.0f, 17.0f, 0.0f), P(1.8f, 3.00f, 130.0f, 17.0f, 0.0f),
                    P(27.1f, 3.00f, 130.0f, 17.0f, -0.3f), P(52.5f, 3.03f, 130.0f, 16.7f, -1.1f), P(74.7f, 3.21f, 127.1f, 16.0f, -1.9f),
                    P(95.3f, 3.51f, 118.4f, 16.0f, -2.0f), P(113.0f, 3.87f, 104.7f, 16.0f, -1.2f), P(126.4f, 4.18f, 91.2f, 16.0f, -0.3f),
                    P(139.8f, 4.52f, 77.6f, 16.0f, -0.3f), P(153.2f, 4.93f, 64.0f, 16.0f, -1.2f), P(163.8f, 5.34f, 50.6f, 16.0f, -2.2f),
                    P(171.0f, 5.75f, 35.1f, 16.0f, -2.2f), P(174.5f, 6.16f, 18.4f, 16.0f, -1.2f), P(176.6f, 6.65f, -3.6f, 15.1f, -0.3f),
                    P(178.7f, 7.16f, -25.5f, 14.0f, 0.0f), P(180.8f, 7.79f, -47.5f, 14.0f, -0.4f), P(181.3f, 8.22f, -60.0f, 14.0f, -0.8f),
                    P(180.6f, 8.69f, -72.5f, 14.8f, -0.4f), P(177.5f, 9.78f, -99.6f, 16.5f, 0.0f), P(174.4f, 10.99f, -126.6f, 17.0f, -0.3f),
                    P(171.3f, 12.18f, -153.6f, 17.0f, -2.1f), P(169.4f, 12.56f, -161.2f, 17.0f, -4.8f), P(165.9f, 12.94f, -168.1f, 17.0f, -5.9f),
                    P(160.8f, 13.28f, -173.9f, 17.0f, -5.9f), P(154.4f, 13.51f, -178.3f, 17.0f, -5.9f), P(147.2f, 13.60f, -181.1f, 17.0f, -5.5f),
                    P(139.5f, 13.60f, -182.0f, 17.0f, -4.6f), P(136.0f, 13.59f, -182.0f, 17.0f, -4.6f), P(127.7f, 13.57f, -180.9f, 17.0f, -5.5f),
                    P(120.0f, 13.55f, -177.7f, 17.0f, -5.9f), P(113.4f, 13.52f, -172.6f, 17.0f, -5.9f), P(108.3f, 13.46f, -166.0f, 17.0f, -5.9f),
                    P(105.1f, 13.30f, -158.3f, 17.0f, -4.8f), P(104.0f, 13.06f, -150.0f, 17.0f, -2.3f), P(104.0f, 12.19f, -126.8f, 16.5f, -0.4f),
                    P(104.0f, 11.22f, -103.5f, 16.0f, 0.3f), P(104.0f, 10.12f, -80.3f, 16.0f, 1.7f), P(102.7f, 9.73f, -69.4f, 16.0f, 3.5f),
                    P(98.8f, 9.41f, -59.2f, 16.0f, 4.2f), P(92.5f, 9.11f, -50.3f, 16.0f, 4.2f), P(84.3f, 8.84f, -43.1f, 16.0f, 4.2f),
                    P(74.6f, 8.60f, -38.1f, 16.0f, 3.5f), P(64.0f, 8.36f, -35.6f, 16.0f, 1.7f), P(36.8f, 7.82f, -32.5f, 14.0f, 0.8f),
                    P(14.3f, 7.54f, -32.7f, 14.0f, 1.3f), P(-7.5f, 7.36f, -38.2f, 14.5f, 1.0f), P(-26.2f, 7.25f, -45.3f, 16.0f, -0.0f),
                    P(-44.9f, 7.17f, -52.4f, 16.0f, -1.1f), P(-70.3f, 7.09f, -58.3f, 16.0f, -1.6f), P(-96.4f, 7.03f, -57.0f, 16.0f, -1.1f),
                    P(-114.4f, 6.96f, -53.6f, 16.0f, -0.7f), P(-132.4f, 6.89f, -50.2f, 16.0f, -2.1f), P(-142.9f, 6.84f, -46.6f, 16.0f, -4.0f),
                    P(-152.0f, 6.79f, -40.4f, 16.0f, -4.7f), P(-159.0f, 6.74f, -31.9f, 16.0f, -4.7f), P(-163.5f, 6.69f, -21.8f, 16.0f, -3.9f),
                    P(-165.0f, 6.62f, -10.9f, 15.9f, -1.9f), P(-165.0f, 6.48f, 14.3f, 15.0f, -0.4f), P(-165.0f, 6.41f, 39.6f, 15.0f, 0.0f),
                    P(-165.0f, 6.30f, 64.8f, 15.0f, -0.3f), P(-165.0f, 5.86f, 90.0f, 16.1f, -1.9f), P(-163.6f, 5.60f, 100.4f, 16.5f, -3.9f),
                    P(-159.6f, 5.31f, 110.0f, 16.9f, -4.8f), P(-153.3f, 4.96f, 118.3f, 17.0f, -4.8f), P(-145.0f, 4.61f, 124.6f, 17.0f, -4.7f),
                    P(-135.4f, 4.28f, 128.6f, 17.0f, -3.9f), P(-125.0f, 4.01f, 130.0f, 17.0f, -1.9f), P(-99.6f, 3.41f, 130.0f, 17.0f, -0.3f),
                    P(-74.3f, 3.12f, 130.0f, 17.0f, 0.0f)
                },
            };
            // the road pinches to 14 m (and loses most of its verge) inside the tunnel tree and the hollow log so the arch can wrap it; the trestle bridge is a raised deck over the gully
            d.sections.Add(new SectionDef { from = 318f, to = 372f, shoulder = 1.5f });
            d.sections.Add(new SectionDef { from = 712f, to = 772f, shoulder = 1.5f });
            d.sections.Add(new SectionDef { from = 975f, to = 1030f, style = "trestle", elevated = true, shoulder = 1.5f });
            d.boostPads.Add(new PadDef { s = 252f, lat = 0.2f, len = 9f, widthFrac = 0.36f });         // up the climb, into the tunnel tree
            d.boostPads.Add(new PadDef { s = 566f, lat = 0f, len = 9f, widthFrac = 0.36f });           // out of the hairpin, into the log ramp
            d.boostPads.Add(new PadDef { s = 780f, lat = -0.2f, len = 9f, widthFrac = 0.36f });        // out of the hollow log
            d.boostPads.Add(new PadDef { s = 950f, lat = 0.1f, len = 9f, widthFrac = 0.36f });         // down the south leg, onto the trestle
            d.boostPads.Add(new PadDef { s = 1125f, lat = 0f, len = 9f, widthFrac = 0.4f });           // out of the last corner, onto the start straight
            d.ramps.Add(new RampDef { s = 592f, lat = 0f, len = 10f, widthFrac = 0.55f, height = 1.9f });   // the log ramp on the downhill straight
            d.coins.Add(new CoinDef { s = 30f, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 150f, lat = 0f, count = 7, spacing = 5f, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 262f, lat = -0.4f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 328f, lat = 0f, count = 7, spacing = 5f, pattern = "zigzag", amp = 0.3f });            // through the tunnel tree
            d.coins.Add(new CoinDef { s = 410f, lat = 0.4f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 478f, lat = -0.6f, count = 6, spacing = 4f, pattern = "line" });                       // inside line of the hairpin
            d.coins.Add(new CoinDef { s = 598f, lat = 0f, count = 5, spacing = 4.5f, pattern = "arc", height = 2.8f });          // over the log ramp
            d.coins.Add(new CoinDef { s = 650f, lat = 0.5f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 730f, lat = 0f, count = 7, spacing = 5f, pattern = "zigzag", amp = 0.3f });            // through the hollow log
            d.coins.Add(new CoinDef { s = 820f, lat = -0.3f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 992f, lat = 0f, count = 6, spacing = 5f, pattern = "line" });                          // across the trestle
            d.coins.Add(new CoinDef { s = 1090f, lat = 0.4f, count = 5, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 140f, 268f, 430f, 668f, 830f, 1075f }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            // no coast: the forest floor goes on (and into the mist) in every direction
            d.terrain.island = new IslandDef { n = 100f, s = 100f, e = 100f, w = 100f, radius = 60f, wobble = 0f };
            // the creek (web x, z + depth of its gully under the forest floor): shallow through the infield, a small waterfall at x ~ -128, then a deep gully under the trestle
            d.terrain.extra["creek"] = new CreekDef
            {
                x = new[] { -30f, -80f, -112f, -124f, -134f, -150f, -165f, -185f, -215f, -255f, -300f },
                z = new[] { 18f, 26f, 30.5f, 32f, 33f, 34.5f, 35.5f, 38f, 45f, 58f, 75f },
                depth = new[] { 0.9f, 1.0f, 1.1f, 1.2f, 6.2f, 7.4f, 8.4f, 8.6f, 7.0f, 3.5f, 0f },
                fallFrom = 3, fallTo = 4,
            };
            // set pieces built by RedwoodTheme.Decorate (distances in metres along the lap; the hairpin centre is a web position)
            d.extra["redwood"] = new RedwoodDef
            {
                archS = -3.5f, treeS = 345f, treeThick = 12f, logFrom = 722f, logTo = 762f, rampS = 592f, bridgeFrom = 975f, bridgeTo = 1030f,
                hairX = 136f, hairZ = -150f, hairR = 32f, shafts = 34,
            };
            d.scenery.density = 1f;
            d.scenery.seed = 61;
            d.scenery.placements.Add(new PlacementDef { kind = "cabin", s = 70f, lat = -24f, scale = 1f, rot = 0f });                // ranger cabin in the infield beside the start straight, facing the road
            d.scenery.placements.Add(new PlacementDef { kind = "grandfather", hasAt = true, atX = 136f, atZ = -150f, scale = 1f, rot = 0f });   // the great tree in the middle of the hairpin
            // keep trees and boulders off the creek: a string of small clear zones along it
            var cr = (CreekDef)d.terrain.extra["creek"];
            for (int i = 0; i < cr.x.Length - 1; i++)
            {
                float dx = cr.x[i + 1] - cr.x[i], dz = cr.z[i + 1] - cr.z[i], len = (float)System.Math.Sqrt(dx * dx + dz * dz);
                for (float t = 0f; t < len; t += 6f) d.scenery.clearZones.Add(new ClearZone(cr.x[i] + dx * t / len, cr.z[i] + dz * t / len, 3.5f));
            }
            d.scenery.clearZones.Add(new ClearZone(136f, -150f, 20f));
            d.scenery.clearZones.Add(new ClearZone(-5f, 94f, 14f));
            return d;
        }
    }
}
