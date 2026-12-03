"""Read-only owning-source reconciliation; never imports or starts Unity."""
from pathlib import Path
import ast, csv, hashlib, io, json, re, struct
from datetime import datetime, timezone
from PIL import Image

ROOT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
WORK=Path('D:/Codex/2026-11-30/x20/work/review_repair')
ORIGINAL=Path('D:/Codex/2026-11-30/x20/outputs/independent_review/review_20261201_0215')
OUT=Path(__file__).parent
def sha(path): return hashlib.sha256(path.read_bytes()).hexdigest()
def load(path): return json.loads(path.read_text(encoding='utf-8-sig'))
def glb_metrics(path):
    raw=path.read_bytes(); length,kind=struct.unpack_from('<II',raw,12)
    doc=json.loads(raw[20:20+length]); offset=20+length
    binary=raw[offset+8:] if offset<len(raw) else b''
    tris=sum(doc['accessors'][p['indices']]['count']//3 for m in doc.get('meshes',[]) for p in m['primitives'] if 'indices' in p and p.get('mode',4)==4)
    images=[]
    for im in doc.get('images',[]):
        if 'bufferView' not in im: images.append({'external':im.get('uri')}); continue
        v=doc['bufferViews'][im['bufferView']]; start=v.get('byteOffset',0)
        with Image.open(io.BytesIO(binary[start:start+v['byteLength']])) as image:
            w,h=image.size; images.append({'width':w,'height':h,'bc7_mip_estimate_mib':w*h*4/3/1048576})
    meta=path.with_suffix(path.suffix+'.meta').read_text(encoding='utf-8-sig')
    fields={k:re.findall(r'\b'+k+r':\s*(\S+)',meta) for k in ['anisotropicFilterLevel','skinUpdateWhenOffscreen']}
    return {'bytes':len(raw),'sha256':hashlib.sha256(raw).hexdigest(),'triangles':tris,'meshes':len(doc.get('meshes',[])),'skins':len(doc.get('skins',[])), 'double_sided_materials':sum(bool(m.get('doubleSided')) for m in doc.get('materials',[])),'images':images, **fields}

matrix=list(csv.DictReader((ORIGINAL/'asset_matrix.csv').open(encoding='utf-8-sig',newline='')))
assets=[]
for row in matrix:
    path=ROOT/row['glb_path']; data={'id':row['asset_id'],'path':row['glb_path'],'present':path.exists(),'original_triangles':row['triangles']}
    if path.exists():
        try:data.update(glb_metrics(path))
        except Exception as exc:data['error']=str(exc)
    assets.append(data)

# Reuse only lexer functions. Old audit_live_keys shadows owning files with staging;
# this audit deliberately reads only Assets and its actual localization config.
module=ast.parse((WORK/'audio_localization/extract_localization.py').read_text(encoding='utf-8'))
ns={'json':json,'re':re,'literal':re.compile(r'@"(?:[^"]|"")*"|"(?:[^"\\]|\\.)*"',re.S)}
exec(compile(ast.Module(body=[n for n in module.body if isinstance(n,ast.FunctionDef)],type_ignores=[]),'<lexer>','exec'),ns)
zh=load(ROOT/'Assets/StreamingAssets/Config/Localization_ZH.json')['ruToZh']
missing=[]; keys=set(); files=list((ROOT/'Assets/Scripts/Runtime').rglob('*.cs'))
for path in files:
    source=path.read_text(encoding='utf-8-sig')
    for match in re.finditer(r'\b(LocalizationDB\.(?:T|FormatT|Tr|Format)|Banner)\s*\(',source):
        args=ns['args_at'](source,match.end())
        if not args:continue
        ru=ns['strings'](args[0]); inline=ns['strings'](args[2]) if len(args)==3 and match.group(1) in ['LocalizationDB.T','Banner'] else []
        for key in ru:
            if not re.search('[А-Яа-яЁё]',key):continue
            keys.add(key)
            if key not in zh and len(inline)!=len(ru):missing.append({'ru':key,'where':str(path.relative_to(ROOT))+':'+str(source[:match.start()].count('\n')+1)})

receipt=load(WORK/'acceptance_audit.json'); reports={}
for name,old in receipt['verified_report_receipts'].items():
    path=Path(old['path']); reports[name]={'exists':path.exists()}
    if path.exists():
        data=load(path); reports[name].update(sha256=sha(path),matches_historical_report=sha(path)==old['sha256'],status=data.get('status'),checks=data.get('passed',data.get('checks')),utc=data.get('utc'))
        if isinstance(reports[name]['checks'],list):reports[name]['checks']=len(reports[name]['checks'])
sources={str(p.relative_to(ROOT)):sha(p) for p in files}
scenes={p.stem:{'sha256':sha(p),'serialized_lod_groups':p.read_text(encoding='utf-8-sig').count('--- !u!205 &')} for p in (ROOT/'Assets/Scenes').glob('Floor*.unity')}
campaign=[]
for folder in ['qa','qa_tactics','qa_tactics_gatewait','qa_tactics_recovery','qa_carry_seat']:
    for path in (WORK/folder).glob('run_*/campaign-input-report.json'):
        data=load(path); campaign.append({'path':str(path),'status':data.get('status'),'stage':data.get('stage'),'failure':data.get('failure'),'transitions':data.get('floorTransitions'),'elapsed':data.get('elapsed')})
result={'utc':datetime.now(timezone.utc).isoformat(),'scope':'Owning sources and static GLB metadata; not imported GPU allocation, visual, profiler or player acceptance','original_findings':len(load(ORIGINAL/'findings.json')['findings']),'matrix_rows':len(matrix),'assets':assets,'scenes':scenes,'localization':{'files':len(files),'unique_literal_keys':len(keys),'zh_entries':len(zh),'missing':missing},'regression_reports':reports,'campaign_reports':campaign,'runtime_source_sha256':sources}
(OUT/'current_audit.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({'findings':result['original_findings'],'matrix_rows':len(matrix),'missing_assets':[a['id'] for a in assets if not a['present']],'asset_errors':[a for a in assets if 'error'in a],'scene_lods':{k:v['serialized_lod_groups']for k,v in scenes.items()},'localization':result['localization'],'reports':reports,'campaign':campaign},ensure_ascii=False,indent=2))
