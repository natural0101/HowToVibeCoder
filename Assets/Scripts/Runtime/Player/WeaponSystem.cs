using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Floor4;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Player
{
    /// <summary>
    /// Full Floor 1 first-person weapon & hands system:
    /// BareHands + all 5 real 3D .glb weapons (CaptureNet, Belt, SolderingIron, MicroUzi, SawedOff),
    /// calibrated hand-to-grip alignment matching fps_grips.json, restrained solder-tip smoke,
    /// continuous thermal contact, URP HDR muzzle flashes, shotgun shockwave, belt sparks,
    /// live GameAppearance skin & blazer sleeve tinting, WeaponSkin swaps, recoil, tracers & shell casings.
    /// </summary>
    public sealed class WeaponSystem : MonoBehaviour
    {
        public static WeaponSystem Instance { get; private set; }

        [Header("References")]
        public PlayerFPSController Player;
        public Transform ViewmodelAnchor;

        [Header("Live Ammo & State")]
        public WeaponType EquippedWeapon = WeaponType.Belt;
        public int SelectedHotbarSlot = 1; // 0..4 corresponding to keys 1..5 (-1 when BareHands via key 0)
        public int UziAmmo = 30;
        public int SawedOffAmmo = 2;
        public float SolderingHeat = 0f;
        public bool IsReloading { get; private set; }
        public float HitmarkerAlpha { get; private set; }
        public bool LastHitWasCrit { get; private set; }
        public WeaponType SavedEquippedWeapon => _wasCarrying ? _weaponBeforeCarry : EquippedWeapon;

        private readonly Dictionary<WeaponType, GameObject> _viewmodels = new Dictionary<WeaponType, GameObject>();
        private readonly HashSet<Material> _viewmodelMaterials = new HashSet<Material>();
        private readonly Dictionary<WeaponType, bool> _slotUsesGlbHands = new Dictionary<WeaponType, bool>();
        private static readonly Vector3 NetPalm = new Vector3(.18f, -.15f, .62f);
        // The GLB is a closed cylindrical hand. Its local +Z is the shaft axis.
        // Each grip binds a point on the handle to that same axis throughout the
        // stroke. Only the hoop's roll relative to the fist differs by grip.
        private readonly struct NetGrip
        {
            public readonly Vector3 Palm, Angles, Handle;
            public readonly Quaternion Mount;
            public NetGrip(Vector3 palm, Vector3 angles, float hoopRoll, float slide)
            {
                Palm = palm;
                Angles = angles;
                Mount = Quaternion.AngleAxis(hoopRoll - angles.z, Vector3.forward)
                      * Quaternion.AngleAxis(44f, Vector3.right);
                Handle = new Vector3(.015f, -.01641f, .00543f)
                       - Quaternion.Inverse(Mount) * Vector3.forward * slide;
            }
        }

        private static readonly NetGrip[] NetGrips =
        {
            // Upright, low scoop, choked up under the hoop, outboard carry.
            // Individual rolls keep the sleeve below and outside the hand.
            new(new Vector3(.310f, -.082f, .602f), new Vector3(-49f, 24f, 16f), 21f, .021f),
            new(new Vector3(.363f, -.104f, .618f), new Vector3(-29f, 17f, -10f), -3f, .024f),
            new(new Vector3(.272f, -.086f, .585f), new Vector3(-64f, 5f, 38f), 46f, .006f),
            new(new Vector3(.300f, -.058f, .635f), new Vector3(-52f, 44f, -12f), -18f, .016f)
        };

        private const string NetGripPreference = "HTVC_NetGrip";
        private static int _netGripIndex = -1;
        internal static int NetGripNumber
        {
            get
            {
                if (_netGripIndex < 0)
                    _netGripIndex = Mathf.Clamp(GameProfile.GetInt(NetGripPreference, 1), 1, NetGrips.Length) - 1;
                return _netGripIndex + 1;
            }
            set
            {
                if (value < 1 || value > NetGrips.Length) return;
                _netGripIndex = value - 1;
                GameProfile.SetInt(NetGripPreference, value);
                GameProfile.Save();
            }
        }
        private Transform _netHands, _netBody, _netFreeHand;
        private float _netAside;
        private float _beltRaiseUntil;
        private float _beltEase = 1f;
        internal bool BeltAtRest => _beltEase >= .95f;
        private Transform _solderTipAnchor;
        private SolderContactVFX _solderSmoke;
        private Component _solderContactTarget;
        private bool _solderHitConfirmed;
        private bool _ballLightningEquipped;
        private const float BallLightningHeatLimit = 55f;
        private float _solderContactSeconds;
        private float _solderEnvironmentSeconds;
        private bool _solderEnvironmentActivated;
        private float _solderNextFireEvent;
        public const float SolderContactDps = 52f / .46f;
        public const float SolderContactReach = 1.15f;
        public bool SolderHeating { get; private set; }
        public bool SolderContactActive { get; private set; }
        public float SolderEffectiveReach { get; private set; }
        public int SolderDamageApplications { get; private set; }
        public float SolderAppliedDamage { get; private set; }
        public Transform SolderTipAnchor => _solderTipAnchor;
        public bool ReviewHoldPrimaryFire { get; set; }
        private FirstPersonViewmodelCamera _viewmodelPresentation;

        private float _attackCooldown;
        private float _bolasRewindRemaining;
        private float EquippedCooldown => EquippedWeapon == WeaponType.CaptureNet
            ? Mathf.Max(_attackCooldown, _bolasRewindRemaining) : _attackCooldown;
        private float _reloadTimer;
        private float _reloadDuration;
        private float _hitmarkerHold;
        private float _hitmarkerFadeRate;
        private Transform _beltWeaponTransform;
        private Quaternion _beltWeaponRestRot = Quaternion.identity;
        private Vector3 _beltWeaponRestScale = Vector3.one;
        private const float BeltContactRemaining = .60f;
        private const float PunchContactRemaining = .78f;
        private bool _meleeContactPending;
        private float _swingAnimT;
        private const float DrawDuration = .16f;
        private const float DrawTuckEnd = .28f;
        private WeaponType _visibleWeapon = WeaponType.Belt;
        private float _drawAnimT;
        private Vector3 _drawStartOffset;
        private Quaternion _drawStartRotation = Quaternion.identity;
        private enum ContactSpark { None, Weakpoint, Armor, ReceiverShield }
        private (ContactSpark spark, Vector3 point, Vector3 normal, Vector3 direction) _pendingImpact;
        private float _walkBobPhase;
        private float _walkBobWeight;
        private Vector2 _mouseLag;
        private float _parryWindowTimer;
        private bool _punchLeftNext;
        private bool _wasCarrying;
        private WeaponType _weaponBeforeCarry = WeaponType.Belt;
        private WeaponType _lastNonBareWeapon = WeaponType.Belt;
        private bool _lastEquippedWasPlunger;
        private readonly Vector3 _fallbackAnchorRestPos = new Vector3(0.24f, -0.24f, 0.48f);
        private bool _firstShotAfterSwapPending;
        private float _lastFreshnessTouchTime = -10f;
        private readonly Dictionary<WeaponType, (GameObject model, Material material)> _visualTierAccents =
            new Dictionary<WeaponType, (GameObject, Material)>();

        public event Action<WeaponType> OnWeaponEquipped;
        public event Action<WeaponType, Vector3, Vector3> OnWeaponFired;

        public int UziMaxAmmo
        {
            get
            {
                int baseCap = GameStateManager.Instance != null && GameStateManager.Instance.HasUpgrade(Sidegrade.Drum) ? 50 : 30;
                var stats = GetWeaponStats(WeaponType.MicroUzi);
                return Mathf.Max(10, Mathf.RoundToInt(baseCap * Mathf.Max(0.5f, stats.MagazineMultiplier)));
            }
        }
        public const int SawedOffMaxAmmo = 2;

        private AggregatedWeaponStats GetWeaponStats(WeaponType weapon)
        {
            var prog = WeaponProgressionState.EnsureInstance();
            var gsm = GameStateManager.Instance;
            bool highStyle = gsm != null && (gsm.StyleRank == "S" || gsm.StyleRank == "S+");
            bool hasAlly = (LanCoopSession.Instance != null && LanCoopSession.Instance.ConnectedPlayerCount > 1);
            return prog.GetAggregatedWeaponStats(weapon, hasAlly, highStyle);
        }

        private float ConsumeFirstShotSwapMultiplier(in AggregatedWeaponStats stats)
        {
            if (_firstShotAfterSwapPending && stats.FirstShotSwapBonusReady)
            {
                _firstShotAfterSwapPending = false;
                return 1.25f;
            }
            _firstShotAfterSwapPending = false;
            return 1f;
        }

        private void TouchCombatFreshness(GameStateManager gsm, DamageKind kind, bool force = false)
        {
            if (gsm == null) return;
            gsm.NotifyPlayerActivity();
            if (force || Time.time - _lastFreshnessTouchTime >= 2.2f)
            {
                _lastFreshnessTouchTime = Time.time;
                gsm.RegisterFinish(kind, gsm.FreeWifiBaitActive);
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            if (Player == null) Player = GetComponent<PlayerFPSController>();
            EnsureViewmodelAnchor();
            ViewmodelAnchor.gameObject.SetActive(false);
            BuildAllViewmodels();
            EnsureViewmodelPresentation();
            GameAppearance.OnAppearanceChanged += HandleAppearanceChanged;
        }

        private void OnDisable()
        {
            CancelActiveContact();
        }

        private void OnDestroy()
        {
            ReviewHoldPrimaryFire = false;
            StopSolderContact();
            if (Instance == this) Instance = null;
            foreach (var material in _viewmodelMaterials) DestroyRuntimeMaterial(material);
            foreach (var accent in _visualTierAccents.Values) DestroyRuntimeMaterial(accent.material);
            GameAppearance.OnAppearanceChanged -= HandleAppearanceChanged;
            var gsm = GameStateManager.Instance;
            if (gsm != null)
            {
                gsm.OnScreenChanged -= SetScreenVisibility;
                gsm.OnWeaponUnlocked -= HandleWeaponUnlocked;
                gsm.OnEconomyChanged -= RefreshEquippedSkin;
            }
            var prog = WeaponProgressionState.Instance;
            if (prog != null)
            {
                prog.OnProgressionChanged -= RefreshEquippedSkin;
            }
        }

        private static void DestroyRuntimeMaterial(Material material)
        {
            if (!material) return;
            if (Application.isPlaying) Destroy(material);
            else DestroyImmediate(material);
        }

        private void Start()
        {
            EnsureViewmodelPresentation();
            var gsm = GameStateManager.Instance;
            if (gsm != null)
            {
                gsm.OnScreenChanged += SetScreenVisibility;
                SetScreenVisibility(gsm.CurrentScreen);
                gsm.OnWeaponUnlocked += HandleWeaponUnlocked;
                gsm.OnEconomyChanged += RefreshEquippedSkin;
            }
            var prog = WeaponProgressionState.EnsureInstance();
            prog.OnProgressionChanged += RefreshEquippedSkin;
            SynergyReactions.EnsureInstance();
            // The lift can hold this component disabled until after the saved weapon is restored.
            Equip(EquippedWeapon);
            HandleAppearanceChanged(GameAppearance.Current);
        }

        private void SetScreenVisibility(GameScreen screen)
        {
            if (screen != GameScreen.Playing)
            {
                CancelActiveContact();
            }
            if (screen == GameScreen.Playing) UpdateViewmodelPose(0f);
            ViewmodelAnchor.gameObject.SetActive(screen == GameScreen.Playing);
        }

        private void EnsureViewmodelPresentation()
        {
            if (!Player || !Player.PlayerCamera || !ViewmodelAnchor) return;
            if (!_viewmodelPresentation) _viewmodelPresentation = gameObject.AddComponent<FirstPersonViewmodelCamera>();
            _viewmodelPresentation.Initialize(Player.PlayerCamera, ViewmodelAnchor, transform);
        }

        private void EnsureViewmodelAnchor()
        {
            if (ViewmodelAnchor != null) return;
            Transform parent = Player != null && Player.PlayerCamera != null
                ? Player.PlayerCamera.transform
                : transform;

            var anchorGo = new GameObject("WeaponViewmodelAnchor");
            anchorGo.transform.SetParent(parent, false);
            anchorGo.transform.localPosition = Vector3.zero;
            anchorGo.transform.localRotation = Quaternion.identity;
            ViewmodelAnchor = anchorGo.transform;
        }

        private void BuildAllViewmodels()
        {
            BuildViewmodelSlot(WeaponType.BareHands, "fps_hands_bare", null, new Color(0.9f, 0.75f, 0.65f));
            BuildViewmodelSlot(WeaponType.CaptureNet, "fps_hands_net", "weapon_net_90s", new Color(0.32f, 0.68f, 0.82f));
            BuildViewmodelSlot(WeaponType.Belt, "fps_hands_belt", "weapon_belt_90s", new Color(0.45f, 0.24f, 0.12f));
            BuildViewmodelSlot(WeaponType.SolderingIron, "fps_hands_solder", "weapon_solder_90s", new Color(0.86f, 0.44f, 0.14f));
            BuildViewmodelSlot(WeaponType.MicroUzi, "fps_hands_uzi", "weapon_uzi_90s", new Color(0.18f, 0.20f, 0.24f));
            BuildViewmodelSlot(WeaponType.SawedOff, "fps_hands_shotgun", "weapon_shotgun_90s", new Color(0.36f, 0.22f, 0.14f));
        }

        private void BuildViewmodelSlot(WeaponType type, string handsGlb, string weaponGlb, Color accentColor)
        {
            var slot = new GameObject($"VM_{type}");
            slot.transform.SetParent(ViewmodelAnchor, false);

            GameObject handsObj = RuntimeModelLoader.TryInstantiateModel("Weapons", handsGlb, slot.transform);
            GameObject weaponObj = !string.IsNullOrEmpty(weaponGlb)
                ? RuntimeModelLoader.TryInstantiateModel("Weapons", weaponGlb, slot.transform)
                : null;

            bool hasGlbHands = handsObj != null;
            _slotUsesGlbHands[type] = hasGlbHands;
            if (hasGlbHands)
            {
                var skinShader = Resources.Load<Shader>("FpsSkin");
                foreach (var renderer in handsObj.GetComponentsInChildren<Renderer>(true))
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                    {
                        var source = materials[i];
                        if (source == null || !(source.name.Contains("skin") || source.name.Contains("nail"))) continue;
                        var skin = new Material(skinShader) { name = source.name };
                        if (source.HasProperty("baseColorTexture"))
                            skin.SetTexture("baseColorTexture", source.GetTexture("baseColorTexture"));
                        materials[i] = skin;
                        _viewmodelMaterials.Add(skin);
                    }
                    renderer.sharedMaterials = materials;
                }
            }
            if (type == WeaponType.MicroUzi && hasGlbHands)
            {
                foreach (Transform part in handsObj.GetComponentsInChildren<Transform>(true))
                    if (part.name == "Left") part.gameObject.SetActive(false);
            }

            if (weaponObj != null && (!hasGlbHands || type != WeaponType.CaptureNet))
            {
                // Calibrate weapon local transform to sit accurately inside the fps_hands_* grip (baked GLB palm space, Unity +X right)
                ApplyCalibratedWeaponTransform(weaponObj.transform, type, hasGlbHands);
            }

            if (hasGlbHands && type == WeaponType.CaptureNet)
            {
                _netHands = handsObj.transform;
                _netBody = weaponObj ? weaponObj.transform : null;
                _netFreeHand = handsObj.transform.Find("Left");
                PoseCaptureNet(0f, 0f);
            }
            else if (hasGlbHands && type == WeaponType.MicroUzi)
            {
                var grip = new Vector3(.180f, -.177f, .659f);
                slot.transform.localRotation = Quaternion.Euler(-5f, -27f, -6f);
                slot.transform.localPosition = grip - slot.transform.localRotation * grip + new Vector3(.10f, .025f, 0f);
            }
            else if (hasGlbHands && type == WeaponType.SawedOff)
                slot.transform.localPosition += Vector3.right * .19f;

            if (type == WeaponType.Belt && hasGlbHands)
            {
                // Natural low-ready 90s grip cleanly framed in the bottom-right corner — NO twisted -67.6 deg wrist or stretched arm!
                var grip = new Vector3(.18f, -.15f, .62f);
                slot.transform.localRotation = Quaternion.Euler(-24f, 16f, -9f);
                slot.transform.localPosition = new Vector3(.27f, -.045f, .585f) - slot.transform.localRotation * grip;
                if (weaponObj != null)
                {
                    _beltWeaponTransform = weaponObj.transform;
                    _beltWeaponRestRot = weaponObj.transform.localRotation;
                    _beltWeaponRestScale = weaponObj.transform.localScale;
                }
            }

            if (handsObj == null && weaponObj == null)
            {
                BuildFallbackViewmodelGeometry(slot.transform, type, accentColor);
            }

            // Keep the physical chisel anchor; smoke originates here, never from the hand or camera.
            if (type == WeaponType.SolderingIron)
            {
                Transform tipParent = weaponObj != null ? weaponObj.transform : slot.transform;
                var tipGo = new GameObject("SolderTipAnchor");
                tipGo.transform.SetParent(tipParent, false);
                tipGo.transform.localPosition = weaponObj != null ? new Vector3(0f, 0.001f, 0.238f) : new Vector3(0.02f, -0.02f, 0.44f);
                _solderTipAnchor = tipGo.transform;

                var copper = RuntimeModelLoader.CreateUrpLitMaterial(new Color(0.85f, 0.17f, 0.045f),
                    0.42f, 0.37f, new Color(3f, 0.11f, 0.012f));
                _viewmodelMaterials.Add(copper);
                if (weaponObj != null)
                {
                    // Heat only the chisel and solder bead; leave the handle and shaft intact.
                    foreach (var renderer in weaponObj.GetComponentsInChildren<MeshRenderer>())
                    {
                        var materials = renderer.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++)
                            if (materials[i] != null && (materials[i].name == "Forged copper" || materials[i].name == "POS-61"))
                                materials[i] = copper;
                        renderer.sharedMaterials = materials;
                    }
                }
                else
                {
                    var tip = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    tip.transform.SetParent(_solderTipAnchor, false);
                    tip.transform.localScale = Vector3.one * 0.016f;
                    tip.GetComponent<Renderer>().sharedMaterial = copper;
                }

                _solderSmoke = tipGo.AddComponent<SolderContactVFX>();
            }

            // Disable colliders on viewmodels so they never block player raycasts
            foreach (var col in slot.GetComponentsInChildren<Collider>(true))
            {
                Destroy(col);
            }

            slot.SetActive(false);
            _viewmodels[type] = slot;
        }

        private static void ApplyCalibratedWeaponTransform(Transform t, WeaponType type, bool hasGlbHands)
        {
            if (!hasGlbHands)
            {
                t.localPosition = new Vector3(0.02f, -0.02f, 0.18f);
                t.localRotation = (type == WeaponType.MicroUzi || type == WeaponType.SawedOff)
                    ? Quaternion.Euler(0f, 180f, 0f)
                    : Quaternion.identity;
                t.localScale = Vector3.one;
                return;
            }

            // Put the measured point on the stock/strap/handle into the palm,
            // not the model origin (which is different for every imported mesh).
            Vector3 palm, handle;
            Vector3 angles;
            float scale;
            switch (type)
            {
                case WeaponType.Belt:
                    palm = new Vector3(.18f, -.15f, .62f);
                    handle = Vector3.zero;
                    angles = Vector3.zero;
                    scale = 1f;
                    break;
                case WeaponType.SolderingIron:
                    palm = new Vector3(0.188f, -0.068f, 0.532f);
                    handle = new Vector3(0f, 0f, -0.006f);
                    angles = new Vector3(-15f, -24f, 0f);
                    scale = 1.18f;
                    break;
                case WeaponType.MicroUzi:
                    palm = new Vector3(0.180f, -0.177f, 0.659f);
                    handle = new Vector3(0f, -0.077f, 0.021f);
                    angles = new Vector3(0f, 180f, 0f);
                    scale = .84f;
                    break;
                case WeaponType.SawedOff:
                    palm = new Vector3(0.188f, -0.161f, 0.609f);
                    handle = new Vector3(0f, -0.068f, 0.061f);
                    angles = new Vector3(0f, 166f, 0f);
                    scale = 1f;
                    break;
                default:
                    return;
            }
            t.localRotation = Quaternion.Euler(angles);
            t.localScale = Vector3.one * scale;
            t.localPosition = palm - t.localRotation * (handle * scale);
        }

        private void BuildFallbackViewmodelGeometry(Transform parent, WeaponType type, Color accent)
        {
            var sleeve = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sleeve.name = "BlazerSleeve";
            sleeve.transform.SetParent(parent, false);
            sleeve.transform.localPosition = new Vector3(0.06f, -0.14f, -0.20f);
            sleeve.transform.localScale = new Vector3(0.11f, 0.11f, 0.34f);
            var sleeveMaterial = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.OutfitColor, 0.08f, 0.32f);
            sleeveMaterial.name = "blazer_sleeve_mat";
            _viewmodelMaterials.Add(sleeveMaterial);
            sleeve.GetComponent<Renderer>().sharedMaterial = sleeveMaterial;

            var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.name = "FpsHand";
            hand.transform.SetParent(parent, false);
            hand.transform.localPosition = new Vector3(0.04f, -0.10f, 0.02f);
            hand.transform.localScale = new Vector3(0.08f, 0.07f, 0.11f);
            var handMaterial = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.SkinColor, 0.02f, 0.25f);
            handMaterial.name = "fps_hand_skin_mat";
            _viewmodelMaterials.Add(handMaterial);
            hand.GetComponent<Renderer>().sharedMaterial = handMaterial;

            if (type == WeaponType.BareHands) return;

            var body = GameObject.CreatePrimitive(type == WeaponType.SolderingIron || type == WeaponType.CaptureNet ? PrimitiveType.Cylinder : PrimitiveType.Cube);
            body.name = "WeaponBody";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = new Vector3(0.02f, -0.02f, 0.26f);
            body.transform.localRotation = type == WeaponType.SolderingIron || type == WeaponType.CaptureNet
                ? Quaternion.Euler(84f, 0f, 0f)
                : Quaternion.identity;
            body.transform.localScale = type switch
            {
                WeaponType.CaptureNet => new Vector3(0.03f, 0.36f, 0.03f),
                WeaponType.Belt => new Vector3(0.04f, 0.09f, 0.42f),
                WeaponType.SolderingIron => new Vector3(0.032f, 0.26f, 0.032f),
                WeaponType.MicroUzi => new Vector3(0.065f, 0.12f, 0.28f),
                WeaponType.SawedOff => new Vector3(0.08f, 0.09f, 0.46f),
                _ => Vector3.one * 0.1f
            };
            Color? em = type == WeaponType.SolderingIron ? new Color(3.2f, 0.85f, 0.12f) : (Color?)null;
            var mat = RuntimeModelLoader.CreateUrpLitMaterial(accent, 0.55f, 0.65f, em);
            mat.name = "weapon_finish_mat";
            _viewmodelMaterials.Add(mat);
            body.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private void HandleWeaponUnlocked(WeaponType wt)
        {
            Equip(wt);
        }

        private void HandleAppearanceChanged(GameAppearance appearance)
        {
            foreach (var kv in _viewmodels)
            {
                if (kv.Value != null) appearance.ApplyMaterialsToFpsHands(kv.Value);
            }
        }

        public void Equip(WeaponType weapon) => ApplyEquippedWeapon(weapon, holsterFirst: false);

        public void SyncPlungerVisibility() => ShowEquippedViewmodel();

        public void CancelActiveContactPublic() => CancelActiveContact();

        public void RegisterHitFeedbackPublic(bool crit) => RegisterHitFeedback(crit);

        private void ApplyEquippedWeapon(WeaponType weapon, bool holsterFirst)
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && !gsm.HasWeapon(weapon) && weapon != WeaponType.BareHands) return;

            if (HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped)
            {
                _lastEquippedWasPlunger = true;
                HowToVibeCoder.Floor2.Floor2PlungerPickup.SetPlungerEquipped(false);
                holsterFirst = false;
            }
            else if (EquippedWeapon != weapon)
            {
                _lastEquippedWasPlunger = false;
            }

            bool changed = EquippedWeapon != weapon;
            if (changed)
            {
                CancelActiveContact();
                if (ViewmodelAnchor != null)
                {
                    _drawStartOffset = ViewmodelAnchor.localPosition - ViewmodelRestPosition(_visibleWeapon);
                    _drawStartRotation = ViewmodelAnchor.localRotation;
                }
            }
            if (EquippedWeapon != WeaponType.BareHands && changed)
            {
                _lastNonBareWeapon = EquippedWeapon;
            }

            EquippedWeapon = weapon;
            if (weapon != WeaponType.BareHands)
            {
                SelectedHotbarSlot = Mathf.Clamp((int)weapon - 1, 0, 4);
            }
            if (changed)
            {
                _drawAnimT = holsterFirst ? 1f : 1f - DrawTuckEnd;
                _swingAnimT = 0f;
                _ballLightningEquipped = false;
                _firstShotAfterSwapPending = weapon != WeaponType.BareHands;
                IsReloading = false;
                _reloadTimer = 0f;
            }

            if (!holsterFirst) ShowEquippedViewmodel();
            RefreshEquippedSkin();
            OnWeaponEquipped?.Invoke(weapon);
        }

        private void ShowEquippedViewmodel()
        {
            _visibleWeapon = EquippedWeapon;
            bool hideForPlunger = HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped;
            foreach (var kv in _viewmodels)
            {
                if (kv.Value != null) kv.Value.SetActive(!hideForPlunger && kv.Key == _visibleWeapon);
            }
        }

        public void RestoreWeaponAfterCarry()
        {
            if (!_wasCarrying) return;
            _wasCarrying = false;
            var gsm = GameStateManager.Instance;
            WeaponType restore = (_weaponBeforeCarry == WeaponType.BareHands || (gsm != null && gsm.HasWeapon(_weaponBeforeCarry)))
                ? _weaponBeforeCarry
                : WeaponType.Belt;
            Equip(restore);
        }

        public void RestoreSavedWeapon(WeaponType weapon, int uziAmmo, int shotgunAmmo, float heat)
        {
            if (weapon == WeaponType.BareHands) SelectedHotbarSlot = -1;
            Equip(weapon);
            UziAmmo = Mathf.Clamp(uziAmmo, 0, UziMaxAmmo);
            SawedOffAmmo = Mathf.Clamp(shotgunAmmo, 0, SawedOffMaxAmmo);
            SolderingHeat = Mathf.Clamp(heat, 0f, 100f);
            _wasCarrying = false;
            _weaponBeforeCarry = weapon;
            ResetTransientState();
        }

        internal void ResetTransientState()
        {
            CancelActiveContact();
            _swingAnimT = _attackCooldown = 0f;
            _bolasRewindRemaining = 0f;
            _firstShotAfterSwapPending = false;
            IsReloading = false;
            _reloadTimer = 0f;
            HitmarkerAlpha = 0f;
            _hitmarkerHold = 0f;
            LastHitWasCrit = false;

            _drawAnimT = 0f;
            _walkBobWeight = _walkBobPhase = 0f;
            _mouseLag = Vector2.zero;
            UpdateViewmodelPose(0f);
            if (_viewmodelPresentation) _viewmodelPresentation.ResetForRelocation();
        }

        private void RefreshEquippedSkin()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !_viewmodels.TryGetValue(EquippedWeapon, out var root) || root == null) return;
            int skinId = gsm.EquippedWeaponSkins[(int)EquippedWeapon];
            var belt = EquippedWeapon == WeaponType.Belt ? root.transform.Find("weapon_belt_90s") : null;
            var net = EquippedWeapon == WeaponType.CaptureNet ? root.transform.Find("weapon_net_90s") : null;

            var prog = WeaponProgressionState.Instance;
            int weaponLevel = prog != null && EquippedWeapon != WeaponType.BareHands ? prog.GetWeaponLevel(EquippedWeapon) : 1;
            WeaponVisualTier visualTier = OverclockCatalog.GetVisualTierForLevel(weaponLevel);
            WeaponVisualStageDef stageDef = OverclockCatalog.GetVisualStageDef(weaponLevel);

            ApplyVisualTierAccentObject(EquippedWeapon, root.transform, visualTier, stageDef);

            if (skinId < 0 || skinId >= GameStateManager.WeaponSkinSwatches.Length) return;
            bool applyTierMaterial = EquippedWeapon != WeaponType.BareHands && visualTier != WeaponVisualTier.Tier1_Junk90s;
            if (skinId == 0 && !belt && !applyTierMaterial) return;

            Color tint = GameStateManager.WeaponSkinSwatches[skinId];
            Color stageAccent = stageDef != null ? (Color)stageDef.AccentColor : Color.white;
            float emissionIntensity = stageDef != null ? stageDef.EmissionIntensity : 0f;
            float metallicHint = stageDef != null ? stageDef.MetallicHint : 0.25f;

            foreach (var r in (belt ? belt : net ? net : root.transform).GetComponentsInChildren<Renderer>(true))
            {
                if (r.gameObject.name == "VisualTierAccent") continue;
                var materials = r.sharedMaterials;
                bool replaced = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    var m = materials[i];
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("skin") || n.Contains("hand") || n.Contains("blazer") || n.Contains("sleeve")) continue;
                    if (!_viewmodelMaterials.Contains(m))
                    {
                        m = new Material(m) { name = m.name };
                        materials[i] = m;
                        _viewmodelMaterials.Add(m);
                        replaced = true;
                    }
                    Color finalTint = tint;
                    if (skinId == 0)
                    {
                        if (belt)
                            finalTint = n.Contains("leather") ? new Color(2.7f, 2.35f, 1.95f, 1f) : Color.white;
                        else if (applyTierMaterial)
                            finalTint = Color.Lerp(Color.white, stageAccent, visualTier == WeaponVisualTier.Tier3_GoldNeonExec ? 0.55f : 0.28f);
                    }
                    else if (applyTierMaterial)
                    {
                        finalTint = Color.Lerp(tint, stageAccent, 0.22f);
                    }

                    if (m.HasProperty("baseColorFactor")) m.SetVector("baseColorFactor", finalTint);
                    if (m.HasProperty("diffuseFactor")) m.SetVector("diffuseFactor", finalTint);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", finalTint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", finalTint);
                    if (applyTierMaterial && m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallicHint);
                    if (applyTierMaterial && m.HasProperty("_EmissionColor"))
                    {
                        m.EnableKeyword("_EMISSION");
                        m.SetColor("_EmissionColor", stageAccent * (emissionIntensity * 0.25f));
                    }
                }
                if (replaced) r.sharedMaterials = materials;
            }
        }

        private void ApplyVisualTierAccentObject(WeaponType weapon, Transform slotRoot, WeaponVisualTier tier, WeaponVisualStageDef stageDef)
        {
            // The net already has a tier-tinted ferrule; a generic accent here
            // would sit inside the palm and poke through the knuckles.
            if (weapon == WeaponType.BareHands || weapon == WeaponType.CaptureNet || slotRoot == null) return;
            if (_visualTierAccents.TryGetValue(weapon, out var existing))
            {
                DestroyRuntimeMaterial(existing.material);
                if (existing.model) Destroy(existing.model);
                _visualTierAccents.Remove(weapon);
            }
            if (tier == WeaponVisualTier.Tier1_Junk90s || stageDef == null) return;

            var accent = GameObject.CreatePrimitive(tier == WeaponVisualTier.Tier2_BlueTapePentium
                ? PrimitiveType.Cylinder
                : PrimitiveType.Cube);
            accent.name = "VisualTierAccent";
            var col = accent.GetComponent<Collider>();
            if (col != null) Destroy(col);
            accent.transform.SetParent(slotRoot, false);
            accent.transform.localPosition = new Vector3(0.18f, -0.14f, 0.62f);
            accent.transform.localRotation = tier == WeaponVisualTier.Tier2_BlueTapePentium
                ? Quaternion.Euler(90f, 0f, 0f)
                : Quaternion.Euler(12f, 24f, 15f);
            accent.transform.localScale = tier == WeaponVisualTier.Tier2_BlueTapePentium
                ? new Vector3(0.032f, 0.018f, 0.032f)
                : new Vector3(0.028f, 0.014f, 0.052f);

            Color accentCol = stageDef.AccentColor;
            var mat = RuntimeModelLoader.CreateUrpLitMaterial(
                accentCol,
                stageDef.MetallicHint,
                0.75f,
                accentCol * stageDef.EmissionIntensity);
            accent.GetComponent<Renderer>().sharedMaterial = mat;
            _visualTierAccents[weapon] = (accent, mat);
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing)
            { StopSolderContact(); return; }

            float dt = Time.deltaTime;
            _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);
            _bolasRewindRemaining = Mathf.Max(0f, _bolasRewindRemaining - dt);
            _parryWindowTimer = Mathf.Max(0f, _parryWindowTimer - dt);
            float fadeTime = Mathf.Max(0f, dt - _hitmarkerHold);
            _hitmarkerHold = Mathf.Max(0f, _hitmarkerHold - dt);
            HitmarkerAlpha = Mathf.MoveTowards(HitmarkerAlpha, 0f, fadeTime * _hitmarkerFadeRate);
            // Advance the previous attack before input: even a long frame presents a new shot at full kick.
            float swingDuration = EquippedWeapon switch
            {
                WeaponType.CaptureNet => 0.30f,
                WeaponType.MicroUzi => 0.08f,
                WeaponType.SawedOff => 0.24f,
                _ => 1f / 4.6f
            };
            _swingAnimT = Mathf.MoveTowards(_swingAnimT, 0f, dt / swingDuration);
            SolderingHeat = Mathf.Max(0f, SolderingHeat - dt * (gsm.HasUpgrade(Sidegrade.Tape) ? 26f : 16f));

            if (IsReloading)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f)
                {
                    FinishReload();
                }
            }

            if (!DeveloperConsoleController.IsOpen && !HowToVibeCoder.Floor2.VibeCodePromptSystem.IsModalOpen)
            {
                HandleWeaponSwitching(gsm);
                HandleCombatInput(gsm);
            }
            else CancelActiveContact();
            UpdateViewmodelPose(dt);
        }

        private void HandleWeaponSwitching(GameStateManager gsm)
        {
            bool carryingBareForced = (gsm.CarriedCoder != null && !gsm.HasUpgrade(Sidegrade.CarryHarness))
                || (Player != null && (Player.IsDowned || Player.CarriedPartner != null));
            if (carryingBareForced)
            {
                if (HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped)
                    HowToVibeCoder.Floor2.Floor2PlungerPickup.SetPlungerEquipped(false);
                if (!_wasCarrying)
                {
                    _wasCarrying = true;
                    _meleeContactPending = false;
                    _weaponBeforeCarry = EquippedWeapon;
                }
                if (EquippedWeapon != WeaponType.BareHands) Equip(WeaponType.BareHands);
                else if (_visibleWeapon != WeaponType.BareHands) ShowEquippedViewmodel();
                return;
            }
            else if (_wasCarrying)
            {
                RestoreWeaponAfterCarry();
            }

            if (GameInput.GetKeyDown(KeyCode.B)
                && HowToVibeCoder.Floor2.Floor2PlungerPickup.PlayerHasPlunger)
            {
                GameInput.ClearScrollWheel();
                bool nextEquip = !HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped;
                _lastEquippedWasPlunger = !nextEquip;
                HowToVibeCoder.Floor2.Floor2PlungerPickup.SetPlungerEquipped(nextEquip);
                return;
            }

            if (GameInput.GetKeyDown(KeyCode.Alpha1) || GameInput.GetKeyDown(KeyCode.Keypad1))
                TrySelectWeaponSlot(gsm, WeaponType.CaptureNet);
            else if (GameInput.GetKeyDown(KeyCode.Alpha2) || GameInput.GetKeyDown(KeyCode.Keypad2))
                TrySelectWeaponSlot(gsm, WeaponType.Belt);
            else if (GameInput.GetKeyDown(KeyCode.Alpha3) || GameInput.GetKeyDown(KeyCode.Keypad3))
                TrySelectWeaponSlot(gsm, WeaponType.SolderingIron);
            else if (GameInput.GetKeyDown(KeyCode.Alpha4) || GameInput.GetKeyDown(KeyCode.Keypad4))
                TrySelectWeaponSlot(gsm, WeaponType.MicroUzi);
            else if (GameInput.GetKeyDown(KeyCode.Alpha5) || GameInput.GetKeyDown(KeyCode.Keypad5))
                TrySelectWeaponSlot(gsm, WeaponType.SawedOff);
            else if (GameInput.GetKeyDown(KeyCode.Q) && HowToVibeCoder.Floor2.VibeCodePromptSystem.Instance == null)
                QuickToggleWeapon(gsm);

            float scroll = GameInput.MouseScrollY;
            if (Mathf.Abs(scroll) > 0.1f)
            {
                int dir = scroll > 0f ? 1 : -1;
                if (HowToVibeCoder.Floor2.Floor2PlungerPickup.PlayerHasPlunger)
                {
                    int cur = HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped
                        ? 5
                        : (SelectedHotbarSlot < 0 ? 0 : SelectedHotbarSlot);
                    int next = (cur + dir + 6) % 6;
                    if (next == 5)
                    {
                        HowToVibeCoder.Floor2.Floor2PlungerPickup.SetPlungerEquipped(true);
                    }
                    else
                    {
                        TrySelectWeaponSlot(gsm, (WeaponType)(next + 1));
                    }
                }
                else
                {
                    int slot = SelectedHotbarSlot < 0 ? 0 : SelectedHotbarSlot;
                    slot = (slot + dir + 5) % 5;
                    TrySelectWeaponSlot(gsm, (WeaponType)(slot + 1));
                }
            }
        }

        private void TrySelectWeaponSlot(GameStateManager gsm, WeaponType weapon)
        {
            int slotIdx = Mathf.Clamp((int)weapon - 1, 0, 4);
            SelectedHotbarSlot = slotIdx;

            if (weapon == WeaponType.BareHands || gsm.HasWeapon(weapon))
            {
                ApplyEquippedWeapon(weapon, holsterFirst: true);
                return;
            }

            // Empty inventory slot: switch cleanly to Bare Hands (fists ready!) with zero shop-price spam!
            ApplyEquippedWeapon(WeaponType.BareHands, holsterFirst: true);
        }

        private void QuickToggleWeapon(GameStateManager gsm)
        {
            if (HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped)
            {
                _lastEquippedWasPlunger = true;
                HowToVibeCoder.Floor2.Floor2PlungerPickup.SetPlungerEquipped(false);
                return;
            }
            if (_lastEquippedWasPlunger && HowToVibeCoder.Floor2.Floor2PlungerPickup.PlayerHasPlunger)
            {
                _lastEquippedWasPlunger = false;
                HowToVibeCoder.Floor2.Floor2PlungerPickup.SetPlungerEquipped(true);
                return;
            }
            int ownedNonBare = 0;
            WeaponType singleNonBare = WeaponType.Belt;
            for (int i = 1; i <= (int)WeaponType.SawedOff; i++)
            {
                WeaponType wt = (WeaponType)i;
                if (gsm.HasWeapon(wt))
                {
                    ownedNonBare++;
                    singleNonBare = wt;
                }
            }

            if (ownedNonBare <= 1)
            {
                ApplyEquippedWeapon(EquippedWeapon == WeaponType.BareHands ? singleNonBare : WeaponType.BareHands, holsterFirst: true);
                return;
            }

            if (_lastNonBareWeapon != EquippedWeapon &&
                _lastNonBareWeapon != WeaponType.BareHands &&
                gsm.HasWeapon(_lastNonBareWeapon))
            {
                ApplyEquippedWeapon(_lastNonBareWeapon, holsterFirst: true);
                return;
            }

            int start = EquippedWeapon == WeaponType.BareHands ? 0 : (int)EquippedWeapon;
            for (int step = 1; step <= 5; step++)
            {
                int idx = 1 + ((start - 1 + step + 5) % 5);
                WeaponType cand = (WeaponType)idx;
                if (cand != EquippedWeapon && gsm.HasWeapon(cand))
                {
                    ApplyEquippedWeapon(cand, holsterFirst: true);
                    return;
                }
            }
        }

        private void HandleCombatInput(GameStateManager gsm)
        {
            if (HowToVibeCoder.Floor2.Floor2PlungerPickup.IsPlungerEquipped)
            {
                CancelActiveContact();
                return;
            }
            if (Player == null || !Player.isActiveAndEnabled || Player.IsDowned || Player.Health <= 0f || Player.CarriedPartner != null)
            {
                CancelActiveContact();
                return;
            }

            // Crossing the contact pose commits exactly once, even if a long frame skips over it.
            if (_meleeContactPending && _swingAnimT <= MeleeContactRemaining(EquippedWeapon))
                ExecutePrimaryAttack(gsm);

            // A shot or parry wins over the cosmetic holster; never fire from the previous model.
            if (_visibleWeapon != EquippedWeapon && (GameInput.GetMouseButton(0) || GameInput.GetMouseButtonDown(0)
                || (EquippedWeapon == WeaponType.Belt && GameInput.GetMouseButtonDown(1))))
            {
                _drawAnimT = 0f;
                UpdateViewmodelPose(0f);
            }

            bool lookingAtDownedPartner = Player != null
                && Player.CurrentInteractable is RemotePartnerAvatar downedPartner
                && downedPartner.IsDowned;

            if (GameInput.GetKeyDown(KeyCode.R) && !IsReloading && !lookingAtDownedPartner)
            {
                TryStartReload();
            }

            // Right-click parry / whip deflect with Belt
            if (GameInput.GetMouseButtonDown(1) && EquippedWeapon == WeaponType.Belt)
            {
                _parryWindowTimer = gsm.HasUpgrade(Sidegrade.DirectorBelt) ? 0.42f : 0.26f;
                if (!_meleeContactPending) _swingAnimT = 1f;
                if (Time.time >= _nextGuardSound)
                {
                    _nextGuardSound = Time.time + .30f;
                    StudioAudioSystem.Instance?.PlaySfx("belt_whip", .26f, 1.25f);
                }
            }
            if (_parryWindowTimer > 0f && EquippedWeapon == WeaponType.Belt) TryParryProjectiles();

            if (EquippedWeapon == WeaponType.SolderingIron)
            {
                var solderStats = GetWeaponStats(WeaponType.SolderingIron);
                _ballLightningEquipped = (solderStats.SpecialFlags & OverclockSpecialFlags.BallLightningMode) != 0;
                if (_ballLightningEquipped)
                {
                    StopSolderContact();
                    if (GameInput.GetMouseButtonDown(0) && _attackCooldown <= 0f && !IsReloading && Player.isActiveAndEnabled)
                    {
                        FireSolderBallLightning(gsm, solderStats);
                    }
                    return;
                }
                if ((GameInput.GetMouseButton(0) || ReviewHoldPrimaryFire) && !IsReloading && Player.isActiveAndEnabled)
                    TickSolderContact(gsm, Time.deltaTime);
                else StopSolderContact();
                return;
            }
            StopSolderContact();

            bool primaryInput = EquippedWeapon == WeaponType.MicroUzi
                ? GameInput.GetMouseButton(0)
                : GameInput.GetMouseButtonDown(0);

            if (primaryInput && EquippedCooldown <= 0f && !IsReloading && !_meleeContactPending)
            {
                if (EquippedWeapon == WeaponType.Belt || EquippedWeapon == WeaponType.BareHands)
                    BeginMeleeSwing(EquippedWeapon);
                else
                    ExecutePrimaryAttack(gsm);
            }
        }

        private static float MeleeContactRemaining(WeaponType weapon) =>
            weapon == WeaponType.Belt ? BeltContactRemaining : PunchContactRemaining;

        private void BeginMeleeSwing(WeaponType weapon)
        {
            _meleeContactPending = true;
            _swingAnimT = 1f;
            if (weapon == WeaponType.BareHands)
            {
                _punchLeftNext = !_punchLeftNext;
                _attackCooldown = 0.26f;
                StudioAudioSystem.Instance?.PlaySfx("fist_punch", 0.72f, UnityEngine.Random.Range(0.92f, 1.08f));
            }
            else
            {
                _attackCooldown = 0.40f / Mathf.Max(0.25f, GetWeaponStats(weapon).FireRateMultiplier);
                StudioAudioSystem.Instance?.PlaySfx("belt_whip", .65f, UnityEngine.Random.Range(0.94f, 1.08f));
            }
        }

        private void CommitMeleeContact(WeaponType weapon)
        {
            if (!_meleeContactPending) BeginMeleeSwing(weapon);
            _meleeContactPending = false;
            _swingAnimT = MeleeContactRemaining(weapon);
        }

        private void ExecutePrimaryAttack(GameStateManager gsm)
        {
            Camera cam = Player != null ? Player.PlayerCamera : Camera.main;
            if (cam == null)
            {
                _meleeContactPending = false;
                return;
            }
            Vector3 origin = cam.transform.position;
            Vector3 forward = cam.transform.forward;

            switch (EquippedWeapon)
            {
                case WeaponType.CaptureNet:
                    FireCaptureNet(gsm, origin, forward);
                    break;
                case WeaponType.Belt:
                    FireBeltWhip(gsm, origin, forward, cam.transform.right);
                    break;
                case WeaponType.SolderingIron:
                    // Thermal contact is integrated only by the held-input path.
                    break;
                case WeaponType.MicroUzi:
                    FireMicroUzi(origin, forward, cam.transform.right);
                    break;
                case WeaponType.SawedOff:
                    FireSawedOff(gsm, origin, forward, cam.transform.right);
                    break;
                case WeaponType.BareHands:
                default:
                    FireBareHandsPunch(origin, forward);
                    break;
            }
        }

        private void FireBareHandsPunch(Vector3 origin, Vector3 forward)
        {
            CommitMeleeContact(WeaponType.BareHands);

            const float range = 2.45f;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.22f, forward, range, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit bestHit = default;
            float bestDist = float.PositiveInfinity;
            IDamageable bestDmg = null;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null || h.collider.isTrigger) continue;
                if (Player != null && h.transform.IsChildOf(Player.transform)) continue;

                var dmg = h.collider.GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    if (IsBlockedByWall(origin, h.collider.bounds.center, h.collider, dmg)) continue;
                    if (bestDmg == null || h.distance < bestDist)
                    {
                        bestDmg = dmg;
                        bestHit = h;
                        bestDist = h.distance;
                    }
                }
                else if (bestDmg == null && h.distance < bestDist)
                {
                    bestHit = h;
                    bestDist = h.distance;
                }
            }

            if (bestDist < float.PositiveInfinity)
            {
                Vector3 hitPoint = bestHit.point.sqrMagnitude > 0.0001f
                    ? bestHit.point
                    : origin + forward * Mathf.Min(bestDist, range);
                Vector3 hitNormal = bestHit.normal.sqrMagnitude > 0.0001f ? bestHit.normal : -forward;

                if (bestDmg != null)
                {
                    bool applied = ApplyContactDamage(bestDmg, new DamageInfo
                    {
                        Amount = 1f,
                        EgoBreakMultiplier = 1.25f,
                        ArmorPiercing = 1f,
                        Kind = DamageKind.Belt,
                        HitPoint = hitPoint,
                        HitDirection = forward,
                        Instigator = gameObject
                    }, hitNormal, out bool feedbackHandled);
                    if (applied)
                    {
                        RegisterHitFeedback(false);
                        Player?.AddCameraShake(0.11f);
                        Player?.AddFovKick(1.1f);
                        if (!feedbackHandled)
                            CombatJuiceVFX.Instance?.SpawnBeltDustImpact(hitPoint, hitNormal);
                    }
                }
                else
                {
                    CombatJuiceVFX.Instance?.SpawnBeltDustImpact(hitPoint, hitNormal);
                }
            }

            Player?.AddRecoil(0.55f, _punchLeftNext ? -0.45f : 0.45f);
            OnWeaponFired?.Invoke(WeaponType.BareHands, origin, forward);
        }

        private void FireCaptureNet(GameStateManager gsm, Vector3 origin, Vector3 forward)
        {
            var stats = GetWeaponStats(WeaponType.CaptureNet);
            float swapMult = ConsumeFirstShotSwapMultiplier(stats);
            bool bolasMode = (stats.SpecialFlags & OverclockSpecialFlags.BolasThrowMode) != 0;
            if (bolasMode)
                _bolasRewindRemaining = stats.SpecialCooldownSeconds > 0f ? stats.SpecialCooldownSeconds : 2.5f;
            else
                _attackCooldown = 0.36f / Mathf.Max(0.25f, stats.FireRateMultiplier);
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.68f, bolasMode ? 1.32f : 1.15f);
            SynergyReactions.EnsureInstance().RegisterProjectileLaunch(WeaponType.CaptureNet, origin, forward);

            float mult = gsm.HasUpgrade(Sidegrade.NetPro90s) ? 3f : (gsm.HasUpgrade(Sidegrade.NetReinforced) ? 2f : 1f);
            float range = bolasMode
                ? (stats.SpecialRangeMeters > 0f ? stats.SpecialRangeMeters : 12f)
                : 3.35f * Mathf.Max(0.5f, stats.RadiusOrRangeMultiplier);
            float dmgAmount = 18f * mult * stats.DamageMultiplier * swapMult;
            bool faradayEmp = (stats.SpecialFlags & OverclockSpecialFlags.FaradayEmpCapture) != 0;

            bool hitAny;
            if (bolasMode)
            {
                hitAny = FireCaptureNetBolas(gsm, origin, forward, range, dmgAmount, mult, stats, faradayEmp);
            }
            else
            {
                hitAny = PerformMeleeConeHit(origin, forward, range, 54f, new DamageInfo
                {
                    Amount = dmgAmount,
                    EgoBreakMultiplier = 2.2f * mult * stats.DamageMultiplier,
                    ArmorPiercing = Mathf.Clamp01(0.25f * stats.ArmorDamageMultiplier),
                    Kind = DamageKind.Net,
                    Instigator = gameObject
                }, faradayEmp ? 2f : 1f, checkWetPrompt: true);
            }

            if (hitAny)
            {
                TouchCombatFreshness(gsm, DamageKind.Net);
                Player?.AddCameraShake(bolasMode ? 0.14f : 0.09f);
                Player?.AddFovKick(bolasMode ? 1.4f : 0.9f);
            }
            else
            {
                gsm.NotifyPlayerActivity();
            }
            OnWeaponFired?.Invoke(WeaponType.CaptureNet, origin, forward);
        }

        private bool FireCaptureNetBolas(
            GameStateManager gsm,
            Vector3 origin,
            Vector3 forward,
            float range,
            float dmgAmount,
            float netMult,
            in AggregatedWeaponStats stats,
            bool faradayEmp)
        {
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.42f, forward, range, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Vector3 endPoint = origin + forward * range;
            var hitSet = new HashSet<IDamageable>();
            bool anyApplied = false;
            var synergy = SynergyReactions.Instance;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
                if (Player != null && h.transform.IsChildOf(Player.transform)) continue;

                var dmg = h.collider.GetComponentInParent<IDamageable>();
                if (dmg == null)
                {
                    endPoint = h.point;
                    break;
                }
                if (!hitSet.Add(dmg)) continue;
                if (IsBlockedByWall(origin, h.collider.bounds.center, h.collider, dmg)) continue;

                endPoint = h.point.sqrMagnitude > 0.0001f ? h.point : h.collider.bounds.center;
                float effectiveDmg = dmgAmount * (IsArmoredOrBossTarget(dmg) ? stats.ArmorDamageMultiplier : stats.UnarmoredDamageMultiplier);
                GameObject targetObj = (dmg as Component)?.gameObject ?? h.collider.gameObject;
                if (synergy != null && targetObj != null)
                {
                    if (faradayEmp && synergy.IsTargetWetShocked(targetObj))
                        effectiveDmg *= 2f;
                    if (synergy.TryTriggerWetPromptCapture(targetObj, out _, out _))
                        effectiveDmg *= 1.5f;
                }

                Vector3 normal = h.normal.sqrMagnitude > .0001f ? h.normal : -forward;
                bool applied = ApplyContactDamage(dmg, new DamageInfo
                {
                    Amount = effectiveDmg * 1.35f,
                    EgoBreakMultiplier = 6.5f * netMult * stats.DamageMultiplier,
                    ArmorPiercing = Mathf.Clamp01(0.35f * stats.ArmorDamageMultiplier),
                    Kind = DamageKind.Net,
                    HitPoint = endPoint,
                    HitDirection = forward,
                    Instigator = gameObject
                }, normal, out bool feedbackHandled);

                if (applied)
                {
                    anyApplied = true;
                    RegisterHitFeedback(true);
                    if (!feedbackHandled)
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(endPoint, normal, 18, new Color(0.45f, 0.92f, 1f));

                    // Instant snare + cable rewind pull on subdued coders
                    if (dmg is VibeCoderNPC coder && !coder.IsEnforcer && !coder.IsGuru)
                    {
                        Vector3 pullDir = origin - coder.transform.position;
                        pullDir.y = 0f;
                        float dist = pullDir.magnitude;
                        if (dist > 1.8f)
                        {
                            pullDir.Normalize();
                            float pullSpeed = Mathf.Clamp(dist * 0.9f, 4.2f, 9.5f);
                            coder.LaunchThrown(coder.transform.position + Vector3.up * 0.25f, pullDir * pullSpeed + Vector3.up * 3.1f);
                        }
                    }
                    break;
                }
            }

            Vector3 startPoint = origin + Vector3.down * 0.12f + forward * 0.45f;
            CombatJuiceVFX.Instance?.SpawnBulletTracer(startPoint, endPoint, 0.036f, 0.32f);
            StudioAudioSystem.Instance?.PlaySfx("reload_clack", 0.65f, 1.25f);
            return anyApplied;
        }

        private void FireBeltWhip(GameStateManager gsm, Vector3 origin, Vector3 forward, Vector3 right)
        {
            CommitMeleeContact(WeaponType.Belt);
            var stats = GetWeaponStats(WeaponType.Belt);
            float swapMult = ConsumeFirstShotSwapMultiplier(stats);
            float reach = 3.45f * Mathf.Max(0.6f, stats.RadiusOrRangeMultiplier);
            CombatJuiceVFX.Instance?.SpawnBeltWhipTrail(origin + forward * 0.45f, forward, right, 2.25f * Mathf.Max(0.8f, stats.RadiusOrRangeMultiplier));
            TryParryProjectiles();

            var synergy = SynergyReactions.EnsureInstance();
            var boost = synergy.TryTriggerBuckleBoost(origin, forward);
            bool blastHit = false;
            if (boost.Triggered)
            {
                Vector3 blastCenter = boost.BoostOrigin + boost.BoostDirection * 5.0f;
                CombatJuiceVFX.Instance?.SpawnShockwaveRing(blastCenter, boost.BlastRadius, 0.32f);
                StudioAudioSystem.Instance?.PlaySfx("shotgun_blast", 0.9f, 1.35f);
                Collider[] blastCols = Physics.OverlapSphere(blastCenter, boost.BlastRadius, ~0, QueryTriggerInteraction.Ignore);
                var blasted = new HashSet<IDamageable>();
                for (int i = 0; i < blastCols.Length; i++)
                {
                    var d = blastCols[i].GetComponentInParent<IDamageable>();
                    if (d == null || !blasted.Add(d)) continue;
                    blastHit |= d.ApplyDamage(new DamageInfo
                    {
                        Amount = 45f * boost.DamageMultiplier,
                        EgoBreakMultiplier = 2.6f,
                        ArmorPiercing = 0.85f,
                        Kind = DamageKind.Belt,
                        HitPoint = blastCols[i].ClosestPoint(blastCenter),
                        HitDirection = boost.BoostDirection,
                        Instigator = gameObject
                    });
                }
                TouchCombatFreshness(gsm, DamageKind.Belt, force: true);
                Player?.AddCameraShake(0.28f);
                Player?.AddFovKick(2.8f);
            }

            if ((stats.SpecialFlags & OverclockSpecialFlags.ArcWhipShock) != 0)
            {
                synergy.ApplySolderDischarge(origin + forward * 2.0f, reach, false);
            }

            float arcDeg = gsm.HasUpgrade(Sidegrade.DirectorBelt) ? 68f : 44f;
            float meleeCritMult = (stats.MeleeCritChanceBonus > 0f && UnityEngine.Random.value < stats.MeleeCritChanceBonus) ? 1.5f : 1f;
            bool knockToFreeChair = (stats.SpecialFlags & OverclockSpecialFlags.KnockbackToFreeChair) != 0;
            bool hitAny = PerformMeleeConeHit(origin, forward, reach, arcDeg, new DamageInfo
            {
                Amount = 26f * stats.DamageMultiplier * swapMult * meleeCritMult,
                EgoBreakMultiplier = 3.0f * stats.DamageMultiplier,
                ArmorPiercing = Mathf.Clamp01(0.35f * stats.ArmorDamageMultiplier),
                Kind = DamageKind.Belt,
                Instigator = gameObject
            }, knockbackToFreeChair: knockToFreeChair, rolledCrit: meleeCritMult > 1f);
            if (CheckCoopFriendlyFire(origin, forward, reach, arcDeg, WeaponType.Belt))
            {
                hitAny = true;
            }
            if (blastHit && !hitAny)
            {
                RegisterHitFeedback(true);
                hitAny = true;
            }
            if (hitAny)
            {
                TouchCombatFreshness(gsm, DamageKind.Belt);
                Player?.AddCameraShake(0.16f);
                Player?.AddFovKick(1.6f);
            }
            else
            {
                // Only spawn soft grey dust if the belt physically strikes a real non-trigger surface within reach
                if (Player != null && Player.WorldRay(new Ray(origin, forward), reach, out RaycastHit envHit, QueryTriggerInteraction.Ignore))
                {
                    if (envHit.collider != null && !envHit.collider.isTrigger)
                    {
                        CombatJuiceVFX.Instance?.SpawnBeltDustImpact(envHit.point, envHit.normal);
                    }
                }
                gsm.NotifyPlayerActivity();
            }
            float rec = Mathf.Max(0.25f, stats.RecoilMultiplier);
            Player?.AddRecoil(1.4f * rec, UnityEngine.Random.Range(-0.8f, 0.8f) * rec);
            OnWeaponFired?.Invoke(WeaponType.Belt, origin, forward);
        }

        private void CancelActiveContact()
        {
            _meleeContactPending = false;
            _parryWindowTimer = 0f;
            StopSolderContact();
        }

        private void StopSolderContact()
        {
            SolderHeating = SolderContactActive = false;
            SolderEffectiveReach = 0f;
            _solderNextFireEvent = 0f;
            ClearSolderTarget();
            if (_solderSmoke) _solderSmoke.SetHeating(false, false);
        }

        private void ClearSolderTarget()
        {
            _solderContactTarget = null;
            _solderHitConfirmed = false;
            _solderContactSeconds = _solderEnvironmentSeconds = 0f;
            _solderEnvironmentActivated = false;
        }

        private static bool SolderEnvironmentStep(ref float seconds, ref bool activated, float dt)
        {
            if (activated || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return false;
            seconds += dt;
            if (seconds + .000001f < .1f) return false;
            activated = true;
            return true;
        }

        private static float SolderDamageStep(ref float seconds, float dt)
        {
            if (dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt)) return 0f;
            seconds += dt;
            int intervals = (int)((seconds + .000001f) / .1f);
            if (intervals <= 0) return 0f;
            float elapsed = intervals * .1f;
            seconds = System.Math.Max(0f, seconds - elapsed);
            return SolderContactDps * elapsed;
        }

        private static bool SameSolderReceiver(Collider a, Collider b)
        {
            var damageable = a.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable == b.GetComponentInParent<IDamageable>()) return true;
            var electrifiable = a.GetComponentInParent<IElectrifiable>();
            return electrifiable != null && electrifiable == b.GetComponentInParent<IElectrifiable>();
        }

        private void FireSolderBallLightning(GameStateManager gsm, in AggregatedWeaponStats stats)
        {
            Camera cam = Player ? Player.PlayerCamera : Camera.main;
            if (!cam) return;
            if (SolderingHeat > BallLightningHeatLimit)
            {
                gsm.RequestBanner(LocalizationDB.T("Паяльник перегрет для Шаровой молнии!", "Soldering Iron too hot for Ball Lightning!"), 1.6f);
                return;
            }

            float swapMult = ConsumeFirstShotSwapMultiplier(stats);
            SolderingHeat = Mathf.Min(100f, SolderingHeat + 50f);
            _attackCooldown = 0.85f / Mathf.Max(0.25f, stats.FireRateMultiplier);
            _swingAnimT = 1f;

            Vector3 origin = cam.transform.position;
            Vector3 forward = cam.transform.forward;
            float range = stats.SpecialRangeMeters > 0f ? stats.SpecialRangeMeters : 14f;
            Vector3 center = origin + forward * 4.5f;
            if (Player.WorldRay(new Ray(origin, forward), range, out RaycastHit hit, QueryTriggerInteraction.Ignore))
                center = hit.point;

            VolumetricLightningVFX.SpawnElectrifiedPuddleBurst(center, Mathf.Min(6f, range * 0.45f), 0.75f);
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 1f, 0.82f);

            var synergy = SynergyReactions.EnsureInstance();
            synergy.ApplySolderDischarge(center, range, roomWideBallLightning: true);

            Collider[] cols = Physics.OverlapSphere(center, range * 0.5f, ~0, QueryTriggerInteraction.Ignore);
            var hitDmg = new HashSet<IDamageable>();
            bool anyApplied = false;
            for (int i = 0; i < cols.Length; i++)
            {
                var elec = cols[i].GetComponentInParent<IElectrifiable>();
                if (elec != null) elec.Electrify(6.5f);

                var d = cols[i].GetComponentInParent<IDamageable>();
                if (d == null || !hitDmg.Add(d)) continue;
                anyApplied |= d.ApplyDamage(new DamageInfo
                {
                    Amount = 48f * stats.DamageMultiplier * swapMult,
                    EgoBreakMultiplier = 2.2f,
                    ArmorPiercing = 1f,
                    Kind = DamageKind.Electric,
                    HitPoint = cols[i].ClosestPoint(center),
                    HitDirection = forward,
                    Instigator = gameObject
                });
            }
            if (anyApplied) RegisterHitFeedback(true);

            int disabledElectronics = DisableNearbySecurityElectronics(center, Mathf.Max(8f, range * 0.75f), 8f);
            if (disabledElectronics > 0)
            {
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Короткое замыкание: отключено камер/дронов СБ — {0} (8 сек)!",
                    "Short Circuit: disabled {0} SEC cameras/drones for 8s!",
                    disabledElectronics), 2.6f);
            }

            TouchCombatFreshness(gsm, DamageKind.Electric, force: true);
            Player?.AddCameraShake(0.26f);
            Player?.AddFovKick(2.2f);
            OnWeaponFired?.Invoke(WeaponType.SolderingIron, origin, forward);
        }

        private void TickSolderContact(GameStateManager gsm, float dt)
        {
            Camera cam = Player ? Player.PlayerCamera : null;
            if (!cam || !_solderTipAnchor || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            { StopSolderContact(); return; }
            var stats = GetWeaponStats(WeaponType.SolderingIron);
            SolderHeating = true;
            SolderContactActive = false;
            _swingAnimT = 0f;
            float heatMult = Mathf.Max(0.25f, stats.OverheatRateMultiplier);
            SolderingHeat = Mathf.Min(100f, SolderingHeat + dt * (gsm.HasUpgrade(Sidegrade.Tape) ? 28f : 18f) * heatMult / .46f);
            Vector3 origin = cam.transform.position, forward = cam.transform.forward;
            Vector3 tip = _solderTipAnchor.position;
            if (Time.time >= _solderNextFireEvent)
            {
                _solderNextFireEvent = Time.time + .2f;
                gsm.NotifyPlayerActivity();
                OnWeaponFired?.Invoke(WeaponType.SolderingIron, origin, forward);
            }
            // Reach follows the visible tool, with a small contact allowance. Camera
            // ray picks the nearest surface; the tip ray also rejects side obstructions.
            float maxReach = SolderContactReach * Mathf.Clamp(stats.RadiusOrRangeMultiplier, 0.7f, 1.85f);
            float reach = Mathf.Min(maxReach, Mathf.Max(.25f, Vector3.Dot(tip - origin, forward) + .18f));
            SolderEffectiveReach = reach;
            if (!Player.WorldRay(new Ray(origin, forward), reach, out RaycastHit hit, QueryTriggerInteraction.Ignore) ||
                Vector3.Distance(tip, hit.point) > .55f)
            {
                ClearSolderTarget();
                if (_solderSmoke) _solderSmoke.SetHeating(true, false);
                return;
            }
            Vector3 delta = hit.point - tip;
            if (delta.sqrMagnitude > .0001f && Player.WorldRay(new Ray(tip, delta.normalized), delta.magnitude + .005f,
                out var blocker, QueryTriggerInteraction.Ignore) && blocker.collider != hit.collider &&
                !SameSolderReceiver(blocker.collider, hit.collider))
            {
                ClearSolderTarget();
                if (_solderSmoke) _solderSmoke.SetHeating(true, false);
                return;
            }
            SolderContactActive = true;
            if (_solderSmoke) _solderSmoke.SetHeating(true, true);
            // Partners block the ray, but never receive health damage or repeated comedy impulses.
            if (hit.collider.GetComponentInParent<RemotePartnerAvatar>() || hit.collider.GetComponentInParent<PlayerFPSController>())
            { ClearSolderTarget(); return; }
            var damageable = hit.collider.GetComponentInParent<IDamageable>();
            var electrifiable = hit.collider.GetComponentInParent<IElectrifiable>();
            Component contact = damageable as Component ?? electrifiable as Component ?? hit.collider;
            if (_solderContactTarget != contact) { ClearSolderTarget(); _solderContactTarget = contact; }
            // Preserve authored solder-tool interactions (power panels, lamps, cooling,
            // laser nodes), plus SynergyReactions (puddles, coffee steam cloud, door welding, turnstiles).
            if (SolderEnvironmentStep(ref _solderEnvironmentSeconds, ref _solderEnvironmentActivated, dt))
            {
                if (electrifiable != null) electrifiable.Electrify(6.5f);
                var synergy = SynergyReactions.EnsureInstance();
                float arcReach = 3.0f * Mathf.Max(0.5f, stats.RadiusOrRangeMultiplier);
                synergy.ApplySolderDischarge(hit.point, arcReach, false);

                var gate = hit.collider.GetComponentInParent<QuarantineGateController>();
                string hitName = hit.collider.name.ToLowerInvariant();
                if (gate != null || hitName.Contains("door") || hitName.Contains("airlock") || hitName.Contains("gate"))
                {
                    GameObject doorObj = gate != null ? gate.gameObject : hit.collider.gameObject;
                    if (!synergy.IsDoorWelded(doorObj))
                    {
                        synergy.TryWeldSecurityDoor(doorObj);
                        StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.9f, 1.15f);
                    }
                }
                else if (hitName.Contains("turnstile") || hitName.Contains("турникет"))
                {
                    if (!synergy.IsTurnstileElectrified(hit.collider.gameObject, out _))
                    {
                        synergy.TryElectrifyTurnstile(hit.collider.gameObject);
                        StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.9f, 1.25f);
                    }
                }
            }
            if (damageable == null) { _solderContactSeconds = 0f; return; }
            float amount = SolderDamageStep(ref _solderContactSeconds, dt) * stats.DamageMultiplier;
            if (amount <= 0f) return;
            bool applied = damageable.ApplyDamage(new DamageInfo
            {
                Amount = amount,
                EgoBreakMultiplier = 1.8f * (gsm.HasUpgrade(Sidegrade.Tape) ? 1.45f : 1f) * stats.DamageMultiplier,
                ArmorPiercing = Mathf.Clamp01(1f * stats.ArmorDamageMultiplier),
                Kind = DamageKind.SolderingIron,
                HitPoint = hit.point,
                HitDirection = forward,
                Instigator = gameObject
            });
            if (applied)
            {
                SolderDamageApplications++;
                SolderAppliedDamage += amount;
                // Flash on first accepted damage; sustained contact stays steady between ticks.
                HitmarkerAlpha = _solderHitConfirmed ? .64f : 1f;
                _solderHitConfirmed = true;
                _hitmarkerHold = .105f;
                _hitmarkerFadeRate = 8f;
                LastHitWasCrit = false; // No per-tick hitstop, beep, recoil, or electrical burst.
                TouchCombatFreshness(gsm, DamageKind.SolderingIron);
            }
        }

        private void FireMicroUzi(Vector3 origin, Vector3 forward, Vector3 right)
        {
            if (UziAmmo <= 0)
            {
                TryStartReload();
                return;
            }

            var gsm = GameStateManager.Instance;
            var stats = GetWeaponStats(WeaponType.MicroUzi);
            float swapMult = ConsumeFirstShotSwapMultiplier(stats);

            UziAmmo--;
            _attackCooldown = 0.082f / Mathf.Max(0.25f, stats.FireRateMultiplier);
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("uzi_shot", 0.85f, UnityEngine.Random.Range(0.985f, 1.015f));

            float spreadFactor = 0.022f * Mathf.Clamp(stats.RecoilMultiplier, 0.5f, 1.8f) * (stats.HasCaffeineTremor ? 1.35f : 1f);
            Vector3 spread = (forward + right * UnityEngine.Random.Range(-spreadFactor, spreadFactor) + Vector3.up * UnityEngine.Random.Range(-spreadFactor, spreadFactor)).normalized;
            Vector3 muzzle = origin + right * 0.24f - Vector3.up * 0.12f + forward * 0.82f;
            float range = 46f * Mathf.Max(0.6f, stats.RadiusOrRangeMultiplier);
            Vector3 end = origin + spread * range;

            if (Player.WorldRay(new Ray(origin, spread), range, out RaycastHit hit, QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                var dmg = hit.collider.GetComponentInParent<IDamageable>();
                // Damage receivers own their reaction; wall bursts masked flinches and left decals in mid-air.
                if (dmg == null) SurfaceImpact(hit, 10);
                CheckProjectileSynergyHit(hit, WeaponType.MicroUzi);
                if (dmg != null)
                {
                    bool applied = ApplyContactDamage(dmg, new DamageInfo
                    {
                        Amount = 22f * stats.DamageMultiplier * swapMult,
                        EgoBreakMultiplier = 1.15f,
                        ArmorPiercing = Mathf.Clamp01(0.75f * stats.ArmorDamageMultiplier),
                        Kind = DamageKind.Bullet,
                        HitPoint = hit.point,
                        HitDirection = spread,
                        Instigator = gameObject
                    }, hit.normal, out _);
                    if (applied)
                    {
                        RegisterHitFeedback(false);
                        TouchCombatFreshness(gsm, DamageKind.Bullet);
                    }
                }
            }

            // Turbo-Caching Unstable OC: rocket-jump recoil impulse
            if ((stats.SpecialFlags & OverclockSpecialFlags.RecoilJumpImpulse) != 0 && Player != null)
            {
                Player.ApplySurfaceDrift(-forward * 1.45f);
                if (UziAmmo % 5 == 0)
                {
                    Player.ApplyComedyKnockback(-forward * 2.2f + Vector3.up * 1.6f, null);
                }
            }

            CombatJuiceVFX.Instance?.SpawnMuzzleFlash(muzzle, forward, 0.9f, false);
            CombatJuiceVFX.Instance?.SpawnBulletTracer(muzzle, end, 0.032f, 0.065f);
            CombatJuiceVFX.Instance?.SpawnShellCasing(muzzle + right * 0.08f, right * 2.4f + Vector3.up * 1.6f);
            float rec = Mathf.Max(0.25f, stats.RecoilMultiplier);
            Player?.AddRecoil(0.9f * rec, UnityEngine.Random.Range(-0.55f, 0.55f) * rec);
            Player?.AddCameraShake(0.065f * rec);
            Player?.AddFovKick(0.85f);
            if (gsm != null)
            {
                gsm.NotifyPlayerActivity();
                gsm.SecurityLevel = Mathf.Min(100, gsm.SecurityLevel + 1);
            }
            OnWeaponFired?.Invoke(WeaponType.MicroUzi, origin, spread);

            if (UziAmmo <= 0) TryStartReload();
        }

        private void FireSawedOff(GameStateManager gsm, Vector3 origin, Vector3 forward, Vector3 right)
        {
            if (SawedOffAmmo <= 0)
            {
                TryStartReload();
                return;
            }

            var stats = GetWeaponStats(WeaponType.SawedOff);
            float swapMult = ConsumeFirstShotSwapMultiplier(stats);

            SawedOffAmmo--;
            _attackCooldown = 0.56f / Mathf.Max(0.25f, stats.FireRateMultiplier);
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("shotgun_blast", 1.0f, UnityEngine.Random.Range(0.985f, 1.015f));
            SynergyReactions.EnsureInstance().RegisterProjectileLaunch(WeaponType.SawedOff, origin, forward);

            bool salt = gsm.HasUpgrade(Sidegrade.Salt);
            bool negotiator = gsm.HasUpgrade(Sidegrade.Negotiator);
            bool ricochetBadge = (stats.SpecialFlags & OverclockSpecialFlags.RicochetBadgeArmorRip) != 0;
            float perPellet = (150f / 8f) * (negotiator ? 1.4f : (salt ? 0.55f : 1f)) * stats.DamageMultiplier * swapMult;
            float egoMult = salt ? 3.4f : 1.45f;
            float armorPierce = Mathf.Clamp01((negotiator ? 1.0f : (salt ? 0.25f : 0.85f)) * stats.ArmorDamageMultiplier);
            float range = 28f * Mathf.Max(0.6f, stats.RadiusOrRangeMultiplier);
            float spreadScale = Mathf.Clamp(stats.RecoilMultiplier, 0.65f, 1.45f);

            Vector3 muzzle = origin + right * 0.22f - Vector3.up * 0.12f + forward * 0.85f;
            bool anyHit = false;

            CombatJuiceVFX.Instance?.SpawnMuzzleFlash(muzzle, forward, 1.25f, true);

            for (int p = 0; p < 8; p++)
            {
                Vector3 dir = (forward + right * UnityEngine.Random.Range(-0.075f, 0.075f) * spreadScale + Vector3.up * UnityEngine.Random.Range(-0.055f, 0.055f) * spreadScale).normalized;
                Vector3 end = origin + dir * range;
                if (Player.WorldRay(new Ray(origin, dir), range, out RaycastHit hit, QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    var dmg = hit.collider.GetComponentInParent<IDamageable>();
                    if (dmg == null) SurfaceImpact(hit, 7);
                    if (p == 0) CheckProjectileSynergyHit(hit, WeaponType.SawedOff);
                    if (dmg != null)
                    {
                        bool armored = IsArmoredOrBossTarget(dmg);
                        float targetMult = armored ? Mathf.Max(1f, stats.ArmorDamageMultiplier) : Mathf.Max(0.25f, stats.UnarmoredDamageMultiplier);
                        float effectivePierce = ricochetBadge && armored ? 1f : armorPierce;
                        float effectiveEgo = ricochetBadge && armored ? egoMult * 1.35f : egoMult;
                        if (ApplyContactDamage(dmg, new DamageInfo
                        {
                            Amount = perPellet * targetMult,
                            EgoBreakMultiplier = effectiveEgo,
                            ArmorPiercing = effectivePierce,
                            Kind = DamageKind.Shotgun,
                            HitPoint = hit.point,
                            HitDirection = dir,
                            Instigator = gameObject
                        }, hit.normal, out bool feedbackHandled))
                        {
                            anyHit = true;
                            if (ricochetBadge && armored && !feedbackHandled)
                            {
                                CombatJuiceVFX.Instance?.SpawnImpactSparks(hit.point, hit.normal, 8, new Color(0.35f, 0.92f, 1f));
                            }
                        }
                    }
                    else if (ricochetBadge)
                    {
                        // Badge Buckshot magnetic ricochet off office/server surfaces
                        Vector3 bounceDir = Vector3.Reflect(dir, hit.normal).normalized;
                        Vector3 bounceStart = hit.point + hit.normal * 0.05f;
                        Vector3 bounceEnd = bounceStart + bounceDir * 12f;
                        if (Player.WorldRay(new Ray(bounceStart, bounceDir), 12f, out RaycastHit bounceHit, QueryTriggerInteraction.Ignore))
                        {
                            bounceEnd = bounceHit.point;
                            var bDmg = bounceHit.collider.GetComponentInParent<IDamageable>();
                            if (bDmg != null)
                            {
                                bool bArmored = IsArmoredOrBossTarget(bDmg);
                                float bMult = bArmored ? Mathf.Max(1f, stats.ArmorDamageMultiplier) * 1.15f : Mathf.Max(0.25f, stats.UnarmoredDamageMultiplier);
                                if (ApplyContactDamage(bDmg, new DamageInfo
                                {
                                    Amount = perPellet * bMult,
                                    EgoBreakMultiplier = bArmored ? egoMult * 1.45f : egoMult,
                                    ArmorPiercing = 1f,
                                    Kind = DamageKind.Shotgun,
                                    HitPoint = bounceHit.point,
                                    HitDirection = bounceDir,
                                    Instigator = gameObject
                                }, bounceHit.normal, out bool feedbackHandled))
                                {
                                    anyHit = true;
                                    if (!feedbackHandled)
                                        CombatJuiceVFX.Instance?.SpawnImpactSparks(bounceHit.point, bounceHit.normal, 9, new Color(0.35f, 0.92f, 1f));
                                }
                            }
                        }
                        CombatJuiceVFX.Instance?.SpawnBulletTracer(bounceStart, bounceEnd, 0.028f, 0.095f);
                    }
                }
                CombatJuiceVFX.Instance?.SpawnBulletTracer(muzzle, end, 0.04f, 0.085f);
            }

            if (anyHit)
            {
                RegisterHitFeedback(true);
                TouchCombatFreshness(gsm, DamageKind.Shotgun);
            }
            else
            {
                gsm.NotifyPlayerActivity();
            }
            CombatJuiceVFX.Instance?.SpawnShellCasing(muzzle + right * 0.1f, right * 2.1f + Vector3.up * 1.9f);
            float rec = Mathf.Max(0.25f, stats.RecoilMultiplier);
            Player?.AddRecoil(5.2f * rec, UnityEngine.Random.Range(-1.4f, 1.4f) * rec);
            Player?.AddCameraShake(0.45f * rec);
            Player?.AddFovKick(4.2f);
            gsm.SecurityLevel = Mathf.Min(100, gsm.SecurityLevel + 5);
            OnWeaponFired?.Invoke(WeaponType.SawedOff, origin, forward);

            if (SawedOffAmmo <= 0) TryStartReload();
        }

        private void CheckProjectileSynergyHit(RaycastHit hit, WeaponType weapon)
        {
            var synergy = SynergyReactions.EnsureInstance();
            synergy.TryIgniteGasCloud(hit.point, weapon);

            var station = hit.collider.GetComponentInParent<InteractableStation>();
            if (station != null && station.Kind == StationKind.CoffeeMachine)
            {
                synergy.TriggerCoffeeMachineShot(station.transform.position, weapon);
                CombatJuiceVFX.Instance?.SpawnWaterSplash(hit.point, hit.normal);
                StudioAudioSystem.Instance?.PlaySfxAtPoint("water_splash", hit.point, 0.85f);
            }
        }

        private static void SurfaceImpact(RaycastHit hit,int count)
        {
            var surface=hit.collider.GetComponentInParent<Renderer>();
            var material=surface ? surface.sharedMaterial : null;
            var label=material ? material.name.ToLowerInvariant() : hit.collider.name.ToLowerInvariant();
            if(label.Contains("wood") || label.Contains("walnut") || label.Contains("concrete") || label.Contains("plaster"))
                HowToVibeCoder.Entities.BossOrdnance.PropImpact(hit.point,false);
            else CombatJuiceVFX.Instance?.SpawnSurfaceImpact(hit, count);
        }

        private bool IsBlockedByWall(Vector3 origin, Vector3 targetPoint, Collider targetCol, IDamageable targetDmg)
        {
            if (!Physics.Linecast(origin, targetPoint, out RaycastHit wallHit, ~0, QueryTriggerInteraction.Ignore))
                return false;
            if (wallHit.collider == targetCol) return false;
            if (Player != null && wallHit.transform.IsChildOf(Player.transform)) return false;
            if (targetCol != null && wallHit.transform.IsChildOf(targetCol.transform.root)) return false;
            if (targetDmg != null && wallHit.collider.GetComponentInParent<IDamageable>() == targetDmg) return false;
            return true;
        }

        private bool PerformMeleeConeHit(Vector3 origin, Vector3 forward, float range, float halfAngleDeg, DamageInfo baseDamage,
            float wetBonusMultiplier = 1f, bool checkWetPrompt = false, bool knockbackToFreeChair = false, bool rolledCrit = false)
        {
            Collider[] cols = Physics.OverlapSphere(origin + forward * (range * 0.55f), range * 0.72f, ~0, QueryTriggerInteraction.Ignore);
            var hitSet = new HashSet<IDamageable>();
            float cosThresh = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
            bool anyApplied = false;
            var synergy = SynergyReactions.Instance;

            // 1. Direct center-crosshair raycast first so wide/tall BreakableGlassPanel & targets directly ahead ALWAYS register!
            if (Player != null && Player.WorldRay(new Ray(origin, forward), range, out RaycastHit directHit, QueryTriggerInteraction.Ignore))
            {
                if (directHit.collider != null && !directHit.collider.isTrigger)
                {
                    var directDmg = directHit.collider.GetComponentInParent<IDamageable>();
                    if (directDmg != null && hitSet.Add(directDmg))
                    {
                        var info = baseDamage;
                        info.HitPoint = directHit.point;
                        info.HitDirection = forward;
                        if (ApplyContactDamage(directDmg, info, directHit.normal, out bool feedbackHandled, rolledCrit))
                        {
                            anyApplied = true;
                            if (!feedbackHandled) SpawnMeleeHitFeedbackVfx(baseDamage.Kind, info.HitPoint, directHit.normal);
                            if (knockbackToFreeChair && directDmg is VibeCoderNPC directCoder && directCoder.State == CoderAIState.Subdued && !directCoder.IsEnforcer && !directCoder.IsGuru)
                            {
                                TryLaunchCoderToFreeChair(directCoder);
                            }
                        }
                    }
                }
            }

            // 2. Cone sweep for nearby targets (using ClosestPoint so wide glass panels / props don't fail bounds.center checks)
            for (int i = 0; i < cols.Length; i++)
            {
                var col = cols[i];
                if (col == null || col.isTrigger) continue;
                if (Player != null && col.transform.IsChildOf(Player.transform)) continue;

                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg == null || hitSet.Contains(dmg)) continue;

                Vector3 closestPt = col.ClosestPoint(origin);
                Vector3 samplePoint = (closestPt - origin).sqrMagnitude > 0.0001f ? closestPt : col.bounds.center;
                Vector3 toTarget = (samplePoint - origin);
                float dist = toTarget.magnitude;
                if (dist > range || dist < 0.01f) continue;

                Vector3 dir = toTarget / dist;
                if (Vector3.Dot(forward, dir) < cosThresh) continue;

                // Never hit targets through solid office walls!
                if (IsBlockedByWall(origin, samplePoint, col, dmg)) continue;
                hitSet.Add(dmg);

                var info = baseDamage;
                info.HitPoint = closestPt;
                info.HitDirection = dir;

                GameObject targetObj = (dmg as Component)?.gameObject ?? col.gameObject;
                if (synergy != null && targetObj != null)
                {
                    if (wetBonusMultiplier > 1f && synergy.IsTargetWetShocked(targetObj))
                        info.Amount *= wetBonusMultiplier;
                    if (checkWetPrompt && synergy.TryTriggerWetPromptCapture(targetObj, out float captureSpeedMult, out _))
                    {
                        info.Amount *= 1.5f;
                        _attackCooldown /= Mathf.Max(1f, captureSpeedMult);
                        TouchCombatFreshness(GameStateManager.Instance, DamageKind.Net, force: true);
                    }
                }

                if (ApplyContactDamage(dmg, info, -dir, out bool feedbackHandled, rolledCrit))
                {
                    anyApplied = true;
                    if (!feedbackHandled) SpawnMeleeHitFeedbackVfx(baseDamage.Kind, info.HitPoint, -dir);

                    if (knockbackToFreeChair && dmg is VibeCoderNPC coder && coder.State == CoderAIState.Subdued && !coder.IsEnforcer && !coder.IsGuru)
                    {
                        TryLaunchCoderToFreeChair(coder);
                    }
                }
            }
            if (anyApplied)
            {
                bool beltImpact = baseDamage.Kind == DamageKind.Belt;
                RegisterHitFeedback(beltImpact);
            }
            return anyApplied;
        }

        private static void SpawnMeleeHitFeedbackVfx(DamageKind kind, Vector3 hitPoint, Vector3 normal)
        {
            if (kind == DamageKind.Belt)
            {
                // Leather belt: soft dust puff ONLY — never scorch decals or orange fire sparks!
                CombatJuiceVFX.Instance?.SpawnBeltDustImpact(hitPoint, normal);
                return;
            }
            CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPoint, normal, 12, new Color(1f, 0.82f, 0.35f));
        }

        private static ContactSpark ClassifyContact(IDamageable target, bool rolledCrit)
        {
            // Read the struck state, not the state left behind by a shield break, phase change or kill.
            switch (target)
            {
                case ElevatorBossController boss:
                    if (boss.ShieldHp > .01f) return ContactSpark.Armor;
                    return boss.State == ElevatorBossState.StunnedWallCrash || rolledCrit ? ContactSpark.Weakpoint : ContactSpark.Armor;
                case HRDirectorMonitor _:
                case NDAWardenDrone _:
                    return ContactSpark.Weakpoint;
                case HRDirectorBoss director:
                    return director.CoreExposed ? ContactSpark.Weakpoint : ContactSpark.Armor;
                case MinerLeviathanCore core:
                    return core.Owner && core.Owner.CoreExposed ? ContactSpark.Weakpoint : ContactSpark.Armor;
                case MinerLeviathanBoss miner:
                    if (!miner.CoreExposed) return ContactSpark.Armor;
                    break; // The frozen body takes normal damage; only the separate core takes triple.
                case NDAWardenBoss warden:
                    if (!warden.Grounded) return ContactSpark.Armor;
                    if (warden.CaptureState().Recovery > 0f) return ContactSpark.Weakpoint;
                    break;
                case Floor2Employee employee:
                    if (employee.Role == Floor2EmployeeRole.PajamaSenior && employee.CaptureState().Armor)
                        return ContactSpark.Armor;
                    break;
                case BossHunterDrone _:
                    return rolledCrit ? ContactSpark.Weakpoint : ContactSpark.Armor;
                case VibeCoderNPC coder:
                    if (rolledCrit && !coder.IsSlacking) return ContactSpark.Weakpoint;
                    if (coder.IsEnforcer) return ContactSpark.Armor;
                    // An ordinary coder emits contact sparks only when its NDA shield actually reacts.
                    return ContactSpark.ReceiverShield;
                default:
                    return ContactSpark.None; // Glass, props and catches own their feedback.
            }
            return rolledCrit ? ContactSpark.Weakpoint : ContactSpark.None;
        }

        private bool ApplyContactDamage(IDamageable target, DamageInfo info, Vector3 normal, out bool feedbackHandled, bool rolledCrit = false)
        {
            // The receiver alone knows whether this contact is a crack, a shatter or a catch.
            // Suppress additive fallbacks even if the actor chose not to emit particles.
            feedbackHandled = target is HowToVibeCoder.EnvironmentFX.BreakableGlassPanel || target is BugFrogNPC;
            if (feedbackHandled || !CombatJuiceVFX.Instance) return target.ApplyDamage(info);
            ContactSpark kind = ClassifyContact(target, rolledCrit);
            var previous = _pendingImpact;
            _pendingImpact = (kind, info.HitPoint, normal, info.HitDirection);
            try
            {
                bool applied = target.ApplyDamage(info);
                // A shield can emit a clang while rejecting damage; an inactive target does neither.
                // Actors without their own burst get the cue only after accepting the hit.
                if (applied && kind != ContactSpark.ReceiverShield) TryPresentReceiverImpact(info.HitPoint);
                feedbackHandled = kind != ContactSpark.None && _pendingImpact.spark == ContactSpark.None;
                return applied;
            }
            finally { _pendingImpact = previous; }
        }

        internal bool TryPresentReceiverImpact(Vector3 point)
        {
            var contact = _pendingImpact;
            if (contact.spark == ContactSpark.None || contact.point != point) return false;
            _pendingImpact = default;
            if (contact.spark == ContactSpark.Weakpoint)
                CombatJuiceVFX.Instance.SpawnWeakpointSparks(point, contact.normal);
            else
                CombatJuiceVFX.Instance.SpawnArmorClangSparks(point, contact.normal, contact.direction);
            return true;
        }

        private static bool IsArmoredOrBossTarget(IDamageable dmg)
        {
            if (dmg == null) return false;
            if (dmg is ElevatorBossController ||
                dmg is BossHunterDrone ||
                dmg is HowToVibeCoder.Floor2.HRDirectorBoss ||
                dmg is HowToVibeCoder.Floor2.HRDirectorMonitor ||
                dmg is HowToVibeCoder.Floor3.MinerLeviathanBoss ||
                dmg is HowToVibeCoder.Floor3.MinerLeviathanCore ||
                dmg is HowToVibeCoder.Floor4.NDAWardenBoss ||
                dmg is HowToVibeCoder.Floor4.NDAWardenDrone)
            {
                return true;
            }
            return dmg is VibeCoderNPC coder && (coder.IsEnforcer || coder.IsGuru);
        }

        private static void TryLaunchCoderToFreeChair(VibeCoderNPC coder)
        {
            if (coder == null) return;
            var stations = FindObjectsByType<InteractableStation>(FindObjectsSortMode.None);
            InteractableStation nearestFreeChair = null;
            float bestSqr = float.PositiveInfinity;
            Vector3 coderPos = coder.transform.position;

            for (int i = 0; i < stations.Length; i++)
            {
                var st = stations[i];
                if (st == null || st.Kind != StationKind.GalleyWorkstation || st.IsOccupied) continue;
                float sqr = (st.transform.position - coderPos).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    nearestFreeChair = st;
                }
            }

            if (nearestFreeChair == null) return;
            Vector3 delta = nearestFreeChair.transform.position - coderPos;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.35f) return;

            Vector3 dir = delta / dist;
            float horizSpeed = Mathf.Clamp(dist * 1.35f, 5.5f, 12.5f);
            coder.LaunchThrown(coderPos + Vector3.up * 0.25f, dir * horizSpeed + Vector3.up * 3.8f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(coderPos + Vector3.up * 0.9f, dir, 14, new Color(1f, 0.84f, 0.22f));
        }

        private int DisableNearbySecurityElectronics(Vector3 center, float radius, float durationSeconds)
        {
            int disabledCount = 0;
            float radiusSqr = radius * radius;

            // 1. Floor 1 Boss Hunter Drones
            var hunterDrones = FindObjectsByType<BossHunterDrone>(FindObjectsSortMode.None);
            for (int i = 0; i < hunterDrones.Length; i++)
            {
                var drone = hunterDrones[i];
                if (drone == null || !drone.enabled) continue;
                if ((drone.transform.position - center).sqrMagnitude <= radiusSqr)
                {
                    TimedElectronicDisable.Apply(drone, durationSeconds);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(drone.transform.position, Vector3.up, 14, Color.cyan);
                    disabledCount++;
                }
            }

            // 2. Floor 4 NDA Warden Camera-Drones
            var wardenDrones = FindObjectsByType<HowToVibeCoder.Floor4.NDAWardenDrone>(FindObjectsSortMode.None);
            for (int i = 0; i < wardenDrones.Length; i++)
            {
                var wd = wardenDrones[i];
                if (wd == null || !wd.gameObject.activeInHierarchy) continue;
                if ((wd.transform.position - center).sqrMagnitude <= radiusSqr)
                {
                    wd.ApplyDamage(new DamageInfo
                    {
                        Amount = 140f,
                        EgoBreakMultiplier = 2f,
                        ArmorPiercing = 1f,
                        Kind = DamageKind.Electric,
                        HitPoint = wd.transform.position,
                        HitDirection = Vector3.up,
                        Instigator = gameObject
                    });
                    TimedElectronicDisable.Apply(wd, durationSeconds);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(wd.transform.position, Vector3.up, 14, Color.cyan);
                    disabledCount++;
                }
            }

            // 3. Any scene security camera / turret / drone behaviours in radius
            Collider[] cols = Physics.OverlapSphere(center, radius, ~0, QueryTriggerInteraction.Ignore);
            var visited = new HashSet<GameObject>();
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                GameObject go = cols[i].gameObject;
                if (!visited.Add(go)) continue;
                string lower = go.name.ToLowerInvariant();
                if (!lower.Contains("camera") && !lower.Contains("turret") && !lower.Contains("drone") && !lower.Contains("камера") && !lower.Contains("турель"))
                    continue;
                if (go.GetComponentInParent<PlayerFPSController>() != null) continue;

                bool affected = false;
                var lights = go.GetComponentsInChildren<Light>(true);
                for (int l = 0; l < lights.Length; l++)
                {
                    if (lights[l] != null && lights[l].enabled)
                    {
                        TimedElectronicDisable.Apply(lights[l], durationSeconds);
                        affected = true;
                    }
                }
                if (affected)
                {
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(go.transform.position, Vector3.up, 10, Color.cyan);
                    disabledCount++;
                }
            }

            return disabledCount;
        }

        private sealed class TimedElectronicDisable : MonoBehaviour
        {
            private readonly List<(Behaviour target, float restoreAt)> _entries = new List<(Behaviour, float)>();

            public static void Apply(Behaviour target, float duration)
            {
                if (target == null || !target.enabled) return;
                target.enabled = false;
                var host = target.gameObject.GetComponent<TimedElectronicDisable>() ?? target.gameObject.AddComponent<TimedElectronicDisable>();
                float restoreTime = Time.time + Mathf.Max(0.5f, duration);
                for (int i = 0; i < host._entries.Count; i++)
                {
                    if (host._entries[i].target == target)
                    {
                        host._entries[i] = (target, Mathf.Max(host._entries[i].restoreAt, restoreTime));
                        return;
                    }
                }
                host._entries.Add((target, restoreTime));
            }

            private void Update()
            {
                float now = Time.time;
                for (int i = _entries.Count - 1; i >= 0; i--)
                {
                    var (target, restoreAt) = _entries[i];
                    if (target == null)
                    {
                        _entries.RemoveAt(i);
                        continue;
                    }
                    if (now >= restoreAt)
                    {
                        target.enabled = true;
                        _entries.RemoveAt(i);
                    }
                }
                if (_entries.Count == 0)
                {
                    Destroy(this);
                }
            }
        }

        /// <summary>
        /// Comedy non-lethal co-op friendly-fire for Belt; solder contact never launches partners:
        /// deals ZERO lethal damage, triggers belt slap feedback and a 90s joke.
        /// </summary>
        private bool CheckCoopFriendlyFire(Vector3 origin, Vector3 forward, float range, float halfAngleDeg, WeaponType weapon)
        {
            var coop = LanCoopSession.Instance;
            if (coop == null || !coop.IsCoopActive) return false;

            var hitPartners = new HashSet<RemotePartnerAvatar>();
            float cosThresh = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
            bool anyHit = false;

            Collider[] cols = Physics.OverlapSphere(origin + forward * (range * 0.55f), range * 0.72f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < cols.Length; i++)
            {
                var col = cols[i];
                if (col == null) continue;
                var partner = col.GetComponentInParent<RemotePartnerAvatar>();
                if (partner == null || partner.IsCarriedByLocal || hitPartners.Contains(partner)) continue;

                Vector3 targetCenter = col.bounds.center;
                Vector3 toTarget = targetCenter - origin;
                float dist = toTarget.magnitude;
                if (dist > range || dist < 0.01f) continue;

                Vector3 dir = toTarget / dist;
                if (Vector3.Dot(forward, dir) < cosThresh) continue;
                if (IsBlockedByWall(origin, targetCenter, col, null)) continue;

                hitPartners.Add(partner);
                ApplyComedyFriendlyFireHit(coop, partner, origin, forward, col.ClosestPoint(origin), weapon);
                anyHit = true;
            }
            return anyHit;
        }


        private void ApplyComedyFriendlyFireHit(
            LanCoopSession coop,
            RemotePartnerAvatar partner,
            Vector3 origin,
            Vector3 forward,
            Vector3 hitPoint,
            WeaponType weapon)
        {
            Vector3 pushDir = partner.transform.position - origin;
            pushDir.y = 0f;
            if (pushDir.sqrMagnitude < 0.001f) pushDir = forward;
            pushDir.Normalize();

            if (weapon == WeaponType.Belt)
                CombatJuiceVFX.Instance?.SpawnBeltDustImpact(hitPoint, -pushDir);
            else
                CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPoint, -pushDir, 14, new Color(1f, 0.82f, 0.32f));
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.95f, 1.15f);

            partner.TriggerFriendlyFireFlinch(pushDir);
            coop.BroadcastFriendlyFire(partner.PlayerId, pushDir * 8.5f + Vector3.up * 3.2f, (int)weapon);
            RegisterHitFeedback(false);
            Player?.AddCameraShake(0.14f);
            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.FormatT("Дружественный шлепок по {0}!", "Comedy friendly-fire on {0}!", partner.DisplayName),
                2.0f);
        }

        // A right click, a lash and a returned volley used to stack
        // full-level copies of the same whip sample. Keep the guard
        // quiet and leave one clear, higher note for a real deflection.
        private float _nextGuardSound, _nextDeflectionSound;

        private void TryParryProjectiles()
        {
            Camera cam = Player != null ? Player.PlayerCamera : Camera.main;
            if (cam == null) return;
            Collider[] cols = Physics.OverlapSphere(cam.transform.position + cam.transform.forward * 1.9f, 2.65f, ~0, QueryTriggerInteraction.Collide);
            for (int i = 0; i < cols.Length; i++)
            {
                var parryable = cols[i].GetComponentInParent<IParryable>();
                if (parryable != null && parryable.TryParry(cam.transform.forward, gameObject))
                {
                    if (Time.time >= _nextDeflectionSound)
                    {
                        _nextDeflectionSound = Time.time + .15f;
                        StudioAudioSystem.Instance?.PlaySfx("belt_whip", .53f, 1.4f);
                    }
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(cols[i].transform.position, cam.transform.forward, 24, new Color(1f, 0.85f, 0.3f));
                    Player?.AddCameraShake(0.24f);
                    Player?.AddFovKick(2.4f);
                    Player?.TriggerHitstop(0.045f);
                    RegisterHitFeedback(true);
                }
            }
        }

        private void TryStartReload()
        {
            if (EquippedWeapon == WeaponType.MicroUzi && UziAmmo < UziMaxAmmo)
            {
                IsReloading = true;
                bool drum = GameStateManager.Instance != null && GameStateManager.Instance.HasUpgrade(Sidegrade.Drum);
                var stats = GetWeaponStats(WeaponType.MicroUzi);
                _reloadTimer = (drum ? 1.85f : 1.35f) * Mathf.Clamp(stats.ReloadTimeMultiplier, 0.45f, 2.2f);
                _reloadDuration = _reloadTimer;
                StudioAudioSystem.Instance?.PlaySfx("reload_clack", 0.82f, 0.92f);
            }
            else if (EquippedWeapon == WeaponType.SawedOff && SawedOffAmmo < SawedOffMaxAmmo)
            {
                IsReloading = true;
                var stats = GetWeaponStats(WeaponType.SawedOff);
                _reloadTimer = 1.45f * Mathf.Clamp(stats.ReloadTimeMultiplier, 0.45f, 2.2f);
                _reloadDuration = _reloadTimer;
                StudioAudioSystem.Instance?.PlaySfx("reload_clack", 0.90f, 0.78f);
            }
        }

        private void FinishReload()
        {
            IsReloading = false;
            if (EquippedWeapon == WeaponType.MicroUzi) UziAmmo = UziMaxAmmo;
            else if (EquippedWeapon == WeaponType.SawedOff) SawedOffAmmo = SawedOffMaxAmmo;
            StudioAudioSystem.Instance?.PlaySfx("reload_clack", 0.90f, 1.18f);
        }

        private void RegisterHitFeedback(bool crit)
        {
            HitmarkerAlpha = 1f;
            LastHitWasCrit = crit;
            // The white mark clears between standard Uzi shots; gold lingers through a heavy impact.
            _hitmarkerHold = crit ? .075f : .022f;
            _hitmarkerFadeRate = crit ? 6.5f : 18f;
            StudioAudioSystem.Instance?.PlaySfx("hitmarker", 0.20f, crit ? 1.06f : 1.0f);
            if (crit) Player?.TriggerHitstop(0.038f);
        }

        // FirstPersonGripPose owns the slot stance. Move both grips inside
        // that slot, not the slot itself: its Update runs after this animation.
        private void PoseCaptureNet(float cast, float settle)
        {
            var grip = NetGrips[NetGripNumber - 1];
            // Preserve each stance at the desk instead of snapping all four to
            // the same fist. Frame the forearm inside narrow viewports as well.
            var cam = Player ? Player.PlayerCamera : null;
            float width = cam && cam.pixelHeight > 0
                ? Mathf.Clamp(cam.pixelWidth * (9f / 16f) / cam.pixelHeight, .75f, 1f) : 1f;
            float aside = Mathf.SmoothStep(0f, 1f, _netAside);
            var palm = Vector3.Lerp(grip.Palm, new Vector3(.435f, -.071f, .637f), .58f * aside);
            palm.x *= width;
            var angles = grip.Angles;
            angles.x = Mathf.Lerp(angles.x, -26f, .3f * aside);
            angles.y = Mathf.Lerp(angles.y, 44f * width, .68f * aside);
            angles.z = Mathf.Lerp(angles.z, 16f, .12f * aside);

            // Turn the wrist into the scoop. A full stroke must have the same
            // reach and aim even from the reading pose or on a 4:3 viewport.
            palm = Vector3.Lerp(palm, new Vector3(.079f, -.072f, .633f), cast)
                 + new Vector3(.005f, -.013f, -.007f) * settle;
            angles = Vector3.Lerp(angles, new Vector3(-36f, -17f, .48f * grip.Angles.z - 5f), cast);
            var orientation = Quaternion.Euler(angles + Vector3.right * (2f * settle));
            var position = palm - orientation * NetPalm;
            _netHands.SetLocalPositionAndRotation(position, orientation);
            if (_netBody)
            {
                var shaft = orientation * grip.Mount;
                _netBody.SetLocalPositionAndRotation(palm - shaft * grip.Handle, shaft);
            }
            if (!_netFreeHand) return;

            // Counterbalance the scoop at the wrist. Both arms still receive
            // the common gait, mouse lag, draw and wall-clearance transforms.
            var wrist = new Vector3(-.328f, -.247f, .492f) + new Vector3(.045f, .091f, .040f) * cast;
            var freeRotation = Quaternion.Euler(12f - 14f * cast, 13f + 9f * cast, -24f + 11f * cast);
            var toHands = Quaternion.Inverse(orientation);
            var freePosition = wrist - freeRotation * new Vector3(-.18f, -.16f, .52f);
            _netFreeHand.SetLocalPositionAndRotation(toHands * (freePosition - position), toHands * freeRotation);
        }

        private Vector3 ViewmodelRestPosition(WeaponType weapon)
        {
            return _slotUsesGlbHands.TryGetValue(weapon, out bool glb) && glb
                ? new Vector3(0f, -0.107f, -0.175f) : _fallbackAnchorRestPos;
        }

        private void SetViewmodelPose(Vector3 restPos, Vector3 offset, Quaternion rotation)
        {
            if (_drawAnimT > 0f)
            {
                // Tuck from the actual outgoing pose, including when another switch interrupts the lift.
                float progress = 1f - _drawAnimT;
                float tuck = Mathf.SmoothStep(0f, 1f, progress / DrawTuckEnd);
                float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(DrawTuckEnd, .80f, progress));
                float settle = lift * Mathf.SmoothStep(0f, 1f, (1f - progress) / .20f);
                float dip = tuck * (1f - lift);
                offset = Vector3.Lerp(_drawStartOffset, offset, tuck)
                    + new Vector3(.018f, -.15f, -.035f) * dip + Vector3.up * (.009f * settle);
                rotation = Quaternion.Slerp(_drawStartRotation, rotation, tuck)
                    * Quaternion.Euler(13f * dip - 1.6f * settle, 0f, -6f * dip);
            }
            ViewmodelAnchor.localPosition = restPos + offset;
            ViewmodelAnchor.localRotation = rotation;
        }

        private void UpdateViewmodelPose(float dt)
        {
            if (ViewmodelAnchor == null) return;
            bool reading = EquippedWeapon == WeaponType.CaptureNet && Player &&
                Player.CurrentInteractable != null && !string.IsNullOrEmpty(Player.CurrentPromptText);
            _netAside = Mathf.MoveTowards(_netAside, reading ? 1f : 0f, dt / (reading ? .28f : .42f));
            _drawAnimT = Mathf.MoveTowards(_drawAnimT, 0f, dt / DrawDuration);
            if (_visibleWeapon != EquippedWeapon)
            {
                if (_drawAnimT > 1f - DrawTuckEnd)
                {
                    SetViewmodelPose(ViewmodelRestPosition(_visibleWeapon), Vector3.zero, Quaternion.identity);
                    return;
                }
                ShowEquippedViewmodel();
            }
            Vector3 restPos = ViewmodelRestPosition(EquippedWeapon);

            // Velocity-driven walk/sprint bob + idle breathing sway
            float horizSpeed = Player != null ? Player.HorizontalSpeed : 0f;
            bool grounded = Player == null || Player.IsGrounded;
            bool moving = grounded && horizSpeed > 0.25f;
            if (moving)
            {
                _walkBobPhase += dt * (Player != null && Player.IsSprinting ? 13.0f : 8.8f);
            }
            float targetBobWeight = moving ? Mathf.Clamp01(horizSpeed / 5.5f) : 0f;
            _walkBobWeight = Mathf.Lerp(_walkBobWeight, targetBobWeight, 1f - Mathf.Exp(-10f * dt));

            float idleX = Mathf.Sin(Time.time * 2.1f) * 0.0045f * (1f - _walkBobWeight * 0.6f);
            float idleY = Mathf.Cos(Time.time * 4.2f) * 0.0025f * (1f - _walkBobWeight * 0.6f);
            float walkX = Mathf.Cos(_walkBobPhase * 0.5f) * 0.018f * _walkBobWeight;
            float walkY = -Mathf.Abs(Mathf.Sin(_walkBobPhase * 0.5f)) * 0.016f * _walkBobWeight;

            // Mouse delta is per rendered frame. Tune against a 60 Hz sample, not the current FPS.
            if (dt > 0f && Time.unscaledDeltaTime > 0f)
            {
                Vector2 lookStep = GameInput.MouseDelta / (60f * Time.unscaledDeltaTime);
                Vector2 targetLag = new Vector2(
                    Mathf.Clamp(-lookStep.x * 0.0045f, -0.032f, 0.032f),
                    Mathf.Clamp(-lookStep.y * 0.0038f, -0.026f, 0.026f));
                _mouseLag = Vector2.Lerp(_mouseLag, targetLag, 1f - Mathf.Exp(-16f * dt));
            }

            float swayX = idleX + walkX + _mouseLag.x;
            float swayY = idleY + walkY + _mouseLag.y;
            // Stay slightly off the sight line while the action cycles. Only the ball-lightning
            // overclock locks on heat: ordinary thermal contact never shows a false lockout.
            float unavailable = EquippedWeapon == WeaponType.SolderingIron && !_ballLightningEquipped
                ? 0f : Mathf.SmoothStep(0f, 1f, EquippedCooldown / .16f) * (1f - _swingAnimT);
            if (EquippedWeapon == WeaponType.SolderingIron && _ballLightningEquipped && SolderingHeat > BallLightningHeatLimit)
            {
                float heat = Mathf.InverseLerp(BallLightningHeatLimit, BallLightningHeatLimit + 6f, SolderingHeat);
                unavailable = Mathf.Max(unavailable, Mathf.Lerp(.5f, 1f, heat));
            }
            float actionPitch = 4f * unavailable;
            float actionRoll = 7f * unavailable;

            float lagPitch = _mouseLag.y * 170f;
            float lagYaw = _mouseLag.x * -220f;
            float lagRoll = _mouseLag.x * 165f + Mathf.Cos(_walkBobPhase * 0.5f) * 1.4f * _walkBobWeight;

            if (EquippedWeapon == WeaponType.BareHands)
            {
                var gsmCarry = GameStateManager.Instance;
                bool carryingHandsHidden = (gsmCarry != null && gsmCarry.CarriedCoder != null && !gsmCarry.HasUpgrade(Sidegrade.CarryHarness))
                    || (Player != null && (Player.IsDowned || Player.CarriedPartner != null));
                if (carryingHandsHidden)
                {
                    ViewmodelAnchor.localPosition = restPos + new Vector3(0f, -0.42f, -0.25f);
                    ViewmodelAnchor.localRotation = Quaternion.identity;
                    return;
                }
                // Accelerate into the contact frame, then retract quickly without moving the hit window.
                float jab = _swingAnimT > PunchContactRemaining
                    ? (1f - _swingAnimT) / (1f - PunchContactRemaining)
                    : _swingAnimT / PunchContactRemaining;
                jab *= jab;
                float side = _punchLeftNext ? -1f : 1f;
                Vector3 jabOffset = new Vector3(side * 0.055f * jab, 0.032f * jab, 0.19f * jab);
                SetViewmodelPose(restPos, new Vector3(swayX, swayY, 0f) + jabOffset,
                    Quaternion.Euler(-8f * jab + actionPitch + lagPitch, side * 9f * jab + lagYaw, side * -14f * jab + actionRoll + lagRoll));
                return;
            }

            if (EquippedWeapon == WeaponType.Belt)
            {
                // Clean 3-phase FPS belt whip: keep hand + cuff anchored inside bottom-right (NEVER expose sleeve cutoff!),
                // while the leather belt itself whips forward & diagonally across the crosshair from the palm pivot!
                float u = 1f - Mathf.Clamp01(_swingAnimT); // 0 at start of swing -> 1 at end
                Vector3 beltPosOff = Vector3.zero;
                Vector3 beltRotOff = Vector3.zero;
                Vector3 strapRotOff = Vector3.zero;
                float whipStretch = 1f;
                if (_swingAnimT > 0.001f)
                {
                    if (u < 0.12f)
                    {
                        // Phase 1: Windup up-right (hand rises cleanly, cuff stays off-screen bottom-right)
                        float k = Mathf.SmoothStep(0f, 1f, u / 0.12f);
                        beltPosOff = new Vector3(0.055f * k, 0.075f * k, -0.030f * k);
                        beltRotOff = new Vector3(-16f * k, 9f * k, -14f * k);
                        strapRotOff = new Vector3(-26f * k, 12f * k, -22f * k);
                    }
                    else if (u < 1f - BeltContactRemaining)
                    {
                        // Phase 2: Snappy diagonal whip crack — hand stays high & clean in frame, belt lashes across center!
                        float k = (u - 0.12f) / (1f - BeltContactRemaining - .12f);
                        k *= k;
                        beltPosOff = Vector3.Lerp(new Vector3(0.055f, 0.075f, -0.030f), new Vector3(-0.085f, 0.035f, 0.035f), k);
                        beltRotOff = Vector3.Lerp(new Vector3(-16f, 9f, -14f), new Vector3(12f, -20f, 24f), k);
                        strapRotOff = Vector3.Lerp(new Vector3(-26f, 12f, -22f), new Vector3(54f, -28f, 46f), k);
                        whipStretch = 1f + Mathf.Sin(k * Mathf.PI) * 0.45f;
                    }
                    else
                    {
                        // Phase 3: Springy recovery back to natural bottom-right ready grip
                        float k = Mathf.SmoothStep(0f, 1f, 1f - _swingAnimT / BeltContactRemaining);
                        beltPosOff = Vector3.Lerp(new Vector3(-0.085f, 0.035f, 0.035f), Vector3.zero, k);
                        beltRotOff = Vector3.Lerp(new Vector3(12f, -20f, 24f), Vector3.zero, k);
                        strapRotOff = Vector3.Lerp(new Vector3(54f, -28f, 46f), Vector3.zero, k);
                    }
                }

                float parryRoll = _parryWindowTimer > 0f ? 22f : 0f;
                // Keep the first view of the lift and the conversation clear. Drawing a
                // swing or parrying always wins; the swing timing and hit tests stay intact.
                var shift = GameStateManager.Instance;
                bool usingBelt = _swingAnimT > .001f || _parryWindowTimer > 0f;
                if (usingBelt) _beltRaiseUntil = Time.time + 2.4f;
                bool approach = shift && shift.CurrentFloor == 1 && !shift.WestUnlocked &&
                    !shift.HasElevatorKeycard && !shift.IsFloor2Unlocked && !shift.HasSolderingIron &&
                    Time.time >= _beltRaiseUntil;
                _beltEase = Mathf.MoveTowards(_beltEase, approach ? 1f : 0f, dt / (usingBelt ? .065f : .32f));
                float tuck = Mathf.SmoothStep(0f, 1f, _beltEase);
                beltPosOff += new Vector3(.045f, -.34f, -.028f) * tuck;
                beltRotOff += new Vector3(12f, 4f, -7f) * tuck;
                SetViewmodelPose(restPos, new Vector3(swayX, swayY, 0f) + beltPosOff, Quaternion.Euler(
                    beltRotOff.x + actionPitch + lagPitch,
                    beltRotOff.y + lagYaw,
                    beltRotOff.z + actionRoll + lagRoll + parryRoll));

                if (_beltWeaponTransform != null)
                {
                    float idleStrapSway = Mathf.Sin(Time.time * 3.4f) * 3.5f + walkX * 180f;
                    _beltWeaponTransform.localRotation = _beltWeaponRestRot * Quaternion.Euler(strapRotOff.x, strapRotOff.y, idleStrapSway + strapRotOff.z);
                    _beltWeaponTransform.localScale = new Vector3(_beltWeaponRestScale.x, _beltWeaponRestScale.y, _beltWeaponRestScale.z * whipStretch);
                }
                return;
            }

            // Instant kick, quick release, one small counterstroke before settling exactly at rest.
            float release = 1f - _swingAnimT;
            float kick = _swingAnimT * _swingAnimT * (1f - 4f * release * release);
            Vector3 offset = Vector3.zero;
            Vector3 turn = Vector3.zero;
            switch (EquippedWeapon)
            {
                case WeaponType.CaptureNet:
                    if (_netHands)
                    {
                        // Fast reach, slower return. Both ends are at rest, including
                        // the first frame; never teleport the elbow on button-down.
                        const float reach = .32f;
                        float cast = release < reach
                            ? Mathf.SmoothStep(0f, 1f, release / reach)
                            : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(reach, 1f, release));
                        float settle = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.66f, 1f, release));
                        PoseCaptureNet(cast, settle);
                    }
                    break;
                case WeaponType.MicroUzi:
                    offset = new Vector3(0f, .009f, -.042f) * kick;
                    turn = new Vector3(-5f, 0f, 2f) * kick;
                    break;
                case WeaponType.SawedOff:
                    offset = new Vector3(0f, .022f, -.095f) * kick;
                    turn = new Vector3(-13f, -2f, -3f) * kick;
                    break;
                case WeaponType.SolderingIron:
                    // The held iron stays planted; only its optional ball-lightning discharge kicks.
                    offset = Vector3.back * (.04f * kick);
                    turn = new Vector3(-6f, 0f, 3f) * kick;
                    break;
            }

            if (IsReloading) AddReloadPose(ref offset, ref turn);
            SetViewmodelPose(restPos, new Vector3(swayX, swayY, 0f) + offset,
                Quaternion.Euler(new Vector3(actionPitch + lagPitch, lagYaw, actionRoll + lagRoll) + turn));
        }

        private void AddReloadPose(ref Vector3 offset, ref Vector3 turn)
        {
            float progress = 1f - Mathf.Clamp01(_reloadTimer / _reloadDuration);
            float lowered = Mathf.SmoothStep(0f, 1f, progress / .17f)
                * Mathf.SmoothStep(0f, 1f, (1f - progress) / .24f);
            if (EquippedWeapon == WeaponType.MicroUzi)
            {
                // Cant the magazine well inward, slap the magazine home, then rack only if empty.
                float seat = ReloadBeat(progress, .32f, .52f, .69f);
                float rack = UziAmmo == 0 ? ReloadBeat(progress, .66f, .78f, .91f) : 0f;
                offset += new Vector3(-.035f, -.105f, -.035f) * lowered
                    + Vector3.up * (.038f * seat) + Vector3.back * (.033f * rack);
                turn += new Vector3(3f * lowered - 4f * seat + 5f * rack, -5f * lowered, -15f * lowered);
            }
            else
            {
                // Tip the breech into view; each missing shell gets its own insertion beat.
                float insert = ReloadBeat(progress, .47f, .59f, .72f);
                if (SawedOffAmmo == 0) insert += ReloadBeat(progress, .20f, .30f, .42f);
                float close = ReloadBeat(progress, .74f, .85f, 1f);
                offset += new Vector3(.022f, -.095f, -.05f) * lowered
                    + new Vector3(0f, .022f, .024f) * insert + Vector3.up * (.034f * close);
                turn += new Vector3(16f * lowered - 3f * insert - 11f * close, 3f * lowered, -9f * lowered);
            }
        }

        private static float ReloadBeat(float progress, float start, float peak, float end)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, peak, progress))
                * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(end, peak, progress));
        }

        public void SetSwingAnimForShowcase(float remaining01)
        {
            _drawAnimT = 0f;
            _swingAnimT = Mathf.Clamp01(remaining01);
            UpdateViewmodelPose(0f);
        }

        public string GetAmmoDisplayString()
        {
            return EquippedWeapon switch
            {
                WeaponType.MicroUzi => $"{UziAmmo} / {UziMaxAmmo}",
                WeaponType.SawedOff => $"{SawedOffAmmo} / {SawedOffMaxAmmo}",
                WeaponType.SolderingIron => $"{Mathf.RoundToInt(SolderingHeat)}%",
                _ => string.Empty
            };
        }
    }
}
