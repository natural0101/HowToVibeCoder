from pathlib import Path
import bpy,json,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
S=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(S/'Hero_Modular.blend'))
o=bpy.data.objects['MODULE_Head'];tree=BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices],[tuple(p.vertices) for p in o.data.polygons])
for z in [1.435,1.455,1.47,1.484,1.49]:
 pts=[]
 for a in [-math.pi/2,-math.pi/4,0,math.pi/2,math.pi]:
  q=tree.ray_cast(Vector((0,.025,z)),Vector((math.cos(a),math.sin(a),0)))[0]
  pts.append([round(c,5) for c in q] if q is not None else None)
 print(z,pts)
