"""Builds the Rivet droid (model sheet "3D concept v2", Docs/Rivet_Model_Sheet.png) and exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_rivet.py -- <project_root>

Writes:
  Art/Blender/Rivet.blend        editable source (outside Assets/ so Unity doesn't need Blender to import it)
  Assets/Art/Models/Rivet.fbx    what the game uses

Design: a 36 cm steel ball-bearing droid. Brushed steel shell in four panels with a chipped yellow/black chevron band
round the equator, a magnet emitter with copper coils on the back and a charging-port hatch on the right side. On the
front, a steel face plate flush with the shell, carrying the band across to the lens ring, with eight hex rivets,
frames a blue-glowing lens behind a six-blade iris and two articulated eyelid shutters; a bent antenna sits on top
with a status light that always matches the eye (the eye colour shows Rivet's state).

The model faces the camera along Blender -Y, up is +Z. Exported objects:
  Rivet_Body       the shell: rolls (spins about the view axis)
  Rivet_Core       the face plate, lens and antenna: stays upright so the eye never turns
    Rivet_LidTop     eyelid shutters, children of the core. Each is a patch of a sphere centred on the droid and
    Rivet_LidBottom  rotates about the X axis through the centre to open and close (modelled in the neutral pose).
"""
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

R = 0.18                  # shell radius (= Unity units)
RF = 0.1832               # face plate surface: flush with the shell, just proud of the band and seams (<=0.1817)
HOLE = 15.0               # lens opening, degrees from the front pole
RL = 0.1826               # eyelid shutters ride on this sphere, just behind the plate
RI = 0.1821               # iris backplate (just outside the shell, its band and seams, so they never show through)
RA = 0.18245              # aperture blades: between the hex core (RI + 0.0002) and the eyelids (RL)
APERTURE_TILT = 19.0      # degrees each blade is swung out from the lens axis when open
APERTURE_SPIN = 30.0      # degrees the blades turn about the lens axis as they open

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "Rivet.blend")
fbx_path = os.path.join(root, "Assets", "Art", "Models", "Rivet.fbx")
os.makedirs(os.path.dirname(blend_path), exist_ok=True)
os.makedirs(os.path.dirname(fbx_path), exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene


def srgb(h):
    """Hex colour to linear RGB for Blender."""
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def material(name, hexcol, metallic=0.0, rough=0.5, emit=None, strength=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get("Principled BSDF")
    rgb = srgb(hexcol)
    bsdf.inputs["Base Color"].default_value = (*rgb, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = rough
    if emit:
        bsdf.inputs["Emission Color"].default_value = (*srgb(emit), 1.0)
        bsdf.inputs["Emission Strength"].default_value = strength
    m.diffuse_color = (*rgb, 1.0)
    return m


# palette from the model sheet
SHELL = material("Rivet_Shell", "9EA3A8", 1.0, 0.35)
SEAM = material("Rivet_Seam", "1A1B1D", 0.6, 0.6)
YEL = material("Rivet_HazardYellow", "F29E1A", 0.1, 0.5)
BLK = material("Rivet_HazardBlack", "0F0E0D", 0.1, 0.55)
PLATE = material("Rivet_FacePlate", "5C6168", 0.9, 0.4)
BEZEL = material("Rivet_Bezel", "121314", 0.8, 0.3)
COPPER = material("Rivet_Copper", "C76B38", 1.0, 0.35)
CORE = material("Rivet_Core", "4CB8FF", 0.0, 0.1, emit="4CB8FF", strength=3.0)       # the eye glows blue
STATUS = material("Rivet_Status", "4CB8FF", 0.0, 0.3, emit="4CB8FF", strength=4.0)   # antenna light matches the eye
PORT = material("Rivet_Port", "6FE3FF", 0.0, 0.3, emit="6FE3FF", strength=3.0)


class Builder:
    def __init__(self, name, mats):
        self.name, self.mats = name, mats
        self.bm = bmesh.new()

    def idx(self, m):
        return self.mats.index(m)

    def tag(self, faces, m, smooth=True):
        for f in faces:
            f.material_index = self.idx(m)
            f.smooth = smooth

    @staticmethod
    def faces_of(geom):
        return {f for v in geom["verts"] for f in v.link_faces}

    def sphere_patch(self, radius, keep, m, u=64, v=32, pole="Z"):
        """Part of a sphere centred on the droid. pole='Y' puts the rings around the front pole (-Y)."""
        mat = Matrix.Rotation(math.radians(90), 4, "X") if pole == "Y" else Matrix.Identity(4)
        if pole == "-Y":
            mat = Matrix.Rotation(math.radians(-90), 4, "X")
        geom = bmesh.ops.create_uvsphere(self.bm, u_segments=u, v_segments=v, radius=radius, matrix=mat)
        faces = self.faces_of(geom)
        drop = [f for f in faces if not keep(f.calc_center_median().normalized())]
        bmesh.ops.delete(self.bm, geom=drop, context="FACES")
        kept = [f for f in faces if f.is_valid]
        self.tag(kept, m)
        return kept

    def torus(self, center, axis, major, minor, m, segs=48, ring=8):
        rot = Vector(axis).normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        T = Matrix.Translation(center) @ rot
        vs = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            for j in range(ring):
                b = 2 * math.pi * j / ring
                p = Vector(((major + minor * math.cos(b)) * math.cos(a), (major + minor * math.cos(b)) * math.sin(a), minor * math.sin(b)))
                vs.append(self.bm.verts.new(T @ p))
        faces = []
        for i in range(segs):
            for j in range(ring):
                i2, j2 = (i + 1) % segs, (j + 1) % ring
                faces.append(self.bm.faces.new((vs[i * ring + j], vs[i2 * ring + j], vs[i2 * ring + j2], vs[i * ring + j2])))
        bmesh.ops.recalc_face_normals(self.bm, faces=faces)
        self.tag(faces, m)
        return faces

    def cyl(self, a, b, r, m, segs=10, smooth=True):
        a, b = Vector(a), Vector(b)
        d = b - a
        rot = d.normalized().to_track_quat("Z", "Y").to_matrix().to_4x4()
        geom = bmesh.ops.create_cone(self.bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=d.length,
                                     matrix=Matrix.Translation((a + b) / 2) @ rot)
        f = self.faces_of(geom)
        self.tag(f, m, smooth)
        return f

    def ball(self, c, r, m, scale=(1, 1, 1), u=16, v=10):
        geom = bmesh.ops.create_uvsphere(self.bm, u_segments=u, v_segments=v, radius=r,
                                         matrix=Matrix.Translation(c) @ Matrix.Diagonal((*scale, 1)))
        f = self.faces_of(geom)
        self.tag(f, m)
        return f

    def grid_patch(self, radius, theta_lo, theta_hi, m, n_psi=96, n_t=10):
        """A ring-shaped patch round the front pole, from polar angle theta_lo to theta_hi(psi) (degrees), so its
        outline is smooth rather than following the sphere's rings."""
        rows = []
        for i in range(n_psi):
            psi = 2 * math.pi * i / n_psi
            hi = theta_hi(psi)
            row = []
            for j in range(n_t + 1):
                th = math.radians(theta_lo + (hi - theta_lo) * j / n_t)
                row.append(self.bm.verts.new(Vector((math.sin(th) * math.cos(psi), -math.cos(th), math.sin(th) * math.sin(psi))) * radius))
            rows.append(row)
        faces = []
        for i in range(n_psi):
            r0, r1 = rows[i], rows[(i + 1) % n_psi]
            for j in range(n_t):
                f = self.bm.faces.new((r0[j], r1[j], r1[j + 1], r0[j + 1]))
                f.normal_update()
                if f.normal.dot(f.calc_center_median()) < 0:
                    f.normal_flip()
                faces.append(f)
        self.tag(faces, m)
        return faces

    def surface_box(self, n, along, size, radius, m):
        """A small box sitting on the sphere at direction n; 'along' is its long tangent direction."""
        n = Vector(n).normalized()
        u = (Vector(along) - n * Vector(along).dot(n)).normalized()
        w = n.cross(u)
        rot = Matrix((u, w, n)).transposed().to_4x4()
        geom = bmesh.ops.create_cube(self.bm, size=1.0,
                                     matrix=Matrix.Translation(n * radius) @ rot @ Matrix.Diagonal((*size, 1)))
        f = self.faces_of(geom)
        self.tag(f, m, smooth=False)
        return f

    def rim(self, faces, target_radius, is_mine, outward):
        """Extrude the boundary edges of a patch (those is_mine selects) down to target_radius, giving it thickness.
        outward: wall normals point away from the Y axis (True) or toward it (False)."""
        fs = set(faces)
        edges = [e for e in self.bm.edges if e.is_boundary and any(f in fs for f in e.link_faces)
                 and is_mine(((e.verts[0].co + e.verts[1].co) / 2).normalized())]
        ext = bmesh.ops.extrude_edge_only(self.bm, edges=edges)
        for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]:
            v.co = v.co.normalized() * target_radius
        walls = [g for g in ext["geom"] if isinstance(g, bmesh.types.BMFace)]
        for f in walls:
            c = f.calc_center_median()
            radial = Vector((c.x, 0, c.z))
            if (f.normal.dot(radial) > 0) != outward:
                f.normal_flip()
            f.material_index = faces[0].material_index
            f.smooth = False
        return walls

    def done(self, parent=None, origin=None):
        if origin is not None:
            for v in self.bm.verts:
                v.co -= Vector(origin)
        me = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.mats:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        if origin is not None:
            ob.location = Vector(origin)
        if parent:
            ob.parent = parent
        return ob


def front_angle(d):
    return math.degrees(math.acos(max(-1.0, min(1.0, -d.y))))


def elev(d):
    return math.degrees(math.atan2(d.z, -d.y))


def azim(d):
    return math.degrees(math.atan2(d.x, -d.y))


# ================= shell (rolls) =================
b = Builder("Rivet_Body", [SHELL, SEAM, YEL, BLK, PLATE, COPPER, PORT])
BAND = math.radians(9.5)
b.sphere_patch(R, lambda d: abs(math.asin(d.z)) > BAND - 0.001, SHELL, u=64, v=38)

# hazard band: a slightly proud ring of diagonal chevrons round the equator, with a few chips of bare steel
# the chips of bare steel are their own mesh (Rivet_Chips, a child of the body) since v0.13.7, so the intro can hide them: they are the shiny studs
# round his middle that Matt asked to lose in the intro close-up; the game's Rivet shows them as before
chips = Builder("Rivet_Chips", [SHELL])
RB = R * 1.006
ZB = RB * math.sin(BAND)
NSTRIPE = 48
SW = 2 * math.pi / NSTRIPE          # each stripe's width in radians of longitude
for k in range(NSTRIPE):
    vs = []
    for j in range(7):              # up the band
        z = -ZB + 2 * ZB * j / 6
        rr = math.sqrt(RB * RB - z * z)
        shear = (z / ZB) * SW * 0.9 # leaning chevrons
        vs.append([b.bm.verts.new((rr * math.cos(k * SW + SW * i / 3 + shear), rr * math.sin(k * SW + SW * i / 3 + shear), z))
                   for i in range(4)])
    faces = []
    for j in range(6):
        for i in range(3):
            f = b.bm.faces.new((vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i]))
            f.normal_update()
            if f.normal.dot(f.calc_center_median()) < 0:
                f.normal_flip()
            faces.append(f)
    b.tag(faces, YEL if k % 2 == 0 else BLK)
    if k % 7 == 3:                  # a chip of bare steel knocked out of the paint
        chips.ball(Vector((math.cos(k * SW + SW / 2), math.sin(k * SW + SW / 2), 0.12)).normalized() * RB, 0.006, SHELL, scale=(1, 1, 0.35))
b.torus((0, 0, R * math.sin(BAND)), (0, 0, 1), R * math.cos(BAND) + 0.0012, 0.0016, SEAM, segs=96, ring=6)
b.torus((0, 0, -R * math.sin(BAND)), (0, 0, 1), R * math.cos(BAND) + 0.0012, 0.0016, SEAM, segs=96, ring=6)

# panel seams: four panels split front-to-back and side-to-side, plus a seam low on the shell
b.torus((0, 0, 0), (1, 0, 0), R + 0.0004, 0.0013, SEAM, segs=96, ring=6)
b.torus((0, 0, 0), (0, 1, 0), R + 0.0004, 0.0013, SEAM, segs=96, ring=6)
z = -R * 0.55
b.torus((0, 0, z), (0, 0, 1), math.sqrt(R * R - z * z) + 0.0004, 0.0013, SEAM, segs=96, ring=6)

# magnet emitter on the back: gunmetal housing, copper coils, vent slots either side
hous = b.sphere_patch(R * 1.022, lambda d: d.y > math.cos(math.radians(34)), PLATE, u=64, v=48, pole="-Y")
b.rim(hous, R * 0.995, lambda d: True, outward=True)
for r in (0.052, 0.038):
    y = math.sqrt((R * 1.03) ** 2 - r * r)
    b.torus((0, y, 0), (0, 1, 0), r, 0.0058, COPPER, segs=48, ring=8)
b.ball((0, R * 1.0, 0), 0.026, PLATE, scale=(1, 0.55, 1))
b.ball((0, R * 1.0 + 0.012, 0), 0.012, COPPER, scale=(1, 0.6, 1))
for side in (-1, 1):
    for k in range(7):
        zz = -0.045 + k * 0.015
        n = Vector((side * 0.072, 0, zz))
        n.y = math.sqrt(1 - (n.x / (R * 1.022)) ** 2 - (zz / (R * 1.022)) ** 2) * R * 1.022
        b.surface_box(n, (1, 0, 0), (0.028, 0.0045, 0.004), R * 1.024, SEAM)

# charging-port hatch on the right side, below the band, with its cyan light
n = Vector((1, 0.05, -0.32)).normalized()    # +X: the side the turnaround calls "right side"
up = Vector((0, 0, 1))
u = (up - n * up.dot(n)).normalized()
w = n.cross(u)
for off, along, size in ((u * 0.024, w, (0.052, 0.003, 0.003)), (-u * 0.024, w, (0.052, 0.003, 0.003)),
                         (w * 0.024, u, (0.052, 0.003, 0.003)), (-w * 0.024, u, (0.052, 0.003, 0.003))):
    b.surface_box((n * R + off).normalized(), along, size, R + 0.0008, SEAM)
b.ball(n * (R + 0.002), 0.0075, PORT, scale=(1, 1, 1))
body = b.done()
chips_ob = chips.done(parent=body)

# ================= core: face plate, lens, iris, antenna (stays upright) =================
c = Builder("Rivet_Core", [SHELL, BEZEL, CORE, SEAM, PLATE, YEL, BLK])


def plate_edge(psi):
    lim_e = 40 if math.sin(psi) > 0 else 46
    return 1 / math.sqrt((math.cos(psi) / 42) ** 2 + (math.sin(psi) / lim_e) ** 2)


# the face plate is the same brushed steel as the shell (a gunmetal plate read as menacing)
plate = c.grid_patch(RF, HOLE, plate_edge, SHELL, n_psi=96, n_t=12)


def plate_pt(a, e, lift=0.0005):
    ar, er = math.radians(a), math.radians(e)
    return Vector((math.sin(ar) * math.cos(er), -math.cos(ar) * math.cos(er), math.sin(er))) * (RF + lift)


# the hazard band carries on across the plate from both sides, right up to the lens ring
# Each plate stripe is the body's stripe k (same longitudes, rows and lean), so at rest the two line up exactly;
# they're clipped to the plate between the lens ring and the plate edge, on each side.
def wrap(a):
    return (a + 180) % 360 - 180


for side in (-1, 1):
    for k in range(NSTRIPE):
        if abs(wrap(math.degrees(k * SW) + 90)) > 60:
            continue                         # stripes nowhere near the front
        vs = []
        for j in range(7):
            z = -ZB + 2 * ZB * j / 6
            e = math.degrees(math.asin(z / RB))
            shear = (z / ZB) * SW * 0.9
            lo = math.sqrt(max(0.0, 15.5 ** 2 - e * e))                              # tucked under the bezel
            hi = 42 * math.sqrt(max(0.0, 1 - (e / (40 if e > 0 else 46)) ** 2)) - 0.6  # just inside the plate edge
            row = []
            for i in range(4):
                a = wrap(math.degrees(k * SW + SW * i / 3 + shear) + 90)              # longitude from the front
                a = min(max(a, lo), hi) if side > 0 else max(min(a, -lo), -hi)
                row.append(c.bm.verts.new(plate_pt(a, e, 0.0009)))
            vs.append(row)
        faces = []
        for j in range(6):
            for i in range(3):
                quad = (vs[j][i], vs[j][i + 1], vs[j + 1][i + 1], vs[j + 1][i])
                if (quad[1].co - quad[0].co).length < 1e-6 and (quad[2].co - quad[3].co).length < 1e-6:
                    continue                 # fully clamped at an end: nothing to draw
                f = c.bm.faces.new(quad)
                f.normal_update()
                if f.normal.dot(f.calc_center_median()) < 0:
                    f.normal_flip()
                faces.append(f)
        c.tag(faces, YEL if k % 2 == 0 else BLK)


# the lower lip reads as a separate piece: a groove across the plate under the eye
for k in range(16):
    a0, a1 = -30 + k * 60 / 16, -30 + (k + 1) * 60 / 16
    c.cyl(plate_pt(a0, -27 + 2.5 * (a0 / 30) ** 2), plate_pt(a1, -27 + 2.5 * (a1 / 30) ** 2), 0.0016, SEAM, segs=6)
c.rim(plate, R * 0.998, lambda d: front_angle(d) > HOLE + 4, outward=True)    # plate thickness at its edge
c.rim(plate, RL + 0.0003, lambda d: front_angle(d) <= HOLE + 4, outward=False)  # the lens socket

# eight hex rivets round the plate: their own mesh (Rivet_Studs, a child of the core) since v0.13.5, so the intro's close-up can hide them
# (they clash with the faceplate animation there); the game's Rivet shows them exactly as before
studs = Builder("Rivet_Studs", [BEZEL])
for k in range(8):
    t = math.radians(k * 45 + 22.5)
    a, e = 34 * math.cos(t), 32 * math.sin(t) if math.sin(t) > 0 else 37 * math.sin(t)
    d = Vector((math.sin(math.radians(a)) * math.cos(math.radians(e)), -math.cos(math.radians(a)) * math.cos(math.radians(e)), math.sin(math.radians(e))))
    studs.cyl(d * (RF - 0.001), d * (RF + 0.006), 0.0085, BEZEL, segs=6, smooth=False)
    studs.ball(d * (RF + 0.006), 0.006, BEZEL, scale=(1, 1, 0.5))

# lens bezel ring round the opening
hr = RF * math.sin(math.radians(HOLE))
c.torus((0, -RF * math.cos(math.radians(HOLE)) - 0.001, 0), (0, 1, 0), hr + 0.002, 0.0065, BEZEL, segs=48, ring=10)

# iris: a dark backplate with six blade edges and a hexagonal amber core. With the plate flush, the whole lens
# stack is only a few mm deep, so everything here lies on spheres just under the eyelids (RL).
c.sphere_patch(RI, lambda d: front_angle(d) < HOLE + 6, BEZEL, u=48, v=48, pole="Y")
for k in range(6):
    t = math.radians(k * 60 + 15)
    p0 = Vector((math.cos(t) * 0.030, 0, math.sin(t) * 0.030))
    p1 = Vector((math.cos(t + 0.55) * 0.047, 0, math.sin(t + 0.55) * 0.047))
    mid = (p0 + p1) / 2
    n = Vector((mid.x, -math.sqrt(RI * RI - mid.length_squared), mid.z))
    c.surface_box(n, p1 - p0, ((p1 - p0).length, 0.0014, 0.0002), RI + 0.0001, SEAM)
HEX_APO = 0.029 * math.cos(math.radians(30))


def hex_edge(psi):
    r = HEX_APO / math.cos(math.radians((math.degrees(psi) % 60) - 30))
    return math.degrees(math.asin(r / RI))


c.grid_patch(RI + 0.0002, 0.05, hex_edge, CORE, n_psi=72, n_t=4)

# antenna: a mount on the crown and a rod bent in the crate fall, with the red status light
c.cyl((0, 0, R - 0.006), (0, 0, R + 0.012), 0.014, PLATE, segs=12)
c.ball((0, 0, R + 0.013), 0.008, BEZEL)
core = c.done()

# the rod and its light are their own object, pivoting on the mount ball, so the cutscenes can spring it
k1, k2 = Vector((0, 0, R + 0.013)), Vector((-0.012, 0.004, R + 0.055))
k3 = Vector((-0.032, 0.0, R + 0.105))
ant = Builder("Rivet_Antenna", [BEZEL, STATUS])
ant.cyl(k1, k2, 0.0035, BEZEL, segs=8)
ant.ball(k2, 0.0045, BEZEL)
ant.cyl(k2, k3, 0.0032, BEZEL, segs=8)
ant.ball(k3 + (k3 - k2).normalized() * 0.008, 0.011, STATUS, u=16, v=10)
antenna = ant.done(parent=core, origin=k1)

# ================= aperture blades (model sheet v3.2) =================
# Six blades with spiral edges that meet in a pinwheel over the lens when closed. Each is a patch of the RA sphere
# (so turning it about any axis through the droid's centre keeps it on the sphere) between thin dark gaps.
APERTURE = material("Rivet_Aperture", "2B2D31", 0.85, 0.45)
LENS_AXIS = Vector((0, -1, 0))
TH_MAX, TWIST, GAP = 18.5, 34.0, 0.7    # closed reach (degrees from the lens axis), spiral twist of the edges, gap


def blade(k):
    bb = Builder(f"Rivet_Aperture{k}", [APERTURE])
    NT, NP = 10, 8
    vs = []
    for i in range(NT + 1):
        th = 0.35 + (TH_MAX - 0.35) * i / NT
        sw = TWIST * th / TH_MAX
        for j in range(NP + 1):
            ps = 60 * k + GAP / 2 + sw + (60 - GAP) * j / NP
            tr, pr = math.radians(th), math.radians(ps)
            vs.append(bb.bm.verts.new(Vector((math.sin(tr) * math.cos(pr), -math.cos(tr), math.sin(tr) * math.sin(pr))) * RA))
    faces = []
    for i in range(NT):
        for j in range(NP):
            f = bb.bm.faces.new((vs[i * (NP + 1) + j], vs[i * (NP + 1) + j + 1], vs[(i + 1) * (NP + 1) + j + 1], vs[(i + 1) * (NP + 1) + j]))
            f.normal_update()
            if f.normal.dot(f.calc_center_median()) < 0:
                f.normal_flip()
            faces.append(f)
    bb.tag(faces, APERTURE)
    # open it: swing it out from the lens axis along its centre line, then turn it about the axis
    mid = math.radians(60 * k + 30 + TWIST * 0.6)
    radial = Vector((math.cos(mid), 0, math.sin(mid)))
    tilt = Matrix.Rotation(math.radians(APERTURE_TILT), 4, LENS_AXIS.cross(radial))
    spin = Matrix.Rotation(math.radians(APERTURE_SPIN), 4, LENS_AXIS)
    bmesh.ops.transform(bb.bm, matrix=spin @ tilt, verts=bb.bm.verts)
    return bb.done(parent=core)


blades = [blade(k) for k in range(6)]


# ================= eyelid shutters =================
def lid(name, e_edge, e_far, half_az, curve):
    """A shutter on the RL sphere from its edge at elevation e_edge (curving by 'curve' degrees at the sides)
    to e_far, spanning +/-half_az. Pivot: the droid's centre."""
    lb = Builder(name, [PLATE, BEZEL])
    NA, NE = 17, 9
    vs = []
    for i in range(NA):
        a = -half_az + 2 * half_az * i / (NA - 1)
        edge = e_edge + curve * (a / half_az) ** 2
        for j in range(NE):
            e = edge + (e_far - edge) * j / (NE - 1)
            ar, er = math.radians(a), math.radians(e)
            vs.append(lb.bm.verts.new(Vector((math.sin(ar) * math.cos(er), -math.cos(ar) * math.cos(er), math.sin(er))) * RL))
    faces = []
    for i in range(NA - 1):
        for j in range(NE - 1):
            f = lb.bm.faces.new((vs[i * NE + j], vs[(i + 1) * NE + j], vs[(i + 1) * NE + j + 1], vs[i * NE + j + 1]))
            f.normal_update()
            if f.normal.dot(f.calc_center_median()) < 0:
                f.normal_flip()
            faces.append(f)
    lb.tag(faces, PLATE)
    edge_faces = [f for f in faces if any(v in [vs[i * NE] for i in range(NA)] for v in f.verts)]
    lb.tag(edge_faces, BEZEL)          # a dark lip along the closing edge
    bmesh.ops.solidify(lb.bm, geom=faces, thickness=0.0003)
    return lb.done(parent=core)


# neutral pose: lids relaxed, the top one just over the lens's upper rim and the bottom one under its lower rim
lid_top = lid("Rivet_LidTop", 9.0, 30.0, 24.0, -3.0)      # kept inside the plate even fully open (+10 deg)
lid_bot = lid("Rivet_LidBottom", -11.0, -30.0, 24.0, 3.0)

studs_ob = studs.done(parent=core)
objects = (body, chips_ob, core, studs_ob, lid_top, lid_bot, antenna, *blades)
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

# The FBX exporter maps Blender -Y to Unity +Z, but the game camera looks down +Z from -Z.
# Turn the meshes 180 degrees about Z for export only, so Rivet's front lands on Unity -Z.
flip = Matrix.Rotation(math.pi, 4, "Z")
for ob in objects:
    ob.data.transform(flip)
    ob.location = flip @ ob.location   # off-centre pivots (the antenna) turn with the meshes

bpy.ops.object.select_all(action="DESELECT")
for ob in objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.export_scene.fbx(
    filepath=fbx_path,
    use_selection=True,
    object_types={"MESH"},
    apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_UNITS",
    bake_space_transform=True,
    axis_forward="-Z",
    axis_up="Y",
    mesh_smooth_type="FACE",
    use_mesh_modifiers=True,
    add_leaf_bones=False,
    bake_anim=False,
)

for ob in objects:
    d = ob.dimensions
    print(f"RIVET_EXPORT {ob.name}: verts={len(ob.data.vertices)} dims=({d.x:.3f},{d.y:.3f},{d.z:.3f})")
print(f"RIVET_EXPORT wrote {fbx_path}")
