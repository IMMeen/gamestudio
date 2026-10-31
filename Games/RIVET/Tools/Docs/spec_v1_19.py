"""Design spec v1.18 -> v1.19: the orb count is back on the HUD (Matt, 2026-10-31), under the health hexagons, on its
steel plate with the hazard edge; still hidden in challenges, which hold no orbs. The rest of the play text stays hidden.
  - Cover: version 1.19, matches build v0.9.1.
  - p9 (section 9, orb economy), p24 (section 12, HUD), p36 (section 21, health), p46-47 (section 24, no text on screen).
In-place edits as spec_v1_17.py (whose reline helper this copies).
Usage: python -I spec_v1_19.py <v1.18.pdf> <v1.19.pdf>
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
                page.insert_text((x, s["origin"][1]), s["text"], fontname="S19_b" if bold else "S19_r",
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
            if re.match(r"Version\W+1\.18", s["text"]):
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.19  |  31 October 2026  |  Matches build v0.9.1", fontname="S19_v",
                                  fontfile=ARIAL, fontsize=s["size"], color=rgb(s["color"]))
                log.append("cover: version 1.19")

# ---------------- 3. the orb count is back ----------------
reline(9, "Since build v0.8.7", "Since build v0.9.1")
reline(9, "the count is not shown on screen (Matt: keep it hidden); a bay's meter is the only readout.",
       "the count shows under the health hexagons again (Matt; it was hidden in v0.8.7-v0.9.0).")
reline(24, "only the green health hexagons (top left), a boss's", "the green health hexagons and the orb count (top left), a boss's")
reline(24, "there is no level name, orb count, banner", "there is no level name, banner")
reline(36, "level name and the orb wallet.", "orb wallet (the level name is hidden).")
reline(46, "Level name and orb count (Matt: keep the count hidden)", "Level name (the orb count is back since v0.9.1)", right=290)
reline(46, "A boss's red hexagons", "The orb count under them (v0.9.1); a boss's red hexagons")
reline(47, "teach these on their own, and that players can judge a bay without seeing their orb count.",
       "teach these on their own (the orb count is back on screen since v0.9.1).")

print(chr(10).join(log))
if any(s.startswith("NOT FOUND") for s in log):
    sys.exit(1)
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.19"})
doc.save(dst, garbage=4, deflate=True)
