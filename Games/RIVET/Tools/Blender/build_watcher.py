"""Builds The Watcher's hull (concept v0.3, the cutscene review's remodel) and exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_watcher.py -- <project_root> [render_dir]

Writes:
  Art/Blender/Watcher.blend                   editable source
  Assets/Resources/RivetWatcher/Watcher.fbx   one object per part, spawned by WatcherVisuals.BuildRig
  <render_dir>/w_*.png                        record renders (front, 3/4, side) when a render dir is given

Units are metres = Unity units; the eye's centre is the origin (WatcherVisuals' rig root), the front faces Blender -Y
(Unity -Z, the camera). The eye, iris, pupil and the four small lenses stay in code (their materials animate), as do
the tentacles: each is one skinned, banded tube driven by WatcherVisuals.Lay (the gameplay contract is unchanged).
Parts (pivot at the origin):
  Watcher_Mantle     the heavy armoured mantle above the eye: a tapered octagonal hull with proud armour plates and
                     panel gaps, louvred vents, cable sockets on top, a hazard band, rust and oil streaks
  Watcher_FacePlate  the armoured face around the eye: a bevelled octagonal plate, a deep socket ring, a brow
                     overhang, cheek plates with vents, bolts, and barrels for the four small lenses
  Watcher_Collar     the collar under the face with six socket housings for the tentacles
  Watcher_Cables     the four cable bundles it hangs from, with clamps, rising into the dark
No coplanar faces: every plate, strip and bolt sits proud of the surface under it.
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
root = args[0] if args else os.getcwd()
render_dir = args[1] if len(args) > 1 else None
blend_path = os.path.join(root, "Art", "Blender", "Watcher.blend")
fbx_path = os.path.join(root, "Assets", "Resources", "RivetWatcher", "Watcher.fbx")
for d in (os.path.dirname(blend_path), os.path.dirname(fbx_path)):
    os.makedirs(d, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
MATS = {}


def mat(name, rgb, metallic=0.0, rough=0.6, emit=None, strength=0.0):
    if name in MATS:
        return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metallic
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = strength
    m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m


CERAMIC = mat("Watcher_Ceramic", (0.55, 0.56, 0.57), 0.05, 0.7)       # worn, grubby off-white armour
ARMOUR = mat("Watcher_Armour", (0.12, 0.13, 0.15), 0.6, 0.55)         # dark gunmetal plates
SLATE = mat("Watcher_Slate", (0.2, 0.2, 0.23), 0.4, 0.6)
STEEL = mat("Watcher_Steel", (0.4, 0.41, 0.44), 0.85, 0.45)
RUST = mat("Watcher_Rust", (0.33, 0.14, 0.06), 0.3, 0.9)
OIL = mat("Watcher_Oil", (0.02, 0.02, 0.025), 0.2, 0.25)
VENT = mat("Watcher_Vent", (0.03, 0.03, 0.035), 0.3, 0.8)
HAZ_Y = mat("Watcher_HazardYellow", (0.7, 0.5, 0.08), 0.1, 0.7)
CABLE = mat("Watcher_Cable", (0.05, 0.05, 0.06), 0.2, 0.7)
GLOW = mat("Watcher_LensGlow", (0.0, 0.0, 0.0), 0.0, 0.2, emit=(1.0, 0.16, 0.62), strength=2.5)   # preview only (renders)


class Builder:
    def __init__(self, name):
        self.name, self.bm, self.slots = name, bmesh.new(), []

    def slot(self, m):
        if m not in self.slots:
            self.slots.append(m)
        return self.slots.index(m)

    def tag(self, faces, m, smooth=False):
        i = self.slot(m)
        for f in faces:
            f.material_index = i
            f.smooth = smooth

    @staticmethod
    def faces_of(g):
        return {f for v in g["verts"] for f in v.link_faces}

    def box(self, c, size, m, rot=None, bevel=0.0):
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=Matrix.Translation(c) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1)))
        faces = self.faces_of(g)
        if bevel > 0:
            res = bmesh.ops.bevel(self.bm, geom=list({e for f in faces for e in f.edges}), offset=bevel, segments=2, affect="EDGES", profile=0.5)
            faces = {f for f in faces | set(res["faces"]) if f.is_valid}
        self.tag(faces, m)
        return faces

    def cyl(self, a, b, r, m, segs=16, r2=None, smooth=True):
        a, b = Vector(a), Vector(b)
        d = b - a
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r2 is None else r2,
                                  depth=d.length, matrix=Matrix.Translation((a + b) / 2) @ rot)
        f = self.faces_of(g)
        self.tag(f, m, smooth)
        return f

    def torus(self, c, normal, R, r, m, segs=48, ring=10):
        rot = Vector(normal).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        T = Matrix.Translation(c) @ rot
        vs = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            for j in range(ring):
                b = 2 * math.pi * j / ring
                vs.append(self.bm.verts.new(T @ Vector(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b)))))
        faces = []
        for i in range(segs):
            for j in range(ring):
                i2, j2 = (i + 1) % segs, (j + 1) % ring
                faces.append(self.bm.faces.new((vs[i * ring + j], vs[i2 * ring + j], vs[i2 * ring + j2], vs[i * ring + j2])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self.tag(faces, m, True)

    def loft(self, rings, m):
        """Closed loft through rings of equal vertex counts (each a list of points), capped at both ends."""
        vs = [[self.bm.verts.new(p) for p in r] for r in rings]
        n = len(rings[0]); faces = []
        for k in range(len(rings) - 1):
            for i in range(n):
                j = (i + 1) % n
                faces.append(self.bm.faces.new((vs[k][i], vs[k][j], vs[k + 1][j], vs[k + 1][i])))
        faces.append(self.bm.faces.new(vs[0][::-1])); faces.append(self.bm.faces.new(vs[-1]))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self.tag(faces, m)
        return faces

    def done(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me); self.bm.free()
        for m in self.slots:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        return ob


def octagon(cx, cy, cz, w, d, chamfer=0.3):
    """An octagon in the XY plane at height cz: w wide, d deep, corners cut by 'chamfer' of the half-size."""
    hw, hd = w / 2, d / 2
    cw, cd = hw * chamfer, hd * chamfer
    pts = [(-hw + cw, -hd), (hw - cw, -hd), (hw, -hd + cd), (hw, hd - cd), (hw - cw, hd), (-hw + cw, hd), (-hw, hd - cd), (-hw, -hd + cd)]
    return [Vector((cx + x, cy + y, cz)) for x, y in pts]


objects = []
rng_seed = [7]


def rnd():
    rng_seed[0] = (rng_seed[0] * 1103515245 + 12345) % 2147483648
    return rng_seed[0] / 2147483648


# ---------------- the mantle ----------------
b = Builder("Watcher_Mantle")
CY = 1.15   # its centre line runs behind the eye (Unity z +1.15)
levels = [(1.25, 2.9, 1.95), (1.55, 3.05, 2.05), (2.6, 2.95, 2.0), (3.6, 2.55, 1.8), (4.4, 2.0, 1.5), (4.8, 1.45, 1.15)]
b.loft([octagon(0, CY, z, w, d) for z, w, d in levels], ARMOUR)
# proud armour plates on the front and the front corners, with panel gaps between them
for row, (z0, z1) in enumerate(((1.62, 2.55), (2.62, 3.55))):
    for col in (-1, 0, 1):
        w = 0.78; x = col * 0.84
        zc = (z0 + z1) / 2
        front = CY - 1.03 + (row * 0.03)
        b.box((x, front, zc), (w, 0.05, z1 - z0), CERAMIC, bevel=0.012)
        # bolts at the plate corners, and a rust streak running down from the lower ones
        for sx in (-1, 1):
            for sz in (-1, 1):
                p = Vector((x + sx * (w / 2 - 0.07), front - 0.03, zc + sz * ((z1 - z0) / 2 - 0.07)))
                b.cyl(p + Vector((0, 0.01, 0)), p - Vector((0, 0.025, 0)), 0.024, STEEL, segs=6, smooth=False)
                if sz < 0 and rnd() < 0.7:
                    L = 0.15 + rnd() * 0.35
                    b.box((p.x + (rnd() - 0.5) * 0.02, front - 0.027, p.z - L / 2 - 0.02), (0.018 + rnd() * 0.02, 0.004, L), RUST)
        # an oil streak or two down each plate
        for _ in range(2):
            if rnd() < 0.6:
                L = 0.2 + rnd() * 0.5; ox = x + (rnd() - 0.5) * (w - 0.2)
                b.box((ox, front - 0.028, z1 - 0.05 - L / 2), (0.03 + rnd() * 0.03, 0.004, L), OIL)
for s in (-1, 1):
    # side armour with louvred vents
    b.box((s * 1.5, CY, 2.25), (0.05, 1.5, 1.6), CERAMIC, rot=Matrix.Rotation(math.radians(s * -4), 4, "Y"), bevel=0.012)
    b.box((s * 1.53, CY - 0.2, 2.35), (0.03, 0.7, 0.6), VENT)
    for k in range(6):
        b.box((s * 1.56, CY - 0.2, 2.1 + k * 0.1), (0.02, 0.74, 0.03), ARMOUR, rot=Matrix.Rotation(math.radians(s * 30), 4, "Y"))
    # front-corner plates
    b.box((s * 1.38, CY - 0.82, 2.4), (0.45, 0.05, 1.6), CERAMIC, rot=Matrix.Rotation(math.radians(s * 45), 4, "Z"), bevel=0.012)
# a hazard band round the base
b.box((0, CY - 1.0, 1.4), (2.95, 0.06, 0.2), ARMOUR, bevel=0.01)
for k in range(9):
    b.box((-1.2 + k * 0.3, CY - 1.04, 1.4), (0.11, 0.01, 0.18), HAZ_Y, rot=Matrix.Rotation(math.radians(30), 4, "Y"))
# the neck yoke the face hangs from, with hydraulic struts down to the face plate
b.box((0, CY - 0.25, 1.1), (2.2, 1.3, 0.42), ARMOUR, bevel=0.04)
for sx in (-0.85, -0.3, 0.3, 0.85):
    b.cyl((sx, 0.45, 1.3), (sx * 0.9, 0.45, 0.85), 0.07, STEEL, segs=12)
    b.cyl((sx, 0.45, 1.3), (sx, 0.45, 1.12), 0.1, ARMOUR, segs=12)
# cable sockets on top
for cx in (-0.7, -0.25, 0.25, 0.7):
    b.cyl((cx, CY, 4.75), (cx, CY, 5.0), 0.17, STEEL, segs=16)
    b.torus((cx, CY, 4.98), (0, 0, 1), 0.17, 0.03, ARMOUR, segs=20, ring=6)
# a few dents and scuffs: darker patches on the plates
for _ in range(5):
    x = (rnd() - 0.5) * 2.2; z = 1.7 + rnd() * 1.8
    b.box((x, CY - 1.06, z), (0.04 + rnd() * 0.06, 0.003, 0.03 + rnd() * 0.04), SLATE)
objects.append(b.done())

# ---------------- the face plate ----------------
b = Builder("Watcher_FacePlate")
FY = 0.55   # depth of its centre (Unity z)
# an octagonal slab standing up, bevelled back toward its edges
oct_xz = [(-0.95, -0.95), (0.95, -0.95), (1.35, -0.45), (1.35, 0.6), (0.95, 1.0), (-0.95, 1.0), (-1.35, 0.6), (-1.35, -0.45)]
b.loft([[Vector((x, FY - 0.42, z)) for x, z in oct_xz], [Vector((x * 0.97, FY + 0.45, z * 0.97)) for x, z in oct_xz]], SLATE)
b.torus((0, FY - 0.43, 0.02), (0, 1, 0), 0.8, 0.09, ARMOUR, segs=56, ring=12)          # the deep socket ring
b.torus((0, FY - 0.47, 0.02), (0, 1, 0), 0.72, 0.035, STEEL, segs=56, ring=8)
b.box((0, FY - 0.5, 0.92), (1.9, 0.16, 0.16), ARMOUR, rot=Matrix.Rotation(math.radians(-18), 4, "X"), bevel=0.02)   # brow overhang
for s in (-1, 1):
    b.box((s * 1.12, FY - 0.46, -0.1), (0.42, 0.06, 1.05), CERAMIC, rot=Matrix.Rotation(math.radians(s * 12), 4, "Z"), bevel=0.012)   # cheek plates
    for k in range(4):
        b.box((s * 1.13, FY - 0.5, -0.05 - k * 0.11), (0.3, 0.03, 0.035), VENT)
    for p in ((s * 1.05, 0.45), (s * 0.95, -0.62)):
        # the small lenses' barrels (the lenses themselves are in code)
        b.cyl((p[0], FY - 0.42, p[1]), (p[0], FY - 0.62, p[1]), 0.1, ARMOUR, segs=16)
        b.torus((p[0], FY - 0.62, p[1]), (0, 1, 0), 0.095, 0.015, STEEL, segs=20, ring=6)
    for z in (0.75, -0.75):
        b.cyl((s * 1.25, FY - 0.43, z), (s * 1.25, FY - 0.48, z), 0.04, STEEL, segs=6, smooth=False)
    b.box((s * 1.2, FY - 0.47, -0.55), (0.035, 0.004, 0.35), RUST)
b.box((0.3, FY - 0.475, -0.85), (0.05, 0.004, 0.25), OIL)
objects.append(b.done())

# ---------------- the collar ----------------
b = Builder("Watcher_Collar")
b.box((0, 0.5, -0.95), (2.5, 1.0, 0.34), ARMOUR, bevel=0.04)
b.box((0, 0.0, -0.95), (2.3, 0.04, 0.12), STEEL)
for rx in (-2.1, -1.3, -0.5, 0.5, 1.3, 2.1):
    x = rx * 0.55
    b.cyl((x, 0.35, -0.98), (x, 0.35, -1.18), 0.15, STEEL, segs=20)
    b.torus((x, 0.35, -1.12), (0, 0, 1), 0.15, 0.03, ARMOUR, segs=20, ring=6)
    b.box((x, 0.0, -0.95), (0.06, 0.02, 0.2), VENT)
objects.append(b.done())

# ---------------- the cables ----------------
b = Builder("Watcher_Cables")
for cx in (-0.7, -0.25, 0.25, 0.7):
    tilt = cx * 0.12
    b.cyl((cx, CY, 4.95), (cx + tilt, CY, 12.0), 0.08, CABLE, segs=12)
    for z in (5.6, 7.0, 8.4, 9.8):
        x = cx + tilt * (z - 4.95) / 7.05
        b.cyl((x, CY, z - 0.05), (x, CY, z + 0.05), 0.11, STEEL, segs=12)
objects.append(b.done())

bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# ---------------- record renders (before the export flip) ----------------
if render_dir:
    os.makedirs(render_dir, exist_ok=True)
    sc = scene
    sc.render.engine = "CYCLES"; sc.cycles.samples = 48; sc.cycles.device = "CPU"
    sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.09, 0.1, 0.11, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    for name, loc, e in (("key", (-4, -6, 6), 900), ("fill", (6, -3, 1), 250), ("rim", (2, 6, 5), 700)):
        l = bpy.data.lights.new(name, "AREA"); l.energy = e; l.size = 3
        o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
        o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    # preview-only eye, lenses and banded tentacles, as the game builds them
    pv = Builder("Preview")
    eye = bmesh.ops.create_uvsphere(pv.bm, u_segments=32, v_segments=16, radius=0.72, matrix=Matrix.Translation((0, 0.1, 0.02)) @ Matrix.Diagonal((1, 0.6, 1, 1)))
    pv.tag(pv.faces_of(eye), VENT, True)
    pv.torus((0, -0.33, 0.02), (0, 1, 0), 0.38, 0.07, GLOW, segs=40, ring=8)
    for p in ((1.05, 0.45), (-1.05, 0.45), (0.95, -0.62), (-0.95, -0.62)):
        g = bmesh.ops.create_uvsphere(pv.bm, u_segments=12, v_segments=8, radius=0.07, matrix=Matrix.Translation((p[0], FY - 0.62, p[1])))
        pv.tag(pv.faces_of(g), GLOW, True)
    for i, rx in enumerate((-2.1, -1.3, -0.5, 0.5, 1.3, 2.1)):
        x0 = rx * 0.55; side = 1 if rx > 0 else -1
        a = Vector((x0, 0.35, -1.15)); d = Vector((x0 + side * (0.6 + abs(rx) * 0.5), -0.1, -3.2))
        c1 = a + Vector((side * 0.1, 0, -1.0)); c2 = d + Vector((side * 0.6, 0, 1.0))
        for k in range(40):
            u0, u1 = k / 40, (k + 1) / 40
            def bez(u):
                v = 1 - u
                return v * v * v * a + 3 * v * v * u * c1 + 3 * v * u * u * c2 + u * u * u * d
            r = 0.13 - 0.06 * u0 + (0.012 if k % 2 == 0 else 0)
            pv.cyl(bez(u0), bez(u1), r, STEEL if k % 2 == 0 else SLATE, segs=12)
    prev_ob = pv.done()
    cam_data = bpy.data.cameras.new("cam"); cam = bpy.data.objects.new("cam", cam_data); sc.collection.objects.link(cam); sc.camera = cam
    for name, az, el, tgt in (("w_front", 0, 4, (0, 0, 0.9)), ("w_q34", 35, 10, (0, 0, 0.9)), ("w_side", 90, 4, (0, 0, 0.9))):
        sc.render.resolution_x, sc.render.resolution_y = 900, 1100
        a, e = math.radians(az), math.radians(el); t = Vector(tgt)
        cam.location = t + Vector((math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e))) * 14
        cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler()
        cam_data.lens = 50
        sc.render.filepath = os.path.join(render_dir, name + ".png")
        bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(prev_ob)

# ---------------- export ----------------
flip = Matrix.Rotation(math.pi, 4, "Z")   # Blender -Y front -> Unity -Z (as build_props.py)
for ob in objects:
    ob.data.transform(flip)
bpy.ops.object.select_all(action="DESELECT")
for ob in objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = objects[0]
bpy.ops.export_scene.fbx(filepath=fbx_path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
for ob in objects:
    d = ob.dimensions
    print(f"WATCHER_EXPORT {ob.name}: verts={len(ob.data.vertices)} dims=({d.x:.2f},{d.y:.2f},{d.z:.2f})")
print(f"WATCHER_EXPORT wrote {fbx_path}")
