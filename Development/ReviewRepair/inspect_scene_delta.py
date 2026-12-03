from pathlib import Path
import subprocess,re,collections
p=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scenes\Floor2_HR.unity')
old=subprocess.check_output(['git','show','HEAD:Assets/Scenes/Floor2_HR.unity'],cwd=p.parents[2]).decode('utf-8-sig')
new=p.read_text(encoding='utf-8-sig')
def blocks(s):return {m.group(2):(m.group(1),m.group(0)) for m in re.finditer(r'^--- !u!(\d+) &(\d+)[^\n]*\n.*?(?=^--- !u!|\Z)',s,re.M|re.S)}
a,b=blocks(old),blocks(new)
changed=[(k,v) for k,v in b.items() if k in a and v[1]!=a[k][1]]
print('Changed original types',dict(collections.Counter(v[0] for k,v in changed)))
for k,v in changed:
 if v[0] in ('21','108','114'):print(k,v[0],v[1][:160].replace('\n',' '))
