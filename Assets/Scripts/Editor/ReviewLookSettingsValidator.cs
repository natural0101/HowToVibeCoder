#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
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
        static void Check(bool value, string label) { if (!value) throw new Exception(label); report.passed++; report.checks.Add(label); }
        static void Invoke(object target, string name) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, null);
        static float? ReadRaw(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : (float?)null;

        // PlayerPrefs has no type query. A non-float returns the supplied fallback.
        static bool CanRestoreFloat(string key) => !PlayerPrefs.HasKey(key) ||
            PlayerPrefs.GetFloat(key, -1f).Equals(PlayerPrefs.GetFloat(key, 1f));

        static void WriteRaw(string key, float? value)
        {
            if (value.HasValue) PlayerPrefs.SetFloat(key, value.Value);
            else PlayerPrefs.DeleteKey(key);
        }

        static string Readout(Slider slider) => slider.transform.parent.Find("ValSticker/Value").GetComponent<Text>().text;

        static void Case(float? fov, float? sens, float expectedFov, float expectedSens, bool withPlayer)
        {
            BatchPlayModeLoop.SilenceAudio();
            string context = $"FOV={fov}, sensitivity={sens}, player={withPlayer}: ";
            WriteRaw(PlayerLookPreferences.FovKey, fov);
            WriteRaw(PlayerLookPreferences.SensitivityKey, sens);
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
                Check(PlayerFPSController.Instance == player, context + "expected player owns callbacks");
                if (player) Check(player.FieldOfView == expectedFov && player.MouseSensitivity == expectedSens,
                    context + "controller starts with sanitized preferences");
                var ui = root.AddComponent<GameUIManager>(); ui.enabled = false;
                Invoke(ui, "BuildRootCanvas"); Invoke(ui, "BuildSettingsScreen");
                var sliders = root.GetComponentsInChildren<Slider>(true);
                var f = sliders.Single(s => s.transform.parent.parent.name == "VideoKraftCard");
                var m = sliders.Single(s => s.transform.parent.parent.name == "MouseKraftCard");
                Check(f.value == expectedFov && m.value == expectedSens, context + "initial slider values");
                Check(Readout(f) == Mathf.RoundToInt(expectedFov) + "°" &&
                    Readout(m) == expectedSens.ToString("0.0", CultureInfo.InvariantCulture) + "×", context + "initial readouts");
                Check(Nullable.Equals(ReadRaw(PlayerLookPreferences.FovKey), fov) &&
                    Nullable.Equals(ReadRaw(PlayerLookPreferences.SensitivityKey), sens), context + "opening settings does not rewrite preferences");
                Check(f.minValue == 60 && f.maxValue == 105 && m.minValue == .3f && m.maxValue == 8f, context + "supported slider ranges");

                f.value = 101.4f;
                Check(ReadRaw(PlayerLookPreferences.FovKey) == 101f && Readout(f) == "101°" &&
                    Nullable.Equals(ReadRaw(PlayerLookPreferences.SensitivityKey), sens), context + "FOV rounds without changing sensitivity");
                m.value = 7.3f;
                Check(ReadRaw(PlayerLookPreferences.SensitivityKey) == 7.3f && Readout(m) == "7.3×" &&
                    ReadRaw(PlayerLookPreferences.FovKey) == 101f, context + "sensitivity persists independently");
                if (player) Check(player.FieldOfView == 101 && player.MouseSensitivity == 7.3f, context + "live controller follows UI");
                Check(root.GetComponentsInChildren<Text>(true).All(t => !t.text.Contains("NaN") && !t.text.Contains("Infinity")),
                    context + "no non-finite readouts");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); if(playerRoot) UnityEngine.Object.DestroyImmediate(playerRoot); }
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { status = "FAIL" };
            float? oldFov = ReadRaw(PlayerLookPreferences.FovKey);
            float? oldSens = ReadRaw(PlayerLookPreferences.SensitivityKey);
            bool canRestore = CanRestoreFloat(PlayerLookPreferences.FovKey) && CanRestoreFloat(PlayerLookPreferences.SensitivityKey);
            bool oldOptionsEnabled=EditorSettings.enterPlayModeOptionsEnabled;
            var oldOptions=EditorSettings.enterPlayModeOptions;
            string consoleError = null;
            void CaptureError(string message, string stack, LogType type)
            {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    consoleError ??= message + "\n" + stack;
            }
            Application.logMessageReceived += CaptureError;
            try
            {
                Check(canRestore, "Look preferences can be restored without changing their type");
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                LocalizationDB.EnsureInitialized();
                EditorSettings.enterPlayModeOptionsEnabled=true;
                EditorSettings.enterPlayModeOptions=EnterPlayModeOptions.DisableDomainReload;
                EditorApplication.EnterPlaymode();
                var deadline=DateTime.UtcNow.AddSeconds(35);
                while(!Application.isPlaying && DateTime.UtcNow<deadline) await System.Threading.Tasks.Task.Delay(100);
                Check(Application.isPlaying,"Native Play Mode entered");
                await System.Threading.Tasks.Task.Delay(200);
                foreach (var live in new[] { false, true })
                {
                    Case(null, null, 74, 2, live);
                    Case(null, 3f, 74, 3f, live);
                    Case(90f, null, 90f, 2, live);
                    Case(float.NaN, float.NaN, 74, 2, live);
                    Case(float.PositiveInfinity, float.NegativeInfinity, 74, 2, live);
                    Case(0, 0, 74, 2, live);
                    Case(999, 999, 74, 2, live);
                    Case(59.9f, 8, 74, 8, live);
                    Case(60, 8.01f, 60, 2, live);
                    Case(105, .3f, 105, .3f, live);
                    Case(100, 7.5f, 100, 7.5f, live);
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
                Application.logMessageReceived -= CaptureError;
                if (consoleError != null || Application.isPlaying)
                {
                    report.status = "FAIL";
                    report.failure += "\n" + (consoleError ?? "Play Mode did not exit.");
                }
                EditorSettings.enterPlayModeOptions=oldOptions;
                EditorSettings.enterPlayModeOptionsEnabled=oldOptionsEnabled;
                if (canRestore)
                {
                    WriteRaw(PlayerLookPreferences.FovKey, oldFov);
                    WriteRaw(PlayerLookPreferences.SensitivityKey, oldSens);
                    PlayerPrefs.Save();
                }
                report.prefsRestored = !canRestore || (Nullable.Equals(ReadRaw(PlayerLookPreferences.FovKey), oldFov) &&
                    Nullable.Equals(ReadRaw(PlayerLookPreferences.SensitivityKey), oldSens));
                if (!report.prefsRestored)
                {
                    report.status = "FAIL";
                    report.failure += "\nLook preferences were not restored.";
                }
                var path=Path.GetFullPath(Path.Combine(Application.dataPath,"../Logs/review-look-settings.json"));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path,JsonUtility.ToJson(report,true));
                EditorApplication.Exit(report.status=="PASS" && report.prefsRestored ? 0:1);
            }
        }
    }
}
#endif
