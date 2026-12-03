import bpy, os, json, math
from mathutils import Vector, Matrix, Quaternion, Euler

def inspect_glb(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    info = {"file": os.path.basename(path), "objects": [], "materials": []}
    for obj in bpy.data.objects:
        o = {
            "name": obj.name,
            "type": obj.type,
            "parent": obj.parent.name if obj.parent else None,
            "loc": [round(x, 5) for x in obj.location],
            "rot_euler_deg": [round(math.degrees(x), 2) for x in obj.rotation_euler],
            "scale": [round(x, 5) for x in obj.scale],
        }
        if obj.type == 'MESH':
            m = obj.data
            o["verts"] = len(m.vertices)
            o["polys"] = len(m.polygons)
            o["tris"] = sum(len(p.vertices) - 2 for p in m.polygons)
            o["mats"] = [mat.name if mat else None for mat in m.materials]
            # world bbox
            pts = [obj.matrix_world @ v.co for v in m.vertices]
            if pts:
                mn = [round(min(p[i] for p in pts), 5) for i in range(3)]
                mx = [round(max(p[i] for p in pts), 5) for i in range(3)]
                o["world_bbox_min"] = mn
                o["world_bbox_max"] = mx
        info["objects"].append(o)
    for mat in bpy.data.materials:
        mi = {"name": mat.name, "nodes": []}
        if mat.use_nodes and mat.node_tree:
            for n in mat.node_tree.nodes:
                if n.type == 'BSDF_PRINCIPLED':
                    bc = n.inputs["Base Color"]
                    mi["base_color"] = [round(x, 3) for x in bc.default_value] if not bc.is_linked else f"LINKED:{bc.links[0].from_node.name}"
                    mi["metallic"] = round(n.inputs["Metallic"].default_value, 3) if not n.inputs["Metallic"].is_linked else "LINKED"
                    mi["roughness"] = round(n.inputs["Roughness"].default_value, 3) if not n.inputs["Roughness"].is_linked else "LINKED"
                elif n.type == 'TEX_IMAGE' and n.image:
                    mi["nodes"].append(f"IMG:{n.image.name}({n.image.size[0]}x{n.image.size[1]})")
        info["materials"].append(mi)
    return info

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
out = {}
for fn in ["weapon_belt_90s.glb", "fps_hands_belt.glb", "fps_hands_solder.glb"]:
    out[fn] = inspect_glb(os.path.join(base, fn))

out_path = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt\inspect_orig.json"
with open(out_path, "w", encoding="utf-8") as f:
    json.dump(out, f, indent=2)
print("WROTE", out_path)
