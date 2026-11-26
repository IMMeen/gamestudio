"""Design spec v1.25 -> v1.26: the Abandoned Warehouse polish (Matt, 2026-11-06; build v0.11.0).
  - Cover: version 1.26, matches build v0.11.0.
  - New pages 60-61, section 31: the lighting plan and a key light per level (16-23), the Warehouse Kit and shaft kit,
    broken crates, corrupted workers' tableaux, the removals, and the ambient beds (Levels 16-26).
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_26.py <v1.25.pdf> <v1.26.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R26_b" if bold else "R26_r"')
exec(helpers)
rev = lambda *p: os.path.join(proj, "Docs", *p)

cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.25", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.26  |  6 November 2026  |  Matches build v0.11.0", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.26")

p = new_page(60)
y = title(p, 62, "31. The Abandoned Warehouse, Polished")
y = para(p, y, "Build v0.11.0 (2026-11-06, Matt approved each item from captures). The warehouse is Levels 16-26 (section 30). "
               "This pass changes how it looks and sounds, not how it plays, except where noted. Reviews: Docs/Reviews/Warehouse_*.", size=8.6)
y = heading(p, y, "31.1 Lighting")
y = bullets(p, y, blt([
    "Plan: fewer, uneven skylights and a brighter flat ambient on the horizontal levels, so landing targets read while the "
    "dark stays dark (Level 18 approved first, then every horizontal level). Rotten gantries get a warm glow so they never "
    "read as solid catwalks.",
    "One motivated key light per level: a visible lit-air volume, a shadow-casting spot and a soft floor pool. The sky "
    "lights on those levels are dimmed to make room for it.",
]), size=8.2)
y = table(p, y, [("#", L), ("Level", L + 22), ("Key light", L + 150), ("Colour and motive", L + 250)], [
    ["16", "The Loading Floor", "Dock shaft", "warm; light from a dock opening"],
    ["17", "The Spillway", "Gantry flood", "cold green-white; caged work flood over the first safe island (over the dead Loader)"],
    ["18", "The Abandoned Warehouse", "Window shaft", "moon-white slant from a broken clerestory window, cut by the catwalks"],
    ["19", "The Freight Lifts", "Pendant lamp", "a work lamp on its cord"],
    ["20", "The Chemical Vats", "Vat lamp", "sickly yellow-green, over the flat dry floor, narrow cone"],
    ["21", "The Acid Hall", "Pipe spill", "acid green from a burst overhead line onto the central pillar"],
    ["22", "The Sinking Lifts", "Roof breach", "cold light through a hole in the roof"],
    ["23", "The Rotting Gantries", "Collapse shaft", "cold teal-white shaft through the collapsed roof"],
], size=7.4)
y = still(p, y, rev("Reviews", "Warehouse_KeyLights_v2", "KeyLights_BeforeAfter_v2.png"), "Before and after: Levels 17, 18, 20, 21 and 23 (Level 20 and 23 keys revised in v3)", 200)
check(60, y)

p = new_page(61)
y = title(p, 62, "31.2 Kit, Tableaux and Sound")
y = bullets(p, y, blt([
    "Warehouse Kit: columns, pallets and pallet stacks, drums, conveyors, pipe runs, lockers and chains dress every horizontal "
    "level, with a grime texture and wear on the kit materials and dark steel. All behind the play plane, no colliders.",
    "Shaft kit (Levels 24, 25, 26): steel columns spliced up the pilasters, side-on I-beam girders across alternate storeys, "
    "bracketed vertical pipe runs, edge beams under catwalks, drums and pallets on ledges, rust and soot streaks.",
    "Broken crates: two collapsed variants (missing sides and a caved-in lid; a heap of boards, bleached and faintly lit so it "
    "reads in the dark). Two in three crates in non-vault levels use them.",
    "Corrupted workers: a frozen loading line (Level 16), a dead Heavy Loader seated on the floor against a pallet stack "
    "(Levels 17 and 21), a sealed office's lockers (Level 18). Live Heavy Loaders now patrol Level 18's exit run and Level 19's flat.",
    "Removed: the old toxic barrels in the horizontal warehouse levels; warehouse and city checkpoints (start only) until "
    "Matt's playthrough. Level looks fixed after the fifteen-level renumbering.",
    "Ambient beds (Levels 16-26): per-level quiet loops of machinery hum, wind and (where the level has acid) bubbling, with "
    "sparse drips, creaks and far clanks, all synthesized, under the master volume and mute; silent on the title, cutscenes, "
    "editor and game over. The per-level weights are one table (WarehouseBeds.cs).",
]), size=8.0)
y = still(p, y, rev("Reviews", "Warehouse_Tableaux_v4", "Tableaux_InPlay_v4.png"), "Tableaux in play: Levels 16, 17 and 21", 330)
y = still(p, y, rev("Reviews", "Warehouse_ShaftKit_v1", "ShaftKit_v1.png"), "Shaft kit: Levels 24, 25 and 26", 350)
y = para(p, y, "Tests: 276 EditMode (4 new for the beds). The beds have been measured but not yet listened to by Matt.", size=8.0, color=MUTED)
check(61, y)

toc = doc[2]
for k, (name, page) in enumerate((("31. The Abandoned Warehouse, Polished", 60),)):   # one row: the page has no room for a second
    y0 = 284.4 + 20.9 * (21 + k)
    text(toc, 66, y0 + 10.7, name, 10.0, INK, bold=True)
    text(toc, 541, y0 + 10.7, str(page), 10.0, INK, bold=True)
    toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": page - 1, "to": pymupdf.Point(0, 0)})
doc.set_toc(doc.get_toc() + [[1, "31. The Abandoned Warehouse, Polished", 60], [2, "31.2 Kit, Tableaux and Sound", 61]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.26"})
doc.save(dst, garbage=4, deflate=True)
