from pathlib import Path
import re,json,hashlib,subprocess,collections,difflib
s=Path(__file__).parent;p=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');install=s.parent/'viktoria_v7b_install_v4';backup=install/'atomic_20261203_081124_865_install/transaction_backup'
h=lambda b:hashlib.sha256(b).hexdigest()
manifest=json.loads((backup/'installed-files.json').read_text());cleanup=json.loads((install/'scene_cleanup_proposal.json').read_text());rows=[]
for path,expected in manifest.items():
 if path=='Assets/Scenes/Floor4_Security.unity':expected=cleanup['proposalSha256']
 actual=h((p/path).read_bytes());rows.append({'path':path,'expected':expected,'actual':actual,'match':actual==expected})
assert all(r['match'] for r in rows)
pat=re.compile(r'^--- !u!(\d+) &(-?\d+)(?: stripped)?\n',re.M)
def docs(text):
 ms=list(pat.finditer(text));return {m[2]:{'type':int(m[1]),'text':text[m.start():ms[i+1].start() if i+1<len(ms) else len(text)]} for i,m in enumerate(ms)}
def ref(text,name):
 m=re.search(r'^  '+re.escape(name)+r': \{fileID: (-?\d+)',text,re.M);return m[1] if m else None
def name(text):
 m=re.search(r'^  m_Name: (.*)$',text,re.M);return m[1] if m else None
def compare(old,new):
 a,b=docs(old),docs(new);added=b.keys()-a.keys();removed=a.keys()-b.keys();changed=[k for k in a.keys()&b.keys() if a[k]!=b[k]]
 return {'beforeDocuments':len(a),'afterDocuments':len(b),'addedByType':dict(collections.Counter(b[k]['type'] for k in added)),'removedByType':dict(collections.Counter(a[k]['type'] for k in removed)),'changed':[{'id':k,'type':b[k]['type'],'owner':name(b.get(ref(b[k]['text'],'m_GameObject'),{}).get('text','')),'diff':'\n'.join(difflib.unified_diff(a[k]['text'].splitlines(),b[k]['text'].splitlines(),n=1))} for k in changed],'embeddedMaterialsUnchanged':all(k in b and v==b[k] for k,v in a.items() if v['type']==21)},a,b,added
relative='Assets/Scenes/Floor4_Security.unity';current=(p/relative).read_text(encoding='utf-8-sig');before=(backup/relative).read_text(encoding='utf-8-sig');head=subprocess.check_output(['git','rev-parse','HEAD'],cwd=p,text=True).strip();headtext=subprocess.check_output(['git','show',head+':'+relative],cwd=p).decode('utf-8-sig').replace('\r\n','\n')
transaction,a,b,added=compare(before,current);git,_,_,_=compare(headtext,current)
rootgo=next(k for k,v in b.items() if v['type']==1 and name(v['text'])=='f4_hr_viktoria');roottr=next(k for k,v in b.items() if v['type']==4 and ref(v['text'],'m_GameObject')==rootgo)
transforms={k:v for k,v in b.items() if v['type']==4};go_to_tr={ref(v['text'],'m_GameObject'):k for k,v in transforms.items()}
def belongs(k):
 v=b[k];tr=k if v['type']==4 else go_to_tr.get(k if v['type']==1 else ref(v['text'],'m_GameObject'))
 seen=set()
 while tr and tr not in seen:
  if tr==roottr:return True
  seen.add(tr);tr=ref(transforms.get(tr,{}).get('text',''),'m_Father')
 return False
outside=[k for k in added if not belongs(k)];assert not outside,outside
report={'status':'READ_ONLY_INSTALLED_V7B_TIME0_AND_CLEANED_SCENE_VERIFIED','head':head,'installedFiles':rows,'transactionScene':transaction,'gitHeadScene':git,'allAddedDocumentsUnderCanonicalViktoriaAnchor':True,'lightCleanupAppliedExactProposal':True,'canonicalSourceTime0Sha256':manifest['Assets/Models/Floor4_Characters/f4_hr_viktoria.glb'],'candidateV10cInstalled':False}
(s/'installed_wip_audit.json').write_text(json.dumps(report,indent=2));print(json.dumps({k:v for k,v in report.items() if k!='installedFiles'},indent=2))
