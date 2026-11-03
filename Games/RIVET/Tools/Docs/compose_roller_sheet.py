"""Composes the Roller model sheet from build_roller.py's renders, with a gameplay-distance crop of the current Level 3
Roller next to the new model at the same scale. Usage: python compose_roller_sheet.py <render_dir> <level3_capture> <out.png>"""
import os
import sys
import textwrap

from PIL import Image, ImageDraw, ImageFont

src, game, out = sys.argv[1], sys.argv[2], sys.argv[3]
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


W = 2400
sheet = Image.new("RGB", (W, 2100), BG)
d = ImageDraw.Draw(sheet)
d.text((40, 30), "THE ROLLER", font=font(64, True), fill=AMBER)
d.text((40, 110), "Model sheet v0.5 · the Blender model (Tools/Blender/build_roller.py) · approved by Matt 2026-11-03, the sigil removed", font=font(28), fill=DIM)
intro = ("Same footprint as in play (55 px tall, 75 px long, the beam 30 px up, single-jumpable). Weight: a lower, wider stance, "
         "an armoured ceramic skirt with a raised plate, bolts, chevrons and the DS-07 stencil over chunky treaded wheels with bolted "
         "hubs, suspension arms and shocks, a sooty graphite undercarriage, and the dome bolted into a collar ring. Panel breakup: "
         "plate seams, a bolt ring, an access hatch, rear vents, the SEC stencil (on both flanks), dust on the crown "
         "(the eye-in-hexagon sigil removed: Matt). Menace: twin barrels with heat-sink fins, slotted muzzle shrouds and scorched lips that glow through the 0.6 s "
         "charge, the lens deep-set under a graphite visor brow, a red status LED on the antenna. The lens light is small and ahead of "
         "the lens, so less pink spills on the shell.")
for k, line in enumerate(textwrap.wrap(intro, 190)):
    d.text((40, 160 + k * 32), line, font=font(22), fill=DIM)
y = 400
sheet.paste(img("rl_side.png", (1000, 800)), (40, y)); d.text((40, y + 810), "SIDE, AS SEEN IN PLAY", font=font(22, True), fill=INK)
sheet.paste(img("rl_q34.png", (750, 600)), (1080, y)); d.text((1080, y + 610), "3/4", font=font(22, True), fill=INK)
sheet.paste(img("rl_front.png", (500, 500)), (1850, y)); d.text((1850, y + 510), "FRONT", font=font(22, True), fill=INK)
sheet.paste(img("rl_charge.png", (500, 500)), (1850, y + 560)); d.text((1850, y + 1070), "CHARGING", font=font(22, True), fill=INK)
y = 1300
d.text((40, y), "AT GAMEPLAY DISTANCE (3x crops, roughly matched scale)", font=font(30, True), fill=AMBER)
g = Image.open(game).convert("RGB").crop((690, 470, 950, 610)).resize((780, 420), Image.LANCZOS)
n = Image.open(os.path.join(src, "rl_gameplay.png")).convert("RGB").crop((430, 470, 690, 610)).resize((780, 420), Image.LANCZOS)
sheet.paste(g, (40, y + 50)); d.text((40, y + 480), "Now: the Level 3 test shell (primitives)", font=font(22, True), fill=INK)
sheet.paste(n, (860, y + 50)); d.text((860, y + 480), "v0.5 model (Blender render, studio light)", font=font(22, True), fill=INK)
notes = ("Separate parts for the game: RL_Body, RL_WheelF / RL_WheelB (spin), RL_Dome (caves when slammed), RL_Lens, RL_Emitters, "
         "RL_EmitterGlow (the charge). SEC and DS-07 are on their own material (RL_Stencil), on both flanks: the game turns the Roller "
         "round to face left rather than mirroring it, so they always read the right way. In the game since build notes 2026-11-03.")
for k, line in enumerate(textwrap.wrap(notes, 190)):
    d.text((40, y + 530 + k * 32), line, font=font(22), fill=DIM)
sheet = sheet.crop((0, 0, W, y + 620))
sheet.save(out)
print("wrote", out)
