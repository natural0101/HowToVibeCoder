import bpy,numpy as np
from pathlib import Path
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_anatomy_heat'/(name+'.glb')));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=[body.matrix_world@v.co for v in body.data.vertices];tex=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED').inputs['Base Color'].links[0].from_node.image;w,h=tex.size;px=np.empty(w*h*4,dtype=np.float32);tex.pixels.foreach_get(px);px=px.reshape(h,w,4);cols=np.zeros((len(coords),3));ct=np.zeros(len(coords))
for loop,uv in zip(body.data.loops,body.data.uv_layers.active.data):cols[loop.vertex_index]+=px[int(uv.uv.y*h)%h,int(uv.uv.x*w)%w,:3];ct[loop.vertex_index]+=1
cols/=np.maximum(1,ct)[:,None];changed=0
for i,p in enumerate(coords):
 r,g,b=cols[i];green=g>r*1.1 and g>b*1.03
 if not(.32<p.z<.81 and (green or abs(p.x)<.14)):continue
 old={body.vertex_groups[gg.group].name:gg.weight for gg in body.data.vertices[i].groups};new={}
 for n,ww in old.items():
  if any(k in n for k in ['UpperArm','LowerArm','Hand','Shoulder']):
   t=max(0,min(1,(p.z-.60)/.12)) if green else 0;side='Left' if p.x>0 else 'Right';new[side+'Shoulder']=new.get(side+'Shoulder',0)+ww*t;new['Chest']=new.get('Chest',0)+ww*(1-t)
  else:new[n]=new.get(n,0)+ww
 if new==old:continue
 for gg in list(body.data.vertices[i].groups):body.vertex_groups[gg.group].remove([i])
 for n,ww in new.items():
  if ww>1e-6:body.vertex_groups[n].add([i],ww,'REPLACE')
 changed+=1
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=body;bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False);rig.animation_data.action=action;out=root/'candidates/cat_clavicle';out.mkdir(exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('CLAVICLE_SKIN',changed)
