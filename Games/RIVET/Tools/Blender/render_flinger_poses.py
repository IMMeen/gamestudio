"""Renders key frames of every Flinger clip from the rigged source, for checking the poses (and the sheet's pose strip).
  blender --background --factory-startup --python Tools/Blender/render_flinger_poses.py -- <project_root> <out_dir>
Compose with Tools/Docs/compose_flinger_poses.py."""
import bpy, math, os, sys
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
ROOT, OUT = os.path.abspath(args[0]), os.path.abspath(args[1]); os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "CorruptedRobot_Flinger.blend"))
sc = bpy.context.scene; rig = bpy.data.objects["CorruptedRobot_Flinger_Rig"]
sc.render.engine = "CYCLES"; sc.cycles.samples = 14; sc.cycles.device = "CPU"
sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"
sc.render.resolution_x = sc.render.resolution_y = 420
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
for name, loc, e in (("key", (-0.9, -1.1, 1.3), 80), ("fill", (1.6, -0.8, 0.4), 28), ("rim", (0.5, 1.4, 1.1), 60)):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e * 1.6; l.size = 0.9
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    o.rotation_euler = (Vector((0, 0, 0.7)) - o.location).to_track_quat("-Z", "Y").to_euler()
cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
cd.type = "ORTHO"; cd.ortho_scale = 2.4
cam.location = Vector((0.15, 0, 0.8)) + Vector((6, 0, 0)); cam.rotation_euler = (Vector((0.15, 0, 0.8)) - cam.location).to_track_quat("-Z", "Y").to_euler()
SHOTS = {"Flinger_Idle": [0, 30], "Flinger_Roll": [0, 15], "Flinger_Windup": [0, 15, 29], "Flinger_Throw": [0, 6, 10, 12, 18, 28],
         "Flinger_Reload": [0, 14, 20, 26, 40, 50], "Flinger_Disabled": [0]}
bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0)); bpy.context.active_object.is_shadow_catcher = True
for name, frames in SHOTS.items():
    rig.animation_data.action = bpy.data.actions[name]
    for f in frames:
        sc.frame_set(f); sc.render.filepath = os.path.join(OUT, f"{name}_{f:02d}.png"); bpy.ops.render.render(write_still=True)
print("done")
