import bpy, bmesh, os, math
from mathutils import Vector, Matrix

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
W_ORIG = Vector((-0.18, -0.62, -0.15))

def unity_axis_angle_mat(axis_u, deg):
    return Matrix.Rotation(math.radians(deg), 4, Vector(axis_u).normalized())

P = Matrix(((-1,0,0,0),(0,0,-1,0),(0,1,0,0),(0,0,0,1)))
P_inv = P.inverted()
R_slot_u = unity_axis_angle_mat((0,0,1), -12.6) @ unity_axis_angle_mat((0,1,0), 27.5) @ unity_axis_angle_mat((1,0,0), -67.6)
R_slot_b = (P @ R_slot_u @ P_inv).to_3x3()
# In Blender world, screen right = (-1,0,0), screen up = (0,0,1), toward camera = (0,1,0)
# So in weapon-local space:
R_inv = R_slot_b.inverted()
scr_right = (R_inv @ Vector((-1, 0, 0))).normalized()
scr_up    = (R_inv @ Vector(( 0, 0, 1))).normalized()
scr_to_cam= (R_inv @ Vector(( 0, 1, 0))).normalized()
print("In weapon-local Blender coords:")
print("  SCREEN_RIGHT  =", [round(x, 4) for x in scr_right])
print("  SCREEN_UP     =", [round(x, 4) for x in scr_up])
print("  TOWARD_CAMERA =", [round(x, 4) for x in scr_to_cam])

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "fps_hands_solder.glb"))
right = bpy.data.objects["Right"]
mesh = right.data

# Collect skin vertices in weapon-local coords
skin_pts = []
for p in mesh.polygons:
    if p.material_index == 0:
        for vi in p.vertices:
            skin_pts.append(mesh.vertices[vi].co - W_ORIG)
skin_pts = list({(round(p.x,5), round(p.y,5), round(p.z,5)): p for p in skin_pts}.values())

# Project onto (screen_right, screen_up, toward_cam) AND inspect cross-sections along the fist axis!
# Wait: look at nail bbox: min=[0.0115, -0.0292, -0.008], max=[0.0153, 0.0389, 0.0083]
# Notice nails span y in [-0.029, +0.039] at x ~ +0.013, z ~ 0.000!
# And gold ring spans x in [-0.013, -0.003], y in [0.001, 0.025], z in [0.016, 0.036]!
# That means:
# - Along Y: index finger is at y ~ -0.035, middle y ~ -0.01, ring y ~ +0.015, pinky y ~ +0.038, wrist y ~ +0.05..+0.08!
# - Along +Z: dorsal side / back of fingers & knuckles (z ~ +0.02..+0.036) -> faces TOWARD CAMERA!
# - Along +X: fingertips curled inside palm (x ~ +0.015..+0.026)!
# - Along -X: wrist/metacarpals/back-of-hand (x ~ -0.10..-0.01)!
# Let's print Y slices of skin_pts in (X, Z) so we can see the EXACT fist cavity & outer silhouette!
print("\nFIST CROSS-SECTIONS (skin verts in weapon-local X,Z for Y bands):")
for y0 in [-0.045, -0.035, -0.025, -0.015, -0.005, 0.005, 0.015, 0.025, 0.035, 0.045, 0.055, 0.065]:
    pts = [p for p in skin_pts if y0 <= p.y < y0 + 0.010]
    if not pts: continue
    xs = [p.x for p in pts]
    zs = [p.z for p in pts]
    # Find inner hole (if any) around x=0, z=0: check points near x in [-0.025, 0.015]
    print(f"  Y=[{y0:+.3f},{y0+0.010:+.3f}] n={len(pts):4d}  X=[{min(xs):+.4f}, {max(xs):+.4f}]  Z=[{min(zs):+.4f}, {max(zs):+.4f}]")

# Also find exact center and radius of the open grip tunnel inside the fist!
# Sample a grid in (x, z) at y = -0.015, 0.0, +0.015 and compute distance to nearest skin vertex
from mathutils.bvhtree import BVHTree
bm = bmesh.new()
bm.from_mesh(mesh)
for v in bm.verts:
    v.co -= W_ORIG
bm.normal_update()
bvh = BVHTree.FromBMesh(bm)

print("\nGRIP TUNNEL CLEARANCE MAP (y=0.00, signed dist to hand mesh, + means OUTSIDE hand):")
print("      " + " ".join(f"{x:+.3f}" for x in [i*0.008 for i in range(-6, 5)]))
for iz in range(6, -7, -1):
    z = iz * 0.008
    row = f"z={z:+.3f} "
    for ix in range(-6, 5):
        x = ix * 0.008
        p = Vector((x, 0.0, z))
        loc, norm, idx, dist = bvh.find_nearest(p)
        s = 1 if (p - loc).dot(norm) >= 0 else -1
        val = s * dist * 1000.0 # mm
        row += f"{val:+5.1f} "
    print(row)

print("\nGRIP TUNNEL CLEARANCE MAP (y=-0.020, index/middle):")
print("      " + " ".join(f"{x:+.3f}" for x in [i*0.008 for i in range(-6, 5)]))
for iz in range(6, -7, -1):
    z = iz * 0.008
    row = f"z={z:+.3f} "
    for ix in range(-6, 5):
        x = ix * 0.008
        p = Vector((x, -0.020, z))
        loc, norm, idx, dist = bvh.find_nearest(p)
        s = 1 if (p - loc).dot(norm) >= 0 else -1
        val = s * dist * 1000.0 # mm
        row += f"{val:+5.1f} "
    print(row)

print("\nGRIP TUNNEL CLEARANCE MAP (y=+0.025, ring/pinky):")
print("      " + " ".join(f"{x:+.3f}" for x in [i*0.008 for i in range(-6, 5)]))
for iz in range(6, -7, -1):
    z = iz * 0.008
    row = f"z={z:+.3f} "
    for ix in range(-6, 5):
        x = ix * 0.008
        p = Vector((x, 0.025, z))
        loc, norm, idx, dist = bvh.find_nearest(p)
        s = 1 if (p - loc).dot(norm) >= 0 else -1
        val = s * dist * 1000.0 # mm
        row += f"{val:+5.1f} "
    print(row)

bm.free()
