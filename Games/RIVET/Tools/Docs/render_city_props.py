"""Renders the Act Two city prop kit (Art/Blender/CityProps.blend) for its contact sheet: per prop a 3/4 view and a
front orthographic view (the game camera's view), with a 0.36 m ball for Rivet's scale and, on the vehicles, the
collision profile the game authors (orange line). Compose with Tools/Docs/compose_city_props.ps1.
Usage: blender --background --factory-startup --python render_city_props.py -- <out_dir>"""
import math
import os
import sys

import bpy
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Blender", "CityProps.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 40; sc.cycles.device = "CPU"
sc.render.film_transparent = False
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.035, 0.038, 0.042, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

PROFILES = {
    "Wreck_Car": [(0, 0), (0, 0.80), (0.80, 0.82), (1.20, 1.35), (2.50, 1.35), (3.10, 0.88), (4.20, 0.82), (4.20, 0)],
    "Wreck_Van": [(0, 0), (0, 2.50), (4.50, 2.50), (4.50, 1.90), (5.60, 1.90), (6.00, 1.20), (6.40, 1.10), (6.40, 0)],
    "Wreck_Bus": [(0, 0), (0, 2.70), (10.0, 2.70), (10.0, 0)],
}
props = [o for o in bpy.data.objects if o.type == "MESH"]


def emissive(name, rgb, s):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Emission Color"].default_value = (*rgb, 1); b.inputs["Emission Strength"].default_value = s
    return m


def plain(name, rgb, metal=0.0, rough=0.5):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m


ORANGE = emissive("sheet_profile", (1.0, 0.45, 0.05), 3.0)
BALL = plain("sheet_ball", (0.62, 0.64, 0.66), 1.0, 0.35)
FLOOR = plain("sheet_floor", (0.05, 0.05, 0.055), 0.0, 0.9)

bpy.ops.mesh.primitive_uv_sphere_add(radius=0.18, segments=32, ring_count=16)
ball = bpy.context.active_object; ball.data.materials.append(BALL)
bpy.ops.object.shade_smooth()
bpy.ops.mesh.primitive_plane_add(size=200)
floor = bpy.context.active_object; floor.data.materials.append(FLOOR)

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
lights = []
for name, d, e in (("key", (-0.6, -1.0, 0.9), 3.2), ("fill", (1.0, -0.6, 0.3), 0.9), ("rim", (0.4, 1.0, 0.8), 2.5)):
    l = bpy.data.lights.new(name, "SUN"); l.energy = e; l.angle = math.radians(8)
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o)
    o.rotation_euler = (-Vector(d)).to_track_quat("-Z", "Y").to_euler()


def bounds(ob):
    vs = [ob.matrix_world @ v.co for v in ob.data.vertices]
    return (Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))),
            Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs))))


def profile_curve(name, pts, y):
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = 0.02
    sp = cu.splines.new("POLY"); sp.points.add(len(pts))
    for i, (x, z) in enumerate(pts + [pts[0]]):
        sp.points[i].co = (x, y, z, 1)
    ob = bpy.data.objects.new(name, cu); sc.collection.objects.link(ob); cu.materials.append(ORANGE)
    return ob


def shoot(path, res):
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


for ob in props:
    for o in props:
        o.hide_render = o is not ob
    lo, hi = bounds(ob)
    size = hi - lo
    ground = lo.z
    floor.location = (0, 0, ground - 0.001)
    ball.location = (lo.x - 0.35, lo.y + 0.18, ground + 0.18)
    c = (lo + hi) / 2
    c.x = (lo.x - 0.55 + hi.x) / 2
    extra = None
    if ob.name in PROFILES:
        extra = profile_curve(ob.name + "_profile", PROFILES[ob.name], lo.y - 0.05)

    # 3/4 view from the camera side, toward the +X (front) end
    rad = max((hi - lo).length / 2, 0.5) + 0.3
    a, e = math.radians(32), math.radians(16)
    cam_data.type = "PERSP"; cam_data.lens = 50
    fov = 2 * math.atan(18 / 50 * 560 / 800)       # the vertical field of view is the tighter one
    dist = rad / math.sin(fov / 2) * 0.9
    cam.location = c + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    shoot(os.path.join(out, ob.name + "_34.png"), (800, 560))

    # front orthographic: what the game camera sees, with the authored profile
    cam_data.type = "ORTHO"
    wdt, hgt = size.x + 0.9, size.z + 0.5
    cam_data.ortho_scale = max(wdt, hgt * 800 / 400)
    cam.location = Vector((c.x, lo.y - 30, (lo.z + hi.z) / 2))
    cam.rotation_euler = (math.radians(90), 0, 0)
    shoot(os.path.join(out, ob.name + "_front.png"), (800, 400))
    if extra:
        bpy.data.objects.remove(extra)
    print(f"RENDERED {ob.name}")
