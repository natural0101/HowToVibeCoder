import sys,importlib.util,json,bpy
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1]
spec=importlib.util.spec_from_file_location('reference',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
output=Path(r'C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-model-repair\leviathan');output.mkdir(parents=True,exist_ok=True)
sources=[('before',Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Floor3_Characters\f3_boss_leviathan.glb')),('after',root/'candidates/f3_boss_leviathan/f3_boss_leviathan.glb')]
for label,source in sources:
 m.setup_scene();bpy.ops.import_scene.gltf(filepath=str(source))
 for ob in bpy.context.scene.objects:
  if ob.type=='ARMATURE':
   if ob.animation_data:ob.animation_data.action=None
   for bone in ob.pose.bones:bone.matrix_basis.identity()
 bpy.context.view_layer.update()
 target=Vector((.93,-.32,1.15));m.add_studio_lights(Vector((0,0,1.5)),1.5);cam=m.create_camera()
 m.render_tile(cam,target,target+Vector((.2,-1.15,.12)),65,str(output/(label+'_joint.png')))
print('JOINT_QA_DONE')
