"""ROOT ONLY; fresh three-view installed LOD review, no Unity launch or Assets writes."""
from pathlib import Path
import argparse,hashlib,json,os,re,sys,time,traceback
import psutil
S=Path(__file__).resolve().parent
STAGE=S.parents[2]
PROJECT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
TEMP=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-characters/viktoria-v11de-installed'
VIEWS=[('collar_extreme','collar_threequarter',0,'collar_extreme'),('hem_mid','hem_threequarter',1.5,'idle'),('idle_mid','full_threequarter_left',1.5,'idle')]
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()
def write(path,value):
 path=Path(path);part=path.with_suffix(path.suffix+'.tmp');part.write_text(json.dumps(value,indent=2),encoding='utf-8');os.replace(part,path)
def main(argv=None):
 parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--lod',type=int,choices=[0,1,2],required=True);parser.add_argument('--run-id',required=True);args=parser.parse_args(argv)
 if not re.fullmatch(r'[A-Za-z0-9_-]{1,80}',args.run_id):raise ValueError('Unsafe run ID')
 out=S/'runs'/args.run_id;pixels=TEMP/args.run_id
 if out.exists() or pixels.exists():raise RuntimeError('Fresh run ID required')
 out.mkdir(parents=True);pixels.mkdir(parents=True)
 report={'status':'RUNNING','runId':args.run_id,'lod':args.lod,'captures':[],'candidateInstalled':True,'naturalLodSwitchAccepted':False};before={};failure=None;command=None
 try:
  owner=json.loads((STAGE/'live-editor-process.json').read_text());process=psutil.Process(owner['pid']);argv=process.cmdline()
  if process.name().lower()!='unity.exe' or not owner['desktop'].startswith('VibeReview_') or '-projectPath' not in argv or Path(argv[argv.index('-projectPath')+1]).resolve()!=PROJECT:raise RuntimeError('Exact root-owned private Editor required')
  if '-logFile' not in argv or Path(argv[argv.index('-logFile')+1]).resolve()!=Path(owner['log']).resolve():raise RuntimeError('Owned log mismatch')
  age=time.time()-process.create_time();budget=min(80.,135.-age)
  if budget<50:raise RuntimeError('Fresh bounded Editor required')
  deadline=time.monotonic()+budget;report['owner']={'pid':process.pid,'age':age,'phaseBudgetSeconds':budget,'watchdogUnchanged':180}
  frozen=json.loads((S/'SOURCE_HASHES.json').read_text())
  for rel,expected in frozen.items():
   if sha(S/rel)!=expected:raise RuntimeError('Frozen capture source changed: '+rel)
  manifest=json.loads((S/'manifest.json').read_text());expected=dict(manifest['guards']);expected.update({x['target']:x['sha256'] for x in manifest['models']});before={rel:sha(PROJECT/rel) for rel in expected}
  if before!=expected:raise RuntimeError('Installed V11de owning-file guard failed')
  report['owningFilesBefore']=before;write(out/'phase.json',report)
  sys.path.insert(0,str(STAGE));from cli import command as raw_command
  def command(*values,timeout=10):
   remaining=deadline-time.monotonic()
   if remaining<18:raise RuntimeError('Bounded work window exhausted')
   values=list(map(str,values))
   if '--timeout' in values:
    i=values.index('--timeout')+1;limit=max(1,int(min(float(values[i]),remaining-16)));values[i]=str(limit);timeout=limit+15
   return raw_command(*values,timeout=min(timeout,remaining-1))
  def evaluate(code,name,timeout=8):
   path=out/(name+'.cs');path.write_text(code,encoding='utf-8');return command('script','eval','--file',path,'--timeout',timeout,timeout=timeout+15)
  print(command('editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'),flush=True)
  print(evaluate('if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) throw new System.Exception("Stable Edit required"); for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++) if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new System.Exception("Dirty scene"); UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor4_Security.unity"); return true;','open_clean_f4',12),flush=True)
  print(command('editor.playmode','start',timeout=15),flush=True)
  last=-1;ready_deadline=min(deadline-20,time.monotonic()+20)
  while time.monotonic()<ready_deadline:
   value=evaluate('return UnityEngine.Application.isPlaying && !UnityEditor.EditorApplication.isCompiling && !UnityEditor.EditorApplication.isUpdating ? UnityEngine.Time.frameCount : -1;','play_ready',6)
   if isinstance(value,int) and value>last and last>=1:break
   last=value if isinstance(value,int) else -1;time.sleep(.25)
  else:raise RuntimeError('No advancing Play frames')
  console='var t=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.LogEntries");var m=t.GetMethod("GetCountsByType",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);var a=new object[]{0,0,0};m.Invoke(null,a);return new{errors=(int)a[0],warnings=(int)a[1],logs=(int)a[2]};'
  report['consoleBefore']=evaluate(console,'console_before')
  source='\n'.join((S/name).read_text() for name in ['InstalledCapture.cs','InstalledGuard.cs']);usings=[];body=[]
  for line in source.splitlines():
   if line.startswith('using '):
    if line not in usings:usings.append(line)
   else:body.append(line)
  source='\n'.join(usings+body)
  for label,view,seconds,pose in VIEWS:
   png=pixels/(label+'.png');code=source+f'\nV11deInstalledGuard.Check();return ViktoriaInstalledV11deCapture.Capture("{view}",{args.lod},{seconds}f,"{png.as_posix()}","{pose}");'
   result=evaluate(code,label,15)
   if not isinstance(result,dict) or result.get('status')!='CAPTURED_INSTALLED_V11DE_PIXELS_REVIEW_PENDING' or result.get('lod')!=args.lod:raise RuntimeError('Capture did not return explicit installed result')
   native=png.with_suffix('.json')
   if not png.is_file() or png.stat().st_size==0 or json.loads(native.read_text())!=result:raise RuntimeError('Fresh pixels or capture readback missing')
   write(out/(label+'.capture.json'),result);report['captures'].append({'view':label,'png':str(png),'pngSha256':sha(png),'capture':result});write(out/'phase.json',report)
  report['consoleAfter']=evaluate(console,'console_after')
  if report['consoleAfter']['errors']!=report['consoleBefore']['errors']:raise RuntimeError('Console error count changed')
  report['status']='INSTALLED_V11DE_THREE_VIEWS_CAPTURED_ROOT_VISUAL_PENDING'
 except BaseException as error:
  failure=error;report['status']='FAIL';report['error']=str(error);report['traceback']=traceback.format_exc()
 finally:
  if before:
   after={rel:sha(PROJECT/rel) for rel in before};report['owningFilesUnchanged']=before==after
   if before!=after:report['status']='FAIL';failure=failure or RuntimeError('Owning files changed')
  if command:
   try:
    path=out/'exit.cs';path.write_text('UnityEditor.EditorApplication.delayCall += () => UnityEditor.EditorApplication.Exit(0); return true;')
    from cli import command as exit_command
    report['exitQueued']=exit_command('script','eval','--file',path,'--timeout','5',timeout=12)
   except Exception as error:report['exitQueueError']=str(error)
  report['rootExitAndExactRestorePending']=True;write(out/'phase.json',report);print(json.dumps({'status':report['status'],'phaseReceipt':str(out/'phase.json'),'error':report.get('error')}),flush=True)
 if failure:raise failure
 return report
if __name__=='__main__':main()
