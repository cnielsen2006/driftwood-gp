# Driftwood GP — design & architecture

> **Note:** this document was written for the original Three.js web version, which has been removed (tag `web-version`). The game design still holds; paths under `src/`, `styles/` and the `node tools/*` scripts refer to that version. The Unity equivalents are listed in [UNITY_PORT.md](UNITY_PORT.md).

An original arcade kart racer: bright tropical tracks, drifting, powerups, eight racers, cups, unlocks.
Everything (names, characters, tracks, art, audio) is original. Do not copy any existing game's
names, characters, track layouts, logos or art.

## Tech

- Three.js from `node_modules` via the import map in `index.html` (`three`, `three/addons/`). **No build step**, plain ES modules.
- All art is procedural (geometry + canvas textures). All audio is WebAudio synthesis. No binary assets.
- `npm start` serves at http://localhost:5173. `npm test` runs the whole headless check suite (see Testing and README.md).
- Units: metres, seconds, radians. Y up. Kart forward = +Z in model space.
- Simulation runs at a fixed 60 Hz step (accumulator); rendering interpolates or just renders latest.
- Target: 60 fps on an integrated GPU at 1080p. Keep draw calls low (merge/instance scenery), one shadow-casting light. Measured budgets (checked by `tools/perf.mjs --budget`):
  race scenes peak ~140-165 draw calls and ~270-450k triangles per frame *including the shadow pass* (about half of that is the shadow pass); the menu backdrop ~85 calls.
  Rivals more than ~40 m from the camera stop casting shadows (saves ~14 draw calls each).

## Look

Chunky, saturated, toy-like low-poly. Flat/vertex colours with soft gradients, big readable shapes, warm sun,
turquoise water, hemisphere light + one directional sun with shadows, light fog tinted per theme.
Roads have clear kerbs/edge stripes so the racing line reads at speed. UI: rounded, bold, sticker-like, with
thick outlines and a slight tilt; font stack `"Baloo 2", "Fredoka", "Trebuchet MS", system-ui` (no network fonts required).

**Full visual & UI style guide:** [`docs/STYLE.md`](./STYLE.md) — vehicle proportions, candy materials, world grade, HUD/menu tokens, acceptance checks. Prefer that doc when changing art direction (web and Unity).

## Layout

```
index.html              canvas + #ui root + import map
styles/ui.css
src/main.js             boot, renderer, Game state machine, window.__game
src/config.js           tuning constants (physics, race, camera)
src/data/               karts.js, drivers.js, items.js, cups.js, tracks/<id>.js, tracks/index.js
src/core/               input.js, audio.js (+ audio/), save.js, quality.js, events.js, math.js
src/track/              Track.js (spline, meshes, queries), scenery.js (terrain, water, sky, props), themes.js
src/kart/               Kart.js (physics), kartModel.js (procedural models), ChaseCamera.js
src/ai/                 AIDriver.js
src/items/              ItemSystem.js + one module per item
src/race/               Race.js (racers, laps, standings, countdown, finish, results)
src/fx/                 particles.js, effects
src/ui/                 hud.js, minimap.js, menus/*.js
tools/                  serve.js, test.mjs (npm test), e2e.mjs + scen/, balance.mjs, perf.mjs, trackcheck.mjs, smoke.mjs, ...
```

Contracts already fixed by stub files (read them, keep them): `src/kart/kartModel.js`, `src/core/audio.js`,
`src/data/karts.js`, `src/data/drivers.js`.

## Driving model (arcade, track-aware)

- Track = closed centreline spline with per-point width, banking and elevation, pre-sampled to a polyline (~1.5 m).
  `track.query(pos, hint)` → `{ index, s, lateral, height, normal, tangent, right, halfWidth, surface }` using a local
  search around the kart's last index (so bridges/overlaps work). `s` = distance along the lap.
- Kart state: position, heading, velocity (forward + lateral slip), vertical velocity (gravity; karts can take air off
  crests and ramps), grounded flag. Surface ∈ road / sand (slow, bumpy) / boost pad / ramp. Solid walls or barriers
  at corridor edge (road half-width + shoulder): slide along with speed loss, never stick. Falling into water/lava or
  getting stuck → quick respawn on the centreline with a short fade.
- Controls: steer, throttle, brake/reverse, drift (hold), use item, look back, pause, reset.
- Drift: tap drift while steering to hop then slide; hold to charge 3 tiers of mini-turbo (spark colour blue → orange →
  purple) released when drift ends. Counter-steer tightens/widens the arc. Start boost for throttle timing at "GO".
- Slipstream behind another kart after ~1.5 s gives a small speed boost. Kart-to-kart bumps weighted by `weight`.
- Stats (1–10, plus upgrades) map to top speed (~24–34 m/s), acceleration, steering rate/grip, shove resistance.
- Must feel good: responsive steering, speed-sensitive FOV, camera lag, body lean/roll, wheel spin + steer, suspension bounce.

## Race rules

8 racers, 3 laps by default. Rolling grid of 2 columns. 3-2-1-GO countdown. Positions from (lap, checkpoint, s).
Lap counts only if checkpoints were passed in order (no reversing over the line). Wrong-way warning.
The player's finish switches the kart to autopilot; the remaining AI get `postFinishTimeout` (14 s) to finish, then the results lock in and unfinished
rivals are DNF, ranked behind the finishers by progress (a human who finishes last gets results immediately). Points: 15,12,10,8,6,4,2,1.
Coin bonus for finishing: 60/45/35/25/20/15/10/5. A fallen / stuck kart respawns on the road at its last safe spot (never on a ramp or in a gap; Cinder Peak's gap sends you
70 m back for a run-up) with 2.2 s of invulnerability.
Coins on track (+ finishing bonus) feed the garage economy.

## AI

Follows a racing line (centreline with corner-cutting offset), looks ahead for braking, drifts in long corners,
avoids other karts and hazards, uses items sensibly, recovers when stuck. Three difficulties (speed cap, mistakes,
item aggression, and a chance per approach to simply not notice a geyser / cannon / penguin so hazards now and then catch the AI too) plus gentle rubber-banding
(+-4.5 % speed at 120 m). Each AI has a driver + kart from the roster and slight personality variance. Tuned numbers live in `CFG.ai`:

| | top speed | cornering | mistakes | rubber |
|---|---|---|---|---|
| easy | x0.82 | x0.84 | 0.14 | 0.05 |
| normal | x0.90 | x0.91 | 0.07 | 0.045 |
| hard | x0.98 | x1.00 | 0.02 | 0.035 |

Measured clean lap times (8 AI, items off, laps 2+; `node tools/balance.mjs`), easy / normal / hard: Coconut Cove 41.4 / 37.9 / 34.9 s, Mossy Ruins 49.1 / 45.4 / 41.6,
Lantern Pier 40.1 / 36.7 / 34.6, Cinder Peak 52.4 / 46.9 / 43.0, Glacier Bay 46.8 / 42.6 / 39.6, Wrecker's Reef 52.7 / 48.1 / 44.0. An autopiloted starter-kart
"decent" player (AI normal skill) lands ~1-3rd on easy, ~3-8th (avg 5th) on normal, last on hard; an "expert" one (AI hard skill) wins easy, ~1-3rd on normal, ~3-8th on hard.

## Items (all original)

Item boxes sit in rows across the track and respawn after 3.5 s (karts arriving together at a just-broken box all get one). Roulette (1.2 s) weighted by position
(leaders get defensive items, back markers get strong ones). One held item at a time. A hit grants a short grace period so nobody is chain-stunned
(measured: ~5-8 % of a race spent spun / stunned, ~6 item hits per racer per race). Projectiles and traps ignore karts on another level (the Mossy Ruins bridge crossing is
7 m above the road below) and glide over the Cinder Peak lava gap; the anchor falls from just under the roof inside tunnels.

| id | name | effect |
|---|---|---|
| chili | Chili Turbo | strong boost for 2 s |
| coconut | Coconut Cannon | fast straight projectile, bounces off walls twice, spins out target |
| gull | Homing Gull | seagull that chases the racer ahead |
| crab | Crab Trap | dropped behind; pinches and stops whoever hits it |
| slick | Sunscreen Slick | dropped puddle; long uncontrolled slide |
| bubble | Bubble Shield | blocks one hit, lasts 8 s |
| jelly | Jellyfish Zap | shocks every rival within a radius, shrinking their speed briefly |
| storm | Sandstorm | hits all racers ahead: reduced vision + slower for 4 s |
| triple | Triple Chili | three small boosts |
| anchor | Anchor Drop | targets the leader: a big anchor falls on them after a warning |

Driver abilities (one use per race, see `drivers.js`) run through the same system.

**Implementation (milestone 3):** `src/data/items.js` (data + `rollItem`), `src/items/ItemSystem.js` (`race.items`: boxes, roulette,
held item, entities, hits, abilities), one module per item (`src/items/<id>.js`) and ability (`src/items/abilities/<id>.js`),
`src/items/ai.js` (AI use + box/trap steering), `src/ui/itemHud.js` + `itemIcons.js` (slot, ability button, warnings, sand/ink overlays).
- Events (global bus): `item:pickup {kart, box}`, `item:ready {kart, item}`, `item:use {kart, item, uses}`, `item:hit {target, source, item, type}`,
  `item:block {target, source, item}` (shield ate it), `ability:use {kart, ability}`; all carry `race` and `racer`.
- API: `race.items.giveItem(kart, id, uses?)`, `.useItem(kart)`, `.useAbility(kart)`, `.hit(target, {type, duration}, source, itemId)`,
  `.threatsFor(kart)`, `.describe(kart)`; `kart.heldItem = {id, uses, max}`, `kart.abilityUsed`, `kart.ghosted`.
- Time trial: `mode: 'timetrial'` (or `items: false` in race opts) disables boxes + abilities; the player starts with a 3-use chili.
- Tests: `node tools/itemtest.mjs` (assertions), `node tools/itemshots.mjs` (screenshots), `node tools/itemrace.mjs` (full-race soak).

## Tracks & cups

Six tracks, two cups. Each track def is data: control points (x, y, z, width, bank), theme, laps, item-box rows,
boost pads, ramps, coins, hazards, scenery rules. Lap length 700–1300 m (≈ 35–55 s per lap).

| cup | track id | name | theme | character |
|---|---|---|---|---|
| Sandcastle Cup | coconut_cove | Coconut Cove | beach | easy flowing loop along the shore, pier section, palms |
| Sandcastle Cup | mossy_ruins | Mossy Ruins | jungle | twisty jungle, stone bridge crossing over the track, waterfall |
| Sandcastle Cup | lantern_pier | Lantern Pier | night | boardwalk funfair at night, neon, tight 90° corners, ferris wheel |
| Tempest Cup | cinder_peak | Cinder Peak | volcano | big climbs and drops, lava rivers, jump over a lava gap |
| Tempest Cup | glacier_bay | Glacier Bay | ice | slippery ice sheets, ice cave tunnel, penguins |
| Tempest Cup | wreckers_reef | Wrecker's Reef | reef | through a shipwreck, sunken-treasure caves, long final drift |

Tempest Cup unlocks after a podium in Sandcastle Cup.

Tempest Cup engine features (see headers of `Track.js`, `themes.js`, `track/kit.js`, `track/hazards.js`): per-section surface types
(`ice` low grip, `shallow` water drag + spray) in `CFG.kart.surfaces`; gap sections (the Cinder Peak lava jump; falling respawns well before the
ramp); palette-override section styles + emissive kerbs; `decorate()` updaters, `unlit` builders, `terrain.post` carving; GPU ambient particles;
road-aligned shells for tunnels / hulls; timed hazards via `registerHazard` publishing `race.dangers` for the AI.

## Modes & meta

- **Championship**: pick cup + difficulty; 3 races; points table between races; trophy for 1st–3rd.
- **Quick Race**: any unlocked track, laps, difficulty.
- **Time Trial**: solo, no items (start with 3 chilis), best lap/race saved per track, ghost of best run.
- **Garage**: buy karts and drivers with coins; upgrade speed/accel/handling (4 levels each).
- **Settings**: volumes, quality (Auto / High / Medium / Low), shadows and resolution caps, controls help, reset save.
  Quality presets (`src/core/quality.js`): High = shadows 2048, full resolution, full particles; Medium = shadows 1024, 75 % resolution, 60 % particles;
  Low = no shadows, 60 % resolution, 30 % particles. *Auto* starts at High and drops one level whenever the real frame rate stays under 40 fps for 4 s in a race
  (never raises it again in a session, remembers the level; disabled under automation unless `?aqtest=1`). The shadows / resolution settings are upper limits on top of the preset.
- Save in `localStorage` under `driftwood-gp-save-v1`.

## Input

Keyboard: WASD/arrows steer+throttle+brake, Space/Shift drift, E/Ctrl/Enter use item (hold brake: fire backwards), Q ability, C look back, R reset, Esc/P pause.
A hidden tab / minimised window pauses a live race. Audio is suspended while paused and resumed on every way out of the pause menu.
Gamepad: stick steer, RT/A throttle, LT/B brake, RB/X drift, Y/LB item. Touch: on-screen buttons (auto-accelerate).

## Testing hooks (required)

`window.__game` must exist with:
- `ready: boolean` — true once the title screen (or auto-started race) is interactive.
- `debug.state()` → JSON: `{ screen, race: { phase, time, track, racers: [{ name, isPlayer, position, lap, s, speed, finished, item }] } }`.
- `debug.startQuickRace({ track, laps, difficulty, autopilot })`, `debug.setAutopilot(bool)` (AI drives the player's kart), `debug.simulate(s)`, `debug.skipCountdown()`,
  `debug.placePlayer(s, lat, speed)`, `debug.giveItem/useItem/useAbility`, `debug.flow.*` (the menus' own start functions), `debug.save.*`, `debug.quality.*`, `debug.gpu()`.
- URL params: `?autostart=1&track=<id>&laps=<n>&autopilot=1&difficulty=<easy|normal|hard>` jump straight into a race; `&mute=1`.

`npm test` (`tools/test.mjs`) runs everything in parallel and exits non-zero on failure; see README.md for the list of steps.

Smoke: `node tools/smoke.mjs --query "autostart=1&autopilot=1&track=coconut_cove" --seconds 20 --out <png>`
prints page errors + `debug.state()` and saves a screenshot you can open to check visuals. Use `--shots N` for a sequence.
Write screenshots outside the repo or into `tools/out/` (git-ignored). It uses its own random port.

## Milestones

1. **Core slice** — renderer, track from data, kart physics + drift, chase camera, input, laps, minimal HUD, first track.
2. **Racing** — AI field, countdown, standings, results, minimap, bumps, slipstream, respawn.
3. **Items** — boxes, roulette, all 10 items, driver abilities, hit reactions, particles.
4. **Content** — final kart/driver models, six themed tracks with scenery and hazards.
5. **Meta** — title/menus, championship, quick race, time trial + ghost, garage, save, settings.
6. **Audio & polish** — synth music/sfx/engines, FX, gamepad + touch, performance, balance, QA. *(done: integration pass, `npm test`)*

## Known limits

Not verifiable without a human and real hardware: driving / drift feel, the sound itself (only call sites and state are tested), real frame rates (the Auto quality
fallback is tested with synthetic frame times), and how the difficulty curve suits different players (balance is measured with autopilots at the AI's own skill).
Triangle counts are dominated by instanced scenery (palms, canopies, coral) that is not culled per instance; chunking it was tried and added more draw calls than it saved.

