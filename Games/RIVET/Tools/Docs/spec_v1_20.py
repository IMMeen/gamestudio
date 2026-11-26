"""Design spec v1.19 -> v1.20: The Watcher's blast doors (Matt, 2026-10-31; build v0.9.2).
  - Cover: version 1.20, matches build v0.9.2.
  - p41 (section 21): the arena's shields are now blast doors; the Eye Blast fix; the late field moved to 1780.
  - New page 50, section 27: how the two doors move through the fight, with the numbers.
Layout and type as spec_v1_18.py (whose helpers this copies).
Usage: python -I spec_v1_20.py <v1.19.pdf> <v1.20.pdf>
"""
import os, re, sys, pymupdf

src_path, dst = sys.argv[1:3]
doc = pymupdf.open(src_path)
src = pymupdf.open(src_path)
FD = "C:/Windows/Fonts/"
ARIAL, ARIAL_B = FD + "arial.ttf", FD + "arialbd.ttf"
INK, MUTED, ORANGE = (0x1f / 255, 0x23 / 255, 0x28 / 255), (0x5b / 255, 0x61 / 255, 0x68 / 255), (0xc9 / 255, 0x82 / 255, 0x1f / 255)
HEAD_BG, ROW_ALT, RULE = (0.1216, 0.1373, 0.1569), (0.9569, 0.9451, 0.9176), (0.8471, 0.8235, 0.7765)
L, R_ = 60, 552
LIMIT = 742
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



def check(n, y):
    log.append(f"p{n} ends at y={y:.0f}" + ("  ** OVERFLOW **" if y > LIMIT else ""))


def still(page, y, path, cap, width):
    pix = pymupdf.Pixmap(path)
    h = width * pix.height / pix.width; x0 = L + (R_ - L - width) / 2
    picture(page, path, pymupdf.Rect(x0, y + 4, x0 + width, y + 4 + h))
    tw = FONTS[False].text_length(cap, fontsize=8.3)
    text(page, L + (R_ - L - tw) / 2, y + 4 + h + 12, cap, 8.3, MUTED)
    return y + h + 26


def blt(items):
    """Plain sentences as bullets: the part up to the first colon is the bold lead."""
    out = []
    for t in items:
        i = t.find(":")
        out.append((t[:i + 1], t[i + 1:].strip()) if 0 < i < 70 else ("", t))
    return out






# ---------------- 1. cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.19", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.20  |  31 October 2026  |  Matches build v0.9.2", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.20")

# ---------------- 2. section 21 ----------------
reline(41, "The arena is 1,620 px of floor with two blast shields, after an approach corridor with a checkpoint at the door. Rivet arrives",
       "The arena is 1,620 px of floor with two blast doors (section 27), after an approach corridor with a checkpoint at the door. Rivet arrives")
reline(41, "The two late fields flicker on and the tells get faster still.",
       "The two late fields (x 1520, 1780) flicker on and the tells get faster still.")

# ---------------- 3. section 27 ----------------
p = new_page(50)
y = title(p, 62, "27. The Watcher's Blast Doors")
y = para(p, y, "Build v0.9.2 (Matt, 2026-10-31): the arena's two blast shields are blast doors that slide up and down out of slots in "
               "the floor, so the fight moves across the arena as The Watcher loses tentacles. A door is a shield at every height: the "
               "Eye Blast stops on it and a lash aimed past it comes down against its near face. Built at full height and slid; the "
               "floor in front hides the part below it.", size=8.8)
y = heading(p, y, "Through the fight")
y = table(p, y, [("Tentacles broken", L), ("Left door (x 1240)", 170), ("Right door (x 2220)", 360)], [
    ["None", "A shield's height (120 px).", "Shut floor to ceiling (the top of the well, y -300): the right side is closed off."],
    ["1 and 2", "A shield's height.", "Cycles: straight down into its slot when the first tentacle breaks, held down 1.6 s (its lamp "
     "flashes amber for the last 0.5 s), up to the ceiling in about 0.5 s, held up 2.0 s, down in about 0.4 s, and again."],
    ["3 to 6", "Slams up to the ceiling in about 0.35 s once Rivet is clear of it on the right, and stays up.",
     "Settles at a shield's height and stays: jumped onto and over, toward the teleporter. The rest of the fight is on the right."],
])
y = heading(p, y, "Rules")
y = bullets(p, y, blt([
    "Caught: a door coming up under Rivet shoves him out to the nearer side and costs 1 hexagon (knockback and grace as any hit).",
    "Never through a tentacle: a door doesn't rise while a pinned tentacle lies across its slot; it comes up once the tentacle lifts.",
    "Never shut out: the left door waits for Rivet to be past it, and a fall back to the corridor's checkpoint lowers it again (the "
    "right door picks up where the broken tentacles say the fight is).",
    "Late fields: the second moved from x 2000 to 1780, since pinned tentacles now lie against the right door from x 2010 and a "
    "Slam's bounce off one carried Rivet into the field.",
    "Eye Blast fix (Matt's v0.9.0 notes): the ray is aimed on the step it fires. It used to be drawn for a frame to wherever the last "
    "blast had ended, a pink flicker by the left shield just before each sweep.",
    "Sound: GateSink and GateRise play a servo for now (placeholders for the audio pass).",
]), size=8.6)
y = para(p, y, "Tests: Level5_TheRightDoor_IsShutFloorToCeiling_WhenTheFightStarts, ..._TheRightDoorCyclesDownIntoTheFloorAndBackUp, "
               "..._TheCyclingDoor_ComingUpUnderRivet_CostsAHexagon_AndShovesHimOut, ..._TheLeftDoorSlamsUp_AndTheRightDoorSettlesLow, "
               "..._TheEyeBlast_IsAimedBeforeItsFirstFrame, and the fight bot destroys The Watcher with the doors moving.", size=8.0, color=MUTED)
check(50, y)

# ---------------- 4. contents and bookmarks ----------------
toc = doc[2]
y0 = 284.4 + 20.9 * 11
text(toc, 66, y0 + 10.7, "27. The Watcher's Blast Doors", 10.0, INK, bold=True)
text(toc, 541, y0 + 10.7, "50", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": 49, "to": pymupdf.Point(0, 0)})
t = doc.get_toc() + [[1, "27. The Watcher's Blast Doors", 50], [2, "Through the fight", 50], [2, "Rules", 50]]
doc.set_toc(t)
print("\n".join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.20"})
doc.save(dst, garbage=4, deflate=True)
