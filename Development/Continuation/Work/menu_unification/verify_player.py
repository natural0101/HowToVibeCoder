from pathlib import Path
import sys,os,time,json,subprocess,ctypes,hashlib
import win32api,win32con,win32gui,win32process
from PIL import ImageGrab
sys.path.insert(0,str(Path(__file__).resolve().parents[2]))
from smoke_standalone import EXE,SAVE_FILES,PREF_KEY,registry_snapshot,restore_registry,existing_players,CRASH,EXCEPTION
ctypes.windll.user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
assert not existing_players()
out=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-fonts-player';out.mkdir(parents=True,exist_ok=True)
prefs=registry_snapshot();saves={p:p.read_bytes() if p.exists() else None for p in SAVE_FILES}
result={'assembly_sha256':hashlib.sha256((EXE.parent/'HowToVibeCoder_Data/Managed/Assembly-CSharp.dll').read_bytes()).hexdigest(),'screenshots':[]};proc=None;hwnd=None
try:
 proc=subprocess.Popen([str(EXE),'-screen-width','1280','-screen-height','720','-screen-fullscreen','0','-popupwindow','-logFile',str(out/'Player.log')],cwd=EXE.parent)
 deadline=time.monotonic()+35
 while time.monotonic()<deadline:
  found=[]
  win32gui.EnumWindows(lambda h,_: found.append(h) if win32gui.IsWindowVisible(h) and win32process.GetWindowThreadProcessId(h)[1]==proc.pid and win32gui.GetClassName(h)=='UnityWndClass' else None,None)
  if found:hwnd=found[0];break
  time.sleep(.2)
 assert hwnd,'No game window'
 win32gui.ShowWindow(hwnd,win32con.SW_RESTORE)
 win32api.keybd_event(win32con.VK_MENU,0,0,0)
 try:win32gui.SetForegroundWindow(hwnd)
 finally:win32api.keybd_event(win32con.VK_MENU,0,win32con.KEYEVENTF_KEYUP,0)
 time.sleep(10)
 def capture(name):
  assert win32gui.GetForegroundWindow()==hwnd,'Focus changed'
  x,y=win32gui.ClientToScreen(hwnd,(0,0));_,_,w,h=win32gui.GetClientRect(hwnd)
  assert (w,h)==(1280,720),(w,h)
  dest=out/(name+'.png');ImageGrab.grab(bbox=(x,y,x+w,y+h),all_screens=True).save(dest);result['screenshots'].append(str(dest))
 def click(x,y):
  assert win32gui.GetForegroundWindow()==hwnd,'Focus changed'
  x,y=win32gui.ClientToScreen(hwnd,(x,y));win32api.SetCursorPos((x,y));time.sleep(.12);win32api.mouse_event(win32con.MOUSEEVENTF_LEFTDOWN,0,0);time.sleep(.12);win32api.mouse_event(win32con.MOUSEEVENTF_LEFTUP,0,0);time.sleep(.8)
 capture('main');click(145,326);capture('audio')
 for name,x in [('video',480),('controls',607),('network',770)]:click(x,140);capture(name)
 click(943,151);capture('returned_main')
 result['status']='captured_native_menu_navigation'
except Exception as e:result['error']=str(e);result['status']='FAIL'
finally:
 if proc and proc.poll() is None:
  if hwnd:win32gui.PostMessage(hwnd,win32con.WM_CLOSE,0,0)
  try:proc.wait(timeout=10)
  except subprocess.TimeoutExpired:proc.terminate();proc.wait(timeout=5)
 restore_registry(prefs)
 for p,b in saves.items():
  if b is None:p.unlink(missing_ok=True)
  else:p.write_bytes(b)
 result['prefs_restored']=registry_snapshot()==prefs;result['saves_restored']=all((p.read_bytes() if p.exists() else None)==b for p,b in saves.items())
 log=(out/'Player.log').read_text(encoding='utf-8-sig',errors='replace') if (out/'Player.log').exists() else ''
 result['exceptions']=EXCEPTION.findall(log);result['crashes']=CRASH.findall(log)
 (out/'receipt.json').write_text(json.dumps(result,indent=2),encoding='utf-8');print(json.dumps(result))
