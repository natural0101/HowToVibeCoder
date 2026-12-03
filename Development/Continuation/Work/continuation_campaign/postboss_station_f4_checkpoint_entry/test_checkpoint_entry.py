from pathlib import Path
import os,subprocess,json,datetime,hashlib
B=Path(__file__).parent;E=Path('C:/Users/se-20/UnityEditors/6000.3.29f1/Editor/Data');O=B/'checks'/('managed_'+datetime.datetime.now().strftime('%Y%m%d_%H%M%S_%f'));O.mkdir(parents=True)
env=os.environ.copy();env.update(DOTNET_PROCESSOR_COUNT='2',OMP_NUM_THREADS='2',OPENBLAS_NUM_THREADS='2')
old=(B.parent/'postboss_station_f4_120841/BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig');new=(B/'BoundedCampaignInputDriver.cs').read_text(encoding='utf-8-sig')
def method(s,start,end):return s[s.index(start):s.index(end,s.index(start))]
old_method=method(old,'    IEnumerator Checkpoint()','    IEnumerator BoundedCampaign()')
new_methods=method(new,'    void BeginCheckpoint()','    IEnumerator BoundedCampaign()')
timeout=next(x.strip() for x in new.splitlines() if 'if (checkpointing && Wall > checkpointWallDeadline)' in x)
assert 'if (suspended && !checkpointing)' in old and 'if (suspended && !checkpointing)' in new
assert 'bool uiClick = mouseClick && G && (!IsPaused || checkpointing)' in old and 'bool uiClick = mouseClick && G && (!IsPaused || checkpointing)' in new
template=r'''using System;
using System.Collections;
using System.Collections.Generic;
using System.Text.Json;
using System.IO;
using File=FakeFile;
public enum Key { Escape }
public enum GameScreen { Playing, Pause }
public struct Vector3 { public static Vector3 zero=>new Vector3(); public static float Distance(Vector3 a,Vector3 b)=>0; }
public static class Mathf { public static float Abs(float x)=>Math.Abs(x); }
public class Transform { public Vector3 position; }
public class Player { public float Health=100; public Transform transform=new Transform(); }
public class Game { public int CurrentFloor=4,Cash=6125,OwnedWeaponsMask=63; public GameScreen CurrentScreen=GameScreen.Playing; }
public class Report { public string stage,output="test-output",checkpointSha256,checkpointPath; }
public class SavedProbe { public int CurrentFloor=4,Cash=6125,OwnedWeaponsMask=63;public float PlayerHp=100;public Vector3 PlayerPos; }
public static class Application { public static string persistentDataPath="fake-no-disk"; }
public static class JsonUtility {public static T FromJson<T>(string text) where T:new()=>new T();}
public static class FakeFile {public static bool Exists(string path)=>true;public static byte[] ReadAllBytes(string path)=>new byte[]{123,125};public static void WriteAllBytes(string path,byte[] b){} }
public abstract class Fixture {
 public bool checkpointing,suspended,fire=true,combat=true,mouseClick=true,hasLook=true,BlockClick;
 public Vector3 movement=Vector3.zero; public HashSet<Key>manualKeys=new HashSet<Key>{Key.Escape};
 public double Wall,Now,checkpointWallDeadline=double.PositiveInfinity,stageDeadline=double.PositiveInfinity;
 public Game G=new Game();public Player P=new Player();public Report report=new Report();
 public int Clicks,PlansEnded,Shots;public string Status;public Stack<IEnumerator> stack=new Stack<IEnumerator>();
 public bool IsPaused=>G.CurrentScreen==GameScreen.Pause;
 public bool UiClickAllowed=>mouseClick&&(!IsPaused||checkpointing);
 public void Save(){}public void EndPlan(string x){PlansEnded++;}public void Shot(string x){Shots++;}
 public string Hash(byte[] b)=>"managed-readback";public void Finish(string status,string error){Status=status;}
 public IEnumerator Press(Key key){manualKeys.Add(key);G.CurrentScreen=GameScreen.Pause;yield return null;manualKeys.Remove(key);yield return null;yield return null;}
 public IEnumerator Until(Func<bool> cond,float timeout,string label){while(!cond())yield return null;}
 public IEnumerator Click(string target){
  if(target!="Btn_PauseSave")throw new Exception("Unexpected button");
  mouseClick=true;while(BlockClick)yield return null;
  if(!UiClickAllowed)throw new Exception("Native click guard denied checkpoint");Clicks++;yield return null;mouseClick=false;
 }
 public abstract IEnumerator Run();public virtual void EnterAutomatic(){checkpointing=true;}
 public virtual void Guard(){}
 public void Pump(int frames){if(stack.Count==0&&Status==null)stack.Push(Run());for(int frame=0;frame<frames&&Status==null;frame++){
  Wall+=.05;if(!IsPaused)Now+=.05;suspended=IsPaused;Guard();
  if(suspended&&!checkpointing)continue;
  for(int n=0;n<100&&stack.Count>0;n++){var top=stack.Peek();if(!top.MoveNext()){stack.Pop();continue;}if(top.Current is IEnumerator child){stack.Push(child);continue;}break;}
 }}
}
public class Old:Fixture { OLD_METHOD public override IEnumerator Run()=>Checkpoint(); }
public class New:Fixture { NEW_METHODS public override IEnumerator Run()=>Checkpoint(); public override void EnterAutomatic()=>BeginCheckpoint(); public override void Guard(){ TIMEOUT } }
public static class Test {
 static List<string> passed=new List<string>(); static void Need(bool b,string msg){if(!b)throw new Exception(msg);passed.Add(msg);}
 public static void Main(){
  var old=new Old();old.Pump(600);Need(old.IsPaused&&old.suspended&&!old.checkpointing&&old.Clicks==0&&old.Status==null,"Old direct native checkpoint pause stall reproduced");
  var oldauto=new Old();oldauto.EnterAutomatic();oldauto.Pump(30);Need(oldauto.Status=="CHECKPOINT_SAVED"&&oldauto.Clicks==1,"Old automatic flag path succeeds");
  var direct=new New();direct.Pump(30);Need(direct.Status=="CHECKPOINT_SAVED"&&direct.Clicks==1&&direct.Shots==1,"New direct checkpoint reaches native save click and readback");
  var automatic=new New();automatic.EnterAutomatic();var deadline=automatic.checkpointWallDeadline;automatic.Wall+=1;automatic.EnterAutomatic();Need(automatic.PlansEnded==1&&automatic.checkpointWallDeadline==deadline,"Common checkpoint entry idempotent and deadline not extended");automatic.Pump(30);Need(automatic.Status=="CHECKPOINT_SAVED"&&automatic.Clicks==1,"New automatic checkpoint reaches same save path");
  var controls=new New();controls.EnterAutomatic();Need(!controls.fire&&!controls.combat&&!controls.mouseClick&&!controls.hasLook&&controls.manualKeys.Count==0,"Entry neutralizes QA controls");
  controls.G.CurrentScreen=GameScreen.Pause;controls.mouseClick=true;Need(controls.UiClickAllowed,"Paused UI input allowed during checkpoint only");controls.checkpointing=false;Need(!controls.UiClickAllowed,"Ordinary paused UI guard unchanged");
  var blocked=new New{BlockClick=true};try{blocked.Pump(400);throw new Exception("No timeout");}catch(TimeoutException e){Need(e.Message=="Native Pause/Save wall deadline"&&blocked.Wall<=16.1&&blocked.Status==null,"Paused save stall fails within16s wall despite frozen Now");}
  Console.WriteLine(JsonSerializer.Serialize(passed));
 }
}'''
fixture=O/'CheckpointEntryTests.cs';fixture.write_text(template.replace('OLD_METHOD',old_method).replace('NEW_METHODS',new_methods).replace('TIMEOUT',timeout),encoding='utf-8')
framework=max((E/'NetCoreRuntime/shared/Microsoft.NETCore.App').iterdir());refs=[p for p in framework.glob('System*.dll') if not p.name.endswith('.Native.dll')]
rsp=O/'tests.rsp';rsp.write_text('\n'.join(['-nostdlib+','-target:exe',f'-out:"{O/"CheckpointEntryTests.dll"}"',*[f'-r:"{p}"' for p in refs],f'"{fixture}"']),encoding='utf-8')
def run(args):
 p=subprocess.run([str(x) for x in args],env=env,capture_output=True,text=True,encoding='utf-8',timeout=120);assert p.returncode==0,p.stdout+p.stderr;return p.stdout
run([E/'NetCoreRuntime/dotnet.exe',E/'DotNetSdkRoslyn/csc.dll','@'+str(rsp)])
(O/'CheckpointEntryTests.runtimeconfig.json').write_text(json.dumps({'runtimeOptions':{'tfm':'net6.0','framework':{'name':'Microsoft.NETCore.App','version':framework.name}}}),encoding='utf-8')
cases=json.loads(run([E/'NetCoreRuntime/dotnet.exe',O/'CheckpointEntryTests.dll']));assert len(cases)==9
receipt={'status':'PASS_MANAGED_EXACT_CHECKPOINT_ITERATORS','cases':cases,'count':len(cases),'old_method_sha256':hashlib.sha256(old_method.encode()).hexdigest(),'new_methods_sha256':hashlib.sha256(new_methods.encode()).hexdigest(),'real_disk_game_save_writes':False,'Unity_launched':False,'scope':'Exact old/new checkpoint iterators and exact new wall guard execute with managed input/screen/readback adapters; live Unity still required.'}
(B/'managed_tests_receipt.json').write_text(json.dumps(receipt,indent=2)+'\n',encoding='utf-8');print(json.dumps(receipt,indent=2))
