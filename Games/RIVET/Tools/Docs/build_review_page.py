"""Builds the one-page review gallery (Docs/Reviews/City_Share_v1/city_renders.html) with every image embedded as base64, for
publishing as a private claude.ai Artifact so Matt can see renders from anywhere. Newest sections first.
Usage: python Tools/Docs/build_review_page.py <project_root>"""
import base64, io, os, sys
from PIL import Image
root = os.path.abspath(sys.argv[1]); R = os.path.join(root, "Docs", "Reviews")
def img(path, w=1400):
    im = Image.open(path).convert("RGB")
    if im.width > w: im = im.resize((w, round(im.height * w / im.width)), Image.LANCZOS)
    b = io.BytesIO(); im.save(b, "JPEG", quality=84)
    return base64.b64encode(b.getvalue()).decode()
SECTIONS = [
 ("Flinger: model sheet and in-game (Level 28 test placement)", [
   (os.path.join(root, "Docs", "Flinger_Model_v0.2.png"), "Flinger model sheet v0.2", "Rigged, six clips (idle, roll, windup, throw, reload, disabled), baked albedo, gameplay size next to Rivet."),
   (os.path.join(R, "Flinger_InGame_v1", "F2_alert_v1.png"), "In game: it sees Rivet (alert)", "Eye flares amber, arm cocked, turned into profile."),
   (os.path.join(R, "Flinger_InGame_v1", "F3_windup_v1.png"), "In game: wind-up", "The arm swings back over the hopper."),
   (os.path.join(R, "Flinger_InGame_v1", "F4_throw_v1.png"), "In game: the throw", "Release at 0.35 s into the throw clip; the chunk leaves the scoop."),
   (os.path.join(R, "Flinger_InGame_v1", "F5_reload_v1.png"), "In game: reload", "The arm dips to the hopper for a new chunk."),
   (os.path.join(R, "Flinger_InGame_v1", "F7_wreck_v1.png"), "In game: wrecked by a Static Burst", "One Burst or Slam destroys it."),
   (os.path.join(root, "Docs", "Flinger_Concept_v0.1.png"), "Flinger concept sheet v0.1 (approved)", ""),
 ]),
 ("City Phase 1: Level 28 look, Level 27 and 36 baselines", [
   (os.path.join(R, "City_Phase1_v1", "L28_before_after_v1.png"), "Level 28, before and after", ""),
   (os.path.join(R, "City_Phase1_v1", "L28g_proto4.png"), "Level 28, proto 4 (g)", ""), (os.path.join(R, "City_Phase1_v1", "L28h_proto5.png"), "Level 28, proto 5 (h)", ""),
   (os.path.join(R, "City_Phase1_v1", "L28i_proto5.png"), "Level 28, proto 5 (i)", ""), (os.path.join(R, "City_Phase1_v1", "L28b_proto3.png"), "Level 28, proto 3 (b)", ""),
   (os.path.join(R, "City_Phase1_v1", "L28f_proto3.png"), "Level 28, proto 3 (f)", ""), (os.path.join(R, "City_Captures_v1", "L27a_baseline.png"), "Level 27 baseline", ""),
   (os.path.join(R, "City_Captures_v1", "L36a_baseline.png"), "Level 36 baseline (Burning Blocks)", ""),
 ]),
]
extra = os.path.join(R, "City_Share_v1", "extra_sections.py")
if os.path.exists(extra): exec(open(extra, encoding="utf-8").read())   # may append to SECTIONS (newest first)
body = ""
for title, items in SECTIONS:
    body += f"<h2>{title}</h2>\n"
    for p, t, c in items:
        if p is None:
            body += f'<figure><figcaption><b>{t}</b> {c}</figcaption></figure>\n'
            continue
        if not os.path.exists(p): continue
        body += f'<figure><img alt="{t}" src="data:image/jpeg;base64,{img(p)}"><figcaption><b>{t}</b>{(" " + c) if c else ""}</figcaption></figure>\n'
html = '''<title>RIVET City Renders</title>
<meta name="claude:viewport-fit-sides" content="cover">
<style>
:root{--bg:#f1f2f3;--fg:#1d2126;--mute:#5d646c;--accent:#b8690a;--line:#d5d8dc}
@media (prefers-color-scheme:dark){:root:not([data-theme="light"]){--bg:#1d2126;--fg:#e8eaed;--mute:#9aa0a6;--accent:#f5a623;--line:#333a42;color-scheme:dark}}
:root[data-theme="dark"]{--bg:#1d2126;--fg:#e8eaed;--mute:#9aa0a6;--accent:#f5a623;--line:#333a42;color-scheme:dark}
body{background:var(--bg);color:var(--fg);font-family:"Segoe UI",system-ui,sans-serif;padding-block:24px;padding-left:max(16px,env(safe-area-inset-left,0px));padding-right:max(16px,env(safe-area-inset-right,0px));max-width:1100px;margin-inline:auto}
h1{font-size:1.6rem;margin:0 0 4px;color:var(--accent);text-wrap:balance}h2{font-size:1.2rem;margin:36px 0 12px;color:var(--accent)}
p.lead{color:var(--mute);margin:0 0 8px}
figure{margin:0 0 28px;border-top:1px solid var(--line);padding-top:12px}
img{width:100%;height:auto;display:block}
figcaption{margin-top:8px;font-size:.95rem;color:var(--mute)}figcaption b{color:var(--fg);margin-right:6px}
</style>
<h1>RIVET city renders</h1>
<p class="lead">Newest first. Updated as each render is made.</p>
''' + body
out = os.path.join(R, "City_Share_v1", "city_renders.html"); open(out, "w", encoding="utf-8").write(html); print(out, len(html) // 1024, "KB")
