"""Renders Deep Storage's vault kit (the Vault* objects in Art/Blender/Props.blend) for its model sheet: per piece a
3/4 view from above the camera side (to show the dust on the ledges) and a front orthographic view (the game
camera's view), each over a dark wall with a 0.36 m ball for Rivet's scale, plus one wall-section beauty shot of the
variants together under a cold strip light and a red emergency lamp. Compose with Tools/Docs/compose_vault_kit.py.
Usage: blender --background --factory-startup --python render_vault_kit.py -- <out_dir>"""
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
w.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.013, 0.016, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0

kit = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("Vault")]
for o in bpy.data.objects:
    if o.type == "MESH" and o not in kit:
        o.hide_render = True


def plain(name, rgb, metal=0.0, rough=0.5):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1); b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m


bpy.ops.mesh.primitive_uv_sphere_add(radius=0.18, segments=32, ring_count=16)
ball = bpy.context.active_object; ball.data.materials.append(plain("sheet_ball", (0.62, 0.64, 0.66), 1.0, 0.35))
bpy.ops.object.shade_smooth()
bpy.ops.mesh.primitive_plane_add(size=40)                 # the graphite wall behind (the game's base wall, 2 cm back)
wall = bpy.context.active_object; wall.rotation_euler = (math.radians(90), 0, 0)
wall.data.materials.append(plain("sheet_wall", (0.09, 0.095, 0.11), 0.5, 0.65))
bpy.ops.mesh.primitive_plane_add(size=40)
floor = bpy.context.active_object; floor.data.materials.append(plain("sheet_floor", (0.05, 0.05, 0.055), 0.0, 0.9))

cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam


def light(name, kind, loc, energy, rgb, size=0.3, aim=None, spot=None):
    l = bpy.data.lights.new(name, kind); l.energy = energy; l.color = rgb
    if kind == "SUN":
        l.angle = math.radians(6)
    else:
        l.shadow_soft_size = size
    if spot:
        l.spot_size = math.radians(spot); l.spot_blend = 0.6
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    if aim is not None:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


studio = [light("key", "SUN", (0, 0, 0), 2.6, (0.86, 0.92, 1.0), aim=(0.55, 0.9, -0.75)),
          light("fill", "SUN", (0, 0, 0), 0.35, (0.7, 0.75, 0.85), aim=(-0.8, 0.5, -0.2)),
          light("top", "SUN", (0, 0, 0), 1.4, (1.0, 0.97, 0.92), aim=(0.1, 0.25, -1.0))]


def bounds(objs):
    vs = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    return (Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))),
            Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs))))


def shoot(path, res):
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


def frame(objs, path34, pathf, ground):
    lo, hi = bounds(objs)
    floor.location = (0, 0, ground - 0.001)
    wall.location = (0, hi.y + 0.02, 0)
    ball.location = (lo.x - 0.3, lo.y - 0.2, ground + 0.18)
    c = (lo + hi) / 2
    c.x = (lo.x - 0.5 + hi.x) / 2
    rad = max((hi - lo).length / 2, 0.6) + 0.25
    a, e = math.radians(-28), math.radians(24)
    cam_data.type = "PERSP"; cam_data.lens = 50
    fov = 2 * math.atan(18 / 50)
    dist = rad / math.sin(fov / 2) * 0.95
    cam.location = c + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    shoot(path34, (700, 700))
    cam_data.type = "ORTHO"
    cam_data.ortho_scale = max(hi.x - lo.x + 1.0, hi.z - lo.z + 0.5)
    cam.location = Vector((c.x, lo.y - 30, (lo.z + hi.z) / 2))
    cam.rotation_euler = (math.radians(90), 0, 0)
    shoot(pathf, (700, 700))


for ob in kit:
    for o in kit:
        o.hide_render = o is not ob
        o.location = (0, 0, 0)
    if ob.name.startswith("VaultColumn"):
        ground = 0.0
        ob.location = (0, 0, 0)
    elif ob.name == "VaultPanel_Fallen":
        ground = 0.0
        ob.rotation_euler = (math.radians(-12), 0, 0)   # leaning back against the wall, as in the game
    else:
        ground = -1.3
    frame([ob], os.path.join(out, ob.name + "_34.png"), os.path.join(out, ob.name + "_front.png"), ground)
    print(f"RENDERED {ob.name}")

# ---- the wall section: a strip of cells as the game lays them (pointy-top, R 1.1 x 0.945), a column, a strip light,
# an emergency lamp on the column ----
for l in studio:
    l.data.energy *= 0.12
R = 1.1 * 0.945
HW = 1.1 * 1.732
layout = {(0, 0): "VaultPanel_A", (0, 1): "VaultPanel_B", (0, 2): "VaultPanel_Cracked", (0, 3): "VaultPanel_A",
          (0, 4): "VaultPanel_B", (1, 0): "VaultPanel_B", (1, 1): "VaultPanel_Open", (1, 2): "VaultPanel_A",
          (1, 3): "VaultSocket", (1, 4): "VaultPanel_A", (2, 0): "VaultPanel_A", (2, 1): "VaultPanel_Cracked2",
          (2, 2): "VaultPanel_B", (2, 3): "VaultPanel_A", (2, 4): "VaultPanel_B"}
copies = []
for (row, col), name in layout.items():
    src = bpy.data.objects[name]
    o = src.copy(); sc.collection.objects.link(o); copies.append(o)
    o.hide_render = False
    o.location = (col * HW + (row % 2) * HW / 2, 0, 4.2 - row * 1.1 * 1.5)
    o.scale = (R, 1, R)
for o in kit:
    o.hide_render = True
floor_z = 0.0
col = bpy.data.objects["VaultColumnLamp"].copy(); sc.collection.objects.link(col); copies.append(col)
col.hide_render = False; col.location = (HW * 2.0, -0.3, floor_z)
fallen = bpy.data.objects["VaultPanel_Fallen"].copy(); sc.collection.objects.link(fallen); copies.append(fallen)
fallen.hide_render = False; fallen.location = (HW * 3.2, -0.1, floor_z); fallen.scale = (R, 1, R)
fallen.rotation_euler = (math.radians(-12), 0, math.radians(4))
floor.location = (0, 0, floor_z - 0.001)
wall.location = (0, 0.02, 0)
ball.location = (HW * 1.1, -0.9, 0.18)
light("strip", "SPOT", (HW * 0.6, -1.4, 5.3), 900, (0.78, 0.88, 1.0), size=0.6, aim=(HW * 0.8, 0.2, 0.5), spot=100)
light("emergency", "POINT", (HW * 2.0, -0.85, 2.6), 90, (1.0, 0.2, 0.05), size=0.08)
light("bounce", "POINT", (HW * 3.5, -2.0, 2.0), 25, (0.6, 0.7, 0.9), size=1.0)
c = Vector((HW * 2.25, 0, 2.3))
cam_data.type = "PERSP"; cam_data.lens = 35
cam.location = c + Vector((0.5, -11.5, 0.8))
cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
shoot(os.path.join(out, "WallSection.png"), (1600, 900))
print("RENDERED WallSection")
