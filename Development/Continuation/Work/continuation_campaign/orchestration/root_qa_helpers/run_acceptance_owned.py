"""Run one root acceptance phase, request owned Editor exit in finally, then analyze offline."""
from pathlib import Path
import argparse,datetime,json,subprocess,time
from owned_session import OwnedSession,STAGING,phase_budget,graceful_exit

TERMINAL={'PASS','FAIL','FAILED','ERROR','CHECKPOINT_SAVED','CAMPAIGN_FINAL_REACHED','STOPPED'}

def read_terminal(path):
    if path is None or not path.exists():return None
    try:data=json.loads(path.read_text(encoding='utf-8-sig'))
    except (OSError,json.JSONDecodeError):return None
    if isinstance(data,dict) and data.get('status') in TERMINAL:return data['status']
    return None

def main(argv=None):
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('--expected-pid',required=True,type=int)
    p.add_argument('--phase-seconds',type=float,default=90)
    p.add_argument('--report',type=Path,help='Optional new report: terminal status triggers immediate exit, even if phase command waits.')
    p.add_argument('command',nargs=argparse.REMAINDER)
    a=p.parse_args(argv);args=a.command
    if args and args[0]=='--':args=args[1:]
    if not args:raise ValueError('Provide one root-approved acceptance command after --; no Editor launch commands')
    # Refuse known Editor-launch entry points. This wrapper never starts Unity itself.
    if Path(args[0]).name.lower() in {'unity.exe','unityhub.exe','unityhub'} or any(Path(x).name=='live_editor.py' for x in args):raise ValueError('Editor launch is outside acceptance wrapper scope')
    if Path(args[0]).name.lower() in {'unity','unity.cmd'} and (len(args)<2 or args[1]!='command'):raise ValueError('Only unity command may run inside acceptance wrapper')
    out=STAGING/'continuation_campaign/root_qa_helpers/acceptance_receipts'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');out.mkdir(parents=True,exist_ok=False)
    session=OwnedSession(a.expected_pid)
    report={'status':'STARTING','session':session.summary(),'phase_seconds_requested':a.phase_seconds,'output':str(out),'owner_state_restore':'Must be verified from live_editor launcher after exit; helper does not restore or claim native exit code.'}
    process=None;stdout=None;stderr=None;code=1
    try:
        budget=phase_budget(session.age,a.phase_seconds);report['phase_seconds_allowed']=budget
        if budget<=0:raise RuntimeError('No acceptance time remains before age140s graceful-exit boundary')
        if a.report and a.report.exists():raise RuntimeError('Report already exists; refuse stale terminal evidence')
        stdout=(out/'phase.stdout.log').open('w',encoding='utf-8');stderr=(out/'phase.stderr.log').open('w',encoding='utf-8')
        # No shell interpolation; this child is the caller-provided acceptance phase, not Editor.
        process=subprocess.Popen(args,stdout=stdout,stderr=stderr)
        report['phase_pid']=process.pid;report['status']='RUNNING';deadline=time.monotonic()+budget
        while True:
            terminal=read_terminal(a.report)
            if terminal:
                report['terminal_report_status']=terminal
                report['status']='TERMINAL_REPORT';code=0 if terminal in {'PASS','CHECKPOINT_SAVED','CAMPAIGN_FINAL_REACHED'} else 1
                break
            child_code=process.poll()
            if child_code is not None:
                report['phase_exit_code']=child_code;report['status']='PHASE_EXITED';code=0 if child_code==0 else 1
                break
            if not session.alive():raise RuntimeError('Owned Editor exited during acceptance; inspect launcher result')
            session.check()
            if time.monotonic()>=deadline:raise TimeoutError('Acceptance phase bounded deadline reached')
            time.sleep(.2)
    except BaseException as exc:
        report['status']='PHASE_FAILED';report['error']=type(exc).__name__+': '+str(exc);code=1
    finally:
        # Exit request comes before waiting on a failed/stuck acceptance child or offline analysis.
        try:report['graceful_exit']=graceful_exit(session,out)
        except Exception as exc:report['graceful_exit']={'error':str(exc),'watchdog_seconds_unchanged':180};code=1
        if process and process.poll() is None:
            try:process.wait(timeout=2)
            except subprocess.TimeoutExpired:
                # Only this helper's acceptance child. Never terminate Editor or unrelated PIDs.
                process.terminate();report['acceptance_child_terminated']=True
        if stdout:stdout.close()
        if stderr:stderr.close()
        report['session_age_on_return']=session.age
        if not report.get('graceful_exit',{}).get('editor_exited') and not report.get('graceful_exit',{}).get('already_exited'):code=1
        (out/'receipt.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
        print(json.dumps({'status':report['status'],'exit_code':code,'receipt':str(out/'receipt.json'),'graceful_exit':report.get('graceful_exit')},ensure_ascii=False),flush=True)
    return code

if __name__=='__main__':raise SystemExit(main())
