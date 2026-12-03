import bpy
import math
import os
import shutil
import numpy as np
from mathutils import Vector, Euler, Matrix

ROOT = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder"
WORK_DIR = os.path.join(ROOT, r"scratch\gen3d")
UNITY_MODELS = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models"
HERO_GLB = os.path.join(WORK_DIR, "Hero90s_Remastered.glb")
OUT_QC = os.path.join(WORK_DIR, "hero_remaster_qc.png")
OUT_QC_BRAIN = r"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a\hero_remaster_qc.png"


def setup_scene_cycles(res_w=800, res_h=800, samples=32):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = res_w
    scene.render.resolution_y = res_h
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = 'PNG'
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.look = 'AgX - Medium High Contrast'

    prefs = bpy.context.preferences.addons['cycles'].preferences
    for backend in ('OPTIX', 'CUDA'):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            gpu = False
            for d in prefs.devices:
                if d.type != 'CPU':
                    d.use = True
                    gpu = True
                else:
                    d.use = False
            if gpu:
                scene.cycles.device = 'GPU'
                print(f"[QC CYCLES] Using GPU: {backend}")
                break
        except Exception:
            pass

    world = bpy.data.worlds.new("StudioWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.085, 0.082, 0.095, 1.0)
        bg.inputs["Strength"].default_value = 0.85

    def add_area(name, loc, rot_deg, energy, size, color):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        lo.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        bpy.context.collection.objects.link(lo)
        return lo

    # Warm Tailor-Salon 4-point Studio Lighting (matches Unity Wardrobe lighting!)
    add_area("KeyLight", (1.55, -2.35, 2.25), (62, 0, 32), 255, 1.7, (1.0, 0.94, 0.86))
    add_area("FillLight", (-2.05, -1.75, 1.65), (74, 0, -48), 105, 2.2, (0.78, 0.88, 1.0))
    add_area("RimLight", (-1.10, 2.00, 2.25), (118, 0, -150), 195, 1.4, (1.0, 0.88, 0.68))
    add_area("BackKey", (0.95, 2.25, 1.90), (110, 0, 156), 125, 1.5, (0.96, 0.92, 0.88))

    bpy.ops.mesh.primitive_plane_add(size=10.0, location=(0, 0, 0))
    fl = bpy.context.active_object
    fl.name = "StudioFloor"
    fm = bpy.data.materials.new("FloorMat")
    fm.use_nodes = True
    bsdf = fm.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.10, 0.095, 0.11, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.84
    fl.data.materials.append(fm)

    cam_data = bpy.data.cameras.new("Cam")
    cam_data.lens = 85
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    bpy.context.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return scene, cam_obj


def look_at(cam_obj, loc, target, lens=85):
    cam_obj.data.lens = lens
    cam_obj.location = Vector(loc)
    direction = Vector(target) - Vector(loc)
    cam_obj.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()


def import_glb_group(path):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    return [o for o in bpy.context.scene.objects if o not in before]


def remove_objs(objs):
    for o in objs:
        if o and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)


def set_mat_tint(mat_name, rgba_linear):
    m = bpy.data.materials.get(mat_name)
    if not m or not m.use_nodes:
        return
    nt = m.node_tree
    bsdf = next((n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED'), None)
    if not bsdf:
        return
    inp = bsdf.inputs["Base Color"]
    if inp.is_linked:
        src_node = inp.links[0].from_node
        if src_node.type == 'MIX':
            for s in src_node.inputs:
                if s.type == 'RGBA' and not s.is_linked:
                    s.default_value = rgba_linear
                    return
        tex_out = inp.links[0].from_socket
        nt.links.remove(inp.links[0])
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        mix.blend_type = 'MULTIPLY'
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs["B"].default_value = rgba_linear
        nt.links.new(tex_out, mix.inputs["A"])
        nt.links.new(mix.outputs["Result"], inp)
    else:
        inp.default_value = rgba_linear


def render_to_arr(scene, tmp_path, w, h):
    scene.render.resolution_x = w
    scene.render.resolution_y = h
    scene.render.filepath = tmp_path
    bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(tmp_path)
    iw, ih = im.size
    arr = np.array(im.pixels[:], dtype=np.float32).reshape((ih, iw, 4))[:, :, :3].copy()
    bpy.data.images.remove(im, do_unlink=True)
    return arr


def stitch_grid(panels, cols, rows, out_path):
    ph, pw, _ = panels[0].shape
    grid = np.zeros((rows * ph, cols * pw, 4), dtype=np.float32)
    grid[:, :, 3] = 1.0
    for idx, p in enumerate(panels):
        r = idx // cols
        c = idx % cols
        y0 = (rows - 1 - r) * ph
        x0 = c * pw
        grid[y0:y0 + ph, x0:x0 + pw, :3] = p
    out_im = bpy.data.images.new("Grid", width=cols * pw, height=rows * ph, alpha=False)
    out_im.pixels[:] = grid.flatten()
    out_im.filepath_raw = out_path
    out_im.file_format = 'PNG'
    out_im.save()
    bpy.data.images.remove(out_im, do_unlink=True)
    print(f"[QC SAVED] {out_path} ({cols*pw}x{rows*ph})")


def find_obj_by_prefix(objs, prefix):
    for o in objs:
        if o.name == prefix or o.name.startswith(prefix + "."):
            return o
    return None


def main():
    RES = 768
    scene, cam = setup_scene_cycles(res_w=RES, res_h=RES, samples=30)
    tmp_png = os.path.join(WORK_DIR, "_tmp_remaster_qc.png")
    panels = []

    hero_objs = import_glb_group(HERO_GLB)
    arm_obj = next((o for o in hero_objs if o.type == 'ARMATURE'), None)
    s_hat = find_obj_by_prefix(hero_objs, "Socket_Hat")
    s_eye = find_obj_by_prefix(hero_objs, "Socket_Eyewear")
    s_wpn = find_obj_by_prefix(hero_objs, "Socket_Weapon_R")
    print(f"[QC IMPORT] arm={arm_obj.name if arm_obj else None} hat={s_hat.matrix_world.translation if s_hat else None} eye={s_eye.matrix_world.translation if s_eye else None} wpn={s_wpn.matrix_world.translation if s_wpn else None}")

    # Verify exact sRGB -> linear Unity GameAppearance swatches
    def srgb_to_lin(r, g, b):
        def c(v):
            v = v / 255.0
            return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
        return (c(r), c(g), c(b), 1.0)

    SKIN_FAIR = srgb_to_lin(232, 194, 166)
    SKIN_TANNED = srgb_to_lin(208, 158, 122)
    IRIS_BROWN = srgb_to_lin(115, 70, 42)    # 1.25x boosted like GameAppearance.cs
    IRIS_BLUE = srgb_to_lin(95, 192, 255)    # 1.25x boosted like GameAppearance.cs
    CRIMSON_DEEP = srgb_to_lin(140, 20, 30)  # Deep luxury #8C141E matte wool
    CRIMSON_LAPEL = srgb_to_lin(106, 15, 22)
    WHITE_SOCHI = srgb_to_lin(234, 228, 214)
    WHITE_LAPEL = srgb_to_lin(206, 198, 182)

    # =========================================================================
    # PANEL 1: Face Front Close-Up (Fair Skin, Brown Eyes)
    # =========================================================================
    set_mat_tint("Mat_Hero_Skin", SKIN_FAIR)
    set_mat_tint("Mat_Hero_Iris", IRIS_BROWN)
    set_mat_tint("Mat_Hero_Blazer", CRIMSON_DEEP)
    set_mat_tint("Mat_Hero_Lapel", CRIMSON_LAPEL)
    look_at(cam, (0.0, -0.76, 1.568), (0.0, 0.0, 1.555), lens=96)
    panels.append(render_to_arr(scene, tmp_png, RES, RES))

    # =========================================================================
    # PANEL 2: Face 3/4 Close-Up (Tanned Skin, Blue Eyes — ear, jaw, neck -> white collar!)
    # =========================================================================
    set_mat_tint("Mat_Hero_Skin", SKIN_TANNED)
    set_mat_tint("Mat_Hero_Iris", IRIS_BLUE)
    look_at(cam, (-0.38, -0.68, 1.572), (0.0, 0.0, 1.555), lens=94)
    panels.append(render_to_arr(scene, tmp_png, RES, RES))

    # =========================================================================
    # PANEL 3: Full Body Front + 3/4 Side-by-Side (Deep Crimson Matte Wool + Crisp WHITE Shirt + Gold Tie Clip)
    # =========================================================================
    set_mat_tint("Mat_Hero_Skin", SKIN_FAIR)
    set_mat_tint("Mat_Hero_Iris", IRIS_BROWN)
    set_mat_tint("Mat_Hero_Blazer", CRIMSON_DEEP)
    set_mat_tint("Mat_Hero_Lapel", CRIMSON_LAPEL)
    look_at(cam, (0.0, -3.25, 0.92), (0.0, 0.0, 0.89), lens=68)
    p3_front = render_to_arr(scene, tmp_png, RES // 2, RES)
    look_at(cam, (-1.65, -2.75, 0.96), (0.0, 0.0, 0.89), lens=68)
    p3_q34 = render_to_arr(scene, tmp_png, RES // 2, RES)
    p3 = np.concatenate([p3_front, p3_q34], axis=1)
    panels.append(p3)

    # =========================================================================
    # PANEL 4: Full Body Back (check clean collar, shoulders, jacket hem!)
    # =========================================================================
    look_at(cam, (0.0, 3.25, 0.94), (0.0, 0.0, 0.89), lens=68)
    panels.append(render_to_arr(scene, tmp_png, RES, RES))

    # =========================================================================
    # PANEL 5: Full Body + Head Close-Up Split: White «Сочи-98» Blazer + Crown + Aviators!
    # Mount using Unity's EXACT CharacterWardrobeStage.cs scales & offsets on Socket_Hat / Socket_Eyewear!
    # =========================================================================
    set_mat_tint("Mat_Hero_Blazer", WHITE_SOCHI)
    set_mat_tint("Mat_Hero_Lapel", WHITE_LAPEL)

    crown_objs = import_glb_group(os.path.join(UNITY_MODELS, "Cosmetics", "hat_crown.glb"))
    for o in crown_objs:
        if o.parent is None:
            o.parent = s_hat
            o.matrix_parent_inverse = Matrix.Identity(4)
            o.location = (0.0, 0.0, 0.0)
            o.rotation_euler = (0.0, 0.0, 0.0)
            # Unity CharacterWardrobeStage.cs applies localScale(0.78, 0.89, 0.84) in Y-up -> (0.78, 0.84, 0.89) in Blender Z-up!
            o.scale = (0.78, 0.84, 0.89)

    av_objs = import_glb_group(os.path.join(UNITY_MODELS, "Cosmetics", "eye_aviators.glb"))
    for o in av_objs:
        if o.parent is None:
            o.parent = s_eye
            o.matrix_parent_inverse = Matrix.Identity(4)
            # Unity localPosition(0, 0, -0.006) in Y-up -> (0, +0.006, 0) in Blender Z-up!
            o.location = (0.0, 0.006, 0.0)
            o.rotation_euler = (0.0, 0.0, 0.0)
            o.scale = (0.91, 1.0, 1.0)

    bpy.context.view_layer.update()
    look_at(cam, (-1.15, -3.15, 0.98), (0.0, 0.0, 0.94), lens=66)
    p5_full = render_to_arr(scene, tmp_png, RES // 2, RES)
    look_at(cam, (-0.36, -0.92, 1.66), (0.0, 0.0, 1.64), lens=88)
    p5_zoom = render_to_arr(scene, tmp_png, RES // 2, RES)
    panels.append(np.concatenate([p5_full, p5_zoom], axis=1))
    remove_objs(crown_objs + av_objs)

    # =========================================================================
    # PANEL 6: UZI Aiming Combat Pose (live 19-bone Armature pose + Socket_Weapon_R!)
    # =========================================================================
    set_mat_tint("Mat_Hero_Blazer", CRIMSON_DEEP)
    set_mat_tint("Mat_Hero_Lapel", CRIMSON_LAPEL)

    if arm_obj is not None:
        bpy.ops.object.select_all(action='DESELECT')
        arm_obj.select_set(True)
        bpy.context.view_layer.objects.active = arm_obj
        bpy.ops.object.mode_set(mode='POSE')
        pb = arm_obj.pose.bones
        # Rotate bone cleanly around its OWN world head pivot (NEVER around world origin!)
        def aim_bone_toward(pb_bone, target_dir_world):
            bpy.context.view_layer.update()
            mat_w = arm_obj.matrix_world @ pb_bone.matrix
            head_w = arm_obj.matrix_world @ pb_bone.head
            tail_w = arm_obj.matrix_world @ pb_bone.tail
            cur_dir = (tail_w - head_w).normalized()
            q_delta = cur_dir.rotation_difference(Vector(target_dir_world).normalized())
            pivot_rot = Matrix.Translation(head_w) @ q_delta.to_matrix().to_4x4() @ Matrix.Translation(-head_w)
            pb_bone.matrix = arm_obj.matrix_world.inverted() @ (pivot_rot @ mat_w)
            bpy.context.view_layer.update()

        if "RightUpperArm" in pb:
            aim_bone_toward(pb["RightUpperArm"], (0.04, -0.98, 0.08))
        if "RightLowerArm" in pb:
            aim_bone_toward(pb["RightLowerArm"], (0.02, -0.99, 0.06))
        if "RightHand" in pb:
            aim_bone_toward(pb["RightHand"], (0.0, -1.0, 0.02))
        if "LeftUpperArm" in pb:
            aim_bone_toward(pb["LeftUpperArm"], (0.24, -0.18, -0.95))
        if "LeftLowerArm" in pb:
            aim_bone_toward(pb["LeftLowerArm"], (0.08, -0.52, -0.85))
        if "Head" in pb:
            pb["Head"].rotation_mode = 'XYZ'
            pb["Head"].rotation_euler = (0.0, 0.0, math.radians(-8.0))
        bpy.ops.object.mode_set(mode='OBJECT')
        bpy.context.view_layer.update()

    uzi_objs = import_glb_group(os.path.join(UNITY_MODELS, "Weapons", "weapon_uzi_90s.glb"))
    bpy.context.view_layer.update()
    wpn_world = s_wpn.matrix_world.translation if s_wpn else Vector((-0.26, -0.45, 1.32))
    # Mount UZI cleanly in the raised right hand pointing forward along -Y (scale 0.74 matches Unity!)
    uzi_scale = 0.74
    uzi_rot = Euler((0.0, 0.0, math.radians(180.0)), 'XYZ')
    grip_local = Vector((0.0, -0.012, -0.062)) * uzi_scale
    uzi_origin = wpn_world - (uzi_rot.to_matrix() @ grip_local)
    for o in uzi_objs:
        if o.parent is None:
            o.rotation_mode = 'XYZ'
            o.location = uzi_origin
            o.rotation_euler = uzi_rot
            o.scale = (uzi_scale, uzi_scale, uzi_scale)

    bpy.context.view_layer.update()
    look_at(cam, (-1.65, -2.05, 1.24), (-0.12, -0.15, 1.15), lens=66)
    panels.append(render_to_arr(scene, tmp_png, RES, RES))

    stitch_grid(panels, 3, 2, OUT_QC)
    shutil.copy2(OUT_QC, OUT_QC_BRAIN)
    print(f"[QC COPIED] {OUT_QC_BRAIN}")


if __name__ == "__main__":
    main()
