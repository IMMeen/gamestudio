# RIVET Act 1: Level Flow and Platform Placement Review

Version 1.0, 11 October 2026. Reviewed against build v0.2.6 and spec v1.5.
Author: game designer (platformers and game systems). This is a review only: nothing in the game, level data or spec was changed.

All positions are in prototype pixels (x to the right, y downward; the floor is y 460, smaller y is higher). Rivet is 36 px across, so he stands with his centre 18 px above a surface.

**How each note was checked**

- **[Tested]**: I ran the real movement code (`RivetSim`) in the Unity Editor with scripted inputs. Any proposed changes were applied in memory only and never saved.
- **[Computed]**: I worked it out from the level data and the movement constants.
- **[Inferred]**: a design judgement about how players will feel. These need a human playtest to confirm.
- None of this was watched in live play. I did not capture screenshots.
- The existing EditMode suite passes: 48 of 48 tests. **[Tested]**

---

## 1. Overall verdict

Act 1 is well built. The layouts match the measured reach, nothing I checked is out of range, and each power is bought just before the levels that need it. The flow has three real problems:

- **Two soft-lock traps in the orb economy.** One is in Level 1 and one is at Level 7's Double Jump bay. A player who misses orbs can end up stuck in front of a charging bay. The only way out is to quit to the title screen, and the game never says so.
- **The difficulty curve peaks at Level 7, then drops to its lowest point in Level 8.** The act ends on a medium-difficulty level, not a climax.
- **Two new skills are introduced straight into danger.** The first chain hangs over acid, and the first required double jump takes off from a collapsing gantry. Separately, buying Double Jump silently changes what Space does in mid-air. Level 10's sign doesn't mention this.

| # | Level | Teaches / tests | Difficulty (1-10) | Main issue |
|---|---|---|---|---|
| 1 | The Loading Floor | Rolling, momentum, ramps; buy Jump | 1 | Only 6 orbs can be reached before the jump, and the bay costs 6. Miss one and you are stuck. |
| 2 | The Abandoned Warehouse | First jumps, catwalks, rotting catwalks | 2 | Long and gentle with no signs. Fine as a breather, but under-taught. |
| 3 | The Freight Lifts | Riding lifts, acid | 3 | Acid arrives with no warning sign. The "descending lift" can be skipped. |
| 4 | The Chemical Vats | Lifts and acid harder; buy Magnetism | 4 | The red exit before the bay is unexplained, and the new power can't be tried out. |
| 5 | The Acid Hall | Chains: latch, swing, let go | 5 | The first chain is over acid with no safe practice. 12 identical swings. |
| 6 | The Sinking Lifts | Timed sinking lifts plus chains | 6 | 8 hazards in a row after the pillar with no checkpoint. |
| 7 | The Rotting Gantries | Everything so far, under pressure; buy Double Jump | 8 | The 50-orb bay can strand players. The opening rotting stair punishes jumps taken right at the edge. |
| 8 | The Stairwell Shaft | Vertical climbing | 2 | 18 identical single jumps, and the new Double Jump is never used. |
| 9 | The Rusted Stack | Double jump plus rotting gantries | 4 | The first required double jump takes off from a rotting gantry. |
| 10 | The Chain Tower | Chains in a shaft, climbing; finale | 6 | Space no longer latches (it now double-jumps), and nothing says so. |

---

## 2. Per-level notes

### Level 1: The Loading Floor (difficulty 1)

**1.1 Must fix: the Jump bay can become unaffordable with no way back.**

- Where: the practice-ramp orb at (865, 385), the three orbs that hang over the pits at (1815, 370), (3270, 360) and (4712, 360), and the bay at x 5800 (cost 6).
- What I found:
  - Holding right from the start collects exactly 6 orbs and reaches the bay with exactly 6. **[Tested]**
  - The practice-ramp orb can't be collected without jumping. Rolling over the ramp at any speed passes 32 px from it, and the pickup radius is 28 px. **[Tested]**
  - The orb above the exit ledge (5670, 320) and the four orbs on the left wall also need a jump.
  - So **6 orbs are reachable before the jump, not the 8 the spec says**, and the bay needs all 6.
- How players miss one:
  - The pit orbs hang on the ramp's launch arc. A player who lets go of Right while on the ramp (a natural, cautious reaction) still clears the pit but misses the orb. This happened in 5 of 5 tests. **[Tested]**
  - One approach speed also missed (a run starting from 700 px before ramp 1). **[Tested]**
- Why it hurts: without a jump, Rivet can't go back over a pit. Rolling off the right edge of a pit kills him and respawns him further right. A player who misses one orb reaches the bay with 5/6 and has no way to win the level. Their only escape is pressing Esc and picking Level 1 from the title, which quietly tops the wallet up. Nobody will discover that, and it would happen in the very first level.
- Fix (both parts):
  1. Lower the practice-ramp orb to **(880, 400)**. Holding right then collects it, giving 7 reachable orbs (tested in memory).
  2. Drop the **Jump cost from 6 to 5**.

  Together that leaves 2 orbs of slack. Also update the spec's "only 8 can be reached" line.

**1.2 Polish: the four bonus orbs on the left wall are not worth the trip.**

- Where: (-40, 290 to 380).
- Why: collecting them means going back about 5,800 px over three pits and then returning, roughly a minute of backtracking for 4 orbs. Most players won't. Meanwhile the level's new power is used only once, for the exit ledge.
- Fix: move the four orbs to float at **y 340 over x 5350, 5420, 5490 and 5560**, between the last checkpoint and the bay.
  - Rolling can't reach them: Rivet's centre rolls at y 442, 102 px below.
  - A standing jump can: it rises about 125 px. **[Computed]**
  - The result is a short jump practice right after "JUMP ▲" lights up, and it doesn't block the path to the bay.

### Level 2: The Abandoned Warehouse (difficulty 2)

**2.1 Should fix: rotting catwalks and checkpoints arrive without a word.**

- The first rotting catwalk at (960, 230) is a good, safe introduction: it hangs over the 340 plateau, so a collapse only drops Rivet onto concrete. **[Computed]**
- But no sign names the hazard. The over-pit rotting catwalks follow at (2980, 290) and (3400, 300).
- Fix: add a sign at **(900, 180): "RUSTED CATWALKS FALL. KEEP ROLLING."**

**2.2 Polish: the catwalk crossings are very easy.**

- The gaps between catwalks over the 2650-3800 pit are only 60-100 px, against a short-run single-jump reach of about 290 px. **[Tested]**
- That suits the first level with a jump. If you want L2 to carry a little more weight, widen one or two of those gaps to 140-180 px by narrowing the solid catwalks. A gap of that size is still well inside reach. **[Computed]**

### Level 3: The Freight Lifts (difficulty 3)

**3.1 Should fix: the first acid has no warning.**

- Where: the acid pit at x 1100-1400 and lift 1 at x 1170 (moving between y 480 and y 230 on a 5 s cycle).
- If the lift is up when the player arrives, rolling off the ledge at x 1100 drops Rivet straight into acid. That is likely to be the player's first acid death, with no warning.
- Fix: add a sign at **(900, 300): "ACID. WAIT FOR THE LIFT."**

**3.2 Polish: the "descending lift to the exit floor" can be skipped.**

- Where: lift at x 4880 (moving between y 340 and y 500).
- A running jump from anywhere in the last 100 px of the 4600-4800 ledge lands directly on the exit floor at x 5160. It worked for every take-off point tested. **[Tested]**
- It's a harmless shortcut, but the spec describes the lift as the route.
- My recommendation is to keep it as a speed-run shortcut and say so in the spec.
- If the lift must be mandatory, move the floor edge to about x 5220, then re-test both the skip and the lift-to-floor hop. I have not tested that variant.

### Level 4: The Chemical Vats (difficulty 4)

**4.1 Should fix: the red LOCKED exit in front of the bay reads as a dead end.**

- Where: the exit at (6560, 340) and the bay at x 6700-6780.
- Players are told to avoid red barriers, and nothing says to roll through this one.
- Fix: add a sign at **(6380, 250): "LOCKED. CHARGE MAGNETISM ▶"**, matching Level 1's "CHARGING BAY ▶".

**4.2 Should fix: Magnetism is bought but can't be tried until Level 5, over acid.**

- See 5.1. The cheapest fix is in Level 5.

**4.3 Polish: lifts, acid and catwalks are the same mix as Level 3.**

- What is new in L4 is the rotting catwalks over acid (x 1700 and x 4130). Make those the headline moments, for example by putting a lamp over each.
- The last lift (x 5320) can be skipped by jumping from the end of the x 5040 catwalk; this worked from 3 of the 4 take-off points tested. **[Tested]** That's harmless.

### Level 5: The Acid Hall (difficulty 5)

**5.1 Should fix: the first chain hangs over acid.**

- Where: the start floor (x -60 to 420) and chain 1 at x 580.
- The latch-swing-let-go lesson is taught by three signs, then tested straight away over a continuous acid pit.
- Fix: add a **practice chain at x 230, length 240** (anchor y 70) over the start floor.
  - In testing, Rivet jumps from the floor, latches, pumps the swing past 60°, and lands safely on concrete when letting go.
  - It never touches the floor or wall. **[Tested, in memory]**
  - It is 350 px from chain 580, the same spacing as the rest of the hall, so it becomes chain 1 of the crossing.

**5.2 Polish: twelve identical swings.**

- The chains sit every 340 px with lengths of 245-280. **[Computed]**
- The sign teaches climbing, but climbing is first needed in Level 10, five levels later.
- In the second half, make one chain short (for example x 3400 with length 180) and one long (x 3740 with length 320). The player then has to climb down to reach the next chain, which puts the climb lesson to use and varies the rhythm.
- The bot needs re-running after this change.

### Level 6: The Sinking Lifts (difficulty 6)

**6.1 Should fix: too long between checkpoints after the pillar.**

- Where: from the checkpoint at (2380, 430) to the end at x 4850. That stretch is 3 lifts, 2 chains, a lift, 2 more chains and a lift, with no safe ground.
- A death on the last lift (x 4590) costs about 8 hazards of replay.
- Fix: add a small **rest pillar at x 3640-3740, top y 430, with a checkpoint at (3690, 430)**, between chain 3580 and lift 3780.
  - The pillar top sits about 90 px below Rivet at the lowest point of chain 3580's swing, so the swing clears it. **[Computed]**
  - The bot needs re-running, since it also makes lift 3780 easier to board.

**6.2 Note: sinking-lift timing is fair.** **[Computed]**

- Landing on a lift at the top of its travel gives 1.4-2.2 s before it goes under.
- The tightest are the three-lift wave (x 2550, 2770, 2990) on a 4.5 s cycle: 1.41-1.57 s each.
- Chains are safe waiting points (Rivet can hang indefinitely), which is what keeps this fair.
- Keep the red "descending" beacon very readable. It's the only cue.

### Level 7: The Rotting Gantries (difficulty 8)

**7.1 Must fix: the Double Jump bay can leave players stuck.**

- Where: the bay at x 6120-6200, cost 50.
- The level holds 17 orbs. Across Levels 1-7 there are 114 orbs (110 without the Level 1 wall orbs), and the earlier bays take 26. **[Computed]**
- To afford Double Jump, a player must have collected about **67-69% of every orb in Levels 1-7**. Many of those hang over acid on chain arcs, and first-time players commonly get 50-65%.
- Arriving short shows "NOT ENOUGH ORBS 38 / 50". The exit is locked and out of reach, and there is no way back to earlier levels.
- The only escape is Esc to the title, then picking Level 7, which silently tops the wallet up to 50. **[Verified in code: `GoTitle` / `SelectLevel`]**
- Fix, in order of value:
  1. **Lower the cost to 35.**
  2. **Add 4 orbs each to Levels 5 and 6** (12 to 16, and 14 to 18; still under the 20 cap). Put them on the safe line, not on risky arcs.
  3. **Story-mode safety net:** when a level with a bay starts, top the wallet up to at least the cost minus half of that level's orbs. For Level 7 at a cost of 35, that is 27. **[Computed]**

  With changes 1 and 2, a player needs to have collected 60 of 122 orbs (49%) by the bay. With change 3 as well, nobody can strand themselves.

  This needs the lead engineer for the top-up rule. Also correct the spec's "a full run can carry up to about 100"; the real maximum at the Level 7 bay is 88. **[Computed]**

**7.2 Should fix: in the opening rotting stair, a jump from the edge overshoots.**

- Where: the floor edge at x 420, then rotting catwalks at (520, 420, width 140), (790, 380, width 140) and (1060, 340, width 130), then chain 1320.
- A full-speed, full-height jump from the last 50 px of the floor (take-off at x 370-400) overshoots the first catwalk and lands in acid every time. **[Tested]**
- Jumping right at the edge is what most players do, and the catwalk collapses 0.55 s after they land on it. This is the very first thing in the hardest level.
- Over 108 tested approaches (take-off points × pauses), 62 reached chain 1.
- Fix: move and widen the stair to **(560, 420, width 160), (830, 380, width 160), (1100, 340, width 150)**, and shift the three orbs right by 40 to (630, 380), (900, 340) and (1165, 300).
  - In the same 108 approaches, 75 reached the chain. **[Tested, in memory]**
  - Edge jumps now land. A jump taken too early (x 250) now falls short, and that kind of failure is easy to read.

**7.3 Should fix: no checkpoint for the first 2,700 px.**

- Where: from the start (60, 460) to the pillar at (3240, 430). That covers 3 rotting catwalks, 2 chains, a sinking lift, 2 catwalks and 2 more chains.
- Fix: add a **checkpoint at (2160, 330)** on the solid catwalk at x 2090-2230. It activates and respawns correctly on a catwalk. **[Tested, in memory]**

**7.4 Note:** the exit ledge (y 260) needs a 200 px rise, beyond a single jump (about 125) and within a double jump (about 217). The existing test checks this. Right after buying the power, this is good, safe practice.

### Level 8: The Stairwell Shaft (difficulty 2)

**8.1 Should fix: the newest power is never used, and the climb is one jump repeated 18 times.**

- Every step is 110 px up and 40 px across. **[Computed]**
- The floor is sealed and there is no acid, so a miss only drops one gantry. Nothing in L8 can kill Rivet. **[Computed]**
- That makes it the perfect safe place to learn Double Jump, but none of its gaps need it. The first required double jump is in Level 9, from a collapsing gantry (see 9.1).
- Fix:
  - Trim to about 14 gantries.
  - Make **two of the steps near the top 170 px tall instead of 110**, the same as Level 9's double-jump gaps. Shift every gantry above each one up by 60 px. Put a sign at the first: **"JUMP AGAIN AT THE TOP ▲▲"**.
  - A 170 px rise needs a double jump (a single jump reaches about 125 px; a double about 217). **[Computed]**
  - Re-run the climb bot after the change.

### Level 9: The Rusted Stack (difficulty 4)

**9.1 Polish (becomes Should if 8.1 is not done): the first double-jump gap starts on a rotting gantry.**

- Where: the take-off at (80, -90, rotting) to (400, -260), a 170 px rise.
- The double jump clears it with about 45 px to spare. **[Computed]**
- But the player gets two new demands at once: a double jump within 0.55 s of landing.
- The cost of failing is low (no death), and the climb bot passes with no falls. **[Tested]**
- Fix: swap the rot. Make (80, -90) solid and (400, 20) rotting, keeping "every third rotting".

### Level 10: The Chain Tower (difficulty 6)

**10.1 Must fix: Space no longer latches onto chains, and nothing says so.**

- In Levels 5-7 the sign teaches "JUMP, THEN SPACE: LATCH ON". That works only because Space in mid-air magnetizes until Double Jump is owned.
- From Level 8 on, Space in mid-air is the double jump. Latching needs X or Shift. **[Verified in code: `RivetSim.Step`, the `wantMag` line]**
- The Double Jump unlock text says only "Jump again in mid-air". Level 10's sign says "SWING ACROSS. CLIMB UP."
- A player who learned Space will double-jump past the first chain and never latch. Gamepad players are unaffected, since they always used X.
- Fix:
  - Change the Level 10 sign at (400, 410) to **"X / SHIFT: LATCH ON. SPACE IS NOW DOUBLE JUMP."** (gamepad text: "X: LATCH ON").
  - Add "Magnetize is now X / Shift only" to the Double Jump unlock message.

**10.2 Note: the opening move is tighter than it needs to be, but fair.**

- From gantry 3 (x 60-300, y 130) to the first chain at x 680: 48 of 81 tested combinations of take-off point and double-jump timing latch on. **[Tested]**
- What works: take off in the last 80 px of the gantry, double-jump anywhere from 0.30 to 0.65 s after leaving the ground, and hold X.
- A miss only drops Rivet one or two gantries. That's acceptable once 10.1 is fixed. The spec's open item (lengthen the chain) is not needed.

**10.3 Polish: the finale has no stakes.**

- With a sealed floor and no acid, Level 10 has no failure state beyond lost height, so the act's climax is calmer than Levels 6-7.
- Consider a short final stretch above the last checkpoint (380, -1980) that the player must cross quickly. For example, make the gantry at (40, -2090) rotting so the player has to hurry to chain 4. **[Inferred; needs a playtest, because the player lands there moving left and has to turn back right within 0.55 s.]**

---

## 3. Cross-level notes

**Pacing of powers.**

- Each power is bought at the end of a level and first used at the start of the next. That's a good rhythm.
- But the first use is always in danger:
  - Jump: lethal pits are mostly behind you by then. Fine.
  - Magnetism: over acid (5.1).
  - Double Jump: on a rotting gantry (9.1); Level 8 never asks for it (8.1).
  - Climbing: taught in Level 5, first required in Level 10.
- Rule of thumb for Act 2: **the first use of a new verb happens over a floor**.

**Difficulty curve.**

- The ratings run 1, 2, 3, 4, 5, 6, **8**, **2**, 4, 6. The act peaks at Level 7, which also carries the 50-orb gate, then drops sharply.
- Fixes 7.2 and 7.3 bring Level 7 down to about 7. Fix 8.1 lifts Level 8 to about 3.
- Level 10 should feel like the final exam (10.3).

**Orb economy.**

- Act 1 has 158 orbs; the bays cost 76 in total. **[Computed]**
- The only real pressure is at Level 7, and it's too strong (7.1). After Level 7 the 44 orbs in Levels 8-10 buy nothing.
- Two engineering issues:
  - Quitting to the title mid-level saves the orbs already picked up, but the level's orbs reappear on re-entry. Orbs can therefore be farmed without limit. **[Verified in code]**
  - The title-screen top-up already makes any bay free. Neither matters to a casual player, but together they make the wallet meaningless as a skill measure.
- Suggestions:
  - Restore the level-start wallet when quitting mid-level.
  - Give the orbs in Levels 8-10 a purpose, such as an "all orbs" mark per level on the title screen or a carry-over into Act 2's first bay.

**Checkpoints.** Horizontal levels place them every 1,200-2,700 px. That's fine on floors, but too sparse across acid in Levels 6 and 7 (6.1, 7.3). In the vertical levels checkpoints only matter for the R key, because nothing kills.

**Signage and onboarding.**

- Levels 1, 5, 6, 7 and 8-10 have signs. Levels 2, 3 and 4 have none, even though they introduce rotting catwalks, acid and the locked exit.
- Add the three signs in 2.1, 3.1 and 4.1.
- The Space/X change (10.1) is the biggest gap in the controls teaching.

**Variety.**

- Levels 5, 6 and 7 share the same skeleton: a start floor ending at x 420, a 160 px rest pillar at y 430 in the middle, and a floor at the end.
- Levels 8 and 9 share the same 80/400/720 zig-zag of 280 px gantries.
- These reuse grey boxes that read as copies. Vary pillar heights and widths, and offset one shaft's columns.

---

## 4. Prioritised top 10 changes

| # | Change | Level | Priority | Evidence |
|---|---|---|---|---|
| 1 | Lower the practice-ramp orb to (880, 400) and cut the Jump cost from 6 to 5. Today only 6 orbs can be reached before the jump, and missing one strands the player. | 1 | Must | Tested |
| 2 | Double Jump cost 50 to 35, plus 4 extra orbs each in Levels 5 and 6. | 7 | Must | Computed |
| 3 | Story-mode safety net: top the wallet up at the start of a bay level to cost minus half that level's orbs. On quit, restore the level-start wallet so orbs can't be farmed. | All bays | Must | Verified in code |
| 4 | Level 10 sign plus Double Jump unlock text: latch is X/Shift, Space is now double jump. | 10 (and 7) | Must | Verified in code |
| 5 | Move and widen the opening rotting stair to (560, 160), (830, 160), (1100, 150) so jumps from the edge land. | 7 | Should | Tested (62 to 75 of 108) |
| 6 | Practice chain at x 230, length 240 over the Level 5 start floor. | 5 | Should | Tested |
| 7 | Add checkpoints: Level 7 at (2160, 330) on the solid catwalk; Level 6 on a new rest pillar at x 3640-3740. | 6, 7 | Should | Tested (L7) / Computed (L6) |
| 8 | Level 8 teaches Double Jump: two 170 px gaps near the top with a sign, and a shorter climb. | 8 | Should | Computed |
| 9 | Signs for rotting catwalks (L2), acid (L3) and the locked exit (L4). | 2, 3, 4 | Should | Inferred |
| 10 | Move the 4 Level 1 wall orbs to float at y 340 over x 5350-5560 as post-purchase jump practice. Swap the rot in Level 9 so the first double jump takes off from solid ground. | 1, 9 | Polish | Computed |

**Follow-up for whoever implements these:**

- Every level change needs its bot or tests re-run, especially Levels 5, 6, 7 and 8.
- Update the spec, including the inaccurate lines: "8 reachable before the jump", "about 100 orbs" and "spaced so a full-speed jump lands on the next".
- Add a CHANGELOG entry.
- The lead engineer should review items 3 and 4. The art director should check that the new signs are readable.
