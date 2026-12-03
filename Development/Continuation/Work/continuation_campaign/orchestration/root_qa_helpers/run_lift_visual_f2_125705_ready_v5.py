"""Root-only acceptance child: open savedF1 in edit mode, Play, native campaign, no launch/exit."""
from pathlib import Path
import argparse,hashlib,json,os,time
from owned_session import OwnedSession,STAGING,command,EXIT_START_AGE
from run_acceptance_owned import read_terminal
from play_readiness_v5 import await_play_ready,launch_driver_once

def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def validate_prepared_manifest(manifest_path):
    m=json.loads(Path(manifest_path).read_text(encoding='utf-8-sig'))
    launch=Path(m['launch']).resolve();out=Path(m['output']).resolve()
    if not launch.is_relative_to(out):raise RuntimeError('Prepared launch path is outside output folder')
    driver=STAGING/'continuation_campaign/lift_visual_f2_125705/BoundedCampaignInputDriver.cs'
    root=Path("C:/Users/se-20/.gemini/antigravity/scratch/HowToVibeCoder_Unity")
    guards=json.loads((driver.parent/"source_guards.json").read_text(encoding="utf-8"))
    for relative,digest in guards["source_sha256"].items():
        if sha(root/relative)!=digest:raise RuntimeError("Frozen lift/capture source changed: "+relative)
    if sha(driver)!='3c73cbfdc9115121404e28ce44429de3c9e9bafd5310b8d66f4f748dc0b19e4e':raise RuntimeError('Frozen F4-objective-resume driver changed')
    source=driver.read_text(encoding='utf-8-sig')
    if hashlib.sha256(source.encode()).hexdigest()!=m['source_sha256']:raise RuntimeError('Prepared source mismatch')
    seconds=float(m['segment_seconds'])
    if not 25<=seconds<=100 or float(m['hard_driver_deadline_seconds'])!=seconds+18:raise RuntimeError('Prepared segment limits differ from approved driver')
    parent_path=Path(m['parent_report']).resolve();parent=json.loads(parent_path.read_text(encoding='utf-8-sig'))
    if parent.get('status')!='CHECKPOINT_SAVED' or not parent.get('checkpointPath') or not parent.get('checkpointSha256'):raise RuntimeError('Parent is not a successful authored checkpoint report')
    checkpoint=Path(parent['checkpointPath']).resolve()
    if not checkpoint.is_file() or sha(checkpoint)!=parent['checkpointSha256'] or parent['checkpointSha256']!=m['parent_checkpoint_sha256']:raise RuntimeError('Parent report/checkpoint/manifest hashes differ')
    if m['mutation_audit']!='PASS':raise RuntimeError('Prepared mutation audit did not pass')
    expected=source+'\nreturn FullCampaignInputDriver.LaunchBounded('+json.dumps(out.as_posix())+','+str(seconds)+'f,'+json.dumps(m['parent_checkpoint_sha256'])+');\n'
    if launch.read_text(encoding='utf-8-sig')!=expected:raise RuntimeError('Prepared launch differs from exact audited source and arguments')
    return m,{'parent_report':str(parent_path),'parent_report_sha256':sha(parent_path),'parent_checkpoint_sha256':sha(checkpoint),'parent_verified':True}

def main(argv=None):
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--expected-pid',required=True,type=int);p.add_argument('--manifest',required=True,type=Path);a=p.parse_args(argv)
    manifest_path=a.manifest.resolve();m,parent_verification=validate_prepared_manifest(manifest_path)
    launch=Path(m['launch']).resolve();out=Path(m['output']).resolve();report=out/'campaign-input-report.json'
    if report.exists():raise RuntimeError('Campaign report already exists')
    if (out/'driver-launch-attempt.json').exists():raise RuntimeError('Driver launch was already attempted; no blind retry')
    installed=Path(os.environ['USERPROFILE'])/'AppData/LocalLow/EntropicStudio/How to Vibe Coder/htvc_floor1_save.json'
    if not installed.exists() or sha(installed)!=m['parent_checkpoint_sha256']:raise RuntimeError('Root has not installed exact prepared checkpoint after snapshot')
    session=OwnedSession(a.expected_pid)
    if session.age+float(m['segment_seconds'])+20>EXIT_START_AGE:raise RuntimeError('Insufficient original session budget for safe campaign phase')
    state={'status':'SETUP','owned_pid':session.pid,'manifest':str(manifest_path),'parent_checkpoint_sha256':m['parent_checkpoint_sha256'],'parent_verification':parent_verification,'steps':[]}
    def save(): (out/'phase-setup-receipt.json').write_text(json.dumps(state,ensure_ascii=False,indent=2),encoding='utf-8')
    save()
    try:
        state['steps'].append({'auto_tick':command(session,['editor','set_auto_tick','--enabled','true','--interval-ms','50','--persist','false'],5)});save()
        scene_code='''if (UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode) throw new System.InvalidOperationException("Expected Edit Mode before saved Floor1 open");
for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
    if (UnityEngine.SceneManagement.SceneManager.GetSceneAt(i).isDirty) throw new System.InvalidOperationException("Dirty edit scene; root must save/review explicitly before campaign");
var opened = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", UnityEditor.SceneManagement.OpenSceneMode.Single);
if (opened.path != "Assets/Scenes/Floor1_Entropic.unity" || opened.isDirty) throw new System.InvalidOperationException("Saved Floor1 did not open cleanly");
return "Saved Floor1 open in Edit Mode; no scene save performed";
'''
        scene_file=out/'open-saved-floor1.cs';scene_file.write_text(scene_code,encoding='utf-8')
        state['steps'].append({'open_saved_floor1':command(session,['script','eval','--file',scene_file,'--timeout','10'],13)});save()
        state['steps'].append({'play':command(session,['editor.playmode','start'],10)});save()
        def record_readiness(value):
            state.setdefault('readiness_observations',[]).append(value);save()
        state['readiness']=await_play_ready(session,out,float(m['segment_seconds']),record_readiness);save()
        state['steps'].append({'launch_driver':launch_driver_once(session,out,launch,record_readiness)});state['status']='DRIVER_RUNNING';save()
        # Remain alive until terminal report so outer finally wrapper does not exit prematurely.
        while True:
            session.check();terminal=read_terminal(report)
            if terminal:
                state['status']=terminal;save();return 0 if terminal in {'PASS','CHECKPOINT_SAVED','CAMPAIGN_FINAL_REACHED'} else 1
            if session.age>=EXIT_START_AGE:raise TimeoutError('Acceptance phase reached graceful-exit boundary')
            time.sleep(.2)
    except Exception as exc:
        state['status']='PHASE_SETUP_FAILED';state['error']=str(exc);save();raise

if __name__=='__main__':raise SystemExit(main())
