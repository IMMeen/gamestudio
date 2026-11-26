"""Design spec v1.5 -> v1.6 (build v0.2.7, art pass):
- overview: Rivet is a Windows game built in Unity (the browser was the prototype)
- section 10 (visual style) rewritten for the art pass: lit back wall, colour grade, shadows, skylight cookies, haze,
  level signatures, sign plates
- section 6 element table: wall signs described as plates, new thumbnail
- level stills (pp. 13-18), Challenge Mode stills (pp. 22-23) and cutscene stills (pp. 19-20) re-captured from Unity
Usage: python -I spec_v1_6.py <v1.5.pdf> <v1.6.pdf> <after captures dir> <extra images dir>
  extra images dir holds elem_sign.png (260 x 80) and the challenge captures ch_ghost/ch_results/ch_board.png
"""
import os, re, sys, pymupdf

src, dst, after, extra = sys.argv[1:5]
doc = pymupdf.open(src)
ARIAL = r"C:\Windows\Fonts\arial.ttf"
ARIAL_BOLD = r"C:\Windows\Fonts\arialbd.ttf"
log = []


def lines(page):
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            yield l


def rgb(c):
    return ((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255


def rewrite(pno, first_match, last_match, new_text, align=0, x_limit=None, box_x=None, extra_h=4, size=None):
    """Replaces the run of lines from the one matching first_match to the one matching last_match (same column)
    with new_text in the same box, font size and colour (as in spec_v1_3.py)."""
    page = doc[pno - 1]
    ls = list(lines(page))
    norm = lambda l: re.sub(r"[^\w\".,:;()!?'-]+", " ", "".join(s["text"] for s in l["spans"])).strip()
    inx = lambda l: x_limit is None or x_limit[0] <= l["bbox"][0] <= x_limit[1]
    try:
        a = next(l for l in ls if re.search(first_match, norm(l)) and inx(l))
    except StopIteration:
        raise SystemExit(f"p{pno}: no line matches {first_match!r}")
    col = lambda l: abs(l["bbox"][0] - a["bbox"][0]) < 40 if x_limit is None else inx(l)
    b = next((l for l in ls if re.search(last_match, norm(l)) and col(l) and l["bbox"][1] >= a["bbox"][1] - 1), None)
    if b is None:
        raise SystemExit(f"p{pno}: no closing line matches {last_match!r}")
    run = [l for l in ls if col(l) and a["bbox"][1] - 1 <= l["bbox"][1] <= b["bbox"][1] + 1]
    x0 = min(l["bbox"][0] for l in run); x1 = max(l["bbox"][2] for l in run)
    y0 = min(l["bbox"][1] for l in run); y1 = max(l["bbox"][3] for l in run)
    s0 = a["spans"][0]
    for l in run:
        page.add_redact_annot(pymupdf.Rect(l["bbox"]), fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    if box_x:
        x0, x1 = box_x
    fs = size or s0["size"]
    nlines = max(1, len({round(l["bbox"][1]) for l in run}))
    lh = (y1 - y0) / nlines / s0["size"]
    box = pymupdf.Rect(x0, y0, x1, y1 + extra_h)
    left = page.insert_textbox(box, new_text, fontname="F_r", fontfile=ARIAL, fontsize=fs, color=rgb(s0["color"]),
                               lineheight=max(1.12, min(1.5, lh)), align=align)
    log.append(f"p{pno}: rewrote {len(run)} lines ({'fits' if left >= 0 else 'OVERFLOW ' + str(round(left))})")


def image(xref, path, w=960, h=540):
    page = next(p for p in doc if any(img[0] == xref for img in p.get_images()))
    pix = pymupdf.Pixmap(path)
    if pix.alpha:
        pix = pymupdf.Pixmap(pix, 0)
    if (pix.width, pix.height) != (w, h):
        pix = pymupdf.Pixmap(pix, w, h, None)
    # JPEG: the film grain makes these stills large as PNGs
    page.replace_image(xref, stream=pix.tobytes("jpeg", jpg_quality=88))
    log.append(f"p{page.number + 1}: image {xref} <- {os.path.basename(path)}")


# ---------- 1. Overview: the game is a Windows build made in Unity ----------
rewrite(4, r"^Rivet is a 2D side-scrolling platformer", r"best run and a top-ten leaderboard",
        "Rivet is a 2.5D side-scrolling platformer for Windows, built in Unity (the first prototype ran in the browser). "
        "The player guides Rivet, a small ball-bearing droid, out of an abandoned warehouse by rolling, jumping, swinging "
        "and climbing. Act 1 covers ten hand-built levels inside the warehouse, bracketed by two cutscenes: an intro that "
        "shows Rivet waking up, and a rooftop scene that sets up the next act. A separate Challenge Mode offers replayable "
        "time trials with a countdown, an on-screen timer, a ghost of the player\u2019s best run and a top-ten leaderboard.",
        size=9.4)

# ---------- 6. Elements: wall signs ----------
rewrite(11, r"^Stencilled tutorial text", r"appear only after charging",
        "Stencil text on hazard-edged steel plates, 28 px tall at 720p; optional controller wording; some appear after "
        "charging.", x_limit=(270, 280), box_x=(275, 548))
image(52, os.path.join(extra, "elem_sign.png"), 260, 80)

# ---------- 10. Visual Style and Lighting ----------
P10 = 24
rewrite(P10, r"^The look is gritty industrial decay", r"Special Elite\), both with system fallbacks",
        "The look is gritty industrial decay: concrete greys, rust reds, hazard yellow, Rivet\u2019s blue, acid green and pale, "
        "slightly green skylight, in a dark room that light falls into. Display type is a stencil face (Stardos Stencil); "
        "body and HUD text use a typewriter face (Special Elite).")
CELLS = [
    (r"^Warehouse: far wall", r"cross-braced steel framing",
     "Far wall of broken windows; racks, trusses and a crane, fan, hooks or fallen beam per bay; tanks in the Vats; "
     "part-boarded, part-lit windows in the shafts. A lit concrete back wall (pilasters, roller doors, pipes) stands "
     "behind the play plane, with haze between the parallax layers."),
    (r"^A darkness layer", r"and chain hooks",
     "Near-black ambient light. Every light has a source: skylights (window-pane cookie, floor pool), swaying lamps throwing "
     "a cone on floor and wall, Rivet\u2019s eye, lanterns, orbs, acid, beacons, bays, exit. Skylights and lamps cast soft "
     "shadows (at most 8 per level); Rivet has a contact shadow, a cool rim light and steel reflections."),
    (r"^Additive glows for beams", r"^Additive glows for beams",
     "ACES grade, teal shadows and sodium highlights, bloom with lens dirt, film grain."),
    (r"^Tiny drifting specks", r"fading at the beam edges",
     "Specks in every beam (about one per 11 px), one in ten glinting. Dust, sparks and debris mark landings, collapses, "
     "falls, checkpoints and power-ups."),
    (r"^Vignette, fade-from-black", r"^Vignette, fade-from-black",
     "Vignette, fade-in on respawn, short shake on hard impacts."),
]
for a, b, txt in CELLS:
    rewrite(P10, a, b, txt, x_limit=(140, 150), box_x=(145, 552), extra_h=2, size=8.2)
# relabel the "Glow pass" row
rewrite(P10, r"^Glow pass", r"^Glow pass", "Grade", x_limit=(55, 64), box_x=(59, 140), extra_h=2)

# ---------- level stills (pp. 13-18) ----------
for xref, name in {59: "L01_exit", 61: "L02_mid", 62: "L03_exit", 64: "L04_mid", 65: "L05_start", 67: "L06_start",
                   68: "L07_exit", 70: "L08_exit", 71: "L09_exit", 73: "L10_mid"}.items():
    image(xref, os.path.join(after, name + ".png"))

# ---------- Challenge Mode stills (pp. 22-23) ----------
image(87, os.path.join(extra, "ch_ghost.png"))
rewrite(22, r"^The ghost \(labelled BEST\)", r"^The ghost \(labelled BEST\)",
        "The Acid Hall Time Trial: clock and best time at the top right.", align=1, x_limit=(140, 170), box_x=(150, 462))
image(89, os.path.join(extra, "ch_results.png"))
image(90, os.path.join(extra, "ch_board.png"))

# ---------- cutscene stills (pp. 19-20) ----------
for xref, name in {75: "cut_Intro_0", 76: "cut_Intro_1", 77: "cut_Intro_2", 78: "cut_Intro_3",
                   80: "cut_Rooftop_0", 81: "cut_Rooftop_1", 82: "cut_Rooftop_2"}.items():
    image(xref, os.path.join(after, name + ".png"))

# ---------- cover version line ----------
cover = doc[0]
for l in list(lines(cover)):
    for s in l["spans"]:
        if re.match(r"Version\W+1\.5", s["text"]):
            cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
            cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            cover.insert_text(s["origin"], "Version 1.6  |  11 October 2026  |  Matches build v0.2.7", fontname="F_v",
                              fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
            log.append("cover: v1.6")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.6"})
doc.save(dst, garbage=3, deflate=True)
print("\n".join(log))
