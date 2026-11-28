# Driftwood GP — visual & UI style guide

> **Note:** this document was written for the original Three.js web version, which has been removed (tag `web-version`). The game design still holds; paths under `src/`, `styles/` and the `node tools/*` scripts refer to that version. The Unity equivalents are listed in [UNITY_PORT.md](UNITY_PORT.md).

**Purpose.** Make the game read as a bright, toy-scale arcade racer at a glance: fat-tired open buggies, candy paint, chibi drivers, postcard tropics, and sticker-bold HUD/menus. Use this when changing karts, tracks, FX, lighting, or UI — browser build and Unity port alike.

**Scope.** Graphics and interface only. Physics, economy, and systems stay in `DESIGN.md`.

**North star.** If a still frame is desaturated, zoomed out, or full of tiny detail, it is wrong. If a child can name the vehicle, the place, and the place on the grid from a thumbnail, it is right.

---

## 1. Pillars (non-negotiable)

| Pillar | Meaning | Fail state |
|--------|---------|------------|
| **Toy silhouette** | Vehicles are short, wide, tall-wheeled playthings. Roll cage and tires own the outline. | Long realistic chassis, tiny tires, low sports-car wedge |
| **Candy color** | High-chroma paint, cream/white accents, clear local color. Few muddy mid-greys. | Desaturated PBR, camouflage clutter, brown-on-brown |
| **Big readable shapes** | Forms resolve at 64 px and on a phone HUD. One hero shape per object. | Filigree, thin tubes, noisy normal maps |
| **Soft arcade light** | Warm sun + strong sky fill, soft shadows, no crushed blacks on the car. | Film-noir contrast, pure black tire wells, harsh specular noise |
| **Sticker UI** | Thick ink outlines, paper/cream panels, hard offset shadows, bold type. | Flat Material grey, hairline borders, thin system fonts |
| **Original IP** | Names, faces, liveries, tracks are Driftwood’s own. | Copying another game’s characters, logos, or track layouts |

Everything below is a specialization of these six.

---

## 2. Color system

### 2.1 Brand tokens (DOM + marketing)

Canonical CSS variables live in `styles/ui.css` (`:root`). Do not invent one-off hexes in components when a token exists.

| Token | Hex | Role |
|-------|-----|------|
| `--ink` | `#10243a` | Outlines, primary text, deep UI chrome |
| `--paper` | `#fff7e0` | Panel fill, “sticker paper,” cream secondary paint |
| `--sun` | `#ffd60a` | Highlights, coins, primary CTAs, hub caps |
| `--coral` | `#ff5a4f` | Danger, alerts, rival accents, cancel |
| `--sea` | `#16b8d9` | Links, player-positive, water echo, secondary CTAs |

**Rule.** UI fills are cream or saturated solids. Text on cream is ink. Text on saturated fills is white or ink (pick for WCAG-ish contrast; prefer white on coral/sea, ink on sun/paper).

### 2.2 World palette (3D)

| Surface | Target feel | Notes |
|---------|-------------|--------|
| Sky | Clear warm cyan → soft horizon cream | No grey overcast default |
| Water shallow | Bright turquoise glass | High chroma; foam is white, not grey |
| Water deep | Strong blue, still saturated | Avoid navy-black |
| Sand | Warm cream / light tan | Highlight toward paper; shadow toward soft peach, not brown mud |
| Foliage | Punchy mid-green + yellow-green light leaves | Dark olive only in deep shadow |
| Asphalt / wood | Desaturate *slightly* so vehicles pop | Track is stage, not hero |
| Props | 1–2 local colors + ink edge cue | Umbrella stripes, hut thatch, buoy bands |

### 2.3 Vehicle palette rules

Each kart uses three fields (`src/data/karts.js`):

- **primary** — body tub (candy solid; HSV saturation typically ≥ 0.65)
- **secondary** — fenders, stripes, seats, cream/white/pastel companion
- **accent** — dark trim, grille, small metal bits (deep, not muddy)

**Do**

- Pair a hot primary with a cream or white secondary (orange + cream, cyan + white, lime + butter).
- Keep accent dark enough to outline openings and vents.
- Reuse brand hues across roster so the garage feels like one product line.

**Don’t**

- Primary and secondary both dark.
- Metallic flake / camouflage / 6+ color liveries on one body.
- Near-black as primary (reads as silhouette hole).

### 2.4 Saturation floor

In a mid-distance chase shot of a vehicle on sand:

- Body paint should still read as *named color* (orange, not “taupe”).
- Sand and sky must not share the vehicle’s hue family.
- If the frame looks brown-grey, raise vehicle chroma or sky fill before adding detail.

---

## 3. Vehicles (3D)

**Owners:** `src/kart/model/bodies.js`, `wheels.js`, `kartModel.js`, `src/data/karts.js`.

### 3.1 Proportion bible (open buggy = reference body)

All open-wheel / buggy-like bodies should feel like **scaled-up toys**, not scaled-down cars.

| Measure | Target (kart space) | Intent |
|---------|---------------------|--------|
| Tire radius `R` | ~0.40–0.44 | Balloon tires dominate height |
| Tire width `W` | ~0.36–0.40 | Fat contact; “donut” read |
| Half-track `tx` | ~0.78–0.85 | Wide stance, stable toy |
| Wheelbase `zf − zr` | ~1.35–1.50 | Short tub, not long ladder frame |
| Body tub height | Low shell; cage is the tall feature | Eyes go to cage + driver |
| Driver scale | ~1.0–1.15 | Driver readable above waist line |
| Tire diameter vs body length | Tires ≈ 25–35% of body length | Classic dune-toy ratio |

Other bodies (truck, rocket, crab, rover) may exaggerate one axis but must keep **fat tires + short readable mass + clear cockpit**.

### 3.2 Silhouette checklist (buggy family)

Build order of visual importance:

1. **Four fat tires** — first thing you see  
2. **Roll cage** — continuous tubular loop, chrome or light metal, thick enough to read at distance  
3. **Rounded tub / shell** — single fiberglass-like volume, not a stack of crates  
4. **Fender blisters** — curved covers that hug each tire (gaps small, no floating boards)  
5. **Rear deck + chunky engine** — toy motor, not a realistic block  
6. **Nose / lights / mouth** — round lamps, simple grille; friendly face optional but welcome  
7. **Exhausts / spare tire / decals** — garnish only  

**Avoid:** long hoods, flush aero, tiny side mirrors, photo-real suspension arms, thin roll hoops.

### 3.3 Wheels

- Deep, chunky knobs (fewer lugs, larger `lugH`) over fine tire tread.
- Optional **whitewall / cream ring** on beach-facing bodies.
- Hub / cap in **secondary or sun**, high contrast to rubber.
- Rubber is dark but not pure black (`~#1a1a22`–`#2a2a33` range after shading).
- Shared wheel geometry may vary by body via `wheelStyle()`; keep construction vocabulary identical (lathe tire + hub + lugs).

### 3.4 Materials (arcade candy, not showroom PBR)

`makeMaterials()` in `kartModel.js` — target ranges:

| Part | roughness | metalness | Notes |
|------|-----------|-----------|--------|
| Body paint | 0.22–0.32 | 0.06–0.12 | Gloss toy plastic; soft specular blob OK |
| Chrome / cage | 0.12–0.20 | 0.85–1.0 | Bright tubes; env intensity higher than body |
| Rubber | 0.85–0.95 | 0 | Matte; knobs carry form |
| Glass | low rough + opacity | low | Clear goggles / tiny screens only |
| Lights | emissive on | — | Daytime glow still readable |

**Lighting response.** Prefer hemisphere fill so paint doesn’t die in shadow. Hard black under-fenders = too realistic; lift ambient on vehicles if needed.

### 3.5 Vertex color & mesh density

- Vertex colors only (current pipeline). Shade with `shade` / `lighten` helpers for cheap AO and rim.
- Few large primitives beat many tiny bevels.
- No baked contact shadows into the mesh (breaks reuse and feels dirty).
- Keep triangle counts modest; silhouette > subdivision.

### 3.6 Consistency across the garage

- Same ground origin, forward +Z, scale language so swapping karts doesn’t change camera feel.
- Primary always = largest painted mass.
- Unlockable bodies can be wild (rocket, crab) but must still pass the thumbnail test.

---

## 4. Drivers / characters

**Owners:** `src/kart/model/driver.js`, `src/data/drivers.js`.

### 4.1 Proportions

- **Chibi-leaning:** head ~1.3–1.5× current “realistic kart” head scale relative to torso.
- Short legs, clear seated hip, upright torso.
- Hands large enough to read on the wheel.
- Helmet / hat is a **character logo** — exaggerate silhouette (cap brim, antenna, bun, diving globe).

### 4.2 Color

- Outfit contrasts with kart primary (don’t camouflage the driver into the tub).
- Skin tones stay natural; saturation lives in clothes and lids.
- Goggles / visors get a bright specular or light glass tint.

### 4.3 Readability

- From chase cam, you should identify the driver by hat + outfit color without the nameplate.
- No tiny facial decals that vanish at race distance; eyes/mouth are simple and bold if present.

---

## 5. World & track art

**Owners:** `src/track/themes.js`, `themes/*`, `scenery.js`, `kit.js`, `geo.js`.

### 5.1 Stage, not sim

Tracks are **holiday postcards you drive through**. Landmarks must be oversized and color-blocked (lighthouse, pier, tiki, shark rock, waterfall).

- Prefer a few hero props over dense clutter.
- Silhouette props against sky (tall palms, arches, cliffs).
- Keep racing line visually clear: lighter sand/asphalt ribbon, darker runoff.

### 5.2 Beach theme defaults (reference theme)

| Element | Direction |
|---------|-----------|
| Sky | Bright cyan dome; warm horizon; optional soft clouds as big simple shapes |
| Fog | Light, distant; never milky over the player kart |
| Sun | Warm key; shadows soft (PCF); shadow strength moderate |
| Hemi / fill | Strong cool or sky-colored fill so candy paint holds |
| Water | Turquoise shallow → saturated deep; animated but not stormy |
| Shore foam | White, chunky, readable bands |
| Vegetation | Palm crowns as big clusters; trunks simple cylinders |
| Buildings | Stucco cream, wood, thatch — paper & sun tokens echoed in 3D |

### 5.3 Other themes

Jungle, night, volcano, ice, reef should **re-hue** the same toy language, not switch to realism:

- Night: deep blue sky, warm lamps, neon accents — still candy, not cyberpunk grit.
- Volcano: orange bloom, black rock with **colored** veins, not grey ash soup.
- Ice: pastel blues + white; keep vehicle chroma high so they don’t vanish.

### 5.4 Trackside UI-in-world

- Chevrons, barriers, start arches: thick, saturated, ink-edged where possible.
- Avoid photoreal billboards with paragraphs of text.

---

## 6. Lighting, camera, frame

### 6.1 Lighting recipe

1. Hemisphere or ambient sky fill (high)  
2. Single warm directional sun (medium–high) with soft shadows  
3. Optional weak bounce / hemisphere ground color toward sand cream  
4. No multi-lamp cinematic rigs on the default beach  

**Exposure.** Prefer slightly bright “morning postcard” over moody underexposure. Vehicles must not need a flashlight.

### 6.2 Renderer

- sRGB output / correct color space.
- Mild tone mapping if used; avoid crushing highlights on chrome into white noise.
- Transparent UI over canvas; don’t bake HUD into the 3D scene.

### 6.3 Chase camera

- Slightly elevated, medium FOV, kart large in frame (roughly **⅓–½ of screen height** for the vehicle cluster).
- Horizon visible; sky color is part of the brand.
- Avoid bumper-cam realism and extreme cinematic dutch angles in default race play.
- Keep look-ahead gentle so fat tires and cage stay on-screen in turns.

### 6.4 Still-frame test

Pause a race mid-corner and ask:

1. Can I name the kart color in one word?  
2. Can I see the cage and four tires?  
3. Does the background feel like a place I want to be?  
4. Is the HUD readable without squinting?  

Any “no” → style bug.

---

## 7. FX & juice

**Owners:** `src/fx/`, drift/exhaust hooks in race/kart code.

| FX | Style |
|----|--------|
| Sand roostertail | Chunk soft particles, cream/tan, readable arcs |
| Drift smoke | Soft puffs, light grey/cream — not diesel black |
| Water spray | Cyan-white droplets, brief |
| Boost / mini-turbo | Warm sun-yellow streaks, short and loud in color |
| Item hits | Big shaped flashes, icon-colored, not subtle decals |
| Exhaust | Soft idle puff; boost adds chroma, not fire realism |

**Rule.** FX support readability of *speed and state*; they never hide the vehicle silhouette for long.

---

## 8. UI / HUD / menus

**Owners:** `styles/ui.css`, `styles/menus.css`, `styles/items.css`, `src/ui/**`.

### 8.1 Personality

Menus and HUD are **die-cut stickers on a postcard**:

- Thick **ink** outlines (3–4 px feel at desktop; scale up on mobile).
- **Hard drop shadows** (offset 4–6 px, no huge soft blur).
- Rounded rectangles and pills; occasional slight **tilt** (±2–4°) on cards for playfulness.
- Bouncy press/pop animations (scale 0.95 → 1.05), short (150–250 ms).
- No glassmorphic blur stacks, no hairline Material borders.

### 8.2 Typography

- Display / UI: **Baloo 2** (or equivalent rounded bold) already wired as `--font`.
- Race-critical numbers (lap, place, timer): extra bold, high contrast, generous tracking if needed.
- Avoid long paragraphs on interactive screens; blurb length stays scannable.
- Title case for buttons; don’t shout in full caps unless a single short badge (“GO!”, “NEW”).

### 8.3 HUD layout (in-race)

| Element | Treatment |
|---------|-----------|
| Position (1st…) | Largest numeral; sun or paper badge with ink edge |
| Lap / timer | Secondary badge; always legible on bright sand and dark caves |
| Minimap | Simple ribbon colors; player dot uses brand orange/sea; rivals distinct hues |
| Item slot | Big rounded tile; icon is chunky silhouette (see item icons) |
| Speed / boost | Optional; if present, bold bar or number — no tiny analog gauges |
| Touch controls | Large hit targets; translucent paper/ink; never obstruct center third |

**Safe margins.** Keep core HUD inside a 5–8% margin from screen edges; account for notches on mobile.

### 8.4 Menus & meta

- Full-screen scenes use a warm gradient or soft vignette echoing sky/sand — not flat grey.
- Primary CTA = sun fill + ink text or ink outline.
- Destructive = coral.
- Selection rings / focus: sea or sun glow, 2–3 px, high contrast.
- Cards for karts/drivers: show **colors and silhouette**, not stat spreadsheets first.
- Results screen: celebration chroma (sun bursts, confetti in brand colors); rank list still ink-on-paper clear.

### 8.5 Icons

- Item icons (`src/ui/itemIcons.js`, `styles/items.css`): flat or soft-shaded, **thick outline**, one metaphor per item.
- Prefer 64×64 authoring mindset even if drawn in SVG/code.
- No photoreal item renders.
- Locked content: greyed paper + simple lock badge, still on-brand (not OS default lock).

### 8.6 Motion & feedback

- Button hover: lift shadow + 1 px translate or scale.
- Confirm: quick pop + optional sun flash.
- Pause: dim 3D view with a warm translucent scrim (not pure black 0.8).
- Countdown 3-2-1-GO: huge centered numerals, sun/coral/sea sequence, sticker shadow.

### 8.7 Accessibility (style-aware)

- Never rely on color alone for place or item type — pair with shape/number.
- Minimum contrast: ink on paper, white on coral/sea.
- Hit targets ≥ ~48 CSS px on touch.
- Motion: respect reduced-motion where easy (shorter pops); never gate play on animation.

### 8.8 Do / Don’t (UI)

**Do:** cream panels, ink outlines, sun CTAs, playful tilt, big item tile, Baloo-style type.  
**Don’t:** thin grey dividers, neon cyber grids, skeuomorphic metal brushes, tiny footer links as primary nav, translucent white-on-white text.

---

## 9. Audio–visual coupling (light touch)

Style includes *when* things flash:

- Drift spark / sand intensity scales with slip, not randomly.
- Item pickup = short sun flash on the slot + juicy pop SFX.
- Wrong-way / hazard = coral pulse, not subtle grey tooltip.

(Keep SFX design elsewhere; here only the visual side.)

---

## 10. Implementation map

| Concern | Primary files |
|---------|----------------|
| Kart proportions & meshes | `src/kart/model/bodies.js`, `wheels.js`, `util.js` |
| Materials | `src/kart/kartModel.js` (`makeMaterials`) |
| Kart colors | `src/data/karts.js` |
| Drivers | `src/kart/model/driver.js`, `src/data/drivers.js` |
| Theme / sky / fog / water | `src/track/themes.js`, `src/track/themes/*` |
| Scenery kits | `src/track/scenery.js`, `kit.js` |
| Camera | `src/kart/ChaseCamera.js` |
| Renderer setup | `src/main.js` |
| HUD | `src/ui/hud.js`, `itemHud.js`, `minimap.js`, `styles/ui.css` |
| Menus | `src/ui/menus/*`, `styles/menus.css` |
| Items look | `src/ui/itemIcons.js`, `styles/items.css` |
| Unity parity | Port materials, palette, and HUD tokens to match this doc — see `UNITY_PORT.md` |

When Unity and web disagree, **this guide wins** on look; file a port gap rather than “fixing” the web toward drab.

---

## 11. Production workflow

### 11.1 Changing a kart

1. Adjust `LAYOUTS` proportions before sculpting decoration.  
2. Rebuild silhouette (tub → fenders → cage → engine → garnish).  
3. Tune `wheelStyle` for that body.  
4. Set primary/secondary/accent in data.  
5. Still-frame test at chase distance and garage card size.  
6. Check shadows and chrome under beach sun.

### 11.2 Changing UI

1. Use tokens from `:root`.  
2. Match outline + hard shadow recipe.  
3. Verify on a bright sand screenshot and a dark pause scrim.  
4. Touch: full-size hit areas in `touch.js` / menus CSS.

### 11.3 New theme

1. Re-hue sky/fog/water/terrain first.  
2. Place 3–5 hero props.  
3. Verify all six roster karts still “pop” on the new ground color.  
4. Adjust fog distance before adding post-process.

### 11.4 Reference discipline

- Collect **internal** screenshots (garage, chase, results) as the regression set.  
- External inspiration is fine for *mood*; do not clone distinctive characters, UI layouts, or track maps from other products.  
- Prefer tuning procedural code over shipping large unique textures (keeps web and Unity aligned).

---

## 12. Acceptance checklist

Ship a look change only if most boxes pass:

**Vehicle**

- [ ] Fat tires and cage read at half resolution  
- [ ] Short wide stance; no long-hood silhouette  
- [ ] Candy primary + cream/white secondary  
- [ ] Gloss paint; chrome cage pops  
- [ ] Driver hat/outfit identifiable  

**World**

- [ ] Sky and water are postcard-bright  
- [ ] Sand is cream-warm, not mud  
- [ ] Fog doesn’t grey out the player  
- [ ] Hero landmarks readable  

**UI**

- [ ] Ink outline + paper/sun/coral/sea tokens only  
- [ ] Hard shadow sticker feel  
- [ ] Place, lap, item slot readable on sand and in shadow  
- [ ] Primary CTA is obvious within 1 second  

**Frame**

- [ ] Kart fills a generous portion of the chase view  
- [ ] Thumbnail / marketing crop still shows buggy identity  

---

## 13. Anti-patterns (fix on sight)

- Realistic tire sidewalls with microscopic branding  
- Matte rubber-black body paint  
- Low-poly “tech demo grey” under lighting  
- Cinematic color grade that crushes orange to brown  
- HUD fonts smaller than body copy  
- Soft 24 px blur shadows that turn panels into fog  
- Copying another title’s character designs, logos, or famous track beats  
- Adding detail density when the real fix is **proportion or saturation**

---

## 14. One-line summary

**Fat-tired toy buggies, candy paint, chibi pilots, turquoise postcards, and sticker UI — bold, warm, and readable at a glance.**
