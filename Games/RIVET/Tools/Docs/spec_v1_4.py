"""Design spec v1.3 -> v1.4 (build v0.2.5): the warehouse ambience is the recorded track Atmosphere001 instead of
synthesized wind. Reuses the rewrite helper from spec_v1_3.py.
Usage: python -I spec_v1_4.py <v1.3.pdf> <v1.4.pdf>
"""
import re, sys, pymupdf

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


def rewrite(pno, first, last, text, box_x):
    page = doc[pno - 1]
    ls = list(lines(page))
    a = next(l for l in ls if re.search(first, norm(l)))
    b = next(l for l in ls if re.search(last, norm(l)) and l["bbox"][1] >= a["bbox"][1] - 1)
    run = [l for l in ls if box_x[0] - 4 <= l["bbox"][0] <= box_x[1] and a["bbox"][1] - 1 <= l["bbox"][1] <= b["bbox"][1] + 1]
    y0 = min(l["bbox"][1] for l in run); y1 = max(l["bbox"][3] for l in run)
    s0 = a["spans"][0]
    for l in run:
        page.add_redact_annot(pymupdf.Rect(l["bbox"]), fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    rows = max(1, len({round(l["bbox"][1]) for l in run}))
    lh = max(1.15, min(1.5, (y1 - y0) / rows / s0["size"]))
    left = page.insert_textbox(pymupdf.Rect(box_x[0], y0, box_x[1], y1 + 30), text, fontname="F_r", fontfile=ARIAL,
                               fontsize=s0["size"], color=rgb(s0["color"]), lineheight=lh)
    log.append(f"p{pno}: rewrote {len(run)} lines ({'fits' if left >= 0 else 'OVERFLOW'})")


rewrite(24, r"^All sound is synthesized", r"key, click or button press",
        "Sound effects are synthesized live, as in the prototype, so they need no audio files. The warehouse ambience is "
        "one recorded track, Atmosphere001, streamed and looped. Audio starts on the first key, click or button press.",
        (60, 552))
rewrite(24, r"^Low filtered wind", r"Low filtered wind",
        "The Atmosphere001 track, looping under every level and menu (volume 0.5).", (167, 552))

cover = doc[0]
for l in list(lines(cover)):
    for s in l["spans"]:
        if re.match(r"Version\W+1\.3", s["text"]):
            cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
            cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            cover.insert_text(s["origin"], "Version 1.4  |  11 October 2026  |  Matches build v0.2.5", fontname="F_v",
                              fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
            log.append("cover: v1.4")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.4"})
doc.save(dst, garbage=3, deflate=True)
print("\n".join(log))
