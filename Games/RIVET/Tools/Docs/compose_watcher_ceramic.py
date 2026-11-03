"""Composes The Watcher model sheet, concept v0.4 (the rebuild to concept v0.2), from build_watcher_ceramic.py's renders.
Usage: python compose_watcher_ceramic.py <render_dir> <out.png>"""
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


W = 2700
sheet = Image.new("RGB", (W, 2390), BG)
d = ImageDraw.Draw(sheet)
d.text((40, 30), "THE WATCHER", font=font(64, True), fill=AMBER)
d.text((40, 110), "Model sheet · concept v0.4 · the rebuild to concept v0.2 (Deep Storage art pass, Phase 1 item 4) · for approval", font=font(28), fill=DIM)
intro = ("A ceramic shark-fin mantle with its W-0 stencil, hexagon emblem and crack, and the hazard band at its foot. Below it, "
         "the bolted ring housing round the 1.45 u eye, with an 8-blade mechanical iris that closes to a pinpoint on the Eye "
         "Blast tell, and four side lenses. Six ring-chain tentacles in white ceramic over a visible cable core, with a brass "
         "contact band every 4th ring, a glowing weak-point joint 60% down (the Slam target; it pulses while pinned) and "
         "electrode tips. It hangs from four cable bundles. Ball = Rivet (0.36 m); the floor is the arena's, 4 u under the eye.")
for k, line in enumerate(textwrap.wrap(intro, 190)):
    d.text((40, 160 + k * 32), line, font=font(22), fill=DIM)
y = 300
for i, (name, label) in enumerate((("wc_front", "FRONT"), ("wc_q34", "3/4 FRONT"), ("wc_side", "SIDE"))):
    im = Image.open(os.path.join(src, name + ".png")).convert("RGB").resize((860, 1147), Image.LANCZOS)
    x = 40 + i * 880
    sheet.paste(im, (x, y))
    d.text((x + 430 - 60, y + 1157), label, font=font(26, True), fill=INK)
y = 300 + 1147 + 60
d.text((40, y), "THE IRIS", font=font(34, True), fill=AMBER)
d.text((1350, y), "DAMAGE STATES", font=font(34, True), fill=AMBER)
y += 56
for i, (name, label) in enumerate((("wc_iris_open", "Watching: open"), ("wc_iris_charge", "Charging: closing"), ("wc_iris_closed", "Eye Blast tell: pinpoint"))):
    im = Image.open(os.path.join(src, name + ".png")).convert("RGB").resize((420, 420), Image.LANCZOS)
    x = 40 + i * 430
    sheet.paste(im, (x, y + 100))
    d.text((x, y + 530), label, font=font(22, True), fill=INK)
for i, label in enumerate(("After 2 tentacles: cracked mantle, sparking stump, a dead side lens",
                           "After 4: iris flickers, a snapped cable swings (smoke in game)",
                           "Final: the eye cracks")):
    im = Image.open(os.path.join(src, f"wc_damage{i + 1}.png")).convert("RGB").resize((420, 560), Image.LANCZOS)
    x = 1350 + i * 440
    sheet.paste(im, (x, y))
    for k, line in enumerate(textwrap.wrap(label, 34)):
        d.text((x, y + 570 + k * 28), line, font=font(20, True), fill=INK)
notes = ("In game (after approval): one script-built hull exported to Resources/RivetWatcher; the iris blades and the side lenses "
         "are separate parts the game drives; idle life is a 3-5 s body sway with the tentacles out of phase; a magenta point light "
         "on the eye follows the iris (dim open, flaring as it closes). The tentacles keep the gameplay contract (WatcherVisuals.Lay); "
         "only their look changes. Open question: is the W-0 stencil allowed (no on-screen text)? It is its own material, so it can be dropped.")
for k, line in enumerate(textwrap.wrap(notes, 200)):
    d.text((40, 2250 + k * 30), line, font=font(21), fill=DIM)
sheet.save(out)
print("wrote", out)
