"""ROOT ONLY. Existing private Editor; read dirty flags before State/Play, then3transient V11e views.
No Editor launch, installation, AssetDatabase import/save, dirty reset or watchdog change.
"""
from pathlib import Path
import argparse,datetime,hashlib,json,os,re,sys,time,traceback
S=Path(__file__).resolve().parent
STAGE=S.parents[1]
SOURCE=S.parent/'viktoria_hem_collar_review'
UPGRADE=S.parent/'viktoria_v11d_upgrade'
PROJECT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
TEMP=Path(os.environ['TEMP'])/'teamon-codex-artifacts/vibecoder-review-characters/viktoria-v11e-combined'
VIEWS=['collar_extreme','hem_mid','idle_mid']
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()

def write_json(path,value):
 path=Path(path);path.parent.mkdir(parents=True,exist_ok=True);part=path.with_suffix(path.suffix+'.tmp');part.write_text(json.dumps(value,indent=2),encoding='utf-8');os.replace(part,path)

def validate_probe(result,expected_dir,copy_to):
 if not isinstance(result,dict) or result.get('status')!='READ_ONLY_DIRTY_TRANSITION_DIAGNOSTIC':raise RuntimeError('Probe did not return its explicit diagnostic result')
 path=Path(result['output']).resolve();expected_dir=Path(expected_dir).resolve()
 if not path.is_relative_to(expected_dir) or not re.fullmatch(r'dirty_read_probe_\d{8}_\d{6}_\d{3}\.json',path.name):raise RuntimeError('Probe output leaves exact staging scope')
 if not path.is_file() or path.stat().st_size==0:raise RuntimeError('Probe output JSON is missing/empty')
 data=json.loads(path.read_text(encoding='utf-8-sig'))
 if data.get('status')!='READ_ONLY_DIRTY_TRANSITION_DIAGNOSTIC' or data.get('owningFileHashesUnchanged') is not True or data.get('assetsSaveOrReimportRequested') is not False:raise RuntimeError('Probe receipt contract failed')
 for key in ['start','rows','end']:
  if not isinstance(data.get(key),list) or not data[key]:raise RuntimeError('Probe receipt has no '+key)
 if {r['id'] for r in data['start']}!={r['id'] for r in data['end']}:raise RuntimeError('Probe asset identity inventory changed')
 initial=sum(r['dirty'] for r in data['start']);final=sum(r['dirty'] for r in data['end'])
 if result.get('initialDirty')!=initial or result.get('finalDirty')!=final:raise RuntimeError('Probe summary disagrees with recorded dirty flags')
 copy_to=Path(copy_to);copy_to.write_bytes(path.read_bytes());assert sha(copy_to)==sha(path)
 return {'source':str(path),'sha256':sha(path),'copiedReceipt':str(copy_to),'initialDirty':initial,'finalDirty':final,'bindReadNewDirty':sum(not r['before'] and r['afterBindRead'] for r in data['rows']),'jsonSerializationNewDirty':sum(not r['afterBindRead'] and r['afterJson'] for r in data['rows'])}

def owner_budget():
 import psutil
 record=json.loads((STAGE/'live-editor-process.json').read_text());process=psutil.Process(record['pid']);args=process.cmdline()
 if process.name().lower()!='unity.exe' or not record['desktop'].startswith('VibeReview_'):raise RuntimeError('Expected root-owned private Editor')
 if '-projectPath' not in args or Path(args[args.index('-projectPath')+1]).resolve()!=PROJECT:raise RuntimeError('Wrong Editor project')
 if '-logFile' not in args or Path(args[args.index('-logFile')+1]).resolve()!=Path(record['log']).resolve():raise RuntimeError('Wrong owned Editor log')
 age=time.time()-process.create_time();budget=min(80.,135.-age)
 if budget<50:raise RuntimeError('Fresh bounded session required; insufficient work window, no extension allowed')
 return {'pid':process.pid,'birth':process.create_time(),'ageAtStart':age,'phaseBudgetSeconds':budget,'editorWatchdogSecondsUnchanged':180}

def main(argv=None):
 parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--run-id',default='v11e-combined-'+datetime.datetime.now(datetime.timezone.utc).strftime('%Y%m%d-%H%M%S-%f'));args=parser.parse_args(argv)
 if not re.fullmatch(r'[A-Za-z0-9_-]{1,80}',args.run_id):raise ValueError('Unsafe run ID')
 out=S/'runs'/args.run_id;pixels=TEMP/args.run_id
 if out.exists() or pixels.exists():raise RuntimeError('Fresh run ID required; old evidence cannot be overwritten')
 out.mkdir(parents=True);report_path=out/'phase.json';report={'status':'RUNNING','runId':args.run_id,'output':str(out),'pixelsDirectory':str(pixels),'installationRequested':False,'probeBeforePlayAndState':False,'captures':[]};before={};failure=None
 write_json(report_path,report);print(json.dumps({'phaseReceipt':str(report_path)}),flush=True)
 try:
  owner=owner_budget();report['owner']=owner;deadline=time.monotonic()+owner['phaseBudgetSeconds'];sys.path.insert(0,str(STAGE));from cli import command as raw_command
  def command(*values,timeout=10):
   remaining=deadline-time.monotonic()
   if remaining<18:raise RuntimeError('Bounded work window exhausted; root wrapper must exit Editor')
   values=list(map(str,values))
   if '--timeout' in values:
    i=values.index('--timeout')+1;limit=max(1,int(min(float(values[i]),remaining-16)));values[i]=str(limit);timeout=limit+15
   return raw_command(*values,timeout=min(timeout,remaining-1))
  def evaluate(code,name,timeout=8):
   path=out/(name+'.cs');path.write_text(code,encoding='utf-8');return command('script','eval','--file',path,'--timeout',timeout,timeout=timeout+15)
  manifest=json.loads((UPGRADE/'manifest.json').read_text());before={rel:sha(PROJECT/rel) for rel in manifest['guards']}
  if before!=manifest['guards']:raise RuntimeError('Exact installed V7b owning-file guard changed')
  frozen=json.loads((S/'SOURCE_HASHES.json').read_text())
  for path,digest in frozen.items():
   if sha(path)!=digest:raise RuntimeError('Frozen combined-phase dependency changed: '+path)
  report['sourceHashes']=frozen;report['owningFilesBefore']=before;write_json(report_path,report)
  print(command('editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'),flush=True)
  print(evaluate('if(UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) throw new System.Exception("Stable Edit required"); for(int i=0;i<UnityEngine.SceneManagement.SceneManager.sceneCount;i++) if(UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new System.Exception("Dirty scene"); UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor4_Security.unity"); if(UnityEngine.SceneManagement.SceneManager.sceneCount!=1 || UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty) throw new System.Exception("Single clean F4 required"); return true;','open_clean_f4',12),flush=True)
  console='var t=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.LogEntries");var m=t.GetMethod("GetCountsByType",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);var a=new object[]{0,0,0};m.Invoke(null,a);return new{errors=(int)a[0],warnings=(int)a[1],logs=(int)a[2]};'
  report['consoleBefore']=evaluate(console,'console_before',8)
  # First asset diagnostic: no Upgrade.State/Check/Install is called anywhere in this phase.
  probe=command('script','eval','--file',UPGRADE/'dirty_read_probe.cs','--timeout','20',timeout=35)
  report['probe']=validate_probe(probe,UPGRADE,out/'dirty_read_probe.json');report['probeBeforePlayAndState']=True;write_json(report_path,report);print({'probe':report['probe']},flush=True)
  print(command('editor.playmode','start',timeout=15),flush=True)
  last=-1;ready_deadline=min(deadline-20,time.monotonic()+20)
  while time.monotonic()<ready_deadline:
   value=evaluate('return UnityEngine.Application.isPlaying && !UnityEditor.EditorApplication.isCompiling && !UnityEditor.EditorApplication.isUpdating ? UnityEngine.Time.frameCount : -1;','play_ready',6)
   if isinstance(value,int) and value>last and last>=1:break
   last=value if isinstance(value,int) else -1;time.sleep(.25)
  else:raise RuntimeError('No advancing Play frames')
  pixels.mkdir(parents=True)
  for name in VIEWS:
   source=SOURCE/f'preview_v11e_lod2_{name}.cs';code=source.read_text();old='C:/Users/se-20/AppData/Local/Temp/teamon-codex-artifacts/vibecoder-review-characters/viktoria-v7b-installed/v11e_lod2_'+name+'.png';target=pixels/(name+'.png')
   if code.count(old)!=1:raise RuntimeError('Expected one exact frozen capture output')
   path=out/(name+'.cs');path.write_text(code.replace(old,target.as_posix()),encoding='utf-8');result=command('script','eval','--file',path,'--timeout','15',timeout=30)
   if not isinstance(result,dict) or result.get('status')!='TRANSIENT_V11E_LOD2_CANDIDATE_PIXELS_REVIEW_PENDING' or result.get('candidateInstalled') is not False or result.get('originalMeshesRestored') is not True or result.get('freshRendererLifecycle') is not True:raise RuntimeError('Transient capture contract failed')
   preview=target.with_suffix('.preview.json');capture=target.with_suffix('.json')
   if not all(p.is_file() and p.stat().st_size>0 for p in [target,preview,capture]):raise RuntimeError('Capture PNG or JSON missing')
   observed=json.loads(preview.read_text());native=json.loads(capture.read_text());assert observed==result and native==result['capture'],'Capture readback differs from returned result'
   write_json(out/(name+'.preview.json'),observed);write_json(out/(name+'.capture.json'),native)
   report['captures'].append({'view':name,'png':str(target),'pngSha256':sha(target),'previewJson':str(preview),'previewSha256':sha(preview),'captureJson':str(capture),'captureSha256':sha(capture),'result':result});write_json(report_path,report);print({'view':name,'output':str(target)},flush=True)
  report['consoleAfter']=evaluate(console,'console_after',8)
  if not isinstance(report['consoleBefore'],dict) or not isinstance(report['consoleAfter'],dict) or report['consoleAfter']['errors']!=report['consoleBefore']['errors']:raise RuntimeError('Console errors changed during probe/capture')
  if len(report['captures'])!=3:raise RuntimeError('Three views not captured')
  report['status']='DIRTY_DIAGNOSIS_AND_TRANSIENT_V11E_CAPTURED_VISUAL_REVIEW_PENDING'
 except BaseException as error:
  failure=error;report['status']='FAIL';report['error']=str(error);report['traceback']=traceback.format_exc()
 finally:
  if before:
   after={rel:sha(PROJECT/rel) if (PROJECT/rel).is_file() else None for rel in before};report['owningFilesAfter']=after;report['owningFilesUnchanged']=before==after
   if before!=after:report['status']='FAIL';report['owningFileDrift']=True;failure=failure or RuntimeError('Owning files changed')
  report['rootExitAndExactRestorePending']=True;write_json(report_path,report);print(json.dumps({'status':report['status'],'phaseReceipt':str(report_path),'captures':len(report['captures']),'probeRecorded':report['probeBeforePlayAndState']}),flush=True)
 if failure:raise failure
 return report

if __name__=='__main__':main()
