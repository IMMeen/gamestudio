"""Shared helpers for the city kit v2 and underground kit scripts (build_city_kit2.py, build_underground_kit.py).
Low-poly, flat-colour materials on ONE shared palette (the "trim sheet": a handful of named City2_ materials every piece draws
from, so the game needs few materials and the build stays small; wear and grime come from the game's texture-slimmed surface
shaders, not from per-piece textures). Units are metres = Unity units. Fronts face the camera along Blender -Y, +X is the
piece's forward / long axis, pivots are bottom-centre unless a piece says otherwise."""
import math
import os
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

PAL = {  # the shared palette (name: rgb, metallic, roughness, emission)
    "City2_Concrete": ((0.36, 0.35, 0.34), 0.0, 0.9, None),
    "City2_ConcreteDark": ((0.2, 0.2, 0.2), 0.0, 0.9, None),
    "City2_Asphalt": ((0.08, 0.08, 0.09), 0.0, 0.95, None),
    "City2_Steel": ((0.42, 0.44, 0.47), 0.8, 0.5, None),
    "City2_SteelDark": ((0.12, 0.13, 0.15), 0.7, 0.55, None),
    "City2_Rust": ((0.30, 0.13, 0.07), 0.4, 0.8, None),
    "City2_PaintWhite": ((0.62, 0.62, 0.6), 0.1, 0.6, None),
    "City2_PaintRed": ((0.45, 0.08, 0.06), 0.1, 0.6, None),
    "City2_PaintBlue": ((0.07, 0.14, 0.32), 0.1, 0.6, None),
    "City2_PaintYellow": ((0.62, 0.45, 0.07), 0.1, 0.6, None),
    "City2_PaintGreen": ((0.08, 0.28, 0.14), 0.1, 0.6, None),
    "City2_PaintGrey": ((0.25, 0.27, 0.29), 0.1, 0.65, None),
    "City2_Glass": ((0.05, 0.08, 0.09), 0.0, 0.15, None),
    "City2_Rubber": ((0.03, 0.03, 0.035), 0.0, 0.95, None),
    "City2_Hazard": ((0.7, 0.5, 0.05), 0.0, 0.7, None),
    "City2_HazardBlack": ((0.02, 0.02, 0.02), 0.0, 0.8, None),
    "City2_Tile": ((0.45, 0.5, 0.47), 0.0, 0.45, None),
    "City2_TileDark": ((0.12, 0.2, 0.17), 0.0, 0.5, None),
    "City2_Cable": ((0.02, 0.02, 0.025), 0.0, 0.8, None),
    "City2_Copper": ((0.55, 0.28, 0.12), 0.9, 0.45, None),
    "City2_Wood": ((0.28, 0.18, 0.1), 0.0, 0.85, None),
    "City2_Fabric": ((0.2, 0.12, 0.1), 0.0, 0.95, None),
    "City2_LampRed": ((0.8, 0.05, 0.03), 0.0, 0.3, (1.0, 0.1, 0.05)),
    "City2_LampAmber": ((0.8, 0.45, 0.05), 0.0, 0.3, (1.0, 0.6, 0.1)),
    "City2_LampGreen": ((0.2, 0.8, 0.4), 0.0, 0.3, (0.4, 1.0, 0.6)),
    "City2_LampBlue": ((0.1, 0.2, 0.9), 0.0, 0.3, (0.2, 0.3, 1.0)),
    "City2_Tube": ((0.6, 0.9, 0.75), 0.0, 0.3, (0.55, 1.0, 0.72)),
}
_M = {}


def mat(name):
    if name in _M:
        return _M[name]
    rgb, metal, rough, emit = PAL[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1)
        b.inputs["Emission Strength"].default_value = 3.0
    _M[name] = m
    return m


class Piece:
    """Collects primitives, then joins them into one mesh object named `name`, origin at the world origin."""

    def __init__(self, name, seg=2):
        self.name = name
        self.objs = []
        self.seg = seg          # bevel segments: 2 for crisp props, 4 for the rounded vehicles

    def _add(self, o, m, bevel):
        o.data.materials.clear()
        o.data.materials.append(mat(m))
        if bevel:
            bv = o.modifiers.new("b", "BEVEL")
            bv.width = bevel
            bv.segments = self.seg if bevel >= 0.08 else 2
        self.objs.append(o)
        return o

    def box(self, loc, size, m, rot=(0, 0, 0), bevel=0.008):
        bpy.ops.mesh.primitive_cube_add(location=loc)
        o = bpy.context.active_object
        o.scale = (size[0] / 2, size[1] / 2, size[2] / 2)
        o.rotation_euler = [math.radians(a) for a in rot]
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        return self._add(o, m, bevel)

    def cyl(self, loc, r, h, m, axis="z", verts=16, r2=None, bevel=0.0):
        if r2 is not None:
            bpy.ops.mesh.primitive_cone_add(location=loc, radius1=r, radius2=r2, depth=h, vertices=verts)
        else:
            bpy.ops.mesh.primitive_cylinder_add(location=loc, radius=r, depth=h, vertices=verts)
        o = bpy.context.active_object
        o.rotation_euler = {"z": (0, 0, 0), "x": (0, math.radians(90), 0), "y": (math.radians(90), 0, 0)}[axis]
        bpy.ops.object.shade_smooth()
        return self._add(o, m, bevel)

    def sphere(self, loc, r, m, scale=(1, 1, 1), seg=12):
        bpy.ops.mesh.primitive_uv_sphere_add(location=loc, radius=r, segments=seg, ring_count=seg // 2 + 1)
        o = bpy.context.active_object
        o.scale = scale
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        bpy.ops.object.shade_smooth()
        return self._add(o, m, 0)

    def prism(self, pts_xz, y0, y1, m, bevel=0.0):
        """A solid extruded along Y from a polygon in the XZ plane (counter-clockwise seen from -Y)."""
        bm = bmesh.new()
        vs = [bm.verts.new((x, y0, z)) for x, z in pts_xz]
        f = bm.faces.new(vs)
        r = bmesh.ops.extrude_face_region(bm, geom=[f])
        for v in [e for e in r["geom"] if isinstance(e, bmesh.types.BMVert)]:
            v.co.y = y1
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        me = bpy.data.meshes.new(self.name + "_p")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new(self.name + "_p", me)
        bpy.context.scene.collection.objects.link(o)
        bpy.context.view_layer.objects.active = o
        return self._add(o, m, bevel)

    def rod(self, a, b, r, m, verts=8):
        a, b = Vector(a), Vector(b)
        d = b - a
        bpy.ops.mesh.primitive_cylinder_add(location=(a + b) / 2, radius=r, depth=d.length, vertices=verts)
        o = bpy.context.active_object
        o.rotation_euler = Vector((0, 0, 1)).rotation_difference(d).to_euler()
        return self._add(o, m, 0)

    def lump(self, loc, size, m, seed, flat_bottom=True):
        """A ragged rubble lump: an icosphere with jittered vertices, squashed to `size`, optionally cut flat at the bottom."""
        rng = random.Random(seed)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.5)
        for v in bm.verts:
            v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) * (0.8 + rng.random() * 0.4)
            if flat_bottom:
                v.co.z = max(v.co.z, -size[2] * 0.28)
        me = bpy.data.meshes.new(self.name + "_l")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new(self.name + "_l", me)
        bpy.context.scene.collection.objects.link(o)
        o.location = loc
        bpy.context.view_layer.objects.active = o
        for p in me.polygons:
            p.use_smooth = False
        return self._add(o, m, 0)

    def finish(self):
        """Apply modifiers, join, name; the result is at the origin."""
        bpy.ops.object.select_all(action="DESELECT")
        for o in self.objs:
            bpy.context.view_layer.objects.active = o
            for md in list(o.modifiers):
                bpy.ops.object.modifier_apply(modifier=md.name)
            bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
            o.select_set(True)
        bpy.context.view_layer.objects.active = self.objs[0]
        bpy.ops.object.join()
        o = bpy.context.active_object
        o.name = self.name
        o.data.name = self.name
        for p in o.data.polygons:
            pass
        return o


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    _M.clear()


def export_and_sheet(pieces, fbx_path, out_dir, label, cols=6, spacing=None, cell=420, notes=None):
    """Exports every finished piece (one top-level mesh each, at its own origin) to one FBX, then lays them out in a grid and
    renders one tile each (3/4 view, transparent) into out_dir for the sheet composer."""
    os.makedirs(os.path.dirname(fbx_path), exist_ok=True)
    os.makedirs(out_dir, exist_ok=True)
    flip = Matrix.Rotation(math.pi, 4, "Z")
    for o in pieces:
        o.data.transform(flip)
    bpy.ops.object.select_all(action="DESELECT")
    for o in pieces:
        o.select_set(True)
    bpy.context.view_layer.objects.active = pieces[0]
    bpy.ops.export_scene.fbx(filepath=fbx_path, use_selection=True, object_types={"MESH"}, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True, axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=False, bake_anim=False)
    for o in pieces:
        o.data.transform(flip)   # back to Blender orientation for the renders
    # ---- renders ----
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 24
    sc.cycles.device = "CPU"
    sc.render.film_transparent = True
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w")
    sc.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.1, 0.11, 0.12, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.9
    for name, loc, e in (("key", (-6, -8, 7), 900), ("fill", (8, -5, 3), 300), ("rim", (3, 9, 6), 700)):
        l = bpy.data.lights.new(name, "AREA")
        l.energy = e
        l.size = 5
        ob = bpy.data.objects.new(name, l)
        sc.collection.objects.link(ob)
        ob.location = loc
        ob.rotation_euler = (Vector((0, 0, 1)) - ob.location).to_track_quat("-Z", "Y").to_euler()
    bpy.ops.mesh.primitive_plane_add(size=60, location=(0, 0, 0))
    bpy.context.active_object.is_shadow_catcher = True
    cd = bpy.data.cameras.new("c")
    cam = bpy.data.objects.new("c", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    cd.type = "ORTHO"
    sc.render.resolution_x = sc.render.resolution_y = cell
    for o in pieces:
        bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
        c = sum(bb, Vector()) / 8
        size = max(max(v[i] for v in bb) - min(v[i] for v in bb) for i in range(3))
        cd.ortho_scale = size * 1.25
        cam.location = c + Vector((-0.75, -1.0, 0.7)).normalized() * 40
        cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
        for p in pieces:
            p.hide_render = p is not o
        sc.render.filepath = os.path.join(out_dir, o.name + ".png")
        bpy.ops.render.render(write_still=True)
        dims = o.dimensions
        print(f"KIT {label} {o.name} dims=({dims.x:.2f},{dims.y:.2f},{dims.z:.2f}) tris={sum(len(p.vertices) - 2 for p in o.data.polygons)}")
