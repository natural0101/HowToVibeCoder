using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.UI;
using HowToVibeCoder.VFX;
using UnityEngine;
using UnityEngine.UI;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Full 8-beat first-person 3D Boss Intro Cutscene for «ИИ-АГЕНТ v0.1» in Unity 6 URP.
    /// Faithfully ports HowToVibeCoder/BossIntroCutscene.cs into left-handed Unity coordinates:
    ///   Beat 1: False calm watching the North Elevator 01 sunburst dial & doors beginning to crack open.
    ///   Beat 2: Crimson visor eye snap inside the dark cabin + micro-tremor head whip & horror sting.
    ///   Beat 3: Boss surges through the portal, collar grab, mid-air hoist & explosive 9.1m hurl through
    ///           the Z=-15.8 glass partition onto the burgundy North Wing carpet + bounce skid.
    ///   Beat 4: Lying low on the carpet, dazed glance at the cracked partition & dropped 3D weapon_shotgun_90s.glb,
    ///           then sharp snap-up at the towering titan stomping forward.
    ///   Beat 5: Terminator foot-locked stomps + 4-missile wall-breach salvo erupting past the player with
    ///           orange thruster jets, sparks, flashes, and concussion screen shake.
    ///   Beat 6: Wall blasts wide open -> 360-degree evasive floor dodge roll LEFT across the carpet.
    ///   Beat 7: Physical lunge & shotgun snatch off the floor (hides 3D floor prop, equips SawedOff in WeaponSystem).
    ///   Beat 8: Seamless rise back to FPS eye height as the 2.35:1 cinema letterbox retracts straight into live Combat.
    /// </summary>
    public sealed class BossIntroCutsceneController : MonoBehaviour
    {
        public static BossIntroCutsceneController Instance { get; private set; }

        // Phase durations matching Raylib cinema pacing: 2.3s Repair (1.0x) + 2.4s IntroSpeech at 0.165x (~14.55s)
        public const float RepairPhaseDuration = ElevatorBossController.RepairDuration;
        public const float IntroPlaybackScale = 0.165f;
        public const float IntroPhaseDuration = ElevatorBossController.IntroDuration / IntroPlaybackScale;
        public const float TotalDuration = RepairPhaseDuration + IntroPhaseDuration;

        // Normalized beat anchors (Repairing: r in 0..1; IntroSpeech: u in 0..1)
        private const float CalmPhaseEndR = 0.52f;
        private const float DoorCrackR = 0.76f;
        private const float EyeSnapR = 0.88f;
        private const float GrabConnectU = 0.065f;
        private const float ThrowWindupU = 0.165f;
        private const float ShoveImpactU = 0.195f;
        private const float VisorCloseupFov = 40f;
        // Front of the glass, just before the camera near plane reaches the pane on the throw.
        private const float GlassImpactU = 0.226f;
        private const float FloorLandU = 0.270f;
        private const float SkidEndU = 0.305f;
        private const float GlanceShotgunU = 0.380f;
        private const float LookUpEndU = 0.435f;
        private const float SalvoStartU = 0.585f;
        private const float DodgeRollStartU = 0.652f;
        private const float ExplosionStartU = 0.671f;
        private const float ExplosionEndU = 0.758f;
        private const float DodgeRollEndU = 0.760f;
        private const float GrabStartU = 0.760f;
        private const float GrabClackU = 0.822f;
        private const float ShotgunVanishU = 0.828f;
        private const float PullBackStartU = 0.850f;
        private const float CutsceneMissileExplosionDur = 0.82f;

        // Exact Floor 1 world anchors matching Floor1SceneBuilder & ElevatorBossController
        private static readonly Vector3 NorthElevatorPos = new Vector3(0f, 0f, -8.5f);
        private static readonly Vector3 DestructibleWallPos = new Vector3(0f, 2.1f, -15.8f);
        private static readonly Vector3 DroppedShotgunSlideStartPos = NorthElevatorPos + new Vector3(-0.45f, 0.068f, -8.35f);
        private static readonly Vector3 DroppedShotgunRestPos = new Vector3(-1.72f, 0.068f, -20.35f);
        private static readonly Vector3 KnockedBackStandFootPos = NorthElevatorPos + new Vector3(-1.68f, 0.05f, -12.75f);
        private static readonly Vector3 WallGlancePos = new Vector3(2.45f, 1.55f, -15.80f);
        private static readonly Vector3 DoorEyePos = NorthElevatorPos + new Vector3(-0.08f, 1.64f, -1.98f);
        private static readonly Vector3 GrabAimOffset = new Vector3(-0.08f, 1.74f, -0.35f);

        private const float BarHeight235At1080 = 132f; // 1920 / 2.35 = 817px aperture -> 132px top & bottom bars
        private const float DoorPocketTravel = 1.21f;
        private const float DoorLeafClosedHalfOffset = 0.603f;

        [Header("Behavior")]
        [Tooltip("When enabled, automatically hooks into ElevatorBossController Repairing/IntroSpeech states without an explicit StartCutscene call.")]
        public bool AutoSyncWithBossState = true;

        public bool IsPlaying { get; private set; }
        public float ElapsedTime => _elapsed;
        public float NormalizedTime => Mathf.Clamp01(_elapsed / TotalDuration);
        public float LetterboxProgress => _lastLetterboxProgress;
        public int CurrentBeatIndex => _currentBeatIndex;
        public string CurrentBeatName => GetBeatName(_currentBeatIndex);
        public Canvas OverlayCanvas => _overlayCanvas;

        public readonly struct IntroWalkSample
        {
            public readonly float OffsetZ;
            public readonly float OffsetY;
            public readonly float StridePhase;
            public readonly bool IsMoving;
            public readonly bool LeftSwing;
            public readonly float StepFrac;
            public readonly int CompletedSteps;
            public readonly float StompPulse;
            public readonly float ShovePulse;
            public readonly float Uncoil;

            public IntroWalkSample(
                float offsetZ,
                float offsetY,
                float stridePhase,
                bool isMoving,
                bool leftSwing,
                float stepFrac,
                int completedSteps,
                float stompPulse,
                float shovePulse,
                float uncoil)
            {
                OffsetZ = offsetZ;
                OffsetY = offsetY;
                StridePhase = stridePhase;
                IsMoving = isMoving;
                LeftSwing = leftSwing;
                StepFrac = stepFrac;
                CompletedSteps = completedSteps;
                StompPulse = stompPulse;
                ShovePulse = shovePulse;
                Uncoil = uncoil;
            }
        }

        private readonly struct WalkStep
        {
            public readonly float Start;
            public readonly float End;
            public readonly bool LeftSwing;
            public readonly float Dist;

            public WalkStep(float start, float end, bool leftSwing, float dist)
            {
                Start = start;
                End = end;
                LeftSwing = leftSwing;
                Dist = dist;
            }
        }

        private static readonly WalkStep[] IntroWalkSteps =
        {
            new WalkStep(0.00f, 0.068f, false, 2.05f), // Step 0: Explosive surge past Z=-8.5..-9.15 portal arch to Z=-9.20
            new WalkStep(0.28f, 0.39f, true, 0.88f),   // Step 1: Heavy Terminator stomp onto carpet (Z=-10.08)
            new WalkStep(0.54f, 0.65f, false, 0.88f),  // Step 2: Towering stomp onto compass medallion (Z=-10.96)
            new WalkStep(0.67f, 0.78f, true, 0.84f)    // Step 3: Final plant in open North Arena (Z=-11.80)
        };

        private sealed class CutsceneMissileVisual
        {
            public GameObject Root;
            public GameObject Body;
            public LineRenderer JetCore;
            public LineRenderer JetTail;
            public Light GlowLight;
            public GameObject BlastRoot;
            public Transform FireballMesh;
            public Material FireballMat;
            public BossGroundWarning ShockwaveRing;
            public LineRenderer[] SparkRays;
            public Material SparkMat;
            public Light BlastLight;
        }

        private ElevatorBossController _boss;
        private PlayerFPSController _player;
        private WeaponSystem _weaponSystem;
        private Action _onComplete;

        private bool _isScreenshotPreview;
        private bool _skippedCurrentEncounter;
        private bool _controlsSuspended;
        private bool _prevPlayerControllerEnabled = true;
        private bool _prevWeaponSystemEnabled = true;
        private bool _prevViewmodelActive = true;
        private Pose _prevViewmodelPose;
        private Camera _cutsceneCamera;
        private Pose _prevCameraPose;
        private float _prevCameraFov;
        private ElevatorBossState _previewBossState;
        private float _previewBossTimer;
        private readonly List<(Transform target, Pose pose, bool active)> _previewTargets = new();
        private float _elapsed;
        private int _currentBeatIndex = 1;
        private float _lastLetterboxProgress;
        private int _audioCueMask;
        private AudioClip _cutsceneVoice;
        private int _vfxCueMask;
        private bool _shotgunEquippedInCutscene;
        private bool _wallShatteredInCutscene;

        // Cached Boss skeleton parts (resolved dynamically from BossVisualRoot without editing ElevatorBossController)
        private GameObject _cachedBossVisualRoot;
        private Transform _bossPelvis;
        private Transform _bossTorso;
        private Transform _bossHead;
        private Transform _bossUpperArmL;
        private Transform _bossForearmL;
        private Transform _bossUpperArmR;
        private Transform _bossForearmR;
        private Transform _bossThighL;
        private Transform _bossShinL;
        private Transform _bossThighR;
        private Transform _bossShinR;
        private Light _bossEyeLight;
        private Light _armorKeyLight;
        private Light _armorRimLight;
        private float _restKeyIntensity;
        private float _restRimIntensity;
        private Renderer _bossVisorRenderer;
        private float _restEyeIntensity;
        private float _restEyeRange;
        private MaterialPropertyBlock _restVisorProperties;
        private MaterialPropertyBlock _visorProperties;
        private Color _restVisorEmission;
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        // Cached North Elevator door closed positions (computed symmetrically from midpoint so SeekForScreenshot never drifts)
        private bool _doorsCached;
        private Vector3 _doorLeftClosedLocal;
        private Vector3 _doorRightClosedLocal;

        // Cutscene 3D world props (dropped shotgun + 4-missile wall-breach salvo + preview atrium fires)
        private GameObject _propsRoot;
        private GameObject _droppedShotgunRoot;
        private Light _droppedShotgunLight;
        private readonly CutsceneMissileVisual[] _missiles = new CutsceneMissileVisual[4];
        private readonly Vector3[] _missileOrigins = new Vector3[4];
        private readonly bool[] _missileOriginLocked = new bool[4];
        private readonly List<GameObject> _spawnedAtriumFires = new List<GameObject>(4);

        // Cinema 2.35:1 uGUI Overlay (ScreenSpaceOverlay, sortingOrder 120 above GameUIManager's 50)
        private Canvas _overlayCanvas;
        private GameObject _overlayRoot;
        private RectTransform _topBar;
        private RectTransform _bottomBar;
        private Image _flashOverlay;
        private Image _leftVignette;
        private Image _rightVignette;
        private Text _bossTitleText;
        private Text _subtitleSpeakerText;
        private Text _subtitleLineText;
        private CanvasGroup _subtitleGroup;
        private CanvasGroup _skipHintGroup;
        private Text _skipSpaceKeyText;
        private Text _skipEscKeyText;
        private Text _skipActionLabel;
        private Texture2D _leftGradientTex;
        private Texture2D _rightGradientTex;
        private Sprite _leftGradientSprite;
        private Sprite _rightGradientSprite;
        private CanvasGroup _playingHudGroup;
        private float _prevHudAlpha;

        // Procedural materials tracked for clean teardown
        private readonly List<Material> _ownedMaterials = new List<Material>();

        public static BossIntroCutsceneController EnsureInstance()
        {
            if (Instance != null) return Instance;
            var existing = FindFirstObjectByType<BossIntroCutsceneController>();
            if (existing != null)
            {
                Instance = existing;
                return existing;
            }
            var go = new GameObject("BossIntroCutsceneController");
            return go.AddComponent<BossIntroCutsceneController>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                DestroySafe(this);
                return;
            }
            Instance = this;
            LocalizationDB.OnLanguageChanged += HandleLanguageChanged;
        }

        private void HandleLanguageChanged(string _)
        {
            RefreshOverlayFonts();
        }

        private void RefreshOverlayFonts()
        {
            if (_bossTitleText != null) _bossTitleText.font = LocalizationDB.GetDisplayFont();
            Font font = LocalizationDB.GetBodyFont();
            if (font == null) return;
            if (_subtitleSpeakerText != null) _subtitleSpeakerText.font = font;
            if (_subtitleLineText != null) _subtitleLineText.font = font;
            if (_skipSpaceKeyText != null) _skipSpaceKeyText.font = font;
            if (_skipEscKeyText != null) _skipEscKeyText.font = font;
            if (_skipActionLabel != null) _skipActionLabel.font = font;
        }

        private void OnDisable()
        {
            CancelCutscene();
        }

        private void OnDestroy()
        {
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
            if (Instance == this) Instance = null;
            DestroySafe(_propsRoot);
            DestroySafe(_overlayRoot);
            CleanupRuntimeResources();
        }

        private void Update()
        {
            if (_isScreenshotPreview) return;

            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentScreen != GameScreen.Playing) return;

            if (!IsPlaying)
            {
                if (AutoSyncWithBossState)
                {
                    TryAutoEngageFromBossState();
                }
                return;
            }
            if (CancelIfEncounterEnded()) return;

            // Localized skip via Space or Escape
            if (GameInput.GetKeyDown(KeyCode.Space) || GameInput.GetKeyDown(KeyCode.Escape))
            {
                SkipCutscene();
                return;
            }

            float dt = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.deltaTime;
            _elapsed += Mathf.Max(0f, dt);

            if (_elapsed >= TotalDuration)
            {
                FinishCutscene(wasSkipped: false);
                return;
            }

            EvaluateTimeline(_elapsed, isLivePlayback: true);
        }

        private void LateUpdate()
        {
            if (!IsPlaying || CancelIfEncounterEnded()) return;
            var gsm = GameStateManager.Instance;
            if (!_isScreenshotPreview && gsm != null && gsm.CurrentScreen != GameScreen.Playing) return;
            // Re-assert camera, boss walkout/articulation, doors, and viewmodel after ElevatorBossController.Update
            ApplyFrameEvaluation(_elapsed, triggerOneShots: false);
        }

        /// <summary>
        /// Starts the full 8-beat first-person Boss Intro Cutscene, synchronizing ElevatorBossController
        /// through Repairing -> IntroSpeech -> Combat and returning control seamlessly at the end.
        /// </summary>
        public void StartCutscene(ElevatorBossController boss, PlayerFPSController player, Action onComplete = null)
        {
            if (!isActiveAndEnabled) return;
            CancelCutscene();
            _boss = boss != null ? boss : ElevatorBossController.Instance;
            _player = player != null ? player : PlayerFPSController.Instance;
            _weaponSystem = _player != null ? _player.GetComponent<WeaponSystem>() : WeaponSystem.Instance;
            _onComplete = onComplete;

            _isScreenshotPreview = false;
            _skippedCurrentEncounter = false;
            _elapsed = 0f;
            _doorsCached = false;
            _audioCueMask = 0;
            _vfxCueMask = 0;
            _shotgunEquippedInCutscene = false;
            _wallShatteredInCutscene = false;
            ClearSpawnedAtriumFires();
            Array.Clear(_missileOriginLocked, 0, _missileOriginLocked.Length);

            if (_boss != null) _boss.EnsureVisuals();
            EnsureOverlayUi();
            EnsureSceneProps();
            CacheBossRigAndDoors();
            SuspendPlayerControl();

            if (_boss != null)
            {
                if (_boss.DestructibleArenaWall != null) _boss.DestructibleArenaWall.SetActive(true);
                if (_boss.EnergyShieldMesh != null) _boss.EnergyShieldMesh.SetActive(false);
                _boss.State = ElevatorBossState.Repairing;
                _boss.StateTimer = ElevatorBossController.RepairDuration;
                _boss.transform.position = NorthElevatorPos + new Vector3(0f, 0.21f, 1.35f);
                _boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            StudioAudioSystem.Instance?.PlayMusic(MusicTrack.BossFight);

            IsPlaying = true;
            if (_overlayRoot != null) _overlayRoot.SetActive(true);

            EvaluateTimeline(0f, isLivePlayback: true);
        }

        /// <summary>
        /// Immediately skips the cutscene, resolves wall breach + shotgun equip + player combat placement,
        /// advances ElevatorBossController into Combat, and restores player FPS control.
        /// </summary>
        public void SkipCutscene()
        {
            if (!IsPlaying || CancelIfEncounterEnded()) return;
            // ResetAfterKnockout also calls SkipCutscene, before switching the screen.
            if (_isScreenshotPreview || (_player != null && _player.Health <= 0f))
            {
                CancelCutscene();
                return;
            }
            _skippedCurrentEncounter = true;
            FinishCutscene(wasSkipped: true);
        }

        /// <summary>
        /// Deterministically positions camera, boss, doors, destructible wall, dropped 3D shotgun,
        /// 4-missile wall-breach salvo + sparks/explosions, and 2.35:1 cinema letterbox overlay
        /// at any exact timestamp (0 .. TotalDuration) for headless screenshot verification.
        /// </summary>
        public void SeekForScreenshot(float secondsFromStart)
        {
            if (!isActiveAndEnabled || float.IsNaN(secondsFromStart)) return;
            if (IsPlaying && !_isScreenshotPreview) CancelCutscene();
            if (_boss == null) _boss = ElevatorBossController.Instance != null ? ElevatorBossController.Instance : FindFirstObjectByType<ElevatorBossController>();
            if (_player == null) _player = PlayerFPSController.Instance != null ? PlayerFPSController.Instance : FindFirstObjectByType<PlayerFPSController>();
            if (_weaponSystem == null)
                _weaponSystem = _player != null ? _player.GetComponent<WeaponSystem>() : (WeaponSystem.Instance != null ? WeaponSystem.Instance : FindFirstObjectByType<WeaponSystem>());
            if (_boss != null) _boss.EnsureVisuals();

            if (!_isScreenshotPreview)
            {
                _doorsCached = false;
                CacheBossRigAndDoors();
                CapturePreviewTargets();
                _shotgunEquippedInCutscene = false;
                _wallShatteredInCutscene = false;
                _isScreenshotPreview = true;
                IsPlaying = true;
            }
            _elapsed = Mathf.Clamp(secondsFromStart, 0f, TotalDuration);
            Array.Clear(_missileOriginLocked, 0, _missileOriginLocked.Length);

            EnsureOverlayUi();
            EnsureSceneProps();
            SuspendPlayerControl();

            if (_overlayRoot != null) _overlayRoot.SetActive(true);

            ApplyFrameEvaluation(_elapsed, triggerOneShots: false);
            Canvas.ForceUpdateCanvases();
        }

        /// <summary>
        /// Deterministically evaluates the entire cutscene at normalized progress t in [0..1].
        /// </summary>
        public void EvaluateAtNormalizedTime(float t)
        {
            SeekForScreenshot(Mathf.Clamp01(t) * TotalDuration);
        }

        /// <summary>
        /// Alias for headless capture tooling: seeks and evaluates the cutscene at an exact elapsed second timestamp.
        /// </summary>
        public void CaptureCutsceneAtTime(float elapsed)
        {
            SeekForScreenshot(elapsed);
        }

        /// <summary>
        /// Exits deterministic screenshot preview mode, hides temporary cutscene props/overlay, and restores controls.
        /// </summary>
        public void EndScreenshotPreview()
        {
            if (_isScreenshotPreview) CancelCutscene();
        }

        /// <summary>
        /// Passive state-driven synchronization helper when ElevatorBossController advances its own timers.
        /// </summary>
        public void SyncFromBossState(ElevatorBossController boss, PlayerFPSController player)
        {
            if (!isActiveAndEnabled || _isScreenshotPreview || boss == null) return;
            if (boss.State != ElevatorBossState.Repairing && boss.State != ElevatorBossState.IntroSpeech)
            {
                if (IsPlaying && _boss == boss)
                {
                    if (boss.State == ElevatorBossState.Combat) FinishCutscene(wasSkipped: false);
                    else CancelCutscene();
                }
                if (boss.State == ElevatorBossState.Inactive) _skippedCurrentEncounter = false;
                return;
            }

            if (_skippedCurrentEncounter) return;

            bool repairing = boss.State == ElevatorBossState.Repairing;
            float phaseDuration = repairing ? ElevatorBossController.RepairDuration : ElevatorBossController.IntroDuration;
            float progress = float.IsNaN(boss.StateTimer) ? 0f : 1f - Mathf.Clamp01(boss.StateTimer / phaseDuration);
            float mappedElapsed = repairing ? progress * RepairPhaseDuration : RepairPhaseDuration + progress * IntroPhaseDuration;

            if (!IsPlaying || _boss != boss) StartCutscene(boss, player, null);
            _elapsed = Mathf.Clamp(mappedElapsed, 0f, TotalDuration);
            EvaluateTimeline(_elapsed, isLivePlayback: true);
        }

        private void TryAutoEngageFromBossState()
        {
            if (Application.isBatchMode) return;

            var boss = ElevatorBossController.Instance;
            if (boss == null) return;

            if (boss.State == ElevatorBossState.Inactive || boss.State == ElevatorBossState.Defeated)
            {
                _skippedCurrentEncounter = false;
                if (boss.State == ElevatorBossState.Inactive && _spawnedAtriumFires.Count > 0)
                {
                    ClearSpawnedAtriumFires();
                }
                return;
            }

            if (_skippedCurrentEncounter) return;

            if (boss.State == ElevatorBossState.Repairing || boss.State == ElevatorBossState.IntroSpeech)
            {
                SyncFromBossState(boss, PlayerFPSController.Instance);
            }
        }

        private void EvaluateTimeline(float elapsed, bool isLivePlayback)
        {
            ApplyFrameEvaluation(elapsed, triggerOneShots: isLivePlayback);
        }

        private void ApplyFrameEvaluation(float elapsed, bool triggerOneShots)
        {
            bool isRepair = elapsed < RepairPhaseDuration;
            float r = isRepair ? Mathf.Clamp01(elapsed / RepairPhaseDuration) : 1f;
            float u = isRepair ? 0f : Mathf.Clamp01((elapsed - RepairPhaseDuration) / IntroPhaseDuration);

            _currentBeatIndex = ComputeBeatIndex(isRepair, r, u);

            // 1. Synchronize ElevatorBossController state, timer, doors, wall, position, and articulation
            IntroWalkSample walk = isRepair
                ? new IntroWalkSample(1.35f, 0.16f, 0f, false, false, 0f, 0, 0f, 0f, 0f)
                : EvalIntroWalk(u);

            SyncBossTransformAndState(isRepair, r, u, walk, triggerOneShots);

            // 2. Dropped 3D shotgun prop (slides out during Beat 3 throw, waits on left runner through Beat 4-6, snatched in Beat 7)
            UpdateDroppedShotgunProp(isRepair, u, triggerOneShots);

            // 3. 4-missile wall-breach salvo (Beat 5-6) + deterministic sparks, fireballs & shockwaves
            UpdateMissileSalvoVisuals(isRepair, u, triggerOneShots);

            // 4. First-person camera choreography (Beats 1..8)
            ApplyCutsceneCamera(elapsed, isRepair, r, u, walk);

            // 5. Viewmodel suppression (hidden Beats 1..7, returns smoothly in Beat 8 holding SawedOff)
            UpdateViewmodelVisibility(isRepair, u);

            // 6. Playing HUD fade (0 during Beats 1..7, fades back in during Beat 8)
            float hudAlpha = ComputeHudAlpha(isRepair, u);
            SetPlayingHudAlpha(hudAlpha);

            // 7. 2.35:1 cinema letterbox bars, flashes, edge vignettes, subtitles & localized skip keycaps
            UpdateOverlayUi(elapsed, isRepair, r, u);

            // 8. One-shot SFX / VO cues during live playback
            if (triggerOneShots)
            {
                TriggerAudioCues(isRepair, r, u);
            }
        }

        private void SyncBossTransformAndState(bool isRepair, float r, float u, IntroWalkSample walk, bool triggerOneShots)
        {
            if (_boss == null) return;

            CacheBossRigAndDoors();

            if (isRepair)
            {
                _boss.State = ElevatorBossState.Repairing;
                _boss.StateTimer = Mathf.Max(0.05f, ElevatorBossController.RepairDuration * (1f - r));

                if (_boss.BossVisualRoot != null)
                {
                    bool revealSilhouette = r >= 0.48f;
                    if (_boss.BossVisualRoot.activeSelf != revealSilhouette)
                        _boss.BossVisualRoot.SetActive(revealSilhouette);
                }
                if (_boss.EnergyShieldMesh != null && _boss.EnergyShieldMesh.activeSelf)
                    _boss.EnergyShieldMesh.SetActive(false);

                // Doors stay closed during Beat 1A false calm, then crack open slightly right at Beat 2 eye snap
                float doorOpen = SmoothStep((r - DoorCrackR) / (1f - DoorCrackR)) * 0.22f;
                ApplyNorthDoorOpen(doorOpen);

                if (_boss.DestructibleArenaWall != null && !_boss.DestructibleArenaWall.activeSelf)
                    _boss.DestructibleArenaWall.SetActive(true);

                _boss.transform.position = NorthElevatorPos + new Vector3(0f, 0.21f, 1.35f);
                _boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            }
            else
            {
                // Combat takes ownership only after FinishCutscene has released player control.
                _boss.State = ElevatorBossState.IntroSpeech;
                _boss.StateTimer = Mathf.Max(0.05f, ElevatorBossController.IntroDuration * (1f - u));

                if (_boss.BossVisualRoot != null && !_boss.BossVisualRoot.activeSelf)
                    _boss.BossVisualRoot.SetActive(true);
                if (_boss.EnergyShieldMesh != null)
                    _boss.EnergyShieldMesh.SetActive(u >= 0.94f);

                // Violent mechanical slam-open at start of Beat 3
                float doorOpen = Mathf.Lerp(0.22f, 1f, SmoothStep(u / 0.045f));
                ApplyNorthDoorOpen(doorOpen);

                // Foot-locked world placement matching EvalIntroWalk
                _boss.transform.position = NorthElevatorPos + new Vector3(0f, walk.OffsetY + 0.05f, walk.OffsetZ);
                _boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

                // The throw breaks the glass; the later salvo detonates in the opening.
                bool glassIntact = u < GlassImpactU;
                if (_boss.DestructibleArenaWall != null && _boss.DestructibleArenaWall.activeSelf != glassIntact)
                {
                    _boss.DestructibleArenaWall.SetActive(glassIntact);
                    if (!glassIntact && triggerOneShots)
                        CombatJuiceVFX.Instance?.SpawnGlassShatterBurst(DestructibleWallPos + Vector3.right * 0.8f, Vector3.forward, Vector3.back);
                }

                bool breached = u >= ExplosionStartU;
                if (breached && !_wallShatteredInCutscene)
                {
                    _wallShatteredInCutscene = true;
                    EnsureAtriumFirePillars(triggerBurstVfx: triggerOneShots);
                }
                else if (!breached && _wallShatteredInCutscene && _isScreenshotPreview)
                {
                    _wallShatteredInCutscene = false;
                    ClearSpawnedAtriumFires();
                }

                if (_boss.PortalAlarms != null && !_boss.PortalAlarms.gameObject.activeSelf)
                {
                    _boss.PortalAlarms.gameObject.SetActive(true);
                }
            }

            ApplyBossArticulation(isRepair, r, u, walk);
        }

        private void ApplyBossArticulation(bool isRepair, float r, float u, IntroWalkSample walk)
        {
            // Let the blue back edge read through the door slit before the crimson eye ignites.
            // The front plates emerge during the grab and regain their combat fill on the low-angle look up.
            float doorEdge = isRepair ? SmoothStep((r - DoorCrackR) / (EyeSnapR - DoorCrackR)) : 1f;
            float grab = SmoothStep(u / GrabConnectU);
            float lookUp = SmoothStep((u - GlanceShotgunU) / (LookUpEndU - GlanceShotgunU));
            if (_armorRimLight != null)
                _armorRimLight.intensity = _restRimIntensity * doorEdge * Mathf.Lerp(1.65f, 1f, lookUp);
            if (_armorKeyLight != null)
                _armorKeyLight.intensity = _restKeyIntensity * Mathf.Lerp(0.06f + 0.32f * grab, 1f, lookUp);

            // One envelope for the visor and its spill: ignite, hold through the grab,
            // then settle to the rig's own light as the camera returns to the player.
            float ignition = isRepair ? SmoothStep((r - EyeSnapR) / 0.06f) : 1f;
            float settle = SmoothStep((u - ShoveImpactU) / (SkidEndU - ShoveImpactU));
            float handoff = SmoothStep((u - PullBackStartU) / (1f - PullBackStartU));
            if (_bossEyeLight != null)
            {
                float lit = Mathf.Lerp(3.2f, 1.65f, settle) + 0.12f * Mathf.Sin(u * 32f);
                _bossEyeLight.intensity = Mathf.Lerp(Mathf.Lerp(0.05f, lit, ignition), _restEyeIntensity, handoff);
                _bossEyeLight.range = Mathf.Lerp(Mathf.Lerp(0.4f, 3.6f, ignition), _restEyeRange, handoff);
            }

            if (_bossVisorRenderer != null && _visorProperties != null)
            {
                float eyePower = Mathf.Lerp(0.15f, Mathf.Lerp(1.65f, 1.1f, settle), ignition);
                _visorProperties.SetColor(EmissionColor, Color.Lerp(new Color(7.5f, 0.55f, 0.25f) * eyePower, _restVisorEmission, handoff));
                _bossVisorRenderer.SetPropertyBlock(_visorProperties);
            }

            if (_bossPelvis == null) return;

            if (isRepair)
            {
                // Hunched looming silhouette inside the dark elevator cab, snapping head up at Beat 2 eye snap
                float wake = SmoothStep((r - EyeSnapR) / 0.08f);
                _bossPelvis.localPosition = new Vector3(0f, 1.02f + 0.04f * wake, 0f);
                if (_bossTorso != null) _bossTorso.localRotation = Quaternion.Euler(14f - 6f * wake, 0f, 0f);
                if (_bossHead != null) _bossHead.localRotation = Quaternion.Euler(22f - 28f * wake, 0f, 0f);
                if (_bossUpperArmL != null) _bossUpperArmL.localRotation = Quaternion.Euler(-24f, 10f, -8f);
                if (_bossForearmL != null) _bossForearmL.localRotation = Quaternion.Euler(-52f, 6f, 0f);
                if (_bossUpperArmR != null) _bossUpperArmR.localRotation = Quaternion.Euler(-28f, -12f, 10f);
                if (_bossForearmR != null) _bossForearmR.localRotation = Quaternion.Euler(-48f, -6f, 0f);
                if (_bossThighL != null) _bossThighL.localRotation = Quaternion.Euler(-6f, 0f, -3f);
                if (_bossShinL != null) _bossShinL.localRotation = Quaternion.Euler(12f, 0f, 0f);
                if (_bossThighR != null) _bossThighR.localRotation = Quaternion.Euler(6f, 0f, 3f);
                if (_bossShinR != null) _bossShinR.localRotation = Quaternion.Euler(8f, 0f, 0f);
                return;
            }

            // Foot-locked Terminator stride + Beat 3 collar grab/hurl + Beat 5 right-arm missile cannon aim
            float crouchUnderLintel = 1f - walk.Uncoil;
            float strideSin = Mathf.Sin(walk.StridePhase);
            float legSwingAmp = walk.IsMoving ? 24f : 5f;
            float bobY = Mathf.Abs(strideSin) * (walk.IsMoving ? 0.045f : 0.01f) - crouchUnderLintel * 0.14f - walk.StompPulse * 0.03f;

            _bossPelvis.localPosition = new Vector3(0f, 1.135f + bobY, 0f);

            // Torso twists violently during Beat 3 wind-up & sidearm throw
            float torsoPitch = 14f * crouchUnderLintel + 8f * walk.ShovePulse;
            float torsoYaw = 0f;
            if (u >= ThrowWindupU && u < FloorLandU)
            {
                float tf = SmoothStep((u - ThrowWindupU) / (ShoveImpactU - ThrowWindupU));
                float release = SmoothStep((u - ShoveImpactU) / (FloorLandU - ShoveImpactU));
                torsoYaw = Mathf.Lerp(-24f * tf, 34f, release);
            }
            if (_bossTorso != null)
            {
                _bossTorso.localRotation = Quaternion.Euler(torsoPitch, torsoYaw, 0f);
            }

            if (_bossHead != null)
            {
                float headPitch = u < FloorLandU ? -6f : -4f + Mathf.Sin(u * 18f) * 2.5f;
                _bossHead.localRotation = Quaternion.Euler(headPitch, -torsoYaw * 0.45f, 0f);
            }

            // Left arm: giant armored hand lunges into camera lens for Beat 3 collar grab, hoists & hurls!
            if (_bossUpperArmL != null)
            {
                float grabReach = u < FloorLandU ? 1f : 1f - SmoothStep((u - FloorLandU) / 0.09f);
                float armPitchL = Mathf.Lerp(-32f, -86f, grabReach) + walk.ShovePulse * 24f;
                float armYawL = Mathf.Lerp(14f, 6f, grabReach) + walk.ShovePulse * 38f;
                _bossUpperArmL.localRotation = Quaternion.Euler(armPitchL, armYawL, -10f);
                if (_bossForearmL != null)
                {
                    float forePitchL = Mathf.Lerp(-68f, -14f, grabReach);
                    _bossForearmL.localRotation = Quaternion.Euler(forePitchL, 8f, 0f);
                }
            }

            // Right arm: raises TOKEN-GUN 98 cannon forward to launch Beat 5 4-missile salvo
            if (_bossUpperArmR != null)
            {
                float aimSalvo = SmoothStep((u - LookUpEndU) / 0.12f) * (1f - SmoothStep((u - DodgeRollEndU) / 0.12f));
                float recoil = (u >= SalvoStartU && u < ExplosionStartU + 0.04f)
                    ? Mathf.Abs(Mathf.Sin((u - SalvoStartU) * 140f)) * 12f
                    : 0f;
                float armPitchR = Mathf.Lerp(-44f, -82f, aimSalvo) + recoil;
                _bossUpperArmR.localRotation = Quaternion.Euler(armPitchR, -14f, 10f);
                if (_bossForearmR != null)
                {
                    float forePitchR = Mathf.Lerp(-57f, -16f, aimSalvo);
                    _bossForearmR.localRotation = Quaternion.Euler(forePitchR, -6f, 0f);
                }
            }

            // Legs: biomechanical foot-locked walkout
            if (_bossThighL != null)
            {
                _bossThighL.localRotation = Quaternion.Euler(strideSin * legSwingAmp, 0f, -3f);
                if (_bossShinL != null)
                    _bossShinL.localRotation = Quaternion.Euler(Mathf.Max(0f, -strideSin * legSwingAmp * 0.9f), 0f, 0f);
            }
            if (_bossThighR != null)
            {
                _bossThighR.localRotation = Quaternion.Euler(-strideSin * legSwingAmp, 0f, 3f);
                if (_bossShinR != null)
                    _bossShinR.localRotation = Quaternion.Euler(Mathf.Max(0f, strideSin * legSwingAmp * 0.9f), 0f, 0f);
            }
        }

        private void UpdateDroppedShotgunProp(bool isRepair, float u, bool triggerOneShots)
        {
            if (_droppedShotgunRoot == null) return;

            bool showFloorShotgun = !isRepair && u >= 0.22f && u < ShotgunVanishU;
            if (_droppedShotgunRoot.activeSelf != showFloorShotgun)
                _droppedShotgunRoot.SetActive(showFloorShotgun);

            if (showFloorShotgun)
            {
                float slide = SmoothStep((u - 0.22f) / 0.16f);
                Vector3 pos = Vector3.Lerp(DroppedShotgunSlideStartPos, DroppedShotgunRestPos, slide);
                float yaw = -42f + 166f * slide;
                _droppedShotgunRoot.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 90f));

                if (_droppedShotgunLight != null)
                {
                    // Gentle warm glint during Beat 4 glance & Beat 7 grab so player instantly reads the 3D shotgun
                    float reveal = SmoothStep((u - 0.22f) / (GlanceShotgunU - 0.22f));
                    float fade = 1f - SmoothStep((u - GrabStartU) / (ShotgunVanishU - GrabStartU));
                    _droppedShotgunLight.transform.position = pos + Vector3.up * 0.36f;
                    _droppedShotgunLight.intensity = 1.45f * reveal * fade;
                }
            }

            // Beat 7 physical shotgun snatch -> equip SawedOff in WeaponSystem
            if (!isRepair && u >= ShotgunVanishU && !_shotgunEquippedInCutscene)
            {
                _shotgunEquippedInCutscene = true;
                if (_isScreenshotPreview) ShowPreviewShotgun();
                else EquipShotgunInWeaponSystem();
            }
            else if ((isRepair || u < ShotgunVanishU) && _shotgunEquippedInCutscene && _isScreenshotPreview)
            {
                _shotgunEquippedInCutscene = false;
            }
        }

        private void UpdateMissileSalvoVisuals(bool isRepair, float u, bool triggerOneShots)
        {
            float rocketTime = (!isRepair && u >= SalvoStartU) ? (u - SalvoStartU) / 0.12f : -1f;

            if (rocketTime < 0f)
            {
                for (int i = 0; i < _missiles.Length; i++)
                {
                    if (_missiles[i]?.Root != null && _missiles[i].Root.activeSelf)
                        _missiles[i].Root.SetActive(false);
                }
                return;
            }

            Vector3 bossPos = _boss != null ? _boss.transform.position : NorthElevatorPos + new Vector3(0f, 0.05f, -2.46f);
            float clock = _elapsed;

            for (int i = 0; i < 4; i++)
            {
                var mv = _missiles[i];
                if (mv == null || mv.Root == null) continue;

                float localT = rocketTime - GetMissileStagger(i);
                if (localT < 0f)
                {
                    if (mv.Root.activeSelf) mv.Root.SetActive(false);
                    continue;
                }

                float flightDur = GetMissileFlightDur(i);
                Vector3 origin = ResolveMissileOrigin(i, bossPos);
                Vector3 target = GetMissileTarget(i);
                float ti = localT / flightDur;

                if (ti < 1f)
                {
                    // In-flight 3D prop_token_missile + glowing orange thruster jet
                    if (!mv.Root.activeSelf) mv.Root.SetActive(true);
                    if (mv.Body != null && !mv.Body.activeSelf) mv.Body.SetActive(true);
                    if (mv.BlastRoot != null && mv.BlastRoot.activeSelf) mv.BlastRoot.SetActive(false);

                    Vector3 pos = EvalMissilePos(origin, target, ti, i);
                    Vector3 prevPos = EvalMissilePos(origin, target, Mathf.Max(0f, ti - 0.03f), i);
                    Vector3 dir = (pos - prevPos).sqrMagnitude > 1e-6f ? (pos - prevPos).normalized : (target - origin).normalized;

                    mv.Root.transform.position = pos;
                    if (mv.Body != null)
                    {
                        mv.Body.transform.position = pos;
                        mv.Body.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
                    }

                    float flicker = 0.92f + 0.08f * Mathf.Sin(clock * 26f + i * 2.3f);
                    Vector3 nozzle = pos - dir * 0.42f;
                    Vector3 jetMid = nozzle - dir * (0.42f * flicker);
                    Vector3 jetTip = nozzle - dir * (0.98f * flicker);

                    if (mv.JetCore != null)
                    {
                        mv.JetCore.enabled = true;
                        mv.JetCore.SetPosition(0, nozzle);
                        mv.JetCore.SetPosition(1, jetMid);
                        mv.JetCore.startWidth = 0.14f * flicker;
                        mv.JetCore.endWidth = 0.085f * flicker;
                    }
                    if (mv.JetTail != null)
                    {
                        mv.JetTail.enabled = true;
                        mv.JetTail.SetPosition(0, jetMid);
                        mv.JetTail.SetPosition(1, jetTip);
                        mv.JetTail.startWidth = 0.095f * flicker;
                        mv.JetTail.endWidth = 0.015f;
                    }
                    if (mv.GlowLight != null)
                    {
                        mv.GlowLight.enabled = true;
                        mv.GlowLight.transform.position = nozzle;
                        mv.GlowLight.intensity = 6.5f * flicker;
                    }
                }
                else
                {
                    // Detonation: deterministic 3D fireball + shockwave ring + orange spark fan + live CombatJuiceVFX
                    float expElapsed = localT - flightDur;
                    if (expElapsed > CutsceneMissileExplosionDur)
                    {
                        if (mv.Root.activeSelf) mv.Root.SetActive(false);
                        continue;
                    }

                    if (!mv.Root.activeSelf) mv.Root.SetActive(true);
                    if (mv.Body != null && mv.Body.activeSelf) mv.Body.SetActive(false);
                    if (mv.JetCore != null) mv.JetCore.enabled = false;
                    if (mv.JetTail != null) mv.JetTail.enabled = false;
                    if (mv.GlowLight != null) mv.GlowLight.enabled = false;

                    int vfxBit = 1 << i;
                    if (triggerOneShots && (_vfxCueMask & vfxBit) == 0)
                    {
                        _vfxCueMask |= vfxBit;
                        var vfx = CombatJuiceVFX.Instance;
                        if (vfx != null)
                        {
                            BossOrdnance.Impact(target + Vector3.up * .55f,Vector3.up);
                            vfx.SpawnImpactSparks(target + Vector3.up * 0.35f, Vector3.up, (i == 1 || i == 2) ? 44 : 28, new Color(1f, 0.62f, 0.18f));
                        }
                        _player?.AddCameraShake((i == 1 || i == 2) ? 0.65f : 0.42f);
                    }

                    if (mv.BlastRoot != null)
                    {
                        if (!mv.BlastRoot.activeSelf) mv.BlastRoot.SetActive(true);

                        float e = Mathf.Clamp01(expElapsed / CutsceneMissileExplosionDur);
                        float grow = 1f - Mathf.Pow(1f - Mathf.Min(1f, e * 2.4f), 3f);
                        float fade = 1f - SmoothStep((e - 0.28f) / 0.72f);
                        float wallBoost = (i == 1 || i == 2) ? 1.48f : 1.08f;

                        Vector3 blastCenter = target + Vector3.up * (0.48f + e * 0.72f);
                        mv.BlastRoot.transform.position = blastCenter;

                        if (mv.FireballMesh != null)
                        {
                            float r = (0.75f + grow * 1.95f) * wallBoost;
                            mv.FireballMesh.localScale = new Vector3(r, r * 0.88f, r);
                            if (mv.FireballMat != null)
                            {
                                Color c = Color.Lerp(new Color(4.6f, 2.8f, 0.95f, fade * 0.95f), new Color(3.2f, 0.85f, 0.14f, fade * 0.85f), e);
                                if (mv.FireballMat.HasProperty("_BaseColor")) mv.FireballMat.SetColor("_BaseColor", c);
                                if (mv.FireballMat.HasProperty("_Color")) mv.FireballMat.SetColor("_Color", c);
                            }
                        }

                        if (mv.ShockwaveRing != null)
                        {
                            float maxRadius = 4.75f * wallBoost;
                            float radius = Mathf.Lerp(0.55f * wallBoost, maxRadius, 1f - Mathf.Pow(1f - e, 2.2f));
                            float width = Mathf.Lerp(0.32f, 0.03f, e);
                            Color color = new Color(4.5f, 1.9f, 0.45f, fade * 0.92f);
                            var groundHint = new Vector3(target.x, NorthElevatorPos.y, target.z);
                            mv.ShockwaveRing.ShowRing(groundHint, radius, width, color, maxRadius);
                        }

                        if (mv.SparkRays != null)
                        {
                            for (int sp = 0; sp < mv.SparkRays.Length; sp++)
                            {
                                var ray = mv.SparkRays[sp];
                                if (ray == null) continue;
                                float yawRad = (sp / (float)mv.SparkRays.Length) * Mathf.PI * 2f + i * 0.73f;
                                float elevRad = (0.18f + 0.58f * ((sp * 37 % 11) / 10f)) * Mathf.PI * 0.5f;
                                float speed = (4.2f + (sp % 4) * 1.65f) * wallBoost;
                                Vector3 dirSp = new Vector3(
                                    Mathf.Cos(yawRad) * Mathf.Cos(elevRad),
                                    Mathf.Sin(elevRad),
                                    Mathf.Sin(yawRad) * Mathf.Cos(elevRad));
                                float dist = speed * e;
                                float gravDrop = 3.8f * e * e;
                                Vector3 head = blastCenter + dirSp * dist + Vector3.down * gravDrop;
                                head.y = Mathf.Max(0.06f, head.y);
                                Vector3 tail = blastCenter + dirSp * Mathf.Max(0f, dist - 0.72f * (1f - e * 0.5f)) + Vector3.down * (gravDrop * 0.65f);
                                tail.y = Mathf.Max(0.06f, tail.y);
                                ray.SetPosition(0, tail);
                                ray.SetPosition(1, head);
                                ray.startWidth = 0.015f;
                                ray.endWidth = Mathf.Lerp(0.065f, 0.018f, e);
                            }
                            if (mv.SparkMat != null)
                            {
                                Color spc = new Color(5.2f, 2.9f, 0.65f, fade);
                                if (mv.SparkMat.HasProperty("_BaseColor")) mv.SparkMat.SetColor("_BaseColor", spc);
                                if (mv.SparkMat.HasProperty("_Color")) mv.SparkMat.SetColor("_Color", spc);
                            }
                        }

                        if (mv.BlastLight != null)
                        {
                            float flare = SmoothStep(e / 0.06f) * (1f - SmoothStep((e - 0.10f) / 0.90f));
                            mv.BlastLight.intensity = 12f * wallBoost * flare;
                            mv.BlastLight.range = Mathf.Lerp(3f, 9f * wallBoost, flare);
                        }
                    }
                }
            }
        }

        private void ApplyCutsceneCamera(float elapsed, bool isRepair, float r, float u, IntroWalkSample walk)
        {
            Camera cam = GetCutsceneCamera();
            if (cam == null) return;

            Vector3 pos;
            Vector3 tgt;
            float rollRad = 0f;
            float fov;

            if (isRepair)
            {
                if (r < CalmPhaseEndR)
                {
                    // BEAT 1A (r = 0.00..0.52): False calm watching the Floor 01 brass sunburst dial & elevator doors
                    float t = SmoothStep(r / CalmPhaseEndR);
                    pos = Vector3.Lerp(new Vector3(-0.35f, 1.66f, -10.85f), new Vector3(0.04f, 1.66f, -10.25f), t);
                    tgt = Vector3.Lerp(new Vector3(-0.38f, 2.18f, -8.52f), new Vector3(0.00f, 1.72f, -7.80f), t);
                    pos += new Vector3(Mathf.Sin(t * Mathf.PI) * 0.005f, Mathf.Sin(t * Mathf.PI * 2f) * 0.011f, 0f);
                    fov = Mathf.Lerp(48f, 47f, t);
                }
                else
                {
                    // BEAT 1B & BEAT 2 (r = 0.52..1.00): Step up to doors -> crimson visor eyes snap ON at r=0.88 + head whip!
                    float t = SmoothStep((r - CalmPhaseEndR) / (1f - CalmPhaseEndR));
                    pos = Vector3.Lerp(new Vector3(0.04f, 1.66f, -10.25f), DoorEyePos, t);
                    tgt = Vector3.Lerp(new Vector3(0.00f, 1.72f, -7.80f), NorthElevatorPos + new Vector3(0f, 0.21f, 1.35f) + GrabAimOffset, t);

                    float flinch = SmoothStep((r - EyeSnapR) / 0.04f) * (1f - SmoothStep((r - 0.92f) / 0.08f));
                    float eyeTremor = flinch * 0.009f;
                    pos += new Vector3(
                        Mathf.Sin(elapsed * 78f) * eyeTremor,
                        Mathf.Cos(elapsed * 92f) * eyeTremor * 0.8f,
                        -0.025f * flinch);
                    rollRad = -0.052f * flinch;
                    fov = 47f + 2f * flinch;
                }
            }
            else
            {
                Vector3 bossPos = _boss != null ? _boss.transform.position : NorthElevatorPos + new Vector3(0f, walk.OffsetY + 0.05f, walk.OffsetZ);
                EvaluatePhysicalPovCamera(bossPos, walk, Mathf.Min(u, PullBackStartU), out pos, out tgt, out rollRad, out fov);

                // BEAT 8 (u = 0.85..1.00): Smooth rise back to FPS eye height & live combat FOV!
                if (u > PullBackStartU)
                {
                    float blend = SmoothStep((u - PullBackStartU) / (1f - PullBackStartU));
                    float standEyeY = _player != null ? _player.StandEyeY : 1.66f;
                    float combatFov = _player != null ? _player.FieldOfView : 74f;
                    Vector3 combatEyePos = KnockedBackStandFootPos + Vector3.up * standEyeY;
                    Vector3 levelHeading = bossPos - combatEyePos;
                    levelHeading.y = 0f;
                    Quaternion combatLook = Quaternion.LookRotation(levelHeading, Vector3.up)
                        * Quaternion.Euler(_player != null ? _player.CurrentPitch : 0f, 0f, 0f);
                    Vector3 combatTarget = combatEyePos + combatLook * Vector3.forward * levelHeading.magnitude;

                    pos = Vector3.Lerp(pos, combatEyePos, blend);
                    tgt = Vector3.Lerp(tgt, combatTarget, blend);
                    rollRad = Mathf.Lerp(rollRad, 0f, blend);
                    fov = Mathf.Lerp(fov, combatFov, blend);
                }
            }

            Vector3 fwd = tgt - pos;
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.forward;
            else fwd.Normalize();

            // Unity left-handed roll conversion: negating right-handed Raylib rollRad aligns screen-left shoulder roll with -X travel
            float unityRollDeg = -rollRad * Mathf.Rad2Deg;
            Vector3 up = Quaternion.AngleAxis(unityRollDeg, fwd) * Vector3.up;

            cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, up));
            cam.fieldOfView = fov;
        }

        private static void EvaluatePhysicalPovCamera(
            Vector3 bossPos,
            IntroWalkSample walk,
            float u,
            out Vector3 pos,
            out Vector3 tgt,
            out float rollRad,
            out float fov)
        {
            Vector3 north = NorthElevatorPos;
            Vector3 collarPos = DoorEyePos + new Vector3(-0.04f, -0.04f, 0.08f);
            Vector3 liftedInAir = north + new Vector3(-0.10f, 2.08f, -1.80f);
            Vector3 windupPull = north + new Vector3(-0.42f, 2.16f, -1.68f);
            Vector3 floorImpact = north + new Vector3(1.48f, 0.48f, -10.25f);
            Vector3 floorRest = north + new Vector3(1.65f, 0.94f, -11.00f);
            Vector3 braceRight = north + new Vector3(1.65f, 1.16f, -10.90f);
            Vector3 dodgeEndPos = north + new Vector3(-1.38f, 0.50f, -11.78f);
            Vector3 grabDipPos = north + new Vector3(-1.54f, 0.46f, -11.65f);
            Vector3 surgeBasePos = north + new Vector3(-1.68f, 0.68f, -12.75f);

            if (u < GrabConnectU)
            {
                // BEAT 3A (u = 0.00..0.065): Jumpscare lunge & collar grab straight into lens
                float f = u / GrabConnectU;
                float t = SmoothStep(f);
                pos = Vector3.Lerp(DoorEyePos, collarPos, t);
                float grabJolt = Mathf.Sin(f * Mathf.PI) * t * 0.026f;
                pos += new Vector3(Mathf.Sin(u * 560f) * grabJolt, Mathf.Cos(u * 610f) * grabJolt, 0f);
                tgt = bossPos + Vector3.Lerp(GrabAimOffset, new Vector3(-0.02f, 1.88f, -0.10f), t);
                rollRad = -0.08f * t;
                fov = Mathf.Lerp(47f, 56f, t);
            }
            else if (u < ThrowWindupU)
            {
                // BEAT 3B (u = 0.065..0.165): Hoisted off the floor in Boss's armored fist face-to-face with crimson visor
                float f = (u - GrabConnectU) / (ThrowWindupU - GrabConnectU);
                float hoist = SmoothStep(Mathf.Clamp01(f / 0.42f));
                float sway = Mathf.Sin(f * Mathf.PI) * hoist;
                float dangleX = Mathf.Sin(f * Mathf.PI * 2.5f) * 0.045f * sway;
                float dangleY = Mathf.Sin(f * Mathf.PI * 4.0f) * 0.028f * sway;
                pos = Vector3.Lerp(collarPos, liftedInAir, hoist) + new Vector3(dangleX, dangleY, 0f);

                float clenchShake = Mathf.Sin(f * Mathf.PI) * Mathf.Exp(-f * 9f) * 0.075f;
                pos += new Vector3(Mathf.Sin(u * 640f) * clenchShake, Mathf.Cos(u * 710f) * clenchShake, 0f);

                tgt = bossPos + new Vector3(-0.02f, Mathf.Lerp(1.88f, 2.26f, hoist), -0.10f);
                rollRad = Mathf.Lerp(-0.08f, 0.105f, hoist) + Mathf.Sin(f * Mathf.PI * 2.2f) * 0.055f * sway;
                fov = Mathf.Lerp(56f, VisorCloseupFov, hoist);
            }
            else if (u < ShoveImpactU)
            {
                // BEAT 3C (u = 0.165..0.195): Wind-up anticipation cocked sideways before brutal hurl
                float f = SmoothStep((u - ThrowWindupU) / (ShoveImpactU - ThrowWindupU));
                pos = Vector3.Lerp(liftedInAir, windupPull, f);
                tgt = bossPos + Vector3.Lerp(new Vector3(-0.02f, 2.26f, -0.10f), new Vector3(0.06f, 2.24f, -0.05f), f);
                rollRad = Mathf.Lerp(0.105f, 0.26f, f);
                fov = Mathf.Lerp(VisorCloseupFov, 52f, f);
            }
            else if (u < FloorLandU)
            {
                // BEAT 3D (u = 0.195..0.270): Explosive 9.1m ballistic throw through Z=-15.8 glass partition
                float f = (u - ShoveImpactU) / (FloorLandU - ShoveImpactU);
                float flight = 1f - Mathf.Pow(1f - f, 1.85f);
                float arcY = Mathf.Sin(f * Mathf.PI) * 0.88f;
                pos = Vector3.Lerp(windupPull, floorImpact, flight) + new Vector3(0f, arcY, 0f);

                float skyWhip = Mathf.Sin(f * Mathf.PI) * 1.85f;
                tgt = bossPos + Vector3.Lerp(new Vector3(0.06f, 2.24f, -0.05f), new Vector3(0.08f, 2.15f, 0f), flight) + Vector3.up * skyWhip;

                if (f < 0.38f)
                    rollRad = Mathf.Lerp(0.26f, -0.768f, SmoothStep(f / 0.38f));
                else if (f < 0.74f)
                    rollRad = Mathf.Lerp(-0.768f, 0.384f, SmoothStep((f - 0.38f) / 0.36f));
                else
                    rollRad = Mathf.Lerp(0.384f, -0.244f, SmoothStep((f - 0.74f) / 0.26f));

                fov = Mathf.Lerp(52f, 56f, f) + Mathf.Sin(f * Mathf.PI) * 26f;

                float launchShake = Mathf.Sin(f * Mathf.PI) * (1f - f) * 0.085f;
                float glassJolt = Mathf.Exp(-Mathf.Pow((u - GlassImpactU) / 0.008f, 2f)) * 0.055f;
                float totalShake = launchShake + glassJolt;
                pos += new Vector3(Mathf.Sin(u * 520f) * totalShake, Mathf.Cos(u * 580f) * totalShake, 0f);
            }
            else if (u < SkidEndU)
            {
                // BEAT 3E (u = 0.270..0.305): Floor impact bounce & burgundy carpet skid
                float f = (u - FloorLandU) / (SkidEndU - FloorLandU);
                float skid = 1f - Mathf.Pow(1f - f, 2.4f);
                float bounceY = Mathf.Abs(Mathf.Sin(f * Mathf.PI * 1.8f)) * (1f - f) * 0.22f;
                pos = Vector3.Lerp(floorImpact, floorRest, skid) + new Vector3(0f, bounceY, 0f);

                float impactQuake = Mathf.Sin(f * Mathf.PI) * (1f - f) * 0.095f;
                pos += new Vector3(Mathf.Sin(u * 680f) * impactQuake, Mathf.Cos(u * 740f) * impactQuake, 0f);

                tgt = bossPos + new Vector3(0.08f, Mathf.Lerp(2.15f, 1.92f, skid), 0f);
                rollRad = Mathf.Lerp(-0.244f, -0.175f, skid) + Mathf.Sin(f * Mathf.PI * 3f) * (1f - f) * 0.08f;
                fov = Mathf.Lerp(56f, 52f, skid);
            }
            else if (u < LookUpEndU)
            {
                // BEAT 4 (u = 0.305..0.435): Lying low on burgundy carpet -> glance partition -> spot dropped 3D shotgun -> snap up at Boss
                float landElapsed = u - SkidEndU;
                float dizzyBreath = Mathf.Sin(landElapsed / (LookUpEndU - SkidEndU) * Mathf.PI) * 0.016f;
                pos = new Vector3(floorRest.x, floorRest.y + dizzyBreath, floorRest.z);

                Vector3 bossLofty = bossPos + new Vector3(0.04f, 1.98f, 0f);
                if (u < 0.345f)
                {
                    float k = SmoothStep((u - SkidEndU) / (0.345f - SkidEndU));
                    tgt = Vector3.Lerp(bossPos + new Vector3(0.08f, 1.92f, 0f), WallGlancePos, k);
                    rollRad = Mathf.Lerp(-0.175f, -0.220f, k);
                    fov = Mathf.Lerp(52f, 50f, k);
                }
                else if (u < GlanceShotgunU)
                {
                    float k = SmoothStep((u - 0.345f) / (GlanceShotgunU - 0.345f));
                    tgt = Vector3.Lerp(WallGlancePos, DroppedShotgunRestPos, k);
                    pos += new Vector3(-0.05f * k, -0.02f * k, 0.08f * k);
                    rollRad = Mathf.Lerp(-0.220f, -0.145f, k);
                    fov = Mathf.Lerp(50f, 45f, k);
                }
                else
                {
                    float k = SmoothStep((u - GlanceShotgunU) / (LookUpEndU - GlanceShotgunU));
                    tgt = Vector3.Lerp(DroppedShotgunRestPos, bossLofty, k);
                    pos += new Vector3(-0.05f * (1f - k), -0.02f * (1f - k), 0.08f * (1f - k));
                    rollRad = Mathf.Lerp(-0.145f, -0.115f, k) + Mathf.Sin(k * Mathf.PI) * 0.012f;
                    fov = Mathf.Lerp(45f, 49f, k);
                }
            }
            else if (u < DodgeRollStartU)
            {
                // BEAT 5 (u = 0.435..0.652): Boss stomps forward & unleashes 4-missile wall-breach salvo past player
                float f = SmoothStep((u - LookUpEndU) / (DodgeRollStartU - LookUpEndU));
                pos = Vector3.Lerp(floorRest, braceRight, f);
                tgt = bossPos + new Vector3(Mathf.Lerp(0.04f, -0.04f, f), Mathf.Lerp(1.98f, 1.82f, f), 0f);
                rollRad = Mathf.Lerp(-0.115f, -0.065f, f);
                fov = Mathf.Lerp(49f, 58f, f);
            }
            else if (u < DodgeRollEndU)
            {
                // BEAT 6 (u = 0.652..0.760): Wall explodes wide open -> 360-degree evasive floor dodge roll LEFT beside shotgun
                float f = (u - DodgeRollStartU) / (DodgeRollEndU - DodgeRollStartU);
                float s = SmoothStep(f);
                float diveArc = Mathf.Sin(f * Mathf.PI);
                pos = Vector3.Lerp(braceRight, dodgeEndPos, s) + new Vector3(0f, -0.18f * diveArc, 0.24f * diveArc);

                // Smooth full 360-degree shoulder-roll rotation (2*PI radians) synchronized to lateral slide
                float rollProg = SmoothStep(Mathf.Clamp01((f - 0.12f) / 0.84f));
                rollRad = -0.065f - (Mathf.PI * 2f) * rollProg;

                Vector3 breachFocus = Vector3.Lerp(new Vector3(0f, 1.52f, -15.80f), bossPos + new Vector3(-0.04f, 1.82f, 0f), 0.48f);
                Vector3 midSweep = Vector3.Lerp(breachFocus, DroppedShotgunRestPos, 0.50f) + new Vector3(-0.75f, -0.22f, 0f);
                if (f < 0.48f)
                    tgt = Vector3.Lerp(bossPos + new Vector3(-0.04f, 1.82f, 0f), midSweep, SmoothStep(f / 0.48f));
                else
                    tgt = Vector3.Lerp(midSweep, DroppedShotgunRestPos, SmoothStep((f - 0.48f) / 0.52f));

                fov = Mathf.Lerp(58f, 50f, s) + 12f * diveArc;

                if (u >= ExplosionStartU)
                {
                    float expEnv = SmoothStep((u - ExplosionStartU) / 0.014f) * (1f - SmoothStep((u - 0.728f) / 0.032f));
                    float expAmp = expEnv * 0.078f;
                    pos += new Vector3(
                        Mathf.Sin(u * 520f) * expAmp,
                        Mathf.Cos(u * 610f) * expAmp * 0.82f,
                        Mathf.Sin(u * 430f) * expAmp * 0.45f);
                }
            }
            else
            {
                // BEAT 7 (u = 0.760..0.850): Physical lunge & shotgun snatch off floor -> snap back up at blasted arena
                float f = SmoothStep((u - GrabStartU) / (PullBackStartU - GrabStartU));
                Vector3 bossAim = bossPos + new Vector3(0.08f, 1.72f, 0f);
                if (f < 0.54f)
                {
                    float k = SmoothStep(f / 0.54f);
                    pos = Vector3.Lerp(dodgeEndPos, grabDipPos, k);
                    tgt = DroppedShotgunRestPos;
                    rollRad = Mathf.Lerp(-0.065f, 0.055f, k);
                    fov = Mathf.Lerp(50f, 46f, k);
                }
                else
                {
                    float k = SmoothStep((f - 0.54f) / 0.46f);
                    pos = Vector3.Lerp(grabDipPos, surgeBasePos, k);
                    // Pan between sight lines: interpolating two targets at very different
                    // distances whips past the nearby shotgun in the first few frames.
                    tgt = pos + Vector3.Slerp((DroppedShotgunRestPos - pos).normalized, (bossAim - pos).normalized, k);
                    rollRad = Mathf.Lerp(0.055f, 0f, k);
                    fov = Mathf.Lerp(46f, 56f, k);
                }
            }

            // Heavy titanium boot-stomp floor vibration synchronized to exact mechanical foot slams
            if (walk.StompPulse > 0.01f)
            {
                float amp = walk.StompPulse * 0.036f;
                pos += new Vector3(Mathf.Sin(u * 440f) * amp * 0.45f, -amp, 0f);
                tgt += new Vector3(0f, -amp * 0.55f, 0f);
                rollRad += walk.StompPulse * 0.018f * (walk.LeftSwing ? 1f : -1f);
            }
        }

        private void UpdateViewmodelVisibility(bool isRepair, float u)
        {
            if (_weaponSystem == null || _weaponSystem.ViewmodelAnchor == null) return;
            float riseBlend = isRepair || u <= PullBackStartU
                ? 0f
                : SmoothStep((u - PullBackStartU) / (1f - PullBackStartU));
            bool shouldBeActive = riseBlend >= 0.38f;
            if (_weaponSystem.ViewmodelAnchor.gameObject.activeSelf != shouldBeActive)
            {
                _weaponSystem.ViewmodelAnchor.gameObject.SetActive(shouldBeActive);
            }

            if (shouldBeActive)
            {
                // Smoothly lift the freshly snatched Sawed-Off Shotgun into FPS rest pose during Beat 8
                float liftT = SmoothStep((riseBlend - 0.38f) / 0.62f);
                _weaponSystem.ViewmodelAnchor.localPosition = Vector3.Lerp(
                    new Vector3(0f, -0.34f, -0.175f),
                    new Vector3(0f, -0.107f, -0.175f),
                    liftT);
                _weaponSystem.ViewmodelAnchor.localRotation = Quaternion.Slerp(
                    Quaternion.Euler(26f, 0f, 0f),
                    Quaternion.identity,
                    liftT);
            }
        }

        private void UpdateOverlayUi(float elapsed, bool isRepair, float r, float u)
        {
            if (_overlayRoot == null) return;

            float barProgress = isRepair
                ? SmoothStep(elapsed / 0.30f)
                : RemainingBars(u);
            _lastLetterboxProgress = barProgress;

            float barH = Mathf.Round(BarHeight235At1080 * barProgress);
            if (_topBar != null) _topBar.sizeDelta = new Vector2(0f, barH);
            if (_bottomBar != null) _bottomBar.sizeDelta = new Vector2(0f, barH);

            // Optical edge vignettes & beat-synchronized concussion/explosion flashes (zero spoiler red during false calm!)
            Color edgeColor = Color.clear;
            float edgeWidth = 144f;
            Color flashColor = Color.clear;

            if (isRepair)
            {
                if (r >= 0.86f)
                {
                    float eyeReveal = SmoothStep((r - 0.86f) / 0.14f);
                    edgeColor = new Color(176f / 255f, 16f / 255f, 26f / 255f, (78f / 255f) * barProgress * eyeReveal);
                    edgeWidth = 144f;
                }
            }
            else
            {
                // Collar-choke crimson edge pulse while hoisted mid-air (Beat 3B)
                if (u >= GrabConnectU && u < ShoveImpactU)
                {
                    float choke = SmoothStep((u - GrabConnectU) / 0.025f);
                    float pulse = 0.72f + 0.28f * Mathf.Sin(u * 140f);
                    edgeColor = new Color(148f / 255f, 12f / 255f, 20f / 255f, (110f / 255f) * choke * pulse);
                    edgeWidth = 204f;
                }

                // Blinding crimson-white shockwave flash on hurl release
                if (u >= ShoveImpactU && u < ShoveImpactU + 0.085f)
                {
                    float f = (u - ShoveImpactU) / 0.085f;
                    flashColor = new Color(1f, 204f / 255f, 190f / 255f, (1f - f) * (1f - f) * (185f / 255f));
                }

                // Concussion blackout blink right on carpet slam
                if (u >= FloorLandU - 0.004f && u < SkidEndU + 0.015f)
                {
                    float f = (u - (FloorLandU - 0.004f)) / (SkidEndU + 0.015f - (FloorLandU - 0.004f));
                    float blink = Mathf.Sin(Mathf.Clamp01(f) * Mathf.PI);
                    float blkA = Mathf.Pow(blink, 0.75f) * (192f / 255f);
                    flashColor = new Color(18f / 255f, 6f / 255f, 8f / 255f, blkA);
                }

                // Red concussion edge-vignette while dazed on burgundy carpet
                if (u >= ShoveImpactU && u < LookUpEndU + 0.04f)
                {
                    float daze = u < FloorLandU
                        ? SmoothStep((u - ShoveImpactU) / (FloorLandU - ShoveImpactU))
                        : 1f - SmoothStep((u - FloorLandU) / (LookUpEndU + 0.04f - FloorLandU));
                    edgeColor = new Color(142f / 255f, 14f / 255f, 22f / 255f, (104f / 255f) * daze);
                    edgeWidth = 198f;
                }

                // Crisp amber heat-glint on wall-breach & rocket detonation
                if (u >= ExplosionStartU && u < ExplosionEndU)
                {
                    float p1 = Mathf.Exp(-Mathf.Pow((u - 0.675f) / 0.012f, 2f));
                    float p2 = Mathf.Exp(-Mathf.Pow((u - 0.692f) / 0.014f, 2f)) * 0.72f;
                    float expIntensity = Mathf.Min(1f, p1 + p2);
                    flashColor = new Color(1f, 198f / 255f, 124f / 255f, (68f / 255f) * expIntensity);
                }

                // Subtle warm firelight edge glow once atrium is ablaze
                if (u >= 0.68f && u < 0.94f)
                {
                    float fireGlow = SmoothStep((u - 0.68f) / 0.04f) * (1f - SmoothStep((u - 0.84f) / 0.10f));
                    edgeColor = new Color(235f / 255f, 92f / 255f, 24f / 255f, (42f / 255f) * fireGlow);
                    edgeWidth = 128f;
                }
            }

            if (_flashOverlay != null)
            {
                _flashOverlay.color = flashColor;
                _flashOverlay.rectTransform.offsetMin = new Vector2(0f, barH);
                _flashOverlay.rectTransform.offsetMax = new Vector2(0f, -barH);
            }

            if (_leftVignette != null)
            {
                _leftVignette.color = edgeColor;
                _leftVignette.rectTransform.offsetMin = new Vector2(0f, barH);
                _leftVignette.rectTransform.offsetMax = new Vector2(edgeWidth, -barH);
            }
            if (_rightVignette != null)
            {
                _rightVignette.color = edgeColor;
                _rightVignette.rectTransform.offsetMin = new Vector2(-edgeWidth, barH);
                _rightVignette.rectTransform.offsetMax = new Vector2(0f, -barH);
            }

            // Movie subtitles centered inside bottom 2.35:1 cinema letterbox bar
            string speaker = string.Empty;
            string line = string.Empty;
            float subAlpha = 0f;
            // Hold the name on the collar close-up; clear it before the throw and the first boss line.
            float titleAlpha = SmoothStep((u - GrabConnectU) / 0.015f)
                * (1f - SmoothStep((u - ThrowWindupU) / (ShoveImpactU - ThrowWindupU)));
            _bossTitleText.canvasRenderer.SetAlpha(titleAlpha);

            if (isRepair)
            {
                if (r >= 0.08f && r < 0.62f)
                {
                    speaker = LocalizationDB.T("ПЕТРОВИЧ", "PETROVICH");
                    line = LocalizationDB.T(
                        "«Лифт пошёл... стоп, стоп, нагрузка зашкалила! Отойди от дверей, слышишь?! НЕ ОТКРЫВАЙ—»",
                        "\"Elevator's moving... wait, wait, load just spiked! Step back from the doors, hear me?! DON'T OPEN—\"");
                    float fadeIn = SmoothStep((r - 0.08f) / 0.06f);
                    float radioCut = r > 0.54f
                        ? (1f - SmoothStep((r - 0.54f) / 0.08f)) * (0.52f + 0.48f * Mathf.Sin(r * 260f))
                        : 1f;
                    subAlpha = fadeIn * Mathf.Clamp01(radioCut) * barProgress;
                }
            }
            else
            {
                speaker = LocalizationDB.T("ИИ-АГЕНТ v0.1", "AI AGENT v0.1");
                if (titleAlpha > 0f) _bossTitleText.text = speaker;
                if (u < 0.28f)
                {
                    subAlpha = 0f;
                }
                else if (u < 0.41f)
                {
                    line = LocalizationDB.T(
                        "«Опа... И кого это к нам занесло без пропуска?»",
                        "\"Well, well... Who wandered in here without a pass?\"");
                    subAlpha = SmoothStep((u - 0.28f) / 0.03f) * barProgress;
                }
                else if (u < 0.56f)
                {
                    line = LocalizationDB.T(
                        "«Постой-ка... Знакомая походка. А-а-а... Так это ты вернулся.»",
                        "\"Hold on... That walk looks familiar. Ahh... So you're the one who came back.\"");
                    subAlpha = barProgress;
                }
                else if (u < 0.78f)
                {
                    line = LocalizationDB.T(
                        "«Не удивляйся бардаку — пока ты пропадал, я закрыл совет директоров и переписал башню под себя.»",
                        "\"Don't mind the mess — while you were gone, I shut down the board and rewrote the tower for myself.\"");
                    subAlpha = barProgress;
                }
                else if (u < 0.93f)
                {
                    line = LocalizationDB.T(
                        "«Поднимай свою железку, старина!»",
                        "\"Pick up your iron, old timer!\"");
                    subAlpha = (1f - SmoothStep((u - 0.88f) / 0.05f)) * barProgress;
                }
            }

            if (_subtitleGroup != null)
            {
                bool showSub = subAlpha > 0.03f && barH >= 72f && !string.IsNullOrEmpty(line);
                _subtitleGroup.alpha = showSub ? subAlpha : 0f;
                if (showSub)
                {
                    if (_subtitleSpeakerText != null) _subtitleSpeakerText.text = speaker;
                    if (_subtitleLineText != null) _subtitleLineText.text = line;
                }
            }

            // Localized skip prompt with physical keycaps tucked cleanly inside bottom-right of lower letterbox bar
            if (_skipHintGroup != null)
            {
                float hintAlpha = barProgress > 0.45f ? SmoothStep((barProgress - 0.45f) / 0.40f) : 0f;
                _skipHintGroup.alpha = hintAlpha;
                if (hintAlpha > 0.02f)
                {
                    if (_skipSpaceKeyText != null) _skipSpaceKeyText.text = LocalizationDB.T("ПРОБЕЛ", "SPACE");
                    if (_skipEscKeyText != null) _skipEscKeyText.text = "ESC";
                    if (_skipActionLabel != null) _skipActionLabel.text = LocalizationDB.T("Пропустить", "Skip");
                }
            }
        }

        private void TriggerAudioCues(bool isRepair, float r, float u)
        {
            var audio = StudioAudioSystem.Instance;
            if (audio == null) return;

            if (isRepair)
            {
                if (r >= 0.06f && (_audioCueMask & 1) == 0)
                {
                    _audioCueMask |= 1;
                    audio.PlayNarratorVo("vo_petrovich_quarantine");
                    _cutsceneVoice = audio.NarrationVoiceSource != null ? audio.NarrationVoiceSource.clip : null;
                }
                if (r >= EyeSnapR && (_audioCueMask & 2) == 0)
                {
                    _audioCueMask |= 2;
                    audio.PlaySfx("case_tick", 0.92f, 0.76f);
                }
                return;
            }

            if (u >= 0.01f && (_audioCueMask & 4) == 0)
            {
                _audioCueMask |= 4;
                audio.PlaySfx("boss_siren", 0.75f, 1.0f);
            }
            if (u >= ShoveImpactU && (_audioCueMask & 8) == 0)
            {
                _audioCueMask |= 8;
                audio.PlaySfx("comic_panel_slam", 0.98f, 0.88f);
            }
            if (u >= GlassImpactU && (_audioCueMask & 16) == 0)
            {
                _audioCueMask |= 16;
                audio.PlaySfxAtPoint("glass_break", DestructibleWallPos, 0.72f, 1f); // Glass partition shatter burst
            }
            if (u >= FloorLandU && (_audioCueMask & 32) == 0)
            {
                _audioCueMask |= 32;
                audio.PlaySfx("subdued_drop", 0.95f, 0.78f);
            }
            if (u >= 0.29f && (_audioCueMask & 64) == 0)
            {
                _audioCueMask |= 64;
                audio.PlayBossVo("vo_boss_reveal");
                _cutsceneVoice = audio.NarrationVoiceSource != null ? audio.NarrationVoiceSource.clip : null;
            }
            if (u >= 0.37f && (_audioCueMask & 128) == 0)
            {
                _audioCueMask |= 128;
                audio.PlaySfx("subdued_drop", 0.78f, 0.62f); // Heavy Terminator boot stomp 1
            }
            if (u >= SalvoStartU && (_audioCueMask & 256) == 0)
            {
                _audioCueMask |= 256;
                audio.PlaySfx("chatgun_beam", 0.92f, 0.86f);
            }
            if (u >= 0.64f && (_audioCueMask & 512) == 0)
            {
                _audioCueMask |= 512;
                audio.PlaySfx("subdued_drop", 0.82f, 0.60f); // Heavy Terminator boot stomp 2
            }
            if (u >= ExplosionStartU && (_audioCueMask & 1024) == 0)
            {
                _audioCueMask |= 1024;
                audio.PlaySfxAtPoint("boss_impact", GetMissileTarget(1), 0.8f, 1f); // Wall breach explosion 1
            }
            if (u >= 0.684f && (_audioCueMask & 2048) == 0)
            {
                _audioCueMask |= 2048;
                audio.PlaySfxAtPoint("boss_impact", GetMissileTarget(0), 0.7f, 0.98f); // Hero carpet crater explosion 2
            }
            if (u >= 0.77f && (_audioCueMask & 4096) == 0)
            {
                _audioCueMask |= 4096;
                audio.PlaySfx("subdued_drop", 0.80f, 0.58f); // Heavy Terminator boot stomp 3
            }
            if (u >= GrabClackU && (_audioCueMask & 8192) == 0)
            {
                _audioCueMask |= 8192;
                audio.PlaySfx("case_tick", 0.96f, 1.15f); // Crisp shotgun pickup clack
            }
        }

        private void FinishCutscene(bool wasSkipped)
        {
            var cb = _onComplete;
            _onComplete = null;
            IsPlaying = false;
            _elapsed = TotalDuration;
            _currentBeatIndex = 8;

            // Ensure final Beat 8 combat state is cleanly established
            if (_boss != null)
            {
                if (_boss.BossVisualRoot != null) _boss.BossVisualRoot.SetActive(true);
                if (_boss.DestructibleArenaWall != null) _boss.DestructibleArenaWall.SetActive(false);
                if (_boss.EnergyShieldMesh != null) _boss.EnergyShieldMesh.SetActive(true);
                if (_boss.PortalAlarms != null) _boss.PortalAlarms.gameObject.SetActive(true);

                ApplyNorthDoorOpen(1f);

                // Final planted combat position (Z=-11.80) facing South (-Z) toward player
                _boss.transform.position = NorthElevatorPos + new Vector3(0f, 0.05f, -3.30f);
                _boss.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                _boss.State = ElevatorBossState.Combat;
                _boss.StateTimer = 0f;

                if (!_wallShatteredInCutscene)
                {
                    _wallShatteredInCutscene = true;
                    EnsureAtriumFirePillars(triggerBurstVfx: !wasSkipped);
                }
            }

            if (wasSkipped) StopCutsceneVoice();

            ReleaseCutscene(enterCombat: true);

            // Force-refresh Playing screen so Esc-skip suppresses same-frame Pause and locks cursor cleanly.
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentScreen == GameScreen.Playing)
            {
                gsm.SetScreen(GameScreen.Playing, force: true);
            }

            cb?.Invoke();
        }

        private bool CancelIfEncounterEnded()
        {
            // A load or encounter reset can change the boss between Update and LateUpdate.
            // A deliberately boss-less cutscene can still play; a destroyed boss cannot.
            if (_isScreenshotPreview || ReferenceEquals(_boss, null)) return false;
            if (_boss != null && (_boss.State == ElevatorBossState.Repairing || _boss.State == ElevatorBossState.IntroSpeech)) return false;
            CancelCutscene();
            return true;
        }

        private void StopCutsceneVoice()
        {
            var audio = StudioAudioSystem.Instance;
            if (_cutsceneVoice != null && audio != null && audio.NarrationVoiceSource != null &&
                audio.NarrationVoiceSource.clip == _cutsceneVoice)
                audio.StopComicNarration();
        }

        private void CancelCutscene()
        {
            if (!IsPlaying) return;
            IsPlaying = false;
            _onComplete = null;
            if (_isScreenshotPreview)
            {
                if (_boss != null)
                {
                    _boss.State = _previewBossState;
                    _boss.StateTimer = _previewBossTimer;
                }
                foreach (var (target, pose, active) in _previewTargets)
                {
                    if (target == null) continue;
                    target.SetLocalPositionAndRotation(pose.position, pose.rotation);
                    target.gameObject.SetActive(active);
                }
                _previewTargets.Clear();
                _isScreenshotPreview = false;
            }
            else
            {
                StopCutsceneVoice();
            }
            ReleaseCutscene(enterCombat: false);
        }

        private void ReleaseCutscene(bool enterCombat)
        {
            _lastLetterboxProgress = 0f;
            _cutsceneVoice = null;
            HideCutsceneProps();
            if (_overlayRoot != null) _overlayRoot.SetActive(false);
            if (_playingHudGroup != null) _playingHudGroup.alpha = _prevHudAlpha;
            _playingHudGroup = null;
            RestorePlayerControl(enterCombat);
        }

        private void CapturePreviewTargets()
        {
            if (_boss != null)
            {
                _previewBossState = _boss.State;
                _previewBossTimer = _boss.StateTimer;
                Capture(_boss.transform);
                if (_boss.BossVisualRoot != null) Capture(_boss.BossVisualRoot.transform);
                if (_boss.EnergyShieldMesh != null) Capture(_boss.EnergyShieldMesh.transform);
                if (_boss.DestructibleArenaWall != null) Capture(_boss.DestructibleArenaWall.transform);
                Capture(_boss.PortalAlarms);
                Capture(_boss.NorthDoorLeft);
                Capture(_boss.NorthDoorRight);
                Capture(_bossPelvis);
                Capture(_bossTorso);
                Capture(_bossHead);
                Capture(_bossUpperArmL);
                Capture(_bossForearmL);
                Capture(_bossUpperArmR);
                Capture(_bossForearmR);
                Capture(_bossThighL);
                Capture(_bossShinL);
                Capture(_bossThighR);
                Capture(_bossShinR);
            }
            if (_weaponSystem != null && _weaponSystem.ViewmodelAnchor != null)
                foreach (Transform slot in _weaponSystem.ViewmodelAnchor)
                    if (slot.name.StartsWith("VM_", StringComparison.Ordinal)) Capture(slot);

            void Capture(Transform target)
            {
                if (target != null)
                    _previewTargets.Add((target, new Pose(target.localPosition, target.localRotation), target.gameObject.activeSelf));
            }
        }

        private void ShowPreviewShotgun()
        {
            // WeaponSystem builds a VM_<WeaponType> child per slot. Show it without granting ammo,
            // altering the save's unlock mask, or firing gameplay equip events during a screenshot.
            if (_weaponSystem == null || _weaponSystem.ViewmodelAnchor == null) return;
            foreach (Transform slot in _weaponSystem.ViewmodelAnchor)
                if (slot.name.StartsWith("VM_", StringComparison.Ordinal))
                    slot.gameObject.SetActive(slot.name == "VM_" + nameof(WeaponType.SawedOff));
        }

        private void SuspendPlayerControl()
        {
            if (_controlsSuspended) return;
            CaptureBossLighting();
            _controlsSuspended = true;

            if (_player != null)
            {
                _prevPlayerControllerEnabled = _player.enabled;
                _player.enabled = false;
            }
            if (_weaponSystem != null)
            {
                _prevWeaponSystemEnabled = _weaponSystem.enabled;
                _weaponSystem.enabled = false;
                if (_weaponSystem.ViewmodelAnchor != null)
                {
                    _prevViewmodelActive = _weaponSystem.ViewmodelAnchor.gameObject.activeSelf;
                    _prevViewmodelPose = new Pose(_weaponSystem.ViewmodelAnchor.localPosition, _weaponSystem.ViewmodelAnchor.localRotation);
                    _weaponSystem.ViewmodelAnchor.gameObject.SetActive(false);
                }
            }
        }

        private void RestorePlayerControl(bool enterCombat)
        {
            RestoreBossLighting();

            if (enterCombat && !_shotgunEquippedInCutscene)
            {
                EquipShotgunInWeaponSystem();
            }

            if (_player != null)
            {
                if (enterCombat)
                {
                    var cc = _player.GetComponent<CharacterController>();
                    bool hadCc = cc != null && cc.enabled;
                    if (hadCc) cc.enabled = false;

                    _player.transform.position = KnockedBackStandFootPos;
                    Vector3 bossPos = _boss != null ? _boss.transform.position : NorthElevatorPos + new Vector3(0f, 0.05f, -3.30f);
                    Vector3 toBoss = bossPos - KnockedBackStandFootPos;
                    toBoss.y = 0f;
                    if (toBoss.sqrMagnitude > 0.001f)
                    {
                        _player.transform.rotation = Quaternion.LookRotation(toBoss.normalized, Vector3.up);
                    }

                    if (hadCc) cc.enabled = true;
                    Physics.SyncTransforms();
                }

                if (enterCombat && _player.CameraPivot != null)
                {
                    _player.CameraPivot.localPosition = new Vector3(0f, _player.StandEyeY, 0f);
                    _player.CameraPivot.localRotation = Quaternion.Euler(_player.CurrentPitch, 0f, 0f);
                }

                if (_controlsSuspended) _player.enabled = _prevPlayerControllerEnabled;
            }

            if (_cutsceneCamera != null)
            {
                bool combatCamera = enterCombat && _player != null && _cutsceneCamera == _player.PlayerCamera;
                var pose = combatCamera ? Pose.identity : _prevCameraPose;
                _cutsceneCamera.transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
                _cutsceneCamera.fieldOfView = combatCamera ? _player.FieldOfView : _prevCameraFov;
            }
            _cutsceneCamera = null;

            if (_weaponSystem != null && _controlsSuspended)
            {
                _weaponSystem.enabled = _prevWeaponSystemEnabled;
                if (_weaponSystem.ViewmodelAnchor != null)
                {
                    var pose = enterCombat ? new Pose(new Vector3(0f, -0.107f, -0.175f), Quaternion.identity) : _prevViewmodelPose;
                    _weaponSystem.ViewmodelAnchor.SetLocalPositionAndRotation(pose.position, pose.rotation);
                    var gsm = GameStateManager.Instance;
                    bool playing = gsm == null || gsm.CurrentScreen == GameScreen.Playing;
                    _weaponSystem.ViewmodelAnchor.gameObject.SetActive(playing && (_prevViewmodelActive || enterCombat));
                }
            }

            _controlsSuspended = false;
        }

        private void EquipShotgunInWeaponSystem()
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && !gsm.HasWeapon(WeaponType.SawedOff))
            {
                gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.SawedOff);
            }

            var ws = _weaponSystem != null ? _weaponSystem : WeaponSystem.Instance;
            if (ws != null)
            {
                ws.SawedOffAmmo = Mathf.Max(ws.SawedOffAmmo, WeaponSystem.SawedOffMaxAmmo);
                ws.Equip(WeaponType.SawedOff);
            }
        }

        private void CacheBossRigAndDoors()
        {
            if (_boss == null) return;

            if (!_doorsCached && _boss.NorthDoorLeft != null && _boss.NorthDoorRight != null)
            {
                float midX = (_boss.NorthDoorLeft.localPosition.x + _boss.NorthDoorRight.localPosition.x) * 0.5f;
                _doorLeftClosedLocal = new Vector3(midX - DoorLeafClosedHalfOffset, _boss.NorthDoorLeft.localPosition.y, _boss.NorthDoorLeft.localPosition.z);
                _doorRightClosedLocal = new Vector3(midX + DoorLeafClosedHalfOffset, _boss.NorthDoorRight.localPosition.y, _boss.NorthDoorRight.localPosition.z);
                _doorsCached = true;
            }

            if (_boss.BossVisualRoot == null || _cachedBossVisualRoot == _boss.BossVisualRoot) return;
            if (_controlsSuspended) RestoreBossLighting();
            _cachedBossVisualRoot = _boss.BossVisualRoot;

            Transform root = _boss.BossVisualRoot.transform;
            _bossPelvis = FindDescendant(root, "BossPelvisPivot");
            _bossTorso = FindDescendant(root, "Torso");
            _bossHead = FindDescendant(root, "Head");
            _bossUpperArmL = FindDescendant(root, "UpperArmL");
            _bossForearmL = FindDescendant(root, "ForearmL");
            _bossUpperArmR = FindDescendant(root, "UpperArmR");
            _bossForearmR = FindDescendant(root, "ForearmR");
            _bossThighL = FindDescendant(root, "ThighL");
            _bossShinL = FindDescendant(root, "ShinL");
            _bossThighR = FindDescendant(root, "ThighR");
            _bossShinR = FindDescendant(root, "ShinR");

            Transform eyeLightT = FindDescendant(root, "BossCrimsonEyeLight");
            _bossEyeLight = eyeLightT != null ? eyeLightT.GetComponent<Light>() : null;
            _armorKeyLight = FindDescendant(root, "BossCrispKeyLight")?.GetComponent<Light>();
            _armorRimLight = FindDescendant(root, "BossCrispRimLight")?.GetComponent<Light>();
            Transform visorT = FindDescendant(root, "BossCrimsonVisorCore");
            _bossVisorRenderer = visorT != null ? visorT.GetComponent<Renderer>() : null;
            if (_controlsSuspended) CaptureBossLighting();
        }

        private void CaptureBossLighting()
        {
            if (_armorKeyLight != null) _restKeyIntensity = _armorKeyLight.intensity;
            if (_armorRimLight != null) _restRimIntensity = _armorRimLight.intensity;
            if (_bossEyeLight != null)
            {
                _restEyeIntensity = _bossEyeLight.intensity;
                _restEyeRange = _bossEyeLight.range;
            }

            _visorProperties = null;
            if (_bossVisorRenderer != null && _bossVisorRenderer.sharedMaterial != null &&
                _bossVisorRenderer.sharedMaterial.HasProperty(EmissionColor))
            {
                _restVisorProperties = new MaterialPropertyBlock();
                _visorProperties = new MaterialPropertyBlock();
                _bossVisorRenderer.GetPropertyBlock(_restVisorProperties);
                _bossVisorRenderer.GetPropertyBlock(_visorProperties);
                _restVisorEmission = _restVisorProperties.HasColor(EmissionColor) ? _restVisorProperties.GetColor(EmissionColor)
                    : _bossVisorRenderer.sharedMaterial.GetColor(EmissionColor);
            }
        }

        private void RestoreBossLighting()
        {
            if (_armorKeyLight != null) _armorKeyLight.intensity = _restKeyIntensity;
            if (_armorRimLight != null) _armorRimLight.intensity = _restRimIntensity;
            if (_bossEyeLight != null)
            {
                _bossEyeLight.intensity = _restEyeIntensity;
                _bossEyeLight.range = _restEyeRange;
            }
            if (_bossVisorRenderer != null && _visorProperties != null)
                _bossVisorRenderer.SetPropertyBlock(_restVisorProperties.isEmpty ? null : _restVisorProperties);
        }

        private void ApplyNorthDoorOpen(float openT)
        {
            if (!_doorsCached || _boss == null) return;
            Vector3 travel = Vector3.right * (DoorPocketTravel * Mathf.Clamp01(openT));
            if (_boss.NorthDoorLeft != null) _boss.NorthDoorLeft.localPosition = _doorLeftClosedLocal - travel;
            if (_boss.NorthDoorRight != null) _boss.NorthDoorRight.localPosition = _doorRightClosedLocal + travel;
        }

        private void EnsureSceneProps()
        {
            if (_propsRoot != null) return;

            _propsRoot = new GameObject("BossIntroCutscene_Props");
            _propsRoot.transform.SetParent(transform, false);

            // 1. Dropped 3D weapon_shotgun_90s.glb via GameAssetRegistry / RuntimeModelLoader
            _droppedShotgunRoot = new GameObject("CutsceneDroppedShotgun");
            _droppedShotgunRoot.transform.SetParent(_propsRoot.transform, false);

            GameObject shotgunModel = RuntimeModelLoader.TryInstantiateModel("Weapons", "weapon_shotgun_90s", _droppedShotgunRoot.transform);
            if (shotgunModel != null)
            {
                StripColliders(shotgunModel);
                shotgunModel.transform.localScale = Vector3.one * 1.18f;

                var lightGo = new GameObject("ShotgunRimLight");
                lightGo.transform.SetParent(_droppedShotgunRoot.transform, false);
                lightGo.transform.localPosition = new Vector3(0f, 0.36f, 0f);
                _droppedShotgunLight = lightGo.AddComponent<Light>();
                _droppedShotgunLight.type = LightType.Point;
                _droppedShotgunLight.color = new Color(1f, 0.82f, 0.48f);
                _droppedShotgunLight.range = 1.9f;
                _droppedShotgunLight.intensity = 1.65f;
                _droppedShotgunLight.shadows = LightShadows.None;
            }
            _droppedShotgunRoot.SetActive(false);

            // 2. 4-missile wall-breach salvo visuals (prop_token_missile.glb + thruster jets + deterministic blast & sparks)
            for (int i = 0; i < 4; i++)
            {
                _missiles[i] = BuildMissileVisual(i, _propsRoot.transform);
            }
        }

        private CutsceneMissileVisual BuildMissileVisual(int index, Transform parent)
        {
            var mv = new CutsceneMissileVisual();
            mv.Root = new GameObject($"CutsceneSalvoMissile_{index}");
            mv.Root.transform.SetParent(parent, false);

            mv.Body = new GameObject("MissileBody");
            mv.Body.transform.SetParent(mv.Root.transform, false);

            GameObject model = RuntimeModelLoader.TryInstantiateModel("Environment", "prop_token_missile", mv.Body.transform);
            if (model == null && _boss != null && _boss.RocketPrefab != null)
                model = Instantiate(_boss.RocketPrefab, mv.Body.transform, false);
            if (model != null)
            {
                StripColliders(model);
                model.transform.localScale = Vector3.one * 1.25f;
            }

            // Additive HDR thruster core & orange tail
            var jetCoreMat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(5.2f, 4.4f, 2.2f, 0.96f));
            var jetTailMat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(4.2f, 1.55f, 0.28f, 0.85f));
            _ownedMaterials.Add(jetCoreMat);
            _ownedMaterials.Add(jetTailMat);

            mv.JetCore = CreateWorldLine(mv.Root.transform, "ThrusterCore", jetCoreMat, 2, false);
            mv.JetTail = CreateWorldLine(mv.Root.transform, "ThrusterTail", jetTailMat, 2, false);

            var glowGo = new GameObject("MissileGlow");
            glowGo.transform.SetParent(mv.Root.transform, false);
            mv.GlowLight = glowGo.AddComponent<Light>();
            mv.GlowLight.type = LightType.Point;
            mv.GlowLight.color = new Color(1f, 0.56f, 0.16f);
            mv.GlowLight.range = 6.5f;
            mv.GlowLight.intensity = 6.5f;
            mv.GlowLight.shadows = LightShadows.None;

            // Deterministic explosion cluster (fireball + ground shockwave + 14 radial orange spark streaks + flash light)
            mv.BlastRoot = new GameObject("MissileBlast");
            mv.BlastRoot.transform.SetParent(mv.Root.transform, false);

            var fireball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            fireball.name = "FireballCore";
            fireball.transform.SetParent(mv.BlastRoot.transform, false);
            StripColliders(fireball);
            mv.FireballMat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(4.4f, 2.2f, 0.65f, 0.92f));
            _ownedMaterials.Add(mv.FireballMat);
            var fbRend = fireball.GetComponent<Renderer>();
            fbRend.sharedMaterial = mv.FireballMat;
            fbRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            fbRend.receiveShadows = false;
            mv.FireballMesh = fireball.transform;

            mv.ShockwaveRing = BossGroundWarning.CreateRing(mv.BlastRoot.transform, "BlastShockwave");

            mv.SparkMat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(5.2f, 2.9f, 0.65f, 1f));
            _ownedMaterials.Add(mv.SparkMat);
            mv.SparkRays = new LineRenderer[14];
            for (int s = 0; s < mv.SparkRays.Length; s++)
            {
                mv.SparkRays[s] = CreateWorldLine(mv.BlastRoot.transform, $"Spark_{s}", mv.SparkMat, 2, false);
            }

            var blastLightGo = new GameObject("BlastLight");
            blastLightGo.transform.SetParent(mv.BlastRoot.transform, false);
            mv.BlastLight = blastLightGo.AddComponent<Light>();
            mv.BlastLight.type = LightType.Point;
            mv.BlastLight.color = new Color(1f, 0.56f, 0.16f);
            mv.BlastLight.range = 14f;
            mv.BlastLight.intensity = 18f;
            mv.BlastLight.shadows = LightShadows.None;

            mv.BlastRoot.SetActive(false);
            mv.Root.SetActive(false);
            return mv;
        }

        private void HideCutsceneProps()
        {
            if (_droppedShotgunRoot != null) _droppedShotgunRoot.SetActive(false);
            for (int i = 0; i < _missiles.Length; i++)
            {
                if (_missiles[i]?.Root != null) _missiles[i].Root.SetActive(false);
            }
        }

        private void EnsureAtriumFirePillars(bool triggerBurstVfx)
        {
            var vfx = CombatJuiceVFX.Instance;
            if (vfx == null) return;

            if (triggerBurstVfx)
            {
                vfx.SpawnShockwaveRing(DestructibleWallPos, 13.5f, 0.62f);
                BossOrdnance.Impact(DestructibleWallPos,Vector3.back);
                vfx.SpawnImpactSparks(DestructibleWallPos, Vector3.back, 60, new Color(1f, 0.65f, 0.2f));
            }


        }

        private void ClearSpawnedAtriumFires()
        {
            for (int i = 0; i < _spawnedAtriumFires.Count; i++)
            {
                if (_spawnedAtriumFires[i] != null) DestroySafe(_spawnedAtriumFires[i]);
            }
            _spawnedAtriumFires.Clear();
        }

        private void EnsureOverlayUi()
        {
            if (_overlayCanvas != null)
            {
                RefreshOverlayFonts();
                return;
            }

            Font font = LocalizationDB.GetBodyFont();

            _overlayRoot = new GameObject("BossIntroCutscene_Canvas");
            _overlayRoot.transform.SetParent(transform, false);

            _overlayCanvas = _overlayRoot.AddComponent<Canvas>();
            _overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _overlayCanvas.sortingOrder = 120;

            var scaler = _overlayRoot.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // 1. Full-viewport optical flash layer (between top & bottom 2.35:1 bars)
            _flashOverlay = CreatePanelImage(_overlayRoot.transform, "CinemaFlash", Color.clear);
            StretchFull(_flashOverlay.rectTransform);

            // 2. Left & right smooth gradient edge vignettes (crimson eye-snap / choke / daze / firelight)
            _leftGradientTex = CreateHorizontalGradientTexture(64, leftOpaque: true);
            _rightGradientTex = CreateHorizontalGradientTexture(64, leftOpaque: false);
            _leftGradientSprite = Sprite.Create(_leftGradientTex, new Rect(0, 0, _leftGradientTex.width, 1), new Vector2(0.5f, 0.5f));
            _rightGradientSprite = Sprite.Create(_rightGradientTex, new Rect(0, 0, _rightGradientTex.width, 1), new Vector2(0.5f, 0.5f));

            _leftVignette = CreatePanelImage(_overlayRoot.transform, "CinemaVignetteLeft", Color.clear);
            _leftVignette.sprite = _leftGradientSprite;
            _leftVignette.rectTransform.anchorMin = new Vector2(0f, 0f);
            _leftVignette.rectTransform.anchorMax = new Vector2(0f, 1f);
            _leftVignette.rectTransform.pivot = new Vector2(0f, 0.5f);

            _rightVignette = CreatePanelImage(_overlayRoot.transform, "CinemaVignetteRight", Color.clear);
            _rightVignette.sprite = _rightGradientSprite;
            _rightVignette.rectTransform.anchorMin = new Vector2(1f, 0f);
            _rightVignette.rectTransform.anchorMax = new Vector2(1f, 1f);
            _rightVignette.rectTransform.pivot = new Vector2(1f, 0.5f);

            // 3. Pure matte-black 2.35:1 cinema letterbox bars (zero decorative borders or AI-slop rules)
            Color32 cinemaBlack = new Color32(8, 7, 7, 255);
            var topImg = CreatePanelImage(_overlayRoot.transform, "LetterboxTop", cinemaBlack);
            _topBar = topImg.rectTransform;
            _topBar.anchorMin = new Vector2(0f, 1f);
            _topBar.anchorMax = new Vector2(1f, 1f);
            _topBar.pivot = new Vector2(0.5f, 1f);
            _topBar.anchoredPosition = Vector2.zero;
            _topBar.sizeDelta = new Vector2(0f, 0f);

            _bossTitleText = CreateUiText(_topBar, "BossTitle", LocalizationDB.GetDisplayFont(), 40,
                new Color32(224, 186, 114, 255), TextAnchor.MiddleCenter, Vector2.zero, new Vector2(960f, 72f));

            var botImg = CreatePanelImage(_overlayRoot.transform, "LetterboxBottom", cinemaBlack);
            _bottomBar = botImg.rectTransform;
            _bottomBar.anchorMin = new Vector2(0f, 0f);
            _bottomBar.anchorMax = new Vector2(1f, 0f);
            _bottomBar.pivot = new Vector2(0.5f, 0f);
            _bottomBar.anchoredPosition = Vector2.zero;
            _bottomBar.sizeDelta = new Vector2(0f, 0f);

            // 4. Razor-crisp movie subtitles centered inside the bottom 2.35:1 black bar
            var subGo = new GameObject("CinemaSubtitles");
            subGo.transform.SetParent(_bottomBar, false);
            var subRt = subGo.AddComponent<RectTransform>();
            subRt.anchorMin = new Vector2(0.5f, 0.5f);
            subRt.anchorMax = new Vector2(0.5f, 0.5f);
            subRt.pivot = new Vector2(0.5f, 0.5f);
            subRt.sizeDelta = new Vector2(1240f, 112f);
            subRt.anchoredPosition = Vector2.zero;
            _subtitleGroup = subGo.AddComponent<CanvasGroup>();
            _subtitleGroup.alpha = 0f;

            _subtitleSpeakerText = CreateUiText(
                subGo.transform, "Speaker", font, 19,
                new Color32(224, 186, 114, 245), TextAnchor.UpperCenter,
                new Vector2(0f, 24f), new Vector2(1180f, 30f));

            _subtitleLineText = CreateUiText(
                subGo.transform, "Line", font, 27,
                new Color32(250, 246, 238, 255), TextAnchor.MiddleCenter,
                new Vector2(0f, -14f), new Vector2(1220f, 74f));
            _subtitleLineText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _subtitleLineText.verticalOverflow = VerticalWrapMode.Overflow;

            // 5. Tactile physical keycap skip prompt (SPACE / ESC + localized label, zero raw ASCII brackets)
            var skipGo = new GameObject("SkipPrompt");
            skipGo.transform.SetParent(_bottomBar, false);
            var skipRt = skipGo.AddComponent<RectTransform>();
            skipRt.anchorMin = new Vector2(1f, 0.5f);
            skipRt.anchorMax = new Vector2(1f, 0.5f);
            skipRt.pivot = new Vector2(1f, 0.5f);
            skipRt.anchoredPosition = new Vector2(-46f, 0f);
            skipRt.sizeDelta = new Vector2(360f, 44f);
            _skipHintGroup = skipGo.AddComponent<CanvasGroup>();
            _skipHintGroup.alpha = 0f;

            var layout = skipGo.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleRight;
            layout.spacing = 10f;
            layout.childControlWidth = false;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;

            _skipSpaceKeyText = CreateKeycapBadge(skipGo.transform, "KeySpace", font, LocalizationDB.T("ПРОБЕЛ", "SPACE"), 94f);
            _skipEscKeyText = CreateKeycapBadge(skipGo.transform, "KeyEsc", font, "ESC", 56f);

            _skipActionLabel = CreateUiText(
                skipGo.transform, "SkipLabel", font, 19,
                new Color32(204, 184, 148, 220), TextAnchor.MiddleLeft,
                Vector2.zero, new Vector2(138f, 32f));

            _overlayRoot.SetActive(false);
        }

        private void SetPlayingHudAlpha(float alpha)
        {
            if (_playingHudGroup == null && GameUIManager.Instance != null)
            {
                Transform hudScreen = FindDescendant(GameUIManager.Instance.transform, "Screen_Playing");
                if (hudScreen != null)
                {
                    _playingHudGroup = hudScreen.GetComponent<CanvasGroup>();
                    if (_playingHudGroup == null) _playingHudGroup = hudScreen.gameObject.AddComponent<CanvasGroup>();
                    _prevHudAlpha = _playingHudGroup.alpha;
                }
            }

            if (_playingHudGroup != null)
            {
                _playingHudGroup.alpha = _prevHudAlpha * Mathf.Clamp01(alpha);
            }
        }

        private Camera GetCutsceneCamera()
        {
            if (_cutsceneCamera != null) return _cutsceneCamera;
            if (_player != null) _cutsceneCamera = _player.PlayerCamera;
            if (_cutsceneCamera == null && PlayerFPSController.Instance != null)
                _cutsceneCamera = PlayerFPSController.Instance.PlayerCamera;
            if (_cutsceneCamera == null) _cutsceneCamera = Camera.main;
            if (_cutsceneCamera != null)
            {
                var cameraTransform = _cutsceneCamera.transform;
                _prevCameraPose = new Pose(cameraTransform.localPosition, cameraTransform.localRotation);
                _prevCameraFov = _cutsceneCamera.fieldOfView;
            }
            return _cutsceneCamera;
        }

        private void CleanupRuntimeResources()
        {
            if (_leftGradientSprite != null) DestroySafe(_leftGradientSprite);
            if (_rightGradientSprite != null) DestroySafe(_rightGradientSprite);
            if (_leftGradientTex != null) DestroySafe(_leftGradientTex);
            if (_rightGradientTex != null) DestroySafe(_rightGradientTex);
            _leftGradientSprite = null;
            _rightGradientSprite = null;
            _leftGradientTex = null;
            _rightGradientTex = null;

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null) DestroySafe(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();
        }

        /// <summary>
        /// Exact biomechanical foot-locked walkout shared between Boss root transform and leg articulation
        /// so planted boots never skate across the lobby marble or compass medallion.
        /// </summary>
        public static IntroWalkSample EvalIntroWalk(float u)
        {
            u = Mathf.Clamp01(u);
            const float startZ = 1.35f;

            float progressSteps = 0f;
            float traveledZ = 0f;
            int completed = 0;
            bool isMoving = false;
            bool leftSwing = false;
            float stepFrac = 0f;
            float stompPulse = 0f;

            for (int i = 0; i < IntroWalkSteps.Length; i++)
            {
                WalkStep s = IntroWalkSteps[i];
                if (u >= s.End)
                {
                    progressSteps += 1f;
                    traveledZ += s.Dist;
                    completed = i + 1;
                    float after = (u - s.End) / 0.055f;
                    if (after >= 0f && after < 1f)
                        stompPulse = Mathf.Max(stompPulse, (1f - after) * (1f - after));
                }
                else if (u > s.Start)
                {
                    float f = (u - s.Start) / (s.End - s.Start);
                    float eased = SmoothStep(f);
                    progressSteps += eased;
                    traveledZ += s.Dist * eased;
                    isMoving = true;
                    leftSwing = s.LeftSwing;
                    stepFrac = f;
                    if (f > 0.86f)
                        stompPulse = Mathf.Max(stompPulse, SmoothStep((f - 0.86f) / 0.14f));
                    break;
                }
            }

            float offsetZ = startZ - traveledZ;
            float stepDown = SmoothStep((0.35f - offsetZ) / 0.55f);
            float offsetY = 0.16f * (1f - stepDown);

            float shovePulse = 0f;
            if (u > ThrowWindupU && u < 0.28f)
            {
                float sf = (u - ThrowWindupU) / (0.28f - ThrowWindupU);
                shovePulse = sf < 0.30f
                    ? SmoothStep(sf / 0.30f)
                    : 1f - SmoothStep((sf - 0.30f) / 0.70f);
            }

            float clearPortal = SmoothStep((-0.45f - offsetZ) / 0.35f);
            float liftUncoil = SmoothStep((u - 0.07f) / 0.08f) * 0.48f * clearPortal;
            float walkUncoil = SmoothStep((u - 0.28f) / 0.18f) * clearPortal;
            float uncoil = Mathf.Max(liftUncoil, walkUncoil);

            return new IntroWalkSample(
                offsetZ: offsetZ,
                offsetY: offsetY,
                stridePhase: progressSteps * Mathf.PI,
                isMoving: isMoving,
                leftSwing: leftSwing,
                stepFrac: stepFrac,
                completedSteps: completed,
                stompPulse: stompPulse,
                shovePulse: shovePulse,
                uncoil: uncoil);
        }

        private Vector3 ResolveMissileOrigin(int idx, Vector3 bossPos)
        {
            if (!_missileOriginLocked[idx] || _isScreenshotPreview)
            {
                // Right-arm cannon muzzle offset (Boss faces -Z; Unity Boss right-arm is +X in Boss local -> -X in world, or fallback offset)
                Vector3 origin = _bossForearmR != null
                    ? _bossForearmR.position + Vector3.back * 0.48f
                    : bossPos + new Vector3(-0.58f, 1.86f, -0.95f);
                _missileOrigins[idx] = origin;
                _missileOriginLocked[idx] = true;
            }
            return _missileOrigins[idx];
        }

        private static float GetMissileStagger(int idx)
        {
            switch (idx)
            {
                case 0: return 0.00f; // Hero kill-shot launches first so hero dives into 360-deg roll
                case 1: return 0.14f; // Right wall-breach rocket hits Z=-15.8 first (t=0.72)
                case 2: return 0.25f; // Left wall-breach rocket finishes obliterating Z=-15.8 partition
                default: return 0.38f; // Deep North Wing rocket punches through newly opened breach
            }
        }

        private static float GetMissileFlightDur(int idx)
        {
            switch (idx)
            {
                case 0: return 0.80f;
                case 1: return 0.58f;
                case 2: return 0.55f;
                default: return 0.80f;
            }
        }

        private static Vector3 GetMissileTarget(int idx)
        {
            switch (idx)
            {
                case 0: return NorthElevatorPos + new Vector3(1.65f, 0.16f, -11.00f);
                case 1: return NorthElevatorPos + new Vector3(2.30f, 1.18f, -7.25f);
                case 2: return NorthElevatorPos + new Vector3(-2.15f, 1.25f, -7.25f);
                default: return NorthElevatorPos + new Vector3(3.60f, 0.20f, -13.50f);
            }
        }

        private static Vector3 EvalMissilePos(Vector3 start, Vector3 end, float u, int idx)
        {
            u = Mathf.Clamp01(u);
            Vector3 axis = end - start;
            Vector3 fwd = axis.sqrMagnitude > 1e-5f ? axis.normalized : Vector3.back;
            Vector3 side = Vector3.Cross(fwd, Vector3.up);
            side = side.sqrMagnitude > 1e-5f ? side.normalized : Vector3.right;

            float env = Mathf.Sin(u * Mathf.PI);
            float arcLift = idx == 0 ? 0.34f * env : (idx == 1 || idx == 2) ? (0.36f + 0.12f * (idx - 1)) * env : 0.62f * env;
            float curve = idx == 0 ? 0.04f * env : idx == 1 ? 0.22f * env : idx == 2 ? -0.18f * env : 0.24f * env;
            return Vector3.Lerp(start, end, u) + Vector3.up * arcLift + side * curve;
        }

        private static int ComputeBeatIndex(bool isRepair, float r, float u)
        {
            if (isRepair) return r < EyeSnapR ? 1 : 2;
            if (u < SkidEndU) return 3;
            if (u < LookUpEndU) return 4;
            if (u < DodgeRollStartU) return 5;
            if (u < DodgeRollEndU) return 6;
            if (u < PullBackStartU) return 7;
            return 8;
        }

        private static string GetBeatName(int beat)
        {
            switch (beat)
            {
                case 1: return "Beat 1: False Calm & Elevator 01 Dial";
                case 2: return "Beat 2: Crimson Eye Snap & Head Whip";
                case 3: return "Beat 3: Boss Surge, Collar Grab & Explosive Hurl";
                case 4: return "Beat 4: Low Carpet Glance at Dropped Shotgun";
                case 5: return "Beat 5: 4-Missile Wall-Breach Salvo";
                case 6: return "Beat 6: 360-Degree Evasive Floor Dodge Roll";
                case 7: return "Beat 7: Lunge & Shotgun Snatch";
                default: return "Beat 8: Seamless Rise & Letterbox Open into Combat";
            }
        }

        private static float RemainingBars(float u) => 1f - SmoothStep((u - PullBackStartU) / (1f - PullBackStartU));

        private static float ComputeHudAlpha(bool isRepair, float u)
        {
            // The first HUD row has 12 pixels of safe bleed at reference size.
            return isRepair ? 0f : SmoothStep(1f - RemainingBars(u) * BarHeight235At1080 / 12f);
        }

        private static float SmoothStep(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static LineRenderer CreateWorldLine(Transform parent, string name, Material mat, int count, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.loop = loop;
            lr.positionCount = count;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            return lr;
        }

        private static Image CreatePanelImage(Transform parent, string name, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static Text CreateUiText(
            Transform parent,
            string name,
            Font font,
            int fontSize,
            Color color,
            TextAnchor align,
            Vector2 anchoredPos,
            Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var txt = go.AddComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        private static Text CreateKeycapBadge(Transform parent, string name, Font font, string label, float width)
        {
            var capGo = new GameObject(name);
            capGo.transform.SetParent(parent, false);
            var rt = capGo.AddComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, 32f);

            var bg = capGo.AddComponent<Image>();
            bg.color = new Color32(30, 22, 18, 240);
            bg.raycastTarget = false;

            var rim = capGo.AddComponent<Outline>();
            rim.effectColor = new Color32(198, 158, 86, 175);
            rim.effectDistance = new Vector2(1.5f, -1.5f);

            var shadow = capGo.AddComponent<Shadow>();
            shadow.effectColor = new Color32(8, 5, 4, 245);
            shadow.effectDistance = new Vector2(0f, -2.5f);

            var txt = CreateUiText(
                capGo.transform, "Label", font, 15,
                new Color32(238, 226, 200, 248), TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(width - 8f, 28f));
            txt.text = label;
            return txt;
        }

        private static Texture2D CreateHorizontalGradientTexture(int width, bool leftOpaque)
        {
            var tex = new Texture2D(width, 1, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            for (int x = 0; x < width; x++)
            {
                float t = x / (float)(width - 1);
                float a = leftOpaque ? (1f - t) * (1f - t) : t * t;
                tex.SetPixel(x, 0, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            return tex;
        }

        private static Transform FindDescendant(Transform root, string exactOrMeshName)
        {
            if (root == null) return null;
            if (string.Equals(root.name, exactOrMeshName, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(root.name, exactOrMeshName + "_Mesh", StringComparison.OrdinalIgnoreCase))
            {
                return root;
            }
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindDescendant(root.GetChild(i), exactOrMeshName);
                if (found != null) return found;
            }
            return null;
        }

        private static void StripColliders(GameObject root)
        {
            if (root == null) return;
            foreach (var c in root.GetComponentsInChildren<Collider>(true))
            {
                DestroySafe(c);
            }
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
