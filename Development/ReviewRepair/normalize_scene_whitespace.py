from pathlib import Path
import subprocess,difflib
p=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scenes\Floor2_HR.unity')
current=p.read_text(encoding='utf-8-sig').splitlines()
original=subprocess.check_output(['git','show','HEAD:Assets/Scenes/Floor2_HR.unity'],cwd=p.parents[2]).decode('utf-8-sig').splitlines()
matcher=difflib.SequenceMatcher(None,[s.rstrip() for s in original],[s.rstrip() for s in current],autojunk=False)
for a,b,size in matcher.get_matching_blocks():
    current[b:b+size]=original[a:a+size]
p.write_text('\n'.join(current)+'\n',encoding='utf-8',newline='\n')
