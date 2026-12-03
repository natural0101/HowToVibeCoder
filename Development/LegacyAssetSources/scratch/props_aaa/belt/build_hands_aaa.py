import bpy, bmesh, os, math
import numpy as np
from mathutils import Vector, Matrix

SRC_GLB = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons\fps_hands_solder.glb"
TEX_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt\textures"
OUT_GLB = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt\fps_hands_belt_aaa.glb"

def srgb_to_lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4

def load_img(name, is_srgb=True):
    path = os.path.join(TEX_DIR, name)
    img = bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = 'sRGB' if is_srgb else 'Non-Color'
    img.pack()
    return img

def build_pbr_mat(name, base_color=(1,1,1,1), albedo_tex=None, normal_tex=None, orm_tex=None,
                  metallic=0.0, roughness=0.5, normal_strength=1.0, uv_scale=(1.0, 1.0),
                  tint_color=None, albedo_img_obj=None):
    mat = bpy.data.materials.new(name)
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    texcoord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    mapping.inputs["Scale"].default_value = (uv_scale[0], uv_scale[1], 1.0)
    nt.links.new(texcoord.outputs["UV"], mapping.inputs["Vector"])

    if albedo_img_obj is not None or albedo_tex:
        t_alb = nt.nodes.new("ShaderNodeTexImage")
        t_alb.image = albedo_img_obj if albedo_img_obj is not None else load_img(albedo_tex, is_srgb=True)
        # If unique baked albedo, use raw UV (1,1); if tileable, use scaled mapping
        src_uv = texcoord.outputs["UV"] if albedo_img_obj is not None else mapping.outputs["Vector"]
        nt.links.new(src_uv, t_alb.inputs["Vector"])
        if tint_color is not None:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = 'RGBA'
            mix.blend_type = 'MULTIPLY'
            mix.inputs["Factor"].default_value = 1.0
            mix.inputs[7].default_value = tint_color
            nt.links.new(t_alb.outputs["Color"], mix.inputs[6])
            nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])
        else:
            nt.links.new(t_alb.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = base_color

    if orm_tex:
        t_orm = nt.nodes.new("ShaderNodeTexImage")
        t_orm.image = load_img(orm_tex, is_srgb=False)
        nt.links.new(mapping.outputs["Vector"], t_orm.inputs["Vector"])
        sep = nt.nodes.new("ShaderNodeSeparateColor")
        nt.links.new(t_orm.outputs["Color"], sep.inputs["Color"])
        nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
        nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
    else:
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness

    if normal_tex:
        t_nrm = nt.nodes.new("ShaderNodeTexImage")
        t_nrm.image = load_img(normal_tex, is_srgb=False)
        nt.links.new(mapping.outputs["Vector"], t_nrm.inputs["Vector"])
        nmap = nt.nodes.new("ShaderNodeNormalMap")
        nmap.inputs["Strength"].default_value = normal_strength
        nt.links.new(t_nrm.outputs["Color"], nmap.inputs["Color"])
        nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

    return mat

def tri_planar_box_uv(bm, scale=4.0):
    uv_layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
        for loop in f.loops:
            co = loop.vert.co
            if az >= ax and az >= ay:
                u, v = co.x * scale, co.y * scale
            elif ax >= ay and ax >= az:
                u, v = co.y * scale, co.z * scale
            else:
                u, v = co.x * scale, co.z * scale
            loop[uv_layer].uv = (u, v)

def bake_warm_skin_albedo(skin_obj):
    """
    Bake a rich 1024x1024 natural studio skin albedo directly on fps_skin with:
      - Warm healthy fair studio skin base (#E0AE8D)
      - Subtle warm terracotta-rose crease/inter-finger AO shading (ZERO grey/black mud!)
      - Soft warm knuckle/joint subsurface blush (via Geometry Pointiness!)
      - Micro skin grain from fps_skin_albedo.png
    Uses Blender Cycles EMIT bake in ~2 seconds onto skin_obj's clean non-overlapping UVMap!
    """
    bpy.context.scene.render.engine = 'CYCLES'
    bpy.context.scene.cycles.device = 'CPU'
    bpy.context.scene.cycles.samples = 16

    # Smart UV Project cleanly onto skin_obj (non-overlapping [0,1] UV space!)
    bpy.ops.object.select_all(action='DESELECT')
    skin_obj.select_set(True)
    bpy.context.view_layer.objects.active = skin_obj
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.015)
    bpy.ops.object.mode_set(mode='OBJECT')

    # Build temporary bake shader outputting warm AO + knuckle blush + fine grain to Emission!
    bake_mat = bpy.data.materials.new("TempSkinBake")
    nt = bake_mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    emit = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])

    # AO node (warm crease depth between curled fingers, knuckles & wrist!)
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 12
    ao.inputs["Distance"].default_value = 0.045

    # Geometry Pointiness (convex knuckles & ridges get subtle warm rose-peach blush!)
    geom = nt.nodes.new("ShaderNodeNewGeometry")
    ramp_pt = nt.nodes.new("ShaderNodeValToRGB")
    ramp_pt.color_ramp.elements[0].position = 0.48
    ramp_pt.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
    ramp_pt.color_ramp.elements[1].position = 0.56
    ramp_pt.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    nt.links.new(geom.outputs["Pointiness"], ramp_pt.inputs["Fac"])

    # Procedural fine organic 3D skin color mottling (no seams!)
    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 85.0
    noise.inputs["Detail"].default_value = 6.0
    nt.links.new(geom.outputs["Position"], noise.inputs["Vector"])

    # Base warm skin color (#E4B494) vs warm subsurface crease color (#B36E52 — warm terracotta, NEVER grey!)
    mix_ao = nt.nodes.new("ShaderNodeMix")
    mix_ao.data_type = 'RGBA'
    mix_ao.inputs[6].default_value = (srgb_to_lin(0.68), srgb_to_lin(0.42), srgb_to_lin(0.32), 1.0)  # deep warm crease
    mix_ao.inputs[7].default_value = (srgb_to_lin(0.90), srgb_to_lin(0.71), srgb_to_lin(0.59), 1.0)  # healthy warm skin
    # Soften AO power so creases are natural, not harsh black
    ao_pow = nt.nodes.new("ShaderNodeMath")
    ao_pow.operation = 'POWER'
    ao_pow.inputs[1].default_value = 0.72
    nt.links.new(ao.outputs["AO"], ao_pow.inputs[0])
    nt.links.new(ao_pow.outputs["Value"], mix_ao.inputs["Factor"])

    # Blend subtle warm rose blush onto raised knuckles/joints (Pointiness!)
    mix_knuck = nt.nodes.new("ShaderNodeMix")
    mix_knuck.data_type = 'RGBA'
    mix_knuck.inputs[7].default_value = (srgb_to_lin(0.84), srgb_to_lin(0.56), srgb_to_lin(0.46), 1.0)  # warm knuckle blush
    pt_scale = nt.nodes.new("ShaderNodeMath")
    pt_scale.operation = 'MULTIPLY'
    pt_scale.inputs[1].default_value = 0.28
    nt.links.new(ramp_pt.outputs["Color"], pt_scale.inputs[0])
    nt.links.new(pt_scale.outputs["Value"], mix_knuck.inputs["Factor"])
    nt.links.new(mix_ao.outputs[2], mix_knuck.inputs[6])

    # Subtle micro-mottling variation (+/- 4%)
    mix_var = nt.nodes.new("ShaderNodeMix")
    mix_var.data_type = 'RGBA'
    mix_var.blend_type = 'MULTIPLY'
    mix_var.inputs["Factor"].default_value = 0.08
    nt.links.new(mix_knuck.outputs[2], mix_var.inputs[6])
    nt.links.new(noise.outputs["Fac"], mix_var.inputs[7])
    nt.links.new(mix_var.outputs[2], emit.inputs["Color"])

    # Target bake image
    bake_img = bpy.data.images.new("fps_skin_baked_albedo", width=1024, height=1024, alpha=False)
    bake_img.colorspace_settings.name = 'sRGB'
    t_dst = nt.nodes.new("ShaderNodeTexImage")
    t_dst.image = bake_img
    nt.nodes.active = t_dst

    skin_obj.data.materials.clear()
    skin_obj.data.materials.append(bake_mat)

    bpy.ops.object.bake(type='EMIT', margin=8, use_clear=True)

    baked_path = os.path.join(TEX_DIR, "fps_skin_baked_albedo.png")
    bake_img.filepath_raw = baked_path
    bake_img.file_format = 'PNG'
    bake_img.save()
    bake_img.pack()
    bpy.data.materials.remove(bake_mat)
    print("Baked warm studio skin albedo with knuckle blush & crease AO:", baked_path)
    return bake_img

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC_GLB)

if "Left" in bpy.data.objects:
    bpy.data.objects.remove(bpy.data.objects["Left"], do_unlink=True)

orig_right = bpy.data.objects["Right"]
orig_mats = [m.name for m in orig_right.data.materials]

parts = {}
for mi, mname in enumerate(orig_mats):
    bm = bmesh.new()
    bm.from_mesh(orig_right.data)
    to_del = [f for f in bm.faces if f.material_index != mi]
    bmesh.ops.delete(bm, geom=to_del, context='FACES')
    unused = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=unused, context='VERTS')
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.00018)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-5, edges=bm.edges)
    bmesh.ops.join_triangles(bm, faces=bm.faces, angle_face_threshold=math.radians(40.0),
                             angle_shape_threshold=math.radians(40.0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    if mname == "fps_skin":
        for _ in range(3):
            bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.35, use_axis_x=True, use_axis_y=True, use_axis_z=True)
            bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=-0.30, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    elif mname == "ivory":
        for _ in range(2):
            bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.25, use_axis_x=True, use_axis_y=True, use_axis_z=True)
            bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=-0.20, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        tri_planar_box_uv(bm, scale=14.0)
    elif mname in ("crimson", "lapel"):
        for _ in range(2):
            bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.22, use_axis_x=True, use_axis_y=True, use_axis_z=True)
            bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=-0.18, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        tri_planar_box_uv(bm, scale=8.5)
    else:
        tri_planar_box_uv(bm, scale=18.0)

    me = bpy.data.meshes.new(f"part_{mname}")
    bm.to_mesh(me)
    bm.free()
    while len(me.color_attributes) > 0:
        me.color_attributes.remove(me.color_attributes[0])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))

    ob = bpy.data.objects.new(f"part_{mname}", me)
    bpy.context.scene.collection.objects.link(ob)

    # Smart subdivision levels: silky smooth silhouette without bloated button/lapel polys
    if mname == "ivory":
        lvl = 2
    elif mname in ("fps_skin", "crimson", "nail", "gold", "onyx"):
        lvl = 1
    else:
        lvl = 0

    if lvl > 0:
        sub = ob.modifiers.new("Subsurf", 'SUBSURF')
        sub.subdivision_type = 'CATMULL_CLARK'
        sub.levels = lvl
        sub.render_levels = lvl
        deps = bpy.context.evaluated_depsgraph_get()
        new_me = bpy.data.meshes.new_from_object(ob.evaluated_get(deps))
        ob.modifiers.clear()
        ob.data = new_me
        bpy.data.meshes.remove(me)

    bm2 = bmesh.new()
    bm2.from_mesh(ob.data)
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces)
    bm2.to_mesh(ob.data)
    bm2.free()
    ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    parts[mname] = ob

bpy.data.objects.remove(orig_right, do_unlink=True)
for m in list(bpy.data.materials):
    bpy.data.materials.remove(m)

# Bake warm sculpted skin albedo with crease AO & knuckle blush onto fps_skin!
skin_baked_img = bake_warm_skin_albedo(parts["fps_skin"])

# Deep authentic 1990s Crimson Wool Blazer (#8B111C)
crimson_lin = (srgb_to_lin(139/255), srgb_to_lin(17/255), srgb_to_lin(28/255), 1.0)
lapel_lin   = (srgb_to_lin(96/255),  srgb_to_lin(12/255), srgb_to_lin(20/255), 1.0)

mats_aaa = {
    "fps_skin": build_pbr_mat(
        "fps_skin",
        albedo_img_obj=skin_baked_img,
        normal_tex="fps_skin_normal.png",
        orm_tex="fps_skin_orm.png",
        normal_strength=0.45,
        uv_scale=(4.0, 4.0),
    ),
    "nail": build_pbr_mat(
        "nail",
        base_color=(srgb_to_lin(0.89), srgb_to_lin(0.73), srgb_to_lin(0.67), 1.0),
        metallic=0.0,
        roughness=0.30,
    ),
    "ivory": build_pbr_mat(
        "ivory",
        albedo_tex="shirt_cotton_albedo.png",
        normal_tex="shirt_cotton_normal.png",
        orm_tex="shirt_cotton_orm.png",
        normal_strength=0.60,
        uv_scale=(3.5, 3.5),
    ),
    "crimson": build_pbr_mat(
        "crimson",
        albedo_tex="blazer_wool_albedo.png",
        normal_tex="blazer_wool_normal.png",
        orm_tex="blazer_wool_orm.png",
        normal_strength=0.95,
        uv_scale=(4.5, 4.5),
        tint_color=crimson_lin,
    ),
    "lapel": build_pbr_mat(
        "lapel",
        albedo_tex="blazer_wool_albedo.png",
        normal_tex="blazer_wool_normal.png",
        orm_tex="blazer_wool_orm.png",
        normal_strength=0.95,
        uv_scale=(4.5, 4.5),
        tint_color=lapel_lin,
    ),
    "button": build_pbr_mat(
        "button",
        albedo_tex="belt_brass_albedo.png",
        normal_tex="belt_brass_normal.png",
        orm_tex="belt_brass_orm.png",
        normal_strength=0.50,
        uv_scale=(2.0, 2.0),
    ),
    "gold": build_pbr_mat(
        "gold",
        base_color=(srgb_to_lin(0.94), srgb_to_lin(0.76), srgb_to_lin(0.32), 1.0),
        metallic=0.96,
        roughness=0.15,
    ),
    "onyx": build_pbr_mat(
        "onyx",
        base_color=(0.008, 0.009, 0.012, 1.0),
        metallic=0.04,
        roughness=0.06,
    ),
}

part_objs = []
for mname in orig_mats:
    ob = parts[mname]
    ob.data.materials.clear()
    ob.data.materials.append(mats_aaa[mname])
    part_objs.append(ob)

bpy.ops.object.select_all(action='DESELECT')
for ob in part_objs:
    ob.select_set(True)
bpy.context.view_layer.objects.active = part_objs[0]
bpy.ops.object.join()

final_right = bpy.context.view_layer.objects.active
final_right.name = "Right"
final_right.data.name = "RightMesh"

# Triangulate cleanly so glTF exporter writes exact MikkTSpace tangents with ZERO warnings!
bm_tri = bmesh.new()
bm_tri.from_mesh(final_right.data)
bmesh.ops.triangulate(bm_tri, faces=bm_tri.faces)
bm_tri.to_mesh(final_right.data)
bm_tri.free()
final_right.data.polygons.foreach_set("use_smooth", [True] * len(final_right.data.polygons))

tris = len(final_right.data.polygons)
print(f"FINAL fps_hands_belt_aaa 'Right': verts={len(final_right.data.vertices)}, tris={tris}")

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
