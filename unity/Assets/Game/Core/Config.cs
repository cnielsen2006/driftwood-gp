// Central tuning constants (port of src/config.js). Units: metres, seconds, radians. Edit here, not in the modules.
using System.Collections.Generic;

namespace DriftwoodGP
{
    public sealed class SurfaceTune
    {
        public float grip, driftGrip, turn, accel, brake, coast, speed, drag;
    }

    public sealed class AiTune
    {
        public float corner, speed, mistake, drift, rubber, hazardBlind, itemDelayMin, itemDelayMax;
        // Whole-race assists (only the "junior" level changes them; the defaults leave easy / normal / hard exactly as the web game has them):
        public float catchUp = 1f;        // share of the rubber band a rival BEHIND the human gets (1 = symmetric)
        public float kartSpeed = 1f;      // top-speed multiplier for every kart in the race, the player's included
        public float playerHit = 1f;      // duration multiplier of spins / stuns / slows / slides landing on the human player
        public float playerOffroad = 0f;  // floor for the human kart's off-road speed multiplier (0 = the kart's own)
        public float mercy = 0f;          // chance that a rival holding an attack item / ability never uses it while it would hit the human
    }

    public static class Cfg
    {
        public static class Sim
        {
            public const float dt = 1f / 60f;       // fixed simulation step
            public const float maxFrame = 0.25f;    // clamp on accumulated real time per frame
        }

        public static class KartTune
        {
            public const float radius = 1.0f;               // collision radius (kart-kart and wall inset)
            public const float gravity = 28f;
            public const float hopSpeed = 4.4f;             // vertical speed of the drift hop
            public static readonly float[] speedRange = { 24f, 34f };   // top speed m/s
            public static readonly float[] accelRange = { 11f, 20f };   // m/s^2 near standstill
            public static readonly float[] turnRange = { 2.1f, 3.0f };  // max yaw rate rad/s at low speed
            public static readonly float[] gripRange = { 10f, 15f };    // lateral grip (1/s)
            public static readonly float[] massRange = { 0.8f, 1.9f };
            public const float brakeDecel = 34f;
            public const float reverseMax = 9f;
            public const float reverseAccel = 11f;
            public const float coastDrag = 1.6f;
            public const float overspeedDecel = 9f;         // slowing from boost / above top speed
            public const float offroadSpeedMul = 0.55f;
            public const float offroadAccelMul = 0.6f;
            public const float offroadDecel = 22f;
            public static float OffroadByBody(string body)
            {
                if (body == "truck") return 0.72f;
                if (body == "rover") return 0.66f;
                return offroadSpeedMul;
            }
            // per-section surface types (track def sections: [{ surface: 'ice' | 'shallow' }])
            public static readonly Dictionary<string, SurfaceTune> surfaces = new Dictionary<string, SurfaceTune>
            {
                { "ice", new SurfaceTune { grip = 0.27f, driftGrip = 0.62f, turn = 0.84f, accel = 0.8f, brake = 0.42f, coast = 0.25f, speed = 1.0f, drag = 0f } },
                { "shallow", new SurfaceTune { grip = 0.85f, driftGrip = 0.9f, turn = 0.96f, accel = 0.85f, brake = 0.9f, coast = 1.4f, speed = 0.87f, drag = 2.6f } },
            };
            // drift
            public const float driftGrip = 2.6f;
            public const float driftYawScale = 0.72f;
            public const float driftMinSpeed = 9f;
            public static readonly float[] driftTiers = { 0.9f, 1.9f, 3.1f };               // seconds of charge for tier 1/2/3
            public static readonly int[] driftColors = { 0x45b6ff, 0xff9a1f, 0xc566ff };     // blue, orange, purple
            public static readonly float[] miniTurboPower = { 0.55f, 0.8f, 1.1f };
            public static readonly float[] miniTurboDuration = { 0.8f, 1.25f, 1.8f };
            public const float boostSpeedGain = 0.30f;      // top speed multiplier = 1 + gain * power
            public const float boostAccelMul = 2.2f;
            public const float padBoostPower = 1.0f, padBoostDuration = 1.3f;
            // start boost (throttle timing at GO)
            public const float startBoostWindow = 0.6f;
            public const float startBoostPerfect = 0.28f;
            // slipstream
            public const float slipDistance = 14f, slipWidth = 1.8f, slipDelay = 1.7f, slipBonus = 0.07f;
            // walls
            public const float wallBounce = 0.3f, wallScrape = 0.9f;
            // respawn / stuck
            public const float stuckTime = 4.0f, fallDepth = 7f, maxAirTime = 6f;
        }

        public static class Race
        {
            public const int laps = 3;
            public const int racers = 8;
            public const float countdown = 4.0f;                // 1 s lead-in then 3,2,1,GO
            public static readonly int[] points = { 15, 12, 10, 8, 6, 4, 2, 1 };
            public static readonly int[] finishBonusCoins = { 60, 45, 35, 25, 20, 15, 10, 5 };
            public const int coinValue = 1;
            public const float checkpointSpacing = 90f;
            public const float wrongWayTime = 1.0f;
            public const float postFinishTimeout = 14f;         // seconds AI get after the player finishes
            public const int playerGridSlot = 5;
        }

        public static class AI
        {
            // junior: for young players. Every kart is slower (the player's too, so corners arrive gently), rivals lift off early, wait when they
            // are ahead, rarely chase item boxes, sit on their items for a long time and mostly refuse to fire at the player; hits on the player are short.
            public static readonly AiTune junior = new AiTune { corner = 0.68f, speed = 0.80f, mistake = 0.2f, drift = 0.2f, rubber = 0.15f, hazardBlind = 0.2f, itemDelayMin = 5f, itemDelayMax = 11f,
                catchUp = 0.3f, kartSpeed = 0.8f, playerHit = 0.55f, playerOffroad = 0.8f, mercy = 0.8f };
            public static readonly AiTune easy = new AiTune { corner = 0.84f, speed = 0.82f, mistake = 0.14f, drift = 0.5f, rubber = 0.05f, hazardBlind = 0.16f, itemDelayMin = 2.5f, itemDelayMax = 6f };
            public static readonly AiTune normal = new AiTune { corner = 0.91f, speed = 0.90f, mistake = 0.07f, drift = 0.8f, rubber = 0.045f, hazardBlind = 0.09f, itemDelayMin = 1.5f, itemDelayMax = 4f };
            public static readonly AiTune hard = new AiTune { corner = 1.0f, speed = 0.98f, mistake = 0.02f, drift = 1.0f, rubber = 0.035f, hazardBlind = 0.03f, itemDelayMin = 0.8f, itemDelayMax = 2.5f };
            public static AiTune Get(string difficulty)
            {
                switch (difficulty) { case "junior": return junior; case "easy": return easy; case "hard": return hard; default: return normal; }
            }
        }

        public static class Camera
        {
            public const float fov = 64f, fovSpeed = 14f, fovBoost = 9f, distance = 5.0f, height = 2.3f, lookAhead = 4.0f, yawLag = 6.5f, posLag = 12f;
        }
    }

    /// <summary>Surface names used by Track.Query / Kart.surface (strings, as in the web game).</summary>
    public static class Surf
    {
        public const string Road = "road", Sand = "sand", Boost = "boost", Ramp = "ramp", Gap = "gap", Air = "air", Ice = "ice", Shallow = "shallow";
    }
}
