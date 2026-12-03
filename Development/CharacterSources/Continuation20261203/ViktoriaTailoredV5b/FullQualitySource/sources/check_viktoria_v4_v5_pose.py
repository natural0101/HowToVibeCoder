"""One exact root-pose comparison. Geometry only; no visual acceptance claim."""
from pathlib import Path
import bpy,json,math
import numpy as np
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
BASE=Path(__file__).parent.parent/'models/candidates';reports=[]
for version in [4,5]:
 O=BASE/f'viktoria_tailored_modular_v{version}_20261203';bpy.ops.wm.open_mainfile(filepath=str(O/f'Viktoria_Tailored_Modular_v{version}.blend'));rig=bpy.data.objects['Armature'];rig.animation_data.action=None
 for b in rig.pose.bones:b.matrix_basis.identity()
 for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
  b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
 dg=bpy.context.evaluated_depsgraph_get();result={'version':version,'meshes':[]};jpoints=[];jfaces=[];spoints=[];sfaces=[]
 for name in ['Jacket_Body','Jacket_Sleeve_L','Jacket_Sleeve_R','Shirt_Body']:
  o=bpy.data.objects[name];ev=o.evaluated_get(dg);me=ev.to_mesh();old=np.array([v.co[:] for v in o.data.vertices]);new=np.array([v.co[:] for v in me.vertices]);o.data.calc_loop_triangles();tris=np.array([t.vertices[:] for t in o.data.loop_triangles]);matrices=np.zeros((len(old),3,3));groups={g.index:g.name for g in o.vertex_groups};ids={g:[] for g in groups};ws={g:[] for g in groups}
  for v in o.data.vertices:
   for g in v.groups:
    if g.weight>1e-8:ids[g.group].append(v.index);ws[g.group].append(g.weight)
  for g in groups:
   if not ids[g]:continue
   bone=rig.pose.bones[groups[g]];m=np.asarray((bone.matrix@bone.bone.matrix_local.inverted()).to_3x3());matrices[np.array(ids[g])]+=np.array(ws[g])[:,None,None]*m[None,:,:]
  originalNormals=np.cross(old[tris[:,1]]-old[tris[:,0]],old[tris[:,2]]-old[tris[:,0]]);normals=np.cross(new[tris[:,1]]-new[tris[:,0]],new[tris[:,2]]-new[tris[:,0]])
  expected=np.einsum('nij,nj->ni',matrices[tris].mean(axis=1),originalNormals);dot=np.einsum('ni,ni->n',normals,expected);centers=old[tris].mean(axis=1);region=(abs(centers[:,0])>.11)&(abs(centers[:,0])<.28)&(centers[:,2]>1.17)&(centers[:,2]<1.46)
  bad=centers[dot<-1e-14]
  result['meshes'].append({'name':name,'invertedTriangles':int(sum(dot<-1e-14)),'axillaInvertedTriangles':int(sum((dot<-1e-14)&region)),'invertedBounds':[bad.min(axis=0).tolist(),bad.max(axis=0).tolist()] if len(bad) else None})
  pts,fs=(spoints,sfaces) if name=='Shirt_Body' else (jpoints,jfaces);offset=len(pts);pts.extend([Vector(v) for v in new]);fs.extend([tuple(int(i)+offset for i in t) for t in tris]);ev.to_mesh_clear()
 jt=BVHTree.FromPolygons(jpoints,jfaces,all_triangles=True);st=BVHTree.FromPolygons(spoints,sfaces,all_triangles=True);penetrations=[]
 for sg in [-1,1]:
  for x in np.linspace(.11,.25,71):
   for z in np.linspace(1.19,1.44,91):
    p=Vector((sg*x,-.5,z));j=jt.ray_cast(p,Vector((0,1,0)),1)[0];s=st.ray_cast(p,Vector((0,1,0)),1)[0]
    if j is not None and s is not None and s.y<j.y-.0005:penetrations.append((float(sg*x),float(z),float((j.y-s.y)*1000)))
 result['shirtOutsideJacketSamples']=len(penetrations);result['maxShirtProtrusionMm']=max((p[2] for p in penetrations),default=0);result['worstSamples']=sorted(penetrations,key=lambda p:-p[2])[:10]
 (O/'root_pose_geometry_check.json').write_text(json.dumps(result,indent=2));reports.append(result)
print(json.dumps(reports))
