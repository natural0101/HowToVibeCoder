"""Correct button seating using only local outward facing front panel support."""
from pathlib import Path
import bpy,json,math,collections,hashlib,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r5/Hero_Garment21_Neutral.blend'))
body=bpy.data.objects['MODULE_JacketBody'];me=body.data;me.calc_loop_triangles()
tri=[tuple(t.vertices) for t in me.loop_triangles if t.normal.y<-.4 and abs(t.center.x+.0094)<.035 and abs(t.center.z-1.0122)<.035]
tree=BVHTree.FromPolygons([v.co for v in me.vertices],tri,all_triangles=True)
button=bpy.data.objects['MODULE_Button_9'];old=[v.co.copy() for v in button.data.vertices]
center=sum(old,Vector())/len(old);p,n,ti,d=tree.find_nearest(center)
points=np.array([v[: ] for v in old]);values,vectors=np.linalg.eigh(np.cov(points.T));axis=Vector(vectors[:,0]);axis=-axis if axis.y>0 else axis
rotation=axis.rotation_difference(n);rel=[rotation@(v-center) for v in old]
# Seat the rear extremity against front cloth with 0.5mm fastening clearance.
newcenter=p+n*(.0005-min(r.dot(n) for r in rel))
for vertex,r in zip(button.data.vertices,rel):vertex.co=newcenter+r
# Minor cloth curvature may enter the rigid back. Move rigidly along normal by
# the exact deepest deficit; all dimensions and shape remain unchanged.
def support(co):
 h,nn,ti,dd=tree.find_nearest(co);return h,nn,ti,(co-h).dot(nn)
def bary(q,a,b,c):
 u=b-a;v=c-a;w=q-a;d=u.dot(u)*v.dot(v)-u.dot(v)**2
 s=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/d;t=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/d
 return [1-s-t,s,t]
def weights(p,ti):
 w=collections.defaultdict(float)
 for vi,k in zip(tri[ti],bary(p,*[me.vertices[i].co for i in tri[ti]])):
  for g in me.vertices[vi].groups:w[body.vertex_groups[g.group].name]+=k*g.weight
 return w
for _ in range(2):
 deficit=max(0,.0005-min(support(v.co)[3] for v in button.data.vertices))
 for vertex in button.data.vertices:vertex.co+=n*deficit
for vertex in button.data.vertices:
 p1,n1,ti1,d1=support(vertex.co);w=weights(p1,ti1)
 for g in list(vertex.groups):button.vertex_groups[g.group].remove([vertex.index])
 for bn,value in w.items():
  if value>1e-8:button.vertex_groups[bn].add([vertex.index],value,'REPLACE')
clearance=[support(v.co)[3] for v in button.data.vertices];assert min(clearance)>.00049
file=O/'Hero_Garment22_Neutral.blend';bpy.ops.wm.save_as_mainfile(filepath=str(file))
report={'status':'STAGED_ROOT_FRESH_PIXELS_REQUIRED','rigidRotationDegrees':math.degrees(rotation.angle),'neutralClearanceRange': [min(clearance),max(clearance)],'supportTriangles':len(tri),'supportScope':'Local outward-facing front panel only; no back surface ray leakage','sourceSha256':hashlib.sha256(file.read_bytes()).hexdigest()}
(O/'button22_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
