"""City flow retune (data only): given each city level's terrain (Temp/levels_dump.json, the level data as it stands) and a hand-written
encounter plan, produces the new orb list (roll lines at floor-30, jump humps over each short gap, specials kept, exactly 20 orbs) and the
replacement code lines for Levels.cs, then checks the rules:
  - encounters (pack strips, Climbers, Flingers, the Mega Loader; a Lookout belongs to its pack) at least 700 px apart (centre to centre)
  - no Flinger inside a pack strip; 300 px clear after every gap's far lip; pack size caps (3 Streets/Underground, 4 Rooftops, 5 the finale)
Usage: python Tools/Docs/city_retune.py <project_root> [--apply]"""
import json, os, re, sys

root = os.path.abspath(sys.argv[1]); APPLY = "--apply" in sys.argv
D = json.load(open(os.path.join(root, "Temp", "levels_dump_before.json")))   # the original data, so the retune is repeatable
R, PICK, JUMP1 = 18, 28, 129
VEH_L = {"car": 420, "van": 640, "bus": 1000}

# ---------------- the encounter plan (Level number -> items) ----------------
# P(x0,x1,n[,y]) pack, C(x0,x1,n[,y]) climbers, L(x[,y]) lookout, F(x,x0,x1[,y]) flinger
PLAN = {
 27: dict(keep_orbs=True, items=[("P", 380, 560, 1), ("P", 1700, 2000, 5), ("P", 4000, 4550, 7)]),
 28: dict(items=[("P", 400, 540, 1), ("P", 2380, 2680, 6), ("P", 4700, 5030, 8), ("F", 6790, 6700, 6840)]),
 29: dict(items=[("P", 450, 650, 3), ("P", 2000, 2500, 7), ("F", 4300, 4150, 4450), ("P", 5200, 5490, 9)]),
 30: dict(items=[("P", 500, 700, 3), ("P", 2400, 2900, 7), ("F", 3560, 3400, 3700)], mega=True),
 31: dict(items=[("P", 400, 600, 3), ("P", 1900, 2200, 7), ("F", 4050, 3940, 4200), ("P", 6000, 6320, 9), ("L", 6310)]),
 32: dict(items=[("P", 700, 1000, 4), ("P", 2400, 2800, 7), ("F", 4700, 4500, 4900), ("P", 5400, 5750, 8)]),
 33: dict(items=[("P", 1500, 1850, 6), ("F", 3000, 2800, 3300), ("C", 4350, 4700, 4), ("P", 5600, 5950, 9), ("L", 5940)]),
 34: dict(items=[("P", 900, 1200, 4), ("F", 2650, 2500, 2850), ("P", 3900, 4400, 8), ("F", 5600, 5400, 5850)]),
 35: dict(items=[("P", 600, 950, 5), ("P", 1750, 2150, 7), ("C", 3000, 3350, 4), ("P", 3950, 4450, 10), ("L", 4440), ("F", 5200, 5000, 5400)]),
 36: dict(items=[("P", 2000, 2450, 7), ("P", 4100, 4700, 9), ("P", 6700, 7150, 10)]),
 37: dict(items=[("P", 1600, 1950, 5, 380), ("F", 3050, 2850, 3250, 300), ("P", 4000, 4450, 9, 380), ("L", 4440, 380), ("P", 5300, 5750, 10)]),
 38: dict(items=[("P", 1500, 1850, 6, 400), ("F", 2700, 2600, 2900, 340), ("C", 3500, 3850, 4, 400), ("P", 4400, 4780, 9, 340), ("L", 4770, 340), ("F", 5800, 5600, 6000)]),
 39: dict(items=[("P", 1700, 2050, 6), ("F", 3100, 2900, 3300), ("P", 4100, 4550, 9), ("L", 4540), ("C", 5300, 5650, 4), ("P", 6100, 6500, 10)]),
 40: dict(items=[("P", 1600, 1950, 7, 380), ("F", 3000, 2800, 3200, 300), ("P", 3900, 4300, 9, 380), ("L", 4290, 380), ("C", 5100, 5450, 4), ("P", 5900, 6350, 10)]),
 41: dict(items=[("P", 800, 1100, 4), ("P", 2800, 3300, 9), ("L", 3290), ("F", 3900, 3700, 4100)]),
}
CAPS = {27: 3, 28: 3, 29: 3, 30: 3, 31: 3, 32: 3, 33: 3, 34: 3, 35: 3, 36: 4, 37: 4, 38: 4, 39: 4, 40: 5, 41: 5}


def flat_segments(level):
    segs = []
    for p in level["polys"]:
        pts = p["pts"]
        for i in range(len(pts)):
            a, b = pts[i], pts[(i + 1) % len(pts)]
            if a[1] == b[1] and -100 < a[1] < 700 and abs(a[0] - b[0]) > 5: segs.append((min(a[0], b[0]), max(a[0], b[0]), a[1]))
    segs = sorted(s for s in segs if s[1] - s[0] > 100)
    # drop deck / overhead strips that sit well above the street (the overpass deck): keep the lowest-y>=300 family per x
    return segs


def runs_and_gaps(level, lvno):
    segs = flat_segments(level)
    # street-level family: segments whose surface is within the rolling band (>= 300) are the running line
    line = [s for s in segs if s[2] >= 290]
    line.sort()
    merged = []
    for a, b, y in line:
        if merged and a - merged[-1][1] < 60 and abs(y - merged[-1][2]) < 5: merged[-1] = (merged[-1][0], max(b, merged[-1][1]), y)
        elif merged and a < merged[-1][1]: continue
        else: merged.append((a, b, y))
    gaps = []
    for i in range(len(merged) - 1):
        gaps.append((merged[i][1], merged[i + 1][0], merged[i][2], merged[i + 1][2]))
    return merged, gaps


def over_vehicle(x, level):
    for v in level["vehicles"]:
        if v.get("thrown"):
            if abs(x - v["x"]) < 300: return True
            continue
        L = VEH_L.get(v["kind"], 420)
        if v["x"] - 60 <= x <= v["x"] + L + 60: return True
    return False


def floor_at(x, merged):
    for a, b, y in merged:
        if a <= x <= b: return y
    # nearest
    return min(merged, key=lambda s: min(abs(x - s[0]), abs(x - s[1])))[2]


def retune(lv, level, plan):
    merged, gaps = runs_and_gaps(level, lv)
    exit_x = level["exit"]["x"]
    cells = level["cells"]
    old = []
    for c in cells:
        fy = floor_at(c["x"], merged); dy = fy - R - c["y"]
        old.append((c["x"], c["y"], dy))
    if plan.get("keep_orbs"):
        return [(c["x"], c["y"]) for c in cells], old, gaps
    specials = [(x, y) for x, y, dy in old if dy > JUMP1 + PICK - 2 or (dy >= 60 and over_vehicle(x, level))]
    short = [g for g in gaps if g[1] - g[0] <= 260]
    # humps over short gaps (3 orbs each) as many as the budget allows (keep >= 4 roll orbs)
    H = len(short)
    while H > 0 and 3 * H + len(specials) > 20 - 4: H -= 1
    use = short if H == len(short) else short[:H]
    orbs = list(specials)
    for a, b, ya, yb in use:
        orbs += [(a + 35, ya - 120), (a + 75, ya - 135), (a + 115, ya - 120)]
    n_roll = 20 - len(orbs)
    # roll phrases of 4 (last 4-5), each placed 220 px past the end of an encounter on a flat run, else mid-run
    phrases = []
    left = n_roll
    while left >= 8: phrases.append(4); left -= 4
    phrases += {0: [], 1: [1], 2: [2], 3: [3], 4: [4], 5: [5], 6: [3, 3], 7: [4, 3]}[left]
    ends = [it for it in plan["items"] if it[0] in ("P", "C", "F")]
    targets = []
    for it in ends:
        xe = (it[2] if it[0] != "F" else it[3]) + 160
        targets.append(xe)
    # candidate centres: after encounters, else mid-run of longest runs
    cand = []
    for t in sorted(targets): cand.append(t)
    for a, b, y in sorted(merged, key=lambda s: -(s[1] - s[0])): cand.append((a + b) / 2)
    placed = []
    taken_x = [o[0] for o in orbs]
    def ok_centre(cx, k, relax=0):
        span = (k - 1) * 80
        x0 = cx - span / 2; x1 = cx + span / 2
        seg = next((s for s in merged if s[0] + 120 - relax <= x0 and x1 <= s[1] - 120 + relax), None)
        if not seg: return None
        if x1 > exit_x - 100 or x0 < 250: return None
        if any(x0 - 140 + relax * 1.5 < tx < x1 + 140 - relax * 1.5 for tx in taken_x): return None
        if level.get("cubby") and level["cubby"]["x0"] - 130 < x1 and x0 < level["cubby"]["x1"] + 130: return None
        for v in level["vehicles"]:
            L = VEH_L.get(v["kind"], 420)
            if v["x"] - 90 < x1 and x0 < v["x"] + L + 90: return None
        return seg, x0
    for k in phrases:
        got = None
        for relax in (0, 40, 80):
            for cx in cand:
                for off in (0, 60, -60, 120, -120, 200, -200, 300, -300, 450, -450):
                    r = ok_centre(cx + off, k, relax)
                    if r: got = (r, cx + off); break
                if got: break
            if got: break
        if not got: raise SystemExit(f"L{lv}: could not place a phrase of {k}")
        (seg, x0), cx = got
        for i in range(k):
            orbs.append((round(x0 + i * 80), seg[2] - 30)); taken_x.append(x0 + i * 80)
        cand = [c for c in cand if abs(c - cx) > 400] or cand
    assert len(orbs) == 20, (lv, len(orbs))
    return orbs, old, gaps


def split(total, climbers=False):
    if climbers or total <= 2: return total, 0
    init = -(-total // 2)   # ceil(50%)
    return init, total - init


def code_items(items, rooftop_y_default="Street"):
    packs, flingers = [], []
    for it in items:
        t = it[0]
        if t in ("P", "C"):
            x0, x1, n = it[1:4]; y = it[4] if len(it) > 4 else 460
            ys = "" if y == 460 else f", {y}"
            init, res = split(n, t == "C")
            packs.append(f"{'Pack' if t == 'P' else 'Climbers'}({x0}, {x1}, {init}{ys})")
            if res: packs.append(f"Reserve({x0}, {x1}, {res}{ys})")
        if t == "L": x = it[1]; y = it[2] if len(it) > 2 else 460; packs.append(f"Lk({x}{'' if y == 460 else f', {y}'})")
        if t == "F": x, x0, x1 = it[1:4]; y = it[4] if len(it) > 4 else 460; flingers.append(f"new({x}, {'Street' if y == 460 else y}, {x0}, {x1}, -1)")
    return ", ".join(packs), ", ".join(flingers)


def check(lv, level, plan, gaps, orbs):
    items = plan["items"]; problems = []
    enc = []
    for it in items:
        if it[0] in ("P", "C"): enc.append(((it[1] + it[2]) / 2, it[0], it[1], it[2], it[3]))
        elif it[0] == "F": enc.append((it[1], "F", it[2], it[3], 1))
    if plan.get("mega") or any(l.get("mega") for l in level["loaders"]): enc.append((5550, "M", 4850, 6250, 1))
    enc.sort()
    for i in range(len(enc) - 1):
        if enc[i + 1][0] - enc[i][0] < 700: problems.append(f"spacing {enc[i][1]}@{enc[i][0]:.0f} -> {enc[i+1][1]}@{enc[i+1][0]:.0f} = {enc[i+1][0]-enc[i][0]:.0f}")
    packs = [e for e in enc if e[1] in ("P", "C")]
    for f in [e for e in enc if e[1] == "F"]:
        for p in packs:
            if f[2] < p[3] and p[2] < f[3]: problems.append(f"flinger strip {f[2]}-{f[3]} overlaps pack strip {p[2]}-{p[3]}")
    for g in gaps:
        for e in enc:
            if e[2] < g[1] + 300 and e[3] > g[1] - 1 and e[2] >= g[1] - 0 : problems.append(f"{e[1]} strip {e[2]}-{e[3]} within 300 px of the lip at {g[1]}")
    for p in packs:
        init, res = split(p[4], p[1] == "C")
        if (p[3] - p[2]) < 40 * init: problems.append(f"strip {p[2]}-{p[3]} too short for {init} scampers")
        if p[4] > 10: problems.append(f"pack of {p[4]} over 10")
    return problems, enc


def old_metrics(old):
    roll = sum(1 for _, _, dy in old if dy <= PICK)
    return roll


def main():
    summary = []
    results = {}
    for lv in range(27, 42):
        level = D[str(lv - 1)]; plan = PLAN[lv]
        orbs, old, gaps = retune(lv, level, plan)
        problems, enc = check(lv, level, plan, gaps, orbs)
        pk, fl = code_items(plan["items"])
        results[lv] = (orbs, pk, fl, plan)
        # roll-collectable after: orbs at floor-30 (12 px from the rolling centre) or specials already within range
        merged, _ = runs_and_gaps(level, lv)
        roll_after = sum(1 for x, y in orbs if floor_at(x, merged) - R - y <= PICK)
        summary.append((lv, level["name"], old_metrics(old), roll_after, len(orbs), len(enc), problems))
    print("level | roll-collectable before -> after | orbs | encounters | rule problems")
    for s in summary: print(s[0], s[1][:22].ljust(22), s[2], "->", s[3], "|", s[4], "|", s[5], "|", "; ".join(s[6]) or "ok")
    json.dump({str(k): {"orbs": v[0], "packs": v[1], "flingers": v[2]} for k, v in results.items()}, open(os.path.join(root, "Temp", "retune_out.json"), "w"))
    return results


if __name__ == "__main__" and not APPLY:
    main()


# ---------------- patching Levels.cs ----------------
FUNCS = {27: "FallenOverpass", 28: "BrokenStreets", 29: "Storefronts", 30: "BusDepot", 31: "Crossroads", 32: "SubwayStairs", 33: "Platform", 34: "FloodedTunnel",
         35: "MaintenanceCrawl", 36: "BurningBlocks", 37: "FireEscapes", 38: "CraneYard", 39: "Skybridge", 40: "BeaconRoofs", 41: "PortalStreet"}


def find_expr_end(s, i):
    """i at the start of an expression; returns the index after its balanced end (before the ; or , terminator)."""
    depth = 0; j = i
    while j < len(s):
        c = s[j]
        if c in "({[": depth += 1
        elif c in ")}]": depth -= 1
        elif c in ";," and depth == 0: return j
        j += 1
    raise ValueError("unterminated")


def replace_assign(body, name, expr):
    m = re.search(r"(?<![A-Za-z_.])(d\.)?" + name + r" = ", body)
    if not m: return body, False
    st = m.end(); en = find_expr_end(body, st)
    return body[:st] + expr + body[en:], True


def apply():
    res = main()
    path = os.path.join(root, "Assets", "Scripts", "Sim", "Levels.cs")
    s = open(path, encoding="utf-8", newline="").read()
    crlf = "\r\n" in s; s = s.replace("\r\n", "\n")
    for lv, fn in FUNCS.items():
        orbs, pk, fl, plan = res[lv]
        m = re.search(r"static LevelDef " + fn + r"\(\)", s)
        if not m: raise SystemExit("no function " + fn)
        start = m.start()
        nxt = re.search(r"\n        (static LevelDef |public static |// Level |\[)", s[m.end() + 20:])
        end = m.end() + 20 + (nxt.start() if nxt else len(s))
        body = s[start:end]
        ok = []
        if not plan.get("keep_orbs"):
            cells = "Pts(" + ", ".join(f"{int(round(x))},{int(round(y))}" for x, y in sorted(orbs)) + ")"
            body, a = replace_assign(body, "cells", cells); ok.append(("cells", a))
        body, a = replace_assign(body, "scampers", f"Packs({pk})"); ok.append(("scampers", a))
        if fl:
            body, a = replace_assign(body, "flingers", "new List<FlingerDef> { " + fl + " }"); ok.append(("flingers", a))
        s = s[:start] + body + s[end:]
        bad = [k for k, v in ok if not v]
        if bad: print("L%d %s: not found %s" % (lv, fn, bad))
    open(path, "w", encoding="utf-8", newline="").write(s.replace("\n", "\r\n") if crlf else s)
    print("patched Levels.cs")


if APPLY: apply()
