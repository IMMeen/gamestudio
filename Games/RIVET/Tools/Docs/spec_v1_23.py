"""Design spec v1.22 -> v1.23: the Deep Storage art pass (Matt, 2026-11-03; build v0.9.8).
  - Cover: version 1.23, matches build v0.9.8.
  - p39 section 21 "Look and lighting": the fixtures are the light and the frame falls to true black; the vault kit and the
    column member replace the flat panels and the cut ribbed bulkheads.
  - p40 the Roller: the ceramic-white Blender model v0.5. p41 The Watcher: concept v0.5. p47 section 24: the wall panels
    come from the vault kit.
  - New pages 53-55, section 29: the vault kit and the column, the lighting plan level by level, the Roller v0.5, The
    Watcher v0.5 (iris, veins, ring-chain tentacles, damage states, the eye light, the descent and the teleporter wreck),
    model markings (stencils are not on-screen text), with the in-game captures.
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_23.py <v1.22.pdf> <v1.23.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R23_b" if bold else "R23_r"')
exec(helpers)   # doc, src, fonts, reline, para, bullets, heading, title, table, new_page, still, blt, check, log
rev = lambda *p: os.path.join(proj, "Docs", *p)

# ---------------- 1. cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.22", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.23  |  3 November 2026  |  Matches build v0.9.8", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.23")

# ---------------- 2. section 21, Look and lighting ----------------
reline(39, "Darker and colder than the warehouse, with The Watcher's Well the darkest level and Levels 1-4 brighter (art pass,",
           "Darker and colder than the warehouse. Since build v0.9.8 (section 29) the fixtures are the light and the frame")
reline(39, "v0.8.1). Every light has a source: cold white ceiling strip lights, many stuttering or dead, with light cones under them;",
           "falls to true black between them: cold white strip lights, many stuttering or dead, with lit-air cones and floor pools;")
reline(39, "deep red emergency lamps with halos; the white-blue of energy fields; the magenta of every Watcher lens; bays, orbs",
           "deep red emergency lamps with large halos; energy fields flashing white-blue; the magenta of every Watcher lens; bays, orbs")
reline(39, "and Rivet's eye. The back wall is large hexagonal vault panels with thin seams (enlarged in v0.8.5 and again in v0.8.7,",
           "and Rivet's eye. The back wall is machined hexagonal vault panels from the vault kit (intact, cracked, open and fallen,")
reline(39, "so the background reads calm behind the play); floor edges are hazard-striped and Levels 1-4 have a ceiling band. The",
           "section 29), with load-bearing columns every 6-8 m; floor edges are hazard-striped; Levels 1-4 have a ceiling band. The")
reline(39, "ribbed bulkheads were removed (Matt found them incongruous). Levels 1-4 each have one or two large Watcher",
           "columns replace the ribbed bulkheads cut in v0.8.1 (Matt found them incongruous). Levels 1-4 have one or two Watcher")

# ---------------- 3. the Roller and The Watcher ----------------
reline(40, "A wheeled turret 55 px tall and 75 px long with a black metal dome, a magenta lens and twin emitters on two",
           "A wheeled turret 55 px tall and 75 px long: the ceramic-white model v0.5 (section 29), a deep-set magenta lens")
reline(40, "fat wheels. Low enough to jump.", "and twin finned emitters on two fat treaded wheels. Low enough to jump.")
reline(41, "Rivet and the teleporter to the surface. An armoured mantle, one giant eye (a black iris in a magenta rim around a hot",
           "Rivet and the teleporter to the surface. Concept v0.5 (section 29): one ceramic body with a shark-fin mantle, a giant eye")
reline(41, "pupil) with smaller lenses beside it, and six segmented tentacles ending in electrode tips. A boss: six red hexagons, one",
           "behind an 8-blade iris, side lenses, magenta veins and six ring-chain tentacles with electrode tips. A boss: six red hexagons, one")

# ---------------- 4. section 24, background hexagons ----------------
reline(47, "doors are panels of the same grid.", "doors are panels of the same grid. Since v0.9.8 they are built from the vault kit (section 29).")

# ---------------- 5. section 29, the Deep Storage art pass ----------------
p = new_page(53)
y = title(p, 62, "29. Deep Storage Art Pass")
y = para(p, y, "Build v0.9.8 (2026-11-03): an Art Director and 3D Modeler critique of Act One, carried out item by item. Matt's rule "
               "for it: every new visual was shown to him as a render or capture and approved before it went into the levels. "
               "Gameplay is unchanged: no sim rule, timing or layout moved.", size=8.8)
y = heading(p, y, "29.1 The vault kit and the column", 12)
y = para(p, y, "Tools/Blender/build_props.py builds the kit; DeepStorageVisuals lays every Deep Storage wall from it, merged into one "
               "mesh per material. Panels are pointy-topped hexagons with a 3 cm bevelled frame, 7-9 cm deep, recessed or raised "
               "plates, ribs, a boss and bolts, and dust on every upward ledge. About 1 in 12 is cracked (shards knocked out of true "
               "over a dark socket), 1 in 30 open (the cover off one hinge, cooling fins, conduit, a junction box with a status LED), "
               "and 3.5% are bare sockets with a small fallen panel wedged at the wall's foot (never big enough to read as a step). "
               "Soot darkens the panels above each emergency lamp. The Sparker doors are kit panels.", size=8.4)
y = para(p, y, "The column member (a design change, approved by Matt): a load-bearing column every 6-8 m, with a plinth, a hazard "
               "collar, a cable run with clamps, and a caged housing that carries the emergency lamp where one hangs at its height. "
               "Columns keep clear of monitors, pits, bays, Level 1's cradle and cable, and the Watcher's arena.", size=8.4)
y = still(p, y, rev("DeepStorage_VaultKit_Sheet_v0.1.png"), "The vault kit sheet v0.1 (approved)", 410)
check(53, y)

p = new_page(54)
y = title(p, 62, "29.2 Lighting, Level by Level")
y = para(p, y, "Every working strip light has a lit-air cone (the Rivet/Light Cone shader: soft sides, drifting dust, stuttering "
               "and dying with its tube) and a soft pool on the floor. Strip spots are tighter and stronger, the red halos 3.4 times "
               "their old size, ambient light lower, and a small negative lift lets 25-35% of the frame fall to true black. Energy "
               "fields flash white-blue light onto the floor and the wall behind them, so their rhythm reads from the light alone.", size=8.4)
y = table(p, y, [("Level", L), ("Key light", 190)], [
    ["1 The Stasis Vault", "Cold white from the dead cradle; one working strip per screen"],
    ["2 The Security Corridor", "Stuttering strips; the fields' flashes"],
    ["3 The Sentry Halls", "Red: each emergency lamp a beacon sweeping the wall and floor (0.4 rev/s); strips at 60%"],
    ["4 The Drone Shaft", "A shaft of cold light from the top hatch down the whole climb, flooding once the hatch breaks; strips 40%"],
    ["5 The Watcher's Well", "When it wakes, the arena lights die and its magenta is the key (a dim cold fill keeps its ceramic "
                             "white); they stutter back on with the teleporter's green when it dies. Late fields flash softer"],
], size=7.8)
y = still(p, y, rev("Reviews", "DeepStorage_Lighting_v3", "DeepStorage_Lighting_v3_contact.png"), "Levels 1-5 in build v0.9.8", 360)
y = para(p, y, "Budget: at most 8 shadow-casting lights a level (the strips cast 3; Level 4's hatch shaft is a 4th); gameplay lights "
               "at z <= -1.0.", size=8.0, color=MUTED)
check(54, y)

p = new_page(55)
y = title(p, 62, "29.3 The Roller and 29.4 The Watcher")
y = para(p, y, "The Roller is a Blender model (Tools/Blender/build_roller.py, Docs/Roller_Model_v0.5.png) in ceramic white, as in "
               "the sentries concept: an armoured skirt with a raised plate, bolts, chevrons and DS-07 over treaded wheels with "
               "bolted hubs and suspension, the dome bolted into a collar with seams, a hatch, vents and SEC, finned barrels with "
               "slotted shrouds, the lens deep-set under a visor brow, a red status LED. Its wheels spin, its muzzles glow through "
               "the 0.6 s charge and flare on firing, and a Slam caves the dome, lens and barrels together. It turns round to face "
               "left, so its stencils read the right way.", size=8.2)
y = still(p, y, rev("Reviews", "Roller_v05_InGame", "Roller_v05_Closeups.png"), "The Roller in the game: patrol, 3/4, charge, fire, slammed", 330)
y = para(p, y, "The Watcher is concept v0.5 (Tools/Blender/build_watcher_ceramic.py, Docs/TheWatcher_Concept_v0.5.png): one "
               "ceramic body from the shark-fin mantle down past the eye, the eye flush behind an 8-blade iris (open while it "
               "watches, closing to a pinpoint on the Eye Blast tell), four side lenses, magenta veins that pulse up the body and "
               "light from the eye in the descent. Six ring-chain tentacles: white ceramic rings over a cable core, brass every 4th "
               "ring, a weak-point joint that pulses while pinned. Its eye light follows the iris; it sways on its cables. Damage: "
               "after 2 broken tentacles a crack and a dead side lens; after 4 a swinging snapped cable, a flickering iris and smoke; "
               "dying, the eye cracks. The teleporter's wreck shows all of it.", size=8.2)
y = still(p, y, rev("Reviews", "Watcher_v05_InGame", "Watcher_v05_InGame_contact.png"), "The Watcher v0.5 in the game", 300)
y = para(p, y, "Model markings: stencils on the models (the Watcher's W-0, the Roller's SEC and DS-07) are markings on the "
               "machines, not on-screen text (section 24), each on its own material so it can be dropped. Tests: 37 "
               "DeepStorageTests and 5 CutsceneTests pass; captures in Docs/Reviews.", size=8.0, color=MUTED)
check(55, y)

# ---------------- 6. contents and bookmarks ----------------
toc = doc[2]
for k, (name, page) in enumerate((("29. Deep Storage Art Pass", 53), ("29.2 Lighting, Level by Level", 54),
                                  ("29.3 The Roller and 29.4 The Watcher", 55))):
    y0 = 284.4 + 20.9 * (14 + k)
    text(toc, 66, y0 + 10.7, name, 10.0, INK, bold=True)
    text(toc, 541, y0 + 10.7, str(page), 10.0, INK, bold=True)
    toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": page - 1, "to": pymupdf.Point(0, 0)})
doc.set_toc(doc.get_toc() + [[1, "29. Deep Storage Art Pass", 53], [2, "29.2 Lighting, Level by Level", 54],
                             [2, "29.3 The Roller and 29.4 The Watcher", 55]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.23"})
doc.save(dst, garbage=4, deflate=True)
