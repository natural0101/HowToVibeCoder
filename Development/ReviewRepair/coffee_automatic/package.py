from pathlib import Path
import json,hashlib
S=Path(__file__).parent
P=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
asset='Assets/Models/Environment/prop_coffee_machine.glb'
report=json.loads((S/'audit_export.json').read_text())
assert sha(S/'prop_coffee_machine.glb')==report['sha256']
manifest={'assets':[{'name':'prop_coffee_machine','stagedModel':'prop_coffee_machine.glb','source':asset,'mirror':'3D_Handoff_Floor1/04_out_glb_from_3d_chat/Environment/prop_coffee_machine.glb','sha256':report['sha256'],'sourceSHA':sha(P/asset)}],'sourceFiles':{n:sha(S/n) for n in ['build.py','audit_export.py','render.py','install.py']},'staticAudit':'audit_export.json','liveAcceptance':'Root-owned Unity scene, alpha materials, interaction and floor placement check still required.'}
(S/'manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')
print('MANIFEST_READY',report['sha256'])
