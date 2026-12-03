from pathlib import Path
import bpy,json
from mathutils import Vector
from mathutils.bvhtree import BVHTree
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O.parents[2]/'HeroFullShirt13/Sources/hero_fullshirt_v13/Hero_PhysicalCollar_Preview.blend'))
sc=bpy.context.scene;sc.frame_set(1);deps=bpy.context.evaluated_depsgraph_get();cam=bpy.data.objects['Grip_LeftFront'];objects=[]
for ob in sc.objects:
    if ob.type=='MESH' and ob.name.startswith('MODULE_') and not ob.hide_render:
        ev=ob.evaluated_get(deps);me=ev.to_mesh();tree=BVHTree.FromPolygons([ev.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);objects.append((ob,ev,me,tree))
rows=[]
for x,y in [(30,100),(35,430),(20,105),(40,110),(25,435),(45,420),(40,90),(60,110),(40,400),(50,445)]:
    start=cam.matrix_world@Vector(((x/960-.5)*cam.data.ortho_scale,(.5-y/960)*cam.data.ortho_scale,-.01));direction=cam.matrix_world.to_3x3()@Vector((0,0,-1));hits=[]
    for ob,ev,me,tree in objects:
        p,n,fi,dist=tree.ray_cast(start,direction)
        if p is None:continue
        face=me.polygons[fi];rest=ob.data.polygons[fi]
        hits.append({'object':ob.name,'distance':dist,'face':fi,'point':list(p),'faceDotRay':n.dot(direction),'restVertices':[{'id':i,'co':list(ob.data.vertices[i].co),'weights':{ob.vertex_groups[g.group].name:g.weight for g in ob.data.vertices[i].groups}} for i in rest.vertices]})
    rows.append({'pixel':[x,y],'hits':sorted(hits,key=lambda h:h['distance'])[:4]})
for ob,ev,me,tree in objects:ev.to_mesh_clear()
(O/'layer_diagnosis.json').write_text(json.dumps(rows,indent=2))
print(json.dumps(rows))
