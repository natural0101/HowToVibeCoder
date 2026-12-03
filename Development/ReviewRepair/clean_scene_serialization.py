from pathlib import Path
import subprocess,re,json
p=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity\Assets\Scenes\Floor2_HR.unity')
old=subprocess.check_output(['git','show','HEAD:Assets/Scenes/Floor2_HR.unity'],cwd=p.parents[2]).decode('utf-8-sig')
current=p.read_text(encoding='utf-8-sig')
pattern=r'^--- !u!(\d+) &(\d+)[^\n]*\n.*?(?=^--- !u!|\Z)'
base={m.group(2):(m.group(1),m.group(0)) for m in re.finditer(pattern,old,re.M|re.S)}
blocks=list(re.finditer(pattern,current,re.M|re.S))
extra={m.group(2) for m in blocks if m.group(2) not in base and m.group(1)=='114' and 'UnityEngine.Rendering.Universal.UniversalAdditionalLightData' in m.group(0)}
out=[current[:blocks[0].start()]];restored=0
for m in blocks:
 kind,key=m.group(1,2);s=m.group(0)
 if key in extra:continue
 if key in base and kind=='21':s=base[key][1];restored+=1
 elif key in base and kind=='1':
  for ident in extra:s=s.replace('  - component: {fileID: '+ident+'}\n','')
 # Preserve existing whitespace in unchanged blocks; strip only newly added property lines.
 if key in base and s.rstrip()==base[key][1].rstrip():s=base[key][1]
 else:s='\n'.join(line.rstrip() for line in s.splitlines())+'\n'
 out.append(s)
p.with_suffix('.before-clean.unity.bak').write_text(current,encoding='utf-8')
p.write_text(''.join(out),encoding='utf-8',newline='\n')
print(json.dumps({'restored_existing_materials':restored,'removed_auto_added_light_components':len(extra)}))
