"""Underground (subway) kit (Matt, 2026-11-09): station tiles, turnstiles, escalator and stairs, rails and sleepers, tunnel segment, train
carriage, cable runs, pillars, benches, platform edge with hazard strip, tube fixture, pipes, rubble. Same shared City2_ palette and
helpers as the city kit (kit_common.py); the tiles use the City2_Tile / City2_TileDark pair so the game's green grade does the rest.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_underground_kit.py -- <project_root> <sheet_dir>
Writes  Art/Blender/UndergroundKit.blend, Assets/Resources/RivetCity/UndergroundKit.fbx (one mesh per piece, by name) and one
3/4 render per piece in <sheet_dir>. Pieces: pivot bottom-centre, long axis +X, fronts toward -Y."""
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
P = []


def tile_wall(p, w, h, lo=1.1, broken=False, seed=1):
    """A tiled wall as two slabs (dark band below, light above) with grooves for the 0.3 m tile courses: a handful of boxes, not a box per tile."""
    rng = random.Random(seed)
    p.box((0, 0.05, h / 2), (w, 0.1, h), "City2_ConcreteDark")
    p.box((0, -0.01, lo / 2), (w, 0.04, lo), "City2_TileDark", bevel=0.004)
    p.box((0, -0.01, lo + (h - lo) / 2), (w, 0.04, h - lo), "City2_Tile", bevel=0.004)
    for i in range(1, int(w / 0.3)):
        p.box((-w / 2 + i * 0.3, -0.032, h / 2), (0.012, 0.01, h), "City2_Cable", bevel=0)
    for j in range(1, int(h / 0.3)):
        p.box((0, -0.032, j * 0.3), (w, 0.01, 0.012), "City2_Cable", bevel=0)
    if broken:   # tiles knocked off: bare concrete patches with ragged edges and a hanging sheet
        for k in range(4):
            x, z = -w / 2 + 0.4 + rng.random() * (w - 0.8), 0.3 + rng.random() * (h * 0.55)
            p.box((x, -0.04, z), (0.5 + rng.random() * 0.4, 0.02, 0.4 + rng.random() * 0.4), "City2_ConcreteDark", rot=(0, rng.random() * 20, 0), bevel=0)
    p.box((0, -0.03, lo), (w, 0.05, 0.05), "City2_Steel")
    p.box((0, -0.03, h - 0.04), (w, 0.07, 0.08), "City2_SteelDark")


p = Piece("Stn_TilePanel")
tile_wall(p, 2.4, 3.0)
P.append(p.finish())
p = Piece("Stn_TilePanelBroken")
tile_wall(p, 2.4, 3.0, broken=True, seed=7)
for k in range(5):
    p.lump((-0.9 + k * 0.5, -0.4, 0.12), (0.3, 0.25, 0.2), "City2_Tile" if k % 2 else "City2_ConcreteDark", 40 + k)
P.append(p.finish())

p = Piece("Stn_Pillar")
p.box((0, 0, 1.9), (0.6, 0.6, 3.8), "City2_Concrete")
p.box((0, 0, 0.5), (0.64, 0.64, 1.0), "City2_TileDark")
p.box((0, 0, 1.02), (0.68, 0.68, 0.05), "City2_Steel")
p.box((0, 0, 0.06), (0.8, 0.8, 0.12), "City2_ConcreteDark")
p.box((0, 0, 3.74), (0.8, 0.8, 0.12), "City2_ConcreteDark")
P.append(p.finish())

p = Piece("Stn_PlatformEdge")
p.box((0, 0.3, 0.55), (4.0, 1.4, 1.1), "City2_ConcreteDark")
p.box((0, -0.25, 1.11), (4.0, 0.5, 0.04), "City2_Hazard")
for i in range(20):
    p.box((-1.9 + i * 0.2, -0.25, 1.14), (0.1, 0.4, 0.02), "City2_HazardBlack")
p.box((0, 0.5, 1.1), (4.0, 0.9, 0.04), "City2_Concrete")
P.append(p.finish())

p = Piece("Stn_Bench")
p.box((0, 0, 0.45), (2.0, 0.5, 0.06), "City2_Steel")
p.box((0, 0.22, 0.8), (2.0, 0.05, 0.6), "City2_Steel", rot=(-8, 0, 0))
for x in (-0.9, 0.9):
    p.box((x, 0, 0.22), (0.06, 0.45, 0.44), "City2_SteelDark")
P.append(p.finish())

p = Piece("Stn_Turnstile")
p.box((0, 0, 0.55), (0.35, 0.9, 1.1), "City2_PaintGrey")
p.box((0, -0.3, 1.12), (0.37, 0.25, 0.04), "City2_LampGreen")
for i in range(3):
    p.rod((0.18, 0.0, 0.85), (0.18 + 0.45 * math.cos(i * 2.094), 0.45 * math.sin(i * 2.094) * 0.5, 0.85 + 0.45 * math.sin(i * 2.094) * 0.5), 0.02, "City2_Steel")
p.cyl((0.18, 0, 0.85), 0.04, 0.1, "City2_Steel")
P.append(p.finish())

p = Piece("Stn_TicketMachine")
p.box((0, 0, 0.9), (0.8, 0.5, 1.8), "City2_PaintBlue")
p.box((0, -0.26, 1.4), (0.5, 0.02, 0.4), "City2_Glass")
p.box((0, -0.26, 0.95), (0.3, 0.02, 0.2), "City2_LampGreen")
p.box((0, -0.26, 0.6), (0.4, 0.02, 0.06), "City2_SteelDark")
P.append(p.finish())

# escalator: a 6 m run rising 3 m, steps and two balustrades with handrails
p = Piece("Stn_Escalator")
L, H = 6.0, 3.0
ang = math.degrees(math.atan2(H, L))
for i in range(20):
    t = i / 19
    p.box((-L / 2 + 0.15 + t * (L - 0.3), 0, 0.12 + t * (H - 0.2)), (0.3, 1.0, 0.1), "City2_Steel", bevel=0.01)
for s in (-1, 1):
    p.box((0, s * 0.62, H / 2), (math.hypot(L, H), 0.1, 0.9), "City2_SteelDark", rot=(0, -ang, 0))
    p.box((0, s * 0.62, H / 2 + 0.55), (math.hypot(L, H), 0.08, 0.06), "City2_Rubber", rot=(0, -ang, 0))
p.box((0, 0, H / 2 - 0.3), (math.hypot(L, H), 1.4, 0.2), "City2_SteelDark", rot=(0, -ang, 0))
P.append(p.finish())

p = Piece("Stn_Stairs")   # 4 m run rising 2 m: concrete steps, steel handrails
for i in range(11):
    p.box((-2.0 + 0.18 + i * 0.364, 0, 0.09 + i * 0.18), (0.364, 1.8, 0.18 * (i + 1)), "City2_Concrete", bevel=0.01)
    p.box((-2.0 + 0.18 + i * 0.364, -0.9, 0.18 * (i + 1) + 0.005), (0.364, 0.02, 0.02), "City2_Hazard")
for y in (-0.88, 0.88):
    for i in range(0, 11, 2):
        p.rod((-2.0 + 0.2 + i * 0.364, y, 0.18 * (i + 1)), (-2.0 + 0.2 + i * 0.364, y, 0.18 * (i + 1) + 0.9), 0.025, "City2_Steel")
    p.rod((-1.8, y, 1.1), (2.0, y, 3.0 - 0.1), 0.03, "City2_Steel")
P.append(p.finish())

p = Piece("Ug_Rails")   # 3 m of track: two rails, sleepers, ballast
p.box((0, 0, 0.08), (3.0, 2.0, 0.16), "City2_ConcreteDark")
for i in range(6):
    p.box((-1.25 + i * 0.5, 0, 0.2), (0.22, 1.9, 0.1), "City2_Wood")
for y in (-0.72, 0.72):
    p.box((0, y, 0.33), (3.0, 0.07, 0.14), "City2_Steel")
    p.box((0, y, 0.27), (3.0, 0.16, 0.04), "City2_SteelDark")
p.box((0, 1.15, 0.28), (3.0, 0.1, 0.1), "City2_Copper")      # the live rail's cover
P.append(p.finish())

# tunnel segment: a 4 m ring of concrete arch, 6 m wide inside, 4.6 m to the crown
p = Piece("Ug_TunnelSegment")
Ri, Ro, z0, n = 3.0, 3.35, 1.8, 16
pts = [(Ri, 0), (Ro, 0), (Ro, z0)]
pts += [(Ro * math.cos(math.pi * k / n), z0 + Ro * math.sin(math.pi * k / n)) for k in range(1, n)]
pts += [(-Ro, z0), (-Ro, 0), (-Ri, 0), (-Ri, z0)]
pts += [(Ri * math.cos(math.pi - math.pi * k / n), z0 + Ri * math.sin(math.pi - math.pi * k / n)) for k in range(1, n)]
pts += [(Ri, z0)]
p.prism(pts, -2.0, 2.0, "City2_Concrete")
for k in range(5):   # the ring's ribs
    a = math.pi * (k + 0.5) / 5
    p.box((Ri * math.cos(a) * 0.98, 0, z0 + Ri * math.sin(a) * 0.98), (0.25, 4.1, 0.06), "City2_ConcreteDark", rot=(0, -math.degrees(a) + 90, 0))
for y in (-1.3, 0.1, 1.5):
    p.box((0, y, z0 + Ri - 0.12), (1.2, 0.08, 0.05), "City2_Tube")
P.append(p.finish())

p = Piece("Ug_TrainCarriage")   # 12 m, rounded ends, a row of windows and four doors, roof gear and two bogies
Lc, Wc, Hc = 12.0, 2.8, 2.7
p.box((0, 0, 0.35 + Hc / 2), (Lc, Wc, Hc), "City2_PaintGrey")
p.cyl((-Lc / 2, 0, 0.35 + Hc / 2), 1.4, Hc, "City2_PaintGrey", verts=16)
p.cyl((Lc / 2, 0, 0.35 + Hc / 2), 1.4, Hc, "City2_PaintGrey", verts=16)
for s in (-1, 1):
    for i in range(6):
        p.box((-4.7 + i * 1.9, s * (Wc / 2 + 0.005), 1.9), (1.0, 0.02, 0.85), "City2_Glass")
    for x in (-3.3, -1.2, 1.2, 3.3):
        p.box((x, s * (Wc / 2 + 0.01), 1.55), (0.9, 0.02, 2.0), "City2_SteelDark")
    p.box((0, s * (Wc / 2 + 0.005), 0.75), (Lc, 0.01, 0.2), "City2_PaintBlue")
p.box((0, 0, 0.35 + Hc + 0.12), (Lc - 1.0, 1.6, 0.24), "City2_SteelDark")
for x in (-4.0, 4.0):
    p.box((x, 0, 0.18), (2.4, 2.0, 0.32), "City2_SteelDark")
    for dx in (-0.8, 0.8):
        for s in (-1, 1):
            p.cyl((x + dx, s * 0.95, 0.3), 0.3, 0.12, "City2_Steel", axis="y", verts=14)
P.append(p.finish())

p = Piece("Ug_CableRun")   # a 4 m tray with a bundle of cables and brackets
p.box((0, 0, 0.0), (4.0, 0.5, 0.05), "City2_SteelDark")
p.box((0, 0.24, 0.12), (4.0, 0.03, 0.2), "City2_SteelDark")
p.box((0, -0.24, 0.12), (4.0, 0.03, 0.2), "City2_SteelDark")
rng = random.Random(3)
for k in range(7):
    y = -0.2 + k * 0.067
    p.rod((-2.0, y, 0.06 + rng.random() * 0.06), (2.0, y + rng.random() * 0.03, 0.06 + rng.random() * 0.06), 0.022, "City2_Cable" if k % 3 else "City2_Copper")
for x in (-1.5, 0, 1.5):
    p.box((x, 0, 0.14), (0.06, 0.55, 0.03), "City2_Steel")
P.append(p.finish())

p = Piece("Ug_PipeRun")
for i, (y, z, r, m) in enumerate(((0, 0.12, 0.12, "City2_SteelDark"), (0.28, 0.1, 0.09, "City2_Rust"), (-0.26, 0.09, 0.08, "City2_PaintGrey"))):
    p.cyl((0, y, z), r, 4.0, m, axis="x", verts=12)
for x in (-1.6, 0, 1.6):
    p.box((x, 0, 0.0), (0.1, 0.75, 0.04), "City2_Steel")
P.append(p.finish())

p = Piece("Ug_TubeFixture")
p.box((0, 0, 0.0), (1.3, 0.16, 0.05), "City2_SteelDark")
p.box((0, -0.02, -0.04), (1.2, 0.08, 0.04), "City2_Tube")
for x in (-0.5, 0.5):
    p.rod((x, 0, 0.0), (x, 0, 0.45), 0.012, "City2_Steel")
P.append(p.finish())

p = Piece("Ug_Sign")   # icon-only: an arrow on a green panel and a running figure drawn from primitives
p.box((0, 0, 0.25), (1.2, 0.06, 0.5), "City2_PaintGreen")
p.box((-0.3, -0.04, 0.25), (0.45, 0.02, 0.07), "City2_PaintWhite")
p.prism([(0.0, 0.1), (0.2, 0.0), (0.0, -0.1)], -0.05, -0.03, "City2_PaintWhite").location = (-0.05, 0, 0.25)
p.cyl((0.35, -0.04, 0.37), 0.05, 0.02, "City2_PaintWhite", axis="y", verts=10)
p.rod((0.35, -0.04, 0.32), (0.35, -0.04, 0.15), 0.02, "City2_PaintWhite")
p.rod((0.35, -0.04, 0.32), (0.45, -0.04, 0.22), 0.015, "City2_PaintWhite")
p.rod((0.35, -0.04, 0.15), (0.43, -0.04, 0.06), 0.015, "City2_PaintWhite")
p.rod((0.35, -0.04, 0.15), (0.27, -0.04, 0.06), 0.015, "City2_PaintWhite")
for x in (-0.5, 0.5):
    p.rod((x, 0, 0.5), (x, 0, 0.8), 0.01, "City2_Steel")
P.append(p.finish())

for i in range(2):
    p = Piece(f"Ug_Rubble{i + 1}")
    rng = random.Random(70 + i)
    for k in range(3 + i):
        p.lump(((rng.random() - 0.5) * 0.8, (rng.random() - 0.5) * 0.4, 0.12), (0.4 + rng.random() * 0.4, 0.3 + rng.random() * 0.3, 0.25 + rng.random() * 0.2), ("City2_Tile", "City2_Concrete", "City2_ConcreteDark")[k % 3], 90 + i * 9 + k)
    p.rod((0.1, 0, 0.2), (0.25, 0.1, 0.8), 0.012, "City2_Rust")
    P.append(p.finish())

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "UndergroundKit.blend"))
K.export_and_sheet(P, os.path.join(ROOT, "Assets", "Resources", "RivetCity", "UndergroundKit.fbx"), SHEETS, "ug", cell=420)
print("KIT ug pieces:", len(P))
