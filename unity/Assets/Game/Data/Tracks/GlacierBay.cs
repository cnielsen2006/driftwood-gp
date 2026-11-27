// Glacier Bay - snowy coast at dusk. Clockwise lap on the web map: start straight on the north shore, down the east coast chicane, across a frozen ice shelf in the bay, then north through an ice-cave tunnel.
// Port of src/data/tracks/glacier_bay.js.
// GENERATED from src/data/tracks/glacier_bay.js by a one-off script: numbers are WEB coordinates (see TrackDef.cs), the Track engine mirrors x.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    public static class GlacierBay
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "glacier_bay", name = "Glacier Bay", theme = "ice", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-90f, 2f, -100f, 18f, 0f), P(-20f, 2f, -104f, 18f, 0f), P(60f, 2.6f, -100f, 16f, 0f),
                    P(115f, 3.4f, -88f, 15f, 5f), P(152f, 5f, -52f, 15f, 9f), P(162f, 7.5f, 3f, 15f, 4f),
                    P(148f, 8.5f, 48f, 14f, -6f), P(156f, 6.5f, 88f, 14f, 4f), P(130f, 3.5f, 124f, 15f, 10f),
                    P(100f, 2.2f, 160f, 16f, 8f), P(50f, 2f, 178f, 16f, 2f), P(0f, 2f, 142f, 16f, 10f),
                    P(-50f, 2f, 162f, 16f, -10f), P(-110f, 2.2f, 152f, 16f, 0f), P(-155f, 2.6f, 118f, 15f, 8f),
                    P(-182f, 3.4f, 70f, 14f, 6f), P(-185f, 3.4f, 20f, 14f, -4f), P(-172f, 3.4f, -25f, 14f, 4f),
                    P(-175f, 3.2f, -65f, 14f, -3f), P(-150f, 2.6f, -95f, 15f, 5f),
                },
            };
            d.sections.Add(new SectionDef { from = 478f, to = 722f, style = "shelf", surface = "ice", shoulder = 1.2f, elevated = true });
            d.sections.Add(new SectionDef { from = 846f, to = 976f, style = "cave", surface = "ice", shoulder = 1.8f });
            d.boostPads.Add(new PadDef { s = 92f, lat = 0f, len = 9f, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 446f, lat = 0.2f, len = 9f, widthFrac = 0.34f });
            d.boostPads.Add(new PadDef { s = 738f, lat = -0.2f, len = 9f, widthFrac = 0.34f });
            d.boostPads.Add(new PadDef { s = 996f, lat = 0f, len = 9f, widthFrac = 0.4f });
            d.ramps.Add(new RampDef { s = 276f, lat = 0f, len = 10f, widthFrac = 0.55f, height = 1.9f });
            d.coins.Add(new CoinDef { s = 40f, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 168f, lat = 0.4f, count = 6, spacing = 4f, pattern = "zigzag", amp = 0.3f });
            d.coins.Add(new CoinDef { s = 258f, lat = 0f, count = 6, spacing = 4.5f, pattern = "arc", height = 2.4f });
            d.coins.Add(new CoinDef { s = 395f, lat = -0.5f, count = 7, spacing = 4f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 520f, lat = 0f, count = 8, spacing = 5f, pattern = "zigzag", amp = 0.5f });
            d.coins.Add(new CoinDef { s = 650f, lat = 0.5f, count = 7, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 868f, lat = 0f, count = 9, spacing = 5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1040f, lat = -0.4f, count = 5, spacing = 4f, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 118f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 338f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 590f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 800f, count = 4, spread = 0.7f });
            d.hazards.Add(new HazardDef { type = "penguin_cross", s = 150f, lat = 0f }.N("lat0", -1.3f).N("lat1", 1.3f).N("period", 20f).N("count", 2f).S("model", "penguin"));
            d.terrain.island = new IslandDef { n = 55f, s = 70f, e = 55f, w = 220f, radius = 80f, wobble = 9f };
            d.terrain.bays.Add(new BayDef(75f, 188f, 58f));
            d.terrain.bays.Add(new BayDef(-20f, 170f, 78f));
            d.terrain.bays.Add(new BayDef(-100f, 178f, 58f));
            d.terrain.dunes = 1f;
            var hills = new List<HillDef>();
            hills.Add(new HillDef { cx = -182f, cz = -4f, r = 85f, h = 20f });
            hills.Add(new HillDef { cx = -120f, cz = -20f, r = 90f, h = 38f });
            hills.Add(new HillDef { cx = -60f, cz = 30f, r = 70f, h = 16f });
            hills.Add(new HillDef { cx = 60f, cz = 20f, r = 60f, h = 12f });
            d.terrain.extra["hills"] = hills;
            d.scenery.density = 1f;
            d.scenery.seed = 23;
            d.scenery.placements.Add(new PlacementDef { kind = "igloo", s = 58f, lat = -17f, scale = 1.35f });
            d.scenery.placements.Add(new PlacementDef { kind = "igloo", s = 20f, lat = -26f, scale = 1f, rot = 0.3f });
            d.scenery.placements.Add(new PlacementDef { kind = "spire", s = 120f, lat = 16f, scale = 1.8f, rot = 0.4f });
            d.extra["cave"] = new SpanDef { from = 846f, to = 976f };
            return d;
        }
    }
}
