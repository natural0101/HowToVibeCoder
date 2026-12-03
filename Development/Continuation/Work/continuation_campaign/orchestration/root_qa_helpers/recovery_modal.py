"""Read exact owned recovery modal. No is opt-in and follows verified backup copies."""
from pathlib import Path
import argparse,datetime,hashlib,json,shutil,time,os
import psutil,win32con,win32gui,win32process,win32service,win32api
from owned_session import OwnedSession,STAGING,PROJECT,OWNER

def sha(path):
    h=hashlib.sha256()
    with path.open('rb') as stream:
        for chunk in iter(lambda:stream.read(1024*1024),b''):h.update(chunk)
    return h.hexdigest()

def inventory():
    root=PROJECT/'Temp/__Backupscenes';paths=[]
    if root.exists():
        for p in sorted(root.rglob('*')):
            if p.is_symlink():raise RuntimeError('Backup symlink refused: '+str(p))
            if p.is_file():paths.append(p)
    setup=PROJECT/'Library/LastSceneManagerSetup.txt'
    if setup.exists():paths.append(setup)
    records=[]
    for p in paths:
        p.resolve().relative_to(PROJECT)
        stat=p.stat();digest=sha(p)
        if (p.stat().st_size,p.stat().st_mtime_ns)!=(stat.st_size,stat.st_mtime_ns):raise RuntimeError('Backup changed during read')
        records.append({'relative_path':p.relative_to(PROJECT).as_posix(),'bytes':stat.st_size,'mtime_ns':stat.st_mtime_ns,'sha256':digest})
    return {'backup_directory_exists':root.exists(),'backup_scene_files':sum(r['relative_path'].startswith('Temp/__Backupscenes/') for r in records),'files':records}

def copy_backups(before,out):
    for record in before['files']:
        source=PROJECT/record['relative_path'];target=out/'backup-copies'/record['relative_path']
        if sha(source)!=record['sha256']:raise RuntimeError('Backup source changed before copy')
        target.parent.mkdir(parents=True,exist_ok=True)
        if target.exists():raise RuntimeError('Backup destination already exists')
        shutil.copy2(source,target)
        if sha(target)!=record['sha256'] or sha(source)!=record['sha256']:raise RuntimeError('Backup copy failed SHA verification')
        record['copy']=str(target);record['copy_sha256']=sha(target)
    # Source files remain in place. No delete, move, or scene mutation.
    return before

def window_record(hwnd):
    _,pid=win32process.GetWindowThreadProcessId(hwnd)
    return {'hwnd':int(hwnd),'pid':pid,'class':win32gui.GetClassName(hwnd),'text':win32gui.GetWindowText(hwnd),'control_id':win32gui.GetDlgCtrlID(hwnd),'visible':bool(win32gui.IsWindowVisible(hwnd)),'enabled':bool(win32gui.IsWindowEnabled(hwnd))}

def windows_on(desktop,pid):
    windows=[]
    def visit(hwnd,_):
        record=window_record(hwnd)
        if record['pid']!=pid:return True
        children=[]
        win32gui.EnumChildWindows(hwnd,lambda child,unused:children.append(window_record(child)),None)
        record['controls']=children;windows.append(record);return True
    win32gui.EnumDesktopWindows(desktop,visit,None)
    return windows

def exact_no(windows,pid):
    matches=[w for w in windows if w['pid']==pid and w['visible'] and w['text']=='Recovering Scene Backups']
    if len(matches)!=1:raise RuntimeError('Exact single Recovering Scene Backups modal not found')
    modal=matches[0]
    def button(record,text,id):return record['pid']==pid and record['class']=='Button' and record['text'] in (text,'&'+text) and record['control_id']==id and record['visible'] and record['enabled']
    yes=[c for c in modal['controls'] if button(c,'Yes',win32con.IDYES)]
    no=[c for c in modal['controls'] if button(c,'No',win32con.IDNO)]
    if len(yes)!=1 or len(no)!=1:raise RuntimeError('Exact enabled Yes6/No7 controls not found; no click')
    return modal,no[0]

def main(argv=None):
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--expected-pid',required=True,type=int);p.add_argument('--allow-qa-recovery',action='store_true');p.add_argument('--wait-seconds',type=float,default=0)
    a=p.parse_args(argv)
    if not 0<=a.wait_seconds<=30:raise ValueError('Read-only observation wait must be0..30seconds')
    out=STAGING/'continuation_campaign/root_qa_helpers/recovery_receipts'/datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f');out.mkdir(parents=True,exist_ok=False)
    report={'status':'INSPECTING','allow_qa_recovery':a.allow_qa_recovery,'no_clicked':False,'observations':[],'backup_before':inventory(),'output':str(out)}
    def save(): (out/'receipt.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
    save();desktop=None
    try:
        try:session=OwnedSession(a.expected_pid)
        except psutil.NoSuchProcess:
            report['status']='NO_OWNED_EDITOR';report['owner_record']=json.loads(OWNER.read_text(encoding='utf-8'));return
        report['session']=session.summary()
        access=win32con.GENERIC_ALL if a.allow_qa_recovery else 0x0001|0x0040
        desktop=win32service.OpenDesktop(session.owner['desktop'],0,False,access)
        deadline=time.monotonic()+a.wait_seconds
        while True:
            session.check();windows=windows_on(desktop,session.pid)
            report['observations'].append({'utc':datetime.datetime.now(datetime.timezone.utc).isoformat(),'windows':windows})
            try:modal,no=exact_no(windows,session.pid);break
            except RuntimeError as exc:
                if time.monotonic()>=deadline:
                    report['status']='NO_MATCHING_MODAL';report['detail']=str(exc);return
                time.sleep(.5)
        report['modal']=modal
        if not a.allow_qa_recovery:report['status']='RECOVERY_MODAL_OBSERVED_READ_ONLY';return
        if session.age>120:raise RuntimeError('Too little original session budget for recovery; no click')
        report['backup_copies']=copy_backups(inventory(),out)
        report['status']='BACKUPS_VERIFIED_BEFORE_NO';save()
        expected_files=[(r['relative_path'],r['bytes'],r['sha256']) for r in report['backup_copies']['files']]
        current_files=[(r['relative_path'],r['bytes'],r['sha256']) for r in inventory()['files']]
        if current_files!=expected_files:raise RuntimeError('Backup set changed after copy; no click')
        session.check();current_modal,current_no=exact_no(windows_on(desktop,session.pid),session.pid)
        if current_no['hwnd']!=no['hwnd'] or current_modal['hwnd']!=modal['hwnd']:raise RuntimeError('Modal changed after backup; no click')
        original=win32service.GetThreadDesktop(win32api.GetCurrentThreadId())
        try:
            desktop.SetThreadDesktop()  # Required for BM_CLICK on the root-owned private desktop.
            report['no_send_attempted']=True;save()
            win32gui.SendMessageTimeout(no['hwnd'],win32con.BM_CLICK,0,0,win32con.SMTO_ABORTIFHUNG,2000)
            report['no_clicked']=True
        finally:original.SetThreadDesktop()
        deadline=time.monotonic()+3
        while win32gui.IsWindow(modal['hwnd']) and time.monotonic()<deadline:time.sleep(.1)
        report['modal_closed']=not win32gui.IsWindow(modal['hwnd'])
        report['status']='QA_RECOVERY_NO_SENT' if report['modal_closed'] else 'NO_SENT_MODAL_STILL_PRESENT'
        report['limits']='No Editor launch, no limit changes, no deletion/move, no owner-state restoration by helper.'
    except Exception as exc:
        report['status']='REFUSED_OR_FAILED';report['error']=str(exc);raise
    finally:
        if desktop:desktop.CloseDesktop()
        save();print(json.dumps({'status':report['status'],'no_clicked':report['no_clicked'],'receipt':str(out/'receipt.json')},ensure_ascii=False),flush=True)

if __name__=='__main__':main()
