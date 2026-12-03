import bpy,json
from pathlib import Path
O=Path(__file__).parent
bpy.ops.wm.open_mainfile(filepath=str(O.parent/'models/candidates/viktoria_assembled_v4_20261203/f4_hr_viktoria_v4.blend'))
o=bpy.data.objects['viktoria_HeadSkin']
for z in [1.4285,1.46,1.48,1.49,1.50,1.52,1.54]:
 vs=[v.co for v in o.data.vertices if abs(v.co.z-z)<.003];print(z,[[min(v[k] for v in vs),max(v[k] for v in vs)] for k in range(3)] if vs else [])
