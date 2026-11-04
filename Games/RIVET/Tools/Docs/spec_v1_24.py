"""Design spec v1.23 -> v1.24: Deep Storage becomes fifteen levels climbing to The Watcher (Matt, 2026-11-04; build v0.10.0).
  - Cover: version 1.24, matches build v0.10.0.
  - New pages 56-58, section 30: the climb in four strata and the level-by-level plan (the five original levels keep
    their layouts as Levels 1, 3, 7, 10 and 15; the warehouse is now 16-26 and the city 27-29), bay prices and the free
    fourth-hexagon bay, the difficulty ramp; the Watcher's presence through the act (monitors, three glimpses, seam veins,
    magenta lamps, the Well's daylight and dead monitors); RIVET's two reactions; tests and the save-file layout.
  Section 30 supersedes the Level 1-5 numbering in sections 21-23 and 29.
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_24.py <v1.23.pdf> <v1.24.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R24_b" if bold else "R24_r"')
exec(helpers)   # doc, src, fonts, reline, para, bullets, heading, title, table, new_page, still, blt, check, log
rev = lambda *p: os.path.join(proj, "Docs", *p)

# ---------------- 1. cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.23", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.24  |  4 November 2026  |  Matches build v0.10.0", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.24")

# ---------------- 2. section 30, page 1: the climb ----------------
p = new_page(56)
y = title(p, 62, "30. Deep Storage: Fifteen Levels")
y = para(p, y, "Build v0.10.0 (2026-11-04, Matt): Deep Storage grows from five levels to fifteen, ending in The Watcher. The act "
               "reads as one ascent from the stasis cradle deep in the facility to the Watcher's Well just under the warehouse "
               "floor, in four strata. The five original levels keep their layouts and move to Levels 1, 3, 7, 10 and 15; the "
               "warehouse is now Levels 16-26 and the city 27-29 (their layouts and backdrops unchanged). This section supersedes "
               "the Level 1-5 numbering in sections 21-23 and 29.", size=8.6)
y = table(p, y, [("#", L), ("Level", L + 22), ("Teaches or tests", L + 140), ("Bay / Watcher beat", L + 340)], [
    ["1", "The Stasis Vault", "Roll, ramps, buy Jump (6)", "First monitor powers on: RIVET sees the eye"],
    ["2", "The Cable Trenches", "Jump only: pits up to 200 px, steps up to 100 px", "Strip lights die behind him"],
    ["3", "The Security Corridor", "Timing fields; one Roller at the end", "The eye tracks him"],
    ["4", "The Coolant Locks", "Fields on ledges and past pit landings; one Roller", "Glimpse 1: it glides past a slot"],
    ["5", "The Patrol Ring", "Rollers: cover, jump the bolt, a lure field", "Two monitors"],
    ["6", "The Crossfire Gallery", "One-jump exam: Rollers facing each other, faults", "First magenta lamp"],
    ["7", "The Sentry Halls", "Rollers and lures; buy Double Jump (30)", ""],
    ["8", "The Cargo Stacks", "Double Jump: racks of 170-190 px, a 360 px gap", "Glimpse 2: it rises past, backlit"],
    ["9", "The Sparker Nest", "Sparkers: one alone first, then two docks", ""],
    ["10", "The Drone Shaft", "Vertical climb under Sparkers; buy Slam (30)", ""],
    ["11", "The Hatch Floors", "Slam: decks that dead-end, hatches into rooms", ""],
    ["12", "The Ventilation Spine", "A 2,700 px shaft; free fourth-hexagon bay at its foot", "Glimpse 3: it peers down"],
    ["13", "The Blackout Halls", "Everything in near darkness", "Every lamp magenta"],
    ["14", "The Threshold", "The last gauntlet, then a quiet run of orbs", ""],
    ["15", "The Watcher's Well", "The boss fight (rules unchanged)", "Daylight; RIVET's second reaction"],
], size=7.4)
y = para(p, y, "Strata: the Cradle Deck (1-3), the Sentry Galleries (4-7), the Drone Works (8-11), the Threshold (12-14). The ramp "
               "is a sawtooth: each new power arrives with an easier level (8 after Double Jump, 11 after Slam). Field off-times "
               "fall from 1.4 s to 1.1 s; Rollers rise from 0-1 a level to 5; Sparker docks appear in the Drone Works. No threat "
               "appears in a hard form before it has been met alone.", size=8.2)
y = para(p, y, "Bays: Jump 6 (Level 1); Double Jump and Slam 30 each (Matt: raised, with enough orbs to pay; at least half again "
               "the price in orbs is on offer since the bay before). The fourth hexagon (Matt): a free bay (cost 0) at the foot "
               "of Level 12 with its own look, a breathing green hexagon emblem; rolling in adds a hexagon and heals. Levels 13-15 "
               "start with four, so the Watcher is fought with four.", size=8.2)
check(56, y)

# ---------------- 3. page 2: the levels in the game ----------------
p = new_page(57)
y = title(p, 62, "30.1 The New Levels")
y = still(p, y, rev("Reviews", "DeepStorage15_NewLevels_v0.1_A.png"), "Levels 2, 4, 5, 6 and 8 in the game", 190)
y = still(p, y, rev("Reviews", "DeepStorage15_NewLevels_v0.1_B.png"), "Levels 9, 11, 12, 13 and 14 in the game", 190)
y = para(p, y, "Built in code (Levels.DeepStorageClimb.cs), locked in the editor like the other vault levels. A playtest bot "
               "finishes every new horizontal level; the shafts are checked for double-jump reach and their hatches. Saved edits "
               "from builds v0.8.0-v0.9.8 (layout 2) move up ten slots (layout 3).", size=8.0, color=MUTED)
check(57, y)

# ---------------- 4. page 3: the Watcher's presence and RIVET's reactions ----------------
p = new_page(58)
y = title(p, 62, "30.2 The Watcher's Presence and RIVET's Reactions")
y = para(p, y, "Each item was shown to Matt as an in-game capture and approved before it went into the act.", size=8.2, color=MUTED)
y = bullets(p, y, blt([
    "Monitors in every level: Level 1's first monitor is off until RIVET nears it; it powers on, the eye opens, he is held "
    "about 2 s with his face tilted up to it, then control returns (once per save). On later monitors he glances up the "
    "first time he passes.",
    "Three glimpses: through barred slots in the back wall (three panels of one row removed), the real Watcher far behind: "
    "Level 4 it glides past and opens its eye on him; Level 8 its silhouette rises past, backlit; Level 12 it peers down the "
    "shaft at him and withdraws.",
    "Magenta veins in the panel seams: none in the Cradle Deck, faint in the Galleries, pulsing in the Drone Works, thick in "
    "the Threshold and the Well; a pulse travels along them.",
    "Emergency lamps: they turn magenta from Level 6, nearest the exit first, stuttering; all steady from Level 12.",
    "The Well: a grate over the teleporter lets the act's only daylight fall onto the way out (it never dims); a bank of "
    "dead monitors on the arena wall. In the descent RIVET's insert is 1.5 s: wide-eyed, he recoils and trembles as its eye "
    "opens, then his eye goes red and he leans in (descent 7.15 s).",
]), size=8.0)
y = still(p, y, rev("Reviews", "Watcher_Presence_v0.1.png"), "Glimpse 1 and the veins by stratum", 420)
y = still(p, y, rev("Reviews", "Lamps_and_Well_v0.1.png"), "Magenta lamps and the Well's staging", 420)
check(58, y)

# ---------------- 5. contents and bookmarks ----------------
toc = doc[2]
for k, (name, page) in enumerate((("30. Deep Storage: Fifteen Levels", 56), ("30.1 The New Levels", 57),
                                  ("30.2 The Watcher's Presence and RIVET's Reactions", 58))):
    y0 = 284.4 + 20.9 * (17 + k)
    text(toc, 66, y0 + 10.7, name, 10.0, INK, bold=True)
    text(toc, 541, y0 + 10.7, str(page), 10.0, INK, bold=True)
    toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": page - 1, "to": pymupdf.Point(0, 0)})
doc.set_toc(doc.get_toc() + [[1, "30. Deep Storage: Fifteen Levels", 56], [2, "30.1 The New Levels", 57],
                             [2, "30.2 The Watcher's Presence and RIVET's Reactions", 58]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.24"})
doc.save(dst, garbage=4, deflate=True)
