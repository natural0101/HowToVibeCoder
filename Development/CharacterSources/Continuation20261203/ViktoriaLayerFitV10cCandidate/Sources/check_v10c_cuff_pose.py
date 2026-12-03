from pathlib import Path
import bpy,numpy as np,json,math
from mathutils import Vector,Quaternion
s=Path(__file__).parent;o=s.parent.parent/'models/candidates/viktoria_layer_fit_v10c_20261203';bpy.ops.wm.open_mainfile(filepath=str(o/'Viktoria_LOD0_Idle.blend'));rig=bpy.data.objects['Armature'];rig.animation_data.action=None;rows=[]
for phase in ['wrist_flex30','wrist_extend30','wrist_twist25']:
 for bone in rig.pose.bones:bone.matrix_basis.identity()
 for side in ['Left','Right']:
  bone=rig.pose.bones[side+'Hand'];bone.rotation_mode='QUATERNION';axis=Vector((1,0,0)) if phase!='wrist_twist25' else Vector((0,1,0));angle=30 if phase=='wrist_flex30' else -30 if phase=='wrist_extend30' else 25;bone.rotation_quaternion=Quaternion(axis,math.radians(angle))
 bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
 for name in ['Shirt_Cuff_L','Shirt_Cuff_R']:
  obj=bpy.data.objects[name];ev=obj.evaluated_get(dg);mesh=ev.to_mesh();posed=np.asarray([v.co[:] for v in mesh.vertices]);ev.to_mesh_clear();obj.data.calc_loop_triangles();rest=np.asarray([v.co[:] for v in obj.data.vertices]);ids=np.array([t.vertices[:] for t in obj.data.loop_triangles]);mat=np.zeros((len(rest),3,3));invalid=0
  for v in obj.data.vertices:
   invalid+=int(abs(sum(g.weight for g in v.groups)-1)>1e-5 or len([g for g in v.groups if g.weight>1e-8])>4)
   for g in v.groups:
    bone=rig.pose.bones[obj.vertex_groups[g.group].name];mat[v.index]+=g.weight*np.asarray((bone.matrix@bone.bone.matrix_local.inverted()).to_3x3())
  n=np.cross(rest[ids[:,1]]-rest[ids[:,0]],rest[ids[:,2]]-rest[ids[:,0]]);p=np.cross(posed[ids[:,1]]-posed[ids[:,0]],posed[ids[:,2]]-posed[ids[:,0]]);expected=np.einsum('tij,tj->ti',mat[ids].mean(axis=1),n);bad=np.flatnonzero(np.einsum('ti,ti->t',p,expected)<-1e-14);rows.append({'phase':phase,'module':name,'invertedTriangles':len(bad),'invalidSkinVertices':invalid})
report={'status':'CUFF_WRIST_POSES_PASS' if all(r['invertedTriangles']==r['invalidSkinVertices']==0 for r in rows) else 'CUFF_WRIST_POSES_FAIL','rows':rows};(o/'cuff_pose_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2));assert report['status'].endswith('_PASS')
