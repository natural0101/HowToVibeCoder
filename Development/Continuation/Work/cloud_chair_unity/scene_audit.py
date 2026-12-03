from pathlib import Path
import subprocess,re,json
p=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity/Assets/Scenes/Floor2_HR.unity')
old=subprocess.check_output(['git','show','HEAD:Assets/Scenes/Floor2_HR.unity'],cwd=p.parents[2]).decode('utf-8-sig')
cur=p.read_text(encoding='utf-8-sig')
pattern=r'^--- !u!(\d+) &(\d+)[^\n]*\n.*?(?=^--- !u!|\Z)'
base={m.group(2):(m.group(1),m.group(0)) for m in re.finditer(pattern,old,re.M|re.S)}
blocks=list(re.finditer(pattern,cur,re.M|re.S))
changed=[]
for m in blocks:
 k=m.group(2);s=m.group(0)
 if k in base and s.strip()!=base[k][1].strip():
  changed.append({'id':k,'type':m.group(1),'name':re.findall(r'^  m_Name: (.*)$',s,re.M),'delta':len(s)-len(base[k][1])})
Path(__file__).with_name('scene_changed_blocks.json').write_text(json.dumps(changed,indent=2))
if '--clean' in __import__('sys').argv:
 # The only intended edits to pre-existing blocks are chair-anchor child references.
 allowed={'123822785','686860012'}
 for key in allowed:
  assert base[key][0]=='4'
  assert 'm_Children:' in base[key][1]
 extra={m.group(2) for m in blocks if m.group(2) not in base and m.group(1)=='114' and 'UnityEngine.Rendering.Universal.UniversalAdditionalLightData' in m.group(0)}
 Path(__file__).with_name('scene-before-clean.unity.bak').write_text(cur)
 out=[cur[:blocks[0].start()]]
 for m in blocks:
  key=m.group(2)
  if key in extra:continue
  out.append(base[key][1] if key in base and key not in allowed else m.group(0))
 p.write_text(''.join(out),encoding='utf-8',newline='\n')
 print(json.dumps({'restored_unrelated_existing_blocks':len(changed)-2,'removed_auto_light_components':len(extra),'preserved_chair_anchor_ids':sorted(allowed)}))
else:print(json.dumps(changed,indent=2))
