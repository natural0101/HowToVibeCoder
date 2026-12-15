#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object = UnityEngine.Object;

namespace HowToVibeCoder.Editor
{
    /// <summary>F3/F4 access audit through actual W/E input. No teleport or manual CC.Move.
    /// Damage/drift components are disabled in-place only for this navigation fixture; geometry,
    /// colliders, controllers, objective gates and live frogs remain intact. F4 stairs use W only.</summary>
    public static class UpperFloorsNavigationValidator
    {
        [Serializable] sealed class Stop
        {
            public int floor;
            public string name, status = "RUNNING", detail;
            public Vector3 start, end, target;
            public int frames, replans;
            public float meters;
        }
        [Serializable] sealed class Report
        {
            public string utc, status = "RUNNING", failure;
            public string driver = "Native batch Play Mode at 20 Hz; W keyboard input through PlayerFPSController; full-height capsule routes; no player teleports or direct CC.Move.";
            public string fixture = "Floor3Hazard and F4LaserHazard behaviours disabled; colliders remain intact. Live frogs; objective gates intact. No boss activation or progression fixture. Stair and gallery traversal in both directions uses W only.";
            public bool prefsRestored, savesRestored;
            public int passed, exceptions, frames, replans;
            public float meters;
            public List<Stop> stops = new();
            public List<string> errors = new();
            public List<string> replanReasons = new();
        }
        const float Cell = .4f;
        static readonly Vector2Int[] Directions = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down,
            new(1,1), new(1,-1), new(-1,1), new(-1,-1) };
        static readonly FieldInfo Pitch = typeof(PlayerFPSController).GetField("_pitch", BindingFlags.NonPublic | BindingFlags.Instance);
        static Report report;
        static BatchPlayModeLoop loop;
        static Keyboard keyboard;
        static Mouse mouse;
        static PlayerFPSController P => PlayerFPSController.Instance;
        static GameStateManager G => GameStateManager.Instance;
        static int floor;
        static float levelY = .05f;
        static T[] All<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None);
        static Floor3Station S3(Floor3StationKind kind, int index = 0) => All<Floor3Station>().First(s => s.Kind == kind && s.Index == index);
        static Floor4Station S4(Floor4StationKind kind, int index = 0) => All<Floor4Station>().First(s => s.Kind == kind && s.Index == index);
        static string Output => Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/upper-floors-navigation.json"));
        static void Save() { Directory.CreateDirectory(Path.GetDirectoryName(Output)); File.WriteAllText(Output, JsonUtility.ToJson(report, true)); }
        static void Assert(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
        static void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Exception) report.exceptions++;
            if (type == LogType.Exception || type == LogType.Error || type == LogType.Assert) report.errors.Add(message + "\n" + stack);
        }
        static void TickSilently()
        {
            AudioListener.volume = 0f;
            DepartmentRegressionFixture.Frame(loop);
        }
        static void Frame(params Key[] keys)
        {
            if (keyboard != null) InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
            if (mouse != null) InputSystem.QueueStateEvent(mouse, new MouseState());
            Vector3 before = P ? P.transform.position : Vector3.zero;
            TickSilently(); report.frames++;
            if (P)
            {
                Vector3 delta = P.transform.position - before; delta.y = 0;
                report.meters += delta.magnitude;
                Assert(delta.magnitude < .40f, "Unexpected displacement/teleport: " + delta);
                Assert(P.transform.position.y > -.25f && P.transform.position.y < 3.65f, "Lost floor contact: " + P.transform.position);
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
        static Vector3 World(Vector2Int p) => new(p.x * Cell, levelY, p.y * Cell);
        static bool Own(Collider c) => c.transform.IsChildOf(P.transform);
        static void Capsule(Vector3 foot, out Vector3 lower, out Vector3 upper, out float radius)
        {
            var cc = P.GetComponent<CharacterController>();
            radius = cc.radius + .07f;
            lower = foot + Vector3.up * (radius + .025f);
            upper = foot + Vector3.up * (P.StandHeight - radius);
        }
        static bool Clear(Vector3 foot)
        {
            Capsule(foot, out var a, out var b, out float radius);
            if (Physics.OverlapCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore).Any(c => !Own(c))) return false;
            // Route nodes require a real contact surface; no path through a shaft or beyond a deck edge.
            return Physics.RaycastAll(foot + Vector3.up * .15f, Vector3.down, .35f, ~0, QueryTriggerInteraction.Ignore)
                .Any(h => !Own(h.collider) && h.normal.y > .7f && Mathf.Abs(h.point.y - (levelY - .05f)) < .13f);
        }
        static bool Edge(Vector3 from, Vector3 to, bool actualStep = false)
        {
            Capsule(from, out var a, out var b, out float radius);
            if (actualStep)
            {
                // The grid has 7 cm clearance. Check actual movement with the real capsule
                // plus 2 cm, so rounding tolerance cannot cut a corner between grid segments.
                var cc = P.GetComponent<CharacterController>(); radius = cc.radius + .02f;
                a = from + Vector3.up * (radius + .025f); b = from + Vector3.up * (P.StandHeight - radius);
            }
            Vector3 delta = to - from; delta.y = 0;
            return !Physics.CapsuleCastAll(a, b, radius, delta.normalized, delta.magnitude, ~0,
                QueryTriggerInteraction.Ignore).Any(h => !Own(h.collider));
        }
        static bool VisibleFrom(Vector3 foot, Component target, float reach, out Vector3 focus)
        {
            var bounds = (target.GetComponent<Collider>() ?? target.GetComponentInChildren<Collider>()).bounds;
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
        static List<Vector3> Plan(Func<Vector3, bool> goal, Vector3? terminalPoint = null)
        {
            Physics.SyncTransforms();
            Vector2Int start = Grid(P.transform.position);
            var parent = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var passable = new Dictionary<Vector2Int, bool>();
            var queue = new Queue<Vector2Int>(); queue.Enqueue(start);
            while (queue.Count > 0)
            {
                var here = queue.Dequeue(); Vector3 point = here == start ? P.transform.position : World(here);
                bool reached = goal(point);
                // A fixed destination may lie between grid nodes. Keep the requested reach,
                // and append a real capsule-checked segment to it instead of widening tolerance.
                bool terminalEdge = !reached && terminalPoint.HasValue &&
                    Vector2.Distance(new Vector2(point.x, point.z),
                        new Vector2(terminalPoint.Value.x, terminalPoint.Value.z)) <= Cell * 1.414214f &&
                    Clear(terminalPoint.Value) && Edge(point, terminalPoint.Value);
                if (reached || terminalEdge)
                {
                    var path = new List<Vector3>();
                    while (here != start) { path.Add(World(here)); here = parent[here]; }
                    path.Reverse();
                    if (terminalEdge) path.Add(terminalPoint.Value);
                    return path;
                }
                foreach (var direction in Directions)
                {
                    var next = here + direction;
                    if (Mathf.Abs(next.x * Cell) > 25.3f || Mathf.Abs(next.y * Cell) > 23.3f || parent.ContainsKey(next)) continue;
                    if (!passable.TryGetValue(next, out bool clear)) passable[next] = clear = Clear(World(next));
                    if (!clear || !Edge(point, World(next))) continue;
                    parent[next] = here; queue.Enqueue(next);
                }
            }
            throw new RouteChanged("No walkable route from " + P.transform.position + "; reachable grid cells=" + parent.Count);
        }
        sealed class RouteChanged : Exception { public RouteChanged(string message) : base(message) { } }
        static string Nearby() => string.Join(", ", Physics.OverlapSphere(P.transform.position + Vector3.up, 1.1f, ~0,
            QueryTriggerInteraction.Ignore).Where(c => !Own(c)).Select(c => c.name));
        static void Navigate(Func<Vector3, bool> goal, Vector3? terminalPoint = null)
        {
            const int MaxPlans = 10;
            string reason = "";
            for (int attempt = 0; attempt < MaxPlans; attempt++)
            {
                try { Follow(Plan(goal, terminalPoint)); return; }
                catch (RouteChanged changed)
                {
                    reason = changed.Message; report.replans++;
                    report.replanReasons.Add("attempt=" + (attempt + 1) + " at=" + P.transform.position + "; " + reason);
                    Save();
                    // Idle input lets a moving frog finish its hop; no collider is disabled or moved.
                    for (int frame = 0; frame < 8; frame++) Frame();
                }
            }
            throw new InvalidOperationException("Navigation exhausted " + MaxPlans + " bounded plans: " + reason);
        }
        static void Follow(List<Vector3> path)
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
                    Frame(Key.W);
                    Vector3 step = P.transform.position - before; step.y = 0;
                    stalled = step.magnitude < .015f ? stalled + 1 : 0;
                    if (stalled > 8) throw new RouteChanged("Walking stuck toward " + waypoint + "; nearby=" + Nearby());
                }
                if (Vector2.Distance(new Vector2(waypoint.x, waypoint.z), new Vector2(P.transform.position.x, P.transform.position.z)) >= .16f)
                    throw new RouteChanged("Failed waypoint " + waypoint + " actual=" + P.transform.position + "; nearby=" + Nearby());
            }
            Frame();
        }
        static void Record(string name, Vector3 target, Action action)
        {
            var stop = new Stop { floor = floor, name = name, start = P.transform.position, target = target };
            report.stops.Add(stop); int begin = report.frames, replans = report.replans; float meters = report.meters; Save();
            try { action(); stop.status = "PASS"; report.passed++; }
            catch (Exception ex) { stop.status = "FAIL"; stop.detail = ex.Message; throw; }
            finally { stop.end = P.transform.position; stop.frames = report.frames - begin; stop.meters = report.meters - meters; stop.replans = report.replans - replans; Save(); }
        }
        static void Point(string name, Vector3 point, float reach = .23f)
        {
            Record(name, point, () =>
            {
                Navigate(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(point.x, point.z)) < reach, point);
                Assert(Vector2.Distance(new Vector2(P.transform.position.x, P.transform.position.z), new Vector2(point.x, point.z)) < reach + .15f, "Room interior not reached");
                Assert(Mathf.Abs(P.transform.position.y - point.y) < .22f && P.IsGrounded,
                    "Reached the map coordinate but not its walkable level: " + P.transform.position);
            });
        }
        static void Doorway(string name, Vector3 center)
        {
            // These openings face along X. Check both approaches as well as the
            // threshold: a cast alone does not report a collider overlapping its origin.
            Vector3 from = center - Vector3.right * .75f;
            Vector3 to = center + Vector3.right * .75f;
            Record(name, center, () =>
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    Physics.SyncTransforms();
                    if (Clear(from) && Clear(center) && Clear(to) && Edge(from, to)) return;
                    // A live frog may briefly occupy an otherwise open threshold.
                    if (attempt < 9)
                        for (int i = 0; i < 8; i++) Frame();
                }
                throw new InvalidOperationException(name + ": standing passage blocked or unsupported at " + center);
            });
        }
        static void Visit(Component target, string name, bool pressE = true)
        {
            Record(name, target.transform.position, () =>
            {
                bool selected = false;
                for (int attempt = 0; attempt < 8 && target; attempt++)
                {
                    Navigate(p => VisibleFrom(p, target, 2.8f, out _));
                    Vector3 focus = default;
                    for (int frame = 0; frame < 3; frame++) { VisibleFrom(P.transform.position, target, 3.2f, out focus); Aim(focus); Frame(); }
                    if (!ReferenceEquals(P.CurrentInteractable, target)) continue;
                    selected = true;
                    if (pressE) { VisibleFrom(P.transform.position, target, 3.2f, out focus); Aim(focus); Frame(Key.E); Frame(); }
                    break;
                }
                Assert(selected, "Cannot select interactable from reachable floor: " + name);
            });
        }
        static void Stairs(int side, bool ascending)
        {
            float startZ = ascending ? -8.3f : -14.6f;
            float endZ = ascending ? -14.6f : -8.3f;
            Vector3 end = new(side * 11, ascending ? 3.25f : .05f, endZ);
            Record((side < 0 ? "West" : "East") + (ascending ? " staircase ascent" : " staircase descent"), end, () =>
            {
                Assert(Mathf.Abs(P.transform.position.x - side * 11) < .35f && Mathf.Abs(P.transform.position.z - startZ) < .4f,
                    "Not at stair approach: " + P.transform.position);
                int stalled = 0;
                for (int i = 0; i < 180; i++)
                {
                    Vector3 delta = end - P.transform.position; delta.y = 0;
                    if (delta.magnitude < .10f) break;
                    Aim(P.PlayerCamera.transform.position + delta);
                    Vector3 before = P.transform.position; Frame(Key.W);
                    Vector3 step = P.transform.position - before; step.y = 0;
                    stalled = step.magnitude < .015f ? stalled + 1 : 0;
                    Assert(stalled < 12, "Stair tread blocks walking at " + P.transform.position + " toward " + end);
                }
                for (int i = 0; i < 12; i++) Frame();
                Assert(Vector2.Distance(new Vector2(end.x,end.z), new Vector2(P.transform.position.x,P.transform.position.z)) < .20f,
                    "Stair horizontal endpoint not reached");
                Assert(Mathf.Abs(P.transform.position.y - end.y) < .22f, "Stair failed to change level: " + P.transform.position);
                Assert(P.IsGrounded, "Stair endpoint is not grounded");
            });
            levelY = ascending ? 3.25f : .05f;
        }
        static void VisitFarmPower(Floor3Director d)
        {
            if (Array.Exists(Environment.GetCommandLineArgs(), flag =>
                string.Equals(flag, "-storyClassicPower", StringComparison.OrdinalIgnoreCase)))
            {
                Visit(S3(Floor3StationKind.PowerPanel), "F3 power cabinet");
                return;
            }

            Point("F3 power cabinet face", new Vector3(5, levelY, 6), .28f);
            var keys = All<BatchControl>().OrderBy(k => k.Index).ToArray();
            Assert(keys.Length == 4 && keys.All(k => k.CanInteract()), "F3 missing one of four panel triggers");
            var slips = Enumerable.Range(0, 3).Select(d.ReadBuildSlip).ToArray();
            Assert(slips.All(n => n > 0) && slips.Sum() % 2 == 0, "F3 invalid pair sums");
            int cash = G.Cash;
            Record("F3 read build slips", keys[0].transform.position, () =>
            {
                Frame(Key.N);
                Frame(Key.N);
                Assert(GameObject.Find("BatchDesk") && P.CurrentInteractable == null, "F3 N does not cover interaction");
                Frame();
                Frame();
                Assert(!GameObject.Find("BatchDesk"), "F3 slips stuck on screen");
            });
            for (int i = 0; i < 3; i++)
                Visit(keys[i], "F3 insert fuse " + (char)('A' + i));
            Visit(keys[3], "F3 reject zero code");
            Assert(!d.PowerOnline && G.Cash == cash, "F3 powered with wrong code");
            for (int i = 0; i < 3; i++)
            {
                int digit = slips.Sum() / 2 - slips[(i + 1) % 3];
                Assert(digit >= 0 && digit < 6, "F3 unreadable digit");
                for (int j = 0; j < digit; j++)
                    Visit(keys[i], "F3 turn " + (char)('A' + i) + " to " + (j + 1));
            }
            Assert(!d.PowerOnline && G.Cash == cash, "F3 implicit confirmation");
            Visit(keys[3], "F3 confirm PIN at power cabinet");
            Assert(G.Cash > cash, "F3 missing power credit");
        }
        static void Route3()
        {
            var d = Floor3Director.Instance;
            Assert(d && G.CurrentFloor == 3, "Floor 3 missing");
            Assert(Vector3.Distance(P.transform.position, d.RespawnPosition) < .6f, "F3 did not start at entrance");
            foreach (var h in All<Floor3Hazard>()) h.enabled = false;
            Doorway("F3 GPU cage west doorway", new Vector3(9,levelY,5));
            Visit(S3(Floor3StationKind.Briefing), "F3 entrance -> Kristina");
            Assert(d.Briefed, "F3 physical briefing input not accepted");
            Visit(S3(Floor3StationKind.ExchangeFeed), "F3 exchange terminal");
            Assert(!d.FeedOnline, "F3 exchange synchronized without power and cooling");
            Point("F3 trading aisle frog approach", new Vector3(-12,.05f,8),1.3f);
            Visit(S3(Floor3StationKind.GpuFuse,0), "F3 trading-side fuse");
            Point("F3 enter GPU cage", new Vector3(12,.05f,2),1.1f);
            Visit(S3(Floor3StationKind.GpuFuse,1), "F3 GPU cage fuse");
            Visit(S3(Floor3StationKind.GpuFuse,2), "F3 service-side fuse");
            Assert(d.FuseMask == 7, "Not all three fuses collected using E");
            Visit(S3(Floor3StationKind.ToolSupply), "F3 soldering supply desk");
            Visit(S3(Floor3StationKind.Coffee), "F3 coffee desk");
            VisitFarmPower(d);
            Assert(d.PowerOnline, "Power cabinet physical input failed");
            int expectedCooling = 0;
            foreach (int index in new[] { 1, 2, 0 }) // The sequence printed at the power panel: II, III, I.
            {
                Visit(S3(Floor3StationKind.CryoValve, index), "F3 cryo valve " + (index + 1));
                expectedCooling |= 1 << index;
                Assert(d.CoolingMask == expectedCooling, "F3 cooling sequence rejected at valve " + (index + 1));
            }
            Visit(S3(Floor3StationKind.ExchangeFeed), "F3 confirm synchronized quotes");
            Assert(d.FeedOnline && d.ReadyForBoss, "F3 physical route did not unlock the farm");
            Visit(S3(Floor3StationKind.BossStart), "F3 farm-start console", false);
            Assert(!d.Boss.Active, "F3 boss unexpectedly activated");
            Visit(S3(Floor3StationKind.SettlementFixed), "F3 fixed settlement lectern", false);
            Visit(S3(Floor3StationKind.SettlementMarket), "F3 market settlement lectern", false);
            Visit(S3(Floor3StationKind.Exit), "F3 exit lift", false);
            Point("F3 inside exit approach", new Vector3(0,.05f,-22));
            Visit(S3(Floor3StationKind.Briefing), "F3 exit -> Kristina reverse route", false);
        }
        internal static void VerifyFrogNestKioskClearance(Floor4Director director, Action<bool, string> check)
        {
            var nestField = typeof(Floor4Director).GetField("FrogNests", BindingFlags.Static | BindingFlags.NonPublic);
            var nests = nestField?.GetValue(null) as Vector3[];
            Assert(nests != null && nests.Length > 0, "F4 director has no frog nests to validate");

            const string readerName = "f4_biometric_reader";
            var readers = director.gameObject.scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
                // The imported mesh can repeat its prefab root's name.
                .Where(t => t.name == readerName && (!t.parent || t.parent.name != readerName)).ToArray();
            Assert(readers.Length > 0, "F4 has no biometric kiosks to validate");
            Physics.SyncTransforms();
            // BugFrogNPC clamps each axis independently; its spherical body extends past the square.
            const float roamHalfWidth = 3.2f, bodyRadius = .36f;
            float minimumGap = float.PositiveInfinity;
            int closestNest = 0;
            Transform closestReader = null;
            foreach (var reader in readers)
            {
                var box = reader.GetComponent<BoxCollider>();
                Assert(box && box.enabled && !box.isTrigger && box.gameObject.activeInHierarchy,
                    $"F4 biometric kiosk at {reader.position} has no active solid footprint");
                var footprint = box.bounds;
                for (int i = 0; i < nests.Length; i++)
                {
                    var nest = nests[i];
                    float dx = Mathf.Max(0f, Mathf.Abs(nest.x - footprint.center.x) - footprint.extents.x - roamHalfWidth);
                    float dz = Mathf.Max(0f, Mathf.Abs(nest.z - footprint.center.z) - footprint.extents.z - roamHalfWidth);
                    float gap = Mathf.Sqrt(dx * dx + dz * dz) - bodyRadius;
                    Assert(float.IsFinite(gap), $"F4 frog nest {i} or biometric kiosk at {reader.position} has invalid geometry");
                    if (gap < minimumGap)
                    {
                        minimumGap = gap;
                        closestNest = i;
                        closestReader = reader;
                    }
                }
            }
            check(minimumGap > 0f, $"F4 frog clearance ({nests.Length} nests, {readers.Length} biometric kiosks): " +
                $"minimum {minimumGap:F3} m from nest {closestNest} at {nests[closestNest]} to kiosk at {closestReader.position}; must be positive");
        }

        static void Route4()
        {
            var d = Floor4Director.Instance;
            Assert(d && G.CurrentFloor == 4, "Floor 4 missing");
            Assert(Vector3.Distance(P.transform.position, d.RespawnPosition) < .6f, "F4 did not start at entrance");
            Record("F4 frog nesting areas clear biometric kiosks", d.RespawnPosition, () => VerifyFrogNestKioskClearance(d, Assert));
            foreach (var h in All<F4LaserHazard>()) h.enabled = false;
            Doorway("F4 west corridor doorway", new Vector3(-7,levelY,10));
            Doorway("F4 east corridor doorway", new Vector3(7,levelY,10));
            Visit(S4(Floor4StationKind.Briefing), "F4 entrance -> Viktoria");
            Assert(d.Briefed, "F4 physical briefing input not accepted");
            Visit(S4(Floor4StationKind.EvidenceReplay), "F4 evidence desk before collecting logs");
            Assert(!d.LeaksSealed, "F4 evidence accepted without audit logs");
            for (int i = 0; i < 3; i++)
            {
                Visit(S4(Floor4StationKind.AuditTerminal, i), "F4 audit log " + (i + 1));
                Assert(d.AuditMask == (1 << (i + 1)) - 1, "F4 incorrect audit logs registered after terminal " + (i + 1));
            }
            Visit(S4(Floor4StationKind.LeakIntake), "F4 personal-key hypothesis");
            Assert(!d.LeaksSealed, "F4 incorrect evidence sealed the leak");
            Visit(S4(Floor4StationKind.EvidenceReplay), "F4 service-token replay evidence");
            Assert(d.LeaksSealed && d.EvidenceChoice == 2, "F4 evidence desk did not register the supported conclusion");
            Visit(S4(Floor4StationKind.BiometricKey,0), "F4 west biometric terminal");
            Visit(S4(Floor4StationKind.BiometricKey,1), "F4 east biometric terminal");
            Assert(d.KeyMask == 3, "Biometric keys not collected with E");
            Visit(S4(Floor4StationKind.Polygraph), "F4 polygraph room");
            Assert(d.IdentityVerified, "Polygraph interaction failed");
            Visit(S4(Floor4StationKind.ToolSupply), "F4 tool supply desk");
            Visit(S4(Floor4StationKind.Coffee), "F4 medical refill desk");
            for (int i = 0; i < 3; i++) Visit(S4(Floor4StationKind.LaserNode,i), "F4 laser control terminal " + (i + 1));
            Assert(d.LaserMask == 7 && d.ReadyForBoss, "F4 physical route did not unlock the archive");
            Visit(S4(Floor4StationKind.BossStart), "F4 archive-start lectern", false);
            Visit(S4(Floor4StationKind.VerdictSeal), "F4 seal verdict lectern", false);
            Visit(S4(Floor4StationKind.VerdictPublish), "F4 publish verdict lectern", false);
            Visit(S4(Floor4StationKind.Exit), "F4 exit station", false);
            Point("West stair ground approach", new Vector3(-11,.05f,-8.3f));
            Stairs(-1,true);
            Point("West upper gallery", new Vector3(-10,3.25f,-18));
            Point("West rear gallery junction", new Vector3(-10,3.25f,-22));
            Point("Upper rear crosswalk midpoint", new Vector3(0,3.25f,-22));
            Point("East rear gallery junction", new Vector3(10,3.25f,-22));
            Point("East upper gallery", new Vector3(10,3.25f,-18));
            Point("East stair upper landing", new Vector3(11,3.25f,-14.6f));
            Stairs(1,false);
            Stairs(1,true);
            Point("East upper gallery reverse", new Vector3(10,3.25f,-18));
            Point("East rear junction reverse", new Vector3(10,3.25f,-22));
            Point("Upper crosswalk reverse", new Vector3(0,3.25f,-22));
            Point("West rear junction reverse", new Vector3(-10,3.25f,-22));
            Point("West upper gallery reverse", new Vector3(-10,3.25f,-18));
            Point("West stair upper landing", new Vector3(-11,3.25f,-14.6f));
            Stairs(-1,false);
            Visit(S4(Floor4StationKind.Briefing), "F4 stairs -> Viktoria reverse route", false);
            Assert(!d.Boss.Active, "F4 boss unexpectedly activated");
        }
        sealed class PrefBackup
        {
            static readonly string[] Floats = { "HTVC_Vol_Master", "HTVC_Vol_Music", "HTVC_Vol_Sfx", "HTVC_Vol_Voice", "HTVC_MouseSens", "HTVC_FOV" };
            static readonly string[] Ints = { "HTVC_ResW", "HTVC_ResH", "HTVC_Fullscreen", "HTVC_VSync", "HTVC_Quality" };
            readonly Dictionary<string, object> values = new();
            public PrefBackup()
            {
                foreach (string key in Floats) values[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetFloat(key) : null;
                foreach (string key in Ints) values[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetInt(key) : null;
                values["HTVC_Language"] = PlayerPrefs.HasKey("HTVC_Language") ? PlayerPrefs.GetString("HTVC_Language") : null;
            }
            public bool Restore()
            {
                foreach (var value in values)
                {
                    if (value.Value == null) PlayerPrefs.DeleteKey(value.Key);
                    else if (value.Value is float f) PlayerPrefs.SetFloat(value.Key,f);
                    else if (value.Value is int n) PlayerPrefs.SetInt(value.Key,n);
                    else PlayerPrefs.SetString(value.Key,(string)value.Value);
                }
                PlayerPrefs.Save();
                return values.All(v => v.Value == null ? !PlayerPrefs.HasKey(v.Key) :
                    v.Value is float f ? PlayerPrefs.GetFloat(v.Key) == f :
                    v.Value is int n ? PlayerPrefs.GetInt(v.Key) == n : PlayerPrefs.GetString(v.Key) == (string)v.Value);
            }
        }
        public static async void Run()
        {
            BatchPlayModeLoop.SilenceAudio(); await System.Threading.Tasks.Task.Yield();
            report = new Report { utc = DateTime.UtcNow.ToString("o") };
            var prefs = new PrefBackup();
            string save = Path.Combine(Application.persistentDataPath, "htvc_floor1_save.json");
            var backups = new Dictionary<string, byte[]>();
            foreach (string p in new[] { save, save + ".bak", save + ".tmp" }) backups[p] = File.Exists(p) ? File.ReadAllBytes(p) : null;
            var oldRouting = InputSystem.settings.editorInputBehaviorInPlayMode;
            var oldBackground = InputSystem.settings.backgroundBehavior;
            Application.logMessageReceived += Log;
            try
            {
                foreach (int current in new[] { 3,4 })
                {
                    floor = current; levelY = .05f;
                    EditorSceneManager.OpenScene(current == 3 ? UpperFloorSceneBuilder.Floor3Path : UpperFloorSceneBuilder.Floor4Path);
                    using (loop = new BatchPlayModeLoop())
                    {
                        UnityEngine.Random.InitState(20261130 + current); loop.Enter();
                        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                        keyboard = InputSystem.AddDevice<Keyboard>(); mouse = InputSystem.AddDevice<Mouse>();
                        InputSystem.EnableDevice(keyboard); keyboard.MakeCurrent(); InputSystem.EnableDevice(mouse); mouse.MakeCurrent();
                        for (int i = 0; i < 6; i++) TickSilently();
                        if (current == 3) Route3(); else Route4();
                        InputSystem.RemoveDevice(keyboard); keyboard = null;
                        InputSystem.RemoveDevice(mouse); mouse = null;
                    }
                }
                Assert(report.errors.Count == 0 && report.exceptions == 0, "Runtime errors during walking"); report.status = "PASS";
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
                report.savesRestored = backups.All(p => p.Value == null ? !File.Exists(p.Key) : File.Exists(p.Key) && p.Value.SequenceEqual(File.ReadAllBytes(p.Key)));
                report.prefsRestored = prefs.Restore();
                if (!report.savesRestored || !report.prefsRestored) { report.status = "FAIL"; report.failure += "\nSave/prefs restoration failed"; }
                Save(); Debug.Log($"[UpperNavigation] {report.status}: {report.passed} stops, {report.meters:F1} m walked, {report.exceptions} exceptions");
                EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
            }
        }
    }
}
#endif
