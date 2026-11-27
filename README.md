# Driftwood GP

An original arcade kart racer for the browser: bright tropical tracks, drifting with mini-turbos, ten items and eight driver
abilities, eight racers, two cups, unlockable karts and drivers. Plain ES modules + [Three.js](https://threejs.org), **no build step**,
no binary assets (every model, texture, song and sound effect is generated in code).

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
  Glacier Bay, Wrecker's Reef). Easy / Normal / Hard. Points 15-12-10-8-6-4-2-1, standings between races, trophy ceremony, cup bonus coins.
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
