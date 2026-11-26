"""Builds the game version of the Corrupted Robot "Flinger" (concept v0.1, approved by Matt 2026-11-09): rigs the concept
blockout of build_corrupted_flinger.py, bakes its albedo, animates the six clips and exports it to Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_flinger_rig.py -- <project_root> <scratch_dir> [bake_samples]

Reads   Tools/Blender/build_corrupted_flinger.py   (its geometry section is executed here, so the sheet and the game
                                                    model can never drift apart)
Writes  Art/Blender/CorruptedRobot_Flinger.blend        rigged and animated source
        Assets/Art/Textures/CorruptedRobot_Flinger_Albedo.png
        Assets/Art/Models/CorruptedRobot_Flinger.fbx    what the game uses: one skinned mesh, 2 materials, 6 clips

Rig (rigid weights, one bone per moving part):
  Root > Chassis > Wheel.L0..2, Wheel.R0..2 (spin), TreadL, TreadR (the lugs scroll), Turret (yaw, recoil) >
         Head (eye, antenna), SlingUpper > SlingFore > Scoop > Rubble (the chunk: scaled away on release, back on reload),
         ArmL > Claw
Materials: CorruptedRobot_Flinger (baked albedo) and Flinger_Sensor (the eye; the game drives its glow).
Clips (30 fps, Root never moves, game code owns all motion):
  Flinger_Idle     loop 3.0 s   arm ready, turret sways, head scans
  Flinger_Roll     loop 2.0 s   one wheel turn and six lug pitches: matches 37.7 px/s (the sim patrols at 36)
  Flinger_Windup   once 1.0 s   arm swings back and the scoop cocks over the hopper (= FLINGER_WINDUP)
  Flinger_Throw    once 0.95 s  whip forward, release at 0.35 s (= FLINGER_RELEASE), recoil, settle (= FLINGER_THROW)
  Flinger_Reload   once 1.7 s   arm drops to the hopper, scoops a new chunk, comes back up (= FLINGER_RELOAD)
  Flinger_Disabled loop 1.0 s   slumped, arm hanging
The model is scaled by 0.92 at export so it stands 1.07 u to the top of the head (the sim's body box is 105 px).
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[sys.argv.index("--") + 1:]
ROOT = os.path.abspath(args[0])
BAKE_SAMPLES = int(args[2]) if len(args) > 2 else 24
EXPORT_SCALE = 0.92

# ---- the geometry: everything the concept script builds before it saves and renders
src = open(os.path.join(HERE, "build_corrupted_flinger.py"), encoding="utf-8").read()
marker = "# ---------------- save, light, render ----------------"
G = {"__name__": "flinger_geometry", "__file__": os.path.join(HERE, "build_corrupted_flinger.py")}
sys.argv = [sys.argv[0], "--", ROOT, os.path.abspath(args[1]), "1"]
exec(compile(src[: src.index(marker)], G["__file__"], "exec"), G)
sc = bpy.context.scene
M = G["M"]; cyl = G["cyl"]
SH, EL, HAND, SC, SHL, HL = (Vector(G[k]) for k in ("SH", "EL", "HAND", "SC", "SHL", "HL"))
V = Vector

# wheel bolts so the spin reads
for s, side in ((-1, "L"), (1, "R")):
    for i, y in enumerate((-0.36, 0, 0.36)):
        for k in range(3):
            a = math.radians(k * 120 + 20)
            cyl(f"Bolt.{side}{i}{k}", (s * 0.36 + s * 0.145, y + 0.075 * math.cos(a), 0.15 + 0.075 * math.sin(a)), 0.013, 0.02, "steel", rot=(0, 90, 0), verts=8)

# ---------------------------------------------------------------- skeleton
def wheel_c(side, i):
    s = -1 if side == "L" else 1
    return V((s * 0.485, (-0.36, 0, 0.36)[i], 0.15)), s


BONES = [  # name, head, tail, parent
    ("Root", V((0, 0, 0)), V((0, 0, 0.1)), None),
    ("Chassis", V((0, 0, 0.3)), V((0, 0, 0.5)), "Root"),
    ("TreadL", V((-0.36, 0, 0.325)), V((-0.36, 0.1, 0.325)), "Chassis"),
    ("TreadR", V((0.36, 0, 0.325)), V((0.36, 0.1, 0.325)), "Chassis"),
]
for side in "LR":
    for i in range(3):
        c, s = wheel_c(side, i)
        BONES.append((f"Wheel.{side}{i}", c, c + V((s * 0.05, 0, 0)), "Chassis"))
BONES += [
    ("Turret", V((0, 0.04, 0.70)), V((0, 0.04, 0.95)), "Chassis"),
    ("Head", V((0, -0.02, 1.0)), V((0, -0.04, 1.16)), "Turret"),
    ("SlingUpper", SH, EL, "Turret"),
    ("SlingFore", EL, HAND, "SlingUpper"),
    ("Scoop", HAND, HAND + V((0, -0.15, -0.05)), "SlingFore"),
    ("Rubble", SC + V((0, -0.07, 0.15)), SC + V((0, -0.07, 0.25)), "Scoop"),
    ("ArmL", SHL, HL, "Turret"),
    ("Claw", HL, HL + V((0, -0.06, -0.1)), "ArmL"),
]
BONE_NAMES = [b[0] for b in BONES]


def bone_of(n):
    for pre, b in (("Lug.L", "TreadL"), ("Lug.R", "TreadR")):
        if n.startswith(pre):
            return b
    for pre in ("Wheel.", "Hub.", "Bolt."):
        if n.startswith(pre):
            return f"Wheel.{n[len(pre)]}{n[len(pre) + 1]}"
    for pre in ("Track", "Fender", "Hull", "Glacis", "Chev", "Deck", "Idler"):
        if n.startswith(pre):
            return "Chassis"
    for pre in ("Turntable", "Torso", "ChestPanel", "Wire", "TornFlap", "Hopper", "FeedChute", "ShoulderPivot", "ShoulderBolt",
                "Cable", "Stencil", "Beacon", "PistonBarrel"):
        if n.startswith(pre):
            return "Turret"
    for pre in ("Neck", "Head", "Eye", "Antenna", "Visor"):
        if n.startswith(pre):
            return "Head"
    for pre in ("UpperArm", "ElbowPivot", "PistonRod"):
        if n.startswith(pre):
            return "SlingUpper"
    if n.startswith("ForeArm"):
        return "SlingFore"
    for pre in ("Scoop", "Tooth"):
        if n.startswith(pre):
            return "Scoop"
    for pre in ("Chunk", "Rebar"):
        if n.startswith(pre):
            return "Rubble"
    for pre in ("ArmL", "PistonL"):
        if n.startswith(pre):
            return "ArmL"
    for pre in ("ClampL", "ClampJaw"):
        if n.startswith(pre):
            return "Claw"
    raise RuntimeError(f"no bone for {n}")


# ---------------------------------------------------------------- one mesh, rigid weights
meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.is_shadow_catcher]
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    bpy.context.view_layer.objects.active = o
    for m in list(o.modifiers):
        bpy.ops.object.modifier_apply(modifier=m.name)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)   # origin to the world origin: the join and the export flip then agree with the rig
    vg = o.vertex_groups.new(name=bone_of(o.name))
    vg.add([v.index for v in o.data.vertices], 1.0, "REPLACE")
    o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.join()
ob = bpy.context.active_object
ob.name = "CorruptedRobot_Flinger"; ob.data.name = "CorruptedRobot_Flinger"
me = ob.data

# ---------------------------------------------------------------- bake one albedo
bpy.ops.object.mode_set(mode="EDIT")
bpy.ops.mesh.select_all(action="SELECT")
bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
bpy.ops.object.mode_set(mode="OBJECT")
tex_path = os.path.join(ROOT, "Assets", "Art", "Textures", "CorruptedRobot_Flinger_Albedo.png")
img = bpy.data.images.new("Flinger_Albedo", 2048, 2048)
for m in me.materials:
    tn = m.node_tree.nodes.new("ShaderNodeTexImage"); tn.image = img
    m.node_tree.nodes.active = tn
sc.render.engine = "CYCLES"; sc.cycles.samples = BAKE_SAMPLES; sc.cycles.device = "CPU"
sc.render.bake.use_pass_direct = False; sc.render.bake.use_pass_indirect = False; sc.render.bake.use_pass_color = True
sc.render.bake.margin = 6
bpy.ops.object.bake(type="DIFFUSE", pass_filter={"COLOR"}, use_clear=True)
img.filepath_raw = tex_path; img.file_format = "PNG"; img.save()

eye_slot = [i for i, m in enumerate(me.materials) if m.name == M["eye"].name][0]
is_eye = [p.material_index == eye_slot for p in me.polygons]
body = bpy.data.materials.new("CorruptedRobot_Flinger"); body.use_nodes = True
tn = body.node_tree.nodes.new("ShaderNodeTexImage"); tn.image = img
body.node_tree.links.new(tn.outputs["Color"], body.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
body.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 0.85
sensor = bpy.data.materials.new("Flinger_Sensor"); sensor.use_nodes = True
me.materials.clear(); me.materials.append(body); me.materials.append(sensor)
for p, e in zip(me.polygons, is_eye):
    p.material_index = 1 if e else 0

# ---------------------------------------------------------------- armature
arm = bpy.data.armatures.new("CorruptedRobot_Flinger_Rig")
rig = bpy.data.objects.new("CorruptedRobot_Flinger_Rig", arm)
sc.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode="EDIT")
for name, head, tail, parent in BONES:
    eb = arm.edit_bones.new(name); eb.head = head; eb.tail = tail
    if parent:
        eb.parent = arm.edit_bones[parent]; eb.use_connect = False
bpy.ops.object.mode_set(mode="OBJECT")
arm.display_type = "STICK"
ob.parent = rig
ob.modifiers.new("Armature", "ARMATURE").object = rig
missing = [n for n in BONE_NAMES if n not in ob.vertex_groups and n not in ("Root",)]
print("FLINGER_RIG unweighted bones:", missing)
tris = sum(len(p.vertices) - 2 for p in me.polygons)
PB = rig.pose.bones
for pb in PB:
    pb.rotation_mode = "QUATERNION"
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "CorruptedRobot_Flinger.blend"))

# ---------------------------------------------------------------- animation
FPS = 30
sc.render.fps = FPS


def ease(t):
    t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)


def ease_in(t):
    t = max(0.0, min(1.0, t)); return t * t * t


def ease_out(t):
    t = max(0.0, min(1.0, t)); return 1 - (1 - t) ** 3


def lerp(a, b, t):
    return a + (b - a) * t


def seg(f, f0, f1, a, b, fn=ease):
    return lerp(a, b, fn((f - f0) / max(1e-6, f1 - f0)))


# arm angles are rotations about the armature X axis, in degrees: + tips the top of a bone toward the front (-Y). The shoulder turns
# a FULL circle (Matt, v0.13.3): the arm hangs back over the hopper where a new stone is loaded into the scoop (LOAD), cocks back
# (COIL), whips up and over (the stone leaves the hand at frame 10.5 of the throw, just before the top of the arc), follows
# through down the front, folds under the nose and comes round behind to the hopper again. One continuous curve through the Throw
# (29 frames) and Reload (51 frames) clips, so the shoulder keeps turning forward through the join.
LOAD = dict(up=-92.0, fore=-5.0, scoop=15.0)
COIL = dict(up=-110.0, fore=-18.0, scoop=35.0)
CYCLE = {   # (frame from the start of the Throw clip, degrees)
    "up":    [(0, -110), (10.5, -38), (18, 110), (29, 205), (40, 235), (58, 262), (80, 268)],
    "fore":  [(0, -18), (10.5, 10), (18, 25), (29, -35), (40, -50), (58, -20), (80, -5)],
    "scoop": [(0, 35), (10.5, -10), (18, -20), (29, 10), (40, 25), (58, 20), (80, 15)],
}
RELEASE_FRAME = 10.5


def hermite(keys, f):
    f = max(keys[0][0], min(keys[-1][0], f))
    for i in range(len(keys) - 1):
        f0, v0 = keys[i]; f1, v1 = keys[i + 1]
        if f <= f1:
            def tan(j):
                if j == 0 or j == len(keys) - 1:
                    return 0.0
                return (keys[j + 1][1] - keys[j - 1][1]) / (keys[j + 1][0] - keys[j - 1][0])
            h = f1 - f0; t = (f - f0) / h
            m0 = tan(i) * h; m1 = tan(i + 1) * h
            t2, t3 = t * t, t * t * t
            return (2 * t3 - 3 * t2 + 1) * v0 + (t3 - 2 * t2 + t) * m0 + (-2 * t3 + 3 * t2) * v1 + (t3 - t2) * m1
    return keys[-1][1]


def cycle(f):
    return {k: hermite(v, f) for k, v in CYCLE.items()}


def lean(up):
    """The arm leans out a little as it sweeps down the front so it clears the track (rotation about the front-back axis)."""
    k = max(0.0, min(1.0, (up - 70) / 40.0)) * max(0.0, min(1.0, (262 - up) / 40.0))
    return -24.0 * k * k * (3 - 2 * k)


def arm_pose(a, b, t, fn=ease):
    return {k: lerp(a[k], b[k], fn(t)) for k in a}


def pose_idle(f):
    ph = 2 * math.pi * f / 90
    return dict(
        Chassis=dict(loc=(0, 0, 0.003 * math.sin(4 * ph))),
        Turret=dict(rot=(1.0 * math.sin(2 * ph), 0, 3 * math.sin(ph))),
        Head=dict(rot=(2 * math.sin(2 * ph), 0, 14 * math.sin(ph + 0.6))),
        SlingUpper=dict(rot=(LOAD["up"] + 2 * math.sin(2 * ph + 1), 0, 0)),
        SlingFore=dict(rot=(LOAD["fore"] + 3 * math.sin(2 * ph), 0, 0)),
        Scoop=dict(rot=(LOAD["scoop"] + 1.5 * math.sin(2 * ph + 2), 0, 0)),
        ArmL=dict(rot=(2 * math.sin(ph + 1), 0, 0)),
        Claw=dict(rot=(5 * math.sin(ph), 0, 0)),
    ), 1.0, 0.0


def pose_roll(f):
    wheel = 360.0 * f / 60
    p = dict(
        Chassis=dict(loc=(0, 0, 0.004 * math.sin(2 * math.pi * 4 * f / 60))),
        Turret=dict(rot=(1.5 * math.sin(2 * math.pi * 2 * f / 60), 0, 0)),
        Head=dict(rot=(0, 0, 6 * math.sin(2 * math.pi * f / 60))),
        SlingUpper=dict(rot=(LOAD["up"], 0, 0)),
        SlingFore=dict(rot=(LOAD["fore"], 0, 0)),
        Scoop=dict(rot=(LOAD["scoop"], 0, 0)),
        TreadL=dict(loc=(0, -0.1257 * ((f % 10) / 10), 0)),
        TreadR=dict(loc=(0, -0.1257 * ((f % 10) / 10), 0)),
    )
    for side in "LR":
        for i in range(3):
            p[f"Wheel.{side}{i}"] = dict(rot=(wheel, 0, 0))
    return p, 1.0, 0.0


def pose_windup(f):   # 30 frames: from the loaded rest pose, cocks back and the body leans into it
    t = f / 30
    a = arm_pose(LOAD, COIL, t, ease)
    return dict(
        Turret=dict(rot=(seg(f, 0, 30, 0, 4), 0, 0)),
        Head=dict(rot=(0, 0, seg(f, 0, 30, 0, -5))),
        SlingUpper=dict(rot=(a["up"], 0, 0)),
        SlingFore=dict(rot=(a["fore"], 0, 0)),
        Scoop=dict(rot=(a["scoop"], 0, 0)),
        ArmL=dict(rot=(seg(f, 0, 30, 0, 8), 0, 0)),
    ), 1.0, 0.0


def pose_throw(f):   # 29 frames (0.95 s), release at frame 10.5 (0.35 s)
    a = cycle(f)
    rec = ease_out((f - 10.5) / 3) if f >= 10.5 else 0.0
    settle = ease((f - 14) / 15) if f >= 14 else 0.0
    kick = rec * (1 - settle)
    rubble = 1.0 if f < RELEASE_FRAME else 0.001
    return dict(
        Chassis=dict(loc=(0, 0.055 * kick, 0)),
        Turret=dict(rot=(4 - 9 * kick - 4 * settle, 0, 0)),
        Head=dict(rot=(-4 * kick, 0, -5 * (1 - settle))),
        SlingUpper=dict(rot=(a["up"], lean(a["up"]), 0)),
        SlingFore=dict(rot=(a["fore"], 0, 0)),
        Scoop=dict(rot=(a["scoop"], 0, 0)),
        ArmL=dict(rot=(8 - 8 * settle + 4 * kick, 0, 0)),
    ), rubble, 0.0


def pose_reload(f):   # 51 frames (1.7 s): the arm carries on round under the nose to the hopper, where a new stone is loaded
    a = cycle(29 + f)
    rubble = 0.001 if f < 22 else seg(f, 22, 30, 0.001, 1.0, ease_out)   # the new stone appears in the scoop as the arm reaches the hopper
    return dict(
        Turret=dict(rot=(seg(f, 0, 18, 0, -2) + seg(f, 28, 51, 0, 2) * 0, 0, 0)),
        Head=dict(rot=(0, 0, 0)),
        SlingUpper=dict(rot=(a["up"], lean(a["up"]), 0)),
        SlingFore=dict(rot=(a["fore"], 0, 0)),
        Scoop=dict(rot=(a["scoop"], 0, 0)),
        ArmL=dict(rot=(seg(f, 0, 18, 0, 4) + seg(f, 28, 51, 0, -4), 0, 0)),
    ), rubble, 0.0


def pose_disabled(f):   # 30 frames, static slump with a faint settle
    q = 0.4 * math.sin(2 * math.pi * f / 30)
    return dict(
        Chassis=dict(loc=(0, 0, -0.015), rot=(0, 3, 0)),
        Turret=dict(rot=(10 + q * 0.3, 0, -8)),
        Head=dict(rot=(28 + q, 0, 12)),
        SlingUpper=dict(rot=(72, 0, 0)),
        SlingFore=dict(rot=(35 + q, 0, 0)),
        Scoop=dict(rot=(25, 0, 0)),
        ArmL=dict(rot=(-18, 0, 0)),
        Claw=dict(rot=(25, 0, 0)),
    ), 1.0, 0.0


CLIPS = [  # name, frames, fn, loop
    ("Flinger_Idle", 90, pose_idle, True),
    ("Flinger_Roll", 60, pose_roll, True),
    ("Flinger_Windup", 30, pose_windup, False),
    ("Flinger_Throw", 29, pose_throw, False),
    ("Flinger_Reload", 51, pose_reload, False),
    ("Flinger_Disabled", 30, pose_disabled, True),
]
ORDER = BONE_NAMES  # parents are always listed before children

ob.hide_viewport = True   # no skinning while posing: the depsgraph skips the mesh
rig.animation_data_create()
actions = []
for name, frames, fn, loop in CLIPS:
    act = bpy.data.actions.new(name); act.use_fake_user = True
    rig.animation_data.action = act
    actions.append(act)
    last = frames if not loop else frames - 1   # a loop's last frame is the first one again
    for f in range(0, last + 1):
        sc.frame_set(f)
        for pb in PB:
            pb.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()
        pose, rubble, _ = fn(f)
        for bn in ORDER:
            spec = pose.get(bn)
            pb = PB[bn]
            if spec:
                rx, ry, rz = spec.get("rot", (0, 0, 0))
                loc = V(spec.get("loc", (0, 0, 0))) * EXPORT_SCALE   # the export scales the rig by this, so offsets are keyed pre-scaled
                h = pb.head.copy()
                R = (Matrix.Rotation(math.radians(rz), 4, "Z") @ Matrix.Rotation(math.radians(ry), 4, "Y")
                     @ Matrix.Rotation(math.radians(rx), 4, "X"))
                pb.matrix = Matrix.Translation(loc) @ Matrix.Translation(h) @ R @ Matrix.Translation(-h) @ pb.matrix
                bpy.context.view_layer.update()
            if bn == "Rubble":
                pb.scale = (rubble, rubble, rubble)
                if name == "Flinger_Throw":   # the hand's path, for the sim's release point (px: forward is -y, up is z, scaled as exported)
                    hp = rig.matrix_world @ pb.head
                    print(f"FLINGER_HAND frame={f} forward_px={-hp.y * EXPORT_SCALE * 100:.1f} up_px={hp.z * EXPORT_SCALE * 100:.1f}")
        for pb in PB:
            pb.keyframe_insert("location", frame=f)
            pb.keyframe_insert("rotation_quaternion", frame=f)
            pb.keyframe_insert("scale", frame=f)
    act.frame_range = (0, last)
    if loop:
        act.frame_range = (0, frames)
        for pb in PB:   # close the loop: the last key repeats the first
            sc.frame_set(0)
            pb.keyframe_insert("location", frame=frames)
            pb.keyframe_insert("rotation_quaternion", frame=frames)
            pb.keyframe_insert("scale", frame=frames)
    print(f"FLINGER_ANIM {name}: frames={frames} len={frames / FPS:.3f}s loop={loop}")
ob.hide_viewport = False
rig.animation_data.action = actions[0]
sc.frame_set(0)
anim_blend = os.path.join(ROOT, "Art", "Blender", "CorruptedRobot_Flinger.blend")
bpy.ops.wm.save_as_mainfile(filepath=anim_blend)

# ---------------------------------------------------------------- export (front onto Unity -Z, scaled to game size)
flip = Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Scale(EXPORT_SCALE, 4)
me.transform(flip)
arm.transform(flip)
rig.animation_data.action = None
for pb in PB:
    pb.rotation_quaternion = Quaternion(); pb.location = Vector(); pb.scale = (1, 1, 1)
bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True); rig.select_set(True)
bpy.context.view_layer.objects.active = rig
fbx = os.path.join(ROOT, "Assets", "Art", "Models", "CorruptedRobot_Flinger.fbx")
bpy.ops.export_scene.fbx(
    filepath=fbx, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=False,
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
)
d = ob.dimensions
print(f"FLINGER_EXPORT verts={len(me.vertices)} tris={tris} dims=({d.x:.3f},{d.y:.3f},{d.z:.3f}) bones={len(BONE_NAMES)}")
print(f"FLINGER_EXPORT materials={','.join(m.name for m in me.materials)} texture={tex_path}")
print(f"FLINGER_EXPORT wrote {fbx}")
