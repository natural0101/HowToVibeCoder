using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Floor2;
using HowToVibeCoder.Floor3;
using HowToVibeCoder.Player;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Core
{
    /// <summary>A temporary, real CAD cabin masks scene replacement behind closed doors.</summary>
    public sealed partial class CampaignLiftTransition : MonoBehaviour
    {
        private static CampaignLiftTransition _instance;
        public static bool IsActive => _instance;
        public static int DestinationFloor => _instance ? _instance._nextFloor : 0;
        public static event Action<int> OnCompleted;
        private enum Stage { Closing, Moving, Leveling, Opening, Leaving, Returning }
        private Stage _stage;
        private int _nextFloor, _departureFloor;
        private string _departureScene;
        private float _time, _wait, _oldTimeScale;
        private bool _queued, _arrived, _cleaned, _success;
        private bool _sharedDeparture;
        private bool _discoverAfterSceneStart;
        private bool _cursorVisible;
        private CursorLockMode _cursorLock;
        private Transform _left, _right;
        private Camera _camera;
        private TextMeshPro _indicator;
        private TMP_FontAsset _indicatorFont;
        private Mesh _indicatorFrame;
        private Material _doorReveal;
        private AudioSource _motor, _effects, _radio;
        private AudioListener _passenger;
        private Vector3 _departureCenter;
        private bool _inDestination;
        private Vector2 _look;
        private float _sensitivity;
        private AudioClip _motorClip;
        private readonly Dictionary<Behaviour, bool> _behaviours = new();
        private readonly Dictionary<Renderer, bool> _renderers = new();
        private const float DoorTravel = 1.21f;
        public const float TravelSeconds = 20f;
        private const float CloseSeconds = .85f, LevelSeconds = .45f;
        private const float OpenSeconds = 1f, ExitSeconds = 1.15f;
        public const float RideSeconds = CloseSeconds + TravelSeconds + LevelSeconds + OpenSeconds + ExitSeconds;
        public const float ReviewTimeout = RideSeconds + 15f;
        private const float StoreyHeight = 5f;
        private const int CabinLayer = 29;
        private static readonly Vector3 ArrivalCenter = new Vector3(0, 0, 27.2f);

        public static bool TryBegin(int nextFloor)
        {
            if (IsActive || GameSaveSystem.IsTravelPending) return false;
            if (!GameSaveSystem.CanTravelToFloor(nextFloor, out string reason))
            { GameStateManager.Instance?.RequestBanner(reason, 4f); return false; }
            // Build synchronously on an active root: even a partially built cabin and its
            // model asset owners must receive OnDestroy if a mesh or font is unavailable.
            var root = new GameObject("CampaignLiftTransition");
            var lift = root.AddComponent<CampaignLiftTransition>();
            try
            {
                lift._nextFloor = nextFloor; lift._departureFloor = GameStateManager.Instance.CurrentFloor;
                lift._departureScene = SceneManager.GetActiveScene().name;
                lift._oldTimeScale = Time.timeScale;
                lift._cursorVisible = Cursor.visible; lift._cursorLock = Cursor.lockState;
                lift._sensitivity = PlayerLookPreferences.ReadSensitivity();
                lift.BuildCabin();
                _instance = lift;
                DontDestroyOnLoad(root);
                if (Floor2Director.Instance && nextFloor == 3) Floor2Director.Instance.CompleteFloor();
                if (Floor3Director.Instance && nextFloor == 4) Floor3Director.Instance.CompleteFloor();
                SceneManager.sceneLoaded += lift.SceneLoaded;
                GameSaveSystem.OnTravelArrived += lift.Arrived;
                lift.HoldScene(); Time.timeScale = 0;
                Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false;
                lift.PlayDoor();
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[CampaignLift] Cabin unavailable: " + ex.Message);
                lift.Cleanup();
                root.SetActive(false);
                Destroy(root);
                GameStateManager.Instance?.RequestBanner(LocalizationDB.T("Кабина лифта недоступна. Смена осталась на текущем этаже.", "Lift cabin unavailable. Your shift remains on this floor."), 4f);
                return false;
            }
        }

        private GameObject Model(string name, Vector3 position, float yaw = 0)
        {
            var go = RuntimeModelLoader.TryInstantiateModel("Environment", name, transform);
            if (!go || go.GetComponentsInChildren<Renderer>(true).Length == 0) throw new InvalidOperationException("Missing imported CAD model: " + name);
            go.transform.localPosition = position; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            foreach (var collider in go.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
            return go;
        }
        private void BuildCabin()
        {
            // Same geometry, scale and door pockets as Floor1SceneBuilder.BuildLiftPortals.
            transform.position = _departureFloor == 1 ? new Vector3(0, 0, -4) : new Vector3(0, 0, -27.5f);
            _departureCenter = transform.position;
            if (_departureFloor > 1) transform.rotation = Quaternion.Euler(0, 180, 0);
            // The moving passenger car has its own fit-out inside the existing structural shell.
            // Leave the full-width waiting areas and their interactable panels on the landings.
            Model("elevator_cabin_upper_shell", Vector3.zero);
            var facade = Model("elevator_lobby_facade", new Vector3(0, 0, -4.5f), 180);
            foreach (var renderer in facade.GetComponentsInChildren<Renderer>())
                if (renderer.name.EndsWith("_marquee", StringComparison.Ordinal)) renderer.enabled = false;
            _left = Model("elevator_door_leaf", new Vector3(-.603f, 1.264f, -4.605f), 180).transform;
            _right = Model("elevator_door_leaf", new Vector3(.603f, 1.264f, -4.605f), 180).transform;
            var controls = Model("prop_elevator_cabin_panel", new Vector3(ConsoleX, 1.38f, FasciaZ + .015f));
            // Keep the leaf's directional grain and normal map; tint only the recessed returns.
            var steel = FindCadRenderer(_left, "_steel");
            if (steel && steel.sharedMaterial)
            {
                _doorReveal = new Material(steel.sharedMaterial) { name = "Lift brushed graphite reveal" };
                var tint = new Color(.20f, .22f, .25f);
                if (_doorReveal.HasProperty("baseColorFactor")) _doorReveal.SetColor("baseColorFactor", tint);
                else _doorReveal.color = tint;
                FinishDoorwayReveal(transform, _doorReveal);
            }
            var cameraObject = new GameObject("LiftPassengerCamera"); cameraObject.transform.SetParent(transform, false);
            _camera = cameraObject.AddComponent<Camera>();
            if (PlayerFPSController.Instance && PlayerFPSController.Instance.PlayerCamera) _camera.CopyFrom(PlayerFPSController.Instance.PlayerCamera);
            _camera.depth = 1000; _camera.targetTexture = null; _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(.06f, .045f, .03f); _camera.fieldOfView = 65;
            _camera.nearClipPlane = .03f; _camera.farClipPlane = 100; _camera.cullingMask = ~0;
            cameraObject.transform.localPosition = PassengerEye;
            cameraObject.transform.localRotation = Quaternion.Euler(0, 180, 0);
            BuildFloorIndicator(facade, controls);
            FitPassengerCar(facade.transform);
            _motor = gameObject.AddComponent<AudioSource>(); _motor.spatialBlend = 0; _motor.loop = true;
            _effects = gameObject.AddComponent<AudioSource>(); _effects.spatialBlend = 0;
            _motorClip = GameAssetRegistry.Instance ? GameAssetRegistry.Instance.GetAudio("SFX/lift_motor") : null;
            _motor.playOnAwake = false;
            _motor.clip = _motorClip;
            var speaker = new GameObject("CabinRadio");
            speaker.transform.SetParent(transform, false);
            speaker.transform.localPosition = RadioGrille;
            _radio = speaker.AddComponent<AudioSource>();
            _radio.playOnAwake = false;
            _radio.volume = 0;
            _radio.spatialBlend = .58f;
            _radio.minDistance = 3;
            _radio.dopplerLevel = 0;
            _radio.clip = GameAssetRegistry.Instance ? GameAssetRegistry.Instance.GetMusicAudio("music_lift_radio") : null;
            // While the car passes through the slab the passenger sees only its interior.
            foreach (var child in GetComponentsInChildren<Transform>(true)) child.gameObject.layer = CabinLayer;
            SetDoors(1);
        }

        private static MeshRenderer FindCadRenderer(Transform model, string suffix)
        {
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
                if (part.name.EndsWith(suffix, StringComparison.Ordinal)) return part;
            return null;
        }

        public static void FinishDoorwayReveal(Transform model, Material finish, Action<MeshRenderer> recordOverride = null)
        {
            foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!part.name.EndsWith("_reveal", StringComparison.Ordinal)) continue;
                part.sharedMaterial = finish;
                recordOverride?.Invoke(part);
            }
        }

        public static void FinishCabinHandrails(Transform interior)
        {
            // The CAD already has Ø48 mm brass grips. Seat them on short wall returns
            // with a crimp collar at each end, in the unscaled interior's coordinate system.
            var railRenderer = FindCadRenderer(interior, "_brass_hi");
            if (!railRenderer) return;
            var cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            foreach (int side in new[] { -1, 1 })
                foreach (float z in new[] { -3.67f, -.73f })
                {
                    Fitting("Grip collar", side * 4.10f, z, new Vector3(.060f, .022f, .060f), Quaternion.Euler(90, 0, 0));
                    Fitting("Wall return", side * 4.166f, z, new Vector3(.034f, .058f, .034f), Quaternion.Euler(0, 0, 90));
                }

            void Fitting(string name, float x, float z, Vector3 scale, Quaternion rotation)
            {
                var part = new GameObject(name).transform;
                part.SetParent(interior, false);
                part.SetLocalPositionAndRotation(new Vector3(x, .94f, z), rotation);
                part.localScale = scale;
                part.gameObject.AddComponent<MeshFilter>().sharedMesh = cylinder;
                part.gameObject.AddComponent<MeshRenderer>().sharedMaterial = railRenderer.sharedMaterial;
            }
        }
        private void BuildFloorIndicator(GameObject facade, GameObject controls)
        {
            // A 720 x 200 mm fixture seated against the CAD upper cabin wall, below the ceiling seam.
            // Its 32 mm housing reuses the control panel's finishes and the authored sign face.
            Mesh sourceFace = null;
            foreach (var filter in facade.GetComponentsInChildren<MeshFilter>(true))
                if (filter.name.EndsWith("_marquee", StringComparison.Ordinal)) { sourceFace = filter.sharedMesh; break; }
            if (!sourceFace) throw new InvalidOperationException("Missing CAD lift sign face");
            Material steel = null, brass = null, dark = null;
            foreach (var renderer in controls.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material) continue;
                    if (material.name.StartsWith("mat_cabin_steel", StringComparison.Ordinal)) steel = material;
                    else if (material.name.StartsWith("mat_cabin_brass", StringComparison.Ordinal)) brass = material;
                    else if (material.name.StartsWith("mat_cabin_dark", StringComparison.Ordinal)) dark = material;
                }
            if (!steel || !brass || !dark) throw new InvalidOperationException("Missing CAD lift panel finishes");
            var panel = new GameObject("CabinFloorDisplay"); panel.transform.SetParent(transform, false);
            panel.transform.localPosition = new Vector3(0, 2.715f, FasciaZ);
            _indicatorFrame = new Mesh { name = "Lift indicator enclosure", subMeshCount = 2 };
            BuildIndicatorFrame(_indicatorFrame);
            panel.AddComponent<MeshFilter>().sharedMesh = _indicatorFrame;
            var frameRenderer = panel.AddComponent<MeshRenderer>();
            frameRenderer.sharedMaterials = new[] { steel, brass };
            frameRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Mesh bounds remain available on non-readable imported meshes in a player build.
            var face = new GameObject("CabinFloorDisplayFace"); face.transform.SetParent(panel.transform, false);
            var bounds = sourceFace.bounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0) throw new InvalidOperationException("Invalid CAD lift sign bounds");
            var scale = new Vector3(.696f / bounds.size.x, .176f / bounds.size.y, 1);
            face.transform.localScale = scale;
            face.transform.localPosition = new Vector3(0, 0, .030f) - Vector3.Scale(bounds.center, scale);
            face.AddComponent<MeshFilter>().sharedMesh = sourceFace;
            var faceRenderer = face.AddComponent<MeshRenderer>(); faceRenderer.sharedMaterial = dark;
            faceRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var font = GameAssetRegistry.Instance ? GameAssetRegistry.Instance.GetFont("06_JetBrains_Mono.ttf") : null;
            if (!font) throw new InvalidOperationException("Missing registered 06_JetBrains_Mono font");
            _indicatorFont = TMP_FontAsset.CreateFontAsset(font, 90, 9,
                UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 512, 512, AtlasPopulationMode.Dynamic, false);
            if (!_indicatorFont || !_indicatorFont.TryAddCharacters("0123456789\u2191 FM.kg", out string missing))
                throw new InvalidOperationException("Lift font cannot supply all floor indicator glyphs");
            _indicatorFont.name = "Lift JetBrains Mono";
            _indicatorFont.atlasPopulationMode = AtlasPopulationMode.Static;
            var label = new GameObject("CabinFloorIndicator"); label.transform.SetParent(panel.transform, false);
            label.transform.localPosition = Vector3.forward * .034f;
            label.transform.localRotation = Quaternion.Euler(0, 180, 0);
            _indicator = label.AddComponent<TextMeshPro>(); _indicator.font = _indicatorFont;
            _indicator.isOrthographic = false; _indicator.fontSize = 1.4f; _indicator.enableAutoSizing = false;
            _indicator.alignment = TextAlignmentOptions.Midline;
            _indicator.color = new Color(1, .83f, .43f);
            _indicator.rectTransform.sizeDelta = new Vector2(.64f, .148f);
            _indicator.textWrappingMode = TextWrappingModes.NoWrap;
            _indicator.text = _departureFloor.ToString("00");
        }
        private static void BuildIndicatorFrame(Mesh mesh)
        {
            // Bevelled, chamfer-cornered enclosure: structural sides and one continuous brass rim.
            var vertices = new List<Vector3>(); var sides = new List<int>(); var rim = new List<int>();
            Vector3[] Ring(float width, float height, float corner, float z)
            {
                float x = width * .5f, y = height * .5f;
                return new[] { new Vector3(-x + corner, -y, z), new Vector3(x - corner, -y, z),
                    new Vector3(x, -y + corner, z), new Vector3(x, y - corner, z),
                    new Vector3(x - corner, y, z), new Vector3(-x + corner, y, z),
                    new Vector3(-x, y - corner, z), new Vector3(-x, -y + corner, z) };
            }
            void Join(Vector3[] a, Vector3[] b, List<int> indices)
            {
                for (int i = 0; i < a.Length; i++)
                {
                    int j = (i + 1) % a.Length, n = vertices.Count;
                    vertices.Add(a[i]); vertices.Add(a[j]); vertices.Add(b[j]); vertices.Add(b[i]);
                    indices.Add(n); indices.Add(n + 1); indices.Add(n + 2);
                    indices.Add(n); indices.Add(n + 2); indices.Add(n + 3);
                }
            }
            var rear = Ring(.72f, .20f, .012f, 0);
            var shoulder = Ring(.72f, .20f, .012f, .026f);
            var front = Ring(.712f, .192f, .010f, .032f);
            var aperture = Ring(.696f, .176f, .008f, .032f);
            Join(rear, shoulder, sides); Join(shoulder, front, sides); Join(front, aperture, rim);
            mesh.SetVertices(vertices); mesh.SetTriangles(sides, 0); mesh.SetTriangles(rim, 1);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
        }
        private void PlayDoor()
        {
            var clip = GameAssetRegistry.Instance ? GameAssetRegistry.Instance.GetSfxAudio("door_slide") : null;
            if (!clip) return;
            // The first cue is played before LateUpdate has applied the player's volume settings.
            _effects.volume = SfxVolume;
            _effects.PlayOneShot(clip, .7f);
        }
        private static float SfxVolume
        {
            get
            {
                var audio = StudioAudioSystem.Instance;
                return audio ? audio.MasterVolume * audio.SfxVolume : .7f;
            }
        }
        private void Hold(Behaviour component)
        {
            if (!component || component.transform.IsChildOf(transform)) return;
            if (!_behaviours.ContainsKey(component)) _behaviours.Add(component, component.enabled);
            component.enabled = false;
        }
        private void Hide(Renderer renderer)
        {
            if (!renderer || renderer.transform.IsChildOf(transform)) return;
            if (!_renderers.ContainsKey(renderer)) _renderers.Add(renderer, renderer.enabled);
            renderer.enabled = false;
        }
        private void HoldScene()
        {
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None)) Hold(listener);
            if (!_passenger) _passenger = _camera.gameObject.AddComponent<AudioListener>();
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None)) Hold(camera);
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) Hold(canvas);
            var p = PlayerFPSController.Instance; if (p)
            {
                Hold(p); foreach (var renderer in p.GetComponentsInChildren<Renderer>(true)) Hide(renderer);
            }
            Hold(WeaponSystem.Instance);
            // Fixed copies of the cabin have their own lamps. Leaving those on adds
            // a second set of moving specular highlights when approaching the landing.
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.name == "CabinWarmLight" && (light.transform.position - transform.position).sqrMagnitude < 100)
                    Hold(light);
            // Remove coincident original cabin surfaces only, retaining the actual hallway view.
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if ((renderer.bounds.center - transform.position).sqrMagnitude > 100) continue;
                for (Transform ancestor = renderer.transform; ancestor; ancestor = ancestor.parent)
                    if (ancestor.name.StartsWith("elevator_", StringComparison.Ordinal) ||
                        ancestor.name == "NorthElevatorCabinPanel") { Hide(renderer); break; }
            }
        }
        private void SetDoors(float open)
        {
            _left.localPosition = new Vector3(-.603f - DoorTravel * open, 1.264f, -4.605f);
            _right.localPosition = new Vector3(.603f + DoorTravel * open, 1.264f, -4.605f);
        }
        // Zero velocity and acceleration at the stops, including the handoff to the player camera.
        private static float EaseTravel(float progress)
        {
            float t = Mathf.Clamp01(progress);
            return t * t * t * (10f + t * (6f * t - 15f));
        }
        private void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _discoverAfterSceneStart = true;
            if (_stage == Stage.Returning)
            {
                if (scene.name == _departureScene) _arrived = true;
                HoldScene(); return;
            }
            _inDestination = true;
            transform.SetPositionAndRotation(ArrivalCenter - Vector3.up * StoreyHeight, Quaternion.identity);
            SetDoors(0); HoldScene(); Time.timeScale = 0;
        }
        private void Ascend(float volume)
        {
            // Integrate a smooth velocity ramp at each end, with constant speed in between.
            const float ramp = 2.5f;
            float t = Mathf.Clamp(_time, 0, TravelSeconds);
            float edge = Mathf.Min(t, TravelSeconds - t);
            float u = Mathf.Clamp01(edge / ramp);
            float speed = Mathf.SmoothStep(0, 1, u);
            float distance = edge < ramp ? ramp * u * u * u * (1 - .5f * u) : edge - .5f * ramp;
            float progress = distance / (TravelSeconds - ramp);
            if (t > TravelSeconds / 2) progress = 1 - progress;
            transform.position = _inDestination
                ? ArrivalCenter - Vector3.up * ((1 - progress) * StoreyHeight)
                : _departureCenter + Vector3.up * (progress * StoreyHeight);

            if (_heightIndex)
                _heightIndex.localPosition = new Vector3(-ConsoleX, ScaleBottom + progress * ScaleTravel, FasciaZ + .025f);

            float inertia = Mathf.Sin(u * Mathf.PI) * (t < ramp ? -1 : 1);
            _camera.transform.localPosition = PassengerEye + Vector3.up * (.024f * inertia + .001f * speed * Mathf.Sin(t * 14));
            // Keep look input local to the passenger camera. Ease back to the doorway
            // as the car brakes instead of snapping to the player's restored heading.
            if (t > .3f && t < TravelSeconds - ramp && Cursor.lockState == CursorLockMode.Locked)
            {
                _look += GameInput.MouseDelta * _sensitivity;
                _look.x = Mathf.Clamp(_look.x, -85f, 85f);
                _look.y = Mathf.Clamp(_look.y, -50f, 42f);
            }
            float recenter = Mathf.SmoothStep(0, 1, (TravelSeconds - t) / ramp);
            _camera.transform.localRotation = Quaternion.Euler(-_look.y * recenter, 180 + _look.x * recenter, 0);
            // Pulse only the up arrow. The destination stays legible at constant brightness.
            if (!_indicator.havePropertiesChanged && _indicator.textInfo.characterCount > 0)
            {
                var arrow = _indicator.textInfo.characterInfo[0];
                if (arrow.character == '↑' && arrow.isVisible)
                {
                    var colors = _indicator.textInfo.meshInfo[arrow.materialReferenceIndex].colors32;
                    byte alpha = (byte)(255 - 140 * speed * Mathf.Pow(Mathf.Sin(t * 1.8f), 2));
                    for (int i = 0; i < 4; i++) colors[arrow.vertexIndex + i].a = alpha;
                    _indicator.UpdateVertexData(TMP_VertexDataUpdateFlags.Colors32);
                }
            }
            _motor.volume = volume * .26f * speed;
            _motor.pitch = .86f + .19f * speed;
            var audio = StudioAudioSystem.Instance;
            float fade = Mathf.SmoothStep(0, 1, t / .7f) * Mathf.SmoothStep(0, 1, (TravelSeconds - t) / 2f);
            _radio.volume = audio ? audio.MasterVolume * audio.MusicVolume * .84f * fade : 0;
        }
        private void Arrived(int floor) { if (floor == _nextFloor) _arrived = true; }
        private float _travelClock, _radioLag;

        // The streaming decoder can start late while the next scene activates.
        // Measure the lag, not the sample deltas: a 1024-sample DSP block must
        // not quantize the lift camera. Neither a missing nor a stalled device
        // can hold the passenger here indefinitely.
        private void AdvanceTravel(float step)
        {
            _travelClock += step;
            if (_radio.clip && _radio.isPlaying)
            {
                const float bufferSlack = .04f, maxSlip = 1.5f;
                float played = (float)_radio.timeSamples / _radio.clip.frequency;
                _radioLag = Mathf.Max(_radioLag, Mathf.Min(maxSlip, _travelClock - played - bufferSlack));
            }
            _time = Mathf.Max(_time, _travelClock - _radioLag);
        }

        private void LateUpdate()
        {
            if (_cleaned) return;
            float dt = Mathf.Min(.1f, GameStateManager.UnscaledStep);
            if (_stage == Stage.Moving) AdvanceTravel(GameStateManager.UnscaledStep);
            else _time += dt;
            if (_discoverAfterSceneStart)
            {
                HoldScene();
                _discoverAfterSceneStart = false;
            }
            // A blocking scene load is not time spent waiting for its Start coroutine.
            else _wait += dt;
            foreach (var entry in _behaviours) if (entry.Key && entry.Key.enabled) entry.Key.enabled = false;
            foreach (var entry in _renderers) if (entry.Key && entry.Key.enabled) entry.Key.enabled = false;
            Time.timeScale = 0;
            float volume = SfxVolume;
            _effects.volume = volume;
            switch (_stage)
            {
                case Stage.Closing:
                    SetDoors(1 - EaseTravel(_time / CloseSeconds));
                    if (_time < CloseSeconds) break;
                    SetDoors(0); _stage = Stage.Moving;
                    _time = _wait = _travelClock = _radioLag = 0;
                    _indicator.text = "↑  " + _nextFloor.ToString("00");
                    _camera.cullingMask = 1 << CabinLayer;
                    _motor.volume = 0;
                    if (_motorClip) _motor.Play();
                    if (_radio.clip) { _radio.Play(); _tuner.enabled = true; }
                    // A scene change or a failed rollback can discard the source
                    // manager and the guest role before FinishAbort runs.
                    _sharedDeparture = GameSaveSystem.PersonalSlotProtected;
                    _queued = true;
                    if (!GameSaveSystem.QueueTravelToFloor(_nextFloor)) { Abort(false); return; }
                    Time.timeScale = 0;
                    break;
                case Stage.Moving:
                    // Keep the car travelling until the destination checkpoint is actually committed.
                    Ascend(volume);
                    if (!_arrived && (GameSaveSystem.TravelFailureReason != null || _wait > 20)) { Abort(true); return; }
                    if (_time >= TravelSeconds && _arrived)
                    {
                        _stage = Stage.Leveling;
                        _motor.Stop();
                        _radio.Stop();
                        _tuner.enabled = false;
                        _camera.cullingMask = ~0;
                        _time = 0;
                        _indicator.text = _nextFloor.ToString("00");
                        _indicator.color = new Color(.62f, 1f, .84f);
                        _camera.transform.localPosition = PassengerEye;
                    }
                    break;
                case Stage.Leveling:
                    if (_time < LevelSeconds) break;
                    _stage = Stage.Opening;
                    _time = 0;
                    PlayDoor();
                    break;
                case Stage.Opening:
                    SetDoors(EaseTravel(_time / OpenSeconds));
                    if (_time >= OpenSeconds) { _stage = Stage.Leaving; _time = 0; }
                    break;
                case Stage.Leaving:
                    _camera.transform.localPosition = Vector3.Lerp(PassengerEye, new Vector3(0, 1.65f, -7.2f), EaseTravel(_time / ExitSeconds));
                    if (_time >= ExitSeconds) Finish();
                    break;
                case Stage.Returning:
                    if ((_arrived && !GameSaveSystem.IsLoadPending) || _wait > 20) FinishAbort();
                    break;
            }
        }
        private void Abort(bool restoreDeparture)
        {
            _motor.Stop();
            _radio.Stop();
            _tuner.enabled = false;
            if (restoreDeparture && _queued && GameSaveSystem.RestoreTravelDeparture())
            { _stage = Stage.Returning; _time = _wait = 0; _arrived = false; return; }
            FinishAbort();
        }
        private void FinishAbort()
        {
            Cleanup();
            Destroy(gameObject);
            bool atDeparture = SceneManager.GetActiveScene().name == _departureScene;
            var game = GameStateManager.Instance;
            // A returning team can be looking at a different screen after
            // host migration. Rebind the cursor after Cleanup restored the old lock.
            if (atDeparture && game && game.CurrentFloor == 1 && game.HasHostWorld && !GameSaveSystem.IsLoadPending)
                game.SetScreen(game.CurrentScreen, true);
            GameStateManager.Instance?.RequestBanner(atDeparture
                ? LocalizationDB.T("Поездка отменена. Смена осталась на этаже отправления.",
                    "Journey cancelled. Your shift remains on the departure floor.", "行程已取消。班次仍在出发楼层。")
                : _sharedDeparture || GameSaveSystem.PersonalSlotProtected
                    ? LocalizationDB.T("Поездка прервана. Командная смена не записана в личное сохранение.",
                        "Trip interrupted. The team shift was not written to your personal save.", "行程中断。团队班次未写入个人存档。")
                    : LocalizationDB.T("Поездка прервана. В меню выбери «Продолжить», чтобы вернуться к отправлению.",
                        "Trip interrupted. Choose Continue in the menu to return to the departure floor.", "行程中断。请在菜单中选择继续游戏，返回出发楼层。"), 4f);
        }
        private void Finish()
        {
            // Finish can be called again before Destroy runs; only a real, arrived trip may speak.
            if (_cleaned || _success || !_queued || !_arrived || _stage != Stage.Leaving) return;
            _success = true;
            Destroy(gameObject); // Deferred; a throwing completion listener cannot strand the cabin.
            var p = PlayerFPSController.Instance;
            if (p) p.RestoreSavedPose(new Vector3(0, .05f, 20), 180, 0, p.Health, p.Stamina);
            Cleanup();
            if (GameStateManager.Instance) GameStateManager.Instance.SetScreen(GameScreen.Playing, true);
            Time.timeScale = 1;
            FloorArrivalNarrative.QueueAfterLift(_nextFloor);
            OnCompleted?.Invoke(_nextFloor);
        }
        private void Cleanup()
        {
            if (_cleaned) return; _cleaned = true;
            if (_instance != this) return;
            SceneManager.sceneLoaded -= SceneLoaded; GameSaveSystem.OnTravelArrived -= Arrived;
            if (_passenger) _passenger.enabled = false;
            foreach (var pair in _behaviours) if (pair.Key) pair.Key.enabled = pair.Value;
            foreach (var pair in _renderers) if (pair.Key) pair.Key.enabled = pair.Value;
            if (_camera) _camera.enabled = false;
            if (_motor) _motor.Stop();
            if (_radio) _radio.Stop();
            Time.timeScale = _success ? 1 : _oldTimeScale;
            if (!_success) { Cursor.lockState = _cursorLock; Cursor.visible = _cursorVisible; }
            _instance = null;
        }
        private void OnDestroy()
        {
            Cleanup(); _motorClip = null;
            if (_doorReveal) Destroy(_doorReveal);
            if (_indicatorFrame) Destroy(_indicatorFrame);
            if (_heightIndexMesh) Destroy(_heightIndexMesh);
            if (_fitOut) Destroy(_fitOut);
            if (_indicatorFont)
            {
                foreach (var atlas in _indicatorFont.atlasTextures) if (atlas) Destroy(atlas);
                if (_indicatorFont.material) Destroy(_indicatorFont.material);
                Destroy(_indicatorFont);
            }
        }
    }
}
