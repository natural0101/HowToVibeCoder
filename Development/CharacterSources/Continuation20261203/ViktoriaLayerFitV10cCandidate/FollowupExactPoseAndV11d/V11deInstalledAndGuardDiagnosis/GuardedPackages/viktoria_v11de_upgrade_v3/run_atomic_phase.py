"""ROOT ONLY. Exact material prelude then check/install in one evaluator call.
Requires this package's recovery wrapper around the unmodified bounded live_editor.
Never launches Unity; phase <=90s and reserves35s before the180s Editor watchdog.
"""
from pathlib import Path
import argparse,datetime,hashlib,json,os,re,sys,time,traceback
import psutil
S=Path(__file__).resolve().parent
STAGE=S.parents[1]
PROJECT=Path('C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity').resolve()
sha=lambda p:hashlib.sha256(Path(p).read_bytes()).hexdigest()
def write(path,value):
 path=Path(path);part=path.with_suffix(path.suffix+'.tmp');part.write_text(json.dumps(value,indent=2),encoding='utf-8');os.replace(part,path)
def main(argv=None):
 parser=argparse.ArgumentParser(description=__doc__);parser.add_argument('--mode',choices=['check','install'],required=True);parser.add_argument('--run-id',required=True);args=parser.parse_args(argv)
 if not re.fullmatch(r'[A-Za-z0-9_-]{1,80}',args.run_id):raise ValueError('Unsafe run ID')
 out=S/'runs'/args.run_id;out.mkdir(parents=True,exist_ok=False)
 report={'status':'RUNNING','mode':args.mode,'runId':args.run_id,'candidateInstalled':False};failure=None;command=None
 try:
  marker=json.loads((S/'active_root_wrapper.json').read_text());wrapper=psutil.Process(marker['pid'])
  if marker['status']!='ACTIVE' or Path(marker['package']).resolve()!=S or not any(Path(a).name=='run_root_editor.py' for a in wrapper.cmdline()):raise RuntimeError('Exact recovery wrapper required')
  owner=json.loads((STAGE/'live-editor-process.json').read_text());process=psutil.Process(owner['pid']);argv=process.cmdline()
  if process.name().lower()!='unity.exe' or not owner['desktop'].startswith('VibeReview_') or '-projectPath' not in argv or Path(argv[argv.index('-projectPath')+1]).resolve()!=PROJECT:raise RuntimeError('Exact root-owned private Editor required')
  if '-logFile' not in argv or Path(argv[argv.index('-logFile')+1]).resolve()!=Path(owner['log']).resolve():raise RuntimeError('Owned log mismatch')
  age=time.time()-process.create_time();budget=min(90.,145.-age)
  if budget<60:raise RuntimeError('Fresh bounded Editor required; no budget extension')
  deadline=time.monotonic()+budget;report['owner']={'pid':process.pid,'age':age,'phaseBudgetSeconds':budget,'watchdogUnchanged':180}
  frozen=json.loads((S/'SOURCE_HASHES.json').read_text())
  for rel,expected in frozen.items():
   if sha(S/rel)!=expected:raise RuntimeError('Frozen package source changed: '+rel)
  manifest=json.loads((S/'manifest.json').read_text());before={rel:sha(PROJECT/rel) for rel in manifest['guards']}
  if before!=manifest['guards']:raise RuntimeError('Original owning files changed')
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
  console='var t=typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.LogEntries");var m=t.GetMethod("GetCountsByType",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic);var a=new object[]{0,0,0};m.Invoke(null,a);return new{errors=(int)a[0],warnings=(int)a[1],logs=(int)a[2]};'
  report['consoleBefore']=evaluate(console,'console_before');write(out/'phase.json',report)
  result=command('script','eval','--file',S/f'atomic_{args.mode}.cs','--timeout','45',timeout=60)
  report['atomicResult']=result;write(out/'phase.json',report)
  expected_status='ATOMIC_CHECK_PASS_ORIGINAL_FILES_UNCHANGED' if args.mode=='check' else 'V11DE_THREE_GLB_IN_PLACE_UPGRADE_VERIFIED_VISUAL_PENDING'
  if not isinstance(result,dict) or result.get('status')!=expected_status:raise RuntimeError('Atomic operation did not return explicit success')
  backup=Path(result['backup']).resolve()
  if not backup.is_relative_to(S) or backup.name!='transaction_backup':raise RuntimeError('Receipt path outside package')
  receipt=json.loads((backup/'install-receipt.json').read_text())
  if receipt!=result:raise RuntimeError('Returned result disagrees with receipt')
  expected=dict(manifest['guards'])
  if args.mode=='install':expected.update({x['target']:x['sha256'] for x in manifest['models']})
  actual={rel:sha(PROJECT/rel) for rel in expected}
  if actual!=expected:raise RuntimeError('Final owning file guards failed')
  report['owningFilesAfter']=actual;report['consoleAfter']=evaluate(console,'console_after')
  if report['consoleAfter']['errors']!=report['consoleBefore']['errors']:raise RuntimeError('Console error count changed')
  report['status']=expected_status;report['candidateInstalled']=args.mode=='install'
 except BaseException as error:
  failure=error;report['status']='FAIL';report['error']=str(error);report['traceback']=traceback.format_exc()
  if isinstance(report.get('atomicResult'),dict) and report['atomicResult'].get('backup'):
   failed_backup=Path(report['atomicResult']['backup']).resolve()
   if failed_backup.is_relative_to(S) and failed_backup.name=='transaction_backup':write(failed_backup/'closed-editor-restore-required.json',{'status':'FAILED_RESTORE_AFTER_OWNED_EDITOR_EXIT','error':str(error)})
 finally:
  # Auto-tick remains enabled. Root wrapper performs recovery only after native Editor exit.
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
