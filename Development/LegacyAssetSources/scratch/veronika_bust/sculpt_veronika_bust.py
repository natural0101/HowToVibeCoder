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
OUT_GLB = os.path.join(WORK_DIR, "char_hr_veronika_body_updated.glb")

HEAD_PIVOT = V((0.0, -0.045, 1.415))
ARM_L_PIVOT = V((0.138, -0.032, 1.298))
ARM_R_PIVOT = V((-0.138, -0.032, 1.298))


def smoothstep(edge0, edge1, x):
    if edge1 == edge0:
        return 1.0 if x >= edge1 else 0.0
    t = max(0.0, min(1.0, (x - edge0) / (edge1 - edge0)))
    return t * t * t * (t * (t * 6.0 - 15.0) + 10.0)  # quintic C2 smoothstep


def load_arm_kdtree():
    """Load arm_l and arm_r at their exact world pivots to build a KDTree for 0.0mm seam lock."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"))
    arml = [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]
    arml.location = ARM_L_PIVOT

    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"))
    armr = [o for o in bpy.data.objects if o not in before and o.type == 'MESH'][0]
    armr.location = ARM_R_PIVOT
    bpy.context.view_layer.update()

    arm_pts = [arml.matrix_world @ v.co for v in arml.data.vertices] + [armr.matrix_world @ v.co for v in armr.data.vertices]
    kd = KDTree(len(arm_pts))
    for i, p in enumerate(arm_pts):
        kd.insert(p, i)
    kd.balance()

    # Remove temporary reference arm objects so scene only has body for export
    for o in (arml, armr):
        mesh_data = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(mesh_data, do_unlink=True)
    return kd


def eval_bust_displacement(co, kd_arm, role="silk"):
    """
    Smooth, anatomical, C2-continuous rounded teardrop bust displacement field in Blender space:
      X: left/right
      Y: -Y is FRONT (+front), +Y is back
      Z: vertical UP (1.06=waist, 1.195=bust apex, 1.31=shoulder, 1.39=collar, 1.415=neck)

    Strictly ZERO displacement at:
      - Neck seam: Z >= 1.340
      - Lower waist / desk cutoff: Z <= 1.070
      - Back: Y >= -0.052
      - Armhole / shoulder seams: any vertex within 3.2 cm of arm_l / arm_r meshes!
    """
    x, y, z = co.x, co.y, co.z

    # 1) Hard C2 vertical & depth cutoffs
    if z <= 1.070 or z >= 1.340 or y >= -0.052:
        return V((0.0, 0.0, 0.0))

    # 2) Exact armhole/arm proximity lock (0.000mm for everything within 3.0cm of arms!)
    _, _, arm_dist = kd_arm.find(co)
    if arm_dist <= 0.030:
        return V((0.0, 0.0, 0.0))
    env_arm = smoothstep(0.030, 0.068, arm_dist)

    # Vertical envelope (smoothly hits exact 0 at 1.070 and 1.340)
    env_z = smoothstep(1.070, 1.125, z) * (1.0 - smoothstep(1.292, 1.340, z))

    # Front depth envelope (smoothly hits exact 0 at Y = -0.052, full by Y = -0.105)
    env_y = smoothstep(-0.052, -0.105, y)

    # Upper-outer shoulder guard
    upper_outer = smoothstep(1.250, 1.300, z) * smoothstep(0.085, 0.128, abs(x))
    env_shoulder = (1.0 - upper_outer) * env_arm

    env = env_z * env_y * env_shoulder
    if env <= 1e-7:
        return V((0.0, 0.0, 0.0))

    # 3) Lush, ROUNDED anatomical teardrop vertical profile (silky circular arc across Z=1.155..1.235, ZERO pointy corner!)
    #    Note: original blazer already has a subtle ridge at Z=1.2163, so centering the fuller lower arc
    #    around Z=1.188 with a smooth super-Gaussian plateau creates a truly round, natural feminine bust curve!
    z_apex = 1.188
    dz = z - z_apex
    if dz >= 0.0:
        # Gentle organic upper chest slope rising smoothly from collarbone
        fz = math.exp(-0.5 * (dz / 0.068) ** 2.15)
    else:
        # Full, round, lush lower-bust arc curving cleanly into underbust ribcage
        fz = math.exp(-0.5 * (abs(dz) / 0.052) ** 2.45)

    # Soft lower-hemisphere fullness for natural rounded teardrop silhouette
    fz_low = math.exp(-0.5 * (abs(z - 1.166) / 0.036) ** 2.2)
    fz_shape = 0.78 * fz + 0.28 * fz_low

    # 4) Bilateral paired anatomical breast lobes centered at X = ±0.058
    x_c = 0.058
    lobe_sum = 0.0
    for sx in (-1.0, 1.0):
        dx = x - sx * x_c
        is_inward = (dx * sx) < 0.0
        sigma_x = 0.037 if is_inward else 0.050
        lobe_sum += math.exp(-0.5 * (dx / sigma_x) ** 2.0)

    # Cohesive tailored-wrap bridge across sternum
    # CRITICAL: Use IDENTICAL forward displacement magnitude for silk, skin, and plum
    # along the V-neck zone so ZERO silk triangles ever poke through the peach skin!
    center_gauss = math.exp(-0.5 * (x / 0.044) ** 2.0)
    vneck_t = smoothstep(1.190, 1.245, z)
    bridge_w = 0.22 * (1.0 - 0.35 * vneck_t)
    bridge = bridge_w * center_gauss

    # Unified peak forward projection (5.1 cm at breast lobes -> lush, natural, feminine, zero cartoon!)
    peak_fwd = 0.051
    combined_fwd = (lobe_sum + bridge) * fz_shape * env
    dy = -peak_fwd * combined_fwd  # -Y is forward (+front)

    # 5) Subtle natural outward lateral fullness on front-outer bust (gives shapely hourglass front contour!)
    env_lat_y = smoothstep(-0.058, -0.105, y)
    lat_x_profile = smoothstep(0.025, 0.072, abs(x)) * math.exp(-0.5 * ((abs(x) - 0.105) / 0.052) ** 2.0)
    lat_z_profile = math.exp(-0.5 * ((z - 1.190) / 0.046) ** 2.0) * env_z
    dx_out = math.copysign(0.015, x) * lat_x_profile * lat_z_profile * env_lat_y * env_shoulder if abs(x) > 1e-5 else 0.0

    # Keep skin column lateral stretch restrained so skin stays neatly inside V-neck lapels
    if role == "skin":
        dx_out *= 0.20

    # 6) Subtle natural anatomical downward gravity drape on projecting lower bust (-Z)
    dz_drape = -0.0055 * lobe_sum * math.exp(-0.5 * ((z - 1.186) / 0.048) ** 2.0) * env

    return V((dx_out, dy, dz_drape))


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


def raycast_front_y(bvh, x, z, y_start=-0.50):
    hit_loc, hit_norm, _, _ = bvh.ray_cast(V((x, y_start, z)), V((0.0, 1.0, 0.0)), 1.0)
    if hit_loc is not None:
        return hit_loc.y, hit_norm
    return None, None


def group_vertices_into_rings_by_param(bm, vert_indices, key_fn, tol=0.0022):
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
    """
    Smooth a 1D curve of front-Y values (where SMALLER/MORE NEGATIVE = MORE FORWARD)
    while strictly staying <= raw vals (never sinking behind the surface!) and avoiding kinks.
    """
    n = len(vals)
    if n < 3:
        return list(vals)
    # First build a smooth curve that hugs from the front (smaller Y) side without dips
    cur = list(vals)
    for _ in range(passes):
        nxt = list(cur)
        for i in range(1, n - 1):
            avg = 0.25 * cur[i - 1] + 0.50 * cur[i] + 0.25 * cur[i + 1]
            # Only move MORE FORWARD (smaller Y) if needed to smooth out concave jogs, never sink behind raw!
            nxt[i] = min(vals[i], avg)
        cur = nxt
    return cur


def run_sculpt():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kd_arm = load_arm_kdtree()
    # Clean factory reset so imported body keeps exact original material names (no .001/.002 suffixes!)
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

    # Record original silk-to-skin offset & lapel-to-silk offset BEFORE displacement!
    bvh_silk_orig = build_bvh_from_island_faces(bm, silk_verts)
    bvh_skin_orig = build_bvh_from_island_faces(bm, skin_verts)

    # Record original signed offset of every plum vertex relative to original silk front
    plum_orig_offsets = {}
    for comp in plum_islands:
        for vi in comp:
            co = bm.verts[vi].co
            ys, _ = raycast_front_y(bvh_silk_orig, co.x, co.z)
            if ys is not None:
                plum_orig_offsets[vi] = co.y - ys  # negative means in front of silk

    # Record original silk vertices that were recessed behind skin inside V-neck
    silk_orig_behind_skin = set()
    for vi in silk_verts:
        co = bm.verts[vi].co
        if co.z > 1.195 and co.y < -0.06:
            yskin, _ = raycast_front_y(bvh_skin_orig, co.x, co.z)
            if yskin is not None and co.y >= yskin - 0.0015:
                silk_orig_behind_skin.add(vi)

    # 1) Apply unified anatomical bust sculpt to SILK and SKIN
    for vi in silk_verts:
        v = bm.verts[vi]
        v.co += eval_bust_displacement(orig_cos[vi], kd_arm, role="silk")

    for vi in skin_verts:
        v = bm.verts[vi]
        v.co += eval_bust_displacement(orig_cos[vi], kd_arm, role="skin")

    # 2) Clean V-neck recess preservation: every silk vertex that was originally behind the
    #    décolletage skin inside the V-neck MUST remain cleanly >= 4.0 mm behind the displaced skin!
    #    (Only touches Z < 1.340 so collar/neck seam Z >= 1.340 remains 100% locked!)
    bvh_skin_new = build_bvh_from_island_faces(bm, skin_verts)
    recess_fixes = 0
    for vi in silk_orig_behind_skin:
        v = bm.verts[vi]
        if orig_cos[vi].z >= 1.340:
            continue
        yskin, _ = raycast_front_y(bvh_skin_new, v.co.x, v.co.z)
        if yskin is not None:
            min_y = yskin + 0.0045
            if v.co.y < min_y:
                v.co.y = min_y
                recess_fixes += 1
    print(f"V-neck silk recess fixes (preserving exact clean V-opening): {recess_fixes}")

    # 3) Sculpt & conform PLUM shawl lapels preserving their exact standing thickness over displaced silk!
    bvh_silk_new = build_bvh_from_island_faces(bm, silk_verts)
    lapel_adjusts = 0
    for comp in plum_islands:
        for vi in comp:
            v = bm.verts[vi]
            v.co += eval_bust_displacement(orig_cos[vi], kd_arm, role="plum")

        # Enforce exact original standing offset above displaced silk in the deformed band (1.075..1.335)
        for vi in comp:
            v = bm.verts[vi]
            oz = orig_cos[vi].z
            if 1.075 < oz < 1.335 and orig_cos[vi].y < -0.075 and vi in plum_orig_offsets:
                ysilk, _ = raycast_front_y(bvh_silk_new, v.co.x, v.co.z)
                if ysilk is not None:
                    # Smooth blend near boundaries 1.075..1.11 and 1.30..1.335
                    w = smoothstep(1.075, 1.115, oz) * (1.0 - smoothstep(1.295, 1.335, oz))
                    target_y = ysilk + plum_orig_offsets[vi]
                    # Also ensure front lapel faces stay cleanly in front of skin/silk (no sinking!)
                    if plum_orig_offsets[vi] < -0.001:
                        target_y = min(target_y, ysilk - 0.0022)
                    v.co.y = v.co.y * (1.0 - w) + target_y * w
                    lapel_adjusts += 1
    print(f"Lapel exact-thickness conform adjustments: {lapel_adjusts}")

    # 4) Conform GOLD Y-Lariat Necklace (V-chain, bead, lariat drop) smoothly ON TOP of chest!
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

    # 4a) V-chain rings along X (left side X<=0 and right side X>=0)
    vchain_rings = group_vertices_into_rings_by_param(bm, vchain_comp, lambda c: c.x, tol=0.0018)
    ring_centers = []
    ring_raw_y = []
    wire_r = 0.00165
    for _, r_verts in vchain_rings:
        cx = sum(bm.verts[vi].co.x for vi in r_verts) / len(r_verts)
        cy = sum(bm.verts[vi].co.y for vi in r_verts) / len(r_verts)
        cz = sum(bm.verts[vi].co.z for vi in r_verts) / len(r_verts)
        ys_hit = []
        for dx_s in (-0.0015, 0.0, 0.0015):
            for dz_s in (-0.0015, 0.0, 0.0015):
                yh, _ = raycast_front_y(bvh_chest, cx + dx_s, cz + dz_s)
                if yh is not None:
                    ys_hit.append(yh)
        y_tgt = (min(ys_hit) - wire_r - 0.0005) if ys_hit else cy
        ring_centers.append((cx, cy, cz))
        ring_raw_y.append(y_tgt)

    ring_smooth_y = smooth_upper_envelope(ring_raw_y, passes=5)
    bead_junction_y = None
    for idx, (_, r_verts) in enumerate(vchain_rings):
        cx, cy, cz = ring_centers[idx]
        shift_y = ring_smooth_y[idx] - cy
        for vi in r_verts:
            bm.verts[vi].co.y += shift_y
        if abs(cx) < 0.0025:
            bead_junction_y = ring_smooth_y[idx]

    # 4b) Lariat Bead rigidly seated at V-junction
    bead_cx = sum(bm.verts[vi].co.x for vi in bead_comp) / len(bead_comp)
    bead_cy = sum(bm.verts[vi].co.y for vi in bead_comp) / len(bead_comp)
    bead_cz = sum(bm.verts[vi].co.z for vi in bead_comp) / len(bead_comp)
    bead_hits = [raycast_front_y(bvh_chest, bead_cx + dx_s, bead_cz + dz_s)[0]
                 for dx_s in (-0.002, 0.0, 0.002) for dz_s in (-0.003, 0.0, 0.003)]
    bead_hits = [h for h in bead_hits if h is not None]
    bead_surf_y = min(bead_hits) if bead_hits else bead_cy
    bead_target_y = min(bead_surf_y - 0.0026, (bead_junction_y - 0.0005) if bead_junction_y is not None else bead_surf_y - 0.0026)
    bead_shift_y = bead_target_y - bead_cy
    for vi in bead_comp:
        bm.verts[vi].co.y += bead_shift_y

    # 4c) Lariat Vertical Bar Drop (Z: 1.204..1.288):
    #     A real gold lariat bar is a STRAIGHT rigid metallic bar anchored at the bead (top)
    #     and leaning tangentially over the frontmost chest/lapel surface with ZERO kink/hook!
    drop_rings = group_vertices_into_rings_by_param(bm, drop_comp, lambda c: c.z, tol=0.0018)
    drop_centers = []
    drop_raw_y = []
    drop_r = 0.00145
    for _, r_verts in drop_rings:
        cx = sum(bm.verts[vi].co.x for vi in r_verts) / len(r_verts)
        cy = sum(bm.verts[vi].co.y for vi in r_verts) / len(r_verts)
        cz = sum(bm.verts[vi].co.z for vi in r_verts) / len(r_verts)
        ys_hit = []
        for dx_s in (-0.0015, 0.0, 0.0015):
            for dz_s in (-0.0015, 0.0, 0.0015):
                yh, _ = raycast_front_y(bvh_chest, cx + dx_s, cz + dz_s)
                if yh is not None:
                    ys_hit.append(yh)
        y_tgt = (min(ys_hit) - drop_r - 0.0005) if ys_hit else cy
        drop_centers.append((cx, cy, cz))
        drop_raw_y.append(y_tgt)

    # Fit a perfectly straight rigid tangent line anchored at top bead (Z_top, Y_top):
    #   y_line(z) = y_top + slope * (z_top - z)
    # Choose the minimum (most forward) slope needed so y_line(z) <= drop_raw_y[i] for ALL rings!
    if len(drop_raw_y) >= 2:
        z_top = drop_centers[-1][2]
        y_top = min(drop_raw_y[-1], bead_junction_y) if bead_junction_y is not None else drop_raw_y[-1]
        # slope = (y - y_top) / (z_top - z); more negative slope tilts further forward (-Y) as z decreases
        min_slope = 0.0
        for idx in range(len(drop_raw_y) - 1):
            dz_bar = z_top - drop_centers[idx][2]
            if dz_bar > 0.002:
                req_slope = (drop_raw_y[idx] - y_top) / dz_bar
                if req_slope < min_slope:
                    min_slope = req_slope
        drop_smooth_y = [y_top + min_slope * (z_top - cz) for (_, _, cz) in drop_centers]
    else:
        drop_smooth_y = drop_raw_y

    for idx, (_, r_verts) in enumerate(drop_rings):
        cx, cy, cz = drop_centers[idx]
        shift_y = drop_smooth_y[idx] - cy
        for vi in r_verts:
            bm.verts[vi].co.y += shift_y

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
    gold_all = {vi for comp in gold_islands for vi in comp}
    non_gold = [i for i in range(len(me.vertices)) if i not in gold_all]

    max_neck_disp_body = max((me.vertices[i].co - orig_cos[i]).length for i in non_gold if orig_cos[i].z >= 1.340)
    max_waist_disp = max((me.vertices[i].co - orig_cos[i]).length for i in range(len(me.vertices)) if orig_cos[i].z <= 1.070)
    max_back_disp = max((me.vertices[i].co - orig_cos[i]).length for i in range(len(me.vertices)) if orig_cos[i].y >= -0.052)

    max_armhole_disp = 0.0
    min_bust_arm_dist = 999.0
    for i in range(len(me.vertices)):
        _, _, d_orig = kd_arm.find(orig_cos[i])
        if d_orig <= 0.030:
            max_armhole_disp = max(max_armhole_disp, (me.vertices[i].co - orig_cos[i]).length)
        if i in silk_verts and 1.12 <= me.vertices[i].co.z <= 1.25 and me.vertices[i].co.y < -0.08:
            _, _, d_new = kd_arm.find(me.vertices[i].co)
            min_bust_arm_dist = min(min_bust_arm_dist, d_new)

    def front_y_at(verts_idx, x_min, x_max, z_min, z_max, use_orig=False):
        src = orig_cos if use_orig else [v.co for v in me.vertices]
        ys = [src[i].y for i in verts_idx if x_min <= abs(src[i].x) <= x_max and z_min <= src[i].z <= z_max]
        return min(ys) if ys else 0.0

    orig_peak_b = front_y_at(silk_verts, 0.045, 0.075, 1.175, 1.220, use_orig=True)
    new_peak_b  = front_y_at(silk_verts, 0.045, 0.075, 1.175, 1.220, use_orig=False)
    orig_peak_c = front_y_at(silk_verts, 0.0, 0.015, 1.175, 1.220, use_orig=True)
    new_peak_c  = front_y_at(silk_verts, 0.0, 0.015, 1.175, 1.220, use_orig=False)

    # Gold necklace clearance check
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
            if clr < -0.0001:
                clipped_gold += 1
    bm_chk.free()

    print("\n=== NUMERICAL QC VERIFICATION (ITER 2) ===")
    print(f"  Max disp at neck seam (Z>=1.340, body):   {max_neck_disp_body*1000:.6f} mm (target: 0.000)")
    print(f"  Max disp at armhole seam (<=3.0cm arm):   {max_armhole_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Max disp at waist/desk cutoff (Z<=1.070): {max_waist_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Max disp at back (Y>=-0.052):             {max_back_disp*1000:.6f} mm (target: 0.000)")
    print(f"  Bust apex Y (|X|~.06, Z~1.20): {orig_peak_b:+.4f} -> {new_peak_b:+.4f} (delta={-(new_peak_b-orig_peak_b)*100:.2f} cm fwd)")
    print(f"  Center wrap Y (X~0, Z~1.20):   {orig_peak_c:+.4f} -> {new_peak_c:+.4f} (delta={-(new_peak_c-orig_peak_c)*100:.2f} cm fwd)")
    print(f"  Min distance bust front to arms/hands:    {min_bust_arm_dist*100:.2f} cm")
    print(f"  Gold necklace clearance: min={min_gold_clr*1000:.2f} mm, max={max_gold_clr*1000:.2f} mm, clipped={clipped_gold}/{len(gold_all)}")

    # Export updated GLB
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
    run_sculpt()
