import bpy,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent;bpy.ops.wm.open_mainfile(filepath=str(S/'grip_candidate/review_shotgun_v7/Hero_Shotgun_Review.blend'));sc=bpy.context.scene;sc.frame_set(1);deps=bpy.context.evaluated_depsgraph_get();o=bpy.data.objects['MODULE_Jacket'];eo=o.evaluated_get(deps);me=eo.to_mesh();tree=BVHTree.FromPolygons([eo.matrix_world@v.co for v in me.vertices],[tuple(p.vertices) for p in me.polygons]);cam=bpy.data.objects['Grip_LeftFront'];rows=[]
for x,y in [(362,104),(360,98),(362,100),(363,105),(363,109),(365,107),(355,104),(370,104)]:
 start=cam.matrix_world@Vector(((x/960-.5)*cam.data.ortho_scale,(.5-y/960)*cam.data.ortho_scale,-.01));direction=cam.matrix_world.to_3x3()@Vector((0,0,-1));hits=[]
 for iteration in range(6):
  p,n,i,dist=tree.ray_cast(start,direction)
  if p is None:break
  face=o.data.polygons[i];vs=[o.data.vertices[j].co for j in face.vertices]
  hits.append({'face':i,'world':list(p),'normal':list(n),'normalDotRay':n.dot(direction),'material':o.data.materials[face.material_index].name,'restVertices':[list(v) for v in vs],'restNormal':list(face.normal),'indices':list(face.vertices)})
  start=p+direction*.00001
 rows.append({'pixel':[x,y],'hits':hits})
eo.to_mesh_clear();(S/'acceptance_20261203/lapel_pinhole.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows))
