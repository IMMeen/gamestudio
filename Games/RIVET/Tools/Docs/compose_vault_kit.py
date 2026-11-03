"""Composes the Deep Storage vault kit sheet from render_vault_kit.py's renders.
Usage: python compose_vault_kit.py <render_dir> <out.png> <version>"""
import os
import sys

from PIL import Image, ImageDraw, ImageFont

src, out, ver = sys.argv[1], sys.argv[2], sys.argv[3]
PIECES = [("VaultPanel_A", "Panel A"), ("VaultPanel_B", "Panel B"), ("VaultPanel_Cracked", "Cracked"),
          ("VaultPanel_Cracked2", "Cracked 2"), ("VaultPanel_Open", "Open"), ("VaultSocket", "Socket"),
          ("VaultPanel_Fallen", "Fallen"), ("VaultColumn", "Column"), ("VaultColumnLamp", "Column + lamp")]
W = 2400
BG, INK, DIM, AMBER = (22, 23, 26), (226, 222, 214), (150, 146, 140), (240, 170, 60)


def font(size, bold=False):
    for name in (("segoeuib.ttf", "arialbd.ttf") if bold else ("segoeui.ttf", "arial.ttf")):
        try:
            return ImageFont.truetype(os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", name), size)
        except OSError:
            pass
    return ImageFont.load_default()


wall = Image.open(os.path.join(src, "WallSection.png")).convert("RGB").resize((W - 80, (W - 80) * 9 // 16), Image.LANCZOS)
cell = (W - 80 - 8 * 20) // 9
sheet = Image.new("RGB", (W, 150 + wall.height + 60 + 2 * cell + 120 + 90), BG)
d = ImageDraw.Draw(sheet)
d.text((40, 30), "DEEP STORAGE VAULT KIT", font=font(56, True), fill=AMBER)
d.text((40, 98), f"Act One art pass, Phase 1 item 2 · hex panels and the column member · v{ver} · for approval", font=font(26), fill=DIM)
sheet.paste(wall, (40, 150))
y = 150 + wall.height + 40
for i, (name, label) in enumerate(PIECES):
    x = 40 + i * (cell + 20)
    for k, view in enumerate(("front", "34")):
        im = Image.open(os.path.join(src, f"{name}_{view}.png")).convert("RGB").resize((cell, cell), Image.LANCZOS)
        sheet.paste(im, (x, y + k * (cell + 10)))
    d.text((x, y + 2 * cell + 24), label, font=font(24, True), fill=INK)
notes = ("Pointy-top hexagons (circumradius 1, scaled to the wall cell); frame 7-9 cm deep with 3 cm bevels, recessed or raised plates, "
         "ribs, boss, bolts. Dust (Vault_Dust) on every upward ledge; soot above lamps is a soft decal in game. "
         "Level 1 mix: ~1 in 12 cracked, 1 in 30 open, 3.5% sockets. Column every 6-8 m, the emergency lamp in its cage. "
         "Ball = Rivet (0.36 m).")
import textwrap
for k, line in enumerate(textwrap.wrap(notes, 190)):
    d.text((40, y + 2 * cell + 70 + k * 32), line, font=font(22), fill=DIM)
sheet.save(out)
print("wrote", out)
