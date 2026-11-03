"""Composes The Watcher concept v0.5 sheet from build_watcher_ceramic.py's wc5_* renders: one row per vein colour
(magenta, green), each with front, 3/4 and the view through the game camera in the Level 5 fight; then the side and
the eye close-up. Usage: python compose_watcher_v05.py <render_dir> <out.png>"""
import os
import sys
import textwrap

from PIL import Image, ImageDraw, ImageFont

src, out = sys.argv[1], sys.argv[2]
BG, INK, DIM, AMBER = (22, 23, 26), (226, 222, 214), (150, 146, 140), (240, 170, 60)


def font(size, bold=False):
    for name in (("segoeuib.ttf", "arialbd.ttf") if bold else ("segoeui.ttf", "arial.ttf")):
        try:
            return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), size)
        except OSError:
            pass
    return ImageFont.load_default()


def img(name, size):
    return Image.open(os.path.join(src, name)).convert("RGB").resize(size, Image.LANCZOS)


W = 2760
sheet = Image.new("RGB", (W, 2700), BG)
d = ImageDraw.Draw(sheet)
d.text((40, 30), "THE WATCHER", font=font(64, True), fill=AMBER)
d.text((40, 110), "Model sheet · concept v0.5 · Matt's v0.4 notes: one body, and LED veins · for approval", font=font(28), fill=DIM)
intro = ("The ring housing is gone: the mantle's profile now runs on down through the eye section and closes under it, the "
         "cross-section flattening from an ellipse to a superellipse so the eye sits flush in one continuous ceramic body. "
         "Circuit-like LED veins run from the eye up and across the body: a graphite channel with the emissive line in it, "
         "brightest at the eye and fading toward the top (the game pulses them slowly). The ceramic is a shade darker. "
         "Two vein colours to choose from below. Green is Rivet's purpose colour and the teleporter's, so it may muddy that read.")
for k, line in enumerate(textwrap.wrap(intro, 200)):
    d.text((40, 160 + k * 32), line, font=font(22), fill=DIM)
y = 310
for col, label in (("magenta", "MAGENTA VEINS (#F03CA0, the Watcher's colour)"), ("green", "GREEN VEINS (for comparison)")):
    d.text((40, y), label, font=font(30, True), fill=AMBER)
    y += 48
    sheet.paste(img(f"wc5_front_{col}.png", (600, 800)), (40, y))
    sheet.paste(img(f"wc5_q34_{col}.png", (600, 800)), (660, y))
    sheet.paste(img(f"wc5_gameplay_{col}.png", (1420, 799)), (1280, y))
    for x, t in ((40, "FRONT"), (660, "3/4 FRONT"), (1280, "IN THE FIGHT, THROUGH THE GAME CAMERA (the mantle is above the frame)")):
        d.text((x, y + 808), t, font=font(22, True), fill=INK)
    y += 860
d.text((40, y), "SIDE AND EYE", font=font(30, True), fill=AMBER)
y += 48
sheet.paste(img("wc5_side.png", (330, 440)), (40, y))
sheet.paste(img("wc5_eye.png", (440, 440)), (400, y))
notes = ("Unchanged from v0.4: the 8-blade iris (open / charging / pinpoint), the ring-chain tentacles in white ceramic with brass "
         "bands and glowing weak-point joints, and the three damage states (see TheWatcher_Concept_v0.4.png). The W-0 stencil is "
         "still on its own material (the no-text question is open). Render only: nothing is in the game until approved.")
for k, line in enumerate(textwrap.wrap(notes, 110)):
    d.text((880, y + 20 + k * 32), line, font=font(22), fill=DIM)
sheet = sheet.crop((0, 0, W, y + 470))
sheet.save(out)
print("wrote", out)
