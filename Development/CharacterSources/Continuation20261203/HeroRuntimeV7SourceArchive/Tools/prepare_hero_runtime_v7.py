"""Create new staging-only V7 from already verified source28 export; never touch Assets."""
from pathlib import Path
import json,hashlib,shutil
O=Path(__file__).parent;S=O/'hero_runtime_v7';V6=O/'hero_runtime_v6';QA=O/'hero_runtime_v6';C=O/'hero_garment_v17/candidate_neck28'
R=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert not S.exists(),'Do not overwrite a package'
old=json.loads((V6/'candidate_manifest.json').read_text())
for name,value in json.loads((V6/'PACKAGE_SHA256.json').read_text()).items():assert sha(V6/name)==value,name
for row in old['payload']:assert sha(R/row['target'])==row['sha256'],row['target']
delta=json.loads((C/'verification/export_delta_audit.json').read_text());roundtrip=json.loads((C/'verification/export_roundtrip.json').read_text())
assert delta['pass'] and delta['headOnlyNormalDelta'] and delta['geometryUVWeightsMaterialsImagesRigExact'] and delta['otherModulesExact']==32
assert roundtrip['pass'] and roundtrip['boneCount']==49 and roundtrip['moduleCount']==33 and roundtrip['maxPosedSeamGapM']==0
assert sha(C/'verification/Hero90s_Unity.glb')==delta['candidateModelSHA']==roundtrip['GLBSHA256']
S.mkdir()
def copy(src,target):
 target=S/target;target.parent.mkdir(parents=True,exist_ok=True);shutil.copy2(src,target)
for p in C.iterdir():
 if p.is_file():copy(p,Path('Source')/p.name)
copy(O/'hero_garment_v17/finish_neck28.py','Source/finish_neck28.py')
for name in ['HeroWeaponPoseDriver.cs','HeroRigidAttachments.cs','HeroRigidAttachments.cs.meta','Staged.Runtime.ref.dll']:
 copy(V6/name,name)
copy(C/'verification/Hero90s_Unity.glb','Models/Hero90s_Unity.glb')
copy(C/'verification/export_roundtrip.json','Models/export_roundtrip.json')
copy(C/'verification/export_delta_audit.json','export_delta_audit.json')
copy(C/'verification/export_receipt.json','analysis_export_receipt.json')
shutil.copytree(QA/'root_acceptance',S/'root_acceptance',ignore=shutil.ignore_patterns('generated','__pycache__','syntax_receipt.json'))
copy(QA/'run_review_phase.py','run_review_phase.py')
for name in ['install_root.py','test_installer.py']:
 text=(V6/name).read_text().replace('v6','v7').replace('V6','V7').replace('V4','V6')
 (S/name).write_text(text)
profile=json.loads((V6/'Config/hero_shotgun_grip_v16.json').read_text());profile['modelSha256']=sha(S/'Models/Hero90s_Unity.glb')
(S/'Config').mkdir();(S/'Config/hero_shotgun_grip_v16.json').write_text(json.dumps(profile,indent=2))
before=json.loads((V6/'Config/hero_shotgun_grip_v16.json').read_text());assert {k:v for k,v in before.items() if k!='modelSha256'}=={k:v for k,v in profile.items() if k!='modelSha256'}
changed={'Assets/Models/Hero/Hero90s_Unity.glb':'Models/Hero90s_Unity.glb','Assets/Config/hero_shotgun_grip_v16.json':'Config/hero_shotgun_grip_v16.json'}
base={p:sha(R/p) for p in old['baseFiles']}
for rel in base:copy(R/rel,Path('root_rollback')/rel)
payload=[{'source':src,'target':dst,'sha256':sha(S/src),'changed':True,'new':False} for dst,src in changed.items()]
payload.extend({'source':None,'target':row['target'],'sha256':row['sha256'],'changed':False,'new':False} for row in old['payload'] if row['target'] not in changed)
manifest={'status':'STAGED_CPU_VERIFIED_FREEZE_PENDING','baseline':'Exact installed runtimeV6','baseFiles':base,'preserveFiles':{p:h for p,h in base.items() if p not in changed and p!='Assets/Resources/GameAssetRegistry.asset'},'absentBefore':[],'payload':payload,'changedFiles':list(changed),'sourceModel':'Source/Hero_Garment28_Neutral.blend','sourceSHA256':sha(S/'Source/Hero_Garment28_Neutral.blend'),'verification':{'sourceScopedNeckRootAccepted':False,'sourceFrontRootAccepted':False,'sourceMinus45RootAccepted':False,'exportDeltaAudit':True,'restPoseArticulationRoundtrip':True,'bones':49,'modules':33,'primitives':39,'otherModulesByteExact':32,'runtimeCSharpByteExactV6':True,'configChangeOnly':'modelSha256','geometryUVWeightsMaterialsImagesRigExactV6':True,'onlyLowerHeadNeckNormalsChanged':True,'unityAccepted':False,'standaloneAccepted':False},'unresolved':['Pocket and cuff visual findings unchanged','Source front/minus45 root review pending','Unity neck/palettes/runtime review pending','Exact standalone acceptance pending'],'rollback':'INSTALL_PLAN.md; root_rollback exact V6 snapshot; registry restore only tracked own post-hash'}
(S/'candidate_manifest.json').write_text(json.dumps(manifest,indent=2))
(S/'package_provenance.json').write_text(json.dumps({'model':'Promoted exact previously verified analysis export; no second export or source mutation','modelSHA':profile['modelSha256'],'sourceSHA':manifest['sourceSHA256'],'geometryDelta':'Only lower head/neck custom normals; hidden planar cap normal-fan sharp flags changed in source; topology/UV/weights/materials/textures unchanged','qa':'Targeted four-capture original/gray front/posed with existing frame/viewport/mask/material/cleanup guards','productionWrites':False},indent=2))
print(json.dumps({'status':'STAGED','modelSHA':profile['modelSha256'],'sourceSHA':manifest['sourceSHA256'],'changedFiles':list(changed)}))
