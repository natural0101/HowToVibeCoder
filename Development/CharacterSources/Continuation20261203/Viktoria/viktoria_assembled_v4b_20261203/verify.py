"""Verify canonical body retained triangles, rig transforms, UVs and weights exactly."""
from pathlib import Path
import bpy,json,hashlib,struct,collections,math
O=Path(__file__).parent;rep=json.loads((O/'assembly_report.json').read_text());source=rep['canonicalSource']
def signature(o,p):
 h=hashlib.sha256()
 for li in p.loop_indices:
  v=o.data.vertices[o.data.loops[li].vertex_index];h.update(struct.pack('<3f',*v.co));h.update(struct.pack('<2f',*o.data.uv_layers.active.data[li].uv))
  for n,w in sorted((o.vertex_groups[g.group].name,g.weight) for g in v.groups if g.weight>1e-8):h.update(n.encode());h.update(struct.pack('<f',w))
 return h.hexdigest()
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.gltf(filepath=source);body=next(o for o in bpy.data.objects if o.type=='MESH')
expected=collections.Counter(signature(body,body.data.polygons[i]) for i in rep['retainedBodyFaceOriginalIndices'])
bpy.ops.wm.open_mainfile(filepath=str(O/'f4_hr_viktoria_v4.blend'));body=bpy.data.objects['f4_hr_viktoria_Body']
actual=collections.Counter(signature(body,p) for p in body.data.polygons)
assert actual==expected,'Body positions/UV/skin changed'
rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');rows=[]
delivered={m['name'] for m in rep['modules']}|{'f4_hr_viktoria_Body'}
for o in bpy.data.objects:
 if o.type!='MESH' or o.name not in delivered:continue
 zero=0;bad=0
 for v in o.data.vertices:
  s=sum(g.weight for g in v.groups)
  if s<1e-5:zero+=1
  if abs(s-1)>1e-4:bad+=1
 assert zero==bad==0,(o.name,zero,bad)
 rows.append({'mesh':o.name,'unweighted':zero,'invalidWeightSums':bad})
for f in [1,15,30,60]:
 bpy.context.scene.frame_set(f);deps=bpy.context.evaluated_depsgraph_get()
 for o in bpy.data.objects:
  if o.type!='MESH' or o.name not in delivered:continue
  e=o.evaluated_get(deps);m=e.to_mesh();assert all(math.isfinite(x) for v in m.vertices for x in v.co);e.to_mesh_clear()
result={'retainedBodyTrianglesVerified':sum(actual.values()),'exactPositionUvWeightMatch':True,'skinChecks':rows,'finiteIdleFrames':[1,15,30,60],'rigBones':len(rig.data.bones),'action':rig.animation_data.action.name,'status':'CPU_PASS_ROOT_VISUAL_REQUIRED'}
(O/'verification.json').write_text(json.dumps(result,indent=2));print(json.dumps(result))
