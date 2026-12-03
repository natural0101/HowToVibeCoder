from pathlib import Path
import json,shutil
base=Path(__file__).parent
source=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scripts\Runtime\Narrative\LunEmergencyExitPresentation.cs')
old='public bool DoorOpen => ReferencesValid'
new='public bool DoorOpen => (phase==Phase.Open || phase==Phase.Complete) && ReferencesValid'
text=source.read_text(encoding='utf-8-sig');assert text.count(old)==1
out=base/'dooropen_phase_patch';out.mkdir(exist_ok=True)
(out/source.name).write_text(text.replace(old,new),encoding='utf-8')
(out/'patch.json').write_text(json.dumps(dict(path=str(source),old=old,new=new),indent=2),encoding='utf-8')
shutil.copy2(base/'dooropen_patch/apply.py',out/'apply.py')
compile_dir=out/'compile';compile_dir.mkdir(exist_ok=True)
shutil.copy2(out/source.name,compile_dir/source.name)
shutil.copy2(base/'compile/compile_staged.py',compile_dir/'compile_staged.py')
print(out)
