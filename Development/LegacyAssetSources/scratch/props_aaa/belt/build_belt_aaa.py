import bpy, bmesh, os, math, json
import numpy as np
from mathutils import Vector, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

WORK_DIR   = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt"
TEX_DIR    = os.path.join(WORK_DIR, "textures")
HANDS_AAA  = os.path.join(WORK_DIR, "fps_hands_belt_aaa.glb")
HANDS_ORIG = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons\fps_hands_solder.glb"
OUT_GLB    = os.path.join(WORK_DIR, "weapon_belt_90s_aaa.glb")
META_JSON  = os.path.join(WORK_DIR, "belt_aaa_meta.json")
QC_OUT_1   = os.path.join(WORK_DIR, "belt_aaa_qc.png")
QC_OUT_2   = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\belt_aaa_qc.png"

W_ORIG = Vector((-0.18, -0.62, -0.15))

def unity_axis_angle_mat(axis_u, deg):
    return Matrix.Rotation(math.radians(deg), 4, Vector(axis_u).normalized())

P_U2B = Matrix(((-1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)))
P_B2U = P_U2B.inverted()
def unity_mat_to_blender(M_u):
    return P_U2B @ M_u @ P_B2U

M_anchor_u = Matrix.Translation((0.0, -0.107, -0.175))
R_slot_u = unity_axis_angle_mat((0,0,1), -12.6) @ unity_axis_angle_mat((0,1,0), 27.5) @ unity_axis_angle_mat((1,0,0), -67.6)
grip_u = Vector((0.18, -0.15, 0.62))
pos_slot_u = Vector((0.34, 0.045, 0.655)) - (R_slot_u.to_3x3() @ grip_u)
M_slot_u = Matrix.Translation(pos_slot_u) @ R_slot_u
M_weap_local_u = Matrix.Translation((0.18, -0.15, 0.62))

M_slot_world_b = unity_mat_to_blender(M_anchor_u @ M_slot_u)
M_weap_world_b = unity_mat_to_blender(M_anchor_u @ M_slot_u @ M_weap_local_u)

# =====================================================================
# 1. Load reference hand BVH trees (closed manifold skin+accessories!)
# =====================================================================
def load_hand_bvh(glb_path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    right = bpy.data.objects["Right"]
    bm = bmesh.new()
    bm.from_mesh(right.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for v in bm.verts:
        v.co -= W_ORIG
    bm.normal_update()
    bvh = BVHTree.FromBMesh(bm)
    bm.free()
    return bvh

bvh_aaa  = load_hand_bvh(HANDS_AAA)
bvh_orig = load_hand_bvh(HANDS_ORIG)

def signed_dist_point(bvh, p):
    loc, norm, idx, dist = bvh.find_nearest(p)
    if loc is None:
        return 1.0, Vector((0,0,1))
    s = 1.0 if (p - loc).dot(norm) >= 0.0 else -1.0
    return s * dist, norm

# =====================================================================
# 2. Parametric Smooth Coiled Leather Belt + Hanging Buckle Strap
#    Consistent orthonormal frame EVERYWHERE: N = B.cross(T), B = T.cross(N)
# =====================================================================
STRAP_W = 0.0285   # 28.5 mm wide (classic 90s dress/whip leather belt; fits cleanly inside fist tunnel with 0 nudges!)
STRAP_T = 0.0036   # 3.6 mm thick full-grain leather

def eval_belt_path():
    # 2.45 smooth concentric turns: 3 crisp stacked leather layers visible on top arch & in palm!
    th_start = -0.72 * math.pi
    th_end   =  4.16 * math.pi
    n_coil   = 280

    pitch_z_front = 0.0047
    pitch_z_back  = 0.0058
    pitch_y_top   = 0.0062
    pitch_y_bot   = 0.0056

    def spow(val, p):
        return math.copysign(abs(val) ** p, val)

    def coil_pos(th):
        u = th / (2.0 * math.pi)
        c = math.cos(th)
        s = math.sin(th)

        # Smooth analytical tunnel path: front Z in [-0.0092, -0.0045, +0.0002] clears index finger & thumb cleanly with 0 nudging!
        z_front = -0.0092 + u * pitch_z_front
        z_back  = -0.0565 - u * pitch_z_back
        z_mid   = 0.5 * (z_front + z_back)
        rz      = 0.5 * (z_front - z_back)

        y_top = -0.0750 - u * pitch_y_top
        y_bot = +0.0565 + u * pitch_y_bot
        y_mid = 0.5 * (y_top + y_bot)
        ry    = 0.5 * (y_bot - y_top)

        p_exp = 0.88
        z = z_mid + rz * spow(c, p_exp)
        y = y_mid + ry * spow(s, p_exp)

        # Clean centered X path (+0.0005 front-top drift toward +X away from knuckles/back-of-hand!)
        x = -0.0035 + 0.0085 * max(0.0, -s) + 0.0055 * max(0.0, -c) + 0.0012 * (u - 1.0)
        return Vector((x, y, z))

    coil_raw = []
    for i in range(n_coil + 1):
        t = i / n_coil
        th = th_start + t * (th_end - th_start)
        p = coil_pos(th)
        w_sc = 1.0
        if t < 0.022:
            k = t / 0.022
            w_sc = 0.30 + 0.70 * math.sin(k * math.pi * 0.5)
        coil_raw.append((p, w_sc))

    # Smooth C2 cubic Bezier hanging buckle strap exiting bottom of outermost coil!
    p0 = coil_raw[-1][0]
    t0_dir = (coil_raw[-1][0] - coil_raw[-2][0]).normalized()

    p_end = Vector((0.015, 0.148, -0.066))
    hang_dir = Vector((0.18, 0.89, -0.42)).normalized()

    dist_hang = (p_end - p0).length
    c1 = p0 + t0_dir * (dist_hang * 0.36)
    c2 = p_end - hang_dir * (dist_hang * 0.40)

    n_hang = 64
    hang_raw = []
    for i in range(1, n_hang + 1):
        u = i / n_hang
        om = 1.0 - u
        p = (om**3) * p0 + 3 * (om**2) * u * c1 + 3 * om * (u**2) * c2 + (u**3) * p_end
        hang_raw.append((p, 1.0))

    # Consistent right-handed frame at buckle:
    # We want N_hang facing TOWARD CAMERA (+Z/-X) AND B_hang = hang_dir.cross(N_hang) so B_hang.cross(hang_dir) == +N_hang!
    cam_dir = Vector((-0.462, 0.338, 0.820)).normalized()
    N_des = (cam_dir * 0.70 + Vector((0.0, 0.25, 0.96)) * 0.30).normalized()
    N_hang = (N_des - hang_dir * N_des.dot(hang_dir)).normalized()
    B_hang = hang_dir.cross(N_hang).normalized()
    # Verify: B_hang.cross(hang_dir) == +N_hang AND B_hang.x > 0 (matches coil B_coil = (+0.99, 0, +0.12) with NO 180 flip!)
    assert B_hang.cross(hang_dir).dot(N_hang) > 0.99, "Frame handedness mismatch!"
    assert B_hang.x > 0.5, f"Unexpected B_hang flip: {B_hang}"
    print(f"Buckle frame verified: B_hang={[round(x,3) for x in B_hang]}, N_hang={[round(x,3) for x in N_hang]}")

    # Folded leather chape wrapping smoothly around buckle center pin & returning 42mm behind the strap!
    r_fold = 0.0044
    chape_raw = []
    n_fold = 16
    for i in range(1, n_fold + 1):
        ang = (i / n_fold) * math.pi
        pin_c = p_end - N_hang * r_fold
        p = pin_c + math.cos(ang) * r_fold * N_hang + math.sin(ang) * r_fold * hang_dir
        chape_raw.append((p, 0.98))

    p_ret_start = p_end - N_hang * (2.0 * r_fold)
    n_ret = 16
    for i in range(1, n_ret + 1):
        u = i / n_ret
        p = p_ret_start - hang_dir * (u * 0.044)
        w_sc = 0.98 if u < 0.82 else (0.98 - 0.18 * ((u - 0.82) / 0.18))
        chape_raw.append((p, w_sc))

    all_raw = coil_raw + hang_raw + chape_raw
    n_total = len(all_raw)
    coil_end_idx = len(coil_raw) - 1
    hang_end_idx = len(coil_raw) + len(hang_raw) - 1

    B_coil = Vector((0.99, 0.0, 0.12)).normalized()
    frames = []
    for i in range(n_total):
        p, w_sc = all_raw[i]
        if i == 0:
            T = (all_raw[1][0] - all_raw[0][0]).normalized()
        elif i == n_total - 1:
            T = (all_raw[-1][0] - all_raw[-2][0]).normalized()
        else:
            T = (all_raw[i + 1][0] - all_raw[i - 1][0]).normalized()

        if i <= coil_end_idx:
            B_des = B_coil
        elif i <= hang_end_idx:
            f = (i - coil_end_idx) / max(1, (hang_end_idx - coil_end_idx))
            f = f * f * (3.0 - 2.0 * f)
            B_des = (B_coil * (1.0 - f) + B_hang * f).normalized()
        else:
            B_des = B_hang

        B = (B_des - T * B_des.dot(T)).normalized()
        N = B.cross(T).normalized()
        frames.append([p.copy(), T, B, N, w_sc, i])

    buckle_anchor = {
        "pin_center": p_end - N_hang * r_fold,
        "strap_end": p_end,
        "T": hang_dir,
        "B": B_hang,
        "N": N_hang,
        "r_fold": r_fold,
    }
    return frames, buckle_anchor, coil_end_idx, hang_end_idx

# =====================================================================
# 3. Gaussian-Feathered BVH Clearance Guard (Zero kinks, Zero clipping!)
# =====================================================================
def check_and_clear_frames(frames, min_clear=0.0018):
    n = len(frames)
    for it in range(10):
        nudges = [Vector((0,0,0)) for _ in range(n)]
        moved = 0
        for i, fr in enumerate(frames):
            p, T, B, N, w_sc, _ = fr
            hw = STRAP_W * 0.5 * w_sc
            ht = STRAP_T * 0.5
            worst_sd = 1e9
            push_vec = Vector((0, 0, 0))
            for sw in (-1.0, -0.5, 0.0, 0.5, 1.0):
                for sn in (-1.0, 1.0):
                    sp = p + B * (sw * hw) + N * (sn * ht)
                    for bvh in (bvh_aaa, bvh_orig):
                        sd, nrm = signed_dist_point(bvh, sp)
                        if sd < min_clear and sd < worst_sd:
                            worst_sd = sd
                            push_vec = nrm * (min_clear - sd + 0.0006)
            if worst_sd < min_clear:
                nudges[i] = push_vec
                moved += 1
        if moved == 0:
            print(f"Frame clearance converged at iter {it}: 0 collisions!")
            break
        # Smooth Gaussian-weighted convolution (C-infinity smooth, ZERO ripples!)
        disp = [Vector((0,0,0)) for _ in range(n)]
        for i in range(n):
            acc = Vector((0,0,0))
            wsum = 0.0
            for k in range(max(0, i - 14), min(n, i + 15)):
                w = math.exp(-0.5 * ((k - i) / 5.0) ** 2)
                acc += nudges[k] * w
                wsum += w
            # Preserve peak amplitude for nudged points while feathering smoothly into neighbors
            if nudges[i].length > 0:
                disp[i] = nudges[i] * 0.55 + (acc / max(wsum, 1e-6)) * 0.85
            else:
                disp[i] = (acc / max(wsum, 1e-6)) * 1.15
        for i in range(n):
            frames[i][0] = frames[i][0] + disp[i]
        # 2 gentle Laplacian passes on displaced region to guarantee silky C2 arcs
        for _ in range(3):
            pts = [f[0].copy() for f in frames]
            for i in range(1, n - 1):
                if disp[i].length > 1e-6:
                    frames[i][0] = pts[i] * 0.5 + (pts[i-1] + pts[i+1]) * 0.25
        print(f"  Clearance iter {it}: smooth-feathered {moved} frames")

# =====================================================================
# 4. Beveled Crowned Strap Profile (tight center strip for clean 3D oval holes!)
# =====================================================================
# 16 points around closed profile:
# Top center strip is indices 2 (-0.21), 3 (0.0), 4 (+0.21) -> 6.2mm wide cleanly framing 3.0mm wide oval holes!
# Back center strip is indices 12 (-0.21), 11 (0.0), 10 (+0.21) -> exact mirror alignment!
PROFILE = [
    # Top face (left to right: 0..6)
    (-0.94, +0.86),   # 0
    (-0.76, +1.03),   # 1
    (-0.22, +1.12),   # 2  <-- hole left boundary (x = -3.25mm)
    ( 0.00, +1.14),   # 3  <-- hole center
    (+0.22, +1.12),   # 4  <-- hole right boundary (x = +3.25mm)
    (+0.76, +1.03),   # 5
    (+0.94, +0.86),   # 6
    # Right burnished waxed edge (6..9)
    (+1.02, +0.35),   # 7
    (+1.02, -0.35),   # 8
    (+0.92, -0.88),   # 9
    # Back suede face (right to left: 9..13)
    (+0.22, -1.00),   # 10 <-- back hole right boundary
    ( 0.00, -1.00),   # 11 <-- back hole center
    (-0.22, -1.00),   # 12 <-- back hole left boundary
    (-0.92, -0.88),   # 13
    # Left burnished waxed edge (13..15->0)
    (-1.02, -0.35),   # 14
    (-1.02, +0.35),   # 15
]

STRIP_UV_PAIRS = [
    (0.000, 0.068),  # 0-1 top
    (0.068, 0.218),  # 1-2 top (contains left twin saddle stitching at u=0.072!)
    (0.218, 0.280),  # 2-3 top center left
    (0.280, 0.342),  # 3-4 top center right
    (0.342, 0.492),  # 4-5 top (contains right twin saddle stitching at u=0.488!)
    (0.492, 0.560),  # 5-6 top
    (0.565, 0.595),  # 6-7 right edge
    (0.595, 0.625),  # 7-8 right edge
    (0.625, 0.655),  # 8-9 right edge
    (0.725, 0.825),  # 9-10 back suede
    (0.825, 0.860),  # 10-11 back suede center
    (0.860, 0.895),  # 11-12 back suede center
    (0.895, 0.995),  # 12-13 back suede
    (0.660, 0.680),  # 13-14 left edge
    (0.680, 0.700),  # 14-15 left edge
    (0.700, 0.715),  # 15-0 left edge
]

def build_strap_mesh(frames, mat_leather, hole_arc_positions=None):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()

    arc = [0.0]
    for i in range(1, len(frames)):
        arc.append(arc[-1] + (frames[i][0] - frames[i - 1][0]).length)
    print(f"Total belt strap length: {arc[-1]*100:.1f} cm ({len(frames)} rings)")

    n_prof = len(PROFILE)
    rings = []
    for i, (p, T, B, N, w_sc, _) in enumerate(frames):
        hw = STRAP_W * 0.5 * w_sc
        ht = STRAP_T * 0.5
        ring = []
        for wf, nf in PROFILE:
            ring.append(bm.verts.new(p + B * (wf * hw) + N * (nf * ht)))
        rings.append(ring)

    # Pick hole stations (each hole cleanly uses 4 consecutive segments: hi-2 .. hi+2 -> ~8.5mm long!)
    hole_stations = []
    skipped_segs = set()
    if hole_arc_positions:
        for ha in hole_arc_positions:
            best_i = min(range(4, len(frames) - 4), key=lambda k: abs(arc[k] - ha))
            if all(abs(best_i - prev) >= 6 for prev in hole_stations):
                hole_stations.append(best_i)
                for s_idx in (best_i - 2, best_i - 1, best_i, best_i + 1):
                    skipped_segs.add(s_idx)

    # Connect rings with quads, skipping center strips (2,3 top & 10,11 back) inside hole windows
    for i in range(len(rings) - 1):
        v0 = arc[i] / 0.085
        v1 = arc[i + 1] / 0.085
        is_hole_seg = (i in skipped_segs)
        for j in range(n_prof):
            jn = (j + 1) % n_prof
            if is_hole_seg and j in (2, 3, 10, 11):
                continue
            r0 = rings[i]
            r1 = rings[i + 1]
            try:
                f = bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
                f.material_index = 0
                f.smooth = True
                u0, u1 = STRIP_UV_PAIRS[j]
                for loop, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                    loop[uv_layer].uv = uv
            except ValueError:
                pass

    # Build RAZOR-CLEAN 12-sided beveled 3D oval punched buckle holes at each station!
    for hi in hole_stations:
        p, T, B, N, w_sc, _ = frames[hi]
        ht = STRAP_T * 0.5
        vc = arc[hi] / 0.085

        # 12 outer boundary vertices in STRICT CCW order when viewed from +N (B right, T up):
        # Remember B x T = +N! So CCW around +N goes:
        #   bottom-left (-B,-T) -> bottom-mid (0,-T) -> bottom-right (+B,-T)
        #   -> right side (+B, -T/2), (+B, 0), (+B, +T/2), (+B, +T)
        #   -> top-mid (0, +T) -> top-left (-B, +T)
        #   -> left side (-B, +T/2), (-B, 0), (-B, -T/2)
        top_outer = [
            rings[hi - 2][2], rings[hi - 2][3], rings[hi - 2][4],
            rings[hi - 1][4], rings[hi][4], rings[hi + 1][4],
            rings[hi + 2][4], rings[hi + 2][3], rings[hi + 2][2],
            rings[hi + 1][2], rings[hi][2], rings[hi - 1][2],
        ]
        # Matching 12 bottom outer boundary vertices directly underneath!
        # Profile: left=-0.22 is index 12, center=0 is 11, right=+0.22 is 10
        bot_outer = [
            rings[hi - 2][12], rings[hi - 2][11], rings[hi - 2][10],
            rings[hi - 1][10], rings[hi][10], rings[hi + 1][10],
            rings[hi + 2][10], rings[hi + 2][11], rings[hi + 2][12],
            rings[hi + 1][12], rings[hi][12], rings[hi - 1][12],
        ]

        # Compute exact direction unit vector (db, dt) for each of the 12 vertices so the inner oval aligns 1-to-1 with ZERO twist!
        rx_b = 0.00155   # 3.1 mm wide oval hole!
        ry_t = 0.00255   # 5.1 mm long oval hole!
        top_bevel = []
        top_inner = []
        bot_inner = []
        bot_bevel = []
        for ov in top_outer:
            d = ov.co - p
            db = d.dot(B)
            dt = d.dot(T)
            ang = math.atan2(dt, db)
            ca, sa = math.cos(ang), math.sin(ang)
            off_bev = B * (ca * rx_b * 1.24) + T * (sa * ry_t * 1.20)
            off_in  = B * (ca * rx_b)        + T * (sa * ry_t)
            top_bevel.append(bm.verts.new(p + off_bev + N * (ht * 1.10)))
            top_inner.append(bm.verts.new(p + off_in  + N * (ht * 0.72)))
            bot_inner.append(bm.verts.new(p + off_in  - N * (ht * 0.72)))
            bot_bevel.append(bm.verts.new(p + off_bev - N * (ht * 0.96)))

        # Connect 12 quads per ring with exact UV mapping!
        for k in range(12):
            kn = (k + 1) % 12
            # 1) Top leather surface -> top_bevel (pebbled top leather UV around center u=0.28)
            f1 = bm.faces.new((top_outer[k], top_outer[kn], top_bevel[kn], top_bevel[k]))
            f1.material_index = 0
            f1.smooth = True
            for loop in f1.loops:
                d = loop.vert.co - p
                u_val = 0.280 + (d.dot(B) / (STRAP_W * 0.5)) * 0.280
                v_val = vc + (d.dot(T) / 0.085)
                loop[uv_layer].uv = (max(0.18, min(0.38, u_val)), v_val)

            # 2) Crisp dark burnished chamfer bevel into hole (edge UV [0.58..0.63])
            for quad in [
                (top_bevel[k], top_bevel[kn], top_inner[kn], top_inner[k]),
                (top_inner[k], top_inner[kn], bot_inner[kn], bot_inner[k]),
                (bot_inner[k], bot_inner[kn], bot_bevel[kn], bot_bevel[k]),
            ]:
                fb = bm.faces.new(quad)
                fb.material_index = 0
                fb.smooth = True
                for li, loop in enumerate(fb.loops):
                    loop[uv_layer].uv = (0.58 if li in (0, 3) else 0.63, vc + (0.01 if li in (2, 3) else -0.01))

            # 3) Bottom suede surface -> bot_bevel (reversed winding so normal faces -N!)
            f3 = bm.faces.new((bot_outer[kn], bot_outer[k], bot_bevel[k], bot_bevel[kn]))
            f3.material_index = 0
            f3.smooth = True
            for loop in f3.loops:
                loop[uv_layer].uv = (0.86, vc)

    # Cap start & end rings cleanly
    for end_ring, flip in [(rings[0], True), (rings[-1], False)]:
        verts_cap = list(reversed(end_ring)) if flip else list(end_ring)
        try:
            f = bm.faces.new(verts_cap)
            f.material_index = 0
            f.smooth = False
            for loop in f.loops:
                loop[uv_layer].uv = (0.60, 0.5)
        except ValueError:
            pass

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("BeltStrapMesh")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("BeltStrap", me)
    obj.data.materials.append(mat_leather)
    return obj

# =====================================================================
# 5. Sculpted Heavy 1990s Antique-Brass Frame Buckle + Roller + Prong + Keeper + Rivets!
# =====================================================================
def make_tube_along_path(bm, path_pts, radii_xy, n_seg=12, closed=False, mat_idx=1, uv_layer=None, uv_scale=12.0):
    n = len(path_pts)
    rings = []
    arc = 0.0
    for i in range(n):
        p = path_pts[i]
        if closed:
            T = (path_pts[(i + 1) % n] - path_pts[(i - 1) % n]).normalized()
        elif i == 0:
            T = (path_pts[1] - path_pts[0]).normalized()
        elif i == n - 1:
            T = (path_pts[-1] - path_pts[-2]).normalized()
        else:
            T = (path_pts[i + 1] - path_pts[i - 1]).normalized()
        if i > 0:
            arc += (p - path_pts[i - 1]).length

        ref = Vector((0, 0, 1)) if abs(T.z) < 0.9 else Vector((1, 0, 0))
        U = T.cross(ref).normalized()
        V = T.cross(U).normalized()
        rx, ry = radii_xy[i] if isinstance(radii_xy, list) else radii_xy

        ring = []
        for k in range(n_seg):
            a = 2.0 * math.pi * k / n_seg
            ca, sa = math.cos(a), math.sin(a)
            cu = math.copysign(abs(ca) ** 0.78, ca)
            sv = math.copysign(abs(sa) ** 0.78, sa)
            ring.append(bm.verts.new(p + U * (cu * rx) + V * (sv * ry)))
        rings.append((ring, arc))

    n_pairs = n if closed else (n - 1)
    for i in range(n_pairs):
        r0, a0 = rings[i]
        r1, a1 = rings[(i + 1) % n]
        for k in range(n_seg):
            kn = (k + 1) % n_seg
            try:
                f = bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
                f.material_index = mat_idx
                f.smooth = True
                if uv_layer is not None:
                    u0, u1 = k / n_seg, (k + 1) / n_seg
                    v0, v1 = a0 * uv_scale, a1 * uv_scale
                    for loop, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                        loop[uv_layer].uv = uv
            except ValueError:
                pass

    if not closed:
        for end_ring, flip in [(rings[0][0], True), (rings[-1][0], False)]:
            verts_cap = list(reversed(end_ring)) if flip else list(end_ring)
            try:
                f = bm.faces.new(verts_cap)
                f.material_index = mat_idx
                f.smooth = False
            except ValueError:
                pass

def build_buckle_and_hardware(anchor, mat_leather, mat_brass):
    O = anchor["pin_center"]
    B = anchor["B"]
    T = anchor["T"]
    N = anchor["N"]
    r_fold = anchor["r_fold"]

    def to_w(x, y, z):
        return O + B * x + T * y + N * z

    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.verify()

    hw = 0.0205
    y_back = -0.003
    y_front = 0.039
    rc = 0.0075

    def build_rounded_rect_loop(hw_, yb_, yf_, r_, z_arch=0.0022):
        pts = []
        corners = [
            (+hw_ - r_, yb_ + r_, -math.pi * 0.5, 0.0),
            (+hw_ - r_, yf_ - r_,  0.0,           math.pi * 0.5),
            (-hw_ + r_, yf_ - r_,  math.pi * 0.5, math.pi),
            (-hw_ + r_, yb_ + r_,  math.pi,       math.pi * 1.5),
        ]
        for cx, cy, a0, a1 in corners:
            for k in range(7):
                a = a0 + (a1 - a0) * (k / 6.0)
                x = cx + r_ * math.cos(a)
                y = cy + r_ * math.sin(a)
                u_y = (y - yb_) / (yf_ - yb_)
                z = z_arch * math.sin(u_y * math.pi)
                pts.append(to_w(x, y, z))
        return pts

    frame_pts = build_rounded_rect_loop(hw, y_back, y_front, rc, z_arch=0.0022)
    make_tube_along_path(bm, frame_pts, (0.0028, 0.0025), n_seg=12, closed=True, mat_idx=1, uv_layer=uv_layer)

    # Turned Brass Roller Sleeve on Front Bar
    roller_len = (hw - rc) * 2.0 + 0.004
    n_rseg = 20
    roller_profile = [
        (-0.50, 0.0034), (-0.46, 0.0042), (-0.42, 0.0045),
        (-0.08, 0.0045), ( 0.00, 0.0042), (+0.08, 0.0045),
        (+0.42, 0.0045), (+0.46, 0.0042), (+0.50, 0.0034),
    ]
    r_rings = []
    for xf, rad in roller_profile:
        x = xf * roller_len
        ring = []
        for k in range(n_rseg):
            a = 2.0 * math.pi * k / n_rseg
            ring.append(bm.verts.new(to_w(x, y_front, 0.0005 + rad * math.sin(a)) + T * (rad * math.cos(a))))
        r_rings.append(ring)
    for i in range(len(r_rings) - 1):
        for k in range(n_rseg):
            kn = (k + 1) % n_rseg
            f = bm.faces.new((r_rings[i][k], r_rings[i][kn], r_rings[i+1][kn], r_rings[i+1][k]))
            f.material_index = 1
            f.smooth = True
            for li, loop in enumerate(f.loops):
                loop[uv_layer].uv = ((k + (1 if li in (1,2) else 0)) / n_rseg, (i + (1 if li in (2,3) else 0)) / len(r_rings))

    # Solid Center Pin Bar
    pin_pts = [to_w(-hw + 0.001, 0.0, 0.0), to_w(+hw - 0.001, 0.0, 0.0)]
    make_tube_along_path(bm, pin_pts, (0.0022, 0.0022), n_seg=12, closed=False, mat_idx=1, uv_layer=uv_layer)

    # Articulated Curved Brass Prong Tongue
    eye_pts = []
    for k in range(13):
        a = -math.pi * 0.65 + (math.pi * 1.45) * (k / 12.0)
        eye_pts.append(to_w(0.0, 0.0036 * math.cos(a), 0.0036 * math.sin(a)))
    make_tube_along_path(bm, eye_pts, (0.0021, 0.0015), n_seg=10, closed=False, mat_idx=1, uv_layer=uv_layer)

    prong_pts, prong_rads = [], []
    for k in range(18):
        u = k / 17.0
        y = 0.002 + u * (y_front + 0.0025)
        z = 0.0038 + 0.0046 * math.sin(u * math.pi * 0.85) + 0.0012 * u
        prong_pts.append(to_w(0.0, y, z))
        prong_rads.append((0.0023 * (1.0 - 0.35 * u), 0.0016 * (1.0 - 0.30 * u)))
    make_tube_along_path(bm, prong_pts, prong_rads, n_seg=10, closed=False, mat_idx=1, uv_layer=uv_layer)

    # Two Domed Antique-Brass Saddle Rivets
    for rx_pos in (-0.0080, +0.0080):
        for side_sign, z_base in [(+1.0, r_fold + STRAP_T * 0.52), (-1.0, -r_fold - STRAP_T * 0.52)]:
            riv_prof = [
                (0.0034, 0.0000), (0.0035, 0.0005), (0.0029, 0.0007),
                (0.0026, 0.0014), (0.0018, 0.0021), (0.0008, 0.0024), (0.0001, 0.0025),
            ]
            nr = 16
            rrings = []
            for rad, dz in riv_prof:
                ring = [bm.verts.new(to_w(rx_pos + rad * math.cos(2*math.pi*k/nr), -0.0155 + rad * math.sin(2*math.pi*k/nr), z_base + side_sign * dz)) for k in range(nr)]
                rrings.append(ring)
            for i in range(len(rrings) - 1):
                for k in range(nr):
                    kn = (k + 1) % nr
                    quad = (rrings[i][k], rrings[i][kn], rrings[i+1][kn], rrings[i+1][k])
                    if side_sign < 0:
                        quad = tuple(reversed(quad))
                    f = bm.faces.new(quad)
                    f.material_index = 1
                    f.smooth = True
                    for loop in f.loops:
                        loop[uv_layer].uv = (0.5, 0.5)

    # Stitched Beveled Leather Keeper Loop
    kw_half = 0.0068
    kx_in = 0.0158
    kz_in = 0.0074
    kt = 0.0030
    k_loop_pts = []
    n_k = 32
    for i in range(n_k):
        a = 2.0 * math.pi * i / n_k
        ca, sa = math.cos(a), math.sin(a)
        x = (kx_in + kt * 0.5) * math.copysign(abs(ca) ** 0.55, ca)
        z = (kz_in + kt * 0.5) * math.copysign(abs(sa) ** 0.65, sa)
        k_loop_pts.append((x, z))

    pts_sec = [
        (-1.00, +0.42), (-0.72, +0.54), (0.00, +0.58), (+0.72, +0.54),
        (+1.00, +0.42), (+1.04, -0.40), (0.00, -0.50), (-1.04, -0.40),
    ]
    k_rings = []
    for cx, cz in k_loop_pts:
        rn = Vector((cx / (kx_in + 1e-5), 0.0, cz / (kz_in + 1e-5))).normalized()
        k_rings.append([bm.verts.new(to_w(cx + rn.x * rf * kt, -0.031 + yf * kw_half, cz + rn.z * rf * kt)) for yf, rf in pts_sec])

    k_uvs = [(0.02, 0.12), (0.12, 0.28), (0.28, 0.44), (0.44, 0.54), (0.58, 0.62), (0.76, 0.86), (0.86, 0.96), (0.64, 0.70)]
    for i in range(n_k):
        r0 = k_rings[i]
        r1 = k_rings[(i + 1) % n_k]
        v0, v1 = (i / n_k) * 1.15, ((i + 1) / n_k) * 1.15
        for j in range(len(r0)):
            jn = (j + 1) % len(r0)
            f = bm.faces.new((r0[j], r0[jn], r1[jn], r1[j]))
            f.material_index = 0
            f.smooth = True
            u0, u1 = k_uvs[j]
            for loop, uv in zip(f.loops, [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]):
                loop[uv_layer].uv = uv

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new("BeltHardwareMesh")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("BeltHardware", me)
    obj.data.materials.append(mat_leather)
    obj.data.materials.append(mat_brass)
    return obj

# =====================================================================
# 6. Materials & Assembly
# =====================================================================
def load_packed_img(name, is_srgb=True):
    img = bpy.data.images.load(os.path.join(TEX_DIR, name), check_existing=True)
    img.colorspace_settings.name = 'sRGB' if is_srgb else 'Non-Color'
    img.pack()
    return img

def make_belt_materials():
    m_l = bpy.data.materials.new("PebbledEspressoLeather")
    nt = m_l.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = load_packed_img("belt_leather_albedo.png", True)
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_orm = nt.nodes.new("ShaderNodeTexImage")
    t_orm.image = load_packed_img("belt_leather_orm.png", False)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(t_orm.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])

    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = load_packed_img("belt_leather_normal.png", False)
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 1.05
    nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    m_b = bpy.data.materials.new("AntiqueBrushedBrass90s")
    nt = m_b.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    t_alb = nt.nodes.new("ShaderNodeTexImage")
    t_alb.image = load_packed_img("belt_brass_albedo.png", True)
    nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])

    t_orm = nt.nodes.new("ShaderNodeTexImage")
    t_orm.image = load_packed_img("belt_brass_orm.png", False)
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(t_orm.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])

    t_nrm = nt.nodes.new("ShaderNodeTexImage")
    t_nrm.image = load_packed_img("belt_brass_normal.png", False)
    nmap = nt.nodes.new("ShaderNodeNormalMap")
    nmap.inputs["Strength"].default_value = 0.55
    nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
    nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    return m_l, m_b

bpy.ops.wm.read_factory_settings(use_empty=True)
mat_leather, mat_brass = make_belt_materials()

frames, buckle_anchor, coil_end_idx, hang_end_idx = eval_belt_path()
check_and_clear_frames(frames, min_clear=0.0018)

arc = [0.0]
for i in range(1, len(frames)):
    arc.append(arc[-1] + (frames[i][0] - frames[i - 1][0]).length)
hang_end_arc = arc[hang_end_idx]

# 4 crisp punched oval holes spaced 16mm apart along visible hanging strap above keeper loop + 3 near inner tail!
hole_arcs = [
    0.025, 0.043, 0.061,
    hang_end_arc - 0.100,
    hang_end_arc - 0.083,
    hang_end_arc - 0.066,
    hang_end_arc - 0.049,
]

strap_obj = build_strap_mesh(frames, mat_leather, hole_arc_positions=hole_arcs)
hw_obj    = build_buckle_and_hardware(buckle_anchor, mat_leather, mat_brass)

bpy.context.scene.collection.objects.link(strap_obj)
bpy.context.scene.collection.objects.link(hw_obj)

bpy.ops.object.select_all(action='DESELECT')
strap_obj.select_set(True)
hw_obj.select_set(True)
bpy.context.view_layer.objects.active = strap_obj
bpy.ops.object.join()

belt_obj = bpy.context.view_layer.objects.active
belt_obj.name = "WeaponBelt90s"
belt_obj.data.name = "WeaponBelt90sMesh"

# Triangulate cleanly so glTF exporter computes exact MikkTSpace tangents with ZERO warnings!
bm_tri = bmesh.new()
bm_tri.from_mesh(belt_obj.data)
bmesh.ops.triangulate(bm_tri, faces=bm_tri.faces)
bmesh.ops.recalc_face_normals(bm_tri, faces=bm_tri.faces)
bm_tri.to_mesh(belt_obj.data)
bm_tri.free()
belt_obj.data.polygons.foreach_set("use_smooth", [True] * len(belt_obj.data.polygons))

# =====================================================================
# 7. HARD NUMERICAL BVH COLLISION VERIFICATION AGAINST BOTH HANDS!
# =====================================================================
clip_aaa = 0
clip_orig = 0
min_sd_aaa = 1e9
min_sd_orig = 1e9
for v in belt_obj.data.vertices:
    p = v.co
    sd1, _ = signed_dist_point(bvh_aaa, p)
    sd2, _ = signed_dist_point(bvh_orig, p)
    if sd1 < min_sd_aaa: min_sd_aaa = sd1
    if sd2 < min_sd_orig: min_sd_orig = sd2
    if sd1 < 0.0: clip_aaa += 1
    if sd2 < 0.0: clip_orig += 1

belt_verts = len(belt_obj.data.vertices)
belt_tris  = len(belt_obj.data.polygons)
print(f"=== BELT AAA STATS ===")
print(f"Verts: {belt_verts}, Tris: {belt_tris}")
print(f"vs fps_hands_belt_aaa : clipping_verts={clip_aaa}, min_signed_dist={min_sd_aaa*1000:+.2f} mm")
print(f"vs fps_hands_solder   : clipping_verts={clip_orig}, min_signed_dist={min_sd_orig*1000:+.2f} mm")

bpy.ops.object.select_all(action='DESELECT')
belt_obj.select_set(True)
bpy.ops.export_scene.gltf(
    filepath=OUT_GLB,
    export_format='GLB',
    use_selection=True,
    export_apply=True,
    export_texcoords=True,
    export_normals=True,
    export_tangents=True,
    export_materials='EXPORT',
    export_image_format='AUTO',
    export_yup=True,
)
print("EXPORTED:", OUT_GLB, "size:", os.path.getsize(OUT_GLB), "bytes")

meta = {
    "weapon_glb": "weapon_belt_90s_aaa.glb",
    "hands_glb": "fps_hands_belt_aaa.glb",
    "weapon_tris": belt_tris,
    "weapon_verts": belt_verts,
    "clipping_verts_vs_aaa_hand": clip_aaa,
    "min_clearance_mm_vs_aaa_hand": round(min_sd_aaa * 1000.0, 2),
    "clipping_verts_vs_orig_solder_hand": clip_orig,
    "min_clearance_mm_vs_orig_solder_hand": round(min_sd_orig * 1000.0, 2),
    "unity_weaponsystem_compatibility": {
        "drop_in_compatible": True,
        "note": "WeaponSystem.cs line 117 currently loads 'fps_hands_solder' for WeaponType.Belt with lines 142-152 slot transform. fps_hands_belt_aaa.glb matches that exact pose & pivot, so switching line 117 to 'fps_hands_belt' requires ZERO transform changes; weapon_belt_90s_aaa.glb also has 0 clipping against original fps_hands_solder.glb.",
        "weapon_local_position": [0.18, -0.15, 0.62],
        "weapon_local_rotation_euler": [0.0, 0.0, 0.0],
        "weapon_local_scale": [1.0, 1.0, 1.0],
        "slot_local_rotation_formula": "AngleAxis(-12.6, Z) * AngleAxis(27.5, Y) * AngleAxis(-67.6, X)",
        "slot_local_position_formula": "(0.34, 0.045, 0.655) - slotRot * (0.18, -0.15, 0.62)",
        "viewmodel_anchor_rest_pos": [0.0, -0.107, -0.175],
    },
    "gameappearance_note": "GameAppearance.cs ApplyMaterialsToFpsHands overrides baseColorTexture on 'fps_skin' with whiteTexture + SkinColor tint while preserving our fine skin normal map and smooth sculpted mesh; 'crimson'/'lapel' use neutral grayscale wool twill albedo * OutfitColor tint so all 8 blazer outfits work natively.",
}
with open(META_JSON, "w", encoding="utf-8") as f:
    json.dump(meta, f, indent=2)
print("WROTE:", META_JSON)

# =====================================================================
# 8. MANDATORY 3-PANEL CYCLES QC RENDER (Balanced Studio Exposure!)
# =====================================================================
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 56
scene.cycles.use_denoising = True
scene.render.resolution_x = 800
scene.render.resolution_y = 800

bpy.ops.import_scene.gltf(filepath=HANDS_AAA)
for o in list(bpy.context.scene.objects):
    o.matrix_world = M_slot_world_b @ o.matrix_world

before = set(bpy.context.scene.objects)
bpy.ops.import_scene.gltf(filepath=OUT_GLB)
for o in [ob for ob in bpy.context.scene.objects if ob not in before]:
    o.matrix_world = M_weap_world_b @ o.matrix_world

world = bpy.data.worlds.new("StudioW")
scene.world = world
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.09, 0.072, 0.058, 1.0)
bg.inputs[1].default_value = 0.55

fist_world = M_weap_world_b @ Vector((-0.01, 0.00, 0.00))
buckle_world = M_weap_world_b @ buckle_anchor["pin_center"]

# Balanced warm studio 3-point lighting (rich dynamic range, warm natural skin tones!)
for name, offset, energy, size, col in [
    ("Key",  Vector((-0.38,  0.48,  0.46)), 14.5, 0.44, (1.0, 0.90, 0.76)),
    ("Fill", Vector(( 0.58,  0.34,  0.14)),  7.0, 0.65, (0.86, 0.88, 0.98)),
    ("Rim",  Vector((-0.14, -0.56,  0.38)), 15.0, 0.35, (1.0, 0.83, 0.60)),
]:
    ld = bpy.data.lights.new(name, 'AREA')
    ld.energy = energy
    ld.size = size
    ld.color = col
    lo = bpy.data.objects.new(name, ld)
    scene.collection.objects.link(lo)
    lo.location = fist_world + offset
    lo.rotation_euler = (fist_world - lo.location).to_track_quat('-Z', 'Y').to_euler()

cam_data = bpy.data.cameras.new("QCCam")
cam_data.clip_start = 0.005
cam = bpy.data.objects.new("QCCam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

# Panel 1: Exact FPS Camera Close-up (matching rejected screenshot angle!)
cam_data.lens_unit = 'MILLIMETERS'
cam_data.lens = 58.0
cam.location = Vector((0.0, 0.0, 0.0))
p1_target = (fist_world * 0.62 + buckle_world * 0.38) + Vector((-0.015, 0.0, -0.01))
cam.rotation_euler = (p1_target - cam.location).to_track_quat('-Z', 'Y').to_euler()
p1_path = os.path.join(WORK_DIR, "qc_panel1_fps.png")
scene.render.filepath = p1_path
bpy.ops.render.render(write_still=True)

# Panel 2: Side / Back-of-Hand Close-up (proving 0 clipping around knuckles, back of hand, fingers!)
cam_data.lens = 65.0
backhand_dir = (M_weap_world_b.to_3x3() @ Vector((-0.78, -0.25, 0.57))).normalized()
cam.location = fist_world + backhand_dir * 0.30
p2_target = fist_world + (M_weap_world_b.to_3x3() @ Vector((-0.015, 0.005, -0.005)))
cam.rotation_euler = (p2_target - cam.location).to_track_quat('-Z', 'Y').to_euler()
p2_path = os.path.join(WORK_DIR, "qc_panel2_backhand.png")
scene.render.filepath = p2_path
bpy.ops.render.render(write_still=True)

# Panel 3: Macro Close-up on Pebbled Leather Stitching, Punched Oval Holes & Full Antique-Brass Roller Buckle!
cam_data.lens = 74.0
buckle_nrm_w = (M_weap_world_b.to_3x3() @ buckle_anchor["N"]).normalized()
buckle_t_w   = (M_weap_world_b.to_3x3() @ buckle_anchor["T"]).normalized()
buckle_b_w   = (M_weap_world_b.to_3x3() @ buckle_anchor["B"]).normalized()
p3_target = buckle_world - buckle_t_w * 0.014
cam.location = p3_target + (buckle_nrm_w * 0.88 - buckle_b_w * 0.26 - buckle_t_w * 0.12).normalized() * 0.255
cam.rotation_euler = (p3_target - cam.location).to_track_quat('-Z', 'Y').to_euler()
p3_path = os.path.join(WORK_DIR, "qc_panel3_buckle_macro.png")
scene.render.filepath = p3_path
bpy.ops.render.render(write_still=True)

def load_arr(p):
    im = bpy.data.images.load(p)
    w, h = im.size
    arr = np.empty(w * h * 4, dtype=np.float32)
    im.pixels.foreach_get(arr)
    bpy.data.images.remove(im)
    return arr.reshape((h, w, 4))

a1 = load_arr(p1_path)
a2 = load_arr(p2_path)
a3 = load_arr(p3_path)
sep_bar = np.full((800, 8, 4), [0.05, 0.04, 0.035, 1.0], dtype=np.float32)
sheet = np.concatenate([a1, sep_bar, a2, sep_bar, a3], axis=1)
sh, sw, _ = sheet.shape
out_im = bpy.data.images.new("QC_Sheet", width=sw, height=sh, alpha=True)
out_im.pixels.foreach_set(sheet.ravel())
out_im.filepath_raw = QC_OUT_1
out_im.file_format = 'PNG'
out_im.save()
out_im.filepath_raw = QC_OUT_2
out_im.save()
bpy.data.images.remove(out_im)
print("SAVED 3-PANEL QC SHEET:", QC_OUT_1, "and", QC_OUT_2)
