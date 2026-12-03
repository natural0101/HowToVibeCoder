"""Read-only Unity YAML document comparison against exact preinstall backup."""
from pathlib import Path
import re,json,hashlib,difflib,collections
s=Path(__file__).parent;p=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');backup=s/'atomic_20261203_081124_865_install/transaction_backup'
relative='Assets/Scenes/Floor4_Security.unity';old=(backup/relative).read_text(encoding='utf-8-sig');new=(p/relative).read_text(encoding='utf-8-sig')
pattern=re.compile(r'^--- !u!(\d+) &(-?\d+)(?: stripped)?\n',re.M)
def docs(text):
    matches=list(pattern.finditer(text));result={}
    for i,m in enumerate(matches):result[m[2]]={'type':int(m[1]),'text':text[m.start():matches[i+1].start() if i+1<len(matches) else len(text)]}
    return result
def ref(text,name):
    m=re.search(r'^  '+re.escape(name)+r': \{fileID: (-?\d+)',text,re.M);return m[1] if m else None
def field(text,name):
    m=re.search(r'^  '+re.escape(name)+r': (.*)$',text,re.M);return m[1] if m else None
def describe(doc,all_docs):
    go=ref(doc['text'],'m_GameObject');owner=all_docs.get(go,{}).get('text','');return {'type':doc['type'],'name':field(doc['text'],'m_Name'),'gameObjectId':go,'gameObjectName':field(owner,'m_Name'),'script':field(doc['text'],'m_Script')}
a,b=docs(old),docs(new);added=sorted(b.keys()-a.keys(),key=int);removed=sorted(a.keys()-b.keys(),key=int);changed=sorted((k for k in a.keys()&b.keys() if a[k]['text']!=b[k]['text']),key=int)
records=[]
for key in changed:
    left=a[key]['text'].splitlines();right=b[key]['text'].splitlines();diff=list(difflib.unified_diff(left,right,n=2));records.append({'id':key,**describe(b[key],b),'beforeName':field(a[key]['text'],'m_Name'),'diff':'\n'.join(diff)})
addedrows=[{'id':k,**describe(b[k],b)} for k in added];removedrows=[{'id':k,**describe(a[k],a)} for k in removed]
report={'status':'READ_ONLY_OBJECT_ID_SCENE_DIFF','backupSceneSha256':hashlib.sha256((backup/relative).read_bytes()).hexdigest(),'currentSceneSha256':hashlib.sha256((p/relative).read_bytes()).hexdigest(),'documentCounts':{'before':len(a),'after':len(b)},'addedByType':dict(collections.Counter(r['type'] for r in addedrows)),'removedByType':dict(collections.Counter(r['type'] for r in removedrows)),'changedByType':dict(collections.Counter(r['type'] for r in records)),'added':addedrows,'removed':removedrows,'changed':records}
(s/'scene_object_diff.json').write_text(json.dumps(report,indent=2))
print(json.dumps({k:report[k] for k in ['status','documentCounts','addedByType','removedByType','changedByType']},indent=2))
for row in records:print(json.dumps({k:row[k] for k in ['id','type','name','gameObjectName','script']},ensure_ascii=False))
