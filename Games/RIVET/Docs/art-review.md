# RIVET: Art Direction Review, build v0.2.6 (Act 1)

Author: art director agent. Date: 2026-10-11. Review only: nothing in the game, spec or schedule was changed.
Dates come from `rivet/schedule.md`, which the Rivet project manager thread owns. Where this review proposes a
window, that's a suggestion for the PM to slot in, not a schedule change.

## What this review is based on

- **Read in the repo:** `LevelLighting.cs`, `LevelEffects.cs`, `Backdrop.cs`, `LevelBuilder.cs`, `RivetGame.cs`
  (materials, lights, signs, camera, event handling), `Cutscenes.cs`, `RivetUI.cs`, the URP assets
  (`PC_RPAsset`, `PC_Renderer`), `CHANGELOG.md`, spec v1.5 section 10, model sheet v3.1, Level Flow Review v1.0.
- **Looked at:** the stills in spec v1.5. The cutscene stills (pp. 19-20) are Unity captures. **The level stills
  (pp. 13-18, 22-23) are still the browser prototype**: old orange-eyed Rivet, monospace HUD, "Sound: on (M)".
- **Not done:** live captures of v0.2.6 gameplay. Computer use wasn't on for this device yet. Any item below
  marked **[code]** comes from reading the code and settings, not from seeing it on screen. The first thing to
  do next time is capture each level at 1280x720 and re-check the [code] items against those shots.

Tags: **[code]** = checked in code/settings · **[still]** = seen in a spec still · **[judgement]** = art call.

---

## The short version

The warehouse has the right ingredients: near-black ambient, skylight shafts with motes, swaying lamps, glowing
acid, a good palette. But it reads as **lit objects floating in front of a painted backdrop**, not as a dark
room that light falls into. Three things cause most of that, and all three are cheap:

1. **No light casts shadows.** Not the skylights, the lamps, or Rivet's core. [code]
2. **Light has nothing to land on.** The layer behind the play plane is unlit vertex colour, so lamps and
   skylights never pool on a wall. [code]
3. **No colour grade.** The level volume is bloom + vignette + Neutral tonemapping only. [code]

Fix those first (items 1-3). Most of the "production value" gap closes before any new art is made.

---

## Priorities: impact vs effort

Effort: **S** = under half a day, **M** = 1-3 days, **L** = a week or more. Impact is how much the player
notices. "Window" is where the item fits the current schedule:

- **M0 (by Sun Oct 18):** only what the review must-fixes need, plus zero-risk tweaks.
- **Alpha (to Nov 22):** lighting and look foundations, so Act 2 is built on them, not retrofitted.
- **Beta (to Dec 13):** new art, VFX and materials. Art must be final by M3.
- **Polish (Dec 13 to Jan 3):** value tuning only. No new assets after the M3 freeze.

| # | Suggestion | Impact | Effort | Window |
|---|---|---|---|---|
| 1 | Turn on shadows for skylights, lamps and Rivet's core | High | S | Alpha (first week) |
| 2 | A lit back wall behind the play plane | High | M | Alpha |
| 3 | Colour grade and tonemapping in the level volume | High | S | Alpha (first week) |
| 4 | Sign plates and readability (incl. the 4 new review signs) | High | S | **M0** |
| 5 | Skylight beams: window cookie, noise breakup, floor pool | High | S-M | Alpha |
| 6 | Atmospheric depth: haze between the parallax layers | Med-High | S | Alpha |
| 7 | Missing gameplay VFX (landing, collapse, death, checkpoint, unlock) | High | M | Beta |
| 8 | Rivet's read: rim light and silhouette against the dark | High | S | Alpha |
| 9 | Surface materials: normal/roughness maps, grime, rust variation | Med-High | M-L | Beta |
| 10 | Level identity: each level gets one colour/light signature | Medium | M | Beta |
| 11 | Orb presentation and collect-to-HUD flight | Medium | S | Beta |
| 12 | Backdrop detail and silhouette variety | Medium | M | Beta |
| 13 | Cutscene sets: material, lighting and framing pass | Medium | M | Beta |
| 14 | UI/HUD polish: frames, hierarchy, fonts | Medium | S-M | Beta, tune in Polish |
| 15 | Docs: re-capture the spec's level stills | Low (players) / High (team) | S | With build v0.3.0 |

Recommended order inside each window follows the table.

---

## 1. Shadows are off everywhere [code] · High impact · S

- **What:** every light is created in code (`LevelLighting.BuildSkylights`, `BuildLamps`, `BuildAcidGlow`,
  `RivetGame.PointLight`, `Cutscenes.AddLight`) and none sets `Light.shadows`. Unity's default is
  `LightShadows.None`. The URP asset supports additional-light shadows (2048 atlas, soft shadows on), so nothing
  is using it.
- **Why it hurts:** with no shadows, Rivet has no contact shadow on the floor, catwalks don't throw grating
  shadows, and skylight shafts don't get cut by girders. Contact shadows are the single strongest cue that a
  character is standing *in* a place.
- **Fix:**
  - Skylight spots: `shadows = Soft`, `shadowStrength = 0.85`, shadow resolution tier High. These matter most.
  - Hanging lamps: `Soft`, strength 0.7, Medium tier. They sway, so the shadows move too, which is free motion.
  - Rivet's core light: **no** shadows (it sits inside him). Instead, give Rivet a soft blob contact shadow
    (a dark additive-inverse quad on the floor, alpha 0.5, shrinking with height).
  - Acid glow, orb glow, beacons, hook glow: leave off (too many, too small to matter).
  - Gameplay lights sit at z ≤ -1.0 (brief gotcha), in front of the front caps. Shadows will mostly fall on the
    top faces and on the back wall from item 2. Check depth/normal bias after enabling (start 0.5 / 0.4) for
    acne on the extruded concrete.
- **Cost check:** Forward+ with ~3-6 shadowed lights per screen is fine on PC. Cap shadowed lights per level at 8.

## 2. A lit back wall [code] · High impact · M

- **What:** behind the play plane there's only the parallax backdrop, which is
  `Particles/Unlit` with vertex colours (`Backdrop.Mat()`), plus a camera-locked sky quad. Unlit means no game
  light ever touches it.
- **Why it hurts:** lamps and skylights have nowhere to pool, so the darkness reads as "empty" rather than
  "dark room". In a dark-warehouse look the art is mostly *the light on the back wall*.
- **Fix:** add one **lit** layer between the play plane and the far backdrop:
  - A tiling concrete/brick wall at z ≈ +2.5, using `URP/Lit` with the existing concrete texture tinted down
    to about 0.35 value, plus a normal map (item 9).
  - Break it up every 6-10 m: a pilaster, a roller-door frame, a pipe run, a stencilled bay number
    ("BAY 03"). Use the Props kit or simple extrusions.
  - The lamps and skylights from item 1 then throw visible pools and shadows onto it.
  - Keep the far layers unlit as they are; they become the "through the broken windows" depth.
- Vertical levels (8-10) get the same wall: shaft concrete with floor slabs every 320 px.

## 3. Colour grade and tonemapping [code] · High impact · S

- **What:** `LevelLighting.BuildPostProcessing` sets Bloom (threshold 0.9, intensity 1.1, scatter 0.7),
  Vignette (0.38) and Tonemapping Neutral. Nothing else. (`DefaultVolumeProfile.asset` is the template default
  and isn't the look.)
- **Fix:** start values, to be tuned on captures:
  - **Tonemapping ACES** (or keep Neutral and add a LUT). ACES gives the crushed, filmic shadows this look wants.
  - **Split Toning:** shadows a cold teal-grey (around #2A3A3C, balance -30), highlights a warm sodium amber
    (around #C89A5A). This is the classic industrial-decay split and ties the green skylight to the amber lamps.
  - **Shadows/Midtones/Highlights:** lift shadows very slightly toward green-cyan so near-black isn't dead black;
    keep the crush below about 2% value.
  - **Color Adjustments:** saturation -10, contrast +12. Acid green, hazard yellow and Rivet's eye then pop
    because everything else is slightly desaturated.
  - **Film Grain:** Thin1, intensity 0.18, response 0.8. Hides banding in the dark gradients and adds grit.
  - **Bloom:** threshold 1.0, add a dirt texture (subtle smudge) at intensity 1-2 for "dirty lens" in the
    skylights.
  - Optional: Chromatic Aberration 0.05 only at screen edges. Skip if it softens signs.
- Keep these in a single `VolumeProfile` asset rather than code, so they can be tuned in the Editor without a
  rebuild. Per-level overrides for item 10 then sit on top.

## 4. Signs: readability and presentation [code] · High impact · S · **M0**

The Level Flow Review asks the art director to check the new signs' readability. That's this week's only
art must-do.

- **What:** signs are legacy `TextMesh` in amber (0.78, 0.68, 0.32) floating at z 0.75 with no backing. Legacy
  TextMesh uses the font's bitmap material, so edges go soft or jagged at distance and it doesn't sit in the
  world.
- **Fix for M0 (small):**
  - Switch signs to **TextMeshPro (3D, SDF)** with the Stardos Stencil asset already built in `RivetUI`.
  - Put each sign on a **plate**: dark steel (≈ #1A1C1F) with a 6 px hazard-stripe top edge, 24 px padding,
    bolted corners. The text then reads as a painted warning panel, not a HUD label.
  - Minimum cap height **28 px at 1280x720**. Text value at least 4.5:1 against the plate.
  - Give the plate a faint emissive edge (or a small wall-lamp above it) so it's legible in the 84% darkness
    without relying on a nearby light.
  - Check the four new review signs at these spots: L2 (900, 180), L3 (900, 300), L4 (6380, 250),
    L10 (400, 410). The Level 10 sign is the longest (two clauses); break it into two lines:
    "X / SHIFT: LATCH ON" / "SPACE IS NOW DOUBLE JUMP".
  - Icons over words where possible (▲, ▲▲, ◀▶) and keep each sign to one idea.
- Deliverable for M0: a capture of each of the four signs in place, posted for sign-off.

## 5. Skylight beams [code] · High impact · S-M

- **What:** each beam is an additive trapezoid with a smooth gradient texture, alpha 0.09 (0.16 broken), plus a
  spot light and motes. It's clean, but the shaft is too smooth to read as light through grime.
- **Fix:**
  - **Spot light cookie** of a window grid (4x5 panes, two missing for "broken" windows). Additional-light
    cookies are already enabled (2048). This projects pane shapes onto the floor and back wall. High payoff.
  - **Beam texture:** multiply the gradient by a slow-scrolling noise (UV scroll 0.01-0.02/s) and a few
    vertical streaks from the mullions, so the shaft has structure.
  - **Floor pool:** a soft additive ellipse where each shaft meets the floor (the light has to land somewhere).
  - Motes: brighter and slightly larger in the top third, add 10% that catch the light as tiny glints.
  - Keep the cloud dimming; it's a good touch.

## 6. Atmospheric depth [code] · Med-High impact · S

- `RenderSettings.fog = false` and the parallax layers are flat colours at 0.6 dim. Depth is only parallax.
- **Fix:** a cheap depth haze, not real fog:
  - A thin alpha quad between the mid and far layers, cold green-grey (#1D2624) at alpha 0.35, so the far wall
    sits *behind air*.
  - Near the floor in acid levels (3-7), a low green ground haze band (alpha 0.15) that brightens near acid.
  - Optional later: URP fog in the cutscenes only, where the camera moves in depth.

## 7. Missing gameplay VFX [code] · High impact · M · Beta

What exists is good (orb burst, acid bubbles and steam, barrel drips, lift drips, bay field and arcs, exit
shimmer, teleport). But several key moments only shake the camera or fade to black:

| Event (in `HandleEvents`) | Today | Add |
|---|---|---|
| `Land` / `HardLand` | sound, shake 6 | dust puff at contact; hard land adds a ring of grit and a brief floor crack decal |
| `CatwalkCollapse` | sound, shake 5 | falling grating chunks, rust flakes, a dust plume |
| `Die` (fall) | fade to black | short spark scatter + eye-light blink out before the fade |
| `AcidDeath` | sizzle, fade | green splash, steam burst, Rivet's light flickers out under the surface |
| `Checkpoint` | arpeggio, lantern turns on | ignition flash, embers rising, lantern light ramps up over 0.3 s instead of snapping |
| `SkillUnlocked` | banner, shake 4 | expanding ring in the power's colour around Rivet, eye flares to purpose green for 1 s |
| `Bonk` / `ChainBonk` | sound | 4-6 small sparks at the hit point |
| `DoubleJump` | chirp | a faint downward ring under Rivet |
| Rolling at speed | nothing | occasional sparks on steel/catwalk, dust on concrete; speed-based |

All of these fit the existing `LevelEffects.Burst` / `Particles` helpers and need no new systems.

## 8. Rivet's read against the dark [judgement] · High impact · S

- Rivet is a brushed-steel ball in an 84%-dark room lit mostly by his own eye. Steel reflects its surroundings;
  with near-black surroundings he risks reading as a dark disc with a light in it.
- **Fix:**
  - A camera-attached **rim light** (cool, 0.4-0.6 intensity, from upper back-left) that only affects Rivet's
    layer, giving him a crisp silhouette edge.
  - A small **reflection probe** (or a custom cubemap with soft warm/cool blobs) so the steel has something to
    reflect. Brushed steel with nothing to reflect looks like grey plastic.
  - Make sure the hazard band is the brightest non-emissive value on him, so his rotation reads when rolling.

## 9. Surface materials [code] · Med-High impact · M-L · Beta

- All gameplay materials are flat colours on `URP/Lit` (`RivetGame.MakeMaterials`). Only concrete has a
  texture (512x512 albedo, no normal map).
- **Fix, in order of payoff:**
  1. Concrete: add a **normal map** and a roughness variation. With lights now grazing the surfaces (items 1-2)
     this is where it shows most.
  2. A **grime/edge-wear** pass: darken the bottom 30% of terrain fronts, add drip stains under lips. Can be
     done with a second UV or vertex colour in `LevelBuilder.Extrude`, no new textures needed.
  3. Rust and steel: a shared tiling rust mask so catwalks and gantries aren't one flat colour.
  4. Crates: wood grain + stencilled labels (spec mentions "DANGER / DO NOT OPEN" in the intro; reuse it).
  5. Safety paint: break the yellow lip with gaps and wear, not a continuous stripe.

## 10. Level identity [judgement] · Medium impact · M · Beta

Ten levels share one light recipe. Give each a signature so screenshots are recognisable:

- L1 Loading Floor: one big warm loading-dock door light from the right edge.
- L2 Abandoned Warehouse: the most skylights; cold and quiet.
- L3 Freight Lifts: amber beacons as the main light; strong vertical cable silhouettes.
- L4 Chemical Vats: green up-light from the vats onto the back wall.
- L5 Acid Hall: the acid is the key light; everything above it lit from below.
- L6 Sinking Lifts: red beacons dominate when lifts sink.
- L7 Rotting Gantries: rust-orange lamps, more dust.
- L8-10 Tower: light from above getting brighter as you climb, ending in near-daylight at L10 to set up the
  rooftop cutscene.

The Level Flow Review also notes L5-7 reuse the same grey-box skeleton; this lighting variety helps even
if the layout changes are cut.

## 11. Orbs [code] · Medium impact · S · Beta

- Add a slow bob (±4 px, 2 s) and a spin on the orb mesh; stagger phases.
- On collect, send a small spark flying to the HUD wallet icon (0.35 s ease-in) and pulse the icon on arrival.
  `ui.PulseWallet()` already exists; this connects the world to the HUD.

## 12. Backdrop detail [code] · Medium impact · M · Beta

- The far wall repeats every 260 px and the racks every 520 px, flat rectangles. With item 6's haze this already
  improves.
- Add 3-4 silhouette breakers per screen: a gantry crane, a large vent fan (slowly turning), hanging hooks, a
  fallen beam. Vary rack heights. In vertical levels, vary the window rows (some boarded, some lit).

## 13. Cutscene sets [still] · Medium impact · M · Beta

From the Unity stills on spec pp. 19-20:

- **Intro shots 1-3:** the crate, beam and floor are untextured flat grey/brown; the room has no walls. Add the
  back wall from item 2 and the concrete material. Shot 2's falling beam needs dust and splinters at impact.
- **Intro shot 4 (eye wakes):** strong. The blue rays work. The straw reads green-cyan under the blue light;
  warm it slightly so it doesn't read as debris glass.
- **Rooftop shots:** the city is good silhouette work. Add a haze gradient between building layers (depth) and a
  few distant lit windows or fires so the city isn't uniformly dead.
- **Rooftop shot 3:** the green ring is a flat opaque band and overpowers Rivet. Make it additive, thinner, with
  a falloff, and let it expand and fade.
- Cutscene lights need shadows too (item 1).

## 14. UI and HUD [still / code] · Medium impact · S-M

- The fonts (Stardos Stencil display, Special Elite body) are right. Keep them.
- The level-select grid is plain boxes: add a thin hazard-stripe header bar and a steel-plate panel texture.
- HUD: put the wallet in a small plate with the orb icon; keep the "Jump: offline" warning but give it an icon.
- The "CLEARED" panel and banners: add a quick scale-in (0.15 s overshoot) so they land with the sound.
- Skip/next buttons in cutscenes are large flat orange bars; make them smaller and semi-transparent so they
  don't compete with images that have no captions.

## 15. Documentation [still] · S

- Spec v1.5 pages 13-18 and 22-23 still show the **browser prototype** (orange-eyed Rivet, old HUD), and the
  overview still says "played in the browser". Re-capture the level stills from the Unity build when v0.3.0
  ships, and correct that line. Any visual change from this review that's adopted (grade, signs, back wall)
  also belongs in spec section 10 and the CHANGELOG.

---

## How this fits the schedule

- **This week (to Oct 18, M0):** item 4 only (sign plates and the readability check of the four review signs).
  Nothing else should compete with the must-fixes.
- **Oct 19 to Nov 1:** items 1, 3, 8 (all S). These change the look most for the least work and are
  value-only, so they're low risk alongside Act 2 design.
- **Nov 1 to Nov 22 (Alpha):** items 2, 5, 6. Doing the back wall and beams before Act 2 greyboxes are dressed
  means Act 2 inherits them.
- **Nov 22 to Dec 13 (Beta, art final):** items 7, 9, 10, 11, 12, 13, 14, and 15's re-capture.
- **Dec 13 to Jan 3 (Polish):** tune grade, light intensities, VFX timing and sign sizes on outside playtest
  feedback. No new assets.

If Act 2 is cut at M1, items 9-13 gain the most from the spare weeks. If Act 2 is in, items 9 and 12 are the
first to shrink.

## Next step

Capture all 10 levels and the cutscenes from v0.2.6 at 1280x720 (16:9 forced) and confirm the [code] findings
on screen before any of this is implemented. That needs either computer use on Matt's PC or a session running
the Unity Editor there.
