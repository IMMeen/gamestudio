"""Adds LOD1 (about 6,000 triangles) and LOD2 (about 2,000) meshes to the Scamper's FBX (Matt's queue, 2026-11-09): decimated copies of the
skinned body, with the same vertex groups and materials, parented to the same rig, so every clip drives all three and ScamperVisuals
puts them in one LODGroup. Run after build_corrupted_scamper.py and anim_corrupted_scamper.py (it reads their Anim blend):
  blender --background --factory-startup --python Tools/Blender/add_scamper_lods.py -- <project_root>
Writes Assets/Art/Models/CorruptedRobot_Scamper.fbx again (the same export as anim_corrupted_scamper.py, plus the two LOD meshes)."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
src = os.path.join(root, "Art", "Blender", "CorruptedRobot_Scamper_Anim.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "CorruptedRobot_Scamper.fbx")
bpy.ops.wm.open_mainfile(filepath=src)
rig = bpy.data.objects["CorruptedRobot_Scamper_Rig"]
mesh = bpy.data.objects["CorruptedRobot_Scamper"]
tris0 = sum(len(p.vertices) - 2 for p in mesh.data.polygons)
lods = []
for name, target in (("CorruptedRobot_Scamper_LOD1", 6000), ("CorruptedRobot_Scamper_LOD2", 2000)):
    ob = mesh.copy()
    ob.data = mesh.data.copy()
    ob.name = name
    ob.data.name = name
    bpy.context.scene.collection.objects.link(ob)
    for m in list(ob.modifiers):
        ob.modifiers.remove(m)            # decimate the bare mesh, then put the armature back
    d = ob.modifiers.new("Decimate", "DECIMATE")
    d.decimate_type = "COLLAPSE"
    d.ratio = target / tris0
    d.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier="Decimate")
    # collapsing can leave faces wound the wrong way (Blender draws both sides, Unity culls the back): make every island's normals agree
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    # collapsing merges vertices, so weights can end up on more than four bones or not sum to one: fix both for the skinning
    bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=4)
    bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)
    bare = [v.index for v in ob.data.vertices if not any(g.weight > 0 for g in v.groups)]
    print(f"SCAMPER_LOD {name} unweighted vertices: {len(bare)}")
    ob.parent = rig
    mod = ob.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    lods.append(ob)
    print(f"SCAMPER_LOD {name} tris={tris} (LOD0 {tris0})")
flip = Matrix.Rotation(math.pi, 4, "Z")
for ob in [mesh] + lods:
    ob.data.transform(flip)
rig.data.transform(flip)
rig.animation_data.action = None
for pb in rig.pose.bones:
    pb.rotation_quaternion = Quaternion()
    pb.location = Vector()
bpy.ops.object.select_all(action="DESELECT")
for ob in [mesh] + lods:
    ob.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=fbx_path, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=False,
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
)
print(f"SCAMPER_LOD wrote {fbx_path}")
