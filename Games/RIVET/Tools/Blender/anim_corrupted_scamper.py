"""Animates the Corrupted Robot Scamper and exports it, with its clips, to Unity. Run after build_corrupted_scamper.py:
  blender --background --factory-startup --python Tools/Blender/anim_corrupted_scamper.py -- <project_root>

Reads  Art/Blender/CorruptedRobot_Scamper.blend        (the rigged, unanimated model)
Writes Art/Blender/CorruptedRobot_Scamper_Anim.blend   (model + actions)
       Assets/Art/Models/CorruptedRobot_Scamper.fbx    (replaces the static export: same mesh, rig and materials, plus clips)

The Cable.L.01-07 / Cable.R.01-07 and CableTip.L/R bones are never keyed (the FBX bake writes them at rest); the game
drives them as a spring chain.

Clips (30 fps, keyed every frame, root in place: the Root bone never moves, so game code owns all motion; travel is
along the model's forward, Unity -Z before the game turns it):
  Scamper_Run     loop 0.5 s   scampering sprint. The stance foot's toe claws slide back at exactly RUN_SPEED (1.5 u/s,
                               150 game px/s), so moving the object at that speed keeps them still on the floor. Feet
                               push off on tiptoe (digitigrade), arms flail opposite the legs, flight phase between steps.
  Scamper_Idle    loop 2 s     hunched, twitchy: the head snaps between poses, the claws tick, a shoulder jerks
  Scamper_Leap    once 0.4 s   crouch (deepest 0.15 s), spring (feet leave at ~0.22 s), stretched out with arms reaching
  Scamper_Cling   loop 0.6 s   curled forward, the two arms take turns hooking up and over and raking down at something
                               round just in front of and below the chest (Rivet), legs kicking. Feet are free (not on
                               the floor): the game places it on top of Rivet.
  Scamper_Tumble  once 0.6 s   knocked over backwards, lands flat on its back at 0.33 s, bounces, limbs splay; the last
                               frame is the rest pose to hold. Lowest point kept on the floor (z = 0) from the landing on.
  Scamper_Flung   loop 0.4 s   airborne, body arched back, arms and legs flailing in big fast arcs (the game moves and
                               spins it)

Poses are rotations about armature-space axes, relative to the parent (see rot()), as in anim_corrupted_loader.py.
Legs on the floor are posed by an analytic two-bone IK (hip -> hock) with the foot pivoting about its toe claws, so
the digitigrade foot can push off on tiptoe without the toes going through the floor.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
src = os.path.join(root, "Art", "Blender", "CorruptedRobot_Scamper.blend")
dst = os.path.join(root, "Art", "Blender", "CorruptedRobot_Scamper_Anim.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "CorruptedRobot_Scamper.fbx")
bpy.ops.wm.open_mainfile(filepath=src)
sc = bpy.context.scene
FPS = 30
sc.render.fps = FPS
rig = bpy.data.objects["CorruptedRobot_Scamper_Rig"]
mesh = bpy.data.objects["CorruptedRobot_Scamper"]
B = rig.data.bones
PB = rig.pose.bones
for pb in PB:
    pb.rotation_mode = "QUATERNION"

RUN_SPEED = 1.5            # u/s (150 game px/s)
RUN_T = 0.5                # s per cycle (two steps)

I3 = Matrix.Identity(3)


def R(axis, deg):
    return Matrix.Rotation(math.radians(deg), 3, axis)


def rot(x=0.0, y=0.0, z=0.0):
    """Armature-frame rotation. x > 0 pitches the top of a bone toward the camera (-Y, forward), so a hanging limb
    swings back; y > 0 rolls its top toward +X (a hanging limb's end swings toward -X); z > 0 turns its front toward +X."""
    return R("Z", z) @ R("Y", y) @ R("X", x)


def head(n):
    return B[n].head_local.copy()


def tail(n):
    return B[n].tail_local.copy()


def ease(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def bump(t, a, b):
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
    LEG[s] = dict(hip=head(f"UpperLeg.{s}"), knee=head(f"LowerLeg.{s}"), ankle=head(f"Foot.{s}"), toe=tail(f"Foot.{s}"))
    LEG[s]["L1"] = (LEG[s]["knee"] - LEG[s]["hip"]).length
    LEG[s]["L2"] = (LEG[s]["ankle"] - LEG[s]["knee"]).length
HIPS0 = head("Hips")
MAX_CLAMP = {}
CUR = [""]


def solve_pose(P):
    """P: 'hips_loc' (Vector, armature space), 'hips' (3x3), 'rel' {bone: 3x3 relative rotation} and optionally
    'feet': {side: (toe pivot target Vector, foot rotation 3x3)} for IK legs (otherwise legs come from 'rel')."""
    out = {}
    Dh = P.get("hips", I3)
    hl = P.get("hips_loc", Vector())
    out["Hips"] = (hl, Dh)
    for name, rel in P.get("rel", {}).items():
        out[name] = (None, rel)
    if "feet" in P:
        for s in "LR":
            g = LEG[s]
            Hj = HIPS0 + hl + Dh @ (g["hip"] - HIPS0)
            T, Df = P["feet"][s]
            A = T + Df @ (g["ankle"] - g["toe"])
            K, A2, cl = ik_knee(Hj, A, g["L1"], g["L2"], Vector((0.05 if s == "L" else -0.05, -1, 0)))
            MAX_CLAMP[CUR[0]] = max(MAX_CLAMP.get(CUR[0], 0.0), cl)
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
    return {s: (LEG[s]["toe"].copy(), I3) for s in "LR"}


# The head cords (concept v0.5; point attribute "cord" = 1) are left out of the floor checks: the
# game swings them with a spring chain and keeps them off the ground, so the clips (which never key the Cable bones)
# are posed exactly as before the cords existed.
_cord = mesh.data.attributes.get("cord")
BODY_VERTS = [i for i in range(len(mesh.data.vertices)) if not (_cord and _cord.data[i].value)]


def lowest_z():
    dg = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(dg)
    me = ev.to_mesh()
    z = min(me.vertices[i].co.z for i in BODY_VERTS)
    ev.to_mesh_clear()
    return z


def make_action(name, frames, pose_fn, loop, ground=None):
    """ground(t) -> None (leave), ('min', 0) keep the lowest vertex at or above the floor, or ('set', z) put it at z."""
    CUR[0] = name
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    for pb in PB:
        pb.rotation_quaternion = Quaternion()
        pb.location = Vector()
    prev = {}
    for f in range(frames + 1):
        t = f / FPS
        P = pose_fn(f / frames, t)
        sol = solve_pose(P)
        for n in B.keys():
            if n not in sol:
                sol[n] = (None, I3)
        apply(sol, f, prev)
        g = ground(t) if ground else None
        if g:
            sc.frame_set(f)
            z = lowest_z()
            mode, target = g
            dz = (target - z) if mode == "set" or z < target else 0.0
            if abs(dz) > 1e-6:
                loc, D = sol["Hips"]
                sol["Hips"] = (loc + Vector((0, 0, dz)), D)
                M = B["Hips"].matrix_local.to_3x3()
                PB["Hips"].location = M.inverted() @ sol["Hips"][0]
                PB["Hips"].keyframe_insert("location", frame=f, group="Hips")
    act.use_frame_range = True
    act.frame_start, act.frame_end = 0, frames
    act.use_cyclic = loop
    return act


# ---------------------------------------------------------------- Scamper_Run
RUN_FRAMES = round(RUN_T * FPS)
STANCE = 0.34
LIFT = 0.055
PHASE = {"L": 0.0, "R": 0.5}


def foot_track(p):
    """Toe offset (y, z) and foot pitch at cycle phase p. In stance the toe claws slide back (+Y, the model faces -Y)
    at exactly RUN_SPEED and the heel rises for push-off; in swing the foot whips forward with the toes hanging."""
    stride = RUN_SPEED * RUN_T * STANCE
    if p < STANCE:
        u = p / STANCE
        return -stride / 2 + stride * u, 0.0, 30 * ease((u - 0.5) / 0.5)
    q = (p - STANCE) / (1 - STANCE)
    y = stride / 2 - stride * ease(q)
    z = LIFT * math.sin(math.pi * q) ** 0.9
    pitch = (30 * (1 - q) + 22 * math.sin(math.pi * q)) * (1 - ease((q - 0.7) / 0.3))
    return y, z, pitch


def run(ph, t):
    w = 2 * math.pi * ph
    feet = {}
    for s in "LR":
        y, z, pitch = foot_track((ph + PHASE[s]) % 1.0)
        T = LEG[s]["toe"]
        feet[s] = (Vector((T.x, T.y + y, T.z + z)), rot(x=pitch))
    dip = math.cos(4 * math.pi * (ph - 0.17))                        # lowest mid-stance, highest in flight
    hips_loc = Vector((0.004 * math.sin(w), 0, -0.022 - 0.012 * dip))
    hips = rot(x=12, y=4 * math.sin(w), z=-7 * math.cos(w))
    rel = {
        "Spine": rot(x=6, z=4 * math.cos(w)),
        "Chest": rot(x=5 + 3 * dip, y=-3 * math.sin(w), z=5 * math.cos(w)),
        "Neck": rot(x=-8),
        "Head": rot(x=-14 - 4 * dip, z=-6 * math.cos(w), y=3 * math.sin(2 * w)),
    }
    for s, sg in (("L", 1), ("R", -1)):
        rel[f"UpperArm.{s}"] = rot(x=-12 + sg * 42 * math.cos(w), y=-sg * 10)
        rel[f"LowerArm.{s}"] = rot(x=-40 - sg * 20 * math.sin(w))
        rel[f"Hand.{s}"] = rot(x=-10 + sg * 15 * math.sin(w + 0.5))
        rel[f"Claw.{s}"] = rot(x=-12 + 18 * math.sin(2 * w + (0 if sg > 0 else 1.5)))
        rel[f"Thumb.{s}"] = rot(x=10 - 15 * math.sin(2 * w + (0 if sg > 0 else 1.5)))
    return dict(hips_loc=hips_loc, hips=hips, rel=rel, feet=feet)


# ---------------------------------------------------------------- Scamper_Idle
IDLE_FRAMES = 2 * FPS
HEAD_KEYS = [  # time (s), (pitch x, roll y, yaw z): the head holds, then snaps to the next in 0.05 s
    (0.00, (0, 0, 0)), (0.22, (-4, 4, 18)), (0.50, (6, -6, -14)), (0.62, (-10, -6, -14)), (0.95, (12, 10, 6)),
    (1.30, (-6, 0, 24)), (1.42, (-6, 0, -8)), (1.78, (0, 0, 0)),
]


def snap_track(keys, t, dur=0.05):
    val = keys[0][1]
    for i, (kt, kv) in enumerate(keys):
        if t >= kt and i > 0:
            u = ease((t - kt) / dur)
            pv = keys[i - 1][1]
            val = tuple(a + (b - a) * u for a, b in zip(pv, kv))
    return val


def idle(ph, t):
    w = 2 * math.pi * ph
    hx, hy, hz = snap_track(HEAD_KEYS, t)
    jit = 1.5 * math.sin(t * 90) * (bump(t, 0.22, 0.32) + bump(t, 0.50, 0.58) + bump(t, 1.30, 1.40))
    gl = bump(t, 0.33, 0.45) + bump(t, 0.47, 0.57)                   # left claws tick twice
    gr = bump(t, 1.02, 1.12) + 0.7 * bump(t, 1.55, 1.68)             # right claws later
    shr = bump(t, 1.02, 1.14)                                       # right shoulder jerks with them
    rel = {
        "Spine": rot(x=2 * math.sin(w)),
        "Chest": rot(x=2 + 1.5 * math.sin(2 * w), y=2 * shr),
        "Neck": rot(x=hx * 0.3, z=hz * 0.3),
        "Head": rot(x=hx * 0.7 + jit, y=hy, z=hz * 0.7 + jit),
        "UpperArm.L": rot(x=-4 + 3 * math.sin(w + 0.4) - 6 * gl, y=-3),
        "LowerArm.L": rot(x=-8 - 4 * math.sin(w + 1.0) - 10 * gl),
        "Hand.L": rot(x=-8 * gl),
        "Claw.L": rot(x=30 * gl - 6),
        "Thumb.L": rot(x=-24 * gl + 4),
        "Shoulder.R": rot(y=-6 * shr),
        "UpperArm.R": rot(x=-4 + 3 * math.sin(w + 2.0) - 12 * shr, y=3),
        "LowerArm.R": rot(x=-8 - 4 * math.sin(w + 2.5) - 8 * gr),
        "Hand.R": rot(x=-6 * gr),
        "Claw.R": rot(x=30 * gr - 6),
        "Thumb.R": rot(x=-24 * gr + 4),
    }
    return dict(hips_loc=Vector((0, 0, -0.008 + 0.003 * math.sin(2 * w))), hips=rot(x=3, y=1.5 * math.sin(w)), rel=rel,
                feet=rest_feet())


# ---------------------------------------------------------------- Scamper_Leap
LEAP_FRAMES = round(0.4 * FPS)


def leap(ph, t):
    c = ease(t / 0.15) * (1 - ease((t - 0.15) / 0.08))            # crouch: deepest at 0.15 s
    sp = ease((t - 0.15) / 0.13)                                    # spring: full stretch by 0.28 s
    air = ease((t - 0.22) / 0.12)                                   # feet leave the floor from 0.22 s
    rel = {
        "Spine": rot(x=10 * c - 6 * sp),
        "Chest": rot(x=8 * c - 6 * sp),
        "Neck": rot(x=-6 * c - 6 * sp),
        "Head": rot(x=-10 * c - 18 * sp),
    }
    for s, sg in (("L", 1), ("R", -1)):
        rel[f"UpperArm.{s}"] = rot(x=55 * c * (1 - sp) - 125 * sp, y=-sg * 12 * sp)
        rel[f"LowerArm.{s}"] = rot(x=-15 * c - 22 * sp)
        rel[f"Hand.{s}"] = rot(x=-10 * sp)
        rel[f"Claw.{s}"] = rot(x=-35 * sp)
        rel[f"Thumb.{s}"] = rot(x=30 * sp)
    feet = {}
    for s in "LR":
        T = LEG[s]["toe"]
        feet[s] = (Vector((T.x, T.y + 0.06 * air, T.z + 0.03 * air)), rot(x=35 * sp + 25 * air))
    return dict(hips_loc=Vector((0, -0.015 * sp, -0.05 * c + 0.03 * sp)), hips=rot(x=18 * c + 32 * sp), rel=rel, feet=feet)


# ---------------------------------------------------------------- Scamper_Cling
CLING_FRAMES = round(0.6 * FPS)
CURL = 25 + 12 + 10                                                 # hips + spine + chest pitch: the chest's world lean


def cling(ph, t):
    w = 2 * math.pi * ph
    rel = {
        "Spine": rot(x=12),
        "Chest": rot(x=10 + 4 * math.sin(2 * w)),
        "Neck": rot(x=-10),
        "Head": rot(x=-8 + 6 * math.sin(2 * w + 1), z=8 * math.sin(w)),
    }
    for s, sg, off in (("L", 1, 0.0), ("R", -1, 0.5)):
        pa = (ph + off) % 1.0
        if pa < 0.45:                                               # rake: hook in high and drag down and back
            u = ease(pa / 0.45)
            ang = -75 + 85 * u
            elbow = -18 + 8 * u
            grip = 1.0
        else:                                                       # recover: tuck the elbow and swing back up and over
            q = (pa - 0.45) / 0.55
            ang = 10 - 85 * ease(q)
            elbow = -10 - 70 * math.sin(math.pi * q) - 8 * ease(q)
            grip = 1 - 2 * math.sin(math.pi * min(1.0, q * 1.2)) if q < 0.83 else -1 + 2 * ease((q - 0.83) / 0.17)
        rel[f"Shoulder.{s}"] = rot(y=sg * 4 * math.sin(2 * math.pi * pa))
        rel[f"UpperArm.{s}"] = rot(x=ang - CURL, z=-sg * 12)
        rel[f"LowerArm.{s}"] = rot(x=elbow)
        rel[f"Hand.{s}"] = rot(x=-15 + 10 * grip)
        rel[f"Claw.{s}"] = rot(x=8 + 28 * grip)
        rel[f"Thumb.{s}"] = rot(x=-6 - 24 * grip)
    for s, sg, off in (("L", 1, 0.0), ("R", -1, math.pi)):          # alternating kicks
        rel[f"UpperLeg.{s}"] = rot(x=-10 + 32 * math.sin(w + off), y=-sg * 6)
        rel[f"LowerLeg.{s}"] = rot(x=25 + 35 * math.sin(w + off + 1.2))
        rel[f"Foot.{s}"] = rot(x=15 + 20 * math.sin(w + off + 2.2))
    return dict(hips_loc=Vector((0, 0, -0.02 + 0.006 * math.sin(2 * w))), hips=rot(x=25, y=3 * math.sin(w)), rel=rel)


# ---------------------------------------------------------------- Scamper_Tumble
TUMBLE_FRAMES = round(0.6 * FPS)
T_LAND = 0.33


def tumble(ph, t):
    hit = bump(t, 0.0, 0.3)                                         # the blow: head and arms snap back and up
    f = ease((t - 0.03) / (T_LAND - 0.03))                          # falls backwards
    sp = ease((t - 0.28) / 0.3)                                     # limbs splay after landing
    rel = {
        "Spine": rot(x=-14 * f),
        "Chest": rot(x=-16 * f - 6 * hit),
        "Neck": rot(x=-10 * hit),
        "Head": rot(x=-25 * hit + 12 * sp, z=22 * sp, y=6 * sp),
    }
    for s, sg in (("L", 1), ("R", -1)):
        rel[f"Shoulder.{s}"] = rot(y=-sg * 8 * sp)
        rel[f"UpperArm.{s}"] = rot(x=-110 * hit * (1 - sp) - 25 * sp, y=-sg * (20 * hit + 70 * sp))
        rel[f"LowerArm.{s}"] = rot(x=-30 * hit - 35 * sp)
        rel[f"Hand.{s}"] = rot(x=-15 * sp)
        rel[f"Claw.{s}"] = rot(x=-30 * hit - 15 * sp)
        rel[f"Thumb.{s}"] = rot(x=25 * hit + 12 * sp)
        rel[f"UpperLeg.{s}"] = rot(x=-70 * f + 20 * sp, y=-sg * 28 * sp)
        rel[f"LowerLeg.{s}"] = rot(x=20 * f + 35 * sp)
        rel[f"Foot.{s}"] = rot(x=20 * f + 10 * sp)
    bounce = 0.018 * bump(t, T_LAND, T_LAND + 0.14)
    return dict(hips_loc=Vector((0, 0.06 * f, -0.12 * f + bounce)), hips=rot(x=-86 * f), rel=rel)


def tumble_ground(t):
    if t >= T_LAND:
        return ("set", 0.018 * bump(t, T_LAND, T_LAND + 0.14))
    return ("min", 0.0)


# ---------------------------------------------------------------- Scamper_Flung
FLUNG_FRAMES = round(0.4 * FPS)


def flung(ph, t):
    w = 2 * math.pi * ph
    rel = {
        "Spine": rot(x=-16 + 4 * math.sin(2 * w)),
        "Chest": rot(x=-16 + 5 * math.sin(2 * w + 0.6), z=6 * math.sin(w)),
        "Neck": rot(x=-10),
        "Head": rot(x=-22 + 10 * math.sin(2 * w + 1.2), z=14 * math.sin(w + 0.5), y=8 * math.sin(2 * w)),
    }
    for s, sg, off in (("L", 1, 0.0), ("R", -1, 2.2)):             # windmilling arms, out of step with each other
        rel[f"Shoulder.{s}"] = rot(y=-sg * 6 * math.sin(w + off))
        rel[f"UpperArm.{s}"] = rot(x=-70 + 110 * math.sin(w + off), y=-sg * (45 + 30 * math.cos(w + off)))
        rel[f"LowerArm.{s}"] = rot(x=-40 + 35 * math.sin(w + off + 1.3))
        rel[f"Hand.{s}"] = rot(x=20 * math.sin(2 * w + off))
        rel[f"Claw.{s}"] = rot(x=-10 + 30 * math.sin(2 * w + off + 0.5))
        rel[f"Thumb.{s}"] = rot(x=8 - 25 * math.sin(2 * w + off + 0.5))
    for s, sg, off in (("L", 1, 0.0), ("R", -1, math.pi)):          # bicycling legs
        rel[f"UpperLeg.{s}"] = rot(x=-25 + 55 * math.sin(w + off), y=-sg * (15 + 12 * math.cos(w + off)))
        rel[f"LowerLeg.{s}"] = rot(x=45 + 40 * math.sin(w + off + 1.8))
        rel[f"Foot.{s}"] = rot(x=10 + 30 * math.sin(w + off + 2.6))
    return dict(hips_loc=Vector((0, 0, 0.004 * math.sin(2 * w))), hips=rot(x=-22, y=6 * math.sin(w)), rel=rel)


CLIPS = [
    ("Scamper_Run", RUN_FRAMES, run, True, None),
    ("Scamper_Idle", IDLE_FRAMES, idle, True, None),
    ("Scamper_Leap", LEAP_FRAMES, leap, False, None),
    ("Scamper_Cling", CLING_FRAMES, cling, True, None),
    ("Scamper_Tumble", TUMBLE_FRAMES, tumble, False, tumble_ground),
    ("Scamper_Flung", FLUNG_FRAMES, flung, True, None),
]
actions = [make_action(n, fr, fn, lp, gr) for n, fr, fn, lp, gr in CLIPS]

# ---------------------------------------------------------------- checks: foot slide, floor, loop seams
report = []
for act, (name, frames, fn, loop, gr) in zip(actions, CLIPS):
    rig.animation_data.action = act
    slide = 0.0
    lowest = 9.0
    lowf = 0
    track = {s: [] for s in "LR"}
    for f in range(frames + 1):
        sc.frame_set(f)
        for s in "LR":
            track[s].append(rig.matrix_world @ PB[f"Foot.{s}"].tail)
        z = lowest_z()
        if z < lowest:
            lowest, lowf = z, f
    if name == "Scamper_Run":
        for s in "LR":
            for f in range(frames):
                p = ((f / frames) + PHASE[s]) % 1.0
                p2 = (((f + 1) / frames) + PHASE[s]) % 1.0
                if p2 < STANCE * 0.5 and p2 > p:                     # flat-footed part of the stance (before tiptoe)
                    v = (track[s][f + 1].y - track[s][f].y) * FPS
                    slide = max(slide, abs(v - RUN_SPEED) / FPS)
    loop_err = max((track[s][0] - track[s][-1]).length for s in "LR") if loop else 0.0
    report.append(f"{name}: frames={frames} len={frames / FPS:.2f}s loop={loop} toe_slide_err={slide * 1000:.2f}mm/frame "
                  f"loop_seam={loop_err * 1000:.2f}mm lowest_z={lowest:.4f}@f{lowf} ik_clamp={MAX_CLAMP.get(name, 0) * 1000:.1f}mm")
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
    print("SCAMPER_ANIM", r)
print(f"SCAMPER_ANIM run_speed={RUN_SPEED} u/s")
print(f"SCAMPER_ANIM wrote {fbx_path}")
