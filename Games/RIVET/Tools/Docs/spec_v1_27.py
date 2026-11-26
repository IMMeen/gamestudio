"""Design spec v1.26 -> v1.27: Act Three, the city (Levels 27-41), as built on art/city-phase1 (Matt, 2026-11-09).
  - Cover: version 1.27.
  - New pages 62-63, section 32: the fifteen city levels (the strata, what each holds), the new enemies (Flinger, Mega Loader, Lookout, Climber),
    the sixth-hexagon bay and the optional Glide bay, the crack rule, the portal-out ending, with stills.
Layout and type as spec_v1_21.py (whose helpers this reuses).
Usage: python -I spec_v1_27.py <v1.26.pdf> <v1.27.pdf> <project root>
"""
import os, re, sys

here = os.path.dirname(os.path.abspath(__file__))
src_text = open(os.path.join(here, "spec_v1_21.py"), encoding="utf-8").read()
helpers = src_text[src_text.index("import os"):src_text.index("# ---------------- 1. cover ----------------")]
helpers = helpers.replace('fontname="L_b" if bold else "L_r"', 'fontname="R27_b" if bold else "R27_r"')
exec(helpers)
rev = lambda *p: os.path.join(proj, "Docs", *p)

cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.26", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.27  |  9 November 2026  |  Matches build v0.12.0", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.27")

p = new_page(62)
y = title(p, 62, "32. Act Three: The City (Levels 27-41)")
y = para(p, y, "Fifteen levels in four strata: the Streets (27-31), the Underground (32-35), the Rooftops (36-40) and the Portal (41). "
               "Every city level has 20 orbs (one hidden off the main route), only its start as a checkpoint, no instant death (a crack or toxic pit "
               "costs one hexagon, never the last, and puts Rivet back on the edge he fell from), and a bot test that reaches the exit. Reviews: Docs/Reviews/City_*.", size=8.4)
y = table(p, y, [("#", L), ("Level", L + 22), ("What it holds", L + 150)], [
    ["27-28", "Streets", "the Phase 1 look (Level 28 approved by Matt); the first Flinger on 28"],
    ["29", "The Storefronts", "a frontage with a crack, a toxic puddle, the first Flinger on the flat past the van, three Scamper packs, tremors"],
    ["30", "The Bus Depot", "the Mega Loader mini-boss; the exit stays locked until it is down; a Flinger, toxic gap, hidden orb above a van"],
    ["31", "The Crossroads", "two Flingers, a Lookout on the street ahead of the pack at the far end"],
    ["32", "The Subway Stairs", "into the Underground: the stair shaft's daylight, tubes, galleries running parallel to Rivet's"],
    ["33", "The Platform", "the free sixth-hexagon bay (later levels start with six); Climbers, a Lookout, a Flinger"],
    ["34", "The Flooded Tunnel", "cyan water over the tracks, two Flingers, a toxic pit"],
    ["35", "The Maintenance Crawl", "tight and dark: packs, Climbers, a Lookout, a Flinger; one work lamp"],
    ["36", "The Burning Blocks", "fires in every gap; cracks; the Rooftops open"],
    ["37-40", "Fire Escapes, Crane Yard, Skybridge, Beacon Roofs", "Flingers on up to three roofs, Lookouts and Climbers, the optional Glide bay (39), the searchlight and red Beacon pulse (40)"],
    ["41", "The Portal", "the last street: a Flinger, a Lookout, and the portal Rivet leaves through"],
], size=7.2)
y = still(p, y, rev("Reviews", "City_Levels_v2", "Levels_Contact_v2.png"), "Levels 30-41 in game (two frames each)", 300)
check(62, y)

p = new_page(63)
y = title(p, 62, "32.1 The City's Enemies, Bays and Ending")
y = heading(p, y, "Enemies", size=11)
y = bullets(p, y, blt([
    "Flinger (design approved by Matt): a tracked artillery robot, 1.07 u tall, that sees Rivet along a clear line (600 px, not closer than 130), "
    "winds up for 1 s and lobs rubble in an arc that costs half a hexagon; its shadow on the street is the warning; walls and ceilings are cover; "
    "a Static Burst or Ground Slam wrecks it.",
    "Mega Loader (Matt): the Bus Depot's mini-boss, 1.5x the Heavy Loader, three red hexagons, plus a spin slash. It spins up for 1.3 s, rushes to the "
    "edge of its strip (blades sweep 60-190 px above the floor; roll under them), then recalibrates for 3.5 s. A Static Burst then stuns it (no damage); "
    "a double jump and Ground Slam on its head takes half a hexagon, and it wakes after 0.8 s, so each hit needs a new Burst. The exit stays locked until it is down.",
    "Lookout: a tall Scamper (78 px) that stands still on a perch; when Rivet is within 640 px its eye lens lights a laser sight that tracks him "
    "(harmless), then after 0.9 s it sounds the alarm: every Scamper within 1300 px comes for him. It never grabs; a stomp downs it, a Burst or Slam destroys it.",
    "Climber: a long-armed Scamper with grapple hooks that leaps 263 px up (a Scamper's leap is 58) to reach ledges and wrecks, then behaves as a Scamper.",
]), size=7.9)
y = still(p, y, rev("Reviews", "Scamper_Variants_InGame_v1", "Variants_InGame_v1.png"), "Lookout: laser lock, then the alarm; Climber: chasing, then the grapple leap", 360)
y = heading(p, y, "Bays and the ending", size=11)
y = bullets(p, y, blt([
    "Sixth hexagon (Level 33, free): the bay on The Platform adds a sixth hexagon; Levels 34-41 start with six. The Threshold's bay (Deep Storage) added the fourth, Level 33's the sixth.",
    "Glide extension (Level 39, optional, 6 orbs): Glide's fuel goes from 3 s to 5 s; Levels 40 and 41 start with it.",
    "Portal-out ending: leaving the Portal fades a flash of its green to black with no text on screen (Matt). "
    "The clear screen before it keeps its stats and the target line. A full cutscene can replace the flash later.",
    "Kit: rounded kit vehicles stand in for the old wrecks (same collision), street props dress the back street of Levels 29-41, and "
    "the Underground and Rooftops carry their own kits and lighting (docs: City_LightingPlan_v1).",
    "Look: the Streets keep the Phase 1 look (cold matte street, Level 28 approved). The Underground (32-35) is lit by cold green tubes, "
    "a daylight shaft down the stairs, parallel galleries seen through wall openings with their own pools of light and patrolling silhouettes. "
    "One key light per stratum, none casting shadows: street lamps (Streets), the stair shaft (Underground), fire uplight (Rooftops), "
    "a red aircraft-warning pulse on one mast (Beacon, 40) and the portal's green (41).",
    "Challenge targets: Levels 29-41 show 'Target N s, beaten / not yet' on the clear screen (about twice a bot's clean run; the Bus Depot adds a minute "
    "for the Mega Loader). Scamper LODs: 19,311 / 6,000 / 1,999 triangles on one rig. No text on screen in play or on the ending (Matt's rule).",
]), size=7.9)
check(63, y)

doc.set_toc(doc.get_toc() + [[1, "32. Act Three: The City (Levels 27-41)", 62], [2, "32.1 The City's Enemies, Bays and Ending", 63]])
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.27"})
doc.save(dst, garbage=4, deflate=True)
