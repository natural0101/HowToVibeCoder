from pathlib import Path
p=Path('../models/candidates/viktoria_assembled_v4_20261203/verify.py');s=p.read_text();s=s.replace("rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');rows=[]","rig=next(o for o in bpy.data.objects if o.type=='ARMATURE');rows=[]\ndelivered={m['name'] for m in rep['modules']}|{'f4_hr_viktoria_Body'}")
s=s.replace("if o.type!='MESH':continue","if o.type!='MESH' or o.name not in delivered:continue")
p.write_text(s)
