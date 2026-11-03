"""Builds The Watcher rebuilt to concept v0.2 (Docs/Archive/TheWatcher_Concept_v0.2.png; Deep Storage art pass Phase 1,
item 4) for its model sheet. Concept only until Matt approves the sheet: it writes the .blend and renders, and exports
nothing into Assets (the game keeps the v0.3 hull, Resources/RivetWatcher/Watcher.fbx, until then).

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_watcher_ceramic.py -- <project_root> <render_dir>

Writes:
  Art/Blender/WatcherCeramic.blend    editable source
  <render_dir>/wc_*.png               front, 3/4, side; iris open / charging / closed; damage states 1-3

Units are metres = Unity units (100 game px = 1 u); the eye's centre is the origin, as in WatcherVisuals' rig, and the
front faces Blender -Y. The eye hangs 4 u above the arena floor (WATCHER_EYE_Y: def.y - 400), so the floor is z -4.
The eye is 1.45 u across (concept v0.2).
Parts (one object each, so the game can drive them; pivots at the origin unless noted):
  WC_Mantle        ceramic shark-fin mantle: an ogive hull with two swept fins, panel seams, a grille, the W-0 stencil
                   and hexagon emblem (own material, WC_Stencil, so it can be dropped if Matt rules it on-screen text),
                   a crack, the hazard band at its foot, cable sockets on top
  WC_Housing       the bolted ring housing round the eye: a rounded block, a front plate with the eye socket, a bolted
                   bezel ring, cheek vents, four side-lens barrels
  WC_SideLens_0-3  the side lenses' glass (the game dims one per damage state)
  WC_EyeGlass      the eye's glass dome; WC_Pupil its glowing core (driven by the game)
  WC_IrisBlade_0-7 the eight iris blades, each pivoting on its hinge on the rim (the pivot is the hinge): open while
                   watching, closing to a pinpoint on the Eye Blast tell
  WC_Collar        the collar under the housing with the six tentacle sockets
  WC_Tentacle_0-5  ring-chain tentacles: white ceramic rings over a visible cable core, a brass contact band every 4th
                   ring, an emissive weak-point joint 60% down (WC_WeakPoint, pulsing while pinned), electrode tips
  WC_Cables        the four cable bundles it hangs from, up into the dark
Damage pieces (hidden in the intact renders): WC_Dmg1_Crack (mantle), WC_Dmg1_Stump (tentacle 1 snapped at the joint,
sparking copper), WC_Dmg2_Cable (a snapped, swinging cable), WC_Dmg3_EyeCrack (the cracked eye).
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
blend_path = os.path.join(root, "Art", "Blender", "WatcherCeramic.blend")
os.makedirs(os.path.dirname(blend_path), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
MATS = {}


def mat(name, rgb, metallic=0.0, rough=0.6, emit=None, strength=0.0, transmission=0.0, alpha=1.0):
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
    if transmission:
        b.inputs["Transmission Weight"].default_value = transmission
        b.inputs["IOR"].default_value = 1.45
    m.diffuse_color = (*rgb, 1)
    MATS[name] = m
    return m


CERAMIC = mat("WC_Ceramic", (0.78, 0.79, 0.8), 0.05, 0.35)
CERAMIC_DIRT = mat("WC_CeramicGrime", (0.52, 0.52, 0.51), 0.05, 0.6)
SEAM = mat("WC_Seam", (0.05, 0.05, 0.06), 0.3, 0.6)
GRAPHITE = mat("WC_Graphite", (0.14, 0.145, 0.16), 0.6, 0.45)
STEEL = mat("WC_Steel", (0.45, 0.46, 0.49), 0.9, 0.35)
BOLT = mat("WC_Bolt", (0.32, 0.33, 0.35), 0.9, 0.4)
HAZ_Y = mat("WC_HazardYellow", (0.75, 0.55, 0.08), 0.0, 0.6)
HAZ_K = mat("WC_HazardBlack", (0.03, 0.03, 0.03), 0.0, 0.7)
STENCIL = mat("WC_Stencil", (0.16, 0.16, 0.17), 0.0, 0.7)
CRACK = mat("WC_Crack", (0.02, 0.02, 0.02), 0.0, 0.8)
BRASS = mat("WC_Brass", (0.72, 0.52, 0.22), 1.0, 0.35)
CABLE = mat("WC_Cable", (0.04, 0.04, 0.045), 0.2, 0.5)
COPPER = mat("WC_Copper", (0.8, 0.42, 0.2), 1.0, 0.35, emit=(1.0, 0.5, 0.15), strength=1.5)
MAGENTA = (1.0, 0.16, 0.62)
EYE_GLASS = mat("WC_EyeGlass", (1.0, 1.0, 1.0), 0.0, 0.0, transmission=1.0)
PUPIL = mat("WC_Pupil", (1.0, 0.3, 0.7), 0.0, 0.3, emit=MAGENTA, strength=12.0)
IRIS_GLOW = mat("WC_IrisGlow", (0.3, 0.02, 0.15), 0.0, 0.5, emit=MAGENTA, strength=6.0)
BLADE = mat("WC_IrisBlade", (0.025, 0.022, 0.028), 0.3, 0.55)
LENS = mat("WC_SideLensGlass", (0.2, 0.02, 0.1), 0.0, 0.1, emit=MAGENTA, strength=6.0)
LENS_DEAD = mat("WC_SideLensDead", (0.03, 0.02, 0.03), 0.0, 0.15)
WEAK = mat("WC_WeakPoint", (0.7, 0.85, 1.0), 0.0, 0.3, emit=(0.6, 0.82, 1.0), strength=6.0)
ELECTRODE = mat("WC_Electrode", (0.7, 0.85, 1.0), 0.0, 0.3, emit=(0.55, 0.8, 1.0), strength=4.0)
SOCKET = mat("WC_Socket", (0.25, 0.35, 0.45), 0.6, 0.3, emit=(0.3, 0.55, 0.9), strength=0.6)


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

    def sphere(self, c, r, m, scale=(1, 1, 1), segs=24):
        g = bmesh.ops.create_uvsphere(self.bm, u_segments=segs, v_segments=segs // 2, radius=r,
                                      matrix=Matrix.Translation(c) @ Matrix.Diagonal((*scale, 1)))
        self.tag(self.faces_of(g), m, True)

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
        """Prism from an (x, z) outline between y0 (front) and y1 (back), the front edges bevelled."""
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

    def lathe(self, profile, depth, m, segs=48, face_mat=None, smooth=True):
        """A hull of revolution (around Z) from (z, r) pairs top to bottom, squashed to depth in Y; face_mat(seg, row)
        can pick a material per face."""
        rings = []
        for z, r in profile:
            rings.append([self.bm.verts.new((r * math.cos(2 * math.pi * i / segs), r * depth * math.sin(2 * math.pi * i / segs), z)) for i in range(segs)])
        faces = []
        for k in range(len(rings) - 1):
            for i in range(segs):
                j = (i + 1) % segs
                f = self.bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
                self.tag([f], face_mat(i, k) if face_mat else m, smooth)
                faces.append(f)
        for ring in (rings[0], rings[-1]):
            if ring and (ring[0].co.xy.length > 1e-4):
                f = self.bm.faces.new(ring)
                self.tag([f], m, smooth)
                faces.append(f)
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        return faces

    def sweep(self, pts, radius, m, sides=10):
        """A tube along points (radius: float or per-point list), parallel-transported frames."""
        rs = radius if isinstance(radius, list) else [radius] * len(pts)
        t0 = (pts[1] - pts[0]).normalized()
        n = t0.orthogonal().normalized()
        rings = []
        for k, p in enumerate(pts):
            t = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
            n = (n - t * n.dot(t)).normalized()
            bn = t.cross(n)
            rings.append([self.bm.verts.new(p + (n * math.cos(2 * math.pi * i / sides) + bn * math.sin(2 * math.pi * i / sides)) * rs[k]) for i in range(sides)])
        faces = []
        for k in range(len(rings) - 1):
            for i in range(sides):
                j = (i + 1) % sides
                faces.append(self.bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i])))
        faces.append(self.bm.faces.new(rings[0]))
        faces.append(self.bm.faces.new(list(reversed(rings[-1]))))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self.tag(faces, m, True)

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


def bolt(b, at, normal, r=0.03, h=0.02):
    at, normal = Vector(at), Vector(normal).normalized()
    b.cyl(at - normal * h * 0.5, at + normal * h, r, BOLT, segs=6, smooth=False)


objects = {}

# ---------------- mantle ----------------
DEPTH = 0.62                      # the mantle's front-to-back depth as a share of its width
Z0, Z1 = 0.92, 5.4                # foot (on the housing) and tip


def mantle_r(z):
    u = min(1.0, max(0.0, (z - Z0) / (Z1 - Z0)))
    return 1.22 * math.sqrt(max(0.0, 1 - u ** 2.2)) * (1 - 0.12 * u) + 0.02


b = Builder("WC_Mantle")
zs = [Z1 - (Z1 - Z0) * (k / 40) ** 0.8 for k in range(41)]
b.lathe([(z, mantle_r(z)) for z in zs], DEPTH, CERAMIC, segs=56)
# the hazard band at its foot: a slightly wider ring of diagonal stripes (staircase checker, 48 x 4)
band = [(Z0 + 0.34 - k * 0.075, mantle_r(Z0 + 0.34) + 0.025) for k in range(5)]
b.lathe(band, DEPTH * 1.02, HAZ_Y, segs=48, face_mat=lambda i, k: HAZ_K if ((i + k) // 2) % 2 == 0 else HAZ_Y, smooth=False)
# panel seams: two horizontal rings and a front centre line, proud by 4 mm
for zr in (2.25, 3.55):
    r = mantle_r(zr) + 0.004
    b.lathe([(zr + 0.012, r), (zr - 0.012, r)], DEPTH * (1 + 0.004 / r), SEAM, segs=56)
for k in range(24):
    z0, z1 = 1.35 + k * 0.16, 1.35 + (k + 1) * 0.16
    if z1 > Z1 - 0.25:
        break
    y0, y1 = -mantle_r(z0) * DEPTH - 0.004, -mantle_r(z1) * DEPTH - 0.004
    b.box((0, (y0 + y1) / 2, (z0 + z1) / 2), (0.022, 0.012, 0.162), SEAM, rot=Matrix.Rotation(math.atan2(y1 - y0, z1 - z0), 4, "X"))
# the grille: three horizontal bars on the front, low on the mantle
for k in range(3):
    z = 1.75 - k * 0.09
    b.box((0, -mantle_r(z) * DEPTH - 0.01, z), (0.62 - k * 0.04, 0.03, 0.04), SEAM, bevel=0.006)
# swept shark fins, one each side, bevelled ceramic blades
for sx in (-1, 1):
    fin = [(0.55, 3.55), (1.05, 3.1), (1.75, 2.65), (2.45, 2.15), (2.75, 1.85), (2.3, 1.95), (1.6, 2.15), (0.95, 2.35), (0.55, 2.55)]
    out = [(sx * x, z) for x, z in fin]
    if sx < 0:
        out.reverse()
    b.prism(out, -0.07, 0.07, CERAMIC, bevel=0.025)
    b.box((sx * 0.95, -0.075, 2.6), (0.9, 0.01, 0.018), SEAM, rot=Matrix.Rotation(sx * math.radians(-28), 4, "Y"))   # a fin seam
# grime where the fins meet the hull and at the foot (a darker ceramic skin, 3 mm proud)
for sx in (-1, 1):
    b.box((sx * 0.86, 0, 2.6), (0.12, 0.7, 0.9), CERAMIC_DIRT, rot=Matrix.Rotation(sx * math.radians(-20), 4, "Y"), bevel=0.03)
# cable sockets on top
for x in (-0.34, -0.11, 0.11, 0.34):
    z = Z1 - 0.55 - abs(x) * 0.9
    b.cyl((x, 0, z), (x, 0, z + 0.55 + abs(x) * 0.9 + 0.12), 0.075, GRAPHITE, segs=12)
    b.cyl((x, 0, Z1 + 0.02 - abs(x) * 0.35), (x, 0, Z1 + 0.14 - abs(x) * 0.35), 0.1, STEEL, segs=12)
objects["WC_Mantle"] = b.done()

# the W-0 stencil and the hexagon emblem: shallow raised plates on the front, own material
b = Builder("WC_Stencil")


def on_front(x, z, proud=0.003):
    r = mantle_r(z)
    xx = min(abs(x), r * 0.98)
    return -math.sqrt(max(0.0, 1 - (xx / r) ** 2)) * r * DEPTH - proud




def stroke(b, x0, z0, x1, z1, w=0.035):
    d = Vector((x1 - x0, z1 - z0))
    n = Vector((-d.y, d.x)).normalized() * w / 2
    pts = [(x0 + n.x, z0 + n.y), (x1 + n.x, z1 + n.y), (x1 - n.x, z1 - n.y), (x0 - n.x, z0 - n.y)]
    yc = on_front((x0 + x1) / 2, (z0 + z1) / 2)
    b.prism(pts, yc - 0.004, yc + 0.02, STENCIL)


# "W" (four strokes), "-", "0" (an elongated hexagon outline), at x 0.25-0.75, z 2.75-3.05
X0, Zb, H = 0.24, 2.72, 0.32
for (a, c) in (((0, 1), (0.08, 0)), ((0.08, 0), (0.15, 0.6)), ((0.15, 0.6), (0.22, 0)), ((0.22, 0), (0.3, 1))):
    stroke(b, X0 + a[0], Zb + a[1] * H, X0 + c[0], Zb + c[1] * H)
stroke(b, X0 + 0.36, Zb + H / 2, X0 + 0.46, Zb + H / 2)
ring = [(X0 + 0.58 + 0.07 * math.cos(math.radians(a)), Zb + H / 2 + 0.16 * math.sin(math.radians(a))) for a in range(90, 450, 60)]
for p, q in zip(ring, ring[1:] + ring[:1]):
    stroke(b, p[0], p[1], q[0], q[1], w=0.03)
# the hexagon emblem with an eye in it, left of the stencil
hx, hz = -0.5, 2.88
hexo = [(hx + 0.2 * math.cos(math.radians(30 + 60 * k)), hz + 0.2 * math.sin(math.radians(30 + 60 * k))) for k in range(6)]
for p, q in zip(hexo, hexo[1:] + hexo[:1]):
    stroke(b, p[0], p[1], q[0], q[1], w=0.04)
eye = [(hx + 0.11 * math.cos(math.radians(a)), hz + 0.055 * math.sin(math.radians(a))) for a in range(0, 360, 30)]
for p, q in zip(eye, eye[1:] + eye[:1]):
    stroke(b, p[0], p[1], q[0], q[1], w=0.025)
yc = on_front(hx, hz)
b.cyl((hx, yc + 0.01, hz), (hx, yc - 0.008, hz), 0.035, STENCIL, segs=12)
objects["WC_Stencil"] = b.done()


def crack_on_mantle(name, pts, w=0.03):
    b = Builder(name)
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        stroke(b, x0, z0, x1, z1, w)
    for f in b.bm.faces:
        f.material_index = b.slot(CRACK)
    return b.done()


# the concept's crack (always there), and damage state 1's bigger one
objects["WC_Crack"] = crack_on_mantle("WC_Crack", [(0.42, 3.75), (0.5, 3.52), (0.44, 3.38), (0.58, 3.12), (0.62, 2.98)], 0.022)
objects["WC_Dmg1_Crack"] = crack_on_mantle("WC_Dmg1_Crack", [(-0.2, 4.4), (-0.32, 4.1), (-0.22, 3.85), (-0.45, 3.5), (-0.38, 3.3), (-0.6, 2.95),
                                                             (-0.55, 2.6), (-0.72, 2.3)], 0.03)

# ---------------- housing ----------------
HW, HH, HD = 1.42, 0.9, 0.5      # half width, half height, half depth
EYE_R = 0.725                    # the eye, 1.45 across
b = Builder("WC_Housing")
b.box((0, 0.06, 0), (HW * 2, HD * 2 - 0.12, HH * 2), GRAPHITE, bevel=0.12)
# the front plate: a rounded rectangle with the eye socket, as a ring of quads between the outline and the hole
N = 64
outline = []
for k in range(N):
    a = 2 * math.pi * k / N
    c, s = math.cos(a), math.sin(a)
    t = min((HW - 0.06) / max(abs(c), 1e-6), (HH - 0.06) / max(abs(s), 1e-6))
    outline.append((c * t, s * t))
hole = [(math.cos(2 * math.pi * k / N) * (EYE_R + 0.05), math.sin(2 * math.pi * k / N) * (EYE_R + 0.05)) for k in range(N)]
yf, yb = -HD - 0.02, -HD + 0.1
fo = [b.bm.verts.new((x, yf, z)) for x, z in outline]
fi = [b.bm.verts.new((x, yf, z)) for x, z in hole]
bo = [b.bm.verts.new((x, yb, z)) for x, z in outline]
bi = [b.bm.verts.new((x, yb + 0.2, z)) for x, z in hole]
faces = []
for k in range(N):
    j = (k + 1) % N
    faces += [b.bm.faces.new((fo[k], fo[j], fi[j], fi[k])), b.bm.faces.new((fo[j], fo[k], bo[k], bo[j])), b.bm.faces.new((fi[k], fi[j], bi[j], bi[k]))]
bmesh.ops.recalc_face_normals(b.bm, faces=faces)
b.tag(faces, STEEL)
b.torus((0, yf - 0.03, 0), (0, 1, 0), EYE_R + 0.09, 0.06, STEEL, segs=64, ring=12)   # the bezel ring
for k in range(12):
    a = 2 * math.pi * k / 12 + math.pi / 12
    bolt(b, (math.cos(a) * (EYE_R + 0.09), yf - 0.07, math.sin(a) * (EYE_R + 0.09)), (0, -1, 0), 0.028, 0.02)
b.cyl((0, yf + 0.34, 0), (0, yf + 0.22, 0), EYE_R + 0.04, SEAM, segs=48)                # the dark socket behind the eye (behind the glow)
for sx in (-1, 1):
    for k in range(4):   # cheek vents
        b.box((sx * 1.08, yf - 0.012, -0.3 + k * 0.11), (0.32, 0.03, 0.045), SEAM, bevel=0.008)
    for sz in (-1, 1):   # side-lens barrels
        b.cyl((sx * 1.1, yf + 0.02, sz * 0.58), (sx * 1.1, yf - 0.1, sz * 0.58), 0.095, GRAPHITE, segs=20)
        b.torus((sx * 1.1, yf - 0.1, sz * 0.58), (0, 1, 0), 0.095, 0.018, STEEL, segs=24, ring=8)
    for sz in (-0.82, 0.82):   # corner bolts
        bolt(b, (sx * 1.3, yf - 0.005, sz), (0, -1, 0), 0.03, 0.02)
for k in range(9):   # bolt row along the top and bottom edges of the plate
    x = -1.1 + k * 0.275
    bolt(b, (x, yf - 0.005, 0.8), (0, -1, 0), 0.022, 0.016)
    bolt(b, (x, yf - 0.005, -0.8), (0, -1, 0), 0.022, 0.016)
objects["WC_Housing"] = b.done()

lens_objs = []
for i, (sx, sz) in enumerate(((-1, 1), (1, 1), (-1, -1), (1, -1))):
    b = Builder(f"WC_SideLens_{i}")
    b.sphere((sx * 1.1, yf - 0.1, sz * 0.58), 0.075, LENS, scale=(1, 0.45, 1), segs=20)
    lens_objs.append(b.done())
    objects[lens_objs[-1].name] = lens_objs[-1]

# ---------------- the eye ----------------
b = Builder("WC_EyeGlass")
b.sphere((0, yf + 0.04, 0), EYE_R - 0.01, EYE_GLASS, scale=(1, 0.32, 1), segs=48)
objects["WC_EyeGlass"] = b.done()
b = Builder("WC_Pupil")
b.cyl((0, yf + 0.2, 0), (0, yf + 0.16, 0), EYE_R - 0.04, IRIS_GLOW, segs=48)          # the glow behind the iris
b.sphere((0, yf + 0.19, 0), 0.12, PUPIL, scale=(1, 0.3, 1), segs=24)                    # the hot core, behind the blades
objects["WC_Pupil"] = b.done()

R_HINGE = EYE_R - 0.05
BLADE_SHAPE = [(0.0, -0.06), (0.0, 0.3), (0.78, 0.16), (0.72, -0.22)]   # (inward, tangential), hinge at the origin
blades = []
for k in range(8):
    a = 2 * math.pi * k / 8
    b = Builder(f"WC_IrisBlade_{k}")
    hinge = Vector((math.cos(a) * R_HINGE, yf + 0.13 - k * 0.003, math.sin(a) * R_HINGE))
    inward = Vector((-math.cos(a), 0, -math.sin(a)))
    tang = Vector((-math.sin(a), 0, math.cos(a)))
    pts = [hinge + inward * u + tang * v for u, v in BLADE_SHAPE]
    b.prism([(p.x, p.z) for p in pts], hinge.y - 0.008, hinge.y + 0.008, BLADE, bevel=0.004)
    ob = b.done(pivot=hinge)
    blades.append(ob)
    objects[ob.name] = ob


def iris(openness):
    """0 = closed to a pinpoint (the Eye Blast tell), 1 = open (watching): each blade swings about its hinge."""
    for k, ob in enumerate(blades):
        ob.rotation_euler = (0, math.radians(-(30 + 40 * openness)), 0)   # 30 deg: the pinpoint; 70: wide open, inside the bezel   # about Y, the eye's axis


# ---------------- collar and tentacles ----------------
b = Builder("WC_Collar")
b.box((0, 0.0, -HH - 0.14), (2.5, 0.8, 0.26), GRAPHITE, bevel=0.06)
SOCKETS = [-1.05, -0.63, -0.21, 0.21, 0.63, 1.05]
for x in SOCKETS:
    b.cyl((x, -0.2, -HH - 0.22), (x, -0.2, -HH - 0.4), 0.13, STEEL, segs=20)
    b.torus((x, -0.2, -HH - 0.4), (0, 0, 1), 0.13, 0.02, SOCKET, segs=24, ring=8)
objects["WC_Collar"] = b.done()

FLOOR = -4.0


def bezier(p0, p1, p2, p3, n):
    return [p0 * (1 - t) ** 3 + p1 * 3 * (1 - t) ** 2 * t + p2 * 3 * (1 - t) * t ** 2 + p3 * t ** 3 for t in (i / (n - 1) for i in range(n))]


def resample(pts, step):
    out, acc = [pts[0]], 0.0
    for a, c in zip(pts, pts[1:]):
        seg = (c - a).length
        while acc + seg >= step:
            u = (step - acc) / seg
            a = a + (c - a) * u
            seg = (c - a).length
            out.append(a)
            acc = 0.0
        acc += seg
    return out


def tentacle(name, path, snap_at=None):
    """Ring-chain tentacle along path (dense points): rings 0.11 apart over a cable core; brass every 4th ring; the weak
    joint at 60%; electrode tip. snap_at: build only up to that share of its length (a stump with torn copper)."""
    b = Builder(name)
    pts = resample(path, 0.11)
    n = len(pts)
    weak = int(n * 0.6)
    last = n if snap_at is None else int(n * snap_at)
    core = pts[:last]
    b.sweep(core, [0.05 - 0.018 * i / n for i in range(len(core))], CABLE, sides=8)
    for i in range(1, last - 1):
        t = (pts[i + 1] - pts[i - 1]).normalized()
        r = 0.135 - 0.055 * i / n
        if abs(i - weak) <= 1:
            if i == weak:
                b.sphere(pts[i], r * 1.15, WEAK, segs=20)
            else:
                b.cyl(pts[i] - t * 0.025, pts[i] + t * 0.025, r * 1.05, STEEL, segs=18)
            continue
        m = BRASS if i % 4 == 0 else CERAMIC
        b.cyl(pts[i] - t * 0.032, pts[i] + t * 0.032, r, m, segs=18)
        b.cyl(pts[i] - t * 0.036, pts[i] + t * 0.036, r * 0.8, m, segs=18)   # the ring's chamfered lip
    if snap_at is None:
        t = (pts[-1] - pts[-3]).normalized()
        b.cyl(pts[-2], pts[-2] + t * 0.2, 0.06, STEEL, segs=12, r2=0.015)
        b.sphere(pts[-2] + t * 0.22, 0.04, ELECTRODE, segs=12)
    else:
        e = core[-1]
        t = (core[-1] - core[-2]).normalized()
        for k in range(7):   # frayed copper strands
            a = 2 * math.pi * k / 7
            off = Vector((math.cos(a), 0, math.sin(a))) * 0.02
            b.cyl(e + off, e + off * 2.4 + t * (0.07 + 0.03 * (k % 3)), 0.006, COPPER, segs=5)
    return b.done()


def path_for(i):
    x = SOCKETS[i]
    side = 1 if x > 0 else -1
    reach = [2.7, 1.6, 0.6, 0.6, 1.6, 2.7][i]
    p0 = Vector((x, -0.2, -HH - 0.4))
    p1 = p0 + Vector((side * 0.35 * reach, -0.15, -1.0))
    p2 = Vector((x + side * reach, -0.35 - 0.1 * (i % 2), FLOOR + 1.4 + 0.3 * (i % 3)))
    p3 = Vector((x + side * (reach + 0.55), -0.4, FLOOR + 0.14))
    return bezier(p0, p1, p2, p3, 80)


tentacles = []
for i in range(6):
    ob = tentacle(f"WC_Tentacle_{i}", path_for(i))
    tentacles.append(ob)
    objects[ob.name] = ob
objects["WC_Dmg1_Stump"] = tentacle("WC_Dmg1_Stump", path_for(1), snap_at=0.6)

# ---------------- cables ----------------
b = Builder("WC_Cables")
for x in (-0.34, -0.11, 0.11, 0.34):
    z = Z1 + 0.1 - abs(x) * 0.35
    b.sweep([Vector((x, 0, z)), Vector((x * 1.4, 0.05, z + 2.0)), Vector((x * 2.0, 0.1, z + 4.5))], 0.055, CABLE, sides=10)
    for k in range(3):
        zc = z + 0.6 + k * 1.1
        b.cyl((x * (1 + 0.2 * (k + 0.5)), 0.04, zc), (x * (1 + 0.2 * (k + 0.5)), 0.04, zc + 0.08), 0.075, STEEL, segs=10)
objects["WC_Cables"] = b.done()

b = Builder("WC_Dmg2_Cable")   # a snapped cable: hanging down past the mantle's side, frayed
b.sweep([Vector((-1.1, 0.0, 6.4)), Vector((-1.35, -0.05, 5.0)), Vector((-1.45, -0.15, 3.9))], 0.05, CABLE, sides=10)
for k in range(6):
    a = 2 * math.pi * k / 6
    b.cyl((-1.45, -0.15, 3.9), (-1.45 + 0.04 * math.cos(a), -0.15 + 0.04 * math.sin(a), 3.78 - 0.03 * (k % 2)), 0.006, COPPER, segs=5)
objects["WC_Dmg2_Cable"] = b.done()

b = Builder("WC_Dmg3_EyeCrack")   # cracks across the eye's glass, just in front of it
for (x0, z0), (x1, z1) in (((-0.1, 0.05), (0.32, 0.4)), ((-0.1, 0.05), (-0.5, 0.22)), ((-0.1, 0.05), (0.05, -0.55)), ((0.32, 0.4), (0.5, 0.36)),
                           ((-0.5, 0.22), (-0.6, -0.1)), ((0.05, -0.55), (0.3, -0.5))):
    d = Vector((x1 - x0, z1 - z0))
    n = Vector((-d.y, d.x)).normalized() * 0.008
    b.prism([(x0 + n.x, z0 + n.y), (x1 + n.x, z1 + n.y), (x1 - n.x, z1 - n.y), (x0 - n.x, z0 - n.y)], yf - 0.24, yf - 0.2, mat("WC_GlassCrack", (0.9, 0.9, 0.95), 0, 0.2, emit=(1, 0.8, 0.9), strength=1.5))
objects["WC_Dmg3_EyeCrack"] = b.done()

bpy.ops.wm.save_as_mainfile(filepath=blend_path)
for name, ob in objects.items():
    print(f"WATCHER_CERAMIC {name}: verts={len(ob.data.vertices)}")
print("WATCHER_CERAMIC wrote", blend_path)

# ---------------- renders ----------------
if not render_dir:
    sys.exit(0)
os.makedirs(render_dir, exist_ok=True)
sc = scene
sc.render.engine = "CYCLES"; sc.cycles.samples = 64; sc.cycles.device = "CPU"
sc.view_settings.view_transform = "AgX"
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.012, 0.013, 0.016, 1)
floor_m = mat("sheet_floor", (0.05, 0.05, 0.055), 0.0, 0.9)
bpy.ops.mesh.primitive_plane_add(size=300, location=(0, 0, FLOOR))
bpy.context.active_object.data.materials.append(floor_m)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.18, segments=32, ring_count=16, location=(3.6, -0.6, FLOOR + 0.18))
ball = bpy.context.active_object; ball.data.materials.append(mat("sheet_ball", (0.62, 0.64, 0.66), 1.0, 0.3)); bpy.ops.object.shade_smooth()
cam_d = bpy.data.cameras.new("cam"); cam_d.clip_end = 1000; cam = bpy.data.objects.new("cam", cam_d); sc.collection.objects.link(cam); sc.camera = cam


def light(name, kind, loc, energy, rgb, size=0.5, aim=None):
    l = bpy.data.lights.new(name, kind); l.energy = energy; l.color = rgb
    if kind == "SUN":
        l.angle = math.radians(5)
    else:
        l.shadow_soft_size = size
    o = bpy.data.objects.new(name, l); sc.collection.objects.link(o); o.location = loc
    if aim:
        o.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


light("key", "SUN", (0, 0, 0), 3.0, (0.9, 0.94, 1.0), aim=(0.5, 1.0, -0.6))
light("rim", "SUN", (0, 0, 0), 2.0, (0.8, 0.85, 1.0), aim=(-0.6, -1.0, -0.3))
light("fill", "SUN", (0, 0, 0), 0.5, (0.7, 0.75, 0.85), aim=(-1.0, 0.4, -0.2))
eye_light = light("eye", "POINT", (0, -1.6, 0), 120, MAGENTA, size=0.4)

DAMAGE = [o for n, o in objects.items() if n.startswith("WC_Dmg")]


def state(level):
    """0 intact, 1 after two tentacles (crack, stump, a dead side lens), 2 after four (flickering iris, snapped cable),
    3 final (cracked eye)."""
    for o in DAMAGE:
        o.hide_render = True
    lens_objs[1].data.materials[0] = LENS
    tentacles[1].hide_render = False
    tentacles[4].hide_render = False
    PUPIL.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 12.0
    if level >= 1:
        objects["WC_Dmg1_Crack"].hide_render = False
        objects["WC_Dmg1_Stump"].hide_render = False
        tentacles[1].hide_render = True
        lens_objs[1].data.materials[0] = LENS_DEAD
    if level >= 2:
        objects["WC_Dmg2_Cable"].hide_render = False
        tentacles[4].hide_render = True
        PUPIL.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 4.0   # the flicker's low point
    if level >= 3:
        objects["WC_Dmg3_EyeCrack"].hide_render = False
        PUPIL.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 1.5


def shoot(name, loc, target, lens=50, res=(900, 1200), ortho=None):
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


iris(1.0)
state(0)
c = Vector((0, 0, 0.6))
shoot("wc_front.png", (0, -30, 0.6), c, res=(900, 1200), ortho=11.5)
shoot("wc_q34.png", (-12.5, -21, 3.2), (0, 0, 0.5), lens=55)
shoot("wc_side.png", (30, 0, 0.6), c, res=(900, 1200), ortho=11.5)
# the iris: open (watching), half (charging), closed (the pinpoint on the Eye Blast tell)
ball.hide_render = True
for k, (name, o, glow) in enumerate((("wc_iris_open.png", 1.0, 12), ("wc_iris_charge.png", 0.45, 20), ("wc_iris_closed.png", 0.0, 40))):
    iris(o)
    PUPIL.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = glow
    eye_light.data.energy = 60 + 60 * k
    shoot(name, (0, -8, 0.0), (0, 0, 0.0), lens=85, res=(700, 700))
iris(1.0)
eye_light.data.energy = 120
for lv in (1, 2, 3):
    state(lv)
    if lv == 2:
        iris(0.7)
    shoot(f"wc_damage{lv}.png", (-6, -19, 1.2), (0, 0, 0.6), lens=50, res=(900, 1200))
state(0)
iris(1.0)
