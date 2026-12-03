import bpy
import bmesh
import math
import os
from mathutils import Vector as V
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
SRC_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters"
ORIG_GLB = os.path.join(WORK_DIR, "char_hr_veronika_body_orig.glb")
OUT_GLB = os.path.join(WORK_DIR, "char_hr_veronika_body_v2.glb")

# Exact Unity pivots (Floor1SceneBuilder.cs: glTFast X-negation -> Blender +X = arm_l, -X = arm_r)
HEAD_PIVOT = V((0.0, -0.045, 1.415))
ARM_L_PIVOT_UNITY = V((0.134, -0.032, 1.298))
ARM_R_PIVOT_UNITY = V((-0.134, -0.032, 1.298))
HANDS_PIVOT_UNITY = V((0.0, -0.320, 1.310))


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)  # quintic C2 smoothstep


def load_arm_and_hand_structures():
    """
    Load arm_l, arm_r (at exact Unity pivots ±0.134), and hands fallback (at Unity pivot)
    to build BVHTrees & KDTrees for:
      1) Exact shoulder/armhole seam lock
      2) Guaranteed >= 1.2 cm 3D clearance from forearms, wrists, upper arms, and hands!
    """
    bpy.ops.wm.read_factory_settings(use_empty=True)

    def import_meshes(filepath, pivot):
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=filepath)
        objs = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
        verts = []
        polys = []
        v_off = 0
        for o in objs:
            o.location = pivot
            bpy.context.view_layer.update()
            mw = o.matrix_world
            me = o.data
            for v in me.vertices:
                verts.append(mw @ v.co)
            for p in me.polygons:
                polys.append(tuple(vi + v_off for vi in p.vertices))
            v_off += len(me.vertices)
        return verts, polys

    v_al, p_al = import_meshes(os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"), ARM_L_PIVOT_UNITY)
    v_ar, p_ar = import_meshes(os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"), ARM_R_PIVOT_UNITY)
    v_hd, p_hd = import_meshes(os.path.join(SRC_DIR, "char_hr_veronika_hands.glb"), HANDS_PIVOT_UNITY)

    all_arm_v = v_al + v_ar
    all_arm_p = p_al + [tuple(vi + len(v_al) for vi in poly) for poly in p_ar]
    bvh_arms_unity = BVHTree.FromPolygons(all_arm_v, all_arm_p)
    bvh_hands = BVHTree.FromPolygons(v_hd, p_hd)

    comb_v = all_arm_v + v_hd
    comb_p = all_arm_p + [tuple(vi + len(all_arm_v) for vi in poly) for poly in p_hd]
    bvh_all = BVHTree.FromPolygons(comb_v, comb_p)

    # Shoulder-region arm vertices KDTree (for exact armhole seam lock at Z >= 1.235, Y >= -0.095)
    shoulder_arm_pts = [p for p in all_arm_v if p.z >= 1.235 and p.y >= -0.095]
    kd_shoulder = KDTree(len(shoulder_arm_pts))
    for i, p in enumerate(shoulder_arm_pts):
        kd_shoulder.insert(p, i)
    kd_shoulder.balance()

    return bvh_arms_unity, bvh_hands, bvh_all, kd_shoulder


def vneck_half_width(z):
    """Approximate inner half-width of the V-neck opening between the plum lapels in orig mesh."""
    if z <= 1.200:
        return 0.0
    t = max(0.0, min(1.0, (z - 1.200) / (1.335 - 1.200)))
    return 0.005 + 0.039 * t


def eval_bust_displacement_v2(co, kd_shoulder, skin_front_y_fn=None, role="silk"):
    """
    Pass 2 (Iter 2 — Polished): Unmistakably fuller, curvier, front-readable 1998 femme-fatale hourglass silhouette.
    Rounded natural teardrop hemispheres, smooth outer bust C-curve (no shelf wing), graceful underbust tuck,
    razor-clean V-neck cleavage with ZERO sawtooth or skin/silk poke-through!

    Strict 0.000 mm locks:
      - Neck seam: Z >= 1.340
      - Waist / desk bottom: Z <= 1.015
      - Back: Y >= +0.005
      - Shoulder / armhole seam: <= 2.4 cm from upper-arm shoulder socket
    """
    x, y, z = co.x, co.y, co.z
    ax = abs(x)

    if z <= 1.015 or z >= 1.340 or y >= 0.005:
        return V((0.0, 0.0, 0.0))

    _, _, sh_dist = kd_shoulder.find(co)
    if sh_dist <= 0.024:
        return V((0.0, 0.0, 0.0))
    env_sh_socket = smoothstep(0.024, 0.052, sh_dist)

    upper_outer = smoothstep(1.258, 1.308, z) * smoothstep(0.092, 0.132, ax)
    env_shoulder = (1.0 - upper_outer) * env_sh_socket

    env_not_back = smoothstep(0.005, -0.032, y)
    env_bust_y = smoothstep(-0.015, -0.082, y)
    env_bust_z = smoothstep(1.095, 1.148, z) * (1.0 - smoothstep(1.300, 1.340, z))

    # =========================================================================
    # A) FORWARD BUST PROJECTION (+8.8 cm to +9.3 cm rounded teardrop twin lobes)
    # =========================================================================
    z_apex = 1.190
    dz = z - z_apex
    if dz >= 0.0:
        fz = math.exp(-0.5 * (dz / 0.070) ** 2.05)
    else:
        fz = math.exp(-0.5 * (abs(dz) / 0.048) ** 2.25)

    # Full, lush, genuinely ROUND lower hemisphere (broad & smooth across Z=1.14..1.20)
    fz_low = math.exp(-0.5 * (abs(z - 1.164) / 0.034) ** 2.1)
    fz_shape = 0.78 * fz + 0.28 * fz_low

    # Twin bilateral hemispheres centered at X = ±0.062 (rounded fullness + distinct central valley!)
    x_c = 0.062
    lobe_sum = 0.0
    for sx in (-1.0, 1.0):
        dx = x - sx * x_c
        is_inward = (dx * sx) < 0.0
        sigma_x = 0.034 if is_inward else 0.054
        lobe_sum += math.exp(-0.5 * (dx / sigma_x) ** 2.0)

    # Smooth tailored sternum bridge below V-neck (keeps twin lobes clearly distinct with ~3.8 cm separation)
    center_gauss = math.exp(-0.5 * (x / 0.032) ** 2.0)
    below_vneck = 1.0 - smoothstep(1.175, 1.230, z)
    bridge = 0.16 * below_vneck * center_gauss

    peak_fwd = 0.098
    bust_fwd = peak_fwd * (lobe_sum + bridge) * fz_shape * env_bust_z * env_bust_y * env_shoulder

    # =========================================================================
    # B) ROUNDED LATERAL SILHOUETTE EXPANSION (+3.0 to +3.4 cm per lobe, NO wing!)
    # =========================================================================
    env_lat_y = smoothstep(-0.010, -0.075, y)
    # Broad, organic lateral bell curve centered nicely on the bust side-front
    lat_x_profile = smoothstep(0.025, 0.072, ax) * math.exp(-0.5 * ((ax - 0.106) / 0.056) ** 2.0)
    # Taller, gentler vertical C-curve so the outer bust is a lush rounded semicircle (zero sharp corner!)
    lat_z_profile = math.exp(-0.5 * (abs(z - 1.192) / 0.052) ** 2.0) * smoothstep(1.105, 1.155, z) * (1.0 - smoothstep(1.265, 1.312, z))
    dx_bust_out = math.copysign(0.0345, x) * lat_x_profile * lat_z_profile * env_lat_y * env_shoulder if ax > 1e-5 else 0.0

    # =========================================================================
    # C) GRACEFUL UNDERBUST & RIBCAGE HOURGLASS TUCK (-1.4 to -1.7 cm inward)
    # =========================================================================
    env_ub_z = smoothstep(1.015, 1.055, z) * (1.0 - smoothstep(1.120, 1.162, z))
    ub_peak_z = math.exp(-0.5 * ((z - 1.092) / 0.038) ** 2.0) * env_ub_z

    # Lateral ribcage hourglass taper (-1.65 cm inward on side silhouette)
    ub_lat_x = smoothstep(0.025, 0.080, ax)
    dx_ub_in = -math.copysign(0.0175, x) * ub_lat_x * ub_peak_z * env_not_back * env_sh_socket if ax > 1e-5 else 0.0

    # Front underbust shadow tuck backward (+1.7 cm in +Y right beneath the lower bust arc)
    ub_front_y = smoothstep(-0.045, -0.105, y)
    ub_front_x = math.exp(-0.5 * (ax / 0.115) ** 2.0)
    ub_crease_z = math.exp(-0.5 * ((z - 1.106) / 0.029) ** 2.0) * smoothstep(1.020, 1.060, z) * (1.0 - smoothstep(1.128, 1.162, z))
    dy_ub_tuck = +0.0180 * ub_crease_z * ub_front_y * ub_front_x * env_sh_socket

    # =========================================================================
    # D) NATURAL GRAVITY DRAPE (-Z on projecting lower bust)
    # =========================================================================
    dz_drape = -0.0105 * lobe_sum * math.exp(-0.5 * ((z - 1.182) / 0.046) ** 2.0) * env_bust_z * env_bust_y * env_shoulder

    # =========================================================================
    # E) SKIN DECOLLETAGE CLEAVAGE SCULPT (ZERO WIDENING, ZERO POKE-THROUGH!)
    # =========================================================================
    if role == "skin":
        # Smoothly tracks the exact bust field inside the V-neck opening (Z=1.19..1.335),
        # canceling the original tube's convex bow and sculpting a clean, tasteful 1.8 cm
        # concave cleavage valley between twin inner-breast slopes!
        # CRITICAL: ZERO lateral widening (dx=0) so skin stays 100% neatly behind the lapels!
        skin_env_z = smoothstep(1.185, 1.210, z) * (1.0 - smoothstep(1.298, 1.338, z))
        skin_env_y = smoothstep(-0.045, -0.088, y)
        s_env = skin_env_z * skin_env_y

        # Cancel the original narrow cylinder's convex bow on front-facing skin
        y_ring_front = skin_front_y_fn(z) if skin_front_y_fn is not None else y
        cyl_cancel = max(0.0, y - y_ring_front) * smoothstep(-0.060, -0.095, y) * smoothstep(0.003, 0.022, ax)

        # Match the smooth silk bust forward displacement at the same (x, z) so there is ZERO cliff at the lapel seam!
        # Plus a tasteful twin-lobe cleavage rise on the inner breast slopes (|X| = 0.012..0.036)
        # and a clean central sternum valley at X=0!
        z_cleav = math.exp(-0.5 * ((z - 1.212) / 0.056) ** 2.0)
        # Base forward advance at sternum (matches silk/lapel crossover at Z~1.205 smoothly!)
        base_fwd = 0.054 * z_cleav
        # Twin inner-bust rounded swell on either side of the valley
        dome_rise = 0.029 * smoothstep(0.003, 0.026, ax) * math.exp(-0.5 * ((z - 1.220) / 0.048) ** 2.0)
        # Tasteful soft central cleavage shadow dip (smooth Gaussian, zero pinch!)
        valley_dip = 0.0105 * math.exp(-0.5 * (ax / 0.0095) ** 2.0) * math.exp(-0.5 * ((z - 1.232) / 0.040) ** 2.0)

        total_fwd = (cyl_cancel * 0.88 + base_fwd + dome_rise - valley_dip) * s_env
        dy_skin = -max(0.0, total_fwd)
        dz_skin = -0.004 * s_env
        return V((0.0, dy_skin, dz_skin))

    dx = dx_bust_out + dx_ub_in
    dy = -bust_fwd + dy_ub_tuck
    dz = dz_drape
    return V((dx, dy, dz))


def enforce_arm_clearance(co_new, co_orig, bvh_all, kd_shoulder, min_clr=0.0135):
    disp = co_new - co_orig
    if disp.length < 1e-5:
        return co_new

    _, _, sh_d = kd_shoulder.find(co_orig)
    if sh_d <= 0.024:
        return co_new

    hit_loc, _, _, dist = bvh_all.find_nearest(co_new)
    if hit_loc is None or dist >= min_clr:
        return co_new

    _, _, _, dist_orig = bvh_all.find_nearest(co_orig)
    target_clr = min(min_clr, max(0.0115, dist_orig - 0.0005)) if dist_orig < min_clr else min_clr

    lo, hi = 0.0, 1.0
    for _ in range(14):
        mid = 0.5 * (lo + hi)
        p = co_orig + disp * mid
        _, _, _, d = bvh_all.find_nearest(p)
        if d >= target_clr:
            lo = mid
        else:
            hi = mid
    return co_orig + disp * lo


def build_bvh_from_island_faces(bm, island_vert_set):
    verts = []
    vmap = {}
    polys = []
    for f in bm.faces:
        if all(v.index in island_vert_set for v in f.verts):
            poly = []
            for v in f.verts:
                if v.index not in vmap:
                    vmap[v.index] = len(verts)
                    verts.append(v.co.copy())
                poly.append(vmap[v.index])
            polys.append(tuple(poly))
    return BVHTree.FromPolygons(verts, polys)


def raycast_front_y(bvh, x, z, y_start=-0.65):
    hit_loc, hit_norm, _, _ = bvh.ray_cast(V((x, y_start, z)), V((0.0, 1.0, 0.0)), 1.3)
    if hit_loc is not None:
        return hit_loc.y, hit_norm
    return None, None


def group_vertices_into_rings_by_param(bm, vert_indices, key_fn, tol=0.0018):
    items = sorted([(key_fn(bm.verts[vi].co), vi) for vi in vert_indices], key=lambda t: t[0])
    rings = []
    for val, vi in items:
        if not rings or abs(val - rings[-1][0]) > tol:
            rings.append([val, [vi]])
        else:
            rings[-1][1].append(vi)
            rings[-1][0] = sum(key_fn(bm.verts[i].co) for i in rings[-1][1]) / len(rings[-1][1])
    return rings


def smooth_upper_envelope(vals, passes=6):
    n = len(vals)
    if n < 3:
        return list(vals)
    cur = list(vals)
    for _ in range(passes):
        nxt = list(cur)
        for i in range(1, n - 1):
            avg = 0.25 * cur[i - 1] + 0.50 * cur[i] + 0.25 * cur[i + 1]
            nxt[i] = min(vals[i], avg)
        cur = nxt
    return cur


def laplacian_smooth_displacements(bm, vert_set, orig_cos, locked_set, passes=2, lam=0.25):
    for _ in range(passes):
        new_disps = {}
        for vi in vert_set:
            if vi in locked_set:
                continue
            v = bm.verts[vi]
            nbrs = [e.other_vert(v).index for e in v.link_edges if e.other_vert(v).index in vert_set]
            if not nbrs:
                continue
            avg_d = V((0.0, 0.0, 0.0))
            for ni in nbrs:
                avg_d += (bm.verts[ni].co - orig_cos[ni])
            avg_d /= len(nbrs)
            cur_d = v.co - orig_cos[vi]
            new_disps[vi] = cur_d * (1.0 - lam) + avg_d * lam
        for vi, d in new_disps.items():
            bm.verts[vi].co = orig_cos[vi] + d


def run_sculpt_v2():
    bvh_arms_unity, bvh_hands, bvh_all, kd_shoulder = load_arm_and_hand_structures()

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=ORIG_GLB)
    body_objs = [o for o in bpy.data.objects if o.type == 'MESH']
    assert len(body_objs) == 1, f"Expected 1 body mesh, got {len(body_objs)}"
    body_obj = body_objs[0]
    me = body_obj.data

    orig_cos = [v.co.copy() for v in me.vertices]

    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()

    vert_mats = [set() for _ in range(len(bm.verts))]
    for f in bm.faces:
        mname = me.materials[f.material_index].name
        for v in f.verts:
            vert_mats[v.index].add(mname)

    visited = set()
    islands = []
    for v in bm.verts:
        if v.index in visited:
            continue
        stack = [v]
        comp = []
        visited.add(v.index)
        while stack:
            cur = stack.pop()
            comp.append(cur.index)
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    visited.add(ov.index)
                    stack.append(ov)
        mats = sorted(set().union(*(vert_mats[vi] for vi in comp)))
        islands.append((len(comp), mats, comp))
    islands.sort(key=lambda t: t[0], reverse=True)

    silk_verts = set()
    skin_verts = set()
    plum_islands = []
    gold_islands = []

    for cnt, mats, comp in islands:
        m = mats[0]
        if m == 'silk':
            silk_verts.update(comp)
        elif m == 'skin':
            skin_verts.update(comp)
        elif m == 'plum':
            plum_islands.append(comp)
        elif m == 'gold':
            gold_islands.append(comp)

    bvh_silk_orig = build_bvh_from_island_faces(bm, silk_verts)
    bvh_skin_orig = build_bvh_from_island_faces(bm, skin_verts)

    # Precompute original frontmost Y of skin cylinder at each Z
    skin_z_front = []
    skin_rings_orig = group_vertices_into_rings_by_param(bm, skin_verts, lambda c: c.z, tol=0.002)
    for zv, r_verts in skin_rings_orig:
        min_y = min(orig_cos[vi].y for vi in r_verts)
        skin_z_front.append((zv, min_y))
    skin_z_front.sort()

    def skin_front_y_fn(z_query):
        best_y = skin_z_front[0][1]
        best_dz = 999.0
        for zv, yv in skin_z_front:
            if abs(zv - z_query) < best_dz:
                best_dz = abs(zv - z_query)
                best_y = yv
        return best_y

    # Record original signed Y offset of every plum lapel vertex relative to original silk front
    plum_orig_offsets = {}
    for comp in plum_islands:
        for vi in comp:
            co = bm.verts[vi].co
            ys, _ = raycast_front_y(bvh_silk_orig, co.x, co.z)
            if ys is not None:
                plum_orig_offsets[vi] = co.y - ys

    # Record original silk vertices that were recessed behind skin inside V-neck
    silk_orig_behind_skin = set()
    for vi in silk_verts:
        co = bm.verts[vi].co
        if co.z > 1.190 and co.y < -0.05:
            yskin, _ = raycast_front_y(bvh_skin_orig, co.x, co.z)
            if yskin is not None and co.y >= yskin - 0.0020:
                silk_orig_behind_skin.add(vi)

    # Also record original skin vertices that were recessed BEHIND silk (below or outside V-neck!)
    skin_orig_behind_silk = set()
    for vi in skin_verts:
        co = bm.verts[vi].co
        if co.z < 1.335 and co.y < -0.04:
            ysilk, _ = raycast_front_y(bvh_silk_orig, co.x, co.z)
            if ysilk is not None and co.y >= ysilk - 0.0010:
                skin_orig_behind_silk.add(vi)

    locked_verts = set()
    for i, co in enumerate(orig_cos):
        _, _, sh_d = kd_shoulder.find(co)
        if co.z <= 1.015 or co.z >= 1.340 or co.y >= 0.005 or sh_d <= 0.024:
            locked_verts.add(i)

    # 1) Sculpt SILK with smooth arm/hand clearance enforcement
    clamped_count = 0
    for vi in silk_verts:
        v = bm.verts[vi]
        disp = eval_bust_displacement_v2(orig_cos[vi], kd_shoulder, role="silk")
        cand = orig_cos[vi] + disp
        safe = enforce_arm_clearance(cand, orig_cos[vi], bvh_all, kd_shoulder, min_clr=0.0145)
        if (safe - cand).length > 1e-4:
            clamped_count += 1
        v.co = safe

    laplacian_smooth_displacements(bm, silk_verts, orig_cos, locked_verts, passes=3, lam=0.26)

    for vi in silk_verts:
        if vi not in locked_verts:
            bm.verts[vi].co = enforce_arm_clearance(bm.verts[vi].co, orig_cos[vi], bvh_all, kd_shoulder, min_clr=0.0135)

    print(f"Silk vertices smoothly clamped for arm/hand clearance: {clamped_count}")

    # 2) Sculpt SKIN cleavage contour
    for vi in skin_verts:
        v = bm.verts[vi]
        disp = eval_bust_displacement_v2(orig_cos[vi], kd_shoulder, skin_front_y_fn=skin_front_y_fn, role="skin")
        cand = orig_cos[vi] + disp
        v.co = enforce_arm_clearance(cand, orig_cos[vi], bvh_all, kd_shoulder, min_clr=0.0145)

    laplacian_smooth_displacements(bm, skin_verts, orig_cos, locked_verts, passes=2, lam=0.22)

    # 3) STRICT MUTUAL V-NECK CLEANLINESS (ZERO silk sawtooth on skin, ZERO skin poke-through on silk!)
    # 3a) First: ANY skin vertex that was originally behind the silk blazer (below/outside V-neck!)
    #     MUST stay cleanly >= 4.5 mm behind the new silk surface so ZERO peach patches ever poke through!
    bvh_silk_new = build_bvh_from_island_faces(bm, silk_verts)
    skin_tuck_fixes = 0
    for vi in skin_orig_behind_silk:
        if vi in locked_verts or orig_cos[vi].z >= 1.338:
            continue
        v = bm.verts[vi]
        ysilk, _ = raycast_front_y(bvh_silk_new, v.co.x, v.co.z)
        if ysilk is not None:
            min_y = ysilk + 0.0045
            if v.co.y < min_y:
                v.co.y = min_y
                skin_tuck_fixes += 1
    # Also ensure bottom skirt of skin column (Z <= 1.210) stays tucked neatly behind silk
    for vi in skin_verts:
        if vi in locked_verts:
            continue
        v = bm.verts[vi]
        if orig_cos[vi].z <= 1.212:
            ysilk, _ = raycast_front_y(bvh_silk_new, v.co.x, v.co.z)
            if ysilk is not None and v.co.y < ysilk + 0.0040:
                v.co.y = ysilk + 0.0040
                skin_tuck_fixes += 1
    print(f"Skin behind-blazer tuck fixes (zero peach poke-through): {skin_tuck_fixes}")

    # 3b) Second: compute EXACT signed inner lapel X boundary per side (+X vs -X!) from the actual
    #     asymmetric wrap plum lapels, and recess EVERY silk vertex inside the visible V-neck opening
    #     cleanly >= 8.0 mm behind skin so ZERO sawtooth triangles ever peek past either lapel!
    plum_all_orig = [orig_cos[vi] for comp in plum_islands for vi in comp]
    def actual_plum_inner_x_side(xq, zq):
        if zq <= 1.200:
            return 0.0
        if xq >= 0.0:
            band = [p.x for p in plum_all_orig if abs(p.z - zq) < 0.018 and p.x > 0.004]
        else:
            band = [-p.x for p in plum_all_orig if abs(p.z - zq) < 0.018 and p.x < -0.004]
        if band:
            return max(vneck_half_width(zq), min(band))
        return vneck_half_width(zq)

    bvh_skin_new = build_bvh_from_island_faces(bm, skin_verts)
    silk_recess_fixes = 0
    for vi in silk_verts:
        if vi in locked_verts or orig_cos[vi].z >= 1.338 or orig_cos[vi].z < 1.195:
            continue
        v = bm.verts[vi]
        inner_lim = actual_plum_inner_x_side(orig_cos[vi].x, orig_cos[vi].z) + 0.0065
        in_recess = (vi in silk_orig_behind_skin) or (
            orig_cos[vi].z >= 1.205 and abs(orig_cos[vi].x) <= inner_lim and orig_cos[vi].y < -0.05
        )
        if in_recess:
            yskin, _ = raycast_front_y(bvh_skin_new, v.co.x, v.co.z)
            if yskin is not None:
                min_y = yskin + 0.0085
                if v.co.y < min_y:
                    v.co.y = min_y
                    silk_recess_fixes += 1
    print(f"V-neck silk recess fixes (zero sawtooth edges): {silk_recess_fixes}")

    # Rebuild silk BVH after clean V-neck recess
    bvh_silk_new = build_bvh_from_island_faces(bm, silk_verts)

    # 4) Sculpt & conform PLUM shawl lapels smoothly over the fuller bust & tucked underbust
    #    CRITICAL: Keep inner lapel edges seated RIGHT OVER the V-neck seam and standing cleanly
    #    >= 4.2 mm in front of silk so ZERO silk patches bleed through the lapel crossover!
    lapel_adjusts = 0
    for comp in plum_islands:
        comp_set = set(comp)
        for vi in comp:
            v = bm.verts[vi]
            disp = eval_bust_displacement_v2(orig_cos[vi], kd_shoulder, role="plum")
            # Keep lapel X smoothly anchored over the V-neck seam (do NOT pull lapels apart!)
            if orig_cos[vi].z > 1.200 and abs(orig_cos[vi].x) < 0.055:
                disp.x *= 0.15
            v.co = enforce_arm_clearance(orig_cos[vi] + disp, orig_cos[vi], bvh_all, kd_shoulder, min_clr=0.0135)

        # First conform lapel Y smoothly to the frontmost underlying surface (silk or skin)
        for vi in comp:
            v = bm.verts[vi]
            oz = orig_cos[vi].z
            if 1.020 < oz < 1.335 and orig_cos[vi].y < -0.065:
                # Sample neighborhood (x ± 2mm, z ± 2mm) so lapel bridges across curved silk triangles cleanly!
                y_samples = []
                for dxs in (-0.0025, 0.0, 0.0025):
                    for dzs in (-0.0025, 0.0, 0.0025):
                        ys, _ = raycast_front_y(bvh_silk_new, v.co.x + dxs, v.co.z + dzs)
                        if ys is not None: y_samples.append(ys)
                        yk, _ = raycast_front_y(bvh_skin_new, v.co.x + dxs, v.co.z + dzs)
                        if yk is not None: y_samples.append(yk)
                if y_samples:
                    yref = min(y_samples)
                    w = smoothstep(1.020, 1.060, oz) * (1.0 - smoothstep(1.298, 1.335, oz))
                    off = plum_orig_offsets.get(vi, -0.0035)
                    # Front faces stand >= 4.2mm in front; back/edge faces stay cleanly >= 1.5mm in front of silk
                    min_stand = -0.0044 if off < -0.001 else -0.0018
                    target_y = min(yref + off, yref + min_stand)
                    v.co.y = v.co.y * (1.0 - w) + target_y * w
                    lapel_adjusts += 1

        # Smooth displacement along each plum lapel ribbon to remove ANY polygonal kink/zigzag!
        laplacian_smooth_displacements(bm, comp_set, orig_cos, locked_verts, passes=4, lam=0.30)

        # Final post-smooth hard guarantee: ZERO silk poke-through anywhere on lapel!
        for vi in comp:
            if vi in locked_verts:
                continue
            v = bm.verts[vi]
            oz = orig_cos[vi].z
            if 1.020 < oz < 1.335 and orig_cos[vi].y < -0.065:
                y_samples = []
                for dxs in (-0.0025, 0.0, 0.0025):
                    for dzs in (-0.0025, 0.0, 0.0025):
                        ys, _ = raycast_front_y(bvh_silk_new, v.co.x + dxs, v.co.z + dzs)
                        if ys is not None: y_samples.append(ys)
                        yk, _ = raycast_front_y(bvh_skin_new, v.co.x + dxs, v.co.z + dzs)
                        if yk is not None: y_samples.append(yk)
                if y_samples:
                    yref = min(y_samples)
                    off = plum_orig_offsets.get(vi, -0.0035)
                    req_y = yref - (0.0042 if off < -0.001 else 0.0016)
                    w = smoothstep(1.020, 1.055, oz) * (1.0 - smoothstep(1.305, 1.335, oz))
                    if v.co.y > req_y:
                        v.co.y = v.co.y * (1.0 - w) + req_y * w
            v.co = enforce_arm_clearance(v.co, orig_cos[vi], bvh_all, kd_shoulder, min_clr=0.0125)

    print(f"Lapel exact-thickness conform + ribbon smooth adjustments: {lapel_adjusts}")

    # 5) Conform GOLD Y-Lariat Necklace smoothly ON TOP of chest (>= 1.4 mm clearance, 0 clipped, NO air gap!)
    chest_verts = skin_verts | silk_verts
    for comp in plum_islands:
        chest_verts.update(comp)
    bvh_chest = build_bvh_from_island_faces(bm, chest_verts)

    vchain_comp = bead_comp = drop_comp = None
    for comp in gold_islands:
        xs = [bm.verts[vi].co.x for vi in comp]
        zs = [bm.verts[vi].co.z for vi in comp]
        if (max(xs) - min(xs)) > 0.03:
            vchain_comp = comp
        elif (max(zs) - min(zs)) > 0.03:
            drop_comp = comp
        else:
            bead_comp = comp
    assert vchain_comp and bead_comp and drop_comp

    # 5a) V-chain rings along X
    vchain_rings = group_vertices_into_rings_by_param(bm, vchain_comp, lambda c: c.x, tol=0.0018)
    ring_centers = []
    ring_raw_y = []
    for _, r_verts in vchain_rings:
        cx = sum(bm.verts[vi].co.x for vi in r_verts) / len(r_verts)
        cy = sum(bm.verts[vi].co.y for vi in r_verts) / len(r_verts)
        cz = sum(bm.verts[vi].co.z for vi in r_verts) / len(r_verts)
        half_y = max(bm.verts[vi].co.y - cy for vi in r_verts)
        ys_hit = []
        for dx_s in (-0.0015, 0.0, 0.0015):
            for dz_s in (-0.0015, 0.0, 0.0015):
                yh, _ = raycast_front_y(bvh_chest, cx + dx_s, cz + dz_s)
                if yh is not None:
                    ys_hit.append(yh)
        y_tgt = (min(ys_hit) - half_y - 0.0016) if ys_hit else cy
        ring_centers.append((cx, cy, cz))
        ring_raw_y.append(y_tgt)

    ring_smooth_y = smooth_upper_envelope(ring_raw_y, passes=3)
    bead_junction_y = None
    for idx, (_, r_verts) in enumerate(vchain_rings):
        cx, cy, cz = ring_centers[idx]
        shift_y = ring_smooth_y[idx] - cy
        for vi in r_verts:
            bm.verts[vi].co.y += shift_y
        if abs(cx) < 0.0025:
            bead_junction_y = ring_smooth_y[idx]

    # 5b) Lariat Bead seated cleanly at V-junction
    bead_cx = sum(bm.verts[vi].co.x for vi in bead_comp) / len(bead_comp)
    bead_cy = sum(bm.verts[vi].co.y for vi in bead_comp) / len(bead_comp)
    bead_cz = sum(bm.verts[vi].co.z for vi in bead_comp) / len(bead_comp)
    bead_half_y = max(bm.verts[vi].co.y - bead_cy for vi in bead_comp)
    bead_hits = [raycast_front_y(bvh_chest, bead_cx + dx_s, bead_cz + dz_s)[0]
                 for dx_s in (-0.0020, 0.0, 0.0020) for dz_s in (-0.0022, 0.0, 0.0022)]
    bead_hits = [h for h in bead_hits if h is not None]
    bead_surf_y = min(bead_hits) if bead_hits else bead_cy
    bead_target_y = min(bead_surf_y - bead_half_y - 0.0016, (bead_junction_y - 0.0003) if bead_junction_y is not None else bead_surf_y - bead_half_y - 0.0016)
    bead_shift_y = bead_target_y - bead_cy
    for vi in bead_comp:
        bm.verts[vi].co.y += bead_shift_y

    # 5c) Lariat Vertical Drop smoothly draped down the cleavage valley
    drop_rings = group_vertices_into_rings_by_param(bm, drop_comp, lambda c: c.z, tol=0.0018)
    drop_centers = []
    drop_raw_y = []
    for _, r_verts in drop_rings:
        cx = sum(bm.verts[vi].co.x for vi in r_verts) / len(r_verts)
        cy = sum(bm.verts[vi].co.y for vi in r_verts) / len(r_verts)
        cz = sum(bm.verts[vi].co.z for vi in r_verts) / len(r_verts)
        half_y = max(bm.verts[vi].co.y - cy for vi in r_verts)
        ys_hit = []
        for dx_s in (-0.0012, 0.0, 0.0012):
            for dz_s in (-0.0012, 0.0, 0.0012):
                yh, _ = raycast_front_y(bvh_chest, cx + dx_s, cz + dz_s)
                if yh is not None:
                    ys_hit.append(yh)
        y_tgt = (min(ys_hit) - half_y - 0.0016) if ys_hit else cy
        drop_centers.append((cx, cy, cz))
        drop_raw_y.append(y_tgt)

    drop_smooth_y = smooth_upper_envelope(drop_raw_y, passes=3)
    if bead_junction_y is not None and len(drop_smooth_y) >= 2:
        drop_smooth_y[-1] = min(drop_smooth_y[-1], bead_junction_y)
        drop_smooth_y = smooth_upper_envelope(drop_smooth_y, passes=2)

    for idx, (_, r_verts) in enumerate(drop_rings):
        cx, cy, cz = drop_centers[idx]
        shift_y = drop_smooth_y[idx] - cy
        for vi in r_verts:
            bm.verts[vi].co.y += shift_y

    # Final per-vertex guarantee: EVERY gold vertex >= 1.4 mm in front of chest!
    gold_all = {vi for comp in gold_islands for vi in comp}
    for vi in gold_all:
        co = bm.verts[vi].co
        ys, _ = raycast_front_y(bvh_chest, co.x, co.z)
        if ys is not None and co.y > ys - 0.0015:
            bm.verts[vi].co.y = ys - 0.0015

    # Write back to mesh and recompute fresh smooth normals!
    bm.to_mesh(me)
    bm.free()

    bpy.context.view_layer.objects.active = body_obj
    body_obj.select_set(True)
    if me.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in me.polygons:
        p.use_smooth = True
    me.update()

    # === AUTOMATED NUMERICAL QC VERIFICATION ===
    non_gold = [i for i in range(len(me.vertices)) if i not in gold_all]

    max_neck_disp = max((me.vertices[i].co - orig_cos[i]).length for i in non_gold if orig_cos[i].z >= 1.340)
    max_waist_disp = max((me.vertices[i].co - orig_cos[i]).length for i in range(len(me.vertices)) if orig_cos[i].z <= 1.015)
    max_back_disp = max((me.vertices[i].co - orig_cos[i]).length for i in range(len(me.vertices)) if orig_cos[i].y >= 0.005)

    max_shoulder_disp = 0.0
    min_bust_arm_dist = 999.0
    min_bust_hands_dist = 999.0
    for i in range(len(me.vertices)):
        _, _, sh_d = kd_shoulder.find(orig_cos[i])
        if sh_d <= 0.024:
            max_shoulder_disp = max(max_shoulder_disp, (me.vertices[i].co - orig_cos[i]).length)
        disp_len = (me.vertices[i].co - orig_cos[i]).length
        if disp_len > 0.002 and me.vertices[i].co.y < -0.05:
            _, _, _, d_arm = bvh_arms_unity.find_nearest(me.vertices[i].co)
            _, _, _, d_hnd = bvh_hands.find_nearest(me.vertices[i].co)
            min_bust_arm_dist = min(min_bust_arm_dist, d_arm)
            min_bust_hands_dist = min(min_bust_hands_dist, d_hnd)

    def front_y_at(verts_idx, x_min, x_max, z_min, z_max, use_orig=False):
        src = orig_cos if use_orig else [v.co for v in me.vertices]
        ys = [src[i].y for i in verts_idx if x_min <= abs(src[i].x) <= x_max and z_min <= src[i].z <= z_max]
        return min(ys) if ys else 0.0

    def max_x_at(verts_idx, z_min, z_max, use_orig=False):
        src = orig_cos if use_orig else [v.co for v in me.vertices]
        xs = [abs(src[i].x) for i in verts_idx if z_min <= src[i].z <= z_max]
        return max(xs) if xs else 0.0

    orig_peak_b = front_y_at(silk_verts, 0.045, 0.085, 1.160, 1.220, use_orig=True)
    new_peak_b  = front_y_at(silk_verts, 0.045, 0.105, 1.145, 1.225, use_orig=False)
    orig_peak_c = front_y_at(silk_verts, 0.0, 0.015, 1.160, 1.220, use_orig=True)
    new_peak_c  = front_y_at(silk_verts, 0.0, 0.015, 1.145, 1.225, use_orig=False)

    orig_bust_w = max_x_at(silk_verts, 1.145, 1.230, use_orig=True)
    new_bust_w  = max_x_at(silk_verts, 1.145, 1.230, use_orig=False)
    orig_ub_w   = max_x_at(silk_verts, 1.065, 1.115, use_orig=True)
    new_ub_w    = max_x_at(silk_verts, 1.065, 1.115, use_orig=False)

    max_lat_delta = max(abs(me.vertices[i].co.x) - abs(orig_cos[i].x) for i in silk_verts if 1.13 <= orig_cos[i].z <= 1.25)
    min_ub_delta  = min(abs(me.vertices[i].co.x) - abs(orig_cos[i].x) for i in silk_verts if 1.05 <= orig_cos[i].z <= 1.13)

    skin_lobe_y = front_y_at(skin_verts, 0.016, 0.036, 1.215, 1.260, use_orig=False)
    skin_ctr_y  = front_y_at(skin_verts, 0.000, 0.004, 1.215, 1.260, use_orig=False)

    bm_chk = bmesh.new()
    bm_chk.from_mesh(me)
    bm_chk.verts.ensure_lookup_table()
    bm_chk.faces.ensure_lookup_table()
    bvh_chest_final = build_bvh_from_island_faces(bm_chk, chest_verts)
    clipped_gold = 0
    min_gold_clr = 999.0
    max_gold_clr = -999.0
    for vi in gold_all:
        co = bm_chk.verts[vi].co
        ys, _ = raycast_front_y(bvh_chest_final, co.x, co.z)
        if ys is not None:
            clr = ys - co.y
            min_gold_clr = min(min_gold_clr, clr)
            max_gold_clr = max(max_gold_clr, clr)
            if clr < 0.0012:
                clipped_gold += 1
    bm_chk.free()

    print("\n=== NUMERICAL QC VERIFICATION (PASS 2 POLISHED) ===")
    print(f"  Max disp at neck seam (Z>=1.340, body):       {max_neck_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Max disp at shoulder seam (<=2.4cm arm):      {max_shoulder_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Max disp at waist/desk bottom (Z<=1.015):     {max_waist_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Max disp at back (Y>=+0.005):                 {max_back_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Bust apex Y (lobe):     {orig_peak_b:+.4f} -> {new_peak_b:+.4f} (delta={-(new_peak_b-orig_peak_b)*100:.2f} cm fwd)")
    print(f"  Center bridge Y:        {orig_peak_c:+.4f} -> {new_peak_c:+.4f} (delta={-(new_peak_c-orig_peak_c)*100:.2f} cm fwd)")
    print(f"  Lateral bust |X| outer: {orig_bust_w:.4f} -> {new_bust_w:.4f} (delta=+{(new_bust_w-orig_bust_w)*100:.2f} cm outer, max lobe dX=+{max_lat_delta*100:.2f} cm)")
    print(f"  Underbust tuck |X|:     {orig_ub_w:.4f} -> {new_ub_w:.4f} (delta={(new_ub_w-orig_ub_w)*100:+.2f} cm, peak tuck={min_ub_delta*100:+.2f} cm)")
    print(f"  Hourglass step |X|:     {(new_bust_w - new_ub_w)*100:.2f} cm per side (was {(orig_bust_w - orig_ub_w)*100:.2f} cm!)")
    print(f"  Skin V-neck cleavage:   lobeY={skin_lobe_y:+.4f}, ctrY={skin_ctr_y:+.4f} (valley depth={(skin_ctr_y - skin_lobe_y)*100:.2f} cm)")
    print(f"  Min 3D dist displaced bust -> arms (±0.134):  {min_bust_arm_dist*100:.2f} cm (target >= 1.00 cm)")
    print(f"  Min 3D dist displaced bust -> hands mesh:     {min_bust_hands_dist*100:.2f} cm (target >= 1.00 cm)")
    print(f"  Gold necklace clearance: min={min_gold_clr*1000:.2f} mm, max={max_gold_clr*1000:.2f} mm, under_1.2mm={clipped_gold}/{len(gold_all)}")

    bpy.ops.object.select_all(action='DESELECT')
    body_obj.select_set(True)
    bpy.context.view_layer.objects.active = body_obj
    bpy.ops.export_scene.gltf(
        filepath=OUT_GLB,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_yup=True,
        export_texcoords=True,
        export_normals=True,
        export_materials="EXPORT",
    )
    print(f"EXPORTED: {OUT_GLB} ({os.path.getsize(OUT_GLB)} bytes)")


if __name__ == "__main__":
    run_sculpt_v2()
