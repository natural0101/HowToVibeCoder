"""One-time staging freeze and exact rollback snapshot. Never writes repo."""
from pathlib import Path
import json,hashlib,shutil
S=Path(__file__).parent;R=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity');sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert not (S/'candidate_manifest.json').exists() and not (S/'PACKAGE_SHA256.json').exists(),'Package already frozen'
old=json.loads((S.parent/'hero_runtime_v4/candidate_manifest.json').read_text())
for row in old['payload']:assert sha(R/row['target'])==row['sha256'],'V4 baseline drift: '+row['target']
assert json.loads((S/'export_delta_audit.json').read_text())['pass']
assert json.loads((S/'Models/export_roundtrip.json').read_text())['pass']
assert json.loads((S/'root_acceptance/syntax_receipt.json').read_text())['status']=='CPU_SYNTAX_PASS'
changed={'Assets/Models/Hero/Hero90s_Unity.glb':'Models/Hero90s_Unity.glb','Assets/Config/hero_shotgun_grip_v16.json':'Config/hero_shotgun_grip_v16.json'}
paths=list(dict.fromkeys([r['target'] for r in old['payload']]+['Assets/Models/Hero/Hero90s_Unity.glb.meta','Assets/Config/hero_shotgun_grip_v16.json.meta','Assets/Scripts/Runtime/Player/HeroWeaponPoseDriver.cs.meta','Assets/Resources/GameAssetRegistry.asset']))
base={p:sha(R/p) for p in paths}
for rel in paths:
 target=S/'root_rollback'/rel;target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(R/rel,target)
payload=[{'source':src,'target':dst,'sha256':sha(S/src),'changed':True,'new':False} for dst,src in changed.items()]
payload.extend({'source':None,'target':row['target'],'sha256':row['sha256'],'changed':False,'new':False} for row in old['payload'] if row['target'] not in changed)
preserve={p:h for p,h in base.items() if p not in changed and p!='Assets/Resources/GameAssetRegistry.asset'}
manifest={'status':'FROZEN_CPU_VERIFIED_ROOT_INSTALL_AND_UNITY_PENDING','baseline':'Exact installed runtimeV4','baseFiles':base,'preserveFiles':preserve,'absentBefore':[],'payload':payload,'changedFiles':list(changed),'sourceModel':'Source/Hero_Garment26b_Neutral.blend','sourceSHA256':sha(S/'Source/Hero_Garment26b_Neutral.blend'),'verification':{'sourceScopedNeckRootAccepted':True,'exportDeltaAudit':True,'restPoseArticulationRoundtrip':True,'bones':49,'modules':33,'primitives':39,'otherModulesByteExact':32,'runtimeCSharpByteExactV4':True,'configChangeOnly':'modelSha256','unityAccepted':False,'standaloneAccepted':False},'unresolved':['Pocket visual finding is unchanged; root A/B pending','Whole character Unity/standalone visual acceptance pending'],'rollback':'INSTALL_PLAN.md; root_rollback exact V4 snapshot; registry restore only tracked own post-hash'}
(S/'candidate_manifest.json').write_text(json.dumps(manifest,indent=2))
files={str(p.relative_to(S)).replace('\\','/'):sha(p) for p in S.rglob('*') if p.is_file() and '__pycache__' not in p.parts and 'generated' not in p.parts}
(S/'PACKAGE_SHA256.json').write_text(json.dumps(files,indent=2));print(json.dumps({'status':'FROZEN','files':len(files),'changedFiles':list(changed),'sourceSHA':manifest['sourceSHA256'],'modelSHA':payload[0]['sha256']}))
