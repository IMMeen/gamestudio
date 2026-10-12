"""Lists text lines (bbox, size, text) on given pages, and renders them. Usage: python -I spec_lines.py <pdf> <outdir> <page> [page...]"""
import sys, os, pymupdf

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
doc = pymupdf.open(sys.argv[1])
for pn in map(int, sys.argv[3:]):
    page = doc[pn - 1]
    page.get_pixmap(dpi=90).save(os.path.join(sys.argv[2], f"lines_p{pn}.png"))
    print(f"=== page {pn}  images:", [(i[0], round(page.get_image_bbox(i).y0)) for i in page.get_images(full=True)])
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            t = "".join(s["text"] for s in l["spans"])
            x0, y0, x1, y1 = l["bbox"]
            print(f"{x0:.0f},{y0:.0f},{x1:.0f},{y1:.0f} [{l['spans'][0]['size']:.1f}] {t}")
