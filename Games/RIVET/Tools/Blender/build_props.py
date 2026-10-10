"""Builds the warehouse prop kit and exports it for Unity.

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
b.box((0.4, 0.45, 0.34), (0.8, 0.04, 0.68), DARK)          # back wall of the alcove
# slim posts at the front corners only: full-depth side walls showed their outer face as a big grey slab
for x in (-0.03, 0.83):
    b.box((x, -0.43, 0.36), (0.06, 0.1, 0.72), STEEL)
    b.box((x, 0.43, 0.36), (0.06, 0.1, 0.72), STEEL)
b.box((0.4, 0, 0.71), (0.92, 1.0, 0.06), STEEL)            # lintel
b.box((0.4, -0.45, 0.67), (0.7, 0.03, 0.02), BAY_GLOW)     # light strip under the lintel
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
