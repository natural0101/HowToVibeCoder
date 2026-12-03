import bpy,numpy as np
from pathlib import Path
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_cloth'/(name+'.glb')));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=[body.matrix_world@v.co for v in body.data.vertices];tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;w,h=tex.size;px=np.empty(w*h*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(h,w,4);cols=np.zeros((len(coords),3));ct=np.zeros(len(coords))
for loop,uv in zip(body.data.loops,body.data.uv_layers.active.data):cols[loop.vertex_index]+=px[int(uv.uv.y*h)%h,int(uv.uv.x*w)%w,:3];ct[loop.vertex_index]+=1
cols/=np.maximum(1,ct)[:,None]
def smooth(a,b,t):
 x=max(0,min(1,(t-a)/(b-a)));return x*x*(3-2*x)
changed=0
for i,p in enumerate(coords):
 x=abs(p.x);r,g,b=cols[i]
 if not(.18<x and .30<p.z<.81 and p.y<.10) or g>r*1.08 and g>b*1.03:continue
 side='Left' if p.x>0 else 'Right';arm=smooth(.19,.28,x);lower=smooth(.29,.385,x);hand=smooth(.40,.47,x)
 new={'Chest':1-arm,side+'UpperArm':arm*(1-lower),side+'LowerArm':arm*lower*(1-hand),side+'Hand':arm*lower*hand}
 for gg in list(body.data.vertices[i].groups):body.vertex_groups[gg.group].remove([i])
 for n,ww in new.items():
  if ww>1e-6:body.vertex_groups[n].add([i],ww,'REPLACE')
 changed+=1
rig.animation_data.action=action;out=root/'candidates/cat_chain';out.mkdir(exist_ok=True);bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('CHAIN_SKIN',changed)
