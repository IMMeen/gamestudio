"""Design spec v1.1 -> v1.2: adds "Eye color as an emotional state indicator" to section 2.

Section 2 has no room for another table on its page, so "3. Controls" moves to a new page 7 (copied over exactly),
the new table takes its place, and every later page number (footers, contents, links, bookmarks) shifts by one.
Usage: python -I spec_v1_2.py <v1.1.pdf> <v1.2.pdf>
"""
import re, sys, pymupdf

src_path, dst = sys.argv[1], sys.argv[2]
doc = pymupdf.open(src_path)
src = pymupdf.open(src_path)
ARIAL, ARIAL_B = r"C:\Windows\Fonts\arial.ttf", r"C:\Windows\Fonts\arialbd.ttf"
INK, MUTED, ORANGE = (0x1f / 255, 0x23 / 255, 0x28 / 255), (0x5b / 255, 0x61 / 255, 0x68 / 255), (0xc9 / 255, 0x82 / 255, 0x1f / 255)
HEAD_BG, ROW_ALT, RULE = (0.1216, 0.1373, 0.1569), (0.9569, 0.9451, 0.9176), (0.8471, 0.8235, 0.7765)
log = []


def text(page, x, y, s, size, color, bold=False, name=None):
    page.insert_text((x, y), s, fontname=name or ("F_b" if bold else "F_r"), fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=color)


def width(s, size, bold=False):
    return pymupdf.Font(fontfile=ARIAL_B if bold else ARIAL).text_length(s, fontsize=size)


def lines(page):
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            yield l


def replace_span(page, span, new):
    """Swap one span's text, keeping its right edge (page numbers are right-aligned)."""
    bold = "Bold" in span["font"]
    page.add_redact_annot(pymupdf.Rect(span["bbox"]), fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
    x = span["bbox"][2] - width(new, span["size"], bold)
    c = span["color"]
    text(page, x, span["origin"][1], new, span["size"], ((c >> 16) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255), bold)


# ---------- 1. new page 7 carrying "3. Controls", copied exactly from page 6 ----------
p6 = doc[5]
controls_top = next(l["bbox"][1] for l in lines(p6) if "".join(s["text"] for s in l["spans"]).startswith("3. Controls"))
footer_top = next(l["bbox"][1] for l in lines(p6) if "".join(s["text"] for s in l["spans"]).startswith("Page 6"))
p7 = doc.new_page(pno=6, width=p6.rect.width, height=p6.rect.height)
p7.show_pdf_page(pymupdf.Rect(0, 0, 612, 56), src, 5, clip=pymupdf.Rect(0, 0, 612, 56))           # running header
clip = pymupdf.Rect(0, controls_top - 4, 612, footer_top - 20)
p7.show_pdf_page(pymupdf.Rect(0, 84, 612, 84 + clip.height), src, 5, clip=clip)
text(p7, 558 - width("Page 7", 7.8), 755.6, "Page 7", 7.8, MUTED)
log.append(f"page 7: Controls moved over ({clip.height:.0f} pt)")

# ---------- 2. page 6: Controls removed, new table in its place ----------
p6 = doc[5]   # page handles go stale when a page is inserted
p6.add_redact_annot(pymupdf.Rect(0, controls_top - 4, 612, footer_top - 6), fill=False)
p6.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_REMOVE, graphics=pymupdf.PDF_REDACT_LINE_ART_REMOVE_IF_TOUCHED)
y = controls_top + 2
text(p6, 60, y + 12.2, "Eye color as an emotional state indicator", 13.5, ORANGE, bold=True)
y += 20.7
ROWS = [
    ("Blue", (0x4D / 255, 0xB8 / 255, 1.0), "The default state. Innocence and new beginnings."),
    ("Green", (0x40 / 255, 0xE0 / 255, 0x70 / 255), "A sense of purpose and an understanding of the mission."),
    ("Red", (0xE8 / 255, 0x3A / 255, 0x2E / 255),
     "Aggression. Shown when Rivet faces physical enemies in the later Devastation street levels."),
]
COL2, RIGHT = 174.2, 558.0
p6.draw_rect(pymupdf.Rect(54, y, RIGHT, y + 18.2), color=None, fill=HEAD_BG)
text(p6, 59, y + 12.1, "Eye color", 8.6, (1, 1, 1), bold=True)
text(p6, COL2, y + 12.1, "Emotional state", 8.6, (1, 1, 1), bold=True)
y += 18.2
for k, (name, col, desc) in enumerate(ROWS):
    h = 18.2 if width(desc, 8.6) < RIGHT - COL2 - 6 else 29.0
    if k % 2 == 1:
        p6.draw_rect(pymupdf.Rect(54, y, RIGHT, y + h), color=None, fill=ROW_ALT)
    p6.draw_rect(pymupdf.Rect(59, y + 5.6, 66, y + 12.6), color=None, fill=col)          # colour swatch
    text(p6, 70, y + 12.1, name, 8.6, INK)
    if h > 20:
        tb = pymupdf.Rect(COL2, y + 3.4, RIGHT - 6, y + h)
        p6.insert_textbox(tb, desc, fontname="F_r", fontfile=ARIAL, fontsize=8.6, color=INK, lineheight=1.3)
    else:
        text(p6, COL2, y + 12.1, desc, 8.6, INK)
    y += h
    p6.draw_line((54, y), (RIGHT, y), color=RULE, width=0.4)
p6.insert_textbox(pymupdf.Rect(60, y + 8, RIGHT, y + 40),
                  "The antenna light always shows the same color as the eye, so Rivet" + "\u2019" + "s state reads at a glance.",
                  fontname="F_r", fontfile=ARIAL, fontsize=9.6, color=INK, lineheight=1.45)
log.append(f"page 6: table added, ends at y={y:.0f}")

# ---------- 3. page numbers after the new page ----------
for pno in range(7, len(doc)):
    pg = doc[pno]
    for l in list(lines(pg)):
        for s in l["spans"]:
            m = re.fullmatch(r"Page (\d+)", s["text"].strip())
            if m and l["bbox"][1] > 700:
                replace_span(pg, s, f"Page {int(m.group(1)) + 1}")
log.append("footers renumbered from page 8 on")

# contents pages: every page number >= 7 shifts; "3. Controls" (was 6) is now 7
for pno in (1, 2):
    pg = doc[pno]
    controls_y = next((l["bbox"][1] for l in lines(pg) if "".join(s["text"] for s in l["spans"]).strip() == "3. Controls"), None)
    for l in list(lines(pg)):
        for s in l["spans"]:
            m = re.search(r"(\d+)\s*$", s["text"])
            if not m or s["bbox"][2] < 540 or s["text"].strip().startswith("Page"):
                continue
            n = int(m.group(1))
            if n >= 7 or (n == 6 and controls_y is not None and abs(l["bbox"][1] - controls_y) < 3):
                replace_span(pg, s, s["text"][:m.start(1)] + str(n + 1))
    for ln in pg.get_links():
        if controls_y is not None and abs(ln["from"].y0 - controls_y) < 6 and ln.get("page") == 5:
            ln["page"] = 6; pg.update_link(ln)
log.append("contents renumbered")

# contents: a line for the new table, under "Eye light as a power gauge". Page 2 has room for one more line at the
# bottom, so everything below the new line moves down one line (links too).
toc_page = doc[1]
# (text inserted in v1.1 extracts with odd space characters, hence the loose match)
eye_line = next(l for l in lines(toc_page) if re.match(r"\s*Eye\W+light\W+as\W+a\W+power", "".join(s["text"] for s in l["spans"])))
ref = next(l for l in lines(toc_page) if abs(l["bbox"][1] - eye_line["bbox"][1]) < 3 and l["bbox"][2] > 540)  # its leader + number
STEP = 18.6
cut = eye_line["bbox"][3] + 2
snapshot = pymupdf.open("pdf", doc.tobytes())
toc_page.add_redact_annot(pymupdf.Rect(0, cut, 612, 742), fill=False)
toc_page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_REMOVE_IF_TOUCHED)
toc_page.show_pdf_page(pymupdf.Rect(0, cut + STEP, 612, 742 + STEP), snapshot, 1, clip=pymupdf.Rect(0, cut, 612, 742))
for ln in toc_page.get_links():
    if ln["from"].y0 >= cut:
        ln["from"] = ln["from"] + (0, STEP, 0, STEP); toc_page.update_link(ln)
ts = eye_line["spans"][0]; ls = ref["spans"][-1]
tc = ts["color"]; tcol = ((tc >> 16) / 255, ((tc >> 8) & 255) / 255, (tc & 255) / 255)
base = ts["origin"][1] + STEP
title = "Eye color as an emotional state indicator"
text(toc_page, ts["origin"][0], base, title, ts["size"], tcol, name="F_toc")   # fresh font name: the page's own got remapped by the copy
x = ts["origin"][0] + width(title, ts["size"]) + 8
lead = ""
while width(lead + " .  ", ls["size"]) + x < ls["bbox"][2] - width(" 6", ls["size"]) - 2:
    lead += " .  "
text(toc_page, x, base, lead + " 6", ls["size"], tcol, name="F_toc")
toc_page.insert_link({"kind": pymupdf.LINK_GOTO, "from": pymupdf.Rect(ts["origin"][0], base - 10, 552, base + 3), "page": 5,
                      "to": pymupdf.Point(0, 0)})
log.append("contents: new line added")

# bookmarks
toc = doc.get_toc()
out = []
for lvl, title, page in toc:
    if title.startswith("Core light"):
        title = "Eye light as a power gauge"
    if title == "3. Controls":
        page = 7
    out.append([lvl, title, page])
    if title == "Eye light as a power gauge":
        out.append([2, "Eye color as an emotional state indicator", 6])
doc.set_toc(out)

# cover: version line
cover = doc[0]
for l in list(lines(cover)):
    for s in l["spans"]:
        if s["text"].startswith("Updated to reflect"):
            cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
            cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
            c = s["color"]
            text(cover, s["origin"][0], s["origin"][1], "Version 1.2  |  11 October 2026  |  Matches build v0.2.3", s["size"],
                 ((c >> 16) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255))
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.2"})
doc.save(dst, garbage=3, deflate=True)
print("\n".join(log))
