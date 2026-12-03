import bpy,json,sys
from pathlib import Path
from mathutils import Vector
p=Path(sys.argv[sys.argv.index('--')+1]);bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(p))
for o in bpy.context.scene.objects:
 if o.type=='ARMATURE':
  print('BONES',json.dumps({b.name:[list(o.matrix_world@b.head_local),list(o.matrix_world@b.tail_local)] for b in o.data.bones}))
 if o.type=='MESH':
  rows=[]
  for z0,z1 in [(.15,.25),(.25,.35),(.35,.45),(.45,.55),(.6,.8),(.8,1)]:
   v=[o.matrix_world@x.co for x in o.data.vertices if z0<(o.matrix_world@x.co).z<z1]
   if v:rows.append({'z':(z0,z1),'bbox':[[min(p[i] for p in v),max(p[i] for p in v)] for i in range(3)]})
  print('REGIONS',json.dumps(rows))
