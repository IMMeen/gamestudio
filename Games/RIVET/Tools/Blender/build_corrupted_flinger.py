"""Corrupted Robot "Flinger" CONCEPT blockout (v0.1, not rigged, not exported to Assets, not in the game).
Matt's design brief is only "Flingers fling rubble at Rivet, a hit costs half a hexagon" (RivetSim.Health FLINGER_DAMAGE),
so this is a first proposal in the Corrupted Robot family: a heavy tracked artillery robot that scoops debris from a hopper
on its back and hurls it with a long hydraulic sling arm. Between the Scamper (0.50 u) and the Heavy Loader (1.45 u):
1.05 u to the top of the head, 1.45 u with the arm raised.

Run: blender --background --factory-startup --python Tools/Blender/build_corrupted_flinger.py -- <project_root> <out_dir> [samples]
Writes Art/Blender/CorruptedRobot_Flinger_Concept.blend and the sheet views (PNG, transparent) into <out_dir>;
compose with Tools/Docs/compose_flinger_concept.py.
Faces the camera along Blender -Y, up +Z, tracks on z = 0, centred on x."""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
ROOT, OUT = os.path.abspath(args[0]), os.path.abspath(args[1])
SAMPLES = int(args[2]) if len(args) > 2 else 64
os.makedirs(OUT, exist_ok=True)
random.seed(7)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene


def hexc(h):
    h = h.lstrip("#")
    r, g, b = (int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))
    f = lambda c: ((c + 0.055) / 1.055) ** 2.4 if c > 0.04045 else c / 12.92
    return (f(r), f(g), f(b), 1)


def mat(name, col, rough=0.7, metal=0.3, emit=None, rust=0.0, col2=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal
    if rust > 0:  # procedural rust bloom over the base colour
        tex = nt.nodes.new("ShaderNodeTexNoise"); tex.inputs["Scale"].default_value = 14; tex.inputs["Detail"].default_value = 9
        tex2 = nt.nodes.new("ShaderNodeTexNoise"); tex2.inputs["Scale"].default_value = 55; tex2.inputs["Detail"].default_value = 4
        mix = nt.nodes.new("ShaderNodeMath"); mix.operation = "MULTIPLY"
        nt.links.new(tex.outputs["Fac"], mix.inputs[0]); nt.links.new(tex2.outputs["Fac"], mix.inputs[1])
        ramp = nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position = 0.08; ramp.color_ramp.elements[1].position = 0.3
        ramp.color_ramp.elements[0].color = hexc(col); ramp.color_ramp.elements[1].color = hexc(col2 or "#8A3A17")
        nt.links.new(mix.outputs[0], ramp.inputs[0]); nt.links.new(ramp.outputs[0], b.inputs["Base Color"])
    else:
        b.inputs["Base Color"].default_value = hexc(col)
    if emit:
        b.inputs["Emission Color"].default_value = hexc(emit); b.inputs["Emission Strength"].default_value = 6.0
    return m


M = dict(
    plate=mat("Fl_Plate", "#5A4A40", 0.8, 0.35, rust=1, col2="#8A3A17"),           # weathered dark service plate, rust blooming
    rust=mat("Fl_Rust", "#7A2E1C", 0.85, 0.2, rust=1, col2="#B4582A"),             # oxide red (Scamper family)
    hazard=mat("Fl_Hazard", "#C9952F", 0.7, 0.2, rust=1, col2="#7A5A20"),          # loader yellow, grimed
    haz_k=mat("Fl_HazardBlack", "#1A1816", 0.8, 0.1),
    frame=mat("Fl_Frame", "#2C2F33", 0.6, 0.6),
    steel=mat("Fl_Steel", "#767B81", 0.45, 0.8, rust=1, col2="#5A4A40"),
    rubber=mat("Fl_Rubber", "#1B1B1D", 0.95, 0.0),
    piston=mat("Fl_Piston", "#B7BCC2", 0.25, 0.9),
    eye=mat("Fl_Eye", "#8E9E36", 0.3, 0.0, emit="#C9DA55"),
    rubble=mat("Fl_Rubble", "#6D6A66", 0.95, 0.0, rust=1, col2="#4A4743"),
    rebar=mat("Fl_Rebar", "#8A3A17", 0.7, 0.5),
    copper=mat("Fl_Copper", "#C76B38", 0.5, 0.8),
)


def link(o, m, parent=None):
    o.data.materials.clear(); o.data.materials.append(M[m] if isinstance(m, str) else m)
    if parent is not None:
        o.parent = parent
    return o


def box(name, loc, size, m, rot=(0, 0, 0), bevel=0.012, parent=None):
    bpy.ops.mesh.primitive_cube_add(location=loc)
    o = bpy.context.active_object; o.name = name; o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
    o.rotation_euler = [math.radians(a) for a in rot]
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel:
        bv = o.modifiers.new("b", "BEVEL"); bv.width = bevel; bv.segments = 2
    return link(o, m, parent)


def cyl(name, loc, r, d, m, rot=(0, 0, 0), verts=24, parent=None):
    bpy.ops.mesh.primitive_cylinder_add(location=loc, radius=r, depth=d, vertices=verts)
    o = bpy.context.active_object; o.name = name; o.rotation_euler = [math.radians(a) for a in rot]
    bpy.ops.object.shade_smooth()
    return link(o, m, parent)


def between(name, a, b, r, m, verts=16):
    """Cylinder from point a to point b."""
    a, b = Vector(a), Vector(b)
    d = b - a
    o = cyl(name, (a + b) / 2, r, d.length, m, verts=verts)
    o.rotation_euler = Vector((0, 0, 1)).rotation_difference(d).to_euler()
    return o


def strut(name, a, b, w, t, m):
    """Flat bar (w wide, t thick) from a to b, lying in the XZ plane's vertical orientation (thin along Y)."""
    a, b = Vector(a), Vector(b)
    d = b - a
    o = box(name, (a + b) / 2, (w, t, d.length), m, bevel=0.01)
    o.rotation_euler = Vector((0, 0, 1)).rotation_difference(d).to_euler()
    return o


def sphere(name, loc, r, m, scale=(1, 1, 1)):
    bpy.ops.mesh.primitive_uv_sphere_add(location=loc, radius=r, segments=24, ring_count=14)
    o = bpy.context.active_object; o.name = name; o.scale = scale
    bpy.ops.object.shade_smooth()
    return link(o, m)


# ---------------- tracks (two units, front faces -Y) ----------------
TX = 0.36                                   # track centre offset in x
for s, side in ((-1, "L"), (1, "R")):
    x = s * TX
    box(f"Track.{side}", (x, 0, 0.17), (0.24, 0.92, 0.30), "rubber", bevel=0.05)
    for i, y in enumerate((-0.36, 0, 0.36)):                         # road wheels with bolted hubs
        cyl(f"Wheel.{side}{i}", (x + s * 0.125, y, 0.15), 0.12, 0.03, "steel", rot=(0, 90, 0), verts=24)
        cyl(f"Hub.{side}{i}", (x + s * 0.145, y, 0.15), 0.05, 0.02, "frame", rot=(0, 90, 0), verts=8)
    cyl(f"Idler.{side}F", (x, -0.43, 0.17), 0.15, 0.24, "rubber", rot=(0, 90, 0), verts=28)   # front idler (rounded nose)
    cyl(f"Idler.{side}B", (x, 0.43, 0.17), 0.15, 0.24, "rubber", rot=(0, 90, 0), verts=28)
    box(f"Fender.{side}", (x, -0.05, 0.34), (0.28, 0.80, 0.035), "plate")
    for i in range(7):                                               # tread lugs (pitch 0.1257: the roll clip scrolls them whole pitches)
        box(f"Lug.{side}{i}", (x, -0.377 + i * 0.1257, 0.325), (0.26, 0.05, 0.02), "frame", bevel=0)

# ---------------- hull ----------------
box("Hull", (0, 0.02, 0.50), (0.74, 0.72, 0.30), "plate", bevel=0.03)
box("HullBelly", (0, 0.0, 0.34), (0.46, 0.80, 0.08), "frame")
box("Glacis", (0, -0.40, 0.50), (0.62, 0.10, 0.26), "rust", rot=(-18, 0, 0))          # sloped front plate
for i, x in enumerate((-0.2, 0.0, 0.2)):                                             # hazard chevron band on the glacis
    box(f"Chev{i}", (x, -0.455, 0.50), (0.14, 0.012, 0.16), "hazard" if i != 1 else "haz_k", rot=(-18, 0, 0), bevel=0)
box("Deck", (0, 0.02, 0.66), (0.68, 0.66, 0.04), "steel")
# torso (turntable ring + upper body)
cyl("Turntable", (0, 0.04, 0.70), 0.30, 0.05, "frame", verts=36)
box("Torso", (0, 0.04, 0.84), (0.50, 0.46, 0.30), "rust", bevel=0.03)
box("ChestPanel", (0, -0.20, 0.86), (0.30, 0.03, 0.18), "plate", rot=(0, 0, 0))
for i in range(3):                                                                   # torn panel: wires spilling
    between(f"Wire{i}", (-0.06 + i * 0.06, -0.225, 0.90), (-0.07 + i * 0.065, -0.235, 0.80 - i * 0.02), 0.008, "copper", verts=8)
box("TornFlap", (0.10, -0.23, 0.92), (0.14, 0.02, 0.10), "rust", rot=(0, 0, 0))
# head: boxy sensor housing, one big cracked eye (the family's single eye), stub antenna
box("Neck", (0.0, -0.02, 1.0), (0.18, 0.18, 0.06), "frame")
box("Head", (0.0, -0.04, 1.06), (0.34, 0.28, 0.20), "plate", bevel=0.025)
cyl("Eye", (0.0, -0.195, 1.065), 0.075, 0.03, "eye", rot=(90, 0, 0), verts=32)
cyl("EyeRim", (0.0, -0.185, 1.065), 0.09, 0.03, "frame", rot=(90, 0, 0), verts=32)
between("Antenna", (-0.12, 0.02, 1.16), (-0.18, 0.04, 1.34), 0.006, "frame", verts=6)
box("Visor", (0.0, -0.17, 1.15), (0.30, 0.10, 0.03), "rust", rot=(-14, 0, 0))

# ---------------- rubble hopper (back) ----------------
box("Hopper", (0.0, 0.34, 0.92), (0.46, 0.22, 0.40), "steel", rot=(14, 0, 0), bevel=0.02)
box("HopperLip", (0.0, 0.33, 1.14), (0.50, 0.26, 0.03), "hazard", rot=(14, 0, 0), bevel=0.005)
for i, (x, z, r) in enumerate(((-0.13, 1.17, 0.06), (0.02, 1.2, 0.075), (0.15, 1.16, 0.05), (-0.03, 1.15, 0.05))):
    sphere(f"HopperRubble{i}", (x, 0.35, z), r, "rubble", scale=(1, 0.9, 0.8))
box("FeedChute", (0.28, 0.12, 0.86), (0.06, 0.34, 0.06), "frame", rot=(0, 0, 0))

# ---------------- sling arm (right side of the robot = +x), raised, cocked back ----------------
SH = Vector((0.36, 0.0, 0.92))                                   # shoulder
cyl("ShoulderPivot", SH, 0.095, 0.16, "frame", rot=(0, 90, 0), verts=24)
cyl("ShoulderBolt", SH + Vector((0.09, 0, 0)), 0.04, 0.03, "steel", rot=(0, 90, 0), verts=12)
EL = SH + Vector((0.24, 0.30, 0.34))                              # elbow, back and up
strut("UpperArmA", SH + Vector((0.07, 0, 0)), EL + Vector((0.07, 0, 0)), 0.07, 0.12, "hazard")
strut("UpperArmB", SH + Vector((-0.05, 0, 0)), EL + Vector((-0.05, 0, 0)), 0.04, 0.10, "plate")
cyl("ElbowPivot", EL, 0.075, 0.18, "frame", rot=(0, 90, 0), verts=24)
HAND = EL + Vector((0.04, -0.64, 0.22))                           # the scoop swings forward over the nose
strut("ForeArm", EL + Vector((0.03, 0, 0)), HAND, 0.07, 0.11, "rust")
# big hydraulic piston along the upper arm, base on the torso, rod to the forearm
PB = Vector((0.26, 0.05, 0.72)); PT = EL + Vector((0.00, 0.0, -0.12))
between("PistonBarrel", PB + Vector((0.06, 0, 0)), PB.lerp(PT, 0.55) + Vector((0.06, 0, 0)), 0.035, "frame")
between("PistonRod", PB.lerp(PT, 0.5) + Vector((0.06, 0, 0)), PT + Vector((0.06, 0, 0)), 0.018, "piston")
# scoop: a rusted bucket with teeth, tipped forward, a chunk of rubble with rebar poking out
SC = HAND + Vector((0.0, -0.02, 0.0))
bk = box("Scoop", SC + Vector((0.0, -0.08, 0.0)), (0.26, 0.20, 0.07), "steel", rot=(28, 0, 0), bevel=0.015)
for sgn, nm in ((-1, "L"), (1, "R")):
    box(f"ScoopSide{nm}", SC + Vector((sgn * 0.12, -0.08, 0.06)), (0.025, 0.2, 0.14), "steel", rot=(28, 0, 0), bevel=0.008)
for i in range(4):
    box(f"Tooth{i}", SC + Vector((-0.09 + i * 0.06, -0.19, -0.04)), (0.03, 0.06, 0.03), "frame", rot=(28, 0, 0), bevel=0)
sphere("Chunk", SC + Vector((0.0, -0.07, 0.15)), 0.11, "rubble", scale=(1.1, 1.0, 0.85))
sphere("Chunk2", SC + Vector((0.07, -0.02, 0.2)), 0.06, "rubble")
for i, (dx, dz) in enumerate(((-0.05, 0.1), (0.03, 0.13), (0.1, 0.08))):                  # rebar spikes
    between(f"Rebar{i}", SC + Vector((dx, -0.06, 0.15)), SC + Vector((dx * 2.4, -0.12 - i * 0.03, 0.15 + dz * 2)), 0.008, "rebar", verts=6)

# ---------------- left arm: short clamp piston-arm braced to the ground, a bucket of loose scrap ----------------
SHL = Vector((-0.36, 0.0, 0.92))
cyl("ShoulderPivotL", SHL, 0.08, 0.14, "frame", rot=(0, 90, 0), verts=24)
HL = SHL + Vector((-0.10, -0.40, -0.42))
strut("ArmL", SHL + Vector((-0.04, 0, 0)), HL, 0.07, 0.09, "plate")
between("PistonL", SHL + Vector((0.03, 0, -0.1)), HL.lerp(SHL, 0.4) + Vector((0.03, 0, 0)), 0.026, "piston")
box("ClampL", HL + Vector((0, -0.03, -0.04)), (0.14, 0.14, 0.12), "frame")
for sgn in (-1, 1):
    box(f"ClampJaw{sgn}", HL + Vector((sgn * 0.07, -0.08, -0.1)), (0.03, 0.12, 0.14), "steel", rot=(0, 0, sgn * 10))

# warning lamp, a snapped cable, soot
cyl("Beacon", (-0.20, 0.08, 0.72), 0.04, 0.05, "hazard", verts=12)
between("Cable", (-0.2, 0.33, 0.82), (-0.34, 0.50, 0.42), 0.012, "copper", verts=8)
for i in range(5):
    box(f"Stencil{i}", (-0.30, -0.23, 0.76 + i * 0.0), (0.02, 0.01, 0.01), "haz_k", bevel=0)

# ---------------- save, light, render ----------------
os.makedirs(os.path.join(ROOT, "Art", "Blender"), exist_ok=True)
sc.render.engine = "CYCLES"; sc.cycles.samples = SAMPLES; sc.cycles.device = "CPU"
sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
S = 1.5
for name, loc, e in (("key", (-0.7, -0.9, 0.9), 55), ("fill", (0.9, -0.5, 0.2), 18), ("rim", (0.3, 0.9, 0.7), 45), ("top", (0, 0, 1.2), 12)):
    l = bpy.data.lights.new(name, "AREA"); l.energy = e * S * S * 0.5; l.size = 0.6 * S
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = Vector(loc) * S + Vector((0, 0, 0.5))
    o.rotation_euler = (Vector((0, 0, 0.5)) - o.location).to_track_quat("-Z", "Y").to_euler()
bpy.ops.mesh.primitive_plane_add(size=8, location=(0, 0, 0)); bpy.context.active_object.is_shadow_catcher = True

# Rivet for scale
rv = []
with bpy.data.libraries.load(os.path.join(ROOT, "Art", "Blender", "Rivet.blend")) as (src, dst):
    dst.objects = [n for n in src.objects if n.startswith("Rivet_")]
for o in dst.objects:
    sc.collection.objects.link(o); rv.append(o)
for o in rv:
    if o.parent is None:
        o.location = (-0.85, -0.2, 0.18)


def show_rivet(v):
    for o in rv:
        o.hide_render = not v


bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "CorruptedRobot_Flinger_Concept.blend"))
cd = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cd); sc.collection.objects.link(cam); sc.camera = cam


def shoot(name, az, el, target, res, ortho_scale=None, lens=55, dist=7.0, rivet=False):
    show_rivet(rivet)
    sc.render.resolution_x, sc.render.resolution_y = res
    a, e = math.radians(az), math.radians(el)
    t = Vector(target)
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    if ortho_scale:
        cd.type = "ORTHO"; cd.ortho_scale = ortho_scale
    else:
        cd.type = "PERSP"; cd.lens = lens
    sc.render.filepath = os.path.join(OUT, name + ".png")
    bpy.ops.render.render(write_still=True)


T = (0, 0.1, 0.75)
shoot("front", 0, 0, T, (800, 800), ortho_scale=2.4)
shoot("side", 90, 0, T, (800, 800), ortho_scale=2.4)
shoot("back34", 150, 18, T, (800, 800), lens=60, dist=4.2)
shoot("hero", -35, 14, (0.1, 0.1, 0.85), (1000, 1200), lens=62, dist=5.4)
shoot("scale", 0, 0, (-0.2, 0.1, 0.95), (1400, 800), ortho_scale=3.4, rivet=True)
# gameplay size: 100 px per unit, front orthographic, with and without Rivet
shoot("game", 0, 0, (-0.4, 0.1, 0.8), (200, 160), ortho_scale=2.0, rivet=True)
shoot("game2", 0, 0, (-0.4, 0.1, 0.8), (400, 320), ortho_scale=2.0, rivet=True)
print("done")
