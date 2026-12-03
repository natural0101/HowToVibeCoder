"""One-time V7 freeze after CPU tests and root's two source-view acceptances."""
from pathlib import Path
import json,hashlib,os
O=Path(__file__).parent;S=O/'hero_runtime_v7';R=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity')
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
assert not (S/'PACKAGE_SHA256.json').exists()
m=json.loads((S/'candidate_manifest.json').read_text())
for path,value in m['baseFiles'].items():assert sha(R/path)==value,path
assert json.loads((S/'root_acceptance/syntax_receipt.json').read_text())['status']=='CPU_SYNTAX_PASS'
assert json.loads((S/'installer_test_receipt.json').read_text())['pass']
assert sha(S/m['sourceModel'])==m['sourceSHA256']
assert sha(S/'Models/Hero90s_Unity.glb')==json.loads((S/'Models/export_roundtrip.json').read_text())['GLBSHA256']
views=[]
for view in ['front','minus45_right']:
 p=Path(os.environ['TEMP'])/'teamon-codex-artifacts/hero-neck-source-review/candidate_neck28'/f'{view}.png'
 assert p.is_file();views.append({'view':view,'path':str(p),'sha256':sha(p),'rootViewed':True,'rootVerdict':'SCOPED_PASS'})
review={'status':'ROOT_SOURCE_RENDER_SCOPED_PASS','sourceSHA256':m['sourceSHA256'],'views':views,'scope':'Lateral lower-neck shading only; thin side stripes removed, shape/collar preserved','receivedFrom':'root direct messages after view_image','unityAccepted':False,'standaloneAccepted':False}
(S/'Source/root_scoped_review.json').write_text(json.dumps(review,indent=2))
m['status']='FROZEN_CPU_VERIFIED_ROOT_INSTALL_AND_UNITY_PENDING';m['verification'].update(sourceScopedNeckRootAccepted=True,sourceFrontRootAccepted=True,sourceMinus45RootAccepted=True)
m['unresolved'].remove('Source front/minus45 root review pending')
(S/'candidate_manifest.json').write_text(json.dumps(m,indent=2))
files={str(p.relative_to(S)).replace('\\','/'):sha(p) for p in S.rglob('*') if p.is_file() and '__pycache__' not in p.parts and 'generated' not in p.parts}
(S/'PACKAGE_SHA256.json').write_text(json.dumps(files,indent=2));print(json.dumps({'status':'FROZEN','files':len(files),'sourceSHA':m['sourceSHA256'],'modelSHA':m['payload'][0]['sha256'],'assetsWritten':False}))
