"""Renders every view the Rivet model sheet and turnaround need, from Art/Blender/Rivet.blend, with transparent
backgrounds. Usage: blender --background --factory-startup --python render_sheet.py -- <out_dir>"""
import bpy, math, sys, os
from mathutils import Vector

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Art", "Blender", "Rivet.blend"))
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.device = "CPU"
sc.render.film_transparent = True
sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
for name, loc, e in (("key", (-0.7, -0.9, 0.9), 38), ("fill", (0.9, -0.5, 0.2), 12), ("rim", (0.3, 0.9, 0.7), 30), ("top", (0, 0, 1.2), 10)):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e; l.size = 0.6
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()

# a touch rougher than the game material so the studio lights don't blow out the steel
for mn, r in (("Rivet_Shell", 0.5), ("Rivet_FacePlate", 0.5)):
    bpy.data.materials[mn].node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = r
core = bpy.data.objects["Rivet_Core"]
top = bpy.data.objects["Rivet_LidTop"]; bot = bpy.data.objects["Rivet_LidBottom"]
eye = bpy.data.materials["Rivet_Core"]; ant = bpy.data.materials["Rivet_Status"]


def set_glow(hexcol, strength):
    c = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    c = tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)
    for m, s in ((eye, strength), (ant, strength * 1.3)):
        b = m.node_tree.nodes["Principled BSDF"]
        b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Emission Color"].default_value = (*c, 1)
        b.inputs["Emission Strength"].default_value = s


def pose(top_open=0, bot_open=0, tilt=0, pitch=0, yaw=0):
    """Mirrors the game's UpdateFace: + opens a lid; pitch + looks up; yaw + looks to the viewer's right."""
    top.rotation_euler = (math.radians(-top_open), math.radians(tilt), 0)
    bot.rotation_euler = (math.radians(bot_open), 0, 0)
    core.rotation_euler = (math.radians(-pitch), 0, math.radians(yaw))


cam_data = bpy.data.cameras.new("cam")
cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam


def shoot(name, az, el, size, ortho=False, scale=0.62, lens=85, dist=1.6, target=(0, 0, 0.03), res=(900, 900)):
    sc.render.resolution_x, sc.render.resolution_y = res
    a, e = math.radians(az), math.radians(el)
    t = Vector(target)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam_data.type = "ORTHO" if ortho else "PERSP"
    cam_data.ortho_scale = scale; cam_data.lens = lens
    sc.render.filepath = os.path.join(out, name + ".png")
    bpy.ops.render.render(write_still=True)


BLUE, GREEN, RED = "2E9BFF", "3DFF7A", "FF3A2E"   # eye states: default, purpose, aggression
set_glow(BLUE, 1.0); pose()
# turnaround: orthographic, all at the same scale so the guide lines line up
for name, az in (("t_front", 0), ("t_q34f", 40), ("t_right", 90), ("t_q34b", 140), ("t_back", 180), ("t_left", -90)):
    shoot(name, az, 0, 0, ortho=True, scale=0.56, target=(0, 0, 0.04), res=(700, 820))
# hero: 3/4 front, looking up and to the right
pose(top_open=4, bot_open=2, pitch=9, yaw=14)
shoot("hero", 32, 12, 0, lens=70, dist=1.0, target=(0, 0, 0.05), res=(1100, 1100))
# expressions (front, slightly above), as the game plays them
EXPR = {
    "x_neutral": dict(),
    "x_curious": dict(top_open=6, bot_open=2, tilt=-6, pitch=8, yaw=10),
    "x_determined": dict(top_open=-6, bot_open=1, tilt=9),
    "x_alarmed": dict(top_open=9, bot_open=7, pitch=-8),
    "x_happy": dict(top_open=0, bot_open=-8),
    "x_low": dict(top_open=-6, bot_open=-3, pitch=-4),
}
for name, p in EXPR.items():
    pose(**p)
    set_glow(BLUE, 0.2 if name == "x_low" else (1.6 if name == "x_alarmed" else 1.0))
    shoot(name, 0, 8, 0, lens=85, dist=1.45, target=(0, 0, 0.04), res=(700, 760))
pose(); set_glow(BLUE, 1.0)
# eye colour states: lens close-ups
for name, col, s in (("c_blue", BLUE, 1.0), ("c_green", GREEN, 1.0), ("c_red", RED, 1.1)):
    set_glow(col, s)
    shoot(name, 0, 4, 0, lens=85, dist=0.62, target=(0, 0, 0.0), res=(600, 600))
set_glow(BLUE, 1.0)
# details
shoot("d_lens", -12, 6, 0, lens=85, dist=0.5, target=(0, -0.17, 0.0), res=(600, 600))
# the lens aperture (model sheet v3.2): six blades, closed while he's dormant, opening like a camera's
from mathutils import Matrix
L = Vector((0, -1, 0))


def aperture(shut):
    """shut 0 = open (the modelled pose), 1 = closed over the lens; mirrors RivetRig's close."""
    for k in range(6):
        ob = bpy.data.objects.get(f"Rivet_Aperture{k}")
        if not ob:
            continue
        mid = math.radians(60 * k + 30 + 34.0 * 0.6 + 30.0)          # the open blade's centre line (TWIST 34, spin 30)
        radial = Vector((math.cos(mid), 0, math.sin(mid)))
        ob.matrix_world = Matrix.Rotation(math.radians(-30.0 * shut), 4, L) @ Matrix.Rotation(math.radians(-19.0 * shut), 4, L.cross(radial))


for name, shut in (("d_aperture", 0.55), ("d_aperture_shut", 1.0)):
    aperture(shut); set_glow(BLUE, 1.0)
    shoot(name, -8, 4, 0, lens=85, dist=0.42, target=(0, -0.17, 0.0), res=(600, 600))
aperture(0)
shoot("d_magnet", 180, 4, 0, lens=85, dist=0.55, target=(0, 0.17, 0.0), res=(600, 600))
shoot("d_port", 70, -12, 0, lens=85, dist=0.5, target=(0.165, 0, -0.06), res=(600, 600))
shoot("d_antenna", 25, 20, 0, lens=85, dist=0.6, target=(-0.01, 0, 0.23), res=(600, 600))
print("SHEET_RENDERS_DONE")
