using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public enum Floor2EmployeeRole { OfficeManager, FoosballChampion, PajamaSenior, CatTeamLead, CameraOffRemote }
    public enum Floor2Counter { Fish, Match, Blanket, Light }
    public sealed class Floor2Employee : MonoBehaviour, IDamageable, IInteractable
    {
        public Floor2EmployeeRole Role;
        public Transform VisualRoot;
        public bool Resolved, Subdued;
        public float Health = 280f, Ego = 180f;
        public GameObject ProjectilePrefab;
        private Vector3 _home, _lure;
        private float _attack = 3f, _windup, _stun, _revealed, _lureTime, _hintTime;
        private bool _armor = true;
        // Only a personal distraction opens a voluntary signing window, never a generic hit.
        private float _signing;
        public bool CanSign => _signing > 0f && !Subdued && !Resolved;
        internal int SigningSeconds => CanSign ? Mathf.CeilToInt(_signing) : 0;
        internal int NearbyOfficeStop
        {
            get
            {
                if (_routine == null) return -1;
                // OfficeStop is the destination, not necessarily where a distraction interrupted us.
                var at = Point(transform.position);
                for (int i = 0; i < _routine.Stops.Length; i++)
                    if (_routine.Stops[i].Position.DistanceSquared(at) <= 1.5f * 1.5f) return i;
                return -1;
            }
        }
        private Vector3 _aim;
        private Vector3 _lastSeenPlayer;
        private float _attentionRemaining;
        private bool _acknowledgedVisitor;
        private const float AlertSeconds = 5f;
        private float _alertRemaining;
        private BugFrogNPC _noticedFrog;
        private float _frogLook, _frogScan, _frogCooldown;
        private Vector3? _counterOrigin;
        private Quaternion _visualRest;
        private Vector3 _recoilAxis;
        private float _recoilAngle;
        private OfficeGesture _gesture;
        private Transform _leftHand, _rightHand, _head;
        private GameObject _coffeeCup, _slate;
        private OfficeGesture _lastPose;
        private float _gestureTime, _nextStartle;
        private OfficeHands _hands;
        private OfficeReply _reply;
        private bool _armedPass;
        private Floor2OfficeRoutine _routine;
        private TeamLeadStride _stride;
        private TeamLeadSkin _leadSkin;
        private OfficeStride _walk;
        private OfficeTailoring _tailoring;
        private Transform _spine;
        private StillFrame _pause;
        private float _flinch;
        private List<OfficePoint> _route;
        private int _officeStop, _routeStep;
        private float _officeWait, _repathWait;
        private OfficePoint _routeGoal;
        private readonly RaycastHit[] _sightHits = new RaycastHit[40];
        private readonly RaycastHit[] _routeHits = new RaycastHit[40];
        private readonly Collider[] _routeOverlaps = new Collider[40];
        public string OfficeActivity { get; private set; }
        private void Awake() { _home = transform.position; }
        public bool CameraHidden => Role == Floor2EmployeeRole.CameraOffRemote && _revealed <= 0f && !Subdued && !Resolved;
        private void Start()
        {
            if (_routine == null) ResetOfficeRoutine();
            if (VisualRoot && VisualRoot != transform)
            {
                _visualRest = VisualRoot.localRotation;
                var bones = VisualRoot.GetComponentsInChildren<Transform>(true);
                _spine = Array.Find(bones, bone => bone.name == "Spine");
                if (_spine) _pause = new StillFrame(bones);
                _reply = new OfficeReply(VisualRoot, bones, Role);
                if (Role == Floor2EmployeeRole.CatTeamLead)
                {
                    _leadSkin = new TeamLeadSkin(VisualRoot);
                    _stride = new TeamLeadStride(VisualRoot, bones);
                }
                else
                {
                    _tailoring = new OfficeTailoring(VisualRoot);
                    _walk = new OfficeStride(VisualRoot, bones, Role, _tailoring.Fingers);
                }
                _head = Array.Find(bones, bone => bone.name == "Head");
                _leftHand = Array.Find(bones, bone => bone.name == "LeftHand");
                _rightHand = Array.Find(bones, bone => bone.name == "RightHand");
                if (_leftHand && _rightHand && _head &&
                    (Role == Floor2EmployeeRole.OfficeManager || Role == Floor2EmployeeRole.PajamaSenior))
                    _slate = ReviewSlate.Make(transform);
                if (_rightHand && Array.Exists(_routine.Stops, stop => stop.Gesture == OfficeGesture.Coffee))
                {
                    _coffeeCup = RuntimeModelLoader.TryInstantiateModel("Weapons", "proj_coffee_cup", transform);
                    if (_coffeeCup)
                    {
                        _coffeeCup.transform.localScale = Vector3.one * .62f;
                        _coffeeCup.SetActive(false);
                    }
                }
                if (_slate || _coffeeCup)
                    _hands = new OfficeHands(Role, _spine, _head, _leftHand, _rightHand, _slate, _coffeeCup, _tailoring);
            }
            if (!GetComponent<Collider>()) { var c = gameObject.AddComponent<CapsuleCollider>(); c.height = 1.8f; c.radius = .34f; c.center = Vector3.up * .9f; }
        }
        public string DisplayName => Role switch
        {
            Floor2EmployeeRole.OfficeManager => LocalizationDB.T("Ресурс-коуч", "Resource coach", "资源教练"),
            Floor2EmployeeRole.FoosballChampion => LocalizationDB.T("Чемпион питчей", "Pitch champion", "路演冠军"),
            Floor2EmployeeRole.PajamaSenior => LocalizationDB.T("Лид дизайн-системы", "Design system lead", "设计系统主管"),
            Floor2EmployeeRole.CatTeamLead => LocalizationDB.T("Кот-тимлид", "Team lead cat", "猫组长"),
            _ => LocalizationDB.T("Удалёнщик без камеры", "Camera-off remote worker", "没开摄像头的远程员工")
        };
        private void Update()
        {
            _pause?.Release();
            _reply?.Release();
            _stride?.Release();
            _walk?.Release();
            _gesture = OfficeGesture.None;
            var gsm = GameStateManager.Instance;
            if (GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive ||
                !Floor2OfficeRoutine.CanAct(gsm && gsm.CurrentScreen == GameScreen.Playing, Resolved, Subdued, false)) return;
            float dt = Time.deltaTime;
            _alertRemaining = Mathf.Max(0f, _alertRemaining - dt);
            _signing = Mathf.Max(0f, _signing - dt);
            _revealed = Mathf.Max(0, _revealed - dt); _stun = Mathf.Max(0, _stun - dt); _hintTime -= dt;
            if (_stun > 0f)
            {
                if (_counterOrigin.HasValue) FacePoint(_counterOrigin.Value, 5f, dt);
                return;
            }
            _counterOrigin = null;
            if (_lureTime > 0)
            {
                _lureTime -= dt;
                // A counter is not a walkable destination. Once within sight and reach,
                // look at the food instead of repeatedly planning a path into the island.
                const float reach = Floor2OfficeRoute.LureRadius + .12f;
                if (Point(transform.position).DistanceSquared(Point(_lure)) <= reach * reach &&
                    ClearSight(_lure + Vector3.up * .25f, null))
                {
                    OfficeActivity = "Inspecting bait";
                    _gesture = OfficeGesture.InspectingBait;
                    FacePoint(_lure, 4f, dt);
                    return;
                }
                OfficeActivity = "Following bait";
                FollowOfficeRoute(_lure, Role == Floor2EmployeeRole.CatTeamLead ? 3.8f : 2f, dt, true);
                return;
            }
            var player = PlayerFPSController.Instance;
            if (!player)
            {
                _armedPass = false;
                BreakAttack();
                _acknowledgedVisitor = false;
                TickOfficeRoutine(dt);
                return;
            }
            Vector3 delta = player.transform.position - transform.position; delta.y = 0;
            float distance = delta.magnitude;
            if (distance > Floor2OfficeRoutine.VisitorResetDistance) _acknowledgedVisitor = false;
            bool visible = distance <= Floor2OfficeRoutine.VisitorNoticeDistance &&
                ClearSight(player.transform.position + Vector3.up, player.transform);
            CheckPassingSprinter(player, delta, distance, visible);
            var gear = WeaponSystem.Instance;
            bool quiet = !player.IsSprinting && !Floor2PlungerPickup.IsPlungerEquipped && gear &&
                (gear.EquippedWeapon == WeaponType.CaptureNet || gear.EquippedWeapon == WeaponType.BareHands);
            bool engage = Floor2OfficeRoutine.CanEngage(distance, visible, quiet, _alertRemaining > 0f);
            // The public approach includes the corner near the lift. Don't latch an alert
            // there just because the waist-height line passes beside the desk.
            if (engage && quiet && _alertRemaining <= 0f && Role == Floor2EmployeeRole.OfficeManager)
            {
                var director = Floor2Director.Instance;
                engage = !(director && director.IsReceptionVisitor(player)) &&
                    ClearSight(player.transform.position + Vector3.up * .72f, player.transform, height: .72f);
            }
            if (!engage)
            {
                _windup = 0f; _attack = Mathf.Max(_attack, 1f);
                // A settled employee looks up once per approach, then resumes the same task.
                if (visible && !_acknowledgedVisitor && _routine.AttentionSeconds > 0f &&
                    _routine.Stops[_officeStop].IsOccupiedBy(Point(transform.position)))
                {
                    _acknowledgedVisitor = true;
                    _attentionRemaining = _routine.AttentionSeconds;
                }
                if (_attentionRemaining > 0f)
                {
                    _attentionRemaining -= dt;
                    if (visible) _lastSeenPlayer = player.transform.position;
                    OfficeActivity = visible ? "Watching visitor" : "Watching last contact";
                    FacePoint(_lastSeenPlayer, 4f, dt);
                    return;
                }
                TickOfficeRoutine(dt); return;
            }
            _alertRemaining = AlertSeconds;
            _frogLook = 0f;
            OfficeActivity = "Encounter"; _route = null; _repathWait = 0f;
            _acknowledgedVisitor = true;
            _lastSeenPlayer = player.transform.position;
            _attentionRemaining = _routine.AttentionSeconds;
            FacePoint(_lastSeenPlayer, 5f, dt);
            if (_windup <= 0f && Role == Floor2EmployeeRole.CatTeamLead)
            {
                if (distance > 2.2f) Move(player.transform.position - delta.normalized * 2.1f, 3.8f, dt);
                if (distance < 3f) player.Stamina = Mathf.Max(0f, player.Stamina - dt * 12f);
            }
            else if (_windup <= 0f && Role == Floor2EmployeeRole.CameraOffRemote && CameraHidden)
                Move(_home - delta.normalized * 2.5f, 2.5f, dt);
            else if (_windup <= 0f && distance > 7f && (transform.position - _home).sqrMagnitude < 64f)
                Move(player.transform.position, Role == Floor2EmployeeRole.PajamaSenior ? 1f : 1.7f, dt);
            if (_windup > 0)
            {
                _windup -= dt;
                if (_windup <= 0)
                {
                    if (Floor2OfficeRoutine.CanRelease(ClearSight(player.transform.position + Vector3.up, player.transform), ClearSight(_aim, player.transform)))
                        Floor2Projectile.Launch(transform.position + Vector3.up * 1.35f,
                            _aim - transform.position - Vector3.up * 1.35f, Role == Floor2EmployeeRole.FoosballChampion ? 15f : 10f,
                            10f, gameObject, ProjectilePrefab);
                    _attack = Role == Floor2EmployeeRole.FoosballChampion ? 2.9f : 4.8f;
                }
            }
            else if ((_attack -= dt) <= 0 && distance < 13f)
            {
                _aim = player.transform.position + Vector3.up;
                _windup = .8f;
                CombatJuiceVFX.Instance?.SpawnHologramBubble(transform.position + Vector3.up * 2.1f,
                    Role == Floor2EmployeeRole.FoosballChampion ? LocalizationDB.T("ЛОВИ ПОДАЧУ!", "CATCH THIS!") : LocalizationDB.T("БЫСТРЫЙ ВОПРОС!", "QUICK QUESTION!"), .8f);
            }
        }
        private void CheckPassingSprinter(PlayerFPSController player, Vector3 toPlayer, float distance, bool visible)
        {
            var weapons = WeaponSystem.Instance;
            if (distance > 5.5f || !player.IsSprinting || player.HorizontalSpeed < .5f ||
                !weapons || weapons.EquippedWeapon == WeaponType.BareHands)
            {
                _armedPass = false;
                return;
            }
            if (_armedPass || distance > 4f || !visible || !VisualRoot || VisualRoot == transform) return;
            _armedPass = true;
            if (Time.time < _nextStartle || _recoilAngle > 0f) return;
            _nextStartle = Time.time + 1.2f;
            Vector3 away = transform.InverseTransformDirection(-toPlayer);
            _recoilAxis = away.sqrMagnitude > .001f ? Vector3.Cross(Vector3.up, away.normalized) : Vector3.right;
            _recoilAngle = 13f;
        }

        private void FacePoint(Vector3 target, float turnRate, float dt)
        {
            Vector3 direction = target - transform.position;
            direction.y = 0f;
            if (direction.sqrMagnitude <= .01f) return;
            Quaternion facing = Quaternion.LookRotation(direction);
            // The authored models have a yaw offset from their navigation roots.
            if (VisualRoot && VisualRoot != transform)
                facing *= Quaternion.Euler(0f, -_visualRest.eulerAngles.y, 0f);
            transform.rotation = Quaternion.Slerp(transform.rotation, facing, turnRate * dt);
        }
        private void Move(Vector3 target, float speed, float dt)
        {
            Vector3 delta = target - transform.position; delta.y = 0;
            if (delta.sqrMagnitude < .04f) return;
            Floor2Movement.Move(transform, delta.normalized * Mathf.Min(speed * dt, delta.magnitude), .35f, 1.7f);
        }
        // Cast back from eye level: the operator may stand in front of the
        // controls, but glass and walls must still separate the two rooms.
        internal bool CanSeeLamp(Transform pivot) =>
            ClearSight(pivot.position, pivot, PlayerFPSController.Instance ? PlayerFPSController.Instance.transform : null);

        private bool ClearSight(Vector3 point, Transform target, Transform operatorRoot = null, float height = 1.35f)
        {
            var origin = transform.position + Vector3.up * height;
            var ray = point - origin; float length = ray.magnitude;
            if (length < .001f) return true;
            int count = Physics.RaycastNonAlloc(origin, ray / length, _sightHits, length, ~0, QueryTriggerInteraction.Ignore);
            if (count == _sightHits.Length) return false; // Truncated hit lists cannot prove visibility.
            for (int i = 0; i < count; i++)
            {
                var hit = _sightHits[i].collider;
                if (!hit || hit.transform.IsChildOf(transform) || (target && hit.transform.IsChildOf(target)) ||
                    (operatorRoot && hit.transform.IsChildOf(operatorRoot))) continue;
                return false; // Physical glass is a barrier, regardless of its visual transparency.
            }
            return true;
        }
        private static OfficePoint Point(Vector3 p) => new OfficePoint(p.x, p.z);
        private Vector3 World(OfficePoint p) => new Vector3(p.X, transform.position.y, p.Z);
        private void ResetOfficeRoutine(int stop = 0, float remaining = 0f)
        {
            _routine = Floor2OfficeRoutine.ForRole((int)Role);
            _officeStop = (uint)stop < (uint)_routine.Stops.Length ? stop : 0;
            _acknowledgedVisitor = false;
            _noticedFrog = null;
            _frogScan = _frogLook = _frogCooldown = 0f;
            var task = _routine.Stops[_officeStop];
            _officeWait = remaining > 0f && remaining <= task.Seconds ? remaining : task.Seconds;
            _route = null; _routeStep = 0; _repathWait = 0;
            OfficeActivity = task.Activity;
        }
        private void TickOfficeRoutine(float dt)
        {
            if (_routine == null) ResetOfficeRoutine();
            var stop = _routine.Stops[_officeStop]; OfficeActivity = stop.Activity;
            if (!stop.IsOccupiedBy(Point(transform.position)))
            { FollowOfficeRoute(World(stop.Position), .8f, dt, false); return; }
            _route = null;
            if (stop.Gesture != OfficeGesture.Coffee && WatchFrog(dt)) return;
            _gesture = stop.Gesture;
            FacePoint(World(stop.LookAt), 2.5f, dt);
            if (_routine.Stops.Length < 2) return; // A settled designer does not pace just to animate the room.
            _officeWait -= dt;
            if (_officeWait <= 0f) { _officeStop = (_officeStop + 1) % _routine.Stops.Length; _officeWait = _routine.Stops[_officeStop].Seconds; }
        }
        // Notice a nearby live frog once, without leaving the desk or claiming
        // the player's catch. Ignore blocked sight lines and never turn through walls.
        private bool WatchFrog(float dt)
        {
            if (_alertRemaining > 0f || _routine.AttentionSeconds <= 0f) return false;
            _frogCooldown -= dt;
            if (_frogLook <= 0f && _frogCooldown > 0f) return false;
            _frogScan -= dt;
            if (_frogScan <= 0f)
            {
                _frogScan = .65f;
                var frogs = Floor2Director.Instance?.OfficeFrogs;
                BugFrogNPC closest = null;
                float best = 7f * 7f;
                for (int i = 0; frogs != null && i < frogs.Count; i++)
                {
                    var frog = frogs[i];
                    if (!frog || !frog.CanInteract()) continue;
                    float d = (frog.transform.position - transform.position).sqrMagnitude;
                    if (d >= best || !ClearSight(frog.transform.position + Vector3.up * .2f, frog.transform)) continue;
                    closest = frog;
                    best = d;
                }
                if (_frogCooldown > 0f && closest != _noticedFrog) { _frogLook = 0f; return false; }
                if (_noticedFrog != closest)
                {
                    _noticedFrog = closest;
                    _frogLook = closest ? 2.4f : 0f;
                    if (closest) _frogCooldown = 14f;
                }
            }
            if (_frogLook <= 0f || !_noticedFrog || !_noticedFrog.CanInteract()) return false;
            _frogLook -= dt;
            OfficeActivity = "Watching bug-frog";
            _gesture = OfficeGesture.WatchingFrog;
            FacePoint(_noticedFrog.transform.position, 4f, dt);
            return true;
        }

        private bool ClearFoot(OfficePoint p)
        {
            Vector3 foot = World(p); const float radius = .36f;
            int count = Physics.OverlapCapsuleNonAlloc(foot + Vector3.up * (radius + .08f), foot + Vector3.up * (1.7f - radius),
                radius, _routeOverlaps, ~0, QueryTriggerInteraction.Ignore);
            if (count == _routeOverlaps.Length) return false;
            for (int i = 0; i < count; i++) if (_routeOverlaps[i] && !_routeOverlaps[i].transform.IsChildOf(transform)) return false;
            return true;
        }
        private bool ClearEdge(OfficePoint from, OfficePoint to)
        {
            Vector3 foot = World(from), delta = World(to) - foot; float distance = delta.magnitude;
            if (distance < .001f) return true;
            const float radius = .36f;
            int count = Physics.CapsuleCastNonAlloc(foot + Vector3.up * (radius + .08f), foot + Vector3.up * (1.7f - radius),
                radius, delta / distance, _routeHits, distance + .01f, ~0, QueryTriggerInteraction.Ignore);
            if (count == _routeHits.Length) return false;
            for (int i = 0; i < count; i++) if (_routeHits[i].collider && !_routeHits[i].collider.transform.IsChildOf(transform)) return false;
            return true;
        }
        private void FollowOfficeRoute(Vector3 target, float speed, float dt, bool scriptedLure)
        {
            if (_routine == null) ResetOfficeRoutine();
            var from = Point(transform.position); var goal = Point(target);
            if (from.DistanceSquared(goal) <= .20f * .20f) return;
            _repathWait = Mathf.Max(0, _repathWait - dt);
            if (_route != null && _routeGoal.DistanceSquared(goal) > .01f) { _route = null; _repathWait = 0; }
            if (_route == null && _repathWait <= 0f)
            {
                // Returning after an encounter/load may start outside the duty area. Expand only to that saved foot;
                // a scripted lure is the explicit exception allowed to choose a destination beyond the office.
                var area = _routine.Area.Include(from); if (scriptedLure) area = area.Include(goal, Floor2OfficeRoute.LureRadius);
                _route = Floor2OfficeRoute.Find(from, goal, area, ClearFoot, ClearEdge, approachBlockedLure: scriptedLure); _routeGoal = goal; _routeStep = 0;
                _repathWait = 3f;
                if (_route.Count == 0) { _route = null; OfficeActivity = "Waiting for clear route"; return; }
            }
            if (_route == null) { OfficeActivity = "Waiting for clear route"; return; }
            while (_routeStep < _route.Count && Floor2OfficeRoute.ReachedWaypoint(from, _route[_routeStep])) _routeStep++;
            if (_routeStep >= _route.Count) { _route = null; return; }
            var next = _route[_routeStep];
            if (!ClearEdge(from, next)) { _route = null; _repathWait = 1.5f; OfficeActivity = "Waiting for clear route"; return; }
            var direction = World(next) - transform.position; direction.y = 0;
            FacePoint(World(next), 4f, dt);
            float distance = direction.magnitude;
            float step = Floor2OfficeRoute.StepDistance(from, next, speed, dt);
            if (distance > .001f && step > 0f)
                Floor2Movement.Move(transform, direction / distance * step, .35f, 1.7f);
        }
        public void LureTo(Vector3 point, float duration)
        {
            if (Resolved || Subdued || (point - transform.position).sqrMagnitude > 400f) return;
            if (duration <= 0f) return;
            _lure = point; _lureTime = duration;
            _route = null; _repathWait = 0f;
            BreakAttack();
            if (Role == Floor2EmployeeRole.CatTeamLead) { Ego = Mathf.Max(0, Ego - 75f); if (Ego == 0) { _reply?.Hear(); Subdue(); } }
        }
        public void ApplyCounter(Floor2Counter counter, Vector3 origin)
        {
            if (Resolved || Subdued || (CameraHidden && counter != Floor2Counter.Light)) return;
            float duration = 5f;
            switch (counter)
            {
                case Floor2Counter.Light:
                    _revealed = 9f;
                    duration = 2.2f;
                    break;
                case Floor2Counter.Blanket:
                    _armor = false;
                    Ego = Mathf.Max(0f, Ego - 65f);
                    break;
                case Floor2Counter.Match when Role == Floor2EmployeeRole.FoosballChampion:
                case Floor2Counter.Fish when Role == Floor2EmployeeRole.OfficeManager:
                    Ego = Mathf.Max(0f, Ego - 90f);
                    break;
                default:
                    return;
            }
            BreakAttack();
            _counterOrigin = origin;
            if (Ego > 0)
            {
                float window = (Role, counter) switch
                {
                    // The microwave and the coach's work area are on opposite sides of the floor.
                    (Floor2EmployeeRole.OfficeManager, Floor2Counter.Fish) => 12f,
                    (Floor2EmployeeRole.FoosballChampion, Floor2Counter.Match) => 5f,
                    (Floor2EmployeeRole.PajamaSenior, Floor2Counter.Blanket) => 5f,
                    (Floor2EmployeeRole.CameraOffRemote, Floor2Counter.Light) => 6f,
                    _ => 0f
                };
                if (window > 0f)
                {
                    bool interview = Role == Floor2EmployeeRole.CameraOffRemote && FrogInterview.Open;
                    bool frog = interview && GameStateManager.Instance.PocketFrogCount > 0;
                    if (frog) window = _revealed;
                    // A second light after handing in the frog must not cut
                    // short the first invitation or announce less time.
                    if (interview && _signing > window) return;
                    _signing = window;
                    _reply?.Hear();
                    duration = window;
                    string line = interview ? FrogInterview.Question(frog)
                        : string.Format(LocalizationDB.T(
                            "{0}: подойди за подписью [E]. У тебя {1} с.",
                            "{0}: get close and press [E] for a signature. {1}s left.",
                            "{0}：靠近后按 [E] 请对方签字。还剩 {1} 秒。"), DisplayName, (int)window);
                    GameStateManager.Instance?.RequestBanner(line, interview ? 4f : 3f);
                }
            }
            _stun = Mathf.Max(_stun, duration);
            OfficeActivity = "Distracted by station";
            if (Ego <= 0) Subdue();
        }
        private void BreakAttack()
        {
            _attentionRemaining = 0f;
            _windup = 0f;
            _attack = Mathf.Max(_attack, 1f);
        }
        public bool ApplyDamage(DamageInfo info)
        {
            if (Resolved || Subdued) return false;
            if (CameraHidden)
            {
                if (_hintTime <= 0) { _hintTime = 4f; GameStateManager.Instance?.RequestBanner(LocalizationDB.T("Камера выключена. Наведи кольцевую лампу!", "Camera is off. Aim a ring light!")); }
                return false;
            }
            _alertRemaining = AlertSeconds;
            if (info.Kind == DamageKind.SolderingIron || info.Kind == DamageKind.Electric) _armor = false;
            float armor = Role == Floor2EmployeeRole.PajamaSenior && _armor ? .4f : 1f;
            Health = Mathf.Max(1f, Health - info.Amount * armor);
            Ego = Mathf.Max(0f, Ego - info.Amount * Mathf.Max(1f, info.EgoBreakMultiplier) * armor);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 5, new Color(1f, .65f, .25f));
            if (VisualRoot && VisualRoot != transform)
            {
                Vector3 localDirection = transform.InverseTransformDirection(info.HitDirection);
                _recoilAxis = Vector3.Cross(Vector3.up, localDirection);
                if (_recoilAxis.sqrMagnitude < .01f) _recoilAxis = Vector3.right;
                _recoilAngle = info.Kind == DamageKind.Shotgun ? 11f : info.Kind == DamageKind.SolderingIron ? 3f : 7f;
            }
            BreakAttack();
            _stun = Mathf.Max(_stun, .18f);
            _signing = 0f;
            if (Health <= 1f || Ego <= 0f) Subdue();
            return true;
        }
        private void LateUpdate()
        {
            if (!VisualRoot || VisualRoot == transform) return;
            bool playing = GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing
                && !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive && Time.deltaTime > 0f;
            if (!playing && _pause != null && _pause.Show()) return;
            float elapsed = playing ? Time.deltaTime : 0f;
            _reply?.Tick(elapsed);
            _stride?.Pose(transform.position, elapsed);
            OfficeStop? desk = Role == Floor2EmployeeRole.CameraOffRemote && _gesture == OfficeGesture.Typing
                && !Resolved && !Subdued && _stun <= 0f && _lureTime <= 0f
                && _officeWait > .55f && _routine.Stops[_officeStop].Gesture == OfficeGesture.Typing ? _routine.Stops[_officeStop] : null;
            bool coffee = _gesture == OfficeGesture.Coffee && _routine.Stops[_officeStop].Gesture == OfficeGesture.Coffee
                && !Resolved && !Subdued && _stun <= 0f && _lureTime <= 0f;
            Vector3? bar = coffee ? Role == Floor2EmployeeRole.OfficeManager
                ? new Vector3(-18, 0, 8) : new Vector3(19, 0, 9.925f) : null;
            _walk?.Pose(transform.position, elapsed, desk, bar, _reply?.FacingOffset ?? 0f);
            if (!playing) return;
            if (_spine && (_recoilAngle > 0f || _flinch > 0f))
            {
                // Yield from the chest. Tilting the whole rig levers both
                // feet off their contacts, and makes a held cup miss the lips.
                _flinch = Mathf.Lerp(_flinch, 1.56f * _recoilAngle, 1f - Mathf.Exp(-32f * elapsed));
                _spine.rotation = Quaternion.AngleAxis(_flinch, transform.TransformDirection(_recoilAxis)) * _spine.rotation;
                _recoilAngle *= Mathf.Exp(-14f * elapsed);
                if (_flinch < .05f && _recoilAngle < .05f) ClearRecoil();
            }
            PoseOfficeGesture(coffee);
            _pause?.Capture();
        }

        // Animation may sample the authored idle again during pause. Show the
        // actual last pose, including fingers on props, without advancing IK.
        private sealed class StillFrame
        {
            readonly Transform[] bones;
            readonly Pose[] held, source;
            bool valid, showing;

            internal StillFrame(Transform[] bones)
            {
                this.bones = bones;
                held = new Pose[bones.Length];
                source = new Pose[bones.Length];
            }

            internal void Capture()
            {
                valid = true;
                for (int i = 1; i < bones.Length; i++)
                    if (bones[i]) held[i] = new Pose(bones[i].localPosition, bones[i].localRotation);
            }

            internal bool Show()
            {
                if (!valid) return false;
                for (int i = 1; i < bones.Length; i++)
                {
                    if (!bones[i]) continue;
                    source[i] = new Pose(bones[i].localPosition, bones[i].localRotation);
                    bones[i].SetLocalPositionAndRotation(held[i].position, held[i].rotation);
                }
                showing = true;
                return true;
            }

            internal void Release()
            {
                if (!showing) return;
                showing = false;
                for (int i = 1; i < bones.Length; i++)
                    if (bones[i]) bones[i].SetLocalPositionAndRotation(source[i].position, source[i].rotation);
            }

            internal void Reset()
            {
                Release();
                valid = false;
            }
        }

        private void ClearRecoil() => _recoilAngle = _flinch = 0f;

        private void PoseOfficeGesture(bool coffee)
        {
            if (_stun > 0f || Subdued || Resolved || (_lureTime > 0f && _gesture != OfficeGesture.InspectingBait))
                _gesture = OfficeGesture.None;
            if (_lastPose != _gesture)
            {
                _lastPose = _gesture;
                _gestureTime = 0f;
            }
            // Looking up at a frog doesn't put the paperwork away.
            bool watching = _gesture == OfficeGesture.WatchingFrog && _noticedFrog;
            bool holding = _slate && (_gesture == OfficeGesture.Typing ||
                (watching && _routine.Stops[_officeStop].Gesture == OfficeGesture.Typing));
            _gestureTime = _gesture == OfficeGesture.None ? 0f : _gestureTime + Time.deltaTime;
            float tilt = 0f;
            bool bait = _gesture == OfficeGesture.InspectingBait;
            if (_head && (bait || watching))
            {
                var delta = (bait ? _lure : _noticedFrog.transform.position) - _head.position;
                float down = Mathf.Atan2(-delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg;
                float blend = Mathf.SmoothStep(0f, 1f, _gestureTime * 3f);
                tilt = Mathf.Clamp(down, 0f, 27f) * blend * Mathf.SmoothStep(0f, 1f, (bait ? _lureTime : _frogLook) * 3f);
            }
            _reply?.Pose(_walk?.Facing ?? VisualRoot.rotation, Time.deltaTime, tilt, _hands == null || _hands.CanAcknowledge);
            if (_hands != null) _hands.Pose(_walk.Facing, Time.deltaTime, holding, watching, coffee, _officeWait);
        }

        private void ClearOfficePose()
        {
            _pause?.Reset();
            _reply?.Reset();
            _stride?.Reset();
            _walk?.Reset();
            ClearRecoil();
            if (_coffeeCup) _coffeeCup.SetActive(false);
            if (_slate) _slate.SetActive(false);
            _lastPose = OfficeGesture.None;
            _hands?.Reset();
            _gesture = OfficeGesture.None;
            _gestureTime = _nextStartle = 0f;
            _armedPass = false;
        }
        private void OnDisable() => ClearOfficePose();
        private void OnDestroy()
        {
            _leadSkin?.Dispose();
            _tailoring?.Dispose();
        }

        private void Subdue()
        {
            Subdued = true; _windup = 0f;
            GameStateManager.Instance?.RequestBanner(string.Format(LocalizationDB.T("{0}: готов к оформлению (нажми E).", "{0}: ready to process (press E).", "{0}：可办理手续（按 E）。"), DisplayName));
        }
        public bool CanInteract() => isActiveAndEnabled && (Subdued || CanSign) && !Resolved && Floor2Director.Instance &&
            GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing;
        public string GetPromptText() => CanSign
            ? string.Format(LocalizationDB.T("[E] Взять подпись: {0}", "[E] Get signature: {0}", "[E] 请对方签字：{0}"), DisplayName)
            : string.Format(LocalizationDB.T("[E] Оформить: {0}", "[E] Process: {0}", "[E] 办理手续：{0}"), DisplayName);
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            bool signed = CanSign;
            var visitor = interactor ? interactor.transform : PlayerFPSController.Instance?.transform;
            if (visitor) _reply?.Accept(visitor.position + Vector3.up * 1.52f, signed);
            Resolved = true;
            Floor2Director.Instance.RegisterEmployee(Role, signed);
            StudioAudioSystem.Instance?.PlaySfx("case_tick", .8f);
        }
        [Serializable] public sealed class Snapshot
        {
            public Floor2EmployeeRole Role;
            public Vector3 Position, Lure;
            public Quaternion Rotation;
            public float Health, Ego, Revealed, Signing, LureTime;
            public bool Resolved, Subdued, Armor;
            public int OfficeStop;
            public float OfficeWait, AlertRemaining;
        }
        public Snapshot CaptureState() => new Snapshot { Role = Role, Position = transform.position, Rotation = transform.rotation,
            Health = Health, Ego = Ego, Revealed = _revealed, Signing = CanSign ? _signing : 0f,
            OfficeStop = _officeStop, OfficeWait = _officeWait, AlertRemaining = _alertRemaining,
            Lure = _lure, LureTime = _lureTime, Resolved = Resolved, Subdued = Subdued, Armor = _armor };
        public void RestoreState(Snapshot saved)
        {
            ClearOfficePose();
            Health = saved.Health; Ego = saved.Ego; _revealed = saved.Revealed; Resolved = saved.Resolved; Subdued = saved.Subdued; _armor = saved.Armor;
            transform.SetPositionAndRotation(saved.Position, saved.Rotation); _attack = 3f; _windup = 0f;
            _attentionRemaining = _hintTime = 0f;
            // Resume the route, not the initial bait effect (the cat pays ego only once).
            _lure = saved.Lure;
            _lureTime = Resolved || Subdued || !(_lure.sqrMagnitude < 10000f) ? 0f : Mathf.Clamp(saved.LureTime, 0f, 12f);
            _stun = _signing = Resolved || Subdued || CameraHidden || Role == Floor2EmployeeRole.CatTeamLead
                ? 0f : Mathf.Clamp(saved.Signing, 0f, 12f);
            _counterOrigin = null;
            _alertRemaining = float.IsFinite(saved.AlertRemaining) ? Mathf.Clamp(saved.AlertRemaining, 0f, AlertSeconds) : 0f;
            ResetOfficeRoutine(saved.OfficeStop, saved.OfficeWait);
        }
    }

    internal static class Floor2Movement
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[40];
        public static void Move(Transform actor, Vector3 delta, float radius, float height)
        {
            float distance = delta.magnitude;
            if (distance <= .0001f) return;
            var direction = delta / distance;
            int count = Physics.CapsuleCastNonAlloc(actor.position + Vector3.up * (radius + .08f),
                actor.position + Vector3.up * Mathf.Max(radius + .1f, height - radius), radius,
                direction, Hits, distance + .03f, ~0, QueryTriggerInteraction.Ignore);
            float allowed = distance;
            Vector3 normal = Vector3.zero;
            for (int i = 0; i < count; i++)
                if (Hits[i].collider && !Hits[i].collider.transform.IsChildOf(actor) && Hits[i].normal.y < .55f && Hits[i].distance < allowed)
                { allowed = Mathf.Max(0, Hits[i].distance - .03f); normal = Hits[i].normal; }
            actor.position += direction * allowed;
            if (normal != Vector3.zero && allowed < distance)
            {
                Vector3 side = Vector3.ProjectOnPlane(delta, normal); side.y = 0;
                if (side.sqrMagnitude > .0001f && !Physics.SphereCast(actor.position + Vector3.up, radius, side.normalized, out _, side.magnitude + .03f, ~0, QueryTriggerInteraction.Ignore)) actor.position += side;
            }
        }
    }
}
