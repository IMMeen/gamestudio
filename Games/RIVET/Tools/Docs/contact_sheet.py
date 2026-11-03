"""Tiles captures into one contact sheet: contact_sheet.py <out.png> <cols> <img>... (each scaled to 640x360)."""
import sys
from PIL import Image
out, cols, files = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
W, H, G = 640, 360, 8
rows = (len(files) + cols - 1) // cols
sheet = Image.new("RGB", (cols * W + (cols + 1) * G, rows * H + (rows + 1) * G), (18, 18, 20))
for i, f in enumerate(files):
    im = Image.open(f).convert("RGB").resize((W, H), Image.LANCZOS)
    sheet.paste(im, (G + (i % cols) * (W + G), G + (i // cols) * (H + G)))
sheet.save(out)
