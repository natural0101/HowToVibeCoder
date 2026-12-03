"""Coherent torso field and rigid-button support metadata; no runtime installation."""
from pathlib import Path
import bpy,json,math,collections,hashlib,struct,numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'review_r6/Hero_Garment22_Neutral.blend'))
rig=bpy.data.objects['Armature'];desc={b.name for b in rig.data.bones if b.name=='Chest' or any(a.name=='Chest' for a in b.parent_recursive)}
names=['MODULE_JacketBody','MODULE_ShirtTorso','MODULE_JacketSleeve_L','MODULE_JacketSleeve_R','MODULE_ShirtSleeve_L','MODULE_ShirtSleeve_R','MODULE_Lapel_L','MODULE_Lapel_R','MODULE_TieBlade','MODULE_TieKnot','MODULE_BreastPocket','MODULE_Pocket_L','MODULE_Pocket_R']
def smooth(a,b,z):
 t=max(0,min(1,(z-a)/(b-a)));return t*t*(3-2*t)
def weights(ob,v):return {ob.vertex_groups[g.group].name:g.weight for g in v.groups}
def field(co,w):
 strength=1-smooth(.15,.24,abs(co.x));upper=sum(v for bn,v in w.items() if bn in desc);lower=sum(v for bn,v in w.items() if bn not in desc);old=upper/(upper+lower);target=old*(1-strength)+smooth(.95,1.42,co.z)*strength
 out={bn:value*(target/upper if bn in desc and upper>1e-6 else (1-target)/lower if bn not in desc and lower>1e-6 else 0) for bn,value in w.items()}
 if upper<=1e-6:out['Chest']=target
 if lower<=1e-6:out['Spine']=1-target
 return out
def assign(ob,vi,w):
 for g in list(ob.data.vertices[vi].groups):ob.vertex_groups[g.group].remove([vi])
 total=sum(w.values())
 for bn,value in w.items():
  if value>1e-8:ob.vertex_groups.get(bn).add([vi],value/total,'REPLACE')
geometry={o.name:hashlib.sha256(b''.join(struct.pack('<3f',*v.co) for v in o.data.vertices)).hexdigest() for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')}
changes={}
for name in names:
 ob=bpy.data.objects[name];n=0
 for vertex in ob.data.vertices:
  old=weights(ob,vertex);new=field(vertex.co,old)
  if any(abs(old.get(bn,0)-new.get(bn,0))>1e-6 for bn in set(old)|set(new)):assign(ob,vertex.index,new);n+=1
 changes[name]=n
body=bpy.data.objects['MODULE_JacketBody'];me=body.data;me.calc_loop_triangles();tris=[tuple(t.vertices) for t in me.loop_triangles]
def bary(q,a,b,c):
 u=b-a;v=c-a;w=q-a;d=u.dot(u)*v.dot(v)-u.dot(v)**2
 s=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/d;t=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/d
 return [1-s-t,s,t]
def frame(points,bc):
 a,b,c=points;x=(b-a).normalized();z=x.cross(c-a).normalized();y=z.cross(x);m=Matrix((x,y,z)).transposed().to_4x4();m.translation=sum((p*k for p,k in zip(points,bc)),Vector());return m
attachments=[]
for name in ['MODULE_Button_7','MODULE_Button_8','MODULE_Button_9']:
 ob=bpy.data.objects[name];coords=[v.co.copy() for v in ob.data.vertices];center=sum(coords,Vector())/len(coords)
 ids=[i for i,t in enumerate(me.loop_triangles) if t.normal.y<-.4 and abs(t.center.x-center.x)<.035 and abs(t.center.z-center.z)<.035];patch=BVHTree.FromPolygons([v.co for v in me.vertices],[tris[i] for i in ids],all_triangles=True)
 p,n,localti,d=patch.find_nearest(center);ti=ids[localti];triangle=tris[ti]
 if name!='MODULE_Button_9':
  points=np.array([v[:] for v in coords]);vals,vecs=np.linalg.eigh(np.cov(points.T));axis=Vector(vecs[:,0]);axis=-axis if axis.y>0 else axis;r=axis.rotation_difference(n);rel=[r@(v-center) for v in coords]
  newcenter=p+n*(.0008-min(v.dot(n) for v in rel))
  for vertex,v in zip(ob.data.vertices,rel):vertex.co=newcenter+v
 center=sum((v.co for v in ob.data.vertices),Vector())/len(ob.data.vertices);p,n,localti,d=patch.find_nearest(center);ti=ids[localti];triangle=tris[ti];points=[me.vertices[i].co.copy() for i in triangle];bc=bary(p,*points);rest=frame(points,bc)
 attachments.append({'module':name,'supportModule':body.name,'triangleIndex':ti,'vertexIds':list(triangle),'barycentric':bc,'vertices':[{'position':list(me.vertices[i].co),'weights':weights(body,me.vertices[i])} for i in triangle],'restFrame':[list(row) for row in rest],'restObjectMatrix':[list(row) for row in ob.matrix_world]})
assert all(hashlib.sha256(b''.join(struct.pack('<3f',*v.co) for v in bpy.data.objects[name].data.vertices)).hexdigest()==sha for name,sha in geometry.items() if name not in ['MODULE_Button_7','MODULE_Button_8'])
# Full neutral garment/rest shape, neck, hands, cuffs, gun and rig preserved.
file=O/'Hero_Garment23_Neutral.blend';bpy.ops.wm.save_as_mainfile(filepath=str(file))
(O/'button_attachments23_blender.json').write_text(json.dumps({'version':1,'coordinateSystem':'Blender source world, metres','mode':'Prototype rigid triangle frames; runtime implementation still pending','attachments':attachments},indent=2))
report={'status':'STAGED_SOURCE_AND_RIGID_ATTACHMENT_PROTOTYPE_NOT_RUNTIME_READY','sourceSha256':hashlib.sha256(file.read_bytes()).hexdigest(),'field':{'zSmoothstep':[.95,1.42],'lateralFade':[.15,.24]},'changedSkinVertices':changes,'restGeometryUnchangedExceptRigidSeatingButtons7And8':True,'neckHandsCuffsRigUnchanged':True,'rigBones':len(rig.data.bones),'modules':len(geometry)}
(O/'torso23_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
