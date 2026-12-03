"""CPU geometry only: original CAD slat dimensions retained, physical frame/anchors added."""
import os,json,hashlib
from pathlib import Path
STAGE=Path(os.environ['F4_PARTITION_WORK']).resolve()
PROJECT=Path(__file__).resolve().parents[1]
SOURCE=PROJECT/'BuildTools/generate_floor2_cad.py'
os.environ['FLOOR2_OUT']=str(STAGE/'models')
scope={'__file__':str(SOURCE)}
# Only definitions; never execute the original asset-generation loop.
exec(compile(SOURCE.read_text(encoding='utf-8').split('for name,builder in ')[0],str(SOURCE),'exec'),scope)
bpy=scope['bpy'];box=scope['box'];cyl=scope['cyl'];out=Path(os.environ['FLOOR2_OUT']);out.mkdir(parents=True,exist_ok=True)
report=[]
for height in [2.2,2.3]:
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.context.scene.render.threads_mode='FIXED';bpy.context.scene.render.threads=2
 scope['materials']();black=scope['black'];oak=scope['oak'];metal=scope['metal']
 # Same2m module,25 flutes,46x60mm flute cross-section and80mm pitch as the original3.2m wall.
 box('Acoustic backing',(0,.035,height/2),(2,.06,height-.08),black,.005)
 for i in range(25):
  box('Oak flute',(-.96+i*.08,-.013,(height+.01)/2),(.046,.060,height-.11),oak,.009)
 # Closed top and side edges provide an intentionally finished freestanding partition.
 box('Anodized top cap',(0,0,height-.0175),(2,.13,.035),black,.005)
 box('Anchored floor channel',(0,0,.0225),(2,.13,.045),black,.005)
 for x in [-.985,.985]:box('End stile',(x,0,height/2),(.03,.13,height-.04),black,.005)
 # Four visible anchor heads sit within the existing panel footprint, not projecting into the aisle.
 for x in [-.80,.80]:
  for y in [-.045,.045]:cyl('Floor anchor cap',(x,y,.044),(x,y,.050),.009,black,verts=12)
 name='f4_acoustic_partition_'+str(round(height*100))
 scope['export_cad'](name)
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')))
 row=scope['REPORT'][name];row.update(name=name,height=height,width=2,fluteCrossSection=[.046,.060],flutePitch=.08,fluteCount=25,maximumDepth=.13,
   sourceRecipe=str(SOURCE),sourceSha256=hashlib.sha256(SOURCE.read_bytes()).hexdigest(),materialBinding='Root builder reuses exact imported oak and anodized materials; no shared material modifications',rendered=False)
 report.append(row)
(STAGE/'acoustic-model-receipt.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('PARTITION_CAD_COMPLETE',json.dumps(report))
