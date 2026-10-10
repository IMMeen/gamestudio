"""Builds the Rivet droid and exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_rivet.py -- <project_root>

Writes:
  Art/Blender/Rivet.blend        editable source (outside Assets/ so Unity doesn't need Blender to import it)
  Assets/Art/Models/Rivet.fbx    what the game uses

Design (spec section 2): steel ball-bearing droid, radius 18 px = 0.18 Unity units, black-and-orange hazard band,
eight rivets that turn as it rolls, and a round core at the centre that always faces the camera.
The model faces the camera along Blender -Y. Two objects are exported:
  Rivet_Body  rolls (spins about the view axis)
  Rivet_Core  stays put, so the eye never rotates
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

R = 0.18                 # body radius in metres (= Unity units)
BAND_INNER = math.radians(38)   # band, measured as angle from the front pole
BAND_OUTER = math.radians(56)
RIVET_ANGLE = math.radians(47)
STRIPES = 16

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "Rivet.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "Rivet.fbx")
os.makedirs(os.path.dirname(blend_path), exist_ok=True)
os.makedirs(os.path.dirname(fbx_path), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1.0


def material(name, rgb, metallic=0.0, rough=0.5, emit=None, emit_strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*emit, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emit_strength
    m.diffuse_color = (*rgb, 1.0)
    return m


M_STEEL = material("Rivet_Steel", (0.72, 0.74, 0.78), metallic=1.0, rough=0.22)
M_BLACK = material("Rivet_BandBlack", (0.03, 0.03, 0.03), metallic=0.2, rough=0.45)
M_ORANGE = material("Rivet_BandOrange", (0.95, 0.42, 0.05), metallic=0.1, rough=0.4)
M_DARK = material("Rivet_DarkSteel", (0.18, 0.18, 0.2), metallic=1.0, rough=0.35)
M_CORE = material("Rivet_Core", (1.0, 0.62, 0.25), rough=0.1, emit=(1.0, 0.55, 0.2), emit_strength=2.0)
M_LENS = material("Rivet_CoreRim", (0.08, 0.08, 0.09), metallic=1.0, rough=0.3)


def new_object(name, bm, mats):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob


def front_pole_matrix():
    # bmesh spheres have their poles on Z; rotate so the pole faces the camera (-Y)
    return Matrix.Rotation(math.radians(90), 4, "X")


# ---------- body: sphere + hazard band + rivets ----------
bm = bmesh.new()
bmesh.ops.create_uvsphere(bm, u_segments=64, v_segments=32, radius=R, matrix=front_pole_matrix())
for f in bm.faces:
    f.smooth = True
    c = f.calc_center_median()
    # angle from the front pole (-Y axis)
    theta = math.acos(max(-1.0, min(1.0, -c.y / c.length)))
    if BAND_INNER <= theta <= BAND_OUTER:
        phi = math.atan2(c.z, c.x)
        stripe = int(((phi + math.pi) / (2 * math.pi)) * STRIPES) % STRIPES
        f.material_index = 1 if stripe % 2 == 0 else 2
    else:
        f.material_index = 0

# rivets: small domes sitting on the band
for k in range(8):
    phi = k * math.pi / 4
    n = Vector((math.sin(RIVET_ANGLE) * math.cos(phi), -math.cos(RIVET_ANGLE), math.sin(RIVET_ANGLE) * math.sin(phi)))
    pos = n * R
    rot = n.to_track_quat("Z", "Y").to_matrix().to_4x4()
    geom = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.016,
                                     matrix=Matrix.Translation(pos) @ rot @ Matrix.Diagonal((1, 1, 0.6, 1)))
    for f in {f for v in geom["verts"] for f in v.link_faces}:
        f.material_index = 3
        f.smooth = True

body = new_object("Rivet_Body", bm, [M_STEEL, M_BLACK, M_ORANGE, M_DARK])

# ---------- core: glowing lens in a dark rim, on the front pole ----------
bm = bmesh.new()
core_r = R * 0.34
lens = bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=16, radius=core_r,
                                 matrix=Matrix.Translation((0, -R * 0.93, 0)) @ Matrix.Diagonal((1, 0.45, 1, 1)))
for f in {f for v in lens["verts"] for f in v.link_faces}:
    f.material_index = 0
    f.smooth = True
rim = bmesh.ops.create_circle(bm, cap_ends=False, segments=48, radius=core_r * 1.18,
                              matrix=Matrix.Translation((0, -R * 0.95, 0)) @ Matrix.Rotation(math.radians(90), 4, "X"))
rim_verts = rim["verts"]
ext = bmesh.ops.extrude_edge_only(bm, edges=list({e for v in rim_verts for e in v.link_edges}))
new_verts = [e for e in ext["geom"] if isinstance(e, bmesh.types.BMVert)]
for v in new_verts:
    v.co.y += 0.02
    v.co.x *= 0.9
    v.co.z *= 0.9
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
for f in bm.faces:
    if f.material_index != 0 or any(v in rim_verts or v in new_verts for v in f.verts):
        f.material_index = 1
        f.smooth = True
core = new_object("Rivet_Core", bm, [M_CORE, M_LENS])

# ---------- save and export ----------
for ob in (body, core):
    ob.location = (0, 0, 0)

bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# The FBX exporter maps Blender -Y to Unity +Z, but the game camera looks down +Z from -Z.
# Turn the meshes 180 degrees about Z for export only, so Rivet's front lands on Unity -Z.
flip = Matrix.Rotation(math.pi, 4, "Z")
for ob in (body, core):
    ob.data.transform(flip)

bpy.ops.object.select_all(action="DESELECT")
body.select_set(True)
core.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    object_types={"MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=True,
    axis_forward="-Z",
    axis_up="Y",
    mesh_smooth_type="FACE",
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    bake_anim=False,
)

for ob in (body, core):
    d = ob.dimensions
    print(f"RIVET_EXPORT {ob.name}: verts={len(ob.data.vertices)} dims=({d.x:.3f},{d.y:.3f},{d.z:.3f})")
print(f"RIVET_EXPORT wrote {fbx_path}")
