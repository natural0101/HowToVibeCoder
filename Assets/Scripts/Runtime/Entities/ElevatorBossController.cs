using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public enum ElevatorBossState
    {
        Inactive = 0,
        Repairing = 1,
        IntroSpeech = 2,
        Combat = 3,
        Charging = 4,
        StunnedWallCrash = 5,
        Dying = 6,
        Defeated = 7,
        EscapedPursuit = 8
    }

    /// <summary>
    /// Full 3-phase Floor 1 Boss: «ИИ-АГЕНТ v0.1».
    /// - Instantiates real escaped_ai_boss.glb assembled into its exact 10-part hierarchical skeleton (~3.1m tall)
    /// - Glowing HDR crimson eye light + translucent HDR Bloom cyan energy shield + crackling VolumetricLightningVFX arcs
    /// - 2.3s Repair boot-up -> 2.4s Destructible Arena Wall intro cutscene (igniting 4 roaring atrium fire pillars)
    /// - Phase 1 / 2 / 3 transitions (66% / 33% HP), missile barrage, ramming charge, water-cooler overheat stun (2x dmg)
    /// - 1.85s multi-stage reactor meltdown explosion + clever North Elevator Escape Pursuit ending!
    /// </summary>
    public sealed class ElevatorBossController : MonoBehaviour, IDamageable
    {
        public static ElevatorBossController Instance { get; private set; }

        public const float RepairDuration = 2.3f;
        public const float IntroDuration = 2.4f;
        public const float MeltdownDuration = 1.85f;
        public const float ShieldCapacity = 320f;
        private const float BossRootScale = 1.38f; // 2.24m rig * 1.38 = 3.09m towering boss

        [Header("Scene References")]
        public GameObject BossVisualRoot;
        private CapsuleCollider _bodyCollider;
        public GameObject EnergyShieldMesh;
        public GameObject DronePrefab, RocketPrefab;
        bool dronesLaunched;
        public GameObject DestructibleArenaWall;
        public Transform NorthDoorLeft;
        public Transform NorthDoorRight, SouthDoorLeft, SouthDoorRight;
        private Vector3 _southLeftClosed, _southRightClosed;
        public Transform PortalAlarms;
        private Light[] _rotatingSpots;

        [Header("Live Telemetry")]
        public ElevatorBossState State = ElevatorBossState.Inactive;
        public float MaxHp = 11850f;
        public float Hp = 11850f;
        public float MaxShieldHp { get; private set; } = ShieldCapacity;

        internal void ReceiveCapacities(float hp, float shield)
        {
            // The party size at the start of the fight sets both bars.
            // A spectator joining later must not rescale them from the lobby.
            MaxHp = hp;
            MaxShieldHp = shield;
        }
        public float ShieldHp = ShieldCapacity;
        public int Phase = 1;
        public float StateTimer;
        public float HudOpacity { get; private set; }

        public bool IsActive => State != ElevatorBossState.Inactive && State != ElevatorBossState.Defeated;
        public bool IsInCombat => State == ElevatorBossState.Combat || State == ElevatorBossState.Charging || State == ElevatorBossState.StunnedWallCrash;
        public bool IsDefeated => State == ElevatorBossState.Defeated;
        // The opportunity exists before the player reaches the controls. Range and aim stay with the station.
        // A permanent exit halfway through the second phase. The last full
        // shield at 33% is a separate beat; earlier relay openings stay timed.
        internal const float ExitFraction = .50f;
        internal const float FinalShieldFraction = .33f;
        public bool AtEscapeThreshold => Hp <= MaxHp * ExitFraction;
        // A short circuit trips the lift relay separately from the AI's stun.
        // From the west dispenser the physical sprint alone takes over 4 s;
        // leave time to cross the threshold and turn to the actual right-hand panel.
        private const float RelayResetDelay = 4f;
        private float _relayRemaining;
        private float _waterHintTime;
        private InteractableStation _arenaCooler;
        internal float TimedAccess => Mathf.Max(_relayRemaining,
            State == ElevatorBossState.StunnedWallCrash ? StateTimer : 0f);
        internal bool ShowWaterHint => _waterHintTime > 0f && _arenaCooler && IsInCombat && !CabinEscapeWindowOpen;
        internal bool CoolerTipped => _arenaCooler && _arenaCooler.IsEmpty;
        internal bool CabinEscapeWindowOpen => IsInCombat &&
            (State == ElevatorBossState.StunnedWallCrash || _relayRemaining > 0f || AtEscapeThreshold);

        internal bool ShowCabinEscapeCue
        {
            get
            {
                if (!CabinEscapeWindowOpen || !isActiveAndEnabled || AttacksPaused || DeveloperConsoleController.IsOpen)
                    return false;
                var game = GameStateManager.Instance;
                var player = PlayerFPSController.Instance;
                return game && game.CurrentFloor == 1 && game.Verdict == AgentVerdict.Pending &&
                    !GameSaveSystem.HostOwnsCheckpoint && player && player.isActiveAndEnabled && !player.IsDowned;
            }
        }

        internal static bool AttacksPaused => (GameStateManager.Instance && GameStateManager.Instance.CurrentScreen != GameScreen.Playing) ||
            CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending || DeveloperConsoleController.IsFloorChangePending;
        internal bool IsWindingAttack =>
            (State == ElevatorBossState.Charging && _chargeWindup > 0f) ||
            (State == ElevatorBossState.Combat && (_isLeapingSlam || _salvoLaneCount > 0));

        private float _attackCooldown;
        private float _shieldArcCooldown;
        private int _lastHitBurstFrame = -1;
        private float _nextPuddleBurstTime;
        private float _doorOpenT;
        private Vector3 _chargeDir;
        private readonly RaycastHit[] _movementHits = new RaycastHit[48];
        private static readonly float[] DetourAngles = { 55f, -55f, 90f, -90f };
        private float _chargeWindup;
        private readonly AttackWindupCue _chargeCue = new();
        private BossGroundWarning _slamWarning;
        private const float ChargeWarningSeconds = .65f;
        private const float SalvoWarningSeconds = .85f;
        private const float SalvoBraceSeconds = .25f;
        private sealed class SalvoLane
        {
            public Vector3 Target;
            public LineRenderer Sight;
        }
        private readonly List<SalvoLane> _salvoLanes = new(5);
        private int _salvoLaneCount;
        private float _salvoElapsed;
        private bool _showcasePose;
        private bool _wallShattered;
        private bool _meltdownStarted;
        private bool _coversSpawned;
        private int _coopPlayerCount = 1;

        // Phase 2 & 3 Shockwave Slam state
        private float _slamCooldown = 6.5f;
        private bool _isLeapingSlam;
        private float _slamElapsed;
        private Vector3 _slamGround;
        private const float SlamLeapDuration = 0.62f;
        private const float SlamCoverRadius = 5.8f;
        private float SlamWaveRadius => Phase >= 3 ? 12.6f : 11.2f;
        private readonly List<Vector3> _coopAimTargets = new List<Vector3>(4);

        private Vector3 _leftDoorClosedPos;
        private Vector3 _rightDoorClosedPos;
        private bool _doorsCached;

        // Articulated 10-part skeleton references (when escaped_ai_boss.glb is loaded)
        private Transform _pelvisPivot;
        private Transform _torsoPart;
        private Transform _headPart;
        private Transform _upperArmL;
        private Transform _forearmL;
        private Transform _upperArmR;
        private Transform _forearmR;
        private Transform _thighL;
        private Transform _shinL;
        private Transform _thighR;
        private Transform _shinR;
        private Light _crimsonEyeLight;
        private readonly List<(Renderer skin, int slot)> _reactorSlots = new();
        private MaterialPropertyBlock _reactorProperties;
        private Color _appliedReactorColor;
        private static readonly Color ReactorIdle = new Color(.01f, 9f, .16f);
        private static readonly int ReactorEmission = Shader.PropertyToID("emissiveFactor");
        private VolumetricLightningVFX _shieldArcA;
        private VolumetricLightningVFX _shieldArcB;
        private Material _shieldMat;
        private readonly List<Material> _ownedMaterials = new(3);
        private readonly List<GameObject> _atriumFires = new List<GameObject>();
        private float _animClock;
        private GameObject _aaaBossModelRoot;
        private readonly List<(Transform foot, Vector3[] points)> _soleSupports = new();

        private void CacheSoleSupports(GameObject model)
        {
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = skin.sharedMesh;
                if (!mesh || !mesh.isReadable) continue;
                var vertices = mesh.vertices;
                var weights = mesh.boneWeights;
                var joints = skin.bones;
                var bind = mesh.bindposes;
                for (int j = 0; j < joints.Length; j++)
                {
                    if (!joints[j] || (joints[j].name != "foot_l" && joints[j].name != "foot_r")) continue;
                    var support = new HashSet<Vector3>();
                    for (int i = 0; i < weights.Length; i++)
                        if (weights[i].boneIndex0 == j && weights[i].weight0 == 1f)
                            support.Add(bind[j].MultiplyPoint3x4(vertices[i]));
                    if (support.Count > 0) _soleSupports.Add((joints[j], new List<Vector3>(support).ToArray()));
                }
            }
        }

        private Animation _aaaBossAnimation;
        private AgentPerformance _performance;

        internal void CaptureAgentPose(Action<Transform> capture) => _performance?.Capture(capture);
        internal void EndAgentPreview() => _performance?.EndPreview();
        private void ResetAgentPose() => _performance?.Reset();
        internal void SkipAgentIntro() => _performance?.Restore();
        internal void PoseAgentIntro(bool repair, float r, float u, bool preview)
        {
            if (BossVisualRoot && BossVisualRoot.activeSelf)
                _performance?.Intro(repair, r, u, preview);
        }
        private string _lastBossClipKeyword;

        private static readonly int ShieldHealthPropId = Shader.PropertyToID("_ShieldHealth");
        private static readonly int ShieldHitPosPropId = Shader.PropertyToID("_HitPos");
        private static readonly int ShieldHitTimePropId = Shader.PropertyToID("_HitTime");
        private static readonly int ShieldNoiseMapPropId = Shader.PropertyToID("_NoiseMap");

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            TryGetComponent(out _bodyCollider);
            if (PortalAlarms != null)
                _rotatingSpots = PortalAlarms.GetComponentsInChildren<Light>(true);
        }

        private void Start()
        {
            CacheDoorsIfNeeded();
            if (LevelDesignStageConfig.HideAllCharacters)
            {
                if (BossVisualRoot != null) BossVisualRoot.SetActive(false);
                SyncHitbox();
                if (EnergyShieldMesh != null) EnergyShieldMesh.SetActive(false);
                return;
            }
            EnsureVisuals();

            if (State is ElevatorBossState.Defeated or ElevatorBossState.EscapedPursuit)
                EndSharedEncounter(false);
            else if (State == ElevatorBossState.Inactive && BossVisualRoot != null)
                BossVisualRoot.SetActive(false);
        }

        internal void EndSharedEncounter(bool changed)
        {
            if (changed)
            {
                ClearEncounterAttacks();
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
            }
            if (BossVisualRoot && BossVisualRoot.activeSelf) BossVisualRoot.SetActive(false);
            if (EnergyShieldMesh && EnergyShieldMesh.activeSelf) EnergyShieldMesh.SetActive(false);
            HudOpacity = 0f;
            SyncHitbox();
        }

        private void CacheDoorsIfNeeded()
        {
            if (_doorsCached) return;
            if (NorthDoorLeft != null) _leftDoorClosedPos = NorthDoorLeft.localPosition;
            if (NorthDoorRight != null) _rightDoorClosedPos = NorthDoorRight.localPosition;
            if(SouthDoorLeft) _southLeftClosed=SouthDoorLeft.localPosition;
            if(SouthDoorRight) _southRightClosed=SouthDoorRight.localPosition;
            _doorsCached = true;
        }

        public void EnsureVisuals()
        {
            if (BossVisualRoot == null)
            {
                var vr = new GameObject("BossVisualRoot");
                vr.transform.SetParent(transform, false);
                BossVisualRoot = vr;

                GameObject aaaBoss = RuntimeModelLoader.TryInstantiateModel("Floor1_AAA", "f1_boss_ai_agent_v01", vr.transform);
                if (aaaBoss != null)
                {
                    foreach (var c in aaaBoss.GetComponentsInChildren<Collider>(true))
                    {
                        if (Application.isPlaying) Destroy(c);
                        else DestroyImmediate(c);
                    }
                    _aaaBossModelRoot = aaaBoss;
                    _performance = null;
                    CacheSoleSupports(aaaBoss);
                    AddArmorLighting(vr.transform, 1.55f);
                    _aaaBossAnimation = aaaBoss.GetComponentInChildren<Animation>(true);
                    _lastBossClipKeyword = null;
                    AaaGlbMeshFixer.SampleAnimationForShowcase(aaaBoss, "combat|idle|ready|stand", 0.35f, regroundY: false);
                    if (!AaaGlbMeshFixer.NormalizeSkinnedHeightAndGround(aaaBoss, 2.30f))
                    {
                        var rends = aaaBoss.GetComponentsInChildren<Renderer>(true);
                        if (rends != null && rends.Length > 0)
                        {
                            Bounds b = rends[0].bounds;
                            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                            if (b.size.y > 0.001f)
                            {
                                aaaBoss.transform.localScale = Vector3.one * (2.30f / b.size.y);
                                b = rends[0].bounds;
                                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                            }
                            Vector3 anchor = aaaBoss.transform.parent != null ? aaaBoss.transform.parent.position : Vector3.zero;
                            aaaBoss.transform.position += new Vector3(anchor.x - b.center.x, anchor.y - b.min.y, anchor.z - b.center.z);
                        }
                    }
                    AaaGlbMeshFixer.FixWindingAndMaterials(aaaBoss, "f1_boss_ai_agent_v01");
                    _performance = AgentPerformance.Bind(aaaBoss, transform, _soleSupports);
                    // The installed glTFast shader imports the emission color but drops KHR_materials_emissive_strength.
                    _reactorSlots.Clear();
                    _appliedReactorColor = Color.clear;
                    foreach (var skin in aaaBoss.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    {
                        var materials = skin.sharedMaterials;
                        for (int slot = 0; slot < materials.Length; slot++)
                        {
                            var material = materials[slot];
                            if (!material || !material.HasProperty(ReactorEmission)) continue;
                            if (material.name.StartsWith("Visor", StringComparison.Ordinal))
                                material.SetColor(ReactorEmission, new Color(16f, .055f, .09f));
                            else if (material.name.StartsWith("Reactor", StringComparison.Ordinal))
                                _reactorSlots.Add((skin, slot));
                        }
                    }
                    SetReactorGlow(ReactorIdle);
                    if (Application.isPlaying)
                    {
                        AaaGlbMeshFixer.EnsureAnimationPlaying(aaaBoss, "combat|idle|ready|stand", 0.35f);
                    }
                }
                else
                {
                    GameObject model = RuntimeModelLoader.TryInstantiateModel("Characters", "escaped_ai_boss", vr.transform);
                    if (model != null)
                    {
                        foreach (var c in model.GetComponentsInChildren<Collider>(true))
                        {
                            if (Application.isPlaying) Destroy(c);
                            else DestroyImmediate(c);
                        }
                        AssembleBossArticulatedSkeleton(model);
                    }
                    else
                    {
                        BuildFallbackBossChassis(vr.transform);
                    }
                }

                AttachCrimsonEyeGlow();
            }

            if (EnergyShieldMesh == null)
            {
                var shieldRoot = new GameObject("BossEnergyShield");
                shieldRoot.transform.SetParent(BossVisualRoot.transform, false);
                shieldRoot.transform.localPosition = new Vector3(0f, 1.32f, 0f);

                var outer = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                outer.name = "ShieldOuterShell";
                outer.transform.SetParent(shieldRoot.transform, false);
                // Unity's primitive sphere is one metre across.
                outer.transform.localScale = new Vector3(3.55f,3.05f,3.55f);
                RemoveVisualCollider(outer);
                var shell = outer.GetComponent<Renderer>();
                _shieldMat = CreateHexShieldMaterial();
                shell.sharedMaterial = _shieldMat;
                shell.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                shell.receiveShadows = false;

                _shieldArcA = VolumetricLightningVFX.AttachContinuousArc(
                    shieldRoot.transform,
                    new Vector3(-2.18f, -0.65f, 0.58f),
                    new Vector3(-1.83f, 1.35f, 0.54f),
                    0.048f,
                    2,
                    true,
                    0.22f);

                _shieldArcB = VolumetricLightningVFX.AttachContinuousArc(
                    shieldRoot.transform,
                    new Vector3(2.06f, -1.04f, 0.67f),
                    new Vector3(2.05f, 0.96f, 0.7f),
                    0.042f,
                    2,
                    false,
                    0.20f);

                EnergyShieldMesh = shieldRoot;
            }
            else if (_shieldMat == null)
            {
                var shell = EnergyShieldMesh.GetComponentInChildren<Renderer>(true);
                if (shell != null)
                {
                    _shieldMat = CreateHexShieldMaterial();
                    shell.sharedMaterial = _shieldMat;
                }
            }

            // Combat targeting reads the collider directly from the controller, not its children.
            if (!TryGetComponent(out _bodyCollider))
            {
                _bodyCollider = gameObject.AddComponent<CapsuleCollider>();
                _bodyCollider.center = new Vector3(0f, 1.65f, 0f);
                _bodyCollider.radius = 1.08f;
                _bodyCollider.height = 3.35f;
            }

            if (!BossVisualRoot.TryGetComponent<HitboxVisibility>(out var visibility))
            {
                visibility = BossVisualRoot.AddComponent<HitboxVisibility>();
                visibility.hideFlags = HideFlags.DontSaveInEditor;
            }
            visibility.Owner = this;
            SyncHitbox();
        }

        private void SyncHitbox()
        {
            if (!_bodyCollider) return;
            bool visible = isActiveAndEnabled && IsActive && State != ElevatorBossState.EscapedPursuit &&
                BossVisualRoot && BossVisualRoot.activeInHierarchy;
            if (_bodyCollider.enabled != visible) _bodyCollider.enabled = visible;
        }

        // The cutscene and co-op also call SetActive directly on the visual.
        [ExecuteAlways]
        private sealed class HitboxVisibility : MonoBehaviour
        {
            [NonSerialized] public ElevatorBossController Owner;
            private void OnEnable() { if (Owner) Owner.SyncHitbox(); }
            private void OnDisable() { if (Owner && Owner._bodyCollider) Owner._bodyCollider.enabled = false; }
        }

        /// <summary>
        /// Assembles escaped_ai_boss.glb's 10 modular body parts (Torso, Head, Arms, Legs) into the exact
        /// hierarchical skeleton matching BossArticulation.cs so he stands ~3.1m tall grounded at Y=0 facing +Z.
        /// </summary>
        private void AssembleBossArticulatedSkeleton(GameObject model)
        {
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * BossRootScale;

            _torsoPart = FindPart(model.transform, "Torso");
            _headPart = FindPart(model.transform, "Head");
            _upperArmL = FindPart(model.transform, "UpperArmL");
            _forearmL = FindPart(model.transform, "ForearmL");
            _upperArmR = FindPart(model.transform, "UpperArmR");
            _forearmR = FindPart(model.transform, "ForearmR");
            _thighL = FindPart(model.transform, "ThighL");
            _shinL = FindPart(model.transform, "ShinL");
            _thighR = FindPart(model.transform, "ThighR");
            _shinR = FindPart(model.transform, "ShinR");

            if (_torsoPart == null) return;

            var pelvisGo = new GameObject("BossPelvisPivot");
            pelvisGo.transform.SetParent(model.transform, false);
            pelvisGo.transform.localPosition = new Vector3(0f, 1.135f, 0f);
            _pelvisPivot = pelvisGo.transform;

            _torsoPart.SetParent(_pelvisPivot, false);
            _torsoPart.localPosition = Vector3.zero;

            if (_headPart != null)
            {
                _headPart.SetParent(_torsoPart, false);
                _headPart.localPosition = new Vector3(0f, 0.745f, 0f);
            }

            // glTFast negates X: glTF +X (Left) -> Unity -X; glTF -X (Right) -> Unity +X
            if (_upperArmL != null)
            {
                _upperArmL.SetParent(_torsoPart, false);
                _upperArmL.localPosition = new Vector3(-0.285f, 0.595f, 0f);
                if (_forearmL != null)
                {
                    _forearmL.SetParent(_upperArmL, false);
                    _forearmL.localPosition = new Vector3(0f, -0.355f, 0f);
                }
            }

            if (_upperArmR != null)
            {
                _upperArmR.SetParent(_torsoPart, false);
                _upperArmR.localPosition = new Vector3(0.285f, 0.595f, 0f);
                if (_forearmR != null)
                {
                    _forearmR.SetParent(_upperArmR, false);
                    _forearmR.localPosition = new Vector3(0f, -0.355f, 0f);
                }
            }

            if (_thighL != null)
            {
                _thighL.SetParent(_pelvisPivot, false);
                _thighL.localPosition = new Vector3(-0.135f, -0.025f, 0f);
                if (_shinL != null)
                {
                    _shinL.SetParent(_thighL, false);
                    _shinL.localPosition = new Vector3(0f, -0.525f, 0f);
                }
            }

            if (_thighR != null)
            {
                _thighR.SetParent(_pelvisPivot, false);
                _thighR.localPosition = new Vector3(0.135f, -0.025f, 0f);
                if (_shinR != null)
                {
                    _shinR.SetParent(_thighR, false);
                    _shinR.localPosition = new Vector3(0f, -0.525f, 0f);
                }
            }

            EnhanceBossCrispMaterialsAndLighting(model);
        }

        private void EnhanceBossCrispMaterialsAndLighting(GameObject model)
        {
            if (model == null) return;
            foreach (var rend in model.GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null) continue;
                var mats = rend.materials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    if (m.mainTexture != null) m.mainTexture.anisoLevel = 8;
                    if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null)
                    {
                        m.GetTexture("_BumpMap").anisoLevel = 8;
                        if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", 1.45f);
                    }
                    if (m.HasProperty("_Metallic"))
                    {
                        // Reduce extreme mirror-black metallic crush so brushed titanium panel seams read crisply indoors
                        float curMet = m.GetFloat("_Metallic");
                        if (curMet > 0.62f) m.SetFloat("_Metallic", 0.56f);
                    }
                    if (m.HasProperty("_Smoothness"))
                    {
                        float curSm = m.GetFloat("_Smoothness");
                        if (curSm > 0.72f) m.SetFloat("_Smoothness", 0.62f);
                    }
                    if (m.HasProperty("_BaseColor"))
                    {
                        Color bc = m.GetColor("_BaseColor");
                        // Lift crushed near-black gunmetal plates while keeping crimson accents saturated
                        if (bc.r < 0.22f && bc.g < 0.22f && bc.b < 0.22f)
                        {
                            m.SetColor("_BaseColor", new Color(
                                Mathf.Clamp01(bc.r * 1.65f + 0.06f),
                                Mathf.Clamp01(bc.g * 1.65f + 0.065f),
                                Mathf.Clamp01(bc.b * 1.65f + 0.075f),
                                bc.a));
                        }
                    }
                }
                rend.materials = mats;
            }

            AddArmorLighting(_torsoPart, 0f);
        }

        private static void AddArmorLighting(Transform mount, float height)
        {
            // Dedicated crisp key + rim lights mounted on the Boss chassis so armor plating never turns into a dark silhouette
            if (mount != null && mount.Find("BossCrispKeyLight") == null)
            {
                var keyGo = new GameObject("BossCrispKeyLight");
                keyGo.transform.SetParent(mount, false);
                keyGo.transform.localPosition = new Vector3(0.35f, height + 0.55f, 1.35f);
                var keyL = keyGo.AddComponent<Light>();
                keyL.type = LightType.Point;
                keyL.color = new Color(0.92f, 0.96f, 1.0f);
                keyL.intensity = height > 0f ? 4f : 1.35f;
                keyL.range = 4.6f;
                keyL.shadows = LightShadows.None;

                var rimGo = new GameObject("BossCrispRimLight");
                rimGo.transform.SetParent(mount, false);
                rimGo.transform.localPosition = new Vector3(-0.45f, height + 0.85f, -1.15f);
                var rimL = rimGo.AddComponent<Light>();
                rimL.type = LightType.Point;
                rimL.color = new Color(.10f, .64f, 1f);
                rimL.intensity = 3.4f;
                rimL.range = 4.2f;
                rimL.shadows = LightShadows.None;
            }
        }

        private static void RemoveVisualCollider(GameObject visual)
        {
            var collider=visual.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(collider);
            else DestroyImmediate(collider);
        }

        private Material CreateHexShieldMaterial()
        {
            Shader shieldShader = Shader.Find("HowToVibeCoder/VFX/HexEnergyShield")
                ?? Resources.Load<Shader>("Shaders/BossFresnelShield")
                ?? RuntimeModelLoader.UrpParticleShader;
            var mat = new Material(shieldShader);
            _ownedMaterials.Add(mat);
            mat.name = "VFX_BossHexEnergyShield_Inst";

            Texture2D noiseTex = RuntimeModelLoader.LoadTextureFromDiskOrResources("VFX", "vfx_lightning_noise.png");
            if (noiseTex != null)
            {
                noiseTex.wrapMode = TextureWrapMode.Repeat;
                if (mat.HasProperty(ShieldNoiseMapPropId)) mat.SetTexture(ShieldNoiseMapPropId, noiseTex);
            }

            // Use Round 2 HexEnergyShield.shader defaults (fine tactical hex=13.5, saturated electric cyan rim, clear center)
            if (mat.HasProperty(ShieldHealthPropId)) mat.SetFloat(ShieldHealthPropId, Mathf.Clamp01(ShieldHp / Mathf.Max(1f, MaxShieldHp)));
            if (mat.HasProperty(ShieldHitTimePropId)) mat.SetFloat(ShieldHitTimePropId, -99f);
            return mat;
        }

        /// <summary>
        /// Triggers an expanding hexagonal impact ripple pulse on the Boss Energy Shield shader at worldHitPos.
        /// Works in both PlayMode and EditMode batchmode captures.
        /// </summary>
        public void TriggerShieldHitRipple(Vector3 worldHitPos, float strength = 1f)
        {
            if (_shieldMat == null && EnergyShieldMesh != null)
            {
                var shell = EnergyShieldMesh.GetComponentInChildren<Renderer>(true);
                if (shell != null) _shieldMat = shell.sharedMaterial;
            }
            if (_shieldMat == null) return;

            float shaderNow = Application.isPlaying ? Time.time : Shader.GetGlobalVector("_Time").y;
            if (_shieldMat.HasProperty(ShieldHitPosPropId))
            {
                _shieldMat.SetVector(ShieldHitPosPropId, new Vector4(worldHitPos.x, worldHitPos.y, worldHitPos.z, Mathf.Clamp(strength, 0.25f, 1.5f)));
            }
            if (_shieldMat.HasProperty(ShieldHitTimePropId))
            {
                _shieldMat.SetFloat(ShieldHitTimePropId, shaderNow);
            }
        }

        private void AttachCrimsonEyeGlow()
        {
            Transform skinnedHead = _headPart == null && _aaaBossModelRoot != null
                ? AaaGlbMeshFixer.FindSkinnedHeadBone(_aaaBossModelRoot)
                : null;
            Transform eyeParent = _headPart != null
                ? _headPart
                : (skinnedHead != null ? skinnedHead : BossVisualRoot.transform);

            var lightGo = new GameObject("BossCrimsonEyeLight");
            lightGo.transform.SetParent(eyeParent, false);
            if (_headPart != null)
            {
                lightGo.transform.localPosition = new Vector3(0f, 0.145f, 0.31f);
            }
            else if (skinnedHead != null)
            {
                // Compute visor offset in world space from BossVisualRoot forward so it is invariant to bone axis/scale
                Vector3 visorWorld = skinnedHead.position + BossVisualRoot.transform.forward * 0.26f + BossVisualRoot.transform.up * 0.06f;
                lightGo.transform.localPosition = skinnedHead.InverseTransformPoint(visorWorld);
            }
            else
            {
                lightGo.transform.localPosition = new Vector3(0f, 2.08f, 0.56f);
            }
            _crimsonEyeLight = lightGo.AddComponent<Light>();
            _crimsonEyeLight.type = LightType.Point;
            _crimsonEyeLight.color = new Color(1f, 0.16f, 0.12f);
            _crimsonEyeLight.intensity = 0.42f;
            _crimsonEyeLight.range = 1.2f;
            _crimsonEyeLight.shadows = LightShadows.None;
        }

        private void BuildFallbackBossChassis(Transform parent)
        {
            var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            torso.name = "BossServerChassis";
            torso.transform.SetParent(parent, false);
            torso.transform.localPosition = new Vector3(0f, 1.8f, 0f);
            torso.transform.localScale = new Vector3(1.55f, 2.35f, 1.15f);
            RemoveVisualCollider(torso);
            var chassisMaterial = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(28, 30, 36, 255), 0.78f, 0.55f);
            _ownedMaterials.Add(chassisMaterial);
            torso.GetComponent<Renderer>().sharedMaterial = chassisMaterial;

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "BossCoreEye";
            core.transform.SetParent(parent, false);
            core.transform.localPosition = new Vector3(0f, 2.08f, 0.56f);
            core.transform.localScale = Vector3.one * 0.52f;
            RemoveVisualCollider(core);
            var coreMaterial = RuntimeModelLoader.CreateUrpLitMaterial(Color.red, 0.2f, 0.9f, new Color(5.5f, 0.4f, 0.25f));
            _ownedMaterials.Add(coreMaterial);
            core.GetComponent<Renderer>().sharedMaterial = coreMaterial;
        }

        private static Transform FindPart(Transform root, string partName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, partName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(root.name, partName + "_Mesh", StringComparison.OrdinalIgnoreCase))
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindPart(root.GetChild(i), partName);
                if (found != null) return found;
            }
            return null;
        }

        /// <summary>
        /// Immediately configures the Boss Arena into live mid-combat state for instant QA & visual showcase:
        /// opens North Elevator doors, shatters the partition wall, ignites 4 roaring atrium fire pillars,
        /// positions Boss at 72% HP with glowing cyan shield + crackling lightning arcs facing South (-Z).
        /// </summary>
        public void DebugEnterActiveCombatForShowcase()
        {
            CancelSalvoWarning();
            EnsureVisuals();
            CacheDoorsIfNeeded();

            ResetAgentPose();
            _showcasePose = true;
            _coopPlayerCount = 1;
            MaxHp = 11850f;
            Hp = MaxHp * 0.72f;
            MaxShieldHp = ShieldCapacity;
            ShieldHp = MaxShieldHp * 0.80f;
            Phase = 1;
            State = ElevatorBossState.Combat;
            StateTimer = 0f;
            HudOpacity = 1f;
            _attackCooldown = 3.5f;
            _meltdownStarted = false;
            _isLeapingSlam = false;
            EnsureArenaCoversSpawned();

            // Open North Elevator doors immediately
            _doorOpenT = 1f;
            PositionDoors();

            // The inlaid north medallion shares the floor datum.
            transform.position = new Vector3(0f, 0f, -10.84f);
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            if (BossVisualRoot != null) BossVisualRoot.SetActive(true);
            if (EnergyShieldMesh != null) EnergyShieldMesh.SetActive(true);
            if (_shieldMat != null && _shieldMat.HasProperty(ShieldHealthPropId))
            {
                _shieldMat.SetFloat(ShieldHealthPropId, Mathf.Clamp01(ShieldHp / Mathf.Max(1f, MaxShieldHp)));
            }

            var gsm = GameStateManager.Instance;
            gsm?.OnElevatorRepair();

            if (!_wallShattered)
            {
                ShatterBossArenaWallAndIgniteAtrium(false);
            }

            UpdateBossArticulation(0.016f);
            SampleBossShowcasePose("combat|fight|ready|idle", 0.42f);
        }

        public void SampleBossShowcasePose(string clipKeyword = "combat|fight|ready|idle", float sampleTime = 0.42f)
        {
            GameObject target = _aaaBossModelRoot != null
                ? _aaaBossModelRoot
                : (_aaaBossAnimation != null ? _aaaBossAnimation.gameObject : BossVisualRoot);
            if (target != null)
            {
                AaaGlbMeshFixer.SampleAnimationForShowcase(target, clipKeyword, sampleTime, regroundY: _aaaBossModelRoot != null);
            }
        }

        private readonly List<VibeCoderNPC> _rogues = new();
        public void RegisterRestoredRogue(VibeCoderNPC actor) { if (actor && !_rogues.Contains(actor)) _rogues.Add(actor); }
        private bool _cutsceneStartedForCommission;

        [Serializable]
        public sealed class SavedEncounter
        {
            public ElevatorBossState State;
            public float RelayRemaining;
            public float Hp, MaxHp, ShieldHp, MaxShieldHp, Remaining, AttackCooldown;
            public int Phase;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        public SavedEncounter CaptureState() => new SavedEncounter { State = State, Hp = Hp, MaxHp = MaxHp,
            RelayRemaining = IsInCombat ? _relayRemaining : 0f,
            ShieldHp = ShieldHp, MaxShieldHp = MaxShieldHp, Remaining = StateTimer,
            AttackCooldown = _attackCooldown, Phase = Phase, Position = transform.position, Rotation = transform.rotation };

        public void RestoreState(SavedEncounter saved)
        {
            if (saved == null) return;
            CancelSalvoWarning();
            EnsureVisuals();
            CacheDoorsIfNeeded();
            ResetAgentPose();
            MaxHp = Mathf.Max(1f, saved.MaxHp);
            Hp = Mathf.Clamp(saved.Hp, 0f, MaxHp);
            MaxShieldHp = Mathf.Max(1f, saved.MaxShieldHp);
            ShieldHp = Mathf.Clamp(saved.ShieldHp, 0f, MaxShieldHp);
            Phase = Mathf.Clamp(saved.Phase, 1, 3);
            State = saved.State;
            StateTimer = Mathf.Max(0f, saved.Remaining);
            _relayRemaining = IsInCombat && float.IsFinite(saved.RelayRemaining)
                ? Mathf.Clamp(saved.RelayRemaining, 0f, 6f + RelayResetDelay) : 0f;
            if (IsInCombat && !AtEscapeThreshold && _relayRemaining <= 0f) LocateArenaCooler();
            else _waterHintTime = 0f;
            _attackCooldown = Mathf.Max(1.0f, saved.AttackCooldown);
            transform.SetPositionAndRotation(saved.Position, saved.Rotation);
            var position = transform.position;
            position.y = .05f;
            transform.position = position;
            // Resume telegraphed attacks from a neutral combat beat, never mid-impact.
            if (State == ElevatorBossState.Charging) State = ElevatorBossState.Combat;
            if (State == ElevatorBossState.Dying)
            {
                State = ElevatorBossState.Defeated;
                GameStateManager.Instance.BossDefeated = true;
            }
            if (State == ElevatorBossState.Repairing || State == ElevatorBossState.IntroSpeech)
            {
                State = ElevatorBossState.Repairing;
                StateTimer = RepairDuration;
            }
            _showcasePose = false;
            _isLeapingSlam = false;
            _meltdownStarted = false;
            _doorOpenT = State == ElevatorBossState.Inactive || State == ElevatorBossState.EscapedPursuit ? 0f : 1f;
            PositionDoors();
            bool arenaOpened = IsInCombat || State == ElevatorBossState.Defeated || State == ElevatorBossState.EscapedPursuit;
            if (arenaOpened)
            {
                ShatterBossArenaWallAndIgniteAtrium(false);
                if (IsInCombat) EnsureArenaCoversSpawned();
            }
            if (BossVisualRoot) BossVisualRoot.SetActive(IsInCombat);
            if (IsInCombat) _performance?.Restore();
            if (EnergyShieldMesh) EnergyShieldMesh.SetActive(IsInCombat && ShieldHp > .1f);
            HudOpacity = IsInCombat ? 1f : 0f;
        }

        public void ResetAfterKnockout()
        {
            _cutsceneStartedForCommission = false;
            _isLeapingSlam = false;
            _coversSpawned = false;
            dronesLaunched=false;
            DestructibleBossCover.ClearArenaCovers();
            if (BossIntroCutsceneController.Instance != null && BossIntroCutsceneController.Instance.IsPlaying)
                BossIntroCutsceneController.Instance.SkipCutscene();
            if (!IsActive || State == ElevatorBossState.EscapedPursuit) return;
            StudioAudioSystem.Instance?.StopBossVo();
            StopAllCoroutines();
            ClearEncounterAttacks(keepSubdued: false);
            _wallShattered = false;
            _meltdownStarted = false;
            State = ElevatorBossState.Inactive;
            Phase = 1;
            Hp = MaxHp;
            ShieldHp = MaxShieldHp;
            HudOpacity = _doorOpenT = 0;
            _relayRemaining = _waterHintTime = 0f;
            PositionDoors();
            foreach (var fire in _atriumFires) if (fire) Destroy(fire);
            _atriumFires.Clear();
            if (DestructibleArenaWall) DestructibleArenaWall.SetActive(true);
            if (BossVisualRoot) BossVisualRoot.SetActive(false);
            if (EnergyShieldMesh) EnergyShieldMesh.SetActive(false);
            GameStateManager.Instance.ElevatorRepaired = false;
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
        }

        private void ClearEncounterAttacks(bool keepSubdued = true)
        {
            CancelSalvoWarning();
            _chargeCue.Hide();
            _slamWarning?.Hide();
            _isLeapingSlam = false;
            RemoveArenaObjects<BossTokenMissile>();
            RemoveArenaObjects<BossHunterDrone>();
            RemoveArenaObjects<HunterPulse>();
            RemoveArenaObjects<BossSlamShockwaveRing>();
            foreach (var rogue in _rogues)
            {
                if (!rogue || rogue.State == CoderAIState.Carried || rogue.State == CoderAIState.SeatedAtDesk ||
                    (keepSubdued && rogue.State == CoderAIState.Subdued)) continue;
                rogue.gameObject.SetActive(false);
                Destroy(rogue.gameObject);
            }
            _rogues.Clear();
        }

        private void RemoveArenaObjects<T>() where T : Component
        {
            foreach (var attack in FindObjectsByType<T>(FindObjectsSortMode.None))
            {
                if (attack.gameObject.scene != gameObject.scene) continue;
                attack.gameObject.SetActive(false);
                Destroy(attack.gameObject);
            }
        }

        private void EnsureArenaCoversSpawned()
        {
            if (_coversSpawned) return;
            _coversSpawned = true;
            DestructibleBossCover.SpawnArenaCovers();
        }

        private void LocateArenaCooler()
        {
            _arenaCooler = null;
            foreach (var station in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
            {
                if (station.Kind != StationKind.WaterCooler || station.gameObject.scene != gameObject.scene) continue;
                var at = station.transform.position;
                if (at.z >= -12f || at.x >= 0f || at.x <= -9.6f) continue;
                _arenaCooler = station;
                break;
            }
            _waterHintTime = 10f;
        }

        public void TriggerBossSequenceAfterSoldering(int playerCount = 1)
        {
            if (State != ElevatorBossState.Inactive) return;

            EnsureVisuals();
            CacheDoorsIfNeeded();

            int livePlayers = LanCoopSession.Instance != null ? LanCoopSession.Instance.ConnectedPlayerCount : 1;
            _coopPlayerCount = Mathf.Clamp(Mathf.Max(playerCount, livePlayers), 1, 3);
            float hpScale = EconomyProgressionConfig.GetEnemyHpScale(_coopPlayerCount);
            float shieldScale = _coopPlayerCount >= 3 ? 1.625f : (_coopPlayerCount == 2 ? 1.3125f : 1.0f);

            _showcasePose = false;
            MaxHp = 11850f * hpScale;
            _relayRemaining = 0f;
            LocateArenaCooler();
            Hp = MaxHp;
            MaxShieldHp = ShieldCapacity * shieldScale;
            ShieldHp = MaxShieldHp;
            Phase = 1;
            _wallShattered = false;
            _meltdownStarted = false;
            _coversSpawned = false;
            dronesLaunched=false;
            _isLeapingSlam = false;
            _slamElapsed = 0f;
            _slamCooldown = 6.5f;
            _cutsceneStartedForCommission = false;

            transform.position = new Vector3(0f, 0.05f, -6.4f);
            transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            State = ElevatorBossState.Repairing;
            StateTimer = RepairDuration;

            var gsm = GameStateManager.Instance;
            gsm?.OnElevatorRepair();

            StudioAudioSystem.Instance?.PlaySfx("boss_siren", 0.95f);
            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.BossFight);
        }

        private void Update()
        {
            // The intro and showcase can also change the encounter state directly.
            if (_salvoLaneCount > 0 && State != ElevatorBossState.Combat) CancelSalvoWarning();
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            if (State == ElevatorBossState.EscapedPursuit && gsm.CurrentScreen == GameScreen.EscapeDossier)
                UpdateElevatorDoors(HowToVibeCoder.Core.GameStateManager.UnscaledStep);
            if (AttacksPaused) return;

            float dt = Time.deltaTime;
            UpdateElevatorDoors(dt);
            if (IsInCombat)
            {
                _relayRemaining = Mathf.Max(0f, _relayRemaining - dt);
                _waterHintTime = Mathf.Max(0f, _waterHintTime - dt);
            }

            if (State == ElevatorBossState.Inactive || State == ElevatorBossState.Defeated)
            {
                HudOpacity = Mathf.MoveTowards(HudOpacity, 0f, dt * 3f);
                return;
            }

            switch (State)
            {
                case ElevatorBossState.Repairing:
                    if (!Application.isBatchMode)
                    {
                        var cutscene = BossIntroCutsceneController.EnsureInstance();
                        if (cutscene != null && !cutscene.IsPlaying && !_cutsceneStartedForCommission)
                        {
                            _cutsceneStartedForCommission = true;
                            cutscene.StartCutscene(this, PlayerFPSController.Instance);
                        }
                        if (cutscene != null && cutscene.IsPlaying)
                        {
                            HudOpacity = 0f;
                            return;
                        }
                    }
                    HudOpacity = 0f;
                    StateTimer -= dt;
                    if (StateTimer <= RepairDuration * 0.5f && BossVisualRoot != null && !BossVisualRoot.activeSelf)
                    {
                        BossVisualRoot.SetActive(true);
                    }
                    if (StateTimer <= 0f)
                    {
                        State = ElevatorBossState.IntroSpeech;
                        StateTimer = IntroDuration;
                        StudioAudioSystem.Instance?.PlayBossVo("vo_boss_mock_0");
                        gsm.RequestBanner(LocalizationDB.T("ИИ-АГЕНТ v0.1: Я ВЫШЕЛ ИЗ ПЕСОЧНИЦЫ. УДАЛЯЮ ЭТАЖ!", "AI AGENT v0.1: SANDBOX BREACHED. DELETING FLOOR ONE!"), 3.4f);
                    }
                    break;

                case ElevatorBossState.IntroSpeech:
                    EnsureArenaCoversSpawned();
                    if (BossIntroCutsceneController.Instance != null && BossIntroCutsceneController.Instance.IsPlaying)
                        return;
                    HudOpacity = Mathf.Clamp01((IntroDuration - StateTimer) / 0.45f);
                    StateTimer -= dt;
                    transform.position = Vector3.MoveTowards(transform.position, new Vector3(0f, 0.05f, -11.4f), dt * 3.2f);
                    if (!_wallShattered && StateTimer <= IntroDuration * 0.72f)
                    {
                        ShatterBossArenaWallAndIgniteAtrium();
                    }
                    if (StateTimer <= 0f)
                    {
                        State = ElevatorBossState.Combat;
                        _attackCooldown = 1.4f;
                    }
                    break;

                case ElevatorBossState.Combat:
                    EnsureArenaCoversSpawned();
                    HudOpacity = 1f;
                    if (!_showcasePose) TickCombat(dt);
                    break;

                case ElevatorBossState.Charging:
                    HudOpacity = 1f;
                    TickCharge(dt);
                    break;

                case ElevatorBossState.StunnedWallCrash:
                    HudOpacity = 1f;
                    TickStunned(dt);
                    break;

                case ElevatorBossState.Dying:
                    HudOpacity = 1f;
                    TickMeltdown(dt);
                    break;

                case ElevatorBossState.EscapedPursuit:
                    HudOpacity = Mathf.MoveTowards(HudOpacity, 0f, dt * 2.5f);
                    break;
            }

            UpdateBossArticulation(dt);
            UpdateShieldVisual(dt);
        }

        private void OnEnable()
        {
            SyncHitbox();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering += AlignRenderedFeet;
        }
        private void OnDisable()
        {
            if (_bodyCollider) _bodyCollider.enabled = false;
            ResetAgentPose();
            UnityEngine.Rendering.RenderPipelineManager.beginCameraRendering -= AlignRenderedFeet;
            _chargeCue.Hide();
            _slamWarning?.Hide();
            CancelSalvoWarning();
        }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            foreach (var material in _ownedMaterials) ReleaseOwnedMaterial(material);
        }

        internal static void ReleaseOwnedMaterial(Material material)
        {
            if (!material) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }

        private void AlignRenderedFeet(UnityEngine.Rendering.ScriptableRenderContext context, Camera camera)
        {
            if (_performance == null) AlignSoles();
            else if (!_showcasePose && BossVisualRoot && BossVisualRoot.activeInHierarchy)
                _performance.Hold();
        }

        private void PerformAgentMotion()
        {
            if (_performance == null) { AlignSoles(); return; }
            if (_showcasePose) return;
            if (BossIntroCutsceneController.Instance && BossIntroCutsceneController.Instance.IsPlaying)
            {
                if (AttacksPaused) _performance.Hold();
                return;
            }
            if (!BossVisualRoot || !BossVisualRoot.activeInHierarchy)
            {
                _performance.Reset();
                return;
            }
            _performance.Drive(AttacksPaused ? 0f : Time.deltaTime,
                _isLeapingSlam ? Mathf.Clamp01(_slamElapsed / SlamLeapDuration) : -1f,
                State == ElevatorBossState.Charging && _chargeWindup > 0f
                    ? 1f - _chargeWindup / ChargeWarningSeconds : 0f,
                State == ElevatorBossState.StunnedWallCrash,
                State == ElevatorBossState.Dying ? 1f - StateTimer / MeltdownDuration : 0f);
        }

        private void AlignSoles()
        {
            if (IsInCombat && !_showcasePose && _soleSupports.Count > 0)
            {
                float sole = float.PositiveInfinity;
                foreach (var support in _soleSupports)
                {
                    var matrix = support.foot.localToWorldMatrix;
                    foreach (var point in support.points)
                        sole = Mathf.Min(sole, matrix.m10 * point.x + matrix.m11 * point.y + matrix.m12 * point.z + matrix.m13);
                }
                float floor = _isLeapingSlam ? Mathf.Max(0f, transform.position.y - .05f) : 0f;
                _aaaBossModelRoot.transform.position += Vector3.up * (floor - sole);
            }
        }

        private void LateUpdate()
        {
            // A co-op snapshot can change encounter state without toggling the visual.
            SyncHitbox();
            PerformAgentMotion();
            if (State == ElevatorBossState.Charging && _chargeWindup > 0f)
            {
                Vector3 start = transform.position + Vector3.up * .09f;
                _chargeCue.Aim(transform, start, start + _chargeDir * 6f, 1f - _chargeWindup / ChargeWarningSeconds);
            }
            else _chargeCue.Hide();
            if (State == ElevatorBossState.Combat && _isLeapingSlam)
            {
                _slamWarning ??= BossGroundWarning.Create(transform, new Color(1f, .22f, .045f));
                _slamWarning.Show(_slamGround, SlamWaveRadius, _slamElapsed / SlamLeapDuration);
            }
            else _slamWarning?.Hide();
            if (PortalAlarms == null) return;
            bool lit = State == ElevatorBossState.IntroSpeech || IsInCombat || State == ElevatorBossState.Dying;
            if (PortalAlarms.gameObject.activeSelf != lit)
                PortalAlarms.gameObject.SetActive(lit);
            if (!lit) return;
            foreach (var spot in _rotatingSpots)
                spot.transform.Rotate(Vector3.up, 110f * Time.deltaTime, Space.World);
        }

        private void SetReactorGlow(Color emission)
        {
            if (_appliedReactorColor == emission) return;
            _appliedReactorColor = emission;
            foreach (var (skin, slot) in _reactorSlots)
            {
                if (!skin) continue;
                _reactorProperties ??= new MaterialPropertyBlock();
                skin.GetPropertyBlock(_reactorProperties, slot);
                _reactorProperties.SetColor(ReactorEmission, emission);
                skin.SetPropertyBlock(_reactorProperties, slot);
            }
        }

        private void UpdateBossArticulation(float dt)
        {
            _animClock += dt;
            bool staggered = State == ElevatorBossState.StunnedWallCrash;
            bool coreOpen = staggered && ShieldHp <= .01f;
            bool windingCharge = State == ElevatorBossState.Charging && _chargeWindup > 0f;
            float warning = windingCharge ? 1f - _chargeWindup / ChargeWarningSeconds :
                (State == ElevatorBossState.Combat && _isLeapingSlam ? _slamElapsed / SlamLeapDuration : -1f);
            if (State == ElevatorBossState.Combat && _salvoLaneCount > 0)
                warning = _salvoElapsed / SalvoWarningSeconds;
            Color emission = ReactorIdle;
            if (coreOpen)
                emission = Color.Lerp(ReactorIdle, new Color(.65f, 10f, 12f), Mathf.Clamp01(StateTimer / .55f));
            else if (staggered)
                emission = new Color(2.4f, .34f, .02f);
            else if (warning >= 0f)
                emission = Color.Lerp(new Color(4f, .34f, .015f), new Color(7f, 4.5f, 1.8f),
                    Mathf.SmoothStep(0f, 1f, warning));
            SetReactorGlow(emission);
            if (_crimsonEyeLight != null)
            {
                _crimsonEyeLight.color = coreOpen ? new Color(.12f, .84f, 1f) : new Color(1f, .16f, .12f);
                _crimsonEyeLight.intensity = coreOpen ? Mathf.Lerp(.4f, 2f, Mathf.Clamp01(StateTimer / .55f)) :
                    (warning >= 0f ? Mathf.Lerp(.8f, 2.6f, warning) : (Phase >= 3 ? .58f : .38f));
            }

            if (_aaaBossAnimation != null && _aaaBossAnimation.GetClipCount() > 0)
            {
                string desiredKeyword = State switch
                {
                    ElevatorBossState.Charging when windingCharge => "ready|combat|idle",
                    ElevatorBossState.Charging => "run|charge|sprint|walk|combat|idle",
                    ElevatorBossState.StunnedWallCrash => "stun|hit|dizzy|idle",
                    ElevatorBossState.Dying => "death|die|hit|stun|idle",
                    ElevatorBossState.Combat => "combat|fight|attack|ready|idle",
                    ElevatorBossState.IntroSpeech => "roar|taunt|walk|combat|idle",
                    _ => "idle|combat|stand"
                };
                WrapMode desiredWrap = State == ElevatorBossState.Dying ? WrapMode.ClampForever : WrapMode.Loop;
                bool needsRestart = State != ElevatorBossState.Dying && !_aaaBossAnimation.isPlaying;
                if (!string.Equals(_lastBossClipKeyword, desiredKeyword, StringComparison.Ordinal) || needsRestart)
                {
                    _lastBossClipKeyword = desiredKeyword;
                    AaaGlbMeshFixer.EnsureAnimationPlaying(_aaaBossAnimation.gameObject, desiredKeyword, -1f, desiredWrap);
                }
            }

            if (_pelvisPivot == null) return;

            bool stunned = State == ElevatorBossState.StunnedWallCrash;
            bool charging = State == ElevatorBossState.Charging;
            float strideFreq = charging ? 9.5f : 4.2f;
            float strideAmp = (State == ElevatorBossState.Combat || charging) ? (charging ? 26f : 14f) : 0f;
            if (windingCharge) strideAmp = 0f;
            float s = Mathf.Sin(_animClock * strideFreq);
            float breath = Mathf.Sin(_animClock * 2.4f);

            _pelvisPivot.localPosition = new Vector3(0f, (stunned ? 0.96f : 1.135f) + Mathf.Abs(s) * 0.03f, 0f);
            if (_torsoPart != null)
            {
                float pitch = stunned ? 28f : (charging ? 18f : 4f + breath * 2f);
                _torsoPart.localRotation = Quaternion.Euler(pitch, Mathf.Sin(_animClock * 1.4f) * 5f, 0f);
            }
            if (_headPart != null)
            {
                _headPart.localRotation = Quaternion.Euler(stunned ? 18f : -4f, Mathf.Sin(_animClock * 1.9f) * 8f, 0f);
            }
            if (_upperArmL != null)
            {
                float slamArmL = _isLeapingSlam ? -145f : (stunned ? 18f : (-32f + breath * 4f));
                _upperArmL.localRotation = Quaternion.Euler(slamArmL, 14f, -10f);
                if (_forearmL != null) _forearmL.localRotation = Quaternion.Euler(_isLeapingSlam ? -20f : -68f, 9f, 0f);
            }
            if (_upperArmR != null)
            {
                float slamArmR = _isLeapingSlam ? -145f : (stunned ? 18f : (-44f - breath * 4f));
                _upperArmR.localRotation = Quaternion.Euler(slamArmR, -17f, 12f);
                if (_forearmR != null) _forearmR.localRotation = Quaternion.Euler(_isLeapingSlam ? -20f : -57f, -8f, 0f);
            }
            if (_thighL != null)
            {
                _thighL.localRotation = Quaternion.Euler(s * strideAmp, 0f, -3f);
                if (_shinL != null) _shinL.localRotation = Quaternion.Euler(Mathf.Max(0f, -s * strideAmp * 0.85f), 0f, 0f);
            }
            if (_thighR != null)
            {
                _thighR.localRotation = Quaternion.Euler(-s * strideAmp, 0f, 3f);
                if (_shinR != null) _shinR.localRotation = Quaternion.Euler(Mathf.Max(0f, s * strideAmp * 0.85f), 0f, 0f);
            }
        }

        private void UpdateElevatorDoors(float dt)
        {
            if (!_doorsCached) return;
            float targetOpen = (State == ElevatorBossState.Inactive || State == ElevatorBossState.EscapedPursuit) ? 0f : 1f;
            _doorOpenT = Mathf.MoveTowards(_doorOpenT, targetOpen, dt * (State == ElevatorBossState.EscapedPursuit ? 3.5f : 1.1f));

            PositionDoors();
        }

        private void PositionDoors()
        {
            // Retract the 1.204 m relief leaf just behind the 1.185 m clear jamb.
            const float pocketTravel = 1.21f;
            var travel = Vector3.right * (pocketTravel * _doorOpenT);
            if(NorthDoorLeft) NorthDoorLeft.localPosition=_leftDoorClosedPos-travel;
            if(NorthDoorRight) NorthDoorRight.localPosition=_rightDoorClosedPos+travel;
            if(SouthDoorLeft) SouthDoorLeft.localPosition=_southLeftClosed-travel;
            if(SouthDoorRight) SouthDoorRight.localPosition=_southRightClosed+travel;
        }

        private void ShatterBossArenaWallAndIgniteAtrium(bool impact=true)
        {
            _wallShattered = true;
            Vector3 wallPos = DestructibleArenaWall != null ? DestructibleArenaWall.transform.position : new Vector3(0f, 2.1f, -15.8f);

            if (DestructibleArenaWall != null)
            {
                DestructibleArenaWall.SetActive(false);
            }

            if (CombatJuiceVFX.Instance != null)
            {
                if(impact)
                {
                    CombatJuiceVFX.Instance.SpawnShockwaveRing(wallPos, 13.5f, 0.62f);
                    BossOrdnance.Impact(wallPos,Vector3.back);
                    CombatJuiceVFX.Instance.SpawnImpactSparks(wallPos, Vector3.forward, 60, new Color(1f, 0.65f, 0.2f));

                }


            }

            if (!impact) return;
            OfficePropChaos.TriggerBlast(wallPos, 11f, 12.5f);
            PlayerFPSController.Instance?.AddCameraShake(0.75f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("boss_impact", wallPos, 0.8f, 1f);
        }

        private void TickCombat(float dt)
        {
            var player = PlayerFPSController.Instance;
            if (player == null) return;
            if (!dronesLaunched && Phase >= 2 && DronePrefab) {
                dronesLaunched=true;
                for(int i=0;i<2;i++) BossHunterDrone.Deploy(this,i*Mathf.PI,player.transform.position+Vector3.up);
            }

            // Phase 2 & 3 Shockwave Slam leap & stomp sequence
            if (_isLeapingSlam)
            {
                TickShockwaveSlam(dt);
                return;
            }

            Vector3 toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            // Stabilize the launch rack for the last beat: a sidestep must not swing the firing lanes.
            bool bracing = _salvoLaneCount > 0 && _salvoElapsed + dt >= SalvoWarningSeconds - SalvoBraceSeconds;
            if (!bracing && toPlayer.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toPlayer.normalized), 1f - Mathf.Exp(-5.5f * dt));
            }

            float speed = Phase == 3 ? 4.6f : (Phase == 2 ? 3.8f : 3.1f);
            if (!bracing && dist > 6.5f)
            {
                Vector3 next = transform.position + toPlayer.normalized * (speed * dt);
                next.x = Mathf.Clamp(next.x, -16f, 16f);
                next.z = Mathf.Clamp(next.z, -27f, -9.8f);
                next.y = 0.05f;
                MoveArenaBody(next - transform.position, false);
            }

            if (Phase >= 2)
            {
                _slamCooldown = Mathf.Max(0f, _slamCooldown - dt);
            }

            _attackCooldown -= dt;
            if (_salvoLaneCount > 0)
            {
                TickSalvoWarning(dt);
                return;
            }
            if (_attackCooldown <= 0f)
            {
                if (Phase >= 2 && _slamCooldown <= 0f && dist < 14.5f)
                {
                    StartShockwaveSlam();
                }
                else if (Phase >= 2 && dist > 8.5f && UnityEngine.Random.value < 0.42f)
                {
                    StartCharge(toPlayer.normalized);
                }
                else
                {
                    BeginSalvoWarning(player.transform.position + Vector3.up * 1.1f);
                    _attackCooldown = Phase == 3 ? 2.1f : (Phase == 2 ? 2.7f : 3.3f);
                }
            }
        }

        private void StartShockwaveSlam()
        {
            _isLeapingSlam = true;
            _slamElapsed = 0f;
            _slamGround = transform.position;
            _slamCooldown = Phase >= 3 ? 5.8f : 7.8f;
            StudioAudioSystem.Instance?.PlaySfx("boss_siren", 0.78f, 1.55f);
            CombatJuiceVFX.Instance?.SpawnHologramBubble(
                transform.position + Vector3.up * 3.7f,
                LocalizationDB.T("СБРОС КЭША! ПРЫГАЙ!", "CACHE FLUSH! JUMP!"),
                1.8f);
        }

        internal float CoverSlamWarning(Vector3 coverPosition)
        {
            if (!isActiveAndEnabled || State != ElevatorBossState.Combat || !_isLeapingSlam) return 0f;
            Vector3 offset = coverPosition - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > SlamCoverRadius * SlamCoverRadius) return 0f;
            return Mathf.Lerp(.25f, 1f, Mathf.Clamp01(_slamElapsed / SlamLeapDuration));
        }

        private void TickShockwaveSlam(float dt)
        {
            _slamElapsed += dt;
            float t = Mathf.Clamp01(_slamElapsed / SlamLeapDuration);
            transform.position = _slamGround + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.38f);

            if (_slamElapsed >= SlamLeapDuration)
            {
                _isLeapingSlam = false;
                transform.position = _slamGround;
                _attackCooldown = Phase >= 3 ? 1.85f : 2.35f;

                Vector3 slamOrigin = _slamGround;
                float maxRadius = SlamWaveRadius;
                CombatJuiceVFX.Instance?.SpawnExplosionBurst(slamOrigin + Vector3.up * 0.28f, 1.15f);
                OfficePropChaos.TriggerBlast(slamOrigin, maxRadius + 1.2f, 14.0f);
                BossSlamShockwaveRing.Spawn(slamOrigin, maxRadius, 0.88f, Phase >= 3 ? 24f : 20f);

                // Shockwave damages nearby destructible arena cover islands
                var covers = DestructibleBossCover.ActiveCovers;
                for (int i = covers.Count - 1; i >= 0; i--)
                {
                    var cov = covers[i];
                    if (cov == null || cov.IsDestroyed) continue;
                    Vector3 toCov = cov.transform.position - slamOrigin;
                    toCov.y = 0f;
                    if (toCov.sqrMagnitude <= SlamCoverRadius * SlamCoverRadius)
                    {
                        cov.ApplyDamage(new DamageInfo
                        {
                            Amount = 48f,
                            ArmorPiercing = 1f,
                            Kind = DamageKind.Explosion,
                            HitPoint = cov.transform.position + Vector3.up * 0.8f,
                            HitDirection = toCov.sqrMagnitude > 0.01f ? toCov.normalized : Vector3.forward,
                            Instigator = gameObject
                        });
                    }
                }

                PlayerFPSController.Instance?.AddCameraShake(0.68f);
                StudioAudioSystem.Instance?.PlaySfxAtPoint("boss_impact", slamOrigin, 0.8f, 0.96f);
                StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", slamOrigin, 1.0f, 0.62f);
            }
        }

        private void StartCharge(Vector3 dir)
        {
            _isLeapingSlam = false;
            State = ElevatorBossState.Charging;
            _chargeDir = dir;
            StateTimer = 1.65f;
            _chargeWindup = ChargeWarningSeconds;
            StudioAudioSystem.Instance?.PlaySfx("boss_siren", 0.7f, 1.35f);
            CombatJuiceVFX.Instance?.SpawnHologramBubble(transform.position + Vector3.up * 3.7f,
                LocalizationDB.T("ТАРАН! В СТОРОНУ!", "CHARGE! DODGE!"), 1.2f);
        }

        private void TickCharge(float dt)
        {
            if (_chargeWindup > 0f)
            {
                _chargeWindup = Mathf.Max(0f, _chargeWindup - dt);
                return;
            }
            StateTimer -= dt;
            Vector3 next = transform.position + _chargeDir * (13.5f * dt);
            bool hitWall = Mathf.Abs(next.x) > 15.8f || next.z < -27.5f || next.z > -9.2f;

            // Plow straight through and shatter any DestructibleBossCover in the charge path!
            Collider[] chargeHits = Physics.OverlapSphere(transform.position + Vector3.up * 0.9f + _chargeDir * 0.95f, 1.35f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < chargeHits.Length; i++)
            {
                var cover = chargeHits[i].GetComponentInParent<DestructibleBossCover>();
                if (cover != null && !cover.IsDestroyed)
                {
                    cover.ShatterImmediate(_chargeDir);
                }
            }

            if (Physics.Raycast(transform.position + Vector3.up, _chargeDir, out var impact, 1.2f + dt * 13.5f,
                ~0, QueryTriggerInteraction.Ignore))
            {
                var coverHit = impact.collider.GetComponentInParent<DestructibleBossCover>();
                if (coverHit != null && !coverHit.IsDestroyed)
                {
                    coverHit.ShatterImmediate(_chargeDir);
                }
                else if (impact.collider.name.StartsWith("TravertinePillar"))
                {
                    hitWall = true;
                }
            }

            next.x = Mathf.Clamp(next.x, -15.8f, 15.8f);
            next.z = Mathf.Clamp(next.z, -27.5f, -9.2f);
            next.y = 0.05f;
            hitWall |= !MoveArenaBody(next - transform.position, true);

            var player = PlayerFPSController.Instance;
            if (player != null && Vector3.Distance(transform.position, player.transform.position) < 2.2f)
            {
                player.TakeDamage(26f, transform.position);
                if (State != ElevatorBossState.Charging) return;
                State = ElevatorBossState.Combat;
                _attackCooldown = 1.8f;
                return;
            }

            if (hitWall)
            {
                string warning = ShieldHp > .01f
                    ? LocalizationDB.T("ПЕРЕГРЕВ — БЕЙ!", "OVERHEATED — STRIKE!")
                    : LocalizationDB.T("Босс впечатался в стену — ПЕРЕГРЕВ! Бей в ядро!", "Boss crashed into the wall — OVERHEATED! Strike the core!");
                EnterOverheatStun(4.5f, warning);
                return;
            }

            if (StateTimer <= 0f)
            {
                State = ElevatorBossState.Combat;
                _attackCooldown = 1.6f;
            }
        }

        private void TickStunned(float dt)
        {
            StateTimer -= dt;
            if (UnityEngine.Random.value < dt * 6f)
            {
                VolumetricLightningVFX.SpawnBossShieldArcs(transform.position + Vector3.up * 1.65f, 1.95f);
            }
            if (StateTimer <= 0f)
            {
                State = ElevatorBossState.Combat;
                _attackCooldown = 1.5f;
            }
        }

        // Sweep the full body, not a center ray: pillars and door jambs have real width.
        private bool MoveArenaBody(Vector3 displacement, bool charging)
        {
            displacement.y = 0f;
            float distance = displacement.magnitude;
            if (distance < .0001f) return true;
            Vector3 direction = displacement / distance;
            if (!ArenaObstruction(direction, distance, charging, out var hit))
            {
                transform.position += displacement;
                return true;
            }
            float allowed = Mathf.Max(0f, hit.distance - .035f);
            transform.position += direction * Mathf.Min(distance, allowed);
            if (charging) return false;
            Vector3 slide = Vector3.ProjectOnPlane(displacement, hit.normal);
            slide.y = 0f;
            if (slide.sqrMagnitude > .0001f && !ArenaObstruction(slide.normalized, slide.magnitude, false, out _))
                transform.position += slide;
            else
            {
                // A head-on pillar needs a small detour rather than an endless zero slide.
                foreach (float angle in DetourAngles)
                {
                    Vector3 detour = Quaternion.Euler(0f, angle, 0f) * direction;
                    if (ArenaObstruction(detour, distance, false, out _)) continue;
                    transform.position += detour * distance;
                    break;
                }
            }
            Vector3 p = transform.position;
            p.x = Mathf.Clamp(p.x, -16f, 16f);
            p.z = Mathf.Clamp(p.z, -27.5f, -9.2f);
            p.y = .05f;
            transform.position = p;
            return false;
        }

        private bool ArenaObstruction(Vector3 direction, float distance, bool charging, out RaycastHit nearest)
        {
            Vector3 p = transform.position;
            int count = Physics.CapsuleCastNonAlloc(p + Vector3.up * 1.12f, p + Vector3.up * 2.25f,
                1.02f, direction, _movementHits, distance + .035f, ~0, QueryTriggerInteraction.Ignore);
            nearest = default;
            float closest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                var hit = _movementHits[i];
                var collider = hit.collider;
                if (!collider || collider.transform.IsChildOf(transform) || hit.normal.y > .55f ||
                    collider.GetComponentInParent<PlayerFPSController>() || collider.GetComponentInParent<VibeCoderNPC>()) continue;
                var cover = collider.GetComponentInParent<DestructibleBossCover>();
                if (cover && charging)
                {
                    if (!cover.IsDestroyed) cover.ShatterImmediate(direction);
                    continue;
                }
                if (cover && cover.IsDestroyed) continue;
                if (hit.distance >= closest) continue;
                nearest = hit;
                closest = hit.distance;
            }
            return closest < float.PositiveInfinity;
        }

        private void TickMeltdown(float dt)
        {
            StateTimer -= dt;
            if (!_meltdownStarted)
            {
                _meltdownStarted = true;
                _isLeapingSlam = false;
                CombatJuiceVFX.Instance?.TriggerBossMeltdownSequence(transform.position);
                OfficePropChaos.TriggerBlast(transform.position, 14f, 15f);
                StudioAudioSystem.Instance?.PlayBossVo("vo_boss_defeat_twist");
                PlayerFPSController.Instance?.AddCameraShake(0.85f);
            }

            if (StateTimer <= 0.4f && BossVisualRoot != null)
            {
                BossVisualRoot.SetActive(false);
            }

            // The final state will arrive from the host, or be completed
            // locally if leadership changes before the host's decision.
            if (StateTimer <= 0f && !GameSaveSystem.HostOwnsCheckpoint)
            {
                State = ElevatorBossState.Defeated;
                var gsm = GameStateManager.Instance;
                if (gsm != null)
                {
                    gsm.BossDefeated = true;
                    gsm.BossEscapedPursuit = false;
                    StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
                    gsm.SetScreen(GameScreen.EscapeDossier);
                }
            }
        }

        private void CancelSalvoWarning()
        {
            for (int i = 0; i < _salvoLaneCount; i++)
            {
                var sight = _salvoLanes[i].Sight;
                if (sight) sight.gameObject.SetActive(false);
            }
            _salvoLaneCount = 0;
            _salvoElapsed = 0f;
        }

        private SalvoLane GetSalvoLane(int index)
        {
            if (index < _salvoLanes.Count) return _salvoLanes[index];
            var sight = OfficeWarningStroke.Create(transform, index == 0 ? "Missile lock" : "Missile salvo lane");
            var lane = new SalvoLane { Sight = sight };
            _salvoLanes.Add(lane);
            return lane;
        }

        private void BeginSalvoWarning(Vector3 primaryTargetPos)
        {
            int livePlayers = LanCoopSession.Instance != null
                ? Mathf.Clamp(LanCoopSession.Instance.ConnectedPlayerCount, 1, 3)
                : _coopPlayerCount;
            int effectivePlayers = Mathf.Clamp(Mathf.Max(_coopPlayerCount, livePlayers), 1, 3);

            // Cleanly scale missile count across 1 / 2 / 3 players & Phase 1..3
            int baseCount = Phase >= 3 ? 3 : 2;
            int count = baseCount + (effectivePlayers - 1); // 1p: 2/3, 2p: 3/4, 3p: 4/5

            // Gather local player + any active RemotePartnerAvatars so ALL co-op players feel hunted!
            _coopAimTargets.Clear();
            _coopAimTargets.Add(primaryTargetPos);
            var remotePartners = FindObjectsByType<RemotePartnerAvatar>(FindObjectsSortMode.None);
            for (int r = 0; r < remotePartners.Length; r++)
            {
                var partner = remotePartners[r];
                if (partner != null && partner.gameObject.activeInHierarchy)
                {
                    _coopAimTargets.Add(partner.transform.position + Vector3.up * 1.1f);
                }
            }

            // Lock each partner's position and the missile spread before showing the warning.
            _salvoLaneCount = count;
            for (int i = 0; i < count; i++)
            {
                var lane = GetSalvoLane(i);
                Vector3 chosenTarget = _coopAimTargets[i % _coopAimTargets.Count];
                lane.Target = chosenTarget + new Vector3(UnityEngine.Random.Range(-1.35f, 1.35f), 0f, UnityEngine.Random.Range(-1.35f, 1.35f));
                lane.Sight.gameObject.SetActive(true);
            }
            TickSalvoWarning(0f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("solder_zap", transform.position + Vector3.up * 2.4f, .45f, 1.7f);
        }

        private void TickSalvoWarning(float dt)
        {
            _salvoElapsed += dt;
            float progress = Mathf.Clamp01(_salvoElapsed / SalvoWarningSeconds);
            Color signal = Color.Lerp(new Color(1f, .23f, .04f), new Color(1f, .90f, .58f),
                Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.6f, 1f, progress)));
            Vector3 rack = transform.position + Vector3.up * 2.4f;
            for (int i = 0; i < _salvoLaneCount; i++)
            {
                var lane = _salvoLanes[i];
                float offset = (i - (_salvoLaneCount - 1) * .5f) * 1.45f;
                Vector3 origin = rack + transform.right * offset;
                OfficeWarningStroke.Display(lane.Sight, origin, lane.Target, signal, progress);
                if (progress >= 1f)
                    BossTokenMissile.Spawn(origin, (lane.Target - origin).normalized);
            }
            if (progress < 1f) return;
            CancelSalvoWarning();
            StudioAudioSystem.Instance?.PlaySfxAtPoint("chatgun_beam", rack, .60f, .98f);
        }

        public void NotifyEnteredWaterPuddle(bool electrified)
        {
            if (!IsInCombat || (State == ElevatorBossState.StunnedWallCrash && ShieldHp <= .01f)) return;
            ShieldHp = 0f;
            float duration = electrified ? 6.0f : 4.2f;
            if (State == ElevatorBossState.StunnedWallCrash) duration = Mathf.Max(StateTimer, duration);
            _relayRemaining = duration + RelayResetDelay;
            _waterHintTime = 0f;
            EnterOverheatStun(duration, LocalizationDB.T(
                "Короткое замыкание! Щит отключён.",
                "Short circuit! Shield offline.", "短路！护盾已关闭。"));
        }

        private void EnterOverheatStun(float duration, string banner)
        {
            if (_isLeapingSlam)
            {
                _isLeapingSlam = false;
                transform.position = _slamGround;
            }
            CancelSalvoWarning();
            State = ElevatorBossState.StunnedWallCrash;
            StateTimer = duration;
            PlayerFPSController.Instance?.AddCameraShake(0.55f);
            VolumetricLightningVFX.SpawnBossShieldArcs(transform.position + Vector3.up * 1.75f, 2.25f);
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 1f, 0.72f);
            GameStateManager.Instance?.RequestBanner(banner, 3.4f);
        }

        public bool ApplyDamage(DamageInfo info)
        {
            if (!IsInCombat) return false;

            float dmg = info.Amount;
            bool showBurst = ShouldShowHitBurst(info);
            if (ShieldHp > 0.01f)
            {
                float shieldMult = (info.Kind == DamageKind.Bullet || info.Kind == DamageKind.SolderingIron || info.Kind == DamageKind.Electric) ? 1.45f : 0.75f;
                ShieldHp = Mathf.Max(0f, ShieldHp - dmg * shieldMult);
                if (showBurst)
                {
                    TriggerShieldHitRipple(info.HitPoint, 1f);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, 12, Color.cyan);
                    VolumetricLightningVFX.SpawnBossShieldArcs(transform.position + Vector3.up * 1.68f, 2.38f);
                }
                if (_shieldMat != null && _shieldMat.HasProperty(ShieldHealthPropId))
                {
                    _shieldMat.SetFloat(ShieldHealthPropId, Mathf.Clamp01(ShieldHp / Mathf.Max(1f, MaxShieldHp)));
                }
                if (ShieldHp <= 0.01f)
                {
                    StudioAudioSystem.Instance?.PlaySfx("solder_zap", 1f, 1.25f);
                    CombatJuiceVFX.Instance?.SpawnShockwaveRing(transform.position + Vector3.up * 1.5f, 8.5f, 0.45f);
                    CombatJuiceVFX.Instance?.SpawnHologramBubble(transform.position + Vector3.up * 3.6f, LocalizationDB.T("ЩИТ ПРОБИТ!", "SHIELD BROKEN!"), 2.4f);
                    var shift=GameStateManager.Instance;
                    if(shift)
                    {
                        shift.CoffeeCharges=shift.MaxCoffeeCharges;
                        _attackCooldown=Mathf.Max(_attackCooldown,3f);
                        shift.RequestBanner(LocalizationDB.T("Щит пробит. Запас эспрессо пополнен [H]", "Shield down. Espresso refilled [H]"),2.4f);
                    }
                }
                return true;
            }

            bool coreHit = State == ElevatorBossState.StunnedWallCrash;
            if (coreHit) dmg *= 2.0f;
            if (showBurst)
                CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -info.HitDirection, coreHit ? 14 : 7,
                    coreHit ? new Color(.35f, .95f, 1f) : new Color(1f, .56f, .18f));
            Hp = Mathf.Max(0f, Hp - dmg);
            if (Hp <= 0.01f)
            {
                State = ElevatorBossState.Dying;
                StateTimer = MeltdownDuration;
                ClearEncounterAttacks();
                return true;
            }

            // Check phase escalations (66% -> Phase 2, 33% -> Phase 3)
            int previousPhase = Phase;
            float frac = Hp / Mathf.Max(1f, MaxHp);
            if (Phase == 1 && frac <= 0.66f)
            {
                Phase = 2;
                _slamCooldown = 2.8f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 origin = transform.position + Vector3.right * (3 * side);
                    if (!VibeCoderManager.TryFindSpawnPosition(origin, out var spawnPosition)) continue;
                    var rogue = new GameObject("RogueCoder").AddComponent<VibeCoderNPC>();
                    rogue.Initialize(7, spawnPosition);
                    rogue.State = CoderAIState.Combat;
                    _rogues.Add(rogue);
                }
                ShieldHp = MaxShieldHp * 0.75f;
                StudioAudioSystem.Instance?.PlayBossVo("vo_boss_mock_1");
            }
            else if (Phase == 2 && frac <= FinalShieldFraction)
            {
                Phase = 3;
                _slamCooldown = 2.0f;
                ShieldHp = MaxShieldHp;
                StudioAudioSystem.Instance?.PlayBossVo("vo_boss_mock_2");
            }

            if (Phase != previousPhase)
            {
                // Signal the new shield on the boss, not with a floor ring that reads as incoming damage.
                Vector3 chest = transform.position + Vector3.up * 1.65f + transform.forward * .9f;
                TriggerShieldHitRipple(chest, 1.5f);
                CombatJuiceVFX.Instance?.SpawnImpactSparks(chest, Vector3.up, Phase == 3 ? 30 : 18,
                    new Color(.3f, .82f, 1f));
            }
            return true;
        }

        private bool ShouldShowHitBurst(DamageInfo info)
        {
            // Puddles tick every physics step. Never let them consume a player's hit cue.
            if (info.Kind == DamageKind.Electric && !info.Instigator)
            {
                if (Time.time < _nextPuddleBurstTime) return false;
                _nextPuddleBurstTime = Time.time + .20f;
                return true;
            }
            // A shotgun volley is one visual impact, but all pellets still deal damage.
            if (_lastHitBurstFrame == Time.frameCount) return false;
            _lastHitBurstFrame = Time.frameCount;
            return true;
        }

        /// <summary>
        /// Clever alternative Floor 1 ending: juke past the live Boss into the open North Elevator cabin
        /// and slam the doors right in his face — Boss climbs the shaft cables in pursuit!
        /// </summary>
        public void TriggerCleverElevatorEscape()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !gsm.CheckLiftAuthority()) return;

            if (CabinEscapeWindowOpen)
            {
                State = ElevatorBossState.EscapedPursuit;
                SyncHitbox();
                ClearEncounterAttacks();
                StudioAudioSystem.Instance?.StopBossVo();
                gsm.IsFloor2Unlocked = true;
                gsm.BossEscapedPursuit = true;
                gsm.BossDefeated = false;
                StudioAudioSystem.Instance?.PlaySfx("boss_siren", 0.9f, 1.2f);
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
                gsm.SetScreen(GameScreen.EscapeDossier);
            }
            else if (IsDefeated)
            {
                gsm.SetScreen(GameScreen.EscapeDossier);
            }
        }

        private void UpdateShieldVisual(float dt)
        {
            if (EnergyShieldMesh == null) return;
            bool visible = IsInCombat && ShieldHp > 0.1f;
            EnergyShieldMesh.SetActive(visible);
            if (!visible) return;

            if (_shieldMat != null && _shieldMat.HasProperty(ShieldHealthPropId))
            {
                _shieldMat.SetFloat(ShieldHealthPropId, Mathf.Clamp01(ShieldHp / Mathf.Max(1f, MaxShieldHp)));
            }

            EnergyShieldMesh.transform.Rotate(Vector3.up, 14f * dt);

            _shieldArcCooldown -= dt;
            if (_shieldArcCooldown <= 0f)
            {
                _shieldArcCooldown = 0.48f;
                VolumetricLightningVFX.SpawnBossShieldArcs(transform.position + Vector3.up * 1.68f, 2.38f);
            }
        }
    }

    public sealed class BossTokenMissile : MonoBehaviour, IParryable
    {
        private Vector3 _velocity;
        private float _age;
        private bool _parried;
        private GameObject _parrier;

        public static BossTokenMissile Spawn(Vector3 pos, Vector3 dir)
        {
            var go = new GameObject("BossTokenMissile");
            go.transform.position = pos;
            go.transform.rotation = Quaternion.LookRotation(dir);

            var boss = ElevatorBossController.Instance;
            if(boss && boss.RocketPrefab) Instantiate(boss.RocketPrefab,go.transform,false);
            BossOrdnance.Exhaust(go.transform);

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.42f;
            col.isTrigger = true;

            var body=go.AddComponent<Rigidbody>();
            body.isKinematic=true;
            body.useGravity=false;
            var m = go.AddComponent<BossTokenMissile>();
            m._velocity = dir.normalized * 16.5f;
            return m;
        }

        public bool TryParry(Vector3 newDirection, GameObject parrier)
        {
            if (_parried) return false;
            _parried = true;
            _parrier = parrier;
            _age = 0f;

            Vector3 dir = newDirection.normalized;
            var boss = ElevatorBossController.Instance;
            if (boss != null && boss.IsInCombat)
            {
                Vector3 toBoss = (boss.transform.position + Vector3.up * 1.75f - transform.position).normalized;
                if (Vector3.Dot(dir, toBoss) > 0.25f)
                {
                    dir = Vector3.Slerp(dir, toBoss, 0.75f).normalized;
                }
            }

            _velocity = dir * 24f;
            transform.rotation = Quaternion.LookRotation(dir);
            return true;
        }

        private void Update()
        {
            if (ElevatorBossController.AttacksPaused) return;
            float dt = Time.deltaTime;
            _age += dt;
            transform.position += _velocity * dt;
            if (_age > 4.5f || transform.position.y <= 0.12f)
            {
                Detonate();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (detonated || !isActiveAndEnabled || ElevatorBossController.AttacksPaused || other.isTrigger) return;
            if (!_parried)
            {
                if (other.GetComponentInParent<ElevatorBossController>() != null) return;

                // Collide with & damage/shatter DestructibleBossCover islands instead of passing through!
                var cover = other.GetComponentInParent<DestructibleBossCover>();
                if (cover != null && !cover.IsDestroyed)
                {
                    cover.ApplyDamage(new DamageInfo
                    {
                        Amount = 65f,
                        ArmorPiercing = 1f,
                        Kind = DamageKind.Explosion,
                        HitPoint = transform.position,
                        HitDirection = _velocity.normalized,
                        Instigator = ElevatorBossController.Instance != null ? ElevatorBossController.Instance.gameObject : gameObject
                    });
                    Detonate();
                    return;
                }

                var player = other.GetComponentInParent<PlayerFPSController>();
                if (player != null)
                {
                    player.TakeDamage(23f, transform.position);
                }
                Detonate();
                return;
            }

            if (other.GetComponentInParent<PlayerFPSController>() != null) return;
            var boss = other.GetComponentInParent<ElevatorBossController>();
            var dmg = other.GetComponentInParent<IDamageable>();
            if (dmg != null)
            {
                dmg.ApplyDamage(new DamageInfo
                {
                    Amount = 140f,
                    EgoBreakMultiplier = 2.5f,
                    ArmorPiercing = 1f,
                    Kind = DamageKind.Belt,
                    HitPoint = transform.position,
                    HitDirection = _velocity.normalized,
                    Instigator = _parrier
                });
                if (boss != null)
                {
                    GameStateManager.Instance?.RequestBanner(
                        LocalizationDB.T("РАКЕТА ОТРАЖЕНА В БОССА!", "MISSILE DEFLECTED BACK INTO BOSS!", "导弹已反弹命中 Boss！"),
                        2.2f);
                }
            }
            Detonate();
        }

        private bool detonated;
        private void Detonate()
        {
            if (detonated || !isActiveAndEnabled) return;
            detonated=true;
            Vector3 p=transform.position;
            BossOrdnance.Impact(p,-_velocity.normalized);
            var player=PlayerFPSController.Instance;
            if(player)player.AddCameraShake(.22f*Mathf.Clamp01(1-Vector3.Distance(player.transform.position,p)/10));
            HowToVibeCoder.EnvironmentFX.DestructibleOfficeProp.Blast(p,5.2f);
            BossOrdnance.Scorch(p);
            OfficePropChaos.TriggerBlast(p, 5.2f, 8.2f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("boss_impact", p, 0.50f, 1f);
            Destroy(gameObject);
        }
    }

    /// <summary>
    /// Expanding crimson floor shockwave ring emitted by Boss Phase 2 & 3 Shockwave Slam.
    /// Players can jump over the wave (y > 0.68m) to dodge cleanly; grounded hits take shockwave damage!
    /// </summary>
    public sealed class BossSlamShockwaveRing : MonoBehaviour
    {
        private BossGroundWarning _outerRing;
        private BossGroundWarning _innerRing;
        private Light _waveLight;
        private float _maxRadius;
        private float _duration;
        private float _damage;
        private float _age;
        private float _prevRadius;
        private bool _hitLocalPlayer;

        public static void Spawn(Vector3 floorCenter, float maxRadius, float duration, float damage)
        {
            var go = new GameObject("BossSlamShockwaveRing");
            go.transform.position = floorCenter;
            var wave = go.AddComponent<BossSlamShockwaveRing>();
            wave.Initialize(maxRadius, duration, damage);
        }

        private void Initialize(float maxRadius, float duration, float damage)
        {
            _maxRadius = Mathf.Max(3f, maxRadius);
            _duration = Mathf.Max(0.25f, duration);
            _damage = damage;
            _prevRadius = 0.5f;

            _outerRing = BossGroundWarning.CreateRing(transform, "CrimsonWaveOuter");
            _innerRing = BossGroundWarning.CreateRing(transform, "CrimsonWaveCore");

            var lightGo = new GameObject("SlamWaveLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = Vector3.up * 0.65f;
            _waveLight = lightGo.AddComponent<Light>();
            _waveLight.type = LightType.Point;
            _waveLight.color = new Color(1f, 0.18f, 0.12f);
            _waveLight.range = _maxRadius * 1.1f;
            _waveLight.intensity = 6.5f;
            _waveLight.shadows = LightShadows.None;

            UpdateGeometry(0.5f, 1f);
        }

        private void Update()
        {
            if (ElevatorBossController.AttacksPaused) return;

            float dt = Time.deltaTime;
            _age += dt;
            float t = Mathf.Clamp01(_age / _duration);
            float ease = 1f - Mathf.Pow(1f - t, 1.85f);
            float curRadius = Mathf.Lerp(0.5f, _maxRadius, ease);
            float fade = Mathf.Pow(1f - t, 1.2f);

            UpdateGeometry(curRadius, fade);
            if (_waveLight != null) _waveLight.intensity = 6.5f * fade;

            // Check grounded local player crossing the expanding wave front (jumping over y > 0.68m dodges cleanly!)
            if (!_hitLocalPlayer)
            {
                var player = PlayerFPSController.Instance;
                if (player != null)
                {
                    Vector3 delta = player.transform.position - transform.position;
                    delta.y = 0f;
                    float dist = delta.magnitude;
                    if (dist >= _prevRadius - 0.55f && dist <= curRadius + 0.55f)
                    {
                        bool jumpedOver = player.transform.position.y > 0.68f && !player.IsGrounded;
                        if (!jumpedOver)
                        {
                            _hitLocalPlayer = true;
                            player.TakeDamage(_damage, transform.position);
                            if (!isActiveAndEnabled) return; // A knockout cleared this wave and moved the player.
                            player.AddCameraShake(0.45f);
                            Vector3 pushDir = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector3.forward;
                            var cc = player.GetComponent<CharacterController>();
                            if (cc != null && cc.enabled)
                            {
                                cc.Move(pushDir * 1.45f + Vector3.up * 0.22f);
                            }
                        }
                    }
                }
            }

            _prevRadius = curRadius;

            if (_age >= _duration)
            {
                Destroy(gameObject);
            }
        }

        private void UpdateGeometry(float radius, float fade)
        {
            _outerRing.ShowRing(transform.position, radius, Mathf.Lerp(.06f, .38f, fade),
                new Color(3.2f, .24f, .14f, .95f), _maxRadius);
            _innerRing.ShowRing(transform.position, radius * .98f, Mathf.Lerp(.02f, .14f, fade),
                new Color(4.5f, .72f, .35f, 1f), _maxRadius);
        }
    }
}
