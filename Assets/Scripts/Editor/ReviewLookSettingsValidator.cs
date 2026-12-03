#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.Editor
{
    public static class ReviewLookSettingsValidator
    {
        [Serializable] sealed class Report { public string status, failure; public int passed; public bool prefsRestored; public List<string> checks = new(); }
        static Report report;
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static void Check(bool value, string label) { if (!value) throw new Exception(label); report.passed++; report.checks.Add(label); }
        static void Invoke(object target, string name) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        static void Case(float fov, float sens, float expectedFov, float expectedSens, bool withPlayer)
        {
            PlayerPrefs.SetFloat("HTVC_FOV", fov); PlayerPrefs.SetFloat("HTVC_MouseSens", sens);
            var root = new GameObject("ReviewSettingsFixture");
            root.SetActive(false);
            GameObject playerRoot = null;
            try
            {
                PlayerFPSController player = null;
                if (withPlayer)
                {
                    playerRoot = new GameObject("ReviewSettingsPlayer");
                    player = playerRoot.AddComponent<PlayerFPSController>(); player.enabled = false;
                }
                var ui = root.AddComponent<GameUIManager>(); ui.enabled = false;
                Invoke(ui, "BuildProceduralSprites"); Invoke(ui, "BuildRootCanvas"); Invoke(ui, "BuildSettingsScreen");
                var sliders = root.GetComponentsInChildren<Slider>(true);
                var f = sliders.Single(s => s.transform.parent.name.Contains("FOV"));
                var m = sliders.Single(s => s.transform.parent.name.Contains("Чувствительность") || s.transform.parent.name.Contains("Sensitivity"));
                Check(Finite(f.value) && Mathf.Approximately(f.value, expectedFov), $"{fov}/{sens}, player={withPlayer}: finite FOV from preference");
                Check(Finite(m.value) && Mathf.Approximately(m.value, expectedSens), "Sensitivity read from preference");
                Check(f.minValue == 60 && f.maxValue == 105 && m.minValue == .3f && m.maxValue == 8f, "UI ranges preserve supported controller limits");
                f.value = 101; m.value = 7.3f;
                Check(Mathf.Approximately(PlayerPrefs.GetFloat("HTVC_FOV"), 101), "FOV callback persists with or without player");
                Check(Mathf.Approximately(PlayerPrefs.GetFloat("HTVC_MouseSens"), 7.3f), "Sensitivity callback persists with or without player");
                if (player) Check(player.FieldOfView == 101 && Mathf.Approximately(player.MouseSensitivity,7.3f), "Live controller follows UI");
                foreach (var t in root.GetComponentsInChildren<Text>(true)) Check(!t.text.Contains("NaN") && !t.text.Contains("Infinity"), "No non-finite readout");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); if(playerRoot) UnityEngine.Object.DestroyImmediate(playerRoot); }
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { status = "FAIL" };
            bool hadFov=PlayerPrefs.HasKey("HTVC_FOV"), hadSens=PlayerPrefs.HasKey("HTVC_MouseSens");
            float oldFov=PlayerPrefs.GetFloat("HTVC_FOV"), oldSens=PlayerPrefs.GetFloat("HTVC_MouseSens");
            bool oldOptionsEnabled=EditorSettings.enterPlayModeOptionsEnabled;
            var oldOptions=EditorSettings.enterPlayModeOptions;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                LocalizationDB.EnsureInitialized();
                EditorSettings.enterPlayModeOptionsEnabled=true;
                EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
                EditorApplication.EnterPlaymode();
                var deadline=DateTime.UtcNow.AddSeconds(35);
                while(!Application.isPlaying && DateTime.UtcNow<deadline) await System.Threading.Tasks.Task.Delay(100);
                Check(Application.isPlaying,"Native Play Mode entered");
                await System.Threading.Tasks.Task.Delay(200);
                    foreach(var live in new[]{false,true})
                    {
                        Case(float.NaN,float.NaN,74,2,live);
                        Case(float.PositiveInfinity,float.NegativeInfinity,74,2,live);
                        Case(0,0,74,2,live); Case(999,999,74,2,live);
                        Case(100,7.5f,100,7.5f,live);
                    }
                report.status="PASS";
            }
            catch(Exception e) { report.failure=e.ToString(); }
            finally
            {
                if(Application.isPlaying)
                {
                    EditorApplication.ExitPlaymode();
                    var deadline=DateTime.UtcNow.AddSeconds(20);
                    while(Application.isPlaying && DateTime.UtcNow<deadline) await System.Threading.Tasks.Task.Delay(100);
                }
                EditorSettings.enterPlayModeOptions=oldOptions;
                EditorSettings.enterPlayModeOptionsEnabled=oldOptionsEnabled;
                if(hadFov) PlayerPrefs.SetFloat("HTVC_FOV",oldFov); else PlayerPrefs.DeleteKey("HTVC_FOV");
                if(hadSens) PlayerPrefs.SetFloat("HTVC_MouseSens",oldSens); else PlayerPrefs.DeleteKey("HTVC_MouseSens");
                PlayerPrefs.Save(); report.prefsRestored=PlayerPrefs.HasKey("HTVC_FOV")==hadFov && PlayerPrefs.HasKey("HTVC_MouseSens")==hadSens && (!hadFov || PlayerPrefs.GetFloat("HTVC_FOV").Equals(oldFov)) && (!hadSens || PlayerPrefs.GetFloat("HTVC_MouseSens").Equals(oldSens));
                var path=Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/review-look-settings.json"));
                File.WriteAllText(path,JsonUtility.ToJson(report,true));
                EditorApplication.Exit(report.status=="PASS" && report.prefsRestored ? 0:1);
            }
        }
    }
}
#endif
