"""Concept renders of two Scamper variants for Matt's approval (queue item 2, 2026-11-09): the LOOKOUT and the CLIMBER. Not rigged for the
game, not in any level. Both are made from the real Scamper (its rig, weights and baked albedo), posed and re-proportioned with the rig,
frozen, then given accessories built from primitives:
  Lookout  tall: legs stretched 1.55x, neck 1.9x, standing upright; a clean head; its eye lens has a laser-sight mode (red lens, thin beam
           that tracks Rivet, no damage) used while it sounds the alarm. It stays back, spots Rivet from a long way and calls the pack (the role: an early warning that makes packs converge).
  Climber  long arms (1.7x), short crouched legs (0.82x), one arm up in a climbing reach; hooked claws like grapples and a coil of cord with
           a hook on its back. It scales walls and vehicles to reach Rivet from above (the role: reaches ledges and drops onto him).
Run:  blender --background --factory-startup --python Tools/Blender/build_scamper_variants.py -- <project_root> <out_dir> [samples]
Writes <out_dir>/<variant>_{front,side,back34,hero,scale,game}.png and Art/Blender/Scamper_Variants_Concept.blend."""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
ROOT = os.path.abspath(args[0])
OUT = os.path.abspath(args[1])
SAMPLES = int(args[2]) if len(args) > 2 else 48
os.makedirs(OUT, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "CorruptedRobot_Scamper_Anim.blend"))
sc = bpy.context.scene
rig0 = bpy.data.objects["CorruptedRobot_Scamper_Rig"]
mesh0 = bpy.data.objects["CorruptedRobot_Scamper"]
rig0.animation_data.action = None
for pb in rig0.pose.bones:
    pb.rotation_mode = "QUATERNION"
    pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)


def mat(name, rgb, metal=0.3, rough=0.6, emit=None):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = 4.0
    return m


STEEL, DARK, LENS, AMBER, ROPE, HOOK = (mat("V_Steel", (0.42, 0.44, 0.47), 0.8, 0.45), mat("V_Dark", (0.06, 0.06, 0.07), 0.6, 0.6),
                                          mat("V_Lens", (0.8, 0.1, 0.05), 0, 0.2, (1.0, 0.15, 0.05)), mat("V_Amber", (0.8, 0.5, 0.1), 0, 0.3, (1.0, 0.6, 0.1)),
                                          mat("V_Rope", (0.18, 0.12, 0.08), 0, 0.9), mat("V_Hook", (0.3, 0.3, 0.32), 0.9, 0.4))


def prim(kind, loc, scale, m, rot=(0, 0, 0), **kw):
    if kind == "cyl":
        bpy.ops.mesh.primitive_cylinder_add(location=loc, radius=kw.get("r", 1), depth=kw.get("d", 1), vertices=kw.get("v", 16))
    elif kind == "cone":
        bpy.ops.mesh.primitive_cone_add(location=loc, radius1=kw.get("r", 1), radius2=kw.get("r2", 0), depth=kw.get("d", 1), vertices=kw.get("v", 16))
    elif kind == "torus":
        bpy.ops.mesh.primitive_torus_add(location=loc, major_radius=kw.get("R", 1), minor_radius=kw.get("r", 0.2), major_segments=24, minor_segments=8)
    elif kind == "sphere":
        bpy.ops.mesh.primitive_uv_sphere_add(location=loc, radius=1, segments=16, ring_count=8)
    else:
        bpy.ops.mesh.primitive_cube_add(location=loc)
    o = bpy.context.active_object
    o.scale = scale
    o.rotation_euler = [math.radians(a) for a in rot]
    o.data.materials.clear(); o.data.materials.append(m)
    bpy.ops.object.shade_smooth()
    return o


def rod(a, b, r, m):
    a, b = Vector(a), Vector(b)
    d = b - a
    bpy.ops.mesh.primitive_cylinder_add(location=(a + b) / 2, radius=r, depth=d.length, vertices=8)
    o = bpy.context.active_object
    o.rotation_euler = Vector((0, 0, 1)).rotation_difference(d).to_euler()
    o.data.materials.clear(); o.data.materials.append(m)
    return o


def hook_arc(center, radius, a0, a1, r, m, n=10):
    """A curved hook: short cylinders along an arc in the YZ plane (front = -Y)."""
    pts = [Vector((center[0], center[1] - radius * math.cos(math.radians(a0 + (a1 - a0) * i / n)), center[2] + radius * math.sin(math.radians(a0 + (a1 - a0) * i / n)))) for i in range(n + 1)]
    return [rod(pts[i], pts[i + 1], r, m) for i in range(n)]


def make_variant(name, x_off, scales, rots, accessories):
    bpy.ops.object.select_all(action="DESELECT")
    rig = rig0.copy(); rig.data = rig0.data.copy(); rig.name = name + "_Rig"
    sc.collection.objects.link(rig)
    mesh = mesh0.copy(); mesh.data = mesh0.data.copy(); mesh.name = name
    sc.collection.objects.link(mesh)
    mesh.parent = rig
    for m in mesh.modifiers:
        if m.type == "ARMATURE":
            m.object = rig
    for pb in rig.pose.bones:
        pb.rotation_mode = "QUATERNION"
    for bn, s in scales.items():
        rig.pose.bones[bn].scale = (1, s, 1)
    for bn, (rx, ry, rz) in rots.items():
        pb = rig.pose.bones[bn]
        pb.rotation_mode = "XYZ"
        pb.rotation_euler = (math.radians(rx), math.radians(ry), math.radians(rz))
    bpy.context.view_layer.update()
    # freeze: apply the armature modifier on the copy, drop the rig's influence
    bpy.context.view_layer.objects.active = mesh
    bpy.ops.object.modifier_apply(modifier="Armature")
    mesh.parent = None
    LAST.update({pb.name: rig.matrix_world @ pb.matrix for pb in rig.pose.bones})
    heads = {pb.name: rig.matrix_world @ pb.head for pb in rig.pose.bones}
    tails = {pb.name: rig.matrix_world @ pb.tail for pb in rig.pose.bones}
    rig.hide_render = True
    rig.hide_viewport = True
    objs = [mesh] + accessories(heads, tails)
    for o in objs:
        o.location.x += x_off
    return mesh, objs, heads


LASER = mat("V_Laser", (1.0, 0.02, 0.02), 0, 0.2, (1.0, 0.04, 0.02))
RINGMAT = mat("V_Ring", (1.0, 0.1, 0.05), 0, 0.3, (1.0, 0.1, 0.05))
RIVET_AIM = Vector((-0.55, -0.1, 0.2))   # where the beam lands: Rivet's chest (he stands at x - 0.55)
LAST = {}


def eye_point():
    """World position of the eye lens centre, on the posed head (bone Y is up the head, bone Z is forward)."""
    m = LAST["Head"]
    return m.translation + m.to_3x3() @ Vector((0.0, 0.014, 0.08)), m.to_3x3() @ Vector((0.0, 0.0, 1.0))


def lookout_acc_mode(mode):
    """The Lookout: a clean head, nothing on top. Its eye lens carries a laser sight (red lens + thin beam to Rivet, no damage) it uses
    to target Rivet while it sounds the alarm. mode: 'scan' = lens dark-yellow as the Scamper's, 'laser' = lens red, beam on,
    'alarm' = laser on, head thrown back, jaw/vent open and alarm rings."""
    def acc(h, t):
        out = []
        if mode == "scan":
            return out
        p, fwd = eye_point()
        # the red lens: a thin disc over the eye's glass, plus a tiny emitter ring around the rim
        out.append(prim("cyl", p + fwd * 0.004, (1, 1, 1), LASER, rot=(0, 0, 0), r=0.02, d=0.004, v=24))
        out[-1].rotation_euler = Vector((0, 0, 1)).rotation_difference(fwd).to_euler()
        out.append(prim("torus", p + fwd * 0.003, (1, 1, 1), RINGMAT, r=0.004, R=0.025))
        out[-1].rotation_euler = Vector((0, 0, 1)).rotation_difference(fwd).to_euler()
        # the beam: from the lens to the target, thin and bright, with a dot where it lands
        end = RIVET_AIM + Vector((LASER_X0[0], 0, 0))
        out.append(rod(p + fwd * 0.01, end, 0.0022, LASER))
        out.append(prim("sphere", end, (0.011, 0.011, 0.004), LASER))
        out[-1].rotation_euler = (0, 0, 0)
        if mode == "alarm":
            # sound waves: three arcs of rings off the head, drawn as thin torus rings around the head, growing outward
            hd = LAST["Head"].translation + Vector((0, 0, 0.03))
            for k, r in enumerate((0.11, 0.15, 0.19)):
                out.append(prim("torus", hd, (1, 1, 0.55), AMBER, R=r, r=0.0035 - 0.0007 * k, rot=(90, 0, 0)))
        return out
    return acc


LASER_X0 = [0.0]


def climber_acc(h, t):
    out = []
    ch = h["Chest"]
    # a coil of cord on the back with a grapple hook hanging off it
    for k in range(5):
        out.append(prim("torus", ch + Vector((0.0, 0.085 + k * 0.012, -0.01)), (1, 1, 1), ROPE, rot=(90, 0, 0), R=0.075, r=0.014))
    out.append(rod(ch + Vector((0.07, 0.1, -0.06)), ch + Vector((0.09, 0.07, -0.16)), 0.006, ROPE))
    out += hook_arc((ch.x + 0.09, ch.y + 0.07, ch.z - 0.2), 0.035, -20, 200, 0.008, HOOK)
    # big hooked claws on both hands: a curved grapple with a barb
    for side in ("L", "R"):
        hand = t["Hand." + side]
        sgn = 1 if side == "L" else -1
        out += hook_arc((hand.x, hand.y, hand.z), 0.055, -30, 160, 0.012, HOOK, n=9)
        out.append(prim("cone", hand + Vector((0, -0.07, 0.04)), (1, 1, 1), HOOK, rot=(-60, 0, 0), r=0.016, d=0.05, v=8))
        out.append(rod(hand + Vector((0.02 * sgn, 0.0, 0.0)), hand + Vector((0.02 * sgn, -0.06, -0.01)), 0.008, HOOK))
    return out


# ---- the two variants, side by side in the scene (each rendered alone later) ----
LK_SC = {"UpperLeg.L": 1.55, "UpperLeg.R": 1.55, "Neck": 1.9}
lk_mesh, lk_objs, lk_heads = make_variant("Scamper_Lookout", 0.0, scales=LK_SC,
    rots={"Spine": (-14, 0, 0), "Chest": (-16, 0, 0), "Head": (6, 0, 0)}, accessories=lookout_acc_mode("scan"))
lkl_mesh, lkl_objs, _ = make_variant("Scamper_LookoutLaser", 0.0, scales=LK_SC,
    rots={"Spine": (-14, 0, 0), "Chest": (-16, 0, 0), "Head": (6, 0, -38)}, accessories=lookout_acc_mode("laser"))
lka_mesh, lka_objs, _ = make_variant("Scamper_LookoutAlarm", 0.0, scales=LK_SC,
    rots={"Spine": (-8, 0, 0), "Chest": (-20, 0, 0), "Head": (-16, 0, -38), "UpperArm.L": (-150, 0, 0), "UpperArm.R": (-150, 0, 0), "LowerArm.L": (-20, 0, 0), "LowerArm.R": (-20, 0, 0)}, accessories=lookout_acc_mode("alarm"))
cl_mesh, cl_objs, cl_heads = make_variant(
    "Scamper_Climber", 3.0,
    scales={"UpperArm.L": 1.3, "UpperArm.R": 1.3, "UpperLeg.L": 0.85, "UpperLeg.R": 0.85},
    rots={"Spine": (14, 0, 0), "Chest": (10, 0, 0), "UpperArm.L": (-125, 0, 0), "LowerArm.L": (-18, 0, 0), "UpperArm.R": (-25, 0, 0), "Hips": (0, 0, 0)}, accessories=climber_acc)

# drop onto the floor: each variant's lowest point to z = 0
for mesh, objs in ((lk_mesh, lk_objs), (lkl_mesh, lkl_objs), (lka_mesh, lka_objs), (cl_mesh, cl_objs)):
    low = min((o.matrix_world @ Vector(c)).z for c in mesh.bound_box for o in [mesh])
    for o in objs:
        o.location.z -= low
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "Scamper_Variants_Concept.blend"))

# ---- lighting and Rivet for scale (as the Scamper sheet) ----
sc.render.engine = "CYCLES"; sc.cycles.samples = SAMPLES; sc.cycles.device = "CPU"
sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
for nm, loc, e in (("key", (-0.7, -0.9, 0.9), 38), ("fill", (0.9, -0.5, 0.2), 12), ("rim", (0.3, 0.9, 0.7), 30), ("top", (0, 0, 1.2), 10)):
    l = bpy.data.lights.new(nm, "AREA"); l.energy = e * 1.3 * 1.3 * 0.5; l.size = 0.7
    o = bpy.data.objects.new(nm, l); sc.collection.objects.link(o); o.location = loc
bpy.ops.mesh.primitive_plane_add(size=12, location=(0, 0, 0)); bpy.context.active_object.is_shadow_catcher = True
rv = []
with bpy.data.libraries.load(os.path.join(ROOT, "Art", "Blender", "Rivet.blend")) as (src, dst):
    dst.objects = [n for n in src.objects if n.startswith("Rivet_")]
for o in dst.objects:
    sc.collection.objects.link(o); rv.append(o)
for o in rv:
    if o.parent is None:
        o.location = (-0.55, -0.1, 0.18)
cd = bpy.data.cameras.new("c"); cam = bpy.data.objects.new("c", cd); sc.collection.objects.link(cam); sc.camera = cam
lights = [o for o in sc.objects if o.type == "LIGHT"]


def shoot(variant, objs, name, az, el, target, res, ortho=None, lens=60, dist=5.0, rivet=False, xoff=0.0):
    for o in sc.objects:
        if o.type == "MESH" and o not in rv and o.name != "Plane":
            o.hide_render = o not in objs
    for o in rv:
        o.hide_render = not rivet
    for o in lights:   # lights follow the variant
        o.location = o.location
    sc.render.resolution_x, sc.render.resolution_y = res
    a, e = math.radians(az), math.radians(el)
    t = Vector(target) + Vector((xoff, 0, 0))
    cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * dist
    cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cd.type = "ORTHO"; cd.ortho_scale = ortho
    else:
        cd.type = "PERSP"; cd.lens = lens
    sc.render.filepath = os.path.join(OUT, f"{variant}_{name}.png")
    bpy.ops.render.render(write_still=True)


for variant, objs, x0 in (("Lookout", lk_objs, 0.0), ("LookoutLaser", lkl_objs, 0.0), ("LookoutAlarm", lka_objs, 0.0), ("Climber", cl_objs, 3.0)):
    for l in lights:
        pass
    # lights are positioned around x = 0; move them with the variant by re-placing
    for o in lights:
        base = {"key": (-0.7, -0.9, 0.9), "fill": (0.9, -0.5, 0.2), "rim": (0.3, 0.9, 0.7), "top": (0, 0, 1.2)}[o.name.split(".")[0]]
        o.location = (base[0] + x0, base[1], base[2])
        o.rotation_euler = (Vector((x0, 0, 0.3)) - o.location).to_track_quat("-Z", "Y").to_euler()
    for o in rv:
        if o.parent is None:
            o.location = (x0 - 0.55, -0.1, 0.18)
    T = (x0, 0, 0.38)
    if variant in ("LookoutLaser", "LookoutAlarm"):
        shoot(variant, objs, "scale", 0, 0, (x0 - 0.2, 0, 0.4), (1400, 800), ortho=1.5, rivet=True)
        shoot(variant, objs, "hero", -20, 8, (x0 - 0.25, 0, 0.38), (1400, 1000), lens=60, dist=3.4, rivet=True)
        shoot(variant, objs, "face", -25, 4, (x0, -0.12, 0.66), (900, 900), ortho=0.34)
        continue
    shoot(variant, objs, "front", 0, 0, T, (800, 800), ortho=0.95)
    shoot(variant, objs, "side", 90, 0, T, (800, 800), ortho=0.95)
    shoot(variant, objs, "back34", 150, 18, T, (800, 800), lens=60, dist=3.0)
    shoot(variant, objs, "hero", -35, 14, T, (1000, 1200), lens=62, dist=3.2)
    shoot(variant, objs, "scale", 0, 0, (x0 - 0.2, 0, 0.4), (1400, 800), ortho=1.5, rivet=True)
    shoot(variant, objs, "game", 0, 0, (x0 - 0.2, 0, 0.4), (260, 160), ortho=1.0, rivet=True)
print("done")
