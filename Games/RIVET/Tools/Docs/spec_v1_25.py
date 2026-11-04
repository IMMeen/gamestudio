"""Design spec v1.24 -> v1.25: openings instead of eye monitors, no checkpoints in Deep Storage, carried health (Matt,
2026-11-04; build v0.10.3).
  - Cover: version 1.25, matches build v0.10.3.
  - New page 59, section 30.3: the openings (where the Watcher watches RIVET), Level 1's first sight becoming a glimpse,
    no checkpoints in Deep Storage (a game over restarts the level with every hexagon), health carried from level to level.
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_25.py <v1.24.pdf> <v1.25.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R25_b" if bold else "R25_r"')
exec(helpers)
rev = lambda *p: os.path.join(proj, "Docs", *p)

cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.24", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.25  |  4 November 2026  |  Matches build v0.10.3", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.25")

p = new_page(59)
y = title(p, 62, "30.3 Openings, No Checkpoints, Carried Health")
y = para(p, y, "Build v0.10.3 (2026-11-04, Matt). Three changes to Deep Storage; they supersede the monitors, checkpoints and "
               "health rules in sections 21, 30 and 30.2.", size=8.6)
y = bullets(p, y, blt([
    "Openings, not monitors: every eye monitor is now an opening in the back wall (three panels of one row out, barred, a "
    "dark hall behind). As RIVET comes within about 6.5 m the Watcher itself glides in behind it, opens its eye and follows "
    "him; when he moves on it glides away. The three glimpses (Levels 4, 8, 12) stay as they were.",
    "Level 1's first sight: the first opening is empty until RIVET reaches it; then the Watcher arrives in it (0.65 s), its "
    "eye opens, and he is held about 2 s, his face tilted up to it, before control returns (once per save).",
    "No checkpoints: the Deep Storage levels have only their start. A pit costs a hexagon and sends him back to the start; "
    "out of hexagons, the game-over menu offers Restart level (he starts again with every hexagon) or the main menu.",
    "Carried health: the hexagons he has at a level's exit are the ones he starts the next with (a new act still adds a "
    "full one, and a skipped fourth-hexagon bay stays skipped). A new game, a level picked from the title or a restart "
    "starts full. Save slots keep the health and hexagon count the level began with.",
]), size=8.2)
y = still(p, y, rev("Reviews", "Watcher_Openings_v0.1.png"), "Level 1's glimpse and the openings in Levels 3, 7 and 10", 480)
y = para(p, y, "Tests: 269 EditMode (DeepStorage_HasNoCheckpoints_AndAPitSendsHimBackToTheStart; save slots keep health).",
         size=8.0, color=MUTED)
check(59, y)

toc = doc[2]
y0 = 284.4 + 20.9 * 20
text(toc, 66, y0 + 10.7, "30.3 Openings, No Checkpoints, Carried Health", 10.0, INK, bold=True)
text(toc, 541, y0 + 10.7, "59", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": 58, "to": pymupdf.Point(0, 0)})
doc.set_toc(doc.get_toc() + [[2, "30.3 Openings, No Checkpoints, Carried Health", 59]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.25"})
doc.save(dst, garbage=4, deflate=True)
