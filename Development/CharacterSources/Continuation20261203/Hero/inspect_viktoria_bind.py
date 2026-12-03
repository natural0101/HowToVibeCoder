import bpy,json
from pathlib import Path
bpy.ops.wm.read_factory_settings(use_empty=True);p=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb');bpy.ops.import_scene.gltf(filepath=str(p))
r=next(o for o in bpy.data.objects if o.type=='ARMATURE');b=next(o for o in bpy.data.objects if o.type=='MESH')
print('RIG',json.dumps({'matrix':list(map(list,r.matrix_world)),'bones':{x.name:{'head':list(x.head_local),'tail':list(x.tail_local)} for x in r.data.bones},'bodyMatrix':list(map(list,b.matrix_world)),'materials':[m.name for m in b.data.materials]}))
vs=[b.matrix_world@v.co for v in b.data.vertices]
print('BOUNDS',[[min(p[k] for p in vs),max(p[k] for p in vs)] for k in range(3)])
for z in [1.44,1.47,1.49,1.50,1.52,1.54,1.56,1.60,1.65,1.70]:
 ps=[p for p in vs if abs(p.z-z)<.003];print('SECTION',z,len(ps),[[min(p[k] for p in ps),max(p[k] for p in ps)] for k in range(3)] if ps else None)
