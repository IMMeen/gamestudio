"""Prints every line of a PDF matching a regex, with page and position. Usage: python -I spec_grep.py <pdf> <regex>"""
import re, sys, pymupdf

sys.stdout.reconfigure(encoding="utf-8", errors="replace")
doc = pymupdf.open(sys.argv[1])
pat = re.compile(sys.argv[2], re.I)
for i, page in enumerate(doc):
    for b in page.get_text("dict")["blocks"]:
        for l in b.get("lines", []):
            t = "".join(s["text"] for s in l["spans"])
            if pat.search(t):
                print(f"p{i + 1} y={l['bbox'][1]:.0f} x={l['bbox'][0]:.0f}: {t}")
