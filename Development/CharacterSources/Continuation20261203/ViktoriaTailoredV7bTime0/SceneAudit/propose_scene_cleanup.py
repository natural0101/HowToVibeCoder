"""Read-only owning-scene audit; write only a narrowly filtered staging proposal."""
from pathlib import Path
import json,re,hashlib,collections,runpy
s=Path(__file__).parent
ns=runpy.run_path(str(s/'audit_scene_diff.py'))
a,b=ns['a'],ns['b'];old,new=ns['old'],ns['new'];report=ns['report'];guid='474bcb49853aa07438625e644c072ee6'
added=[row for row in report['added'] if row['type']==114]
assert len(added)==32 and all(guid in row['script'] for row in added)
removed=set();replacements={};pairs=[]
for row in added:
    identifier=row['id'];go=row['gameObjectId'];assert go in a and go in b and a[go]['type']==b[go]['type']==1
    entry=f'  - component: {{fileID: {identifier}}}\n'
    assert b[go]['text'].count(entry)==1
    assert b[go]['text'].replace(entry,'')==a[go]['text'],'Owner has changes beyond one added component'
    assert len(re.findall(r'fileID: '+re.escape(identifier)+r'(?=[,}])',new))==1,'AdditionalLightData referenced elsewhere'
    removed.add(identifier);replacements[go]=a[go]['text'];pairs.append({'componentId':identifier,'ownerGameObjectId':go,'ownerName':row['gameObjectName'],'scriptGuid':guid})
assert len(replacements)==32
prefix=new[:next(ns['pattern'].finditer(new)).start()]
proposal=prefix+''.join(replacements.get(key,doc['text']) for key,doc in b.items() if key not in removed)
proposed=ns['docs'](proposal)
assert set(proposed)==set(b)-removed
assert all(proposed[key]['text']==(a[key]['text'] if key in replacements else doc['text']) for key,doc in b.items() if key not in removed)
materials=[key for key,doc in a.items() if doc['type']==21]
assert all(key in b and b[key]['text']==a[key]['text'] for key in materials)
(s/'Floor4_Security.scoped_light_cleanup.unity').write_text(proposal,encoding='utf-8',newline='\n')
receipt={'status':'STAGED_PROPOSAL_NOT_APPLIED','owningSceneSha256':report['currentSceneSha256'],'proposalSha256':hashlib.sha256((s/'Floor4_Security.scoped_light_cleanup.unity').read_bytes()).hexdigest(),'removedAddedLightDataCount':32,'restoredOnlyComponentListsCount':32,'otherInstalledDocumentsByteIdentical':True,'existingEmbeddedMaterialDocuments':len(materials),'embeddedMaterialContentChanged':0,'ownerNames':dict(collections.Counter(p['ownerName'] for p in pairs)),'pairs':pairs,'appliedToAssets':False,'sceneReorderNormalized':False}
(s/'scene_cleanup_proposal.json').write_text(json.dumps(receipt,indent=2));print(json.dumps({k:v for k,v in receipt.items() if k!='pairs'},indent=2))
