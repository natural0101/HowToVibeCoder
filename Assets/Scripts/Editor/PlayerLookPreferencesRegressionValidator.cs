#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HowToVibeCoder.Editor
{
    /// <summary>Real Awake/Start and camera rays; empty unsaved scene, no save system or gameplay fixture.</summary>
    public static class PlayerLookPreferencesRegressionValidator
    {
        [Serializable] sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public int passed, exceptions;
            public bool prefsRestored;
            public List<string> checks = new(), errors = new();
        }
        static Report report;
        static bool Same(float a, float b) => float.IsNaN(a) && float.IsNaN(b) || a.Equals(b);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);
        static void Check(bool good, string description)
        {
            if (!good) throw new InvalidOperationException(description);
            report.passed++; report.checks.Add(description);
        }
        static void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                report.errors.Add(message + "\n" + stack);
        }
        static void Case(BatchPlayModeLoop loop, string name, float? fov, float? sensitivity, float expectFov, float expectSensitivity)
        {
            BatchPlayModeLoop.SilenceAudio();
            if (fov.HasValue) PlayerPrefs.SetFloat("HTVC_FOV", fov.Value); else PlayerPrefs.DeleteKey("HTVC_FOV");
            if (sensitivity.HasValue) PlayerPrefs.SetFloat("HTVC_MouseSens", sensitivity.Value); else PlayerPrefs.DeleteKey("HTVC_MouseSens");
            // Inactive assembly lets actual Awake discover the already-present Camera.
            var root = new GameObject("LookPreferencesFixture_" + name); root.SetActive(false);
            try
            {
                var pivot = new GameObject("CameraPivot").transform; pivot.SetParent(root.transform, false);
                pivot.localPosition = Vector3.up * 1.66f;
                var camera = new GameObject("MainCamera").AddComponent<Camera>();
                camera.transform.SetParent(pivot, false); camera.nearClipPlane = .08f; camera.farClipPlane = 380;
                camera.pixelRect = new Rect(0, 0, 640, 480);
                var controller = root.AddComponent<PlayerFPSController>(); controller.PlayerCamera = camera; controller.CameraPivot = pivot;
                root.SetActive(true); loop.Frame(); loop.Frame();
                Check(PlayerFPSController.Instance == controller, name + ": real Awake owns singleton");
                Check(Same(controller.FieldOfView, expectFov) && Same(controller.MouseSensitivity, expectSensitivity), name + ": controller values");
                Check(Same(camera.fieldOfView, expectFov), name + ": real Start applies camera FOV");
                Check(PlayerPrefs.HasKey("HTVC_FOV") == fov.HasValue && (!fov.HasValue || Same(PlayerPrefs.GetFloat("HTVC_FOV"), fov.Value)), name + ": FOV preference unmodified");
                Check(PlayerPrefs.HasKey("HTVC_MouseSens") == sensitivity.HasValue && (!sensitivity.HasValue || Same(PlayerPrefs.GetFloat("HTVC_MouseSens"), sensitivity.Value)), name + ": sensitivity preference unmodified");
                // Reproduce navigation's west-facing camera and native SendMouseEvents corner ray.
                root.transform.rotation = Quaternion.LookRotation(Vector3.left);
                var centerRay = camera.ScreenPointToRay(camera.pixelRect.center);
                Check(Vector3.Dot(centerRay.direction.normalized, camera.transform.forward) > .9999f,
                    name + ": center screen ray follows camera forward");
                foreach (var point in new[] { Vector3.zero, new Vector3(320, 240, 0), new Vector3(639, 479, 0) })
                {
                    var ray = camera.ScreenPointToRay(point);
                    Check(Finite(ray.origin) && Finite(ray.direction) && ray.direction.sqrMagnitude > .99f, name + ": finite screen ray at " + point);
                }
                loop.Frame();
                Check(report.errors.Count == 0, name + ": no camera/runtime errors");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
            Check(ReferenceEquals(PlayerFPSController.Instance, null), name + ": destroyed fixture releases singleton");
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio();
            await System.Threading.Tasks.Task.Yield();
            AudioListener.volume = 0f;
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            bool hadFov = PlayerPrefs.HasKey("HTVC_FOV"), hadSensitivity = PlayerPrefs.HasKey("HTVC_MouseSens");
            float oldFov = PlayerPrefs.GetFloat("HTVC_FOV"), oldSensitivity = PlayerPrefs.GetFloat("HTVC_MouseSens");
            Application.logMessageReceived += Log;
            try
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                using (var loop = new BatchPlayModeLoop())
                {
                    loop.Enter();
                    Case(loop, "missing", null, null, 74, 2);
                    Case(loop, "missing-fov-only", null, 4f, 74, 4f);
                    Case(loop, "missing-sensitivity-only", 90f, null, 90f, 2);
                    Case(loop, "zero", 0, 0, 74, 2);
                    Case(loop, "nan", float.NaN, float.NaN, 74, 2);
                    Case(loop, "positive-infinity", float.PositiveInfinity, float.PositiveInfinity, 74, 2);
                    Case(loop, "negative-infinity", float.NegativeInfinity, float.NegativeInfinity, 74, 2);
                    Case(loop, "below-minimum", 59, .29f, 74, 2);
                    Case(loop, "above-maximum", 106, 8.01f, 74, 2);
                    Case(loop, "minimum", 60, .3f, 60, .3f);
                    Case(loop, "maximum", 105, 8, 105, 8);
                    Case(loop, "valid-custom", 83, 2.7f, 83, 2.7f);
                    Case(loop, "valid-api-outside-ui", 100, 7.5f, 100, 7.5f);
                    Case(loop, "invalid-fov-only", 0, 3.2f, 74, 3.2f);
                    Case(loop, "invalid-sensitivity-only", 100, 0, 100, 2);
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions");
                report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                Application.logMessageReceived -= Log;
                if (hadFov) PlayerPrefs.SetFloat("HTVC_FOV", oldFov); else PlayerPrefs.DeleteKey("HTVC_FOV");
                if (hadSensitivity) PlayerPrefs.SetFloat("HTVC_MouseSens", oldSensitivity); else PlayerPrefs.DeleteKey("HTVC_MouseSens");
                PlayerPrefs.Save();
                report.prefsRestored = PlayerPrefs.HasKey("HTVC_FOV") == hadFov && PlayerPrefs.HasKey("HTVC_MouseSens") == hadSensitivity
                    && (!hadFov || Same(PlayerPrefs.GetFloat("HTVC_FOV"), oldFov)) && (!hadSensitivity || Same(PlayerPrefs.GetFloat("HTVC_MouseSens"), oldSensitivity));
                if (!report.prefsRestored) { report.status = "FAIL"; report.failure += "\nPreference restoration failed"; }
                string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/player-look-preferences-regression.json"));
                Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, JsonUtility.ToJson(report, true));
                Debug.Log("[PlayerLookPreferencesRegression] " + report.status + ": " + report.passed + " checks; prefsRestored=" + report.prefsRestored);
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
