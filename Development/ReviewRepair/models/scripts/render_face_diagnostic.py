import sys,importlib.util,json,bpy
from pathlib import Path
from mathutils import Vector
root=Path(__file__).parents[1]
spec=importlib.util.spec_from_file_location('reference',root/'scripts/audit_reference.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m)
source,name=sys.argv[sys.argv.index('--')+1:]
output=Path(r'C:\Users\se-20\AppData\Local\Temp\teamon-codex-artifacts\vibecoder-model-repair\faces');output.mkdir(parents=True,exist_ok=True)
m.setup_scene();bpy.ops.import_scene.gltf(filepath=source)
for ob in bpy.context.scene.objects:
 if ob.type=='ARMATURE':
  if ob.animation_data:ob.animation_data.action=None
  for bone in ob.pose.bones:bone.matrix_basis.identity()
bpy.context.view_layer.update();meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get()];mn,mx=m.get_mesh_bounds(meshes);h=mx.z-mn.z;center=(mn+mx)/2
m.add_studio_lights(center,h*.55);cam=m.create_camera();target=Vector((center.x,mn.y,mn.z+h*.90))
for label,shadow in [('lit',True),('noshadow',False)]:
 for l in bpy.data.lights:l.use_shadow=shadow
 m.render_tile(cam,target,target+Vector((h*.04,-h*.35,h*.01)),65,str(output/(name+'_'+label+'.png')))
