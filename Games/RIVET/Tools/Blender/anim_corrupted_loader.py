"""Animates the Corrupted Robot Loader and exports it, with its clips, to Unity. Run after build_corrupted_loader.py:
  blender --background --factory-startup --python Tools/Blender/anim_corrupted_loader.py -- <project_root>

Reads  Art/Blender/CorruptedRobot_Loader.blend        (the rigged, unanimated model)
Writes Art/Blender/CorruptedRobot_Loader_Anim.blend   (model + actions)
       Assets/Art/Models/CorruptedRobot_Loader.fbx    (replaces the static export: same mesh, rig and materials, plus clips)

Clips (30 fps, keyed every frame, root in place: the Root bone never moves, so game code owns all motion):
  Loader_Wander  loop    heavy limping shamble. Feet are planted for game speed WALK_SPEED (u/s) along the model's
                         forward (Unity -Z before the game turns it): each stance foot slides back at exactly that
                         speed, so moving the object at WALK_SPEED keeps the feet still on the floor.
  Loader_Idle    loop    servo sway and a head drifting as if searching, with one twitch
  Loader_Sense   once    head snaps up, body leans in toward the energy (the game flares CorruptedRobot_Sensor itself)
  Loader_Attack  once    two-arm overhead smash onto the floor in front, then recovers to the rest pose
  Loader_Spin    loop    (Mega Loader) arms flung straight out, hunched; the game spins the model about its vertical axis
  Loader_Recal   loop    (Mega Loader) the pause at the screen edge: head lolling, arms slack, servo stutter

Poses are written as rotations about armature-space axes, relative to the parent (see rel()), so they read the same
whatever the bones' rolls are. Legs are posed by an analytic two-bone IK that keeps the knees bending forward.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
src = os.path.join(root, "Art", "Blender", "CorruptedRobot_Loader.blend")
dst = os.path.join(root, "Art", "Blender", "CorruptedRobot_Loader_Anim.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "CorruptedRobot_Loader.fbx")
bpy.ops.wm.open_mainfile(filepath=src)
sc = bpy.context.scene
FPS = 30
sc.render.fps = FPS
rig = bpy.data.objects["CorruptedRobot_Loader_Rig"]
mesh = bpy.data.objects["CorruptedRobot_Loader"]
B = rig.data.bones
PB = rig.pose.bones
for pb in PB:
    pb.rotation_mode = "QUATERNION"

WALK_SPEED = 0.30          # u/s (30 game px/s)
WALK_T = 1.6               # s per cycle (two steps)

I3 = Matrix.Identity(3)


def R(axis, deg):
    return Matrix.Rotation(math.radians(deg), 3, axis)


def rot(x=0.0, y=0.0, z=0.0):
    """Armature-frame rotation. x > 0 pitches the top of a bone toward the camera (-Y, forward); y > 0 rolls its top
    toward +X (the robot's left); z > 0 turns its front (-Y) toward +X."""
    return R("Z", z) @ R("Y", y) @ R("X", x)


def head(n):
    return B[n].head_local.copy()


def tail(n):
    return B[n].tail_local.copy()


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def ease_in(t):
    t = max(0.0, min(1.0, t))
    return t * t * t


def bump(t, a, b):
    """0 outside [a, b], a smooth 0 -> 1 -> 0 hump inside."""
    if t <= a or t >= b:
        return 0.0
    return math.sin(math.pi * (t - a) / (b - a)) ** 2


def rot_between(a, b):
    return a.normalized().rotation_difference(b.normalized()).to_matrix()


def ik_knee(H, A, L1, L2, bend):
    d = A - H
    dist = d.length
    reach = (L1 + L2) * 0.999
    clamped = 0.0
    if dist > reach:
        clamped = dist - reach
        A = H + d.normalized() * reach
        d = A - H
        dist = reach
    a = (L1 * L1 - L2 * L2 + dist * dist) / (2 * dist)
    h = math.sqrt(max(0.0, L1 * L1 - a * a))
    dn = d.normalized()
    perp = (bend - dn * bend.dot(dn)).normalized()
    return H + dn * a + perp * h, A, clamped


LEG = {}
for s in "LR":
    LEG[s] = dict(hip=head(f"UpperLeg.{s}"), knee=head(f"LowerLeg.{s}"), ankle=head(f"Foot.{s}"))
    LEG[s]["L1"] = (LEG[s]["knee"] - LEG[s]["hip"]).length
    LEG[s]["L2"] = (LEG[s]["ankle"] - LEG[s]["knee"]).length
HIPS0 = head("Hips")
HT = tail("Hand.R")
CLAW_Z = HT.z - 0.008       # Hand.R's tail target: puts the lowest claw ~1 cm off the floor (measured below)
MAX_CLAMP = [0.0]


def solve_pose(P):
    """P: dict with 'hips_loc' (Vector, armature space), 'hips' (3x3), per-bone relative rotations for the upper body
    and arms, and 'feet': {side: (ankle target Vector, foot world rotation 3x3)}. Returns {bone: (loc, quat)}."""
    out = {}
    Dh = P.get("hips", I3)
    hl = P.get("hips_loc", Vector())
    out["Hips"] = (hl, Dh)
    for name, rel in P.get("rel", {}).items():
        out[name] = (None, rel)
    HT = tail("Hand.R")
    if "arm_ik" in P:   # right arm: two-bone IK so the dragging claws ride just above the floor
        rel = P["rel"]
        Dsp = Dh @ rel.get("Spine", I3)
        Dc = Dsp @ rel.get("Chest", I3)
        Dsh = Dc @ rel.get("Shoulder.R", I3)
        Ps = HIPS0 + hl + Dh @ (head("Spine") - HIPS0)
        Pc = Ps + Dsp @ (head("Chest") - head("Spine"))
        Psh = Pc + Dc @ (head("Shoulder.R") - head("Chest"))
        Pu = Psh + Dsh @ (head("UpperArm.R") - head("Shoulder.R"))
        tip, Dhw = P["arm_ik"]
        wrist = tip - Dhw @ (tail("Hand.R") - head("Hand.R"))
        u1r, u2r = head("LowerArm.R") - head("UpperArm.R"), head("Hand.R") - head("LowerArm.R")
        E, W2, cl = ik_knee(Pu, wrist, u1r.length, u2r.length, Vector((-0.2, 1, 0)))
        MAX_CLAMP[0] = max(MAX_CLAMP[0], cl)
        Du = rot_between(Dsh @ u1r, E - Pu) @ Dsh
        Dl = rot_between(Du @ u2r, W2 - E) @ Du
        out["UpperArm.R"] = (None, Dsh.inverted() @ Du)
        out["LowerArm.R"] = (None, Du.inverted() @ Dl)
        out["Hand.R"] = (None, Dl.inverted() @ Dhw)
    for s in "LR":
        g = LEG[s]
        Hj = HIPS0 + hl + Dh @ (g["hip"] - HIPS0)
        A, Df = P["feet"][s]
        K, A2, cl = ik_knee(Hj, A, g["L1"], g["L2"], Vector((0.06 if s == "L" else -0.06, -1, 0)))
        MAX_CLAMP[0] = max(MAX_CLAMP[0], cl)
        u1r, u2r = g["knee"] - g["hip"], g["ankle"] - g["knee"]
        Dt = rot_between(Dh @ u1r, K - Hj) @ Dh
        Ds = rot_between(Dt @ u2r, A2 - K) @ Dt
        out[f"UpperLeg.{s}"] = (None, Dh.inverted() @ Dt)
        out[f"LowerLeg.{s}"] = (None, Dt.inverted() @ Ds)
        out[f"Foot.{s}"] = (None, Ds.inverted() @ Df)
    return out


def apply(sol, frame, prev):
    for name, (loc, D) in sol.items():
        pb = PB[name]
        M = B[name].matrix_local.to_3x3()
        q = (M.inverted() @ D @ M).to_quaternion()
        if name in prev:
            q.make_compatible(prev[name])
        prev[name] = q
        pb.rotation_quaternion = q
        pb.keyframe_insert("rotation_quaternion", frame=frame, group=name)
        if loc is not None:
            pb.location = M.inverted() @ loc
            pb.keyframe_insert("location", frame=frame, group=name)


def rest_feet():
    return {s: (LEG[s]["ankle"].copy(), I3) for s in "LR"}


def make_action(name, frames, pose_fn, loop):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    for pb in PB:   # every bone keyed, so clips never inherit each other's poses in Unity
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    prev = {}
    for f in range(frames + 1):
        P = pose_fn(f / frames, f)
        sol = solve_pose(P)
        for n in B.keys():
            if n not in sol:
                sol[n] = (None, I3)
        apply(sol, f, prev)
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    act.use_cyclic = loop
    return act


# ---------------------------------------------------------------- Loader_Wander
W_FRAMES = round(WALK_T * FPS)
STANCE = {"L": 0.68, "R": 0.60}       # the dragging right leg spends less time planted: a limp
LIFT = {"L": 0.075, "R": 0.03}        # and barely lifts: it shuffles
PHASE = {"L": 0.0, "R": 0.5}


def foot_track(s, p):
    """Ankle offset (y, z) and toe pitch for foot s at cycle phase p. During stance the foot slides back (+Y, the
    model faces -Y) at exactly WALK_SPEED."""
    st = STANCE[s]
    stride = WALK_SPEED * WALK_T * st
    if p < st:
        return -stride / 2 + stride * p / st, 0.0, 0.0
    q = (p - st) / (1 - st)
    y = stride / 2 - stride * ease(q)
    z = LIFT[s] * math.sin(math.pi * q) ** 1.2
    toe = -14 * math.sin(math.pi * q) if s == "L" else 6 * math.sin(math.pi * q)   # right toe drags, tipped down
    return y, z, toe


def wander(ph, f):
    w = 2 * math.pi * ph
    feet = {}
    for s in "LR":
        p = (ph + PHASE[s]) % 1.0
        y, z, toe = foot_track(s, p)
        a = LEG[s]["ankle"]
        feet[s] = (Vector((a.x, a.y + y, a.z + z)), rot(x=toe))
    dip = 0.5 + 0.5 * math.cos(4 * math.pi * (ph - 0.07))           # heavy landing after each foot plants
    lurch = bump((ph - 0.5) % 1.0, 0.0, 0.3)                        # the bad (right) leg buckles more
    hips_loc = Vector((0.012 * math.sin(w), 0, -0.07 - 0.022 * dip - 0.018 * lurch))
    hips = rot(x=2, y=5 * math.sin(w), z=-5 * math.cos(w))
    rel = {
        "Spine": rot(x=2 + 2 * dip, y=-2 * math.sin(w), z=3 * math.cos(w)),
        "Chest": rot(x=3 + 3 * dip + 3 * lurch, y=-3 - 3 * math.sin(w) - 4 * lurch, z=3 * math.cos(w)),
        "Neck": rot(x=-2 * dip, y=2 * math.sin(w - 0.8)),
        "Head": rot(x=-4 + 4 * math.cos(4 * math.pi * (ph - 0.2)), y=4 * math.sin(w - 1.2), z=9 * math.sin(w - 1.0)),
        "Shoulder.L": rot(y=-3 * math.sin(w)),
        "Shoulder.R": rot(y=-3 * math.sin(w) - 2 * lurch),
        "UpperArm.L": rot(x=13 * math.cos(w), y=-3),
        "LowerArm.L": rot(x=-12 - 8 * math.sin(w + 0.6)),
        "Hand.L": rot(x=8 * math.sin(w + 1.2)),
        # the right arm hangs and drags: it barely swings, and the claws trail behind the hand
        "UpperArm.R": rot(x=-6 - 5 * math.cos(w), y=2),
        "LowerArm.R": rot(x=-14 - 3 * math.cos(w)),
        "Hand.R": rot(x=10 + 10 * math.sin(w)),
    }
    yank = bump((ph - 0.55) % 1.0, 0.0, 0.25)                         # the claws catch, then get yanked along
    tip = Vector((HT.x - 0.01 * math.sin(w), HT.y + 0.05 * math.sin(w - 0.6) - 0.04 * yank, CLAW_Z + 0.035 * yank))
    return dict(hips_loc=hips_loc, hips=hips, rel=rel, feet=feet, arm_ik=(tip, rot(x=-8 + 18 * math.sin(w - 0.6))))


# ---------------------------------------------------------------- Loader_Idle
I_FRAMES = 4 * FPS


def idle(ph, f):
    w = 2 * math.pi * ph
    tw = bump(ph, 0.60, 0.68)                                       # one twitch per loop
    rel = {
        "Spine": rot(x=1.5 * math.sin(w), y=-2),
        "Chest": rot(x=2 + 1.5 * math.sin(2 * w), y=-2 + 2 * math.sin(w)),
        "Neck": rot(z=6 * math.sin(w - 0.4)),
        "Head": rot(x=-3 + 5 * math.sin(2 * w + 0.5) + 6 * tw, y=3 * math.sin(w) - 12 * tw,
                    z=16 * math.sin(w) + 6 * math.sin(3 * w + 1.0) + 10 * tw),
        "UpperArm.L": rot(x=3 * math.sin(w + 0.5)),
        "LowerArm.L": rot(x=-6 - 3 * math.sin(w + 1.0)),
        "Hand.L": rot(x=6 * tw),
        "UpperArm.R": rot(x=-4 + 2 * math.sin(w + 1.5)),
        "LowerArm.R": rot(x=-10),
        "Hand.R": rot(x=4 * math.sin(2 * w)),
        "Shoulder.R": rot(y=4 * tw),
    }
    tip = Vector((HT.x, HT.y + 0.02 * math.sin(w), CLAW_Z + 0.01 + 0.01 * math.sin(2 * w)))
    return dict(hips_loc=Vector((0, 0, -0.03 + 0.008 * math.sin(2 * w))), hips=rot(y=1.5 * math.sin(w)), rel=rel, feet=rest_feet(),
                arm_ik=(tip, rot(x=4 * math.sin(2 * w))))


# ---------------------------------------------------------------- Loader_Sense
S_FRAMES = round(1.2 * FPS)


def sense(ph, f):
    t = ph * S_FRAMES / FPS                                         # seconds
    snap = ease(t / 0.12)                                           # head snaps in ~4 frames
    lean = ease((t - 0.12) / 0.5)                                   # then the body leans in
    jitter = math.sin(t * 60) * bump(t, 0.1, 0.45) * 2.5            # servo shudder on the snap
    rel = {
        "Spine": rot(x=6 * lean),
        "Chest": rot(x=10 * lean, y=-2),
        "Neck": rot(x=-8 * snap),
        "Head": rot(x=-20 * snap + 6 * lean + jitter, y=6 * snap - 6 * lean, z=jitter),
        "UpperArm.L": rot(x=-14 * lean, y=-4 * lean),
        "LowerArm.L": rot(x=-22 * lean),
        "Hand.L": rot(x=-15 * lean),
        "UpperArm.R": rot(x=-10 * lean, y=4 * lean),
        "LowerArm.R": rot(x=-18 * lean),
        "Hand.R": rot(x=-12 * lean),
        "Shoulder.L": rot(y=-5 * snap),
        "Shoulder.R": rot(y=5 * snap),
    }
    tip = Vector((HT.x, HT.y - 0.05 * lean, CLAW_Z + 0.06 * lean))      # claws lift and flex toward it
    return dict(hips_loc=Vector((0, -0.02 * lean, -0.05 * lean)), hips=rot(x=3 * lean), rel=rel, feet=rest_feet(),
                arm_ik=(tip, rot(x=-25 * lean)))


# ---------------------------------------------------------------- Loader_Attack
A_FRAMES = round(1.8 * FPS)
A_KEYS = [  # time (s), pose values
    (0.00, dict(arm=0, elbow=0, chest=0, spine=0, head=0, drop=0.0, sh=0, hand=0)),
    (0.55, dict(arm=-168, elbow=-28, chest=-14, spine=-6, head=-14, drop=-0.02, sh=16, hand=-20)),   # wind-up overhead
    (0.68, dict(arm=-172, elbow=-30, chest=-16, spine=-7, head=-16, drop=-0.025, sh=17, hand=-24)),  # hang at the top
    (0.85, dict(arm=-76, elbow=-14, chest=24, spine=8, head=12, drop=-0.08, sh=4, hand=30)),         # SMASH (impact)
    (1.05, dict(arm=-78, elbow=-16, chest=21, spine=7, head=8, drop=-0.07, sh=4, hand=26)),          # rattle on the floor
    (1.80, dict(arm=0, elbow=0, chest=0, spine=0, head=0, drop=0.0, sh=0, hand=0)),                  # recover
]
A_EASE = [ease, ease, ease_in, ease, ease]


def attack(ph, f):
    t = ph * A_FRAMES / FPS
    for i in range(len(A_KEYS) - 1):
        t0, k0 = A_KEYS[i]
        t1, k1 = A_KEYS[i + 1]
        if t <= t1 or i == len(A_KEYS) - 2:
            u = A_EASE[i]((t - t0) / (t1 - t0))
            k = {n: k0[n] + (k1[n] - k0[n]) * u for n in k0}
            break
    shake = math.sin(t * 70) * bump(t, 0.85, 1.1) * 2.0
    rel = {
        "Spine": rot(x=k["spine"]),
        "Chest": rot(x=k["chest"] + shake),
        "Neck": rot(x=k["head"] * 0.4),
        "Head": rot(x=k["head"] * 0.6 + shake),
        "Shoulder.L": rot(y=-k["sh"]),
        "Shoulder.R": rot(y=k["sh"]),
        "UpperArm.L": rot(x=k["arm"], y=-6 * ease(-k["arm"] / 120)),
        "UpperArm.R": rot(x=k["arm"] * 0.98, y=6 * ease(-k["arm"] / 120)),
        "LowerArm.L": rot(x=k["elbow"]),
        "LowerArm.R": rot(x=k["elbow"]),
        "Hand.L": rot(x=k["hand"]),
        "Hand.R": rot(x=k["hand"]),
    }
    return dict(hips_loc=Vector((0, -0.04 * max(0, k["chest"]) / 30, k["drop"])), hips=rot(x=k["chest"] * 0.15),
                rel=rel, feet=rest_feet())


# ---------------------------------------------------------------- Loader_Spin  (the Mega Loader's spin slash; the game turns the model)
SP_FRAMES = 12


def spin(ph, f):
    """Arms flung straight out to the sides and braced, torso hunched into the spin; the game rotates the whole model about
    its vertical axis (about 3 turns a second) so the claws sweep a disc at shoulder height."""
    w = 2 * math.pi * ph
    rel = {
        "Spine": rot(x=8), "Chest": rot(x=10 + 1.5 * math.sin(2 * w)), "Neck": rot(x=-6), "Head": rot(x=-8),
        "Shoulder.L": rot(y=-6), "Shoulder.R": rot(y=6),
        "UpperArm.L": rot(x=-6, y=-88), "UpperArm.R": rot(x=-6, y=88),
        "LowerArm.L": rot(y=-4), "LowerArm.R": rot(y=4),
        "Hand.L": rot(x=-20), "Hand.R": rot(x=-20),
    }
    return dict(hips_loc=Vector((0, 0, -0.07 + 0.01 * math.sin(2 * w))), hips=rot(x=6), rel=rel, feet=rest_feet())


# ---------------------------------------------------------------- Loader_Recal  (the pause at the screen edge: head lolling, arms slack)
RC_FRAMES = round(2.0 * FPS)


def recal(ph, f):
    w = 2 * math.pi * ph
    jit = math.sin(w * 6) * 2.0 * (0.5 + 0.5 * math.sin(w * 2.5))        # servo stutter while it recalibrates
    rel = {
        "Spine": rot(x=10 + 1.5 * math.sin(w)), "Chest": rot(x=14 + jit * 0.4), "Neck": rot(x=10, z=10 * math.sin(w)),
        "Head": rot(x=26 + 4 * math.sin(2 * w), z=26 * math.sin(w) + jit),
        "UpperArm.L": rot(x=10, y=-10 + 4 * math.sin(w)), "UpperArm.R": rot(x=10, y=10 - 4 * math.sin(w + 1)),
        "LowerArm.L": rot(x=-16), "LowerArm.R": rot(x=-16), "Hand.L": rot(x=18), "Hand.R": rot(x=18),
    }
    return dict(hips_loc=Vector((0, -0.02, -0.08 + 0.006 * math.sin(2 * w))), hips=rot(x=6 + jit * 0.3), rel=rel, feet=rest_feet())


CLIPS = [
    ("Loader_Wander", W_FRAMES, wander, True),
    ("Loader_Idle", I_FRAMES, idle, True),
    ("Loader_Sense", S_FRAMES, sense, False),
    ("Loader_Attack", A_FRAMES, attack, False),
    ("Loader_Spin", SP_FRAMES, spin, True),
    ("Loader_Recal", RC_FRAMES, recal, True),
]
actions = [make_action(n, fr, fn, lp) for n, fr, fn, lp in CLIPS]

# ---------------------------------------------------------------- checks: foot slide and floor clearance
report = []
dg = bpy.context.evaluated_depsgraph_get()
hand_groups = {mesh.vertex_groups[n].index for n in ("Hand.R", "Hand.L")}
hand_verts = [v.index for v in mesh.data.vertices if any(g.group in hand_groups for g in v.groups)]
for act, (name, frames, fn, loop) in zip(actions, CLIPS):
    rig.animation_data.action = act
    slide = 0.0
    lowest = 9.0
    track = {s: [] for s in "LR"}
    for f in range(frames + 1):
        sc.frame_set(f)
        for s in "LR":
            p = (rig.matrix_world @ PB[f"Foot.{s}"].head)
            track[s].append(p)
        if f % 3 == 0:
            ev = mesh.evaluated_get(dg)
            me = ev.to_mesh()
            lowest = min(lowest, min(me.vertices[i].co.z for i in hand_verts))
            ev.to_mesh_clear()
    for s in "LR":
        for f in range(frames):
            if name == "Loader_Wander":
                p = ((f / frames) + PHASE[s]) % 1.0
                p2 = (((f + 1) / frames) + PHASE[s]) % 1.0
                if p < STANCE[s] and p2 < STANCE[s] and p2 > p:
                    v = (track[s][f + 1].y - track[s][f].y) * FPS
                    slide = max(slide, abs(v - WALK_SPEED) / FPS)          # metres per frame off the floor speed
            else:
                slide = max(slide, (track[s][f + 1] - track[s][0]).length)
    loop_err = max((track[s][0] - track[s][-1]).length for s in "LR") if loop else 0.0
    report.append(f"{name}: frames={frames} len={frames / FPS:.2f}s loop={loop} foot_slide_max={slide * 1000:.2f}mm "
                  f"loop_seam={loop_err * 1000:.2f}mm lowest_claw_z={lowest:.3f}")
rig.animation_data.action = actions[1]
sc.frame_set(0)
bpy.ops.wm.save_as_mainfile(filepath=dst)

# ---------------------------------------------------------------- export (front onto Unity -Z, as the other scripts)
flip = Matrix.Rotation(math.pi, 4, "Z")
mesh.data.transform(flip)
rig.data.transform(flip)
rig.animation_data.action = None
for pb in PB:
    pb.rotation_quaternion = Quaternion()
    pb.location = Vector()
bpy.ops.object.select_all(action="DESELECT")
mesh.select_set(True)
rig.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=fbx_path, use_selection=True, object_types={"ARMATURE", "MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=False,
    add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X", use_armature_deform_only=True,
    bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
    bake_anim_force_startend_keying=True, bake_anim_step=1.0, bake_anim_simplify_factor=0.0,
)
for r in report:
    print("LOADER_ANIM", r)
print(f"LOADER_ANIM ik_clamp_max={MAX_CLAMP[0] * 1000:.2f}mm walk_speed={WALK_SPEED} u/s")
print(f"LOADER_ANIM wrote {fbx_path}")
