"""Composes a kit sheet from the per-piece renders of kit_common.export_and_sheet.
Usage: python Tools/Docs/compose_kit_sheet.py <tiles_dir> <out.png> "<title>" "<subtitle>" [cols]"""
import os, sys
from PIL import Image, ImageDraw, ImageFont
d, out, title, sub = sys.argv[1:5]; cols = int(sys.argv[5]) if len(sys.argv) > 5 else 8
F = lambda n, s: ImageFont.truetype(f"C:/Windows/Fonts/{n}", s)
fs = sorted(f for f in os.listdir(d) if f.endswith(".png"))
def key(f): return ({"Veh": 0, "St": 1, "Shop": 2, "Rub": 3}.get(f.split("_")[0], 0) if f[0].isupper() else 9, f)
fs = sorted(fs, key=key) if not any(f.startswith(("Ug_", "Stn_")) for f in fs) else fs
cell = 300; pad = 12; head = 150; rows = (len(fs) + cols - 1) // cols
W = cols * cell + pad * 2; H = head + rows * (cell + 34) + pad
im = Image.new("RGB", (W, H), (42, 46, 53)); dr = ImageDraw.Draw(im)
for x in range(0, W, 40): dr.line([(x, 0), (x, H)], fill=(48, 53, 61))
for y in range(0, H, 40): dr.line([(0, y), (W, y)], fill=(48, 53, 61))
dr.text((pad + 20, 20), title, font=F("bahnschrift.ttf", 60), fill=(245, 166, 35))
dr.text((pad + 20, 96), sub, font=F("segoeui.ttf", 22), fill=(154, 160, 166))
for i, f in enumerate(fs):
    x, y = pad + (i % cols) * cell, head + (i // cols) * (cell + 34)
    t = Image.open(os.path.join(d, f)).convert("RGBA").resize((cell - 10, cell - 10), Image.LANCZOS)
    im.paste(t, (x + 5, y), t)
    dr.text((x + 8, y + cell - 6), os.path.splitext(f)[0], font=F("consola.ttf", 16), fill=(232, 234, 237))
im.save(out); print(out, W, H, len(fs))
