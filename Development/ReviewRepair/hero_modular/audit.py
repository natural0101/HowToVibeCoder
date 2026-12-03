"""CPU-only exported-module contract and deformation audit. No renderer."""
from pathlib import Path
import bpy,json,struct,hashlib,math
from mathutils import Vector,Quaternion
S=Path(__file__).parent;p=S/'Hero_Modular.glb';data=p.read_bytes();jlen=struct.unpack_from('<I',data,12)[0];g=json.loads(data[20:20+jlen])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.render.threads_mode='FIXED';bpy.context.scene.render.threads=2
bpy.ops.import_scene.gltf(filepath=str(p))
rigs=[o for o in bpy.data.objects if o.type=='ARMATURE'];assert len(rigs)==1
rig=rigs[0];meshes=[o for o in bpy.data.objects if o.type=='MESH' and any(m.type=='ARMATURE' for m in o.modifiers)]
assert len(meshes)==10,len(meshes)
report={'sha256':hashlib.sha256(data).hexdigest(),'bytes':len(data),'bones':len(rig.data.bones),'skins':len(g.get('skins',[])),'skinTargets':sorted(set(n['skin'] for n in g['nodes'] if 'skin' in n)),'modules':[],'poses':{},'rendered':False}
for o in meshes:
 invalid=[];maxweights=0
 for v in o.data.vertices:
  weights=[q.weight for q in v.groups if q.weight>1e-6];maxweights=max(maxweights,len(weights))
  if not weights or abs(sum(weights)-1)>.0001 or any(not math.isfinite(w) for w in weights):invalid.append(v.index)
 assert not invalid,(o.name,invalid[:10])
 assert maxweights<=4,(o.name,maxweights)
 mods=[m for m in o.modifiers if m.type=='ARMATURE'];assert len(mods)==1 and mods[0].object==rig
 report['modules'].append({'name':o.name,'vertices':len(o.data.vertices),'triangles':sum(len(f.vertices)-2 for f in o.data.polygons),'maxInfluences':maxweights,'invalidVertices':len(invalid),'materialNames':[m.name for m in o.data.materials]})
def rotate(bone,axis,angle):
 b=rig.pose.bones[bone];local=b.matrix.to_3x3().inverted()@Vector(axis);b.rotation_quaternion=b.rotation_quaternion@Quaternion(local,math.radians(angle));bpy.context.view_layer.update()
rest_edges={}
for pose in ['rest','aim','walk']:
 for b in rig.pose.bones:b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion()
 bpy.context.view_layer.update()
 if pose=='aim':
  for side in ['Left','Right']:rotate(side+'UpperArm',(1,0,0),-60);rotate(side+'LowerArm',(1,0,0),-25)
 if pose=='walk':
  for side,sg in [('Left',1),('Right',-1)]:rotate(side+'UpperLeg',(1,0,0),sg*20);rotate(side+'LowerLeg',(1,0,0),-15 if sg==1 else 12)
 result={};deps=bpy.context.evaluated_depsgraph_get()
 for o in meshes:
  eo=o.evaluated_get(deps);me=eo.to_mesh();vv=[eo.matrix_world@v.co for v in me.vertices]
  assert all(math.isfinite(x) for v in vv for x in v)
  lengths=[(vv[e.vertices[0]]-vv[e.vertices[1]]).length for e in me.edges]
  if pose=='rest':rest_edges[o.name]=lengths
  ratios=[n/r for n,r in zip(lengths,rest_edges[o.name]) if r>.0001]
  bigratios=[n/r for n,r in zip(lengths,rest_edges[o.name]) if r>.005]
  deltas=[n-r for n,r in zip(lengths,rest_edges[o.name])]
  result[o.name]={'bounds':[[min(v[k] for v in vv) for k in range(3)],[max(v[k] for v in vv) for k in range(3)]],'maxEdgeStretch':max(ratios,default=1),'maxStretchEdgesOver5mm':max(bigratios,default=1),'maxEdgeLengthIncreaseM':max(deltas,default=0)}
  eo.to_mesh_clear()
 report['poses'][pose]=result
report['triangles']=sum(m['triangles'] for m in report['modules'])
report['passSkinContract']=True
(S/'audit.json').write_text(json.dumps(report,indent=2))
print('CPU_AUDIT_PASS',report['triangles'],'triangles',len(meshes),'modules',report['bones'],'bones',report['skins'],'skins')
print('JACKET_AIM',json.dumps(report['poses']['aim']['MODULE_Jacket']))
