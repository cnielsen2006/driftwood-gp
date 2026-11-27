# Driftwood GP - items and driver abilities in the Unity port (as built)

Faithful port of `src/data/items.js`, `src/items/**`, `src/ui/itemHud.js`, `src/ui/itemIcons.js`, `styles/items.css` (same constants, same hit rules).
Spec: the 37 assertions of `tools/itemtests.js` are ported one to one in `Assets/Tests/EditMode/ItemsTests.cs`.

## Layout

| File | Content |
|---|---|
| `Game/Data/Items.cs` | `ItemData`: the 10 items (`ItemDef`: weights per position, uses, AI hints), 8 abilities (`AbilityInfo`), `ItemData.Roll` (position-weighted roulette with context rerolls) |
| `Game/Items/ItemSystem.cs` | **sim**: boxes, roulette, held items, `UseItem` / `UseAbility` / `Hit`, entity list, threats, rivals, debug / state JSON. Plain C#, headless |
| `Game/Items/ItemUse.cs` | what each item / ability does when used (the per-id modules of the web) |
| `Game/Items/ItemEntities.cs` | sim entities: `ProjectileEntity`, `TrapEntity` (crab / slick), `HomerEntity` (gull / parrot), `AnchorEntity`, `WaveEntity`, rings / domes / bolts / timers / swirls ... |
| `Game/Items/ItemAI.cs` | `ItemAI : IItemAI` - item / ability decisions, box seeking, trap avoidance, blind weaving |
| `Game/Items/ItemViews.cs`, `ItemModels.cs`, `ItemTextures.cs`, `TintOpacity.cs` | **view**: `ItemSystemView` (crates, entity visuals, held item, bubble, aura, squash, FX bridge), procedural models (`Mesher.Web()`), textures |
| `Game/Items/ItemScenarios.cs` | scripted scenarios for screenshot runs (`-itemScenario`, `-giveItem`, `-useItemAt`, `-useAbilityAt`) |
| `Game/UI/ItemHud.cs`, `ItemIcons.cs` | `ItemHudModule : IHudModule` (slot, roulette, ability button, warning, messages, sand / ink overlays); vector icons via Painter2D |

## How it plugs in

* `Race.ItemSystemFactory` is registered automatically (`ItemSystem.Register()`, also called by `[RuntimeInitializeOnLoadMethod]` / `[InitializeOnLoadMethod]`).
  `Race` always creates the system when a factory exists; the system decides what is enabled (`enabled` / `abilitiesEnabled` are false in time trial
  or when `RaceOptions.items == false`; time trial gives the player a 3-use chili).
* `ItemSystem.Of(race)` returns the concrete system (`race.items` is the `IItemSystem` interface). Per-kart state: `sys.S(kart)`.
* Sim / view split: `ItemSystem` implements `IRaceEntityView` only as a shim: `Attach` builds `ItemSystemView` (a headless race never does). Particles from the sim go through
  `IItemFx` (null headless; bridged to `ParticleFx`), camera shake through `sys.cameraShake`.
* The HUD module is added to `Game.hud` by `ItemSystemView` the first time it sees the HUD (`ItemHudModule.Install`) - no edit of `Game` needed.
* Audio: all sounds go through `Race.Sfx(kart, name, volume)` (-> `GameAudio.Sfx`) and `GameAudio.Sfx("item_roll", ...)`.
* Cosmetic randomness uses `Fx.Rand()` and only runs when a view exists; gameplay randomness that the web takes from `Math.random` uses the race-seeded `sys.simRng`,
  so headless races are deterministic per seed.

## Events (global bus, `EvData`: race, kart / target, racer, ...)

`item:pickup` {kart, extra = ItemBoxState}  -  `item:ready` {kart, item}  -  `item:use` {kart, item, n = uses left}  -  `item:hit` {target, kart, sourceKart, item, type}
-  `item:block` {target, sourceKart, item}  -  `ability:use` {kart, name = item = ability id}. Ink cloud reports `item:hit` with type `ink`; the magnet reports type `steal` with `name` = stolen item.

## Coordinates (see UNITY_PORT.md)

Everything in the sim is Unity space (heading grows to the right). Raw angles from the web are mirrored where they matter (hot-pie fan, the coconut wall test).
Models are built with `Mesher.Web()` and web node transforms go through `Web.Pos` / `Web.Rot`.

## Tests and tools

* `bash tools/unity.sh test editmode` then `bash tools/testsummary.sh` - `ItemsTests` (37 web assertions), `ItemsRaceTests` (9 full 3-lap races: easy / normal / hard x 3 seeds -
  all finish, nobody stuck, AI use items, every item and ability used, player spun / stunned share ~6 %; allocation probe; determinism), `ItemsModelTests`.
* `bash tools/itemshots_unity.sh [scenario ...]` -> `unity/Shots/items/<scenario>/item-N.png`, to compare with `node tools/itemshots.mjs` (`tools/out/item-*.png`).
* Debug hooks: `DebugHooks.GiveItem(id, racerIndex = -1)`, `UseItem(racerIndex)`, `UseAbility(abilityId, racerIndex)`; `DebugHooks.State()` carries `race.items` (summary JSON) and a JSON `extra` per racer.
