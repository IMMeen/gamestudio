"""Renders The Watcher v0.4 (Art/Blender/WatcherCeramic.blend) through the game camera's framing in the Level 5 fight,
for a side-by-side with the in-game v0.3 capture. Camera numbers from Tools/Docs/cam_info.cs (camera at eye + (-1.83,
-2.36, -10.98) in Unity, vertical FOV 30, 16:9); the arena floor is 4 u under the eye.
Usage: blender --background --factory-startup --python render_watcher_gameplay.py -- <out.png>"""
import math
import os
import sys

import bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.open_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Blender", "WatcherCeramic.blend"))
sc = bpy.context.scene
for o in sc.objects:
    if o.name.startswith("WC_Dmg"):
        o.hide_render = True
for o in sc.objects:   # iris open (watching), as in the capture
    if o.name.startswith("WC_IrisBlade_"):
        o.rotation_euler = (0, math.radians(-70), 0)
sc.render.engine = "CYCLES"; sc.cycles.samples = 64; sc.cycles.device = "CPU"
sc.view_settings.view_transform = "AgX"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.004, 0.004, 0.006, 1)


def m(name, rgb, metal, rough):
    mt = bpy.data.materials.new(name); mt.use_nodes = True
    b = mt.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    return mt


bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, -4.0)); bpy.context.active_object.data.materials.append(m("floor", (0.03, 0.03, 0.035), 0, 0.9))
bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 1.6, 0), rotation=(math.radians(90), 0, 0)); bpy.context.active_object.data.materials.append(m("wall", (0.05, 0.055, 0.065), 0.4, 0.6))
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.18, location=(-1.0, -0.9, -4.0 + 0.18)); bpy.context.active_object.data.materials.append(m("rivet", (0.6, 0.62, 0.64), 1, 0.3))


def light(name, kind, loc, energy, rgb, aim=None, size=0.5):
    l = bpy.data.lights.new(name, kind); l.energy = energy; l.color = rgb
    if kind != "SUN":
        l.shadow_soft_size = size
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    if aim:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()


light("eye", "POINT", (0, -1.4, 0), 160, (1.0, 0.16, 0.62))
light("top", "SUN", (0, 0, 10), 0.35, (0.75, 0.85, 1.0), aim=(0.2, 0.3, 0))
light("strip", "SPOT", (-4, -1.5, 3.5), 300, (0.78, 0.88, 1.0), aim=(-1, 0, -4))
cd = bpy.data.cameras.new("cam"); cd.sensor_fit = "VERTICAL"; cd.angle = math.radians(30); cd.clip_end = 500
cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam
cam.location = (-1.83, -10.98, -2.36)
cam.rotation_euler = (math.radians(90), 0, 0)
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
print("RENDERED", out)
