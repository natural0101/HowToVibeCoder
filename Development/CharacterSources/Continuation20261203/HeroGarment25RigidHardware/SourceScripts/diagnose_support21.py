from pathlib import Path
import bpy,json,math,collections
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O/'review_r4/Hero_Garment20_Neutral.blend'))
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE')
body=bpy.data.objects['MODULE_JacketBody'];body.data.calc_loop_triangles()
tri=[tuple(t.vertices) for t in body.data.loop_triangles]
tree=BVHTree.FromPolygons([v.co for v in body.data.vertices],tri,all_triangles=True)
def bary(p,a,b,c):
 u=b-a;v=c-a;w=p-a;d=u.dot(u)*v.dot(v)-u.dot(v)**2
 s=(v.dot(v)*w.dot(u)-u.dot(v)*w.dot(v))/d;t=(u.dot(u)*w.dot(v)-u.dot(v)*w.dot(u))/d
 return [1-s-t,s,t]
def weights(ob,vi):return {ob.vertex_groups[g.group].name:g.weight for g in ob.data.vertices[vi].groups}
def evaluated(ob):
 eo=ob.evaluated_get(bpy.context.evaluated_depsgraph_get());return [v.co.copy() for v in eo.data.vertices]
refs={};out={}
for name in ['MODULE_BreastPocket','MODULE_Button_7','MODULE_Button_8','MODULE_Button_9']:
 ob=bpy.data.objects[name];rows=[]
 for vertex in ob.data.vertices:
  hit,n,ti,dist=tree.find_nearest(vertex.co);ids=tri[ti];bc=bary(hit,*[body.data.vertices[i].co for i in ids])
  sw=collections.defaultdict(float)
  for vi,k in zip(ids,bc):
   for bn,w in weights(body,vi).items():sw[bn]+=k*w
  own=weights(ob,vertex.index)
  rows.append({'vertex':vertex.index,'triangle':ids,'bary':bc,'normal':list(n),'distance':dist,'signedDistance':(vertex.co-hit).dot(n),'weightL1':sum(abs(own.get(k,0)-sw.get(k,0)) for k in set(own)|set(sw))})
 refs[name]=rows
 out[name]={'neutralDistanceRange':[min(r['distance'] for r in rows),max(r['distance'] for r in rows)],'weightL1Max':max(r['weightL1'] for r in rows),'poses':[]}
basis=json.loads((O/'review_r4/bone_basis.json').read_text())
for pitch in [0,45,-45]:
 for bone in rig.pose.bones:bone.matrix_basis=Matrix(basis[bone.name])
 chest=rig.pose.bones['Chest'];axis=chest.parent.bone.matrix_local.inverted().to_3x3()@Vector((1,0,0));chest.rotation_mode='QUATERNION';chest.rotation_quaternion=__import__('mathutils').Quaternion(axis,math.radians(pitch))
 bpy.context.view_layer.update();bp=evaluated(body)
 for name,rows in refs.items():
  coords=evaluated(bpy.data.objects[name]);ds=[];signed=[]
  for r in rows:
   ids=r['triangle'];support=sum((bp[i]*w for i,w in zip(ids,r['bary'])),Vector());n=(bp[ids[1]]-bp[ids[0]]).cross(bp[ids[2]]-bp[ids[0]]).normalized();d=coords[r['vertex']]-support
   ds.append(d.length);signed.append(d.dot(n))
  out[name]['poses'].append({'pitch':pitch,'distanceRange':[min(ds),max(ds)],'signedRange':[min(signed),max(signed)]})
head=bpy.data.objects['MODULE_Head'];me=head.data;ni=next(i for i,m in enumerate(me.materials) if m.name.startswith('Mat_Hero_Skin_Neck'))
nv={i for p in me.polygons if p.material_index==ni for i in p.vertices}
np=[me.vertices[i].co for i in nv]
out['neck']={'vertexCount':len(nv),'bounds':[[min(p[k] for p in np),max(p[k] for p in np)] for k in range(3)],'zLevels':dict(collections.Counter(round(p.z,4) for p in np))}
(O/'pocket_button_diagnosis21.json').write_text(json.dumps(out,indent=2));(O/'accessory_support21.json').write_text(json.dumps(refs))
print(json.dumps({k:v for k,v in out.items() if k!='neck'},indent=2));print('neck',out['neck']['vertexCount'],out['neck']['bounds'])
