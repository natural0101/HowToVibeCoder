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
    public enum CoderAIState
    {
        Patrolling,
        LuredAtBait,
        Fleeing,
        Combat,
        Subdued,
        Carried,
        SeatedAtDesk
    }

    /// <summary>
    /// Floor 1 Vibe Coder NPC supporting all 12 species (vc_0..vc_11) with full 10-part hierarchical
    /// skeleton assembly & animation matching CoderArticulation.cs so every coder stands grounded at Y=0:
    /// Patrolling -> Lured to Free Wi-Fi Bait -> Combat (throwing 3D office projectiles) / Fleeing ->
    /// Subdued (kneeling/dizzy, ready for [E] NDA capture) -> Carried -> Seated at Open-Space desk for passive cash!
    /// </summary>
    public sealed partial class VibeCoderNPC : MonoBehaviour, IDamageable, IInteractable
    {
        [Header("Species & Stats")]
        public int SpeciesIndex;
        public VibeCoderSpeciesDef Species;
        public CoderAIState State = CoderAIState.Patrolling;
        public float MaxHealth = 90f;
        public float Health = 90f;
        public float Ego = 100f;
        public float MoveSpeed = 3.2f;

        [Header("Visuals")]
        public Transform VisualRoot;
        public bool IsShiny;

        public int NetId { get; set; }
        public bool IsThrown { get; private set; }

        public bool IsSlacking { get; private set; }
        public bool IsEnforcer { get; private set; }
        public bool IsGuru => Species.Archetype == CoderArchetype.SaasGuruMiniBoss;
        private static int _nextNetId = 1;
        private TextMesh _badge;
        private string _badgeRu;
        private string _badgeEn;
        private string _badgeZh;
        private int _burstRemaining;
        private const float ShortestBreak = 16f, LongestBreak = 24f, LongestWork = 42f;
        private float _deskPhaseTimer, _baitResistance;

        // A Continue mid-catch must not put a fleeing applicant straight back
        // in the Wi-Fi queue. Never grant a new eight-second period on load.
        internal float SavedBaitDelay
        {
            get => LocalHirePose && (State is CoderAIState.Fleeing or CoderAIState.Combat) ? _baitResistance : 0f;
            set => _baitResistance = LocalHirePose && (State is CoderAIState.Fleeing or CoderAIState.Combat) &&
                float.IsFinite(value) ? Mathf.Clamp(value, 0f, 8f) : 0f;
        }
        internal string DeskKey { get; set; }
        internal float WorkSecondsLeft => State == CoderAIState.SeatedAtDesk && !IsSlacking ? _deskPhaseTimer : 0f;
        internal float BreakSecondsLeft => State == CoderAIState.SeatedAtDesk && IsSlacking ? _deskPhaseTimer : 0f;
        private Vector3 _patrolTarget;
        private float _stateTimer;
        private float _throwCooldown;
        private bool _isWindingUpThrow;
        private float _throwWindupTimer;
        private float _throwWindupDuration = 0.38f;
        private LineRenderer _throwCue;
        private void HideThrowCue() { if (_throwCue) _throwCue.enabled = false; }
        private Vector3 _pendingThrowTarget;
        private float _hitFlashTimer;
        private bool _hitFlashActive;
        private float _flinchT;
        private float _nextBurnVoiceTime, _nextReaction, _nextCall;
        private Vector3 _knockbackVel;
        private VolumetricLightningVFX _stunArc;
        private Light _shinyLight;
        private ParticleSystem _shinySparkles;
        private GameObject _shinyAuraRing;
        private GameObject _shinyBeaconHalo;
        private readonly List<Material> _visualMaterials = new List<Material>();
        private readonly List<Color> _baseEmissionColors = new List<Color>();
        private static Texture2D _cachedStarSparkleTex;
        private static Material _cachedStarSparkleMat;

        // Smooth locomotion, SphereCast obstacle avoidance & 0.6s stuck-recovery
        private readonly RaycastHit[] _sphereCastHits = new RaycastHit[8];
        private Vector3 _smoothedMoveDir;
        private float _currentMoveSpeed;
        private Vector3 _stuckCheckPos;
        private float _stuckCheckTimer;
        private float _avoidanceTimer;
        private Vector3 _avoidanceDir;
        private float _avoidanceSideSign = 1f;
        private const float StuckCheckInterval = 0.6f;
        private const float StuckMinDisplacement = 0.28f;
        private const float ObstacleLookAhead = 1.25f;

        // Distinct 4-archetype behavioral timers
        private float _juniorStumbleCooldown = 3.0f;
        private float _juniorStumbleTimer;
        private float _juniorBaitBubbleCooldown = 2.4f;
        private float _teamLeadRallyCooldown;
        private float _cryptoFleeSprintCooldown;

        // Thrown parabolic flight state (Co-op teammate pass / toss!)
        private Vector3 _thrownVelocity;
        private Vector3 _thrownSpinDeg;
        private float _thrownAge;
        private const float ThrownGravity = -18f;

        // Co-op Guest network snapshot smoothing
        private bool _hasNetworkSnapshot;
        private Vector3 _netTargetPos;
        private float _netTargetYaw;

        // 4-Class Vibe Coder Abilities (cooldown 6.5s..9.5s)
        private float _abilityCooldown = 3.2f;
        private float _cryptoDashTimer;
        private float _cryptoSparkTick;
        private int _cryptoDecoysSpawned;
        private float _cryptoStrafeSign = 1f;
        private float _ndaShieldTimer;
        private GameObject _ndaShieldVisual;
        private VolumetricLightningVFX _ndaShieldArc;
        private int _abilityLineIndex;

        private static readonly string[] JuniorLinesRu =
        {
            "ЭТО НАПИСАЛ ЧАТ, НЕ Я!",
            "ПЕРЕГЕНЕРИРУЙТЕ МЕНЯ!",
            "ПРОМПТ СЛОМАЛСЯ!"
        };
        private static readonly string[] JuniorLinesEn =
        {
            "CHAT WROTE THAT, NOT ME!",
            "REGENERATE ME!",
            "THE PROMPT BROKE!"
        };
        private static readonly string[] TeamLeadLinesRu =
        {
            "КОЛЛЕГИ, БЫСТРЫЙ СИНК!",
            "СРОЧНЫЙ ДЕЙЛИК НА 40 МИН!",
            "ЗАПИШИТЕ В ДЖИРУ!"
        };
        private static readonly string[] TeamLeadLinesEn =
        {
            "TEAM, QUICK SYNC!",
            "40-MIN STANDUP NOW!",
            "LOG IT IN JIRA!"
        };
        private static readonly string[] CryptoBroLinesRu =
        {
            "ТУ ЗЕ МУН! НЕ ФИКСИРУЙ!",
            "МОЙ ТОКЕН ВЫРОС НА 1000%!",
            "ЭТО НЕ СКАМ, ЭТО ВЕБ3!"
        };
        private static readonly string[] CryptoBroLinesEn =
        {
            "TO THE MOON! DIAMOND HANDS!",
            "MY TOKEN PUMPED 1000%!",
            "IT'S NOT A SCAM, IT'S WEB3!"
        };
        private static readonly string[] SeniorLinesRu =
        {
            "ПЕРЕПИШИ НА РАСТ!",
            "200 КОММЕНТОВ НА ПР!",
            "ГДЕ ТЕСТЫ, ЮНИОР?!"
        };
        private static readonly string[] SeniorLinesEn =
        {
            "REWRITE IT IN RUST!",
            "200 COMMENTS ON YOUR PR!",
            "WHERE ARE THE TESTS, JUNIOR?!"
        };

        private const float HitFlashDuration = 0.12f;
        private const float ThrowWindupSeconds = 0.38f;

        // Articulated 10-part rig references for vc_0..vc_11.glb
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
        private float _walkPhase;
        private bool _isMovingThisFrame;
        private Animation _aaaAnimation;
        private AnimationState _officeWalk;
        private string _lastAaaClipKeyword;
        private Transform _attentionHead;
        private Quaternion _headFacingAtRest;
        private Vector3 _distractionAngles;
        private Vector3 _fallbackRestPosition;
        private float _fallbackBob;
        private bool _deskBonesCached;
        private Transform _deskLeftHand, _deskRightHand, _deskLeftFoot, _deskRightFoot;
        private Transform _deskLeftTip, _deskRightTip, _leftPinky, _rightPinky, _keyboard, _mouse;
        private bool _wasSeated;
        private DeskScreenReflection _wideReflection, _portraitReflection;

        // A typing burst, followed by a pause to read the monitor. Stagger neighbouring desks.
        private float DeskReviewWeight()
        {
            float cycle = Mathf.Repeat(Time.time + NetId * 1.73f, 6.4f);
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(cycle - 4.8f) / 1.35f);
        }

        private void SampleDeskMotion(float review, out float breath, out float leftTap, out float rightTap)
        {
            float t = Time.time + NetId * 1.73f;
            breath = Mathf.Sin(t * 1.62f);
            // Each hand works in short phrases, then rests while the coder reads the monitor.
            float typing = IsSlacking ? 0f : 1f - Mathf.SmoothStep(0f, 1f, review * 1.8f);
            float cadence = t * 13f + Mathf.Sin(t * 2.1f);
            leftTap = typing * Mathf.Max(0f, Mathf.Sin(cadence)) * (0.65f + 0.35f * Mathf.Cos(t * 3f));
            rightTap = typing * Mathf.Max(0f, Mathf.Sin(cadence * 1.17f + 2.2f));
        }

        private float DeskReadYaw(float review)
        {
            return review * Mathf.Sin(Time.time * 0.63f + NetId) * 11f;
        }

        private static readonly string[] ProjectileAssets =
        {
            "proj_coffee_cup",
            "proj_keyboard",
            "proj_laptop",
            "proj_taser_dart"
        };

        // Appearance is not identity: a fresh NetId is assigned whenever a save is loaded.
        // Zero is the legacy/unspecified value, not one of the two authored rigs.
        internal int OfficeRig { get; private set; }

        public void Initialize(int speciesIdx, Vector3 spawnPos, bool guru = false, bool enforcer = false, bool isShiny = false, int officeRig = 0)
        {
            if (NetId <= 0)
            {
                NetId = _nextNetId++;
            }
            SpeciesIndex = Mathf.Clamp(speciesIdx, 0, GameStateManager.VibeCoderSpecies.Length - 1);
            Species = GameStateManager.VibeCoderSpecies[SpeciesIndex];
            IsEnforcer = enforcer;
            _nextBurnVoiceTime = _nextReaction = _nextCall = 0f;
            IsShiny = isShiny;
            IsThrown = false;
            ResetAbilityDelay();
            _abilityLineIndex = UnityEngine.Random.Range(0, 3);
            if (guru)
            {
                Species.Archetype = CoderArchetype.SaasGuruMiniBoss;
                Species.NameRu = "Гуру Табсора";
                Species.Bounty = 450;
            }
            transform.position = new Vector3(spawnPos.x, 0f, spawnPos.z);

            MaxHealth = Species.Archetype switch
            {
                CoderArchetype.SaasGuruMiniBoss => 600f,
                CoderArchetype.SeniorArchitect => 145f,
                CoderArchetype.CryptoBro => 115f,
                CoderArchetype.TeamLeadMeeter => 105f,
                _ => 85f
            };
            // Props and service-door jambs are solid; never materialize an actor inside them.
            for (int i=0;i<64;i++)
            {
                Vector3 candidate = spawnPos + Quaternion.Euler(0,i*45f,0)*Vector3.forward*(i/8*.52f);
                candidate.y = .02f;
                if (VibeCoderManager.OverStairwell(candidate) && GameStateManager.Instance?.CurrentFloor == 1) continue;
                if (Physics.CheckCapsule(candidate+Vector3.up*.48f,candidate+Vector3.up*1.4f,.42f,~0,QueryTriggerInteraction.Ignore)) continue;
                transform.position = candidate;
                break;
            }
            Health = MaxHealth;
            Ego = 100f;
            MoveSpeed = Species.Rarity >= VibeCoderRarity.Rare ? 3.8f : 3.1f;
            _stuckCheckPos = transform.position;
            _stuckCheckTimer = 0f;
            _smoothedMoveDir = transform.forward.sqrMagnitude > 0.01f ? transform.forward : Vector3.forward;
            _currentMoveSpeed = 0f;
            _avoidanceSideSign = (SpeciesIndex % 2 == 0) ? 1f : -1f;
            _juniorStumbleCooldown = UnityEngine.Random.Range(2.4f, 3.8f);
            _juniorBaitBubbleCooldown = UnityEngine.Random.Range(1.5f, 3.0f);

            BuildVisualModel(officeRig);
            CacheVisualMaterials();
            PickNextPatrolPoint();
            if (guru || enforcer)
            {
                State = CoderAIState.Combat;
                if (!guru) _badge = MakeBadge("СЛУЖБА БЕЗОПАСНОСТИ", "SECURITY", new Color(.5f,.82f,1f));
                if (guru)
                {
                    // The skinned rig has its own head joint, not the segmented head part.
                    var mount = _attentionHead ? _attentionHead : VisualRoot;
                    var crownMesh = RuntimeModelLoader.TryInstantiateModel("Cosmetics","hat_crown",mount);
                    if (crownMesh)
                    {
                        crownMesh.transform.localPosition = _headPart ? new Vector3(0,.34f,0)
                            : _attentionHead ? new Vector3(0f,.196f,-.079f) : Vector3.up*1.86f;
                        crownMesh.transform.localRotation = Quaternion.identity;
                        if (Application.isPlaying && OfficeRig == 2 && _attentionHead)
                            FitGuruCrown(crownMesh.transform);
                        var glow = new GameObject("GuruCrownGlow").AddComponent<Light>();
                        glow.transform.SetParent(mount, false);
                        glow.transform.localPosition = crownMesh.transform.localPosition + Vector3.up * .19f;
                        glow.color = new Color(1f,.58f,.12f);
                        glow.range = .75f;
                        glow.intensity = .22f;
                    }
                }
            }

            if (IsShiny)
            {
                ApplyShinyVisuals();
                StudioAudioSystem.Instance?.PlaySfxAtPoint("shiny_sparkle", transform.position, 0.85f, 1.0f);
            }
        }

        private void OnEnable()
        {
            WatchPoseClock();
            LocalizationDB.OnLanguageChanged += HandleLanguageChanged;
        }

        private void OnDisable()
        {
            UnwatchPoseClock();
            HideThrowCue();
            ClearDeskReflection();
            LocalizationDB.OnLanguageChanged -= HandleLanguageChanged;
        }

        private void OnDestroy()
        {
            ReleaseClonedVisualMaterials();
        }

        private void ReleaseClonedVisualMaterials()
        {
            for (int i = 0; i < _visualMaterials.Count; i++)
            {
                var m = _visualMaterials[i];
                if (m != null)
                {
                    if (Application.isPlaying) Destroy(m);
                    else DestroyImmediate(m);
                }
            }
            _visualMaterials.Clear();
            _baseEmissionColors.Clear();
        }

        private void HandleLanguageChanged(string _)
        {
            if (_badge == null || string.IsNullOrEmpty(_badgeRu)) return;
            ApplyLocalizedTextMeshFont(_badge);
            _badge.text = LocalizationDB.T(_badgeRu, _badgeEn, _badgeZh);
        }

        private TextMesh MakeBadge(string labelRu, string labelEn, Color color, string labelZh = null)
        {
            _badgeRu = labelRu;
            _badgeEn = labelEn;
            _badgeZh = labelZh;
            var text = new GameObject("Status").AddComponent<TextMesh>();
            text.transform.SetParent(transform, false);
            text.transform.localPosition = Vector3.up * (IsGuru ? 2.65f : 2.10f);
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = .026f;
            text.fontSize = 72;
            ApplyLocalizedTextMeshFont(text);
            text.color = color;
            text.text = LocalizationDB.T(labelRu, labelEn, labelZh);
            Camera cam = PlayerFPSController.Instance != null && PlayerFPSController.Instance.PlayerCamera != null
                ? PlayerFPSController.Instance.PlayerCamera
                : Camera.main;
            if (cam != null) text.transform.rotation = cam.transform.rotation;
            return text;
        }

        private void UpdateBadgeContent(string labelRu, string labelEn, Color color, string labelZh = null)
        {
            if (_badge == null)
            {
                _badge = MakeBadge(labelRu, labelEn, color, labelZh);
                return;
            }
            _badgeRu = labelRu;
            _badgeEn = labelEn;
            _badgeZh = labelZh;
            _badge.color = color;
            ApplyLocalizedTextMeshFont(_badge);
            _badge.text = LocalizationDB.T(labelRu, labelEn, labelZh);
            _badge.gameObject.SetActive(true);
        }

        private void CacheVisualMaterials()
        {
            ReleaseClonedVisualMaterials();
            if (VisualRoot == null) return;

            var renderers = VisualRoot.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var rend = renderers[r];
                if (rend == null || rend is ParticleSystemRenderer) continue;
                var mats = rend.materials; // Per-instance materials so hit-flash & shiny sheen never bleed onto shared assets
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    Color baseEm = Color.black;
                    if (m.HasProperty("_EmissionColor")) baseEm = m.GetColor("_EmissionColor");
                    else if (m.HasProperty("emissiveFactor")) baseEm = m.GetColor("emissiveFactor");
                    _visualMaterials.Add(m);
                    _baseEmissionColors.Add(baseEm);
                }
            }
        }

        private void ApplyShinyVisuals()
        {
            // 1. Bright golden-neon rim emission so 1-in-10 Shiny coders stand out unmistakably from across the floor
            Color radiantGold = new Color(1.0f, 0.90f, 0.34f, 1f);
            Color neonGoldEm = new Color(1.0f, 0.78f, 0.16f, 1f);
            for (int i = 0; i < _visualMaterials.Count; i++)
            {
                var m = _visualMaterials[i];
                if (m == null) continue;

                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(0.52f, m.GetFloat("_Smoothness") + 0.18f));
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0.18f);
                if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.48f);
                if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0.18f);

                if (m.HasProperty("_BaseColor"))
                {
                    Color c = m.GetColor("_BaseColor");
                    m.SetColor("_BaseColor", Color.Lerp(c, new Color(radiantGold.r, radiantGold.g, radiantGold.b, c.a), 0.28f));
                }
                else if (m.HasProperty("baseColorFactor"))
                {
                    Color c = m.GetColor("baseColorFactor");
                    m.SetColor("baseColorFactor", Color.Lerp(c, new Color(radiantGold.r, radiantGold.g, radiantGold.b, c.a), 0.28f));
                }

                Texture baseTex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : (m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : null);
                m.EnableKeyword("_EMISSION");
                if (baseTex != null)
                {
                    if (m.HasProperty("_EmissionMap") && m.GetTexture("_EmissionMap") == null) m.SetTexture("_EmissionMap", baseTex);
                    if (m.HasProperty("emissiveTexture") && m.GetTexture("emissiveTexture") == null) m.SetTexture("emissiveTexture", baseTex);
                }
                _baseEmissionColors[i] = _baseEmissionColors[i] + neonGoldEm * 0.38f;
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", _baseEmissionColors[i]);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", _baseEmissionColors[i]);
            }

            // 2. Strong golden-neon beacon light visible from across the room
            var lightGo = new GameObject("ShinyGoldenLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
            _shinyLight = lightGo.AddComponent<Light>();
            _shinyLight.type = LightType.Point;
            _shinyLight.color = new Color(1f, 0.86f, 0.26f);
            _shinyLight.range = 8.5f;
            _shinyLight.intensity = 3.2f;
            _shinyLight.shadows = LightShadows.None;

            // 3. Bright golden-neon floor aura ring + orbiting overhead energy halo
            CreateShinyAuraRings();

            // 4. Orbiting golden-neon sparkle particles (explicitly started!)
            CreateShinySparkleParticles();

            // 5. High-visibility golden 777 badge oriented to camera
            if (_badge == null)
            {
                _badge = MakeBadge("★ 777 РЕДКИЙ ★", "★ 777 SHINY ★", new Color(1f, 0.92f, 0.28f), "★ 777 稀有 ★");
                _badge.characterSize = 0.015f;
                _badge.transform.localPosition = Vector3.up * 2.34f;
                OrientBadgeToCamera();
            }
        }

        private void CreateShinyAuraRings()
        {
            const int segs = 40;
            // Ground golden-neon aura ring
            var ringGo = new GameObject("ShinyAuraRing");
            ringGo.transform.SetParent(transform, false);
            ringGo.transform.localPosition = new Vector3(0f, 0.06f, 0f);
            var lr = ringGo.AddComponent<LineRenderer>();
            lr.sharedMaterial = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(2.8f, 2.05f, 0.32f, 0.95f));
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segs;
            lr.startWidth = lr.endWidth = LocalHirePose ? .022f : .12f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(ang) * 0.82f, 0f, Mathf.Sin(ang) * 0.82f));
            }
            _shinyAuraRing = ringGo;
            // Keep the rare hire readable at net distance. An orbit at 1.35 m
            // crosses the face as the knees bend and covers the aiming point.
            if (LocalHirePose) return;

            // Orbiting upper golden-neon halo ring around torso/head for long-distance silhouette visibility
            var haloGo = new GameObject("ShinyBeaconHalo");
            haloGo.transform.SetParent(transform, false);
            haloGo.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            var haloLr = haloGo.AddComponent<LineRenderer>();
            haloLr.sharedMaterial = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(3.2f, 2.35f, 0.45f, 0.85f));
            haloLr.useWorldSpace = false;
            haloLr.loop = true;
            haloLr.positionCount = segs;
            haloLr.startWidth = 0.07f;
            haloLr.endWidth = 0.07f;
            haloLr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            haloLr.receiveShadows = false;
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                haloLr.SetPosition(i, new Vector3(Mathf.Cos(ang) * 0.62f, Mathf.Sin(ang) * 0.18f, Mathf.Sin(ang) * 0.62f));
            }
            _shinyBeaconHalo = haloGo;
        }

        private void CreateShinySparkleParticles()
        {
            var psGo = new GameObject("ShinySparkleParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.95f, 0f);
            _shinySparkles = psGo.AddComponent<ParticleSystem>();
            _shinySparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = _shinySparkles.main;
            main.loop = true;
            main.duration = 2.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.95f, 1.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
            main.startSize = LocalHirePose ? new ParticleSystem.MinMaxCurve(.045f, .09f)
                : new ParticleSystem.MinMaxCurve(.09f, .18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.56f, 1f), new Color(1f, 0.78f, 0.16f, 1f));
            main.maxParticles = 52;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.gravityModifier = -0.06f;

            var emission = _shinySparkles.emission;
            emission.enabled = true;
            emission.rateOverTime = LocalHirePose ? 12f : 26f;

            var shape = _shinySparkles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.ConeVolume;
            shape.angle = 0f;
            shape.radius = 0.58f;
            shape.radiusThickness = 0.42f;
            shape.length = 1.75f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var vel = _shinySparkles.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.orbitalY = new ParticleSystem.MinMaxCurve(2.1f);
            vel.y = new ParticleSystem.MinMaxCurve(0.45f);

            var colOverLife = _shinySparkles.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.98f, 0.78f), 0f),
                    new GradientColorKey(new Color(1f, 0.84f, 0.28f), 0.55f),
                    new GradientColorKey(new Color(1f, 0.65f, 0.10f), 1f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.18f),
                    new GradientAlphaKey(0.90f, 0.72f),
                    new GradientAlphaKey(0f, 1f)
                });
            colOverLife.color = new ParticleSystem.MinMaxGradient(grad);

            var sizeOverLife = _shinySparkles.sizeOverLifetime;
            sizeOverLife.enabled = true;
            var sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.20f),
                new Keyframe(0.32f, 1.0f),
                new Keyframe(1f, 0.0f));
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            var psRend = psGo.GetComponent<ParticleSystemRenderer>();
            if (psRend != null)
            {
                psRend.renderMode = ParticleSystemRenderMode.Billboard;
                psRend.sharedMaterial = GetShinySparkleMaterial();
            }

            _shinySparkles.Play();
        }

        private static Material GetShinySparkleMaterial()
        {
            if (_cachedStarSparkleMat != null) return _cachedStarSparkleMat;
            if (_cachedStarSparkleTex == null)
            {
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Bilinear;
                var pixels = new Color[size * size];
                float half = (size - 1) * 0.5f;
                for (int y = 0; y < size; y++)
                {
                    float dy = (y - half) / half;
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x - half) / half;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float core = Mathf.Exp(-r * r * 14f);
                        float crossH = Mathf.Exp(-Mathf.Abs(dy) * 14f) * Mathf.Exp(-Mathf.Abs(dx) * 2.4f);
                        float crossV = Mathf.Exp(-Mathf.Abs(dx) * 14f) * Mathf.Exp(-Mathf.Abs(dy) * 2.4f);
                        float a = Mathf.Clamp01(core + (crossH + crossV) * 0.82f) * Mathf.Clamp01(1f - r);
                        pixels[y * size + x] = new Color(1f, 0.96f, 0.78f, a);
                    }
                }
                tex.SetPixels(pixels);
                tex.Apply(false, true);
                _cachedStarSparkleTex = tex;
            }

            _cachedStarSparkleMat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(1.75f, 1.35f, 0.45f, 1f));
            if (_cachedStarSparkleMat.HasProperty("_BaseMap")) _cachedStarSparkleMat.SetTexture("_BaseMap", _cachedStarSparkleTex);
            if (_cachedStarSparkleMat.HasProperty("_MainTex")) _cachedStarSparkleMat.SetTexture("_MainTex", _cachedStarSparkleTex);
            return _cachedStarSparkleMat;
        }

        private void UpdateRarityBeacon(float shinyWave, bool hideCarryFx)
        {
            // The moving recruit needs a beacon. At a desk the orbit cuts through
            // the face and both screens; the badge and gold finish identify the worker.
            bool seated = State == CoderAIState.SeatedAtDesk;
            // On the shoulder the HUD already identifies rarity. A world-space
            // label and particles at this distance obscure the seat and the reticle.
            bool sparkle = !seated && !hideCarryFx;
            bool beacon = sparkle && State != CoderAIState.Carried;
            if (_shinySparkles && _shinySparkles.gameObject.activeSelf != sparkle)
                _shinySparkles.gameObject.SetActive(sparkle);
            if (_shinyLight != null)
            {
                // The root beacon passes through the visible coat during
                // a solo lift. The gold fabric and HUD still identify rarity.
                float stateScale = hideCarryFx ? 0f : State == CoderAIState.Carried ? .35f :
                    seated ? .12f : LocalHirePose ? .32f : 1f;
                _shinyLight.intensity = (3.2f + 0.65f * shinyWave) * stateScale;
            }

            if (_shinyAuraRing != null)
            {
                if (_shinyAuraRing.activeSelf != beacon) _shinyAuraRing.SetActive(beacon);
                if (beacon)
                {
                    float ringPulse = 0.96f + 0.08f * shinyWave;
                    _shinyAuraRing.transform.localScale = new Vector3(ringPulse, 1f, ringPulse);
                    _shinyAuraRing.transform.Rotate(Vector3.up, 55f * Time.deltaTime, Space.Self);
                }
            }

            if (_shinyBeaconHalo != null)
            {
                if (_shinyBeaconHalo.activeSelf != beacon) _shinyBeaconHalo.SetActive(beacon);
                if (beacon)
                {
                    _shinyBeaconHalo.transform.Rotate(Vector3.up, -110f * Time.deltaTime, Space.Self);
                    _shinyBeaconHalo.transform.localPosition = new Vector3(0f, 1.32f + 0.10f * shinyWave, 0f);
                }
            }
        }

        private void UpdateMaterialFeedback()
        {
            if (_visualMaterials.Count == 0 && _shinyLight == null && _shinyAuraRing == null) return;

            float flashT = _hitFlashTimer > 0f ? Mathf.Clamp01(_hitFlashTimer / HitFlashDuration) : 0f;
            float shinyWave = Mathf.Sin(Time.time * 3.8f + SpeciesIndex);
            float shinyPulse = IsShiny ? (0.85f + 0.35f * shinyWave) : 0f;

            if (IsShiny && !LocalHirePose) UpdateRarityBeacon(shinyWave, false);

            if (!IsShiny && flashT <= 0f && !_hitFlashActive) return;

            Color flashColor = new Color(2.4f, 2.05f, 1.65f, 1f);
            // Bright golden-neon sheen so the 1-in-10 jackpot coder glows clearly from afar
            Color shinyRim = new Color(0.32f, 0.22f, 0.04f, 1f) * shinyPulse;

            for (int i = 0; i < _visualMaterials.Count; i++)
            {
                var m = _visualMaterials[i];
                if (m == null) continue;
                Color targetEm = _baseEmissionColors[i] + shinyRim;
                if (flashT > 0f)
                {
                    targetEm = Color.Lerp(targetEm, flashColor, flashT);
                }
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", targetEm);
                if (m.HasProperty("emissiveFactor")) m.SetColor("emissiveFactor", targetEm);
            }

            if (flashT <= 0f) _hitFlashActive = false;
        }

        private static void ApplyLocalizedTextMeshFont(TextMesh text)
        {
            if (text == null) return;
            Font font = LocalizationDB.GetBodyFont();
            if (font == null) return;
            text.font = font;
            var mr = text.GetComponent<MeshRenderer>();
            if (mr != null && font.material != null)
            {
                mr.sharedMaterial = font.material;
            }
        }

        private void OrientBadgeToCamera()
        {
            if (_badge == null) return;
            Camera cam = PlayerFPSController.Instance != null && PlayerFPSController.Instance.PlayerCamera != null
                ? PlayerFPSController.Instance.PlayerCamera
                : Camera.main;
            if (cam != null)
            {
                _badge.transform.rotation = cam.transform.rotation;
                if (IsShiny && LocalHirePose && _badge.gameObject.activeSelf)
                {
                    // A second rare hire may stand behind the speaker. Fade only
                    // overlapping labels, not the gold finish or the ground cue.
                    Rect panel = _officeSpeech ? _officeSpeech.OfficeBounds : default;
                    Vector3 label = cam.WorldToViewportPoint(_badge.transform.position);
                    bool overlap = panel.width > 0 && label.x > panel.xMin - .10f &&
                        label.x < panel.xMax + .10f && label.y > panel.yMin - .03f && label.y < panel.yMax + .03f;
                    Color ink = _badge.color;
                    float alpha = Mathf.MoveTowards(ink.a, overlap ? 0f : 1f, Time.deltaTime * 9f);
                    if (ink.a != alpha) { ink.a = alpha; _badge.color = ink; }
                }
            }
        }

        private void LateUpdate()
        {
            if (_frozen)
            {
                HoldOfficeRig();
                return;
            }
            var gsm = GameStateManager.Instance;
            if (IsShiny && LocalHirePose)
            {
                // Sample after input, including the frame that changes ownership.
                bool hide = gsm.CarriedCoder == this || _shoulderFlight;
                if (_badge && _badge.gameObject.activeSelf == hide) _badge.gameObject.SetActive(!hide);
                UpdateRarityBeacon(Mathf.Sin(Time.time * 3.8f + SpeciesIndex), hide);
            }
            OrientBadgeToCamera();
            bool seated = State == CoderAIState.SeatedAtDesk;
            if (seated != _wasSeated)
            {
                _wasSeated = seated;
                if (seated)
                {
                    BindDeskReflection(_hasNetworkSnapshot ? _netTargetPos : transform.position);
                    if (IsShiny && !IsSlacking) ShowDeskRarity();
                }
                else ClearDeskReflection();
            }
            if (seated && _pelvisPivot == null && VisualRoot != null &&
                gsm != null && gsm.CurrentFloor == 1 && gsm.CurrentScreen == GameScreen.Playing)
                ApplyDeskPose();
            if (_attentionHead != null && gsm != null && gsm.CurrentScreen == GameScreen.Playing)
                ApplyDistractionGaze(gsm);
            if (gsm && gsm.CurrentScreen == GameScreen.Playing && LocalHirePose)
            {
                if (IsThrown || seated || State == CoderAIState.Carried) _feet?.Release();
                if (IsThrown && _shoulderFlight) PoseShoulderFlight();
                else if (State == CoderAIState.Subdued && !IsThrown) LowerIntoCrouch();
                else if (!IsThrown && !seated && State != CoderAIState.Carried && _feet == null) GroundJog();
                if (seated) BlendHandoff(.09f);
                else if (!IsThrown && State != CoderAIState.Carried)
                {
                    _feet?.Step(this, State == CoderAIState.Subdued);
                    if (_feet != null) FreeSleeves();
                    UpdateSoles();
                }
            }
            if (_isWindingUpThrow && State == CoderAIState.Combat &&
                (IsEnforcer || IsGuru || Species.Rarity == VibeCoderRarity.Elite))
            {
                Vector3 origin = ThrowOrigin;
                Vector3 direction = (_pendingThrowTarget - origin).normalized;
                if (!_throwCue) _throwCue = OfficeWarningStroke.Create(transform, "Attack wind-up");
                float progress = Mathf.Clamp01(1f - _throwWindupTimer / _throwWindupDuration);
                var color = Color.Lerp(new Color(1f, .36f, .06f), new Color(1f, .8f, .42f), progress);
                OfficeWarningStroke.Display(_throwCue, origin, origin + direction * 1.25f, color, progress);
            }
            else HideThrowCue();
        }

        private void ApplyDistractionGaze(GameStateManager gsm)
        {
            float pitch, yaw, tilt;
            if (!IsThrown && State == CoderAIState.LuredAtBait && gsm.FreeWifiBaitActive)
            {
                Vector3 toward = transform.InverseTransformDirection(gsm.ActiveBaitPosition - transform.position);
                float distance = new Vector2(toward.x, toward.z).magnitude;
                float inspecting = 1f - Mathf.InverseLerp(1.75f, 3.5f, distance);
                float scan = Mathf.Sin(Time.time * 2.2f + NetId);
                yaw = Mathf.Clamp(Mathf.Atan2(toward.x, toward.z) * Mathf.Rad2Deg, -48f, 48f)
                    + scan * 8f * inspecting;
                pitch = 5f + 20f * inspecting;
                tilt = 7f * inspecting;
            }
            else if (!IsThrown && State == CoderAIState.SeatedAtDesk && gsm.InOutage && gsm.CurrentFloor == 1)
            {
                float phase = Time.time * 2.45f + NetId * 2.71f;
                float glance = Mathf.Sin(phase);
                pitch = -11f + 6f * Mathf.Cos(phase * 1.7f);
                yaw = Mathf.Clamp(glance * 74f, -55f, 55f);
                tilt = -glance * 8f;
            }
            else if (!IsThrown && State == CoderAIState.SeatedAtDesk && IsSlacking)
            {
                // Look away from the screen, then briefly check over one shoulder.
                float glance = DeskReviewWeight();
                float side = NetId % 2 == 0 ? 1f : -1f;
                yaw = side * Mathf.Lerp(14f, 52f, glance);
                pitch = -5f + 5f * glance;
                tilt = side * 4f;
            }
            else if (!IsThrown && State == CoderAIState.SeatedAtDesk && _pelvisPivot == null && gsm.CurrentFloor == 1)
            {
                float review = DeskReviewWeight();
                pitch = Mathf.Lerp(8f, -2f, review);
                yaw = DeskReadYaw(review);
                tilt = yaw * 0.12f;
            }
            else
            {
                _distractionAngles = Vector3.zero;
                return;
            }

            // Set an absolute facing after the authored clip, never add to last frame's rotation.
            _distractionAngles = Vector3.Lerp(_distractionAngles, new Vector3(pitch, yaw, tilt),
                1f - Mathf.Exp(-8f * Time.deltaTime));
            _attentionHead.rotation = transform.rotation * Quaternion.Euler(_distractionAngles) * _headFacingAtRest;
        }

        private void BindDeskReflection(Vector3 seat)
        {
            // Resolve once on seating (including saves and co-op), never while the coder is typing.
            foreach (var station in FindObjectsByType<InteractableStation>(FindObjectsSortMode.None))
            {
                if (station.Kind != StationKind.GalleyWorkstation || station.gameObject.scene != gameObject.scene) continue;
                Transform desk = station.transform;
                Vector3 expectedSeat = station.SeatPosition;
                if ((seat - expectedSeat).sqrMagnitude > .45f * .45f) continue;

                FindChair(desk);
                _keyboard = desk.Find("f1_keyboard_75");
                _mouse = desk.Find("f1_mouse");
                _wideReflection = DeskScreenReflection.Attach(desk.Find("f1_monitor_38"), false);
                _portraitReflection = DeskScreenReflection.Attach(desk.Find("f1_monitor_27_vert"), true);
                return;
            }
        }

        private void ClearDeskReflection()
        {
            _wasSeated = false;
            if (_wideReflection) _wideReflection.Remove();
            if (_portraitReflection) _portraitReflection.Remove();
            _wideReflection = _portraitReflection = null;
            _keyboard = _mouse = null;
            ParkChair();
        }

        private void ApplyDeskPose()
        {
            float review = DeskReviewWeight();
            SampleDeskMotion(review, out float breath, out float leftTap, out float rightTap);
            // The ergonomic chair's cushion is at .51 m. Draw the torso up and
            // forward to clear the seat pan and leave room for bent elbows.
            VisualRoot.localPosition = LocalHirePose ? new Vector3(0f, -.217f, .083f) : Vector3.down * .35f;
            VisualRoot.localRotation = Quaternion.Euler((IsSlacking ? -6f : 5f - 7f * review) + breath * 0.65f,
                IsSlacking ? 4f : 5f * review, 0f);

            // Both production rigs have a standing idle but no seated clip. Pose their limbs
            // after legacy Animation samples, keeping the authored hands, fingers and face.
            if (!_deskBonesCached)
            {
                _deskLeftHand = FindPart(VisualRoot, "hand_l");
                _deskRightHand = FindPart(VisualRoot, "hand_r");
                _deskLeftFoot = FindPart(VisualRoot, "foot_l");
                _deskRightFoot = FindPart(VisualRoot, "foot_r");
                _deskLeftTip = FindPart(_deskLeftHand, "index_04_leaf_l");
                _deskRightTip = FindPart(_deskRightHand, "index_04_leaf_r");
                _leftPinky = FindPart(_deskLeftHand, "pinky_01_l");
                _rightPinky = FindPart(_deskRightHand, "pinky_01_r");
                _deskBonesCached = true;
            }
            if (LocalHirePose && _feet != null && _deskLeftTip && _deskRightTip)
            {
                SettleAtDesk(breath);
                return;
            }
            Vector3 forward = transform.forward;
            Vector3 down = Vector3.down;
            if (LocalHirePose && _deskLeftFoot && _deskRightFoot)
            {
                PlantFoot(_deskLeftFoot, .43f);
                PlantFoot(_deskRightFoot, .48f);
            }
            else
            {
                AimDeskLimb(_deskLeftFoot, forward + down * 0.17f, down);
                AimDeskLimb(_deskRightFoot, forward + down * 0.17f, down);
            }
            Vector3 elbow = down + forward * 0.55f;
            AimDeskLimb(_deskLeftHand, elbow, forward + down * (0.21f + 0.09f * leftTap));
            Vector3 mouse = transform.right * (0.38f * review);
            Vector3 rightReach = IsSlacking ? Vector3.up + forward * 0.35f
                : forward + mouse + down * (0.21f + 0.09f * rightTap);
            AimDeskLimb(_deskRightHand, elbow, rightReach);
            if (!_keyboard || !_keyboard.parent || !_keyboard.gameObject.activeInHierarchy) return;
            TypeAtDesk(_deskLeftHand, _deskLeftTip, -1f, leftTap, 0f);
            if (!IsSlacking) TypeAtDesk(_deskRightHand, _deskRightTip, 1f, rightTap, review);
        }

        private void TypeAtDesk(Transform hand, Transform tip, float side, float tap, float review)
        {
            if (!hand || !tip || !hand.parent || !hand.parent.parent) return;
            var right = transform.right;
            var forward = transform.forward;
            var key = _keyboard.position + right * (.069f * side + .019f * Mathf.Sin(Time.time * 2.4f))
                + Vector3.up * (.058f - tap * .013f);
            if (_mouse && _mouse.parent == _keyboard.parent && _mouse.gameObject.activeInHierarchy)
                key = Vector3.Lerp(key, _mouse.position + Vector3.up * .049f, review);
            DeskReach.Place(hand, tip, key, forward, right, side, 1f, .35f, side < 0f ? _leftPinky : _rightPinky);
        }

        private static void AimDeskLimb(Transform tip, Vector3 upperDirection, Vector3 lowerDirection)
        {
            if (tip == null || tip.parent == null || tip.parent.parent == null) return;
            Transform middle = tip.parent;
            Transform upper = middle.parent;
            upper.rotation = Quaternion.FromToRotation(middle.position - upper.position, upperDirection) * upper.rotation;
            middle.rotation = Quaternion.FromToRotation(tip.position - middle.position, lowerDirection) * middle.rotation;
        }

        private void BuildVisualModel(int officeRig)
        {
            if (VisualRoot == null)
            {
                var vr = new GameObject("VisualRoot");
                vr.transform.SetParent(transform, false);
                VisualRoot = vr.transform;
            }

            if (VisualRoot.childCount == 0)
            {
                bool preferVariant2 = officeRig is 1 or 2 ? officeRig == 2 :
                    (NetId % 2 == 0) || (SpeciesIndex % 2 == 1);
                string aaaName = preferVariant2 ? "f1_char_vibecoder_v2" : "f1_char_vibecoder";
                GameObject aaaCoder = RuntimeModelLoader.TryInstantiateModel("Floor1_AAA", aaaName, VisualRoot);
                if (aaaCoder == null && preferVariant2)
                {
                    aaaName = "f1_char_vibecoder";
                    aaaCoder = RuntimeModelLoader.TryInstantiateModel("Floor1_AAA", aaaName, VisualRoot);
                }
                if (aaaCoder != null)
                {
                    OfficeRig = aaaName == "f1_char_vibecoder_v2" ? 2 : 1;
                    foreach (var c in aaaCoder.GetComponentsInChildren<Collider>(true))
                    {
                        if (Application.isPlaying) Destroy(c);
                        else DestroyImmediate(c);
                    }
                    _aaaAnimation = aaaCoder.GetComponentInChildren<Animation>(true);
                    if (LocalHirePose) _officeWalk = _aaaAnimation["walk_loop_fit"];
                    _lastAaaClipKeyword = null;
                    var idle = LocalHirePose ? _aaaAnimation["idle_loop_fit"] : null;
                    // Legacy Animation starts the default clip after restoration.
                    // "idle" matches the talking take first, so a stationary group
                    // used to gesture in unison until each person walked again.
                    if (idle != null) _aaaAnimation.clip = idle.clip;
                    string introduction = idle != null ? idle.name : "idle|stand|breath";
                    float initSample = (SpeciesIndex * 0.27f) % 1.0f;
                    AaaGlbMeshFixer.SampleAnimationForShowcase(aaaCoder, introduction, initSample, regroundY: false);
                    if (!AaaGlbMeshFixer.NormalizeSkinnedHeightAndGround(aaaCoder, 1.78f))
                    {
                        NormalizeAaaRuntimeModel(aaaCoder, 1.78f);
                    }
                    AaaGlbMeshFixer.CalibrateModel(aaaCoder, aaaName, immutableRig: LocalHirePose && Application.isPlaying);
                    if (LocalHirePose && Application.isPlaying) OfficeCoat.Fit(aaaCoder, OfficeRig);
                    if (Application.isPlaying)
                    {
                        AaaGlbMeshFixer.EnsureAnimationPlaying(aaaCoder, introduction, initSample);
                        // The showcase sampler uses normalized speed. Playback
                        // should use the authored 2.5 s cycle, not one second.
                        if (idle != null)
                        {
                            BindOfficeJog();
                            idle.speed = 1f;
                            _aaaAnimation.playAutomatically = false;
                        }
                    }
                }
                else
                {
                    // Avoid legacy pirate/corsair vc_0/vc_1 and pirate-hatted char_vibe_coder in 2026 Class-A office; route to clean office coder vc_2
                    int modIdx = SpeciesIndex % 12;
                    bool isLegacyPirate = modIdx <= 1
                        || string.Equals(Species.ModelAsset, "vc_0", System.StringComparison.OrdinalIgnoreCase)
                        || string.Equals(Species.ModelAsset, "vc_1", System.StringComparison.OrdinalIgnoreCase);
                    string speciesModel = isLegacyPirate ? "vc_2" : Species.ModelAsset;
                    int safeIdx = isLegacyPirate ? 4 : modIdx;
                    GameObject model = RuntimeModelLoader.TryInstantiateModel("Characters", speciesModel, VisualRoot)
                        ?? RuntimeModelLoader.TryInstantiateModel("Characters", $"vc_{safeIdx}", VisualRoot)
                        ?? RuntimeModelLoader.TryInstantiateModel("Characters", "vc_2", VisualRoot);

                    if (model != null)
                    {
                        foreach (var c in model.GetComponentsInChildren<Collider>(true))
                        {
                            Destroy(c);
                        }
                        AssembleCoderArticulatedSkeleton(model);
                    }
                    else
                    {
                        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        body.name = "CoderBody";
                        body.transform.SetParent(VisualRoot, false);
                        body.transform.localPosition = new Vector3(0f, 0.86f, 0f);
                        body.transform.localScale = new Vector3(0.55f, 0.84f, 0.45f);
                        Destroy(body.GetComponent<Collider>());
                        body.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(Species.PrimaryColor, 0.05f, 0.35f);

                        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        head.name = "CoderHead";
                        head.transform.SetParent(VisualRoot, false);
                        head.transform.localPosition = new Vector3(0f, 1.54f, 0f);
                        head.transform.localScale = new Vector3(0.32f, 0.35f, 0.32f);
                        Destroy(head.GetComponent<Collider>());
                        head.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(226, 188, 160, 255), 0.02f, 0.3f);

                        var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        visor.name = "HeadphonesAccent";
                        visor.transform.SetParent(VisualRoot, false);
                        visor.transform.localPosition = new Vector3(0f, 1.56f, 0.12f);
                        visor.transform.localScale = new Vector3(0.36f, 0.09f, 0.14f);
                        Destroy(visor.GetComponent<Collider>());
                        visor.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(Species.AccentColor, 0.3f, 0.65f, (Color)Species.AccentColor * 0.4f);
                    }
                }
            }

            _attentionHead = _pelvisPivot != null ? _headPart
                : (_aaaAnimation != null ? FindPart(VisualRoot, "Head") : null);
            if (_attentionHead != null)
                _headFacingAtRest = Quaternion.Inverse(transform.rotation) * _attentionHead.rotation;

            if (GetComponent<CapsuleCollider>() == null)
            {
                var col = gameObject.AddComponent<CapsuleCollider>();
                col.center = new Vector3(0f, 0.92f, 0f);
                col.radius = 0.42f;
                col.height = 1.84f;
            }
        }

        private static void NormalizeAaaRuntimeModel(GameObject inst, float targetHeight)
        {
            var rends = inst.GetComponentsInChildren<Renderer>(true);
            if (rends == null || rends.Length == 0) return;
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            if (b.size.y > 0.001f)
            {
                inst.transform.localScale = Vector3.one * (targetHeight / b.size.y);
                b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            }
            Vector3 anchor = inst.transform.parent != null ? inst.transform.parent.position : Vector3.zero;
            inst.transform.position += new Vector3(anchor.x - b.center.x, anchor.y - b.min.y, anchor.z - b.center.z);
        }

        /// <summary>
        /// Assembles vc_0..vc_11.glb's 10 modular body parts into the exact upright hierarchy from CoderArticulation.cs
        /// (PelvisY = 0.90m, feet grounded at Y = 0.00m, total height ~1.86m, facing +Z).
        /// </summary>
        private void AssembleCoderArticulatedSkeleton(GameObject model)
        {
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            float scale = Species.Archetype == CoderArchetype.SaasGuruMiniBoss ? 1.22f : 1.0f;
            model.transform.localScale = Vector3.one * scale;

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

            var pelvisGo = new GameObject("CoderPelvisPivot");
            pelvisGo.transform.SetParent(model.transform, false);
            pelvisGo.transform.localPosition = new Vector3(0f, 0.90f, 0f);
            _pelvisPivot = pelvisGo.transform;

            _torsoPart.SetParent(_pelvisPivot, false);
            _torsoPart.localPosition = Vector3.zero;

            if (_headPart != null)
            {
                _headPart.SetParent(_torsoPart, false);
                _headPart.localPosition = new Vector3(0f, 0.540f, 0f);
            }

            // glTFast negates X: Left = -X, Right = +X
            if (_upperArmL != null)
            {
                _upperArmL.SetParent(_torsoPart, false);
                _upperArmL.localPosition = new Vector3(-0.180f, 0.440f, 0f);
                if (_forearmL != null)
                {
                    _forearmL.SetParent(_upperArmL, false);
                    _forearmL.localPosition = new Vector3(0f, -0.260f, 0f);
                }
            }

            if (_upperArmR != null)
            {
                _upperArmR.SetParent(_torsoPart, false);
                _upperArmR.localPosition = new Vector3(0.180f, 0.440f, 0f);
                if (_forearmR != null)
                {
                    _forearmR.SetParent(_upperArmR, false);
                    _forearmR.localPosition = new Vector3(0f, -0.260f, 0f);
                }
            }

            if (_thighL != null)
            {
                _thighL.SetParent(_pelvisPivot, false);
                _thighL.localPosition = new Vector3(-0.098f, 0f, 0f);
                if (_shinL != null)
                {
                    _shinL.SetParent(_thighL, false);
                    _shinL.localPosition = new Vector3(0f, -0.420f, 0f);
                }
            }

            if (_thighR != null)
            {
                _thighR.SetParent(_pelvisPivot, false);
                _thighR.localPosition = new Vector3(0.098f, 0f, 0f);
                if (_shinR != null)
                {
                    _shinR.SetParent(_thighR, false);
                    _shinR.localPosition = new Vector3(0f, -0.420f, 0f);
                }
            }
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

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;
            if (_hasNetworkSnapshot && gsm.CurrentFloor == 1) VibeCoderManager.AdoptOffice(gsm);

            float dt = Time.deltaTime;
            if (_fallbackBob > 0f && VisualRoot != null)
            {
                // State changes such as a pickup may already have supplied a new visual pose.
                if (VisualRoot.localPosition == _fallbackRestPosition + Vector3.up * _fallbackBob)
                    VisualRoot.localPosition = _fallbackRestPosition;
                _fallbackBob = 0f;
            }
            _throwCooldown = Mathf.Max(0f, _throwCooldown - dt);
            _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
            _flinchT = Mathf.MoveTowards(_flinchT, 0f, dt * 4.8f);
            if (_stunArc && _flinchT == 0f && State != CoderAIState.Subdued)
                ClearStunArc();
            _isMovingThisFrame = false;
            _baitResistance = Mathf.Max(0f, _baitResistance - dt);
            _abilityCooldown = Mathf.Max(0f, _abilityCooldown - dt);
            _avoidanceTimer = Mathf.Max(0f, _avoidanceTimer - dt);
            _juniorStumbleTimer = Mathf.Max(0f, _juniorStumbleTimer - dt);
            _teamLeadRallyCooldown = Mathf.Max(0f, _teamLeadRallyCooldown - dt);
            _cryptoFleeSprintCooldown = Mathf.Max(0f, _cryptoFleeSprintCooldown - dt);

            UpdateActiveClassBuffs(dt);

            if (IsThrown)
            {
                TickThrownFlight(dt);
                UpdateArticulatedPose(dt);
                UpdateMaterialFeedback();
                return;
            }

            // Co-op Guest: smoothly mirror Host's authoritative NPC snapshot unless locally carried
            bool isGuestRemote = _hasNetworkSnapshot && GameSaveSystem.HostOwnsCheckpoint &&
                (State != CoderAIState.Carried || !LocalCarrier(gsm));
            if (isGuestRemote)
            {
                float moveDist = Vector3.Distance(transform.position, _netTargetPos);
                _isMovingThisFrame = moveDist > 0.04f && (State == CoderAIState.Patrolling || State == CoderAIState.Fleeing || State == CoderAIState.Combat || State == CoderAIState.LuredAtBait);
                float lerpT = 1f - Mathf.Exp(-14f * dt);
                transform.position = Vector3.Lerp(transform.position, _netTargetPos, lerpT);
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, _netTargetYaw, 0f), lerpT);
                UpdateArticulatedPose(dt);
                UpdateMaterialFeedback();
                return;
            }

            if (gsm.FreeWifiBaitActive && !IsEnforcer && !IsGuru && _baitResistance == 0f &&
                (State == CoderAIState.Patrolling || State == CoderAIState.Fleeing || State == CoderAIState.Combat))
            {
                _isWindingUpThrow = false;
                State = CoderAIState.LuredAtBait;
            }

            if (State != CoderAIState.Combat)
            {
                _isWindingUpThrow = false;
                _throwWindupTimer = 0f;
            }

            if (_knockbackVel.sqrMagnitude > 0.01f)
            {
                Slide(_knockbackVel.normalized, _knockbackVel.magnitude * dt);
                _knockbackVel = Vector3.Lerp(_knockbackVel, Vector3.zero, 1f - Mathf.Exp(-9f * dt));
            }

            switch (State)
            {
                case CoderAIState.Patrolling:
                    TickPatrol(gsm, dt);
                    break;
                case CoderAIState.LuredAtBait:
                    TickLured(gsm, dt);
                    break;
                case CoderAIState.Fleeing:
                    TickFlee(dt);
                    break;
                case CoderAIState.Combat:
                    TickCombat(dt);
                    break;
                case CoderAIState.Subdued:
                    if (LocalHirePose && Soul.InternDroneCompanion.Instance && Soul.InternDroneCompanion.Instance.IsCollecting(this))
                        MarkRideStart();
                    TickSubdued(dt);
                    break;
                case CoderAIState.Carried:
                    if (gsm.CarriedCoder != this || !LocalHirePose) TickCarried();
                    break;
                case CoderAIState.SeatedAtDesk:
                    TickSeated(dt);
                    break;
            }

            if (State != CoderAIState.Carried && VisualRoot != null)
            {
                if (VisualRoot.localScale != Vector3.one)
                {
                    VisualRoot.localScale = Vector3.one;
                    VisualRoot.localRotation = Quaternion.identity;
                }
                if (State != CoderAIState.LuredAtBait && _pelvisPivot != null && VisualRoot.localPosition.sqrMagnitude > 0.0001f)
                {
                    VisualRoot.localPosition = Vector3.Lerp(VisualRoot.localPosition, Vector3.zero, 1f - Mathf.Exp(-12f * dt));
                }
            }

            if (!_isMovingThisFrame)
            {
                _currentMoveSpeed = Mathf.Lerp(_currentMoveSpeed, 0f, 1f - Mathf.Exp(-12f * dt));
                _stuckCheckTimer = 0f;
                _stuckCheckPos = transform.position;
            }

            UpdateArticulatedPose(dt);
            UpdateMaterialFeedback();
        }

        private static void BlendPart(Transform part, Quaternion target, float blend)
        {
            if (part != null)
            {
                part.localRotation = Quaternion.Slerp(part.localRotation, target, blend);
            }
        }

        private void UpdateArticulatedPose(float dt)
        {
            if (_aaaAnimation != null && _aaaAnimation.GetClipCount() > 0)
            {
                string desiredKeyword = ResolveAaaAnimationKeyword();
                if (!string.Equals(_lastAaaClipKeyword, desiredKeyword, StringComparison.Ordinal) || !_aaaAnimation.isPlaying)
                {
                    _lastAaaClipKeyword = desiredKeyword;
                    if (!LocalHirePose || !BlendOfficeStride(desiredKeyword))
                    {
                        AaaGlbMeshFixer.EnsureAnimationPlaying(_aaaAnimation.gameObject, desiredKeyword, -1f);
                        if (_feet != null && LocalHirePose)
                        {
                            if (desiredKeyword == "walk|jog" && _officeWalk != null) _officeWalk.normalizedTime = .14f;
                            if (desiredKeyword == "jog|run|walk" && _officeJog != null) _officeJog.normalizedTime = .01f;
                        }
                    }
                }
            }

            if (_pelvisPivot == null) return;

            float blend = 1f - Mathf.Exp(-14f * dt);

            if (_isMovingThisFrame)
            {
                _walkPhase += dt * (State == CoderAIState.Fleeing ? 12.5f : 8.5f);
            }
            float s = _isMovingThisFrame ? Mathf.Sin(_walkPhase) : 0f;
            float breath = Mathf.Sin(Time.time * 2.5f + SpeciesIndex);
            float flinchEase = _flinchT * _flinchT;

            if (State == CoderAIState.Carried)
            {
                float moveAmt = GameInput.MoveAxis.sqrMagnitude > 0.04f ? 1f : 0f;
                float sway = Mathf.Sin(Time.time * 4.75f) * (2.5f + 5.5f * moveAmt);
                _pelvisPivot.localPosition = Vector3.Lerp(_pelvisPivot.localPosition, new Vector3(0f, 0.86f, 0f), blend);
                BlendPart(_torsoPart, Quaternion.Euler(34f, 0f, sway * 0.45f), blend);
                BlendPart(_headPart, Quaternion.Euler(28f, 0f, sway * 0.85f), blend);
                BlendPart(_thighL, Quaternion.Euler(34f + sway * 0.6f, 0f, -6f), blend);
                BlendPart(_shinL, Quaternion.Euler(44f, 0f, 0f), blend);
                BlendPart(_thighR, Quaternion.Euler(28f - sway * 0.6f, 0f, 6f), blend);
                BlendPart(_shinR, Quaternion.Euler(38f, 0f, 0f), blend);
                BlendPart(_upperArmL, Quaternion.Euler(-48f, 0f, 14f), blend);
                BlendPart(_forearmL, Quaternion.Euler(-22f, 0f, 0f), blend);
                BlendPart(_upperArmR, Quaternion.Euler(-44f, 0f, -14f), blend);
                BlendPart(_forearmR, Quaternion.Euler(-22f, 0f, 0f), blend);
                return;
            }

            if (State == CoderAIState.Subdued)
            {
                _pelvisPivot.localPosition = Vector3.Lerp(_pelvisPivot.localPosition, new Vector3(0f, 0.56f, 0f), blend);
                BlendPart(_torsoPart, Quaternion.Euler(22f - flinchEase * 18f, Mathf.Sin(Time.time * 3.8f) * 14f, 0f), blend);
                BlendPart(_headPart, Quaternion.Euler(18f - flinchEase * 24f, 0f, Mathf.Sin(Time.time * 5.2f) * 18f), blend);
                BlendPart(_thighL, Quaternion.Euler(-70f, 0f, -6f), blend);
                BlendPart(_shinL, Quaternion.Euler(110f, 0f, 0f), blend);
                BlendPart(_thighR, Quaternion.Euler(-70f, 0f, 6f), blend);
                BlendPart(_shinR, Quaternion.Euler(110f, 0f, 0f), blend);
                BlendPart(_upperArmL, Quaternion.Euler(-25f, 0f, -15f), blend);
                BlendPart(_forearmL, Quaternion.Euler(-24f, 0f, 0f), blend);
                BlendPart(_upperArmR, Quaternion.Euler(-25f, 0f, 15f), blend);
                BlendPart(_forearmR, Quaternion.Euler(-24f, 0f, 0f), blend);
                return;
            }

            if (State == CoderAIState.SeatedAtDesk)
            {
                float review = GameStateManager.Instance != null && GameStateManager.Instance.CurrentFloor == 1
                    ? DeskReviewWeight() : 0f;
                SampleDeskMotion(review, out float seatedBreath, out float leftTap, out float rightTap);
                _pelvisPivot.localPosition = Vector3.Lerp(_pelvisPivot.localPosition, new Vector3(0f, 0.54f, 0f), blend);
                BlendPart(_torsoPart, Quaternion.Euler((IsSlacking ? -22f : 10f - 7f * review) + seatedBreath * 1.1f, 0f, 0f), blend);
                BlendPart(_headPart, Quaternion.Euler(IsSlacking ? -8f : 10f - 12f * review, DeskReadYaw(review), 0f), blend);
                BlendPart(_thighL, Quaternion.Euler(-85f, 0f, 0f), blend);
                BlendPart(_shinL, Quaternion.Euler(85f, 0f, 0f), blend);
                BlendPart(_thighR, Quaternion.Euler(-85f, 0f, 0f), blend);
                BlendPart(_shinR, Quaternion.Euler(85f, 0f, 0f), blend);
                BlendPart(_upperArmL, Quaternion.Euler(-48f + leftTap * 2f, 0f, -8f), blend);
                BlendPart(_forearmL, Quaternion.Euler(-52f + leftTap * 5f, 0f, 0f), blend);
                BlendPart(_upperArmR, Quaternion.Euler(IsSlacking ? -100f : -48f + rightTap * 2f, 0f, IsSlacking ? Mathf.Sin(Time.time*4f)*20f : 8f), blend);
                BlendPart(_forearmR, Quaternion.Euler(-52f + rightTap * 5f, 0f, 0f), blend);
                return;
            }

            float legAmp = State == CoderAIState.Fleeing ? 34f : 22f;
            float throwWindupT = _isWindingUpThrow && _throwWindupDuration > 0.001f
                ? Mathf.Clamp01(1f - _throwWindupTimer / _throwWindupDuration)
                : 0f;

            // Expressive class-specific combat stances so coders NEVER look like stiff soldiers at attention!
            float stanceCrouch = 0f;
            float baseTorsoPitch = State == CoderAIState.Fleeing ? 12f : 5f + breath * 2.2f;
            float baseTorsoYaw = Mathf.Sin(Time.time * 2.2f + SpeciesIndex * 1.7f) * 6f;
            float stanceThighL = -10f;
            float stanceShinL = 14f;
            float stanceThighR = 12f;
            float stanceShinR = 16f;
            float stanceArmL = -34f;
            float stanceArmLRoll = -12f;
            float stanceForeL = -42f;
            float stanceArmR = -48f;
            float stanceArmRRoll = 12f;
            float stanceForeR = -46f;

            if (State == CoderAIState.Combat && !_isMovingThisFrame)
            {
                float gesture = Mathf.Sin(Time.time * 5.2f + SpeciesIndex * 2.1f);
                switch (Species.Archetype)
                {
                    case CoderArchetype.JuniorPrompter:
                        // Panicked forward lean, throwing hot coffee with right arm raised high, left hand guarding chest
                        stanceCrouch = 0.05f;
                        baseTorsoPitch = 13f + gesture * 3f;
                        baseTorsoYaw = -16f;
                        stanceThighL = -18f; stanceShinL = 24f;
                        stanceThighR = 16f;  stanceShinR = 22f;
                        stanceArmL = -52f;   stanceArmLRoll = -22f; stanceForeL = -68f;
                        stanceArmR = -114f + gesture * 10f; stanceArmRRoll = 18f; stanceForeR = -38f;
                        break;
                    case CoderArchetype.TeamLeadMeeter:
                        // Lecturing "URGENT DAILY SYNC!" stance — right arm raised preaching, left holding invisible calendar
                        stanceCrouch = 0.02f;
                        baseTorsoPitch = 4f + gesture * 2.5f;
                        baseTorsoYaw = 10f + gesture * 5f;
                        stanceThighL = -12f; stanceShinL = 14f;
                        stanceThighR = 10f;  stanceShinR = 12f;
                        stanceArmL = -58f;   stanceArmLRoll = -14f; stanceForeL = -72f;
                        stanceArmR = -128f + gesture * 12f; stanceArmRRoll = 22f; stanceForeR = -26f;
                        break;
                    case CoderArchetype.CryptoBro:
                        // Cocky sprinter half-crouch ready to dash & toss coins
                        stanceCrouch = 0.11f;
                        baseTorsoPitch = 19f + gesture * 3f;
                        baseTorsoYaw = 14f;
                        stanceThighL = -28f; stanceShinL = 38f;
                        stanceThighR = 22f;  stanceShinR = 32f;
                        stanceArmL = -44f + gesture * 12f; stanceArmLRoll = -26f; stanceForeL = -78f;
                        stanceArmR = -66f - gesture * 12f; stanceArmRRoll = 26f;  stanceForeR = -76f;
                        break;
                    case CoderArchetype.SeniorArchitect:
                        // Stern NDA holo-shield projection — both forearms thrust forward, braced wide stance
                        stanceCrouch = 0.06f;
                        baseTorsoPitch = 8f;
                        baseTorsoYaw = -8f;
                        stanceThighL = -20f; stanceShinL = 26f;
                        stanceThighR = 18f;  stanceShinR = 24f;
                        stanceArmL = -74f + gesture * 4f; stanceArmLRoll = -20f; stanceForeL = -22f;
                        stanceArmR = -76f - gesture * 4f; stanceArmRRoll = 20f;  stanceForeR = -24f;
                        break;
                }
            }

            _pelvisPivot.localPosition = Vector3.Lerp(
                _pelvisPivot.localPosition,
                new Vector3(0f, 0.90f - stanceCrouch + Mathf.Abs(s) * 0.035f, -flinchEase * 0.04f),
                blend);

            float torsoPitch = baseTorsoPitch - flinchEase * 24f - throwWindupT * 10f;
            float torsoYaw = baseTorsoYaw - throwWindupT * 14f;
            BlendPart(_torsoPart, Quaternion.Euler(torsoPitch, torsoYaw, flinchEase * 6f), blend);

            float headPitch = -flinchEase * 28f - throwWindupT * 6f - stanceCrouch * 65f;
            float headYaw = Mathf.Sin(Time.time * 2.1f + SpeciesIndex) * 9f + throwWindupT * 8f - baseTorsoYaw * 0.45f;
            BlendPart(_headPart, Quaternion.Euler(headPitch, headYaw, flinchEase * -8f), blend);

            if (_isMovingThisFrame)
            {
                BlendPart(_thighL, Quaternion.Euler(s * legAmp, 0f, -4f), blend);
                BlendPart(_shinL, Quaternion.Euler(Mathf.Max(0f, -s * legAmp * 0.9f), 0f, 0f), blend);
                BlendPart(_thighR, Quaternion.Euler(-s * legAmp, 0f, 4f), blend);
                BlendPart(_shinR, Quaternion.Euler(Mathf.Max(0f, s * legAmp * 0.9f), 0f, 0f), blend);
            }
            else
            {
                BlendPart(_thighL, Quaternion.Euler(stanceThighL, 0f, -6f), blend);
                BlendPart(_shinL, Quaternion.Euler(stanceShinL, 0f, 0f), blend);
                BlendPart(_thighR, Quaternion.Euler(stanceThighR, 0f, 6f), blend);
                BlendPart(_shinR, Quaternion.Euler(stanceShinR, 0f, 0f), blend);
            }

            float armPitchL = _isMovingThisFrame
                ? (-s * 26f - 10f)
                : (State == CoderAIState.Combat ? (stanceArmL + throwWindupT * 18f) : -14f);
            BlendPart(_upperArmL, Quaternion.Euler(armPitchL - flinchEase * 18f, 0f, stanceArmLRoll - flinchEase * 10f), blend);
            BlendPart(_forearmL, Quaternion.Euler(_isMovingThisFrame ? -30f : stanceForeL, 0f, 0f), blend);

            float armPitchR = _isWindingUpThrow
                ? Mathf.Lerp(-48f, -158f, throwWindupT)
                : (_isMovingThisFrame ? (s * 26f - 10f) : (State == CoderAIState.Combat ? stanceArmR : -14f));
            float armRollR = _isWindingUpThrow ? Mathf.Lerp(8f, 18f, throwWindupT) : (stanceArmRRoll + flinchEase * 10f);
            float forearmPitchR = _isWindingUpThrow ? Mathf.Lerp(-34f, -58f, throwWindupT) : (_isMovingThisFrame ? -30f : stanceForeR);
            BlendPart(_upperArmR, Quaternion.Euler(armPitchR - flinchEase * 18f, 0f, armRollR), blend);
            BlendPart(_forearmR, Quaternion.Euler(forearmPitchR, 0f, 0f), blend);
        }

        private string ResolveAaaAnimationKeyword()
        {
            if (LocalHirePose)
            {
                // Both glTF rigs have an idle, a walk and a jog, but no kneel clip.
                // Repeating the chest-hit clip makes the recruit flinch forever.
                // "idle" alone matches the talking take first, even on the shoulder.
                const string rest = "idle_loop|stand|idle";
                if (State == CoderAIState.Subdued || State == CoderAIState.Carried ||
                    State == CoderAIState.SeatedAtDesk) return rest;
                if (_isMovingThisFrame && _currentMoveSpeed > 2.1f)
                {
                    if (_officeJog != null)
                        _officeJog.speed = Mathf.Clamp(_currentMoveSpeed * _officeJog.length / 1.68f, 1.22f, 1.98f);
                    return "jog|run|walk";
                }
                if (_isMovingThisFrame && _currentMoveSpeed > .38f)
                {
                    // Both rigs cover roughly 1.3 m in their 1.33 s walking cycle.
                    if (_officeWalk != null) _officeWalk.speed = Mathf.Clamp(.85f + _currentMoveSpeed * .59f, .99f, 2.06f);
                    return "walk|jog";
                }
                if (State == CoderAIState.LuredAtBait || State == CoderAIState.Fleeing) return rest;
            }
            if (State == CoderAIState.Subdued) return "stun|hit|dizzy|crouch|kneel|idle";
            if (State == CoderAIState.SeatedAtDesk) return "sit|type|idle";
            if (State == CoderAIState.Fleeing || (_isMovingThisFrame && _cryptoDashTimer > 0f)) return "run|sprint|jog|walk|idle";
            if (_isMovingThisFrame) return "walk|jog|run|idle";
            if (State == CoderAIState.Combat) return "combat|fight|attack|ready|idle";
            return "idle|stand|breath";
        }

        public void SampleShowcasePose(string clipKeyword = "idle|stand|breath", float sampleTime = 0.35f)
        {
            if (VisualRoot == null) return;
            GameObject target = VisualRoot.childCount > 0 ? VisualRoot.GetChild(0).gameObject : VisualRoot.gameObject;
            AaaGlbMeshFixer.SampleAnimationForShowcase(target, clipKeyword, sampleTime, regroundY: true);
        }

        public void ApplyShowcaseCombatPose(float dt = 0.08f)
        {
            SampleShowcasePose("combat|fight|ready|idle", 0.38f);
            for (int k = 0; k < 8; k++) UpdateArticulatedPose(dt);
        }

        private void ResetAbilityDelay() => _abilityCooldown = UnityEngine.Random.Range(2.4f, 4.2f);

        internal static void EndOfficeChase(UnityEngine.SceneManagement.Scene floor)
        {
            // A knockout ends the pursuit. Don't let a pending throw retarget
            // reception on the first frame back or carry a meeting across it.
            _nextOfficeLine = 0f;
            Clear<OfficeProjectile3D>();
            Clear<UrgentDailyAuraRing>();
            Clear<CryptoCoinDecoy>();
            foreach (var npc in FindObjectsByType<VibeCoderNPC>(FindObjectsSortMode.None))
            {
                if (npc.gameObject.scene != floor || npc.IsEnforcer || npc.IsGuru ||
                    npc.IsThrown || npc.State == CoderAIState.SeatedAtDesk ||
                    npc.State == CoderAIState.Subdued || npc.State == CoderAIState.Carried) continue;
                npc._isWindingUpThrow = false;
                npc._throwWindupTimer = 0f;
                npc.HideThrowCue();
                npc.ClearActiveClassBuffs();
                npc.ResetAbilityDelay();
                npc._throwCooldown = npc._abilityCooldown;
                if (npc.State is not (CoderAIState.Combat or CoderAIState.Fleeing)) continue;
                npc.State = CoderAIState.Patrolling;
                npc.PickNextPatrolPoint();
            }

            void Clear<T>() where T : Component
            {
                foreach (var effect in FindObjectsByType<T>(FindObjectsSortMode.None))
                {
                    if (effect.gameObject.scene != floor) continue;
                    effect.gameObject.SetActive(false);
                    Destroy(effect.gameObject);
                }
            }
        }

        private void TickPatrol(GameStateManager gsm, float dt)
        {
            if (gsm.FreeWifiBaitActive)
            {
                State = CoderAIState.LuredAtBait;
                return;
            }

            MoveToward(_patrolTarget, MoveSpeed * 0.72f, dt);
            if (Vector3.Distance(transform.position, _patrolTarget) < 1.1f)
            {
                _stateTimer -= dt;
                if (_stateTimer <= 0f) PickNextPatrolPoint();
            }

            // Archetype-specific aggro / panic reactions when player approaches
            var player = PlayerFPSController.Instance;
            if (gsm.MetVeronika && player != null)
            {
                float distToPlayer = Vector3.Distance(transform.position, player.transform.position);
                float aggroDist = Species.Archetype == CoderArchetype.JuniorPrompter ? 8.5f : 6.8f;
                if (distToPlayer < aggroDist)
                {
                    if (Species.Archetype == CoderArchetype.JuniorPrompter)
                    {
                        State = CoderAIState.Fleeing;
                    }
                    else if (Species.Archetype == CoderArchetype.CryptoBro)
                    {
                        State = CoderAIState.Fleeing;
                        TriggerCryptoFleeSprint();
                    }
                    else if (Species.Archetype == CoderArchetype.TeamLeadMeeter)
                    {
                        State = CoderAIState.Combat;
                        AlertAndRallyNearbyCoders(player);
                    }
                    else
                    {
                        // SeniorArchitect & others: stay calm and fight back
                        State = CoderAIState.Combat;
                    }
                }
            }
        }

        private void TickLured(GameStateManager gsm, float dt)
        {
            if (!gsm.FreeWifiBaitActive)
            {
                State = CoderAIState.Patrolling;
                return;
            }
            Vector3 baitPos = gsm.ActiveBaitPosition;
            baitPos.y = 0f;
            float d = Vector3.Distance(transform.position, baitPos);
            if (d > LureRadius)
            {
                float speed = MoveSpeed * .95f;
                Vector3 approach = baitPos;
                bool clearStride = false;
                bool viaAisle = false;
                // Brake over the final stride instead of dropping full speed in one frame.
                if (LocalHirePose)
                {
                    float aisleLimit = float.MaxValue;
                    if (d <= 4.2f && TryLureApproach(baitPos, out Vector3 slot))
                    {
                        clearStride = true;
                        approach = slot;
                    }
                    else if (TryLureAisle(baitPos, out Vector3 corner, out aisleLimit))
                    {
                        viaAisle = true;
                        approach = corner;
                    }
                    float remaining = clearStride ? Vector3.Distance(transform.position, _lureSlot) - LureInset : d - LureRadius;
                    // Walk the last few strides even when a pocket beacon
                    // draws the first hire from across the lobby.
                    if (gsm.TeachingFirstCatch)
                    {
                        float pace = gsm.TeachingDeskCatch ? 1.52f : Mathf.SmoothStep(1.52f, speed, (d - 4f) / 2f);
                        speed = pace * Mathf.SmoothStep(.16f, 1f, remaining / .68f);
                    }
                    else speed *= Mathf.SmoothStep(.07f, 1f, remaining / 1.12f);
                    if (viaAisle) speed = Mathf.Min(speed, aisleLimit);
                }
                MoveToward(approach, speed, dt, clearStride: clearStride || viaAisle);
            }
            else
            {
                // Smoothly face the bait while hypnotized by Free Wi-Fi / coffee
                Vector3 toBait = baitPos - transform.position;
                toBait.y = 0f;
                if (toBait.sqrMagnitude > 0.01f)
                {
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toBait.normalized), 1f - Mathf.Exp(-7f * dt));
                }

                if (_attentionHead == null && VisualRoot != null)
                {
                    float bobRate = Species.Archetype == CoderArchetype.JuniorPrompter ? 7.2f : 5.2f;
                    _fallbackRestPosition = VisualRoot.localPosition;
                    _fallbackBob = Mathf.Abs(Mathf.Sin(Time.time * bobRate)) * 0.06f;
                    VisualRoot.localPosition = _fallbackRestPosition + Vector3.up * _fallbackBob;
                }

                // JuniorPrompter gets totally glued to Free Wi-Fi / coffee with funny bubbles,
                // only snapping out in panic if the player walks right up close (< 4.2m).
                if (Species.Archetype == CoderArchetype.JuniorPrompter)
                {
                    _juniorBaitBubbleCooldown -= dt;
                    if (_juniorBaitBubbleCooldown <= 0f)
                    {
                        _juniorBaitBubbleCooldown = UnityEngine.Random.Range(3.2f, 4.8f);
                        string baitLine = (_abilityLineIndex++ % 2 == 0)
                            ? LocalizationDB.T("О, БЕСПЛАТНЫЙ ВАЙФАЙ!..", "FREE WI-FI!..")
                            : LocalizationDB.T("РАФ НА КОКОСОВОМ?!", "COCONUT LATTE?!");
                        Speak(transform.position + Vector3.up * 2.45f, baitLine, 2.0f);
                    }

                    var player = PlayerFPSController.Instance;
                    // A first-time visitor cannot reach 3.35 m if the trainee
                    // always bolts at 4.2 m. The first lure holds their
                    // attention until contact. Taking damage still breaks it.
                    if (!gsm.TeachingFirstCatch && player != null &&
                        Vector3.Distance(transform.position, player.transform.position) < 4.2f)
                    {
                        _baitResistance = 6f;
                        State = CoderAIState.Fleeing;
                        _juniorStumbleTimer = 0.35f;
                        _flinchT = 0.7f;
                        Speak(
                            transform.position + Vector3.up * 2.50f,
                            LocalizationDB.T("ААА! МЕНЯ СПАЛИЛИ!", "AAAH! SPOTTED!"),
                            1.9f);
                        StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, transform.position, 0.8f, 1.45f);
                    }
                }
            }
        }

        private void TickFlee(float dt)
        {
            // SeniorArchitect never panics or flees — immediately switches to disciplined Combat
            if (Species.Archetype == CoderArchetype.SeniorArchitect)
            {
                State = CoderAIState.Combat;
                return;
            }

            var player = PlayerFPSController.Instance;
            if (player == null)
            {
                State = CoderAIState.Patrolling;
                return;
            }

            Vector3 away = transform.position - player.transform.position;
            away.y = 0f;
            float dist = away.magnitude;
            if (dist > 15.5f)
            {
                State = CoderAIState.Patrolling;
                return;
            }

            // Trigger class ability during flee/chase (e.g. JuniorPrompter "Промпт-Паника", CryptoBro dash)
            TryTriggerClassAbility(player, dist);

            // CryptoBro sharp burst-sprint when fleeing and player is still close
            if (Species.Archetype == CoderArchetype.CryptoBro && _cryptoDashTimer <= 0f && _cryptoFleeSprintCooldown <= 0f && dist < 9.5f)
            {
                TriggerCryptoFleeSprint();
            }

            // JuniorPrompter panics and periodically stumbles while fleeing
            float speedMult = _cryptoDashTimer > 0f ? 2.25f : 1.15f;
            if (Species.Archetype == CoderArchetype.JuniorPrompter)
            {
                if (_juniorStumbleTimer > 0f)
                {
                    speedMult = 0.22f;
                }
                else
                {
                    _juniorStumbleCooldown -= dt;
                    if (_juniorStumbleCooldown <= 0f && dist < 11f)
                    {
                        _juniorStumbleCooldown = UnityEngine.Random.Range(2.8f, 4.2f);
                        _juniorStumbleTimer = 0.55f;
                        _flinchT = 0.85f;
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 0.15f, Vector3.up, 8, new Color(0.92f, 0.86f, 0.72f));
                        Speak(
                            transform.position + Vector3.up * 2.45f,
                            LocalizationDB.T("ОЙ, СПОТКНУЛСЯ!", "WHOA, TRIPPED!"),
                            1.8f);
                        StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", transform.position, 0.55f, 1.25f);
                        StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, transform.position, 0.70f, 1.52f);
                    }
                }
            }

            Vector3 escapeDir = away.sqrMagnitude > 0.001f ? away.normalized : transform.forward;
            if (Species.Archetype == CoderArchetype.CryptoBro && _cryptoDashTimer > 0f)
            {
                // Slight weave during CryptoBro turbo sprint
                Vector3 side = Quaternion.Euler(0f, 90f * _cryptoStrafeSign, 0f) * escapeDir;
                escapeDir = (escapeDir * 0.85f + side * 0.45f).normalized;
            }
            Vector3 dest = transform.position + escapeDir * 5.5f;
            MoveToward(dest, MoveSpeed * speedMult, dt);
        }

        private void TriggerCryptoFleeSprint()
        {
            if (_cryptoFleeSprintCooldown > 0f) return;
            _cryptoFleeSprintCooldown = 4.5f;
            _cryptoDashTimer = 1.45f;
            _cryptoSparkTick = 0f;
            _cryptoDecoysSpawned = 1;
            _cryptoStrafeSign = UnityEngine.Random.value < 0.5f ? 1f : -1f;
            CryptoCoinDecoy.Spawn(transform.position + Vector3.up * 0.72f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 0.9f, Vector3.up, 14, new Color(1f, 0.84f, 0.24f));
            Speak(
                transform.position + Vector3.up * 2.55f,
                LocalizationDB.T("ТУ ЗЕ МУН! НЕ ДОГОНИШЬ!", "TO THE MOON! CAN'T CATCH ME!"),
                2.2f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("tarot_cash", transform.position, 0.78f, 1.35f);
        }

        private void AlertAndRallyNearbyCoders(PlayerFPSController player, bool announce = true)
        {
            if (_teamLeadRallyCooldown > 0f || IsGuru || IsEnforcer) return;
            _teamLeadRallyCooldown = 5.5f;

            var mgr = VibeCoderManager.Instance;
            int affected = 0;
            if (mgr != null)
            {
                var list = mgr.ActiveCoders;
                for (int i = 0; i < list.Count; i++)
                {
                    var other = list[i];
                    if (other == null || other == this) continue;
                    if (other.State == CoderAIState.Subdued || other.State == CoderAIState.Carried || other.State == CoderAIState.SeatedAtDesk) continue;
                    if (Vector3.Distance(transform.position, other.transform.position) > 11.5f) continue;

                    other._baitResistance = Mathf.Max(other._baitResistance, 5.0f);
                    if (other.Species.Archetype == CoderArchetype.JuniorPrompter || other.Species.Archetype == CoderArchetype.CryptoBro)
                    {
                        other.State = CoderAIState.Fleeing;
                        if (other.Species.Archetype == CoderArchetype.CryptoBro)
                        {
                            other.TriggerCryptoFleeSprint();
                        }
                    }
                    else
                    {
                        other.State = CoderAIState.Combat;
                    }
                    affected++;
                }
            }

            CombatJuiceVFX.Instance?.SpawnShockwaveRing(transform.position, 4.2f, 0.45f);
            if (!announce) return;
            string rallyText = affected > 0
                ? LocalizationDB.T("ВСЕМ НА СИНК! РАЗБЕГАЙСЯ!", "ALL HANDS ALERT! SCATTER!")
                : LocalizationDB.T("КОЛЛЕГИ, ТРЕВОГА! В ДЖИРУ!", "TEAM, ALERT! LOG IT IN JIRA!");
            Speak(transform.position + Vector3.up * 2.55f, rallyText, 2.5f);
            RingForTeam(1.15f);
        }

        // First sight, first hit and the meeting itself can all happen
        // inside the same 480 ms chime. One call per lead, not per event.
        private void RingForTeam(float pitch)
        {
            if (Time.time < _nextCall) return;
            _nextCall = Time.time + .48f / pitch;
            StudioAudioSystem.Instance?.PlaySfxAtPoint("anxiety_alarm", transform.position, .34f, pitch);
        }

        private void TickCombat(float dt)
        {
            var player = PlayerFPSController.Instance;
            if (player == null)
            {
                State = CoderAIState.Patrolling;
                return;
            }

            Vector3 toPlayer = player.transform.position - transform.position;
            toPlayer.y = 0f;
            float dist = toPlayer.magnitude;
            if (!float.IsFinite(dist)) return;
            // A player directly above the coder has no horizontal bearing; still step out of overlap.
            Vector3 playerDirection = dist > 0.00001f ? toPlayer / dist : transform.forward;

            if (IsGuru && player.transform.position.x > -9.6f) return; // Guards the wing, not the HR spawn.
            if (!IsEnforcer && !IsGuru && dist > 18f)
            {
                State = CoderAIState.Patrolling;
                return;
            }

            // Trigger 4-class archetype ability on cooldown (6.5s-9.5s)
            TryTriggerClassAbility(player, dist);

            // SeniorArchitect actively fends off close-range rushers with NDA shockwave pushback
            if (Species.Archetype == CoderArchetype.SeniorArchitect && dist < 3.6f && _abilityCooldown <= 1.5f)
            {
                _abilityCooldown = UnityEngine.Random.Range(6.5f, 9.0f);
                ExecuteSeniorCodeReviewShield(player, dist, _abilityLineIndex++ % 3);
            }

            bool isSenior = Species.Archetype == CoderArchetype.SeniorArchitect;
            float minKeepDist = isSenior ? 6.5f : 4.5f;
            float maxKeepDist = isSenior ? 10.5f : 9.5f;

            if (_cryptoDashTimer > 0f)
            {
                // Turbo Pump & Dump zig-zag dash around player
                Vector3 sideDir = Quaternion.Euler(0f, 90f * _cryptoStrafeSign, 0f) * playerDirection;
                Vector3 dashGoal = transform.position + (sideDir * 0.85f + playerDirection * (dist > 7f ? 0.45f : -0.35f)).normalized * 4.5f;
                MoveToward(dashGoal, MoveSpeed * 2.20f, dt);
            }
            else if (dist < minKeepDist)
            {
                // SeniorArchitect holds composure & keeps strict standoff distance while facing player
                Vector3 retreatGoal = transform.position - playerDirection * (isSenior ? 4.0f : 3.0f);
                MoveToward(retreatGoal, MoveSpeed * (isSenior ? 0.92f : 0.85f), dt, faceOverride: playerDirection);
            }
            else if (dist > maxKeepDist || !HasLineOfFire(player))
            {
                Vector3 goal = IsEnforcer || IsGuru ? FloorThreatDirector.Instance.NextHuntPoint(transform.position, player.transform.position) : player.transform.position;
                MoveToward(goal, MoveSpeed, dt);
            }
            else
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(playerDirection), 1f - Mathf.Exp(-9f * dt));
            }

            if (_isWindingUpThrow)
            {
                _throwWindupTimer -= dt;
                // Track player during first 65% of wind-up so strafe-dodging & Belt parrying feel fair and crisp
                if (_throwWindupTimer > _throwWindupDuration * 0.35f)
                {
                    _pendingThrowTarget = player.transform.position + Vector3.up * 1.25f;
                }
                if (_throwWindupTimer <= 0f)
                {
                    _isWindingUpThrow = false;
                    if (IsGuru)
                    {
                        _burstRemaining++;
                        _throwCooldown = _burstRemaining % 3 == 0 ? 2.1f : .18f;
                    }
                    else if (isSenior)
                    {
                        _throwCooldown = 1.65f;
                    }
                    else
                    {
                        _throwCooldown = IsEnforcer ? 2f : Species.Rarity >= VibeCoderRarity.Rare ? 2.1f : 2.9f;
                    }
                    ThrowOfficeProjectile(_pendingThrowTarget);
                }
            }
            else if (_throwCooldown <= 0f && dist < 14f && HasLineOfFire(player))
            {
                _isWindingUpThrow = true;
                _throwWindupDuration = (IsGuru && (_burstRemaining % 3 != 0)) ? 0.14f : ThrowWindupSeconds;
                _throwWindupTimer = _throwWindupDuration;
                _pendingThrowTarget = player.transform.position + Vector3.up * 1.25f;
                StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, transform.position, 0.76f, UnityEngine.Random.Range(1.22f, 1.42f));
            }
        }

        private bool HasLineOfFire(PlayerFPSController player)
        {
            return !Physics.Linecast(transform.position+Vector3.up*1.35f,player.transform.position+Vector3.up*1.25f,
                       out var hit,~0,QueryTriggerInteraction.Ignore) || hit.transform.IsChildOf(player.transform);
        }

        private void TickSubdued(float dt)
        {
            if (LocalHirePose) return;
            if (_pelvisPivot == null && VisualRoot != null)
            {
                VisualRoot.localPosition = new Vector3(0f, -0.32f, 0f);
                VisualRoot.localRotation = Quaternion.Euler(14f, Mathf.Sin(Time.time * 4f) * 12f, 0f);
            }
        }

        private void TickCarried()
        {
            var player = PlayerFPSController.Instance;
            if (player == null) return;
            // Fireman's carry slung cleanly over the right shoulder (above lower-right HUD text, zero center FOV obstruction)
            Quaternion playerYawRot = Quaternion.Euler(0f, player.CurrentYaw, 0f);
            Vector3 right = playerYawRot * Vector3.right;
            Vector3 forward = playerYawRot * Vector3.forward;
            float moveAmt = GameInput.MoveAxis.sqrMagnitude > 0.04f ? 1f : 0f;
            float bobY = Mathf.Sin(Time.time * 9.5f) * 0.032f * moveAmt + Mathf.Sin(Time.time * 2.2f) * 0.008f;
            float bobRoll = Mathf.Cos(Time.time * 4.75f) * 2.8f * moveAmt;
            transform.position = player.transform.position + right * 0.48f + forward * 0.56f + Vector3.up * (1.16f + bobY);
            transform.rotation = playerYawRot * Quaternion.Euler(72f, 145f, -18f + bobRoll);
            if (VisualRoot != null)
            {
                VisualRoot.localPosition = Vector3.zero;
                VisualRoot.localRotation = Quaternion.identity;
                VisualRoot.localScale = Vector3.one * 0.54f;
            }
        }

        private void ShowDeskRarity()
        {
            UpdateBadgeContent("777 РЕДКИЙ", "777 SHINY", new Color(1f, .92f, .28f), "777 稀有");
            _badge.characterSize = .011f;
            _badge.transform.localPosition = Vector3.up * 1.85f;
        }

        private void SetDistracted(bool distracted)
        {
            if (IsSlacking == distracted) return;
            IsSlacking = distracted;
            var game = GameStateManager.Instance;
            if (game) game.SlackingCount = Mathf.Max(0, game.SlackingCount + (distracted ? 1 : -1));
            if (distracted)
            {
                UpdateBadgeContent("Читает ленту", "Scrolling", new Color(1f, .65f, .08f), "在刷动态");
                _badge.characterSize = .011f;
                _badge.transform.localPosition = Vector3.up * 1.85f;
            }
            else if (IsShiny)
            {
                ShowDeskRarity();
            }
            else if (_badge) _badge.gameObject.SetActive(false);
        }

        // The host consumes the distraction exactly once, regardless of which player noticed it.
        internal bool ResumeDeskWork()
        {
            var game = GameStateManager.Instance;
            if (!game || State != CoderAIState.SeatedAtDesk || !IsSlacking) return false;
            if (game.CurrentFloor == 1 && GameSaveSystem.DetachedGuest)
            {
                game.RequestBanner(GameSaveSystem.DisconnectedHint, 4f);
                return false;
            }
            var room = LanCoopSession.Instance;
            if (room && room.Role == CoopRole.Guest)
            {
                room.RequestDeskReminder(NetId);
                return true;
            }
            BeginWorkInterval();
            game.AddCash(15, LocalizationDB.T("Кодер снова за работой", "Coder back at work", "程序员回到了工作状态"));
            return true;
        }

        private void BeginWorkInterval()
        {
            SetDistracted(false);
            _deskPhaseTimer = UnityEngine.Random.Range(32f, LongestWork);
        }

        private void TickSeated(float dt)
        {
            // Only the host runs this clock. Waiting out a break never pays the reminder bonus.
            if ((_deskPhaseTimer -= dt) <= 0f)
            {
                if (IsSlacking) BeginWorkInterval();
                else
                {
                    _deskPhaseTimer = UnityEngine.Random.Range(ShortestBreak, LongestBreak);
                    SetDistracted(true);
                }
            }
            if (_pelvisPivot == null && VisualRoot != null && GameStateManager.Instance.CurrentFloor != 1)
            {
                VisualRoot.localPosition = new Vector3(0f, -0.35f + Mathf.Sin(Time.time * 9f) * 0.025f, 0f);
                VisualRoot.localRotation = Quaternion.identity;
            }
        }

        private void MoveToward(Vector3 target, float speed, float dt, Vector3? faceOverride = null, bool clearStride = false)
        {
            var gsm = GameStateManager.Instance;
            Vector3 here = transform.position;
            if (!clearStride && !IsEnforcer && !IsGuru && gsm != null && (Mathf.Abs(here.x) > 10f && Mathf.Sign(here.x) * target.x < 9.1f ||
                Mathf.Abs(here.x) < 9.1f && Mathf.Abs(target.x) > 10f))
            {
                float side = Mathf.Abs(here.x) > 10f ? Mathf.Sign(here.x) : Mathf.Sign(target.x);
                float opening = here.z > 10f ? 14.5f : (here.z < -7f && gsm.NorthUnlocked ? -11f : 5.2f);
                if (Mathf.Abs(here.z - opening) > 1.25f)
                    target = new Vector3(9.6f * side + Mathf.Sign(here.x - 9.6f * side) * 1.1f, 0f, opening);
            }

            Vector3 diff = target - here;
            diff.y = 0f;
            if (diff.sqrMagnitude < (clearStride ? .0001f : .01f)) return;

            _isMovingThisFrame = true;
            Vector3 desiredDir = diff.normalized;

            // 1. Forward SphereCast obstacle lookahead & wall-avoidance steering
            Vector3 steerDir = desiredDir;
            RaycastHit aheadHit = default;
            if (clearStride) _avoidanceTimer = 0f;
            bool blockedDirectly = !clearStride && (ProbeObstacleAhead(desiredDir, ObstacleLookAhead, out aheadHit)
                || IsPointBlockedByBounds(here + desiredDir * 0.95f, gsm));

            if (_avoidanceTimer > 0f)
            {
                // Keep steering along chosen free direction until timer expires or direct path clears cleanly
                if (!blockedDirectly && _avoidanceTimer < 0.45f)
                {
                    _avoidanceTimer = 0f;
                }
                else
                {
                    steerDir = _avoidanceDir.sqrMagnitude > 0.01f ? _avoidanceDir : desiredDir;
                }
            }
            else if (blockedDirectly)
            {
                Vector3 wallNormal = aheadHit.collider != null ? aheadHit.normal : -desiredDir;
                wallNormal.y = 0f;
                steerDir = FindBestFreeDirection(desiredDir, wallNormal, preferTurn: false, gsm);
                _avoidanceDir = steerDir;
                _avoidanceTimer = 0.42f;
            }

            // 2. Smooth speed & direction interpolation (zero jerky snaps/lags)
            float speedLerp = 1f - Mathf.Exp(-10f * dt);
            _currentMoveSpeed = Mathf.Lerp(_currentMoveSpeed, speed, speedLerp);

            if (_smoothedMoveDir.sqrMagnitude < 0.01f) _smoothedMoveDir = steerDir;
            else _smoothedMoveDir = Vector3.Slerp(_smoothedMoveDir, steerDir, 1f - Mathf.Exp(-10f * dt)).normalized;

            float stepDist = _currentMoveSpeed * dt;
            Vector3 movedDir = _smoothedMoveDir;

            if (!Slide(_smoothedMoveDir, stepDist, out Vector3 hitNormal))
            {
                bool moved = false;
                // Try sliding smoothly along the wall tangent first
                if (hitNormal.sqrMagnitude > 0.01f)
                {
                    Vector3 tangent = Vector3.ProjectOnPlane(_smoothedMoveDir, hitNormal);
                    tangent.y = 0f;
                    if (tangent.sqrMagnitude > 0.01f)
                    {
                        tangent.Normalize();
                        if (Slide(tangent, stepDist, out _))
                        {
                            movedDir = tangent;
                            moved = true;
                        }
                    }
                }

                if (!moved)
                {
                    float[] tryAngles = { _avoidanceSideSign * 50f, -_avoidanceSideSign * 50f, _avoidanceSideSign * 90f, -_avoidanceSideSign * 90f, _avoidanceSideSign * 135f };
                    for (int i = 0; i < tryAngles.Length; i++)
                    {
                        Vector3 alt = Quaternion.Euler(0f, tryAngles[i], 0f) * steerDir;
                        if (Slide(alt, stepDist, out _))
                        {
                            movedDir = alt;
                            moved = true;
                            break;
                        }
                    }
                }
            }

            _feet?.Plan(!faceOverride.HasValue && Vector3.Dot(movedDir, _smoothedMoveDir) > .98f
                ? steerDir.normalized * speed : Vector3.zero);

            // 3. Smooth rotation toward actual movement (or faceOverride when backpedaling in Combat)
            Vector3 faceDir = faceOverride.HasValue && faceOverride.Value.sqrMagnitude > 0.01f ? faceOverride.Value.normalized : movedDir;
            faceDir.y = 0f;
            if (faceDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(faceDir.normalized), 1f - Mathf.Exp(-9f * dt));
            }

            // 4. 0.6s displacement stuck-recovery: if blocked by glass/door/prop, pivot immediately into a free direction
            _stuckCheckTimer += dt;
            if (_stuckCheckTimer >= StuckCheckInterval)
            {
                Vector3 now = transform.position;
                float dx = now.x - _stuckCheckPos.x;
                float dz = now.z - _stuckCheckPos.z;
                float movedDistSq = dx * dx + dz * dz;
                _stuckCheckPos = now;
                _stuckCheckTimer = 0f;

                if (!clearStride && movedDistSq < StuckMinDisplacement * StuckMinDisplacement)
                {
                    _avoidanceSideSign = -_avoidanceSideSign;
                    _avoidanceDir = FindBestFreeDirection(desiredDir, Vector3.zero, preferTurn: true, gsm);
                    _avoidanceTimer = 0.85f;
                    _smoothedMoveDir = _avoidanceDir;
                    if (State == CoderAIState.Patrolling)
                    {
                        PickNextPatrolPoint();
                    }
                }
            }
        }

        private bool ProbeObstacleAhead(Vector3 dir, float lookAhead, out RaycastHit closestHit)
        {
            closestHit = default;
            Vector3 origin = transform.position + Vector3.up * 0.92f;
            int count = Physics.SphereCastNonAlloc(origin, 0.36f, dir, _sphereCastHits, lookAhead, ~0, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < count; i++)
            {
                var h = _sphereCastHits[i];
                if (h.collider == null || h.transform.IsChildOf(transform)) continue;
                if (h.distance < bestDist)
                {
                    bestDist = h.distance;
                    closestHit = h;
                    found = true;
                }
            }
            return found;
        }

        private float MeasureFreeDistance(Vector3 dir, float maxDist, GameStateManager gsm)
        {
            float clearDist = maxDist;
            if (ProbeObstacleAhead(dir, maxDist, out RaycastHit hit))
            {
                clearDist = Mathf.Min(clearDist, hit.distance);
            }
            if (IsPointBlockedByBounds(transform.position + dir * Mathf.Min(1.2f, clearDist), gsm))
            {
                clearDist = Mathf.Min(clearDist, 0.25f);
            }
            return clearDist;
        }

        private Vector3 FindBestFreeDirection(Vector3 desiredDir, Vector3 wallNormal, bool preferTurn, GameStateManager gsm)
        {
            const float probeRange = 2.6f;
            Vector3 bestDir = Quaternion.Euler(0f, _avoidanceSideSign * 90f, 0f) * desiredDir;
            float bestScore = -999f;

            // Evaluate wall tangents first if we have a valid wall normal
            if (wallNormal.sqrMagnitude > 0.01f)
            {
                Vector3 tangentA = Vector3.Cross(Vector3.up, wallNormal.normalized);
                tangentA.y = 0f;
                if (tangentA.sqrMagnitude > 0.01f)
                {
                    tangentA.Normalize();
                    Vector3 tangentB = -tangentA;
                    Vector3[] tangents = { tangentA, tangentB };
                    for (int i = 0; i < tangents.Length; i++)
                    {
                        float clear = MeasureFreeDistance(tangents[i], probeRange, gsm);
                        float align = Vector3.Dot(tangents[i], desiredDir);
                        float score = clear * 2.0f + align * 0.9f;
                        if (score > bestScore)
                        {
                            bestScore = score;
                            bestDir = tangents[i];
                        }
                    }
                }
            }

            float[] sweepAngles = preferTurn
                ? new[] { 65f * _avoidanceSideSign, 95f * _avoidanceSideSign, -65f * _avoidanceSideSign, -95f * _avoidanceSideSign, 135f * _avoidanceSideSign, -135f * _avoidanceSideSign, 180f }
                : new[] { 45f * _avoidanceSideSign, -45f * _avoidanceSideSign, 85f * _avoidanceSideSign, -85f * _avoidanceSideSign, 130f * _avoidanceSideSign, -130f * _avoidanceSideSign, 180f };

            for (int i = 0; i < sweepAngles.Length; i++)
            {
                Vector3 candidate = Quaternion.Euler(0f, sweepAngles[i], 0f) * desiredDir;
                float clear = MeasureFreeDistance(candidate, probeRange, gsm);
                float align = Vector3.Dot(candidate, desiredDir);
                float score = clear * 2.0f + (preferTurn ? 0.25f * align : 0.85f * align);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = candidate;
                }
            }

            return bestDir.normalized;
        }

        private static bool IsPointBlockedByBounds(Vector3 p, GameStateManager gsm)
        {
            if (VibeCoderManager.OverStairwell(p) && gsm && gsm.CurrentFloor == 1) return true;
            if (p.x < -33.6f || p.x > 33.6f || p.z < -33.6f || p.z > 17.6f) return true;
            if (gsm != null && !gsm.WestUnlocked && (Mathf.Abs(p.x) > 8.95f || p.z > 15.62f || p.z < 1.25f)) return true;
            return false;
        }

        private readonly Collider[] _movementHits = new Collider[16];
        private bool Slide(Vector3 direction, float distance) => Slide(direction, distance, out _);

        private bool Slide(Vector3 direction, float distance, out Vector3 hitNormal)
        {
            hitNormal = Vector3.zero;
            if (distance <= 0.0001f) return true;
            Vector3 p = transform.position;
            if (Physics.CapsuleCast(p + Vector3.up * 0.48f, p + Vector3.up * 1.38f, 0.36f, direction,
                    out var hit, distance + 0.05f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform))
            {
                hitNormal = hit.normal;
                return false;
            }
            Vector3 next = p + direction * distance;
            var gsm = GameStateManager.Instance;
            if (VibeCoderManager.OverStairwell(next) && gsm && gsm.CurrentFloor == 1) return false;
            if (gsm != null && !gsm.WestUnlocked && (Mathf.Abs(next.x) > 8.95f || next.z > 15.62f || next.z < 1.25f))
                return false;
            int overlaps = Physics.OverlapCapsuleNonAlloc(next + Vector3.up * 0.47f, next + Vector3.up * 1.38f, 0.35f, _movementHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps; i++)
            {
                var other = _movementHits[i];
                if (other.transform.IsChildOf(transform)) continue;
                // The frog picked a clear landing before the hire walked
                // underneath it. Neither can leave if every overlapping
                // step is rejected. Permit only separating motion.
                if (other is SphereCollider && LocalHirePose && other.TryGetComponent<BugFrogNPC>(out _))
                {
                    Vector3 away = p - other.bounds.center;
                    away.y = 0f;
                    if (Vector3.Dot(away, direction) >= -.00001f) continue;
                    hitNormal = away.normalized;
                }
                return false;
            }
            transform.position = new Vector3(Mathf.Clamp(next.x, -34f, 34f), 0.01f, Mathf.Clamp(next.z, -34f, 18f));
            return true;
        }

        private void PickNextPatrolPoint()
        {
            _stateTimer = UnityEngine.Random.Range(1.4f, 3.2f);
            float x = UnityEngine.Random.Range(-18f, 18f);
            float z = UnityEngine.Random.Range(-12f, 12f);
            // Keep outside central elevator core (-4.8..4.8, -8.8..0.8)
            if (Mathf.Abs(x) < 5.2f && z > -9.2f && z < 1.2f) x = x < 0f ? -7.5f : 7.5f;
            _patrolTarget = new Vector3(x, 0f, z);
        }

        private Vector3 ThrowOrigin => transform.position + Vector3.up * 1.35f + transform.forward * .55f;

        private void ThrowOfficeProjectile(Vector3 aimWorldPos)
        {
            Vector3 spawnPos = ThrowOrigin;
            Vector3 dir = (aimWorldPos - spawnPos).normalized;
            string asset = IsEnforcer || IsGuru ? "proj_taser_dart" : ProjectileAssets[SpeciesIndex % ProjectileAssets.Length];
            var shot = OfficeProjectile3D.Spawn(spawnPos, dir, 13.5f, IsGuru ? 8f : 12f, asset, gameObject);
            if (IsGuru && shot != null)
            {
                shot.name = _burstRemaining % 2 == 0 ? "500 ERROR" : "API KEY LEAKED";
                CombatJuiceVFX.Instance?.AddOfficeTrail(shot.gameObject, new Color(1f, .14f, .05f));
                var label = new GameObject("Error readout").AddComponent<TextMesh>();
                label.transform.SetParent(shot.transform,false);
                shot.Readout=label.transform;
                ApplyLocalizedTextMeshFont(label);
                label.text = shot.name;
                label.characterSize = .019f;
                label.fontSize = 36;
                label.color = new Color(1,.17f,.1f);
            }
        }

        public bool ApplyDamage(DamageInfo info)
        {
            var gsm = GameStateManager.Instance;
            bool thermalContact = info.Kind == DamageKind.SolderingIron;
            if (IsSlacking && (info.Kind == DamageKind.Belt || info.Kind == DamageKind.SolderingIron))
            {
                if (!ResumeDeskWork()) return false;
                if (!thermalContact) StudioAudioSystem.Instance?.PlaySfx("galley_whack", .9f);
                return true;
            }
            if (IsGuru || IsEnforcer)
            {
                if (Health <= 0) return false;
                Health = Mathf.Max(0, Health - info.Amount);
                _hitFlashTimer = HitFlashDuration;
                _hitFlashActive = true;
                if (!thermalContact) _flinchT = 1f;
                PlayDamageVoice(thermalContact);
                if (Health == 0)
                {
                    FloorThreatDirector.Instance.Defeated(this);
                    gameObject.SetActive(false);
                    Destroy(gameObject);
                }
                return true;
            }
            if (State == CoderAIState.Subdued || State == CoderAIState.Carried || State == CoderAIState.SeatedAtDesk)
                return false;

            _baitResistance = 8f;
            // Use the junior's existing stumble while caught in the mesh.
            // The learner must still aim and connect every swing.
            bool tangled = info.Kind == DamageKind.Net && Species.Archetype == CoderArchetype.JuniorPrompter &&
                GameStateManager.Instance && GameStateManager.Instance.TeachingFirstCatch;
            if (tangled)
            {
                _juniorStumbleTimer = .85f;
                // Waiting at the beacon drains the panic cooldown. A successful
                // teaching swing must not trigger a throw while the arm is caught.
                _abilityCooldown = Mathf.Max(_abilityCooldown, _juniorStumbleTimer);
            }
            float egoDamage = info.Amount * Mathf.Max(1f, info.EgoBreakMultiplier);
            // Keep BareHands punch exact 1.00 damage (ArmorPiercing >= 0.99f bypasses 0.65 multiplier)
            float hpLoss = info.ArmorPiercing >= 0.99f ? info.Amount : info.Amount * 0.65f;

            // SeniorArchitect cyan NDA holo-shield: 50% damage reduction while active (preserves exact BareHands 1.00 punch contract)
            bool isBareHandsPunch = info.Amount <= 1.01f && info.ArmorPiercing >= 0.99f && info.Kind == DamageKind.Belt;
            if (_ndaShieldTimer > 0f && !isBareHandsPunch)
            {
                hpLoss *= 0.5f;
                egoDamage *= 0.5f;
                Vector3 hitPt = info.HitPoint.sqrMagnitude > 0.01f ? info.HitPoint : (transform.position + Vector3.up * 1.1f);
                if (!thermalContact)
                {
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPt, -info.HitDirection, 10, new Color(0.22f, 0.88f, 1f));
                    StudioAudioSystem.Instance?.PlaySfxAtPoint("solder_zap", hitPt, 0.55f, 1.45f);
                }
            }

            Ego = Mathf.Max(0f, Ego - egoDamage);
            Health = Mathf.Max(1f, Health - hpLoss);
            _hitFlashTimer = HitFlashDuration;
            _hitFlashActive = true;
            if (!thermalContact)
            {
                _flinchT = 1f;
                _knockbackVel = new Vector3(info.HitDirection.x, 0f, info.HitDirection.z).normalized * (tangled ? 1f : 5.2f);
            }
            PlayDamageVoice(thermalContact);

            if (info.Kind == DamageKind.Electric)
            {
                if (_stunArc == null)
                {
                    _stunArc = VolumetricLightningVFX.AttachContinuousArc(transform, new Vector3(-0.3f, 0.9f, 0f), new Vector3(0.3f, 1.4f, 0f), 0.08f, 2);
                }
            }

            if (Ego <= 0.01f || Health <= 1.5f)
            {
                GameStateManager.Instance?.RegisterFinish(info.Kind,State==CoderAIState.LuredAtBait);
                EnterSubduedState(info.Kind);
            }
            else if (State == CoderAIState.Patrolling || State == CoderAIState.LuredAtBait)
            {
                if (Species.Archetype == CoderArchetype.JuniorPrompter)
                {
                    State = CoderAIState.Fleeing;
                }
                else if (Species.Archetype == CoderArchetype.CryptoBro)
                {
                    State = CoderAIState.Fleeing;
                    TriggerCryptoFleeSprint();
                }
                else if (Species.Archetype == CoderArchetype.TeamLeadMeeter)
                {
                    State = CoderAIState.Combat;
                    AlertAndRallyNearbyCoders(PlayerFPSController.Instance);
                }
                else
                {
                    State = CoderAIState.Combat;
                }
            }
            return true;
        }

        private void PlayDamageVoice(bool thermalContact)
        {
            // Continuous contact should not stack a new voice on every damage tick.
            if (thermalContact && Time.time < _nextBurnVoiceTime) return;
            if (thermalContact) _nextBurnVoiceTime = Time.time + 0.8f;
            StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, transform.position, 0.72f, UnityEngine.Random.Range(0.88f, 1.18f));
        }

        private void EnterSubduedState(DamageKind cause)
        {
            ClearActiveClassBuffs();
            _isWindingUpThrow = false;
            _throwWindupTimer = 0f;
            State = CoderAIState.Subdued;
            _knockbackVel = Vector3.zero;
            // The net already plays this transient on release. Stacking the
            // same 2D hit again per victim clips over the spatial reaction.
            if (cause != DamageKind.Net)
                StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.9f, 0.78f);
            // The first-floor card already changes from pickup to delivery on E.
            // A timed pickup banner would still be visible while carrying the hire.
            if (GameStateManager.Instance && GameStateManager.Instance.CurrentFloor == 1 &&
                !IsEnforcer && !IsGuru) return;
            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.FormatT("{0} сломлен! Подойди и забери по NDA [E].", "{0} subdued! Press [E] to capture via NDA.", LocalizationDB.Tr(Species.NameRu)),
                2.8f);
        }

        public void DropFromCarry(Vector3 worldPos)
        {
            _onShoulder = false;
            _handoffDuration = _crouchAge = 0f;
            ClearActiveClassBuffs();
            IsThrown = false;
            _isWindingUpThrow = false;
            _throwWindupTimer = 0f;
            State = CoderAIState.Subdued;
            _knockbackVel = Vector3.zero;
            transform.position = VibeCoderManager.SupportedPosition(new Vector3(worldPos.x, Mathf.Max(0f, worldPos.y), worldPos.z));
            Vector3 euler = transform.eulerAngles;
            transform.rotation = Quaternion.Euler(0f, euler.y, 0f);
            if (VisualRoot != null)
            {
                VisualRoot.localPosition = Vector3.zero;
                VisualRoot.localRotation = Quaternion.identity;
                VisualRoot.localScale = Vector3.one;
            }
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c != null) c.enabled = true;
            }
        }

        /// <summary>
        /// Public API contract: launches a subdued coder in a smooth parabolic flight (gravity -18f)
        /// with wall bounce, landing back in Subdued state with thud SFX + dust puff so a teammate can catch/pick them up!
        /// </summary>
        public void LaunchThrown(Vector3 origin, Vector3 velocity)
        {
            BeginThrown(origin, velocity, false);
        }

        private void BeginThrown(Vector3 origin, Vector3 velocity, bool shoulder)
        {
            _shoulderFlight = shoulder;
            _onShoulder = false;
            _handoffDuration = _crouchAge = 0f;
            ClearActiveClassBuffs();
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CarriedCoder == this)
            {
                gsm.CarriedCoder = null;
            }

            _isWindingUpThrow = false;
            _throwWindupTimer = 0f;
            _knockbackVel = Vector3.zero;
            State = CoderAIState.Subdued;
            IsThrown = true;
            _thrownAge = 0f;
            _thrownVelocity = velocity;
            _thrownSpinDeg = new Vector3(
                UnityEngine.Random.Range(-170f, 170f),
                UnityEngine.Random.Range(240f, 400f),
                UnityEngine.Random.Range(-130f, 130f));

            transform.position = origin;
            if (VisualRoot != null)
            {
                VisualRoot.localPosition = Vector3.zero;
                VisualRoot.localRotation = Quaternion.identity;
                VisualRoot.localScale = Vector3.one;
            }

            // A solo shoulder pass is not catchable until landing.
            if (!shoulder)
                foreach (var c in GetComponentsInChildren<Collider>(true))
                    if (c != null) c.enabled = true;

            StudioAudioSystem.Instance?.PlaySfxAtPoint("belt_whip", origin, 0.72f, 1.18f);
            StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, origin, 0.75f, 1.38f);
        }

        private void TickThrownFlight(float dt)
        {
            _thrownAge += dt;
            if (_shoulderFlight)
            {
                TickShoulderFlight();
                return;
            }
            _thrownVelocity.y += ThrownGravity * dt;

            Vector3 curPos = transform.position;
            Vector3 step = _thrownVelocity * dt;
            float stepDist = step.magnitude;

            if (stepDist > 0.0005f)
            {
                Vector3 dir = step / stepDist;
                if (Physics.SphereCast(curPos + Vector3.up * 0.45f, 0.34f, dir, out RaycastHit hit, stepDist + 0.06f, ~0, QueryTriggerInteraction.Ignore))
                {
                    bool ignoreHit = hit.transform.IsChildOf(transform) ||
                        (_thrownAge < 0.16f && PlayerFPSController.Instance != null && hit.transform.IsChildOf(PlayerFPSController.Instance.transform));

                    if (!ignoreHit)
                    {
                        if (Mathf.Abs(hit.normal.y) < 0.55f)
                        {
                            // Wall bounce!
                            Vector3 reflected = Vector3.Reflect(_thrownVelocity, hit.normal);
                            _thrownVelocity = new Vector3(reflected.x * 0.55f, Mathf.Max(reflected.y * 0.45f, 1.2f), reflected.z * 0.55f);
                            curPos = hit.point + hit.normal * 0.38f - Vector3.up * 0.45f;
                            step = Vector3.zero;

                            StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", hit.point, 0.76f, 1.12f);
                            CombatJuiceVFX.Instance?.SpawnSurfaceImpact(hit, 10, new Color(0.92f, 0.88f, 0.80f));
                            OfficePropChaos.TriggerBlast(hit.point, 2.4f, 5.0f);
                        }
                        else if (hit.normal.y >= 0.55f && _thrownVelocity.y <= 0f)
                        {
                            LandFromThrown(new Vector3(hit.point.x, Mathf.Max(0.01f, hit.point.y), hit.point.z));
                            return;
                        }
                    }
                }
            }

            Vector3 nextPos = curPos + step;

            // Keep inside Floor 1 skyscraper bounds with soft wall bounce
            if (nextPos.x < -34f || nextPos.x > 34f)
            {
                nextPos.x = Mathf.Clamp(nextPos.x, -34f, 34f);
                _thrownVelocity.x = -_thrownVelocity.x * 0.5f;
            }
            if (nextPos.z < -34f || nextPos.z > 18f)
            {
                nextPos.z = Mathf.Clamp(nextPos.z, -34f, 18f);
                _thrownVelocity.z = -_thrownVelocity.z * 0.5f;
            }

            // Land smoothly back on the floor in Subdued state
            if ((nextPos.y <= 0.02f && _thrownVelocity.y <= 0f) || _thrownAge > 4.5f)
            {
                LandFromThrown(new Vector3(nextPos.x, 0.01f, nextPos.z));
                return;
            }

            transform.position = nextPos;
            transform.Rotate(_thrownSpinDeg * dt, Space.Self);
        }

        private void LandFromThrown(Vector3 landPos)
        {
            bool shoulder = _shoulderFlight;
            _shoulderFlight = false;
            IsThrown = false;
            _thrownVelocity = Vector3.zero;
            State = CoderAIState.Subdued;

            transform.position = VibeCoderManager.SupportedPosition(new Vector3(landPos.x, Mathf.Max(0.01f, landPos.y), landPos.z));
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

            if (VisualRoot != null)
            {
                VisualRoot.localPosition = Vector3.zero;
                VisualRoot.localRotation = Quaternion.identity;
                VisualRoot.localScale = Vector3.one;
            }
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c != null) c.enabled = true;
            }

            StudioAudioSystem.Instance?.PlaySfxAtPoint("land_thud", transform.position, 0.90f, 0.94f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 0.14f, Vector3.up, 12, new Color(0.88f, 0.84f, 0.76f));
            if (!shoulder) OfficePropChaos.TriggerBlast(transform.position, 2.2f, 4.2f);
        }

        /// <summary>
        /// Public API contract: smoothly updates NPC state when running on a Co-op Guest.
        /// </summary>
        public void ApplyNetworkSnapshot(Vector3 pos, float yaw, CoderAIState state, float hp, bool isShiny, bool distracted = false)
        {
            if (_wasSeated && state == CoderAIState.SeatedAtDesk && (_netTargetPos - pos).sqrMagnitude > .45f * .45f)
                ClearDeskReflection();
            if (state != CoderAIState.SeatedAtDesk || State != state || distracted != IsSlacking)
                _deskPhaseTimer = 0f;
            // A signed seat supersedes a throw already being shown locally.
            // Landing it later would make the hired person collectible again.
            if (state is CoderAIState.SeatedAtDesk or CoderAIState.Carried && IsThrown)
            {
                IsThrown = _shoulderFlight = false;
                _thrownVelocity = Vector3.zero;
            }
            _hasNetworkSnapshot = true;
            _netTargetPos = pos;
            _netTargetYaw = yaw;
            Health = hp;

            if (isShiny && !IsShiny)
            {
                IsShiny = true;
                ApplyShinyVisuals();
            }

            if (State != state)
            {
                State = state;
                if (state == CoderAIState.Carried)
                {
                    IsThrown = false;
                    ClearActiveClassBuffs();
                    foreach (var c in GetComponentsInChildren<Collider>(true))
                        if (c != null) c.enabled = false;
                }
                else
                {
                    if (VisualRoot != null)
                    {
                        VisualRoot.localPosition = Vector3.zero;
                        VisualRoot.localRotation = Quaternion.identity;
                        VisualRoot.localScale = Vector3.one;
                    }
                    foreach (var c in GetComponentsInChildren<Collider>(true))
                        if (c != null) c.enabled = true;
                }
            }

            SetDistracted(state == CoderAIState.SeatedAtDesk && distracted);
            // Snap immediately on first snapshot if far away (initial spawn sync)
            if (Vector3.SqrMagnitude(transform.position - pos) > 36f)
            {
                transform.position = pos;
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
        }

        private bool LocalCarrier(GameStateManager game)
        {
            if (game.CarriedCoder == this) return true;
            var helper = HowToVibeCoder.Soul.InternDroneCompanion.Instance;
            return helper && helper.CaptureDelivery(this).IsHauling;
        }

        internal bool RemoteCarry(out Vector3 ground)
        {
            ground = new Vector3(_netTargetPos.x, .01f, _netTargetPos.z);
            return _hasNetworkSnapshot && State == CoderAIState.Carried && GameStateManager.Instance &&
                !LocalCarrier(GameStateManager.Instance);
        }

        internal void AdoptTeamState(GameStateManager game)
        {
            if (!_hasNetworkSnapshot) return;
            _hasNetworkSnapshot = false;
            if (IsThrown || LocalCarrier(game)) return;
            // Do not turn another player's cargo into a local pickup event.
            // As with Continue, an airborne pose alone has no usable velocity.
            if (State == CoderAIState.Carried || State == CoderAIState.Subdued && _netTargetPos.y > .1f)
            {
                DropFromCarry(new Vector3(_netTargetPos.x, .01f, _netTargetPos.z));
                return;
            }
            var facing = Quaternion.Euler(0f, _netTargetYaw, 0f);
            if (State == CoderAIState.SeatedAtDesk)
            {
                var desk = InteractableStation.ResolveDesk(DeskKey, _netTargetPos);
                if (desk && DeskKey != null) desk.SeatCoder(this, _deskPhaseTimer, IsSlacking);
                else SeatAtWorkstation(_netTargetPos, facing, _deskPhaseTimer, IsSlacking);
            }
            else transform.SetPositionAndRotation(_netTargetPos, facing);
        }

        private void UpdateActiveClassBuffs(float dt)
        {
            if (_cryptoDashTimer > 0f)
            {
                _cryptoDashTimer = Mathf.Max(0f, _cryptoDashTimer - dt);
                _cryptoSparkTick -= dt;
                if (_cryptoSparkTick <= 0f)
                {
                    _cryptoSparkTick = 0.12f;
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(
                        transform.position + Vector3.up * 0.85f,
                        -transform.forward + Vector3.up * 0.35f,
                        8,
                        new Color(1f, 0.82f, 0.24f));
                }

                // Leave 2 decoy coin sparks along the dash path
                if (_cryptoDecoysSpawned == 1 && _cryptoDashTimer <= 0.82f)
                {
                    _cryptoDecoysSpawned = 2;
                    CryptoCoinDecoy.Spawn(transform.position + Vector3.up * 0.72f);
                }
            }

            if (_ndaShieldTimer > 0f)
            {
                _ndaShieldTimer = Mathf.Max(0f, _ndaShieldTimer - dt);
                if (_ndaShieldVisual != null)
                {
                    _ndaShieldVisual.SetActive(true);
                    _ndaShieldVisual.transform.Rotate(Vector3.up, 75f * dt);
                    float pulse = 1f + 0.05f * Mathf.Sin(Time.time * 14f);
                    _ndaShieldVisual.transform.localScale = new Vector3(1.18f * pulse, 2.05f, 1.18f * pulse);
                }
                if (_ndaShieldTimer <= 0f)
                {
                    SetNdaShieldVisualActive(false);
                }
            }
        }

        private void ClearActiveClassBuffs()
        {
            _cryptoDashTimer = 0f;
            _ndaShieldTimer = 0f;
            SetNdaShieldVisualActive(false);
        }

        private void SetNdaShieldVisualActive(bool active)
        {
            if (active)
            {
                if (_ndaShieldVisual == null)
                {
                    var shell = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    shell.name = "SeniorNdaHoloShield";
                    shell.transform.SetParent(transform, false);
                    shell.transform.localPosition = new Vector3(0f, 1.02f, 0f);
                    shell.transform.localScale = new Vector3(1.18f, 2.05f, 1.18f);
                    var col = shell.GetComponent<Collider>();
                    if (col != null) Destroy(col);

                    var rend = shell.GetComponent<Renderer>();
                    var mat = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(0.16f, 0.82f, 1.25f, 0.36f));
                    rend.sharedMaterial = mat;
                    rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    _ndaShieldVisual = shell;

                    _ndaShieldArc = VolumetricLightningVFX.AttachContinuousArc(
                        shell.transform,
                        new Vector3(-0.42f, -0.35f, 0.2f),
                        new Vector3(0.42f, 0.35f, -0.2f),
                        0.032f,
                        2,
                        false,
                        0.18f);
                }
                _ndaShieldVisual.SetActive(true);
            }
            else if (_ndaShieldVisual != null)
            {
                _ndaShieldVisual.SetActive(false);
            }
        }

        private void TryTriggerClassAbility(PlayerFPSController player, float distToPlayer)
        {
            if (IsGuru || IsEnforcer || IsThrown) return;
            if (_abilityCooldown > 0f || player == null) return;
            if (distToPlayer > 13.5f) return;
            if (Species.Archetype == CoderArchetype.JuniorPrompter && !HasLineOfFire(player)) return;

            _abilityCooldown = UnityEngine.Random.Range(6.5f, 9.5f);
            int idx = _abilityLineIndex++ % 3;

            switch (Species.Archetype)
            {
                case CoderArchetype.JuniorPrompter:
                    ExecuteJuniorPromptPanic(player, idx);
                    break;

                case CoderArchetype.TeamLeadMeeter:
                    ExecuteTeamLeadUrgentDaily(player, idx);
                    break;

                case CoderArchetype.CryptoBro:
                    ExecuteCryptoPumpAndDump(idx);
                    break;

                case CoderArchetype.SeniorArchitect:
                    ExecuteSeniorCodeReviewShield(player, distToPlayer, idx);
                    break;
            }
        }

        private void ExecuteJuniorPromptPanic(PlayerFPSController player, int lineIdx)
        {
            // Hurls a hot coffee cup / glitch token projectile toward player while panicking backwards
            Vector3 spawnPos = transform.position + Vector3.up * 1.38f + transform.forward * 0.45f;
            Vector3 targetPos = player.transform.position + Vector3.up * 1.20f;
            Vector3 toPlayer = (targetPos - spawnPos).normalized;

            var shot = OfficeProjectile3D.Spawn(spawnPos, toPlayer, 15.2f, 10f, "proj_coffee_cup", gameObject);
            if (shot != null)
            {
                CombatJuiceVFX.Instance?.AddOfficeTrail(shot.gameObject, new Color(1f, .55f, .12f));
            }

            Vector3 away = transform.position - player.transform.position;
            away.y = 0f;
            if (away.sqrMagnitude > 0.01f)
            {
                _knockbackVel = away.normalized * 6.4f;
            }

            string line = LocalizationDB.T(JuniorLinesRu[lineIdx], JuniorLinesEn[lineIdx]);
            Speak(transform.position + Vector3.up * 2.55f, line, 2.5f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(spawnPos, toPlayer, 10, new Color(1f, 0.62f, 0.22f));
            StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, transform.position, 0.85f, 1.48f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("water_splash", spawnPos, 0.55f, 1.35f);
        }

        // A single, visible speaker gets the floor. Never queue stale reactions:
        // the player may already be carrying the speaker when the line appears.
        private static float _nextOfficeLine;
        private static HologramSpeechBubbleEffect _officeSpeech;
        private void Speak(Vector3 point, string line, float duration)
        {
            var game = GameStateManager.Instance;
            if (game && game.CurrentFloor == 1)
            {
                if (game.CurrentScreen != GameScreen.Playing || Time.time < _nextOfficeLine ||
                    game.CarriedCoder || (ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive) ||
                    (VeronikaBoothController.Instance && VeronikaBoothController.Instance.ExplainingLift)) return;
                var player = PlayerFPSController.Instance;
                if (!player || !player.PlayerCamera) return;
                bool follow = LocalHirePose;
                var view = player.PlayerCamera.WorldToViewportPoint(follow
                    ? transform.position + Vector3.up * HologramSpeechBubbleEffect.OfficeAnchor : point);
                if (view.z < 1.7f || view.z > 13f || view.x < .1f || view.x > .9f ||
                    view.y < .1f || view.y > .96f) return;
                _nextOfficeLine = Time.time + duration + .25f;
                if (follow)
                {
                    var bubble = CombatJuiceVFX.Instance?.SpawnHologramBubble(point, line, duration, .65f);
                    if (bubble)
                    {
                        _officeSpeech = bubble.GetComponent<HologramSpeechBubbleEffect>();
                        _officeSpeech.TrackOfficeSpeaker(transform, player.PlayerCamera);
                    }
                    return;
                }
            }
            CombatJuiceVFX.Instance?.SpawnHologramBubble(point, line, duration);
        }

        private void ExecuteTeamLeadUrgentDaily(PlayerFPSController player, int lineIdx)
        {
            // Drops a pulsing golden floor aura ring (r = 3.2m, 4.5s) labeled "СРОЧНЫЙ ДЕЙЛИК" and alerts/scatters nearby coders
            Vector3 ringPos = Vector3.Lerp(transform.position, player.transform.position, 0.38f);
            ringPos.y = 0.03f;
            UrgentDailyAuraRing.Spawn(ringPos, 3.2f, 4.5f);
            // The meeting already has a line and a chime of its own.
            AlertAndRallyNearbyCoders(player, announce: false);

            string line = LocalizationDB.T(TeamLeadLinesRu[lineIdx], TeamLeadLinesEn[lineIdx]);
            Speak(transform.position + Vector3.up * 2.55f, line, 2.7f);
            RingForTeam(1.18f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("case_tick", transform.position, .46f, 1.05f);
        }

        private void ExecuteCryptoPumpAndDump(int lineIdx)
        {
            // 1.6s turbo speed-dash with golden spark trail leaving 2 decoy coin sparks that briefly dazzle
            _cryptoDashTimer = 1.6f;
            _cryptoSparkTick = 0f;
            _cryptoDecoysSpawned = 1;
            _cryptoStrafeSign = UnityEngine.Random.value < 0.5f ? 1f : -1f;

            CryptoCoinDecoy.Spawn(transform.position + Vector3.up * 0.72f);

            string line = LocalizationDB.T(CryptoBroLinesRu[lineIdx], CryptoBroLinesEn[lineIdx]);
            Speak(transform.position + Vector3.up * 2.55f, line, 2.6f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.0f, Vector3.up, 16, new Color(1f, 0.84f, 0.24f));
            StudioAudioSystem.Instance?.PlaySfxAtPoint("tarot_cash", transform.position, 0.82f, 1.32f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("shiny_sparkle", transform.position, 0.75f, 1.15f);
        }

        private void ExecuteSeniorCodeReviewShield(PlayerFPSController player, float distToPlayer, int lineIdx)
        {
            // 2.5s cyan NDA holo-shield (50% damage reduction) + short-range shockwave pushback (r = 3.2m)
            _ndaShieldTimer = 2.5f;
            SetNdaShieldVisualActive(true);

            CombatJuiceVFX.Instance?.SpawnShockwaveRing(transform.position, 3.4f, 0.42f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.0f, Vector3.up, 18, new Color(0.24f, 0.88f, 1f));
            OfficePropChaos.TriggerBlast(transform.position, 3.6f, 6.2f);

            if (distToPlayer <= 3.2f)
            {
                Vector3 pushDir = player.transform.position - transform.position;
                pushDir.y = 0f;
                if (pushDir.sqrMagnitude < 0.001f) pushDir = transform.forward;
                pushDir.Normalize();

                var cc = player.GetComponent<CharacterController>();
                if (cc != null && cc.enabled)
                {
                    cc.Move(pushDir * 2.15f + Vector3.up * 0.18f);
                }
                player.AddCameraShake(0.32f);
                player.AddFovKick(2.8f);
            }

            string line = LocalizationDB.T(SeniorLinesRu[lineIdx], SeniorLinesEn[lineIdx]);
            Speak(transform.position + Vector3.up * 2.55f, line, 2.7f);
            StudioAudioSystem.Instance?.PlaySfxAtPoint("solder_zap", transform.position, 0.86f, 0.82f);
            StudioAudioSystem.Instance?.PlayCoderReaction(ref _nextReaction, transform.position, 0.78f, 0.78f);
        }

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            return gsm != null && gsm.CarriedCoder == null && !(IsThrown && _shoulderFlight) &&
                (State == CoderAIState.Subdued || (State == CoderAIState.SeatedAtDesk && IsSlacking));
        }

        public string GetPromptText()
        {
            if (State == CoderAIState.SeatedAtDesk)
                return LocalizationDB.T("[E] Напомнить о задаче", "[E] Give a task reminder", "[E] 提醒工作任务");
            if (Narrative.HireRelay.Guest(GameStateManager.Instance))
                return LocalizationDB.T("[E] Взять кодера для передачи", "[E] Pick up coder for a pass", "[E] 接起程序员准备传球");
            if (GameStateManager.Instance && GameStateManager.Instance.FulfillsHire(Species, true))
                return LocalizationDB.T("[E] Оформить NDA для контракта", "[E] Sign NDA for the contract", "[E] 签署合约保密协议");
            return LocalizationDB.FormatT("[E] Оформить NDA и взять ({0})", "[E] Sign NDA & Carry ({0})", LocalizationDB.Tr(Species.NameRu));
        }

        public void Interact(GameObject interactor)
        {
            var gsm = GameStateManager.Instance;
            if (!CanInteract()) return;
            if (State == CoderAIState.SeatedAtDesk)
            {
                ResumeDeskWork();
                return;
            }

            IsThrown = false;
            ClearActiveClassBuffs();

            if (_stunArc) ClearStunArc();

            if (LocalHirePose) BeginHandoff(.48f);
            State = CoderAIState.Carried;
            gsm.CarriedCoder = this;
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c != null) c.enabled = false;
            }
            if (VisualRoot != null)
            {
                VisualRoot.localPosition = Vector3.zero;
                VisualRoot.localRotation = Quaternion.identity;
                VisualRoot.localScale = LocalHirePose ? Vector3.one : Vector3.one * .62f;
            }
            StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.9f, 1.15f);
            if (gsm.Onboarding <= OnboardingStep.CaptureFirstCoder)
            {
                gsm.AdvanceOnboarding(OnboardingStep.SeatFirstGalley);
            }
        }

        private void ClearStunArc()
        {
            Destroy(_stunArc.gameObject);
            _stunArc = null;
        }

        public void SeatAtWorkstation(Vector3 seatPos, Quaternion seatRot, float remaining = 0f, bool distracted = false)
        {
            if (_wasSeated) ClearDeskReflection();
            if (_onShoulder && LocalHirePose) BeginHandoff(.52f);
            _onShoulder = false;
            IsThrown = false;
            ClearActiveClassBuffs();
            State = CoderAIState.SeatedAtDesk;
            // Old saves may have a distraction flag but no break duration.
            _deskPhaseTimer = remaining > 0f && float.IsFinite(remaining)
                ? Mathf.Min(remaining, distracted ? LongestBreak : LongestWork)
                : distracted ? UnityEngine.Random.Range(ShortestBreak, LongestBreak) : UnityEngine.Random.Range(22f, 32f);
            SetDistracted(distracted);
            transform.position = seatPos;
            transform.rotation = seatRot;
            if (VisualRoot != null)
            {
                VisualRoot.localPosition = Vector3.zero;
                VisualRoot.localRotation = Quaternion.identity;
                VisualRoot.localScale = Vector3.one;
                // The courier and the hire can run in either LateUpdate order.
                if (_leavingRide)
                {
                    _leavingRide = false;
                    VisualRoot.SetPositionAndRotation(_handoffCentre - _handoffRotation * Vector3.up * BodyCentre, _handoffRotation);
                }
            }
            foreach (var c in GetComponentsInChildren<Collider>(true))
            {
                if (c != null) c.enabled = true;
            }
        }
    }

    // The monitor holder sits on the walnut top. Keeping the pool on the holder also
    // removes its light immediately when that particular screen is knocked off its desk.
    internal sealed class DeskScreenReflection : MonoBehaviour
    {
        private MeshRenderer _pool;
        private Mesh _surfaceMesh;

        internal static DeskScreenReflection Attach(Transform monitor, bool portrait)
        {
            if (!monitor) return null;
            var reflection = monitor.gameObject.AddComponent<DeskScreenReflection>();
            var surface = new GameObject("Monitor reflection");
            surface.transform.SetParent(monitor, false);
            surface.transform.localPosition = new Vector3(0f, .003f, portrait ? -.108f : -.125f);
            surface.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            surface.transform.localScale = new Vector3(portrait ? .46f : 1.14f, .46f, 1f);
            // The falloff shader takes its RGBA from the vertices; do not rely on a
            // primitive's missing color stream, or override the shared material per draw.
            Color tint = portrait ? new Color(.64f, .97f, 1f, .08f) : new Color(.63f, .83f, 1f, .12f);
            reflection._surfaceMesh = new Mesh
            {
                name = "Desk screen spill",
                vertices = new[] { new Vector3(-.5f, -.5f), new Vector3(-.5f, .5f),
                    new Vector3(.5f, .5f), new Vector3(.5f, -.5f) },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
                colors = new[] { tint, tint, tint, tint },
                triangles = new[] { 0, 1, 2, 0, 2, 3 }
            };
            reflection._surfaceMesh.UploadMeshData(true);
            surface.AddComponent<MeshFilter>().sharedMesh = reflection._surfaceMesh;
            var pool = surface.AddComponent<MeshRenderer>();
            pool.sharedMaterial = BossOrdnance.Profile(1);
            pool.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pool.receiveShadows = false;
            reflection._pool = pool;
            return reflection;
        }

        private void OnTransformParentChanged() => Remove();

        internal void Remove()
        {
            if (_pool)
            {
                _pool.enabled = false;
                Destroy(_pool.gameObject);
                _pool = null;
            }
            Destroy(this);
        }

        private void OnDestroy()
        {
            if (_surfaceMesh) Destroy(_surfaceMesh);
        }
    }

    /// <summary>
    /// Spinning 3D office projectile (coffee cup, mechanical keyboard, laptop, taser dart) thrown by Vibe Coders.
    /// Can be dodged or parried right back with the 90s Belt!
    /// </summary>
    public sealed class OfficeProjectile3D : MonoBehaviour, IParryable
    {
        public Transform Readout;
        private void LateUpdate()
        {
            if (Readout && PlayerFPSController.Instance) Readout.rotation=PlayerFPSController.Instance.PlayerCamera.transform.rotation;
        }
        private Vector3 _velocity;
        private float _damage;
        private float _age;
        private GameObject _owner;
        private bool _parried;

        public static OfficeProjectile3D Spawn(Vector3 pos, Vector3 dir, float speed, float damage, string modelAsset, GameObject owner)
        {
            dir = dir.normalized;
            if (!Floor1ProjectileBounds.Contains(pos) || !(dir.sqrMagnitude > 0f) || !float.IsFinite(speed) || speed <= 0f)
                return null;

            var go = new GameObject($"Projectile_{modelAsset}");
            go.transform.position = pos;

            var model = RuntimeModelLoader.TryInstantiateModel("Weapons", modelAsset, go.transform)
                ?? RuntimeModelLoader.TryInstantiateModel("Environment", modelAsset, go.transform);
            if (model == null)
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Cube);
                fallback.transform.SetParent(go.transform, false);
                fallback.transform.localScale = new Vector3(0.28f, 0.14f, 0.22f);
                Destroy(fallback.GetComponent<Collider>());
                fallback.GetComponent<Renderer>().sharedMaterial = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(220, 145, 55, 255), 0.3f, 0.5f);
            }
            else
            {
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) Destroy(c);
            }

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.26f;
            col.isTrigger = true;

            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var proj = go.AddComponent<OfficeProjectile3D>();
            proj._velocity = dir * speed;
            proj._damage = damage;
            proj._owner = owner;
            return proj;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (GameStateManager.Instance.CurrentScreen != GameScreen.Playing) return;
            _age += dt;
            Vector3 position = transform.position;
            Vector3 nextPosition = position + _velocity * dt;
            if (_age > 5f || !Floor1ProjectileBounds.Contains(position) || !Floor1ProjectileBounds.Contains(nextPosition))
            {
                Destroy(gameObject);
                return;
            }

            transform.position = nextPosition;
            transform.Rotate(new Vector3(360f, 480f, 220f) * dt);
        }

        public bool TryParry(Vector3 newDirection, GameObject parrier)
        {
            newDirection = newDirection.normalized;
            if (_parried || !(newDirection.sqrMagnitude > 0f)) return false;
            _parried = true;
            _owner = parrier;
            _velocity = newDirection * (_velocity.magnitude * 1.55f);
            _damage *= 2.4f;
            _age = 0f;
            return true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.gameObject == _owner) return;

            if (!_parried)
            {
                var player = other.GetComponentInParent<PlayerFPSController>();
                if (player != null)
                {
                    player.TakeDamage(_damage, transform.position);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position, -_velocity.normalized, 10);
                    Destroy(gameObject);
                    return;
                }
            }
            else
            {
                var dmg = other.GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    dmg.ApplyDamage(new DamageInfo
                    {
                        Amount = _damage,
                        EgoBreakMultiplier = 3.0f,
                        ArmorPiercing = 0.8f,
                        Kind = DamageKind.Belt,
                        HitPoint = transform.position,
                        HitDirection = _velocity.normalized,
                        Instigator = _owner
                    });
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position, -_velocity.normalized, 16);
                    Destroy(gameObject);
                    return;
                }
            }

            if (!other.isTrigger && other.GetComponentInParent<VibeCoderNPC>() == null)
            {
                Destroy(gameObject);
            }
        }
    }

    /// <summary>
    /// TeamLeadMeeter «Срочный Дейлик» pulsing golden floor aura ring (r = 3.2m, 4.5s).
    /// Slows any player standing inside by 40% (ref-counted clean restore!) and drains stamina.
    /// </summary>
    public sealed class UrgentDailyAuraRing : MonoBehaviour
    {
        private static int _activeSlowRefCount;
        internal static bool IsSlowingPlayer => _activeSlowRefCount > 0;
        private Material _rimMaterial, _floorMaterial, _plateMaterial;
        private static float _savedWalkSpeed;
        private static float _savedSprintSpeed;
        private static float _savedCrouchSpeed;

        private float _radius = 3.2f;
        private float _duration = 4.5f;
        private float _age;
        private bool _playerInside;
        private LineRenderer _ringLr;
        private Transform _discTransform;
        private TextMesh _label;
        private Light _glow;
        private const int Segments = 56;

        public static void Spawn(Vector3 floorPos, float radius = 3.2f, float duration = 4.5f)
        {
            var go = new GameObject("UrgentDailyAuraRing");
            go.transform.position = new Vector3(floorPos.x, 0.03f, floorPos.z);
            var aura = go.AddComponent<UrgentDailyAuraRing>();
            aura.Initialize(radius, duration);
        }

        private void Initialize(float radius, float duration)
        {
            _radius = Mathf.Max(1.0f, radius);
            _duration = Mathf.Max(1.0f, duration);

            // Pulsing golden perimeter ring
            _ringLr = gameObject.AddComponent<LineRenderer>();
            _ringLr.sharedMaterial = _rimMaterial = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(2.4f, 1.65f, 0.28f, 0.92f));
            _ringLr.useWorldSpace = false;
            _ringLr.loop = true;
            _ringLr.positionCount = Segments;
            _ringLr.startWidth = 0.14f;
            _ringLr.endWidth = 0.14f;
            _ringLr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _ringLr.receiveShadows = false;

            for (int i = 0; i < Segments; i++)
            {
                float ang = (i / (float)Segments) * Mathf.PI * 2f;
                _ringLr.SetPosition(i, new Vector3(Mathf.Cos(ang) * _radius, 0.04f, Mathf.Sin(ang) * _radius));
            }

            // Soft golden floor disc
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "DailyAuraDisc";
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            disc.transform.localScale = new Vector3(_radius * 2f, 0.005f, _radius * 2f);
            Destroy(disc.GetComponent<Collider>());
            var discRend = disc.GetComponent<Renderer>();
            discRend.sharedMaterial = _floorMaterial = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(0.85f, 0.56f, 0.08f, 0.20f));
            discRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            discRend.receiveShadows = false;
            _discTransform = disc.transform;

            // On F1 a single HUD warning follows the actual debuff, not each ring.
            if (!GameStateManager.Instance || GameStateManager.Instance.CurrentFloor != 1) CreateWorldLabel();

            var lightGo = new GameObject("DailyAuraLight");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.55f, 0f);
            _glow = lightGo.AddComponent<Light>();
            _glow.type = LightType.Point;
            _glow.color = new Color(1f, 0.78f, 0.24f);
            _glow.range = _radius * 1.4f;
            _glow.intensity = 2.4f;
            _glow.shadows = LightShadows.None;
        }

        private void CreateWorldLabel()
        {
            // Floating overhead label "СРОЧНЫЙ ДЕЙЛИК" with crisp dark backing plate (high enough to clear plants/desks)
            var labelGo = new GameObject("DailyAuraLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            _label = labelGo.AddComponent<TextMesh>();
            _label.text = LocalizationDB.T("СРОЧНЫЙ ДЕЙЛИК", "URGENT DAILY");
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.characterSize = 0.019f;
            _label.fontSize = 64;
            _label.color = new Color(1f, 0.90f, 0.36f, 1f);
            Font font = LocalizationDB.GetBodyFont();
            if (font != null)
            {
                _label.font = font;
                var mr = _label.GetComponent<MeshRenderer>();
                if (mr != null && font.material != null) mr.sharedMaterial = font.material;
            }
            var bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bg.name = "DailyAuraLabelBg";
            bg.transform.SetParent(labelGo.transform, false);
            bg.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            bg.transform.localScale = new Vector3(1.85f, 0.36f, 0.015f);
            var bgCol = bg.GetComponent<Collider>();
            if (bgCol != null) { if (Application.isPlaying) Destroy(bgCol); else DestroyImmediate(bgCol); }
            var bgRend = bg.GetComponent<Renderer>();
            if (bgRend != null)
            {
                var bgMat = _plateMaterial = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
                bgMat.color = new Color(0.06f, 0.04f, 0.04f, 0.92f);
                bgRend.sharedMaterial = bgMat;
                bgRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                bgRend.receiveShadows = false;
            }
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CurrentScreen != GameScreen.Playing) return;

            float dt = Time.deltaTime;
            _age += dt;
            if (_age >= _duration)
            {
                ReleaseSlowIfHeld();
                Destroy(gameObject);
                return;
            }

            float remainFrac = Mathf.Clamp01((_duration - _age) / 0.5f);
            float pulse = 0.94f + 0.07f * Mathf.Sin(_age * 7.5f);
            if (_discTransform != null)
            {
                _discTransform.localScale = new Vector3(_radius * 2f * pulse, 0.005f, _radius * 2f * pulse);
            }
            if (_ringLr != null)
            {
                float w = (0.11f + 0.04f * Mathf.Sin(_age * 9f)) * remainFrac;
                _ringLr.startWidth = w;
                _ringLr.endWidth = w;
            }
            if (_glow != null)
            {
                _glow.intensity = (2.0f + 0.7f * Mathf.Sin(_age * 8f)) * remainFrac;
            }
            if (_label != null)
            {
                Camera cam = PlayerFPSController.Instance != null && PlayerFPSController.Instance.PlayerCamera != null
                    ? PlayerFPSController.Instance.PlayerCamera
                    : Camera.main;
                if (cam != null) _label.transform.rotation = cam.transform.rotation;
                _label.transform.localPosition = new Vector3(0f, 0.90f + Mathf.Sin(_age * 3.5f) * 0.08f, 0f);
            }

            var player = PlayerFPSController.Instance;
            if (player != null)
            {
                Vector3 delta = player.transform.position - transform.position;
                delta.y = 0f;
                bool insideNow = delta.sqrMagnitude <= _radius * _radius;

                if (insideNow && !_playerInside)
                {
                    AcquireSlow(player);
                    _playerInside = true;
                }
                else if (!insideNow && _playerInside)
                {
                    ReleaseSlowIfHeld();
                }

                if (_playerInside)
                {
                    // Drain a touch of stamina while stuck in the urgent daily
                    player.Stamina = Mathf.Max(0f, player.Stamina - 14f * dt);
                }
            }
        }

        private void OnDisable() => ReleaseSlowIfHeld();

        private void OnDestroy()
        {
            foreach (var material in new[] { _rimMaterial, _floorMaterial, _plateMaterial })
            {
                if (!material) continue;
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
        }

        private static void AcquireSlow(PlayerFPSController player)
        {
            if (player == null) return;
            if (_activeSlowRefCount == 0)
            {
                _savedWalkSpeed = player.WalkSpeed;
                _savedSprintSpeed = player.SprintSpeed;
                _savedCrouchSpeed = player.CrouchSpeed;
                player.WalkSpeed = _savedWalkSpeed * 0.60f;
                player.SprintSpeed = _savedSprintSpeed * 0.60f;
                player.CrouchSpeed = _savedCrouchSpeed * 0.60f;
            }
            _activeSlowRefCount++;
        }

        private void ReleaseSlowIfHeld()
        {
            if (!_playerInside) return;
            _playerInside = false;
            _activeSlowRefCount = Mathf.Max(0, _activeSlowRefCount - 1);
            if (_activeSlowRefCount == 0 && PlayerFPSController.Instance != null && _savedWalkSpeed > 0.1f)
            {
                PlayerFPSController.Instance.WalkSpeed = _savedWalkSpeed;
                PlayerFPSController.Instance.SprintSpeed = _savedSprintSpeed;
                PlayerFPSController.Instance.CrouchSpeed = _savedCrouchSpeed;
            }
        }
    }

    /// <summary>
    /// CryptoBro «Памп и Дамп» spinning golden decoy coin spark that briefly dazzles nearby players.
    /// </summary>
    public sealed class CryptoCoinDecoy : MonoBehaviour
    {
        private float _age;
        private bool _dazzled;
        private Light _coinLight;
        private const float Lifetime = 2.2f;

        public static void Spawn(Vector3 worldPos)
        {
            var go = new GameObject("CryptoCoinDecoy");
            go.transform.position = worldPos;
            var decoy = go.AddComponent<CryptoCoinDecoy>();
            decoy.BuildVisual();
        }

        private void BuildVisual()
        {
            var coin = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            coin.name = "CoinDisc";
            coin.transform.SetParent(transform, false);
            coin.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            coin.transform.localScale = new Vector3(0.42f, 0.035f, 0.42f);
            Destroy(coin.GetComponent<Collider>());
            coin.GetComponent<Renderer>().sharedMaterial = RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(255, 206, 64, 255), 0.92f, 0.90f, new Color(2.6f, 1.85f, 0.32f));

            var lightGo = new GameObject("CoinFlashLight");
            lightGo.transform.SetParent(transform, false);
            _coinLight = lightGo.AddComponent<Light>();
            _coinLight.type = LightType.Point;
            _coinLight.color = new Color(1f, 0.84f, 0.28f);
            _coinLight.range = 4.5f;
            _coinLight.intensity = 3.2f;
            _coinLight.shadows = LightShadows.None;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;
            transform.Rotate(Vector3.up, 420f * dt, Space.World);
            transform.position += Vector3.up * (Mathf.Sin(_age * 6f) * 0.22f * dt);

            if (_coinLight != null)
            {
                _coinLight.intensity = Mathf.Lerp(3.6f, 0f, Mathf.Clamp01(_age / Lifetime));
            }

            if (!_dazzled && _age >= 0.25f)
            {
                var player = PlayerFPSController.Instance;
                if (player != null && Vector3.Distance(player.transform.position + Vector3.up, transform.position) < 3.4f)
                {
                    _dazzled = true;
                    player.AddCameraShake(0.24f);
                    player.AddFovKick(4.2f);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position, Vector3.up, 18, new Color(1f, 0.88f, 0.34f));
                    StudioAudioSystem.Instance?.PlaySfxAtPoint("shiny_sparkle", transform.position, 0.85f, 1.45f);
                }
            }

            if (_age >= Lifetime)
            {
                CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position, Vector3.up, 10, new Color(1f, 0.80f, 0.22f));
                Destroy(gameObject);
            }
        }
    }
}
