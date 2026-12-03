import bpy, bmesh, os, json, math
from mathutils import Vector, Matrix

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
out_dir = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt"

# 1. Inspect belt albedo brightness and shape
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "weapon_belt_90s.glb"))
for img in bpy.data.images:
    px = list(img.pixels)
    n = len(px) // 4
    if n > 0:
        r = sum(px[0::4]) / n
        g = sum(px[1::4]) / n
        b = sum(px[2::4]) / n
        print(f"BELT IMG {img.name} ({img.size[0]}x{img.size[1]}): mean sRGB/lin=({r:.3f}, {g:.3f}, {b:.3f})")

# 2. Inspect fps_hands_solder Right hand in weapon-local space!
# Weapon local origin in Blender is at unity_to_blender(0.18, -0.15, 0.62) = (-0.18, -0.62, -0.15)
W_ORIG = Vector((-0.18, -0.62, -0.15))

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "fps_hands_solder.glb"))
right = bpy.data.objects["Right"]
mesh = right.data
mats = [m.name for m in mesh.materials]
print("RIGHT MATS:", mats)

# Per-material bbox in weapon-local space (v.co - W_ORIG)
mat_verts = {i: [] for i in range(len(mats))}
for p in mesh.polygons:
    mi = p.material_index
    for vi in p.vertices:
        mat_verts[mi].append(mesh.vertices[vi].co - W_ORIG)

for i, name in enumerate(mats):
    pts = mat_verts[i]
    if not pts: continue
    mn = [round(min(p[k] for p in pts), 4) for k in range(3)]
    mx = [round(max(p[k] for p in pts), 4) for k in range(3)]
    print(f"  MAT[{i}] {name:12s}: n={len(pts):5d}  min={mn}  max={mx}")

# Check mesh topology (manifold, islands, quads vs tris)
bm = bmesh.new()
bm.from_mesh(mesh)
bm.edges.ensure_lookup_table()
bm.faces.ensure_lookup_table()
non_man = sum(1 for e in bm.edges if not e.is_manifold)
boundary = sum(1 for e in bm.edges if e.is_boundary)
tris = sum(1 for f in bm.faces if len(f.verts) == 3)
quads = sum(1 for f in bm.faces if len(f.verts) == 4)
print(f"TOPOLOGY: verts={len(bm.verts)} faces={len(bm.faces)} tris={tris} quads={quads} boundary_edges={boundary} non_manifold={non_man}")

# Check slices of skin vertices around the fist in weapon-local space!
# Wait: what direction is the fist axis (index finger -> pinky)?
# Let's check original belt bbox in weapon-local space too!
bm.free()

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "weapon_belt_90s.glb"))
belt = bpy.data.objects["WeaponBelt90s"]
bm_b = bmesh.new()
bm_b.from_mesh(belt.data)
for i, m in enumerate(belt.data.materials):
    pts = [belt.data.vertices[vi].co for p in belt.data.polygons if p.material_index == i for vi in p.vertices]
    mn = [round(min(p[k] for p in pts), 4) for k in range(3)]
    mx = [round(max(p[k] for p in pts), 4) for k in range(3)]
    print(f"ORIG BELT MAT[{i}] {m.name}: min={mn} max={mx}")
bm_b.free()
