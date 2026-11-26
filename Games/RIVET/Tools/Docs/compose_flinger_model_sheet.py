"""Flinger model sheet v0.2 (rigged, six clips): views from the rigged model plus the key poses of each clip.
Usage: python Tools/Docs/compose_flinger_model_sheet.py <project_root> [version]  -> Docs/Flinger_Model_v0.2.png
Needs Art/Concept/src/flinger/{front,side,back34,hero,scale,game,game2}.png (Tools/Blender/build_corrupted_flinger.py) and
Art/Concept/src/flinger/poses/*.png (Tools/Blender/render_flinger_poses.py)."""
import os, sys
from PIL import Image, ImageDraw, ImageFont
root = os.path.abspath(sys.argv[1]); ver = sys.argv[2] if len(sys.argv) > 2 else "0.2"
src = os.path.join(root, "Art", "Concept", "src", "flinger"); poses = os.path.join(src, "poses")
F = lambda n, s: ImageFont.truetype(f"C:/Windows/Fonts/{n}", s)
big, h2, body, mono, lab, small = F("bahnschrift.ttf", 78), F("segoeui.ttf", 40), F("segoeui.ttf", 22), F("consola.ttf", 17), F("bahnschrift.ttf", 24), F("consola.ttf", 15)
ORANGE, WHITE, GREY = (245, 166, 35), (232, 234, 237), (154, 160, 166)
W, H = 2400, 1400
im = Image.new("RGB", (W, H), (42, 46, 53)); d = ImageDraw.Draw(im)
for x in range(0, W, 40): d.line([(x, 0), (x, H)], fill=(48, 53, 61))
for y in range(0, H, 40): d.line([(0, y), (W, y)], fill=(48, 53, 61))
ld = lambda p: Image.open(p).convert("RGBA")
def put(img, xy, size=None):
    if size: img = img.resize(size, Image.LANCZOS)
    im.paste(img, xy, img)
d.text((60, 30), "CORRUPTED ROBOT", font=big, fill=ORANGE)
d.text((60, 130), f"Flinger  ·  model sheet v{ver}  (rigged, six clips)", font=h2, fill=WHITE)
for i, t in enumerate(["Concept v0.1 approved by Matt (2026-11-09), built as a skinned", "model: 5,100 vertices, 9,750 triangles, one baked albedo and a",
                       "separate eye material the game drives. Stands 1.07 u to the", "top of the head (105 px), 1.6 u with the arm up.", "Same Blender geometry as the concept sheet."]):
    d.text((60, 190 + i * 28), t, font=body, fill=GREY)
x = 800
d.text((x, 40), "FRONT  ·  SIDE (orthographic)  ·  3/4 BACK", font=lab, fill=ORANGE)
for n, cap in (("front", "FRONT"), ("side", "SIDE (faces left)"), ("back34", "3/4 BACK (hopper)")):
    put(ld(os.path.join(src, n + ".png")), (x, 70), (340, 340)); d.text((x + 170 - d.textlength(cap, font=lab) / 2, 410), cap, font=lab, fill=WHITE); x += 350
put(ld(os.path.join(src, "hero.png")), (40, 290), (560, 672)); d.text((230, 945), "HERO VIEW  ·  3/4 front", font=lab, fill=GREY)
# scale and gameplay size
d.rectangle([640, 450, 1320, 960], outline=(60, 65, 74)); d.text((655, 460), "SCALE  ·  next to Rivet (0.36 u)", font=lab, fill=ORANGE)
put(ld(os.path.join(src, "scale.png")), (650, 500), (660, 377))
d.text((655, 890), "Rivet 0.36 u, Scamper 0.50 u,", font=body, fill=GREY); d.text((655, 918), "Flinger 1.07 u, Heavy Loader 1.45 u.", font=body, fill=GREY)
d.text((1350, 460), "GAMEPLAY SIZE  ·  1x, 2x", font=lab, fill=ORANGE)
put(ld(os.path.join(src, "game.png")), (1350, 500)); put(ld(os.path.join(src, "game2.png")), (1570, 500))
# clips table
d.text((1950, 40), "CLIPS  (30 fps, Root never moves)", font=lab, fill=ORANGE)
rows = [("Flinger_Idle", "loop 3.0 s", "arm ready, head scans"), ("Flinger_Roll", "loop 2.0 s", "37.7 px/s, lugs scroll"), ("Flinger_Windup", "once 1.0 s", "= sim FLINGER_WINDUP"),
        ("Flinger_Throw", "once 0.97 s", "release at 0.35 s, recoil"), ("Flinger_Reload", "once 1.7 s", "dip, scoop, raise"), ("Flinger_Disabled", "loop 1.0 s", "slumped, wrecked")]
for i, (a, b, c) in enumerate(rows):
    d.text((1950, 85 + i * 50), a, font=F("consola.ttf", 19), fill=WHITE); d.text((2150, 85 + i * 50), b, font=small, fill=ORANGE); d.text((1950, 108 + i * 50), c, font=small, fill=GREY)
d.text((1950, 400), "RIG  ·  18 bones", font=lab, fill=ORANGE)
for i, t in enumerate(["Root > Chassis > 6 wheels (spin), 2 treads", "Turret > Head, SlingUpper > SlingFore > Scoop", "      > Rubble (scaled away on release)", "Turret > ArmL > Claw"]):
    d.text((1950, 440 + i * 24), t, font=small, fill=GREY)
# pose strips
def crop(p):
    a = ld(p); bb = a.getbbox(); return a.crop((bb[0] - 6, max(0, bb[1] - 6), bb[2] + 6, bb[3] + 6)) if bb else a
strips = [("WINDUP", [("Flinger_Windup", f) for f in (0, 15, 29)]), ("THROW", [("Flinger_Throw", f) for f in (0, 6, 10, 12, 18, 28)]),
          ("RELOAD", [("Flinger_Reload", f) for f in (0, 14, 26, 40, 50)])]
y0 = 1020
cw = 150; x = 40
for name, items in strips:
    d.text((x, y0 - 28), name, font=lab, fill=ORANGE)
    for (c, f) in items:
        a = ld(os.path.join(poses, f"{c}_{f:02d}.png")).resize((300, 300), Image.LANCZOS).crop((45, 0, 255, 262))
        im.paste(a, (x, y0), a); d.text((x + 4, y0 + 246), f"{f / 30:.2f}s", font=small, fill=GREY); x += 150
    x += 24
d.text((60, H - 36), "Rigged from Tools/Blender/build_flinger_rig.py, poses by render_flinger_poses.py, composed by compose_flinger_model_sheet.py.", font=small, fill=(111, 118, 126))
out = os.path.join(root, "Docs", f"Flinger_Model_v{ver}.png"); im.save(out); print(out)
