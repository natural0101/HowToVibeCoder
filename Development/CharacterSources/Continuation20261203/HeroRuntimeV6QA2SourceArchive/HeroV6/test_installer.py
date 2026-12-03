"""Offline transaction/fail-closed tests on synthetic staging fixtures only."""
from pathlib import Path
import contextlib,hashlib,importlib.util,io,json,sys,tempfile
S=Path(__file__).parent
spec=importlib.util.spec_from_file_location('v6_installer',S/'install_root.py');module=importlib.util.module_from_spec(spec);spec.loader.exec_module(module)
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
checks=[]
with tempfile.TemporaryDirectory(prefix='v6-fixture-',dir=S) as td:
 base=Path(td);package=base/'package';project=base/'synthetic-project';package.mkdir();project.mkdir()
 paths=['model.bin','config.json','model.meta','Assets/Resources/GameAssetRegistry.asset']
 old={paths[0]:b'OLD-MODEL',paths[1]:b'OLD-CONFIG',paths[2]:b'GUID-STAYS',paths[3]:b'OLD-REGISTRY'}
 for name,value in old.items():
  p=project/name;p.parent.mkdir(parents=True,exist_ok=True);p.write_bytes(value);backup=package/'root_rollback'/name;backup.parent.mkdir(parents=True,exist_ok=True);backup.write_bytes(value)
 (package/'new-model.bin').write_bytes(b'NEW-MODEL');(package/'new-config.json').write_bytes(b'NEW-CONFIG')
 manifest={'baseFiles':{n:sha(project/n) for n in paths},'preserveFiles':{'model.meta':sha(project/'model.meta')},'changedFiles':paths[:2],'payload':[{'target':paths[0],'source':'new-model.bin','sha256':sha(package/'new-model.bin'),'changed':True},{'target':paths[1],'source':'new-config.json','sha256':sha(package/'new-config.json'),'changed':True}]}
 (package/'candidate_manifest.json').write_text(json.dumps(manifest));(package/'PACKAGE_SHA256.json').write_text(json.dumps({str(p.relative_to(package)):sha(p) for p in package.rglob('*') if p.is_file()}))
 module.S=package;module.PROJECT=project;module.closed=lambda:None
 def run(action):
  sys.argv=['install_root.py',action,'--root-authorized']
  with contextlib.redirect_stdout(io.StringIO()):module.main()
 def fails(action):
  try:run(action)
  except (AssertionError,RuntimeError):return True
  return False
 run('preflight');checks.append('exact-baseline-preflight')
 (project/'model.bin').write_bytes(b'FOREIGN');assert fails('install');assert (project/'config.json').read_bytes()==old['config.json'];checks.append('foreign-base-refused-before-write');(project/'model.bin').write_bytes(old['model.bin'])
 run('install');run('verify-installed');assert (project/'model.meta').read_bytes()==old['model.meta'];checks.append('two-file-install-preserves-guid')
 (project/'config.json').write_bytes(b'FOREIGN');assert fails('rollback');assert (project/'model.bin').read_bytes()==b'NEW-MODEL';checks.append('foreign-payload-blocks-rollback');(project/'config.json').write_bytes(b'NEW-CONFIG')
 registry=project/paths[3];registry.write_bytes(b'FOREIGN-REGISTRY');assert fails('rollback');checks.append('untracked-registry-blocks-rollback')
 (package/'registry-post.json').write_text(json.dumps({'sha256':sha(registry)}));run('rollback');assert all((project/n).read_bytes()==v for n,v in old.items());checks.append('tracked-registry-and-both-files-restored')
 replace=module.replace;triggered=False
 def fail_second(source,target):
  global triggered
  if source==package/'new-config.json' and not triggered:triggered=True;raise RuntimeError('Synthetic second-copy fault')
  replace(source,target)
 module.replace=fail_second;assert fails('install');assert all((project/n).read_bytes()==v for n,v in old.items());module.replace=replace;checks.append('second-copy-failure-restores-pair')
 (package/'new-model.bin').write_bytes(b'TAMPERED');assert fails('preflight');checks.append('frozen-tamper-refused')
report={'pass':True,'checks':checks,'realRepositoryWrites':False,'unityLaunched':False};(S/'installer_test_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
