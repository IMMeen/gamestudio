"""Design spec v1.4 -> v1.5 (build v0.2.6): rolls the ambience back to the synthesized wind. The text is exactly v1.3's
(the Atmosphere001 track was tried in v1.4 and dropped); only the cover's version line changes.
Usage: python -I spec_v1_5.py <v1.3.pdf> <v1.5.pdf>
"""
import re, sys, pymupdf

doc = pymupdf.open(sys.argv[1])
cover = doc[0]
for b in cover.get_text("dict")["blocks"]:
    for l in b.get("lines", []):
        for s in l["spans"]:
            if re.match(r"Version\W+1\.3", s["text"]):
                c = s["color"]
                cover.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
                cover.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
                cover.insert_text(s["origin"], "Version 1.5  |  11 October 2026  |  Matches build v0.2.6", fontname="F_v",
                                  fontfile=r"C:\Windows\Fonts\arial.ttf", fontsize=s["size"],
                                  color=(((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255))
                print("cover: v1.5")
doc.set_metadata({**doc.metadata, "subject": "RIVET Game Design Specification v1.5"})
doc.save(sys.argv[2], garbage=3, deflate=True)
