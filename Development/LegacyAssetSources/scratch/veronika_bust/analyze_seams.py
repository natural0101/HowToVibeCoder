import bpy
import bmesh
import os
from mathutils import Vector as V
from mathutils.kdtree import KDTree

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
SRC_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters"

HEAD_PIVOT = V((0.0, -0.045, 1.415))
ARM_L_PIVOT = V((0.138, -0.032, 1.298))
ARM_R_PIVOT = V((-0.138, -0.032, 1.298))

bpy.ops.wm.read_factory_settings(use_empty=True)

def load_part(path, pivot):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before and o.type == 'MESH']
    for o in objs:
        o.location = pivot
    bpy.context.view_layer.update()
    return objs

body_obj = load_part(os.path.join(WORK_DIR, "char_hr_veronika_body_orig.glb"), V((0,0,0)))[0]
head_obj = load_part(os.path.join(SRC_DIR, "char_hr_veronika_head.glb"), HEAD_PIVOT)[0]
arml_obj = load_part(os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"), ARM_L_PIVOT)[0]
armr_obj = load_part(os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"), ARM_R_PIVOT)[0]

me = body_obj.data
print(f"Body mesh: {body_obj.name}, custom normals={me.has_custom_normals}")

# Map each vertex to its material(s) and island index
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
    if v.index in visited: continue
    stack = [v]; comp = []; visited.add(v.index)
    while stack:
        cur = stack.pop(); comp.append(cur.index)
        for e in cur.link_edges:
            ov = e.other_vert(cur)
            if ov.index not in visited:
                visited.add(ov.index); stack.append(ov)
    mats = set()
    for vi in comp: mats |= vert_mats[vi]
    xs = [bm.verts[vi].co.x for vi in comp]
    ys = [bm.verts[vi].co.y for vi in comp]
    zs = [bm.verts[vi].co.z for vi in comp]
    islands.append((len(comp), sorted(mats), (min(xs), max(xs)), (min(ys), max(ys)), (min(zs), max(zs)), comp))

islands.sort(key=lambda t: t[0], reverse=True)
print("\n=== ISLANDS WITH MATERIALS ===")
for idx, (cnt, mats, xr, yr, zr, _) in enumerate(islands):
    print(f"  Island {idx:2d}: n={cnt:4d} mats={mats} X:[{xr[0]:+.4f},{xr[1]:+.4f}] Y:[{yr[0]:+.4f},{yr[1]:+.4f}] Z:[{zr[0]:+.4f},{zr[1]:+.4f}]")

# Check exact clearance between body front chest and arms/hands in Z=[1.05, 1.35]
arm_pts = []
for ao in (arml_obj, armr_obj):
    mw = ao.matrix_world
    for v in ao.data.vertices:
        arm_pts.append(mw @ v.co)

# Print arm X/Y bounds per Z band
print("\n=== ARM_L / ARM_R CLEARANCE IN BUST ZONE (Z 1.05..1.35) ===")
for z0 in [1.05, 1.10, 1.15, 1.20, 1.25, 1.30]:
    z1 = z0 + 0.05
    # Left arm (X > 0)
    l_pts = [p for p in arm_pts if z0 <= p.z < z1 and p.x > 0]
    if l_pts:
        # Innermost arm points that are near the torso (Y > -0.22)
        near_torso = [p for p in l_pts if p.y > -0.22]
        # Front hand/forearm points (X < 0.14)
        in_front = [p for p in l_pts if p.x < 0.13]
        nt_str = f"inner_minX={min(p.x for p in near_torso):.4f}" if near_torso else "none"
        fr_str = f"front_maxY={max(p.y for p in in_front):.4f} (minY={min(p.y for p in in_front):.4f})" if in_front else "none"
        print(f"  Z[{z0:.2f}..{z1:.2f}]: near_torso({nt_str}) | in_front_of_chest({fr_str})")

# Check head neck seam exact Z range
head_pts = [head_obj.matrix_world @ v.co for v in head_obj.data.vertices]
head_min_z = min(p.z for p in head_pts)
head_low = [p for p in head_pts if p.z < 1.43]
print(f"\n=== HEAD NECK SEAM ===")
print(f"  Head min Z = {head_min_z:.4f}, verts below Z=1.43: {len(head_low)}")
if head_low:
    print(f"  Head low X:[{min(p.x for p in head_low):.4f},{max(p.x for p in head_low):.4f}] Y:[{min(p.y for p in head_low):.4f},{max(p.y for p in head_low):.4f}] Z:[{min(p.z for p in head_low):.4f},{max(p.z for p in head_low):.4f}]")

# Check silk (Island 0) frontmost Y at each Z ring
silk_comp = islands[0][5]
z_vals = sorted(set(round(bm.verts[vi].co.z, 4) for vi in silk_comp))
print(f"\n=== SILK BLAZER Z RINGS ({len(z_vals)} unique Z values) ===")
for zv in z_vals:
    if 1.00 <= zv <= 1.40:
        ring = [bm.verts[vi].co for vi in silk_comp if abs(bm.verts[vi].co.z - zv) < 0.002]
        front_y = min(p.y for p in ring)
        back_y = max(p.y for p in ring)
        max_x = max(abs(p.x) for p in ring)
        # Also front Y at X≈0.065 (breast center) and X≈0 (sternum)
        at_breast = [p.y for p in ring if 0.05 <= abs(p.x) <= 0.08 and p.y < -0.05]
        at_center = [p.y for p in ring if abs(p.x) <= 0.015 and p.y < -0.05]
        yb = f"{min(at_breast):+.4f}" if at_breast else "  n/a "
        yc = f"{min(at_center):+.4f}" if at_center else "  n/a "
        print(f"  Z={zv:.4f}: maxX={max_x:.4f} frontY={front_y:+.4f} backY={back_y:+.4f} | Y@|X|=.065:{yb} Y@X=0:{yc}")

bm.free()
