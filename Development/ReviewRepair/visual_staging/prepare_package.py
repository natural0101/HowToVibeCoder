from pathlib import Path
import json,hashlib,os,struct
S=Path(__file__).parent
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
rows=[];sources={}
for manifest in ['signs.replacements.json','lighting.replacements.json','environment.replacements.json','wardrobe_shadow.replacements.json']:
 for r in json.loads((S/manifest).read_text(encoding='utf-8')):
  n=Path(r['file']).name
  if n not in sources:sources[n]=(S/'source_snapshot'/n).read_text(encoding='utf-8-sig')
  assert sources[n].count(r['old'])==r['count'],(manifest,n,r['old'])
  sources[n]=sources[n].replace(r['old'],r['new']);rows.append(r)
for n,t in sources.items():assert t==(S/'edited'/n).read_text(encoding='utf-8'),n
(S/'all.replacements.json').write_text(json.dumps(rows,ensure_ascii=False,indent=2),encoding='utf-8')
names=['f1_noc_display','f2_retro_terminal','f2_product_board','f3_valve_sign_bracket','f3_reactor_core','f3_trading_terminal_0','f3_trading_terminal_1','f4_polygraph','f4_room_header','f4_contract_lectern','f4_archive_cabinet','f4_evidence_bench','upgrade_terminal','audit_terminal_0','audit_terminal_1','audit_terminal_2']
files=[];models=[]
for n in names:
 p=S/'models'/(n+'.glb');report=json.loads(p.with_suffix('.json').read_text());assert report['sha256']==sha(p) and report['nonManifoldEdges']==0
 b=p.read_bytes();j=json.loads(b[20:20+struct.unpack_from('<I',b,12)[0]]);assert not any(m.get('doubleSided',False) for m in j['materials']),n
 target='Assets/Models/'+('Floor1_AAA' if n.startswith('f1_') else 'Floor'+n[1]+'_CAD' if n.startswith(('f2_','f3_','f4_')) else 'Upper_CAD')+'/'+p.name
 files.append(dict(source=str(p.relative_to(S)),target=target,sha256=sha(p)))
 if n.startswith('f1_'):files.append(dict(source=str(p.relative_to(S)),target='3D_Handoff_Floor1/04_out_glb_from_3d_chat/'+p.name,sha256=sha(p)))
 report['inspectionImage']=str(Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-cad'/(n+'.png'));models.append(report)
for n in ['SceneShadowBudget.cs','EnvironmentReviewValidator.cs']:
 files.append(dict(source=n,target='Assets/Scripts/Editor/'+n,sha256=sha(S/n)))
for lang in ['en','zh']:
 for p in sorted((S/'localized'/lang).glob('*.png')):
  files.append(dict(source=str(p.relative_to(S)),target='Assets/Art/Decals/review_'+p.stem+'_'+lang+'.png',sha256=sha(p)))
result=dict(status='STAGED_ONLY',dependencies=['GP006 department_depth runtime','boss_reactor_material runtime','audio_localization WorldSignLocalizer with bitmap_rules.txt'],replacements='all.replacements.json',files=files,models=models)
(S/'manifest.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
print('PACKAGE_READY',len(rows),'patches',len(sources),'sources',len(models),'models',sum(m['bytes'] for m in models),'bytes')
