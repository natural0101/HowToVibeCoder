from pathlib import Path
import bpy,json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent;reports={}
for path,key in [(O.parent/'hero_author_suit_v10/Hero_Suit3_Preview.blend','v10'),(O/'Hero_SewnShirt_Preview.blend','v12')]:
    bpy.ops.wm.open_mainfile(filepath=str(path));sc=bpy.context.scene;sc.frame_set(1);deps=bpy.context.evaluated_depsgraph_get();cam=bpy.data.objects['Grip_RightFront'];trees=[]
    for ob in sc.objects:
        if ob.type!='MESH' or not ob.name.startswith('MODULE_'):continue
        ev=ob.evaluated_get(deps);me=ev.to_mesh();trees.append((ob.name,BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons])));ev.to_mesh_clear()
    rows=[]
    for x,y in [(785,235),(805,310),(840,350),(900,925),(925,945)]:
        start=cam.matrix_world@Vector(((x/960-.5)*cam.data.ortho_scale,(.5-y/960)*cam.data.ortho_scale,-.01));direction=cam.matrix_world.to_3x3()@Vector((0,0,-1));hits=[]
        for name,tree in trees:
            p,n,fi,dist=tree.ray_cast(start,direction)
            if p is not None:hits.append({'module':name,'distance':dist,'point':list(p),'normalDotRay':n.dot(direction)})
        rows.append({'pixel':[x,y],'hits':sorted(hits,key=lambda h:h['distance'])[:5]})
    reports[key]=rows
(O/'regression_rays.json').write_text(json.dumps(reports,indent=2));print(json.dumps(reports))
