// EXTERNAL QA ONLY. Pipeline execute file; NEVER add to Assets/release.
// Explicit fixtures: scene loads, public progress fields/RestoreState, public Interact calls,
// player RestoreSavedPose. This is not genuine input or a campaign traversal certification.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

public sealed class LunNarrativeFixture : MonoBehaviour
{
    [Serializable] public sealed class Check { public string name, result, detail; public int floor,cash,bits,completions; public bool finished,doorOpen; public Vector3 left,right; }
    [Serializable] public sealed class Report
    {
        public string status="RUNNING",method="PUBLIC_API_FIXTURE_NOT_GENUINE_INPUT",failure,stage,output,startedUtc;
        public bool saveFilesRestored,languageRestored;
        public List<Check> checks=new();public List<string> banners=new(),errors=new(),screenshots=new();
    }
    public static LunNarrativeFixture Instance;
    public Report report;
    readonly Stack<IEnumerator> steps=new();
    readonly Dictionary<string,byte[]> savedFiles=new();
    GameStateManager observed;
    string oldLanguage,oldLanguagePref;
    bool hadLanguagePref,closed;
    int completions;
    float started;
    GameStateManager G=>GameStateManager.Instance;
    Floor4Director D=>Floor4Director.Instance;
    LunEmergencyExitPresentation P=>D?D.ExitPresentation:null;
    Floor4Station Exit=>Object.FindObjectsByType<Floor4Station>(FindObjectsSortMode.None).Single(s=>s.Kind==Floor4StationKind.Exit);
    string SavePath=>Path.Combine(Application.persistentDataPath,"htvc_floor1_save.json");
    public static object Launch(string folder)
    {
        if(!Application.isPlaying)throw new InvalidOperationException("Launch only in disposable Play session");
        if(Instance)throw new InvalidOperationException("Lun fixture already exists");
        var go=new GameObject("ExternalLunNarrativeFixture");Object.DontDestroyOnLoad(go);
        var self=go.AddComponent<LunNarrativeFixture>();Instance=self;
        self.report=new Report{output=folder,startedUtc=DateTime.UtcNow.ToString("o")};Directory.CreateDirectory(folder);
        foreach(var file in new[]{self.SavePath,self.SavePath+".bak",self.SavePath+".tmp"})
        {
            self.savedFiles[file]=File.Exists(file)?File.ReadAllBytes(file):null;
            if(self.savedFiles[file]!=null)File.WriteAllBytes(Path.Combine(folder,"owner-backup-"+Path.GetFileName(file)),self.savedFiles[file]);
        }
        self.oldLanguage=LocalizationDB.CurrentLanguage;self.hadLanguagePref=PlayerPrefs.HasKey("HTVC_Language");
        self.oldLanguagePref=PlayerPrefs.GetString("HTVC_Language","");
        self.started=Time.realtimeSinceStartup;Application.logMessageReceived+=self.Log;
        self.steps.Push(self.Run());self.Flush();return new{status="RUNNING",method=self.report.method,output=folder};
    }
    void Log(string message,string trace,LogType type)
    {if(type==LogType.Exception || type==LogType.Error || type==LogType.Assert)report.errors.Add(message+"\n"+trace);}
    void Banner(string text,float seconds){report.banners.Add(SceneManager.GetActiveScene().name+" | "+LocalizationDB.CurrentLanguage+" | "+text);}
    void Observe()
    {
        if(ReferenceEquals(observed,G))return;
        if(!ReferenceEquals(observed,null)){observed.OnBannerRequested-=Banner;observed.OnBannerQueued-=Banner;}
        observed=G;if(observed){observed.OnBannerRequested+=Banner;observed.OnBannerQueued+=Banner;}
    }
    void Update()
    {
        if(closed || report==null)return;Observe();
        try
        {
            if(Time.realtimeSinceStartup-started>240)throw new TimeoutException("Fixture global watchdog240s");
            while(steps.Count>0)
            {
                var step=steps.Peek();
                if(!step.MoveNext()){steps.Pop();continue;}
                if(step.Current is IEnumerator next){steps.Push(next);continue;}
                return;
            }
            Finish("PASS",null);
        }
        catch(Exception ex){Finish("FAIL",ex.ToString());}
    }
    void CheckNow(string name,bool ok,string detail="")
    {
        report.stage=name;
        report.checks.Add(new Check{name=name,result=ok?"PASS":"FAIL",detail=detail,floor=G?G.CurrentFloor:0,
            cash=G?G.Cash:0,bits=G?G.StoryBeatsMask:0,completions=completions,finished=D&&D.Finished,
            doorOpen=P&&P.DoorOpen,left=P&&P.LeftLeaf?P.LeftLeaf.localPosition:Vector3.zero,
            right=P&&P.RightLeaf?P.RightLeaf.localPosition:Vector3.zero});Flush();
        if(!ok)throw new InvalidOperationException(name+": "+detail);
    }
    void Flush()
    {
        if(report==null)return;
        // Dynamic Pipeline classes are omitted by JsonUtility; project plain data explicitly.
        var snapshot=new {report.status,report.method,report.failure,report.stage,report.output,report.startedUtc,
            report.saveFilesRestored,report.languageRestored,
            checks=report.checks.Select(c=>new {c.name,c.result,c.detail,c.floor,c.cash,c.bits,c.completions,c.finished,c.doorOpen,
                left=new {c.left.x,c.left.y,c.left.z},right=new {c.right.x,c.right.y,c.right.z}}).ToArray(),
            banners=report.banners.ToArray(),errors=report.errors.ToArray(),screenshots=report.screenshots.ToArray()};
        File.WriteAllText(Path.Combine(report.output,"report.json"),
            Newtonsoft.Json.JsonConvert.SerializeObject(snapshot,Newtonsoft.Json.Formatting.Indented));
    }
    void Finish(string status,string failure)
    {
        if(closed)return;closed=true;report.status=status;report.failure=failure;
        GameSaveSystem.CancelPendingLoad();Time.timeScale=1;
        Application.logMessageReceived-=Log;
        if(!ReferenceEquals(observed,null)){observed.OnBannerRequested-=Banner;observed.OnBannerQueued-=Banner;}
        foreach(var pair in savedFiles)
        {
            if(pair.Value!=null)File.WriteAllBytes(pair.Key,pair.Value);
            else if(File.Exists(pair.Key))File.Delete(pair.Key);
        }
        report.saveFilesRestored=savedFiles.All(p=>p.Value==null?!File.Exists(p.Key):File.Exists(p.Key)&&File.ReadAllBytes(p.Key).SequenceEqual(p.Value));
        LocalizationDB.SetLanguage(oldLanguage);
        if(hadLanguagePref)PlayerPrefs.SetString("HTVC_Language",oldLanguagePref);else PlayerPrefs.DeleteKey("HTVC_Language");PlayerPrefs.Save();
        report.languageRestored=LocalizationDB.CurrentLanguage==oldLanguage && PlayerPrefs.HasKey("HTVC_Language")==hadLanguagePref;
        Flush();Debug.Log("[LunFixture] "+report.status+"; "+report.checks.Count+" checks; NOT genuine input; owner save files restored="+report.saveFilesRestored);
    }
    void OnDestroy(){if(!closed && report!=null)Finish("STOPPED","QA object destroyed");if(Instance==this)Instance=null;}
    public void Stop(){Finish("STOPPED","Owner stopped fixture");}
    IEnumerator Wait(float seconds){float until=Time.realtimeSinceStartup+seconds;while(Time.realtimeSinceStartup<until)yield return null;}
    IEnumerator Until(Func<bool> condition,float seconds,string why)
    {
        report.stage=why;Flush();float until=Time.realtimeSinceStartup+seconds;
        while(!condition()){if(Time.realtimeSinceStartup>until)throw new TimeoutException(why);yield return null;}
    }
    IEnumerator LoadScene(string name)
    {
        GameSaveSystem.CancelPendingLoad();SceneManager.LoadScene(name);
        yield return null;yield return Wait(.4f);Observe();
        CheckNow("scene_"+name,G && G.gameObject.scene.name==name,"Explicit scene-load fixture");
        G.SetScreen(GameScreen.Playing);LocalizationDB.SetLanguage("ru");
    }
    IEnumerator LoadSaved(string label)
    {
        CheckNow(label+"_load_requested",GameSaveSystem.LoadNow());
        yield return null;yield return Wait(.6f);Observe();
        yield return Until(()=>G && D && P,8,label+"_objects_restored");
    }
    void Prep4(bool defeated=true,int verdict=0,int bits=0)
    {
        G.SetScreen(GameScreen.Playing);G.StoryBeatsMask=bits;G.Cash=10000;
        D.Finished=false;D.Verdict=verdict;
        var state=D.Boss.CaptureState();state.Active=false;state.Defeated=defeated;state.Health=defeated?0:D.Boss.MaxHealth;
        state.DroneHealth=new[]{0f,0f,0f,0f};D.Boss.RestoreState(state);
        P.enabled=true;P.ResetAfterLoad();completions=0;
        PlayerFPSController.Instance.RestoreSavedPose(new Vector3(0,.05f,-20),180,0,100,100);
    }
    bool PhysicallyOpen()
    {
        if(!P || !P.LeftLeaf || !P.RightLeaf)return false;
        bool positions=Vector3.Distance(P.LeftLeaf.localPosition,P.LeftClosed+Vector3.left*P.Travel)<.005f
            && Vector3.Distance(P.RightLeaf.localPosition,P.RightClosed+Vector3.right*P.Travel)<.005f;
        var a=P.LeftLeaf.GetComponentInChildren<Collider>();var b=P.RightLeaf.GetComponentInChildren<Collider>();
        return positions && a && b && a.enabled && b.enabled && Mathf.Abs(a.bounds.center.x-b.bounds.center.x)>3.5f;
    }
    IEnumerator Capture(string label)
    {
        var path=Path.Combine(report.output,label+".png");ScreenCapture.CaptureScreenshot(path);report.screenshots.Add(path);
        yield return null;yield return null;Flush();
    }
    IEnumerator Run()
    {
        yield return LoadScene("Floor2_HR");
        var terminal=Object.FindFirstObjectByType<LunReserveTerminal>();
        CheckNow("terminal_exists_separate",terminal && terminal.name=="F2_LunTerminal");
        int cash=G.Cash,mask=G.OwnedWeaponsMask,startLines=report.banners.Count;
        G.StoryBeatsMask=0;terminal.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("terminal_first_intro",LunNarrative.HasMet && report.banners.Count-startLines==3);
        startLines=report.banners.Count;terminal.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("terminal_cooldown",report.banners.Count==startLines && !terminal.CanInteract());
        CheckNow("terminal_no_reward",G.Cash==cash && G.OwnedWeaponsMask==mask);
        foreach(string language in new[]{"ru","en","zh"})
        {
            LocalizationDB.SetLanguage(language);G.StoryBeatsMask=0;startLines=report.banners.Count;
            LunNarrative.Introduce();
            string expected=language=="ru"?"Лун:":language=="en"?"Long:":"龙：";
            CheckNow("localized_intro_"+language,report.banners.Count-startLines==3 && report.banners[startLines].Contains(expected)
                && !LunNarrative.TerminalPrompt.Contains("[E]") && terminal.GetPromptText().StartsWith("[E] "));
        }
        LocalizationDB.SetLanguage("ru");yield return Wait(12.1f);
        CheckNow("terminal_cooldown_expired",terminal.CanInteract());
        G.SetScreen(GameScreen.Pause);CheckNow("terminal_menu_block",!terminal.CanInteract());G.SetScreen(GameScreen.Playing);
        startLines=report.banners.Count;terminal.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("terminal_repeat",report.banners.Count-startLines==1 && report.banners.Last().Contains("Я здесь. Рассказывай."));

        yield return LoadScene("Floor3_Fintech");
        var d3=Floor3Director.Instance;CheckNow("floor3_director",d3);
        G.StoryBeatsMask=LunNarrative.Introduced;d3.PowerOnline=false;d3.FuseMask=0;
        G.OwnedWeaponsMask|=1<<(int)WeaponType.SolderingIron;d3.RepairPower();
        CheckNow("power_prerequisites_preserved",!d3.PowerOnline && (G.StoryBeatsMask&LunNarrative.CoolingHelp)==0);
        d3.FuseMask=7;d3.RepairPower();
        CheckNow("power_hint_after_success",d3.PowerOnline && (G.StoryBeatsMask&LunNarrative.CoolingHelp)!=0 && d3.CoolingMask==0);
        int lunHints=report.banners.Count(x=>x.Contains("Лун: Вижу схему"));d3.RepairPower();
        CheckNow("power_hint_once",report.banners.Count(x=>x.Contains("Лун: Вижу схему"))==lunHints);
        G.StoryBeatsMask=0;LunNarrative.AfterPowerRestored();CheckNow("power_unknown_no_hint",G.StoryBeatsMask==0);

        yield return LoadScene("Floor4_Security");
        CheckNow("explicit_exit_refs",P && Exit.ExitPresentation==P && P.Director==D && P.Portal.position.z<0);
        D.OnCompleted+=()=>completions++;
        Prep4(false);
        CheckNow("reset_reports_closed_geometry",!P.DoorOpen && Vector3.Distance(P.LeftLeaf.localPosition,P.LeftClosed)<.005f
            && Vector3.Distance(P.RightLeaf.localPosition,P.RightClosed)<.005f);
        Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("exit_blocks_live_boss",!D.Finished && (G.StoryBeatsMask&LunNarrative.CorporateDenial)==0);
        Prep4(true);Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("exit_blocks_missing_verdict",!D.Finished && (G.StoryBeatsMask&LunNarrative.CorporateDenial)==0);
        Prep4(true,0,LunNarrative.Introduced);cash=G.Cash;D.SignVerdict(1);D.SignVerdict(2);
        CheckNow("verdict1_reward_once",D.Verdict==1 && G.Cash==cash+1800);
        Exit.Interact(PlayerFPSController.Instance.gameObject);Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("key_spam_debounce",!D.Finished && !P.DoorOpen);
        yield return Until(()=>Vector3.Distance(P.LeftLeaf.localPosition,P.LeftClosed)>.05f,15,"real_door_started");
        CheckNow("door_mid_motion",!P.DoorOpen && P.LeftLeaf.GetComponentInChildren<Collider>().enabled);
        yield return Capture("door_mid_fixture");
        var pausedPosition=P.LeftLeaf.position;G.SetScreen(GameScreen.Pause);yield return Wait(.8f);
        CheckNow("door_pause_stationary",Vector3.Distance(P.LeftLeaf.position,pausedPosition)<.001f && !D.Finished);
        G.SetScreen(GameScreen.Playing);yield return Until(()=>P.DoorOpen,8,"door_open_after_resume");
        CheckNow("door_real_geometry_open",PhysicallyOpen() && (G.StoryBeatsMask&LunNarrative.ExitOpened)!=0 && !D.Finished);
        yield return Capture("door_open_fixture");
        PlayerFPSController.Instance.RestoreSavedPose(P.Portal.TransformPoint(new Vector3(0,.05f,-.8f)),180,0,100,100);
        yield return Until(()=>G.CurrentScreen==GameScreen.Victory,9,"normal_exit_after_thanks");
        CheckNow("normal_exit_once",D.Finished && P.DoorOpen && PhysicallyOpen() && completions==1 && report.banners.Any(x=>x.Contains("Спасибо, Лун")));
        Exit.Interact(PlayerFPSController.Instance.gameObject);CheckNow("victory_repeat_no_completion",completions==1);
        yield return LoadSaved("finished");
        CheckNow("finished_load_victory",D.Finished && G.CurrentScreen==GameScreen.Victory && (G.StoryBeatsMask&LunNarrative.ExitOpened)!=0);

        yield return LoadScene("Floor4_Security");D.OnCompleted+=()=>completions++;
        Prep4(true);cash=G.Cash;D.SignVerdict(2);D.SignVerdict(1);
        CheckNow("verdict2_reward_once",D.Verdict==2 && G.Cash==cash+1800);
        startLines=report.banners.Count;Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("skipped_f2_unknown_intro",report.banners.Skip(startLines).Any(x=>x.Contains("Зови меня Лун")));
        yield return Wait(.6f);Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("explicit_skip_open_and_complete",D.Finished && PhysicallyOpen() && completions==1 && G.CurrentScreen==GameScreen.Victory);

        Prep4(true,1,LunNarrative.Introduced);Exit.Interact(PlayerFPSController.Instance.gameObject);yield return Wait(1);
        CheckNow("mid_dialogue_save",GameSaveSystem.SaveNow() && !D.Finished && (G.StoryBeatsMask&LunNarrative.ExitOpened)==0);
        yield return LoadSaved("mid_dialogue");
        CheckNow("mid_dialogue_load_unfinished",!D.Finished && D.Verdict==1 && D.Boss.Defeated && !P.DoorOpen);
        Exit.Interact(PlayerFPSController.Instance.gameObject);
        yield return Until(()=>P.DoorOpen,5,"resume_after_saved_denial");
        CheckNow("saved_denial_not_gate",PhysicallyOpen() && !D.Finished);
        CheckNow("open_save",GameSaveSystem.SaveNow());yield return LoadSaved("open");yield return null;
        CheckNow("open_load_reconstructs",P.DoorOpen && PhysicallyOpen() && !D.Finished && G.CurrentScreen==GameScreen.Playing);
        Exit.Interact(PlayerFPSController.Instance.gameObject);yield return Until(()=>D.Finished,2,"loaded_open_exit");
        CheckNow("open_load_completes",G.CurrentScreen==GameScreen.Victory);

        Prep4(true,1);var leaf=P.RightLeaf;P.RightLeaf=null;Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("missing_leaf_fallback",D.Finished && !P.DoorOpen && (G.StoryBeatsMask&LunNarrative.ExitOpened)==0);P.RightLeaf=leaf;
        Prep4(true,1);P.enabled=false;Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("disabled_presenter_fallback",D.Finished && (G.StoryBeatsMask&LunNarrative.ExitOpened)==0);P.enabled=true;
        Prep4(true,1);var presentation=Exit.ExitPresentation;Exit.ExitPresentation=null;Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("missing_presenter_fallback",D.Finished && (G.StoryBeatsMask&LunNarrative.ExitOpened)==0);Exit.ExitPresentation=presentation;
        Prep4(true,1,LunNarrative.CorporateDenial);P.Director=null;Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("missing_director_ref_recovered",P.Director==D && !D.Finished);yield return Wait(.6f);Exit.Interact(PlayerFPSController.Instance.gameObject);
        CheckNow("recovered_director_exit",D.Finished && PhysicallyOpen());
        Prep4(true,1,LunNarrative.CorporateDenial);float duration=P.OpenDuration;P.OpenDuration=100;
        Exit.Interact(PlayerFPSController.Instance.gameObject);yield return Until(()=>D.Finished,35,"door_watchdog_fallback");
        CheckNow("watchdog_original_completion",G.CurrentScreen==GameScreen.Victory && !P.DoorOpen && (G.StoryBeatsMask&LunNarrative.ExitOpened)==0);P.OpenDuration=duration;

        G.StartNewShift(true);yield return null;yield return Wait(.7f);
        CheckNow("new_game_resets_lun",G && G.CurrentFloor==1 && G.StoryBeatsMask==0,"Real StartNewShift reload; no fixture clear at this step");
        CheckNow("no_unity_errors",report.errors.Count==0,string.Join("\n",report.errors));
    }
}

return LunNarrativeFixture.Launch("D:/Codex/2026-11-30/x20/work/review_repair/lun_narrative_staging/fixture_run_20261203_v3");
