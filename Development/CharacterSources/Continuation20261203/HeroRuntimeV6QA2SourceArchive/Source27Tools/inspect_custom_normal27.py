from pathlib import Path
import bpy
bpy.ops.wm.open_mainfile(filepath=str(Path(__file__).parent/'candidate_neck26b/Hero_Garment26b_Neutral.blend'))
me=bpy.data.objects['MODULE_Head'].data
for a in me.attributes:
 print(a.name,a.data_type,a.domain,len(a.data))
 if 'normal' in a.name.lower():
  if a.data:print([(p.identifier,getattr(a.data[0],p.identifier,None)) for p in a.data[0].bl_rna.properties])
