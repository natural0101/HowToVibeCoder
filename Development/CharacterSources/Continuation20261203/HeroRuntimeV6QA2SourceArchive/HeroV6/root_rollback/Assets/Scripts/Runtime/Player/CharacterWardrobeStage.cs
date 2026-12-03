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
    /// - 4-point URP studio lighting (Key, Cool Fill, Brass Rim, Floor Bounce) + URP Post-Processing & SMAA.
    /// - Perfect Socket_Hat & Socket_Eyewear alignment matching hero_mpfb_meta.json.
    /// - Live skin/blazer/eye/eyewear/hat swapping, mouse drag & [A]/[D] turntable rotation, [R] randomize, [Esc] save.
    /// </summary>
    public sealed class CharacterWardrobeStage : MonoBehaviour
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

        // Slight heroic 3/4 turn toward camera & right panel (Hero natively faces +Z)
        private float _yawDeg = -18f;
        private float _yawVel;
        private bool _dragging;
        private Vector2 _lastMousePos;
        private GameScreen _returnScreen = GameScreen.MainMenu;
        private Camera _mainGameplayCamera;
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
            BuildStageIfNeeded();
            RefreshHeroAppearance(GameAppearance.Current);

            var gsm = GameStateManager.Instance;
            if (gsm != null)
            {
                gsm.OnScreenChanged += HandleScreenChanged;
                HandleScreenChanged(gsm.CurrentScreen);
            }
            GameAppearance.OnAppearanceChanged += RefreshHeroAppearance;
        }

        private void OnDestroy()
        {
            SetStudioAmbient(false);
            GameAppearance.OnAppearanceChanged -= RefreshHeroAppearance;
            if (GameStateManager.Instance != null)
            {
                GameStateManager.Instance.OnScreenChanged -= HandleScreenChanged;
            }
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

            if (transform.Find("TailorSalonArchitecture") == null)
            {
                BuildTailorSalonArchitecture();
            }

            if (transform.Find("StudioLight_Key") == null)
            {
                CreateStudioLight("StudioLight_Key", new Vector3(2.15f, 2.65f, 2.45f), new Color(1.0f, 0.91f, 0.80f), 5.9f, 8f, false);
                CreateStudioLight("StudioLight_Fill", new Vector3(-2.55f, 2.05f, 2.25f), new Color(0.74f, 0.85f, 1.0f), 5.6f, 11f, false);
                CreateStudioLight("StudioLight_Rim", new Vector3(-0.95f, 2.55f, -1.55f), new Color(1.0f, 0.82f, 0.50f), 11.5f, 8.5f, false);
                CreateStudioLight("StudioLight_FloorBounce", new Vector3(0.20f, 0.28f, 1.40f), new Color(0.96f, 0.74f, 0.54f), 2.8f, 5.5f, false);
            }

            ConfigureWardrobeCamera();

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
            // Placing camera at X = -0.62f frames the Hero (at X = 0) cleanly on the LEFT half of the screen,
            // leaving the RIGHT half completely open for the Wardrobe customization panel!
            WardrobeCamera.transform.localPosition = new Vector3(-0.62f, 1.02f, 3.15f);
            WardrobeCamera.transform.localRotation = Quaternion.Euler(1.8f, 180f, 0f);
            WardrobeCamera.fieldOfView = 36f;
            WardrobeCamera.nearClipPlane = 0.08f;
            WardrobeCamera.farClipPlane = 40f;
            WardrobeCamera.clearFlags = CameraClearFlags.SolidColor;
            WardrobeCamera.backgroundColor = new Color32(20, 14, 14, 255);
            WardrobeCamera.depth = 10f;
            WardrobeCamera.enabled = false;

            var urpCam = WardrobeCamera.GetComponent<UniversalAdditionalCameraData>();
            if (urpCam == null) urpCam = WardrobeCamera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            urpCam.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        private void CreateStudioLight(string label, Vector3 localPos, Color col, float intensity, float range, bool softShadows)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = softShadows ? LightShadows.Soft : LightShadows.None;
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
            var blazerMat = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.OutfitColor, 0.05f, 0.30f);
            blazerMat.name = "blazer_main_mat";
            blazer.GetComponent<Renderer>().material = blazerMat;

            var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "HeadSkin";
            head.transform.SetParent(hero.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.56f, 0f);
            head.transform.localScale = new Vector3(0.22f, 0.26f, 0.23f);
            DestroyImmediateSafe(head.GetComponent<Collider>());
            var skinMat = RuntimeModelLoader.CreateUrpLitMaterial(GameAppearance.Current.SkinColor, 0.02f, 0.28f);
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
            RenderSettings.ambientSkyColor = active ? new Color(.76f, .78f, .84f) : _floorSky;
            RenderSettings.ambientEquatorColor = active ? new Color(.66f, .61f, .56f) : _floorEquator;
            RenderSettings.ambientGroundColor = active ? new Color(.48f, .42f, .39f) : _floorGround;
            _studioAmbientActive = active;
        }

        private void HandleScreenChanged(GameScreen screen)
        {
            bool active = screen == GameScreen.Wardrobe;
            var gsm = GameStateManager.Instance;
            if (active && gsm != null && gsm.PreviousScreen != GameScreen.Wardrobe)
                _returnScreen = gsm.PreviousScreen == GameScreen.Pause ? GameScreen.Pause
                    : gsm.HasStartedShift && gsm.PreviousScreen != GameScreen.MainMenu ? GameScreen.Playing : GameScreen.MainMenu;
            SetStudioAmbient(active);
            if (WardrobeCamera != null) WardrobeCamera.enabled = active;

            if (_mainGameplayCamera == null && PlayerFPSController.Instance != null)
            {
                _mainGameplayCamera = PlayerFPSController.Instance.PlayerCamera;
            }
            if (_mainGameplayCamera != null)
            {
                _mainGameplayCamera.enabled = !active;
            }

            if (active)
            {
                RefreshHeroAppearance(GameAppearance.Current);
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
                _yawVel = -dx * DragSensitivity * 60f;
                _yawDeg += -dx * DragSensitivity;
            }
            else
            {
                _yawDeg += _yawVel * dt;
                _yawVel = Mathf.Lerp(_yawVel, 0f, 1f - Mathf.Exp(-6f * dt));
            }

            if (TurntableRoot != null)
            {
                TurntableRoot.localRotation = Quaternion.Euler(0f, _yawDeg, 0f);
            }

            if (GameInput.GetKeyDown(KeyCode.R))
            {
                GameAppearance.Current.Randomize();
                GameAppearance.NotifyChanged();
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

        public void RefreshHeroAppearance(GameAppearance appearance)
        {
            if (appearance == null || HeroModelInstance == null) return;
            _displayedAppearance = appearance.Clone();
            appearance.ApplyMaterialsToCharacter(HeroModelInstance);
            ResolveAccessorySockets();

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
                        // The crown band and ushanka lining fit the hair, not the outer fur.
                        _activeHatInstance.transform.localScale = desiredHat == "hat_crown"
                            ? new Vector3(0.78f, 0.89f, 0.84f)
                            : desiredHat == "hat_ushanka" ? new Vector3(0.85f, 0.94f, 0.94f) : Vector3.one;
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
