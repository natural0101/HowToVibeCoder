import bpy
import os
from mathutils import Vector as V

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
SRC_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters"
ORIG_GLB = os.path.join(WORK_DIR, "char_hr_veronika_body_orig.glb")
NEW_GLB  = os.path.join(WORK_DIR, "char_hr_veronika_body_v2.glb")

# Exact Unity pivots from Floor1SceneBuilder.cs (glTFast X-negation -> Blender +X = arm_l, -X = arm_r)
HEAD_PIVOT  = V((0.0, -0.045, 1.415))
ARM_L_PIVOT = V((0.134, -0.032, 1.298))
ARM_R_PIVOT = V((-0.134, -0.032, 1.298))


def configure_cycles_device(sc):
    sc.render.engine = 'CYCLES'
    sc.cycles.use_denoising = True
    sc.cycles.samples = 48
    sc.cycles.use_adaptive_sampling = True
    sc.cycles.adaptive_threshold = 0.025
    sc.cycles.max_bounces = 6
    sc.cycles.diffuse_bounces = 3
    sc.cycles.glossy_bounces = 3
    sc.cycles.transmission_bounces = 2
    sc.cycles.transparent_max_bounces = 4

    # Try GPU (OPTIX -> CUDA -> HIP -> ONEAPI), fallback cleanly to CPU
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        for dev_type in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
            try:
                prefs.compute_device_type = dev_type
                prefs.get_devices()
                gpu_found = False
                for d in prefs.devices:
                    if d.type == dev_type:
                        d.use = True
                        gpu_found = True
                    else:
                        d.use = False
                if gpu_found:
                    sc.cycles.device = 'GPU'
                    print(f"CYCLES_DEVICE: GPU ({dev_type})")
                    return
            except Exception:
                continue
    except Exception:
        pass
    sc.cycles.device = 'CPU'
    print("CYCLES_DEVICE: CPU")


def setup_scene(res_x=760, res_y=1080):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    configure_cycles_device(sc)
    sc.render.resolution_x = res_x
    sc.render.resolution_y = res_y
    sc.render.resolution_percentage = 100
    sc.view_settings.view_transform = 'AgX'
    try:
        sc.view_settings.look = 'AgX - Punchy'
    except Exception:
        pass
    sc.view_settings.exposure = 0.18

    world = bpy.data.worlds.new("QCWorld")
    sc.world = world
    if world.node_tree:
        bg = world.node_tree.nodes.get("Background")
        if bg:
            bg.inputs[0].default_value = (0.09, 0.08, 0.11, 1.0)
            bg.inputs[1].default_value = 0.55

    # Studio 3-point + warm overhead key (matches Tarot sanctuary overhead lamp so underbust & cleavage read naturally!)
    def add_area(name, loc, target, energy, color=(1, 1, 1), size=0.85):
        ld = bpy.data.lights.new(name, type='AREA')
        ld.energy = energy
        ld.color = color
        ld.size = size
        lo = bpy.data.objects.new(name, ld)
        sc.collection.objects.link(lo)
        lo.location = loc
        lo.rotation_euler = (target - V(loc)).to_track_quat('-Z', 'Y').to_euler()

    tgt = V((0.0, -0.08, 1.24))
    # Overhead-angled warm key creates crisp natural underbust shadow & cleavage form read
    add_area("Key",      (0.88, -1.45, 2.08), tgt, 270, (1.0, 0.95, 0.89), 0.72)
    add_area("Fill",     (-1.35, -1.20, 1.46), tgt, 68, (0.84, 0.90, 1.0), 1.25)
    add_area("RimBack",  (0.95,  1.40, 1.85), tgt, 195, (1.0, 0.88, 0.78), 0.85)
    add_area("RimSide",  (-1.45, 0.75, 1.45), tgt, 145, (0.86, 0.92, 1.0), 0.90)
    add_area("UnderFill", (0.0, -1.25, 0.68), tgt, 16, (0.95, 0.88, 0.94), 1.10)

    cd = bpy.data.cameras.new("Cam")
    cd.lens = 68
    cam = bpy.data.objects.new("Cam", cd)
    sc.collection.objects.link(cam)
    sc.camera = cam
    return sc, cam


def load_assembled(body_glb, with_arms=True):
    parts = [
        (body_glb, V((0, 0, 0))),
        (os.path.join(SRC_DIR, "char_hr_veronika_head.glb"), HEAD_PIVOT),
    ]
    if with_arms:
        parts.extend([
            (os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"), ARM_L_PIVOT),
            (os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"), ARM_R_PIVOT),
        ])
    for path, piv in parts:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        objs = [o for o in bpy.data.objects if o not in before]
        for o in objs:
            o.location = piv


def render_view(sc, cam, loc, tgt, out_png, lens=68):
    cam.data.lens = lens
    cam.location = loc
    cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = out_png
    bpy.ops.render.render(write_still=True)


# 1) ORIGINAL Front & Side (Cycles)
sc, cam = setup_scene(760, 1080)
load_assembled(ORIG_GLB, with_arms=True)
render_view(sc, cam, V((0.0, -1.52, 1.32)), V((0.0, -0.04, 1.28)), os.path.join(WORK_DIR, "qc_v2_before_front.png"), lens=68)
render_view(sc, cam, V((1.44, -0.06, 1.32)), V((0.0, -0.06, 1.28)), os.path.join(WORK_DIR, "qc_v2_before_side.png"), lens=68)

# 2) PASS 2 (v2) Front, 3/4, Side Profile + Closeups (Cycles)
sc, cam = setup_scene(760, 1080)
load_assembled(NEW_GLB, with_arms=True)
render_view(sc, cam, V((0.0, -1.52, 1.32)), V((0.0, -0.04, 1.28)), os.path.join(WORK_DIR, "qc_v2_after_front.png"), lens=68)

sc.render.resolution_x = 920
sc.render.resolution_y = 1080
render_view(sc, cam, V((0.96, -1.16, 1.34)), V((0.0, -0.06, 1.28)), os.path.join(WORK_DIR, "qc_v2_after_3q.png"), lens=68)
render_view(sc, cam, V((1.44, -0.06, 1.32)), V((0.0, -0.06, 1.28)), os.path.join(WORK_DIR, "qc_v2_after_side.png"), lens=68)

# Close-up diagnostic: cleavage, lapels, gold necklace, and bust-to-arm clearance
sc.render.resolution_x = 760
sc.render.resolution_y = 760
sc.cycles.samples = 32
render_view(sc, cam, V((-0.38, -0.72, 1.34)), V((0.0, -0.14, 1.21)), os.path.join(WORK_DIR, "qc_v2_closeup_cleavage.png"), lens=72)
render_view(sc, cam, V((0.68, -0.58, 1.24)), V((0.08, -0.14, 1.19)), os.path.join(WORK_DIR, "qc_v2_closeup_arm_clr.png"), lens=72)

print("QC_V2_CYCLES_RENDERS_DONE")
