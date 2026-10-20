"""Builds the Corrupted Robot "Scamper", rigs it and exports it for Unity. Mirrors build_corrupted_loader.py (same mesh
helpers, baked rust albedo, rigid-weighted Generic rig, export settings).

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_corrupted_scamper.py -- <project_root>

Writes:
  Art/Blender/CorruptedRobot_Scamper.blend          editable source
  Assets/Art/Textures/CorruptedRobot_Scamper_Albedo.png
  Assets/Art/Models/CorruptedRobot_Scamper.fbx      what the game uses (static: ALWAYS run anim_corrupted_scamper.py
                                                    next, which re-exports it with the five animation clips)

Design (Matt): "small humanoid robots who travel in packs and overwhelm enemies by piling atop them". A scrappy little
0.50 m Corrupted Robot, small enough for Rivet to clear with a single jump: hunched torso, a big head with one
oversized cracked sensor eye glowing red (material Scamper_Sensor; Matt 2026-10-20, was the Loader's olive), long grabbing
arms ending in three-fingered claws that hang to its shins, short digitigrade legs on toe claws, corroded
plating (concept v0.2: oxide red rusted through, small worn grey spots), a torn chest panel spilling wires and a snapped antenna. Built for the silhouette: at gameplay
distance it is ~50 px tall, so the read is "big eye, hunch, long arms".

Faces the camera along Blender -Y, up +Z, feet on z = 0, centred on x. One skinned mesh, rigidly weighted. Objects:
  CorruptedRobot_Scamper_Rig   armature (bones listed in BONES below)
    CorruptedRobot_Scamper     the mesh

Head cords (concept v0.5, approved 2026-10-18): two thin braided cords from the back of the head whose green emitter
tips drain Rivet. Built into the one skinned mesh by default, rigged as Cable.L.01-07 / Cable.R.01-07 chains off Head
(smooth weights, the plug rigid on .07) plus CableTip.L / CableTip.R end bones on the emitters (no weights; +Y out of
the tip) for the spark effect. The clips never key them: the game swings them with a spring chain. Materials:
Scamper_Body (baked albedo, cords included), Scamper_Sensor (eye) and Scamper_CableSpark (emitter tips, own slot so the
game can pulse it). See the "head cords" section below.

Concept v0.3 (head cables, awaiting Matt's sign-off): run with "-- <project_root> --cables --concept". Writes only
  Art/Blender/CorruptedRobot_Scamper_Concept.blend and Art/Blender/CorruptedRobot_Scamper_Concept_Albedo.png (no rig,
  no FBX, nothing in Assets), adding under the mesh:
    CorruptedRobot_Scamper_Cable.L / .R          the two cables (materials Scamper_Cable, Scamper_CableSleeve,
                                                 Scamper_CablePlug, Scamper_CableSpark; vertex groups Head + Cable.L/R)
      CorruptedRobot_Scamper_CableTip.L / .R     empties on the emitters (+Z out of the tip) for the spark effect
  Without the flags the script builds and exports the approved v0.2 Scamper exactly as before.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# Concept review first (2026-10-16; Matt approved concept v0.2 the same day, so EXPORT is now True). While
# EXPORT is False the script builds the static, unrigged mesh only, keeps the baked texture outside Assets and writes
# no FBX. Set it True after sign-off (then run anim_corrupted_scamper.py).
EXPORT = True
HEIGHT = 0.50            # metres = Unity units (game px / 100), floor to the top of the head (antenna stub)

# Concept v0.3 (Matt, 2026-10-18): "long dual free-moving cables sprouting from the back of its head. The free end of
# each cable emits green sparks and when they land on RIVET the cables are what start to drain the life from him."
# Extra flags after the project root:
#   --cables    also build the two head cables (separate objects CorruptedRobot_Scamper_Cable.L/.R, plus tip empties
#               CorruptedRobot_Scamper_CableTip.L/.R for the spark effect). Not rigged yet, so it needs --concept.
#   --concept   static concept build: no rig, no FBX, nothing written into Assets; the .blend and the baked albedo go
#               to Art/Blender/CorruptedRobot_Scamper_Concept*.{blend,png} so the approved, rigged source is untouched.
#   --armoured  with --cables: the v0.3 look (thick ribbed hoses arcing up and back) instead of the v0.4 braids
# Concept v0.4 (Matt on v0.3: "Make the cables thinner and more flexible so that they move almost like braids. The
# Scamper is not affected by the sparks from the ends, so it's ok for them to contact its body when it moves."):
# thin three-strand twisted cords, one draped over the left shoulder and resting on the arm, one swinging free.
# Concept build of v0.4:  blender ... --python build_corrupted_scamper.py -- <root> --cables --concept
#            (and v0.3:   ... --cables --armoured --concept)
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
CABLES = "--cables" in ARGS
ARMOURED = "--armoured" in ARGS
CONCEPT = "--concept" in ARGS
if CABLES and not CONCEPT:
    raise SystemExit("--cables is concept only until Matt signs off the cables (the cables have no bones yet): add --concept")
EXPORT = EXPORT and not CONCEPT

root = ARGS[0] if ARGS and not ARGS[0].startswith("--") else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "CorruptedRobot_Scamper.blend")
if CONCEPT:
    blend_path = os.path.join(root, "Art", "Blender", "CorruptedRobot_Scamper_Concept.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "CorruptedRobot_Scamper.fbx")
tex_path = (os.path.join(root, "Assets", "Art", "Textures", "CorruptedRobot_Scamper_Albedo.png") if EXPORT else
            os.path.join(root, "Art", "Blender", "CorruptedRobot_Scamper_Concept_Albedo.png" if CONCEPT else
                         "CorruptedRobot_Scamper_Albedo.png"))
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


# palette: the concept sheet's family swatches; the Scamper's plating is a dirty grey-brown (service grey gone brown)
PLATE = material("Scamper_Plate", "7A2E1C", 0.15, 0.85)      # v0.2: oxide red, rusted through (not the Loader's grey)
FRAME = material("Scamper_Frame", "2C2F33", 0.3, 0.75)
STEEL = material("Scamper_Steel", "54575C", 0.3, 0.75)
RUBBER = material("Scamper_Rubber", "1B1B1D", 0.0, 0.9)
CAVITY = material("Scamper_Cavity", "120F0D", 0.0, 0.95)
HAZ_Y = material("Scamper_HazardYellow", "8F6A2A", 0.1, 0.85)   # a dull ochre scrap, not hazard yellow
HAZ_K = material("Scamper_HazardBlack", "1A1816", 0.0, 0.85)
COPPER = material("Scamper_Copper", "C76B38", 0.3, 0.6)
WIRE_R = material("Scamper_WireRed", "8E3A2A", 0.0, 0.8)
WIRE_K = material("Scamper_WireBlack", "1C1C1E", 0.0, 0.8)
SENSOR = material("Scamper_Sensor", "C21E12", 0.0, 0.5, emit="C21E12", strength=2.5)   # red (Matt, 2026-10-20)

RUSTABLE = {PLATE: 0.45, FRAME: 0.75, STEEL: 0.9, RUBBER: 0.0, HAZ_Y: 0.9, HAZ_K: 0.8}
# Concept v0.2 (Matt: "focus more on the rusty red and less on the grey"): the plating IS the rust. Its noise patches are
# small worn spots of bare grey metal instead of rust, it is mottled with brick-rust bloom, and every crevice goes a
# dark rust-brown. Frame, steel and the scrap plate keep ordinary rust patches.
WORN_HEX, BRICK_HEX, CREVICE_HEX = "6D6A66", "9C4A2C", "3B1A0E"
WORN = {PLATE}
RUST_HEX, RUST_DEEP_HEX, RUST_BLOOM_HEX, GRIME_HEX = "8A3A17", "4A1C0B", "B4582A", "2A1D15"
TEX = 1024
NK = 2.6                 # noise scale factor vs the Loader: the Scamper is ~1/3 its size, so rust patches shrink with it

# Leg joints (left, +X). Digitigrade: hip -> knee (forward) -> hock (back, raised) -> toe claws on the floor.
HIP, KNEE, HOCK, TOE = (0.055, 0.012, 0.205), (0.062, -0.038, 0.142), (0.064, 0.030, 0.068), (0.066, -0.058, 0.006)
SHO, ELB, WRI = (0.100, -0.050, 0.368), (0.132, -0.074, 0.255), (0.128, -0.104, 0.142)
KNUCK = (0.128, -0.112, 0.116)       # front claw roots
THUMB = (0.128, -0.090, 0.118)       # thumb root (behind)


def mx(p):
    return (-p[0], p[1], p[2])


BONES = [  # name, head, tail, parent
    ("Root", (0, 0, 0), (0, 0, 0.05), None),
    ("Hips", (0, 0.012, 0.205), (0, 0.012, 0.25), "Root"),
    ("Spine", (0, 0.012, 0.235), (0, -0.02, 0.305), "Hips"),
    ("Chest", (0, -0.02, 0.305), (0, -0.085, 0.385), "Spine"),
    ("Neck", (0, -0.085, 0.385), (0, -0.105, 0.405), "Chest"),
    ("Head", (0, -0.105, 0.405), (0, -0.12, 0.47), "Neck"),
]
for s, f in (("L", lambda p: p), ("R", mx)):
    BONES += [
        (f"Shoulder.{s}", f((0.03, -0.05, 0.368)), f(SHO), "Chest"),
        (f"UpperArm.{s}", f(SHO), f(ELB), f"Shoulder.{s}"),
        (f"LowerArm.{s}", f(ELB), f(WRI), f"UpperArm.{s}"),
        (f"Hand.{s}", f(WRI), f((0.128, -0.106, 0.118)), f"LowerArm.{s}"),
        (f"Claw.{s}", f(KNUCK), f((0.128, -0.150, 0.058)), f"Hand.{s}"),
        (f"Thumb.{s}", f(THUMB), f((0.128, -0.108, 0.068)), f"Hand.{s}"),
        (f"UpperLeg.{s}", f(HIP), f(KNEE), "Hips"),
        (f"LowerLeg.{s}", f(KNEE), f(HOCK), f"UpperLeg.{s}"),
        (f"Foot.{s}", f(HOCK), f(TOE), f"LowerLeg.{s}"),
    ]
BONE_NAMES = [b[0] for b in BONES]

# ---------------------------------------------------------------- mesh builder (as build_corrupted_loader.py)
bm = bmesh.new()
dl = bm.verts.layers.deform.verify()
SLOTS = []


def slot(m):
    if m not in SLOTS:
        SLOTS.append(m)
    return SLOTS.index(m)


def finish(verts, faces, m, bone, smooth=True):
    if dl is not None:   # the concept cables build without deform weights (dl = None): they get their own groups
        gi = BONE_NAMES.index(bone)
        for v in verts:
            v[dl][gi] = 1.0
    for f in faces:
        f.material_index = slot(m)
        f.smooth = smooth
    return faces


def faces_of(verts):
    return list({f for v in verts for f in v.link_faces})


def rbox(center, size, r, m, bone, rot=None, spacing=0.035, shape=None, smooth=True):
    """Rounded box built from per-face grids. shape(p, h) may reshape the local point before it is placed (tapers)."""
    hx, hy, hz = (s / 2 for s in size)
    h = (hx, hy, hz)
    r = 0.0 if min(size) < 0.008 else min(r, min(h) * 0.95)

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


def ball(c, r, m, bone, scale=(1, 1, 1), u=12, v=8, rot=None):
    mtx = Matrix.Translation(c) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*scale, 1))
    g = bmesh.ops.create_uvsphere(bm, u_segments=u, v_segments=v, radius=r, matrix=mtx)
    return finish(g["verts"], faces_of(g["verts"]), m, bone)


def bent(points, r, m, bone, r_end=None, segs=8):
    """A tube through several points (wires, claws), tapering from r to r_end."""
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


def flat_poly(pts, m, bone):
    """A flat fan (star-shaped outline) for proud plates such as the torn cavity."""
    pts = [Vector(p) for p in pts]
    c = sum(pts, Vector()) / len(pts)
    cv = bm.verts.new(c)
    vs = [bm.verts.new(p) for p in pts]
    faces = [bm.faces.new((cv, vs[i], vs[(i + 1) % len(vs)])) for i in range(len(vs))]
    return finish(vs + [cv], faces, m, bone, smooth=False)


def spline(ctrl, step=0.010):
    """Points along a Catmull-Rom spline through ctrl, about step apart."""
    P = [Vector(p) for p in ctrl]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        n = max(2, round((p2 - p1).length / step))
        for k in range(n):
            t = k / n
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(P[-2])
    return out


def bolt(p, nrm, m, bone, r=0.0045):
    nrm = Vector(nrm).normalized()
    return tube(Vector(p) - nrm * 0.0015, Vector(p) + nrm * 0.003, r, m, bone, segs=6, smooth=False)


def frame_of(rot):
    m3 = rot.to_3x3()
    return m3.col[0], m3.col[1], m3.col[2]


def seg_frame(a, b):
    """Rotation whose local +Z runs from b up to a and whose local -Y faces the camera as much as it can."""
    zl = (Vector(a) - Vector(b)).normalized()
    yl = (Vector((0, 1, 0)) - zl * zl.y).normalized()
    return Matrix((yl.cross(zl), yl, zl)).transposed().to_4x4()


def seg_box(a, b, w, d, m, bone, extra=0.01, r=0.008, taper=0.8):
    """A plated limb shell along a -> b, flat front toward the camera, narrowing toward b."""
    a, b = Vector(a), Vector(b)
    rot = seg_frame(a, b)
    rbox((a + b) / 2, (w, d, (a - b).length + extra), r, m, bone, rot=rot,
         shape=lambda p, h: Vector((p.x * (taper + (1 - taper) * (p.z + h[2]) / (2 * h[2])),
                                    p.y * (0.9 + 0.1 * (p.z + h[2]) / (2 * h[2])), p.z)))
    return rot


# ---------------------------------------------------------------- legs (digitigrade)
for s, f in (("L", lambda p: Vector(p)), ("R", lambda p: Vector(mx(p)))):
    sx = 1 if s == "L" else -1
    H, K, A, T = f(HIP), f(KNEE), f(HOCK), f(TOE)
    ball(H, 0.021, STEEL, f"UpperLeg.{s}")
    tube(H, K, 0.015, FRAME, f"UpperLeg.{s}", r2=0.013, segs=10)
    seg_box(H + (K - H) * 0.12 + Vector((sx * 0.006, -0.004, 0)), K + (H - K) * 0.2, 0.036, 0.03, PLATE, f"UpperLeg.{s}", taper=0.75)
    ball(K, 0.018, STEEL, f"LowerLeg.{s}")
    bolt(K + Vector((0, -0.018, 0.0)), (0, -1, 0), FRAME, f"LowerLeg.{s}", r=0.007)
    seg_box(K + (A - K) * 0.12, A + (K - A) * 0.12, 0.03, 0.028, PLATE, f"LowerLeg.{s}", taper=0.7)
    tube(K + Vector((0, 0.012, -0.004)), A + Vector((0, 0.008, 0.012)), 0.0045, STEEL, f"LowerLeg.{s}", segs=6)  # piston rod
    # hock, metatarsal, ball of the foot, three toe claws and a heel spur
    BALL = Vector((A.x, -0.012, 0.018))
    ball(A, 0.014, FRAME, f"Foot.{s}")
    tube(A, BALL, 0.0105, FRAME, f"Foot.{s}", r2=0.009, segs=8)
    ball(BALL, 0.013, STEEL, f"Foot.{s}")
    for ox in (-0.014, 0.0, 0.014):
        o = ox * sx
        bent([BALL + Vector((o * 0.6, -0.006, -0.004)), BALL + Vector((o * 1.1, -0.026, -0.009)), BALL + Vector((o * 1.35, -0.044, -0.012)),
              BALL + Vector((o * 1.45, -0.050, -0.0135))], 0.0075, STEEL, f"Foot.{s}", r_end=0.0025, segs=7)
    bent([A + Vector((0, 0.006, -0.008)), A + Vector((0, 0.022, -0.035)), A + Vector((0, 0.018, -0.05))], 0.005, STEEL, f"Foot.{s}", r_end=0.002, segs=6)

# ---------------------------------------------------------------- pelvis and exposed spine
rbox((0, 0.012, 0.212), (0.115, 0.07, 0.048), 0.015, FRAME, "Hips",
     shape=lambda p, h: Vector((p.x * (1 - 0.2 * max(0, -p.z) / h[2]), p.y, p.z)))
for k in (-1, 1):
    bolt((k * 0.035, -0.0235, 0.222), (0, -1, 0), STEEL, "Hips")
for i in range(4):
    t = i / 4
    c0 = Vector((0, 0.016 - 0.03 * t, 0.236 + 0.064 * t))
    c1 = Vector((0, 0.016 - 0.03 * (t + 0.27), 0.236 + 0.064 * (t + 0.27)))
    tube(c0, c1, 0.028 if i % 2 else 0.032, RUBBER, "Spine", segs=12)
bent([(0.026, -0.012, 0.300), (0.042, -0.03, 0.265), (0.03, -0.022, 0.232)], 0.0045, COPPER, "Spine")
bent([(-0.022, -0.016, 0.302), (-0.04, -0.034, 0.27), (-0.044, -0.03, 0.245), (-0.03, -0.02, 0.228)], 0.005, WIRE_R, "Spine")

# ---------------------------------------------------------------- torso: designed upright, then hunched forward
LEAN = math.radians(36)
TC = Vector((0, -0.032, 0.343))
TROT = Matrix.Rotation(LEAN, 4, "X")
TS = (0.158, 0.098, 0.13)


def tp(x, y, z):
    """A point on the upright torso (local, centre 0) placed on the hunched one."""
    return Matrix.Translation(TC) @ TROT @ Vector((x, y, z))


def torso_shape(p, h):
    t = (p.z + h[2]) / (2 * h[2])
    return Vector((p.x * (0.7 + 0.3 * min(1, t * 1.5)), p.y * (0.85 + 0.15 * t), p.z))


rbox(TC, TS, 0.024, PLATE, "Chest", rot=TROT, shape=torso_shape)
FY = -TS[1] / 2 - 0.002
# hump / back shell (a bigger curved plate behind, gives the hunch its silhouette) and a battery can on it
rbox(tp(0, 0.050, 0.022), (0.150, 0.05, 0.125), 0.02, FRAME, "Chest", rot=TROT)
rbox(tp(0, 0.07, 0.03), (0.125, 0.036, 0.10), 0.016, PLATE, "Chest", rot=TROT)
for i in range(3):
    rbox(tp(0, 0.0885, 0.055 - i * 0.022), (0.07, 0.004, 0.008), 0.0015, CAVITY, "Chest", rot=TROT, spacing=0.2)
tube(tp(-0.045, 0.095, -0.03), tp(0.045, 0.095, -0.03), 0.017, FRAME, "Chest", segs=10)
bent([tp(0.045, 0.1, -0.03), tp(0.06, 0.1, 0.02), tp(0.03, 0.09, 0.06)], 0.004, COPPER, "Chest")
# chest front: torn panel (viewer's right) with ribs and wires spilling out, a crack on the other side, bolts
cav = [(0.0, 0.05), (0.035, 0.058), (0.056, 0.04), (0.058, -0.005), (0.04, -0.03), (0.012, -0.025), (0.004, 0.01)]
flat_poly([tp(x, FY - 0.001, z) for x, z in cav], CAVITY, "Chest")
for z in (0.03, 0.0):
    tube(tp(0.006, FY - 0.003, z), tp(0.054, FY - 0.003, z + 0.004), 0.003, FRAME, "Chest", segs=5)
bent([tp(0.018, FY - 0.004, 0.045), tp(0.026, FY - 0.014, 0.0), tp(0.02, FY - 0.016, -0.05), tp(0.03, FY - 0.012, -0.08)], 0.0042, COPPER, "Chest")
bent([tp(0.04, FY - 0.004, 0.045), tp(0.035, FY - 0.016, -0.01), tp(0.048, FY - 0.014, -0.06)], 0.0038, WIRE_R, "Chest")
bent([tp(0.05, FY - 0.004, 0.02), tp(0.06, FY - 0.016, -0.03), tp(0.052, FY - 0.02, -0.085), tp(0.058, FY - 0.016, -0.1)], 0.0045, WIRE_K, "Chest")
rbox(tp(0.068, FY - 0.008, 0.052), (0.03, 0.003, 0.02), 0.001, PLATE, "Chest",
     rot=TROT @ Matrix.Rotation(math.radians(30), 4, "Y") @ Matrix.Rotation(math.radians(-30), 4, "X"))   # bent-out flap
for a, b in (((-0.06, 0.05), (-0.045, 0.03)), ((-0.045, 0.03), (-0.05, 0.01)), ((-0.05, 0.01), (-0.032, -0.008))):
    tube(tp(a[0], FY + 0.0005, a[1]), tp(b[0], FY + 0.0005, b[1]), 0.0014, CAVITY, "Chest", segs=4)
for xb in (-0.05, -0.02, 0.02, 0.05):
    bolt(tp(xb, FY + 0.001, -0.052), TROT.to_3x3() @ Vector((0, -1, 0)), FRAME, "Chest")

# ---------------------------------------------------------------- head: big, low and forward, one huge eye
HC = Vector((0.0, -0.108, 0.434))
hr = Matrix.Rotation(math.radians(10), 4, "X") @ Matrix.Rotation(math.radians(-5), 4, "Y")
HS = (0.104, 0.088, 0.078)
rbox(HC, HS, 0.022, PLATE, "Head", rot=hr,
     shape=lambda p, h: Vector((p.x * (1 - 0.12 * max(0, -p.z) / h[2]), p.y, p.z)))
ax, ay, az = frame_of(hr)


def hp(x, y, z):
    return HC + ax * x + ay * y + az * z


HF = -HS[1] / 2
EX, EZ = 0.004, -0.002                     # eye slightly off-centre (wired wrong)
tube(hp(EX, HF + 0.006, EZ), hp(EX, HF - 0.0035, EZ), 0.0335, CAVITY, "Head", segs=24)                # socket
tube(hp(EX, HF - 0.001, EZ), hp(EX, HF - 0.0075, EZ), 0.0285, SENSOR, "Head", segs=24)               # the eye
tube(hp(EX, HF + 0.002, EZ), hp(EX, HF - 0.011, EZ), 0.036, FRAME, "Head", segs=24, caps=False)       # bezel
for a, b in (((-0.02, 0.004), (-0.006, 0.0)), ((-0.006, 0.0), (0.002, 0.016)), ((-0.006, 0.0), (0.0, -0.012)),
             ((0.0, -0.012), (0.012, -0.018)), ((0.002, 0.016), (0.014, 0.01))):
    tube(hp(EX + a[0], HF - 0.0085, EZ + a[1]), hp(EX + b[0], HF - 0.0085, EZ + b[1]), 0.0011, CAVITY, "Head", segs=4)
rbox(hp(0, HF + 0.006, 0.040), (0.112, 0.038, 0.014), 0.005, FRAME, "Head", rot=hr, spacing=0.05)     # brow hood
rbox(hp(0, -0.008, -0.046), (0.074, 0.062, 0.022), 0.007, FRAME, "Head", rot=hr, spacing=0.05)        # jaw
for i in range(4):
    rbox(hp(-0.021 + i * 0.014, -0.0395, -0.046), (0.006, 0.003, 0.012), 0.001, CAVITY, "Head", rot=hr, spacing=0.2)
for sx in (-1, 1):
    tube(hp(sx * 0.050, 0.004, 0.004), hp(sx * 0.061, 0.004, 0.004), 0.017, FRAME, "Head", segs=12)  # ear cans
    tube(hp(sx * 0.0605, 0.004, 0.004), hp(sx * 0.0635, 0.004, 0.004), 0.009, STEEL, "Head", segs=10)
# snapped antenna, bent back, with a frayed wire
p0 = hp(-0.026, 0.014, 0.036)
bent([p0, p0 + Vector((-0.004, 0.006, 0.03)), p0 + Vector((-0.016, 0.026, 0.044))], 0.0038, STEEL, "Head", r_end=0.0028, segs=6)
bent([p0 + Vector((-0.016, 0.026, 0.044)), p0 + Vector((-0.02, 0.038, 0.04)), p0 + Vector((-0.016, 0.042, 0.03))], 0.0013, COPPER, "Head")
tube(p0 - Vector((0, 0, 0.004)), p0 + Vector((0, 0, 0.004)), 0.007, FRAME, "Head", segs=8)
# neck and a cable from the back of the head into the hump
tube(tp(0, -0.012, 0.055), hp(0, 0.012, -0.028), 0.02, RUBBER, "Neck", segs=12)
for k in (0.35, 0.65):
    tube(tp(0, -0.012, 0.055).lerp(hp(0, 0.012, -0.028), k - 0.06), tp(0, -0.012, 0.055).lerp(hp(0, 0.012, -0.028), k + 0.06), 0.023, FRAME, "Neck", segs=12)
bent([hp(0.03, 0.04, -0.01), hp(0.04, 0.07, -0.03), tp(0.04, 0.075, 0.07)], 0.0035, WIRE_K, "Neck")

# ---------------------------------------------------------------- arms: long, hanging to the shins, three-claw hands
for s, f in (("L", lambda p: Vector(p)), ("R", lambda p: Vector(mx(p)))):
    sx = 1 if s == "L" else -1
    S, E, W = f(SHO), f(ELB), f(WRI)
    ball(S + Vector((sx * 0.004, 0.0, 0.006)), 0.03, PLATE, f"Shoulder.{s}", scale=(1.0, 1.05, 0.85), u=16, v=10)  # pauldron
    bolt(S + Vector((sx * 0.012, -0.03, 0.01)), (sx * 0.4, -1, 0.3), FRAME, f"Shoulder.{s}")
    tube(S, E, 0.0135, FRAME, f"UpperArm.{s}", r2=0.012, segs=10)
    ball(E, 0.017, STEEL, f"LowerArm.{s}")
    rot = seg_box(E + (W - E) * 0.1, W + (E - W) * 0.05, 0.034, 0.03, PLATE, f"LowerArm.{s}", taper=0.78)
    fx, fy, fz = frame_of(rot)
    front = (E + W) / 2 - fy * 0.0145
    if s == "L":   # a faded hazard plate on the left forearm
        rbox(front + fz * 0.008, (0.022, 0.0025, 0.04), 0.001, HAZ_Y, "LowerArm.L", rot=rot, spacing=0.02)
        for i in range(3):
            o = -0.008 + i * 0.008
            q = [front + fx * o + fz * -0.008, front + fx * (o + 0.004) + fz * -0.008, front + fx * (o + 0.009) + fz * 0.0,
                 front + fx * (o + 0.005) + fz * 0.0]
            flat_poly([p - fy * 0.0017 for p in q], HAZ_K, "LowerArm.L")
    else:          # a hose and an exposed wire on the right
        bent([S + Vector((-0.012, -0.012, -0.01)), E + Vector((-0.016, -0.012, 0.02)), W + Vector((-0.014, -0.012, 0.03))], 0.0038, WIRE_K, "LowerArm.R")
        bent([front + fx * 0.004 + fz * 0.03, front - fy * 0.006 + fz * 0.0, front - fy * 0.002 + fx * -0.004 + fz * -0.03], 0.0028, COPPER, "LowerArm.R")
    ball(W, 0.0125, FRAME, f"Hand.{s}")
    palm = Vector((W.x, W.y - 0.006, W.z - 0.02))
    rbox(palm, (0.03, 0.03, 0.026), 0.007, FRAME, f"Hand.{s}")
    # two front claws and an opposed thumb, hooked forward
    Kn, Th = f(KNUCK), f(THUMB)
    for ox in (-0.0085, 0.0085):
        b0 = Kn + Vector((ox, 0, 0))
        bent([b0, b0 + Vector((ox * 0.3, -0.010, -0.022)), b0 + Vector((ox * 0.5, -0.020, -0.044)), b0 + Vector((ox * 0.5, -0.036, -0.056)),
              b0 + Vector((ox * 0.4, -0.046, -0.054))], 0.0068, STEEL, f"Claw.{s}", r_end=0.0018, segs=7)
        ball(b0, 0.0075, FRAME, f"Claw.{s}", u=8, v=6)
    bent([Th, Th + Vector((0, 0.006, -0.022)), Th + Vector((0, -0.002, -0.042)), Th + Vector((0, -0.016, -0.05))], 0.0062, STEEL, f"Thumb.{s}", r_end=0.0018, segs=7)
    ball(Th, 0.007, FRAME, f"Thumb.{s}", u=8, v=6)

# ---------------------------------------------------------------- head cords (concept v0.5, approved by Matt 2026-10-18)
# Two thin braided cords from sockets in the back of the head; their glowing tips spark green and are what drain Rivet
# when the pile lands on him. Shortened in v0.5 so neither reaches below the waist. The left cord drapes over the hump
# and the back of the left shoulder and rests down the upper arm; the right swings free behind in a loose S. Contact
# with the body is fine (the sparks don't hurt the Scamper), so the game swings them with a spring chain and only
# keeps them off the ground. For the game each cord is one tube whose 9-vertex cross-section has three lobes twisting
# along it (reads as a three-strand braid), with one lobe's faces oxide red so the twist shows in the baked albedo.
# Rig: Cable.L.01-07 / Cable.R.01-07 chained from Head along each cord (smooth weights), the socket rigid on Head, the
# plug rigid on the last bone, and CableTip.L / CableTip.R (no weights) on each emitter, +Y out of the tip, for the
# spark effect and the drain contact point. Built before the scale step, so the cords stay below the head top and the
# body's 0.50 m normalisation is unchanged. Their vertices carry the point attribute "cord" = 1 (the anim script leaves
# them out of its floor checks).
CORDS = not CABLES
CORD_BONES = 7
cord_layer = bm.verts.layers.int.new("cord")
for v in bm.verts:
    v[cord_layer] = 1            # marks the body for now; flipped once the cords are built (new verts start at 0)
if CORDS:
    JACKET_P = material("Scamper_Cable", "2E2724", 0.05, 0.7)       # worn black-brown strands
    SLEEVE_P = material("Scamper_CableSleeve", "7A2E1C", 0.15, 0.85) # the oxide-red strand
    PLUG_P = material("Scamper_CablePlug", "54575C", 0.35, 0.6)      # gunmetal ties, socket, plug
    SPARK_P = material("Scamper_CableSpark", "8CFF3F", 0.0, 0.4, emit="8CFF3F", strength=9.0)  # the game pulses it
    RUSTABLE.update({JACKET_P: 0.35, SLEEVE_P: 0.45, PLUG_P: 0.7})
    CORD_R, PITCH, CORD_SEGS, STEP = 0.0052, 0.045, 9, 0.0045
    GAP = 0.0015
    bvh = BVHTree.FromBMesh(bm)

    def onto(p):
        loc, n, _, _ = bvh.find_nearest(p)
        return loc + n * (CORD_R + GAP)

    def push_out(pts, passes=3):
        for _ in range(passes):
            for i, p in enumerate(pts):
                loc, n, _, _ = bvh.find_nearest(p, CORD_R + GAP + 0.004)
                if loc is not None and (p - loc).dot(n) < CORD_R + GAP:
                    pts[i] = loc + n * (CORD_R + GAP)
            pts[:] = [pts[0]] + [(pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4 for i in range(1, len(pts) - 1)] + [pts[-1]]
        return pts

    # (offset from the socket, snap onto the body?), build space: +X the Scamper's left, +Y behind, +Z up
    CORD_PATHS = {
        "L": [((0, 0, 0), False), ((0.016, 0.030, 0.040), False), ((0.048, 0.070, 0.028), True),
              ((0.082, 0.062, -0.012), True), ((0.108, 0.030, -0.048), True), ((0.128, 0.010, -0.105), True),
              ((0.140, -0.004, -0.148), True), ((0.150, -0.012, -0.178), False)],
        "R": [((0, 0, 0), False), ((-0.014, 0.034, 0.042), False), ((-0.040, 0.090, 0.030), True),
              ((-0.068, 0.145, -0.010), False), ((-0.092, 0.182, -0.072), False), ((-0.080, 0.206, -0.128), False),
              ((-0.100, 0.222, -0.172), False)],
    }
    CORDS_BUILT = {}
    for s_, sx in (("L", 1), ("R", -1)):
        R0 = hp(sx * 0.024, 0.040, 0.010)
        ctrl = [onto(R0 + Vector(o)) if snap else R0 + Vector(o) for o, snap in CORD_PATHS[s_]]
        pts = spline(ctrl, step=STEP)
        pts = pts[:5] + push_out(pts[5:])
        n = len(pts)
        S = [0.0]
        for i in range(1, n):
            S.append(S[-1] + (pts[i] - pts[i - 1]).length)
        tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
        E, d = pts[-1], tang[-1]
        EMIT = E + d * 0.026
        # bones: CORD_BONES equal spans from the socket to the plug, then the tip bone on the emitter
        knots = [pts[min(range(n), key=lambda i: abs(S[i] - S[-1] * j / CORD_BONES))] for j in range(CORD_BONES + 1)]
        knots[0], knots[-1] = pts[0], E
        prev = "Head"
        for j in range(CORD_BONES):
            nm = f"Cable.{s_}.{j + 1:02d}"
            BONES.append((nm, tuple(knots[j]), tuple(knots[j + 1]), prev))
            prev = nm
        BONES.append((f"CableTip.{s_}", tuple(EMIT), tuple(EMIT + d * 0.02), prev))
        CORDS_BUILT[s_] = (R0, pts, S, tang, E, d, EMIT)
    BONE_NAMES[:] = [b[0] for b in BONES]

    def cord_weights(v, s_, s, L):
        """Smooth blend between the two nearest chain bones by arc length s along a cord of length L."""
        u = max(0.0, min(CORD_BONES - 1.0, s / (L / CORD_BONES) - 0.5))
        j0 = int(u)
        f = u - j0
        v[dl][BONE_NAMES.index(f"Cable.{s_}.{j0 + 1:02d}")] = 1.0 - f
        if f > 1e-4 and j0 + 1 < CORD_BONES:
            v[dl][BONE_NAMES.index(f"Cable.{s_}.{j0 + 2:02d}")] = f

    for s_, (R0, pts, S, tang, E, d, EMIT) in CORDS_BUILT.items():
        n, L = len(pts), S[-1]
        last = f"Cable.{s_}.{CORD_BONES:02d}"
        d0 = tang[0]
        # socket in the back of the head: collar, red lock ring, short slim strain relief (rigid on Head)
        tube(R0 - d0 * 0.012, R0 + d0 * 0.004, 0.0085, PLUG_P, "Head", segs=10)
        tube(R0 + d0 * 0.0, R0 + d0 * 0.003, 0.0095, SLEEVE_P, "Head", segs=10)
        tube(R0 + d0 * 0.003, R0 + d0 * 0.014, 0.0064, JACKET_P, "Head", r2=0.0056, segs=8)
        # the braid: parallel-transport frames, three lobes twisting along the cord
        nrm = tang[0].orthogonal().normalized()
        rings = []
        for i in range(n):
            if i:
                nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
            bnm = tang[i].cross(nrm)
            ph = 2 * math.pi * S[i] / PITCH
            ring = []
            for k in range(CORD_SEGS):
                a = 2 * math.pi * k / CORD_SEGS
                r = CORD_R * (0.86 + 0.14 * math.cos(3 * (a - ph)))
                v = bm.verts.new(pts[i] + (nrm * math.cos(a) + bnm * math.sin(a)) * r)
                cord_weights(v, s_, S[i], L)
                ring.append(v)
            rings.append((ring, ph))
        for i in range(n - 1):
            ra, ph = rings[i]
            rb, _ = rings[i + 1]
            for k in range(CORD_SEGS):
                f = bm.faces.new((ra[k], ra[(k + 1) % CORD_SEGS], rb[(k + 1) % CORD_SEGS], rb[k]))
                am = 2 * math.pi * (k + 0.5) / CORD_SEGS
                lobe = int(((am - ph + math.pi / 3) % (2 * math.pi)) / (2 * math.pi / 3))
                f.material_index = slot(SLEEVE_P if lobe == 0 else JACKET_P)
                f.smooth = True
        for ring, mat in ((rings[0][0][::-1], JACKET_P), (rings[-1][0], JACKET_P)):
            f = bm.faces.new(ring)
            f.material_index = slot(mat)
        # gunmetal ties every ~11 cm, weighted with the cord where they sit
        nxt = 0.09
        for i in range(n):
            if nxt < S[i] < L - 0.04:
                nxt += 0.11
                fs = tube(pts[i] - tang[i] * 0.003, pts[i] + tang[i] * 0.003, CORD_R + 0.0012, PLUG_P, "Head", segs=8)
                for v in {v for f in fs for v in f.verts}:
                    v[dl].clear()
                    cord_weights(v, s_, S[i], L)
        # slim plug on the last bone: grip, red band, tapered nose, emitter bead and three prongs (glowing ends)
        fr_n = nrm
        fr_b = d.cross(fr_n)
        tube(E - d * 0.009, E + d * 0.008, 0.0074, PLUG_P, last, segs=10)
        tube(E - d * 0.004, E + d * 0.000, 0.0082, SLEEVE_P, last, segs=10)
        tube(E + d * 0.008, E + d * 0.018, 0.0066, PLUG_P, last, r2=0.0050, segs=10)
        ball(E + d * 0.019, 0.0056, SPARK_P, last, u=10, v=8)
        for j in range(3):
            a = 2 * math.pi * j / 3 + 0.5
            off = fr_n * math.cos(a) + fr_b * math.sin(a)
            b0 = E + d * 0.014 + off * 0.0042
            tipp = b0 + d * 0.013 + off * 0.004
            bent([b0, b0 + d * 0.007 + off * 0.001, tipp], 0.0010, PLUG_P, last, r_end=0.0007, segs=5)
            ball(tipp, 0.0015, SPARK_P, last, u=6, v=5)
        print(f"SCAMPER_CORD {s_} length={L:.3f} (build space) rings={n} lowest_z={min(p.z for p in pts) - 0.026:.3f}")

for v in bm.verts:
    v[cord_layer] = 1 - v[cord_layer]

# ---------------------------------------------------------------- object, scale, rig
me = bpy.data.meshes.new("CorruptedRobot_Scamper")
bm.normal_update()
bm.to_mesh(me)
bm.free()
for m in SLOTS:
    me.materials.append(m)
ob = bpy.data.objects.new("CorruptedRobot_Scamper", me)
scene.collection.objects.link(ob)
for name in BONE_NAMES:
    ob.vertex_groups.new(name=name)

zs = [v.co.z for v in me.vertices]
s = HEIGHT / (max(zs) - min(zs))
XF = Matrix.Translation((0, 0, -min(zs) * s)) @ Matrix.Scale(s, 4)   # build space -> final metres (cables reuse it)
me.transform(XF)
tris = sum(len(p.vertices) - 2 for p in me.polygons)
is_cord = [a.value for a in me.attributes["cord"].data]
if CORDS:
    cz = [v.co.z for v in me.vertices if is_cord[v.index]]
    print(f"SCAMPER_CORDS verts={len(cz)} tris={sum(len(p.vertices) - 2 for p in me.polygons if is_cord[p.vertices[0]])} "
          f"z=({min(cz):.3f},{max(cz):.3f}); waist (top of the pelvis) z={(0.236 - min(zs)) * s:.3f}")


# ---------------------------------------------------------------- UVs and the baked albedo (as the Loader, scaled noise)
def rust_shader(m, amount):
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

    def ramp(x, lo, hi):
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
    low = ramp(sep.outputs["Z"], 0.18, 0.0)
    r = math_("ADD", noise_tex(obj, 5.5 * NK, 7.0, 0.62), math_("MULTIPLY", low, 0.16))
    shift = 0.04 * (amount - 1)
    rust_m = ramp(r, 0.545 - shift, 0.575 - shift)
    deep_m = ramp(r, 0.63 - shift, 0.67 - shift)
    bloom = ramp(noise_tex(obj, 28.0 * NK, 3.0), 0.52, 0.62)
    rust_col = mixc(bloom, (*srgb(RUST_HEX), 1), (*srgb(RUST_BLOOM_HEX), 1))
    rust_col = mixc(deep_m, rust_col, (*srgb(RUST_DEEP_HEX), 1))
    if m in WORN:   # patches are worn bare metal, and the red base is mottled with brick rust
        rust_col = mixc(deep_m, (*srgb(WORN_HEX), 1), (*srgb("57534F"), 1))
        mott = ramp(noise_tex(obj, 9.0 * NK, 4.0), 0.42, 0.68)
        base = mixc(mott, base, (*srgb(BRICK_HEX), 1))
    vor = N.new("ShaderNodeTexVoronoi")
    vor.inputs["Scale"].default_value = 90.0 * NK
    L.new(obj, vor.inputs["Vector"])
    pits = math_("MULTIPLY", ramp(vor.outputs["Distance"], 0.16, 0.07), rust_m)
    col = mixc(math_("MULTIPLY", rust_m, min(1.0, amount * 1.2), True), base, rust_col)
    col = mixc(math_("MULTIPLY", pits, 0.85), col, (*srgb("120A07"), 1))
    mp = N.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (22 * NK, 22 * NK, 1.6 * NK)
    L.new(obj, mp.inputs["Vector"])
    streak = math_("MULTIPLY", ramp(noise_tex(mp.outputs[0], 1.0, 4.0), 0.48, 0.70), 0.6 * amount)
    col = mixc(streak, col, (*srgb(GRIME_HEX), 1))
    ao = N.new("ShaderNodeAmbientOcclusion")
    ao.samples = 16
    ao.inputs["Distance"].default_value = 0.03
    dark = math_("MULTIPLY", ramp(ao.outputs["AO"], 0.85, 0.35), 0.55 * max(0.4, amount))
    col = mixc(dark, col, (*srgb(CREVICE_HEX), 1))
    L.new(col, bsdf.inputs["Base Color"])


for m in SLOTS:
    if m is not SENSOR and m.name != "Scamper_CableSpark":
        rust_shader(m, RUSTABLE.get(m, 0.0))

bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, area_weight=0.0, scale_to_bounds=False)
bpy.ops.object.mode_set(mode="OBJECT")

img = bpy.data.images.new("CorruptedRobot_Scamper_Albedo", TEX, TEX)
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
scene.render.bake.margin = 4
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_clear=True)
img.filepath_raw = tex_path
img.file_format = "PNG"
img.save()

# the game materials: one textured body material plus the sensor (separate so the game can drive its glow)
BODY = material("Scamper_Body", "FFFFFF", 0.1, 0.85)
tn = BODY.node_tree.nodes.new("ShaderNodeTexImage")
tn.image = img
BODY.node_tree.links.new(tn.outputs["Color"], BODY.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
# and, with the cords, their emitter tips (Scamper_CableSpark, its own slot so the game can pulse it)
sensor_idx = SLOTS.index(SENSOR)
spark_idx = next((i for i, m in enumerate(SLOTS) if m.name == "Scamper_CableSpark"), -1)
kind = [1 if poly.material_index == sensor_idx else 2 if poly.material_index == spark_idx else 0 for poly in me.polygons]
spark_mat = SLOTS[spark_idx] if spark_idx >= 0 else None
me.materials.clear()
me.materials.append(BODY)
me.materials.append(SENSOR)
if spark_mat:
    me.materials.append(spark_mat)
for poly, k in zip(me.polygons, kind):
    poly.material_index = k

# ---------------------------------------------------------------- concept v0.3: two long free cables from the back of the head
# Built after the body is scaled and baked, so they change neither the 0.50 m height normalisation nor the approved body
# texture. Each cable is its own object (CorruptedRobot_Scamper_Cable.L / .R) with vertex groups "Head" (the socket,
# rigid on the head) and "Cable.L"/"Cable.R" (the free hose), and keeps its centreline (final metres) in the custom
# property "cable_path" so the rig step can lay a bone chain along it. An empty CorruptedRobot_Scamper_CableTip.L/.R
# sits on each emitter (local +Z out of the tip): the attach point for the green spark effect and the drain contact.
CABLE_INFO = []
if CABLES:
    JACKET = material("Scamper_Cable", "2E2724", 0.05, 0.7)          # worn black-brown rubber hose
    SLEEVE = material("Scamper_CableSleeve", "7A2E1C", 0.15, 0.85)   # oxide-red ribs, the body's plate colour
    PLUG = material("Scamper_CablePlug", "54575C", 0.35, 0.6)        # gunmetal, as the claws
    SPARK = material("Scamper_CableSpark", "8CFF3F", 0.0, 0.4, emit="8CFF3F", strength=9.0)   # the green emitter glow
    for m_, a_ in ((JACKET, 0.35), (SLEEVE, 0.45), (PLUG, 0.7)):
        rust_shader(m_, a_)
    CABLE_R = 0.0105         # hose radius (build space ~ metres): 21 mm across, 2 px at gameplay size

    def sweep(pts, radius_fn, m, segs=10):
        """A capped tube along pts (parallel-transport frames, so it never twists); returns its tangents and normals."""
        n = len(pts)
        tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
        nrm = tang[0].orthogonal().normalized()
        rings, frames = [], []
        for i in range(n):
            if i:
                nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
            bnm = tang[i].cross(nrm)
            frames.append((nrm.copy(), bnm.copy()))
            r = radius_fn(i / (n - 1))
            rings.append([bm.verts.new(pts[i] + (nrm * math.cos(a) + bnm * math.sin(a)) * r)
                          for a in (2 * math.pi * k / segs for k in range(segs))])
        faces = []
        for i in range(n - 1):
            for k in range(segs):
                k2 = (k + 1) % segs
                faces.append(bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k])))
        faces.append(bm.faces.new(list(reversed(rings[0]))))
        faces.append(bm.faces.new(rings[-1]))
        finish([v for r in rings for v in r], faces, m, "Head")
        return tang, frames

if CABLES and ARMOURED:   # concept v0.3
    # control points as offsets from the socket (build space: +Y is behind, +Z up, +X the Scamper's left). The left
    # cable rears up higher and hangs straight; the right one arcs lower and its tip curls forward, so the pair never
    # reads as a mirrored, stiff ornament.
    PATHS = {
        "L": [(0, 0, 0), (0.020, 0.040, 0.070), (0.050, 0.110, 0.130), (0.090, 0.200, 0.150), (0.130, 0.290, 0.110),
              (0.160, 0.360, 0.030), (0.180, 0.400, -0.060), (0.190, 0.410, -0.140)],
        "R": [(0, 0, 0), (-0.030, 0.045, 0.055), (-0.075, 0.120, 0.100), (-0.125, 0.205, 0.090), (-0.165, 0.285, 0.030),
              (-0.190, 0.335, -0.050), (-0.195, 0.340, -0.130), (-0.180, 0.310, -0.190)],
    }
    for s_, sx in (("L", 1), ("R", -1)):
        bm = bmesh.new()
        dl = None
        SLOTS = []
        R0 = hp(sx * 0.024, 0.040, 0.010)
        pts = spline([R0 + Vector(o) for o in PATHS[s_]])
        d0 = (pts[1] - pts[0]).normalized()
        # socket in the back of the head (embedded 16 mm), with a red lock ring
        tube(R0 - d0 * 0.016, R0 + d0 * 0.008, 0.0165, PLUG, "Head", segs=12)
        tube(R0 + d0 * 0.001, R0 + d0 * 0.007, 0.0185, SLEEVE, "Head", segs=12)
        n_socket = len(bm.verts)
        # the hose: a thicker strain relief at the socket, tapering slightly toward the tip
        tang, frames = sweep(pts, lambda t: CABLE_R * (1 + 0.35 * max(0.0, 1 - t / 0.06)) * (1 - 0.12 * t), JACKET)
        # oxide-red ribs every ~45 mm, so the hose reads as segmented armour and its bend shows
        L_acc, nxt = 0.0, 0.07
        for i in range(1, len(pts) - 3):
            L_acc += (pts[i] - pts[i - 1]).length
            if L_acc >= nxt:
                nxt += 0.045
                r = CABLE_R * (1 - 0.12 * i / (len(pts) - 1)) + 0.0026
                tube(pts[i] - tang[i] * 0.0045, pts[i] + tang[i] * 0.0045, r, SLEEVE, "Head", segs=10)
        # the plug at the free end: grip, red band, tapered nose, glowing emitter bead and three copper-tipped prongs
        E, d = pts[-1], tang[-1]
        en, eb = frames[-1]
        tube(E - d * 0.012, E + d * 0.012, 0.0145, PLUG, "Head", segs=12)
        tube(E - d * 0.006, E + d * 0.000, 0.0162, SLEEVE, "Head", segs=12)
        tube(E + d * 0.012, E + d * 0.026, 0.0125, PLUG, "Head", r2=0.0095, segs=12)
        ball(E + d * 0.027, 0.0088, SPARK, "Head", u=12, v=8)
        for j in range(3):
            a = 2 * math.pi * j / 3 + 0.5
            off = en * math.cos(a) + eb * math.sin(a)
            b0 = E + d * 0.020 + off * 0.0085
            tip = b0 + d * 0.024 + off * 0.007
            bent([b0, b0 + d * 0.013 + off * 0.0015, tip], 0.0017, PLUG, "Head", r_end=0.0011, segs=6)
            ball(tip, 0.0024, SPARK, "Head", u=8, v=6)
        emitter = E + d * 0.036
        bm.normal_update()
        cm = bpy.data.meshes.new(f"CorruptedRobot_Scamper_Cable.{s_}")
        bm.to_mesh(cm)
        bm.free()
        for m_ in SLOTS:
            cm.materials.append(m_)
        cm.transform(XF)
        co = bpy.data.objects.new(f"CorruptedRobot_Scamper_Cable.{s_}", cm)
        scene.collection.objects.link(co)
        co.parent = ob
        g_head = co.vertex_groups.new(name="Head")
        g_cab = co.vertex_groups.new(name=f"Cable.{s_}")
        g_head.add(list(range(n_socket)), 1.0, "REPLACE")
        g_cab.add(list(range(n_socket, len(cm.vertices))), 1.0, "REPLACE")
        path = [XF @ p for p in pts]
        length = sum((path[i + 1] - path[i]).length for i in range(len(path) - 1))
        co["cable_path"] = [c for p in path[::3] + [path[-1]] for c in p]
        co["cable_length"] = length
        co["cable_style"] = "armoured"
        tip_e = bpy.data.objects.new(f"CorruptedRobot_Scamper_CableTip.{s_}", None)
        tip_e.empty_display_type = "SINGLE_ARROW"
        tip_e.empty_display_size = 0.04
        tip_e.location = XF @ emitter
        tip_e.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
        scene.collection.objects.link(tip_e)
        tip_e.parent = co
        tris += sum(len(p.vertices) - 2 for p in cm.polygons)
        CABLE_INFO.append((s_, length, len(cm.vertices), sum(len(p.vertices) - 2 for p in cm.polygons),
                           tuple(round(c, 3) for c in tip_e.location), max(v.co.z for v in cm.vertices)))
if CABLES and not ARMOURED:   # concept v0.4: thin, supple braided cords that may lie on the body
    from mathutils.bvhtree import BVHTree
    CORD_R = 0.0052          # cord radius: three 2.4 mm strands twisted round a 3 mm core, ~10.5 mm across (~1 px in game)
    STRAND_R, STRAND_OFF, PITCH = 0.0024, 0.0028, 0.026
    GAP = 0.0015             # how far a resting cord sits off the plating
    # the body as built (build space), to drape the cords on it: snapped points sit on the nearest surface, and every
    # sample of the cord is pushed back out of the body
    inv = XF.inverted()
    body = BVHTree.FromPolygons([inv @ v.co for v in me.vertices], [tuple(p.vertices) for p in me.polygons])

    def onto(p, lift=0.0):
        loc, n, _, _ = body.find_nearest(p)
        return loc + n * (CORD_R + GAP + lift)

    def push_out(pts, passes=3):
        for _ in range(passes):
            for i, p in enumerate(pts):
                loc, n, _, dist = body.find_nearest(p, CORD_R + GAP + 0.004)
                if loc is not None and ((p - loc).dot(n) < CORD_R + GAP):
                    pts[i] = loc + n * (CORD_R + GAP)
            sm = [pts[0]] + [(pts[i - 1] + pts[i] * 2 + pts[i + 1]) / 4 for i in range(1, len(pts) - 1)] + [pts[-1]]
            pts[:] = sm
        return pts

    # (offset from the socket, snap onto the body?) in build space: +X the Scamper's left, +Y behind, +Z up.
    # L: up out of the socket, over the hump onto the back of the left shoulder, down the outside of the arm, and the
    #    tip resting against the forearm by the hand. R: back over the hump and down behind in a loose S, swinging free.
    PATHS4 = {
        "L": [((0, 0, 0), False), ((0.016, 0.030, 0.040), False), ((0.048, 0.070, 0.028), True),
              ((0.082, 0.062, -0.012), True), ((0.108, 0.030, -0.048), True), ((0.128, 0.010, -0.110), True),
              ((0.140, -0.006, -0.180), True), ((0.142, -0.022, -0.250), True), ((0.156, -0.024, -0.292), False),
              ((0.164, -0.008, -0.322), False)],
        "R": [((0, 0, 0), False), ((-0.014, 0.034, 0.042), False), ((-0.040, 0.090, 0.030), True),
              ((-0.070, 0.150, -0.015), False), ((-0.100, 0.195, -0.085), False), ((-0.072, 0.226, -0.160), False),
              ((-0.112, 0.248, -0.228), False), ((-0.160, 0.226, -0.285), False), ((-0.168, 0.256, -0.336), False)],
    }

    def braid(pts, m_core, m_strands):
        """Core plus three strands twisted round the centreline (parallel-transport frames)."""
        n = len(pts)
        tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
        nrm = tang[0].orthogonal().normalized()
        frames, s_acc, S = [], 0.0, []
        for i in range(n):
            if i:
                nrm = (nrm - tang[i] * nrm.dot(tang[i])).normalized()
                s_acc += (pts[i] - pts[i - 1]).length
            frames.append((nrm.copy(), tang[i].cross(nrm)))
            S.append(s_acc)

        def tube_along(cs, r, m, segs):
            rings = []
            for i in range(n):
                tn = (cs[min(i + 1, n - 1)] - cs[max(i - 1, 0)]).normalized()
                a_ = tn.orthogonal().normalized() if i == 0 else (a_ - tn * a_.dot(tn)).normalized()
                b_ = tn.cross(a_)
                rings.append([bm.verts.new(cs[i] + (a_ * math.cos(2 * math.pi * k / segs) + b_ * math.sin(2 * math.pi * k / segs)) * r)
                              for k in range(segs)])
            fs = [bm.faces.new((rings[i][k], rings[i][(k + 1) % segs], rings[i + 1][(k + 1) % segs], rings[i + 1][k]))
                  for i in range(n - 1) for k in range(segs)]
            fs += [bm.faces.new(list(reversed(rings[0]))), bm.faces.new(rings[-1])]
            finish([v for r_ in rings for v in r_], fs, m, "Head")

        tube_along(pts, 0.003, m_core, 6)
        for k in range(3):
            cs = []
            for i in range(n):
                ph = 2 * math.pi * (S[i] / PITCH + k / 3)
                fn, fb = frames[i]
                cs.append(pts[i] + (fn * math.cos(ph) + fb * math.sin(ph)) * STRAND_OFF)
            tube_along(cs, STRAND_R, m_strands[k], 6)
        return tang, frames, S

    for s_, sx in (("L", 1), ("R", -1)):
        bm = bmesh.new()
        dl = None
        SLOTS = []
        R0 = hp(sx * 0.024, 0.040, 0.010)
        ctrl = [onto(R0 + Vector(o)) if snap else R0 + Vector(o) for o, snap in PATHS4[s_]]
        pts = spline(ctrl, step=0.004)
        pts = pts[:6] + push_out(pts[6:])          # leave the first few samples alone: they come out of the socket
        d0 = (pts[1] - pts[0]).normalized()
        # small socket: a collar sunk into the back of the head and a short, slim strain relief
        tube(R0 - d0 * 0.012, R0 + d0 * 0.004, 0.0085, PLUG, "Head", segs=10)
        tube(R0 + d0 * 0.0, R0 + d0 * 0.003, 0.0095, SLEEVE, "Head", segs=10)
        tube(R0 + d0 * 0.003, R0 + d0 * 0.014, 0.0064, JACKET, "Head", r2=0.0056, segs=8)
        n_socket = len(bm.verts)
        tang, frames, S = braid(pts, JACKET, (JACKET, SLEEVE, JACKET))
        # thin gunmetal ties every ~11 cm (where a braid would be bound), skipping the ends
        nxt = 0.10
        for i in range(len(pts)):
            if nxt < S[i] < S[-1] - 0.05:
                nxt += 0.11
                tube(pts[i] - tang[i] * 0.003, pts[i] + tang[i] * 0.003, CORD_R + 0.0012, PLUG, "Head", segs=8)
        # slim plug: grip, red band, tapered nose, green emitter bead, three short prongs with glowing ends
        E, d = pts[-1], tang[-1]
        en, eb = frames[-1]
        tube(E - d * 0.009, E + d * 0.008, 0.0074, PLUG, "Head", segs=10)
        tube(E - d * 0.004, E + d * 0.000, 0.0082, SLEEVE, "Head", segs=10)
        tube(E + d * 0.008, E + d * 0.018, 0.0066, PLUG, "Head", r2=0.0050, segs=10)
        ball(E + d * 0.019, 0.0056, SPARK, "Head", u=10, v=8)
        for j in range(3):
            a = 2 * math.pi * j / 3 + 0.5
            off = en * math.cos(a) + eb * math.sin(a)
            b0 = E + d * 0.014 + off * 0.0042
            tip = b0 + d * 0.013 + off * 0.004
            bent([b0, b0 + d * 0.007 + off * 0.001, tip], 0.0010, PLUG, "Head", r_end=0.0007, segs=5)
            ball(tip, 0.0015, SPARK, "Head", u=6, v=5)
        emitter = E + d * 0.026
        bm.normal_update()
        cm = bpy.data.meshes.new(f"CorruptedRobot_Scamper_Cable.{s_}")
        bm.to_mesh(cm)
        bm.free()
        for m_ in SLOTS:
            cm.materials.append(m_)
        cm.transform(XF)
        co = bpy.data.objects.new(f"CorruptedRobot_Scamper_Cable.{s_}", cm)
        scene.collection.objects.link(co)
        co.parent = ob
        co.vertex_groups.new(name="Head").add(list(range(n_socket)), 1.0, "REPLACE")
        co.vertex_groups.new(name=f"Cable.{s_}").add(list(range(n_socket, len(cm.vertices))), 1.0, "REPLACE")
        path = [XF @ p for p in pts]
        length = sum((path[i + 1] - path[i]).length for i in range(len(path) - 1))
        co["cable_path"] = [c for p in path[::8] + [path[-1]] for c in p]
        co["cable_length"] = length
        co["cable_style"] = "braid"
        tip_e = bpy.data.objects.new(f"CorruptedRobot_Scamper_CableTip.{s_}", None)
        tip_e.empty_display_type = "SINGLE_ARROW"
        tip_e.empty_display_size = 0.03
        tip_e.location = XF @ emitter
        tip_e.rotation_euler = d.to_track_quat("Z", "Y").to_euler()
        scene.collection.objects.link(tip_e)
        tip_e.parent = co
        ctri = sum(len(p.vertices) - 2 for p in cm.polygons)
        tris += ctri
        CABLE_INFO.append((s_, length, len(cm.vertices), ctri, tuple(round(c, 3) for c in tip_e.location),
                           max(v.co.z for v in cm.vertices)))
for c in CABLE_INFO:
    print(f"SCAMPER_CABLE {c[0]} length={c[1]:.3f} verts={c[2]} tris={c[3]} tip={c[4]} top_z={c[5]:.3f}")

dims = ob.dimensions
xs = [v.co.x for v in me.vertices]
if not EXPORT:
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    print(f"SCAMPER_CONCEPT verts={len(me.vertices)} tris={tris} dims=({dims.x:.3f},{dims.y:.3f},{dims.z:.3f}) "
          f"x=({min(xs):.3f},{max(xs):.3f}) scale={s:.4f}; static mesh only, no rig, no FBX (EXPORT = False)")
    sys.exit(0)

arm = bpy.data.armatures.new("CorruptedRobot_Scamper_Rig")
rig = bpy.data.objects.new("CorruptedRobot_Scamper_Rig", arm)
scene.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for name, head, tail, parent in BONES:
    eb = arm.edit_bones.new(name)
    eb.head = Vector(head) * s + Vector((0, 0, -min(zs) * s))
    eb.tail = Vector(tail) * s + Vector((0, 0, -min(zs) * s))
    if parent:
        eb.parent = arm.edit_bones[parent]
        eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")
arm.display_type = "STICK"
ob.parent = rig
mod = ob.modifiers.new("Armature", "ARMATURE")
mod.object = rig

dims = ob.dimensions
xs = [v.co.x for v in me.vertices]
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
print(f"SCAMPER_EXPORT verts={len(me.vertices)} tris={tris} dims=({dims.x:.3f},{dims.y:.3f},{dims.z:.3f}) "
      f"x=({min(xs):.3f},{max(xs):.3f}) scale={s:.4f} floor_shift={-min(zs) * s:.4f}")
print(f"SCAMPER_EXPORT bones={len(BONE_NAMES)}:{','.join(BONE_NAMES)}")
print(f"SCAMPER_EXPORT materials={','.join(m.name for m in me.materials)} texture={tex_path}")
print(f"SCAMPER_EXPORT wrote {fbx_path}")
