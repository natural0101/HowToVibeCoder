from pathlib import Path
import bpy,json,hashlib,numpy as np
S=Path(__file__).parent
def read(name):
 bpy.ops.wm.open_mainfile(filepath=str(S/name));o=bpy.data.objects['MODULE_Jacket'];me=o.data
 result={}
 for attr,n in [('co',3),('normal',3)]:
  a=np.empty(len(me.vertices)*n,dtype=np.float32);me.vertices.foreach_get(attr,a);result[attr]=a
 result['weights']=[[(o.vertex_groups[g.group].name,g.weight) for g in v.groups] for v in me.vertices]
 result['faces']=[(tuple(f.vertices),f.material_index) for f in me.polygons]
 result['faceSets']=sorted((tuple(sorted(f.vertices)),f.material_index) for f in me.polygons)
 result['mats']=[m.name for m in me.materials]
 result['uvs']={uv.name:[tuple(d.uv) for d in uv.data] for uv in me.uv_layers}
 result['uvFaces']={uv.name:sorted(tuple(sorted((me.loops[i].vertex_index,tuple(uv.data[i].uv)) for i in f.loop_indices)) for f in me.polygons) for uv in me.uv_layers}
 return result
a=read('Hero_Modular.blend1');b=read('Hero_Modular.blend')
report={}
for k in a:
 if isinstance(a[k],np.ndarray):report[k]={'equal':bool(np.array_equal(a[k],b[k])),'maxDelta':float(np.max(np.abs(a[k]-b[k])))}
 else:report[k]={'equal':a[k]==b[k]}
print(json.dumps(report,indent=2));(S/'jacket_comparison.json').write_text(json.dumps(report,indent=2))
