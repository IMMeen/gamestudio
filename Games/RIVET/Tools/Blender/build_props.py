"""Builds the warehouse prop kit (and Deep Storage's vault kit) and exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_props.py -- <project_root>

Writes:
  Art/Blender/Props.blend            editable source
  Assets/Art/Models/Props.fbx        one object per prop, looked up by name in Unity (PropKit)
  Assets/Art/Textures/Concrete.png   tileable concrete albedo

Units are metres = Unity units (100 game px = 1 m). Fronts face the camera along Blender -Y.
Pivots, per object (Unity relies on these):
  Crate         unit cube centred on the origin (scaled to the crate's w x h)
  Drum          bottom centre
  GantrySeg*    one 0.4 m bay of catwalk: x 0..0.4, deck top at z 0, depth y -0.5..0.5 (tiled along x)
  Lift          unit-width freight lift: x -0.5..0.5, deck top at z 0 (scaled along x to the deck width)
  RampPanel     fallen steel panel: x 0..1 along its length, top face at z 0, low end at the origin
  Lantern       checkpoint post, bottom centre
  Pylon         exit emitter, bottom centre
  BayFrame      charging-bay alcove, bottom-left corner of the 0.8 x 0.68 opening
  Hook          weighted chain hook, top centre (hangs from the chain end)
  ChainLink     one link, centred, long axis vertical
  Orb           hexagonal power cell, centred, facing the camera
  Lamp          hanging lamp shade, top centre
  VaultPanel_*  Deep Storage hex vault panels (A, B, Cracked, Cracked2, Open): centre of the back face, a pointy-topped
                hexagon of circumradius 1 (scaled in Unity to the wall cell), front toward -Y, 7-9 cm deep
  VaultSocket   the bare socket a panel fell out of, same pivot
  VaultPanel_Fallen  the fallen panel, flat side down: pivot at the middle of that side, on the back face
  Wh*           Warehouse kit v1: WhColumn, WhPallet, WhPalletStack, WhDrum, WhDrumBlue, WhConveyor, WhPipeRun (pivot at pipe centre),
                WhLockers, WhChainPair (pivot at its top); others bottom centre, fronts toward -Y
  VaultColumn   load-bearing column (and VaultColumnLamp, with the emergency lamp housing at 2.6 m): pivot at floor
                level on the centre line of its back face; 0.46 wide, 0.36 deep, 6 m up and 1.5 m below the floor
"""
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "Props.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "Props.fbx")
tex_dir = os.path.join(root, "Assets", "Art", "Textures")
for d in (os.path.dirname(blend_path), os.path.dirname(fbx_path), tex_dir):
    os.makedirs(d, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

MATS = {}


def mat(name, rgb, metallic=0.0, rough=0.6, emit=None, strength=0.0):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m


class Builder:
    """Collects bmesh geometry with per-face material slots, then makes one object."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.slots = []

    def slot(self, m):
        if m not in self.slots:
            self.slots.append(m)
        return self.slots.index(m)

    def _tag(self, geom, m, smooth=False):
        idx = self.slot(m)
        faces = {f for v in geom["verts"] for f in v.link_faces}
        for f in faces:
            f.material_index = idx
            f.smooth = smooth

    def box(self, center, size, m, rot=None):
        mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1))
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mtx)
        self._tag(g, m)
        return g

    def cyl(self, center, r, depth, m, axis="Z", segs=16, r2=None, smooth=True):
        rot = {"Z": Matrix.Identity(4), "X": Matrix.Rotation(math.pi / 2, 4, "Y"), "Y": Matrix.Rotation(math.pi / 2, 4, "X")}[axis]
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r2 is None else r2,
                                  depth=depth, matrix=Matrix.Translation(center) @ rot)
        self._tag(g, m, smooth)
        return g

    def sphere(self, center, r, m, scale=(1, 1, 1), segs=16):
        g = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=max(6, segs // 2), radius=r,
                                      matrix=Matrix.Translation(center) @ Matrix.Diagonal((*scale, 1)))
        self._tag(g, m, True)
        return g

    def torus(self, center, major, minor, m, stretch=1.0, segs=16, ring=8, rot=None):
        verts = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            for j in range(ring):
                b = 2 * math.pi * j / ring
                x = (major + minor * math.cos(b)) * math.cos(a)
                z = (major + minor * math.cos(b)) * math.sin(a) * stretch
                y = minor * math.sin(b)
                verts.append(self.bm.verts.new(Vector((x, y, z))))
        faces = []
        for i in range(segs):
            for j in range(ring):
                a = verts[i * ring + j]
                b = verts[((i + 1) % segs) * ring + j]
                c = verts[((i + 1) % segs) * ring + (j + 1) % ring]
                d = verts[i * ring + (j + 1) % ring]
                faces.append(self.bm.faces.new((a, b, c, d)))
        mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4))
        bmesh.ops.transform(self.bm, matrix=mtx, verts=verts)
        idx = self.slot(m)
        for f in faces:
            f.material_index = idx
            f.smooth = True

    def done(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.slots:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        return ob


# ---------------- materials ----------------
WOOD = mat("Crate_Wood", (0.42, 0.29, 0.17), rough=0.85)
WOOD_DARK = mat("Crate_WoodDark", (0.26, 0.17, 0.1), rough=0.9)
STEEL = mat("Kit_Steel", (0.42, 0.44, 0.47), metallic=0.85, rough=0.45)
DARK = mat("Kit_DarkSteel", (0.12, 0.12, 0.13), metallic=0.8, rough=0.5)
RUST = mat("Kit_Rust", (0.38, 0.16, 0.07), metallic=0.4, rough=0.85)
RUST_DARK = mat("Kit_RustDark", (0.22, 0.09, 0.05), metallic=0.3, rough=0.9)
HAZ_Y = mat("Kit_HazardYellow", (0.85, 0.62, 0.08), rough=0.6)
HAZ_K = mat("Kit_HazardBlack", (0.03, 0.03, 0.03), rough=0.6)
DRUM = mat("Drum_Green", (0.17, 0.27, 0.1), metallic=0.5, rough=0.55)
GLASS = mat("Lantern_Glass", (1.0, 0.72, 0.4), rough=0.1, emit=(1.0, 0.6, 0.25), strength=3.0)
EMIT = mat("Pylon_Emitter", (0.4, 1.0, 0.6), rough=0.2, emit=(0.3, 1.0, 0.5), strength=4.0)
BAY_GLOW = mat("Bay_Glow", (0.5, 0.95, 1.0), rough=0.2, emit=(0.5, 0.95, 1.0), strength=3.0)
HOOK_GLOW = mat("Hook_Glow", (0.6, 0.55, 1.0), rough=0.3, emit=(0.5, 0.45, 1.0), strength=1.0)
ORB_GLOW = mat("Orb_Glow", (0.5, 0.9, 1.0), rough=0.1, emit=(0.5, 0.9, 1.0), strength=5.0)
BULB = mat("Lamp_Bulb", (1.0, 0.85, 0.6), rough=0.1, emit=(1.0, 0.8, 0.5), strength=6.0)

objects = []

# ---------------- crate ----------------
b = Builder("Crate")
b.box((0, 0, 0), (0.96, 0.96, 0.96), WOOD)
for y in (-0.49, 0.49):   # board frame + diagonal brace on front and back
    b.box((0, y, 0.44), (1.0, 0.04, 0.12), WOOD_DARK)
    b.box((0, y, -0.44), (1.0, 0.04, 0.12), WOOD_DARK)
    b.box((0.44, y, 0), (0.12, 0.04, 1.0), WOOD_DARK)
    b.box((-0.44, y, 0), (0.12, 0.04, 1.0), WOOD_DARK)
    b.box((0, y, 0), (1.15, 0.035, 0.1), WOOD_DARK, rot=Matrix.Rotation(math.radians(45), 4, "Y"))
objects.append(b.done())

# ---------------- broken crates (Matt, 2026-11-05) ----------------
# Two damaged variants of the unit crate; the same unit-cube bounds and a full-width top at z +0.48 (crates are solid and
# Rivet lands on them), so the game swaps them in for whole crates without changing a collider.
CRATE_IN = mat("Crate_Interior", (0.02, 0.014, 0.01), rough=1.0)
SPLINTER = mat("Crate_Splinter", (0.62, 0.5, 0.34), rough=0.9)
BLEACHED = mat("Crate_Bleached", (0.78, 0.64, 0.44), rough=0.9)   # sun- and damp-bleached board ends (the heap)


def crate_frame(b, lid=True, back=True):
    for sx in (-0.47, 0.47):          # corner posts
        for y in (-0.47, 0.47):
            b.box((sx, y, 0), (0.08, 0.08, 0.98), WOOD_DARK)
    for y in (-0.49, 0.49):           # top and bottom rails
        for z in (0.46, -0.46):
            b.box((0, y, z), (1.0, 0.04, 0.08), WOOD_DARK)
    if back:
        b.box((0, 0.46, 0), (0.94, 0.04, 0.92), WOOD)
    b.box((0, 0, -0.44), (0.92, 0.9, 0.04), WOOD)        # floor boards
    b.box((0, 0, -0.1), (0.88, 0.86, 0.7), CRATE_IN)     # dark interior


# Variant 1: the whole front and left side are gone; the lid has caved in at the middle but its front and back boards still
# span the top (the top face stays at +0.48 so Rivet lands on the boards) and the broken lid lies inside.
b = Builder("CrateBroken1")
crate_frame(b)
b.box((0.0, -0.4, 0.475), (0.96, 0.17, 0.04), WOOD)          # front lid board (intact, load-bearing)
b.box((0.0, 0.4, 0.475), (0.96, 0.17, 0.04), WOOD)           # back lid board
b.box((0.15, -0.02, -0.08), (0.5, 0.2, 0.03), WOOD, rot=Matrix.Rotation(0.5, 4, "Y"))   # fallen lid board inside
b.box((-0.1, 0.1, -0.2), (0.4, 0.16, 0.03), SPLINTER, rot=Matrix.Rotation(-0.35, 4, "Y"))
b.box((0.32, -0.5, 0.08), (0.3, 0.035, 0.5), WOOD, rot=Matrix.Rotation(0.2, 4, "Y"))      # the right slat stub left on the front
b.box((0.42, -0.505, -0.32), (0.16, 0.03, 0.2), WOOD)
b.box((-0.2, -0.55, -0.42), (0.7, 0.04, 0.12), WOOD, rot=Matrix.Rotation(0.1, 4, "Z"))    # a front plank dropped on the floor
b.box((-0.35, -0.56, -0.45), (0.3, 0.04, 0.1), SPLINTER)
b.box((-0.5, 0.0, 0.0), (0.04, 0.9, 0.3), CRATE_IN)         # the missing left side: only a stub of plank remains high up
b.box((-0.5, 0.2, 0.34), (0.04, 0.5, 0.12), WOOD)
objects.append(b.done())

# Variant 2: a heap of boards: the crate collapsed in on itself over time. No frame is left standing, only a stack of
# loose boards, posts and rails in layers; the top layer lies across at about +0.45 so the heap still has a surface to land
# on (the collider is the unit crate).
import random
rnd = random.Random(11)
b = Builder("CrateBroken2")
b.box((0, 0, -0.45), (1.0, 0.95, 0.08), WOOD_DARK)      # the floor boards, the one part still whole
for layer in range(6):
    z = -0.36 + layer * 0.15
    n = 7 if layer < 5 else 8
    for i in range(n):
        along_x = (layer + i) % 3 != 2
        length = 0.78 + rnd.random() * 0.2
        m = BLEACHED if rnd.random() < 0.6 else (WOOD if rnd.random() < 0.6 else SPLINTER)
        off = (i - (n - 1) / 2) * (0.92 / n) + (rnd.random() - 0.5) * 0.04
        tilt = (rnd.random() - 0.5) * (0.5 if layer < 5 else 0.06)
        zz = z + (rnd.random() - 0.5) * 0.03 if layer < 5 else 0.455
        if along_x:
            b.box(((rnd.random() - 0.5) * 0.14, off, zz), (length, 0.11, 0.035), m, rot=Matrix.Rotation(tilt, 4, "Y"))
        else:
            b.box((off, (rnd.random() - 0.5) * 0.14, zz), (0.11, length, 0.035), m, rot=Matrix.Rotation(tilt, 4, "X"))
for x, y, ang in ((-0.34, -0.3, 0.7), (0.3, 0.2, -0.5), (0.0, 0.34, 0.2)):   # a corner post and two rails stuck in the heap
    b.box((x, y, 0.1), (0.08, 0.08, 0.7), WOOD_DARK, rot=Matrix.Rotation(ang, 4, "Y"))
b.box((0.42, -0.5, 0.1), (0.5, 0.04, 0.09), WOOD_DARK, rot=Matrix.Rotation(0.4, 4, "Y"))
objects.append(b.done())

# ---------------- toxic drum ----------------
b = Builder("Drum")
b.cyl((0, 0, 0.25), 0.17, 0.5, DRUM, segs=24)
for z in (0.06, 0.25, 0.44):
    b.cyl((0, 0, z), 0.178, 0.025, DARK, segs=24)
b.cyl((0, 0, 0.33), 0.1725, 0.09, HAZ_Y, segs=24)
objects.append(b.done())


# ---------------- gantry bays ----------------
def gantry(name, frame, slat, missing=(), sag=(), rail_drop=0.0):
    b = Builder(name)
    w = 0.4
    # stringers sit a hair below the slat tops, and a solid plate runs under the slats, so no two faces share a
    # plane (that flickered) and the walkway reads as solid from below
    for y in (-0.48, 0.48):  # stringers
        b.box((w / 2, y, -0.046), (w, 0.04, 0.08), frame)
    b.box((w / 2, 0, -0.036), (w, 0.92, 0.012), frame)
    for i in range(5):       # slats across the depth
        if i in missing:
            continue
        x = 0.04 + i * 0.08
        rot = Matrix.Rotation(math.radians(8 if i in sag else 0), 4, "X")
        dz = -0.03 if i in sag else 0
        b.box((x, 0, -0.012 + dz), (0.06, 0.94, 0.024), slat, rot=rot)
    # back railing: post at the bay's start, top and mid rails
    b.box((0, 0.46, 0.13), (0.03, 0.03, 0.26 - rail_drop), frame)
    b.box((w / 2, 0.46, 0.25 - rail_drop), (w, 0.025, 0.025), frame,
          rot=Matrix.Rotation(math.radians(6 if rail_drop else 0), 4, "Y"))
    b.box((w / 2, 0.46, 0.13), (w, 0.02, 0.02), frame)
    return b.done()


objects.append(gantry("GantrySeg", DARK, STEEL))
objects.append(gantry("GantrySegRot", RUST_DARK, RUST, missing=(2,), sag=(4,), rail_drop=0.05))
objects.append(gantry("GantrySegRot2", RUST_DARK, RUST, missing=(0, 3), rail_drop=0.0))

# ---------------- freight lift ----------------
# a plain platform: steel deck, a frame underneath, and a cable shackle near each end (cables attach at x +/-0.42)
b = Builder("Lift")
b.box((0, 0, -0.05), (1.0, 1.05, 0.1), STEEL)
for y in (-0.5, 0.5):                       # edge channels along the front and back
    b.box((0, y, -0.06), (1.02, 0.05, 0.12), DARK)
for x in (-0.3, 0.0, 0.3):                  # cross beams underneath
    b.box((x, 0, -0.13), (0.06, 1.0, 0.06), DARK)
for x in (-0.42, 0.42):                     # shackles where the lifting cables hook on
    b.box((x, 0, 0.02), (0.06, 0.12, 0.04), DARK)
    b.torus((x, 0, 0.07), 0.03, 0.008, DARK, segs=12, ring=6)
objects.append(b.done())

# ---------------- fallen ramp panel ----------------
b = Builder("RampPanel")
b.box((0.5, 0, -0.02), (1.0, 0.9, 0.04), STEEL)
for y in (-0.3, 0.0, 0.3):
    b.box((0.5, y, -0.055), (0.98, 0.04, 0.03), DARK)
for i in range(6):  # hazard stripe at the high end
    x = 0.86 + i * 0.024
    b.box((x, 0, 0.002), (0.024, 0.9, 0.006), HAZ_Y if i % 2 == 0 else HAZ_K)
objects.append(b.done())

# ---------------- checkpoint lantern ----------------
b = Builder("Lantern")
b.cyl((0, 0, 0.02), 0.07, 0.04, DARK)
b.cyl((0, 0, 0.3), 0.022, 0.56, DARK)
b.cyl((0, 0, 0.6), 0.055, 0.08, GLASS)
for a in range(4):
    ang = a * math.pi / 2
    b.box((math.cos(ang) * 0.058, math.sin(ang) * 0.058, 0.6), (0.012, 0.012, 0.1), DARK)
b.cyl((0, 0, 0.655), 0.07, 0.02, DARK, r2=0.03)
objects.append(b.done())

# ---------------- exit pylon ----------------
b = Builder("Pylon")
b.box((0, 0, 0.04), (0.16, 0.3, 0.08), DARK)
b.box((0, 0, 0.56), (0.08, 0.22, 1.04), DARK)
for z in (0.25, 0.45, 0.65, 0.85):
    b.cyl((0, 0, z), 0.055, 0.05, EMIT, segs=12)
b.box((0, 0, 1.1), (0.12, 0.26, 0.05), DARK)
objects.append(b.done())

# ---------------- charging bay alcove ----------------
b = Builder("BayFrame")
# just the back of the alcove: no frame round the entrance, which is closed by a yellow energy field instead
# (drawn in the game by LevelEffects, and passable)
b.box((0.4, 0.45, 0.34), (0.8, 0.04, 0.68), DARK)          # back wall of the alcove
for x in (0.15, 0.4, 0.65):                                 # charging contacts in the back wall
    b.cyl((x, 0.42, 0.34), 0.04, 0.03, BAY_GLOW, axis="Y", segs=12)
objects.append(b.done())
# ---------------- chain hook ----------------
b = Builder("Hook")
b.cyl((0, 0, -0.04), 0.035, 0.08, DARK, segs=12)
b.cyl((0, 0, -0.1), 0.05, 0.05, HOOK_GLOW, segs=12)
b.torus((0, 0, -0.17), 0.045, 0.012, DARK, segs=16, ring=6, rot=Matrix.Rotation(math.pi / 2, 4, "Z"))
objects.append(b.done())

# ---------------- chain link ----------------
b = Builder("ChainLink")
b.torus((0, 0, 0), 0.02, 0.006, DARK, stretch=1.6, segs=12, ring=6)
objects.append(b.done())

# ---------------- orb: hexagonal power cell ----------------
b = Builder("Orb")
g = b.cyl((0, 0, 0), 0.09, 0.045, DARK, axis="Y", segs=6, smooth=False)
g = b.cyl((0, -0.008, 0), 0.07, 0.04, ORB_GLOW, axis="Y", segs=6, smooth=False)
objects.append(b.done())

# ---------------- hanging lamp ----------------
b = Builder("Lamp")
b.cyl((0, 0, -0.03), 0.02, 0.06, DARK, segs=10)
b.cyl((0, 0, -0.1), 0.03, 0.08, DARK, r2=0.12, segs=20)
b.sphere((0, 0, -0.15), 0.04, BULB, segs=12)
objects.append(b.done())

# Orb and hex prisms were made with their axis along Y; turn the hex so a flat edge sits on top.
orb = bpy.data.objects["Orb"]
orb.data.transform(Matrix.Rotation(math.radians(30), 4, "Y"))

# ---------------- Deep Storage vault kit (Act One art pass, Phase 1) ----------------
# The hexagonal vault panels and the load-bearing column of Deep Storage's back wall (DeepStorageVisuals). Panels are
# pointy-topped hexagons of circumradius 1 (Unity scales them to the wall's cell), machined: a bevelled frame ring,
# a recessed or raised centre plate, ribs, a boss and corner bolts. Every top-facing face of the frame and plate takes
# Vault_Dust (the tremor's dust settles on ledges). Variants: intact A and B (different depths and plates), cracked
# (the same panel split into shards along cracks from an impact, each knocked a little out of true over a dark
# socket), open (the frame with its cover hanging off one hinge and machinery behind: cooling fins, conduit, a
# junction box with a status LED), the bare socket a panel fell out of, and the fallen panel itself (lying against
# the wall's foot). The column is a structural member every 6-8 m: plinth, chamfered shaft with face strips, a hazard
# collar, a cable run with clamps up its right side, and (VaultColumnLamp) the emergency lamp's caged housing.
# Material slots are one fixed list (VAULT_MATS) so shards cut from one panel keep their indices when merged.
VAULT_PANEL = mat("Vault_Panel", (0.2, 0.215, 0.24), metallic=0.45, rough=0.7)
VAULT_PLATE = mat("Vault_PanelPlate", (0.13, 0.14, 0.16), metallic=0.4, rough=0.75)
VAULT_DUST = mat("Vault_Dust", (0.46, 0.44, 0.4), metallic=0.0, rough=0.95)
VAULT_SOCKET = mat("Vault_Socket", (0.02, 0.02, 0.025), metallic=0.2, rough=0.8)
VAULT_EDGE = mat("Vault_BrokenEdge", (0.36, 0.37, 0.39), metallic=0.3, rough=0.6)
VAULT_BOLT = mat("Vault_Bolt", (0.32, 0.33, 0.35), metallic=0.9, rough=0.45)
VAULT_FIN = mat("Vault_Fin", (0.28, 0.29, 0.31), metallic=0.85, rough=0.4)
VAULT_CONDUIT = mat("Vault_Conduit", (0.06, 0.06, 0.065), metallic=0.3, rough=0.6)
VAULT_LED = mat("Vault_LED", (1.0, 0.25, 0.08), emit=(1.0, 0.25, 0.08), strength=3.0)
VAULT_COLUMN = mat("Vault_Column", (0.11, 0.115, 0.13), metallic=0.55, rough=0.6)
VAULT_HAZ_Y = mat("Vault_HazardYellow", (0.72, 0.54, 0.08), rough=0.75)
VAULT_HAZ_K = mat("Vault_HazardBlack", (0.03, 0.03, 0.03), rough=0.8)
VAULT_LENS = mat("Vault_EmergencyLens", (0.4, 0.05, 0.02), emit=(1.0, 0.2, 0.05), strength=2.5)
VAULT_MATS = [VAULT_PANEL, VAULT_PLATE, VAULT_DUST, VAULT_SOCKET, VAULT_EDGE, VAULT_BOLT, VAULT_FIN, VAULT_CONDUIT,
              VAULT_LED, VAULT_COLUMN, VAULT_HAZ_Y, VAULT_HAZ_K, VAULT_LENS]
HEX = [(math.cos(math.radians(90 + i * 60)), math.sin(math.radians(90 + i * 60))) for i in range(6)]


class VaultBuilder(Builder):
    """Builder with fixed material slots, bevelled prisms and rings in the XZ plane (front toward -Y)."""

    def __init__(self, name):
        super().__init__(name)
        self.slots = list(VAULT_MATS)

    def _faces(self, faces, m):
        idx = self.slot(m)
        for f in faces:
            f.material_index = idx
            f.smooth = False

    def _bevel(self, edges, offset, segs=2):
        if offset <= 0 or not edges:
            return
        bmesh.ops.bevel(self.bm, geom=list(edges), offset=offset, segments=segs, affect="EDGES", profile=0.5, clamp_overlap=True)

    def prism(self, outline, y0, y1, m, bevel=0.0):
        """Prism from an outline (x, z) between y0 (front) and y1 (back); bevels the front edges."""
        front = [self.bm.verts.new((x, y0, z)) for x, z in outline]
        back = [self.bm.verts.new((x, y1, z)) for x, z in outline]
        faces = [self.bm.faces.new(front), self.bm.faces.new(list(reversed(back)))]
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            faces.append(self.bm.faces.new((front[i], back[i], back[j], front[j])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._faces(faces, m)
        self._bevel([e for e in faces[0].edges], bevel)

    def ring(self, r_out, r_in, y0, y1, m, bevel_out=0.0, bevel_in=0.0):
        """A hexagonal frame ring (outer and inner circumradius) between y0 (front) and y1 (back)."""
        fo = [self.bm.verts.new((x * r_out, y0, z * r_out)) for x, z in HEX]
        fi = [self.bm.verts.new((x * r_in, y0, z * r_in)) for x, z in HEX]
        bo = [self.bm.verts.new((x * r_out, y1, z * r_out)) for x, z in HEX]
        bi = [self.bm.verts.new((x * r_in, y1, z * r_in)) for x, z in HEX]
        faces = []
        for i in range(6):
            j = (i + 1) % 6
            faces.append(self.bm.faces.new((fo[i], fo[j], fi[j], fi[i])))   # front
            faces.append(self.bm.faces.new((bo[j], bo[i], bi[i], bi[j])))   # back
            faces.append(self.bm.faces.new((fo[j], fo[i], bo[i], bo[j])))   # outer side
            faces.append(self.bm.faces.new((fi[i], fi[j], bi[j], bi[i])))   # inner side
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._faces(faces, m)
        outer = [self.bm.edges.get((fo[i], fo[(i + 1) % 6])) for i in range(6)]
        inner = [self.bm.edges.get((fi[i], fi[(i + 1) % 6])) for i in range(6)]
        self._bevel(outer, bevel_out)
        self._bevel([e for e in inner if e and e.is_valid], bevel_in)

    def vbox(self, center, size, m, rot=None, bevel=0.0):
        mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1))
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mtx)
        faces = {f for v in g["verts"] for f in v.link_faces}
        self._faces(faces, m)
        if bevel > 0:
            self._bevel({e for f in faces for e in f.edges}, bevel)

    def bolt(self, x, y, z, r=0.026, h=0.014):
        """A hex bolt head pointing at the camera, its shank sunk into the surface behind (y)."""
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=6, radius1=r, radius2=r * 0.9, depth=h + 0.01,
                                  matrix=Matrix.Translation((x, y - h / 2 + 0.005, z)) @ Matrix.Rotation(math.pi / 2, 4, "X"))
        self._faces({f for v in g["verts"] for f in v.link_faces}, VAULT_BOLT)

    def pipe(self, a, b, r, m, segs=10):
        a, b = Vector(a), Vector(b)
        d = b - a
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r,
                                  depth=d.length, matrix=Matrix.Translation((a + b) / 2) @ rot)
        faces = {f for v in g["verts"] for f in v.link_faces}
        self._faces(faces, m)
        for f in faces:
            f.smooth = True

    def done(self):
        """As Builder.done, keeping only the material slots in use (no empty submeshes in Unity)."""
        used = sorted({f.material_index for f in self.bm.faces})
        remap = {old: new for new, old in enumerate(used)}
        for f in self.bm.faces:
            f.material_index = remap[f.material_index]
        self.slots = [VAULT_MATS[i] for i in used]
        return super().done()

    def dust(self, up=0.3):
        """Top-facing faces of the frame and plate collect dust."""
        self.bm.normal_update()
        dusty = (self.slot(VAULT_PANEL), self.slot(VAULT_PLATE), self.slot(VAULT_COLUMN))
        for f in self.bm.faces:
            if f.material_index in dusty and f.normal.z > up:
                f.material_index = self.slot(VAULT_DUST)


def panel_a(b):
    """Intact panel A: frame 7 cm deep, plate recessed 3 cm, two ribs, a boss, six corner bolts."""
    b.ring(1.0, 0.84, -0.07, 0.0, VAULT_PANEL, bevel_out=0.03, bevel_in=0.012)
    b.prism([(x * 0.86, z * 0.86) for x, z in HEX], -0.04, -0.004, VAULT_PLATE, bevel=0.008)
    for k in (-1, 1):
        b.vbox((0, -0.046, k * 0.36), (1.4, 0.016, 0.05), VAULT_PANEL, bevel=0.005)
    b.prism([(x * 0.2, z * 0.2) for x, z in HEX], -0.058, -0.03, VAULT_PANEL, bevel=0.008)
    for x, z in HEX:
        b.bolt(x * 0.92, -0.07, z * 0.92)
    for k in range(6):
        a = math.radians(k * 60)
        b.bolt(math.cos(a) * 0.14, -0.058, math.sin(a) * 0.14, r=0.011, h=0.008)


def panel_b(b):
    """Intact panel B: deeper (9 cm), a near-flush raised plate split by a vertical seam, louvre slots low down."""
    b.ring(1.0, 0.8, -0.09, 0.0, VAULT_PANEL, bevel_out=0.035, bevel_in=0.015)
    for sx in (-1, 1):   # two half plates with a 2 cm seam between them
        half = [(0.01 * sx, 0.82), (0.01 * sx, -0.82)] + [(x * 0.82, z * 0.82) for x, z in HEX if x * sx > 0.01]
        half = sorted(half, key=lambda p: math.atan2(p[1], p[0] - 0.4 * sx))
        b.prism(half, -0.08, -0.004, VAULT_PLATE, bevel=0.01)
    b.prism([(0.012, 0.8), (0.012, -0.8), (-0.012, -0.8), (-0.012, 0.8)], -0.07, -0.002, VAULT_SOCKET)   # the seam's shadow
    for k in range(5):   # louvre slots in the lower half
        b.vbox((0, -0.0815, -0.2 - k * 0.075), (0.9 - k * 0.08, 0.004, 0.022), VAULT_SOCKET)
    for x, z in HEX:
        b.bolt(x * 0.9, -0.09, z * 0.9, r=0.03)


def merge_shard(dst, src_bm, planes, move):
    """Cuts a shard out of a copy of src_bm (keeping each plane's negative side), caps the cut and adds it to dst."""
    bm = src_bm.copy()
    for co, no in planes:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, clear_outer=True)
    boundary = [e for e in bm.edges if e.is_boundary]
    if boundary:
        res = bmesh.ops.holes_fill(bm, edges=boundary, sides=0)
        for f in res["faces"]:
            f.material_index = VAULT_MATS.index(VAULT_EDGE)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bmesh.ops.transform(bm, matrix=move, verts=bm.verts[:])
    me = bpy.data.meshes.new("shard")
    bm.to_mesh(me)
    bm.free()
    dst.bm.from_mesh(me)
    bpy.data.meshes.remove(me)


def cracked(name, impact, angles, tilts):
    """Panel A split into shards by cracks running from an impact point out to the frame at the given angles."""
    src = VaultBuilder("tmp")
    panel_a(src)
    src.dust()
    b = VaultBuilder(name)
    b.prism([(x * 0.985, z * 0.985) for x, z in HEX], -0.006, 0.006, VAULT_SOCKET)   # the dark socket the gaps show
    P = Vector((impact[0], 0, impact[1]))
    angles = sorted(angles)
    for k, a0 in enumerate(angles):
        a1 = angles[(k + 1) % len(angles)] + (360 if k == len(angles) - 1 else 0)
        mid = math.radians((a0 + a1) / 2)
        # keep the wedge between the two crack rays: each plane contains a ray and the Y axis, normal pointing out
        planes = []
        for a, side in ((a0, -1), (a1, 1)):
            d = Vector((math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
            n = Vector((-d.z, 0, d.x)) * side   # perpendicular in XZ
            planes.append((P, n))
        tx, tz, ty, rot = tilts[k]
        tx, tz, ty = tx * 2.2, tz * 2.2, ty * 1.6   # gaps of 2-3 cm: the cracks have to read at gameplay distance
        c = P + Vector((math.cos(mid), 0, math.sin(mid))) * 0.45
        move = (Matrix.Translation((tx, ty, tz)) @ Matrix.Translation(c) @ Matrix.Rotation(math.radians(rot[0]), 4, "X")
                @ Matrix.Rotation(math.radians(rot[1]), 4, "Z") @ Matrix.Rotation(math.radians(rot[2]), 4, "Y") @ Matrix.Translation(-c))
        merge_shard(b, src.bm, planes, move)
    src.bm.free()
    return b.done()


b = VaultBuilder("VaultPanel_A")
panel_a(b)
b.dust()
objects.append(b.done())

b = VaultBuilder("VaultPanel_B")
panel_b(b)
b.dust()
objects.append(b.done())

# two cracked panels: three shards from a hit off-centre, and four from a hit near a corner (gaps ~1 cm, knocked
# 1-3 degrees out of true, one shard 1.5 cm proud)
objects.append(cracked("VaultPanel_Cracked", (0.16, 0.2), [25, 150, 265],
                       [(0.008, 0.006, -0.004, (1.5, -1.0, 0.0)), (-0.008, 0.004, -0.015, (-2.0, 1.5, 2.5)), (0.0, -0.01, -0.002, (1.0, 0.5, -1.5))]))
objects.append(cracked("VaultPanel_Cracked2", (-0.42, -0.3), [5, 70, 200, 300],
                       [(0.006, 0.004, -0.006, (1.0, 0.8, 0.0)), (-0.002, 0.008, -0.002, (-1.2, -0.5, 1.0)),
                        (-0.012, -0.006, -0.016, (2.5, 2.0, -3.0)), (0.004, -0.01, -0.004, (-1.0, -1.0, 1.0))]))

# open: the frame, the dark recess, machinery behind, and the cover hanging off its lower-left hinge
b = VaultBuilder("VaultPanel_Open")
b.ring(1.0, 0.84, -0.07, 0.0, VAULT_PANEL, bevel_out=0.03, bevel_in=0.012)
for x, z in HEX:
    b.bolt(x * 0.92, -0.07, z * 0.92)
b.prism([(x * 0.86, z * 0.86) for x, z in HEX], -0.004, 0.008, VAULT_SOCKET)
for k in range(9):   # cooling fins
    b.vbox((-0.14, -0.03, 0.06 + k * 0.05), (0.72 - abs(k - 4) * 0.03, 0.05, 0.012), VAULT_FIN)
for sx in (-0.52, 0.12):   # fin brackets
    b.vbox((sx, -0.03, 0.26), (0.03, 0.052, 0.46), VAULT_CONDUIT)
for x in (0.44, 0.52):   # conduit running behind the frame
    b.pipe((x, -0.03, -0.8), (x, -0.03, 0.8), 0.026, VAULT_CONDUIT)
for z in (-0.4, 0.0, 0.4):
    b.vbox((0.48, -0.04, z), (0.15, 0.04, 0.035), VAULT_BOLT, bevel=0.004)
b.vbox((-0.12, -0.035, -0.3), (0.34, 0.06, 0.22), VAULT_COLUMN, bevel=0.008)   # junction box
b.vbox((-0.02, -0.067, -0.25), (0.035, 0.008, 0.022), VAULT_LED)               # its status LED
b.vbox((-0.21, -0.067, -0.25), (0.08, 0.006, 0.012), VAULT_SOCKET)             # a dead readout slot beside it
for k, (x0, sag) in enumerate(((-0.2, 0.12), (-0.08, 0.2), (0.02, 0.09))):     # cables out of the box, sagging to the conduit
    pts = [Vector((x0 + (0.46 - x0) * u, -0.03 - 0.004 * k, -0.41 - sag * math.sin(math.pi * u))) for u in (0, 0.25, 0.5, 0.75, 1)]
    for p0, p1 in zip(pts, pts[1:]):
        b.pipe(p0, p1, 0.011, VAULT_CONDUIT, segs=6)
cover = VaultBuilder("tmp")
cover.prism([(x * 0.86, z * 0.86) for x, z in HEX], -0.03, 0.0, VAULT_PLATE, bevel=0.008)
for k in (-1, 1):
    cover.vbox((0, -0.036, k * 0.36), (1.4, 0.016, 0.05), VAULT_PANEL, bevel=0.005)
hinge = Vector((HEX[2][0] * 0.82, 0, HEX[2][1] * 0.82))   # the lower-left corner
move = Matrix.Translation((0, -0.1, 0)) @ Matrix.Translation(hinge) @ Matrix.Rotation(math.radians(-38), 4, "Y") @ Matrix.Translation(-hinge)
merge_shard(b, cover.bm, [], move)
cover.bm.free()
b.dust()
objects.append(b.done())

# the bare socket a panel fell out of: dark backing, torn brackets at the corners, cut cables hanging from the top
b = VaultBuilder("VaultSocket")
b.prism([(x * 0.97, z * 0.97) for x, z in HEX], -0.008, 0.006, VAULT_SOCKET)
for i, (x, z) in enumerate(HEX):
    rot = Matrix.Rotation(math.radians(-(90 + i * 60)), 4, "Y")
    b.vbox((x * 0.86, -0.02, z * 0.86), (0.14, 0.03, 0.05), VAULT_COLUMN, rot=rot, bevel=0.004)
    b.bolt(x * 0.86, -0.035, z * 0.86, r=0.018)
for x, ln in ((-0.18, 0.5), (0.05, 0.32), (0.22, 0.62)):
    b.pipe((x, -0.03, 0.85), (x + 0.03, -0.03, 0.85 - ln), 0.014, VAULT_CONDUIT, segs=6)
    b.pipe((x + 0.03, -0.03, 0.85 - ln), (x + 0.032, -0.03, 0.85 - ln - 0.03), 0.009, VAULT_EDGE, segs=6)   # bare wire end
b.vbox((0, -0.025, 0.0), (0.5, 0.034, 0.06), VAULT_CONDUIT)   # the mounting rail across the socket
objects.append(b.done())

# the fallen panel: panel A with a corner snapped off, turned flat side down, pivot at the middle of that side
src = VaultBuilder("tmp")
panel_a(src)
b = VaultBuilder("VaultPanel_Fallen")
corner = Vector((HEX[0][0] * 0.6, 0, HEX[0][1] * 0.6))
lay = Matrix.Translation((0, 0, 0.866)) @ Matrix.Rotation(math.radians(30), 4, "Y")
merge_shard(b, src.bm, [(corner, Vector((0.25, 0, 1)).normalized())], lay)
src.bm.free()
b.dust()
objects.append(b.done())


def clip_poly(poly, x0, x1, z0, z1):
    """Sutherland-Hodgman clip of an (x, z) polygon to a rectangle."""
    def clip(pts, inside, cut):
        out = []
        for i in range(len(pts)):
            a, c = pts[i - 1], pts[i]
            if inside(c):
                if not inside(a):
                    out.append(cut(a, c))
                out.append(c)
            elif inside(a):
                out.append(cut(a, c))
        return out

    def at_x(xv):
        return lambda a, c: (xv, a[1] + (c[1] - a[1]) * (xv - a[0]) / (c[0] - a[0]))

    def at_z(zv):
        return lambda a, c: (a[0] + (c[0] - a[0]) * (zv - a[1]) / (c[1] - a[1]), zv)

    for inside, cut in ((lambda p: p[0] >= x0, at_x(x0)), (lambda p: p[0] <= x1, at_x(x1)),
                        (lambda p: p[1] >= z0, at_z(z0)), (lambda p: p[1] <= z1, at_z(z1))):
        poly = clip(poly, inside, cut)
        if not poly:
            break
    return poly


COL_W, COL_D, COL_H = 0.46, 0.36, 6.0   # shaft width, depth, height above the floor (the ceiling band hides the top)


def column(name, lamp):
    """Load-bearing column, pivot at floor level on the centre line of its back; front toward -Y. Runs 1.5 m below the
    floor so its foot never shows a gap behind the floor slab."""
    b = VaultBuilder(name)
    yb = 0.0                       # the back face
    yf = yb - COL_D                # the shaft's front
    yc = (yb + yf) / 2
    b.vbox((0, yc, (COL_H - 1.5) / 2), (COL_W, COL_D, COL_H + 1.5), VAULT_COLUMN, bevel=0.035)
    b.vbox((0, yc - 0.03, -0.6), (0.66, COL_D + 0.06, 1.8), VAULT_COLUMN, bevel=0.025)   # plinth, its top 0.3 above the floor
    for sx in (-1, 1):
        b.bolt(sx * 0.24, yf - 0.06, 0.18, r=0.03, h=0.016)
        b.vbox((sx * 0.165, yf - 0.006, 2.2), (0.06, 0.02, 3.5), VAULT_PLATE, bevel=0.006)   # face strips
    for z in (0.6, 1.9, 3.3, 4.2):   # bolted splice plates
        b.vbox((0, yf - 0.012, z), (0.36, 0.03, 0.14), VAULT_PLATE, bevel=0.008)
        for sx in (-0.13, 0.13):
            b.bolt(sx, yf - 0.027, z, r=0.016, h=0.01)
    # hazard collar at waist height: a yellow band 2 cm proud, black 45-degree stripes 1.5 mm proud of its front
    z0, z1 = 0.95, 1.3
    b.vbox((0, yc, (z0 + z1) / 2), (COL_W + 0.04, COL_D + 0.04, z1 - z0), VAULT_HAZ_Y, bevel=0.008)
    yfc = yf - 0.02
    w = 0.07
    for k in range(-8, 10):
        c = k * 2 * w
        stripe = [(c - 1, z0 - 1), (c + w - 1, z0 - 1), (c + w + 1, z0 + 1), (c + 1, z0 + 1)]
        poly = clip_poly(stripe, -(COL_W + 0.04) / 2 + 0.008, (COL_W + 0.04) / 2 - 0.008, z0 + 0.008, z1 - 0.008)
        if len(poly) >= 3:
            b.prism(poly, yfc - 0.0015, yfc + 0.002, VAULT_HAZ_K)
    # cable run up the right side: three cables and a clamp every 0.55 m
    xs = COL_W / 2 + 0.03
    for (dy, r) in ((-0.1, 0.02), (-0.16, 0.016), (-0.22, 0.016)):
        b.pipe((xs, dy, -1.5), (xs, dy, COL_H), r, VAULT_CONDUIT)
    z = 0.5
    while z < COL_H:
        b.vbox((xs, -0.16, z), (0.06, 0.2, 0.04), VAULT_BOLT, bevel=0.004)
        z += 0.55
    if lamp:   # the emergency lamp's caged housing (lens centre 2.6 m up, where the levels' lamps hang)
        zl = 2.6
        b.vbox((0, yf - 0.06, zl), (0.26, 0.12, 0.34), VAULT_COLUMN, bevel=0.01)
        b.vbox((0, yf - 0.13, zl + 0.2), (0.32, 0.18, 0.04), VAULT_COLUMN, bevel=0.006)   # hood
        b.vbox((0, yf - 0.125, zl), (0.14, 0.03, 0.2), VAULT_LENS, bevel=0.01)
        for sx in (-0.09, -0.03, 0.03, 0.09):
            b.vbox((sx, yf - 0.165, zl), (0.012, 0.012, 0.3), VAULT_BOLT)
        for dz in (-0.08, 0.08):
            b.vbox((0, yf - 0.172, zl + dz), (0.2, 0.012, 0.012), VAULT_BOLT)
    b.dust(up=0.6)
    return b.done()


objects.append(column("VaultColumn", False))
objects.append(column("VaultColumnLamp", True))

# ---------------- Warehouse kit v1 (Act Two art pass) ----------------
# Pieces for the abandoned warehouse (Levels 16-26): an I-beam column (foreground silhouette and wall member), a pallet,
# a loaded pallet stack, two drums, a roller conveyor, a pipe run with a valve, a locker bank with one door ajar and a
# pair of hanging chains. Pivots: bottom centre on the floor, except WhPipeRun (centre of the pipe) and WhChainPair (top
# centre). Fronts face -Y, the game camera. Edges are bevel-free boxes with 1-3 cm chamfer-like steps so they catch light.
CARD = mat("Wh_Carton", (0.22, 0.17, 0.11), rough=0.9)
CARD_DARK = mat("Wh_CartonDark", (0.14, 0.105, 0.07), rough=0.95)
WRAP = mat("Wh_Wrap", (0.24, 0.26, 0.27), rough=0.25)
DRUM_GREY = mat("Wh_DrumGrey", (0.13, 0.14, 0.15), metallic=0.7, rough=0.5)
DRUM_BLUE = mat("Wh_DrumBlue", (0.035, 0.075, 0.15), metallic=0.6, rough=0.5)
LOCKER = mat("Wh_Locker", (0.07, 0.1, 0.09), metallic=0.5, rough=0.6)


def wh_column(name):
    b = Builder(name)
    H = 6.0
    for sy in (-0.15, 0.15):   # flanges
        b.box((0, sy, (H - 1.0) / 2), (0.3, 0.035, H + 1.0), STEEL)
    b.box((0, 0, (H - 1.0) / 2), (0.04, 0.3, H + 1.0), DARK)   # web
    b.box((0, 0, 0.02), (0.56, 0.5, 0.04), DARK)               # base plate
    for sx in (-0.23, 0.23):
        for sy in (-0.2, 0.2):
            b.cyl((sx, sy, 0.065), 0.026, 0.05, STEEL, segs=6)
    for z0, z1 in ((0.05, 0.6), (1.4, 1.7), (3.1, 3.4)):       # rust bleed down the flanges
        b.box((0, -0.168, (z0 + z1) / 2), (0.28, 0.006, z1 - z0), RUST_DARK)
    b.box((0, -0.168, 1.05), (0.3, 0.008, 0.16), HAZ_Y)        # hazard band
    for i in range(6):
        b.box((-0.12 + i * 0.048, -0.173, 1.05), (0.022, 0.008, 0.16), HAZ_K, rot=Matrix.Rotation(0.6, 4, "Y"))
    b.box((0, -0.19, 4.9), (0.34, 0.04, 0.05), STEEL)           # brace stub
    return b.done()


def wh_pallet(name, cx=0.0, cz=0.0, b=None):
    own = b is None
    b = b or Builder(name)
    for x in (-0.52, 0, 0.52):       # bearers
        b.box((cx + x, 0, cz + 0.05), (0.1, 0.8, 0.09), WOOD_DARK)
    for i in range(7):               # top boards
        b.box((cx, -0.36 + i * 0.12, cz + 0.105), (1.2, 0.1, 0.022), WOOD)
    for y in (-0.33, 0.33):          # bottom boards
        b.box((cx, y, cz + 0.011), (1.2, 0.09, 0.022), WOOD)
    return b.done() if own else None


def wh_stack(name):
    b = Builder(name)
    wh_pallet(name, 0, 0, b)
    zc = 0.126
    for layer in range(3):
        for ix in (-0.3, 0.3):
            for iy in (-0.2, 0.2):
                jit = 0.012 * ((ix * 7 + iy * 5 + layer * 3) % 2 - 0.5)
                h = 0.34
                m = CARD if (layer + (ix > 0)) % 2 else CARD_DARK
                b.box((ix + jit, iy, zc + h / 2), (0.56, 0.38, h - 0.004), m)
                b.box((ix + jit, iy - 0.192, zc + h / 2), (0.56, 0.004, 0.05), CARD_DARK)   # tape band
        zc += 0.34
    for z in (0.35, 0.7):                                                           # two wrap straps
        b.box((0, 0, z), (1.17, 0.79, 0.012), WRAP)
    b.box((0.05, -0.41, 0.8), (1.18, 0.004, 0.012), WRAP)
    return b.done()


def wh_drum(name, m, dent=False):
    b = Builder(name)
    b.cyl((0, 0, 0.44), 0.29, 0.88, m, segs=20)
    for z in (0.18, 0.44, 0.7):    # rolling hoops
        b.cyl((0, 0, z), 0.3, 0.04, DARK, segs=20)
    b.cyl((0, 0, 0.895), 0.27, 0.03, DARK, segs=20)
    b.cyl((0.1, 0.07, 0.915), 0.05, 0.02, STEEL, segs=10)
    if dent:
        for dx, dz, hh in ((-0.12, 0.62, 0.34), (0.02, 0.58, 0.46), (0.16, 0.66, 0.26)):   # rust runs from the seam
            b.box((dx, -0.295, dz), (0.03, 0.008, hh), RUST_DARK)
        b.cyl((0, 0, 0.44), 0.295, 0.04, RUST, segs=20)
    return b.done()


def wh_conveyor(name):
    b = Builder(name)
    L = 2.4
    for sy in (-0.3, 0.3):
        b.box((0, sy, 0.72), (L, 0.04, 0.12), DARK)       # side rails
    for x in (-L / 2 + 0.1, 0, L / 2 - 0.1):             # legs
        for sy in (-0.28, 0.28):
            b.box((x, sy, 0.33), (0.05, 0.04, 0.66), STEEL)
        b.box((x, 0, 0.12), (0.05, 0.56, 0.03), STEEL)
    for i in range(13):                                   # rollers
        b.cyl((-L / 2 + 0.1 + i * (L - 0.2) / 12, 0, 0.74), 0.04, 0.56, STEEL, axis="Y", segs=10)
    b.box((0.8, -0.34, 0.5), (0.5, 0.05, 0.3), RUST_DARK)  # a seized drive housing
    return b.done()


def wh_pipe(name):
    b = Builder(name)
    L = 3.0
    b.cyl((0, 0, 0), 0.12, L, DARK, axis="X", segs=14)
    for x in (-1.0, 0.0, 1.0):
        b.cyl((x, 0, 0), 0.165, 0.05, STEEL, axis="X", segs=14)
        for a in range(6):
            ang = a * math.pi / 3
            b.cyl((x, 0.15 * math.sin(ang), 0.15 * math.cos(ang)), 0.016, 0.07, STEEL, axis="X", segs=6)
    for x in (-0.5, 0.5):                                 # hangers
        b.box((x, 0, 0.45), (0.025, 0.025, 0.76), DARK)
    b.cyl((0.0, -0.01, 0.23), 0.04, 0.2, STEEL, segs=8)   # valve stem
    b.torus((0.0, -0.02, 0.33), 0.11, 0.015, RUST, rot=Matrix.Rotation(math.pi / 2, 4, "X"))
    b.box((0, -0.02, 0.33), (0.22, 0.012, 0.012), RUST)
    b.box((0, -0.02, 0.33), (0.012, 0.012, 0.22), RUST)
    b.box((-0.45, -0.12, -0.02), (0.18, 0.04, 0.1), RUST_DARK)   # a weep stain
    return b.done()


def wh_lockers(name):
    b = Builder(name)
    for i in range(4):
        x = -0.6 + i * 0.4
        b.box((x, 0, 0.93), (0.39, 0.5, 1.8), LOCKER)
        if i == 2:   # door ajar
            ang = Matrix.Rotation(-1.0, 4, "Z")
            b.box((x - 0.19 + 0.17, -0.34, 0.93), (0.36, 0.02, 1.74), DARK, rot=ang)
            b.box((x, -0.22, 0.93), (0.33, 0.04, 1.7), DARK)
        else:
            b.box((x, -0.255, 0.93), (0.35, 0.012, 1.74), LOCKER)
            for k in range(4):
                b.box((x, -0.264, 1.48 + k * 0.045), (0.2, 0.008, 0.016), DARK)
            b.box((x + 0.12, -0.268, 0.95), (0.025, 0.02, 0.1), STEEL)
    b.box((0, 0, 1.84), (1.62, 0.52, 0.04), DARK)                 # cap
    b.box((0.4, -0.13, 1.88), (0.4, 0.2, 0.025), RUST_DARK)       # dust-rust on the top
    return b.done()


def wh_chains(name):
    b = Builder(name)
    for cx, n in ((-0.09, 80), (0.09, 64)):
        for i in range(n):
            z = -i * 0.062
            if i % 2:
                b.box((cx, 0, z), (0.014, 0.05, 0.07), DARK)
            else:
                b.box((cx, 0, z), (0.05, 0.014, 0.07), DARK)
    b.box((0, 0, 0.03), (0.3, 0.06, 0.06), STEEL)
    return b.done()


objects.append(wh_column("WhColumn"))
objects.append(wh_pallet("WhPallet"))
objects.append(wh_stack("WhPalletStack"))
objects.append(wh_drum("WhDrum", DRUM_GREY))
objects.append(wh_drum("WhDrumBlue", DRUM_BLUE, dent=True))
objects.append(wh_conveyor("WhConveyor"))
objects.append(wh_pipe("WhPipeRun"))
objects.append(wh_lockers("WhLockers"))
objects.append(wh_chains("WhChainPair"))

# ---------------- concrete texture (tileable, numpy) ----------------
def tileable_noise(n, octaves, seed):
    rng = np.random.default_rng(seed)
    out = np.zeros((n, n))
    amp = 1.0
    for o in range(octaves):
        f = 4 * 2 ** o
        noise = rng.standard_normal((n, n))
        spec = np.fft.fft2(noise)
        ky = np.fft.fftfreq(n)[:, None] * n
        kx = np.fft.fftfreq(n)[None, :] * n
        k = np.sqrt(kx ** 2 + ky ** 2)
        filt = np.exp(-(k / f) ** 2)
        layer = np.real(np.fft.ifft2(spec * filt))
        layer /= np.abs(layer).max() + 1e-9
        out += layer * amp
        amp *= 0.5
    out -= out.min()
    out /= out.max()
    return out


N = 512
base = tileable_noise(N, 5, 7)
stains = tileable_noise(N, 2, 11)
speck = np.random.default_rng(3).random((N, N))
v = 0.30 + 0.14 * base - 0.08 * np.clip(stains - 0.55, 0, 1) * 4 + 0.05 * (speck > 0.985)
rgb = np.stack([v * 0.98, v * 0.98, v * 1.0, np.ones_like(v)], axis=-1)
img = bpy.data.images.new("Concrete", N, N, alpha=True)
img.pixels.foreach_set(np.clip(rgb, 0, 1).astype(np.float32).ravel())
img.filepath_raw = os.path.join(tex_dir, "Concrete.png")
img.file_format = "PNG"
img.save()

# ---------------- save and export ----------------
for i, ob in enumerate(objects):
    ob.location = (0, 0, 0)
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# The FBX exporter maps Blender -Y to Unity +Z, but the game camera looks down +Z from -Z:
# turn meshes 180 degrees about Z for export so fronts land on Unity -Z (same as build_rivet.py).
flip = Matrix.Rotation(math.pi, 4, "Z")
for ob in objects:
    ob.data.transform(flip)

bpy.ops.object.select_all(action="DESELECT")
for ob in objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = objects[0]
bpy.ops.export_scene.fbx(
    filepath=fbx_path, use_selection=True, object_types={"MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
)
for ob in objects:
    d = ob.dimensions
    print(f"PROPS_EXPORT {ob.name}: verts={len(ob.data.vertices)} dims=({d.x:.3f},{d.y:.3f},{d.z:.3f})")
print(f"PROPS_EXPORT wrote {fbx_path}")
