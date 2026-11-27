// Central tuning constants. Units: metres, seconds, radians. Edit here, not in the modules.
export const CFG = {
  sim: {
    dt: 1 / 60,          // fixed simulation step
    maxFrame: 0.25,      // clamp on accumulated real time per frame (slow machines run slower, never spiral)
  },

  kart: {
    radius: 1.0,                 // collision radius (kart-kart and wall inset)
    gravity: 28,
    hopSpeed: 4.4,               // vertical speed of the drift hop
    // stat 1..10 -> value ranges
    speedRange: [24, 34],        // top speed m/s
    accelRange: [11, 20],        // m/s^2 near standstill
    turnRange: [2.1, 3.0],       // max yaw rate rad/s at low speed
    gripRange: [10, 15],         // lateral grip (1/s)
    massRange: [0.8, 1.9],
    brakeDecel: 34,
    reverseMax: 9,
    reverseAccel: 11,
    coastDrag: 1.6,
    overspeedDecel: 9,           // slowing from boost / above top speed
    // off road
    offroadSpeedMul: 0.55,
    offroadAccelMul: 0.6,
    offroadDecel: 22,
    offroadByBody: { truck: 0.72, rover: 0.66 },
    // per-section surface types (track def sections: [{ surface: 'ice' | 'shallow' }]): multipliers on grip / turn / accel / brake / top speed
    surfaces: {
      ice:     { grip: 0.27, driftGrip: 0.62, turn: 0.84, accel: 0.8, brake: 0.42, coast: 0.25, speed: 1.0 },
      shallow: { grip: 0.85, driftGrip: 0.9, turn: 0.96, accel: 0.85, brake: 0.9, coast: 1.4, speed: 0.87, drag: 2.6 },
    },
    // drift
    driftGrip: 2.6,
    driftYawScale: 0.72,         // drift yaw rate = normal turn rate * this * mix (mix 1.35 tight .. -0.4 counter-steer)
    driftMinSpeed: 9,
    driftTiers: [0.9, 1.9, 3.1],                  // seconds of charge for tier 1/2/3
    driftColors: [0x45b6ff, 0xff9a1f, 0xc566ff],  // blue, orange, purple
    miniTurbo: [
      { power: 0.55, duration: 0.8 },
      { power: 0.8, duration: 1.25 },
      { power: 1.1, duration: 1.8 },
    ],
    boostSpeedGain: 0.30,        // top speed multiplier = 1 + gain * power
    boostAccelMul: 2.2,
    padBoost: { power: 1.0, duration: 1.3 },
    // start boost (throttle timing at GO)
    startBoostWindow: 0.6,       // seconds before GO in which pressing throttle counts
    startBoostPerfect: 0.28,
    // slipstream
    slipDistance: 14,
    slipWidth: 1.8,
    slipDelay: 1.7,
    slipBonus: 0.07,
    // walls
    wallBounce: 0.3,
    wallScrape: 0.9,
    // respawn / stuck
    stuckTime: 4.0,
    fallDepth: 7,
    maxAirTime: 6,
  },

  race: {
    laps: 3,
    racers: 8,
    countdown: 4.0,              // 1 s lead-in then 3,2,1,GO
    points: [15, 12, 10, 8, 6, 4, 2, 1],
    finishBonusCoins: [60, 45, 35, 25, 20, 15, 10, 5],
    coinValue: 1,
    checkpointSpacing: 90,
    wrongWayTime: 1.0,
    postFinishTimeout: 14,       // seconds AI get after the player finishes before results lock in
    playerGridSlot: 5,
  },

  ai: {
    // speed = top-speed multiplier, corner = cornering-speed multiplier, mistake = wobble frequency, drift appetite, rubber-band strength, chance an AI doesn't notice a given hazard (geyser / cannon / penguins) on one approach, item delay (s)
    easy:   { corner: 0.84, speed: 0.82, mistake: 0.14, drift: 0.5, rubber: 0.05, hazardBlind: 0.16, itemDelay: [2.5, 6] },
    normal: { corner: 0.91, speed: 0.90, mistake: 0.07, drift: 0.8, rubber: 0.045, hazardBlind: 0.09, itemDelay: [1.5, 4] },
    hard:   { corner: 1.0, speed: 0.98, mistake: 0.02, drift: 1.0, rubber: 0.035, hazardBlind: 0.03, itemDelay: [0.8, 2.5] },
  },

  camera: {
    fov: 64,
    fovSpeed: 14,
    fovBoost: 9,
    distance: 5.0,
    height: 2.3,
    lookAhead: 4.0,
    yawLag: 6.5,
    posLag: 12,
  },
};
