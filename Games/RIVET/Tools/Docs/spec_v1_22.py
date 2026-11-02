"""Design spec v1.21 -> v1.22: Level 1's first-ramp orb and power cards that can't be missed (Matt, 2026-11-02;
build v0.9.6).
  - Cover: version 1.22, matches build v0.9.6.
  - p9 and p42: Level 1 has 13 orbs, eight of them reachable without a jump (the one over the first ramp is gone).
  - p51: the Jump row and the tests line of section 28.
  - New page 52, section 28.1: a power's card is never lost (held through the exit teleport and bay charge, queued
    again at the next level start), the Shift + R + T reset, with the in-game captures (Docs/Reviews/JumpCard_v0.9.6).
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_22.py <v1.21.pdf> <v1.22.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
# reline's own font names clash with the subset fonts v1.21 embedded on p51 (the new text came out as shifted glyphs)
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R22_b" if bold else "R22_r"')
exec(helpers)   # doc, src, fonts, reline, para, bullets, heading, title, table, new_page, still, blt, check, log

# ---------------- 1. cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.21", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.22  |  2 November 2026  |  Matches build v0.9.6", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.22")

# ---------------- 2. Level 1's orbs ----------------
reline(9, "Level 1 has nine orbs reachable without a jump, so players need 6 of those 9.",
          "Level 1 has eight orbs reachable without a jump, so players need 6 of those 8.")
reline(42, "exit ledge. 14 orbs, nine of them reachable without a jump;", "exit ledge. 13 orbs, eight of them reachable without a jump;")

# ---------------- 3. section 28 ----------------
reline(51, "past the power-online flash)", "past the power-online flash; see 28.1)", right=300 - 10)
reline(51, "Tests: TutorialTests (6):", "Tests: TutorialTests (6 in v0.9.3, 11 since v0.9.6):")

p = new_page(52)
y = title(p, 62, "28.1 A Power's Card Is Never Lost")
y = para(p, y, "Build v0.9.6 (Matt, 2026-11-02): Matt bought Jump at the Level 1 bay and no card appeared. The cause on his machine: "
               "the card had already been marked seen in an earlier session (PlayerPrefs rivet-tutorials-v1 held all seven), and "
               "each card shows once. Checking the code turned up a second way to lose one: the exit sits right above the bay, the "
               "card waits 1.1 s after JUMP ONLINE, and a new level cleared every waiting card. The quickest route onto the exit "
               "found takes 1.31 s, so this did not happen in Level 1, but it is now closed off for every bay.", size=8.8)
y = heading(p, y, "Rules", 12)
y = bullets(p, y, blt([
    "Held: a card never opens while Rivet is teleporting out or a bay is charging him. One that falls due then waits, and "
    "opens the moment the hold ends.",
    "Carried: every level start in the story queues the card of each power Rivet owns that has not been shown (0.7 s after "
    "play begins), plus Roll in Level 1. A card he reached the exit or quit before seeing opens at the start of the next level "
    "he plays; this also brings the Static Burst's card at Level 17. Nothing is queued outside the story.",
    "Seen: a card is still marked seen only when it opens, and still shows once; New Game keeps the seen list.",
    "Reset (for testing): Shift + R + T on the title clears the seen list (a chime plays), so every card shows again.",
]), size=8.3)
y = still(p, y, os.path.join(proj, "Docs", "Reviews", "JumpCard_v0.9.6", "jump_card_level1.png"),
          "The Jump card opening after the Level 1 bay charges Rivet (build v0.9.6)", 330)
y = para(p, y, "Level 1's orbs: the orb over the first ramp (x 865) is gone. It could only be reached with a jump, and the "
               "player can't jump yet there, so the level has 13 orbs. Eight lie on the run to the bay without a jump; the one "
               "over the exit ledge and the four stacked at the start need the jump and draw the player back.", size=8.8)
y = para(p, y, "Tests: the quickest exit after the bay still shows the Jump card (sim and card driven together); a card waits out "
               "the exit teleport and opens at the next level start; a held card opens as the hold ends; level starts queue owned, "
               "unseen powers only in the story; reset brings cards back; Level 1 has 13 orbs and rolling right collects all "
               "eight low ones.", size=8.0, color=MUTED)
check(52, y)

# ---------------- 4. contents and bookmarks ----------------
toc = doc[2]
y0 = 284.4 + 20.9 * 13
text(toc, 66, y0 + 10.7, "28.1 A Power's Card Is Never Lost", 10.0, INK, bold=True)
text(toc, 541, y0 + 10.7, "52", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": 51, "to": pymupdf.Point(0, 0)})
doc.set_toc(doc.get_toc() + [[2, "28.1 A Power's Card Is Never Lost", 52]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.22"})
doc.save(dst, garbage=4, deflate=True)
