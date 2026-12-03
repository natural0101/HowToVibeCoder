from pathlib import Path
import bpy,json,hashlib,math
S=Path(__file__).parent
O=S/'acceptance_20261203';O.mkdir(exist_ok=True)
paths={'shotgun':S/'grip_candidate/review_shotgun_v5/Hero_Shotgun_Review.blend','finger_rest':S/'grip_candidate/Hero_Fingers.blend','frozen_rest':S/'frozen_v3/Hero_Modular.blend','viktoria':S.parent/'models/candidates/viktoria_modular_cpu_v4_20261203/portrait_candidate.blend'}
reports={}
for label,path in paths.items():
 bpy.ops.wm.open_mainfile(filepath=str(path));bpy.context.scene.frame_set(1)
 row={'file':str(path),'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'meshes':[],'rigs':[],'cameras':[]}
 for o in bpy.context.scene.objects:
  if o.type=='MESH':
   vs=[o.matrix_world@v.co for v in o.data.vertices]
   deform={b.name for m in o.modifiers if m.type=='ARMATURE' and m.object for b in m.object.data.bones if b.use_deform}
   bad=[];unweighted=0;badnorm=0;maxinf=0;wrongside=0
   for v in o.data.vertices:
    weights=[(o.vertex_groups[g.group].name,g.weight) for g in v.groups if g.weight>1e-6]
    if deform:
     if not weights:unweighted+=1
     if abs(sum(w for n,w in weights if n in deform)-1)>1e-4:badnorm+=1
     bad.extend(n for n,w in weights if n not in deform)
     maxinf=max(maxinf,len(weights))
     side='Left' if o.name=='MODULE_Hand_L' else ('Right' if o.name=='MODULE_Hand_R' else None)
     if side and any(n.startswith('Right' if side=='Left' else 'Left') for n,w in weights):wrongside+=1
   row['meshes'].append({'name':o.name,'vertices':len(vs),'bounds':[[min(p[k] for p in vs),max(p[k] for p in vs)] for k in range(3)],'armatureModifiers':[m.object.name for m in o.modifiers if m.type=='ARMATURE' and m.object],'invalidDeformGroups':sorted(set(bad)),'unweighted':unweighted,'unnormalized':badnorm,'maxInfluences':maxinf,'wrongSideVertices':wrongside,'restVertexSha256':hashlib.sha256(b''.join(__import__('struct').pack('<3f',*v.co) for v in o.data.vertices)).hexdigest()})
  if o.type=='ARMATURE':
   row['rigs'].append({'name':o.name,'bones':len(o.data.bones),'nondeform':[b.name for b in o.data.bones if not b.use_deform],'action':o.animation_data.action.name if o.animation_data and o.animation_data.action else None,'maxPoseTranslation':max(b.location.length for b in o.pose.bones),'nonzeroPoseTranslations':{b.name:list(b.location) for b in o.pose.bones if b.location.length>1e-5},'maxScaleError':max(max(abs(x-1) for x in b.scale) for b in o.pose.bones)})
  if o.type=='CAMERA':row['cameras'].append({'name':o.name,'location':list(o.location),'ortho':o.data.ortho_scale})
 reports[label]=row
base={m['name']:m['restVertexSha256'] for m in reports['frozen_rest']['meshes']}
reports['restGeometryIdentical']=all(m['restVertexSha256']==base.get(m['name']) for m in reports['finger_rest']['meshes'] if m['name'] in base)
(O/'blend_audit.json').write_text(json.dumps(reports,indent=2))
print(json.dumps({'report':str(O/'blend_audit.json'),'restGeometryIdentical':reports['restGeometryIdentical'],'summary':{k:{'rigs':r['rigs'],'cameras':r['cameras'],'meshCount':len(r['meshes']),'badWeights':[m for m in r['meshes'] if m['invalidDeformGroups'] or m['unweighted'] or m['unnormalized'] or m['wrongSideVertices']]} for k,r in reports.items() if isinstance(r,dict)}}))
