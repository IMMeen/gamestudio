"""The Watcher's rail, trolley and cables (v0.13.5, for Matt's approval): the same parts the game builds in Assets/Scripts/Game/WatcherRail.cs,
modelled here in the Watcher's style (dark graphite plate, a worn magenta stripe, bolt heads) so the look can be reviewed as a render.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_watcher_rail.py -- <project_root>

Writes Art/Blender/WatcherRail.blend and Docs/WatcherRail_Render_v0.1.png.
"""
import math
import os
import sys

import bpy
from mathutils import Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
os.makedirs(os.path.join(root, "Art", "Blender"), exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def mat(name, rgb, metallic=0.0, rough=0.5, emit=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    return m


STEEL = mat("Rail_Graphite", (0.30, 0.32, 0.36), 0.7, 0.45)
DARK = mat("Rail_Dark", (0.05, 0.05, 0.06), 0.6, 0.5)
STRIPE = mat("Rail_Stripe", (0.55, 0.05, 0.4), 0.2, 0.3, (1.0, 0.1, 0.8), 6.0)


def box(name, loc, size, m):
    bpy.ops.mesh.primitive_cube_add(location=loc)
    o = bpy.context.object
    o.name = name
    o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    o.data.materials.append(m)
    return o


def cyl(name, a, b, r, m, verts=12):
    a, b = Vector(a), Vector(b)
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=r, depth=(b - a).length, location=(a + b) / 2)
    o = bpy.context.object
    o.name = name
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = (b - a).to_track_quat("Z", "Y")
    o.data.materials.append(m)
    bpy.ops.object.shade_smooth()
    return o


L = 6.0
# the I-beam (rail space: along X, up is Z in Blender)
box("Web", (0, 0, 0), (L, 0.09, 0.1), STEEL)
box("Flange_Top", (0, 0, 0.07), (L, 0.24, 0.03), STEEL)
box("Flange_Bottom", (0, 0, -0.07), (L, 0.24, 0.03), STEEL)
box("Stripe", (0, -0.048, 0), (L, 0.004, 0.035), STRIPE)
x = -L / 2 + 0.3
while x < L / 2:
    for y in (-0.09, 0.09):
        box("Bolt", (x, y, 0.09), (0.035, 0.035, 0.02), STEEL)
    x += 0.5
x = -L / 2
while x <= L / 2 + 0.01:
    box("Hanger", (x, 0, 0.32), (0.06, 0.06, 0.3), STEEL)
    x += 2.0
# the trolley (hanging below the rail) at x = 0.4
tx = 0.4
box("Trolley_Body", (tx, 0, -0.2), (0.5, 0.3, 0.24), STEEL)
box("Trolley_Stripe", (tx, -0.153, -0.2), (0.4, 0.004, 0.04), STRIPE)
for wx in (-0.17, 0.17):
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=0.08, depth=0.1, location=(tx + wx, 0, 0.01), rotation=(math.pi / 2, 0, 0))
    bpy.context.object.data.materials.append(STEEL)
box("Hook_Plate", (tx, 0, -0.36), (0.62, 0.2, 0.05), STEEL)
# two cables, sagging a little, down to a stand-in for the Watcher's shoulders
for side in (-1, 1):
    pts = []
    a = Vector((tx + side * 0.2, 0, -0.38))
    b = Vector((tx + side * 0.9, 0, -1.9))
    for k in range(13):
        u = k / 12
        p = a.lerp(b, u)
        p.x += side * 0.12 * math.sin(u * math.pi)
        pts.append(p)
    for k in range(12):
        cyl("Cable", pts[k], pts[k + 1], 0.03, DARK)
cyl("Shoulder_Stand_in", (tx - 0.9, 0, -1.95), (tx + 0.9, 0, -1.95), 0.1, STEEL)

# world, light, camera
bpy.ops.object.light_add(type="AREA", location=(-1.5, -3, 2.5))
key = bpy.context.object
key.data.energy = 600
key.data.size = 3
key.rotation_euler = (math.radians(60), 0, math.radians(-25))
bpy.ops.object.light_add(type="POINT", location=(1.2, -1.2, -0.8))
bpy.context.object.data.energy = 60
bpy.context.object.data.color = (1.0, 0.2, 0.8)
scene.world = bpy.data.worlds.new("W")
scene.world.use_nodes = True
scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.01, 0.012, 0.02, 1)
bpy.ops.object.camera_add(location=(1.2, -4.2, -0.4))
cam = bpy.context.object
cam.rotation_euler = (math.radians(92), 0, math.radians(8))
cam.data.lens = 50
scene.camera = cam
scene.render.engine = "CYCLES"
scene.cycles.samples = 48
scene.cycles.device = "CPU"
scene.render.resolution_x, scene.render.resolution_y = 1600, 900
scene.render.filepath = os.path.join(root, "Docs", "WatcherRail_Render_v0.1.png")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(root, "Art", "Blender", "WatcherRail.blend"))
bpy.ops.render.render(write_still=True)
print("WATCHER_RAIL wrote", scene.render.filepath)
