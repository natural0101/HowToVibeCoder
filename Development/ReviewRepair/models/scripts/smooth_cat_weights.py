import bpy,numpy as np
from pathlib import Path
from mathutils.kdtree import KDTree
root=Path(__file__).parents[1];name='f2_employee_cat_teamlead'
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'candidates/cat_cloth'/(name+'.glb')))
body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');action=rig.animation_data.action;rig.animation_data.action=None
for pb in rig.pose.bones:pb.matrix_basis.identity()
bpy.context.view_layer.update();coords=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);n=len(coords);W=np.zeros((n,len(body.vertex_groups)),dtype=np.float32)
for v in body.data.vertices:
 for g in v.groups:W[v.index,g.group]=g.weight
kd=KDTree(n)
for i,p in enumerate(coords):kd.insert(p,i)
kd.balance();sel=np.flatnonzero((abs(coords[:,0])>.14)&(abs(coords[:,0])<.40)&(coords[:,2]>.49)&(coords[:,2]<.85));neighbors=np.array([[j for _,j,d in kd.find_n(coords[i],32)] for i in sel]);strength=np.minimum(np.clip((abs(coords[sel,0])-.14)/.04,0,1),np.clip((.40-abs(coords[sel,0]))/.04,0,1))*.75
for it in range(55):W[sel]=W[sel]*(1-strength[:,None])+W[neighbors].mean(1)*strength[:,None]
for i in sel:
 weights=W[i];best=weights.argsort()[-4:];weights[~np.isin(np.arange(len(weights)),best)]=0;weights/=max(weights.sum(),1e-8)
 for g in list(body.data.vertices[i].groups):body.vertex_groups[g.group].remove([int(i)])
 for j in best:
  if weights[j]>1e-5:body.vertex_groups[int(j)].add([int(i)],float(weights[j]),'REPLACE')
rig.animation_data.action=action
out=root/'candidates/cat_smooth';out.mkdir(exist_ok=True);bpy.ops.object.select_all(action='DESELECT');body.select_set(True);rig.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out/(name+'.glb')),export_format='GLB',use_selection=True,export_animations=True,export_force_sampling=True);print('SMOOTHED',len(sel))
