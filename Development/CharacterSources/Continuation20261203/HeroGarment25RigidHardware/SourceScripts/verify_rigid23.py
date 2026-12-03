"""CPU rigid versus single-bone support proof. No source mutation."""
from pathlib import Path
import bpy,json,math,numpy as np
from mathutils import Vector,Matrix,Quaternion
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'review_r7/Hero_Garment23_Neutral.blend'))
rig=bpy.data.objects['Armature'];basis=json.loads((O/'review_r7/bone_basis.json').read_text());attachments=json.loads((O/'review_r7/button_attachments.json').read_text())['attachments'];body=bpy.data.objects['MODULE_JacketBody'];body.data.calc_loop_triangles();tris=[t.vertices[:] for t in body.data.loop_triangles]
rest={r['module']:[v.co.copy() for v in bpy.data.objects[r['module']].data.vertices] for r in attachments}
rows=[]
for pitch,spine in [(p,0) for p in [-45,-30,-15,0,15,30,45]]+[(0,-20),(0,20),(45,20),(-45,-20)]:
 for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
 for bn,ang in [('Chest',pitch),('Spine',spine)]:
  b=rig.pose.bones[bn];axis=b.bone.matrix_local.inverted().to_3x3()@Vector((1,0,0));b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,math.radians(ang))
 bpy.context.view_layer.update();ev=body.evaluated_get(bpy.context.evaluated_depsgraph_get());points=[v.co.copy() for v in ev.data.vertices];tree=BVHTree.FromPolygons(points,tris,all_triangles=True)
 for r in attachments:
  a,b,c=[points[i] for i in r['vertexIds']];x=(b-a).normalized();z=x.cross(c-a).normalized();y=z.cross(x);posed=Matrix((x,y,z)).transposed().to_4x4();posed.translation=sum((p*k for p,k in zip([a,b,c],r['barycentric'])),Vector());delta=posed@Matrix(r['restFrame']).inverted()
  coords=[delta@p for p in rest[r['module']]];clear=[]
  for p in coords:
   h,n,ti,d=tree.find_nearest(p);clear.append((p-h).dot(n))
  shapeError=max(abs((coords[e.vertices[0]]-coords[e.vertices[1]]).length-(rest[r['module']][e.vertices[0]]-rest[r['module']][e.vertices[1]]).length) for e in bpy.data.objects[r['module']].data.edges)
  center=sum(rest[r['module']],Vector())/len(coords);want=delta@center;drifts={}
  for bn in ['Spine','Chest']:
   bone=rig.pose.bones[bn];rigid=bone.matrix@bone.bone.matrix_local.inverted();drifts[bn]=(rigid@center-want).length
  rows.append({'pitch':pitch,'spine':spine,'module':r['module'],'frameDeterminant':posed.to_3x3().determinant(),'shapeEdgeErrorMaxM':shapeError,'surfaceClearanceRangeM':[min(clear),max(clear)],'singleBoneCenterDriftM':drifts})
  assert shapeError<2e-6
report={'status':'RIGID_FRAME_SHAPE_NUMERIC_PASS_VISUAL_AND_RUNTIME_PENDING','evaluations':len(rows),'perFrameSupportVertices':9,'wholeMeshBakeRequired':False,'rows':rows}
(O/'rigid23_verification.json').write_text(json.dumps(report,indent=2))
for n in rest:
 rr=[r for r in rows if r['module']==n];print(n,'shapeMax',max(r['shapeEdgeErrorMaxM'] for r in rr),'clearanceMin',min(r['surfaceClearanceRangeM'][0] for r in rr),'singlebone', {bn:max(r['singleBoneCenterDriftM'][bn] for r in rr) for bn in ['Spine','Chest']})
