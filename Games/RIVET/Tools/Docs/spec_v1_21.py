"""Design spec v1.20 -> v1.21: power tutorial pop-ups (Matt, 2026-10-31; build v0.9.3).
  - Cover: version 1.21, matches build v0.9.3.
  - New page 51, section 28: when the seven cards show, what each shows, how play pauses and how one is closed, with the
    in-game captures (Docs/Reviews/Tutorials_v0.9.3_contact.png).
Layout and type as spec_v1_20.py (whose helpers this copies).
Usage: python -I spec_v1_21.py <v1.20.pdf> <v1.21.pdf> <project root>
"""
import os, re, sys, pymupdf

src_path, dst, proj = sys.argv[1:4]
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
            if re.match(r"Version\W+1\.20", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.21  |  31 October 2026  |  Matches build v0.9.3", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.21")

# ---------------- 2. section 28 ----------------
p = new_page(51)
y = title(p, 62, "28. Power Tutorial Pop-ups")
y = para(p, y, "Build v0.9.3 (Matt, 2026-10-31): a card pops up over the game the first time play begins in Level 1 and each time "
               "Rivet gains a power. Each shows a picture of Rivet using the power, the controller buttons for it, the keyboard keys "
               "beneath and one line of advice. They are the intended exception to section 24's no-text-in-play rule. Story only "
               "(not challenges, custom levels, playtests or the sandbox).", size=8.8)
y = table(p, y, [("Card", L), ("When", 140), ("Controller", 300), ("Keyboard", 420)], [
    ["Roll (controls)", "Level 1, 0.7 s after play begins", "Left stick / d-pad", "Left and Right arrows / A D"],
    ["Jump", "Level 1's bay charges him (1.1 s after, past the power-online flash)", "A (hold: higher)", "Space / Up / W"],
    ["Double Jump", "Level 3's bay", "A, then A in mid-air", "Space, then Space"],
    ["Ground Slam", "Level 4's bay", "A, then Y in mid-air", "Space, then F"],
    ["Magnetism", "Level 10's bay", "A, then X in mid-air", "Space, then X / Shift"],
    ["Glide", "Level 17's Upgrade Chamber", "A, then hold RT", "Space, then hold G"],
    ["Static Burst", "Level 17, 0.7 s after play begins (he has it from the start of Act Three)", "Y on the ground", "F"],
], size=8.0)
y = heading(p, y, "Rules", 12)
y = bullets(p, y, blt([
    "Pause: while a card is open the sim is not stepped (Rivet, enemies, hazards and timers all hold); the camera and the level's "
    "ambient animation keep running, and the screen behind dims to 62%.",
    "Close: A, Space, Enter, Esc / Start or a click, accepted once the card has been up for 0.6 s, so a held or mashed jump can't "
    "close it unseen. The press that closes it is not passed to Rivet.",
    "Once each: a card is marked seen when it opens (PlayerPrefs rivet-tutorials-v1). Starting a new game does not bring them back. "
    "Wall Jump and Shield are sandbox-only test powers and have no card.",
    "Look: the steel panel and hazard stripe of the menus, a stencil title, pad buttons in their usual colours (A green, X blue, Y "
    "yellow), keycaps for the keyboard. Pictures: Rivet posed in Blender (Tools/Blender/render_tutorial_poses.py) and composed with "
    "each power's colour (Tools/Docs/compose_tutorial.py) into Resources/RivetTutorial.",
]), size=8.3)
y = still(p, y, os.path.join(proj, "Docs", "Reviews", "Tutorials_v0.9.3", "tutorial_magnet.png"),
          "The Magnetism card over Level 10 (all seven: Docs/Reviews/Tutorials_v0.9.3_contact.png)", 300)
y = para(p, y, "Tests: TutorialTests (6): every power Rivet gains has a card and picture, the cards show the controls the game reads, "
               "a queued card opens after its wait and holds play until closed, each shows once, the seen list round-trips, the card "
               "sits over the HUD.", size=8.0, color=MUTED)
check(51, y)

# ---------------- 3. contents and bookmarks ----------------
toc = doc[2]
y0 = 284.4 + 20.9 * 12
text(toc, 66, y0 + 10.7, "28. Power Tutorial Pop-ups", 10.0, INK, bold=True)
text(toc, 541, y0 + 10.7, "51", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": 50, "to": pymupdf.Point(0, 0)})
t = doc.get_toc() + [[1, "28. Power Tutorial Pop-ups", 51], [2, "Rules", 51]]
doc.set_toc(t)
print(chr(10).join(log))
if any(s.startswith("NOT FOUND") or "OVERFLOW" in s for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.21"})
doc.save(dst, garbage=4, deflate=True)
