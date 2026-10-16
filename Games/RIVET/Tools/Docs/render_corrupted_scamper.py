"""Renders the views for the Corrupted Robot Scamper render sheet from Art/Blender/CorruptedRobot_Scamper.blend, lit like
the Rivet model sheet (Tools/Docs/render_sheet.py), on transparent backgrounds with a shadow catcher floor.
Usage: blender --background --factory-startup --python render_corrupted_scamper.py -- <out_dir>
Compose with Tools/Docs/compose_corrupted_scamper.ps1."""
import bpy, math, sys, os
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
proj = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
bpy.ops.wm.open_mainfile(filepath=os.path.join(proj, "Art", "Blender", "CorruptedRobot_Scamper.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = int(sys.argv[sys.argv.index("--") + 2]) if len(sys.argv) > sys.argv.index("--") + 2 else 64; sc.cycles.device = "CPU"
sc.render.film_transparent = True
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
S = 1.15  # the Scamper is ~1.4x Rivet's size: lights pushed out to match
for name, loc, e in (("key", (-0.7, -0.9, 0.9), 38), ("fill", (0.9, -0.5, 0.2), 12), ("rim", (0.3, 0.9, 0.7), 30), ("top", (0, 0, 1.2), 10)):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e * S * S * 0.5; l.size = 0.6 * S
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = Vector(loc) * S + Vector((0, 0, 0.25))
    o.rotation_euler = (Vector((0, 0, 0.25)) - o.location).to_track_quat("-Z", "Y").to_euler()

# shadow catcher floor
bpy.ops.mesh.primitive_plane_add(size=6, location=(0, 0, 0))
floor = bpy.context.active_object
floor.is_shadow_catcher = True

# Rivet, for the scale shot (hidden until then)
rivet_objs = []
with bpy.data.libraries.load(os.path.join(proj, "Art", "Blender", "Rivet.blend")) as (src, dst):
    dst.objects = [n for n in src.objects if n.startswith("Rivet_")]
for o in dst.objects:
    sc.collection.objects.link(o)
    rivet_objs.append(o)
rivet_root = [o for o in rivet_objs if o.parent is None]
for o in rivet_root:
    o.location = (-0.36, 0.0, 0.18)


def show_rivet(v):
    for o in rivet_objs:
        o.hide_render = not v


cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam


def shoot(name, az, el, scale, target, res, ortho=True, lens=60, dist=6.0):
    sc.render.resolution_x, sc.render.resolution_y = res
    a, e = math.radians(az), math.radians(el)
    t = Vector(target)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.type = "ORTHO" if ortho else "PERSP"
    cam_data.ortho_scale = scale; cam_data.lens = lens
    sc.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)


show_rivet(False)
for name, az in (("front", 0), ("side", 90), ("back", 180)):
    shoot(name, az, 0, 0.62, (0, 0, 0.255), (760, 900))
shoot("q34", 35, 10, 0, (0, -0.03, 0.245), (1100, 1200), ortho=False, lens=50, dist=1.4)
shoot("face", 15, 6, 0, (0, -0.125, 0.43), (600, 600), ortho=False, lens=85, dist=0.75)
show_rivet(True)
shoot("scale", 0, 0, 0.95, (-0.13, 0, 0.27), (1300, 900))
print("SCAMPER_RENDERS_DONE")
