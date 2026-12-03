import bpy,json
from pathlib import Path
root=Path(__file__).parents[1]
bpy.ops.wm.open_mainfile(filepath=str(root/'candidates/viktoria_modular_cpu_v2_20261203/portrait_candidate.blend'))
head=next(o for o in bpy.context.scene.objects if o.name.startswith('viktoria_HeadSkin'))
rows=[]
for threshold in [.205,.210,.215,.220,.225]:
    pts=[v.co for v in head.data.vertices if v.co.x>threshold and -.06<v.co.z<.17]
    rows.append({'x_threshold':threshold,'count':len(pts),'bounds':[[min(p[k] for p in pts),max(p[k] for p in pts)] for k in range(3)]})
print('PINNA_BOUNDS',json.dumps(rows))
