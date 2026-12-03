from pathlib import Path
import bpy,numpy as np,json,math
from mathutils import Vector,Quaternion
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;o=s.parent.parent/'models/candidates/viktoria_inner_shirt_fit_v11d_lods_20261203';bpy.ops.wm.open_mainfile(filepath=str(o/'Viktoria_LOD1_Idle.blend'));rig=bpy.data.objects['Armature'];collar=bpy.data.objects['Shirt_Body'];body=bpy.data.objects['Jacket_Body'];rows=[]
for phase in [1,19,37,55,73,'extreme']:
 if phase=='extreme':
  rig.animation_data.action=None
  for bone in rig.pose.bones:bone.matrix_basis.identity()
  for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
   bone=rig.pose.bones[name];axis=bone.matrix.to_3x3().inverted()@Vector(world);bone.rotation_mode='QUATERNION';bone.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
 else:bpy.context.scene.frame_set(phase)
 dg=bpy.context.evaluated_depsgraph_get();ev=collar.evaluated_get(dg);mesh=ev.to_mesh();posed=np.asarray([v.co[:] for v in mesh.vertices]);ev.to_mesh_clear();collar.data.calc_loop_triangles();rest=np.asarray([v.co[:] for v in collar.data.vertices]);ids=np.array([t.vertices[:] for t in collar.data.loop_triangles]);mat=np.zeros((len(rest),3,3))
 for v in collar.data.vertices:
  for g in v.groups:
   bone=rig.pose.bones[collar.vertex_groups[g.group].name];mat[v.index]+=g.weight*np.asarray((bone.matrix@bone.bone.matrix_local.inverted()).to_3x3())
 n=np.cross(rest[ids[:,1]]-rest[ids[:,0]],rest[ids[:,2]]-rest[ids[:,0]]);p=np.cross(posed[ids[:,1]]-posed[ids[:,0]],posed[ids[:,2]]-posed[ids[:,0]]);expected=np.einsum('tij,tj->ti',mat[ids].mean(axis=1),n);bad=np.flatnonzero(np.einsum('ti,ti->t',p,expected)<-1e-14)
 gaps={}
 rows.append({'phase':phase,'shirtInvertedTriangles':len(bad),'collarRailSignedNearestSurface':gaps})
(o/'lod1_shirt_deformation_receipt.json').write_text(json.dumps({'status':'CPU_POSE_PASS' if all(r['shirtInvertedTriangles']==0 for r in rows) else 'CPU_POSE_FAIL','rows':rows},indent=2));print(json.dumps(rows,indent=2));assert all(r['shirtInvertedTriangles']==0 for r in rows)
