"""Renders the warehouse kit (the Wh* objects in Art/Blender/Props.blend): a beauty shot of the whole kit under a pale
skylight beam and a warm lamp, and a close-up of the floor pieces, with a 0.36 m ball for Rivet's scale.
Usage: blender --background --factory-startup --python render_warehouse_kit.py -- <out_dir>"""
import math
import os
import sys

import bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Blender", "Props.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 64; sc.cycles.device = "CPU"
sc.view_settings.view_transform = "AgX"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.024, 0.03, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
kit = {o.name: o for o in bpy.data.objects if o.type == "MESH" and (o.name.startswith("Wh") or o.name.startswith("Crate"))}
for o in bpy.data.objects:
    if o.type == "MESH" and not (o.name.startswith("Wh") or o.name.startswith("Crate")):
        o.hide_render = True


def plain(name, rgb, metal=0.0, rough=0.5):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m


bpy.ops.mesh.primitive_uv_sphere_add(radius=0.18, segments=32, ring_count=16)
ball = bpy.context.active_object; ball.data.materials.append(plain("ball", (0.62, 0.64, 0.66), 1.0, 0.35))
bpy.ops.object.shade_smooth()
bpy.ops.mesh.primitive_plane_add(size=60)
wall = bpy.context.active_object; wall.rotation_euler = (math.radians(90), 0, 0); wall.location = (0, 0.7, 0)
wall.data.materials.append(plain("wall", (0.12, 0.125, 0.13), 0.0, 0.85))
bpy.ops.mesh.primitive_plane_add(size=60)
floor = bpy.context.active_object; floor.data.materials.append(plain("floor", (0.09, 0.09, 0.095), 0.0, 0.8))
cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data)
sc.collection.objects.link(cam); sc.camera = cam


def light(name, kind, loc, energy, rgb, size=0.3, aim=None, spot=None):
    l = bpy.data.lights.new(name, kind); l.energy = energy; l.color = rgb
    if kind != "SUN":
        l.shadow_soft_size = size
    if spot:
        l.spot_size = math.radians(spot); l.spot_blend = 0.6
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    if aim is not None:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


place = {"WhColumn": (-4.2, -0.1, 0), "WhLockers": (-2.1, 0.3, 0), "WhPalletStack": (0.1, -0.1, 0), "WhPallet": (1.7, -0.1, 0),
         "WhDrum": (2.7, -0.1, 0), "WhDrumBlue": (3.45, -0.1, 0), "WhConveyor": (5.4, -0.1, 0), "WhPipeRun": (-1.0, 0.45, 3.6),
         "WhChainPair": (3.4, 0.35, 5.0)}
for n, (x, y, z) in place.items():
    kit[n].location = (x, y, z)
ball.location = (-0.6, -1.1, 0.18)
light("skylight", "SPOT", (-0.5, -3.0, 9.0), 4200, (0.75, 0.9, 1.0), size=0.8, aim=(0.8, 0.0, 0.0), spot=55)
light("lamp", "POINT", (3.0, -1.2, 3.2), 450, (1.0, 0.62, 0.3), size=0.15)
light("fill", "POINT", (-5.0, -4.0, 2.0), 120, (0.5, 0.6, 0.75), size=1.0)


def shoot(path, res):
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


c = Vector((0.7, 0, 2.7))
cam_data.type = "PERSP"; cam_data.lens = 35
cam.location = c + Vector((0.0, -15.0, 0.4))
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
shoot(os.path.join(out, "WarehouseKit_beauty.png"), (1920, 1000))
c = Vector((2.9, 0, 0.6))
cam.location = c + Vector((1.5, -5.0, 1.2))
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
shoot(os.path.join(out, "WarehouseKit_floor.png"), (1920, 900))
for n, x in (("Crate", 20.0), ("CrateBroken1", 21.4), ("CrateBroken2", 22.8)):
    kit[n].location = (x, -0.1, 0.5)
ball.location = (19.0, -1.1, 0.18)
for l in [o for o in bpy.data.objects if o.type == "LIGHT"]:
    l.location = (l.location.x + 20.0, l.location.y, l.location.z)
c = Vector((21.4, 0, 0.5))
cam.location = c + Vector((0.0, -6.0, 0.9))
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
shoot(os.path.join(out, "WarehouseKit_crates.png"), (1920, 800))
print("RENDERED warehouse kit")
