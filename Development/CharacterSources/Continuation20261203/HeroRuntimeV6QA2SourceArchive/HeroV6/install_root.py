"""ROOT ONLY mutations. Default preflight is read-only. No Unity launch/Git."""
from pathlib import Path
import argparse,hashlib,json,os,shutil,tempfile,psutil
S=Path(__file__).resolve().parent;PROJECT=Path(r'C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
def frozen():
 hashes=json.loads((S/'PACKAGE_SHA256.json').read_text())
 for name,value in hashes.items():assert sha(S/name)==value,'Frozen package changed: '+name
 return json.loads((S/'candidate_manifest.json').read_text())
def closed():
 for p in psutil.process_iter(['name','cmdline']):
  if (p.info['name'] or '').lower()!='unity.exe':continue
  cmd=p.info['cmdline'] or []
  if '-projectPath' in cmd and Path(cmd[cmd.index('-projectPath')+1]).resolve()==PROJECT:raise RuntimeError('Close the root-owned target Unity before file changes')
def replace(source,target):
 # Same-directory temporary file makes each replacement atomic. The guarded
 # model/config pair is restored together if either replacement fails.
 fd,tmp=tempfile.mkstemp(prefix='.htvc-v6-',dir=target.parent);os.close(fd);tmp=Path(tmp)
 try:shutil.copyfile(source,tmp);os.replace(tmp,target)
 finally:
  if tmp.exists():tmp.unlink()
def basecheck(m):
 for rel,value in m['baseFiles'].items():assert sha(PROJECT/rel)==value,'Installed base changed: '+rel
def installed(m):
 for row in m['payload']:assert sha(PROJECT/row['target'])==row['sha256'],'Installed V6 mismatch: '+row['target']
 for rel,value in m['preserveFiles'].items():assert sha(PROJECT/rel)==value,'Preserved file changed: '+rel
def main():
 parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('action',choices=('preflight','install','verify-installed','rollback'),nargs='?',default='preflight');parser.add_argument('--root-authorized',action='store_true');args=parser.parse_args();m=frozen()
 if args.action=='preflight':basecheck(m);print(json.dumps({'status':'EXACT_BASE_AND_FROZEN_PACKAGE_PASS','changedFiles':m['changedFiles'],'mutation':False}));return
 if args.action=='verify-installed':installed(m);print(json.dumps({'status':'EXACT_INSTALLED_V6_PASS','mutation':False}));return
 assert args.root_authorized,'Root must explicitly pass --root-authorized';closed()
 if args.action=='install':
  basecheck(m)
  try:
   for row in m['payload']:
    if row['changed']:replace(S/row['source'],PROJECT/row['target'])
   installed(m)
  except Exception:
   for rel in m['changedFiles']:replace(S/'root_rollback'/rel,PROJECT/rel)
   raise
  (S/'install-receipt.json').write_text(json.dumps({'status':'INSTALLED_ROOT_IMPORT_PENDING','changedFiles':m['changedFiles'],'modelSHA':m['payload'][0]['sha256']},indent=2));print('Installed exact model/config only; root import and visual checks pending.');return
 # Refuse foreign changes instead of clobbering later work.
 for row in m['payload']:
  current=sha(PROJECT/row['target']);assert current in {row['sha256'],m['baseFiles'][row['target']]},'Foreign payload change blocks rollback: '+row['target']
 for rel,value in m['preserveFiles'].items():assert sha(PROJECT/rel)==value,'Preserved file changed before rollback: '+rel
 registry='Assets/Resources/GameAssetRegistry.asset';current=sha(PROJECT/registry);baseline=m['baseFiles'][registry]
 if current!=baseline:
  post=S/'registry-post.json';assert post.exists() and json.loads(post.read_text())['sha256']==current,'Registry has untracked changes; inspect before rollback'
 for rel in m['changedFiles']:replace(S/'root_rollback'/rel,PROJECT/rel)
 if current!=baseline:replace(S/'root_rollback'/registry,PROJECT/registry)
 basecheck(m);(S/'rollback-receipt.json').write_text(json.dumps({'status':'EXACT_V5_RESTORED_ROOT_REIMPORT_PENDING'},indent=2));print('Exact V5 model/config restored; root must reimport and verify.')
if __name__=='__main__':main()
