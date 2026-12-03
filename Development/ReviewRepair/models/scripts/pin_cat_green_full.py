import bpy,sys,numpy as np
from pathlib import Path
from mathutils.kdtree import KDTree
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_anatomy_heat'/(name+'.glb')))
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
action=rig.animation_data.action;rig.animation_data.action=None
for p in rig.pose.bones:p.matrix_basis.identity()
bpy.context.view_layer.update();coords=[body.matrix_world@v.co for v in body.data.vertices]
pbs=next(n for n in body.data.materials[0].node_tree.nodes if n.type=='BSDF_PRINCIPLED');tex=pbs.inputs['Base Color'].links[0].from_node.image;w,h=tex.size
pixels=np.empty(w*h*4,dtype=np.float32);tex.pixels.foreach_get(pixels);pixels=pixels.reshape(h,w,4);colors=np.zeros((len(coords),3));count=np.zeros(len(coords))
for loop,uv in zip(body.data.loops,body.data.uv_layers.active.data):
 colors[loop.vertex_index]+=pixels[int(uv.uv.y*h)%h,int(uv.uv.x*w)%w,:3];count[loop.vertex_index]+=1
colors/=np.maximum(1,count)[:,None]
seeds=[i for i,(p,c) in enumerate(zip(coords,colors)) if .33<p.z<.80 and c[1]>c[0]*1.12 and c[1]>c[2]*1.04]
kd=KDTree(len(seeds))
for j,i in enumerate(seeds):kd.insert(coords[i],i)
kd.balance();changed=0
for i,p in enumerate(coords):
 r,g,b=colors[i]
 _,_,d=kd.find(p)
 strength=1.0 if .32<p.z<.81 and g>r*1.12 and g>b*1.04 else 0.0
 strength=max(strength,max(0,1-d/.018)) if .33<p.z<.81 else 0
 if abs(p.x)<.14 and .39<p.z<.64:strength=max(strength,max(0,min(1,(.67-p.z)/.06)))
 if strength<=0:continue
 old={body.vertex_groups[g.group].name:g.weight for g in body.data.vertices[i].groups}
 t=max(0,min(1,(p.z-.43)/.23));new={n:ww*(1-strength) for n,ww in old.items()}
 new['Hips']=new.get('Hips',0)+(1-t)*strength;new['Chest']=new.get('Chest',0)+t*strength
 for g in list(body.data.vertices[i].groups):body.vertex_groups[g.group].remove([i])
 for n,ww in new.items():
  if ww>1e-5:body.vertex_groups[n].add([i],ww,'REPLACE')
 changed+=1
bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=body;bpy.ops.object.vertex_group_limit_total(limit=4);bpy.ops.object.vertex_group_normalize_all(lock_active=False)
rig.animation_data.action=action
out=root/'candidates/cat_green_full';out.mkdir(exist_ok=True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True)
print('PINNED_CLOTH',changed)




