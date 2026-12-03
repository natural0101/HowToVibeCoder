import bpy
import math
import os
from mathutils import Vector as V

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
SRC_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters"
ORIG_GLB = os.path.join(WORK_DIR, "char_hr_veronika_body_orig.glb")
NEW_GLB  = os.path.join(WORK_DIR, "char_hr_veronika_body_updated.glb")

HEAD_PIVOT = V((0.0, -0.045, 1.415))
ARM_L_PIVOT = V((0.138, -0.032, 1.298))
ARM_R_PIVOT = V((-0.138, -0.032, 1.298))


def setup_scene(res_x=900, res_y=1080):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_EEVEE'
    sc.render.resolution_x = res_x
    sc.render.resolution_y = res_y
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'AgX'
    try:
        sc.view_settings.look = 'AgX - Punchy'
    except Exception:
        pass
    sc.view_settings.exposure = 0.15

    world = bpy.data.worlds.new("QCWorld")
    sc.world = world
    if world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs[0].default_value = (0.11, 0.10, 0.13, 1.0)
            bg.inputs[1].default_value = 0.70

    # Studio 3-point + side raking rim light to clearly reveal bust contour, blazer drape & gold sheen
    def add_area(name, loc, target, energy, color=(1,1,1), size=1.1):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (target - V(loc)).to_track_quat('-Z', 'Y').to_euler()

    tgt = V((0.0, -0.05, 1.25))
    add_area("Key",     (1.05, -1.55, 1.92), tgt, 230, (1.0, 0.96, 0.91), 0.95)
    add_area("Fill",    (-1.30, -1.25, 1.48), tgt, 85, (0.86, 0.91, 1.0), 1.40)
    add_area("RimBack", (0.85,  1.50, 1.85), tgt, 165, (1.0, 0.88, 0.78), 0.90)
    add_area("RimSide", (-1.45, 0.75, 1.45), tgt, 110, (0.88, 0.92, 1.0), 1.00)
    add_area("UnderFill", (0.0, -1.20, 0.72), tgt, 28, (0.95, 0.90, 0.95), 1.20)

    cd = bpy.data.cameras.new("Cam")
    cd.lens = 75
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def load_assembled(body_glb, offset=V((0, 0, 0))):
    loaded = []
    for path, piv in [
        (body_glb, V((0, 0, 0))),
        (os.path.join(SRC_DIR, "char_hr_veronika_head.glb"), HEAD_PIVOT),
        (os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"), ARM_L_PIVOT),
        (os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"), ARM_R_PIVOT),
    ]:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        objs = [o for o in bpy.data.objects if o not in before]
        for o in objs:
            o.location = offset + piv
            loaded.append(o)
    for m in bpy.data.materials:
        m.use_backface_culling = True
    return loaded


def render_view(sc, cam, loc, tgt, out_png, lens=75):
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


# 1) Render ORIGINAL front & side (for Before vs After comparison)
sc, cam = setup_scene(760, 1080)
load_assembled(ORIG_GLB)
render_view(sc, cam, V((0.0, -1.52, 1.32)), V((0.0, -0.04, 1.29)), os.path.join(WORK_DIR, "qc_before_front.png"), lens=68)
render_view(sc, cam, V((1.44, -0.06, 1.32)), V((0.0, -0.06, 1.29)), os.path.join(WORK_DIR, "qc_before_side.png"), lens=68)

# 2) Render UPDATED front, 3/4, side profile, and close-up bust/necklace
sc, cam = setup_scene(760, 1080)
load_assembled(NEW_GLB)
render_view(sc, cam, V((0.0, -1.52, 1.32)), V((0.0, -0.04, 1.29)), os.path.join(WORK_DIR, "qc_after_front.png"), lens=68)

sc.render.resolution_x = 960
sc.render.resolution_y = 1080
render_view(sc, cam, V((0.96, -1.16, 1.34)), V((0.0, -0.05, 1.29)), os.path.join(WORK_DIR, "qc_after_3q.png"), lens=68)
render_view(sc, cam, V((1.44, -0.06, 1.32)), V((0.0, -0.06, 1.29)), os.path.join(WORK_DIR, "qc_after_side.png"), lens=68)

# Extra diagnostic close-ups for our strict self-QC
sc.render.resolution_x = 800
sc.render.resolution_y = 800
render_view(sc, cam, V((-0.46, -0.66, 1.30)), V((0.0, -0.11, 1.24)), os.path.join(WORK_DIR, "qc_closeup_necklace.png"), lens=80)
render_view(sc, cam, V((0.80, -0.35, 1.36)), V((0.0, -0.05, 1.31)), os.path.join(WORK_DIR, "qc_closeup_seams.png"), lens=80)

print("QC_RENDERS_DONE")
