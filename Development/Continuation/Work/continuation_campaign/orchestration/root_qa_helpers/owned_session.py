"""Root-only ownership and bounded graceful exit. Never starts or kills an Editor."""
from pathlib import Path
import json,os,subprocess,time
import psutil

STAGING=Path('D:/Codex/2026-11-30/x20/work/review_repair')
PROJECT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
EDITOR=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Unity.exe').resolve()
OWNER=STAGING/'live-editor-process.json'
SNAPSHOT=STAGING.parent/'qa-session-state.pickle'
WATCHDOG_SECONDS=180
EXIT_START_AGE=140

def same_path(a,b):return os.path.normcase(os.path.abspath(a))==os.path.normcase(os.path.abspath(b))

class OwnedSession:
    def __init__(self,expected_pid):
        self.owner_bytes=OWNER.read_bytes();self.owner=json.loads(self.owner_bytes)
        if self.owner['pid']!=expected_pid:raise RuntimeError('Expected PID differs from live_editor ownership record')
        if not self.owner['desktop'].startswith('VibeReview_'):raise RuntimeError('Not an approved private review desktop')
        if not same_path(self.owner['log'],STAGING/'live-editor.log'):raise RuntimeError('Unexpected owner log path')
        self.pid=expected_pid;self.process=psutil.Process(self.pid);self.birth=self.process.create_time()
        if self.process.name().lower()!='unity.exe' or not same_path(self.process.exe(),EDITOR):raise RuntimeError('Owned PID is not the approved Editor')
        args=self.process.cmdline()
        try:project=args[args.index('-projectPath')+1]
        except (ValueError,IndexError):raise RuntimeError('Owned process lacks exact -projectPath')
        if not same_path(project,PROJECT):raise RuntimeError('Wrong project')
        if self.process.environ().get('HTVC_AGENT_REVIEW')!='1':raise RuntimeError('Process is not an approved HTVC_AGENT_REVIEW session')
        if abs(OWNER.stat().st_mtime-self.birth)>15:raise RuntimeError('Ownership record timestamp does not match process birth')
        if not SNAPSHOT.exists():raise RuntimeError('Pending owner-state snapshot missing')
        if SNAPSHOT.stat().st_mtime>self.birth+2 or self.birth-SNAPSHOT.stat().st_mtime>300:raise RuntimeError('Snapshot does not belong to this recent launch')
        self.check()

    @property
    def age(self):return time.time()-self.birth
    def alive(self):
        try:return self.process.is_running() and psutil.Process(self.pid).create_time()==self.birth
        except psutil.NoSuchProcess:return False
    def check(self):
        if not self.alive():raise RuntimeError('Owned Editor exited or PID was reused')
        if OWNER.read_bytes()!=self.owner_bytes:raise RuntimeError('Another root-owned session replaced the ownership record')
        if self.age>=WATCHDOG_SECONDS:raise RuntimeError('Original180second session budget already exhausted')
    def summary(self):return {'pid':self.pid,'birth':self.birth,'desktop':self.owner['desktop'],'age_seconds':self.age,'approved_project':str(PROJECT),'snapshot_exists':SNAPSHOT.exists()}

def phase_budget(age,requested):
    if requested<=0 or requested>90:raise ValueError('Acceptance phase budget must be1..90seconds')
    return max(0,min(float(requested),EXIT_START_AGE-age))

def command(session,args,timeout):
    session.check()
    result=subprocess.run(['unity','command',*map(str,args),'--caller','plugin','--skill','unity-cli','--project-path',str(PROJECT),'--pid',str(session.pid),'--format','json'],capture_output=True,text=True,encoding='utf-8',timeout=timeout)
    if result.returncode:raise RuntimeError('Owned CLI command failed: '+result.stdout[-2000:]+' '+result.stderr[-1000:])
    return {'returncode':result.returncode,'stdout':result.stdout[-4000:],'stderr':result.stderr[-1000:]}

def graceful_exit(session,out):
    """Best effort within a bounded19s window; original launcher remains authoritative."""
    receipt={'requested':False,'watchdog_seconds_unchanged':WATCHDOG_SECONDS,'errors':[]}
    if not session.alive():return {**receipt,'already_exited':True}
    try:
        receipt['auto_tick']=command(session,['editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'],5)
    except Exception as exc:receipt['errors'].append('auto_tick: '+str(exc))
    if session.alive():
        snippet=out/'request-exit.cs'
        snippet.write_text('if (System.Diagnostics.Process.GetCurrentProcess().Id != '+str(session.pid)+') throw new System.InvalidOperationException("Wrong owned Editor");\nUnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(0); return true;\n',encoding='utf-8')
        try:
            receipt['exit_command']=command(session,['script','eval','--file',snippet,'--timeout','6'],8)
            receipt['requested']=True
        except Exception as exc:receipt['errors'].append('exit: '+str(exc))
    deadline=time.monotonic()+6
    while session.alive() and time.monotonic()<deadline:time.sleep(.2)
    receipt['editor_exited']=not session.alive()
    receipt['owner_restore']='Read live_editor launcher terminal receipt; this helper does not restore state or claim native exit code.'
    return receipt
