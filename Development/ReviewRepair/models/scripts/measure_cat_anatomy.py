import bpy,numpy as np,json
from pathlib import Path
root=Path(__file__).parents[1];bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(root/'backups/f2_employee_cat_teamlead.glb'));body=next(o for o in bpy.context.scene.objects if o.type=='MESH' and o.visible_get());p=np.array([tuple(body.matrix_world@v.co) for v in body.data.vertices]);
for x in [.21,.27,.34,.42]:
 q=p[(abs(p[:,0]-x)<.015)&(p[:,2]>.37)&(p[:,2]<.80)&(p[:,1]<.1)];print('ARM_SECTION',x,'N',len(q),'median',np.median(q,0).tolist(),'min',q.min(0).tolist(),'max',q.max(0).tolist())
for z in [.35,.55,.68,.85]:
 q=p[(abs(p[:,2]-z)<.015)&(abs(p[:,0])<.12)];print('CORE_SECTION',z,np.median(q,0).tolist(),q.min(0).tolist(),q.max(0).tolist())

for z in [.72,.68,.62,.58,.54,.50,.46]:
 q=p[(abs(p[:,2]-z)<.012)&(p[:,0]>.24)&(p[:,1]<0)];print("ZARM",z,np.median(q,0).tolist() if len(q) else [])
