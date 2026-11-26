"""Design spec v1.17 -> v1.18: the cutscene production pass on the teleporter, the rooftop and the Watcher's descent,
and The Watcher's remodel (build v0.9.0; cutscene review by the Art Director and 3D Modeler, every change approved by Matt).
  - Cover: version 1.18, matches build v0.9.0.
  - p6 (section 2): red (aggression) at The Watcher from its descent until it is destroyed.
  - p43 (section 22): every scene as built (intro 18.4 s, teleporter 12.6 s, rooftop 16.8 s into Level 17, descent 6.4 s).
  - New page 49, section 26: the production pass on the three scenes and The Watcher concept v0.3 (its sheet).
Layout and type as spec_v1_16.py (whose helpers this reuses).
Usage: python -I spec_v1_18.py <v1.17.pdf> <v1.18.pdf> <Docs dir (holds TheWatcher_Concept_v0.3.png)>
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
            if re.match(r"Version\W+1\.17", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.18  |  30 October 2026  |  Matches build v0.9.0", fontname="L_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.18")
reline(6, "Aggression. Shown when Rivet faces enemies: Deep Storage's sentries, The Watcher, the city's robots.",
       "Aggression. Shown when Rivet faces enemies: sentries, The Watcher (from its descent until destroyed), city robots.")

# ---------------- 2. section 22: every scene as built ----------------
p = clear_body(43)
y = title(p, 62, "22. Cutscenes as Built")
y = para(p, y, "Every cutscene is an in-engine animation on one clock with eased moves, hard cuts and a 2.35:1 letterbox; Jump, Esc or "
               "Start skips. Their times live in tunable assets (Resources/RivetIntro: IntroTimeline, TeleporterTimeline, RooftopTimeline). "
               "The intro's making is in section 25, the other three scenes' in section 26.", size=8.8)
y = table(p, y, [("Intro: \"The stasis beam\" (18.4 s)", 59), ("", 230)], [
    ["0.0-4.8 Reveal", "Wide and high, craning down to Rivet dormant in the beam in the last occupied cradle; at 2.6 the Watcher's one lens turns to him."],
    ["4.8-9.8 Tremor, cable", "The boom, two waves of shake, a crack across the panels; the lens searches wildly; the cable drops and slaps the housing (8.0)."],
    ["9.8-12.8 Drop", "The beam's death surge and silence; he drops, clangs, bounces clear of the ring onto the floor, and stays there."],
    ["12.8-18.4 Wakes", "A spark lands beside him; the axial cut in: the aperture opens, the eye catches blue, a look left, a snap right. Level 1 starts on that spot."],
], size=7.8)
y = table(p, y, [("\"The teleporter\" (12.6 s)", 59), ("", 230)], [
    ["0.0-2.6 Departure", "A low two-shot, Rivet on the pad and the wreck behind: arcs leap into him, he stretches tall, the flash (0.6); the camera cranes out."],
    ["2.6-4.6 Last lens, wreck", "The Watcher's eye flickers three times, its iris opens wide and greys out; the wreck: torn cables spitting, a tentacle twitching."],
    ["4.6-6.8 Up", "A ribbon of light accelerates up the column shedding spiralling motes; a whip-tilt loses it; a white flash at the top."],
    ["6.8-12.6 Arrival", "A still, dead corner; the pad wakes in stages; he condenses (a dissolve), drops 4 cm, steams; his eye goes blue with a blink; he looks around."],
], size=7.8)
y = table(p, y, [("Rooftop: \"The beacon\" (16.8 s)", 59), ("", 230)], [
    ["0.0-3.2 Out", "He bumps the stair-house door open, pauses in the wind on the threshold, and rolls over the gravel to a skid at the parapet."],
    ["3.2-7.4 The city", "Up over his shoulder to three layers of ruins, haze, lit smoke and cloud; his face core scans a fire, a collapsed tower, the dark."],
    ["7.4-14.6 Beacon, eye", "A green beacon punches up; he freezes and turns to it. In close-up its light rims him; a blink, and his eye turns green."],
    ["14.6-16.8 He goes", "He rocks back and rolls hard for the edge; it cuts on his drop to Level 17, where he lands still rolling (no fade)."],
], size=7.8)
y = table(p, y, [("The Watcher's descent (6.4 s)", 59), ("", 230)], [
    ["0.0-2.6", "At the first shield: a sound from above and his face tilts up; the camera rises past the winch gear; it lowers backlit, a silhouette."],
    ["2.6-5.6", "A jolt and bounce; the tentacles uncoil outer pair first; the lenses snap on, the iris twitches, opens in magenta and locks on; Rivet's eye goes red."],
    ["5.6-6.4", "Back in the play frame on the shriek's peak, one heavy shake, the boss theme; the fight begins."],
], size=7.8)
check(43, y)

# ---------------- 3. section 26 ----------------
p = new_page(49)
y = title(p, 62, "26. Cutscenes Production Pass, The Watcher v0.3")
y = para(p, y, "Build v0.9.0 takes the cutscene production review (Art Director and 3D Modeler) of the teleporter, the rooftop and the "
               "Watcher's descent; Matt approved every change, including the three flagged ones: Rivet's eye goes red at the Watcher, the "
               "rooftop ends in motion into Level 17 instead of a fade, and the Watcher is remodelled. They reuse the intro's systems: the "
               "character rig, the rope, the timeline assets and bespoke synthesized sound.", size=8.8)
y = heading(p, y, "The Watcher, concept v0.3")
y = bullets(p, y, blt([
    "Remodel (Tools/Blender/build_watcher.py): a heavy armoured mantle with proud plates and panel gaps, louvred vents, cable sockets, "
    "a hazard band, rust and oil streaks; an armoured face plate with a deep socket ring round the great eye; a neck yoke on struts; a collar.",
    "Tentacles: each one skinned, banded steel tube on 21 bones, driven as before (joints, tips, pinning and Slam areas unchanged).",
    "Eye colour (section 2): Rivet's eye goes red in the descent's insert and stays red for the fight; it returns to blue once the Watcher is destroyed.",
]), size=8.6)
y = sheet(p, y, "TheWatcher_Concept_v0.3", "The Watcher, concept v0.3 (Docs/TheWatcher_Concept_v0.3.png)", 330)
y = heading(p, y, "What the three scenes gained")
y = bullets(p, y, blt([
    "Descent: Rivet's reaction first; winch gear, chains and dripping condensation on the rise; one cold backlight; a 15 cm cable bounce; "
    "tentacles uncoiling in sequence with tip sparks; the lenses waking 60 ms apart; cable groans, servo chirps, a shriek and the boss theme.",
    "Teleporter: the departure seen, not just its flash; the wreck damaged; a ribbon streak with a light riding it; the arrival in stages "
    "with a dissolve, a squash and steam; the look-around with the face core only; arc crackle, a doppler whoosh, a thump, steam, wind.",
    "Rooftop: the door, wind and gravel; a skyline from the Destroyed Buildings pack in layers; a soft-edged beacon lighting the clouds; "
    "two beats of green on his eye with a rack focus; the drop into Level 17; wind, sirens, fire, the beacon's tone and a first theme.",
]), size=8.6)
y = para(p, y, "Before and after: Docs/Reviews/Cutscenes_Production_BeforeAfter_v1.png.", size=8.4)
check(49, y)

# ---------------- 4. contents and bookmarks ----------------
toc = doc[2]
y0 = 284.4 + 20.9 * 10
text(toc, 66, y0 + 10.7, "26. Cutscenes Production Pass, The Watcher v0.3", 10.0, INK, bold=True)
text(toc, 541, y0 + 10.7, "49", 10.0, INK, bold=True)
toc.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(66, y0, 552, y0 + 13), "page": 48, "to": pymupdf.Point(0, 0)})
t = doc.get_toc() + [[1, "26. Cutscenes Production Pass, The Watcher v0.3", 49], [2, "The Watcher, concept v0.3", 49], [2, "What the three scenes gained", 49]]
doc.set_toc(t)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.18"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
