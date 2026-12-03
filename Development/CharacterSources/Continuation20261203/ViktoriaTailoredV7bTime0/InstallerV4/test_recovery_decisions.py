"""Exercise post-exit branch control without Unity or real project writes."""
from pathlib import Path
import json,hashlib,tempfile,subprocess
from post_exit_recovery import recover
s=Path(__file__).parent
with tempfile.TemporaryDirectory(prefix='viktoria-v4-recovery-') as tmp:
    root=Path(tmp);package=root/'package';project=root/'project';package.mkdir();project.mkdir()
    (project/'target').write_bytes(b'installed');digest=hashlib.sha256(b'installed').hexdigest();calls=[]
    def fake_runner(cmd,**kwargs):calls.append(Path(cmd[1]).name)
    def setup(name,success,expected):
        backup=package/name/'transaction_backup';backup.mkdir(parents=True);(backup/'before-files.json').write_text('{}')
        if success:(backup/'install-receipt.json').write_text('{}');(backup/'installed-files.json').write_text(json.dumps({'target':expected}))
        return backup
    good=setup('good',True,digest);rows=recover(package,project,[good],fake_runner);assert not calls and rows[0]['status']=='POST_EXIT_INSTALL_FILES_VERIFIED_VISUAL_PENDING'
    fail=setup('fail',False,None);rows=recover(package,project,[fail],fake_runner);assert calls==['restore_closed_editor.py','verify_post_exit.py'] and rows[0]['status']=='FAILED_INSTALL_CLOSED_EDITOR_RESTORED'
    calls.clear();drift=setup('drift',True,'wrong');rows=recover(package,project,[drift],fake_runner);assert calls==['restore_closed_editor.py','verify_post_exit.py'] and rows[0]['installedPostExitMismatches']==['target']
    def reject(cmd,**kwargs):raise subprocess.CalledProcessError(1,cmd)
    error=setup('error',False,None)
    try:recover(package,project,[error],reject);raise AssertionError('Failed restore was accepted')
    except subprocess.CalledProcessError:assert not (error/'root-wrapper-result.json').exists()
report={'status':'POST_EXIT_RECOVERY_BRANCH_TEST_PASS','successDoesNotRestore':True,'missingSuccessRestoresAndVerifies':True,'successHashDriftRestoresAndVerifies':True,'failedRestoreNeverAccepted':True,'unityLaunched':False,'realProjectWrites':False}
(s/'recovery_test_receipt.json').write_text(json.dumps(report,indent=2));print(json.dumps(report,indent=2))
