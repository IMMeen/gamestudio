"""Builds the City Flow Review page (HTML, images embedded) from Docs/Reviews/City_Flow_Review_v1.md and the strip diagrams.
Usage: python Tools/Docs/build_flow_page.py <project_root> -> Docs/Reviews/City_Flow_v1/city_flow_review.html"""
import base64, html, io, os, re, sys
from PIL import Image
root = os.path.abspath(sys.argv[1]); R = os.path.join(root, "Docs", "Reviews")
md = open(os.path.join(R, "City_Flow_Review_v1.md"), encoding="utf-8").read().split("\n")
def img(path, w=1500):
    im = Image.open(path).convert("RGB")
    if im.width > w: im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
    b = io.BytesIO(); im.save(b, "JPEG", quality=85); return base64.b64encode(b.getvalue()).decode()
def inline(t):
    t = html.escape(t)
    t = re.sub(r"\*\*(.+?)\*\*", r"<b>\1</b>", t); t = re.sub(r"\*(.+?)\*", r"<i>\1</i>", t); t = re.sub(r"`(.+?)`", r"<code>\1</code>", t)
    return t
out = []; i = 0; in_ul = False; in_ol = False
def close():
    global in_ul, in_ol
    if in_ul: out.append("</ul>"); in_ul = False
    if in_ol: out.append("</ol>"); in_ol = False
while i < len(md):
    ln = md[i]
    if ln.startswith("# "): close(); title = ln[2:]; out.append(f"<h1>{inline(title)}</h1>")
    elif ln.startswith("## "): close(); out.append(f"<h2>{inline(ln[3:])}</h2>")
    elif ln.startswith("|") and i + 1 < len(md) and re.match(r"^\|[\s\-|]+\|$", md[i + 1]):
        close(); head = [c.strip() for c in ln.strip("|").split("|")]; i += 2; rows = []
        while i < len(md) and md[i].startswith("|"): rows.append([c.strip() for c in md[i].strip("|").split("|")]); i += 1
        out.append('<div class="tw"><table><thead><tr>' + "".join(f"<th>{inline(h)}</th>" for h in head) + "</tr></thead><tbody>" + "".join("<tr>" + "".join(f"<td>{inline(c)}</td>" for c in r) + "</tr>" for r in rows) + "</tbody></table></div>")
        continue
    elif re.match(r"^- ", ln):
        if not in_ul: close(); out.append("<ul>"); in_ul = True
        out.append(f"<li>{inline(ln[2:])}</li>")
    elif re.match(r"^\d+\. ", ln):
        if not in_ol: close(); out.append("<ol>"); in_ol = True
        out.append(f"<li>{inline(re.sub(r'^\d+\. ', '', ln))}</li>")
    elif ln.strip() == "": close()
    else: close(); out.append(f"<p>{inline(ln)}</p>")
    i += 1
close()
body = "\n".join(out)
figs = ""
levels_after = [int(x) for x in os.environ.get("RETUNE_LEVELS", "").split(",") if x]
before = ""
for lv in levels_after:
    pb = os.path.join(R, "City_Flow_v1", f"L{lv}_strip.png"); pa = os.path.join(R, "City_Flow_v2", f"L{lv}_strip.png")
    if os.path.exists(pb) and os.path.exists(pa):
        before += f'<h3>Level {lv}: before</h3><figure><img alt="before" src="data:image/jpeg;base64,{img(pb)}"></figure><h3>Level {lv}: after</h3><figure><img alt="after" src="data:image/jpeg;base64,{img(pa)}"></figure>' + chr(10)
        for cap in sorted(f for f in os.listdir(os.path.join(R, "City_Flow_v2")) if f.startswith(f"L{lv}") and f.endswith("_after.png")):
            before += f'<figure><img alt="{cap}" src="data:image/jpeg;base64,{img(os.path.join(R, "City_Flow_v2", cap), 960)}"><figcaption>{cap[:-4]}</figcaption></figure>' + chr(10)

for lv in range(27, 42):
    p = os.path.join(R, "City_Flow_v1", f"L{lv}_strip.png")
    if os.path.exists(p): figs += f'<figure><img alt="Level {lv} strip" src="data:image/jpeg;base64,{img(p)}"><figcaption>Level {lv}</figcaption></figure>\n'
legend = ('<p class="legend">Strip diagrams (one per level, x to scale): the blue line is the rolling line (Rivet\'s centre); orbs are coloured by what collecting them takes '
          '(<b style="color:#5ddc78">green</b> roll through, <b style="color:#f5c83c">yellow</b> a single-jump hop, <b style="color:#f08232">orange</b> a double jump, <b style="color:#eb4646">red</b> glide or another route) and labelled with their height above the rolling centre in px '
          '(an orb is collected by rolling only when this is 28 or less). Boxes are Scamper packs (S + count), Lookouts (LK), Climber packs (C), Flingers (FL) and the Mega Loader; brown blocks are wrecks; the red bar marks a stretch of 700 px or more with nothing to do.</p>')
page = f'''<title>RIVET City Flow Review</title>
<meta name="claude:viewport-fit-sides" content="cover">
<style>
:root{{--bg:#f1f2f3;--fg:#1d2126;--mute:#5d646c;--accent:#b8690a;--line:#d5d8dc;--card:#fff}}
@media (prefers-color-scheme:dark){{:root:not([data-theme="light"]){{--bg:#1d2126;--fg:#e8eaed;--mute:#9aa0a6;--accent:#f5a623;--line:#333a42;--card:#262b31;color-scheme:dark}}}}
:root[data-theme="dark"]{{--bg:#1d2126;--fg:#e8eaed;--mute:#9aa0a6;--accent:#f5a623;--line:#333a42;--card:#262b31;color-scheme:dark}}
body{{background:var(--bg);color:var(--fg);font-family:"Segoe UI",system-ui,sans-serif;line-height:1.5;margin:0;padding:24px max(16px,env(safe-area-inset-left,0px)) 48px;max-width:1180px;margin-inline:auto}}
h1{{font-size:1.7rem;color:var(--accent);text-wrap:balance}}h2{{font-size:1.25rem;color:var(--accent);margin-top:34px;border-top:1px solid var(--line);padding-top:16px}}
.tw{{overflow-x:auto;margin:10px 0}}table{{border-collapse:collapse;font-size:.85rem;min-width:100%}}th,td{{border-bottom:1px solid var(--line);padding:5px 8px;text-align:left;vertical-align:top}}th{{color:var(--mute);font-weight:600}}
code{{background:var(--card);padding:1px 5px;border-radius:4px;font-size:.85em}}
figure{{margin:0 0 18px}}img{{width:100%;height:auto;display:block;border-radius:6px}}figcaption{{font-size:.9rem;color:var(--mute);margin-top:4px}}
.legend{{color:var(--mute);font-size:.9rem}}
</style>
{body}
{before}
<h2>Strip diagrams for every level (before the retune)</h2>
{legend}
{figs}'''
out_p = os.path.join(R, "City_Flow_v1", "city_flow_review.html"); open(out_p, "w", encoding="utf-8").write(page); print(out_p, len(page) // 1024, "KB")
