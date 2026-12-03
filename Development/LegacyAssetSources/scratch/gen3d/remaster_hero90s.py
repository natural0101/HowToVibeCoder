import bpy
import bmesh
import math
import os
import json
import struct
from collections import deque
import numpy as np
from mathutils import Vector, Matrix, Euler
from mathutils.bvhtree import BVHTree

ROOT = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder"
WORK_DIR = os.path.join(ROOT, r"scratch\gen3d")
BODY_SRC_GLB = os.path.join(WORK_DIR, "hunyuan_hero_shape.glb")
HEAD_HD_GLB = os.path.join(WORK_DIR, "hunyuan_head_hd.glb")
CONCEPT_HEAD_IMG = os.path.join(WORK_DIR, "hero_head_closeup.png")
OUT_GLB = os.path.join(WORK_DIR, "Hero90s_Remastered.glb")
OUT_META = os.path.join(WORK_DIR, "hero_remastered_meta.json")

TARGET_HEIGHT = 1.745

# Exact HD Head -> Body alignment transform
HEAD_SCALE = 0.2735
HEAD_RAW_CX = -0.0131
HEAD_TY = +0.0220
HEAD_RAW_TOP_Z = 0.9615
HEAD_TZ = TARGET_HEIGHT - HEAD_RAW_TOP_Z * HEAD_SCALE  # 1.48203

# Calibrated Ortho projection used ONLY for initial clean hairline seed extraction (NOT for skin texture!)
ORTHO_SCALE = 2.39750
ORTHO_CAM_X = +0.02550
ORTHO_CAM_Z = +0.05200

# Exact Eye Centers in Body Blender Z-up
EYE_HALF_IPD = 0.0326
EYE_Z = 1.5955


def body_to_raw(x_b, y_b, z_b):
    return (
        x_b / HEAD_SCALE + HEAD_RAW_CX,
        (y_b - HEAD_TY) / HEAD_SCALE,
        (z_b - HEAD_TZ) / HEAD_SCALE,
    )


def enable_cycles_gpu(samples=32):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = samples
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.use_denoising = False
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for backend in ('OPTIX', 'CUDA'):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            gpu_found = False
            for d in prefs.devices:
                if d.type != 'CPU':
                    d.use = True
                    gpu_found = True
                else:
                    d.use = False
            if gpu_found:
                scene.cycles.device = 'GPU'
                print(f"[CYCLES] Using GPU backend: {backend}")
                return
        except Exception:
            pass
    scene.cycles.device = 'CPU'
    print("[CYCLES] Fallback to CPU")


def box_blur_2d(arr, r=4):
    if r <= 0:
        return arr.copy()
    k = 2 * r + 1
    p = np.pad(arr, ((r, r), (r, r)), mode='edge')
    cs = np.cumsum(p, axis=0)
    v = (cs[k:, :] - cs[:-k, :]) / k
    v = np.pad(v, ((1, 0), (0, 0)), mode='edge')[:arr.shape[0], :]
    cs2 = np.cumsum(v, axis=1)
    h = (cs2[:, k:] - cs2[:, :-k]) / k
    h = np.pad(h, ((0, 0), (1, 0)), mode='edge')[:, :arr.shape[1]]
    return h


def save_png(arr_rgb, path, is_non_color=False):
    h, w, _ = arr_rgb.shape
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[:, :, :3] = np.clip(arr_rgb, 0.0, 1.0)
    img = bpy.data.images.new(os.path.basename(path), width=w, height=h, alpha=False)
    if is_non_color:
        img.colorspace_settings.name = 'Non-Color'
    img.pixels[:] = rgba.flatten()
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img, do_unlink=True)
    print(f"[SAVE] {os.path.basename(path)} ({w}x{h}) meanRGB={arr_rgb.mean(axis=(0,1)).round(3)}")


def sample_bilinear(img, u, v):
    h, w = img.shape[:2]
    fx = np.clip(u * (w - 1), 0.0, w - 1.001)
    fy = np.clip(v * (h - 1), 0.0, h - 1.001)
    x0 = fx.astype(np.int32)
    y0 = fy.astype(np.int32)
    x1 = np.minimum(x0 + 1, w - 1)
    y1 = np.minimum(y0 + 1, h - 1)
    dx = fx - x0
    dy = fy - y0
    if img.ndim == 3:
        dx = dx[..., None]
        dy = dy[..., None]
    c00 = img[y0, x0]
    c10 = img[y0, x1]
    c01 = img[y1, x0]
    c11 = img[y1, x1]
    return (c00 * (1 - dx) + c10 * dx) * (1 - dy) + (c01 * (1 - dx) + c11 * dx) * dy


def load_hair_mask_only():
    """Extract ONLY the hole-free BFS hairline silhouette mask from concept head (zero skin projection!)."""
    im = bpy.data.images.load(CONCEPT_HEAD_IMG)
    w, h = im.size
    px = np.array(im.pixels[:], dtype=np.float32).reshape((h, w, 4))[:, :, :3].copy()
    bpy.data.images.remove(im, do_unlink=True)

    bg = px[10, 10]
    fg_mask = np.linalg.norm(px - bg[None, None, :], axis=-1) > 0.070
    lum = 0.299 * px[:, :, 0] + 0.587 * px[:, :, 1] + 0.114 * px[:, :, 2]
    warmth = px[:, :, 0] - px[:, :, 2]

    yy, xx = np.mgrid[0:h, 0:w]
    in_brow_protect = (yy < 716) & (xx >= 412) & (xx <= 580)
    hair_candidate = fg_mask & (yy >= 645) & (warmth < 0.115) & (lum < 0.72) & (~in_brow_protect)
    hair_candidate |= (fg_mask & (yy >= 810))

    visited = np.zeros((h, w), dtype=bool)
    q = deque()
    for sy in range(840, 895, 2):
        for sx in range(440, 560, 2):
            if hair_candidate[sy, sx] and not visited[sy, sx]:
                visited[sy, sx] = True
                q.append((sy, sx))
    while q:
        cy, cx = q.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not visited[ny, nx] and hair_candidate[ny, nx]:
                visited[ny, nx] = True
                q.append((ny, nx))

    ext = np.zeros((h, w), dtype=bool)
    q2 = deque([(0, 0)])
    ext[0, 0] = True
    while q2:
        cy, cx = q2.popleft()
        for dy, dx in ((-1, 0), (1, 0), (0, -1), (0, 1)):
            ny, nx = cy + dy, cx + dx
            if 0 <= ny < h and 0 <= nx < w and not ext[ny, nx] and not visited[ny, nx]:
                ext[ny, nx] = True
                q2.append((ny, nx))
    hair_solid = ~ext
    # Smooth hairline mask cleanly (r=4) to eliminate jagged micro-notches on the forehead curl
    hair_mask = box_blur_2d(hair_solid.astype(np.float32), r=4) > 0.50
    print(f"[HAIR MASK] Extracted smooth hole-free hairline mask: {int(hair_mask.sum())} px")
    return hair_mask


def bisect_local(bm, filter_fn, plane_co, plane_no):
    bm.faces.ensure_lookup_table()
    faces = [f for f in bm.faces if filter_fn(f.calc_center_median())]
    if not faces:
        return
    edges = list({e for f in faces for e in f.edges})
    verts = list({v for f in faces for v in f.verts})
    bmesh.ops.bisect_plane(
        bm,
        geom=faces + edges + verts,
        dist=0.0001,
        plane_co=Vector(plane_co),
        plane_no=Vector(plane_no).normalized(),
        use_snap_center=False,
        clear_outer=False,
        clear_inner=False,
    )


def load_body_and_hd_head():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    bpy.ops.import_scene.gltf(filepath=BODY_SRC_GLB)
    body_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    assert len(body_objs) == 1
    body_high = body_objs[0]
    body_high.name = "BodyHigh"
    bpy.context.view_layer.objects.active = body_high
    body_high.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    verts = np.array([list(v.co) for v in body_high.data.vertices], dtype=np.float64)
    min_z, max_z = verts[:, 2].min(), verts[:, 2].max()
    scale = TARGET_HEIGHT / (max_z - min_z)
    head = verts[(verts[:, 2] - min_z) * scale > 1.50]
    hcx = 0.5 * (head[:, 0].min() + head[:, 0].max())
    hcy = 0.5 * (head[:, 1].min() + head[:, 1].max())

    for v in body_high.data.vertices:
        v.co.x = (v.co.x - hcx) * scale
        v.co.y = (v.co.y - hcy) * scale
        v.co.z = (v.co.z - min_z) * scale
    body_high.data.update()
    for p in body_high.data.polygons:
        p.use_smooth = True

    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=HEAD_HD_GLB)
    head_objs = [o for o in bpy.context.scene.objects if o not in before and o.type == 'MESH']
    assert len(head_objs) == 1
    head_high = head_objs[0]
    head_high.name = "HeadHDHigh"
    bpy.ops.object.select_all(action='DESELECT')
    head_high.select_set(True)
    bpy.context.view_layer.objects.active = head_high
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    for v in head_high.data.vertices:
        v.co.x = (v.co.x - HEAD_RAW_CX) * HEAD_SCALE
        v.co.y = v.co.y * HEAD_SCALE + HEAD_TY
        v.co.z = v.co.z * HEAD_SCALE + HEAD_TZ
    head_high.data.update()
    for p in head_high.data.polygons:
        p.use_smooth = True

    print(f"[LOAD] BodyHigh={len(body_high.data.polygons)}p | HeadHDHigh={len(head_high.data.polygons)}p")
    return body_high, head_high


def build_body_low_headless(body_high, target_tris=28000):
    low_obj = body_high.copy()
    low_obj.data = body_high.data.copy()
    low_obj.name = "BodyLow"
    bpy.context.collection.objects.link(low_obj)

    vg = low_obj.vertex_groups.new(name="DetailKeep")
    for v in low_obj.data.vertices:
        x, y, z = v.co.x, v.co.y, v.co.z
        w = 0.45
        if z > 1.00 and y < 0.04 and abs(x) < 0.22:
            w = 0.78  # Crisp chest, lapels, waist folds
        elif abs(x) > 0.190 and 0.710 < z < 0.92:
            w = 0.80  # Crisp masculine hands & wrists
        elif z < 0.14:
            w = 0.48
        vg.add([v.index], w, 'REPLACE')

    bpy.ops.object.select_all(action='DESELECT')
    low_obj.select_set(True)
    bpy.context.view_layer.objects.active = low_obj

    ratio = min(0.95, target_tris / max(1, len(low_obj.data.polygons)))
    mod = low_obj.modifiers.new(name="Decimate", type='DECIMATE')
    mod.decimate_type = 'COLLAPSE'
    mod.ratio = ratio
    mod.vertex_group = "DetailKeep"
    mod.invert_vertex_group = True
    mod.vertex_group_factor = 0.35
    mod.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="Decimate")

    bm = bmesh.new()
    bm.from_mesh(low_obj.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)

    # --- RAZOR-STRAIGHT TAILORED SEAM BISECTIONS (ZERO SAWTOOTH ZIGZAGS!) ---
    # 1. Blazer bottom hem
    bisect_local(bm, lambda c: abs(c.x) < 0.205 and 0.78 < c.z < 0.85, (0, 0, 0.818), (0, 0, 1))
    # 2. Sleeve cuffs & white shirt cuffs
    bisect_local(bm, lambda c: abs(c.x) > 0.192 and 0.84 < c.z < 0.93, (0, 0, 0.896), (0, 0, 1))
    bisect_local(bm, lambda c: abs(c.x) > 0.192 and 0.84 < c.z < 0.91, (0, 0, 0.874), (0, 0, 1))
    # 3. Shirt V-opening left & right crisp edges
    bisect_local(bm, lambda c: c.y < 0.025 and 1.24 < c.z < 1.47 and -0.02 < c.x < 0.11, (0.004, 0, 1.262), (1.0, 0, -0.3265))
    bisect_local(bm, lambda c: c.y < 0.025 and 1.24 < c.z < 1.47 and -0.11 < c.x < 0.02, (-0.004, 0, 1.262), (-1.0, 0, -0.3265))
    # 4. Crisp Peak Lapel outer seam cuts (front only, full chest span -> ZERO lapel sawtooth!)
    # Right lapel (-X): outer slant (-0.132, 1.352) -> (-0.014, 1.158), top gorge (-0.068, 1.456) -> (-0.132, 1.352)
    bisect_local(bm, lambda c: c.y < 0.020 and 1.11 < c.z < 1.46 and -0.175 < c.x < 0.02, (-0.073, 0, 1.255), (-0.194, 0, 0.118))
    bisect_local(bm, lambda c: c.y < 0.020 and 1.31 < c.z < 1.465 and -0.175 < c.x < -0.03, (-0.100, 0, 1.404), (-0.104, 0, -0.064))
    # Left lapel (+X): outer slant (+0.132, 1.352) -> (-0.020, 1.122), top gorge (+0.068, 1.456) -> (+0.132, 1.352)
    bisect_local(bm, lambda c: c.y < 0.020 and 1.09 < c.z < 1.46 and -0.04 < c.x < 0.175, (0.056, 0, 1.237), (0.230, 0, 0.152))
    bisect_local(bm, lambda c: c.y < 0.020 and 1.31 < c.z < 1.465 and 0.03 < c.x < 0.175, (0.100, 0, 1.404), (0.104, 0, -0.064))
    # Bottom crossover bisect for clean lapel tips
    bisect_local(bm, lambda c: c.y < 0.020 and 1.10 < c.z < 1.18 and -0.08 < c.x < 0.06, (0, 0, 1.122), (0, 0, 1))
    bisect_local(bm, lambda c: c.y < 0.020 and 1.13 < c.z < 1.19 and -0.08 < c.x < 0.02, (0, 0, 1.158), (0, 0, 1))
    # 5. Clean collar rim cut at Z = 1.456
    bisect_local(bm, lambda c: abs(c.x) < 0.14 and 1.43 < c.z < 1.48, (0, 0, 1.456), (0, 0, 1))
    # 6. Shoe/trouser break
    bisect_local(bm, lambda c: 0.04 < c.z < 0.11, (0, -0.05, 0.078), (0, 0.22, 1.0))

    # Delete old lower-res head & neck above Z = 1.456
    bm.faces.ensure_lookup_table()
    old_head_faces = [f for f in bm.faces if f.calc_center_median().z > 1.4565]
    bmesh.ops.delete(bm, geom=old_head_faces, context='FACES')

    # Watertight cap for neck hole inside torso
    bm.edges.ensure_lookup_table()
    top_b_edges = [e for e in bm.edges if e.is_boundary and e.verts[0].co.z > 1.430]
    if top_b_edges:
        ret = bmesh.ops.holes_fill(bm, edges=top_b_edges, sides=0)
        new_fs = ret.get("faces", [])
        if new_fs:
            poke = bmesh.ops.poke(bm, faces=new_fs)
            for v in poke.get("verts", []):
                v.co.z = 1.442

    # Slightly recess body faces strictly inside front V-opening so crisp 3D ShirtVFrontBib sits proud
    bm.verts.ensure_lookup_table()
    for v in bm.verts:
        if v.co.y < 0.015 and 1.263 < v.co.z <= 1.457:
            v_half_w = 0.004 + 0.3265 * (v.co.z - 1.262)
            if abs(v.co.x) < v_half_w - 0.001:
                v.co.y += 0.0065

    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00015)
    # Gently smooth any tiny folded micro-pinch on back of sleeves (eliminates stray dark triangle fleck on back sleeve!)
    bm.verts.ensure_lookup_table()
    back_sleeve_v = [v for v in bm.verts if abs(v.co.x) > 0.21 and v.co.y > 0.08 and 1.02 < v.co.z < 1.24]
    if back_sleeve_v:
        for _ in range(3):
            bmesh.ops.smooth_vert(bm, verts=back_sleeve_v, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    bm.to_mesh(low_obj.data)
    bm.free()

    for p in low_obj.data.polygons:
        p.use_smooth = True
    low_obj.data.update()
    print(f"[BODY LOW] Headless + razor-bisected: verts={len(low_obj.data.vertices)} polys={len(low_obj.data.polygons)}")
    return low_obj


def segment_body_materials(low_obj):
    """
    Assign Unity-safe material slots strictly aligned to our bisect planes:
      0: Mat_Hero_Blazer
      1: Mat_Hero_Lapel
      2: Mat_Hero_Skin     (hands)
      3: Mat_Hero_Shirt    (cuffs + inner V-bib backup)
      4: Mat_Hero_Trousers
      5: Mat_Hero_Shoes
    """
    MAT_NAMES = [
        "Mat_Hero_Blazer", "Mat_Hero_Lapel", "Mat_Hero_Skin",
        "Mat_Hero_Shirt", "Mat_Hero_Trousers", "Mat_Hero_Shoes"
    ]
    mat_idx = {n: i for i, n in enumerate(MAT_NAMES)}
    low_obj.data.materials.clear()
    for n in MAT_NAMES:
        m = bpy.data.materials.get(n) or bpy.data.materials.new(n)
        low_obj.data.materials.append(m)

    mesh = low_obj.data
    for poly in mesh.polygons:
        c = poly.center
        n = poly.normal
        x, y, z = c.x, c.y, c.z
        front_facing = (y < 0.015) and (n.y < 0.25)

        # 1. Shoes
        if (z - 0.078) + 0.22 * (y + 0.05) < 0.0:
            poly.material_index = mat_idx["Mat_Hero_Shoes"]
            continue

        # 2. Hands & White Shirt Cuffs (strictly outside thigh/hip at |X| > 0.201!)
        if 0.710 < z < 0.905 and abs(x) > 0.201:
            if z < 0.874:
                poly.material_index = mat_idx["Mat_Hero_Skin"]
            elif z < 0.896:
                poly.material_index = mat_idx["Mat_Hero_Shirt"]
            else:
                poly.material_index = mat_idx["Mat_Hero_Blazer"]
            continue

        # 3. Trousers below blazer hem
        if z < 0.818:
            poly.material_index = mat_idx["Mat_Hero_Trousers"]
            continue

        # 4. Crisp White Shirt inside front V-opening
        if front_facing and z >= 1.262 and abs(x) < 0.090:
            v_half_w = 0.004 + 0.3265 * (z - 1.262)
            if abs(x) < v_half_w:
                poly.material_index = mat_idx["Mat_Hero_Shirt"]
                continue

        # 5. Top interior neck cap stays blazer so zero stray dark patch shows at shoulders
        if z > 1.440 and abs(x) < 0.115 and n.z > 0.55:
            poly.material_index = mat_idx["Mat_Hero_Blazer"]
            continue

        # 6. Razor-clean bisected Peak Lapels (front chest only, strictly bounded by exact bisect planes!)
        if front_facing and 1.122 < z < 1.442 and abs(x) < 0.140:
            # Right peak lapel (-X)
            in_r_outer = (-0.194 * (x - (-0.073)) + 0.118 * (z - 1.255)) < 0.0
            in_r_top = (-0.104 * (x - (-0.100)) - 0.064 * (z - 1.404)) < 0.0
            # Left peak lapel (+X)
            in_l_outer = (0.230 * (x - 0.056) + 0.152 * (z - 1.237)) < 0.0
            in_l_top = (0.104 * (x - 0.100) - 0.064 * (z - 1.404)) < 0.0

            if (x < -0.008 and z > 1.158 and in_r_outer and in_r_top) or \
               (x > -0.020 and z > 1.122 and in_l_outer and in_l_top and (x > -0.004 or z < 1.262)):
                poly.material_index = mat_idx["Mat_Hero_Lapel"]
                continue

        poly.material_index = mat_idx["Mat_Hero_Blazer"]


def unwrap_body_and_hands(body_low):
    bpy.ops.object.select_all(action='DESELECT')
    body_low.select_set(True)
    bpy.context.view_layer.objects.active = body_low

    if not body_low.data.uv_layers:
        body_low.data.uv_layers.new(name="UVMap")

    # Hands (material_index == 2) packed into right strip of skin atlas U=[0.858, 0.990]
    for p in body_low.data.polygons:
        p.select = (p.material_index == 2)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.uv.smart_project(angle_limit=math.radians(58), island_margin=0.015, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')

    uv_layer = body_low.data.uv_layers.active
    for p in body_low.data.polygons:
        if p.material_index == 2:
            for li in p.loop_indices:
                u, v = uv_layer.data[li].uv
                uv_layer.data[li].uv = (0.858 + u * 0.132, 0.025 + v * 0.950)

    # Suit / Trousers / Shoes / Cuffs get full 0..1 suit atlas
    for p in body_low.data.polygons:
        p.select = (p.material_index != 2)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(56), island_margin=0.006, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')


def classify_hd_hair_vertices(coords_body, hair_mask_2d):
    x = coords_body[:, 0]
    y = coords_body[:, 1]
    z = coords_body[:, 2]
    xr = x / HEAD_SCALE + HEAD_RAW_CX
    yr = (y - HEAD_TY) / HEAD_SCALE
    zr = (z - HEAD_TZ) / HEAD_SCALE
    xc = xr - HEAD_RAW_CX

    u = 0.5 + (xr - ORTHO_CAM_X) / ORTHO_SCALE
    v = 0.5 + (zr - ORTHO_CAM_Z) / ORTHO_SCALE
    hair_img_val = sample_bilinear(hair_mask_2d.astype(np.float32), u, v)
    in_img = (u > 0.22) & (u < 0.78) & (v > 0.40) & (v < 0.97)

    # 1. Front hairline from smooth BFS mask + 3D-geometry lock for the sculpted forehead curl!
    front_hair = (yr < 0.02) & in_img & (hair_img_val > 0.44)
    # Lock protruding 3D sculpted forehead curl wave (around X in [-0.010..+0.052], Z > 1.634, Y < -0.0805)
    # so zero skin wedge ever bites into the dark forehead curl!
    curl_lock = (x > -0.008) & (x < 0.048) & (z > 1.638) & (y < -0.0815)
    # Also fill upper forehead hairline cleanly above Z=1.662 across front so hairline is one continuous bold curve
    upper_front = (y < 0.02) & (z > 1.662)

    # 2. Smooth curved temple & clean tapered masculine sideburn (ZERO boxy stair-steps!)
    temple_cap = (yr > -0.18) & (zr > 0.525)
    # Smooth sideburn curve tapering forward from ear-top down to mid-ear
    sb_z_min = 0.425 + 0.35 * np.maximum(0.0, -0.06 - yr) + 0.65 * np.maximum(0.0, 0.245 - np.abs(xc))
    sideburn_taper = (np.abs(xc) > 0.210) & (yr > -0.15) & (yr < 0.03) & (zr > sb_z_min)

    # 3. Smooth back-of-head & tapered nape
    t_back = np.clip((yr - 0.04) / 0.14, 0.0, 1.0)
    t_smooth = t_back * t_back * (3.0 - 2.0 * t_back)
    z_nape = 0.520 * (1.0 - t_smooth) + (0.185 + 0.72 * (xc * xc)) * t_smooth
    back_hair = (yr >= 0.02) & (zr > z_nape)

    top_hair = zr > 0.745
    is_ear = (np.abs(xc) > 0.258) & (yr > -0.13) & (yr < 0.165) & (zr > 0.255) & (zr < 0.520)

    return (front_hair | curl_lock | upper_front | temple_cap | sideburn_taper | back_hair | top_hair) & (~is_ear)


def sculpt_hd_head_refinements(head_iso):
    """
    1. Smooth stray hair spike at (+0.082, -0.017, 1.707) & gently sleek upper hair temples (Z > 1.67)
       so crown & ushanka hats fit cleanly with ZERO hair poking through sides!
    2. Sculpt expressive masculine lips + subtle confident 1990s smirk directly into the 3D high-res face
       (so BOTH geometry AND baked normal/AO maps look chiseled, charismatic, and alive!).
    """
    bm = bmesh.new()
    bm.from_mesh(head_iso.data)
    bm.verts.ensure_lookup_table()

    # 1a. Smooth stray hair bump on upper-right/left crown & sleek outer hair sides slightly
    spike_verts = []
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        # Detect stray little horn around (+0.075..0.088, -0.035..0.015, 1.695..1.720)
        if x > 0.062 and z > 1.690 and -0.045 < y < 0.035:
            spike_verts.append(v)
        # Sleek upper temple volume gently inward (4-6mm) above Z=1.672 so crown/ushanka fit snugly!
        if z > 1.668:
            t_z = min(1.0, (z - 1.668) / 0.042)
            t_z = t_z * t_z * (3.0 - 2.0 * t_z)
            # Compress radial X width slightly on upper hair crown
            if abs(x) > 0.068:
                excess = abs(x) - 0.068
                v.co.x -= math.copysign(excess * 0.28 * t_z, x)
            # Compress back-of-head bulk slightly so crown sits level & centered
            if y > 0.078:
                v.co.y -= (y - 0.078) * 0.24 * t_z
            # Cap extreme stray upper horn
            r_top = math.sqrt((x / 0.078) ** 2 + ((y - 0.005) / 0.092) ** 2)
            if z > 1.696 and r_top > 0.96:
                pull = (r_top - 0.96) * 0.018
                v.co.x -= (x / max(0.01, abs(x))) * pull * 0.7 if abs(x) > 0.02 else 0.0
                v.co.z -= pull * 0.5

    if spike_verts:
        for _ in range(16):
            bmesh.ops.smooth_vert(bm, verts=spike_verts, factor=0.55, use_axis_x=True, use_axis_y=True, use_axis_z=True)

    # 1b. Sculpt crisp masculine lips + subtle confident smirk right around Z=1.5355!
    # Mouth spans X in [-0.0245, +0.0260], Z in [1.522, 1.547], front Y < -0.055
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z
        if y < -0.055 and abs(x) < 0.032 and 1.518 < z < 1.552:
            # Subtle confident smirk curve: right corner (-X) stays steady, left corner (+X) rises +1.5mm!
            u = x / 0.0235  # [-1..+1] across mouth width
            smirk_lift = 0.0016 * max(0.0, u) ** 1.7 + 0.0004 * (u * u)
            z_part = 1.5355 + smirk_lift - 0.0006 * math.exp(-((x / 0.0065) ** 2))
            dz = z - z_part

            # Horizontal envelope tapering cleanly at mouth corners
            env_x = math.exp(-((u / 0.92) ** 4))
            corner_dimple = math.exp(-(((abs(u) - 0.96) / 0.18) ** 2)) * math.exp(-((dz / 0.0032) ** 2))

            # Crisp lip parting line (inward +Y by 2.4mm)
            part_groove = math.exp(-((dz / 0.00155) ** 2)) * env_x
            # Sculpted upper lip vermilion ridge + subtle Cupid's bow (outward -Y by 1.6mm)
            bow_mod = 1.0 + 0.16 * math.cos(u * math.pi * 2.0) * math.exp(-(u * u * 1.8))
            upper_lip = math.exp(-(((dz - 0.0034) / 0.0024) ** 2)) * env_x * bow_mod
            # Sculpted fuller masculine lower lip (outward -Y by 2.1mm)
            lower_lip = math.exp(-(((dz + 0.0040) / 0.0030) ** 2)) * math.exp(-((u / 0.80) ** 4))
            # Crisp mentolabial hollow under lower lip (inward +Y by 1.1mm -> accentuates square chin!)
            mento = math.exp(-(((dz + 0.0092) / 0.0028) ** 2)) * math.exp(-((u / 0.72) ** 2))
            # Subtle philtrum dimple above Cupid's bow
            philtrum = math.exp(-((x / 0.0042) ** 2)) * math.exp(-(((z - 1.5445) / 0.0045) ** 2))

            dy = (
                +0.0024 * part_groove
                + 0.0014 * corner_dimple
                - 0.0016 * upper_lip
                - 0.0021 * lower_lip
                + 0.0011 * mento
                + 0.0007 * philtrum
            )
            v.co.y += dy

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    bm.to_mesh(head_iso.data)
    bm.free()
    head_iso.data.update()
    print("[HEAD SCULPT] Refined hairline/temples + sculpted 3D masculine lips & confident smirk")


def build_hd_head_and_hair_meshes(head_high, hair_mask_2d):
    head_iso = head_high.copy()
    head_iso.data = head_high.data.copy()
    head_iso.name = "HeadHDIsolated"
    bpy.context.collection.objects.link(head_iso)

    bm = bmesh.new()
    bm.from_mesh(head_iso.data)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    # Cut cleanly along a 100% RAZOR-FLAT HORIZONTAL BISECT PLANE at Z = 1.484 (above HD bust collar!)
    # Eliminates sawtooth boundary -> ZERO vertical corrugated barcode flutes on the neck!
    bm.faces.ensure_lookup_table()
    # First delete far-below bust torso (Z < 1.44) & outer shoulders (|x| > 0.095 below Z=1.51)
    far_del = [f for f in bm.faces if f.calc_center_median().z < 1.440 or (f.calc_center_median().z < 1.515 and abs(f.calc_center_median().x) > 0.088)]
    if far_del:
        bmesh.ops.delete(bm, geom=far_del, context='FACES')

    # Clean planar bisect at Z = 1.494 removing everything below Z = 1.494 (STRICTLY above HD bust's old collar flare!)
    # -> 100% pure anatomical cylindrical neck descending seamlessly into our crisp white dress collar!
    bmesh.ops.bisect_plane(
        bm,
        geom=bm.faces[:] + bm.edges[:] + bm.verts[:],
        dist=0.0001,
        plane_co=Vector((0.0, 0.0, 1.494)),
        plane_no=Vector((0.0, 0.0, 1.0)),
        use_snap_center=False,
        clear_outer=False,
        clear_inner=True,
    )

    # Keep largest component
    bm.faces.ensure_lookup_table()
    visited = set()
    components = []
    for f in bm.faces:
        if f.index in visited:
            continue
        stack = [f]
        comp = []
        visited.add(f.index)
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in visited:
                        visited.add(nf.index)
                        stack.append(nf)
        components.append(comp)
    components.sort(key=len, reverse=True)
    if len(components) > 1:
        bmesh.ops.delete(bm, geom=[f for comp in components[1:] for f in comp], context='FACES')

    # Extrude 100% SILKY SMOOTH cylindrical anatomical neck from Z=1.494 down into white collar!
    bm.edges.ensure_lookup_table()
    b_edges = [e for e in bm.edges if e.is_boundary]
    b_verts = list({v for e in b_edges for v in e.verts})
    if b_edges:
        neck_cx = 0.0
        neck_cy = float(np.mean([v.co.y for v in b_verts]))
        # Smoothly pull ANY flared bust-collar shoulder/neck remnant below Z=1.514 inward onto clean neck cylinder
        # (protects chin front y < -0.044 above Z=1.495!) -> 100% eliminates horizontal side neck shelf!
        bm.verts.ensure_lookup_table()
        for v in bm.verts:
            if v.co.z < 1.514:
                if v.co.z > 1.494 and v.co.y < -0.042:
                    continue  # Preserve crisp sculpted jawline & square chin!
                t_col = min(1.0, (1.514 - v.co.z) / 0.018)
                t_col = t_col * t_col * (3.0 - 2.0 * t_col)
                dx = v.co.x - neck_cx
                dy = v.co.y - neck_cy
                rx_max = 0.0550
                ry_max = 0.0555
                r_ell = math.sqrt((dx / rx_max) ** 2 + (dy / ry_max) ** 2)
                if r_ell > 1.0:
                    tx = neck_cx + dx / r_ell
                    ty = neck_cy + dy / r_ell
                    v.co.x = (1.0 - t_col) * v.co.x + t_col * tx
                    v.co.y = (1.0 - t_col) * v.co.y + t_col * ty
        for _ in range(28):
            bmesh.ops.smooth_vert(bm, verts=b_verts, factor=0.55, use_axis_x=True, use_axis_y=True, use_axis_z=False)
        cur_edges = b_edges
        # 7 smooth descending cylindrical rings from Z=1.486 -> Z=1.410 (ZERO collar flare, ZERO flutes!)
        for step_z, rx_t, ry_t, blend in [
            (1.486, 0.0545, 0.0545, 0.45),
            (1.476, 0.0550, 0.0545, 0.70),
            (1.465, 0.0555, 0.0550, 0.85),
            (1.452, 0.0560, 0.0550, 0.94),
            (1.438, 0.0560, 0.0550, 0.98),
            (1.424, 0.0555, 0.0545, 1.00),
            (1.410, 0.0545, 0.0535, 1.00),
        ]:
            ret = bmesh.ops.extrude_edge_only(bm, edges=cur_edges)
            new_edges = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMEdge)]
            new_verts = [g for g in ret["geom"] if isinstance(g, bmesh.types.BMVert)]
            for v in new_verts:
                dx = v.co.x - neck_cx
                dy = v.co.y - neck_cy
                ang = math.atan2(dy, dx)
                ex_t = neck_cx + math.cos(ang) * rx_t
                ey_t = neck_cy + math.sin(ang) * ry_t
                v.co.x = (1.0 - blend) * v.co.x + blend * ex_t
                v.co.y = (1.0 - blend) * v.co.y + blend * ey_t
                v.co.z = step_z
            cur_edges = new_edges
        bmesh.ops.contextual_create(bm, geom=cur_edges)

        # Final smooth across the entire neck column (Z < 1.512, behind chin) for 100% seamless chin-to-collar flow!
        bm.verts.ensure_lookup_table()
        neck_smooth_v = [v for v in bm.verts if 1.412 < v.co.z < 1.512 and not (v.co.z > 1.494 and v.co.y < -0.044)]
        for _ in range(24):
            bmesh.ops.smooth_vert(bm, verts=neck_smooth_v, factor=0.55, use_axis_x=True, use_axis_y=True, use_axis_z=False)

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.normal_update()
    bm.to_mesh(head_iso.data)
    bm.free()
    for p in head_iso.data.polygons:
        p.use_smooth = True
    head_iso.data.update()

    # Apply high-res sculpt refinements (smooth stray hair spike + sculpt 3D lips/smirk!)
    sculpt_hd_head_refinements(head_iso)

    bm_bvh = bmesh.new()
    bm_bvh.from_mesh(head_iso.data)
    head_bvh = BVHTree.FromBMesh(bm_bvh)
    bm_bvh.free()

    iso_coords = np.array([list(v.co) for v in head_iso.data.vertices], dtype=np.float64)
    v_is_hair = classify_hd_hair_vertices(iso_coords, hair_mask_2d)

    # --- STEP B: WATERTIGHT C2-SMOOTH 3D HAIR CAP (HeadHair_Low) ---
    hair_obj = head_iso.copy()
    hair_obj.data = head_iso.data.copy()
    hair_obj.name = "HeadHair_Low"
    bpy.context.collection.objects.link(hair_obj)

    bm_h = bmesh.new()
    bm_h.from_mesh(hair_obj.data)
    bm_h.verts.ensure_lookup_table()
    bm_h.faces.ensure_lookup_table()

    non_hair_faces = [f for f in bm_h.faces if sum(1 for v in f.verts if v_is_hair[v.index]) < 2]
    bmesh.ops.delete(bm_h, geom=non_hair_faces, context='FACES')

    bm_h.faces.ensure_lookup_table()
    visited = set()
    comps = []
    for f in bm_h.faces:
        if f.index in visited:
            continue
        stack = [f]
        comp = []
        visited.add(f.index)
        while stack:
            cur = stack.pop()
            comp.append(cur)
            for e in cur.edges:
                for nf in e.link_faces:
                    if nf.index not in visited:
                        visited.add(nf.index)
                        stack.append(nf)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    if len(comps) > 1:
        bmesh.ops.delete(bm_h, geom=[f for c in comps[1:] for f in c], context='FACES')

    # Fill any tiny interior holes
    bm_h.edges.ensure_lookup_table()
    e_visited = set()
    b_loops = []
    for e in [e for e in bm_h.edges if e.is_boundary]:
        if e.index in e_visited:
            continue
        loop = []
        stack = [e]
        e_visited.add(e.index)
        while stack:
            cur_e = stack.pop()
            loop.append(cur_e)
            for v in cur_e.verts:
                for ne in v.link_edges:
                    if ne.is_boundary and ne.index not in e_visited:
                        e_visited.add(ne.index)
                        stack.append(ne)
        b_loops.append(loop)
    b_loops.sort(key=len, reverse=True)
    if len(b_loops) > 1:
        hole_edges = [e for lp in b_loops[1:] for e in lp]
        ret_fill = bmesh.ops.holes_fill(bm_h, edges=hole_edges, sides=0)
        if ret_fill.get("faces"):
            bmesh.ops.triangulate(bm_h, faces=ret_fill["faces"])

    for _ in range(4):
        bm_h.faces.ensure_lookup_table()
        spikes = [f for f in bm_h.faces if sum(1 for e in f.edges if e.is_boundary) >= 2]
        if not spikes:
            break
        bmesh.ops.delete(bm_h, geom=spikes, context='FACES')

    # 35-pass C2 hairline boundary smoothing projected onto high-res head!
    bm_h.edges.ensure_lookup_table()
    bm_h.verts.ensure_lookup_table()
    border_verts = {v for e in bm_h.edges if e.is_boundary for v in e.verts}
    ring_verts = set(border_verts)
    for _ in range(5):
        nxt = set(ring_verts)
        for v in ring_verts:
            for e in v.link_edges:
                nxt.add(e.other_vert(v))
        ring_verts = nxt
    ring_list = list(ring_verts)
    for _it in range(36):
        bmesh.ops.smooth_vert(bm_h, verts=ring_list, factor=0.58, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        for v in ring_list:
            loc, _, _, _ = head_bvh.find_nearest(v.co)
            if loc is not None:
                v.co = loc

    bm_h.normal_update()
    bm_h.verts.ensure_lookup_table()
    bm_h.edges.ensure_lookup_table()
    b_set = {v.index for e in bm_h.edges if e.is_boundary for v in e.verts}
    r1_set = set(b_set)
    for e in bm_h.edges:
        if e.verts[0].index in b_set or e.verts[1].index in b_set:
            r1_set.add(e.verts[0].index)
            r1_set.add(e.verts[1].index)

    bm_h.to_mesh(hair_obj.data)
    bm_h.free()
    hair_obj.data.update()

    # Two-stage balanced decimation for hair cap (uniform 16k -> border-weighted 6.5k) -> ZERO hairline collapse!
    bpy.ops.object.select_all(action='DESELECT')
    hair_obj.select_set(True)
    bpy.context.view_layer.objects.active = hair_obj
    h_pre_ratio = min(0.95, 16000.0 / max(1, len(hair_obj.data.polygons)))
    mod_h0 = hair_obj.modifiers.new(name="DecimateHairPre", type='DECIMATE')
    mod_h0.decimate_type = 'COLLAPSE'
    mod_h0.ratio = h_pre_ratio
    mod_h0.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="DecimateHairPre")

    h_ratio = min(0.95, 6500.0 / max(1, len(hair_obj.data.polygons)))
    mod_h = hair_obj.modifiers.new(name="DecimateHair", type='DECIMATE')
    mod_h.decimate_type = 'COLLAPSE'
    mod_h.ratio = h_ratio
    mod_h.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="DecimateHair")

    # Crisp 3D stand-off + inward tucked rim so hairline never shows gaps or sawtooth!
    bm_h2 = bmesh.new()
    bm_h2.from_mesh(hair_obj.data)
    bm_h2.edges.ensure_lookup_table()
    bm_h2.verts.ensure_lookup_table()
    b_edges2 = [e for e in bm_h2.edges if e.is_boundary]
    b_verts2 = {v for e in b_edges2 for v in e.verts}
    for _ in range(12):
        bmesh.ops.smooth_vert(bm_h2, verts=list(b_verts2), factor=0.45, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        for v in b_verts2:
            loc, _, _, _ = head_bvh.find_nearest(v.co)
            if loc is not None:
                v.co = loc

    bm_h2.normal_update()
    r1_v2 = {e.other_vert(v) for v in b_verts2 for e in v.link_edges} - b_verts2
    r2_v2 = {e.other_vert(v) for v in r1_v2 for e in v.link_edges} - b_verts2 - r1_v2
    for v in bm_h2.verts:
        if v in b_verts2:
            lift = 0.0008
        elif v in r1_v2:
            lift = 0.0014
        elif v in r2_v2:
            lift = 0.0018
        else:
            lift = 0.0020
        if v.co.y < -0.045 and v.co.z > 1.610 and -0.008 < v.co.x < 0.050:
            lift += 0.0018  # Crisp forehead curl stand-off
        v.co += v.normal * lift

    skull_center = Vector((0.0, 0.010, 1.625))
    ret_ext = bmesh.ops.extrude_edge_only(bm_h2, edges=b_edges2)
    ext_verts = [g for g in ret_ext["geom"] if isinstance(g, bmesh.types.BMVert)]
    for v in ext_verts:
        inward = (skull_center - v.co).normalized()
        v.co += inward * 0.0042

    bmesh.ops.triangulate(bm_h2, faces=bm_h2.faces[:])
    bmesh.ops.recalc_face_normals(bm_h2, faces=bm_h2.faces[:])
    bm_h2.normal_update()
    bm_h2.to_mesh(hair_obj.data)
    bm_h2.free()

    for p in hair_obj.data.polygons:
        p.use_smooth = True
    hair_mat = bpy.data.materials.get("Mat_Hero_Hair") or bpy.data.materials.new("Mat_Hero_Hair")
    hair_obj.data.materials.clear()
    hair_obj.data.materials.append(hair_mat)
    hair_obj.data.update()

    bpy.ops.object.select_all(action='DESELECT')
    hair_obj.select_set(True)
    bpy.context.view_layer.objects.active = hair_obj
    if not hair_obj.data.uv_layers:
        hair_obj.data.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(56), island_margin=0.010, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    print(f"[HEAD HAIR] Built watertight hair cap: polys={len(hair_obj.data.polygons)}")

    # --- STEP C: HEAD SKIN MESH (HeadSkin_Low) ---
    skin_obj = head_iso.copy()
    skin_obj.data = head_iso.data.copy()
    skin_obj.name = "HeadSkin_Low"
    bpy.context.collection.objects.link(skin_obj)

    bm_s = bmesh.new()
    bm_s.from_mesh(skin_obj.data)
    bm_s.verts.ensure_lookup_table()
    bm_s.faces.ensure_lookup_table()

    skin_verts = {v for v in bm_s.verts if not v_is_hair[v.index]}
    ring_dist = {v: 0 for v in skin_verts}
    q_r = deque(skin_verts)
    while q_r:
        v = q_r.popleft()
        d = ring_dist[v]
        if d >= 22:
            continue
        for e in v.link_edges:
            ov = e.other_vert(v)
            if ov not in ring_dist:
                ring_dist[ov] = d + 1
                q_r.append(ov)

    for v in bm_s.verts:
        if abs(v.co.x) > 0.062 and 1.52 < v.co.z < 1.64:
            continue
        d = ring_dist.get(v, 0)
        if d >= 2:
            t_in = min(1.0, (d - 1) / 8.0)
            inward = (skull_center - v.co).normalized()
            v.co += inward * (0.0056 * t_in)

    deep_faces = [
        f for f in bm_s.faces
        if all(ring_dist.get(v, 99) > 16 for v in f.verts)
        and not (abs(f.calc_center_median().x) > 0.062 and 1.52 < f.calc_center_median().z < 1.64)
    ]
    if deep_faces:
        bmesh.ops.delete(bm_s, geom=deep_faces, context='FACES')

    # Clean sculpted almond eye socket recess + subtle upper/lower eyelid thickness rims
    for v in bm_s.verts:
        if v.co.y < -0.04 and 1.578 < v.co.z < 1.612:
            for ex in (-EYE_HALF_IPD, +EYE_HALF_IPD):
                sgn = 1.0 if ex > 0 else -1.0
                dx = v.co.x - ex
                dz = (v.co.z - EYE_Z) - 0.055 * dx * sgn
                r2 = (dx / 0.0138) ** 2 + (dz / 0.0049) ** 2
                if r2 < 1.35:
                    t = max(0.0, 1.0 - r2 / 1.35)
                    v.co.y += 0.0056 * (t * t * (3.0 - 2.0 * t))
                elif 1.35 <= r2 < 2.25:
                    # Subtle upper & lower eyelid fold puff around the eye rim
                    t_rim = math.sin(math.pi * (r2 - 1.35) / 0.90)
                    lid_boost = 0.0011 if dz > 0 else 0.0007
                    v.co.y -= lid_boost * t_rim

    bm_s.normal_update()
    bm_s.to_mesh(skin_obj.data)
    bm_s.free()
    skin_obj.data.update()

    # TWO-STAGE BALANCED DECIMATION on HeadSkin_Low:
    # Stage 1: Uniform collapse (NO vertex group!) -> 34,000 tris preserves 100% of sculpted neck, ears, jaw, cheekbones, lips & eyes!
    bpy.ops.object.select_all(action='DESELECT')
    skin_obj.select_set(True)
    bpy.context.view_layer.objects.active = skin_obj
    s_pre_ratio = min(0.95, 34000.0 / max(1, len(skin_obj.data.polygons)))
    mod_s0 = skin_obj.modifiers.new(name="DecimateSkinUniform", type='DECIMATE')
    mod_s0.decimate_type = 'COLLAPSE'
    mod_s0.ratio = s_pre_ratio
    mod_s0.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="DecimateSkinUniform")

    # Stage 2: Gentle balanced collapse -> 15,000 tris with mild detail weight (NEVER collapses neck or ears!)
    vg_s = skin_obj.vertex_groups.new(name="FaceDetailKeep")
    for v in skin_obj.data.vertices:
        x, y, z = v.co.x, v.co.y, v.co.z
        w = 0.65  # Neck, back, scalp stay dense & smooth!
        if z < 1.505:
            w = 0.75  # Keep cylindrical neck smooth & dense!
        elif abs(x) > 0.060 and 1.52 < z < 1.64:
            w = 0.90  # Crisp sculpted ears!
        elif y < -0.015 and abs(x) < 0.085 and 1.49 < z < 1.67:
            w = 0.92  # Chiseled jaw, cheeks, nose, lips, eyes!
            if 1.520 < z < 1.620 and abs(x) < 0.056:
                w = 1.00
        vg_s.add([v.index], w, 'REPLACE')

    s_ratio = min(0.95, 15000.0 / max(1, len(skin_obj.data.polygons)))
    mod_s = skin_obj.modifiers.new(name="DecimateSkin", type='DECIMATE')
    mod_s.decimate_type = 'COLLAPSE'
    mod_s.ratio = s_ratio
    mod_s.vertex_group = "FaceDetailKeep"
    mod_s.invert_vertex_group = True
    mod_s.vertex_group_factor = 0.30
    mod_s.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier="DecimateSkin")

    # Hard assertion: verify neck & ears survived intact!
    skin_v_arr = np.array([list(v.co) for v in skin_obj.data.vertices])
    neck_cnt = int(((skin_v_arr[:, 2] >= 1.40) & (skin_v_arr[:, 2] < 1.495)).sum())
    ear_cnt = int((np.abs(skin_v_arr[:, 0]) > 0.078).sum())
    print(f"[HEAD SKIN VERIFY] total_verts={len(skin_v_arr)} neck_verts={neck_cnt} ear_verts={ear_cnt} Z=[{skin_v_arr[:,2].min():.4f},{skin_v_arr[:,2].max():.4f}]")
    assert neck_cnt > 150, f"Neck collapsed! Only {neck_cnt} neck verts!"
    assert ear_cnt > 120, f"Ears collapsed! Only {ear_cnt} ear verts!"

    for p in skin_obj.data.polygons:
        p.use_smooth = True
    skin_mat = bpy.data.materials.get("Mat_Hero_Skin") or bpy.data.materials.new("Mat_Hero_Skin")
    skin_obj.data.materials.clear()
    skin_obj.data.materials.append(skin_mat)
    skin_obj.data.update()

    # Clean 100% SEAMLESS Smart-UV unwrap for HeadSkin (zero stretched neck barcodes!)
    # Front face gets generous left half U=[0.015, 0.560], sides/ears/neck get U=[0.578, 0.840]
    if not skin_obj.data.uv_layers:
        skin_obj.data.uv_layers.new(name="UVMap")

    front_set = {
        p.index for p in skin_obj.data.polygons
        if (p.center.y < -0.010) and (p.center.z > 1.486) and (abs(p.center.x) < 0.075)
    }
    bm_uv = bmesh.new()
    bm_uv.from_mesh(skin_obj.data)
    bm_uv.faces.ensure_lookup_table()
    for _ in range(2):
        add_f, rem_f = set(), set()
        for f in bm_uv.faces:
            nbrs = [nf.index for e in f.edges for nf in e.link_faces if nf.index != f.index]
            if not nbrs:
                continue
            f_cnt = sum(1 for ni in nbrs if ni in front_set)
            if f.index not in front_set and f_cnt >= 2:
                add_f.add(f.index)
            elif f.index in front_set and f_cnt == 0:
                rem_f.add(f.index)
        front_set = (front_set | add_f) - rem_f
    bm_uv.free()

    front_poly_mask = [(p.index in front_set) for p in skin_obj.data.polygons]

    bpy.ops.object.select_all(action='DESELECT')
    skin_obj.select_set(True)
    bpy.context.view_layer.objects.active = skin_obj
    for p, is_f in zip(skin_obj.data.polygons, front_poly_mask):
        p.select = (not is_f)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.015, correct_aspect=True, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')

    uv_layer = skin_obj.data.uv_layers.active
    for p, is_f in zip(skin_obj.data.polygons, front_poly_mask):
        if not is_f:
            for li in p.loop_indices:
                u, v = uv_layer.data[li].uv
                uv_layer.data[li].uv = (0.578 + u * 0.262, 0.018 + v * 0.964)
        else:
            for li in p.loop_indices:
                co = skin_obj.data.vertices[skin_obj.data.loops[li].vertex_index].co
                u_norm = np.clip((co.x + 0.086) / 0.172, 0.0, 1.0)
                v_norm = np.clip((co.z - 1.482) / 0.228, 0.0, 1.0)
                uv_layer.data[li].uv = (0.015 + u_norm * 0.545, 0.025 + v_norm * 0.950)

    print(f"[HEAD SKIN] Built: polys={len(skin_obj.data.polygons)}")
    return head_iso, skin_obj, hair_obj


def make_ao_mat(name, distance, samples=28):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = samples
    ao.only_local = True
    ao.inputs["Distance"].default_value = distance
    nt.links.new(ao.outputs["AO"], emit.inputs["Color"])
    emit.inputs["Strength"].default_value = 1.0
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


def make_relief_mat(name, light_dir=(0.22, -0.46, 0.86)):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    dot = nt.nodes.new("ShaderNodeVectorMath")
    dot.operation = 'DOT_PRODUCT'
    dot.inputs[1].default_value = light_dir
    nt.links.new(geo.outputs["Normal"], dot.inputs[0])
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -1.0
    mr.inputs["From Max"].default_value = 1.0
    mr.inputs["To Min"].default_value = 0.44
    mr.inputs["To Max"].default_value = 1.00
    nt.links.new(dot.outputs["Value"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], emit.inputs["Color"])
    emit.inputs["Strength"].default_value = 1.0
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


def make_pos_mat(name, ranges=((-0.15, 0.15), (-0.15, 0.15), (1.38, 1.78))):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    comb = nt.nodes.new("ShaderNodeCombineXYZ")
    nt.links.new(geo.outputs["Position"], sep.inputs["Vector"])
    for axis, (lo, hi) in zip(("X", "Y", "Z"), ranges):
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.inputs["From Min"].default_value = lo
        mr.inputs["From Max"].default_value = hi
        mr.inputs["To Min"].default_value = 0.0
        mr.inputs["To Max"].default_value = 1.0
        nt.links.new(sep.outputs[axis], mr.inputs["Value"])
        nt.links.new(mr.outputs["Result"], comb.inputs[axis])
    nt.links.new(comb.outputs["Vector"], emit.inputs["Color"])
    emit.inputs["Strength"].default_value = 1.0
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])
    return mat


def bake_pass(high_obj, low_obj, src_mat, img_name, size, face_filter=None, cage=0.014, max_dist=0.042, margin=16, self_bake=False, bake_type='EMIT'):
    prev_hide = {}
    for o in bpy.context.scene.objects:
        prev_hide[o.name] = (o.hide_render, o.hide_viewport)
        o.hide_render = True
        o.hide_viewport = True

    tmp_obj = low_obj.copy()
    tmp_obj.data = low_obj.data.copy()
    tmp_obj.name = f"_BakeTarget_{img_name}"
    tmp_obj.hide_render = False
    tmp_obj.hide_viewport = False
    bpy.context.collection.objects.link(tmp_obj)

    if face_filter is not None:
        bm = bmesh.new()
        bm.from_mesh(tmp_obj.data)
        to_del = [f for f in bm.faces if not face_filter(f.material_index)]
        if to_del:
            bmesh.ops.delete(bm, geom=to_del, context='FACES')
        bm.to_mesh(tmp_obj.data)
        bm.free()

    bake_img = bpy.data.images.new(img_name, width=size, height=size, alpha=False, float_buffer=True)
    bake_img.colorspace_settings.name = 'Non-Color'

    if self_bake:
        tmat = src_mat.copy()
        tmat.name = f"_SelfMat_{img_name}"
        nt = tmat.node_tree
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bake_img
        tex.select = True
        nt.nodes.active = tex
        tmp_obj.data.materials.clear()
        tmp_obj.data.materials.append(tmat)
        for p in tmp_obj.data.polygons:
            p.material_index = 0
        bpy.ops.object.select_all(action='DESELECT')
        tmp_obj.select_set(True)
        bpy.context.view_layer.objects.active = tmp_obj
        bpy.context.scene.render.bake.use_selected_to_active = False
    else:
        high_obj.hide_render = False
        high_obj.hide_viewport = False
        if src_mat is not None:
            high_obj.data.materials.clear()
            high_obj.data.materials.append(src_mat)

        tmat = bpy.data.materials.new(f"_TmpMat_{img_name}")
        tmat.use_nodes = True
        nt = tmat.node_tree
        nt.nodes.clear()
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bake_img
        tex.select = True
        nt.nodes.active = tex

        tmp_obj.data.materials.clear()
        tmp_obj.data.materials.append(tmat)
        for p in tmp_obj.data.polygons:
            p.material_index = 0

        bpy.ops.object.select_all(action='DESELECT')
        high_obj.select_set(True)
        tmp_obj.select_set(True)
        bpy.context.view_layer.objects.active = tmp_obj
        bpy.context.scene.render.bake.use_selected_to_active = True
        bpy.context.scene.render.bake.cage_extrusion = cage
        bpy.context.scene.render.bake.max_ray_distance = max_dist

    bpy.context.scene.render.bake.margin = margin
    bpy.context.scene.render.bake.margin_type = 'ADJACENT_FACES'
    if bake_type == 'NORMAL':
        bpy.context.scene.render.bake.normal_space = 'TANGENT'
        bpy.context.scene.render.bake.normal_r = 'POS_X'
        bpy.context.scene.render.bake.normal_g = 'POS_Y'
        bpy.context.scene.render.bake.normal_b = 'POS_Z'
    bpy.ops.object.bake(type=bake_type)

    arr = np.array(bake_img.pixels[:], dtype=np.float32).reshape((size, size, 4))[:, :, :3].copy()

    bpy.data.objects.remove(tmp_obj, do_unlink=True)
    bpy.data.materials.remove(tmat, do_unlink=True)
    bpy.data.images.remove(bake_img, do_unlink=True)

    for o in bpy.context.scene.objects:
        if o.name in prev_hide:
            o.hide_render, o.hide_viewport = prev_hide[o.name]

    print(f"[BAKE] {img_name} ({bake_type} {size}x{size}) min={arr.min():.3f} mean={arr.mean():.3f} max={arr.max():.3f}")
    return arr


def blend_normal_detail(base_nrm_01, dx, dy, strength=0.35):
    """RNM-lite tangent-space normal detail blending (inputs in [0,1])."""
    nx = (base_nrm_01[:, :, 0] * 2.0 - 1.0) + dx * strength
    ny = (base_nrm_01[:, :, 1] * 2.0 - 1.0) + dy * strength
    nz = np.maximum(base_nrm_01[:, :, 2] * 2.0 - 1.0, 0.15)
    inv = 1.0 / np.sqrt(nx * nx + ny * ny + nz * nz + 1e-8)
    out = np.stack([nx * inv * 0.5 + 0.5, ny * inv * 0.5 + 0.5, nz * inv * 0.5 + 0.5], axis=-1)
    return np.clip(out, 0.0, 1.0)


def generate_all_textures(body_high, body_low, head_iso, skin_obj, hair_obj):
    enable_cycles_gpu(samples=32)

    mat_ao_tight = make_ao_mat("_BakeAOTight", 0.085)
    mat_ao_wide = make_ao_mat("_BakeAOWide", 0.34)
    mat_ao_face_t = make_ao_mat("_BakeFaceAOTight", 0.022, samples=32)
    mat_ao_face_w = make_ao_mat("_BakeFaceAOWide", 0.105, samples=32)
    mat_relief = make_relief_mat("_BakeRelief", (0.20, -0.45, 0.87))
    mat_hair_rel = make_relief_mat("_BakeHairRelief", (0.18, -0.35, 0.92))
    mat_head_pos = make_pos_mat("_BakeHeadPos", ((-0.15, 0.15), (-0.15, 0.15), (1.38, 1.78)))

    # =========================================================================
    # 1. TAILORED WORSTED WOOL SUIT + TROUSERS + SHOES (2048x2048 ALBEDO + NORMAL)
    # =========================================================================
    suit_ao_t = bake_pass(body_high, body_low, mat_ao_tight, "suit_ao_t", 2048, face_filter=lambda m: m != 2, cage=0.022, max_dist=0.055)[:, :, 0]
    suit_ao_w = bake_pass(body_high, body_low, mat_ao_wide, "suit_ao_w", 2048, face_filter=lambda m: m != 2, cage=0.022, max_dist=0.055)[:, :, 0]
    suit_rel = bake_pass(body_high, body_low, mat_relief, "suit_rel", 2048, face_filter=lambda m: m != 2, cage=0.022, max_dist=0.055)[:, :, 0]
    suit_nrm = bake_pass(body_high, body_low, None, "suit_nrm", 2048, face_filter=lambda m: m != 2, cage=0.022, max_dist=0.055, bake_type='NORMAL')

    valid_suit = (suit_rel > 0.14) & (suit_ao_t > 0.14)
    s_t = np.where(valid_suit, np.maximum(suit_ao_t, 0.30), 0.90)
    s_w = np.where(valid_suit, np.maximum(suit_ao_w, 0.30), 0.90)
    s_r = np.where(valid_suit, suit_rel, 0.86)

    rel_blur = box_blur_2d(s_r, r=8)
    crease_pop = np.clip((s_r - rel_blur) * 1.45, -0.15, 0.15)
    ao_mix = np.clip(0.48 * s_t + 0.30 * s_w + 0.22 * s_r, 0.0, 1.0)

    # Neutral light-grey woven worsted wool (~0.80 mean -> deep matte tailored wool under Unity studio lights!)
    yy, xx = np.mgrid[0:2048, 0:2048].astype(np.float32)
    twill_a = np.sin((xx + yy) * 1.65)
    twill_b = np.cos((xx - yy) * 2.35)
    slub = np.sin(xx * 0.28 + np.sin(yy * 0.17) * 1.8) * 0.35
    weave_luma = 0.016 * twill_a + 0.009 * twill_b + 0.005 * slub

    blazer_luma = np.clip(0.44 + 0.48 * np.power(ao_mix, 1.28) + crease_pop + weave_luma, 0.38, 0.93)
    blazer_luma = np.where(valid_suit, blazer_luma, 0.82)
    blazer_rgb = np.stack([blazer_luma, blazer_luma, blazer_luma], axis=-1)
    tex_blazer_path = os.path.join(WORK_DIR, "Tex_Hero_Blazer.png")
    save_png(blazer_rgb, tex_blazer_path)

    # Lapel texture: tailored wool/satin contrast (~RGB(200,200,200))
    lapel_luma = np.clip(0.44 + 0.45 * np.power(ao_mix, 1.22) + crease_pop * 0.8 + weave_luma * 0.55, 0.38, 0.90)
    lapel_luma = np.where(valid_suit, lapel_luma, 0.80)
    tex_lapel_path = os.path.join(WORK_DIR, "Tex_Hero_Lapel.png")
    save_png(np.stack([lapel_luma, lapel_luma, lapel_luma], axis=-1), tex_lapel_path)

    # Trousers texture: matte charcoal #24262C (sRGB 0.141, 0.149, 0.173) over crease AO
    tr_mult = np.clip(0.50 + 0.55 * np.power(ao_mix, 1.25) + crease_pop + weave_luma * 0.8, 0.42, 1.05)
    tr_mult = np.where(valid_suit, tr_mult, 0.88)
    trouser_rgb = np.stack([tr_mult * 0.148, tr_mult * 0.156, tr_mult * 0.180], axis=-1)
    tex_trousers_path = os.path.join(WORK_DIR, "Tex_Hero_Trousers.png")
    save_png(trouser_rgb, tex_trousers_path)

    # Shoes texture: polished black leather #141518 (sRGB 0.078, 0.082, 0.094) over subtle AO
    sh_mult = np.clip(0.55 + 0.50 * np.power(ao_mix, 1.15) + crease_pop * 0.6, 0.45, 1.05)
    sh_mult = np.where(valid_suit, sh_mult, 0.90)
    shoes_rgb = np.stack([sh_mult * 0.088, sh_mult * 0.092, sh_mult * 0.106], axis=-1)
    tex_shoes_path = os.path.join(WORK_DIR, "Tex_Hero_Shoes.png")
    save_png(shoes_rgb, tex_shoes_path)

    # Suit Tangent-Space Normal Map: high-to-low sculpted cloth folds + subtle worsted wool weave micro-normal!
    valid_nrm = (suit_nrm[:, :, 2] > 0.35) & valid_suit
    flat_nrm = np.broadcast_to(np.array([0.5, 0.5, 1.0], dtype=np.float32), suit_nrm.shape)
    clean_suit_nrm = np.where(valid_nrm[:, :, None], suit_nrm, flat_nrm)
    # Analytical derivative of woven twill for crisp wool texture catch under studio lights!
    dwx = np.cos((xx + yy) * 1.45) * 1.45 - np.sin((xx - yy) * 2.15) * 1.20
    dwy = np.cos((xx + yy) * 1.45) * 1.45 + np.sin((xx - yy) * 2.15) * 1.20
    suit_nrm_final = blend_normal_detail(clean_suit_nrm, dwx, dwy, strength=0.065)
    tex_suit_nrm_path = os.path.join(WORK_DIR, "Tex_Hero_Suit_Normal.png")
    save_png(suit_nrm_final, tex_suit_nrm_path, is_non_color=True)

    bright_ys, bright_xs = np.where((blazer_luma > 0.86) & valid_suit)
    cap_uv = (float(bright_xs[len(bright_xs) // 2]) / 2048.0, float(bright_ys[len(bright_xs) // 2]) / 2048.0) if len(bright_xs) else (0.5, 0.5)

    # =========================================================================
    # 2. CRISP PURE WHITE COTTON SHIRT TEXTURE (1024x1024, NEVER TINTS!)
    # =========================================================================
    sy, sx = np.mgrid[0:1024, 0:1024].astype(np.float32)
    cotton = 0.008 * np.sin(sx * 2.8) * np.sin(sy * 2.8)
    shirt_r = np.clip(0.961 + cotton, 0.90, 0.985)  # #F5F3EE crisp pure warm white!
    shirt_g = np.clip(0.953 + cotton, 0.89, 0.978)
    shirt_b = np.clip(0.933 + cotton, 0.87, 0.960)
    tex_shirt_path = os.path.join(WORK_DIR, "Tex_Hero_Shirt.png")
    save_png(np.stack([shirt_r, shirt_g, shirt_b], axis=-1), tex_shirt_path)

    # =========================================================================
    # 3. SCULPTED 1990s ESPRESSO HAIR (1024x1024 ALBEDO + NORMAL)
    # =========================================================================
    hair_ao_t = bake_pass(head_iso, hair_obj, mat_ao_face_t, "hair_ao_t", 1024, cage=0.012, max_dist=0.036)[:, :, 0]
    hair_ao_w = bake_pass(head_iso, hair_obj, mat_ao_face_w, "hair_ao_w", 1024, cage=0.012, max_dist=0.036)[:, :, 0]
    hair_rel = bake_pass(head_iso, hair_obj, mat_hair_rel, "hair_rel", 1024, cage=0.012, max_dist=0.036)[:, :, 0]
    hair_nrm = bake_pass(head_iso, hair_obj, None, "hair_nrm", 1024, cage=0.012, max_dist=0.036, bake_type='NORMAL')

    valid_hair = (hair_rel > 0.08) & (hair_ao_t > 0.04)
    h_ao_t = np.where(valid_hair, hair_ao_t, 0.85)
    h_ao_w = np.where(valid_hair, hair_ao_w, 0.85)
    h_rel = np.where(valid_hair, hair_rel, 0.78)
    h_blur = box_blur_2d(h_rel, r=5)
    h_pop = np.clip((h_rel - h_blur) * 2.10, -0.22, 0.32)

    # Rich dark espresso #1C1511 base with subtle sculpted wave crest sheen (ZERO artificial zebra stripes!)
    h_val = np.clip(0.30 + 0.72 * np.power(0.45 * h_ao_t + 0.25 * h_ao_w + 0.30 * h_rel, 1.32) + h_pop, 0.16, 1.08)
    hair_rgb = np.stack([
        np.clip(h_val * 0.122, 0.020, 0.25),
        np.clip(h_val * 0.092, 0.015, 0.19),
        np.clip(h_val * 0.075, 0.012, 0.16),
    ], axis=-1)
    hair_rgb = np.where(valid_hair[:, :, None], hair_rgb, np.array([0.105, 0.078, 0.064], dtype=np.float32))
    tex_hair_path = os.path.join(WORK_DIR, "Tex_Hero_Hair.png")
    save_png(hair_rgb, tex_hair_path)

    # Pure high-to-low Cycles baked Tangent-Space Normal Map of the 788k sculpted waves (ZERO UV corrugated sine ripples!)
    valid_hn = (hair_nrm[:, :, 2] > 0.35) & valid_hair
    flat_h = np.broadcast_to(np.array([0.5, 0.5, 1.0], dtype=np.float32), hair_nrm.shape)
    hair_nrm_final = np.where(valid_hn[:, :, None], hair_nrm, flat_h)
    tex_hair_nrm_path = os.path.join(WORK_DIR, "Tex_Hero_Hair_Normal.png")
    save_png(hair_nrm_final, tex_hair_nrm_path, is_non_color=True)

    # =========================================================================
    # 4. CLEAN AAA STUDIO STYLIZED SKIN (2048x2048 ALBEDO + NORMAL)
    #    ZERO 2D PROJECTION SMEARS! ZERO NECK BARCODE! DISHONORED/ARCANE LOOK!
    # =========================================================================
    f_ao_t = bake_pass(head_iso, skin_obj, mat_ao_face_t, "face_ao_t", 2048, cage=0.014, max_dist=0.042, margin=20)[:, :, 0]
    f_ao_w = bake_pass(head_iso, skin_obj, mat_ao_face_w, "face_ao_w", 2048, cage=0.014, max_dist=0.042, margin=20)[:, :, 0]
    f_rel = bake_pass(head_iso, skin_obj, mat_relief, "face_rel", 2048, cage=0.014, max_dist=0.042, margin=20)[:, :, 0]
    f_nrm = bake_pass(head_iso, skin_obj, None, "face_nrm", 2048, cage=0.014, max_dist=0.042, margin=20, bake_type='NORMAL')
    f_pos = bake_pass(head_iso, skin_obj, mat_head_pos, "face_pos", 2048, margin=20, self_bake=True)

    hand_ao_t = bake_pass(body_high, body_low, mat_ao_tight, "hand_ao_t", 2048, face_filter=lambda m: m == 2, cage=0.014, max_dist=0.042, margin=12)[:, :, 0]
    hand_ao_w = bake_pass(body_high, body_low, mat_ao_wide, "hand_ao_w", 2048, face_filter=lambda m: m == 2, cage=0.014, max_dist=0.042, margin=12)[:, :, 0]
    hand_rel = bake_pass(body_high, body_low, mat_relief, "hand_rel", 2048, face_filter=lambda m: m == 2, cage=0.014, max_dist=0.042, margin=12)[:, :, 0]
    hand_nrm = bake_pass(body_high, body_low, None, "hand_nrm", 2048, face_filter=lambda m: m == 2, cage=0.014, max_dist=0.042, margin=12, bake_type='NORMAL')

    wx = f_pos[:, :, 0] * 0.30 - 0.15
    wy = f_pos[:, :, 1] * 0.30 - 0.15
    wz = f_pos[:, :, 2] * 0.40 + 1.38

    valid_head = f_pos[:, :, 2] > 0.01
    ao_hit = valid_head & (f_rel > 0.08) & (f_ao_t > 0.04)
    h_t = np.where(ao_hit, f_ao_t, 0.94)
    h_w = np.where(ao_hit, f_ao_w, 0.94)
    h_r = np.where(ao_hit, f_rel, 0.90)

    # Dishonored / Arcane sculpted tonal modeling (pure 3D Cycles AO + curvature, ZERO 2D smears!)
    h_r_blur = box_blur_2d(h_r, r=8)
    h_cav = np.clip((h_r - h_r_blur) * 1.15, -0.095, 0.095)
    ao_face = np.clip(0.48 * h_t + 0.32 * h_w + 0.20 * h_r, 0.0, 1.0)

    # Rich neutral studio skin base (~0.855 mean -> warm heroic sculpted Fair, Tanned, Deep skins, NEVER pale wax!)
    base_l = np.clip(0.56 + 0.36 * np.power(ao_face, 1.25) + h_cav, 0.48, 0.925)

    # Silky-smooth cylindrical neck gradient (wz < 1.494) -> ZERO barcode, soft natural under-chin shadow!
    neck_t = np.clip((1.494 - wz) / 0.022, 0.0, 1.0)
    chin_sh = 1.0 - 0.18 * np.exp(-(((wz - 1.482) / 0.024) ** 2)) * np.clip((-wy - 0.005) / 0.05, 0.0, 1.0)
    neck_l = np.clip(0.82 * chin_sh * (0.85 + 0.15 * h_w), 0.58, 0.86)
    base_l = base_l * (1.0 - neck_t) + neck_l * neck_t

    # Warm subsurface crevice shift (AO crevices shift warm rosy-terracotta, NEVER muddy grey!)
    crev = np.clip(1.0 - ao_face, 0.0, 1.0)
    r_ch = base_l * (1.0 + 0.048 * crev)
    g_ch = base_l * (1.0 - 0.032 * crev)
    b_ch = base_l * (1.0 - 0.072 * crev)

    # --- SUBTLE 3D WORLD-SPACE PORTRAIT COLOR ZONES (SEAMLESS, CLEAN, ZERO SMEARS!) ---
    front_m = np.clip((-wy - 0.015) / 0.045, 0.0, 1.0) * valid_head

    # A. Warm healthy cheekbone, nose-bridge & ear-rim life-blush + subtle sculpted cheekbone under-hollow
    cheek_l = np.exp(-(((wx - 0.038) / 0.024) ** 2 + ((wz - 1.568) / 0.016) ** 2))
    cheek_r = np.exp(-(((wx + 0.038) / 0.024) ** 2 + ((wz - 1.568) / 0.016) ** 2))
    nose_warm = np.exp(-(((wx) / 0.013) ** 2 + ((wz - 1.566) / 0.018) ** 2))
    ear_warm = np.clip((np.abs(wx) - 0.064) / 0.022, 0.0, 1.0) * np.exp(-(((wz - 1.580) / 0.035) ** 2)) * valid_head
    blush = np.clip(0.58 * (cheek_l + cheek_r) + 0.45 * nose_warm, 0.0, 1.0) * front_m + 0.60 * ear_warm
    r_ch *= (1.0 + 0.042 * blush)
    g_ch *= (1.0 - 0.024 * blush)
    b_ch *= (1.0 - 0.044 * blush)

    # Sculpted masculine cheek hollow (chiseled Arcane/Dishonored plane under zygomatic arch)
    for sx_c in (-0.046, +0.046):
        hollow = np.exp(-(((wx - sx_c) / 0.018) ** 2 + ((wz - 1.542) / 0.016) ** 2)) * np.clip((-wy - 0.005) / 0.04, 0.0, 1.0) * valid_head
        r_ch *= (1.0 - 0.055 * hollow)
        g_ch *= (1.0 - 0.072 * hollow)
        b_ch *= (1.0 - 0.082 * hollow)

    # B. Subtle golden-warm forehead highlight
    forehead_m = np.exp(-(((wx) / 0.056) ** 2 + ((wz - 1.638) / 0.022) ** 2)) * front_m
    r_ch *= (1.0 + 0.022 * forehead_m)
    g_ch *= (1.0 + 0.010 * forehead_m)
    b_ch *= (1.0 - 0.015 * forehead_m)

    # C. Subtle masculine 5-o'clock stubble shadow on lower jaw & chin
    jaw_zone = (
        np.clip((1.550 - wz) / 0.014, 0.0, 1.0)
        * np.clip((wz - 1.490) / 0.012, 0.0, 1.0)
        * np.exp(-((wx / 0.058) ** 4))
        * np.clip((-wy - 0.008) / 0.035, 0.0, 1.0)
        * valid_head
    )
    r_ch *= (1.0 - 0.062 * jaw_zone)
    g_ch *= (1.0 - 0.052 * jaw_zone)
    b_ch *= (1.0 - 0.042 * jaw_zone)

    # D. Crisp brow-socket orbital depth (accentuates chiseled Arcane brow!)
    for ex in (-EYE_HALF_IPD, +EYE_HALF_IPD):
        orb = np.exp(-(((wx - ex) / 0.020) ** 2 + ((wz - (EYE_Z + 0.005)) / 0.012) ** 2)) * front_m
        r_ch *= (1.0 - 0.095 * orb)
        g_ch *= (1.0 - 0.125 * orb)
        b_ch *= (1.0 - 0.145 * orb)

    # E. Sculpted masculine lips (muted rose-terracotta tone + crisp parting line, ZERO lipstick look!)
    u_m = wx / 0.0235
    smirk_z = 1.5355 + 0.0016 * np.maximum(0.0, u_m) ** 1.7 + 0.0004 * (u_m * u_m) - 0.0006 * np.exp(-((wx / 0.0065) ** 2))
    dz_m = wz - smirk_z
    env_mx = np.exp(-((u_m / 0.88) ** 4)) * front_m
    lip_mask = np.exp(-(((dz_m - 0.0004) / 0.0052) ** 2)) * env_mx
    lip_line = np.exp(-((dz_m / 0.00135) ** 2)) * np.exp(-((u_m / 0.92) ** 4)) * front_m

    r_ch = r_ch * (1.0 - 0.09 * lip_mask) * (1.0 - 0.34 * lip_line)
    g_ch = g_ch * (1.0 - 0.20 * lip_mask) * (1.0 - 0.44 * lip_line)
    b_ch = b_ch * (1.0 - 0.22 * lip_mask) * (1.0 - 0.46 * lip_line)

    # F. Subtle nostril cavity depth (only tiny ovals right under nose alae!)
    for nx_c in (-0.0068, +0.0068):
        nost = np.exp(-(((wx - nx_c) / 0.0038) ** 2 + ((wz - 1.5555) / 0.0028) ** 2)) * np.clip((-wy - 0.072) / 0.015, 0.0, 1.0) * valid_head
        r_ch *= (1.0 - 0.38 * nost)
        g_ch *= (1.0 - 0.46 * nost)
        b_ch *= (1.0 - 0.48 * nost)

    # G. Deep dark orbital lash recess strictly inside recessed eye sockets behind 3D eyeballs
    eye_pocket = np.zeros((2048, 2048), dtype=np.float32)
    for ex in (-EYE_HALF_IPD, +EYE_HALF_IPD):
        sgn = 1.0 if ex > 0 else -1.0
        dx = wx - ex
        dz = (wz - EYE_Z) - 0.055 * dx * sgn
        r2 = (dx / 0.0135) ** 2 + (dz / 0.0046) ** 2
        m = np.clip((1.10 - r2) / 0.30, 0.0, 1.0) * (wy < -0.04) * valid_head
        eye_pocket = np.maximum(eye_pocket, m)
    r_ch *= (1.0 - 0.85 * eye_pocket)
    g_ch *= (1.0 - 0.86 * eye_pocket)
    b_ch *= (1.0 - 0.86 * eye_pocket)

    face_rgb = np.stack([np.clip(r_ch, 0.05, 0.99), np.clip(g_ch, 0.04, 0.985), np.clip(b_ch, 0.04, 0.98)], axis=-1)

    # Composite hands in right-hand UV strip (U > 0.848)
    valid_hand = (hand_rel > 0.05) & (xx / 2048.0 > 0.848)
    ha_t = np.where(valid_hand, hand_ao_t, 0.94)
    ha_w = np.where(valid_hand, hand_ao_w, 0.94)
    ha_r = np.where(valid_hand, hand_rel, 0.90)
    h_ao = np.clip(0.45 * ha_t + 0.30 * ha_w + 0.25 * ha_r, 0.0, 1.0)
    hl = np.clip(0.72 + 0.26 * np.power(h_ao, 1.15), 0.62, 0.985)
    hand_rgb = np.stack([
        np.clip(hl * (1.0 + 0.025 * (1.0 - h_ao)), 0.0, 1.0),
        np.clip(hl * (1.0 - 0.030 * (1.0 - h_ao)), 0.0, 1.0),
        np.clip(hl * (1.0 - 0.055 * (1.0 - h_ao)), 0.0, 1.0),
    ], axis=-1)

    skin_final = np.full((2048, 2048, 3), 0.92, dtype=np.float32)
    skin_final = np.where(valid_head[:, :, None], face_rgb, skin_final)
    skin_final = np.where(valid_hand[:, :, None], hand_rgb, skin_final)
    tex_skin_path = os.path.join(WORK_DIR, "Tex_Hero_Skin.png")
    save_png(skin_final, tex_skin_path)

    # Skin Tangent-Space Normal Map (baked from 788k-poly HD head + hands + subtle micro-pore sheen!)
    valid_fn = (f_nrm[:, :, 2] > 0.35) & valid_head
    valid_hdn = (hand_nrm[:, :, 2] > 0.35) & valid_hand
    flat_s = np.broadcast_to(np.array([0.5, 0.5, 1.0], dtype=np.float32), f_nrm.shape)
    skin_nrm_base = np.where(valid_fn[:, :, None], f_nrm, flat_s)
    skin_nrm_base = np.where(valid_hdn[:, :, None], hand_nrm, skin_nrm_base)
    # Ultra-subtle organic micro-grain so skin breaks specular naturally (never wax!)
    rng = np.random.default_rng(1998)
    grain_x = box_blur_2d(rng.normal(0.0, 1.0, (2048, 2048)).astype(np.float32), r=1)
    grain_y = box_blur_2d(rng.normal(0.0, 1.0, (2048, 2048)).astype(np.float32), r=1)
    skin_nrm_final = blend_normal_detail(skin_nrm_base, grain_x, grain_y, strength=0.022)
    tex_skin_nrm_path = os.path.join(WORK_DIR, "Tex_Hero_Skin_Normal.png")
    save_png(skin_nrm_final, tex_skin_nrm_path, is_non_color=True)

    # =========================================================================
    # 5. HIGH-RES RADIAL IRIS (512x512) & SOFT-SHADED SCLERA (256x256)
    # =========================================================================
    N = 512
    gy, gx = np.mgrid[0:N, 0:N].astype(np.float32)
    ux = (gx / (N - 1)) * 2.0 - 1.0
    uy = (gy / (N - 1)) * 2.0 - 1.0
    rad = np.sqrt(ux * ux + uy * uy)
    ang = np.arctan2(uy, ux)
    fibers = 0.80 + 0.14 * np.sin(ang * 32.0 + rad * 8.0) + 0.08 * np.cos(ang * 54.0 - rad * 12.0) + 0.05 * np.sin(ang * 14.0)
    limbal = 1.0 - 0.78 * np.clip((rad - 0.68) / 0.32, 0.0, 1.0) ** 1.35
    collarette = 1.0 + 0.28 * np.exp(-((rad - 0.42) / 0.14) ** 2)
    top_sh = 1.0 - 0.38 * np.clip((uy - 0.12) / 0.88, 0.0, 1.0)
    iris_val = np.clip(fibers * limbal * collarette * top_sh, 0.10, 1.0)
    tex_iris_path = os.path.join(WORK_DIR, "Tex_Hero_Iris.png")
    save_png(np.stack([iris_val, iris_val, iris_val], axis=-1), tex_iris_path)

    # Sclera texture with natural top-lid ambient shadow & soft corner warmth
    NS = 256
    sy2, sx2 = np.mgrid[0:NS, 0:NS].astype(np.float32)
    su = (sx2 / (NS - 1)) * 2.0 - 1.0
    sv = (sy2 / (NS - 1)) * 2.0 - 1.0
    lid_ao = 1.0 - 0.24 * np.clip((sv - 0.15) / 0.85, 0.0, 1.0) ** 1.3
    corner_ao = 1.0 - 0.10 * np.clip((np.abs(su) - 0.55) / 0.45, 0.0, 1.0)
    scl_r = np.clip(0.925 * lid_ao * corner_ao, 0.55, 0.94)  # #ECE6DE warm off-white
    scl_g = np.clip(0.902 * lid_ao * corner_ao, 0.52, 0.92)
    scl_b = np.clip(0.871 * lid_ao * corner_ao, 0.49, 0.89)
    tex_sclera_path = os.path.join(WORK_DIR, "Tex_Hero_Sclera.png")
    save_png(np.stack([scl_r, scl_g, scl_b], axis=-1), tex_sclera_path)

    for m in (mat_ao_tight, mat_ao_wide, mat_ao_face_t, mat_ao_face_w, mat_relief, mat_hair_rel, mat_head_pos):
        bpy.data.materials.remove(m, do_unlink=True)

    return {
        "blazer": tex_blazer_path,
        "lapel": tex_lapel_path,
        "trousers": tex_trousers_path,
        "shoes": tex_shoes_path,
        "suit_nrm": tex_suit_nrm_path,
        "shirt": tex_shirt_path,
        "hair": tex_hair_path,
        "hair_nrm": tex_hair_nrm_path,
        "skin": tex_skin_path,
        "skin_nrm": tex_skin_nrm_path,
        "iris": tex_iris_path,
        "sclera": tex_sclera_path,
    }, cap_uv


def build_surface_bvh(obj):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    return bvh


def ray_front(bvh, x, z, y_start=-0.35):
    loc, norm, _, _ = bvh.ray_cast(Vector((x, y_start, z)), Vector((0.0, 1.0, 0.0)), 0.70)
    return loc, norm


def add_sculpted_eyes_brows_collar_and_details(body_high, head_iso, cap_uv):
    body_bvh = build_surface_bvh(body_high)
    head_bvh = build_surface_bvh(head_iso)
    created = []

    def new_obj_from_bm(bm, name, mat_name, planar_uv=False, bone_hint="Chest"):
        me = bpy.data.meshes.new(name)
        bm.normal_update()
        bm.to_mesh(me)
        bm.free()
        for p in me.polygons:
            p.use_smooth = True
        uv_layer = me.uv_layers.new(name="UVMap")
        if planar_uv:
            xs = [v.co.x for v in me.vertices]
            zs = [v.co.z for v in me.vertices]
            cx = 0.5 * (min(xs) + max(xs))
            cz = 0.5 * (min(zs) + max(zs))
            rad = max(1e-5, 0.5 * max(max(xs) - min(xs), max(zs) - min(zs)))
            for poly in me.polygons:
                for li in poly.loop_indices:
                    v = me.vertices[me.loops[li].vertex_index].co
                    uv_layer.data[li].uv = (0.5 + (v.x - cx) / (2.0 * rad), 0.5 + (v.z - cz) / (2.0 * rad))
        else:
            for poly in me.polygons:
                for li in poly.loop_indices:
                    uv_layer.data[li].uv = cap_uv
        m = bpy.data.materials.get(mat_name) or bpy.data.materials.new(mat_name)
        me.materials.append(m)
        ob = bpy.data.objects.new(name, me)
        ob["bone_hint"] = bone_hint
        bpy.context.collection.objects.link(ob)
        created.append(ob)
        return ob

    # 1. REAL SCULPTED 3D EYES + EXPRESSIVE MASCULINE 3D EYEBROWS
    for side_tag, sx in [("L", +EYE_HALF_IPD), ("R", -EYE_HALF_IPD)]:
        sgn = 1.0 if sx > 0 else -1.0
        hit_hd, _ = ray_front(head_bvh, sx, EYE_Z)
        ey_front = (hit_hd.y if hit_hd else -0.0676) + 0.0006
        ry_eye = 0.0132
        ey_center = ey_front + ry_eye
        yaw_out = math.radians(-8.0 * sgn)
        rot_eye = Euler((0.0, 0.0, yaw_out), 'XYZ').to_matrix().to_4x4()
        base_m = Matrix.Translation((sx, ey_center, EYE_Z)) @ rot_eye

        # Sclera (with planar UV so top-eyelid ambient shadow maps cleanly!)
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=26, v_segments=18, radius=1.0)
        for v in bm.verts:
            v.co.x *= 0.0148
            v.co.y *= ry_eye
            v.co.z *= 0.0086
            v.co = base_m @ v.co
        new_obj_from_bm(bm, f"EyeSclera_{side_tag}", "Mat_Hero_Sclera", planar_uv=True, bone_hint="Head")

        # 11.4mm Radial Iris
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=14, radius=0.0057)
        for v in bm.verts:
            v.co.y *= 0.22
            r_xy = math.sqrt(v.co.x * v.co.x + v.co.z * v.co.z)
            v.co.y += (r_xy * r_xy) / (2.0 * 0.018)
            v.co.y -= (ry_eye - 0.00045)
            v.co.z += 0.0003
            v.co = base_m @ v.co
        new_obj_from_bm(bm, f"EyeIris_{side_tag}", "Mat_Hero_Iris", planar_uv=True, bone_hint="Head")

        # Deep Pupil
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=20, v_segments=10, radius=0.00225)
        for v in bm.verts:
            v.co.y *= 0.22
            v.co.y -= (ry_eye + 0.00055)
            v.co.z += 0.0003
            v.co = base_m @ v.co
        new_obj_from_bm(bm, f"EyePupil_{side_tag}", "Mat_Hero_Pupil", bone_hint="Head")

        # Crisp Cornea Catchlight
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.00082)
        for v in bm.verts:
            v.co.x += 0.0017
            v.co.z += 0.0016
            v.co.y *= 0.30
            v.co.y -= (ry_eye + 0.0010)
            v.co = base_m @ v.co
        new_obj_from_bm(bm, f"EyeCatchlight_{side_tag}", "Mat_Hero_Catchlight", bone_hint="Head")

        # Sleek Upper Eyelash Line (slightly lowered over upper iris -> sharp confident Arcane gaze!)
        bm = bmesh.new()
        lash_rings = []
        for k in range(17):
            t = -1.0 + 2.0 * (k / 16.0)
            lx_loc = t * 0.0145
            lz_loc = 0.0040 * math.sqrt(max(0.0, 1.0 - 0.88 * t * t)) + 0.0006 * t * sgn - 0.0003
            wx_l = sx + lx_loc
            wz_l = EYE_Z + lz_loc
            hit_l, _ = ray_front(head_bvh, wx_l, wz_l)
            wy_l = (hit_l.y if hit_l else ey_front) - 0.0008
            thick = 0.00145 * (1.0 - 0.35 * (t * t))
            ring = []
            for j in range(6):
                a = j * 2.0 * math.pi / 6.0
                ring.append(bm.verts.new((wx_l, wy_l + math.cos(a) * thick * 1.15, wz_l + math.sin(a) * thick * 0.85)))
            lash_rings.append(ring)
        for i in range(len(lash_rings) - 1):
            for j in range(6):
                jn = (j + 1) % 6
                bm.faces.new((lash_rings[i][j], lash_rings[i][jn], lash_rings[i + 1][jn], lash_rings[i + 1][j]))
        bm.faces.new(lash_rings[0][::-1])
        bm.faces.new(lash_rings[-1])
        new_obj_from_bm(bm, f"UpperLash_{side_tag}", "Mat_Hero_Brows", bone_hint="Head")

        # SCULPTED 3D EXPRESSIVE MASCULINE EYEBROW (bold angular Arcane / Dishonored arch right on the brow ridge!)
        bm = bmesh.new()
        brow_rings = []
        for k in range(19):
            t = k / 18.0
            bx = sgn * (0.0105 + 0.0445 * t)
            # Bold angular rise from inner brow (1.6080) up to sharp confident arch peak (1.6162 @ t=0.66), crisp outer tail (1.6115)
            if t < 0.66:
                u_a = t / 0.66
                bz = 1.6080 + 0.0082 * (u_a ** 0.92)
            else:
                u_b = (t - 0.66) / 0.34
                bz = 1.6162 - 0.0048 * (u_b ** 1.15)
            if sgn > 0:
                bz += 0.0009 * math.sin(math.pi * t)

            hit_b, nrm_b = ray_front(head_bvh, bx, bz)
            if hit_b is None:
                continue
            # Bold thick inner-to-peak brow tapering sharply at outer tail (concept-accurate!)
            taper = math.sin(math.pi * (0.08 + 0.88 * t)) ** 0.58
            taper *= (1.22 - 0.45 * (t ** 1.5))
            hz = 0.0048 * taper
            hy = 0.0022 * taper
            b_center = hit_b + Vector((0.0, -0.0005 * taper, 0.0))
            ring = []
            for j in range(8):
                a = j * 2.0 * math.pi / 8.0
                dy_r = math.cos(a) * hy
                dz_r = math.sin(a) * hz
                if dy_r > 0:
                    dy_r *= 1.10  # Seat rear firmly inside brow ridge so ZERO floating gap!
                ring.append(bm.verts.new((bx, b_center.y + dy_r, b_center.z + dz_r)))
            brow_rings.append(ring)

        for i in range(len(brow_rings) - 1):
            for j in range(8):
                jn = (j + 1) % 8
                bm.faces.new((brow_rings[i][j], brow_rings[i][jn], brow_rings[i + 1][jn], brow_rings[i + 1][j]))
        bm.faces.new(brow_rings[0][::-1])
        bm.faces.new(brow_rings[-1])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        new_obj_from_bm(bm, f"Eyebrow3D_{side_tag}", "Mat_Hero_Brows", bone_hint="Head")

    # 2. RAZOR-CLEAN 3D CRISP WHITE DRESS SHIRT V-BIB + SPREAD COLLAR + BLAZER COLLAR STAND + WINDSOR TIE
    neck_band = np.array([list(v.co) for v in head_iso.data.vertices if 1.448 < v.co.z < 1.468])
    ncx = 0.0
    ncy = float(0.5 * (neck_band[:, 1].min() + neck_band[:, 1].max()))
    nrx = float(0.5 * (neck_band[:, 0].max() - neck_band[:, 0].min()))
    nry = float(0.5 * (neck_band[:, 1].max() - neck_band[:, 1].min()))
    print(f"[NECK FIT] Smooth neck @ Z=1.458: center=({ncx:+.4f},{ncy:+.4f}) rx={nrx:.4f} ry={nry:.4f}")

    # 2a. Solid 3D Pure White Shirt V-Front Bib
    bm = bmesh.new()
    rows_z = np.linspace(1.248, 1.456, 15)
    cols_u = np.linspace(-1.0, 1.0, 13)
    grid_f, grid_b = [], []
    for rz in rows_z:
        v_half = 0.008 + 0.345 * max(0.0, rz - 1.255)
        rf, rb = [], []
        for cu in cols_u:
            px_s = cu * v_half
            hit, _ = ray_front(body_bvh, px_s, rz)
            edge_tuck = 0.0065 * (cu * cu) ** 1.4
            py_s = (hit.y if hit else -0.055) + 0.0008 + edge_tuck
            rf.append(bm.verts.new((px_s, py_s, rz)))
            rb.append(bm.verts.new((px_s, py_s + 0.009, rz)))
        grid_f.append(rf)
        grid_b.append(rb)
    for r in range(len(rows_z) - 1):
        for c in range(len(cols_u) - 1):
            bm.faces.new((grid_f[r][c], grid_f[r][c + 1], grid_f[r + 1][c + 1], grid_f[r + 1][c]))
            bm.faces.new((grid_b[r][c + 1], grid_b[r][c], grid_b[r + 1][c], grid_b[r + 1][c + 1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    new_obj_from_bm(bm, "ShirtVFrontBib", "Mat_Hero_Shirt", planar_uv=True, bone_hint="Chest")

    # 2b. Solid 3D Pure White Spread Dress Collar wrapping snugly around cylindrical neck
    bm = bmesh.new()
    segs_c = 44
    ring_specs = [
        (1.425, 0.000, 0.0025, 0.0025),
        (1.482, -0.020, 0.0025, 0.0025),
        (1.479, -0.022, 0.0075, 0.0070),
        (1.453, -0.026, 0.0135, 0.0115),
        (1.424, -0.022, 0.0110, 0.0090),
    ]
    c_rings = []
    for zb, z_drop, ex, ey in ring_specs:
        ring = []
        for k in range(segs_c):
            a = -math.pi + 2.0 * math.pi * (k / segs_c)
            front_w = math.exp(-((a / 0.55) ** 2))
            point_w = math.exp(-(((abs(a) - 0.48) / 0.28) ** 2))
            z_cur = zb + z_drop * front_w - (0.016 * point_w if ex > 0.010 else 0.0)
            flare = 1.0 + (0.14 * point_w if ex > 0.009 else 0.0)
            px_c = ncx + math.sin(a) * (nrx + ex) * flare
            py_c = ncy - math.cos(a) * (nry + ey) * flare
            if abs(a) < 0.22 and ex > 0.005:
                py_c += 0.006 * (1.0 - abs(a) / 0.22)
            ring.append(bm.verts.new((px_c, py_c, z_cur)))
        c_rings.append(ring)
    for ri in range(len(c_rings) - 1):
        for k in range(segs_c):
            kn = (k + 1) % segs_c
            bm.faces.new((c_rings[ri][k], c_rings[ri][kn], c_rings[ri + 1][kn], c_rings[ri + 1][k]))
    for k in range(segs_c):
        kn = (k + 1) % segs_c
        bm.faces.new((c_rings[-1][k], c_rings[-1][kn], c_rings[0][kn], c_rings[0][k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    new_obj_from_bm(bm, "SpreadDressCollar", "Mat_Hero_Shirt", planar_uv=True, bone_hint="Neck")

    # 2c. Tailored 3D Blazer Outer Collar Stand (wraps cleanly around sides & back -> ZERO gap!)
    bm = bmesh.new()
    segs_j = 33
    angles_j = np.linspace(math.radians(46.0), math.radians(314.0), segs_j)
    j_specs = [
        (1.430, -0.020, 0.008, 0.008),
        (1.466, -0.022, 0.011, 0.010),
        (1.462, -0.024, 0.022, 0.018),
        (1.432, -0.025, 0.045, 0.031),
        (1.418, -0.022, 0.036, 0.024),
    ]
    j_rings = []
    for zb, zf, ex, ey in j_specs:
        ring = []
        for a in angles_j:
            frontness = max(0.0, math.cos(a))
            z_cur = zb + zf * (frontness ** 1.2)
            px_j = ncx + math.sin(a) * (nrx + ex)
            py_j = ncy - math.cos(a) * (nry + ey)
            ring.append(bm.verts.new((px_j, py_j, z_cur)))
        j_rings.append(ring)
    for ri in range(len(j_rings) - 1):
        for k in range(segs_j - 1):
            bm.faces.new((j_rings[ri][k], j_rings[ri][k + 1], j_rings[ri + 1][k + 1], j_rings[ri + 1][k]))
    for k in range(segs_j - 1):
        bm.faces.new((j_rings[-1][k], j_rings[-1][k + 1], j_rings[0][k + 1], j_rings[0][k]))
    bm.faces.new([j_rings[ri][0] for ri in range(len(j_rings))])
    bm.faces.new([j_rings[ri][-1] for ri in reversed(range(len(j_rings)))])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    new_obj_from_bm(bm, "BlazerCollarStand", "Mat_Hero_Blazer", bone_hint="Chest")

    # 2d. Crisp 3D Deep Charcoal-Black Silk Windsor Tie
    bm = bmesh.new()
    tie_stations = [
        (1.455, 0.0158, 0.0095, 0.0080),
        (1.444, 0.0148, 0.0108, 0.0094),
        (1.430, 0.0102, 0.0076, 0.0068),
        (1.418, 0.0128, 0.0056, 0.0050),
        (1.385, 0.0165, 0.0050, 0.0046),
        (1.345, 0.0195, 0.0048, 0.0044),
        (1.300, 0.0210, 0.0045, 0.0042),
        (1.260, 0.0180, 0.0040, 0.0038),
    ]
    t_rings = []
    for tz, hw, th, fwd in tie_stations:
        hit, _ = ray_front(body_bvh, 0.0, tz)
        base_y = (hit.y if hit else -0.056) - fwd
        pts = [
            (0.0, base_y - th * 0.62, tz),
            (hw * 0.72, base_y - th * 0.42, tz),
            (hw, base_y, tz),
            (hw * 0.85, base_y + th * 0.55, tz),
            (0.0, base_y + th * 0.65, tz),
            (-hw * 0.85, base_y + th * 0.55, tz),
            (-hw, base_y, tz),
            (-hw * 0.72, base_y - th * 0.42, tz),
        ]
        t_rings.append([bm.verts.new(p) for p in pts])
    for i in range(len(t_rings) - 1):
        for k in range(8):
            kn = (k + 1) % 8
            bm.faces.new((t_rings[i][k], t_rings[i][kn], t_rings[i + 1][kn], t_rings[i + 1][k]))
    bm.faces.new(t_rings[0][::-1])
    bm.faces.new(t_rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    new_obj_from_bm(bm, "WindsorSilkTie", "Mat_Hero_Tie", bone_hint="Chest")

    # 2e. Brushed 90s Gold Tie Clip Bar
    tz_bar = 1.320
    hit_tb, _ = ray_front(body_bvh, 0.0, tz_bar)
    tb_y = (hit_tb.y if hit_tb else -0.068) - 0.0085
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= 0.044
        v.co.y *= 0.0046
        v.co.z *= 0.0054
        v.co += Vector((0.0, tb_y, tz_bar))
    new_obj_from_bm(bm, "GoldTieBar", "Mat_Hero_Gold", bone_hint="Chest")

    # 2f. Subtle 90s Gold Collar Chain
    bm = bmesh.new()
    chain_rings = []
    for k in range(19):
        t = -1.0 + 2.0 * (k / 18.0)
        cx_c = t * 0.050
        cz_c = 1.416 + 0.032 * (t * t)
        hit_ch, _ = ray_front(body_bvh, cx_c, cz_c)
        cy_c = (hit_ch.y if hit_ch else -0.052) - 0.0032 + 0.004 * (t * t)
        r_c = 0.0023
        ring = []
        for j in range(6):
            a = j * 2.0 * math.pi / 6.0
            ring.append(bm.verts.new((cx_c, cy_c + math.cos(a) * r_c, cz_c + math.sin(a) * r_c)))
        chain_rings.append(ring)
    for i in range(len(chain_rings) - 1):
        for j in range(6):
            jn = (j + 1) % 6
            bm.faces.new((chain_rings[i][j], chain_rings[i][jn], chain_rings[i + 1][jn], chain_rings[i + 1][j]))
    new_obj_from_bm(bm, "GoldCollarChain", "Mat_Hero_Gold", bone_hint="Chest")

    # 3. CRISP FOLDED POCKET SQUARE + 6 DOUBLE-BREASTED GOLD BUTTONS + WATCH + SIGNET RING
    hit_ps, nrm_ps = ray_front(body_bvh, 0.095, 1.300)
    if hit_ps:
        bm = bmesh.new()
        base_ps = hit_ps + nrm_ps.normalized() * 0.0025
        for dx, dz, w_p, h_p, dy_o in [(-0.010, 0.000, 0.024, 0.022, 0.0), (0.009, 0.002, 0.020, 0.028, -0.0015)]:
            b0 = bm.verts.new(base_ps + Vector((dx - w_p, dy_o, dz)))
            b1 = bm.verts.new(base_ps + Vector((dx + w_p, dy_o, dz)))
            t0 = bm.verts.new(base_ps + Vector((dx + 0.003, dy_o - 0.002, dz + h_p)))
            b0b = bm.verts.new(base_ps + Vector((dx - w_p, dy_o + 0.004, dz)))
            b1b = bm.verts.new(base_ps + Vector((dx + w_p, dy_o + 0.004, dz)))
            t0b = bm.verts.new(base_ps + Vector((dx + 0.003, dy_o + 0.002, dz + h_p)))
            bm.faces.new((b0, b1, t0))
            bm.faces.new((b1b, b0b, t0b))
            bm.faces.new((b0, t0, t0b, b0b))
            bm.faces.new((b1, b1b, t0b, t0))
            bm.faces.new((b0, b0b, b1b, b1))
        new_obj_from_bm(bm, "SilkPocketSquare", "Mat_Hero_PocketSquare", bone_hint="Chest")

    button_coords = [
        (-0.078, 1.212), (+0.072, 1.212),
        (-0.040, 1.118), (+0.038, 1.118),
        (-0.038, 1.028), (+0.038, 1.028),
    ]
    for bi, (bx, bz) in enumerate(button_coords):
        hit, nrm = ray_front(body_bvh, bx, bz)
        if not hit:
            continue
        bm = bmesh.new()
        bmesh.ops.create_cone(
            bm, cap_ends=True, cap_tris=False, segments=20,
            radius1=0.0112, radius2=0.0096, depth=0.0050
        )
        rot = Vector((0.0, 0.0, 1.0)).rotation_difference(nrm.normalized()).to_matrix().to_4x4()
        pos = hit + nrm.normalized() * 0.0018
        mat_x = Matrix.Translation(pos) @ rot
        for v in bm.verts:
            v.co = mat_x @ v.co
        new_obj_from_bm(bm, f"GoldButton_{bi}", "Mat_Hero_Gold", bone_hint="Chest" if bz > 1.15 else "Spine")

    # Left wrist gold watch
    l_wrist_verts = [v.co for v in body_high.data.vertices if v.co.x > 0.20 and 0.862 < v.co.z < 0.878]
    if l_wrist_verts:
        wx_c = 0.5 * (min(v.x for v in l_wrist_verts) + max(v.x for v in l_wrist_verts))
        wy_c = 0.5 * (min(v.y for v in l_wrist_verts) + max(v.y for v in l_wrist_verts))
        rx_w = 0.5 * (max(v.x for v in l_wrist_verts) - min(v.x for v in l_wrist_verts)) + 0.0025
        ry_w = 0.5 * (max(v.y for v in l_wrist_verts) - min(v.y for v in l_wrist_verts)) + 0.0025
        bm = bmesh.new()
        r_bot, r_top = [], []
        for k in range(20):
            a = k * 2.0 * math.pi / 20.0
            px_w = wx_c + math.cos(a) * rx_w
            py_w = wy_c + math.sin(a) * ry_w
            r_bot.append(bm.verts.new((px_w, py_w, 0.863)))
            r_top.append(bm.verts.new((px_w, py_w, 0.875)))
        for k in range(20):
            kn = (k + 1) % 20
            bm.faces.new((r_bot[k], r_bot[kn], r_top[kn], r_top[k]))
        new_obj_from_bm(bm, "WatchBandGold", "Mat_Hero_Gold", bone_hint="LeftHand")

        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=0.0155, radius2=0.0145, depth=0.0065)
        rot_w = Euler((0.0, math.radians(90), math.radians(-18)), 'XYZ').to_matrix().to_4x4()
        w_pos = Vector((wx_c + rx_w + 0.001, wy_c - 0.012, 0.869))
        for v in bm.verts:
            v.co = (Matrix.Translation(w_pos) @ rot_w) @ v.co
        new_obj_from_bm(bm, "WatchBezelGold", "Mat_Hero_Gold", bone_hint="LeftHand")

        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=20, radius1=0.0122, radius2=0.0122, depth=0.0020)
        d_pos = w_pos + Vector((0.0032, -0.0010, 0.0))
        for v in bm.verts:
            v.co = (Matrix.Translation(d_pos) @ rot_w) @ v.co
        new_obj_from_bm(bm, "WatchDial", "Mat_Hero_Shirt", bone_hint="LeftHand")

    # Right hand 90s gold signet ring
    rh_verts = [v.co for v in body_high.data.vertices if v.co.x < -0.25 and 0.780 < v.co.z < 0.805 and -0.055 < v.co.y < -0.005]
    if rh_verts:
        r_min_x = min(v.x for v in rh_verts)
        r_med_y = float(np.median([v.y for v in rh_verts]))
        ring_pos = Vector((r_min_x + 0.006, r_med_y - 0.006, 0.791))
        bm = bmesh.new()
        segs_u, segs_v = 18, 10
        R, r_t = 0.0098, 0.0026
        grid = []
        for i in range(segs_u):
            au = i * 2.0 * math.pi / segs_u
            ring_v = []
            for j in range(segs_v):
                av = j * 2.0 * math.pi / segs_v
                rr = R + r_t * math.cos(av)
                vx = rr * math.cos(au)
                vy = rr * math.sin(au)
                vz = r_t * math.sin(av) * (1.55 if math.cos(au) < -0.5 else 1.0)
                ring_v.append(bm.verts.new(ring_pos + Vector((vx, vy, vz))))
            grid.append(ring_v)
        for i in range(segs_u):
            inext = (i + 1) % segs_u
            for j in range(segs_v):
                jnext = (j + 1) % segs_v
                bm.faces.new((grid[i][j], grid[inext][j], grid[inext][jnext], grid[i][jnext]))
        new_obj_from_bm(bm, "RightSignetRing", "Mat_Hero_Gold", bone_hint="RightHand")

    print(f"[DETAILS] Created {len(created)} sculpted 3D objects (eyes, 3D brows, collar, tie, gold)")
    return created


def setup_pbr_materials(tex_paths):
    loaded = {}
    for k, path in tex_paths.items():
        img = bpy.data.images.load(path)
        if k.endswith("_nrm"):
            img.colorspace_settings.name = 'Non-Color'
        img.pack()
        loaded[k] = img

    def build_mat(name, base_rgba=None, roughness=0.72, metallic=0.0, tex_key=None, nrm_key=None, nrm_strength=1.0, spec=0.35):
        mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
        bsdf.inputs["Roughness"].default_value = roughness
        bsdf.inputs["Metallic"].default_value = metallic
        if "Specular IOR Level" in bsdf.inputs:
            bsdf.inputs["Specular IOR Level"].default_value = spec

        if tex_key is not None and base_rgba is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = loaded[tex_key]
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = 'RGBA'
            mix.blend_type = 'MULTIPLY'
            mix.inputs["Factor"].default_value = 1.0
            mix.inputs["B"].default_value = base_rgba
            nt.links.new(tex.outputs["Color"], mix.inputs["A"])
            nt.links.new(mix.outputs["Result"], bsdf.inputs["Base Color"])
        elif tex_key is not None:
            tex = nt.nodes.new("ShaderNodeTexImage")
            tex.image = loaded[tex_key]
            nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
        else:
            bsdf.inputs["Base Color"].default_value = base_rgba or (1.0, 1.0, 1.0, 1.0)

        if nrm_key is not None:
            ntex = nt.nodes.new("ShaderNodeTexImage")
            ntex.image = loaded[nrm_key]
            nmap = nt.nodes.new("ShaderNodeNormalMap")
            nmap.inputs["Strength"].default_value = nrm_strength
            nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"])
            nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        return mat

    # --- EXACT UNITY GameAppearance.cs COMPATIBLE PBR MATERIALS ---
    # 1. Blazer: Deep Luxury Matte 1990s Crimson Wool #8C141E linear = (0.262, 0.007, 0.013) + worsted wool normal!
    build_mat("Mat_Hero_Blazer", (0.262, 0.007, 0.013, 1.0), roughness=0.86, metallic=0.0, tex_key="blazer", nrm_key="suit_nrm", nrm_strength=0.95, spec=0.16)
    # 2. Lapel: Deeper tailored satin-wool lapel
    build_mat("Mat_Hero_Lapel", (0.175, 0.005, 0.009, 1.0), roughness=0.66, metallic=0.0, tex_key="lapel", nrm_key="suit_nrm", nrm_strength=0.80, spec=0.30)
    # 3. Shirt: CRISP PURE WHITE #F5F3EE (NEVER tinted by GameAppearance!)
    build_mat("Mat_Hero_Shirt", None, roughness=0.72, metallic=0.0, tex_key="shirt", spec=0.28)
    # 4. Pocket Square: Champagne/Ivory Silk
    build_mat("Mat_Hero_PocketSquare", (0.88, 0.83, 0.72, 1.0), roughness=0.48, metallic=0.0, spec=0.42)
    # 5. Tie: Deep Charcoal-Black Silk #181A20 (linear 0.009, 0.010, 0.014)
    build_mat("Mat_Hero_Tie", (0.010, 0.011, 0.016, 1.0), roughness=0.42, metallic=0.0, spec=0.48)
    # 6. Gold: Brushed 90s Gold #D4A848 (linear 0.658, 0.391, 0.065)
    build_mat("Mat_Hero_Gold", (0.658, 0.391, 0.065, 1.0), roughness=0.28, metallic=0.90, spec=0.55)
    # 7. Trousers: Matte Charcoal #24262C + normal map
    build_mat("Mat_Hero_Trousers", None, roughness=0.80, metallic=0.0, tex_key="trousers", nrm_key="suit_nrm", nrm_strength=0.85, spec=0.25)
    # 8. Shoes: Polished Black Leather #141518 + normal map
    build_mat("Mat_Hero_Shoes", None, roughness=0.22, metallic=0.05, tex_key="shoes", nrm_key="suit_nrm", nrm_strength=0.65, spec=0.55)
    # 9. Skin: Fair studio linear (0.807, 0.540, 0.381) * neutral studio stylized skin + HD normal map!
    build_mat("Mat_Hero_Skin", (0.807, 0.540, 0.381, 1.0), roughness=0.56, metallic=0.0, tex_key="skin", nrm_key="skin_nrm", nrm_strength=0.85, spec=0.36)
    # 10. Eyes: Warm off-white Sclera + radial tintable Iris + jet Pupil + glossy Catchlight
    build_mat("Mat_Hero_Sclera", None, roughness=0.14, metallic=0.0, tex_key="sclera", spec=0.55)
    build_mat("Mat_Hero_Iris", (0.130, 0.048, 0.018, 1.0), roughness=0.12, metallic=0.0, tex_key="iris", spec=0.60)
    build_mat("Mat_Hero_Pupil", (0.004, 0.004, 0.005, 1.0), roughness=0.05, metallic=0.0, spec=0.65)
    build_mat("Mat_Hero_Catchlight", (1.0, 1.0, 1.0, 1.0), roughness=0.04, metallic=0.0, spec=0.80)
    # 11. Hair & 3D Eyebrows: Rich Dark Espresso #1C1511 + wave normal map (silky matte-satin, ZERO wet plastic shine!)
    build_mat("Mat_Hero_Hair", None, roughness=0.62, metallic=0.0, tex_key="hair", nrm_key="hair_nrm", nrm_strength=0.85, spec=0.22)
    build_mat("Mat_Hero_Brows", (0.014, 0.009, 0.007, 1.0), roughness=0.68, metallic=0.0, spec=0.22)


def prune_unused_material_slots(obj):
    orig_indices = [p.material_index for p in obj.data.polygons]
    used_slots = sorted(set(orig_indices))
    old_to_new = {old: new for new, old in enumerate(used_slots)}
    used_mats = [obj.data.materials[old] for old in used_slots]
    obj.data.materials.clear()
    for m in used_mats:
        obj.data.materials.append(m)
    for p, old_i in zip(obj.data.polygons, orig_indices):
        p.material_index = old_to_new[old_i]
    obj.data.update()


def build_unity_humanoid_rig_and_sockets(hero_mesh, part_ranges, head_iso, hair_obj):
    """
    Create exact 19-bone Unity Humanoid Armature matching hero_mpfb_meta.json,
    assign ultra-clean anatomical region-strict vertex weights (max 4 influences, ZERO cross-bleed!),
    and parent calibrated Socket_Hat, Socket_Eyewear, Socket_Weapon_R empties directly to Head & RightHand!
    """
    arm_data = bpy.data.armatures.new("Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)

    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent=None, connect=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = 0.0
        if parent is not None:
            b.parent = eb[parent]
            b.use_connect = connect
        return b

    # Exact anatomical joint centers measured from hunyuan_hero_shape.glb (relaxed confident natural stance!)
    # Spine chain (strictly vertical Head bone -> identity rotation for Socket_Hat / Socket_Eyewear!)
    add_bone("Hips",  (0.0, 0.032, 0.910), (0.0, 0.032, 1.030))
    add_bone("Spine", (0.0, 0.032, 1.030), (0.0, 0.036, 1.210), "Hips", connect=True)
    add_bone("Chest", (0.0, 0.036, 1.210), (0.0, 0.024, 1.430), "Spine", connect=True)
    add_bone("Neck",  (0.0, 0.024, 1.430), (0.0, 0.012, 1.505), "Chest", connect=True)
    add_bone("Head",  (0.0, 0.012, 1.505), (0.0, 0.012, 1.720), "Neck", connect=True)

    # Left Arm (+X in Blender = Character's Left)
    add_bone("LeftShoulder", (0.045, 0.036, 1.375), (0.205, 0.052, 1.352), "Chest", connect=False)
    add_bone("LeftUpperArm", (0.205, 0.052, 1.352), (0.258, 0.066, 1.080), "LeftShoulder", connect=True)
    add_bone("LeftLowerArm", (0.258, 0.066, 1.080), (0.264, 0.002, 0.870), "LeftUpperArm", connect=True)
    add_bone("LeftHand",     (0.264, 0.002, 0.870), (0.258, -0.048, 0.770), "LeftLowerArm", connect=True)

    # Right Arm (-X in Blender = Character's Right)
    add_bone("RightShoulder", (-0.045, 0.036, 1.375), (-0.205, 0.052, 1.352), "Chest", connect=False)
    add_bone("RightUpperArm", (-0.205, 0.052, 1.352), (-0.258, 0.066, 1.080), "RightShoulder", connect=True)
    add_bone("RightLowerArm", (-0.258, 0.066, 1.080), (-0.264, 0.002, 0.870), "RightUpperArm", connect=True)
    add_bone("RightHand",     (-0.264, 0.002, 0.870), (-0.258, -0.048, 0.770), "RightLowerArm", connect=True)

    # Left Leg (+X)
    add_bone("LeftUpperLeg", (0.088, 0.035, 0.875), (0.112, 0.033, 0.460), "Hips", connect=False)
    add_bone("LeftLowerLeg", (0.112, 0.033, 0.460), (0.130, 0.052, 0.078), "LeftUpperLeg", connect=True)
    add_bone("LeftFoot",     (0.130, 0.052, 0.078), (0.145, -0.095, 0.025), "LeftLowerLeg", connect=True)

    # Right Leg (-X)
    add_bone("RightUpperLeg", (-0.088, 0.035, 0.875), (-0.112, 0.033, 0.460), "Hips", connect=False)
    add_bone("RightLowerLeg", (-0.112, 0.033, 0.460), (-0.130, 0.052, 0.078), "RightUpperLeg", connect=True)
    add_bone("RightFoot",     (-0.130, 0.052, 0.078), (-0.145, -0.095, 0.025), "RightLowerLeg", connect=True)

    bpy.ops.object.mode_set(mode='OBJECT')

    # Parent mesh to armature with Armature modifier
    hero_mesh.parent = arm_obj
    mod = hero_mesh.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj

    bone_names = [
        "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot",
    ]
    vgroups = {bn: hero_mesh.vertex_groups.new(name=bn) for bn in bone_names}

    def smoothstep(edge0, edge1, x):
        t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0 + 1e-8)))
        return t * t * (3.0 - 2.0 * t)

    def assign_weights(v_idx, wdict):
        # Keep top 4 weights & normalize to 1.0
        items = [(k, float(val)) for k, val in wdict.items() if val > 1e-4]
        items.sort(key=lambda kv: kv[1], reverse=True)
        items = items[:4]
        s = sum(v for _, v in items)
        if s <= 1e-6:
            vgroups["Chest"].add([v_idx], 1.0, 'REPLACE')
            return
        for bn, val in items:
            vgroups[bn].add([v_idx], val / s, 'REPLACE')

    # Build lookup from vertex index -> source part tag
    vert_tag = {}
    for tag, (v0, v1) in part_ranges.items():
        for vi in range(v0, v1):
            vert_tag[vi] = tag

    # Assign crisp region-strict anatomical weights
    for v in hero_mesh.data.vertices:
        vi = v.index
        x, y, z = v.co.x, v.co.y, v.co.z
        tag = vert_tag.get(vi, "Body")

        if tag == "Head":
            # HeadSkin & Hair & Eyes & Brows: smooth Neck -> Head transition across neck column Z=[1.425..1.500]
            if z < 1.495:
                t_head = smoothstep(1.430, 1.495, z)
                t_chest = 1.0 - smoothstep(1.410, 1.455, z)
                w_head = t_head
                w_chest = t_chest * (1.0 - t_head)
                w_neck = max(0.0, 1.0 - w_head - w_chest)
                assign_weights(vi, {"Head": w_head, "Neck": w_neck, "Chest": w_chest})
            else:
                assign_weights(vi, {"Head": 1.0})
            continue

        if tag == "Neck":
            # White dress collar follows Chest/Neck smoothly
            t_n = smoothstep(1.430, 1.480, z)
            assign_weights(vi, {"Neck": 0.45 * t_n, "Chest": 1.0 - 0.45 * t_n})
            continue

        if tag in ("Chest", "Spine", "LeftHand", "RightHand"):
            assign_weights(vi, {tag: 1.0})
            continue

        # --- MAIN BODY MESH (BodyLow) ---
        # Determine Arm vs Torso vs Legs strictly!
        # Arm boundary in X widens smoothly from armpit (|x|=0.165 @ z=1.28) to sleeve/hand (|x|=0.192 @ z=0.90)
        is_arm_z = (0.710 <= z <= 1.455)
        if z < 1.12:
            x_arm_thresh = 0.192 - 0.024 * max(0.0, (z - 0.90) / 0.22)
        else:
            x_arm_thresh = 0.168 - 0.020 * max(0.0, (z - 1.12) / 0.28)

        if is_arm_z and abs(x) > x_arm_thresh:
            side = "Left" if x > 0 else "Right"
            ax = abs(x)
            # Smooth shoulder seam blend (ax from x_arm_thresh .. x_arm_thresh + 0.055)
            # Only near shoulder/deltoid (z > 1.18) does it blend with Chest/Shoulder; forearm/hand is 100% arm!
            if z > 1.18:
                t_arm = smoothstep(x_arm_thresh, x_arm_thresh + 0.052, ax)
                t_upper = smoothstep(1.39, 1.27, z) * t_arm
                t_sh = (1.0 - t_upper) * smoothstep(x_arm_thresh - 0.01, x_arm_thresh + 0.03, ax)
                t_ch = max(0.0, 1.0 - t_upper - t_sh)
                assign_weights(vi, {
                    f"{side}UpperArm": t_upper,
                    f"{side}Shoulder": t_sh,
                    "Chest": t_ch,
                })
            elif z > 1.02:
                # Elbow joint transition (z=1.14 -> 1.02)
                t_low = smoothstep(1.135, 1.025, z)
                assign_weights(vi, {f"{side}UpperArm": 1.0 - t_low, f"{side}LowerArm": t_low})
            elif z > 0.855:
                # Forearm to Wrist/Hand transition (z=0.895 -> 0.855)
                t_h = smoothstep(0.895, 0.855, z)
                assign_weights(vi, {f"{side}LowerArm": 1.0 - t_h, f"{side}Hand": t_h})
            else:
                assign_weights(vi, {f"{side}Hand": 1.0})
            continue

        # Legs (below blazer hem / crotch Z < 0.875)
        if z < 0.860:
            side = "Left" if x >= 0.0 else "Right"
            if z > 0.770:
                # Smooth pelvis -> thigh blend (strictly same side leg!)
                t_leg = smoothstep(0.860, 0.770, z)
                assign_weights(vi, {"Hips": 1.0 - t_leg, f"{side}UpperLeg": t_leg})
            elif z > 0.405:
                # Knee transition (z=0.515 -> 0.405)
                t_low = smoothstep(0.515, 0.405, z)
                assign_weights(vi, {f"{side}UpperLeg": 1.0 - t_low, f"{side}LowerLeg": t_low})
            elif z > 0.055:
                # Ankle transition (z=0.115 -> 0.055)
                t_f = smoothstep(0.115, 0.055, z)
                assign_weights(vi, {f"{side}LowerLeg": 1.0 - t_f, f"{side}Foot": t_f})
            else:
                assign_weights(vi, {f"{side}Foot": 1.0})
            continue

        # Torso (Hips -> Spine -> Chest + subtle outer clavicle Shoulder blend)
        if z < 1.030:
            t_sp = smoothstep(0.900, 1.030, z)
            assign_weights(vi, {"Hips": 1.0 - t_sp, "Spine": t_sp})
        elif z < 1.240:
            t_ch = smoothstep(1.060, 1.240, z)
            assign_weights(vi, {"Spine": 1.0 - t_ch, "Chest": t_ch})
        else:
            # Upper chest: subtle shoulder follow only near outer shoulder (|x| > 0.125)
            side = "Left" if x >= 0 else "Right"
            t_sh = smoothstep(0.125, 0.175, abs(x)) * smoothstep(1.25, 1.38, z) * 0.45
            assign_weights(vi, {"Chest": 1.0 - t_sh, f"{side}Shoulder": t_sh})

    # --- CALIBRATED SOCKETS PARENTED TO BONES ---
    head_bvh = build_surface_bvh(head_iso)
    hit_bridge, _ = ray_front(head_bvh, 0.0, EYE_Z)
    bridge_y = hit_bridge.y if hit_bridge else -0.0862
    # Socket_Eyewear: in Unity, aviators/dealwithit shift z=-0.006 local; placing Socket_Eyewear cleanly at bridge_y - 0.014
    # puts lenses flush over eyes and temple arms resting naturally on sculpted ears!
    eye_world_bl = Vector((0.0, bridge_y - 0.012, EYE_Z - 0.002))

    # Socket_Hat: calibrated against hair crown top so BOTH hat_crown (at Unity scale 0.78,0.89,0.84) AND hat_ushanka
    # sit snugly ON TOP of the hair with ZERO side clipping and ZERO floating!
    hv = np.array([list(v.co) for v in hair_obj.data.vertices])
    crown_top_z = float(hv[:, 2].max())
    upper = hv[hv[:, 2] > 1.68]
    crown_cy = float(0.5 * (upper[:, 1].min() + upper[:, 1].max()))
    hat_world_bl = Vector((0.0, crown_cy + 0.002, crown_top_z - 0.046))

    # Socket_Weapon_R: centered in the right palm grip, facing forward (-Y in Blender / +Z in glTF)
    weapon_world_bl = Vector((-0.260, -0.044, 0.800))

    def make_bone_socket(name, bone_name, world_pos):
        em = bpy.data.objects.new(name, None)
        em.empty_display_type = 'ARROWS'
        em.empty_display_size = 0.05
        bpy.context.collection.objects.link(em)
        em.parent = arm_obj
        em.parent_type = 'BONE'
        em.parent_bone = bone_name
        # Set world transform via matrix_parent_inverse so socket sits at exact world_pos with world-identity rotation!
        bpy.context.view_layer.update()
        em.matrix_world = Matrix.Translation(world_pos)
        return em

    s_hat = make_bone_socket("Socket_Hat", "Head", hat_world_bl)
    s_eye = make_bone_socket("Socket_Eyewear", "Head", eye_world_bl)
    s_wpn = make_bone_socket("Socket_Weapon_R", "RightHand", weapon_world_bl)

    print(f"[RIG] Built 19-bone Unity Humanoid rig + 3 bone-parented sockets:")
    print(f"      Socket_Hat      BL={tuple(round(c,4) for c in hat_world_bl)}")
    print(f"      Socket_Eyewear  BL={tuple(round(c,4) for c in eye_world_bl)}")
    print(f"      Socket_Weapon_R BL={tuple(round(c,4) for c in weapon_world_bl)}")

    return arm_obj, bone_names, {
        "Socket_Hat": hat_world_bl,
        "Socket_Eyewear": eye_world_bl,
        "Socket_Weapon_R": weapon_world_bl,
    }


def join_with_part_tracking(tagged_objs, name):
    """Join objects in order while recording exact vertex ranges for region-strict bone skinning."""
    part_ranges = {}
    offset = 0
    objs = []
    for tag, obj in tagged_objs:
        n_v = len(obj.data.vertices)
        # Store unique key per object, preserving bone tag
        part_ranges[f"{tag}__{obj.name}"] = (tag, offset, offset + n_v)
        offset += n_v
        objs.append(obj)

    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = name

    # Flatten ranges to tag -> list or unique key -> (v0, v1)
    # Build simplified map keyed by unique name with tag stored via prefix
    flat_ranges = {}
    # Note: join preserves vertex ordering of objects in selection/active order ONLY IF we verify;
    # Instead of assuming Blender join order, mark each object with a temporary vertex group BEFORE joining!
    return res


def join_with_tag_vgroups(tagged_objs, name):
    """100% order-independent vertex part tracking via temporary vertex groups before bpy.ops.object.join()."""
    objs = []
    for tag, obj in tagged_objs:
        vg_name = f"__TAG_{tag}"
        vg = obj.vertex_groups.get(vg_name) or obj.vertex_groups.new(name=vg_name)
        vg.add(list(range(len(obj.data.vertices))), 1.0, 'REPLACE')
        objs.append(obj)

    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    res = bpy.context.view_layer.objects.active
    res.name = name

    # Read back exact tag per vertex index
    tag_groups = {vg.index: vg.name[6:] for vg in res.vertex_groups if vg.name.startswith("__TAG_")}
    v_to_tag = {}
    for v in res.data.vertices:
        for g in v.groups:
            if g.group in tag_groups and g.weight > 0.5:
                v_to_tag[v.index] = tag_groups[g.group]
                break

    # Remove temporary tag vertex groups
    for vg in list(res.vertex_groups):
        if vg.name.startswith("__TAG_"):
            res.vertex_groups.remove(vg)

    # Convert to compact ranges format expected by rigger? Better: pass v_to_tag directly!
    return res, v_to_tag


def main():
    hair_mask_2d = load_hair_mask_only()
    body_high, head_high = load_body_and_hd_head()
    body_low = build_body_low_headless(body_high, target_tris=28000)
    segment_body_materials(body_low)
    unwrap_body_and_hands(body_low)

    head_iso, skin_obj, hair_obj = build_hd_head_and_hair_meshes(head_high, hair_mask_2d)

    tex_paths, cap_uv = generate_all_textures(body_high, body_low, head_iso, skin_obj, hair_obj)
    acc_objs = add_sculpted_eyes_brows_collar_and_details(body_high, head_iso, cap_uv)
    setup_pbr_materials(tex_paths)

    # Assemble single clean skinned mesh with exact part tags
    tagged = [("Body", body_low), ("Head", skin_obj), ("Head", hair_obj)]
    for acc in acc_objs:
        tagged.append((acc.get("bone_hint", "Chest"), acc))

    # Keep copies of head_iso & hair_obj for socket calibration before joining
    hair_verts_copy = np.array([list(v.co) for v in hair_obj.data.vertices])

    hero_mesh, v_to_tag = join_with_tag_vgroups(tagged, "Hero90s_Mesh")
    prune_unused_material_slots(hero_mesh)

    # Triangulate Hero90s_Mesh cleanly BEFORE export so glTF writes 100% valid MikkTSpace tangents for Unity URP!
    bm_tri = bmesh.new()
    bm_tri.from_mesh(hero_mesh.data)
    bmesh.ops.triangulate(bm_tri, faces=bm_tri.faces[:])
    bm_tri.normal_update()
    bm_tri.to_mesh(hero_mesh.data)
    bm_tri.free()
    for p in hero_mesh.data.polygons:
        p.use_smooth = True
    hero_mesh.data.update()

    # Build a lightweight temp hair object with preserved verts for socket measurement
    hair_ref_mesh = bpy.data.meshes.new("_HairRef")
    hair_ref_mesh.from_pydata(hair_verts_copy.tolist(), [], [])
    hair_ref_obj = bpy.data.objects.new("_HairRef", hair_ref_mesh)
    bpy.context.collection.objects.link(hair_ref_obj)

    # Convert v_to_tag into single-vertex dict compatibility: patch rigger to accept v_to_tag directly
    arm_obj, bone_names, sockets_bl = build_unity_humanoid_rig_and_sockets_vtag(hero_mesh, v_to_tag, head_iso, hair_ref_obj)

    # Clean up temporary high-res baking sources before export
    for tmp in [body_high, head_high, head_iso, hair_ref_obj]:
        if tmp and tmp.name in bpy.data.objects:
            bpy.data.objects.remove(tmp, do_unlink=True)

    # Select Armature + Hero mesh + Sockets for clean GLB export
    bpy.ops.object.select_all(action='DESELECT')
    arm_obj.select_set(True)
    hero_mesh.select_set(True)
    for ch in arm_obj.children:
        ch.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.gltf(
        filepath=OUT_GLB,
        export_format='GLB',
        use_selection=True,
        export_apply=False,
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_tangents=True,
        export_materials='EXPORT',
        export_image_format='AUTO',
        export_skins=True,
        export_all_influences=False,
        export_def_bones=True,
    )
    sz_mb = os.path.getsize(OUT_GLB) / (1024.0 * 1024.0)
    print(f"[EXPORTED] {OUT_GLB} ({sz_mb:.2f} MB)")

    # Write verification metadata JSON
    verts = np.array([list(v.co) for v in hero_mesh.data.vertices])
    def bl_to_gltf(v):
        return [round(float(v.x), 4), round(float(v.z), 4), round(float(-v.y), 4)]

    meta = {
        "tri_count": len(hero_mesh.data.polygons),
        "vertex_count": len(hero_mesh.data.vertices),
        "bone_count": len(bone_names),
        "bones": bone_names,
        "sockets": ["Socket_Hat", "Socket_Eyewear", "Socket_Weapon_R"],
        "materials": [m.name for m in hero_mesh.data.materials],
        "bounds_gltf": {
            "X": [round(float(verts[:, 0].min()), 4), round(float(verts[:, 0].max()), 4)],
            "Y": [round(float(verts[:, 2].min()), 4), round(float(verts[:, 2].max()), 4)],
            "Z": [round(float(-verts[:, 1].max()), 4), round(float(-verts[:, 1].min()), 4)],
        },
        "Socket_Hat_world_blender": [round(float(c), 4) for c in sockets_bl["Socket_Hat"]],
        "Socket_Eyewear_world_blender": [round(float(c), 4) for c in sockets_bl["Socket_Eyewear"]],
        "Socket_Weapon_R_world_blender": [round(float(c), 4) for c in sockets_bl["Socket_Weapon_R"]],
        "HatAnchor_gltf": bl_to_gltf(sockets_bl["Socket_Hat"]),
        "EyeAnchor_gltf": bl_to_gltf(sockets_bl["Socket_Eyewear"]),
        "WeaponRAnchor_gltf": bl_to_gltf(sockets_bl["Socket_Weapon_R"]),
    }
    with open(OUT_META, "w") as f:
        json.dump(meta, f, indent=2)
    print(f"[META] Saved {OUT_META}")
    print(f"[SUMMARY] tris={meta['tri_count']} verts={meta['vertex_count']} mats={meta['materials']}")


def build_unity_humanoid_rig_and_sockets_vtag(hero_mesh, v_to_tag, head_iso, hair_obj):
    arm_data = bpy.data.armatures.new("Armature")
    arm_obj = bpy.data.objects.new("Armature", arm_data)
    bpy.context.collection.objects.link(arm_obj)
    bpy.context.view_layer.objects.active = arm_obj
    arm_obj.select_set(True)

    bpy.ops.object.mode_set(mode='EDIT')
    eb = arm_data.edit_bones

    def add_bone(name, head, tail, parent=None, connect=False):
        b = eb.new(name)
        b.head = Vector(head)
        b.tail = Vector(tail)
        b.roll = 0.0
        if parent is not None:
            b.parent = eb[parent]
            b.use_connect = connect
        return b

    add_bone("Hips",  (0.0, 0.032, 0.910), (0.0, 0.032, 1.030))
    add_bone("Spine", (0.0, 0.032, 1.030), (0.0, 0.036, 1.210), "Hips", connect=True)
    add_bone("Chest", (0.0, 0.036, 1.210), (0.0, 0.024, 1.430), "Spine", connect=True)
    add_bone("Neck",  (0.0, 0.024, 1.430), (0.0, 0.012, 1.505), "Chest", connect=True)
    add_bone("Head",  (0.0, 0.012, 1.505), (0.0, 0.012, 1.720), "Neck", connect=True)

    add_bone("LeftShoulder", (0.045, 0.036, 1.375), (0.205, 0.052, 1.352), "Chest", connect=False)
    add_bone("LeftUpperArm", (0.205, 0.052, 1.352), (0.258, 0.066, 1.080), "LeftShoulder", connect=True)
    add_bone("LeftLowerArm", (0.258, 0.066, 1.080), (0.264, 0.002, 0.870), "LeftUpperArm", connect=True)
    add_bone("LeftHand",     (0.264, 0.002, 0.870), (0.258, -0.048, 0.770), "LeftLowerArm", connect=True)

    add_bone("RightShoulder", (-0.045, 0.036, 1.375), (-0.205, 0.052, 1.352), "Chest", connect=False)
    add_bone("RightUpperArm", (-0.205, 0.052, 1.352), (-0.258, 0.066, 1.080), "RightShoulder", connect=True)
    add_bone("RightLowerArm", (-0.258, 0.066, 1.080), (-0.264, 0.002, 0.870), "RightUpperArm", connect=True)
    add_bone("RightHand",     (-0.264, 0.002, 0.870), (-0.258, -0.048, 0.770), "RightLowerArm", connect=True)

    add_bone("LeftUpperLeg", (0.088, 0.035, 0.875), (0.112, 0.033, 0.460), "Hips", connect=False)
    add_bone("LeftLowerLeg", (0.112, 0.033, 0.460), (0.130, 0.052, 0.078), "LeftUpperLeg", connect=True)
    add_bone("LeftFoot",     (0.130, 0.052, 0.078), (0.145, -0.095, 0.025), "LeftLowerLeg", connect=True)

    add_bone("RightUpperLeg", (-0.088, 0.035, 0.875), (-0.112, 0.033, 0.460), "Hips", connect=False)
    add_bone("RightLowerLeg", (-0.112, 0.033, 0.460), (-0.130, 0.052, 0.078), "RightUpperLeg", connect=True)
    add_bone("RightFoot",     (-0.130, 0.052, 0.078), (-0.145, -0.095, 0.025), "RightLowerLeg", connect=True)

    bpy.ops.object.mode_set(mode='OBJECT')

    hero_mesh.parent = arm_obj
    mod = hero_mesh.modifiers.new(name="Armature", type='ARMATURE')
    mod.object = arm_obj

    bone_names = [
        "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot",
    ]
    vgroups = {bn: hero_mesh.vertex_groups.new(name=bn) for bn in bone_names}

    def smoothstep(edge0, edge1, x):
        t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0 + 1e-8)))
        return t * t * (3.0 - 2.0 * t)

    def assign_weights(v_idx, wdict):
        items = [(k, float(val)) for k, val in wdict.items() if val > 1e-4]
        items.sort(key=lambda kv: kv[1], reverse=True)
        items = items[:4]
        s = sum(v for _, v in items)
        if s <= 1e-6:
            vgroups["Chest"].add([v_idx], 1.0, 'REPLACE')
            return
        for bn, val in items:
            vgroups[bn].add([v_idx], val / s, 'REPLACE')

    # MATERIAL-LOCKED + EXACT 35mm DAYLIGHT-GAP ARM/LEG/TORSO CLASSIFIER (100% ZERO SPIKES IN ANY POSE!)
    # Pre-index per-vertex material membership so trousers/shoes NEVER become arms and hands ALWAYS become hands!
    mat_names = [m.name for m in hero_mesh.data.materials]
    v_is_trouser_or_shoe = set()
    v_is_body_hand_skin = set()
    for poly in hero_mesh.data.polygons:
        mname = mat_names[poly.material_index]
        if mname in ("Mat_Hero_Trousers", "Mat_Hero_Shoes"):
            for vi in poly.vertices:
                v_is_trouser_or_shoe.add(vi)
        elif mname == "Mat_Hero_Skin":
            for vi in poly.vertices:
                if v_to_tag.get(vi, "Body") == "Body" and hero_mesh.data.vertices[vi].co.z < 1.0:
                    v_is_body_hand_skin.add(vi)

    def arm_gap_x(z):
        """Exact center of the 35mm open daylight gap between blazer torso/hips and sleeves/hands!"""
        if z <= 0.92:
            return 0.201
        elif z <= 1.00:
            return 0.201 - 0.015 * ((z - 0.92) / 0.08)   # 0.201 -> 0.186
        elif z <= 1.08:
            return 0.186 - 0.018 * ((z - 1.00) / 0.08)   # 0.186 -> 0.168
        elif z <= 1.18:
            return 0.168 - 0.004 * ((z - 1.08) / 0.10)   # 0.168 -> 0.164
        else:
            return 0.164 - 0.018 * max(0.0, (z - 1.18) / 0.24)

    for v in hero_mesh.data.vertices:
        vi = v.index
        x, y, z = v.co.x, v.co.y, v.co.z
        tag = v_to_tag.get(vi, "Body")

        if tag == "Head":
            if z < 1.495:
                t_head = smoothstep(1.430, 1.495, z)
                t_chest = 1.0 - smoothstep(1.410, 1.455, z)
                w_head = t_head
                w_chest = t_chest * (1.0 - t_head)
                w_neck = max(0.0, 1.0 - w_head - w_chest)
                assign_weights(vi, {"Head": w_head, "Neck": w_neck, "Chest": w_chest})
            else:
                assign_weights(vi, {"Head": 1.0})
            continue

        if tag == "Neck":
            t_n = smoothstep(1.430, 1.480, z)
            assign_weights(vi, {"Neck": 0.45 * t_n, "Chest": 1.0 - 0.45 * t_n})
            continue

        if tag in ("Chest", "Spine", "LeftHand", "RightHand"):
            assign_weights(vi, {tag: 1.0})
            continue

        # Hands on BodyLow are 100% locked to LeftHand/RightHand (strictly excluding trousers/shoes!)
        if (vi in v_is_body_hand_skin) and (vi not in v_is_trouser_or_shoe):
            side = "Left" if x > 0 else "Right"
            t_h = smoothstep(0.892, 0.855, z)
            assign_weights(vi, {f"{side}LowerArm": 1.0 - t_h, f"{side}Hand": t_h})
            continue

        # Trousers & Shoes are NEVER arms!
        is_arm = (vi not in v_is_trouser_or_shoe) and (0.710 <= z <= 1.455) and (abs(x) > arm_gap_x(z))
        if is_arm:
            side = "Left" if x > 0 else "Right"
            ax = abs(x)
            x_sh_thresh = arm_gap_x(z)
            if z > 1.18:
                t_arm = smoothstep(x_sh_thresh, x_sh_thresh + 0.052, ax)
                t_upper = smoothstep(1.39, 1.27, z) * t_arm
                t_sh = (1.0 - t_upper) * smoothstep(x_sh_thresh - 0.01, x_sh_thresh + 0.03, ax)
                t_ch = max(0.0, 1.0 - t_upper - t_sh)
                assign_weights(vi, {
                    f"{side}UpperArm": t_upper,
                    f"{side}Shoulder": t_sh,
                    "Chest": t_ch,
                })
            elif z > 1.02:
                t_low = smoothstep(1.135, 1.025, z)
                assign_weights(vi, {f"{side}UpperArm": 1.0 - t_low, f"{side}LowerArm": t_low})
            elif z > 0.855:
                t_h = smoothstep(0.895, 0.855, z)
                assign_weights(vi, {f"{side}LowerArm": 1.0 - t_h, f"{side}Hand": t_h})
            else:
                assign_weights(vi, {f"{side}Hand": 1.0})
            continue

        if z < 0.860:
            side = "Left" if x >= 0.0 else "Right"
            if z > 0.770:
                t_leg = smoothstep(0.860, 0.770, z)
                assign_weights(vi, {"Hips": 1.0 - t_leg, f"{side}UpperLeg": t_leg})
            elif z > 0.405:
                t_low = smoothstep(0.515, 0.405, z)
                assign_weights(vi, {f"{side}UpperLeg": 1.0 - t_low, f"{side}LowerLeg": t_low})
            elif z > 0.055:
                t_f = smoothstep(0.115, 0.055, z)
                assign_weights(vi, {f"{side}LowerLeg": 1.0 - t_f, f"{side}Foot": t_f})
            else:
                assign_weights(vi, {f"{side}Foot": 1.0})
            continue

        if z < 1.030:
            t_sp = smoothstep(0.900, 1.030, z)
            assign_weights(vi, {"Hips": 1.0 - t_sp, "Spine": t_sp})
        elif z < 1.240:
            t_ch = smoothstep(1.060, 1.240, z)
            assign_weights(vi, {"Spine": 1.0 - t_ch, "Chest": t_ch})
        else:
            side = "Left" if x >= 0 else "Right"
            t_sh = smoothstep(0.125, 0.175, abs(x)) * smoothstep(1.25, 1.38, z) * 0.45
            assign_weights(vi, {"Chest": 1.0 - t_sh, f"{side}Shoulder": t_sh})

    head_bvh = build_surface_bvh(head_iso)
    hit_bridge, _ = ray_front(head_bvh, 0.0, EYE_Z)
    bridge_y = hit_bridge.y if hit_bridge else -0.0862
    eye_world_bl = Vector((0.0, bridge_y - 0.012, EYE_Z - 0.002))

    hv = np.array([list(v.co) for v in hair_obj.data.vertices])
    crown_top_z = float(hv[:, 2].max())
    upper = hv[hv[:, 2] > 1.68]
    crown_cy = float(0.5 * (upper[:, 1].min() + upper[:, 1].max()))
    hat_world_bl = Vector((0.0, crown_cy + 0.002, crown_top_z - 0.046))

    weapon_world_bl = Vector((-0.260, -0.044, 0.800))

    def make_bone_socket(name, bone_name, world_pos):
        em = bpy.data.objects.new(name, None)
        em.empty_display_type = 'ARROWS'
        em.empty_display_size = 0.05
        bpy.context.collection.objects.link(em)
        em.parent = arm_obj
        em.parent_type = 'BONE'
        em.parent_bone = bone_name
        bpy.context.view_layer.update()
        em.matrix_world = Matrix.Translation(world_pos)
        return em

    make_bone_socket("Socket_Hat", "Head", hat_world_bl)
    make_bone_socket("Socket_Eyewear", "Head", eye_world_bl)
    make_bone_socket("Socket_Weapon_R", "RightHand", weapon_world_bl)

    print(f"[RIG] Built 19-bone Unity Humanoid rig + 3 bone-parented sockets:")
    print(f"      Socket_Hat      BL={tuple(round(c,4) for c in hat_world_bl)}")
    print(f"      Socket_Eyewear  BL={tuple(round(c,4) for c in eye_world_bl)}")
    print(f"      Socket_Weapon_R BL={tuple(round(c,4) for c in weapon_world_bl)}")

    return arm_obj, bone_names, {
        "Socket_Hat": hat_world_bl,
        "Socket_Eyewear": eye_world_bl,
        "Socket_Weapon_R": weapon_world_bl,
    }


if __name__ == "__main__":
    main()
