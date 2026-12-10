#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using HowToVibeCoder.Core;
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
        static float? ReadRaw(string key) => PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : (float?)null;
        static void SetRaw(string key, float? value)
        {
            if (value.HasValue) PlayerPrefs.SetFloat(key, value.Value);
            else PlayerPrefs.DeleteKey(key);
        }
        // PlayerPrefs returns the supplied fallback for a key stored with another type.
        static bool CanRestoreFloat(string key) => !PlayerPrefs.HasKey(key) ||
            Same(PlayerPrefs.GetFloat(key, -1f), PlayerPrefs.GetFloat(key, 1f));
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
            SetRaw(PlayerLookPreferences.FovKey, fov);
            SetRaw(PlayerLookPreferences.SensitivityKey, sensitivity);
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
                // Saves and the lift reposition the same controller. A previous camera kick or
                // roll must not survive the move or override the player's preferred FOV.
                var destination = new Vector3(3f, .05f, 20f);
                foreach (float savedPitch in new[] { -89f, 23f, 89f })
                {
                    camera.fieldOfView = 48f;
                    camera.transform.localRotation = Quaternion.Euler(12f, 3f, 19f);
                    controller.RestoreSavedPose(destination, 270f, savedPitch, controller.Health, controller.Stamina);
                    float expectedPitch = Mathf.Clamp(savedPitch, -82f, 82f);
                    var expectedRotation = Quaternion.Euler(expectedPitch, 270f, 0f);
                    var centerRay = camera.ScreenPointToRay(camera.pixelRect.center);
                    string pose = name + ": restore pitch " + savedPitch;
                    Check(Vector3.Distance(root.transform.position, destination) < .001f
                        && Mathf.Abs(Mathf.DeltaAngle(controller.CurrentYaw, 270f)) < .01f
                        && Same(controller.CurrentPitch, expectedPitch), pose + " restores position and bounded look angles");
                    Check(Vector3.Dot(centerRay.direction.normalized, expectedRotation * Vector3.forward) > .9999f
                        && Vector3.Dot(camera.transform.up, expectedRotation * Vector3.up) > .9999f,
                        pose + " restores aim and clears camera roll");
                    Check(Same(camera.fieldOfView, expectFov) && Same(controller.FieldOfView, expectFov)
                        && Same(controller.MouseSensitivity, expectSensitivity), pose + " preserves player look settings");
                }
                foreach (var point in new[] { Vector3.zero, new Vector3(320, 240, 0), new Vector3(639, 479, 0) })
                {
                    var ray = camera.ScreenPointToRay(point);
                    Check(Finite(ray.origin) && Finite(ray.direction) && ray.direction.sqrMagnitude > .99f, name + ": finite screen ray at " + point);
                }
                loop.Frame();
                Check(Nullable.Equals(ReadRaw(PlayerLookPreferences.FovKey), fov)
                    && Nullable.Equals(ReadRaw(PlayerLookPreferences.SensitivityKey), sensitivity),
                    name + ": spawning and restoring the pose do not rewrite look preferences");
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
            float? oldFov = ReadRaw(PlayerLookPreferences.FovKey), oldSensitivity = ReadRaw(PlayerLookPreferences.SensitivityKey);
            bool canRestore = CanRestoreFloat(PlayerLookPreferences.FovKey) && CanRestoreFloat(PlayerLookPreferences.SensitivityKey);
            Application.logMessageReceived += Log;
            try
            {
                Check(canRestore, "Look preference keys can be restored without changing their type");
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
                if (canRestore)
                {
                    SetRaw(PlayerLookPreferences.FovKey, oldFov);
                    SetRaw(PlayerLookPreferences.SensitivityKey, oldSensitivity);
                    PlayerPrefs.Save();
                }
                report.prefsRestored = !canRestore || (Nullable.Equals(ReadRaw(PlayerLookPreferences.FovKey), oldFov)
                    && Nullable.Equals(ReadRaw(PlayerLookPreferences.SensitivityKey), oldSensitivity));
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
