# Driftwood GP

An original arcade kart racer for **Windows and Android**, built in **Unity 6 (6000.6.4f1)**: bright tropical tracks, drifting with mini-turbos,
ten items and eight driver abilities, eight racers, two cups, unlockable karts and drivers. Everything is generated in code: one generated scene,
and every mesh, texture, shader, UI screen, song and sound effect is built at runtime. There are no art or audio files.

| | | |
|---|---|---|
| ![Racing on Coconut Cove](docs/screenshots/race-coconut-cove.jpg) | ![Boost pad on Glacier Bay](docs/screenshots/race-glacier-bay.jpg) | ![Overclock ability on Cinder Peak](docs/screenshots/race-cinder-peak.jpg) |
| ![Title screen](docs/screenshots/title.jpg) | ![Garage](docs/screenshots/garage.jpg) | ![Quick race track select](docs/screenshots/quick-race.jpg) |

*Screenshots from the Windows build at graphics High. To retake them, see [docs/screenshots/README.md](docs/screenshots/README.md).*

> The game started as a Three.js browser game, which was the reference the Unity port was built against. That version has been removed
> from this repository; the last commit that has it is tagged `web-version` (`git checkout web-version`).

## Requirements

* Unity **6000.6.4f1** with Windows build support (and Android build support + IL2CPP for the APK).
* **Git Bash**, because the helper scripts are bash. `tools/unity.sh` expects the editor in `C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/`;
  set `UNITY_EXE` to use another location.
* **ripgrep** (`rg`).
* Optional: Node.js + `npm install` (only for `tools/sheet.mjs` / `tools/crop.mjs`, which build contact sheets of screenshots with headless Chrome or Edge),
  Python + Pillow (`tools/make_icon.py`, `tools/make_ui_font.py`).

## Run it

**In the editor:** open the `unity/` folder in Unity Hub (the first import compiles everything), open `Assets/Scenes/Main.unity`, press Play.
`bash tools/unity.sh run DriftwoodGP.Editor.ProjectSetup.Run` regenerates the URP assets, quality tiers, UI font, PanelSettings and the scene
(it is idempotent, and builds run it first). Only one Unity instance can open the project at a time, so close the editor before running the batch-mode scripts below.

**Build** (batch mode; add `-development` for profiler counters in the stats lines):

```
bash tools/unity.sh run DriftwoodGP.Editor.Build.Windows     # unity/Builds/Windows/DriftwoodGP.exe
bash tools/unity.sh run DriftwoodGP.Editor.Build.Android     # unity/Builds/Android/DriftwoodGP.apk (IL2CPP, ARM64, Vulkan with GLES3 fallback, landscape)
adb install -r unity/Builds/Android/DriftwoodGP.apk          # USB debugging on; the app is "Driftwood GP" (com.driftwood.gp)
```

`bash tools/run.sh windows | android-device | android-emulator` builds only when the sources changed, then starts the game. VS Code has the same three
entries in Run and Debug (`.vscode/launch.json`). `tools/make_shortcut.ps1` puts a desktop shortcut to the Windows build on the desktop.

Command-line options for the player and for editor runs (jump straight into a race, screenshots, scripted menu runs and more) are listed at the top of
`unity/Assets/Game/Core/LaunchOptions.cs`. Examples: `-autostart -track glacier_bay -autopilot`, `-screen title`, `-classicGfx`.

## Controls

| | Keyboard | Gamepad | Touch |
|---|---|---|---|
| Steer | arrows / A D | left stick | tilt the phone, or arrow buttons |
| Accelerate | up / W | A or RT | automatic |
| Brake / reverse | down / S | B or LT | brake button |
| Drift (hold, release for a turbo) | Space / Shift | RB or X | drift button |
| Use item (hold brake to fire backwards) | E / Ctrl / Enter | Y or LB | item button |
| Driver ability (once per race) | Q | L3 | ability button |
| Look back / reset kart / pause | C / R / Esc or P | R3 / - / Start | pause button |

Tap drift while steering to hop and slide; the sparks go blue, orange, purple. Release for a mini-turbo. Press throttle just before GO
for a rocket start. Slipstream behind a rival for a small boost.

**Windows:** Alt+Enter or F11 toggles fullscreen; Esc on the title asks to quit (there is also a Quit button).
**Android:** the default is **tilt to steer** when the phone has a motion sensor: hold it landscape and turn it like a wheel. The throttle is automatic,
and on-screen buttons handle drift, item, ability, brake and pause. Phones without a motion sensor get touch arrow buttons. Settings -> Controls has the
scheme (Auto / Tilt / Touch buttons / Keys-pad), tilt sensitivity, invert and Calibrate (also in the pause menu: the pose you hold becomes straight ahead).
The back button goes back or pauses, the screen stays awake, the sensors run only during races, and switching apps pauses the race and saves.

## Modes

* **Championship** - Sandcastle Cup (Coconut Cove, Mossy Ruins, Lantern Pier), then, after a podium finish, the Tempest Cup (Cinder Peak,
  Glacier Bay, Wrecker's Reef). Points 15-12-10-8-6-4-2-1, standings between races, trophy ceremony, cup bonus coins.
* **Quick Race** - any unlocked track, 1-5 laps.
* **Time Trial** - solo, no item boxes, three chilis to spend, best lap / time saved per track, ghost of your best run.
* **Garage** - spend coins on karts (six, each with different speed / acceleration / handling / weight) and drivers (eight, each with an
  ability), and upgrade speed / acceleration / handling (4 levels each).
* **Settings** - volumes, graphics quality, shadows, resolution, controls, "Unlock everything", reset save. The save is JSON in
  `Application.persistentDataPath/driftwood-gp-save-v1.json`.

**Driver levels: Novice / Amateur / Pro** (`Assets/Game/Core/Tiers.cs`). The level is one setting of the profile: a new profile is asked once before its first
race, and it can be changed on the mode screen, on the quick-race screen and in Settings. Each level is a ladder that the campaign climbs race by race
(Coconut Cove is the first rung, Wrecker's Reef the last), and the ladders meet end to end:

* *Novice* - for young and first-time players. It starts with every kart at 80 % top speed (the player's too, so corners arrive gently). Rivals lift off early,
  wait up when they are ahead, hold items for 5-11 s, and four times out of five refuse to fire at the player. Hits on the player last 55 % as long, and leaving
  the road costs less. By the last cup, karts run at 90 % and rivals are just below Easy, sparing the player about half the time.
* *Amateur* - from Easy to Normal; in the second cup the rivals' karts have one upgrade level.
* *Pro* - from Normal to Hard, and the rivals' karts gain up to two upgrade levels, so the garage upgrades matter.

Cup trophies are kept per level, and the cup prize money is x0.8 / x1 / x1.3. Time trials are not affected. The plain level names (`junior`, `easy`, `normal`, `hard`)
still exist for tests and tools (`-difficulty`); `-tier novice|amateur|pro` starts a race on a ladder.

**Unlock everything** (Settings -> "Unlock everything" -> On) opens every kart, driver and cup so you can try them all. It is a switch, not a purchase:
coins, owned items and trophies are not touched. Switching it off returns to the real progress, and a kart or driver that was only open because of it goes back to the defaults.

**Graphics** (`Assets/Game/Core/Gfx.cs`): **High** has smooth shading and rounded meshes, procedural surface grain and fine bumps, soft sun highlights
and sky reflections, a cloud layer, rippled reflective water, shadows on karts and props, and, on desktop, ambient occlusion, HDR bloom and tone mapping.
**Medium** drops ambient occlusion and the extra roundness (and post-processing on phones). **Low** is a plain flat-colour look. **Auto** drops
High -> Medium -> Low when the frame rate stays under 40 fps. Phones use a cheaper mobile URP tier: 1024 shadow map, one cascade, render scale capped near 1920 px,
fewer particles, lighter water, and scenery culled in 128 m chunks and by fog distance.

## Tests

One command for everything:

```
bash tools/unity_test.sh                 # compile + EditMode + PlayMode + Windows build + player smoke runs; exit code 0 only if all of it passes
bash tools/unity_test.sh --no-build      # reuse the existing Windows build (--skip-play / --skip-smoke trim it further)
bash tools/unity.sh test editmode|playmode [filter]  &&  bash tools/testsummary.sh editmode|playmode
bash tools/shots.sh -autostart -track glacier_bay -autopilot -seconds 20 -shotCount 3 -shots unity/Shots/x -quitAfter   # editor screenshots
bash tools/smoke_player.sh               # run the built Windows player and fail on any error log
bash tools/itemshots_unity.sh [scenario] # screenshots of every item / ability scenario
```

**EditMode** covers the headless simulation: tracks, karts, items, save, tilt maths, item-box / coin / respawn placement on every track, items against track features,
and AI lap times on all six tracks with and without items. **PlayMode** drives the real scene through the menus: championships on every level, time trial and quick
races on every track, pause / quit / finish edge cases, resource-leak counts, tilt end to end, app pause, Auto quality, and desktop quit.

## Project layout

```
unity/Assets/
  Scenes/Main.unity    the one scene (generated by Editor/ProjectSetup.cs)
  Settings/            URP assets + renderers, PanelSettings, quality tiers (generated)
  Shaders/             hand-written URP HLSL: vertex-colour lit, unlit, particles, water / lava, sky
  Game/                Core (bootstrap, game state, config, save, quality, input + tilt, launch options), Data (karts, drivers, items, cups, tracks),
                       Track (spline, meshes, scenery, themes, hazards), Kart (sim, view, chase camera), AI, Items, Race, Fx, UI (HUD, menus)
  KartModels/          procedural kart and driver models
  Audio/               the synth: sound effects and music rendered in code
  Editor/              project setup, builds, batch-mode play runs and screenshot runs
  Tests/               EditMode + PlayMode suites
tools/                 the bash scripts above; run.sh / run.mjs (VS Code launcher); sheet.mjs / crop.mjs (screenshot contact sheets); icon and font generators
branding/              app icon
docs/                  UNITY_PORT.md (architecture, conventions, notes), UNITY_ITEMS.md, DESIGN.md (game design), STYLE.md (visual / UI style guide)
```

## Status

Everything above is covered by the automated checks. What can't be checked automatically is feel: steering and drift response, how the audio
actually sounds, frame rates on real phones, and whether the difficulty curve suits a given player.
