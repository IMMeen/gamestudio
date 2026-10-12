"""Design spec v1.7 -> v1.8 (build v0.2.9):
- charging bays are sealed in shimmering yellow energy; touching one with enough orbs drains the cost one orb at a
  time into a meter beside the bay, and the energy wall drops when the meter is full (sections 5 and 6)
- no words on crates or walls (the intro crate carries a warning symbol instead)
- level stills (pp. 13-18), cutscene stills (pp. 19-20) and the charging bay thumbnail re-captured from the build
Usage: python -I spec_v1_8.py <v1.7.pdf> <v1.8.pdf> <captures dir>
  (captures from Tools/Docs/capture_stills.ps1 -Cutscenes, plus elem_bay.png 440x370 and elem_orb.png)
"""
import os, re, sys, pymupdf

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
src, dst, caps = sys.argv[1:4]
doc = pymupdf.open(src)
ARIAL = r"C:\Windows\Fonts\arial.ttf"
log = []


def lines(page):
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            yield l


def rgb(c):
    return ((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255


def norm(l):
    return re.sub(r"[^\w\".,:;()!?'-]+", " ", "".join(s["text"] for s in l["spans"])).strip()


def rewrite(pno, first, last, text, x_limit, box_x, align=0, bullet=False, extra_h=4, size=None):
    """Replaces the lines from `first` to `last` (regexes) whose left edge is within x_limit with `text`."""
    page = doc[pno - 1]
    ls = list(lines(page))
    inx = lambda l: x_limit[0] <= l["bbox"][0] <= x_limit[1]
    a = next((l for l in ls if re.search(first, norm(l)) and inx(l)), None)
    if a is None:
        raise SystemExit(f"p{pno}: no line matches {first!r}")
    b = next((l for l in ls if re.search(last, norm(l)) and inx(l) and l["bbox"][1] >= a["bbox"][1] - 1), None)
    if b is None:
        raise SystemExit(f"p{pno}: no closing line matches {last!r}")
    run = [l for l in ls if inx(l) and a["bbox"][1] - 1 <= l["bbox"][1] <= b["bbox"][1] + 1]
    y0 = min(l["bbox"][1] for l in run); y1 = max(l["bbox"][3] for l in run)
    s0 = a["spans"][-1] if bullet else a["spans"][0]
    fs = size or s0["size"]
    for l in run:
        page.add_redact_annot(pymupdf.Rect(l["bbox"]), fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    x0, x1 = box_x
    if bullet:   # hanging indent: the bullet at the left, the text indented
        page.insert_text((x0, a["spans"][0]["origin"][1]), "\u2022", fontname="F_r", fontfile=ARIAL, fontsize=fs, color=rgb(s0["color"]))
        x0 += 10
    nlines = max(1, len({round(l["bbox"][1]) for l in run}))
    lh = max(1.12, min(1.5, (y1 - y0) / nlines / s0["size"]))
    left = page.insert_textbox(pymupdf.Rect(x0, y0, x1, y1 + extra_h), text, fontname="F_r", fontfile=ARIAL, fontsize=fs,
                               color=rgb(s0["color"]), lineheight=lh, align=align)
    log.append(f"p{pno}: rewrote {len(run)} lines ({'fits' if left >= 0 else 'OVERFLOW ' + str(round(left))})")


def image(xref, path, w=960, h=540):
    page = next(p for p in doc if any(img[0] == xref for img in p.get_images()))
    pix = pymupdf.Pixmap(path)
    if pix.alpha:
        pix = pymupdf.Pixmap(pix, 0)
    if (pix.width, pix.height) != (w, h):
        pix = pymupdf.Pixmap(pix, w, h, None)
    page.replace_image(xref, stream=pix.tobytes("jpeg", jpg_quality=88))
    log.append(f"p{page.number + 1}: image {xref} <- {os.path.basename(path)}")


# ---------- 5. Powers and charging bays ----------
rewrite(8, r"^Powers are bought at charging bays", r"needed to reach the exit",
        "Powers are bought at charging bays: lit alcoves in a wall at floor level, sealed by a shimmering yellow energy wall. "
        "Touching it with enough orbs drains the cost, one orb at a time, into a meter beside the bay; when the meter is "
        "full the energy drops. Rolling in pulls Rivet to the centre, arcs of the bay\u2019s colour pour into it for 2.3 "
        "seconds, and an unlock message explains the new control. A level with a bay keeps its exit locked (red) until the "
        "power is owned, and each bay is placed so the power is needed to reach the exit.",
        x_limit=(55, 65), box_x=(60, 552), extra_h=26, size=9.4)
rewrite(9, r"Paying at a bay removes the cost", r"Paying at a bay removes the cost",
        "Paying at a bay drains the cost into its meter, one orb at a time; any surplus carries on.",
        x_limit=(58, 66), box_x=(62, 552), bullet=True)
rewrite(9, r"The cost is shown as a number", r"with the amounts",
        "The cost is a number above the meter beside each bay: green when affordable, red when not, amber once used. "
        "Arriving short shows \"NOT ENOUGH ORBS\" and nothing is drained.",
        x_limit=(60, 76), box_x=(62, 552), bullet=True)

# ---------- 6. Element table: charging bay ----------
rewrite(11, r"^Power vendor set into a wall", r"^once used",
        "Power vendor set into a wall (section 5), sealed in shimmering yellow energy. Touching it with enough orbs drains "
        "them into the meter beside it; when the meter is full the energy drops and Rivet can roll in. The number above the "
        "meter is the cost: green when affordable, red when not, amber once used.",
        x_limit=(270, 280), box_x=(275, 550), extra_h=14, size=8.2)
image(51, os.path.join(caps, "elem_bay.png"), 440, 370)
image(53, os.path.join(caps, "elem_orb.png"), 100, 80)   # the dimmer orbs

# ---------- 8. Intro: no words on the crate ----------
rewrite(19, r"^1\. A dusty", r"shaft of skylight",
        "1. A dusty, hazard-striped crate with a warning symbol sits in a shaft of skylight.",
        x_limit=(40, 300), box_x=(50, 298), align=1)

# ---------- stills ----------
for xref, name in {59: "L01_exit", 61: "L02_mid", 62: "L03_exit", 64: "L04_mid", 65: "L05_start", 67: "L06_start",
                   68: "L07_exit", 70: "L08_exit", 71: "L09_exit", 73: "L10_mid",
                   75: "cut_Intro_0", 76: "cut_Intro_1", 77: "cut_Intro_2", 78: "cut_Intro_3",
                   80: "cut_Rooftop_0", 81: "cut_Rooftop_1", 82: "cut_Rooftop_2"}.items():
    image(xref, os.path.join(caps, name + ".png"))

# ---------- cover ----------
cover = doc[0]
for l in list(lines(cover)):
    for s in l["spans"]:
        if re.match(r"Version\W+1\.7", s["text"]):
            cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
            cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            cover.insert_text(s["origin"], "Version 1.8  |  12 October 2026  |  Matches build v0.2.9", fontname="F_v",
                              fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
            log.append("cover: v1.8")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.8"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))
