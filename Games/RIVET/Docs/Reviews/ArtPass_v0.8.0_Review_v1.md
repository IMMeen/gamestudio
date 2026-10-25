# Art pass review: build v0.8.0, all 19 levels (v1)

Reviewer: art director agent. Source: 38 stills at 1280x720 (start and middle checkpoint of every level, HUD on), the
code that builds each look, spec v1.13 sections 10 and 21, and the Deep Storage levels and sentries concept sheets.
The Watcher does not appear in any still, so this review does not judge him on screen.

Matt's decisions are taken as already done and are not argued here: the bulkheads go, Deep Storage L1-4 get brighter
ambient (L5 stays dark), Watcher-eye monitors go into L1-4, the Roller gets a black metal dome and a short energy bolt,
and shadows never land on the warehouse acid. Where a note depends on one of these, it says so.

Coordinates below are game px (100 px = 1 u, y down) unless marked "screen".

---

## Must-do (top 10, in priority order)

### 1. Rivet blows out at checkpoints and the lantern glass clips to cream (all acts)
- **Seen:** L11, L12 and L13 mid. Rivet respawns on the pillar and reads as a white-orange blob: the band, face plate
  and blue eye are gone. In every start still the lantern glass behind him is a flat cream square, not amber. Every
  respawn begins with this frame, so it is the most-seen bad frame in the game.
- **Cause:** the lantern light (`RivetGame.cs` ~line 634) sits 60 px above the checkpoint at z -1.2, so Rivet is
  almost inside it. In L11-13 a hanging lamp hangs over the same pillar too (cone 26 x lampScale, and L13's
  lampScale is 1.2). The glass emission `(1, 0.6, 0.25) * 4` (~line 1408) clips through ACES to cream.
- **Fix:** move the lantern light to `ToWorld(c.x - 40, c.y - 90, -1.6f)` and lower the lit target from 3 to 1.8
  (`MoveTowards(..., on ? 1.8f : 0f, ...)` and `lit = intensity / 1.8f`). Change the glass emission to
  `new Color(1f, 0.5f, 0.15f) * 2.2f` so it stays amber. In the level data, keep hanging lamps at least 150 px from
  checkpoint x, or clamp `cone.intensity` to 14 when a checkpoint sits under the cone (`LevelLighting.BuildLamps`).
  **Check:** Rivet's band and eye must read in L13 mid.

### 2. Emergency lamps read as cream specks, not red-orange pools (Deep Storage L1-5)
- **Seen:** every Deep Storage still. The "emergency lamp" is a small cream rectangle (sampled at 243,219,182) with
  only a faint red tint on nearby hexes. In the concept these lamps are the act's warm accent, each with a pool of
  light. Right now the act has no warm counterpoint, so it reads as one flat blue.
- **Cause:** `DeepStorageVisuals.EmergencyLamps`: the lens emission is `Emergency * 3.2` = (3.2, 1.0, 0.3), which
  clips to near-white. The point light (3.2 intensity, 4.2 range, at z -1.0) barely reaches the wall at z 1.3.
- **Fix:** set `Emergency = new(1f, 0.2f, 0.05f)` and lens emission to `Emergency * 1.6f`. Add an additive halo quad
  per lamp (`LevelEffects.Additive()`, 0.7 u square, colour Emergency at alpha 0.35, z = WallZ - 0.2, soft dot
  texture). Raise the light to intensity 6, range 5.5, and move it to z -1.0 at y + 30, so a red pool lands on the
  wall and floor. These are steady lamps: no flicker.

### 3. Strip lights have no visible cone and float in the hex wall (Deep Storage L1-5)
- **Seen:** the strip fixture is a bright bar hanging in the middle of the hex panels (L1-L3 start). There is no
  ceiling it is mounted to and no light shape beneath it. The concept's best read is the pale trapezoid under each
  strip light, which gives the corridors a ceiling and a rhythm. Once the bulkheads go, the act needs this vertical
  rhythm even more.
- **Fix (in `StripLights`):**
  - Add one additive trapezoid shaft per live strip. Reuse `LevelLighting.ShaftTemplate()` (or `BeamTemplate()`):
    0.7 u wide at the fixture, 3.2 u wide at the floor, colour StripWhite at alpha 0.06, z 0.9. Drive its alpha from
    the same `k` as the light in `Update()`, so stuttering strips stutter their cone too. Dead strips (state 2) get
    no cone.
  - Add a graphite ceiling soffit: a band 0.3 u tall along the level at strip height (y 40 in the halls), z WallZ - 0.3,
    with the fixtures recessed under it. In vertical L4, use short 1.6 u brackets instead.

### 4. Black Roller dome will vanish on the dark wall: plan its separation now (L2-L5)
- **Seen:** L3 mid. The Roller already reads only as a magenta lens plus a purple smear. With a black dome
  (Matt's decision) on graphite and dark hex panels (0.09-0.2 albedo), the silhouette disappears. The concept relies
  on value contrast between the body and the wall.
- **Fix (in `SentryVisuals`, `blackDome`):** make the dome metallic 0.85, smoothness 0.65, so strip lights draw a
  moving specular arc across the top. Keep the chassis ceramic white `#B9BEC3` and the white/black chevron skirt from
  the sentries concept, so the black dome sits on a light base. Add a cold rim light: one point light per Roller at
  z -1.2, 40 px behind and above, colour (0.6, 0.75, 1), intensity 1.2, range 1.2. Keep the short bolt in Magenta
  `#F03CA0` with a bright `#FFD6EE` core, so it matches the lens. The dome is the Slam target, so it must read.

### 5. Acid takes the skylight's window cookie, and its steam makes green bokeh blobs (warehouse L7, L9-L13; city)
- **Seen:** L11 mid. The acid surface carries the dark diamond pane pattern of the skylight cookie. Matt's
  "no shadows on acid" rule covers this in spirit, but turning off shadow receiving alone will not remove a cookie.
  Also, in L7 mid, L9 mid and L11-13, soft green blobs 60-120 screen px across fill the lower third. They read as
  out-of-focus foliage and compete with the platforms.
- **Fix:**
  - Acid cube (`RivetGame.cs` ~line 675, `acidMat` line 528): set `receiveShadows = false`. Put the renderer on its
    own URP rendering layer, and clear that bit from the skylight spot's `renderingLayers` in
    `LevelLighting.BuildSkylights` and from lamp cones. This kills both the shadows and the cookie.
  - Make the acid glow, not reflect: base `(0.04, 0.12, 0.03)`, smoothness 0.6, emission
    `(0.3, 1, 0.15) * 0.45` (up from 0.32), so it reads as an even lit surface whatever falls on it.
  - Acid steam (`LevelEffects.Acid`): halve the start size and drop the alpha to 0.25, so the steam reads as
    wisps, not blobs.
  - Apply the same layer rule to the city's `WasteMat`.

### 6. Sign collisions (L4, L5, L18)
- **L4 start:** the strip light at (500, 390), fixture at z 0.2, runs straight across the sign text at (560, 410),
  sign z 0.75. Move the strip to (500, 300) in `Levels.DeepStorage.cs` line 182, or drop the sign to y 470.
- **L5 start and mid:** "IT HAS SEEN YOU" (300, 330) and "SLAM THE GLOWING JOINTS" (560, 330) merge into one plate
  that reads as a single run-on sentence (lines 208-209). Stack them: put the second line at (300, 380) so the
  plate shows two lines. Better: keep "IT HAS SEEN YOU" alone at the corridor entry and move the instruction to the
  arena door.
- **L18 mid:** the "TREMORS! WATCH ABOVE" plate at y 100 (`Levels.cs` line 526) slides under the HUD's level name and
  wallet. Move it to y 200 or lower. Also check the matching sign at line 573 in the frame where the camera is
  highest.

### 7. Deep Storage floor edge: hazard band, and a floor face that isn't a black void (L1-5)
- **Seen:** the floor's front face is pure black (sampled 0,0,1). The only floor read is a thin worn-paint line
  that the grade turns tan, green and red in turn. The concept draws every vault floor with a crisp black/yellow
  hazard edge. That edge is the act's graphic signature and Rivet's ground line.
- **Fix:** for backdrop "vault", replace `LevelBuilder.AddSafetyPaint`'s worn paint with a continuous band of
  `SignPlates.HazardTexture()` (one pair per 0.14 u, 7 px tall, faint emission 0.15 like the sign stripe). Give the
  floor's front face (`VaultMat`) panel seams every 1.2 u, via a seam texture or thin graphite boxes at z = front - 0.004.
  Matt's brighter ambient will then show them. Do not light the face directly: a lit seam pattern is enough.

### 8. City grade is one flat brown; Rivet, enemies and orbs sink into it (L17-19)
- **Seen:** all six city stills sit between about (29,26,22) and (66,39,24). The ground, buildings, sky and Rivet's
  steel are the same hue. Scampers (rust red) are lost on rust ground. Rivet's blue eye goes pale cyan-grey, and
  orbs go cream.
- **Cause:** `CityVisuals.Light`: ambient (0.34, 0.27, 0.23) is roughly 8x the warehouse ambient, with a warm sun of
  1.7, plus `LevelLook` exposure +1.5, temperature +14 to +24 and a warm colour filter on top. Everything warm,
  nothing cool.
- **Fix:**
  - Lower the ambient to (0.18, 0.15, 0.14).
  - Add a cool smoke-sky backlight: a directional light from behind and above (rotation (150, 20, 0)), colour
    (0.55, 0.62, 0.75), intensity 0.7, on the foreground rendering layers only. It rims Rivet, Scampers, Loaders and
    the debris tops.
  - Cut the `LevelLook` exposure from 1.5 to 1.1 and the saturation cuts from -18/-14 to -8.
  - Push Rivet's eye and antenna emission x1.4 when the backdrop is "city" (`RivetGame.cs` ~line 1369), so blue stays
    blue under the warm grade.
  - Give the Scamper eye a hot red-orange emissive (1, 0.25, 0.05) x3 so each one has a point of light.

### 9. "The Burning Blocks" has no fire in frame (L19)
- **Seen:** L19 start and mid: dusk ruins with a few orange windows, no flame or firelight. L17 and L18 look the
  same. The spec promises "a city of smoke and fire" getting warmer as the fires close in, but the act never
  escalates.
- **Fix:** in `CityVisuals.Fires` / the level data, give L19 a fire roughly every 900 px in the mid ground, at least
  one always in frame, and two backdrop building blazes. For the blazes, use emissive window clusters
  (1, 0.45, 0.15) x3 with a smoke column above, lit from below. Raise firelight in L19 to intensity 4.5 and range 6,
  so the street gets moving orange pools against the cooler backlight from note 8. Ramp up: L17 one fire per screen
  at most, L18 a few, L19 always burning.

### 10. Deep Storage L1-3 look interchangeable; give each level one signature accent (L1-5)
- **Seen:** L1, L2 and L3 starts are almost the same frame: hex wall, strip bar top-centre, the same cream lamp at
  upper right, a sign in the middle, Rivet bottom left. The `LevelLook` entries for 0-3 differ only by a few degrees of
  temperature, which nobody can see.
- **Fix:** one accent per level, added in `LevelLook.AddSignatureLights` (new flags):
  - **L1 Stasis Vault:** pale stasis blue (0.6, 0.85, 1) spilling from the dead cradle, intensity 2, range 4. Sets
    up the intro.
  - **L2 Security Corridor:** the energy fields' white-blue `#8FC6FF` as the dominant spill on the wall (field
    light range up to 3.5).
  - **L3 Sentry Halls:** emergency red doubled. Barriers carry hazard chevrons, so the halls feel on alert.
  - **L4 Drone Shaft:** magenta dock lights on the Sparker docks (concept's pink-framed panels) and cold daylight
    from above, like the warehouse shafts.
  - **L5 Watcher's Well:** magenta and darkness. Also, the emergency lamp at (980, 200) sits inside the ceiling slab
    and paints a red smudge on the void above the corridor (L5 start, screen ~720, 250). Drop it below the corridor
    ceiling.
  - Matt's eye monitors can carry the same idea: one more monitor per level, so L4 has the most eyes watching.

---

## Act One: Deep Storage (L1-5), further notes

- **Bulkhead removal (decided).** Remove `v.Bulkheads(def)` in `DeepStorageVisuals.Build`, together with the
  `rib` material. That leaves only the hex field, so notes 3 (cones, soffit) and 10 (accents) supply the rhythm. Do
  not fill the gap with any other repeating vertical. If the panel field looks too even, add a blast-door frame every
  2-3 screens: a 2.4 u wide graphite frame, hazard-striped jamb, and closed leaves at z WallZ - 0.15. The concept and
  spec already list blast doors.
- **Hex panel variation.** 30% dusty panels at 0.27 against 0.2 reads as random checkering when the ambient goes up.
  Cluster the dusty ones instead: bias the dusty chance by a low-frequency noise over (col, row), so dust settles in
  drifts near the floor and under the soffit. Cracked and missing panels should cluster near tremor sites (the
  ramps in L1), not at the flat 3.5%.
- **Brighter ambient (decided).** For reference: the current ambient is (0.045, 0.05, 0.062) with exposure +0.25 to
  +0.35. Roughly (0.085, 0.095, 0.115) for L1-4 makes the floor face and Roller bodies read without flattening the
  strip pools. Keep L5 at today's values. Set it per level from `LevelLook`, not in `DeepStorageVisuals.Build`, so L5
  can differ.
- **Watcher monitors (decided).** Mount them on the soffit or the blast-door frames, not floating on the hex field.
  Screen: magenta `#F03CA0` iris on near-black with scanlines, emission at most x1.5, so it reads as a screen and
  not a lamp. Give each a tiny magenta point light (intensity 0.4, range 1.2) so it tints the panels under it.
- **Roller bolt (decided).** The bolt needs a 2-frame muzzle flash and a 0.15 s magenta streak behind it, so its
  direction reads at 55 px. The existing "Roller Bolt" quad plus a light at intensity 4 is a good base. Keep the
  red-dashed sight line from the concept as the charge tell.
- **Barrier blocks** (L3 mid) are plain grey cubes. Use the concept: steel `BarrierMat` with a hazard band across the
  top and two bolts, so they read as cover rather than crates.
- **Pit at L3 mid** shows a curved ring-like shape at the left in the dark. If that is a cable trench, give it a
  hazard lip and a dim red cable glow at the bottom. As it stands it reads as an artifact.
- **Rivet's antenna light** is correct (blue tip, it matches the eye) but tiny next to the lantern. Leave it.

## Act Two: the warehouse (L6-16)

This is the strongest act. The skylight shafts, motes, cookies and dock-door spill match spec section 10 well. The
notes here are about finish, not direction.

- **Acid (must-do 5)**, plus: the acid surface (58, 153, 58) is the largest bright value in L10-13 and it pulls the
  eye off Rivet. Note 5's base/emission change brings it down about 20%. The top surface could carry a slow
  scrolling caustic in the emission map for life.
- **The black vent-fan disc** (L9 mid, L10 start, L12 and L13 mid) reads as a hole in the backdrop. The fan built
  by `Backdrop.Breaker` / "Vent Fan" needs a lit rim: give the ring 0.12 albedo with a faint skylight-tinted
  emission (0.05), or put it one haze layer further back so it greys out like the trusses.
- **Repeated openings.** The L11, L12 and L13 starts are the same frame: wall, plate in the same spot, green
  barrel, ledge, acid at right. Vary the dressing per level: the Sinking Lifts open on a lift with red beacons in
  view, the Rotting Gantries on a rotted gantry hanging over the drop. Move each sign so it doesn't sit in the same
  screen rectangle every time.
- **Sign plates are large and fully opaque.** The L7, L11, L12 and L13 three-line plates cover about 500x220 screen px
  of backdrop, often right over the skylight shaft. Keep the text, drop the plate albedo slightly (it is already
  dark) and move multi-line plates below the shaft line. Readability first, but they should not cover the best
  light in the room.
- **Shafts (L14-16):** catwalks are thin and low-contrast against the dark shaft wall. Sound and rotten gantries
  must read apart at a glance: L16 mid shows a rust-red rotten one (good), but in L15 ("THE ROTTEN ONES WON'T WAIT")
  I can't tell which are rotten. Give rotten gantries the rust albedo (0.3, 0.12, 0.06) and sagging planks
  everywhere, and give sound ones a cold steel catch-light on the rail.
- **L14 start** opens on a mostly empty dark frame. Bring one skylight or a hanging lamp into the first screen
  so the shaft has a focal light before the climb.
- **Orbs** read white rather than cyan in most warehouse stills. Add a soft additive halo, 2.5x the orb's size, in
  `OrbCyan` at alpha 0.3. Pull the core emission back a little so the hue survives tonemapping.

## Act Three: the ruined city (L17-19)

- **Grade and fire (must-do 8 and 9).**
- **Overturned car / bus** (L17 mid, L18 start and mid): the saturated blue body with orange-red camo blotches reads
  as a toy. Desaturate to sooty grey-blue (0.25, 0.28, 0.32), turn the rust patches dark brown, and add soot on the
  upper faces. In L17 mid the car fills the left third of the frame in the foreground and is cut off by the frame
  edge, with a green waste glow under it. Push it back to z 0.4 or crop it smaller so it frames the shot rather than
  blocking it.
- **Left boundary wall** (all three city starts): a flat dark slab about 230 screen px wide. Dress it with a pack
  building facade (broken floor slabs, exposed rebar) or let the camera clamp further right.
- **Waste pools** (L17 mid, L19 mid): flat yellow-green with the same green bokeh steam as the warehouse. Apply note
  5, and make the city waste murkier than the warehouse acid (base (0.12, 0.14, 0.03), emission x0.12) so the acts
  stay distinct.
- **Red ground decal** under Scampers (L17, L19): a hot red smear that reads as damage or a blood pool. If it is the
  Scamper's eye light hitting the ground, lower its intensity or change it to orange.

## Docs to update (hand to whoever owns docs; versioned, recorded in CHANGELOG.md)

- **Spec v1.13 section 21, "Lighting"** (text extract line ~1462) still lists "ribbed bulkheads". Replace them with
  the soffit and blast doors, and add the Watcher-eye monitors and brighter L1-4 ambient. Section 1 and the Level 1
  text mention strip lights and emergency lamps: add the emergency lamps' red pools and the strip cones.
- **`Docs/DeepStorage_Levels_Concept_v0.2.png`**: the header text and art show ribbed bulkheads. Bump to v0.3
  without them and with monitors.
- **`Docs/DeepStorage_Sentries_Concept_v0.1.png`**: the Roller is a ceramic-white dome with a beam to 480 px. Bump
  to v0.2 with the black metal dome, the short bolt, and the rim/specular note from must-do 4.
- City grade changes (note 8) and the emergency lamp colour (note 2) change the documented palette: record them in
  CHANGELOG.md.
