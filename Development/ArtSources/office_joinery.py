"""Common CAD finishes and export functions. Run via the relevant assembly script."""
from pathlib import Path
import math
import bpy
import bmesh

ROOT = Path(__file__).resolve().parents[2] / "Assets/Models"
bpy.ops.object.select_all(action="SELECT")
bpy.ops.object.delete(use_global=False)
parts = []


def finish(name, rgb, rough, metallic=0, glow=None):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bs = mat.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = (*rgb, 1)
    bs.inputs["Roughness"].default_value = rough
    bs.inputs["Metallic"].default_value = metallic
    if glow:
        bs.inputs["Emission Color"].default_value = (*glow, 1)
        bs.inputs["Emission Strength"].default_value = 1.35
    return mat


metal = finish("Satin champagne", (.72, .46, .205), .31, .76)
dark = finish("Bronzed anodised", (.083, .053, .038), .41, .47)
ceramic = finish("Ink porcelain", (.027, .046, .044), .32)
light = finish("Opal glass", (.9, .8, .66), .32, glow=(1, .84, .61))
wood = finish("Roasted ash", (.162, .062, .03), .45)


def add(m, b=0):
    ob = bpy.context.object
    ob.data.materials.append(m)
    if b:
        bev = ob.modifiers.new("Mill", "BEVEL")
        bev.width = b
        bev.segments = 3
        bev.harden_normals = True
        bpy.ops.object.modifier_apply(modifier=bev.name)
    parts.append(ob)


def slab(p, dims, mat, r=.003):
    bpy.ops.mesh.primitive_cube_add(size=1, location=p)
    bpy.context.object.dimensions = dims
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    add(mat, r)


def turned(x, y, z, r, h, m, bevel=0):
    bpy.ops.mesh.primitive_cylinder_add(vertices=24, radius=r, depth=h, location=(x,y,z))
    add(m, bevel)


def race(z, radius, straight, r, mat, halfsteps=22, segments=12):
    # Sweep a round section along two arcs and the straight sections between them.
    verts, faces = [], []
    for side in (1, -1):
        for i in range(halfsteps + 1):
            t = math.pi * (i / halfsteps - side * .5)
            for k in range(segments):
                u = math.tau * k / segments
                a = radius + r * math.cos(u)
                verts.append((side * straight + math.cos(t)*a, math.sin(t)*a, z + r*math.sin(u)))
    for i in range(0, len(verts), segments):
        for k in range(segments):
            n = (k+1) % segments
            j = (i+segments) % len(verts)
            faces.append((i+k, j+k, j+n, i+n))
    mesh = bpy.data.meshes.new("Racetrack")
    mesh.from_pydata(verts, [], faces)
    ob = bpy.data.objects.new("Racetrack", mesh)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    for face in mesh.polygons:
        face.use_smooth = True
    add(mat)


def export(path, *, floor=False):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    ob = bpy.context.object
    bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
    ob.name = ob.data.name = Path(path).stem
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    bm.free()
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(island_margin=.003)
    bpy.ops.object.mode_set(mode="OBJECT")
    if floor:
        uv = ob.data.uv_layers.active.data
        for loop in ob.data.loops:
            vertex = ob.data.vertices[loop.vertex_index].co
            uv[loop.index].uv = (vertex.x/3.96+.5, vertex.y/4+.5)
    ob.data.calc_loop_triangles()
    print("JOINERY", path, len(ob.data.loop_triangles), tuple(ob.dimensions))
    bpy.ops.export_scene.gltf(filepath=str(ROOT / path), export_format="GLB",
                              export_yup=True, use_selection=True, export_animations=False)
    parts.clear()
    bpy.ops.object.delete(use_global=False)
