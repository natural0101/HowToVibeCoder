"""Build AAA 1998 Moscow-City Art-Deco Service / Technical Double-Door Assembly (tech_door_aaa.glb).

Drop-in replacement for Floor1SceneBuilder.cs TechDoor:
- Clear double-leaf opening: W = 1.85m, H = 2.70m
- Full stepped architrave surround: W = 2.29m, H = 2.82m (clears BuildSign bottom at Y=2.825m!), D = 0.30m
- Origin: (0, 0, 0) at bottom-center of threshold on floor
- Coordinate convention: Blender Z-up front=-Y -> glTF Y-up front=+Z
- Target triangle budget: 12,000 - 25,000 tris, triangulated, chamfered bevels + weighted normals, embedded 2K PBR maps.
"""

import os
import math
import json
import struct
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\door"
TEX_DIR = os.path.join(WORK_DIR, "textures")
RENDER_DIR = os.path.join(WORK_DIR, "renders")
os.makedirs(RENDER_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def load_image(filename, colorspace="sRGB"):
    path = os.path.join(TEX_DIR, filename)
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = colorspace
    try:
        img.pack()
    except Exception:
        pass
    return img


def make_pbr_mat(
    name,
    albedo_file=None,
    base_color=(0.5, 0.5, 0.5, 1.0),
    orm_file=None,
    metallic_val=0.0,
    roughness_val=0.35,
    normal_file=None,
    normal_strength=0.65,
    emissive_file=None,
    emissive_color=None,
    emissive_strength=0.0,
):
    mat = bpy.data.materials.new(name=name)
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (560, 0)

    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (180, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    bsdf.inputs["Base Color"].default_value = base_color
    bsdf.inputs["Metallic"].default_value = metallic_val
    bsdf.inputs["Roughness"].default_value = roughness_val

    if albedo_file:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = load_image(albedo_file, "sRGB")
        tex.location = (-460, 320)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])

    if orm_file:
        # glTF 2.0 standard packed ORM: G=Roughness, B=Metallic (single texture, zero exporter warnings!)
        orm = nt.nodes.new("ShaderNodeTexImage")
        orm.image = load_image(orm_file, "Non-Color")
        orm.location = (-460, 20)
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        sep.location = (-160, 20)
        nt.links.new(orm.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
        nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])

    if normal_file:
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = load_image(normal_file, "Non-Color")
        ntex.location = (-460, -280)
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = normal_strength
        nmap.location = (-140, -280)
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    if emissive_file and emissive_strength > 0.0:
        etex = nt.nodes.new("ShaderNodeTexImage")
        etex.image = load_image(emissive_file, "sRGB")
        etex.location = (-460, -540)
        nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    elif emissive_color is not None and emissive_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = emissive_color
        bsdf.inputs["Emission Strength"].default_value = emissive_strength

    return mat


def build_materials():
    mats = {}
    mats["steel"] = make_pbr_mat(
        "M_BrushedSatinSteel",
        albedo_file="brushed_steel_albedo.png",
        orm_file="brushed_steel_orm.png",
        normal_file="brushed_steel_normal.png",
        normal_strength=0.42,
    )
    mats["kickplate"] = make_pbr_mat(
        "M_KickplateStainless",
        albedo_file="kickplate_steel_albedo.png",
        orm_file="kickplate_steel_orm.png",
        normal_file="kickplate_steel_normal.png",
        normal_strength=0.48,
    )
    mats["brass"] = make_pbr_mat(
        "M_BrushedAntiqueBrass",
        albedo_file="brushed_brass_albedo.png",
        orm_file="brushed_brass_orm.png",
        normal_file="brushed_brass_normal.png",
        normal_strength=0.38,
    )
    mats["bronze"] = make_pbr_mat(
        "M_DarkArchitecturalBronze",
        albedo_file="dark_bronze_albedo.png",
        orm_file="dark_bronze_orm.png",
        normal_file="dark_bronze_normal.png",
        normal_strength=0.44,
    )
    mats["gunmetal"] = make_pbr_mat(
        "M_KeycardGunmetal",
        albedo_file="gunmetal_albedo.png",
        orm_file="gunmetal_orm.png",
        normal_file="gunmetal_normal.png",
        normal_strength=0.40,
    )
    mats["walnut"] = make_pbr_mat(
        "M_ExecutiveDarkWalnut",
        albedo_file="dark_walnut_albedo.png",
        orm_file="dark_walnut_orm.png",
        normal_file="dark_walnut_normal.png",
        normal_strength=0.58,
    )
    mats["wired_glass"] = make_pbr_mat(
        "M_FrostedWiredVisionGlass",
        albedo_file="wired_glass_albedo.png",
        orm_file="wired_glass_orm.png",
        normal_file="wired_glass_normal.png",
        normal_strength=0.62,
        emissive_file="wired_glass_emissive.png",
        emissive_strength=1.25,
    )
    mats["reader_face"] = make_pbr_mat(
        "M_KeycardReaderFace",
        albedo_file="reader_face_albedo.png",
        orm_file="reader_face_orm.png",
        emissive_file="reader_face_emissive.png",
        emissive_strength=2.2,
    )
    mats["rubber"] = make_pbr_mat(
        "M_AcousticSealRubber",
        albedo_file="rubber_albedo.png",
        orm_file="rubber_orm.png",
        normal_file="rubber_normal.png",
        normal_strength=0.35,
    )
    mats["led_green"] = make_pbr_mat(
        "M_ReaderLedGreen",
        base_color=(0.02, 0.85, 0.24, 1.0),
        metallic_val=0.0,
        roughness_val=0.10,
        emissive_color=(0.02, 1.00, 0.22, 1.0),
        emissive_strength=4.6,
    )
    mats["led_amber"] = make_pbr_mat(
        "M_ReaderLedAmber",
        base_color=(0.95, 0.45, 0.04, 1.0),
        metallic_val=0.0,
        roughness_val=0.12,
        emissive_color=(1.00, 0.42, 0.03, 1.0),
        emissive_strength=3.8,
    )
    mats["led_red_off"] = make_pbr_mat(
        "M_ReaderLedRedOff",
        base_color=(0.24, 0.02, 0.02, 1.0),
        metallic_val=0.0,
        roughness_val=0.12,
    )
    return mats


class MeshBuilder:
    """High-precision architectural bmesh builder grouped by material with chamfer bevels & weighted normals."""

    def __init__(self, mats, prefix="TechDoor"):
        self.mats = mats
        self.prefix = prefix
        self.bms = {}
        self.uv_scales = {
            "steel": 0.72,
            "kickplate": 1.25,
            "brass": 1.35,
            "bronze": 0.90,
            "gunmetal": 2.60,
            "walnut": 0.75,
            "wired_glass": 1.85,
            "rubber": 2.0,
            "led_green": 1.0,
            "led_amber": 1.0,
            "led_red_off": 1.0,
        }

    def bm(self, key):
        if key not in self.bms:
            self.bms[key] = bmesh.new()
        return self.bms[key]

    def _bevel_verts_edges(self, bm, verts, bevel=0.0, segments=1):
        if bevel <= 0.0003:
            return
        vset = set(verts)
        edges = [e for e in bm.edges if e.verts[0] in vset and e.verts[1] in vset]
        if edges:
            bmesh.ops.bevel(
                bm,
                geom=edges,
                offset=bevel,
                offset_type="OFFSET",
                segments=segments,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )

    def box(self, mat_key, x0, x1, y0, y1, z0, z1, bevel=0.004, segments=1):
        bm = self.bm(mat_key)
        cx, cy, cz = 0.5 * (x0 + x1), 0.5 * (y0 + y1), 0.5 * (z0 + z1)
        sx, sy, sz = abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)
        if sx < 1e-5 or sy < 1e-5 or sz < 1e-5:
            return
        m = Matrix.Translation((cx, cy, cz)) @ Matrix.Diagonal((sx, sy, sz, 1.0))
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        b_clamped = min(bevel, sx * 0.24, sy * 0.24, sz * 0.24)
        if b_clamped > 0.0003:
            self._bevel_verts_edges(bm, res["verts"], b_clamped, segments)

    def rot_box(self, mat_key, center, size, rot_euler=(0.0, 0.0, 0.0), bevel=0.003, segments=1):
        bm = self.bm(mat_key)
        sx, sy, sz = size
        m = (
            Matrix.Translation(center)
            @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
            @ Matrix.Diagonal((sx, sy, sz, 1.0))
        )
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        b_clamped = min(bevel, sx * 0.22, sy * 0.22, sz * 0.22)
        if b_clamped > 0.0003:
            self._bevel_verts_edges(bm, res["verts"], b_clamped, segments)

    def cylinder(self, mat_key, center, r_bot, r_top, height, segs=12, rot_euler=(0.0, 0.0, 0.0), bevel=0.0014):
        bm = self.bm(mat_key)
        m = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        res = bmesh.ops.create_cone(
            bm,
            cap_ends=True,
            cap_tris=False,
            segments=segs,
            radius1=r_bot,
            radius2=r_top,
            depth=height,
            matrix=m,
        )
        if bevel > 0.0003:
            vset = set(res["verts"])
            cap_edges = [
                e for e in bm.edges
                if e.verts[0] in vset and e.verts[1] in vset
                and any(len(f.verts) > 4 for f in e.link_faces)
            ]
            if cap_edges:
                bmesh.ops.bevel(
                    bm,
                    geom=cap_edges,
                    offset=min(bevel, min(r_bot, r_top) * 0.35, height * 0.28),
                    offset_type="OFFSET",
                    segments=1,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )

    def sphere(self, mat_key, center, radius, segs=10, rings=6, scale=(1.0, 1.0, 1.0)):
        bm = self.bm(mat_key)
        m = Matrix.Translation(center) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=radius, matrix=m)

    def extrude_xz_poly(self, mat_key, pts_xz, y0, y1, bevel=0.003, segments=1):
        bm = self.bm(mat_key)
        v_front = [bm.verts.new((x, y0, z)) for (x, z) in pts_xz]
        v_back = [bm.verts.new((x, y1, z)) for (x, z) in pts_xz]
        n = len(pts_xz)
        faces = [bm.faces.new(v_front), bm.faces.new(list(reversed(v_back)))]
        for i in range(n):
            j = (i + 1) % n
            faces.append(bm.faces.new([v_front[i], v_front[j], v_back[j], v_back[i]]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        if bevel > 0.0003:
            self._bevel_verts_edges(bm, v_front + v_back, bevel, segments)

    def extrude_yz_poly(self, mat_key, pts_yz, x0, x1, bevel=0.0025, segments=1):
        bm = self.bm(mat_key)
        v0 = [bm.verts.new((x0, y, z)) for (y, z) in pts_yz]
        v1 = [bm.verts.new((x1, y, z)) for (y, z) in pts_yz]
        n = len(pts_yz)
        faces = [bm.faces.new(v0), bm.faces.new(list(reversed(v1)))]
        for i in range(n):
            j = (i + 1) % n
            faces.append(bm.faces.new([v0[i], v0[j], v1[j], v1[i]]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)
        if bevel > 0.0003:
            self._bevel_verts_edges(bm, v0 + v1, bevel, segments)

    def mitered_u_frame(self, mat_key, x_in, x_out, z_bot, z_in_top, z_out_top, y0, y1, bevel=0.003, segments=1):
        self.extrude_xz_poly(mat_key, [(-x_out, z_bot), (-x_in, z_bot), (-x_in, z_in_top), (-x_out, z_out_top)], y0, y1, bevel, segments)
        self.extrude_xz_poly(mat_key, [(x_in, z_bot), (x_out, z_bot), (x_out, z_out_top), (x_in, z_in_top)], y0, y1, bevel, segments)
        self.extrude_xz_poly(mat_key, [(-x_in, z_in_top), (x_in, z_in_top), (x_out, z_out_top), (-x_out, z_out_top)], y0, y1, bevel, segments)

    def mitered_rect_frame(self, mat_key, x_in0, x_in1, z_in0, z_in1, border, y0, y1, bevel=0.002, segments=1):
        xo0, xo1 = x_in0 - border, x_in1 + border
        zo0, zo1 = z_in0 - border, z_in1 + border
        self.extrude_xz_poly(mat_key, [(xo0, zo0), (x_in0, z_in0), (x_in0, z_in1), (xo0, zo1)], y0, y1, bevel, segments)
        self.extrude_xz_poly(mat_key, [(x_in1, z_in0), (xo1, zo0), (xo1, zo1), (x_in1, z_in1)], y0, y1, bevel, segments)
        self.extrude_xz_poly(mat_key, [(x_in0, z_in1), (x_in1, z_in1), (xo1, zo1), (xo0, zo1)], y0, y1, bevel, segments)
        self.extrude_xz_poly(mat_key, [(xo0, zo0), (xo1, zo0), (x_in1, z_in0), (x_in0, z_in0)], y0, y1, bevel, segments)

    def sweep_rings(self, mat_key, ring_pts_list, cap_start=True, cap_end=True):
        bm = self.bm(mat_key)
        rings = [[bm.verts.new(p) for p in ring] for ring in ring_pts_list]
        n = len(rings[0])
        faces = []
        for i in range(len(rings) - 1):
            r0, r1 = rings[i], rings[i + 1]
            for j in range(n):
                jn = (j + 1) % n
                faces.append(bm.faces.new([r0[j], r0[jn], r1[jn], r1[j]]))
        if cap_start:
            faces.append(bm.faces.new(list(reversed(rings[0]))))
        if cap_end:
            faces.append(bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def pipe_between(self, mat_key, p0, p1, radius, segs=10, bevel=0.001):
        v0, v1 = Vector(p0), Vector(p1)
        diff = v1 - v0
        length = diff.length
        if length < 1e-5:
            return
        mid = (v0 + v1) * 0.5
        rot = diff.normalized().to_track_quat("Z", "Y").to_euler("XYZ")
        self.cylinder(mat_key, mid, radius, radius, length, segs=segs, rot_euler=rot, bevel=bevel)

    def finalize_to_collection(self, col_name, custom_objs=None):
        col = bpy.data.collections.new(col_name)
        bpy.context.scene.collection.children.link(col)
        created = []

        for key, bm in self.bms.items():
            if len(bm.verts) == 0:
                bm.free()
                continue
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            uv_layer = bm.loops.layers.uv.verify()
            sc = self.uv_scales.get(key, 0.85)
            for f in bm.faces:
                n = f.normal
                ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
                for loop in f.loops:
                    co = loop.vert.co
                    if az >= ax and az >= ay:
                        u, v = co.x * sc, co.y * sc
                    elif ay >= ax and ay >= az:
                        u, v = co.x * sc, co.z * sc
                    else:
                        u, v = co.y * sc, co.z * sc
                    loop[uv_layer].uv = (u, v)

            mesh = bpy.data.meshes.new(f"{self.prefix}_{key}")
            bm.to_mesh(mesh)
            bm.free()
            mesh.materials.append(self.mats[key])

            if len(mesh.polygons) > 0:
                mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))

            obj = bpy.data.objects.new(f"{self.prefix}_{key}", mesh)
            col.objects.link(obj)
            bpy.context.view_layer.objects.active = obj

            wn = obj.modifiers.new("WeightedNormal", "WEIGHTED_NORMAL")
            wn.mode = "FACE_AREA"
            wn.weight = 50
            wn.keep_sharp = False
            tri = obj.modifiers.new("Triangulate", "TRIANGULATE")
            tri.quad_method = "BEAUTY"
            tri.ngon_method = "BEAUTY"
            tri.keep_custom_normals = True
            bpy.ops.object.modifier_apply(modifier=wn.name)
            bpy.ops.object.modifier_apply(modifier=tri.name)

            created.append(obj)

        if custom_objs:
            for obj in custom_objs:
                col.objects.link(obj)
                bpy.context.view_layer.objects.active = obj
                tri = obj.modifiers.new("Triangulate", "TRIANGULATE")
                tri.keep_custom_normals = True
                bpy.ops.object.modifier_apply(modifier=tri.name)
                created.append(obj)

        return col, created


def build_sculpted_lever_handle(mb, x_rose, y_plate, z_rose, side_dir, leaf_dir, is_hero=True):
    """Build museum-grade ergonomic curved Art-Deco brushed-brass lever handle with safety return tail."""
    r_segs = 14 if is_hero else 10
    mb.cylinder("brass", (x_rose, y_plate + side_dir * 0.0055, z_rose), 0.026, 0.0235, 0.011,
                segs=r_segs, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0018)
    mb.cylinder("brass", (x_rose, y_plate + side_dir * 0.013, z_rose), 0.0165, 0.0145, 0.009,
                segs=r_segs - 2, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0012)

    path = [
        # (dx, dy_out, dz, rx_width, rz_height)
        (0.000, 0.015, 0.000, 0.0108, 0.0108),
        (0.000, 0.032, 0.000, 0.0098, 0.0102),
        (0.006, 0.048, 0.000, 0.0092, 0.0115),
        (0.020, 0.059, 0.000, 0.0078, 0.0136),
        (0.048, 0.062, 0.000, 0.0072, 0.0150),
        (0.082, 0.062, 0.000, 0.0070, 0.0148),
        (0.112, 0.059, 0.000, 0.0068, 0.0136),
        (0.132, 0.050, 0.000, 0.0066, 0.0122),
        (0.140, 0.036, 0.000, 0.0064, 0.0110),
        (0.134, 0.024, 0.000, 0.0054, 0.0096),
    ]

    pts_world = [
        Vector((x_rose + leaf_dir * dx, y_plate + side_dir * dy, z_rose + dz))
        for (dx, dy, dz, _, _) in path
    ]
    n_radial = 12 if is_hero else 8
    rings = []
    for idx, p in enumerate(pts_world):
        if idx == 0:
            tang = (pts_world[1] - pts_world[0]).normalized()
        elif idx == len(pts_world) - 1:
            tang = (pts_world[-1] - pts_world[-2]).normalized()
        else:
            tang = (pts_world[idx + 1] - pts_world[idx - 1]).normalized()

        up = Vector((0.0, 0.0, 1.0))
        side_v = tang.cross(up)
        if side_v.length < 1e-4:
            side_v = Vector((1.0, 0.0, 0.0))
        else:
            side_v.normalize()
        up_ortho = side_v.cross(tang).normalized()

        rx, rz = path[idx][3], path[idx][4]
        ring = []
        for k in range(n_radial):
            ang = 2.0 * math.pi * k / n_radial
            ca, sa = math.cos(ang), math.sin(ang)
            ex = rx * (abs(ca) ** 0.84) * (1.0 if ca >= 0 else -1.0)
            ez = rz * (abs(sa) ** 0.80) * (1.0 if sa >= 0 else -1.0)
            ring.append(p + side_v * ex + up_ortho * ez)
        rings.append(ring)

    mb.sweep_rings("brass", rings, cap_start=True, cap_end=True)


def build_escutcheon_and_lock(mb, x_c, y_leaf_face, side_dir, leaf_dir, is_active_front=False, is_hero=True):
    """Build stepped Art-Deco brass escutcheon backplate, screws, lever, Euro lock cylinder & indicator."""
    z_mid = 1.072
    y0 = y_leaf_face
    y1 = y_leaf_face + side_dir * 0.011
    ya, yb = min(y0, y1), max(y0, y1)

    # Stepped Art-Deco escutcheon backplate
    mb.box("brass", x_c - 0.029, x_c + 0.029, ya, yb, z_mid - 0.120, z_mid + 0.120, bevel=0.0024, segments=2 if is_hero else 1)
    for sz in (-1, 1):
        z_base = z_mid + sz * 0.120
        mb.box("brass", x_c - 0.022, x_c + 0.022, ya, yb,
               min(z_base, z_base + sz * 0.015), max(z_base, z_base + sz * 0.015), bevel=0.002, segments=1)
        mb.box("brass", x_c - 0.014, x_c + 0.014, ya, yb,
               min(z_base + sz * 0.015, z_base + sz * 0.025), max(z_base + sz * 0.015, z_base + sz * 0.025),
               bevel=0.0018, segments=1)

    y_acc = y1 + side_dir * 0.0006
    mb.box("bronze", x_c - 0.022, x_c + 0.022, min(y1 - side_dir * 0.001, y_acc), max(y1 - side_dir * 0.001, y_acc),
           z_mid - 0.106, z_mid + 0.106, bevel=0.0008, segments=1)
    y_in1 = y1 + side_dir * 0.0024
    mb.box("brass", x_c - 0.0195, x_c + 0.0195, min(y1, y_in1), max(y1, y_in1),
           z_mid - 0.102, z_mid + 0.102, bevel=0.0012, segments=1)

    if is_hero:
        for sx in (-0.0185, 0.0185):
            for sz in (-0.106, 0.106):
                mb.cylinder("bronze", (x_c + sx, y1 + side_dir * 0.002, z_mid + sz), 0.0032, 0.0028, 0.0026,
                            segs=6, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)

    # Sculpted curved brass lever handle at Z = 1.104
    build_sculpted_lever_handle(mb, x_c, y_in1, 1.104, side_dir, leaf_dir, is_hero=is_hero)

    # Euro-profile keyhole lock cylinder at Z = 1.008
    z_lock = 1.008
    c_segs = 12 if is_hero else 8
    mb.cylinder("bronze", (x_c, y_in1 + side_dir * 0.0045, z_lock + 0.004), 0.014, 0.013, 0.009,
                segs=c_segs, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0015 if is_hero else 0.0)
    mb.box("bronze", x_c - 0.0068, x_c + 0.0068,
           min(y_in1, y_in1 + side_dir * 0.008), max(y_in1, y_in1 + side_dir * 0.008),
           z_lock - 0.016, z_lock + 0.004, bevel=0.0012, segments=1)
    mb.cylinder("brass", (x_c, y_in1 + side_dir * 0.0072, z_lock + 0.004), 0.0088, 0.0085, 0.005,
                segs=c_segs, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0006 if is_hero else 0.0)
    mb.box("rubber", x_c - 0.0018, x_c + 0.0018,
           min(y_in1 + side_dir * 0.008, y_in1 + side_dir * 0.0105),
           max(y_in1 + side_dir * 0.008, y_in1 + side_dir * 0.0105),
           z_lock - 0.010, z_lock + 0.009, bevel=0.0, segments=1)

    if is_active_front:
        z_ind = 1.164
        mb.cylinder("bronze", (x_c, y_in1 + side_dir * 0.0032, z_ind), 0.010, 0.0095, 0.0065,
                    segs=10, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.001)
        mb.cylinder("led_amber", (x_c, y_in1 + side_dir * 0.006, z_ind), 0.0055, 0.0048, 0.0028,
                    segs=10, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)


def build_barrel_hinge(mb, x_jamb, y_hinge, z_center, side_x):
    """Build a sculpted 5-knuckle commercial brushed-brass barrel hinge with turned ball finials."""
    k_h = 0.0255
    for k in range(-2, 3):
        zk = z_center + k * 0.0272
        mb.cylinder("brass", (x_jamb, y_hinge, zk), 0.0138, 0.0138, k_h, segs=12, bevel=0.0014)
        if k < 2:
            mb.cylinder("bronze", (x_jamb, y_hinge, zk + 0.0136), 0.0130, 0.0130, 0.0024, segs=10, bevel=0.0)

    for sz in (-1, 1):
        z_cap = z_center + sz * 0.072
        mb.cylinder("brass", (x_jamb, y_hinge, z_cap), 0.0138, 0.0085, 0.009, segs=10, bevel=0.001)
        mb.sphere("brass", (x_jamb, y_hinge, z_cap + sz * 0.012), 0.0115, segs=10, rings=6)

    x_leaf0 = x_jamb - side_x * 0.036
    x_leaf1 = x_jamb - side_x * 0.004
    mb.box("brass", min(x_leaf0, x_leaf1), max(x_leaf0, x_leaf1),
           y_hinge + 0.001, y_hinge + 0.012, z_center - 0.068, z_center + 0.068, bevel=0.0014, segments=1)
    for sz in (-0.044, 0.0, 0.044):
        mb.cylinder("bronze", (x_jamb - side_x * 0.022, y_hinge + 0.0005, z_center + sz), 0.0032, 0.0028, 0.0024,
                    segs=6, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)


def build_hydraulic_door_closer(mb):
    """Build overhead hydraulic door closer body + articulated 2-link scissor arm on front (-Y) right leaf."""
    mb.box("bronze", 0.145, 0.435, -0.052, -0.043, 2.578, 2.656, bevel=0.002, segments=1)
    for sx in (0.162, 0.418):
        for sz in (2.592, 2.642):
            mb.cylinder("brass", (sx, -0.053, sz), 0.004, 0.0035, 0.003,
                        segs=6, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)

    mb.box("bronze", 0.172, 0.408, -0.106, -0.052, 2.584, 2.650, bevel=0.0055, segments=2)
    mb.box("brass", 0.176, 0.404, -0.108, -0.102, 2.612, 2.622, bevel=0.0012, segments=1)
    for sx in (0.168, 0.412):
        mb.cylinder("brass", (sx, -0.079, 2.617), 0.022, 0.020, 0.008,
                    segs=12, rot_euler=(0, math.pi * 0.5, 0), bevel=0.0012)
        if sx < 0.25:
            mb.cylinder("gunmetal", (sx - 0.004, -0.079, 2.626), 0.0042, 0.0042, 0.004,
                        segs=6, rot_euler=(0, math.pi * 0.5, 0), bevel=0.0)
            mb.cylinder("gunmetal", (sx - 0.004, -0.079, 2.608), 0.0042, 0.0042, 0.004,
                        segs=6, rot_euler=(0, math.pi * 0.5, 0), bevel=0.0)

    p_spindle = Vector((0.235, -0.079, 2.674))
    mb.cylinder("steel", (p_spindle.x, p_spindle.y, 2.662), 0.013, 0.013, 0.028, segs=10, bevel=0.0012)
    mb.cylinder("brass", (p_spindle.x, p_spindle.y, 2.681), 0.010, 0.009, 0.009, segs=6, bevel=0.001)

    p_elbow = Vector((0.465, -0.195, 2.688))
    p_shoe = Vector((0.575, -0.102, 2.712))

    arm_vec = p_elbow - p_spindle
    arm_mid = (p_spindle + p_elbow) * 0.5
    arm_yaw = math.atan2(arm_vec.y, arm_vec.x)
    arm_pitch = -math.asin(max(-1.0, min(1.0, arm_vec.z / arm_vec.length)))
    mb.rot_box("bronze", arm_mid, (arm_vec.length, 0.018, 0.013), (0.0, arm_pitch, arm_yaw), bevel=0.0022, segments=1)
    mb.cylinder("brass", p_elbow, 0.0115, 0.0115, 0.028, segs=10, bevel=0.0015)

    mb.pipe_between("steel", p_elbow + Vector((0, 0, 0.008)), p_shoe, radius=0.0062, segs=10, bevel=0.001)
    mid_fore = (p_elbow + Vector((0, 0, 0.008)) + p_shoe) * 0.5
    mb.pipe_between("brass", mid_fore - (p_shoe - p_elbow).normalized() * 0.024,
                    mid_fore + (p_shoe - p_elbow).normalized() * 0.024, radius=0.0088, segs=10, bevel=0.0012)

    mb.box("bronze", 0.525, 0.625, -0.120, -0.080, 2.700, 2.734, bevel=0.0025, segments=1)
    mb.cylinder("brass", p_shoe, 0.0095, 0.0095, 0.022, segs=10, bevel=0.001)
    for sx in (0.542, 0.608):
        mb.cylinder("brass", (sx, -0.121, 2.717), 0.0038, 0.0034, 0.003,
                    segs=6, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)


def build_security_keycard_reader(mb, mats):
    """Build 1998 Moscow-City Security Keycard Reader mounted on the right walnut architrave pilaster."""
    xc = 1.064
    zc = 1.255
    yf = -0.148

    # Stepped brushed antique-brass mounting backplate
    mb.box("brass", xc - 0.056, xc + 0.056, yf - 0.008, yf + 0.002, zc - 0.095, zc + 0.095, bevel=0.0022, segments=2)
    for sx in (-0.046, 0.046):
        for sz in (-0.085, 0.085):
            mb.cylinder("bronze", (xc + sx, yf - 0.009, zc + sz), 0.0032, 0.0028, 0.0026,
                        segs=6, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)

    # Anodized gunmetal reader main chassis + real vertical magnetic-stripe swipe slot!
    mb.box("gunmetal", xc - 0.048, xc + 0.032, yf - 0.036, yf - 0.008, zc - 0.086, zc + 0.086, bevel=0.0038, segments=2)
    mb.box("gunmetal", xc + 0.038, xc + 0.048, yf - 0.035, yf - 0.008, zc - 0.086, zc + 0.086, bevel=0.0025, segments=1)
    mb.box("bronze", xc + 0.030, xc + 0.040, yf - 0.017, yf - 0.008, zc - 0.085, zc + 0.085, bevel=0.001, segments=1)
    mb.box("steel", xc + 0.031, xc + 0.0335, yf - 0.030, yf - 0.017, zc - 0.028, zc + 0.028, bevel=0.0005, segments=1)

    # Chamfered antique-brass bezel around upper acrylic status screen
    mb.mitered_rect_frame("brass", xc - 0.038, xc + 0.022, zc + 0.014, zc + 0.074, border=0.0045,
                          y0=yf - 0.039, y1=yf - 0.034, bevel=0.0012, segments=1)

    # Custom planar UV smoked-acrylic RFID face plate
    bm_f = bmesh.new()
    x0, x1 = xc - 0.038, xc + 0.022
    z0, z1 = zc + 0.014, zc + 0.074
    yy = yf - 0.0372
    v0 = bm_f.verts.new((x0, yy, z0))
    v1 = bm_f.verts.new((x1, yy, z0))
    v2 = bm_f.verts.new((x1, yy, z1))
    v3 = bm_f.verts.new((x0, yy, z1))
    f = bm_f.faces.new([v0, v1, v2, v3])
    bmesh.ops.recalc_face_normals(bm_f, faces=[f])
    if f.normal.y > 0:
        f.normal_flip()
    uv_l = bm_f.loops.layers.uv.verify()
    for loop in f.loops:
        co = loop.vert.co
        loop[uv_l].uv = ((co.x - x0) / (x1 - x0), (co.z - z0) / (z1 - z0))

    face_mesh = bpy.data.meshes.new("TechDoor_ReaderAcrylicFace")
    bm_f.to_mesh(face_mesh)
    bm_f.free()
    face_mesh.materials.append(mats["reader_face"])
    face_obj = bpy.data.objects.new("TechDoor_ReaderAcrylicFace", face_mesh)

    # 3 Prominent Sculpted Domed Jewel Status LEDs in chamfered brass bezels (Emerald Green ON, Warm Amber STANDBY, Red OFF)
    z_led = zc - 0.001
    for lx, mat_led in [
        (xc - 0.027, "led_green"),
        (xc - 0.008, "led_amber"),
        (xc + 0.011, "led_red_off"),
    ]:
        mb.cylinder("brass", (lx, yf - 0.0375, z_led), 0.0064, 0.0058, 0.0052,
                    segs=10, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0008)
        mb.sphere(mat_led, (lx, yf - 0.0398, z_led), 0.0046, segs=10, rings=6, scale=(1.0, 0.72, 1.0))

    # Recessed 3x4 Tactile Metallic PIN Keypad (12 sculpted chamfered keycaps)
    mb.mitered_rect_frame("bronze", xc - 0.038, xc + 0.022, zc - 0.075, zc - 0.015, border=0.0035,
                          y0=yf - 0.0385, y1=yf - 0.034, bevel=0.001, segments=1)
    mb.box("rubber", xc - 0.038, xc + 0.022, yf - 0.0365, yf - 0.034, zc - 0.075, zc - 0.015, bevel=0.0, segments=1)
    for row in range(4):
        for col in range(3):
            kx = (xc - 0.028) + col * 0.020
            kz = (zc - 0.024) - row * 0.0142
            kmat = "brass" if (row == 3 and col == 2) else ("bronze" if (row == 3 and col == 0) else "steel")
            mb.box(kmat, kx - 0.0068, kx + 0.0068, yf - 0.0418, yf - 0.0355, kz - 0.0048, kz + 0.0048,
                   bevel=0.0012, segments=1)

    # Bottom armored brass conduit compression gland & stub entering architrave
    mb.cylinder("brass", (xc - 0.008, yf - 0.022, zc - 0.095), 0.0095, 0.0085, 0.018, segs=8, bevel=0.001)
    mb.cylinder("bronze", (xc - 0.008, yf - 0.022, zc - 0.114), 0.0068, 0.0068, 0.028, segs=8, bevel=0.0)
    mb.pipe_between("bronze", (xc - 0.008, yf - 0.022, zc - 0.126), (xc - 0.008, yf + 0.004, zc - 0.126),
                    radius=0.0068, segs=8, bevel=0.0)
    mb.cylinder("brass", (xc - 0.008, yf - 0.003, zc - 0.126), 0.0105, 0.0105, 0.008,
                segs=8, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.001)

    return face_obj


def build_tech_door_assembly(mats):
    mb = MeshBuilder(mats, prefix="TechDoor")

    # ==========================================================================
    # 1. DARK BRONZE THRESHOLD KICK-SILL WITH SLOPED RAMPS & ANTI-SLIP TREADS
    # ==========================================================================
    sill_profile = [
        (-0.168, 0.000),
        (0.168, 0.000),
        (0.168, 0.005),
        (0.130, 0.022),
        (0.118, 0.024),
        (-0.118, 0.024),
        (-0.130, 0.022),
        (-0.168, 0.005),
    ]
    mb.extrude_yz_poly("bronze", sill_profile, -1.160, 1.160, bevel=0.0022, segments=1)
    for ry in (-0.092, -0.048, 0.000, 0.048, 0.092):
        mb.box("brass", -0.940, 0.940, ry - 0.007, ry + 0.007, 0.0225, 0.0272, bevel=0.0016, segments=1)
    for sx in (-0.82, -0.42, 0.0, 0.42, 0.82):
        mb.cylinder("brass", (sx, -0.112, 0.0242), 0.0045, 0.0042, 0.002, segs=6, bevel=0.0)

    # ==========================================================================
    # 2. DEEP STEPPED ARCHITECTURAL DOOR FRAME & MITERED WALNUT/BRASS ARCHITRAVE
    # ==========================================================================
    for sx in (-1, 1):
        x0, x1 = (1.008, 1.152) if sx > 0 else (-1.152, -1.008)
        mb.box("bronze", x0, x1, -0.152, 0.152, 0.000, 0.268, bevel=0.0045, segments=1)
        mb.box("brass", x0 - 0.004, x1 + 0.004, -0.156, 0.156, 0.266, 0.286, bevel=0.003, segments=1)

    # Deep Inner Oil-Rubbed Bronze Rabbet Frame (0.248m architectural depth!)
    mb.mitered_u_frame("bronze", x_in=0.926, x_out=1.018, z_bot=0.024,
                       z_in_top=2.700, z_out_top=2.762, y0=-0.124, y1=0.124, bevel=0.0035, segments=1)
    # Stepped interior door-stop rabbet strip
    mb.mitered_u_frame("bronze", x_in=0.916, x_out=0.930, z_bot=0.024,
                       z_in_top=2.692, z_out_top=2.704, y0=-0.018, y1=0.018, bevel=0.002, segments=1)
    # Acoustic rubber perimeter gasket
    for sy in (-0.046, 0.046):
        mb.box("rubber", -0.927, -0.921, sy - 0.004, sy + 0.004, 0.026, 2.699, bevel=0.0, segments=1)
        mb.box("rubber", 0.921, 0.927, sy - 0.004, sy + 0.004, 0.026, 2.699, bevel=0.0, segments=1)
        mb.box("rubber", -0.927, 0.927, sy - 0.004, sy + 0.004, 2.694, 2.701, bevel=0.0, segments=1)

    # Inner Mitered Brushed Antique-Brass Reveal Bead (front & back)
    for sy_sign in (-1, 1):
        y_a, y_b = sy_sign * 0.120, sy_sign * 0.133
        mb.mitered_u_frame("brass", x_in=0.946, x_out=0.968, z_bot=0.024,
                           z_in_top=2.712, z_out_top=2.734, y0=min(y_a, y_b), y1=max(y_a, y_b), bevel=0.002, segments=1)

    # Multi-Stepped Mitered Dark-Walnut & Antique-Brass Architrave Surround (H = 2.820m!)
    mb.mitered_u_frame("walnut", x_in=1.014, x_out=1.106, z_bot=0.284,
                       z_in_top=2.742, z_out_top=2.796, y0=-0.148, y1=0.148, bevel=0.0045, segments=2)
    mb.mitered_u_frame("brass", x_in=1.102, x_out=1.116, z_bot=0.284,
                       z_in_top=2.792, z_out_top=2.806, y0=-0.143, y1=0.143, bevel=0.0022, segments=1)
    mb.mitered_u_frame("walnut", x_in=1.114, x_out=1.146, z_bot=0.284,
                       z_in_top=2.802, z_out_top=2.820, y0=-0.136, y1=0.136, bevel=0.0035, segments=1)

    # Stepped bronze Deco flutes along walnut pilasters (both faces)
    for sx in (-1, 1):
        for fx in (1.044, 1.064, 1.084):
            cx = sx * fx
            for sy_sign in (-1, 1):
                segs_z = [(0.315, 1.115), (1.385, 2.715)] if (sx > 0 and sy_sign < 0) else [(0.315, 2.715)]
                for za, zb in segs_z:
                    y_in, y_out = sy_sign * 0.144, sy_sign * 0.1515
                    mb.box("bronze", cx - 0.0042, cx + 0.0042, min(y_in, y_out), max(y_in, y_out),
                           za, zb, bevel=0.0012, segments=1)
    for fz in (2.758, 2.774):
        for sy_sign in (-1, 1):
            y_in, y_out = sy_sign * 0.144, sy_sign * 0.1515
            mb.box("bronze", -1.032, 1.032, min(y_in, y_out), max(y_in, y_out),
                   fz - 0.0038, fz + 0.0038, bevel=0.001, segments=1)

    # ==========================================================================
    # 3. HEAVY SYMMETRICAL DOUBLE-LEAF EXECUTIVE-TECHNICAL DOOR LEAVES
    # ==========================================================================
    leaf_half_t = 0.044

    for leaf_dir in (-1, 1):
        def lx(u):
            return leaf_dir * u

        def lbox(mat, u0, u1, y0, y1, z0, z1, bevel=0.003, segs=1):
            xa, xb = lx(u0), lx(u1)
            mb.box(mat, min(xa, xb), max(xa, xb), y0, y1, z0, z1, bevel=bevel, segments=segs)

        # 3a. Solid Brushed Satin Stainless Steel Perimeter Frame (ZERO hollow gaps anywhere!)
        lbox("steel", 0.004, 0.096, -leaf_half_t, leaf_half_t, 0.028, 2.694, bevel=0.0035, segs=1)  # Inner stile
        lbox("steel", 0.822, 0.922, -leaf_half_t, leaf_half_t, 0.028, 2.694, bevel=0.0035, segs=1)  # Outer hinge stile
        lbox("steel", 0.094, 0.824, -leaf_half_t, leaf_half_t, 2.556, 2.694, bevel=0.0035, segs=1)  # Top rail
        lbox("steel", 0.094, 0.824, -leaf_half_t, leaf_half_t, 0.942, 1.236, bevel=0.0035, segs=1)  # Mid lock rail
        lbox("steel", 0.094, 0.824, -leaf_half_t, leaf_half_t, 0.028, 0.326, bevel=0.0035, segs=1)  # Bottom kick rail
        lbox("steel", 0.328, 0.388, -leaf_half_t, leaf_half_t, 1.234, 2.558, bevel=0.003, segs=1)   # Center mullion
        # Solid steel glazing surround infill rails (SEALS top/bottom/sides of vision-glass cutout 100%!)
        lbox("steel", 0.094, 0.330, -leaf_half_t, leaf_half_t, 1.234, 1.290, bevel=0.002, segs=1)   # Below vision lite
        lbox("steel", 0.094, 0.330, -leaf_half_t, leaf_half_t, 2.502, 2.558, bevel=0.002, segs=1)   # Above vision lite
        lbox("steel", 0.094, 0.116, -leaf_half_t, leaf_half_t, 1.288, 2.504, bevel=0.002, segs=1)   # Inner glazing cheek
        lbox("steel", 0.308, 0.330, -leaf_half_t, leaf_half_t, 1.288, 2.504, bevel=0.002, segs=1)   # Outer glazing cheek

        # Crisp precision-terminated horizontal brushed-brass pinstripes on Mid Lock Rail (between stiles!)
        for sy_sign in (-1, 1):
            ya = sy_sign * (leaf_half_t - 0.002)
            yb = sy_sign * (leaf_half_t + 0.0045)
            for iz in (0.964, 1.214):
                lbox("brass", 0.102, 0.816, min(ya, yb), max(ya, yb), iz - 0.0055, iz + 0.0055, bevel=0.0014, segs=1)
                # Tiny Art-Deco square brass end-cap blocks at each rail corner
                for eu in (0.106, 0.812):
                    lbox("brass", eu - 0.009, eu + 0.009, min(ya, sy_sign * (leaf_half_t + 0.0062)),
                         max(ya, sy_sign * (leaf_half_t + 0.0062)), iz - 0.009, iz + 0.009, bevel=0.0014, segs=1)

        # 3b. Upper Outer Recessed Dark-Walnut Panel with Sculpted Vertical Art-Deco Fluting
        lbox("walnut", 0.386, 0.824, -0.029, 0.029, 1.236, 2.556, bevel=0.002, segs=1)
        for sy_sign in (-1, 1):
            y_m0, y_m1 = sy_sign * 0.028, sy_sign * 0.043
            xa0, xa1 = min(lx(0.402), lx(0.808)), max(lx(0.402), lx(0.808))
            mb.mitered_rect_frame("brass", xa0, xa1, 1.254, 2.538, border=0.013,
                                  y0=min(y_m0, y_m1), y1=max(y_m0, y_m1), bevel=0.002, segments=1)
            if sy_sign < 0:
                n_flutes = 6
                u_start, u_end = 0.434, 0.776
                u_step = (u_end - u_start) / (n_flutes - 1)
                for fi in range(n_flutes):
                    uf = u_start + fi * u_step
                    step_inset = abs(fi - 2.5) * 0.018
                    y_f0, y_f1 = sy_sign * 0.027, sy_sign * 0.0415
                    lbox("walnut", uf - 0.017, uf + 0.017, min(y_f0, y_f1), max(y_f0, y_f1),
                         1.298 + step_inset, 2.494 - step_inset, bevel=0.0045, segs=1)
                    lbox("brass", uf - 0.011, uf + 0.011, min(y_f0, sy_sign * 0.0432), max(y_f0, sy_sign * 0.0432),
                         2.494 - step_inset, 2.512 - step_inset, bevel=0.0012, segs=1)
                    lbox("brass", uf - 0.011, uf + 0.011, min(y_f0, sy_sign * 0.0432), max(y_f0, sy_sign * 0.0432),
                         1.280 + step_inset, 1.298 + step_inset, bevel=0.0012, segs=1)
            else:
                # Clean recessed coffered walnut panel on rear corridor side (keeps tri budget strictly inside 12K-25K)
                lbox("walnut", 0.436, 0.774, 0.028, 0.040, 1.292, 2.500, bevel=0.005, segs=1)

        # 3c. Lower Coffered Dark-Walnut Panel
        lbox("walnut", 0.094, 0.824, -0.029, 0.029, 0.326, 0.942, bevel=0.002, segs=1)
        for sy_sign in (-1, 1):
            y_m0, y_m1 = sy_sign * 0.028, sy_sign * 0.043
            xa0, xa1 = min(lx(0.114), lx(0.804)), max(lx(0.114), lx(0.804))
            mb.mitered_rect_frame("brass", xa0, xa1, 0.346, 0.922, border=0.013,
                                  y0=min(y_m0, y_m1), y1=max(y_m0, y_m1), bevel=0.002, segments=1)
            lbox("walnut", 0.158, 0.760, min(sy_sign * 0.028, sy_sign * 0.041), max(sy_sign * 0.028, sy_sign * 0.041),
                 0.388, 0.880, bevel=0.0065, segs=1)
            xb0, xb1 = min(lx(0.188), lx(0.730)), max(lx(0.188), lx(0.730))
            mb.mitered_rect_frame("bronze", xb0, xb1, 0.418, 0.850, border=0.007,
                                  y0=min(sy_sign * 0.040, sy_sign * 0.0445), y1=max(sy_sign * 0.040, sy_sign * 0.0445),
                                  bevel=0.0012, segments=1)

        # 3d. Tall Narrow Frosted / Wired Safety Vision-Glass Lite (sealed cleanly in steel & stepped brass bead!)
        vg_x0, vg_x1 = min(lx(0.114), lx(0.310)), max(lx(0.114), lx(0.310))
        vg_z0, vg_z1 = 1.288, 2.504
        mb.box("wired_glass", vg_x0 - 0.005, vg_x1 + 0.005, -0.012, 0.012, vg_z0 - 0.005, vg_z1 + 0.005,
               bevel=0.0, segments=1)
        for sy_sign in (-1, 1):
            mb.mitered_rect_frame("brass", vg_x0 + 0.004, vg_x1 - 0.004, vg_z0 + 0.004, vg_z1 - 0.004,
                                  border=0.023, y0=min(sy_sign * 0.036, sy_sign * 0.052),
                                  y1=max(sy_sign * 0.036, sy_sign * 0.052), bevel=0.003, segments=1)
            mb.mitered_rect_frame("bronze", vg_x0 + 0.012, vg_x1 - 0.012, vg_z0 + 0.012, vg_z1 - 0.012,
                                  border=0.010, y0=min(sy_sign * 0.011, sy_sign * 0.038),
                                  y1=max(sy_sign * 0.011, sy_sign * 0.038), bevel=0.0015, segments=1)
            mb.mitered_rect_frame("rubber", vg_x0 + 0.015, vg_x1 - 0.015, vg_z0 + 0.015, vg_z1 - 0.015,
                                  border=0.0045, y0=min(sy_sign * 0.010, sy_sign * 0.019),
                                  y1=max(sy_sign * 0.010, sy_sign * 0.019), bevel=0.0, segments=1)

        # 3e. Heavy Brushed Stainless Kickplates (bottom 0.28m) on BOTH sides + real screws on hero front
        for sy_sign in (-1, 1):
            ya = sy_sign * (leaf_half_t - 0.001)
            yb = sy_sign * (leaf_half_t + 0.0055)
            lbox("kickplate", 0.032, 0.896, min(ya, yb), max(ya, yb), 0.036, 0.316, bevel=0.0018, segs=1)
            if sy_sign < 0:
                for su in (0.058, 0.262, 0.464, 0.666, 0.870):
                    for sz in (0.054, 0.298):
                        mb.cylinder("bronze", (lx(su), yb - 0.001, sz), 0.0036, 0.0032, 0.0024,
                                    segs=6, rot_euler=(math.pi * 0.5, 0, 0), bevel=0.0)

        # 3f. Sculpted Brushed-Brass Lever Handles & Stepped Escutcheons (Front Hero + Rear)
        x_handle = lx(0.064)
        build_escutcheon_and_lock(mb, x_handle, -leaf_half_t, side_dir=-1, leaf_dir=leaf_dir,
                                  is_active_front=(leaf_dir > 0), is_hero=True)
        build_escutcheon_and_lock(mb, x_handle, +leaf_half_t, side_dir=+1, leaf_dir=leaf_dir,
                                  is_active_front=False, is_hero=False)

        # 3g. 3 Sculpted 5-Knuckle Brass Barrel Hinges per side
        for z_h in (0.365, 1.365, 2.365):
            build_barrel_hinge(mb, lx(0.922), -leaf_half_t - 0.008, z_h, side_x=leaf_dir)

    # ==========================================================================
    # 4. CENTRAL STEPPED BRUSHED-BRASS T-ASTRAGAL MEETING STRIP
    # ==========================================================================
    mb.box("rubber", -0.005, 0.005, -0.042, 0.042, 0.028, 2.694, bevel=0.0, segments=1)
    for sy_sign in (-1, 1):
        ya, yb = sy_sign * 0.043, sy_sign * 0.0545
        mb.box("brass", -0.021, 0.021, min(ya, yb), max(ya, yb), 0.028, 2.694, bevel=0.0028, segments=1)
        yc = sy_sign * 0.059
        mb.box("bronze", -0.0065, 0.0065, min(yb, yc), max(yb, yc), 0.036, 2.686, bevel=0.0018, segments=1)

    # ==========================================================================
    # 5. OVERHEAD HYDRAULIC DOOR CLOSER ARM (Hero Front -Y Face, Right Leaf)
    # ==========================================================================
    build_hydraulic_door_closer(mb)

    # ==========================================================================
    # 6. 1998 MOSCOW-CITY FRAME-MOUNTED SECURITY KEYCARD READER (Hero Front -Y)
    # ==========================================================================
    reader_face_obj = build_security_keycard_reader(mb, mats)

    col, created = mb.finalize_to_collection("Door_AAA", custom_objs=[reader_face_obj])
    return col, created


def export_door_glb(col_name="Door_AAA", filename="tech_door_aaa.glb"):
    out_path = os.path.join(WORK_DIR, filename)
    bpy.ops.object.select_all(action="DESELECT")
    col = bpy.data.collections[col_name]
    for obj in col.objects:
        obj.select_set(True)

    bpy.ops.export_scene.gltf(
        filepath=out_path,
        export_format="GLB",
        use_selection=True,
        export_yup=True,
        export_apply=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=True,
        export_materials="EXPORT",
        export_image_format="AUTO",
    )

    with open(out_path, "rb") as f:
        f.read(12)
        jlen, _ = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(jlen).decode("utf-8"))
        blen, _ = struct.unpack("<II", f.read(8))
        blob = f.read(blen)

    xs, ys, zs = [], [], []
    tris = 0
    for m in gltf.get("meshes", []):
        for p in m.get("primitives", []):
            acc = gltf["accessors"][p["attributes"]["POSITION"]]
            bv = gltf["bufferViews"][acc["bufferView"]]
            off = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
            stride = bv.get("byteStride", 12)
            for i in range(acc["count"]):
                px, py, pz = struct.unpack_from("<fff", blob, off + i * stride)
                xs.append(px)
                ys.append(py)
                zs.append(pz)
            if "indices" in p:
                tris += gltf["accessors"][p["indices"]]["count"] // 3

    mb_size = os.path.getsize(out_path) / (1024 * 1024)
    meta = {
        "asset": filename,
        "style": "1998 Moscow-City Art-Deco Executive / Technical Double-Door Assembly (Prey Talos I / BioShock / Control)",
        "triangles": tris,
        "meshes": len(gltf.get("meshes", [])),
        "materials": len(gltf.get("materials", [])),
        "embedded_images": len(gltf.get("images", [])),
        "file_size_mb": round(mb_size, 2),
        "origin": [0.0, 0.0, 0.0],
        "origin_description": "Bottom-center on floor at threshold center",
        "forward_axis_gltf": "+Z",
        "up_axis_gltf": "+Y",
        "clear_opening_m": {"width": 1.85, "height": 2.70},
        "bounds_gltf_m": {
            "x_min": round(min(xs), 4),
            "x_max": round(max(xs), 4),
            "width": round(max(xs) - min(xs), 4),
            "y_min": round(min(ys), 4),
            "y_max": round(max(ys), 4),
            "height": round(max(ys) - min(ys), 4),
            "z_min": round(min(zs), 4),
            "z_max": round(max(zs), 4),
            "depth": round(max(zs) - min(zs), 4),
        },
        "unity_drop_in_notes": (
            "Drop-in replacement for TechDoor_i + TechDoorFrame* + TechDoorHandle + DoorWalnutJamb in Floor1SceneBuilder.cs. "
            "Height 2.820m clears BuildSign bottom at Y=2.825m (DoorWalnutFrieze + DoorSteppedCap + BuildSign remain cleanly above). "
            "Both front (+Z) and back (-Z) faces are fully finished with walnut fluting, wired vision lites, kickplates & sculpted brass levers; "
            "hero front (+Z in glTF) includes overhead hydraulic closer arm & frame-mounted 1998 Security Keycard Reader with green/amber LEDs. "
            "Orient so hero front faces room corridor matching rd.exitSignZ."
        ),
    }

    meta_path = os.path.join(WORK_DIR, "door_aaa_meta.json")
    with open(meta_path, "w", encoding="utf-8") as mf:
        json.dump(meta, mf, indent=2, ensure_ascii=False)

    print(
        f"EXPORTED {filename}: {mb_size:.2f} MB | {tris} tris | {meta['materials']} mats | "
        f"{meta['embedded_images']} embedded imgs | "
        f"W={meta['bounds_gltf_m']['width']}m H={meta['bounds_gltf_m']['height']}m D={meta['bounds_gltf_m']['depth']}m"
    )
    return out_path, meta


def render_qc_panels(mats):
    print("Rendering dramatic Prey Talos I Cycles OptiX QC shots...")
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.refresh_devices()
    has_gpu = False
    for d in prefs.devices:
        if d.type == "OPTIX":
            d.use = True
            has_gpu = True
        else:
            d.use = False
    scene.cycles.device = "GPU" if has_gpu else "CPU"
    scene.cycles.samples = 96
    scene.cycles.use_denoising = True
    scene.cycles.denoiser = "OPTIX" if has_gpu else "OPENIMAGEDENOISE"
    scene.cycles.max_bounces = 6
    scene.cycles.diffuse_bounces = 3
    scene.cycles.glossy_bounces = 3
    scene.view_settings.view_transform = "AgX"
    try:
        scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    scene.view_settings.exposure = -0.20

    stage_col = bpy.data.collections.new("RenderStage")
    scene.collection.children.link(stage_col)

    # Rich dark 1998 Moscow-City charcoal-slate architectural wall & polished obsidian lobby floor!
    wall_mat = make_pbr_mat("Stage_WallSlate", base_color=(0.032, 0.036, 0.044, 1.0), metallic_val=0.0, roughness_val=0.60)
    floor_mat = make_pbr_mat("Stage_ObsidianFloor", base_color=(0.018, 0.020, 0.024, 1.0), metallic_val=0.02, roughness_val=0.13)
    corridor_mat = make_pbr_mat("Stage_BackCorridor", base_color=(0.12, 0.08, 0.04, 1.0), metallic_val=0.0, roughness_val=0.7)

    def add_box(name, loc, scale, mat):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
        o = bpy.context.active_object
        o.name = name
        o.scale = scale
        o.data.materials.append(mat)
        for c in list(o.users_collection):
            c.objects.unlink(o)
        stage_col.objects.link(o)
        return o

    add_box("Stage_Floor", (0.0, -2.5, -0.05), (12.0, 9.0, 0.10), floor_mat)
    add_box("Stage_WallLeft", (-3.14, 0.0, 2.2), (4.0, 0.24, 4.4), wall_mat)
    add_box("Stage_WallRight", (3.14, 0.0, 2.2), (4.0, 0.24, 4.4), wall_mat)
    add_box("Stage_WallTop", (0.0, 0.0, 3.60), (2.30, 0.24, 1.60), wall_mat)
    add_box("Stage_CorridorBack", (0.0, 1.4, 2.0), (5.0, 0.2, 4.4), corridor_mat)

    world = bpy.data.worlds.new("TalosDoorStudio")
    scene.world = world
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.028, 0.042, 0.072, 1.0)
        bg.inputs["Strength"].default_value = 0.55

    def add_area(name, loc, target, energy, color, sx, sy):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.color = color
        ld.shape = "RECTANGLE"
        ld.size = sx
        ld.size_y = sy
        lo = bpy.data.objects.new(name, ld)
        lo.location = Vector(loc)
        lo.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        stage_col.objects.link(lo)

    # Warm-vs-Cool dramatic Talos I raking studio light (reveals brushed steel, dark walnut grain & brass bevels!)
    add_area("Key_WarmDecoLeft", (-2.6, -3.1, 2.65), (0.1, -0.05, 1.35), 290, (1.00, 0.80, 0.54), 1.5, 2.2)
    add_area("Rim_CoolTwilightRight", (2.8, -2.1, 2.35), (-0.1, -0.05, 1.40), 260, (0.58, 0.78, 1.00), 1.3, 2.4)
    add_area("Top_SoffitWash", (0.0, -1.65, 3.55), (0.0, -0.05, 1.45), 175, (1.00, 0.88, 0.68), 2.3, 0.7)
    add_area("Low_BounceKickplate", (0.0, -2.35, 0.45), (0.0, -0.05, 0.50), 65, (0.92, 0.78, 0.60), 2.2, 0.5)
    add_area("Catch_Hardware", (0.55, -1.35, 1.55), (0.45, -0.10, 1.15), 42, (1.00, 0.90, 0.72), 0.7, 0.7)

    cam_data = bpy.data.cameras.new("QC_Cam")
    cam_obj = bpy.data.objects.new("QC_Cam", cam_data)
    stage_col.objects.link(cam_obj)
    scene.camera = cam_obj

    def aim_cam(loc, target, lens=35.0):
        cam_obj.location = Vector(loc)
        cam_data.lens = lens
        cam_obj.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()

    scene.render.image_settings.file_format = "PNG"

    shots = [
        # 1. Full Front Hero View
        ("panel1_front_hero.png", (0.0, -3.72, 1.42), (0.0, -0.04, 1.41), 36.0, 1024, 1280),
        # 2. 3/4 Oblique View (showing deep stepped architrave, hinges, bevels, closer arm, kickplate & vision glass)
        ("panel2_oblique.png", (2.15, -2.72, 1.50), (-0.05, -0.04, 1.38), 32.0, 1024, 1280),
        # 3a. Macro Close-Up TOP: Sculpted twin brass lever handles, stepped Art-Deco escutcheons, Euro lock cylinder & brushed steel
        ("panel3a_lever_macro.png", (-0.24, -0.78, 1.15), (0.06, -0.05, 1.07), 46.0, 1024, 632),
        # 3b. Macro Close-Up BOTTOM: 1998 Security Keycard Reader (СКУД-98 СИТИ), glowing green/amber LEDs, swipe slot & keypad + walnut architrave
        ("panel3b_reader_macro.png", (0.82, -0.68, 1.29), (1.05, -0.16, 1.23), 50.0, 1024, 632),
    ]
    out_files = []
    for fn, loc, tgt, lens, rx, ry in shots:
        scene.render.resolution_x = rx
        scene.render.resolution_y = ry
        aim_cam(loc, tgt, lens)
        fp = os.path.join(RENDER_DIR, fn)
        scene.render.filepath = fp
        print(f"Rendering {fn} ({rx}x{ry})...")
        bpy.ops.render.render(write_still=True)
        out_files.append(fp)

    return out_files


def main():
    clear_scene()
    mats = build_materials()
    build_tech_door_assembly(mats)
    export_door_glb("Door_AAA", "tech_door_aaa.glb")
    render_qc_panels(mats)
    print("DOOR AAA BUILD + GLB EXPORT + 4 CYCLES RENDERS COMPLETE!")


if __name__ == "__main__":
    main()
