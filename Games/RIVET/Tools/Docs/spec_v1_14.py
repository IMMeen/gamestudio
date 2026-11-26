"""Design spec v1.13 -> v1.14: the spec brought up to build v0.8.8 (Matt: "make sure all documentation is up to date").
Sections 21-23 were written as a design before Act One was built; they are rewritten as built, and the rest is corrected
where builds v0.8.0-v0.8.8 changed the game. The Unity project is the source of truth for every number.
  - Cover: version 1.14, matches build v0.8.8.
  - p4 (Overview): in-engine cutscenes, Act One built, act numbering in the build, "show, don't tell" pillar.
  - p8 (section 5): dormant charging bays that power up as the meter fills (v0.8.8).
  - p9: orb economy without the on-screen count (v0.8.7) and with part-filled bays; Slam's built behaviour.
  - p11 (section 6): exit field (no EXIT/LOCKED labels in Unity), charging bay and wall sign rows.
  - p19-20 (section 8): cutscenes are in-engine animations (v0.8.3); the stills are kept as reference.
  - p24 (sections 11, 12): cutscene and descent sounds, M / menu Sound button, the HUD after the no-text pass.
  - Pages 38-45 replaced by pages 38-47: section 21 Act One as built (sentries with the v0.8.1 bolt and the v0.8.6 Sparker
    and hexagon doors, the reworked Watcher with the v0.8.7 shield rule, Levels 1-5 measured from Levels.DeepStorage.cs),
    section 22 Cutscenes as Built (intro, teleporter, rooftop, the Watcher's descent), section 23 changes to Acts Two and
    Three including the v0.6.1-v0.6.4 city work, and new section 24 Presentation at Build v0.8.8 (no text on screen,
    charging bay states, monitors, hexagons, open questions). Contents and bookmarks updated.
Layout and type match the earlier pages (spec_v1_13.py; Arial metrics via Liberation Sans here).
Usage: python -I spec_v1_14.py <v1.13.pdf> <v1.14.pdf> <art dir: holds DeepStorage/, Sparker_Model_v0.3.png, v0.8.7_stills.png, v0.8.8_bay_states.png>
"""
import os, re, sys, pymupdf

src_path, dst, art = sys.argv[1:4]
doc = pymupdf.open(src_path)
FD = "/usr/share/fonts/truetype/liberation/"
ARIAL, ARIAL_B = FD + "LiberationSans-Regular.ttf", FD + "LiberationSans-Bold.ttf"
INK, MUTED, ORANGE = (0x1f / 255, 0x23 / 255, 0x28 / 255), (0x5b / 255, 0x61 / 255, 0x68 / 255), (0xc9 / 255, 0x82 / 255, 0x1f / 255)
HEAD_BG, ROW_ALT, RULE = (0.1216, 0.1373, 0.1569), (0.9569, 0.9451, 0.9176), (0.8471, 0.8235, 0.7765)
L, R_ = 60, 552
FONTS = {False: pymupdf.Font(fontfile=ARIAL), True: pymupdf.Font(fontfile=ARIAL_B)}
log = []



def norm(s):
    return s.replace("\xa0", " ").replace("\xad", "-")


def rgb(c):
    return ((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255


# ---------------- 1. in-place text edits ----------------
def reline(pno, old, new, right=R_):
    """Rewrite the whole text line containing `old` (all its spans, keeping each span's weight, size and colour),
    shrinking the type slightly if the new line would run past `right`."""
    page = doc[pno - 1]
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            full = "".join(norm(s["text"]) for s in l["spans"])
            if old not in full:
                continue
            spans = [dict(s, text=norm(s["text"])) for s in l["spans"]]
            # apply the replacement to whichever span(s) hold it: join, replace, then re-split on the old span boundaries
            # (the replacement lands in the span where `old` starts)
            start = full.index(old)
            pos = 0
            for s in spans:
                n = len(s["text"])
                if pos <= start < pos + n:
                    cut = start - pos
                    rest = old
                    s["text"] = s["text"][:cut] + new + s["text"][cut + len(old):] if len(old) <= n - cut else s["text"][:cut] + new
                    over = len(old) - (n - cut)
                    if over > 0:   # `old` ran into the next span(s): trim them
                        for t in spans[spans.index(s) + 1:]:
                            k = min(over, len(t["text"]))
                            t["text"] = t["text"][k:]
                            over -= k
                            if over <= 0:
                                break
                    break
                pos += n
            x0 = spans[0]["origin"][0]
            width = sum(FONTS["Bold" in s["font"]].text_length(s["text"], fontsize=s["size"]) for s in spans)
            scale = min(1.0, (right - x0) / width) if width else 1.0
            r = pymupdf.Rect(l["bbox"]); r.y0 += 1; r.y1 -= 1
            page.add_redact_annot(r, fill=False)
            page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            x = x0
            for s in spans:
                bold = "Bold" in s["font"]
                size = s["size"] * scale
                page.insert_text((x, s["origin"][1]), s["text"], fontname="L_b" if bold else "L_r",
                                 fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=rgb(s["color"]))
                x += FONTS[bold].text_length(s["text"], fontsize=size)
            log.append(f"p{pno}: {old!r} -> {new!r}" + (f" (type x{scale:.2f})" if scale < 1 else ""))
            return
    log.append(f"NOT FOUND p{pno}: {old!r}")



# ---------------- 2. drawing helpers (as spec_v1_12.py) ----------------
def text(page, x, y, s, size, color, bold=False):
    page.insert_text((x, y), s, fontname="HB_b" if bold else "HB_r", fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=color)


def wrap(s, size, width, bold=False):
    out, line = [], ""
    for word in s.split(" "):
        trial = (line + " " + word).strip()
        if FONTS[bold].text_length(trial, fontsize=size) <= width or not line:
            line = trial
        else:
            out.append(line); line = word
    if line: out.append(line)
    return out


def para(page, y, s, size=9.6, color=INK, x0=L, x1=R_, lh=1.45):
    for ln in wrap(s, size, x1 - x0):
        text(page, x0, y + size, ln, size, color)
        y += size * lh
    return y + 4


def bullets(page, y, items, size=9.6):
    for lead, body in items:
        lines = wrap(lead + " " + body, size, R_ - L - 12)
        text(page, L, y + size, "•", size, INK)
        for k, ln in enumerate(lines):
            if k == 0 and ln.startswith(lead):
                text(page, L + 12, y + size, lead, size, INK, bold=True)
                text(page, L + 12 + FONTS[True].text_length(lead, fontsize=size), y + size, ln[len(lead):], size, INK)
            else:
                text(page, L + 12, y + size, ln, size, INK)
            y += size * 1.45
        y += 3
    return y + 4


def heading(page, y, s, size=13.5, color=ORANGE):
    text(page, L, y + size, s, size, color, bold=True)
    return y + size + 10


def title(page, y, s):
    text(page, L, y + 20.3, s, 19, INK, bold=True)
    return y + 34


def table(page, y, cols, rows, size=8.6):
    xs = [c[1] for c in cols] + [R_ + 6]
    page.draw_rect(pymupdf.Rect(L - 6, y, R_ + 6, y + 18.2), color=None, fill=HEAD_BG)
    for (h, x) in cols:
        text(page, x, y + 12.1, h, size, (1, 1, 1), bold=True)
    y += 18.2
    for k, row in enumerate(rows):
        cells = [wrap(c, size, xs[i + 1] - xs[i] - 10, bold=(i == 0)) for i, c in enumerate(row)]
        h = max(len(c) for c in cells) * size * 1.3 + 9
        if k % 2 == 1:
            page.draw_rect(pymupdf.Rect(L - 6, y, R_ + 6, y + h), color=None, fill=ROW_ALT)
        for i, c in enumerate(cells):
            for j, ln in enumerate(c):
                text(page, xs[i], y + 4 + size + j * size * 1.3, ln, size, INK, bold=(i == 0))
        y += h
        page.draw_line((L - 6, y), (R_ + 6, y), color=RULE, width=0.4)
    return y + 10


def new_page(number):
    p = doc.new_page(width=612, height=792)
    p.show_pdf_page(pymupdf.Rect(0, 0, 612, 56), src, 26, clip=pymupdf.Rect(0, 0, 612, 56))   # running header
    text(p, 558 - FONTS[False].text_length(f"Page {number}", fontsize=7.8), 755.6, f"Page {number}", 7.8, MUTED)
    return p


def clear_body(pno):
    """Blank a page below the running header and above the page number, ready to be rewritten."""
    p = doc[pno - 1]
    p.add_redact_annot(pymupdf.Rect(30, 52, 582, 745), fill=(1, 1, 1))
    p.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_REMOVE, graphics=pymupdf.PDF_REDACT_LINE_ART_REMOVE_IF_TOUCHED)
    return p


def picture(page, path, rect, w=1700):
    pix = pymupdf.Pixmap(path)
    if pix.alpha: pix = pymupdf.Pixmap(pix, 0)
    h = round(w * pix.height / pix.width)
    page.insert_image(rect, stream=pymupdf.Pixmap(pix, w, h, None).tobytes("jpeg", jpg_quality=90))


def sheet(page, y, name, cap, width=R_ - L):
    """A concept sheet (8:5) across the text column, with its caption."""
    path = os.path.join(art, name + ".png")
    pix = pymupdf.Pixmap(path)
    h = width * pix.height / pix.width; x0 = L + (R_ - L - width) / 2
    picture(page, path, pymupdf.Rect(x0, y + 4, x0 + width, y + 4 + h))
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(page, L + (R_ - L - tw) / 2, y + 4 + h + 12, cap, 8.3, MUTED)
    return y + h + 26



def rewrite_block(pno, rect):
    """Blank a block of text (rect in points) so it can be rewritten in place."""
    p = doc[pno - 1]
    p.add_redact_annot(pymupdf.Rect(*rect), fill=(1, 1, 1))
    p.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    return p



# ---------------- 1. in-place edits on the earlier sections ----------------
EDITS = [
    (24, "Collapse crash and thud and the power-up hum (intro); wind, beacon drone and excited chirps",
         "Stasis hum, tremor, alarm, cable sparks and clang (intro); the exit zap (teleporter); wind, beacon drone"),
    (24, "(rooftop).", "and chirps (rooftop); a hum, cable whine and shriek (the Watcher's descent)."),
    (24, "Sound can be muted with M or the on-screen Sound button.", "Sound can be muted with M in play, or with the Sound button on the menus."),
]
for e in EDITS:
    reline(*e)

cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.13", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.14  |  28 October 2026  |  Matches build v0.8.8", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.14")

# drop the old sections 21-23 (pages 38-45); they are rewritten below as built
doc.delete_pages(37, doc.page_count - 1)
src = pymupdf.open("pdf", doc.tobytes())

# section 5's opening paragraph: the dormant bays (v0.8.8)
p = rewrite_block(8, (55, 664, 560, 727))
para(p, 664, "Powers are bought at charging bays: alcoves in a wall at floor level, each with a meter beside it. A bay starts dormant "
             "(a dark frame, no light, no field) and open. While Rivet is inside, his orbs drain into the meter and the bay powers up "
             "with it; if he runs out it keeps that charge until he returns. A full meter brings it fully alive: arcs of its colour pour "
             "into him for 2.3 s. A level with a bay keeps its exit locked (red) until the power is owned (section 24).", size=9.0, lh=1.38)

# section 6: charging bay and wall sign rows
p = rewrite_block(11, (272, 528, 560, 578))
para(p, 529, "Power vendor set into a wall (section 5). Dormant and open until Rivet brings orbs; it powers up as the meter beside "
             "it fills and charges him when full (section 24). The thumbnail shows the look before build v0.8.8.", size=8.2, x0=275, x1=552, lh=1.3)
p = doc[10]
p.add_redact_annot(pymupdf.Rect(272, 594, 558, 620), fill=ROW_ALT)
p.add_redact_annot(pymupdf.Rect(272, 430, 558, 480), fill=ROW_ALT)
p.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
para(p, 437, "Two emitter pylons with a shimmering energy curtain: green when the level can be left (top), red when the level's "
             "required power is missing (bottom). Rivet crackles but passes through a red field.", size=8.6, x0=275, x1=552, lh=1.3)
para(p, 595, "Stencil text on hazard-edged steel plates. Kept in the level data and the editor, but hidden in play since build v0.8.7 "
             "(no on-screen text, section 24).", size=8.2, x0=275, x1=552, lh=1.3)

# section 8: cutscenes are in-engine animations now
p = rewrite_block(19, (55, 93, 560, 134))
para(p, 94, "Since build v0.8.3 every cutscene is an in-engine animation with eased camera moves, hard cuts and a 2.35:1 letterbox; "
            "no captions, dots or advance button. Jump, Esc or Start skips (no label since v0.8.7). Current scenes: section 22; "
            "these frames are the retired intro.", size=9.0, lh=1.4)
p = rewrite_block(20, (55, 456, 560, 485))
para(p, 457, "Frames above: the earlier still-image version. Since build v0.8.3 the scene is a 19 s in-engine animation (section 22). "
             "Afterwards a \"TO BE CONTINUED\" screen returns to the title, where a \"Rooftop scene\" button then allows replays.", size=8.6, lh=1.35)

# section 12: the HUD after the no-text pass
p = rewrite_block(24, (55, 649, 560, 692))
bullets(p, 649, [("HUD:", "only the green health hexagons (top left), a boss's red hexagons, a bay's meter and the height meter in vertical "
                          "levels. Since v0.8.7 there is no level name, orb count, banner, note or hint during play (section 24).")], size=9.4)

# section 9: powers and orb economy (page 9) rewritten for the dormant bays and the hidden orb count
p = clear_body(9)
y = 62
y = table(p, y, [("Power", 59), ("Bay", 128), ("Cost", 178), ("Colour", 226), ("What it does", 282)], [
    ["Jump", "Level 1", "6 orbs", "Cyan", "Rivet wakes unable to jump. Unlocks jumping; the Level 1 exit sits on a ledge only reachable by jumping."],
    ["Double Jump", "Level 3", "15 orbs", "Gold", "Press jump again in mid-air for a second jump (gold burst). The Level 3 exit is on a ledge 190 px up, out of single-jump reach."],
    ["Slam", "Level 4", "20 orbs", "Ember", "Down in mid-air: Rivet dives straight down and slams the floor (section 21). Destroys Rollers and Sparkers, damages "
                                           "The Watcher's pinned tentacles, breaks the Level 4 hatch."],
    ["Magnetism", "Level 10", "20 orbs", "Violet", "Press magnetize in mid-air to emit a field for 0.45 s (longer while held). A chain within "
                                                   "36 px latches Rivet on. Needed from Level 11."],
], size=8.6)
y = para(p, y, "The warehouse's old Jump bay (Level 6) and Double Jump bay (Level 13) are gone: Rivet arrives owning both. Static Burst "
               "and Glide come in Act Three (section 19).", size=9.2, color=MUTED)
y = heading(p, y, "Chains (magnetism in use)")
y = bullets(p, y, [
    ("", "Chains hang from roof trusses or beams and behave as pendulums. Unheld chains sway gently on their own."),
    ("", "Pushing in the direction of the swing pumps it hard (900 units); pushing against it weakly (350). Swing is capped at about 60 degrees."),
    ("", "Up/down climbs the chain at 150 px/s (minimum 45 px from the anchor)."),
    ("", "Letting go keeps the chain's momentum plus a small hop (160 px/s). The same chain cannot be re-grabbed for 0.35 s."),
    ("", "While magnetized or latched, a low electrical hum plays; it rises in pitch with swing speed."),
], size=9.4)
y = heading(p, y, "Orb economy")
y = bullets(p, y, [
    ("", "Orbs (glowing hexagonal power cells) add to a wallet that carries from level to level and is saved. Since build v0.8.7 "
         "the count is not shown on screen (Matt: keep it hidden); a bay's meter is the only readout."),
    ("", "While Rivet is inside a bay his orbs drain into its meter one at a time (the whole cost in about 1.8 s). Short, the bay keeps "
         "its part charge and he can come back with more; any surplus carries on."),
    ("", "Starting the game (or \"Play again\") resets the wallet to 0. Picking a level from the title screen tops the wallet up to that "
         "level's bay cost if needed, so no level can be started in an unwinnable state."),
    ("", "Level 1 has nine orbs reachable without a jump, so players need 6 of those 9. Levels 3 and 4's bays are paid from their "
         "own orbs plus what is carried from earlier Deep Storage levels."),
    ("", "Every level holds at most 20 orbs, and every orb has been verified as collectable (section 15)."),
], size=9.4)
log.append(f"p9 rewritten, ends at y={y:.0f}")

# ---------------- 2. section 1 (page 4): overview, as built ----------------
p = clear_body(4)
y = title(p, 62, "1. Overview")
y = para(p, y, "Rivet is a 2.5D side-scrolling platformer for Windows, built in Unity (the first prototype ran in the browser). The player "
               "guides Rivet, a small ball-bearing droid, up out of a buried high-security vault, through the abandoned warehouse "
               "built over it and out into the ruined city beyond, by rolling, jumping, slamming, swinging and climbing, across "
               "three acts joined by in-engine cutscenes. A separate Challenge Mode offers replayable time trials with a countdown, "
               "an on-screen timer, a ghost of the player's best run and a top-ten leaderboard.", size=9.4)
y = heading(p, y, "Story")
y = para(p, y, "Rivet is kept, inactive, in the deepest chamber of Deep Storage, a high-security underground facility run by an "
               "intelligent security AI called The Watcher. He hangs in a stasis beam until a tremor breaks a cable that shorts the "
               "beam; he drops, bounces off the dais and activates. Rivet fights his way through the failing security, learning "
               "his first abilities, and destroys The Watcher; its destruction powers the teleporter to the surface, which sends him "
               "up into the abandoned warehouse above (section 21).", size=9.4)
y = heading(p, y, "Pillars")
y = bullets(p, y, [
    ("Momentum first.", "Rivet rolls; speed builds the longer a direction is held, and ramps convert that speed into height and distance."),
    ("Earned abilities.", "Rivet wakes without even a jump. Deep Storage's charging bays sell Jump, Double Jump and Slam; the warehouse "
                          "adds Magnetism; the city Static Burst and Glide. Each level that grants a power keeps its exit locked until it is bought."),
    ("Dark, failing spaces.", "A buried vault of stuttering strip lights and red emergency lamps; a warehouse lit only by broken skylights, "
                              "flickering lamps, Rivet's own eye and the glow of acid; a city of smoke and fire."),
    ("Show, don't tell.", "No text on screen during play (section 24): layout, light and colour teach."),
], size=9.2)
y = heading(p, y, "Structure of the game")
y = table(p, y, [("Step", 59), ("Content", 180)], [
    ["Title screen", "Start the game (plays the intro), Challenge mode, pick any level, or open the editor (hidden; see section 13)."],
    ["Intro cutscene", "\"The stasis beam\": 17.6 s in-engine animation ending in Level 1 itself (section 22)."],
    ["Act One: Deep Storage", "Levels 1-5 (section 21). Faulty energy fields, Rollers and Sparkers; Jump, Double Jump and Slam bays; "
                              "The Watcher, the act boss, in Level 5, with its descent cutscene."],
    ["Teleporter cutscene", "\"The teleporter\": 12.6 s. The Watcher's last lens dies, Rivet streaks up the column and condenses in the warehouse."],
    ["Act Two: The Abandoned Warehouse", "Levels 6-16 (The Spillway is Level 7). Ramps, acid, lifts, chains; the Magnetism bay in Level 10."],
    ["Rooftop cutscene", "\"The beacon\": 19 s. The ruined city, a green beacon, Rivet's eye turns green."],
    ["Act Three: The Devastation", "Levels 17-19. Scampers, tremors, wrecks; Static Burst and Glide (section 19)."],
    ["Challenge mode", "Separate time trials outside the main game (section 9): the Acid Hall Time Trial and the Acid Run."],
], size=8.2)
y = para(p, y, "Platform and format: a Windows build from Unity, played with keyboard or a standard controller. Distances in this "
               "document are in game px from the browser prototype's 960 x 540 canvas: 100 game px = 1 Unity unit.", size=8.8, color=MUTED)
log.append(f"p4 rewritten, ends at y={y:.0f}")

LIMIT = 742
pages = {}


def check(n, y):
    log.append(f"p{n} ends at y={y:.0f}" + ("  ** OVERFLOW **" if y > LIMIT else ""))


def still(page, y, path, cap, width):
    pix = pymupdf.Pixmap(path)
    h = width * pix.height / pix.width; x0 = L + (R_ - L - width) / 2
    picture(page, path, pymupdf.Rect(x0, y + 4, x0 + width, y + 4 + h))
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(page, L + (R_ - L - tw) / 2, y + 4 + h + 12, cap, 8.3, MUTED)
    return y + h + 26


# ---------------- 3. section 21: Act One as built ----------------
p = new_page(38); pages["21"] = 38
y = title(p, 62, "21. Act One: Deep Storage")
y = para(p, y, "Deep Storage is a high-security underground storage facility, maintained by an intelligent security AI named The Watcher. "
               "Rivet is kept in its deepest part, inactive, suspended in a stasis beam. A tremor (the same tremors that shake the city "
               "in Act Three) breaks the machinery powering the beam; Rivet drops to the floor and activates. Deep Storage's levels are "
               "corridors laden with security measures, made faulty by the failing power but still dangerous. The act teaches Rivet's "
               "first abilities, so that he reaches the warehouse with Jump, Double Jump and Slam. The Watcher is the act boss in "
               "Level 5; its destruction activates the teleporter to the surface. Built in build v0.8.0 and refined through v0.8.8.")
y = heading(p, y, "Structure of the act")
y = table(p, y, [("Level", 59), ("Teaches", 160), ("Threats", 300), ("Bay", 470)], [
    ["1 The Stasis Vault", "Rolling and ramps with no jump, then buying Jump", "None: tremor-tilted floor plates and cable trenches", "Jump (6)"],
    ["2 The Security Corridor", "Timing faulty energy fields; using the jump", "Energy fields; one Roller at the end", "-"],
    ["3 The Sentry Halls", "Rollers: cover, jumping the bolt, luring them into fields", "Rollers, energy fields, pits", "Double Jump (15)"],
    ["4 The Drone Shaft", "Climbing with Double Jump; Sparkers; Slam", "Sparkers from hexagon wall doors, a Roller on a gantry", "Slam (20)"],
    ["5 The Watcher's Well", "Everything at once", "The Watcher; a short approach corridor first", "-"],
], size=8.4)
y = heading(p, y, "Level numbering")
y = para(p, y, "Since build v0.8.0 the game uses the act numbering throughout: the level list, the title screen's grid of nineteen, "
               "the quick level keys, saved progress (saved level edits moved up five slots) and the tests.", size=9.2)
y = table(p, y, [("Act", 59), ("Levels", 230), ("Described in", 400)], [
    ["One: Deep Storage", "1-5", "Section 21"],
    ["Two: The Abandoned Warehouse", "6-16 (The Spillway is 7)", "Sections 7 and 23"],
    ["Three: The Devastation", "17-19", "Sections 19 and 23"],
], size=8.4)
y = heading(p, y, "Health and Rivet's eye")
y = para(p, y, "One more green hexagon for each act reached (section 20): three in Deep Storage, four in the warehouse, five in the "
               "city. Rivet's eye is black while he hangs inactive in the beam, wakes blue, and turns red (aggression) while a sentry "
               "has seen him or The Watcher is fighting him, as it does with Scampers. It turns green on the rooftop, as before.", size=9.2)
check(38, y)

p = new_page(39)
y = heading(p, 62, "Abilities")
y = para(p, y, "All three are bought at charging bays (section 5), and each bay's level keeps its exit locked until the power is owned. "
               "Jump and Double Jump keep their tuning (section 4).", size=9.2)
y = table(p, y, [("Ability", 59), ("Control", 140), ("Behaviour", 268)], [
    ["Jump", "Space / Up / W; A", "Rises about 126 px; hold for higher. Bought in Level 1."],
    ["Double Jump", "Jump again in mid-air", "0.85 x jump; about 217 px of total rise. Bought in Level 3."],
    ["Slam", "Down (S / down arrow / left stick or d-pad down) in mid-air",
     "Rivet stops rising and dives straight down at 1,150 px/s with an ember-orange streak, then hits the floor with a flash, a dust "
     "ring and a short screen shake. A shockwave runs 130 px either way along the ground. A Roller or Sparker under the dive or in "
     "the shockwave is destroyed, a Scamper destroyed, a Heavy Loader loses a red hexagon. A Slam on any part of a pinned Watcher "
     "tentacle damages it; a second breaks it. Breaks the Level 4 hatch. Bought in Level 4 and owned from then on (the Ground Slam)."],
], size=8.6)
y = heading(p, y, "Energy fields")
y = para(p, y, "The Sandbox's zappers (section 17), installed as security: a vertical arc of white-blue energy between a floor and a "
               "ceiling emitter. Deep Storage's are faulty, so they flicker on and off instead of standing on.", size=9.2)
y = table(p, y, [("Behaviour", 59), ("Detail", 170)], [
    ["Cycle", "Each field has its own on and off times (usually on 1.6 s, off 1.4 s; Level 2's wave 1.4 / 1.6) and an offset, so a run of them makes a rhythm to read."],
    ["Stutter", "About 0.35 s of weak flickers before it switches on. The safe window is the dark gap after it switches off."],
    ["Fault", "A faulty field drops out at odd moments or flicks on for a beat inside its off time. Seeded, so every run sees the same faults."],
    ["Damage", "Touching a live field costs 1 hexagon, with knockback and 1.2 s of grace (the trap rule, section 20)."],
    ["Against sentries", "A Roller that drives into a live field is destroyed; a Sparker that dives through one bursts. A live field also "
                         "blocks a Roller's shot, so it drives forward to get past: luring it in is a tactic."],
    ["Late fields", "The Watcher's Well has two fields (on 2.6 s, off 0.45 s) that only light in the fight's last phase."],
], size=8.6)
y = heading(p, y, "Look and lighting")
y = para(p, y, "Darker and colder than the warehouse, with The Watcher's Well the darkest level and Levels 1-4 brighter (art pass, "
               "v0.8.1). Every light has a source: cold white ceiling strip lights, many stuttering or dead, with light cones under "
               "them; deep red emergency lamps with halos; the white-blue of energy fields; the magenta of every Watcher lens; bays, "
               "orbs and Rivet's eye. The back wall is large hexagonal vault panels with thin seams (enlarged in v0.8.5 and again in "
               "v0.8.7, so the background reads calm behind the play); floor edges are hazard-striped and Levels 1-4 have a ceiling "
               "band. The ribbed bulkheads were removed (Matt found them incongruous). Levels 1-4 each have one or two large Watcher "
               "monitors (section 24).", size=9.2)
check(39, y)

p = new_page(40)
y = heading(p, 62, "Sentries: Rollers and Sparkers")
y = para(p, y, "The Watcher's security robots. Every one sees through the Watcher's magenta, so the player learns one colour for "
               "\"it has seen you\". They are minor enemies: no health bar, one hit destroys them (section 20). After a fall or a "
               "respawn, live sentries return to their posts; destroyed ones stay destroyed.", size=9.2)
y = table(p, y, [("Roller", 59), ("As built (v0.8.8)", 150)], [
    ["Look", "A wheeled turret 55 px tall and 75 px long with a black metal dome, a magenta lens and twin emitters on two fat wheels. Low enough to jump."],
    ["Patrol and pursue", "Rolls its strip at 60 px/s. Senses Rivet within 420 px ahead or 180 px behind (120 px up or down), turns (0.4 s), then "
                          "pursues at 150 px/s, slower than Rivet's 380, keeping 160-420 px away to shoot."],
    ["Bolt", "Charges 0.6 s, then fires a short magenta bolt (40 px long) straight ahead at 520 px/s, 30 px above the floor, out to 480 px. "
             "Walls, blast barriers, crates and live fields stop it. 1 hexagon, knockback and grace. 1.4 s cooldown (Matt, v0.8.1: a "
             "dodgeable burst instead of the long beam)."],
    ["Beating it", "Jump the bolt or duck behind cover. Destroyed by a Slam onto it or its shockwave, by a Sparker's burst, or by driving "
                   "into a live field. Landing on its dome only bounces Rivet off; its body shoves him aside."],
], size=8.2)
y = table(p, y, [("Sparker", 59), ("As built (v0.8.8)", 150)], [
    ["Look", "Model v0.3 (Matt approved): a black metal boomerang, 30 px across, with a thin magenta edge, magenta running lights on the "
             "tips and a magenta dome, the Watcher's eye, with a hot pupil. Blue-white thrusters underneath; the dome and underside glow "
             "brighter as it charges. It spins like a thrown boomerang as it dives."],
    ["Hexagon doors", "Sparkers come out of the back wall. A hexagon panel slides up suddenly (0.15 s) over a glowing magenta socket and the "
                      "Sparker flies out (by 0.45 s). Level 4 has four doors, each releasing one every 6 s while Rivet is near (two alive "
                      "per door at most); the Well has two, either side of The Watcher."],
    ["Lock on and dive", "Out of a door with Rivet below, it dives almost at once after a 0.4 s lock ring. Otherwise it patrols 180-220 px "
                         "up at 70 px/s, senses Rivet within 360 px across and anywhere below, locks on for 1.0 s (a magenta ring on the "
                         "floor where he is), then dives in a straight line at 600 px/s to that spot. No homing: rolling out of the ring dodges it."],
    ["EMP burst", "Bursts on touching the floor, a wall, Rivet or a Roller: anything within 75 px is hit (Rivet loses a hexagon, a Roller "
                  "is destroyed). A live field bursts it; a Slam shockwave pops a low one harmlessly."],
], size=8.2)
y = still(p, y, os.path.join(art, "Sparker_Model_v0.3.png"), "Sparker model v0.3, approved by Matt and in the game since build v0.8.6", 250)
check(40, y)

p = new_page(41)
y = heading(p, 62, "The Watcher")
y = para(p, y, "The facility's security AI, given a body: a gigantic squid-like robot hanging from cable bundles over its arena, between "
               "Rivet and the teleporter to the surface. An armoured mantle, one giant eye (a black iris in a magenta rim around a hot "
               "pupil) with smaller lenses beside it, and six segmented tentacles ending in electrode tips. A boss: six red hexagons, "
               "one per tentacle. It waits up in the dark; when Rivet reaches the first blast shield the descent cutscene plays "
               "(section 22) and the fight begins. It attacks only while Rivet is in the arena.", size=9.2)
y = table(p, y, [("Attack", 59), ("As built (v0.8.8)", 150)], [
    ["Eye Blast", "The iris closes (0.9 / 0.8 / 0.65 s by phase), then a magenta ray strikes the floor at one side of the arena and sweeps "
                  "across at 600 px/s. Its damaging foot is the bottom 110 px, so a jump clears it. It never passes a blast shield: it "
                  "stops on the shield in a shower of sparks, and Rivet behind it is safe. 1 hexagon, knockback and grace."],
    ["Tentacle Lash", "A tentacle rears and crackles white-blue (0.6 / 0.55 / 0.5 s), then whips down across 200 px of floor centred "
                      "where Rivet was and stays pinned, electrified (1.7 / 1.4 / 1.2 s). Touching it costs 1 hexagon. A shield stops it "
                      "(v0.8.7): one aimed past a shield comes down against its near face, so Rivet behind a shield is safe from lashes too."],
    ["The opening", "A Slam on any part of a pinned tentacle: the first hit yanks it back sparking and half its red hexagon goes; the "
                    "second breaks it. Nothing else hurts The Watcher."],
], size=8.3)
y = table(p, y, [("Phase", 59), ("What changes", 130)], [
    ["Above 4 left", "One lash at a time; an Eye Blast after every second lash."],
    ["Above 2 left", "Lashes in pairs with a blast after each pair, sweeping there and back. Sparkers come out of the two wall doors "
                     "between attacks: one at a time, a Sparker waits while The Watcher attacks, and one locking on holds back its next attack."],
    ["The rest", "The two late fields flicker on and the tells get faster still."],
    ["Destroyed", "The last tentacle breaks: it overloads, tears loose and crashes into the well, and the teleporter (the level's exit) powers up."],
], size=8.3)
y = para(p, y, "The arena is 1,620 px of floor with two blast shields, after an approach corridor with a checkpoint at the door. Rivet "
               "arrives with three green hexagons.", size=8.8, color=MUTED)
y = still(p, y, os.path.join(art, "v0.8.7_stills.png"), "Build v0.8.7: the descent, a lash stopped against a shield, and Levels 1 and 4", 262)
check(41, y)

p = new_page(42)
y = heading(p, 62, "Levels 1-5 as built")
y = para(p, y, "Measured against Rivet's reach and checked by playtest bots (Levels 2, 3 and the Watcher fight are finished by bots in "
               "the tests). Signs listed here are in the level data but hidden in play since v0.8.7 (section 24).", size=9.2)
y = table(p, y, [("Level", 59), ("Layout", 160)], [
    ["1 The Stasis Vault", "5,900 px. Rivet starts beside the dead stasis cradle under the sparking cable from the intro, with no jump. "
                           "Four tremor-tilted ramps launch him over three cable trenches. The Jump bay (6) sits under the exit ledge. "
                           "14 orbs, nine of them reachable without a jump; four checkpoints; two Watcher monitors. No enemies."],
    ["2 The Security Corridor", "5,600 px of low corridors. One field alone, two on steps, a wave of three with offset rhythms, then one "
                                "that faults. A single Roller waits at the end with a crate for cover. 14 orbs, four checkpoints, one monitor."],
    ["3 The Sentry Halls", "6,200 px of wide halls: two pits, three blast barriers, two fields and four Rollers, one placed to be lured "
                           "into a field. The Double Jump bay (15) opens the exit ledge 190 px up. 13 orbs, four checkpoints, two monitors."],
    ["4 The Drone Shaft", "A vertical shaft climbing about 1,700 px: nine zig-zag gantries 170 px apart (a single jump rises about 129), "
                          "four Sparker doors, the Slam bay (20) on a ledge halfway up and a Roller on the gantry above it to crush. At "
                          "the top a hatch only a Slam breaks leads to the exit. 18 orbs, four checkpoints, two monitors."],
    ["5 The Watcher's Well", "2,760 px: a short corridor with a checkpoint at the arena door, then The Watcher's arena (above). Three orbs. "
                             "Its destruction powers the teleporter; touching the pad plays \"The teleporter\" and Level 6 begins."],
], size=8.4)
y = sheet(p, y, "DeepStorage/DeepStorage_Levels_Concept_v0.2", "Deep Storage level concepts v0.2 (pre-build): one slice of each level and the act's look", width=420)
check(42, y)

# ---------------- 4. section 22: cutscenes ----------------
p = new_page(43); pages["22"] = 43
y = title(p, 62, "22. Cutscenes as Built")
y = para(p, y, "Since build v0.8.3 every cutscene is an in-engine animation on one clock (art director review, "
               "Docs/Reviews/Cutscenes_Cinematic_Review_v1.md): eased camera moves, hard cuts, camera shake where something hits, and "
               "a symmetric 2.35:1 letterbox. No captions, progress dots or advance button; Jump, Esc or Start skips (the Skip label is "
               "hidden since v0.8.7). Each scene has its own synthesized sound.", size=9.2)
y = table(p, y, [("Intro: \"The stasis beam\" (17.6 s)", 59), ("", 230)], [
    ["0.0-4.4 Reveal", "The camera tilts down the stasis beam, a solid shaft of energy between two emitter rings, to Rivet hanging with "
                       "his eye and antenna black and his face tilted 10 degrees up. The Watcher's lenses wake in the dark at 2.6 s."],
    ["4.4-6.6 Tremor", "Two seconds of camera shake and falling grit; the alarm snaps on."],
    ["6.6-9.4 Cable", "A hatch bursts and a broken cable drops, flails and showers sparks; its lash shorts the beam."],
    ["9.4-12.0 Drop", "The beam gutters out, a beat of silence, he drops, clangs on the dais and bounces the instant he hits it (v0.8.5), "
                      "up and over the emitter ring and the lip (v0.8.4), landing on the floor clear of the dais."],
    ["12.0-17.6 Wakes", "Low on his face axis as the dust settles; an axial cut to the close-up keeps his pose identical as his eye "
                        "flickers and holds blue. Level 1 then plays the roll-out under the letterbox, beneath the same sparking cable."],
], size=8.2)
y = table(p, y, [("\"The teleporter\" (12.6 s)", 59), ("", 230)], [
    ["0.0-4.2 Aftermath", "Opens on the exit flash; the camera cranes up from the wreck as the green column fades and the Watcher's last lens dies."],
    ["4.2-7.8 Up", "The camera tilts up the column as a green streak races past it; a flash at the top."],
    ["7.8-12.6 Arrival", "A dusty warehouse corner: a dead pad flares, Rivet condenses out of the streak, his eye turns from green back to "
                         "blue and he looks around. Level 6 continues the roll-out."],
], size=8.2)
y = table(p, y, [("Rooftop: \"The beacon\" (19 s)", 59), ("", 230)], [
    ["0.0-8.6", "He rolls out of the stair-house door onto the roof; the camera cranes up over his shoulder to the ruined city."],
    ["8.6-16.2", "A green beacon punches up on the right; he turns, and in close-up his eye turns green."],
    ["16.2-19.0", "Wide: he rolls off toward the streets; fade to black, then \"TO BE CONTINUED\"."],
], size=8.2)
y = table(p, y, [("The Watcher's descent (6.6 s)", 59), ("", 230)], [
    ["When", "In The Watcher's Well, when Rivet reaches the first blast shield (v0.8.7; it replaced the v0.8.1 scene that played as "
             "Level 5 loaded). In-engine, in the level itself, once each time the level is started."],
    ["Shots", "The Watcher lowers out of the dark on its cables and stops with a jolt (2.4 s); its tentacles rear and writhe as the eye "
              "snaps open (3.4 s); a shot over Rivet's shoulder. Then it cuts back to play and the fight begins."],
], size=8.2)
check(43, y)

# ---------------- 5. section 23: changes to Acts Two and Three ----------------
p = new_page(44); pages["23"] = 44
y = title(p, 62, "23. Changes to Acts Two and Three")
y = heading(p, y, "Level 6: The Loading Floor, redesigned (v0.8.0)")
y = para(p, y, "Rivet arrives from Deep Storage with Jump, Double Jump and Slam, so the Jump bay, its cubby and the \"Jump: offline\" "
               "line are gone and the level needs jumps to finish. It keeps its length (about 5,900 px) and its fallen-panel ramps. "
               "Rivet arrives on a long-dead teleporter pad and rolls off toward the dock-door light.", size=9.2)
y = table(p, y, [("Stretch", 59), ("Layout", 150), ("Why it needs a jump", 380)], [
    ["Start", "Flat run; the four left-wall bonus orbs, now reached straight away.", "The bonus orbs sit 90-180 px up."],
    ["Ramp pits", "Pits after fallen-panel ramps, widened to 200-240 px.", "A ramp alone clears 120-150 px; he jumps off the lip."],
    ["Loading dock", "A dock with crates on it, then a stack of pallets.", "Too high to roll up; the stack needs a double jump."],
    ["Open pit", "A 300 px pit with no ramp, after a long run-up and a checkpoint.", "Only a running jump clears it."],
    ["Exit", "The old bay cubby is filled in; crate steps climb to the exit ledge.", "Each step is a single jump."],
], size=8.4)
y = heading(p, y, "Level 7: The Spillway (v0.7.0)")
y = para(p, y, "Four ramps launch Rivet over wide acid pits (520-800 px). A ramp alone falls short, and so does a jump at the top of the "
               "ramp: he lands on a post standing in the acid and jumps from it to the far side; the last pit has two posts. The "
               "floors between pits take the whole level in one unbroken roll (a bot holding right never drops below 300 px/s, collects "
               "all 14 orbs and finishes in about 11.5 s). The jump off each post works anywhere in its last 80 px. Four checkpoints.", size=9.2)
y = heading(p, y, "Other knock-on changes (v0.8.0)")
y = bullets(p, y, [
    ("Level 13 bay.", "The Double Jump bay (50 orbs) is removed; its exit ledge still needs the double jump Rivet now owns."),
    ("Ground Slam.", "Owned from Level 4, so it is in the warehouse and the city too."),
    ("Health.", "Three hexagons in Act One, four in Act Two, five in Act Three."),
    ("Title screen and saves.", "Nineteen level buttons; Start the game plays \"The stasis beam\" and begins Level 1."),
    ("Warehouse and city acid.", "On their own lighting layer (v0.8.1), so no shadows or skylight patterns fall on it."),
], size=9.0)
check(44, y)

p = new_page(45)
y = heading(p, 62, "Act Three since spec v1.12 (builds v0.6.1-v0.6.4)")
y = bullets(p, y, [
    ("Ruined city art.", "Levels 17-19 are dressed with the Destroyed Buildings and Debris Pack: wall stubs, pillars, slabs and rubble "
                         "along the street, destroyed blocks and skeletal towers on a far street that runs back into smoky fog, the "
                         "pack's cracked asphalt, and its concrete chunks as tremor debris. The far rows sit on their own dim lighting "
                         "layer so the play strip is the brightest thing in frame; v0.8.1 made the grade less brown and added fires in Level 19."),
    ("Tremor debris.", "Every chunk comes loose above the top of the view (under a thin slab like the overpass deck, it breaks off the "
                       "underside), and a solid, throbbing shadow on the street darkens and tightens as it falls."),
    ("Thrown wrecks.", "Vehicles can be rotated and thrown: in Level 17 an upside-down car ramps off the van over the first toxic pit; "
                       "in Level 18 one bridges the widest crack and a car tips against the bus as a ramp; in Level 19 a car nose-down on "
                       "a car launches the lake glide and a car on the van roof raises the big-crevasse take-off. Orbs re-placed along "
                       "the traced jump and glide lines."),
    ("Scamper model v0.5.", "Two thin braided head cords to the waist, swung by a spring chain, with green sparking tips that reach for "
                            "Rivet and stream sparks while they drain him."),
    ("Scamper drop-ins.", "Packs no longer start on the street: each lurks above and drops in, one after another, as Rivet nears its "
                          "strip, with a shadow where each lands; one landing on Rivet grabs on. Packs: Level 17 1/3/4/2, Level 18 1/4/5, Level 19 4/5/5."),
    ("Scamper eyes and alert.", "The sensor eye is red: dim while it paces, bright once it senses Rivet. A Scamper that spots him flashes "
                                "red and white-orange for 0.6 s, and every Scamper within 320 px on about the same level comes for him too "
                                "for 2.5 s. A called Scamper doesn't pass the call on."),
], size=9.0)
check(45, y)

# ---------------- 6. section 24: presentation at v0.8.8 ----------------
p = new_page(46); pages["24"] = 46
y = title(p, 62, "24. Presentation at Build v0.8.8")
y = heading(p, y, "No text on screen")
y = para(p, y, "Matt (v0.8.7): nothing is written on screen during play; the levels, light and colour teach. Menus (title, pause, "
               "game over, level complete, Challenge Mode screens) keep their text. One switch in code, RivetUI.NoText.", size=9.2)
y = table(p, y, [("Hidden in play", 59), ("Still shown", 300)], [
    ["Wall signs and bay numerals", "Green health hexagons, top left"],
    ["Level name and orb count (Matt: keep the count hidden)", "A boss's red hexagons"],
    ["Banners, notes, \"Jump: offline\" and the sound hint", "A bay's meter beside it"],
    ["The cutscene Skip label and the challenge ghost's label", "The height meter in vertical levels"],
], size=8.4)
y = heading(p, y, "Charging bays (v0.8.8)")
y = table(p, y, [("State", 59), ("Look and rules", 150)], [
    ["Dormant", "How Rivet first sees it: a dark frame with no light and no energy field. There is no energy wall, so he can roll straight in."],
    ["Powering up", "While he is inside, his orbs drain into the meter one at a time and the field and glow build with it, weak and flickering."],
    ["Part-filled", "If he runs out of orbs it keeps that charge until he comes back with more."],
    ["Fully active", "When the meter is full it comes fully alive with a flash, pulls him to the centre and charges him for 2.3 s. Once he "
                     "has the power it dims to a faint, spent glow."],
    ["On screen", "The camera catches up as Rivet nears a bay, so the whole bay is on screen when he enters (checked on the Level 1 and 10 bays)."],
], size=8.4)
y = still(p, y, os.path.join(art, "v0.8.8_bay_states.png"), "Build v0.8.8, Level 1's bay: dormant, powering up, part-filled, fully active", 380)
check(46, y)

p = new_page(47)
y = heading(p, 62, "The Watcher's monitors (v0.8.5)")
y = para(p, y, "Levels 1-4 each have one or two large screens, placed by hand on open wall clear of signs, lights and docks, instead of "
               "many small ones. Each shows the Watcher's eye: a black iris in a magenta rim with a glowing magenta pupil that turns "
               "slowly to follow Rivet, and tightens and burns hotter as he comes near.", size=9.2)
y = heading(p, y, "Background hexagons")
y = para(p, y, "The hexagonal wall panels behind Deep Storage, the intro and the teleporter scene were enlarged about 1.7 times in "
               "v0.8.5 and doubled again in v0.8.7, with thin seams, so the background is calm behind the play. The Sparkers' wall "
               "doors are panels of the same grid.", size=9.2)
y = heading(p, y, "Open questions")
y = bullets(p, y, [
    ("Teaching without text.", "Signs carried the early lessons (rolling, the flicker, luring Rollers, the Slam). Outside playtests should "
                               "confirm the levels teach these on their own, and that players can judge a bay without seeing their orb count."),
    ("Warehouse orbs.", "What, if anything, should the surplus buy now that Levels 6 and 13 sell nothing? (Static Burst would also settle "
                        "its open unlock question, section 16.)"),
    ("Backstory.", "Why Rivet was stored, and by whom, is left open; the story stays with what Matt described."),
    ("Older stills.", "Thumbnails and level stills in sections 6, 7 and 8 predate builds v0.8.x (signs, bays and HUD text show in them)."),
    ("Unity-era text.", "Sections 11, 13 and 14 still describe the browser prototype in places; the level editor does not open Levels 1-5, "
                        "which are built in code."),
    ("Flingers.", "Still planned, not built (section 18)."),
], size=9.2)
check(47, y)

# ---------------- 7. contents and bookmarks ----------------
toc = doc[2]
y0 = 284.4 + 20.9 * 5
toc.add_redact_annot(pymupdf.Rect(60, y0 - 2, 560, y0 + 20.9 * 5), fill=(1, 1, 1))
toc.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
for lk in list(toc.get_links()):
    if lk.get("from") and lk["from"].y0 >= y0 - 2:
        toc.delete_link(lk)
for k, (name, pg) in enumerate((("21. Act One: Deep Storage", 38), ("22. Cutscenes as Built", 43), ("23. Changes to Acts Two and Three", 44),
                                ("24. Presentation at Build v0.8.8", 46))):
    yy = y0 + 20.9 * k
    text(toc, 66, yy + 10.7, name, 10.0, INK, bold=True)
    text(toc, 541 if pg < 100 else 535, yy + 10.7, str(pg), 10.0, INK, bold=True)
    toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, yy, 552, yy + 13), "page": pg - 1, "to": pymupdf.Point(0, 0)})

ren = {'Rooftop: "The beacon" (plays after Level 16)': 'Rooftop: "The beacon" (plays after Level 16)'}
t = [row for row in doc.get_toc() if row[2] < 38]
t += [[1, "21. Act One: Deep Storage", 38], [2, "Structure of the act", 38], [2, "Level numbering", 38], [2, "Health and Rivet's eye", 38],
      [2, "Abilities", 39], [2, "Energy fields", 39], [2, "Look and lighting", 39], [2, "Sentries: Rollers and Sparkers", 40],
      [2, "The Watcher", 41], [2, "Levels 1-5 as built", 42], [1, "22. Cutscenes as Built", 43], [1, "23. Changes to Acts Two and Three", 44],
      [2, "Level 6: The Loading Floor, redesigned", 44], [2, "Level 7: The Spillway", 44], [2, "Other knock-on changes", 44],
      [2, "Act Three since spec v1.12", 45], [1, "24. Presentation at Build v0.8.8", 46], [2, "No text on screen", 46],
      [2, "Charging bays", 46], [2, "The Watcher's monitors", 47], [2, "Background hexagons", 47], [2, "Open questions", 47]]
doc.set_toc(t)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.14"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
