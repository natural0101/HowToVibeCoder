import bpy,json,runpy
from pathlib import Path
from mathutils import Vector as V
src=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder/generate_anatomy.py')
g=runpy.run_path(str(src),run_name='grip_source')
result={}
for side in ('r','l'):
 ts,_=g['keyed_grip']('fps_shotgun',side)
 for key,(org,pos,rot) in ts.items():
  gp=V((-.18-pos.x,pos.y+.12,.66-pos.z))
  result[key]=[round(v,5) for v in gp]
print(json.dumps(result,indent=2))
