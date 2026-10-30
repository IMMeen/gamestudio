"""Design spec v1.14 -> v1.15: the intro "The stasis beam" after its production pass (build v0.8.9; intro review by the
Art Director and 3D Modeler, every change approved by Matt on 2026-10-30).
  - Cover: version 1.15, matches build v0.8.9.
  - p6 (section 2): Rivet's lens sits behind a six-blade aperture (model sheet v3.2) and his antenna is sprung.
  - p43 (section 22): the intro's shot list at its new timings (18.4 s, cuts at 0, 4.8, 7.0, 9.8, 12.8, 15.0); the other
    scenes unchanged.
  - New page 48, section 25 "The Intro, Production Pass": the vault (empty cradles, the Watcher lens that turns and tracks
    him), Rivet as a character (rig, aperture, dust), the cable as a rope, sound and the Level 1 hand-off, the before/after sheet.
Layout and type match the earlier pages (spec_v1_14.py); Arial from Windows here.
Usage: python -I spec_v1_15.py <v1.14.pdf> <v1.15.pdf> <before/after sheet png>
"""
import os, re, sys, pymupdf

src_path, dst, art = sys.argv[1:4]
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


# ---------------- 1. cover and section 2 ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.14", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.15  |  30 October 2026  |  Matches build v0.8.9", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.15")
reline(6, "lens with eyelid shutters for expressions.", "lens behind a six-blade aperture, with eyelid shutters for expressions.")
reline(6, "The antenna light always shows the same color as the eye", "The sprung antenna's light always shows the same color as the eye")

# ---------------- 2. section 22, page 43 ----------------
p = clear_body(43)
y = title(p, 62, "22. Cutscenes as Built")
y = para(p, y, "Every cutscene is an in-engine animation on one clock: eased camera moves, hard cuts, camera shake where something hits, "
               "and a symmetric 2.35:1 letterbox. No captions, progress dots or advance button; Jump, Esc or Start skips. Since build "
               "v0.8.9 the intro's times live in a tunable asset (Resources/RivetIntro/IntroTimeline) and its making is in section 25.", size=9.0)
y = table(p, y, [("Intro: \"The stasis beam\" (18.4 s)", 59), ("", 230)], [
    ["0.0-4.8 Reveal", "Wide and high over the vault, craning down and pushing in to Rivet hanging dormant in the beam, lids shut, "
                       "in the last occupied cradle of a hall of empty ones. At 2.6 s the nearest Watcher lens turns to him."],
    ["4.8-7.0 Tremor", "A distant boom and warm flash in the far fog (4.6), two waves of shake, a crack running across the vault panels, "
                       "a panel tilting out, grit and chips; the alarm's first tone under the second hit."],
    ["7.0-9.8 Cable", "The hatch bursts and the cable drops, snaps taut and swings; a whip-pan follows it onto the housing at 8.0 "
                      "(sparks, flash); a 0.4 s insert of a lens snapping focus; the beam buzzes as it fails."],
    ["9.8-12.8 Drop", "A death surge at 10.15, 0.6 s of dark silence; he rises 2 cm and drops, clangs on the dais, bounces clear of "
                      "the ring and rolls to rest, face 15 degrees off camera."],
    ["12.8-15.0 Floor", "Low on his face axis: a clump of dust slides off him, a spark lands beside him, a lens behind pulls focus."],
    ["15.0-18.4 Wakes", "Axial cut in: two blips, the lids open, the aperture opens and the eye catches blue; he looks left at the "
                        "lens, then snaps right. Level 1 plays the roll-out under the letterbox, beneath the same cable."],
], size=8.0)
y = table(p, y, [("\"The teleporter\" (12.6 s)", 59), ("", 230)], [
    ["0.0-4.2 Aftermath", "Opens on the exit flash; the camera cranes up from the wreck as the green column fades and the Watcher's last lens dies."],
    ["4.2-7.8 Up", "The camera tilts up the column as a green streak races past it; a flash at the top."],
    ["7.8-12.6 Arrival", "A dusty warehouse corner: a dead pad flares, Rivet condenses out of the streak, his eye turns from green back to "
                         "blue and he looks around. Level 6 continues the roll-out."],
], size=8.0)
y = table(p, y, [("Rooftop: \"The beacon\" (19 s)", 59), ("", 230)], [
    ["0.0-8.6", "He rolls out of the stair-house door onto the roof; the camera cranes up over his shoulder to the ruined city."],
    ["8.6-16.2", "A green beacon punches up on the right; he turns, and in close-up his eye turns green."],
    ["16.2-19.0", "Wide: he rolls off toward the streets; fade to black, then \"TO BE CONTINUED\"."],
], size=8.0)
y = table(p, y, [("The Watcher's descent (6.6 s)", 59), ("", 230)], [
    ["When", "In The Watcher's Well, when Rivet reaches the first blast shield. In-engine, in the level, once each time it is started."],
    ["Shots", "The Watcher lowers out of the dark on its cables and stops with a jolt; its tentacles rear and writhe as the eye snaps "
              "open; a shot over Rivet's shoulder. Then it cuts back to play and the fight begins."],
], size=8.0)
check(43, y)

# ---------------- 3. section 25: the intro's production pass ----------------
p = new_page(48)
y = title(p, 62, "25. The Intro, Production Pass")
y = para(p, y, "Build v0.8.9 reworks \"The stasis beam\" from the production review (Art Director and 3D Modeler, scored 5.2/10; "
               "every change approved by Matt). The story beats are unchanged; the staging, set, character animation and sound are new.", size=9.0)
y = heading(p, y, "The vault")
y = bullets(p, y, blt([
    "Rivet's cradle is the last occupied one: two rows of identical cradles, all dark and empty, recede either side of it into fog, "
    "and the far vault falls to black. A bulkhead of hexagonal vault panels stands behind his cradle.",
    "The set is a Blender kit (Tools/Blender/build_intro_set.py): bevelled dais, emitter rings with clamps and capacitors, a panelled "
    "housing, bolted vault panels with a recessed centre, lens housings with shutter irises, an out-of-focus foreground rail and conduit.",
    "The Watcher watches: the nearest lens turns 12 degrees to him at 2.6 s, its iris tightening, and tracks his fall; a low lens on "
    "the bulkhead pulls focus behind him on the floor. The beam is a soft-edged volume (no flat sheets at low angles).",
]), size=8.8)
y = heading(p, y, "Rivet as a character")
y = bullets(p, y, blt([
    "Body and face core move separately: the shell tumbles and rolls, the core lags on a spring and settles upright; both lids open "
    "from one value; the antenna springs (6 Hz) and whips on the clang; the shell squashes for two frames on contact.",
    "His lens is behind a six-blade aperture (model sheet v3.2): closed while he is dormant, it opens like a camera's as his eye "
    "catches. In play it is open, hidden under the face plate.",
    "He is dusty from storage: dust settled on what faced up while he hung (#8A8478), with finger-width clean streaks, scratches and "
    "scuffs; a clump slides off on the floor, and the rest shakes off as he rolls through Level 1.",
    "He falls at 6 m/s2 (0.53 s), bounces 1.4 m/s up off the dais, clear of the emitter ring, and rolls to rest decelerating at 1.6 m/s2.",
]), size=8.8)
y = heading(p, y, "Cable, sound and hand-off")
y = bullets(p, y, blt([
    "The cable is a rope (24-point Verlet chain, a swept tube, sheath peeled back 4 cm, five copper strands); Level 1 uses the same one.",
    "Every beat has its own synthesized cue: vault drone, servo, boom, rumble and groan, cable tear, electrical crack, rising buzz, "
    "death pop, true silence, a hollow clang, the roll's grind, an aperture click and the first musical note as his eye catches.",
    "Level 1: 0.2 s of anticipation before he rolls (core leans, body rocks back 5 degrees); its first monitor swivels to follow him; "
    "the vault ambience comes in under the last 0.8 s of the intro.",
]), size=8.8)
y = still(p, y, art, "Before (build v0.8.8) and after (build v0.8.9): Docs/Reviews/Intro_Production_BeforeAfter_v1.png", 205)
check(48, y)

# ---------------- 4. contents and bookmarks ----------------
toc = doc[2]
y0 = 284.4 + 20.9 * 9
text(toc, 66, y0 + 10.7, "25. The Intro, Production Pass", 10.0, INK, bold=True)
text(toc, 541, y0 + 10.7, "48", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": 47, "to": pymupdf.Point(0, 0)})
t = doc.get_toc() + [[1, "25. The Intro, Production Pass", 48], [2, "The vault", 48], [2, "Rivet as a character", 48], [2, "Cable, sound and hand-off", 48]]
doc.set_toc(t)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.15"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
