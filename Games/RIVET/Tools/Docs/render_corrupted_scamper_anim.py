"""Renders keyframes of each Corrupted Robot Scamper clip from Art/Blender/CorruptedRobot_Scamper_Anim.blend for the
animation contact sheet (compose with Tools/Docs/compose_corrupted_scamper_anim.ps1).
Usage: blender --background --factory-startup --python render_corrupted_scamper_anim.py -- <out_dir>"""
import bpy, math, sys, os
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
only = set(args[1:])                     # optional: clip names to render (default all)
os.makedirs(out, exist_ok=True)
proj = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
bpy.ops.wm.open_mainfile(filepath=os.path.join(proj, "Art", "Blender", "CorruptedRobot_Scamper_Anim.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.device = "CPU"; sc.cycles.use_denoising = True
sc.render.film_transparent = True
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
S = 1.15
for name, loc, e in (("key", (-0.7, -0.9, 0.9), 38), ("fill", (0.9, -0.5, 0.2), 12), ("rim", (0.3, 0.9, 0.7), 30), ("top", (0, 0, 1.2), 10)):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e * S * S * 0.5; l.size = 0.6 * S
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = Vector(loc) * S + Vector((0, 0, 0.25))
    o.rotation_euler = (Vector((0, 0, 0.25)) - o.location).to_track_quat("-Z", "Y").to_euler()
bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
bpy.context.active_object.is_shadow_catcher = True
rig = bpy.data.objects["CorruptedRobot_Scamper_Rig"]
# Rivet under the Cling frames, where the game puts him: centre 0.17 u in front of and 0.06 u above the Scamper's pivot
with bpy.data.libraries.load(os.path.join(proj, "Art", "Blender", "Rivet.blend")) as (src, dst):
    dst.objects = [n for n in src.objects if n.startswith("Rivet_")]
rivet_objs = []
for o in dst.objects:
    sc.collection.objects.link(o)
    rivet_objs.append(o)
for o in rivet_objs:
    if o.parent is None:
        o.location = (0.0, -0.17, 0.18)    # on the floor; the Scamper is lifted 0.12 u onto him


def show_rivet(v):
    for o in rivet_objs:
        o.hide_render = not v

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
cam_data.type = "ORTHO"; cam_data.ortho_scale = 0.75
sc.render.resolution_x, sc.render.resolution_y = 380, 440


def aim(t, scale):
    t = Vector(t)
    a, e = math.radians(58), math.radians(8)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * 6
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.ortho_scale = scale


# clips that reach up or fall over are framed wider (all frames of one clip share one camera)
CAMS = {"Scamper_Leap": ((0, -0.06, 0.30), 0.86), "Scamper_Tumble": ((0, 0.12, 0.2), 0.86),
        "Scamper_Flung": ((0, 0.0, 0.28), 0.9), "Scamper_Cling": ((0, -0.1, 0.27), 0.8)}
FRAMES = {
    "Scamper_Run": [0, 2, 4, 6, 8, 10, 12, 14],
    "Scamper_Idle": [0, 8, 16, 20, 30, 34, 40, 50],
    "Scamper_Leap": [0, 3, 5, 7, 9, 12],
    "Scamper_Cling": [0, 3, 6, 9, 12, 15],
    "Scamper_Tumble": [0, 3, 6, 10, 12, 14, 18],
    "Scamper_Flung": [0, 2, 4, 6, 8, 10],
}
for act_name, frames in FRAMES.items():
    if only and act_name not in only:
        continue
    aim(*CAMS.get(act_name, ((0, -0.04, 0.25), 0.75)))
    show_rivet(act_name == "Scamper_Cling")
    rig.location = (0, 0, 0.12 if act_name == "Scamper_Cling" else 0)
    rig.animation_data.action = bpy.data.actions[act_name]
    for f in frames:
        sc.frame_set(f)
        sc.render.filepath = os.path.join(out, f"{act_name}_{f:03d}.png")
        bpy.ops.render.render(write_still=True)
print("SCAMPER_ANIM_RENDERS_DONE")
