# RIVET: Schedule to January 2027 (v1.1)

Owner: project manager. Updated 2026-10-11, against build v0.2.6, spec v1.5 and the Level Flow Review v1.0.
This file is the source of truth for dates; a copy lives in the repo at `Docs/Rivet_Schedule.md`.

**Finish line: Sat Jan 30, 2027** (16 weeks from today).

## Where Rivet stands today (checked in the RIVET repo)

- Unity 6000.6.4f1, URP, Windows builds. Latest build **v0.2.6** (Oct 11).
- **Act 1 is built and playable end to end:** 10 levels, cutscenes, synthesized audio, Challenge Mode with ghosts,
  in-game level editor, parallax backdrops. 48/48 EditMode tests pass.
- Character is on concept v3 (model sheet v3.1, turnaround v3.0); spec is at v1.5.
- The game designer's **Level Flow Review v1.0** lists 4 must-fix and 5 should-fix items for Act 1 (two orb-economy
  soft-locks, the Space/latch change in Level 10, missing signs, a difficulty dip at Level 8).
- **Not started:** Act 2 (the Devastation streets, physical enemies, red aggression eye), settings/pause menu,
  save/continue, release packaging.
- Pace so far: Act 1 went from prototype port to v0.2.6 in about two days. The plan assumes that pace holds only
  for building; design decisions, playtests and polish take calendar time no matter how fast code lands.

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
| 1.1 | 2026-10-11 | Matt confirmed the scope: Act 2 go/no-go at the Nov 1 gate. |
| 1.0 | 2026-10-11 | Rebuilt from the v0 strawman against the real project state; Act 1 fixes first, Act 2 behind a Nov 1 gate. |
