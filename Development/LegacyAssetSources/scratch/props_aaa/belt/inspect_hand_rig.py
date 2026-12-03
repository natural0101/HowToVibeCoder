import bpy, bmesh, os
from mathutils import Vector

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "fps_hands_solder.glb"))
right = bpy.data.objects["Right"]
m = right.data

print("UV layers:", [uv.name for uv in m.uv_layers])
print("Color attributes:", [c.name for c in m.color_attributes])
print("Has custom normals:", m.has_custom_normals)

# Inspect each material's node graph
for mat in m.materials:
    print(f"\nMAT: {mat.name}")
    for n in mat.node_tree.nodes:
        extra = ""
        if n.type == 'TEX_IMAGE' and n.image:
            extra = f" img={n.image.name} {n.image.size[0]}x{n.image.size[1]}"
        elif n.type == 'ATTRIBUTE':
            extra = f" attr={n.attribute_name}"
        elif n.type == 'VERTEX_COLOR':
            extra = f" vcol={n.layer_name}"
        elif n.type == 'MIX':
            extra = f" blend={n.blend_type} data={n.data_type} A={list(n.inputs[6].default_value)[:3] if len(n.inputs)>6 else ''}"
        print(f"  node {n.name} ({n.type}){extra}")
    for l in mat.node_tree.links:
        print(f"  link {l.from_node.name}.{l.from_socket.name} -> {l.to_node.name}.{l.to_socket.name}")

# Check connected components per material!
bm = bmesh.new()
bm.from_mesh(m)
bm.verts.ensure_lookup_table()
bm.edges.ensure_lookup_table()
bm.faces.ensure_lookup_table()

# Check duplicate vertices (e.g. from GLTF split normals/UVs)
from mathutils.kdtree import KDTree
kd = KDTree(len(bm.verts))
for i, v in enumerate(bm.verts):
    kd.insert(v.co, i)
kd.balance()
dup_pairs = 0
for i, v in enumerate(bm.verts):
    hits = kd.find_range(v.co, 1e-5)
    if len(hits) > 1:
        dup_pairs += 1
print(f"\nVerts with coincident duplicates (<1e-5): {dup_pairs} / {len(bm.verts)}")
bm.free()
