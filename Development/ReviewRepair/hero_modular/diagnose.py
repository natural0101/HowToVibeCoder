from pathlib import Path
import bpy,json
S=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(S/'Hero_Modular.blend'))
for name in ['REF_AnatomicalBody','MODULE_JacketBody','MODULE_TrousersPelvis']:
 o=bpy.data.objects[name]
 print('OBJECT',name)
 for lo,hi in [(1.42,1.44),(1.39,1.42),(1.35,1.39),(.89,.93),(.97,1.03)]:
  vv=[v for v in o.data.vertices if lo<=v.co.z<hi and abs(v.co.x)<.24]
  if vv:print(lo,hi,len(vv),[[round(min(v.co[k] for v in vv),4),round(max(v.co[k] for v in vv),4)] for k in range(3)])
 print('mods',[(m.name,m.type) for m in o.modifiers])
