from pathlib import Path
import os,sys,subprocess
if '--worker' not in sys.argv:raise SystemExit(subprocess.run([sys.executable,'-X','utf8',__file__,'--worker'],env=dict(os.environ,OPENBLAS_NUM_THREADS='2',OMP_NUM_THREADS='2'),timeout=120).returncode)
s=Path(__file__).parent;script=s.parent/'viktoria_hem_collar_review/verify_scoped_v11d.py';exec(script.read_text().split('old=GLB(')[0]);s=Path(__file__).parent;m=json.loads((s/'manifest.json').read_text());repo=Path(m['project']);rows=[]
def images(g):
 result=[]
 for image in g.j.get('images',[]):
  view=g.j['bufferViews'][image['bufferView']];start=view.get('byteOffset',0);data=g.bin[start:start+view['byteLength']];result.append({'name':image.get('name'),'mime':image['mimeType'],'sha256':hashlib.sha256(data).hexdigest()})
 return result
for model in m['models']:
 old=GLB(repo/model['target']);new=GLB(Path(model['source']));assert images(old)==images(new);assert old.j.get('textures')==new.j.get('textures') and old.j.get('samplers')==new.j.get('samplers');assert old.j['materials']==new.j['materials'];patch=json.loads(Path(model['patch']).read_text());assert patch['sourceSha256']==hashlib.sha256(old.b).hexdigest() and patch['candidateSha256']==model['sha256'];assert hashlib.sha256(new.b).hexdigest()==model['sha256'];assert hashlib.sha256(Path(model['patch']).read_bytes()).hexdigest()==model['patchSha256'];rows.append({'lod':model['lod'],'allEmbeddedImagesExactToInstalledV7b':True,'imageCount':len(images(new)),'texturesSamplersMaterialsExact':True,'candidateSha256':model['sha256'],'patchSourceAndCandidateExact':True})
report={'status':'PAYLOAD_FILE_TEXTURE_AND_PATCH_INTEGRITY_PASS','rows':rows,'assetsWritten':False};(s/'payload_integrity_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
