// Wrecker's Reef - pirate-wreck lagoon (Tempest Cup, hard). Counter-clockwise lap: tidal flats, boarding ramp + deck + broken stern of a giant wreck, cannon beach + ford, skull-mouth treasure cave, rope bridge, final 60 m sweeper.
// Port of src/data/tracks/wreckers_reef.js.
// GENERATED from src/data/tracks/wreckers_reef.js by a one-off script: numbers are WEB coordinates (see TrackDef.cs), the Track engine mirrors x.
using System.Collections.Generic;
using UnityEngine;

namespace DriftwoodGP.Data
{
    public static class WreckersReef
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "wreckers_reef", name = "Wrecker's Reef", theme = "reef", laps = 3, shoulder = 5f,
                points = new[]
                {
                    P(-53f, 1.6f, 149f, 20f, -4f), P(10f, 1.6f, 143f, 19f, 0f), P(73f, 1.4f, 127f, 18f, 0f),
                    P(122f, 0.8f, 104f, 17f, 6f), P(156f, 0.15f, 72f, 16f, -6f), P(185f, 0.15f, 33f, 16f, -8f),
                    P(187f, 0.2f, -11f, 16f, 3f), P(187f, 1.2f, -45f, 15f, 0f), P(187f, 6.8f, -89f, 15f, 0f),
                    P(187f, 6.8f, -132f, 15f, 0f), P(185f, 2.6f, -171f, 15f, 0f), P(168f, 1.6f, -203f, 16f, -8f),
                    P(122f, 1f, -231f, 16f, -6f), P(78f, 0.25f, -216f, 16f, 8f), P(28f, 1.2f, -231f, 16f, -6f),
                    P(-33f, 1.8f, -221f, 15f, 0f), P(-92f, 2.2f, -213f, 14f, -8f), P(-136f, 2.4f, -181f, 14f, -10f),
                    P(-147f, 2.2f, -127f, 14f, 0f), P(-145f, 2.2f, -74f, 14f, 0f), P(-141f, 2f, -25f, 13f, 0f),
                    P(-141f, 2f, 33f, 13f, 0f), P(-141f, 1.8f, 89f, 16f, -4f), P(-136.4f, 1.7f, 112f, 17f, -9f),
                    P(-123.4f, 1.6f, 131.4f, 17.5f, -11f), P(-104f, 1.6f, 144.4f, 18f, -11f), P(-81f, 1.6f, 149f, 19f, -8f),
                },
            };
            d.sections.Add(new SectionDef { from = 214f, to = 338f, style = "shallow", surface = "shallow", shoulder = 3.5f });
            d.sections.Add(new SectionDef { from = 366f, to = 498f, style = "deck", shoulder = 1.4f, elevated = true });
            d.sections.Add(new SectionDef { from = 598f, to = 648f, style = "shallow", surface = "shallow", shoulder = 3.5f });
            d.sections.Add(new SectionDef { from = 915f, to = 995f, style = "cave", shoulder = 1.8f });
            d.sections.Add(new SectionDef { from = 1024f, to = 1092f, style = "rope", shoulder = 1.4f, elevated = true });
            d.boostPads.Add(new PadDef { s = 62f, lat = 0f, len = 9f, widthFrac = 0.38f });
            d.boostPads.Add(new PadDef { s = 334f, lat = 0f, len = 10f, widthFrac = 0.4f });
            d.boostPads.Add(new PadDef { s = 548f, lat = 0.3f, len = 9f, widthFrac = 0.3f });
            d.boostPads.Add(new PadDef { s = 998f, lat = 0f, len = 9f, widthFrac = 0.38f });
            d.boostPads.Add(new PadDef { s = 1222f, lat = -0.3f, len = 9f, widthFrac = 0.3f });
            d.ramps.Add(new RampDef { s = 742f, lat = 0f, len = 10f, widthFrac = 0.55f, height = 2f });
            d.coins.Add(new CoinDef { s = 90f, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 236f, lat = 0f, count = 8, spacing = 5f, pattern = "zigzag", amp = 0.45f });
            d.coins.Add(new CoinDef { s = 402f, lat = 0f, count = 8, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 526f, lat = 0.4f, count = 6, spacing = 4f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 610f, lat = 0f, count = 7, spacing = 4.5f, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 722f, lat = 0f, count = 6, spacing = 4.5f, pattern = "arc", height = 2.6f });
            d.coins.Add(new CoinDef { s = 926f, lat = 0f, count = 10, spacing = 5f, pattern = "zigzag", amp = 0.5f });
            d.coins.Add(new CoinDef { s = 1036f, lat = 0f, count = 8, spacing = 5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1135f, lat = -0.5f, count = 9, spacing = 4.5f, pattern = "line" });
            d.itemBoxes.Add(new ItemRowDef { s = 150f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 540f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 790f, count = 4, spread = 0.7f });
            d.itemBoxes.Add(new ItemRowDef { s = 1130f, count = 4, spread = 0.7f });
            d.hazards.Add(new HazardDef { type = "cannon_shot", s = 690f, lat = 0.45f }.N("side", 1f).N("period", 7f).N("phase", 0f));
            d.hazards.Add(new HazardDef { type = "cannon_shot", s = 772f, lat = -0.45f }.N("side", -1f).N("period", 7f).N("phase", 3.5f));
            d.hazards.Add(new HazardDef { type = "cannon_shot", s = 880f, lat = 0.4f }.N("side", 1f).N("period", 8f).N("phase", 1.5f));
            d.terrain.island = new IslandDef { n = 90f, s = 80f, e = 90f, w = 90f, radius = 120f, wobble = 8f };
            d.terrain.bays.Add(new BayDef(20f, -40f, 105f));
            d.terrain.bays.Add(new BayDef(-141f, 8f, 46f));
            d.terrain.bays.Add(new BayDef(80f, -220f, 34f));
            d.terrain.bays.Add(new BayDef(162f, 70f, 40f));
            d.terrain.dunes = 0.6f;
            var hills = new List<HillDef>();
            hills.Add(new HillDef { cx = -182f, cz = -128f, r = 70f, h = 22f });
            hills.Add(new HillDef { cx = -200f, cz = -165f, r = 45f, h = 14f });
            d.terrain.extra["hills"] = hills;
            d.scenery.density = 1f;
            d.scenery.seed = 31;
            d.scenery.clearZones.Add(new ClearZone(187f, -90f, 34f));
            d.scenery.clearZones.Add(new ClearZone(187f, -125f, 34f));
            d.scenery.clearZones.Add(new ClearZone(185f, -160f, 30f));
            d.scenery.clearZones.Add(new ClearZone(-147f, -115f, 32f));
            d.scenery.clearZones.Add(new ClearZone(-145f, -85f, 32f));
            d.scenery.clearZones.Add(new ClearZone(-143f, -55f, 32f));
            d.extra["features"] = new ReefFeatures
            {
                ship = new ShipDef { from = 366f, to = 498f, hullFrom = 392f, sternFrom = 452f, mastA = 404f, mastB = 378f },
                cave = new SpanDef { from = 915f, to = 995f },
                bridge = new SpanDef { from = 1024f, to = 1092f },
                sheets = new[] { new SpanDef { from = 214f, to = 338f }, new SpanDef { from = 598f, to = 648f } },
            };
            return d;
        }
    }
}
