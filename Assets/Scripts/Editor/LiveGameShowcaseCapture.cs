#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using HowToVibeCoder.Core;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Captures 1920x1080 department landmarks and settings/console composites from the authored scenes.
    /// </summary>
    public static class LiveGameShowcaseCapture
    {
        private const string ShotDir = "Screenshots/Live_Showcase";
        private const string AuditDir = @"C:\Users\se-20\.gemini\antigravity\brain\fca70d60-4996-49ee-ad82-7bcc86980de1";
        private const double CaptureTimeoutSeconds = 180;
        private static readonly Vector3 CorridorEye = new Vector3(-0.7f, 1.65f, -7f);
        private static readonly Vector3 CorridorAim = new Vector3(0.15f, 1.35f, 12.5f);
        private const float CorridorFov = 56f;

        [MenuItem("HowToVibeCoder/Capture Live Game Showcase")]
        public static void CaptureAll() => RunCapture(false);

        [MenuItem("HowToVibeCoder/Capture Full Audit Shots")]
        public static void CaptureFullAuditShots() => RunCapture(true);

        private static void RunCapture(bool fullAudit)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var originalScene = SceneManager.GetActiveScene();
            AudioListener.volume = 0f;
            bool previousPause = AudioListener.pause;
            var previousActive = RenderTexture.active;
            var previousCursorLock = Cursor.lockState;
            bool previousCursorVisible = Cursor.visible;
            float previousTimeScale = Time.timeScale;
            const string languageKey = "HTVC_Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            string language = PlayerPrefs.GetString(languageKey, LocalizationDB.LangRu);
            bool hadConsole = PlayerPrefs.HasKey(DeveloperConsoleController.PrefKeyEnabled);
            int console = PlayerPrefs.GetInt(DeveloperConsoleController.PrefKeyEnabled);

            string directory = fullAudit ? AuditDir : ShotDir;
            Directory.CreateDirectory(directory);
            Directory.CreateDirectory(AuditDir); // Existing Floor 2 before/after comparison set.
            string prefix = fullAudit ? "audit" : "showcase";
            RenderTexture rt = null;
            HideFlags previousRtFlags = HideFlags.None;
            Texture2D pixels = null;
            double started = EditorApplication.timeSinceStartup;
            void Stage(string name, Action capture)
            {
                // A native render can block the main thread: log before it for the external watchdog.
                Debug.Log($"[LiveGameShowcaseCapture] Capturing {name} -> {directory}");
                try
                {
                    capture();
                }
                catch (TimeoutException ex)
                {
                    throw new TimeoutException($"[LiveGameShowcaseCapture] Timed out during {name}; output: {directory}", ex);
                }
                double elapsed = EditorApplication.timeSinceStartup - started;
                if (elapsed >= CaptureTimeoutSeconds)
                    throw new TimeoutException($"[LiveGameShowcaseCapture] Timed out during {name} " +
                        $"after {elapsed:F1}s (limit {CaptureTimeoutSeconds}s); output: {directory}");
            }

            void SceneStage(string scene, string shots, Action<Camera> capture)
            {
                Stage($"{scene}: {shots}", () => CaptureScene(scene, capture));
            }

            void WorldShot(Camera camera, string path, Vector3 eye, Vector3 aim, float fov,
                string comparisonName = null, bool refreshMirrors = false)
            {
                Render3DIntoRT(camera, rt, eye, aim, fov, refreshMirrors);
                SaveRT(rt, pixels, path);
                if (comparisonName != null)
                    File.Copy(path, Path.Combine(AuditDir, comparisonName), true);
            }

            try
            {
                if (Application.isBatchMode) AudioListener.pause = true;
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                rt = RenderTexture.GetTemporary(1920, 1080, 24);
                // Single-scene loads can unload native textures held only by capture locals.
                previousRtFlags = rt.hideFlags;
                rt.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                pixels.hideFlags = HideFlags.HideAndDontSave;
                if (fullAudit)
                    SceneStage("Floor1_Entropic", "lobby, menu and intro", cam => CaptureAuditFloor1(cam, rt, pixels));
                else
                    SceneStage("Floor1_Entropic", "settings", cam => CaptureSettingsConsoleShot(cam, rt, pixels));

                SceneStage("Floor2_HR", "corridor, kitchen, restroom and console", cam =>
                {
                    string corridor = fullAudit ? "audit_floor2_corridor.png" : "showcase_floor2_live.png";
                    WorldShot(cam, Path.Combine(directory, corridor), CorridorEye, CorridorAim, CorridorFov,
                        "f2_stanley_corridor_after.png");
                    WorldShot(cam, Path.Combine(directory, prefix + "_floor2_kitchen.png"),
                        new Vector3(14.45f, 1.66f, 9.95f), new Vector3(19.9f, 1.41f, 15.2f), 58f,
                        "f2_stanley_kitchen_after.png");
                    // Inside the privacy baffle: stall fronts on the left, both vanity mirrors on the right.
                    WorldShot(cam, Path.Combine(directory, prefix + "_floor2_restroom.png"),
                        new Vector3(-6.05f, 1.60f, -13.45f), new Vector3(-9.45f, 1.17f, -9.70f), 62f,
                        "f2_stanley_restroom_after.png", refreshMirrors: true);

                    // Keep the two other comparison frames without running the scene baker.
                    WorldShot(cam, Path.Combine(AuditDir, "Floor2_LivingCorridor_After.png"),
                        new Vector3(6.65f, 1.02f, 11.15f), new Vector3(7.70f, 0.36f, 12.25f), 52f);
                    WorldShot(cam, Path.Combine(AuditDir, "f2_stanley_meeting_after.png"),
                        new Vector3(5f, 1.95f, 0.6f), new Vector3(7.3f, 1.10f, -7.2f), 68f);
                    if (fullAudit) CaptureAuditFloor2(cam, rt, pixels);
                    else CaptureFloor2ConsoleShot(cam, rt, pixels);
                });
                SceneStage("Floor3_Fintech", "trading line and Leviathan shaft", cam =>
                {
                    // Read the suspended quote tape from its front, with the trading desks behind it.
                    WorldShot(cam, Path.Combine(directory, prefix + "_floor3.png"),
                        new Vector3(-13.9f, 1.70f, 20f), new Vector3(-15f, 2.15f, 15.2f), 46f);
                    WorldShot(cam, Path.Combine(directory, prefix + "_floor3_shaft.png"),
                        new Vector3(4.8f, 2.70f, -5.7f), new Vector3(0f, 0f, -15.8f), 50f);
                });
                SceneStage("Floor4_Security", "Warden balcony and central checkpoint", cam =>
                {
                    WorldShot(cam, Path.Combine(directory, prefix + "_floor4.png"),
                        new Vector3(4.4f, 4.70f, -13.6f), new Vector3(0f, 4.85f, -20.9f), 43f);
                    WorldShot(cam, Path.Combine(directory, prefix + "_floor4_checkpoint.png"),
                        new Vector3(1f, 1.65f, -4f), new Vector3(0f, 1.45f, -8f), 48f);
                });
            }
            finally
            {
                RenderTexture.active = previousActive;
                if (rt != null)
                {
                    rt.hideFlags = previousRtFlags;
                    RenderTexture.ReleaseTemporary(rt);
                }
                if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
                try
                {
                    // The last capture scene stays open, but not its generated canvases or cheat state.
                    var scene = SceneManager.GetActiveScene();
                    if (scene != originalScene && scene.IsValid() && scene.isLoaded && !string.IsNullOrEmpty(scene.path))
                        EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
                }
                finally
                {
                    Cursor.lockState = previousCursorLock;
                    Cursor.visible = previousCursorVisible;
                    Time.timeScale = previousTimeScale;
                    AudioListener.volume = 0f;
                    AudioListener.pause = previousPause;
                    try
                    {
                        LocalizationDB.SetLanguage(language);
                    }
                    finally
                    {
                        if (hadLanguage) PlayerPrefs.SetString(languageKey, language);
                        else PlayerPrefs.DeleteKey(languageKey);
                        if (hadConsole) PlayerPrefs.SetInt(DeveloperConsoleController.PrefKeyEnabled, console);
                        else PlayerPrefs.DeleteKey(DeveloperConsoleController.PrefKeyEnabled);
                        PlayerPrefs.Save();
                    }
                }
            }
            Debug.Log($"[LiveGameShowcaseCapture] Saved all requested shots to {directory}.");
        }

        private static int UiLayer
        {
            get
            {
                int layer = LayerMask.NameToLayer("UI");
                return layer >= 0 ? layer : 5;
            }
        }

        private static void CaptureScene(string sceneName, Action<Camera> capture)
        {
            var scene = EditorSceneManager.OpenScene($"Assets/Scenes/{sceneName}.unity", OpenSceneMode.Single);
            var camera = Camera.main;
            if (camera == null) camera = UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (camera == null || camera.gameObject.scene != scene)
                throw new InvalidOperationException($"[LiveGameShowcaseCapture] No capture camera in {sceneName}.");

            int oldMask = camera.cullingMask;
            var probes = DisableRealtimeProbes(out bool[] previousProbes);
            try
            {
                camera.cullingMask &= ~(1 << UiLayer);
                capture(camera);
            }
            finally
            {
                if (camera != null) camera.cullingMask = oldMask;
                RestoreRealtimeProbes(probes, previousProbes);
            }
        }

        private static void CaptureAuditFloor1(Camera cam1, RenderTexture rt, Texture2D pixels)
        {
            GameObject tempGsm = null, tempUi = null, uiCamGo = null;
            try
            {
                // Clean Floor 1 3D lobby shot
                Render3DIntoRT(cam1, rt, new Vector3(-1.35f, 1.65f, 9.8f), new Vector3(0.35f, 1.70f, 14.8f), 66f);
                SaveRT(rt, pixels, Path.Combine(AuditDir, "audit_floor1.png"));

                var gsm = UnityEngine.Object.FindFirstObjectByType<GameStateManager>();
                if (gsm == null) { tempGsm = new GameObject("_AuditGSM"); gsm = tempGsm.AddComponent<GameStateManager>(); }
                InvokePrivate(gsm, "Awake");
                var ui = UnityEngine.Object.FindFirstObjectByType<GameUIManager>();
                if (ui == null) { tempUi = new GameObject("_AuditUI"); ui = tempUi.AddComponent<GameUIManager>(); }
                InvokePrivate(ui, "Awake");
                InvokePrivate(ui, "Start");

                var uiCam = CreateUiTransparentCamera(UiLayer, out uiCamGo);
                ConfigureCanvases(ui, uiCam);

                // Main Menu composite
                gsm.SetScreen(GameScreen.MainMenu, true);
                Render3DAndCompositeUI(cam1, uiCam, rt, pixels,
                    new Vector3(-1.35f, 1.65f, 9.8f), new Vector3(0.35f, 1.70f, 14.8f), 66f,
                    Path.Combine(AuditDir, "audit_main_menu.png"));

                // Intro Chat composite («Техно-Сити»)
                gsm.SetScreen(GameScreen.IntroComic, true);
                var introField = typeof(GameUIManager).GetField("_introMessenger", BindingFlags.Instance | BindingFlags.NonPublic);
                var intro = introField?.GetValue(ui);
                if (intro == null) throw new InvalidOperationException("Intro messenger missing for audit_intro_chat.png.");
                InvokePrivate(intro, "ResetAndStart");
                for (int b = 0; b < 4; b++) InvokePrivate(intro, "RevealNextBeat");
                Render3DAndCompositeUI(cam1, uiCam, rt, pixels,
                    new Vector3(-1.35f, 1.65f, 9.8f), new Vector3(0.35f, 1.70f, 14.8f), 66f,
                    Path.Combine(AuditDir, "audit_intro_chat.png"));
            }
            finally
            {
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                if (tempUi != null) UnityEngine.Object.DestroyImmediate(tempUi);
                if (tempGsm != null) UnityEngine.Object.DestroyImmediate(tempGsm);
            }
        }

        private static void CaptureAuditFloor2(Camera cam2, RenderTexture rt, Texture2D pixels)
        {
            GameObject tempGsm2 = null, tempUi2 = null, tempCon2 = null, uiCamGo2 = null;
            try
            {
                var gsm2 = UnityEngine.Object.FindFirstObjectByType<GameStateManager>();
                if (gsm2 == null) { tempGsm2 = new GameObject("_AuditGSM2"); gsm2 = tempGsm2.AddComponent<GameStateManager>(); }
                InvokePrivate(gsm2, "Awake");
                gsm2.CurrentFloor = 2;
                gsm2.HasStartedShift = true;
                gsm2.SetScreen(GameScreen.Playing, true);

                var ui2 = UnityEngine.Object.FindFirstObjectByType<GameUIManager>();
                if (ui2 == null) { tempUi2 = new GameObject("_AuditUI2"); ui2 = tempUi2.AddComponent<GameUIManager>(); }
                InvokePrivate(ui2, "Awake");
                InvokePrivate(ui2, "Start");
                gsm2.SetScreen(GameScreen.Playing, true);
                InvokePrivate(ui2, "Update");

                DeveloperConsoleController.IsConsoleEnabledInSettings = true;
                tempCon2 = new GameObject("_AuditConsole2");
                var console2 = tempCon2.AddComponent<DeveloperConsoleController>();
                InvokePrivate(console2, "Awake");
                console2.SetConsoleOpen(true);
                InvokePrivate(console2, "OnSubmitCommand", "sv_cheats 1");
                InvokePrivate(console2, "OnSubmitCommand", "noclip");
                InvokePrivate(console2, "OnSubmitCommand", "god");
                InvokePrivate(console2, "RefreshStatusPill");

                var uiCam2 = CreateUiTransparentCamera(UiLayer, out uiCamGo2);
                ConfigureCanvases(ui2, uiCam2);
                ConfigureCanvases(console2, uiCam2, 500);

                Render3DAndCompositeUI(cam2, uiCam2, rt, pixels,
                    CorridorEye, CorridorAim, CorridorFov,
                    Path.Combine(AuditDir, "audit_hud_console.png"));
            }
            finally
            {
                if (uiCamGo2 != null) UnityEngine.Object.DestroyImmediate(uiCamGo2);
                DestroyCaptureConsole(tempCon2);
                if (tempUi2 != null) UnityEngine.Object.DestroyImmediate(tempUi2);
                if (tempGsm2 != null) UnityEngine.Object.DestroyImmediate(tempGsm2);
            }
        }

        private static void CaptureSettingsConsoleShot(Camera mainCam, RenderTexture rt, Texture2D pixels)
        {
            GameObject tempGsmGo = null;
            GameObject tempUiGo = null;
            GameObject uiCamGo = null;

            try
            {
                // Show toggle as ON so the green "ВКЛ (~)" state is clearly visible, or keep realistic state
                DeveloperConsoleController.IsConsoleEnabledInSettings = true;

                var gsm = UnityEngine.Object.FindFirstObjectByType<GameStateManager>();
                if (gsm == null)
                {
                    tempGsmGo = new GameObject("_TempShowcaseGSM");
                    gsm = tempGsmGo.AddComponent<GameStateManager>();
                }
                InvokePrivate(gsm, "Awake");

                var ui = UnityEngine.Object.FindFirstObjectByType<GameUIManager>();
                if (ui == null)
                {
                    tempUiGo = new GameObject("_TempShowcaseUI");
                    ui = tempUiGo.AddComponent<GameUIManager>();
                }
                InvokePrivate(ui, "Awake");
                InvokePrivate(ui, "Start");

                gsm.SetScreen(GameScreen.Settings, true);
                ui.SelectSettingsTab(2); // "Язык и упр."

                // Prepare crisp 3D background camera + dedicated transparent UI camera (alpha-composited cleanly)

                var uiCam = CreateUiTransparentCamera(UiLayer, out uiCamGo);
                ConfigureCanvases(ui, uiCam);

                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    new Vector3(-1.35f, 1.60f, 10.65f), new Vector3(0.37f, 1.73f, 14.55f), 66f,
                    Path.Combine(ShotDir, "showcase_settings_console.png"));
                Debug.Log("[LiveGameShowcaseCapture] Saved showcase_settings_console.png");
            }
            finally
            {
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                if (tempUiGo != null) UnityEngine.Object.DestroyImmediate(tempUiGo);
                if (tempGsmGo != null) UnityEngine.Object.DestroyImmediate(tempGsmGo);
            }
        }

        private static void CaptureFloor2ConsoleShot(Camera mainCam, RenderTexture rt, Texture2D pixels)
        {
            GameObject tempConsoleGo = null;
            GameObject uiCamGo = null;

            try
            {
                DeveloperConsoleController.IsConsoleEnabledInSettings = true;
                tempConsoleGo = new GameObject("_TempShowcaseConsole");
                var console = tempConsoleGo.AddComponent<DeveloperConsoleController>();
                InvokePrivate(console, "Awake");
                console.SetConsoleOpen(true);

                // Execute real commands so output & status pill are 100% authentic
                InvokePrivate(console, "OnSubmitCommand", "sv_cheats 1");
                InvokePrivate(console, "OnSubmitCommand", "noclip");
                InvokePrivate(console, "OnSubmitCommand", "god");
                // For floor 2, SceneManager.LoadScene is runtime-only, so log the exact transition output while Floor2_HR is active
                InvokePrivate(console, "Log", "> <color=#FFFFFF>floor 2</color>");
                InvokePrivate(console, "Log", "<color=#7CFF8B>Переход на Этаж 2 (Floor2_HR)...</color>");
                InvokePrivate(console, "RefreshStatusPill");

                var uiCam = CreateUiTransparentCamera(UiLayer, out uiCamGo);
                ConfigureCanvases(console, uiCam);

                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    CorridorEye, CorridorAim, CorridorFov,
                    Path.Combine(ShotDir, "showcase_console_open.png"));
                Debug.Log("[LiveGameShowcaseCapture] Saved showcase_console_open.png");
            }
            finally
            {
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                DestroyCaptureConsole(tempConsoleGo);
            }
        }

        private static void DestroyCaptureConsole(GameObject owner)
        {
            if (owner == null) return;
            try
            {
                if (!Application.isPlaying && owner.TryGetComponent<DeveloperConsoleController>(out var console))
                {
                    // Edit Mode capture invokes Awake itself; pair it with the controller's teardown.
                    try
                    {
                        if (DeveloperConsoleController.Instance == console && DeveloperConsoleController.IsOpen)
                            console.SetConsoleOpen(false);
                    }
                    finally
                    {
                        InvokePrivate(console, "OnDestroy");
                    }
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(owner);
            }
        }

        private static void ConfigureCanvases(Component owner, Camera camera, int? sortingOrder = null)
        {
            var canvases = owner.GetComponentsInChildren<Canvas>(true);
            if (canvases.Length == 0)
                throw new InvalidOperationException($"[LiveGameShowcaseCapture] No canvas for {owner.name}.");
            foreach (var canvas in canvases)
            {
                SetLayerRecursively(canvas.gameObject, UiLayer);
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                if (sortingOrder.HasValue) canvas.sortingOrder = sortingOrder.Value;
            }
        }

        private static Camera CreateUiTransparentCamera(int uiLayer, out GameObject go)
        {
            go = new GameObject("_ShowcaseUICam");
            var uiCam = go.AddComponent<Camera>();
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            uiCam.cullingMask = 1 << uiLayer;
            uiCam.orthographic = true;
            uiCam.orthographicSize = 5f;
            uiCam.nearClipPlane = 0.1f;
            uiCam.farClipPlane = 10f;
            uiCam.aspect = 16f / 9f;
            var urpData = go.AddComponent<UniversalAdditionalCameraData>();
            urpData.renderType = CameraRenderType.Base;
            urpData.renderPostProcessing = false;
            urpData.renderShadows = false;
            return uiCam;
        }

        private static void Render3DAndCompositeUI(Camera mainCam, Camera uiCam, RenderTexture rt3d, Texture2D bgPixels,
            Vector3 pos, Vector3 aim, float fov, string outputPath)
        {
            Render3DIntoRT(mainCam, rt3d, pos, aim, fov);
            ReadRT(rt3d, bgPixels);

            var previousActive = RenderTexture.active;
            var previousTarget = uiCam.targetTexture;
            var rtUi = RenderTexture.GetTemporary(rt3d.width, rt3d.height, 24, RenderTextureFormat.ARGB32);
            Texture2D uiPixels = null;
            try
            {
                uiPixels = new Texture2D(rt3d.width, rt3d.height, TextureFormat.RGBA32, false);
                Canvas.ForceUpdateCanvases();
                uiCam.targetTexture = rtUi;
                uiCam.aspect = (float)rt3d.width / rt3d.height;
                uiCam.Render();
                ReadRT(rtUi, uiPixels);

                Color32[] bg = bgPixels.GetPixels32();
                Color32[] fg = uiPixels.GetPixels32();
                for (int i = 0; i < bg.Length; i++)
                {
                    byte a = fg[i].a;
                    if (a == 0) continue;
                    if (a == 255)
                    {
                        bg[i] = new Color32(fg[i].r, fg[i].g, fg[i].b, 255);
                        continue;
                    }
                    int inv = 255 - a;
                    bg[i] = new Color32(
                        (byte)((fg[i].r * a + bg[i].r * inv) / 255),
                        (byte)((fg[i].g * a + bg[i].g * inv) / 255),
                        (byte)((fg[i].b * a + bg[i].b * inv) / 255),
                        255);
                }
                bgPixels.SetPixels32(bg);
                bgPixels.Apply();
                File.WriteAllBytes(outputPath, bgPixels.EncodeToPNG());
            }
            finally
            {
                if (uiCam != null) uiCam.targetTexture = previousTarget;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rtUi);
                if (uiPixels != null) UnityEngine.Object.DestroyImmediate(uiPixels);
            }
        }

        private static void Render3DIntoRT(Camera camera, RenderTexture rt, Vector3 pos, Vector3 aim, float fov,
            bool refreshMirrors = false)
        {
            var previousActive = RenderTexture.active;
            var previousTarget = camera.targetTexture;
            var position = camera.transform.position;
            var rotation = camera.transform.rotation;
            float aspect = camera.aspect;
            float fieldOfView = camera.fieldOfView;
            CompleteForwardPlusJobs(camera);
            try
            {
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                camera.targetTexture = rt;
                camera.aspect = (float)rt.width / rt.height;
                camera.fieldOfView = fov;
                if (refreshMirrors)
                {
                    // Edit Mode does not run the mirrors' player-facing LateUpdate.
                    foreach (var mirror in UnityEngine.Object.FindObjectsByType<PlanarMirrorReflection>(FindObjectsSortMode.None))
                    {
                        mirror.RenderMirrorNow(camera);
                        CompleteForwardPlusJobs(camera);
                    }
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                CompleteForwardPlusJobs(camera);
            }
            finally
            {
                if (camera != null)
                {
                    camera.targetTexture = previousTarget;
                    camera.aspect = aspect;
                    camera.fieldOfView = fieldOfView;
                    camera.transform.SetPositionAndRotation(position, rotation);
                }
                RenderTexture.active = previousActive;
            }
        }

        private static void ReadRT(RenderTexture rt, Texture2D pixels)
        {
            var previousActive = RenderTexture.active;
            try
            {
                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                pixels.Apply();
            }
            finally
            {
                RenderTexture.active = previousActive;
            }
        }

        private static void SaveRT(RenderTexture rt, Texture2D pixels, string fullPath)
        {
            ReadRT(rt, pixels);
            File.WriteAllBytes(fullPath, pixels.EncodeToPNG());
        }

        private static void CompleteForwardPlusJobs(Camera camera)
        {
            var urpData = camera.GetUniversalAdditionalCameraData();
            var renderer = urpData != null ? urpData.scriptableRenderer : null;
            if (renderer == null) return;
            var flField = renderer.GetType().GetField("m_ForwardLights", BindingFlags.Instance | BindingFlags.NonPublic);
            var fl = flField?.GetValue(renderer);
            if (fl == null) return;
            var chField = fl.GetType().GetField("m_CullingHandle", BindingFlags.Instance | BindingFlags.NonPublic);
            if (chField != null && chField.GetValue(fl) is Unity.Jobs.JobHandle jh)
            {
                jh.Complete();
                chField.SetValue(fl, jh);
            }
        }

        private static ReflectionProbe[] DisableRealtimeProbes(out bool[] prevEnabled)
        {
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            prevEnabled = new bool[probes.Length];
            for (int i = 0; i < probes.Length; i++)
            {
                if (probes[i] == null) continue;
                prevEnabled[i] = probes[i].enabled;
                if (probes[i].mode == ReflectionProbeMode.Realtime) probes[i].enabled = false;
            }
            return probes;
        }

        private static void RestoreRealtimeProbes(ReflectionProbe[] probes, bool[] prevEnabled)
        {
            for (int i = 0; i < probes.Length; i++)
            {
                if (probes[i] != null) probes[i].enabled = prevEnabled[i];
            }
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            if (go == null) return;
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        private static void InvokePrivate(object target, string methodName, params object[] args)
        {
            if (target == null || (target is UnityEngine.Object obj && obj == null))
                throw new InvalidOperationException($"[LiveGameShowcaseCapture] Missing target for {methodName}.");
            var type = target.GetType();
            var method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public)
                ?? throw new MissingMethodException(type.FullName, methodName);
            method.Invoke(target, args);
        }
    }
}
#endif
