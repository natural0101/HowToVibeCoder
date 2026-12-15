using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Core
{
    /// <summary>
    /// Occupied office towers and rooftop signals outside the office windows; street traffic on Floor 1.
    /// The ground leaves the wardrobe stage below the office unobstructed.
    /// </summary>
    // Editor audits explicitly build temporary previews; they need OnDestroy outside Play Mode.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed partial class CitySkylineLife : MonoBehaviour
    {
        private const float GroundY = -38f;
        // The deck centre is 0.16 m above ground and its top is another 0.06 m higher.
        private const float TrafficY = GroundY + 0.16f + 0.06f;
        private const float LobbyStreetY = -3.95f;
        private const float HalfExtent = 900f;
        private const float CoreCutoutHalf = 36f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private struct OfficeFacade
        {
            public MeshRenderer Renderer;
            public Material Original;
            public Material Occupied;
            public int Slot;
        }

        private struct OfficeLightGroup
        {
            public Material Material;
            public int Emission;
            public float Phase;
            public float Tempo;
            public float Gain;
        }

        private readonly List<OfficeFacade> _offices = new List<OfficeFacade>();
        private readonly List<OfficeLightGroup> _officeLights = new List<OfficeLightGroup>();
        private float _nextOfficeShimmer;

        private struct BeaconEntry
        {
            public MeshRenderer CoreRenderer;
            public MeshRenderer HaloRenderer;
            public float Phase;
            public float Speed;
        }

        private struct TrafficCar
        {
            public Transform Root;
            public int CorridorIndex; // 0: North (Z=-56), 1: South (Z=+56), 2: West (X=-56), 3: East (X=+56)
            public float LaneCoord;   // Fixed transverse coordinate
            public float Travel;      // Current coordinate along corridor [-Span, +Span]
            public float Direction;   // +1 or -1
            public float Speed;
            public float Span;
        }

        private struct AerialCraft
        {
            public Transform Root;
            public Transform Rotor;
            public MeshRenderer StrobeRenderer;
            public Vector3 Center;
            public float RadiusX;
            public float RadiusZ;
            public float BobAmp;
            public float AngularSpeed;
            public float Phase;
            public bool FigureEight;
            public float StrobeOffset;
        }

        private struct SearchlightEntry
        {
            public Transform Pivot;
            public float BaseYaw;
            public float YawAmp;
            public float TiltBase;
            public float TiltAmp;
            public float Speed;
            public float Phase;
        }

        private struct HazeLayer
        {
            public Transform Transform;
            public Vector3 Anchor;
            public Vector3 DriftAxis;
            public float DriftSpan;
            public float DriftSpeed;
            public float Phase;
        }

        private struct MediaFacadePanel
        {
            public MeshRenderer Renderer;
            public Color BaseA;
            public Color BaseB;
            public float Speed;
            public float Phase;
            public float BaseIntensity;
        }

        private struct LobbyStreetCar
        {
            public Transform Root;
            public float LaneX;
            public float TravelZ;
            public float Direction;
            public float Speed;
            public float Span;
        }

        private struct LobbyPedestrian
        {
            public Transform Root;
            public Transform BodyPivot;
            public Transform LeftLeg;
            public Transform RightLeg;
            public Transform LeftArm;
            public Transform RightArm;
            public float LaneX;
            public float TravelZ;
            public float Direction;
            public float Speed;
            public float Span;
            public float Phase;
        }

        private bool _built;
        private Transform _lifeRoot;

        private Mesh _cubeMesh;
        private Mesh _sphereMesh;
        private Mesh _capsuleMesh;
        private Mesh _quadMesh;
        private Mesh _searchlightMesh;
        private Mesh _aerialCraftMesh;
        private Mesh _sedanMesh;
        private Mesh _trafficSilhouette;
        private Mesh _lampPair;
        private Mesh _horizonOuterRingMesh;
        private Mesh _horizonInnerRingMesh;
        private Mesh _groundFadeSkirtMesh;

        private readonly List<UnityEngine.Object> _ownedAssets = new List<UnityEngine.Object>(48);
        private Material _groundMat;
        private Material _roadMat;
        private Material _curbGlowMat;
        private Material _riverMat;
        private Material _roofCapMat;
        private Material _hvacMat;
        private Material _mastMat;
        private Material _beaconCoreMat;
        private Material _beaconHaloMat;
        private Material _headlightMat;
        private Material _taillightMat;
        private Material _headlightWashMat;
        private Material _taillightWashMat;
        private Material _lobbyHeadlightMat;
        private Material _lobbyHeadlightConeMat;
        private Material _lobbyHeadlightWashMat;
        private Material _carBodyMat;
        private Material[] _sedanFinishes;
        private Material _droneHullMat;
        private Material _navRedMat;
        private Material _navGreenMat;
        private Material _navStrobeMat;
        private Material _navNoseMat;
        private Material _searchlightWarmMat;
        private Material _searchlightCoolMat;
        private Material _hazeWarmMat;
        private Material _hazeIndigoMat;
        private Material _horizonOuterMat;
        private Material _horizonInnerMat;
        private Material _groundFadeSkirtMat;
        private Material _pedCoatCharcoalMat;
        private Material _pedCoatNavyMat;
        private Material _pedCoatEspressoMat;
        private Material _pedTrouserMat;
        private Material _pedSkinMat;
        private Material _pedHairMat;
        private Material _pedAccentAmberMat;
        private Material _pedAccentTerracottaMat;
        private Material _pedAccentCreamMat;

        private BeaconEntry[] _beacons = Array.Empty<BeaconEntry>();
        private TrafficCar[] _cars = Array.Empty<TrafficCar>();
        private AerialCraft[] _crafts = Array.Empty<AerialCraft>();
        private SearchlightEntry[] _searchlights = Array.Empty<SearchlightEntry>();
        private HazeLayer[] _hazeLayers = Array.Empty<HazeLayer>();
        private MediaFacadePanel[] _mediaPanels = Array.Empty<MediaFacadePanel>();
        private LobbyStreetCar[] _lobbyCars = Array.Empty<LobbyStreetCar>();
        private LobbyPedestrian[] _lobbyPedestrians = Array.Empty<LobbyPedestrian>();
        private Material _mediaFacadeMat;
        private MaterialPropertyBlock _mpb;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void AutoBootstrap()
        {
            SceneManager.sceneLoaded -= OnCitySceneLoaded;
            SceneManager.sceneLoaded += OnCitySceneLoaded;
        }

        private static bool IsUpperCityFloor(Scene scene)
        {
            return scene.name.StartsWith("Floor2_", StringComparison.OrdinalIgnoreCase)
                || scene.name.StartsWith("Floor3_", StringComparison.OrdinalIgnoreCase);
        }

        private static void OnCitySceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (IsUpperCityFloor(scene) || scene.name.StartsWith("Floor1_", StringComparison.OrdinalIgnoreCase))
                EnsureInScene(scene);
        }

        public static CitySkylineLife EnsureInScene() => EnsureInScene(SceneManager.GetActiveScene());

        private static CitySkylineLife EnsureInScene(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var existing = root.GetComponentInChildren<CitySkylineLife>(true);
                if (existing != null) return existing;
            }

            var go = new GameObject("CitySkylineLife");
            if (go.scene != scene) SceneManager.MoveGameObjectToScene(go, scene);
            return go.AddComponent<CitySkylineLife>();
        }

        private void Start()
        {
            if (!Application.IsPlaying(gameObject)) return;
            BuildCityLifeIfNeeded();
        }

        // The street scene also supplies the view from the office above it.
        // Set the entire opposite frontage behind the west curtain wall before
        // allocating lit windows, roof caps, or the rooftop signal lights.
        private static void AlignLobbyStreet(Scene scene)
        {
            if (scene.name != "Floor1_Entropic") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor1_Props_And_Stations") continue;
                var street = root.transform.Find("Floor1_GroundHallAndTechStairs/LobbyNightCityBackdrop");
                var slab = root.transform.Find("Floor1_SplitFloorWithStairwell/FloorSlab_West");
                if (!street || !slab || !slab.TryGetComponent<Renderer>(out var deck)) return;

                static bool Frontage(string id) =>
                    id.StartsWith("LobbyCityTower_", StringComparison.Ordinal) ||
                    id.StartsWith("LobbyTowerFin_", StringComparison.Ordinal) ||
                    id.StartsWith("LobbyTowerCornice_", StringComparison.Ordinal);

                float nearest = float.NegativeInfinity;
                foreach (Transform item in street)
                    if (Frontage(item.name) && item.TryGetComponent<Renderer>(out var facade))
                        nearest = Mathf.Max(nearest, facade.bounds.max.x);

                // Two carriageways and both pavements, measured from the glazing.
                float shift = nearest - (deck.bounds.min.x - 19.5f);
                if (shift <= .001f) return;
                foreach (Transform item in street)
                    if (Frontage(item.name)) item.position += Vector3.left * shift;
                return;
            }
        }

        public void BuildCityLifeIfNeeded()
        {
            if (_built) return;
            _built = true;

            var existingRoot = transform.Find("SkylineLifeRoot");
            if (existingRoot != null)
            {
                DestroyGeneratedObject(existingRoot.gameObject);
            }

            _mpb = new MaterialPropertyBlock();
            transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            transform.localScale = Vector3.one;
            _lifeRoot = new GameObject("SkylineLifeRoot").transform;
            _lifeRoot.SetParent(transform, false);

            AlignLobbyStreet(gameObject.scene);
            var sceneRenderers = FindObjectsByType<MeshRenderer>(FindObjectsSortMode.InstanceID);
            BuildOccupiedOffices(sceneRenderers);
            if (IsUpperCityFloor(gameObject.scene))
            {
                BuildUpperDistrict(sceneRenderers);
                // Keep the department's sky and lighting. Only the distant towers sit behind this veil.
                var haze = Track(CreateTransparentTexturedMaterial(GenerateHorizonHazeTexture(false),
                    new Color(.78f, .84f, 1f, .34f), 2984));
                CreateVisualMesh(_lifeRoot, "DistantOfficeHaze", BuildHorizonRingMesh(124f, -52f, 92f, 48),
                    Vector3.zero, Quaternion.identity, Vector3.one, haze);
                _sphereMesh = ExtractBuiltinMesh(PrimitiveType.Sphere);
                CreateBeaconMaterials(GenerateSoftCloudTexture());
                BuildRooftopCapsAndBeacons(sceneRenderers, spiresOnly: true);
                return;
            }
            EnsureSkylineCameraClipRange();
            CachePrimitiveMeshes();
            CreateSharedMaterials();
            BuildCityGroundAndRiver();
            BuildTwilightHorizonRing();
            BuildRooftopCapsAndBeacons(sceneRenderers);
            BuildSkyscraperMediaFacades(sceneRenderers);
            BuildHighwayTraffic();
            BuildLobbyAvenueTraffic();
            BuildLobbySidewalkPedestrians();
            BuildAerialTraffic();
            BuildRooftopSearchlights();
            BuildDriftingTwilightHaze();
        }

        private void OnDestroy()
        {
            // Editor preview teardown and component removal both leave the authored facades intact.
            foreach (var office in _offices)
            {
                if (!office.Renderer) continue;
                var slots = office.Renderer.sharedMaterials;
                if (office.Slot >= slots.Length || slots[office.Slot] != office.Occupied) continue;
                slots[office.Slot] = office.Original;
                office.Renderer.sharedMaterials = slots;
            }
            if (_lifeRoot) DestroyGeneratedObject(_lifeRoot.gameObject);
            for (int i = 0; i < _ownedAssets.Count; i++)
            {
                if (_ownedAssets[i] != null)
                {
                    DestroyGeneratedObject(_ownedAssets[i]);
                }
            }
            _ownedAssets.Clear();
        }

        private static void DestroyGeneratedObject(UnityEngine.Object target)
        {
            if (Application.isPlaying) Destroy(target);
            else DestroyImmediate(target);
        }

        private void Update()
        {
            if (!_built || !Application.IsPlaying(gameObject)) return;
            float t = Time.time;
            float dt = Time.deltaTime;
            if (t >= _nextOfficeShimmer)
            {
                _nextOfficeShimmer = t + .2f;
                foreach (var office in _officeLights)
                {
                    float clock = t * office.Tempo;
                    float shimmer = Mathf.Sin(clock * .81f + office.Phase) * .045f
                        + Mathf.Sin(clock * 1.37f - office.Phase) * .022f;
                    office.Material.SetColor(office.Emission, Color.white * (office.Gain * (1f + shimmer)));
                }
            }

            // 1. Pulse blinking red aviation beacons at staggered phases
            for (int i = 0; i < _beacons.Length; i++)
            {
                ref readonly var b = ref _beacons[i];
                float cycle = Mathf.Repeat(t * b.Speed + b.Phase, 1f);
                // Crisp aviation strobe pulse: sharp peak around 0.5, dim ember otherwise
                float dist = Mathf.Abs(cycle - 0.5f);
                float flash = 1f - SmoothRamp(0.02f, 0.17f, dist);
                float coreGain = 0.45f + 5.8f * flash;

                if (b.CoreRenderer != null)
                {
                    _mpb.Clear();
                    Color c = new Color(1.0f * coreGain, 0.11f * coreGain, 0.08f * coreGain, 1f);
                    _mpb.SetColor(BaseColorId, c);
                    _mpb.SetColor(ColorId, c);
                    b.CoreRenderer.SetPropertyBlock(_mpb);
                }
                if (b.HaloRenderer != null)
                {
                    float haloAlpha = 0.08f + 0.46f * flash;
                    _mpb.Clear();
                    Color hc = new Color(1.4f, 0.16f, 0.10f, haloAlpha);
                    _mpb.SetColor(BaseColorId, hc);
                    _mpb.SetColor(ColorId, hc);
                    b.HaloRenderer.SetPropertyBlock(_mpb);
                }
            }

            // 2. Glide highway car headlight/taillight streaks along all 4 avenues
            for (int i = 0; i < _cars.Length; i++)
            {
                ref var car = ref _cars[i];
                car.Travel += car.Direction * car.Speed * dt;
                if (car.Travel > car.Span) car.Travel -= car.Span * 2f;
                else if (car.Travel < -car.Span) car.Travel += car.Span * 2f;

                if (car.CorridorIndex < 2)
                {
                    car.Root.position = new Vector3(car.Travel, TrafficY, car.LaneCoord);
                }
                else
                {
                    car.Root.position = new Vector3(car.LaneCoord, TrafficY, car.Travel);
                }
            }

            // 3. Cruise night delivery drones / distant helicopters + blink nav strobes
            for (int i = 0; i < _crafts.Length; i++)
            {
                ref readonly var c = ref _crafts[i];
                SetCraftPose(in c, t);

                if (c.StrobeRenderer != null)
                {
                    // Realistic aviation double-strobe blink every ~1.35s
                    float sc = Mathf.Repeat(t * 0.74f + c.StrobeOffset, 1f);
                    bool flashOn = (sc < 0.06f) || (sc > 0.13f && sc < 0.19f);
                    float gain = flashOn ? 6.5f : 0.25f;
                    _mpb.Clear();
                    Color col = new Color(0.95f * gain, 0.98f * gain, 1.0f * gain, 1f);
                    _mpb.SetColor(BaseColorId, col);
                    _mpb.SetColor(ColorId, col);
                    c.StrobeRenderer.SetPropertyBlock(_mpb);
                }
            }

            // 4. Slow sweeping twilight rooftop searchlights
            for (int i = 0; i < _searchlights.Length; i++)
            {
                ref readonly var s = ref _searchlights[i];
                float yaw = s.BaseYaw + Mathf.Sin(t * s.Speed + s.Phase) * s.YawAmp;
                float tilt = s.TiltBase + Mathf.Cos(t * s.Speed * 0.73f + s.Phase * 1.4f) * s.TiltAmp;
                s.Pivot.localRotation = Quaternion.Euler(tilt, yaw, 0f);
            }

            // 5. Gently drift distant twilight cloud / haze ribbons
            for (int i = 0; i < _hazeLayers.Length; i++)
            {
                ref readonly var h = ref _hazeLayers[i];
                float offset = Mathf.Sin(t * h.DriftSpeed + h.Phase) * h.DriftSpan;
                h.Transform.position = h.Anchor + h.DriftAxis * offset;
            }

            // 6. Animate city skyscraper media-facade light waves & accent bands
            for (int i = 0; i < _mediaPanels.Length; i++)
            {
                ref readonly var p = ref _mediaPanels[i];
                if (p.Renderer == null) continue;
                float wave = 0.5f + 0.5f * Mathf.Sin(t * p.Speed + p.Phase);
                float pulse = p.BaseIntensity * (0.72f + 0.48f * wave);
                Color col = Color.Lerp(p.BaseA, p.BaseB, wave) * pulse;
                col.a = 1f;
                _mpb.Clear();
                _mpb.SetColor(BaseColorId, col);
                _mpb.SetColor(ColorId, col);
                p.Renderer.SetPropertyBlock(_mpb);
            }

            // 7. Glide passing cars along the street avenue outside the west lobby glass
            for (int i = 0; i < _lobbyCars.Length; i++)
            {
                ref var lc = ref _lobbyCars[i];
                if (lc.Root == null) continue;
                lc.TravelZ += lc.Direction * lc.Speed * dt;
                if (lc.TravelZ > lc.Span) lc.TravelZ -= lc.Span * 2f;
                else if (lc.TravelZ < -lc.Span) lc.TravelZ += lc.Span * 2f;
                lc.Root.position = new Vector3(lc.LaneX, LobbyStreetY, lc.TravelZ);
            }

            // 8. Walk night pedestrians along the west lobby sidewalk with subtle step bob & limb stride
            for (int i = 0; i < _lobbyPedestrians.Length; i++)
            {
                ref var ped = ref _lobbyPedestrians[i];
                if (ped.Root == null) continue;
                ped.TravelZ += ped.Direction * ped.Speed * dt;
                if (ped.TravelZ > ped.Span) ped.TravelZ -= ped.Span * 2f;
                else if (ped.TravelZ < -ped.Span) ped.TravelZ += ped.Span * 2f;

                float stride = t * (ped.Speed * 4.4f) + ped.Phase;
                float swing = Mathf.Sin(stride);
                float bob = Mathf.Abs(swing) * 0.036f;

                ped.Root.position = new Vector3(ped.LaneX, -3.95f, ped.TravelZ);
                if (ped.BodyPivot != null)
                    ped.BodyPivot.localPosition = new Vector3(0f, bob, 0f);
                if (ped.LeftLeg != null)
                    ped.LeftLeg.localRotation = Quaternion.Euler(swing * 22f, 0f, 0f);
                if (ped.RightLeg != null)
                    ped.RightLeg.localRotation = Quaternion.Euler(-swing * 22f, 0f, 0f);
                if (ped.LeftArm != null)
                    ped.LeftArm.localRotation = Quaternion.Euler(-swing * 15f, 0f, 0f);
                if (ped.RightArm != null)
                    ped.RightArm.localRotation = Quaternion.Euler(swing * 15f, 0f, 0f);
            }
        }

        private void CachePrimitiveMeshes()
        {
            _cubeMesh = ExtractBuiltinMesh(PrimitiveType.Cube);
            _sphereMesh = ExtractBuiltinMesh(PrimitiveType.Sphere);
            _capsuleMesh = ExtractBuiltinMesh(PrimitiveType.Capsule);
            _quadMesh = ExtractBuiltinMesh(PrimitiveType.Quad);
            _searchlightMesh = BuildTaperedSearchlightMesh();
            _aerialCraftMesh = BuildAerodynamicCraftMesh();
            _sedanMesh = BuildSedanMesh(out _trafficSilhouette);
            _lampPair = BuildLampPair();
            _horizonOuterRingMesh = BuildHorizonRingMesh(490f, -44f, 185f, 64);
            _horizonInnerRingMesh = BuildHorizonRingMesh(265f, -42f, 96f, 64);
            _groundFadeSkirtMesh = BuildAnnulusMesh(135f, 540f, 64);
        }

        private static Mesh ExtractBuiltinMesh(PrimitiveType type)
        {
            var tmp = GameObject.CreatePrimitive(type);
            Mesh mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            DestroyGeneratedObject(tmp);
            return mesh;
        }

        private Mesh BuildTaperedSearchlightMesh()
        {
            // Two crossed tapered quads rising from y=0 (width 0.9m) to y=110m (width 11m)
            var mesh = Track(new Mesh());
            mesh.name = "TwilightSearchlightBeam";
            const float h = 110f;
            const float w0 = 0.45f;
            const float w1 = 5.6f;

            var verts = new Vector3[]
            {
                // Plane A (XY)
                new Vector3(-w0, 0f, 0f), new Vector3(w0, 0f, 0f),
                new Vector3(w1, h, 0f),   new Vector3(-w1, h, 0f),
                // Plane B (ZY)
                new Vector3(0f, 0f, -w0), new Vector3(0f, 0f, w0),
                new Vector3(0f, h, w1),   new Vector3(0f, h, -w1)
            };
            var uvs = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f)
            };
            var tris = new int[]
            {
                0, 1, 2, 0, 2, 3,
                4, 5, 6, 4, 6, 7
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh BuildAerodynamicCraftMesh()
        {
            // Slender, sleek 2026 aerodynamic executive eVTOL / helicopter silhouette (+Z forward):
            // Tapered needle fuselage, swept thin wing fins, crisp dorsal tail fin, and slim rotor mast/disc.
            var verts = new List<Vector3>(128);
            var tris = new List<int>(192);

            void AddOutwardQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 center)
            {
                AddOutwardTri(a, b, c, center);
                AddOutwardTri(a, c, d, center);
            }

            void AddOutwardTri(Vector3 a, Vector3 b, Vector3 c, Vector3 center)
            {
                Vector3 n = Vector3.Cross(b - a, c - a);
                Vector3 triCenter = (a + b + c) * (1f / 3f);
                int idx = verts.Count;
                if (Vector3.Dot(n, triCenter - center) >= 0f)
                {
                    verts.Add(a); verts.Add(b); verts.Add(c);
                }
                else
                {
                    verts.Add(a); verts.Add(c); verts.Add(b);
                }
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }

            // 1. Sleek tapered fuselage (diamond cross-section: nose -> canopy -> mid -> tailboom -> tailtip)
            Vector3 fCenter = new Vector3(0f, 0f, 0.1f);
            Vector3 nose = new Vector3(0f, -0.04f, 1.72f);
            Vector3 tailTip = new Vector3(0f, 0.06f, -1.68f);

            Vector3[] rFront =
            {
                new Vector3( 0.00f,  0.22f,  0.55f),
                new Vector3( 0.28f,  0.00f,  0.48f),
                new Vector3( 0.00f, -0.15f,  0.50f),
                new Vector3(-0.28f,  0.00f,  0.48f),
            };
            Vector3[] rMid =
            {
                new Vector3( 0.00f,  0.20f, -0.25f),
                new Vector3( 0.24f,  0.01f, -0.28f),
                new Vector3( 0.00f, -0.13f, -0.26f),
                new Vector3(-0.24f,  0.01f, -0.28f),
            };
            Vector3[] rBoom =
            {
                new Vector3( 0.00f,  0.11f, -1.05f),
                new Vector3( 0.09f,  0.04f, -1.05f),
                new Vector3( 0.00f, -0.02f, -1.05f),
                new Vector3(-0.09f,  0.04f, -1.05f),
            };

            for (int k = 0; k < 4; k++)
            {
                int kn = (k + 1) % 4;
                AddOutwardTri(nose, rFront[k], rFront[kn], fCenter);
                AddOutwardQuad(rFront[k], rMid[k], rMid[kn], rFront[kn], fCenter);
                AddOutwardQuad(rMid[k], rBoom[k], rBoom[kn], rMid[kn], fCenter);
                AddOutwardTri(rBoom[k], tailTip, rBoom[kn], fCenter);
            }

            // 2. Swept thin aerodynamic wing fins (left & right, sharp taper)
            for (int side = -1; side <= 1; side += 2)
            {
                float s = side;
                Vector3 wCenter = new Vector3(s * 0.65f, 0.02f, -0.05f);
                Vector3 rootLeadTop = new Vector3(s * 0.20f, 0.05f, 0.34f);
                Vector3 rootLeadBot = new Vector3(s * 0.20f, -0.02f, 0.34f);
                Vector3 rootTrailTop = new Vector3(s * 0.18f, 0.04f, -0.32f);
                Vector3 rootTrailBot = new Vector3(s * 0.18f, -0.02f, -0.32f);
                Vector3 tipLead = new Vector3(s * 1.38f, 0.02f, -0.18f);
                Vector3 tipTrail = new Vector3(s * 1.34f, 0.01f, -0.44f);

                AddOutwardQuad(rootLeadTop, tipLead, tipTrail, rootTrailTop, wCenter);
                AddOutwardQuad(rootLeadBot, rootTrailBot, tipTrail, tipLead, wCenter);
                AddOutwardTri(rootLeadTop, rootLeadBot, tipLead, wCenter);
                AddOutwardTri(rootTrailTop, tipTrail, rootTrailBot, wCenter);
            }

            // 3. Slept vertical tail stabilizer fin
            Vector3 finCenter = new Vector3(0f, 0.28f, -1.38f);
            Vector3 finBaseF = new Vector3(0f, 0.08f, -1.12f);
            Vector3 finBaseR = new Vector3(0f, 0.05f, -1.62f);
            Vector3 finTopF = new Vector3(0f, 0.56f, -1.46f);
            Vector3 finTopR = new Vector3(0f, 0.52f, -1.72f);
            Vector3 finL = new Vector3(-0.028f, 0f, 0f);
            Vector3 finR = new Vector3( 0.028f, 0f, 0f);
            AddOutwardQuad(finBaseF + finL, finTopF + finL, finTopR + finL, finBaseR + finL, finCenter);
            AddOutwardQuad(finBaseF + finR, finBaseR + finR, finTopR + finR, finTopF + finR, finCenter);
            AddOutwardQuad(finBaseF + finL, finBaseF + finR, finTopF + finR, finTopF + finL, finCenter);
            AddOutwardQuad(finTopF + finL, finTopF + finR, finTopR + finR, finTopR + finL, finCenter);

            var mesh = Track(new Mesh());
            mesh.name = "AerodynamicAerialCraft";
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh BuildLampPair()
        {
            // Slightly raked lenses catch the high window view; the rear pair is mounted in reverse.
            var vertices = new Vector3[8];
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -.57f : .57f;
                int n = side * 4;
                vertices[n] = new Vector3(x - .18f, -.06f, .04f);
                vertices[n + 1] = new Vector3(x + .18f, -.06f, .04f);
                vertices[n + 2] = new Vector3(x + .15f, .06f, .025f);
                vertices[n + 3] = new Vector3(x - .15f, .06f, .025f);
            }
            var mesh = Track(new Mesh());
            mesh.name = "SedanLampPair";
            mesh.vertices = vertices;
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 };
            mesh.RecalculateNormals();
            return mesh;
        }

        private Mesh BuildSedanMesh(out Mesh trafficSilhouette)
        {
            // Rear deck, sloping rear glass, cabin, windscreen and bonnet. +Z is forward.
            var sections = new (float z, float width, float roofWidth, float belt, float top)[]
            {
                (-2.08f, .74f, .65f, .47f, .53f), (-1.88f, .83f, .73f, .54f, .66f),
                (-1.45f, .85f, .72f, .56f, .69f), (-.95f, .86f, .62f, .58f, 1.15f),
                (  .26f, .86f, .61f, .58f, 1.18f), ( .95f, .85f, .73f, .56f, .70f),
                ( 1.83f, .82f, .72f, .51f, .60f), (2.08f, .75f, .68f, .43f, .50f)
            };
            var vertices = new List<Vector3>();
            var paint = new List<int>();
            var glass = new List<int>();
            var tyres = new List<int>();
            void Quad(List<int> surface, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int n = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                surface.Add(n); surface.Add(n + 1); surface.Add(n + 2);
                surface.Add(n); surface.Add(n + 2); surface.Add(n + 3);
            }

            Vector3[] previous = null;
            for (int i = 0; i < sections.Length; i++)
            {
                var s = sections[i];
                var ring = new[]
                {
                    new Vector3(-s.width * .91f, .20f, s.z), new Vector3(-s.width, s.belt, s.z),
                    new Vector3(-s.roofWidth, s.top, s.z), new Vector3(s.roofWidth, s.top, s.z),
                    new Vector3(s.width, s.belt, s.z), new Vector3(s.width * .91f, .20f, s.z)
                };
                if (previous != null)
                {
                    for (int edge = 0; edge < ring.Length; edge++)
                    {
                        int next = (edge + 1) % ring.Length;
                        bool glazed = i >= 3 && i <= 5 && (edge == 1 || edge == 3 || (edge == 2 && i != 4));
                        if (i == 4 && (edge == 1 || edge == 3))
                        {
                            // A narrow body-coloured pillar separates the side windows without an overlay.
                            Vector3 a = Vector3.Lerp(previous[edge], ring[edge], .51f);
                            Vector3 b = Vector3.Lerp(previous[next], ring[next], .51f);
                            Vector3 c = Vector3.Lerp(previous[edge], ring[edge], .58f);
                            Vector3 d = Vector3.Lerp(previous[next], ring[next], .58f);
                            Quad(glass, previous[edge], a, b, previous[next]);
                            Quad(paint, a, c, d, b);
                            Quad(glass, c, ring[edge], ring[next], d);
                        }
                        else Quad(glazed ? glass : paint, previous[edge], ring[edge], ring[next], previous[next]);
                    }
                }
                if (i == 0 || i == sections.Length - 1)
                {
                    // Front and rear bumper faces point in opposite directions.
                    if (i == 0)
                    {
                        Quad(paint, ring[0], ring[1], ring[4], ring[5]);
                        Quad(paint, ring[1], ring[2], ring[3], ring[4]);
                    }
                    else
                    {
                        Quad(paint, ring[5], ring[4], ring[1], ring[0]);
                        Quad(paint, ring[4], ring[3], ring[2], ring[1]);
                    }
                }
                previous = ring;
            }

            // At avenue distance the silhouette and lamps read; glass and tyres need no extra draw.
            var silhouetteFaces = new List<int>(paint);
            silhouetteFaces.AddRange(glass);
            trafficSilhouette = Track(new Mesh());
            trafficSilhouette.name = "AvenueSedanSilhouette";
            trafficSilhouette.SetVertices(vertices);
            trafficSilhouette.SetTriangles(silhouetteFaces, 0);
            trafficSilhouette.RecalculateNormals();

            // Near the lobby the exposed wheel faces sit proud of the rocker, tangent to the street.
            foreach (float axle in new[] { -1.32f, 1.30f })
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 hub = new Vector3(side * .862f, .30f, axle);
                    for (int spoke = 0; spoke < 12; spoke++)
                    {
                        float a = side * spoke * Mathf.PI / 6f;
                        float b = side * (spoke + 1) * Mathf.PI / 6f;
                        Vector3 edgeA = hub + new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)) * .30f;
                        Vector3 edgeB = hub + new Vector3(0f, Mathf.Cos(b), Mathf.Sin(b)) * .30f;
                        Vector3 inward = Vector3.left * (side * .14f);
                        Quad(tyres, edgeA, edgeA + inward, edgeB + inward, edgeB);
                        Vector3 rimA = Vector3.Lerp(hub, edgeA, .54f);
                        Vector3 rimB = Vector3.Lerp(hub, edgeB, .54f);
                        Quad(tyres, rimA, edgeA, edgeB, rimB);
                        int n = vertices.Count;
                        vertices.Add(hub); vertices.Add(rimA); vertices.Add(rimB);
                        paint.Add(n); paint.Add(n + 1); paint.Add(n + 2);
                    }
                }

            var mesh = Track(new Mesh());
            mesh.name = "LobbySedan";
            mesh.subMeshCount = 3;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(paint, 0);
            mesh.SetTriangles(glass, 1);
            mesh.SetTriangles(tyres, 2);
            mesh.RecalculateNormals();
            return mesh;
        }

        private Mesh BuildHorizonRingMesh(float radius, float bottomY, float topY, int segments)
        {
            var mesh = Track(new Mesh());
            mesh.name = $"TwilightHorizonRing_{radius:F0}";
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang) * radius;
                float cz = Mathf.Sin(ang) * radius;

                verts[i * 2] = new Vector3(cx, bottomY, cz);
                verts[i * 2 + 1] = new Vector3(cx, topY, cz);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int b0 = i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;
                // Inward-facing winding
                tris[ti++] = b0; tris[ti++] = b1; tris[ti++] = t1;
                tris[ti++] = b0; tris[ti++] = t1; tris[ti++] = t0;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh BuildAnnulusMesh(float innerRadius, float outerRadius, int segments)
        {
            var mesh = Track(new Mesh());
            mesh.name = $"GroundHorizonFadeSkirt_{innerRadius:F0}_{outerRadius:F0}";
            int vCount = (segments + 1) * 2;
            var verts = new Vector3[vCount];
            var uvs = new Vector2[vCount];
            var tris = new int[segments * 6];

            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float ang = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(ang);
                float sa = Mathf.Sin(ang);

                verts[i * 2] = new Vector3(ca * innerRadius, 0f, sa * innerRadius);
                verts[i * 2 + 1] = new Vector3(ca * outerRadius, 0f, sa * outerRadius);
                uvs[i * 2] = new Vector2(u, 0f);
                uvs[i * 2 + 1] = new Vector2(u, 1f);
            }

            int ti = 0;
            for (int i = 0; i < segments; i++)
            {
                int i0 = i * 2;
                int o0 = i0 + 1;
                int i1 = i0 + 2;
                int o1 = i0 + 3;
                tris[ti++] = i0; tris[ti++] = o1; tris[ti++] = o0;
                tris[ti++] = i0; tris[ti++] = i1; tris[ti++] = o1;
            }

            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void CreateSharedMaterials()
        {
            Texture2D cityGridTex = GenerateCityGridTexture();
            Texture2D cityEmissionTex = GenerateCityEmissionTexture();
            Texture2D beamTex = GenerateBeamGradientTexture();
            Texture2D hazeTex = GenerateSoftCloudTexture();
            Texture2D horizonOuterTex = GenerateHorizonHazeTexture(isOuter: true);
            Texture2D horizonInnerTex = GenerateHorizonHazeTexture(isOuter: false);
            Texture2D groundFadeTex = GenerateGroundFadeSkirtTexture();

            // City ground plane: dark twilight urban slate-plum + realistic subdued warm distant streetlights (NO Tron grid!)
            _groundMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(22, 24, 35, 255), 0.10f, 0.30f, new Color(0.58f, 0.45f, 0.34f)));
            _groundMat.name = "CityTwilightGround";
            if (_groundMat.HasProperty("_BaseMap"))
            {
                _groundMat.SetTexture("_BaseMap", cityGridTex);
                _groundMat.SetTextureScale("_BaseMap", new Vector2(16f, 16f));
            }
            if (_groundMat.HasProperty("_EmissionMap"))
            {
                _groundMat.SetTexture("_EmissionMap", cityEmissionTex);
                _groundMat.SetTextureScale("_EmissionMap", new Vector2(16f, 16f));
            }

            _roadMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(15, 17, 25, 255), 0.14f, 0.44f));
            _roadMat.name = "CityTwilightHighwayDeck";

            // Muted realistic warm-amber sodium avenue/embankment lights (no harsh neon Tron bars)
            _curbGlowMat = Track(CreateUnlitHdrMaterial(new Color(0.62f, 0.44f, 0.24f, 1f)));
            _curbGlowMat.name = "CityAvenueSodiumGlow";

            // Soft dark reflective river twilight surface
            _riverMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(10, 16, 30, 255), 0.68f, 0.92f, new Color(0.04f, 0.055f, 0.10f)));
            _riverMat.name = "CityRiverTwilight";

            _roofCapMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(24, 27, 35, 255), 0.08f, 0.14f));
            _roofCapMat.name = "SkyscraperRooftopCap";

            _hvacMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(46, 52, 64, 255), 0.32f, 0.28f));
            _hvacMat.name = "SkyscraperRooftopHVAC";

            _mediaFacadeMat = Track(CreateUnlitHdrMaterial(new Color(0.85f, 1.25f, 1.65f, 1f)));
            _mediaFacadeMat.name = "SkyscraperMediaFacadeHDR";

            _mastMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(118, 126, 138, 255), 0.65f, 0.45f));
            _mastMat.name = "SkyscraperAntennaMast";

            CreateBeaconMaterials(hazeTex);

            // Passing traffic with warm-white headlights & ruby-red taillights
            _headlightMat = Track(CreateUnlitHdrMaterial(new Color(5.2f, 4.55f, 3.35f, 1f)));
            _headlightMat.name = "TrafficHeadlightHDR";

            _taillightMat = Track(CreateUnlitHdrMaterial(new Color(5.6f, 0.28f, 0.20f, 1f)));
            _taillightMat.name = "TrafficTaillightHDR";

            _headlightWashMat = Track(CreateAdditiveTexturedMaterial(hazeTex, new Color(2.2f, 1.85f, 1.25f, 0.42f), 2986));
            _headlightWashMat.name = "TrafficHeadlightRoadWash";

            _taillightWashMat = Track(CreateAdditiveTexturedMaterial(hazeTex, new Color(2.4f, 0.16f, 0.12f, 0.46f), 2986));
            _taillightWashMat.name = "TrafficTaillightRoadWash";

            // Bright crisp street-level headlights & volumetric headlight cones for LobbyAvenuePassingCars
            _lobbyHeadlightMat = Track(CreateUnlitHdrMaterial(new Color(3.8f, 3.4f, 2.8f, 1f)));
            _lobbyHeadlightMat.name = "LobbyStreetHeadlightHDR";

            _lobbyHeadlightConeMat = Track(CreateAdditiveTexturedMaterial(beamTex, new Color(2.9f, 2.55f, 1.85f, 0.46f), 2987));
            _lobbyHeadlightConeMat.name = "LobbyStreetHeadlightCone";

            _lobbyHeadlightWashMat = Track(CreateAdditiveTexturedMaterial(hazeTex, new Color(3.6f, 3.15f, 2.25f, 0.64f), 2986));
            _lobbyHeadlightWashMat.name = "LobbyStreetHeadlightRoadWash";

            _carBodyMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(43, 58, 72, 255), 0.45f, 0.70f));
            _carBodyMat.name = "TrafficCarChassis";
            _sedanFinishes = new[] { _carBodyMat,
                Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(18, 38, 51, 255), .28f, .90f)),
                Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(19, 20, 23, 255), .01f, .18f)) };

            // Night sidewalk pedestrian coats + warm scarf/bag accents
            _pedCoatCharcoalMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(28, 31, 38, 255), 0.04f, 0.18f));
            _pedCoatCharcoalMat.name = "PedestrianCoatCharcoal";
            _pedCoatNavyMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(22, 30, 46, 255), 0.04f, 0.20f));
            _pedCoatNavyMat.name = "PedestrianCoatNavy";
            _pedCoatEspressoMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(42, 32, 28, 255), 0.04f, 0.18f));
            _pedCoatEspressoMat.name = "PedestrianCoatEspresso";
            _pedTrouserMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(18, 20, 25, 255), 0.03f, 0.15f));
            _pedTrouserMat.name = "PedestrianTrouser";
            _pedSkinMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(214, 174, 146, 255), 0.02f, 0.25f));
            _pedSkinMat.name = "PedestrianSkin";
            _pedHairMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(26, 22, 20, 255), 0.04f, 0.22f));
            _pedHairMat.name = "PedestrianHair";
            _pedAccentAmberMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(218, 142, 56, 255), 0.05f, 0.24f, new Color(0.18f, 0.10f, 0.03f)));
            _pedAccentAmberMat.name = "PedestrianScarfAmber";
            _pedAccentTerracottaMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(182, 74, 52, 255), 0.05f, 0.24f, new Color(0.16f, 0.05f, 0.03f)));
            _pedAccentTerracottaMat.name = "PedestrianScarfTerracotta";
            _pedAccentCreamMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(new Color32(226, 206, 172, 255), 0.04f, 0.22f, new Color(0.14f, 0.12f, 0.08f)));
            _pedAccentCreamMat.name = "PedestrianScarfCream";

            // Sleek dark graphite/obsidian aerodynamic craft hull
            _droneHullMat = Track(RuntimeModelLoader.CreateUrpLitMaterial(
                new Color32(16, 20, 28, 255), 0.72f, 0.76f));
            _droneHullMat.name = "AerialCraftHull";

            _navRedMat = Track(CreateUnlitHdrMaterial(new Color(5.0f, 0.25f, 0.16f, 1f)));
            _navGreenMat = Track(CreateUnlitHdrMaterial(new Color(0.24f, 4.8f, 0.68f, 1f)));
            _navStrobeMat = Track(CreateUnlitHdrMaterial(new Color(5.8f, 6.0f, 6.6f, 1f)));
            _navNoseMat = Track(CreateUnlitHdrMaterial(new Color(4.6f, 4.2f, 3.4f, 1f)));

            _searchlightWarmMat = Track(CreateAdditiveTexturedMaterial(beamTex, new Color(1.15f, 0.84f, 0.48f, 0.14f), 2990));
            _searchlightCoolMat = Track(CreateAdditiveTexturedMaterial(beamTex, new Color(0.62f, 0.82f, 1.25f, 0.13f), 2990));

            _hazeWarmMat = Track(CreateTransparentTexturedMaterial(hazeTex, new Color(0.62f, 0.34f, 0.38f, 0.13f), 2988));
            _hazeIndigoMat = Track(CreateTransparentTexturedMaterial(hazeTex, new Color(0.22f, 0.27f, 0.48f, 0.14f), 2988));

            // Seamless city twilight atmospheric horizon haze rings + outer ground fade skirt
            _horizonOuterMat = Track(CreateTransparentTexturedMaterial(horizonOuterTex, Color.white, 2980));
            _horizonOuterMat.name = "CityHorizonAtmosphericOuter";

            _horizonInnerMat = Track(CreateTransparentTexturedMaterial(horizonInnerTex, Color.white, 2984));
            _horizonInnerMat.name = "CityHorizonAtmosphericInner";

            _groundFadeSkirtMat = Track(CreateTransparentTexturedMaterial(groundFadeTex, Color.white, 2978));
            _groundFadeSkirtMat.name = "CityGroundHorizonFadeSkirt";
        }

        private T Track<T>(T asset) where T : UnityEngine.Object
        {
            _ownedAssets.Add(asset);
            return asset;
        }

        private void CreateBeaconMaterials(Texture2D glow)
        {
            _beaconCoreMat = Track(CreateUnlitHdrMaterial(new Color(4.8f, .45f, .28f, 1f)));
            _beaconCoreMat.name = "AviationBeaconCoreHDR";
            _beaconHaloMat = Track(CreateAdditiveTexturedMaterial(glow, new Color(1.4f, .16f, .10f, .35f), 2992));
            _beaconHaloMat.name = "AviationBeaconHalo";
        }

        private static Material CreateUnlitHdrMaterial(Color hdrColor)
        {
            var mat = new Material(RuntimeModelLoader.UrpUnlitShader);
            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, hdrColor);
            if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, hdrColor);
            return mat;
        }

        private static Material CreateAdditiveTexturedMaterial(Texture2D tex, Color tint, int queue)
        {
            var mat = RuntimeModelLoader.CreateAdditiveHdrMaterial(tint);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);
            mat.renderQueue = queue;
            return mat;
        }

        private static Material CreateTransparentTexturedMaterial(Texture2D tex, Color tint, int queue)
        {
            var mat = CreateAdditiveTexturedMaterial(tex, tint, queue);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            return mat;
        }

        private Texture2D GenerateCityGridTexture()
        {
            const int S = 256;
            var tex = Track(new Texture2D(S, S, TextureFormat.RGBA32, true));
            tex.name = "CityTwilightAsphaltAlbedo";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            var px = new Color32[S * S];
            var rng = new System.Random(4096);

            for (int y = 0; y < S; y++)
            {
                bool majorY = (y < 6 || y >= S - 6 || (y >= 125 && y <= 130));
                bool minorY = (y % 64 < 3);
                for (int x = 0; x < S; x++)
                {
                    bool majorX = (x < 6 || x >= S - 6 || (x >= 125 && x <= 130));
                    bool minorX = (x % 64 < 3);
                    if (majorX || majorY)
                    {
                        px[y * S + x] = new Color32(34, 30, 36, 255);
                    }
                    else if (minorX || minorY)
                    {
                        px[y * S + x] = new Color32(25, 25, 34, 255);
                    }
                    else
                    {
                        int n = rng.Next(-3, 4);
                        px[y * S + x] = new Color32(
                            (byte)Mathf.Clamp(14 + n, 6, 30),
                            (byte)Mathf.Clamp(17 + n, 8, 34),
                            (byte)Mathf.Clamp(26 + n, 14, 46),
                            255);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        private Texture2D GenerateCityEmissionTexture()
        {
            const int S = 256;
            var tex = Track(new Texture2D(S, S, TextureFormat.RGBA32, true));
            tex.name = "CityTwilightAvenueEmission";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.anisoLevel = 4;
            var px = new Color32[S * S];
            var rng = new System.Random(8192);

            // Realistic subdued night city lights: discrete warm sodium streetlamp pools & distant
            // architectural plaza/window speckles — ZERO continuous Tron-yellow wireframe grid lines!
            for (int y = 0; y < S; y++)
            {
                bool avenueEdgeY = (y == 5 || y == S - 6 || y == 124 || y == 131);
                bool avenueCoreY = (y <= 4 || y >= S - 5 || (y >= 125 && y <= 130));
                bool crossEdgeY = (y % 64 == 1);
                for (int x = 0; x < S; x++)
                {
                    bool avenueEdgeX = (x == 5 || x == S - 6 || x == 124 || x == 131);
                    bool avenueCoreX = (x <= 4 || x >= S - 5 || (x >= 125 && x <= 130));
                    bool crossEdgeX = (x % 64 == 1);

                    // Spaced warm streetlamp beads along boulevards (not solid neon strips!)
                    bool majorLamp = (avenueEdgeX && (y % 20 == 2 || y % 20 == 3))
                        || (avenueEdgeY && (x % 20 == 2 || x % 20 == 3));
                    bool minorLamp = (crossEdgeX && (y % 24 == 5)) || (crossEdgeY && (x % 24 == 5));

                    if (majorLamp)
                    {
                        px[y * S + x] = new Color32(215, 168, 102, 255);
                    }
                    else if (minorLamp)
                    {
                        px[y * S + x] = new Color32(138, 104, 64, 255);
                    }
                    else if (avenueCoreX || avenueCoreY)
                    {
                        // Faint asphalt bounce under streetlights
                        px[y * S + x] = new Color32(20, 14, 12, 255);
                    }
                    else if (avenueEdgeX || avenueEdgeY)
                    {
                        px[y * S + x] = new Color32(30, 20, 14, 255);
                    }
                    else
                    {
                        // Scattered faint warm/cool urban plaza, courtyard & window spill dots
                        double r = rng.NextDouble();
                        if (r > 0.9935)
                            px[y * S + x] = new Color32(192, 152, 98, 255);
                        else if (r > 0.9885)
                            px[y * S + x] = new Color32(118, 154, 198, 255);
                        else if (r > 0.985)
                            px[y * S + x] = new Color32(142, 74, 52, 255);
                        else
                            px[y * S + x] = new Color32(0, 0, 0, 255);
                    }
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return tex;
        }

        // Unity's SmoothStep interpolates two values; these effects need thresholds in UV/phase space.
        private static float SmoothRamp(float start, float end, float value)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, value));
        }

        private Texture2D GenerateHorizonHazeTexture(bool isOuter)
        {
            const int W = 256;
            const int H = 128;
            var tex = Track(new Texture2D(W, H, TextureFormat.RGBA32, false));
            tex.name = isOuter ? "CityTwilightHorizonOuterTex" : "CityTwilightHorizonInnerTex";
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            // Matches the skybox sunset azimuth: normalize(float2(-0.76825, -0.60323))
            Vector2 sunDirXZ = new Vector2(-0.76825f, -0.60323f).normalized;
            var px = new Color32[W * H];

            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1); // 0 = bottom (-64m/-44m), 1 = top (+240m/+108m)
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float ang = u * Mathf.PI * 2f;
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    float sunAlign = Mathf.Clamp01(Vector2.Dot(dir, sunDirXZ));
                    float sunGlow = Mathf.Pow(sunAlign, 3.4f);

                    // Warm dusk mauve-rose blending into sunset amber toward West-North sun
                    Color duskHorizon = Color.Lerp(
                        new Color(0.54f, 0.34f, 0.42f, 1f),
                        new Color(0.95f, 0.56f, 0.36f, 1f),
                        sunGlow);
                    // Soft atmospheric haze at horizon floor — ZERO dark charcoal horizontal band!
                    Color lowerMist = Color.Lerp(
                        new Color(0.36f, 0.25f, 0.36f, 1f),
                        new Color(0.76f, 0.45f, 0.34f, 1f),
                        sunGlow * 0.85f);
                    // Upper twilight mauve-indigo fading cleanly into the twilight sky
                    Color upperIndigo = Color.Lerp(
                        new Color(0.30f, 0.26f, 0.46f, 1f),
                        new Color(0.58f, 0.38f, 0.44f, 1f),
                        sunGlow * 0.5f);

                    Color col = v < 0.28f
                        ? Color.Lerp(lowerMist, duskHorizon, SmoothRamp(0f, 0.28f, v))
                        : Color.Lerp(duskHorizon, upperIndigo, SmoothRamp(0.28f, 0.88f, v));

                    float alpha;
                    if (isOuter)
                    {
                        // Seamless atmospheric horizon mist dissolving the ground-to-sky line
                        float upperFade = 1f - SmoothRamp(0.12f, 0.92f, v);
                        alpha = 0.96f * Mathf.Pow(upperFade, 1.55f);
                    }
                    else
                    {
                        // Inner mid-distance atmospheric haze ribbon (soft peak around horizon, fades cleanly both ways)
                        float rise = SmoothRamp(0.02f, 0.22f, v);
                        float fall = Mathf.Pow(1f - SmoothRamp(0.22f, 0.90f, v), 1.8f);
                        alpha = rise * fall * (0.26f + 0.14f * sunGlow);
                    }

                    px[y * W + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private Texture2D GenerateGroundFadeSkirtTexture()
        {
            const int W = 128;
            const int H = 64;
            var tex = Track(new Texture2D(W, H, TextureFormat.RGBA32, false));
            tex.name = "CityGroundHorizonFadeTex";
            tex.wrapModeU = TextureWrapMode.Repeat;
            tex.wrapModeV = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Vector2 sunDirXZ = new Vector2(-0.76825f, -0.60323f).normalized;
            var px = new Color32[W * H];

            for (int y = 0; y < H; y++)
            {
                float v = y / (float)(H - 1); // 0 = innerR (415m), 1 = outerR (940m)
                float alpha = Mathf.Pow(SmoothRamp(0f, 0.92f, v), 1.45f);
                for (int x = 0; x < W; x++)
                {
                    float u = x / (float)W;
                    float ang = u * Mathf.PI * 2f;
                    Vector2 dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
                    float sunGlow = Mathf.Pow(Mathf.Clamp01(Vector2.Dot(dir, sunDirXZ)), 3.2f);

                    // Matches the base of CityTwilightHorizonOuterTex so ground fades seamlessly into warm twilight mist
                    Color col = Color.Lerp(
                        new Color(0.36f, 0.25f, 0.36f, 1f),
                        new Color(0.76f, 0.45f, 0.34f, 1f),
                        sunGlow * 0.85f);

                    px[y * W + x] = new Color32(
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.r * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.g * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(col.b * 255f), 0, 255),
                        (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255));
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private Texture2D GenerateBeamGradientTexture()
        {
            const int S = 64;
            var tex = Track(new Texture2D(S, S, TextureFormat.RGBA32, false));
            tex.name = "SearchlightBeamGradient";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float v = y / (float)(S - 1);
                // Bright near projector, softly fading out into upper twilight sky
                float yFade = SmoothRamp(0f, 0.06f, v) * Mathf.Pow(1f - v, 1.55f);
                for (int x = 0; x < S; x++)
                {
                    float u = (x / (float)(S - 1)) * 2f - 1f;
                    float xFade = Mathf.Exp(-u * u * 4.5f);
                    float a = Mathf.Clamp01(xFade * yFade);
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private Texture2D GenerateSoftCloudTexture()
        {
            const int S = 64;
            var tex = Track(new Texture2D(S, S, TextureFormat.RGBA32, false));
            tex.name = "TwilightSoftCloud";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
            {
                float ny = (y / (float)(S - 1)) * 2f - 1f;
                for (int x = 0; x < S; x++)
                {
                    float nx = (x / (float)(S - 1)) * 2f - 1f;
                    float r2 = nx * nx + ny * ny;
                    float radial = Mathf.Clamp01(1f - r2);
                    float a = radial * radial;
                    byte b = (byte)Mathf.RoundToInt(a * 255f);
                    px[y * S + x] = new Color32(255, 255, 255, b);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        private void BuildCityGroundAndRiver()
        {
            var groundRoot = new GameObject("CityGroundAndRiver").transform;
            groundRoot.SetParent(_lifeRoot, false);

            float outerBand = HalfExtent - CoreCutoutHalf;
            float outerCenter = CoreCutoutHalf + outerBand * 0.5f;
            float totalSpan = HalfExtent * 2f;
            float coreSpan = CoreCutoutHalf * 2f;
            CreateGroundPatch(groundRoot, "CityGround_North", 0f, -outerCenter, totalSpan, outerBand);
            CreateGroundPatch(groundRoot, "CityGround_South", 0f, outerCenter, totalSpan, outerBand);
            CreateGroundPatch(groundRoot, "CityGround_West", -outerCenter, 0f, outerBand, coreSpan);
            CreateGroundPatch(groundRoot, "CityGround_East", outerCenter, 0f, outerBand, coreSpan);

            // Cleared 4-avenue highway decks & warm sodium streetlight curb lines at ±56m (matching Floor1SceneBuilder ClearAvenue)
            float roadY = GroundY + 0.16f;
            float curbY = GroundY + 0.26f;
            float roadLen = 440f;
            foreach (float coord in new[] { -56f, 56f })
            {
                // East-West avenues (North & South)
                CreateVisualMesh(groundRoot, $"HighwayDeck_Z{coord:F0}", _cubeMesh,
                    new Vector3(0f, roadY, coord), Quaternion.identity, new Vector3(roadLen, 0.12f, 7.6f), _roadMat);
                CreateVisualMesh(groundRoot, $"AvenueCurbA_Z{coord:F0}", _cubeMesh,
                    new Vector3(0f, curbY, coord - 3.9f), Quaternion.identity, new Vector3(roadLen, 0.08f, 0.28f), _curbGlowMat);
                CreateVisualMesh(groundRoot, $"AvenueCurbB_Z{coord:F0}", _cubeMesh,
                    new Vector3(0f, curbY, coord + 3.9f), Quaternion.identity, new Vector3(roadLen, 0.08f, 0.28f), _curbGlowMat);

                // North-South avenues (West & East)
                CreateVisualMesh(groundRoot, $"HighwayDeck_X{coord:F0}", _cubeMesh,
                    new Vector3(coord, roadY, 0f), Quaternion.identity, new Vector3(7.6f, 0.12f, roadLen), _roadMat);
                CreateVisualMesh(groundRoot, $"AvenueCurbA_X{coord:F0}", _cubeMesh,
                    new Vector3(coord - 3.9f, curbY, 0f), Quaternion.identity, new Vector3(0.28f, 0.08f, roadLen), _curbGlowMat);
                CreateVisualMesh(groundRoot, $"AvenueCurbB_X{coord:F0}", _cubeMesh,
                    new Vector3(coord + 3.9f, curbY, 0f), Quaternion.identity, new Vector3(0.28f, 0.08f, roadLen), _curbGlowMat);
            }

            // Subtle reflective river bend in outer West & North urban distance
            float riverY = GroundY + 0.22f;
            CreateVisualMesh(groundRoot, "CityRiver_NorthReach", _cubeMesh,
                new Vector3(0f, riverY, -114f), Quaternion.identity, new Vector3(580f, 0.12f, 24f), _riverMat);
            CreateVisualMesh(groundRoot, "CityRiver_WestReach", _cubeMesh,
                new Vector3(-114f, riverY, 0f), Quaternion.identity, new Vector3(24f, 0.12f, 580f), _riverMat);

            // Warm golden embankment rim lights bordering the river
            foreach (float edge in new[] { -101.6f, -126.4f })
            {
                CreateVisualMesh(groundRoot, "RiverEmbankmentN", _cubeMesh,
                    new Vector3(0f, riverY + 0.12f, edge), Quaternion.identity, new Vector3(580f, 0.10f, 0.35f), _curbGlowMat);
                CreateVisualMesh(groundRoot, "RiverEmbankmentW", _cubeMesh,
                    new Vector3(edge, riverY + 0.12f, 0f), Quaternion.identity, new Vector3(0.35f, 0.10f, 580f), _curbGlowMat);
            }
        }

        private void EnsureSkylineCameraClipRange()
        {
            var cams = FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < cams.Length; i++)
            {
                Camera cam = cams[i];
                if (cam == null || cam.orthographic || cam.gameObject.scene != gameObject.scene) continue;
                // Only extend main/world perspective cameras (never touch the 40m wardrobe camera or 2m UI camera)
                if (cam.farClipPlane >= 100f && cam.farClipPlane < 1150f)
                {
                    cam.farClipPlane = 1150f;
                }
            }
        }

        private void BuildTwilightHorizonRing()
        {
            var horizonRoot = new GameObject("TwilightAtmosphericHorizon").transform;
            horizonRoot.SetParent(_lifeRoot, false);

            // Outer cylindrical twilight dusk haze ring (radius 490m) — completely eliminates hard black horizon edge
            CreateVisualMesh(horizonRoot, "HorizonHazeRing_Outer", _horizonOuterRingMesh,
                Vector3.zero, Quaternion.identity, Vector3.one, _horizonOuterMat);

            // Inner atmospheric dusk veil (radius 265m) — softly bathes outer towers in twilight mist
            CreateVisualMesh(horizonRoot, "HorizonHazeRing_Inner", _horizonInnerRingMesh,
                Vector3.zero, Quaternion.identity, Vector3.one, _horizonInnerMat);

            // Outer ground-plane fade skirt (radius 135m..540m at y=-37.65m) blending city ground smoothly into twilight plum
            CreateVisualMesh(horizonRoot, "GroundHorizonFadeSkirt", _groundFadeSkirtMesh,
                new Vector3(0f, GroundY + 0.35f, 0f), Quaternion.identity, Vector3.one, _groundFadeSkirtMat);
        }

        private void CreateGroundPatch(Transform parent, string name, float x, float z, float width, float depth)
        {
            var r = CreateVisualMesh(parent, name, _quadMesh, new Vector3(x, GroundY, z),
                Quaternion.Euler(90f, 0f, 0f), new Vector3(width, depth, 1f), _groundMat);
            // Share the UV origin across all four patches; no seams or exposed box edges.
            Vector4 st = new Vector4(width, depth, x - width * .5f, z - depth * .5f) / 24f;
            _mpb.Clear();
            _mpb.SetVector("_BaseMap_ST", st);
            _mpb.SetVector("_EmissionMap_ST", st);
            r.SetPropertyBlock(_mpb);
        }

        private void BuildOccupiedOffices(MeshRenderer[] renderers)
        {
            var patterns = new Texture2D[4];
            var finishes = new Dictionary<(Material source, int pattern, int depth), Material>();
            foreach (var renderer in renderers)
            {
                if (renderer.gameObject.scene != gameObject.scene || renderer.bounds.size.y < 15f) continue;
                bool rectangular = renderer.name == "OfficeTower" || renderer.name.StartsWith("LobbyCityTower_", StringComparison.Ordinal);
                bool tower = rectangular;
                for (Transform node = renderer.transform; !tower && node != null; node = node.parent)
                    tower = node.name.StartsWith("f1_skyline_", StringComparison.Ordinal) || node.name.StartsWith("HeroSkyline_", StringComparison.Ordinal);
                if (!tower) continue;

                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var original = slots[i];
                    if (!original) continue;
                    if (!rectangular && !original.name.StartsWith("Mat_Sky_Glass", StringComparison.Ordinal)
                        && !original.name.StartsWith("Mat_Evo_Glass", StringComparison.Ordinal)) continue;
                    bool urpLit = original.HasProperty("_EmissionMap");
                    string map = urpLit ? "_EmissionMap" : "emissiveTexture";
                    int emission = Shader.PropertyToID(urpLit ? "_EmissionColor" : "emissiveFactor");
                    if (!original.HasProperty(map) || !original.HasProperty(emission)) continue;

                    Vector3 center = renderer.bounds.center;
                    float distance = new Vector2(center.x, center.z).magnitude;
                    int depth = Mathf.RoundToInt(3f * Mathf.InverseLerp(55f, 285f, distance));
                    // Across the distant blocks the light crest follows a diagonal, not a random
                    // pulse per tower. Reuse the four window-pattern slots as its phase bands.
                    bool distant = depth > 0;
                    float seed = distant ? Mathf.Repeat((center.x + .63f * center.z) / 180f, 1f)
                        : Mathf.Repeat(center.x * .231f + center.z * .173f, 1f);
                    int variant = Mathf.Min(patterns.Length - 1, (int)(seed * patterns.Length));
                    var key = (original, variant, depth);
                    if (!finishes.TryGetValue(key, out var occupied))
                    {
                        // Retain every other surface/UV. Repeated towers share one animated finish.
                        occupied = Track(new Material(original));
                        if (!patterns[variant]) patterns[variant] = GenerateOfficeWindows(variant);
                        occupied.SetTexture(map, patterns[variant]);
                        occupied.EnableKeyword(urpLit ? "_EMISSION" : "_EMISSIVE");
                        float gain = Mathf.Lerp(.95f, .52f, depth / 3f);
                        occupied.SetColor(emission, Color.white * gain);
                        finishes.Add(key, occupied);
                        float phase = distant ? -(variant + .5f) / patterns.Length : seed;
                        _officeLights.Add(new OfficeLightGroup { Material = occupied, Emission = emission,
                            Phase = phase * Mathf.PI * 2f, Tempo = distant ? .24f : 1f, Gain = gain });
                    }
                    slots[i] = occupied;
                    renderer.sharedMaterials = slots;
                    _offices.Add(new OfficeFacade { Renderer = renderer, Slot = i, Original = original, Occupied = occupied });
                }
            }
        }

        private Texture2D GenerateOfficeWindows(int variant)
        {
            // The authored glass UV tile is sixteen bays by thirty-two storeys. Neighbouring
            // bays share a suite's lighting; closed suites and half-drawn blinds break the rows.
            const int size = 256, bayWidth = 16, storeyHeight = 8;
            var pixels = new Color32[size * size];
            var random = new System.Random(4813 + variant * 193);
            for (int row = 0; row < size; row += storeyHeight)
            {
                for (int bay = 0; bay < size / bayWidth;)
                {
                    int end = Mathf.Min(size / bayWidth, bay + random.Next(2, 6));
                    if (random.NextDouble() < .39)
                    {
                        Color lamp = random.NextDouble() < .54 ? new Color(1f, .78f, .51f) : new Color(.62f, .82f, 1f);
                        int height = random.Next(4, 7);
                        for (int column = bay; column < end; column++)
                        {
                            Color32 pane = lamp * Mathf.Lerp(.58f, 1f, (float)random.NextDouble());
                            for (int y = storeyHeight - height - 1; y < storeyHeight - 1; y++)
                                for (int x = 2; x < bayWidth - 2; x++)
                                    pixels[(row + y) * size + column * bayWidth + x] = pane;
                        }
                    }
                    bay = end;
                }
            }
            var texture = Track(new Texture2D(size, size, TextureFormat.RGBA32, true));
            texture.name = "OccupiedOfficeWindows_" + variant;
            texture.filterMode = FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            return texture;
        }

        private void BuildRooftopCapsAndBeacons(MeshRenderer[] allRenderers, bool spiresOnly = false)
        {
            var roofRoot = new GameObject("SkyscraperRooftopsAndBeacons").transform;
            roofRoot.SetParent(_lifeRoot, false);

            var beacons = new List<BeaconEntry>(160);
            var existingBeaconPositions = new List<Vector2>(64);

            // Collect existing AviationBeacon positions so we don't duplicate on the exact same mast
            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null || r.gameObject.scene != gameObject.scene) continue;
                if (r.name.IndexOf("AviationBeacon", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Vector3 p = r.transform.position;
                    existingBeaconPositions.Add(new Vector2(p.x, p.z));
                }
            }

            var rng = new System.Random(202607);
            int cappedCount = 0;

            void AddBeacon(Vector3 bulbPos, float scale)
            {
                var core = CreateVisualMesh(roofRoot, $"SkylineBeaconCore_{beacons.Count}", _sphereMesh,
                    bulbPos, Quaternion.identity, Vector3.one * (.22f * scale), _beaconCoreMat);
                var halo = CreateVisualMesh(roofRoot, $"SkylineBeaconHalo_{beacons.Count}", _sphereMesh,
                    bulbPos, Quaternion.identity, Vector3.one * (.52f * scale), _beaconHaloMat);
                beacons.Add(new BeaconEntry
                {
                    CoreRenderer = core,
                    HaloRenderer = halo,
                    Phase = (float)rng.NextDouble(),
                    Speed = .28f + .15f * (float)rng.NextDouble()
                });
            }

            for (int i = 0; i < allRenderers.Length; i++)
            {
                var r = allRenderers[i];
                if (r == null || r.gameObject.scene != gameObject.scene) continue;
                // Only cap the rectangular sections emitted by the scene builders. An imported
                // glazed spire already has its own crown; its world bounds are not a roof outline.
                string nm = r.name;
                var parent = r.transform.parent;
                if (!parent) continue;
                // This imported tower has one mesh, ending in a centred antenna. Sleeve its
                // existing tip with a lamp instead of placing a generic box roof across the spire.
                if (nm == "f1_skyline_glass_tower" || parent.name == "f1_skyline_glass_tower")
                {
                    Bounds spire = r.localBounds;
                    AddBeacon(r.transform.TransformPoint(new Vector3(spire.center.x, spire.max.y, spire.center.z)), 2.4f);
                    continue;
                }
                if (spiresOnly) continue;
                bool isCrown = nm == "Crown" || nm == "FederationCrown";
                bool isTwistingTop = nm == "TwistingTowerFloor" && r.bounds.center.y > 27f;
                bool isLobbyTower = nm.StartsWith("LobbyCityTower_", StringComparison.Ordinal);
                if (!isCrown && !isTwistingTop && !isLobbyTower) continue;
                bool cityGeometry = isLobbyTower ? parent.name == "LobbyNightCityBackdrop"
                    : parent.name.EndsWith("_Skyline", StringComparison.Ordinal);
                if (!cityGeometry) continue;

                Transform tr = r.transform;
                Bounds b = r.bounds;
                Vector3 center = b.center;
                Vector3 lossy = tr.lossyScale;
                float footprintX = Mathf.Max(1.2f, Mathf.Abs(lossy.x));
                float footprintZ = Mathf.Max(1.2f, Mathf.Abs(lossy.z));
                float topY = b.max.y;
                Quaternion rotY = Quaternion.Euler(0f, tr.eulerAngles.y, 0f);

                // Clean dark matte rooftop cap slightly above tower top (hides stretched window UV!)
                CreateVisualMesh(
                    roofRoot,
                    $"RoofCap_{cappedCount}",
                    _cubeMesh,
                    new Vector3(center.x, topY + 0.08f, center.z),
                    rotY,
                    new Vector3(footprintX + 0.10f, 0.16f, footprintZ + 0.10f),
                    _roofCapMat);
                cappedCount++;

                // Rooftop HVAC mechanical units on visible tower roofs & crowns
                if (Mathf.Min(footprintX, footprintZ) >= 3.2f && topY > -14f)
                {
                    float hx = Mathf.Clamp(footprintX * (0.24f + 0.12f * (float)rng.NextDouble()), 1.0f, 3.4f);
                    float hz = Mathf.Clamp(footprintZ * (0.24f + 0.12f * (float)rng.NextDouble()), 1.0f, 3.4f);
                    float hh = 0.65f + 0.55f * (float)rng.NextDouble();
                    Vector3 localOffset = new Vector3(
                        (float)(rng.NextDouble() * 0.32 - 0.16) * footprintX,
                        0.16f + hh * 0.5f,
                        (float)(rng.NextDouble() * 0.32 - 0.16) * footprintZ);
                    Vector3 hvacPos = new Vector3(center.x, topY, center.z) + rotY * localOffset;
                    CreateVisualMesh(roofRoot, $"RoofHVAC_{cappedCount}", _cubeMesh, hvacPos, rotY, new Vector3(hx, hh, hz), _hvacMat);

                    if (Mathf.Min(footprintX, footprintZ) >= 5.5f)
                    {
                        Vector3 localOffset2 = new Vector3(-localOffset.x * 0.85f, 0.16f + hh * 0.35f, -localOffset.z * 0.85f);
                        CreateVisualMesh(roofRoot, $"RoofHVACSub_{cappedCount}", _cubeMesh,
                            new Vector3(center.x, topY, center.z) + rotY * localOffset2, rotY,
                            new Vector3(hx * 0.65f, hh * 0.7f, hz * 0.65f), _hvacMat);
                    }
                }

                // Mount blinking red aviation beacons on crowns, twisting tower top, and tall towers without one nearby
                if (topY <= 4f) continue;

                bool hasNearbyBeacon = false;
                for (int k = 0; k < existingBeaconPositions.Count; k++)
                {
                    Vector2 ep = existingBeaconPositions[k];
                    float dx = ep.x - center.x;
                    float dz = ep.y - center.z;
                    if (dx * dx + dz * dz < 9f)
                    {
                        hasNearbyBeacon = true;
                        break;
                    }
                }

                if (!hasNearbyBeacon)
                {
                    float mastH = isTwistingTop ? 3.2f : (1.5f + 1.4f * (float)rng.NextDouble());
                    Vector3 mastBase = new Vector3(center.x, topY + 0.16f, center.z);
                    CreateVisualMesh(roofRoot, $"BeaconMast_{beacons.Count}", _cubeMesh,
                        mastBase + Vector3.up * (mastH * 0.5f), Quaternion.identity,
                        new Vector3(0.11f, mastH, 0.11f), _mastMat);

                    AddBeacon(mastBase + Vector3.up * (mastH + .14f), 1f);
                    existingBeaconPositions.Add(new Vector2(center.x, center.z));
                }
            }

            _beacons = beacons.ToArray();
        }

        private void BuildSkyscraperMediaFacades(MeshRenderer[] allRenderers)
        {
            var mediaRoot = new GameObject("SkyscraperMediaFacades").transform;
            mediaRoot.SetParent(_lifeRoot, false);

            // These flat strips fit the orthogonal office facades, not the sculpted glass spires.
            var panels = new List<MediaFacadePanel>(32);
            var rng = new System.Random(202612);

            Color[] paletteA =
            {
                new Color(0.35f, 0.78f, 1.00f),
                new Color(0.98f, 0.72f, 0.38f),
                new Color(0.42f, 0.85f, 0.96f),
                new Color(0.95f, 0.64f, 0.36f),
            };
            Color[] paletteB =
            {
                new Color(0.95f, 0.68f, 0.36f),
                new Color(0.45f, 0.84f, 1.00f),
                new Color(0.68f, 0.56f, 1.00f),
                new Color(0.38f, 0.88f, 0.82f),
            };

            for (int i = 0; i < allRenderers.Length && panels.Count < 22; i++)
            {
                var r = allRenderers[i];
                if (r == null || r.gameObject.scene != gameObject.scene || r.name != "OfficeTower") continue;

                Bounds b = r.bounds;
                Vector3 c = b.center;
                float distXZ = Mathf.Sqrt(c.x * c.x + c.z * c.z);
                if (distXZ < 46f || distXZ > 340f) continue;
                if (b.size.y < 18f || b.size.x < 4.5f || b.size.z < 4.5f) continue;

                // Mount a crisp horizontal architectural crown/facade band flush on the side facing the office (0,0,0)
                bool faceAlongX = Mathf.Abs(c.x) >= Mathf.Abs(c.z);
                float bandY = b.max.y - 1.5f;
                Vector3 pos;
                Vector3 scale;
                if (faceAlongX)
                {
                    float signX = c.x > 0f ? -1f : 1f;
                    pos = new Vector3(c.x + signX * (b.extents.x + 0.08f), bandY, c.z);
                    scale = new Vector3(0.14f, 0.36f, Mathf.Clamp(b.size.z * 0.86f, 3.2f, 14f));
                }
                else
                {
                    float signZ = c.z > 0f ? -1f : 1f;
                    pos = new Vector3(c.x, bandY, c.z + signZ * (b.extents.z + 0.08f));
                    scale = new Vector3(Mathf.Clamp(b.size.x * 0.86f, 3.2f, 14f), 0.36f, 0.14f);
                }

                int palIdx = panels.Count % paletteA.Length;
                var mr = CreateVisualMesh(mediaRoot, $"TowerMediaBand_{panels.Count}", _cubeMesh,
                    pos, Quaternion.identity, scale, _mediaFacadeMat);
                panels.Add(new MediaFacadePanel
                {
                    Renderer = mr,
                    BaseA = paletteA[palIdx],
                    BaseB = paletteB[palIdx],
                    Speed = 0.38f + 0.24f * (float)rng.NextDouble(),
                    Phase = (float)rng.NextDouble() * 6.28f,
                    BaseIntensity = 1.45f
                });
            }

            _mediaPanels = panels.ToArray();
        }

        private void BuildLobbyAvenueTraffic()
        {
            var avenueRoot = new GameObject("LobbyAvenuePassingCars").transform;
            avenueRoot.SetParent(_lifeRoot, false);

            // Same-lane cars keep their headway, including across the hidden ends of the route.
            const float span = 44f;
            var carSpecs = new (float laneX, float startZ, float dir, float speed)[]
            {
                (-27.5f, -36.0f,  1f, 13.5f),
                (-30.3f, -20.5f, -1f, 15.0f),
                (-27.5f,  -5.5f,  1f, 13.5f),
                (-30.3f,   4.8f, -1f, 15.0f),
                (-27.5f,  19.5f,  1f, 13.5f),
                (-30.3f,  34.0f, -1f, 15.0f),
            };
            _lobbyCars = new LobbyStreetCar[carSpecs.Length];

            for (int i = 0; i < carSpecs.Length; i++)
            {
                var sp = carSpecs[i];
                var carGo = new GameObject($"LobbyStreetCar_{i}");
                carGo.transform.SetParent(avenueRoot, false);
                carGo.transform.position = new Vector3(sp.laneX, LobbyStreetY, sp.startZ);
                carGo.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, sp.dir), Vector3.up);

                var body = CreateVisualMesh(carGo.transform, "Chassis", _sedanMesh,
                    Vector3.zero, Quaternion.identity, Vector3.one, _carBodyMat);
                body.sharedMaterials = _sedanFinishes;
                CreateVisualMesh(carGo.transform, "Headlights", _lampPair,
                    new Vector3(0f, .43f, 2.08f), Quaternion.identity, Vector3.one, _lobbyHeadlightMat);
                // Volumetric forward headlight cones tilted slightly down onto the night avenue
                CreateVisualMesh(carGo.transform, "HeadlightConeL", _searchlightMesh,
                    new Vector3(-0.57f, 0.43f, 2.12f), Quaternion.Euler(94f, -2.5f, 0f), new Vector3(0.17f, 0.058f, 0.17f), _lobbyHeadlightConeMat);
                CreateVisualMesh(carGo.transform, "HeadlightConeR", _searchlightMesh,
                    new Vector3( 0.57f, 0.43f, 2.12f), Quaternion.Euler(94f,  2.5f, 0f), new Vector3(0.17f, 0.058f, 0.17f), _lobbyHeadlightConeMat);
                CreateVisualMesh(carGo.transform, "Taillights", _lampPair,
                    new Vector3(0f, .46f, -2.08f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, _taillightMat);
                CreateVisualMesh(carGo.transform, "HeadWash", _quadMesh,
                    new Vector3(0f, .025f, 4.6f), Quaternion.Euler(90f, 0f, 0f), new Vector3(3.6f, 6.8f, 1f), _lobbyHeadlightWashMat);
                CreateVisualMesh(carGo.transform, "TailWash", _quadMesh,
                    new Vector3(0f, .025f, -3.4f), Quaternion.Euler(90f, 0f, 0f), new Vector3(2.6f, 3.8f, 1f), _taillightWashMat);

                _lobbyCars[i] = new LobbyStreetCar
                {
                    Root = carGo.transform,
                    LaneX = sp.laneX,
                    TravelZ = sp.startZ,
                    Direction = sp.dir,
                    Speed = sp.speed,
                    Span = span
                };
            }
        }

        private void BuildLobbySidewalkPedestrians()
        {
            var pedRoot = new GameObject("LobbySidewalkPedestrians").transform;
            pedRoot.SetParent(_lifeRoot, false);

            // 6 animated walking night pedestrians on the west lobby sidewalk (X = -15.2..-17.4, Y = -3.95, Z = -16..+16)
            // Positioned cleanly away from benches/planters so 4 are immediately visible through lobby glass on frame 0
            const float span = 16f;
            var specs = new (float laneX, float startZ, float dir, float speed, float phase, int coatIdx, int accentIdx, bool hasBag)[]
            {
                (-17.30f, -3.0f,  1f, 1.32f, 0.4f, 0, 0, true),
                (-17.10f,  0.9f, -1f, 1.24f, 1.9f, 1, 1, false),
                (-15.25f,  4.4f,  1f, 1.18f, 3.1f, 2, 2, true),
                (-17.40f, -7.4f,  1f, 1.38f, 4.5f, 1, 0, true),
                (-15.20f, -5.4f, -1f, 1.26f, 2.6f, 0, 2, false),
                (-17.20f,  9.2f, -1f, 1.22f, 5.2f, 2, 1, true),
            };

            Material[] coatMats = { _pedCoatCharcoalMat, _pedCoatNavyMat, _pedCoatEspressoMat };
            Material[] accentMats = { _pedAccentAmberMat, _pedAccentTerracottaMat, _pedAccentCreamMat };

            _lobbyPedestrians = new LobbyPedestrian[specs.Length];

            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                Material coatMat = coatMats[sp.coatIdx % coatMats.Length];
                Material accentMat = accentMats[sp.accentIdx % accentMats.Length];

                var go = new GameObject($"NightPedestrian_{i}");
                go.transform.SetParent(pedRoot, false);
                go.transform.position = new Vector3(sp.laneX, -3.95f, sp.startZ);
                go.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0f, sp.dir), Vector3.up);

                // Body pivot for subtle vertical step bob
                var bodyPivot = new GameObject("BodyPivot").transform;
                bodyPivot.SetParent(go.transform, false);

                float initSwing = Mathf.Sin(sp.phase);
                bodyPivot.localPosition = new Vector3(0f, Mathf.Abs(initSwing) * 0.036f, 0f);

                // Left & Right Legs (hip pivots at Y = 0.82)
                var leftLegPivot = new GameObject("LeftLegPivot").transform;
                leftLegPivot.SetParent(bodyPivot, false);
                leftLegPivot.localPosition = new Vector3(-0.10f, 0.82f, 0f);
                leftLegPivot.localRotation = Quaternion.Euler(initSwing * 22f, 0f, 0f);
                CreateVisualMesh(leftLegPivot, "LegMesh", _capsuleMesh,
                    new Vector3(0f, -0.40f, 0f), Quaternion.identity, new Vector3(0.14f, 0.42f, 0.15f), _pedTrouserMat);

                var rightLegPivot = new GameObject("RightLegPivot").transform;
                rightLegPivot.SetParent(bodyPivot, false);
                rightLegPivot.localPosition = new Vector3(0.10f, 0.82f, 0f);
                rightLegPivot.localRotation = Quaternion.Euler(-initSwing * 22f, 0f, 0f);
                CreateVisualMesh(rightLegPivot, "LegMesh", _capsuleMesh,
                    new Vector3(0f, -0.40f, 0f), Quaternion.identity, new Vector3(0.14f, 0.42f, 0.15f), _pedTrouserMat);

                // Tailored dark winter overcoat (lower skirt + upper torso)
                CreateVisualMesh(bodyPivot, "CoatSkirt", _cubeMesh,
                    new Vector3(0f, 0.86f, 0f), Quaternion.identity, new Vector3(0.38f, 0.42f, 0.24f), coatMat);
                CreateVisualMesh(bodyPivot, "CoatTorso", _cubeMesh,
                    new Vector3(0f, 1.24f, 0f), Quaternion.identity, new Vector3(0.42f, 0.44f, 0.24f), coatMat);

                // Warm scarf collar + hanging front tail
                CreateVisualMesh(bodyPivot, "WarmScarfCollar", _cubeMesh,
                    new Vector3(0f, 1.47f, 0.01f), Quaternion.identity, new Vector3(0.26f, 0.11f, 0.23f), accentMat);
                CreateVisualMesh(bodyPivot, "WarmScarfTail", _cubeMesh,
                    new Vector3(0.06f, 1.27f, 0.13f), Quaternion.Euler(0f, 0f, -6f), new Vector3(0.09f, 0.32f, 0.05f), accentMat);

                // Head + dark hair cap
                CreateVisualMesh(bodyPivot, "Head", _sphereMesh,
                    new Vector3(0f, 1.64f, 0f), Quaternion.identity, new Vector3(0.21f, 0.24f, 0.22f), _pedSkinMat);
                CreateVisualMesh(bodyPivot, "HairCap", _sphereMesh,
                    new Vector3(0f, 1.69f, -0.02f), Quaternion.identity, new Vector3(0.22f, 0.18f, 0.23f), _pedHairMat);

                // Left & Right Arms (shoulder pivots at Y = 1.40)
                var leftArmPivot = new GameObject("LeftArmPivot").transform;
                leftArmPivot.SetParent(bodyPivot, false);
                leftArmPivot.localPosition = new Vector3(-0.25f, 1.40f, 0f);
                leftArmPivot.localRotation = Quaternion.Euler(-initSwing * 15f, 0f, 0f);
                CreateVisualMesh(leftArmPivot, "ArmMesh", _capsuleMesh,
                    new Vector3(0f, -0.27f, 0f), Quaternion.identity, new Vector3(0.11f, 0.30f, 0.11f), coatMat);

                var rightArmPivot = new GameObject("RightArmPivot").transform;
                rightArmPivot.SetParent(bodyPivot, false);
                rightArmPivot.localPosition = new Vector3(0.25f, 1.40f, 0f);
                rightArmPivot.localRotation = Quaternion.Euler(initSwing * 15f, 0f, 0f);
                CreateVisualMesh(rightArmPivot, "ArmMesh", _capsuleMesh,
                    new Vector3(0f, -0.27f, 0f), Quaternion.identity, new Vector3(0.11f, 0.30f, 0.11f), coatMat);

                // Optional warm-accented shoulder bag / briefcase
                if (sp.hasBag)
                {
                    CreateVisualMesh(rightArmPivot, "ShoulderBag", _cubeMesh,
                        new Vector3(0.06f, -0.46f, 0.04f), Quaternion.identity, new Vector3(0.12f, 0.26f, 0.30f), accentMat);
                }

                _lobbyPedestrians[i] = new LobbyPedestrian
                {
                    Root = go.transform,
                    BodyPivot = bodyPivot,
                    LeftLeg = leftLegPivot,
                    RightLeg = rightLegPivot,
                    LeftArm = leftArmPivot,
                    RightArm = rightArmPivot,
                    LaneX = sp.laneX,
                    TravelZ = sp.startZ,
                    Direction = sp.dir,
                    Speed = sp.speed,
                    Span = span,
                    Phase = sp.phase
                };
            }
        }

        private void BuildHighwayTraffic()
        {
            var trafficRoot = new GameObject("TwilightHighwayTraffic").transform;
            trafficRoot.SetParent(_lifeRoot, false);

            // 4 corridors x 24 cars = 96 gliding headlight/taillight streaks
            const int carsPerCorridor = 24;
            const float corridorSpan = 205f;
            float[] corridorCenters = { -56f, 56f, -56f, 56f };
            var rng = new System.Random(9001);

            _cars = new TrafficCar[4 * carsPerCorridor];
            int idx = 0;

            for (int c = 0; c < 4; c++)
            {
                bool alongX = c < 2;
                bool isPrimeWindowAvenue = (c == 0 || c == 2); // North (Z=-56) & West (X=-56) panoramic views
                float centerCoord = corridorCenters[c];

                float washW = isPrimeWindowAvenue ? 3.60f : 2.80f;
                float washLen = isPrimeWindowAvenue ? 6.40f : 4.80f;

                for (int k = 0; k < carsPerCorridor; k++)
                {
                    float dir = (k % 2 == 0) ? 1f : -1f;
                    bool outerLane = k % 4 >= 2;
                    float laneOffset = dir * (outerLane ? 2.82f : 0.92f);
                    float laneCoord = centerCoord + laneOffset;
                    float startTravel = -corridorSpan + (k / (float)carsPerCorridor) * (corridorSpan * 2f)
                        + (float)(rng.NextDouble() * 10.0 - 5.0);
                    float speed = (outerLane ? 17f : 22f) + c;

                    var carGo = new GameObject($"Car_{c}_{k}");
                    carGo.transform.SetParent(trafficRoot, false);
                    Vector3 forward = alongX ? new Vector3(dir, 0f, 0f) : new Vector3(0f, 0f, dir);
                    carGo.transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
                    carGo.transform.position = alongX
                        ? new Vector3(startTravel, TrafficY, laneCoord)
                        : new Vector3(laneCoord, TrafficY, startTravel);

                    CreateVisualMesh(carGo.transform, "Chassis", _trafficSilhouette,
                        Vector3.zero, Quaternion.identity, Vector3.one, _carBodyMat);
                    CreateVisualMesh(carGo.transform, "Headlights", _lampPair,
                        new Vector3(0f, .43f, 2.08f), Quaternion.identity, Vector3.one, _headlightMat);
                    CreateVisualMesh(carGo.transform, "Taillights", _lampPair,
                        new Vector3(0f, .46f, -2.08f), Quaternion.Euler(0f, 180f, 0f), Vector3.one, _taillightMat);

                    // Soft additive road-surface light wash for clear night-traffic visibility from Floor 1 windows
                    CreateVisualMesh(carGo.transform, "HeadlightRoadWash", _quadMesh,
                        new Vector3(0f, .025f, 4.1f), Quaternion.Euler(90f, 0f, 0f), new Vector3(washW, washLen, 1f), _headlightWashMat);
                    CreateVisualMesh(carGo.transform, "TaillightRoadWash", _quadMesh,
                        new Vector3(0f, .025f, -3.2f), Quaternion.Euler(90f, 0f, 0f), new Vector3(washW, washLen * .65f, 1f), _taillightWashMat);

                    _cars[idx++] = new TrafficCar
                    {
                        Root = carGo.transform,
                        CorridorIndex = c,
                        LaneCoord = laneCoord,
                        Travel = startTravel,
                        Direction = dir,
                        Speed = speed,
                        Span = corridorSpan
                    };
                }
            }
        }

        private static void SetCraftPose(in AerialCraft c, float t)
        {
            float a = t * c.AngularSpeed + c.Phase;
            Vector3 pos;
            Vector3 vel;

            if (c.FigureEight)
            {
                float sinA = Mathf.Sin(a);
                float cosA = Mathf.Cos(a);
                float sin2A = Mathf.Sin(2f * a);
                float cos2A = Mathf.Cos(2f * a);
                pos = new Vector3(
                    c.Center.x + sinA * c.RadiusX,
                    c.Center.y + Mathf.Sin(a * 1.7f) * c.BobAmp,
                    c.Center.z + sin2A * 0.5f * c.RadiusZ);
                vel = new Vector3(
                    cosA * c.RadiusX * c.AngularSpeed,
                    Mathf.Cos(a * 1.7f) * c.BobAmp * 1.7f * c.AngularSpeed,
                    cos2A * c.RadiusZ * c.AngularSpeed);
            }
            else
            {
                float cosA = Mathf.Cos(a);
                float sinA = Mathf.Sin(a);
                pos = new Vector3(
                    c.Center.x + cosA * c.RadiusX,
                    c.Center.y + Mathf.Sin(a * 2.1f) * c.BobAmp,
                    c.Center.z + sinA * c.RadiusZ);
                vel = new Vector3(
                    -sinA * c.RadiusX * c.AngularSpeed,
                    Mathf.Cos(a * 2.1f) * c.BobAmp * 2.1f * c.AngularSpeed,
                    cosA * c.RadiusZ * c.AngularSpeed);
            }

            c.Root.position = pos;
            c.Rotor.localRotation = Quaternion.Euler(0f, Mathf.Repeat(t * 430f + c.Phase * Mathf.Rad2Deg, 360f), 0f);
            if (vel.sqrMagnitude > 0.001f)
            {
                Quaternion heading = Quaternion.LookRotation(vel.normalized, Vector3.up);
                // Lean into the turn (opposite banks on the two lobes of the courier route).
                Vector3 offset = pos - c.Center;
                float angularSpeedSquared = c.AngularSpeed * c.AngularSpeed;
                float ax = -offset.x * angularSpeedSquared;
                float az = -offset.z * angularSpeedSquared * (c.FigureEight ? 4f : 1f);
                float groundSpeed = Mathf.Sqrt(vel.x * vel.x + vel.z * vel.z);
                float lateralAcceleration = (vel.x * az - vel.z * ax) / Mathf.Max(.01f, groundSpeed);
                float bank = Mathf.Clamp(Mathf.Atan2(lateralAcceleration, 9.81f) * Mathf.Rad2Deg, -18f, 18f);
                c.Root.rotation = heading * Quaternion.Euler(0f, 0f, bank);
            }
        }

        private void BuildAerialTraffic()
        {
            var aerialRoot = new GameObject("SkylineAerialLife").transform;
            aerialRoot.SetParent(_lifeRoot, false);

            // 12 cruising sleek 2026 executive eVTOLs / delivery drones weaving outside all 4 window faces
            // (including 4 closer mid-altitude craft at eye level right outside Floor 1 panoramic glass!)
            var specs = new (Vector3 center, float rx, float rz, float bob, float speed, float phase, bool fig8, float scale)[]
            {
                (new Vector3(-72f, 12.5f, -58f), 26f, 22f, 1.4f, 0.22f, 0.0f, true,  1.05f),
                (new Vector3( 76f, 21.0f, -64f), 28f, 20f, 1.8f, 0.18f, 1.1f, false, 1.15f),
                (new Vector3(-90f,  7.5f,  28f), 20f, 34f, 1.2f, 0.25f, 2.3f, true,  1.00f),
                (new Vector3( 72f, 22.0f,  42f), 24f, 30f, 1.6f, 0.16f, 3.6f, false, 1.25f),
                (new Vector3( -8f, 14.5f, -84f), 46f, 16f, 1.5f, 0.19f, 4.4f, true,  1.10f),
                (new Vector3( 12f, 26.0f,  86f), 44f, 18f, 2.0f, 0.14f, 5.2f, false, 1.30f),
                (new Vector3(-82f,  4.8f, -12f), 14f, 28f, 0.9f, 0.27f, 1.9f, false, 0.95f),
                (new Vector3( 66f, 21.5f, -18f), 15f, 32f, 1.1f, 0.23f, 3.1f, true,  1.05f),
                // Closer Floor 1 eye-level aerial life (clearly visible through panoramic windows!)
                (new Vector3(  0f,  4.2f, -50f), 32f,  7f, 0.8f, 0.26f, 0.7f, false, 0.92f),
                (new Vector3(-58f,  3.6f,   2f), 3.5f, 12f, 0.7f, 0.28f, 2.5f, false, 0.88f),
                (new Vector3( 49f,  5.0f,   8f),  7f, 26f, 0.8f, 0.24f, 4.1f, true,  0.90f),
                (new Vector3(  2f,  6.2f,  62f), 30f,  8f, 0.9f, 0.22f, 5.4f, false, 0.95f),
            };

            _crafts = new AerialCraft[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                var craftGo = new GameObject($"NightAerialCraft_{i}");
                craftGo.transform.SetParent(aerialRoot, false);
                craftGo.transform.localScale = Vector3.one * sp.scale;

                // Sleek dark aerodynamic fuselage + swept wings + vertical tail fin (NO blocky cubes!)
                CreateVisualMesh(craftGo.transform, "AerodynamicHull", _aerialCraftMesh,
                    Vector3.zero, Quaternion.identity, Vector3.one, _droneHullMat);

                var rotor = new GameObject("Rotor").transform;
                rotor.SetParent(craftGo.transform, false);
                rotor.localPosition = new Vector3(0f, .27f, .12f);
                CreateVisualMesh(rotor, "RotorBladeA", _cubeMesh,
                    Vector3.zero, Quaternion.identity, new Vector3(2.15f, 0.025f, 0.09f), _droneHullMat);
                CreateVisualMesh(rotor, "RotorBladeB", _cubeMesh,
                    Vector3.zero, Quaternion.Euler(0f, 90f, 0f), new Vector3(2.15f, 0.025f, 0.09f), _droneHullMat);

                // Crisp, compact aviation navigation lights: Port Red, Starboard Green, Tail White Strobe, Nose Glint
                CreateVisualMesh(craftGo.transform, "NavLight_Red", _sphereMesh,
                    new Vector3(-1.36f, 0.02f, -0.30f), Quaternion.identity, Vector3.one * 0.17f, _navRedMat);
                CreateVisualMesh(craftGo.transform, "NavLight_Green", _sphereMesh,
                    new Vector3(1.36f, 0.02f, -0.30f), Quaternion.identity, Vector3.one * 0.17f, _navGreenMat);
                CreateVisualMesh(craftGo.transform, "NavLight_Nose", _sphereMesh,
                    new Vector3(0f, -0.04f, 1.66f), Quaternion.identity, Vector3.one * 0.13f, _navNoseMat);
                var strobe = CreateVisualMesh(craftGo.transform, "NavLight_Strobe", _sphereMesh,
                    new Vector3(0f, 0.56f, -1.62f), Quaternion.identity, Vector3.one * 0.20f, _navStrobeMat);

                _crafts[i] = new AerialCraft
                {
                    Root = craftGo.transform,
                    Rotor = rotor,
                    StrobeRenderer = strobe,
                    Center = sp.center,
                    RadiusX = sp.rx,
                    RadiusZ = sp.rz,
                    BobAmp = sp.bob,
                    AngularSpeed = sp.speed,
                    Phase = sp.phase,
                    FigureEight = sp.fig8,
                    StrobeOffset = i * 0.17f
                };

                SetCraftPose(in _crafts[i], Application.isPlaying ? Time.time : 0f);
            }
        }

        private void BuildRooftopSearchlights()
        {
            var slRoot = new GameObject("TwilightRooftopSearchlights").transform;
            slRoot.SetParent(_lifeRoot, false);

            var configs = new (Vector3 pos, float baseYaw, float yawAmp, float tiltBase, float tiltAmp, float speed, float phase, Material mat)[]
            {
                (new Vector3(-70f, 22f, -40f),  35f, 38f, 18f, 11f, 0.24f, 0.0f, _searchlightWarmMat),
                (new Vector3( 74f, 16f, -62f), -42f, 44f, 22f, 12f, 0.19f, 2.2f, _searchlightCoolMat),
            };

            _searchlights = new SearchlightEntry[configs.Length];
            for (int i = 0; i < configs.Length; i++)
            {
                var cfg = configs[i];
                var pivotGo = new GameObject($"RooftopSearchlight_{i}");
                pivotGo.transform.SetParent(slRoot, false);
                pivotGo.transform.position = cfg.pos;

                CreateVisualMesh(pivotGo.transform, "Beam", _searchlightMesh,
                    Vector3.zero, Quaternion.identity, Vector3.one, cfg.mat);

                _searchlights[i] = new SearchlightEntry
                {
                    Pivot = pivotGo.transform,
                    BaseYaw = cfg.baseYaw,
                    YawAmp = cfg.yawAmp,
                    TiltBase = cfg.tiltBase,
                    TiltAmp = cfg.tiltAmp,
                    Speed = cfg.speed,
                    Phase = cfg.phase
                };
            }
        }

        private void BuildDriftingTwilightHaze()
        {
            var hazeRoot = new GameObject("TwilightDriftingHaze").transform;
            hazeRoot.SetParent(_lifeRoot, false);

            var specs = new (Vector3 pos, float yaw, Vector3 scale, Vector3 driftAxis, float span, float speed, float phase, bool warm)[]
            {
                (new Vector3(-135f,  10f, -125f),  45f, new Vector3(130f, 34f, 1f), new Vector3( 1f, 0f, -1f).normalized, 18f, 0.035f, 0.0f, true),
                (new Vector3( 135f,  16f, -128f), -45f, new Vector3(135f, 36f, 1f), new Vector3( 1f, 0f,  1f).normalized, 16f, 0.028f, 1.4f, false),
                (new Vector3(   0f,  22f, -162f),   0f, new Vector3(165f, 40f, 1f), Vector3.right,                         22f, 0.030f, 2.7f, true),
                (new Vector3(-164f,   4f,   12f),  90f, new Vector3(150f, 32f, 1f), Vector3.forward,                       20f, 0.032f, 0.9f, true),
                (new Vector3( 162f,   8f,   18f), -90f, new Vector3(150f, 32f, 1f), Vector3.forward,                       19f, 0.026f, 3.8f, false),
                (new Vector3(   0f,  14f,  160f), 180f, new Vector3(165f, 38f, 1f), Vector3.right,                         20f, 0.029f, 4.5f, false),
                (new Vector3(-120f, -12f,   95f), 130f, new Vector3(115f, 28f, 1f), new Vector3( 1f, 0f,  1f).normalized, 14f, 0.038f, 2.1f, true),
                (new Vector3( 122f, -10f,  102f),-130f, new Vector3(115f, 28f, 1f), new Vector3(-1f, 0f,  1f).normalized, 14f, 0.033f, 5.1f, false),
            };

            _hazeLayers = new HazeLayer[specs.Length];
            for (int i = 0; i < specs.Length; i++)
            {
                var sp = specs[i];
                var r = CreateVisualMesh(hazeRoot, $"TwilightHaze_{i}", _quadMesh,
                    sp.pos, Quaternion.Euler(0f, sp.yaw, 0f), sp.scale,
                    sp.warm ? _hazeWarmMat : _hazeIndigoMat);
                _hazeLayers[i] = new HazeLayer
                {
                    Transform = r.transform,
                    Anchor = sp.pos,
                    DriftAxis = sp.driftAxis,
                    DriftSpan = sp.span,
                    DriftSpeed = sp.speed,
                    Phase = sp.phase
                };
            }
        }

        private static MeshRenderer CreateVisualMesh(Transform parent, string name, Mesh mesh, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return mr;
        }
    }
}
