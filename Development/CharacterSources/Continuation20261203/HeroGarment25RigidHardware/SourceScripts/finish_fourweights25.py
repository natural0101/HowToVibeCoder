"""Preserve reviewed pose field under Unity four-influence skinning."""
from pathlib import Path
import bpy,json,collections,hashlib
from mathutils import Matrix,Quaternion,Vector
O=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(O/'review_r8/Hero_Garment24_Neutral.blend'))
mods=[o for o in bpy.data.objects if o.type=='MESH' and o.name.startswith('MODULE_')];rig=bpy.data.objects['Armature'];basis=json.loads((O/'review_r8/bone_basis.json').read_text())
states=[('shotgun',None,0),('plus45','Chest',45),('minus45','Chest',-45),('spine20','Spine',20),('walkLeft','LeftUpperLeg',25),('walkRight','RightUpperLeg',-25)]
def pose(bn,ang):
 for b in rig.pose.bones:b.matrix_basis=Matrix(basis[b.name])
 if bn:
  b=rig.pose.bones[bn];axis=b.bone.matrix_local.inverted().to_3x3()@Vector((1,0,0));b.rotation_mode='QUATERNION';b.rotation_quaternion=Quaternion(axis,__import__('math').radians(ang))
 bpy.context.view_layer.update();deps=bpy.context.evaluated_depsgraph_get();return {o.name:[v.co.copy() for v in o.evaluated_get(deps).data.vertices] for o in mods}
before={name:pose(bn,ang) for name,bn,ang in states};changed=collections.Counter();mapping=collections.Counter()
for ob in mods:
 for vertex in ob.data.vertices:
  w={ob.vertex_groups[g.group].name:g.weight for g in vertex.groups}
  if sum(v>.0001 for v in w.values())<=4:continue
  while sum(v>.0001 for v in w.values())>4:
   options=[n for n in ['LeftShoulder','RightShoulder'] if w.get(n,0)>.0001]
   target='Chest'
   if not options:options=[n for n in ['LeftUpperLeg','RightUpperLeg'] if w.get(n,0)>.0001];target='Hips'
   assert options,(ob.name,w)
   source=min(options,key=lambda n:w[n]);w[target]=w.get(target,0)+w.pop(source);mapping[source+'->'+target]+=1
  for g in list(vertex.groups):ob.vertex_groups[g.group].remove([vertex.index])
  for bn,value in w.items():
   if value>1e-8:ob.vertex_groups[bn].add([vertex.index],value,'REPLACE')
  changed[ob.name]+=1
report={'status':'MAX4_SKIN_SOURCE_PROOF_PENDING_FRESH_ROOT_REVIEW','changedVertices':dict(changed),'consolidations':dict(mapping),'poses':[]}
for name,bn,ang in states:
 after=pose(bn,ang);errors={n:max((a-b).length for a,b in zip(coords,before[name][n])) for n,coords in after.items()};row={'pose':name,'maxSurfaceDisplacementM':max(errors.values()),'modulesWithChangedPoses':{n:e for n,e in errors.items() if e>1e-6}};report['poses'].append(row)
 if not name.startswith('walk'):assert row['maxSurfaceDisplacementM']<2e-6,row
for bone in rig.pose.bones:bone.matrix_basis=Matrix.Identity(4)
bpy.context.view_layer.update();file=O/'Hero_Garment25_Neutral.blend';bpy.ops.wm.save_as_mainfile(filepath=str(file));report['sourceSha256']=hashlib.sha256(file.read_bytes()).hexdigest()
attachment=json.loads((O/'review_r8/button_attachments.json').read_text());body=bpy.data.objects['MODULE_JacketBody']
for row in attachment['attachments']:
 for point,vi in zip(row['vertices'],row['vertexIds']):point['weights']={body.vertex_groups[g.group].name:g.weight for g in body.data.vertices[vi].groups}
(O/'button_attachments25_blender.json').write_text(json.dumps(attachment,indent=2));(O/'skin25_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
