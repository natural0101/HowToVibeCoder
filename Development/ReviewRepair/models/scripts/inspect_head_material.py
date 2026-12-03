import bpy,json,sys,numpy as np
from pathlib import Path
root=Path(__file__).parents[1]
for src in [root.parents[1]/'colab/downloads/review/repair_viktoria_head45.glb',Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Models/Floor4_Characters/f4_hr_viktoria.glb')]:
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(src))
 for o in bpy.context.scene.objects:
  if o.type=='ARMATURE':
   if o.animation_data:o.animation_data.action=None
   for pb in o.pose.bones:pb.matrix_basis.identity()
 bpy.context.view_layer.update();body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());p=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);print('SOURCE',src.name,'BOUNDS',p.min(0).tolist(),p.max(0).tolist())
 if src.stem.startswith('repair'):
  for mat in body.data.materials:
   bs=next(n for n in mat.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
   for socket,value in [('Metallic',0),('Roughness',.64)]:
    for link in list(bs.inputs[socket].links):mat.node_tree.links.remove(link)
    bs.inputs[socket].default_value=value
  out=root/'candidates/viktoria_head_matte';out.mkdir(exist_ok=True)
  bpy.ops.export_scene.gltf(filepath=str(out/'viktoria_head_matte.glb'),export_format='GLB')
 else:
  for z in [1.35,1.4,1.45,1.5,1.55,1.6,1.65,1.7]:
   q=p[abs(p[:,2]-z)<.008];print('SECTION',z,'N',len(q),'MIN',q.min(0).tolist() if len(q) else [],'MAX',q.max(0).tolist() if len(q) else [])
  for bone in o.data.bones if o.type=='ARMATURE' else []:print(bone.name,list(bone.head_local),list(bone.tail_local))
