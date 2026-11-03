"""Builds the Roller, Deep Storage's wheeled turret sentry, as a proper model to Docs/DeepStorage_Sentries_Concept_v0.1.png
(Matt, 2026-11-03: the ceramic-white primitives read as parts stuck together; give it weight and menace). Render only
until Matt approved the sheet (v0.4, 2026-11-03, without the sigil): it writes the .blend, the sheet renders and
Assets/Resources/RivetSentries/Roller.fbx (SentryVisuals builds every Roller from it).

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_roller.py -- <project_root> <render_dir>

Footprint (the gameplay contract, RivetSim.Sentries): 55 px tall and 75 px long (ROLLER_H, 2 x ROLLER_HW), the beam
30 px above the floor (ROLLER_BEAM_Y), so the twin emitters straddle z 0.30. Low enough for a single jump to clear.
Units are metres = Unity units; it drives along X with its emitters toward +X, the camera sees its left flank from -Y
(the side view in play); floor at z 0. Parts the game drives are separate objects (pivots noted):
  RL_Body         chassis, armoured skirt over the wheels, recessed sooty undercarriage, suspension arms and shocks,
                  hazard chevrons and the DS-07 stencil on the skirt, the bolted collar ring the dome sits in
  RL_WheelF/B     fat tyres with chunky tread and bolted hubs (pivot: the hub; they spin about Y)
  RL_Dome         ceramic shell in bevelled plates with seams, bolt heads, an access hatch, rear vent grilles, the SEC
                  stencil as raised geometry (no sigil: Matt), dust on its top, the visor brow over the
                  lens housing, the antenna and its red status LED (pivot: the collar's centre; it caves when slammed)
  RL_Lens         the deep-set magenta lens (its own object: the game drives its glow and dims it when dead)
  RL_Emitters     twin barrels with heat-sink fins and muzzle shrouds, soot round the muzzles (pivot: the collar)
  RL_EmitterGlow  the muzzle cores, which glow through the 0.6 s charge
Stencil text (SEC, DS-07) is on its own material RL_Stencil, like the Watcher's W-0: Matt's no-text rule is open.
No coplanar faces: every plate, strip and bolt sits proud of or cuts through the surface under it.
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
blend_path = os.path.join(root, "Art", "Blender", "Roller.blend")
os.makedirs(os.path.dirname(blend_path), exist_ok=True)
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


MAGENTA = (1.0, 0.16, 0.62)
CERAMIC = mat("RL_Ceramic", (0.5, 0.52, 0.55), 0.05, 0.4)          # concept #B9BEC3 (sRGB) in linear
DUST = mat("RL_Dust", (0.58, 0.54, 0.47), 0.0, 0.95)               # #C9C2B4
GRAPHITE = mat("RL_Graphite", (0.045, 0.05, 0.06), 0.5, 0.5)        # #3E434A
SLATE = mat("RL_Slate", (0.022, 0.023, 0.03), 0.4, 0.45)            # #2A2E34
SOOT = mat("RL_Soot", (0.012, 0.011, 0.01), 0.0, 0.95)
TYRE = mat("RL_Tyre", (0.008, 0.009, 0.01), 0.0, 0.85)              # #141517
STEEL = mat("RL_Steel", (0.4, 0.41, 0.44), 0.9, 0.35)
BOLT = mat("RL_Bolt", (0.3, 0.31, 0.33), 0.9, 0.4)
CHEVRON = mat("RL_ChevronBlack", (0.008, 0.009, 0.012), 0.0, 0.7)   # #1A1C20, black on the white skirt
SEAM = mat("RL_Seam", (0.01, 0.01, 0.012), 0.2, 0.7)
STENCIL = mat("RL_Stencil", (0.03, 0.032, 0.036), 0.0, 0.7)
LENS = mat("RL_Lens", (0.2, 0.01, 0.1), 0.0, 0.1, emit=MAGENTA, strength=5.0)
LENS_BACK = mat("RL_LensBack", (0.002, 0.002, 0.003), 0.0, 0.3)
GLOW = mat("RL_EmitterGlow", (0.4, 0.05, 0.25), 0.0, 0.3, emit=MAGENTA, strength=2.0)
LED = mat("RL_StatusLED", (1.0, 0.08, 0.04), 0.0, 0.3, emit=(1.0, 0.08, 0.04), strength=8.0)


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
        mtx = Matrix.Translation(c) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1))
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mtx)
        faces = self.faces_of(g)
        if bevel > 0:
            res = bmesh.ops.bevel(self.bm, geom=list({e for f in faces for e in f.edges}), offset=bevel, segments=2, affect="EDGES", profile=0.5, clamp_overlap=True)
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

    def torus(self, c, normal, major, minor, m, segs=48, ring=10):
        rot = Vector(normal).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        T = Matrix.Translation(c) @ rot
        vs = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            for j in range(ring):
                b = 2 * math.pi * j / ring
                vs.append(self.bm.verts.new(T @ Vector(((major + minor * math.cos(b)) * math.cos(a), (major + minor * math.cos(b)) * math.sin(a), minor * math.sin(b)))))
        faces = []
        for i in range(segs):
            for j in range(ring):
                i2, j2 = (i + 1) % segs, (j + 1) % ring
                faces.append(self.bm.faces.new((vs[i * ring + j], vs[i2 * ring + j], vs[i2 * ring + j2], vs[i * ring + j2])))
        self.tag(faces, m, True)

    def prism(self, outline, y0, y1, m, bevel=0.0):
        """Prism from an (x, z) outline between y0 and y1 (y0 nearer the camera), its faces bevelled."""
        front = [self.bm.verts.new((x, y0, z)) for x, z in outline]
        back = [self.bm.verts.new((x, y1, z)) for x, z in outline]
        faces = [self.bm.faces.new(front), self.bm.faces.new(list(reversed(back)))]
        for i in range(len(outline)):
            j = (i + 1) % len(outline)
            faces.append(self.bm.faces.new((front[i], back[i], back[j], front[j])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self.tag(faces, m)
        if bevel > 0:
            bmesh.ops.bevel(self.bm, geom=list(faces[0].edges) + list(faces[1].edges), offset=bevel, segments=2, affect="EDGES", profile=0.5, clamp_overlap=True)

    def shell(self, rings, m, segs=48, face_mat=None, cap_top=True):
        """A surface of revolution about Z from (z, rx, ry) rings, top to bottom; face_mat(i, k, centre) picks materials."""
        vs = [[self.bm.verts.new((rx * math.cos(2 * math.pi * i / segs), ry * math.sin(2 * math.pi * i / segs), z)) for i in range(segs)] for z, rx, ry in rings]
        faces = []
        for k in range(len(vs) - 1):
            for i in range(segs):
                j = (i + 1) % segs
                q = (vs[k][i], vs[k][j], vs[k + 1][j], vs[k + 1][i])
                f = self.bm.faces.new(q)
                c = sum((v.co for v in q), Vector()) / 4
                self.tag([f], face_mat(i, k, c) if face_mat else m, True)
                faces.append(f)
        if cap_top:
            f = self.bm.faces.new(vs[0]); self.tag([f], m, True); faces.append(f)
        f = self.bm.faces.new(vs[-1]); self.tag([f], m, True); faces.append(f)
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)

    def done(self, pivot=None):
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        if pivot is not None:
            bmesh.ops.translate(self.bm, vec=-Vector(pivot), verts=self.bm.verts[:])
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.slots:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        if pivot is not None:
            ob.location = pivot
        return ob


def bolt(b, at, normal, r=0.008, h=0.006):
    at, normal = Vector(at), Vector(normal).normalized()
    b.cyl(at - normal * h * 0.6, at + normal * h, r, BOLT, segs=6, smooth=False)


def stroke(b, pts, y, w, m, depth=0.004, side=-1):
    """Raised strokes (x, z) on a face at y (a number, or a function of (x, z) for a curved face), w wide, standing out
    toward -Y (side -1, the near flank) or +Y (side 1, the far flank)."""
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        yy = y((x0 + x1) / 2, (z0 + z1) / 2) if callable(y) else y
        d = Vector((x1 - x0, z1 - z0))
        if d.length < 1e-6:
            continue
        n = Vector((-d.y, d.x)).normalized() * w / 2
        e = d.normalized() * w / 2
        b.prism([(x0 - e.x + n.x, z0 - e.y + n.y), (x1 + e.x + n.x, z1 + e.y + n.y), (x1 + e.x - n.x, z1 + e.y - n.y), (x0 - e.x - n.x, z0 - e.y - n.y)],
                yy + side * depth, yy - side * 0.012, m)


objects = {}
HW, W = 0.37, 0.23            # half length (ROLLER_HW 37 px) and half width (a lower, wider stance)
WR, WX, WZ = 0.115, 0.215, 0.115   # wheel radius, wheel centres at x +/- WX, hub height
CZ = 0.255                    # the collar's top: the dome sits in it
BEAM_Z = 0.30                 # ROLLER_BEAM_Y

# ---------------- body ----------------
b = Builder("RL_Body")
b.box((0, 0, 0.19), (0.62, 0.36, 0.1), GRAPHITE, bevel=0.012)                       # the chassis tub
b.box((0, 0, 0.085), (0.26, 0.3, 0.08), SOOT, bevel=0.01)                            # recessed sooty undercarriage between the wheels
for x in (-0.07, 0.0, 0.07):
    b.box((x, -0.152, 0.085), (0.022, 0.006, 0.05), GRAPHITE)                         # ribs under there
for sy in (-1, 1):
    # the armoured skirt: a bevelled plate over each flank, sloped nose and tail, covering the wheels' tops
    skirt = [(-HW, 0.17), (-HW + 0.05, 0.27), (HW - 0.07, 0.27), (HW, 0.2), (HW, 0.15), (HW - 0.05, 0.13), (-HW + 0.04, 0.13)]
    y0 = sy * (W + 0.02)
    b.prism(skirt, y0 - 0.015, y0 + 0.015, CERAMIC, bevel=0.006)
    yo = y0 + sy * 0.0155                                                              # the skirt's outer face
    # a raised armour plate on it (1 cm proud, bevelled) and a seam under the top edge
    b.prism([(-HW + 0.07, 0.165), (-HW + 0.1, 0.24), (HW - 0.11, 0.24), (HW - 0.06, 0.2), (HW - 0.06, 0.165)], yo + sy * 0.01, yo - sy * 0.004, CERAMIC, bevel=0.004)
    b.box((0, yo + sy * 0.001, 0.255), (2 * HW - 0.12, 0.006, 0.005), SEAM)
    # black security chevrons across the skirt's lower band (concept: black on white)
    for k in range(11):
        x = -HW + 0.06 + k * 0.06
        if x > HW - 0.06:
            break
        b.prism([(x, 0.137), (x + 0.025, 0.137), (x + 0.045, 0.16), (x + 0.02, 0.16)], yo + sy * 0.004, yo - sy * 0.003, CHEVRON)
    # bolt heads along its top edge, and a lifting lug
    for k in range(6):
        bolt(b, (-HW + 0.09 + k * 0.105, yo + sy * 0.01, 0.228), (0, sy, 0))
    b.box((-HW + 0.03, yo + sy * 0.01, 0.23), (0.03, 0.02, 0.025), STEEL, bevel=0.004)
    # suspension: a trailing arm to each hub with a shock absorber from the chassis
    for sx in (-1, 1):
        hub = Vector((sx * WX, sy * (W - 0.02), WZ))
        top = Vector((sx * (WX - 0.12), sy * (W - 0.03), 0.2))
        b.cyl(top, hub, 0.012, STEEL, segs=8)
        b.cyl(top + Vector((sx * 0.05, 0, 0.01)), hub + Vector((-sx * 0.02, 0, 0.03)), 0.018, GRAPHITE, segs=10)   # the shock body
        b.cyl(top + Vector((sx * 0.05, 0, 0.01)), top + Vector((sx * 0.07, 0, -0.03)), 0.022, STEEL, segs=10)     # its spring cup
# DS-07 on the near (camera) skirt
yo = -(W + 0.02) - 0.0155 - 0.01   # on the raised plate
X0, Z0, H = 0.06, 0.19, 0.026
DS07 = [  # D, S, -, 0, 7 as strokes in a 0.03 x 0.04 cell
    [(0, 0), (0, 1), (0.6, 1), (1, 0.7), (1, 0.3), (0.6, 0), (0, 0)],
    [(1, 1), (0, 1), (0, 0.5), (1, 0.5), (1, 0), (0, 0)],
    [(0.1, 0.5), (0.9, 0.5)],
    [(0, 0), (0, 1), (1, 1), (1, 0), (0, 0)],
    [(0, 1), (1, 1), (0.4, 0)],
]
for k, glyph in enumerate(DS07):
    x = X0 + k * 0.028
    stroke(b, [(x + 0.018 * u, Z0 + H * v) for u, v in glyph], yo - 0.002, 0.0045, STENCIL, depth=0.003)
    # and on the far flank, reading correctly from that side (the game turns the Roller round to face left)
    xf = X0 + 4 * 0.028 + 0.018 - k * 0.028
    stroke(b, [(xf - 0.018 * u, Z0 + H * v) for u, v in glyph], -yo + 0.002, 0.0045, STENCIL, depth=0.003, side=1)
# the collar ring the dome sits in, bolted
b.cyl((0, 0, 0.235), (0, 0, CZ), 0.215, GRAPHITE, segs=40)
b.torus((0, 0, CZ), (0, 0, 1), 0.205, 0.014, STEEL, segs=40, ring=8)
for k in range(10):
    a = 2 * math.pi * k / 10
    bolt(b, (math.cos(a) * 0.205, math.sin(a) * 0.205 * 0.92, CZ + 0.012), (0, 0, 1))
objects["RL_Body"] = b.done()

# ---------------- wheels ----------------
for name, sx in (("RL_WheelF", 1), ("RL_WheelB", -1)):
    b = Builder(name)
    c = Vector((sx * WX, 0, WZ))
    b.cyl(c + Vector((0, -W + 0.01, 0)), c + Vector((0, W - 0.01, 0)), WR, TYRE, segs=32)
    for k in range(22):   # chunky tread blocks
        a = 2 * math.pi * k / 22
        rot = Matrix.Rotation(-a, 4, "Y")
        b.box(c + Vector((math.cos(a) * (WR + 0.004), 0, math.sin(a) * (WR + 0.004))), (0.022, W * 2 - 0.05, 0.012), TYRE, rot=rot)
    for sy in (-1, 1):   # bolted hubs on both faces
        f = c + Vector((0, sy * (W - 0.01), 0))
        b.cyl(f, f + Vector((0, sy * 0.012, 0)), 0.06, STEEL, segs=20)
        b.cyl(f + Vector((0, sy * 0.012, 0)), f + Vector((0, sy * 0.022, 0)), 0.028, GRAPHITE, segs=12)
        for k in range(6):
            a = 2 * math.pi * k / 6
            bolt(b, f + Vector((math.cos(a) * 0.043, sy * 0.012, math.sin(a) * 0.043)), (0, sy, 0), 0.007, 0.006)
    objects[name] = b.done(pivot=c)

# ---------------- dome ----------------
DR, DH = 0.235, 0.235          # dome radius (x; y is 0.9 of it) and height above the collar


def dome_ring(t):              # t 0 top .. 1 foot
    a = t * math.pi / 2
    return (CZ - 0.004 + DH * math.cos(a), DR * math.sin(a) + 0.002, DR * 0.9 * math.sin(a) + 0.002)


def dome_mat(i, k, c):
    if c.z > CZ + DH * 0.8:            # dust settles on the crown
        return DUST
    return CERAMIC


b = Builder("RL_Dome")
b.shell([dome_ring(k / 16) for k in range(17)], CERAMIC, segs=48, face_mat=dome_mat, cap_top=False)


def on_dome(x, z, out=0.0):
    """The dome's near (-Y) surface point at (x, z)."""
    h = (z - CZ) / DH
    r = DR * math.sqrt(max(0.0, 1 - h * h))
    xx = min(abs(x), r * 0.98)
    return -(0.9 * math.sqrt(max(0.0, r * r - xx * xx))) - out


# plate seams: a ring two-thirds up and meridians at +/- 50 degrees, proud by 2 mm
zr = CZ + DH * 0.55
for k in range(48):
    a0, a1 = 2 * math.pi * k / 48, 2 * math.pi * (k + 1) / 48
    h = (zr - CZ) / DH
    r = DR * math.sqrt(1 - h * h) + 0.002
    p0 = Vector((r * math.cos(a0), r * 0.9 * math.sin(a0), zr)); p1 = Vector((r * math.cos(a1), r * 0.9 * math.sin(a1), zr))
    b.cyl(p0, p1, 0.0035, SEAM, segs=4, smooth=False)
for k in range(14):   # bolt heads round the plate ring
    az = 2 * math.pi * k / 14
    h = (zr - CZ) / DH
    r = DR * math.sqrt(1 - h * h)
    bolt(b, (r * math.cos(az), r * 0.9 * math.sin(az), zr - 0.012), (math.cos(az), 0.9 * math.sin(az), 0.3), 0.006, 0.005)
# the access hatch on the crown, toward the rear, with a hinge and two bolts
hz = CZ + DH * 0.86
b.cyl((-0.07, 0, hz + 0.006), (-0.07, 0, hz + 0.045), 0.06, CERAMIC, segs=20, r2=0.055)
b.cyl((-0.13, 0, hz + 0.005), (-0.13, 0, hz + 0.03), 0.012, STEEL, segs=8)
for dy in (-0.035, 0.035):
    bolt(b, (-0.04, dy, hz + 0.044), (0, 0, 1), 0.006, 0.005)
# rear vent grilles: dark louvres on the back slope
for k in range(4):
    z = CZ + 0.06 + k * 0.03
    h = (z - CZ) / DH
    r = DR * math.sqrt(1 - h * h)
    b.box((-r + 0.008, 0, z), (0.02, 0.16, 0.012), SEAM, rot=Matrix.Rotation(math.radians(-30), 4, "Y"))
# the SEC stencil on the near flank, raised 3 mm (the eye-in-hexagon sigil was removed: Matt, 2026-11-03)
dome_y = lambda x, z: on_dome(x, z, 0.0015)
SEC = [[(1, 1), (0, 1), (0, 0.5), (1, 0.5), (1, 0), (0, 0)], [(1, 1), (0, 1), (0, 0), (1, 0)], [(0, 0.5), (0.7, 0.5)], [(1, 1), (0, 1), (0, 0), (1, 0)]]
for k, glyph in enumerate(SEC):
    x = -0.155 + [0, 0.032, 0.032, 0.064][k]
    stroke(b, [(x + 0.022 * u, CZ + 0.035 + 0.03 * v) for u, v in glyph], dome_y, 0.005, STENCIL)
    xf = -0.155 + 0.064 + 0.022 - [0, 0.032, 0.032, 0.064][k]   # the far flank's SEC, mirrored to read from that side
    stroke(b, [(xf - 0.022 * u, CZ + 0.035 + 0.03 * v) for u, v in glyph], lambda x, z: -on_dome(x, z, 0.0015), 0.005, STENCIL, side=1)
# the lens housing with a heavy visor brow, so the lens sits deep and glares out from under it
LX, LZ = 0.175, CZ + 0.12
b.cyl((LX - 0.05, 0, LZ), (LX + 0.055, 0, LZ), 0.055, SLATE, segs=24)                 # the housing barrel
b.cyl((LX + 0.05, 0, LZ), (LX + 0.065, 0, LZ), 0.06, STEEL, segs=24)                   # its rim
brow = [(LX - 0.11, LZ + 0.035), (LX - 0.01, LZ + 0.07), (LX + 0.085, LZ + 0.06), (LX + 0.085, LZ + 0.04), (LX - 0.01, LZ + 0.045), (LX - 0.11, LZ + 0.015)]
b.prism(brow, -0.075, 0.075, GRAPHITE, bevel=0.006)                                    # the visor over it
for dy in (-0.05, 0.05):
    bolt(b, (LX - 0.03, dy - math.copysign(0.026, dy), LZ + 0.055), (0, math.copysign(1, dy), 0), 0.007, 0.005)
# scorch where the beam has blistered the shell under the lens, round the barrels' roots
b.cyl((0.205, 0, BEAM_Z + 0.005), (0.215, 0, BEAM_Z + 0.005), 0.07, SOOT, segs=20)
# the antenna and its red status LED
b.cyl((-0.12, -0.06, CZ + DH * 0.78), (-0.16, -0.08, CZ + DH + 0.12), 0.005, SLATE, segs=6)
b.cyl((-0.12, -0.06, CZ + DH * 0.78), (-0.12, -0.06, CZ + DH * 0.78 + 0.02), 0.014, GRAPHITE, segs=10)
LED_AT = Vector((-0.162, -0.081, CZ + DH + 0.13))
bmesh.ops.create_uvsphere(b.bm, u_segments=10, v_segments=6, radius=0.012, matrix=Matrix.Translation(LED_AT))
b.tag([f for f in b.bm.faces if all((v.co - LED_AT).length < 0.013 for v in f.verts)], LED, True)
objects["RL_Dome"] = b.done(pivot=(0, 0, CZ))

b = Builder("RL_Lens")
b.cyl((LX + 0.035, 0, LZ), (LX + 0.045, 0, LZ), 0.045, LENS_BACK, segs=24)            # the dark well
g = bmesh.ops.create_uvsphere(b.bm, u_segments=20, v_segments=10, radius=0.034,
                              matrix=Matrix.Translation((LX + 0.045, 0, LZ)) @ Matrix.Diagonal((0.55, 1, 1, 1)))
b.tag(b.faces_of(g), LENS, True)
objects["RL_Lens"] = b.done(pivot=(0, 0, CZ))

# ---------------- emitters ----------------
b = Builder("RL_Emitters")
glow = Builder("RL_EmitterGlow")
for z in (BEAM_Z - 0.024, BEAM_Z + 0.024):
    b.cyl((0.16, 0, z), (0.355, 0, z), 0.016, GRAPHITE, segs=14)                      # barrel
    for k in range(5):                                                                  # heat-sink fins on its root half
        x = 0.225 + k * 0.016
        b.cyl((x, 0, z), (x + 0.005, 0, z), 0.026, STEEL, segs=14)
    b.cyl((0.33, 0, z), (0.37, 0, z), 0.021, SLATE, segs=14)                           # muzzle shroud
    for k in range(4):                                                                  # its slots
        a = 2 * math.pi * k / 4 + math.pi / 4
        b.box((0.352, math.cos(a) * 0.021, z + math.sin(a) * 0.021), (0.02, 0.006, 0.006), SEAM,
              rot=Matrix.Rotation(a, 4, "X"))
    b.cyl((0.365, 0, z), (0.372, 0, z), 0.024, SOOT, segs=14)                          # scorched lip
    glow.cyl((0.36, 0, z), (0.374, 0, z), 0.011, GLOW, segs=12)
b.box((0.19, 0, BEAM_Z), (0.05, 0.05, 0.075), GRAPHITE, bevel=0.006)                   # the yoke both barrels sit in
objects["RL_Emitters"] = b.done(pivot=(0, 0, CZ))
objects["RL_EmitterGlow"] = glow.done(pivot=(0, 0, CZ))

bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# ---------------- export for the game ----------------
# As in the other kits, turn meshes 180 degrees about Z so fronts land on Unity -Z; pivoted parts move with them.
fbx_path = os.path.join(root, "Assets", "Resources", "RivetSentries", "Roller.fbx")
os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
flip = Matrix.Rotation(math.pi, 4, "Z")
export = list(objects.values())


def flip_all():
    for o in export:
        o.data.transform(flip)
        o.location = flip @ o.location


flip_all()
bpy.ops.object.select_all(action="DESELECT")
for o in export:
    o.select_set(True)
bpy.context.view_layer.objects.active = export[0]
bpy.ops.export_scene.fbx(filepath=fbx_path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False)
flip_all()   # back, for the sheet renders
print("ROLLER exported", fbx_path)
for n, o in objects.items():
    print(f"ROLLER {n}: verts={len(o.data.vertices)}")
print("ROLLER wrote", blend_path)

# ---------------- renders ----------------
if not render_dir:
    sys.exit(0)
os.makedirs(render_dir, exist_ok=True)
sc = scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 96; sc.cycles.device = "CPU"
sc.view_settings.view_transform = "AgX"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.013, 0.016, 1)
bpy.ops.mesh.primitive_plane_add(location=(0, 0, 0)); fl = bpy.context.active_object; fl.scale = (60, 60, 1)
fl.data.materials.append(mat("sheet_floor", (0.04, 0.04, 0.045), 0.0, 0.9))
MATS["sheet_floor"].node_tree.nodes["Principled BSDF"].inputs["Specular IOR Level"].default_value = 0.0   # no grazing sheen off the floor
bpy.ops.mesh.primitive_plane_add(location=(0, 0.9, 0), rotation=(math.radians(90), 0, 0)); wall = bpy.context.active_object; wall.scale = (60, 60, 1)
wall.data.materials.append(mat("sheet_wall", (0.03, 0.033, 0.04), 0.4, 0.6))
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.18, segments=32, ring_count=16, location=(-0.75, 0, 0.18))
ball = bpy.context.active_object; ball.data.materials.append(mat("sheet_ball", (0.62, 0.64, 0.66), 1.0, 0.3)); bpy.ops.object.shade_smooth()
cam_d = bpy.data.cameras.new("cam"); cam_d.clip_end = 500; cam = bpy.data.objects.new("cam", cam_d); sc.collection.objects.link(cam); sc.camera = cam


def light(name, kind, loc, energy, rgb, aim=None, size=0.3):
    l = bpy.data.lights.new(name, kind); l.energy = energy; l.color = rgb
    if kind == "SUN":
        l.angle = math.radians(5)
    else:
        l.shadow_soft_size = size
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    if aim:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


light("key", "SUN", (0, 0, 0), 2.6, (0.86, 0.92, 1.0), aim=(0.4, 0.8, -0.7))
light("rim", "SUN", (0, 0, 0), 1.6, (0.8, 0.86, 1.0), aim=(-0.5, -0.9, -0.4))
light("fill", "SUN", (0, 0, 0), 0.35, (0.7, 0.75, 0.85), aim=(-1.0, 0.3, -0.2))
lens_light = light("lens", "POINT", (LX + 0.25, -0.05, LZ), 0.6, MAGENTA, size=0.05)   # small, ahead of the lens: little pink on the shell


def shoot(name, loc, target, lens=50, res=(1000, 800), ortho=None):
    if ortho:
        cam_d.type = "ORTHO"; cam_d.ortho_scale = ortho
    else:
        cam_d.type = "PERSP"; cam_d.lens = lens
    cam.location = loc
    cam.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.filepath = os.path.join(render_dir, name)
    bpy.ops.render.render(write_still=True)
    print("RENDERED", name)


c = Vector((0, 0, 0.26))
ball.hide_render = True
shoot("rl_side.png", (0, -20, 0.27), (0, 0, 0.27), res=(1000, 800), ortho=1.1)            # the side, as seen in play
shoot("rl_front.png", (20, 0, 0.27), (0, 0, 0.27), res=(800, 800), ortho=0.9)
shoot("rl_q34.png", (1.5, -1.9, 0.75), c, lens=60, res=(1000, 800))
GLOW.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 12.0   # mid-charge
lens_light.data.energy = 1.6
shoot("rl_charge.png", (1.2, -1.6, 0.45), (0.15, 0, 0.32), lens=60, res=(800, 800))
GLOW.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 2.0
lens_light.data.energy = 0.6
# gameplay distance: the game camera in Level 3 sits about 10 u in front of the play plane, 30 degrees vertical FOV,
# the Roller low in frame; Rivet beside it for scale
ball.hide_render = False
ball.location = (-0.75, 0, 0.18)
for o in ("key", "rim", "fill"):
    sc.objects[o].data.energy *= 0.6
cam_d.type = "PERSP"; cam_d.sensor_fit = "VERTICAL"; cam_d.angle = math.radians(30)
cam.location = (0.6, -10.0, 1.7); cam.rotation_euler = (math.radians(90), 0, 0)
sc.render.resolution_x, sc.render.resolution_y = 1280, 720
sc.render.filepath = os.path.join(render_dir, "rl_gameplay.png")
bpy.ops.render.render(write_still=True)
print("RENDERED rl_gameplay.png")
