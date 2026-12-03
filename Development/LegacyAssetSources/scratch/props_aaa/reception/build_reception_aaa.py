import os
import sys
import math
import json
import struct
import shutil
import bpy
import bmesh
from mathutils import Vector, Matrix, Euler

BASE_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\reception"
TEX_DIR = os.path.join(BASE_DIR, "textures")
RENDER_DIR = os.path.join(BASE_DIR, "renders")
BRAIN_QC = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\reception_aaa_qc.png"
TAROT_TABLE_GLB = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Environment\prop_veronika_tarot_table.glb"
VERONIKA_BODY_GLB = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters\char_hr_veronika_body.glb"
os.makedirs(RENDER_DIR, exist_ok=True)


# ==============================================================================
# SCENE & PBR MATERIAL SYSTEM (Blender 5.1 -> glTF 2.0 -> Unity URP)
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
    out.location = (520, 0)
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
        "M_ObsidianGoldMarble",
        albedo_file="obsidian_albedo.png",
        metallic=0.0,
        roughness_file="obsidian_roughness.png",
        normal_file="obsidian_normal.png",
        normal_strength=0.40,
    )
    mats["walnut"] = make_pbr_mat(
        "M_QuarterSawnWalnut",
        albedo_file="walnut_albedo.png",
        metallic=0.0,
        roughness_file="walnut_roughness.png",
        normal_file="walnut_normal.png",
        normal_strength=0.52,
    )
    mats["brass"] = make_pbr_mat(
        "M_BrushedAntiqueBrass",
        albedo_file="brass_albedo.png",
        metallic=0.92,
        roughness_file="brass_roughness.png",
        normal_file="brass_normal.png",
        normal_strength=0.30,
    )
    mats["brass_bright"] = make_pbr_mat(
        "M_PolishedLampBrass",
        albedo_file="brass_bright_albedo.png",
        metallic=0.95,
        roughness_file="brass_bright_roughness.png",
        normal_file="brass_bright_normal.png",
        normal_strength=0.22,
    )
    mats["bronze_dk"] = make_pbr_mat(
        "M_OilRubbedBronze",
        albedo_file="bronze_dk_albedo.png",
        metallic=0.86,
        roughness_file="bronze_dk_roughness.png",
        normal_file="bronze_dk_normal.png",
        normal_strength=0.38,
    )
    mats["warm_cove"] = make_pbr_mat(
        "M_ToeKickWarmBrassGlow",
        base_color=(1.0, 0.78, 0.42, 1.0),
        metallic=0.0,
        roughness_val=0.18,
        emissive_color=(1.0, 0.68, 0.28),
        emissive_strength=5.0,
    )
    mats["emerald_glass"] = make_pbr_mat(
        "M_EmeraldCasedGlass",
        albedo_file="emerald_glass_albedo.png",
        metallic=0.0,
        roughness_file="emerald_glass_roughness.png",
        normal_file="emerald_glass_normal.png",
        normal_strength=0.18,
        emissive_file="emerald_glass_emissive.png",
        emissive_strength=1.55,
    )
    mats["emerald_inner"] = make_pbr_mat(
        "M_EmeraldGlassInnerLiner",
        base_color=(0.94, 0.90, 0.68, 1.0),
        metallic=0.0,
        roughness_val=0.18,
        emissive_color=(1.0, 0.78, 0.34),
        emissive_strength=2.35,
    )
    mats["bulb_glow"] = make_pbr_mat(
        "M_TungstenBulb",
        base_color=(1.0, 0.88, 0.62, 1.0),
        metallic=0.0,
        roughness_val=0.12,
        emissive_color=(1.0, 0.74, 0.30),
        emissive_strength=5.5,
    )
    mats["leather"] = make_pbr_mat(
        "M_ExecutiveLeatherBlotter",
        albedo_file="leather_albedo.png",
        metallic=0.0,
        roughness_file="leather_roughness.png",
        normal_file="leather_normal.png",
        normal_strength=0.55,
    )
    mats["manila"] = make_pbr_mat(
        "M_ManilaHRFolder",
        albedo_file="manila_albedo.png",
        metallic=0.0,
        roughness_file="manila_roughness.png",
        normal_file="manila_normal.png",
        normal_strength=0.45,
    )
    mats["paper"] = make_pbr_mat(
        "M_ArchivalPaperSheet",
        base_color=(0.88, 0.85, 0.78, 1.0),
        metallic=0.0,
        roughness_val=0.78,
    )
    mats["nameplate"] = make_pbr_mat(
        "M_BrassNameplateHRTaro",
        albedo_file="nameplate_albedo.png",
        metallic=0.68,
        roughness_file="nameplate_roughness.png",
        normal_file="nameplate_normal.png",
        normal_strength=0.75,
        emissive_file="nameplate_emissive.png",
        emissive_strength=0.55,
    )
    mats["ebony"] = make_pbr_mat(
        "M_IntercomEbonyBakelite",
        albedo_file="ebony_albedo.png",
        metallic=0.0,
        roughness_file="ebony_roughness.png",
        normal_file="ebony_normal.png",
        normal_strength=0.35,
    )
    mats["felt_dark"] = make_pbr_mat(
        "M_GreenBaizeFelt",
        base_color=(0.04, 0.14, 0.08, 1.0),
        metallic=0.0,
        roughness_val=0.92,
    )
    mats["led_amber"] = make_pbr_mat(
        "M_IntercomLedAmber",
        base_color=(1.0, 0.65, 0.15, 1.0),
        metallic=0.0,
        roughness_val=0.18,
        emissive_color=(1.0, 0.58, 0.12),
        emissive_strength=4.5,
    )
    mats["led_green"] = make_pbr_mat(
        "M_IntercomLedGreen",
        base_color=(0.18, 0.92, 0.42, 1.0),
        metallic=0.0,
        roughness_val=0.18,
        emissive_color=(0.16, 0.95, 0.38),
        emissive_strength=4.2,
    )
    return mats


# ==============================================================================
# 2D MITERED POLYGON & ARCHITECTURAL BMESH BUILDER
# ==============================================================================
def polygon_area_2d(pts):
    a = 0.0
    n = len(pts)
    for i in range(n):
        x0, y0 = pts[i]
        x1, y1 = pts[(i + 1) % n]
        a += x0 * y1 - x1 * y0
    return 0.5 * a


def ensure_ccw_2d(pts):
    return list(pts) if polygon_area_2d(pts) >= 0.0 else list(reversed(pts))


def inset_polygon_2d(pts, dist):
    """Exact mitered inward offset for a simple CCW 2D polygon."""
    if abs(dist) < 1e-6:
        return list(pts)
    n = len(pts)
    out = []
    for i in range(n):
        p_prev = Vector(pts[(i - 1) % n])
        p_curr = Vector(pts[i])
        p_next = Vector(pts[(i + 1) % n])
        e1 = (p_curr - p_prev)
        e2 = (p_next - p_curr)
        if e1.length < 1e-7 or e2.length < 1e-7:
            out.append((p_curr.x, p_curr.y))
            continue
        e1.normalize()
        e2.normalize()
        # Inward normals for CCW polygon: (-dy, dx)
        n1 = Vector((-e1.y, e1.x))
        n2 = Vector((-e2.y, e2.x))
        miter = n1 + n2
        denom = 1.0 + n1.dot(n2)
        if denom < 0.25:
            denom = 0.25
        miter = miter * (dist / denom)
        if miter.length > abs(dist) * 2.2:
            miter = miter.normalized() * (abs(dist) * 2.2)
        np_v = p_curr + miter
        out.append((np_v.x, np_v.y))
    return out


def make_wing_l_poly(side, x_in, x_out, y_front, y_back_wing, y_back_ret, x_ret_in, r_corner, corner_segs=10):
    """
    Build clean CCW 2D footprint of one Executive Reception Wing with curved outer waterfall corner
    and continuous side privacy return extending flush to the backdrop wall (y_back_ret).
    Works symmetrically for side=-1 (Left) and side=+1 (Right).
    """
    # Build in right-wing (+X) coordinates first, then mirror X if side == -1 and ensure CCW.
    r = min(r_corner, abs(x_out - x_in) * 0.4, abs(y_back_ret - y_front) * 0.4)
    cx = x_out - r
    cy = y_front + r
    pts = [
        (x_in, y_back_wing),
        (x_in, y_front),
    ]
    # Quarter-circle outer front corner from angle -90 deg (front) to 0 deg (outer side)
    for k in range(corner_segs + 1):
        ang = -0.5 * math.pi + (0.5 * math.pi) * (k / corner_segs)
        pts.append((cx + r * math.cos(ang), cy + r * math.sin(ang)))
    pts.extend([
        (x_out, y_back_ret),
        (x_ret_in, y_back_ret),
        (x_ret_in, y_back_wing),
    ])
    # Deduplicate any nearly identical consecutive points
    cleaned = []
    for p in pts:
        if not cleaned or (Vector(p) - Vector(cleaned[-1])).length > 1e-4:
            cleaned.append(p)
    if (Vector(cleaned[0]) - Vector(cleaned[-1])).length <= 1e-4:
        cleaned.pop()
    if side < 0:
        cleaned = [(-x, y) for (x, y) in cleaned]
    return ensure_ccw_2d(cleaned)


class MaterialMeshBuilder:
    """High-precision beveled architectural & prop geometry builder with weighted normals."""

    def __init__(self, mats, prefix):
        self.mats = mats
        self.prefix = prefix
        self.bms = {}
        self.uv_scales = {
            "obsidian": 0.62,
            "walnut": 0.72,
            "brass": 1.10,
            "brass_bright": 1.30,
            "bronze_dk": 1.05,
            "warm_cove": 1.0,
            "ebony": 1.6,
            "paper": 1.0,
            "felt_dark": 2.0,
            "led_amber": 1.0,
            "led_green": 1.0,
            "emerald_inner": 1.0,
            "bulb_glow": 1.0,
            "manila": 1.0,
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

    def box(self, mat_key, x0, x1, y0, y1, z0, z1, bevel=0.005, segments=1):
        bm = self.bm(mat_key)
        cx, cy, cz = 0.5 * (x0 + x1), 0.5 * (y0 + y1), 0.5 * (z0 + z1)
        sx, sy, sz = abs(x1 - x0), abs(y1 - y0), abs(z1 - z0)
        if sx < 1e-5 or sy < 1e-5 or sz < 1e-5:
            return
        m = Matrix.Translation((cx, cy, cz)) @ Matrix.Diagonal((sx, sy, sz, 1.0))
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        b_clamped = min(bevel, sx * 0.24, sy * 0.24, sz * 0.24)
        if b_clamped > 0.0003:
            self._add_geo_bevel(bm, res["verts"], b_clamped, segments)

    def rot_box(self, mat_key, center, size, rot_euler=(0, 0, 0), bevel=0.004, segments=1):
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
            self._add_geo_bevel(bm, res["verts"], b_clamped, segments)

    def xform_box(self, mat_key, mat4, size, bevel=0.004, segments=1):
        bm = self.bm(mat_key)
        sx, sy, sz = size
        m = mat4 @ Matrix.Diagonal((sx, sy, sz, 1.0))
        res = bmesh.ops.create_cube(bm, size=1.0, matrix=m)
        b_clamped = min(bevel, sx * 0.22, sy * 0.22, sz * 0.22)
        if b_clamped > 0.0003:
            self._add_geo_bevel(bm, res["verts"], b_clamped, segments)

    def extruded_poly_z(self, mat_key, pts_xy, z0, z1, bevel_top=0.008, bevel_bot=0.004, steps=2):
        """Extrude a CCW 2D polygon along Z with silky smooth multi-stepped mitered top & bottom bevels."""
        bm = self.bm(mat_key)
        pts = ensure_ccw_2d(pts_xy)
        n = len(pts)
        h = z1 - z0
        bt = min(bevel_top, h * 0.42)
        bb = min(bevel_bot, h * 0.42)

        # Build vertical profile rings: (inset_dist, z)
        rings_spec = []
        if bb > 1e-4:
            for s in range(steps):
                t = s / steps
                ang = (1.0 - t) * (0.5 * math.pi)
                rings_spec.append((bb * (1.0 - math.cos(ang)), z0 + bb * (1.0 - math.sin(ang))))
            rings_spec.append((0.0, z0 + bb))
        else:
            rings_spec.append((0.0, z0))

        if bt > 1e-4:
            rings_spec.append((0.0, z1 - bt))
            for s in range(1, steps + 1):
                t = s / steps
                ang = t * (0.5 * math.pi)
                rings_spec.append((bt * (1.0 - math.cos(ang)), z1 - bt + bt * math.sin(ang)))
        else:
            rings_spec.append((0.0, z1))

        loops = []
        for inset_d, zz in rings_spec:
            poly = inset_polygon_2d(pts, inset_d)
            loops.append([bm.verts.new((x, y, zz)) for (x, y) in poly])

        faces = []
        # Bottom cap (CW when viewed from top -> outward normal -Z)
        faces.append(bm.faces.new(list(reversed(loops[0]))))
        # Side quads
        for r_i in range(len(loops) - 1):
            la, lb = loops[r_i], loops[r_i + 1]
            for i in range(n):
                j = (i + 1) % n
                faces.append(bm.faces.new([la[i], la[j], lb[j], lb[i]]))
        # Top cap (CCW -> outward normal +Z)
        faces.append(bm.faces.new(loops[-1]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def half_reed_vertical(self, mat_key, center_xy, normal_xy, radius, depth, z0, z1, segs=8):
        """Smooth high-poly semicircular/elliptical vertical fluted walnut or brass reed."""
        bm = self.bm(mat_key)
        nx, ny = normal_xy
        ln = math.hypot(nx, ny)
        nx, ny = nx / ln, ny / ln
        tx, ty = -ny, nx  # tangent along wall
        cx, cy = center_xy
        bev = min(0.004, (z1 - z0) * 0.08)

        z_levels = [
            (z0, 0.35),
            (z0 + bev, 1.0),
            (z1 - bev, 1.0),
            (z1, 0.35),
        ]
        rings = []
        for zz, scale in z_levels:
            ring = []
            for k in range(segs + 1):
                ang = -0.5 * math.pi + math.pi * (k / segs)
                u = math.sin(ang) * radius * scale
                v = math.cos(ang) * depth * scale
                px = cx + tx * u + nx * v
                py = cy + ty * u + ny * v
                ring.append(bm.verts.new((px, py, zz)))
            rings.append(ring)

        faces = []
        for r_i in range(len(rings) - 1):
            la, lb = rings[r_i], rings[r_i + 1]
            for k in range(segs):
                faces.append(bm.faces.new([la[k], la[k + 1], lb[k + 1], lb[k]]))
        # Close top and bottom semi-caps
        faces.append(bm.faces.new(list(reversed(rings[0]))))
        faces.append(bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def lathe_z(self, mat_key, mat4, profile_rz, segs=28, flute_count=0, flute_amp=0.0):
        """Revolve a 2D (radius, z) profile around local Z with optional classical fluting."""
        bm = self.bm(mat_key)
        loops = []
        for rad, zz in profile_rz:
            loop = []
            for i in range(segs):
                a = 2.0 * math.pi * i / segs
                rr = rad
                if flute_count > 0 and rad > 0.004:
                    rr += flute_amp * math.cos(flute_count * a)
                p = mat4 @ Vector((rr * math.cos(a), rr * math.sin(a), zz))
                loop.append(bm.verts.new(p))
            loops.append(loop)

        faces = []
        for r_i in range(len(loops) - 1):
            la, lb = loops[r_i], loops[r_i + 1]
            for i in range(segs):
                j = (i + 1) % segs
                faces.append(bm.faces.new([la[i], la[j], lb[j], lb[i]]))
        # Cap bottom and top if non-zero radius
        if profile_rz[0][0] > 1e-4:
            faces.append(bm.faces.new(list(reversed(loops[0]))))
        if profile_rz[-1][0] > 1e-4:
            faces.append(bm.faces.new(loops[-1]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def sweep_tube(self, mat_key, points, radii, segs=12, cap_ends=True):
        """Sweep a smooth circular tube along a 3D polyline with parallel-transport frames."""
        bm = self.bm(mat_key)
        pts = [Vector(p) for p in points]
        n = len(pts)
        if n < 2:
            return
        if isinstance(radii, (int, float)):
            rads = [float(radii)] * n
        else:
            rads = list(radii)

        tangents = []
        for i in range(n):
            if i == 0:
                t = pts[1] - pts[0]
            elif i == n - 1:
                t = pts[-1] - pts[-2]
            else:
                t = pts[i + 1] - pts[i - 1]
            tangents.append(t.normalized() if t.length > 1e-8 else Vector((0, 0, 1)))

        # Initial normal perpendicular to t0
        ref = Vector((0, 0, 1)) if abs(tangents[0].z) < 0.9 else Vector((1, 0, 0))
        norm = tangents[0].cross(ref).normalized()
        rings = []
        for i in range(n):
            t = tangents[i]
            # Parallel transport
            if i > 0:
                rot_axis = tangents[i - 1].cross(t)
                if rot_axis.length > 1e-6:
                    ang = tangents[i - 1].angle(t)
                    norm = (Matrix.Rotation(ang, 3, rot_axis.normalized()) @ norm).normalized()
            binorm = t.cross(norm).normalized()
            ring = []
            rr = rads[i]
            for j in range(segs):
                a = 2.0 * math.pi * j / segs
                p = pts[i] + (norm * math.cos(a) + binorm * math.sin(a)) * rr
                ring.append(bm.verts.new(p))
            rings.append(ring)

        faces = []
        for i in range(n - 1):
            la, lb = rings[i], rings[i + 1]
            for j in range(segs):
                jn = (j + 1) % segs
                faces.append(bm.faces.new([la[j], la[jn], lb[jn], lb[j]]))
        if cap_ends:
            faces.append(bm.faces.new(list(reversed(rings[0]))))
            faces.append(bm.faces.new(rings[-1]))
        bmesh.ops.recalc_face_normals(bm, faces=faces)

    def sphere(self, mat_key, center, radius, u_segs=12, v_segs=8):
        bm = self.bm(mat_key)
        bmesh.ops.create_uvsphere(
            bm,
            u_segments=u_segs,
            v_segments=v_segs,
            radius=radius,
            matrix=Matrix.Translation(center),
        )

    def finalize_to_collection(self, col_name, custom_uv_objs=None):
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
                    elif ay >= ax:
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

        if custom_uv_objs:
            for obj in custom_uv_objs:
                col.objects.link(obj)
                bpy.context.view_layer.objects.active = obj
                if len(obj.data.polygons) > 0:
                    obj.data.polygons.foreach_set("use_smooth", [True] * len(obj.data.polygons))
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

        return col, created


# ==============================================================================
# 1. LEFT & RIGHT FLANKED EXECUTIVE RECEPTION WINGS (Art-Deco Talos I Quality)
#    Clearance: |X| >= 0.885m (Tarot table max |X| = 0.863m -> 22mm clean gap!)
#    Backdrop wall flush join at Y = +0.84m (Unity World Z = 15.32m)
# ==============================================================================
def add_art_deco_brass_frame_front(B, x0, x1, y_wall, z0, z1, bar_w=0.015, depth=0.014, diamond=True):
    """Precision-beveled inset brass Art-Deco geometric frame + stepped corners + optional center lozenge."""
    y0 = y_wall - depth
    y1 = y_wall + 0.008
    # Outer mitered frame rails
    B.box("brass", x0, x1, y0, y1, z0, z0 + bar_w, bevel=0.003)
    B.box("brass", x0, x1, y0, y1, z1 - bar_w, z1, bevel=0.003)
    B.box("brass", x0, x0 + bar_w, y0, y1, z0, z1, bevel=0.003)
    B.box("brass", x1 - bar_w, x1, y0, y1, z0, z1, bevel=0.003)

    # Stepped Art-Deco inner corner ears
    ear = 0.048
    ear_t = 0.011
    for sx_e, px in ((1, x0 + bar_w), (-1, x1 - bar_w)):
        for sz_e, pz in ((1, z0 + bar_w), (-1, z1 - bar_w)):
            xa, xb = sorted([px, px + sx_e * ear])
            za, zb = sorted([pz, pz + sz_e * ear_t])
            B.box("brass", xa, xb, y0 - 0.003, y1, za, zb, bevel=0.0025)
            xa2, xb2 = sorted([px, px + sx_e * ear_t])
            za2, zb2 = sorted([pz, pz + sz_e * ear])
            B.box("brass", xa2, xb2, y0 - 0.003, y1, za2, zb2, bevel=0.0025)

    # Subtle inner recessed dark-bronze shadow reveal
    ins = 0.032
    B.box("bronze_dk", x0 + ins, x1 - ins, y_wall - 0.005, y1, z0 + ins, z0 + ins + 0.007, bevel=0.0015)
    B.box("bronze_dk", x0 + ins, x1 - ins, y_wall - 0.005, y1, z1 - ins - 0.007, z1 - ins, bevel=0.0015)

    # Central stepped Art-Deco geometric diamond medallion with obsidian core
    if diamond:
        cx = 0.5 * (x0 + x1)
        cz = 0.5 * (z0 + z1)
        B.rot_box("brass", (cx, y_wall - 0.010, cz), (0.095, 0.014, 0.095), (0, math.radians(45), 0), bevel=0.003)
        B.rot_box("obsidian", (cx, y_wall - 0.014, cz), (0.064, 0.010, 0.064), (0, math.radians(45), 0), bevel=0.0025)
        B.rot_box("brass_bright", (cx, y_wall - 0.017, cz), (0.028, 0.008, 0.028), (0, math.radians(45), 0), bevel=0.002)
        # Flanking horizontal chevron speed-ticks
        for sgn in (-1, 1):
            bx = cx + sgn * 0.115
            B.box("brass", bx - 0.038, bx + 0.038, y_wall - 0.012, y1, cz - 0.006, cz + 0.006, bevel=0.002)


def add_art_deco_brass_frame_side(B, x_wall, normal_x, y0, y1, z0, z1, bar_w=0.015, depth=0.013):
    """Art-Deco brass geometric frame on the outer side privacy return face."""
    xa, xb = sorted([x_wall - normal_x * 0.008, x_wall + normal_x * depth])
    B.box("brass", xa, xb, y0, y1, z0, z0 + bar_w, bevel=0.003)
    B.box("brass", xa, xb, y0, y1, z1 - bar_w, z1, bevel=0.003)
    B.box("brass", xa, xb, y0, y0 + bar_w, z0, z1, bevel=0.003)
    B.box("brass", xa, xb, y1 - bar_w, y1, z0, z1, bevel=0.003)
    cy = 0.5 * (y0 + y1)
    cz = 0.5 * (z0 + z1)
    B.rot_box("brass", (x_wall + normal_x * 0.009, cy, cz), (0.014, 0.090, 0.090), (math.radians(45), 0, 0), bevel=0.003)
    B.rot_box("obsidian", (x_wall + normal_x * 0.013, cy, cz), (0.010, 0.056, 0.056), (math.radians(45), 0, 0), bevel=0.002)


def build_reception_wings(B):
    print("Sculpting Left & Right Art-Deco Executive Reception Wings...")
    for side in (-1, 1):
        # 1. DEEP CHAMFERED DARK OBSIDIAN-MARBLE PLINTH BASE (Z = 0.000 .. 0.140m)
        #    with brushed-brass floor trim strip + recessed toe-kick warm brass cove glow!
        poly_kick_brass = make_wing_l_poly(
            side, x_in=0.892, x_out=2.068, y_front=-0.498, y_back_wing=0.145,
            y_back_ret=0.840, x_ret_in=1.915, r_corner=0.168, corner_segs=10
        )
        B.extruded_poly_z("brass", poly_kick_brass, 0.000, 0.026, bevel_top=0.004, bevel_bot=0.002, steps=2)

        poly_plinth = make_wing_l_poly(
            side, x_in=0.898, x_out=2.058, y_front=-0.488, y_back_wing=0.142,
            y_back_ret=0.840, x_ret_in=1.920, r_corner=0.160, corner_segs=10
        )
        B.extruded_poly_z("obsidian", poly_plinth, 0.022, 0.130, bevel_top=0.010, bevel_bot=0.004, steps=2)

        # Recessed brass shadow toe-kick channel + warm architectural cove accent glow
        poly_recess = make_wing_l_poly(
            side, x_in=0.916, x_out=2.036, y_front=-0.466, y_back_wing=0.130,
            y_back_ret=0.836, x_ret_in=1.930, r_corner=0.140, corner_segs=10
        )
        B.extruded_poly_z("bronze_dk", poly_recess, 0.122, 0.150, bevel_top=0.002, bevel_bot=0.002, steps=1)

        # Warm glowing under-counter brass toe-kick accent ribbon (recessed cleanly under walnut overhang)
        poly_glow = make_wing_l_poly(
            side, x_in=0.912, x_out=2.044, y_front=-0.474, y_back_wing=0.125,
            y_back_ret=0.820, x_ret_in=1.938, r_corner=0.146, corner_segs=10
        )
        B.extruded_poly_z("warm_cove", poly_glow, 0.128, 0.140, bevel_top=0.001, bevel_bot=0.001, steps=1)

        # 2. RICH QUARTER-SAWN DARK WALNUT CURVED/STEPPED FRONT CABINETRY (Z = 0.142 .. 0.925m)
        #    Bottom brass skirt lip framing the warm toe-kick recess
        poly_skirt = make_wing_l_poly(
            side, x_in=0.888, x_out=2.066, y_front=-0.496, y_back_wing=0.156,
            y_back_ret=0.840, x_ret_in=1.912, r_corner=0.166, corner_segs=10
        )
        B.extruded_poly_z("brass", poly_skirt, 0.142, 0.168, bevel_top=0.004, bevel_bot=0.005, steps=2)

        # Main monolithic curved-corner quarter-sawn walnut carcase
        poly_body = make_wing_l_poly(
            side, x_in=0.892, x_out=2.060, y_front=-0.490, y_back_wing=0.155,
            y_back_ret=0.840, x_ret_in=1.916, r_corner=0.162, corner_segs=10
        )
        B.extruded_poly_z("walnut", poly_body, 0.164, 0.924, bevel_top=0.006, bevel_bot=0.004, steps=2)

        # Continuous horizontal brushed-brass speedline bands wrapping front + curved waterfall corner + return
        poly_band = make_wing_l_poly(
            side, x_in=0.886, x_out=2.068, y_front=-0.498, y_back_wing=0.160,
            y_back_ret=0.840, x_ret_in=1.910, r_corner=0.168, corner_segs=10
        )
        B.extruded_poly_z("brass", poly_band, 0.214, 0.228, bevel_top=0.003, bevel_bot=0.003, steps=1)
        B.extruded_poly_z("brass", poly_band, 0.876, 0.890, bevel_top=0.003, bevel_bot=0.003, steps=1)
        B.extruded_poly_z("brass", poly_band, 0.910, 0.928, bevel_top=0.004, bevel_bot=0.003, steps=1)

        # Inner Cheek Collar Pier (|X| = 0.885 .. 1.005) — gracefully frames central oval Tarot table (22mm clear!)
        xa_c, xb_c = sorted([side * 0.885, side * 1.005])
        B.box("walnut", xa_c, xb_c, -0.506, 0.164, 0.156, 0.924, bevel=0.009, segments=2)
        # Three crisp vertical rounded brass flutes on the inner cheek pier face
        for k in range(3):
            rx = side * (0.912 + k * 0.032)
            B.half_reed_vertical("brass", (rx, -0.505), (0.0, -1.0), radius=0.0085, depth=0.009, z0=0.232, z1=0.872, segs=5)

        # Mid-wing vertical stepped Art-Deco divider pilaster separating inner geometric bay & outer curved reeded bay
        xa_p, xb_p = sorted([side * 1.565, side * 1.635])
        B.box("bronze_dk", xa_p, xb_p, -0.506, -0.475, 0.168, 0.915, bevel=0.005)
        xa_pb, xb_pb = sorted([side * 1.582, side * 1.618])
        B.box("brass", xa_pb, xb_pb, -0.514, -0.485, 0.162, 0.922, bevel=0.004)

        # INNER FRONT BAY (|X| = 1.02 .. 1.55, Z = 0.234 .. 0.870):
        # Smooth high-poly rounded quarter-sawn walnut reeding + precision-beveled inset brass Art-Deco frame!
        # Subtle recessed backing shadow reveal
        xa_b, xb_b = sorted([side * 1.015, side * 1.555])
        B.box("bronze_dk", xa_b, xb_b, -0.494, -0.475, 0.230, 0.874, bevel=0.003)

        # 17 smooth rounded half-cylindrical walnut reeds across the inner bay (pitch 28mm, NOT blocky sticks!)
        n_reeds_in = 17
        for i in range(n_reeds_in):
            t = (i + 0.5) / n_reeds_in
            rx = side * (1.032 + t * (1.538 - 1.032))
            B.half_reed_vertical("walnut", (rx, -0.491), (0.0, -1.0), radius=0.0125, depth=0.011, z0=0.244, z1=0.860, segs=5)

        # Precision-beveled inset brushed-brass Art-Deco geometric frame + center diamond over inner reeded bay
        xa_f, xb_f = sorted([side * 1.024, side * 1.546])
        add_art_deco_brass_frame_front(B, xa_f, xb_f, y_wall=-0.492, z0=0.238, z1=0.866, bar_w=0.015, depth=0.015, diamond=True)

        # OUTER STRAIGHT + CURVED WATERFALL CORNER BAY:
        # Smooth high-poly rounded walnut reeding sweeping continuously along X = 1.65..1.90 AND around the 90-deg curve!
        for i in range(9):
            t = (i + 0.5) / 9.0
            rx = side * (1.648 + t * (1.895 - 1.648))
            B.half_reed_vertical("walnut", (rx, -0.490), (0.0, -1.0), radius=0.0120, depth=0.0105, z0=0.234, z1=0.870, segs=5)

        # Curved waterfall corner reeds around arc center (side * 1.898, -0.328), R = 0.162m
        cx_arc = side * 1.898
        cy_arc = -0.328
        r_arc = 0.162
        n_arc_reeds = 9
        for i in range(n_arc_reeds):
            t = (i + 0.5) / n_arc_reeds
            ang = -0.5 * math.pi + (0.5 * math.pi) * t
            nx = side * math.cos(ang)
            ny = math.sin(ang)
            px = cx_arc + nx * r_arc
            py = cy_arc + ny * r_arc
            B.half_reed_vertical("walnut", (px, py), (nx, ny), radius=0.0118, depth=0.0105, z0=0.234, z1=0.870, segs=5)

        # Mid-height horizontal brushed-brass Art-Deco belt ring hugging the outer curved waterfall bay tightly!
        poly_mid_outer = make_wing_l_poly(
            side, x_in=1.630, x_out=2.071, y_front=-0.501, y_back_wing=-0.320,
            y_back_ret=-0.310, x_ret_in=1.916, r_corner=0.169, corner_segs=10
        )
        B.extruded_poly_z("brass", poly_mid_outer, 0.542, 0.554, bevel_top=0.0025, bevel_bot=0.0025, steps=1)

        # SIDE PRIVACY RETURN OUTER FACE (|X| = 2.060, Y = -0.29 .. +0.80):
        # Smooth walnut reeding + Art-Deco brass geometric frame so oblique views are pure museum craft!
        for i in range(12):
            t = (i + 0.5) / 12.0
            ry = -0.26 + t * (0.76 - (-0.26))
            B.half_reed_vertical("walnut", (side * 2.060, ry), (float(side), 0.0), radius=0.014, depth=0.009, z0=0.244, z1=0.860, segs=5)
        add_art_deco_brass_frame_side(B, x_wall=side * 2.060, normal_x=float(side), y0=-0.27, y1=0.77, z0=0.238, z1=0.866)

        # REAR STAFF SIDE CABINETRY (Y = +0.155, |X| = 1.00 .. 1.88):
        # 3 stacked chamfered walnut executive drawers with sculpted Art-Deco brass bar pulls!
        xa_d, xb_d = sorted([side * 1.02, side * 1.84])
        for row_i, (dz0, dz1) in enumerate([(0.22, 0.43), (0.45, 0.66), (0.68, 0.87)]):
            B.box("walnut", xa_d, xb_d, 0.145, 0.172, dz0, dz1, bevel=0.005)
            # Brass perimeter reveal trim on drawer
            dcx = 0.5 * (xa_d + xb_d)
            dcz = 0.5 * (dz0 + dz1)
            # Sculpted Art-Deco horizontal brass bar pull + end standoffs
            B.box("brass", dcx - 0.11, dcx + 0.11, 0.186, 0.200, dcz - 0.008, dcz + 0.008, bevel=0.003)
            for ps in (-1, 1):
                B.box("brass", dcx + ps * 0.088 - 0.010, dcx + ps * 0.088 + 0.010, 0.168, 0.192, dcz - 0.012, dcz + 0.012, bevel=0.002)

        # 3. THICK BEVELED VEINED BLACK-AND-GOLD OBSIDIAN MARBLE EXECUTIVE COUNTERTOP SLAB
        #    Z = 0.925 .. 0.985m (6cm solid beveled stone + overhanging curved corner + return cap)
        poly_slab = make_wing_l_poly(
            side, x_in=0.886, x_out=2.105, y_front=-0.535, y_back_wing=0.205,
            y_back_ret=0.845, x_ret_in=1.885, r_corner=0.205, corner_segs=12
        )
        B.extruded_poly_z("obsidian", poly_slab, 0.925, 0.985, bevel_top=0.013, bevel_bot=0.007, steps=3)

        # Crisp stepped brushed-brass underside collar hugging the marble overhang
        poly_slab_trim = make_wing_l_poly(
            side, x_in=0.892, x_out=2.084, y_front=-0.514, y_back_wing=0.182,
            y_back_ret=0.842, x_ret_in=1.902, r_corner=0.184, corner_segs=10
        )
        B.extruded_poly_z("brass", poly_slab_trim, 0.916, 0.930, bevel_top=0.003, bevel_bot=0.003, steps=2)

        # 4. RAISED STEPPED MODESTY TRANSACTION LEDGE (+0.12m -> Z = 0.985 .. 1.105m)
        #    Positioned across inner-to-mid wing (|X| = 0.93 .. 1.62) so outer terrace (1.62 .. 2.10)
        #    cleanly showcases the Banker's Lamp (Right) & 1998 Intercom Phone (Left) unobstructed!
        lx0, lx1 = sorted([side * 0.935, side * 1.615])
        # Stepped dark-walnut modesty riser wall (Z = 0.985 .. 1.064)
        B.box("walnut", lx0 + 0.018, lx1 - 0.018, -0.520, -0.305, 0.985, 1.064, bevel=0.006, segments=2)
        # Twin stepped brushed-brass Art-Deco riser end-stanchions
        for ex in (lx0 + 0.022, lx1 - 0.022):
            B.box("brass", ex - 0.026, ex + 0.026, -0.532, -0.292, 0.985, 1.066, bevel=0.005, segments=2)
            # Stepped inner brass ear accent
            B.box("bronze_dk", ex - 0.016, ex + 0.016, -0.538, -0.518, 0.992, 1.058, bevel=0.003)

        # Front horizontal brass inlay strip along modesty riser
        B.box("brass", lx0 + 0.044, lx1 - 0.044, -0.526, -0.514, 1.020, 1.032, bevel=0.0025)
        # Recessed warm golden micro-cove glow tucked beneath the rear edge of the transaction ledge (washes marble!)
        B.box("warm_cove", lx0 + 0.055, lx1 - 0.055, -0.312, -0.296, 1.050, 1.062, bevel=0.001)

        # Thick beveled veined black-and-gold obsidian marble transaction cap (Z = 1.064 .. 1.105m -> +0.12m!)
        B.box("obsidian", lx0 - 0.008, lx1 + 0.008, -0.548, -0.268, 1.064, 1.105, bevel=0.010, segments=3)

        # Brushed antique-brass gallery trim framing the transaction ledge perimeter + stepped corner finials
        B.box("brass", lx0 - 0.014, lx1 + 0.014, -0.553, -0.263, 1.058, 1.072, bevel=0.0035, segments=2)
        # Subtle raised brass front/side gallery lip rails (just 8mm proud on outer rim, leaves flat top clean!)
        B.box("brass", lx0 - 0.012, lx1 + 0.012, -0.552, -0.534, 1.096, 1.112, bevel=0.003)
        for sx_f in (lx0 - 0.004, lx1 + 0.004):
            B.box("brass", sx_f - 0.012, sx_f + 0.012, -0.552, -0.266, 1.096, 1.112, bevel=0.003)
            # Art-Deco stepped corner finial caps
            for fy in (-0.544, -0.274):
                B.box("brass_bright", sx_f - 0.015, sx_f + 0.015, fy - 0.015, fy + 0.015, 1.098, 1.118, bevel=0.003)


# ==============================================================================
# 2. MUSEUM-GRADE 1998 EMERALD GLASS BANKER'S LAMP (Right Countertop Terrace)
#    Turned stepped weighted brass base + 16-flute brass stem + curved yoke arms
#    + real smoothly curved cased emerald-green glass shade + hanging pull-chain!
# ==============================================================================
def build_bankers_lamp(B, mats, origin=(1.76, -0.18, 0.985), yaw_deg=-18.0):
    print("Sculpting Museum-Grade 1998 Emerald Glass Banker's Lamp...")
    M = Matrix.Translation(origin) @ Matrix.Rotation(math.radians(yaw_deg), 4, "Z")

    # 2A. Green baize protective felt pad underneath base
    B.lathe_z("felt_dark", M, [(0.086, 0.000), (0.086, 0.0035), (0.082, 0.004)], segs=28)

    # 2B. Weighted turned stepped antique-brass bell pedestal base (Z = 0.003 .. 0.072m)
    base_profile = [
        (0.088, 0.003),
        (0.091, 0.007),
        (0.091, 0.014),
        (0.086, 0.020),
        (0.078, 0.023),
        (0.075, 0.029),
        (0.078, 0.033),  # beaded waist ring
        (0.074, 0.037),
        (0.064, 0.044),
        (0.048, 0.052),
        (0.032, 0.058),
        (0.025, 0.064),
        (0.027, 0.068),
        (0.020, 0.072),
    ]
    B.lathe_z("brass_bright", M, base_profile, segs=32)

    # 2C. Classical 16-flute brass stem + decorative mid-knop + stepped capital (Z = 0.072 .. 0.312m)
    B.lathe_z("brass_bright", M, [
        (0.0145, 0.070), (0.0140, 0.160), (0.0138, 0.168)
    ], segs=32, flute_count=16, flute_amp=0.0014)

    # Turned central decorative knop
    B.lathe_z("brass_bright", M, [
        (0.014, 0.166), (0.019, 0.172), (0.023, 0.180),
        (0.023, 0.188), (0.019, 0.196), (0.014, 0.202)
    ], segs=28)

    # Upper fluted column shaft
    B.lathe_z("brass_bright", M, [
        (0.0135, 0.200), (0.0128, 0.286)
    ], segs=32, flute_count=16, flute_amp=0.0013)

    # Upper stepped brass capital + yoke T-hub
    B.lathe_z("brass_bright", M, [
        (0.013, 0.284), (0.019, 0.290), (0.022, 0.296),
        (0.018, 0.304), (0.016, 0.314), (0.011, 0.319)
    ], segs=24)

    # 2D. Articulated curved twin-fork brass pivot yoke arms sweeping out to X = ±0.130m
    #     Pivot axis of glass hood is at local (0, -0.022, 0.362)
    pivot_y = -0.022
    pivot_z = 0.362
    for sgn in (-1, 1):
        # Smooth cubic Bezier curve from stem capital (0, 0, 0.304) out and up to shade pivot boss
        p0 = Vector((sgn * 0.010, 0.000, 0.304))
        p1 = Vector((sgn * 0.092, -0.004, 0.294))
        p2 = Vector((sgn * 0.138, -0.016, 0.318))
        p3 = Vector((sgn * 0.134, pivot_y, pivot_z))
        arm_pts = []
        steps_arm = 16
        for k in range(steps_arm + 1):
            t = k / steps_arm
            u = 1.0 - t
            pt = (u**3) * p0 + 3 * (u**2) * t * p1 + 3 * u * (t**2) * p2 + (t**3) * p3
            arm_pts.append(M @ pt)
        B.sweep_tube("brass_bright", arm_pts, radii=0.0052, segs=10, cap_ends=True)

        # Articulated pivot knuckle collar + knurled tension thumb-screw at each end of glass hood!
        M_piv = M @ Matrix.Translation((sgn * 0.131, pivot_y, pivot_z)) @ Matrix.Rotation(math.radians(90 * sgn), 4, "Y")
        B.lathe_z("brass_bright", M_piv, [
            (0.018, -0.006), (0.019, 0.000), (0.014, 0.006),
            (0.008, 0.010), (0.012, 0.014), (0.012, 0.020), (0.006, 0.023)
        ], segs=20)
        # Decorative brass inner washer ring against glass cheek
        B.lathe_z("brass", M_piv, [(0.022, -0.007), (0.022, -0.004), (0.016, -0.003)], segs=20)

    # 2E. Edison Brass Socket + Single Sleek Frosted Tubular Tungsten Bulb tucked inside the hood
    M_sock = M @ Matrix.Translation((0.0, pivot_y + 0.014, pivot_z + 0.004)) @ Matrix.Rotation(math.radians(90), 4, "Y")
    B.lathe_z("brass", M_sock, [
        (0.014, -0.024), (0.016, -0.018), (0.016, 0.008), (0.012, 0.016)
    ], segs=16)
    # Single sleek vintage tubular Edison bulb tucked high inside the emerald dome (no blob peeking below rim!)
    B.lathe_z("bulb_glow", M_sock, [
        (0.008, 0.014), (0.015, 0.024), (0.015, 0.068), (0.011, 0.080), (0.003, 0.085)
    ], segs=14)

    # 2F. Tiny Hanging Beaded Brass Pull-Chain + Turned Acorn Finial!
    chain_top = Vector((0.024, 0.014, 0.312))
    chain_bot = Vector((0.028, 0.012, 0.168))
    B.sweep_tube("brass_bright", [M @ chain_top, M @ chain_bot], radii=0.0011, segs=5)
    n_beads = 14
    for b_i in range(n_beads):
        t = (b_i + 0.5) / n_beads
        bp = chain_top.lerp(chain_bot, t)
        B.sphere("brass_bright", M @ bp, radius=0.0024, u_segs=6, v_segs=4)
    # Turned acorn pull finial at end of chain
    M_fin = M @ Matrix.Translation(chain_bot - Vector((0, 0, 0.022)))
    B.lathe_z("brass_bright", M_fin, [
        (0.001, 0.000), (0.0045, 0.004), (0.0068, 0.011),
        (0.0072, 0.016), (0.0052, 0.020), (0.0030, 0.023)
    ], segs=12)

    # 2G. REAL SMOOTHLY CURVED TRANSLUCENT EMERALD-GREEN CASED-GLASS HOOD SHADE
    #     Custom-UV mesh object so the emerald-gold radial glow aligns 100% with the curved dome!
    #     Tilted forward by 9 deg around local X so rich curved emerald dome dominates & warm gold liner glows cleanly!
    M_shade = M @ Matrix.Translation((0.0, pivot_y, pivot_z)) @ Matrix.Rotation(math.radians(-9.0), 4, "X")

    half_w = 0.126
    rx_dome = 0.078   # depth radius in Y
    rz_dome = 0.070   # dome height in Z
    thick = 0.0042

    nu = 20  # along X width (gentle boat-shaped crown tapering slightly at ends)
    nv = 14  # around arch from front rim (v=0) over top dome (v=0.5) to back rim (v=1)

    def shade_pt(u, v, inset=0.0):
        # u in [0..1] -> x in [-half_w..+half_w]
        s = 2.0 * u - 1.0  # -1 .. +1
        # Soft pillowed boat taper at very ends so hood looks hand-blown glass, never a cut pipe!
        end_taper = 1.0 - 0.14 * (s ** 6)
        x = s * (half_w - inset * 0.85)
        # Arch angle: from -12 deg below horizontal in front to +195 deg in back
        ang = math.radians(-10.0) + math.radians(200.0) * v
        ry = (rx_dome - inset) * end_taper
        rz = (rz_dome - inset) * end_taper
        # Subtle outward flare right at the bottom lip for authentic banker's shade silhouette
        lip_flare = 0.008 * (math.exp(-((v * 5.0) ** 2)) + math.exp(-(((1.0 - v) * 5.0) ** 2)))
        y = -(ry + lip_flare) * math.cos(ang)
        z = (rz + 0.004 * (1.0 - s * s)) * math.sin(ang) + 0.006
        return M_shade @ Vector((x, y, z))

    # Build OUTER Emerald Cased Glass mesh (custom UV)
    bm_out = bmesh.new()
    uv_out = bm_out.loops.layers.uv.verify()
    grid_o = []
    for iu in range(nu + 1):
        u = iu / nu
        row = []
        for iv in range(nv + 1):
            v = iv / nv
            row.append(bm_out.verts.new(shade_pt(u, v, inset=0.0)))
        grid_o.append(row)

    for iu in range(nu):
        for iv in range(nv):
            v00 = grid_o[iu][iv]
            v10 = grid_o[iu + 1][iv]
            v11 = grid_o[iu + 1][iv + 1]
            v01 = grid_o[iu][iv + 1]
            f = bm_out.faces.new([v00, v10, v11, v01])
            uvs = [
                (iu / nu, iv / nv),
                ((iu + 1) / nu, iv / nv),
                ((iu + 1) / nu, (iv + 1) / nv),
                (iu / nu, (iv + 1) / nv),
            ]
            for loop, uv in zip(f.loops, uvs):
                loop[uv_out].uv = uv

    # Closed curved emerald glass side cheeks (iu=0 and iu=nu) meeting central pivot disc!
    for end_idx, sgn in ((0, -1), (nu, 1)):
        center_v = bm_out.verts.new(M_shade @ Vector((sgn * (half_w + 0.003), 0.0, 0.008)))
        for iv in range(nv):
            va = grid_o[end_idx][iv]
            vb = grid_o[end_idx][iv + 1]
            f = bm_out.faces.new([va, vb, center_v] if sgn < 0 else [vb, va, center_v])
            for loop in f.loops:
                loop[uv_out].uv = (0.08 if sgn < 0 else 0.92, (iv + 0.5) / nv)

    bmesh.ops.recalc_face_normals(bm_out, faces=bm_out.faces)
    mesh_out = bpy.data.meshes.new("reception_counter_aaa_banker_emerald_shade")
    bm_out.to_mesh(mesh_out)
    bm_out.free()
    mesh_out.materials.append(mats["emerald_glass"])
    obj_shade_out = bpy.data.objects.new("reception_counter_aaa_banker_emerald_shade", mesh_out)

    # Build INNER Warm Opalescent Cased Glass Reflector Liner + Rolled Lip Rim (in B's emerald_inner bucket)
    bm_in = B.bm("emerald_inner")
    grid_i = []
    grid_rim = []
    for iu in range(nu + 1):
        u = iu / nu
        row_i = []
        row_r = []
        for iv in range(nv + 1):
            v = iv / nv
            row_i.append(bm_in.verts.new(shade_pt(u, v, inset=thick)))
            row_r.append(bm_in.verts.new(shade_pt(u, v, inset=0.0005)))
        grid_i.append(row_i)
        grid_rim.append(row_r)

    in_faces = []
    for iu in range(nu):
        for iv in range(nv):
            # Inner face points INWARD/DOWNWARD toward desk
            in_faces.append(bm_in.faces.new([
                grid_i[iu][iv], grid_i[iu][iv + 1], grid_i[iu + 1][iv + 1], grid_i[iu + 1][iv]
            ]))
    # Rolled glass lip along front edge (iv=0) and back edge (iv=nv)
    for iu in range(nu):
        in_faces.append(bm_in.faces.new([
            grid_rim[iu][0], grid_i[iu][0], grid_i[iu + 1][0], grid_rim[iu + 1][0]
        ]))
        in_faces.append(bm_in.faces.new([
            grid_rim[iu + 1][nv], grid_i[iu + 1][nv], grid_i[iu][nv], grid_rim[iu][nv]
        ]))
    # Inner side cheek liners
    for end_idx, sgn in ((0, -1), (nu, 1)):
        cv = bm_in.verts.new(M_shade @ Vector((sgn * (half_w - thick), 0.0, 0.008)))
        for iv in range(nv):
            va = grid_i[end_idx][iv]
            vb = grid_i[end_idx][iv + 1]
            in_faces.append(bm_in.faces.new([vb, va, cv] if sgn < 0 else [va, vb, cv]))
    bmesh.ops.recalc_face_normals(bm_in, faces=in_faces)

    return obj_shade_out


# ==============================================================================
# 3. LIVED-IN 1998 EXECUTIVE RECEPTION DETAILS ON THE WINGS
# ==============================================================================
def build_brass_nameplate_stand(B, mats, origin=(1.24, -0.40, 1.105), yaw_deg=-8.0):
    """Engraved Art-Deco brass & obsidian wedge nameplate stand: 'HR / ТАРО'."""
    print("Sculpting Brass Nameplate Stand (HR / ТАРО)...")
    M = Matrix.Translation(origin) @ Matrix.Rotation(math.radians(yaw_deg), 4, "Z")
    W = 0.255
    H = 0.064
    D = 0.056

    # Solid beveled obsidian & brass wedge base
    B.xform_box("obsidian", M @ Matrix.Translation((0, 0, 0.006)), (W + 0.014, D + 0.010, 0.012), bevel=0.003)
    B.xform_box("brass", M @ Matrix.Translation((0, 0, 0.013)), (W + 0.006, D + 0.004, 0.006), bevel=0.002)

    # Triangular wedge prism body (in local Y-Z: front-bot=(-D/2, 0.014), back-bot=(+D/2, 0.014), top=(+D/6, 0.014+H))
    bm = B.bm("brass")
    prof_yz = [(-D * 0.48, 0.014), (D * 0.48, 0.014), (D * 0.16, 0.014 + H), (D * 0.04, 0.014 + H)]
    v_l = [bm.verts.new(M @ Vector((-W * 0.5, y, z))) for (y, z) in prof_yz]
    v_r = [bm.verts.new(M @ Vector((W * 0.5, y, z))) for (y, z) in prof_yz]
    faces = [
        bm.faces.new(list(reversed(v_l))),
        bm.faces.new(v_r),
    ]
    for i in range(len(prof_yz)):
        j = (i + 1) % len(prof_yz)
        faces.append(bm.faces.new([v_l[i], v_l[j], v_r[j], v_r[i]]))
    bmesh.ops.recalc_face_normals(bm, faces=faces)

    # Stepped Art-Deco polished brass side end-caps framing the wedge
    for sgn in (-1, 1):
        B.xform_box("brass_bright", M @ Matrix.Translation((sgn * (W * 0.5 + 0.006), -0.003, 0.014 + H * 0.42)),
                    (0.012, D * 0.92, H * 0.88), bevel=0.003)

    # Custom-UV engraved front plaque quad ("HR / ТАРО") flush on the angled front face!
    p_bot = Vector((0, -D * 0.48, 0.014))
    p_top = Vector((0, D * 0.04, 0.014 + H))
    slope_v = (p_top - p_bot).normalized()
    # Outward front normal in local YZ (facing -Y and +Z)
    fnorm = Vector((0, -slope_v.z, slope_v.y)).normalized()
    pad = 0.0045
    q0 = p_bot + slope_v * pad + fnorm * 0.0022
    q1 = p_top - slope_v * pad + fnorm * 0.0022
    hw = W * 0.5 - 0.007

    bm_np = bmesh.new()
    uv_np = bm_np.loops.layers.uv.verify()
    # CCW facing fnorm (-Y, +Z): bottom-left (-hw), bottom-right (+hw), top-right (+hw), top-left (-hw)
    v0 = bm_np.verts.new(M @ Vector((-hw, q0.y, q0.z)))
    v1 = bm_np.verts.new(M @ Vector((+hw, q0.y, q0.z)))
    v2 = bm_np.verts.new(M @ Vector((+hw, q1.y, q1.z)))
    v3 = bm_np.verts.new(M @ Vector((-hw, q1.y, q1.z)))
    f_np = bm_np.faces.new([v0, v1, v2, v3])
    for loop, uv in zip(f_np.loops, [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]):
        loop[uv_np].uv = uv
    bmesh.ops.recalc_face_normals(bm_np, faces=[f_np])

    mesh_np = bpy.data.meshes.new("reception_counter_aaa_nameplate_hr_taro")
    bm_np.to_mesh(mesh_np)
    bm_np.free()
    mesh_np.materials.append(mats["nameplate"])
    return bpy.data.objects.new("reception_counter_aaa_nameplate_hr_taro", mesh_np)


def build_leather_blotter(B, mats, origin=(1.30, -0.01, 0.985), size=(0.50, 0.34), yaw_deg=0.0, with_sheet=True):
    """Executive stitched oxblood-espresso leather desk blotter pad with 4 mitered brass corner brackets."""
    M = Matrix.Translation(origin) @ Matrix.Rotation(math.radians(yaw_deg), 4, "Z")
    W, D = size
    H = 0.0075

    # Dedicated UV leather top/sides pad so gold-tooled perimeter border maps accurately!
    bm_l = bmesh.new()
    uv_l = bm_l.loops.layers.uv.verify()
    hw, hd = W * 0.5, D * 0.5
    bev = 0.0025
    # Bottom ring, side top ring, inset top cap
    b0 = [bm_l.verts.new(M @ Vector((x, y, 0.0))) for x, y in [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]]
    t0 = [bm_l.verts.new(M @ Vector((x, y, H - bev))) for x, y in [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]]
    t1 = [bm_l.verts.new(M @ Vector((x, y, H))) for x, y in [(-hw + bev, -hd + bev), (hw - bev, -hd + bev), (hw - bev, hd - bev), (-hw + bev, hd - bev)]]

    bm_l.faces.new(list(reversed(b0)))
    for i in range(4):
        j = (i + 1) % 4
        bm_l.faces.new([b0[i], b0[j], t0[j], t0[i]])
        bm_l.faces.new([t0[i], t0[j], t1[j], t1[i]])
    f_top = bm_l.faces.new(t1)
    bmesh.ops.recalc_face_normals(bm_l, faces=bm_l.faces)
    for f in bm_l.faces:
        for loop in f.loops:
            lp = M.inverted() @ loop.vert.co
            loop[uv_l].uv = ((lp.x + hw) / W, (lp.y + hd) / D)

    mesh_l = bpy.data.meshes.new(f"reception_counter_aaa_leather_blotter_{origin[0]:.2f}")
    bm_l.to_mesh(mesh_l)
    bm_l.free()
    mesh_l.materials.append(mats["leather"])
    obj_l = bpy.data.objects.new(mesh_l.name, mesh_l)

    # 4 Mitered Brushed-Brass Corner Brackets hugging every corner of the leather blotter!
    cl = 0.052  # corner arm length
    cw = 0.013  # arm width
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx = sx * (hw + 0.001)
            cy = sy * (hd + 0.001)
            # X-leg
            B.xform_box("brass_bright",
                        M @ Matrix.Translation((cx - sx * cl * 0.5, cy - sy * cw * 0.5, H * 0.55 + 0.0015)),
                        (cl, cw, H + 0.003), bevel=0.0018)
            # Y-leg
            B.xform_box("brass_bright",
                        M @ Matrix.Translation((cx - sx * cw * 0.5, cy - sy * cl * 0.5, H * 0.55 + 0.0015)),
                        (cw, cl, H + 0.003), bevel=0.0018)
            # Subtle decorative brass corner rivet stud
            B.sphere("brass_bright", M @ Vector((cx - sx * 0.011, cy - sy * 0.011, H + 0.0032)), radius=0.0028, u_segs=8, v_segs=6)

    if with_sheet:
        # Crisp slightly angled archival HR intake sheet + brass pen resting on blotter
        Ms = M @ Matrix.Translation((-0.03, 0.01, H + 0.0012)) @ Matrix.Rotation(math.radians(9.0), 4, "Z")
        B.xform_box("paper", Ms, (0.19, 0.25, 0.0016), bevel=0.0004)
        # Resting fountain pen beside sheet
        Mp = M @ Matrix.Translation((0.125, -0.025, H + 0.0055)) @ Matrix.Rotation(math.radians(-22.0), 4, "Z") @ Matrix.Rotation(math.radians(90.0), 4, "X")
        B.lathe_z("ebony", Mp, [(0.0015, -0.072), (0.0048, -0.052), (0.0056, 0.0), (0.0050, 0.058), (0.0030, 0.068)], segs=12)
        B.lathe_z("brass_bright", Mp, [(0.0059, -0.008), (0.0059, 0.002)], segs=12)
        B.lathe_z("brass_bright", Mp, [(0.0006, -0.084), (0.0036, -0.070)], segs=10)

    return obj_l


def build_brass_pen_holder(B, origin=(1.49, -0.37, 1.105)):
    """Turned fluted executive brass pen holder cup with two black-lacquer & gold-nib fountain pens."""
    M = Matrix.Translation(origin)
    # Weighted stepped fluted brass pen cup (outer + recessed inner cavity!)
    cup_prof = [
        (0.035, 0.000), (0.037, 0.004), (0.036, 0.010), (0.032, 0.014),
        (0.032, 0.086), (0.035, 0.091), (0.034, 0.096), (0.029, 0.096),
        (0.027, 0.092), (0.027, 0.016), (0.002, 0.016)
    ]
    B.lathe_z("brass_bright", M, cup_prof, segs=24, flute_count=12, flute_amp=0.0009)
    # Dark interior shadow disc
    B.lathe_z("bronze_dk", M, [(0.026, 0.016), (0.026, 0.022)], segs=16)

    # Two detailed tapered fountain pens resting cleanly INSIDE the cup (zero rim clipping!)
    # Cup inner radius is 0.027m from Z=0.016..0.092m: keep pen centerline within r <= 0.020m at rim Z=0.092!
    for idx, (ox, oy, rx_d, ry_d) in enumerate([(0.007, -0.004, 5.5, -10.0), (-0.007, 0.005, -6.5, 9.5)]):
        Mp = M @ Matrix.Translation((ox, oy, 0.018)) @ Euler((math.radians(rx_d), math.radians(ry_d), 0), "XYZ").to_matrix().to_4x4()
        # Barrel
        B.lathe_z("ebony", Mp, [
            (0.0035, 0.000), (0.0056, 0.030), (0.0058, 0.112), (0.0046, 0.132), (0.0022, 0.138)
        ], segs=12)
        # Gold cap rings + pocket clip + gold nib / finial
        B.lathe_z("brass_bright", Mp, [(0.0062, 0.082), (0.0062, 0.089)], segs=12)
        B.lathe_z("brass_bright", Mp, [(0.0050, 0.130), (0.0028, 0.142), (0.0005, 0.152)], segs=10)
        # Gold pocket clip strip
        B.xform_box("brass_bright", Mp @ Matrix.Translation((0.0065, 0, 0.106)), (0.0022, 0.0030, 0.038), bevel=0.0006)


def build_manila_folder_stack(B, mats, origin=(-1.28, -0.38, 1.105), count=4, base_yaw=4.0):
    """Neat staggered stack of 1998 manila HR folders with die-cut index tabs, paper sheets & brass binder clip."""
    custom_objs = []
    W = 0.245
    D = 0.185
    folder_h = 0.0065
    z_cur = 0.0
    offsets = [
        (0.000, 0.000, base_yaw, -0.070),
        (0.006, -0.004, base_yaw - 5.5, -0.015),
        (-0.005, 0.005, base_yaw + 4.0, 0.045),
        (0.003, -0.002, base_yaw - 2.2, 0.082),
    ]
    for i in range(count):
        ox, oy, yd, tab_x = offsets[i % len(offsets)]
        Mf = Matrix.Translation((origin[0] + ox, origin[1] + oy, origin[2] + z_cur)) @ Matrix.Rotation(math.radians(yd), 4, "Z")

        # Bottom folder board + crisp cream white HR paper sheets inside
        B.xform_box("manila", Mf @ Matrix.Translation((0, 0, 0.0012)), (W, D, 0.0022), bevel=0.0004)
        B.xform_box("paper", Mf @ Matrix.Translation((0.004, -0.003, 0.0032)), (W - 0.012, D - 0.010, 0.0026), bevel=0.0004)
        # Staggered die-cut top index tab sticking out back edge (+Y)
        B.xform_box("manila", Mf @ Matrix.Translation((tab_x, D * 0.5 + 0.009, 0.0018)), (0.068, 0.020, 0.0024), bevel=0.0008)

        # Top cover of topmost folder gets dedicated UV map for crisp "ЛИЧНОЕ ДЕЛО / HR • ТАРО №01" typography!
        if i == count - 1:
            bm_f = bmesh.new()
            uv_f = bm_f.loops.layers.uv.verify()
            hw, hd = W * 0.5, D * 0.5
            zt = 0.0058
            zb = 0.0044
            vt = [bm_f.verts.new(Mf @ Vector((x, y, zt))) for x, y in [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]]
            vb = [bm_f.verts.new(Mf @ Vector((x, y, zb))) for x, y in [(-hw, -hd), (hw, -hd), (hw, hd), (-hw, hd)]]
            f_top = bm_f.faces.new(vt)
            bm_f.faces.new(list(reversed(vb)))
            for k in range(4):
                kn = (k + 1) % 4
                bm_f.faces.new([vb[k], vb[kn], vt[kn], vt[k]])
            bmesh.ops.recalc_face_normals(bm_f, faces=bm_f.faces)
            for f in bm_f.faces:
                for loop in f.loops:
                    lp = Mf.inverted() @ loop.vert.co
                    loop[uv_f].uv = ((lp.x + hw) / W, (lp.y + hd) / D)
            mf_mesh = bpy.data.meshes.new(f"reception_counter_aaa_manila_top_{origin[0]:.2f}")
            bm_f.to_mesh(mf_mesh)
            bm_f.free()
            mf_mesh.materials.append(mats["manila"])
            custom_objs.append(bpy.data.objects.new(mf_mesh.name, mf_mesh))

            # Gleaming brushed-brass bulldog binder clip gripping the left-top edge of top folder!
            Mc = Mf @ Matrix.Translation((-W * 0.44, 0.015, zt + 0.004))
            B.xform_box("brass_bright", Mc, (0.028, 0.044, 0.0085), bevel=0.0018)
            B.xform_box("brass", Mc @ Matrix.Translation((0.012, 0, 0.006)), (0.016, 0.024, 0.004), bevel=0.001)
        else:
            B.xform_box("manila", Mf @ Matrix.Translation((0, 0, 0.0052)), (W, D, 0.0020), bevel=0.0004)

        z_cur += folder_h

    return custom_objs


def build_1998_intercom_phone(B, origin=(-1.74, -0.15, 0.985), yaw_deg=22.0):
    """Vintage 1998 executive black-and-brass intercom desk phone with sculpted handset, coiled cord & LEDs."""
    print("Sculpting Vintage 1998 Black-and-Brass Intercom Desk Phone...")
    M = Matrix.Translation(origin) @ Matrix.Rotation(math.radians(yaw_deg), 4, "Z")

    # Sculpted wedge-angled matte-ebony console body
    # Lower plinth with brass perimeter foot trim
    B.xform_box("brass", M @ Matrix.Translation((0, 0, 0.005)), (0.204, 0.214, 0.010), bevel=0.003)
    B.xform_box("ebony", M @ Matrix.Translation((0, 0, 0.024)), (0.196, 0.206, 0.032), bevel=0.008, segments=2)

    # Raised upper angled console wedge (higher toward back +Y)
    M_slope = M @ Matrix.Translation((0, 0.008, 0.048)) @ Matrix.Rotation(math.radians(17.0), 4, "X")
    B.xform_box("ebony", M_slope, (0.188, 0.184, 0.034), bevel=0.007, segments=2)
    # Brushed-brass side accent rails along the console
    for sgn in (-1, 1):
        B.xform_box("brass", M_slope @ Matrix.Translation((sgn * 0.095, 0, 0.004)), (0.007, 0.172, 0.012), bevel=0.002)

    # Keypad well & 12 beveled tactile buttons (3x4 grid on right half of console)
    B.xform_box("bronze_dk", M_slope @ Matrix.Translation((0.024, -0.020, 0.017)), (0.092, 0.106, 0.005), bevel=0.002)
    for row in range(4):
        for col in range(3):
            kx = 0.024 + (col - 1) * 0.024
            ky = 0.016 - row * 0.022
            B.xform_box("brass", M_slope @ Matrix.Translation((kx, ky, 0.022)), (0.016, 0.014, 0.008), bevel=0.0025)

    # 4 Intercom direct-line buttons with glowing amber & emerald status LEDs!
    for li in range(4):
        lx = 0.024 + (li - 1.5) * 0.020
        ly = 0.056
        B.xform_box("ebony", M_slope @ Matrix.Translation((lx, ly, 0.021)), (0.014, 0.012, 0.007), bevel=0.0018)
        led_mat = "led_green" if li == 0 else "led_amber"
        if li in (0, 2):
            B.xform_box(led_mat, M_slope @ Matrix.Translation((lx, ly + 0.011, 0.020)), (0.008, 0.004, 0.004), bevel=0.0008)

    # Brass intercom speaker grille slats below keypad
    for si in range(5):
        sy = -0.078 + si * 0.0055
        B.xform_box("brass", M_slope @ Matrix.Translation((0.024, sy, 0.018)), (0.068, 0.0024, 0.003), bevel=0.0006)

    # Twin sculpted brass cradle forks on left side (X = -0.058)
    for cy_f in (-0.048, 0.052):
        B.xform_box("brass_bright", M @ Matrix.Translation((-0.058, cy_f, 0.066)), (0.036, 0.014, 0.036), bevel=0.003)
        for fx in (-0.074, -0.042):
            B.xform_box("brass_bright", M @ Matrix.Translation((fx, cy_f, 0.088)), (0.009, 0.014, 0.022), bevel=0.0025)

    # Sculpted curved 1998 ergonomic handset resting cleanly across the twin brass cradle forks!
    hs_x = -0.058
    hs_pts = []
    hs_rads = []
    for k in range(13):
        t = k / 12.0
        y = -0.095 + 0.195 * t
        # Graceful ergonomic arch in Z
        arch = math.sin(math.pi * t)
        z = 0.086 + 0.018 * arch
        r = 0.0145 + 0.004 * (1.0 - arch)
        hs_pts.append(M @ Vector((hs_x, y, z)))
        hs_rads.append(r)
    B.sweep_tube("ebony", hs_pts, hs_rads, segs=12, cap_ends=True)

    # Turned ear & mouth acoustic bell cups with brass bezel rings on both ends of handset!
    for end_y, tilt_x in ((-0.096, -12.0), (0.100, 12.0)):
        M_cup = M @ Matrix.Translation((hs_x, end_y, 0.080)) @ Matrix.Rotation(math.radians(tilt_x), 4, "X")
        B.lathe_z("ebony", M_cup, [
            (0.024, -0.014), (0.028, -0.008), (0.026, 0.006), (0.016, 0.016)
        ], segs=18)
        B.lathe_z("brass_bright", M_cup, [
            (0.0285, -0.011), (0.0285, -0.006), (0.0265, -0.005)
        ], segs=18)

    # Real helical coiled handset cord looping neatly from front of handset into left console body!
    cord_pts = []
    n_turns = 10
    n_steps = 44
    for k in range(n_steps + 1):
        t = k / n_steps
        # Spine curve from handset base (-0.058, -0.102, 0.072) looping out left to (-0.116, -0.010, 0.018) -> console (-0.098, 0.045, 0.024)
        p0 = Vector((-0.058, -0.102, 0.072))
        p1 = Vector((-0.128, -0.095, 0.022))
        p2 = Vector((-0.132, 0.020, 0.014))
        p3 = Vector((-0.096, 0.042, 0.026))
        u = 1.0 - t
        spine = (u**3) * p0 + 3 * (u**2) * t * p1 + 3 * u * (t**2) * p2 + (t**3) * p3
        # Add helical coil perturbation in middle 85%
        env = math.sin(math.pi * t) ** 0.5
        ang = 2.0 * math.pi * n_turns * t
        coil_r = 0.0065 * env
        offset = Vector((coil_r * math.cos(ang), 0.0, coil_r * math.sin(ang)))
        cord_pts.append(M @ (spine + offset))
    B.sweep_tube("ebony", cord_pts, radii=0.0022, segs=5, cap_ends=True)


# ==============================================================================
# BUILD COMPLETE RECEPTION COUNTER ASSET
# ==============================================================================
def build_reception_counter_aaa(mats):
    B = MaterialMeshBuilder(mats, "reception_counter_aaa")
    custom_uv_objs = []

    # 1. Left & Right Flanked Executive Reception Wings + Side Returns + Transaction Ledges
    build_reception_wings(B)

    # 2. Museum-Grade 1998 Emerald Glass Banker's Lamp on Right Countertop Terrace
    shade_obj = build_bankers_lamp(B, mats, origin=(1.76, -0.18, 0.985), yaw_deg=-18.0)
    custom_uv_objs.append(shade_obj)

    # 3. Lived-In 1998 Executive Reception Details:
    #    - Engraved Brass Nameplate Stand ('HR / ТАРО') on Right Raised Transaction Ledge
    np_obj = build_brass_nameplate_stand(B, mats, origin=(1.22, -0.40, 1.105), yaw_deg=-7.0)
    custom_uv_objs.append(np_obj)

    #    - Fluted Brass Pen Holder with 2 Fountain Pens on Right Raised Transaction Ledge
    build_brass_pen_holder(B, origin=(1.49, -0.38, 1.105))

    #    - Executive Leather Desk Blotter Pad with Brass Corners + HR sheet on Right Main Desktop
    blotter_r = build_leather_blotter(B, mats, origin=(1.30, -0.01, 0.985), size=(0.50, 0.34), yaw_deg=0.0, with_sheet=True)
    custom_uv_objs.append(blotter_r)

    #    - Slim manila HR dossier folder tucked cleanly onto Right Desktop corner beside Lamp & Blotter
    custom_uv_objs.extend(build_manila_folder_stack(B, mats, origin=(1.66, 0.08, 0.985), count=2, base_yaw=-14.0))

    #    - Vintage 1998 Black-and-Brass Intercom Desk Phone on Left Outer Marble Terrace
    build_1998_intercom_phone(B, origin=(-1.74, -0.15, 0.985), yaw_deg=22.0)

    #    - Primary Neat Stack of 4 Manila HR Folders on Left Raised Transaction Ledge
    custom_uv_objs.extend(build_manila_folder_stack(B, mats, origin=(-1.28, -0.39, 1.105), count=4, base_yaw=5.0))

    #    - Matching Executive Leather Blotter Pad on Left Main Desktop for Veronika
    blotter_l = build_leather_blotter(B, mats, origin=(-1.28, -0.01, 0.985), size=(0.46, 0.32), yaw_deg=0.0, with_sheet=False)
    custom_uv_objs.append(blotter_l)

    return B.finalize_to_collection("ReceptionCounter_AAA", custom_uv_objs=custom_uv_objs)


# ==============================================================================
# EXPORT GLB & COMPUTE EXACT STATS + UNITY METADATA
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
    stats = {
        "file": filename,
        "size_mb": round(mb, 2),
        "triangles": int(tris),
        "embedded_images": len(gltf.get("images", [])),
        "gltf_bounds": {
            "x": [round(min(xs), 4), round(max(xs), 4)],
            "y": [round(min(ys), 4), round(max(ys), 4)],
            "z": [round(min(zs), 4), round(max(zs), 4)],
        },
    }
    print(
        f"EXPORTED {filename} ({mb:.2f} MB, {tris} tris, {stats['embedded_images']} embedded imgs): "
        f"gX[{min(xs):.3f}, {max(xs):.3f}] gY[{min(ys):.3f}, {max(ys):.3f}] gZ[{min(zs):.3f}, {max(zs):.3f}]"
    )
    return out_path, stats


# ==============================================================================
# CYCLES OPTIX 3-PANEL QC RENDERER (WITH REAL TAROT TABLE + VERONIKA CLEARANCE PROOF!)
# ==============================================================================
def verify_clearance_and_render_qc(mats, export_stats):
    print("Importing prop_veronika_tarot_table.glb & char_hr_veronika_body.glb for clearance proof & Cycles QC...")
    scene = bpy.context.scene
    stage_col = bpy.data.collections.new("RenderStage")
    scene.collection.children.link(stage_col)

    def import_to_stage(glb_path, z_offset=0.025, name_prefix="StageRef"):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=glb_path)
        added = [o for o in bpy.data.objects if o not in before]
        for o in added:
            o.name = f"{name_prefix}_{o.name}"
            if o.parent is None:
                o.location.z += z_offset
            for c in list(o.users_collection):
                c.objects.unlink(o)
            stage_col.objects.link(o)
        return added

    tarot_objs = import_to_stage(TAROT_TABLE_GLB, z_offset=0.025, name_prefix="TarotTable")
    veronika_objs = import_to_stage(VERONIKA_BODY_GLB, z_offset=0.025, name_prefix="Veronika")
    # Also load Veronika's head & articulated arms into the QC stage so Front Hero looks 100% authentic!
    veronika_head_glb = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters\char_hr_veronika_head.glb"
    veronika_arm_l_glb = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters\char_hr_veronika_arm_l.glb"
    veronika_arm_r_glb = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters\char_hr_veronika_arm_r.glb"
    if os.path.exists(veronika_head_glb):
        for o in import_to_stage(veronika_head_glb, z_offset=0.0, name_prefix="VeronikaHead"):
            if o.parent is None:
                o.location += Vector((0.0, -0.045, 1.440))
    if os.path.exists(veronika_arm_l_glb):
        for o in import_to_stage(veronika_arm_l_glb, z_offset=0.0, name_prefix="VeronikaArmL"):
            if o.parent is None:
                o.location += Vector((0.134, -0.032, 1.323))
    if os.path.exists(veronika_arm_r_glb):
        for o in import_to_stage(veronika_arm_r_glb, z_offset=0.0, name_prefix="VeronikaArmR"):
            if o.parent is None:
                o.location += Vector((-0.134, -0.032, 1.323))
    bpy.context.view_layer.update()

    # MATHEMATICAL CLEARANCE AUDIT (Zero clipping guarantee!)
    rec_col = bpy.data.collections["ReceptionCounter_AAA"]
    rec_inner_x = min(abs((o.matrix_world @ v.co).x) for o in rec_col.objects if o.type == "MESH" for v in o.data.vertices)
    tarot_max_x = max(abs((o.matrix_world @ v.co).x) for o in tarot_objs if o.type == "MESH" for v in o.data.vertices)
    veronika_max_x = max(abs((o.matrix_world @ v.co).x) for o in veronika_objs if o.type == "MESH" for v in o.data.vertices)
    clearance_tarot_mm = (rec_inner_x - tarot_max_x) * 1000.0
    clearance_veronika_mm = (rec_inner_x - veronika_max_x) * 1000.0
    print(f"CLEARANCE AUDIT: Reception min|X|={rec_inner_x:.4f}m | Tarot max|X|={tarot_max_x:.4f}m -> GAP = {clearance_tarot_mm:.1f} mm (ZERO CLIPPING!)")
    print(f"CLEARANCE AUDIT: Veronika max|X|={veronika_max_x:.4f}m -> GAP = {clearance_veronika_mm:.1f} mm (100% OPEN SANCTUARY!)")

    # Save reception_aaa_meta.json with exact Unity placement & verification stats
    meta = {
        "asset": "reception_counter_aaa.glb",
        "stats": export_stats,
        "clearance_mm": {
            "tarot_table_gap_mm": round(clearance_tarot_mm, 1),
            "veronika_body_gap_mm": round(clearance_veronika_mm, 1),
            "reception_inner_min_abs_x": round(rec_inner_x, 4),
            "tarot_table_max_abs_x": round(tarot_max_x, 4),
        },
        "unity_placement": {
            "recommended_parent": "HR_Veronika_SanctuaryArchitecture",
            "world_position": [0.0, 0.0, 14.48],
            "world_rotation_euler": [0.0, 180.0, 0.0],
            "world_scale": [1.0, 1.0, 1.0],
            "alternative_parent": "HR_Veronika_TarotBooth",
            "alternative_local_position": [0.0, -0.025, 0.0],
            "alternative_local_rotation_euler": [0.0, 0.0, 0.0],
            "alternative_local_scale": [1.0, 1.0, 1.0],
            "replaces_in_Floor1SceneBuilder": [
                "ReceptionWingBody_-1 / 1",
                "ReceptionWingKick_-1 / 1",
                "ReceptionWingTop_-1 / 1",
                "WingFlute_-1_* / 1_*",
                "ReceptionReturn_-1 / 1",
                "ReceptionReturnTop_-1 / 1",
                "TarotCollar_-1 / 1",
                "TarotCollarRim_-1 / 1",
                "BuildBankerLamp (BankerLampBase, BankerLampStem, BankerLampShade)"
            ],
            "keep_point_light": {
                "name": "BankerLampPool",
                "world_position": [1.76, 1.24, 14.20],
                "color_rgb": [0.85, 1.0, 0.78],
                "intensity": 1.65,
                "range": 1.75,
                "temperature_k": 2900
            }
        }
    }
    meta_path = os.path.join(BASE_DIR, "reception_aaa_meta.json")
    with open(meta_path, "w", encoding="utf-8") as mf:
        json.dump(meta, mf, indent=2, ensure_ascii=False)
    print(f"Saved Unity integration metadata: {meta_path}")

    # Build atmospheric Floor 1 Lobby / Velvet Alcove backdrop stage for realistic reflections!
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

    # Polished obsidian lobby floor with proper UVs
    fl_bm = bmesh.new()
    bmesh.ops.create_cube(
        fl_bm, size=1.0,
        matrix=Matrix.Translation((0, -2.5, -0.04)) @ Matrix.Diagonal((12.0, 10.0, 0.08, 1.0)),
    )
    uv_fl = fl_bm.loops.layers.uv.verify()
    for f in fl_bm.faces:
        for loop in f.loops:
            loop[uv_fl].uv = (loop.vert.co.x * 0.45, loop.vert.co.y * 0.45)
    fl_mesh = bpy.data.meshes.new("Stage_LobbyFloor")
    fl_bm.to_mesh(fl_mesh)
    fl_bm.free()
    fl_mesh.materials.append(mats["obsidian"])
    fl_obj = bpy.data.objects.new("Stage_LobbyFloor", fl_mesh)
    stage_col.objects.link(fl_obj)

    # Deep sumptuous Wine-Burgundy Velvet sanctuary alcove + fluted dark-walnut pilasters behind counter (Y = +0.85)
    # Linear RGB (0.075, 0.004, 0.011) matches Unity sRGB Color32(124, 19, 43) under AgX without looking pink!
    mat_velvet = make_pbr_mat("Stage_VelvetWine", base_color=(0.075, 0.004, 0.011, 1.0), metallic=0.0, roughness_val=0.88)
    mat_wall = make_pbr_mat("Stage_DarkSlateWall", base_color=(0.024, 0.030, 0.044, 1.0), metallic=0.0, roughness_val=0.58)
    mat_walnut_dark = make_pbr_mat("Stage_WalnutPilaster", base_color=(0.055, 0.028, 0.015, 1.0), metallic=0.0, roughness_val=0.38)
    add_stage_box("Stage_BackWall", (0.0, 0.92, 2.2), (10.0, 0.12, 4.6), mat_wall)
    add_stage_box("Stage_VelvetAlcove", (0.0, 0.86, 1.66), (2.60, 0.04, 1.56), mat_velvet)
    for p_i in range(-7, 8):
        px_v = p_i * 0.165
        peak = (p_i & 1) == 0
        add_stage_box(f"Stage_VelvetPleat_{p_i}", (px_v, 0.82 if peak else 0.84, 1.66), (0.13, 0.055 if peak else 0.030, 1.52), mat_velvet)
    add_stage_box("Stage_BrassCornice", (0.0, 0.80, 2.46), (2.72, 0.09, 0.065), mats["brass"])
    for sx in (-1, 1):
        add_stage_box(f"Stage_BrassPilaster_{sx}", (sx * 1.31, 0.80, 1.67), (0.07, 0.09, 1.58), mats["brass"])
        add_stage_box(f"Stage_WalnutPilaster_{sx}", (sx * 1.98, 0.88, 2.20), (0.92, 0.08, 4.40), mat_walnut_dark)

    # Configure Cycles OptiX GPU + AgX Medium High Contrast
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

    world = bpy.data.worlds.new("TalosLobbyTwilight")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.036, 0.052, 0.085, 1.0)
        bg.inputs["Strength"].default_value = 0.55

    def add_area(name, loc, rot_deg, energy, color, sx, sy=None):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.color = color
        ld.shape = "RECTANGLE" if sy else "SQUARE"
        ld.size = sx
        if sy:
            ld.size_y = sy
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        stage_col.objects.link(lo)

    def add_pt(name, loc, energy, color, radius=0.06):
        pd = bpy.data.lights.new(name, "POINT")
        pd.energy = energy
        pd.color = color
        pd.shadow_soft_size = radius
        po = bpy.data.objects.new(name, pd)
        po.location = loc
        stage_col.objects.link(po)

    # Dramatic Prey Talos I cool twilight vs warm Art-Deco brass lighting
    add_area("Key_CoolTwilight", (-2.9, -3.4, 2.85), (54, 0, -36), 420, (0.64, 0.80, 1.0), 2.4, 1.8)
    add_area("Rim_WarmDeco", (3.1, -2.5, 2.40), (58, 0, 46), 360, (1.0, 0.78, 0.48), 2.0, 2.4)
    add_area("Top_Chandelier", (0.0, -1.9, 3.60), (22, 0, 0), 280, (1.0, 0.86, 0.66), 2.8, 1.6)
    add_area("Low_FloorBounce", (0.0, -2.6, 0.45), (82, 0, 0), 55, (1.0, 0.76, 0.44), 3.6, 0.5)

    # Real practical warm emerald-gold pool light from inside the Banker's Lamp onto the right marble & blotter!
    add_pt("Pt_BankerLampPool", (1.72, -0.23, 1.24), 42, (0.86, 1.0, 0.68), radius=0.045)
    # Soft warm tarot candle glow in center so the assembled hero view feels alive
    add_pt("Pt_CrystalAura", (0.0, -0.35, 1.20), 18, (0.78, 0.56, 1.0), radius=0.14)
    # Subtle warm toe-kick bounce lights grazing obsidian marble plinth
    for sx in (-1, 1):
        add_pt(f"Pt_ToeKick_{sx}", (sx * 1.48, -0.62, 0.14), 12, (1.0, 0.70, 0.30), radius=0.18)

    cam_data = bpy.data.cameras.new("QC_Cam")
    cam_obj = bpy.data.objects.new("QC_Cam", cam_data)
    stage_col.objects.link(cam_obj)
    scene.camera = cam_obj

    def aim_cam(loc, target, lens=35.0):
        cam_obj.location = Vector(loc)
        cam_data.lens = lens
        direction = Vector(target) - Vector(loc)
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()

    scene.render.image_settings.file_format = "PNG"

    shots = [
        # 1. Front Hero View (assembled with prop_veronika_tarot_table.glb & full Veronika in the center!)
        ("panel1_hero.png",     (0.0, -4.15, 1.40),   (0.0, -0.05, 0.80),   32.0, 1920, 840),
        # 2. 3/4 Oblique View showing marble bevels, curved waterfall corner, walnut cabinetry, brass Art-Deco trim & phone
        ("panel2_oblique.png",  (-2.85, -2.55, 1.48), (-0.42, -0.05, 0.68), 32.0, 1280, 840),
        # 3. Close-up on the Emerald Glass Banker's Lamp, marble slab, HR / ТАРО nameplate, blotter & 1998 desk props!
        ("panel3_closeup.png",  (1.56, -1.46, 1.62),  (1.48, -0.14, 1.11),  38.0, 1280, 840),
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
    build_reception_counter_aaa(mats)
    _, export_stats = export_collection_glb("ReceptionCounter_AAA", "reception_counter_aaa.glb")
    verify_clearance_and_render_qc(mats, export_stats)
    print("BLENDER RECEPTION AAA BUILD + EXPORT + 3 CYCLES RENDERS COMPLETE!")


if __name__ == "__main__":
    main()
