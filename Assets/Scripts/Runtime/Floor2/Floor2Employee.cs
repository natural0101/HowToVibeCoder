using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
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
        private float _gestureTime, _nextStartle, _folioTime;
        private bool _armedPass;
        private Floor2OfficeRoutine _routine;
        private TeamLeadStride _stride;
        private TeamLeadSkin _leadSkin;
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
                if (Role == Floor2EmployeeRole.CatTeamLead)
                {
                    _leadSkin = new TeamLeadSkin(VisualRoot);
                    _stride = new TeamLeadStride(VisualRoot, bones);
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
            _stride?.Release();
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
            if (Role == Floor2EmployeeRole.CatTeamLead) { Ego = Mathf.Max(0, Ego - 75f); if (Ego == 0) Subdue(); }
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
                    _signing = window;
                    duration = window;
                    GameStateManager.Instance?.RequestBanner(string.Format(LocalizationDB.T(
                        "{0}: подойди за подписью [E]. У тебя {1} с.",
                        "{0}: get close and press [E] for a signature. {1}s left.",
                        "{0}：靠近后按 [E] 请对方签字。还剩 {1} 秒。"), DisplayName, (int)window), 3f);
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
            if (_stride != null)
            {
                bool playing = GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing
                    && !GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive;
                _stride.Pose(transform.position, playing ? Time.deltaTime : 0f);
            }
            if (!VisualRoot || VisualRoot == transform || !GameStateManager.Instance ||
                GameStateManager.Instance.CurrentScreen != GameScreen.Playing) return;
            PoseOfficeGesture();
            if (_recoilAngle <= 0f) return;
            VisualRoot.localRotation = Quaternion.AngleAxis(_recoilAngle, _recoilAxis) * _visualRest;
            _recoilAngle *= Mathf.Exp(-14f * Time.deltaTime);
            if (_recoilAngle < .12f) ClearRecoil();
        }
        private void ClearRecoil()
        {
            if (_recoilAngle > 0f && VisualRoot) VisualRoot.localRotation = _visualRest;
            _recoilAngle = 0f;
        }
        private void PoseOfficeGesture()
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
            _folioTime = holding ? Mathf.Min(.34f, _folioTime + Time.deltaTime) : 0f;
            if (_slate && _slate.activeSelf && !holding) _slate.SetActive(false);
            bool sipping = _gesture == OfficeGesture.Coffee && _head && _rightHand && _coffeeCup;
            if (_coffeeCup && _coffeeCup.activeSelf != sipping) _coffeeCup.SetActive(sipping);
            if (_gesture == OfficeGesture.None) { _gestureTime = 0f; return; }
            _gestureTime += Time.deltaTime;
            float blend = Mathf.SmoothStep(0f, 1f, _gestureTime * 3f);
            Vector3 forward = VisualRoot.forward, right = VisualRoot.right;
            bool bait = _gesture == OfficeGesture.InspectingBait;
            if (_head && (bait || watching))
            {
                var delta = (bait ? _lure : _noticedFrog.transform.position) - _head.position;
                float down = Mathf.Atan2(-delta.y, new Vector2(delta.x, delta.z).magnitude) * Mathf.Rad2Deg;
                float tilt = Mathf.Clamp(down, 0f, 27f) * blend * Mathf.SmoothStep(0f, 1f, (bait ? _lureTime : _frogLook) * 3f);
                _head.rotation = Quaternion.AngleAxis(tilt, right) * _head.rotation;
            }
            else if (sipping)
            {
                // Lift from the waist, linger at the lip, lower, then rest between sips.
                float t = Mathf.Repeat(_gestureTime, 5.2f);
                float lift = Mathf.SmoothStep(0f, 1f, (t - .65f) / .8f)
                    * (1f - Mathf.SmoothStep(0f, 1f, (t - 2.05f) / .95f));
                // The two imported skeletons differ markedly in the length of
                // the palm and the offset of the lips from the head joint.
                bool coach = Role == Floor2EmployeeRole.OfficeManager;
                Vector3 mouth = _head.position + Vector3.up * (coach ? -.004f : .042f)
                    + forward * (coach ? .091f : .1005f);
                var cradle = Quaternion.AngleAxis(-23f * lift, right) * VisualRoot.rotation;
                // The aperture in this lid faces local +Z, back towards the lips.
                Vector3 rim = cradle * new Vector3(0, .068f, -.041f);
                Vector3 grip = coach ? new(.1055f, -.056f, -.107f) : new(.0585f, -.037f, -.037f);
                Vector3 low = _head.position - Vector3.up * .45f + right * .16f + forward * .34f;
                Vector3 cup = Vector3.Lerp(low, mouth - rim, lift);
                ReachWithHand(_rightHand, cup + cradle * grip, right, blend);
                var palm = coach
                    ? Quaternion.LookRotation(new(.563f, .764f, -.316f), new(-.067f, .423f, .904f))
                    : Quaternion.LookRotation(new(-.195f, .967f, .165f), new(-.201f, -.203f, .958f));
                _rightHand.rotation = Quaternion.Slerp(_rightHand.rotation, cradle * palm, blend);
                // The wrist is still turning while the elbow comes up. Ride
                // the actual palm through that arc rather than the end pose.
                var held = _rightHand.rotation * Quaternion.Inverse(palm);
                _coffeeCup.transform.SetPositionAndRotation(_rightHand.position - held * grip,
                    held * Quaternion.Euler(0, 180, 0));
            }
            if ((holding || _gesture == OfficeGesture.Typing) && _leftHand && _rightHand && _head)
            {
                float t = _gestureTime + (int)Role * .71f;
                float phrase = Mathf.Repeat(t, 3.8f);
                float burst = watching ? 0f : 1f - Mathf.SmoothStep(0f, 1f, (phrase - 1.9f) / .28f);
                Vector3 keys = _head.position - Vector3.up * .55f + forward * .34f;
                float leftTap = burst * Mathf.Max(0f, Mathf.Sin(t * 19f));
                float rightTap = burst * Mathf.Max(0f, Mathf.Sin(t * 23f + 1.8f));
                if (holding)
                {
                    blend = Mathf.SmoothStep(0f, 1f, _folioTime * 3f);
                    bool coach = Role == Floor2EmployeeRole.OfficeManager;
                    // Wrist offsets and local finger axes measured in the two
                    // rigs. The edge fits between the thumb and finger pads.
                    float span = coach ? .2296f : .1468f;
                    Vector3 grip = _head.position - Vector3.up * .345f + forward * .296f;
                    var slope = Quaternion.AngleAxis(-26f, right) * VisualRoot.rotation;
                    void Hold(Transform hand, int side, float tap)
                    {
                        Vector3 edge = right * side;
                        ReachWithHand(hand, grip + edge * span - Vector3.up * (.003f * tap), edge, blend);
                        var fingers = coach
                            ? Quaternion.LookRotation(new(.097f * side, .959f, .268f), new(-.214f * side, -.243f, .946f))
                            : Quaternion.LookRotation(new(.209f * side, .906f, -.369f), new(.029f * side, .372f, .928f));
                        hand.rotation = Quaternion.Slerp(hand.rotation, slope * fingers, blend);
                    }
                    Hold(_leftHand, -1, leftTap);
                    Hold(_rightHand, 1, rightTap);
                    if (!_slate.activeSelf && blend > .9f) _slate.SetActive(true);
                    Vector3 centre = (_leftHand.position + _rightHand.position) * .5f;
                    var offset = new Vector3(0, coach ? .056f : .0985f, coach ? .117f : .0765f);
                    var gripAngle = Quaternion.Euler(coach ? 10.6f : -6.2f, 0, 0);
                    _slate.transform.SetPositionAndRotation(centre + slope * offset, slope * gripAngle);
                }
                else
                {
                    ReachWithHand(_leftHand, keys - right * .11f - Vector3.up * (.045f * leftTap), -right, blend);
                    ReachWithHand(_rightHand, keys + right * .11f - Vector3.up * (.045f * rightTap), right, blend);
                }
                // The authored idle keys the head every frame, before this pass.
                if (!watching) _head.rotation = Quaternion.AngleAxis((3f + 7f * burst) * blend, right) * _head.rotation;
            }
        }

        private static void ReachWithHand(Transform hand, Vector3 target, Vector3 outward, float blend)
        {
            // Two-link reach keeps the wrist on its target without stretching the skinned mesh.
            var elbow = hand.parent;
            var shoulder = elbow ? elbow.parent : null;
            if (!shoulder) return;
            float upper = Vector3.Distance(shoulder.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, hand.position);
            Vector3 reach = target - shoulder.position;
            if (upper < .01f || lower < .01f || reach.sqrMagnitude < .0001f) return;
            Vector3 axis = reach.normalized;
            float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + .001f, upper + lower - .001f);
            float along = (upper * upper - lower * lower + length * length) / (2f * length);
            Vector3 bend = Vector3.ProjectOnPlane(Vector3.down + outward * .45f, axis).normalized;
            Vector3 toElbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            var upperTurn = Quaternion.FromToRotation(elbow.position - shoulder.position, toElbow);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, upperTurn, blend) * shoulder.rotation;
            var lowerTurn = Quaternion.FromToRotation(hand.position - elbow.position, shoulder.position + axis * length - elbow.position);
            elbow.rotation = Quaternion.Slerp(Quaternion.identity, lowerTurn, blend) * elbow.rotation;
        }

        private void ClearOfficePose()
        {
            _stride?.Reset();
            ClearRecoil();
            if (_coffeeCup) _coffeeCup.SetActive(false);
            if (_slate) _slate.SetActive(false);
            _lastPose = OfficeGesture.None;
            _folioTime = 0f;
            _gesture = OfficeGesture.None;
            _gestureTime = _nextStartle = 0f;
            _armedPass = false;
        }
        private void OnDisable() => ClearOfficePose();
        private void OnDestroy() => _leadSkin?.Dispose();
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
            Resolved = true;
            Floor2Director.Instance.RegisterEmployee(Role);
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
