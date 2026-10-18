"""Renders the views for the Corrupted Robot Scamper render sheet from Art/Blender/CorruptedRobot_Scamper.blend, lit like
the Rivet model sheet (Tools/Docs/render_sheet.py), on transparent backgrounds with a shadow catcher floor.
Usage: blender --background --factory-startup --python render_corrupted_scamper.py -- <out_dir> [samples] [--blend <file>]
Compose with Tools/Docs/compose_corrupted_scamper.ps1.
Concept v0.3 (head cables): --blend Art/Blender/CorruptedRobot_Scamper_Concept.blend (from build_corrupted_scamper.py
--cables --concept). When the file has the cable tip empties the views are framed wider for the cables, render-only
green sparks and glow are added at each tip, and an extra "tip" close-up is shot; compose with
Tools/Docs/compose_scamper_concept_v0.3.ps1 (built with --armoured) or compose_scamper_concept_v0.4.ps1 (braided cords)."""
import bpy, math, random, sys, os
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = args[0]
os.makedirs(out, exist_ok=True)
proj = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..")
blend = os.path.join(proj, "Art", "Blender", "CorruptedRobot_Scamper.blend")
if "--blend" in args:
    blend = args[args.index("--blend") + 1]
    blend = blend if os.path.isabs(blend) else os.path.join(proj, blend)
bpy.ops.wm.open_mainfile(filepath=blend)
sc = bpy.context.scene
sc.render.engine = "CYCLES"; sc.cycles.samples = int(args[1]) if len(args) > 1 and args[1].isdigit() else 64; sc.cycles.device = "CPU"
# cable tips: the concept empties (v0.3 / v0.4), or the game model's CableTip.L/R bones (head on the emitter, +Y out)
TIPS = []
for o in sc.objects:
    if o.name.startswith("CorruptedRobot_Scamper_CableTip."):
        TIPS.append(dict(side=o.name[-1], p=o.matrix_world.translation.copy(),
                         d=(o.matrix_world.to_3x3() @ Vector((0, 0, 1))).normalized(),
                         style=o.parent.get("cable_style", "") if o.parent else ""))
_rig = sc.objects.get("CorruptedRobot_Scamper_Rig")
if _rig is not None:
    for s in "LR":
        b = _rig.data.bones.get(f"CableTip.{s}")
        if b is not None:
            TIPS.append(dict(side=s, p=_rig.matrix_world @ b.head_local,
                             d=(_rig.matrix_world.to_3x3() @ (b.tail_local - b.head_local)).normalized(), style="game"))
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




def emit_mat(name, hexcol, strength):
    c = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    c = tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Emission Color"].default_value = (*c, 1)
    b.inputs["Emission Strength"].default_value = strength
    return m


def halo_mat(name, hexcol, strength):
    """A soft glow shell: emission fading to transparent toward the silhouette (reads as bloom in a still)."""
    c = [int(hexcol[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    c = tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)
    m = bpy.data.materials.new(name); m.use_nodes = True
    N, L = m.node_tree.nodes, m.node_tree.links
    N.remove(N["Principled BSDF"])
    lw = N.new("ShaderNodeLayerWeight"); lw.inputs["Blend"].default_value = 0.5
    inv = N.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
    L.new(lw.outputs["Facing"], inv.inputs[1])
    pw = N.new("ShaderNodeMath"); pw.operation = "POWER"; pw.inputs[1].default_value = 3.0
    L.new(inv.outputs[0], pw.inputs[0])
    k = N.new("ShaderNodeMath"); k.operation = "MULTIPLY"; k.inputs[1].default_value = 0.85
    L.new(pw.outputs[0], k.inputs[0])
    em = N.new("ShaderNodeEmission"); em.inputs["Color"].default_value = (*c, 1); em.inputs["Strength"].default_value = strength
    tr = N.new("ShaderNodeBsdfTransparent")
    mix = N.new("ShaderNodeMixShader")
    L.new(k.outputs[0], mix.inputs[0]); L.new(tr.outputs[0], mix.inputs[1]); L.new(em.outputs[0], mix.inputs[2])
    L.new(mix.outputs[0], N["Material Output"].inputs["Surface"])
    return m


def sparks_at(tip, seed):   # tip: one of TIPS
    """Render-only VFX stand-in (the game will use a particle effect on the tip empty): ballistic green spark streaks
    spraying out of the emitter, a few loose embers, a glow halo and a small green light."""
    rnd = random.Random(seed)
    p0, d = tip["p"].copy(), tip["d"].copy()
    hot, core = emit_mat("fx_spark_hot", "D8FFB0", 28.0), emit_mat("fx_spark", "8CFF3F", 16.0)
    objs = []
    for i in range(18):
        v = (d * rnd.uniform(0.5, 1.4) + Vector((rnd.gauss(0, 0.9), rnd.gauss(0, 0.9), rnd.gauss(0.2, 0.8)))).normalized()
        v *= rnd.uniform(0.55, 1.25)
        t0, t1 = rnd.uniform(0.0, 0.03), rnd.uniform(0.035, 0.085)
        pts = [p0 + v * t + Vector((0, 0, -4.0 * t * t)) for t in (t0 + (t1 - t0) * k / 4 for k in range(5))]
        cu = bpy.data.curves.new(f"spark{seed}_{i}", "CURVE"); cu.dimensions = "3D"
        cu.bevel_depth = rnd.uniform(0.0007, 0.0013); cu.bevel_resolution = 1
        sp = cu.splines.new("POLY"); sp.points.add(len(pts) - 1)
        for k, p in enumerate(pts):
            sp.points[k].co = (*p, 1); sp.points[k].radius = 1.0 - 0.8 * k / (len(pts) - 1)
        o = bpy.data.objects.new(cu.name, cu); sc.collection.objects.link(o)
        o.data.materials.append(hot if i % 3 == 0 else core); objs.append(o)
    for i in range(9):
        q = p0 + d * rnd.uniform(0.01, 0.05) + Vector((rnd.gauss(0, 0.03), rnd.gauss(0, 0.03), rnd.uniform(-0.07, 0.02)))
        bpy.ops.mesh.primitive_uv_sphere_add(segments=8, ring_count=6, radius=rnd.uniform(0.0012, 0.0022), location=q)
        e = bpy.context.active_object; e.data.materials.append(core); objs.append(e)
    big = tip["style"] == "armoured"   # v0.3 plugs were twice the size
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24, ring_count=16, radius=0.026 if big else 0.016, location=p0 - d * (0.008 if big else 0.006))
    h = bpy.context.active_object; h.data.materials.append(halo_mat("fx_halo", "8CFF3F", 2.2)); h.visible_shadow = False
    objs.append(h)
    ld = bpy.data.lights.new(f"tipglow{seed}", "POINT"); ld.energy = 1.2 if big else 0.7; ld.color = (0.45, 1.0, 0.25); ld.shadow_soft_size = 0.01
    lo = bpy.data.objects.new(ld.name, ld); sc.collection.objects.link(lo); lo.location = p0 + d * 0.01
    for o in objs:
        o.visible_shadow = False
    return objs


if TIPS:
    for k, tip in enumerate(TIPS):
        sparks_at(tip, 7 + k)

show_rivet(False)
if TIPS:   # concept v0.3: framed wider for the cables (they reach 0.59 u up and ~0.45 u behind)
    for name, az, tgt in (("front", 0, (0, 0, 0.30)), ("side", 90, (0, 0.12, 0.30)), ("back", 180, (0, 0, 0.30))):
        shoot(name, az, 0, 0.78, tgt, (760, 900))
    shoot("q34", 35, 10, 0, (0, 0.08, 0.31), (1100, 1200), ortho=False, lens=50, dist=1.55)
    shoot("q34back", 145, 14, 0, (0, 0.08, 0.31), (1100, 1200), ortho=False, lens=50, dist=1.55)
    shoot("face", 15, 6, 0, (0, -0.125, 0.43), (600, 600), ortho=False, lens=85, dist=0.75)
    tl = next((o for o in TIPS if o["side"] == "L"), TIPS[0])
    t = tl["p"]
    if tl["style"] in ("braid", "game"):   # v0.4 on: the cord resting down the arm
        shoot("tip", 80, 10, 0, (t.x, t.y, t.z + 0.045), (600, 600), ortho=False, lens=85, dist=0.6)
    else:
        shoot("tip", 60, 12, 0, (t.x - 0.01, t.y - 0.01, t.z + 0.01), (600, 600), ortho=False, lens=85, dist=0.55)
    show_rivet(True)
    shoot("scale", 0, 0, 1.10, (-0.15, 0, 0.31), (1300, 900))
    print("SCAMPER_RENDERS_DONE")
    sys.exit(0)
for name, az in (("front", 0), ("side", 90), ("back", 180)):
    shoot(name, az, 0, 0.62, (0, 0, 0.255), (760, 900))
shoot("q34", 35, 10, 0, (0, -0.03, 0.245), (1100, 1200), ortho=False, lens=50, dist=1.4)
shoot("face", 15, 6, 0, (0, -0.125, 0.43), (600, 600), ortho=False, lens=85, dist=0.75)
show_rivet(True)
shoot("scale", 0, 0, 0.95, (-0.13, 0, 0.27), (1300, 900))
print("SCAMPER_RENDERS_DONE")
