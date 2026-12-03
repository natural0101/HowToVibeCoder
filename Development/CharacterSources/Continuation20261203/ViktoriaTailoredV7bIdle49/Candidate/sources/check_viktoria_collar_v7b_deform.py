from pathlib import Path
import bpy,json,math,numpy as np
from mathutils import Vector,Quaternion
O=Path(__file__).parent.parent/'models/candidates/viktoria_collar_v7b_20261203';rows=[]
for lod in [0,1,2]:
 bpy.ops.wm.open_mainfile(filepath=str(O/f'Viktoria_LOD{lod}_Idle.blend'));rig=bpy.data.objects['Armature'];rig.animation_data.action=None
 for b in rig.pose.bones:b.matrix_basis.identity()
 for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
  b=rig.pose.bones[name];axis=b.matrix.to_3x3().inverted()@Vector(world);b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
 dg=bpy.context.evaluated_depsgraph_get();modules=[]
 for name in ['Jacket_Body','Jacket_Collar','Jacket_Sleeve_L','Jacket_Sleeve_R','viktoria_HeadSkin']:
  o=bpy.data.objects[name];o.data.calc_loop_triangles();rest=np.asarray([v.co[:] for v in o.data.vertices]);ids=np.array([t.vertices[:] for t in o.data.loop_triangles]);ev=o.evaluated_get(dg);me=ev.to_mesh();posed=np.asarray([v.co[:] for v in me.vertices]);ev.to_mesh_clear();mat=np.zeros((len(rest),3,3))
  for v in o.data.vertices:
   for g in v.groups:
    b=rig.pose.bones[o.vertex_groups[g.group].name];mat[v.index]+=g.weight*np.asarray((b.matrix@b.bone.matrix_local.inverted()).to_3x3())
  n=np.cross(rest[ids[:,1]]-rest[ids[:,0]],rest[ids[:,2]]-rest[ids[:,0]]);p=np.cross(posed[ids[:,1]]-posed[ids[:,0]],posed[ids[:,2]]-posed[ids[:,0]]);expected=np.einsum('tij,tj->ti',mat[ids].mean(axis=1),n);badids=np.flatnonzero(np.einsum('ti,ti->t',p,expected)<-1e-14);bad=len(badids);modules.append({'name':name,'invertedTriangles':bad,'details':[{'triangle':int(i),'vertices':ids[i].tolist(),'rest':rest[ids[i]].tolist(),'area':float(np.linalg.norm(n[i])*.5)} for i in badids]})
 rows.append({'lod':lod,'pose':'Head35 LeftUpperArm-45 LeftLowerArm-30 RightUpperArm-20','modules':modules,'pass':all(m['invertedTriangles']==0 for m in modules)})
(O/'root_deform_cpu_check.json').write_text(json.dumps(rows,indent=2));print(rows);assert all(r['pass'] for r in rows)
