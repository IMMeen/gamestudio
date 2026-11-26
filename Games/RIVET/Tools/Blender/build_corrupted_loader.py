"""Builds the Corrupted Robot, variant A "Heavy Loader" (Art/Concept/CorruptedRobot_Concept_v0.1.png), rigs it and
exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_corrupted_loader.py -- <project_root>

Writes:
  Art/Blender/CorruptedRobot_Loader.blend          editable source
  Assets/Art/Models/CorruptedRobot_Loader.fbx      what the game uses (static: ALWAYS run anim_corrupted_loader.py
                                                   next, which re-exports it with the four animation clips)

Design: a 1.45 m warehouse loader robot gone to rust. Top-heavy and hunched: the torso pitches forward over an
accordion waist, the head hangs low and forward between two big pauldrons with a vented hump behind it, and long
arms hang in front, the right one (viewer's left) dragging its three-claw hand along the floor. Faded loader yellow
paint over a dark frame, rust and grime patches (assigned per face from noise, so no textures are needed), a torn
chest panel over wiring, a missing chunk of the right pauldron, and in the visor one cracked optic glowing a dim
sickly olive beside a dead one. The optic material is CorruptedRobot_Sensor: the game can raise its emission when the
robot senses energy (idle #8E9E36, sensing #C9DA55 on the concept sheet).

Faces the camera along Blender -Y, up +Z, feet on z = 0. One skinned mesh, rigidly weighted (every vertex 100% to
one bone: it is a machine). Objects:
  CorruptedRobot_Loader_Rig   armature (bones listed in BONES below)
    CorruptedRobot_Loader     the mesh
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HEIGHT = 1.45            # metres = Unity units (game px / 100)

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "CorruptedRobot_Loader.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "CorruptedRobot_Loader.fbx")
os.makedirs(os.path.dirname(blend_path), exist_ok=True)
tex_path = os.path.join(root, "Assets", "Art", "Textures", "CorruptedRobot_Loader_Albedo.png")
for d in (os.path.dirname(blend_path), os.path.dirname(fbx_path), os.path.dirname(tex_path)):
    os.makedirs(d, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def srgb(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(name, hexcol, metallic=0.1, rough=0.85, emit=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    rgb = srgb(hexcol)
    b.inputs["Base Color"].default_value = (*rgb, 1.0)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*srgb(emit), 1.0)
        b.inputs["Emission Strength"].default_value = strength
    m.diffuse_color = (*rgb, 1.0)
    return m


# palette: the concept sheet's swatches (matte: rough, barely metallic, like the v0.2.8 SurfaceMatte pass)
PAINT = material("CorruptedRobot_LoaderPaint", "B98A2E", 0.15, 0.8)        # Rivet's hazard yellow, faded
FRAME = material("CorruptedRobot_Frame", "2C2F33", 0.3, 0.75)
STEEL = material("CorruptedRobot_Steel", "767B81", 0.3, 0.7)
RUBBER = material("CorruptedRobot_Rubber", "1B1B1D", 0.0, 0.9)
CAVITY = material("CorruptedRobot_Cavity", "120F0D", 0.0, 0.95)
HAZ_K = material("CorruptedRobot_HazardBlack", "1A1816", 0.0, 0.85)
COPPER = material("CorruptedRobot_Copper", "C76B38", 0.3, 0.6)
WIRE_K = material("CorruptedRobot_WireBlack", "1C1C1E", 0.0, 0.8)
WIRE_R = material("CorruptedRobot_WireRed", "8E3A2A", 0.0, 0.8)
LENS_DEAD = material("CorruptedRobot_LensDead", "23272B", 0.0, 0.4)
SENSOR = material("CorruptedRobot_Sensor", "8E9E36", 0.0, 0.5, emit="8E9E36", strength=2.5)

# Rust, grime and pitting are painted procedurally (shader below) and baked into one albedo texture, so the mesh
# stays light. Per material: how rusty (0 = none).
RUSTABLE = {PAINT: 1.0, FRAME: 0.75, STEEL: 0.8, RUBBER: 0.0, HAZ_K: 0.9}
RUST_HEX, RUST_DEEP_HEX, RUST_BLOOM_HEX, GRIME_HEX = "8A3A17", "4A1C0B", "B4582A", "2A1D15"
TEX = 2048

BONES = [  # name, head, tail, parent
    ("Root", (0, 0, 0), (0, 0, 0.15), None),
    ("Hips", (0, 0.0, 0.62), (0, 0.0, 0.80), "Root"),
    ("Spine", (0, 0.0, 0.80), (0, -0.06, 1.00), "Hips"),
    ("Chest", (0, -0.06, 1.00), (0, -0.20, 1.24), "Spine"),
    ("Neck", (0, -0.20, 1.20), (0, -0.30, 1.26), "Chest"),
    ("Head", (0, -0.30, 1.26), (0, -0.34, 1.40), "Neck"),
    ("Shoulder.L", (0.12, -0.14, 1.22), (0.47, -0.14, 1.26), "Chest"),
    ("UpperArm.L", (0.47, -0.14, 1.26), (0.585, -0.21, 0.92), "Shoulder.L"),
    ("LowerArm.L", (0.585, -0.21, 0.92), (0.60, -0.26, 0.55), "UpperArm.L"),
    ("Hand.L", (0.60, -0.26, 0.55), (0.60, -0.28, 0.28), "LowerArm.L"),
    ("Shoulder.R", (-0.12, -0.14, 1.22), (-0.47, -0.14, 1.24), "Chest"),
    ("UpperArm.R", (-0.47, -0.14, 1.24), (-0.58, -0.22, 0.83), "Shoulder.R"),
    ("LowerArm.R", (-0.58, -0.22, 0.83), (-0.545, -0.29, 0.34), "UpperArm.R"),
    ("Hand.R", (-0.545, -0.29, 0.34), (-0.545, -0.31, 0.04), "LowerArm.R"),
    ("UpperLeg.L", (0.18, 0.0, 0.66), (0.22, -0.07, 0.47), "Hips"),
    ("LowerLeg.L", (0.22, -0.07, 0.47), (0.225, 0.0, 0.12), "UpperLeg.L"),
    ("Foot.L", (0.225, 0.0, 0.12), (0.235, -0.20, 0.04), "LowerLeg.L"),
    ("UpperLeg.R", (-0.18, 0.0, 0.66), (-0.24, -0.07, 0.465), "Hips"),
    ("LowerLeg.R", (-0.24, -0.07, 0.465), (-0.245, 0.0, 0.12), "UpperLeg.R"),
    ("Foot.R", (-0.245, 0.0, 0.12), (-0.26, -0.20, 0.04), "LowerLeg.R"),
]
BONE_NAMES = [b[0] for b in BONES]

# ---------------------------------------------------------------- mesh builder
bm = bmesh.new()
dl = bm.verts.layers.deform.verify()
SLOTS = []


def slot(m):
    if m not in SLOTS:
        SLOTS.append(m)
    return SLOTS.index(m)


def finish(verts, faces, m, bone, smooth=True):
    gi = BONE_NAMES.index(bone)
    for v in verts:
        v[dl][gi] = 1.0
    for f in faces:
        f.material_index = slot(m)
        f.smooth = smooth
    return faces


def faces_of(verts):
    return list({f for v in verts for f in v.link_faces})


def rbox(center, size, r, m, bone, rot=None, spacing=0.14, shape=None, smooth=True):
    """Rounded box built from per-face grids (even face size, so the rust noise has something to land on).
    shape(p, h) may reshape the local point before it is placed (tapers)."""
    hx, hy, hz = (s / 2 for s in size)
    h = (hx, hy, hz)
    r = 0.0 if min(size) < 0.03 else min(r, min(h) * 0.95)

    def coords(hh):
        bev = [-hh + r * (1 - math.cos(math.radians(a))) for a in ((0, 45) if r > 0 else (0,))]
        lo, hi = -hh + r, hh - r
        n = max(1, round((hi - lo) / spacing))
        mid = [lo + (hi - lo) * i / n for i in range(n + 1)] if hi - lo > 1e-6 else [0.0]
        return sorted({round(c, 7) for c in bev + mid + [-c for c in bev]})

    C = [coords(hh) for hh in h]
    n = [len(c) - 1 for c in C]
    verts = {}

    def vert(p):
        key = tuple(round(c, 6) for c in p)
        if key not in verts:
            verts[key] = bm.verts.new(p)
        return verts[key]

    faces = []
    for ax in range(3):
        u, w = [a for a in range(3) if a != ax]
        for sgn in (-1, 1):
            grid = []
            for i in range(n[u] + 1):
                row = []
                for j in range(n[w] + 1):
                    p = [0.0, 0.0, 0.0]
                    p[ax] = sgn * h[ax]
                    p[u] = C[u][i]
                    p[w] = C[w][j]
                    row.append(vert(p))
                grid.append(row)
            for i in range(n[u]):
                for j in range(n[w]):
                    q = (grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])
                    faces.append(bm.faces.new(q))
    vs = list(verts.values())
    for v in vs:
        p = Vector(v.co)
        inner = Vector([max(-(h[k] - r), min(h[k] - r, p[k])) for k in range(3)])
        d = p - inner
        if d.length > 1e-9:
            p = inner + d.normalized() * r
        if shape:
            p = shape(p, h)
        v.co = p
    mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4))
    bmesh.ops.transform(bm, matrix=mtx, verts=vs)
    for f in faces:
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - Vector(center)) < 0:
            f.normal_flip()
    return finish(vs, faces, m, bone, smooth)


def tube(p1, p2, r1, m, bone, r2=None, segs=12, ring=0.3, caps=True, smooth=True):
    p1, p2 = Vector(p1), Vector(p2)
    r2 = r1 if r2 is None else r2
    d = p2 - p1
    q = d.normalized().to_track_quat("Z", "Y").to_matrix()
    nr = max(1, round(d.length / ring))
    rings = []
    for i in range(nr + 1):
        t = i / nr
        rr = r1 + (r2 - r1) * t
        c = p1 + d * t
        rings.append([bm.verts.new(c + q @ Vector((rr * math.cos(2 * math.pi * k / segs), rr * math.sin(2 * math.pi * k / segs), 0)))
                      for k in range(segs)])
    faces = []
    for i in range(nr):
        for k in range(segs):
            k2 = (k + 1) % segs
            faces.append(bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k])))
    if caps:
        faces.append(bm.faces.new(list(reversed(rings[0]))))
        faces.append(bm.faces.new(rings[-1]))
    for f in faces:
        f.normal_update()
    vs = [v for r in rings for v in r]
    fs = finish(vs, faces, m, bone, smooth)
    if caps:
        fs[-1].smooth = fs[-2].smooth = False
    return fs


def bent(points, r, m, bone, r_end=None, segs=8):
    """A tube through several points (wires, hoses, claws), tapering from r to r_end."""
    r_end = r if r_end is None else r_end
    n = len(points) - 1
    out = []
    for i in range(n):
        a = r + (r_end - r) * i / n
        b = r + (r_end - r) * (i + 1) / n
        out += tube(points[i], points[i + 1], a, m, bone, r2=b, segs=segs, ring=1.0)
        if i < n - 1:
            out += ball(points[i + 1], b, m, bone, u=segs, v=6)
    return out


def ball(c, r, m, bone, scale=(1, 1, 1), u=16, v=10, rot=None):
    mtx = Matrix.Translation(c) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*scale, 1))
    g = bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r, matrix=mtx)
    return finish(g["verts"], faces_of(g["verts"]), m, bone)


def flat_poly(pts, m, bone):
    """A flat fan (star-shaped outline) for proud plates such as the torn cavity."""
    pts = [Vector(p) for p in pts]
    c = sum(pts, Vector()) / len(pts)
    cv = bm.verts.new(c)
    vs = [bm.verts.new(p) for p in pts]
    faces = [bm.faces.new((cv, vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
    return finish(vs + [cv], faces, m, bone, smooth=False)


def bolt(p, nrm, m, bone, r=0.012):
    nrm = Vector(nrm).normalized()
    return tube(Vector(p) - nrm * 0.004, Vector(p) + nrm * 0.008, r, m, bone, segs=6, smooth=False)


def frame_of(rot):
    """Unit axes (x, y, z) of a rotation matrix."""
    m3 = rot.to_3x3()
    return m3.col[0], m3.col[1], m3.col[2]


# ---------------------------------------------------------------- body
LEAN = math.radians(22)                     # upper body pitched forward (top toward -Y, the camera)
PIV = Vector((0, 0.0, 0.84))
UP = Matrix.Translation(PIV) @ Matrix.Rotation(LEAN, 4, "X") @ Matrix.Translation(-PIV)


def up(p):
    """A point designed on the upright torso, placed on the leaning one."""
    return UP @ Vector(p)


# feet
for sx, bone in ((1, "Foot.L"), (-1, "Foot.R")):
    rbox((sx * 0.245, -0.06, 0.06), (0.30, 0.38, 0.12), 0.035, FRAME, bone,
         shape=lambda p, h: Vector((p.x, p.y, p.z - max(0, -p.y - 0.05) * 0.25 * (p.z + h[2]) / (2 * h[2]))))
    rbox((sx * 0.245, -0.06, 0.008), (0.31, 0.39, 0.02), 0.008, RUBBER, bone, spacing=0.08)
    for k in (-1, 1):
        bolt((sx * 0.245 + k * 0.08, -0.25, 0.07), (0, -1, 0.3), STEEL, bone)
# shins (paint shells, flat front), piston rods behind, knees
for sx, bone, kn in ((1, "LowerLeg.L", (0.22, -0.07, 0.47)), (-1, "LowerLeg.R", (-0.24, -0.07, 0.465))):
    x = kn[0]
    rot = Matrix.Rotation(math.atan2(-0.07, 0.35), 4, "X")
    rbox((x, -0.035, 0.29), (0.16, 0.17, 0.36), 0.03, PAINT, bone, rot=rot,
         shape=lambda p, h: Vector((p.x * (1 + 0.12 * (p.z / h[2])), p.y, p.z)))
    tube((x, 0.07, 0.14), (x, 0.03, 0.42), 0.016, STEEL, bone, segs=8)
    tube((x, 0.07, 0.10), (x, 0.07, 0.22), 0.026, FRAME, bone, segs=8)
    for k in (-1, 1):
        bolt((x + k * 0.045, -0.13, 0.42), (0, -1, 0), FRAME, bone)
for sx, bone, hp, kn in ((1, "UpperLeg.L", (0.18, 0, 0.66), (0.22, -0.07, 0.47)), (-1, "UpperLeg.R", (-0.18, 0, 0.66), (-0.24, -0.07, 0.465))):
    tube(hp, kn, 0.075, FRAME, bone, r2=0.068, segs=12)
    ball(kn, 0.082, STEEL, "LowerLeg.L" if sx > 0 else "LowerLeg.R", u=16, v=10)
    bolt(Vector(kn) + Vector((0, -0.08, 0)), (0, -1, 0), FRAME, "LowerLeg.L" if sx > 0 else "LowerLeg.R", r=0.02)
# a torn plate on the left shin (viewer's right) with wiring inside
flat_poly([(0.16, -0.128, 0.36), (0.20, -0.130, 0.38), (0.27, -0.129, 0.355), (0.275, -0.127, 0.27), (0.23, -0.125, 0.25), (0.175, -0.126, 0.285)],
          CAVITY, "LowerLeg.L")
bent([(0.19, -0.133, 0.36), (0.21, -0.14, 0.31), (0.195, -0.136, 0.26)], 0.007, COPPER, "LowerLeg.L")
bent([(0.245, -0.133, 0.365), (0.235, -0.142, 0.31), (0.255, -0.137, 0.265)], 0.006, WIRE_R, "LowerLeg.L")

# pelvis and accordion waist
rbox((0, 0.0, 0.69), (0.48, 0.34, 0.17), 0.04, FRAME, "Hips",
     shape=lambda p, h: Vector((p.x * (1 - 0.18 * max(0, -p.z) / h[2]), p.y, p.z)))
for k in (-1, 1):
    bolt((k * 0.18, -0.172, 0.73), (0, -1, 0), STEEL, "Hips", r=0.014)
for i in range(5):
    z = 0.78 + i * 0.026
    tube((0, 0, z), (0, 0, z + 0.024), 0.115 if i % 2 else 0.125, RUBBER, "Spine", segs=16)
bent([(-0.10, -0.09, 0.93), (-0.16, -0.12, 0.84), (-0.14, -0.10, 0.76)], 0.016, WIRE_K, "Spine")
bent([(0.07, -0.10, 0.93), (0.15, -0.13, 0.82), (0.10, -0.12, 0.74)], 0.011, COPPER, "Spine")


# torso: designed upright (z 0.86..1.38, front at y = -0.19), wider at the top, then leaned forward
def torso_shape(p, h):
    t = (p.z + h[2]) / (2 * h[2])                    # 0 bottom .. 1 top
    sx = 0.64 + 0.36 * min(1, t * 1.6)               # narrow waist flaring to the chest
    return Vector((p.x * sx, p.y, p.z))


T_C, T_S = Vector((0, 0, 1.12)), (0.86, 0.38, 0.52)
rbox(UP @ T_C, T_S, 0.06, PAINT, "Chest", rot=Matrix.Rotation(LEAN, 4, "X"), shape=torso_shape)
FY = -0.19 - 0.004                                     # just proud of the torso front


def half_w(z):
    t = (z - (T_C.z - T_S[2] / 2)) / T_S[2]
    return 0.43 * (0.64 + 0.36 * min(1, t * 1.6)) - 0.06


# hazard band remnant across the lower chest: black chevrons on the yellow paint, a couple chipped away
zb0, zb1 = 0.94, 1.01
lim = half_w(zb0) - 0.01
sw = 0.036
k = 0
x = -lim
while x < lim:
    if k % 2 == 1 and k not in (7, 15):
        a, b = x, min(x + sw, lim)
        quad = [(a, FY, zb0), (b, FY, zb0), (min(b + 0.035, lim), FY, zb1), (min(a + 0.035, lim), FY, zb1)]
        if quad[2][0] - quad[3][0] > 0.004:
            flat_poly([up(p) for p in quad], HAZ_K, "Chest")
    x += sw
    k += 1
# chest vent, seam, bolts
for i in range(5):
    z = 1.30 - i * 0.03
    rbox(up((0, FY - 0.004, z)), (0.22, 0.01, 0.014), 0.004, CAVITY, "Chest", rot=Matrix.Rotation(LEAN, 4, "X"), spacing=0.3)
rbox(up((0, FY - 0.002, 1.06)), (2 * half_w(1.06) + 0.08, 0.006, 0.008), 0.002, CAVITY, "Chest", rot=Matrix.Rotation(LEAN, 4, "X"), spacing=0.4)
for xb in (-0.24, -0.12, 0.0, 0.12, 0.24):
    bolt(up((xb, FY, 0.915)), UP.to_3x3() @ Vector((0, -1, 0)), FRAME, "Chest")
# the torn chest panel (viewer's right): a dark hole with ribs, wires spilling out, and two bent-out flaps
cav = [(0.14, 1.27), (0.24, 1.30), (0.33, 1.285), (0.345, 1.20), (0.31, 1.19), (0.325, 1.12), (0.22, 1.10), (0.18, 1.15), (0.145, 1.13)]
flat_poly([up((x, FY - 0.003, z)) for x, z in cav], CAVITY, "Chest")
for z in (1.25, 1.17):
    tube(up((0.16, FY - 0.006, z)), up((0.32, FY - 0.006, z + 0.01)), 0.009, FRAME, "Chest", segs=6)
bent([up((0.20, FY - 0.01, 1.27)), up((0.24, FY - 0.03, 1.18)), up((0.215, FY - 0.03, 1.08)), up((0.23, FY - 0.02, 1.03))], 0.011, COPPER, "Chest")
bent([up((0.27, FY - 0.01, 1.28)), up((0.255, FY - 0.035, 1.19)), up((0.28, FY - 0.03, 1.11))], 0.009, WIRE_R, "Chest")
bent([up((0.31, FY - 0.01, 1.27)), up((0.30, FY - 0.04, 1.18)), up((0.33, FY - 0.035, 1.09)), up((0.31, FY - 0.03, 1.03))], 0.012, WIRE_K, "Chest")
for (x0, z0, x1, z1, tilt) in ((0.33, 1.285, 0.39, 1.31, 35), (0.22, 1.10, 0.28, 1.075, -30)):
    rot = Matrix.Rotation(LEAN, 4, "X") @ Matrix.Rotation(math.radians(tilt), 4, "Y") @ Matrix.Rotation(math.radians(-25), 4, "X")
    rbox(up(((x0 + x1) / 2, FY - 0.02, (z0 + z1) / 2)), (0.07, 0.006, 0.04), 0.003, PAINT, "Chest", rot=rot)
# panel cracks on the viewer's left
for a, b in (((-0.28, 1.36), (-0.24, 1.31)), ((-0.24, 1.31), (-0.255, 1.27)), ((-0.255, 1.27), (-0.21, 1.23))):
    tube(up((a[0], FY - 0.001, a[1])), up((b[0], FY - 0.001, b[1])), 0.0035, CAVITY, "Chest", segs=4)

# hump on the upper back with vents and a battery box
hrot = Matrix.Rotation(LEAN + math.radians(10), 4, "X")
rbox(up((0, 0.10, 1.40)), (0.66, 0.30, 0.16), 0.06, FRAME, "Chest", rot=hrot)
for i in range(5):
    rbox(up((0, 0.07 + i * 0.04, 1.487)), (0.30, 0.016, 0.01), 0.004, CAVITY, "Chest", rot=hrot, spacing=0.5)
rbox(up((0, 0.235, 1.18)), (0.40, 0.08, 0.30), 0.025, FRAME, "Chest", rot=Matrix.Rotation(LEAN, 4, "X"))
for xb in (-0.12, 0.0, 0.12):
    tube(up((xb, 0.277, 1.10)), up((xb, 0.277, 1.26)), 0.012, WIRE_K if xb else COPPER, "Chest", segs=6)

# head: hangs low and forward between the shoulders
HC = Vector((0.0, -0.36, 1.285))
hr = Matrix.Rotation(math.radians(8), 4, "X") @ Matrix.Rotation(math.radians(-4), 4, "Y")
rbox(HC, (0.34, 0.23, 0.20), 0.035, PAINT, "Head", rot=hr,
     shape=lambda p, h: Vector((p.x * (1 - 0.1 * max(0, -p.z) / h[2]), p.y, p.z)))
ax, ay, az = frame_of(hr)


def hp(x, y, z):
    return HC + ax * x + ay * y + az * z


rbox(hp(0, -0.118, 0.005), (0.27, 0.008, 0.09), 0.01, CAVITY, "Head", rot=hr, spacing=0.4)   # visor slot
tube(hp(-0.06, -0.119, 0.005), hp(-0.06, -0.130, 0.005), 0.034, SENSOR, "Head", segs=20)        # live optic
tube(hp(-0.06, -0.117, 0.005), hp(-0.06, -0.128, 0.005), 0.042, FRAME, "Head", segs=20, caps=False)
tube(hp(0.06, -0.119, 0.005), hp(0.06, -0.127, 0.005), 0.028, LENS_DEAD, "Head", segs=16)        # dead optic
tube(hp(0.06, -0.117, 0.005), hp(0.06, -0.126, 0.005), 0.035, FRAME, "Head", segs=16, caps=False)
for a, b in (((-0.09, 0.0), (-0.065, 0.004)), ((-0.065, 0.004), (-0.055, 0.026)), ((-0.055, 0.026), (-0.042, 0.014)),
             ((-0.042, 0.014), (-0.03, 0.018)), ((-0.065, 0.004), (-0.06, -0.025)), ((0.04, 0.012), (0.075, -0.01)), ((0.058, 0.024), (0.075, -0.01))):
    tube(hp(a[0], -0.1315, a[1] + 0.005), hp(b[0], -0.1315, b[1] + 0.005), 0.0024, CAVITY, "Head", segs=4)
rbox(hp(0.08, 0.0, 0.115), (0.09, 0.07, 0.05), 0.01, FRAME, "Head", rot=hr, spacing=0.2)        # smashed work lamp
for dx in (-0.02, 0.02):
    tube(hp(0.08 + dx, -0.036, 0.10), hp(0.08 + dx * 1.6, -0.05, 0.145), 0.004, STEEL, "Head", segs=4)
tube(up((0, -0.17, 1.24)), HC + ay * 0.06, 0.05, RUBBER, "Neck", segs=12)                        # neck

# pauldrons; the right one (viewer's left) has a chunk bitten out
for sx, bone in ((1, "Shoulder.L"), (-1, "Shoulder.R")):
    c = Vector((sx * 0.47, -0.13, 1.30 if sx > 0 else 1.285))
    rot = Matrix.Rotation(math.radians(-sx * 12), 4, "Y") @ Matrix.Rotation(math.radians(12), 4, "X")
    mtx = Matrix.Translation(c) @ rot @ Matrix.Diagonal((0.19, 0.20, 0.15, 1))
    g = bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=14, radius=1.0, matrix=mtx)
    fs = faces_of(g["verts"])
    if sx < 0:
        inv = mtx.inverted()
        drop = [f for f in fs if (lambda d: d.z > 0.15 and d.x < -0.2 and d.y < 0.2)((inv @ f.calc_center_median()).normalized())]
        bmesh.ops.delete(bm, geom=drop, context="FACES")
        fs = [f for f in fs if f.is_valid]
        mi = Matrix.Translation(c) @ rot @ Matrix.Diagonal((0.17, 0.18, 0.13, 1))
        gi = bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=12, radius=1.0, matrix=mi)
        finish(gi["verts"], faces_of(gi["verts"]), CAVITY, bone)
        bent([c + Vector((-0.12, -0.05, 0.10)), c + Vector((-0.15, -0.10, 0.03)), c + Vector((-0.13, -0.09, -0.06))], 0.008, COPPER, bone)
    finish([v for v in g["verts"] if v.is_valid], fs, PAINT, bone)
    for d in ((0.0, -0.95, 0.3), (0.6, -0.7, 0.2) if sx > 0 else (-0.2, -0.8, -0.5), (0.0, -0.6, -0.75)):
        dv = Vector(d).normalized()
        bolt(mtx @ dv, rot.to_3x3() @ dv, FRAME, bone, r=0.014)
    ball(c + Vector((0, 0, -0.04)), 0.09, FRAME, bone)

# arms: (shoulder, elbow, wrist, hand end); right (viewer's left, -X) is the long one that drags
ARMS = {
    "L": ((0.47, -0.14, 1.26), (0.585, -0.21, 0.92), (0.60, -0.26, 0.55), 0.28, 1),
    "R": ((-0.47, -0.14, 1.24), (-0.58, -0.22, 0.83), (-0.545, -0.29, 0.34), 0.03, -1),
}
for side, (sh, el, wr, hand_z, sx) in ARMS.items():
    sh, el, wr = Vector(sh), Vector(el), Vector(wr)
    tube(sh, el, 0.07, FRAME, f"UpperArm.{side}", r2=0.065)
    ball(el, 0.083, STEEL, f"LowerArm.{side}")
    bolt(el + Vector((0, -0.082, 0)), (0, -1, 0), FRAME, f"LowerArm.{side}", r=0.022)
    # forearm: a tapered paint shell with a flat front, along elbow->wrist
    d = wr - el
    zl = (-d).normalized()                                   # local +Z up the forearm, local -Y faces the camera
    yl = (Vector((0, 1, 0)) - zl * zl.y).normalized()
    rot = Matrix((yl.cross(zl), yl, zl)).transposed().to_4x4()
    mid = (el + wr) / 2
    rbox(mid, (0.20, 0.17, d.length + 0.03), 0.035, PAINT, f"LowerArm.{side}", rot=rot,
         shape=lambda p, h: Vector((p.x * (0.84 + 0.16 * (p.z + h[2]) / (2 * h[2])), p.y * (0.88 + 0.12 * (p.z + h[2]) / (2 * h[2])), p.z)))
    fx, fy, fz = frame_of(rot)
    front = mid - fy * 0.088
    if side == "R":
        # hazard chevrons on the forearm front, and a hydraulic hose from shoulder to wrist
        for i in range(4):
            o = -0.07 + i * 0.045
            q = [front + fx * o + fz * 0.03, front + fx * (o + 0.022) + fz * 0.03, front + fx * (o + 0.036) + fz * 0.07, front + fx * (o + 0.014) + fz * 0.07]
            flat_poly([p - fy * 0.002 for p in q], HAZ_K, f"LowerArm.{side}")
        bent([sh + Vector((0.03, -0.09, -0.02)), sh + Vector((0.08, -0.13, -0.30)), el + Vector((0.07, -0.10, -0.12)), wr + Vector((0.06, -0.08, 0.08))],
             0.016, WIRE_K, f"LowerArm.{side}")
    else:
        cav = [(-0.05, 0.10), (0.02, 0.12), (0.065, 0.09), (0.06, -0.02), (0.01, -0.04), (-0.05, -0.01)]
        flat_poly([front - fy * 0.004 + fx * a + fz * b for a, b in cav], CAVITY, f"LowerArm.{side}")
        bent([front - fy * 0.008 + fx * -0.02 + fz * 0.09, front - fy * 0.02 + fx * 0.0 + fz * 0.03, front - fy * 0.012 + fx * -0.025 + fz * -0.03], 0.007, COPPER, f"LowerArm.{side}")
        bent([front - fy * 0.008 + fx * 0.035 + fz * 0.09, front - fy * 0.02 + fx * 0.03 + fz * 0.03, front - fy * 0.012 + fx * 0.045 + fz * -0.03], 0.009, WIRE_K, f"LowerArm.{side}")
    # wrist, palm, three claws
    hand = f"Hand.{side}"
    ball(wr, 0.06, FRAME, hand)
    palm_c = Vector((wr.x, wr.y - 0.01, wr.z - 0.085))
    rbox(palm_c, (0.19, 0.13, 0.12), 0.03, FRAME, hand)
    bolt(palm_c + Vector((0, -0.066, 0)), (0, -1, 0), STEEL, hand)
    tip_z = hand_z
    for i, ox in enumerate((-0.07, 0.0, 0.07)):
        base = palm_c + Vector((ox, -0.01, -0.05))
        length = (palm_c.z - 0.05 - tip_z)
        if side == "L" and i == 2:      # the snapped finger, with a frayed wire
            bent([base, base + Vector((0.005, -0.01, -0.04))], 0.02, STEEL, hand, r_end=0.018)
            bent([base + Vector((0.005, -0.015, -0.03)), base + Vector((0.012, -0.03, -0.07)), base + Vector((0.0, -0.02, -0.10))], 0.004, COPPER, hand)
            continue
        spread = ox * 0.4
        bent([base, base + Vector((spread, -0.03, -length * 0.5)), base + Vector((spread * 1.4, -0.015, -length * 0.85)), base + Vector((spread * 1.2, 0.03, -length))],
             0.022, STEEL, hand, r_end=0.006, segs=8)

# ---------------------------------------------------------------- object, scale, rig
me = bpy.data.meshes.new("CorruptedRobot_Loader")
bm.normal_update()
bm.to_mesh(me)
bm.free()
for m in SLOTS:
    me.materials.append(m)
ob = bpy.data.objects.new("CorruptedRobot_Loader", me)
scene.collection.objects.link(ob)
for name in BONE_NAMES:
    ob.vertex_groups.new(name=name)

zs = [v.co.z for v in me.vertices]
s = HEIGHT / (max(zs) - min(zs))
me.transform(Matrix.Translation((0, 0, -min(zs) * s)) @ Matrix.Scale(s, 4))
tris = sum(len(p.vertices) - 2 for p in me.polygons)


# ---------------------------------------------------------------- UVs and the baked albedo
def rust_shader(m, amount):
    """Base colour -> rust patches (deeper at their cores, orange bloom inside), pitting, vertical grime streaks and
    AO grime in the crevices. All in object space (metres), so patch size is the same on every part."""
    nt = m.node_tree
    N = nt.nodes
    L = nt.links
    bsdf = N["Principled BSDF"]
    base = tuple(bsdf.inputs["Base Color"].default_value)

    def math_(op, a, b, clamp=False):
        n = N.new("ShaderNodeMath")
        n.operation = op
        n.use_clamp = clamp
        for i, x in enumerate((a, b)):
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                L.new(x, n.inputs[i])
        return n.outputs[0]

    def ramp(x, lo, hi):                           # smooth 0..1 between lo and hi
        n = N.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        n.clamp = True
        L.new(x, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = lo, hi
        return n.outputs["Result"]

    def mixc(fac, a, b):
        n = N.new("ShaderNodeMix")
        n.data_type = "RGBA"
        n.clamp_result = True
        for sock, x in ((n.inputs[0], fac), (n.inputs[6], a), (n.inputs[7], b)):
            if isinstance(x, (int, float, tuple)):
                sock.default_value = x
            else:
                L.new(x, sock)
        return n.outputs[2]

    def noise_tex(vec, scale, detail, rough=0.55):
        n = N.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        L.new(vec, n.inputs["Vector"])
        return n.outputs["Fac"]

    tc = N.new("ShaderNodeTexCoord")
    obj = tc.outputs["Object"]
    sep = N.new("ShaderNodeSeparateXYZ")
    L.new(obj, sep.inputs[0])
    low = ramp(sep.outputs["Z"], 0.45, 0.0)                         # rust climbs from the floor
    r = math_("ADD", noise_tex(obj, 5.5, 7.0, 0.62), math_("MULTIPLY", low, 0.16))
    shift = 0.04 * (amount - 1)
    rust_m = ramp(r, 0.545 - shift, 0.575 - shift)
    deep_m = ramp(r, 0.63 - shift, 0.67 - shift)
    bloom = ramp(noise_tex(obj, 28.0, 3.0), 0.52, 0.62)
    rust_col = mixc(bloom, (*srgb(RUST_HEX), 1), (*srgb(RUST_BLOOM_HEX), 1))
    rust_col = mixc(deep_m, rust_col, (*srgb(RUST_DEEP_HEX), 1))
    vor = N.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 90.0
    L.new(obj, vor.inputs["Vector"])
    pits = math_("MULTIPLY", ramp(vor.outputs["Distance"], 0.16, 0.07), rust_m)
    col = mixc(math_("MULTIPLY", rust_m, min(1.0, amount * 1.2), True), base, rust_col)
    col = mixc(math_("MULTIPLY", pits, 0.85), col, (*srgb("120A07"), 1))
    # vertical grime streaks
    mp = N.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (22, 22, 1.6)
    L.new(obj, mp.inputs["Vector"])
    streak = math_("MULTIPLY", ramp(noise_tex(mp.outputs[0], 1.0, 4.0), 0.48, 0.70), 0.6 * amount)
    col = mixc(streak, col, (*srgb(GRIME_HEX), 1))
    # crevice grime
    ao = N.new("ShaderNodeAmbientOcclusion")
    ao.samples = 16
    ao.inputs["Distance"].default_value = 0.08
    dark = math_("MULTIPLY", ramp(ao.outputs["AO"], 0.85, 0.35), 0.55 * max(0.4, amount))
    col = mixc(dark, col, (*srgb("15100C"), 1))
    L.new(col, bsdf.inputs["Base Color"])


for m in SLOTS:
    if m is not SENSOR:
        rust_shader(m, RUSTABLE.get(m, 0.0))

bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, area_weight=0.0, scale_to_bounds=False)
bpy.ops.object.mode_set(mode="OBJECT")

img = bpy.data.images.new("CorruptedRobot_Loader_Albedo", TEX, TEX)
for m in SLOTS:
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = img
    m.node_tree.nodes.active = t
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 16
scene.render.bake.use_pass_direct = False
scene.render.bake.use_pass_indirect = False
scene.render.bake.use_pass_color = True
scene.render.bake.margin = 6
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_clear=True)
img.filepath_raw = tex_path
img.file_format = "PNG"
img.save()

# the game material: one textured body material plus the sensor (kept separate so the game can drive its glow)
BODY = material("CorruptedRobot_Loader", "FFFFFF", 0.1, 0.85)
tn = BODY.node_tree.nodes.new("ShaderNodeTexImage")
tn.image = img
BODY.node_tree.links.new(tn.outputs["Color"], BODY.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
sensor_idx = SLOTS.index(SENSOR)
is_sensor = [poly.material_index == sensor_idx for poly in me.polygons]
me.materials.clear()
me.materials.append(BODY)
me.materials.append(SENSOR)
for poly, sens in zip(me.polygons, is_sensor):
    poly.material_index = 1 if sens else 0

arm = bpy.data.armatures.new("CorruptedRobot_Loader_Rig")
rig = bpy.data.objects.new("CorruptedRobot_Loader_Rig", arm)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for name, head, tail, parent in BONES:
    eb = arm.edit_bones.new(name)
    eb.head = Vector(head) * s
    eb.tail = Vector(tail) * s
    if parent:
        eb.parent = arm.edit_bones[parent]
        eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")
arm.display_type = "STICK"
ob.parent = rig
mod = ob.modifiers.new("Armature", "ARMATURE")
mod.object = rig

dims = ob.dimensions
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# ---------------------------------------------------------------- export (front onto Unity -Z, as the other scripts)
flip = Matrix.Rotation(math.pi, 4, "Z")
me.transform(flip)
arm.transform(flip)
bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=True,
    axis_forward="-Z",
    axis_up="Y",
    mesh_smooth_type="FACE",
    use_mesh_modifiers=False,
    add_leaf_bones=False,
    primary_bone_axis="Y",
    secondary_bone_axis="X",
    use_armature_deform_only=True,
    bake_anim=False,
)
print(f"LOADER_EXPORT verts={len(me.vertices)} tris={tris} dims=({dims.x:.3f},{dims.y:.3f},{dims.z:.3f}) scale={s:.4f}")
print(f"LOADER_EXPORT bones={','.join(BONE_NAMES)}")
print(f"LOADER_EXPORT materials={','.join(m.name for m in me.materials)} texture={tex_path}")
print(f"LOADER_EXPORT wrote {fbx_path}")
