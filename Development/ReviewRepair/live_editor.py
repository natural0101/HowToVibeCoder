import json, os, subprocess, uuid, time
from pathlib import Path
import psutil, win32con, win32event, win32process, win32service, win32job

project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
editor=Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Unity.exe')
folder=Path(__file__).parent
assert not any(p.info['name'] and p.info['name'].lower() in ('unity.exe','howtovibecoder.exe') for p in psutil.process_iter(['name'])), 'Another Unity/Player session is active'
log=folder/'live-editor.log'
desktop_name='VibeReview_'+uuid.uuid4().hex
desktop=win32service.CreateDesktop(desktop_name,0,win32con.GENERIC_ALL,None)
startup=win32process.STARTUPINFO(); startup.lpDesktop='winsta0\\'+desktop_name
startup.dwFlags=win32con.STARTF_USESHOWWINDOW; startup.wShowWindow=win32con.SW_SHOWNOACTIVATE
review_env=os.environ.copy();review_env['HTVC_AGENT_REVIEW']='1'
max_seconds=180
command=subprocess.list2cmdline([str(editor),'-force-d3d11','-disableManagedDebugger','-projectPath',str(project),'-logFile',str(log)])
job=win32job.CreateJobObject(None,"")
limits=win32job.QueryInformationJobObject(job,win32job.JobObjectExtendedLimitInformation)
limits['BasicLimitInformation']['LimitFlags']=win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE
win32job.SetInformationJobObject(job,win32job.JobObjectExtendedLimitInformation,limits)
process,thread,pid,_=win32process.CreateProcess(str(editor),command,None,None,False,win32con.CREATE_NO_WINDOW | win32con.CREATE_SUSPENDED,review_env,str(project),startup)
try:
 win32job.AssignProcessToJobObject(job,process)
 win32process.ResumeThread(thread)
except Exception:
 win32process.TerminateProcess(process,1)
 thread.Close();process.Close();job.Close();desktop.CloseDesktop()
 raise
(folder/'live-editor-process.json').write_text(json.dumps({'pid':pid,'desktop':desktop_name,'log':str(log)}),encoding='utf-8')
print(json.dumps({'pid':pid,'log':str(log)}),flush=True)
started=time.monotonic()
try:
 while win32event.WaitForSingleObject(process,1000)!=0:
  if time.monotonic()-started>=max_seconds:
   owned=psutil.Process(pid)
   children=owned.children(recursive=True)
   for child in children:
    try: child.terminate()
    except psutil.NoSuchProcess: pass
   owned.terminate()
   psutil.wait_procs([owned,*children],timeout=5)
   for child in [owned,*children]:
    if child.is_running():
     try: child.kill()
     except psutil.NoSuchProcess: pass
   print(json.dumps({'watchdog':'closed','maxSeconds':max_seconds}),flush=True)
   break
 print(json.dumps({'nativeExitCode':win32process.GetExitCodeProcess(process)}),flush=True)
finally:
 job.Close()  # Also kills descendants if launcher exits or is interrupted.
 win32event.WaitForSingleObject(process,5000)
 thread.Close(); process.Close(); desktop.CloseDesktop()
 # Restore the exact QA snapshot only after the owned Editor has exited.
 state=folder.parent/'qa-session-state.pickle'
 if state.exists() and not psutil.pid_exists(pid):
  previous=state.with_suffix('.restored.pickle')
  if previous.exists(): previous.rename(previous.with_name('qa-session-state.prior-'+uuid.uuid4().hex+'.pickle'))
  subprocess.run([os.sys.executable,str(folder.parent/'qa_session_state.py'),'restore'],check=True,cwd=folder.parent.parent,timeout=30)
