import bpy,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(S/'grip_candidate/review_shotgun_v6/Hero_Shotgun_Review.blend'));sc=bpy.context.scene;sc.frame_set(1);deps=bpy.context.evaluated_depsgraph_get();cam=bpy.data.objects['Grip_LeftFront'];trees=[]
for o in bpy.data.objects:
 if o.type!='MESH' or o.name.startswith('REF_'):continue
 eo=o.evaluated_get(deps);me=eo.to_mesh();trees.append((o.name,BVHTree.FromPolygons([eo.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]),[p.material_index for p in me.polygons],[m.name for m in o.data.materials]));eo.to_mesh_clear()
rows=[]
for x,y in [(337,165),(341,183),(345,200),(365,107),(323,133),(350,222),(312,145)]:
 start=cam.matrix_world@Vector(((x/960-.5)*cam.data.ortho_scale,(.5-y/960)*cam.data.ortho_scale,-.01));direction=cam.matrix_world.to_3x3()@Vector((0,0,-1));hits=[]
 for name,tree,materials,names in trees:
  hit,n,idx,d=tree.ray_cast(start,direction)
  if hit is not None:hits.append({'object':name,'distance':d,'position':list(hit),'normalDotRay':n.dot(direction),'face':idx,'material':names[materials[idx]]})
 rows.append({'pixel':[x,y],'hits':sorted(hits,key=lambda h:h['distance'])[:3]})
print('RAYS',json.dumps(rows));(S/'acceptance_20261203/cloth_ray_diagnostic.json').write_text(json.dumps(rows,indent=2))
for name in ['MODULE_Shirt','MODULE_Jacket']:
 o=bpy.data.objects[name];adj=[[] for v in o.data.vertices]
 for e in o.data.edges:a,b=e.vertices;adj[a].append(b);adj[b].append(a)
 seen=set();parts=[]
 for i in range(len(adj)):
  if i in seen:continue
  todo=[i];seen.add(i);ids=[]
  while todo:
   v=todo.pop();ids.append(v)
   for n in adj[v]:
    if n not in seen:seen.add(n);todo.append(n)
  vs=[o.data.vertices[j].co for j in ids]
  parts.append({'count':len(ids),'seed':i,'bounds':[[min(p[k] for p in vs),max(p[k] for p in vs)] for k in range(3)]})
 print(name,json.dumps(parts))
