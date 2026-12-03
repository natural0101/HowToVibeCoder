from pathlib import Path
import bpy,bmesh,numpy as np,json,math
from mathutils import Vector,Quaternion
s=Path(__file__).parent;o=s.parents[1]/'models/candidates/viktoria_layer_fit_v10c_lods_20261203';rows=[];shells=[]
for lod in [1,2]:
 bpy.ops.wm.open_mainfile(filepath=str(o/f'Viktoria_LOD{lod}_Idle.blend'));rig=bpy.data.objects['Armature'];action=rig.animation_data.action
 for name in ['Jacket_Collar','Shirt_Cuff_L','Shirt_Cuff_R']:
  bm=bmesh.new();bm.from_mesh(bpy.data.objects[name].data);shells.append({'lod':lod,'name':name,'nonManifoldEdges':sum(not e.is_manifold for e in bm.edges),'looseVertices':sum(not v.link_faces for v in bm.verts)});bm.free()
 for phase in [1,19,37,55,73,'extreme','wrist_flex30','wrist_extend30','wrist_twist25']:
  if isinstance(phase,int):rig.animation_data.action=action;bpy.context.scene.frame_set(phase)
  else:
   rig.animation_data.action=None
   for bone in rig.pose.bones:bone.matrix_basis.identity()
   if phase=='extreme':
    for name,angle,world in [('Head',35,(0,0,1)),('LeftUpperArm',-45,(1,0,0)),('LeftLowerArm',-30,(1,0,0)),('RightUpperArm',-20,(1,0,0))]:
     bone=rig.pose.bones[name];axis=bone.matrix.to_3x3().inverted()@Vector(world);bone.rotation_mode='QUATERNION';bone.rotation_quaternion=Quaternion(axis,math.radians(angle));bpy.context.view_layer.update()
   else:
    for side in ['Left','Right']:
     bone=rig.pose.bones[side+'Hand'];bone.rotation_mode='QUATERNION';bone.rotation_quaternion=Quaternion(Vector((0,1,0)) if phase=='wrist_twist25' else Vector((1,0,0)),math.radians(30 if phase=='wrist_flex30' else -30 if phase=='wrist_extend30' else 25))
  bpy.context.view_layer.update();dg=bpy.context.evaluated_depsgraph_get()
  for name in ['Jacket_Body','Jacket_Collar','Hand_L','Hand_R','Shirt_Cuff_L','Shirt_Cuff_R']:
   obj=bpy.data.objects[name];ev=obj.evaluated_get(dg);mesh=ev.to_mesh();posed=np.asarray([v.co[:] for v in mesh.vertices]);ev.to_mesh_clear();obj.data.calc_loop_triangles();rest=np.asarray([v.co[:] for v in obj.data.vertices]);ids=np.array([t.vertices[:] for t in obj.data.loop_triangles]);mat=np.zeros((len(rest),3,3));invalid=0
   for v in obj.data.vertices:
    invalid+=int(abs(sum(g.weight for g in v.groups)-1)>1e-5 or not 1<=sum(g.weight>1e-8 for g in v.groups)<=4)
    for g in v.groups:
     bone=rig.pose.bones[obj.vertex_groups[g.group].name];mat[v.index]+=g.weight*np.asarray((bone.matrix@bone.bone.matrix_local.inverted()).to_3x3())
   n=np.cross(rest[ids[:,1]]-rest[ids[:,0]],rest[ids[:,2]]-rest[ids[:,0]]);p=np.cross(posed[ids[:,1]]-posed[ids[:,0]],posed[ids[:,2]]-posed[ids[:,0]]);expected=np.einsum('tij,tj->ti',mat[ids].mean(axis=1),n);bad=np.flatnonzero(np.einsum('ti,ti->t',p,expected)<-1e-14);rows.append({'lod':lod,'phase':phase,'module':name,'invertedTriangles':len(bad),'invalidSkinVertices':invalid})
passed=all(r['invertedTriangles']==r['invalidSkinVertices']==0 for r in rows) and all(r['nonManifoldEdges']==r['looseVertices']==0 for r in shells)
report={'status':'FAR_LOD_CHANGED_MODULE_POSE_AND_SHELL_PASS' if passed else 'FAR_LOD_CHECK_FAIL','rows':rows,'shells':shells};(o/'far_lod_pose_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps({'status':report['status'],'checks':len(rows),'shells':shells,'failures':[r for r in rows if r['invertedTriangles'] or r['invalidSkinVertices']]}));assert passed
