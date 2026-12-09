#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using HowToVibeCoder.Core;
using HowToVibeCoder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Captures real 1920x1080 live-game showcase screenshots directly from Unity 6:
    /// 1. showcase_settings_console.png — Settings -> "Язык и упр." tab showing Developer Console (~ / Ё) toggle.
    /// 2. showcase_console_open.png — Live 3D Floor 2 scene with Developer Console (~) dropped down showing sv_cheats 1, noclip, god, floor 2 output.
    /// 3. showcase_floor2_live.png — Live 3D player-height view inside Floor 2 (HR) showing structured office zones.
    /// </summary>
    public static class LiveGameShowcaseCapture
    {
        private const string ShotDir = "Screenshots/Live_Showcase";

        [MenuItem("HowToVibeCoder/Capture Live Game Showcase (3 Shots)")]
        public static void CaptureAll()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            Directory.CreateDirectory(ShotDir);

            bool prevConsolePref = DeveloperConsoleController.IsConsoleEnabledInSettings;
            string prevLang = PlayerPrefs.GetString("htvc_lang", "ru");

            try
            {
                // Force Russian for owner showcase
                PlayerPrefs.SetString("htvc_lang", "ru");
                PlayerPrefs.Save();
                LocalizationDB.EnsureInitialized();
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);

                // 0. Rebuild Floor 2 props & capture all 5 fresh Floor 2 screenshots cleanly
                Floor2StanleyBakeOverhaul.CaptureLivingCorridorAndMain();

                // 1. Settings -> "Язык и упр." tab over live Floor 1 scene
                CaptureSettingsConsoleShot();

                // 2. Live Floor 2 scene with Developer Console (~) open + command log
                // 3. Live Floor 2 player-height 3D view (no UI overlay)
                CaptureFloor2AndConsoleShots();

                Debug.Log("[LiveGameShowcaseCapture] ALL 3 SHOWCASE SHOTS CAPTURED SUCCESSFULLY.");
            }
            finally
            {
                DeveloperConsoleController.IsConsoleEnabledInSettings = prevConsolePref;
                PlayerPrefs.SetString("htvc_lang", prevLang);
                PlayerPrefs.Save();
            }
        }

        [MenuItem("HowToVibeCoder/Capture Full Audit Shots")]
        public static void CaptureFullAuditShots()
        {
            const string AuditDir = @"C:\Users\se-20\.gemini\antigravity\brain\fca70d60-4996-49ee-ad82-7bcc86980de1";
            Directory.CreateDirectory(AuditDir);

            bool prevConsolePref = DeveloperConsoleController.IsConsoleEnabledInSettings;
            string prevLang = PlayerPrefs.GetString("htvc_lang", "ru");
            try
            {
                PlayerPrefs.SetString("htvc_lang", "ru");
                PlayerPrefs.Save();
                LocalizationDB.EnsureInitialized();
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);

                // 0. Rebuild Floor 2 props & capture all 5 fresh Floor 2 screenshots cleanly
                Floor2StanleyBakeOverhaul.CaptureLivingCorridorAndMain();

                // 1. Floor 1 clean 3D + Main Menu + Intro Chat («Техно-Сити»)
                EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", OpenSceneMode.Single);
                var cam1 = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
                var probes1 = DisableRealtimeProbes(out bool[] prev1);
                var rt = RenderTexture.GetTemporary(1920, 1080, 24);
                rt.hideFlags = HideFlags.HideAndDontSave;
                var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
                pixels.hideFlags = HideFlags.HideAndDontSave;
                GameObject tempGsm = null, tempUi = null, uiCamGo = null;
                try
                {
                    int uiLayer = LayerMask.NameToLayer("UI");
                    if (uiLayer < 0) uiLayer = 5;
                    cam1.cullingMask &= ~(1 << uiLayer);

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

                    uiCamGo = CreateUiTransparentCamera(uiLayer, out Camera uiCam);
                    foreach (var c in ui.GetComponentsInChildren<Canvas>(true))
                    {
                        SetLayerRecursively(c.gameObject, uiLayer);
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = uiCam;
                        c.planeDistance = 1f;
                    }

                    // Main Menu composite
                    gsm.SetScreen(GameScreen.MainMenu, true);
                    Render3DAndCompositeUI(cam1, uiCam, rt, pixels,
                        new Vector3(-1.35f, 1.65f, 9.8f), new Vector3(0.35f, 1.70f, 14.8f), 66f,
                        Path.Combine(AuditDir, "audit_main_menu.png"));

                    // Intro Chat composite («Техно-Сити»)
                    gsm.SetScreen(GameScreen.IntroComic, true);
                    var introField = typeof(GameUIManager).GetField("_introMessenger", BindingFlags.Instance | BindingFlags.NonPublic);
                    var intro = introField?.GetValue(ui);
                    if (intro != null)
                    {
                        InvokePrivate(intro, "ResetAndStart");
                        for (int b = 0; b < 4; b++) InvokePrivate(intro, "RevealNextBeat");
                    }
                    Render3DAndCompositeUI(cam1, uiCam, rt, pixels,
                        new Vector3(-1.35f, 1.65f, 9.8f), new Vector3(0.35f, 1.70f, 14.8f), 66f,
                        Path.Combine(AuditDir, "audit_intro_chat.png"));
                }
                finally
                {
                    if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                    if (tempUi != null) UnityEngine.Object.DestroyImmediate(tempUi);
                    if (tempGsm != null) UnityEngine.Object.DestroyImmediate(tempGsm);
                    RestoreRealtimeProbes(probes1, prev1);
                }

                // 2. Floor 2 Playing HUD + Developer Console (~)
                EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity", OpenSceneMode.Single);
                var cam2 = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
                var probes2 = DisableRealtimeProbes(out bool[] prev2);
                GameObject tempGsm2 = null, tempUi2 = null, tempCon2 = null, uiCamGo2 = null;
                try
                {
                    int uiLayer = LayerMask.NameToLayer("UI");
                    if (uiLayer < 0) uiLayer = 5;
                    cam2.cullingMask &= ~(1 << uiLayer);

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

                    uiCamGo2 = CreateUiTransparentCamera(uiLayer, out Camera uiCam2);
                    foreach (var c in ui2.GetComponentsInChildren<Canvas>(true))
                    {
                        SetLayerRecursively(c.gameObject, uiLayer);
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = uiCam2;
                        c.planeDistance = 1f;
                    }
                    foreach (var c in console2.GetComponentsInChildren<Canvas>(true))
                    {
                        SetLayerRecursively(c.gameObject, uiLayer);
                        c.renderMode = RenderMode.ScreenSpaceCamera;
                        c.worldCamera = uiCam2;
                        c.planeDistance = 1f;
                        c.sortingOrder = 500;
                    }

                    Render3DAndCompositeUI(cam2, uiCam2, rt, pixels,
                        new Vector3(0.0f, 1.95f, -9.2f), new Vector3(2.8f, 1.35f, 8.0f), 68f,
                        Path.Combine(AuditDir, "audit_hud_console.png"));
                }
                finally
                {
                    if (uiCamGo2 != null) UnityEngine.Object.DestroyImmediate(uiCamGo2);
                    if (tempCon2 != null) UnityEngine.Object.DestroyImmediate(tempCon2);
                    if (tempUi2 != null) UnityEngine.Object.DestroyImmediate(tempUi2);
                    if (tempGsm2 != null) UnityEngine.Object.DestroyImmediate(tempGsm2);
                    RestoreRealtimeProbes(probes2, prev2);
                }

                // 3. Floor 3 & Floor 4 clean 3D shots
                EditorSceneManager.OpenScene("Assets/Scenes/Floor3_Fintech.unity", OpenSceneMode.Single);
                var cam3 = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
                var probes3 = DisableRealtimeProbes(out bool[] prev3);
                try
                {
                    Render3DIntoRT(cam3, rt, new Vector3(0.0f, 2.15f, 16.5f), new Vector3(0.0f, 1.35f, -6.0f), 68f);
                    SaveRT(rt, pixels, Path.Combine(AuditDir, "audit_floor3.png"));
                }
                finally { RestoreRealtimeProbes(probes3, prev3); }

                EditorSceneManager.OpenScene("Assets/Scenes/Floor4_Security.unity", OpenSceneMode.Single);
                var cam4 = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
                var probes4 = DisableRealtimeProbes(out bool[] prev4);
                try
                {
                    Render3DIntoRT(cam4, rt, new Vector3(0.0f, 2.25f, 16.5f), new Vector3(0.0f, 1.50f, -6.0f), 68f);
                    SaveRT(rt, pixels, Path.Combine(AuditDir, "audit_floor4.png"));
                }
                finally { RestoreRealtimeProbes(probes4, prev4); }

                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                Debug.Log("[LiveGameShowcaseCapture] ALL 6 AUDIT SHOTS CAPTURED SUCCESSFULLY.");
            }
            finally
            {
                DeveloperConsoleController.IsConsoleEnabledInSettings = prevConsolePref;
                PlayerPrefs.SetString("htvc_lang", prevLang);
                PlayerPrefs.Save();
            }
        }

        private static void CaptureSettingsConsoleShot()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Floor1_Entropic.unity", OpenSceneMode.Single);
            var mainCam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (mainCam == null) throw new InvalidOperationException("No Camera found in Floor1_Entropic");

            var probes = DisableRealtimeProbes(out bool[] prevProbes);
            GameObject tempGsmGo = null;
            GameObject tempUiGo = null;
            GameObject uiCamGo = null;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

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
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer < 0) uiLayer = 5;
                int origMask = mainCam.cullingMask;
                mainCam.cullingMask &= ~(1 << uiLayer);

                uiCamGo = CreateUiTransparentCamera(uiLayer, out Camera uiCam);
                var canvases = ui.GetComponentsInChildren<Canvas>(true);
                foreach (var c in canvases)
                {
                    SetLayerRecursively(c.gameObject, uiLayer);
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = uiCam;
                    c.planeDistance = 1f;
                }

                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    new Vector3(-1.35f, 1.60f, 10.65f), new Vector3(0.37f, 1.73f, 14.55f), 66f,
                    Path.Combine(ShotDir, "showcase_settings_console.png"));
                mainCam.cullingMask = origMask;
                Debug.Log("[LiveGameShowcaseCapture] Saved showcase_settings_console.png");
            }
            finally
            {
                mainCam.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                if (tempUiGo != null) UnityEngine.Object.DestroyImmediate(tempUiGo);
                if (tempGsmGo != null) UnityEngine.Object.DestroyImmediate(tempGsmGo);
                RestoreRealtimeProbes(probes, prevProbes);
            }
        }

        private static void CaptureFloor2AndConsoleShots()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity", OpenSceneMode.Single);
            var mainCam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (mainCam == null) throw new InvalidOperationException("No Camera found in Floor2_HR");

            var probes = DisableRealtimeProbes(out bool[] prevProbes);
            GameObject tempConsoleGo = null;
            GameObject uiCamGo = null;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            try
            {
                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer < 0) uiLayer = 5;
                int origMask = mainCam.cullingMask;
                mainCam.cullingMask &= ~(1 << uiLayer);

                // Shot 3: Live 3D Floor 2 (HR) player-height view of structured office zones (Kitchen + Coffee Point / Corridor)
                // Capture central corridor + glass meeting room + open space view
                Render3DIntoRT(mainCam, rt, new Vector3(0.0f, 1.95f, -9.2f), new Vector3(2.8f, 1.35f, 8.0f), 68f);
                SaveRT(rt, pixels, Path.Combine(ShotDir, "showcase_floor2_live.png"));
                Debug.Log("[LiveGameShowcaseCapture] Saved showcase_floor2_live.png");

                // Also capture Kitchen & Lounge zone as reference backup if needed
                Render3DIntoRT(mainCam, rt, new Vector3(14.3f, 2.05f, 9.9f), new Vector3(20.2f, 1.15f, 15.8f), 68f);
                SaveRT(rt, pixels, Path.Combine(ShotDir, "showcase_floor2_kitchen.png"));

                // Shot 2: Live 3D Floor 2 scene with Developer Console (~) dropped down showing sv_cheats 1, noclip, god, floor 2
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

                uiCamGo = CreateUiTransparentCamera(uiLayer, out Camera uiCam);
                var canvases = console.GetComponentsInChildren<Canvas>(true);
                foreach (var c in canvases)
                {
                    SetLayerRecursively(c.gameObject, uiLayer);
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = uiCam;
                    c.planeDistance = 1f;
                }

                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    new Vector3(0.0f, 1.95f, -9.2f), new Vector3(2.8f, 1.35f, 8.0f), 68f,
                    Path.Combine(ShotDir, "showcase_console_open.png"));
                mainCam.cullingMask = origMask;
                Debug.Log("[LiveGameShowcaseCapture] Saved showcase_console_open.png");
            }
            finally
            {
                mainCam.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                if (tempConsoleGo != null) UnityEngine.Object.DestroyImmediate(tempConsoleGo);
                RestoreRealtimeProbes(probes, prevProbes);
            }
        }

        private static GameObject CreateUiTransparentCamera(int uiLayer, out Camera uiCam)
        {
            var go = new GameObject("_ShowcaseUICam");
            uiCam = go.AddComponent<Camera>();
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
            return go;
        }

        private static void Render3DAndCompositeUI(Camera mainCam, Camera uiCam, RenderTexture rt3d, Texture2D bgPixels,
            Vector3 pos, Vector3 aim, float fov, string outputPath)
        {
            Render3DIntoRT(mainCam, rt3d, pos, aim, fov);
            RenderTexture.active = rt3d;
            bgPixels.ReadPixels(new Rect(0, 0, rt3d.width, rt3d.height), 0, 0);
            bgPixels.Apply();
            RenderTexture.active = null;

            var rtUi = RenderTexture.GetTemporary(rt3d.width, rt3d.height, 24, RenderTextureFormat.ARGB32);
            var uiPixels = new Texture2D(rt3d.width, rt3d.height, TextureFormat.RGBA32, false);
            try
            {
                Canvas.ForceUpdateCanvases();
                uiCam.targetTexture = rtUi;
                uiCam.aspect = (float)rt3d.width / rt3d.height;
                uiCam.Render();
                uiCam.targetTexture = null;

                RenderTexture.active = rtUi;
                uiPixels.ReadPixels(new Rect(0, 0, rtUi.width, rtUi.height), 0, 0);
                uiPixels.Apply();
                RenderTexture.active = null;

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
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rtUi);
                UnityEngine.Object.DestroyImmediate(uiPixels);
            }
        }

        private static void Render3DIntoRT(Camera camera, RenderTexture rt, Vector3 pos, Vector3 aim, float fov)
        {
            CompleteForwardPlusJobs(camera);
            camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
            camera.targetTexture = rt;
            camera.aspect = 16f / 9f;
            camera.fieldOfView = fov;
            Canvas.ForceUpdateCanvases();
            camera.Render();
            CompleteForwardPlusJobs(camera);
            camera.targetTexture = null;
        }

        private static void SaveRT(RenderTexture rt, Texture2D pixels, string fullPath)
        {
            RenderTexture.active = rt;
            pixels.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            pixels.Apply();
            RenderTexture.active = null;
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
                prevEnabled[i] = probes[i].enabled;
                probes[i].enabled = false;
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
            var m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (m != null) m.Invoke(target, args);
        }
    }
}
#endif
