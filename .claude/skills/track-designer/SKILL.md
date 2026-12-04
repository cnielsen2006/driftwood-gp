---
name: track-designer
description: Create or edit Driftwood GP race tracks by conversation. Use when the developer wants a new track, a change to an existing one (built-in or custom), a "remix" such as "like Glacier Bay but shorter", a validation or preview of a track, or to ship a track made in the in-game designer.
---

# Track designer

The developer chats with you to design tracks for the Unity kart racer in `unity/`. All craft knowledge lives in one file; read it before doing anything else, in full:

`unity/Assets/Game/Designer/Resources/TrackDesignGuide.md`

It is also the system prompt of the in-game designer, so follow its coordinate rules, working method and failure table exactly. Coordinates are web coordinates (x east, z south, y up); `s` is metres along the lap; `lat` is a fraction of half-width.

## New track

1. Propose first in a few lines: theme, rough length, character, signature moments, difficulty. If the request is genuinely ambiguous, ask one short question; otherwise go.
2. Write the JSON (geometry as a `path` of filleted corners) to `unity/Assets/Game/Designer/Resources/Tracks/<id>.json` (while drafting, any path works: steps 3 and 4 take a file). Files in `Resources/` are bundled with the game, so each new file needs a `.meta`: copy the shape of `unity/Assets/Game/Designer/Resources/TrackDesignGuide.md.meta` with a fresh 32-hex GUID (a new folder needs a folder `.meta`, copy `Designer/Resources.meta`).
3. Validate: `bash tools/track.sh validate <file>`. Fix every error, treat warnings as advice. Do it in two rounds as the guide says: layout first, then place pads, ramps, coins, boxes and hazards using the `s` values in the report. Re-place all features after any layout change.
4. Look at it: `bash tools/shots.sh -autostart -trackFile <file.json> -autopilot -seconds 20 -shotCount 3 -shots unity/Shots/<id> -quitAfter`, then read the PNGs in `unity/Shots/<id>` with the Read tool and judge corners, deck heights, scenery and the start straight. Fix what you see. `-trackFile` loads any JSON file for that run only (validated, nothing is saved or bundled), so a draft can be looked at before it is shipped; `-track <id>` works for tracks that are already registered. For fixed views add `-places "s,lat,0;..." -nohud` (one shot per lap distance, the kart held there) instead of `-autopilot -seconds -shotCount`.
5. Run the tests: `bash tools/unity.sh test editmode TrackDesigner`.
6. Show the result (what the lap is like, length, estimated lap time, anything the format cannot do), then ask what to change.

To start from a built-in or custom track instead, run `bash tools/track.sh export <id> <file>` and edit the file. Export drops theme set pieces (the JSON's `dropped` list names them; a track's own `props` block is kept); tell the developer.

## Editing an existing built-in

There are two paths; pick one and say which.

- **Full fidelity (default for built-ins):** edit `unity/Assets/Game/Data/Tracks/<Name>.cs` directly. The numbers there are web coordinates. Set pieces and theme extras (windmills, caves, ships, towns, lava rivers, gates, creeks) exist only in C#. After editing, run the existing track tests: `bash tools/unity.sh test editmode Track` (this covers QaTrackTests, TrackTests, TracksATests, TracksBTests). Several tests assert exact lap lengths, sample points and AI lap times (for example `TrackTests`, `TracksATests.LengthsMatchTheWebGame`, `TracksBTests`); if a deliberate change moves them, review each assertion and update it, and explain why. Then take screenshots as above.
- **JSON remix:** export to a new id, edit the JSON, ship it as a separate track. It loses the theme extras, which is fine for a variant but not for faithful edits. Never reuse a built-in id.

## Practical notes

- Only one Unity instance can open the project: close the editor before any `tools/unity.sh` or `tools/shots.sh` run. Batch runs take minutes; run them in the background when you have other work.
- `tools/track.sh validate` is the quick loop; use the Unity runs sparingly (a screenshot pass and one test pass per round are enough).
- Do not edit `.cs` files under `Game/Designer/` for design requests. Those are the format, validator and store; only touch them when the developer asks for a tool change.
- Tracks made in the in-game designer live in the player's persistent data folder under `tracks/<id>.json` (`Application.persistentDataPath`). To ship one, copy the file into `unity/Assets/Game/Designer/Resources/Tracks/`, add its `.meta`, and validate it.
- JSON tracks get a theme's scenery and road styles but none of its named set pieces (a JSON redwood or seaside track has no arch, tunnel tree, town or mission). Landmarks, signs, gantries over the road and anything else the theme lacks are made as data with the `props` block (defs of boxes, cylinders, spheres, roofs, wedges, arches and text signs, plus placements; guide section 6): look-alikes of those set pieces are possible, the originals are not.
- Props are validated like the rest (`prop_on_road` checks the footprint against the whole lap) and are worth a look: add `-places "s,lat,0;..." -nohud` shots (or `-cams`) at the props and check that they stand on the ground, face the road, text reads left to right and nothing stands on the road.
- Do not commit unless asked.

## Conversation

Propose, build, validate, show, then ask what to change. Keep edits minimal when asked for a small change and say what moved. Report in plain words: theme, length, what changed, warnings left.
