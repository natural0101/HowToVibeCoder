using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.EnvironmentFX;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    public static class PlaythroughValidator
    {
        [Serializable] private class Check
        {
            public int number;
            public string title, status = "NOT_RUN";
            public float atShiftSeconds;
            public List<string> observations = new();
        }

        [Serializable] private class Report
        {
            public string utc, unity, scene, status = "RUNNING", failure;
            public string driver = "Real Windows batch Play Mode, native player loop, 20 Hz. Inputs and UI/interaction commands; named encounter fixtures are listed below.";
            public float stepSeconds = .05f, shiftSeconds, endingSeconds;
            public int frames, passed, contractsPaid, exceptions;
            public List<Check> checks = new();
            public string[] floorEnvironment = Array.Empty<string>();
            public List<string> errors = new(), screenshots = new();
        }

        private static readonly string[] Titles = {
            "Ground hall, technical stairs and north airlock", "Frogs / bug tracker / $15 net", "Bait / belt / carry / Tarot / slot / intake desk",
            "Open office", "Active bounties and purchases", "North security airlock",
            "Panel repair and boss intro", "Live boss fight", "Boss verdict",
            "Independent cabin ending"
        };
        private static Report report;
        private static Check check;
        private static BatchPlayModeLoop loop;
        private static Keyboard keyboard;
        private static Mouse mouse;
        private static GameStateManager G => GameStateManager.Instance;
        private static FloorThreatDirector D => FloorThreatDirector.Instance;
        private static PlayerFPSController P => PlayerFPSController.Instance;
        private static ElevatorBossController B => ElevatorBossController.Instance;
        private static WeaponSystem W => WeaponSystem.Instance;
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath,".."));
        private static T[] All<T>() where T:Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        private static InteractableStation Station(StationKind kind) => All<InteractableStation>().First(s=>s.Kind==kind);
        private static QuarantineGateController[] Gates => All<QuarantineGateController>();
        private static void Save()
        {
            string directory = Path.Combine(Root, "Logs");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "playthrough-report.json"), JsonUtility.ToJson(report, true));
        }
        private static void OnLog(string message,string stack,LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert)
                if (report.errors.Count < 30) report.errors.Add(message+"\\n"+stack);
        }

        public static async void RunFullCampaignSimulation()
        {
            BatchPlayModeLoop.SilenceAudio();
            // Return from -executeMethod before pumping ticks. On the pinned Windows
            // editor this continuation runs in ExecutePendingTasks during batch shutdown.
            await System.Threading.Tasks.Task.Yield();
            if (!Application.isBatchMode || !Environment.GetCommandLineArgs().Contains("-quit") || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Requires GPU-backed -batchmode -quit.");
            check = null;
            report = new Report {utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,scene=Floor1SceneBuilder.ScenePath};
            foreach (string title in Titles) report.checks.Add(new Check{number=report.checks.Count+1,title=title});
            Application.logMessageReceived += OnLog;
            try
            {
                BatchPlayModeLoop.SilenceAudio();
                using var silence = BatchPlayModeLoop.BeginSilentAudioScope();
                Save();
                // Inspect saved floors before the F1 playthrough can move or destroy any props.
                report.floorEnvironment = SceneFixesUtility.ValidateCampaignFloors();
                Save();
                EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                using (loop = new BatchPlayModeLoop())
                {
                    UnityEngine.Random.InitState(1937); // Seed the initial population as well as the shift.
                    loop.Enter();
                    var previousRouting=InputSystem.settings.editorInputBehaviorInPlayMode;
                    InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    var background = InputSystem.settings.backgroundBehavior;
                    InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                    keyboard = InputSystem.AddDevice<Keyboard>();
                    mouse = InputSystem.AddDevice<Mouse>();
                    InputSystem.EnableDevice(keyboard); keyboard.MakeCurrent();
                    InputSystem.EnableDevice(mouse); mouse.MakeCurrent();
                    try
                    {
                        UnityEngine.Random.InitState(1937);
                        Frames(2);
                        G.StartNewShift(true);
                        DestructionProof();
                        UnityEngine.SceneManagement.SceneManager.LoadScene("Floor1_Entropic");
                        Frames(2); G.StartNewShift(true);
                        payouts.Clear(); awards.Clear();
                        G.OnContractPaid += (index,reward)=>payouts.Add(reward);
                        G.OnCashEarned += (amount,reason)=>{ if(reason!=null) awards.Add(amount); };
                        Campaign();
                    }
                    finally
                    {
                        InputSystem.RemoveDevice(keyboard);
                        InputSystem.RemoveDevice(mouse);
                        InputSystem.settings.editorInputBehaviorInPlayMode=previousRouting;
                        InputSystem.settings.backgroundBehavior=background;
                    }
                }
                if (report.errors.Count != 0 || report.passed != Titles.Length || report.checks.Any(step => step.status != "PASS"))
                    throw new InvalidOperationException("Incomplete campaign checks or runtime errors.");
                if (report.screenshots.Distinct().Count() != 7)
                    throw new InvalidOperationException("Incomplete campaign proof set.");
                string proofCopy = Environment.GetEnvironmentVariable("VIBE_PLAYTHROUGH_PROOF_DIR");
                if (!string.IsNullOrEmpty(proofCopy))
                {
                    Directory.CreateDirectory(proofCopy);
                    foreach (string shot in report.screenshots)
                        File.Copy(Path.Combine(Root, shot), Path.Combine(proofCopy, Path.GetFileName(shot)), true);
                }
                report.status="PASS";
            }
            catch(Exception e)
            {
                report.exceptions++;
                report.status="FAIL";
                report.failure=e.ToString();
                if (check!=null && check.status=="RUNNING") check.status="FAIL";
                Debug.LogWarning(report.failure);
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                Save();
                UnityEditor.EditorApplication.Exit(report.status=="PASS"?0:1);
            }
        }

        public static async void CaptureArchitecturalSpawn()
        {
            BatchPlayModeLoop.SilenceAudio();
            await System.Threading.Tasks.Task.Yield();
            AudioListener.volume = 0f;
            report=new Report();
            Application.logMessageReceived+=OnLog;
            try
            {
                EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                using(loop=new BatchPlayModeLoop())
                {
                    loop.Enter();
                    Frames(2);
                    G.StartNewShift(true);
                    if(P.transform.position.y >= -3f) throw new InvalidOperationException("Incorrect ground-hall spawn");
                    Shot("ground_hall_overhaul_01_spawn",P.PlayerCamera.transform.position,new Vector3(-5.9f,-2,.5f));
                    check=new Check { title="Architectural route" };
                    ClimbStairs(false);
                    G.OwnedWeaponsMask|=1<<(int)WeaponType.MicroUzi;
                    W.Equip(WeaponType.MicroUzi);
                    var security=GameObject.Find("tech_section_gate");
                    if(!security) throw new InvalidOperationException("Missing north access plate.");
                    Pose(security.transform.position+new Vector3(.35f,-1.55f,3.12f),security.transform.position);
                    Frames(5);
                    Shot("arch_qc_uzi",P.PlayerCamera.transform.position,security.transform.position,true);
                    var desk=All<Transform>().First(t=>t.name.EndsWith("DualMonitorDesk") && t.Find("memo_pad"));
                    Vector3 surface=desk.TransformPoint(new Vector3(0,.78f,0));
                    Shot("arch_qc_workstation",desk.TransformPoint(new Vector3(-.4f,1.58f,-1.4f)),surface);
                    Debug.Log("[ArchOverhaul] Captured player spawn, walked both stair flights, equipped MicroUzi and inspected dressed workstation.");

                }
                if (report.errors.Count != 0) throw new InvalidOperationException(report.errors[0]);
                UnityEditor.EditorApplication.Exit(0);
            }
            catch(Exception error)
            {
                Debug.LogException(error);
                UnityEditor.EditorApplication.Exit(1);
            }
            finally { Application.logMessageReceived-=OnLog; }
        }

        public static void CaptureBossArmor()
        {
            BatchPlayModeLoop.SilenceAudio();
            report = new Report();
            EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
            bool oldEnabled = UnityEditor.EditorSettings.enterPlayModeOptionsEnabled;
            var oldOptions = UnityEditor.EditorSettings.enterPlayModeOptions;
            UnityEditor.EditorSettings.enterPlayModeOptions = UnityEditor.EnterPlayModeOptions.DisableDomainReload;
            UnityEditor.EditorSettings.enterPlayModeOptionsEnabled = true;
            bool started = false;
            int combatFrame = -1;
            var deadline = DateTime.UtcNow.AddMinutes(4);
            Application.logMessageReceived += OnLog;
            UnityEditor.EditorApplication.update += Tick;
            UnityEditor.EditorApplication.EnterPlaymode();

            void Tick()
            {
                AudioListener.volume = 0f;
                int exitCode = 0;
                try
                {
                    if (report.errors.Count != 0) throw new InvalidOperationException(report.errors[0]);
                    if (DateTime.UtcNow > deadline) throw new TimeoutException("Combat capture timed out");
                    if (!Application.isPlaying || !G || !P || !B) return;
                    if (!started)
                    {
                        started = true;
                        Time.captureDeltaTime = .05f;
                        G.StartNewShift(true);
                        B.TriggerBossSequenceAfterSoldering();
                        Pose(B.transform.position + new Vector3(.4f, .05f, -8.6f), B.transform.position + Vector3.up);
                        return;
                    }
                    if (!B.IsInCombat) return;
                    if (combatFrame < 0)
                    {
                        G.OwnedWeaponsMask |= 1 << (int)WeaponType.MicroUzi;
                        W.Equip(WeaponType.MicroUzi);
                        combatFrame = Time.frameCount;
                    }
                    if (Time.frameCount < combatFrame + 20) return;
                    var skin = B.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (!skin || !skin.sharedMesh)
                        throw new InvalidOperationException("Missing skinned boss");
                    Bounds MeasurePose()
                    {
                        var mesh = skin.sharedMesh;
                        var vertices = mesh.vertices;
                        var weights = mesh.boneWeights;
                        var bind = mesh.bindposes;
                        var joints = skin.bones;
                        var matrices = joints.Select((joint, i) => joint.localToWorldMatrix * bind[i]).ToArray();
                        var bounds = new Bounds(matrices[weights[0].boneIndex0].MultiplyPoint3x4(vertices[0]), Vector3.zero);
                        for (int i = 0; i < vertices.Length; i++)
                            bounds.Encapsulate(matrices[weights[i].boneIndex0].MultiplyPoint3x4(vertices[i]));
                        return bounds;
                    }
                    var current = MeasurePose();
                    var min = current.min;
                    var max = current.max;
                    var bloom = VolumeManager.instance.stack.GetComponent<UnityEngine.Rendering.Universal.Bloom>();
                    var cameraData = P.PlayerCamera.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                    Debug.Log($"Boss camera bloom {bloom.IsActive()} post {cameraData.renderPostProcessing}");
                    var center = (min + max) * .5f;
                    var towards = P.transform.position - center;
                    towards.y = 0;
                    towards.Normalize();
                    float originalFov = P.PlayerCamera.fieldOfView;
                    P.PlayerCamera.fieldOfView = 47f;
                    Shot("boss_v2_pass2_unity_combat",center + towards*4.1f + Vector3.up*.35f,center,true);
                    var chest = center + Vector3.up*(max.y-min.y)*.33f;
                    P.PlayerCamera.fieldOfView = 34f;
                    Shot("boss_v2_pass2_unity_closeup",chest + towards*1.85f + Vector3.up*.08f,chest);
                    P.PlayerCamera.fieldOfView = originalFov;

                    min = MeasurePose().min;
                    Debug.Log($"Boss armor rendered sole {min.y:F6}");
                    if (Mathf.Abs(min.y) >= .0005f || !bloom.IsActive() || !cameraData.renderPostProcessing)
                        throw new InvalidOperationException("Combat ground or bloom check failed");
                }
                catch (Exception e) { Debug.LogException(e); exitCode = 1; }
                if (report.errors.Count != 0) exitCode = 1;
                Application.logMessageReceived -= OnLog;
                UnityEditor.EditorApplication.update -= Tick;
                UnityEditor.EditorSettings.enterPlayModeOptions = oldOptions;
                UnityEditor.EditorSettings.enterPlayModeOptionsEnabled = oldEnabled;
                UnityEditor.EditorApplication.Exit(exitCode);
            }
        }

        public static async void CaptureBossGrips()
        {
            BatchPlayModeLoop.SilenceAudio();
            await System.Threading.Tasks.Task.Yield();
            AudioListener.volume = 0f;
            report = new Report();
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                using (loop = new BatchPlayModeLoop())
                {
                    loop.Enter();
                    Frames(2);
                    LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                    G.StartNewShift(true);
                    B.TriggerBossSequenceAfterSoldering();
                    Pose(B.transform.position + new Vector3(.4f, .05f, -8.6f), B.transform.position + Vector3.up);
                    var weapons = new[] { WeaponType.MicroUzi, WeaponType.CaptureNet, WeaponType.Belt, WeaponType.SolderingIron };
                    for (int i = 0; i < 420 && !B.IsInCombat; i++) Frames(1);
                    if (!B.IsInCombat) throw new InvalidOperationException("Boss did not enter combat.");
                    foreach (var weapon in weapons)
                    {
                        G.OwnedWeaponsMask |= 1 << (int)weapon;
                        W.Equip(weapon);
                        Frames(8);
                        string name = weapon == WeaponType.MicroUzi ? "f1_uzi_grip_fixed_proof" : "f1_grip_" + weapon;
                        Shot(name, P.PlayerCamera.transform.position, B.transform.position + Vector3.up, true);
                    }
                }
                if (report.errors.Count > 0) throw new InvalidOperationException(string.Join("\n", report.errors));
                UnityEditor.EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                UnityEditor.EditorApplication.Exit(1);
            }
            finally { Application.logMessageReceived -= OnLog; }
        }

        static void Begin(int n)
        {
            check=report.checks[n-1];check.status="RUNNING"; Save();
            Debug.Log("[Playthrough] "+n+" "+check.title);
        }
        static void Verify(bool truth,string observation)
        {
            if (!truth) throw new InvalidOperationException(check?.title+": "+observation);
            check.observations.Add(observation);
        }
        static void Pass()
        {
            check.status="PASS"; check.atShiftSeconds=report.shiftSeconds;report.passed++; Save();
        }
        static void Frames(int count)
        {
            for(int i=0;i<count;i++)
            {
                bool playing=G && G.CurrentScreen==GameScreen.Playing;
                loop.Frame();
                if (!Application.isPlaying || Mathf.Abs(Time.captureDeltaTime-.05f)>.0002f || Time.deltaTime>.0502f)
                    throw new InvalidOperationException("Fixed play step lost: "+Time.deltaTime+" screen="+G.CurrentScreen+" scale="+Time.timeScale);
                if(playing) report.shiftSeconds+=Time.deltaTime;
                report.frames++;
                if(report.errors.Count>0) throw new InvalidOperationException(report.errors[0]);
            }
        }
        static void Keypress(Key key)
        {
            InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));Frames(1);
            InputSystem.QueueStateEvent(keyboard,new KeyboardState());Frames(1);
        }
        // The medical clipboard now waits for an explicit input; more frames do not dismiss it.
        static void ResumeFromClipboard()
        {
            if (G.CurrentScreen != GameScreen.Knockout) return;
            Keypress(Key.Space);
            if (G.CurrentScreen != GameScreen.Playing || P.Health <= 0f)
                throw new InvalidOperationException("Space did not resume the shift after a knockout.");
            if (G.MetVeronika && Vector3.Distance(P.transform.position, PlayerFPSController.ReceptionRecovery) > .6f)
                throw new InvalidOperationException("The HR checkpoint returned a signed-in visitor to the wrong floor.");
        }

        // A medical clipboard pauses the economy; measure working time, not menu frames.
        static void WorkFrames(int count)
        {
            for(int frame=0;frame<count;frame++)
            {
                ResumeFromClipboard();
                if(G.CurrentScreen!=GameScreen.Playing) throw new InvalidOperationException("Unexpected screen during shift: "+G.CurrentScreen);
                Frames(1);
            }
        }
        static void Click(string name)
        {
            var btn=All<Button>().Single(b=>b.name==name && b.isActiveAndEnabled);
            if(!btn.interactable) throw new InvalidOperationException("Inactive button: "+name);
            btn.onClick.Invoke();
        }

        // A deterministic encounter driver places the player at an interaction approach;
        // the actual first-person ray, collider, range check and keyboard action must succeed.
        static void Approach(Component target, float range=2.0f, Vector3? from=null)
        {
            var box=target.GetComponent<Collider>() ?? target.GetComponentInChildren<Collider>();
            var point=box.bounds.center;
            Vector3 direction=from ?? Vector3.back;
            string blockers="";
            foreach(float distance in new[]{range,1.1f,.65f})
            foreach(var offset in new[]{direction,Vector3.forward,Vector3.right,Vector3.left,Vector3.back,
                      new Vector3(-1,0,-1).normalized,new Vector3(1,0,1).normalized})
            {
                Vector3 pos=point+offset*distance;
                pos.y=.06f;
                Pose(pos,point);
                if(P.WorldRay(new Ray(P.PlayerCamera.transform.position,P.PlayerCamera.transform.forward),P.InteractDistance,out var hit) && (hit.transform==target.transform || hit.transform.IsChildOf(target.transform))) return;
                if(hit.collider) blockers+=hit.collider.name+" ";
            }
            throw new InvalidOperationException("No unobstructed approach to "+target.name+" at "+point+" blocked by "+blockers);
        }

        static void Pose(Vector3 foot,Vector3 focus)
        {
            var cc=P.GetComponent<CharacterController>();
            cc.enabled=false;P.transform.position=foot;cc.enabled=true;
            Aim(focus);
            Physics.SyncTransforms();
        }
        static void Aim(Vector3 focus)
        {
            Vector3 dir=focus-P.PlayerCamera.transform.position;
            P.transform.rotation=Quaternion.LookRotation(new Vector3(dir.x,0,dir.z));
            P.PlayerCamera.transform.localRotation=Quaternion.identity;
            float pitch=-Mathf.Atan2(dir.y,new Vector2(dir.x,dir.z).magnitude)*Mathf.Rad2Deg;
            typeof(PlayerFPSController).GetField("_pitch",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(P,pitch);
            P.CameraPivot.localRotation=Quaternion.Euler(pitch,0,0);
            P.PlayerCamera.transform.LookAt(focus);
            Physics.SyncTransforms();
        }
        static void ClimbStairs(bool proof)
        {
            var controller=P.GetComponent<CharacterController>();
            foreach(var point in new[]{new Vector2(-5.9f,-.15f),new Vector2(-5.9f,4.25f),new Vector2(-4.1f,4.25f),new Vector2(-4.1f,1.47f),new Vector2(-2.65f,1.47f)})
            {
                for(int i=0;i<100;i++)
                {
                    var delta=new Vector3(point.x-P.transform.position.x,0,point.y-P.transform.position.z);
                    if(delta.magnitude<.1f) break;
                    controller.Move(Vector3.ClampMagnitude(delta,P.WalkSpeed*.05f)); Frames(1);
                }
                Verify(Vector2.Distance(point,new Vector2(P.transform.position.x,P.transform.position.z))<.12f,"Stair waypoint "+point+" reached at "+P.transform.position);
                if(proof && point==new Vector2(-5.9f,4.25f)) Shot("pt_stair_landing",P.PlayerCamera.transform.position,new Vector3(-4.1f,.7f,.35f));
            }
            Verify(P.transform.position.y>-.35f,"Reached office floor by stairs");
        }
        static void WalkTo(Component target,float reach=2.82f,List<Vector3> rejected=null)
        {
            if(P.transform.position.y < -2.8f) ClimbStairs(false);
            Follow(target,FloorRoutePilot.Plan(target,reach,rejected),reach);
        }

        static void Follow(Component target,List<Vector3> path,float reach)
        {
            var controller=P.GetComponent<CharacterController>();
            for (int i=1;i<path.Count;i++)
            {
                if(!target || G.CurrentScreen!=GameScreen.Playing) return;
                if(target is VibeCoderNPC && i>1 && Vector3.Distance(path[path.Count-1],target.transform.position)>reach+1.7f) break;
                for(int attempt=0;attempt<12;attempt++)
                {
                    if(!target || G.CurrentScreen!=GameScreen.Playing) return;
                    if(P.Health<62 && G.CoffeeCharges>0) Keypress(Key.H);
                    Vector3 delta=path[i]-P.transform.position;delta.y=0;
                    if(delta.magnitude<.12f) break;
                    float pace=P.WalkSpeed * (G.CarriedCoder ? .76f : 1f) * (P.DamageSlowed ? .52f : 1f);
                    controller.Move(Vector3.ClampMagnitude(delta,pace*.05f));Frames(1);
                }
            }
            Physics.SyncTransforms();
        }
        static bool Use(Component obj)
        {
            bool delivery = obj is VeronikaBoothController && G.CarriedCoder;
            var rejected=new List<Vector3>();
            for(int tryAim=0;tryAim<12;tryAim++)
            {
                WalkTo(obj,2.82f,rejected);
                Frames(2);
                if (G.CurrentScreen == GameScreen.Knockout)
                {
                    ResumeFromClipboard();
                    // A knockout drops the recruit. E at the empty-handed
                    // checkpoint would now open the store instead of paying HR.
                    if (delivery && !G.CarriedCoder) return false;
                    rejected.Clear();
                    continue;
                }
                Aim((obj.GetComponent<Collider>() ?? obj.GetComponentInChildren<Collider>()).bounds.center);
                Frames(1);
                if (delivery && !G.CarriedCoder) return false;
                if (!ReferenceEquals(P.CurrentInteractable,obj))
                {
                    rejected.Add(P.transform.position);
                    continue;
                }
                bool catchingFrog = obj is BugFrogNPC;
                int pocketBefore = G.PocketFrogCount;
                Keypress(Key.E);
                // A moving frog can leave the ray between aiming and the input frame.
                // Verify the pickup itself; never count a click on the shop behind it.
                if (catchingFrog && G.PocketFrogCount <= pocketBefore)
                {
                    if (G.CurrentScreen == GameScreen.Shop) Keypress(Key.Escape);
                    rejected.Clear();
                    continue;
                }
                if (obj is VeronikaBoothController && !G.MetVeronika)
                    throw new InvalidOperationException($"Reception: target={P.CurrentPromptText}, screen={G.CurrentScreen}, keyDevice={keyboard.enabled}, camera={P.PlayerCamera.transform.position} at {P.PlayerCamera.transform.forward}");
                return true;
            }
            throw new InvalidOperationException("E target unavailable: "+obj.name+" actual="+P.CurrentPromptText+" screen="+G.CurrentScreen+" can="+((IInteractable)obj).CanInteract()+" carried="+G.CarriedCoder+" from="+P.PlayerCamera.transform.position+" dir="+P.PlayerCamera.transform.forward+" target="+obj.transform.position);
        }
        static void Hit(VibeCoderNPC npc)
        {
            ResumeFromClipboard();
            if(P.Health<65 && G.CoffeeCharges>0) Keypress(Key.H);
            if (W.EquippedWeapon!=WeaponType.Belt) Keypress(Key.Digit2);
            WalkTo(npc);
            // A route ends at the old position. Closing the remaining gap at a
            // walk never catches a runner. Track only a visible, fleeing hire
            // with actual sprint input so stamina, obstacles and slows apply.
            var bounds = npc.GetComponent<Collider>();
            bool sprinting = false;
            for (int tick = 0; tick < 40 && G.CurrentScreen == GameScreen.Playing &&
                npc.State == CoderAIState.Fleeing; tick++)
            {
                Vector3 to = bounds.bounds.center - P.PlayerCamera.transform.position;
                if (to.sqrMagnitude < 1.65f * 1.65f ||
                    !P.WorldRay(new Ray(P.PlayerCamera.transform.position, to.normalized), 6f, out var seen) ||
                    !seen.transform.IsChildOf(npc.transform)) break;
                Aim(bounds.bounds.center);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W, Key.LeftShift));
                Frames(1);
                sprinting = true;
            }
            if (sprinting)
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                Frames(1);
            }
            if (G.CurrentScreen != GameScreen.Playing || npc.State == CoderAIState.Subdued) return;
            Aim(bounds.bounds.center);
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            Frames(1);
            InputSystem.QueueStateEvent(mouse,new MouseState());
            Frames(10);
        }
        static VibeCoderNPC Recruit(bool lured)
        {
            // Just leaving the bait running beside the desk cannot spawn staff.
            // A portable bait can be at reception itself. Use actual world distance.
            for (int attempt=0;attempt<50;attempt++)
            {
                ResumeFromClipboard();
                var candidates=All<VibeCoderNPC>().Where(n=>!n.IsGuru && !n.IsEnforcer && n.State!=CoderAIState.SeatedAtDesk &&
                    (!lured || n.State==CoderAIState.LuredAtBait)).OrderBy(n=>(n.transform.position-P.transform.position).sqrMagnitude);
                foreach(var npc in candidates)
                {
                    try { FloorRoutePilot.Plan(npc);return npc; }
                    catch(InvalidOperationException) { /* A moving recruit may be behind another door. */ }
                }
                // Bait can expire during the retreat or before the next 6.5s wave.
                // Only renew if the search for an existing candidate came up empty.
                if (!G.FreeWifiBaitActive) RefreshFieldBait();
                if (G.FreeWifiBaitActive && VibeCoderManager.RetreatRemaining(P.transform.position, G.ActiveBaitPosition) > 0f)
                    Follow(P,FloorRoutePilot.Retreat(G.ActiveBaitPosition),0f);
                Frames(10);
            }
            throw new InvalidOperationException($"No reachable recruit from {P.transform.position} near bait {G.ActiveBaitPosition} timer={G.FreeWifiBaitTimer} screen={G.CurrentScreen}: " +
                string.Join(", ", All<VibeCoderNPC>().Select(n=>$"{n.name} {n.State} {n.transform.position}")));
        }

        // Use the portable bait in the field. Walking back to the same laptop
        // through a queue of recruits every six swings was not a human route.
        static void RefreshFieldBait()
        {
            ResumeFromClipboard();
            if (G.BaitStock > 0)
            {
                var stock = G.BaitStock;
                Keypress(Key.G);
                if (G.BaitStock < stock && G.FreeWifiBaitActive) return;
            }
            Use(Station(StationKind.MacBookBaitDesk));
        }

        static VibeCoderNPC Capture(VibeCoderNPC npc)
        {
            W.Equip(WeaponType.Belt);
            for(int i=0;i<20 && npc.State!=CoderAIState.Subdued;i++)
            {
                if (i>0 && i%6==0 && G.FreeWifiBaitTimer < 8f) RefreshFieldBait();
                Hit(npc);
            }
            if(npc.State!=CoderAIState.Subdued) throw new InvalidOperationException("Belt did not subdue "+npc.name+": "+npc.State+" HP "+npc.Health+" ego "+npc.Ego+" distance "+Vector3.Distance(P.transform.position,npc.transform.position)+" screen "+G.CurrentScreen);
            // A belt cone can subdue a group at the bait. Collect an exposed member
            // rather than attempting to click through the recruit standing in front.
            foreach(var candidate in All<VibeCoderNPC>().Where(n=>n.State==CoderAIState.Subdued).OrderBy(n=>n==npc?0:1))
            {
                try { FloorRoutePilot.Plan(candidate); }
                catch(InvalidOperationException) { continue; }
                for(int attempt=0;attempt<3 && !G.CarriedCoder;attempt++) Use(candidate);
                if(G.CarriedCoder==candidate){npc=candidate;break;}
            }
            Verify(G.CarriedCoder==npc,"NDA carry: "+npc.Species.NameRu+" state="+npc.State+" selected="+P.CurrentPromptText);
            return npc;
        }
        static void CloseSlot()
        {
            if(!G.Slot.Active) return;
            Frames(80);Keypress(Key.Enter);
            if(G.CurrentScreen!=GameScreen.Playing) throw new InvalidOperationException("777 did not return to play.");
        }
        static void Buy(int item)
        {
            for(int attempt=0;attempt<4 && G.CurrentScreen!=GameScreen.Shop;attempt++)
            {
                ResumeFromClipboard();
                Use(VeronikaBoothController.Instance);
            }
            Verify(G.CurrentScreen==GameScreen.Shop,"Arsenal opened for item "+item);
            Click("CatalogItem_"+item);Click("Purchase");Keypress(Key.Escape);
        }
        static void Contract(int index)
        {
            Use(Station(StationKind.ContractBoard));Click("Contract_"+index);
            if(G.ActiveContractIndex!=index && (G.CompletedMask & (1<<index))==0)
                throw new InvalidOperationException("Board did not accept "+index);
        }
        static void Shot(string name,Vector3 eye, Vector3 look, bool includeHud=false) =>
            report.screenshots.Add(CaptureFrame(name, eye, look, includeHud));

        internal static string CaptureFrame(string name, Vector3 eye, Vector3 look, bool includeHud)
        {
            var cam=P.PlayerCamera;
            var tr=cam.transform; Vector3 position=tr.position; Quaternion rotation=tr.rotation;
            var old=RenderTexture.active;var oldTarget=cam.targetTexture;
            var format = name.StartsWith("boss_v2_pass2_", StringComparison.Ordinal) ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
            var rt=RenderTexture.GetTemporary(1920,1080,24,format);
            var pixels=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            Canvas canvas=GameUIManager.Instance.GetComponentInChildren<Canvas>();
            var mode=canvas.renderMode;
            var canvasCamera=canvas.worldCamera;
            var distance=canvas.planeDistance;
            var scaler=canvas.GetComponent<CanvasScaler>();
            float scale=canvas.scaleFactor;
            try
            {
                tr.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
                cam.targetTexture=rt;
                if(includeHud)
                {
                    scaler.enabled=false;
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera=cam;
                    canvas.planeDistance=cam.nearClipPlane+.01f;
                    canvas.scaleFactor=rt.width/scaler.referenceResolution.x;
                    // The offscreen canvas uses a different pixels-per-unit ratio from Game View.
                    // Update calls do not run between the resize and the synchronous render.
                    Canvas.ForceUpdateCanvases();
                    GameUIManager.Instance.RefreshHudMessages(P.CurrentPromptText);
                    Canvas.ForceUpdateCanvases();
                }
                cam.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,1920,1080),0,0);pixels.Apply();
                string captureRoot = Environment.GetEnvironmentVariable("VIBE_QA_CAPTURE_DIR")
                    ?? Path.Combine(Path.GetTempPath(), "teamon-codex-artifacts", "vibecoder-floor1");
                string path=Path.Combine(captureRoot,name+".png");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(Root,path)));
                File.WriteAllBytes(Path.Combine(Root,path),pixels.EncodeToPNG()); return path;
            }
            finally
            {
                tr.SetPositionAndRotation(position,rotation);cam.targetTexture=oldTarget;
                if(includeHud)
                {
                    canvas.worldCamera=canvasCamera;
                    canvas.renderMode=mode;
                    canvas.planeDistance=distance;
                    scaler.enabled=true;
                    canvas.scaleFactor=scale;
                    Canvas.ForceUpdateCanvases();
                    GameUIManager.Instance.RefreshHudMessages(P.CurrentPromptText);
                    Canvas.ForceUpdateCanvases();
                }
                RenderTexture.active=old;RenderTexture.ReleaseTemporary(rt);Object.Destroy(pixels);
            }
        }

        static void FireFrame()
        {
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left));
            Frames(1);
            InputSystem.QueueStateEvent(mouse,new MouseState());
            Frames(1);
        }
        static void AttackUntil(Component target,WeaponType weapon,Func<bool> ended,Action beforeShot=null)
        {
            W.Equip(weapon);
            for(int shot=0;shot<(target is ElevatorBossController ? 1200 : 240) && !ended();shot++)
            {
                if(G.CurrentScreen==GameScreen.Knockout) throw new InvalidOperationException("Knocked out fighting "+weapon);
                if(P.Health<64 && G.CoffeeCharges>0) Keypress(Key.H);
                var col=target.GetComponent<Collider>();
                var focus=col.bounds.center;
                float range=weapon==WeaponType.SolderingIron ? 3.2f : 27;
                var ray=new Ray(P.PlayerCamera.transform.position,focus-P.PlayerCamera.transform.position);
                var triggers=weapon==WeaponType.SolderingIron ? QueryTriggerInteraction.Collide : QueryTriggerInteraction.Ignore;
                if(!P.WorldRay(ray,range,out var h,triggers) || !h.transform.IsChildOf(target.transform))
                    WalkTo(target,range);
                if(ended()) break;
                Aim(col.bounds.center);beforeShot?.Invoke();FireFrame();
                if(!ended() && weapon!=WeaponType.MicroUzi) Frames(9);
            }
            if(!ended()) throw new InvalidOperationException("Weapon did not finish "+target.name+" with "+weapon);
        }

        static void Campaign()
        {
            Begin(1);
            Verify(P.transform.position.y < -3f && G.ArrivalStage == GameStateManager.Arrival.Lobby &&
                !G.TriedLobbyLift && !G.MetVeronika, "Fresh visitor in the ground hall");
            Shot("pt_ground_hall",P.PlayerCamera.transform.position,new Vector3(-5.9f,-2,.5f));
            ClimbStairs(true);
            Verify(VibeCoderManager.OverStairwell(new Vector3(-5.62f,.01f,3.86f)) &&
                !VibeCoderManager.OverStairwell(P.transform.position), "Office navigation excludes the unsupported flight but accepts the exit");
            Verify(G.ArrivalStage == GameStateManager.Arrival.Reception && !G.TriedLobbyLift,
                "The stairs lead to HR without requiring or inventing a failed lift call");
            var gates = Gates;
            Verify(!G.WestUnlocked && !G.EastUnlocked && !G.NorthUnlocked, "All three interlocks start locked");
            foreach (QuarantineZone zone in Enum.GetValues(typeof(QuarantineZone)))
                Verify(gates.Count(gate => gate.Zone == zone) == 1, "One interlock for " + zone);
            foreach (var gate in gates)
            {
                Verify(!gate.IsOpen && gate.Leaves != null && gate.Leaves.Length > 0, gate.Zone + ": closed gate with leaves");
                Verify(gate.Leaves.All(leaf => leaf && leaf.gameObject.activeInHierarchy &&
                    leaf.TryGetComponent<Collider>(out var solid) && solid.enabled && !solid.isTrigger),
                    gate.Zone + ": all leaves physically block passage");
            }
            Verify(All<InteractableStation>().Count(s=>s.Kind==StationKind.NorthElevatorPanel)==1,"No southern repair bypass");
            foreach (var locked in new[]{Station(StationKind.NorthElevatorPanel)})
            {
                bool reachable=true;
                try { FloorRoutePilot.Plan(locked); }
                catch(InvalidOperationException ex) when(ex.Message.StartsWith("No physical walking route")) { reachable=false; }
                Verify(!reachable,"No walkable approach to locked "+locked.name);
            }
            Pass();

            Begin(2);
            var booth = VeronikaBoothController.Instance;
            Use(booth);
            Verify(G.MetVeronika && G.ArrivalStage == GameStateManager.Arrival.Finished &&
                G.Onboarding == OnboardingStep.CatchFrogs && !G.TriedLobbyLift, "First meeting after direct ascent");
            Shot("pt_reception",P.PlayerCamera.transform.position,booth.transform.position+Vector3.up);
            string next = LocalizationDB.T("[E] Дальше", "[E] Next", "[E] 继续");
            for (int line = 1; line <= 4; line++)
            {
                Verify(ReferenceEquals(P.CurrentInteractable, booth) && booth.GetPromptText() == next,
                    "Advance the reception briefing by E: " + line);
                Keypress(Key.E);
            }
            // The counter yields to the demonstration until the player looks away.
            Verify(G.CurrentScreen == GameScreen.Playing && ReferenceEquals(P.CurrentInteractable, booth) &&
                string.IsNullOrEmpty(booth.GetPromptText()), "Last answer leaves the catch unobstructed");
            Keypress(Key.E);
            Verify(G.CurrentScreen == GameScreen.Playing && G.PocketFrogCount == 0 &&
                string.IsNullOrEmpty(booth.GetPromptText()), "Double tap at reception cannot open the shop");
            // Match the live counter prompt, not FindObjectsByType's arbitrary first actor.
            string catchPrompt = LocalizationDB.T("[E] Поймать жабыча", "[E] Catch bug-frog", "[E] 抓住漏洞蛙");
            var demo = All<BugFrogNPC>().SingleOrDefault(frog => frog.GetPromptText() == catchPrompt);
            Verify(demo && demo.DollarValue == 1, "One visible $1 demonstration frog on the counter");
            Use(demo);
            Verify(G.PocketFrogCount == 1 && G.PocketFrogPayout == 1 && G.Onboarding == OnboardingStep.DepositFrogs,
                "E on the shelf catches the frog without reopening the shop");
            Verify(booth.GetPromptText() ==
                LocalizationDB.T("[E] Магазин Вероники", "[E] Veronika’s shop", "[E] 维罗妮卡的商店"),
                "The shop prompt returns after targeting the counter frog");
            Until(()=>All<BugFrogNPC>().Length + G.PocketFrogCount >= 3,600,"frog spawn");
            for(int attempt=0;attempt<20 && G.PocketFrogCount<3;attempt++)
            {
                var frogsOnFloor=All<BugFrogNPC>();
                if(frogsOnFloor.Length>0) Use(frogsOnFloor[0]); else Frames(20);
            }
            Verify(G.PocketFrogCount==3,"Three live frogs caught by E");
            var terminal=Station(StationKind.BugTerminal);
            int beforeFrogs = G.Cash;
            Use(terminal); int frogs=G.Cash;
            Verify(frogs==beforeFrogs+3 && G.PocketFrogCount==0,"Exactly $3 for three frogs");
            int grants = G.MicroGrantsIssued;
            Buy(0);
            Verify(G.MicroGrantsIssued == grants + 1 && G.HasWeapon(WeaponType.CaptureNet) &&
                G.Cash==frogs+EconomyProgressionConfig.MicroGrantFloor1Amount-15,"Separate HR grant and $15 net debit");
            Use(terminal);Pass();

            Begin(3);
            var westGate = gates.Single(gate => gate.Zone == QuarantineZone.West);
            Until(() => westGate && westGate.IsOpen, 80, "west gate open");
            Use(Station(StationKind.MacBookBaitDesk));Frames(3);
            var first=Recruit(true);
            first=Capture(first);bool roll=first.IsShiny;int before=G.Cash;Use(VeronikaBoothController.Instance);
            Verify(G.TotalCodersSoldToHr==1 && G.Cash>before && G.LastTarotVerdict.Length>0 && G.Slot.Active==roll,"HR bounty, "+G.LastTarotVerdict);
            CloseSlot();
            var second=Recruit(false);
            second=Capture(second);
            var desk=GameObject.Find("GalleyDesk_0").GetComponent<InteractableStation>();
            Use(desk);Verify(desk.IsOccupied && second.State==CoderAIState.SeatedAtDesk && G.SeatedCodersCount==1,"Accessible intake desk occupied");
            Pass();

            Begin(4);
            Verify(G.CashMultiplier>=1.1f,"Open office staffed");
            var office=GameObject.Find("GalleyDesk_0").GetComponent<InteractableStation>();
            WalkTo(office);
            Shot("pt_openspace",P.PlayerCamera.transform.position,GameObject.Find("GalleyDesk_3").transform.position+Vector3.up);
            Pass(); Begin(5); Contract(2);
            int loadoutCost = G.GetEffectivePrice(GameStateManager.WeaponCatalog[2]) +
                G.GetEffectivePrice(GameStateManager.WeaponCatalog[3]) + (G.HasElevatorKeycard ? 0 : G.CurrentKeycardPrice);
            for(int trip=0;trip<60 && G.Cash<loadoutCost;trip++)
            {
                ResumeFromClipboard();
                W.Equip(WeaponType.CaptureNet);
                for(int i=0;i<3 && G.PocketFrogCount<3 && BugFrogManager.Instance.UncaughtOnFloor>0;i++)
                {
                    bool caught=false;
                    foreach(var frog in All<BugFrogNPC>().Where(f=>f.CanInteract()).OrderBy(f=>(f.transform.position-P.transform.position).sqrMagnitude))
                    {
                        try {Use(frog);caught=true;break;}
                        catch(InvalidOperationException ex) when(ex.Message.StartsWith("No physical walking route") || ex.Message.StartsWith("E target unavailable")) {}
                    }
                    if(!caught) Frames(40);
                }
                if(G.PocketFrogCount>0) Use(terminal);
                else
                {
                    // The initial ten catches are finite and worth only $10.
                    // Continue earning through the repeatable HR loop.
                    Capture(Recruit(false));
                    if (!Use(VeronikaBoothController.Instance)) continue;
                    CloseSlot();
                }
            }
            Verify(G.Cash >= loadoutCost, "Earned loadout and pass: $" + loadoutCost);
            Verify(!All<VibeCoderNPC>().Any(n=>n.State != CoderAIState.Carried && !n.IsThrown &&
                VibeCoderManager.OverStairwell(n.transform.position)), "No grounded office NPC hung above the stairs");
            Buy(2);Buy(3);if(!G.HasElevatorKeycard) Buy(GameStateManager.WeaponCatalog.Length);
            Verify(G.NorthUnlocked && G.HasWeapon(WeaponType.MicroUzi),"Loadout and access");
            Pass(); Begin(6); Frames(20);
            Verify(Gates.Single(g => g.Zone == QuarantineZone.North).IsOpen,"Northern airlock open");
            Use(Station(StationKind.CoffeeMachine));
            Use(Station(StationKind.NorthElevatorPanel));
            Verify(G.CurrentScreen==GameScreen.SolderingMinigame,"Reached panel"); Pass(); Begin(7);
            SolderPanel(); Verify(G.ElevatorRepaired,"Panel repaired");
            Until(()=>B.IsInCombat,420,"boss intro");Verify(B.IsInCombat && B.Phase==1,"Boss entered arena");
            Shot("pt_04_boss_combat",P.PlayerCamera.transform.position,B.transform.position+Vector3.up,true);
            Pass();Begin(8);
            var started=Time.time;
            Fight(false);
            Verify(B.State==ElevatorBossState.Dying || B.IsDefeated,"Boss defeated by live fire; HP "+B.Hp+", player "+P.Health+", combat "+(Time.time-started)+" s");
            Pass(); Begin(9);
            Until(()=>B.IsDefeated,100,"meltdown");
            Verify(B.IsDefeated && G.CurrentScreen==GameScreen.EscapeDossier,"Elevator verdict available");
            Shot("pt_escape",P.PlayerCamera.transform.position,P.PlayerCamera.transform.position+P.PlayerCamera.transform.forward,true);
            Click("DossierOpt1"); Verify(G.IsFloor2Unlocked,"Verdict unlocked Floor 2"); Pass();
            Begin(10); AlternateFromEarnedBranch(); Pass();
            report.endingSeconds=report.shiftSeconds;
        }

        static void Fight(bool escape)
        {

            var controller=P.GetComponent<CharacterController>();
            WalkTo(Station(StationKind.NorthElevatorCabinEscape));
            float dodgeUntil=0, dodgeX=0, previousBossY=B.transform.position.y;
            for(int frame=0;frame<6000 && B.IsInCombat && (!escape || !B.AtEscapeThreshold);frame++)
            {
                if(P.Health<65 && G.CoffeeCharges>0) Keypress(Key.H);
                var warning=GameObject.Find("Missile lock");
                if(warning && warning.TryGetComponent<LineRenderer>(out var line))
                {
                    dodgeX=line.GetPosition(1).x>0 ? -2.95f : 2.95f;
                    dodgeUntil=Time.time+.45f;
                }
                float goalX=Time.time<dodgeUntil ? dodgeX : 2.6f*Mathf.Sin(Time.time*2);
                Vector3 waypoint=new Vector3(goalX,P.transform.position.y,-6.3f);
                controller.Move(Vector3.ClampMagnitude(waypoint-P.transform.position,P.SprintSpeed*.05f));
                if(frame%80==0) Debug.Log($"Fight {frame}: {P.Health} HP, boss {B.Hp}/{B.ShieldHp}, player {P.transform.position}, boss {B.transform.position}, rounds {W.UziAmmo}");
                var target=B.GetComponent<Collider>().bounds.center;
                var eye=P.PlayerCamera.transform.position;
                if(frame%30==0 && (!P.WorldRay(new Ray(eye,target-eye),45,out var sight,QueryTriggerInteraction.Ignore) || !sight.transform.IsChildOf(B.transform))) WalkTo(B,20);
                float bossY=B.transform.position.y;
                if(bossY>.4f && bossY<previousBossY && P.IsGrounded) Keypress(Key.Space);
                previousBossY=bossY;
                if(W.EquippedWeapon!=WeaponType.MicroUzi) W.Equip(WeaponType.MicroUzi);
                var drone=All<BossHunterDrone>().FirstOrDefault();
                var rogue=All<VibeCoderNPC>().FirstOrDefault(n=>n.State==CoderAIState.Combat && P.WorldRay(new Ray(eye,n.GetComponent<Collider>().bounds.center-eye),40,out var visible,QueryTriggerInteraction.Ignore) && visible.transform.IsChildOf(n.transform));
                Aim(drone?drone.transform.position:rogue?rogue.GetComponent<Collider>().bounds.center:target);
                InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Left,true));
                Frames(1);
            }
            InputSystem.QueueStateEvent(mouse,new MouseState());
        }

        static void SolderPanel()
        {
            foreach(var key in new[]{Key.Digit1,Key.Digit2,Key.Digit3,Key.Digit4})
            {
                Keypress(key);
                Frames(12);
            }
            Until(()=>G.ElevatorRepaired,50,"panel completion");
        }

        static void DestructionProof()
        {
            var monitors = All<DestructibleOfficeProp>().Where(prop => prop.name.Contains("monitor")).ToArray();
            var panes = (from panel in All<BreakableGlassPanel>()
                         where panel.Intact && panel.Intact.activeInHierarchy
                         from pane in panel.GetComponentsInChildren<BoxCollider>()
                         where pane.enabled && !pane.isTrigger &&
                             (pane.transform == panel.transform || pane.transform.IsChildOf(panel.Intact.transform))
                         select (panel, pane)).ToArray();
            var pair = (from monitor in monitors from glass in panes
                        let point = glass.pane.ClosestPoint(monitor.transform.position)
                        orderby (point - monitor.transform.position).sqrMagnitude
                        select (monitor, glass.panel, glass.pane, point)).FirstOrDefault();
            if (!pair.monitor)
                throw new InvalidOperationException("F1 destruction proof needs a monitor and an intact, solid glass pane.");

            var focus = (pair.point + pair.monitor.transform.position) * .5f;
            DestructibleOfficeProp.Blast(focus, 5.2f);
            Frames(6);
            if (!pair.monitor.TryGetComponent<Rigidbody>(out var body) || body.isKinematic)
                throw new InvalidOperationException($"F1: {pair.monitor.name} did not detach under the blast.");
            if (pair.panel.Intact.activeInHierarchy || (pair.pane.enabled && pair.pane.gameObject.activeInHierarchy))
                throw new InvalidOperationException($"F1: {pair.panel.name} still shows intact glass or blocks the opening after shattering.");
            Shot("f1_destruction_physics_proof", focus + new Vector3(2.1f, 1.5f, -2.4f), focus);
        }

        static readonly List<int> payouts=new();
        static readonly List<int> awards=new();

        static void Until(Func<bool> predicate,int maxFrames,string eventName)
        {
            for(int i=0;i<maxFrames && !predicate();i++) Frames(1);
            if(!predicate()) throw new InvalidOperationException("Timed out: "+eventName);
        }

        static void ExtraContracts(VibeCoderNPC worker)
        {
            Use(Station(StationKind.CoffeeMachine));
            for(int frame=0;G.SecurityLevel>=45 && frame<3000;frame++)
            {
                if(D.RaidCount>0) Keypress(Key.P);
                if(P.Health<65) Use(Station(StationKind.CoffeeMachine));
                ServiceLine();
                if(worker.IsSlacking) Hit(worker);
                Frames(1);
            }
            Contract(1);
            check.observations.Add($"Quiet contract accepted: {report.shiftSeconds:F1}s, heat {G.SecurityLevel}");
            // Use a real rare recruit from the rotating unlocked population.
            while(G.ActiveContractIndex==1)
            {
                var npc=All<VibeCoderNPC>().Where(n=>!n.IsEnforcer && !n.IsGuru && n.State!=CoderAIState.SeatedAtDesk)
                    .OrderByDescending(n=>n.Species.Rarity).FirstOrDefault();
                if(!npc){Frames(30);continue;}
                npc=Capture(npc);
                if(npc.Species.Rarity!=VibeCoderRarity.Common)
                    Use(All<InteractableStation>().First(s=>s.Kind==StationKind.GalleyWorkstation && !s.IsOccupied));
                else {Use(VeronikaBoothController.Instance);CloseSlot();}
            }
            Verify(payouts.Contains(980),"Quiet rare hire: $980");
            Contract(0);
            Verify(payouts.Contains(650),"Two desks and $450 held: $650, once");
            Use(Station(StationKind.CoffeeMachine));
            Contract(3);int waves=0;
            WalkTo(GameObject.Find("GalleyDesk_0").GetComponent<InteractableStation>());
            for(int i=0;i<950 && G.ActiveContractIndex==3;i++)
            {
                waves=Mathf.Max(waves,D.DefenseWaves);
                if(P.Health<68 && G.CoffeeCharges>0) Keypress(Key.H);
                if(P.Health<60 && G.CoffeeCharges==0)
                {
                    Use(Station(StationKind.CoffeeMachine));
                    WalkTo(GameObject.Find("GalleyDesk_0").GetComponent<InteractableStation>());
                }
                if(D.RaidCount>0) Keypress(Key.P);
                Frames(1);
            }
            Verify(waves==2 && payouts.Contains(1200),"Friday: actually survived 45 seconds and two waves, $1200");
        }

        static void ServiceLine()
        {
            ResumeFromClipboard();
            if(G.InOutage) Use(Station(StationKind.BugTerminal));
            if(!D.Commissioned && D.CanCommission(D.NextStation)) Use(D.NextStation);
        }

        static void RunLines(VibeCoderNPC worker)
        {
            // Keep the galley working, handle P1 incidents, travel to the live cabinets.
            for(int tick=0;tick<24000 && !D.Commissioned;tick+=10)
            {
                if(G.CurrentScreen==GameScreen.Knockout){ResumeFromClipboard();continue;}
                if(D.RaidCount>0) Keypress(Key.P);
                if(G.InOutage) Use(Station(StationKind.BugTerminal));
                if(D.CanCommission(D.NextStation)) Use(D.NextStation);
                if(tick%200==0 && worker.IsSlacking) Hit(worker);
                if(P.Health<65) Use(Station(StationKind.CoffeeMachine));
                if(D.RaidCount>0) Keypress(Key.P);
                Frames(10);
            }
            Verify(D.Commissioned,"Nine live relay handshakes completed, outages serviced");
        }

        static void AlternateFromEarnedBranch()
        {
            // Independent ending fixture: restore earned inventory and commissioned line
            // checkpoint in a freshly loaded scene, never the combat or victory flags.
            int mask=G.OwnedWeaponsMask;int cash=G.Cash;
            UnityEngine.SceneManagement.SceneManager.LoadScene("Floor1_Entropic"); Frames(3);
            G.OwnedWeaponsMask=mask;G.Cash=cash;G.MetVeronika=true;G.Onboarding=OnboardingStep.Done;G.HasElevatorKeycard=true;

            G.StartNewShift(true);Frames(20);
            Verify(!G.IsFloor2Unlocked && !G.BossDefeated && B.State==ElevatorBossState.Inactive,"Fresh alternate branch with earned gear, no victory state");
            Use(Station(StationKind.NorthElevatorPanel));SolderPanel();
            Until(()=>B.IsInCombat,420,"alternate boss");
            var cabin=Station(StationKind.NorthElevatorCabinEscape);
            Fight(true);
            Use(cabin);Frames(10);
            Verify(B.State==ElevatorBossState.EscapedPursuit && G.IsFloor2Unlocked && G.CurrentScreen==GameScreen.EscapeDossier && !G.BossDefeated,
                "Inside cabin: [E] closed doors, opened escape dossier, unlocked floor 2 without killing boss");
        }
    }
}


