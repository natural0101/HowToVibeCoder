import bpy, os, math
from mathutils import Vector, Matrix

base = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Weapons"
out_dir = r"C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder\scratch\props_aaa\belt"
W_ORIG = Vector((-0.18, -0.62, -0.15))

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.device = 'CPU'
scene.cycles.samples = 16
scene.render.resolution_x = 512
scene.render.resolution_y = 512

bpy.ops.import_scene.gltf(filepath=os.path.join(base, "fps_hands_solder.glb"))
for o in list(bpy.context.scene.objects):
    if o.name == "Left":
        bpy.data.objects.remove(o, do_unlink=True)
    elif o.name == "Right":
        o.location -= W_ORIG

before = set(bpy.context.scene.objects)
bpy.ops.import_scene.gltf(filepath=os.path.join(base, "weapon_belt_90s.glb"))
belt_objs = [o for o in bpy.context.scene.objects if o not in before]

# Make belt bright cyan-orange in diag so clipping is super obvious
for bo in belt_objs:
    for m in bo.data.materials:
        bsdf = m.node_tree.nodes.get("Principled BSDF")
        if bsdf:
            for l in list(bsdf.inputs["Base Color"].links):
                m.node_tree.links.remove(l)
            bsdf.inputs["Base Color"].default_value = (0.75, 0.35, 0.08, 1.0)

world = bpy.data.worlds.new("W")
scene.world = world
bg = world.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.25, 0.25, 0.28, 1.0)
bg.inputs[1].default_value = 1.2

ld = bpy.data.lights.new("Sun", 'SUN')
ld.energy = 3.0
lo = bpy.data.objects.new("Sun", ld)
scene.collection.objects.link(lo)
lo.rotation_euler = (0.6, 0.4, 0.5)

cam_d = bpy.data.cameras.new("C")
cam = bpy.data.objects.new("C", cam_d)
scene.collection.objects.link(cam)
scene.camera = cam

views = [
    ("v_plusZ_dorsal", Vector((0.0, 0.02, 0.32)), Vector((-0.02, 0.02, 0.0))),
    ("v_minusX_backhand", Vector((-0.32, 0.02, 0.05)), Vector((-0.02, 0.02, 0.0))),
    ("v_plusX_fingers", Vector((0.32, 0.02, 0.02)), Vector((-0.02, 0.02, 0.0))),
    ("v_minusZ_palm", Vector((0.0, 0.02, -0.32)), Vector((-0.02, 0.02, 0.0))),
]
for name, pos, tgt in views:
    cam.location = pos
    cam.rotation_euler = (tgt - pos).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(out_dir, f"orig_{name}.png")
    bpy.ops.render.render(write_still=True)

# Stitch 2x2 contact sheet using PIL
from PIL import Image
imgs = [Image.open(os.path.join(out_dir, f"orig_{v[0]}.png")) for v in views]
sheet = Image.new("RGB", (1024, 1024))
sheet.paste(imgs[0], (0, 0))
sheet.paste(imgs[1], (512, 0))
sheet.paste(imgs[2], (0, 512))
sheet.paste(imgs[3], (512, 512))
sheet.save(os.path.join(out_dir, "orig_4views.png"))
print("SAVED orig_4views.png")
