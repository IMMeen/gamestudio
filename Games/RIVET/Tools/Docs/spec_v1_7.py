"""Design spec v1.6 -> v1.7 (build v0.2.8): level surfaces are matte (diffuse light, no mirror-like highlights) and
orb glows light the room without showing through walls. Rewrites the "Darkness" row of section 10.
Usage: python -I spec_v1_7.py <v1.6.pdf> <v1.7.pdf>
"""
import re, sys, pymupdf

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
src, dst = sys.argv[1], sys.argv[2]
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
    return re.sub(r"[^\w\".,:;()!?-]+", " ", "".join(s["text"] for s in l["spans"])).strip()


DARKNESS = ("Near-black ambient light. Every light has a source: skylights (window-pane cookie, floor pool), swaying lamps "
            "throwing a cone on floor and wall, Rivet\u2019s eye, lanterns, orbs (they light the room around them, never "
            "through a wall), acid, beacons, bays, exit. Skylights and lamps cast soft shadows (at most 8 per level). Level "
            "surfaces are matte: light washes across them diffusely, with no mirror-like highlights. Rivet has a contact "
            "shadow, a cool rim light and steel reflections.")

page = doc[23]
ls = list(lines(page))
a = next(l for l in ls if norm(l).startswith("Near black ambient light") or norm(l).startswith("Near-black ambient light"))
grade = next(l for l in ls if norm(l) == "Grade")
run = [l for l in ls if l["bbox"][0] > 140 and a["bbox"][1] - 1 <= l["bbox"][1] < grade["bbox"][1] - 2]
s0 = a["spans"][0]
for l in run:
    page.add_redact_annot(pymupdf.Rect(l["bbox"]), fill=False)
page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
box = pymupdf.Rect(a["bbox"][0], a["bbox"][1] - 1, 553, grade["bbox"][1] - 1.5)
for size in (s0["size"], 7.9, 7.6, 7.3):
    shape = page.new_shape()
    left = shape.insert_textbox(box, DARKNESS, fontname="F_r", fontfile=ARIAL, fontsize=size, color=rgb(s0["color"]),
                                lineheight=1.13)
    if left >= 0:
        shape.commit(); break
log.append(f"p24 Darkness row: replaced {len(run)} lines, {size}pt ({'fits' if left >= 0 else 'OVERFLOW'})")

cover = doc[0]
for l in list(lines(cover)):
    for s in l["spans"]:
        if re.match(r"Version\W+1\.6", s["text"]):
            t = re.sub(r"1\.6", "1.7", s["text"], count=1)
            t = re.sub(r"v0\.2\.\d+", "v0.2.8", t)
            t = re.sub(r"\d+\W+October\W+2026", "12 October 2026", t)
            cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
            cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            cover.insert_text(s["origin"], re.sub(r"[^\x20-\x7e]", " ", t), fontname="F_v", fontfile=ARIAL,
                              fontsize=s["size"], color=rgb(s["color"]))
            log.append("cover: " + t)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.7"})
doc.save(dst, garbage=3, deflate=True)
print("\n".join(log))
