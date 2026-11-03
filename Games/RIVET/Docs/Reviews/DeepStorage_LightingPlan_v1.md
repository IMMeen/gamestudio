# Deep Storage lighting plan v1 (Act One, Levels 1-5)

Art pass Phase 1, item 3. Level 1 is built and waiting for Matt's approval (before/after:
`Docs/Reviews/DeepStorage_Lighting_v1/L1_Lighting_BeforeAfter.png`). Nothing below is rolled out until he approves.

## The rules for every level

- **Every light has a source you can see.** Each level gets one key light idea. The rest of the frame is allowed to go
  dark: aim for 25-35% of a 1280x720 frame at true black (luma under 2/255; measure with `Tools/Docs/black_share.py`
  or the histogram check in this pass). The baseline sat at 28-39%, but it was flat navy with almost nothing above
  60/255. The point is contrast, not just darkness.
- **The tools, from the Level 1 prototype (DeepStorageVisuals `lightPlan`):** `Rivet/Light Cone` lit-air volumes under
  strip lights (soft sides, drifting dust, intensity tied to the tube's stutter), soft pools where they land, strip spots
  at 32 (80 degrees), emergency halos 3.4 (was 0.9), ambient 0.045/0.05/0.06, LevelLook `lift` -0.005 with the shared
  shadow lift dropped.
- **Budgets:** at most 8 shadow-casting lights per level (strips cast the first 3 today). Gameplay lights stay at
  z <= -1.0. Rivet, orbs, hazards and enemies must stay readable against the dark. Check every level at gameplay
  distance, not only in stills.
- **Energy fields (Levels 2, 3 and 5):** each live field throws a white-blue point light (range about 3, z -1.0, no
  shadow) onto the floor and the wall behind it. It flashes with the arc and dies when the field is off, so the
  rhythm can be read from the light alone. Level 1 has no fields, so this is the first thing to prototype on
  Level 2's first field (WAIT FOR THE FLICKER).

## Per level

| Level | Key light | Supporting | What changes from today |
|---|---|---|---|
| 1 The Stasis Vault | Cold white from the dead cradle's last glow, then one working strip per screen | Red halos on the lamp columns; the monitor's magenta | Built (prototype). Strip states stay as they are: 0 / 1 / 2 already give one working strip in most views. |
| 2 The Security Corridor | **Strobing strips down the corridor.** The failing tubes (state 1) become the main read: cones and floor pools stutter in sync, with long dark gaps | Field flashes (above); the corridor ceilings stay black | Cones and pools on every strip. Stutter tuned so a dark gap never hides a field's on-state from the player: a field's own light always shows it. |
| 3 The Sentry Halls | **Red emergency dominant with sweeping beacons.** Each lamp gets a slow rotating beacon spot (about 0.4 rev/s, red, range 7) that sweeps the wall and the floor | Strips dimmed to 60%; the Rollers' magenta bolts and domes read against the red | Add a beacon rig to the lamp columns. The halos stay at 3.4. Ambient leans warmer: red, but not more of it. |
| 4 The Drone Shaft | **One shaft of light from the top hatch.** A tall `Rivet/Light Cone` from the hatch (y -1410) down the whole shaft, brightest at the top | Small strips at about 40% as work lights; the Sparker door sockets glow magenta when they open | The climb reads toward the light. The Slam bay stays lit by its own glow. No columns (vertical level). |
| 5 The Watcher's Well | **The Watcher's magenta only.** The eye's point light, driven by the iris state (see the Watcher rebuild, item 4), is the key | Corridor strips up to the arena door, then nothing else in the arena: the lamps near the arena go dark when it wakes; the teleporter pad's green only once it's won | The arena wall goes near-black between Eye Blasts. The blast and the pinned weak points are the brightest things on screen. |

## Order once approved

1. Roll the Level 1 values (cones, pools, halos, ambient, lift) into `lightPlan` for Levels 2-4, then tune each level's
   key light as in the table.
2. Field flashes, prototyped on Level 2's first field, captured, then sent to Matt.
3. Level 3 beacons and the Level 4 hatch shaft, each captured and sent before the next.
4. Level 5 after the Watcher rebuild, since its key light comes from the new eye.
