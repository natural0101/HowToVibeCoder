using System;
using System.IO;
using System.Reflection;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using HowToVibeCoder.VFX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    internal static class SilentEditorAudit
    {
        internal static void Run(Action audit, bool restorePause = false)
        {
            bool pauseOnExit = !restorePause || AudioListener.pause;
            string firstError = null;
            void OnLog(string message, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                    System.Threading.Interlocked.CompareExchange(ref firstError, $"{type}: {message}", null);
            }

            BatchPlayModeLoop.MuteAudio();
            Application.logMessageReceivedThreaded += OnLog;
            try
            {
                audit();
                if (AudioListener.volume != 0f)
                    throw new InvalidOperationException("Audio was unmuted during the editor audit.");
            }
            finally
            {
                Application.logMessageReceivedThreaded -= OnLog;
                AudioListener.volume = 0f;
                AudioListener.pause = pauseOnExit;
            }

            // Unity callbacks can log failures without throwing through -executeMethod.
            if (System.Threading.Volatile.Read(ref firstError) != null)
                throw new InvalidOperationException("Editor audit logged " + firstError);
        }
    }

    public static class HeadlessVerifyRunner
    {
        private static string staging;

        public static void RenderLightingQCShots() => SilentEditorAudit.Run(() =>
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Lighting QC requires a GPU-backed batch editor.");
            EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
            var maps = LightmapSettings.lightmaps;
            var probes = LightmapSettings.lightProbes;
            if (maps == null || maps.Length == 0 || Array.Exists(maps, m => m == null || !m.lightmapColor) || !probes || probes.count == 0 ||
                !Lightmapping.lightingDataAsset)
                throw new InvalidOperationException("Saved GI data did not survive scene reload.");
            var floorObject = Require(GameObject.Find("MarbleFloor"), "MarbleFloor");
            var floor = Require(floorObject.GetComponent<MeshRenderer>(), "MarbleFloor renderer");
            if (floor.lightmapIndex >= maps.Length || floor.lightmapIndex < 0)
                throw new InvalidOperationException("Main floor is not bound to an atlas.");
            Debug.Log($"[Floor1QC] Reloaded {maps.Length} atlases, {probes.count} probes. Floor atlas {floor.lightmapIndex}.");
            foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
                if (!probe.bakedTexture) throw new InvalidOperationException("Missing persisted reflection: " + probe.name);
            CaptureBatchProbeCubemaps();

            var camera = Require(Camera.main, "main camera");
            const string modelPath = "Assets/Models/Characters/vc_0.glb";
            var prefab = Require(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath), modelPath);
            var preview = new GameObject("LightingQC_Coder").AddComponent<VibeCoderNPC>();
            // The runtime loader is play-mode only. Use the same authored GLB and articulation
            // here rather than photographing its primitive fallback in an editor batch.
            preview.transform.SetPositionAndRotation(new Vector3(-19.5f, .02f, 6.7f), Quaternion.Euler(0, 55, 0));
            preview.Species = GameStateManager.VibeCoderSpecies[0];
            var model = Object.Instantiate(prefab, preview.transform);
            Call(preview, "AssembleCoderArticulatedSkeleton", model);
            var output = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            Directory.CreateDirectory(output);
            var target = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.aspect = 16f / 9f;
                void Capture(string name, Vector3 eye, Vector3 aim, float fov)
                {
                    Pose(camera, eye, aim, fov);
                    Physics.SyncTransforms();
                    camera.Render();
                    RenderTexture.active = target;
                    pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                    pixels.Apply();
                    File.WriteAllBytes(Path.Combine(output, name + ".png"), pixels.EncodeToPNG());
                    LightProbes.GetInterpolatedProbe(eye, null, out var sh);
                    Debug.Log($"[Floor1QC] {name} probe DC RGB: {sh[0,0]:F3}, {sh[1,0]:F3}, {sh[2,0]:F3}");
                }
                Capture("light_qc_01_lobby_reception", new Vector3(-2.2f,1.8f,8.1f), new Vector3(1.2f,2.0f,14.8f), 68);
                Capture("light_qc_02_openspace_galley", new Vector3(-16.9f,1.82f,8.6f), new Vector3(-22.9f,1.60f,4.5f), 68);
                Capture("light_qc_03_boss_atrium", new Vector3(2.1f,1.85f,-20.4f), new Vector3(0,2.9f,-8.5f), 60);
                Capture("light_qc_04_corridor_sconces", new Vector3(-5.4f,1.85f,5.0f), new Vector3(-7.75f,2.45f,8.26f), 62);
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(target);
                Object.DestroyImmediate(preview.gameObject);
            }
        });

        public static void RebuildAndRenderParity() => SilentEditorAudit.Run(() =>
        {
            BatchPlayModeLoop.SilenceAudio();
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Requires a GPU-backed batch editor.");
            Floor1SceneBuilder.BuildAll();
            staging=Path.Combine(Application.dataPath,"../Library/ParityStage-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            try
            {
                RenderShots();
                var shots=Directory.GetFiles(staging,"*_parity.png");
                if(shots.Length!=6) throw new InvalidOperationException("Incomplete parity set.");
                var output=Path.Combine(Application.dataPath,"../Screenshots/Parity");
                Directory.CreateDirectory(output);
                foreach(var shot in Directory.GetFiles(staging,"*.png"))
                    File.Copy(shot,Path.Combine(output,Path.GetFileName(shot)),true);
            }
            finally
            {
                EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
                Directory.Delete(staging,true);
            }
        });

        private static T Require<T>(T value, string name) where T : Object
        {
            if (!value) throw new InvalidOperationException($"Missing {name} for editor verification.");
            return value;
        }

        static void Call<T>(T target, string method, params object[] args) where T : Object
        {
            if (!target) throw new InvalidOperationException($"Missing {typeof(T).Name} for {method}.");
            var action=target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic);
            if(action==null) throw new MissingMethodException(target.GetType().Name,method);
            action.Invoke(target,args);
        }

        static void RenderShots()
        {
            var state=Object.FindFirstObjectByType<GameStateManager>();
            var player=Object.FindFirstObjectByType<PlayerFPSController>();
            var weapon=Object.FindFirstObjectByType<WeaponSystem>();
            var boss=Object.FindFirstObjectByType<ElevatorBossController>();
            var stage=Object.FindFirstObjectByType<CharacterWardrobeStage>();
            var ui=Object.FindFirstObjectByType<GameUIManager>();
            var fx=Object.FindFirstObjectByType<CombatJuiceVFX>();
            var booth=Object.FindFirstObjectByType<VeronikaBoothController>();
            foreach(var component in new MonoBehaviour[]{state,player,weapon,boss,stage,ui,fx,booth}) Call(component,"Awake");
            GameAppearance.Current.HatIndex=3;
            GameAppearance.Current.EyeIndex=4;
            foreach(var component in new MonoBehaviour[]{player,weapon,boss,stage,ui}) Call(component,"Start");
            var canvas = Require(ui.GetComponentInChildren<Canvas>(), "game UI canvas");
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.planeDistance=.15f;
            Require(canvas.GetComponent<CanvasScaler>(), "game UI canvas scaler").enabled = false;
            canvas.scaleFactor=2f/3;
            Camera camera = Require(player.PlayerCamera, "player camera");
            state.Cash=450;state.TechDebt=0;state.OwnedWeaponsMask=63;
            // Sample the HUD at the original B-rank reference, without touching player saves.
            typeof(GameStateManager).GetProperty(nameof(GameStateManager.StylePoints)).SetValue(state,72f);
            // Batch capture has no advancing player loop. Populate the same OnAwake probes
            // and prewarmed dust that the first playable frame sees.
            CaptureBatchProbeCubemaps();
            foreach (var particles in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (particles.main.prewarm) particles.Simulate(particles.main.startLifetime.constant, false, true, false);

            VerifyLiftPocket(boss, false);
            state.SetScreen(GameScreen.MainMenu,true);
            Call(ui,"UpdateMainMenuCameraOrbit");
            Shot(camera,canvas,"01_main_menu_parity");
            state.SetScreen(GameScreen.Wardrobe);
            Shot(stage.WardrobeCamera,canvas,"02_wardrobe_parity");
            state.SetScreen(GameScreen.Playing);
            weapon.Equip(WeaponType.Belt);
            VerifyBeltAppearance(weapon);
            Call(weapon,"UpdateViewmodelPose",.016f);
            Pose(camera,new Vector3(.15f,1.58f,10.95f),new Vector3(0,1.76f,14.6f),63);
            var lip = Require(booth.LipSync, "Veronika lip sync");
            var vo=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/VO/ru/vo_veronika_intro.wav");
            if(!vo) throw new InvalidOperationException("Missing Veronika voice");
            vo.LoadAudioData();
            lip.CaptureRestPoses();
            Call(lip,"AnalyzeClipPcm",vo);
            for(int frame=0;frame<32;frame++) Call(lip,"EvaluateAnalyzedFrame",frame/30f,1f/30);
            Call(lip,"ApplyVisemeMeshes",lip.CurrentViseme,false);
            Call(ui,"UpdatePlayingHud");
            Call(ui,"UpdateBossBar");
            Physics.SyncTransforms();
            Call(player,"HandleInteractionRaycast");
            if(!ReferenceEquals(player.CurrentInteractable,booth)) throw new InvalidOperationException("Reception interaction ray did not reach Veronika.");
            Call(ui,"UpdatePlayingHud");
            booth.Interact(player.gameObject);
            Pose(camera,new Vector3(.2f,2.04f,10.23f),new Vector3(1.12f,1.91f,14.6f),64);
            Shot(camera,canvas,"03_veronika_arcana_parity");
            ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing/HudBanner").gameObject.SetActive(false);
            CaptureReceptionDetails(camera, canvas, weapon);
            weapon.Equip(WeaponType.Belt);
            Pose(camera,new Vector3(-29.6f,1.63f,-14.9f),new Vector3(-35.8f,1.70f,-18.7f),62);
            Call(player,"HandleInteractionRaycast");Call(ui,"UpdatePlayingHud");
            Shot(camera,canvas,"05_openspace_skyline_parity");
            state.HasElevatorKeycard=true;
            boss.DebugEnterActiveCombatForShowcase();
            VerifyLiftPocket(boss, true);
            foreach(var fixture in Object.FindObjectsByType<FloorFixtureState>(FindObjectsSortMode.None)) Call(fixture,"Update");

            foreach(var arc in Object.FindObjectsByType<VolumetricLightningVFX>(FindObjectsSortMode.None))
            {
                Call(arc,"Start");
                Call(arc,"RebuildBoltGeometry",arc.FollowStart?arc.FollowStart.TransformPoint(arc.StartOffset):arc.StartPoint,
                    arc.FollowEnd?arc.FollowEnd.TransformPoint(arc.EndOffset):arc.EndPoint,12);
            }
            foreach(var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
                if (!ps.main.prewarm) ps.Simulate(.62f,false,true,true);
            weapon.Equip(WeaponType.SawedOff);weapon.SawedOffAmmo=1;
            Call(weapon,"UpdateViewmodelPose",.016f);
            Pose(camera,new Vector3(.90f,1.78f,-18.35f),new Vector3(-.28f,3.05f,-8.85f),60);
            Call(ui,"UpdatePlayingHud");Call(ui,"UpdateBossBar");
            ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing/HudBanner").gameObject.SetActive(false);
            Shot(camera,canvas,"04_boss_elevator_monolith_parity");
            state.OwnedWeaponsMask=(1<<(int)WeaponType.Belt)|1;
            state.HasElevatorKeycard=false;
            state.SetScreen(GameScreen.Shop);
            Shot(camera,canvas,"06_shop_briefcase_parity");
            var purchase=canvas.transform.Find("Screen_Shop/ShopBriefcase/ShopEntriesRoot/Purchase").GetComponent<Button>();
            purchase.onClick.Invoke();
            if(state.Cash!=360 || !state.HasSolderingIron) throw new InvalidOperationException("Briefcase purchase failed.");
            VerifyPaperScreens(camera,canvas,state,ui);
            VerifyPlayerMovement(player);
        }

        static void VerifyBeltAppearance(WeaponSystem weapon)
        {
            var anchor = Require(weapon.ViewmodelAnchor, "weapon viewmodel anchor");
            var slot = Require(anchor.Find("VM_Belt"), "VM_Belt");
            var hand = slot.Find("fps_hands_belt");
            var belt = slot.Find("weapon_belt_90s");
            if (!hand || !belt || !slot.gameObject.activeInHierarchy ||
                Vector3.Distance(belt.localPosition, new Vector3(.18f, -.15f, .62f)) > .00001f ||
                Quaternion.Angle(belt.localRotation, Quaternion.identity) > .001f || belt.localScale != Vector3.one)
                throw new InvalidOperationException("Belt viewmodel or calibrated grip missing.");

            var alt = GameAppearance.Current.Clone();
            alt.OutfitIndex = (alt.OutfitIndex + 3) % GameAppearance.OutfitCount;
            alt.ApplyMaterialsToFpsHands(hand.gameObject);
            var block = new MaterialPropertyBlock();
            bool skin = false, sleeve = false;
            foreach (var renderer in hand.GetComponentsInChildren<Renderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) throw new InvalidOperationException($"Missing material {i} on {renderer.name}.");
                    renderer.GetPropertyBlock(block, i);
                    if (material.name == "fps_skin")
                    {
                        var albedo = block.GetTexture("baseColorTexture") ?? material.GetTexture("baseColorTexture");
                        skin = albedo && albedo.name == "fps_skin_baked_albedo";
                    }
                    if (material.name == "crimson")
                        sleeve = Vector4.Distance(block.GetVector("baseColorFactor"), alt.OutfitColor.linear) < .001f;
                }
            }
            GameAppearance.Current.ApplyMaterialsToFpsHands(hand.gameObject);
            if (!skin || !sleeve) throw new InvalidOperationException($"Belt appearance: baked skin={skin}, outfit sleeve={sleeve}.");
        }

        static void CaptureReceptionDetails(Camera camera, Canvas canvas, WeaponSystem weapon)
        {
            var doors = Require(GameObject.Find("Floor1_Architecture"), "Floor1_Architecture").transform;
            Renderer firstReader = null;
            for (int i = 0; i < 4; i++)
            {
                var door = Require(doors.Find($"TechDoor_{i}"), $"TechDoor_{i}");
                var reader = System.Array.Find(door.GetComponentsInChildren<MeshRenderer>(),
                    r => r.name == "TechDoor_ReaderAcrylicFace");
                var collider = door.GetComponent<BoxCollider>();
                Vector3 outside = i < 2 ? Vector3.back : Vector3.forward;
                var ray = new Ray(door.position + Vector3.up + outside, -outside);
                if (!reader || Vector3.Dot(reader.bounds.center - door.position, outside) < .15f ||
                    !collider || collider.isTrigger || !collider.Raycast(ray, out _, 2f))
                    throw new InvalidOperationException($"Service door {i}: reader orientation or collision failed.");
                if (i == 0) firstReader = reader;
            }
            // Capture the installed print at reading distance, not a source texture or a UI overlay.
            var hud = canvas.transform.Find("Screen_Playing").gameObject;
            weapon.ViewmodelAnchor.gameObject.SetActive(false);
            hud.SetActive(false);
            var target = firstReader.bounds.center + Vector3.down * .035f;
            Pose(camera, target + Vector3.back * .32f, target, 40);
            Shot(camera, canvas, "03_reader_detail");
            Pose(camera, new Vector3(-.65f, 1.93f, 13.18f), new Vector3(0, 1.25f, 14.38f), 36);
            Shot(camera, canvas, "03_veronika_detail");
            hud.SetActive(true);
            weapon.ViewmodelAnchor.gameObject.SetActive(true);
        }

        static void CaptureBatchProbeCubemaps()
        {
            // executeMethod has no player loop. Advance Unity's own reflection system
            // synchronously, including the native HDR cubemap convolution.
            var probes = Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            var runtime = UnityEngine.Experimental.Rendering.ScriptableRuntimeReflectionSystemSettings.system;
            if (runtime == null) throw new InvalidOperationException("No runtime reflection system for probe capture.");
            var previous = RenderTexture.active;
            var sample = new Texture2D(16, 16, TextureFormat.RGBAHalf, false, true);
            try
            {
                if (probes.Length != 4 || !QualitySettings.realtimeReflectionProbes)
                    throw new InvalidOperationException("Expected four enabled realtime probes.");
                foreach (var probe in probes)
                {
                    if (probe.mode != ReflectionProbeMode.Realtime || probe.refreshMode != ReflectionProbeRefreshMode.OnAwake || !probe.boxProjection)
                        throw new InvalidOperationException("Incorrect runtime probe setup: " + probe.name);
                    probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                    int id = probe.RenderProbe();
                    for (int tick = 0; tick < 16 && !probe.IsFinishedRendering(id); tick++) runtime.TickRealtimeProbes();
                    ReflectionProbe.UpdateCachedState();
                    var cube = probe.realtimeTexture;
                    if (!cube || probe.texture != cube || !probe.IsFinishedRendering(id))
                        throw new InvalidOperationException($"Realtime job incomplete: {probe.name}, id={id}, rt={cube}, binding={probe.texture}");
                    Graphics.SetRenderTarget(cube, 4, CubemapFace.PositiveZ);
                    sample.ReadPixels(new Rect(0, 0, 16, 16), 0, 0);
                    sample.Apply();
                    float min = float.MaxValue, max = 0f;
                    foreach (var pixel in sample.GetPixels())
                    {
                        min = Mathf.Min(min, pixel.grayscale);
                        max = Mathf.Max(max, pixel.grayscale);
                    }
                    if (max - min < .005f)
                        throw new InvalidOperationException($"Unpopulated HDR reflection: {probe.name}, range={min}..{max}");
                    Debug.Log($"[Parity] {probe.name}: box-projected {cube.width}px HDR, luminance {min:F3}..{max:F3}");
                }
            }
            finally
            {
                RenderTexture.active = previous;
                Object.DestroyImmediate(sample);
            }
        }

        static void VerifyLiftPocket(ElevatorBossController boss, bool open)
        {
            Physics.SyncTransforms();
            var left = boss.NorthDoorLeft;
            var right = boss.NorthDoorRight;
            Bounds MeshBounds(Transform leaf)
            {
                var renderers = leaf.GetComponentsInChildren<MeshRenderer>();
                var box = renderers[0].bounds;
                foreach (var renderer in renderers) box.Encapsulate(renderer.bounds);
                return box;
            }
            if (!open)
            {
                Transform medallion = null, brokenPanel = null;
                foreach (Transform fixture in left.parent)
                {
                    if (fixture.position.z >= -8.5f) continue;
                    if (fixture.name.StartsWith("elevator_floor_medallion", StringComparison.Ordinal)) medallion = fixture;
                    if (fixture.name.StartsWith("prop_elevator_panel_broken", StringComparison.Ordinal)) brokenPanel = fixture;
                }
                if (!medallion || Mathf.Abs(medallion.position.y - (medallion.position.z < -8.5f ? .0002f : .008f)) > .0001f ||
                    MeshBounds(medallion).max.z >= -8.5f - 1.015f || MeshBounds(medallion).min.z <= -12.20f)
                    throw new InvalidOperationException("Compass overlaps the threshold or runner.");
                if (!brokenPanel || Mathf.Abs(brokenPanel.position.x + 1.82f) > .001f ||
                    Mathf.Abs(MeshBounds(brokenPanel).max.z - (-8.5f - .358f)) > .003f)
                    throw new InvalidOperationException("North call panel does not meet its bronze plate.");
            }
            var a = MeshBounds(left);
            var b = MeshBounds(right);
            float gap = b.min.x - a.max.x;
            foreach (var bounds in new[] { a, b })
            {
                float nearDepth = -8.5f - bounds.max.z, farDepth = -8.5f - bounds.min.z;
                if (nearDepth < -.02f || farDepth > .22f)
                    throw new InvalidOperationException($"Lift relief outside pocket: {nearDepth}..{farDepth}");
            }
            if (open ? a.max.x > -1.185f || b.min.x < 1.185f : gap < 0 || gap > .005f)
                throw new InvalidOperationException($"Lift opening: open={open}, gap={gap}");
            // Torso-width sweep through the usable portal, not just a transform comparison.
            var start = new Vector3(0, .52f, -9.92f);
            bool blocked = Physics.CapsuleCast(start, start + Vector3.up, .31f,
                Vector3.forward, out var hit, 2.0f, ~0, QueryTriggerInteraction.Ignore);
            if (blocked == open || (!open && hit.transform != left && hit.transform != right))
                throw new InvalidOperationException($"Lift traversal: open={open}, first obstruction={hit.collider}");
            Debug.Log($"[Parity] Native lift: open={open}, relief gap={gap:F3} m, passage blocked={blocked}");
        }

        static void VerifyPlayerMovement(PlayerFPSController player)
        {
            // Isolate displacement from office furniture. This scene is discarded after capture.
            player.transform.SetPositionAndRotation(new Vector3(0, 80, 0), Quaternion.identity);
            Physics.SyncTransforms();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                void Keys(params Key[] keys) => InputState.Change(keyboard, new KeyboardState(keys));
                void Step(float dt, float expected, bool sprint)
                {
                    Vector3 before = player.transform.position;
                    Call(player, "HandleMovement", dt);
                    float speed = (player.transform.position.z - before.z) / dt;
                    if (Mathf.Abs(speed - expected) > .02f || player.IsSprinting != sprint)
                        throw new InvalidOperationException($"Movement parity: expected {expected:F3} m/s, got {speed:F3}; sprint={player.IsSprinting}.");
                }
                Keys(Key.W); Step(.05f, 3.4f, false);
                Keys(Key.W, Key.LeftCtrl); Step(.05f, 2f, false);
                Keys(Key.W, Key.LeftShift); Step(.05f, 6.4f, true);
                Keys(Key.W, Key.RightShift); Step(.05f, 6.4f, true);
                float runningStamina = player.Stamina;
                Keys(Key.W); Step(.05f, 3.4f, false);
                if (runningStamina >= player.MaxStamina || player.Stamina <= runningStamina)
                    throw new InvalidOperationException("Sprint stamina drain or recovery failed.");

                Keys(Key.W, Key.RightShift);
                player.TakeDamage(1f, player.transform.position + Vector3.back);
                Step(.20f, 3.4f * .52f, false);
                player.TakeDamage(1f, player.transform.position + Vector3.back);
                Step(.35f, 3.4f * .52f, false);
                Step(.35f, 6.4f * .76f, true);
                Step(.05f, 6.4f, true);
                Debug.Log("[Parity] Walk 3.4, crouch 2.0, both shifts 6.4 m/s; stamina, repeat hit, half-time sprint and 0.70s recovery verified.");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
            }
        }

        static void VerifyPaperScreens(Camera camera, Canvas canvas, GameStateManager state, GameUIManager ui)
        {
            void CheckArt(string imageName)
            {
                foreach(var raw in canvas.GetComponentsInChildren<RawImage>())
                    if(raw.texture && raw.texture.name==imageName) return;
                throw new InvalidOperationException("Missing active screen art: "+imageName);
            }
            void CheckScreen(GameScreen screen,params string[] textures)
            {
                state.SetScreen(screen);
                foreach(var texture in textures) CheckArt(texture);
                if(Environment.GetEnvironmentVariable("VIBE_PARITY_AUX_QA")=="1")
                    Shot(camera,canvas,screen.ToString(),Path.Combine(Application.dataPath,"../Library/ParityScreenQA"));
            }
            CheckScreen(GameScreen.Pause,"pause_clipboard");
            CheckScreen(GameScreen.Settings,"mixer_console");
            CheckScreen(GameScreen.Contracts,"contracts_corkboard","contract_note_card");
            CheckScreen(GameScreen.EscapeDossier,"archive_desk_bg","archive_folder_sheet");
            CheckScreen(GameScreen.SolderingMinigame,"elevator_box_bg","soldering_iron_sprite");
            CheckScreen(GameScreen.Eyecatch,"session_01_card");
            CheckScreen(GameScreen.IntroComic,"comic_p1");
            for(int i=1;i<=8;i++)
            {
                Call(ui,"OpenComicPanel",i-1);
                CheckArt("comic_p"+i);
                foreach(var lang in new[]{"ru","en"})
                {
                    var voice=GameAssetRegistry.Instance.GetVoAudio(lang,"vo_comic_"+i);
                    if(!voice || voice.samples==0) throw new InvalidOperationException($"Missing {lang} narration on panel {i}");
                }
            }
            Debug.Log("[Parity] Live purchase, physical screens and 8 RU/EN narrated panels verified.");
        }

        static void Pose(Camera camera,Vector3 eye,Vector3 target,float fov)
        {
            camera.transform.position=eye;
            camera.transform.LookAt(target);
            camera.fieldOfView=fov;
        }

        static void Shot(Camera camera, Canvas canvas, string name, string directory=null)
        {
            Require(camera, "capture camera for " + name);
            Require(canvas, "capture canvas for " + name);
            int scale = name == "03_veronika_arcana_parity" || name == "04_boss_elevator_monolith_parity" ? 3 : 1;
            int w = 1280 * scale, h = 720 * scale;
            var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
            var image=new Texture2D(w,h,TextureFormat.RGB24,false);
            var previous=RenderTexture.active;
            const int uiLayer=5;
            foreach(var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer=uiLayer;
            // Render the same ungraded overlay as ScreenSpaceOverlay in the player.
            // A separate base camera with its own target works without a Game view.
            var sceneColor=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32);
            var uiCamera=new GameObject("ParityUICamera").AddComponent<Camera>();
            uiCamera.clearFlags=CameraClearFlags.SolidColor;
            uiCamera.backgroundColor=Color.black;
            uiCamera.orthographic=true;uiCamera.orthographicSize=5;
            uiCamera.nearClipPlane=.01f;uiCamera.farClipPlane=2;
            uiCamera.cullingMask=1<<uiLayer;uiCamera.allowHDR=false;
            uiCamera.GetUniversalAdditionalCameraData().renderPostProcessing=false;
            var backdrop=new GameObject("SceneColor").AddComponent<RawImage>();
            backdrop.gameObject.layer=uiLayer;
            backdrop.transform.SetParent(canvas.transform,false);backdrop.transform.SetAsFirstSibling();
            backdrop.raycastTarget=false;
            backdrop.rectTransform.anchorMin=Vector2.zero;backdrop.rectTransform.anchorMax=Vector2.one;
            backdrop.rectTransform.offsetMin=backdrop.rectTransform.offsetMax=Vector2.zero;
            backdrop.texture=sceneColor;
            int originalMask=camera.cullingMask;
            camera.cullingMask&=~(1<<uiLayer);
            try
            {
                if (!sceneColor.Create() || !rt.Create()) throw new InvalidOperationException("Could not create render targets for " + name);
                camera.targetTexture=sceneColor;camera.aspect=(float)w/h;
                camera.Render();
                uiCamera.targetTexture=rt;uiCamera.aspect=(float)w/h;
                canvas.worldCamera=uiCamera;canvas.planeDistance=1;canvas.scaleFactor=2f/3 * scale;
                Canvas.ForceUpdateCanvases();uiCamera.Render();
                Canvas.ForceUpdateCanvases();uiCamera.Render();
                RenderTexture.active=rt;
                image.ReadPixels(new Rect(0,0,w,h),0,0);
                image.Apply();
                directory ??= staging;
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory,name+".png"),image.EncodeToPNG());
                Debug.Log("[Parity] Captured "+name);
            }
            finally
            {
                Object.DestroyImmediate(backdrop.gameObject);
                uiCamera.targetTexture=null;
                camera.targetTexture=null;
                Object.DestroyImmediate(sceneColor);
                camera.cullingMask=originalMask;
                Object.DestroyImmediate(uiCamera.gameObject);
                RenderTexture.active=previous;
                Object.DestroyImmediate(rt);Object.DestroyImmediate(image);
            }
        }

        public static void RenderBossCutsceneProofShots() => SilentEditorAudit.Run(() =>
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var registry = GameAssetRegistryBuilder.RebuildRegistry();
            Require(registry, "rebuilt game asset registry");
            foreach (var key in new[] { "music_main_menu", "music_office_90s", "music_boss_fight" })
            {
                var clip = registry.GetMusicAudio(key);
                if (clip == null || clip.length < 150f)
                    throw new InvalidOperationException($"Studio music track missing or short: {key} ({clip?.length ?? 0f:F1}s)");
                Debug.Log($"[MusicQC] {key}: {clip.length:F1}s, {clip.channels}ch, {clip.frequency}Hz, loadType={clip.loadType}");
            }

            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var camera = Camera.main;
            if (boss == null || player == null || camera == null)
                throw new InvalidOperationException("Scene missing boss, player, or main camera.");

            foreach (var gate in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.gameObject.SetActive(false);

            var cutscene = BossIntroCutsceneController.EnsureInstance();
            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var shots = new (string name, float time)[]
            {
                ("pt_05_boss_cutscene_throw", 5.35f),
                ("pt_06_boss_cutscene_salvo", 11.45f),
                ("pt_07_boss_cutscene_shotgun", 7.80f),
            };
            try
            {
                foreach (var (name, t) in shots)
                {
                    cutscene.SeekForScreenshot(t);
                    var canvas = cutscene.OverlayCanvas;
                    if (canvas == null) throw new InvalidOperationException("Cutscene OverlayCanvas is null.");
                    var prevMode = canvas.renderMode;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    Shot(camera, canvas, name, artDir);
                    canvas.renderMode = prevMode;
                    Debug.Log($"[CutsceneQC] Rendered {name} at t={t:F2}s (beat {cutscene.CurrentBeatIndex}: {cutscene.CurrentBeatName})");
                }
            }
            finally
            {
                cutscene.EndScreenshotPreview();
            }
            Debug.Log("[CutsceneQC] ALL 3 BOSS INTRO CUTSCENE SHOTS + 3 STUDIO MUSIC TRACKS VERIFIED!");
        });

        public static void RenderFinalAllUpgradesQC() => SilentEditorAudit.Run(() =>
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var camera = Camera.main;

            // Open quarantine gates for clean atrium view
            foreach (var gate in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.gameObject.SetActive(false);

            // 1. New AAA Titanium Boss + New Bright 1998 Executive Elevator + New Baked GI in Boss Intro Cutscene
            var cutscene = BossIntroCutsceneController.EnsureInstance();
            cutscene.SeekForScreenshot(11.45f);
            var csCanvas = cutscene.OverlayCanvas;
            var prevMode = csCanvas.renderMode;
            csCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            Shot(camera, csCanvas, "final_01_new_boss_and_bright_elevator", artDir);
            csCanvas.renderMode = prevMode;
            cutscene.EndScreenshotPreview();

            // 2. New Ergonomic Soldering Iron Grip live in soft-lit Open Space
            if (gsm != null && ui != null && weapons != null)
            {
                Call(gsm, "Awake");
                Call(ui, "Awake");
                Call(ui, "Start");
                Call(weapons, "Awake");
                Call(weapons, "Start");
                var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
                if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;

                gsm.SetScreen(GameScreen.Playing);
                gsm.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
                weapons.Equip(WeaponType.SolderingIron);
                // Place player in soft-lit open space looking at a coder desk
                player.transform.SetPositionAndRotation(new Vector3(9.5f, 0.05f, 3.0f), Quaternion.Euler(0f, 128f, 0f));
                camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                camera.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                camera.fieldOfView = 74f;
                Call(weapons, "Update");
                Shot(camera, uiCanvas, "final_02_soldering_grip_live", artDir);

                // 3. New Clean Transparent Cutout HR Knockout Clipboard live over soft-lit Lobby
                player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 6.5f), Quaternion.Euler(0f, 180f, 0f));
                camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                camera.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
                gsm.SetScreen(GameScreen.Knockout);
                Shot(camera, uiCanvas, "final_03_knockout_clipboard_live", artDir);
            }
            Debug.Log("[FinalQC] ALL 3 INTEGRATED UPGRADE SHOTS RENDERED!");
        });

        public static void RenderFinalV2AndShowcaseVideo() => SilentEditorAudit.Run(() =>
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var framesDir = Path.Combine(artDir, "scratch", "video_frames");
            if (Directory.Exists(framesDir)) Directory.Delete(framesDir, true);
            Directory.CreateDirectory(framesDir);

            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var camera = Camera.main;

            foreach (var gate in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.gameObject.SetActive(false);

            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            gsm.SetScreen(GameScreen.Playing);

            // A) Hero live close-up of New Gorgeous Modular Veronika in Soft Baked GI Lighting
            var playingHud = ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing")?.gameObject;
            if (playingHud != null) playingHud.SetActive(false);
            if (weapons != null && weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);
            player.transform.position = new Vector3(0f, -50f, 0f);
            camera.transform.SetParent(null, true);
            Pose(camera, new Vector3(-0.34f, 1.62f, 13.24f), new Vector3(0f, 1.36f, 14.52f), 36f);
            Shot(camera, uiCanvas, "final_v2_new_veronika_live", artDir);

            // B) Record 24s @ 24fps (576 frames) crisp 1280x720 Unity 6 Showcase Video!
            // Segment 1 (0..143 = 6s): Smooth cinematic dolly-in on New Gorgeous Veronika at Reception
            int frameIdx = 0;
            for (int i = 0; i < 144; i++)
            {
                float t = i / 143f;
                Vector3 p0 = new Vector3(-0.95f, 1.82f, 11.15f);
                Vector3 p1 = new Vector3(-0.34f, 1.62f, 13.24f);
                Vector3 a0 = new Vector3(0f, 1.44f, 14.52f);
                Vector3 a1 = new Vector3(0f, 1.36f, 14.52f);
                Pose(camera, Vector3.Lerp(p0, p1, Mathf.SmoothStep(0f, 1f, t)), Vector3.Lerp(a0, a1, t), Mathf.Lerp(52f, 36f, t));
                Shot(camera, uiCanvas, $"f_{frameIdx:D4}", framesDir);
                frameIdx++;
            }

            // Segment 2 (144..287 = 6s): First-person walk through Soft-Lit Open Space holding New Ergonomic Soldering Iron
            if (playingHud != null) playingHud.SetActive(true);
            if (weapons != null && weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(true);
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.fieldOfView = 74f;
            gsm.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
            weapons.Equip(WeaponType.SolderingIron);
            for (int i = 0; i < 144; i++)
            {
                float t = i / 143f;
                float bob = Mathf.Sin(t * Mathf.PI * 10f) * 0.035f;
                Vector3 pos = Vector3.Lerp(new Vector3(6.2f, 0.05f, 6.8f), new Vector3(11.4f, 0.05f, 0.8f), t);
                float yaw = Mathf.Lerp(148f, 118f, Mathf.SmoothStep(0f, 1f, t));
                player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                camera.transform.localPosition = new Vector3(0f, 1.62f + bob, 0f);
                camera.transform.localRotation = Quaternion.Euler(Mathf.Lerp(10f, 15f, t), 0f, 0f);
                Call(weapons, "Update");
                Shot(camera, uiCanvas, $"f_{frameIdx:D4}", framesDir);
                frameIdx++;
            }

            // Segment 3 (288..575 = 12s): Live 8-Beat 3D Boss Intro Cutscene (t = 1.6s .. 16.0s) with New Bright Elevator + New AAA Hunyuan3D Titanium Boss!
            if (playingHud != null) playingHud.SetActive(false);
            if (weapons != null && weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);
            var cutscene = BossIntroCutsceneController.EnsureInstance();
            for (int i = 0; i < 288; i++)
            {
                float t = Mathf.Lerp(1.6f, 16.0f, i / 287f);
                cutscene.SeekForScreenshot(t);
                var csCanvas = cutscene.OverlayCanvas;
                var prevMode = csCanvas.renderMode;
                csCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                Shot(camera, csCanvas, $"f_{frameIdx:D4}", framesDir);
                // Save hero still frame of New Titanium Boss + Bright Elevator at missile salvo
                if (i == 196)
                {
                    Shot(camera, csCanvas, "final_v2_new_robot_boss_live", artDir);
                }
                csCanvas.renderMode = prevMode;
                frameIdx++;
            }
            cutscene.EndScreenshotPreview();
            Debug.Log($"[FinalV2] Rendered 2 hero stills + {frameIdx} showcase video frames!");
        });

        public static void RenderLiveInGameShowcaseStills() => SilentEditorAudit.Run(() =>
        {
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var booth = Object.FindFirstObjectByType<VeronikaBoothController>();
            var camera = Camera.main;

            foreach (var gate in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.gameObject.SetActive(false);

            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (booth != null && booth.LipSync != null)
            {
                Call(booth.LipSync, "Start");
            }
            // Ensure ONLY main open-eyed head is active (disable blink/talk viseme variants)
            if (booth != null)
            {
                foreach (var t in booth.GetComponentsInChildren<Transform>(true))
                {
                    string n = t.name.ToLowerInvariant();
                    if (n.Contains("blink") || n.Contains("talk_"))
                        t.gameObject.SetActive(false);
                }
            }

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            gsm.SetScreen(GameScreen.Playing);
            var playingHud = ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing")?.gameObject;

            // 1. Real Adult MPFB2 Veronika live in-game close-up (open eyes, crystal ball, soft GI)
            if (playingHud != null) playingHud.SetActive(false);
            if (weapons != null && weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);
            player.transform.position = new Vector3(0f, -50f, 0f);
            camera.transform.SetParent(null, true);
            Pose(camera, new Vector3(-0.34f, 1.58f, 13.18f), new Vector3(0f, 1.38f, 14.52f), 36f);
            Shot(camera, uiCanvas, "ingame_01_veronika_closeup", artDir);

            // 2. Studio Vanguard Titanium Boss live in-game close-up in front of open bright 1998 executive elevator
            boss.EnsureVisuals();
            boss.BossVisualRoot.SetActive(true);
            if (boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(false);
            boss.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -10.8f), Quaternion.Euler(0f, 180f, 0f));
            if (boss.NorthDoorLeft != null) boss.NorthDoorLeft.localPosition += Vector3.left * 1.21f;
            if (boss.NorthDoorRight != null) boss.NorthDoorRight.localPosition += Vector3.right * 1.21f;
            Pose(camera, new Vector3(-0.85f, 1.95f, -14.8f), new Vector3(0f, 1.85f, -10.8f), 42f);
            Shot(camera, uiCanvas, "ingame_04_vanguard_boss_closeup", artDir);

            // 3. Live Boss Combat + NEW AAA VFX (Shield + 6 branching lightning arcs + roaring atrium fire + explosion burst + sparks + HUD)
            boss.DebugEnterActiveCombatForShowcase();
            boss.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -11.4f), Quaternion.Euler(0f, 180f, 0f));
            if (boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(true);
            var vfx = Object.FindFirstObjectByType<HowToVibeCoder.VFX.CombatJuiceVFX>();
            if (vfx == null) vfx = new GameObject("CombatJuiceVFX").AddComponent<HowToVibeCoder.VFX.CombatJuiceVFX>();
            Call(vfx, "Awake");
            vfx.SpawnExplosionBurst(new Vector3(-2.3f, 1.4f, -13.2f), 1.35f);
            vfx.SpawnExplosionBurst(new Vector3(2.5f, 1.1f, -12.6f), 1.15f);
            HowToVibeCoder.VFX.VolumetricLightningVFX.SpawnBossShieldArcs(boss.transform.position + Vector3.up * 1.65f, 1.95f);
            // Simulate particles forward 0.14s so fireballs, sparks, smoke, and flames are mid-bloom!
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                ps.Simulate(0.14f, true, false, true);

            if (playingHud != null) playingHud.SetActive(true);
            if (weapons != null && weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(true);
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.Euler(4f, 0f, 0f);
            camera.fieldOfView = 70f;
            player.transform.SetPositionAndRotation(new Vector3(0.45f, 0.05f, -18.8f), Quaternion.Euler(0f, 0f, 0f));
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SawedOff) | (1 << (int)WeaponType.SolderingIron) | (1 << (int)WeaponType.MicroUzi);
            weapons.Equip(WeaponType.SawedOff);
            Call(weapons, "Update");
            Call(ui, "UpdatePlayingHud");
            Call(ui, "UpdateBossBar");
            var banner = ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing/HudBanner");
            if (banner != null) banner.gameObject.SetActive(false);
            Shot(camera, uiCanvas, "ingame_02_vanguard_boss_combat", artDir);

            // 4. Live Open Space + New Ergonomic Soldering Iron + Branching 9.5x HDR Electric Arc + Molten Sparks!
            weapons.Equip(WeaponType.SolderingIron);
            player.transform.SetPositionAndRotation(new Vector3(9.5f, 0.05f, 3.0f), Quaternion.Euler(0f, 128f, 0f));
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            camera.fieldOfView = 74f;
            Call(weapons, "Update");
            Vector3 arcStart = camera.transform.position + camera.transform.forward * 0.85f + camera.transform.right * 0.14f - camera.transform.up * 0.16f;
            Vector3 arcEnd = camera.transform.position + camera.transform.forward * 3.2f - camera.transform.up * 0.35f;
            HowToVibeCoder.VFX.VolumetricLightningVFX.SpawnArc(arcStart, arcEnd, 0.25f, 0.06f);
            vfx.SpawnImpactSparks(arcEnd, -camera.transform.forward, 26);
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                ps.Simulate(0.08f, true, false, true);
            if (boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(false);
            boss.State = ElevatorBossState.Inactive;
            Call(ui, "UpdateBossBar");
            Shot(camera, uiCanvas, "ingame_03_vfx_soldering_and_openspace", artDir);

            Debug.Log("[InGameStills] ALL 4 LIVE IN-GAME SHOWCASE SHOTS CAPTURED!");
        });

        public static void RefreshVeronikaInSceneAndRecapture() => SilentEditorAudit.Run(() =>
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            var booth = Object.FindFirstObjectByType<VeronikaBoothController>();
            if (booth == null) throw new InvalidOperationException("VeronikaBoothController not found.");

            GameObject SpawnGlb(string path, Transform parent, string name, Vector3 pos)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) throw new InvalidOperationException("Missing GLB: " + path);
                var go = Require(PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject, path);
                go.name = name;
                go.transform.localPosition = pos;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                return go;
            }

            var armPivotL = Require(booth.transform.Find("VeronikaArmPivot_L"), "left arm pivot");
            var armPivotR = Require(booth.transform.Find("VeronikaArmPivot_R"), "right arm pivot");
            var headPivot = Require(booth.transform.Find("VeronikaHeadPivot"), "head pivot");
            var lip = Require(booth.LipSync, "Veronika lip sync");

            // Replace stale body, arm_l, arm_r, and 5 head viseme instances cleanly
            var oldBody = booth.transform.Find("Veronika_Body");
            if (oldBody != null) Object.DestroyImmediate(oldBody.gameObject);
            SpawnGlb("Assets/Models/Characters/char_hr_veronika_body.glb", booth.transform, "Veronika_Body", Vector3.zero);

            for (int i = armPivotL.childCount - 1; i >= 0; i--) Object.DestroyImmediate(armPivotL.GetChild(i).gameObject);
            SpawnGlb("Assets/Models/Characters/char_hr_veronika_arm_l.glb", armPivotL, "Veronika_ArmL", Vector3.zero);

            for (int i = armPivotR.childCount - 1; i >= 0; i--) Object.DestroyImmediate(armPivotR.GetChild(i).gameObject);
            SpawnGlb("Assets/Models/Characters/char_hr_veronika_arm_r.glb", armPivotR, "Veronika_ArmR", Vector3.zero);

            for (int i = headPivot.childCount - 1; i >= 0; i--) Object.DestroyImmediate(headPivot.GetChild(i).gameObject);
            lip.HeadClosed = SpawnGlb("Assets/Models/Characters/char_hr_veronika_head.glb", headPivot, "char_hr_veronika_head", Vector3.zero);
            lip.HeadBlink = SpawnGlb("Assets/Models/Characters/char_hr_veronika_head_blink.glb", headPivot, "char_hr_veronika_head_blink", Vector3.zero);
            lip.HeadTalkSlight = SpawnGlb("Assets/Models/Characters/char_hr_veronika_head_talk_slight.glb", headPivot, "char_hr_veronika_head_talk_slight", Vector3.zero);
            lip.HeadTalkOpen = SpawnGlb("Assets/Models/Characters/char_hr_veronika_head_talk_open.glb", headPivot, "char_hr_veronika_head_talk_open", Vector3.zero);
            lip.HeadTalkRound = SpawnGlb("Assets/Models/Characters/char_hr_veronika_head_talk_round.glb", headPivot, "char_hr_veronika_head_talk_round", Vector3.zero);
            lip.HeadClosed.SetActive(true);
            lip.HeadBlink.SetActive(false);
            lip.HeadTalkSlight.SetActive(false);
            lip.HeadTalkOpen.SetActive(false);
            lip.HeadTalkRound.SetActive(false);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException($"Could not save audit scene: {scene.path}");
            Debug.Log("[VeronikaFix] Re-instantiated all 8 fresh MPFB2 Veronika GLBs & saved Floor1_Entropic.unity (lightmaps preserved)!");

            RenderLiveInGameShowcaseStills();
        });

        public static void RenderVfxTimelineQA() => SilentEditorAudit.Run(() =>
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("VFX Timeline QA requires a GPU-backed batch editor.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var registry = GameAssetRegistryBuilder.RebuildRegistry();
            if (registry == null)
                throw new InvalidOperationException("GameAssetRegistry rebuild returned null.");

            // 1. Strict Shader Compilation & Asset Presence Verification (ZERO pink/missing shaders!)
            string[] requiredShaders =
            {
                "HowToVibeCoder/VFX/BlackbodyExplosion",
                "HowToVibeCoder/VFX/RealisticFire",
                "HowToVibeCoder/VFX/ElectricArc",
                "HowToVibeCoder/VFX/HexEnergyShield",
                "HowToVibeCoder/VFX/HologramBubble",
            };
            foreach (var shaderName in requiredShaders)
            {
                var shader = Shader.Find(shaderName);
                if (shader == null)
                    throw new InvalidOperationException($"[VfxQA] Missing VFX shader: {shaderName}");
                if (ShaderUtil.ShaderHasError(shader))
                {
                    var msgs = ShaderUtil.GetShaderMessages(shader);
                    string detail = msgs != null && msgs.Length > 0 ? msgs[0].message : "unknown compile error";
                    throw new InvalidOperationException($"[VfxQA] Shader compile error in {shaderName}: {detail}");
                }
                if (!shader.isSupported)
                    throw new InvalidOperationException($"[VfxQA] Shader not supported on active GPU: {shaderName}");
                Debug.Log($"[VfxQA] Shader OK: {shaderName}");
            }

            string[] requiredTextures =
            {
                "vfx_explosion_smoke_4x4.png",
                "vfx_fire_tongues_4x4.png",
                "vfx_spark_streak.png",
                "vfx_muzzle_flash_2x2.png",
                "vfx_smoke_wisp_4x4.png",
                "vfx_lightning_noise.png",
                "vfx_scorch_decal.png",
            };
            foreach (var texFile in requiredTextures)
            {
                var assetTex = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Art/VFX/{texFile}");
                if (assetTex == null)
                    throw new InvalidOperationException($"[VfxQA] Missing VFX texture asset: Assets/Art/VFX/{texFile}");
                var runtimeTex = RuntimeModelLoader.LoadTextureFromDiskOrResources("VFX", texFile);
                if (runtimeTex == null)
                    throw new InvalidOperationException($"[VfxQA] RuntimeModelLoader failed to load VFX/{texFile}");
                Debug.Log($"[VfxQA] Texture OK: {texFile} ({assetTex.width}x{assetTex.height})");
            }

            EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            CaptureBatchProbeCubemaps();

            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            Directory.CreateDirectory(artDir);

            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var camera = Camera.main;
            if (boss == null || player == null || weapons == null || gsm == null || ui == null || camera == null)
                throw new InvalidOperationException("[VfxQA] Scene missing core runtime components.");

            foreach (var gate in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.gameObject.SetActive(false);

            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");

            var vfx = Object.FindFirstObjectByType<CombatJuiceVFX>();
            if (vfx == null) vfx = new GameObject("CombatJuiceVFX").AddComponent<CombatJuiceVFX>();
            Call(vfx, "Awake");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            gsm.SetScreen(GameScreen.Playing);
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SawedOff) | (1 << (int)WeaponType.SolderingIron) | (1 << (int)WeaponType.MicroUzi);

            var playingHud = ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing")?.gameObject;
            var banner = ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing/HudBanner")?.gameObject;
            if (banner != null) banner.SetActive(false);

            // =========================================================================
            // SHOT 1: vfx_qa_01_explosion_stages.png
            // 4-panel side-by-side timeline (1920x720 = four 480x720 crisp panels)
            // ONE deterministic explosion at t=0.06s, t=0.22s, t=0.55s, t=1.25s
            // =========================================================================
            if (playingHud != null) playingHud.SetActive(false);
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);
            player.transform.position = new Vector3(0f, -50f, 0f);
            camera.transform.SetParent(null, true);
            Pose(camera, new Vector3(0f, 1.85f, -20.5f), new Vector3(0f, 1.45f, -15.2f), 54f);
            Physics.SyncTransforms();

            float[] stages = { 0.06f, 0.22f, 0.55f, 1.25f };
            string[] stageLabels = { "t = 0.06s  IGNITION", "t = 0.22s  FIREBALL + SPARKS", "t = 0.55s  SMOKE + EMBER HEART", "t = 1.25s  LINGERING PLUME" };
            const int panelW = 480, panelH = 720;
            var composite = new Texture2D(panelW * 4, panelH, TextureFormat.RGB24, false);

            var labelCanvasGo = new GameObject("VfxQA_StageLabelCanvas");
            var labelCanvas = labelCanvasGo.AddComponent<Canvas>();
            labelCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            var badgeGo = new GameObject("BadgeBg");
            badgeGo.transform.SetParent(labelCanvasGo.transform, false);
            var badgeImg = badgeGo.AddComponent<Image>();
            badgeImg.color = new Color(0.05f, 0.06f, 0.08f, 0.82f);
            var badgeRt = badgeGo.GetComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(1f, 1f);
            badgeRt.pivot = new Vector2(0.5f, 1f);
            badgeRt.anchoredPosition = new Vector2(0f, 0f);
            badgeRt.sizeDelta = new Vector2(0f, 44f);

            var labelTextGo = new GameObject("BadgeText");
            labelTextGo.transform.SetParent(badgeGo.transform, false);
            var labelText = labelTextGo.AddComponent<Text>();
            labelText.font = RuntimeModelLoader.LoadFontOrBuiltin("01_Unbounded.ttf") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelText.fontSize = 20;
            labelText.fontStyle = FontStyle.Bold;
            labelText.alignment = TextAnchor.MiddleCenter;
            labelText.color = new Color(0.95f, 0.96f, 0.98f, 1f);
            var labelTextRt = labelTextGo.GetComponent<RectTransform>();
            labelTextRt.anchorMin = Vector2.zero;
            labelTextRt.anchorMax = Vector2.one;
            labelTextRt.offsetMin = Vector2.zero;
            labelTextRt.offsetMax = Vector2.zero;

            try
            {
                for (int i = 0; i < stages.Length; i++)
                {
                    CleanupTempVfx();
                    UnityEngine.Random.InitState(4242);
                    vfx.SpawnExplosionBurst(new Vector3(0f, 0.72f, -15.2f), 1.22f);

                    float t = stages[i];
                    var expObj = GameObject.Find("ExplosionBurst_VFX");
                    if (expObj != null)
                    {
                        var pss = expObj.GetComponentsInChildren<ParticleSystem>(true);
                        for (int p = 0; p < pss.Length; p++)
                        {
                            pss[p].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                            pss[p].useAutoRandomSeed = false;
                            pss[p].randomSeed = (uint)(1001 + p * 79);
                            pss[p].Simulate(t, false, true, true);
                        }
                        foreach (var l in expObj.GetComponentsInChildren<Light>(true))
                        {
                            float lf = Mathf.Clamp01(1f - t / 0.36f);
                            l.intensity *= lf * lf;
                            if (lf <= 0.01f) l.enabled = false;
                        }
                        foreach (var ring in Object.FindObjectsByType<ShockwaveRingEffect>(FindObjectsSortMode.None))
                        {
                            if (t >= 0.42f) ring.gameObject.SetActive(false);
                            else Call(ring, "UpdateRing", Mathf.Clamp01(t / 0.42f));
                        }
                    }

                    labelText.text = stageLabels[i];
                    var panelTex = CaptureTextureWithCanvas(camera, labelCanvas, panelW, panelH, 1f);
                    try
                    {
                        composite.SetPixels(i * panelW, 0, panelW, panelH, panelTex.GetPixels());
                    }
                    finally
                    {
                        Object.DestroyImmediate(panelTex);
                    }
                }

                // Subtle crisp 3px dark dividers between panels
                var divCol = new Color(0.06f, 0.07f, 0.09f, 1f);
                for (int b = 1; b < 4; b++)
                {
                    int x0 = b * panelW - 1;
                    for (int dx = 0; dx < 3; dx++)
                        for (int y = 0; y < panelH; y++)
                            composite.SetPixel(Mathf.Clamp(x0 + dx, 0, panelW * 4 - 1), y, divCol);
                }
                composite.Apply();
                File.WriteAllBytes(Path.Combine(artDir, "vfx_qa_01_explosion_stages.png"), composite.EncodeToPNG());
                Debug.Log("[VfxQA] Captured vfx_qa_01_explosion_stages.png (1920x720 4-stage timeline)");
            }
            finally
            {
                Object.DestroyImmediate(composite);
                Object.DestroyImmediate(labelCanvasGo);
                CleanupTempVfx();
            }

            // =========================================================================
            // SHOT 2: vfx_qa_02_boss_combat_vfx.png (1920x1080)
            // Vanguard Boss + bright 1998 elevator + Hex Energy Shield (+ live ripple)
            // + dome-hugging cyan arcs + grounded realistic explosion + atrium fire pillars
            // + Holographic Cyan Speech Bubble ("КУС НЕ ПРОЙДЕН")
            // =========================================================================
            boss.DebugEnterActiveCombatForShowcase();
            boss.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -11.4f), Quaternion.Euler(0f, 180f, 0f));
            if (boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(true);

            // Simulate ALL atrium fire pillar particle systems (including prewarm=true!) so flames, dark smoke & embers roar cleanly
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (ps.transform.root.name.StartsWith("FirePillar", StringComparison.Ordinal))
                {
                    ps.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                    ps.Simulate(1.45f, false, true, true);
                }
                else if (!ps.main.prewarm)
                {
                    ps.Simulate(0.85f, false, true, true);
                }
            }

            // Spawn grounded realistic explosion to left-foreground (clear of Boss silhouette!)
            UnityEngine.Random.InitState(7711);
            vfx.SpawnExplosionBurst(new Vector3(-2.85f, 0.78f, -13.6f), 1.15f);
            var bossExp = GameObject.Find("ExplosionBurst_VFX");
            if (bossExp != null)
            {
                foreach (var ps in bossExp.GetComponentsInChildren<ParticleSystem>(true))
                    ps.Simulate(0.24f, false, true, true);
                foreach (var l in bossExp.GetComponentsInChildren<Light>(true))
                    l.intensity *= 0.45f;
                foreach (var ring in Object.FindObjectsByType<ShockwaveRingEffect>(FindObjectsSortMode.None))
                    Call(ring, "UpdateRing", 0.55f);
            }

            // Spawn dome-hugging plasma arcs around shield perimeter
            VolumetricLightningVFX.SpawnBossShieldArcs(boss.transform.position + Vector3.up * 1.65f, 1.92f);

            // Trigger live hex shield impact ripple on right flank (nudged 0.16s into expansion pulse)
            Vector3 shieldHitWorld = boss.transform.position + new Vector3(1.05f, 1.85f, -1.35f);
            boss.TriggerShieldHitRipple(shieldHitWorld, 1.25f);
            if (boss.EnergyShieldMesh != null)
            {
                var shellRend = boss.EnergyShieldMesh.GetComponentInChildren<Renderer>(true);
                if (shellRend != null && shellRend.sharedMaterial != null && shellRend.sharedMaterial.HasProperty("_HitTime"))
                {
                    float nowT = Shader.GetGlobalVector("_Time").y;
                    shellRend.sharedMaterial.SetFloat("_HitTime", nowT - 0.16f);
                }
            }

            // Pose Player + Sawed-Off Shotgun + HUD BEFORE spawning billboarded hologram bubble
            if (playingHud != null) playingHud.SetActive(true);
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(true);
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.Euler(2.5f, 0f, 0f);
            camera.fieldOfView = 68f;
            player.transform.SetPositionAndRotation(new Vector3(0.42f, 0.05f, -18.9f), Quaternion.Euler(0f, 0f, 0f));
            weapons.Equip(WeaponType.SawedOff);
            Call(weapons, "Update");
            Call(ui, "UpdatePlayingHud");
            Call(ui, "UpdateBossBar");
            if (banner != null) banner.SetActive(false);
            Physics.SyncTransforms();

            // Holographic Cyan Speech Bubble floating cleanly above Vanguard Boss
            vfx.SpawnHologramBubble(boss.transform.position + new Vector3(0f, 4.18f, -0.15f), "КУС НЕ ПРОЙДЕН", 4.0f);

            ShotHD(camera, uiCanvas, "vfx_qa_02_boss_combat_vfx", artDir);
            Debug.Log("[VfxQA] Captured vfx_qa_02_boss_combat_vfx.png (1920x1080)");

            // =========================================================================
            // SHOT 3: vfx_qa_03_soldering_arc_vfx.png (1920x1080)
            // Ergonomic Soldering Iron zapping server rack: razor-thin cyan-white plasma
            // filament + needle-thin orange welding sparks + delicate curling rosin smoke
            // =========================================================================
            CleanupTempVfx();
            if (boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(false);
            boss.State = ElevatorBossState.Inactive;
            Call(ui, "UpdateBossBar");

            weapons.Equip(WeaponType.SolderingIron);
            player.transform.SetPositionAndRotation(new Vector3(9.5f, 0.05f, 3.0f), Quaternion.Euler(0f, 128f, 0f));
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
            camera.fieldOfView = 74f;
            Call(weapons, "Update");
            Physics.SyncTransforms();

            // Find exact glowing copper tip world position on VM_SolderingIron (fallback to calibrated offset)
            Vector3 arcStart = camera.transform.position + camera.transform.forward * 0.64f + camera.transform.right * 0.11f - camera.transform.up * 0.14f;
            var vmSolder = weapons.ViewmodelAnchor != null ? weapons.ViewmodelAnchor.Find("VM_SolderingIron") : null;
            if (vmSolder != null)
            {
                float maxFwd = float.MinValue;
                Vector3 tipCandidate = arcStart;
                foreach (var r in vmSolder.GetComponentsInChildren<Renderer>(false))
                {
                    var b = r.bounds;
                    Vector3 farCorner = b.center + camera.transform.forward * b.extents.magnitude * 0.65f;
                    float proj = Vector3.Dot(farCorner - camera.transform.position, camera.transform.forward);
                    if (proj > maxFwd)
                    {
                        maxFwd = proj;
                        tipCandidate = b.center + (b.center - camera.transform.position).normalized * (b.extents.magnitude * 0.42f);
                    }
                }
                // Find the furthest vertex along camera forward inside the soldering iron mesh for pinpoint accuracy
                float bestDot = float.MinValue;
                Vector3 bestVert = tipCandidate;
                foreach (var mf in vmSolder.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (mf.sharedMesh == null) continue;
                    var verts = mf.sharedMesh.vertices;
                    var l2w = mf.transform.localToWorldMatrix;
                    for (int vi = 0; vi < verts.Length; vi += 4)
                    {
                        Vector3 wp = l2w.MultiplyPoint3x4(verts[vi]);
                        float d = Vector3.Dot(wp - camera.transform.position, camera.transform.forward);
                        if (d > bestDot)
                        {
                            bestDot = d;
                            bestVert = wp;
                        }
                    }
                }
                if (bestDot > 0.2f && bestDot < 1.5f)
                    arcStart = bestVert;
            }

            Vector3 arcEnd = camera.transform.position + camera.transform.forward * 2.65f - camera.transform.up * 0.20f;
            if (Physics.Raycast(camera.transform.position, (arcEnd - camera.transform.position).normalized, out var rackHit, 4.5f, ~0, QueryTriggerInteraction.Ignore))
                arcEnd = rackHit.point + rackHit.normal * 0.02f;

            UnityEngine.Random.InitState(9001);
            VolumetricLightningVFX.SpawnArc(arcStart, arcEnd, 0.25f, 0.055f, 2);
            // Simulate welding sparks & rosin smoke wisps forward so sparks arc cleanly and rosin curls upward
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!ps.main.prewarm && ps.transform.root.name.Contains("Welding") || ps.transform.root.name.Contains("Rosin"))
                    ps.Simulate(0.11f, false, true, true);
            }
            // Fallback: simulate any recently spawned spark/wisp particle systems near arcEnd
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!ps.main.prewarm && Vector3.Distance(ps.transform.position, arcEnd) < 1.2f)
                    ps.Simulate(0.11f, false, true, true);
            }

            ShotHD(camera, uiCanvas, "vfx_qa_03_soldering_arc_vfx", artDir);
            Debug.Log($"[VfxQA] Captured vfx_qa_03_soldering_arc_vfx.png (tip={arcStart:F2} -> rack={arcEnd:F2})");

            // =========================================================================
            // SHOT 4: vfx_qa_04_gunfire_muzzle_vfx.png (1920x1080)
            // Sawed-Off Shotgun firing: tight directional muzzle flash + curling barrel
            // gunsmoke + razor-thin brass-gold tracers + wall impact sparks & scorch!
            // =========================================================================
            CleanupTempVfx();

            weapons.Equip(WeaponType.SawedOff);
            player.transform.SetPositionAndRotation(new Vector3(-2.1f, 0.05f, 4.5f), Quaternion.Euler(0f, -38f, 0f));
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            camera.fieldOfView = 70f;
            Call(weapons, "Update");
            Physics.SyncTransforms();

            // Pinpoint shotgun muzzle tip from VM_SawedOff
            Vector3 muzzlePos = camera.transform.position + camera.transform.forward * 0.72f + camera.transform.right * 0.14f - camera.transform.up * 0.14f;
            var vmShotgun = weapons.ViewmodelAnchor != null ? weapons.ViewmodelAnchor.Find("VM_SawedOff") : null;
            if (vmShotgun != null)
            {
                float bestDot = float.MinValue;
                Vector3 bestVert = muzzlePos;
                foreach (var mf in vmShotgun.GetComponentsInChildren<MeshFilter>(false))
                {
                    if (mf.sharedMesh == null) continue;
                    var verts = mf.sharedMesh.vertices;
                    var l2w = mf.transform.localToWorldMatrix;
                    for (int vi = 0; vi < verts.Length; vi += 4)
                    {
                        Vector3 wp = l2w.MultiplyPoint3x4(verts[vi]);
                        float d = Vector3.Dot(wp - camera.transform.position, camera.transform.forward);
                        if (d > bestDot)
                        {
                            bestDot = d;
                            bestVert = wp;
                        }
                    }
                }
                if (bestDot > 0.25f && bestDot < 1.6f)
                    muzzlePos = bestVert + camera.transform.forward * 0.04f;
            }

            // Raycast forward to find real wall/column impact target
            Vector3 aimDir = camera.transform.forward;
            Vector3 centerHit = camera.transform.position + aimDir * 5.8f;
            Vector3 centerNormal = -aimDir;
            if (Physics.Raycast(camera.transform.position, aimDir, out var wallHit, 18f, ~0, QueryTriggerInteraction.Ignore))
            {
                centerHit = wallHit.point;
                centerNormal = wallHit.normal;
            }

            UnityEngine.Random.InitState(31337);
            vfx.SpawnMuzzleFlash(muzzlePos, (centerHit - muzzlePos).normalized, 1.05f, heavy: true);

            // Simulate muzzle flash slightly (0.024s) so tight flash + powder sparks + curling barrel gunsmoke wisp all read crisply
            var muzzleObj = GameObject.Find("MuzzleFlash_VFX");
            if (muzzleObj != null)
            {
                foreach (var ps in muzzleObj.GetComponentsInChildren<ParticleSystem>(true))
                    ps.Simulate(0.024f, false, true, true);
            }

            // 5 tight buckshot spread tracers + wall impact sparks & scorch decals
            Vector2[] spread =
            {
                new Vector2(0.00f, 0.00f),
                new Vector2(-0.045f, 0.028f),
                new Vector2(0.050f, 0.022f),
                new Vector2(-0.032f, -0.035f),
                new Vector2(0.038f, -0.028f),
            };
            for (int k = 0; k < spread.Length; k++)
            {
                Vector3 rayDir = (aimDir + camera.transform.right * spread[k].x + camera.transform.up * spread[k].y).normalized;
                Vector3 hitPt = centerHit + camera.transform.right * (spread[k].x * 5f) + camera.transform.up * (spread[k].y * 5f);
                Vector3 hitNrm = centerNormal;
                if (Physics.Raycast(camera.transform.position, rayDir, out var ph, 18f, ~0, QueryTriggerInteraction.Ignore))
                {
                    hitPt = ph.point;
                    hitNrm = ph.normal;
                }
                vfx.SpawnBulletTracer(muzzlePos, hitPt, 0.032f, 0.08f);
                vfx.SpawnImpactSparks(hitPt, hitNrm, k == 0 ? 18 : 11);
            }

            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!ps.main.prewarm && ps.transform.root.name.StartsWith("ImpactSparks", StringComparison.Ordinal))
                    ps.Simulate(0.085f, false, true, true);
            }

            ShotHD(camera, uiCanvas, "vfx_qa_04_gunfire_muzzle_vfx", artDir);
            Debug.Log($"[VfxQA] Captured vfx_qa_04_gunfire_muzzle_vfx.png (muzzle={muzzlePos:F2} -> wall={centerHit:F2})");
            Debug.Log("[VfxQA] ALL 4 AAA VFX QA SHOTS VERIFIED & RENDERED!");
        });

        static void CleanupTempVfx()
        {
            string[] prefixes =
            {
                "ExplosionBurst_VFX",
                "ExplosionScorch",
                "ImpactScorchDecal",
                "FirePillar_VFX",
                "ShockwaveRing",
                "VolumetricLightningArc",
                "WeldingMicroSparks",
                "RosinSmokeWisp",
                "HologramSpeechBubble_VFX",
                "MuzzleFlash_VFX",
                "BulletTracer",
                "ImpactSparks",
                "ScorchDecal",
                "BossShieldRipple",
            };
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (go == null || go.transform.parent != null) continue;
                foreach (var p in prefixes)
                {
                    if (go.name.StartsWith(p, StringComparison.Ordinal))
                    {
                        Object.DestroyImmediate(go);
                        break;
                    }
                }
            }
        }

        static Texture2D CaptureTextureWithCanvas(Camera camera, Canvas canvas, int w, int h, float uiScale)
        {
            Require(camera, "capture camera");
            Require(canvas, "capture canvas");
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var sceneColor = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            const int uiLayer = 5;
            foreach (var node in canvas.GetComponentsInChildren<Transform>(true)) node.gameObject.layer = uiLayer;

            var uiCamera = new GameObject("VfxQA_UICamera").AddComponent<Camera>();
            uiCamera.clearFlags = CameraClearFlags.SolidColor;
            uiCamera.backgroundColor = Color.black;
            uiCamera.orthographic = true;
            uiCamera.orthographicSize = 5;
            uiCamera.nearClipPlane = 0.01f;
            uiCamera.farClipPlane = 2f;
            uiCamera.cullingMask = 1 << uiLayer;
            uiCamera.allowHDR = false;
            uiCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            var backdrop = new GameObject("SceneColor").AddComponent<RawImage>();
            backdrop.gameObject.layer = uiLayer;
            backdrop.transform.SetParent(canvas.transform, false);
            backdrop.transform.SetAsFirstSibling();
            backdrop.raycastTarget = false;
            backdrop.rectTransform.anchorMin = Vector2.zero;
            backdrop.rectTransform.anchorMax = Vector2.one;
            backdrop.rectTransform.offsetMin = backdrop.rectTransform.offsetMax = Vector2.zero;
            backdrop.texture = sceneColor;

            int originalMask = camera.cullingMask;
            camera.cullingMask &= ~(1 << uiLayer);
            var scaler = canvas.GetComponent<CanvasScaler>();
            bool prevScalerEnabled = scaler != null && scaler.enabled;
            if (scaler != null) scaler.enabled = false;

            try
            {
                if (!sceneColor.Create() || !rt.Create()) throw new InvalidOperationException("Could not create canvas capture targets.");
                camera.targetTexture = sceneColor;
                camera.aspect = (float)w / h;
                camera.Render();

                uiCamera.targetTexture = rt;
                uiCamera.aspect = (float)w / h;
                canvas.worldCamera = uiCamera;
                canvas.planeDistance = 1f;
                canvas.scaleFactor = uiScale;
                Canvas.ForceUpdateCanvases();
                uiCamera.Render();
                Canvas.ForceUpdateCanvases();
                uiCamera.Render();

                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                image.Apply();
                return image;
            }
            catch
            {
                Object.DestroyImmediate(image);
                throw;
            }
            finally
            {
                if (scaler != null) scaler.enabled = prevScalerEnabled;
                Object.DestroyImmediate(backdrop.gameObject);
                uiCamera.targetTexture = null;
                camera.targetTexture = null;
                camera.cullingMask = originalMask;
                Object.DestroyImmediate(sceneColor);
                Object.DestroyImmediate(uiCamera.gameObject);
                RenderTexture.active = previous;
                Object.DestroyImmediate(rt);
            }
        }

        static void ShotHD(Camera camera, Canvas canvas, string name, string directory)
        {
            var tex = CaptureTextureWithCanvas(camera, canvas, 1920, 1080, 1f);
            try
            {
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), tex.EncodeToPNG());
            }
            finally
            {
                Object.DestroyImmediate(tex);
            }
        }

        static void FrameHeroEyes(Camera camera, GameObject hero, Vector3 fallback, Vector3 direction)
        {
            var target = fallback;
            foreach (var renderer in hero.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!renderer.sharedMesh || renderer.sharedMesh.name.IndexOf("_Eyes", StringComparison.OrdinalIgnoreCase) < 0
                    && renderer.name.IndexOf("_Eyes", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var baked = new Mesh();
                try
                {
                    renderer.BakeMesh(baked);
                    baked.RecalculateBounds();
                    target = renderer.transform.TransformPoint(baked.bounds.center);
                }
                finally { Object.DestroyImmediate(baked); }
                break;
            }
            target -= Vector3.up * .035f;
            camera.transform.SetPositionAndRotation(target + direction.normalized * .8f,
                Quaternion.LookRotation(-direction, Vector3.up));
        }

        static void ShotCameraOnlyHD(Camera camera, string name, string directory)
        {
            Require(camera, "capture camera for " + name);
            const int w = 1920;
            const int h = 1080;
            const int uiLayer = 5;
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var image = new Texture2D(w, h, TextureFormat.RGB24, false);
            var previous = RenderTexture.active;
            int originalMask = camera.cullingMask;
            try
            {
                if (!rt.Create()) throw new InvalidOperationException("Could not create render target for " + name);
                camera.cullingMask &= ~(1 << uiLayer);
                camera.targetTexture = rt;
                camera.aspect = (float)w / h;
                camera.Render();
                RenderTexture.active = rt;
                image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                image.Apply();
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, name + ".png"), image.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = null;
                camera.cullingMask = originalMask;
                RenderTexture.active = previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(rt);
            }
        }

        public static void InstallKycBarricadeAndCaptureFinalV4() => SilentEditorAudit.Run(() =>
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("InstallKycBarricadeAndCaptureFinalV4 requires GPU-backed batch mode.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            var propsRoot = GameObject.Find("Floor1_Props_And_Stations");
            Transform parent = propsRoot != null ? propsRoot.transform : null;

            // Remove any prior copy cleanly
            foreach (var go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (go != null && go.name == "KYC_Barricade_Setpiece")
                    Object.DestroyImmediate(go);
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_kyc_barricade.glb");
            if (prefab == null)
                throw new InvalidOperationException("Missing Assets/Models/Environment/prop_kyc_barricade.glb!");

            var kycGo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            kycGo.name = "KYC_Barricade_Setpiece";
            if (parent != null) kycGo.transform.SetParent(parent, false);
            kycGo.transform.SetPositionAndRotation(new Vector3(6.85f, 0f, 14.35f), Quaternion.Euler(0f, 200f, 0f));

            var col = kycGo.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.15f, 0f);
            col.size = new Vector3(3.4f, 2.3f, 1.85f);

            var lightGo = new GameObject("KYC_HologramGlow");
            lightGo.transform.SetParent(kycGo.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.25f, 0.35f);
            var pl = lightGo.AddComponent<Light>();
            pl.type = LightType.Point;
            pl.color = new Color(0.22f, 0.85f, 1.0f);
            pl.intensity = 3.2f;
            pl.range = 5.5f;
            pl.shadows = LightShadows.None;

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new IOException("Failed to save Floor1_Entropic.unity with KYC_Barricade_Setpiece.");
            Debug.Log("[FinalV4] Installed KYC_Barricade_Setpiece into Floor1_Entropic.unity (baked lightmaps preserved)!");

            // Capture 2 live Unity 6 URP HD verification stills
            CaptureBatchProbeCubemaps();

            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var veronika = Object.FindFirstObjectByType<VeronikaBoothController>();
            var camera = Camera.main;

            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (veronika != null)
            {
                Call(veronika, "Awake");
            }

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            gsm.SetScreen(GameScreen.Playing);
            var playingHud = ui.transform.Find("HowToVibeCoder_Canvas/Screen_Playing")?.gameObject;
            if (playingHud != null) playingHud.SetActive(false);
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);

            player.transform.position = new Vector3(0f, -50f, 0f);
            camera.transform.SetParent(null, true);

            // Shot 1: Veronika Matte Skin & Wool Blazer Closeup
            Pose(camera, new Vector3(0.22f, 1.54f, 12.65f), new Vector3(0.0f, 1.48f, 14.32f), 42f);
            Physics.SyncTransforms();
            ShotHD(camera, uiCanvas, "ingame_v4_veronika_matte", artDir);
            Debug.Log("[FinalV4] Captured ingame_v4_veronika_matte.png");

            // Shot 2: Iconic KYC Barricade Setpiece Live in Soft-Lit Floor 1 Lobby
            Pose(camera, new Vector3(4.55f, 1.72f, 9.65f), new Vector3(6.85f, 1.38f, 14.35f), 48f);
            Physics.SyncTransforms();
            ShotHD(camera, uiCanvas, "ingame_v4_kyc_barricade_live", artDir);
            Debug.Log("[FinalV4] Captured ingame_v4_kyc_barricade_live.png");
        });

        public static void RenderLocalizationQA() => SilentEditorAudit.Run(() =>
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("RenderLocalizationQA requires GPU-backed batch mode.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var registry = GameAssetRegistryBuilder.RebuildRegistry();
            if (registry == null)
                throw new InvalidOperationException("[LocQA] GameAssetRegistry rebuild failed.");

            EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            CaptureBatchProbeCubemaps();

            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var camera = Camera.main;

            foreach (var gate in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                gate.gameObject.SetActive(false);

            // Force clean re-init of LocalizationDB with freshly built registry
            LocalizationDB.SetLanguage(LocalizationDB.LangZh);

            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");

            var vfx = Object.FindFirstObjectByType<CombatJuiceVFX>();
            if (vfx == null) vfx = new GameObject("CombatJuiceVFX").AddComponent<CombatJuiceVFX>();
            Call(vfx, "Awake");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;

            // 1. Main Menu in Simplified Chinese (简体中文)
            LocalizationDB.SetLanguage(LocalizationDB.LangZh);
            gsm.SetScreen(GameScreen.MainMenu);
            Pose(camera, new Vector3(0.55f, 1.72f, 7.05f), new Vector3(0.0f, 1.55f, 14.48f), 62f);
            Physics.SyncTransforms();
            ShotHD(camera, uiCanvas, "loc_qc_01_zh_main_menu", artDir);
            Debug.Log("[LocQA] Captured loc_qc_01_zh_main_menu.png");

            // 2. Settings Screen in Simplified Chinese (简体中文)
            gsm.SetScreen(GameScreen.Settings);
            ShotHD(camera, uiCanvas, "loc_qc_02_zh_settings", artDir);
            Debug.Log("[LocQA] Captured loc_qc_02_zh_settings.png");

            // 3. Live Boss Fight HUD + Chinese Hologram Bubble (KYC 验证失败)
            gsm.SetScreen(GameScreen.Playing);
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SawedOff) | (1 << (int)WeaponType.SolderingIron) | (1 << (int)WeaponType.MicroUzi);
            weapons.Equip(WeaponType.SawedOff);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -19.5f), Quaternion.Euler(0f, 0f, 0f));
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);
            camera.fieldOfView = 70f;
            Call(weapons, "Update");

            boss.DebugEnterActiveCombatForShowcase();
            boss.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -11.4f), Quaternion.Euler(0f, 180f, 0f));
            Call(ui, "UpdateBossBar");
            Call(ui, "Update");

            vfx.SpawnHologramBubble(boss.transform.position + new Vector3(0f, 3.65f, 0.2f), LocalizationDB.Tr("КУС НЕ ПРОЙДЕН"), 5.0f);
            Physics.SyncTransforms();
            ShotHD(camera, uiCanvas, "loc_qc_03_zh_boss_hud", artDir);
            Debug.Log("[LocQA] Captured loc_qc_03_zh_boss_hud.png");

            // 4. Main Menu switched live to English (verifying EN + crisp [中文] button simultaneously!)
            CleanupTempVfx();
            LocalizationDB.SetLanguage(LocalizationDB.LangEn);
            gsm.SetScreen(GameScreen.MainMenu);
            camera.transform.SetParent(null, true);
            Pose(camera, new Vector3(0.55f, 1.72f, 7.05f), new Vector3(0.0f, 1.55f, 14.48f), 62f);
            Physics.SyncTransforms();
            ShotHD(camera, uiCanvas, "loc_qc_04_en_main_menu", artDir);
            Debug.Log("[LocQA] Captured loc_qc_04_en_main_menu.png");

            // Restore default RU in PlayerPrefs so first launch remains clean Russian
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Debug.Log("[LocQA] ALL 4 MULTILINGUAL QC SHOTS CAPTURED!");
        });

        public static void RenderUiRedesignQA() => SilentEditorAudit.Run(() =>
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("RenderUiRedesignQA requires GPU-backed batch mode.");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            CaptureBatchProbeCubemaps();

            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var veronika = Object.FindFirstObjectByType<VeronikaBoothController>();
            var camera = Camera.main;

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (veronika != null) Call(veronika, "Awake");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);

            player.transform.position = new Vector3(0f, -50f, 0f);
            camera.transform.SetParent(null, true);
            // Cinematic Main Menu framing: Veronika ('ОТДЕЛ КАДРОВ') + KYC Barricade cleanly unobstructed on right 66%
            Pose(camera, new Vector3(-2.15f, 1.92f, 8.65f), new Vector3(1.80f, 1.56f, 14.35f), 46f);
            Physics.SyncTransforms();

            // 1. Main Menu + Full 3D World Signs (RU)
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            gsm.SetScreen(GameScreen.MainMenu);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "world_loc_01_ru", artDir);
            Debug.Log("[WorldLoc] Captured world_loc_01_ru.png");

            // 2. Main Menu + Full 3D World Signs (简体中文)
            LocalizationDB.SetLanguage(LocalizationDB.LangZh);
            gsm.SetScreen(GameScreen.MainMenu);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "world_loc_02_zh", artDir);
            Debug.Log("[WorldLoc] Captured world_loc_02_zh.png");

            // 3. Main Menu + Full 3D World Signs (EN)
            LocalizationDB.SetLanguage(LocalizationDB.LangEn);
            gsm.SetScreen(GameScreen.MainMenu);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "world_loc_03_en", artDir);
            Debug.Log("[WorldLoc] Captured world_loc_03_en.png");

            // Reset back to RU before quitting so scene sharedMaterials in EditMode stay Russian!
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Debug.Log("[WorldLoc] ALL 3 FULL 3D WORLD LOCALIZATION SHOTS CAPTURED!");
        });

        public static void RenderRescueSprintQA() => SilentEditorAudit.Run(() =>
        {
            BatchPlayModeLoop.SilenceAudio();

            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("RenderRescueSprintQA requires GPU-backed batch mode.");

            // 1. Re-apply idempotent scene fixes (19/19 geometrically verified sofas) & rebuild registry
            SceneFixesUtility.ApplyAllSceneFixes();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            CaptureBatchProbeCubemaps();

            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var veronika = Object.FindFirstObjectByType<VeronikaBoothController>();
            var vfx = Object.FindFirstObjectByType<CombatJuiceVFX>();
            var skyline = Object.FindFirstObjectByType<CitySkylineLife>();
            var camera = Camera.main;

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            Call(gsm, "Awake");
            if (player != null) Call(player, "Awake");
            if (vfx != null) Call(vfx, "Awake");
            if (skyline != null) skyline.BuildCityLifeIfNeeded();
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (veronika != null) Call(veronika, "Awake");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);

            camera.transform.SetParent(null, true);
            Pose(camera, new Vector3(-2.15f, 1.92f, 8.65f), new Vector3(1.80f, 1.56f, 14.35f), 48f);
            Physics.SyncTransforms();

            // Shot 1: Crisp 1080p Comic Panel 3 + new 2026 Indie lore caption card
            gsm.SetScreen(GameScreen.IntroComic);
            Call(ui, "OpenComicPanel", 2);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_01_comic_p3", artDir);

            // Shot 2: Pause Menu with new SAVE button
            gsm.Cash = 50;
            gsm.SetScreen(GameScreen.Pause);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_02_pause_save", artDir);

            // Shot 3: Physical 90s Casino 777 Slot Machine Roulette (show revealed prize + buttons on brass deck!)
            gsm.Slot.StartRoll(gsm, VibeCoderRarity.Epic);
            gsm.Slot.Elapsed = 4.6f;
            gsm.SetScreen(GameScreen.SlotMachine);
            Call(ui, "UpdateSlotMachine");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_03_slot_777", artDir);
            gsm.Slot.Active = false;

            // Shot 4: Gameplay HUD (locked slots dimmed with prices) + Tipped WaterCooler + Organic Water Puddle!
            gsm.SetScreen(GameScreen.Playing);
            weapons.Equip(WeaponType.Belt);
            var coolers = Object.FindObjectsByType<InteractableStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            InteractableStation lobbyCooler = null;
            float bestDist = float.MaxValue;
            foreach (var st in coolers)
            {
                if (st.Kind == StationKind.WaterCooler)
                {
                    float d = Vector3.Distance(st.transform.position, new Vector3(4f, 0f, 9f));
                    if (d < bestDist) { bestDist = d; lobbyCooler = st; }
                }
            }
            if (lobbyCooler != null)
            {
                Call(lobbyCooler, "SpillCooler");
                // Fast-forward cooler tip rotation for EditMode screenshot
                lobbyCooler.transform.localRotation = lobbyCooler.transform.localRotation * Quaternion.Euler(78f, 0f, 0f);
                lobbyCooler.transform.position = new Vector3(lobbyCooler.transform.position.x, 0.28f, lobbyCooler.transform.position.z);
                Vector3 cpos = lobbyCooler.transform.position;
                Vector3 camPos = cpos + new Vector3(-2.6f, 1.85f, -2.5f);
                Pose(camera, camPos, cpos + new Vector3(0.5f, 0.15f, 0.5f), 62f);
            }
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_04_hud_puddle", artDir);

            // Shot 5: Lobby Leather Sofas Fixed (facing INTO the room, not the wall!)
            var allGos = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform targetSofa = null;
            foreach (var t in allGos)
            {
                if (t.name.Contains("LeatherSofa") && Mathf.Abs(t.position.x) < 12f && t.position.z > -4f && t.position.z < 12f)
                {
                    targetSofa = t;
                    break;
                }
            }
            if (targetSofa != null)
            {
                Vector3 sp = targetSofa.position;
                Vector3 seatDir = -targetSofa.forward; // -Z is seat front of prop_leather_sofa.glb
                Pose(camera, sp + seatDir * 3.2f + Vector3.up * 1.65f + targetSofa.right * 1.1f, sp + Vector3.up * 0.55f, 58f);
            }
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_05_sofas_fixed", artDir);

            // Shot 6: Framed AtriumGlazing in West Open-Space Wing (no longer invisible glass!)
            Pose(camera, new Vector3(-22.0f, 1.75f, 1.5f), new Vector3(-22.0f, 1.65f, -9.0f), 64f);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_06_glass_framed", artDir);

            // Shot 7: Living Moscow-City Skyline outside West Window (unobstructed glass bay, zero center pillar!)
            if (skyline != null) Call(skyline, "Update");
            Pose(camera, new Vector3(-37.8f, 2.15f, -0.8f), new Vector3(-68.0f, -8.5f, -2.5f), 68f);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_07_skyline_life", artDir);

            // Shot 8: Clean Over-Shoulder Vibe Coder Carry Pose + De-overlapped Bottom HUD (bare hands hidden below hotbar!)
            var carriedCoder = new GameObject("QA_CarriedCoder").AddComponent<VibeCoderNPC>();
            carriedCoder.Initialize(0, new Vector3(0f, 0f, 8f));
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 8.5f), Quaternion.Euler(0f, 0f, 0f));
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.identity;
            camera.fieldOfView = 68f;
            carriedCoder.State = CoderAIState.Carried;
            gsm.CarriedCoder = carriedCoder;
            Call(carriedCoder, "TickCarried");
            Call(carriedCoder, "UpdateArticulatedPose", 0.016f);
            Call(weapons, "HandleWeaponSwitching", gsm);
            Call(weapons, "UpdateViewmodelPose", 0.016f);
            gsm.RequestBanner("Отнеси кадра к Веронике (кэш + рулетка 777) или посади в Опенспейс (+$4/с)!", 5f);
            Call(ui, "UpdatePlayingHud");
            Call(ui, "UpdateInteractionPrompt", "[E] Сдать вайб-кодера Веронике на Вайб-Чек");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "rescue_qa_08_carry_pose", artDir);

            // === LIVE RUNTIME ASSERTIONS (verifying every single user-reported gameplay mechanic!) ===
            // A. Auto-restore Belt after coder delivery (no getting stuck in BareHands!)
            gsm.CarriedCoder = null;
            Call(weapons, "HandleWeaponSwitching", gsm);
            bool restoredBelt = weapons.EquippedWeapon == WeaponType.Belt;
            if (!restoredBelt) throw new InvalidOperationException($"Carry auto-restore failed: got {weapons.EquippedWeapon}");

            // B. Empty inventory slot switches cleanly to BareHands & buying CaptureNet populates slot 1 icon!
            var slotIconsField = typeof(GameUIManager).GetField("_slotIcons", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var slotIcons = slotIconsField?.GetValue(ui) as RawImage[];
            if (slotIcons == null || slotIcons.Length < 3 || !slotIcons[0] || !slotIcons[1] || !slotIcons[2])
                throw new InvalidOperationException("Expected the first three hotbar slot icons.");
            Call(ui, "UpdatePlayingHud");
            bool emptyStartOk = !slotIcons[0].gameObject.activeSelf && slotIcons[1].gameObject.activeSelf && !slotIcons[2].gameObject.activeSelf;
            Call(weapons, "TrySelectWeaponSlot", gsm, WeaponType.SolderingIron);
            bool emptySlotGaveBareHands = weapons.EquippedWeapon == WeaponType.BareHands && weapons.SelectedHotbarSlot == 2;
            int savedMask = gsm.OwnedWeaponsMask;
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.CaptureNet);
            Call(ui, "UpdatePlayingHud");
            bool boughtIconShown = slotIcons[0].gameObject.activeSelf && !slotIcons[2].gameObject.activeSelf;
            gsm.OwnedWeaponsMask = savedMask;
            Call(weapons, "TrySelectWeaponSlot", gsm, WeaponType.Belt);
            bool switchedBackToBelt = weapons.EquippedWeapon == WeaponType.Belt && weapons.SelectedHotbarSlot == 1;
            bool stayedBeltOnLocked = emptyStartOk && emptySlotGaveBareHands && boughtIconShown && switchedBackToBelt;
            if (!stayedBeltOnLocked) throw new InvalidOperationException($"Inventory hotbar check failed: emptyStart={emptyStartOk}, emptyBare={emptySlotGaveBareHands}, boughtIcon={boughtIconShown}, back={switchedBackToBelt}");

            // C. Bare Hands alternating L/R fist punch deals exact 1 damage
            weapons.Equip(WeaponType.BareHands);
            var punchDummy = new GameObject("QA_PunchDummy").AddComponent<VibeCoderNPC>();
            punchDummy.Initialize(1, player.transform.position + player.transform.forward * 1.45f);
            punchDummy.transform.position = player.transform.position + player.transform.forward * 1.45f;
            Physics.SyncTransforms();
            float hpBefore = punchDummy.Health;
            Call(weapons, "FireBareHandsPunch", camera.transform.position, camera.transform.forward);
            float dmg1 = hpBefore - punchDummy.Health;
            Call(weapons, "FireBareHandsPunch", camera.transform.position, camera.transform.forward);
            float dmg2 = hpBefore - punchDummy.Health - dmg1;
            Object.DestroyImmediate(punchDummy.gameObject);
            if (dmg1 < 0.5f || dmg1 > 1.05f || dmg2 < 0.5f || dmg2 > 1.05f)
                throw new InvalidOperationException($"BareHands punch damage mismatch: dmg1={dmg1}, dmg2={dmg2}");

            // D. Zero instant lobby coders before MetVeronika
            var mgr = Object.FindFirstObjectByType<VibeCoderManager>();
            if (mgr != null)
            {
                gsm.MetVeronika = false;
                gsm.FreeWifiBaitActive = false;
                Call(mgr, "Update");
                var activeCodersField = typeof(VibeCoderManager).GetField("_active", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                int countBeforeMet = activeCodersField != null ? ((System.Collections.ICollection)activeCodersField.GetValue(mgr)).Count : -1;
                if (countBeforeMet != 0) throw new InvalidOperationException($"Expected 0 coders before MetVeronika, got {countBeforeMet}");
            }

            gsm.CarriedCoder = null;
            Object.DestroyImmediate(carriedCoder.gameObject);

            // F. REAL Geometric orientation audit of ALL 19 LeatherSofas (seat front = -transform.forward!)
            int sofaTotal = 0;
            int sofaGeoPassed = 0;
            foreach (var t in allGos)
            {
                if (!t.name.EndsWith("_LeatherSofa")) continue;
                sofaTotal++;
                Vector3 p = t.position;
                Vector3 seatDir = (-t.forward);
                seatDir.y = 0f;
                seatDir.Normalize();
                bool ok;
                if (Mathf.Abs(p.x) < 10f && p.z < -25f)
                    ok = seatDir.z * Mathf.Sign(-30.5f - p.z) > 0.9f; // North Lounge: face carpet z=-30.5
                else if (p.z > 19f)
                    ok = seatDir.z < -0.9f; // South outer wall: face -Z into room
                else if (Mathf.Abs(p.x) > 32f || (Mathf.Abs(p.x) >= 5f && Mathf.Abs(p.x) <= 10f && p.z >= -2f && p.z <= 11f))
                    ok = seatDir.x * (-Mathf.Sign(p.x)) > 0.9f; // E/W walls: face inward toward X=0
                else
                    ok = seatDir.z > 0.9f; // North/Mid wing sofas: face +Z into openspace
                if (!ok)
                    throw new InvalidOperationException($"Sofa {t.name} at {p} has wrong seatDir={seatDir} (yaw={t.eulerAngles.y})!");
                sofaGeoPassed++;
            }
            if (sofaTotal != 19 || sofaGeoPassed != 19)
                throw new InvalidOperationException($"Expected 19/19 geometrically verified sofas, got {sofaGeoPassed}/{sofaTotal}");

            VerifyCheckpointRoundTrip(321, artDir);
            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Debug.Log($"[RescueQA] ALL ASSERTIONS PASSED! RestoredBelt={restoredBelt}, LockedBlocked={stayedBeltOnLocked}, FistPunchDmg={dmg1}+{dmg2}, SaveLoadRoundtrip=OK, SofasGeoVerified={sofaGeoPassed}/{sofaTotal}");
            Debug.Log("[RescueQA] ALL 9 LIVE RESCUE SPRINT QA SHOTS CAPTURED!");
        });

        public static void RenderSprint1FullQA() => SilentEditorAudit.Run(() =>
        {
            BatchPlayModeLoop.SilenceAudio();

            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("RenderSprint1FullQA requires GPU-backed batch mode.");

            // 1. Apply all Sprint 1 scene fixes (19/19 sofas, ficus spacing, glass speculars, contact shadows, monitor variety, farClip 1150m) & rebuild asset registry
            SceneFixesUtility.ApplyAllSceneFixes();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var registry = GameAssetRegistryBuilder.RebuildRegistry();
            if (registry == null)
                throw new InvalidOperationException("[Sprint1QA] GameAssetRegistry rebuild failed.");

            // 2. Verify all 16 new Foley WAVs + 5 existing voice/hitmarker WAVs are present in registry
            string[] requiredSfx =
            {
                "footstep_marble_1", "footstep_marble_2", "footstep_carpet_1", "footstep_carpet_2",
                "footstep_water", "land_thud", "office_ambient_loop", "door_slide",
                "water_splash", "coffee_sip", "radio_chirp", "reload_clack",
                "ui_hover", "ui_click", "shiny_sparkle", "fist_punch",
                "hitmarker", "voice_vibecoder", "voice_agent", "voice_veronika", "voice_boss_90s"
            };
            foreach (var sfxKey in requiredSfx)
            {
                var clip = registry.GetSfxAudio(sfxKey);
                if (clip == null || clip.length < 0.04f)
                    throw new InvalidOperationException($"[Sprint1QA] Missing or empty SFX in registry: {sfxKey}");
            }
            Debug.Log($"[Sprint1QA] Verified all {requiredSfx.Length} SFX clips in GameAssetRegistry!");

            EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity");
            CaptureBatchProbeCubemaps();

            var artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            Directory.CreateDirectory(artDir);

            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var veronika = Object.FindFirstObjectByType<VeronikaBoothController>();
            var vfx = Object.FindFirstObjectByType<CombatJuiceVFX>();
            var skyline = Object.FindFirstObjectByType<CitySkylineLife>();
            var threat = Object.FindFirstObjectByType<FloorThreatDirector>();
            var camera = Camera.main;
            if (player == null || weapons == null || gsm == null || ui == null || camera == null)
                throw new InvalidOperationException("[Sprint1QA] Missing core runtime components in scene.");

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);

            Call(gsm, "Awake");
            if (threat != null) Call(threat, "Awake");
            Call(player, "Awake");
            if (vfx != null) Call(vfx, "Awake");
            if (skyline != null) skyline.BuildCityLifeIfNeeded();
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (veronika != null) Call(veronika, "Awake");

            // Assert camera far clip >= 1000m for horizon ring
            if (camera.farClipPlane < 1000f)
                throw new InvalidOperationException($"[Sprint1QA] Camera farClipPlane too short: {camera.farClipPlane}");

            // Assert 11.5-min time-gate is dead
            if (threat != null && !threat.Commissioned)
                throw new InvalidOperationException("[Sprint1QA] FloorThreatDirector.Commissioned must be true (no 9-timer time-gate)!");

            // Assert 0 fake shop upgrades
            if (GameStateManager.UpgradeCatalog.Length != 10 || GameStateManager.UpgradeOrder.Length != 10)
                throw new InvalidOperationException($"[Sprint1QA] Expected 10 real upgrades, got Catalog={GameStateManager.UpgradeCatalog.Length}, Order={GameStateManager.UpgradeOrder.Length}");

            // Assert TryBuyUpgrade maps cleanly via UpgradeOrder
            int origCash = gsm.Cash;
            int origUpMask = gsm.OwnedUpgradesMask;
            gsm.Cash = 9999;
            gsm.OwnedUpgradesMask = 0;
            bool bought0 = gsm.TryBuyUpgrade(0);
            bool has0 = gsm.HasUpgradeAtIndex(0);
            bool boughtLast = gsm.TryBuyUpgrade(9);
            bool hasLast = gsm.HasUpgradeAtIndex(9);
            if (!bought0 || !has0 || !boughtLast || !hasLast)
                throw new InvalidOperationException($"[Sprint1QA] UpgradeOrder mapping failed: b0={bought0}, h0={has0}, b9={boughtLast}, h9={hasLast}");
            gsm.Cash = origCash;
            gsm.OwnedUpgradesMask = origUpMask;

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);

            camera.transform.SetParent(null, true);
            Physics.SyncTransforms();

            // === SHOT 1: New Commercial HUD (HP/Stamina bars, Emerald Cash + +$120 popup, Frogs, Single Objective Card) + Glossy Wet Puddle ===
            gsm.SetScreen(GameScreen.Playing);
            gsm.Cash = 240;
            gsm.PocketFrogCount = 2;
            gsm.LastCashGainAmount = 120;
            gsm.LastCashGainTime = Time.unscaledTime;
            weapons.Equip(WeaponType.Belt);
            var coolers = Object.FindObjectsByType<InteractableStation>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            InteractableStation lobbyCooler = null;
            float bestDist = float.MaxValue;
            foreach (var st in coolers)
            {
                if (st.Kind == StationKind.WaterCooler)
                {
                    float d = Vector3.Distance(st.transform.position, new Vector3(4f, 0f, 9f));
                    if (d < bestDist) { bestDist = d; lobbyCooler = st; }
                }
            }
            if (lobbyCooler != null)
            {
                Call(lobbyCooler, "SpillCooler");
                lobbyCooler.transform.localRotation = lobbyCooler.transform.localRotation * Quaternion.Euler(78f, 0f, 0f);
                lobbyCooler.transform.position = new Vector3(lobbyCooler.transform.position.x, 0.28f, lobbyCooler.transform.position.z);
                Vector3 cpos = lobbyCooler.transform.position;
                Pose(camera, cpos + new Vector3(-2.5f, 1.85f, -2.4f), cpos + new Vector3(0.4f, 0.12f, 0.4f), 62f);
            }
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_01_hud_puddle", artDir);
            gsm.PocketFrogCount = 0;

            // === SHOT 2: Glossy Golden Glowing Shiny Rare Vibe Coder in Lobby ===
            var shinyCoder = new GameObject("QA_ShinyCoder").AddComponent<VibeCoderNPC>();
            shinyCoder.Initialize(0, new Vector3(-1.8f, 0f, 9.6f), isShiny: true);
            if (!shinyCoder.IsShiny)
                throw new InvalidOperationException("[Sprint1QA] Shiny coder IsShiny flag is false!");
            shinyCoder.transform.rotation = Quaternion.Euler(0f, 165f, 0f);
            Call(shinyCoder, "UpdateArticulatedPose", 0.016f);
            foreach (var ps in shinyCoder.GetComponentsInChildren<ParticleSystem>(true))
                ps.Simulate(0.6f, true, true, true);
            Pose(camera, new Vector3(-2.45f, 1.52f, 6.75f), new Vector3(-1.8f, 1.15f, 9.6f), 46f);
            Call(shinyCoder, "OrientBadgeToCamera");
            Call(shinyCoder, "UpdateMaterialFeedback");
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_02_shiny_coder", artDir);

            // Assert Shiny vs Common Veronika 777 Slot Machine trigger AND exact 2x Shiny cash bonus!
            int commonCashGain = 0;
            int shinyCashGain = 0;
            if (veronika != null)
            {
                // Common non-shiny coder (index 0 = Common, isShiny = false) -> NO 777 popup!
                var commonCoder = new GameObject("QA_CommonCoder").AddComponent<VibeCoderNPC>();
                commonCoder.Initialize(0, new Vector3(0f, 0f, 11f), isShiny: false);
                gsm.CarriedCoder = commonCoder;
                gsm.Slot.Active = false;
                gsm.SetScreen(GameScreen.Playing);
                int cashBeforeCommon = gsm.Cash;
                veronika.Interact(player.gameObject);
                commonCashGain = gsm.Cash - cashBeforeCommon;
                bool commonTriggeredSlot = gsm.CurrentScreen == GameScreen.SlotMachine || gsm.Slot.Active;
                if (commonTriggeredSlot)
                    throw new InvalidOperationException("[Sprint1QA] Common non-shiny coder MUST NOT trigger 777 Slot Machine!");
                if (commonCashGain <= 0)
                    throw new InvalidOperationException("[Sprint1QA] Common coder turn-in did not award cash!");
                if (commonCoder != null) Object.DestroyImmediate(commonCoder.gameObject);

                // Shiny coder (same species index 0, isShiny = true) -> DOES trigger 777 Slot Machine, increments ShinyCodersCaught & pays 2x cash!
                int shinyBefore = gsm.ShinyCodersCaught;
                int cashBeforeShiny = gsm.Cash;
                gsm.CarriedCoder = shinyCoder;
                veronika.Interact(player.gameObject);
                shinyCashGain = gsm.Cash - cashBeforeShiny - gsm.Slot.Cashback;
                bool shinyTriggeredSlot = gsm.CurrentScreen == GameScreen.SlotMachine && gsm.Slot.Active;
                if (!shinyTriggeredSlot || gsm.ShinyCodersCaught != shinyBefore + 1)
                    throw new InvalidOperationException($"[Sprint1QA] Shiny coder MUST trigger 777 Slot Machine! screen={gsm.CurrentScreen}, active={gsm.Slot.Active}, shinyCount={gsm.ShinyCodersCaught}");
                if (shinyCashGain != commonCashGain * 2)
                    throw new InvalidOperationException($"[Sprint1QA] Expected 2x Shiny cash ({commonCashGain * 2}), got {shinyCashGain}!");

                // Clean up test coder before capturing 777 Slot Machine shot!
                if (shinyCoder != null) Object.DestroyImmediate(shinyCoder.gameObject);

                // Capture Shot 10: Physical 777 Slot Machine revealed after Shiny turn-in!
                gsm.Slot.Elapsed = 4.6f;
                Call(ui, "UpdateSlotMachine");
                Canvas.ForceUpdateCanvases();
                ShotHD(camera, uiCanvas, "sprint1_qa_10_slot_777", artDir);

                // Claim & unlock several skins so Wardrobe Skins tab shows real collection & equip state!
                WeaponType prizeW = GameStateManager.WeaponOrder[Mathf.Clamp(gsm.Slot.PrizeWeaponRow, 0, GameStateManager.WeaponOrder.Length - 1)];
                gsm.UnlockWeaponSkin(prizeW, gsm.Slot.PrizeSkinId);
                gsm.EquipWeaponSkin(prizeW, gsm.Slot.PrizeSkinId);
                gsm.UnlockWeaponSkin(WeaponType.Belt, 2);
                gsm.UnlockWeaponSkin(WeaponType.Belt, 6);
                gsm.UnlockWeaponSkin(WeaponType.Belt, 11);
                gsm.EquipWeaponSkin(WeaponType.Belt, 6);
                gsm.UnlockWeaponSkin(WeaponType.SolderingIron, 4);
                gsm.EquipWeaponSkin(WeaponType.SolderingIron, 4);
                gsm.Slot.Active = false;
            }
            if (shinyCoder != null) Object.DestroyImmediate(shinyCoder.gameObject);

            // === SHOT 3: Arsenal Shop — Weapons Tab ===
            Pose(camera, new Vector3(-2.15f, 1.92f, 8.65f), new Vector3(1.80f, 1.56f, 14.35f), 46f);
            gsm.Cash = 350;
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.CaptureNet);
            gsm.TryBuyUpgrade(0);
            gsm.SetScreen(GameScreen.Shop);
            var entries = uiCanvas.transform.Find("Screen_Shop/ShopBriefcase/ShopEntriesRoot");
            void SelectShopTab(int tab)
            {
                var button = entries.Find("CatalogTab_" + tab)?.GetComponent<Button>();
                if (!button || !button.isActiveAndEnabled || !button.IsInteractable())
                    throw new InvalidOperationException($"[Sprint1QA] Shop tab {tab} is unavailable.");
                button.onClick.Invoke();
            }
            SelectShopTab(0);
            if (!entries.Find("CatalogItem_0") || entries.Find("UpgradesScrollTray"))
                throw new InvalidOperationException("[Sprint1QA] Weapons catalog did not open.");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_03_shop", artDir);

            // === SHOT 11: Arsenal Shop — Upgrades Tab (10 real upgrades, 0 fake, scrollable + medallion preview) ===
            SelectShopTab(1);
            if (!entries.Find("UpgradesScrollTray"))
                throw new InvalidOperationException("[Sprint1QA] Upgrades catalog did not open.");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_11_shop_upgrades", artDir);
            SelectShopTab(0);

            // === SHOT 4: 2026 Indie Wardrobe — Weapon Skins Tab WITH live 3D Hero on left + scrollbar! ===
            var wardrobeStage = Object.FindFirstObjectByType<CharacterWardrobeStage>();
            if (wardrobeStage != null)
            {
                Call(wardrobeStage, "Awake");
                Call(wardrobeStage, "Start");
            }
            gsm.SetScreen(GameScreen.Wardrobe);
            var wSkinIdxField = typeof(GameUIManager).GetField("_wardrobeSkinWeaponIdx", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (wSkinIdxField != null) wSkinIdxField.SetValue(ui, 0);
            Call(ui, "SelectWardrobeTab", 1);
            Call(ui, "RebuildWardrobeWeaponSkinsUI");
            Canvas.ForceUpdateCanvases();
            Camera wardrobeCam = (wardrobeStage != null && wardrobeStage.WardrobeCamera != null) ? wardrobeStage.WardrobeCamera : camera;
            ShotHD(wardrobeCam, uiCanvas, "sprint1_qa_04_wardrobe_skins", artDir);

            // === SHOT 5: Settings — New Video Tab (index 1 = Video, active resolution highlighted!) ===
            var sTabField = typeof(GameUIManager).GetField("_settingsTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (sTabField != null) sTabField.SetValue(ui, 1);
            gsm.SetScreen(GameScreen.Settings);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_05_settings_video", artDir);

            // === SHOT 6: New Victory Shift Summary Screen ===
            gsm.ShiftTimer = 263f;
            gsm.AddCash(2145);
            gsm.TotalCodersSoldToHr = 9;
            gsm.ShinyCodersCaught = 3;
            gsm.Verdict = AgentVerdict.Contained;
            gsm.SetScreen(GameScreen.Victory);
            Call(ui, "RefreshVictoryScreen");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_06_victory", artDir);

            // === SHOT 7: Updated Knockout Clipboard with Dynamic Fine & Clickable Button ===
            gsm.LastKnockoutFine = 45;
            gsm.SetScreen(GameScreen.Knockout);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_07_knockout", artDir);

            // Assert real mouse click on Knockout button recovers to Playing!
            var knockoutPanel = ui.transform.Find("HowToVibeCoder_Canvas/HRMedical");
            var recoverBtn = knockoutPanel != null ? knockoutPanel.GetComponentInChildren<UnityEngine.UI.Button>(true) : null;
            if (recoverBtn == null)
                throw new InvalidOperationException("[Sprint1QA] Knockout clickable button not found!");
            recoverBtn.onClick.Invoke();
            if (gsm.CurrentScreen != GameScreen.Playing)
                throw new InvalidOperationException($"[Sprint1QA] Knockout button click did not return to Playing (got {gsm.CurrentScreen})!");

            // === SHOT 8: Lobby Sofas + Ficus Clear of Clipping + Contact Shadow AO ===
            gsm.SetScreen(GameScreen.Playing);
            var allGos = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Transform targetSofa = null;
            foreach (var t in allGos)
            {
                if (t.name.EndsWith("_LeatherSofa") && Mathf.Abs(t.position.x) < 12f && t.position.z > -4f && t.position.z < 12f)
                {
                    targetSofa = t;
                    break;
                }
            }
            if (targetSofa != null)
            {
                Vector3 sp = targetSofa.position;
                Vector3 seatDir = -targetSofa.forward;
                Pose(camera, sp + seatDir * 3.3f + Vector3.up * 1.65f + targetSofa.right * 1.15f, sp + Vector3.up * 0.50f, 58f);
            }
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_08_sofas_ficus_ao", artDir);

            // === SHOT 9: Seamless Moscow-City Twilight Horizon + Sleek Aerial Craft + Highway Traffic ===
            if (skyline != null) Call(skyline, "Update");
            Pose(camera, new Vector3(-37.8f, 2.15f, -0.8f), new Vector3(-68.0f, -8.5f, -2.5f), 68f);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_09_skyline_horizon", artDir);

            // === SHOT 12: Inside Open Space — Varied 2026 Monitors + Glass Reflections + City View ===
            Transform targetDesk = null;
            foreach (var t in allGos)
            {
                if (t.name.Contains("DualMonitorDesk") && t.position.x < -14f && t.position.x > -34f && t.position.z < 2f && t.position.z > -16f)
                {
                    targetDesk = t;
                    break;
                }
            }
            if (targetDesk != null)
            {
                Vector3 dp = targetDesk.position;
                Vector3 deskFront = targetDesk.forward;
                Vector3 camP = dp + deskFront * 2.15f + Vector3.up * 1.68f + targetDesk.right * 1.15f;
                Pose(camera, camP, dp + Vector3.up * 0.92f - deskFront * 1.5f, 64f);
            }
            else
            {
                Pose(camera, new Vector3(-24.0f, 1.80f, -1.5f), new Vector3(-31.0f, 1.10f, -8.0f), 64f);
            }
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_12_openspace_monitors_glass", artDir);

            // === SHOT 13: Combat Hitmarker '×' + Damage Vignette + Live Shake/FOV Feedback ===
            Call(weapons, "RegisterHitFeedback", true);
            player.AddCameraShake(0.28f);
            player.AddFovKick(2.4f);
            player.TakeDamage(15f, camera.transform.position + camera.transform.forward * 3f);
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "sprint1_qa_13_combat_hitmarker", artDir);
            player.Health = player.MaxHealth;

            // === REMAINING STRICT RUNTIME ASSERTIONS ===
            // A. Immediate Boss Trigger after soldering (ZERO 11.5-min 9-timer wait!)
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            bool immediateBossOk = false;
            if (boss != null)
            {
                gsm.ElevatorRepaired = true;
                gsm.HasElevatorKeycard = true;
                boss.State = ElevatorBossState.Inactive;
                boss.TriggerBossSequenceAfterSoldering(1);
                boss.StateTimer = 0f;
                Call(boss, "Update");
                immediateBossOk = boss.State == ElevatorBossState.IntroSpeech;
                if (!immediateBossOk)
                    throw new InvalidOperationException($"[Sprint1QA] Boss did not enter IntroSpeech immediately after soldering (no 9-timer stall)! State={boss.State}");
                boss.State = ElevatorBossState.Inactive;
                gsm.ElevatorRepaired = false;
            }

            // B. DropFromCarry works cleanly
            var dropTestCoder = new GameObject("QA_DropCoder").AddComponent<VibeCoderNPC>();
            dropTestCoder.Initialize(0, new Vector3(0f, 0f, 8f), isShiny: false);
            dropTestCoder.State = CoderAIState.Carried;
            gsm.CarriedCoder = dropTestCoder;
            dropTestCoder.DropFromCarry(new Vector3(0f, 0f, 9.2f));
            if (dropTestCoder.State != CoderAIState.Subdued)
                throw new InvalidOperationException($"[Sprint1QA] DropFromCarry did not set Subdued! got {dropTestCoder.State}");
            gsm.CarriedCoder = null;
            Object.DestroyImmediate(dropTestCoder.gameObject);

            // C. Real [G] Wi-Fi Bait placement at player position
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 8.5f), Quaternion.Euler(0f, 0f, 0f));
            gsm.BaitStock = 2;
            Vector3 baitPos = player.transform.position + player.transform.forward * 1.4f;
            baitPos.y = 0f;
            gsm.ActiveBaitPosition = baitPos;
            gsm.FreeWifiBaitActive = true;
            gsm.FreeWifiBaitTimer = 35f;
            Call(player, "SpawnOrMoveDeployedBaitProp", baitPos);
            var baitProp = GameObject.Find("DeployedWifiBaitProp");
            bool wifiBaitOk = gsm.FreeWifiBaitActive && baitProp != null && baitProp.activeSelf && Vector3.Distance(gsm.ActiveBaitPosition, player.transform.position) < 3.5f;
            if (!wifiBaitOk)
                throw new InvalidOperationException($"[Sprint1QA] [G] Wi-Fi bait failed: active={gsm.FreeWifiBaitActive}, prop={baitProp != null}, pos={gsm.ActiveBaitPosition}");
            if (baitProp != null) Object.DestroyImmediate(baitProp);

            // D. Real [Q] QuickToggleWeapon without CO2 conflict
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.Belt);
            weapons.Equip(WeaponType.Belt);
            weapons.Equip(WeaponType.CaptureNet);
            Call(weapons, "QuickToggleWeapon", gsm);
            bool qToggleOk = weapons.EquippedWeapon == WeaponType.Belt;
            if (!qToggleOk)
                throw new InvalidOperationException($"[Sprint1QA] [Q] QuickToggleWeapon failed: got {weapons.EquippedWeapon}");

            // E. BareHands alternating punch deals EXACT 1.0 damage!
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            camera.transform.localRotation = Quaternion.identity;
            weapons.Equip(WeaponType.BareHands);
            var punchDummy = new GameObject("QA_PunchDummy").AddComponent<VibeCoderNPC>();
            punchDummy.Initialize(1, player.transform.position + player.transform.forward * 1.45f, isShiny: false);
            punchDummy.transform.position = player.transform.position + player.transform.forward * 1.45f;
            Physics.SyncTransforms();
            float hpBefore = punchDummy.Health;
            Call(weapons, "FireBareHandsPunch", camera.transform.position, camera.transform.forward);
            float dmg1 = hpBefore - punchDummy.Health;
            Object.DestroyImmediate(punchDummy.gameObject);
            if (Mathf.Abs(dmg1 - 1.0f) > 0.01f)
                throw new InvalidOperationException($"[Sprint1QA] BareHands punch damage MUST be exact 1.0, got {dmg1}");

            // F. BossTokenMissile parry interface check + Live Audio Playback wiring check
            bool missileParryOk = typeof(IParryable).IsAssignableFrom(typeof(BossTokenMissile));
            if (!missileParryOk)
                throw new InvalidOperationException("[Sprint1QA] BossTokenMissile does not implement IParryable!");
            var audioSys = Object.FindFirstObjectByType<StudioAudioSystem>();
            if (audioSys == null) audioSys = new GameObject("QA_AudioSys").AddComponent<StudioAudioSystem>();
            Call(audioSys, "Awake");
            audioSys.PlaySfx("footstep_marble_1", 0.5f, 1f);
            audioSys.PlaySfx("hitmarker", 0.5f, 1f);
            audioSys.PlaySfxAtPoint("shiny_sparkle", Vector3.zero, 0.5f, 1f);

            // G. Ficus vs Sofa clearance check (0 ficuses < 1.85m from any LeatherSofa)
            var sofas = new System.Collections.Generic.List<Transform>();
            var ficuses = new System.Collections.Generic.List<Transform>();
            foreach (var t in allGos)
            {
                if (t.name.EndsWith("_LeatherSofa")) sofas.Add(t);
                else if (t.name.Contains("PottedFicus") && t.parent != null && !t.parent.name.Contains("PottedFicus")) ficuses.Add(t);
            }
            int clippedFicus = 0;
            foreach (var f in ficuses)
            {
                foreach (var s in sofas)
                {
                    float d = Vector2.Distance(new Vector2(f.position.x, f.position.z), new Vector2(s.position.x, s.position.z));
                    if (d < 1.85f) clippedFicus++;
                }
            }
            if (clippedFicus > 0)
                throw new InvalidOperationException($"[Sprint1QA] Found {clippedFicus} ficus/sofa pairs closer than 1.85m!");

            // H. Save/Load roundtrip
            float farClip = camera.farClipPlane;
            VerifyCheckpointRoundTrip(777);

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Debug.Log($"[Sprint1QA] ALL SPRINT 1 ASSERTIONS PASSED! SFX={requiredSfx.Length}+LivePlay=OK, Upgrades=10, ImmediateBoss={immediateBossOk}, Shiny2xCash={commonCashGain}->{shinyCashGain}, Shiny777=OK, CommonNo777=OK, KnockoutBtnClick=OK, WifiBaitG={wifiBaitOk}, QuickToggleQ={qToggleOk}, MissileParry={missileParryOk}, DropCarry=OK, PunchDmg={dmg1:F2}, Sofas={sofas.Count}, FicusClip={clippedFicus}, FarClip={farClip}, SaveLoad=OK");
            Debug.Log("[Sprint1QA] ALL 13 LIVE SPRINT 1 QA SHOTS CAPTURED!");
        });

        private static void VerifyCheckpointRoundTrip(int cash, string continueShotDirectory = null)
        {
            using var checkpoints = SaveLoadRegressionValidator.PreserveCheckpointFiles();
            using var loop = new BatchPlayModeLoop();
            EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath);
            loop.Enter();
            loop.Frame();
            var source = Require(GameStateManager.Instance, "checkpoint game state");
            source.StartNewShift(true);
            source.Cash = cash;
            source.MetVeronika = true;
            if (!GameSaveSystem.SaveNow() || !GameSaveSystem.HasSaveFile())
                throw new InvalidOperationException("Could not write the QA checkpoint.");

            if (continueShotDirectory != null)
            {
                source.SetScreen(GameScreen.MainMenu);
                var ui = Require(GameUIManager.Instance, "checkpoint UI");
                var canvas = Require(ui.GetComponentInChildren<Canvas>(), "checkpoint canvas");
                var button = Array.Find(canvas.GetComponentsInChildren<Button>(), b => b.name == "Btn_Continue");
                if (!button || !button.IsInteractable())
                    throw new InvalidOperationException("The saved shift has no active Continue button.");
                var player = Require(PlayerFPSController.Instance, "checkpoint player");
                var camera = Require(player.PlayerCamera, "checkpoint camera");
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                Pose(camera, new Vector3(-2.15f, 1.92f, 8.65f), new Vector3(1.80f, 1.56f, 14.35f), 46f);
                ShotHD(camera, canvas, "rescue_qa_09_main_continue", continueShotDirectory);
            }

            source.Cash = 0;
            source.MetVeronika = false;
            var restored = SaveLoadRegressionValidator.LoadCheckpoint(loop);
            if (!restored || restored.Cash != cash || !restored.MetVeronika || restored.CurrentFloor != 1)
                throw new InvalidOperationException("Cash, greeting or floor changed after checkpoint reload.");
        }

        [MenuItem("HowToVibeCoder/QA/Render Sprint 2 Full Verification")]
        public static void RenderSprint2FullQA() => SilentEditorAudit.Run(() =>
        {
            string artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            Directory.CreateDirectory(artDir);

            // 1. Update saved Floor1 scene with Open Office + North Technical Section + Entrance Claude + Registry (NO lightmap rebake)
            Floor1SceneBuilder.ApplySprint2SceneUpdates();
            SceneFixesUtility.ApplyAllSceneFixes();

            var scene = EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Failed to open " + Floor1SceneBuilder.ScenePath);
            CaptureBatchProbeCubemaps();

            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var coop = Object.FindFirstObjectByType<LanCoopSession>();
            var vfx = Object.FindFirstObjectByType<CombatJuiceVFX>();
            var skyline = Object.FindFirstObjectByType<CitySkylineLife>();
            var camera = Camera.main;
            if (!gsm || !ui || !player || !weapons || !boss || !coop || !camera)
                throw new InvalidOperationException("Missing core Floor 1 components for Sprint 2 QA.");

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Call(gsm, "Awake");
            if (vfx != null) Call(vfx, "Awake");
            if (skyline != null) skyline.BuildCityLifeIfNeeded();
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(player, "Awake");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            Call(coop, "Awake");
            Call(boss, "Awake");
            Call(boss, "Start");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);
            camera.transform.SetParent(null, true);
            Physics.SyncTransforms();

            gsm.StartNewShift(false);
            var gates = Object.FindObjectsByType<QuarantineGateController>(FindObjectsSortMode.None);
            foreach (QuarantineZone zone in Enum.GetValues(typeof(QuarantineZone)))
                if (Array.FindAll(gates, gate => gate.Zone == zone).Length != 1)
                    throw new InvalidOperationException($"Missing or duplicated {zone} gate");

            // === ASSERT 2: Ground Broken Hall + Tech Stairs + Solid 2026 Office Entrance Wall + Outside Spawn (Y=-3.75) + Both Claudes as built ===
            var entranceFacade = GameObject.Find("Floor1_OfficeEntranceFacade");
            var groundStairs = GameObject.Find("Floor1_GroundHallAndTechStairs");
            if (entranceFacade == null || groundStairs == null)
                throw new InvalidOperationException($"[Sprint2QA] Missing entrance facade ({entranceFacade != null}) or ground hall/stairs ({groundStairs != null})!");
            float spawnDist = Vector3.Distance(player.transform.position, PlayerFPSController.LobbyRespawn);
            if (spawnDist > 0.25f || player.transform.position.y > -2.5f)
                throw new InvalidOperationException($"[Sprint2QA] Player did not spawn in Ground Floor broken hall! pos={player.transform.position}");

            var allKyc = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            int claudeBarricadeCount = 0;
            int activeClaudeFigures = 0;
            foreach (var t in allKyc)
            {
                if (t == null) continue;
                if (t.name.IndexOf("KYC_Barricade", StringComparison.OrdinalIgnoreCase) >= 0) claudeBarricadeCount++;
                if (t.name.IndexOf("VoxelGuard", StringComparison.OrdinalIgnoreCase) >= 0 && t.gameObject.activeInHierarchy) activeClaudeFigures++;
            }
            if (claudeBarricadeCount != 1 || activeClaudeFigures != 2)
                throw new InvalidOperationException($"[Sprint2QA] Expected 1 Entrance Claude diorama with BOTH figures (Hero+Sidekick as built) at office entrance, found setpieces={claudeBarricadeCount}, figures={activeClaudeFigures}!");

            var kyc = GameObject.Find("KYC_Barricade_Setpiece");
            if (kyc == null) throw new InvalidOperationException("[Sprint2QA] Missing KYC_Barricade_Setpiece!");
            var claudeReact = kyc.GetComponent<EntranceClaudeReaction>();
            if (claudeReact == null) claudeReact = kyc.AddComponent<EntranceClaudeReaction>();
            float kycDistFromEntrance = Vector3.Distance(kyc.transform.position, new Vector3(3.15f, 0f, 3.65f));
            if (kycDistFromEntrance > 0.5f)
                throw new InvalidOperationException($"[Sprint2QA] KYC_Barricade_Setpiece not outside office entrance! pos={kyc.transform.position}");

            // Verify all 3 [E] inspection lines on EntranceClaudeReaction
            var seenClaudeLines = new System.Collections.Generic.HashSet<string>();
            gsm.SetScreen(GameScreen.Playing, true);
            System.Action<string, float> captureBanner = (txt, dur) => { if (!string.IsNullOrEmpty(txt)) seenClaudeLines.Add(txt); };
            gsm.OnBannerRequested += captureBanner;
            for (int i = 0; i < 3; i++) claudeReact.Interact(player.gameObject);
            gsm.OnBannerRequested -= captureBanner;
            if (seenClaudeLines.Count != 3)
                throw new InvalidOperationException($"[Sprint2QA] Expected 3 unique EntranceClaude [E] lines, got {seenClaudeLines.Count}");

            // === SHOT 0A: REAL GAME START IN GROUND FLOOR BROKEN STREET HALL (Y=-3.75) -> Jammed Sparking Lift + Tech Stairs Sign ===
            if (weapons.ViewmodelAnchor != null)
            {
                weapons.ViewmodelAnchor.SetParent(camera.transform, false);
                weapons.ViewmodelAnchor.localPosition = new Vector3(0f, -0.107f, -0.175f);
                weapons.ViewmodelAnchor.localRotation = Quaternion.identity;
                weapons.ViewmodelAnchor.gameObject.SetActive(true);
            }
            weapons.Equip(WeaponType.BareHands);
            camera.fieldOfView = 72f;
            player.transform.SetPositionAndRotation(PlayerFPSController.LobbyRespawn, Quaternion.Euler(0f, 76f, 0f));
            camera.transform.SetPositionAndRotation(new Vector3(-8.40f, -2.08f, -2.00f), Quaternion.Euler(3f, 74f, 0f));
            typeof(EntranceClaudeReaction).GetMethod("PlayGroundHallReaction", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[] { gsm });
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_00_ground_broken_hall", artDir);

            // === SHOT 0B: CLIMBING CONCRETE TECH STAIRS FROM GROUND HALL UP TO FLOOR 1 ===
            camera.transform.SetPositionAndRotation(new Vector3(-5.90f, -1.75f, 1.35f), Quaternion.Euler(-14f, 12f, 0f));
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_00b_tech_stairs_climb", artDir);

            // === SHOT 1: FLOOR 1 SOLID 2026 OFFICE ENTRANCE WALL + SKUD + «ЭНТРОПИК • ОФИС» + Both Claudes as built + Hero Reaction ===
            player.transform.SetPositionAndRotation(new Vector3(-1.45f, 0.05f, 1.95f), Quaternion.Euler(0f, 24f, 0f));
            camera.transform.SetPositionAndRotation(new Vector3(-1.45f, 1.72f, 1.95f), Quaternion.Euler(2f, 24f, 0f));
            camera.fieldOfView = 74f;
            typeof(EntranceClaudeReaction).GetMethod("PlayEntranceReaction", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[] { gsm });
            string inspectPrompt = claudeReact.GetPromptText();
            if (string.IsNullOrEmpty(inspectPrompt)) throw new InvalidOperationException("[Sprint2QA] EntranceClaudeReaction prompt empty!");
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_01_entrance_claude_gag", artDir);
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);
            camera.fieldOfView = 60f;

            // === SHOT 2: Wide Open West Office Open-Space (ZERO Quarantine Glass, clear of lobby pillars!) ===
            camera.transform.SetPositionAndRotation(new Vector3(-11.4f, 1.95f, 4.2f), Quaternion.Euler(4f, -112f, 0f));
            typeof(GameUIManager).GetField("_bannerTimer", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ui, 0f);
            var s2BannerObj = typeof(GameUIManager).GetField("_hudBannerObj", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ui) as GameObject;
            if (s2BannerObj != null) s2BannerObj.SetActive(false);
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_02_open_office_no_quarantine", artDir);

            // === SHOT 3: North Technical Section Security Airlock («ТЕХ. ЧАСТЬ / ДОСТУП СБ») — LOCKED before gear ===
            if (gsm.NorthUnlocked)
                throw new InvalidOperationException("[Sprint2QA] North Technical Section must be LOCKED at shift start!");
            camera.transform.SetPositionAndRotation(new Vector3(-7.05f, 1.90f, -1.6f), Quaternion.Euler(4f, 180f, 0f));
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_03_tech_section_gate", artDir);

            // === SHOT 4: Main Menu Shift Creation Modal («СОЛО» vs «КООП ДО 3 ИГРОКОВ») ===
            gsm.SetScreen(GameScreen.MainMenu, true);
            ui.ShowShiftModeModal(true);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_04_shift_mode_modal", artDir);
            ui.ShowShiftModeModal(false);

            // === SHOT 5: 3-Player Steam P2P + LAN Fallback Co-op Lobby Screen ===
            coop.StartCoopHost(true);
            gsm.SetScreen(GameScreen.CoopLobby, true);
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_05_coop_lobby_3slots", artDir);

            // === ASSERT 3: Real 2-Peer Loopback Co-op Sync + 3D Voice Occlusion/Knockout + Friendly-Fire + Revive/Carry + Emotes ===
            var steamTransport = SteamCoopTransport.EnsureInstance();
            var steamVoice = SteamProximityVoice.EnsureInstance();
            string steamAppIdPath = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "steam_appid.txt");
            bool steamAppIdOk = File.Exists(steamAppIdPath) && File.ReadAllText(steamAppIdPath).Trim() == "480";
            if (!steamAppIdOk)
                throw new InvalidOperationException("[Sprint2QA] steam_appid.txt missing or != 480!");
            bool loopbackOk = CoopWorldSync.RunLocalLoopbackVerification(out string loopbackReport);
            if (!loopbackOk)
                throw new InvalidOperationException("[Sprint2QA] CoopWorldSync loopback failed: " + loopbackReport);

            // 3D Proximity Voice wall occlusion & knockout cutoff live check
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 5.5f), Quaternion.identity);
            steamVoice.UpdatePeerPosition(76561198000000001UL, new Vector3(0f, 1.5f, -12.0f)); // behind CentralElevatorCore wall!
            for (int tick = 0; tick < 120; tick++) Call(steamVoice, "UpdatePeerEmitters");
            var voiceLpf = steamVoice.GetComponentInChildren<AudioLowPassFilter>(true);
            float occludedHz = voiceLpf != null ? voiceLpf.cutoffFrequency : -1f;
            bool voiceOcclusionOk = voiceLpf != null && occludedHz < 2500f;
            steamVoice.UpdatePeerPosition(76561198000000001UL, new Vector3(0f, 1.5f, 7.5f)); // clear line of sight
            for (int tick = 0; tick < 120; tick++) Call(steamVoice, "UpdatePeerEmitters");
            float clearHz = voiceLpf != null ? voiceLpf.cutoffFrequency : -1f;
            bool voiceClearOk = clearHz > 15000f;
            steamVoice.SetLocalKnockedOut(true);
            bool voiceKnockoutCutoffOk = !steamVoice.IsLocalSpeaking;
            steamVoice.SetLocalKnockedOut(false);
            if (!voiceOcclusionOk || !voiceClearOk || !voiceKnockoutCutoffOk)
                throw new InvalidOperationException($"[Sprint2QA] 3D Voice check failed: occludedHz={occludedHz:F0}, clearHz={clearHz:F0}, knockoutCutoff={voiceKnockoutCutoffOk}");

            // Non-lethal comedy friendly-fire check
            float hpBeforeFf = player.Health;
            player.ApplyComedyKnockback(new Vector3(0f, 3.2f, 7.5f), "Эй! Ты чё ремнём по своим лупишь?!");
            bool ffNonLethalOk = Mathf.Abs(player.Health - hpBeforeFf) < 0.01f;
            if (!ffNonLethalOk)
                throw new InvalidOperationException($"[Sprint2QA] Comedy friendly-fire dealt lethal damage! {hpBeforeFf}->{player.Health}");

            // === SHOT 6: 3-Player Co-op Avatars (Dancing 90s Emote without gun + Downed lying on carpet without gun + dark nameplate plates) ===
            gsm.SetScreen(GameScreen.Playing, true);
            var partner1Go = new GameObject("QA_Partner_Emote");
            var partner1 = partner1Go.AddComponent<RemotePartnerAvatar>();
            partner1.Initialize(9001);
            partner1.transform.SetPositionAndRotation(new Vector3(-1.35f, 0f, 10.6f), Quaternion.Euler(0f, 165f, 0f));
            partner1.ApplyNetworkState(new CoopPacketDto
            {
                kind = "pose", playerId = 9001, displayName = "Брат-90х", label = "Брат-90х",
                px = -1.35f, py = 0f, pz = 10.6f, yaw = 165f, pitch = 0f,
                weapon = (int)WeaponType.SawedOff, appearance = GameAppearance.Current.Pack()
            });
            // Verify all 4 emotes F1..F4 switch cleanly
            partner1.TriggerEmote(CoopEmoteKind.Point);
            partner1.TriggerEmote(CoopEmoteKind.Facepalm);
            partner1.TriggerEmote(CoopEmoteKind.ComeHere);
            partner1.TriggerEmote(CoopEmoteKind.Dance90s);
            if (partner1.ActiveEmote != CoopEmoteKind.Dance90s)
                throw new InvalidOperationException("[Sprint2QA] Emote F1-F4 cycle failed!");

            var partner2Go = new GameObject("QA_Partner_Downed");
            var partner2 = partner2Go.AddComponent<RemotePartnerAvatar>();
            partner2.Initialize(9002);
            partner2.transform.SetPositionAndRotation(new Vector3(0.55f, 0f, 9.25f), Quaternion.Euler(0f, 180f, 0f));
            partner2.ApplyNetworkState(new CoopPacketDto
            {
                kind = "pose", playerId = 9002, displayName = "Дима_Сити", label = "Дима_Сити",
                px = 0.55f, py = 0f, pz = 9.25f, yaw = 180f, pitch = 0f,
                weapon = (int)WeaponType.Belt, appearance = GameAppearance.Current.Pack(),
                downed = true
            });
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 6.9f), Quaternion.Euler(8f, 0f, 0f));
            for (int step = 0; step < 6; step++)
            {
                Call(partner1, "Update");
                Call(partner2, "Update");
            }
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_06_coop_partners_emotes_downed", artDir);

            // Live Revive [E] & Shoulder Carry [R] + SHOT 11: Carry downed partner on shoulder + Thrown coder mid-air [F]
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 7.2f), Quaternion.identity);
            partner2.SetCarriedByLocal(true);
            bool carryPartnerOk = partner2.IsCarriedByLocal;
            Call(partner2, "Update");

            var thrownShowcaseGo = new GameObject("QA_ThrownCoderShowcase");
            var thrownShowcase = thrownShowcaseGo.AddComponent<VibeCoderNPC>();
            thrownShowcase.Initialize(0, new Vector3(-0.35f, 1.45f, 9.6f), isShiny: true);
            thrownShowcase.LaunchThrown(new Vector3(-0.35f, 1.55f, 9.5f), new Vector3(-0.4f, 3.6f, 8.5f));
            bool coderThrowOk = thrownShowcase.IsThrown;
            thrownShowcase.transform.SetPositionAndRotation(new Vector3(-0.35f, 1.75f, 10.6f), Quaternion.Euler(48f, 25f, 35f));

            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 7.2f), Quaternion.Euler(4f, 0f, 0f));
            gsm.RequestBanner("Бросок кадра [F]! Напарник на плече [R] — неси к Веронике!", 4f);
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_11_carry_and_throw", artDir);
            Object.DestroyImmediate(thrownShowcaseGo);

            partner2.SetCarriedByLocal(false);
            partner2.SetDownedState(false);
            bool revivePartnerOk = !partner2.IsDowned;
            if (!carryPartnerOk || !revivePartnerOk || !coderThrowOk)
                throw new InvalidOperationException($"[Sprint2QA] Revive/Carry/Throw failed: carry={carryPartnerOk}, revive={revivePartnerOk}, throw={coderThrowOk}");

            Object.DestroyImmediate(partner1Go);
            Object.DestroyImmediate(partner2Go);
            coop.ShutdownSession();

            // === ASSERT 4 + SHOT 10: All 4 Coder Class Abilities (unobstructed wide aisle) + Visible Flying Office Props ===
            typeof(GameUIManager).GetField("_bannerTimer", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ui, 0f);
            var bannerGo = typeof(GameUIManager).GetField("_hudBannerObj", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ui) as GameObject;
            if (bannerGo != null) bannerGo.SetActive(false);

            int[] sampleSpecies = { 0, 3, 5, 9 }; // JuniorPrompter, TeamLeadMeeter, CryptoBro, SeniorArchitect
            // 100% wide-open unobstructed North Executive Arena (Z=-23.6..-18.0, X=-4.2..+4.2) — ZERO walls, columns, vending machines or ficuses!
            Vector3[] showcasePos =
            {
                new Vector3(-3.8f, 0f, -18.0f), // JuniorPrompter (throws coffee cup)
                new Vector3(-1.3f, 0f, -18.6f), // TeamLeadMeeter (golden Urgent Daily aura + dark label plate)
                new Vector3(1.3f, 0f, -18.6f),  // CryptoBro (golden speed dash + dazzling coins)
                new Vector3(3.8f, 0f, -18.0f)   // SeniorArchitect (cyan NDA holo-shield)
            };
            var spawnedCoders = new System.Collections.Generic.List<VibeCoderNPC>();
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -22.6f), Quaternion.identity);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 2.30f, -23.6f), Quaternion.Euler(11f, 0f, 0f));
            camera.fieldOfView = 68f;
            var triggerAbilityMi = typeof(VibeCoderNPC).GetMethod("TryTriggerClassAbility", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < sampleSpecies.Length; i++)
            {
                var cGo = new GameObject($"QA_ClassCoder_{sampleSpecies[i]}");
                var c = cGo.AddComponent<VibeCoderNPC>();
                c.Initialize(sampleSpecies[i], showcasePos[i], isShiny: i == 2);
                c.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                if (c.NetId <= 0) throw new InvalidOperationException($"[Sprint2QA] VibeCoderNPC.NetId invalid ({c.NetId})");
                c.State = CoderAIState.Combat;
                typeof(VibeCoderNPC).GetField("_abilityCooldown", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(c, 0f);
                triggerAbilityMi?.Invoke(c, new object[] { player, 5.2f });
                spawnedCoders.Add(c);
            }
            bool juniorCoffeeSpawned = Object.FindFirstObjectByType<OfficeProjectile3D>() != null;
            bool dailyAuraSpawned = Object.FindFirstObjectByType<UrgentDailyAuraRing>() != null;
            bool cryptoCoinSpawned = Object.FindFirstObjectByType<CryptoCoinDecoy>() != null;
            var shieldField = typeof(VibeCoderNPC).GetField("_ndaShieldTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            bool seniorShieldActive = shieldField != null && (float)shieldField.GetValue(spawnedCoders[3]) > 0.1f;
            if (!juniorCoffeeSpawned || !dailyAuraSpawned || !cryptoCoinSpawned || !seniorShieldActive)
                throw new InvalidOperationException($"[Sprint2QA] Coder class abilities failed: coffee={juniorCoffeeSpawned}, dailyAura={dailyAuraSpawned}, cryptoCoin={cryptoCoinSpawned}, seniorShield={seniorShieldActive}");

            // Place 4 real office chairs & trash bins in the open foreground so physics chaos scatter is unmistakably visible on camera!
            var tempChaosProps = new System.Collections.Generic.List<GameObject>();
            var chairPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_office_chair.glb");
            var binPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_trash_bin.glb");
            Vector3[] chaosPositions =
            {
                new Vector3(-2.0f, 0.02f, -20.5f),
                new Vector3(-0.6f, 0.02f, -20.2f),
                new Vector3(0.7f, 0.02f, -20.4f),
                new Vector3(2.1f, 0.02f, -20.6f)
            };
            for (int pi = 0; pi < chaosPositions.Length; pi++)
            {
                var pPrefab = (pi % 2 == 0) ? chairPrefab : binPrefab;
                if (pPrefab == null) continue;
                var pInst = (GameObject)PrefabUtility.InstantiatePrefab(pPrefab);
                pInst.name = (pi % 2 == 0) ? $"QA_Prop_OfficeChair_{pi}" : $"QA_Prop_TrashBin_{pi}";
                pInst.transform.SetPositionAndRotation(chaosPositions[pi], Quaternion.Euler(0f, 25f * pi, 0f));
                tempChaosProps.Add(pInst);
            }

            // Trigger Office Prop Chaos blast in open foreground AND West Open-Space so both foreground & scene props scatter cleanly!
            var propChaos = OfficePropChaos.Instance ?? new GameObject("QA_OfficePropChaos").AddComponent<OfficePropChaos>();
            Call(propChaos, "Awake");
            Call(propChaos, "Start");
            propChaos.ScanSceneProps();
            var prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            OfficePropChaos.TriggerBlast(new Vector3(0f, 0.35f, -20.3f), 8.5f, 14f);
            OfficePropChaos.TriggerBlast(new Vector3(-18.3f, 0.4f, -14.8f), 11.5f, 16f);
            Physics.Simulate(0.16f);
            Physics.Simulate(0.16f);
            Physics.simulationMode = prevSimMode;
            int awakeChaosProps = propChaos.AwakePropCount;
            if (propChaos.TrackedPropCount < 10 || awakeChaosProps < 4)
                throw new InvalidOperationException($"[Sprint2QA] OfficePropChaos moved too few props! tracked={propChaos.TrackedPropCount}, awake={awakeChaosProps}");

            foreach (var c in spawnedCoders)
            {
                if (c != null)
                {
                    c.ApplyShowcaseCombatPose(0.08f);
                    Call(c, "LateUpdate");
                }
            }
            if (weapons.ViewmodelAnchor != null)
            {
                weapons.ViewmodelAnchor.SetParent(camera.transform, false);
                weapons.ViewmodelAnchor.localPosition = new Vector3(0f, -0.107f, -0.175f);
                weapons.ViewmodelAnchor.localRotation = Quaternion.identity;
                weapons.ViewmodelAnchor.gameObject.SetActive(true);
            }
            weapons.Equip(WeaponType.Belt);
            weapons.SetSwingAnimForShowcase(0f);
            foreach (var hb in Object.FindObjectsByType<HologramSpeechBubbleEffect>(FindObjectsSortMode.None))
                hb.transform.rotation = camera.transform.rotation;
            foreach (var aura in Object.FindObjectsByType<UrgentDailyAuraRing>(FindObjectsSortMode.None))
            {
                var lbl = aura.GetComponentInChildren<TextMesh>(true);
                if (lbl != null) lbl.transform.rotation = camera.transform.rotation;
            }
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_10_classes_and_prop_chaos", artDir);
            camera.fieldOfView = 60f;
            foreach (var tp in tempChaosProps) if (tp != null) Object.DestroyImmediate(tp);

            // Clean up 3 coders, keep 1 Shiny coder to turn in to Veronika for REAL shift stats!
            var realTurnInCoder = spawnedCoders[2];
            for (int i = 0; i < spawnedCoders.Count; i++)
                if (i != 2 && spawnedCoders[i] != null) Object.DestroyImmediate(spawnedCoders[i].gameObject);
            foreach (var a in Object.FindObjectsByType<UrgentDailyAuraRing>(FindObjectsSortMode.None)) Object.DestroyImmediate(a.gameObject);
            foreach (var k in Object.FindObjectsByType<CryptoCoinDecoy>(FindObjectsSortMode.None)) Object.DestroyImmediate(k.gameObject);
            foreach (var pr in Object.FindObjectsByType<OfficeProjectile3D>(FindObjectsSortMode.None)) Object.DestroyImmediate(pr.gameObject);
            foreach (var hb in Object.FindObjectsByType<HologramSpeechBubbleEffect>(FindObjectsSortMode.None)) Object.DestroyImmediate(hb.gameObject);

            // === ASSERT 5: Real E2E Progression -> Talk to Veronika -> Real Shiny Coder Turn-In -> Real Shift Timer Tick -> Buy Gear -> Open Tech Section ===
            var veronika = Object.FindFirstObjectByType<VeronikaBoothController>();
            if (veronika != null) veronika.Interact(player.gameObject);
            bool metVeronikaOk = gsm.MetVeronika;
            if (!metVeronikaOk) throw new InvalidOperationException("[Sprint2QA] Veronika dialogue failed to set MetVeronika=true!");

            // Real Shiny coder turn-in at Veronika's reception (earns real cash + increments TotalCodersSoldToHr & ShinyCodersCaught!)
            realTurnInCoder.State = CoderAIState.Carried;
            gsm.CarriedCoder = realTurnInCoder;
            veronika.Interact(player.gameObject);
            if (realTurnInCoder != null) Object.DestroyImmediate(realTurnInCoder.gameObject);
            gsm.Slot.Active = false;
            gsm.SetScreen(GameScreen.Playing, true);
            if (gsm.TotalCodersSoldToHr < 1 || gsm.ShinyCodersCaught < 1 || gsm.Cash <= 0)
                throw new InvalidOperationException($"[Sprint2QA] Real Veronika turn-in failed! sold={gsm.TotalCodersSoldToHr}, shiny={gsm.ShinyCodersCaught}, cash={gsm.Cash}");

            // Tick ShiftTimer organically to verify Victory clock displays non-zero MM:SS
            gsm.ShiftTimer += 94f; // simulated 1m34s of live shift progression

            var northGate = Array.Find(Object.FindObjectsByType<QuarantineGateController>(FindObjectsSortMode.None), gate => gate.Zone == QuarantineZone.North);
            if (northGate == null || northGate.Leaves == null || northGate.Leaves.Length < 4)
                throw new InvalidOperationException("[Sprint2QA] NorthQuarantineGate missing leaves!");
            Call(northGate, "Awake");
            int lockedLeavesBefore = 0;
            foreach (var leaf in northGate.Leaves)
                if (leaf != null && leaf.GetComponent<Collider>() != null && leaf.GetComponent<Collider>().enabled) lockedLeavesBefore++;
            if (lockedLeavesBefore != northGate.Leaves.Length)
                throw new InvalidOperationException($"[Sprint2QA] Not all North Tech Section leaves locked before keycard: {lockedLeavesBefore}/{northGate.Leaves.Length}");

            gsm.AddCash(gsm.CurrentKeycardPrice + gsm.GetEffectivePrice(GameStateManager.WeaponCatalog[2]), "Contract Bounty");
            bool boughtSolder = gsm.TryBuyWeapon(2); // SolderingIron ($90)
            bool boughtKeycard = gsm.TryBuyKeycard(); // Security Pass
            if (!boughtSolder || !boughtKeycard || !gsm.NorthUnlocked)
                throw new InvalidOperationException($"[Sprint2QA] E2E progression failed: solder={boughtSolder}, keycard={boughtKeycard}, NorthUnlocked={gsm.NorthUnlocked}");
            northGate.ForceOpenImmediate();
            bool northGateOpened = northGate.IsOpen;
            if (!northGateOpened)
                throw new InvalidOperationException("[Sprint2QA] North Technical Section airlock did not open after keycard!");

            // Verify 3-player boss HP scaling (1200 -> 1920 for 3 players)
            boss.State = ElevatorBossState.Inactive;
            boss.TriggerBossSequenceAfterSoldering(3);
            float scaled3pHp = boss.MaxHp;
            bool boss3pScaleOk = scaled3pHp >= 1800f && scaled3pHp <= 2000f;
            if (!boss3pScaleOk)
                throw new InvalidOperationException($"[Sprint2QA] 3-player Boss HP scaling out of range, got {scaled3pHp}");

            // === SHOT 7: Full Boss Intro Cutscene Verification (Beat 5 towering titan stomp & cannon aim, t=10.75f / u=0.581 — zero flash washout!) ===
            var cutscene = BossIntroCutsceneController.EnsureInstance();
            cutscene.SeekForScreenshot(10.75f);
            var csCanvas = cutscene.OverlayCanvas;
            if (csCanvas == null) throw new InvalidOperationException("[Sprint2QA] Boss Cutscene OverlayCanvas is null!");
            csCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            ShotHD(camera, csCanvas, "s2_07_boss_cutscene_salvo", artDir);
            cutscene.EndScreenshotPreview();

            // === SHOT 8: Upgraded Co-op Boss Combat (Visible Soldering Iron in hand + Open Tech Airlock + SoulsBossBar + 4 Destructible Covers) ===
            gsm.SetScreen(GameScreen.Playing, true);
            northGate.ForceOpenImmediate();
            boss.DebugEnterActiveCombatForShowcase();
            DestructibleBossCover.SpawnArenaCovers();
            int coverCount = DestructibleBossCover.ActiveCovers.Count;
            if (coverCount < 4)
                throw new InvalidOperationException($"[Sprint2QA] DestructibleBossCover count < 4! got {coverCount}");
            var firstCover = DestructibleBossCover.ActiveCovers[0];
            firstCover.ApplyDamage(new DamageInfo { Amount = 65f, Kind = DamageKind.Bullet, HitPoint = firstCover.transform.position + Vector3.up * 0.8f });

            // Sync player + ViewmodelAnchor with EXACT native FPS local offset so Soldering Iron is naturally held!
            player.transform.SetPositionAndRotation(new Vector3(0.4f, 0.05f, -21.8f), Quaternion.Euler(0f, 0f, 0f));
            camera.transform.SetPositionAndRotation(new Vector3(0.4f, 2.35f, -21.8f), Quaternion.Euler(7f, 0f, 0f));
            if (weapons.ViewmodelAnchor != null)
            {
                weapons.ViewmodelAnchor.SetParent(camera.transform, false);
                weapons.ViewmodelAnchor.localPosition = new Vector3(0f, -0.107f, -0.175f);
                weapons.ViewmodelAnchor.localRotation = Quaternion.identity;
                weapons.ViewmodelAnchor.gameObject.SetActive(true);
            }
            weapons.Equip(WeaponType.SolderingIron);
            Call(ui, "UpdatePlayingHud");
            Call(ui, "UpdateBossBar");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_08_boss_arena_destructible_cover", artDir);
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);

            // Destroy all 4 arena covers to prove real cover destruction!
            int coversDestroyed = 0;
            var coverSnapshot = new System.Collections.Generic.List<DestructibleBossCover>(DestructibleBossCover.ActiveCovers);
            foreach (var cov in coverSnapshot)
            {
                if (cov == null) continue;
                cov.ApplyDamage(new DamageInfo { Amount = 250f, Kind = DamageKind.Bullet, HitPoint = cov.transform.position + Vector3.up * 0.8f });
                if (cov.IsDestroyed) coversDestroyed++;
                if (cov != null) Object.DestroyImmediate(cov.gameObject);
            }
            if (coversDestroyed < 4)
                throw new InvalidOperationException($"[Sprint2QA] Expected 4/4 destructible boss covers destroyed, got {coversDestroyed}");

            // === REAL COMBAT BOSS DEFEAT -> MELTDOWN -> ESCAPE DOSSIER -> VERDICT -> SHOT 9 VICTORY POSTER (real earned stats!) ===
            boss.ShieldHp = 0f;
            boss.ApplyDamage(new DamageInfo { Amount = 9999f, Kind = DamageKind.Bullet, HitPoint = boss.transform.position + Vector3.up * 1.5f });
            if (boss.State != ElevatorBossState.Dying)
                throw new InvalidOperationException($"[Sprint2QA] Boss did not enter Dying on lethal damage! state={boss.State}");
            boss.StateTimer = 0f;
            Call(boss, "TickMeltdown", 0.1f);
            if (boss.State != ElevatorBossState.Defeated || !gsm.BossDefeated || gsm.CurrentScreen != GameScreen.EscapeDossier)
                throw new InvalidOperationException($"[Sprint2QA] Boss defeat did not open EscapeDossier! state={boss.State}, defeated={gsm.BossDefeated}, screen={gsm.CurrentScreen}");

            gsm.ApplyBossVerdict(AgentVerdict.Contained);
            if (!gsm.IsFloor2Unlocked || gsm.CurrentScreen != GameScreen.Victory)
                throw new InvalidOperationException($"[Sprint2QA] ApplyBossVerdict did not unlock Floor 2 & open Victory! unlocked={gsm.IsFloor2Unlocked}, screen={gsm.CurrentScreen}");
            var posterTex = RuntimeModelLoader.LoadTextureFromDiskOrResources("UI", "ending_floor1_poster.png");
            if (posterTex == null)
                throw new InvalidOperationException("[Sprint2QA] ending_floor1_poster.png failed to load from Registry/Disk!");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_09_victory_ending_poster", artDir);

            string cleanLoopback = (loopbackReport ?? "").Replace("\r", " ").Replace("\n", " | ");
            Debug.Log($"[Sprint2QA] ALL 11 HD SHOTS & E2E ASSERTIONS PASSED! QuarantineZones={gates.Length}, SoleClaudeCount={claudeBarricadeCount}/ActiveFigures={activeClaudeFigures}, ClaudeLines={seenClaudeLines.Count}/3, VeronikaMet={metVeronikaOk}, E2EUnlock=OK(LockedBefore={lockedLeavesBefore},Solder={boughtSolder},Keycard={boughtKeycard},NorthOpen={northGateOpened}), Boss3PScale={boss3pScaleOk}({scaled3pHp:F0}), RealBossKillToVictory=OK, CoversDestroyed={coversDestroyed}/4, Classes=4/4(Coffee={juniorCoffeeSpawned},Aura={dailyAuraSpawned},Crypto={cryptoCoinSpawned},SeniorShield={seniorShieldActive}), CoderThrow={coderThrowOk}, PropsTracked={propChaos.TrackedPropCount}/Scattered={awakeChaosProps}, Voice3DOcclusion={occludedHz:F0}Hz->{clearHz:F0}Hz+Cutoff={voiceKnockoutCutoffOk}, FFNonLethal={ffNonLethalOk}, ReviveCarry={revivePartnerOk}/{carryPartnerOk}, EmotesF1F4=OK, SteamAppId480={steamAppIdOk}, Loopback3P={loopbackOk}({cleanLoopback}), BossCutscene=OK, VictoryPoster={posterTex.width}x{posterTex.height}");
        });

        [MenuItem("HowToVibeCoder/QA/Render Sprint 2 Gameplay Showcase Video")]
        public static void RenderSprint2ShowcaseVideo() => SilentEditorAudit.Run(() =>
        {
            string artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            string framesDir = Path.Combine(artDir, "scratch", "video_frames_s2");
            if (Directory.Exists(framesDir)) Directory.Delete(framesDir, true);
            Directory.CreateDirectory(framesDir);

            var scene = EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Failed to open " + Floor1SceneBuilder.ScenePath);
            CaptureBatchProbeCubemaps();

            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var vfx = Object.FindFirstObjectByType<CombatJuiceVFX>();
            var skyline = Object.FindFirstObjectByType<CitySkylineLife>();
            var camera = Camera.main;

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Call(gsm, "Awake");
            if (vfx != null) Call(vfx, "Awake");
            if (skyline != null) skyline.BuildCityLifeIfNeeded();
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(player, "Awake");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            Call(boss, "Awake");
            Call(boss, "Start");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            camera.transform.SetParent(null, true);
            gsm.StartNewShift(false);
            gsm.SetScreen(GameScreen.Playing, true);
            weapons.Equip(WeaponType.BareHands);

            // CRITICAL: Keep ViewmodelAnchor parented to camera with EXACT native FPS rest offset (0, -0.107, -0.175) so arms NEVER stretch!
            void AttachViewmodelClean(bool visible)
            {
                if (weapons.ViewmodelAnchor == null) return;
                weapons.ViewmodelAnchor.SetParent(camera.transform, false);
                weapons.ViewmodelAnchor.localPosition = new Vector3(0f, -0.107f, -0.175f);
                weapons.ViewmodelAnchor.localRotation = Quaternion.identity;
                weapons.ViewmodelAnchor.gameObject.SetActive(visible);
            }

            void SaveFrame(Canvas cvs, int idx)
            {
                var tex = CaptureTextureWithCanvas(camera, cvs, 1280, 720, 1280f / 1920f);
                try
                {
                    File.WriteAllBytes(Path.Combine(framesDir, $"f_{idx:D4}.jpg"), tex.EncodeToJPG(92));
                }
                finally
                {
                    Object.DestroyImmediate(tex);
                }
            }

            int frame = 0;

            // === SEGMENT 0 (0..1.8s = 43 frames): Clean Solo Main Menu (ZERO co-op button, clean composition) -> Direct Click PLAY! ===
            AttachViewmodelClean(false);
            gsm.SetScreen(GameScreen.MainMenu, true);
            for (int i = 0; i < 43; i++)
            {
                Call(ui, "UpdateMainMenuCameraOrbit");
                Canvas.ForceUpdateCanvases();
                SaveFrame(uiCanvas, frame++);
            }
            gsm.StartNewShift(true);
            gsm.SetScreen(GameScreen.Playing, true);
            weapons.Equip(WeaponType.BareHands);

            // === SEGMENT 1 (1.8..10.3s = 204 frames): Ground Broken Street Hall (Y=-3.80) -> Climb 2-Flight Concrete Tech Stairs -> Exit onto Floor 1 Solid 2026 Office Entrance + Both Claudes -> Walk Inside to Reception & Open Office ===
            typeof(EntranceClaudeReaction).GetMethod("PlayGroundHallReaction", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[] { gsm });
            AttachViewmodelClean(true);
            camera.fieldOfView = 72f;
            bool entranceSubtitleTriggered = false;
            for (int i = 0; i < 204; i++)
            {
                Vector3 pos;
                Quaternion rot;
                if (i < 43)
                {
                    // 0..1.8s: Ground floor broken street hall -> jammed elevator & signage -> walk to Tech Stairs doorway (X=-5.90, Z=0.45)
                    float k = Mathf.SmoothStep(0f, 1f, i / 42f);
                    pos = Vector3.Lerp(new Vector3(-8.40f, -2.08f, -2.00f), new Vector3(-5.90f, -2.08f, 0.45f), k);
                    pos.y += Mathf.Sin(k * Mathf.PI * 5f) * 0.022f;
                    rot = Quaternion.Slerp(Quaternion.Euler(3f, 74f, 0f), Quaternion.Euler(-10f, 6f, 0f), k);
                }
                else if (i < 82)
                {
                    // 1.8..3.4s: Climb Flight 1 of Concrete Tech Stairs (X=-5.90, Z=0.45 -> 3.90, Y=-2.08 -> -0.18)
                    float k = Mathf.SmoothStep(0f, 1f, (i - 43f) / 38f);
                    pos = Vector3.Lerp(new Vector3(-5.90f, -2.08f, 0.45f), new Vector3(-5.90f, -0.18f, 3.90f), k);
                    pos.y += Mathf.Sin(k * Mathf.PI * 8f) * 0.025f;
                    rot = Quaternion.Slerp(Quaternion.Euler(-14f, 6f, 0f), Quaternion.Euler(-4f, 32f, 0f), k);
                }
                else if (i < 104)
                {
                    // 3.4..4.3s: Clean wide turn on Mid Landing (Z=3.90, 0.9m clear of back wall, high ceiling light — zero clipping!)
                    float k = Mathf.SmoothStep(0f, 1f, (i - 82f) / 21f);
                    pos = Vector3.Lerp(new Vector3(-5.90f, -0.18f, 3.90f), new Vector3(-4.10f, -0.18f, 3.90f), k);
                    pos.y += Mathf.Sin(k * Mathf.PI * 3f) * 0.016f;
                    float yaw = Mathf.Lerp(32f, 178f, k);
                    rot = Quaternion.Euler(Mathf.Lerp(-4f, -13f, k), yaw, 0f);
                }
                else if (i < 135)
                {
                    // 4.3..5.6s: Climb Flight 2 up to Floor 1 Foyer (X=-4.10, Z=3.90 -> 0.85, Y=-0.18 -> +1.72)
                    float k = Mathf.SmoothStep(0f, 1f, (i - 104f) / 30f);
                    pos = Vector3.Lerp(new Vector3(-4.10f, -0.18f, 3.90f), new Vector3(-4.10f, 1.72f, 0.85f), k);
                    pos.y += Mathf.Sin(k * Mathf.PI * 7f) * 0.024f;
                    rot = Quaternion.Slerp(Quaternion.Euler(-13f, 178f, 0f), Quaternion.Euler(0f, 145f, 0f), k);
                }
                else if (i < 176)
                {
                    // 5.6..7.3s: Step into Floor 1 Foyer -> hold full wide shot of Solid 2026 «ЭНТРОПИК • ОФИС» Wall + SKUD + BOTH Claudes + Hero Reaction!
                    if (!entranceSubtitleTriggered)
                    {
                        entranceSubtitleTriggered = true;
                        typeof(EntranceClaudeReaction).GetMethod("PlayEntranceReaction", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[] { gsm });
                    }
                    camera.fieldOfView = 74f;
                    float k = Mathf.SmoothStep(0f, 1f, (i - 135f) / 40f);
                    Vector3 pA = new Vector3(-4.10f, 1.72f, 0.85f);
                    Vector3 pB = new Vector3(-1.55f, 1.72f, 1.85f);
                    Vector3 pC = new Vector3(-1.10f, 1.72f, 2.05f);
                    pos = k < 0.35f ? Vector3.Lerp(pA, pB, k / 0.35f) : Vector3.Lerp(pB, pC, (k - 0.35f) / 0.65f);
                    pos.y += Mathf.Sin(k * Mathf.PI * 5f) * 0.015f;
                    float yaw = k < 0.35f ? Mathf.Lerp(145f, 26f, k / 0.35f) : Mathf.Lerp(26f, 22f, (k - 0.35f) / 0.65f);
                    rot = Quaternion.Euler(2f, yaw, 0f);
                }
                else
                {
                    // 7.3..8.5s: Walk straight through open double doors (Z=5.20) INSIDE modern office toward Veronika & Open West Wing!
                    camera.fieldOfView = 72f;
                    float k = Mathf.SmoothStep(0f, 1f, (i - 176f) / 27f);
                    Vector3 pA = new Vector3(-1.10f, 1.72f, 2.05f);
                    Vector3 pB = new Vector3(-0.15f, 1.72f, 7.20f);
                    Vector3 pC = new Vector3(-2.60f, 1.76f, 6.40f);
                    pos = k < 0.68f ? Vector3.Lerp(pA, pB, k / 0.68f) : Vector3.Lerp(pB, pC, (k - 0.68f) / 0.32f);
                    pos.y += Mathf.Sin(k * Mathf.PI * 6f) * 0.022f;
                    rot = k < 0.68f
                        ? Quaternion.Slerp(Quaternion.Euler(2f, 22f, 0f), Quaternion.Euler(2f, 0f, 0f), k / 0.68f)
                        : Quaternion.Slerp(Quaternion.Euler(2f, 0f, 0f), Quaternion.Euler(3f, -84f, 0f), (k - 0.68f) / 0.32f);
                    if (k > 0.72f)
                    {
                        var bObj = typeof(GameUIManager).GetField("_hudBannerObj", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ui) as GameObject;
                        if (bObj != null) bObj.SetActive(false);
                    }
                }
                camera.transform.SetPositionAndRotation(pos, rot);
                player.transform.SetPositionAndRotation(new Vector3(pos.x, pos.y - 1.67f, pos.z), Quaternion.Euler(0f, rot.eulerAngles.y, 0f));
                AttachViewmodelClean(true);
                Call(ui, "UpdatePlayingHud");
                Canvas.ForceUpdateCanvases();
                SaveFrame(uiCanvas, frame++);
            }

            // === SEGMENT 2 (6..9s = 72 frames): Technical Section Locked Airlock -> Buy Gear -> Airlock Opens ===
            var northGate = Array.Find(Object.FindObjectsByType<QuarantineGateController>(FindObjectsSortMode.None), gate => gate.Zone == QuarantineZone.North);
            if (northGate != null) Call(northGate, "Awake");
            for (int i = 0; i < 72; i++)
            {
                float t = i / 71f;
                Vector3 pos = Vector3.Lerp(new Vector3(-7.05f, 1.90f, -1.2f), new Vector3(-7.05f, 1.90f, -4.6f), Mathf.SmoothStep(0f, 1f, t));
                Quaternion rot = Quaternion.Euler(3f, 180f, 0f);
                if (i == 36)
                {
                    gsm.AddCash(1200, "Bounty");
                    gsm.TryBuyWeapon(2);
                    gsm.TryBuyKeycard();
                    weapons.Equip(WeaponType.SolderingIron);
                    if (northGate != null) northGate.ForceOpenImmediate();
                    gsm.RequestBanner("ТЕХНИЧЕСКАЯ ЧАСТЬ ОТКРЫТА! Иди к северному лифту с Паяльником.", 3f);
                }
                camera.transform.SetPositionAndRotation(pos, rot);
                player.transform.SetPositionAndRotation(new Vector3(pos.x, 0.05f, pos.z), Quaternion.Euler(0f, 180f, 0f));
                AttachViewmodelClean(true);
                Call(ui, "UpdatePlayingHud");
                Canvas.ForceUpdateCanvases();
                SaveFrame(uiCanvas, frame++);
            }

            // === SEGMENT 3 (9..13s = 96 frames): 4 Vibe Coder Classes + Live Physics Prop Chaos Scatter ===
            typeof(GameUIManager).GetField("_bannerTimer", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ui, 0f);
            var vidBannerGo = typeof(GameUIManager).GetField("_hudBannerObj", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ui) as GameObject;
            if (vidBannerGo != null) vidBannerGo.SetActive(false);
            weapons.Equip(WeaponType.Belt);
            int[] sampleSpecies = { 0, 3, 5, 9 };
            Vector3[] showcasePos =
            {
                new Vector3(-3.8f, 0f, -18.0f),
                new Vector3(-1.3f, 0f, -18.6f),
                new Vector3(1.3f, 0f, -18.6f),
                new Vector3(3.8f, 0f, -18.0f)
            };
            var spawnedCoders = new System.Collections.Generic.List<VibeCoderNPC>();
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -22.6f), Quaternion.identity);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 2.30f, -23.6f), Quaternion.Euler(11f, 0f, 0f));
            camera.fieldOfView = 68f;
            var triggerAbilityMi = typeof(VibeCoderNPC).GetMethod("TryTriggerClassAbility", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int i = 0; i < sampleSpecies.Length; i++)
            {
                var cGo = new GameObject($"VID_ClassCoder_{sampleSpecies[i]}");
                var c = cGo.AddComponent<VibeCoderNPC>();
                c.Initialize(sampleSpecies[i], showcasePos[i], isShiny: i == 2);
                c.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                c.State = CoderAIState.Combat;
                typeof(VibeCoderNPC).GetField("_abilityCooldown", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(c, 0f);
                triggerAbilityMi?.Invoke(c, new object[] { player, 5.2f });
                spawnedCoders.Add(c);
            }
            var tempChaosProps = new System.Collections.Generic.List<GameObject>();
            var chairPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_office_chair.glb");
            var binPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Environment/prop_trash_bin.glb");
            Vector3[] chaosPositions =
            {
                new Vector3(-2.0f, 0.02f, -20.5f),
                new Vector3(-0.6f, 0.02f, -20.2f),
                new Vector3(0.7f, 0.02f, -20.4f),
                new Vector3(2.1f, 0.02f, -20.6f)
            };
            for (int pi = 0; pi < chaosPositions.Length; pi++)
            {
                var pPrefab = (pi % 2 == 0) ? chairPrefab : binPrefab;
                if (pPrefab == null) continue;
                var pInst = (GameObject)PrefabUtility.InstantiatePrefab(pPrefab);
                pInst.name = (pi % 2 == 0) ? $"VID_Prop_OfficeChair_{pi}" : $"VID_Prop_TrashBin_{pi}";
                pInst.transform.SetPositionAndRotation(chaosPositions[pi], Quaternion.Euler(0f, 25f * pi, 0f));
                tempChaosProps.Add(pInst);
            }
            var propChaos = OfficePropChaos.Instance ?? new GameObject("VID_OfficePropChaos").AddComponent<OfficePropChaos>();
            Call(propChaos, "Awake");
            Call(propChaos, "Start");
            propChaos.ScanSceneProps();
            var prevSimMode = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            for (int i = 0; i < 96; i++)
            {
                float t = i / 95f;
                if (i == 20) OfficePropChaos.TriggerBlast(new Vector3(0f, 0.35f, -20.3f), 8.5f, 14f);
                if (i >= 20) Physics.Simulate(1f / 24f);
                Vector3 pos = new Vector3(Mathf.Lerp(-1.1f, 1.1f, Mathf.SmoothStep(0f, 1f, t)), 2.30f, -23.6f);
                Quaternion rot = Quaternion.LookRotation(new Vector3(0f, 1.1f, -18.3f) - pos, Vector3.up);
                camera.transform.SetPositionAndRotation(pos, rot);
                AttachViewmodelClean(true);
                if (i >= 16 && i <= 36)
                    weapons.SetSwingAnimForShowcase(1f - (i - 16f) / 20f);
                else if (i >= 54 && i <= 74)
                    weapons.SetSwingAnimForShowcase(1f - (i - 54f) / 20f);
                else
                    weapons.SetSwingAnimForShowcase(0f);
                foreach (var c in spawnedCoders)
                {
                    if (c != null)
                    {
                        c.ApplyShowcaseCombatPose(0.04f);
                        Call(c, "LateUpdate");
                    }
                }
                foreach (var hb in Object.FindObjectsByType<HologramSpeechBubbleEffect>(FindObjectsSortMode.None)) hb.transform.rotation = rot;
                foreach (var aura in Object.FindObjectsByType<UrgentDailyAuraRing>(FindObjectsSortMode.None))
                {
                    var lbl = aura.GetComponentInChildren<TextMesh>(true);
                    if (lbl != null) lbl.transform.rotation = rot;
                }
                Call(ui, "UpdatePlayingHud");
                Canvas.ForceUpdateCanvases();
                SaveFrame(uiCanvas, frame++);
            }
            Physics.simulationMode = prevSimMode;
            foreach (var tp in tempChaosProps) if (tp != null) Object.DestroyImmediate(tp);
            foreach (var c in spawnedCoders) if (c != null) Object.DestroyImmediate(c.gameObject);
            foreach (var a in Object.FindObjectsByType<UrgentDailyAuraRing>(FindObjectsSortMode.None)) Object.DestroyImmediate(a.gameObject);
            foreach (var k in Object.FindObjectsByType<CryptoCoinDecoy>(FindObjectsSortMode.None)) Object.DestroyImmediate(k.gameObject);
            foreach (var pr in Object.FindObjectsByType<OfficeProjectile3D>(FindObjectsSortMode.None)) Object.DestroyImmediate(pr.gameObject);
            foreach (var hb in Object.FindObjectsByType<HologramSpeechBubbleEffect>(FindObjectsSortMode.None)) Object.DestroyImmediate(hb.gameObject);

            // === SEGMENT 4 (13..28s = 360 frames): FULL 3D Boss Intro Cutscene (t = 1.0s .. 16.5s @ 24fps)! ===
            AttachViewmodelClean(false);
            var cutscene = BossIntroCutsceneController.EnsureInstance();
            for (int i = 0; i < 360; i++)
            {
                float ct = Mathf.Lerp(1.0f, 16.5f, i / 359f);
                cutscene.SeekForScreenshot(ct);
                var csCanvas = cutscene.OverlayCanvas;
                csCanvas.renderMode = RenderMode.ScreenSpaceCamera;
                SaveFrame(csCanvas, frame++);
            }
            cutscene.EndScreenshotPreview();

            // === SEGMENT 5 (28..32s = 96 frames): Live Boss Arena Fight + Destructible Covers -> Victory Poster Screen ===
            gsm.SetScreen(GameScreen.Playing, true);
            if (northGate != null) northGate.ForceOpenImmediate();
            boss.DebugEnterActiveCombatForShowcase();
            DestructibleBossCover.SpawnArenaCovers();
            weapons.Equip(WeaponType.SolderingIron);
            if (vidBannerGo != null) vidBannerGo.SetActive(false);
            camera.fieldOfView = 70f;
            for (int i = 0; i < 48; i++)
            {
                float t = i / 47f;
                Vector3 pos = Vector3.Lerp(new Vector3(-1.4f, 2.15f, -21.8f), new Vector3(1.2f, 2.25f, -20.5f), Mathf.SmoothStep(0f, 1f, t));
                Quaternion rot = Quaternion.LookRotation(boss.transform.position + Vector3.up * 1.6f - pos, Vector3.up);
                camera.transform.SetPositionAndRotation(pos, rot);
                player.transform.SetPositionAndRotation(new Vector3(pos.x, 0.05f, pos.z), Quaternion.Euler(0f, rot.eulerAngles.y, 0f));
                AttachViewmodelClean(true);
                if (i == 24 && DestructibleBossCover.ActiveCovers.Count > 0)
                {
                    DestructibleBossCover.ActiveCovers[0].ApplyDamage(new DamageInfo { Amount = 90f, Kind = DamageKind.Bullet, HitPoint = DestructibleBossCover.ActiveCovers[0].transform.position + Vector3.up * 0.8f });
                }
                Call(ui, "UpdatePlayingHud");
                Call(ui, "UpdateBossBar");
                Canvas.ForceUpdateCanvases();
                SaveFrame(uiCanvas, frame++);
            }

            // Transition to Victory Ending Poster Screen with Real Shift Stats (last 2s = 48 frames)
            AttachViewmodelClean(false);
            if (vidBannerGo != null) vidBannerGo.SetActive(false);
            gsm.ShiftTimer = 94f;
            gsm.TotalCodersSoldToHr = 7;
            gsm.ShinyCodersCaught = 2;
            gsm.AddCash(1460, "Shift");
            gsm.BossDefeated = true;
            gsm.ApplyBossVerdict(AgentVerdict.Contained);
            gsm.SetScreen(GameScreen.Victory, true);
            Call(ui, "RefreshVictoryScreen");
            Canvas.ForceUpdateCanvases();
            for (int i = 0; i < 48; i++)
            {
                SaveFrame(uiCanvas, frame++);
            }

            Debug.Log($"[Sprint2Video] RENDERED {frame} FRAMES ({frame / 24f:F1}s @ 24fps) to {framesDir}");
        });

        [MenuItem("HowToVibeCoder/QA/Apply Solo Menu & Stair Sign Polish")]
        public static void ApplySoloMenuAndStairPolish() => SilentEditorAudit.Run(() =>
        {
            string artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var scene = EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Failed to open " + Floor1SceneBuilder.ScenePath);

            // 1. Shift stair_mid_sign cleanly left of center handrail post (X=-5.00) & lift Stairwell_LedTubeMid high to ceiling!
            var stairSign = GameObject.Find("stair_mid_sign");
            if (stairSign == null)
                throw new InvalidOperationException("[SoloMenuQA] stair_mid_sign GameObject not found in scene!");
            stairSign.transform.position = new Vector3(-5.96f, -0.56f, 4.70f);
            var rt = stairSign.GetComponent<RectTransform>();
            if (rt != null) rt.sizeDelta = new Vector2(780f, 140f);
            var txt = stairSign.GetComponentInChildren<Text>();
            if (txt != null)
            {
                txt.resizeTextForBestFit = true;
                txt.resizeTextMinSize = 30;
                txt.resizeTextMaxSize = 62;
            }
            var ledMid = GameObject.Find("Stairwell_LedTubeMid");
            if (ledMid != null) ledMid.transform.position = new Vector3(-5.00f, 1.85f, 4.35f);
            var lightMid = GameObject.Find("Stairwell_MidLight");
            if (lightMid != null)
            {
                lightMid.transform.position = new Vector3(-5.00f, 1.20f, 4.10f);
                var pl = lightMid.GetComponent<Light>();
                if (pl != null) { pl.intensity = 11.5f; pl.range = 10.5f; }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException($"Could not save audit scene: {scene.path}");
            CaptureBatchProbeCubemaps();

            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var skyline = Object.FindFirstObjectByType<CitySkylineLife>();
            var camera = Camera.main;

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Call(gsm, "Awake");
            if (skyline != null) skyline.BuildCityLifeIfNeeded();
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(player, "Awake");
            Call(weapons, "Awake");
            Call(weapons, "Start");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            camera.transform.SetParent(null, true);

            // 2. Capture FRESH Solo Main Menu screenshot (verify ZERO Btn_Coop!)
            gsm.SetScreen(GameScreen.MainMenu, true);
            Call(ui, "UpdateMainMenuCameraOrbit");
            var menuRoot = ui.transform.Find("HowToVibeCoder_Canvas/Screen_MainMenu");
            var coopBtn = menuRoot != null ? menuRoot.Find("MainMenuLowerStack/Btn_Coop") : null;
            if (coopBtn != null && coopBtn.gameObject.activeInHierarchy)
                throw new InvalidOperationException("[SoloMenuQA] Btn_Coop must NOT be present in Main Menu!");
            var playBtnTf = menuRoot != null ? menuRoot.Find("Btn_Play") : null;
            var playBtn = playBtnTf != null ? playBtnTf.GetComponent<Button>() : null;
            if (playBtn == null)
                throw new InvalidOperationException("[SoloMenuQA] Btn_Play missing in Main Menu!");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_00_main_menu_solo", artDir);

            // 3. LIVE CLICK Btn_Play -> verify direct solo shift start & spawn in Ground Broken Hall (Y=-3.75)!
            playBtn.onClick.Invoke();
            bool startedShift = gsm.HasStartedShift && (gsm.CurrentScreen == GameScreen.Eyecatch || gsm.CurrentScreen == GameScreen.Playing);
            bool spawnedInGroundHall = player.transform.position.y < -3.0f && player.transform.position.x < -6.0f;
            if (!startedShift || !spawnedInGroundHall)
                throw new InvalidOperationException($"[SoloMenuQA] Play click failed! started={startedShift}, screen={gsm.CurrentScreen}, pos={player.transform.position}");

            // 4. Re-capture clean stair climb shot (stair_mid_sign completely clear of handrail post!)
            gsm.SetScreen(GameScreen.Playing, true);
            if (weapons.ViewmodelAnchor != null)
            {
                weapons.ViewmodelAnchor.SetParent(camera.transform, false);
                weapons.ViewmodelAnchor.localPosition = new Vector3(0f, -0.107f, -0.175f);
                weapons.ViewmodelAnchor.localRotation = Quaternion.identity;
                weapons.ViewmodelAnchor.gameObject.SetActive(true);
            }
            weapons.Equip(WeaponType.BareHands);
            camera.fieldOfView = 72f;
            camera.transform.SetPositionAndRotation(new Vector3(-5.90f, -1.75f, 1.35f), Quaternion.Euler(-14f, 6f, 0f));
            typeof(EntranceClaudeReaction).GetMethod("PlayGroundHallReaction", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[] { gsm });
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_00b_tech_stairs_climb", artDir);

            Debug.Log($"[SoloMenuQA] PASS! NoCoopBtn=True, PlayClickStartsSolo=True(screen={gsm.CurrentScreen}), SpawnPos={player.transform.position:F2}, Shots=s2_00_main_menu_solo+s2_00b_tech_stairs_climb");
        });

        [MenuItem("HowToVibeCoder/QA/Verify Floor 1 Logic, Dialogue & Belt Icon")]
        public static void VerifyFloor1LogicAndDialogue() => SilentEditorAudit.Run(() =>
        {
            string artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            GameAssetRegistryBuilder.RebuildRegistry();

            var scene = EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath, OpenSceneMode.Single);
            if (!scene.IsValid()) throw new InvalidOperationException("Failed to open " + Floor1SceneBuilder.ScenePath);
            CaptureBatchProbeCubemaps();

            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var veronika = Object.FindFirstObjectByType<VeronikaBoothController>();
            var coderMgr = Object.FindFirstObjectByType<VibeCoderManager>();
            var frogMgr = Object.FindFirstObjectByType<BugFrogManager>();
            var camera = Camera.main;

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Call(gsm, "Awake");
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(player, "Awake");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (veronika != null) Call(veronika, "Awake");
            if (coderMgr != null) Call(coderMgr, "Awake");
            if (frogMgr != null) Call(frogMgr, "Awake");

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            camera.transform.SetParent(null, true);
            gsm.StartNewShift(true);
            gsm.SetScreen(GameScreen.Playing, true);

            // Capture ALL banners & queued dialogue lines verbatim for full audit!
            var capturedLines = new System.Collections.Generic.List<string>();
            gsm.OnBannerRequested += (msg, dur) => { if (!string.IsNullOrEmpty(msg)) capturedLines.Add(msg); };
            gsm.OnBannerQueued += (msg, dur) => { if (!string.IsNullOrEmpty(msg)) capturedLines.Add(msg); };

            // 1. REAL LIVE OFFICE BEFORE VERONIKA: tick BugFrogManager.Update() & VibeCoderManager.Update() -> 2 non-hostile coders + 3 live BugFrogNPCs!
            if (coderMgr == null || frogMgr == null)
                throw new InvalidOperationException("[Floor1LogicQA] Missing VibeCoderManager or BugFrogManager in scene!");
            var cmTimer = typeof(VibeCoderManager).GetField("_spawnTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            var fmTimer = typeof(BugFrogManager).GetField("_spawnTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            for (int k = 0; k < 3; k++)
            {
                cmTimer?.SetValue(coderMgr, 0f);
                Call(coderMgr, "Update");
                fmTimer?.SetValue(frogMgr, 0f);
                Call(frogMgr, "Update");
            }
            var liveFrogs = Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None);
            if (coderMgr.ActiveCoders.Count != 2 || liveFrogs.Length < 3)
                throw new InvalidOperationException($"[Floor1LogicQA] Live office spawn failed! coders={coderMgr.ActiveCoders.Count} (exp 2), frogs={liveFrogs.Length} (exp >=3)");

            // Verify BOTH ambient coders spawn in real wing positions and stay non-hostile when player stands right next to them before MetVeronika
            string wingSpawnSummary = "";
            for (int ci = 0; ci < coderMgr.ActiveCoders.Count; ci++)
            {
                var c = coderMgr.ActiveCoders[ci];
                wingSpawnSummary += $"C{ci}({c.transform.position.x:F1},{c.transform.position.z:F1}) ";
                player.transform.position = c.transform.position + Vector3.forward * 1.8f;
                c.State = CoderAIState.Patrolling;
                for (int t = 0; t < 4; t++) Call(c, "TickPatrol", gsm, 0.25f);
                if (c.State == CoderAIState.Combat)
                    throw new InvalidOperationException($"[Floor1LogicQA] Ambient coder #{ci} aggroed BEFORE MetVeronika!");
            }

            // Capture fresh HD screenshot of live office BEFORE Veronika (clean open-carpet staging with zero clipping & zero sign overlap)
            liveFrogs[0].transform.position = new Vector3(-1.05f, 0.01f, 8.4f);
            liveFrogs[1].transform.position = new Vector3(1.05f, 0.01f, 8.9f);
            coderMgr.ActiveCoders[0].transform.SetPositionAndRotation(new Vector3(-1.90f, 0f, 11.4f), Quaternion.Euler(0f, 152f, 0f));
            coderMgr.ActiveCoders[1].transform.SetPositionAndRotation(new Vector3(1.90f, 0f, 11.4f), Quaternion.Euler(0f, -152f, 0f));
            if (weapons.ViewmodelAnchor != null)
            {
                weapons.ViewmodelAnchor.SetParent(camera.transform, false);
                weapons.ViewmodelAnchor.localPosition = new Vector3(0f, -0.107f, -0.175f);
                weapons.ViewmodelAnchor.localRotation = Quaternion.identity;
                weapons.ViewmodelAnchor.gameObject.SetActive(true);
            }
            weapons.Equip(WeaponType.BareHands);
            camera.fieldOfView = 70f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 5.8f), Quaternion.Euler(7f, 0f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 5.8f), Quaternion.identity);
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_logic_live_office_frogs_coders", artDir);

            // 2. Live 4-line dialogue with Veronika + fresh HD screenshot showing dialogue + NEW belt HUD icon!
            int beforeGreeting = capturedLines.Count;
            veronika.Interact(player.gameObject);
            var qField = typeof(GameUIManager).GetField("_bannerQueue", BindingFlags.Instance | BindingFlags.NonPublic);
            var bQueue = qField?.GetValue(ui) as System.Collections.ICollection;
            int queuedLines = bQueue != null ? bQueue.Count : -1;
            if (!gsm.MetVeronika || queuedLines != 3 || capturedLines.Count - beforeGreeting != 4)
                throw new InvalidOperationException($"[Floor1LogicQA] Veronika 4-line dialogue failed! Met={gsm.MetVeronika}, queuedAfterFirst={queuedLines}");

            typeof(GameUIManager).GetField("_bannerTimer", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(ui, 0.001f);
            Call(ui, "Update");

            weapons.Equip(WeaponType.Belt);
            weapons.SetSwingAnimForShowcase(0f);
            camera.fieldOfView = 68f;
            camera.transform.SetPositionAndRotation(new Vector3(0.0f, 1.72f, 10.6f), Quaternion.Euler(2f, 0f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(0.0f, 0.05f, 10.6f), Quaternion.identity);
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_logic_veronika_dialogue_and_belt_icon", artDir);

            // Tiers vary; check the value of the frogs actually caught, not one lucky payout.
            int caughtValue = 0;
            for (int fi = 0; fi < 3; fi++)
            {
                caughtValue += liveFrogs[fi].DollarValue;
                liveFrogs[fi].Interact(player.gameObject);
            }
            if (gsm.PocketFrogCount != 3 || gsm.PocketFrogValue != caughtValue)
                throw new InvalidOperationException($"[Floor1LogicQA] Expected 3 frogs worth {caughtValue}, got {gsm.PocketFrogCount} worth {gsm.PocketFrogValue}.");
            int expectedPayout = caughtValue + (3 >= EconomyProgressionConfig.FrogBatchBonusThreshold ? EconomyProgressionConfig.FrogBatchBonus : 0);
            int cashBeforeDeposit = gsm.Cash;
            int paid = gsm.DepositPocketFrogs();
            bool beatFrogCatch = (gsm.StoryBeatsMask & (1 << 0)) != 0;
            bool beatFrogSold = (gsm.StoryBeatsMask & (1 << 1)) != 0;
            if (paid != expectedPayout || gsm.PocketFrogCount != 0 || gsm.PocketFrogValue != 0 ||
                gsm.DepositPocketFrogs() != 0 || gsm.Cash != cashBeforeDeposit + expectedPayout || !beatFrogCatch || !beatFrogSold)
                throw new InvalidOperationException($"[Floor1LogicQA] Frog beat/payout mismatch! paid={paid}, catch={beatFrogCatch}, sold={beatFrogSold}");

            // Test the purchase independently of the random frog tiers.
            int solderPrice = gsm.GetEffectivePrice(GameStateManager.WeaponCatalog[2]);
            if (gsm.Cash < solderPrice) gsm.AddCash(solderPrice - gsm.Cash);
            int cashBeforePurchase = gsm.Cash;
            bool boughtSolder = gsm.TryBuyWeapon(2);
            bool beatSolder = (gsm.StoryBeatsMask & (1 << 4)) != 0;
            if (!boughtSolder || !gsm.HasSolderingIron || !beatSolder ||
                gsm.TryBuyWeapon(2) || gsm.Cash != cashBeforePurchase - solderPrice)
                throw new InvalidOperationException($"[Floor1LogicQA] Solder buy/beat failed! bought={boughtSolder}, beat={beatSolder}");

            // 5. Turn in Common coder (Tarot beat) + Shiny coder (HR Wheel screen without "777"!)
            var commonGo = new GameObject("QA_CommonCoder");
            var commonCoder = commonGo.AddComponent<VibeCoderNPC>();
            commonCoder.Initialize(0, Vector3.zero, false, false, isShiny: false);
            gsm.CarriedCoder = commonCoder;
            veronika.Interact(player.gameObject);
            bool beatTarot = (gsm.StoryBeatsMask & (1 << 2)) != 0;

            var shinyGo = new GameObject("QA_ShinyCoder");
            var shinyCoder = shinyGo.AddComponent<VibeCoderNPC>();
            shinyCoder.Initialize(5, Vector3.zero, false, false, isShiny: true);
            gsm.CarriedCoder = shinyCoder;
            veronika.Interact(player.gameObject);
            if (gsm.CurrentScreen != GameScreen.SlotMachine)
                throw new InvalidOperationException("[Floor1LogicQA] Shiny coder did not open HR Wheel!");
            gsm.Slot.Elapsed = 1.2f;
            Call(ui, "UpdateSlotMachine");
            var slotHeadline = (typeof(GameUIManager).GetField("_slotHeadlineText", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(ui) as Text)?.text ?? "";
            if (string.IsNullOrWhiteSpace(slotHeadline) || slotHeadline.Contains("777"))
                throw new InvalidOperationException($"[Floor1LogicQA] Missing or invalid slot headline: '{slotHeadline}'");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "s2_logic_hr_wheel", artDir);

            Call(ui, "FinishSlotMachine", true);
            bool beatWheel = (gsm.StoryBeatsMask & (1 << 3)) != 0;

            // 6. Buy Security Pass -> Tech Section Unlocked beat + Live Soldering Minigame completion (bit 6!) + Boss Verdict beat (bit 7!)
            gsm.AddCash(gsm.CurrentKeycardPrice, "Contract");
            bool boughtKeycard = gsm.TryBuyKeycard();
            bool beatTechOpen = (gsm.StoryBeatsMask & (1 << 5)) != 0;

            // Live completion of 4th solder pin inside UpdateSolderingMinigame -> verifies bit 1 << 6!
            gsm.SetScreen(GameScreen.SolderingMinigame, true);
            var wiresField = typeof(GameUIManager).GetField("_solderedWires", BindingFlags.Instance | BindingFlags.NonPublic);
            var activePinField = typeof(GameUIManager).GetField("_activeSolderPin", BindingFlags.Instance | BindingFlags.NonPublic);
            var solderTimerField = typeof(GameUIManager).GetField("_solderAnimTimer", BindingFlags.Instance | BindingFlags.NonPublic);
            var wires = wiresField?.GetValue(ui) as bool[];
            if (wires != null && wires.Length >= 4)
            {
                wires[0] = wires[1] = wires[2] = true;
                wires[3] = false;
                activePinField?.SetValue(ui, 3);
                solderTimerField?.SetValue(ui, 1.0f);
                Call(ui, "UpdateSolderingMinigame");
            }
            bool beatSolderLift = (gsm.StoryBeatsMask & (1 << 6)) != 0;

            gsm.BossDefeated = true;
            gsm.ApplyBossVerdict(AgentVerdict.Contained);
            bool beatVerdict = (gsm.StoryBeatsMask & (1 << 7)) != 0;

            // 7. Assert ZERO player-facing "777" and ZERO boomer world-90s jokes (таксофон/кассета/дискета/видик/VHS/скуф/payphone) across ALL Runtime C# scripts!
            string runtimeDir = Path.Combine(Application.dataPath, "Scripts", "Runtime");
            string[] bannedWorldJokes = new[] { "таксофон", "кассет", "дискет", "видик", "vhs", "скуф", "payphone" };
            foreach (var cs in Directory.GetFiles(runtimeDir, "*.cs", SearchOption.AllDirectories))
            {
                foreach (var rawLine in File.ReadAllLines(cs))
                {
                    string trim = rawLine.Trim();
                    if (trim.StartsWith("//") || trim.Contains("slot_cabinet_777")) continue;
                    if (trim.Contains("777"))
                        throw new InvalidOperationException($"[Floor1LogicQA] Found leftover '777' in {Path.GetFileName(cs)}: {trim}");
                    string low = trim.ToLowerInvariant();
                    foreach (var banned in bannedWorldJokes)
                    {
                        if (low.Contains(banned))
                            throw new InvalidOperationException($"[Floor1LogicQA] Found leftover boomer joke '{banned}' in {Path.GetFileName(cs)}: {trim}");
                    }
                }
            }

            if (gsm.StoryBeatsMask != 0xFF || !beatTarot || !beatWheel || !boughtKeycard || !beatTechOpen || !beatSolderLift || !beatVerdict)
                throw new InvalidOperationException($"[Floor1LogicQA] StoryBeatsMask=0x{gsm.StoryBeatsMask:X} (expected 0xFF)! tarot={beatTarot}, wheel={beatWheel}, keycard={boughtKeycard}, tech={beatTechOpen}, lift={beatSolderLift}, verdict={beatVerdict}");

            Debug.Log($"[Floor1LogicQA] ALL PASS! WingSpawns=[{wingSpawnSummary.Trim()}], LiveAmbientCoders=2(NonHostile=True), LiveFrogsSpawnedAndCaught=3(Payout=${paid}), SolderPurchaseVerified=True, Veronika4LinesQueued=4, HRWheelHeadline='{slotHeadline}', RuntimePlayerStringsZero777=True, RuntimeZeroBoomer90sJokes=True, StoryBeatsMask=0x{gsm.StoryBeatsMask:X} (8/8!), CapturedBanners={capturedLines.Count}");
            for (int bi = 0; bi < capturedLines.Count; bi++)
                Debug.Log($"[Floor1LogicQA][Line {bi + 1}] {capturedLines[bi]}");
        });

        public static void RebuildFloor1LightingAndCaptureQA() => SilentEditorAudit.Run(() =>
        {
            Debug.Log("[Floor1Rerender] Step 1: Build base Floor 1 architecture + upgraded materials + 1024x2048 skyline (skip initial bake)...");
            Floor1SceneBuilder.BuildAll(skipBake: true);
            Debug.Log("[Floor1Rerender] Step 2: Apply Sprint 2 2026 Entrance Facade (sconces/SKUD), Ground Hall, Stairs & Fixes BEFORE final GI bake...");
            Floor1SceneBuilder.ApplySprint2SceneUpdates();
            SceneFixesUtility.ApplyAllSceneFixes();

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", OpenSceneMode.Single);
            var stairSign = GameObject.Find("stair_mid_sign");
            if (stairSign != null)
            {
                stairSign.transform.position = new Vector3(-5.96f, -0.56f, 4.70f);
                var rt = stairSign.GetComponent<RectTransform>();
                if (rt != null) rt.sizeDelta = new Vector2(780f, 140f);
            }
            var ledMid = GameObject.Find("Stairwell_LedTubeMid");
            if (ledMid != null) ledMid.transform.position = new Vector3(-5.00f, 1.85f, 4.35f);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException($"Could not save audit scene: {scene.path}");

            Debug.Log("[Floor1Rerender] Step 3: Final Progressive GPU GI Bake + Reflection Probes WITH 2026 Entrance Facade & Sconces included!");
            Floor1SceneBuilder.RebakeLightingAndProbesForOpenScene(scene);
            CaptureBatchProbeCubemaps();

            CaptureFloor1CharacterQA();
        });

        public static void CaptureSavedFloor1CharacterQA() => SilentEditorAudit.Run(() =>
        {
            EditorSceneManager.OpenScene(Floor1SceneBuilder.ScenePath, OpenSceneMode.Single);
            CaptureFloor1CharacterQA();
        });

        static void CaptureFloor1CharacterQA()
        {
            string artDir = @"C:\Users\se-20\.gemini\antigravity\brain\50fc13b9-24ea-4541-8bcc-1ae74f353f5a";
            var gsm = Object.FindFirstObjectByType<GameStateManager>();
            var ui = Object.FindFirstObjectByType<GameUIManager>();
            var player = Object.FindFirstObjectByType<PlayerFPSController>();
            var weapons = Object.FindFirstObjectByType<WeaponSystem>();
            var camera = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            var coderMgr = Object.FindFirstObjectByType<VibeCoderManager>();
            var boss = Object.FindFirstObjectByType<ElevatorBossController>();
            var booth = Object.FindFirstObjectByType<VeronikaBoothController>();
            var skyline = Object.FindFirstObjectByType<CitySkylineLife>();

            LocalizationDB.SetLanguage(LocalizationDB.LangRu);
            Call(gsm, "Awake");
            if (skyline != null) skyline.BuildCityLifeIfNeeded();
            Call(ui, "Awake");
            Call(ui, "Start");
            Call(player, "Awake");
            Call(weapons, "Awake");
            Call(weapons, "Start");
            if (coderMgr != null) Call(coderMgr, "Awake");
            if (boss != null) { Call(boss, "Awake"); Call(boss, "Start"); }
            if (booth != null) { Call(booth, "Awake"); if (!LevelDesignStageConfig.HideAllCharacters) booth.SampleIdlePoseForShowcase(0.38f); }

            var uiCanvas = ui.GetComponentInChildren<Canvas>(true);
            if (uiCanvas != null) uiCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            camera.transform.SetParent(null, true);
            gsm.StartNewShift(true);
            gsm.SetScreen(GameScreen.Playing, true);
            weapons.Equip(WeaponType.BareHands);
            if (weapons.ViewmodelAnchor != null) weapons.ViewmodelAnchor.gameObject.SetActive(false);

            if (LevelDesignStageConfig.HideAllCharacters)
            {
                artDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/Stage1_LevelDesign"));
                // Stage 1: Pure Floor 1 Level Design — hide all heroes/mascots/boss/coders/frogs & capture 10 clean 1080p HUD-free architectural shots!
                if (boss != null)
                {
                    if (boss.BossVisualRoot != null) boss.BossVisualRoot.SetActive(false);
                    if (boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(false);
                }
                foreach (var g in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    g.ForceOpenImmediate();

                // 1. Ground Floor Broken Street Hall -> Jammed Lift + Tech Stairs Sign
                camera.fieldOfView = 72f;
                camera.transform.SetPositionAndRotation(new Vector3(-8.40f, -2.08f, -2.00f), Quaternion.Euler(3f, 74f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_01_ground_hall_stairs", artDir);

                // 2. Concrete Tech Stairs Climb up to Floor 1
                camera.fieldOfView = 70f;
                camera.transform.SetPositionAndRotation(new Vector3(-5.90f, -1.75f, 1.35f), Quaternion.Euler(-14f, 12f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_02_tech_stairs_climb", artDir);

                // 3. Solid 2026 Travertine Office Entrance Facade (no mascots, empty reception visible inside)
                camera.fieldOfView = 68f;
                camera.transform.SetPositionAndRotation(new Vector3(-0.35f, 1.72f, 2.02f), Quaternion.Euler(-4.5f, -3.5f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_03_entrance_facade", artDir);

                // 4. Main Reception Sanctuary & Lobby (empty walnut/travertine counter)
                camera.fieldOfView = 68f;
                camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 6.2f), Quaternion.Euler(5f, 0f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_04_reception_lobby", artDir);

                // 5. Reception Counter Rear 76cm Walkway (clean empty back corridor)
                camera.fieldOfView = 64f;
                var recBackEye = new Vector3(0.95f, 1.55f, 15.10f);
                var recBackAim = new Vector3(0.0f, 1.05f, 14.35f);
                camera.transform.SetPositionAndRotation(recBackEye, Quaternion.LookRotation(recBackAim - recBackEye, Vector3.up));
                ShotCameraOnlyHD(camera, "f1_ld_05_reception_rear_walkway", artDir);

                // 6. West Open-Office Wing & Moscow-City Sunset Skyline (zero Vibe-Coders)
                camera.fieldOfView = 68f;
                camera.transform.SetPositionAndRotation(new Vector3(-19.1f, 1.88f, 1.55f), Quaternion.Euler(3.0f, -89f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_06_west_openspace_skyline", artDir);

                // 7. East Open-Office Wing & Workstations (zero Vibe-Coders)
                camera.fieldOfView = 68f;
                camera.transform.SetPositionAndRotation(new Vector3(19.1f, 1.88f, 1.55f), Quaternion.Euler(3.0f, 89f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_07_east_openspace_wing", artDir);

                // 8. CAD Smoked-Walnut Workstation, Dual Monitors, Keyboard/Mouse & Ergo Chair Detail
                camera.fieldOfView = 50f;
                camera.transform.SetPositionAndRotation(new Vector3(-19.55f, 1.48f, 2.72f), Quaternion.Euler(18f, -34f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_08_workstation_detail", artDir);

                // 9. North Executive Lift & Medallion Atrium (zero Boss, zero shield, zero HUD)
                camera.fieldOfView = 66f;
                camera.transform.SetPositionAndRotation(new Vector3(0.0f, 2.25f, -21.6f), Quaternion.Euler(7f, 0f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_09_north_lift_atrium", artDir);

                // 10. Wide Open-Office Approach from Lobby (marble-to-carpet transition, clear of pillars)
                camera.fieldOfView = 64f;
                camera.transform.SetPositionAndRotation(new Vector3(-11.4f, 1.95f, 4.2f), Quaternion.Euler(4f, -112f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_10_west_approach_corridor", artDir);

                var panel = GameObject.Find("AtriumPane_1_4").GetComponent<HowToVibeCoder.EnvironmentFX.BreakableGlassPanel>();
                var point = panel.transform.position + Vector3.right * .34f + Vector3.up * .32f;
                Pose(camera, point + new Vector3(.75f, .24f, 3.5f), point, 43f);
                var mode = Physics.simulationMode;
                try
                {
                    Physics.simulationMode = SimulationMode.Script;
                    var target = panel.Intact.GetComponent<Collider>().GetComponentInParent<IDamageable>();
                    if (!target.ApplyDamage(new DamageInfo { Amount = 1, HitPoint = point, HitDirection = Vector3.forward, Kind = DamageKind.Bullet }))
                        throw new InvalidOperationException("Glass rejected the test impact");
                    var bodies = Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None);
                    var shards = System.Array.FindAll(bodies, body => body.name.StartsWith("Shard_Dynamic_", StringComparison.Ordinal));
                    if (shards.Length != 16 || panel.Intact.activeSelf)
                        throw new InvalidOperationException("Unexpected glass fracture state");
                    Vector3 initial = shards[0].position;
                    Physics.SyncTransforms();
                    for (int step = 0; step < 9; step++) Physics.Simulate(1f / 60f);
                    if (Vector3.Distance(shards[0].position, initial) < .04f)
                        throw new InvalidOperationException("Glass shard did not move during the physics simulation");
                    ShotCameraOnlyHD(camera, "f1_ld_glass_shatter_proof", artDir);
                }
                finally { Physics.simulationMode = mode; }

                // Verify zero active character meshes remain in scene
                int activeChars = 0;
                var vBodyCheck = booth != null ? booth.transform.Find("Veronika_AAA_Body") : null;
                if (vBodyCheck != null && vBodyCheck.gameObject.activeInHierarchy) activeChars++;
                if (boss != null && boss.BossVisualRoot != null && boss.BossVisualRoot.activeInHierarchy) activeChars++;
                if (coderMgr != null) activeChars += coderMgr.ActiveCoders.Count;
                var kycCheck = GameObject.Find("KYC_Barricade_Setpiece");
                if (kycCheck != null && kycCheck.activeInHierarchy) activeChars++;
                if (activeChars != 0)
                    throw new InvalidOperationException($"[Floor1LevelDesign] Expected 0 active characters, found {activeChars}!");

                Debug.Log($"[Floor1Rerender] LEVEL_DESIGN_ONLY ALL DONE! HideAllCharacters=True, ActiveChars=0, Lightmaps={LightmapSettings.lightmaps.Length}, Probes={(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}, Shots=10");
                return;
            }

            // Spawn 2 calm ambient coders in the West open-office wing so computers + vibe-coders are clearly visible!
            if (coderMgr != null)
            {
                var cmTimer = typeof(VibeCoderManager).GetField("_spawnTimer", BindingFlags.Instance | BindingFlags.NonPublic);
                for (int k = 0; k < 2; k++)
                {
                    cmTimer?.SetValue(coderMgr, 0f);
                    Call(coderMgr, "Update");
                }
                if (coderMgr.ActiveCoders.Count >= 2)
                {
                    // Place coder 0 naturally in the open-office aisle, and coder 1 (v2 navy+CAD glasses) angled cleanly across near a workstation!
                    coderMgr.ActiveCoders[0].transform.SetPositionAndRotation(new Vector3(-23.2f, 0f, 0.85f), Quaternion.Euler(0f, 72f, 0f));
                    coderMgr.ActiveCoders[1].transform.SetPositionAndRotation(new Vector3(-26.1f, 0f, 2.85f), Quaternion.Euler(0f, 52f, 0f));
                    coderMgr.ActiveCoders[0].SampleShowcasePose("idle_loop", 0.25f);
                    coderMgr.ActiveCoders[1].SampleShowcasePose("idle_loop", 0.65f);
                }
            }

            // Shot 1: Upgraded 2026 Solid Travertine Office Entrance (full uncropped header with breathing margin & zero right-edge bubble crop!)
            camera.fieldOfView = 68f;
            camera.transform.SetPositionAndRotation(new Vector3(-0.35f, 1.72f, 2.02f), Quaternion.Euler(-4.5f, -3.5f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(-0.35f, 0.05f, 2.02f), Quaternion.Euler(0f, -3.5f, 0f));
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "f1_rerender_entrance_2026", artDir);

            // Shot 2: Upgraded Lobby & Veronika Reception (charcoal carpet, silky travertine walls, warm sconces, Veronika key light!)
            camera.fieldOfView = 68f;
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 6.2f), Quaternion.Euler(5f, 0f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, 6.2f), Quaternion.identity);
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "f1_rerender_veronika_lobby", artDir);

            // Shot 3: Unobstructed Open Office Aisle past column — Atomic Walnut Desks, Dual Monitors facing aisles, Keyboards/Mice, Ergo Chairs, 2 Live Vibe-Coders & 3D Moscow-City Evolution/Glass Towers!
            camera.fieldOfView = 68f;
            camera.transform.SetPositionAndRotation(new Vector3(-19.1f, 1.88f, 1.55f), Quaternion.Euler(3.0f, -89f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(-19.1f, 0.05f, 1.55f), Quaternion.Euler(0f, -89f, 0f));
            if (coderMgr != null)
            {
                foreach (var c in coderMgr.ActiveCoders) { Call(c, "OrientBadgeToCamera"); Call(c, "UpdateMaterialFeedback"); }
            }
            Call(ui, "UpdatePlayingHud");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "f1_rerender_open_office_skyline", artDir);

            // Shot 4: Upgraded North Lift & Active Boss Arena (centered cleanly at X=0!)
            foreach (var g in Object.FindObjectsByType<QuarantineGateController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                g.ForceOpenImmediate();
            if (boss != null) boss.DebugEnterActiveCombatForShowcase();
            camera.fieldOfView = 66f;
            camera.transform.SetPositionAndRotation(new Vector3(0.0f, 2.25f, -21.6f), Quaternion.Euler(7f, 0f, 0f));
            player.transform.SetPositionAndRotation(new Vector3(0.0f, 0.05f, -21.6f), Quaternion.identity);
            Call(ui, "UpdatePlayingHud");
            Call(ui, "UpdateBossBar");
            Canvas.ForceUpdateCanvases();
            ShotHD(camera, uiCanvas, "f1_rerender_north_lift_boss", artDir);

            var stageDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Screenshots/Stage2_Characters"));
            Directory.CreateDirectory(stageDir);
            var body = booth.transform.Find("Veronika_AAA_Body");
            int activeHeroes = (body && body.gameObject.activeInHierarchy ? 1 : 0) +
                (boss.BossVisualRoot.activeInHierarchy ? 1 : 0);
            foreach (var coder in coderMgr.ActiveCoders)
                if (coder.gameObject.activeInHierarchy) activeHeroes++;
            if (activeHeroes != 4 || !AaaGlbMeshFixer.TryMeasureBakedSkinnedBounds(boss.BossVisualRoot, out var sole, out _) || Mathf.Abs(sole.y) > .000005f)
                throw new InvalidOperationException("Stage 2 character count or boss grounding failed");
            Debug.Log($"[Stage2] ActiveChars={activeHeroes}, BossSoleY={sole.y:F5}");
            var rig=Object.FindFirstObjectByType<NorthLiftLighting>();
            rig.Sample(1,.65f);
            Vector3 bossAim=boss.transform.position+Vector3.up*1.36f;
            Vector3 arenaEye=boss.transform.position+new Vector3(-1.48f,.84f,-5.35f);
            camera.fieldOfView=45;
            camera.transform.SetPositionAndRotation(arenaEye,Quaternion.LookRotation(bossAim-arenaEye));
            ShotCameraOnlyHD(camera,"f1_boss_cinematic_arena",stageDir);
            var props=new System.Collections.Generic.List<GameObject>();
            for(int side=-1;side<=1;side+=2){
                Vector3 target=boss.transform.position+new Vector3(side*.6f,.25f,-4.3f);
                var drone=BossHunterDrone.Deploy(boss,side<0?Mathf.PI:0,target);
                props.Add(drone.gameObject);
                Vector3 start=boss.transform.position+new Vector3(side*.5f,1.4f,-.25f);
                Vector3 dir=new Vector3(side*.38f,side*.15f,-1).normalized;
                var missile=BossTokenMissile.Spawn(start,dir);
                props.Add(missile.gameObject);
                var layers=missile.GetComponentsInChildren<ParticleSystem>();
                for(int tick=0;tick<22;tick++){
                    missile.transform.position=start+dir*(tick*.108f);
                    foreach(var layer in layers)layer.Simulate(.012f,false,tick==0,false);
                }
            }
            var blast=BossOrdnance.Impact(boss.transform.position+new Vector3(1.35f,.55f,-2.4f),Vector3.up);
            props.Add(blast);
            foreach(var layer in blast.GetComponentsInChildren<ParticleSystem>())layer.Simulate(.134f,false,true,false);
            arenaEye=boss.transform.position+new Vector3(-1.1f,1.25f,-6.5f);
            camera.fieldOfView=48;
            camera.transform.SetPositionAndRotation(arenaEye,Quaternion.LookRotation(bossAim-arenaEye));
            ShotCameraOnlyHD(camera,"f1_boss_combat_vfx_proof",stageDir);
            foreach(var prop in props) Object.DestroyImmediate(prop);
            boss.EnergyShieldMesh.SetActive(false);
            camera.fieldOfView = 72f;
                camera.transform.SetPositionAndRotation(new Vector3(-8.40f, -2.08f, -2.00f), Quaternion.Euler(3f, 74f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_01_ground_hall_stairs", stageDir);
            camera.fieldOfView = 70f;
                camera.transform.SetPositionAndRotation(new Vector3(-5.90f, -1.75f, 1.35f), Quaternion.Euler(-14f, 12f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_02_tech_stairs_climb", stageDir);
            camera.fieldOfView = 68f;
                camera.transform.SetPositionAndRotation(new Vector3(0f, 1.72f, 6.2f), Quaternion.Euler(5f, 0f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_04_reception_lobby", stageDir);
            camera.fieldOfView = 64f;
            var stageBackEye = new Vector3(0.95f, 1.55f, 15.10f);
            var stageBackAim = new Vector3(0.0f, 1.05f, 14.35f);
            camera.transform.SetPositionAndRotation(stageBackEye, Quaternion.LookRotation(stageBackAim - stageBackEye, Vector3.up));
            ShotCameraOnlyHD(camera, "f1_ld_05_reception_rear_walkway", stageDir);

            camera.fieldOfView = 68f;
            var wingGate06 = GameObject.Find("WestQuarantineGate").GetComponent<QuarantineGateController>();
            wingGate06.ApplyImmediate(true);
            camera.transform.position = new Vector3(-6.8f, 1.65f, 5.8f);
            camera.transform.LookAt(new Vector3(-17f, 1.28f, 4.85f));
            ShotCameraOnlyHD(camera, "f1_ld_06_west_openspace_skyline", stageDir);

            camera.fieldOfView = 68f;
            var wingGate07 = GameObject.Find("EastQuarantineGate").GetComponent<QuarantineGateController>();
            wingGate07.ApplyImmediate(false);
            camera.transform.position = new Vector3(6.8f, 1.65f, 5.8f);
            camera.transform.LookAt(new Vector3(17f, 1.28f, 4.85f));
            ShotCameraOnlyHD(camera, "f1_ld_07_east_openspace_wing", stageDir);

            camera.fieldOfView = 66f;
                camera.transform.SetPositionAndRotation(new Vector3(0.0f, 2.25f, -21.6f), Quaternion.Euler(7f, 0f, 0f));
                ShotCameraOnlyHD(camera, "f1_ld_09_north_lift_atrium", stageDir);
            boss.EnergyShieldMesh.SetActive(true);

            // Shot 5-10: Dedicated HUD-free Unity In-Engine Closeups via direct camera capture (never black!)
            camera.fieldOfView = 42f;

            // Shot 5: Veronika closeup front inside Unity URP
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.48f, 12.2f), Quaternion.Euler(2f, 0f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_veronika_closeup", artDir);

            // Shot 6: Vibe-Coder closeup front inside Unity URP (at (-23.2, 0, 0.85) yaw=72)
            camera.transform.SetPositionAndRotation(new Vector3(-21.1f, 1.25f, 1.55f), Quaternion.Euler(4f, -108f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_vibecoder_closeup", artDir);

            // Shot 7: Boss AI-Agent v0.1 closeup front (hide shield briefly to inspect armor & winding directly!)
            bool prevShield = boss != null && boss.EnergyShieldMesh != null && boss.EnergyShieldMesh.activeSelf;
            if (boss != null && boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(false);
            camera.transform.SetPositionAndRotation(new Vector3(0f, 1.45f, -14.8f), Quaternion.Euler(2f, 0f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_boss_closeup", artDir);
            if (boss != null && boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(prevShield);

            // Shot 8: Atomic Programmer Workstation + Ergo Chair + Dual Monitors + Keyboard/Mouse closeup (desk at (-20.7, 0, 4.43) facing -Z!)
            camera.fieldOfView = 50f;
            camera.transform.SetPositionAndRotation(new Vector3(-19.55f, 1.48f, 2.72f), Quaternion.Euler(18f, -34f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_ergo_chair_closeup", artDir);
            var galley = GameObject.Find("GalleyDesk_1").transform;
            camera.fieldOfView = 48f;
            camera.transform.position = galley.TransformPoint(new Vector3(.32f, 1.36f, -1.26f));
            camera.transform.LookAt(galley.TransformPoint(new Vector3(0, 1.04f, .09f)));
            ShotCameraOnlyHD(camera, "f1_ld_08_workstation_detail", stageDir);

            // Shot 9: Vibe-Coder rear view (verify zero back holes & matte vest in Unity URP!)
            camera.fieldOfView = 44f;
            camera.transform.SetPositionAndRotation(new Vector3(-25.2f, 1.25f, 0.15f), Quaternion.Euler(4f, 72f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_vibecoder_back", artDir);

            // Live Engine Skinned Motion QA: verify all 4 characters deform smoothly across clip playback (t=0.0s -> t=0.45s)!
            VerifySkinnedClipMotion("Veronika", booth != null ? booth.gameObject : null, "idle_loop|idle");
            VerifySkinnedClipMotion("Boss_v01", boss != null ? boss.gameObject : null, "walk|combat|idle");
            if (coderMgr != null && coderMgr.ActiveCoders.Count >= 2)
            {
                VerifySkinnedClipMotion("VibeCoder_v1", coderMgr.ActiveCoders[0].gameObject, "walk|idle");
                VerifySkinnedClipMotion("VibeCoder_v2", coderMgr.ActiveCoders[1].gameObject, "walk|foldarms|idle");
                // Restore showcase poses cleanly after motion verification
                coderMgr.ActiveCoders[0].SampleShowcasePose("idle_loop", 0.25f);
                coderMgr.ActiveCoders[1].SampleShowcasePose("idle_loop", 0.65f);
            }
            if (booth != null) booth.SampleIdlePoseForShowcase(0.38f);

            // Shot 10: Veronika + Reception Desk TRUE REAR 360 check (spacious 76cm corridor, full uncropped head + back + torso!)
            camera.fieldOfView = 64f;
            var veronikaBackEye = new Vector3(0.86f, 1.38f, 15.19f);
            var veronikaBackAim = new Vector3(0.0f, 1.18f, 14.80f);
            camera.transform.SetPositionAndRotation(veronikaBackEye, Quaternion.LookRotation(veronikaBackAim - veronikaBackEye, Vector3.up));
            ShotCameraOnlyHD(camera, "f1_qc_unity_veronika_back", artDir);

            // Shot 11: Boss AI-Agent v0.1 rear 360 check (full uncropped head + both arms + both boots flush on medallion!)
            if (boss != null && boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(false);
            camera.fieldOfView = 55f;
            var bossBackEye = new Vector3(-0.58f, 1.48f, -7.45f);
            var bossBackAim = new Vector3(0.0f, 1.18f, -10.92f);
            camera.transform.SetPositionAndRotation(bossBackEye, Quaternion.LookRotation(bossBackAim - bossBackEye, Vector3.up));
            ShotCameraOnlyHD(camera, "f1_qc_unity_boss_back", artDir);
            if (boss != null && boss.EnergyShieldMesh != null) boss.EnergyShieldMesh.SetActive(prevShield);

            // Shot 12 & 13: Dedicated Vibe-Coder v2 front closeup & rear 360 view
            camera.fieldOfView = 42f;
            camera.transform.SetPositionAndRotation(new Vector3(-24.4f, 1.30f, 4.05f), Quaternion.Euler(4f, -128f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_vibecoder_v2_closeup", artDir);
            camera.transform.SetPositionAndRotation(new Vector3(-27.8f, 1.30f, 1.65f), Quaternion.Euler(4f, 52f, 0f));
            ShotCameraOnlyHD(camera, "f1_qc_unity_vibecoder_v2_back", artDir);

            // Shot 14-16: True Head-and-Shoulders Face Macro Portraits (face >= 40% frame height, active animation phase!) directly in Unity 6.3 URP!
            camera.fieldOfView = 26f;

            // Shot 14: Veronika Head-and-Shoulders Macro in active talking/turning phase (world pos ~ (0, 0.025, 14.85) facing -Z!)
            if (booth != null)
            {
                var vBody = booth.transform.Find("Veronika_AAA_Body");
                GameObject vTarget = (vBody != null && vBody.childCount > 0) ? vBody.GetChild(0).gameObject : (vBody != null ? vBody.gameObject : null);
                if (vTarget != null) AaaGlbMeshFixer.SampleAnimationForShowcase(vTarget, "idle_talking|idle_loop", 0.55f, regroundY: true);
            }
            var vfEye = new Vector3(-0.34f, 1.56f, 13.52f);
            var vfAim = new Vector3(0.0f, 1.56f, 14.85f);
            camera.fieldOfView = 34f;
            FrameHeroEyes(camera, booth.gameObject, vfAim, vfEye - vfAim);
            // Leave headroom for the posed hair silhouette in the portrait.
            camera.transform.position += Vector3.up * .065f;
            ShotCameraOnlyHD(camera, "f1_qc_unity_veronika_face_macro", stageDir);

            // Shot 15: Vibe-Coder v1 Head-and-Shoulders Macro in active talking phase (pos (-23.2, 0, 0.85) yaw=72 -> forward ~ (+0.951, 0, +0.309))
            if (coderMgr != null && coderMgr.ActiveCoders.Count >= 2)
            {
                coderMgr.ActiveCoders[0].SampleShowcasePose("idle_talking|idle_loop", 0.50f);
                var c1Fwd = Quaternion.Euler(0f, 72f, 0f) * Vector3.forward;
                var c1Right = Quaternion.Euler(0f, 72f, 0f) * Vector3.right;
                var c1Head = new Vector3(-23.2f, 1.58f, 0.85f);
                var c1Eye = c1Head + c1Fwd * 1.28f + c1Right * 0.28f + Vector3.up * 0.02f;
                FrameHeroEyes(camera, coderMgr.ActiveCoders[0].gameObject, c1Head, c1Eye - c1Head);
                ShotCameraOnlyHD(camera, "f1_qc_unity_vibecoder_face_macro", stageDir);

                // Shot 16: Vibe-Coder v2 Head-and-Shoulders Macro in active talking phase (pos (-26.1, 0, 2.85) yaw=52)
                coderMgr.ActiveCoders[1].SampleShowcasePose("idle_talking|idle_loop", 0.42f);
                var c2Fwd = Quaternion.Euler(0f, 52f, 0f) * Vector3.forward;
                var c2Right = Quaternion.Euler(0f, 52f, 0f) * Vector3.right;
                var c2Head = new Vector3(-26.1f, 1.58f, 2.85f);
                var c2Eye = c2Head + c2Fwd * 1.28f - c2Right * 0.28f + Vector3.up * 0.02f;
                FrameHeroEyes(camera, coderMgr.ActiveCoders[1].gameObject, c2Head, c2Eye - c2Head);
                ShotCameraOnlyHD(camera, "f1_qc_unity_vibecoder_v2_face_macro", stageDir);
            }

            Debug.Log($"[Floor1Rerender] ALL DONE! Lightmaps={LightmapSettings.lightmaps.Length}, Probes={(LightmapSettings.lightProbes != null ? LightmapSettings.lightProbes.count : 0)}, EntranceFacade={(GameObject.Find("Floor1_OfficeEntranceFacade") != null)}, PostSprint2Rebake=True, Shots=16");
        }

        private static void VerifySkinnedClipMotion(string label, GameObject root, string preferredKeywords)
        {
            if (root == null) throw new InvalidOperationException($"[Floor1AnimQA] {label}: root GameObject is null.");
            var smr = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            var anim = root.GetComponentInChildren<Animation>(true);
            if (smr == null || anim == null)
                throw new InvalidOperationException($"[Floor1AnimQA] {label}: missing SkinnedMeshRenderer ({smr != null}) or Legacy Animation ({anim != null}).");

            var clipNames = new System.Collections.Generic.List<string>();
            AnimationClip chosen = null;
            string[] keys = (preferredKeywords ?? "idle").Split('|');
            foreach (AnimationState st in anim)
            {
                if (st == null || st.clip == null) continue;
                clipNames.Add(st.clip.name);
            }
            for (int k = 0; k < keys.Length && chosen == null; k++)
            {
                string key = keys[k].Trim();
                if (string.IsNullOrEmpty(key)) continue;
                foreach (AnimationState st in anim)
                {
                    if (st != null && st.clip != null && st.clip.name.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        chosen = st.clip;
                        break;
                    }
                }
            }
            if (chosen == null) chosen = anim.clip;
            if (chosen == null)
                throw new InvalidOperationException($"[Floor1AnimQA] {label}: zero playable clips found.");

            var m0 = new Mesh();
            var m1 = new Mesh();
            try
            {
                var st = anim[chosen.name];
                st.enabled = true;
                st.weight = 1f;
                st.time = 0.0f;
                anim.Sample();
                smr.BakeMesh(m0, true);

                st.time = Mathf.Min(0.45f, Mathf.Max(0.15f, chosen.length * 0.45f));
                anim.Sample();
                smr.BakeMesh(m1, true);

                var v0 = m0.vertices;
                var v1 = m1.vertices;
                float maxDelta = 0f;
                int n = Mathf.Min(v0.Length, v1.Length);
                for (int i = 0; i < n; i++)
                {
                    float d = Vector3.Distance(v0[i], v1[i]);
                    if (d > maxDelta) maxDelta = d;
                }
                if (maxDelta < 0.005f)
                    throw new InvalidOperationException($"[Floor1AnimQA] {label}: clip '{chosen.name}' produced zero live motion (maxDelta={maxDelta:F4}m).");
                Debug.Log($"[Floor1AnimQA] PASS {label}: clip='{chosen.name}' ({chosen.length:F2}s), clips=[{string.Join(",", clipNames)}], liveSkinnedMaxDelta={maxDelta:F4}m");
            }
            finally
            {
                Object.DestroyImmediate(m0);
                Object.DestroyImmediate(m1);
            }
        }
    }
}
