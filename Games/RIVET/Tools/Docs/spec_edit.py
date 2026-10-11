"""Updates the Rivet descriptions in the design spec for concept v3 (flush steel face plate, band to the lens ring,
blue eye with a matching antenna light; eye colour shows state). Edits text in place, keeping the layout.
Usage: python -I spec_edit.py <in.pdf> <out.pdf>"""
import sys, pymupdf

src, dst = sys.argv[1], sys.argv[2]
doc = pymupdf.open(src)
APOS = "’"

# (page, old substring, new substring): replaced inside the one text span that contains it
SPAN_EDITS = [
    (2, "Core light as a power gauge", "Eye light as a power gauge"),
    (4, f"Rivet{APOS}s own core and", f"Rivet{APOS}s own eye and"),
    (4, f"Rivet{APOS}s core turns green", f"Rivet{APOS}s eye turns green"),
    (6, "Core light as a power gauge", "Eye light as a power gauge"),
    (6, "Core behaviour", "Eye behaviour"),
    (6, "a dim amber ember", "a dim blue ember"),
    (6, "with a warm halo", "with a blue halo"),
    (6, "follows the core:", "follows the eye:"),
    (18, f"Rivet{APOS}s core flickers and glows amber.", f"Rivet{APOS}s eye flickers and glows blue."),
    (19, f"Rivet{APOS}s core flickers, then flares green", f"Rivet{APOS}s eye flickers, then flares green"),
    (19, f"Rivet{APOS}s core flared green.", f"Rivet{APOS}s eye flared green."),
    (23, f"Rivet{APOS}s amber,", f"Rivet{APOS}s blue,"),
    (23, "(radius follows its core)", "(radius follows its eye)"),
]

INTRO = ("Rivet is an original design: a steel ball-bearing droid 36 px across (radius 18). Its brushed-steel shell rolls, "
         "carrying a chipped yellow-and-black hazard band. A flush steel face plate stays upright and carries the band to a "
         "blue-glowing lens with eyelid shutters for expressions. A bent antenna" + APOS + "s light always matches the eye, "
         "whose colour shows Rivet" + APOS + "s state (see the model sheet).")

# Arial matches Helvetica's metrics and, unlike the built-in base-14 fonts, has the curly apostrophe the spec uses
FONTS = {"F_reg": r"C:\Windows\Fonts\arial.ttf", "F_bold": r"C:\Windows\Fonts\arialbd.ttf",
         "F_ital": r"C:\Windows\Fonts\ariali.ttf", "F_bi": r"C:\Windows\Fonts\arialbi.ttf"}


def base14(fontname):
    bold = "Bold" in fontname
    ital = "Oblique" in fontname or "Italic" in fontname
    return {(False, False): "F_reg", (True, False): "F_bold", (False, True): "F_ital", (True, True): "F_bi"}[(bold, ital)]


def rgb(c):
    return ((c >> 16) & 255) / 255, ((c >> 8) & 255) / 255, (c & 255) / 255


def spans(page):
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            for s in l["spans"]:
                yield l, s


done = []
for pno, old, new in SPAN_EDITS:
    page = doc[pno - 1]
    hit = next(((l, s) for l, s in spans(page) if old in s["text"]), None)
    if not hit:
        print(f"NOT FOUND p{pno}: {old}"); continue
    l, s = hit
    text = s["text"].replace(old, new)
    page.add_redact_annot(pymupdf.Rect(s["bbox"]), fill=False)
    page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE,
                          text=pymupdf.PDF_REDACT_TEXT_REMOVE)
    fn = base14(s["font"])
    page.insert_text(s["origin"], text, fontname=fn, fontfile=FONTS[fn], fontsize=s["size"], color=rgb(s["color"]))
    done.append(f"p{pno}: {new}")

# section 2 intro: the old three-line paragraph becomes four slightly tighter lines in the same space
page = doc[5]
lines = [l for b in page.get_text("dict")["blocks"] for l in b.get("lines", [])]
first = next(l for l in lines if "".join(s["text"] for s in l["spans"]).startswith("Rivet is an original design"))
para = [l for l in lines if first["bbox"][1] - 1 <= l["bbox"][1] <= first["bbox"][1] + 40 and l["bbox"][0] < 100]
s0 = first["spans"][0]
box = pymupdf.Rect(first["bbox"][0], first["bbox"][1], 612 - first["bbox"][0], first["bbox"][1] + 50)
for l in para:
    page.add_redact_annot(pymupdf.Rect(l["bbox"]), fill=False)
page.apply_redactions(images=pymupdf.PDF_REDACT_IMAGE_NONE, graphics=pymupdf.PDF_REDACT_LINE_ART_NONE)
for size in (s0["size"], 9.4, 9.2, 9.0):
    shape = page.new_shape()
    left = shape.insert_textbox(box, INTRO, fontname="F_reg", fontfile=FONTS["F_reg"], fontsize=size, color=rgb(s0["color"]), lineheight=1.2)
    if left >= 0:
        shape.commit(); break
scale = size / s0["size"]
done.append(f"p6 intro: replaced {len(para)} lines, scale {scale:.2f}")

# stills of the old prototype Rivet replaced with frames from the Unity cutscenes (and a rooftop frame on the cover)
import os
CUTS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "cuts")
IMAGES = {3: "cover.png", 142: "cut_Intro_0.png", 143: "cut_Intro_1.png", 144: "cut_Intro_2.png", 145: "cut_Intro_3.png",
          147: "cut_Rooftop_0.png", 148: "cut_Rooftop_1.png", 149: "cut_Rooftop_2.png"}
for xref, name in IMAGES.items():
    page = next(p for p in doc if any(img[0] == xref for img in p.get_images()))
    page.replace_image(xref, filename=os.path.join(CUTS, name))
    done.append(f"image {xref} -> {name} (p{page.number + 1})")

doc.save(dst, garbage=3, deflate=True)
print("\n".join(done))
