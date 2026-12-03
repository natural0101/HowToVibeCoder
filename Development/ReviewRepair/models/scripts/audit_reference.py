import bpy
import bmesh
import math
import os
import sys
import json
import hashlib
import traceback
import numpy as np
from mathutils import Vector, Euler, Matrix

PROJ = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity"
OUT_DIR = r"C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-independent-review\review_20261201_0215\models_blender"
os.makedirs(OUT_DIR, exist_ok=True)

GROUPS = {
    "f2_batch1": [
        ("f2_hr_alisa", "Assets/Models/Floor2_Characters/f2_hr_alisa.glb", True),
        ("f2_boss_max_torso", "Assets/Models/Floor2_Characters/f2_boss_max_torso.glb", True),
        ("f2_employee_pitch_champion", "Assets/Models/Floor2_Characters/f2_employee_pitch_champion.glb", True),
        ("f2_employee_cat_teamlead", "Assets/Models/Floor2_Characters/f2_employee_cat_teamlead.glb", True),
    ],
    "f2_batch2": [
        ("f2_employee_design_lead", "Assets/Models/Floor2_Characters/f2_employee_design_lead.glb", True),
        ("f2_employee_remote", "Assets/Models/Floor2_Characters/f2_employee_remote.glb", True),
        ("f2_employee_resource_coach", "Assets/Models/Floor2_Characters/f2_employee_resource_coach.glb", True),
        ("f2_hr_alisa_lod1", "Assets/Models/Floor2_Characters/f2_hr_alisa_lod1.glb", False),
        ("f2_boss_max_torso_lod1", "Assets/Models/Floor2_Characters/f2_boss_max_torso_lod1.glb", False),
        ("f2_employee_pitch_champion_lod1", "Assets/Models/Floor2_Characters/f2_employee_pitch_champion_lod1.glb", False),
    ],
    "f34_batch": [
        ("f3_hr_kristina", "Assets/Models/Floor3_Characters/f3_hr_kristina.glb", True),
        ("f3_boss_leviathan", "Assets/Models/Floor3_Characters/f3_boss_leviathan.glb", True),
        ("f4_hr_viktoria", "Assets/Models/Floor4_Characters/f4_hr_viktoria.glb", True),
        ("f4_boss_nda_warden", "Assets/Models/Floor4_Characters/f4_boss_nda_warden.glb", True),
    ],
    "f1_batch": [
        ("f1_char_veronika", "Assets/Models/Floor1_AAA/f1_char_veronika.glb", True),
        ("f1_char_vibecoder", "Assets/Models/Floor1_AAA/f1_char_vibecoder.glb", True),
        ("f1_char_vibecoder_v2", "Assets/Models/Floor1_AAA/f1_char_vibecoder_v2.glb", True),
        ("f1_boss_ai_agent_v01", "Assets/Models/Floor1_AAA/f1_boss_ai_agent_v01.glb", True),
        ("escaped_ai_boss", "Assets/Models/Characters/escaped_ai_boss.glb", True),
        ("Hero90s_Unity", "Assets/Models/Hero/Hero90s_Unity.glb", True),
    ],
    "weapons_props": [
        ("fps_hands_bare", "Assets/Models/Weapons/fps_hands_bare.glb", False),
        ("fps_hands_shotgun", "Assets/Models/Weapons/fps_hands_shotgun.glb", False),
        ("fps_hands_solder", "Assets/Models/Weapons/fps_hands_solder.glb", False),
        ("fps_hands_belt", "Assets/Models/Weapons/fps_hands_belt.glb", False),
        ("weapon_shotgun_90s", "Assets/Models/Weapons/weapon_shotgun_90s.glb", False),
        ("weapon_uzi_90s", "Assets/Models/Weapons/weapon_uzi_90s.glb", False),
        ("weapon_solder_90s", "Assets/Models/Weapons/weapon_solder_90s.glb", False),
        ("weapon_belt_90s", "Assets/Models/Weapons/weapon_belt_90s.glb", False),
        ("weapon_net_90s", "Assets/Models/Weapons/weapon_net_90s.glb", False),
        ("char_hr_veronika_legacy", "Assets/Models/Characters/char_hr_veronika.glb", False),
        ("f2_hover_chair", "Assets/Models/Floor2_CAD/f2_hover_chair.glb", False),
        ("f2_wing_monitor", "Assets/Models/Floor2_CAD/f2_wing_monitor.glb", False),
        ("f1_reception_desk", "Assets/Models/Floor1_AAA/f1_reception_desk.glb", False),
        ("f1_monitor_38", "Assets/Models/Floor1_AAA/f1_monitor_38.glb", False),
    ],
}

def sha256_file(path):
    h = hashlib.sha256()
    with open(path, "rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()

def setup_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'BLENDER_EEVEE'
    scene.render.resolution_x = 640
    scene.render.resolution_y = 540
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.render.image_settings.color_mode = 'RGBA'
    if hasattr(scene, "eevee"):
        if hasattr(scene.eevee, "taa_render_samples"):
            scene.eevee.taa_render_samples = 16
        if hasattr(scene.eevee, "use_shadows"):
            scene.eevee.use_shadows = True
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.look = 'None'
    scene.view_settings.exposure = 0.0

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.16, 0.17, 0.19, 1.0)
        bg.inputs[1].default_value = 0.75

def add_studio_lights(center, radius):
    r = max(radius, 0.5)
    lights_spec = [
        ("KeyLight", center + Vector((r * 2.2, -r * 2.5, r * 2.0)), r * 1.2, 160.0 * r * r, (1.0, 0.97, 0.94)),
        ("FillLight", center + Vector((-r * 2.5, -r * 1.8, r * 1.2)), r * 1.6, 85.0 * r * r, (0.90, 0.95, 1.0)),
        ("RimLight", center + Vector((0.0, r * 2.6, r * 2.2)), r * 1.4, 120.0 * r * r, (0.96, 0.98, 1.0)),
        ("BottomFill", center + Vector((0.0, -r * 1.5, -r * 1.5)), r * 1.5, 35.0 * r * r, (0.95, 0.95, 0.95)),
    ]
    for name, pos, size, energy, color in lights_spec:
        ldata = bpy.data.lights.new(name=name, type='AREA')
        ldata.energy = energy
        ldata.size = size
        ldata.color = color
        lobj = bpy.data.objects.new(name=name, object_data=ldata)
        bpy.context.collection.objects.link(lobj)
        lobj.location = pos
        direction = center - pos
        lobj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

def get_mesh_bounds(mesh_objs):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    mn = Vector((1e9, 1e9, 1e9))
    mx = Vector((-1e9, -1e9, -1e9))
    found = False
    for obj in mesh_objs:
        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        if not mesh or len(mesh.vertices) == 0:
            if mesh:
                eval_obj.to_mesh_clear()
            continue
        mw = eval_obj.matrix_world
        for v in mesh.vertices:
            p = mw @ v.co
            if p.x < mn.x: mn.x = p.x
            if p.y < mn.y: mn.y = p.y
            if p.z < mn.z: mn.z = p.z
            if p.x > mx.x: mx.x = p.x
            if p.y > mx.y: mx.y = p.y
            if p.z > mx.z: mx.z = p.z
            found = True
        eval_obj.to_mesh_clear()
    if not found:
        return Vector((0, 0, 0)), Vector((1, 1, 1))
    return mn, mx

def create_camera():
    cdata = bpy.data.cameras.new("AuditCam")
    cdata.lens = 50.0
    cdata.clip_start = 0.01
    cdata.clip_end = 500.0
    cobj = bpy.data.objects.new("AuditCam", cdata)
    bpy.context.collection.objects.link(cobj)
    bpy.context.scene.camera = cobj
    return cobj

def render_tile(cam, target, pos, lens=50.0, tmp_path=None):
    cam.data.lens = lens
    cam.location = pos
    direction = target - pos
    cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.render.filepath = tmp_path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(tmp_path, check_existing=False)
    w, h = img.size[0], img.size[1]
    arr = np.array(img.pixels[:], dtype=np.float32).reshape((h, w, 4))
    bpy.data.images.remove(img)
    return arr

def save_sheet(tiles_2d, out_path):
    # tiles_2d: list of rows (top row first), each row is list of (H, W, 4) bottom-up numpy arrays
    rows = len(tiles_2d)
    cols = len(tiles_2d[0])
    th, tw, _ = tiles_2d[0][0].shape
    full_h = rows * th
    full_w = cols * tw
    canvas = np.zeros((full_h, full_w, 4), dtype=np.float32)
    for r in range(rows):
        # Blender image pixels are bottom-to-top, so top row r=0 goes to highest y
        y0 = (rows - 1 - r) * th
        for c in range(cols):
            x0 = c * tw
            canvas[y0:y0+th, x0:x0+tw, :] = tiles_2d[r][c]
    # Add thin separator lines
    canvas[:, tw-1:tw+1, :3] = 0.08
    canvas[:, 2*tw-1:2*tw+1, :3] = 0.08
    canvas[th-1:th+1, :, :3] = 0.08

    out_img = bpy.data.images.new("SheetOut", width=full_w, height=full_h, alpha=True)
    out_img.pixels.foreach_set(canvas.ravel())
    out_img.filepath_raw = out_path
    out_img.file_format = 'PNG'
    out_img.save()
    bpy.data.images.remove(out_img)

def clear_pose_and_actions(arm_objs):
    for arm in arm_objs:
        if arm.animation_data:
            arm.animation_data.action = None
        if arm.pose:
            for pb in arm.pose.bones:
                pb.location = (0.0, 0.0, 0.0)
                pb.rotation_quaternion = (1.0, 0.0, 0.0, 0.0)
                pb.rotation_euler = (0.0, 0.0, 0.0)
                pb.scale = (1.0, 1.0, 1.0)
    bpy.context.view_layer.update()

def rotate_bone_local(pb, rx_deg, ry_deg, rz_deg):
    e = Euler((math.radians(rx_deg), math.radians(ry_deg), math.radians(rz_deg)), 'XYZ')
    if pb.rotation_mode == 'QUATERNION':
        pb.rotation_quaternion = e.to_quaternion()
    else:
        pb.rotation_euler = e

def apply_test_pose(arm_objs, mode):
    clear_pose_and_actions(arm_objs)
    bent_bones = []
    for arm in arm_objs:
        if not arm.pose:
            continue
        for pb in arm.pose.bones:
            n = pb.name.lower()
            is_left = any(k in n for k in ["_l", ".l", "left", "l_"])
            is_right = any(k in n for k in ["_r", ".r", "right", "r_"])
            sign = 1.0 if is_left else (-1.0 if is_right else 1.0)

            if mode in ("upper", "combined"):
                if any(k in n for k in ["upperarm", "upper_arm", "shoulder", "arm_upper", "arm1", "arm_1"]) and "clavicle" not in n:
                    rotate_bone_local(pb, 25.0, 0.0, sign * 42.0)
                    bent_bones.append(pb.name)
                elif any(k in n for k in ["forearm", "lowerarm", "lower_arm", "elbow", "arm2", "arm_2"]):
                    rotate_bone_local(pb, 65.0, 0.0, sign * 15.0)
                    bent_bones.append(pb.name)
                elif any(k in n for k in ["hand", "wrist"]) and not any(k in n for k in ["finger", "thumb", "index", "middle", "ring", "pinky"]):
                    rotate_bone_local(pb, 25.0, 0.0, 0.0)
                    bent_bones.append(pb.name)
            if mode in ("lower", "combined"):
                if any(k in n for k in ["thigh", "upleg", "upperleg", "upper_leg", "hip_l", "hip_r", "leg_l", "leg_r"]) and "lower" not in n:
                    rotate_bone_local(pb, -45.0 if is_left else 25.0, 0.0, sign * 8.0)
                    bent_bones.append(pb.name)
                elif any(k in n for k in ["shin", "calf", "lowerleg", "lower_leg", "knee"]):
                    rotate_bone_local(pb, 65.0 if is_left else 30.0, 0.0, 0.0)
                    bent_bones.append(pb.name)
    bpy.context.view_layer.update()
    return bent_bones

def inspect_and_render(asset_id, rel_path, do_deform):
    glb_path = os.path.join(PROJ, rel_path)
    if not os.path.exists(glb_path):
        return {"asset_id": asset_id, "rel_path": rel_path, "error": "FILE_NOT_FOUND"}

    setup_scene()
    bpy.ops.import_scene.gltf(filepath=glb_path)

    mesh_objs = [o for o in bpy.context.scene.objects if o.type == 'MESH' and not o.hide_render and o.visible_get()]
    arm_objs = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE']

    actions_info = []
    for act in bpy.data.actions:
        actions_info.append({
            "name": act.name,
            "frame_start": float(act.frame_range[0]),
            "frame_end": float(act.frame_range[1]),
        })

    # Clear actions to measure true rest pose bounds
    clear_pose_and_actions(arm_objs)

    total_tris = 0
    total_verts = 0
    total_submeshes = 0
    total_unweighted = 0
    total_non_manifold = 0
    total_boundary = 0
    max_influences = 0
    mesh_reports = []

    for obj in mesh_objs:
        m = obj.data
        m.calc_loop_triangles()
        tris = len(m.loop_triangles)
        verts = len(m.vertices)
        submeshes = max(1, len(m.materials))
        total_tris += tris
        total_verts += verts
        total_submeshes += submeshes

        has_arm_mod = any(mod.type == 'ARMATURE' for mod in obj.modifiers)
        unweighted = 0
        m_max_inf = 0
        if has_arm_mod or len(obj.vertex_groups) > 0:
            for v in m.vertices:
                gs = [g.weight for g in v.groups if g.weight > 1e-4]
                if len(gs) == 0 or sum(gs) < 1e-3:
                    unweighted += 1
                if len(gs) > m_max_inf:
                    m_max_inf = len(gs)
        total_unweighted += unweighted
        if m_max_inf > max_influences:
            max_influences = m_max_inf

        bm = bmesh.new()
        bm.from_mesh(m)
        non_manifold = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
        boundary = sum(1 for e in bm.edges if e.is_boundary)
        loose_verts = sum(1 for v in bm.verts if len(v.link_edges) == 0)
        bm.free()
        total_non_manifold += non_manifold
        total_boundary += boundary

        mesh_reports.append({
            "name": obj.name,
            "triangles": tris,
            "vertices": verts,
            "submeshes": submeshes,
            "uv_layers": len(m.uv_layers),
            "vertex_groups": len(obj.vertex_groups),
            "unweighted_vertices": unweighted,
            "max_influences": m_max_inf,
            "non_manifold_edges": non_manifold,
            "boundary_edges": boundary,
            "loose_verts": loose_verts,
        })

    mat_reports = []
    double_sided_count = 0
    for mat in bpy.data.materials:
        if mat.name in ("Dots Stroke",):
            continue
        backface_cull = bool(getattr(mat, "use_backface_culling", False))
        double_sided = not backface_cull
        if double_sided:
            double_sided_count += 1
        mat_reports.append({
            "name": mat.name,
            "double_sided": double_sided,
            "backface_culling": backface_cull,
            "surface_render_method": str(getattr(mat, "surface_render_method", "")),
        })

    tex_reports = []
    total_vram_uncompressed_mb = 0.0
    total_vram_bc7_mb = 0.0
    for img in bpy.data.images:
        if img.name in ("Render Result", "Viewer Node"):
            continue
        w, h = img.size[0], img.size[1]
        if w == 0 or h == 0:
            continue
        ch = img.channels
        # Uncompressed RGBA8 with mipmaps (~1.333x)
        uncomp_mb = (w * h * 4 * 1.3333) / (1024.0 * 1024.0)
        # BC7 / DXT5 GPU compressed with mipmaps (~1 byte/pixel * 1.333x)
        bc7_mb = (w * h * 1.0 * 1.3333) / (1024.0 * 1024.0)
        total_vram_uncompressed_mb += uncomp_mb
        total_vram_bc7_mb += bc7_mb
        tex_reports.append({
            "name": img.name,
            "width": w,
            "height": h,
            "channels": ch,
            "vram_uncompressed_mb": round(uncomp_mb, 2),
            "vram_bc7_mb": round(bc7_mb, 2),
        })

    bones_list = []
    for arm in arm_objs:
        bones_list.extend([b.name for b in arm.data.bones])

    mn, mx = get_mesh_bounds(mesh_objs)
    size = mx - mn
    center = (mn + mx) * 0.5
    radius = max(size.x, size.y, size.z) * 0.55

    # Render turnaround sheet
    add_studio_lights(center, radius)
    cam = create_camera()
    tmp_tile = os.path.join(OUT_DIR, f"_tmp_{asset_id}.png")

    # Distance to fit full height/width comfortably with 50mm lens (sensor 36mm, aspect 640/540 = 1.185)
    max_dim = max(size.z, size.x * 0.9, size.y * 0.9, 0.25)
    dist = max_dim * 2.05

    # In Blender glTF import, +Z forward in Unity maps to -Y forward in Blender (camera at -Y looking +Y sees Front)
    t_front = render_tile(cam, center, center + Vector((0.0, -dist, size.z * 0.05)), 50.0, tmp_tile)
    t_34 = render_tile(cam, center, center + Vector((dist * 0.65, -dist * 0.76, size.z * 0.08)), 50.0, tmp_tile)
    t_side = render_tile(cam, center, center + Vector((dist, 0.0, size.z * 0.04)), 50.0, tmp_tile)
    t_back = render_tile(cam, center, center + Vector((0.0, dist, size.z * 0.05)), 50.0, tmp_tile)

    # Face closeup (top ~14% of model)
    face_target = Vector((center.x, mn.y, mn.z + size.z * (0.79 if 'cat_teamlead' in asset_id else 0.87)))
    face_dist = max(size.z * 0.42, 0.28)
    t_face = render_tile(cam, face_target, face_target + Vector((face_dist * 0.12, -face_dist, size.z * 0.01)), 65.0, tmp_tile)

    # Hand/arm closeup (mid-height, offset toward +X hand)
    hand_target = Vector((center.x + size.x * 0.28, mn.y, mn.z + size.z * 0.50))
    for arm in arm_objs:
        hand_bone = arm.data.bones.get('LeftHand')
        if hand_bone:
            hand_target = arm.matrix_world @ hand_bone.head_local
    hand_dist = max(size.z * 0.48, 0.30)
    t_hand = render_tile(cam, hand_target, hand_target + Vector((hand_dist * 0.35, -hand_dist, size.z * 0.02)), 65.0, tmp_tile)

    turnaround_path = os.path.join(OUT_DIR, f"{asset_id}_turnaround.png")
    save_sheet([[t_front, t_34, t_side], [t_back, t_face, t_hand]], turnaround_path)

    deform_path = None
    bent_upper = []
    bent_lower = []
    if do_deform and len(bones_list) > 0:
        d_rest = t_front
        bent_upper = apply_test_pose(arm_objs, "upper")
        d_u_front = render_tile(cam, center, center + Vector((0.0, -dist, size.z * 0.05)), 50.0, tmp_tile)
        upper_target = Vector((center.x, center.y, mn.z + size.z * 0.68))
        d_u_close = render_tile(cam, upper_target, upper_target + Vector((dist * 0.32, -dist * 0.45, size.z * 0.04)), 55.0, tmp_tile)

        bent_lower = apply_test_pose(arm_objs, "lower")
        d_l_front = render_tile(cam, center, center + Vector((0.0, -dist, size.z * 0.02)), 50.0, tmp_tile)
        d_l_side = render_tile(cam, center, center + Vector((dist * 0.82, -dist * 0.55, size.z * 0.02)), 50.0, tmp_tile)

        apply_test_pose(arm_objs, "combined")
        d_comb_back = render_tile(cam, center, center + Vector((-dist * 0.55, dist * 0.82, size.z * 0.06)), 50.0, tmp_tile)

        deform_path = os.path.join(OUT_DIR, f"{asset_id}_deform.png")
        save_sheet([[d_rest, d_u_front, d_u_close], [d_l_front, d_l_side, d_comb_back]], deform_path)

    if os.path.exists(tmp_tile):
        try:
            os.remove(tmp_tile)
        except OSError:
            pass

    return {
        "asset_id": asset_id,
        "rel_path": rel_path,
        "file_size_bytes": os.path.getsize(glb_path),
        "sha256": sha256_file(glb_path),
        "triangles": total_tris,
        "vertices": total_verts,
        "submeshes": total_submeshes,
        "mesh_count": len(mesh_objs),
        "meshes": mesh_reports,
        "material_count": len(mat_reports),
        "double_sided_materials": double_sided_count,
        "materials": mat_reports,
        "texture_count": len(tex_reports),
        "textures": tex_reports,
        "vram_uncompressed_mb": round(total_vram_uncompressed_mb, 2),
        "vram_bc7_mb": round(total_vram_bc7_mb, 2),
        "bone_count": len(bones_list),
        "bones": bones_list,
        "unweighted_vertices": total_unweighted,
        "max_influences": max_influences,
        "non_manifold_edges": total_non_manifold,
        "boundary_edges": total_boundary,
        "animations": actions_info,
        "bounds_blender_min": [round(v, 4) for v in mn],
        "bounds_blender_max": [round(v, 4) for v in mx],
        "size_unity_xyz": [round(size.x, 4), round(size.z, 4), round(size.y, 4)],
        "min_y_unity": round(mn.z, 5),
        "height_m": round(size.z, 4),
        "pivot_offset_from_bottom_center_unity": [round(center.x, 4), round(mn.z, 4), round(-center.y, 4)],
        "turnaround_render": turnaround_path,
        "deform_render": deform_path,
        "deform_bones_upper": bent_upper,
        "deform_bones_lower": bent_lower,
    }

def main():
    argv = sys.argv
    if "--" in argv:
        args = argv[argv.index("--") + 1:]
    else:
        args = []
    group_name = args[0] if args else "f2_batch1"
    items = GROUPS.get(group_name, [])
    results = []
    for asset_id, rel_path, do_deform in items:
        print(f"[AUDIT] Starting {asset_id} ({rel_path})...", flush=True)
        try:
            res = inspect_and_render(asset_id, rel_path, do_deform)
            results.append(res)
            print(f"[AUDIT] Done {asset_id}: tris={res.get('triangles')} bones={res.get('bone_count')} mats={res.get('material_count')} tex={res.get('texture_count')} vram_bc7={res.get('vram_bc7_mb')}MB", flush=True)
        except Exception as e:
            traceback.print_exc()
            results.append({"asset_id": asset_id, "rel_path": rel_path, "error": str(e)})

    out_json = os.path.join(OUT_DIR, f"metrics_{group_name}.json")
    with open(out_json, "w", encoding="utf-8") as f:
        json.dump(results, f, indent=2, ensure_ascii=False)
    print(f"[AUDIT] Wrote {out_json}", flush=True)

if __name__ == "__main__":
    main()

