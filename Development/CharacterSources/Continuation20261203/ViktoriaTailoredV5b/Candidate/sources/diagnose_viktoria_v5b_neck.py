"""Targeted neck diagnosis: source vs optimized. No model edits or rendering."""
from pathlib import Path
import bpy,bmesh,json,math,collections
import numpy as np
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
BASE=Path(__file__).parent.parent/'models/candidates';OUT=BASE/'viktoria_optimized_v5b_20261203';reports=[]
paths=[('source_v5',BASE/'viktoria_tailored_modular_v5_20261203/Viktoria_Tailored_Modular_v5.blend')]+[(f'lod{l}',OUT/f'Viktoria_LOD{l}.blend') for l in [0,1,2]]
cam=Vector((.2,-3,1.61));target=Vector((0,.015,1.57));direction=(target-cam).normalized();rot=direction.to_track_quat('-Z','Y');right=rot@Vector((1,0,0));up=rot@Vector((0,1,0))
for label,path in paths:
 bpy.ops.wm.open_mainfile(filepath=str(path));rig=bpy.data.objects['Armature'];rig.animation_data.action=None
 for b in rig.pose.bones:b.matrix_basis.identity()
 for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
  b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
 o=bpy.data.objects['viktoria_HeadSkin'];o.data.calc_loop_triangles();dg=bpy.context.evaluated_depsgraph_get();ev=o.evaluated_get(dg);me=ev.to_mesh();old=np.array([v.co[:] for v in o.data.vertices]);new=np.array([v.co[:] for v in me.vertices]);tris=np.array([t.vertices[:] for t in o.data.loop_triangles]);matrices=np.zeros((len(old),3,3))
 for v in o.data.vertices:
  for g in v.groups:
   b=rig.pose.bones[o.vertex_groups[g.group].name];matrices[v.index]+=g.weight*np.asarray((b.matrix@b.bone.matrix_local.inverted()).to_3x3())
 n=np.cross(old[tris[:,1]]-old[tris[:,0]],old[tris[:,2]]-old[tris[:,0]]);nn=np.cross(new[tris[:,1]]-new[tris[:,0]],new[tris[:,2]]-new[tris[:,0]]);expected=np.einsum('nij,nj->ni',matrices[tris].mean(axis=1),n);dot=np.einsum('ni,ni->n',nn,expected);centers=old[tris].mean(axis=1);neck=centers[:,2]<1.565
 bm=bmesh.new();bm.from_mesh(o.data);boundary=[e for e in bm.edges if e.is_boundary and all(1.48<v.co.z<1.565 for v in e.verts)];boundaryData=[{'ids':[v.index for v in e.verts],'rest':[list(v.co) for v in e.verts],'posed':[new[v.index].tolist() for v in e.verts]} for e in boundary];bm.free()
 groups=collections.defaultdict(list)
 for i,p in enumerate(old):
  if 1.48<p[2]<1.565:groups[tuple(np.round(p,6))].append(i)
 gaps=[]
 for ids in groups.values():
  if len(ids)>1:
   gap=max(np.linalg.norm(new[i]-new[j]) for i in ids for j in ids);gaps.append(gap)
 tree=BVHTree.FromPolygons([Vector(v) for v in new],[tuple(t) for t in tris],all_triangles=True);samples=[]
 for y in [562,570,578,586,593]:
  for x in [525,528,531,534,537]:
   start=cam+right*((x+.5)/960-.5)*.65+up*(.5-(y+.5)/960)*.65;p,normal,ti,d=tree.ray_cast(start,direction,5)
   samples.append({'pixel':[x,y],'distance':d if p is not None else None,'normalDotRay':normal.dot(direction) if normal is not None else None,'triangle':ti,'point':list(p) if p is not None else None})
 reports.append({'label':label,'allHeadInvertedTriangles':int(sum(dot<-1e-14)),'neckInvertedTriangles':int(sum((dot<-1e-14)&neck)),'openNeckEdges':len(boundaryData),'openNeckEdgeData':boundaryData,'coincidentNeckGroups':len(gaps),'maxCoincidentNeckPosedGapMm':max(gaps,default=0)*1000,'samples':samples});ev.to_mesh_clear()
(OUT/'neck_diagnosis.json').write_text(json.dumps(reports,indent=2));print(json.dumps([{k:v for k,v in r.items() if k not in ['openNeckEdgeData','samples']} for r in reports]));print('RAYS',json.dumps([{'label':r['label'],'samples':[s for s in r['samples'] if s['pixel'][0]==531]} for r in reports]))

