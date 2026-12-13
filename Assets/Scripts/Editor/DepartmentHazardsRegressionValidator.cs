#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Editor
{
    public static class DepartmentHazardsRegressionValidator
    {
        [Serializable] private sealed class Report { public string utc, status = "RUNNING", failure; public int passed, exceptions; public List<string> checks = new(), errors = new(); }
        private static Report report;
        private static ReviewPlaySession loop;
        private static Keyboard keyboard;
        private static bool holdControl;
        // EditorApplication.update uses the editor input buffer. Drive and check
        // the virtual keyboard in the player update, before the controller reads it.
        private static bool? delivered;
        private static void ApplyTestKeyboard()
        {
            if (InputState.currentUpdateType != InputUpdateType.Dynamic ||
                keyboard == null || !keyboard.added || !keyboard.enabled) return;
            keyboard.MakeCurrent();
            InputState.Change(keyboard, holdControl
                ? new KeyboardState(Key.LeftCtrl) : new KeyboardState());
            if (!GameStateManager.Instance || GameStateManager.Instance.CurrentFloor != 4 ||
                GameStateManager.Instance.CurrentScreen != GameScreen.Playing) return;
            VerifyControlDelivery(holdControl);
            delivered = holdControl;
        }

        private static async Task HoldControl(bool pressed)
        {
            delivered = null;
            holdControl = pressed;
            await Frames(15);
            Check(delivered == pressed, "Player input received Ctrl " + (pressed ? "down" : "up"));
        }

        private static Task Frames(int count) => loop.Frames(count);
        // The live line is .06 m wide. Test its full width, not just a point sampled at the doorway.
        private const float BeamHalfWidth = .03f;

        private static bool BeamMeetsTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 halfSize)
        {
            // Separating-axis test in beam space: three box normals, triangle normal and nine edge cross axes.
            bool Separated(Vector3 axis)
            {
                float radius = Mathf.Abs(axis.x) * halfSize.x + Mathf.Abs(axis.y) * halfSize.y + Mathf.Abs(axis.z) * halfSize.z;
                float p = Vector3.Dot(a, axis), q = Vector3.Dot(b, axis), r = Vector3.Dot(c, axis);
                return Mathf.Min(p, Mathf.Min(q, r)) > radius || Mathf.Max(p, Mathf.Max(q, r)) < -radius;
            }
            bool EdgeSeparates(Vector3 edge) => Separated(Vector3.Cross(edge, Vector3.right)) ||
                Separated(Vector3.Cross(edge, Vector3.up)) || Separated(Vector3.Cross(edge, Vector3.forward));
            Vector3 ab = b - a, bc = c - b;
            return !Separated(Vector3.right) && !Separated(Vector3.up) && !Separated(Vector3.forward) &&
                !Separated(Vector3.Cross(ab, bc)) && !EdgeSeparates(ab) && !EdgeSeparates(bc) && !EdgeSeparates(a - c);
        }

        private static bool BeamMeetsMesh(MeshRenderer renderer, Matrix4x4 worldToBeam, Vector3 halfSize)
        {
            // Portal ribs and closure meshes can have no collider. Their overall bounds also include open doorways.
            if (!renderer.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh) return false;
            using var snapshot = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            var data = snapshot[0];
            using var vertices = new NativeArray<Vector3>(data.vertexCount, Allocator.Temp);
            data.GetVertices(vertices);
            var meshToBeam = worldToBeam * renderer.localToWorldMatrix;
            int first = renderer.subMeshStartIndex;
            int end = renderer.isPartOfStaticBatch ? Mathf.Min(first + renderer.sharedMaterials.Length, data.subMeshCount) : data.subMeshCount;
            for (int sub = first; sub < end; sub++)
            {
                var part = data.GetSubMesh(sub);
                if (part.topology != MeshTopology.Triangles) continue;
                using var indices = new NativeArray<int>(part.indexCount, Allocator.Temp);
                data.GetIndices(indices, sub);
                for (int i = 0; i < indices.Length; i += 3)
                {
                    if (BeamMeetsTriangle(meshToBeam.MultiplyPoint3x4(vertices[indices[i]]),
                        meshToBeam.MultiplyPoint3x4(vertices[indices[i + 1]]),
                        meshToBeam.MultiplyPoint3x4(vertices[indices[i + 2]]), halfSize)) return true;
                }
            }
            return false;
        }

        private static Transform LegacyPost(Transform endpoint, Transform[] posts)
        {
            // Older baked scenes anchor each end on its beam and place the two CAD posts separately.
            return posts.FirstOrDefault(post => post.GetComponentsInChildren<MeshRenderer>()
                .Any(part => part.enabled && part.bounds.Contains(endpoint.position)));
        }

        private static string BeamObstruction(F4LaserHazard laser, Transform[] legacyPosts, MeshRenderer[] scenery)
        {
            var start = laser.BeamStart;
            var end = laser.BeamEnd;
            if (!start || !end) return "missing endpoint";
            Transform emitter, receiver, gate;
            if (start.parent == laser.transform && end.parent == laser.transform)
            {
                gate = laser.transform;
                emitter = LegacyPost(start, legacyPosts);
                receiver = LegacyPost(end, legacyPosts);
            }
            else
            {
                gate = laser.transform.parent;
                emitter = gate ? gate.Find("EmitterHousing") : null;
                receiver = gate ? gate.Find("ReceiverHousing") : null;
                if (!emitter || !receiver || start.parent != emitter || end.parent != receiver ||
                    !laser.EmitterLens || start != laser.EmitterLens.transform || !laser.ReceiverLens || end != laser.ReceiverLens.transform)
                    return "endpoints must be the lenses on this gate's emitter and receiver posts";
            }
            if (!emitter || !receiver || emitter == receiver) return "missing distinct emitter and receiver posts";
            Vector3 delta = end.position - start.position;
            if (!float.IsFinite(delta.sqrMagnitude) || delta.sqrMagnitude < .000001f ||
                Vector3.Dot(delta.normalized, gate.right) < .99999f) return "beam does not run left to right in gate space";

            var center = (start.position + end.position) * .5f;
            var rotation = Quaternion.LookRotation(delta, gate.up);
            var halfSize = new Vector3(BeamHalfWidth, BeamHalfWidth, delta.magnitude * .5f);
            bool IsBeamHardware(Transform t) => t.IsChildOf(emitter) || t.IsChildOf(receiver);
            // Overlap includes a wall containing an endpoint (a ray starting inside that wall can miss it).
            foreach (var solid in Physics.OverlapBox(center, halfSize, rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (solid.gameObject.scene == laser.gameObject.scene && !IsBeamHardware(solid.transform) &&
                    !solid.GetComponentInParent<PlayerFPSController>() && !solid.GetComponentInParent<BugFrogNPC>())
                    return "intersects collider " + solid.name;

            var bounds = new Bounds(start.position, Vector3.zero);
            bounds.Encapsulate(end.position);
            bounds.Expand(BeamHalfWidth * 2f * Mathf.Sqrt(2f));
            var worldToBeam = Matrix4x4.TRS(center, rotation, Vector3.one).inverse;
            foreach (var renderer in scenery)
                if (renderer.enabled && bounds.Intersects(renderer.bounds) && !IsBeamHardware(renderer.transform) &&
                    !renderer.GetComponentInParent<PlayerFPSController>() && !renderer.GetComponentInParent<BugFrogNPC>() &&
                    BeamMeetsMesh(renderer, worldToBeam, halfSize))
                    return "intersects visible mesh " + renderer.name;
            return null;
        }

        internal static void VerifyLaserSightlines(Scene scene, Action<bool, string> check)
        {
            var roots = scene.GetRootGameObjects();
            var lasers = roots.SelectMany(root => root.GetComponentsInChildren<F4LaserHazard>(true)).ToArray();
            var legacyPosts = roots.SelectMany(root => root.GetComponentsInChildren<Transform>())
                .Where(t => t.name == "f4_laser_emitter").ToArray();
            var scenery = roots.SelectMany(root => root.GetComponentsInChildren<MeshRenderer>()).ToArray();
            Physics.SyncTransforms();
            var failures = new List<string>();
            foreach (var laser in lasers)
            {
                var obstruction = BeamObstruction(laser, legacyPosts, scenery);
                if (obstruction != null) failures.Add(laser.name + ": " + obstruction);
            }
            check(lasers.Length > 0 && failures.Count == 0, lasers.Length == 0 ? "No authored F4 lasers found" :
                failures.Count == 0 ? $"All {lasers.Length} F4 beams have clear emitter-to-receiver sightlines" : string.Join("; ", failures));
        }

        private static async Task VerifyBeamPulse(F4LaserHazard laser, PlayerFPSController player, bool crouched)
        {
            bool sawWarning = false, sawLive = false;
            int hits = 0;
            for (int frame = 0; frame < 150; frame++)
            {
                float health = player.Health;
                await Frames(1);
                bool visible = laser.Line && laser.Line.enabled;
                // The same visible width boundary used by the standalone campaign audit.
                bool live = visible && laser.Line.startWidth >= .04f;
                if (player.IsCrouching != crouched)
                    throw new InvalidOperationException("Player stance changed during the beam probe");
                if (player.Health != health)
                {
                    if (crouched || !live || !(player.Health < health))
                        throw new InvalidOperationException("Unexpected health change outside standing live-beam contact");
                    hits++;
                }
                if (live && !sawWarning)
                    throw new InvalidOperationException("Beam became live without a visible warning");
                sawWarning |= visible && !live;
                sawLive |= live;
                if (sawLive && !visible)
                {
                    Check(hits == (crouched ? 0 : 1), crouched
                        ? "Crouched player remains unharmed through a complete high-beam pulse"
                        : "Standing in the same beam takes one hit per pulse");
                    return;
                }
            }
            throw new InvalidOperationException("Did not observe a complete warning, live beam and dark interval");
        }
        private static void VerifyControlDelivery(bool pressed)
        {
            var game = GameStateManager.Instance;
            if (!game || game.CurrentScreen != GameScreen.Playing || keyboard == null || !keyboard.enabled ||
                !ReferenceEquals(Keyboard.current, keyboard) || keyboard.leftCtrlKey.isPressed != pressed ||
                GameInput.GetKey(KeyCode.LeftControl) != pressed)
                throw new InvalidOperationException($"Ctrl input boundary: expected={pressed}, screen={game?.CurrentScreen}, " +
                    $"enabled={keyboard?.enabled}, current={ReferenceEquals(Keyboard.current, keyboard)}, " +
                    $"device={keyboard?.leftCtrlKey.isPressed}, GameInput={GameInput.GetKey(KeyCode.LeftControl)}");
        }
        private static void Check(bool value, string label) { if (!value) throw new InvalidOperationException(label); report.passed++; report.checks.Add(label); }
        private static void OnLog(string message, string stack, LogType type)
        { if (type == LogType.Exception) report.exceptions++; if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack); }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") }; keyboard = null; holdControl = false;
            var restorePreferences = DepartmentRegressionFixture.CapturePreferences();
            var oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            Application.logMessageReceived += OnLog;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Floor2_HR.unity");
                await using (loop = new ReviewPlaySession())
                {
                    await loop.Enter();
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    keyboard = InputSystem.AddDevice<Keyboard>(); InputSystem.EnableDevice(keyboard); keyboard.MakeCurrent();
                    holdControl = false;
                    InputSystem.onAfterUpdate += ApplyTestKeyboard;
                    await Frames(6);
                    Check(GameStateManager.Instance && GameStateManager.Instance.CurrentFloor == 2 &&
                        GameStateManager.Instance.CurrentScreen == GameScreen.Playing, "Frog probes run in the active HR department");
                    var nests = new[] { new Vector3(-15, 0, -4), new Vector3(15, 0, -6), new Vector3(-12, 0, 9) };
                    var frogs = new BugFrogNPC[nests.Length]; var previous = new Vector3[nests.Length];
                    for (int i = 0; i < nests.Length; i++)
                    { frogs[i] = new GameObject("RegressionDepartmentFrog").AddComponent<BugFrogNPC>(); frogs[i].Initialize(BugFrogTier.Syntax2Dollar, nests[i]); previous[i] = frogs[i].transform.position; }
                    var airborne = new bool[frogs.Length];
                    var landed = new bool[frogs.Length];
                    for (int frame = 0; frame < 220; frame++)
                    {
                        await Frames(1);
                        for (int i = 0; i < frogs.Length; i++)
                        {
                            var pos = frogs[i].transform.position; var step = pos - previous[i]; step.y = 0;
                            if (!(step.magnitude <= .7f && Mathf.Abs(pos.x - nests[i].x) <= 3.25f && Mathf.Abs(pos.z - nests[i].z) <= 3.25f))
                                throw new InvalidOperationException($"Department frog {i + 1} teleported or escaped its nest");
                            if (!(pos.y >= -.05f && pos.y <= .8f))
                                throw new InvalidOperationException($"Department frog {i + 1} left its hop height range");
                            if (pos.y > .1f) airborne[i] = true;
                            if (airborne[i] && pos.y <= .03f) landed[i] = true;
                            previous[i] = pos;
                        }
                    }
                    for (int i = 0; i < frogs.Length; i++)
                        Check(landed[i], $"Department frog {i + 1} took off and landed inside its own nest bounds");
                    SceneManager.LoadScene("Floor4_Security"); await Frames(8);
                    VerifyLaserSightlines(SceneManager.GetActiveScene(), Check);
                    var ribbons = UnityEngine.Object.FindObjectsByType<F4LaserHazard>(FindObjectsSortMode.None);
                    Check(ribbons.Length == 9 && ribbons.All(r => r.Line && r.Line.sharedMaterial &&
                        r.Line.sharedMaterial.shader.name == "HowToVibeCoder/OpticalRibbon" &&
                        r.Line.sharedMaterial.shader.isSupported && r.Line.textureMode == LineTextureMode.Stretch &&
                        r.Line.positionCount == 2), "All nine F4 ribbons use supported two-point optical rendering");
                    var p = PlayerFPSController.Instance;
                    var director = Floor4Director.Instance;
                    Check(p && director && (director.LaserMask & 1) == 0, "Security player and enabled laser bank are available");
                    p.RestoreSavedPose(new Vector3(0, .05f, 20), 180, 0, 100, 100);
                    var root = new GameObject("RegressionHighLaser"); root.SetActive(false);
                    var laser = root.AddComponent<F4LaserHazard>(); laser.Index = 0;
                    var a = new GameObject("BeamStart").transform; var b = new GameObject("BeamEnd").transform;
                    a.SetParent(root.transform); b.SetParent(root.transform); a.position = new Vector3(-2, 1.5f, 20); b.position = new Vector3(2, 1.5f, 20);
                    laser.BeamStart = a; laser.BeamEnd = b;
                    await HoldControl(true);
                    Check(p.IsCrouching && p.GetComponent<CharacterController>().height < 1.25f, "Actual Ctrl input lowers physical player capsule");
                    root.SetActive(true);
                    await VerifyBeamPulse(laser, p, true);
                    await HoldControl(false);
                    await VerifyBeamPulse(laser, p, false);
                    int oldMask = director.LaserMask;
                    director.DisableLaser(laser.Index);
                    Check(director.LaserMask == (oldMask | (1 << laser.Index)), "Only the completed laser node is disabled");
                    float health = p.Health;
                    bool stayedDark = true;
                    for (int frame = 0; frame < 130; frame++)
                    {
                        await Frames(1);
                        stayedDark &= laser.Line && !laser.Line.enabled;
                        if (p.Health != health)
                            throw new InvalidOperationException("Player took damage after disabling the beam");
                    }
                    Check(stayedDark, "Disabled beam stays dark and harmless beyond a full pulse cycle");
                }
                Check(report.errors.Count == 0 && report.exceptions == 0, "No runtime errors or exceptions"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); }
            finally
            {
                AudioListener.volume = 0f;
                InputSystem.onAfterUpdate -= ApplyTestKeyboard;
                if (keyboard != null && keyboard.added) InputSystem.RemoveDevice(keyboard);
                keyboard = null; holdControl = false;
                InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting;
                InputSystem.settings.backgroundBehavior = oldBackground;
                Application.logMessageReceived -= OnLog;
                restorePreferences();
                string logDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs")); Directory.CreateDirectory(logDir);
                File.WriteAllText(Path.Combine(logDir, "department-hazards-regression.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"[DepartmentHazardsRegression] {report.status}: {report.passed} checks, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
