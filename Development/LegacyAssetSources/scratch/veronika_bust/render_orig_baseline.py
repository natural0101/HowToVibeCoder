import bpy
import math
import os
from mathutils import Vector as V

WORK_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\veronika_bust"
SRC_DIR = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Characters"

HEAD_PIVOT = V((0.0, -0.045, 1.415))
ARM_L_PIVOT = V((0.138, -0.032, 1.298))
ARM_R_PIVOT = V((-0.138, -0.032, 1.298))

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x = 900
sc.render.resolution_y = 900

world = bpy.data.worlds.new("W")
sc.world = world
world.use_nodes = True
bg = world.node_tree.nodes.get("Background")
bg.inputs[0].default_value = (0.14, 0.13, 0.16, 1.0)
bg.inputs[1].default_value = 0.65

def load_part(path, pivot):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=path)
    objs = [o for o in bpy.data.objects if o not in before]
    for o in objs:
        o.location = pivot
    return objs

load_part(os.path.join(WORK_DIR, "char_hr_veronika_body_orig.glb"), V((0, 0, 0)))
load_part(os.path.join(SRC_DIR, "char_hr_veronika_head.glb"), HEAD_PIVOT)
load_part(os.path.join(SRC_DIR, "char_hr_veronika_arm_l.glb"), ARM_L_PIVOT)
load_part(os.path.join(SRC_DIR, "char_hr_veronika_arm_r.glb"), ARM_R_PIVOT)

for m in bpy.data.materials:
    m.use_backface_culling = True

def add_area(name, loc, target, energy, color=(1,1,1), size=1.2):
    ld = bpy.data.lights.new(name, type='AREA')
    ld.energy = energy
    ld.color = color
    ld.size = size
    lo = bpy.data.objects.new(name, ld)
    sc.collection.objects.link(lo)
    lo.location = loc
    lo.rotation_euler = (target - V(loc)).to_track_quat('-Z', 'Y').to_euler()

target = V((0.0, -0.04, 1.26))
add_area("Key", (0.9, -1.6, 1.85), target, 180, (1.0, 0.96, 0.92), 1.1)
add_area("Fill", (-1.2, -1.3, 1.45), target, 75, (0.88, 0.92, 1.0), 1.4)
add_area("Rim", (0.7, 1.5, 1.85), target, 130, (1.0, 0.90, 0.80), 1.0)
add_area("SideRim", (-1.4, 0.6, 1.35), target, 70, (0.90, 0.92, 1.0), 1.0)

cd = bpy.data.cameras.new("Cam")
cd.lens = 70
cam = bpy.data.objects.new("Cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam

views = [
    ("base_front", V((0.0, -1.15, 1.28)), V((0.0, -0.03, 1.26))),
    ("base_3q",    V((0.75, -0.92, 1.30)), V((0.0, -0.03, 1.25))),
    ("base_side",  V((1.15, -0.05, 1.26)), V((0.0, -0.05, 1.25))),
]
for name, loc, tgt in views:
    cam.location = loc
    cam.rotation_euler = (tgt - loc).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(WORK_DIR, f"{name}.png")
    bpy.ops.render.render(write_still=True)

print("BASELINE_RENDER_DONE")
