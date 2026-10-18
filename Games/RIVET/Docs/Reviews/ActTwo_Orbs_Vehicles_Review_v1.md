# Act Two: Orb Placement and Thrown Wrecks (Review and Changes)

Version 1, 18 October 2026. Against build v0.6.2 plus this change. Author: game designer.
Levels 11-13 (`Assets/Scripts/Sim/Levels.cs`: `FallenOverpass()`, `BrokenStreets()`, `BurningBlocks()`).

Matt asked for two things:

1. Place the orbs so they don't overlap other static objects, and so they mark good lines through the jumps and
   glides, with every orb collectable.
2. Let wrecks lie where tremors, explosions or big robots threw them (tilted, upturned, piled), not only on four
   wheels, and use the angles to create routes and obstacles.

Positions are prototype px: x runs right, y runs down, and the street is at y 460. Reach figures come from spec
section 4: single jump rise 126 px, double 217 px, Glide falls at 70 px/s for 3 s. Every placement below was checked in
the sim (runner bot, per-orb jump/glide search, a line tracer) and in Editor captures.

---

## 1. What I found (before)

### Must fix

| Level | Problem | Evidence |
|---|---|---|
| 11 | **Checkpoint 2780 respawned Rivet inside the car at 2760** (flipped car 2760-3180, 82 px high at x 2780). | Spawn point (2780, 441) lies inside the car's polygon. |
| 11 | **Orb 16 (5900, 120) sat on the roof checkpoint's post** (5900, 160). | Map overlay. |
| 11 | **Orb 11 (4850, 370) over the second toxic pit could only be collected by a jump that ends in the pit.** A running jump passes 4850 at about y 318, so it misses the orb by 48 px. The old reachability test passed it because it stopped checking as soon as the orb was picked up. | The stricter test (section 4) failed on it. |
| 12 | **Orb 9 (3150, 160) sat under the TREMORS! WATCH ABOVE plate** (plate y 57-142). It read as part of the sign. | Capture `before/L12_c_van.png`. |

### Tuning

- Level 11, orb 13 (5030, 410) sat exactly on the lone Scamper's start.
- Level 13's lake orbs (y 380) were 150-190 px below the line a player actually glides (y 180-220), so collecting them
  meant dropping out of the glide on purpose.
- Level 13's first-crevasse orb 2 (1450, 300) was above the single-jump glide line (y 366 at x 1450). Only a double
  jump reached it.
- Wrecks: every one sat on four wheels, and the profiles never changed the route. The layouts used cars as steps and
  the van and bus as climbs, and nothing more.

---

## 2. The new wreck placement option

`VehicleDef` (`Assets/Scripts/Sim/LevelDef.cs`) gains two fields:

- `rot`: degrees, counter-clockwise on screen, in the screen plane, applied after `flip`.
- `thrown`: a placement mode, described below.

The two placement modes:

- **Tipped (`thrown = false`, `rot != 0`).** `x, y` keep their old meaning (the unturned footprint runs x to
  x + Length on the ground at y). The wreck tips about the base corner that stays down: `rot > 0` lifts the right end,
  `rot < 0` lifts the left. Use it for small tilts.
- **Thrown (`VehicleDef.Thrown(kind, x, rot, y, flip)`).** The wreck takes any angle and is then set down so its
  leftmost point is at x and its lowest point rests on y (the street, or the top of another wreck). Some angles:
  - 180: on its roof.
  - 90 or -90: stood on end.
  - 150 or 210: upturned and leaning.
  - -16: nose-down onto something.

How the turn is applied:

- The collision points and the prop model both go through one transform: `VehicleDef.ToLevel` for the points and
  `VehicleDef.ModelPose` for the model. `CityVisuals.Vehicles` spawns the model with `ModelPose`, so the collision turns
  exactly with the model.
- The kit pivot conventions stay: rear of the base, and a flipped wreck is mirrored and set at its right end.
- Upright wrecks are unchanged: their base still sinks 4 px. A turned wreck sinks 3 px (`VehicleDef.Sink`) as a whole,
  model and collision together, so no seam shows where it rests.
- `LevelDoc` carries `rot` and `thrown` (JSON keys `rot` and `thrown`), so the level editor's import and export round-trip them.

### Poses I tried and rejected

- **On its roof, on the main line.** An upturned car's boot and bonnet overhang 50-53 px above what it rests on. Rivet
  (36 px) rolls into that hollow, then bonks the overhang when he jumps; the runner bot got stuck in it. The pose is fine
  where Rivet arrives from above, or where the hollow faces away from him. None of the three levels had a good spot, so
  I didn't use it.
- **Lying along Level 11's rubble slope (26.6 degrees).** The rear face then leans out over the slope and makes a 90
  degree pocket that a single jump bounces out of. The climb to the Glide chamber is mandatory and Level 11 teaches, so
  I took it out.

Every placement in section 3 was set down with a small settle solver (drop the wreck, then check it touches something on
both sides of its centre of mass). The test `ActTwo_WrecksRestOnSomething` keeps it that way.

---

## 3. Per level

### Level 11: The Fallen Overpass (teaches)

**Wrecks**

| Wreck | Placement | What it does |
|---|---|---|
| Car at 600 | unchanged | First wreck, on four wheels. |
| Van at 1700 (flip) | unchanged | |
| **New: upturned car** | `Thrown("car", 2341, 150, 484)` | Leans off the van's tall back (contact at y 279) across the first toxic pit, resting on its far lip (2720, 460). Its chassis is a smooth 30 degree ramp from the van roof (2382, 208) down to (2746, 418). |
| Car at 2760 (flip) | removed | It covered the checkpoint. |

What the ramp does for the player:

- Rolling down the ramp carries Rivet over the pit and gives him speed for the run-up to crack 2.
- The pit stays deadly for anyone who drops off the van's back onto the street under the ramp and jumps from there.
- The lesson: a wreck at an odd angle is a route.

**Checkpoint:** 2780 moves to 2800. Rivet now spawns 34 px clear of the ramp's foot.

**Orbs** (18 before the chamber plus 2 on the deck, so cost 16 leaves 2 spare, as before):

- 6 and 7, at (2520, 248) and (2690, 340), sit on the line Rivet rolls down the ramp: about 40 px above the chassis,
  and inside the 28 px pickup radius of his path, which the tracer measured at y 267 and y 359. They reward taking the
  ramp instead of jumping off the van.
- 11 moves from (4850, 370) to (4850, 318), onto the running-jump arc over the second pit.
- 13 moves from (5030, 410) to (4985, 410), off the lone Scamper's start and onto the landing past the pit.
- 16 moves from (5900, 120) to (5800, 115), off the roof checkpoint's post. 17 is (6100, 115).
- The others are unchanged: they already marked the crack, pit and climb arcs.

### Level 12: The Broken Streets

**Wrecks**

| Wreck | Placement | What it does |
|---|---|---|
| Car at 560 | unchanged | |
| Van at 2700 (flip) | unchanged | Keeps the tremor sign. |
| **New: upturned car across the widest crack (280 px)** | `Thrown("car", 3980, 178, 504)` | Boot on the near lip (4094), bonnet on the far one (4400), roof sagging into the crack. A bridge about 90 px up: one single jump (126 rise) gets on, and Rivet rolls across. It ends at x 4403, so checkpoint 4440 spawns him clear. |
| **New: car tipped against the bus** | `Thrown("car", 5056, 18)` | Rear on the street, bonnet against the bus's left face at y 333. Its roof is a ramp to a 65 px step onto the bus roof. It replaces the car at 5000 on its wheels. |
| Bus at 5480 | unchanged | |

Why the bridge: the Level 11 flow review flagged crack 2, the end of the debris and the pack of three as three hard
things stacked in 600 px.

**Orbs:**

- 9 moves from (3150, 160) to (2940, 162), clear of the sign plate, still on the van-roof line.
- 12 is (4240, 322), on the roll across the bridge.
- 15 moves from (5185, 270) to (5215, 228), 50 px above the tipped car's roof, on the climb.
- The other 17 are unchanged. 20 orbs; Level 12 has no purchase.

### Level 13: The Burning Blocks (Glide put to work)

**Wrecks**

| Wreck | Placement | What it does |
|---|---|---|
| Car at 2500 | unchanged | On its wheels. |
| **New: car dropped nose-down on it** | `Thrown("car", 2620, -16, 403)` | Rests on the lower car's roof corner (2732) and bonnet (2923). Its own bonnet hangs over the lake's edge at (3046, 327): the launch for the lake glide. The gap under its rear is 35 px, narrower than Rivet, so no pocket. Climb: the lower car's boot (single), then the upper car's rear (double), then roll down its bonnet and jump. |
| Van at 4800 (flip) | unchanged | |
| **New: car dropped on the van's roof** | `Thrown("car", 5010, 0, 210)` | On its wheels, with no overhang. The take-off for the 900 px crevasse rises from y 192 to about y 60 (roof 78), with an 80 px single step up from the box roof. |

**Fires:** the two that sat on the old car roof and on the van roof move onto the wrecks: (2545, 378) and (5045, 133).

**Orbs** follow the traced single-jump and Glide lines:

| Where | Orbs | Line they follow |
|---|---|---|
| Crevasse 1 | 1 (1180, 318), 2 (1450, 362) | Jump at the lip and glide: y 322 at 1180, y 366 at 1450. |
| Pile top | 5 (2830, 163) | On the upper car's roof. |
| Lake | 6 (3200, 195), 7 (3420, 192), 8 (3640, 218) | Jump off the bonnet and glide: y 190 / 192 / 215. |
| Van pile top | 13 (5195, 33) | On the piled car's roof. |
| Crevasse 2 | 14 (5650, -2), 15 (5950, 50), 16 (6250, 95) | Jump off the piled car's bonnet and glide: y -1 / 51 / 95. A double jump straight off the van also reaches them, by letting go of Glide to drop. |

The other nine are unchanged. 20 orbs.

---

## 4. Tests

Before this change there were 119 tests; now there are 135, and all pass
(`unity command run_tests --mode EditMode --filter Rivet.Tests.EditMode --filter_type assembly`). New or changed, in
`Assets/Tests/EditMode/ActTwoTests.cs`:

**Changed: `ActTwo_EveryOrbCanBeCollected` / `OrbReachable`**
- After the pickup it keeps simulating three ways (carry on, stop, turn back) and passes only if Rivet then lands alive.
  An orb you can only take by dying is no longer accepted.
- With Glide, take-offs can be up to 960 px away, so orbs strung over a crevasse are checked from the real launch points.

**New**

| Test | What it checks |
|---|---|
| `ActTwo_OrbsKeepClearOfStaticObjects` | Every orb's margin from: wreck edges (22 px), terrain (16), sign plates (12, plate size estimated as SignPlates fits it), checkpoint posts (24), the exit and the Upgrade Chamber (20). No orb in toxic waste. |
| `ActTwo_CheckpointsAreClearOfWrecks` | No spawn inside or against a wreck. |
| `ActTwo_WrecksRestOnSomething` | Each wreck touches terrain or another wreck on both sides of its centre of mass, and sinks at most 6.5 px. |
| `Vehicle_ModelPoseMatchesCollision` (10 cases) | The model pose maps every prop profile point onto the collision polygon, for both placement modes, with and without flip, at angles from -64 to 200 degrees. |
| `Vehicle_TurnedModelFillsItsCollision` (3 cases) | The actual CityProps mesh, turned, fills the collision's box to within 20 px. The collision profile is a hull of the model. |

**Extended:** `ActTwo_LevelsSurviveTheEditorRoundTrip` now also compares `rot`, `thrown` and every collision point.

The existing checks still pass:
- The runner bot completes Level 11 (to the chamber), Level 12 and Level 13 with no falls.
- Level 11's deck is unreachable from the street and needs Glide from the roof.
- Level 13's first crevasse needs Glide.
- The Scamper strips stay flat.
- Tremors, debris and the chamber's spare orbs are unaffected.

---

## 5. For Matt to decide

1. **Level 12 is a little easier in its second half.** The bridge removes the crack 2 death, and the tipped car turns
   the old double-jump step onto the bus (135 px) into singles. That suits the review's "too much stacked at crack 2"
   note, but Level 12 no longer has a mandatory double jump. A shallower tilt doesn't bring it back: at 10 degrees
   the step is still about 100-120 px, which is a single jump. To keep the double, put the car back on its wheels at
   5000 (`new("car", 5000)`) and move orb 15 back to (5185, 270).
2. **Level 11 has only one thrown wreck.** The pose on the slope created a pocket at a mandatory climb (section 2).
   Another spot would need room the level doesn't have without moving Scamper strips or signs.
3. **On its roof and stood on end are supported but not used.** Roof-down wrecks leave a hollow Rivet rolls into. A
   crushed-roof variant from the 3D modeler (boot and bonnet flush with the ground when upturned) would make the pose
   usable anywhere.
4. **Glide is strong.** 3 s at up to 520 px/s covers about 1,500 px, and the bot crossed Level 13's 800 px lake from
   the pile with height to spare. The orbs now mark the line, but the crossings themselves are not demanding.
5. **The spec (section 19, Levels 11-13 and Testing Act Two) and CHANGELOG.md still need this change.** I've left the
   build or spec version to whoever packages it.

## Captures

The before and after captures were saved to the session scratch folder (`scratchpad\gd\before` and `scratchpad\gd\after`,
from `Tools/Docs/capture_act2.ps1`), together with the layout maps (`scratchpad\gd\map_before` and `scratchpad\gd\map_after`)
showing collision, orbs, signs, checkpoints, Scamper strips, debris and the runner's path. They are temporary and need to
be copied into the repo if the spec is to cite them.
