# Level 11, The Broken Streets: Flow Review

Version 1, 16 October 2026. Reviewed against build v0.5.2 (`Assets/Scripts/Sim/Levels.cs`, `BrokenStreets()`, lines 415-444).
Author: game designer. This is a review only. I changed no game code, level data or assets.

Positions are in prototype pixels: x runs right, y runs down, and the street is at y 460. Each note is tagged with how it was checked:

- **[Computed]**: worked out from the level data and the sim constants.
- **[Inferred]**: a design judgement about how it will feel. These need a playtest.

I ran no new sim experiments.

---

## Top 5 suggestions

1. **High. Checkpoint 4440 respawns Rivet 50 px from the pack of three.** Scampers go back to their start positions on every respawn. After a death to the pack, Rivet reappears inside the one group that can kill him. Shift the pack right and add a short respawn grace period (section 4).
2. **High. The first Scamper meets Rivet as he comes off the car, 300 px before the first deep crack.** The sign that explains it is off screen by then. Move the lone Scamper onto the start street, on screen under the sign (section 2).
3. **High. Static Burst appears with no unlock moment.** The game has no banner and no sound for it, and the rooftop scene doesn't hint at it. Show the standard unlock message when Level 11 first loads, and let the rooftop's green flare be where the power comes from (section 1).
4. **Medium. Three hard things stack in 600 px.** The end of the first debris zone, the widest crack (280 px) and the pack of three all sit between x 3900 and x 4500. End the debris 200 px before the crack so the crack jump is never taken under falling chunks (section 3).
5. **Medium. The tremor lesson is down to luck.** The first tremor is on a 12 s clock, not tied to where Rivet is. A player can cross the first debris zone with no tremor at all, or meet the first chunks before reading the sign. Start the tremor clock when Rivet reaches the van roof, and move the sign there (section 3).

---

## Beat map (as built)

| x range | Beat | New in Act 2? | Can kill? |
|---|---|---|---|
| -60 to 560 | Start street, signs at x 150 (Burst, stomp) | Static Burst | No |
| 560 to 980 | Car: 80 px step, roof 135 high | Wrecks | No |
| 1000 to 1280 | **Lone Scamper** | Scampers | No (one only slows) |
| 1300 to 1460 | **Crack 1**, 160 px | Deep cracks | Yes |
| 1900 to 2080 | **Toxic pit**, 180 px | Toxic waste | Yes |
| 2150 to 2650 | Pack of 2 | | No |
| 2700 to 3340 | Van: 110, 190 and 250 px steps | | No |
| 3380 to 4080 | **Debris zone 1** (sign at 3440) | Tremors | Yes |
| 4100 to 4380 | **Crack 2**, 280 px | | Yes |
| 4450 to 4950 | **Pack of 3** (can overwhelm) | Overwhelm | Yes |
| 5000 to 6480 | Car, then bus (135 px step: double jump) | | No |
| 5500 to 6450 | Debris zone 2, over the bus roof | | Yes |
| 6480 to 6900 | Drop to the street, exit | | No |

**What works:** the level has a good ramp built in, and the fixes below are about order and spacing, not content.

- Packs grow 1, 2, 3.
- Gaps grow 160, 180, 280.
- The wrecks build from single-jump steps (car, van) to a double-jump step (car roof to bus roof, 135 px against a single-jump rise of about 126). The single jump misses that step by only a few pixels, which invites the double.
- The orbs over the cracks and the pit trace the jump arcs.
- The orbs inside the Scamper strips and under the debris are fair bait.

The problem is the first 1,500 px, which bring in five new things (wrecks, Scampers, Burst, cracks, toxic waste) faster than the signs can teach them.

---

## 1. Handover from the rooftop scene

**1.1 Static Burst has no unlock moment. High.**

- **Problem:** in Act 1, every power arrives with the bay's 2.3 s infusion, an unlock message and a fanfare. Static Burst is simply switched on when the level loads.
  - `Levels.BurstFrom(i)`, Levels.cs:54
  - `NewSimFor`, RivetGame.cs:217
- **Evidence:** the only teaching is a wall sign at x 150, "PILED ON? F: STATIC BURST" (Levels.cs:434). The rooftop scene ends on "Rivet's eye flared green" (Cutscenes.cs:29) and never connects that to a new power.
- **Change:**
  1. On the first load of Level 11 in a story run, play the existing unlock banner and sound (the `SkillUnlocked` path, RivetGame.cs:984 and 1093). Suggested text: "STATIC BURST: F / Y. Throws off robots that pile on. Stuns any close by." Show it for 4.5 s, the same as a bay.
  2. In the rooftop's third shot, have the green flare crackle into the Burst's forked arcs for about 0.5 s. That way the power visibly comes from the beacon.
- **Why not make the player earn it with orbs in Level 11:**
  - A chamber before the first Scamper would sell a power before the player has seen why it matters.
  - Level 12 already has a chamber, so two levels running would each have one.
  - If Matt wants it earned, the better place is a bay at the top of Level 10, costing 15. Level 10 holds 20 orbs, which leaves 5 spare, and the orbs in Levels 8-10 currently buy nothing. That change belongs outside this level.

**1.2 The jump in place from roof to street. Low.** The scene leaves Rivet high on the warehouse roof, and Level 11 opens with him already standing in the street at x 60.

- **Change:** start him on a 60 px rubble ledge at x -60 to 120 that slopes down to the street by x 260. The first second of play is then "coming down from the warehouse". This is a visual and continuity fix; the ledge can't kill him.

---

## 2. Scampers and Static Burst

**2.1 The first Scamper shows up off screen from its sign, next to a deadly crack. High.**

- **Evidence [Computed]:**
  - At spawn the camera shows x -140 to 820 (camX = x - 0.42 x 960). The lone Scamper starts at 1140 (`Pack(1000,1280,1)`, Levels.cs:429), off screen.
  - It senses Rivet within 380 px across and 150 px up and down (RivetSim.Scampers.cs:17). That happens while he is on the car roof (x 760 or more, y 307).
  - By then the x 150 signs have left the screen.
  - It catches him as he rolls off the car at about 1000, 300 px before crack 1 (1300 to 1460).
  - One clinger cuts speed by 22% and jump by 12% (line 20). A single jump then reaches about 190 px across a 160 px crack. That is only 30 px of margin on the player's first grab.
- **Change:**
  - Move the lone Scamper to **`Pack(400, 540, 1)`** (start x 470). It is then on screen with the signs and on flat street, with the car behind it as a wall.
  - It is 410 px from spawn, so it doesn't notice Rivet until he moves.
  - Let crack 1 stand alone in the empty 980 to 1300 stretch, so each new thing gets its own beat.
- **Player experience:** the first grab happens where it costs nothing, right under the instruction for getting free. One press of F throws the Scamper off with full feedback. Then comes the first crack, alone.

**2.2 The stomp sign is a lesson too early. Medium.**

- **Evidence:** "LAND ON ONE TO FLATTEN IT" is at x 150 (Levels.cs:435). The natural stomp is the toxic-pit jump: the pair at 2150 to 2650 senses Rivet from x 1810, rushes to the strip edge at 2150 and leaps as he lands. **[Computed]**
- **Change:** move that sign to **(1650, 300)**, just before the pit. Keep "PILED ON? F: STATIC BURST" at x 150 beside the moved lone Scamper.

**2.3 A pile you carry turns crack 2 into a death you can't explain. Medium.**

- **Evidence [Computed]:**
  - With 2 clingers, Rivet rolls at 213 px/s and jumps at 0.76 strength. A double jump then covers about 190 px. Crack 2 is 280 px.
  - He can still climb the van with 2 clingers (the double reaches about 128 px against steps of 110, 70 and 60). So a player who never bursts the pair carries them through the debris zone and then falls short at crack 2.
- **Change:** this is a fair exam once 2.1 is in. Give it a cue: a strained creak or a heavier rolling sound per clinger (audio-engineer), and lower the eye glow per clinger (art-director). Then the player knows he is weighed down before the jump, not after the fall.

---

## 3. Hazards: cracks, pit, wrecks, tremors

**3.1 Debris, the widest crack and the pack of three overlap. Medium.**

- **Evidence [Computed]:**
  - Debris zone 1 runs from 3380 to 4080, and crack 2 starts at 4100.
  - Chunks are aimed at x + vx × 0.9 ± 150 (RivetSim.Tremors.cs:13 and 47-50). At 380 px/s they land around the take-off point of the 280 px jump.
  - That jump needs either a long run (a single jump reaches 280 px only at full cruising speed) or a well-timed double.
  - Debris makes players brake, and a braking player arrives slow.
- **Change:** shrink zone 1 to **`new(3500, 3900)`**. The orbs at 3600 and 3850 stay as bait under the debris, and the last 200 px before the crack are clear.

**3.2 The first tremor isn't placed. Medium.**

- **Evidence:**
  - `tremorPeriod = 12, tremorLength = 3.2, tremorPhase = 0.6` (Levels.cs:431). The first shake is at 4.8 to 8.0 s, when a typical player is around crack 1 or the pit, far from any debris.
  - The next is at 16.8 s, wherever the player happens to be.
  - Debris zone 1 takes about 3 s to cross, and tremors cover 27% of the clock. So the "TREMORS! WATCH ABOVE" lesson may not happen at all, or a chunk may already hang before the sign is read. **[Inferred]**
  - A screen shake during the crack-1 jump also hurts readability.
- **Change:**
  - Add a per-level `tremorStartX` (about 15 lines of sim work, for the lead-engineer). For Level 11 set it to **3000**, so the clock starts when Rivet is on the van roof. The first chunks then hang over the empty street below while he watches from safety.
  - Move the sign to **(3050, 100)**, above the van roof line, so it is read up there.
  - Periodic tremors start from that moment.

**3.3 The wrecks ramp well. No change.** The car's 80 px step and 135 px roof, the van's 110, 70 and 60 px steps, and the 135 px car-to-bus step together teach "climb, then double-jump the big one". Nothing here can kill Rivet.

**3.4 Harmless fires sit on the rolling line. Low.**

- **Evidence:** the fires at (745, 325) on the car roof and (5900, 190) on the bus roof are "no harm" (LevelDef.cs:54). Both sit where Rivet rolls, and the orb at (745, 280) hangs in the first one's smoke.
- **Change:** players dodge fire on instinct. Move them to **(1100, 460)** (the empty street after the car) and **(6560, 460)** (beside the bus). Alternatively, keep fire visibly off the drivable surface (art-director).

---

## 4. Checkpoints

| Checkpoint | Next hazard | Nearest Scamper start | Inside debris range? |
|---|---|---|---|
| 60 | lone Scamper | 1140 (470 after 2.1) | no |
| 1520 | pit, pair | 2190 (670 px) | no |
| 3420 | debris, crack 2 | none | **yes** (zone 3380+) |
| 4440 | pack of 3 | **4490 (50 px)** | no |
| 6560 | exit | none | edge only |

Spacing is 1460, 1900, 1020 and 2120 px.

**4.1 Respawning into the pack of three. High.**

- **Evidence [Computed]:**
  - On respawn, `SpawnAt` calls `ResetPowers`, which resets every Scamper to its start (RivetSim.cs:151-157). The pack of three restarts at 4490, 4700 and 4910.
  - Rivet reappears at 4440, inside leap range (135 px) of the first Scamper. It grabs him about 0.4 s after the 0.35 s sense twitch.
  - The second Scamper arrives at about 1.2 s, while the Burst may still be cooling down. `burstCool` is not reset on respawn (RivetSim.Powers.cs:59).
  - Overwhelm takes 3 clingers.
- **Change:**
  1. Shift the pack to **`Pack(4640, 4990, 3)`** (starts at 4680, 4835 and 4990; the car begins at 5000). The nearest Scamper is then 240 px from the checkpoint, about 1.1 s before its first leap.
  2. Add a **1.5 s respawn grace**: Scampers don't sense Rivet and no debris is aimed at him.
  3. Reset `burstCool = 0` in `ResetPowers`.

  Items 2 and 3 are small sim changes for the lead-engineer and protect Levels 12-13 too. There, checkpoints sit 20 to 180 px from packs.

**4.2 Checkpoint 3420 sits in the debris zone. Low (fixed by 3.1).** With zone 1 starting at 3500, a standing respawn is outside the aim spread except for its 70 px edge, and the grace period covers that.

**4.3 Long last stretch. Medium.**

- **Evidence:** from 4440 to 6560 (2120 px), the player faces the pack of three, the car, the double-jump step to the bus, and 1,000 px of bus roof under debris zone 2. A chunk on the far end of the bus sends him back through the pack.
- **Change:** add a checkpoint on the bus roof at **(5560, 190)**, and start debris zone 2 at **5700** (`new(5700, 6450)`). The orb at 5700 stays as bait.

---

## 5. Orbs

- **Count:** 20, every one on the main line, all verified collectable (ActTwoTests `ActTwo_EveryOrbCanBeCollected`).
- **Spare against the Level 12 chamber:** 20 + 18 (Level 12 before its chamber) - 35 = **3 spare** with an empty wallet. The code comment says two. Either way, it meets Matt's one-or-two-spare rule.
- **In practice:** players carry up to 82 orbs from Act 1. A 70% collector reaches the chamber with about 58. Level 11's orbs only gate Glide when Level 11 is picked from the title with an empty wallet, because the title top-up applies only to levels with a bay (RivetGame.cs:236-239). The rule holds even then. **[Computed]**
- **Placement:** good.
  - The crack and pit orbs (1380, 1990, 4240) trace the jump arcs.
  - The orbs in the Scamper strips (2350, 2560, 4560, 4700) and under the debris (3600, 3850, 5700, 6100) are risk-for-reward.
  - Two adjustments follow from the changes above:
    - After 2.1, the orb at 300 sits beside the lone Scamper. Leave it; it pulls the player into the lesson.
    - After 4.1, the orb at 4560 is between the checkpoint and the shifted pack, a safe first pickup. Move the orb at **4700 to 4800** so one stays in the pack as bait.
- **Optional:** none of the 20 orbs are off the main path. One high orb on a ruin ledge reached from the bus roof would give skilled players something to look for. **Low.**

---

## 6. Difficulty and pacing

- **Act 1 comparison:** the Act 1 review rated Level 10 a 6, and in its sealed shaft nothing can kill Rivet.
- **Level 11 as built: about 7 [Inferred].** It brings in more new things than any Act 1 level, which brought in one or two each. Its hardest moment (4.1, a respawn loop) is unfair rather than hard.
- **With 2.1, 3.1, 3.2 and 4.1: about 5 to 6.**
  - The level now reads as a teaching sequence: grab and Burst, crack, pit and stomp, pair, van, tremor, wide crack, three, wrecks to the bus.
  - The danger arrives one item at a time.
  - That suits the opener of an act whose second level gives Glide.
- **Length:** 7,200 px, a little longer than Act 1's horizontal levels (4,900 to 6,800). With five checkpoints, that is fine.

---

## Follow-up for whoever implements

- Re-run `Level11_RunsThroughToTheExit` and the orb, Scamper-strip and debris tests after any change.
- Add three tests:
  - no Scamper starts within 240 px of a checkpoint;
  - no checkpoint is within 150 px of a debris zone;
  - Burst is ready on respawn.
- Spec v1.10 doesn't cover Act Two yet. Level 11's teaching order, the tremor trigger and the respawn grace belong in the Act Two section (with an archive copy and a CHANGELOG entry).
- The lead-engineer reviews 3.2 and 4.1. The art-director checks the sign positions, the fires and the pile cue. The audio-engineer handles the clinger weight sound.
