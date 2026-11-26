"""City kit v2 (Matt, 2026-11-09, from the city critique): six more vehicles with collision profiles, street furniture, a storefront
modular kit, rubble chunks and rebar bundles, all on the shared City2_ palette (kit_common.py).

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_city_kit2.py -- <project_root> <sheet_dir>

Writes  Art/Blender/CityKit2.blend, Assets/Resources/RivetCity/CityKit2.fbx (one mesh per piece, looked up by name),
        Assets/Resources/RivetCity/CityKit2_profiles.json (collision profiles of the vehicles: (x, height) in metres from the
        pivot, bottom-left rear at ground, +X forward), and one 3/4 render per piece in <sheet_dir>.
Not placed in any level until Matt approves the kit sheet."""
import json
import math
import os
import random
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import kit_common as K
from kit_common import Piece

args = sys.argv[sys.argv.index("--") + 1:]
ROOT = os.path.abspath(args[0])
SHEETS = os.path.abspath(args[1])
K.reset()
P = []        # finished pieces
PROFILES = {}


import kit_vehicles
kit_vehicles.build(P, PROFILES)


# ---------------- street furniture ----------------
def furniture():
    # traffic light: tall pole, an arm over the road, a three-lamp head
    p = Piece("St_TrafficLight")
    p.cyl((0, 0, 2.6), 0.07, 5.2, "City2_SteelDark", verts=10)
    p.box((0, 0, 0.2), (0.35, 0.35, 0.4), "City2_SteelDark")
    p.box((0.9, 0, 5.0), (1.8, 0.1, 0.1), "City2_SteelDark")
    p.box((1.85, 0, 4.75), (0.3, 0.26, 0.9), "City2_SteelDark")
    for i, m in enumerate(("City2_LampRed", "City2_LampAmber", "City2_LampGreen")):
        p.cyl((1.85, -0.14, 5.05 - i * 0.28), 0.1, 0.05, m, axis="y", verts=12)
    P.append(p.finish())

    # icon-only signs on a post: a stop octagon, a hazard triangle, a no-entry circle (no text, so nothing to translate)
    p = Piece("St_Signs")
    p.cyl((0, 0, 1.3), 0.04, 2.6, "City2_Steel", verts=8)
    p.cyl((0, -0.05, 2.35), 0.4, 0.04, "City2_PaintRed", axis="y", verts=8)
    p.box((0, -0.075, 2.35), (0.5, 0.02, 0.1), "City2_PaintWhite")
    p.cyl((0, -0.05, 1.5), 0.32, 0.03, "City2_PaintWhite", axis="y", verts=3, r2=None)
    p.cyl((0.0, -0.065, 1.5), 0.2, 0.02, "City2_PaintRed", axis="y", verts=3)
    p.cyl((0, -0.05, 0.85), 0.28, 0.03, "City2_PaintRed", axis="y", verts=14)
    p.box((0, -0.07, 0.85), (0.36, 0.02, 0.08), "City2_PaintWhite")
    P.append(p.finish())

    # bus stop: shelter with a bent roof, a back panel and a bench
    p = Piece("St_BusStop")
    for x in (-1.3, 1.3):
        p.box((x, 0.3, 1.2), (0.08, 0.08, 2.4), "City2_SteelDark")
        p.box((x, -0.5, 1.1), (0.08, 0.08, 2.2), "City2_SteelDark")
    p.box((0, -0.1, 2.45), (2.9, 1.2, 0.08), "City2_PaintGrey", rot=(6, 0, 0))
    p.box((0, 0.32, 1.3), (2.5, 0.04, 1.8), "City2_Glass")
    p.box((0, 0.1, 0.5), (2.2, 0.4, 0.06), "City2_Wood")
    P.append(p.finish())

    p = Piece("St_Bench")
    p.box((0, 0, 0.45), (1.8, 0.45, 0.06), "City2_Wood")
    p.box((0, 0.2, 0.75), (1.8, 0.05, 0.4), "City2_Wood", rot=(-10, 0, 0))
    for x in (-0.75, 0.75):
        p.box((x, 0, 0.22), (0.08, 0.4, 0.44), "City2_SteelDark")
    P.append(p.finish())

    p = Piece("St_Hydrant")
    p.cyl((0, 0, 0.35), 0.13, 0.7, "City2_PaintRed")
    p.sphere((0, 0, 0.72), 0.14, "City2_PaintRed", scale=(1, 1, 0.7))
    p.cyl((0.16, 0, 0.45), 0.06, 0.16, "City2_Steel", axis="x", verts=8)
    p.cyl((-0.16, 0, 0.45), 0.06, 0.16, "City2_Steel", axis="x", verts=8)
    p.cyl((0, -0.15, 0.45), 0.07, 0.12, "City2_Steel", axis="y", verts=8)
    P.append(p.finish())

    p = Piece("St_Dumpster")
    p.box((0, 0, 0.7), (1.9, 1.0, 1.0), "City2_PaintGreen")
    p.box((0, 0.1, 1.28), (1.95, 1.1, 0.06), "City2_SteelDark", rot=(-8, 0, 0))
    for x in (-0.7, 0.7):
        p.cyl((x, -0.4, 0.12), 0.1, 0.1, "City2_Rubber", axis="y")
    P.append(p.finish())

    p = Piece("St_TrashCan")
    p.cyl((0, 0, 0.45), 0.28, 0.9, "City2_SteelDark", r2=0.32)
    p.cyl((0, 0, 0.93), 0.33, 0.06, "City2_Steel")
    P.append(p.finish())

    p = Piece("St_Mailbox")
    p.box((0, 0, 0.55), (0.55, 0.45, 0.7), "City2_PaintBlue")
    p.cyl((0, 0, 0.9), 0.225, 0.55, "City2_PaintBlue", axis="y", verts=12)
    p.box((0, -0.23, 0.6), (0.3, 0.02, 0.08), "City2_SteelDark")
    p.box((0, 0, 0.1), (0.6, 0.5, 0.2), "City2_SteelDark")
    P.append(p.finish())

    p = Piece("St_JerseyBarrier")
    p.prism([(-1.0, 0), (1.0, 0), (1.0, 0.1), (0.8, 0.45), (0.65, 0.82), (-0.65, 0.82), (-0.8, 0.45), (-1.0, 0.1)], -0.3, 0.3, "City2_Concrete")
    p.box((0, -0.31, 0.5), (1.9, 0.02, 0.08), "City2_Hazard")
    P.append(p.finish())

    p = Piece("St_Sandbags")
    rng = random.Random(4)
    for row in range(3):
        for i in range(4 - row):
            p.box((-0.9 + i * 0.5 + row * 0.25 + rng.random() * 0.04, rng.random() * 0.05, 0.1 + row * 0.19), (0.52, 0.3, 0.19), "City2_Fabric", bevel=0.06)
    P.append(p.finish())

    p = Piece("St_Barricade")
    for x in (-0.7, 0.7):
        p.rod((x, -0.3, 0.0), (x, 0.0, 1.0), 0.03, "City2_SteelDark")
        p.rod((x, 0.3, 0.0), (x, 0.0, 1.0), 0.03, "City2_SteelDark")
    for i, z in enumerate((0.35, 0.65, 0.95)):
        p.box((0, -0.12 + i * 0.04, z), (1.6, 0.04, 0.16), "City2_Hazard" if i % 2 == 0 else "City2_HazardBlack")
    P.append(p.finish())

    p = Piece("St_Manhole")
    p.cyl((0, 0, 0.015), 0.4, 0.03, "City2_SteelDark", verts=20)
    for i in range(4):
        p.box((0, 0, 0.035), (0.6, 0.03, 0.01), "City2_Steel", rot=(0, 0, i * 45))
    P.append(p.finish())

    p = Piece("St_DrainGrate")
    p.box((0, 0, 0.02), (0.9, 0.5, 0.04), "City2_SteelDark")
    for i in range(7):
        p.box((-0.36 + i * 0.12, 0, 0.045), (0.04, 0.46, 0.02), "City2_Steel")
    P.append(p.finish())

    p = Piece("St_Kerb")
    p.box((0, 0, 0.09), (3.0, 0.3, 0.18), "City2_Concrete")
    p.box((0, -0.151, 0.1), (3.0, 0.01, 0.06), "City2_Hazard")
    P.append(p.finish())


furniture()


# ---------------- storefront modular kit (4 m modules, pivot bottom-left) ----------------
def storefront():
    p = Piece("Shop_FacadeModule")   # 4 m wide, 3.6 m tall: a wall with a shop-window opening and a door opening
    W, H, T = 4.0, 3.6, 0.35
    p.box((W / 2, 0, 0.5), (W, T, 1.0), "City2_ConcreteDark")                 # plinth
    p.box((W / 2, 0, 3.15), (W, T, 0.9), "City2_Concrete")                    # fascia above the openings
    p.box((0.2, 0, 1.6), (0.4, T, 1.2), "City2_Concrete")
    p.box((2.0, 0, 1.6), (0.3, T, 1.2), "City2_Concrete")
    p.box((3.8, 0, 1.6), (0.4, T, 1.2), "City2_Concrete")
    p.box((1.1, 0, 1.6), (1.4, 0.05, 1.2), "City2_Glass")
    p.box((1.1, -0.01, 1.6), (1.46, 0.07, 0.06), "City2_SteelDark")
    p.box((2.9, 0, 1.55), (1.2, 0.05, 1.1), "City2_SteelDark")                 # a door
    p.box((3.35, -0.04, 1.5), (0.05, 0.05, 0.2), "City2_Steel")
    P.append(p.finish())

    p = Piece("Shop_Shutter")
    p.box((1.0, 0, 1.2), (2.0, 0.08, 2.4), "City2_SteelDark")
    for i in range(24):
        p.box((1.0, -0.05, 0.05 + i * 0.1), (2.0, 0.03, 0.045), "City2_Steel")
    p.box((1.0, -0.02, 2.45), (2.1, 0.2, 0.18), "City2_SteelDark")
    P.append(p.finish())

    p = Piece("Shop_Awning")   # an angled fabric awning with a scalloped front, torn on one side
    p.box((1.0, -0.6, 2.9), (2.0, 1.3, 0.04), "City2_PaintRed", rot=(-14, 0, 0), bevel=0.0)
    for i in range(8):
        p.box((0.13 + i * 0.25, -1.28, 2.62), (0.22, 0.03, 0.2), "City2_PaintRed" if i != 5 else "City2_PaintWhite", bevel=0.0)
    for x in (0.02, 1.98):
        p.rod((x, 0.0, 3.0), (x, -1.3, 2.65), 0.015, "City2_SteelDark")
    P.append(p.finish())

    p = Piece("Shop_BrokenWindow")
    p.box((0.9, 0, 0.04), (1.8, 0.12, 0.08), "City2_SteelDark")
    p.box((0.9, 0, 1.76), (1.8, 0.12, 0.08), "City2_SteelDark")
    p.box((0.04, 0, 0.9), (0.08, 0.12, 1.8), "City2_SteelDark")
    p.box((1.76, 0, 0.9), (0.08, 0.12, 1.8), "City2_SteelDark")
    p.box((0.9, 0, 0.9), (0.06, 0.1, 1.7), "City2_SteelDark")
    for k, (x, z, w, h, r) in enumerate(((0.3, 1.5, 0.5, 0.5, 20), (1.3, 1.6, 0.6, 0.4, -15), (0.5, 0.2, 0.7, 0.2, 5), (1.4, 0.15, 0.5, 0.18, -8))):
        p.prism([(0, 0), (w, 0.05), (w * 0.4, h)], -0.02, 0.02, "City2_Glass").location = (x, 0, z)
    P.append(p.finish())

    p = Piece("Shop_Door")
    p.box((0.45, 0, 1.05), (0.9, 0.06, 2.1), "City2_SteelDark")
    p.box((0.45, -0.04, 1.55), (0.6, 0.02, 0.8), "City2_Glass")
    p.box((0.8, -0.05, 1.0), (0.04, 0.04, 0.3), "City2_Steel")
    P.append(p.finish())

    p = Piece("Shop_Signboard")   # an icon-only hanging board: a mug and a hanger drawn from primitives
    p.box((0.9, 0, 0.3), (1.8, 0.08, 0.6), "City2_PaintGrey")
    p.cyl((0.4, -0.06, 0.3), 0.18, 0.04, "City2_PaintWhite", axis="y", verts=14)
    p.box((1.2, -0.06, 0.3), (0.6, 0.03, 0.08), "City2_PaintYellow")
    for x in (0.1, 1.7):
        p.rod((x, 0, 0.6), (x, 0.05, 0.95), 0.012, "City2_Steel")
    P.append(p.finish())


storefront()


# ---------------- rubble chunks and rebar ----------------
def rubble():
    for i in range(6):
        p = Piece(f"Rub_Chunk{i + 1}")
        rng = random.Random(100 + i)
        sx, sy, sz = 0.5 + rng.random() * 0.6, 0.4 + rng.random() * 0.4, 0.3 + rng.random() * 0.4
        p.lump((0, 0, sz * 0.4), (sx, sy, sz), "City2_Concrete" if i % 2 == 0 else "City2_ConcreteDark", 200 + i)
        for k in range(rng.randint(1, 3)):
            x = (rng.random() - 0.5) * sx * 0.7
            p.rod((x, 0, sz * 0.5), (x + (rng.random() - 0.5) * 0.4, (rng.random() - 0.5) * 0.3, sz * 0.5 + 0.2 + rng.random() * 0.4), 0.012, "City2_Rust")
        if i >= 3:
            p.lump((sx * 0.4, 0.05, sz * 0.2), (sx * 0.5, sy * 0.5, sz * 0.5), "City2_Concrete", 300 + i)
        P.append(p.finish())
    for i in range(2):
        p = Piece(f"Rub_Rebar{i + 1}")
        rng = random.Random(50 + i)
        for k in range(5 + i * 2):
            x = (k - 3) * 0.05
            pts = [(x, 0, 0), (x + (rng.random() - 0.5) * 0.15, 0, 0.4), (x + (rng.random() - 0.3) * 0.4, (rng.random() - 0.5) * 0.2, 0.9 + rng.random() * 0.4)]
            p.rod(pts[0], pts[1], 0.011, "City2_Rust")
            p.rod(pts[1], pts[2], 0.011, "City2_Rust")
        p.box((0, 0, 0.03), (0.4, 0.3, 0.06), "City2_Concrete")
        P.append(p.finish())


rubble()

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "CityKit2.blend"))
K.export_and_sheet(P, os.path.join(ROOT, "Assets", "Resources", "RivetCity", "CityKit2.fbx"), SHEETS, "city", cell=420)
with open(os.path.join(ROOT, "Assets", "Resources", "RivetCity", "CityKit2_profiles.json"), "w") as f:
    json.dump(PROFILES, f, indent=1)
print("KIT city pieces:", len(P))
