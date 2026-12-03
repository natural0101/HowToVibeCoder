import bpy,json
from pathlib import Path
S=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(S/'grip_candidate/Hero_Fingers.blend'))
o=bpy.data.objects['MODULE_Hand_R'];rows=[]
for v in o.data.vertices:
 w={o.vertex_groups[g.group].name:g.weight for g in v.groups if g.weight>1e-6}
 if any(n.startswith('Left') for n in w):rows.append({'vertex':v.index,'position':list(v.co),'weights':w})
print('CROSS_SIDE',json.dumps(rows))
