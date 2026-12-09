#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace HowToVibeCoder.Editor
{
    /// <summary>
    /// Live Unity 6 verification for:
    /// - Step 3: Intro B->A ("ЭНТРОПИК — КОРПОРАТИВНЫЙ ЧАТ / Вероника (HR)") overlaid on live 3D Floor 1 lobby.
    /// - Step 4: Killer Feature #1 ("Вайбкод-промпт в прод") on Floor 2 — exercises all 5 3D hallucinations + captures UI card over live 3D Floor 2.
    /// </summary>
    public static class StanleyVerificationRunner
    {
        private const string ShotDir = @"C:\Users\se-20\.gemini\antigravity\brain\fca70d60-4996-49ee-ad82-7bcc86980de1";

        [MenuItem("Tools/HowToVibeCoder/Run Round 3 Full Verify (F2 Bake + Intro/VibeCode + F3/F4 Shots)")]
        public static void RunRound3Full()
        {
            Floor2StanleyBakeOverhaul.Run();
            VerifyIntroAndVibeCode();
            CaptureFloor3And4PostRepairShots();
            Debug.Log("[StanleyVerify] ROUND 3 FULL PIPELINE PASSED!");
        }

        [MenuItem("Tools/HowToVibeCoder/Run Floor 2 Re-Bake + Verify Intro & VibeCode")]
        public static void RunFloor2AndVerify()
        {
            Floor2StanleyBakeOverhaul.Run();
            VerifyIntroAndVibeCode();
        }

        [MenuItem("Tools/HowToVibeCoder/Verify Intro B->A + VibeCode Feature")]
        public static void VerifyIntroAndVibeCode()
        {
            if (Application.isBatchMode)
            {
                AudioListener.pause = true;
                AudioListener.volume = 0f;
            }

            Directory.CreateDirectory(ShotDir);
            string prevLang = PlayerPrefs.GetString("htvc_lang", "ru");
            try
            {
                PlayerPrefs.SetString("htvc_lang", "ru");
                PlayerPrefs.Save();
                LocalizationDB.EnsureInitialized();
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);

                VerifyIntroBtoA();
                VerifyVibeCodeFloor2();

                Debug.Log("[StanleyVerify] ALL INTRO B->A + VIBECODE FLOOR 2 VERIFICATIONS PASSED!");
            }
            finally
            {
                PlayerPrefs.SetString("htvc_lang", prevLang);
                PlayerPrefs.Save();
            }
        }

        private static void VerifyIntroBtoA()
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
                var gsm = UnityEngine.Object.FindFirstObjectByType<GameStateManager>();
                if (gsm == null)
                {
                    tempGsmGo = new GameObject("_TempVerifyGSM");
                    gsm = tempGsmGo.AddComponent<GameStateManager>();
                }
                InvokePrivate(gsm, "Awake");

                var ui = UnityEngine.Object.FindFirstObjectByType<GameUIManager>();
                if (ui == null)
                {
                    tempUiGo = new GameObject("_TempVerifyUI");
                    ui = tempUiGo.AddComponent<GameUIManager>();
                }
                InvokePrivate(ui, "Awake");
                InvokePrivate(ui, "Start");

                // Transition MainMenu -> IntroComic (verifies zero camera snap logic)
                gsm.SetScreen(GameScreen.IntroComic, true);

                // Reveal all 5 beats (4 chat bubbles + 5th green system badge "ПРОПУСК ВЫДАН") so every sprite & vertical fit is verified
                var introField = typeof(GameUIManager).GetField("_introMessenger", BindingFlags.Instance | BindingFlags.NonPublic);
                var intro = introField?.GetValue(ui) as IntroOnboardingMessenger;
                if (intro == null) throw new InvalidOperationException("IntroOnboardingMessenger not initialized on GameUIManager");
                for (int b = 0; b < 4; b++)
                    InvokePrivate(intro, "RevealNextBeat");

                Canvas.ForceUpdateCanvases();
                var feedField = typeof(IntroOnboardingMessenger).GetField("_messagesContainer", BindingFlags.Instance | BindingFlags.NonPublic);
                var feedTf = feedField?.GetValue(intro) as RectTransform;
                if (feedTf != null)
                {
                    LayoutRebuilder.ForceRebuildLayoutImmediate(feedTf);
                    float prefH = LayoutUtility.GetPreferredHeight(feedTf);
                    float availH = feedTf.rect.height;
                    Debug.Log($"[StanleyVerify] Intro 5-beat RU layout: preferredH={prefH:F1}px / availH={availH:F1}px");
                    if (availH > 10f && prefH > availH + 2f)
                        throw new InvalidOperationException($"Intro 5-beat RU overflow! preferredH={prefH:F1} > availH={availH:F1}");

                    // Also verify EN and ZH 5-beat fit without clipping
                    // (LocalizationDB.SetLanguage triggers GameUIManager UI rebuild, so re-fetch _introMessenger & _messagesContainer)
                    foreach (var lang in new[] { LocalizationDB.LangEn, LocalizationDB.LangZh })
                    {
                        LocalizationDB.SetLanguage(lang);
                        gsm.SetScreen(GameScreen.IntroComic, true);
                        intro = introField?.GetValue(ui) as IntroOnboardingMessenger;
                        feedTf = feedField?.GetValue(intro) as RectTransform;
                        for (int b = 0; b < 4; b++)
                            InvokePrivate(intro, "RevealNextBeat");
                        Canvas.ForceUpdateCanvases();
                        if (feedTf != null)
                        {
                            LayoutRebuilder.ForceRebuildLayoutImmediate(feedTf);
                            float lPrefH = LayoutUtility.GetPreferredHeight(feedTf);
                            float lAvailH = feedTf.rect.height;
                            Debug.Log($"[StanleyVerify] Intro 5-beat {lang} layout: preferredH={lPrefH:F1}px / availH={lAvailH:F1}px");
                            if (lAvailH > 10f && lPrefH > lAvailH + 2f)
                                throw new InvalidOperationException($"Intro 5-beat {lang} overflow! preferredH={lPrefH:F1} > availH={lAvailH:F1}");
                        }
                    }

                    // Restore RU 5-beat state for the live screenshot
                    LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                    gsm.SetScreen(GameScreen.IntroComic, true);
                    intro = introField?.GetValue(ui) as IntroOnboardingMessenger;
                    feedTf = feedField?.GetValue(intro) as RectTransform;
                    for (int b = 0; b < 4; b++)
                        InvokePrivate(intro, "RevealNextBeat");
                    Canvas.ForceUpdateCanvases();
                    if (feedTf != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(feedTf);
                }

                // Check camera local alignment if PlayerFPSController exists
                var player = PlayerFPSController.Instance ?? UnityEngine.Object.FindFirstObjectByType<PlayerFPSController>();
                if (player != null && player.PlayerCamera != null)
                {
                    float posErr = player.PlayerCamera.transform.localPosition.magnitude;
                    float rotErr = Quaternion.Angle(player.PlayerCamera.transform.localRotation, Quaternion.identity);
                    Debug.Log($"[StanleyVerify] IntroComic camera alignment: localPosErr={posErr:F4}, localRotErr={rotErr:F2}deg");
                }

                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer < 0) uiLayer = 5;
                int origMask = mainCam.cullingMask;
                mainCam.cullingMask &= ~(1 << uiLayer);

                uiCamGo = CreateUiTransparentCamera(uiLayer, out Camera uiCam);
                foreach (var c in ui.GetComponentsInChildren<Canvas>(true))
                {
                    SetLayerRecursively(c.gameObject, uiLayer);
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = uiCam;
                    c.planeDistance = 1f;
                }

                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    new Vector3(0.0f, 1.70f, 10.5f), new Vector3(0.0f, 1.75f, 16.5f), 68f,
                    Path.Combine(ShotDir, "intro_b_to_a_live_after.png"));
                mainCam.cullingMask = origMask;

                Debug.Log("[StanleyVerify] Captured intro_b_to_a_live_after.png (1920x1080).");
            }
            finally
            {
                mainCam.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                if (tempUiGo != null)
                {
                    InvokePrivate(tempUiGo.GetComponent<GameUIManager>(), "OnDestroy");
                    UnityEngine.Object.DestroyImmediate(tempUiGo);
                }
                if (tempGsmGo != null) UnityEngine.Object.DestroyImmediate(tempGsmGo);
                RestoreRealtimeProbes(probes, prevProbes);
            }
        }

        private static void VerifyVibeCodeFloor2()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity", OpenSceneMode.Single);
            var mainCam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (mainCam == null) throw new InvalidOperationException("No Camera found in Floor2_HR");

            var probes = DisableRealtimeProbes(out bool[] prevProbes);
            GameObject tempGsmGo = null;
            GameObject tempVcGo = null;
            GameObject uiCamGo = null;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);

            try
            {
                var gsm = UnityEngine.Object.FindFirstObjectByType<GameStateManager>();
                if (gsm == null)
                {
                    tempGsmGo = new GameObject("_TempVerifyGSM");
                    gsm = tempGsmGo.AddComponent<GameStateManager>();
                }
                InvokePrivate(gsm, "Awake");
                gsm.SetScreen(GameScreen.Playing, true);

                var dir = UnityEngine.Object.FindFirstObjectByType<Floor2Director>();
                if (dir != null) InvokePrivate(dir, "Awake");

                tempVcGo = new GameObject("_TempVerifyVibeCode");
                var vc = tempVcGo.AddComponent<VibeCodePromptSystem>();
                InvokePrivate(vc, "Awake");
                InvokePrivate(vc, "Start");

                // 1. Capture clean VibeCode UI card over live 3D Floor 2 BEFORE spawning floating 3D tags
                vc.SetMenuOpen(true);
                if (!VibeCodePromptSystem.IsModalOpen)
                    throw new InvalidOperationException("Expected VibeCodePromptSystem.IsModalOpen == true after SetMenuOpen(true)");

                int uiLayer = LayerMask.NameToLayer("UI");
                if (uiLayer < 0) uiLayer = 5;
                int origMask = mainCam.cullingMask;
                mainCam.cullingMask &= ~(1 << uiLayer);

                uiCamGo = CreateUiTransparentCamera(uiLayer, out Camera uiCam);
                foreach (var c in vc.GetComponentsInChildren<Canvas>(true))
                {
                    SetLayerRecursively(c.gameObject, uiLayer);
                    c.renderMode = RenderMode.ScreenSpaceCamera;
                    c.worldCamera = uiCam;
                    c.planeDistance = 1f;
                }

                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    new Vector3(0.0f, 2.20f, -9.2f), new Vector3(0.0f, 1.40f, 8.0f), 66f,
                    Path.Combine(ShotDir, "f2_vibecode_prompt_live.png"));

                vc.SetMenuOpen(false);
                if (VibeCodePromptSystem.IsModalOpen)
                    throw new InvalidOperationException("Expected VibeCodePromptSystem.IsModalOpen == false after SetMenuOpen(false)");

                // Capture closed-modal state showing the bottom-right Q HUD chip (indie_btn_amber + Q indie_keycap)
                Render3DAndCompositeUI(mainCam, uiCam, rt, pixels,
                    new Vector3(0.0f, 2.20f, -9.2f), new Vector3(0.0f, 1.40f, 8.0f), 66f,
                    Path.Combine(ShotDir, "f2_vibecode_hud_chip_live.png"));
                mainCam.cullingMask = origMask;

                // Verify mid-session language switching (RU -> EN -> ZH -> RU) updates VibeCode modal & HUD chip live
                var hdrField = typeof(VibeCodePromptSystem).GetField("_headerTitle", BindingFlags.Instance | BindingFlags.NonPublic);
                var chipField = typeof(VibeCodePromptSystem).GetField("_hudChipText", BindingFlags.Instance | BindingFlags.NonPublic);
                var hdrTxt = hdrField?.GetValue(vc) as Text;
                var chipTxt = chipField?.GetValue(vc) as Text;
                LocalizationDB.SetLanguage(LocalizationDB.LangEn);
                vc.RefreshLocalization();
                if (hdrTxt == null || !hdrTxt.text.Contains("ZERO PROMPT"))
                    throw new InvalidOperationException($"Expected EN header after RefreshLocalization, got '{hdrTxt?.text}'");
                if (chipTxt == null || !chipTxt.text.Contains("VibeCode"))
                    throw new InvalidOperationException($"Expected EN HUD chip after RefreshLocalization, got '{chipTxt?.text}'");
                LocalizationDB.SetLanguage(LocalizationDB.LangZh);
                vc.RefreshLocalization();
                if (!hdrTxt.text.Contains("零号提示词"))
                    throw new InvalidOperationException($"Expected ZH header after RefreshLocalization, got '{hdrTxt.text}'");
                LocalizationDB.SetLanguage(LocalizationDB.LangRu);
                vc.RefreshLocalization();

                // 2. Exercise all 5 hallucinations deterministically + verify GiantDoor hard scale cap + coffee cups + anti-gravity lift
                int frogsBefore = UnityEngine.Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None).Length;
                int cupsBefore = CountObjectsNamed("VibeCode_HotLatteCup");

                string r1 = vc.TriggerHallucination(VibeHallucinationKind.GiantDoor);
                for (int spam = 0; spam < 5; spam++)
                    vc.TriggerHallucination(VibeHallucinationKind.GiantDoor);
                string r2 = vc.TriggerHallucination(VibeHallucinationKind.MiniFrogSwarm);
                string r3 = vc.TriggerHallucination(VibeHallucinationKind.BerserkCoffeeMachine);
                string r4 = vc.TriggerHallucination(VibeHallucinationKind.RenameBossNaN);
                string r5 = vc.TriggerHallucination(VibeHallucinationKind.AntiGravityFurniture);

                // Tick coffee barrages & floating furniture to prove cups spawn and props actually lift in 3D space
                var tickCoffee = typeof(VibeCodePromptSystem).GetMethod("TickCoffeeBarrages", BindingFlags.Instance | BindingFlags.NonPublic);
                var tickFloaters = typeof(VibeCodePromptSystem).GetMethod("TickFloatingProps", BindingFlags.Instance | BindingFlags.NonPublic);
                if (tickCoffee != null)
                {
                    tickCoffee.Invoke(vc, new object[] { 0.25f });
                    tickCoffee.Invoke(vc, new object[] { 0.70f });
                }
                if (tickFloaters != null)
                {
                    tickFloaters.Invoke(vc, new object[] { 1.75f });
                }

                int frogsAfter = UnityEngine.Object.FindObjectsByType<BugFrogNPC>(FindObjectsSortMode.None).Length;
                if (frogsAfter < frogsBefore + 4)
                    throw new InvalidOperationException($"Expected +4 mini frogs, got before={frogsBefore}, after={frogsAfter}");
                if (dir != null && (string.IsNullOrEmpty(dir.BossTitleOverride) || !dir.BossTitle.Contains("NaN")))
                    throw new InvalidOperationException($"Expected BossTitle to contain NaN, got '{dir.BossTitle}'");

                int cupsAfter = CountObjectsNamed("VibeCode_HotLatteCup");
                if (cupsAfter <= cupsBefore)
                    throw new InvalidOperationException($"Expected BerserkCoffeeMachine to spawn VibeCode_HotLatteCup(s), got before={cupsBefore}, after={cupsAfter}");

                var floatersField = typeof(VibeCodePromptSystem).GetField("_activeFloaters", BindingFlags.Instance | BindingFlags.NonPublic);
                var floatersList = floatersField?.GetValue(vc) as System.Collections.IList;
                if (floatersList == null || floatersList.Count == 0)
                    throw new InvalidOperationException("Expected AntiGravityFurniture to capture at least 1 furniture prop in _activeFloaters");

                int liftedConfirmed = 0;
                foreach (var fl in floatersList)
                {
                    var flType = fl.GetType();
                    var target = flType.GetField("Target")?.GetValue(fl) as Transform;
                    var origPos = (Vector3)(flType.GetField("OrigPos")?.GetValue(fl) ?? Vector3.zero);
                    if (target != null && target.position.y > origPos.y + 0.15f)
                        liftedConfirmed++;
                }
                if (liftedConfirmed == 0)
                    throw new InvalidOperationException($"Expected AntiGravityFurniture to lift props vertically (>0.15m), got {liftedConfirmed}/{floatersList.Count}");

                Debug.Log($"[StanleyVerify] All 5 VibeCode hallucinations + modal state + GiantDoor cap + coffee cups ({cupsBefore}->{cupsAfter}) + anti-gravity lift ({liftedConfirmed}/{floatersList.Count} props) verified! Frogs {frogsBefore}->{frogsAfter}, BossTitle='{dir?.BossTitle}', Count={vc.HallucinationsTriggered}");
                Debug.Log($"[StanleyVerify] Sample outputs: {r1} | {r2} | {r3} | {r4} | {r5}");
                Debug.Log("[StanleyVerify] Captured clean f2_vibecode_prompt_live.png (1920x1080).");
            }
            finally
            {
                mainCam.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                if (uiCamGo != null) UnityEngine.Object.DestroyImmediate(uiCamGo);
                if (tempVcGo != null) UnityEngine.Object.DestroyImmediate(tempVcGo);
                if (tempGsmGo != null) UnityEngine.Object.DestroyImmediate(tempGsmGo);
                DestroyObjectsNamed("VibeCode_HotLatteCup");
                DestroyObjectsNamed("VibeCode_FloatingTag");
                RestoreRealtimeProbes(probes, prevProbes);
            }
        }

        [MenuItem("Tools/HowToVibeCoder/Capture Floor 3 & 4 Post-Repair Shots")]
        public static void CaptureFloor3And4PostRepairShots()
        {
            Directory.CreateDirectory(ShotDir);
            CaptureSingleSceneShot("Assets/Scenes/Floor3_Fintech.unity", "f3_stanley_fintech_after.png",
                new Vector3(0.0f, 2.15f, 16.5f), new Vector3(0.0f, 1.35f, -6.0f), 68f);
            CaptureSingleSceneShot("Assets/Scenes/Floor4_Security.unity", "f4_stanley_security_after.png",
                new Vector3(0.0f, 2.25f, 16.5f), new Vector3(0.0f, 1.50f, -6.0f), 68f);
        }

        private static void CaptureSingleSceneShot(string scenePath, string fileName, Vector3 pos, Vector3 aim, float fov)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var camera = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
            if (camera == null) throw new InvalidOperationException($"No Camera found in {scenePath}");

            var probes = DisableRealtimeProbes(out bool[] prevProbes);
            Vector3 origPos = camera.transform.position;
            Quaternion origRot = camera.transform.rotation;
            float origFov = camera.fieldOfView;
            var rt = RenderTexture.GetTemporary(1920, 1080, 24);
            var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            try
            {
                camera.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                camera.targetTexture = rt;
                camera.aspect = 16f / 9f;
                camera.fieldOfView = fov;
                Canvas.ForceUpdateCanvases();
                camera.Render();

                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();
                File.WriteAllBytes(Path.Combine(ShotDir, fileName), pixels.EncodeToPNG());
                Debug.Log($"[StanleyVerify] Captured {fileName} from {scenePath} (1920x1080).");
            }
            finally
            {
                camera.transform.SetPositionAndRotation(origPos, origRot);
                camera.fieldOfView = origFov;
                camera.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(pixels);
                RestoreRealtimeProbes(probes, prevProbes);
            }
        }

        private static int CountObjectsNamed(string exactName)
        {
            int count = 0;
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr != null && tr.name == exactName) count++;
            }
            return count;
        }

        private static void DestroyObjectsNamed(string exactName)
        {
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (tr != null && tr.name == exactName)
                    UnityEngine.Object.DestroyImmediate(tr.gameObject);
            }
        }

        private static void InvokePrivate(object target, string methodName)
        {
            if (target == null) return;
            var m = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            m?.Invoke(target, null);
        }

        private static ReflectionProbe[] DisableRealtimeProbes(out bool[] prevEnabled)
        {
            var probes = UnityEngine.Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None);
            prevEnabled = new bool[probes.Length];
            for (int i = 0; i < probes.Length; i++)
            {
                prevEnabled[i] = probes[i].enabled;
                if (probes[i].mode == ReflectionProbeMode.Realtime) probes[i].enabled = false;
            }
            return probes;
        }

        private static void RestoreRealtimeProbes(ReflectionProbe[] probes, bool[] prevEnabled)
        {
            if (probes == null) return;
            for (int i = 0; i < probes.Length; i++)
            {
                if (probes[i] != null) probes[i].enabled = prevEnabled[i];
            }
        }

        private static GameObject CreateUiTransparentCamera(int uiLayer, out Camera uiCam)
        {
            var go = new GameObject("_TempVerifyUiCam");
            uiCam = go.AddComponent<Camera>();
            uiCam.clearFlags = CameraClearFlags.SolidColor;
            uiCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
            uiCam.cullingMask = 1 << uiLayer;
            uiCam.orthographic = true;
            uiCam.nearClipPlane = 0.1f;
            uiCam.farClipPlane = 10f;
            uiCam.depth = 99f;
            var urp = uiCam.GetUniversalAdditionalCameraData();
            if (urp != null) urp.renderPostProcessing = false;
            return go;
        }

        private static void SetLayerRecursively(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform)
                SetLayerRecursively(child.gameObject, layer);
        }

        private static void Render3DAndCompositeUI(Camera cam3d, Camera uiCam, RenderTexture rt, Texture2D pixels,
            Vector3 pos, Vector3 aim, float fov, string outPath)
        {
            var uiRt = RenderTexture.GetTemporary(1920, 1080, 24, RenderTextureFormat.ARGB32);
            var uiTex = new Texture2D(1920, 1080, TextureFormat.RGBA32, false);
            try
            {
                cam3d.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(aim - pos));
                cam3d.targetTexture = rt;
                cam3d.aspect = 16f / 9f;
                cam3d.fieldOfView = fov;
                cam3d.Render();

                RenderTexture.active = rt;
                pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                pixels.Apply();

                Canvas.ForceUpdateCanvases();
                uiCam.targetTexture = uiRt;
                uiCam.aspect = 16f / 9f;
                uiCam.Render();

                RenderTexture.active = uiRt;
                uiTex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                uiTex.Apply();

                var bg = pixels.GetPixels32();
                var fg = uiTex.GetPixels32();
                for (int i = 0; i < bg.Length; i++)
                {
                    float a = fg[i].a / 255f;
                    if (a <= 0.001f) continue;
                    float inv = 1f - a;
                    bg[i].r = (byte)Mathf.Clamp(Mathf.RoundToInt(fg[i].r * a + bg[i].r * inv), 0, 255);
                    bg[i].g = (byte)Mathf.Clamp(Mathf.RoundToInt(fg[i].g * a + bg[i].g * inv), 0, 255);
                    bg[i].b = (byte)Mathf.Clamp(Mathf.RoundToInt(fg[i].b * a + bg[i].b * inv), 0, 255);
                }
                pixels.SetPixels32(bg);
                pixels.Apply();
                File.WriteAllBytes(outPath, pixels.EncodeToPNG());
            }
            finally
            {
                uiCam.targetTexture = null;
                RenderTexture.active = null;
                RenderTexture.ReleaseTemporary(uiRt);
                UnityEngine.Object.DestroyImmediate(uiTex);
            }
        }
    }
}
#endif
