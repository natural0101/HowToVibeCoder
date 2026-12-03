// ROOT ONLY: external QA type, never import into Assets. Keeps frame cap and quality fixed.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;
using Unity.Profiling;
using Newtonsoft.Json;

[DefaultExecutionOrder(32000)]
public sealed class F4WallTransientProfiler : MonoBehaviour
{
    public static F4WallTransientProfiler Instance;
    public string status="NEW",stage="setup",output,error;
    const string Candidate="Assets/Models/ReviewCandidates/f4_wall_cassette_preview.glb";
    const string Original="Assets/Models/Floor4_CAD/f4_wall.glb";
    readonly string[] phases={"ORIGINAL","CLONE_BASELINE","ONE_CANDIDATE","ALL_CANDIDATE","CLONE_BASELINE_REPEAT","ORIGINAL_REPEAT"};
    readonly List<object> samples=new();readonly List<string> errors=new();
    readonly List<GameObject> clones=new();readonly List<Wall> walls=new();
    readonly Dictionary<string,ProfilerRecorder> recorders=new();
    Camera viewCamera;Vector3 oldPosition;Quaternion oldRotation;float oldFov,oldAspect,oldScale;
    int oldCap,oldVSync,oldQuality,phase,view,phaseFrame,sampleCount=48,warmupCount=12;
    double started;bool closed,configured;long sceneFrameStart;
    FrameTiming[] timing=new FrameTiming[1];
    sealed class Wall {public Transform root;public Renderer original,oldClone,newClone;public string transform;public Collider[] colliders;public string[] colliderJson;public Bounds bounds;public bool enabled;}
    static void Require(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static float[] V(Vector3 p)=>new[]{p.x,p.y,p.z};
    static bool SameBounds(Bounds a,Bounds b)=>Vector3.Distance(a.min,b.min)<.0001f && Vector3.Distance(a.max,b.max)<.0001f;
    public static object Launch(string folder) {
        Require(Application.isPlaying && SceneManager.GetActiveScene().name=="Floor4_Security","F4 Play required");
        Require(!Instance,"Profiler already running");
        Require(HowToVibeCoder.Core.GameStateManager.Instance && HowToVibeCoder.Core.GameStateManager.Instance.CurrentScreen==HowToVibeCoder.Core.GameScreen.Playing,"Gameplay screen required");
        Require(!Directory.Exists(folder),"Use a fresh output directory");Directory.CreateDirectory(folder);
        var go=new GameObject("ExternalF4WallProfiler"){hideFlags=HideFlags.DontSave};
        var self=go.AddComponent<F4WallTransientProfiler>();Instance=self;self.output=folder;
        try {self.Setup();self.status="RUNNING";self.Flush();}
        catch(Exception e){self.Finish("FAIL",e.ToString());throw;}
        return new{status=self.status,method="QUIESCENT_RENDERER_AB_FIXED_FRAME_CAP",folder,walls=self.walls.Count,hardTimeoutSeconds=90};
    }
    void Setup() {
        started=Time.realtimeSinceStartupAsDouble;sceneFrameStart=Time.frameCount;
        viewCamera=Camera.main;Require(viewCamera,"No viewCamera");
        oldPosition=viewCamera.transform.position;oldRotation=viewCamera.transform.rotation;oldFov=viewCamera.fieldOfView;oldAspect=viewCamera.aspect;
        oldScale=Time.timeScale;oldCap=Application.targetFrameRate;oldVSync=QualitySettings.vSyncCount;oldQuality=QualitySettings.GetQualityLevel();configured=true;
        Application.logMessageReceived+=Log;
        var roots=UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
            .Where(t=>t.name=="f4_wall" && t.parent && t.parent.name=="Floor4_Architecture").ToArray();
        Require(roots.Length==60,"Expected60 walls");
        Require(roots.Count(t=>Vector3.Distance(t.position,new Vector3(-7,0,14))<.001f)==1,"Exemplar missing/ambiguous");
        var oldPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Original);var newPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(Candidate);
        Require(oldPrefab && newPrefab,"Both original and separate candidate imports required");
        Require(oldPrefab.GetComponentsInChildren<MeshFilter>(true).Single().sharedMesh.triangles.Length/3==1128,"Run profiler BEFORE install: baseline model changed");
        Require(newPrefab.GetComponentsInChildren<MeshFilter>(true).Single().sharedMesh.triangles.Length/3==4104,"Wrong candidate geometry");
        foreach(var root in roots) {
            var renderer=root.GetComponentsInChildren<Renderer>(true).Single();
            Require(renderer.enabled,"Unexpected hidden original wall");
            var w=new Wall{root=root,original=renderer,enabled=renderer.enabled,transform=EditorJsonUtility.ToJson(root),bounds=renderer.bounds,
                colliders=root.GetComponentsInChildren<Collider>(true)};
            w.colliderJson=w.colliders.Select(c=>EditorJsonUtility.ToJson(c)).ToArray();walls.Add(w);
            w.oldClone=Clone(oldPrefab,w,"ORIGINAL_MESH_CLONE");w.newClone=Clone(newPrefab,w,"CANDIDATE_MESH_CLONE");
        }
        StartRecorder("Main Thread",ProfilerCategory.Internal);StartRecorder("Render Thread",ProfilerCategory.Internal);
        foreach(string name in new[]{"Batches Count","Draw Calls Count","SetPass Calls Count","Triangles Count","Vertices Count"})StartRecorder(name,ProfilerCategory.Render);
        // Freeze gameplay only for controlled render comparison; preserve current cap/vsync/quality.
        Time.timeScale=0;ApplyPhase();
    }
    Renderer Clone(GameObject prefab,Wall w,string name) {
        var go=UnityEngine.Object.Instantiate(prefab,w.root.parent,false);clones.Add(go);go.hideFlags=HideFlags.DontSave;go.name="ENV03_"+name;
        go.transform.localPosition=w.root.localPosition;go.transform.localRotation=w.root.localRotation;go.transform.localScale=w.root.localScale;
        foreach(var c in go.GetComponentsInChildren<Collider>(true))UnityEngine.Object.DestroyImmediate(c);
        Require(go.GetComponentsInChildren<MonoBehaviour>(true).Length==0,"Candidate has runtime behaviours");
        var r=go.GetComponentsInChildren<Renderer>(true).Single();r.enabled=false;
        Require(SameBounds(w.bounds,r.bounds),"Clone bounds differ");
        var backing=w.original.sharedMaterials.Single(m=>m && m.name=="SecurityPartitionBacking");
        var mats=r.sharedMaterials;int count=0;
        for(int i=0;i<mats.Length;i++)if(mats[i] && mats[i].name=="Gunmetal anodized"){mats[i]=backing;count++;}
        Require(count==1,"Backing slot ambiguous");r.sharedMaterials=mats;
        r.shadowCastingMode=w.original.shadowCastingMode;r.receiveShadows=w.original.receiveShadows;
        r.renderingLayerMask=w.original.renderingLayerMask;r.gameObject.layer=w.original.gameObject.layer;
        r.lightProbeUsage=w.original.lightProbeUsage;r.reflectionProbeUsage=w.original.reflectionProbeUsage;
        return r;
    }
    void StartRecorder(string name,ProfilerCategory category) {
        var r=ProfilerRecorder.StartNew(category,name,1);recorders[name]=r;
    }
    void Log(string message,string trace,LogType type){if(type==LogType.Error || type==LogType.Exception || type==LogType.Assert)errors.Add(message+"\n"+trace);}
    void ApplyPhase() {
        stage=(view==0?"entry/":"exemplar/")+phases[phase];phaseFrame=0;
        foreach(var w in walls) {
            bool original=phase==0 || phase==5;
            bool candidate=phase==3 || (phase==2 && Vector3.Distance(w.root.position,new Vector3(-7,0,14))<.001f);
            w.original.enabled=original;w.oldClone.enabled=!original&&!candidate;w.newClone.enabled=!original&&candidate;
        }
    }
    void LateUpdate() {
        if(closed || status!="RUNNING")return;
        try {
            if(Time.realtimeSinceStartupAsDouble-started>90)throw new TimeoutException("90s wall profiler watchdog");
            Require(Application.targetFrameRate==oldCap && QualitySettings.vSyncCount==oldVSync && QualitySettings.GetQualityLevel()==oldQuality,"Quality/frame-cap changed during experiment");
            var pos=view==0?new Vector3(0,1.66f,19):new Vector3(-3.2f,1.66f,14);
            var aim=view==0?new Vector3(0,2,5):new Vector3(-7,2.1f,14);
            viewCamera.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(aim-pos,Vector3.up));viewCamera.fieldOfView=view==0?80:70;
            FrameTimingManager.CaptureFrameTimings();uint timings=FrameTimingManager.GetLatestTimings(1,timing);
            phaseFrame++;
            if(phaseFrame>warmupCount) {
                var counters=new Dictionary<string,long?>();foreach(var pair in recorders)counters[pair.Key]=pair.Value.Valid?pair.Value.LastValue:(long?)null;
                var frustum=GeometryUtility.CalculateFrustumPlanes(viewCamera);
                int visible=walls.Count(w=>GeometryUtility.TestPlanesAABB(frustum,w.bounds));
                samples.Add(new{view=view==0?"entry":"exemplar",phase=phases[phase],frame=Time.frameCount,elapsedSeconds=Time.realtimeSinceStartupAsDouble-started,
                    frameIntervalMs=Time.unscaledDeltaTime*1000.0,counters,
                    gpuMs=timings>0 && timing[0].gpuFrameTime>0?(double?)timing[0].gpuFrameTime:null,
                    cpuFrameTimingMs=timings>0 && timing[0].cpuFrameTime>0?(double?)timing[0].cpuFrameTime:null,
                    visibleWallAabbs=visible,resolution=new[]{viewCamera.pixelWidth,viewCamera.pixelHeight},position=V(viewCamera.transform.position)});
            }
            if(phaseFrame>=warmupCount+sampleCount) {
                phase++;if(phase>=phases.Length){phase=0;view++;}
                if(view>=2){Finish(errors.Count==0?"PASS":"FAIL",errors.Count==0?null:"Console errors during profiler");return;}
                ApplyPhase();Flush();
            }
        } catch(Exception e){Finish("FAIL",e.ToString());}
    }
    void Flush()=>File.WriteAllText(Path.Combine(output,"report.json"),JsonConvert.SerializeObject(new{
        status,stage,error,method="QUIESCENT_RENDERER_AB_FIXED_FRAME_CAP",walls=walls.Count,sampleCount,warmupCount,
        originalFrameCap=oldCap,originalVSync=oldVSync,qualityIndex=oldQuality,frameStart=sceneFrameStart,
        staticBatchingCaveat="Candidate comparisons use equal transient clone topology. Original phases expose production/static-batching difference. No release FPS claim.",
        counterUnits="Main Thread/Render Thread: nanoseconds; other recorder values: counts; GPU/frame timing: milliseconds or null if unavailable.",
        errors,samples
    },Formatting.Indented));
    public void Stop()=>Finish("STOPPED","Root stopped profiler");
    void Finish(string next,string reason) {
        if(closed)return;closed=true;error=reason;status=next;
        try {
            foreach(var w in walls)if(w.original)w.original.enabled=w.enabled;
            foreach(var go in clones)if(go)UnityEngine.Object.DestroyImmediate(go);
            if(configured) {
                Time.timeScale=oldScale;
                if(viewCamera){viewCamera.transform.SetPositionAndRotation(oldPosition,oldRotation);viewCamera.fieldOfView=oldFov;viewCamera.aspect=oldAspect;}
                foreach(var w in walls) {
                    Require(w.root && EditorJsonUtility.ToJson(w.root)==w.transform,"Original transform changed");
                    Require(w.original && w.original.enabled==w.enabled && SameBounds(w.original.bounds,w.bounds),"Original renderer/bounds not restored");
                    Require(w.colliders.Select(c=>EditorJsonUtility.ToJson(c)).SequenceEqual(w.colliderJson),"Original collider changed");
                }
            }
        } catch(Exception e){status="FAIL_RESTORE";error=(error??"")+"\n"+e;}
        finally {
            foreach(var r in recorders.Values)r.Dispose();Application.logMessageReceived-=Log;
            Flush();if(Instance==this)Instance=null;
        }
    }
    void OnDisable(){if(!closed)Finish("STOPPED","Profiler disabled");}
    void OnDestroy(){if(!closed)Finish("STOPPED","Profiler destroyed");if(Instance==this)Instance=null;}
}

return F4WallTransientProfiler.Launch("D:/Codex/2026-11-30/x20/work/review_repair/env03_security/safe_wall_package/profile_"+System.DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
