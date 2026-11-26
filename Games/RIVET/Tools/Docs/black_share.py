"""Prints the share of each capture that is true black (Rec. 709 luma under 8/255), HUD corner excluded.
Usage: python black_share.py <img>..."""
import sys
from PIL import Image
for f in sys.argv[1:]:
    im = Image.open(f).convert("RGB")
    w, h = im.size
    px = [p for i, p in enumerate(im.getdata()) if not (i % w < 180 and i // w < 110)]
    dark = sum(1 for r, g, b in px if 0.2126 * r + 0.7152 * g + 0.0722 * b < 8)
    print(f"{f}: {100 * dark / len(px):.1f}% true black")
