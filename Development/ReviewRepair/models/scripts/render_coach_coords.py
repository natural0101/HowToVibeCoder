import sys,bpy,importlib.util
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1];sp=importlib.util.spec_from_file_location('r',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(sp);sp.loader.exec_module(m);m.setup_scene();bpy.ops.import_scene.gltf(filepath=r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Models\Floor2_Characters\f2_employee_resource_coach.glb')
for ob in bpy.context.scene.objects:
 if ob.type=='ARMATURE':
  ob.animation_data.action=None
  for bone in ob.pose.bones:bone.matrix_basis.identity()
cam=m.create_camera();cam.data.type='ORTHO';cam.data.ortho_scale=.5;h=1.88;m.add_studio_lights(Vector((0,0,1.5)),1)
for i in range(84,98,2):
 z=h*i/100;bpy.ops.object.text_add(location=(-.24,-.3,z),rotation=(1.5708,0,0));ob=bpy.context.object;ob.data.body=str(i/100);ob.data.size=.02
m.render_tile(cam,Vector((0,0,1.7)),Vector((0,-5,1.7)),65,r'C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-model-repair\faces\coach_coordinates.png')
