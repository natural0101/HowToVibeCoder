"""CPU/offline safety checks. No desktop selection, clicks, Unity calls, or process mutations."""
from pathlib import Path
import json,datetime,hashlib,copy,os,unittest
from unittest.mock import patch
from types import SimpleNamespace
import owned_session as owned
import recovery_modal as recovery
import run_acceptance_owned as acceptance

BASE=Path(__file__).parent
OUT=BASE/'checks'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');OUT.mkdir(parents=True,exist_ok=False)
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()

class Checks(unittest.TestCase):
    def test_exact_modal_controls(self):
        button=lambda name,id:{'pid':42,'class':'Button','text':name,'control_id':id,'visible':True,'enabled':True,'hwnd':100+id}
        modal={'pid':42,'text':'Recovering Scene Backups','visible':True,'hwnd':100,'controls':[button('&Yes',6),button('&No',7)]}
        self.assertEqual(recovery.exact_no([modal],42)[1]['control_id'],7)
        for mutate in [lambda x:x.update(text='Unsaved scenes'),lambda x:x['controls'][1].update(enabled=False),lambda x:x['controls'][1].update(pid=43),lambda x:x['controls'][1].update(control_id=8),lambda x:x['controls'][1].update(text='Cancel')]:
            changed=copy.deepcopy(modal);mutate(changed)
            with self.assertRaises(RuntimeError):recovery.exact_no([changed],42)
        with self.assertRaises(RuntimeError):recovery.exact_no([modal,modal],42)

    def test_backup_copies_keep_source_and_sha(self):
        fixture=OUT/'project';backup=fixture/'Temp/__Backupscenes/0.backup';setup=fixture/'Library/LastSceneManagerSetup.txt'
        backup.parent.mkdir(parents=True);setup.parent.mkdir(parents=True)
        backup.write_bytes(b'fictional QA scene\x00'*100);setup.write_text('fictional scene setup',encoding='utf-8')
        before={str(p):sha(p) for p in [backup,setup]}
        with patch.object(recovery,'PROJECT',fixture):
            records=recovery.inventory();self.assertEqual(records['backup_scene_files'],1)
            copied=recovery.copy_backups(records,OUT/'backup-test')
            self.assertTrue(all(r['sha256']==r['copy_sha256'] for r in copied['files']))
            self.assertEqual(before,{str(p):sha(p) for p in [backup,setup]})
            stale=recovery.inventory();backup.write_bytes(b'changed fictional scene')
            with self.assertRaises(RuntimeError):recovery.copy_backups(stale,OUT/'refused-backup-test')

    def test_budget_does_not_extend_original_window(self):
        self.assertEqual(owned.WATCHDOG_SECONDS,180)
        self.assertEqual(owned.phase_budget(20,90),90)
        self.assertEqual(owned.phase_budget(130,90),10)
        self.assertEqual(owned.phase_budget(145,90),0)
        with self.assertRaises(ValueError):owned.phase_budget(0,91)

    def test_owned_identity_guards(self):
        folder=OUT/'owner-fixture';folder.mkdir();record=folder/'owner.json';snapshot=folder/'qa-session-state.pickle'
        birth=1700000000.0;snapshot.write_bytes(b'fixture only, never unpickled');os.utime(snapshot,(birth-1,birth-1))
        data={'pid':42,'desktop':'VibeReview_fixture','log':str(owned.STAGING/'live-editor.log')};record.write_text(json.dumps(data));os.utime(record,(birth,birth))
        process=SimpleNamespace(create_time=lambda:birth,name=lambda:'Unity.exe',exe=lambda:str(owned.EDITOR),cmdline=lambda:[str(owned.EDITOR),'-projectPath',str(owned.PROJECT)],environ=lambda:{'HTVC_AGENT_REVIEW':'1'},is_running=lambda:True)
        with patch.object(owned,'OWNER',record),patch.object(owned,'SNAPSHOT',snapshot),patch.object(owned.psutil,'Process',return_value=process),patch.object(owned.time,'time',return_value=birth+5):
            self.assertEqual(owned.OwnedSession(42).pid,42)
            with self.assertRaises(RuntimeError):owned.OwnedSession(43)
            process.environ=lambda:{}
            with self.assertRaises(RuntimeError):owned.OwnedSession(42)
            process.environ=lambda:{'HTVC_AGENT_REVIEW':'1'};process.cmdline=lambda:[str(owned.EDITOR),'-projectPath','C:/OtherProject']
            with self.assertRaises(RuntimeError):owned.OwnedSession(42)

    def test_failed_phase_still_requests_exit_first(self):
        calls=[]
        session=SimpleNamespace(age=10,pid=42,summary=lambda:{'pid':42},alive=lambda:True,check=lambda:None)
        child=SimpleNamespace(pid=99,poll=lambda:1)
        exit_result={'editor_exited':True,'requested':True}
        with patch.object(acceptance,'STAGING',OUT/'wrapper-fixture'),patch.object(acceptance,'OwnedSession',return_value=session),patch.object(acceptance.subprocess,'Popen',side_effect=lambda *a,**k:(calls.append('phase') or child)),patch.object(acceptance,'graceful_exit',side_effect=lambda *a:(calls.append('exit') or exit_result)):
            code=acceptance.main(['--expected-pid','42','--','fixture-acceptance-command'])
        self.assertEqual(code,1);self.assertEqual(calls,['phase','exit'])

    def test_exception_before_phase_still_requests_exit(self):
        session=SimpleNamespace(age=145,pid=42,summary=lambda:{'pid':42})
        with patch.object(acceptance,'STAGING',OUT/'wrapper-timeout-fixture'),patch.object(acceptance,'OwnedSession',return_value=session),patch.object(acceptance.subprocess,'Popen') as launch,patch.object(acceptance,'graceful_exit',return_value={'editor_exited':True}) as exit_call:
            self.assertEqual(acceptance.main(['--expected-pid','42','--','fixture-acceptance-command']),1)
            launch.assert_not_called();exit_call.assert_called_once()

    def test_no_direct_editor_termination_or_launch(self):
        source=(BASE/'owned_session.py').read_text(encoding='utf-8')+(BASE/'recovery_modal.py').read_text(encoding='utf-8')
        self.assertNotIn('.kill(',source);self.assertNotIn('.terminate(',source);self.assertNotIn('CreateProcess',source)
        self.assertIn("--allow-qa-recovery",source)

suite=unittest.defaultTestLoader.loadTestsFromTestCase(Checks)
with (OUT/'test.log').open('w',encoding='utf-8') as stream:result=unittest.TextTestRunner(stream=stream,verbosity=2).run(suite)
receipt={'status':'PASS_CPU_OFFLINE' if result.wasSuccessful() else 'FAIL','tests':result.testsRun,'failures':len(result.failures),'errors':len(result.errors),'sources':{p.name:sha(p) for p in BASE.glob('*.py')},'real_editor_launched':False,'real_desktop_selected':False,'real_no_clicked':False,'original_180_second_limit':True,'live_recovery_acceptance':False,'live_graceful_exit_acceptance':False,'checks_output':str(OUT)}
(BASE/'checks_receipt.json').write_text(json.dumps(receipt,indent=2),encoding='utf-8');print(json.dumps(receipt,indent=2))
raise SystemExit(0 if result.wasSuccessful() else 1)
