"""Design spec v1.11 -> v1.12 (build v0.6.0). Adds section 20, Health (pp36-37), after the Act Two pages:
  Rivet's green hexagons, damage by source, the boss's red hexagons, minor enemies dying to one hit, the Ground Slam,
  checkpoints and the game-over menu, and the open questions. Contents, bookmarks, cover line and metadata updated.
  Layout and type match the earlier pages (spec_v1_11.py).
Usage: python -I spec_v1_12.py <v1.11.pdf> <v1.12.pdf> <stills dir>
  stills: health_hud_v0.6.0 and game_over_v0.6.0 (Docs/Reviews/Health).
"""
import os, re, sys, pymupdf

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
src_path, dst, caps = sys.argv[1:4]
doc = pymupdf.open(src_path)
src = pymupdf.open(src_path)
ARIAL, ARIAL_B = r"C:\Windows\Fonts\arial.ttf", r"C:\Windows\Fonts\arialbd.ttf"
INK, MUTED, ORANGE = (0x1f / 255, 0x23 / 255, 0x28 / 255), (0x5b / 255, 0x61 / 255, 0x68 / 255), (0xc9 / 255, 0x82 / 255, 0x1f / 255)
HEAD_BG, ROW_ALT, RULE = (0.1216, 0.1373, 0.1569), (0.9569, 0.9451, 0.9176), (0.8471, 0.8235, 0.7765)
L, R_ = 60, 552
FONTS = {False: pymupdf.Font(fontfile=ARIAL), True: pymupdf.Font(fontfile=ARIAL_B)}
log = []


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
        text(page, L, y + size, "\u2022", size, INK)
        for k, ln in enumerate(lines):
            if k == 0 and ln.startswith(lead):
                text(page, L + 12, y + size, lead, size, INK, bold=True)
                rest = ln[len(lead):]
                text(page, L + 12 + FONTS[True].text_length(lead, fontsize=size), y + size, rest, size, INK)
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


def picture(page, path, rect):
    pix = pymupdf.Pixmap(path)
    if pix.alpha: pix = pymupdf.Pixmap(pix, 0)
    w = 960; h = round(w * pix.height / pix.width)
    page.insert_image(rect, stream=pymupdf.Pixmap(pix, w, h, None).tobytes("jpeg", jpg_quality=88))


def shot(page, y, path, cap, width=R_ - L):
    h = width * 9 / 16; x0 = L + (R_ - L - width) / 2
    picture(page, path, pymupdf.Rect(x0, y + 4, x0 + width, y + 4 + h))
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(page, L + (R_ - L - tw) / 2, y + 4 + h + 12, cap, 8.3, MUTED)
    return y + h + 26


C = lambda name: os.path.join(caps, name + ".png")

# ---------------- page 36: health ----------------
p = new_page(36)
y = title(p, 62, "20. Health")
y = para(p, y, "Rivet's health is a row of green hexagons in the top-left corner of the HUD while a level is being played, above "
               "the level name and the orb wallet. He starts the game with three and gains more as the game goes on: one more "
               "for each act he reaches, so Act Two levels give him four. Every level starts with them full. A hexagon drains "
               "from the top down, so part of one shows as part full. A hexagon that's lost flashes red and the row shakes; the "
               "last one pulses, and the row throbs while Scampers drain it. Challenge Mode is timed, not survived, so it has no "
               "health: every hazard just returns Rivet to the checkpoint, as before.")
y = heading(p, y, "Damage")
y = table(p, y, [("Source", 59), ("Damage", 180), ("What happens", 262)], [
    ["Bottomless or acid pit", "1 hexagon", "Back to the last checkpoint, as before (the fall counts in the level's falls)."],
    ["Traps: zappers, turret bolts, falling debris, patrol bots", "1 hexagon",
     "Knocked back away from the hit, and 1.2 s of grace (Rivet blinks, his eye red) in which nothing else can hurt him."],
    ["Heavy Loader smash", "1 hexagon", "Knocked back and the same grace. Shield still blocks it."],
    ["Flinger rubble", "1/2 hexagon", "Flingers are planned, not built; the value is ready for them (RivetSim.FLINGER_DAMAGE)."],
    ["Scampers on the pile", "5% of a hexagon a second each",
     "A steady drain while they ride him, adding up per Scamper (three drain 15% a second). Not a hit, so no knockback or grace."],
])
y = heading(p, y, "Enemies")
y = para(p, y, "Minor enemies (Scampers, and Flingers when they're built) have no health bar: one hit from a Static Burst or a "
               "Ground Slam destroys them. A Scamper pile flung off by a burst flails through the air and breaks up where it "
               "lands; landing on one from above still just knocks it flat. Bosses have a health bar of red hexagons above them. "
               "The Heavy Loader has three: each Static Burst or Ground Slam hit takes one and disables it for 5 s as before, and "
               "the last one destroys it, leaving a slumped, sparking wreck Rivet can roll past. Destroyed robots stay destroyed "
               "after a fall into a pit, and come back when the level resumes from a checkpoint after a game over.")
y = heading(p, y, "Ground Slam")
y = para(p, y, "Down (S / down arrow / d-pad down) in mid-air drives Rivet straight down at 1150 px/s. When he lands, a shockwave "
               "runs 130 px either way along the ground: it destroys every Scamper it reaches and takes a red hexagon off a "
               "Heavy Loader. Slamming down onto a Scamper destroys it and carries on. Rivet has it wherever he has his Static "
               "Burst (Levels 11-13 and the Sandbox). This is the minimum version built with the health system; its look, "
               "unlock and tuning are open.")
log.append(f"p36 ends at y={y:.0f}")

# ---------------- page 37: game over ----------------
p = new_page(37)
y = heading(p, 62, "Checkpoints and game over")
y = para(p, y, "Each checkpoint remembers how many hexagons Rivet had when he reached it (the level's start counts as full). When "
               "the last hexagon goes, play stops, the screen dims over 0.9 s and the POWER LOST menu comes up with three "
               "choices: Resume from checkpoint (back at the last checkpoint with the hexagons he had there, and the level's "
               "enemies, bosses' hexagons and destroyed robots put back), Restart level (from the start, with the orbs he had "
               "when the level began), or Main menu. R still restarts from the checkpoint at any time without costing health.")
y = shot(p, y, C("health_hud_v0.6.0"), "The HUD: Rivet's hexagons top left (1.6 of 3) and a Heavy Loader's red hexagons (2 of 3)", width=350)
y = shot(p, y, C("game_over_v0.6.0"), "Game over: the screen dims and the menu offers the checkpoint, a restart or the main menu", width=350)
y = heading(p, y, "Open questions")
y = bullets(p, y, [
    ("Gaining hexagons.", "One more per act is a placeholder; pickups or Upgrade Chamber purchases would also fit \"more over time\"."),
    ("Healing.", "Nothing restores health inside a level; checkpoints only remember it."),
    ("Ground Slam.", "It needs its own effect, a sign in Level 11 and a decision on whether it's an unlock."),
], size=9.2)
log.append(f"p37 ends at y={y:.0f}")

# ---------------- contents (page 3) ----------------
toc = doc[2]
y = 284.4 + 20.9 * 4
text(toc, 66, y + 10.7, "20. Health", 10.0, INK, bold=True)
text(toc, 541, y + 10.7, "36", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y, 552, y + 13), "page": 35, "to": pymupdf.Point(0, 0)})
doc.set_toc(doc.get_toc() + [[1, "20. Health", 36], [2, "Damage", 36], [2, "Enemies", 36], [2, "Ground Slam", 36],
                             [2, "Checkpoints and game over", 37]])

# ---------------- cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            c = s["color"]; col = (((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255)
            if re.match(r"Version\W+1\.11", s["text"]):
                new = "Version 1.12  |  17 October 2026  |  Matches build v0.6.0"
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], new, fontname="H_v", fontfile=ARIAL, fontsize=s["size"], color=col)
                log.append(f"cover: {new[:30]}")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.12"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
