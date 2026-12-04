# Driftwood GP

An original arcade kart racer for **Windows and Android**, built in **Unity 6 (6000.6.4f1)**: bright tropical tracks, drifting with mini-turbos,
ten items and eight driver abilities, eight racers, six cups (eighteen tracks), unlockable karts and drivers. Everything is generated in code: one generated scene,
and every mesh, texture, shader, UI screen, song and sound effect is built at runtime. There are no art or audio files.

| | | |
|---|---|---|
| ![Racing on Coconut Cove](docs/screenshots/race-coconut-cove.jpg) | ![Boost pad on Glacier Bay](docs/screenshots/race-glacier-bay.jpg) | ![Overclock ability on Cinder Peak](docs/screenshots/race-cinder-peak.jpg) |
| ![Title screen](docs/screenshots/title.jpg) | ![Garage](docs/screenshots/garage.jpg) | ![Quick race track select](docs/screenshots/quick-race.jpg) |

*Screenshots from the Windows build at graphics High. To retake them, see [docs/screenshots/README.md](docs/screenshots/README.md).*

## Requirements

* Unity **6000.6.4f1** with Windows build support (and Android build support + IL2CPP for the APK).
* **Git Bash**, because the helper scripts are bash. `tools/unity.sh` expects the editor in `C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/`;
  set `UNITY_EXE` to use another location.
* **ripgrep** (`rg`).
* Optional: **ImageMagick 7** (screenshot contact sheets and resizing), **Python + Pillow** (`tools/make_icon.py`, `tools/make_ui_font.py`), and
  **Node.js** only for the VS Code Run and Debug entries (their launcher, `tools/run.mjs`, is a plain Node script with no packages).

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
`unity/Assets/Game/Core/LaunchOptions.cs`. Examples: `-autostart -track glacier_bay -autopilot`, `-autostart -trackFile my_track.json` (a
Track Designer JSON file, loaded for that run only), `-screen title`, `-classicGfx`.

## Controls

| | Keyboard | Gamepad | Touch |
|---|---|---|---|
| Steer | arrows / A D | left stick | tilt the phone, arrow buttons (tap / hold), or the steering slider |
| Accelerate | up / W | A or RT | automatic |
| Brake / reverse | down / S | B or LT | brake button |
| Drift (hold, release for a turbo) | Space / Shift | RB or X | drift button |
| Use item (hold brake to fire backwards) | E / Ctrl / Enter | Y or LB | item button |
| Driver ability (once per race) | Q | L3 | ability button |
| Look back / reset kart / pause | C / R / Esc or P | R3 / - / Start | pause button |

Tap drift while steering to hop and slide; the sparks go blue, orange, purple. Release for a mini-turbo. Press throttle just before GO
for a rocket start. Slipstream behind a rival for a small boost. After you cross the finish line, Enter or Esc (A or Start on a pad, the pause
button on touch) skips the wait for the other racers and goes straight to the results.

**Windows:** Alt+Enter or F11 toggles fullscreen; Esc on the title asks to quit (there is also a Quit button).
**Android:** the default is **tilt to steer** when the phone has a motion sensor: hold it landscape and turn it like a wheel. The throttle is automatic,
and on-screen buttons handle drift, item, ability, brake and pause. Phones without a motion sensor get touch arrow buttons. Settings -> Steering picks the
scheme (Auto / Tilt / Buttons / Slider / Keys-pad) and shows that scheme's options:
- **Tilt:** sensitivity, invert, Calibrate (also in the pause menu: the pose you hold becomes straight ahead) and a response curve.
- **Buttons:** tap an arrow for a small correction, hold it to turn harder; "Hold for full turn" sets how long a full turn takes.
- **Slider:** drag the knob left / right, and the further it goes the sharper the turn. Sensitivity sets how far the knob travels, and it has its own response curve.
  **Slider side: Right** puts the slider under the right thumb and mirrors drift / brake / item / ability to the left.

The response curve editor plots input (across) against steering (up). Drag its three points, or pick a preset (Linear, Standard, Progressive: gentle
near the centre and sharp at the edge, or Quick). `-slider` shows the slider on desktop, like `-touch` does for the buttons.
The back button goes back or pauses, the screen stays awake, the sensors run only during races, and switching apps pauses the race and saves.

## Modes

* **Championship** - Sandcastle Cup (Coconut Cove, Mossy Ruins, Lantern Pier), then, after a podium finish, the Tempest Cup (Cinder Peak,
  Glacier Bay, Wrecker's Reef), and after a Tempest podium the Riptide Cup (Dune Dash, Firefly Hollow, Moonlit Marina), then the Maelstrom Cup (Ember Gorge, Frostbite Pass, Kraken Shoals) , the Starlight Cup (Sunset Strand, Temple Tangle, Carnival Quay) and the Postcard Cup (Pocket Putt, a toy-scale mini golf course; Santa Brisa, a Californian mission town and wharf; Redwood Run, under giant sequoias), each opened by a podium in the cup before it. Points 15-12-10-8-6-4-2-1, standings between races, trophy ceremony, cup bonus coins.
* **Quick Race** - any unlocked track, 1-5 laps.
* **Time Trial** - solo, no item boxes, three chilis to spend, best lap / time saved per track, ghost of your best run.
* **Garage** - spend coins on karts (six, each with different speed / acceleration / handling / weight) and drivers (eight, each with an
  ability), and upgrade speed / acceleration / handling (4 levels each).
* **Settings** - item boxes (mystery "?" crates with a roulette, or **Visible**: every box shows the item it holds inside a clear bubble and
  gives exactly that), volumes, graphics quality, shadows, resolution, controls, "Unlock everything", reset save. The save is JSON in
  `Application.persistentDataPath/driftwood-gp-save-v1.json`.

**Driver levels: Novice / Amateur / Pro** (`Assets/Game/Core/Tiers.cs`). The level is one setting of the profile: a new profile is asked once before its first
race, and it can be changed on the mode screen, on the quick-race screen and in Settings. Each level is a ladder that the campaign climbs race by race
(Coconut Cove is the first rung, Wrecker's Reef the last), and the ladders meet end to end:

* *Novice* - for young and first-time players. It starts with every kart at 80 % top speed (the player's too, so corners arrive gently). Rivals lift off early,
  wait up when they are ahead, hold items for 5-11 s, and four times out of five refuse to fire at the player. Hits on the player last 55 % as long, and leaving
  the road costs less. By the last cup, karts run at 90 % and the rivals are a little quicker and bolder, but still spare the player about half the time.
* *Amateur* - rivals go from relaxed to competitive over the campaign; in the second cup their karts have one upgrade level.
* *Pro* - rivals go from competitive to tough, and their karts gain up to two upgrade levels, so the garage upgrades matter.

Cup trophies are kept per level, and the cup prize money is x0.8 / x1 / x1.3. Time trials are not affected. For tests and tools, `-tier novice|amateur|pro`
starts a race on a ladder, and `-difficulty junior|easy|normal|hard` pins one of the fixed AI tunes the ladders are blended from.

**Unlock everything** (Settings -> "Unlock everything" -> On) opens every kart, driver and cup so you can try them all. It is a switch, not a purchase:
coins, owned items and trophies are not touched. Switching it off returns to the real progress, and a kart or driver that was only open because of it goes back to the defaults.

**Graphics** (`Assets/Game/Core/Gfx.cs`): **High** has smooth shading and rounded meshes, procedural surface grain and fine bumps, soft sun highlights
and sky reflections, a cloud layer, rippled reflective water, shadows on karts and props, and, on desktop, ambient occlusion, HDR bloom and tone mapping.
**Medium** drops ambient occlusion and the extra roundness (and post-processing on phones). **Low** is a plain flat-colour look. **Auto** drops
High -> Medium -> Low when the frame rate stays under 40 fps. Phones use a cheaper mobile URP tier: 1024 shadow map, one cascade, render scale capped near 1920 px,
fewer particles, lighter water, and scenery culled in 128 m chunks and by fog distance.

## Track Designer

The **Track Designer** button on the title screen (under Garage and Settings) opens a chat with an AI track designer. Describe a track ("a fast beach loop with one big jump", "make Coconut Cove longer and harder"),
and the designer builds it, checks it with the validator and a simulated AI race, and shows the result as a map on the right. **Test drive** saves it and races one lap on it
(the results screen and the pause menu bring you back to the designer, chat intact), **Save** adds it to Quick Race and Time Trial, **My tracks** opens or deletes saved tracks
or starts from a built-in.

| ![Chatting with the designer about Lighthouse Point](docs/screenshots/designer-chat.jpg) | ![Connect Claude panel, signed in with a Claude subscription](docs/screenshots/designer-connect.jpg) | ![Track Designer button on the title screen](docs/screenshots/designer-mode.jpg) |
|---|---|---|
| ![Racing across the pier on Lighthouse Point](docs/screenshots/designer-race-pier.jpg) | ![Boosting towards the lighthouse on Lighthouse Point](docs/screenshots/designer-race-lighthouse.jpg) | ![Boost pad and jump on the start straight of Lighthouse Point](docs/screenshots/designer-race-start.jpg) |

*Lighthouse Point (`Assets/Game/Designer/Resources/Tracks/lighthouse_point.json`) was made with the designer workflow and ships with the game as an example: a 1,268 m
beach lap with a jump on the start straight, a pier across the lighthouse bay and a left-right-left run home. The chat on the first screenshot is the designer's built-in demo
(`-script "screen:designerDemo"`), not a live session.*

* **Two ways to connect** (the *Connect Claude* panel, and the **Connection** button above the chat to switch):
  * **Your Claude subscription (Windows).** The game runs the Claude Code app installed on the PC in headless mode (`claude -p`, `Assets/Game/Designer/ClaudeCode.cs`), so it uses
    Claude Code's own browser sign-in: no API key. Install Claude Code from claude.com/claude-code; the panel's **Sign in** button runs `claude auth login --claudeai` (the browser opens,
    the game waits and polls `claude auth status`), **Use it** starts chatting. Each designer step is one stateless call (tools switched off in the CLI; the game itself runs the
    submit_track / get_track / list_tracks actions the reply asks for), and a message takes a few calls of 15 s to a couple of minutes each. Your messages and the track data go to
    Anthropic under your account, and **the calls count against your plan's usage limits**. The game never reads Claude Code's stored credentials, never signs you out, and scrubs
    `NODE_OPTIONS`, `ANTHROPIC_API_KEY` and friends from the child's environment so the subscription is what gets used. Model and effort (`opus`, `medium`) are constants in `ClaudeCode.cs`.
  * **Your own Anthropic API key (any platform, including phones).** The designer calls the Claude API directly from the game (`Assets/Game/Designer/ClaudeClient.cs`, plain HTTPS, no
    packages). Everything you type in the chat, and the track data, is sent to Anthropic under your key; nothing goes anywhere else. Make a key at console.anthropic.com and paste it in
    the designer (or set `ANTHROPIC_API_KEY` on desktop). A pasted key is stored on its own in `Application.persistentDataPath/designer-key.txt`, never in the save file, and is
    never shown in full or logged. Model, effort and token limit are constants at the top of `ClaudeClient.cs`.
  * **Phones need an API key**: Android cannot start the Claude Code app, so there the panel offers only the key. The choice is remembered in `designer-backend.txt` next to
    `designer-key.txt` (outside the save file). With nothing chosen the game uses the subscription when Claude Code is signed in, else a key if there is one, else shows the panel.
* **Your tracks** are one JSON file each in `Application.persistentDataPath/tracks/<id>.json` (Windows: `%USERPROFILE%\AppData\LocalLow\Driftwood\Driftwood GP\tracks`); tracks
  shipped with the game live in `Assets/Game/Designer/Resources/Tracks/`. Custom tracks are never part of a cup, and the 18 built-ins cannot be overwritten.
* **The format** (version 1: a filleted-polygon `path` or raw control points, plus sections, pads, ramps, coins, item boxes, hazards, terrain, scenery) is written up in
  `Assets/Game/Designer/Resources/TrackDesignGuide.md`, which is also the designer's system prompt.
* **At the command line:** `bash tools/track.sh validate <track.json>` (parse, validate, AI lap), `export <builtin_id> <out.json>` (a built-in as JSON, to edit), `stats` (the
  validator numbers of every track). In Claude Code the `/track-designer` skill (`.claude/skills/track-designer/`) designs and edits tracks the same way, with the same guide.

While a text field has focus the menus ignore the keyboard (Esc leaves the field first); gamepad and touch navigation work as before. `-screen designer` opens the screen, and
`-script "screen:designerDemo;wait:2;shot:x"` opens it with a canned chat and the sample track, and `screen:designerConnect` shows the connect panel with a pretend signed-in Claude Code (no key, no
network, no real claude process; these use scratch key / choice files).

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
tools/                 the bash scripts above; run.sh / run.mjs (VS Code launcher); make_shortcut.ps1; icon and font generators
branding/              app icon
docs/                  UNITY_PORT.md (architecture, conventions, notes), UNITY_ITEMS.md, DESIGN.md (game design), STYLE.md (visual / UI style guide)
```

## Status

Everything above is covered by the automated checks. What can't be checked automatically is feel: steering and drift response, how the audio
actually sounds, frame rates on real phones, and whether the difficulty curve suits a given player.
