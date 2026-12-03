import bpy,json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;G=S/'grip_candidate'
bpy.ops.wm.open_mainfile(filepath=str(G/'Hero_ShotgunFit_v3_Left.blend'))
gun=bpy.data.objects['Shotgun_SawedOff_90s'];vs=[gun.matrix_world@v.co for v in gun.data.vertices];tree=BVHTree.FromPolygons(vs,[tuple(f.vertices) for f in gun.data.polygons]);deps=bpy.context.evaluated_depsgraph_get();results=[]
dirs=[Vector(q).normalized() for q in [(1,.137,.231),(.253,1,.173),(.217,.193,1)]]
o=bpy.data.objects['MODULE_Hand_L'];eo=o.evaluated_get(deps);me=eo.to_mesh()
for v in me.vertices:
 p=eo.matrix_world@v.co;q,n,face,dist=tree.find_nearest(p)
 if (p-q).dot(n)>=0 or dist<.002:continue
 counts=[]
 for direction in dirs:
  curr=p.copy();count=0
  for _ in range(40):
   hit=tree.ray_cast(curr,direction,1.)
   if hit[0] is None:break
   count+=1;curr=hit[0]+direction*.000001
  counts.append(count)
 results.append({'vertex':v.index,'p':list(p),'q':list(q),'normal':list(n),'depth':dist,'counts':counts,'material':gun.data.materials[gun.data.polygons[face].material_index].name})
results.sort(key=lambda q:-q['depth']);(G/'sign_audit.json').write_text(json.dumps(results,indent=2));print(json.dumps({'count':len(results),'oddMajority':sum(sum(c%2 for c in r['counts'])>=2 for r in results),'worst':results[:10]}))
