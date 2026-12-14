using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Soul
{
    public enum InternDroneState
    {
        FollowPlayer,
        MovingToCoder,
        HaulingToDesk,
        HaulingToVeronika,
        HighlightingTarget
    }

    /// <summary>
    /// Solo-play companion robot trolley «Стажёр» (Bosco-inspired helper for 1P):
    /// - Auto-spawns via RuntimeInitializeOnLoadMethod when playing solo (1P) and hides whenever a co-op partner connects.
    /// - Procedural URP Lit 3D office trolley with spinning caster wheels, CRT monitor face, rotating amber beacon, and antenna.
    /// - Follows the player, highlights nearest P1 outage / elevator panel / rare coder, and hauls subdued coders to
    ///   an open Open-Space desk or Veronika on [X].
    /// </summary>
    public sealed class InternDroneCompanion : MonoBehaviour
    {
        public static InternDroneCompanion Instance { get; private set; }

        [Header("Movement & Ranges")]
        public float FollowSpeed = 5.6f;
        public float HaulSpeed = 6.8f;
        public float FollowDistance = 2.25f;
        public float FollowSideOffset = 1.15f;
        public float CommandSearchRadius = 18f;
        public float PoiScanRadius = 28f;

        public InternDroneState State { get; private set; } = InternDroneState.FollowPlayer;
        public bool IsActiveInSolo { get; private set; }
        public bool IsHaulingCoder => _carriedCoder != null &&
            (State == InternDroneState.HaulingToDesk || State == InternDroneState.HaulingToVeronika);

        [Serializable]
        public struct SavedDelivery
        {
            public InternDroneState State;
            public Vector3 Position;
            public float Yaw;
            public string DeskKey;

            public bool IsHauling => State is InternDroneState.HaulingToDesk or InternDroneState.HaulingToVeronika;
        }

        internal SavedDelivery CaptureDelivery(VibeCoderNPC npc)
        {
            bool collecting = State == InternDroneState.MovingToCoder && _targetCoder == npc && npc.State == CoderAIState.Subdued;
            if (!collecting && !(IsHaulingCoder && _carriedCoder == npc && npc.State == CoderAIState.Carried))
                return default;

            return new SavedDelivery {
                State = State, Position = transform.position, Yaw = transform.eulerAngles.y,
                DeskKey = _targetDesk ? _targetDesk.SaveKey : null
            };
        }

        internal bool TryRestoreDelivery(VibeCoderNPC npc, SavedDelivery delivery)
        {
            var coop = LanCoopSession.Instance;
            if (!isActiveAndEnabled || !npc || _carriedCoder || _targetCoder ||
                GameStateManager.Instance.CurrentFloor != 1 || (coop && coop.ConnectedPlayerCount > 1) ||
                (!delivery.IsHauling && delivery.State != InternDroneState.MovingToCoder) ||
                !float.IsFinite(delivery.Position.sqrMagnitude) || !float.IsFinite(delivery.Yaw))
                return false;

            transform.SetPositionAndRotation(delivery.Position, Quaternion.Euler(0f, delivery.Yaw, 0f));
            ResetMotion();
            State = delivery.State;
            if (delivery.IsHauling) AttachCargo(npc);
            else _targetCoder = npc;

            // Normal routing checks whether the saved destination is still free on the first tick.
            _targetDesk = null;
            if (State != InternDroneState.HaulingToVeronika && !string.IsNullOrEmpty(delivery.DeskKey))
            {
                foreach (var desk in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
                {
                    if (desk.Kind != StationKind.GalleyWorkstation || desk.SaveKey != delivery.DeskKey) continue;
                    _targetDesk = desk;
                    break;
                }
            }
            return true;
        }

        public string CurrentStatusLabel
        {
            get
            {
                return State switch
                {
                    InternDroneState.MovingToCoder => LocalizationDB.T("СТАЖЁР: ЗАБИРАЮ КАДРА", "INTERN: PICKING UP CODER"),
                    InternDroneState.HaulingToDesk => LocalizationDB.T("СТАЖЁР: ВЕЗУ В ОПЕНСПЕЙС", "INTERN: HAULING TO DESK"),
                    InternDroneState.HaulingToVeronika => LocalizationDB.T("СТАЖЁР: ВЕЗУ К ВЕРОНИКЕ", "INTERN: HAULING TO VERONIKA"),
                    InternDroneState.HighlightingTarget => LocalizationDB.T("СТАЖЁР: ПОДСВЕТКА ЦЕЛИ", "INTERN: HIGHLIGHTING POI"),
                    _ => LocalizationDB.T("СТАЖЁР: ГОТОВ [X]", "INTERN: READY [X]")
                };
            }
        }

        private GameObject _visualRoot;
        private Transform _sprungBody;
        private Transform _headPivot;
        private Transform _leftEye;
        private Transform _rightEye;
        private Transform _beaconSpinner;
        private Transform _antennaTip;
        private Transform _cargoMount;
        private Transform _clampLeft;
        private Transform _clampRight;
        private readonly List<Transform> _wheels = new List<Transform>(4);
        private Light _beaconLight;
        private Material _eyeMaterial;
        private Material _visorGlass;
        private Color _lastVisorTint;
        private float _combatAlert;
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private Material _beaconDomeMat;
        private TextMesh _statusLabel;
        private string _displayedStatus;

        // World POI highlight marker
        private GameObject _poiMarkerRoot;
        private Transform _poiRing;
        private LineRenderer _floorOutline;
        private Transform _poiBeam;
        private Light _poiLight;
        private Material _poiMat;

        private VibeCoderNPC _targetCoder;
        private VibeCoderNPC _carriedCoder;
        private InteractableStation _targetDesk;
        private Transform _highlightedPoi;
        private string _highlightedPoiLabel;
        private bool _highlightedPoiIsP1;
        private bool _lastMarkerWasP1;

        private float _poiScanTimer;
        private float _highlightHoldTimer;
        private float _blinkTimer = 2.4f;
        private float _saluteSpinTimer;
        private Vector3 _lastPosition;
        private float _lastYaw;
        private float _bankDegrees;
        private float _bankVelocity;
        private Vector3 _followVelocity;
        private bool _wasSoloVisible;
        private readonly List<Material> _ownedMaterials = new List<Material>();
        private static StudioAudioSystem AudibleSfx =>
            AudioListener.volume > 0f && !AudioListener.pause ? StudioAudioSystem.Instance : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var host = new GameObject("InternDroneCompanion_Soul");
            DontDestroyOnLoad(host);
            host.AddComponent<InternDroneCompanion>();
        }

        public bool IsNearPlayer(float radius = 6f)
        {
            if (!IsActiveInSolo || _visualRoot == null || !_visualRoot.activeInHierarchy) return false;
            var player = PlayerFPSController.Instance;
            if (player == null) return false;
            return Vector3.Distance(transform.position, player.transform.position) <= radius;
        }

        public void TriggerHappySpin()
        {
            if (!IsActiveInSolo) return;
            _saluteSpinTimer = 0.85f;
            AudibleSfx?.PlaySfxAtPoint("radio_chirp", transform.position, 0.55f, 1.38f);
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildProceduralVisuals();
            BuildPoiMarker();
            SetVisualsVisible(false);
        }

        private void OnEnable()
        {
            if (Instance == this) SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ResetMissionState();
        }

        private void OnDestroy()
        {
            if (_visualRoot != null) Destroy(_visualRoot);
            if (_poiMarkerRoot != null) Destroy(_poiMarkerRoot);
            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) Destroy(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            ResetMissionState();
        }

        private void ResetMissionState()
        {
            ReleaseCarriedCoderSafely();
            _targetCoder = null;
            _targetDesk = null;
            _highlightedPoi = null;
            _highlightedPoiLabel = null;
            _highlightedPoiIsP1 = false;
            _highlightHoldTimer = 0f;
            _saluteSpinTimer = 0f;
            _combatAlert = 0f;
            if (_visualRoot != null) _visualRoot.transform.localRotation = Quaternion.identity;
            _poiScanTimer = 0f;
            IsActiveInSolo = false;
            _wasSoloVisible = false;
            State = InternDroneState.FollowPlayer;
            SetVisualsVisible(false);
        }

        private void LateUpdate()
        {
            // The new floor starts behind closed doors. Its player anchor is not yet a
            // valid follow target; wait until the passenger is actually in the hall.
            if (CampaignLiftTransition.IsActive)
            {
                IsActiveInSolo = false;
                if (_wasSoloVisible)
                {
                    SetVisualsVisible(false);
                    _wasSoloVisible = false;
                }
                return;
            }
            var gsm = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            var coop = LanCoopSession.Instance;
            bool solo = gsm != null && player != null && (coop == null || coop.ConnectedPlayerCount <= 1);
            IsActiveInSolo = solo && gsm.CurrentScreen == GameScreen.Playing;

            if (!IsActiveInSolo)
            {
                // Keep the mission and cargo throughout the pause stack, not when leaving the shift.
                if (solo && Time.timeScale == 0f && (gsm.CurrentScreen is GameScreen.Pause or
                    GameScreen.Settings or GameScreen.Wardrobe or GameScreen.CoopLobby))
                    return;
                if (_wasSoloVisible)
                {
                    ResetMissionState();
                }
                return;
            }

            if (!_wasSoloVisible)
            {
                if (State == InternDroneState.FollowPlayer) SnapNearPlayer(player.transform);
                SetVisualsVisible(true);
                _wasSoloVisible = true;
            }

            if (GameInput.GetKeyDown(KeyCode.X))
            {
                HandleCommandKey(player, gsm);
            }

            UpdateDroneBehavior(player, gsm, Time.deltaTime);
            UpdatePoiScanner(player, gsm, Time.deltaTime);
            UpdateProceduralAnimation(player, Time.deltaTime);
            KeepCarriedCoderOnTray();
        }

        private Vector3 FollowPosition(Transform player)
        {
            var playerPos = player.position;
            var target = playerPos - player.forward * FollowDistance + player.right * FollowSideOffset;
            // Keep the trolley clear of the landing doors even when the player backs up.
            if (GameStateManager.Instance && GameStateManager.Instance.CurrentFloor > 1 && Mathf.Abs(target.x) < 2)
                target.z = Mathf.Min(target.z, 21.3f);
            if (SceneManager.GetActiveScene().name == "Floor2_HR" &&
                ((playerPos.x < -3.9f && playerPos.z > -14.2f && playerPos.z < -5.8f) ||
                 (target.x < -3.9f && target.z > -14.2f && target.z < -5.8f)))
            {
                return new Vector3(-2.4f, target.y, -10.0f);
            }
            return target;
        }

        private void SnapNearPlayer(Transform playerTf)
        {
            Vector3 desired = FollowPosition(playerTf);
            desired.y = ResolveGroundY(desired, playerTf.position.y);
            transform.position = desired;
            Vector3 flatForward = new Vector3(playerTf.forward.x, 0f, playerTf.forward.z);
            if (IsValidLookDirection(flatForward)) transform.rotation = Quaternion.LookRotation(flatForward);
            ResetMotion();
        }

        private void ResetMotion()
        {
            _followVelocity = Vector3.zero;
            _lastPosition = transform.position;
            _lastYaw = transform.eulerAngles.y;
            _bankDegrees = 0f;
            _bankVelocity = 0f;
            _sprungBody.localRotation = Quaternion.identity;
        }

        private void HandleCommandKey(PlayerFPSController player, GameStateManager gsm)
        {
            // 1. Already hauling a coder: toggle destination between Open-Space Desk and Veronika
            if (_carriedCoder != null)
            {
                if (State == InternDroneState.HaulingToDesk && VeronikaBoothController.Instance != null)
                {
                    _targetDesk = null;
                    State = InternDroneState.HaulingToVeronika;
                    AudibleSfx?.PlaySfx("radio_chirp", 0.7f, 1.25f);
                    gsm.RequestBanner(LocalizationDB.T(
                        "Стажёр [X]: Принял! Перенаправляю кадра к Веронике на Вайб-Чек.",
                        "Intern [X]: Copy! Rerouting coder to Veronika for Vibe Check."), 2.6f);
                    return;
                }

                var freeDesk = FindNearestFreeDesk(transform.position);
                if (freeDesk != null)
                {
                    _targetDesk = freeDesk;
                    State = InternDroneState.HaulingToDesk;
                    AudibleSfx?.PlaySfx("radio_chirp", 0.7f, 1.15f);
                    gsm.RequestBanner(LocalizationDB.T(
                        "Стажёр [X]: Принял! Везу кадра к свободному креслу Опенспейса.",
                        "Intern [X]: Copy! Hauling coder to an open Open-Space desk."), 2.6f);
                }
                // No alternate destination: keep this delivery rather than abandoning its cargo.
                return;
            }

            // 2. Look for a subdued coder (aimed-at first, otherwise nearest within radius)
            VibeCoderNPC subdued = FindBestSubduedCoder(player);
            if (subdued != null)
            {
                _targetCoder = subdued;
                _targetDesk = FindNearestFreeDesk(subdued.transform.position);
                State = InternDroneState.MovingToCoder;
                AudibleSfx?.PlaySfx("radio_chirp", 0.78f, 1.3f);

                string dest = _targetDesk != null
                    ? LocalizationDB.T("в Опенспейс", "to Open-Space")
                    : LocalizationDB.T("к Веронике", "to Veronika");
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Стажёр [X]: Забираю оглушённого кадра и везу {0}!",
                    "Intern [X]: Picking up subdued coder and hauling {0}!", dest), 2.8f);
                return;
            }

            // 3. No subdued coder found: scan & actively ping the top priority POI
            if (TryFindPriorityPoi(player.transform.position, gsm, out Transform poi, out string poiLabel, out bool isP1))
            {
                _highlightedPoi = poi;
                _highlightedPoiLabel = poiLabel;
                _highlightedPoiIsP1 = isP1;
                _highlightHoldTimer = 8f;
                State = InternDroneState.HighlightingTarget;
                AudibleSfx?.PlaySfx("radio_chirp", 0.75f, isP1 ? 0.92f : 1.22f);
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Стажёр [X]: Подсветил цель — {0}",
                    "Intern [X]: Highlighted target — {0}", poiLabel), 3.0f);
                return;
            }

            // 4. Recall to player
            State = InternDroneState.FollowPlayer;
            _highlightHoldTimer = 0f;
            AudibleSfx?.PlaySfx("radio_chirp", 0.65f, 1.05f);
            gsm.RequestBanner(LocalizationDB.T(
                "Стажёр [X]: Оглушённых кадров рядом нет — иду за тобой!",
                "Intern [X]: No subdued coders nearby — following you!"), 2.3f);
        }

        private void UpdateDroneBehavior(PlayerFPSController player, GameStateManager gsm, float dt)
        {
            if (dt <= 0f) return;
            if (State != InternDroneState.FollowPlayer) _followVelocity = Vector3.zero;
            switch (State)
            {
                case InternDroneState.MovingToCoder:
                    if (_targetCoder == null || !_targetCoder.gameObject.activeInHierarchy || _targetCoder.State != CoderAIState.Subdued)
                    {
                        _targetCoder = null;
                        State = InternDroneState.FollowPlayer;
                        return;
                    }

                    Vector3 coderPos = _targetCoder.transform.position;
                    if (MoveTowardsFlat(coderPos, HaulSpeed, 1.05f, dt))
                    {
                        PickUpCoder(_targetCoder, gsm);
                    }
                    break;

                case InternDroneState.HaulingToDesk:
                    if (_carriedCoder == null || !_carriedCoder.gameObject.activeInHierarchy)
                    {
                        ReleaseCarriedCoderSafely();
                        State = InternDroneState.FollowPlayer;
                        return;
                    }

                    if (_targetDesk == null || _targetDesk.IsOccupied)
                    {
                        _targetDesk = FindNearestFreeDesk(transform.position);
                        if (_targetDesk == null)
                        {
                            if (VeronikaBoothController.Instance != null)
                            {
                                State = InternDroneState.HaulingToVeronika;
                                return;
                            }
                            ReleaseCarriedCoderSafely();
                            State = InternDroneState.FollowPlayer;
                            return;
                        }
                    }

                    if (MoveTowardsFlat(_targetDesk.transform.position, HaulSpeed, 1.45f, dt))
                    {
                        DeliverCoderToDesk(_targetDesk, gsm);
                    }
                    break;

                case InternDroneState.HaulingToVeronika:
                    if (_carriedCoder == null || !_carriedCoder.gameObject.activeInHierarchy)
                    {
                        ReleaseCarriedCoderSafely();
                        State = InternDroneState.FollowPlayer;
                        return;
                    }

                    var veronika = VeronikaBoothController.Instance;
                    if (veronika == null)
                    {
                        ReleaseCarriedCoderSafely();
                        State = InternDroneState.FollowPlayer;
                        return;
                    }

                    if (MoveTowardsFlat(veronika.transform.position, HaulSpeed, 2.3f, dt))
                    {
                        DeliverCoderToVeronika(veronika, gsm);
                    }
                    break;

                case InternDroneState.HighlightingTarget:
                    _highlightHoldTimer -= dt;
                    if (_highlightedPoi == null || !_highlightedPoi.gameObject.activeInHierarchy || _highlightHoldTimer <= 0f)
                    {
                        State = InternDroneState.FollowPlayer;
                        return;
                    }

                    // Hover partway between player and POI so the player can see both drone and beacon
                    Vector3 toPoi = _highlightedPoi.position - player.transform.position;
                    Vector3 flatDir = new Vector3(toPoi.x, 0f, toPoi.z);
                    float dist = flatDir.magnitude;
                    Vector3 vantage = dist > 4.5f
                        ? player.transform.position + flatDir.normalized * Mathf.Min(dist - 2.2f, 6.5f)
                        : _highlightedPoi.position - flatDir.normalized * 1.6f;
                    MoveTowardsFlat(vantage, FollowSpeed * 1.1f, 0.45f, dt);
                    LookAtFlat(_highlightedPoi.position, dt * 8f);
                    break;

                default:
                    Vector3 desired = FollowPosition(player.transform);
                    float distToPlayer = Vector3.Distance(
                        new Vector3(transform.position.x, 0f, transform.position.z),
                        new Vector3(player.transform.position.x, 0f, player.transform.position.z));

                    if (distToPlayer > 18f)
                    {
                        SnapNearPlayer(player.transform);
                    }
                    else
                    {
                        var current = transform.position;
                        desired.y = current.y;
                        float catchUp = Mathf.InverseLerp(6f, 10f, distToPlayer);
                        float speed = FollowSpeed * Mathf.Lerp(1f, 1.45f, catchUp);
                        Vector3 next = Vector3.SmoothDamp(current, desired, ref _followVelocity, 0.22f, speed, dt);
                        if (gsm.CurrentFloor == 1) SteerAroundPlayer(player.transform, desired, ref next, dt);
                        next.y = Mathf.Lerp(current.y, ResolveGroundY(next, player.transform.position.y), 1f - Mathf.Exp(-10f * dt));
                        transform.position = next;
                        if (_followVelocity.sqrMagnitude > 0.04f)
                            LookAtFlat(next + _followVelocity, 1f - Mathf.Exp(-9f * dt));
                    }
                    break;
            }
        }

        // A quick turn while delivering a hire puts the new follow point behind
        // the player. A straight line to it takes the trolley through the camera.
        private void SteerAroundPlayer(Transform player, Vector3 desired, ref Vector3 next, float dt)
        {
            const float clearance = 1.48f;
            Vector3 offset = next - player.position;
            offset.y = 0f;
            if (offset.sqrMagnitude >= clearance * clearance) return;
            Vector3 normal = offset.sqrMagnitude > .0001f ? offset.normalized : player.right;
            Vector3 tangent = Vector3.Cross(Vector3.up, normal);
            if (Vector3.Dot(desired - next, tangent) < 0f) tangent = -tangent;
            // Glide around the personal space arc. Remove only inward velocity.
            float inward = Mathf.Min(0f, Vector3.Dot(_followVelocity, normal));
            _followVelocity -= inward * normal;
            var arc = normal * clearance + tangent * (-inward * dt);
            next += arc.normalized * clearance - offset;
        }

        private void AttachCargo(VibeCoderNPC coder)
        {
            _carriedCoder = coder;
            _targetCoder = null;
            coder.State = CoderAIState.Carried;

            var cols = coder.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }
        }

        private void PickUpCoder(VibeCoderNPC coder, GameStateManager gsm)
        {
            AttachCargo(coder);
            _targetDesk = FindNearestFreeDesk(transform.position);
            if (_targetDesk != null)
            {
                State = InternDroneState.HaulingToDesk;
            }
            else if (VeronikaBoothController.Instance != null)
            {
                State = InternDroneState.HaulingToVeronika;
            }
            else
            {
                ReleaseCarriedCoderSafely();
                State = InternDroneState.FollowPlayer;
                return;
            }

            AudibleSfx?.PlaySfxAtPoint("case_tick", transform.position, 0.75f, 1.2f);
        }

        private void KeepCarriedCoderOnTray()
        {
            if (_carriedCoder == null || _cargoMount == null) return;
            _carriedCoder.transform.SetPositionAndRotation(_cargoMount.position, _cargoMount.rotation);
        }

        private void DeliverCoderToDesk(InteractableStation desk, GameStateManager gsm)
        {
            var coder = _carriedCoder;
            _carriedCoder = null;
            _targetDesk = null;
            State = InternDroneState.FollowPlayer;

            if (coder == null || desk == null || gsm == null) return;

            var cols = coder.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = true;
            }

            desk.SeatCoder(coder);
            gsm.SeatedCodersCount++;
            gsm.OnCoderHandled(coder.Species, false);
            gsm.AddCash(75, LocalizationDB.FormatT(
                "Стажёр посадил кадра в Опенспейс (+{0}% к выплатам)",
                "Intern seated coder in Open-Space (+{0}% payouts)", gsm.SeatedCodersCount * 10));
            AudibleSfx?.PlaySfx("slot_win_fanfare", 0.75f, 1.08f);
            if (gsm.Onboarding == OnboardingStep.SeatFirstGalley) gsm.AdvanceOnboarding(OnboardingStep.Done);
        }

        private void DeliverCoderToVeronika(VeronikaBoothController veronika, GameStateManager gsm)
        {
            var coder = _carriedCoder;
            _carriedCoder = null;
            State = InternDroneState.FollowPlayer;

            if (coder == null || veronika == null || gsm == null) return;

            // Safely hand off to Veronika without clobbering a coder already carried by the player.
            if (gsm.CarriedCoder == null)
            {
                gsm.CarriedCoder = coder;
                veronika.Interact(gameObject);
            }
            else
            {
                int bounty = Mathf.Max(40, Mathf.RoundToInt(coder.Species.Bounty * gsm.CashMultiplier * (coder.IsShiny ? 1.5f : 1f)));
                gsm.TotalCodersSoldToHr++;
                if (coder.IsShiny) gsm.ShinyCodersCaught++;
                gsm.OnCoderHandled(coder.Species, true);
                gsm.AddCash(bounty, LocalizationDB.T(
                    "Стажёр сдал кадра Веронике",
                    "Intern turned in coder to Veronika"));
                AudibleSfx?.PlaySfx("slot_win_fanfare", 0.8f, 1.05f);
                Destroy(coder.gameObject);
            }
        }

        private void ReleaseCarriedCoderSafely()
        {
            var coder = _carriedCoder;
            _carriedCoder = null;
            if (coder != null) coder.DropFromCarry(transform.position + transform.forward * 0.9f);
        }

        private bool MoveTowardsFlat(Vector3 targetPos, float speed, float stopRadius, float dt)
        {
            Vector3 current = transform.position;
            Vector3 flatDelta = new Vector3(targetPos.x - current.x, 0f, targetPos.z - current.z);
            float dist = flatDelta.magnitude;
            if (float.IsNaN(dist) || float.IsInfinity(dist)) return false;

            if (dist <= stopRadius)
            {
                float groundY = ResolveGroundY(current, targetPos.y);
                transform.position = new Vector3(current.x, Mathf.Lerp(current.y, groundY, dt * 8f), current.z);
                return true;
            }

            Vector3 dir = flatDelta / dist;
            float step = Mathf.Min(dist - stopRadius * 0.5f, speed * dt);
            Vector3 next = current + dir * Mathf.Max(0f, step);
            next.y = Mathf.Lerp(current.y, ResolveGroundY(next, targetPos.y), dt * 10f);
            transform.position = next;

            LookAtFlat(targetPos, dt * 9f);
            return false;
        }

        private void LookAtFlat(Vector3 worldPos, float lerpFactor)
        {
            Vector3 dir = new Vector3(worldPos.x - transform.position.x, 0f, worldPos.z - transform.position.z);
            if (IsValidLookDirection(dir))
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(lerpFactor));
            }
        }

        private static bool IsValidLookDirection(Vector3 direction)
        {
            float lengthSquared = direction.sqrMagnitude;
            return lengthSquared > 0.001f && !float.IsInfinity(lengthSquared);
        }

        private float ResolveGroundY(Vector3 pos, float fallbackY)
        {
            Vector3 origin = new Vector3(pos.x, fallbackY + 1.4f, pos.z);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 3.6f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider != null && !hit.collider.transform.IsChildOf(transform))
                {
                    return hit.point.y;
                }
            }
            return fallbackY;
        }

        private void UpdatePoiScanner(PlayerFPSController player, GameStateManager gsm, float dt)
        {
            // The same space carries the Agent's floor warnings. Never draw a
            // loot beacon through them, even if a mark predates the encounter.
            if (gsm.CurrentFloor == 1 && ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive)
            {
                if (State == InternDroneState.HighlightingTarget) State = InternDroneState.FollowPlayer;
                _highlightedPoi = null;
                _highlightedPoiLabel = null;
                _highlightedPoiIsP1 = false;
                _poiScanTimer = 0f;
                if (_poiMarkerRoot && _poiMarkerRoot.activeSelf) _poiMarkerRoot.SetActive(false);
                return;
            }
            _poiScanTimer -= dt;
            if (_poiScanTimer <= 0f)
            {
                _poiScanTimer = 0.65f;
                if (State != InternDroneState.HighlightingTarget)
                {
                    if (TryFindPriorityPoi(player.transform.position, gsm, out Transform poi, out string label, out bool isP1))
                    {
                        _highlightedPoi = poi;
                        _highlightedPoiLabel = label;
                        _highlightedPoiIsP1 = isP1;
                    }
                    else
                    {
                        _highlightedPoi = null;
                        _highlightedPoiLabel = null;
                        _highlightedPoiIsP1 = false;
                    }
                }
            }

            bool showMarker = _highlightedPoi != null && _highlightedPoi.gameObject.activeInHierarchy && !IsHaulingCoder;
            if (_poiMarkerRoot != null)
            {
                bool wasVisible = _poiMarkerRoot.activeSelf;
                if (showMarker != wasVisible) _poiMarkerRoot.SetActive(showMarker);
                if (showMarker)
                {
                    Vector3 p = _highlightedPoi.position;
                    bool lobby = gsm.CurrentFloor == 1;
                    _poiMarkerRoot.transform.position = new Vector3(p.x, lobby ? .046f : p.y + .08f, p.z);
                    _floorOutline.enabled = lobby;
                    if (_poiRing.gameObject.activeSelf == lobby) _poiRing.gameObject.SetActive(!lobby);
                    if (_poiBeam.gameObject.activeSelf == lobby) _poiBeam.gameObject.SetActive(!lobby);
                    float pulse = 1f + Mathf.Sin(Time.time * 4.5f) * 0.14f;
                    if (lobby)
                        _floorOutline.transform.localScale = Vector3.one * (.8f + .2f * pulse);
                    else if (_poiRing != null)
                    {
                        _poiRing.localScale = new Vector3(1.1f * pulse, 0.04f, 1.1f * pulse);
                        _poiRing.Rotate(0f, 55f * dt, 0f, Space.Self);
                    }
                    if (!lobby && _poiBeam != null)
                    {
                        _poiBeam.localScale = new Vector3(0.08f, 1.6f + Mathf.Sin(Time.time * 3f) * 0.2f, 0.08f);
                    }
                    if (!wasVisible || _lastMarkerWasP1 != _highlightedPoiIsP1)
                    {
                        _lastMarkerWasP1 = _highlightedPoiIsP1;
                        Color c = _highlightedPoiIsP1 ? new Color(1f, 0.24f, 0.18f) : new Color(0.25f, 0.92f, 1f);
                        if (_poiMat != null) SetMaterialColor(_poiMat, c, c * 2.2f);
                        if (_poiLight != null) _poiLight.color = c;
                    }
                    if (_poiLight != null)
                    {
                        _poiLight.enabled = !lobby;
                        _poiLight.intensity = 1.6f + Mathf.Sin(Time.time * 6f) * 0.6f;
                    }
                }
            }
        }

        private bool TryFindPriorityPoi(Vector3 playerPos, GameStateManager gsm, out Transform best, out string label, out bool isP1)
        {
            best = null;
            label = null;
            isP1 = false;
            if (gsm == null || (gsm.CurrentFloor == 1 && ElevatorBossController.Instance &&
                ElevatorBossController.Instance.IsActive)) return false;

            var stations = gsm.InOutage || !gsm.ElevatorRepaired
                ? FindObjectsByType<InteractableStation>(FindObjectsSortMode.None)
                : Array.Empty<InteractableStation>();

            // Priority 1: Active P1 Outage (ServerRack or BugTerminal)
            if (gsm.InOutage)
            {
                float bestDist = PoiScanRadius;
                for (int i = 0; i < stations.Length; i++)
                {
                    var st = stations[i];
                    if (st == null) continue;
                    if (st.Kind != StationKind.ServerRack && st.Kind != StationKind.BugTerminal) continue;
                    float d = Vector3.Distance(playerPos, st.transform.position);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        best = st.transform;
                        label = LocalizationDB.T("АВАРИЯ P1 — Серверная", "P1 OUTAGE — Server Rack");
                        isP1 = true;
                    }
                }
                if (best != null) return true;
            }

            // Priority 2: Unrepaired North Elevator Panel (if player can solder it or is close)
            if (!gsm.ElevatorRepaired)
            {
                for (int i = 0; i < stations.Length; i++)
                {
                    var st = stations[i];
                    if (st == null || st.Kind != StationKind.NorthElevatorPanel) continue;
                    float d = Vector3.Distance(playerPos, st.transform.position);
                    if (d < PoiScanRadius && gsm.NorthUnlocked)
                    {
                        best = st.transform;
                        label = LocalizationDB.T("Щиток Северного лифта", "North Elevator Panel");
                        isP1 = false;
                        return true;
                    }
                }
            }

            // Priority 3: Nearest Rare/Epic/Legendary/Shiny VibeCoder
            var coders = FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            float bestCoderDist = PoiScanRadius;
            for (int i = 0; i < coders.Length; i++)
            {
                var c = coders[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (gsm.CurrentFloor == 1 && (c.IsEnforcer || c.IsGuru)) continue;
                if (c.State == CoderAIState.SeatedAtDesk || c.State == CoderAIState.Carried) continue;
                bool valuable = c.IsShiny || c.Species.Rarity == VibeCoderRarity.Rare ||
                    c.Species.Rarity == VibeCoderRarity.Epic || c.Species.Rarity == VibeCoderRarity.Legendary ||
                    c.Species.Rarity == VibeCoderRarity.Elite;
                if (!valuable) continue;

                float d = Vector3.Distance(playerPos, c.transform.position);
                if (d < bestCoderDist)
                {
                    bestCoderDist = d;
                    best = c.transform;
                    label = c.IsShiny
                        ? LocalizationDB.T("Шайни-кодер!", "Shiny Vibe Coder!")
                        : LocalizationDB.T("Редкий вайб-кодер", "Rare Vibe Coder");
                    isP1 = false;
                }
            }

            return best != null;
        }

        private VibeCoderNPC FindBestSubduedCoder(PlayerFPSController player)
        {
            var coders = FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None);
            Camera cam = player.PlayerCamera;
            VibeCoderNPC best = null;
            float bestScore = float.MaxValue;

            for (int i = 0; i < coders.Length; i++)
            {
                var c = coders[i];
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                if (c.State != CoderAIState.Subdued) continue;
                if (GameStateManager.Instance != null && ReferenceEquals(GameStateManager.Instance.CarriedCoder, c)) continue;

                float dist = Vector3.Distance(player.transform.position, c.transform.position);
                if (dist > CommandSearchRadius) continue;

                float score = dist;
                if (cam != null)
                {
                    Vector3 dir = (c.transform.position + Vector3.up * 0.7f - cam.transform.position).normalized;
                    float dot = Vector3.Dot(cam.transform.forward, dir);
                    if (dot > 0.85f) score *= 0.35f; // Strong preference for coder under crosshair
                }

                if (score < bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }

            return best;
        }

        private InteractableStation FindNearestFreeDesk(Vector3 origin)
        {
            var stations = FindObjectsByType<InteractableStation>(FindObjectsSortMode.None);
            InteractableStation best = null;
            float bestDist = float.MaxValue;

            for (int i = 0; i < stations.Length; i++)
            {
                var st = stations[i];
                if (st == null || st.Kind != StationKind.GalleyWorkstation || st.IsOccupied) continue;
                float d = Vector3.Distance(origin, st.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = st;
                }
            }

            return best;
        }

        private void UpdateProceduralAnimation(PlayerFPSController player, float dt)
        {
            if (_visualRoot == null || dt <= 0f) return;

            // Only the sprung chassis leans; wheels stay on the floor and the label stays level.
            Vector3 delta = transform.position - _lastPosition;
            _lastPosition = transform.position;
            float travel = new Vector2(delta.x, delta.z).magnitude;
            float yaw = transform.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(_lastYaw, yaw) / dt;
            _lastYaw = yaw;
            float speedWeight = Mathf.Clamp01(travel / (3.5f * dt));
            float targetBank = Mathf.Clamp(-0.085f * yawRate, -9f, 9f) * speedWeight;
            _bankDegrees = Mathf.SmoothDamp(_bankDegrees, targetBank, ref _bankVelocity, 0.12f, Mathf.Infinity, dt);
            _sprungBody.localRotation = Quaternion.Euler(0f, 0f, _bankDegrees);

            float wheelDeg = travel * Mathf.Rad2Deg / 0.075f;
            for (int i = 0; i < _wheels.Count; i++)
            {
                if (_wheels[i] != null) _wheels[i].Rotate(0f, -wheelDeg, 0f, Space.Self);
            }

            // Happy salute spin when the player triggers the sync ritual.
            if (_saluteSpinTimer > 0f)
            {
                float spinTime = Mathf.Min(dt, _saluteSpinTimer);
                _saluteSpinTimer -= spinTime;
                _visualRoot.transform.Rotate(0f, 480f * spinTime, 0f, Space.Self);
            }
            else
            {
                _visualRoot.transform.localRotation = Quaternion.Slerp(_visualRoot.transform.localRotation, Quaternion.identity, dt * 8f);
            }

            // Rotating emergency beacon
            if (_beaconSpinner != null)
            {
                float spinRate = _highlightedPoiIsP1 ? 420f : (IsHaulingCoder ? 240f : 110f);
                _beaconSpinner.Rotate(0f, spinRate * dt, 0f, Space.Self);
            }

            // Gentle antenna bob
            if (_antennaTip != null)
            {
                float sway = Mathf.Sin(Time.time * 4.2f) * 0.03f;
                _antennaTip.localPosition = new Vector3(sway, 0.34f, 0f);
            }

            // Clamps close around cargo when hauling
            float clampAngle = IsHaulingCoder ? 18f : -22f;
            if (_clampLeft != null)
                _clampLeft.localRotation = Quaternion.Slerp(_clampLeft.localRotation, Quaternion.Euler(0f, clampAngle, 0f), dt * 8f);
            if (_clampRight != null)
                _clampRight.localRotation = Quaternion.Slerp(_clampRight.localRotation, Quaternion.Euler(0f, -clampAngle, 0f), dt * 8f);

            // CRT head looks toward POI or gently bobs
            if (_headPivot != null)
            {
                float bob = Mathf.Sin(Time.time * 3.1f) * 0.02f;
                _headPivot.localPosition = new Vector3(0f, 0.78f + bob, 0.06f);
            }

            UpdateVisor(player, dt);
            if (_beaconLight != null)
            {
                _beaconLight.color = _highlightedPoiIsP1 ? new Color(1f, 0.25f, 0.15f) : new Color(1f, 0.72f, 0.2f);
                _beaconLight.intensity = _highlightedPoiIsP1
                    ? 2.2f + Mathf.Sin(Time.time * 12f) * 0.9f
                    : 1.0f + Mathf.Sin(Time.time * 4f) * 0.35f;
            }

            // Floating status badge faces camera
            if (_statusLabel != null)
            {
                bool showTag = State != InternDroneState.FollowPlayer;
                if (_statusLabel.gameObject.activeSelf != showTag) _statusLabel.gameObject.SetActive(showTag);
                if (showTag)
                {
                    string status = CurrentStatusLabel;
                    if (_displayedStatus != status)
                    {
                        _displayedStatus = status;
                        _statusLabel.text = status;
                    }
                    var cam = Camera.main;
                    if (cam != null)
                    {
                        Vector3 viewDirection = _statusLabel.transform.position - cam.transform.position;
                        if (IsValidLookDirection(viewDirection))
                            _statusLabel.transform.rotation = Quaternion.LookRotation(viewDirection);
                    }
                }
            }
        }

        private void UpdateVisor(PlayerFPSController player, float dt)
        {
            bool combat = HasCombatSignal(player);
            _combatAlert = Mathf.MoveTowards(_combatAlert, combat ? 1f : 0f, dt * (combat ? 8f : 1.5f));
            Color status = _highlightedPoiIsP1 ? new Color(1f, 0.25f, 0.2f)
                : IsHaulingCoder ? new Color(0.28f, 0.96f, 0.52f)
                : State == InternDroneState.HighlightingTarget ? new Color(1f, 0.78f, 0.22f)
                : new Color(0.24f, 0.9f, 1f);
            Color tint = Color.Lerp(status, new Color(1f, 0.32f, 0.06f), _combatAlert);
            if (tint != _lastVisorTint)
            {
                _lastVisorTint = tint;
                if (_eyeMaterial != null) _eyeMaterial.color = tint;
                Color glass = Color.Lerp(Color.black, tint, 0.16f);
                SetMaterialColor(_visorGlass, glass, glass * 0.65f);
            }
            if (_eyeMaterial != null && _eyeMaterial.HasProperty(EmissionColorId))
            {
                float idleGlow = 1.55f + 0.25f * Mathf.Sin(Time.time * 2f);
                float warningGlow = 2.15f + 0.45f * Mathf.Sin(Time.time * 8f);
                _eyeMaterial.SetColor(EmissionColorId, tint * Mathf.Lerp(idleGlow, warningGlow, _combatAlert));
            }

            // Narrow the eyes under fire; the blink closes the eyes, not the antenna or mouth.
            _blinkTimer -= dt;
            if (_blinkTimer <= 0f) _blinkTimer = UnityEngine.Random.Range(2.4f, 5.2f);
            float eyeHeight = _blinkTimer < 0.11f ? 0.009f : Mathf.Lerp(0.055f, 0.026f, _combatAlert);
            _leftEye.localScale = _rightEye.localScale = new Vector3(0.075f, eyeHeight, 0.015f);
        }

        private static bool HasCombatSignal(PlayerFPSController player)
        {
            if (player.DamageIndicatorAlpha > 0f || (WeaponSystem.Instance?.HitmarkerAlpha ?? 0f) > 0f ||
                CampaignHud.Source?.BossActive == true || ElevatorBossController.Instance?.IsInCombat == true)
                return true;

            var threats = FloorThreatDirector.Instance;
            if (threats != null && (threats.RaidCount > 0 || (threats.Guru != null &&
                threats.Guru.State == CoderAIState.Combat && player.transform.position.x <= -9.6f)))
                return true;

            var coders = VibeCoderManager.Instance?.ActiveCoders;
            for (int i = 0; coders != null && i < coders.Count; i++)
            {
                var coder = coders[i];
                if (coder != null && coder.isActiveAndEnabled && coder.State == CoderAIState.Combat &&
                    (coder.transform.position - player.transform.position).sqrMagnitude <= 18f * 18f)
                    return true;
            }
            return false;
        }

        private void SetVisualsVisible(bool visible)
        {
            if (_visualRoot != null) _visualRoot.SetActive(visible);
            if (!visible && _poiMarkerRoot != null) _poiMarkerRoot.SetActive(false);
        }

        private void BuildProceduralVisuals()
        {
            _visualRoot = new GameObject("InternDrone_Visual");
            _visualRoot.transform.SetParent(transform, false);

            Material chassisMat = CreateUrpLitMaterial(new Color(0.76f, 0.74f, 0.67f), 0.15f, 0.42f); // 90s beige metal
            Material darkMetalMat = CreateUrpLitMaterial(new Color(0.18f, 0.20f, 0.23f), 0.65f, 0.55f);
            Material accentBlueMat = CreateUrpLitMaterial(new Color(0.14f, 0.46f, 0.76f), 0.25f, 0.55f);
            _visorGlass = CreateUrpLitMaterial(new Color(0.05f, 0.08f, 0.10f), 0.1f, 0.85f);
            Material rubberMat = CreateUrpLitMaterial(new Color(0.10f, 0.10f, 0.11f), 0.05f, 0.2f);
            _eyeMaterial = CreateUrpLitMaterial(new Color(0.24f, 0.9f, 1f), 0f, 0.9f, new Color(0.24f, 0.9f, 1f) * 2f);
            _beaconDomeMat = CreateUrpLitMaterial(new Color(1f, 0.62f, 0.12f), 0.1f, 0.85f, new Color(1f, 0.52f, 0.06f) * 1.4f);

            _sprungBody = new GameObject("SprungChassis").transform;
            _sprungBody.SetParent(_visualRoot.transform, false);

            // Lower rolling trolley tray
            CreatePart("LowerTray", PrimitiveType.Cube, _visualRoot.transform,
                new Vector3(0f, 0.18f, 0f), new Vector3(0.68f, 0.06f, 0.82f), Quaternion.identity, chassisMat);

            // Upper trolley shelf
            CreatePart("UpperTray", PrimitiveType.Cube, _sprungBody,
                new Vector3(0f, 0.52f, 0f), new Vector3(0.66f, 0.06f, 0.78f), Quaternion.identity, accentBlueMat);

            // 4 vertical corner struts
            float sx = 0.28f;
            float sz = 0.34f;
            CreatePart("StrutFL", PrimitiveType.Cylinder, _sprungBody, new Vector3(-sx, 0.36f, sz), new Vector3(0.04f, 0.19f, 0.04f), Quaternion.identity, darkMetalMat);
            CreatePart("StrutFR", PrimitiveType.Cylinder, _sprungBody, new Vector3(sx, 0.36f, sz), new Vector3(0.04f, 0.19f, 0.04f), Quaternion.identity, darkMetalMat);
            CreatePart("StrutBL", PrimitiveType.Cylinder, _sprungBody, new Vector3(-sx, 0.36f, -sz), new Vector3(0.04f, 0.19f, 0.04f), Quaternion.identity, darkMetalMat);
            CreatePart("StrutBR", PrimitiveType.Cylinder, _sprungBody, new Vector3(sx, 0.36f, -sz), new Vector3(0.04f, 0.19f, 0.04f), Quaternion.identity, darkMetalMat);

            // Rear push handle
            CreatePart("PushHandleL", PrimitiveType.Cylinder, _sprungBody, new Vector3(-0.26f, 0.68f, -0.37f), new Vector3(0.035f, 0.16f, 0.035f), Quaternion.Euler(-16f, 0f, 0f), darkMetalMat);
            CreatePart("PushHandleR", PrimitiveType.Cylinder, _sprungBody, new Vector3(0.26f, 0.68f, -0.37f), new Vector3(0.035f, 0.16f, 0.035f), Quaternion.Euler(-16f, 0f, 0f), darkMetalMat);
            CreatePart("PushHandleBar", PrimitiveType.Cylinder, _sprungBody, new Vector3(0f, 0.82f, -0.41f), new Vector3(0.038f, 0.28f, 0.038f), Quaternion.Euler(0f, 0f, 90f), rubberMat);

            // 4 spinning caster wheels
            Vector3[] wheelOffsets =
            {
                new Vector3(-0.28f, 0.08f, 0.30f),
                new Vector3(0.28f, 0.08f, 0.30f),
                new Vector3(-0.28f, 0.08f, -0.30f),
                new Vector3(0.28f, 0.08f, -0.30f)
            };
            for (int i = 0; i < wheelOffsets.Length; i++)
            {
                var w = CreatePart($"Wheel_{i}", PrimitiveType.Cylinder, _visualRoot.transform,
                    wheelOffsets[i], new Vector3(0.15f, 0.045f, 0.15f), Quaternion.Euler(0f, 0f, 90f), rubberMat);
                _wheels.Add(w.transform);
            }

            // Cargo mount + clamps for hauling subdued coders
            var mountGo = new GameObject("CargoMount");
            mountGo.transform.SetParent(_sprungBody, false);
            mountGo.transform.localPosition = new Vector3(0f, 0.56f, 0.10f);
            _cargoMount = mountGo.transform;

            _clampLeft = CreatePart("ClampL", PrimitiveType.Cube, _sprungBody,
                new Vector3(-0.34f, 0.64f, 0.22f), new Vector3(0.05f, 0.12f, 0.34f), Quaternion.identity, darkMetalMat).transform;
            _clampRight = CreatePart("ClampR", PrimitiveType.Cube, _sprungBody,
                new Vector3(0.34f, 0.64f, 0.22f), new Vector3(0.05f, 0.12f, 0.34f), Quaternion.identity, darkMetalMat).transform;

            // CRT Monitor Head
            var headGo = new GameObject("CRT_Head");
            headGo.transform.SetParent(_sprungBody, false);
            headGo.transform.localPosition = new Vector3(0f, 0.78f, 0.06f);
            _headPivot = headGo.transform;

            CreatePart("Neck", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, -0.16f, 0f), new Vector3(0.09f, 0.10f, 0.09f), Quaternion.identity, darkMetalMat);
            CreatePart("MonitorBody", PrimitiveType.Cube, _headPivot, Vector3.zero, new Vector3(0.42f, 0.32f, 0.34f), Quaternion.identity, chassisMat);
            CreatePart("MonitorScreen", PrimitiveType.Cube, _headPivot, new Vector3(0f, 0f, 0.165f), new Vector3(0.34f, 0.24f, 0.03f), Quaternion.identity, _visorGlass);
            _leftEye = CreatePart("EyeLeft", PrimitiveType.Cube, _headPivot, new Vector3(-0.085f, 0.02f, 0.184f), new Vector3(0.075f, 0.055f, 0.015f), Quaternion.identity, _eyeMaterial).transform;
            _rightEye = CreatePart("EyeRight", PrimitiveType.Cube, _headPivot, new Vector3(0.085f, 0.02f, 0.184f), new Vector3(0.075f, 0.055f, 0.015f), Quaternion.identity, _eyeMaterial).transform;
            CreatePart("SmileBar", PrimitiveType.Cube, _headPivot, new Vector3(0f, -0.06f, 0.184f), new Vector3(0.14f, 0.02f, 0.015f), Quaternion.identity, _eyeMaterial);

            // Rotating emergency beacon (Мигалка) on top of CRT
            CreatePart("BeaconBase", PrimitiveType.Cylinder, _headPivot, new Vector3(0f, 0.18f, 0f), new Vector3(0.14f, 0.03f, 0.14f), Quaternion.identity, darkMetalMat);
            var spinnerGo = new GameObject("BeaconSpinner");
            spinnerGo.transform.SetParent(_headPivot, false);
            spinnerGo.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            _beaconSpinner = spinnerGo.transform;

            CreatePart("BeaconDome", PrimitiveType.Sphere, _beaconSpinner, Vector3.zero, new Vector3(0.13f, 0.14f, 0.13f), Quaternion.identity, _beaconDomeMat);
            var lightGo = new GameObject("BeaconLight");
            lightGo.transform.SetParent(_beaconSpinner, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.06f, 0.06f);
            _beaconLight = lightGo.AddComponent<Light>();
            _beaconLight.type = LightType.Point;
            _beaconLight.range = 5.5f;
            _beaconLight.intensity = 1.1f;
            _beaconLight.color = new Color(1f, 0.72f, 0.2f);
            _beaconLight.shadows = LightShadows.None;

            // Telescopic antenna
            var antRoot = new GameObject("AntennaRoot");
            antRoot.transform.SetParent(_headPivot, false);
            antRoot.transform.localPosition = new Vector3(0.16f, 0.16f, -0.08f);
            CreatePart("AntennaMast", PrimitiveType.Cylinder, antRoot.transform, new Vector3(0f, 0.17f, 0f), new Vector3(0.016f, 0.17f, 0.016f), Quaternion.identity, darkMetalMat);
            _antennaTip = CreatePart("AntennaTip", PrimitiveType.Sphere, antRoot.transform, new Vector3(0f, 0.34f, 0f), new Vector3(0.05f, 0.05f, 0.05f), Quaternion.identity, _eyeMaterial).transform;

            // Compact floating status label (only shown when executing an order)
            var labelGo = new GameObject("StatusLabel");
            labelGo.transform.SetParent(_visualRoot.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 1.38f, 0f);
            _statusLabel = labelGo.AddComponent<TextMesh>();
            _statusLabel.characterSize = 0.045f;
            _statusLabel.fontSize = 36;
            _statusLabel.anchor = TextAnchor.MiddleCenter;
            _statusLabel.alignment = TextAlignment.Center;
            _statusLabel.color = new Color(0.85f, 0.96f, 1f);
            labelGo.SetActive(false);
        }

        private void BuildPoiMarker()
        {
            _poiMarkerRoot = new GameObject("InternDrone_PoiMarker");
            DontDestroyOnLoad(_poiMarkerRoot);
            _poiMat = CreateUrpLitMaterial(new Color(0.25f, 0.92f, 1f), 0f, 0.9f, new Color(0.25f, 0.92f, 1f) * 2.1f);

            _poiRing = CreatePart("PoiRing", PrimitiveType.Cylinder, _poiMarkerRoot.transform,
                new Vector3(0f, 0.03f, 0f), new Vector3(1.1f, 0.04f, 1.1f), Quaternion.identity, _poiMat).transform;
            _poiBeam = CreatePart("PoiBeam", PrimitiveType.Cylinder, _poiMarkerRoot.transform,
                new Vector3(0f, 1.6f, 0f), new Vector3(0.08f, 1.6f, 0.08f), Quaternion.identity, _poiMat).transform;

            _floorOutline = new GameObject("FloorOutline").AddComponent<LineRenderer>();
            _floorOutline.transform.SetParent(_poiMarkerRoot.transform, false);
            _floorOutline.useWorldSpace = false;
            _floorOutline.loop = true;
            _floorOutline.sharedMaterial = _poiMat;
            _floorOutline.widthMultiplier = .018f;
            _floorOutline.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _floorOutline.receiveShadows = false;
            _floorOutline.positionCount = 48;
            for (int i = 0; i < _floorOutline.positionCount; i++)
            {
                float a = i * (2f * Mathf.PI / _floorOutline.positionCount);
                _floorOutline.SetPosition(i, new Vector3(.49f * Mathf.Cos(a), 0f, .49f * Mathf.Sin(a)));
            }
            var lGo = new GameObject("PoiLight");
            lGo.transform.SetParent(_poiMarkerRoot.transform, false);
            lGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            _poiLight = lGo.AddComponent<Light>();
            _poiLight.type = LightType.Point;
            _poiLight.range = 6f;
            _poiLight.intensity = 1.6f;
            _poiLight.shadows = LightShadows.None;

            _poiMarkerRoot.SetActive(false);
        }

        private GameObject CreatePart(string partName, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        private Material CreateUrpLitMaterial(Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var mat = new Material(shader);
            SetMaterialColor(mat, baseColor, emission);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            _ownedMaterials.Add(mat);
            return mat;
        }

        private static void SetMaterialColor(Material mat, Color baseColor, Color? emission)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
        }
    }
}
