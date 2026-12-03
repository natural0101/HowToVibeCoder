"""Root-only ordinary-desktop native finale probe. Default is read-only preflight.

No foreground forcing, runtime injection, callbacks or state-field mutation.
Only --run installs the hash-locked genuine checkpoint, with exact rollback.
Native focus and route have not been tested until an actual root receipt exists.
"""
from pathlib import Path
import argparse, ctypes, importlib.util, json, math, os, pickle, subprocess, sys, threading, time, uuid
import win32api, win32con, win32event, win32gui, win32job, win32process
from PIL import ImageGrab
from finale_contract import *
from preflight import inspect, EXE, WORK, HERE, sha

spec = importlib.util.spec_from_file_location('menu_helpers', HERE.parent / 'standalone_menu_qa_v2/run_menu_review.py')
helpers = importlib.util.module_from_spec(spec); spec.loader.exec_module(helpers)

class Session:
    def __init__(self, folder, report):
        self.folder, self.report = folder, report
        self.process = self.thread = self.job = self.hwnd = None
        self.started = time.monotonic(); self.deadline = self.started + 180
        self.timer = None; self.held = set(); self.shot_id = 0
        self.continuous = False; self.gain = None; self.save_index = 0

    def event(self, action, **data):
        self.report['events'].append(dict(seconds=round(time.monotonic()-self.started, 3), action=action, **data))

    def guard(self, focus=True):
        require(time.monotonic() < self.deadline, 'Hard 180-second session deadline')
        require(self.process is not None and win32event.WaitForSingleObject(self.process, 0) == win32con.WAIT_TIMEOUT,
                'Owned player exited unexpectedly')
        if focus:
            require(self.hwnd and win32gui.GetForegroundWindow() == self.hwnd, 'Owned foreground lost; native input stopped')
            require(win32process.GetWindowThreadProcessId(self.hwnd)[1] == self.pid, 'Window ownership changed')
            require(win32gui.GetClientRect(self.hwnd)[2:] == (1920, 1080), 'Unexpected client dimensions')

    def wait(self, seconds, focus=True):
        until = time.monotonic() + seconds
        while time.monotonic() < until:
            self.guard(focus); time.sleep(min(.02, max(0, until-time.monotonic())))

    def launch(self, suffix):
        require(not helpers.players_or_editors(), 'Concurrent Editor/player before launch')
        startup = win32process.STARTUPINFO()
        # Ordinary visible startup. No ShowWindow/SetForegroundWindow/Alt tricks.
        startup.dwFlags = win32con.STARTF_USESHOWWINDOW; startup.wShowWindow = win32con.SW_SHOWNORMAL
        env = os.environ.copy(); env['HTVC_AGENT_REVIEW'] = '1'
        for key in ('OMP_NUM_THREADS', 'OPENBLAS_NUM_THREADS', 'MKL_NUM_THREADS'): env[key] = '2'
        self.log = self.folder / ('Player_' + suffix + '.log')
        command = subprocess.list2cmdline([str(EXE), '-screen-width', '1920', '-screen-height', '1080',
            '-screen-fullscreen', '0', '-popupwindow', '-job-worker-count', '2', '-logFile', str(self.log)])
        self.job = win32job.CreateJobObject(None, '')
        limits = win32job.QueryInformationJobObject(self.job, win32job.JobObjectExtendedLimitInformation)
        limits['BasicLimitInformation']['LimitFlags'] = win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
        win32job.SetInformationJobObject(self.job, win32job.JobObjectExtendedLimitInformation, limits)
        self.process, self.thread, self.pid, _ = win32process.CreateProcess(str(EXE), command, None, None,
            False, win32con.CREATE_SUSPENDED, env, str(EXE.parent), startup)
        win32job.AssignProcessToJobObject(self.job, self.process)
        allowed, _ = win32process.GetProcessAffinityMask(self.process)
        win32process.SetProcessAffinityMask(self.process, sum([1 << i for i in range(64) if allowed & (1 << i)][:2]))
        job = self.job
        self.timer = threading.Timer(max(.01, self.deadline-time.monotonic()), lambda: win32job.TerminateJobObject(job, 124))
        self.timer.daemon = True; self.timer.start()
        win32process.ResumeThread(self.thread)
        self.hwnd = None; end = time.monotonic() + 15
        while time.monotonic() < end:
            self.guard(False); found = []
            def window(hwnd, _):
                if win32gui.IsWindowVisible(hwnd) and win32process.GetWindowThreadProcessId(hwnd)[1] == self.pid and win32gui.GetClassName(hwnd) == 'UnityWndClass': found.append(hwnd)
            win32gui.EnumWindows(window, None)
            if found: self.hwnd = found[0]; break
            time.sleep(.1)
        require(self.hwnd, 'No owned Unity window')
        end = time.monotonic() + 5
        while win32gui.GetForegroundWindow() != self.hwnd and time.monotonic() < end: self.wait(.1, False)
        self.guard(); self.wait(3); self.capture('menu_' + suffix)
        self.event('normal_launch_owned_foreground', pid=self.pid)

    def capture(self, name):
        self.guard(); self.shot_id += 1
        x, y = win32gui.ClientToScreen(self.hwnd, (0, 0))
        path = self.folder / (f'{self.shot_id:03d}_' + name + '.png')
        ImageGrab.grab(bbox=(x, y, x+1920, y+1080), all_screens=True).save(path)
        self.report['screenshots'].append(str(path)); self.event('capture', name=name)

    def key(self, code, seconds=.09):
        self.guard(); self.held.add(code); win32api.keybd_event(code, 0, 0, 0)
        try: self.wait(seconds)
        finally:
            win32api.keybd_event(code, 0, win32con.KEYEVENTF_KEYUP, 0); self.held.discard(code)
        self.event('native_key', code=code, duration=seconds)

    def click(self, x, y):
        self.guard(); win32api.SetCursorPos(win32gui.ClientToScreen(self.hwnd, (x, y))); self.wait(.08)
        self.guard(); win32api.mouse_event(win32con.MOUSEEVENTF_LEFTDOWN, 0, 0)
        try: self.wait(.08)
        finally: win32api.mouse_event(win32con.MOUSEEVENTF_LEFTUP, 0, 0)
        self.event('native_click', x=x, y=y)

    def mouse(self, dx, dy):
        # Small increments reduce OS acceleration variance; authored saves measure actual gain.
        for x, y in ((int(round(dx)), 0), (0, int(round(dy)))):
            while x or y:
                self.guard(); sx=max(-5,min(5,x)); sy=max(-5,min(5,y))
                win32api.mouse_event(win32con.MOUSEEVENTF_MOVE, sx, sy)
                x-=sx; y-=sy; self.wait(.004)
        self.wait(.12); self.event('native_mouse', dx=dx, dy=dy)

    def save(self, label):
        require(not self.continuous, 'Pause/save prohibited during continuous final passage')
        target = helpers.SAVES[0]; previous = sha(target)
        self.key(win32con.VK_ESCAPE); self.wait(.2); self.click(955, 516)
        until=time.monotonic()+2
        while sha(target)==previous and time.monotonic()<until: self.wait(.05)
        require(sha(target)!=previous, 'Native Pause Save did not author changed bytes')
        raw=target.read_bytes(); state=json.loads(raw); self.save_index+=1
        name=f'{self.save_index:02d}_{label}.json'; (self.folder/name).write_bytes(raw)
        self.event('authored_pause_save', path=name, sha256=sha(target), position=state['PlayerPos'], yaw=state['PlayerYaw'], pitch=state['PlayerPitch'])
        self.key(win32con.VK_ESCAPE); self.wait(.15)
        return state

    def orient(self, state, yaw, pitch):
        # Re-read native result, at most two attempts. No direct rotation writes.
        for attempt in range(2):
            dyaw=delta_angle(yaw,state['PlayerYaw']); dpitch=pitch-state['PlayerPitch']
            if abs(dyaw)<=1.2 and abs(dpitch)<=1.2: return state
            self.mouse(dyaw/self.gain, -dpitch/self.gain)
            state=self.save('aim')
        require(abs(delta_angle(yaw,state['PlayerYaw']))<=1.2 and abs(pitch-state['PlayerPitch'])<=1.2, 'Native aim did not converge')
        return state

    def walk(self, state, point):
        x,z=point
        for attempt in range(3):
            px,py,pz,_,_=pose(state); distance=math.hypot(x-px,z-pz)
            if distance<=.24: return state
            state=self.orient(state,math.degrees(math.atan2(x-px,z-pz))%360,0)
            before=distance; self.key(ord('W'),min(distance/3.4, 2.2)); self.wait(.1)
            state=self.save('waypoint')
            px,py,pz,_,_=pose(state); distance=math.hypot(x-px,z-pz)
            require(py<.7 and before-distance>.1, 'Route blocked or wrong elevation: stop; no jump/teleport recovery')
        require(distance<=.3, 'Waypoint did not converge within bounded attempts')
        return state

    def close(self):
        for key in self.held: win32api.keybd_event(key,0,win32con.KEYEVENTF_KEYUP,0)
        self.held.clear()
        if self.process is not None:
            if win32event.WaitForSingleObject(self.process,0)==win32con.WAIT_TIMEOUT:
                if self.hwnd and win32gui.IsWindow(self.hwnd): win32gui.PostMessage(self.hwnd,win32con.WM_CLOSE,0,0)
                if win32event.WaitForSingleObject(self.process,5000)==win32con.WAIT_TIMEOUT:
                    if self.job is not None: win32job.TerminateJobObject(self.job,124)
                    # Handle a failure before AssignProcessToJobObject too.
                    if win32event.WaitForSingleObject(self.process,2000)==win32con.WAIT_TIMEOUT: win32api.TerminateProcess(self.process,124)
                    require(win32event.WaitForSingleObject(self.process,3000)!=win32con.WAIT_TIMEOUT,'Owned process did not exit')
            code=win32process.GetExitCodeProcess(self.process); self.report['exitCodes'].append(code)
        if self.timer: self.timer.cancel(); self.timer.join(timeout=.5); self.timer=None
        if self.job:
            if win32job.QueryInformationJobObject(self.job,win32job.JobObjectBasicAccountingInformation)['ActiveProcesses']:
                win32job.TerminateJobObject(self.job,124)
                end=time.monotonic()+3
                while win32job.QueryInformationJobObject(self.job,win32job.JobObjectBasicAccountingInformation)['ActiveProcesses'] and time.monotonic()<end: time.sleep(.02)
            require(win32job.QueryInformationJobObject(self.job,win32job.JobObjectBasicAccountingInformation)['ActiveProcesses']==0,'Owned process tree still alive')
            self.job.Close(); self.job=None
        if self.thread: self.thread.Close(); self.thread=None
        if self.process: self.process.Close(); self.process=None
        self.hwnd=None

def route(session, parent):
    session.launch('initial'); session.click(232,415); session.wait(8)
    session.capture('loaded_F4'); session.mouse(30,0); state=session.save('native_calibration')
    before_exit(state,parent,0)
    require(math.dist(tuple(state['PlayerPos'].values()),tuple(parent['PlayerPos'].values()))<.2,'Loaded pose differs')
    session.gain=delta_angle(state['PlayerYaw'],parent['PlayerYaw'])/30
    require(.02<=session.gain<=2,'Native mouse gain outside safe bounds')
    for point in WAYPOINTS: state=session.walk(state,point); before_exit(state,parent,0)
    dyaw,dpitch=aim(state,-4,1,-22)
    state=session.orient(state,state['PlayerYaw']+dyaw,state['PlayerPitch']+dpitch)
    session.capture('verdict_prompt'); session.key(ord('E')); session.wait(.15); state=session.save('signed_verdict')
    before_exit(state,parent,1)
    session.key(ord('E')); session.wait(.15); state=session.save('repeat_verdict_no_extra_reward'); before_exit(state,parent,1)
    state=session.walk(state,(0,-20.4)); state=session.orient(state,180,20); before_exit(state,parent,1)
    session.capture('closed_exit_before_first_E'); session.continuous=True
    session.key(ord('E')); session.event('final_exit_single_E')
    for i in range(7): session.wait(2); session.capture('exit_opening_'+str(i))
    require(not upper(json.loads(helpers.SAVES[0].read_bytes()))['Finished'],'Premature completion before passage')
    # No Escape, extra E, callbacks, reload or save between first exit E and Victory.
    session.key(ord('W'),1.12); session.wait(.2); session.capture('inside_cabin')
    session.wait(7); state=json.loads(helpers.SAVES[0].read_bytes()); final_save(state,parent)
    raw=helpers.SAVES[0].read_bytes(); (session.folder/'authored_final_save.json').write_bytes(raw)
    session.capture('victory'); session.click(1278,777); session.wait(.5); session.capture('final_main_menu')
    session.click(232,415); session.wait(8); session.capture('continue_final_victory')
    require(helpers.SAVES[0].read_bytes()==raw,'Continue changed final save')
    session.close(); session.launch('relaunch'); session.click(232,415); session.wait(8)
    session.capture('relaunch_continue_final_victory'); require(helpers.SAVES[0].read_bytes()==raw,'Relaunch changed final save')
    session.report['finalSaveSha256']=sha(helpers.SAVES[0]); session.report['routeEvidenceReady']=True

def main():
    parser=argparse.ArgumentParser(description=__doc__); parser.add_argument('--run',action='store_true'); args=parser.parse_args()
    preflight=inspect()
    if not args.run: print(json.dumps(preflight,indent=2)); return 0
    require(not helpers.players_or_editors(),'Editor/player active; root must serialize sessions')
    require(not (WORK/'qa-session-state.pickle').exists(),'Un-restored root state snapshot')
    lock=win32event.CreateMutex(None,False,'Local\\HTVC_StandaloneMenuReview_State')
    if win32api.GetLastError()==183: lock.Close(); raise RuntimeError('Another QA session owns state')
    folder=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-standalone-finale'/ (time.strftime('%Y%m%d_%H%M%S')+'_'+uuid.uuid4().hex[:8])
    folder.mkdir(parents=True,exist_ok=False)
    report={'status':'FAIL','preflight':preflight,'errors':[],'events':[],'screenshots':[],'exitCodes':[],
            'visualReview':'PENDING','nativeInput':'OS keyboard/mouse with continuous owned-foreground guard',
            'fixtures':'Exact genuine checkpoint installed once, never edited; no runtime fixtures', 'folder':str(folder)}
    saved=None; session=Session(folder,report)
    try:
        ctypes.windll.user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
        report['payloadBefore']=helpers.fingerprint(EXE)
        require(not helpers.players_or_editors(),'Concurrent Editor/player before snapshot')
        saved=(helpers.registry_snapshot(),helpers.registry_snapshot(helpers.EDITOR_KEY),{p:p.read_bytes() if p.exists() else None for p in helpers.SAVES})
        (folder/'private_state_before.pickle').write_bytes(pickle.dumps(saved))
        checkpoint=Path(preflight['parent']['checkpoint']); parent=json.loads(checkpoint.read_bytes())
        require(sha(checkpoint)==PARENT_SHA,'Parent changed before installation')
        helpers.SAVES[0].parent.mkdir(parents=True,exist_ok=True); helpers.SAVES[0].write_bytes(checkpoint.read_bytes())
        print(json.dumps({'folder':str(folder),'deadlineSeconds':180}),flush=True)
        route(session,parent)
    except Exception as error: report['errors'].append(type(error).__name__+': '+str(error))
    finally:
        try:
            session.close(); require(not helpers.players_or_editors(),'Concurrent process prevents restore; recovery retained')
            if saved is not None:
                prefs,editor,saves=saved
                helpers.restore_registry(prefs); helpers.restore_registry(editor,helpers.EDITOR_KEY)
                for path,raw in saves.items():
                    if raw is None: path.unlink(missing_ok=True)
                    elif not path.exists() or path.read_bytes()!=raw: path.parent.mkdir(parents=True,exist_ok=True); path.write_bytes(raw)
                report['prefsRestored']=helpers.registry_snapshot()==prefs
                report['editorPrefsRestored']=helpers.registry_snapshot(helpers.EDITOR_KEY)==editor
                report['savesAndCharacterRestored']=all((p.read_bytes() if p.exists() else None)==raw for p,raw in saves.items())
                require(all(report.get(k) for k in ('prefsRestored','editorPrefsRestored','savesAndCharacterRestored')),'Exact restore mismatch')
                (folder/'private_state_before.pickle').rename(folder/'private_state_restored.pickle')
            report['payloadUnchanged']=helpers.fingerprint(EXE)==report.get('payloadBefore'); require(report['payloadUnchanged'],'Payload changed')
            report['logFailures']=[]
            for path in folder.glob('Player_*.log'):
                content=path.read_text(encoding='utf-8-sig',errors='replace')
                report['logFailures']+=helpers.CRASH.findall(content)+helpers.EXCEPTION.findall(content)
                report['logFailures']+=[line for line in content.splitlines() if '[LunExit]' in line or '[GameSaveSystem]' in line and ('failed' in line.lower() or 'interrupted' in line.lower())]
            require(not report['logFailures'],'Runtime/fallback/save failure in log')
            require(all(code==0 for code in report['exitCodes']),'Forced/nonzero owned process exit')
        except Exception as error: report['errors'].append('Cleanup: '+str(error))
        lock.Close()
        if report.get('routeEvidenceReady') and not report['errors']: report['status']='NATIVE_EVIDENCE_READY_VISUAL_REVIEW_REQUIRED'
        report['elapsedSeconds']=time.monotonic()-session.started
        (folder/'receipt.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
        print(json.dumps({'status':report['status'],'errors':report['errors'],'folder':str(folder)}),flush=True)
    return 0 if report['status']=='NATIVE_EVIDENCE_READY_VISUAL_REVIEW_REQUIRED' else 1

if __name__=='__main__': raise SystemExit(main())
