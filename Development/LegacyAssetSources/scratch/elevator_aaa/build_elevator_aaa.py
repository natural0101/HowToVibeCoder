import os
import sys
import math
import json
import struct
import shutil
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

BASE_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\elevator_aaa"
TEX_DIR = os.path.join(BASE_DIR, "textures")
RENDER_DIR = os.path.join(BASE_DIR, "renders")
BRAIN_QC = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\elevator_aaa_qc.png"
os.makedirs(RENDER_DIR, exist_ok=True)


# ==============================================================================
# SCENE / MATERIAL HELPERS (Blender 5.1 + glTF 2.0 URP PBR)
# ==============================================================================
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
    metallic=0.0,
    roughness_file=None,
    roughness_val=0.35,
    normal_file=None,
    normal_strength=0.65,
    emissive_file=None,
    emissive_color=None,
    emissive_strength=0.0,
):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()

    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (500, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (180, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness_val

    if albedo_file:
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = load_image(albedo_file, "sRGB")
        tex.location = (-260, 260)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = base_color

    if roughness_file:
        rtex = nt.nodes.new("ShaderNodeTexImage")
        rtex.image = load_image(roughness_file, "Non-Color")
        rtex.location = (-260, 0)
        nt.links.new(rtex.outputs["Color"], bsdf.inputs["Roughness"])

    if normal_file:
        ntex = nt.nodes.new("ShaderNodeTexImage")
        ntex.image = load_image(normal_file, "Non-Color")
        ntex.location = (-440, -260)
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = normal_strength
        nmap.location = (-120, -260)
        nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    if emissive_file and emissive_strength > 0.0:
        etex = nt.nodes.new("ShaderNodeTexImage")
        etex.image = load_image(emissive_file, "sRGB")
        etex.location = (-260, -480)
        nt.links.new(etex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emissive_strength
    elif emissive_color and emissive_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*emissive_color, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emissive_strength

    return mat


def build_materials():
    mats = {}
    mats["obsidian"] = make_pbr_mat(
        "M_ObsidianMarble",
        albedo_file="obsidian_albedo.png",
        metallic=0.0,
        roughness_file="obsidian_roughness.png",
        normal_file="obsidian_normal.png",
        normal_strength=0.45,
    )
    mats["burgundy"] = make_pbr_mat(
        "M_BurgundyMarble",
        albedo_file="burgundy_albedo.png",
        metallic=0.0,
        roughness_file="burgundy_roughness.png",
        normal_file="burgundy_normal.png",
        normal_strength=0.40,
    )
    mats["travertine"] = make_pbr_mat(
        "M_TravertineStone",
        albedo_file="travertine_albedo.png",
        metallic=0.0,
        roughness_file="travertine_roughness.png",
        normal_file="travertine_normal.png",
        normal_strength=0.35,
    )
    mats["brass"] = make_pbr_mat(
        "M_BrushedAntiqueBrass",
        albedo_file="brass_albedo.png",
        metallic=0.92,
        roughness_file="brass_roughness.png",
        normal_file="brass_normal.png",
        normal_strength=0.32,
    )
    mats["bronze"] = make_pbr_mat(
        "M_BrushedAntiqueBronze",
        albedo_file="bronze_albedo.png",
        metallic=0.88,
        roughness_file="bronze_roughness.png",
        normal_file="bronze_normal.png",
        normal_strength=0.38,
    )
    mats["bronze_dk"] = make_pbr_mat(
        "M_OilRubbedBronze",
        albedo_file="bronze_dk_albedo.png",
        metallic=0.86,
        roughness_file="bronze_dk_roughness.png",
        normal_file="bronze_dk_normal.png",
        normal_strength=0.42,
    )
    mats["gunmetal"] = make_pbr_mat(
        "M_GunmetalSteel",
        albedo_file="gunmetal_albedo.png",
        metallic=0.85,
        roughness_file="gunmetal_roughness.png",
        normal_file="gunmetal_normal.png",
        normal_strength=0.35,
    )
    mats["walnut"] = make_pbr_mat(
        "M_LacqueredWalnut",
        albedo_file="walnut_albedo.png",
        metallic=0.0,
        roughness_file="walnut_roughness.png",
        normal_file="walnut_normal.png",
        normal_strength=0.50,
    )
    mats["rubber"] = make_pbr_mat(
        "M_SafetyBumperRubber",
        base_color=(0.045, 0.046, 0.050, 1.0),
        metallic=0.0,
        roughness_val=0.72,
    )
    mats["amber_glass"] = make_pbr_mat(
        "M_FlutedAmberGlass",
        albedo_file="amber_glass_albedo.png",
        metallic=0.0,
        roughness_file="amber_glass_roughness.png",
        normal_file="amber_glass_normal.png",
        normal_strength=0.55,
        emissive_file="amber_glass_emissive.png",
        emissive_strength=3.6,
    )
    mats["opal_sconce"] = make_pbr_mat(
        "M_OpalSconceGlass",
        albedo_file="amber_glass_albedo.png",
        metallic=0.0,
        roughness_file="amber_glass_roughness.png",
        normal_file="amber_glass_normal.png",
        normal_strength=0.45,
        emissive_file="amber_glass_emissive.png",
        emissive_strength=4.5,
    )
    mats["warm_cove"] = make_pbr_mat(
        "M_WarmAmberCove",
        base_color=(1.0, 0.78, 0.44, 1.0),
        metallic=0.0,
        roughness_val=0.20,
        emissive_color=(1.0, 0.70, 0.30),
        emissive_strength=5.2,
    )
    mats["marquee"] = make_pbr_mat(
        "M_MarqueeTransomPlaque",
        albedo_file="marquee_albedo.png",
        metallic=0.0,
        roughness_file="marquee_roughness.png",
        emissive_file="marquee_emissive.png",
        emissive_strength=3.2,
    )
    mats["dial_face"] = make_pbr_mat(
        "M_SunburstDialFace",
        albedo_file="dial_albedo.png",
        metallic=0.0,
        roughness_file="dial_roughness.png",
        emissive_file="dial_emissive.png",
        emissive_strength=2.2,
    )
    return mats


# ==============================================================================
# BMESH SCULPTING PRIMITIVES + WORLD-SPACE BOX UV + WEIGHTED NORMALS
# ==============================================================================
class MaterialMeshBuilder:
    """Accumulates cleanly beveled architectural geometry per material bucket."""

    def __init__(self, mats, prefix):
        self.mats = mats
        self.prefix = prefix
        self.bms = {}
        self.uv_scales = {
            "obsidian": 0.45,
            "burgundy": 0.65,
            "travertine": 0.65,
            "walnut": 0.55,
            "brass": 0.90,
            "bronze": 0.85,
            "bronze_dk": 0.85,
            "gunmetal": 0.90,
            "rubber": 1.0,
            "amber_glass": 1.1,
            "opal_sconce": 1.2,
            "warm_cove": 1.0,
        }

    def bm(self, key):
        if key not in self.bms:
            self.bms[key] = bmesh.new()
        return self.bms[key]

    def _add_geo_bevel(self, bm, verts, bevel=0.0, segments=2):
        if bevel <= 0.0:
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

    def box(self, mat_key, x0, x1, y0, y1, z0, z1, bevel=0.008, segments=2):
        bm = self.bm(mat_key)
        cx, cy, cz = 0.5 * (x0 + x1), 0.5 * (y0 + y1), 0.5 * (z0 + z1)
        sx, sy, sz = abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)
        if sx < 1e-5 or sy < 1e-5 or sz < 1e-5:
            return
        m = Matrix.Translation((cx, cy, cz)) @ Matrix.Diagonal((sx, sy, sz, 1.0))
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        b_clamped = min(bevel, sx * 0.24, sy * 0.24, sz * 0.24)
        if b_clamped > 0.0005:
            self._add_geo_bevel(bm, res["verts"], b_clamped, segments)

    def rot_box(self, mat_key, center, size, rot_euler=(0, 0, 0), bevel=0.006, segments=2):
        bm = self.bm(mat_key)
        sx, sy, sz = size
        m = (
            Matrix.Translation(center)
            @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
            @ Matrix.Diagonal((sx, sy, sz, 1.0))
        )
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        b_clamped = min(bevel, sx * 0.22, sy * 0.22, sz * 0.22)
        if b_clamped > 0.0005:
            self._add_geo_bevel(bm, res["verts"], b_clamped, segments)

    def cylinder(self, mat_key, center, radius_bot, radius_top, height, segs=24, rot_euler=(0, 0, 0), bevel=0.004):
        bm = self.bm(mat_key)
        m = Matrix.Translation(center) @ Euler(rot_euler, "XYZ").to_matrix().to_4x4()
        res = bmesh.ops.create_cone(
            bm,
            cap_ends=True,
            cap_tris=False,
            segments=segs,
            radius1=radius_bot,
            radius2=radius_top,
            depth=height,
            matrix=m,
        )
        if bevel > 0.0005:
            vset = set(res["verts"])
            # Bevel only cap-rim edges (edges adjacent to a face with >4 verts)
            cap_edges = [
                e for e in bm.edges
                if e.verts[0] in vset and e.verts[1] in vset
                and any(len(f.verts) > 4 for f in e.link_faces)
            ]
            if cap_edges:
                bmesh.ops.bevel(
                    bm,
                    geom=cap_edges,
                    offset=min(bevel, min(radius_bot, radius_top) * 0.25, height * 0.25),
                    offset_type="OFFSET",
                    segments=2,
                    profile=0.5,
                    affect="EDGES",
                    clamp_overlap=True,
                )

    def prism_extrude_y(self, mat_key, pts_xz, y0, y1, bevel=0.006, segments=2):
        """Extrude a 2D polygon in (X, Z) along Y from y0 to y1."""
        bm = self.bm(mat_key)
        # Ensure CCW facing -Y (front)
        v_front = [bm.verts.new((x, y0, z)) for (x, z) in pts_xz]
        v_back = [bm.verts.new((x, y1, z)) for (x, z) in pts_xz]
        n = len(pts_xz)
        try:
            bm.faces.new(v_front)
            bm.faces.new(list(reversed(v_back)))
            for i in range(n):
                j = (i + 1) % n
                bm.faces.new([v_front[j], v_front[i], v_back[i], v_back[j]])
        except ValueError:
            pass
        all_v = v_front + v_back
        bmesh.ops.recalc_face_normals(bm, faces=list({f for v in all_v for f in v.link_faces}))
        if bevel > 0.0005:
            self._add_geo_bevel(bm, all_v, bevel, segments)

    def ring_disc_z(self, mat_key, r_in, r_out, z0, z1, segs=64, bevel_top=0.002):
        """Horizontal annular ring in XY plane (for floor medallion) with optional top chamfer."""
        bm = self.bm(mat_key)
        if r_in <= 1e-5:
            # Solid disc
            m = Matrix.Translation((0, 0, 0.5 * (z0 + z1)))
            res = bmesh.ops.create_cone(
                bm, cap_ends=True, cap_tris=False, segments=segs,
                radius1=r_out, radius2=r_out - bevel_top, depth=(z1 - z0), matrix=m
            )
            return
        # Build beveled ring profile: 4 loops (bot_in, bot_out, top_out_chamfer, top_in_chamfer)
        bt = min(bevel_top, (r_out - r_in) * 0.25, (z1 - z0) * 0.45)
        rings = [
            (r_in, z0),
            (r_out, z0),
            (r_out, z1 - bt),
            (r_out - bt, z1),
            (r_in + bt, z1),
            (r_in, z1 - bt),
        ]
        loops = []
        for rad, zz in rings:
            loop = []
            for i in range(segs):
                a = (2.0 * math.pi * i) / segs
                loop.append(bm.verts.new((rad * math.cos(a), rad * math.sin(a), zz)))
            loops.append(loop)
        nr = len(loops)
        faces = []
        for r_i in range(nr):
            r_j = (r_i + 1) % nr
            for i in range(segs):
                j = (i + 1) % segs
                faces.append(bm.faces.new([loops[r_i][i], loops[r_i][j], loops[r_j][j], loops[r_j][i]]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def pipe_elbow(self, mat_key, center, r_major, r_minor, a0, a1, axis="Y", segs_major=14, segs_minor=12):
        """Swept 3D elbow pipe in XZ plane (axis='Y') or XY plane (axis='Z')."""
        bm = self.bm(mat_key)
        rings = []
        for i in range(segs_major + 1):
            t = a0 + (a1 - a0) * (i / segs_major)
            ca, sa = math.cos(t), math.sin(t)
            ring = []
            for j in range(segs_minor):
                b = 2.0 * math.pi * j / segs_minor
                cb, sb = math.cos(b), math.sin(b)
                rr = r_major + r_minor * cb
                if axis == "Y":
                    px = center[0] + rr * ca
                    py = center[1] + r_minor * sb
                    pz = center[2] + rr * sa
                else:
                    px = center[0] + rr * ca
                    py = center[1] + rr * sa
                    pz = center[2] + r_minor * sb
                ring.append(bm.verts.new((px, py, pz)))
            rings.append(ring)
        faces = []
        for i in range(segs_major):
            for j in range(segs_minor):
                jn = (j + 1) % segs_minor
                faces.append(bm.faces.new([rings[i][j], rings[i][jn], rings[i + 1][jn], rings[i + 1][j]]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def finalize_to_collection(self, col_name, custom_uv_objs=None):
        col = bpy.data.collections.new(col_name)
        bpy.context.scene.collection.children.link(col)
        created = []

        for key, bm in self.bms.items():
            if len(bm.verts) == 0:
                bm.free()
                continue
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            # Apply clean world-space triplanar box UVs
            uv_layer = bm.loops.layers.uv.verify()
            sc = self.uv_scales.get(key, 0.75)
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
            # Smooth polygons + Weighted Normal + Triangulate for crisp URP speculars
            if len(mesh.polygons) > 0:
                mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))

            obj = bpy.data.objects.new(f"{self.prefix}_{key}", mesh)
            col.objects.link(obj)
            bpy.context.view_layer.objects.active = obj

            # Apply Weighted Normals + Triangulation cleanly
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

        if custom_uv_objs:
            for obj in custom_uv_objs:
                col.objects.link(obj)
                bpy.context.view_layer.objects.active = obj
                tri = obj.modifiers.new("Triangulate", "TRIANGULATE")
                tri.keep_custom_normals = True
                bpy.ops.object.modifier_apply(modifier=tri.name)
                created.append(obj)

        return col, created


# ==============================================================================
# ASSET 1: ELEVATOR LOBBY FACADE AAA (Prey Talos I / Tower 2000 Art-Deco Noir)
# Blender coords: X=width [-4.57..4.57], Y=-Z_gltf (front=-0.96, back=+0.14), Z=height [0..7.15]
# Doorway clear: |X| < 1.185, Z in [0.022..2.505]
# Sliding pocket clear: |X| < 2.82, Z < 2.56, Y in [-0.21..+0.02]
# Call panel niche: X in [-2.12..-1.66], Z in [0.78..1.52], Y >= -0.358
# Floor medallion clear: |X| < 1.32, Z < 0.12, Y >= -0.60
# ==============================================================================
def build_elevator_facade(mats):
    print("Sculpting elevator_lobby_facade_aaa...")
    B = MaterialMeshBuilder(mats, "elevator_lobby_facade_aaa")

    # ------------------------------------------------------------------
    # 1. BACKDROP MONUMENTAL OBSIDIAN WALL + FLUTED WALNUT ARCHITECTURAL BAYS
    # ------------------------------------------------------------------
    # Left & Right lower wall flanks (behind doorway pocket: Y=-0.35..-0.22 for |X|<2.82, full depth -0.35..+0.06 outside |X|>=2.82)
    for sx in (-1, 1):
        # Inner bay backdrop (|X| = 1.24 .. 2.82, Z = 0.00 .. 2.60) strictly front of pocket (Y <= -0.22)
        x_a, x_b = (1.24 * sx, 2.82 * sx)
        x0, x1 = min(x_a, x_b), max(x_a, x_b)
        B.box("obsidian", x0, x1, -0.355, -0.225, 0.00, 2.60, bevel=0.006, segments=1)
        # Outer flank full-depth backing wall (|X| = 2.82 .. 4.55, Z = 0.00 .. 7.12, Y = -0.355 .. +0.04)
        x_a, x_b = (2.82 * sx, 4.55 * sx)
        x0, x1 = min(x_a, x_b), max(x_a, x_b)
        B.box("obsidian", x0, x1, -0.355, 0.04, 0.00, 7.12, bevel=0.008, segments=1)

    # Upper monolithic obsidian wall above doorway (|X| <= 2.82, Z = 2.55 .. 7.12, Y = -0.36 .. +0.04)
    B.box("obsidian", -2.84, 2.84, -0.36, 0.04, 2.55, 7.12, bevel=0.008, segments=1)

    # Recessed coffered dark-walnut vertical reed bays (between inner & outer pilasters AND outer wing bays!)
    for sx in (-1, 1):
        # Inner bay: |X| in [1.72, 2.48]
        # Lower bay (Z=0.52..1.58): keep clean flush bronze call-panel mounting plate on recessed obsidian (Z_front = -0.356!)
        x0, x1 = sorted((1.72 * sx, 2.48 * sx))
        # Base wainscot plinth in bay (Z=0.00..0.52)
        B.box("obsidian", x0, x1, -0.44, -0.34, 0.00, 0.48, bevel=0.008)
        B.box("brass", x0, x1, -0.46, -0.34, 0.48, 0.52, bevel=0.006)
        # Call panel armored bronze flush mounting backing plate at X=±1.82 (Y_front = -0.358, ZERO clipping!)
        px0, px1 = sorted((1.68 * sx, 2.02 * sx))
        B.box("bronze_dk", px0, px1, -0.358, -0.345, 0.72, 1.54, bevel=0.004, segments=1)
        # Subtle brass perimeter trim framing the call panel zone (outside panel footprint |X| != 1.82±0.10)
        B.box("brass", x0 + 0.02, x1 - 0.02, -0.385, -0.34, 1.58, 1.63, bevel=0.005)
        B.box("bronze", x0 + 0.02, x1 - 0.02, -0.405, -0.34, 1.63, 1.71, bevel=0.006)
        # Upper inner bay fluted walnut slats (Z = 1.72 .. 6.26) — 9 real 3D vertical walnut ribs!
        B.box("walnut", x0 + 0.02, x1 - 0.02, -0.385, -0.34, 1.71, 6.28, bevel=0.005)
        n_ribs = 9
        for i in range(n_ribs):
            rx = x0 + 0.06 + (x1 - x0 - 0.12) * (i / (n_ribs - 1))
            B.box("walnut", rx - 0.022, rx + 0.022, -0.415, -0.375, 1.76, 6.22, bevel=0.006, segments=1)
        # Fine brass Art-Deco vertical inlay & geometric stepped transom bar in upper inner bay
        B.box("brass", x0 + 0.02, x1 - 0.02, -0.43, -0.36, 3.82, 3.87, bevel=0.005)
        B.box("brass", x0 + 0.02, x1 - 0.02, -0.43, -0.36, 5.74, 5.79, bevel=0.005)
        # Art-Deco diamond lattice ornament in upper panel (Z = 4.25 .. 5.35)
        bx_mid = 0.5 * (x0 + x1)
        for dz in (4.55, 5.10):
            B.rot_box("brass", (bx_mid, -0.425, dz), (0.28, 0.032, 0.28), rot_euler=(0, math.radians(45), 0), bevel=0.005)
            B.rot_box("obsidian", (bx_mid, -0.432, dz), (0.18, 0.036, 0.18), rot_euler=(0, math.radians(45), 0), bevel=0.004)
            B.rot_box("brass", (bx_mid, -0.440, dz), (0.07, 0.038, 0.07), rot_euler=(0, math.radians(45), 0), bevel=0.003)

        # Outer architectural bay: |X| in [3.14, 3.96]
        ox0, ox1 = sorted((3.14 * sx, 3.96 * sx))
        B.box("obsidian", ox0, ox1, -0.46, -0.34, 0.00, 0.54, bevel=0.008)
        B.box("brass", ox0, ox1, -0.48, -0.34, 0.54, 0.59, bevel=0.006)
        B.box("bronze", ox0, ox1, -0.43, -0.34, 1.60, 1.69, bevel=0.006)
        B.box("brass", ox0, ox1, -0.45, -0.34, 1.56, 1.60, bevel=0.005)
        # Fluted walnut vertical reed wall in outer bay (Z = 0.60 .. 6.26)
        B.box("walnut", ox0 + 0.02, ox1 - 0.02, -0.39, -0.34, 0.60, 6.26, bevel=0.005)
        for i in range(10):
            rx = ox0 + 0.06 + (ox1 - ox0 - 0.12) * (i / 9.0)
            B.box("walnut", rx - 0.022, rx + 0.022, -0.425, -0.38, 0.64, 6.22, bevel=0.006, segments=1)
        # Horizontal Art-Deco stepped bronze/brass bands in outer bay
        for hz in (3.00, 4.42, 5.74):
            B.box("bronze_dk", ox0 + 0.01, ox1 - 0.01, -0.44, -0.36, hz - 0.04, hz + 0.04, bevel=0.006)
            B.box("brass", ox0 + 0.02, ox1 - 0.02, -0.455, -0.39, hz - 0.016, hz + 0.016, bevel=0.004)

    # ------------------------------------------------------------------
    # 2. DEEP 3-STEP CHAMFERED OBSIDIAN & BRUSHED BRASS PORTAL SURROUND
    #    Clear doorway: X in [-1.185, +1.185], Z in [0.022, 2.505]
    # ------------------------------------------------------------------
    # Inner shaft jamb returns behind door pocket (Y = +0.02 .. +0.14) — gives true 1.10m portal depth!
    for sx in (-1, 1):
        xa, xb = sorted((1.185 * sx, 1.32 * sx))
        B.box("bronze_dk", xa, xb, 0.02, 0.14, 0.00, 2.62, bevel=0.006)
    B.box("bronze_dk", -1.32, 1.32, 0.02, 0.14, 2.505, 2.66, bevel=0.006)

    # Step 1 (Innermost front jamb & lintel reveal, Y = -0.46 .. -0.22)
    for sx in (-1, 1):
        xa, xb = sorted((1.185 * sx, 1.265 * sx))
        B.box("bronze_dk", xa, xb, -0.46, -0.22, 0.00, 2.58, bevel=0.009)
        # Crisp brushed-brass inner arris strip catching specular light
        ba, bb = sorted((1.185 * sx, 1.212 * sx))
        B.box("brass", ba, bb, -0.475, -0.42, 0.02, 2.53, bevel=0.005)
    B.box("bronze_dk", -1.265, 1.265, -0.46, -0.22, 2.508, 2.60, bevel=0.009)
    B.box("brass", -1.215, 1.215, -0.475, -0.42, 2.508, 2.536, bevel=0.005)

    # Recessed Warm Amber Lintel Cove Light Strip tucked under doorway soffit!
    B.box("warm_cove", -1.15, 1.15, -0.35, -0.24, 2.506, 2.526, bevel=0.003, segments=1)

    # Step 2 (Deep chamfered black-obsidian veined marble architrave, Y = -0.60 .. -0.32)
    for sx in (-1, 1):
        xa, xb = sorted((1.255 * sx, 1.40 * sx))
        B.box("obsidian", xa, xb, -0.60, -0.32, 0.00, 2.74, bevel=0.014)
        # Brass chamfer reveal strip along step 2 edge
        ba, bb = sorted((1.250 * sx, 1.280 * sx))
        B.box("brass", ba, bb, -0.612, -0.555, 0.02, 2.66, bevel=0.005)
    B.box("obsidian", -1.42, 1.42, -0.60, -0.32, 2.59, 2.76, bevel=0.014)
    B.box("brass", -1.29, 1.29, -0.612, -0.555, 2.59, 2.625, bevel=0.005)

    # Step 3 (Protruding brushed antique brass & dark-bronze stepped portal shoulder, Y = -0.72 .. -0.46)
    B.box("bronze", -1.52, 1.52, -0.72, -0.46, 2.71, 2.86, bevel=0.012)
    B.box("brass", -1.56, 1.56, -0.745, -0.52, 2.79, 2.85, bevel=0.008)
    # Art-Deco stepped corner keystones framing top corners of doorway
    for sx in (-1, 1):
        kx0, kx1 = sorted((1.24 * sx, 1.56 * sx))
        B.box("brass", kx0, kx1, -0.75, -0.56, 2.58, 2.72, bevel=0.008)
        kx2, kx3 = sorted((1.30 * sx, 1.48 * sx))
        B.box("bronze_dk", kx2, kx3, -0.77, -0.62, 2.61, 2.69, bevel=0.006)

    # ------------------------------------------------------------------
    # 3. 4 MONUMENTAL FLUTED PILASTERS + RECESSED BACKLIT FLUTED AMBER GLASS COLUMNS
    #    Inner pair: X = ±1.49 (W=0.44, Y_front = -0.82)
    #    Outer pair: X = ±2.82 (W=0.58, Y_front = -0.92)
    # ------------------------------------------------------------------
    pilaster_specs = [
        # (x_center, width, y_front, glass_w, n_reeds, plinth_h)
        (-1.49, 0.44, -0.82, 0.145, 5, 0.60),
        (1.49, 0.44, -0.82, 0.145, 5, 0.60),
        (-2.82, 0.58, -0.92, 0.210, 7, 0.66),
        (2.82, 0.58, -0.92, 0.210, 7, 0.66),
    ]
    for xc, pw, yf, gw, n_reeds, ph in pilaster_specs:
        hw = pw * 0.5
        hgw = gw * 0.5

        # A) Stepped Octagonal Obsidian & Bronze Plinth Base (Z = 0.00 .. ph)
        # Tier 1 wide obsidian foot (chamfered octagonal corners!)
        foot_w = hw + 0.055
        foot_y = yf - 0.04
        c = 0.055  # octagonal corner cut
        oct_pts = [
            (xc - foot_w + c, foot_y), (xc + foot_w - c, foot_y),
            (xc + foot_w, foot_y + c), (xc + foot_w, -0.34),
            (xc - foot_w, -0.34), (xc - foot_w, foot_y + c),
        ]
        # Use prism along Z (custom helper via box layers for rock-solid bevels + crisp octagonal chamfer!)
        B.box("obsidian", xc - foot_w, xc + foot_w, foot_y + 0.015, -0.32, 0.00, 0.22, bevel=0.018)
        B.box("brass", xc - foot_w - 0.012, xc + foot_w + 0.012, foot_y, -0.33, 0.21, 0.255, bevel=0.007)
        B.box("bronze_dk", xc - hw - 0.032, xc + hw + 0.032, yf - 0.02, -0.33, 0.25, ph - 0.08, bevel=0.014)
        B.box("brass", xc - hw - 0.042, xc + hw + 0.042, yf - 0.032, -0.33, ph - 0.085, ph - 0.035, bevel=0.007)
        B.box("obsidian", xc - hw - 0.02, xc + hw + 0.02, yf - 0.012, -0.33, ph - 0.04, ph + 0.02, bevel=0.008)

        # B) Recessed Floor Uplight Trough integrated directly into plinth front apron!
        t_y0 = foot_y - 0.055
        t_y1 = foot_y + 0.035
        B.box("bronze_dk", xc - hgw - 0.05, xc + hgw + 0.05, t_y0, t_y1, 0.00, 0.038, bevel=0.006)
        B.box("warm_cove", xc - hgw - 0.025, xc + hgw + 0.025, t_y0 + 0.016, t_y1 - 0.016, 0.026, 0.040, bevel=0.002, segments=1)
        # Delicate brass grate louvers over uplight lens
        for li in range(5):
            lx = (xc - hgw - 0.02) + (2 * hgw + 0.04) * (li / 4.0)
            B.box("brass", lx - 0.005, lx + 0.005, t_y0 + 0.010, t_y1 - 0.010, 0.036, 0.045, bevel=0.002, segments=1)

        # C) Fluted Dark-Bronze & Walnut Pilaster Shaft (Z = ph .. 5.88)
        z_s0, z_s1 = ph, 5.88
        # Solid structural core behind the recessed light channel
        B.box("bronze_dk", xc - hw, xc + hw, yf + 0.085, -0.34, z_s0, z_s1, bevel=0.010)
        # Left & Right protruding fluted bronze cheeks framing the central backlit glass recess!
        cheek_w = hw - hgw
        for cs in (-1, 1):
            cx0 = xc + hgw if cs > 0 else xc - hw
            cx1 = xc + hw if cs > 0 else xc - hgw
            # Main bronze cheek mass
            B.box("bronze", cx0, cx1, yf, yf + 0.11, z_s0, z_s1, bevel=0.010)
            # 2 sculpted vertical flutes carved as proud dark-bronze / brushed-brass reed ribs on each cheek
            for fi in range(2):
                fx = cx0 + cheek_w * (0.30 + fi * 0.40)
                B.box("brass" if fi == 0 else "bronze_dk", fx - 0.016, fx + 0.016, yf - 0.014, yf + 0.012, z_s0 + 0.04, z_s1 - 0.04, bevel=0.006, segments=1)
            # Walnut inlaid side return panels along the deep sides of the protruding pilaster!
            side_x = (xc + hw) if cs > 0 else (xc - hw)
            B.box("walnut", side_x - 0.008, side_x + 0.008, yf + 0.05, -0.39, z_s0 + 0.12, z_s1 - 0.12, bevel=0.004, segments=1)
            # Crisp brass bevel edge running full height along inner light-well lip
            lip_x = (xc + hgw) if cs > 0 else (xc - hgw)
            B.box("brass", lip_x - 0.014, lip_x + 0.014, yf - 0.008, yf + 0.075, z_s0 + 0.02, z_s1 - 0.02, bevel=0.004, segments=1)

        # D) RECESSED BACKLIT FLUTED AMBER-GOLD RIBBED GLASS VERTICAL LIGHT COLUMN!
        # Built from real 3D half-cylindrical vertical glass reeds inside the recessed channel!
        glass_y = yf + 0.048
        B.box("amber_glass", xc - hgw + 0.006, xc + hgw - 0.006, glass_y + 0.005, glass_y + 0.045, z_s0 + 0.08, z_s1 - 0.08, bevel=0.003, segments=1)
        reed_r = (gw - 0.016) / (2.0 * n_reeds)
        for ri in range(n_reeds):
            rx = (xc - hgw + 0.008) + reed_r * (2 * ri + 1)
            B.cylinder(
                "amber_glass",
                center=(rx, glass_y + 0.004, 0.5 * (z_s0 + 0.08 + z_s1 - 0.08)),
                radius_bot=reed_r * 0.96,
                radius_top=reed_r * 0.96,
                height=(z_s1 - z_s0 - 0.16),
                segs=12,
                bevel=0.002,
            )

        # Horizontal sculpted brushed-brass retaining collar bands across the fluted glass!
        n_bands = 7
        for bi in range(n_bands):
            bz = z_s0 + 0.18 + (z_s1 - z_s0 - 0.36) * (bi / (n_bands - 1))
            B.box("brass", xc - hw - 0.010, xc + hw + 0.010, yf - 0.022, yf + 0.08, bz - 0.022, bz + 0.022, bevel=0.006)
            # Small central Art-Deco brass diamond boss on each collar band
            B.rot_box("brass", (xc, yf - 0.024, bz), (0.048, 0.024, 0.048), rot_euler=(0, math.radians(45), 0), bevel=0.004)

        # E) Stepped Art-Deco Ziggurat Capital (Z = 5.88 .. 6.46)
        B.box("brass", xc - hw - 0.028, xc + hw + 0.028, yf - 0.026, -0.33, 5.88, 5.95, bevel=0.008)
        B.box("bronze_dk", xc - hw - 0.048, xc + hw + 0.048, yf - 0.042, -0.33, 5.95, 6.14, bevel=0.012)
        # Vertical Art-Deco capital flutes
        for fi in range(5):
            fx = (xc - hw - 0.02) + (pw + 0.04) * (fi / 4.0)
            B.box("brass", fx - 0.014, fx + 0.014, yf - 0.056, yf - 0.02, 5.96, 6.32, bevel=0.005, segments=1)
        B.box("obsidian", xc - hw - 0.072, xc + hw + 0.072, yf - 0.058, -0.33, 6.14, 6.36, bevel=0.014)
        B.box("brass", xc - hw - 0.090, xc + hw + 0.090, yf - 0.072, -0.33, 6.36, 6.46, bevel=0.009)

    # Outer Wing Buttress Piers framing the 9.14m facade flanks (X = ±4.26, Y_front = -0.82)
    for sx in (-1, 1):
        xc = 4.26 * sx
        hw = 0.28
        yf = -0.80
        B.box("obsidian", xc - hw - 0.03, xc + hw + 0.03, yf - 0.04, -0.32, 0.00, 0.62, bevel=0.014)
        B.box("brass", xc - hw - 0.04, xc + hw + 0.04, yf - 0.05, -0.33, 0.56, 0.62, bevel=0.007)
        B.box("obsidian", xc - hw, xc + hw, yf, -0.33, 0.62, 5.92, bevel=0.014)
        # Tall recessed vertical brass accent flutes on outer piers
        for fi in (-0.11, 0.0, 0.11):
            B.box("bronze", xc + fi - 0.026, xc + fi + 0.026, yf - 0.022, yf + 0.02, 0.72, 5.82, bevel=0.006)
        B.box("brass", xc - 0.012, xc + 0.012, yf - 0.032, yf, 0.78, 5.76, bevel=0.004, segments=1)
        # Capital
        B.box("bronze_dk", xc - hw - 0.03, xc + hw + 0.03, yf - 0.035, -0.33, 5.92, 6.38, bevel=0.012)
        B.box("brass", xc - hw - 0.045, xc + hw + 0.045, yf - 0.05, -0.33, 6.38, 6.46, bevel=0.008)

    # ------------------------------------------------------------------
    # 4. SCULPTED 3D ILLUMINATED MARQUEE TRANSOM PLAQUE ("01 | ЭНТРОПИК — БАШНЯ ЛОББИ")
    #    Centered at X=0, Z in [2.88 .. 3.52], Y_front = -0.78 (proud of old flat sign at -0.452!)
    # ------------------------------------------------------------------
    mz0, mz1 = 2.88, 3.52
    mw = 1.40  # half-width -> 2.80m outer bronze frame
    # Deep beveled bronze marquee housing
    B.box("bronze_dk", -mw, mw, -0.74, -0.35, mz0, mz1, bevel=0.014)
    # Stepped antique-brass outer picture frame surrounding the recessed illuminated plaque
    ft = 0.068
    B.box("brass", -mw - 0.025, mw + 0.025, -0.78, -0.68, mz1 - ft, mz1 + 0.025, bevel=0.008)  # top bezel
    B.box("brass", -mw - 0.025, mw + 0.025, -0.78, -0.68, mz0 - 0.018, mz0 + ft, bevel=0.008)  # bot bezel
    B.box("brass", -mw - 0.025, -mw + ft, -0.78, -0.68, mz0, mz1, bevel=0.008)  # left bezel
    B.box("brass", mw - ft, mw + 0.025, -0.78, -0.68, mz0, mz1, bevel=0.008)    # right bezel
    # Protective Art-Deco overhanging top visor ledge above marquee
    B.box("bronze", -mw - 0.06, mw + 0.06, -0.84, -0.42, mz1 + 0.015, mz1 + 0.09, bevel=0.010)
    B.box("brass", -mw - 0.08, mw + 0.08, -0.86, -0.66, mz1 + 0.06, mz1 + 0.095, bevel=0.006)
    # 4 Stepped Art-Deco corner clasps with brass rivets
    for sx in (-1, 1):
        for sz in (mz0 + 0.03, mz1 - 0.03):
            B.box("bronze", sx * mw - 0.06, sx * mw + 0.06, -0.805, -0.72, sz - 0.045, sz + 0.045, bevel=0.006)
            B.cylinder("brass", (sx * mw, -0.812, sz), 0.016, 0.014, 0.018, segs=10, rot_euler=(math.radians(90), 0, 0), bevel=0.002)

    # Dedicated exact-UV Marquee Plaque Glass Mesh (2.64m x 0.50m, recessed neatly at Y = -0.742)
    mq_bm = bmesh.new()
    qx0, qx1 = -1.32, 1.32
    qz0, qz1 = mz0 + ft - 0.005, mz1 - ft + 0.005
    qy = -0.744
    v0 = mq_bm.verts.new((qx0, qy, qz0))
    v1 = mq_bm.verts.new((qx1, qy, qz0))
    v2 = mq_bm.verts.new((qx1, qy, qz1))
    v3 = mq_bm.verts.new((qx0, qy, qz1))
    f_mq = mq_bm.faces.new([v0, v1, v2, v3])  # normal faces -Y (front toward lobby!)
    uv_mq = mq_bm.loops.layers.uv.verify()
    uvs_mq = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
    for loop, uv in zip(f_mq.loops, uvs_mq):
        loop[uv_mq].uv = uv
    mq_mesh = bpy.data.meshes.new("elevator_lobby_facade_aaa_marquee")
    mq_bm.to_mesh(mq_mesh)
    mq_bm.free()
    mq_mesh.materials.append(mats["marquee"])
    mq_obj = bpy.data.objects.new("elevator_lobby_facade_aaa_marquee", mq_mesh)

    # ------------------------------------------------------------------
    # 5. DEEP SCULPTED 3D MECHANICAL SUNBURST FLOOR DIAL CROWN (Z = 3.60 .. 5.88)
    #    Centered at (X=0, Z_c = 3.92), dial radius R = 0.80m, aspect sy = 0.88
    # ------------------------------------------------------------------
    dz_c = 3.92
    R_dial = 0.80
    sy_dial = 0.88  # Looks crisp both raw AND under Unity's 1.24 Y-scale!
    y_dial_face = -0.74

    # Pedestal plinth base sitting directly atop marquee visor (Z = 3.60 .. 3.94)
    B.box("obsidian", -1.18, 1.18, -0.82, -0.35, 3.60, 3.84, bevel=0.012)
    B.box("bronze_dk", -1.06, 1.06, -0.88, -0.38, 3.82, 3.95, bevel=0.010)
    B.box("brass", -1.12, 1.12, -0.905, -0.68, 3.88, 3.94, bevel=0.007)

    # Stepped Semi-Circular Beveled Bronze Arch Housing (built from 28 radial voussoir blocks -> razor-sharp bevels!)
    n_arch = 28
    for i in range(n_arch):
        a0 = math.pi * (i / n_arch)
        a1 = math.pi * ((i + 1) / n_arch)
        # Outer dark-bronze stepped arch housing (R = 0.81 .. 0.96, Y = -0.88 .. -0.40)
        pts_outer = [
            (R_dial * 1.00 * math.cos(a0), dz_c + R_dial * 1.00 * sy_dial * math.sin(a0)),
            (R_dial * 1.21 * math.cos(a0), dz_c + R_dial * 1.21 * sy_dial * math.sin(a0)),
            (R_dial * 1.21 * math.cos(a1), dz_c + R_dial * 1.21 * sy_dial * math.sin(a1)),
            (R_dial * 1.00 * math.cos(a1), dz_c + R_dial * 1.00 * sy_dial * math.sin(a1)),
        ]
        B.prism_extrude_y("bronze_dk", pts_outer, -0.88, -0.36, bevel=0.007, segments=1)
        # Inner bright brushed-brass chamfered bezel ring (R = 0.77 .. 0.84, Y = -0.91 .. -0.72)
        pts_bezel = [
            (R_dial * 0.965 * math.cos(a0), dz_c + R_dial * 0.965 * sy_dial * math.sin(a0)),
            (R_dial * 1.055 * math.cos(a0), dz_c + R_dial * 1.055 * sy_dial * math.sin(a0)),
            (R_dial * 1.055 * math.cos(a1), dz_c + R_dial * 1.055 * sy_dial * math.sin(a1)),
            (R_dial * 0.965 * math.cos(a1), dz_c + R_dial * 0.965 * sy_dial * math.sin(a1)),
        ]
        B.prism_extrude_y("brass", pts_bezel, -0.91, -0.72, bevel=0.005, segments=1)

    # 12 REAL 3D Raised Brass Bezel Ticks/Studs corresponding to Floors 01..12!
    for idx in range(12):
        # Match PIL angle: 192 deg (left, 01) -> 348 deg (right, 12) => in XZ: pi - 12 deg down to 12 deg
        ang_xz = math.radians(168.0 - idx * (156.0 / 11.0))
        tx = R_dial * 0.915 * math.cos(ang_xz)
        tz = dz_c + R_dial * 0.915 * sy_dial * math.sin(ang_xz)
        B.rot_box(
            "brass",
            center=(tx, y_dial_face - 0.022, tz),
            size=(0.062, 0.032, 0.018),
            rot_euler=(0.0, -ang_xz, 0.0),
            bevel=0.003,
            segments=1,
        )

    # Sculpted dark-bronze & walnut coffered tympanum backing behind the sunburst dial (Z = 3.85 .. 6.38)
    # Gives rich dark vertical Art-Deco texture so the gleaming brass sunburst fins pop cleanly!
    B.box("bronze_dk", -1.24, 1.24, -0.405, -0.35, 3.85, 6.38, bevel=0.008)
    for fi in range(13):
        fx = -1.12 + 2.24 * (fi / 12.0)
        B.box("obsidian", fx - 0.048, fx + 0.048, -0.435, -0.39, 3.92, 6.34, bevel=0.006, segments=1)

    # 11 DEEP 3D SCULPTED CHAMFERED ART-DECO SUNBURST FINS RADIATING OUTWARD!
    # Fanning cleanly from 20 deg to 160 deg with X-reach strictly clear of inner pilasters (|X| < 1.22)!
    for fi in range(11):
        ang_deg = 20.0 + fi * (140.0 / 10.0)
        ang = math.radians(ang_deg)
        is_primary = (fi % 2 == 1) or (fi == 5)
        ca, sa = math.cos(ang), math.sin(ang)
        r_start = R_dial * 1.12
        # Naturally taller vertical crown rays, cleanly bounded horizontally so ZERO overlap with inner pilasters!
        r_desired = R_dial * (2.25 if fi == 5 else (1.96 if is_primary else 1.56))
        if abs(ca) > 0.05:
            r_max_x = 1.21 / abs(ca)
            r_end = min(r_desired, r_max_x)
        else:
            r_end = r_desired
        w_base = 0.088 if is_primary else 0.062
        w_tip = 0.016
        tx, tz = -sa, ca
        p0 = (r_start * ca - w_base * tx, dz_c + (r_start * sa - w_base * tz) * sy_dial)
        p1 = (r_start * ca + w_base * tx, dz_c + (r_start * sa + w_base * tz) * sy_dial)
        p2 = (r_end * ca + w_tip * tx, dz_c + (r_end * sa + w_tip * tz) * sy_dial)
        p3 = (r_end * ca - w_tip * tx, dz_c + (r_end * sa - w_tip * tz) * sy_dial)
        B.prism_extrude_y("bronze", [p0, p1, p2, p3], -0.78 if is_primary else -0.72, -0.38, bevel=0.010, segments=2)
        wb2 = w_base * 0.44
        wt2 = 0.008
        r_end_b = min(r_end + (0.045 if is_primary else 0.025), 1.225 / max(abs(ca), 0.1))
        q0 = (r_start * ca - wb2 * tx, dz_c + (r_start * sa - wb2 * tz) * sy_dial)
        q1 = (r_start * ca + wb2 * tx, dz_c + (r_start * sa + wb2 * tz) * sy_dial)
        q2 = (r_end_b * ca + wt2 * tx, dz_c + (r_end_b * sa + wt2 * tz) * sy_dial)
        q3 = (r_end_b * ca - wt2 * tx, dz_c + (r_end_b * sa - wt2 * tz) * sy_dial)
        B.prism_extrude_y("brass", [q0, q1, q2, q3], -0.88 if is_primary else -0.82, -0.68, bevel=0.006, segments=2)

    # Dedicated Exact-UV Recessed Warm-Ivory Backlit Semi-Circular Dial Face!
    dl_bm = bmesh.new()
    dl_segs = 48
    vc = dl_bm.verts.new((0.0, y_dial_face, dz_c))
    rim_v = []
    for i in range(dl_segs + 1):
        a = math.pi * (1.0 - i / dl_segs)  # pi (left) -> 0 (right)
        vx = R_dial * 0.99 * math.cos(a)
        vz = dz_c + R_dial * 0.99 * sy_dial * math.sin(a)
        rim_v.append(dl_bm.verts.new((vx, y_dial_face, vz)))
    dl_faces = []
    for i in range(dl_segs):
        # CCW when viewed from -Y: vc -> rim[i+1] -> rim[i] (since rim goes left->top->right)
        dl_faces.append(dl_bm.faces.new([vc, rim_v[i + 1], rim_v[i]]))
    bmesh.ops.recalc_face_normals(dl_bm, faces=dl_faces)
    # Force all normals strictly -Y
    for f in dl_bm.faces:
        if f.normal.y > 0:
            f.normal_flip()
    uv_dl = dl_bm.loops.layers.uv.verify()
    # Map exactly to dial_albedo.png (W=2048, H=1024, cx=1024, cy=988, R_tex=940)
    W_d, H_d, cx_d, cy_d, R_tex = 2048.0, 1024.0, 1024.0, 988.0, 940.0
    for f in dl_bm.faces:
        for loop in f.loops:
            co = loop.vert.co
            nx = co.x / (R_dial * 0.99)
            nz = (co.z - dz_c) / (R_dial * 0.99 * sy_dial)
            px = cx_d + nx * R_tex
            py = cy_d - nz * R_tex
            loop[uv_dl].uv = (px / W_d, 1.0 - py / H_d)
    dl_mesh = bpy.data.meshes.new("elevator_lobby_facade_aaa_dial_face")
    dl_bm.to_mesh(dl_mesh)
    dl_bm.free()
    dl_mesh.materials.append(mats["dial_face"])
    dl_obj = bpy.data.objects.new("elevator_lobby_facade_aaa_dial_face", dl_mesh)

    # BOLD 3D SCULPTED BRASS MECHANICAL INDICATOR NEEDLE POINTING TO "01" (168 deg = 12 deg above left)!
    # Central multi-tier turned brass hub boss at (0, y_dial_face, dz_c)
    B.cylinder("bronze_dk", (0, y_dial_face - 0.035, dz_c), 0.145, 0.130, 0.075, segs=28, rot_euler=(math.radians(90), 0, 0), bevel=0.008)
    B.cylinder("brass", (0, y_dial_face - 0.075, dz_c), 0.105, 0.088, 0.055, segs=28, rot_euler=(math.radians(90), 0, 0), bevel=0.006)
    B.cylinder("brass", (0, y_dial_face - 0.108, dz_c), 0.048, 0.030, 0.036, segs=20, rot_euler=(math.radians(90), 0, 0), bevel=0.004)
    # Indicator needle spear aimed strictly at 01!
    ang_01 = math.radians(168.0)
    dx_n = math.cos(ang_01)
    dz_n = math.sin(ang_01) * sy_dial
    n_len = math.hypot(dx_n, dz_n)
    ux, uz = dx_n / n_len, dz_n / n_len
    px, pz = -uz, ux
    # Needle polygon from counterweight tail (-0.17) to crisp spear tip (+0.525 — points straight at 01 rim without covering digits!)
    n_pts = [
        (-0.16 * ux - 0.036 * px, dz_c - 0.16 * uz - 0.036 * pz),
        (0.06 * ux - 0.038 * px, dz_c + 0.06 * uz - 0.038 * pz),
        (0.47 * ux - 0.010 * px, dz_c + 0.47 * uz - 0.010 * pz),
        (0.525 * ux, dz_c + 0.525 * uz),
        (0.47 * ux + 0.010 * px, dz_c + 0.47 * uz + 0.010 * pz),
        (0.06 * ux + 0.038 * px, dz_c + 0.06 * uz + 0.038 * pz),
        (-0.16 * ux + 0.036 * px, dz_c - 0.16 * uz + 0.036 * pz),
        (-0.22 * ux, dz_c - 0.22 * uz),
    ]
    B.prism_extrude_y("brass", n_pts, y_dial_face - 0.095, y_dial_face - 0.048, bevel=0.005, segments=2)

    # ------------------------------------------------------------------
    # 6. MONUMENTAL MULTI-TIERED ART-DECO CROWN ENTABLATURE (Z = 6.38 .. 7.15)
    # ------------------------------------------------------------------
    B.box("obsidian", -4.55, 4.55, -0.56, 0.04, 6.38, 6.66, bevel=0.012)
    B.box("bronze_dk", -4.555, 4.555, -0.76, -0.34, 6.64, 6.86, bevel=0.012)
    # Rhythmic Art-Deco 3D brass dentil frieze (28 vertical sculpted brass teeth across full 9.14m span!)
    for di in range(29):
        dx = -4.20 + 8.40 * (di / 28.0)
        B.box("brass", dx - 0.048, dx + 0.048, -0.82, -0.68, 6.66, 6.85, bevel=0.006, segments=1)
    # Upper overhanging obsidian & brass crown cap stepping out to Y = -0.96!
    B.box("obsidian", -4.56, 4.56, -0.93, -0.30, 6.86, 7.06, bevel=0.014)
    B.box("brass", -4.565, 4.565, -0.96, -0.62, 7.04, 7.145, bevel=0.010)
    # Central stepped Art-Deco crown crest directly over the sunburst
    B.box("bronze", -1.46, 1.46, -0.94, -0.45, 6.46, 7.08, bevel=0.014)
    B.box("brass", -1.24, 1.24, -0.975, -0.76, 6.56, 7.12, bevel=0.010)
    B.box("obsidian", -0.82, 0.82, -0.985, -0.82, 6.64, 7.04, bevel=0.010)
    for ci in (-0.42, 0.0, 0.42):
        B.box("brass", ci - 0.055, ci + 0.055, -1.00, -0.88, 6.52, 7.13, bevel=0.006)

    # ------------------------------------------------------------------
    # 7. TWIN SCULPTED ART-DECO WALL SCONCES (Tiered Brass Cages + Warm Opal Glass Flutes)
    #    Positioned at X = ±2.10, Z = 2.48 (cleanly above call panel at Z=1.11!)
    # ------------------------------------------------------------------
    for sx in (-1, 1):
        scx = 2.10 * sx
        scz = 2.48
        # Stepped dark-bronze & brass wall backplate (Y = -0.46 .. -0.38)
        B.box("bronze_dk", scx - 0.145, scx + 0.145, -0.46, -0.38, scz - 0.36, scz + 0.36, bevel=0.010)
        B.box("brass", scx - 0.115, scx + 0.115, -0.48, -0.43, scz - 0.32, scz + 0.32, bevel=0.007)
        # Mounting bracket arms projecting to lantern center at Y = -0.64
        B.box("bronze", scx - 0.05, scx + 0.05, -0.65, -0.44, scz - 0.20, scz - 0.14, bevel=0.006)
        B.box("bronze", scx - 0.05, scx + 0.05, -0.65, -0.44, scz + 0.14, scz + 0.20, bevel=0.006)
        # Fluted warm-opal glass torchere core (8 individual vertical glowing opal glass ribs!)
        lan_y = -0.635
        B.cylinder("opal_sconce", (scx, lan_y, scz + 0.02), 0.088, 0.105, 0.44, segs=16, bevel=0.004)
        for ri in range(8):
            ang = 2.0 * math.pi * ri / 8.0
            rx = scx + 0.095 * math.cos(ang)
            ry = lan_y + 0.095 * math.sin(ang)
            B.cylinder("opal_sconce", (rx, ry, scz + 0.02), 0.022, 0.025, 0.42, segs=8, bevel=0.002)
        # 4 Tiered concentric sculpted brushed-brass Art-Deco lantern rings/cages
        for tier_z, tier_r in [
            (scz - 0.21, 0.095),
            (scz - 0.07, 0.125),
            (scz + 0.08, 0.138),
            (scz + 0.22, 0.148),
        ]:
            B.cylinder("brass", (scx, lan_y, tier_z), tier_r, tier_r * 1.04, 0.026, segs=16, bevel=0.004)
        # 3 Vertical brass cage ribs + sculpted stepped brass lower finial drop
        for ang_deg in (-65, 0, 65):
            a = math.radians(ang_deg - 90.0)
            rx = scx + 0.132 * math.cos(a)
            ry = lan_y + 0.132 * math.sin(a)
            B.box("brass", rx - 0.011, rx + 0.011, ry - 0.011, ry + 0.011, scz - 0.22, scz + 0.25, bevel=0.003, segments=1)
        B.cylinder("bronze", (scx, lan_y, scz - 0.28), 0.022, 0.085, 0.12, segs=12, bevel=0.003)
        B.cylinder("brass", (scx, lan_y, scz - 0.365), 0.008, 0.024, 0.06, segs=10, bevel=0.002)

    # ------------------------------------------------------------------
    # 8. RAISED CHAMFERED BLACK-MARBLE & BRUSHED-BRASS THRESHOLD STEP
    #    Stops strictly at Y >= -0.60 (4.5cm clear of floor medallion at Y=-0.645!)
    #    Keeps Z <= 0.022 under door leaves so doors glide cleanly!
    # ------------------------------------------------------------------
    B.box("obsidian", -1.42, 1.42, -0.60, -0.20, 0.00, 0.019, bevel=0.005, segments=1)
    B.box("brass", -1.24, 1.24, -0.55, -0.22, 0.014, 0.022, bevel=0.003, segments=1)
    # 5 subtle 3D anti-slip brass threshold grooves
    for gi in range(5):
        gy = -0.50 + gi * 0.055
        B.box("bronze_dk", -1.18, 1.18, gy - 0.008, gy + 0.008, 0.020, 0.024, bevel=0.001, segments=1)
    # Continuous obsidian baseboard plinth along full outer wall flanks
    for sx in (-1, 1):
        xa, xb = sorted((3.10 * sx, 4.55 * sx))
        B.box("obsidian", xa, xb, -0.50, -0.34, 0.00, 0.22, bevel=0.010)
        B.box("brass", xa, xb, -0.515, -0.36, 0.21, 0.245, bevel=0.005)

    # ------------------------------------------------------------------
    # 9. 1998 NARRATIVE INDUSTRIAL DETAILS: ARMORED RIBBED BRONZE CONDUIT PIPES
    #    & BOLTED JUNCTION FLANGE ON LEFT OUTER FLANK -> SPARKING CALL PANEL (X = -1.82, Z = 1.11)
    # ------------------------------------------------------------------
    # Vertical twin armored pipes descending along left outer walnut bay (X = -3.70 & -3.58, Y = -0.455)
    pipe_y = -0.465
    B.cylinder("bronze_dk", (-3.70, pipe_y, 3.60), 0.026, 0.026, 4.72, segs=14, bevel=0.002)
    B.cylinder("bronze", (-3.58, pipe_y, 3.66), 0.018, 0.018, 4.60, segs=12, bevel=0.002)
    # Ribbed corrugated armored rings along vertical conduits + 7 cast-bronze dual-bolt wall saddle clamps!
    for ri in range(36):
        rz = 1.38 + ri * 0.125
        B.cylinder("bronze", (-3.70, pipe_y, rz), 0.032, 0.032, 0.022, segs=14, bevel=0.002)
        if ri % 2 == 0:
            B.cylinder("bronze_dk", (-3.58, pipe_y, rz), 0.023, 0.023, 0.018, segs=12, bevel=0.002)
    for cz in (1.60, 2.30, 3.15, 4.00, 4.85, 5.65):
        B.box("bronze_dk", -3.77, -3.51, pipe_y - 0.034, -0.39, cz - 0.028, cz + 0.028, bevel=0.005)
        for bx in (-3.745, -3.535):
            B.cylinder("brass", (bx, pipe_y - 0.038, cz), 0.009, 0.009, 0.014, segs=6, rot_euler=(math.radians(90), 0, 0), bevel=0.001)

    # 90-degree swept elbows turning horizontally toward the call panel at Z = 1.16 & 1.26!
    B.pipe_elbow("bronze_dk", (-3.58, pipe_y, 1.24), r_major=0.12, r_minor=0.026, a0=math.pi, a1=1.5 * math.pi, axis="Y")
    B.pipe_elbow("bronze", (-3.49, pipe_y, 1.33), r_major=0.09, r_minor=0.018, a0=math.pi, a1=1.5 * math.pi, axis="Y")

    # Horizontal armored run from X = -3.58 -> -3.12 into outer pilaster bulkhead grommet,
    # emerging cleanly on inner side of outer pilaster X = -2.52 -> -2.24 into bolted junction box!
    # (Cleanly passes through cast-bronze bulkhead collars bolted onto left/right sides of the outer pilaster!)
    B.cylinder("bronze_dk", (-3.34, pipe_y, 1.12), 0.026, 0.026, 0.50, segs=14, rot_euler=(0, math.radians(90), 0), bevel=0.002)
    B.cylinder("bronze", (-3.30, pipe_y, 1.24), 0.018, 0.018, 0.42, segs=12, rot_euler=(0, math.radians(90), 0), bevel=0.002)
    # Bulkhead flange collars on both cheeks of the outer pilaster (X = -3.11 & X = -2.53)
    for bx_col in (-3.12, -2.52):
        B.cylinder("bronze", (bx_col, pipe_y, 1.12), 0.052, 0.052, 0.032, segs=8, rot_euler=(0, math.radians(90), 0), bevel=0.004)
        B.cylinder("brass", (bx_col, pipe_y, 1.24), 0.038, 0.038, 0.028, segs=8, rot_euler=(0, math.radians(90), 0), bevel=0.003)

    # Inner horizontal armored feeder from outer pilaster (-2.52) to heavy Junction Flange (-2.24)
    B.cylinder("bronze_dk", (-2.38, pipe_y, 1.12), 0.026, 0.026, 0.30, segs=14, rot_euler=(0, math.radians(90), 0), bevel=0.002)
    B.cylinder("bronze", (-2.38, pipe_y, 1.24), 0.018, 0.018, 0.30, segs=12, rot_euler=(0, math.radians(90), 0), bevel=0.002)
    for rx in (-2.46, -2.40, -2.34):
        B.cylinder("bronze", (rx, pipe_y, 1.12), 0.032, 0.032, 0.018, segs=12, rot_euler=(0, math.radians(90), 0), bevel=0.002)

    # Heavy Bolted Cast-Bronze Junction Box & Circular Inspection Flange at (X = -2.20, Z = 1.16, Y = -0.45)
    B.box("bronze_dk", -2.31, -2.09, -0.495, -0.355, 1.03, 1.31, bevel=0.010)
    B.cylinder("bronze", (-2.20, -0.505, 1.17), 0.095, 0.088, 0.038, segs=18, rot_euler=(math.radians(90), 0, 0), bevel=0.005)
    B.cylinder("brass", (-2.20, -0.525, 1.17), 0.056, 0.052, 0.020, segs=16, rot_euler=(math.radians(90), 0, 0), bevel=0.004)
    # 6 real 3D hex bolts around circular inspection flange!
    for bi in range(6):
        ba = math.radians(bi * 60.0 + 15.0)
        B.cylinder(
            "brass",
            (-2.20 + 0.074 * math.cos(ba), -0.528, 1.17 + 0.074 * math.sin(ba)),
            0.011, 0.011, 0.018, segs=6, rot_euler=(math.radians(90), 0, 0), bevel=0.001,
        )
    # Final armored flexible feeder conduit terminating cleanly into the left rim of the call-panel backplate (X = -1.96)
    B.cylinder("bronze_dk", (-2.03, -0.415, 1.14), 0.020, 0.020, 0.16, segs=12, rot_euler=(0, math.radians(90), 0), bevel=0.002)
    for rx in (-2.07, -2.04, -2.01, -1.98):
        B.cylinder("brass", (rx, -0.415, 1.14), 0.025, 0.025, 0.012, segs=12, rot_euler=(0, math.radians(90), 0), bevel=0.001)

    return B.finalize_to_collection("Facade_AAA", custom_uv_objs=[mq_obj, dl_obj])


# ==============================================================================
# ASSET 2: ELEVATOR DOOR LEAF AAA
# Exact drop-in bounds (glTF Y-up): X[-0.603, 0.603], Y[-1.250, 1.250], Z[-0.051, 0.051]
# Blender coords: X[-0.603, 0.603], Y[-0.051, 0.051], Z[-1.250, 1.250]
# Symmetric front & back (-Y and +Y) so both lobby and inside-cabin views look museum-grade!
# ==============================================================================
def build_elevator_door_leaf(mats):
    print("Sculpting elevator_door_leaf_aaa...")
    B = MaterialMeshBuilder(mats, "elevator_door_leaf_aaa")

    # 1. Core Recessed Brushed Antique-Bronze Door Body (X = -0.50 .. 0.50, Y = -0.028 .. +0.028, Z = -1.21 .. +1.21)
    B.box("bronze", -0.505, 0.505, -0.028, 0.028, -1.21, 1.21, bevel=0.004, segments=1)

    # 2. Heavy Beveled Dark Gunmetal Steel Perimeter Framing Stiles & Top/Bottom Rails (Y = -0.042 .. +0.042)
    # Left & Right vertical stiles
    for sx in (-1, 1):
        xa, xb = sorted((0.495 * sx, 0.590 * sx))
        B.box("gunmetal", xa, xb, -0.042, 0.042, -1.248, 1.248, bevel=0.007, segments=2)
        # Fine brushed-brass vertical fillet molding along inner stile edge
        ba, bb = sorted((0.478 * sx, 0.502 * sx))
        B.box("brass", ba, bb, -0.046, 0.046, -1.16, 1.16, bevel=0.004, segments=1)
        # Safety rubber bumper astragal strip along outer meeting edges (X = ±0.588 .. ±0.6025)
        ra, rb = sorted((0.587 * sx, 0.6025 * sx))
        B.box("rubber", ra, rb, -0.022, 0.022, -1.242, 1.242, bevel=0.007, segments=2)

    # Top & Bottom horizontal gunmetal rails
    B.box("gunmetal", -0.50, 0.50, -0.042, 0.042, 1.145, 1.248, bevel=0.007, segments=2)
    B.box("gunmetal", -0.50, 0.50, -0.042, 0.042, -1.248, -1.045, bevel=0.007, segments=2)
    # Protective heavy brushed-brass kickplate trim along bottom rail
    B.box("brass", -0.49, 0.49, -0.047, 0.047, -1.235, -1.155, bevel=0.004, segments=1)
    B.box("brass", -0.49, 0.49, -0.046, 0.046, 1.135, 1.162, bevel=0.004, segments=1)

    # 3. Sculpted Deep Geometric Art-Deco Relief Moldings on BOTH Front (-Y) and Back (+Y) Faces!
    #    All relief peaks cleanly at |Y| <= 0.0508 (strictly inside ±0.051 envelope!)
    for sy in (-1, 1):
        y_base = 0.026 * sy
        y_mid = 0.039 * sy
        y_hi = 0.0482 * sy
        y_lo_m, y_hi_m = min(y_base, y_mid), max(y_base, y_mid)
        y_lo_h, y_hi_h = min(y_mid - 0.005 * sy, y_hi), max(y_mid - 0.005 * sy, y_hi)

        # Mid-height horizontal stepped Art-Deco belt rail (Z = -0.14 .. +0.02)
        B.box("bronze_dk", -0.485, 0.485, y_lo_m, y_hi_m, -0.15, 0.03, bevel=0.005)
        B.box("brass", -0.485, 0.485, y_lo_h, y_hi_h, -0.095, -0.025, bevel=0.004)
        # 3 vertical Art-Deco lock-bar ribs crossing the belt rail
        for rx in (-0.34, 0.0, 0.34):
            B.box("brass", rx - 0.022, rx + 0.022, y_lo_h, y_hi_h, -0.175, 0.055, bevel=0.004, segments=1)

        # UPPER GRAND ART-DECO PANEL (Z = 0.08 .. 1.09): Stepped recessed frame + nested diamonds + chevrons!
        # Perimeter stepped bronze coffer frame
        B.box("bronze_dk", -0.44, 0.44, y_lo_m, y_hi_m, 1.045, 1.095, bevel=0.005)
        B.box("bronze_dk", -0.44, 0.44, y_lo_m, y_hi_m, 0.085, 0.135, bevel=0.005)
        B.box("bronze_dk", -0.44, -0.39, y_lo_m, y_hi_m, 0.09, 1.09, bevel=0.005)
        B.box("bronze_dk", 0.39, 0.44, y_lo_m, y_hi_m, 0.09, 1.09, bevel=0.005)

        # Twin tall vertical Art-Deco brass flute bars framing upper diamond medallion
        for vx in (-0.345, 0.345):
            B.box("brass", vx - 0.016, vx + 0.016, y_lo_h, y_hi_h, 0.135, 1.045, bevel=0.004, segments=1)

        # Central Sculpted Stepped Diamond Relief Medallion at Z = 0.59!
        # Outer dark-bronze diamond
        B.rot_box("bronze_dk", (0.0, 0.5 * (y_lo_m + y_hi_m), 0.59), (0.36, abs(y_hi_m - y_lo_m) + 0.004, 0.36),
                  rot_euler=(0, math.radians(45), 0), bevel=0.006)
        # Mid antique-brass faceted diamond
        B.rot_box("brass", (0.0, 0.5 * (y_lo_h + y_hi_h), 0.59), (0.27, abs(y_hi_h - y_lo_h) + 0.004, 0.27),
                  rot_euler=(0, math.radians(45), 0), bevel=0.005)
        # Inner recessed gunmetal diamond
        B.rot_box("gunmetal", (0.0, 0.5 * (y_lo_m + y_hi_m), 0.59), (0.175, abs(y_hi_m - y_lo_m) + 0.008, 0.175),
                  rot_euler=(0, math.radians(45), 0), bevel=0.004)
        # Center proud bright-brass jewel boss
        B.rot_box("brass", (0.0, 0.5 * (y_lo_h + y_hi_h), 0.59), (0.085, abs(y_hi_h - y_lo_h) + 0.006, 0.085),
                  rot_euler=(0, math.radians(45), 0), bevel=0.004)

        # Nested Art-Deco Chevron V-Moldings ABOVE (Z = 0.88, 0.96) and BELOW (Z = 0.30, 0.22) the diamond!
        for z_apex, dir_z in [(0.92, 1), (1.00, 1), (0.26, -1), (0.18, -1)]:
            for sx in (-1, 1):
                cx = 0.145 * sx
                cz = z_apex - 0.065 * dir_z
                ang = math.radians(24.0 * sx * dir_z)
                B.rot_box(
                    "brass",
                    center=(cx, 0.5 * (y_lo_h + y_hi_h), cz),
                    size=(0.31, abs(y_hi_h - y_lo_h) + 0.002, 0.026),
                    rot_euler=(0, ang, 0),
                    bevel=0.004,
                    segments=1,
                )

        # LOWER ART-DECO COFFERED PANEL (Z = -1.00 .. -0.20): Deeply stepped geometric chevrons & vertical flutes!
        B.box("bronze_dk", -0.44, 0.44, y_lo_m, y_hi_m, -0.245, -0.195, bevel=0.005)
        B.box("bronze_dk", -0.44, 0.44, y_lo_m, y_hi_m, -1.005, -0.955, bevel=0.005)
        B.box("bronze_dk", -0.44, -0.39, y_lo_m, y_hi_m, -1.00, -0.20, bevel=0.005)
        B.box("bronze_dk", 0.39, 0.44, y_lo_m, y_hi_m, -1.00, -0.20, bevel=0.005)
        # 5 Sculpted vertical architectural relief ribs inside lower panel
        for lx in (-0.28, -0.14, 0.0, 0.14, 0.28):
            mat_k = "brass" if lx == 0.0 else "bronze_dk"
            w_r = 0.022 if lx == 0.0 else 0.018
            B.box(mat_k, lx - w_r, lx + w_r, y_lo_h if lx == 0.0 else y_lo_m, y_hi_h if lx == 0.0 else y_hi_m,
                  -0.94, -0.26, bevel=0.004, segments=1)
        # Lower chevron accent
        for sx in (-1, 1):
            B.rot_box(
                "brass",
                center=(0.155 * sx, 0.5 * (y_lo_h + y_hi_h), -0.60),
                size=(0.33, abs(y_hi_h - y_lo_h) + 0.002, 0.024),
                rot_euler=(0, math.radians(-22.0 * sx), 0),
                bevel=0.004,
                segments=1,
            )

    return B.finalize_to_collection("DoorLeaf_AAA")


# ==============================================================================
# ASSET 3: ELEVATOR FLOOR MEDALLION AAA
# Exact drop-in bounds (glTF Y-up): X,Z in [-1.275, +1.275] (D=2.55m), Y in [0.000, 0.0235]
# Blender coords: X,Y in [-1.275, +1.275], Z in [0.000, 0.0235]
# ==============================================================================
def build_floor_medallion(mats):
    print("Sculpting elevator_floor_medallion_aaa...")
    B = MaterialMeshBuilder(mats, "elevator_floor_medallion_aaa")

    # 1. Outer heavy beveled dark-bronze flush floor bezel ring (R = 1.212 .. 1.275, Z = 0.000 .. 0.014)
    B.ring_disc_z("bronze_dk", 1.210, 1.275, 0.000, 0.0145, segs=72, bevel_top=0.004)
    # 2. Raised beveled brushed-gold outer border ring (R = 1.158 .. 1.212, Z = 0.000 .. 0.021)
    B.ring_disc_z("brass", 1.158, 1.212, 0.000, 0.0210, segs=72, bevel_top=0.003)
    # 3. Veined Black-Obsidian Marble Outer Field (R = 0.855 .. 1.160, Z = 0.000 .. 0.0185)
    B.ring_disc_z("obsidian", 0.855, 1.160, 0.000, 0.0185, segs=72, bevel_top=0.002)
    # 4. 24 Sculpted Brushed-Gold Art-Deco Perimeter Chapter Blocks inlaid around obsidian ring!
    for i in range(24):
        ang = 2.0 * math.pi * i / 24.0
        r_mid = 1.075
        B.rot_box(
            "brass",
            center=(r_mid * math.cos(ang), r_mid * math.sin(ang), 0.0175),
            size=(0.075, 0.036, 0.009),
            rot_euler=(0, 0, ang),
            bevel=0.002,
            segments=1,
        )
    # 5. Double Concentric Brushed-Gold & Honed Cream Travertine Inner Track (R = 0.725 .. 0.858)
    B.ring_disc_z("brass", 0.822, 0.858, 0.000, 0.0215, segs=72, bevel_top=0.003)
    B.ring_disc_z("travertine", 0.752, 0.824, 0.000, 0.0195, segs=72, bevel_top=0.002)
    B.ring_disc_z("brass", 0.724, 0.754, 0.000, 0.0215, segs=72, bevel_top=0.003)
    # 6. Deep Veined Imperial Burgundy Stone Inner Field (R = 0.00 .. 0.726, Z = 0.000 .. 0.0190)
    B.ring_disc_z("burgundy", 0.0, 0.726, 0.000, 0.0190, segs=72, bevel_top=0.002)
    # Subtle inlaid obsidian octagonal shadow ring inside burgundy field
    B.ring_disc_z("obsidian", 0.34, 0.44, 0.016, 0.0205, segs=8, bevel_top=0.002)

    # 7. 3D SCULPTED BEVELED BRUSHED-GOLD 8-POINTED ART-DECO COMPASS STAR!
    # Built as real faceted diamond-ridge star blades (2 sloped bevel halves per ray peaking at Z=0.0235!)
    bm_star = B.bm("brass")
    bm_edge = B.bm("bronze_dk")

    def add_compass_ray(bm, angle, r_inner, r_outer, half_w, z_bot, z_mid, z_peak):
        ca, sa = math.cos(angle), math.sin(angle)
        tx, ty = -sa, ca
        # 5 key points in XY + raised central ridge spine!
        p_in = (r_inner * ca, r_inner * sa)
        p_sh_l = ((r_inner + 0.18 * (r_outer - r_inner)) * ca + half_w * tx,
                  (r_inner + 0.18 * (r_outer - r_inner)) * sa + half_w * ty)
        p_sh_r = ((r_inner + 0.18 * (r_outer - r_inner)) * ca - half_w * tx,
                  (r_inner + 0.18 * (r_outer - r_inner)) * sa - half_w * ty)
        p_tip = (r_outer * ca, r_outer * sa)
        p_ridge = ((r_inner + 0.22 * (r_outer - r_inner)) * ca, (r_inner + 0.22 * (r_outer - r_inner)) * sa)

        v_in = bm.verts.new((*p_in, z_mid))
        v_l = bm.verts.new((*p_sh_l, z_mid))
        v_r = bm.verts.new((*p_sh_r, z_mid))
        v_tip = bm.verts.new((*p_tip, z_bot + 0.002))
        v_pk = bm.verts.new((*p_ridge, z_peak))

        v_in_b = bm.verts.new((*p_in, z_bot))
        v_l_b = bm.verts.new((*p_sh_l, z_bot))
        v_r_b = bm.verts.new((*p_sh_r, z_bot))
        v_tip_b = bm.verts.new((*p_tip, z_bot))

        faces = [
            bm.faces.new([v_in, v_l, v_pk]),
            bm.faces.new([v_in, v_pk, v_r]),
            bm.faces.new([v_l, v_tip, v_pk]),
            bm.faces.new([v_pk, v_tip, v_r]),
            bm.faces.new([v_in_b, v_l_b, v_l, v_in]),
            bm.faces.new([v_l_b, v_tip_b, v_tip, v_l]),
            bm.faces.new([v_tip_b, v_r_b, v_r, v_tip]),
            bm.faces.new([v_r_b, v_in_b, v_in, v_r]),
        ]
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    # 4 Cardinal monumental compass rays (reaching R = 1.155m!)
    for i in range(4):
        ang = i * (math.pi * 0.5)
        add_compass_ray(bm_edge, ang, 0.14, 1.175, 0.145, 0.015, 0.0195, 0.0210)
        add_compass_ray(bm_star, ang, 0.16, 1.150, 0.115, 0.017, 0.0212, 0.0235)
    # 4 Diagonal secondary compass rays (reaching R = 0.85m!)
    for i in range(4):
        ang = (i + 0.5) * (math.pi * 0.5)
        add_compass_ray(bm_edge, ang, 0.14, 0.885, 0.105, 0.015, 0.0195, 0.0208)
        add_compass_ray(bm_star, ang, 0.16, 0.855, 0.082, 0.017, 0.0210, 0.0230)

    # Central stepped octagonal Art-Deco hub boss
    B.ring_disc_z("bronze_dk", 0.0, 0.255, 0.015, 0.0215, segs=8, bevel_top=0.003)
    B.ring_disc_z("brass", 0.0, 0.215, 0.018, 0.0232, segs=8, bevel_top=0.003)
    B.ring_disc_z("obsidian", 0.0, 0.135, 0.019, 0.0236, segs=8, bevel_top=0.002)
    B.ring_disc_z("brass", 0.0, 0.068, 0.020, 0.0242, segs=8, bevel_top=0.002)

    return B.finalize_to_collection("Medallion_AAA")


# ==============================================================================
# EXPORT & VERIFY GLB BOUNDS
# ==============================================================================
def export_collection_glb(col_name, filename):
    out_path = os.path.join(BASE_DIR, filename)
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
    # Inspect exported glTF bounding box directly from binary GLB
    with open(out_path, "rb") as f:
        f.read(12)
        jlen, _ = struct.unpack("<II", f.read(8))
        gltf = json.loads(f.read(jlen).decode("utf-8"))
        blen, _ = struct.unpack("<II", f.read(8))
        blob = f.read(blen)
    pts = []
    tris = 0
    for m in gltf.get("meshes", []):
        for p in m.get("primitives", []):
            acc = gltf["accessors"][p["attributes"]["POSITION"]]
            bv = gltf["bufferViews"][acc["bufferView"]]
            off = bv.get("byteOffset", 0) + acc.get("byteOffset", 0)
            stride = bv.get("byteStride", 12)
            for i in range(acc["count"]):
                pts.append(struct.unpack_from("<fff", blob, off + i * stride))
            if "indices" in p:
                tris += gltf["accessors"][p["indices"]]["count"] // 3
    xs, ys, zs = [p[0] for p in pts], [p[1] for p in pts], [p[2] for p in pts]
    mb = os.path.getsize(out_path) / (1024 * 1024)
    print(
        f"EXPORTED {filename} ({mb:.2f} MB, {tris} tris, {len(gltf.get('images', []))} embedded imgs): "
        f"X[{min(xs):.3f}, {max(xs):.3f}] (W={max(xs)-min(xs):.3f}) "
        f"Y[{min(ys):.3f}, {max(ys):.3f}] (H={max(ys)-min(ys):.3f}) "
        f"Z[{min(zs):.3f}, {max(zs):.3f}] (D={max(zs)-min(zs):.3f})"
    )
    return out_path


# ==============================================================================
# CYCLES OPTIX 4-PANEL STUDIO TURNAROUND QC RENDERER
# ==============================================================================
def render_qc_sheet(mats):
    print("Setting up Cycles OptiX dramatic twilight + warm Art-Deco QC showcase...")
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.refresh_devices()
    for d in prefs.devices:
        d.use = (d.type == "OPTIX")
    scene.cycles.device = "GPU"
    scene.cycles.samples = 96
    scene.cycles.use_denoising = True
    scene.cycles.denoiser = "OPTIX"
    scene.cycles.max_bounces = 6
    scene.cycles.diffuse_bounces = 3
    scene.cycles.glossy_bounces = 3
    scene.view_settings.view_transform = "AgX"
    try:
        scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    scene.view_settings.exposure = 0.25

    # Assemble Unity-parity showcase layout in a fresh RenderStage collection:
    # Facade scaled (1.0, 1.0, 1.24) in Blender (Z is Unity Y!)
    facade_col = bpy.data.collections["Facade_AAA"]
    for obj in facade_col.objects:
        obj.scale = (1.0, 1.0, 1.24)

    # Duplicate DoorLeaf_AAA into Left & Right leaves placed at exact Unity Floor1SceneBuilder positions:
    # Unity: face + (±0.65, 1.55, +0.105), scale (1.10, 1.24, 1.0)
    # In Blender: (±0.65, -0.105, 1.55), scale (1.10, 1.0, 1.24)
    door_col = bpy.data.collections["DoorLeaf_AAA"]
    stage_col = bpy.data.collections.new("RenderStage")
    scene.collection.children.link(stage_col)

    for obj in list(door_col.objects):
        # Hide original centered leaf from render, spawn placed L/R leaves
        obj.hide_render = True
        for side_x in (-1, 1):
            dup = obj.copy()
            dup.data = obj.data
            dup.location = (0.65 * side_x, -0.105, 1.55)
            dup.scale = (1.10, 1.0, 1.24)
            dup.hide_render = False
            stage_col.objects.link(dup)

    # Position Floor Medallion at exact Unity offset: face + (0, 0.031, +1.92) -> Blender (0, -1.92, 0.002)
    med_col = bpy.data.collections["Medallion_AAA"]
    for obj in med_col.objects:
        obj.location = (0.0, -1.92, 0.002)

    # Add polished obsidian lobby floor + dark side walls + ceiling + warm shaft backdrop so reflections look real!
    def add_stage_box(name, loc, size, mat):
        bpy.ops.mesh.primitive_cube_add(size=1.0, location=loc)
        o = bpy.context.active_object
        o.name = name
        o.scale = size
        o.data.materials.append(mat)
        for c in list(o.users_collection):
            c.objects.unlink(o)
        stage_col.objects.link(o)
        return o

    # Dark matte slate stage walls (pushed wide so oblique cameras NEVER clip!) + properly UV-tiled polished obsidian lobby floor
    stage_matte = make_pbr_mat("Stage_MatteDark", base_color=(0.032, 0.038, 0.048, 1.0), metallic=0.0, roughness_val=0.58)
    stage_floor_bm = bmesh.new()
    res_f = bmesh.ops.create_cube(
        stage_floor_bm,
        size=1.0,
        matrix=Matrix.Translation((0, -5.5, -0.05)) @ Matrix.Diagonal((20.0, 16.0, 0.10, 1.0)),
    )
    uv_fl = stage_floor_bm.loops.layers.uv.verify()
    for f in stage_floor_bm.faces:
        for loop in f.loops:
            loop[uv_fl].uv = (loop.vert.co.x * 0.40, loop.vert.co.y * 0.40)
    fl_mesh = bpy.data.meshes.new("Stage_LobbyFloor")
    stage_floor_bm.to_mesh(fl_mesh)
    stage_floor_bm.free()
    fl_mesh.materials.append(mats["obsidian"])
    fl_obj = bpy.data.objects.new("Stage_LobbyFloor", fl_mesh)
    stage_col.objects.link(fl_obj)

    add_stage_box("Stage_ShaftBack", (0, 1.4, 4.5), (12.0, 0.2, 10.0), mats["bronze_dk"])
    add_stage_box("Stage_WallLeft", (-8.8, -5.5, 4.5), (1.0, 16.0, 10.0), stage_matte)
    add_stage_box("Stage_WallRight", (8.8, -5.5, 4.5), (1.0, 16.0, 10.0), stage_matte)
    add_stage_box("Stage_Ceiling", (0, -5.5, 9.15), (18.0, 16.0, 0.3), stage_matte)

    # World twilight cool ambient (Prey Talos I moody blue-slate noir fill so shadows have rich color!)
    world = bpy.data.worlds.new("TalosTwilight")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.035, 0.052, 0.088, 1.0)
        bg.inputs["Strength"].default_value = 0.65

    # Dramatic Warm-vs-Cool Art-Deco Studio Lighting
    def add_area(name, loc, rot_deg, energy, color, size_x, size_y=None):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.color = color
        ld.shape = "RECTANGLE" if size_y else "SQUARE"
        ld.size = size_x
        if size_y:
            ld.size_y = size_y
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        stage_col.objects.link(lo)

    # Cool twilight lobby key-fill from front-left-high (dramatic Talos I cool speculars on marble & brass bevels!)
    add_area("Key_CoolTwilight", (-5.6, -7.8, 6.2), (62, 0, -34), 3200, (0.60, 0.78, 1.0), 4.5, 3.0)
    # Warm golden architectural raking rim from front-right (reveals deep 3D reliefs, flutes & sunburst chamfers!)
    add_area("Rim_WarmDeco", (5.8, -5.4, 4.8), (68, 0, 48), 2600, (1.0, 0.76, 0.44), 3.2, 4.5)
    # Forward-shifted warm chandelier wash (illuminates medallion & crown WITHOUT specular hotspot behind sunburst!)
    add_area("Top_ChandelierWash", (0.0, -5.6, 8.3), (24, 0, 0), 1900, (1.0, 0.85, 0.64), 3.8, 2.4)
    # Low warm bounce fill grazing the bronze doors & threshold step
    add_area("Fill_FloorBounce", (0.0, -5.2, 0.90), (84, 0, 0), 420, (1.0, 0.78, 0.48), 4.2, 0.9)
    # Local warm point lights right at the twin sconces & fluted columns for realistic warm pools on walnut!
    for sx in (-1, 1):
        for name_s, loc_s, en_s in [
            (f"Pt_Sconce_{sx}", (2.10 * sx, -0.92, 2.48 * 1.24), 160),
            (f"Pt_Flute_{sx}", (2.82 * sx, -1.18, 3.80), 120),
            (f"Pt_Uplight_{sx}", (1.49 * sx, -1.05, 0.28), 85),
        ]:
            pd = bpy.data.lights.new(name_s, "POINT")
            pd.energy = en_s
            pd.color = (1.0, 0.72, 0.34)
            pd.shadow_soft_size = 0.22
            po = bpy.data.objects.new(name_s, pd)
            po.location = loc_s
            stage_col.objects.link(po)

    # Camera helper: aim strictly at target
    cam_data = bpy.data.cameras.new("QC_Cam")
    cam_obj = bpy.data.objects.new("QC_Cam", cam_data)
    stage_col.objects.link(cam_obj)
    scene.camera = cam_obj

    def aim_cam(loc, target, lens=32.0):
        cam_obj.location = Vector(loc)
        cam_data.lens = lens
        direction = Vector(target) - Vector(loc)
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    scene.render.resolution_x = 1280
    scene.render.resolution_y = 800
    scene.render.image_settings.file_format = "PNG"

    shots = [
        ("panel1_hero.png",     (0.0, -11.6, 4.15),  (0.0, -0.50, 4.15),  24.0),  # 1. Full Front Hero (Medallion -> Crown!)
        ("panel2_oblique.png",  (-5.4, -6.5, 3.60),  (0.4, -0.55, 3.65),  25.0),  # 2. 3/4 Oblique (1.1m depth + conduits!)
        ("panel3_crown.png",    (-0.75, -5.2, 4.65), (-0.35, -0.70, 4.55), 31.0), # 3. Close-up Sunburst + Marquee + Sconce + Amber Glass
        ("panel4_doors.png",    (1.95, -5.8, 2.35),  (-0.10, -1.15, 0.95), 27.0), # 4. Close-up Doors + Threshold + FULL Medallion
    ]
    out_files = []
    for fn, loc, tgt, lens in shots:
        aim_cam(loc, tgt, lens)
        fp = os.path.join(RENDER_DIR, fn)
        scene.render.filepath = fp
        print(f"Rendering {fn}...")
        bpy.ops.render.render(write_still=True)
        out_files.append(fp)

    return out_files


def main():
    clear_scene()
    mats = build_materials()

    build_elevator_facade(mats)
    build_elevator_door_leaf(mats)
    build_floor_medallion(mats)

    export_collection_glb("Facade_AAA", "elevator_lobby_facade_aaa.glb")
    export_collection_glb("DoorLeaf_AAA", "elevator_door_leaf_aaa.glb")
    export_collection_glb("Medallion_AAA", "elevator_floor_medallion_aaa.glb")

    render_qc_sheet(mats)
    print("BLENDER BUILD + EXPORT + 4 CYCLES RENDERS COMPLETE!")


if __name__ == "__main__":
    main()
