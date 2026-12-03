"""Root-only release checkpoint resume audit. Ordinary Windows input, no runtime hooks/fixtures."""
from pathlib import Path
import argparse,base64,ctypes,hashlib,json,math,os,subprocess,sys,time,traceback
import psutil,win32api,win32con,win32gui,win32process
from PIL import ImageGrab,ImageStat
sys.path.insert(0,str(Path(__file__).resolve().parents[2]))
from smoke_standalone import EXE,SAVE_FILES,PREF_KEY,registry_snapshot,restore_registry,encode_registry,existing_players,CRASH,EXCEPTION

def sha(p):return hashlib.sha256(Path(p).read_bytes()).hexdigest()
def main():
 try:ctypes.windll.user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))
 except OSError:pass
 p=argparse.ArgumentParser(description=__doc__);p.add_argument('--checkpoint',type=Path,required=True);p.add_argument('--out',type=Path,required=True);p.add_argument('--dry-run',action='store_true');a=p.parse_args()
 a.out.mkdir(parents=True,exist_ok=True)
 checkpoint=a.checkpoint.resolve();manifest=json.loads((checkpoint.parent/'manifest.json').read_text(encoding='utf-8'));row=next(r for r in manifest['snapshots'] if r['file']==checkpoint.name)
 assert sha(checkpoint)==row['sha256'],'Checkpoint bytes differ from genuine-run receipt'
 data=json.loads(checkpoint.read_text(encoding='utf-8-sig'));assert data['CurrentFloor']==row['floor']
 managed=EXE.parent/'HowToVibeCoder_Data/Managed';assert EXE.is_file() and len(list(managed.glob('*.dll')))>20
 assert not (managed/'Unity.Pipeline.dll').exists(),'Exact release must not include Runtime Pipeline'
 boot=(EXE.parent/'HowToVibeCoder_Data/boot.config').read_text();assert 'player-connection-debug=1' not in boot
 assembly=managed/'Assembly-CSharp.dll';payload=assembly.read_bytes();assert b'FullCampaignInputDriver' not in payload and b'ENABLE_RUNTIME_PIPELINE' not in payload
 upper=json.loads(data.get('UpperFloorProgress') or '{}');final=bool(data['CurrentFloor']==4 and upper.get('Finished'))
 result={'kind':'RELEASE_GENUINE_CHECKPOINT_RESUME','claim':'Load and native input audit of exact release executable; not a full release campaign playthrough','checkpoint':row,'exe':str(EXE),'exe_sha256':sha(EXE),'assembly_sha256':sha(assembly),'boot_config':boot,'managed_count':len(list(managed.glob('*.dll'))),'pipeline_server_present':False,'screenshots':[],'events':[],'status':'PREPARED','visual_review':'PENDING','source_final':final}
 (a.out/'preflight.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8')
 if a.dry_run:print(json.dumps(result,ensure_ascii=False));return
 assert not existing_players(),'Another owned game process is running'
 # Checkpoint installation/restore must never race an active Editor input campaign.
 for report in Path(__file__).parent.parent.glob('qa*/run_*/campaign-input-report.json'):
  try:
   r=json.loads(report.read_text(encoding='utf-8'))
   assert r.get('status')!='RUNNING' or time.time()-report.stat().st_mtime>120,'Active Editor campaign detected'
  except json.JSONDecodeError:raise RuntimeError('Campaign report is being written; retry when Editor run ends')
 prefs=registry_snapshot(PREF_KEY);saved={str(x):x.read_bytes() if x.exists() else None for x in SAVE_FILES}
 backup={'prefs':encode_registry(prefs),'saves':{k:base64.b64encode(v).decode() if v is not None else None for k,v in saved.items()}}
 (a.out/'recovery-state.json').write_text(json.dumps(backup,ensure_ascii=False,indent=2),encoding='utf-8')
 proc=None;hwnd=None;log=a.out/'Player.log';pressed=set();start=time.monotonic()
 def event(text):result['events'].append({'seconds':round(time.monotonic()-start,3),'action':text})
 def alive():
  if proc.poll() is not None:raise RuntimeError('Player exited during audit: '+str(proc.returncode))
 def own_foreground():
  alive();assert win32gui.GetForegroundWindow()==hwnd,'Foreground changed; stop native input immediately'
 def wait(seconds):
  end=time.monotonic()+seconds
  while time.monotonic()<end:alive();time.sleep(.1)
 def capture(name):
  own_foreground();left,top=win32gui.ClientToScreen(hwnd,(0,0));_,_,w,h=win32gui.GetClientRect(hwnd)
  path=a.out/(name+'.png');shot=ImageGrab.grab(bbox=(left,top,left+w,top+h),all_screens=True);shot.save(path);assert max(ImageStat.Stat(shot.convert('RGB')).stddev)>10,'Blank screenshot';result['screenshots'].append(str(path));event('capture '+name)
 def click(x,y):
  own_foreground();_,_,w,h=win32gui.GetClientRect(hwnd);assert (w,h)==(1920,1080),'Unexpected client resolution'
  sx,sy=win32gui.ClientToScreen(hwnd,(x,y));win32api.SetCursorPos((sx,sy));time.sleep(.08);win32api.mouse_event(win32con.MOUSEEVENTF_LEFTDOWN,0,0);time.sleep(.08);win32api.mouse_event(win32con.MOUSEEVENTF_LEFTUP,0,0);event('native click '+str((x,y)))
 def key(vk,duration=.09):
  own_foreground();pressed.add(vk);win32api.keybd_event(vk,0,0,0);time.sleep(duration);win32api.keybd_event(vk,0,win32con.KEYEVENTF_KEYUP,0);pressed.discard(vk);event('native key '+str(vk))
 try:
  SAVE_FILES[0].parent.mkdir(parents=True,exist_ok=True);SAVE_FILES[0].write_bytes(checkpoint.read_bytes())
  startup=subprocess.STARTUPINFO();startup.dwFlags|=subprocess.STARTF_USESHOWWINDOW;startup.wShowWindow=win32con.SW_SHOWNOACTIVATE
  proc=subprocess.Popen([str(EXE),'-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-popupwindow','-logFile',str(log)],cwd=EXE.parent,startupinfo=startup)
  deadline=time.monotonic()+90
  while time.monotonic()<deadline:
   alive();found=[]
   def collect(h,_):
    if win32gui.IsWindowVisible(h) and win32process.GetWindowThreadProcessId(h)[1]==proc.pid and win32gui.GetClassName(h)=='UnityWndClass':found.append(h)
   win32gui.EnumWindows(collect,None)
   if found:hwnd=found[0];break
   time.sleep(.2)
  assert hwnd,'No Unity game window'
  # The root operator deliberately runs this audit when the foreground can belong to the game.
  win32gui.ShowWindow(hwnd,win32con.SW_RESTORE);win32gui.SetForegroundWindow(hwnd);wait(12);capture('01_main_menu')
  click(232,415);wait(14);capture('02_loaded_checkpoint')
  if not final and data['CurrentFloor']>1:
   key(ord('W'),.15);key(ord('S'),.15);own_foreground();win32api.mouse_event(win32con.MOUSEEVENTF_MOVE,90,0);wait(.5)
   capture('03_native_look');key(win32con.VK_ESCAPE);wait(.8);capture('04_pause')
   before=sha(SAVE_FILES[0]);click(955,516);wait(1);after=sha(SAVE_FILES[0]);assert after!=before,'Native pause Save did not write a new checkpoint'
   saved_after=json.loads(SAVE_FILES[0].read_text(encoding='utf-8-sig'));assert saved_after['CurrentFloor']==data['CurrentFloor'],'Loaded wrong floor'
   assert saved_after['OwnedWeaponsMask']==data['OwnedWeaponsMask'],'Inventory changed unexpectedly'
   assert abs(saved_after['PlayerYaw']-data['PlayerYaw'])>.5,'Native mouse look did not change saved yaw'
   displacement=math.sqrt(sum((saved_after['PlayerPos'][k]-data['PlayerPos'][k])**2 for k in ['x','y','z']))
   assert displacement<3,'Unexpected displacement/knockout after load'
   (a.out/'native_saved_checkpoint.json').write_bytes(SAVE_FILES[0].read_bytes());result['save_readback']={'floor':saved_after['CurrentFloor'],'hp':saved_after['PlayerHp'],'yaw':saved_after['PlayerYaw'],'displacement':displacement,'sha256':after}
   capture('05_saved');key(win32con.VK_ESCAPE);wait(1);capture('06_resumed');result['input_and_save']='PASS'
  else:result['input_and_save']='NOT_APPLICABLE_FINAL_OR_F1_VERDICT'
  result['status']='EVIDENCE_READY_VISUAL_REVIEW_REQUIRED';result['alive_after_load']=True
 except Exception as ex:result['status']='FAIL';result['error']=str(ex);result['traceback']=traceback.format_exc()
 finally:
  for vk in pressed:win32api.keybd_event(vk,0,win32con.KEYEVENTF_KEYUP,0)
  if proc and proc.poll() is None:
   if hwnd:win32gui.PostMessage(hwnd,win32con.WM_CLOSE,0,0)
   try:proc.wait(timeout=10)
   except subprocess.TimeoutExpired:proc.terminate();proc.wait(timeout=5);result['forced_shutdown']=True
  if proc:result['nativeExitCode']=proc.returncode
  restore_registry(prefs,PREF_KEY)
  for name,b in saved.items():
   path=Path(name)
   if b is None:path.unlink(missing_ok=True)
   else:path.write_bytes(b)
  result['prefs_restored']=registry_snapshot(PREF_KEY)==prefs;result['saves_restored']=all((Path(k).read_bytes() if Path(k).exists() else None)==v for k,v in saved.items())
  content=log.read_text(encoding='utf-8-sig',errors='replace') if log.exists() else ''
  result['crashes']=CRASH.findall(content);result['exceptions']=EXCEPTION.findall(content)
  if result['crashes'] or result['exceptions'] or not result['saves_restored'] or not result['prefs_restored']:result['status']='FAIL'
  result['elapsed']=round(time.monotonic()-start,2);(a.out/'release-checkpoint-report.json').write_text(json.dumps(result,ensure_ascii=False,indent=2),encoding='utf-8');print(json.dumps(result,ensure_ascii=False,indent=2))
if __name__=='__main__':main()
