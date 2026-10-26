# Cutscenes: Cinematic Review v1

Art direction review for build v0.8.2. Matt's brief: every cutscene becomes an in-engine animation with a
cinematic look, and the story has to come across through images and animation alone. This review covers the
intro "The stasis beam", "The teleporter", "Rooftop" and the Level 5 Watcher descent.

Sources: `Assets/Scripts/Game/Cutscenes.cs`, `DeepStorageVisuals.cs` (Level 1 cradle and cable),
`RivetGame.cs` (exit, arrival pad, descent, gameplay camera), spec v1.13 sections 8 and 22, storyboard
`Docs/DeepStorage_Cutscenes_Storyboard_v0.2.png`, and 1280x720 stills of every current shot.

All positions are set-local units (1 u = 100 game px; Rivet is 0.36 u across) unless marked "game px". Times
are seconds from the start of the scene.

---

## 0. The arc across the three scenes (read this first)

Without captions, the three scenes need one visual idea that repeats and grows. They already contain it:
**a vertical shaft of light, and Rivet's eye.**

| Scene | The shaft | Rivet's relation to it | Eye | Palette | Screen direction |
|---|---|---|---|---|---|
| Intro | Pale stasis beam (cold white-blue) | Held captive inside it | Black, then blue | Cold blue + Watcher magenta + red alarm | Vertical (he falls), then **left to right** |
| Teleporter | Green column | It carries him up and out | Blue, green while in the energy, back to blue | Magenta dies, green takes over | **Upward**, then left to right |
| Rooftop | Green beacon on the horizon | He sees it from far away and chooses it | Blue, then green, and it **stays** green | Ochre-grey city, green answers | Toward screen **right** (the way he'll travel) |

Rules that follow from this:

1. **Compose each scene's key beat the same way**: a vertical light shaft dead centre or on the right third,
   with Rivet small against it. The rhyme does the storytelling: first a beam that holds him, then one that
   frees him, then one that calls him.
2. **Green is earned.** Green appears only in energy that is acting on him (the column) until the rooftop,
   where it comes from inside him for the first time and holds. Keep the teleporter's green eye short
   (it matches the gameplay exit, `EyeColor()`), and return to blue within ~1.5 s of arrival.
3. **Magenta is the Watcher.** Intro: five lenses watch. Descent (Level 5): the same lens cluster is the first
   thing seen. Teleporter: the last lens flickers and dies. That closes Act One without a word.
4. **Rivet always travels screen left to right** (the gameplay direction), apart from the vertical moves.
   Both hand-offs into gameplay end with him rolling right, at game speed.

---

## 1. Notes that apply to all scenes (priority order)

1. **Run each scene from one clock, and keep Rivet alive for the whole scene.** Right now each shot
   rebuilds Rivet (`SpawnRivet` per shot), so his pose, dust and eye state reset at every cut. That is where
   the intro's close-up continuity break comes from: on the floor he's at Euler(6, 24, 16), in the
   close-up he's upright. Build a small timeline: one `sceneTime`, a list of camera keys
   `{t, pos, look, fov, ease, shake}`, and a list of events `{t, action}` (sounds, particle bursts, light
   cues). A shot is just a camera key span. Rivet, the cable and the dust persist, and cuts only move the
   camera.
2. **Hard cuts inside a scene, fades only at the start and end.** The intro fades every cut in from black
   (`fade = 0.35f`), which makes it read as a slideshow. Cut on action (on the impact, on the spark flash,
   on the turn). Hide set swaps under a flash (2-3 frames of white or green at alpha ~0.8) instead of black.
3. **Eased camera moves with a handheld layer.** Replace the linear `t * 0.035` push with eased key-to-key
   moves (smootherstep), and add a handheld noise layer that is mostly rotation:
   pitch/yaw ±0.15° at 0.7 Hz when calm, and for the tremor ±1.2° pitch/yaw, ±0.8° roll plus 0.02 u
   translation at 8-14 Hz. At these camera distances rotational shake reads far more strongly than the
   current translation-only shake.
4. **Symmetric letterbox that animates in and out.** The bars are 44 px top and 78 px bottom (of 540), which
   pushes the frame centre up and puts Rivet's eye-line high. Use equal bars of 64 px (of 540), which gives
   about 2.35:1. Bars slide in over 0.4 s at the start, and at a gameplay hand-off they slide out over 0.8 s
   while the camera settles into the gameplay frame, then the HUD fades in over 0.3 s. Drop the progress
   dots and the amber arrow from every scene. Skip becomes a small "Hold Esc / Start to skip" hint that
   appears for 2 s on any key press, with a 0.6 s hold.
5. **A cutscene grade volume** (`LevelLighting` already builds volumes): vignette 0.35, film grain
   0.12 (Thin1), and Bokeh depth of field only on close-ups (focus distance set to Rivet's distance from
   the camera each frame, aperture f/2.8, focal length matching the FOV). Add chromatic aberration 0.25 only
   in spikes (tremor hits, teleport flashes, eye flare) and let it decay over 0.3 s.
6. **Cap the bright moments.** The intro close-up (rays at alpha 0.28 plus the core at 3.5x) and the rooftop
   flare both blow out to white, so the eye, which is the whole point of those shots, turns into a disc.
   Cap the core emission at 2.2x in close-ups, rays at alpha 0.14, and in close-ups multiply the core light
   by 0.15 (already done in the intro) **and** the rays by 0.5.
7. **Sound cues hang off events, not shot starts.** The `stasis0-4 / tele0-2 / roof0-2` one-shots now need
   to be split into beat cues (tables below). Use silence on purpose: the 0.3 s of dead air before the intro
   drop is the biggest sound beat in the game's opening. Send the cue list to the audio engineer.
8. **Hand-offs hit the gameplay frame exactly.** The gameplay camera is perspective, FOV 30, rotation
   identity, at distance 2.7 / tan(15°) = **10.08 u**, with Rivet about 42% from the left and ~78% down the
   540 px frame (`UpdateCamera`). The last camera key of the intro and teleporter scenes must be that frame,
   and Rivet must already be rolling right at about 2.5 u/s (a cruising roll). Control is handed over while
   he's moving, with his velocity carried into the sim. Then no cut is needed at all.

---

## 2. Intro: "The stasis beam" (target 20.5 s, then Level 1)

### What's wrong now (from the stills)
- Shots 0 and 1 are the same frame; the tremor is on a cut instead of hitting mid-shot, so there's no
  surprise.
- Nothing causes the beam to fail; it just dims. Matt's cable gives it a cause, so use it.
- Shot 2 shows him falling in an empty, dark frame, and the beam is already gone when the shot opens (the
  failure itself is off screen).
- Shots 2 and 3 skip the roll from the dais to the floor (he teleports to `FloorSpot`).
- Shot 4 isn't the same Rivet as shot 3 (upright, and a different yaw), the rays blow out, and the hazard band
  reads green under blue light.
- It ends on a fade to Level 1, where he spawns at x 60, **left** of the cradle (x 210), when the story wants him
  rolling away from the cradle to the right, under the cable at x 430.

### Set changes
- **The cable from Level 1.** In Level 1 the cable hangs at game x 430, which is **+2.2 u right of the cradle
  centre**, z -0.1 against the cradle's z 0.55, so **z -0.65 in set space**, from the ceiling down to a tip
  about 1.08 u above the floor (`CableX`, `CableTipY`). Build it in the intro set at exactly that offset
  (segment chain like `HangingCable`, 14 segments, 0.05 u thick, frayed copper tip), hidden in a ceiling
  slot until it drops. Add a ceiling slab with a torn hatch at y 3.4 above it so it has somewhere to drop
  from. Level 1's `UpdateCable` should start with a large sway that decays to its normal sway over ~5 s,
  so the cable is still settling when gameplay begins.
- **Move `FloorSpot`** to (+0.30, 0.18, -0.65), in front of the dais on the cable's z line, so his roll-out
  passes straight under the cable tip.
- **A red alarm lamp that comes on with the tremor** (the existing `Emergency Lamp`, off until 4.6 s, then
  pulsing at 1.2 Hz). This adds red to the colour story only once things go wrong.

### Shot list

| # | Time | Camera | What animates | Light | Sound | Out |
|---|---|---|---|---|---|---|
| 1 Reveal | 0.0-4.4 | Starts tight on the upper emitter ring, cam (0, 1.6, -3.0) looking at (0, 2.1, 0.4), FOV 34. **Tilt down and slow pull back** to cam (0, 1.08, -3.5) looking at (0, 1.05, 0.5), FOV 40, by 3.8 s, eased. Calm handheld. | Rivet hangs, eye **black**, face tilted 10° up, slow yaw drift ±12° and bob 0.012 u (existing). Energy bands crawl up the shaft. At 2.6 s the left lens cluster **brightens in sequence** (lens 1, 2, 3, 80 ms apart): the Watcher looking. | Beam full. Strip light steady (no stutter yet: calm before the tremor). Alarm off. | Fade up from black over 0.8 s on the low hum. Lens chirps at 1.4 s and 2.6 s (the second is a three-note triplet with the lens sequence). | Continuous |
| 2 Tremor | 4.4-6.6 | **Same shot, no cut**: the tremor hits mid-shot. Shake ramps 0 to full in 0.15 s, holds 1.6 s, decays by 6.6 s (rotational: ±1.2° pitch/yaw, ±0.8° roll, 0.02 u). | FallingDust on at 4.4 (burst 300 then rate 150). Rivet rattles in the beam (0.01 u at 17 Hz, existing). Beam stutters (Perlin, 0.75 / 0.3). Lenses stutter. | Strip light starts stuttering. **Alarm lamp snaps on at 4.6 s** and pulses red. | Deep rumble with a 0.1 s attack, a metal groan at 5.2 s, dust hiss. Chromatic aberration spike at 4.4. | Hard cut **at 6.6 on the ceiling crack** |
| 3 Cable drops | 6.6-9.4 | Medium two-shot from low front-right: cam (1.6, 0.9, -2.6) looking at (0.9, 1.6, -0.3), FOV 38. Tilt up 4° when the cable lands at 6.9. Tremor shake now half strength and decaying. | 6.7: the ceiling hatch bursts open (a plate swings down on a hinge), and **the cable drops** (falls in 0.25 s and snaps taut at full length with a 0.06 u overshoot). 6.9-9.4: it **flails**, a damped pendulum along x (amplitude 1.4 u, 1.8 Hz, decay 0.6/s) plus a noise whip at the tip. At the top of its **first leftward swing (7.6 s)** the tip slaps the upper emitter ring's housing band at x ~0.75: big spark burst there (probability 1, 40 sparks), and the upper ring **shorts** (its glow strobes). Sparks shower to the floor from the tip on every swing reversal (`Sparks`, gravity 0.9; they bounce once if you can afford a floor collision plane, otherwise lifetime ends at floor height). | Orange spark flash light at the cable tip, 3.0 intensity on each shower and 0 between, so it lights Rivet's steel shell orange in flashes. Beam starts guttering at 7.6 s. | Cable tear (sharp metallic snap) at 6.7, whip whooshes on each swing, spark crackle on each shower, a **big electrical crack at 7.6** with the ring short buzz. | Hard cut **at 9.4** |
| 4 Beam fails, he drops | 9.4-12.0 | Back to the wide axis, slightly lower: cam (0, 0.95, -3.4) looking at (0, 1.0, 0.5), FOV 40. As he falls, **the look target follows him down** to (0.2, 0.3, -0.3) by 10.6 (a tilt, no cut). Impact jolt on landing: 0.015 u vertical at 60 Hz, decay 9/s (existing). | 9.4-9.75: beam gutters out (existing flicker) and the rings die; the beam's whine cuts out. **Rivet hangs for 0.3 s in the dark** (still tilted, still turning), then drops at 10.05 (g 9.8, existing). He lands on the dais at ~10.5 (dust burst, clang, bounce), **rolls forward off the dais lip** (0.12 u drop) and along to `FloorSpot`, slowing over 0.9 s, rocking to rest at Euler(6, 24, 16). His dust coat (darker materials) can stay on from the start: he has been in storage a long time. | Beam light gone. Only the alarm (red pulse), the cable sparks off to the right, the stuttering strip and the lenses remain. Cranking the lenses up to steady full at 9.8 says "it saw that". | **Hard silence at 9.75 for 0.3 s** (the hum and whine stop together, only a faint spark tick). Clang at 10.5, bounce tick at 10.7, roll grind 10.8-11.7, settle "tock". | Hard cut **at 12.0** |
| 5 On the floor | 12.0-14.6 | Floor-level low angle (current shot 3 idea): cam at y 0.22, about 1.5 u in front of Rivet on **his face axis** (see shot 6), FOV 30, looking at his face plate. Very slow push (0.03 u/s). Calm handheld. | Rivet still, dark eye. Dust settles around him (`Dust`, rate falling to 0 by 14 s). In the background on the right, the cable still swings (now 0.4 u amplitude) and **spits sparks onto the floor** every 0.6-1.4 s (same rhythm as Level 1's `UpdateCable`). | Rim light from the cable sparks (orange, flashes) and a cold rim from the strip light. Alarm red throbs on the back wall. DOF: focus on Rivet, the dais and the cable soft behind. | Grit trickle, a spark crackle on each shower, the alarm's low tone at a distance. | **Axial cut at 14.6** (same line, closer) |
| 6 The eye wakes | 14.6-17.6 | **Same axis as shot 5, camera moved in** to 0.95 u from his face, FOV 26, so Rivet's pose and face position in frame are identical (Matt). Push from 0.95 to 0.85 u over 3 s. DOF on. | Rivet's transform is **unchanged** at the cut. Eye: black until 15.1, flicker blips at 15.1 and 15.45 (0.08 s each, power 0.5), catches at 15.9, ramps to 1.0 by 16.6. Antenna lights with the eye. Rays come in at 16.2 (alpha up to 0.14, slow spin). At 16.8 a tiny **righting wobble**: he rocks once toward upright (roll 16° to 4°, 0.4 s) and holds. | Rivet's own blue now lights the floor in front of him (core light at 0.15x in close-up). The cable's sparks keep rimming him orange from screen right, so he wakes **toward** the cable side. | Power-up hum rising 15.9-16.6, a two-tone servo chirp at 16.8. | Hard cut **at 17.6 on the wobble** |
| 7 Roll-out (hand-off) | 17.6-20.5 | **The gameplay frame**: side-on, rotation identity, FOV 30, distance 10.08 u, framed as Level 1's first frame (see hand-off). Letterbox slides out 19.4-20.2. | Rivet **turns to face right** (yaw 0.3 s), then rolls right from the cradle at game x ~250, accelerating to 2.5 u/s, and **passes under the swinging cable at ~19.0 s**: the cable throws a spark shower that lands on him (8-12 sparks bounce off his shell). He carries on right. Control hands over at 20.5 s with his velocity in the sim. | Level 1's look (`LevelLook` 0: cold, dark). | Roll grind, spark crackle overhead at 19.0, the vault ambience fades up as the cutscene stems fade down (a J-cut into Level 1's bed). | **No cut**: it becomes gameplay |

### Hand-off into Level 1 (top priority)
Two ways to make shot 7 seamless, best first:

- **A (recommended): play shot 7 in Level 1 itself.** At 17.6, under the cut, finish the cutscene but keep
  the bars and the scripted control: load Level 1, spawn Rivet at game x **250** (on the floor in front of the
  cradle, matching the intro's `FloorSpot`), drive his roll to the right from script for 2.9 s, then hand
  over control. Level 1's cradle is the same prop as the intro's (same dais, rings and housing), so the set
  matches, and it really is the same cable. The cut from the close-up to the wide side-on view is a normal
  cut on motion, not a jump. The only differences: Level 1 has no beam or lenses (right: they're dead now),
  and the camera framing is the gameplay one. Note: the gameplay camera clamps `camX` at -140 at the level
  start, so Rivet at x 250 sits about 41% from the left. That's the right place for him.
- **B (fallback): stage shot 7 in the intro set** with the set laid out to Level 1's measurements (cradle at
  0, cable at +2.2 u, floor), the camera at exactly the gameplay transform, and a hard cut to Level 1 on the
  first frame after he clears the cable, with Rivet placed at the same screen position and speed.

Either way, **Level 1's story-first spawn moves from x 60 to about x 250** (checkpoint 0 can stay at 60 for
respawns), and the 14 bonus cells at x -40 stay behind him to the left as an optional backtrack. Ask the game
designer to confirm that the orb count of Level 1 still works with this start.

### Sound cue table (intro)
| t | Cue |
|---|---|
| 0.0 | Low stasis hum (loop, fades in over 0.8 s) |
| 1.4, 2.6 | Lens chirps (the second a triplet) |
| 4.4 | Tremor rumble start (sharp attack), dust hiss |
| 4.6 | Alarm tone (loop, low, 1.2 Hz pulse) |
| 5.2 | Metal groan |
| 6.7 | Hatch burst and cable tear snap |
| 6.9-9.4 | Whip whooshes per swing; spark crackle per shower |
| 7.6 | Big electrical crack, ring short buzz |
| 9.4-9.75 | Beam gutter (stutter) |
| 9.75 | **Everything cuts: 0.3 s silence** |
| 10.5 / 10.7 | Clang / bounce tick |
| 10.8-11.7 | Roll grind, settle tock |
| 12.0-14.6 | Grit trickle, distant alarm, spark crackles |
| 15.9-16.6 | Power-up hum rising |
| 16.8 | Servo chirp |
| 19.0 | Spark crackle overhead |
| 19.4 on | J-cut into the Level 1 ambience |

---

## 3. "The teleporter" (target 15.5 s, after Level 5, then Level 6)

### What's wrong now
- **It repeats gameplay.** Level 5 already ends with the player rolling Rivet onto the live pad and the
  exit zap taking him (`sim.exiting`, the shrink and pop). The cutscene then goes back in time to the pad
  powering on and shows him rolling on again. Start the scene **after** he's gone.
- Rivet isn't in the opening shot, and the streak in shot 2 is white-blue, not green.
- The wreck's tentacle tips still glow white-blue (visible in the shot 0 still): a dead machine with live
  lights. Turn all of the wreck's emissives off except the one lens that dies in shot 1.
- Arrival: the whole warehouse frame is tinted green by the pad, so the skylight shafts (the warehouse's
  signature pale green beams cutting the dark) barely read, and the crates look green. The arrival pad's
  pylon emitters read lit even though they're the "dead" pad.
- Arrival is shown twice: the cutscene materialises him, then Level 6 does `TeleportPop` and flares the
  pad again on load.

### Shot list

| # | Time | Camera | What animates | Light | Sound | Out |
|---|---|---|---|---|---|---|
| 1 Aftermath | 0.0-4.2 | Opens **on the green flash** of the gameplay exit zap. Wide of the well from low front-left: cam (-0.8, 0.7, -6.5) looking at (0.4, 1.4, 0.8), FOV 40. **Slow crane up and back** to cam (-0.4, 2.0, -7.4) by 4.2, eased. | The pad's green column **still standing where Rivet left**, fading over 3 s (alpha 1 to 0.25). The wreck: smoke rising, one tentacle **twitching** twice (a 0.15 s shiver at 0.9 and 2.1 s). At 2.6 s the Watcher's **last lens** flickers magenta three times and **dies** (emission to 0, a small spark puff). | The magenta lens light dies at 2.6. After that, all the colour in the frame is the green column: the colour story hands over. Key light on the wreck (existing), and the emergency lamp stays dull red. | Starts with the end of the zap (tail of `tele1`), a column hum, wreck creaks, the **lens dying**: a descending electronic whine with a click at 2.6. | Continuous |
| 2 Up the column | 4.2-7.8 | **Tilt up the column** from the pad (4.2-5.0), then **crane straight up the shaft**, accelerating (y +0 to +10 u by 7.6, ease-in). FOV 40 to 46 over the climb (a subtle stretch). | Shaft set (new, cheap): two facing walls of `VaultPanels` 1.6 u apart plus a green emitter `Torus` ring every 2 u. The **green streak** (Rivet stretched 0.2 x 6 x 0.2, as now, but tinted green: `TeleGreen` additive) **overtakes the camera from below** at 6.2 and pulls away up the shaft. Each ring **flares green** as he passes (0.25 s decay). | Shaft dark apart from ring flares and the streak; the flares travel up the walls with him. Motion blur (camera-only) on during the climb if available. | Rising whoosh pitched up (from `tele1`), a short "zip" per ring pass, getting faster. | **Green-white flash at 7.6-7.8** (the streak hits the top), a 3-frame flash cut |
| 3 Arrival | 7.8-12.6 | Warehouse corner, 3/4 from front-left: cam (-1.6, 1.0, -4.2) looking at (0.1, 0.7, 0.6) (arrival-local), FOV 36. A slow drift right (0.05 u/s) and calm handheld. | 7.8-9.0: **stillness**: the dead pad under dust, motes in two skylight shafts. 9.0: dust lifts off the pad in a ring, the pylons stutter (dead amber-green, not full green). 9.4: **the column punches down** from above (reverse of the departure: a streak descending in 0.2 s). 9.6: Rivet **condenses** from the streak (scale y 6 to 0.8, squash, then 1.0, with a 0.12 u bounce), sparks shower, and a **radial dust ring** blows out across the floor (a flat ring of `Dust` particles, speed 1.2 u/s). 10.4-12.0: he **looks around**: yaw 30° left (0.4 s), holds, 45° right (0.5 s), then **pitch up 15° toward the skylights**, holds 0.6 s. | Pad flare peaks at 9.6, decays over 2.5 s **to dead** (matches `UpdateArrivalPad`). **Green stays local**: pad light range 2.5 u, not the whole frame. The skylights do the main lighting: pale green-white shafts at alpha ~0.22 against an 84%-dark warehouse. Eye: green while condensing (matches the gameplay exit), **back to blue at 11.0**. | Warehouse wind, stillness. 9.0 pad stutter buzz, 9.4 descending zap, 9.6 pop and spark crackle (`tele2`), dust whoosh. 10.4 and 10.8 servo ticks on the look-around. | Continuous |
| 4 Hand-off | 12.6-15.5 | Eased **crane and swing** from the 3/4 to the gameplay frame of Level 6 (side-on, rotation identity, FOV 30, 10.08 u) by 14.6. Bars out 14.4-15.2. | Rivet turns to face right and starts rolling at 14.6 toward the level, at game speed. Control at 15.5. | Settles into Level 6's look (`LevelLook` 5: the warm dock-door spill on the right). Warm light ahead of him is a good "way forward" cue. | J-cut into the Level 6 ambience. | **No cut** into gameplay |

### Hand-off into Level 6
Stage shot 3 and 4 in **Level 6 itself** (the same method as intro option A): the arrival pad is already at
`checkpoints[0]` (`BuildArrivalPad`), with skylights and crates. Load Level 6 under the shot 2 flash, run
shot 3 with a cutscene camera in the level, then let shot 4's camera land on the gameplay camera. For the
story entry, **remove the `TeleportPop` call and the pad's own flare on load** (the cutscene has done the
arrival), or play them at 9.6 s as the cutscene's materialisation. Either way they happen once.

If that is too much for one pass, the fallback is to keep the separate arrival set, retune it to the
warehouse look (skylights brighter, pad light range 2.5 u, pylon emitters off), and **end the cutscene at 9.4
on the descending streak**, in the gameplay frame, so Level 6's existing pop is the materialisation.

### Sound cue table (teleporter)
| t | Cue |
|---|---|
| 0.0 | Zap tail, column hum (fades over 3 s) |
| 0.9, 2.1 | Tentacle twitch creaks |
| 2.6 | Last lens dying: descending whine and click |
| 4.2-7.6 | Rising whoosh; ring "zips", accelerating |
| 7.6 | Bright zap at the top (flash) |
| 7.8 | Warehouse wind (loop) |
| 9.0 | Pad stutter buzz |
| 9.4 / 9.6 | Descending zap / materialise pop and sparks, dust whoosh |
| 10.4, 10.8 | Servo ticks (looking around) |
| 12.6 on | J-cut into the Level 6 ambience |

---

## 4. Rooftop: "The beacon" (target 19 s, after Level 16, then Level 17; replays end on the title)

### What's wrong now
- Rivet's own core light floods the parapet in front of him in both over-the-shoulder shots: a blue hot spot
  in the lower middle of the frame that pulls the eye away from the city. In shots from behind him, set the
  core light to 0 (his face points away; it can't be lit from the front).
- In shot 1 he's cropped by the bottom bar and barely visible; his "turn" doesn't read.
- The beacon rises on screen **left**. Rivet travels right; the call should come from the direction he's
  going.
- The final front view blows out to white-green, the pulse ring is so big it reads as a frame (it crosses
  the letterbox), and the beacon isn't in the shot, so we don't see what he's reacting to.
- There's no moment of arrival: he's already at the parapet, so we never get "seeing the world for the first
  time".

### Set changes
- **Move the beacon to the right**: from x -38 to about **x +34, z 150**, so it stands between two mid-row
  towers on the right third of the over-the-shoulder frame.
- **A beacon key light on Rivet for the front view**: a green directional or wide spot, intensity 1.2, from
  screen right-behind the camera, motivated by the beacon. Also a faint green lift on the haze quad nearest
  the beacon (alpha +0.05, tinted toward `EyeBeacon`), so the beacon touches the world.
- **A stair-house door** (dark recess, 0.6 x 0.8 u) on the stair house's right face for him to roll out of.
- Keep the core light at 0 in shots from behind (note above).

### Shot list

| # | Time | Camera | What animates | Light | Sound | Out |
|---|---|---|---|---|---|---|
| 1 Out onto the roof | 0.0-3.6 | Low tracking shot from the side: cam at y 0.3, 1.6 u to his front-left, **dollying right with him**, looking slightly ahead of him, FOV 36. | Fade up from black (0.6 s). Rivet rolls out of the stair-house door (left of frame) to the right at 1.8 u/s, **slows** as he gets near the parapet, and stops at 3.2 with a small forward rock (0.15 s). We see the parapet and dark sky past it, not the city yet. | Moonlight rim (existing), a sodium-orange city glow from below the parapet edge, an ochre sky band. | The interior hum (Level 16's ambience) cuts to **open wind** as he passes the door (a reverb change from inside to outside). Roll grind on the roof gravel. | Continuous |
| 2 The city | 3.6-8.6 | **Crane up and over his shoulder**: from cam (1.0, 0.35, 2.4) up to cam (1.1, 0.95, 1.6), looking at (0, -1, 60), reveal finishing by 6.4, then hold. FOV 44. | The city revealed past the parapet. Ash drifts, fires flicker, smoke pillars move. Rivet small in the lower-left third. He **scans slowly** (yaw -15° to +10° across 6.5-8.4). The eye stays blue at 0.6 power (subdued). | City as now (haze rows, lit windows, two fires). Core light 0 (he faces away). | Wind, a distant structural groan at 5.0, faraway debris falling at 7.2. No music. | Continuous |
| 3 The beacon | 8.6-12.0 | Same over-the-shoulder, then a slow push toward the beacon past Rivet (0.25 u forward by 12.0). DOF: rack focus from Rivet to the city as the beacon rises (8.9-9.6). | 8.9: a **green beam punches up** from the far ruins at x +34 (rise 0 to full in 1.0 s, ease-out), then pulses slowly (scale ±6%, 0.5 Hz). 9.2: Rivet **notices**: a quick anticipation (pitch back 4°, 0.1 s), then **turns to it** (yaw to +28° in 0.45 s, overshoot 3°, settle). | Beacon point light rises with it (existing). The haze near it takes on green. | 8.9: a deep, distant **tone** with a slow attack (the beacon's own voice) and a soft rising harmonic. 9.2: Rivet's servo turn. | Hard cut **at 12.0 on the end of his settle** |
| 4 His eye | 12.0-16.2 | **Front view (reverse)**: cam 1.0 u in front of him, slightly low (y 0.32), looking at his face, FOV 30 pushing to 27. The beacon is behind the camera, so its green lights him from screen right. DOF on (background city soft). | 12.4-13.2: the eye flickers (blue to dim and back, three blips). 13.4: it **turns green**, and the antenna turns green with it (power to 1.1, capped). Rays fade in at 13.6 (alpha 0.14 max). **Two** pulse rings only, at 13.4 and 14.4 (radius 1.1 to 2.0x his body, not 3.3x as now, alpha 0.5 to 0), then none. 14.8: he **leans forward** 8° (pitch, 0.4 s): resolve. | The beacon key light (green, from the right) and moon rim. Keep his core light at 0.2x here. | 12.4: crackles of the flicker. 13.4: a **resolving chord** (warm major, swells over 1.5 s) with a soft pulse on each ring. | Hard cut **at 16.2** |
| 5 He goes | 16.2-19.0 | Wide, high, from behind and right: cam (2.4, 1.6, 0.4) looking at (6, -2, 60), FOV 46. Static, calm handheld. | Rivet rolls right along the parapet toward a gap / roof edge on the right and **drops out of frame** at 17.4 (toward the streets: Level 17). The beacon holds in the distance, pulsing. | The same as shot 2, with the green beacon. | The chord resolves into wind. One beacon pulse at 18.2 bridges into Level 17's ambience (J-cut). | **Fade to black** 17.8-19.0, then Level 17 (or "TO BE CONTINUED" / title when replayed) |

Level 17 starts at street level, so a match cut isn't possible. A fade is right here: it's the end of an act.
**Flag for Backdrop.cs / CityVisuals:** keep the green beacon visible on the horizon of the Act Three city
backdrops (small, on the right), so the goal from this scene stays in view during play.

### Sound cue table (rooftop)
| t | Cue |
|---|---|
| 0.0 | Interior hum (end of Level 16) |
| ~1.0 | Hum cuts to **open wind** at the doorway |
| 0.6-3.2 | Roll grind on gravel, stop |
| 5.0, 7.2 | Distant groan, distant debris |
| 8.9 | Beacon tone (slow attack) and rising harmonic |
| 9.2 | Servo turn |
| 12.4 | Eye flicker crackles |
| 13.4 | Resolving chord; pulses at 13.4 and 14.4 |
| 16.2 on | Wind; beacon pulse at 18.2 into the Level 17 ambience |

---

## 5. The Watcher's descent (Level 5, approved storyboard; brief notes)

From the stills at 0.6, 3.2, 4.3 and 5.6 s:

1. **Use the cutscene language.** Slide the same letterbox bars in over 0.4 s at the start of the descent
   and out at the end, and hide the HUD (the "Sound: on (M)" button sits in the frame). The player should
   recognise "this is a scene" from the bars alone.
2. **Hide or dim the tutorial signs during the descent.** "SLAM ITS TENTACLES" is on screen in the opening
   and closing frames and gives away the fight before the monster appears. Fade the signs in after the
   descent ends; the banner already teaches the same thing.
3. **The lenses first.** The descent should open on the Watcher's magenta lenses in the dark: the same
   cluster as the intro (three high left, two right) lighting up before the body arrives. That pays off the
   intro's foreshadowing with no words.
4. **Rivet's reaction.** Rivet is barely visible in these frames. At the eye snap (3.8 s), turn his eye
   **red** (aggression; `EyeRed`, the same as being threatened in play) with the antenna, for the rest of the
   descent. If the framing allows, a 0.4 s push-in (FOV 30 to 27) on the eye snap adds punch; keep the
   gameplay frame otherwise.
5. Rotational shake on the jolt (2.6 s) and eye snap (3.8 s), the same as in the cutscenes, instead of
   translation only.

---

## 6. Priority order for implementation

1. Timeline system: one clock per scene, persistent Rivet, eased camera keys, events (section 1, notes 1-3).
   Everything else depends on it.
2. Intro: the cable sequence and the continuous drop / roll-off, then the axial close-up with an unchanged
   pose, then the hand-off into Level 1 (option A) with the new spawn at x ~250.
3. Teleporter restructure: start after he has gone (no repeat of gameplay), wreck lens dies, climb, arrival in
   Level 6, a single materialisation.
4. Letterbox, skip hint and grade volume (section 1, notes 4-6), and the blowout caps.
5. Rooftop: beacon on the right, no core-light hot spot, the door roll-out, crane reveal, the green eye with
   two rings, fade to Level 17.
6. Descent polish (section 5).
7. Audio cue split (all the tables above) with the audio engineer.

## 7. Docs to update (for whoever owns the docs)

These change the design and need to go into the spec, storyboard and changelog with new version numbers:

- **Spec section 8**: cutscenes are no longer "still images with progress dots and an amber advance button".
  They're in-engine animations that play by themselves, with a hold-to-skip prompt.
- **Spec section 22**: rewrite the shot lists of all three scenes as above (intro: tremor, cable drop and
  flail, short, drop, roll-off, wake, roll out under the cable into Level 1; teleporter: starts after the exit,
  the last lens dies, the climb, arrival in Level 6; rooftop: door roll-out, beacon on the right, green eye,
  he goes).
- **Level 1**: story-first spawn at x ~250; the cable's sway decays from large at the start.
- **Level 6**: no `TeleportPop` or pad flare on story entry (the cutscene does it).
- **Act Three backdrop**: the green beacon on the horizon.
- **Storyboard**: `Docs/DeepStorage_Cutscenes_Storyboard_v0.2.png` becomes v0.3 with the new intro and
  teleporter frames; the rooftop needs a board too.
- **CHANGELOG.md**: the conversion to in-engine animated cutscenes, plus the decisions above.
