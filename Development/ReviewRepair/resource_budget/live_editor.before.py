import json, os, subprocess, uuid
from pathlib import Path
import psutil, win32con, win32event, win32process, win32service

project=Path(r'C:\Users\se-20\.gemini\antigravity\scratch\HowToVibeCoder_Unity')
editor=Path(r'C:\Users\se-20\UnityEditors\6000.3.29f1\Editor\Unity.exe')
folder=Path(__file__).parent
assert not any(p.info['name'] and p.info['name'].lower() in ('unity.exe','howtovibecoder.exe') for p in psutil.process_iter(['name'])), 'Another Unity/Player session is active'
log=folder/'live-editor.log'
desktop_name='VibeReview_'+uuid.uuid4().hex
desktop=win32service.CreateDesktop(desktop_name,0,win32con.GENERIC_ALL,None)
startup=win32process.STARTUPINFO(); startup.lpDesktop='winsta0\\'+desktop_name
startup.dwFlags=win32con.STARTF_USESHOWWINDOW; startup.wShowWindow=win32con.SW_SHOWNOACTIVATE
command=subprocess.list2cmdline([str(editor),'-force-d3d11','-disableManagedDebugger','-projectPath',str(project),'-logFile',str(log)])
process,thread,pid,_=win32process.CreateProcess(str(editor),command,None,None,False,win32con.CREATE_NO_WINDOW,os.environ.copy(),str(project),startup)
(folder/'live-editor-process.json').write_text(json.dumps({'pid':pid,'desktop':desktop_name,'log':str(log)}),encoding='utf-8')
print(json.dumps({'pid':pid,'log':str(log)}),flush=True)
try:
 while win32event.WaitForSingleObject(process,1000)!=0: pass
 print(json.dumps({'nativeExitCode':win32process.GetExitCodeProcess(process)}),flush=True)
finally:
 thread.Close(); process.Close(); desktop.CloseDesktop()
