from pathlib import Path
import bpy,json,numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
s=Path(__file__).parent;base=s.parents[1]/'models/candidates';bpy.ops.wm.open_mainfile(filepath=str(base/'viktoria_layer_fit_v10c_20261203/Viktoria_LOD0_Idle.blend'));body=np.load(s/'v10c_extreme_render_Jacket_Body.npz');col=np.load(s/'v10c_extreme_render_Jacket_Collar.npz');tree=BVHTree.FromPolygons([Vector(p) for p in body['position']],[tuple(t) for t in body['index']],all_triangles=True);c=bpy.data.objects['Jacket_Collar'];rows=[]
for i in range(113):
 for name,offset in [('hiddenSeam',0),('outerFall',1243)]:
  v=c.data.vertices[offset+i];p=v.co
  if not (-.09<p.x<-.04 and -.015<p.y<.09):continue
  rest=np.array([-p.x,p.z,-p.y]);vi=np.argmin(np.linalg.norm(col['rest']-rest,axis=1));assert np.linalg.norm(col['rest'][vi]-rest)<1e-7;world=Vector(col['position'][vi]);hit,normal,ti,d=tree.find_nearest(world);weights={c.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-8};rows.append({'rail':i,'kind':name,'vertex':v.index,'sourceBlender':list(p),'world':list(world),'nearestBodyDistanceMm':d*1000,'signedBodyMm':(world-hit).dot(normal)*1000,'nearestBodyTriangle':ti,'weights':weights})
(s/'v10c_extreme_seam_metrics.json').write_text(json.dumps(rows,indent=2));print(json.dumps(rows,indent=2))
