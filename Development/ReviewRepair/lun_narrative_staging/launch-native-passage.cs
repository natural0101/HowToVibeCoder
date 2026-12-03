// EXTERNAL QA ONLY. Root launches in disposable Play. Never import into Assets.
// Explicit prerequisite/pose setup, then ONLY InputSystem W/S/E events plus read-only observations.
// This proves a local doorway interaction and physical passage, NOT campaign traversal.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

public sealed class LunNativePassageDriver : MonoBehaviour
{
    public static LunNativePassageDriver Instance;
    public string status="RUNNING",stage="launch",failure,output;
    public const string Method="LOCAL_INPUTSYSTEM_PASSAGE_AFTER_EXPLICIT_FIXTURE_SETUP_NOT_CAMPAIGN";
    public readonly List<object> checks=new(),samples=new();
    public readonly List<string> errors=new(),banners=new(),screenshots=new();
    readonly Stack<IEnumerator> steps=new();
    readonly Dictionary<string,byte[]> savedFiles=new();
    Keyboard keyboard,oldKeyboard;Mouse mouse,oldMouse;Key key=Key.None;
    InputSettings.BackgroundBehavior oldBackground;
    InputSettings.EditorInputBehaviorInPlayMode oldRouting;
    float started,nextSample,oldTimeScale;
    bool closed,configured,setupComplete,saveFilesRestored,languageRestored,inputSettingsRestored;
    string oldLanguage,oldLanguagePref;bool hadLanguagePref;
    int completions;
    GameStateManager observed;
    Floor4Director director;
    GameStateManager G=>GameStateManager.Instance;
    PlayerFPSController Player=>PlayerFPSController.Instance;
    LunEmergencyExitPresentation P=>director?director.ExitPresentation:null;
    string SavePath=>Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
    public static object Launch(string folder)
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Disposable Play required");
        if(Instance)throw new InvalidOperationException("Native passage driver already exists");
        Directory.CreateDirectory(folder);
        if(File.Exists(Path.Combine(folder,"report.json")))throw new InvalidOperationException("Use a fresh output folder");
        var go=new GameObject("ExternalLunNativePassageDriver");Object.DontDestroyOnLoad(go);
        var self=go.AddComponent<LunNativePassageDriver>();Instance=self;self.output=folder;
        foreach(var file in new[]{self.SavePath,self.SavePath+".bak",self.SavePath+".tmp"})
        {
            self.savedFiles[file]=File.Exists(file)?File.ReadAllBytes(file):null;
            if(self.savedFiles[file]!=null)File.WriteAllBytes(Path.Combine(folder,"owner-backup-"+Path.GetFileName(file)),self.savedFiles[file]);
        }
        self.oldTimeScale=Time.timeScale;self.oldLanguage=LocalizationDB.CurrentLanguage;
        self.hadLanguagePref=PlayerPrefs.HasKey("HTVC_Language");self.oldLanguagePref=PlayerPrefs.GetString("HTVC_Language","");
        self.started=Time.realtimeSinceStartup;Application.logMessageReceived+=self.Log;
        self.steps.Push(self.Run());self.Flush();return new{status=self.status,method=Method,output=folder};
    }
    void Log(string message,string trace,LogType type)
    {if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert)errors.Add(message+"\n"+trace);}
    void Banner(string text,float duration){banners.Add(text);}
    void Completed(){completions++;}
    void Inject()
    {
        if(closed)return;
        keyboard.MakeCurrent();mouse.MakeCurrent();
        InputSystem.QueueStateEvent(keyboard,key==Key.None?new KeyboardState():new KeyboardState(key));
        InputSystem.QueueStateEvent(mouse,new MouseState());
    }
    void ConfigureInput()
    {
        oldKeyboard=Keyboard.current;oldMouse=Mouse.current;
        oldBackground=InputSystem.settings.backgroundBehavior;oldRouting=InputSystem.settings.editorInputBehaviorInPlayMode;
        configured=true;
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();
        InputSystem.EnableDevice(keyboard);InputSystem.EnableDevice(mouse);keyboard.MakeCurrent();mouse.MakeCurrent();
        InputSystem.onBeforeUpdate+=Inject;
    }
    object Vec(Vector3 v)=>new{x=v.x,y=v.y,z=v.z};
    object Snapshot()=>new {time=Time.realtimeSinceStartup-started,stage,input=key.ToString(),setupComplete,
        frame=Time.frameCount,screen=G?G.CurrentScreen.ToString():"missing",bits=G?G.StoryBeatsMask:0,
        position=Vec(Player?Player.transform.position:Vector3.zero),yaw=Player?Player.CurrentYaw:0,
        grounded=Player&&Player.IsGrounded,interactable=Player?.CurrentInteractable?.GetType().Name,
        prompt=Player?Player.CurrentPromptText:"",doorOpen=P&&P.DoorOpen,finished=director&&director.Finished,completions,
        left=Vec(P&&P.LeftLeaf?P.LeftLeaf.localPosition:Vector3.zero),right=Vec(P&&P.RightLeaf?P.RightLeaf.localPosition:Vector3.zero)};
    void Check(string name,bool ok,string detail="")
    {stage=name;checks.Add(new{name,result=ok?"PASS":"FAIL",detail,observation=Snapshot()});Flush();if(!ok)throw new InvalidOperationException(name+": "+detail);}
    void Flush()=>File.WriteAllText(Path.Combine(output,"report.json"),Newtonsoft.Json.JsonConvert.SerializeObject(
        new{status,method=Method,stage,failure,setupComplete,saveFilesRestored,languageRestored,inputSettingsRestored,
            checks=checks.ToArray(),samples=samples.ToArray(),banners=banners.ToArray(),errors=errors.ToArray(),screenshots=screenshots.ToArray()},
        Newtonsoft.Json.Formatting.Indented));
    void Update()
    {
        if(closed)return;
        try
        {
            if(Time.realtimeSinceStartup-started>75)throw new TimeoutException("Local passage watchdog75s");
            if(setupComplete && Time.realtimeSinceStartup>=nextSample)
            {nextSample=Time.realtimeSinceStartup+.1f;samples.Add(Snapshot());}
            while(steps.Count>0)
            {
                var step=steps.Peek();if(!step.MoveNext()){steps.Pop();continue;}
                if(step.Current is IEnumerator nested){steps.Push(nested);continue;}return;
            }
            Finish("PASS",null);
        }
        catch(Exception ex){Finish("FAIL",ex.ToString());}
    }
    IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
    IEnumerator Until(Func<bool> condition,float seconds,string name)
    {stage=name;Flush();float until=Time.realtimeSinceStartup+seconds;while(!condition()){if(Time.realtimeSinceStartup>until)throw new TimeoutException(name);yield return null;}}
    IEnumerator Shot(string name)
    {var path=Path.Combine(output,name+".png");ScreenCapture.CaptureScreenshot(path);screenshots.Add(path);yield return null;yield return null;Flush();}
    IEnumerator Run()
    {
        // The only world/progress/pose mutations are in this explicit setup block.
        GameSaveSystem.CancelPendingLoad();SceneManager.LoadScene("Floor4_Security");yield return null;yield return Wait(.5f);
        director=Floor4Director.Instance;Check("fixture_objects",G && Player && director && P);
        G.SetScreen(GameScreen.Playing);Time.timeScale=1;LocalizationDB.SetLanguage("ru");
        G.StoryBeatsMask=LunNarrative.Introduced;director.Finished=false;director.Verdict=1;
        var boss=director.Boss.CaptureState();boss.Active=false;boss.Defeated=true;boss.Health=0;
        boss.DroneHealth=new[]{0f,0f,0f,0f};director.Boss.RestoreState(boss);
        P.ResetAfterLoad();Player.RestoreSavedPose(new Vector3(0,.05f,-20),180,0,100,100);
        observed=G;observed.OnBannerRequested+=Banner;observed.OnBannerQueued+=Banner;director.OnCompleted+=Completed;
        ConfigureInput();setupComplete=true;stage="native_input_boundary";samples.Add(Snapshot());Flush();
        // From here no transforms, progress, Interact, RequestExit, CompleteFloor or screen writes.
        yield return Wait(.25f);
        Check("native_initial_closed",!P.DoorOpen && !director.Finished && (G.StoryBeatsMask&LunNarrative.ExitOpened)==0);
        yield return Shot("closed_before_input");
        key=Key.W;yield return Wait(1.2f);var contact=Player.transform.position;
        yield return Wait(.45f);key=Key.None;
        Check("closed_door_blocks_controller",contact.z< -21 && contact.z> -23.3f && Vector3.Distance(contact,Player.transform.position)<.06f && !director.Finished,
            "Held W1.65s against closed leaf; compare final450ms displacement");
        yield return Shot("closed_contact_native");
        // Back away via S: at contact the interaction trigger can be behind the eye ray.
        key=Key.S;yield return Until(()=>Player.transform.position.z> -20.8f,3,"back_away_with_s");key=Key.None;
        yield return Wait(.15f);
        Check("native_ray_selects_exit",Player.CurrentInteractable is Floor4Station station && station.Kind==Floor4StationKind.Exit,
            "Read-only CurrentInteractable; no direct Interact call");
        key=Key.E;yield return Wait(.12f);key=Key.None;
        yield return Until(()=>(G.StoryBeatsMask&LunNarrative.CorporateDenial)!=0,3,"e_started_dialogue");
        Check("single_e_begins_no_skip",!director.Finished && !P.DoorOpen);
        yield return Until(()=>P.DoorOpen,20,"wait_physical_open");
        var left=P.LeftLeaf.GetComponentInChildren<Collider>();var right=P.RightLeaf.GetComponentInChildren<Collider>();
        Check("open_geometry_and_story",left&&right&&left.enabled&&right.enabled&&Mathf.Abs(left.bounds.center.x-right.bounds.center.x)>3.5f
            && (G.StoryBeatsMask&LunNarrative.ExitOpened)!=0 && !director.Finished);
        yield return Shot("open_before_passage_native");
        key=Key.W;yield return Until(()=>P.Portal.InverseTransformPoint(Player.transform.position).z<-.85f,4,"walk_through_open_door");key=Key.None;
        yield return Wait(.25f);
        var local=P.Portal.InverseTransformPoint(Player.transform.position);
        Check("controller_inside_cabin",Mathf.Abs(local.x)<1.15f && local.z<-.55f && local.z>-4.3f && Player.IsGrounded && !director.Finished,
            "Only W moved the controller across the door; no E after opening");
        yield return Shot("inside_cabin_native");
        yield return Until(()=>G.CurrentScreen==GameScreen.Victory,10,"thanks_then_victory");
        Check("native_passage_completes_once",director.Finished && completions==1 && banners.Any(x=>x.Contains("Спасибо, Лун")));
        yield return Shot("victory_native_passage");
        Check("no_runtime_errors",errors.Count==0,string.Join("\n",errors));
    }
    void Finish(string result,string message)
    {
        if(closed)return;closed=true;status=result;failure=message;key=Key.None;
        InputSystem.onBeforeUpdate-=Inject;
        if(configured)
        {
            if(keyboard!=null && keyboard.added)InputSystem.RemoveDevice(keyboard);
            if(mouse!=null && mouse.added)InputSystem.RemoveDevice(mouse);
            if(oldKeyboard!=null && oldKeyboard.added)oldKeyboard.MakeCurrent();
            if(oldMouse!=null && oldMouse.added)oldMouse.MakeCurrent();
            InputSystem.settings.backgroundBehavior=oldBackground;InputSystem.settings.editorInputBehaviorInPlayMode=oldRouting;
            inputSettingsRestored=InputSystem.settings.backgroundBehavior==oldBackground && InputSystem.settings.editorInputBehaviorInPlayMode==oldRouting;
        }
        Application.logMessageReceived-=Log;
        if(!ReferenceEquals(observed,null)){observed.OnBannerRequested-=Banner;observed.OnBannerQueued-=Banner;}
        if(!ReferenceEquals(director,null))director.OnCompleted-=Completed;
        GameSaveSystem.CancelPendingLoad();Time.timeScale=oldTimeScale;
        foreach(var pair in savedFiles){if(pair.Value!=null)File.WriteAllBytes(pair.Key,pair.Value);else if(File.Exists(pair.Key))File.Delete(pair.Key);}
        saveFilesRestored=savedFiles.All(p=>p.Value==null?!File.Exists(p.Key):File.Exists(p.Key)&&File.ReadAllBytes(p.Key).SequenceEqual(p.Value));
        LocalizationDB.SetLanguage(oldLanguage);
        if(hadLanguagePref)PlayerPrefs.SetString("HTVC_Language",oldLanguagePref);else PlayerPrefs.DeleteKey("HTVC_Language");PlayerPrefs.Save();
        languageRestored=LocalizationDB.CurrentLanguage==oldLanguage && PlayerPrefs.HasKey("HTVC_Language")==hadLanguagePref
            && (!hadLanguagePref || PlayerPrefs.GetString("HTVC_Language")==oldLanguagePref);
        Flush();Debug.Log("[LunNativePassage] "+status+"; checks="+checks.Count+"; local input test after fixture setup; save restored="+saveFilesRestored);
    }
    public void Stop()=>Finish("STOPPED","Owner stopped local passage test");
    void OnDestroy(){if(!closed)Finish("STOPPED","Driver destroyed");if(Instance==this)Instance=null;}
}
return LunNativePassageDriver.Launch("D:/Codex/2026-11-30/x20/work/review_repair/lun_narrative_staging/native_passage_20261203");
