// Santa Brisa - a street race through a Californian beach-front mission town (length 1231.5 m): the palm-lined beachfront boulevard (start / finish at s=0, 88 m of straight
// behind the line), out along the timber wharf over the harbour and back (s=149-333, head U-turn R30 at s=197-291), up the cannery street under the covered crossover
// (s=333-430, jump at s=372), a climb with two esses through the terraced hillside streets (s=430-646) to the mission plaza, where the road loops a 180 degree hairpin
// around the fountain below the twin-towered mission (s=646-835, R30, paver surface), then the terrace street west with the jump at s=858 and a fast, sweeping descent
// (s=901-1145, left sweepers R40 / R70 / R44) back down to the shore and onto the boulevard.
// NUMBERS ARE WEB COORDINATES (see TrackDef.cs): x east, z south (the sea / harbour lies to the south, the hills to the north); the Track engine mirrors x into Unity space.
// The lap runs COUNTER-CLOCKWISE on the web map (mostly left turns; right-handers: onto the wharf, the second ess, and the two S-bends into / out of the plaza hairpin). The
// control points are a fillet-rounded corner list (R28-R70, min sampled radius ~25 m) generated offline, one point every <=22.5 degrees on the arcs, pasted verbatim; the road
// height follows the base hill of SeasideTheme (y = hill + 1) so the streets lie on the slope without embankments. The road never crosses itself.
using System.Collections.Generic;

namespace DriftwoodGP.Data
{
    public static class SantaBrisa
    {
        static CtrlPoint P(float x, float y, float z, float w, float bank) { return new CtrlPoint(x, y, z, w, bank); }

        public static TrackDef Create()
        {
            var d = new TrackDef
            {
                id = "santa_brisa", name = "Santa Brisa", theme = "seaside", laps = 3, shoulder = 4f,
                points = new[]
                {
                    P(-70f, 1.81f, 100f, 18f, 0f), P(-44.72f, 1.81f, 100f, 18f, 0f), P(-7.36f, 1.81f, 100f, 18f, 0f), P(30f, 1.81f, 100f, 17.94f, 0f),
                    P(41.48f, 1.75f, 102.28f, 17.44f, 2.36f), P(51.21f, 1.75f, 108.79f, 16.68f, 3.33f), P(57.72f, 1.75f, 118.52f, 15.94f, 2.36f), P(60f, 1.75f, 130f, 15.52f, 0f),
                    P(60f, 1.75f, 155f, 15.26f, 0f), P(60f, 1.75f, 180f, 15f, 0f), P(62.28f, 1.75f, 191.48f, 15f, 0f), P(68.79f, 1.75f, 201.21f, 15f, 0f), P(78.52f, 1.75f, 207.72f, 15f, 0f),
                    P(90f, 1.75f, 210f, 15f, 0f), P(101.48f, 1.75f, 207.72f, 15f, 0f), P(111.21f, 1.75f, 201.21f, 15f, 0f), P(117.72f, 1.75f, 191.48f, 15f, 0f), P(120f, 1.75f, 180f, 15f, 0f),
                    P(120f, 1.75f, 145.25f, 15.96f, 0f), P(120f, 1.75f, 110.49f, 16f, 0f), P(120f, 2.99f, 75.74f, 16f, 0f), P(120f, 5.58f, 40.98f, 15.96f, -0f),
                    P(118.53f, 6.69f, 28.35f, 15.64f, -1.82f), P(114.19f, 7.78f, 16.39f, 15.23f, -0f), P(106.58f, 9.19f, 1.16f, 15f, 0f), P(101.79f, 10.47f, -12.9f, 15.05f, 1.57f),
                    P(100.94f, 11.76f, -27.72f, 15.15f, 1.57f), P(104.08f, 12.93f, -42.23f, 15.27f, 0f), P(105.36f, 13.19f, -45.75f, 15.3f, -0f), P(107.15f, 13.97f, -57.05f, 15.39f, -1.96f),
                    P(104.57f, 14.64f, -68.21f, 15.46f, -3.17f), P(98.01f, 15.1f, -77.58f, 15.5f, -3.17f), P(88.41f, 15.35f, -83.82f, 15.52f, -1.96f), P(77.17f, 15.43f, -86f, 15.63f, -0f),
                    P(43.58f, 15.43f, -86f, 16.18f, 0f), P(10f, 15.43f, -86f, 16.5f, 0f), P(-1.48f, 15.5f, -88.28f, 16.57f, 2.36f), P(-11.21f, 15.68f, -94.79f, 16.72f, 3.33f),
                    P(-17.72f, 15.83f, -104.52f, 16.87f, 2.36f), P(-20f, 15.85f, -116f, 16.98f, 0f), P(-22.28f, 15.85f, -127.48f, 17f, -0f), P(-28.79f, 15.85f, -137.21f, 16.98f, -2.89f),
                    P(-38.52f, 15.85f, -143.72f, 16.95f, -2.89f), P(-50f, 15.85f, -146f, 16.91f, -0f), P(-61.48f, 15.85f, -143.72f, 16.86f, -0f), P(-71.21f, 15.85f, -137.21f, 16.8f, -2.89f),
                    P(-77.72f, 15.85f, -127.48f, 16.75f, -2.89f), P(-80f, 15.85f, -116f, 16.69f, -0f), P(-82.28f, 15.83f, -104.52f, 16.63f, 0f), P(-88.79f, 15.68f, -94.79f, 16.58f, 2.89f),
                    P(-98.52f, 15.5f, -88.28f, 16.54f, 2.89f), P(-110f, 15.43f, -86f, 16.51f, 0f), P(-143.04f, 15.43f, -86f, 16.36f, 0f), P(-176.07f, 15.43f, -86f, 16f, -0f),
                    P(-188.39f, 15.36f, -84.06f, 16.05f, -1.77f), P(-199.51f, 15.13f, -78.41f, 16.16f, -2.5f), P(-208.36f, 14.71f, -69.62f, 16.33f, -1.77f),
                    P(-214.06f, 14.07f, -58.53f, 16.51f, -0f), P(-226.09f, 11.28f, -22.06f, 16.97f, -0f), P(-229.56f, 9.53f, -2.62f, 17.02f, -1.24f),
                    P(-227.47f, 7.72f, 17.02f, 17.2f, -1.24f), P(-219.98f, 6.08f, 35.3f, 17.48f, -0f), P(-207.37f, 4.31f, 56.79f, 17.83f, 0f), P(-194.75f, 2.84f, 78.27f, 18f, -0f),
                    P(-184.93f, 2.23f, 89.84f, 18f, -1.97f), P(-171.76f, 1.9f, 97.38f, 18f, -1.97f), P(-156.81f, 1.81f, 100f, 18f, -0f), P(-119.45f, 1.81f, 100f, 18f, 0f),
                    P(-82.08f, 1.81f, 100f, 18f, 0f)
                },
            };
            // the wharf: raised timber deck over the harbour (elevated: the sea is under it); the plaza and its hairpin are paved with ochre pavers
            d.sections.Add(new SectionDef { from = 149, to = 333, style = "wharf", elevated = true, shoulder = 1.4f });
            d.sections.Add(new SectionDef { from = 640, to = 842, style = "plaza" });
            d.boostPads.Add(new PadDef { s = 38, lat = 0, len = 9, widthFrac = 0.38f });            // down the boulevard
            d.boostPads.Add(new PadDef { s = 156, lat = 0, len = 9, widthFrac = 0.34f });           // out along the wharf
            d.boostPads.Add(new PadDef { s = 302, lat = 0.2f, len = 9, widthFrac = 0.34f });        // off the wharf, into the cannery street (and up to the jump)
            d.boostPads.Add(new PadDef { s = 566, lat = 0, len = 9, widthFrac = 0.36f });           // out of the esses, along the terrace street
            d.boostPads.Add(new PadDef { s = 838, lat = 0, len = 9, widthFrac = 0.36f });           // out of the plaza hairpin, into the jump
            d.boostPads.Add(new PadDef { s = 1168, lat = 0, len = 9, widthFrac = 0.38f });          // out of the last sweeper onto the boulevard
            d.ramps.Add(new RampDef { s = 372, lat = 0, len = 10, widthFrac = 0.55f, height = 1.8f });      // jump on the cannery street (lands before the first ess)
            d.ramps.Add(new RampDef { s = 858, lat = 0, len = 10, widthFrac = 0.55f, height = 1.9f });      // jump on the terrace street (lands before the descent)
            d.coins.Add(new CoinDef { s = 16, lat = -0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 66, lat = 0, count = 7, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 158, lat = 0.3f, count = 6, spacing = 5, pattern = "line" });
            d.coins.Add(new CoinDef { s = 212, lat = -0.55f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 300, lat = 0.4f, count = 5, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 338, lat = 0, count = 6, spacing = 5, pattern = "zigzag", amp = 0.35f });
            d.coins.Add(new CoinDef { s = 388, lat = 0, count = 7, spacing = 4.2f, pattern = "arc", height = 2.8f });
            d.coins.Add(new CoinDef { s = 478, lat = 0.5f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 590, lat = -0.4f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 680, lat = -0.5f, count = 6, spacing = 4f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 740, lat = -0.55f, count = 7, spacing = 4f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 872, lat = 0, count = 7, spacing = 4.5f, pattern = "arc", height = 2.8f });
            d.coins.Add(new CoinDef { s = 935, lat = -0.45f, count = 6, spacing = 4.5f, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1040, lat = 0, count = 6, spacing = 5, pattern = "zigzag", amp = 0.4f });
            d.coins.Add(new CoinDef { s = 1115, lat = -0.5f, count = 6, spacing = 4, pattern = "line" });
            d.coins.Add(new CoinDef { s = 1192, lat = 0.3f, count = 5, spacing = 4.5f, pattern = "line" });
            foreach (var s in new float[] { 70, 240, 396, 610, 800, 1040 }) d.itemBoxes.Add(new ItemRowDef { s = s, count = 4, spread = 0.7f });
            // sea lions lumbering across the road: on the terrace street (visible down the straight) and on the exit of the long descent sweeper (model = SeasideTheme "sealion")
            d.hazards.Add(new HazardDef { type = "penguin_cross", s = 628, lat = 0 }.N("lat0", -1.3f).N("lat1", 1.3f).N("period", 19f).N("count", 2f).S("model", "sealion"));
            d.hazards.Add(new HazardDef { type = "penguin_cross", s = 1080, lat = 0 }.N("lat0", -1.3f).N("lat1", 1.3f).N("period", 21f).N("phase", 7f).N("count", 2f).S("model", "sealion"));
            // terrain: an island that is all land except the bays: the big bay to the south has its near edge below the boulevard (the beach), a second bay to the east leaves
            // the rocky point under the lighthouse; the coastal hills rise behind the town (SeasideTheme.HBase, a smooth slope that the road was laid on: y = hill + 1) and the
            // green-gold backdrop hills stand beyond it
            d.terrain.island = new IslandDef { n = 340, s = 60, e = 290, w = 225, radius = 100, wobble = 5 };
            d.terrain.bays.Add(new BayDef(-60f, 790f, 655f));
            d.terrain.bays.Add(new BayDef(420f, 250f, 190f));
            d.terrain.dunes = 1f;
            var hills = new List<HillDef>();
            hills.Add(new HillDef { cx = -30f, cz = -440f, r = 250f, h = 68f });
            hills.Add(new HillDef { cx = -400f, cz = -170f, r = 180f, h = 46f });
            hills.Add(new HillDef { cx = 340f, cz = -120f, r = 200f, h = 44f });
            hills.Add(new HillDef { cx = 210f, cz = -330f, r = 230f, h = 58f });
            hills.Add(new HillDef { cx = -300f, cz = -380f, r = 230f, h = 60f });
            hills.Add(new HillDef { cx = 205f, cz = 180f, r = 50f, h = 6f });       // the rocky point under the lighthouse
            hills.Add(new HillDef { cx = -360f, cz = 60f, r = 110f, h = 14f });     // west headland
            d.terrain.extra["hills"] = hills;
            // set pieces built by SeasideTheme.Decorate (web coordinates; s = metres along the lap)
            var sd = new SeasideDef { fountainX = -50, fountainZ = -116, missionX = -50, missionZ = -174, clockX = -12, clockZ = 70, lightX = 205, lightZ = 182, crossS = 345 };
            sd.zones.Add(new SeasideZone { from = 0, to = 100, kind = "boulevard", right = false });
            sd.zones.Add(new SeasideZone { from = 1140, to = 1232, kind = "boulevard", right = false });
            sd.zones.Add(new SeasideZone { from = 335, to = 428, kind = "cannery" });
            sd.zones.Add(new SeasideZone { from = 428, to = 1140, kind = "town" });
            foreach (var r in new[] { new float[] { 0, 100 }, new float[] { 1100, 1231.5f } }) sd.rows.Add(new SeasideRow { kind = "palm", from = r[0], to = r[1], step = 12.5f, off = 1.9f });
            sd.rows.Add(new SeasideRow { kind = "palm", from = 428, to = 1100, step = 31f, off = 2.2f, jitter = 0.6f });
            foreach (var r in new[] { new float[] { 0, 100 }, new float[] { 1100, 1231.5f } }) sd.rows.Add(new SeasideRow { kind = "lamp", from = r[0], to = r[1], step = 25f, off = 0.9f });
            sd.rows.Add(new SeasideRow { kind = "lamp", from = 335, to = 1100, step = 30f, off = 0.9f });
            sd.rows.Add(new SeasideRow { kind = "cafe", from = 8, to = 96, step = 24f, off = 2.4f, side = -1 });
            sd.rows.Add(new SeasideRow { kind = "cafe", from = 1150, to = 1231, step = 26f, off = 2.4f, side = -1 });
            sd.rows.Add(new SeasideRow { kind = "planter", from = 335, to = 1100, step = 17f, off = 1.4f, jitter = 0.8f });
            foreach (var s in new float[] { 40, 84, 360, 400, 604, 668, 860, 1160 }) sd.strings.Add(s);
            sd.platforms.Add(new SpanDef { from = 160, to = 196 }); sd.platforms.Add(new SpanDef { from = 292, to = 316 });
            sd.piers.Add(175f); sd.piers.Add(306f);
            sd.boats.Add(new SeasidePlace { kind = "fishing", x = 84, z = 188, yaw = 20 }); sd.boats.Add(new SeasidePlace { kind = "sail", x = 98, z = 160, yaw = -12 });
            sd.boats.Add(new SeasidePlace { kind = "fishing", x = 96, z = 146, yaw = 70 }); sd.boats.Add(new SeasidePlace { kind = "sail", x = 84, z = 245, yaw = 15 });
            sd.boats.Add(new SeasidePlace { kind = "sail", x = 30, z = 215, yaw = -25 }); sd.boats.Add(new SeasidePlace { kind = "fishing", x = 150, z = 232, yaw = 100 });
            sd.boats.Add(new SeasidePlace { kind = "sail", x = -40, z = 200, yaw = 40 }); sd.boats.Add(new SeasidePlace { kind = "fishing", x = 10, z = 175, yaw = -60 });
            sd.lions.Add(new SeasidePlace { kind = "raft", x = 90, z = 176, yaw = 0 }); sd.lions.Add(new SeasidePlace { kind = "rocks", x = 226, z = 206, yaw = 30 });
            sd.lions.Add(new SeasidePlace { kind = "rocks", x = 164, z = 236, yaw = -40 });
            d.extra["seaside"] = sd;
            d.scenery.density = 1; d.scenery.seed = 53;
            d.scenery.clearZones.Add(new ClearZone(-50, -116, 30)); d.scenery.clearZones.Add(new ClearZone(-50, -186, 42)); d.scenery.clearZones.Add(new ClearZone(-12, 62, 30)); d.scenery.clearZones.Add(new ClearZone(205, 182, 14));
            return d;
        }
    }
}
