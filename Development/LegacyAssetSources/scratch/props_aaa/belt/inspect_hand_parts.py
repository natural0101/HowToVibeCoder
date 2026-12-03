import bpy, bmesh, os, math
from mathutils import Vector

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "fps_hands_solder.glb"))
right = bpy.data.objects["Right"]
m = right.data

def connected_islands_for_mat(mat_idx):
    bm = bmesh.new()
    bm.from_mesh(m)
    to_del = [f for f in bm.faces if f.material_index != mat_idx]
    bmesh.ops.delete(bm, geom=to_del, context='FACES')
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    # BFS connected components
    visited = set()
    islands = []
    for v in bm.verts:
        if v.index in visited: continue
        comp = []
        stack = [v]
        visited.add(v.index)
        while stack:
            cur = stack.pop()
            comp.append(cur.co.copy())
            for e in cur.link_edges:
                ov = e.other_vert(cur)
                if ov.index not in visited:
                    visited.add(ov.index)
                    stack.append(ov)
        if comp:
            islands.append(comp)
    bm.free()
    return islands

for idx, mat in enumerate(m.materials):
    if mat.name in ("ivory", "button", "gold", "onyx", "nail", "lapel"):
        islands = connected_islands_for_mat(idx)
        print(f"MAT[{idx}] {mat.name}: {len(islands)} islands")
        for ii, pts in enumerate(islands):
            c = sum(pts, Vector((0,0,0))) / len(pts)
            mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
            mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
            ext = mx - mn
            print(f"  island {ii}: n={len(pts):4d} center={[round(x,4) for x in c]} size={[round(x,4) for x in ext]}")
