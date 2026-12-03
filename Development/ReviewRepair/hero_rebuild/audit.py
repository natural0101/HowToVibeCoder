from pathlib import Path
import bpy,json,math,hashlib,struct,io
S=Path(__file__).parent
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=str(S/'Hero90s_Unity.glb'))
rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE');meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and any(m.type=='ARMATURE' for m in o.modifiers)]
fail=[];bounds=[];tris=0;bad=0;unweighted=0;maxinf=0
for o in meshes:
 tris+=sum(len(p.vertices)-2 for p in o.data.polygons)
 for v in o.data.vertices:
  bounds.append(o.matrix_world@v.co);ww=[g.weight for g in v.groups if g.weight>1e-6];maxinf=max(maxinf,len(ww))
  if not ww:unweighted+=1
  if not all(math.isfinite(x) for x in v.co) or not all(math.isfinite(x) and x>=0 for x in ww) or abs(sum(ww)-1)>.002:bad+=1
 if any(not m.use_backface_culling for m in o.data.materials):fail.append('double-sided material')
if bad or unweighted:fail.append('invalid weights')
if len(rig.data.bones)!=19:fail.append('rig contract differs from 19 bones')
data=(S/'Hero90s_Unity.glb').read_bytes();j=json.loads(data[20:20+struct.unpack_from('<I',data,12)[0]])
report=dict(status='PASS_STATIC' if not fail else 'FAIL',sha256=hashlib.sha256(data).hexdigest(),bytes=len(data),triangles=tris,meshCount=len(meshes),boneCount=len(rig.data.bones),bones=[b.name for b in rig.data.bones],materials=[m['name'] for m in j['materials']],sockets=[o.name for o in bpy.context.scene.objects if o.name.startswith('Socket_')],unweighted=unweighted,invalidWeights=bad,maxInfluences=maxinf,boundsBlender=[[min(v[i] for v in bounds) for i in range(3)],[max(v[i] for v in bounds) for i in range(3)]],failures=fail,limitations='Static exported/reimported mesh verification. Root owns actual Unity shader, wardrobe, coop animation, accessory and compression acceptance.')
(S/'audit.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2));assert not fail
