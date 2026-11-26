"""Renders Rivet in the poses the power tutorial pop-ups use (build v0.9.3), from Art/Blender/Rivet.blend, with
transparent backgrounds. Tools/Docs/compose_tutorial.py draws the motion, chain, fields and arcs around them.
Usage: blender --background --factory-startup --python render_tutorial_poses.py -- <out_dir>"""
import bpy, math, sys, os
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Blender", "Rivet.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 40; sc.cycles.device = "CPU"
sc.render.film_transparent = True
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
# the game's lighting reads cool from the top left with a warm rim, so the stills sit on the dark panel the same way
for name, loc, e, col in (("key", (-0.7, -0.9, 0.9), 34, (1, 1, 1)), ("fill", (0.9, -0.5, 0.2), 10, (0.8, 0.9, 1)),
                          ("rim", (0.5, 0.8, 0.5), 34, (1, 0.8, 0.55)), ("top", (0, 0, 1.2), 10, (1, 1, 1))):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e; l.size = 0.6; l.color = col
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()

for mn, r in (("Rivet_Shell", 0.5), ("Rivet_FacePlate", 0.5)):
    bpy.data.materials[mn].node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = r
core = bpy.data.objects["Rivet_Core"]
top = bpy.data.objects["Rivet_LidTop"]; bot = bpy.data.objects["Rivet_LidBottom"]
eye = bpy.data.materials["Rivet_Core"]; ant = bpy.data.materials["Rivet_Status"]

# one parent for the body and the face core, so a whole-body squash, stretch or roll is a single transform
rig = bpy.data.objects.new("rig", None); sc.collection.objects.link(rig)
for n in ("Rivet_Body", "Rivet_Core"):
    bpy.data.objects[n].parent = rig


def set_glow(hexcol, strength):
    c = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    c = tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)
    for m, s in ((eye, strength), (ant, strength * 1.3)):
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Emission Color"].default_value = (*c, 1)
        b.inputs["Emission Strength"].default_value = s


def pose(top_open=0, bot_open=0, tilt=0, pitch=0, yaw=0, sx=1.0, sz=1.0, roll=0):
    """Face as in render_sheet.py; sx/sz squash or stretch the whole droid (volume kept by the caller), roll leans it."""
    top.rotation_euler = (math.radians(-top_open), math.radians(tilt), 0)
    bot.rotation_euler = (math.radians(bot_open), 0, 0)
    core.rotation_euler = (math.radians(-pitch), 0, math.radians(yaw))
    rig.scale = (sx, sx, sz)
    rig.rotation_euler = (0, math.radians(roll), 0)


cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam


def shoot(name, az=8, el=6):
    """Every pose at the same framing and scale (orthographic), so the compositor can place them by pixel."""
    sc.render.resolution_x = sc.render.resolution_y = 480
    a, e = math.radians(az), math.radians(el)
    t = Vector((0, 0, 0.03))
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * 1.6
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.type = "ORTHO"; cam_data.ortho_scale = 0.72
    sc.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)


BLUE = "2E9BFF"
POSES = {
    # first level: at rest between the arrows, curious, glancing right
    "p_idle": (dict(top_open=4, bot_open=2, pitch=4, yaw=12), 1.0),
    # jump: stretched up, looking up where he's going
    "p_jump": (dict(top_open=6, bot_open=2, pitch=14, yaw=6, sx=0.97, sz=1.06), 1.1),
    # double jump: the second kick, stretched further, eyes wide
    "p_double": (dict(top_open=9, bot_open=4, pitch=18, yaw=4, sx=0.96, sz=1.08), 1.4),
    # take-off crouch (the ghost at the start of the jump arcs)
    "p_crouch": (dict(top_open=-2, bot_open=0, pitch=6, sx=1.06, sz=0.9), 1.0),
    # magnetism: determined, swinging, leaning into the swing
    "p_magnet": (dict(top_open=-6, bot_open=1, tilt=9, pitch=6, yaw=10, roll=-14), 1.2),
    # slam: driving down, eye narrowed and looking down
    "p_slam": (dict(top_open=-7, bot_open=1, tilt=9, pitch=-14, sx=0.96, sz=1.08), 1.3),
    # slam impact: squashed flat on the floor
    "p_slamhit": (dict(top_open=-4, bot_open=-2, pitch=-4, sx=1.1, sz=0.84), 1.5),
    # glide: calm, eyes half-lidded, looking ahead
    "p_glide": (dict(top_open=-2, bot_open=-4, pitch=-2, yaw=16, roll=-6), 1.0),
    # static burst: alarmed-bright, braced
    "p_burst": (dict(top_open=9, bot_open=7, pitch=0, sx=1.04, sz=0.94), 1.8),
}
for name, (p, glow) in POSES.items():
    pose(**p); set_glow(BLUE, glow)
    shoot(name)
print("TUTORIAL_POSES_DONE")
