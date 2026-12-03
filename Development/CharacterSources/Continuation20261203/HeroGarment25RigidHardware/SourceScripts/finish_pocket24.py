"""Correct authored welt thickness, retaining both physical pocket elements."""
from pathlib import Path
import bpy,json,collections,hashlib
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'review_r7/Hero_Garment23_Neutral.blend'))
body=bpy.data.objects['MODULE_JacketBody'];me=body.data;me.calc_loop_triangles();tris=[t.vertices[:] for t in me.loop_triangles];tree=BVHTree.FromPolygons([v.co for v in me.vertices],tris,all_triangles=True);pocket=bpy.data.objects['MODULE_BreastPocket']
def bary(p,a,b,c):
 u=b-a;v=c-a;w=p-a;d=u.dot(u)*v.dot(v)-u.dot(v)**2
 s=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/d;t=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/d
 return [1-s-t,s,t]
before=[];after=[]
for vertex in pocket.data.vertices:
 p,n,ti,d=tree.find_nearest(vertex.co);signed=(vertex.co-p).dot(n);before.append(signed)
 # 7.7mm generated flange becomes at most1.93mm layered fabric. Preserve
 # tangential silhouette, shared seam vertices and the authored slit topology.
 vertex.co-=n*(signed*.75)
 p,n,ti,d=tree.find_nearest(vertex.co);after.append((vertex.co-p).dot(n));w=collections.defaultdict(float)
 for vi,k in zip(tris[ti],bary(p,*[me.vertices[i].co for i in tris[ti]])):
  for g in me.vertices[vi].groups:w[body.vertex_groups[g.group].name]+=k*g.weight
 for g in list(vertex.groups):pocket.vertex_groups[g.group].remove([vertex.index])
 for bn,value in w.items():
  if value>1e-8:pocket.vertex_groups[bn].add([vertex.index],value,'REPLACE')
file=O/'Hero_Garment24_Neutral.blend';bpy.ops.wm.save_as_mainfile(filepath=str(file))
report={'status':'STAGED_FRESH_ROOT_POCKET_PIXELS_PENDING','sourceSha256':hashlib.sha256(file.read_bytes()).hexdigest(),'scope':'Only MODULE_BreastPocket positions along support normals and barycentric support skin; two connected physical welt pieces, faces, UV and material preserved','beforeSignedClearanceM':[min(before),max(before)],'afterSignedClearanceM':[min(after),max(after)]}
(O/'pocket24_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
