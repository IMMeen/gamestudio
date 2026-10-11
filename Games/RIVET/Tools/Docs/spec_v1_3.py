"""Design spec v1.2 -> v1.3 (build v0.2.4):
- cutscenes have no captions: section 8 intro and the seven image notes rewritten, stills re-captured without text
- charging bays: no entrance frame; a shimmering yellow energy field closes the opening; the wall shows just the cost
- freight lifts are plain platforms on two cables (no cage); catwalks have no hanger rods
Usage: python -I spec_v1_3.py <v1.2.pdf> <v1.3.pdf> <images dir>
"""
import os, re, sys, pymupdf

src, dst, imgs = sys.argv[1], sys.argv[2], sys.argv[3]
doc = pymupdf.open(src)
ARIAL = r"C:\Windows\Fonts\arial.ttf"
log = []


def lines(page):
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            yield l


def rgb(c):
    return ((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255


def rewrite(pno, first_match, last_match, new_text, align=0, x_limit=None, pad=0.0, box_x=None, bullet=False):
    """Replaces the run of lines from the one matching first_match to the one matching last_match (same column)
    with new_text in the same box, font size and colour."""
    page = doc[pno - 1]
    ls = list(lines(page))
    # text this script set earlier can extract with odd separators, so non-word runs collapse to one space
    norm = lambda l: re.sub(r"[^\w\".,:;()!?-]+", " ", "".join(s["text"] for s in l["spans"])).strip()
    try:
        a = next(l for l in ls if re.search(first_match, norm(l)) and (x_limit is None or x_limit[0] <= l["bbox"][0] <= x_limit[2]))
    except StopIteration:
        raise SystemExit(f"p{pno}: no line matches {first_match!r}")
    col = lambda l: abs(l["bbox"][0] - a["bbox"][0]) < 40 if x_limit is None else x_limit[0] <= l["bbox"][0] <= x_limit[2]
    b = next((l for l in ls if re.search(last_match, norm(l)) and col(l) and l["bbox"][1] >= a["bbox"][1] - 1), None)
    if b is None:
        raise SystemExit(f"p{pno}: no closing line matches {last_match!r}")
    run = [l for l in ls if col(l) and a["bbox"][1] - 1 <= l["bbox"][1] <= b["bbox"][1] + 1]
    x0 = min(l["bbox"][0] for l in run); x1 = max(l["bbox"][2] for l in run)
    y0 = min(l["bbox"][1] for l in run); y1 = max(l["bbox"][3] for l in run)
    if x_limit:
        x0, x1 = min(x0, x_limit[0]), max(x1, x_limit[2] if len(x_limit) > 2 else x1)
    s0 = a["spans"][0]
    for l in run:
        page.add_redact_annot(pymupdf.Rect(l["bbox"]), fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    if box_x:
        x0, x1 = box_x
    if bullet:   # keep the hanging indent: bullet at the left, text indented
        page.insert_text((x0 + 2, a["spans"][0]["origin"][1]), "\u2022", fontname="F_r", fontfile=ARIAL, fontsize=s0["size"], color=rgb(s0["color"]))
        x0 += 12
    box = pymupdf.Rect(x0 - pad, y0, x1 + pad, y1 + 30)
    lh = (y1 - y0) / max(1, len({round(l["bbox"][1]) for l in run})) / s0["size"]
    left = page.insert_textbox(box, new_text, fontname="F_r", fontfile=ARIAL, fontsize=s0["size"], color=rgb(s0["color"]),
                               lineheight=max(1.15, min(1.5, lh)), align=align)
    log.append(f"p{pno}: rewrote {len(run)} lines ({'fits' if left >= 0 else 'OVERFLOW'})")


# ---------- section 8: cutscenes without captions ----------
rewrite(19, r"^Cutscenes are sequences", r"Each image has its own sound",
        "Cutscenes are sequences of still images in letterbox with no captions: the images tell the story. Progress dots "
        "show the position, an amber arrow button advances (Right, Space, Enter or A also advance) and a Skip button "
        "(Esc or Start) leaves. Each image has its own sound.")
NOTES = [
    (19, r"^1\. A dusty", r"very long time", (40, 60, 302, (50, 298)), "1. A dusty, hazard-marked crate (\"DANGER\", \"DO NOT OPEN\") sits in a shaft of skylight."),
    (19, r"^2\. The rotten", r"finally gave way", (300, 320, 560, (310, 558)), "2. The rotten catwalk overhead splits; a rusted beam drops toward the crate."),
    (19, r"^3\. The crate lies", r"something unexpected", (40, 70, 302, (50, 298)), "3. The crate lies smashed; a dormant, dusty Rivet sits in the straw."),
    (19, r"^4\. Close", r"begins Level 1", (300, 410, 560, (310, 558)), "4. Close-up: Rivet\u2019s eye flickers and glows blue. The last button begins Level 1."),
    (20, r"^1\. Over Rivet", r"first time", (40, 110, 302, (50, 298)), "1. Over Rivet\u2019s shoulder: a ruined city of skeletal buildings, smoke pillars and drifting ash."),
    (20, r"^2\. Rivet turns", r"^sky", (300, 430, 560, (310, 558)), "2. Rivet turns; a green beam of light rises from far across the ruins."),
    (20, r"^3\. Front view", r"somewhere to go", (40, 150, 302, (50, 298)), "3. Front view: Rivet\u2019s eye flickers, then flares green with rays and a pulsing ring."),
]
for pno, a, b, xl, txt in NOTES:
    rewrite(pno, a, b, txt, align=1, x_limit=xl[:3], box_x=xl[3])

# ---------- section 5 and 6: charging bays ----------
rewrite(9, r"A small metal plate above each bay", r"NOT ENOUGH ORBS\" with the amounts",
        "The cost is shown as a number on the wall above each bay: green when affordable, red when not, amber once "
        "used. Arriving short shows \"NOT ENOUGH ORBS\" with the amounts.", box_x=(62, 552), bullet=True)
rewrite(11, r"^Power vendor set into a wall", r"amber once used",
        "Power vendor set into a wall (section 5). A shimmering yellow energy field closes the opening and Rivet rolls "
        "straight through it. The number above is the orb cost: green when affordable, red when not, amber once used.")
rewrite(11, r"^Caged platforms on rails", r"Amber beacons blink",
        "Plain steel platforms hung from two cables, moving smoothly between two heights on a fixed cycle; Rivet rides "
        "them. Amber beacons blink.")
p8 = doc[7]
for l in lines(p8):
    t = "".join(s["text"] for s in l["spans"])
    if "Powers are bought at charging bays" in t:
        log.append("p8 bay paragraph: no frame wording to change")

# element thumbnails on page 11: lift (xref 45) and bay (xref 51)
p11 = doc[10]
for xref, name in ((45, "elem_lift.png"), (51, "elem_bay.png")):
    p11.replace_image(xref, filename=os.path.join(imgs, name))
log.append("p11: lift and bay thumbnails replaced")

# cutscene stills without captions
CUTS = {75: "cut_Intro_0.png", 76: "cut_Intro_1.png", 77: "cut_Intro_2.png", 78: "cut_Intro_3.png",
        80: "cut_Rooftop_0.png", 81: "cut_Rooftop_1.png", 82: "cut_Rooftop_2.png"}
for xref, name in CUTS.items():
    page = next(p for p in doc if any(img[0] == xref for img in p.get_images()))
    page.replace_image(xref, filename=os.path.join(imgs, name))
log.append("cutscene stills replaced")

# ---------- cover version line ----------
cover = doc[0]
for l in list(lines(cover)):
    for s in l["spans"]:
        if re.match(r"Version\W+1\.2", s["text"]):
            cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
            cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            cover.insert_text(s["origin"], "Version 1.3  |  11 October 2026  |  Matches build v0.2.4", fontname="F_v",
                              fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
            log.append("cover: v1.3")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.3"})
doc.save(dst, garbage=3, deflate=True)
print("\n".join(log))
