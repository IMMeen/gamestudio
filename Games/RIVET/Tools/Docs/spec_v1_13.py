"""Design spec v1.12 -> v1.13: a new Act One, Deep Storage (Matt). The warehouse becomes Act Two: The Abandoned Warehouse
and the city Act Three: The Devastation, and every level is renumbered: Deep Storage 1-5, warehouse 6-16, city 17-19.
  - Level numbers renumbered in place throughout (the spec's own numbers predated The Spillway: old n -> n + 6, old 1 -> 6).
  - p4 (Overview) rewritten: the new story, pillars and a structure table for all three acts.
  - p9 (Powers) rewritten: Jump, Double Jump and Slam move to Act One's bays; the warehouse keeps Magnetism (Level 10).
  - Act names fixed in place (cover, running header, contents, section 7/8/19 headings, text); Level 6 and 13 bays removed.
  - New pages 38-45: section 21 Act One: Deep Storage (story, structure, abilities, energy fields, Rollers, Sparkers,
    The Watcher, Levels 1-5), section 22 New cutscenes (the stasis beam, the teleporter), section 23 Changes to Acts
    Two and Three (Level 6 redesigned, Level 7 The Spillway, knock-on changes, open questions), with the concept sheets.
Layout and type match the earlier pages (spec_v1_11.py / spec_v1_12.py; Arial metrics via Liberation Sans here).
Usage: python -I spec_v1_13.py <v1.12.pdf> <v1.13.pdf> <concept dir>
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


HEADER_OLD = "Act 1 and Challenge Mode"
for pno in range(2, doc.page_count + 1):
    reline(pno, HEADER_OLD, "Acts One to Three and Challenge Mode")
log[:] = [ln for ln in log if HEADER_OLD not in ln] + [f"running header updated on pages 2-{doc.page_count}"]


# ---------------- 1b. renumber every level (Matt): Deep Storage 1-5, warehouse 6-16, city 17-19 ----------------
# The spec's own numbers predate The Spillway (build v0.7.0's Level 2), so spec Level 1 -> 6 and spec Level n -> n + 6
# (the warehouse's 2-10 -> 8-16, the city's 11-13 -> 17-19); The Spillway is Level 7.
def renum(n):
    n = int(n)
    return 6 if n == 1 else n + 6


LEVEL_RE = re.compile(r"\b(Levels?)(\s+)(\d+)((?:(?:\s*(?:-|–|,|and|, and)\s*)\d+)*)")


def sub_levels(t):
    def rep(mo):
        tail = re.sub(r"\d+", lambda d: str(renum(d.group())), mo.group(4))
        return f"{mo.group(1)}{mo.group(2)}{renum(mo.group(3))}{tail}"
    return LEVEL_RE.sub(rep, t)


def rewrite_lines(page, items):
    """items: [(line dict, [new span texts])]. Redacts every changed line in one pass, then sets the new text with each
    span's own weight, size and colour, shrinking a line slightly if it would run past the right margin."""
    for l, _ in items:
        r = pymupdf.Rect(l["bbox"]); r.y0 += 1; r.y1 -= 1
        page.add_redact_annot(r, fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    for l, texts in items:
        spans = l["spans"]
        x0 = spans[0]["origin"][0]
        width = sum(FONTS["Bold" in s["font"]].text_length(t, fontsize=s["size"]) for s, t in zip(spans, texts))
        scale = min(1.0, (R_ - x0) / width) if width else 1.0
        x = x0
        for s, t in zip(spans, texts):
            bold = "Bold" in s["font"]
            size = s["size"] * scale
            if t:
                page.insert_text((x, s["origin"][1]), t, fontname="L_b" if bold else "L_r",
                                 fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=rgb(s["color"]))
            x += FONTS[bold].text_length(t, fontsize=size)


def special(pno, s, t):
    """Level numbers that stand alone in table cells, without the word Level."""
    x0, y0 = s["bbox"][0], s["bbox"][1]
    if pno == 13 and x0 < 75 and 155 < y0 < 430 and t.strip().isdigit():      # section 7 table, '#' column
        if 400 < y0 < 410: return "16"           # the old "10", wrapped as 1 / 0
        if 410 < y0 < 420: return ""
        return str(renum(t.strip()))
    if pno == 26 and x0 < 70 and 410 < y0 < 525 and re.fullmatch(r"[\d, ]+", t.strip()):   # testing table
        return re.sub(r"\d+", lambda d: str(renum(d.group())), t)
    if pno == 34 and re.match(r"1[123] The ", t):                              # Act Three table
        return re.sub(r"^\d+", lambda d: str(renum(d.group())), t)
    return t


renumbered = 0
for pno in range(2, 38):
    if pno in (4, 9):        # rewritten below
        continue
    page = doc[pno - 1]
    items = []
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            old = [norm(s["text"]) for s in l["spans"]]
            new = [special(pno, s, sub_levels(t)) for s, t in zip(l["spans"], old)]
            if new != old:
                items.append((l, new))
    if items:
        rewrite_lines(page, items)
        renumbered += len(items)
log.append(f"renumbered levels on {renumbered} lines")

EDITS = [
    (1, "Act 1 and Act Two: The Devastation (Levels 1-13), Challenge Mode, cutscenes, level editor",
        "Act One: Deep Storage, Act Two: The Abandoned Warehouse, Act Three: The Devastation, Challenge Mode"),
    (2, "Structure of Act 1", "Structure of the game"),
    (2, "7. Levels 6-16", "7. Act Two: Levels 6-16"),
    (2, 'Intro: "The crate" (plays from Start the game)', 'Former intro: "The crate" (retired; see section 22)'),
    (3, "19. Act Two: The Devastation", "19. Act Three: The Devastation"),
    (6, "faces physical enemies in the later Devastation street levels.", "faces enemies: Deep Storage's sentries, The Watcher, the city's robots."),
    (13, "7. Levels 6-16", "7. Act Two: Levels 6-16"),
    (13, "Jump (6)", "-"),
    (13, "Fallen-panel ramps, 3 pits, practice ramp", "Ramps, pits, a dock, crate steps"),
    (13, "Double Jump", "-"),
    (13, "(50)", ""),
    (18, "the tightest move in Act 1.", "the tightest move in Act Two."),
    (19, 'Intro: "The crate" (plays from Start the game)', 'Former intro: "The crate" (retired; see section 22)'),
    (24, '"Jump: offline" in Level 6 until bought', '"Jump: offline" in Level 1 until bought'),
    (24, "ten level buttons", "nineteen level buttons"),
    (26, "Completes with no falls (charges at the bay, jumps to the exit ledge).", "Passed with its old Jump bay; to re-run after the redesign (section 23)."),
    (26, "Every orb in all ten levels", "Every orb in the ten warehouse levels"),
    (26, "need a jump, so they are collected by backtracking after the jump is bought.", "need a jump, which Rivet now arrives with."),
    (27, "Act Two, Levels 20 on.", "Act Three, Levels 20 on."),
    (27, "Act Two in the editor.", "Act Three in the editor."),
    (27, "Level 13 economy.", "Level 13 bay."),
    (27, "Consider lowering the 50-orb cost or adding orbs if playtesters arrive short.", "Removed: Double Jump is bought in Level 3 now (section 23)."),
    (30, "Act Two's enemies are humanoid robots", "Act Three's enemies are humanoid robots"),
    (32, "19. Act Two: The Devastation", "19. Act Three: The Devastation"),
    (32, "Double Jump from Act 1 and", "Double Jump from earlier acts and"),
    (34, "comes first in Act Two.", "comes first in Act Three."),
    (34, "(written when it was Level 17)", "(written when it was Level 11)"),
    (35, "Testing Act Two", "Testing Act Three"),
    (35, "Act Two's checks run", "Act Three's checks run"),
    (36, "so Act Two levels give him four.", "so the city gives him four (section 21)."),
    (36, "Static Burst (Levels 17-19 and the Sandbox).", "Static Burst; it now unlocks in Level 4 (section 21)."),
]
for e in EDITS:
    reline(*e)

# cover version line (its own span on the dark cover)
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.12", s["text"]):
                new = "Version 1.13  |  24 October 2026  |  Build v0.7.0 plus the Act One design (not built yet)"
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], new, fontname="L_v", fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.13")

# reopen the edited pages so new pages can copy the updated running header
src = pymupdf.open("pdf", doc.tobytes())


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


# section 7: its intro, Level 6's paragraph, and the Level 13 bay note
p = rewrite_block(13, (55, 94, 560, 125))
para(p, 94, "Act Two's levels at a glance, except Level 7, The Spillway (added in build v0.7.0; section 23). Horizontal levels "
            "are measured by length; vertical levels by climb height (floor at y = 460 to the roof).", size=9.4)
p = rewrite_block(13, (55, 462, 560, 522))
para(p, 463, "Redesigned for Rivet arriving from Deep Storage with Jump, Double Jump and Slam (section 23): the Jump bay, its cubby "
             "and the \"Jump: offline\" HUD line are gone, and the level now needs jumps to finish: a pit too wide for a ramp alone, "
             "a loading dock to jump up onto, a wide unramped pit and crate steps to the exit ledge. The four left-wall orbs are "
             "reached straight away. Shown below as built before the redesign.", size=9.2)
p = rewrite_block(18, (55, 369, 560, 401))
bullets(p, 369, [("", "Level 13's Double Jump bay (50 orbs) is removed: Rivet buys Double Jump in Level 3, and the exit ledge, out of "
                      "single-jump reach, still needs it.")], size=9.6)

# ---------------- 3. page 4: overview, rewritten ----------------
p = clear_body(4)
y = title(p, 62, "1. Overview")
y = para(p, y, "Rivet is a 2.5D side-scrolling platformer for Windows, built in Unity (the first prototype ran in the browser). The player "
               "guides Rivet, a small ball-bearing droid, up out of a buried high-security vault, through the abandoned warehouse "
               "built over it and out into the ruined city beyond, by rolling, jumping, slamming, swinging and climbing, across "
               "three acts joined by still-image cutscenes. A separate Challenge Mode offers replayable time trials with a countdown, "
               "an on-screen timer, a ghost of the player's best run and a top-ten leaderboard.", size=9.4)
y = heading(p, y, "Story")
y = para(p, y, "Rivet is kept, inactive, in the deepest chamber of Deep Storage, a high-security underground facility run by an "
               "intelligent security AI called The Watcher. He hangs in a stasis beam in the centre of a large chamber until a "
               "tremor makes the beam's machinery fail; he drops to the floor and activates. The facility was built to keep outsiders "
               "out and Rivet in, and its failing security is faulty but still dangerous. Rivet fights his way through it, learning "
               "his first abilities, and destroys The Watcher; its destruction powers the teleporter to the surface, which sends him "
               "up into the abandoned warehouse above (section 21).", size=9.4)
y = heading(p, y, "Pillars")
y = bullets(p, y, [
    ("Momentum first.", "Rivet rolls; speed builds the longer a direction is held, and ramps convert that speed into height and distance."),
    ("Earned abilities.", "Rivet wakes without even a jump. Deep Storage's charging bays sell Jump, Double Jump and Slam; the warehouse "
                          "adds Magnetism; the city Static Burst and Glide. Each level that grants a power keeps its exit locked until it is bought."),
    ("Dark, failing spaces.", "A buried vault of stuttering strip lights and red emergency lamps; a warehouse lit only by broken skylights, "
                              "flickering lamps, Rivet's own eye and the glow of acid; a city of smoke and fire."),
    ("Readable, fair challenge.", "Every jump in every level was laid out against Rivet's measured reach and verified by automated playtest bots."),
], size=9.2)
y = heading(p, y, "Structure of the game")
y = table(p, y, [("Step", 59), ("Content", 180)], [
    ["Title screen", "Start the game (plays the intro), Challenge mode, pick any level, or open the editor (hidden; see section 13)."],
    ["Intro cutscene", "\"The stasis beam\": five still images. The vault, the tremor, the beam fails, Rivet on the floor, his eye wakes (section 22)."],
    ["Act One: Deep Storage", "Levels 1-5 (section 21). Corridors of faulty security: energy fields, Rollers and Sparkers. Jump, Double Jump "
                              "and Slam bays. The Watcher, the act boss, in Level 5. Designed; not built yet."],
    ["Teleporter cutscene", "\"The teleporter\": three still images. The Watcher wrecked, Rivet teleports, he materialises in the warehouse."],
    ["Act Two: The Abandoned Warehouse", "Levels 6-16 (build Levels 1-11; The Spillway is Level 7). Ramps, acid, lifts, chains; the Magnetism bay in Level 10."],
    ["Rooftop cutscene", "Three still images: the ruined city, a green beacon, Rivet's eye turns green."],
    ["Act Three: The Devastation", "Levels 17-19 (build Levels 12-14). Scampers, tremors, wrecks; Static Burst and Glide (section 19)."],
    ["Challenge mode", "Separate time trials outside the main game (section 9): the Acid Hall Time Trial and the Acid Run."],
], size=8.2)
y = para(p, y, "Platform and format: a Windows build from Unity, played with keyboard or a standard controller. Distances in this "
               "document are in game px from the browser prototype's 960 x 540 canvas: 100 game px = 1 Unity unit.", size=8.8, color=MUTED)
log.append(f"p4 rewritten, ends at y={y:.0f}")

# ---------------- 4. page 9: powers, rewritten ----------------
p = clear_body(9)
y = 62
y = table(p, y, [("Power", 59), ("Bay", 128), ("Cost", 178), ("Colour", 226), ("What it does", 282)], [
    ["Jump", "Level 1", "6 orbs", "Cyan", "Rivet wakes unable to jump. Unlocks jumping; the Level 1 exit sits on a ledge only reachable by jumping."],
    ["Double Jump", "Level 3", "15 orbs", "Gold", "Press jump again in mid-air for a second jump (gold burst). The Level 3 exit is on a ledge out of single-jump reach."],
    ["Slam", "Level 4", "20 orbs", "Ember", "Down in mid-air: Rivet dives straight down and slams the floor (section 21). Destroys Rollers, breaks "
                                           "The Watcher's tentacles; needed to leave Level 4 and to win Level 5. The build's Ground Slam."],
    ["Magnetism", "Level 10", "20 orbs", "Violet", "Press magnetize in mid-air to emit a field for 0.45 s (longer while held). A chain within "
                                                   "36 px latches Rivet on. Needed from Level 11."],
], size=8.6)
y = para(p, y, "The warehouse's old Jump bay (Level 6) and Double Jump bay (Level 13) are removed: Rivet arrives owning both, and "
               "Level 6 is redesigned around jumping (section 23). Static Burst and Glide come in Act Three (section 19).", size=9.2, color=MUTED)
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
    ("", "Orbs (glowing hexagonal power cells) add to a wallet shown at the top-left of the HUD. The wallet carries from level to level and is saved."),
    ("", "Paying at a bay drains the cost into its meter, one orb at a time; any surplus carries on."),
    ("", "Starting the game (or \"Play again\") resets the wallet to 0. Picking a level from the title screen tops the wallet up to that "
         "level's bay cost if needed, so no level can be started in an unwinnable state."),
    ("", "The cost is a number above the meter beside each bay: green when affordable, red when not, amber once used. Arriving short "
         "shows \"NOT ENOUGH ORBS\" and nothing is drained."),
    ("", "Level 1 keeps at least 8 orbs reachable without a jump, so players need 6 of those 8. Levels 3 and 4's bays are paid from "
         "their own orbs plus what is carried from earlier Deep Storage levels, with one or two to spare."),
    ("", "Every level holds at most 20 orbs, and every orb has been verified as collectable (section 15)."),
], size=9.4)
log.append(f"p9 rewritten, ends at y={y:.0f}")

# ---------------- 5. new pages: section 21 ----------------
p = new_page(38)
y = title(p, 62, "21. Act One: Deep Storage")
y = para(p, y, "Deep Storage is a high-security underground storage facility, maintained by an intelligent security AI named The Watcher. "
               "Rivet is kept in its deepest part, inactive, suspended in a stasis beam in the centre of a large chamber. A tremor (the "
               "same tremors that shake the city in Act Three) makes the machinery powering the beam fail; Rivet drops to the floor of "
               "the chamber and activates. Unlike the warehouse above, Deep Storage's levels are corridors laden with security "
               "measures designed to keep outsiders from entering and to keep Rivet from getting out. The failing power has made the "
               "security measures and the lighting faulty, but they are still a challenging obstacle. The act trains the player in "
               "Rivet's first abilities, so that by the time he reaches the surface and Act Two: The Abandoned Warehouse begins, he has "
               "Jump, Double Jump and Slam. The Watcher is the act boss, in the final level. Its destruction activates the teleporter "
               "to the surface.")
y = heading(p, y, "Structure of the act")
y = table(p, y, [("Level", 59), ("Teaches", 160), ("Threats", 300), ("Bay", 470)], [
    ["1 The Stasis Vault", "Rolling and ramps with no jump, then buying Jump", "None: tremor-tilted floor plates and cable trenches", "Jump (6)"],
    ["2 The Security Corridor", "Timing faulty energy fields; using the jump", "Energy fields; one Roller at the end", "-"],
    ["3 The Sentry Halls", "Rollers: cover, jumping the beam, luring them into fields", "Rollers, energy fields, pits", "Double Jump (15)"],
    ["4 The Drone Shaft", "Climbing with Double Jump; Sparkers; Slam", "Sparkers from wall docks, Rollers on gantries", "Slam (20)"],
    ["5 The Watcher's Well", "Everything at once", "The Watcher; a short approach corridor first", "-"],
], size=8.4)
y = heading(p, y, "Level numbering")
y = para(p, y, "Every level is renumbered so Deep Storage comes first (Matt). The build still uses the old numbers until Act One "
               "is built; renumbering it touches the level list, title screen grid, quick level keys, saved progress and tests.", size=9.2)
y = table(p, y, [("Act", 59), ("Levels", 210), ("Build v0.7.0", 330), ("Described in", 430)], [
    ["One: Deep Storage", "1-5", "Not built", "Section 21"],
    ["Two: The Abandoned Warehouse", "6-16 (The Spillway is 7)", "1-11", "Section 7; Level 7 in 23"],
    ["Three: The Devastation", "17-19", "12-14", "Section 19"],
], size=8.4)
y = heading(p, y, "Health and Rivet's eye")
y = para(p, y, "Health keeps its rule of one more green hexagon for each act reached (section 20): three in Deep Storage, four in the "
               "warehouse, five in the city. The build gives three in the warehouse and four in the city until Act One exists. Rivet's "
               "eye is blue as he wakes and turns red (aggression) while a sentry has seen him or The Watcher is fighting him, as it "
               "already does with Scampers. It turns green on the rooftop, as before.", size=9.2)
log.append(f"p38 ends at y={y:.0f}")

p = new_page(39)
y = heading(p, 62, "Abilities")
y = para(p, y, "All three are bought at charging bays exactly as before (section 5), and each bay's level keeps its exit locked until the "
               "power is owned. Jump and Double Jump keep their tuning (section 4).", size=9.2)
y = table(p, y, [("Ability", 59), ("Control", 140), ("Behaviour", 268)], [
    ["Jump", "Space / Up / W; A", "Rises about 126 px; hold for higher. Bought in Level 1."],
    ["Double Jump", "Jump again in mid-air", "0.85 x jump; about 217 px of total rise. Bought in Level 3."],
    ["Slam", "Down (S / down arrow / left stick or d-pad down) in mid-air",
     "Rivet stops rising and dives straight down at 1,150 px/s with an ember-orange streak, then hits the floor with a flash, a dust "
     "ring and a short screen shake. A shockwave runs 130 px either way along the ground. Anything under the dive or in the shockwave "
     "takes damage: a Roller or Sparker is destroyed, a Scamper destroyed, a Heavy Loader loses a red hexagon. A Slam onto The Watcher's "
     "glowing tentacle joint breaks that tentacle. Higher starts give the same damage; a Slam from a double jump is just easier to aim. "
     "Bought in Level 4. This is the build's Ground Slam, now unlocked in Act One instead of granted with Static Burst."],
], size=8.6)
y = heading(p, y, "Energy fields")
y = para(p, y, "The Sandbox's zappers (section 17), installed as security: a vertical arc of white-blue energy between a floor and a "
               "ceiling emitter. Deep Storage's are faulty, so they flicker on and off instead of standing on.", size=9.2)
y = table(p, y, [("Behaviour", 59), ("Detail", 170)], [
    ["Cycle", "Each field has its own on and off times (starting values: on 1.6 s, off 1.4 s) and an offset, so a run of them makes a rhythm to read."],
    ["Stutter", "About 0.35 s of weak flickers before it switches on, as the Sandbox's timed zappers do. The safe window is the dark gap after it switches off."],
    ["Fault", "Some fields drop out at odd moments, or flick on for a beat inside their off time. Seeded, so every run sees the same faults and it stays learnable."],
    ["Damage", "Touching a live field costs 1 hexagon, with knockback and 1.2 s of grace (the trap rule, section 20)."],
    ["Against sentries", "A Roller that drives into a live field is destroyed; a Sparker that dives through one bursts. Luring them in is a tactic."],
    ["Always-on", "A few fields don't flicker at all and simply block a route until their power is cut by another route; used sparingly."],
], size=8.6)
y = heading(p, y, "Lighting")
y = para(p, y, "Darker and colder than the warehouse. Every light has a source: cold white ceiling strip lights, many stuttering or dead; "
               "steady red-orange emergency lamps (the only warm light); the white-blue of energy fields; the magenta of every Watcher "
               "lens; bays, orbs and Rivet's eye. Architecture is machined and clean but dusty and cracked by the tremor: hexagonal vault "
               "panels, ribbed bulkheads, blast doors, cable trenches.", size=9.2)
log.append(f"p39 ends at y={y:.0f}")

p = new_page(40)
y = heading(p, 62, "Sentries: Rollers and Sparkers")
y = para(p, y, "The Watcher's security robots: built facility hardware, ceramic white over graphite, dusty and scorched rather than rusted, "
               "each stencilled with the facility's eye-in-a-hexagon. Every one sees through the Watcher's magenta lens, so the player "
               "learns one colour for \"it has seen you\". They are minor enemies: no health bar, one hit destroys them (section 20).", size=9.2)
y = table(p, y, [("Roller", 59), ("Detail (starting values)", 150)], [
    ["Look", "A wheeled turret 0.55 u (55 px) tall and 0.75 u long: a squat dome with a magenta lens and twin emitters on two fat wheels. Low enough to jump."],
    ["Patrol and pursue", "Rolls its strip at 60 px/s. Senses Rivet within 420 px ahead or 180 px behind (120 px up or down), turns (0.4 s), then "
                          "pursues at 150 px/s, slower than Rivet's 380, keeping 160-420 px away to shoot. It stops at pit edges and steps over 20 px."],
    ["Energy beam", "Charges 0.8 s (lens flares, a dashed magenta sight line, a rising whine), then fires a beam straight ahead for 0.4 s, up to "
                    "480 px, about 30 px above the floor. It stops at walls, blast barriers and crates. 1 hexagon, knockback and grace. 1.8 s cooldown."],
    ["Beating it", "Jump the beam, outrun it, or put a barrier between. Destroyed by a Slam onto it or its shockwave, by a Sparker's burst, "
                   "or by driving into a live field. Before Slam, landing on its dome only bounces Rivet off; its body shoves him aside."],
], size=8.2)
y = table(p, y, [("Sparker", 59), ("Detail (starting values)", 150)], [
    ["Look", "A fist-sized drone 0.30 u (30 px) across: one magenta lens, two ion pods and a capacitor belly that glows white-blue as it arms."],
    ["Hover", "Patrols 180-220 px above the floor at 70 px/s, bobbing. In Level 4 and the boss fight, wall docks release one every 6 s while Rivet is near (two alive per dock at most)."],
    ["Lock on and dive", "Senses Rivet within 360 px across and anywhere below; locks on for 1.0 s (rising beeps, a magenta ring on the floor where he is), "
                         "then divebombs in a straight line at 600 px/s to that spot. No homing: rolling out of the ring dodges it."],
    ["EMP burst", "Bursts on touching the floor, a wall, Rivet or a Roller: a white-blue sphere 75 px in radius. Rivet inside takes 1 hexagon, "
                  "knockback and grace. A Roller inside is destroyed. The Sparker is gone either way."],
    ["Beating it", "Dodge the ring. A Slam shockwave pops a low one; jumping into one sets it off on Rivet."],
], size=8.2)
y = sheet(p, y, "DeepStorage_Sentries_Concept_v0.1", "Sentry concept v0.1 for review: the Roller and the Sparker", width=355)
log.append(f"p40 ends at y={y:.0f}")

p = new_page(41)
y = heading(p, 62, "The Watcher")
y = para(p, y, "The facility's security AI, given a body: a gigantic squid-like robot hanging from cable bundles in the deepest shaft, "
               "between Rivet and the teleporter to the surface. A tall armoured mantle with fins, a skull around one giant eye with a "
               "mechanical iris, a cluster of smaller lenses beside it (it also sees through every sentry), and six segmented metallic "
               "tentacles on a live cable, ending in electrode tips. It is about 7 u tall below its cables; the eye is 1.45 u across. It "
               "is a boss: six red hexagons above it, one per tentacle.", size=9.2)
y = table(p, y, [("Attack", 59), ("Detail (starting values)", 150)], [
    ["Eye Blast", "The iris closes to a pinpoint over 1.2 s, then a magenta ray strikes the floor at one side of the arena and sweeps across it "
                  "at 450 px/s. Its damaging foot is the bottom 110 px, so a well-timed jump clears it and a double jump is safe; blast shields "
                  "block it. 1 hexagon, knockback and grace."],
    ["Tentacle Lash", "A tentacle rears back and crackles white-blue for 0.7 s, then whips down across the floor, electrified, and stays pinned "
                      "there, sparking, for 1.5 s (2 s in the first phase). Anywhere along it is 1 hexagon, knockback and grace."],
    ["The opening", "A pinned tentacle shows a glowing joint. Rivet jumps up and Slams it: the tentacle snaps, its end drops dead, the stump "
                    "pulls back and a red hexagon goes. A Slam elsewhere on it does nothing. Nothing else hurts The Watcher."],
], size=8.4)
y = table(p, y, [("Phase", 59), ("What changes", 130)], [
    ["6-5 left", "One lash at a time with slow tells; an Eye Blast after every second lash."],
    ["4-3 left", "Lashes come in pairs; the blast sweeps there and back. Sparkers drop from its mantle vents."],
    ["2-1 left", "Energy fields flicker on across parts of the floor; tells get faster."],
    ["Destroyed", "The last tentacle snaps: the eye overloads and shatters, The Watcher tears loose from its cables and crashes into the "
                  "well, a smoking wreck for good. Its destruction activates the teleporter to the surface on the far side."],
], size=8.4)
y = para(p, y, "Rivet arrives with three green hexagons and a checkpoint at the arena door. The arena is about 1,600 px wide with two blast "
               "shields; the teleporter pad sits dark between its pylons until the fight is won.", size=9.0, color=MUTED)
y = sheet(p, y, "TheWatcher_Concept_v0.2", "The Watcher concept v0.2 for review: the eye, the tentacles, both attacks and the fight", width=410)
log.append(f"p41 ends at y={y:.0f}")

p = new_page(42)
y = heading(p, 62, "Levels 1-5")
y = para(p, y, "Starting layouts, to be measured against Rivet's reach and checked by playtest bots like every other level. Every level "
               "holds at most 20 orbs, one or two more than its bay needs.", size=9.2)
y = table(p, y, [("Level", 59), ("Layout", 160)], [
    ["1 The Stasis Vault", "Rivet wakes on the chamber floor beside the dead stasis cradle with no jump. Tremor-tilted floor plates are ramps "
                           "that launch him over cable trenches, as the Loading Floor used to; signs teach rolling and building speed. The Jump "
                           "bay sits under the exit ledge. No enemies; flickering strip lights and red emergency lamps set the act's look."],
    ["2 The Security Corridor", "Low corridors laced with energy fields: first one at a time under a WAIT FOR THE FLICKER sign, then on steps "
                                "and in runs with offset rhythms, and one that faults. A single Roller waits at the end behind cover, so its "
                                "beam and pursuit are met once before Level 3."],
    ["3 The Sentry Halls", "Wide halls with Rollers on patrol, blast barriers to hide behind, pits, and live fields to lure them into. The "
                           "Double Jump bay opens the high exit ledge."],
    ["4 The Drone Shaft", "A vertical maintenance shaft: double-jump up zig-zag gantries while Sparkers drop from wall docks. The Slam bay is "
                          "halfway up; above it a Roller patrols a gantry, and a sign shows jump, then Down, to crush it. Slam is needed to "
                          "break the hatch to the exit."],
    ["5 The Watcher's Well", "A short corridor with a checkpoint at the arena door, then The Watcher's shaft (above). Its destruction powers "
                             "the teleporter; touching the pad plays \"The teleporter\" and Level 6 begins."],
], size=8.4)
y = sheet(p, y, "DeepStorage_Levels_Concept_v0.2", "Deep Storage level concepts v0.2 for review: one slice of each level and the act's look")
log.append(f"p42 ends at y={y:.0f}")

p = new_page(43)
y = title(p, 62, "22. New Cutscenes")
y = para(p, y, "Both follow the existing rules (section 8): still images in letterbox with no captions, progress dots, an amber advance "
               "button and Skip, and a sound for each image. \"The stasis beam\" replaces \"The crate\" as the intro from Start the game; "
               "\"The crate\" is retired, since Rivet no longer wakes in the warehouse. Its frames stay in section 8 as reference. The "
               "Rooftop scene after Level 16 is unchanged.", size=9.2)
y = table(p, y, [("Intro: \"The stasis beam\"", 59), ("Image and sound", 190)], [
    ["1", "The deepest vault: Rivet hangs dormant in a pale stasis beam between two emitter rings; magenta lenses watch from the dark. Low hum, slow lens chirps."],
    ["2", "A tremor: dust falls, the beam's conduits spark, the lenses stutter and the beam dims. Rumble, crackle."],
    ["3", "The beam gutters out and Rivet drops. The beam's whine cuts out; a heavy clang."],
    ["4", "Rivet lies on the cracked chamber floor in settling dust. Grit trickling."],
    ["5", "Close-up: Rivet's eye flickers and glows blue. Power-up hum. The last button begins Level 1."],
], size=8.4)
y = table(p, y, [("\"The teleporter\"", 59), ("Image and sound", 190)], [
    ["1", "The Watcher lies wrecked, torn from its cables, its eye shattered, smoke rising. Across the well the teleporter's pylons and pad flicker on, green. Creaks, a rising hum."],
    ["2", "Rivet rolls onto the pad; arcs leap from both pylons into him, he stretches into a streak of green light and is gone up the column. The exit zap, louder."],
    ["3", "In a dusty corner of the warehouse a long-dead pad flares green and Rivet materialises in sparks under the skylights. Warehouse wind. The last button begins Level 6."],
], size=8.4)
y = sheet(p, y, "DeepStorage_Cutscenes_Storyboard_v0.2", "Storyboard v0.2 for review; final frames are rendered from the game like the existing cutscenes", width=450)
log.append(f"p43 ends at y={y:.0f}")

p = new_page(44)
y = title(p, 62, "23. Changes to Acts Two and Three")
y = heading(p, y, "Level 6: The Loading Floor, redesigned")
y = para(p, y, "Matt: the Jump bay is removed and the level reconfigured so jumps are needed to complete it. It keeps its length "
               "(about 5,900 px), its fallen-panel ramps and its role as the warehouse's opening, now as Rivet's first test of the jump "
               "outside Deep Storage. Starting layout, to be measured and bot-checked:", size=9.2)
y = table(p, y, [("Stretch", 59), ("Layout", 150), ("Why it needs a jump", 380)], [
    ["Start (0-900)", "Flat run under the first skylight; the four left-wall bonus orbs, now reached straight away.", "The bonus orbs sit 90-180 px up."],
    ["Ramp pits (900-2700)", "Three pits after fallen-panel ramps, widened to 200-240 px, under a RAMP, THEN JUMP sign.", "A ramp alone clears 120-150 px; he must jump off the ramp's lip."],
    ["Loading dock (2700-3700)", "A dock 110 px high with crates on it, then a stack of pallets 190 px high.", "Too high to roll up; the stack needs a double jump."],
    ["Open pit (3700-4700)", "A 300 px pit with no ramp, after a long run-up and a checkpoint.", "Only a running jump (about 276-365 px) clears it."],
    ["Exit (4700-5900)", "The old bay cubby is filled in; crate steps of 100-120 px climb to the exit ledge.", "Each step is a single jump."],
], size=8.4)
y = para(p, y, "Four checkpoints and at most 20 orbs as before. The \"Jump: offline\" HUD line, the CHARGING BAY sign and the jump "
               "lesson signs go. A bot run must show the level can't be finished without jumping.", size=9.0, color=MUTED)
y = heading(p, y, "Level 7: The Spillway (build v0.7.0)")
y = para(p, y, "Added after Level 6 in build v0.7.0 (its Level 2) and not yet in section 7. Four ramps launch Rivet over wide acid pits "
               "(520-800 px). A ramp alone falls short, and so does a jump at the top of the ramp: he lands on a post standing in the "
               "acid and jumps from it to the far side; the last pit has two posts. The floors between pits take the whole level in one "
               "unbroken roll (a bot holding right never drops below 300 px/s and finishes in about 11.5 s). 14 orbs, four checkpoints.", size=9.2)
y = heading(p, y, "Other knock-on changes")
y = bullets(p, y, [
    ("Level 13 bay.", "The Double Jump bay (50 orbs) is removed (Matt); its exit ledge still needs the double jump Rivet now owns."),
    ("Orb economy.", "With no Jump or Double Jump to buy, warehouse orbs only pay for Magnetism in Level 10 until Act Three's Glide; "
                     "orb counts can be trimmed or the surplus given a use."),
    ("Ground Slam.", "Owned from Level 4, so it is in the warehouse and the city too."),
    ("Health.", "One more hexagon per act: three in Act One, four in Act Two, five in Act Three."),
    ("Title screen and saves.", "Nineteen level buttons; Start the game plays \"The stasis beam\" and begins Level 1."),
], size=9.0)
log.append(f"p44 ends at y={y:.0f}")

p = new_page(45)
y = heading(p, 62, "Open questions")
y = bullets(p, y, [
    ("Warehouse orbs.", "What, if anything, should the surplus buy now that Levels 6 and 13 sell nothing? (Static Burst would also settle "
                        "its own open unlock question, section 16.)"),
    ("Backstory.", "Why Rivet was stored, and by whom, is left open; the story stays with what Matt described."),
    ("Numbers.", "Every timing, speed and distance in sections 21 and 23 is a starting value to tune with bots and playtests."),
    ("Catching up the spec.", "Section 7 still describes the warehouse levels as built before The Spillway; builds v0.6.1-v0.7.0 (city "
                              "art pass, Scamper eyes and drop-ins, thrown wrecks) are not written in yet."),
    ("Concept sign-off.", "The Roller, Sparker and Watcher concepts go to Matt before any modelling or rigging, as with the Corrupted Robots."),
], size=9.2)
log.append(f"p45 ends at y={y:.0f}")

# ---------------- 6. contents and bookmarks ----------------
toc = doc[2]
for k, (name, pg) in enumerate((("21. Act One: Deep Storage", "38"), ("22. New Cutscenes", "43"), ("23. Changes to Acts Two and Three", "44"))):
    yy = 284.4 + 20.9 * (5 + k)
    text(toc, 66, yy + 10.7, name, 10.0, INK, bold=True)
    text(toc, 541, yy + 10.7, pg, 10.0, INK, bold=True)
    toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, yy, 552, yy + 13), "page": int(pg) - 1, "to": pymupdf.Point(0, 0)})
t = doc.get_toc()
ren = {"Structure of Act 1": "Structure of the game", 'Intro: "The crate" (plays from Start the game)': 'Former intro: "The crate" (retired)',
       "19. Act Two: The Devastation": "19. Act Three: The Devastation", "Testing Act Two": "Testing Act Three"}
t = [[lv, sub_levels(ren.get(nm, nm)), pg] for lv, nm, pg in t]
t = [[lv, "7. Act Two: Levels 6-16" if nm == "7. Levels 6-16" else nm, pg] for lv, nm, pg in t]
for i, row in enumerate(t):
    if row[1] == "Pillars":
        t.insert(i, [2, "Story", 4]); break
t += [[1, "21. Act One: Deep Storage", 38], [2, "Structure of the act", 38], [2, "Level numbering", 38], [2, "Health and Rivet's eye", 38],
      [2, "Abilities", 39], [2, "Energy fields", 39], [2, "Lighting", 39], [2, "Sentries: Rollers and Sparkers", 40], [2, "The Watcher", 41],
      [2, "Levels 1-5", 42], [1, "22. New Cutscenes", 43], [1, "23. Changes to Acts Two and Three", 44],
      [2, "Level 6: The Loading Floor, redesigned", 44], [2, "Level 7: The Spillway", 44], [2, "Other knock-on changes", 44], [2, "Open questions", 45]]
doc.set_toc(t)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.13"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
