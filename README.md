# Driftwood GP

An original arcade kart racer for the browser: bright tropical tracks, drifting with mini-turbos, ten items and eight driver
abilities, eight racers, two cups, unlockable karts and drivers. Plain ES modules + [Three.js](https://threejs.org), **no build step**,
no binary assets (every model, texture, song and sound effect is generated in code).

| | | |
|---|---|---|
| ![Racing on Coconut Cove](docs/screenshots/race-coconut-cove.jpg) | ![Boost pad on Glacier Bay](docs/screenshots/race-glacier-bay.jpg) | ![Overclock ability on Cinder Peak](docs/screenshots/race-cinder-peak.jpg) |
| ![Title screen](docs/screenshots/title.jpg) | ![Garage](docs/screenshots/garage.jpg) | ![Quick race track select](docs/screenshots/quick-race.jpg) |

*Screenshots from the Unity port (Windows build, graphics High). To refresh them, see [docs/screenshots/README.md](docs/screenshots/README.md).*

## Run it

```
npm install          # three + playwright-core (the latter only for the test tools)
npm start            # http://localhost:5173
```

Any static file server works too (the import map in `index.html` points at `node_modules/three`).
URL flags: `?mute=1` (silent), `?quality=low` (no antialiasing, pixel ratio 1), `?autostart=1&track=<id>&laps=<n>&difficulty=<easy|normal|hard>&autopilot=1`
(jump straight into a race), `?screen=<name>` (open a menu screen), `?nocredit=1` (races don't touch the save).

## Controls

| | Keyboard | Gamepad | Touch |
|---|---|---|---|
| Steer | arrows / A D | left stick | arrow buttons |
| Accelerate | up / W | A or RT | automatic |
| Brake / reverse | down / S | B or LT | brake button |
| Drift (hold, release for a turbo) | Space / Shift | RB or X | drift button |
| Use item (hold brake to fire backwards) | E / Ctrl / Enter | Y or LB | item button |
| Driver ability (once per race) | Q | L3 | ability button |
| Look back / reset kart / pause | C / R / Esc or P | R3 / - / Start | pause button |

Tap drift while steering to hop and slide; the sparks go blue, orange, purple - release for a mini-turbo. Press throttle just before GO
for a rocket start. Slipstream behind a rival for a small boost.

## Modes

* **Championship** - Sandcastle Cup (Coconut Cove, Mossy Ruins, Lantern Pier) then, after a podium finish, the Tempest Cup (Cinder Peak,
  Glacier Bay, Wrecker's Reef). Easy / Normal / Hard (the Unity port has driver levels instead: Novice / Amateur / Pro, see below). Points 15-12-10-8-6-4-2-1, standings between races, trophy ceremony, cup bonus coins.
* **Quick Race** - any unlocked track, 1-5 laps, any difficulty.
* **Time Trial** - solo, no item boxes, three chilis to spend, best lap / time saved per track, ghost of your best run.
* **Garage** - spend coins on karts (six, each with different speed / acceleration / handling / weight) and drivers (eight, each with an
  ability), and upgrade speed / acceleration / handling (4 levels each).
* **Settings** - volumes, graphics quality (**Auto** / High / Medium / Low; Auto lowers the level by itself when the frame rate stays
  under ~40 fps for several seconds), shadows, resolution, controls reference, reset save. Progress lives in `localStorage` (`driftwood-gp-save-v1`).

## Tests

```
npm test             # everything, headless, ~4 minutes on a 12+ core machine; exits non-zero on failure
npm run test:fast    # skips the full championships and the per-track mode matrix (~2 minutes)
node tools/test.mjs --list | --only quality,robust | --skip perf | --jobs 4
```

Needs Chrome or Edge installed (driven through `playwright-core`, software GL). Frame rate in headless GL means nothing, so the checks
are about behaviour, draw-call / triangle budgets and resource counts. Logs: `tools/out/test-logs/<step>.log`.

| step | covers |
|---|---|
| `trackcheck`, `terrain`, `respawn` | item boxes / coins on the road and the right level, respawn spots on every track (static, then driven), gap respawns, spline sanity, terrain never above the road |
| `smoke`, `items` | boots without console errors; every item and ability |
| `balance` | AI lap times easy > normal > hard on all six tracks, every AI finishes, field results |
| `perf` | draw-call / triangle budgets per track and for the menu backdrop |
| `xitems` | items x track features (lava gap, bridge crossing, tunnel anchor) |
| `quality` | presets scale cost, Auto fallback, settings show Auto |
| `robust` | pause / resume / restart / quit in every race phase, resize, hidden tab, huge frame gaps, finishing airborne / with an item / last, DNF, 10x restarts per track without GPU growth |
| `cup-*`, `modes-*` | full championships on each difficulty through the real menus; time trial (ghost, 3 chilis), quick races of 1 and 5 laps on every track |
| `quick`, `timetrial`, `garage`, `settings-save`, `resolution`, `gamepad`, `touch`, `mouse-audio`, `menus`, `leak` | the menu / save / input flows |

Other tools in `tools/` (all print page errors and exit non-zero on them):

* `node tools/balance.mjs [--tracks a,b] [--pilot normal|hard] [--seeds n]` - lap times by difficulty and the finishing spread of an autopiloted player.
* `node tools/perf.mjs --menu` - draw calls / triangles along every track.
* `node tools/trackinfo.mjs <track>` - lap length, corners, features, plan-view plot. `node tools/trackcheck.mjs [track]`.
* `node tools/racecheck.mjs --track <id>` - full AI races: finish times, respawns, wall hits, stuck karts.
* `node tools/smoke.mjs --query "autostart=1&track=glacier_bay" --seconds 10 --out shot.png` - screenshot of a race.
* `node tools/e2e.mjs tools/scen/<scenario>.mjs [--width 1280 --height 720]` - scripted scenarios (see the header of `tools/e2e.mjs` for the helper API);
  `tools/scen/hudshots.mjs` and `shots.mjs` take review screenshots into `tools/out/` (git-ignored); `tools/sheet.mjs` / `tools/crop.mjs` build contact sheets and zoomed crops of them.

In the page, `window.__game.debug` offers `state()`, `startQuickRace()`, `flow.*` (menus' own start functions), `simulate(seconds)`,
`skipCountdown()`, `setAutopilot()`, `placePlayer(s, lat, speed)`, `giveItem()/useItem()/useAbility()`, `quality.*`, `save.*`, `gpu()`.

## Unity port (Windows + Android)

`unity/` holds a complete port of the game to **Unity 6 (6000.6.4f1)**: the same six tracks, karts, drivers, items, abilities, menus, save schema and tuning numbers as the web
version (which is its reference and spec), plus tilt steering and touch controls for Android. Everything is code-driven (one generated scene; meshes, UI and audio are built at
runtime; no art or audio files). Architecture, coordinate conventions and the notes of every agent: [docs/UNITY_PORT.md](docs/UNITY_PORT.md); items: [docs/UNITY_ITEMS.md](docs/UNITY_ITEMS.md).

**Requirements:** Unity 6000.6.4f1 with the Windows build support module (and Android + IL2CPP for the APK); Git Bash, because the helper scripts are bash and call
`tools/unity.sh` (it expects the editor in `C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/`, override with `UNITY_EXE`); ripgrep (`rg`).

**Open / run in the editor:** open the `unity/` folder in Unity Hub (the first import compiles everything), open `Assets/Scenes/Main.unity`, press Play.
`bash tools/unity.sh run DriftwoodGP.Editor.ProjectSetup.Run` regenerates the URP assets, quality tiers, UI font, PanelSettings and the scene (idempotent; builds run it first).
Only one Unity instance can open the project at a time.

**Build** (batch mode; add `-development` for profiler counters in the stats lines):

```
bash tools/unity.sh run DriftwoodGP.Editor.Build.Windows     # unity/Builds/Windows/DriftwoodGP.exe
bash tools/unity.sh run DriftwoodGP.Editor.Build.Android     # unity/Builds/Android/DriftwoodGP.apk (IL2CPP, ARM64, Vulkan with GLES3 fallback, landscape)
adb install -r unity/Builds/Android/DriftwoodGP.apk          # USB debugging on; the app is "Driftwood GP" (com.driftwood.gp)
```

**Unity-only additions** (the web game does not have them):

* **Driver levels: Novice / Amateur / Pro** (`Assets/Game/Core/Tiers.cs`) replace the per-race difficulty choice. The level is one setting of the profile: a new
  profile is asked once before its first race, and it can be changed on the mode screen, on the quick-race screen and in Settings. Each level is a ladder that the
  campaign climbs race by race (Coconut Cove is the first rung, Wrecker's Reef the last), and the ladders meet end to end:
  * *Novice* - for young and first-time players. Starts with every kart at 80 % top speed (the player's too, so corners arrive gently), rivals that lift off early, wait
    up when they are ahead, hold items for 5-11 s and four times out of five refuse to fire at the player; hits on the player last 55 % as long and leaving the road costs
    less. By the last cup: karts at 90 %, rivals just below the old Easy, sparing the player about half the time.
  * *Amateur* - from the old Easy to the old Normal; in the second cup the rivals' karts have one upgrade level.
  * *Pro* - from the old Normal to the old Hard, and the rivals' karts gain up to two upgrade levels, so the garage upgrades matter.

  Cup trophies are kept per level and the cup prize money is x0.8 / x1 / x1.3. Saves stay interchangeable with the web game: the levels record under its `easy` /
  `normal` / `hard` keys, so trophies won before the levels existed carry over (Easy and Junior -> Novice, Normal -> Amateur, Hard -> Pro). Time trials are not affected.
  The plain level names (`junior`, `easy`, `normal`, `hard`) still exist for tests and tools (`-difficulty`); `-tier novice|amateur|pro` starts a race on a ladder.
  `TierTests` and `JuniorTests` check the numbers.
* **Unlock everything** (Settings -> "Unlock everything" -> On): every kart, driver and cup is open so you can try them all. It is a switch, not a purchase: coins, owned items
  and trophies are not touched, and switching it off returns to the real progress (a kart or driver that was only open because of it is put back to the defaults).
  Stored as `settings.unlockAll`; `UnlockAllTests` checks it.
* **Enhanced look** (`Assets/Game/Core/Gfx.cs`; still no art assets): smooth shading and rounder meshes instead of flat facets, procedural surface grain and fine bumps on
  every lit surface, soft sun highlights and sky reflections, a cloud layer drawn by the sky shader, rippled reflective water, shadows on karts and props, and on desktop
  ambient occlusion, HDR bloom and tone mapping. Graphics **High** has all of it, **Medium** drops ambient occlusion and the extra roundness (and post-processing on
  phones), **Low** is the plain flat-colour look at the old cost. `-classicGfx` starts the game with the web look for comparisons.

**Controls:** the table above applies to keyboard and gamepad. Windows: Alt+Enter or F11 toggle fullscreen; Esc on the title asks to quit (there is also a Quit button).
Android: the default is **tilt to steer** when the phone has a motion sensor (hold it landscape and turn it like a wheel; the throttle is automatic; on-screen buttons for drift,
item, ability, brake and pause), otherwise touch arrow buttons. Settings -> Controls: scheme (Auto / Tilt / Touch buttons / Keys-pad), tilt sensitivity, invert and Calibrate
(Calibrate is also in the pause menu: the pose you hold becomes straight ahead). The back button goes back / pauses, the screen stays awake and the sensors run only during races,
and switching apps pauses the race and saves. Graphics **Auto** drops High -> Medium -> Low when the frame rate stays under 40 fps; phones use a cheaper mobile URP tier
(1024 shadow map, one cascade, render scale capped near 1920 px, fewer particles, lighter water, scenery culled in 128 m chunks and by fog distance).

**Tests** - one command for everything:

```
bash tools/unity_test.sh                 # compile + EditMode + PlayMode + Windows build + player smoke runs; exit code 0 only if all of it passes
bash tools/unity_test.sh --no-build      # reuse the existing Windows build (--skip-play / --skip-smoke trim it further)
bash tools/unity.sh test editmode|playmode [filter]  &&  bash tools/testsummary.sh editmode|playmode
bash tools/shots.sh -autostart -track glacier_bay -autopilot -seconds 20 -shotCount 3 -shots unity/Shots/x -quitAfter   # editor screenshots; options: unity/Assets/Game/Core/LaunchOptions.cs
bash tools/smoke_player.sh               # run the built Windows player and fail on any error log
```

The suites mirror the `npm test` steps above: EditMode covers the headless sim (tracks, karts, items, save, tilt maths, the trackcheck / respawn / items-x-track-feature checks and AI lap-time
parity with the web game on all six tracks with and without items); PlayMode drives the real scene through the menus (championships on every difficulty, time trial and quick races on every
track, pause / quit / finish edge cases, resource-leak counts, tilt end to end, app pause, Auto quality, desktop quit).

## Project layout

```
index.html, styles/        canvas + DOM UI (#ui), import map
src/main.js                boot, renderer, Game (screens, race lifecycle, pause, quality), window.__game
src/config.js              every tuning constant (physics, race rules, AI difficulty, camera)
src/core/                  input, audio (+ audio/synth, tunes, music), save, quality, events, math
src/data/                  karts, drivers, items, cups, tracks/<id>.js
src/track/                 Track (spline, queries, meshes), scenery, themes/<theme>.js, hazards, kit, glow
src/kart/                  Kart physics, kart models, chase camera
src/ai/AIDriver.js         racing line, drifting, avoidance, rubber-banding
src/items/                 ItemSystem + one module per item (items/<id>.js) and ability (items/abilities/<id>.js), AI item logic
src/race/                  Race (racers, laps, positions, results), Ghost
src/ui/                    HUD, item HUD, minimap, touch, menus/ (title, tracks, garage, championship, settings, results, backdrop...)
tools/                     test runner and the scripts above
docs/DESIGN.md             design + architecture reference
```

## Adding a track

1. Create `src/data/tracks/<id>.js` (copy `coconut_cove.js`; the schema is documented at the top of `src/track/Track.js`): control points
   `[x, y, z, width, bank]`, `theme`, `laps`, `sections` (piers, bridges, ice / shallow surfaces, gaps), `boostPads`, `ramps`, `coins`,
   `itemBoxes` rows, `hazards`, `terrain`, `scenery`.
2. Register it in `src/data/tracks/index.js` (the `TRACKS` map and the `TRACK_LIST` entry) and, to put it in a cup, in `src/data/cups.js`.
3. If it needs a new look, add `src/track/themes/<theme>.js` (it calls `registerTheme`) and one import line in `src/track/themes/index.js`.
4. Run `node tools/trackinfo.mjs <id>` (plan view + corner list), `node tools/trackcheck.mjs <id>`, then `node tools/balance.mjs --tracks <id>`
   and `node tools/perf.mjs --tracks <id>`. Keep lap times 35-55 s and peak draw calls under ~200.

## Adding an item

1. Data: add an entry to `ITEMS` in `src/data/items.js` (name, description, `weights` per race position, `uses`, `ai` hints).
2. Behaviour: `src/items/<id>.js` exporting `{ id, use(sys, kart, ctx), held() }`; `sys` is the `ItemSystem` (`sys.add(entity)`, `sys.hit(target, spec, source, id)`,
   helpers for rivals and the track). Projectiles, traps and homing birds are ready-made classes (`projectile.js`, `trap.js`, `homing.js`).
   Register the module in `src/items/registry.js`.
3. Art: a 3D model in `src/items/models.js`, a HUD icon in `src/ui/itemIcons.js`, a hit message in `src/ui/itemHud.js`, a sound in `src/core/audio/synth.js`.
4. Add a case to `tools/itemtests.js`; `node tools/itemtest.mjs <name>` runs it. Driver abilities work the same way (`abilities/`, `ABILITIES`, `drivers.js`).

## Status

Everything above is covered by the automated checks. What cannot be checked headlessly is feel: steering / drift response, how the audio
actually sounds, real frame rates, and whether the difficulty curve suits a given player. See the notes in `docs/DESIGN.md`.
