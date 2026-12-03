from pathlib import Path
import json, hashlib, shutil
base=Path(__file__).parent
project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
source=project/'Assets/Scripts/Runtime/Narrative/LunEmergencyExitPresentation.cs'
old='        public bool DoorOpen => phase==Phase.Open || phase==Phase.Complete;'
new='''        // Report actual leaf geometry, including after completion/load; fallback is not an open door.
        public bool DoorOpen => ReferencesValid
            && Vector3.Distance(LeftLeaf.localPosition,LeftClosed+Vector3.left*Travel)<=.005f
            && Vector3.Distance(RightLeaf.localPosition,RightClosed+Vector3.right*Travel)<=.005f;'''
text=source.read_text(encoding='utf-8-sig');assert text.count(old)==1
out=base/'dooropen_patch';out.mkdir(exist_ok=True)
(out/source.name).write_text(text.replace(old,new),encoding='utf-8')
(out/'patch.json').write_text(json.dumps(dict(path=str(source),old=old,new=new,sourceSha256=hashlib.sha256(source.read_bytes()).hexdigest()),indent=2),encoding='utf-8')
compile_dir=out/'compile';compile_dir.mkdir(exist_ok=True)
shutil.copy2(out/source.name,compile_dir/source.name)
shutil.copy2(base/'compile/compile_staged.py',compile_dir/'compile_staged.py')
print(out)
