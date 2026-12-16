using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HowToVibeCoder.Player
{
    /// <summary>
    /// Live 360-degree rotatable 3D Character Wardrobe Atelier stage (1998 Moscow Tailor Salon):
    /// - Showcases Hero90s_Unity (grounded at Y=0, facing +Z toward camera) on the LEFT half of the viewport
    ///   while keeping the RIGHT half clear for the Wardrobe UI panel.
    /// - Sculpted burgundy-velvet & brushed-brass circular plinth + Art-Deco fluted walnut salon backdrop.
    /// - Three-point URP studio lighting (warm key, cool fill, brass rim) + URP Post-Processing & SMAA.
    /// - Perfect Socket_Hat & Socket_Eyewear alignment matching hero_mpfb_meta.json.
    /// - Live skin/blazer/eye/eyewear/hat swapping, mouse drag & [A]/[D] turntable rotation, [R] randomize, [Esc] save.
    /// </summary>
    public sealed partial class CharacterWardrobeStage : MonoBehaviour
    {
        public static CharacterWardrobeStage Instance { get; private set; }

        [Header("Stage References")]
        public Camera WardrobeCamera;
        public Texture2D FloorMarbleTexture;
        public Transform TurntableRoot;
        public GameObject HeroModelInstance;
        public Transform SocketHat;
        public Transform SocketEyewear;

        [Header("Turntable Settings")]
        public float DragSensitivity = 0.55f;
        public float KeyRotateSpeed = 115f;

        private GameObject _activeHatInstance;
        private GameObject _activeEyewearInstance;
        private string _mountedHatName;
        private string _mountedEyewearName;
        private bool _runtimeHeroRefreshAttempted;
        private GameAppearance _displayedAppearance;

        // Live 3D weapon skin showcase on the left Atelier stage
        private struct CachedWeaponMat
        {
            public Material Mat;
            public string LowerName;
            public Color OrigBaseColor;
            public Color OrigColor;
            public Vector4 OrigBaseFactor;
            public Vector4 OrigDiffuseFactor;
            public float OrigMetallic;
            public bool HasBaseColor;
            public bool HasColor;
            public bool HasBaseFactor;
            public bool HasDiffuseFactor;
            public bool HasMetallic;
        }

        private Transform _weaponShowcaseRoot;
        private GameObject _activeWeaponModel;
        private WeaponType _previewWeapon = WeaponType.BareHands;
        private int _previewSkinId = -1;
        private bool _showingWeaponPreview;
        private readonly List<CachedWeaponMat> _weaponMatCache = new List<CachedWeaponMat>();

        // Slight heroic 3/4 turn toward camera & right panel (Hero natively faces +Z)
        private const float PresentationYaw = -18f;
        private float _yawDeg = PresentationYaw;
        private float _heroYaw = PresentationYaw;
        private float _yawVel;
        private bool _dragging;
        private Vector2 _lastMousePos;
        private GameScreen _returnScreen = GameScreen.MainMenu;
        private GameStateManager _screenManager;
        private Camera _suppressedGameplayCamera;
        private bool _initialized;
        private bool _studioAmbientActive;
        private Color _floorSky, _floorEquator, _floorGround;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (_initialized || Instance != this) return;
            BuildStageIfNeeded();
            _initialized = true;
            BindStage();
        }

        private void OnEnable()
        {
            if (_initialized) BindStage();
        }

        private void BindStage()
        {
            RefreshHeroAppearance(GameAppearance.Current);
            _screenManager = GameStateManager.Instance;
            if (_screenManager != null)
            {
                _screenManager.OnScreenChanged += HandleScreenChanged;
                HandleScreenChanged(_screenManager.CurrentScreen);
            }
            GameAppearance.OnAppearanceChanged += RefreshHeroAppearance;
        }

        private void OnDisable()
        {
            if (!_initialized) return;
            SetStageView(false);
            _dragging = false;
            _yawVel = 0f;
            GameAppearance.OnAppearanceChanged -= RefreshHeroAppearance;
            if (_screenManager != null) _screenManager.OnScreenChanged -= HandleScreenChanged;
            _screenManager = null;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void BuildStageIfNeeded()
        {
            if (TurntableRoot == null)
            {
                var existingTt = transform.Find("TurntableRoot");
                if (existingTt != null)
                {
                    TurntableRoot = existingTt;
                }
                else
                {
                    var tt = new GameObject("TurntableRoot");
                    tt.transform.SetParent(transform, false);
                    tt.transform.localPosition = Vector3.zero;
                    TurntableRoot = tt.transform;
                }
            }

            if (Application.isPlaying) FitPortraitStudio();
            else if (transform.Find("TailorSalonArchitecture") == null) BuildTailorSalonArchitecture();

            // Camera faces -Z: key from screen left, fill across the face, rim behind the far shoulder.
            ConfigureStudioLight("StudioLight_Key", new Vector3(1.80f, 2.50f, 2.20f), new Color(1f, .96f, .91f), 7.8f, 5.9f, 56f);
            ConfigureStudioLight("StudioLight_Fill", new Vector3(-2.20f, 1.70f, 2.10f), new Color(.83f, .91f, 1f), 3.6f, 5.5f, 68f);
            ConfigureStudioLight("StudioLight_Rim", new Vector3(-1.30f, 2.30f, -1.50f), new Color(1f, .86f, .67f), 5.8f, 4.6f, 64f);
            var oldBounce = transform.Find("StudioLight_FloorBounce");
            if (oldBounce != null) oldBounce.gameObject.SetActive(false);

            ConfigureWardrobeCamera();

            // Menu and shift both own a studio, but the high-detail character
            // page is only used when the dressing room is actually opened.
            if (PreviewPending)
            {
                if (HeroModelInstance != null) HeroModelInstance.SetActive(false);
                return;
            }
            BuildPreview();
        }

        private bool PreviewPending => Application.isPlaying && !_runtimeHeroRefreshAttempted;

        private void BuildPreview()
        {
            // Scene builders serialize a detached preview hierarchy. Resolve the
            // current registry model once per runtime stage, even when that baked
            // preview is non-null after an imported hero has been replaced.
            if (Application.isPlaying && !_runtimeHeroRefreshAttempted)
            {
                _runtimeHeroRefreshAttempted = true;
                RefreshCanonicalHeroFromRegistry();
            }

            if (HeroModelInstance == null)
            {
                HeroModelInstance = RuntimeModelLoader.TryInstantiateModel("Hero", "Hero90s_Unity", TurntableRoot)
                    ?? RuntimeModelLoader.TryInstantiateModel("Characters", "char_partner_90s", TurntableRoot);

                if (HeroModelInstance == null)
                {
                    HeroModelInstance = BuildCleanProceduralHeroStandIn(TurntableRoot);
                }
                else
                {
                    HeroModelInstance.transform.localPosition = Vector3.zero;
                    HeroModelInstance.transform.localRotation = Quaternion.identity;
                    HeroModelInstance.transform.localScale = Vector3.one;
                    foreach (var c in HeroModelInstance.GetComponentsInChildren<Collider>(true))
                    {
                        DestroyImmediateSafe(c);
                    }
                }
            }

            if (TurntableRoot != null)
            {
                TurntableRoot.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);
            }

            ResolveAccessorySockets();
        }

        /// <summary>
        /// Replaces only the wardrobe hero from the standalone-safe registry.
        /// Camera, studio, turntable and live cosmetic instances remain intact.
        /// Can also refresh a baked scene preview without rebuilding the floor.
        /// </summary>
        public bool RefreshCanonicalHeroFromRegistry()
        {
            if (TurntableRoot == null) return false;
            var prefab = GameAssetRegistry.Instance?.GetModel("Hero", "Hero90s_Unity");
            if (prefab == null || prefab.GetComponentInChildren<Renderer>(true) == null)
            {
                Debug.LogWarning("[CharacterWardrobeStage] Canonical hero is unavailable; retaining the existing preview.");
                return false;
            }

            var previous = HeroModelInstance;
            bool wasActive = previous == null || previous.activeSelf;
            var appearance = (_displayedAppearance ?? GameAppearance.Current).Clone();
            var replacement = Instantiate(prefab, TurntableRoot);
            replacement.name = "Hero90s_Unity";
            replacement.SetActive(false);
            replacement.transform.localPosition = Vector3.zero;
            replacement.transform.localRotation = Quaternion.identity;
            replacement.transform.localScale = Vector3.one;
            foreach (var c in replacement.GetComponentsInChildren<Collider>(true))
                DestroyImmediateSafe(c);

            HeroModelInstance = replacement;
            SocketHat = null;
            SocketEyewear = null;
            ResolveAccessorySockets();
            if (_activeHatInstance != null)
                _activeHatInstance.transform.SetParent(SocketHat, false);
            if (_activeEyewearInstance != null)
                _activeEyewearInstance.transform.SetParent(SocketEyewear, false);
            RefreshHeroAppearance(appearance);

            if (previous != null)
            {
                previous.SetActive(false);
                DestroyImmediateSafe(previous);
            }
            BindPortraitBones();
            replacement.SetActive(wasActive);
            return true;
        }

        private void BuildTailorSalonArchitecture()
        {
            var arch = new GameObject("TailorSalonArchitecture");
            arch.transform.SetParent(transform, false);

            var burgundyMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(104, 22, 36, 255), 0.04f, 0.24f);
            var brassMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(194, 154, 82, 255), 0.88f, 0.72f);
            var darkBronzeMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(78, 58, 36, 255), 0.80f, 0.55f);
            var walnutMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(54, 34, 24, 255), 0.08f, 0.36f);
            var darkWalnutMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(36, 22, 16, 255), 0.08f, 0.30f);
            var floorMarbleMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(180,182,194,255), 0.05f, 0.64f);
            floorMarbleMat.SetTexture("_BaseMap", FloorMarbleTexture);
            floorMarbleMat.SetTextureScale("_BaseMap", new Vector2(4f, 3f));
            floorMarbleMat.SetFloat("_EnvironmentReflections", 0f);
            floorMarbleMat.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            var warmCoveMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(255, 226, 174, 255), 0.05f, 0.4f, new Color(2.8f, 2.0f, 1.15f));

            // Studio floor slab
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, "SalonMarbleFloor", new Vector3(0f, -0.17f, 0f), new Vector3(11f, 0.12f, 9f), floorMarbleMat);

            // Burgundy velvet circular plinth (top surface sits cleanly at Y = 0.000m!)
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cylinder, "WardrobePlinth", new Vector3(0f, -0.055f, 0f), new Vector3(1.88f, 0.055f, 1.88f), burgundyMat);
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cylinder, "WardrobePlinthBrassRim", new Vector3(0f, -0.072f, 0f), new Vector3(1.98f, 0.048f, 1.98f), brassMat);
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cylinder, "WardrobePlinthBaseStep", new Vector3(0f, -0.105f, 0f), new Vector3(2.26f, 0.025f, 2.26f), darkBronzeMat);

            // Art-Deco Walnut Tailor Salon Backdrop Wall (Z = -2.25m)
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, "SalonBackWall", new Vector3(0f, 1.95f, -2.35f), new Vector3(9.4f, 4.4f, 0.22f), darkWalnutMat);

            // Fluted walnut vertical pilasters + brushed-brass inlay strips
            for (int i = -6; i <= 6; i++)
            {
                float x = i * 0.62f;
                CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, $"WalnutFlute_{i}", new Vector3(x, 1.95f, -2.20f), new Vector3(0.38f, 3.9f, 0.12f), walnutMat);
                if (Mathf.Abs(i) == 2 || Mathf.Abs(i) == 4)
                {
                    CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, $"BrassInlay_{i}", new Vector3(x, 1.95f, -2.13f), new Vector3(0.045f, 3.85f, 0.04f), brassMat);
                }
            }

            // Stepped Art-Deco Brass Cornice & Warm Backlit Cove Strip
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, "SalonUpperCornice", new Vector3(0f, 3.35f, -2.12f), new Vector3(8.8f, 0.14f, 0.24f), brassMat);
            // Return the raised molding at the flutes; leave the portrait bay clear of the crown.
            foreach (int side in new[] { -1, 1 })
                CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, $"SalonPictureRail_{side}", new Vector3(side * 2.82f, 2.08f, -2.14f), new Vector3(3.16f, 0.06f, 0.16f), brassMat);
            CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, "SalonBacklitCove", new Vector3(0f, 3.24f, -2.14f), new Vector3(5.6f, 0.035f, 0.06f), warmCoveMat);

            // Side angled salon wings so turning camera never sees void
            var wingL = CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, "SalonWingL", new Vector3(-4.2f, 1.95f, -0.3f), new Vector3(0.22f, 4.4f, 5.2f), darkWalnutMat);
            wingL.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
            var wingR = CreateSalonPrimitive(arch.transform, PrimitiveType.Cube, "SalonWingR", new Vector3(4.2f, 1.95f, -0.3f), new Vector3(0.22f, 4.4f, 5.2f), darkWalnutMat);
            wingR.transform.localRotation = Quaternion.Euler(0f, -14f, 0f);
        }

        private static GameObject CreateSalonPrimitive(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediateSafe(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private void ConfigureWardrobeCamera()
        {
            if (WardrobeCamera == null)
            {
                var existingCam = transform.Find("WardrobeCamera");
                if (existingCam != null)
                {
                    WardrobeCamera = existingCam.GetComponent<Camera>();
                }
            }

            if (WardrobeCamera == null)
            {
                var camGo = new GameObject("WardrobeCamera");
                camGo.transform.SetParent(transform, false);
                WardrobeCamera = camGo.AddComponent<Camera>();
            }

            // Camera faces -Z (yaw = 180°), so camera.right = -X and camera.left = +X.
            // Keep the entire turntable and the tallest fitted crown in the
            // portrait bay. Do not pan or reframe when cycling accessories.
            WardrobeCamera.transform.localPosition = new Vector3(-.79f, 1.10f, 3.15f);
            WardrobeCamera.transform.localRotation = Quaternion.Euler(1.75f, 180f, 0f);
            WardrobeCamera.fieldOfView = 40.5f;
            WardrobeCamera.nearClipPlane = 0.08f;
            WardrobeCamera.farClipPlane = 40f;
            WardrobeCamera.clearFlags = CameraClearFlags.SolidColor;
            WardrobeCamera.backgroundColor = new Color32(20, 14, 14, 255);
            WardrobeCamera.depth = 10f;
            WardrobeCamera.enabled = Application.isPlaying && isActiveAndEnabled && GameStateManager.Instance?.CurrentScreen == GameScreen.Wardrobe;

            var urpCam = WardrobeCamera.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = WardrobeCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        private void ConfigureStudioLight(string label, Vector3 localPos, Color col, float intensity, float range, float coneAngle)
        {
            var mount = transform.Find(label);
            if (mount == null)
            {
                mount = new GameObject(label).transform;
                mount.SetParent(transform, false);
            }
            mount.localPosition = localPos;
            mount.localRotation = Quaternion.LookRotation(new Vector3(0f, 1.28f, 0f) - localPos);
            var l = mount.GetComponent<Light>();
            if (l == null) l = mount.gameObject.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = coneAngle;
            l.innerSpotAngle = coneAngle * 0.72f;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = label == "StudioLight_Key" ? LightShadows.Soft : LightShadows.None;
            l.shadowStrength = .72f;
            l.shadowBias = .045f;
            l.shadowNormalBias = .14f;
        }

        private void ResolveAccessorySockets()
        {
            if (HeroModelInstance == null) return;

            if (SocketHat == null)
            {
                SocketHat = FindChildRecursive(HeroModelInstance.transform, "Socket_Hat");
                if (SocketHat == null)
                {
                    var hatGo = new GameObject("Socket_Hat");
                    hatGo.transform.SetParent(HeroModelInstance.transform, false);
                    hatGo.transform.localPosition = new Vector3(0f, 1.675f, -0.009f);
                    SocketHat = hatGo.transform;
                }
            }

            if (SocketEyewear == null)
            {
                SocketEyewear = FindChildRecursive(HeroModelInstance.transform, "Socket_Eyewear");
                if (SocketEyewear == null)
                {
                    var eyeGo = new GameObject("Socket_Eyewear");
                    eyeGo.transform.SetParent(HeroModelInstance.transform, false);
                    eyeGo.transform.localPosition = new Vector3(0f, 1.595f, 0.109f);
                    SocketEyewear = eyeGo.transform;
                }
            }
        }

        private static Transform FindChildRecursive(Transform root, string exactName)
        {
            if (root == null) return null;
            if (root.name == exactName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), exactName);
                if (found != null) return found;
            }
            return null;
        }

        private static GameObject BuildCleanProceduralHeroStandIn(Transform parent)
        {
            var hero = new GameObject("Hero90s_StandIn");
            hero.transform.SetParent(parent, false);

            var legs = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            legs.name = "Trousers";
            legs.transform.SetParent(hero.transform, false);
            legs.transform.localPosition = new Vector3(0f, 0.50f, 0f);
            legs.transform.localScale = new Vector3(0.36f, 0.52f, 0.24f);
            DestroyImmediateSafe(legs.GetComponent<Collider>());
            legs.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(28, 30, 36, 255), 0.05f, 0.25f);

            var blazer = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blazer.name = "BlazerTorso";
            blazer.transform.SetParent(hero.transform, false);
            blazer.transform.localPosition = new Vector3(0f, 1.12f, 0f);
            blazer.transform.localScale = new Vector3(0.46f, 0.56f, 0.26f);
            DestroyImmediateSafe(blazer.GetComponent<Collider>());
            var blazerMat = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.OutfitColor, 0f, 0.30f);
            blazerMat.name = "blazer_main_mat";
            blazer.GetComponent<Renderer>().material = blazerMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "HeadSkin";
            head.transform.SetParent(hero.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.56f, 0f);
            head.transform.localScale = new Vector3(0.22f, 0.26f, 0.23f);
            DestroyImmediateSafe(head.GetComponent<Collider>());
            var skinMat = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.SkinColor, 0f, 0.42f);
            skinMat.name = "head_skin_mat";
            head.GetComponent<Renderer>().material = skinMat;

            return hero;
        }

        private static void DestroyImmediateSafe(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        private void SetStudioAmbient(bool active)
        {
            if (active == _studioAmbientActive) return;
            if (active)
            {
                _floorSky = RenderSettings.ambientSkyColor;
                _floorEquator = RenderSettings.ambientEquatorColor;
                _floorGround = RenderSettings.ambientGroundColor;
            }
            RenderSettings.ambientSkyColor = active ? new Color(.56f, .59f, .65f) : _floorSky;
            RenderSettings.ambientEquatorColor = active ? new Color(.40f, .38f, .36f) : _floorEquator;
            RenderSettings.ambientGroundColor = active ? new Color(.26f, .22f, .20f) : _floorGround;
            _studioAmbientActive = active;
        }

        private void SetStageView(bool active)
        {
            SetStudioAmbient(active);
            if (WardrobeCamera != null) WardrobeCamera.enabled = active;

            if (active)
            {
                var player = PlayerFPSController.Instance;
                var camera = player != null ? player.PlayerCamera : null;
                if (_suppressedGameplayCamera == null && camera != null && camera.enabled)
                {
                    _suppressedGameplayCamera = camera;
                    camera.enabled = false;
                }
            }
            else if (_suppressedGameplayCamera != null)
            {
                _suppressedGameplayCamera.enabled = true;
                _suppressedGameplayCamera = null;
            }
        }

        private void HandleScreenChanged(GameScreen screen)
        {
            bool active = screen == GameScreen.Wardrobe;
            var gsm = GameStateManager.Instance;
            if (active && gsm != null && gsm.PreviousScreen != GameScreen.Wardrobe)
                _returnScreen = gsm.PreviousScreen == GameScreen.Pause ? GameScreen.Pause
                    : gsm.HasStartedShift && gsm.PreviousScreen != GameScreen.MainMenu ? GameScreen.Playing : GameScreen.MainMenu;
            if (active && PreviewPending)
            {
                BuildPreview();
                ShowHeroPreview();
            }
            SetStageView(active);
            if (active)
            {
                RefreshHeroAppearance(GameAppearance.Current);
            }
            else
            {
                ShowHeroPreview();
                _dragging = false;
                _yawVel = 0f;
            }
        }

        private void SetPreviewYaw(float yaw)
        {
            _yawDeg = _portraitYaw = yaw;
            _turnFollow = 0f;
            _leftCuff?.Stop();
            _rightCuff?.Stop();
            _dragging = false;
            _yawVel = 0f;
            if (TurntableRoot != null) TurntableRoot.localRotation = Quaternion.Euler(0f, yaw, 0f);
        }

        public void ShowHeroPreview()
        {
            if (_showingWeaponPreview)
                SetPreviewYaw(_heroYaw);
            _showingWeaponPreview = false;
            if (_weaponShowcaseRoot != null) _weaponShowcaseRoot.gameObject.SetActive(false);
            if (HeroModelInstance != null && !PreviewPending) HeroModelInstance.SetActive(true);
        }

        public void ShowWeaponPreview(WeaponType weapon, int skinId)
        {
            if (PreviewPending) return;
            if (TurntableRoot == null || WardrobeCamera == null || HeroModelInstance == null)
                BuildStageIfNeeded();
            if (weapon == WeaponType.BareHands)
            {
                ShowHeroPreview();
                return;
            }

            if (!_showingWeaponPreview)
            {
                _heroYaw = _yawDeg;
                SetPreviewYaw(PresentationYaw);
            }
            _showingWeaponPreview = true;
            if (HeroModelInstance != null) HeroModelInstance.SetActive(false);

            if (_weaponShowcaseRoot == null && TurntableRoot != null)
            {
                var existing = TurntableRoot.Find("WeaponShowcaseRoot");
                if (existing != null)
                {
                    _weaponShowcaseRoot = existing;
                }
                else
                {
                    var go = new GameObject("WeaponShowcaseRoot");
                    go.transform.SetParent(TurntableRoot, false);
                    go.transform.localPosition = new Vector3(0f, 1.04f, 0.35f);
                    go.transform.localRotation = Quaternion.identity;
                    _weaponShowcaseRoot = go.transform;
                }
            }

            if (_weaponShowcaseRoot == null) return;
            _weaponShowcaseRoot.gameObject.SetActive(true);

            if (_activeWeaponModel == null || _previewWeapon != weapon)
            {
                if (_activeWeaponModel != null) DestroyImmediateSafe(_activeWeaponModel);
                _activeWeaponModel = null;
                _weaponMatCache.Clear();
                _previewWeapon = weapon;
                _previewSkinId = -1;

                var pivot = new GameObject("WeaponShowcasePivot");
                pivot.transform.SetParent(_weaponShowcaseRoot, false);
                pivot.transform.localPosition = Vector3.zero;
                pivot.transform.localRotation = Quaternion.Euler(10f, -26f, -10f);
                pivot.transform.localScale = Vector3.one;

                string glbName = GetWeaponAssetName(weapon);
                GameObject meshObj = !string.IsNullOrEmpty(glbName)
                    ? RuntimeModelLoader.TryInstantiateModel("Weapons", glbName, pivot.transform)
                    : null;

                if (meshObj == null)
                {
                    meshObj = BuildProceduralWeaponStandIn(weapon, pivot.transform);
                }
                else
                {
                    meshObj.transform.localPosition = Vector3.zero;
                    meshObj.transform.localRotation = Quaternion.identity;
                    meshObj.transform.localScale = Vector3.one;
                    foreach (var c in meshObj.GetComponentsInChildren<Collider>(true))
                    {
                        DestroyImmediateSafe(c);
                    }
                }

                // Normalize scale & recenter bounds so every weapon fills the Atelier showcase cleanly
                NormalizeWeaponShowcaseTransform(pivot.transform, meshObj.transform);
                CacheWeaponMaterials(meshObj);
                _activeWeaponModel = pivot;
            }

            if (_previewSkinId != skinId)
            {
                _previewSkinId = skinId;
                ApplyWeaponPreviewSkin(weapon, skinId);
            }
        }

        private static string GetWeaponAssetName(WeaponType weapon)
        {
            switch (weapon)
            {
                case WeaponType.CaptureNet: return "weapon_net_90s";
                case WeaponType.Belt: return "weapon_belt_90s";
                case WeaponType.SolderingIron: return "weapon_solder_90s";
                case WeaponType.MicroUzi: return "weapon_uzi_90s";
                case WeaponType.SawedOff: return "weapon_shotgun_90s";
                default: return null;
            }
        }

        private static GameObject BuildProceduralWeaponStandIn(WeaponType weapon, Transform parent)
        {
            var body = GameObject.CreatePrimitive(
                weapon == WeaponType.SolderingIron || weapon == WeaponType.CaptureNet
                    ? PrimitiveType.Cylinder
                    : PrimitiveType.Cube);
            body.name = "WeaponStandIn";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = weapon == WeaponType.SolderingIron || weapon == WeaponType.CaptureNet
                ? Quaternion.Euler(90f, 0f, 0f)
                : Quaternion.identity;
            body.transform.localScale = weapon switch
            {
                WeaponType.CaptureNet => new Vector3(0.08f, 0.45f, 0.08f),
                WeaponType.Belt => new Vector3(0.10f, 0.14f, 0.65f),
                WeaponType.SolderingIron => new Vector3(0.07f, 0.40f, 0.07f),
                WeaponType.MicroUzi => new Vector3(0.14f, 0.24f, 0.52f),
                WeaponType.SawedOff => new Vector3(0.14f, 0.18f, 0.72f),
                _ => Vector3.one * 0.35f
            };
            DestroyImmediateSafe(body.GetComponent<Collider>());
            body.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(new Color32(150, 140, 132, 255), 0.35f, 0.45f);
            return body;
        }

        private static void NormalizeWeaponShowcaseTransform(Transform pivot, Transform meshRoot)
        {
            var renderers = meshRoot.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }

            float maxExtent = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
            if (maxExtent > 0.001f)
            {
                float targetSize = 0.92f;
                float scale = Mathf.Clamp(targetSize / maxExtent, 0.25f, 6.0f);
                meshRoot.localScale *= scale;
            }

            // Recompute bounds after scaling and recenter mesh onto pivot origin
            renderers = meshRoot.GetComponentsInChildren<Renderer>(true);
            b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }

            Vector3 localCenter = pivot.InverseTransformPoint(b.center);
            meshRoot.localPosition -= localCenter;
        }

        private void CacheWeaponMaterials(GameObject meshObj)
        {
            if (meshObj == null) return;
            foreach (var r in meshObj.GetComponentsInChildren<Renderer>(true))
            {
                foreach (var m in r.materials)
                {
                    if (m == null) continue;
                    string lower = m.name.ToLowerInvariant();
                    if (lower.Contains("skin") || lower.Contains("hand") || lower.Contains("blazer") || lower.Contains("sleeve"))
                        continue;

                    var entry = new CachedWeaponMat
                    {
                        Mat = m,
                        LowerName = lower,
                        HasBaseColor = m.HasProperty("_BaseColor"),
                        HasColor = m.HasProperty("_Color"),
                        HasBaseFactor = m.HasProperty("baseColorFactor"),
                        HasDiffuseFactor = m.HasProperty("diffuseFactor"),
                        HasMetallic = m.HasProperty("_Metallic")
                    };
                    if (entry.HasBaseColor) entry.OrigBaseColor = m.GetColor("_BaseColor");
                    if (entry.HasColor) entry.OrigColor = m.GetColor("_Color");
                    if (entry.HasBaseFactor) entry.OrigBaseFactor = m.GetVector("baseColorFactor");
                    if (entry.HasDiffuseFactor) entry.OrigDiffuseFactor = m.GetVector("diffuseFactor");
                    if (entry.HasMetallic) entry.OrigMetallic = m.GetFloat("_Metallic");
                    _weaponMatCache.Add(entry);
                }
            }
        }

        private void ApplyWeaponPreviewSkin(WeaponType weapon, int skinId)
        {
            if (skinId < 0 || skinId >= GameStateManager.WeaponSkinSwatches.Length) return;
            Color swatchTint = GameStateManager.WeaponSkinSwatches[skinId];

            for (int i = 0; i < _weaponMatCache.Count; i++)
            {
                var c = _weaponMatCache[i];
                if (c.Mat == null) continue;

                if (skinId == 0)
                {
                    if (weapon == WeaponType.Belt)
                    {
                        Color beltCol = c.LowerName.Contains("leather") ? new Color(2.7f, 2.35f, 1.95f, 1f) : Color.white;
                        if (c.HasBaseFactor) c.Mat.SetVector("baseColorFactor", beltCol);
                        if (c.HasDiffuseFactor) c.Mat.SetVector("diffuseFactor", beltCol);
                        if (c.HasBaseColor) c.Mat.SetColor("_BaseColor", beltCol);
                        if (c.HasColor) c.Mat.SetColor("_Color", beltCol);
                    }
                    else
                    {
                        if (c.HasBaseFactor) c.Mat.SetVector("baseColorFactor", c.OrigBaseFactor);
                        if (c.HasDiffuseFactor) c.Mat.SetVector("diffuseFactor", c.OrigDiffuseFactor);
                        if (c.HasBaseColor) c.Mat.SetColor("_BaseColor", c.OrigBaseColor);
                        if (c.HasColor) c.Mat.SetColor("_Color", c.OrigColor);
                    }
                    if (c.HasMetallic) c.Mat.SetFloat("_Metallic", c.OrigMetallic);
                }
                else
                {
                    if (c.HasBaseFactor) c.Mat.SetVector("baseColorFactor", swatchTint);
                    if (c.HasDiffuseFactor) c.Mat.SetVector("diffuseFactor", swatchTint);
                    if (c.HasBaseColor) c.Mat.SetColor("_BaseColor", swatchTint);
                    if (c.HasColor) c.Mat.SetColor("_Color", swatchTint);
                    if (c.HasMetallic) c.Mat.SetFloat("_Metallic", Mathf.Max(c.OrigMetallic, 0.38f));
                }
            }
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Wardrobe) return;

            float dt = HowToVibeCoder.Core.GameStateManager.UnscaledStep;

            float keyDir = (GameInput.GetKey(KeyCode.D) || GameInput.GetKey(KeyCode.RightArrow) ? -1f : 0f) +
                           (GameInput.GetKey(KeyCode.A) || GameInput.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            _yawDeg += keyDir * KeyRotateSpeed * dt;

            Vector2 mouse = GameInput.MousePosition;
            if (GameInput.GetMouseButtonDown(0) && mouse.x < Screen.width * 0.56f)
            {
                _dragging = true;
                _lastMousePos = mouse;
                _yawVel = 0f;
            }
            if (!GameInput.GetMouseButton(0))
            {
                _dragging = false;
            }
            if (_dragging)
            {
                float dx = mouse.x - _lastMousePos.x;
                _lastMousePos = mouse;
                float dragAngle = -dx * DragSensitivity;
                _yawVel = dt > 0f ? Mathf.Clamp(dragAngle / dt, -360f, 360f) : 0f;
                _yawDeg += dragAngle;
            }
            else
            {
                const float dragFriction = 6f;
                float decay = Mathf.Exp(-dragFriction * dt);
                _yawDeg += _yawVel * (1f - decay) / dragFriction;
                _yawVel *= decay;
            }

            if (TurntableRoot != null)
            {
                if (_showingWeaponPreview && !_dragging && Mathf.Abs(keyDir) < 0.01f && Mathf.Abs(_yawVel) < 4f)
                {
                    _yawDeg += 14f * dt;
                }
                TurntableRoot.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);
                // Contacts and follow-through must sample this frame's turn.
                UpdatePortrait(dt);
            }

            if (_showingWeaponPreview && _weaponShowcaseRoot != null)
            {
                float hoverY = 1.04f + Mathf.Sin(Time.unscaledTime * 1.9f) * 0.025f;
                _weaponShowcaseRoot.localPosition = new Vector3(0f, hoverY, 0.35f);
            }

            if (GameInput.GetKeyDown(KeyCode.Escape))
            {
                SaveAndClose();
            }
        }

        public void SaveAndClose()
        {
            GameAppearance.Current.SaveToDisk();
            var gsm = GameStateManager.Instance;
            if (gsm != null)
            {
                gsm.SetScreen(gsm.HasStartedShift ? _returnScreen : GameScreen.MainMenu);
            }
        }

        // The studio hero's scanned blazer atlas encodes fabric as partly metallic;
        // keep its weave and the selected outfit's roughness, not a tinted metal reflection.
        // Face roughness is a multiplier on the scan, so its local variation survives.
        private void ApplyScannedSurfaceFinish(string nodeName, float? roughness = null)
        {
            var node = FindChildRecursive(HeroModelInstance.transform, nodeName);
            var surface = node != null ? node.GetComponentInChildren<Renderer>(true) : null;
            if (surface == null || surface.sharedMaterial == null) return;

            var material = surface.sharedMaterial;
            var finish = new MaterialPropertyBlock();
            surface.GetPropertyBlock(finish, 0);
            if (material.HasProperty("metallicFactor")) finish.SetFloat("metallicFactor", 0f);
            if (material.HasProperty("_Metallic")) finish.SetFloat("_Metallic", 0f);
            if (roughness.HasValue)
            {
                if (material.HasProperty("roughnessFactor")) finish.SetFloat("roughnessFactor", roughness.Value);
                if (material.HasProperty("_Smoothness")) finish.SetFloat("_Smoothness", 1f - roughness.Value);
            }
            surface.SetPropertyBlock(finish, 0);
        }

        public void RefreshHeroAppearance(GameAppearance appearance)
        {
            if (PreviewPending || appearance == null || HeroModelInstance == null) return;
            _displayedAppearance = appearance.Clone();
            ResolveAccessorySockets();
            appearance.ApplyWardrobeMaterialsToCharacter(HeroModelInstance, SocketHat, SocketEyewear);
            ApplyScannedSurfaceFinish("Hero90s_Blazer_4K");
            ApplyScannedSurfaceFinish("Hero90s_Trousers_4K", .87f);
            ApplyScannedSurfaceFinish("Hero90s_HeadBust_4K", .76f);
            MatchPortraitSkin(appearance);

            string desiredHat = appearance.HatAsset;
            if (_mountedHatName != desiredHat)
            {
                _mountedHatName = desiredHat;
                if (_activeHatInstance != null) DestroyImmediateSafe(_activeHatInstance);
                _activeHatInstance = null;

                if (!string.IsNullOrEmpty(desiredHat) && SocketHat != null)
                {
                    _activeHatInstance = RuntimeModelLoader.TryInstantiateModel("Cosmetics", desiredHat, SocketHat);
                    if (_activeHatInstance != null)
                    {
                        _activeHatInstance.transform.localPosition = Vector3.zero;
                        _activeHatInstance.transform.localRotation = Quaternion.identity;
                        FitHeadwear(_activeHatInstance.transform, desiredHat);
                        foreach (var c in _activeHatInstance.GetComponentsInChildren<Collider>(true)) DestroyImmediateSafe(c);
                    }
                    else
                    {
                        _activeHatInstance = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                        _activeHatInstance.transform.SetParent(SocketHat, false);
                        _activeHatInstance.transform.localScale = new Vector3(0.26f, 0.08f, 0.26f);
                        DestroyImmediateSafe(_activeHatInstance.GetComponent<Collider>());
                        _activeHatInstance.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Hats[appearance.HatIndex].Swatch);
                    }
                }
            }

            string desiredEye = appearance.EyewearAsset;
            if (_mountedEyewearName != desiredEye)
            {
                _mountedEyewearName = desiredEye;
                if (_activeEyewearInstance != null) DestroyImmediateSafe(_activeEyewearInstance);
                _activeEyewearInstance = null;

                if (!string.IsNullOrEmpty(desiredEye) && SocketEyewear != null)
                {
                    _activeEyewearInstance = RuntimeModelLoader.TryInstantiateModel("Cosmetics", desiredEye, SocketEyewear);
                    if (_activeEyewearInstance != null)
                    {
                        _activeEyewearInstance.transform.localPosition = Vector3.zero;
                        _activeEyewearInstance.transform.localRotation = Quaternion.identity;
                        if (desiredEye == "eye_aviators" || desiredEye == "eye_dealwithit")
                        {
                            _activeEyewearInstance.transform.localPosition = new Vector3(0f, 0f, -0.006f);
                            _activeEyewearInstance.transform.localScale = new Vector3(0.91f, 1f, 1f);
                        }
                        foreach (var c in _activeEyewearInstance.GetComponentsInChildren<Collider>(true)) DestroyImmediateSafe(c);
                    }
                    else
                    {
                        _activeEyewearInstance = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        _activeEyewearInstance.transform.SetParent(SocketEyewear, false);
                        _activeEyewearInstance.transform.localScale = new Vector3(0.18f, 0.045f, 0.05f);
                        DestroyImmediateSafe(_activeEyewearInstance.GetComponent<Collider>());
                        _activeEyewearInstance.GetComponent<Renderer>().material = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Eyes[appearance.EyeIndex].Swatch, 0.7f, 0.85f);
                    }
                }
            }
        }
    }
}
