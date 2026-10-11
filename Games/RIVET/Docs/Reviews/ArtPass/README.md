# Art pass (build v0.2.7)

Implements `Docs/art-review.md` items 1-15 on branch `art-pass`. Captures are 1280x720 (Game view set to a fixed
1280x720, so 16:9 without stretching), taken in the Editor: `before/` is build v0.2.6, `after/` is v0.2.7. Each level has
a start, mid and exit shot, plus the title and the seven cutscene images. `signs/` holds the item 4 sign check.

## Did the captures confirm the review's [code] findings?

All of them held on screen, with one correction:

- 1 No shadows: confirmed (no contact shadow under Rivet; shafts never cut by girders).
- 2 Nothing for light to land on: confirmed; lamps glowed in empty space.
- 3 No grade: confirmed (neutral, flat look).
- 4 Signs: confirmed (floating legacy TextMesh, about 22 px cap height). **Correction:** the port also centred every sign
  on its x, but the prototype draws signs left-aligned from x. Centring pushed the x = 40 signs into the left wall.
  The plates restore left alignment.
- 5 Beams too smooth, 6 depth from parallax only, 9 flat materials, 12 repeating backdrop: all confirmed.
- 13 Cutscenes: the intro already had a back wall, but it was flat grey and read as no wall in the dark. Confirmed as
  a look problem rather than missing geometry.

## Per item

| # | Done | Notes |
|---|---|---|
| 1 | Yes | Skylights (0.85, high tier) and lamp cones (0.7, medium) cast soft shadows, at most 8 per level. Shadow atlas 4096. Rivet has a blob contact shadow; his own light casts none. |
| 2 | Yes | `LevelDressing`: lit concrete back wall at z 1.3 with ledge, pilasters, roller doors, bay numbers and a pipe run; storey bands in the shafts. |
| 3 | Yes | `Resources/RivetLevelVolume.asset` (menu RIVET/Reset Level Grade Profile). The review's split-toning colours were lifted to mid value: URP blends them in soft light, so the dark #2A3A3C crushed the whole image. Exposure +0.9 compensates for ACES. |
| 4 | Yes | `SignPlates`: TMP SDF stencil on steel plates, hazard top edge, bolts, emissive lip; cap height 28 px at 720p, condensed to 90 % width so long signs clear walls; stacked lines share a plate; shaft signs keep clear of the height meter. |
| 5 | Yes | Window-grid cookies (two panes out on broken skylights), shaft texture with mullion streaks and drifting grime, floor pools, 10 % glinting motes. Not done: "brighter motes in the top third". |
| 6 | Yes | Far haze between the parallax layers; green ground haze and glow over the acid in the acid levels. |
| 7 | Yes | Landing dust, hard-landing grit and floor crack, catwalk collapse debris, death sparks and acid splash, checkpoint ignition and lantern ramp, power-on ring and eye flare, bonk sparks, double-jump ring, speed sparks and dust. |
| 8 | Yes | Rivet-only rim light (rendering layer 2) and a custom-cubemap reflection probe. |
| 9 | First pass | Concrete normal and smoothness maps, lip grime and drips, worn safety paint, rust mask on steel, wood grain and stencils on crates. The kit FBX has no UVs, so UVs are box-projected at spawn. **Remains:** authored UVs and textures in Blender for the kit, normal maps for steel and wood, and real vertex-colour grime (needs a custom shader). |
| 10 | Yes | `LevelLook`: one signature per level, plus a grade volume (priority 11) on top of the shared profile. |
| 11 | Yes | Orbs bob +/-4 px with staggered phases; a spark flies to the HUD wallet, which pulses on arrival. |
| 12 | Yes | Varied rack heights; a crane, turning fan, hook cluster or fallen beam per bay; boarded and lit windows in the shafts. |
| 13 | Yes | Intro: textured, normal-mapped room with pilasters and pipe, impact dust and splinters, warmer straw, shadows. Rooftop: haze between tower rows, lit windows, two fires, moon shadows, thin additive ring that expands and fades. |
| 14 | Yes | Brushed-steel panels with hazard headers, wallet plate, warning icon on "Jump: offline", 0.15 s overshoot scale-in on CLEARED and banners, smaller translucent cutscene buttons. |
| 15 | Yes | Spec v1.6. |

## Performance

Editor stats at 1280x720 after the pass: about 3-4 ms CPU and 1.9 ms GPU per frame. At most 8 shadowed lights per level
(checked on all 10 levels).
