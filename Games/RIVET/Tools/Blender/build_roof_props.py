"""Builds the warehouse roof's dressing for the rooftop scene "The beacon" (cutscene production review) and exports it.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_roof_props.py -- <project_root>

Writes:
  Art/Blender/RoofProps.blend                editable source
  Assets/Resources/RivetCity/RoofProps.fbx   one object per prop, spawned by name (Cutscenes, through a PropKit)

Units are metres; Rivet is 0.36 across. Fronts face Blender -Y (Unity -Z). Pivots:
  StairHouse   bottom centre; 1.8 x 1.8 x 2.2 block with a door opening (0.6 wide, 0.9 high) in its +X face, a lintel,
               a ledge, a vent hood and a conduit; the doorway's inside is dark (the game lights it)
  StairDoor    the hinge (the opening's -Y edge, at the bottom); a 0.58 x 0.88 steel door that swings about Z
  WaterTank    bottom centre; a riveted drum on four legs with a ladder
  PipeRun      its west end on the roof; a 4 m run of two pipes on saddles, with a bend up into a stub
  AntennaMast  bottom centre; a 3.5 m lattice mast with guy anchors and a dish
  Parapet      a 1 m length of low wall (0.25 high, 0.25 deep), centred, with its coping
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "RoofProps.blend")
fbx_path = os.path.join(root, "Assets", "Resources", "RivetCity", "RoofProps.fbx")
for d in (os.path.dirname(blend_path), os.path.dirname(fbx_path)):
    os.makedirs(d, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
MATS = {}


def mat(name, rgb, metallic=0.0, rough=0.7):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metallic; b.inputs["Roughness"].default_value = rough
    m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m


CONCRETE = mat("Roof_Concrete", (0.3, 0.29, 0.28), 0, 0.9)
TAR = mat("Roof_Tar", (0.08, 0.08, 0.085), 0.1, 0.8)
STEEL = mat("Roof_Steel", (0.32, 0.33, 0.35), 0.8, 0.5)
RUST = mat("Roof_Rust", (0.32, 0.15, 0.08), 0.4, 0.9)
DARK = mat("Roof_Dark", (0.02, 0.02, 0.02), 0, 0.9)


class Builder:
    def __init__(self, name):
        self.name, self.bm, self.slots = name, bmesh.new(), []

    def tag(self, faces, m, smooth=False):
        if m not in self.slots:
            self.slots.append(m)
        i = self.slots.index(m)
        for f in faces:
            f.material_index = i; f.smooth = smooth

    def box(self, c, size, m, rot=None):
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=Matrix.Translation(c) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1)))
        self.tag({f for v in g["verts"] for f in v.link_faces}, m)

    def cyl(self, a, b, r, m, segs=16):
        a, b = Vector(a), Vector(b); d = b - a
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r, depth=d.length, matrix=Matrix.Translation((a + b) / 2) @ rot)
        self.tag({f for v in g["verts"] for f in v.link_faces}, m, True)

    def done(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(self.name); self.bm.to_mesh(me); self.bm.free()
        for m in self.slots:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me); scene.collection.objects.link(ob)
        return ob


objects = []
# ---- stair house: walls around a door opening in the +X face ----
b = Builder("StairHouse")
W, H, D = 1.8, 2.2, 1.8
b.box((-0.05, 0, H / 2), (W - 0.1, D, H), CONCRETE)                    # the block (its +X face at x 0.85)
for y0, y1 in ((-0.9, -0.3), (0.3, 0.9)):                               # the +X wall either side of the opening, proud
    b.box((0.875, (y0 + y1) / 2, H / 2), (0.05, y1 - y0, H), CONCRETE)
b.box((0.875, 0, 0.9 + (H - 0.9) / 2), (0.05, 0.6, H - 0.9), CONCRETE)  # above the opening
b.box((0.84, 0, 0.45), (0.02, 0.58, 0.88), DARK)                        # the dark stairwell inside
b.box((0.92, 0, 0.94), (0.1, 0.74, 0.08), STEEL)                        # lintel
b.box((0, 0, H + 0.04), (W + 0.1, D + 0.1, 0.08), TAR)                  # roof cap
b.box((-0.4, 0.4, H + 0.3), (0.5, 0.5, 0.45), STEEL)                    # vent hood
b.cyl((0.9, -0.75, 0.0), (0.9, -0.75, H), 0.03, RUST, 10)               # conduit
objects.append(b.done())

b = Builder("StairDoor")
b.box((0.015, 0.29, 0.44), (0.03, 0.58, 0.88), STEEL)
b.box((0.04, 0.5, 0.45), (0.03, 0.06, 0.03), DARK)                      # handle
for z in (0.12, 0.76):
    b.box((0.035, 0.05, z), (0.02, 0.1, 0.06), RUST)                    # hinges
objects.append(b.done())

# ---- water tank ----
b = Builder("WaterTank")
for sx in (-0.45, 0.45):
    for sy in (-0.45, 0.45):
        b.cyl((sx, sy, 0), (sx, sy, 1.2), 0.04, STEEL, 8)
b.box((0, 0, 1.22), (1.2, 1.2, 0.06), STEEL)
b.cyl((0, 0, 1.25), (0, 0, 2.6), 0.62, RUST, 32)
for z in (1.5, 2.0, 2.45):
    b.cyl((0, 0, z - 0.02), (0, 0, z + 0.02), 0.635, STEEL, 32)
b.cyl((0, 0, 2.6), (0, 0, 2.75), 0.3, STEEL, 16)
for z in [0.2 + k * 0.25 for k in range(10)]:
    b.box((0.66, 0, z), (0.02, 0.3, 0.02), STEEL)
b.box((0.66, -0.15, 1.3), (0.02, 0.02, 2.6), STEEL); b.box((0.66, 0.15, 1.3), (0.02, 0.02, 2.6), STEEL)
objects.append(b.done())

# ---- pipe run ----
b = Builder("PipeRun")
for k, y in enumerate((0, 0.18)):
    b.cyl((0, y, 0.18 + k * 0.02), (4, y, 0.18 + k * 0.02), 0.06 - k * 0.015, STEEL if k == 0 else RUST, 14)
for x in (0.3, 1.5, 2.7, 3.8):
    b.box((x, 0.09, 0.07), (0.1, 0.4, 0.14), CONCRETE)
b.cyl((4, 0, 0.18), (4, 0, 0.9), 0.06, STEEL, 14)
b.cyl((4, 0, 0.9), (4, 0, 0.98), 0.08, STEEL, 14)
objects.append(b.done())

# ---- antenna mast ----
b = Builder("AntennaMast")
for a in (0, 120, 240):
    r = math.radians(a)
    b.cyl((math.cos(r) * 0.18, math.sin(r) * 0.18, 0), (math.cos(r) * 0.05, math.sin(r) * 0.05, 3.5), 0.015, STEEL, 6)
for z in [0.3 + k * 0.4 for k in range(8)]:
    s = 0.18 - 0.13 * z / 3.5
    pts = [(math.cos(math.radians(a)) * s, math.sin(math.radians(a)) * s, z) for a in (0, 120, 240)]
    for i in range(3):
        b.cyl(pts[i], pts[(i + 1) % 3], 0.008, STEEL, 4)
b.cyl((0, 0, 3.0), (-0.25, -0.1, 2.9), 0.012, STEEL, 6)
g = bmesh.ops.create_cone(b.bm, cap_ends=True, segments=20, radius1=0.25, radius2=0.04, depth=0.1, matrix=Matrix.Translation((-0.3, -0.12, 2.9)) @ Matrix.Rotation(math.radians(70), 4, "Y"))
b.tag({f for v in g["verts"] for f in v.link_faces}, STEEL)
for a in (30, 150, 270):
    r = math.radians(a)
    b.box((math.cos(r) * 1.4, math.sin(r) * 1.4, 0.04), (0.12, 0.12, 0.08), CONCRETE)
objects.append(b.done())

# ---- parapet ----
b = Builder("Parapet")
b.box((0, 0, 0.12), (1.0, 0.25, 0.24), CONCRETE)
b.box((0, 0, 0.255), (1.02, 0.3, 0.04), CONCRETE)
objects.append(b.done())

for ob in objects:
    ob.location = (0, 0, 0)
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
flip = Matrix.Rotation(math.pi, 4, "Z")
for ob in objects:
    ob.data.transform(flip)
bpy.ops.object.select_all(action="DESELECT")
for ob in objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = objects[0]
bpy.ops.export_scene.fbx(filepath=fbx_path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
for ob in objects:
    d = ob.dimensions
    print(f"ROOF_EXPORT {ob.name}: verts={len(ob.data.vertices)} dims=({d.x:.2f},{d.y:.2f},{d.z:.2f})")
