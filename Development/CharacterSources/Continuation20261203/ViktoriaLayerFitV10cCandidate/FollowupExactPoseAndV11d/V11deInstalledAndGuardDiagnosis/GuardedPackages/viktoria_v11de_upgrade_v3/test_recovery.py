"""Exercise transaction recovery decisions using temporary fake project data only."""
from pathlib import Path
import json,hashlib,tempfile,shutil
from post_exit_recovery import recover
sha=lambda p:hashlib.sha256(p.read_bytes()).hexdigest()
rows=[]
with tempfile.TemporaryDirectory(prefix='v11d-recovery-',dir=Path(__file__).parent) as tmp:
 base=Path(tmp);package=base/'package';project=base/'project';package.mkdir();project.mkdir()
 for name,success,drift in [('completed',True,False),('missing_success',False,False),('post_exit_drift',True,True),('explicit_failure_after_success',False,False)]:
  backup=package/name/'transaction_backup';backup.mkdir(parents=True);rel='Assets/model.glb';original=backup/rel;original.parent.mkdir(parents=True);original.write_bytes(b'old');target=project/rel;target.parent.mkdir(parents=True,exist_ok=True);target.write_bytes(b'candidate');(backup/'before-files.json').write_text(json.dumps({rel:sha(original)}));calls=[]
  if success:(backup/'install-receipt.json').write_text('{}');(backup/'installed-files.json').write_text(json.dumps({rel:sha(target)}))
  if name=='explicit_failure_after_success':(backup/'install-receipt.json').write_text('{}');(backup/'installed-files.json').write_text(json.dumps({rel:sha(target)}));(backup/'closed-editor-restore-required.json').write_text('{}')
  if drift:target.write_bytes(b'changed-after-success')
  def runner(args,check,timeout):
   calls.append(Path(args[1]).name)
   if calls[-1]=='restore_closed_editor.py':shutil.copy2(original,target)
   elif calls[-1]=='verify_post_exit.py':assert sha(target)==sha(original)
   else:raise AssertionError(args)
  result=recover(package,project,[backup],runner=runner)
  expected='POST_EXIT_INSTALL_FILES_VERIFIED_VISUAL_PENDING' if success and not drift else 'FAILED_INSTALL_CLOSED_EDITOR_RESTORED';assert result[0]['status']==expected;assert calls==([] if success and not drift else ['restore_closed_editor.py','verify_post_exit.py']);rows.append({'case':name,'status':'PASS','restoreCalls':calls})
 outside=base/'outside';outside.mkdir();(outside/'before-files.json').write_text('{}')
 try:recover(package,project,[outside]);raise RuntimeError('Escaping backup accepted')
 except AssertionError:rows.append({'case':'backup_path_escape_rejected','status':'PASS'})
 broken=package/'broken';broken.mkdir()
 try:recover(package,project,[broken]);raise AssertionError('Missing manifest accepted')
 except RuntimeError as e:assert 'manifest missing' in str(e);rows.append({'case':'missing_backup_manifest_rejected','status':'PASS'})
report={'status':'RECOVERY_ROUTING_TESTS_PASS','cases':rows,'realProjectWrites':False,'unityLaunched':False};(Path(__file__).parent/'recovery_test_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report))
