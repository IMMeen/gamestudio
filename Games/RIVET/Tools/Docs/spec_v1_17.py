"""Design spec v1.16 -> v1.17: Ground Slam is jump, then Y (Matt, 2026-10-30). The F / (Y) button slams in mid-air and
fires the Static Burst anywhere else; Down no longer slams.
  - Cover: version 1.17, matches build v0.9.0.
  - p7 (section 3, Controls): Ground slam and Static burst rows added under Mute; the notes below move down.
  - p9, p36, p39: "Down in mid-air" rewritten as jump, then F / Y.
In-place edits as spec_v1_16.py (whose reline helper this reuses).
Usage: python -I spec_v1_17.py <v1.16.pdf> <v1.17.pdf>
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
                page.insert_text((x, s["origin"][1]), s["text"], fontname="S17_b" if bold else "S17_r",
                                 fontfile=ARIAL_B if bold else ARIAL, fontsize=size, color=rgb(s["color"]))
                x += FONTS[bold].text_length(s["text"], fontsize=size)
            log.append(f"p{pno}: {old!r} -> {new!r}" + (f" (type x{scale:.2f})" if scale < 1 else ""))
            return
    log.append(f"NOT FOUND p{pno}: {old!r}")




# ---------------- 2. cover ----------------
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.16", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.17  |  30 October 2026  |  Matches build v0.9.0", fontname="S17_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.17")

# ---------------- 3. section 3: two control rows under Mute ----------------
p = doc[6]
ROW, TOP = 18.2, 356.13            # the table's row pitch and the bottom rule of the Mute row
COLS = [59.0, 163.4, 296.6, 422.6]
notes = [(l["spans"][0]["origin"], "".join(norm(s["text"]) for s in l["spans"]), l["spans"][0]["size"])
         for b in p.get_text("dict")["blocks"] for l in b.get("lines", []) if TOP < l["bbox"][1] < 430]
p.add_redact_annot(pymupdf.Rect(30, TOP + 0.6, 582, 430), fill=(1, 1, 1))
p.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_REMOVE_IF_COVERED)
rows = [["Ground slam", "Jump, then F in mid-air", "A, then Y in mid-air", "-"],
        ["Static burst", "F on the ground", "Y on the ground", "-"]]
y = TOP
for k, row in enumerate(rows):
    if k % 2 == 1:   # the Mute row above is shaded, so these alternate plain, shaded
        p.draw_rect(pymupdf.Rect(L - 6, y, R_ + 6, y + ROW), color=None, fill=ROW_ALT)
    for x, c in zip(COLS, row):
        p.insert_text((x, y + 12.1), c, fontname="S17_r", fontfile=ARIAL, fontsize=8.6, color=INK)
    y += ROW
    p.draw_line((L - 6, y), (R_ + 6, y), color=RULE, width=0.4)
shift = y - TOP
for (ox, oy), t, size in notes:
    p.insert_text((ox, oy + shift), t, fontname="S17_r", fontfile=ARIAL, fontsize=size, color=INK)
log.append(f"p7: two control rows; {len(notes)} note lines moved down {shift:.1f}")

# ---------------- 4. the Slam's input elsewhere ----------------
reline(9, "Down in mid-air: Rivet dives", "Jump, then F / Y: Rivet dives")
reline(36, "Down (S / down arrow / d-pad down) in mid-air drives", "Jump, then F / (Y) in mid-air (Down no longer slams) drives")
reline(39, "Down (S / down arrow / left", "Jump, then F (Y on a", right=262)
reline(39, "stick or d-pad down) in mid-air", "controller) in mid-air", right=262)

doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.17"})
doc.save(dst, garbage=4, deflate=True)
print("\n".join(log))