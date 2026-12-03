from pathlib import Path
import json, re, shutil
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
base=Path(__file__).parent
(base/'backup').mkdir(parents=True,exist_ok=True)
for path in ['Assets/Scripts/Runtime/Audio/StudioAudioSystem.cs','Assets/StreamingAssets/Config/Localization_ZH.json','Assets/StreamingAssets/Config/Localization_RU_EN.json','Assets/StreamingAssets/Config/Floor1_GameplayData.json']:
    dest=base/'backup'/Path(path).name
    if not dest.exists():shutil.copyfile(root/path,dest)
literal=re.compile(r'@"(?:[^"]|"")*"|"(?:[^"\\]|\\.)*"',re.S)
def strings(arg):
    out=[]
    for m in literal.finditer(arg):
        value=m.group()
        try: out.append(value[2:-1].replace('""','"') if value.startswith('@') else json.loads(value))
        except ValueError: pass
    return out
def args_at(text,start):
    args=[];last=start;stack=[];i=start
    while i<len(text):
        match=literal.match(text,i)
        if match:i=match.end();continue
        c=text[i]
        if c in '([{':stack.append(c)
        elif c in ')]}':
            if not stack: args.append(text[last:i]);return args
            stack.pop()
        elif c==',' and not stack:args.append(text[last:i]);last=i+1
        i+=1
    return []
paths=list((root/'Assets/Scripts/Runtime').rglob('*.cs'))
paths+=list(Path(r'D:/Codex/2026-11-30/x20/work/staging/department_depth').glob('*.cs'))
paths+=list(Path(r'D:/Codex/2026-11-30/x20/work/staging').glob('visual*/*.cs'))
pairs={};zh_inline={};locations={}
for p in paths:
    text=p.read_text(encoding='utf-8-sig')
    for m in re.finditer(r'\b(LocalizationDB\.(?:T|FormatT)|Banner)\s*\(',text):
        args=args_at(text,m.end())
        if len(args)<2:continue
        left,right=strings(args[0]),strings(args[1])
        if not left or len(left)!=len(right):continue
        for ru,en in zip(left,right):
            if not re.search('[А-Яа-яЁё]',ru):continue
            pairs[ru]=en;locations.setdefault(ru,[]).append(p.name+':'+str(text[:m.start()].count('\n')+1))
        if m.group(1)!='LocalizationDB.FormatT' and len(args)==3:
            third=strings(args[2])
            if len(third)==len(left):zh_inline.update(zip(left,third))
zh=json.loads((base/'backup/Localization_ZH.json').read_text(encoding='utf-8-sig'))['ruToZh']
missing=[{'ru':ru,'en':en,'where':locations[ru]} for ru,en in pairs.items() if not zh.get(ru) and not zh_inline.get(ru)]
(base/'all_pairs.json').write_text(json.dumps(pairs,ensure_ascii=False,indent=2),encoding='utf-8')
(base/'inline_zh.json').write_text(json.dumps(zh_inline,ensure_ascii=False,indent=2),encoding='utf-8')
(base/'missing_zh.json').write_text(json.dumps(missing,ensure_ascii=False,indent=2),encoding='utf-8')
print('pairs',len(pairs),'inline zh',len(zh_inline),'missing',len(missing))
for i,row in enumerate(missing):print(str(i)+'\t'+row['ru']+'\t'+row['en'])
