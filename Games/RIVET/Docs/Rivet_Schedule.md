# RIVET: Schedule to March 2027 (v2.0)

Owner: project manager. Re-baselined 2026-10-30 against build v0.9.0 and spec v1.18, after Matt moved the finish line
to March 31, 2027.
This file is the source of truth for dates; a copy lives in the repo at `Docs/Rivet_Schedule.md`.

**Finish line: Wed Mar 31, 2027** (22 weeks from today, Fri Oct 30, 2026). It replaces Jan 30/31, 2027.

## Where Rivet stands today (from CHANGELOG and spec v1.18, 2026-10-30)

- Unity 6000.6.4f1, URP, Windows builds. Latest build **v0.9.0** (Oct 30, intro and cutscene production passes); 180/180 EditMode tests passed at v0.8.8.
- **Three acts, 19 levels**, all playable end to end (spec v1.18):
  - **Act One: Deep Storage** (Levels 1-5): energy fields, Rollers, Sparkers, the Jump, Double Jump and Slam bays, and
    the boss, The Watcher, with its descent cutscene.
  - **Act Two: The Abandoned Warehouse** (Levels 6-16): ramps, acid, lifts, chains, Magnetism; The Spillway is Level 7.
  - **Act Three: The Devastation** (Levels 17-19 built): Scampers, tremors, thrown wrecks, Static Burst and Glide.
    Levels 20 on are still to design (spec section 16).
- Also in: health (hexagons, checkpoints, game-over menu), in-engine cutscenes (intro, teleporter, rooftop, the
  Watcher's descent), Challenge Mode with ghosts, the level editor, the Sandbox. No text on screen during play (v0.8.7).
- **Not started:** pause/settings menu, save/continue (only the orb wallet and rooftop unlock are saved), Flingers (no
  concept, model, behaviour or numbers yet), Act Three past Level 19, an ending, release packaging. No outside
  playtests yet.

### Update, 2026-11-06 (build v0.11.0, spec v1.26)

- Latest build **v0.11.0**: Deep Storage is fifteen levels (Levels 1-15), the warehouse is Levels 16-26 and the city 27-29.
  The warehouse has had its polish pass (lighting plan and a key light per level, Warehouse Kit and shaft kit, broken
  crates, corrupted-worker tableaux, per-level ambient beds; spec section 31). 276/276 EditMode tests pass.
- Warehouse and city checkpoints are removed (start only) until Matt's playthrough; barrels are gone from the
  horizontal warehouse levels. Still to listen to: the ambient beds (levels not yet heard by Matt).
- Counts and level numbers elsewhere in this file predate the fifteen-level Deep Storage (0.10.0); dates are unchanged.

### Milestone status (2026-10-30)

| # | Status | Evidence |
|---|--------|----------|
| M0 | Done, to verify | Build v0.3.0 (Oct 13) and spec v1.6 (Oct 11) shipped. No CHANGELOG row names review must-fixes 1-4 (Jump cost/orb, Double Jump cost, wallet safety net, Level 10 latch sign); PM to confirm them in git or the level data. |
| M1 | Re-planned to Sun Nov 15 | The old Nov 1 go/no-go on the city is overtaken: the city is built (Levels 17-19, spec sections 19-20) and the new date leaves room for it. M1 is now the three-act scope lock. |
| M2-M6 | Not started | Re-dated below. |

## Scope (proposed 2026-10-30, Matt to confirm at M1)

**March ships all three acts, finished and polished.** Acts One and Two are content-complete in greybox-and-better
form today; the work left is Act Three past Level 19, Flingers, an ending, the missing menus and save, and polish.
The extra eight weeks pay for Act Three and for real outside playtesting, not for new systems beyond the list above.

How big Act Three gets is the one open scope call. M1 sets the level count against the capacity M2 leaves: as a
starting point, **Levels 20-23 (four more levels) plus an act finale**, for 23 levels in all. If M1 shows that will not
fit, Act Three ships as Levels 17-19 plus a finale level, and the spare weeks go to polish.

## Milestones

| # | Milestone | Date | Done means | Lead |
|---|-----------|------|------------|------|
| M0 | Warehouse must-fixes | Sun Oct 18 | Done (see status) | game-designer + lead-engineer |
| M1 | Three-act scope lock | Sun Nov 15 | Spec v2.0 with Act Three's full level list (count, layouts in outline, powers, enemies, finale) and an ending; Flinger concept render approved by Matt; Matt confirms scope and the release target | game-designer |
| M2 | Feature complete (Alpha) | Sun Dec 20 | Every mechanic and enemy in, Flingers included; pause/settings menu and save/continue in; every Act Three level greyboxed and bot-tested; first outside playtest of Acts One and Two | lead-engineer |
| M3 | Content complete (Beta) | Sun Feb 7 | All levels dressed and lit, all art, cutscenes (including the ending), audio and UI final. Feature freeze | art-director + audio-engineer + 3d-modeler |
| M4 | Polish + outside playtests | Sun Feb 28 | 3+ outside players through the whole game, fixes in; store page live if the target is Steam | game-designer |
| M5 | Release candidate | Sun Mar 14 | Bug-fix only; clean console; release packaging done; the build you'd ship | lead-engineer |
| M6 | Finish line | Wed Mar 31 | Shipped / submitted. Mar 15-31 (2.5 weeks) is slack | Matt |

Weeks per milestone: M1 2, M2 5, M3 7 (Dec 21-Jan 3 planned at half capacity, so about 6 working), M4 3, M5 2, then
2.5 weeks of slack. The old plan had one week of slack.

If Act Three is cut back at M1: M2 moves to Sun Dec 6, M3 to Sun Jan 24, and the spare two weeks go to M4 (more
outside playtests) rather than moving the finish line earlier.

### Checkpoints inside the milestones

- **Sun Nov 29:** pause/settings menu in; save/continue design agreed (what is saved, when, how many slots).
- **Sun Dec 6:** Flingers in game with numbers in the spec; half of the new Act Three levels greyboxed.
- **Sun Jan 17:** Act Three art pass on half its levels; ending cutscene storyboarded and approved.
- **Sun Feb 14:** first full-game outside playtest done (one week after Beta).
- **Sun Mar 7:** latest date for the store page to be live (Steam asks for 2+ weeks before launch).

## This week (Oct 30-Nov 8)

1. **Matt:** confirm the March 31 scope above and answer the open questions below (release target first).
2. **game-designer:** Act Three outline for Levels 20 on (count, powers, enemies, finale) as a draft for spec v2.0.
3. **3d-modeler:** Flinger concept render to Matt for approval (no rigging before approval).
4. **lead-engineer:** plan and estimate for the pause/settings menu and save/continue.
5. **project-manager:** first weekly report on Sun Nov 1 against this plan; start `Docs/PM/Usage_Log.md` if it is
   not there yet.

## Cadence

- Sunday: build + CHANGELOG row; PM compares progress to this schedule and posts a status in the project.
- A milestone that slips by more than 3 days triggers a re-plan (cut scope first, move dates last).

## Risks

| Risk | Likelihood | Impact | Owner | Trigger |
|---|---|---|---|---|
| Act Three grows past what M2 can hold | High | High | game-designer | M1 outline needs more than 5 weeks of greybox work |
| Flingers are a new enemy with no concept yet | Medium | Medium | 3d-modeler + lead-engineer | Concept not approved by Nov 15 |
| Save/continue touches every level and the wallet | Medium | High | lead-engineer | Not in by the Nov 29 checkpoint |
| Scope creep from iteration (many fast tweaks per build) | High | Medium | project-manager | Any new feature after Feb 7 |
| No outside playtests yet; all difficulty is computed | High | Medium | game-designer | First outside playtest not done by Dec 20 |
| Release logistics depend on an unknown target | Medium | High | Matt | Target not chosen by Nov 15 |
| Holidays and usage-limit resets cost working days | Medium | Medium | project-manager | Two weeks in a row under planned capacity |

## Open questions for Matt

1. What does the finish line mean: Steam release, itch.io, demo, contest, portfolio? (Needed by M1.)
2. Hours per week you can put in, and how light the holidays should be?
3. How many more levels should Act Three have (proposed: four plus a finale)?
4. Any fixed outside dates (festival, submission window)? March 31 is a Wednesday; is that the exact day?

## Change log

| Version | Date | Change |
|---|---|---|
| 2.2 | 2026-11-26 | Status brought up to build v0.13.5 and spec v1.28 (city flow retune, bigger Scamper packs, background Flingers, sound on at launch, the Watcher's voice, rails and yank-up, the power-card fix; 541 EditMode tests). Dates unchanged. |
| 2.1 | 2026-11-06 | Status brought up to build v0.11.0 (warehouse polish: lighting, kit, tableaux, audio beds; 276 EditMode tests). Dates unchanged. |
| 2.0 | 2026-10-30 | Finish line moved to Wed Mar 31, 2027 (Matt). Re-baselined for three acts: M1 becomes the three-act scope lock on Nov 15, M2-M6 re-dated (Dec 20, Feb 7, Feb 28, Mar 14, Mar 31), checkpoints and risk table added, stale "Act 1/Act 2" naming and the Oct 12-18 week removed. |
| 1.2 | 2026-10-28 | Status brought up to build v0.8.8: three acts and 19 levels, milestone status, re-plan needed. Dates unchanged. |
| 1.1 | 2026-10-11 | Matt confirmed the scope: Act 2 go/no-go at the Nov 1 gate. |
| 1.0 | 2026-10-11 | Rebuilt from the v0 strawman against the real project state; Act 1 fixes first, Act 2 behind a Nov 1 gate. |

### Update, 2026-11-26 (build v0.13.5, spec v1.28; commits local, nothing pushed)

**The city has been retuned and the Watcher reworked since the Nov 9 update.** Builds v0.13.0-0.13.5 (all on branch art/city-phase1): the flow retune of
Levels 27-41 (roll-line orbs, jump humps, encounter spacing) with 1.5-2x bigger Scamper packs and reinforcements; every Flinger in the background on a perch;
a Mega Loader that a Slam hurts; vehicle collision from the rendered models; sound on at launch; the time-scale reset; and in 0.13.5 the power-card
hardening, veins kept off the teleporter, the intro studs, the Watcher on rails and cables with its yank-up defeat and a new voice (three variants), and
the rooftop beam and eye. 541 EditMode tests, 539 pass, 2 skipped. Spec v1.28 section 33 records all of it.
Waiting on Matt: approval of the rail look and the yank (frames on the review page), his pick of the Watcher voice variant, a hand-play of the retuned
city and the Flinger rollout, and the details of the rooftop rematch the Watcher now returns for (not built). The "Not started" list at the top is
out of date: the pause/settings menu, three save slots, Flingers and Act Three (levels 27-41) exist. Still open: a real ending cutscene, outside playtests, release packaging.

### Update, 2026-11-09 (branch art/city-phase1, spec v1.27; no build number yet)

**Act Three is built end to end: 15 city levels (27-41).** Done on the branch, committed locally and not pushed: Levels 29-41 (Flingers, hazards,
20 orbs each, bot-tested, challenge target times on the clear screen), the Mega Loader mini-boss (Level 30), the Lookout (laser sight, calls the
pack) and the Climber (grapple leap), the free sixth-hexagon bay (33) and the optional Glide bay (39, 3 s to 5 s), the Underground look and kits,
the lighting plan per stratum, rounded kit vehicles and street props, Scamper LODs, and a wordless portal-out ending. 382 EditMode tests pass.
Still open: Matt's hand-play of the Mega Loader and the Lookout laser, a build number and release zip for this work, a real ending cutscene (the
current ending is a flash to black), the missing menus and save polish, and outside playtests. The earlier "Not started" list above (Flingers,
Act Three past Level 19, an ending) is now out of date. The push to GitHub is on hold at Matt's request (no remote is configured on this PC).
