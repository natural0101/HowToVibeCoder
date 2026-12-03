from pathlib import Path
import json,re,ast
base=Path(__file__).parent
root=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
namespace={'json':json,'re':re,'literal':re.compile(r'@"(?:[^"]|"")*"|"(?:[^"\\]|\\.)*"',re.S)}
module=ast.parse((base/'extract_localization.py').read_text(encoding='utf-8'))
exec(compile(ast.Module(body=[node for node in module.body if isinstance(node,ast.FunctionDef)],type_ignores=[]),'<lexer>','exec'),namespace)
strings=namespace['strings'];args_at=namespace['args_at']
z=json.loads((base/'Localization_ZH.json').read_text(encoding='utf-8'))['ruToZh']
e=json.loads((base/'Localization_RU_EN.json').read_text(encoding='utf-8'))['ruToEn']
files={p.name:p for p in (root/'Assets/Scripts/Runtime').rglob('*.cs')}
files.update({p.name:p for p in (base.parent.parent/'staging/department_depth').glob('*.cs')})
files.update({p.name:p for p in base.glob('*.cs')})
files.update({p.name:p for p in (base.parent/'visual_staging/edited').glob('*.cs')})
missing=[];keys=set();new_pairs={};calls=0
for path in files.values():
    source=path.read_text(encoding='utf-8-sig')
    for m in re.finditer(r'\b(LocalizationDB\.(?:T|FormatT|Tr|Format)|Banner)\s*\(',source):
        args=args_at(source,m.end())
        if not args:continue
        ru=strings(args[0]);eng=strings(args[1]) if len(args)>1 else []
        inline=strings(args[2]) if len(args)==3 and m.group(1) in ['LocalizationDB.T','Banner'] else []
        for i,k in enumerate(ru):
            if not re.search('[А-Яа-яЁё]',k):continue
            keys.add(k);calls+=1
            if len(eng)==len(ru):new_pairs[k]=eng[i]
            if k not in z and len(inline)!=len(ru):missing.append({'ru':k,'en':eng[i] if len(eng)==len(ru) else None,'where':path.name+':'+str(source[:m.start()].count('\n')+1)})
report={'status':'FAIL' if missing else 'PASS','files':len(files),'calls':calls,'uniqueLiteralKeys':len(keys),'missing':missing}
(base/'live_key_audit.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps(report,ensure_ascii=False,indent=2))
