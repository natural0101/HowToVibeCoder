"""Adaptive local curvature restoration for the one reduced elbow triangle.
The source skin and rest surface define new points; no global mesh change.
"""
from pathlib import Path
import bpy,bmesh,json,math
import numpy as np
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
BASE=Path(__file__).parent.parent/'models/candidates';O=BASE/'viktoria_optimized_v5a_20261203';SOURCE=BASE/'viktoria_tailored_modular_v5_20261203';name='Jacket_Sleeve_L'
bpy.ops.wm.open_mainfile(filepath=str(SOURCE/'Viktoria_Tailored_Modular_v5.blend'));source=bpy.data.objects[name];source.data.calc_loop_triangles();P=[v.co.copy() for v in source.data.vertices];T=[tuple(t.vertices) for t in source.data.loop_triangles];W=[{source.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8} for v in source.data.vertices];tree=BVHTree.FromPolygons(P,T,all_triangles=True)
bpy.ops.wm.open_mainfile(filepath=str(O/'Viktoria_LOD0.blend'));rig=bpy.data.objects['Armature'];action=rig.animation_data.action;rig.animation_data.action=None
for b in rig.pose.bones:b.matrix_basis.identity()
for bone,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
 b=rig.pose.bones[bone];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
o=bpy.data.objects[name];o.data.calc_loop_triangles();dg=bpy.context.evaluated_depsgraph_get();ev=o.evaluated_get(dg);me=ev.to_mesh();old=np.array([v.co[:] for v in o.data.vertices]);new=np.array([v.co[:] for v in me.vertices]);tris=np.array([t.vertices[:] for t in o.data.loop_triangles]);matrices=np.zeros((len(old),3,3))
for v in o.data.vertices:
 for g in v.groups:
  b=rig.pose.bones[o.vertex_groups[g.group].name];matrices[v.index]+=g.weight*np.asarray((b.matrix@b.bone.matrix_local.inverted()).to_3x3())
originalNormals=np.cross(old[tris[:,1]]-old[tris[:,0]],old[tris[:,2]]-old[tris[:,0]]);normals=np.cross(new[tris[:,1]]-new[tris[:,0]],new[tris[:,2]]-new[tris[:,0]]);expected=np.einsum('nij,nj->ni',matrices[tris].mean(axis=1),originalNormals);dot=np.einsum('ni,ni->n',normals,expected);bad={o.data.loop_triangles[i].polygon_index for i in np.flatnonzero(dot<-1e-14)};ev.to_mesh_clear();assert 0<len(bad)<10,bad
for b in rig.pose.bones:b.matrix_basis.identity()
rig.animation_data.action=action;bpy.context.scene.frame_set(1)
oldnorm={tuple(round(x,8) for x in v.co):v.normal.copy() for v in o.data.vertices};bm=bmesh.new();bm.from_mesh(o.data);bm.faces.ensure_lookup_table();before={tuple(v.co) for v in bm.verts};edges={e for i in bad for e in bm.faces[i].edges};bmesh.ops.subdivide_edges(bm,edges=list(edges),cuts=1,use_grid_fill=True);newverts=[v for v in bm.verts if tuple(v.co) not in before]
assert len(newverts)<20,len(newverts)
for v in newverts:v.co=tree.find_nearest(v.co)[0]
newCoordinates={tuple(v.co) for v in newverts}
bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(o.data);bm.free();o.data.update()
for v in o.data.vertices:
 if tuple(v.co) not in newCoordinates:continue
 for group in list(v.groups):o.vertex_groups[group.group].remove([v.index])
 p,n,ti,d=tree.find_nearest(v.co);ids=T[ti];a,b,c=[P[i] for i in ids];u=b-a;vv=c-a;w=p-a;den=u.dot(u)*vv.dot(vv)-u.dot(vv)**2
 if abs(den)<1e-16:factors=[1.,0.,0.]
 else:
  bb=(vv.dot(vv)*w.dot(u)-u.dot(vv)*w.dot(vv))/den;cc=(u.dot(u)*w.dot(vv)-u.dot(vv)*w.dot(u))/den;factors=[max(0.,1-bb-cc),max(0.,bb),max(0.,cc)]
 weights={}
 for i,factor in zip(ids,factors):
  for bone,wgt in W[i].items():weights[bone]=weights.get(bone,0)+wgt*factor
 vals=sorted(weights.items(),key=lambda x:-x[1])[:4];total=sum(w for n,w in vals)
 for bone,wgt in vals:
  if wgt>1e-8:o.vertex_groups[bone].add([v.index],wgt/total,'REPLACE')
o.data.normals_split_custom_set_from_vertices([oldnorm.get(tuple(round(x,8) for x in v.co),v.normal) for v in o.data.vertices])
bpy.ops.wm.save_as_mainfile(filepath=str(O/'Viktoria_LOD0.blend'));report={'module':name,'refinedFaces':sorted(bad),'newVertices':len(newverts),'method':'local midpoint projection to immutable v5 surface and exact source barycentric skin transfer','restSourceUnchanged':True};(O/'lod0_bend_refinement.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
