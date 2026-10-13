"""Design spec v1.8 -> v1.10 (build v0.3.1; v1.9 plus: the sandbox is the "S" tile in the title's level grid): new section 17, "Sandbox and Test Powers" (two new pages at the end):
the sandbox level, Wall Jump, Glide, Shield and Static Burst, the zappers, turrets and bots they act on, and the eight
test sections. Contents, bookmarks and cover updated.
Usage: python -I spec_v1_9.py <v1.8.pdf> <v1.9.pdf> <sandbox captures dir>
  (captures from Tools/Docs/capture_sandbox.ps1: S3_magnetism, S5_wall_b, S6_glide, S7_shield, S7_turrets, S8_burst)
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
    # unique font names: the copied running header carries its own F_r
    page.insert_text((x, y), s, fontname="SB_b" if bold else "SB_r", fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=color)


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


def heading(page, y, s, size=13.5, color=ORANGE):
    text(page, L, y + size, s, size, color, bold=True)
    return y + size + 10


def table(page, y, cols, rows, size=8.6):
    """cols: [(header, x0)]; rows: lists of cell strings. Wraps cells; alternate rows shaded like the spec's tables."""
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
    pix = pymupdf.Pixmap(pix, 960, 540, None)
    page.insert_image(rect, stream=pix.tobytes("jpeg", jpg_quality=88))


# ---------------- page 28 ----------------
p = new_page(28)
y = 62
text(p, L, y + 20.3, "17. Sandbox and Test Powers", 19, INK, bold=True); y += 34
y = para(p, y, "The sandbox is a long test level for movement and new powers, opened from the title screen's level grid (the S tile after Level 10). "
               "It is split into eight sections, one per power, each with easy elements first and harder ones after, a "
               "checkpoint at its start and a sign naming the power and its controls. Rivet starts with every power. The "
               "sandbox never touches the story wallet or progress, and its four new powers are not granted anywhere in Act 1.")
y = heading(p, y, "Test powers")
y = table(p, y, [("Power", 59), ("Control", 140), ("Behaviour", 262)], [
    ["Wall Jump", "Jump (Space / A) while touching a wall in mid-air",
     "Pushes off up and away from the wall (rise 686 px/s, sideways 380 px/s), towards the opposite wall of a shaft. "
     "0.14 s grace after touching the wall; steering returns 0.16 s after the push. Pressing into a wall slides down it at "
     "most 240 px/s. Each wall jump refreshes the double jump."],
    ["Glide", "After a jump, hold G / right trigger",
     "Falls at most 70 px/s. 3 s of glide per jump, used only while descending; letting go and holding again resumes "
     "while any is left. Refills on landing. Restored from the rolled-back rooftop prototype."],
    ["Shield", "Hold C / left trigger",
     "A forcefield around Rivet for as long as the trigger is held, up to 2 s, then a 1 s cooldown; it needs a fresh "
     "press to come back. Blocks zappers and turret bolts; bots bounce Rivet off instead of destroying him. No help in "
     "acid or a fall."],
    ["Static Burst", "F / Y",
     "A ring of static out to 3 ft (91 px) from Rivet's shell. Disables every bot in reach for 5 s and clears bolts in "
     "reach. 1.5 s cooldown."],
])
y = heading(p, y, "Threats")
y = table(p, y, [("Threat", 59), ("Behaviour", 140)], [
    ["Zapper", "A vertical electric arc between two emitters. Some cycle on and off (and stutter just before switching on); "
               "some are always on. Deadly unless shielded."],
    ["Turret", "Wall-mounted; fires a glowing bolt along its facing at a fixed interval. A bolt kills unless shielded and "
               "is absorbed by the shield."],
    ["Bot", "A domed crawler on treads, or a hovering drone, patrolling back and forth with a red eye. Touching an active "
            "bot is deadly unless shielded; a Static Burst shuts it down (eye dark, slumped, sparking) for 5 s."],
])
log.append(f"p28 ends at y={y:.0f}")

# ---------------- page 29 ----------------
p2 = new_page(29)
y = 62
y = heading(p2, y, "The eight sections")
y = table(p2, y, [("Section", 59), ("Easy", 160), ("Hard", 356)], [
    ["1  Roll (x 0-2300)", "Two small ramps", "A ramp-launched 140 px pit; a hill"],
    ["2  Jump (2300-4700)", "Crate steps, a 120 px pit, a 110 px block", "A 240 px gap off the block; catwalk stairs"],
    ["3  Magnetism (4700-6650)", "Two long chains 340 px apart over acid, then a rest pillar",
     "Three shorter chains, wider apart"],
    ["4  Double Jump (6650-8900)", "A 200 px step", "A 400 px gap; a ledge 160 px higher across a void"],
    ["5  Wall Jump (8900-11000)", "Shaft A: 150 px wide, 400 tall", "Shaft B: 110 px wide, 700 tall"],
    ["6  Glide (11000-13600)", "A 450 px glide over acid", "A 900 px glide over acid"],
    ["7  Shield (13600-15800)", "Two timed zappers under a ceiling",
     "Two always-on zappers, a fast one, then two turrets firing down the corridor"],
    ["8  Static Burst (15800-18450)", "One slow crawler, then a pair",
     "A crawler on a catwalk, a drone over the floor, a pack of three; then the exit"],
])
y = para(p2, y, "Each hard element was checked with a scripted test run of the real movement code: the narrow shaft can't be "
                "climbed without Wall Jump, the 900 px gap is fatal without Glide, the always-on zappers and bolts kill "
                "without the Shield, and a bot in reach of the Static Burst lets Rivet roll past.", size=9.0)
shots = [("S5_wall_b", "Wall Jump: the narrow shaft"), ("S6_glide", "Glide: the ring shows the glide left"),
         ("S7_turrets", "Shield: the bubble, zappers and the turret step"), ("S8_burst", "Static Burst: the ring at 3 ft")]
w = (R_ - L - 12) / 2; h = w * 9 / 16
for k, (name, cap) in enumerate(shots):
    x0 = L + (k % 2) * (w + 12); y0 = y + 4 + (k // 2) * (h + 26)
    picture(p2, os.path.join(caps, name + ".png"), pymupdf.Rect(x0, y0, x0 + w, y0 + h))
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(p2, x0 + (w - tw) / 2, y0 + h + 12, cap, 8.3, MUTED)
log.append(f"p29 pictures end at y={y + 4 + 2 * (h + 26):.0f}")

# ---------------- contents (page 3) ----------------
toc = doc[2]
y = 284.4 + 20.9
text(toc, 66, y + 10.7, "17. Sandbox and Test Powers", 10.0, INK, bold=True)
text(toc, 541, y + 10.7, "28", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y, 552, y + 13), "page": 27, "to": pymupdf.Point(0, 0)})
items = doc.get_toc()
items += [[1, "17. Sandbox and Test Powers", 28], [2, "Test powers", 28], [2, "Threats", 28], [2, "The eight sections", 29]]
doc.set_toc(items)

# ---------------- cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.8", s["text"]):
                c = s["color"]
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.10  |  13 October 2026  |  Matches build v0.3.1", fontname="F_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=(((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255))
                log.append("cover: v1.10")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.10"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
