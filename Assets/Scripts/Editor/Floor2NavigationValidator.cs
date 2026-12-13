#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>Physical access audit, supplementary to Floor2RegressionValidator.
    /// Every displacement uses W input through PlayerFPSController. No teleport or manual CC.Move.
    /// Employee AI is subdued in-place after Start; colliders remain enabled. This isolates navigation
    /// from combat balance. Frog AI remains live. Progress, boss and lift completion are not bypassed.</summary>
    public static class Floor2NavigationValidator
    {
        [Serializable] sealed class Stop
        {
            public string name, status = "RUNNING", detail;
            public Vector3 start, end, target;
            public int frames, replans;
            public float meters;
        }
        [Serializable] sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public string driver = "Native batch Play Mode at 20 Hz; W keyboard input through PlayerFPSController; full-height capsule routes; no player teleports or direct CC.Move.";
            public string fixture = "Employees Subdued=true after Start, in place with colliders enabled, to isolate navigation from combat. Live hopping frogs. No quest/boss completion fixture.";
            public int passed, exceptions, frames, replans;
            public float meters;
            public bool kitchenVisualsVerified;
            public List<Stop> stops = new();
            public List<string> errors = new();
            public List<string> replanReasons = new();
        }
        const float Cell = .4f;
        const float GridMargin = .07f;
        const float WalkingMargin = .02f;
        static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new(1,1), new(1,-1), new(-1,1), new(-1,-1) };
        static readonly FieldInfo Pitch = typeof(PlayerFPSController).GetField("_pitch", BindingFlags.NonPublic | BindingFlags.Instance);
        static Report report;
        static ReviewPlaySession loop;
        static Keyboard keyboard;
        static Mouse mouse;
        static PlayerFPSController P => PlayerFPSController.Instance;
        static GameStateManager G => GameStateManager.Instance;
        static Floor2Director D => Floor2Director.Instance;
        static T[] All<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        static Floor2InteractableStation Station(Floor2StationKind kind) => All<Floor2InteractableStation>().First(s => s.Kind == kind);
        static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/floor2-navigation.json"));
        static void Save() { Directory.CreateDirectory(Path.GetDirectoryName(Output)); File.WriteAllText(Output, JsonUtility.ToJson(report, true)); }
        static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack);
        }
        static async Task Frame(params Key[] keys)
        {
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState());
            Vector3 before = P ? P.transform.position : Vector3.zero;
            await loop.Frames(1); report.frames++;
            if (P)
            {
                Vector3 delta = P.transform.position - before; delta.y = 0;
                report.meters += delta.magnitude;
                Assert(delta.magnitude < .40f, "Unexpected displacement/teleport: " + delta);
                Assert(P.transform.position.y > -.25f && P.transform.position.y < .45f, "Lost floor contact: " + P.transform.position);
            }
            Assert(report.errors.Count == 0, report.errors.FirstOrDefault());
        }
        static void Aim(Vector3 focus)
        {
            Vector3 delta = focus - P.PlayerCamera.transform.position;
            if (new Vector2(delta.x, delta.z).sqrMagnitude > .0001f) P.transform.rotation = Quaternion.LookRotation(new Vector3(delta.x, 0, delta.z));
            float pitch = -Mathf.Atan2(delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg;
            Pitch.SetValue(P, pitch);
            P.CameraPivot.localRotation = Quaternion.Euler(pitch, 0, 0);
            P.PlayerCamera.transform.localRotation = Quaternion.identity;
        }
        static Vector2Int Grid(Vector3 p) => new(Mathf.RoundToInt(p.x / Cell), Mathf.RoundToInt(p.z / Cell));
        static Vector3 World(Vector2Int p) => new(p.x * Cell, .05f, p.y * Cell);
        static bool Own(Collider c) => c.transform.IsChildOf(P.transform);
        static void Capsule(Vector3 foot, float margin, out Vector3 lower, out Vector3 upper, out float radius)
        {
            var cc = P.GetComponent<CharacterController>();
            radius = cc.radius + margin;
            lower = foot + Vector3.up * (radius + .025f);
            upper = foot + Vector3.up * (P.StandHeight - radius);
        }
        static bool HasSupport(Vector3 foot)
        {
            // F2 is a single flat level. A trigger, shaft or steep side face is not a walking surface.
            return Physics.RaycastAll(foot + Vector3.up * .15f, Vector3.down, .30f, ~0, QueryTriggerInteraction.Ignore)
                .Any(hit => !Own(hit.collider) && hit.normal.y > .7f);
        }
        static bool Clear(Vector3 foot, float margin)
        {
            Capsule(foot, margin, out var a, out var b, out float radius);
            return !Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))
                && HasSupport(foot);
        }
        static bool Edge(Vector3 from, Vector3 to, bool actualStep = false)
        {
            // CapsuleCast misses existing overlaps. Planned nodes were checked and cached;
            // execution must recheck both ends because actors may have moved since planning.
            float margin = actualStep ? WalkingMargin : GridMargin;
            if (actualStep && (!Clear(from, margin) || !Clear(to, margin))) return false;
            if (!HasSupport((from + to) * .5f)) return false;
            Capsule(from, margin, out var a, out var b, out float radius);
            Vector3 delta = to - from;
            return !Physics.CapsuleCastAll(a, b, radius, delta.normalized, delta.magnitude, ~0,
                QueryTriggerInteraction.Ignore).Any(h => !Own(h.collider));
        }
        static bool VisibleFrom(Vector3 foot, Component target, Collider[] parts, float reach, out Vector3 focus)
        {
            foreach (var part in parts)
                if (part && part.enabled && VisiblePart(foot, target, part.bounds, reach, out focus)) return true;
            focus = target.transform.position;
            return false;
        }
        static bool VisiblePart(Vector3 foot, Component target, Bounds bounds, float reach, out Vector3 focus)
        {
            var top = bounds.center; top.y = bounds.max.y - Mathf.Min(.06f, bounds.extents.y * .2f);
            // Desk interactions intentionally expose the upper part of a trigger above real furniture.
            // A center-only ray would incorrectly call these inaccessible through the tabletop.
            foreach (var point in new[] { bounds.center, top, top + Vector3.right * bounds.extents.x * .65f,
                top + Vector3.left * bounds.extents.x * .65f, top + Vector3.forward * bounds.extents.z * .65f,
                top + Vector3.back * bounds.extents.z * .65f })
            {
                Vector3 delta = point - (foot + Vector3.up * P.StandEyeY);
                if (delta.sqrMagnitude < reach * reach && delta.sqrMagnitude > .5f &&
                    P.WorldRay(new Ray(foot + Vector3.up * P.StandEyeY, delta.normalized), reach + .1f, out var hit) &&
                    hit.transform.IsChildOf(target.transform)) { focus = point; return true; }
            }
            focus = bounds.center; return false;
        }
        static List<Vector3> Plan(Func<Vector3, bool> goal)
        {
            Physics.SyncTransforms();
            if (!Clear(P.transform.position, WalkingMargin))
                throw new RouteChanged("Start lacks standing clearance or support at " + P.transform.position + "; nearby=" + Nearby());
            Vector2Int start = Grid(P.transform.position);
            var parent = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var passable = new Dictionary<Vector2Int, bool>();
            var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var here = queue.Dequeue(); Vector3 point = here == start ? P.transform.position : World(here);
                if (goal(point))
                {
                    var path = new List<Vector3>();
                    while (here != start) { path.Add(World(here)); here = parent[here]; }
                    path.Reverse(); return path;
                }
                foreach (var direction in Directions)
                {
                    var next = here + direction;
                    if (Mathf.Abs(next.x * Cell) > 25.3f || Mathf.Abs(next.y * Cell) > 23.3f || parent.ContainsKey(next)) continue;
                    if (!passable.TryGetValue(next, out bool clear)) passable[next] = clear = Clear(World(next), GridMargin);
                    if (!clear || !Edge(point, World(next), here == start)) continue;
                    parent[next] = here; queue.Enqueue(next);
                }
            }
            throw new RouteChanged("No walkable route from " + P.transform.position + "; reachable grid cells=" + parent.Count);
        }
        sealed class RouteChanged : Exception { public RouteChanged(string message) : base(message) { } }
        static string Nearby() => string.Join(", ", Physics.OverlapSphere(P.transform.position + Vector3.up, 1.1f, ~0,
            QueryTriggerInteraction.Ignore).Where(c => !Own(c)).Select(c => c.name));
        static async Task Navigate(Func<Vector3, bool> goal)
        {
            const int MaxPlans = 10;
            string reason = "";
            for (int attempt = 0; attempt < MaxPlans; attempt++)
            {
                try { await Follow(Plan(goal)); return; }
                catch (RouteChanged changed)
                {
                    reason = changed.Message; report.replans++;
                    report.replanReasons.Add("attempt=" + (attempt + 1) + " at=" + P.transform.position + "; " + reason);
                    Save();
                    // Idle input lets a moving frog finish its hop; no collider is disabled or moved.
                    for (int frame = 0; frame < 8; frame++) await Frame();
                }
            }
            throw new InvalidOperationException("Navigation exhausted " + MaxPlans + " bounded plans: " + reason);
        }
        static async Task Follow(List<Vector3> path)
        {
            foreach (var waypoint in path)
            {
                int stalled = 0;
                for (int attempt = 0; attempt < 30; attempt++)
                {
                    Vector3 delta = waypoint - P.transform.position; delta.y = 0;
                    if (delta.magnitude < .13f) break;
                    Assert(G.CurrentScreen == GameScreen.Playing, "Navigation interrupted by " + G.CurrentScreen);
                    Physics.SyncTransforms();
                    if (!Edge(P.transform.position, waypoint, true))
                        throw new RouteChanged("Execution edge changed toward " + waypoint + "; nearby=" + Nearby());
                    Aim(P.PlayerCamera.transform.position + delta);
                    Vector3 before = P.transform.position;
                    await Frame(Key.W);
                    Vector3 step = P.transform.position - before; step.y = 0;
                    stalled = step.magnitude < .015f ? stalled + 1 : 0;
                    if (stalled > 8) throw new RouteChanged("Walking stuck toward " + waypoint + "; nearby=" + Nearby());
                }
                if (Vector2.Distance(new Vector2(waypoint.x, waypoint.z), new Vector2(P.transform.position.x, P.transform.position.z)) >= .16f)
                    throw new RouteChanged("Failed waypoint " + waypoint + " actual=" + P.transform.position + "; nearby=" + Nearby());
            }
            await Frame();
            Physics.SyncTransforms();
            if (!Clear(P.transform.position, WalkingMargin))
                throw new RouteChanged("Arrival lacks standing clearance or support at " + P.transform.position + "; nearby=" + Nearby());
        }
        static async Task Record(string name, Vector3 target, Func<Task> action)
        {
            var stop = new Stop { name = name, start = P.transform.position, target = target };
            report.stops.Add(stop); int begin = report.frames, replans = report.replans; float meters = report.meters; Save();
            try { await action(); stop.status = "PASS"; report.passed++; }
            catch (Exception ex) { stop.status = "FAIL"; stop.detail = ex.Message; throw; }
            finally { stop.end = P.transform.position; stop.frames = report.frames - begin; stop.meters = report.meters - meters; stop.replans = report.replans - replans; Save(); }
        }
        static async Task Point(string name, Vector3 point, float reach = .23f)
        {
            await Record(name, point, async () =>
            {
                await Navigate(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(point.x, point.z)) < reach);
                Assert(Vector2.Distance(new Vector2(P.transform.position.x, P.transform.position.z), new Vector2(point.x, point.z)) < reach + .15f, "Room interior not reached");
            });
        }
        static async Task Visit(Component target, string name, bool pressE = true)
        {
            await Record(name, target.transform.position, async () =>
            {
                var parts = target.GetComponentsInChildren<Collider>();
                Assert(parts.Length > 0, "No physical target for " + name);
                bool selected = false;
                for (int attempt = 0; attempt < 8 && target; attempt++)
                {
                    await Navigate(p => VisibleFrom(p, target, parts, 2.8f, out _));
                    Vector3 focus = default;
                    for (int frame = 0; frame < 3; frame++) { VisibleFrom(P.transform.position, target, parts, 3.2f, out focus); Aim(focus); await Frame(); }
                    if (!ReferenceEquals(P.CurrentInteractable, target)) continue;
                    selected = true;
                    if (pressE) { VisibleFrom(P.transform.position, target, parts, 3.2f, out focus); Aim(focus); await Frame(Key.E); await Frame(); }
                    break;
                }
                Assert(selected, "Cannot select interactable from reachable floor: " + name);
            });
        }
        static void CheckKitchenVisuals()
        {
            const string kitchenPath = "/Floor2_ArchitecturalOverhaul/Zone_01_KitchenCoffeePoint/F2_KitchenVisuals";
            var kitchen = GameObject.Find(kitchenPath);
            Assert(kitchen, "Missing or inactive kitchen visual pass: " + kitchenPath);
            ArchOverhaulQA.RequireVisibleMesh(kitchen.transform, "Island microwave/Steel body, chamber and controls");
            ArchOverhaulQA.RequireVisibleMesh(kitchen.transform, "Island microwave/Smoked door window");

            void CheckPanels(string run, int count)
            {
                for (int door = 1; door <= count; door++)
                    ArchOverhaulQA.RequireVisibleMesh(kitchen.transform, $"{run} shaker doors/Door {door}");
            }
            CheckPanels("Upper", 10);
            CheckPanels("North", 10);
            CheckPanels("East", 9);
            report.kitchenVisualsVerified = true;
        }
        static async Task CampaignRoute()
        {
            Assert(D && G.CurrentFloor == 2, "Floor 2 director missing");
            Assert(Vector3.Distance(P.transform.position, D.EntryPosition) < .6f, "Start is not the entrance");
            foreach (var employee in All<Floor2Employee>()) employee.Subdued = true;
            await Visit(Station(Floor2StationKind.Briefing), "Spawn -> Alice briefing");
            Assert(D.Briefed, "Physical E input failed to start briefing");
            // Approach from the public aisle facing Alice, not the end of the rotated desk.
            await Point("Inside reception", TaxelleIntake.Pivot + new Vector3(1.6f, .05f, 0));
            await Visit(Station(Floor2StationKind.Intake), "Reception -> onboarding intake");
            // Prove all three authored nests are reachable, including the interview room doorway.
            await Point("Reception frog nest approach", new Vector3(-10, .05f, 9), 1.3f);
            await Point("Archive frog nest approach", new Vector3(-15, .05f, -1), 1.3f);
            await Visit(Station(Floor2StationKind.Archive), "Archive approach and interaction ray");
            await Visit(Station(Floor2StationKind.Foosball), "Archive -> lounge foosball");
            // The champion's preserved capsule occupies (13,8); prove floor access beside it.
            await Point("Inside lounge", new Vector3(14.4f, .05f, 8.4f));
            await Visit(Station(Floor2StationKind.Blanket), "Lounge -> blanket");
            await Visit(Station(Floor2StationKind.Microwave), "Lounge -> microwave");
            var food = All<Floor2InteractableStation>().Single(s => s.Kind == Floor2StationKind.FoodBait);
            Assert(food.name == "HalfOpenPizzaBox" && food.StationId == "food" &&
                food.TryGetComponent<Rigidbody>(out var box) && !box.isKinematic &&
                food.GetComponentsInChildren<Collider>().Count(c => !c.isTrigger && c.attachedRigidbody == box) == 2,
                "Food must be on the physical box, not a second station");
            G.BaitStock = 0;
            await Visit(food, "Kitchen -> renewable bait");
            Assert(G.BaitStock == 3, "Physical E input on the pizza box did not refill bait");
            await Visit(Station(Floor2StationKind.Coffee), "Kitchen -> matcha refill");
            await Point("Interview frog nest approach", new Vector3(11, .05f, -4), 1.3f);
            await Point("Inside interview room", new Vector3(13, .05f, -4.4f));
            await Visit(Station(Floor2StationKind.Interview), "Interview terminal");
            await Visit(All<Floor2InteractableStation>().First(s => s.StationId == "interview_light"), "Interview -> ring light", false);
            await Visit(Station(Floor2StationKind.BossStart), "Interview -> retrospective console");
            Assert(!D.Boss.Active, "Incomplete objectives unexpectedly started boss");
            await Point("Pitch arena north opening", new Vector3(0, .05f, -10));
            await Point("Inside pitch arena", new Vector3(0, .05f, -16));
            await Visit(Station(Floor2StationKind.VerdictContain), "Arena -> left verdict desk", false);
            await Visit(Station(Floor2StationKind.VerdictRelease), "Arena -> right verdict desk", false);
            await Point("Pitch arena south opening", new Vector3(0, .05f, -21));
            await Visit(Station(Floor2StationKind.Exit), "Verdict desks -> exit lift", false);
            await Point("Inside exit lift approach", new Vector3(0, .05f, -22));
            // A reverse leg detects one-way traps hidden by the outward route.
            await Visit(Station(Floor2StationKind.Briefing), "Lift -> Alice reverse route", false);
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var backups = new Dictionary<string, byte[]>();
            foreach (string p in new[] { save, save + ".bak", save + ".tmp" }) backups[p] = File.Exists(p) ? File.ReadAllBytes(p) : null;
            var oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            Application.logMessageReceived += Log;
            try
            {
                EditorSceneManager.OpenScene(Floor2SceneBuilder.ScenePath);
                CheckKitchenVisuals();
                await using (loop = new ReviewPlaySession())
                {
                    UnityEngine.Random.InitState(20261130); await loop.Enter();
                    InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                    InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                    keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
                    InputSystem.EnableDevice(keyboard); keyboard.MakeCurrent(); InputSystem.EnableDevice(mouse); mouse.MakeCurrent();
                    // Enter can advance Start before first Frame. Exclude only the initial automatic spawn from distance checks.
                    await loop.Frames(6);
                    await CampaignRoute();
                }
                Assert(report.errors.Count == 0 && report.exceptions == 0, "Runtime errors during walking or leaving Play Mode"); report.status = "PASS";
            }
            catch (Exception ex) { report.status = "FAIL"; report.failure = ex.ToString(); Debug.LogWarning(report.failure); }
            finally
            {
                AudioListener.volume = 0f;
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                if (mouse != null) InputSystem.RemoveDevice(mouse);
                InputSystem.settings.editorInputBehaviorInPlayMode = oldRouting; InputSystem.settings.backgroundBehavior = oldBackground;
                Application.logMessageReceived -= Log;
                foreach (var item in backups) { if (item.Value != null) File.WriteAllBytes(item.Key, item.Value); else if (File.Exists(item.Key)) File.Delete(item.Key); }
                Save(); Debug.Log($"[Floor2Navigation] {report.status}: {report.passed} stops, {report.meters:F1} m walked, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
