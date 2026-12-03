import bpy
import bmesh
import math
import os
from mathutils import Vector
from mathutils.kdtree import KDTree

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
SRC_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters"

def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def import_glb(filepath, prefix):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=filepath)
    added = [o for o in bpy.data.objects if o not in before]
    for o in added:
        o.name = f"{prefix}__{o.name}"
    return added

def get_mesh_world_verts(objs):
    pts = []
    for o in objs:
        if o.type == 'MESH':
            mw = o.matrix_world
            for v in o.data.vertices:
                pts.append(mw @ v.co)
    return pts

clear_scene()

body_objs = import_glb(os.path.join(WORK_DIR, "char_hr_veronika_body_orig.glb"), "body")
head_objs = import_glb(os.path.join(SRC_DIR, "char_hr_veronika_head.glb"), "head")
arml_objs = import_glb(os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"), "arml")
armr_objs = import_glb(os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"), "armr")
hands_objs = import_glb(os.path.join(SRC_DIR, "char_hr_veronika_hands.glb"), "hands")

bpy.context.view_layer.update()

print("=== OBJECTS SUMMARY ===")
for label, objs in [("BODY", body_objs), ("HEAD", head_objs), ("ARM_L", arml_objs), ("ARM_R", armr_objs), ("HANDS", hands_objs)]:
    pts = get_mesh_world_verts(objs)
    if pts:
        xs = [p.x for p in pts]
        ys = [p.y for p in pts]
        zs = [p.z for p in pts]
        print(f"{label}: {len(objs)} objs, {len(pts)} verts | X:[{min(xs):.4f}, {max(xs):.4f}] Y:[{min(ys):.4f}, {max(ys):.4f}] Z:[{min(zs):.4f}, {max(zs):.4f}]")
    for o in objs:
        extra = ""
        if o.type == 'MESH':
            mats = [m.name if m else "None" for m in o.data.materials]
            uvs = [u.name for u in o.data.uv_layers]
            extra = f" verts={len(o.data.vertices)} polys={len(o.data.polygons)} mats={mats} uvs={uvs}"
        print(f"  - {o.name} ({o.type}) parent={o.parent.name if o.parent else None} loc={tuple(round(c,4) for c in o.location)} rot={tuple(round(c,4) for c in o.rotation_euler)} scale={tuple(round(c,4) for c in o.scale)}{extra}")

# Detailed inspection of BODY meshes
print("\n=== BODY DETAILED INSPECTION ===")
for o in body_objs:
    if o.type != 'MESH':
        continue
    me = o.data
    mw = o.matrix_world
    print(f"Mesh: {o.name}, verts={len(me.vertices)}, polys={len(me.polygons)}")
    print(f"  matrix_world: {[tuple(round(v, 4) for v in row) for row in mw]}")
    
    # Check material slots and face counts per material
    mat_counts = {}
    for p in me.polygons:
        mat_counts[p.material_index] = mat_counts.get(p.material_index, 0) + 1
    for idx, cnt in sorted(mat_counts.items()):
        mname = me.materials[idx].name if idx < len(me.materials) and me.materials[idx] else f"slot_{idx}"
        # compute bounds of vertices in this material
        v_ids = set()
        for p in me.polygons:
            if p.material_index == idx:
                for vi in p.vertices:
                    v_ids.add(vi)
        vpts = [mw @ me.vertices[vi].co for vi in v_ids]
        xs = [p.x for p in vpts]; ys = [p.y for p in vpts]; zs = [p.z for p in vpts]
        print(f"  Mat[{idx}] '{mname}': {cnt} polys, {len(v_ids)} verts | X:[{min(xs):.4f},{max(xs):.4f}] Y:[{min(ys):.4f},{max(ys):.4f}] Z:[{min(zs):.4f},{max(zs):.4f}]")

    # Connected components (islands) via bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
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
        islands.append(comp)
    bm.free()
    islands.sort(key=len, reverse=True)
    print(f"  Connected islands: {len(islands)}")
    for i, comp in enumerate(islands[:15]):
        vpts = [mw @ me.vertices[vi].co for vi in comp]
        xs = [p.x for p in vpts]; ys = [p.y for p in vpts]; zs = [p.z for p in vpts]
        print(f"    Island {i}: {len(comp)} verts | X:[{min(xs):.4f},{max(xs):.4f}] Y:[{min(ys):.4f},{max(ys):.4f}] Z:[{min(zs):.4f},{max(zs):.4f}]")

    # Seam proximity to HEAD, ARM_L, ARM_R
    for part_name, part_objs in [("HEAD", head_objs), ("ARM_L", arml_objs), ("ARM_R", armr_objs)]:
        p_pts = get_mesh_world_verts(part_objs)
        kd = KDTree(len(p_pts))
        for i, p in enumerate(p_pts):
            kd.insert(p, i)
        kd.balance()
        near_pts = []
        for v in me.vertices:
            wp = mw @ v.co
            _, _, dist = kd.find(wp)
            if dist < 0.025:
                near_pts.append((dist, wp))
        if near_pts:
            xs = [p.x for _, p in near_pts]; ys = [p.y for _, p in near_pts]; zs = [p.z for _, p in near_pts]
            print(f"  Seam near {part_name} (<2.5cm): {len(near_pts)} verts | X:[{min(xs):.4f},{max(xs):.4f}] Y:[{min(ys):.4f},{max(ys):.4f}] Z:[{min(zs):.4f},{max(zs):.4f}]")
        else:
            print(f"  Seam near {part_name} (<2.5cm): NONE")

    # Profile slices along Z (front-most Y and width X at each Z band)
    print("\n  Z-slice profile (Blender world space; checking front direction):")
    # Also check head nose / face direction to be 100% sure which axis is +front!
    head_pts = get_mesh_world_verts(head_objs)
    h_ys = [p.y for p in head_pts]
    h_xs = [p.x for p in head_pts]
    h_zs = [p.z for p in head_pts]
    print(f"  HEAD bounds: X:[{min(h_xs):.4f},{max(h_xs):.4f}] Y:[{min(h_ys):.4f},{max(h_ys):.4f}] Z:[{min(h_zs):.4f},{max(h_zs):.4f}]")
    
    wpts = [mw @ v.co for v in me.vertices]
    zmin = min(p.z for p in wpts)
    zmax = max(p.z for p in wpts)
    steps = 16
    for i in range(steps):
        z0 = zmin + (zmax - zmin) * i / steps
        z1 = zmin + (zmax - zmin) * (i + 1) / steps
        sl = [p for p in wpts if z0 <= p.z < z1]
        if sl:
            print(f"    Z [{z0:.3f}..{z1:.3f}]: n={len(sl):4d} | X:[{min(p.x for p in sl):+.3f},{max(p.x for p in sl):+.3f}] | Y:[{min(p.y for p in sl):+.3f},{max(p.y for p in sl):+.3f}]")

# Also check if there are textures/materials details
print("\n=== MATERIALS ===")
for m in bpy.data.materials:
    if not m.name.startswith("body") and not any(m in o.data.materials for o in body_objs if o.type == 'MESH'):
        continue
    print(f"Material: {m.name} use_nodes={m.use_nodes}")
    if m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                print(f"  TEX_IMAGE: {n.image.name} size={tuple(n.image.size)} packed={n.image.packed_file is not None}")

# Quick diagnostic render of original (Front, 3/4, Side)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE'
scene.render.resolution_x = 800
scene.render.resolution_y = 800
scene.render.film_transparent = False
world = bpy.data.worlds.new("QCWorld")
scene.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
if bg:
    bg.inputs[0].default_value = (0.14, 0.15, 0.18, 1.0)
    bg.inputs[1].default_value = 0.7

# Compute overall assembled bounds
all_pts = get_mesh_world_verts(body_objs + head_objs + arml_objs + armr_objs + hands_objs)
cx = (min(p.x for p in all_pts) + max(p.x for p in all_pts)) * 0.5
cy = (min(p.y for p in all_pts) + max(p.y for p in all_pts)) * 0.5
cz = (min(p.z for p in all_pts) + max(p.z for p in all_pts)) * 0.5
body_pts = get_mesh_world_verts(body_objs)
bz_mid = (min(p.z for p in body_pts) + max(p.z for p in body_pts)) * 0.5
print(f"\nAssembled center: ({cx:.3f}, {cy:.3f}, {cz:.3f}), body Z mid: {bz_mid:.3f}")

# Lights
def add_light(name, loc, energy, color=(1,1,1), size=1.0):
    ld = bpy.data.lights.new(name, type='AREA')
    ld.energy = energy
    ld.color = color
    ld.size = size
    lo = bpy.data.objects.new(name, ld)
    scene.collection.objects.link(lo)
    lo.location = loc
    direction = Vector((cx, cy, bz_mid + 0.08)) - Vector(loc)
    lo.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    return lo

add_light("Key", (cx + 1.2, cy - 1.6, bz_mid + 0.8), 160, (1.0, 0.96, 0.92), 1.2)
add_light("Fill", (cx - 1.4, cy - 1.2, bz_mid + 0.4), 70, (0.85, 0.92, 1.0), 1.5)
add_light("Rim", (cx - 0.8, cy + 1.6, bz_mid + 0.9), 110, (1.0, 0.95, 0.9), 1.0)
add_light("KeyBack", (cx + 1.2, cy + 1.6, bz_mid + 0.8), 60, (0.9, 0.95, 1.0), 1.2)

cam_data = bpy.data.cameras.new("Cam")
cam_data.lens = 65
cam = bpy.data.objects.new("Cam", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam

target = Vector((cx, cy, bz_mid + 0.12))
views = [
    ("orig_front_negY", Vector((cx, cy - 1.35, bz_mid + 0.14))),
    ("orig_front_posY", Vector((cx, cy + 1.35, bz_mid + 0.14))),
    ("orig_side_posX",  Vector((cx + 1.35, cy, bz_mid + 0.14))),
]
for vname, loc in views:
    cam.location = loc
    cam.rotation_euler = (target - loc).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(WORK_DIR, f"{vname}.png")
    bpy.ops.render.render(write_still=True)

print("INSPECT_DONE")
