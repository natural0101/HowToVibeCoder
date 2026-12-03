"""Root-only read-only Play readiness and at-most-once driver launch. No Editor creation."""
from pathlib import Path
import hashlib,json,time,subprocess,re
from owned_session import command,EXIT_START_AGE

PROBE='''using System.Linq;
var g = HowToVibeCoder.Core.GameStateManager.Instance;
var p = HowToVibeCoder.Player.PlayerFPSController.Instance;
var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
var pending = typeof(HowToVibeCoder.Core.GameSaveSystem).GetField("_pendingLoad", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
if (pending == null) throw new System.InvalidOperationException("Pending-load lifecycle field unavailable");
return new {
    pid = System.Diagnostics.Process.GetCurrentProcess().Id,
    playing = UnityEditor.EditorApplication.isPlaying,
    compiling = UnityEditor.EditorApplication.isCompiling,
    updating = UnityEditor.EditorApplication.isUpdating,
    frame = UnityEngine.Time.frameCount, realtime = UnityEngine.Time.realtimeSinceStartupAsDouble,
    scene = scene.name, scenePath = scene.path, sceneHandle = (int)scene.handle,
    gameInstance = g ? g.GetInstanceID() : 0, playerInstance = p ? p.GetInstanceID() : 0,
    screen = g ? g.CurrentScreen.ToString() : "missing", floor = g ? g.CurrentFloor : 0,
    started = g && g.HasStartedShift, pendingLoad = pending.GetValue(null) != null,
    drivers = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.MonoBehaviour>().Count(b => b && b.GetType().Name == "FullCampaignInputDriver"),
    driverObjects = UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>().Count(o => o && o.name == "FullCampaignInputQA")
};
'''

def sha(path):return hashlib.sha256(Path(path).read_bytes()).hexdigest()

def decode_snapshot(result):
    value=json.loads(result['stdout'])
    if isinstance(value,dict) and 'success' in value:
        if not value['success']:raise RuntimeError('Readiness query reported failure: '+str(value))
        value=value.get('data')
    if not isinstance(value,dict):raise RuntimeError('Readiness query did not return an object')
    required={'pid','playing','compiling','updating','frame','realtime','scene','scenePath','sceneHandle','gameInstance','playerInstance','screen','floor','started','pendingLoad','drivers','driverObjects'}
    if not required<=value.keys():raise RuntimeError('Readiness snapshot lacks fields: '+str(sorted(required-value.keys())))
    if type(value['sceneHandle']) is not int:raise RuntimeError('Readiness sceneHandle is not the numeric Unity handle')
    return value

def ready(sample,pid):
    if sample['pid']!=pid:raise RuntimeError('Readiness answered from a different Editor PID')
    if sample['drivers'] or sample['driverObjects']:raise RuntimeError('An input driver already exists; refuse another launch')
    return (sample['playing'] and not sample['compiling'] and not sample['updating'] and sample['scene']=='Floor1_Entropic'
        and sample['scenePath']=='Assets/Scenes/Floor1_Entropic.unity' and sample['gameInstance']!=0 and sample['playerInstance']!=0
        and sample['screen']=='MainMenu' and sample['floor']==1 and not sample['started'] and not sample['pendingLoad'])

def stable_advance(previous,current):
    return all(previous[k]==current[k] for k in ['pid','sceneHandle','gameInstance','playerInstance']) and current['frame']>previous['frame'] and current['realtime']>previous['realtime']

def await_play_ready(session,out,segment_seconds,record,command_fn=command,clock=time.monotonic,sleep=time.sleep):
    """Retry only this read-only query, for at most12s, respecting original exit reserve."""
    path=Path(out)/'read-play-readiness.cs';path.write_text(PROBE,encoding='utf-8')
    budget=min(12.0,EXIT_START_AGE-session.age-float(segment_seconds)-20.0)
    if budget<1:raise TimeoutError('No original session budget for two read-only readiness samples; use a fresh bounded session')
    deadline=clock()+budget;previous=None;attempt=0
    while clock()<deadline and attempt<16:
        session.check();attempt+=1;remaining=deadline-clock()
        if remaining<1.3:break
        eval_seconds=min(6,int(remaining-.3))
        started=clock()
        try:
            result=command_fn(session,['script','eval','--file',path,'--timeout',str(eval_seconds)],min(eval_seconds+.25,remaining))
        except (RuntimeError,subprocess.TimeoutExpired) as exc:
            record({'attempt':attempt,'elapsed_seconds':clock()-started,'eval_timeout_seconds':eval_seconds,'read_only_error':str(exc)})
            # Only known transient read-only transport failures are retryable. Never retry a driver launch.
            known_eval_timeout=bool(re.search(r'script eval did not complete within its\s*\d+(?:\.\d+)?s timeout',str(exc),re.IGNORECASE))
            if not isinstance(exc,subprocess.TimeoutExpired) and 'EDITOR_CONNECTION_LOST' not in str(exc) and not known_eval_timeout:raise
            previous=None
        else:
            sample=decode_snapshot(result);record({'attempt':attempt,'elapsed_seconds':clock()-started,'eval_timeout_seconds':eval_seconds,'snapshot':sample})
            if ready(sample,session.pid):
                if previous is not None and stable_advance(previous,sample):
                    if session.age+float(segment_seconds)+20>EXIT_START_AGE:raise TimeoutError('Readiness consumed original safe launch budget')
                    return {'status':'READY','attempts':attempt,'previous':previous,'current':sample,'budget_seconds':budget,'read_only':True}
                previous=sample
            else:previous=None
        sleep(min(.2,max(0,deadline-clock())))
    raise TimeoutError('Play did not produce two stable advancing MainMenu frames within bounded readiness budget')

def guarded_launch_text(source,pid):
    needle='\nreturn FullCampaignInputDriver.LaunchBounded('
    if source.count(needle)!=1:raise RuntimeError('Expected exactly one terminal driver launch')
    guard='''
if (System.Diagnostics.Process.GetCurrentProcess().Id != EXPECTED_PID) throw new System.InvalidOperationException("Wrong owned Editor at driver launch");
if (!UnityEditor.EditorApplication.isPlaying || UnityEditor.EditorApplication.isCompiling || UnityEditor.EditorApplication.isUpdating) throw new System.InvalidOperationException("Editor lifecycle changed after readiness");
if (UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.MonoBehaviour>().Any(b => b && b.GetType().Name == "FullCampaignInputDriver") || UnityEngine.Resources.FindObjectsOfTypeAll<UnityEngine.GameObject>().Any(o => o && o.name == "FullCampaignInputQA")) throw new System.InvalidOperationException("Existing QA driver: refuse duplicate launch");
'''.replace('EXPECTED_PID',str(int(pid)))
    return source.replace(needle,guard+needle)

def launch_driver_once(session,out,launch,record,command_fn=command):
    """An IPC failure leaves a durable attempted marker; caller never retries mutation."""
    out=Path(out);marker=out/'driver-launch-attempt.json'
    if marker.exists():raise RuntimeError('Driver launch was already attempted; inspect effects in original session, never replay blindly')
    if (out/'campaign-input-report.json').exists():raise RuntimeError('Campaign report already exists')
    guarded=out/'guarded-driver-launch.cs';guarded.write_text(guarded_launch_text(Path(launch).read_text(encoding='utf-8-sig'),session.pid),encoding='utf-8')
    attempt={'status':'ATTEMPT_RECORDED_BEFORE_IPC','pid':session.pid,'original_launch_sha256':sha(launch),'guarded_launch_sha256':sha(guarded),'mutating_attempts':1,'retry_allowed':False}
    with marker.open('x',encoding='utf-8') as stream:json.dump(attempt,stream,indent=2)
    record({'launch_attempt':attempt})
    try:result=command_fn(session,['script','eval','--file',guarded,'--timeout','10'],13)
    except Exception as exc:
        attempt.update(status='IPC_FAILED_OUTCOME_UNKNOWN_NO_RETRY',error=str(exc));marker.write_text(json.dumps(attempt,indent=2),encoding='utf-8');record({'launch_outcome':attempt});raise
    attempt['status']='IPC_RETURNED';marker.write_text(json.dumps(attempt,indent=2),encoding='utf-8');record({'launch_outcome':attempt});return result
