"""Renders keyframes of each Corrupted Robot Loader clip from Art/Blender/CorruptedRobot_Loader_Anim.blend for the
animation contact sheet (compose with Tools/Docs/compose_corrupted_loader_anim.ps1).
Usage: blender --background --factory-startup --python render_corrupted_loader_anim.py -- <out_dir>"""
import bpy, math, sys, os
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
only = set(args[1:])                     # optional: clip names to render (default all)
os.makedirs(out, exist_ok=True)
proj = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
bpy.ops.wm.open_mainfile(filepath=os.path.join(proj, "Art", "Blender", "CorruptedRobot_Loader_Anim.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.device = "CPU"; sc.cycles.use_denoising = True
sc.render.film_transparent = True
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
S = 3.2
for name, loc, e in (("key", (-0.7, -0.9, 0.9), 38), ("fill", (0.9, -0.5, 0.2), 12), ("rim", (0.3, 0.9, 0.7), 30), ("top", (0, 0, 1.2), 10)):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e * S * S * 0.5; l.size = 0.6 * S
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = Vector(loc) * S + Vector((0, 0, 0.7))
    o.rotation_euler = (Vector((0, 0, 0.7)) - o.location).to_track_quat("-Z", "Y").to_euler()
bpy.ops.mesh.primitive_plane_add(size=12, location=(0, 0, 0))
bpy.context.active_object.is_shadow_catcher = True
rig = bpy.data.objects["CorruptedRobot_Loader_Rig"]
cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
cam_data.type = "ORTHO"; cam_data.ortho_scale = 2.0
sc.render.resolution_x, sc.render.resolution_y = 380, 440


def aim(t, scale):
    t = Vector(t)
    a, e = math.radians(58), math.radians(8)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * 6
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.ortho_scale = scale


# the attack raises the arms overhead: frame it wider (all frames of one clip share one camera)
CAMS = {"Loader_Attack": ((0, -0.2, 1.0), 2.55)}
FRAMES = {
    "Loader_Wander": [0, 6, 12, 18, 24, 30, 36, 42],
    "Loader_Idle": [0, 20, 40, 60, 76, 80, 100],
    "Loader_Sense": [0, 2, 4, 8, 14, 22, 36],
    "Loader_Attack": [0, 10, 17, 21, 24, 26, 32, 54],
}
for act_name, frames in FRAMES.items():
    if only and act_name not in only:
        continue
    aim(*CAMS.get(act_name, ((0, -0.12, 0.78), 2.0)))
    rig.animation_data.action = bpy.data.actions[act_name]
    for f in frames:
        sc.frame_set(f)
        sc.render.filepath = os.path.join(out, f"{act_name}_{f:03d}.png")
        bpy.ops.render.render(write_still=True)
print("LOADER_ANIM_RENDERS_DONE")
