# RIVET changelog

Builds and documents are versioned separately. Every build zip and every document carries its version in its file
name, and each release is tagged in git (`build-v0.2.3`, `spec-v1.2`, `model-sheet-v3.1`, ...).

- **Builds:** `Builds/RIVET-Windows-vX.Y.Z.zip`. The version also shows at the bottom of the title menu
  ("Build vX.Y.Z", from Unity's Player Settings version).
- **Documents:** the current version of each lives in `Docs/` (`Rivet_Design_Specification_v1.2.pdf`, ...); every
  earlier version moves to `Docs/Archive/` with its own number. The scripts that produce them are in `Tools/Docs/`.

Version numbers: builds use `major.minor.patch` (minor for new features, patch for fixes and tuning). Documents use
`major.minor` (minor for edits, major for a rewrite or a new concept).

## Builds

| Version | Date | Changes |
|---|---|---|
| 0.5.3 | 2026-10-16 | Act Two reordered (Matt): The Fallen Overpass, with the Glide chamber, is now Level 11 and The Broken Streets Level 12. Level 11 opens Act Two by teaching Scampers (a lone one under the Static Burst and stomp signs) and tremors (the first starts as Rivet reaches the street under the overpass). The chamber costs 16, paid from the level's own 18 orbs before it with 2 to spare. New Scamper pile rules (Matt): one on Rivet, no jumping but full rolling speed; two, no jumping and half speed; three or more, stuck in place until a Static Burst (no longer a death). Level 11 review fixes 1, 2, 4, 5 (Docs/Reviews/Level11_Flow_Review_v1.md, applied to The Broken Streets): a 1.5 s respawn grace when Scampers ignore Rivet and no debris is aimed at him, with Static Burst ready on respawn; the pack of three moved 200 px past its checkpoint; the lone Scamper on screen under the signs and the stomp sign before the toxic pit; the first debris stretch ends before the widest crack; tremors start at a set place (the van roof), with the sign there. 109 tests. |
| 0.5.2 | 2026-10-16 | Act Two fixes from Matt's playtest: the Level 11 orb stuck inside the wrecked van moves onto its bonnet (and two more found by a new test: one buried in Level 12's rubble slope, one inside Level 13's van cab). Level 11 has 20 orbs, so 3 are spare for Level 12's Glide chamber. The street now runs back behind the play strip, so the ruins and lamps stand on ground instead of floating, and they're only placed on solid, level street. New tests: no orb inside terrain or a vehicle; the chamber leaves orbs to spare (105 total). |
| 0.5.1 | 2026-10-16 | The Scamper model is in: concept v0.2 recoloured rusty red (Matt: the grey read too close to the Heavy Loader), rigged and animated in Blender with six clips (run, idle, leap, cling, tumble, and flung: flailing through the air), replacing the stand-ins. Static Burst is now how Rivet gets free of a pile (Matt): jumps no longer shake Scampers off, and a burst flings the whole pile off in different directions, spinning and flailing, and keeps them down 5 s once they land. Rivet has Static Burst from Level 11 on; Level 11's sign says so. 103 tests. |
| 0.5.0 | 2026-10-16 | Act Two, The Devastation: Levels 11-13 (The Broken Streets, The Fallen Overpass, The Burning Blocks) in the ruined city, after the rooftop scene. Deep cracks in the street, toxic waste pits, burnt-out cars, vans and a bus to climb (city prop kit, Tools/Blender/build_city_props.py), and tremors that shake chunks off the ruins: each hangs and trickles grit over a shadow for 0.75 s, then falls and smashes. New enemy, the Scamper (Corrupted Robot): small pack robots that chase Rivet and pile on; each one slows him and lowers his jumps, a third overwhelms him; a jump throws the top one off, landing on one flattens it (stand-in block figures until the concept is signed off: Art/Concept/Scamper_Concept_v0.1.png). Level 12's Upgrade Chamber sells Glide (35 orbs); its exit is on the overpass deck, reached by gliding back from the roof. City look: smoky dusk skyline, skeletal ruins, fires with smoke and embers, firelight; Rivet's eye turns red when Scampers come for him. Title grid holds 13 levels. 22 new tests (102 total). |
| 0.4.2 | 2026-10-16 | Static Burst hits match its arcs: it stays live for the 0.35 s its lightning shows, so an enemy that walks into it, or that Rivet rolls up to, is disabled too, and striking an already-disabled enemy restarts its 5 s (each burst hits an enemy once). Late hits get their own arc and the shock reaction plays on every hit; fork tips stay inside the 3 ft reach. 3 new tests (80 total). |
| 0.4.1 | 2026-10-16 | Static Burst reworked visually: forked lightning arcs strike out to the 3 ft reach (one the way Rivet faces, one to each enemy it disables, a couple more around him), with a white-hot flash that lights the room, a light at each arc tip and a swelling glow. Enemies it hits lock rigid for 0.55 s in a crackling lightning outline traced from their mesh, eye or optic overloaded white, then slump dark and spit falling sparks for about 2 s (ShockOutline). Gameplay unchanged: same reach, cooldown and 5 s disable. 77 tests pass. |
| 0.4.0 | 2026-10-16 | First enemy: the Heavy Loader (Corrupted Robot, variant A), modelled, rigged and animated in Blender (wander, idle, sense, attack). It wanders slowly, senses Rivet or an orb within about 3 units, converges and swings a two-arm haymaker with a long wind-up (hit at 0.85 s); only the smash kills, Shield blocks it, Static Burst disables it for 5 s, and it takes a double jump to get over. Sandbox: one Loader just past section 1's hill for a quick test, and a new section 9 (Corrupted Robots) with five more before the moved exit. The level editor can open and save the Sandbox (S tile in its picker), with a Threats group for Heavy Loaders, patrol bots, zappers and turrets; level documents now keep the test powers and these threats. 10 new tests (77 total). |
| 0.3.1 | 2026-10-13 | The Sandbox moves into the title screen's level grid as an S tile after Level 10 (the grid is now six across); Challenge mode gets its full-width button back. Rivet still starts the sandbox with every power. |
| 0.3.0 | 2026-10-13 | Sandbox level (title menu, Sandbox button): eight test sections, each easy then hard, for Roll, Jump, Magnetism, Double Jump, Wall Jump, Glide, Shield and Static Burst. New test powers in the sim (RivetSim.Powers): Wall Jump (jump at a wall in mid-air; slide down a wall you press into), Glide restored from the rolled-back rooftop prototype (hold G / RT after a jump, 70 px/s fall, 3 s per jump), Shield (hold C / LT, up to 2 s, 1 s cooldown), Static Burst (F / Y, disables bots within 3 ft for 5 s, 1.5 s cooldown). New threats for them: zappers, turrets and patrol bots (crawlers and drones), with visuals and synthesized sounds. Act 1 levels don't grant the new powers. 17 new tests (67 total). |
| 0.2.9 | 2026-10-12 | Charging bays are sealed in shimmering yellow energy: touching the wall with enough orbs drains the cost one orb at a time (about 2 s) into a vertical meter on the wall beside the bay, and the wall drops when the meter is full (RivetSim bay drain and energy wall, BayMeter, new drain and bay-open sounds; too few orbs takes nothing). Orbs dimmer so the cell's detail shows (glow light moved behind the cell). Acid dimmer so chains read against it. Transporter frame and field moved behind Rivet's plane, so he can't pass behind it. No words on crates, back walls (bay numbers) or the intro crate, which carries a warning symbol instead. Two new bay tests (50 total). |
| 0.2.8 | 2026-10-12 | Level surfaces made matte (SurfaceMatte: smoothness capped at 0.12, metallic at 0.3 on every lit level material except Rivet), so lights wash across them diffusely instead of leaving mirror-like highlights. Orb glows sit inside the room (behind the terrain's front faces), stay upright instead of spinning with the orb, and move out from walls they hug, so the Level 1 bonus orbs no longer light up the front of the left wall. |
| 0.2.7 | 2026-10-11 | Art pass (Docs/art-review.md items 1-15): stencilled sign plates; soft shadows (max 8 per level), Rivet's contact shadow, rim light and steel reflections; colour grade asset (Resources/RivetLevelVolume: ACES, split toning, lens-dirt bloom, grain); lit back wall, haze, skylight window cookies and floor pools, lamp cones; gameplay VFX (landing, collapse, death, checkpoint, power-on, bonk, double jump, speed sparks); orb bob and spark-to-wallet; surface textures, grime, worn paint, rust, crate stencils; one light signature per level; backdrop silhouettes; cutscene set dressing; steel UI panels and HUD polish. Before/after captures in Docs/Reviews/ArtPass. |
| 0.2.6 | 2026-10-11 | Rolled back to the synthesized wind ambience (same as v0.2.4); the Atmosphere001 track is removed from the project. |
| 0.2.5 | 2026-10-11 | Warehouse ambience is the Atmosphere001 track from the Music folder (streamed, looping, volume 0.5) instead of the synthesized wind. |
| 0.2.4 | 2026-10-11 | Cutscenes have no captions; catwalks lose their unanchored hanger rods (only lifts hang from cables); teleport beam centred in the transporter; charging bays show just the cost number and have no entrance frame, with a shimmering yellow energy field across the opening that Rivet rolls through. |
| 0.2.3 | 2026-10-11 | Version number on the title menu; red aggression eye colour defined for later levels. |
| 0.2.2 | 2026-10-11 | Rooftop caption reads "Rivet's eye flared green"; intro wake-up rays are blue. |
| 0.2.1 | 2026-10-11 | Face plate in steel, flush with the shell, stripes lined up with the band; blue eye with a matching antenna light (green when beaming out), also in the cutscenes. |
| 0.2.0 | 2026-10-10 | Rivet rebuilt from the model sheet (concept v2): face plate, iris lens, eyelid shutters with expressions, bent antenna, magnet emitter, charging hatch. |
| 0.1.3 | 2026-10-10 | Level signs hidden behind the title menu; leaking toxic barrels; acid drips from rising lifts. |
| 0.1.2 | 2026-10-10 | Quit button; teleport-out effect at the exit; charging-bay frame without the grey side slab. |
| 0.1.1 | 2026-10-10 | Visual effects pass (orb sparkle, bubbling acid, bay field, charge sparks, exit shimmer, eye glow); plain lifts with attached cables; ramp and walkway flicker fixed. |
| 0.1.0 | 2026-10-10 | First standalone Windows build: Levels 1-10, cutscenes, sound, Challenge Mode, level editor, backdrops. |

## Documents

### Design specification (`Rivet_Design_Specification_vX.Y.pdf`)

| Version | Date | Changes |
|---|---|---|
| 1.11 | 2026-10-17 | Matches build v0.5.3. Pages 27-29 rebuilt and six pages added (35 in all): section 16 Open Items (Act Two from Level 14, Flingers planned, Static Burst unlock, editor and Unity-era gaps); section 17 Sandbox with the quick-test Heavy Loader, section 9, the Sandbox in the level editor and Static Burst as lightning with a live hit window; new section 18 Corrupted Robots (Heavy Loader, Static Burst hit reaction, Flingers planned); new section 19 Act Two: The Devastation (city elements, tremors and debris, the Scamper and its pile rules, Levels 11-13, the spare-orb rule, testing). Contents, bookmarks and cover updated. Made with Tools/Docs/spec_v1_11.py and capture_act2.ps1 (act2_goto.cs). |
| 1.10 | 2026-10-13 | Section 17: the sandbox is opened from the level grid (S tile). Made with Tools/Docs/spec_v1_10.py. |
| 1.9 | 2026-10-13 | New section 17, Sandbox and Test Powers (pp. 28-29): the sandbox, the four test powers, the threats and the eight sections, with stills; contents and bookmarks updated. Made with Tools/Docs/spec_v1_9.py and capture_sandbox.ps1. |
| 1.8 | 2026-10-12 | Sealed charging bays with the orb meter (sections 5 and 6, new bay and orb thumbnails); intro crate described with a warning symbol; level, cutscene stills re-captured from build v0.2.9. Made with Tools/Docs/spec_v1_8.py and capture_stills.ps1. |
| 1.7 | 2026-10-12 | Section 10 Darkness row: level surfaces are matte (no mirror-like highlights); orbs light the room around them, never through a wall. Made with Tools/Docs/spec_v1_7.py. |
| 1.6 | 2026-10-11 | Section 10 rewritten for the art pass (lit back wall, grade, shadows, skylight cookies, haze, VFX); wall signs in section 6 are steel plates (new thumbnail); level stills (pp. 13-18), Challenge Mode stills (pp. 22-23) and cutscene stills (pp. 19-20) re-captured from the Unity build v0.2.7; overview says it is a Windows game built in Unity. Made with Tools/Docs/spec_v1_6.py. |
| 1.5 | 2026-10-11 | Audio section rolled back to the synthesized wind ambience (text identical to v1.3). |
| 1.4 | 2026-10-11 | Section 11 (Audio): ambience is the recorded Atmosphere001 track; effects stay synthesized. |
| 1.3 | 2026-10-11 | Cutscenes described without captions and stills re-captured; charging bay (yellow energy field, number-only cost) and freight lifts (plain platforms on two cables) updated in sections 5 and 6, with new thumbnails. |
| 1.2 | 2026-10-11 | New table in section 2, "Eye color as an emotional state indicator" (blue default, green purpose, red aggression). "3. Controls" moves to page 7; later pages, contents and bookmarks renumbered. Version line on the cover. |
| 1.1 | 2026-10-11 | Section 2 rewritten for Rivet concept v3 (flush steel face plate, band to the lens ring, blue eye, matching antenna light); "Eye light as a power gauge"; eye wording in the overview, cutscenes and visual style; cutscene stills and cover re-captured from the Unity build. |
| 1.0 | 2026-10-10 | Original specification of the browser prototype. |

### Model sheet (`Rivet_Model_Sheet_vX.Y.png`)

| Version | Date | Changes |
|---|---|---|
| 3.1 | 2026-10-11 | Eye colour section shows the three emotional states (blue, green, red); palette adds purpose green and aggression red. |
| 3.0 | 2026-10-11 | Redrawn from the game model: steel flush face plate, band to the lens ring, blue eye and antenna light, expressions, details. |
| 2.0 | 2026-10-10 | Original concept v2 sheet. |

### Turnaround (`Rivet_Turnaround_vX.Y.png`)

| Version | Date | Changes |
|---|---|---|
| 3.0 | 2026-10-11 | Redrawn from the game model (concept v3). |
| 2.0 | 2026-10-10 | Original concept v2 turnaround. |
