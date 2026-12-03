using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Core;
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
        private readonly List<Material> _skinMaterials = new List<Material>();
        private readonly Dictionary<WeaponType, bool> _slotUsesGlbHands = new Dictionary<WeaponType, bool>();
        private Transform _solderTipAnchor;
        private SolderContactVFX _solderSmoke;
        private Component _solderContactTarget;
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
        private FirstPersonViewmodelCamera _viewmodelPresentation;

        private float _attackCooldown;
        private float _reloadTimer;
        private Transform _beltWeaponTransform;
        private Quaternion _beltWeaponRestRot = Quaternion.identity;
        private Vector3 _beltWeaponRestScale = Vector3.one;
        private float _swingAnimT;
        private float _drawAnimT;
        private float _walkBobPhase;
        private float _walkBobWeight;
        private Vector2 _mouseLag;
        private float _parryWindowTimer;
        private bool _punchLeftNext;
        private bool _wasCarrying;
        private WeaponType _weaponBeforeCarry = WeaponType.Belt;
        private WeaponType _lastNonBareWeapon = WeaponType.Belt;
        private readonly Vector3 _fallbackAnchorRestPos = new Vector3(0.24f, -0.24f, 0.48f);

        public event Action<WeaponType> OnWeaponEquipped;
        public event Action<WeaponType, Vector3, Vector3> OnWeaponFired;

        public int UziMaxAmmo => GameStateManager.Instance != null && GameStateManager.Instance.HasUpgrade(Sidegrade.Drum) ? 50 : 30;
        public const int SawedOffMaxAmmo = 2;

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

        private void OnDisable() => StopSolderContact();

        private void OnDestroy()
        {
            StopSolderContact();
            if (Instance == this) Instance = null;
            foreach (var material in _skinMaterials)
            {
                if (Application.isPlaying) Destroy(material);
                else DestroyImmediate(material);
            }
            GameAppearance.OnAppearanceChanged -= HandleAppearanceChanged;
            var gsm = GameStateManager.Instance;
            if (gsm != null)
            {
                gsm.OnScreenChanged -= SetScreenVisibility;
                gsm.OnWeaponUnlocked -= HandleWeaponUnlocked;
                gsm.OnEconomyChanged -= RefreshEquippedSkin;
            }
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
            Equip(WeaponType.Belt);
            HandleAppearanceChanged(GameAppearance.Current);
        }

        private void SetScreenVisibility(GameScreen screen)
        {
            if (screen != GameScreen.Playing) StopSolderContact();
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
                        _skinMaterials.Add(skin);
                    }
                    renderer.sharedMaterials = materials;
                }
            }
            if (type == WeaponType.MicroUzi && hasGlbHands)
            {
                foreach (Transform part in handsObj.GetComponentsInChildren<Transform>(true))
                    if (part.name == "Left") part.gameObject.SetActive(false);
            }

            if (weaponObj != null)
            {
                // Calibrate weapon local transform to sit accurately inside the fps_hands_* grip (baked GLB palm space, Unity +X right)
                ApplyCalibratedWeaponTransform(weaponObj.transform, type, hasGlbHands);
            }

            if (hasGlbHands && (type == WeaponType.MicroUzi || type == WeaponType.CaptureNet))
            {
                bool uzi = type == WeaponType.MicroUzi;
                Vector3 grip = uzi ? new Vector3(.180f, -.177f, .659f) : new Vector3(.157f, -.15f, .59f);
                slot.transform.localRotation = Quaternion.Euler(-5f, uzi ? -27f : -24f, -6f);
                slot.transform.localPosition = grip - slot.transform.localRotation * grip + Vector3.up * .025f;
            }

            // Keep the low-ready silhouette clear of the centered inventory at both supported aspect ratios.
            if (hasGlbHands)
            {
                if (type == WeaponType.MicroUzi) slot.transform.localPosition += Vector3.right * .10f;
                else if (type == WeaponType.SawedOff) slot.transform.localPosition += Vector3.right * .19f;
                else if (type == WeaponType.CaptureNet)
                {
                    slot.transform.localPosition += Vector3.right * .035f;
                    var freeHand = handsObj.transform.Find("Left");
                    if (freeHand) freeHand.localPosition += Vector3.left * .10f;
                }
            }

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
                if (weaponObj != null)
                {
                    // Heat only the chisel and solder bead; leave the handle and shaft intact.
                    foreach (var renderer in weaponObj.GetComponentsInChildren<MeshRenderer>())
                    {
                        var materials = renderer.sharedMaterials;
                        for (int i = 0; i < materials.Length; i++)
                            if (materials[i].name == "Forged copper" || materials[i].name == "POS-61")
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
                case WeaponType.CaptureNet:
                    palm = new Vector3(0.157f, -0.15f, 0.59f);
                    handle = new Vector3(0.015f, -0.017f, 0.006f);
                    angles = new Vector3(8f, -12f, 0f);
                    scale = 1f;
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

        private static void BuildFallbackViewmodelGeometry(Transform parent, WeaponType type, Color accent)
        {
            var sleeve = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sleeve.name = "BlazerSleeve";
            sleeve.transform.SetParent(parent, false);
            sleeve.transform.localPosition = new Vector3(0.06f, -0.14f, -0.20f);
            sleeve.transform.localScale = new Vector3(0.11f, 0.11f, 0.34f);
            sleeve.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.OutfitColor, 0.08f, 0.32f);
            sleeve.GetComponent<Renderer>().material.name = "blazer_sleeve_mat";

            var hand = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hand.name = "FpsHand";
            hand.transform.SetParent(parent, false);
            hand.transform.localPosition = new Vector3(0.04f, -0.10f, 0.02f);
            hand.transform.localScale = new Vector3(0.08f, 0.07f, 0.11f);
            hand.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.SkinColor, 0.02f, 0.25f);
            hand.GetComponent<Renderer>().material.name = "fps_hand_skin_mat";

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
            body.GetComponent<Renderer>().material = mat;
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

        public void Equip(WeaponType weapon)
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && !gsm.HasWeapon(weapon) && weapon != WeaponType.BareHands) return;

            bool changed = EquippedWeapon != weapon;
            if (changed) StopSolderContact();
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
                _drawAnimT = 1f;
                _swingAnimT = 0f;
            }
            IsReloading = false;
            _reloadTimer = 0f;

            foreach (var kv in _viewmodels)
            {
                if (kv.Value != null) kv.Value.SetActive(kv.Key == weapon);
            }

            RefreshEquippedSkin();
            OnWeaponEquipped?.Invoke(weapon);
        }

        public void RestoreWeaponAfterCarry()
        {
            _wasCarrying = false;
            var gsm = GameStateManager.Instance;
            WeaponType restore = (gsm != null && gsm.HasWeapon(_weaponBeforeCarry) && _weaponBeforeCarry != WeaponType.BareHands)
                ? _weaponBeforeCarry
                : WeaponType.Belt;
            Equip(restore);
        }

        public void RestoreSavedWeapon(WeaponType weapon, int uziAmmo, int shotgunAmmo, float heat)
        {
            Equip(weapon);
            UziAmmo = Mathf.Clamp(uziAmmo, 0, UziMaxAmmo);
            SawedOffAmmo = Mathf.Clamp(shotgunAmmo, 0, SawedOffMaxAmmo);
            SolderingHeat = Mathf.Clamp(heat, 0f, 100f);
            _attackCooldown = 0f;
            _wasCarrying = false;
            _weaponBeforeCarry = weapon;
            HitmarkerAlpha = 0f;
        }

        private void RefreshEquippedSkin()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !_viewmodels.TryGetValue(EquippedWeapon, out var root) || root == null) return;
            int skinId = gsm.EquippedWeaponSkins[(int)EquippedWeapon];
            var belt = EquippedWeapon == WeaponType.Belt ? root.transform.Find("weapon_belt_90s") : null;
            if (skinId < 0 || skinId >= GameStateManager.WeaponSkinSwatches.Length || (skinId == 0 && !belt)) return;

            Color tint = GameStateManager.WeaponSkinSwatches[skinId];
            foreach (var r in (belt ? belt : root.transform).GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.materials)
                {
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("skin") || n.Contains("hand") || n.Contains("blazer") || n.Contains("sleeve")) continue;
                    if (skinId == 0)
                    {
                        // Lift the dark cognac midtones under the floor's exposure; leave brass at authored gain.
                        tint = n.Contains("leather") ? new Color(2.7f, 2.35f, 1.95f, 1f) : Color.white;
                    }
                    if (m.HasProperty("baseColorFactor")) m.SetVector("baseColorFactor", tint);
                    if (m.HasProperty("diffuseFactor")) m.SetVector("diffuseFactor", tint);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", tint);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
                }
            }
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing)
            { StopSolderContact(); return; }

            float dt = Time.deltaTime;
            _attackCooldown = Mathf.Max(0f, _attackCooldown - dt);
            _parryWindowTimer = Mathf.Max(0f, _parryWindowTimer - dt);
            HitmarkerAlpha = Mathf.Max(0f, HitmarkerAlpha - dt * 3.8f);
            SolderingHeat = Mathf.Max(0f, SolderingHeat - dt * (gsm.HasUpgrade(Sidegrade.Tape) ? 26f : 16f));

            if (_parryWindowTimer > 0f && EquippedWeapon == WeaponType.Belt)
            {
                TryParryProjectiles();
            }

            if (IsReloading)
            {
                _reloadTimer -= dt;
                if (_reloadTimer <= 0f)
                {
                    FinishReload();
                }
            }

            HandleWeaponSwitching(gsm);
            HandleCombatInput(gsm);
            UpdateViewmodelPose(dt);
        }

        private void HandleWeaponSwitching(GameStateManager gsm)
        {
            bool carryingBareForced = (gsm.CarriedCoder != null && !gsm.HasUpgrade(Sidegrade.CarryHarness))
                || (Player != null && (Player.IsDowned || Player.CarriedPartner != null));
            if (carryingBareForced)
            {
                if (!_wasCarrying)
                {
                    _wasCarrying = true;
                    if (EquippedWeapon != WeaponType.BareHands)
                    {
                        _weaponBeforeCarry = EquippedWeapon;
                    }
                }
                if (EquippedWeapon != WeaponType.BareHands) Equip(WeaponType.BareHands);
                return;
            }
            else if (_wasCarrying)
            {
                _wasCarrying = false;
                WeaponType restore = gsm.HasWeapon(_weaponBeforeCarry) ? _weaponBeforeCarry : WeaponType.Belt;
                Equip(restore);
            }

            if (GameInput.GetKeyDown(KeyCode.Alpha0) || GameInput.GetKeyDown(KeyCode.Keypad0))
            {
                SelectedHotbarSlot = -1;
                Equip(WeaponType.BareHands);
            }
            else if (GameInput.GetKeyDown(KeyCode.Alpha1) || GameInput.GetKeyDown(KeyCode.Keypad1))
                TrySelectWeaponSlot(gsm, WeaponType.CaptureNet);
            else if (GameInput.GetKeyDown(KeyCode.Alpha2) || GameInput.GetKeyDown(KeyCode.Keypad2))
                TrySelectWeaponSlot(gsm, WeaponType.Belt);
            else if (GameInput.GetKeyDown(KeyCode.Alpha3) || GameInput.GetKeyDown(KeyCode.Keypad3))
                TrySelectWeaponSlot(gsm, WeaponType.SolderingIron);
            else if (GameInput.GetKeyDown(KeyCode.Alpha4) || GameInput.GetKeyDown(KeyCode.Keypad4))
                TrySelectWeaponSlot(gsm, WeaponType.MicroUzi);
            else if (GameInput.GetKeyDown(KeyCode.Alpha5) || GameInput.GetKeyDown(KeyCode.Keypad5))
                TrySelectWeaponSlot(gsm, WeaponType.SawedOff);
            else if (GameInput.GetKeyDown(KeyCode.Q))
                QuickToggleWeapon(gsm);

            float scroll = GameInput.MouseScrollY;
            if (Mathf.Abs(scroll) > 0.1f)
            {
                int dir = scroll > 0f ? 1 : -1;
                int slot = SelectedHotbarSlot < 0 ? 0 : SelectedHotbarSlot;
                slot = (slot + dir + 5) % 5;
                TrySelectWeaponSlot(gsm, (WeaponType)(slot + 1));
            }
        }

        private void TrySelectWeaponSlot(GameStateManager gsm, WeaponType weapon)
        {
            int slotIdx = Mathf.Clamp((int)weapon - 1, 0, 4);
            SelectedHotbarSlot = slotIdx;

            if (weapon == WeaponType.BareHands || gsm.HasWeapon(weapon))
            {
                Equip(weapon);
                return;
            }

            // Empty inventory slot: switch cleanly to Bare Hands (fists ready!) with zero shop-price spam!
            Equip(WeaponType.BareHands);
        }

        private void QuickToggleWeapon(GameStateManager gsm)
        {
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
                Equip(EquippedWeapon == WeaponType.BareHands ? singleNonBare : WeaponType.BareHands);
                return;
            }

            if (_lastNonBareWeapon != EquippedWeapon &&
                _lastNonBareWeapon != WeaponType.BareHands &&
                gsm.HasWeapon(_lastNonBareWeapon))
            {
                Equip(_lastNonBareWeapon);
                return;
            }

            int start = EquippedWeapon == WeaponType.BareHands ? 0 : (int)EquippedWeapon;
            for (int step = 1; step <= 5; step++)
            {
                int idx = 1 + ((start - 1 + step + 5) % 5);
                WeaponType cand = (WeaponType)idx;
                if (cand != EquippedWeapon && gsm.HasWeapon(cand))
                {
                    Equip(cand);
                    return;
                }
            }
        }

        private void HandleCombatInput(GameStateManager gsm)
        {
            if (Player == null || Player.IsDowned || Player.Health <= 0f || Player.CarriedPartner != null)
            { StopSolderContact(); return; }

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
                _swingAnimT = 1f;
                StudioAudioSystem.Instance?.PlaySfx("belt_whip", 0.7f, 1.25f);
                TryParryProjectiles();
            }

            if (EquippedWeapon == WeaponType.SolderingIron)
            {
                if (GameInput.GetMouseButton(0) && !IsReloading && Player.isActiveAndEnabled)
                    TickSolderContact(gsm, Time.deltaTime);
                else StopSolderContact();
                return;
            }
            StopSolderContact();

            bool primaryInput = EquippedWeapon == WeaponType.MicroUzi
                ? GameInput.GetMouseButton(0)
                : GameInput.GetMouseButtonDown(0);

            if (primaryInput && _attackCooldown <= 0f && !IsReloading)
            {
                ExecutePrimaryAttack(gsm);
            }
        }

        private void ExecutePrimaryAttack(GameStateManager gsm)
        {
            Camera cam = Player != null ? Player.PlayerCamera : Camera.main;
            if (cam == null) return;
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
            _punchLeftNext = !_punchLeftNext;
            _attackCooldown = 0.26f;
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("fist_punch", 0.72f, UnityEngine.Random.Range(0.92f, 1.08f));

            const float range = 2.45f;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.22f, forward, range, ~0, QueryTriggerInteraction.Ignore);
            RaycastHit bestHit = default;
            float bestDist = float.PositiveInfinity;
            IDamageable bestDmg = null;

            for (int i = 0; i < hits.Length; i++)
            {
                var h = hits[i];
                if (h.collider == null) continue;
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
                    bool applied = bestDmg.ApplyDamage(new DamageInfo
                    {
                        Amount = 1f,
                        EgoBreakMultiplier = 1.25f,
                        ArmorPiercing = 1f,
                        Kind = DamageKind.Belt,
                        HitPoint = hitPoint,
                        HitDirection = forward,
                        Instigator = gameObject
                    });
                    if (applied)
                    {
                        RegisterHitFeedback(false);
                        Player?.AddCameraShake(0.11f);
                        Player?.AddFovKick(1.1f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPoint, hitNormal, 7, new Color(1f, 0.90f, 0.72f));
                    }
                }
                else
                {
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPoint, hitNormal, 4, new Color(0.92f, 0.90f, 0.85f));
                }
            }

            Player?.AddRecoil(0.55f, _punchLeftNext ? -0.45f : 0.45f);
            OnWeaponFired?.Invoke(WeaponType.BareHands, origin, forward);
        }

        private void FireCaptureNet(GameStateManager gsm, Vector3 origin, Vector3 forward)
        {
            _attackCooldown = 0.36f;
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.85f, 1.15f);

            float mult = gsm.HasUpgrade(Sidegrade.NetPro90s) ? 3f : (gsm.HasUpgrade(Sidegrade.NetReinforced) ? 2f : 1f);
            bool hitAny = PerformMeleeConeHit(origin, forward, 3.35f, 54f, new DamageInfo
            {
                Amount = 18f * mult,
                EgoBreakMultiplier = 2.2f * mult,
                ArmorPiercing = 0.25f,
                Kind = DamageKind.Net,
                Instigator = gameObject
            });
            if (hitAny)
            {
                Player?.AddCameraShake(0.09f);
                Player?.AddFovKick(0.9f);
            }
            OnWeaponFired?.Invoke(WeaponType.CaptureNet, origin, forward);
        }

        private void FireBeltWhip(GameStateManager gsm, Vector3 origin, Vector3 forward, Vector3 right)
        {
            _attackCooldown = 0.40f;
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("belt_whip", 0.95f, UnityEngine.Random.Range(0.94f, 1.08f));
            CombatJuiceVFX.Instance?.SpawnBeltWhipTrail(origin + forward * 0.45f, forward, right, 2.25f);
            CombatJuiceVFX.Instance?.SpawnImpactSparks(origin + forward * 1.85f - Vector3.up * 0.1f, -forward, 14, new Color(1f, 0.80f, 0.32f));
            TryParryProjectiles();

            float arcDeg = gsm.HasUpgrade(Sidegrade.DirectorBelt) ? 68f : 44f;
            bool hitAny = PerformMeleeConeHit(origin, forward, 3.45f, arcDeg, new DamageInfo
            {
                Amount = 26f,
                EgoBreakMultiplier = 3.0f,
                ArmorPiercing = 0.35f,
                Kind = DamageKind.Belt,
                Instigator = gameObject
            });
            if (CheckCoopFriendlyFire(origin, forward, 3.45f, arcDeg, WeaponType.Belt))
            {
                hitAny = true;
            }
            if (hitAny)
            {
                Player?.AddCameraShake(0.16f);
                Player?.AddFovKick(1.6f);
            }
            Player?.AddRecoil(1.4f, UnityEngine.Random.Range(-0.8f, 0.8f));
            OnWeaponFired?.Invoke(WeaponType.Belt, origin, forward);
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

        private void TickSolderContact(GameStateManager gsm, float dt)
        {
            Camera cam = Player ? Player.PlayerCamera : null;
            if (!cam || !_solderTipAnchor || dt <= 0f || float.IsNaN(dt) || float.IsInfinity(dt))
            { StopSolderContact(); return; }
            SolderHeating = true;
            SolderContactActive = false;
            _swingAnimT = 0f;
            SolderingHeat = Mathf.Min(100f, SolderingHeat + dt * (gsm.HasUpgrade(Sidegrade.Tape) ? 28f : 18f) / .46f);
            Vector3 origin = cam.transform.position, forward = cam.transform.forward;
            Vector3 tip = _solderTipAnchor.position;
            if (Time.time >= _solderNextFireEvent)
            {
                _solderNextFireEvent = Time.time + .2f;
                OnWeaponFired?.Invoke(WeaponType.SolderingIron, origin, forward);
            }
            // Reach follows the visible tool, with a small contact allowance. Camera
            // ray picks the nearest surface; the tip ray also rejects side obstructions.
            float reach = Mathf.Min(SolderContactReach, Mathf.Max(.25f, Vector3.Dot(tip - origin, forward) + .18f));
            SolderEffectiveReach = reach;
            if (!Player.WorldRay(new Ray(origin, forward), reach, out RaycastHit hit, QueryTriggerInteraction.Ignore) ||
                Vector3.Distance(tip, hit.point) > .45f)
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
            // laser nodes), once per sustained physical contact, without ranged arcs.
            if (electrifiable != null && SolderEnvironmentStep(ref _solderEnvironmentSeconds, ref _solderEnvironmentActivated, dt))
                electrifiable.Electrify(6.5f);
            if (damageable == null) { _solderContactSeconds = 0f; return; }
            float amount = SolderDamageStep(ref _solderContactSeconds, dt);
            if (amount <= 0f) return;
            bool applied = damageable.ApplyDamage(new DamageInfo
            {
                Amount = amount,
                EgoBreakMultiplier = 1.8f * (gsm.HasUpgrade(Sidegrade.Tape) ? 1.45f : 1f),
                ArmorPiercing = 1f,
                Kind = DamageKind.SolderingIron,
                HitPoint = hit.point,
                HitDirection = forward,
                Instigator = gameObject
            });
            if (applied)
            {
                SolderDamageApplications++;
                SolderAppliedDamage += amount;
                HitmarkerAlpha = Mathf.Max(HitmarkerAlpha, .35f);
                LastHitWasCrit = false; // No per-tick hitstop, beep, recoil, or electrical burst.
            }
        }

        private void FireMicroUzi(Vector3 origin, Vector3 forward, Vector3 right)
        {
            if (UziAmmo <= 0)
            {
                TryStartReload();
                return;
            }

            UziAmmo--;
            _attackCooldown = 0.082f;
            _swingAnimT = 0.45f;
            StudioAudioSystem.Instance?.PlaySfx("uzi_shot", 0.85f, UnityEngine.Random.Range(0.985f, 1.015f));

            Vector3 spread = (forward + right * UnityEngine.Random.Range(-0.022f, 0.022f) + Vector3.up * UnityEngine.Random.Range(-0.022f, 0.022f)).normalized;
            Vector3 muzzle = origin + right * 0.24f - Vector3.up * 0.12f + forward * 0.82f;
            Vector3 end = origin + spread * 46f;

            if (Player.WorldRay(new Ray(origin,spread),46f,out RaycastHit hit,QueryTriggerInteraction.Ignore))
            {
                end = hit.point;
                SurfaceImpact(hit,10);
                var dmg = hit.collider.GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    bool applied = dmg.ApplyDamage(new DamageInfo
                    {
                        Amount = 22f,
                        EgoBreakMultiplier = 1.15f,
                        ArmorPiercing = 0.75f,
                        Kind = DamageKind.Bullet,
                        HitPoint = hit.point,
                        HitDirection = spread,
                        Instigator = gameObject
                    });
                    if (applied) RegisterHitFeedback(false);
                }
            }

            CombatJuiceVFX.Instance?.SpawnMuzzleFlash(muzzle, forward, 0.9f, false);
            CombatJuiceVFX.Instance?.SpawnBulletTracer(muzzle, end, 0.032f, 0.065f);
            CombatJuiceVFX.Instance?.SpawnShellCasing(muzzle + right * 0.08f, right * 2.4f + Vector3.up * 1.6f);
            Player?.AddRecoil(0.9f, UnityEngine.Random.Range(-0.55f, 0.55f));
            Player?.AddCameraShake(0.065f);
            Player?.AddFovKick(0.85f);
            GameStateManager.Instance.SecurityLevel = Mathf.Min(100, GameStateManager.Instance.SecurityLevel + 1);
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

            SawedOffAmmo--;
            _attackCooldown = 0.56f;
            _swingAnimT = 1f;
            StudioAudioSystem.Instance?.PlaySfx("shotgun_blast", 1.0f, UnityEngine.Random.Range(0.985f, 1.015f));

            bool salt = gsm.HasUpgrade(Sidegrade.Salt);
            bool negotiator = gsm.HasUpgrade(Sidegrade.Negotiator);
            float perPellet = (150f / 8f) * (negotiator ? 1.4f : (salt ? 0.55f : 1f));
            float egoMult = salt ? 3.4f : 1.45f;
            float armorPierce = negotiator ? 1.0f : (salt ? 0.25f : 0.85f);

            Vector3 muzzle = origin + right * 0.22f - Vector3.up * 0.12f + forward * 0.85f;
            bool anyHit = false;

            CombatJuiceVFX.Instance?.SpawnMuzzleFlash(muzzle, forward, 1.25f, true);
            CombatJuiceVFX.Instance?.SpawnShockwaveRing(origin + forward * 1.4f - Vector3.up * 0.3f, 4.2f, 0.26f);

            for (int p = 0; p < 8; p++)
            {
                Vector3 dir = (forward + right * UnityEngine.Random.Range(-0.075f, 0.075f) + Vector3.up * UnityEngine.Random.Range(-0.055f, 0.055f)).normalized;
                Vector3 end = origin + dir * 28f;
                if (Player.WorldRay(new Ray(origin,dir),28f,out RaycastHit hit,QueryTriggerInteraction.Ignore))
                {
                    end = hit.point;
                    SurfaceImpact(hit,7);
                    var dmg = hit.collider.GetComponentInParent<IDamageable>();
                    if (dmg != null)
                    {
                        if (dmg.ApplyDamage(new DamageInfo
                        {
                            Amount = perPellet,
                            EgoBreakMultiplier = egoMult,
                            ArmorPiercing = armorPierce,
                            Kind = DamageKind.Shotgun,
                            HitPoint = hit.point,
                            HitDirection = dir,
                            Instigator = gameObject
                        }))
                        {
                            anyHit = true;
                        }
                    }
                }
                CombatJuiceVFX.Instance?.SpawnBulletTracer(muzzle, end, 0.04f, 0.085f);
            }

            if (anyHit) RegisterHitFeedback(true);
            CombatJuiceVFX.Instance?.SpawnShellCasing(muzzle + right * 0.1f, right * 2.1f + Vector3.up * 1.9f);
            Player?.AddRecoil(5.2f, UnityEngine.Random.Range(-1.4f, 1.4f));
            Player?.AddCameraShake(0.45f);
            Player?.AddFovKick(4.2f);
            GameStateManager.Instance.SecurityLevel = Mathf.Min(100, GameStateManager.Instance.SecurityLevel + 5);
            OnWeaponFired?.Invoke(WeaponType.SawedOff, origin, forward);

            if (SawedOffAmmo <= 0) TryStartReload();
        }

        private static void SurfaceImpact(RaycastHit hit,int count)
        {
            var surface=hit.collider.GetComponentInParent<Renderer>();
            var material=surface ? surface.sharedMaterial : null;
            var label=material ? material.name.ToLowerInvariant() : hit.collider.name.ToLowerInvariant();
            if(label.Contains("wood") || label.Contains("walnut") || label.Contains("concrete") || label.Contains("plaster"))
                HowToVibeCoder.Entities.BossOrdnance.PropImpact(hit.point,false);
            else CombatJuiceVFX.Instance?.SpawnImpactSparks(hit.point,hit.normal,count);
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

        private bool PerformMeleeConeHit(Vector3 origin, Vector3 forward, float range, float halfAngleDeg, DamageInfo baseDamage)
        {
            Collider[] cols = Physics.OverlapSphere(origin + forward * (range * 0.55f), range * 0.72f);
            var hitSet = new HashSet<IDamageable>();
            float cosThresh = Mathf.Cos(halfAngleDeg * Mathf.Deg2Rad);
            bool anyApplied = false;

            for (int i = 0; i < cols.Length; i++)
            {
                var dmg = cols[i].GetComponentInParent<IDamageable>();
                if (dmg == null || !hitSet.Add(dmg)) continue;

                Vector3 targetCenter = cols[i].bounds.center;
                Vector3 toTarget = (targetCenter - origin);
                float dist = toTarget.magnitude;
                if (dist > range || dist < 0.01f) continue;

                Vector3 dir = toTarget / dist;
                if (Vector3.Dot(forward, dir) < cosThresh) continue;

                // Never hit targets through solid office walls!
                if (IsBlockedByWall(origin, targetCenter, cols[i], dmg)) continue;

                var info = baseDamage;
                info.HitPoint = cols[i].ClosestPoint(origin);
                info.HitDirection = dir;
                if (dmg.ApplyDamage(info))
                {
                    anyApplied = true;
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(info.HitPoint, -dir, 18, new Color(1f, 0.82f, 0.35f));
                    RegisterHitFeedback(baseDamage.Kind == DamageKind.Belt);
                }
            }
            return anyApplied;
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

            Collider[] cols = Physics.OverlapSphere(origin + forward * (range * 0.55f), range * 0.72f);
            for (int i = 0; i < cols.Length; i++)
            {
                var col = cols[i];
                if (col == null) continue;
                var partner = col.GetComponentInParent<RemotePartnerAvatar>();
                if (partner == null || partner.IsCarriedByLocal || !hitPartners.Add(partner)) continue;

                Vector3 targetCenter = col.bounds.center;
                Vector3 toTarget = targetCenter - origin;
                float dist = toTarget.magnitude;
                if (dist > range || dist < 0.01f) continue;

                Vector3 dir = toTarget / dist;
                if (Vector3.Dot(forward, dir) < cosThresh) continue;
                if (IsBlockedByWall(origin, targetCenter, col, null)) continue;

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

            CombatJuiceVFX.Instance?.SpawnImpactSparks(hitPoint, -pushDir, 20, new Color(1f, 0.82f, 0.32f));
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.95f, 1.15f);

            partner.TriggerFriendlyFireFlinch(pushDir);
            coop.BroadcastFriendlyFire(partner.PlayerId, pushDir * 8.5f + Vector3.up * 3.2f, (int)weapon);
            RegisterHitFeedback(false);
            Player?.AddCameraShake(0.14f);
            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.FormatT("Дружественный шлепок по {0}!", "Comedy friendly-fire on {0}!", partner.DisplayName),
                2.0f);
        }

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
                    StudioAudioSystem.Instance?.PlaySfx("belt_whip", 1f, 1.4f);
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
                _reloadTimer = drum ? 1.85f : 1.35f;
                StudioAudioSystem.Instance?.PlaySfx("reload_clack", 0.82f, 0.92f);
            }
            else if (EquippedWeapon == WeaponType.SawedOff && SawedOffAmmo < SawedOffMaxAmmo)
            {
                IsReloading = true;
                _reloadTimer = 1.45f;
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
            StudioAudioSystem.Instance?.PlaySfx("hitmarker", 0.20f, crit ? 1.06f : 1.0f);
            if (crit) Player?.TriggerHitstop(0.038f);
        }

        private void UpdateViewmodelPose(float dt)
        {
            if (ViewmodelAnchor == null) return;
            _swingAnimT = Mathf.Max(0f, _swingAnimT - dt * 4.6f);
            _drawAnimT = Mathf.MoveTowards(_drawAnimT, 0f, dt / 0.20f);

            bool usesGlb = _slotUsesGlbHands.TryGetValue(EquippedWeapon, out bool glb) && glb;
            Vector3 restPos = usesGlb ? new Vector3(0f, -0.107f, -0.175f) : _fallbackAnchorRestPos;

            // Smooth draw slide-in animation
            float drawEase = _drawAnimT * _drawAnimT * (3f - 2f * _drawAnimT);
            float drawY = -0.22f * drawEase;
            float drawPitch = 18f * drawEase;
            float drawRoll = -8f * drawEase;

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

            // Mouse-look weapon lag/sway
            Vector2 mouseDelta = GameInput.MouseDelta;
            Vector2 targetLag = new Vector2(
                Mathf.Clamp(-mouseDelta.x * 0.0045f, -0.032f, 0.032f),
                Mathf.Clamp(-mouseDelta.y * 0.0038f, -0.026f, 0.026f));
            _mouseLag = Vector2.Lerp(_mouseLag, targetLag, 1f - Mathf.Exp(-11f * dt));

            float swayX = idleX + walkX + _mouseLag.x;
            float swayY = idleY + walkY + _mouseLag.y + drawY;
            float reloadDip = IsReloading ? -0.18f * Mathf.Sin(Mathf.Clamp01(_reloadTimer) * Mathf.PI) : 0f;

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
                float jab = Mathf.Sin(_swingAnimT * Mathf.PI);
                float side = _punchLeftNext ? -1f : 1f;
                Vector3 jabOffset = new Vector3(side * 0.055f * jab, 0.032f * jab, 0.19f * jab);
                ViewmodelAnchor.localPosition = restPos + new Vector3(swayX, swayY + reloadDip, 0f) + jabOffset;
                ViewmodelAnchor.localRotation = Quaternion.Euler(-8f * jab + drawPitch + lagPitch, side * 9f * jab + lagYaw, side * -14f * jab + drawRoll + lagRoll);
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
                    if (u < 0.30f)
                    {
                        // Phase 1: Windup up-right (hand rises cleanly, cuff stays off-screen bottom-right)
                        float k = Mathf.SmoothStep(0f, 1f, u / 0.30f);
                        beltPosOff = new Vector3(0.055f * k, 0.075f * k, -0.030f * k);
                        beltRotOff = new Vector3(-16f * k, 9f * k, -14f * k);
                        strapRotOff = new Vector3(-26f * k, 12f * k, -22f * k);
                    }
                    else if (u < 0.68f)
                    {
                        // Phase 2: Snappy diagonal whip crack — hand stays high & clean in frame, belt lashes across center!
                        float k = Mathf.SmoothStep(0f, 1f, (u - 0.30f) / 0.38f);
                        beltPosOff = Vector3.Lerp(new Vector3(0.055f, 0.075f, -0.030f), new Vector3(-0.085f, 0.035f, 0.035f), k);
                        beltRotOff = Vector3.Lerp(new Vector3(-16f, 9f, -14f), new Vector3(12f, -20f, 24f), k);
                        strapRotOff = Vector3.Lerp(new Vector3(-26f, 12f, -22f), new Vector3(54f, -28f, 46f), k);
                        whipStretch = 1f + Mathf.Sin(k * Mathf.PI) * 0.45f;
                    }
                    else
                    {
                        // Phase 3: Springy recovery back to natural bottom-right ready grip
                        float k = Mathf.SmoothStep(0f, 1f, (u - 0.68f) / 0.32f);
                        beltPosOff = Vector3.Lerp(new Vector3(-0.085f, 0.035f, 0.035f), Vector3.zero, k);
                        beltRotOff = Vector3.Lerp(new Vector3(12f, -20f, 24f), Vector3.zero, k);
                        strapRotOff = Vector3.Lerp(new Vector3(54f, -28f, 46f), Vector3.zero, k);
                    }
                }

                float parryRoll = _parryWindowTimer > 0f ? 22f : 0f;
                ViewmodelAnchor.localPosition = restPos + new Vector3(swayX, swayY + reloadDip, 0f) + beltPosOff;
                ViewmodelAnchor.localRotation = Quaternion.Euler(
                    beltRotOff.x + drawPitch + lagPitch,
                    beltRotOff.y + lagYaw,
                    beltRotOff.z + drawRoll + lagRoll + parryRoll);

                if (_beltWeaponTransform != null)
                {
                    float idleStrapSway = Mathf.Sin(Time.time * 3.4f) * 3.5f + walkX * 180f;
                    _beltWeaponTransform.localRotation = _beltWeaponRestRot * Quaternion.Euler(strapRotOff.x, strapRotOff.y, idleStrapSway + strapRotOff.z);
                    _beltWeaponTransform.localScale = new Vector3(_beltWeaponRestScale.x, _beltWeaponRestScale.y, _beltWeaponRestScale.z * whipStretch);
                }
                return;
            }

            float kickZ = -0.065f * _swingAnimT;
            float swingPitch = -16f * Mathf.Sin(_swingAnimT * Mathf.PI);
            float parryRollDefault = _parryWindowTimer > 0f && EquippedWeapon == WeaponType.Belt ? 24f : 0f;

            ViewmodelAnchor.localPosition = restPos + new Vector3(swayX, swayY + reloadDip, kickZ);
            ViewmodelAnchor.localRotation = Quaternion.Euler(swingPitch + drawPitch + lagPitch, _swingAnimT * -8f + lagYaw, drawRoll + lagRoll + parryRollDefault);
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
