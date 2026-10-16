"""Builds the Act Two "The Devastation" city prop kit and exports it for Unity.

Run headless:
  blender --background --factory-startup --python Tools/Blender/build_city_props.py -- <project_root>

Writes:
  Art/Blender/CityProps.blend                 editable source
  Assets/Resources/RivetCity/CityProps.fbx    one top-level object per prop, looked up by name at runtime
                                              (Resources.Load); the import has Read/Write on so the game can
                                              box-project UVs (no UVs are authored here)

Units are metres = Unity units (100 game px = 1 m). Fronts face the camera along Blender -Y. In Unity, +X is the same
as Blender +X here (the 180 degree export turn and the FBX handedness flip cancel on X), up is +Y, the camera side -Z.
Pivots, per object (the game's collision is authored to these profiles, (x, height) in metres from the pivot):
  Wreck_Car      bottom-left (rear end) at ground, hood at +X. Profile (0,0) (0,0.80) (0.80,0.82) (1.20,1.35)
                 (2.50,1.35) (3.10,0.88) (4.20,0.82) (4.20,0); depth ~1.8 centred on 0
  Wreck_Van      bottom-left (rear of the cargo box), cab at +X. Profile (0,0) (0,2.50) (4.50,2.50) (4.50,1.90)
                 (5.60,1.90) (6.00,1.20) (6.40,1.10) (6.40,0); depth ~2.2
  Wreck_Bus      bottom-left, front at +X. Box 10.0 x 2.70; depth ~2.5
  Debris_ChunkA  centre (concrete ~0.60 x 0.45, bent rebar)
  Debris_ChunkB  centre (concrete ~0.45 x 0.35, twisted steel plate)
  Ruin_Facade    bottom-left, width 4.0 along +X, ~7 m tall, ~0.6 deep centred on 0 (backdrop)
  Ruin_Facade2   bottom-left, width 4.0, ~5 m tall, leaning slabs (backdrop)
  Ruin_Column    bottom centre, 0.4 m square, ~2.5 m of concrete with rebar splaying from the snapped top
  Street_Lamp    bottom centre, bent post ~4 m tall, head drooping toward +X
Materials all start with City_ (starting looks in Assets/Editor/RivetArtTools.cs, Looks table).
No two faces are coplanar: overlays sit a few mm proud of what they cover.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

root = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else os.getcwd()
blend_path = os.path.join(root, "Art", "Blender", "CityProps.blend")
fbx_path = os.path.join(root, "Assets", "Resources", "RivetCity", "CityProps.fbx")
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


def rot(axis, deg):
    return Matrix.Rotation(math.radians(deg), 4, axis)


class Builder:
    """Collects bmesh geometry with per-face material slots, then makes one object."""

    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.slots = []

    def slot(self, m):
        if m not in self.slots:
            self.slots.append(m)
        return self.slots.index(m)

    def _faces(self, faces, m, smooth=False):
        idx = self.slot(m)
        for f in faces:
            f.material_index = idx
            f.smooth = smooth

    def _tag(self, geom, m, smooth=False):
        self._faces({f for v in geom["verts"] for f in v.link_faces}, m, smooth)

    def box(self, center, size, m, rot=None):
        mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*size, 1))
        g = bmesh.ops.create_cube(self.bm, size=1.0, matrix=mtx)
        self._tag(g, m)
        return g

    def span(self, x0, x1, y0, y1, z0, z1, m, mtx=None):
        """Axis-aligned box from extents, optionally transformed afterwards."""
        g = self.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), m)
        if mtx:
            bmesh.ops.transform(self.bm, matrix=mtx, verts=g["verts"])
        return g

    def cyl(self, center, r, depth, m, axis="Z", segs=16, r2=None, smooth=True):
        rr = {"Z": Matrix.Identity(4), "X": Matrix.Rotation(math.pi / 2, 4, "Y"), "Y": Matrix.Rotation(math.pi / 2, 4, "X")}[axis]
        g = bmesh.ops.create_cone(self.bm, cap_ends=True, cap_tris=False, segments=segs, radius1=r, radius2=r if r2 is None else r2,
                                  depth=depth, matrix=Matrix.Translation(center) @ rr)
        self._tag(g, m, smooth)
        return g

    def torus(self, center, major, minor, m, segs=16, ring=6, rot=None):
        verts = []
        for i in range(segs):
            a = 2 * math.pi * i / segs
            for j in range(ring):
                b = 2 * math.pi * j / ring
                verts.append(self.bm.verts.new(Vector(((major + minor * math.cos(b)) * math.cos(a), minor * math.sin(b),
                                                       (major + minor * math.cos(b)) * math.sin(a)))))
        faces = []
        for i in range(segs):
            for j in range(ring):
                faces.append(self.bm.faces.new((verts[i * ring + j], verts[((i + 1) % segs) * ring + j],
                                                verts[((i + 1) % segs) * ring + (j + 1) % ring], verts[i * ring + (j + 1) % ring])))
        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(center) @ (rot or Matrix.Identity(4)), verts=verts)
        self._faces(faces, m, True)

    def prism(self, pts, a0, a1, m, axis="Y", mtx=None):
        """Extrudes a 2D outline. axis Y: pts are (x, z), extruded y a0..a1. axis X: pts are (y, z), extruded x a0..a1."""
        def v3(p, a):
            return Vector((p[0], a, p[1])) if axis == "Y" else Vector((a, p[0], p[1]))
        front = [self.bm.verts.new(v3(p, a0)) for p in pts]
        back = [self.bm.verts.new(v3(p, a1)) for p in pts]
        faces = [self.bm.faces.new(front), self.bm.faces.new(back[::-1])]
        n = len(pts)
        for i in range(n):
            j = (i + 1) % n
            faces.append(self.bm.faces.new((front[i], back[i], back[j], front[j])))
        if mtx:
            bmesh.ops.transform(self.bm, matrix=mtx, verts=front + back)
        self._faces(faces, m)
        return front + back

    def sweep(self, pts, profile, m, twist=0.0, scale1=1.0, smooth=False):
        """Sweeps a closed 2D profile along a polyline (parallel-transported frame), capped at both ends."""
        pts = [Vector(p) for p in pts]
        n = len(pts)
        tans = []
        for i in range(n):
            if i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = (pts[i + 1] - pts[i]).normalized() + (pts[i] - pts[i - 1]).normalized()
            tans.append(t.normalized())
        ref = Vector((0, 0, 1)) if abs(tans[0].z) < 0.9 else Vector((1, 0, 0))
        nrm = (ref - tans[0] * ref.dot(tans[0])).normalized()
        rings = []
        for i in range(n):
            if i > 0:
                nrm = tans[i - 1].rotation_difference(tans[i]) @ nrm
                nrm = (nrm - tans[i] * nrm.dot(tans[i])).normalized()
            bi = tans[i].cross(nrm)
            k = i / (n - 1)
            a = twist * k
            s = 1.0 + (scale1 - 1.0) * k
            ca, sa = math.cos(a), math.sin(a)
            ring = []
            for (u, w) in profile:
                uu, ww = (u * ca - w * sa) * s, (u * sa + w * ca) * s
                ring.append(self.bm.verts.new(pts[i] + nrm * uu + bi * ww))
            rings.append(ring)
        faces = [self.bm.faces.new(rings[0][::-1]), self.bm.faces.new(rings[-1])]
        c = len(profile)
        for i in range(n - 1):
            for j in range(c):
                jj = (j + 1) % c
                faces.append(self.bm.faces.new((rings[i][j], rings[i + 1][j], rings[i + 1][jj], rings[i][jj])))
        self._faces(faces, m, smooth)

    def tube(self, pts, r, m, segs=6, r1=None):
        prof = [(r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs)) for k in range(segs)]
        self.sweep(pts, prof, m, scale1=(r1 / r) if r1 else 1.0)

    def block(self, x0, x1, y0, y1, z0, z1, m, amp, rng, n=3, down=False, top_m=None):
        """Box whose top (or bottom, down=True) is a broken, jagged grid of n x n cells."""
        top = []
        for i in range(n + 1):
            row = []
            for j in range(n + 1):
                x = x0 + (x1 - x0) * i / n
                y = y0 + (y1 - y0) * j / n
                if 0 < i < n:
                    x += rng.uniform(-0.25, 0.25) * (x1 - x0) / n
                if 0 < j < n:
                    y += rng.uniform(-0.25, 0.25) * (y1 - y0) / n
                row.append(self.bm.verts.new(Vector((x, y, z1 + rng.uniform(-amp, amp * 0.4)))))
            top.append(row)
        bot = [self.bm.verts.new(Vector(p)) for p in ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0))]
        faces = [self.bm.faces.new(bot[::-1])]
        for i in range(n):
            for j in range(n):
                faces.append(self.bm.faces.new((top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1])))
        top_faces = faces[1:]
        sides = (
            [bot[0], bot[1]] + [top[i][0] for i in range(n, -1, -1)],
            [bot[1], bot[2]] + [top[n][j] for j in range(n, -1, -1)],
            [bot[2], bot[3]] + [top[i][n] for i in range(n + 1)],
            [bot[3], bot[0]] + [top[0][j] for j in range(n + 1)],
        )
        for s in sides:
            faces.append(self.bm.faces.new(s))
        verts = bot + [v for row in top for v in row]
        if down:   # mirror about the box's mid-height so the jagged end is at the bottom
            zc = (z0 + z1) / 2
            for v in verts:
                v.co.z = 2 * zc - v.co.z
        self._faces(faces, m)
        if top_m:
            self._faces(top_faces, top_m)
        return verts

    def rock(self, center, half, m, rng, fresh=None, cuts=3, subdiv=2, rot=None):
        """Faceted concrete chunk: a jittered icosphere sliced by a few flat fracture planes (fresh = lighter)."""
        g = bmesh.ops.create_icosphere(self.bm, subdivisions=subdiv, radius=1.0)
        verts = g["verts"]
        planes = []
        for _ in range(cuts):
            nrm = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))).normalized()
            planes.append((nrm, rng.uniform(0.45, 0.75)))
        for v in verts:
            v.co *= rng.uniform(0.88, 1.08)
            for nrm, d in planes:
                o = v.co.dot(nrm)
                if o > d:
                    v.co -= nrm * (o - d)
        faces = {f for v in verts for f in v.link_faces}
        self._faces(faces, m)
        if fresh:
            for f in faces:
                f.normal_update()
                if any(f.normal.dot(nrm) > 0.97 for nrm, _ in planes):
                    f.material_index = self.slot(fresh)
        mtx = Matrix.Translation(center) @ (rot or Matrix.Identity(4)) @ Matrix.Diagonal((*half, 1))
        bmesh.ops.transform(self.bm, matrix=mtx, verts=verts)
        return verts

    def done(self):
        ngons = [f for f in self.bm.faces if len(f.verts) > 4]
        bmesh.ops.triangulate(self.bm, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces[:])
        me = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(me)
        self.bm.free()
        for m in self.slots:
            me.materials.append(m)
        ob = bpy.data.objects.new(self.name, me)
        scene.collection.objects.link(ob)
        return ob


def jag(p0, p1, n, amp, rng, saw=True):
    """Points from p0 toward p1 (p1 excluded) with a broken, sawtooth edge offset sideways by up to amp."""
    (x0, z0), (x1, z1) = p0, p1
    dx, dz = x1 - x0, z1 - z0
    ln = math.hypot(dx, dz)
    nx, nz = -dz / ln, dx / ln
    out = [(x0, z0)]
    for i in range(1, n):
        t = (i + rng.uniform(-0.3, 0.3)) / n
        o = rng.uniform(0.35, 1.0) * amp * ((1 if i % 2 else -1) if saw else rng.choice((-1, 1)))
        out.append((x0 + dx * t + nx * o, z0 + dz * t + nz * o))
    return out


def arch(cx, cz, r, zcut, n=8):
    """Wheel-arch points from the front side (larger x) over the top to the rear side, starting and ending at zcut."""
    a0 = math.asin(max(-1.0, min(1.0, (zcut - cz) / r)))
    return [(cx + r * math.cos(a0 + (math.pi - 2 * a0) * k / n), cz + r * math.sin(a0 + (math.pi - 2 * a0) * k / n))
            for k in range(n + 1)]


def bar(b, pts, rng, r=0.022, wob=0.0):
    """A length of rebar along pts (optionally wobbled), rusted."""
    if wob:
        pts = [pts[0]] + [(p[0] + rng.uniform(-wob, wob), p[1] + rng.uniform(-wob, wob), p[2] + rng.uniform(-wob, wob))
                          for p in pts[1:]]
    b.tube(pts, r, REBAR, segs=6)


def splay(b, base, length, rng, out_dir=None, r=0.022, droop=0.4):
    """One snapped bar sticking out of a break and bending away: base point, rough length, outward direction."""
    d = Vector(out_dir or (0, 0, 1)).normalized()
    side = Vector((rng.uniform(-1, 1), rng.uniform(-0.4, 0.4), rng.uniform(-1, 1)))
    p0 = Vector(base)
    p1 = p0 + d * length * 0.4
    p2 = p1 + (d + side * 0.6).normalized() * length * 0.35
    p3 = p2 + (d + side * 1.2 + Vector((0, 0, -droop))).normalized() * length * 0.3
    b.tube([p0 - d * 0.08, p0, p1, p2, p3], r, REBAR, segs=6)


# ---------------- materials ----------------
CONC = mat("City_Concrete", (0.22, 0.215, 0.2), rough=0.95)              # fresh fracture faces, ash grey
CONC_B = mat("City_ConcreteBurnt", (0.105, 0.1, 0.094), rough=0.95)       # weathered, smoke-stained concrete
SOOT = mat("City_Soot", (0.035, 0.032, 0.03), rough=1.0)                 # fire scorch plumes, char
REBAR = mat("City_Rebar", (0.17, 0.075, 0.035), metallic=0.5, rough=0.85)
RUST = mat("City_Rust", (0.2, 0.085, 0.04), metallic=0.35, rough=0.9)
RUST_D = mat("City_RustDark", (0.085, 0.042, 0.028), metallic=0.3, rough=0.9)
CHAR = mat("City_Char", (0.032, 0.03, 0.029), metallic=0.4, rough=0.8)    # burnt sheet metal
PAINT = mat("City_PaintFaded", (0.075, 0.08, 0.075), metallic=0.2, rough=0.85)
STRIPE = mat("City_PaintStripe", (0.2, 0.14, 0.065), metallic=0.1, rough=0.85)
STEEL = mat("City_SteelDark", (0.09, 0.09, 0.095), metallic=0.8, rough=0.6)
VOID = mat("City_Interior", (0.015, 0.014, 0.013), rough=1.0)            # gutted interiors, empty sockets
GLASS = mat("City_Glass", (0.12, 0.14, 0.14), metallic=0.0, rough=0.15)
EMBER = mat("City_Ember", (0.6, 0.18, 0.04), rough=0.8, emit=(1.0, 0.32, 0.06), strength=2.0)

objects = []


def rim(b, cx, cz, y, r, w, outward):
    """A bare wheel rim (no tyre) at (cx, y, cz), axis along Y; outward = -1 for the camera side."""
    cz += 0.022                    # flange lips rest on the ground
    b.cyl((cx, y, cz), r, w, RUST_D, axis="Y", segs=18, smooth=False)
    for s in (-1, 1):   # flange lips
        b.cyl((cx, y + s * (w / 2 - 0.012), cz), r + 0.022, 0.024, RUST, axis="Y", segs=18, smooth=False)
    b.cyl((cx, y + outward * (w / 2 + 0.004), cz), r * 0.72, 0.008, CHAR, axis="Y", segs=18, smooth=False)
    b.cyl((cx, y + outward * (w / 2 + 0.02), cz), r * 0.32, 0.03, STEEL, axis="Y", segs=10, smooth=False)
    for k in range(5):  # lug nuts
        a = 2 * math.pi * k / 5
        b.cyl((cx + math.cos(a) * r * 0.22, y + outward * (w / 2 + 0.04), cz + math.sin(a) * r * 0.22), r * 0.05, 0.02, RUST,
              axis="Y", segs=6, smooth=False)


def side_patches(b, yface, shapes, rng, m, layer=0):
    """Thin jagged skin patches (rust, paint remnants, soot) proud of a side face at yface, on both sides.
    Each layer sits 4 mm further out, so overlapping patches never share a plane."""
    off = 0.004 * (layer + 1)
    for (x0, x1, z0, z1, amp) in shapes:
        pts = (jag((x0, z0), (x1, z0), 7, amp, rng, saw=False) + jag((x1, z0), (x1, z1), 4, amp, rng, saw=False) +
               jag((x1, z1), (x0, z1), 7, amp, rng, saw=False) + jag((x0, z1), (x0, z0), 4, amp, rng, saw=False))
        for s in (-1, 1):
            b.prism(pts, s * (yface + off), s * (yface - 0.003), m)


# =====================================================================================================================
# Wreck_Car: burnt-out sedan on its rims
# =====================================================================================================================
rng = random.Random(11)
b = Builder("Wreck_Car")
HW = 0.88                      # half width of the body
BOT = 0.16                     # sill height (sitting on rims, no tyres)
ARCH_R, WHEEL_R = 0.36, 0.24
WX = (0.85, 3.35)              # rear and front axle x
BELT = 0.95
lower = [(0.02, BOT), (0.02, 0.80), (0.80, 0.82), (0.898, BELT), (3.01, BELT), (3.10, 0.88), (4.18, 0.82), (4.18, BOT)]
lower += arch(WX[1], WHEEL_R, ARCH_R, BOT) + arch(WX[0], WHEEL_R, ARCH_R, BOT)
b.prism(lower, -HW, HW, RUST_D)
for cx in WX:                  # wheel houses + axles, so the arches read as deep, not as holes through the car
    b.span(cx - ARCH_R + 0.02, cx + ARCH_R - 0.02, -0.62, 0.62, 0.17, 0.56, VOID)
    b.cyl((cx, 0, WHEEL_R), 0.04, 1.5, STEEL, axis="Y", segs=8)
    for s in (-1, 1):
        rim(b, cx, WHEEL_R, s * 0.76, WHEEL_R, 0.15, s)
# greenhouse: roof slab and pillars, tucked in from the sides; the glass is gone
RY = 0.79
b.prism([(1.20, 1.35), (2.50, 1.35), (2.55, 1.29), (1.16, 1.29)], -RY - 0.01, RY + 0.01, CHAR)
for s in (-1, 1):
    y0, y1 = s * RY, s * (RY - 0.08)
    b.prism([(0.898, BELT - 0.01), (1.20, 1.30), (1.44, 1.30), (1.34, BELT - 0.01)], y0, y1, CHAR)    # C pillar
    b.prism([(1.96, BELT - 0.01), (1.98, 1.30), (2.07, 1.30), (2.06, BELT - 0.01)], y0, y1, CHAR)     # B pillar
    b.prism([(2.92, BELT - 0.01), (2.44, 1.30), (2.52, 1.30), (3.01, BELT - 0.01)], y0, y1, CHAR)     # A pillar
b.prism([(2.98, BELT - 0.02), (3.04, BELT + 0.02), (3.08, 0.90), (3.0, 0.88)], -RY, RY, RUST_D)        # windscreen cowl
# gutted cabin: black floor, burnt seat frames poking above the sills, a steering wheel ring
b.span(0.95, 2.98, -0.74, 0.74, BELT - 0.01, BELT + 0.006, VOID)
for (x, w, yc, hw) in ((1.32, 0.10, 0.0, 0.66), (2.22, 0.09, -0.42, 0.30), (2.22, 0.09, 0.42, 0.30)):
    b.span(x, x + w, yc - hw, yc + hw, BELT, 1.20, RUST_D)                     # seat back frames
    b.span(x - 0.01, x + w + 0.01, yc - hw + 0.05, yc + hw - 0.05, 1.20, 1.23, CHAR)
b.torus((2.72, -0.42, 1.06), 0.16, 0.018, STEEL, rot=rot("Y", 25) @ rot("Z", 90))
# bumpers, empty lamp sockets, door seams, a buckled front door sprung open a crack
for (x0, x1) in ((0.0, 0.07), (4.13, 4.20)):
    b.span(x0, x1, -HW + 0.02, HW - 0.02, 0.24, 0.42, RUST_D)
for s in (-1, 1):
    b.span(4.17, 4.19, s * 0.72 - 0.11, s * 0.72 + 0.11, 0.56, 0.70, VOID)     # headlight sockets
    b.span(0.005, 0.03, s * 0.70 - 0.12, s * 0.70 + 0.12, 0.58, 0.70, VOID)   # tail lamp sockets
for x in (1.06, 1.96):
    b.prism([(x, 0.22), (x + 0.012, 0.22), (x + 0.012, BELT - 0.02), (x, BELT - 0.02)], -HW - 0.006, -HW + 0.003, VOID)
door = [(1.97, 0.24), (2.94, 0.24), (2.99, 0.62), (2.96, BELT - 0.02), (1.97, BELT - 0.02)]
hinge = Matrix.Translation((2.96, -HW, 0)) @ rot("Z", 6) @ Matrix.Translation((-2.96, HW, 0))
b.prism(door, -HW - 0.035, -HW + 0.005, RUST_D, mtx=hinge)
b.prism([(2.05, 0.30), (2.75, 0.34), (2.85, 0.55), (2.30, 0.60), (2.10, 0.50)], -HW - 0.042, -HW, PAINT, mtx=hinge)
side_patches(b, HW, [(0.10, 1.0, 0.45, 0.80, 0.07), (1.15, 1.9, 0.50, 0.92, 0.07), (2.95, 4.1, 0.55, 0.80, 0.06)], rng, CHAR)
side_patches(b, HW, [(0.2, 0.8, 0.25, 0.55, 0.05), (1.2, 1.8, 0.22, 0.45, 0.05), (3.0, 3.9, 0.25, 0.5, 0.05)], rng, RUST, 1)
side_patches(b, HW, [(1.35, 1.7, 0.70, 0.85, 0.02), (3.7, 4.0, 0.62, 0.74, 0.02)], rng, PAINT, 2)
b.prism([(3.12, 0.8819), (4.12, 0.8263), (4.12, 0.8303), (3.12, 0.8859)], -0.6, 0.6, RUST_D)              # hood rust
b.prism([(1.25, 1.354), (2.45, 1.354), (2.45, 1.30), (1.25, 1.30)], -0.55, 0.40, RUST_D)                 # roof rust
for s in (-1, 1):                                                                                        # body crease
    b.span(0.05, 4.15, *sorted((s * (HW + 0.002), s * (HW - 0.01))), 0.60, 0.625, RUST_D)
objects.append(b.done())

# =====================================================================================================================
# Wreck_Van: burnt box truck, cargo skin burnt through to the ribs
# =====================================================================================================================
rng = random.Random(23)
b = Builder("Wreck_Van")
HW = 1.08
WR = 0.36                          # rim radius = axle height
F0, F1 = 0.80, 0.90                # cargo floor, clear of the rims
b.span(0.10, 6.20, -0.55, -0.40, 0.52, 0.78, RUST_D)    # chassis rails
b.span(0.10, 6.20, 0.40, 0.55, 0.52, 0.78, RUST_D)
for cx, dual in ((1.15, True), (5.40, False)):
    b.cyl((cx, 0, WR), 0.05, 1.9, STEEL, axis="Y", segs=8)
    for s in (-1, 1):
        rim(b, cx, WR, s * 0.86, WR, 0.17, s)
        if dual:
            rim(b, cx, WR, s * 0.66, WR, 0.17, s)
# cargo box: floor, corner posts, rails, external ribs, roof bows
b.span(0.03, 4.50, -HW, HW, F0, F1, CHAR)
b.span(0.08, 4.42, -HW + 0.06, HW - 0.06, F1, 2.40, VOID)       # burnt-out hold (dark core seen through holes)
for x in (0.03, 4.42):
    for s in (-1, 1):
        b.span(x, x + 0.08, s * HW - 0.04, s * HW + 0.04, F1, 2.42, RUST_D)
for s in (-1, 1):
    b.span(0.035, 4.495, s * HW - 0.045, s * HW + 0.045, 2.40, 2.50, RUST_D)    # top rails
    b.span(0.035, 4.495, s * HW - 0.045, s * HW + 0.045, F1, F1 + 0.12, RUST_D)  # bottom rails
ribs = [0.55 + 0.5 * i for i in range(8)]
for x in ribs:
    for s in (-1, 1):
        b.span(x - 0.025, x + 0.025, s * HW - 0.03, s * HW + 0.03, F1 + 0.12, 2.40, RUST)
    b.span(x - 0.03, x + 0.03, -HW, HW, 2.42, 2.48, RUST)                       # roof bows
# side skin panels between ribs: some intact, some burnt away from the top or bottom, edges ragged
SK0, SK1 = F1 + 0.13, 2.39
edges = [0.11] + ribs + [4.42]
for i in range(len(edges) - 1):
    xa, xb = edges[i] + 0.02, edges[i + 1] - 0.02
    for s in (-1, 1):
        kind = rng.choice(("full", "low", "high", "low", "full", "none")) if s < 0 else rng.choice(("full", "full", "low"))
        if kind == "none":
            continue
        if kind == "full":
            pts = [(xa, SK0), (xb, SK0), (xb, SK1), (xa, SK1)]
        elif kind == "low":
            h = rng.uniform(1.3, 1.85)
            pts = [(xa, SK0), (xb, SK0)] + jag((xb, h + rng.uniform(-0.2, 0.2)), (xa, h), 5, 0.12, rng)
        else:
            h = rng.uniform(1.45, 1.9)
            pts = [(xa, SK1)] + jag((xa, h), (xb, h + rng.uniform(-0.2, 0.2)), 5, 0.12, rng) + [(xb, SK1)]
        y0 = s * (HW - 0.012 + rng.uniform(-0.002, 0.002))
        b.prism(pts, y0, y0 - s * 0.012, CHAR if rng.random() < 0.55 else RUST_D)
# roof skin with a burnt-through hole near the back (the bows show through it)
for (x0, x1) in ((0.06, 1.3), (2.6, 4.46)):
    b.span(x0, x1, -HW + 0.05, HW - 0.05, 2.465, 2.49, CHAR)
# rear doors, lock bars, underride bar
for s in (-1, 1):
    b.span(0.012, 0.035, s * 0.53 - 0.5, s * 0.53 + 0.5, F1 + 0.04, 2.38, RUST_D)
    for y in (s * 0.25, s * 0.8):
        b.cyl((0.012, y, 1.65), 0.012, 1.45, STEEL, segs=6)
b.span(0.0, 0.12, -0.95, 0.95, 0.36, 0.50, RUST_D)
b.span(0.10, 0.16, -0.5, 0.5, 0.50, F0, RUST_D)
side_patches(b, HW + 0.012, [(0.2, 1.0, 1.05, 1.5, 0.06), (2.1, 3.3, 1.9, 2.35, 0.06)], rng, RUST)
# cab
CAB0 = 4.53
BELT = 1.24
cab = [(CAB0, 0.52), (CAB0, BELT), (5.971, BELT), (6.0, 1.20), (6.38, 1.10), (6.38, 0.52)]
cab += arch(5.40, WR, 0.47, 0.52)
b.prism(cab, -1.02, 1.02, CHAR)
b.span(5.40 - 0.42, 5.40 + 0.42, -0.6, 0.6, 0.53, 0.78, VOID)
b.prism([(CAB0 + 0.01, 1.86), (CAB0 + 0.01, 1.90), (5.6, 1.90), (5.63, 1.86)], -0.99, 0.99, CHAR)       # roof
b.span(5.0, 5.55, -0.65, 0.65, 1.88, 1.904, RUST)                                                       # roof rust
b.span(CAB0 + 0.015, CAB0 + 0.08, -0.9, 0.9, BELT - 0.01, 1.87, CHAR)                                   # cab back wall
for s in (-1, 1):
    y0, y1 = s * 0.98, s * 0.90
    b.prism([(CAB0 + 0.01, BELT - 0.01), (CAB0 + 0.01, 1.87), (CAB0 + 0.14, 1.87), (CAB0 + 0.14, BELT - 0.01)], y0, y1, CHAR)
    b.prism([(5.88, BELT - 0.01), (5.57, 1.87), (5.64, 1.87), (5.97, BELT - 0.01)], y0, y1, CHAR)          # A pillar
b.span(CAB0 + 0.1, 5.9, -0.9, 0.9, BELT - 0.01, BELT + 0.006, VOID)
for s in (-1, 1):
    b.span(4.85, 4.95, s * 0.48 - 0.32, s * 0.48 + 0.32, BELT, 1.55, RUST_D)     # seat backs
b.torus((5.62, -0.5, 1.38), 0.18, 0.02, STEEL, rot=rot("Y", 30) @ rot("Z", 90))
door = [(4.62, 0.62), (5.35, 0.62), (5.40, 0.95), (5.86, BELT - 0.02), (4.62, BELT - 0.02)]
hinge = Matrix.Translation((5.86, -1.02, 0)) @ rot("Z", 5) @ Matrix.Translation((-5.86, 1.02, 0))
b.prism(door, -1.055, -1.015, RUST_D, mtx=hinge)
b.prism([(4.75, 0.75), (5.3, 0.8), (5.35, 1.1), (4.8, 1.15)], -1.062, -1.03, PAINT, mtx=hinge)
b.span(6.37, 6.395, -0.75, 0.75, 0.62, 1.04, VOID)                               # grille hole
for z in (0.70, 0.82, 0.94):
    b.span(6.385, 6.40, -0.75, 0.75, z - 0.02, z + 0.02, RUST_D)
b.span(6.25, 6.40, -1.0, 1.0, 0.40, 0.58, RUST_D)                                # front bumper
for s in (-1, 1):
    b.span(6.375, 6.395, s * 0.88 - 0.1, s * 0.88 + 0.1, 0.80, 0.98, VOID)       # headlight sockets
side_patches(b, 1.02, [(4.6, 5.2, 0.6, 1.2, 0.05), (5.9, 6.3, 0.62, 1.05, 0.04)], rng, RUST)
objects.append(b.done())

# =====================================================================================================================
# Wreck_Bus: burnt city bus shell, windows blown, roof partly peeled
# =====================================================================================================================
rng = random.Random(37)
b = Builder("Wreck_Bus")
L, HW, H = 10.0, 1.24, 2.70
WR = 0.42
AX = (2.3, 7.9)
SILL = 1.20
lower = [(0.02, 0.30), (0.02, SILL), (9.98, SILL), (9.98, 0.30)] + arch(AX[1], WR, 0.56, 0.30) + arch(AX[0], WR, 0.56, 0.30)
b.prism(lower, -HW, HW, CHAR)
b.span(0.5, 9.5, -0.9, 0.9, 0.12, 0.31, VOID)                                    # undercarriage
for cx in AX:
    b.span(cx - 0.52, cx + 0.52, -0.95, 0.95, 0.31, 0.92, VOID)
    b.cyl((cx, 0, WR), 0.06, 2.1, STEEL, axis="Y", segs=8)
    for s in (-1, 1):
        rim(b, cx, WR, s * 1.05, WR, 0.2, s)
b.span(0.2, 9.8, -1.14, 1.14, SILL - 0.01, SILL + 0.006, VOID)                   # gutted floor
# window pillars along both sides (no glass), cant rails, rear wall, front frame
DOOR = (8.65, 9.55)
px = [0.06, 1.15, 2.25, 3.35, 4.45, 5.55, 6.65, 7.75, 8.62]
def ys(s, a, c):
    """y extent between distances a and c from the centre line, on side s (-1 = camera side)."""
    return (min(s * a, s * c), max(s * a, s * c))


for s in (-1, 1):
    for x in px + [9.60]:
        b.span(x, x + 0.12 if x < 9 else 9.86, *ys(s, HW - 0.065, HW - 0.008), SILL, 2.34, CHAR)
    b.span(0.02, 9.98, *ys(s, HW - 0.07, HW - 0.002), 2.30, 2.44, RUST_D)         # cant rail
b.span(0.02, 0.14, -HW + 0.06, HW - 0.06, SILL, 2.32, CHAR)                     # rear wall, solid (engine bay)
for z in (0.45, 0.6, 0.75, 0.9):
    b.span(-0.0, 0.03, -0.9, 0.9, z, z + 0.05, RUST_D)                           # engine louvres
b.span(0.0, 0.03, -1.1, 1.1, 0.3, 0.42, RUST_D)                                 # rear bumper
for s in (-1, 1):
    b.span(9.86, 9.985, *ys(s, HW - 0.12, HW - 0.005), SILL, 2.34, CHAR)         # windscreen corner pillars
b.span(9.865, 9.988, -HW + 0.012, HW - 0.012, 2.12, 2.33, CHAR)                  # destination box header
b.span(9.985, 9.995, -0.8, 0.8, 2.17, 2.29, VOID)                                # its empty sign
b.span(9.90, 10.0, -1.2, 1.2, 0.30, 0.52, RUST_D)                                # front bumper
for s in (-1, 1):
    b.span(9.98, 9.995, s * 0.95 - 0.13, s * 0.95 + 0.13, 0.66, 0.84, VOID)      # headlight sockets
# front door: black doorway, folded door leaf hanging in it
b.span(DOOR[0], DOOR[1], -HW - 0.004, -HW + 0.02, 0.36, 2.28, VOID)
b.span(DOOR[0] - 0.05, DOOR[0], -HW - 0.006, -HW + 0.03, 0.32, 2.34, CHAR)
b.span(DOOR[1], DOOR[1] + 0.05, -HW - 0.006, -HW + 0.03, 0.32, 2.34, CHAR)
b.span(DOOR[0] + 0.05, DOOR[0] + 0.30, -HW - 0.03, -HW - 0.01, 0.42, 2.05, RUST_D, mtx=None)
b.span(DOOR[1] - 0.24, DOOR[1] - 0.04, -HW - 0.03, -HW - 0.008, 0.42, 1.7, RUST_D,
       mtx=Matrix.Translation((DOOR[1] - 0.04, 0, 1.7)) @ rot("Y", -9) @ Matrix.Translation((-(DOOR[1] - 0.04), 0, -1.7)))
# rows of burnt seat frames seen through the windows
for x in [0.9 + 0.82 * i for i in range(10)]:
    for yc in (-0.68, 0.68):
        if x > 8.3 and yc < 0:
            continue
        b.span(x, x + 0.07, yc - 0.36, yc + 0.36, SILL, 1.58, RUST_D)
        b.span(x - 0.02, x + 0.09, yc - 0.33, yc + 0.33, 1.58, 1.61, CHAR)
# roof: hoop bows under a curved skin, skin missing over the middle, one sheet sagged down into the cabin
def roof_arc(r_top, th, n=10):
    pts_o, pts_i = [], []
    for k in range(n + 1):
        y = -HW + 0.04 + (2 * HW - 0.08) * k / n
        z = 2.42 + (r_top - 2.42) * (1 - (y / HW) ** 2)
        pts_o.append((y, z))
        pts_i.append((y, z - th))
    return pts_o + pts_i[::-1]


for x in [0.4 + 0.6 * i for i in range(16)]:
    b.prism(roof_arc(H - 0.02, 0.05), x - 0.03, x + 0.03, RUST, axis="X")
skin = roof_arc(H, 0.015)
b.prism(skin, 0.03, 3.1, CHAR, axis="X")
b.prism(skin, 6.3, 9.97, CHAR, axis="X")
for k, (y0, y1) in enumerate(((-1.2, -0.6), (-0.6, 0.0), (0.0, 0.6), (0.6, 1.2))):   # ragged torn ends of the skin
    sub = [p for p in skin if y0 - 0.01 <= p[0] <= y1 + 0.01]
    b.prism(sub, 3.1, 3.1 + rng.uniform(0.1, 0.7), CHAR, axis="X")
    b.prism(sub, 6.3 - rng.uniform(0.1, 0.8), 6.3, CHAR, axis="X")
sag = Matrix.Translation((4.9, 0, 2.66)) @ rot("Y", -24) @ Matrix.Translation((-4.9, 0, -2.66))
b.prism(roof_arc(H - 0.01, 0.015), 3.9, 4.9, RUST_D, axis="X", mtx=sag)
b.span(3.0, 6.0, -0.12, 0.12, 2.60, 2.66, RUST_D)                               # spine stringer
# side skin: soot, rust and the remains of a livery stripe
side_patches(b, HW, [(0.3, 2.0, 0.40, 1.10, 0.08), (3.0, 5.2, 0.35, 0.95, 0.1), (5.8, 7.4, 0.5, 1.15, 0.08)], rng, RUST)
side_patches(b, HW, [(0.15, 2.7, 0.95, 1.08, 0.03), (3.4, 4.6, 0.95, 1.08, 0.03), (5.9, 8.5, 0.95, 1.08, 0.03)], rng, STRIPE, 2)
side_patches(b, HW, [(2.1, 3.6, 0.35, 0.7, 0.06), (7.6, 8.5, 0.7, 1.15, 0.05)], rng, PAINT, 1)
objects.append(b.done())

# =====================================================================================================================
# Debris chunks (fall during tremors)
# =====================================================================================================================
rng = random.Random(51)
b = Builder("Debris_ChunkA")
b.rock((0, 0, 0), (0.30, 0.20, 0.225), CONC_B, rng, fresh=CONC, cuts=4)
for base, d, ln in (((0.18, -0.05, 0.12), (1, 0, 0.7), 0.30), ((-0.15, 0.04, 0.14), (-0.6, 0.1, 1), 0.28),
                    ((0.05, 0.08, 0.17), (0.2, 0.3, 1), 0.22)):
    splay(b, base, ln, rng, d, r=0.016, droop=0.6)
objects.append(b.done())

rng = random.Random(64)
b = Builder("Debris_ChunkB")
b.rock((0, 0, 0), (0.225, 0.16, 0.175), CONC_B, rng, fresh=CONC, cuts=4)
plate = [(-0.06, -0.008), (0.06, -0.008), (0.06, 0.008), (-0.06, 0.008)]
b.sweep([(0.08, 0.0, 0.06), (0.18, -0.01, 0.12), (0.27, 0.0, 0.16), (0.34, 0.02, 0.15)], plate, RUST, twist=math.radians(110))
splay(b, (-0.12, 0.0, 0.1), 0.22, rng, (-1, 0, 0.6), r=0.015, droop=0.5)
objects.append(b.done())

# =====================================================================================================================
# Ruins (backdrop)
# =====================================================================================================================
D = 0.30            # half depth of slabs
WT = 0.08           # half thickness of wall panels


def brk(p0, p1, amp, rng, step=0.13):
    """A broken concrete edge from p0 toward p1 (p1 excluded): one tooth every ~step metres."""
    return jag(p0, p1, max(2, int(math.dist(p0, p1) / step)), amp, rng, saw=False)


def wall(b, pts, rng, m=CONC_B):
    t = WT + rng.uniform(-0.006, 0.006)
    b.prism(pts, -t, t, m)


def soot(b, pts):
    b.prism(pts, -WT - 0.012, -WT + 0.004, SOOT)


def edge_bars(b, p0, p1, n, out, rng, ln=(0.18, 0.42), mtx=None):
    """n snapped bars poking out of a broken wall edge p0..p1 (x, z), bending away along out (x, z)."""
    for k in range(n):
        t = (k + 0.5 + rng.uniform(-0.3, 0.3)) / n
        base = Vector((p0[0] + (p1[0] - p0[0]) * t, rng.uniform(-0.035, 0.035), p0[1] + (p1[1] - p0[1]) * t))
        d = Vector((out[0] + rng.uniform(-0.35, 0.35), rng.uniform(-0.25, 0.25), out[1] + rng.uniform(-0.2, 0.2)))
        if mtx:
            base, d = mtx @ base, mtx.to_3x3() @ d
        splay(b, base, rng.uniform(*ln), rng, d, r=0.02)


def column(b, cx, h, rng, amp=0.18, splay_n=4, w=0.35):
    b.block(cx - w / 2, cx + w / 2, -w / 2, w / 2, 0.02, h, CONC_B, amp, rng, n=3, top_m=CONC)
    for k in range(splay_n):
        sx, sy = (-1, 1, 1, -1, 0, 0)[k], (-1, -1, 1, 1, -1, 1)[k]
        splay(b, (cx + sx * w * 0.36, sy * w * 0.36, h - 0.25), rng.uniform(0.4, 0.7), rng,
              (sx * 0.5 + rng.uniform(-0.3, 0.3), sy * 0.3, 1), r=0.024)


def slab(b, x0, x1, z, rng, th=0.24, rebar=True):
    """Floor slab from x0 to a broken end near x1, its underside spalled, rebar hanging from the break."""
    top, bot = z, z - th
    pts = ([(x0, bot), (x0, top)] + brk((x1 - 0.05, top), (x1 + 0.08, bot), 0.12, rng, 0.07) +
           brk((x1 + 0.08, bot), (x0, bot), 0.035, rng, 0.25))
    b.prism(pts, -D + rng.uniform(0, 0.01), D - rng.uniform(0, 0.01), CONC_B)
    if rebar:
        for y in (-0.22, -0.11, 0.0, 0.11, 0.22):
            p0 = Vector((x1 - 0.1, y, z - th / 2))
            ln = rng.uniform(0.35, 0.8)
            b.tube([p0, p0 + Vector((ln * 0.5, 0, rng.uniform(-0.05, 0.05))),
                    p0 + Vector((ln * 0.8, rng.uniform(-0.1, 0.1), -ln * rng.uniform(0.2, 0.6))),
                    p0 + Vector((ln, rng.uniform(-0.1, 0.1), -ln * rng.uniform(0.6, 1.2)))], 0.022, REBAR)


# ---------------- Ruin_Facade: 4 m wide, ~7 m tall ----------------
rng = random.Random(71)
b = Builder("Ruin_Facade")
b.block(0.0, 4.0, -D - 0.02, D + 0.02, 0.0, 0.22, CONC_B, 0.04, rng, n=6, top_m=CONC_B)    # foundation strip
C1, C2, C3 = 0.20, 2.00, 3.80
column(b, C1, 7.0, rng, amp=0.35)
column(b, C2, 6.35, rng, amp=0.3)
column(b, C3, 2.45, rng, amp=0.3, splay_n=6)
# floor 1 slab at z 3.0: intact to x 2.7, the rest broken off and hanging on its rebar
slab(b, -0.02, 2.75, 3.0, rng, rebar=False)
hang = Matrix.Translation((2.70, 0, 2.90)) @ rot("Y", 38) @ Matrix.Translation((-2.70, 0, -2.90))
b.prism(brk((2.72, 2.76), (2.72, 3.0), 0.06, rng, 0.08) + [(2.72, 3.0)] + brk((3.95, 3.0), (4.05, 2.76), 0.1, rng, 0.07)
        + brk((4.05, 2.76), (2.72, 2.76), 0.035, rng, 0.25), -D + 0.01, D - 0.01, CONC_B, mtx=hang)
for y in (-0.21, -0.08, 0.06, 0.19):     # rebar still holding the hanging half
    p = [Vector((2.62, y, 2.88)), Vector((2.76, y + 0.02, 2.95)), Vector((2.84, y, 2.85)), hang @ Vector((2.95, y, 2.88))]
    b.tube(p, 0.022, REBAR)
edge_bars(b, (3.95, 3.0), (4.05, 2.76), 3, (1, -0.2), rng, mtx=hang)
b.rock((3.30, -0.05, 0.40), (0.38, 0.28, 0.2), CONC_B, rng, fresh=CONC)                    # rubble at the foot
b.rock((2.75, 0.06, 0.32), (0.28, 0.22, 0.14), CONC_B, rng, fresh=CONC)
b.rock((0.62, -0.12, 0.28), (0.2, 0.16, 0.1), CONC_B, rng, fresh=CONC)
b.rock((3.05, -0.18, 0.28), (0.11, 0.08, 0.07), EMBER, rng)                                 # embers still smouldering
# floor 2 slab at z 6.0, broken short
slab(b, -0.02, 2.55, 6.0, rng)
# ground floor: doorway between C1 and C2 with its lintel broken out; a shattered stump between C2 and C3
wall(b, [(0.36, 0.2), (0.80, 0.2), (0.80, 2.30), (1.70, 2.30), (1.70, 0.2), (1.84, 0.2), (1.84, 2.76)]
     + brk((1.58, 2.76), (1.22, 2.46), 0.07, rng, 0.09) + brk((1.22, 2.46), (0.36, 2.62), 0.08, rng), rng)
edge_bars(b, (1.58, 2.76), (1.22, 2.46), 2, (0.2, -1), rng)
b.span(0.76, 0.80, -WT - 0.02, WT + 0.02, 0.2, 2.30, STEEL)                                 # door frame remnants
b.span(0.80, 1.38, -WT - 0.02, WT + 0.02, 2.26, 2.30, STEEL)
b.span(1.38, 1.62, -WT - 0.02, WT + 0.02, 2.26, 2.30, STEEL,
       mtx=Matrix.Translation((1.38, 0, 2.28)) @ rot("Y", 28) @ Matrix.Translation((-1.38, 0, -2.28)))
stump = ([(2.16, 0.2), (3.64, 0.2), (3.64, 0.8)] + brk((3.64, 0.8), (2.95, 1.4), 0.15, rng) +
         brk((2.95, 1.4), (2.55, 0.95), 0.12, rng) + brk((2.55, 0.95), (2.16, 1.95), 0.12, rng) + [(2.16, 1.95)])
wall(b, stump, rng)
edge_bars(b, (3.64, 0.8), (2.95, 1.4), 3, (0.3, 1), rng)
edge_bars(b, (2.55, 0.95), (2.16, 1.95), 3, (0.6, 0.8), rng)
# first floor: window wall between C1 and C2, lintel and right pier broken away; a stub on the slab past C2
wall(b, [(0.36, 3.0), (1.84, 3.0), (1.84, 3.95), (0.36, 3.95)], rng)                        # sill band
wall(b, [(0.36, 3.95), (0.68, 3.95), (0.68, 5.26), (1.10, 5.26)] + brk((1.10, 5.26), (0.98, 5.76), 0.07, rng, 0.08)
     + [(0.98, 5.76), (0.36, 5.76)], rng)
wall(b, [(1.52, 3.95), (1.84, 3.95), (1.84, 4.4)] + brk((1.84, 4.4), (1.52, 5.0), 0.1, rng, 0.09) + [(1.52, 5.0)], rng)
edge_bars(b, (1.10, 5.3), (0.98, 5.7), 2, (1, 0), rng)
edge_bars(b, (1.84, 4.4), (1.52, 5.0), 3, (0.4, 1), rng)
wall(b, [(2.16, 3.0), (2.62, 3.0), (2.62, 3.2)] + brk((2.62, 3.2), (2.16, 3.75), 0.1, rng, 0.09) + [(2.16, 3.75)], rng)
edge_bars(b, (2.62, 3.2), (2.16, 3.75), 2, (0.6, 1), rng)
for (x0, x1, top) in ((0.68, 0.72, 5.26), (1.48, 1.52, 4.85)):                            # empty window frame jambs
    b.span(x0, x1, -WT - 0.02, WT + 0.02, 3.95, top, STEEL)
b.sweep([(0.72, -0.05, 3.97), (1.15, -0.06, 3.98), (1.38, -0.12, 3.85), (1.45, -0.2, 3.55)],
        [(-0.015, -0.015), (0.015, -0.015), (0.015, 0.015), (-0.015, 0.015)], STEEL)      # sill bar torn loose
# second floor: a ragged parapet stub
wall(b, [(0.36, 6.0), (1.55, 6.0)] + brk((1.55, 6.2), (0.92, 6.78), 0.12, rng) + brk((0.92, 6.78), (0.36, 6.5), 0.1, rng)
     + [(0.36, 6.5)], rng)
edge_bars(b, (1.55, 6.2), (0.92, 6.78), 3, (0.5, 1), rng)
# fire scorch above the openings
soot(b, [(0.85, 2.32), (1.65, 2.32), (1.75, 2.5), (1.55, 2.62), (1.3, 2.6), (1.0, 2.62), (0.8, 2.5)])
soot(b, [(0.7, 5.28), (1.04, 5.28), (1.04, 5.5), (0.9, 5.7), (0.7, 5.6)])
soot(b, [(0.72, 3.96), (1.48, 3.96), (1.5, 4.2), (1.2, 4.1), (0.9, 4.3), (0.72, 4.15)])
objects.append(b.done())

# ---------------- Ruin_Facade2: shorter, a pancaked slab leaning on the one still standing ----------------
rng = random.Random(83)
b = Builder("Ruin_Facade2")
b.block(0.0, 4.0, -D - 0.02, D + 0.02, 0.0, 0.2, CONC_B, 0.04, rng, n=6, top_m=CONC_B)
C1, C2 = 0.22, 3.72
column(b, C1, 2.15, rng, amp=0.35, splay_n=5)
column(b, C2, 4.95, rng, amp=0.3)
# right slab still on C2 but sagging from the break
sagm = Matrix.Translation((4.0, 0, 3.0)) @ rot("Y", -9) @ Matrix.Translation((-4.0, 0, -3.0))
right = (brk((1.62, 2.76), (1.55, 3.0), 0.08, rng, 0.07) + [(1.55, 3.0), (4.05, 3.0), (4.05, 2.76)]
         + brk((4.05, 2.76), (1.62, 2.76), 0.035, rng, 0.25)[1:])
b.prism(right, -D, D, CONC_B, mtx=sagm)
# left slab collapsed: foot on the ground, top resting under the sagging slab's broken end
L0, L1 = Vector((0.42, 0, 0.22)), sagm @ Vector((1.80, 0, 2.76)) + Vector((-0.03, 0, -0.03))
ang = math.degrees(math.atan2(L1.z - L0.z, L1.x - L0.x))
ln = (L1 - L0).length
lean = Matrix.Translation(L0) @ rot("Y", -ang)
b.prism([(0.0, -0.24), (0.0, 0.0)] + brk((ln, 0.0), (ln + 0.06, -0.24), 0.06, rng, 0.07) + [(ln + 0.06, -0.24)]
        + brk((ln + 0.06, -0.24), (0.0, -0.24), 0.03, rng, 0.3)[1:], -D + 0.012, D - 0.012, CONC_B, mtx=lean)
for y in (-0.2, -0.06, 0.08, 0.21):      # rebar strung across the break between the two slabs
    a = lean @ Vector((ln - 0.05, y, -0.12))
    c = sagm @ Vector((1.7, y, 2.88))
    mid = (a + c) / 2 + Vector((rng.uniform(-0.05, 0.1), 0, rng.uniform(-0.2, 0.05)))
    b.tube([a, mid, c + Vector((0.05, 0, 0.05)), sagm @ Vector((1.85, y, 2.88))], 0.022, REBAR)
for y in (-0.15, 0.12):
    splay(b, (lean @ Vector((ln - 0.05, y, -0.12))), 0.5, rng, (0.3, 0, 1), r=0.022)
edge_bars(b, (1.62, 2.8), (1.55, 2.95), 3, (-1, -0.4), rng, mtx=sagm)
# ground floor wall with a doorway, under the sagging slab; its left side broken off
wall(b, [(1.92, 0.2), (2.45, 0.2), (2.45, 2.25), (3.25, 2.25), (3.25, 0.2), (3.55, 0.2), (3.55, 2.62), (2.12, 2.62)]
     + brk((2.12, 2.62), (1.92, 0.2), 0.12, rng), rng)
edge_bars(b, (2.12, 2.4), (1.95, 0.6), 4, (-1, 0.2), rng)
b.span(3.25, 3.29, -WT - 0.02, WT + 0.02, 0.2, 2.25, STEEL)
b.span(2.41, 2.45, -WT - 0.02, WT + 0.02, 0.2, 2.25, STEEL)
door = Matrix.Translation((3.25, -WT - 0.03, 0.22)) @ rot("Z", 22) @ Matrix.Translation((-3.25, WT + 0.03, -0.22))
b.span(2.62, 3.24, -WT - 0.06, -WT - 0.03, 0.24, 2.05, RUST_D, mtx=door)                   # door hanging off its hinge
soot(b, [(2.5, 2.27), (3.2, 2.27), (3.35, 2.45), (3.1, 2.58), (2.75, 2.58), (2.45, 2.45)])
# upper wall remnant riding on the sagging slab, with one empty window
for p in ([(2.1, 3.0), (3.55, 3.0), (3.55, 3.55), (2.6, 3.55)] + brk((2.6, 3.55), (2.1, 3.2), 0.07, rng, 0.09),
          [(2.6, 3.55), (2.95, 3.55), (2.95, 4.1)] + brk((2.95, 4.1), (2.6, 4.5), 0.1, rng, 0.09) + brk((2.6, 4.5), (2.6, 3.55), 0.05, rng),
          [(3.3, 3.55), (3.55, 3.55), (3.55, 4.85)] + brk((3.55, 4.85), (3.05, 4.45), 0.08, rng, 0.09) + [(3.05, 4.25), (3.3, 4.25)]):
    t = WT + rng.uniform(-0.006, 0.006)
    b.prism(p, -t, t, CONC_B, mtx=sagm)
edge_bars(b, (2.95, 4.1), (2.6, 4.5), 2, (-0.3, 1), rng, mtx=sagm)
edge_bars(b, (3.55, 4.85), (3.05, 4.45), 3, (-0.2, 1), rng, mtx=sagm)
edge_bars(b, (2.6, 3.55), (2.1, 3.2), 2, (-1, 0.5), rng, mtx=sagm)
b.rock((1.05, 0.0, 0.32), (0.3, 0.25, 0.16), CONC_B, rng, fresh=CONC)
b.rock((3.85, -0.05, 0.3), (0.22, 0.2, 0.13), CONC_B, rng, fresh=CONC)
b.rock((1.55, -0.1, 0.27), (0.16, 0.14, 0.09), CONC_B, rng, fresh=CONC)
objects.append(b.done())

# ---------------- Ruin_Column ----------------
rng = random.Random(97)
b = Builder("Ruin_Column")
b.block(-0.2, 0.2, -0.2, 0.2, 0.02, 2.38, CONC_B, 0.2, rng, n=3, top_m=CONC)
b.block(-0.25, 0.25, -0.25, 0.25, 0.0, 0.14, CONC_B, 0.03, rng, n=2)                       # cracked plinth
for k, (sx, sy) in enumerate(((-1, -1), (1, -1), (1, 1), (-1, 1), (0, -1), (0, 1))):
    splay(b, (sx * 0.14, sy * 0.14, 2.1), rng.uniform(0.4, 0.65), rng, (sx * 0.6 + rng.uniform(-0.2, 0.2), sy * 0.25, 1), r=0.022)
b.sweep([(-0.15, -0.15, 2.48), (0.15, -0.15, 2.5), (0.16, 0.15, 2.46), (0.05, 0.25, 2.3)],
        [(-0.01, -0.01), (0.01, -0.01), (0.01, 0.01), (-0.01, 0.01)], REBAR)                # sprung stirrup tie
b.prism([(-0.21, 0.4), (-0.21, 1.6), (-0.1, 1.3), (-0.05, 0.9), (-0.12, 0.6)], -0.212, -0.198, SOOT)   # scorch streak
objects.append(b.done())

# ---------------- Street_Lamp ----------------
rng = random.Random(103)
b = Builder("Street_Lamp")
b.block(-0.2, 0.2, -0.2, 0.2, 0.0, 0.26, CONC_B, 0.04, rng, n=2)
b.cyl((0, 0, 0.29), 0.11, 0.06, RUST_D, segs=8, smooth=False)                               # base flange
pole = [(0, 0, 0.26), (0, 0, 1.4), (0.0, 0, 2.0), (0.06, 0, 2.6), (0.28, 0, 3.2), (0.68, 0, 3.7), (1.15, 0, 3.92),
        (1.5, 0, 3.9)]
b.tube(pole, 0.07, STEEL, segs=8, r1=0.04)
b.span(-0.075, 0.075, -0.09, -0.06, 0.55, 0.85, RUST_D)                                    # access hatch
b.cyl((0, 0, 0.42), 0.085, 0.12, RUST, segs=8, smooth=False)                                # base collar
head = Matrix.Translation((1.5, 0, 3.9)) @ rot("Y", 28)
b.prism([(-0.02, 0.05), (0.52, 0.03), (0.56, -0.04), (0.0, -0.06)], -0.11, 0.11, STEEL, mtx=head)      # lamp hood
b.prism([(0.06, -0.06), (0.48, -0.045), (0.40, -0.10), (0.30, -0.075), (0.2, -0.12), (0.1, -0.08)],
        -0.08, 0.08, GLASS, mtx=head)                                                       # what is left of the glass
b.tube([head @ Vector((0.3, 0.0, -0.06)), head @ Vector((0.32, 0.03, -0.3)), Vector((1.72, 0.04, 3.2)),
        Vector((1.68, 0.02, 2.95))], 0.009, CHAR, segs=5)                                   # dangling cable
sign = Matrix.Translation((0.0, -0.08, 2.15)) @ rot("Y", 7) @ rot("X", -6)
b.prism([(-0.25, -0.16), (0.24, -0.14), (0.26, 0.17), (-0.22, 0.15)], -0.012, 0.0, RUST, mtx=sign)    # blank rusted sign
b.span(-0.09, 0.09, -0.075, -0.05, 2.05, 2.08, STEEL)
b.span(-0.09, 0.09, -0.075, -0.05, 2.24, 2.27, STEEL)
objects.append(b.done())

# ---------------- save and export ----------------
for ob in objects:
    ob.location = (0, 0, 0)
bpy.ops.wm.save_as_mainfile(filepath=blend_path)

bounds = {}
for ob in objects:
    vs = [v.co for v in ob.data.vertices]
    lo = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs)))
    hi = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
    bounds[ob.name] = (lo, hi)

# The FBX exporter maps Blender -Y to Unity +Z, but the game camera looks down +Z from -Z:
# turn meshes 180 degrees about Z for export so fronts land on Unity -Z (same as build_props.py).
flip = Matrix.Rotation(math.pi, 4, "Z")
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
    lo, hi = bounds[ob.name]
    print(f"CITY_EXPORT {ob.name}: tris={sum(len(p.vertices) - 2 for p in ob.data.polygons)} "
          f"x {lo.x:.3f}..{hi.x:.3f}  y(depth) {lo.y:.3f}..{hi.y:.3f}  z(height) {lo.z:.3f}..{hi.z:.3f}  "
          f"mats={[m.name for m in ob.data.materials]}")
print(f"CITY_EXPORT wrote {fbx_path}")
