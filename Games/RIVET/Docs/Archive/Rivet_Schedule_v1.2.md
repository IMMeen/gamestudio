# RIVET: Schedule to January 2027 (v1.2)

Owner: project manager. Status updated 2026-10-28 against build v0.8.8 and spec v1.14; milestones and dates are still
those of v1.1 (2026-10-11).
This file is the source of truth for dates; a copy lives in the repo at `Docs/Rivet_Schedule.md`.

**Finish line: Sat Jan 30, 2027** (16 weeks from today).

## Where Rivet stands today (checked in the RIVET repo, 2026-10-28)

- Unity 6000.6.4f1, URP, Windows builds. Latest build **v0.8.8** (Oct 28); 180/180 EditMode tests pass.
- **The game is now three acts, 19 levels**, all playable end to end (spec v1.14):
  - **Act One: Deep Storage** (Levels 1-5, new in v0.8.0): energy fields, Rollers, Sparkers, the Jump, Double Jump and
    Slam bays, and the boss, The Watcher, with its descent cutscene.
  - **Act Two: The Abandoned Warehouse** (Levels 6-16): the original ten levels plus The Spillway (Level 7, v0.7.0);
    Level 6 redesigned around jumping.
  - **Act Three: The Devastation** (Levels 17-19): the city streets with Scampers, tremors, thrown wrecks, Static Burst
    and Glide; the rest of the act is still to design.
- Also in: health (hexagons, checkpoints, game-over menu), in-engine cutscenes (intro, teleporter, rooftop, the
  Watcher's descent), Challenge Mode with ghosts, the level editor, the Sandbox. No text on screen during play (v0.8.7).
- **Not started:** a pause/settings menu, save/continue (only the orb wallet and the rooftop unlock are saved), Flingers,
  Act Three past Level 19, release packaging. No outside playtests yet.
- The act names changed after this plan was written: "Act 1" below is today's Act Two (the warehouse) and "Act 2" is
  today's Act Three (the city). Act One (Deep Storage) was added on Oct 24 without a re-plan.

### Milestone status (2026-10-28)

| # | Status | Evidence |
|---|--------|----------|
| M0 | Done | Build v0.3.0 and spec v1.6 shipped; the warehouse must-fixes are in (CHANGELOG). |
| M1 | Due Sun Nov 1, not yet decided | The city (old "Act 2") has spec sections 19-20 and three built levels, well past a greybox. Matt's go/no-go is still owed. |
| M2-M6 | Not started | Dates unchanged. The PM should re-plan now that the game has three acts (see below). |

**Needs a re-plan:** Act One added five levels and a boss that this schedule never planned for. Before M1, the PM
should re-baseline M2-M6 against three acts and the Jan 30 finish line (cut scope first, move dates last). Note that
`.claude/agents/project-manager.md` gives the finish line as Sunday Jan 31; this file says Saturday Jan 30. Matt to confirm.

## Scope (decided by Matt, Oct 11)

**January ships Act 1, finished and polished, plus Act 2 if it passes the Nov 1 scope gate.**
Act 1 alone is already a shippable game; Act 2 is the stretch that the schedule has room for.

## Milestones

| # | Milestone | Date | Done means | Lead |
|---|-----------|------|------------|------|
| M0 | Act 1 must-fixes | Sun Oct 18 | Review items 1-4 in, should-fixes 5-9 in or cut, tests green, build v0.3.0, spec v1.6 | game-designer + lead-engineer |
| M1 | Act 2 design + scope gate | Sun Nov 1 | Act 2 section in spec v2.0 (levels, enemies, new power), one greybox level playable; Matt decides Act 2 in or out | game-designer |
| M2 | Feature complete (Alpha) | Sun Nov 22 | Every mechanic in, incl. enemies; all Act 2 levels greyboxed and bot-tested; pause/settings/save in | lead-engineer |
| M3 | Content complete (Beta) | Sun Dec 13 | All levels, art, cutscenes, audio, UI final. Feature freeze | art-director + audio-engineer + 3d-modeler |
| M4 | Polish + outside playtests | Sun Jan 3 | 3+ outside players through the whole game, fixes in. Holidays planned light | game-designer |
| M5 | Release candidate | Sun Jan 17 | Bug-fix only; clean console; release build you'd ship | lead-engineer |
| M6 | Finish line | Sat Jan 30 | Shipped / submitted, with a week of slack before it | Matt |

If Act 2 is cut at M1: M2 becomes "Act 1 extras" (settings, save, extra challenges), M3 moves to Nov 29, and the
spare weeks go to polish and playtests.

## This week (Oct 12-18)

1. Implement review must-fixes 1-4 (Jump cost/orb, Double Jump cost + orbs, wallet safety net, Level 10 latch sign).
2. Decide should-fixes 5-9: do or cut.
3. Lead engineer reviews items 3 and 4; art director checks sign readability.
4. Re-run bots/tests, ship v0.3.0, spec v1.6, CHANGELOG rows.
5. Game designer starts the Act 2 outline.

## Cadence

- Sunday: build + CHANGELOG row; PM compares progress to this schedule and posts a status in the project.
- A milestone that slips by more than 3 days triggers a re-plan (cut scope first, move dates last).

## Risks

- **Scope creep from iteration.** v0.2.0-0.2.6 show many fast visual tweaks and one rollback. Fine now; after M3,
  only bug fixes.
- **Act 2 enemies are a new system** (AI, combat, damage) the sim doesn't have yet. Biggest unknown; that's why
  M1 is a gate.
- **No outside playtests yet.** Every difficulty rating so far is computed or inferred.
- **Release logistics** (Steam page needs to be live 2+ weeks before launch) depend on what the finish line is.

## Open questions for Matt

1. What does the finish line mean: Steam release, itch.io, demo, contest, portfolio?
2. Hours per week you can put in?
3. Any fixed outside dates (festival, submission window)?

## Change log

| Version | Date | Change |
|---|---|---|
| 1.2 | 2026-10-28 | Status brought up to build v0.8.8: three acts and 19 levels, milestone status, re-plan needed. Dates unchanged. |
| 1.1 | 2026-10-11 | Matt confirmed the scope: Act 2 go/no-go at the Nov 1 gate. |
| 1.0 | 2026-10-11 | Rebuilt from the v0 strawman against the real project state; Act 1 fixes first, Act 2 behind a Nov 1 gate. |
