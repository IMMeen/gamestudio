"""City flow analysis (read-only): per-level metrics and strip diagrams for Levels 27-41 from Temp/levels_dump.json
(written by Temp/dump_levels.cs through the Editor: LevelDoc JSON of every level).
Usage: python Tools/Docs/city_flow_analysis.py <project_root> -> Docs/Reviews/City_Flow_v1/{metrics.json, L27.png ...}
Rivet's numbers (RivetSim): radius 18, orb pickup when the centres are within R + 10 = 28 px, single jump apex ~129 px,
double jump ~222 px, top speed 380 px/s (520 held)."""
import json, math, os, sys
from PIL import Image, ImageDraw, ImageFont

root = os.path.abspath(sys.argv[1])
D = json.load(open(os.environ.get("FLOW_DUMP", os.path.join(root, "Temp", "levels_dump.json"))))
OUT = os.path.join(root, "Docs", "Reviews", os.environ.get("FLOW_OUT", "City_Flow_v1")); os.makedirs(OUT, exist_ok=True)
R, PICK = 18, 28
JUMP1, JUMP2 = 129, 222
VEH_H = {"car": 120, "van": 250, "bus": 270}
VEH_L = {"car": 420, "van": 640, "bus": 1000}


def edges(level):
    es = []
    for p in level["polys"]:
        pts = p["pts"]
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            if abs(a[0] - b[0]) < 0.5: continue
            es.append((min(a[0], b[0]), max(a[0], b[0]), a[1], b[1], a[0], b[0]))
    return es


def surface(level, es, x, prev):
    """The walkable surface at x nearest the running line (prev): candidate edge heights in a sane band."""
    c = []
    for lo, hi, ya, yb, xa, xb in es:
        if lo - 0.01 <= x <= hi + 0.01:
            t = (x - xa) / (xb - xa) if xb != xa else 0
            y = ya + (yb - ya) * t
            if -200 < y < 700: c.append(y)
    if not c: return None
    return min(c, key=lambda y: abs(y - prev))


def analyse(idx, level):
    es = edges(level)
    start = level["checkpoints"][0] if level["checkpoints"] else {"x": 60, "y": 460}
    x_end = level["exit"]["x"]
    prev = start["y"]; prof = []
    x = start["x"]
    while x <= x_end + 200:
        s = surface(level, es, x, prev)
        if s is not None: prev = s
        prof.append((x, s)); x += 10
    ground_at = lambda x: next((s for xx, s in prof if xx >= x and s is not None), prev)
    # gaps (no surface) = cracks / pits
    gaps = []; cur = None
    for xx, s in prof:
        if s is None and cur is None: cur = xx
        if s is not None and cur is not None: gaps.append((cur, xx)); cur = None
    # level changes (steps) along the line
    steps = []; last = None
    for xx, s in prof:
        if s is None: continue
        if last is not None and abs(s - last) > 25 and (not steps or xx - steps[-1][0] > 60): steps.append((xx, last, s))
        last = s
    # orbs
    orbs = []
    for c in sorted(level["cells"], key=lambda c: c["x"]):
        g = ground_at(c["x"]); centre = g - R
        dy = centre - c["y"]          # how far above the rolling centre (px)
        if c["x"] > x_end: cls = "beyond"
        elif dy <= PICK: cls = "roll"            # collected by rolling through
        elif dy <= JUMP1 + PICK - 2: cls = "hop"   # needs a jump (apex ~129)
        elif dy <= JUMP2 + PICK: cls = "double"
        else: cls = "glide/route"
        orbs.append({"x": c["x"], "y": c["y"], "ground": g, "dy": round(dy), "cls": cls})
    near = [o for o in orbs if o["cls"] == "roll"]
    # enemies / encounters
    enc = []
    packs = {}
    for s in level["scampers"]:
        key = (s["x0"], s["x1"], s["y"], s["kind"] if s["kind"] != 0 else 0)
        packs.setdefault((s["x0"], s["x1"], s["y"]), []).append(s)
    nsc = nlk = ncl = 0
    for (x0, x1, y), ss in sorted(packs.items()):
        kinds = [s["kind"] for s in ss]
        for k in kinds:
            if k == 1: nlk += 1
            elif k == 2: ncl += 1
            else: nsc += 1
        enc.append({"x": (x0 + x1) / 2, "type": "lookout" if kinds == [1] else ("climbers" if all(k == 2 for k in kinds) else "pack"), "n": len(ss), "x0": x0, "x1": x1, "y": y})
    for f in level["flingers"]: enc.append({"x": f["x"], "type": "flinger", "n": 1, "x0": f["x0"], "x1": f["x1"], "y": f["y"]})
    for l in level["loaders"]: enc.append({"x": l["x"], "type": "mega" if l.get("mega") else "loader", "n": 1, "x0": l.get("x0", l["x"]), "x1": l.get("x1", l["x"]), "y": l["y"]})
    enc.sort(key=lambda e: e["x"])
    spacing = [enc[i + 1]["x"] - enc[i]["x"] for i in range(len(enc) - 1)]
    length = x_end - start["x"]
    # dead stretches: >= 700 px with no orb needing rolling/hopping and no encounter
    marks = sorted([o["x"] for o in orbs if o["x"] <= x_end] + [e["x"] for e in enc])
    dead = []; px = start["x"]
    for m in marks + [x_end]:
        if m - px >= 700: dead.append((px, m))
        px = m
    # vehicles as obstacles
    veh = [v for v in level["vehicles"] if not v.get("thrown")]
    # hop-forcing events along the line: gaps, steps up > 25, vehicles, packs (stops to burst/dodge), flingers
    hops = len(gaps) + len([s for s in steps if s[2] < s[1] - 25]) + len(veh)
    seq = "".join({"roll": "r", "hop": "h", "double": "D", "glide/route": "G", "beyond": "-"}[o["cls"]] for o in orbs)
    ys = [o["y"] for o in orbs]
    from collections import Counter
    yc = Counter(ys)
    tops = yc.most_common(3)
    return {
        "index": idx, "level": idx + 1, "name": level["name"], "length": length, "xMax": level["xMax"], "exit": level["exit"],
        "orbs": orbs, "orb_classes": dict(Counter(o["cls"] for o in orbs)), "orb_seq": seq,
        "orb_gap_median": sorted([orbs[i + 1]["x"] - orbs[i]["x"] for i in range(len(orbs) - 1)])[len(orbs) // 2] if len(orbs) > 1 else 0,
        "orb_gap_max": max([orbs[i + 1]["x"] - orbs[i]["x"] for i in range(len(orbs) - 1)] or [0]),
        "orb_top_y": tops,
        "scampers": nsc, "lookouts": nlk, "climbers": ncl, "flingers": len(level["flingers"]), "loaders": len(level["loaders"]),
        "encounters": enc, "enc_per_1000": round(len(enc) / max(1, length) * 1000, 2), "enc_spacing_median": sorted(spacing)[len(spacing) // 2] if spacing else 0,
        "enc_spacing_min": min(spacing) if spacing else 0,
        "gaps": gaps, "steps": steps, "vehicles": [(v["kind"], v["x"]) for v in veh], "toxic": level["toxic"], "dead": dead,
        "hop_events": hops, "distinct_ground_y": sorted({round(s[2]) for s in steps} | {round(start["y"])}),
        "tremor": level.get("tremorPeriod", 0), "drops": level.get("scampersDrop", False),
        "profile": [(x, s) for x, s in prof],
    }


def draw(m, level):
    W = 3000; H = 520
    x0 = -100; x1 = max(level["xMax"], m["exit"]["x"] + 300)
    sx = W / (x1 - x0)
    ys = [p[1] for p in m["profile"] if p[1] is not None] + [o["y"] for o in m["orbs"]]
    ytop = min(ys + [260]) - 80; ybot = 560
    sy = (H - 70) / (ybot - ytop)
    X = lambda x: (x - x0) * sx
    Y = lambda y: 40 + (y - ytop) * sy
    im = Image.new("RGB", (W, H), (30, 33, 38)); d = ImageDraw.Draw(im)
    F = ImageFont.truetype("C:/Windows/Fonts/segoeui.ttf", 15); FB = ImageFont.truetype("C:/Windows/Fonts/segoeuib.ttf", 18)
    d.text((8, 4), f"Level {m['level']}  {m['name']}   length {m['length']} px   {len(m['orbs'])} orbs   {m['scampers']} scampers, {m['lookouts']} lookouts, {m['climbers']} climbers, {m['flingers']} flingers, {m['loaders']} loaders", font=FB, fill=(245, 166, 35))
    # ground polygons (filled)
    for p in level["polys"]:
        pts = [(X(a), Y(b)) for a, b in p["pts"]]
        d.polygon(pts, fill=(58, 62, 70), outline=(90, 96, 106))
    # toxic
    for t in level["toxic"]:
        d.rectangle([X(t["x0"] if isinstance(t, dict) else t[0]), Y(545 - 20), X(t["x1"] if isinstance(t, dict) else t[1]), Y(560)], fill=(70, 140, 60))
    # vehicles
    for v in level["vehicles"]:
        if v.get("thrown"): continue
        k = v["kind"]; L = VEH_L.get(k, 420); h = VEH_H.get(k, 120)
        xa = v["x"]; d.rectangle([X(xa), Y(v["y"] - h), X(xa + L), Y(v["y"])], fill=(95, 70, 60), outline=(150, 110, 90))
    # running line + pick range
    prev = None
    for x, s in m["profile"]:
        if s is None: prev = None; continue
        c = s - R
        if prev: d.line([X(prev[0]), Y(prev[1]), X(x), Y(c)], fill=(110, 180, 255), width=2)
        prev = (x, c)
    # orbs
    col = {"roll": (90, 220, 120), "hop": (245, 200, 60), "double": (240, 130, 50), "glide/route": (235, 70, 70), "beyond": (120, 120, 120)}
    for o in m["orbs"]:
        r = 9
        d.ellipse([X(o["x"]) - r, Y(o["y"]) - r, X(o["x"]) + r, Y(o["y"]) + r], fill=col[o["cls"]], outline=(255, 255, 255))
        d.text((X(o["x"]) - 10, Y(o["y"]) - 28), f"{o['dy']}", font=F, fill=col[o["cls"]])
    # encounters
    ecol = {"pack": (240, 80, 80), "lookout": (255, 150, 220), "climbers": (255, 120, 60), "flinger": (255, 220, 80), "mega": (255, 0, 0), "loader": (255, 90, 90)}
    for e in m["encounters"]:
        ya = Y(e["y"]) if e["y"] else Y(460)
        d.rectangle([X(e["x0"]), ya - 6, X(max(e["x1"], e["x0"] + 6)), ya], outline=ecol[e["type"]], width=2)
        label = {"pack": f"S{e['n']}", "lookout": "LK", "climbers": f"C{e['n']}", "flinger": "FL", "mega": "MEGA", "loader": "HL"}[e["type"]]
        d.text((X(e["x"]) - 10, ya - 30), label, font=FB, fill=ecol[e["type"]])
    # dead stretches
    for a, b in m["dead"]:
        d.rectangle([X(a), H - 28, X(b), H - 14], fill=(120, 40, 40)); d.text((X(a) + 6, H - 30), f"dead {int(b - a)} px", font=F, fill=(255, 200, 200))
    # exit + start
    d.line([X(m["exit"]["x"]), 30, X(m["exit"]["x"]), H - 20], fill=(255, 255, 255), width=2); d.text((X(m["exit"]["x"]) + 4, 30), "EXIT", font=F, fill=(255, 255, 255))
    # scale ticks
    for x in range(0, int(x1), 500): d.line([X(x), H - 12, X(x), H - 4], fill=(180, 180, 180)); d.text((X(x) + 2, H - 22), str(x), font=F, fill=(150, 150, 150))
    im.save(os.path.join(OUT, f"L{m['level']}_strip.png"))


allm = {}
for idx in range(26, 41):
    lv = D[str(idx)]
    m = analyse(idx, lv); draw(m, lv)
    mm = {k: v for k, v in m.items() if k != "profile"}
    allm[idx + 1] = mm
json.dump(allm, open(os.path.join(OUT, "metrics.json"), "w"), indent=1, default=list)
print("level | length | orbs roll/hop/double/route | enc | enc/1000 | min spacing | dead | hop events | top orb ys")
for lv, m in allm.items():
    oc = m["orb_classes"]
    print(lv, m["name"][:22].ljust(22), m["length"], f"{oc.get('roll',0)}/{oc.get('hop',0)}/{oc.get('double',0)}/{oc.get('glide/route',0)}/{oc.get('beyond',0)}", len(m["encounters"]), m["enc_per_1000"], m["enc_spacing_min"], len(m["dead"]), m["hop_events"], m["orb_top_y"])
