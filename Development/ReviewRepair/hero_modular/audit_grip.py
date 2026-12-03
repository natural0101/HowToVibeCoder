from pathlib import Path
import bpy,json,collections
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate'
bpy.ops.wm.open_mainfile(filepath=str(G/('Hero_ShotgunFit_v2_Right.blend' if (G/'Hero_ShotgunFit_v2_Right.blend').exists() else 'Hero_ShotgunPose.blend')))
gun=[o for o in bpy.data.objects if o.type=='MESH' and not o.name.startswith(('MODULE_','SOURCE_')) and not o.hide_render]
rig=bpy.data.objects['Armature'];deps=bpy.context.evaluated_depsgraph_get();details=[];trees=[]
for o in gun:
 vs=[o.matrix_world@v.co for v in o.data.vertices];fs=[tuple(f.vertices) for f in o.data.polygons]
 if not vs:continue
 trees.append((o.name,BVHTree.FromPolygons(vs,fs)))
 details.append({'name':o.name,'vertices':len(vs),'min':[min(v[i] for v in vs) for i in range(3)],'max':[max(v[i] for v in vs) for i in range(3)]})
rows=[]
for short in ['L','R']:
 o=bpy.data.objects['MODULE_Hand_'+short];eo=o.evaluated_get(deps);me=eo.to_mesh();stats={}
 for v in me.vertices:
  p=eo.matrix_world@v.co;vg=max(o.data.vertices[v.index].groups,key=lambda g:g.weight);bn=o.vertex_groups[vg.group].name
  for name,tree in trees:
   q,n,_,dist=tree.find_nearest(p)
   if dist>=.03:continue
   signed=(p-q).dot(n)
   if signed<0 and dist>.002:
    k=(bn,name);a=stats.setdefault(k,{'count':0,'max':0,'sum':[0.,0.,0.]});a['count']+=1;a['max']=max(a['max'],dist)
    for i in range(3):a['sum'][i]+=p[i]
 for (bn,name),a in stats.items():rows.append({'bone':bn,'gun':name,'count':a['count'],'max':a['max'],'center':[x/a['count'] for x in a['sum']]})
 eo.to_mesh_clear()
extra={}
for short in ['L','R']:
 o=bpy.data.objects['MODULE_Hand_'+short];eo=o.evaluated_get(deps);me=eo.to_mesh();stats={}
 for v in me.vertices:
  p=eo.matrix_world@v.co;vg=max(o.data.vertices[v.index].groups,key=lambda g:g.weight);bn=o.vertex_groups[vg.group].name
  q,n,_,dist=trees[0][1].find_nearest(p);a=stats.setdefault(bn,{'count':0,'near':0,'sumDist':0.,'insideNormal':[0.,0.,0.]});a['count']+=1;a['sumDist']+=dist
  if dist<.003:a['near']+=1
  if (p-q).dot(n)<0 and .002<dist<.03:
   for i in range(3):a['insideNormal'][i]+=n[i]*dist
 extra[short]=stats;eo.to_mesh_clear()
out={'objects':details,'contacts':sorted(rows,key=lambda a:-a['count']),'groups':extra}
(G/'contact_diagnostic.json').write_text(json.dumps(out,indent=2));print(json.dumps(out))
