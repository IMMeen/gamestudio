"""Composes the Flinger concept sheet from the views rendered by Tools/Blender/build_corrupted_flinger.py.
Usage: python Tools/Docs/compose_flinger_concept.py <project_root> [version]   -> Docs/Flinger_Concept_v0.1.png"""
import os, sys
from PIL import Image, ImageDraw, ImageFont
root = os.path.abspath(sys.argv[1]); ver = sys.argv[2] if len(sys.argv) > 2 else "0.1"
src = os.path.join(root, "Art", "Concept", "src", "flinger")
F = lambda n, s: ImageFont.truetype(f"C:/Windows/Fonts/{n}", s)
big, h2, body, mono, lab = F("bahnschrift.ttf", 78), F("segoeui.ttf", 40), F("segoeui.ttf", 22), F("consola.ttf", 20), F("bahnschrift.ttf", 24)
ORANGE, WHITE, GREY = (245, 166, 35), (232, 234, 237), (154, 160, 166)
W, H = 2400, 1400
im = Image.new("RGB", (W, H), (42, 46, 53)); d = ImageDraw.Draw(im)
for x in range(0, W, 40): d.line([(x, 0), (x, H)], fill=(48, 53, 61))
for y in range(0, H, 40): d.line([(0, y), (W, y)], fill=(48, 53, 61))
ld = lambda n: Image.open(os.path.join(src, n + ".png")).convert("RGBA")
def put(img, xy, size=None):
    if size: img = img.resize(size, Image.LANCZOS)
    im.paste(img, xy, img)
d.text((60, 30), "CORRUPTED ROBOT", font=big, fill=ORANGE)
d.text((60, 130), f"Flinger  ·  concept for review v{ver}  (blockout, not rigged)", font=h2, fill=WHITE)
for i, t in enumerate(["A heavy tracked artillery robot: it scoops rubble",
                       "from the hopper on its back and hurls it with a long",
                       "hydraulic sling arm, lobbing chunks over the nose at",
                       "RIVET. A hit costs half a hexagon (the rule already in",
                       "the game). Same family as the Scamper and Heavy Loader:",
                       "oxide-red plate, one sensor eye, hazard yellow, copper.",
                       "Proposal only: there was no brief."]):
    d.text((60, 190 + i * 30), t, font=body, fill=GREY)
d.text((880, 40), "FRONT  ·  SIDE (orthographic, same scale)  ·  3/4 BACK", font=lab, fill=ORANGE)
x = 880
for n, cap in (("front", "FRONT"), ("side", "SIDE (faces left)"), ("back34", "3/4 BACK (hopper)")):
    put(ld(n), (x, 70), (360, 360)); d.text((x + 180 - d.textlength(cap, font=lab) / 2, 440), cap, font=lab, fill=WHITE); x += 370
put(ld("hero"), (40, 300), (680, 816)); d.text((300, 1130), "HERO VIEW  ·  3/4 front", font=lab, fill=GREY)
d.rectangle([770, 540, 1970, 1330], outline=(60, 65, 74)); d.text((790, 555), "SCALE  ·  next to Rivet (0.36 u)", font=lab, fill=ORANGE)
sc = ld("scale"); put(sc, (800, 600), (1160, 663))
d.text((790, 1290), "Body 1.05 u to the top of the head (105 game px); sling arm raised to about 1.75 u. Loader 1.45 u, Scamper 0.50 u.", font=body, fill=GREY)
# notes
d.text((1990, 40), "DESIGN NOTES", font=lab, fill=ORANGE)
notes = [("Body", "1.05 u (105 px), arm 1.75 u"), ("Footprint", "0.96 u wide, 1.1 u long"), ("Drive", "twin tracks, 3 road wheels each"),
         ("Weapon", "sling arm + scoop, rubble chunk"), ("Ammo", "hopper on the back"), ("Damage", "rubble: half a hexagon"),
         ("Left arm", "short clamp, braces to fire"), ("Eye", "one sensor, Scamper family"), ("Rig plan", "~12 bones, sling arm in 3")]
for i, (a, b) in enumerate(notes):
    d.text((1990, 85 + i * 28), a + ":", font=F("segoeui.ttf", 18), fill=WHITE); d.text((2090, 87 + i * 28), b, font=F("consola.ttf", 14), fill=GREY)
d.text((1990, 360), "PALETTE", font=lab, fill=ORANGE)
sw = [("Oxide red plate", "#7A2E1C"), ("Rust bloom", "#B4582A"), ("Service plate", "#5A4A40"), ("Hazard yellow", "#C9952F"),
      ("Frame / joints", "#2C2F33"), ("Piston steel", "#B7BCC2"), ("Rubble", "#6D6A66"), ("Eye", "#C9DA55")]
for i, (n, c) in enumerate(sw):
    cx, cy = 1990 + (i % 2) * 200, 405 + (i // 2) * 48
    d.rectangle([cx, cy, cx + 30, cy + 30], fill=c); d.text((cx + 40, cy + 2), n, font=F("segoeui.ttf", 18), fill=WHITE)
d.text((1990, 640), "GAMEPLAY SIZE  ·  1x, 2x", font=lab, fill=ORANGE)
g1, g2 = ld("game"), ld("game2")
panel = Image.new("RGB", (400, 640), (35, 38, 44)); im.paste(panel, (1990, 685))
put(g1, (2000, 700)); put(g2, (1990, 880)); d.text((2000, 1330), "", font=body)
d.text((2210, 740), "1x (100 px per unit)", font=F("consola.ttf", 14), fill=GREY); d.text((2210, 800), "2x (below)", font=F("consola.ttf", 14), fill=GREY)
d.text((60, H - 36), "Blockout from Tools/Blender/build_corrupted_flinger.py, composed by Tools/Docs/compose_flinger_concept.py. For sign-off: not rigged, not in the game.", font=F("consola.ttf", 17), fill=(111, 118, 126))
out = os.path.join(root, "Docs", f"Flinger_Concept_v{ver}.png"); im.save(out); print(out)
