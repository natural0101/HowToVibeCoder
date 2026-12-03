"""
Render 6-panel pixel-level self-QC sheet `scratch/unity_hero_mpfb_qc.png` directly from
the exported `Hero90s_Unity.glb` (with `use_backface_culling = True`) AND verify `Hero90s_Unity.fbx`
+ `hat_crown.glb`, `hat_ushanka.glb`, `eye_aviators.glb`, `eye_dealwithit.glb`, `weapon_uzi_90s.glb`!
"""

import bpy
import math
import os
import sys
from mathutils import Vector, Euler, Quaternion

PROJ = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder"
STAGING_HERO_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity_Staging\Models\Hero"
HERO_GLB = os.path.join(STAGING_HERO_DIR, "Hero90s_Unity.glb")
HERO_FBX = os.path.join(STAGING_HERO_DIR, "Hero90s_Unity.fbx")
MODELS_DIR = os.path.join(PROJ, "assets", "models")
TILE_DIR = os.path.join(PROJ, "scratch", "unity_hero_qc_tiles")
os.makedirs(TILE_DIR, exist_ok=True)


def srgb_to_lin(hex_str):
    vals = [int(hex_str[i:i + 2], 16) / 255.0 for i in (0, 2, 4)]
    return tuple(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4 for c in vals)


def setup_clean_studio_scene(res_x=800, res_y=800):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x = res_x
    sc.render.resolution_y = res_y
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "AgX"
    try:
        sc.view_settings.look = "AgX - Punchy"
    except Exception:
        sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.15

    world = bpy.data.worlds.new("StudioQCWorld")
    sc.world = world
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.16, 0.17, 0.21, 1.0)
        bg.inputs[1].default_value = 0.85

    # Clean 3-point Atelier studio lighting (matching Veronika QC softness & clarity)
    lights = [
        ("Key",  (1.8, -2.6, 2.2), 3.2, (1.00, 0.96, 0.92), 0.28),
        ("Fill", (-2.2, -2.2, 1.5), 1.6, (0.86, 0.90, 1.00), 0.45),
        ("Rim",  (1.4,  2.4, 2.1), 1.8, (1.00, 0.88, 0.76), 0.25),
    ]
    for name, loc, energy, col, ang in lights:
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = col
        ld.angle = ang
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        lo.location = loc
        d = Vector((0.0, 0.0, 1.25)) - Vector(loc)
        lo.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()

    # Subtle studio floor disc for full-body panels
    bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=1.2, depth=0.01, location=(0, 0, -0.005))
    fl = bpy.context.object
    fl.name = "StudioFloor"
    fm = bpy.data.materials.new("StudioFloorMat")
    fm.use_nodes = True
    bsdf = fm.node_tree.nodes.get("Principled BSDF")
    bsdf.inputs["Base Color"].default_value = (0.18, 0.19, 0.22, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.85
    fl.data.materials.append(fm)

    return sc


def import_hero_glb(loc=(0.0, 0.0, 0.0), rot_z_deg=0.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=HERO_GLB)
    new_objs = list(set(bpy.data.objects) - before)
    roots = [o for o in new_objs if o.parent is None]
    arm = next((o for o in new_objs if o.type == "ARMATURE"), None)
    meshes = [o for o in new_objs if o.type == "MESH"]
    sockets = {o.name: o for o in new_objs if o.type == "EMPTY"}
    for r in roots:
        r.location = Vector(loc)
        r.rotation_mode = "XYZ"
        r.rotation_euler = (0.0, 0.0, math.radians(rot_z_deg))
    for m in bpy.data.materials:
        m.use_backface_culling = True
    bpy.context.view_layer.update()
    return arm, meshes, sockets, new_objs


def tint_material(mesh_objs, mat_prefix, hex_color):
    lin = srgb_to_lin(hex_color)
    for obj in mesh_objs:
        for slot in obj.material_slots:
            m = slot.material
            if not m or not m.name.startswith(mat_prefix):
                continue
            nt = m.node_tree
            if not nt:
                continue
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if not bsdf:
                continue
            # Look for Multiply Mix node driving Base Color (how glTF imports baseColorFactor * baseColorTexture!)
            bc_in = bsdf.inputs["Base Color"]
            if bc_in.is_linked:
                src = bc_in.links[0].from_node
                if src.type == "MIX":
                    # Set the color operand that is NOT linked
                    for idx in (6, 7):  # Mix RGBA inputs A (6) and B (7)
                        if idx < len(src.inputs) and not src.inputs[idx].is_linked:
                            src.inputs[idx].default_value = (*lin, 1.0)
                elif src.type == "TEX_IMAGE":
                    # Insert multiply mix node cleanly
                    mix = nt.nodes.new("ShaderNodeMix")
                    mix.data_type = "RGBA"
                    mix.blend_type = "MULTIPLY"
                    mix.inputs["Factor"].default_value = 1.0
                    mix.inputs["B"].default_value = (*lin, 1.0)
                    nt.links.new(src.outputs["Color"], mix.inputs["A"])
                    nt.links.new(mix.outputs["Result"], bc_in)
            else:
                bc_in.default_value = (*lin, 1.0)


def attach_glb_to_socket(glb_path, socket_obj):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=glb_path)
    new_objs = list(set(bpy.data.objects) - before)
    roots = [o for o in new_objs if o.parent is None]
    for r in roots:
        r.parent = socket_obj
        r.matrix_parent_inverse = socket_obj.matrix_world.inverted() @ socket_obj.matrix_world  # Identity!
        r.location = (0.0, 0.0, 0.0)
        r.rotation_mode = "XYZ"
        r.rotation_euler = (0.0, 0.0, 0.0)
    for m in bpy.data.materials:
        m.use_backface_culling = True
    bpy.context.view_layer.update()
    return new_objs


def set_camera(sc, loc, target, lens=65.0):
    cd = bpy.data.cameras.new("QCCam")
    cd.lens = lens
    co = bpy.data.objects.new("QCCam", cd)
    sc.collection.objects.link(co)
    sc.camera = co
    co.location = Vector(loc)
    d = Vector(target) - Vector(loc)
    co.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()
    return co


def rotate_pose_bone_world(arm, bone_name, axis, deg):
    pb = arm.pose.bones.get(bone_name)
    if not pb:
        print(f"WARN: bone {bone_name} not found!")
        return
    pb.rotation_mode = "QUATERNION"
    m3 = (arm.matrix_world.to_3x3() @ pb.matrix.to_3x3())
    local_axis = (m3.inverted() @ Vector(axis).normalized()).normalized()
    q = Quaternion(local_axis, math.radians(deg))
    pb.rotation_quaternion = pb.rotation_quaternion @ q
    bpy.context.view_layer.update()


def render_tile(sc, filename):
    out_p = os.path.join(TILE_DIR, filename)
    sc.render.filepath = out_p
    bpy.ops.render.render(write_still=True)
    print(f"Rendered tile: {out_p}")
    return out_p


def verify_fbx_import():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=HERO_FBX)
    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    empties = [o for o in bpy.data.objects if o.type == "EMPTY"]
    bones = [b.name for b in arms[0].data.bones] if arms else []
    mats = [m.name for m in meshes[0].data.materials] if meshes else []
    print(f"FBX_VERIFY: armatures={len(arms)}, bones={len(bones)}, meshes={len(meshes)}, empties={[e.name for e in empties]}, mats={len(mats)}")
    assert len(arms) == 1 and len(bones) >= 17, "FBX Armature verification failed!"
    for sn in ("Socket_Hat", "Socket_Eyewear", "Socket_Weapon_R"):
        assert any(e.name.startswith(sn) for e in empties), f"FBX missing socket {sn}!"
    print("FBX_VERIFY_PASS")


def main():
    verify_fbx_import()

    # 1) Panel 1: Front Face Close-Up (Fair Skin + Brown Eyes)
    sc = setup_clean_studio_scene(800, 800)
    arm, meshes, sockets, _ = import_hero_glb()
    set_camera(sc, (0.0, -0.68, 1.565), (0.0, 0.0, 1.555), lens=85.0)
    render_tile(sc, "p1_front_fair_brown.png")

    # 2) Panel 2: 3/4 Face Close-Up (Tanned Skin + Blue Eyes)
    sc = setup_clean_studio_scene(800, 800)
    arm, meshes, sockets, _ = import_hero_glb()
    tint_material(meshes, "Mat_Hero_Skin", "C98D68")   # Warm Tanned skin!
    tint_material(meshes, "Mat_Hero_Iris", "2B7AE0")   # Crisp Blue eyes!
    set_camera(sc, (0.34, -0.60, 1.575), (0.0, 0.0, 1.555), lens=85.0)
    render_tile(sc, "p2_34_tanned_blue.png")

    # 3) Panel 3: Side Profile Close-Up (3D Ear + Smooth Hairline + Clean Neck + Low Collar)
    sc = setup_clean_studio_scene(800, 800)
    arm, meshes, sockets, _ = import_hero_glb()
    set_camera(sc, (0.72, -0.06, 1.560), (0.0, 0.01, 1.555), lens=85.0)
    render_tile(sc, "p3_side_profile.png")

    # 4) Panel 4: Full-Body Front + 3/4 (Crimson 90s Blazer)
    sc = setup_clean_studio_scene(800, 800)
    import_hero_glb(loc=(-0.38, 0.0, 0.0), rot_z_deg=0.0)
    import_hero_glb(loc=(+0.40, 0.0, 0.0), rot_z_deg=-34.0)
    set_camera(sc, (0.0, -3.15, 0.96), (0.0, 0.0, 0.88), lens=62.0)
    render_tile(sc, "p4_full_crimson.png")

    # 5) Panel 5: Full-Body White «Сочи-98» Blazer + Crown + Pixel Shades (mounted via Sockets!)
    sc = setup_clean_studio_scene(800, 800)
    arm, meshes, sockets, _ = import_hero_glb(loc=(0.0, 0.0, 0.0), rot_z_deg=-20.0)
    tint_material(meshes, "Mat_Hero_Blazer", "F0ECE3")
    tint_material(meshes, "Mat_Hero_Lapel", "DDD7CA")
    attach_glb_to_socket(os.path.join(MODELS_DIR, "hat_crown.glb"), sockets["Socket_Hat"])
    attach_glb_to_socket(os.path.join(MODELS_DIR, "eye_dealwithit.glb"), sockets["Socket_Eyewear"])
    set_camera(sc, (0.0, -3.15, 0.98), (0.0, 0.0, 0.96), lens=58.0)
    render_tile(sc, "p5_white_sochi_crown_shades.png")

    # 6) Panel 6: Posed Rig Test (Right Arm Aiming `weapon_uzi_90s.glb` in Hand!)
    sc = setup_clean_studio_scene(800, 800)
    arm, meshes, sockets, _ = import_hero_glb(loc=(0.0, 0.0, 0.0), rot_z_deg=0.0)
    # Pose Unity Humanoid bones into classic 1990s action aim stance (right arm aiming straight forward -Y!)
    rotate_pose_bone_world(arm, "Spine", (0, 0, 1), +8.0)
    rotate_pose_bone_world(arm, "Chest", (0, 0, 1), +10.0)
    rotate_pose_bone_world(arm, "Head", (0, 0, 1), -14.0)
    # In Blender (-Y forward, +Z up, -X right), rotating RightUpperArm by -78° around +X swings arm DOWN->FORWARD (-Y)!
    rotate_pose_bone_world(arm, "RightShoulder", (1, 0, 0), -8.0)
    rotate_pose_bone_world(arm, "RightUpperArm", (1, 0, 0), -72.0)
    rotate_pose_bone_world(arm, "RightUpperArm", (0, 0, 1), +8.0)
    rotate_pose_bone_world(arm, "RightLowerArm", (1, 0, 0), +16.0)
    # Slight relaxed dynamic balance on left arm
    rotate_pose_bone_world(arm, "LeftUpperArm", (1, 0, 0), +10.0)
    rotate_pose_bone_world(arm, "LeftLowerArm", (1, 0, 0), -22.0)
    # Mount weapon_uzi_90s.glb directly onto Socket_Weapon_R!
    attach_glb_to_socket(os.path.join(MODELS_DIR, "weapon_uzi_90s.glb"), sockets["Socket_Weapon_R"])
    set_camera(sc, (-1.18, -2.35, 1.18), (-0.06, -0.10, 1.06), lens=58.0)
    render_tile(sc, "p6_posed_uzi_rig.png")

    # Extra Socket Verification Tile: Ushanka + Aviators close-up!
    sc = setup_clean_studio_scene(800, 800)
    arm, meshes, sockets, _ = import_hero_glb(loc=(0.0, 0.0, 0.0), rot_z_deg=0.0)
    attach_glb_to_socket(os.path.join(MODELS_DIR, "hat_ushanka.glb"), sockets["Socket_Hat"])
    attach_glb_to_socket(os.path.join(MODELS_DIR, "eye_aviators.glb"), sockets["Socket_Eyewear"])
    set_camera(sc, (0.38, -0.78, 1.60), (0.0, 0.0, 1.56), lens=75.0)
    render_tile(sc, "p7_ushanka_aviators.png")

    # Stitch 6 main panels into `scratch/unity_hero_mpfb_qc.png` using numpy/Blender Image (zero external deps needed!)
    try:
        from PIL import Image, ImageDraw, ImageFont
        tiles = [
            ("1. FRONT FACE (FAIR + BROWN EYES)", "p1_front_fair_brown.png"),
            ("2. 3/4 FACE (TANNED + BLUE EYES)", "p2_34_tanned_blue.png"),
            ("3. SIDE PROFILE (3D EAR + HAIRLINE + NECK)", "p3_side_profile.png"),
            ("4. FULL BODY FRONT + 3/4 (CRIMSON 90s)", "p4_full_crimson.png"),
            ("5. WHITE SOCHI-98 + CROWN + PIXEL SHADES", "p5_white_sochi_crown_shades.png"),
            ("6. POSED HUMANOID RIG + UZI IN RIGHT HAND", "p6_posed_uzi_rig.png"),
        ]
        tw, th = 800, 800
        pad = 16
        hdr = 34
        canvas = Image.new("RGB", (3 * tw + 4 * pad, 2 * (th + hdr) + 3 * pad), (24, 25, 30))
        draw = ImageDraw.Draw(canvas)
        for idx, (label, fn) in enumerate(tiles):
            col = idx % 3
            row = idx // 3
            x0 = pad + col * (tw + pad)
            y0 = pad + row * (th + hdr + pad)
            im = Image.open(os.path.join(TILE_DIR, fn)).convert("RGB")
            canvas.paste(im, (x0, y0 + hdr))
            draw.rectangle([x0, y0, x0 + tw, y0 + hdr - 2], fill=(38, 40, 48))
            draw.text((x0 + 12, y0 + 10), label, fill=(235, 238, 245))
        out_sheet = os.path.join(PROJ, "scratch", "unity_hero_mpfb_qc.png")
        canvas.save(out_sheet)
        print(f"SAVED QC SHEET: {out_sheet}")
    except ImportError:
        # Pure numpy stitch fallback via bpy.data.images
        import numpy as np
        fns = [
            "p1_front_fair_brown.png", "p2_34_tanned_blue.png", "p3_side_profile.png",
            "p4_full_crimson.png", "p5_white_sochi_crown_shades.png", "p6_posed_uzi_rig.png",
        ]
        imgs = []
        for fn in fns:
            im = bpy.data.images.load(os.path.join(TILE_DIR, fn))
            arr = np.array(im.pixels[:], dtype=np.float32).reshape((800, 800, 4))
            imgs.append(arr)
            bpy.data.images.remove(im)
        top = np.concatenate(imgs[0:3], axis=1)
        bot = np.concatenate(imgs[3:6], axis=1)
        # Note: Blender image rows are bottom-to-top
        full = np.concatenate([bot, top], axis=0)
        out_img = bpy.data.images.new("QCSheet", width=2400, height=1600, alpha=False)
        out_img.pixels.foreach_set(full.ravel())
        out_sheet = os.path.join(PROJ, "scratch", "unity_hero_mpfb_qc.png")
        out_img.filepath_raw = out_sheet
        out_img.file_format = "PNG"
        out_img.save()
        print(f"SAVED QC SHEET (numpy): {out_sheet}")

    print("RENDER_UNITY_HERO_MPFB_QC_SUCCESS")


if __name__ == "__main__":
    main()
