from pathlib import Path
import json,hashlib,shutil
S=Path(__file__).parent;F=S/'frozen_v3';P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert not F.exists(),'V3 already frozen; do not overwrite'
audit=json.loads((S/'audit.json').read_text());assert sha(S/'Hero_Modular.glb')==audit['sha256']
F.mkdir()
for n in ['Hero_Modular.glb','Hero_Modular.blend','audit.json','modules.json','build.py','collar.py','HeroModularPreviewRebinder.cs','render.py','HANDOFF_CPU.md']:
 shutil.copy2(S/n,F/n)
rows=[]
for staged,live in [('Hero_Modular.glb','Assets/Models/Hero/Hero90s_Unity.glb'),('HeroModularPreviewRebinder.cs','Assets/Scripts/Editor/HeroModularPreviewRebinder.cs')]:
 rows.append({'staged':staged,'live':live,'sha256':sha(F/staged),'liveSHA':sha(P/live) if (P/live).exists() else None})
manifest={'version':'v3 frozen before finger work','assets':rows,'mirror':'3D_Handoff_Floor1/04_out_glb_from_3d_chat/Hero/Hero90s_Unity.glb','audit':audit['sha256'],'rootVisual':'Root reported fresh tailoring + pose_aim improvement; equipped weapon acceptance pending.'}
(F/'manifest.json').write_text(json.dumps(manifest,indent=2));print('FROZEN_V3',audit['sha256'])
