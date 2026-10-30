"""Builds the intro's stasis vault kit ("The stasis beam", spec section 22) and exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_intro_set.py -- <project_root>

Writes:
  Art/Blender/IntroSet.blend                 editable source
  Assets/Resources/RivetIntro/IntroSet.fbx   one object per piece, spawned by name (Cutscenes, through a PropKit)

Replaces the intro's primitive boxes (intro production review: Art Director + 3D Modeler, 5.2/10). Units are metres
= Unity units; Rivet is 0.36 across. Fronts face the camera along Blender -Y (exported to Unity -Z). No coplanar
faces: every plate, bolt and strip sits proud of or cuts through the surface under it.
Pivots, per object:
  Dais             bottom centre; top face at z 0.12 (Rivet's cradle and every empty one), 1.7 x 1.3
  EmitterRingLow   ring centre; 0.5 m ring with clamps and capacitors, its clamps sunk into the dais under it
  EmitterRingHigh  ring centre; the same ring with struts up 0.25 into the housing
  EmitterGlow      ring centre; the glowing inner ring (its own object so the game can animate it)
  Housing          centre; the upper housing (1.25 x 0.95 x 1.1) with proud panels, louvres, a bolted band at
                   z -0.45 and the beam nozzle under it
  VaultPanel       centre of its back face; a pointy-topped hexagon of circumradius 1 (scaled in Unity) with a
                   raised frame, a recessed centre plate, a boss and six corner bolts; 0.06 deep toward -Y
  LensHousing      the wall-mount joint; a Watcher lens barrel pointing along -Y with a hood and a six-blade
                   shutter iris, on a bracket (the game turns it about this pivot)
  LensGlass        same pivot as LensHousing; the lens behind the iris (the game drives its glow)
  ForegroundRail   centre; an 8 m gantry rail with a pipe and collars, for out-of-focus foreground
  Conduit          bottom centre; a 3 m vertical conduit with clamps and a junction box
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "IntroSet.blend")
fbx_path = os.path.join(root, "Assets", "Resources", "RivetIntro", "IntroSet.fbx")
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


GRAPHITE = mat("Intro_Graphite", (0.1, 0.105, 0.12), 0.55, 0.65)
CERAMIC = mat("Intro_Ceramic", (0.62, 0.63, 0.64), 0.1, 0.65)
PANEL = mat("Intro_Panel", (0.15, 0.16, 0.18), 0.45, 0.72)
RECESS = mat("Intro_PanelRecess", (0.07, 0.075, 0.085), 0.4, 0.8)
BOLT = mat("Intro_Bolt", (0.32, 0.33, 0.35), 0.9, 0.45)
RING = mat("Intro_RingMetal", (0.45, 0.47, 0.5), 0.85, 0.45)
GLOW = mat("Intro_RingGlow", (0.1, 0.12, 0.14), 0.0, 0.5, emit=(0.72, 0.9, 1.0), strength=2.0)
HAZ_Y = mat("Intro_HazardYellow", (0.75, 0.55, 0.08), 0.0, 0.8)
HAZ_K = mat("Intro_HazardBlack", (0.03, 0.03, 0.03), 0.0, 0.8)
LENS = mat("Intro_LensGlass", (0.0, 0.0, 0.0), 0.0, 0.1, emit=(1.0, 0.16, 0.62), strength=3.0)
RUBBER = mat("Intro_Rubber", (0.05, 0.05, 0.055), 0.1, 0.7)
COPPER = mat("Intro_Copper", (0.6, 0.33, 0.18), 0.9, 0.5)


class Builder:
    """Collects bmesh geometry with per-face material slots, then makes one object."""

    def __init__(self, name):
        self.name, self.bm, self.slots = name, bmesh.new(), []

    def slot(self, m):
        if m not in self.slots:
            self.slots.append(m)
        return self.slots.index(m)

    def _tag(self, faces, m, smooth=False):
        idx = self.slot(m)
        for f in faces:
            f.material_index = idx
            f.smooth = smooth

    @staticmethod
    def faces_of(geom):
        return {f for v in geom["verts"] for f in v.link_faces}

    def box(self, center, size, m, rot=None, bevel=0.0):
        mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1))
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mtx)
        faces = self.faces_of(g)
        if bevel > 0:
            edges = list({e for f in faces for e in f.edges})
            res = bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=2, affect="EDGES", profile=0.5)
            faces |= set(res["faces"])
            faces = {f for f in faces if f.is_valid}
        self._tag(faces, m)
        return faces

    def cyl(self, a, b, r, m, segs=16, r2=None, smooth=True):
        a, b = Vector(a), Vector(b)
        d = b - a
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r2 is None else r2,
                                  depth=d.length, matrix=Matrix.Translation((a + b) / 2) @ rot)
        f = self.faces_of(g)
        self._tag(f, m, smooth)
        return f

    def torus(self, center, normal, major, minor, m, segs=48, ring=10, squash=1.0):
        rot = Vector(normal).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        T = Matrix.Translation(center) @ rot
        vs = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            for j in range(ring):
                b = 2 * math.pi * j / ring
                p = Vector(((major + minor * math.cos(b)) * math.cos(a), (major + minor * math.cos(b)) * math.sin(a), minor * squash * math.sin(b)))
                vs.append(self.bm.verts.new(T @ p))
        faces = []
        for i in range(segs):
            for j in range(ring):
                i2, j2 = (i + 1) % segs, (j + 1) % ring
                faces.append(self.bm.faces.new((vs[i * ring + j], vs[i2 * ring + j], vs[i2 * ring + j2], vs[i * ring + j2])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._tag(faces, m, True)
        return faces

    def prism(self, outline, y0, y1, m):
        """A prism from a convex outline in the XZ plane, from y0 (front) to y1 (back)."""
        front = [self.bm.verts.new((x, y0, z)) for x, z in outline]
        back = [self.bm.verts.new((x, y1, z)) for x, z in outline]
        faces = [self.bm.faces.new(front), self.bm.faces.new(list(reversed(back)))]
        n = len(outline)
        for i in range(n):
            j = (i + 1) % n
            faces.append(self.bm.faces.new((front[i], back[i], back[j], front[j])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self._tag(faces, m)
        return faces

    def done(self):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.slots:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        return ob


objects = []


def hex_bolt(b, at, axis, r=0.012, h=0.01):
    at, axis = Vector(at), Vector(axis).normalized()
    b.cyl(at - axis * h * 0.4, at + axis * h, r, BOLT, segs=6, smooth=False)


# ---------------- dais ----------------
b = Builder("Dais")
b.box((0, 0, 0.0575), (1.7, 1.3, 0.115), GRAPHITE, bevel=0.022)
b.box((0, 0, 0.114), (1.5, 1.1, 0.012), PANEL, bevel=0.004)                 # top plate, its top at 0.12
b.torus((0, 0, 0.12), (0, 0, 1), 0.56, 0.013, RUBBER, segs=48, ring=8, squash=0.6)   # seal round the ring well
for sx in (-1, 1):
    for sy in (-1, 1):
        hex_bolt(b, (sx * 0.69, sy * 0.49, 0.118), (0, 0, 1), 0.014, 0.008)
        b.box((sx * 0.84, sy * 0.6, 0.05), (0.06, 0.14, 0.08), BOLT, bevel=0.006)   # corner feet
for k in range(9):                                                             # front vent slats
    b.box((-0.4 + k * 0.1, -0.652, 0.055), (0.06, 0.012, 0.055), RECESS, rot=Matrix.Rotation(math.radians(20), 4, "X"))
for k in range(14):                                                            # hazard chevrons on the front lip
    b.box((-0.68 + k * 0.105, -0.53, 0.1205), (0.05, 0.03, 0.002), HAZ_Y if k % 2 == 0 else HAZ_K,
          rot=Matrix.Rotation(math.radians(35), 4, "Z"))
for sx in (-1, 1):                                                             # side lift handles
    b.cyl((sx * 0.86, -0.2, 0.06), (sx * 0.86, 0.2, 0.06), 0.012, BOLT, segs=8)
objects.append(b.done())


# ---------------- emitter rings ----------------
def ring(name, strut_dz):
    b = Builder(name)
    b.torus((0, 0, 0), (0, 0, 1), 0.5, 0.045, RING, segs=64, ring=12)
    for k in range(8):
        a = math.radians(k * 45 + 22.5)
        c, s = math.cos(a), math.sin(a)
        rot = Matrix.Rotation(a, 4, "Z")
        b.box((c * 0.5, s * 0.5, 0), (0.13, 0.07, 0.12), GRAPHITE, rot=rot, bevel=0.008)        # clamp over the tube
        hex_bolt(b, (c * 0.5, s * 0.5, 0.06), (0, 0, 1), 0.01, 0.008)
        hex_bolt(b, (c * 0.5, s * 0.5, -0.06), (0, 0, -1), 0.01, 0.008)
        if k % 2 == 0:                                                                          # capacitors outside
            a2 = a + math.radians(22.5)
            p = Vector((math.cos(a2) * 0.585, math.sin(a2) * 0.585, 0))
            b.cyl(p - Vector((0, 0, 0.035)), p + Vector((0, 0, 0.035)), 0.022, CERAMIC, segs=12)
            b.cyl(p + Vector((0, 0, 0.035)), p + Vector((0, 0, 0.045)), 0.012, COPPER, segs=8)
            b.box((math.cos(a2) * 0.55, math.sin(a2) * 0.55, 0), (0.05, 0.016, 0.016), GRAPHITE, rot=Matrix.Rotation(a2, 4, "Z"))
    for k in range(4 if abs(strut_dz) > 0.06 else 0):                                           # struts
        a = math.radians(k * 90 + 22.5)
        p = Vector((math.cos(a) * 0.5, math.sin(a) * 0.5, 0))
        b.cyl(p + Vector((0, 0, math.copysign(0.05, strut_dz))), p + Vector((0, 0, strut_dz)), 0.016, GRAPHITE, segs=10)
    for k in range(3):                                                                          # cable stubs
        a = math.radians(k * 120 + 70)
        p = Vector((math.cos(a) * 0.55, math.sin(a) * 0.55, 0.02))
        b.cyl(p, p + Vector((math.cos(a) * 0.06, math.sin(a) * 0.06, 0.03)), 0.008, RUBBER, segs=8)
    objects.append(b.done())


ring("EmitterRingLow", 0.0)
ring("EmitterRingHigh", 0.25)
b = Builder("EmitterGlow")
b.torus((0, 0, 0), (0, 0, 1), 0.44, 0.016, GLOW, segs=64, ring=8)
objects.append(b.done())

# ---------------- housing ----------------
b = Builder("Housing")
W, D, H = 1.25, 0.95, 1.1
b.box((0, 0, 0.0), (W, D, H), CERAMIC, bevel=0.03)
for sx in (-1, 1):                     # proud panels on the front, with a gap between them (the panel lines)
    for sz in (-1, 1):
        b.box((sx * W / 4, -D / 2 - 0.003, sz * H / 4 + 0.03), (W / 2 - 0.035, 0.012, H / 2 - 0.08), CERAMIC, bevel=0.004)
for sx in (-1, 1):                     # and on each side
    for sz in (-1, 1):
        b.box((sx * (W / 2 + 0.003), 0, sz * H / 4 + 0.03), (0.012, D - 0.06, H / 2 - 0.08), CERAMIC, bevel=0.004)
for k in range(7):                     # louvres over a dark vent in the middle of the front
    b.box((0, -D / 2 - 0.016, -0.18 + k * 0.06), (0.62, 0.012, 0.045), GRAPHITE, rot=Matrix.Rotation(math.radians(-30), 4, "X"))
b.box((0, -D / 2 - 0.006, 0.0), (0.68, 0.016, 0.46), RECESS)
b.box((0, 0, -0.45), (1.5, 1.1, 0.14), GRAPHITE, bevel=0.012)            # the band
for k in range(10):
    x = -0.66 + k * 0.1467
    hex_bolt(b, (x, -0.552, -0.45), (0, -1, 0), 0.012, 0.01)
    hex_bolt(b, (x, 0.552, -0.45), (0, 1, 0), 0.012, 0.01)
b.cyl((0, 0, -0.52), (0, 0, -0.6), 0.3, GRAPHITE, segs=32, r2=0.26)       # the beam nozzle
b.torus((0, 0, -0.6), (0, 0, 1), 0.25, 0.012, BOLT, segs=40, ring=6)
for x in (-0.35, 0.0, 0.35):           # cable boots on top
    b.cyl((x, 0.1, H / 2 - 0.01), (x, 0.1, H / 2 + 0.06), 0.045, RUBBER, segs=12)
for k in range(5):                     # a hazard strip along the front of the band
    b.box((-0.5 + k * 0.25, -0.556, -0.4), (0.12, 0.006, 0.03), HAZ_Y)
objects.append(b.done())

# ---------------- vault panel ----------------
b = Builder("VaultPanel")
corners = [(math.cos(math.radians(90 + i * 60)), math.sin(math.radians(90 + i * 60))) for i in range(6)]
for i in range(6):                     # raised frame: six trapezoids
    a, c = corners[i], corners[(i + 1) % 6]
    outline = [(a[0], a[1]), (c[0], c[1]), (c[0] * 0.85, c[1] * 0.85), (a[0] * 0.85, a[1] * 0.85)]
    b.prism(outline, -0.06, 0.0, PANEL)
b.prism([(x * 0.86, z * 0.86) for x, z in corners], -0.035, 0.0, RECESS)  # recessed centre plate
b.prism([(x * 0.22, z * 0.22) for x, z in corners], -0.048, -0.02, PANEL)  # boss
for k in (-1, 1):                      # ribs across the recess
    b.box((0, -0.04, k * 0.38), (1.05, 0.02, 0.05), PANEL, bevel=0.006)
for x, z in corners:
    hex_bolt(b, (x * 0.925, -0.058, z * 0.925), (0, -1, 0), 0.03, 0.014)
for k in range(6):                     # small bolts round the boss
    a = math.radians(k * 60)
    hex_bolt(b, (math.cos(a) * 0.15, -0.046, math.sin(a) * 0.15), (0, -1, 0), 0.012, 0.008)
objects.append(b.done())

# ---------------- Watcher lens housing ----------------
b = Builder("LensHousing")
b.box((0, 0.0, 0), (0.09, 0.02, 0.13), GRAPHITE, bevel=0.004)          # wall plate
b.cyl((0, 0.0, 0), (0, -0.05, 0), 0.016, GRAPHITE, segs=12)            # arm
b.box((0, -0.05, 0), (0.07, 0.03, 0.03), GRAPHITE, bevel=0.004)         # yoke
b.cyl((0, -0.05, 0), (0, -0.13, 0), 0.045, GRAPHITE, segs=24)          # barrel
b.cyl((0, -0.13, 0), (0, -0.165, 0), 0.05, GRAPHITE, segs=24, r2=0.056)  # hood
b.torus((0, -0.165, 0), (0, 1, 0), 0.053, 0.005, BOLT, segs=24, ring=6)
for k in range(6):                     # shutter iris round the lens
    a = math.radians(k * 60)
    rot = Matrix.Rotation(-a, 4, "Y") @ Matrix.Rotation(math.radians(12), 4, "Y")
    b.box((math.cos(a) * 0.033, -0.138, math.sin(a) * 0.033), (0.026, 0.004, 0.018), RECESS, rot=rot)
for k in range(4):
    a = math.radians(k * 90 + 45)
    hex_bolt(b, (math.cos(a) * 0.035, -0.0105, math.sin(a) * 0.05), (0, -1, 0), 0.006, 0.005)
objects.append(b.done())
b = Builder("LensGlass")
g = bmesh.ops.create_uvsphere(b.bm, u_segments=20, v_segments=10, radius=0.03,
                              matrix=Matrix.Translation((0, -0.125, 0)) @ Matrix.Diagonal((1, 0.45, 1, 1)))
b._tag(b.faces_of(g), LENS, True)
objects.append(b.done())

# ---------------- foreground rail and conduit ----------------
b = Builder("ForegroundRail")
b.box((0, 0, 0), (8, 0.12, 0.16), GRAPHITE, bevel=0.01)                 # beam
b.box((0, 0, 0.09), (8, 0.2, 0.02), GRAPHITE)                            # flanges
b.box((0, 0, -0.09), (8, 0.2, 0.02), GRAPHITE)
b.cyl((-4, -0.2, -0.12), (4, -0.2, -0.12), 0.06, PANEL, segs=16)         # the pipe under it
for k in range(14):
    x = -3.9 + k * 0.6
    b.cyl((x - 0.02, -0.2, -0.12), (x + 0.02, -0.2, -0.12), 0.072, BOLT, segs=16)
    b.box((x, -0.1, -0.06), (0.03, 0.2, 0.05), GRAPHITE)
objects.append(b.done())
b = Builder("Conduit")
b.cyl((0, 0, 0), (0, 0, 3), 0.05, PANEL, segs=16)
for k in range(5):
    z = 0.3 + k * 0.6
    b.cyl((0, 0, z - 0.02), (0, 0, z + 0.02), 0.062, BOLT, segs=16)
    b.box((0, 0.07, z), (0.06, 0.1, 0.03), GRAPHITE)
b.box((0, -0.02, 1.4), (0.16, 0.12, 0.22), GRAPHITE, bevel=0.01)
b.box((0, -0.085, 1.4), (0.12, 0.012, 0.03), HAZ_Y)
objects.append(b.done())

# ---------------- save and export ----------------
for ob in objects:
    ob.location = (0, 0, 0)
bpy.ops.wm.save_as_mainfile(filepath=blend_path)
flip = Matrix.Rotation(math.pi, 4, "Z")   # Blender -Y front -> Unity -Z (as build_props.py)
for ob in objects:
    ob.data.transform(flip)
bpy.ops.object.select_all(action="DESELECT")
for ob in objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = objects[0]
bpy.ops.export_scene.fbx(
    filepath=fbx_path, use_selection=True, object_types={"MESH"},
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
    axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
)
for ob in objects:
    d = ob.dimensions
    print(f"INTRO_EXPORT {ob.name}: verts={len(ob.data.vertices)} dims=({d.x:.3f},{d.y:.3f},{d.z:.3f})")
print(f"INTRO_EXPORT wrote {fbx_path}")
