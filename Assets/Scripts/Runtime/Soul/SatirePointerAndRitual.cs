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
    public enum PingTargetCategory
    {
        WaterPuddle,
        VibeCoder,
        Veronika,
        SlotMachine777,
        ServerOrP1,
        Boss,
        Elevator,
        CoffeeMachine,
        EmptyOrGeneric
    }

    /// <summary>
    /// Two soulful interaction keys for How to Vibe Coder:
    /// 1) [T] Satire Pager Pointer: raycasts center screen, identifies target (cooler puddle, vibe coder,
    ///    Veronika, 777 slot machine, server/P1, boss, elevator, coffee machine, or empty space),
    ///    spawns a 3D world ping marker, plays pager chirp, broadcasts co-op gesture, and delivers
    ///    a contextual line or a short exchange in the current locale.
    /// 2) [J] "Синхронизация!" Ritual (Rock & Stone style): raises a procedural 90s enamel mug in
    ///    first-person view, shouts a toast, triggers drone spin, and grants +5% speed buff for 6s (15s CD).
    /// </summary>
    public sealed partial class SatirePointerAndRitual : MonoBehaviour
    {
        public static SatirePointerAndRitual Instance { get; private set; }

        public const float PingCooldown = 1.15f;
        public const float PingMaxDistance = 32f;
        public const float PingMarkerLifetime = 4.5f;

        public const float SyncBuffDuration = 6.0f;
        public const float SyncCooldown = 15.0f;
        public const float SyncSpeedMultiplier = 1.05f;
        public const float MugSaluteDuration = 1.35f;

        public bool IsSyncBuffActive => _syncBuffTimer > 0f;
        public float SyncBuffRemaining => Mathf.Max(0f, _syncBuffTimer);
        public float SyncCooldownRemaining => Mathf.Max(0f, _syncCooldownTimer);
        public event Action<PingTargetCategory, Vector3> OnPagerPinged;
        public event Action OnSyncRitualTriggered;

        private readonly Dictionary<PingTargetCategory, int> _categoryCursors = new Dictionary<PingTargetCategory, int>();
        private int _toastCursor;

        private float _pingCooldownTimer;
        private float _syncCooldownTimer;
        private float _syncBuffTimer;

        private PlayerFPSController _buffedPlayer;

        // Read a multiplier at the movement step, never write back a stale
        // walk speed after a slow zone has acquired or released the player.
        internal static float ToastPace(PlayerFPSController player)
        {
            var radio = Instance;
            return radio && radio.IsSyncBuffActive && radio._buffedPlayer == player
                ? SyncSpeedMultiplier : 1f;
        }

        // 3D Ping Marker
        private GameObject _pingMarkerRoot;
        private readonly RaycastHit[] _pingHits = new RaycastHit[32];
        private PagerFrogPin _pin;
        private BugFrogNPC _frogPin;
        private float _pingMarkerTimer;

        // 3D First-person Enamel Mug prop
        private GameObject _mugRoot;
        private CoffeeGesture _gesture;
        private Material[] _mugMaterials = Array.Empty<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var host = new GameObject("SatirePointerAndRitual_Soul");
            DontDestroyOnLoad(host);
            host.AddComponent<SatirePointerAndRitual>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildPingMarker();
        }

        private void OnEnable()
        {
            if (Instance == this) SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            CancelActiveEffects();
        }

        private void OnDestroy()
        {
            if (_pingMarkerRoot != null) Destroy(_pingMarkerRoot);
            _pin?.Release();
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Additive) CancelActiveEffects();
        }

        private void CancelActiveEffects()
        {
            RemoveSpeedBuff();
            _pingMarkerTimer = 0f;
            _frogPin = null;
            _toastPartner = null;
            _lastRadioLine = null;
            if (_pingMarkerRoot != null) _pingMarkerRoot.SetActive(false);
            ClearMug();
        }

        private void ClearMug()
        {
            if (_mugRoot != null)
            {
                _mugRoot.SetActive(false);
                Destroy(_mugRoot);
            }
            _mugRoot = null;
            _gesture = null;
            foreach (var material in _mugMaterials)
                if (material != null) Destroy(material);
            _mugMaterials = Array.Empty<Material>();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_pingCooldownTimer > 0f) _pingCooldownTimer = Mathf.Max(0f, _pingCooldownTimer - dt);
            if (_syncCooldownTimer > 0f) _syncCooldownTimer = Mathf.Max(0f, _syncCooldownTimer - dt);

            UpdateSpeedBuff(dt);
            UpdatePingMarker(dt);

            var gsm = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            // Keep maintaining existing effects during an interruption.
            // New gestures wait for control to return to the player. E gets
            // first claim on the shared pin in a simultaneous hire request.
            if (!gsm || !player || !player.isActiveAndEnabled || gsm.CurrentScreen != GameScreen.Playing ||
                gsm.ScreenChangedFrame == Time.frameCount || Floor2.VibeCodePromptSystem.IsModalOpen ||
                Floor2.VibeCodePromptSystem.ClosedFrame == Time.frameCount || GameInput.GetKeyDown(KeyCode.E)) return;

            if (GameInput.GetKeyDown(KeyCode.T) && _pingCooldownTimer <= 0f)
            {
                ExecutePagerPing(player, gsm);
            }

            else if (!player.IsDowned && GameInput.GetKeyDown(KeyCode.J))
            {
                TryExecuteSyncRitual(player, gsm);
            }
        }

        private void ExecutePagerPing(PlayerFPSController player, GameStateManager gsm)
        {
            _pingCooldownTimer = PingCooldown;

            Camera cam = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
            if (cam == null) return;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            RaycastHit[] hits = _pingHits;
            int hitCount = Physics.RaycastNonAlloc(ray, hits, PingMaxDistance, ~0, QueryTriggerInteraction.Collide);
            if (hitCount == hits.Length)
            {
                // A full non-alloc buffer need not contain the nearest hit.
                hits = Physics.RaycastAll(ray, PingMaxDistance, ~0, QueryTriggerInteraction.Collide);
                hitCount = hits.Length;
            }

            RaycastHit? validHit = null;
            for (int i = 0; i < hitCount; i++)
            {
                if (validHit.HasValue && hits[i].distance >= validHit.Value.distance) continue;
                var col = hits[i].collider;
                if (col == null) continue;
                if (col.transform.IsChildOf(player.transform)) continue;
                if (_pingMarkerRoot != null && col.transform.IsChildOf(_pingMarkerRoot.transform)) continue;
                if (InternDroneCompanion.Instance != null && col.transform.IsChildOf(InternDroneCompanion.Instance.transform)) continue;
                validHit = hits[i];
            }

            PingTargetCategory category = PingTargetCategory.EmptyOrGeneric;
            Vector3 markerPos = ray.origin + ray.direction * 8f;

            if (validHit.HasValue)
            {
                markerPos = validHit.Value.point;
                category = ClassifyHit(validHit.Value.collider, gsm);
            }

            _toastPartner = null;
            if (RadioFree() && !player.IsDowned)
                Say(gsm, Inspect(validHit?.collider, category, gsm), 3.6f);
            PlacePing(markerPos, category, validHit?.collider.GetComponentInParent<BugFrogNPC>());
        }

        // Share T's visible marker, gesture, cooldown and existing ping
        // categories. No money or gameplay command travels with this pin.
        internal bool TryMarkHire(Vector3 point, bool hr)
        {
            if (!isActiveAndEnabled || !_pingMarkerRoot || _pingCooldownTimer > 0f) return false;
            _pingCooldownTimer = PingCooldown;
            _toastPartner = null;
            PlacePing(point, hr ? PingTargetCategory.Veronika : PingTargetCategory.EmptyOrGeneric);
            return true;
        }

        private void PlacePing(Vector3 markerPos, PingTargetCategory category, BugFrogNPC frog = null)
        {
            if (AudioListener.volume > 0f && !AudioListener.pause)
            {
                float pitch = category == PingTargetCategory.Boss || category == PingTargetCategory.ServerOrP1 ? 0.92f : 1.18f;
                StudioAudioSystem.Instance?.PlaySfx("radio_chirp", 0.72f, pitch);
            }

            _frogPin = frog;
            ShowPingMarker(markerPos, category);

            // Non-verbal co-op ping gesture
            var coop = LanCoopSession.Instance;
            if (coop != null && coop.IsCoopActive)
            {
                coop.BroadcastEmote(CoopEmoteKind.Point);
            }

            OnPagerPinged?.Invoke(category, markerPos);
        }

        private static PingTargetCategory ClassifyHit(Collider col, GameStateManager gsm)
        {
            if (col == null) return PingTargetCategory.EmptyOrGeneric;
            Transform t = col.transform;

            if (t.GetComponentInParent<WaterPuddleHazard>() != null)
                return PingTargetCategory.WaterPuddle;

            if (t.GetComponentInParent<VibeCoderNPC>() != null)
                return PingTargetCategory.VibeCoder;

            if (t.GetComponentInParent<VeronikaBoothController>() != null)
                return PingTargetCategory.Veronika;

            if (t.GetComponentInParent<ElevatorBossController>() != null)
                return PingTargetCategory.Boss;

            var station = t.GetComponentInParent<InteractableStation>();
            if (station != null)
            {
                return station.Kind switch
                {
                    StationKind.WaterCooler => PingTargetCategory.WaterPuddle,
                    StationKind.ArsenalCounter => PingTargetCategory.Veronika,
                    StationKind.ServerRack => PingTargetCategory.ServerOrP1,
                    StationKind.BugTerminal => PingTargetCategory.ServerOrP1,
                    StationKind.NorthElevatorPanel => PingTargetCategory.Elevator,
                    StationKind.NorthElevatorCabinEscape => PingTargetCategory.Elevator,
                    StationKind.CoffeeMachine => PingTargetCategory.CoffeeMachine,
                    _ => PingTargetCategory.EmptyOrGeneric
                };
            }

            // Fallback name hierarchy inspection for Floor 2/3/4 bosses, 777 slot props, lifts, coffee bars
            string fullName = BuildHierarchyName(t).ToLowerInvariant();
            if (fullName.Contains("slot") || fullName.Contains("777") || fullName.Contains("roulette") || fullName.Contains("casino"))
                return PingTargetCategory.SlotMachine777;
            if (fullName.Contains("boss") || fullName.Contains("warden") || fullName.Contains("leviathan") || fullName.Contains("hrdirector") || fullName.Contains("agent"))
                return PingTargetCategory.Boss;
            if (fullName.Contains("puddle") || fullName.Contains("cooler") || fullName.Contains("water"))
                return PingTargetCategory.WaterPuddle;
            if (fullName.Contains("server") || fullName.Contains("rack") || fullName.Contains("terminal"))
                return PingTargetCategory.ServerOrP1;
            if (fullName.Contains("elevator") || fullName.Contains("lift"))
                return PingTargetCategory.Elevator;
            if (fullName.Contains("coffee") || fullName.Contains("espresso"))
                return PingTargetCategory.CoffeeMachine;
            if (fullName.Contains("veronika"))
                return PingTargetCategory.Veronika;

            return PingTargetCategory.EmptyOrGeneric;
        }

        private static string BuildHierarchyName(Transform t)
        {
            string s = string.Empty;
            int depth = 0;
            while (t != null && depth < 4)
            {
                s += " " + t.name;
                t = t.parent;
                depth++;
            }
            return s;
        }

        private string NextPhraseFor(PingTargetCategory category)
        {
            if (!PingPhrases.TryGetValue(category, out var list) || list == null || list.Length == 0)
            {
                list = PingPhrases[PingTargetCategory.EmptyOrGeneric];
            }
            _categoryCursors.TryGetValue(category, out int idx);
            Line line = list[idx % list.Length];
            _categoryCursors[category] = (idx + 1) % list.Length;
            return line.Text;
        }

        private void TryExecuteSyncRitual(PlayerFPSController player, GameStateManager gsm)
        {
            if (_syncCooldownTimer > 0f)
            {
                // A second tap during the salute must not replace the successful toast.
                if (_syncCooldownTimer > SyncCooldown - MugSaluteDuration || !RadioFree()) return;
                Say(gsm, string.Format(LocalizationDB.T(
                    "Следующий тост [J] через {0:0} с", "Next toast [J] in {0:0}s", "{0:0} 秒后可再次按 [J] 举杯"),
                    Mathf.Ceil(_syncCooldownTimer)), 1.6f);
                return;
            }

            _syncCooldownTimer = SyncCooldown;
            _buffedPlayer = player;
            _syncBuffTimer = SyncBuffDuration;

            // The gesture still works while Veronika is talking. Do not
            // replace her next line with a toast or a cooldown notification.
            if (RadioFree()) Say(gsm, Toast(gsm), 3.2f);
            _toastPartner = null;

            // Audio + Drone reaction + Co-op gesture
            if (AudioListener.volume > 0f && !AudioListener.pause)
            {
                StudioAudioSystem.Instance?.PlaySfx("coffee_sip", 0.85f, 1.12f);
                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.45f, 1.25f);
            }
            InternDroneCompanion.Instance?.TriggerHappySpin();

            var coop = LanCoopSession.Instance;
            if (coop != null && coop.IsCoopActive)
            {
                coop.BroadcastEmote(CoopEmoteKind.ComeHere);
            }

            StartMugSalute(player);
            OnSyncRitualTriggered?.Invoke();
        }

        private void UpdateSpeedBuff(float dt)
        {
            if (_syncBuffTimer <= 0f) return;
            _syncBuffTimer -= dt;
            if (!_buffedPlayer || _syncBuffTimer <= 0f) RemoveSpeedBuff();
        }

        private void RemoveSpeedBuff()
        {
            _buffedPlayer = null;
            _syncBuffTimer = 0f;
        }

        internal static void ShowDrink(PlayerFPSController player)
        {
            if (Instance && Instance.isActiveAndEnabled) Instance.StartMugSalute(player, true);
        }

        private void StartMugSalute(PlayerFPSController player, bool drink = false)
        {
            if (!player || !player.PlayerCamera) return;
            var rig = player.GetComponent<FirstPersonViewmodelCamera>();
            Camera overlay = rig ? rig.OverlayCamera : null;
            Camera view = overlay ? overlay : player.PlayerCamera;
            if (!_mugRoot || _mugRoot.transform.parent != view.transform)
            {
                ClearMug();
                _mugRoot = new GameObject("EnamelMugSalute_Soul");
                _mugRoot.SetActive(false);
                _mugRoot.transform.SetParent(view.transform, false);
                _gesture = _mugRoot.AddComponent<CoffeeGesture>();
                CreateMugMaterials();
                if (!_gesture.Build(player, view, rig ? rig.HandAnchor : null, _mugMaterials))
                {
                    ClearMug();
                    Debug.LogWarning("Cannot present coffee without a left hand.");
                    return;
                }
                if (overlay)
                {
                    int layer = LayerMask.NameToLayer(FirstPersonViewmodelCamera.LayerName);
                    foreach (var part in _mugRoot.GetComponentsInChildren<Transform>(true))
                        part.gameObject.layer = layer;
                }
            }
            _gesture.Begin(drink);
        }

        private void CreateMugMaterials()
        {
            Material whiteEnamel = CreateUrpLitMaterial(new Color(0.93f, 0.94f, 0.90f), 0.15f, 0.82f);
            Material blueRim = CreateUrpLitMaterial(new Color(0.11f, 0.29f, 0.62f), 0.2f, 0.75f);
            Material coffeeMat = CreateUrpLitMaterial(new Color(0.16f, 0.08f, 0.04f), 0.05f, 0.9f);
            Material steamMat = CreateUrpLitMaterial(new Color(0.95f, 0.97f, 1f), 0f, 0.2f, new Color(0.7f, 0.78f, 0.85f) * 0.5f);
            Material crema = CreateUrpLitMaterial(new Color(0.94f, 0.65f, 0.35f), 0f, 0.65f,
                new Color(0.45f, 0.23f, 0.08f));
            _mugMaterials = new[] { whiteEnamel, blueRim, coffeeMat, steamMat, crema };
        }

        private void BuildPingMarker()
        {
            _pingMarkerRoot = new GameObject("SatirePagerPingMarker_Soul");
            DontDestroyOnLoad(_pingMarkerRoot);

            _pin = new PagerFrogPin(_pingMarkerRoot);
            _pingMarkerRoot.SetActive(false);
        }

        private void ShowPingMarker(Vector3 worldPos, PingTargetCategory category)
        {
            if (_pingMarkerRoot == null) return;
            _pingMarkerRoot.transform.position = worldPos;
            _pingMarkerRoot.SetActive(true);
            _pingMarkerTimer = PingMarkerLifetime;

            Color c = category switch
            {
                PingTargetCategory.Boss => new Color(1f, 0.22f, 0.22f),
                PingTargetCategory.ServerOrP1 => new Color(1f, 0.35f, 0.12f),
                PingTargetCategory.WaterPuddle => new Color(0.22f, 0.85f, 1f),
                PingTargetCategory.VibeCoder => new Color(0.32f, 0.98f, 0.55f),
                PingTargetCategory.SlotMachine777 => new Color(1f, 0.84f, 0.15f),
                _ => new Color(1f, 0.78f, 0.26f)
            };

            _pin.Accent(c);
            FacePing();
        }

        private void FacePing()
        {
            var player = PlayerFPSController.Instance;
            var camera = player ? player.PlayerCamera : null;
            if (!camera || !camera.isActiveAndEnabled) camera = Camera.main;
            if (!ReferenceEquals(_frogPin,null))
            {
                if (!_frogPin || _frogPin.IsCaught)
                {
                    _pingMarkerRoot.SetActive(false);
                    _frogPin = null;
                    return;
                }
                _pingMarkerRoot.transform.position = _frogPin.MarkerTip;
            }
            _pin.Face(camera, PingMarkerLifetime - _pingMarkerTimer, _pingMarkerTimer, _frogPin != null);
        }

        private void LateUpdate()
        {
            if (_frogPin && _pingMarkerRoot && _pingMarkerRoot.activeSelf) FacePing();
        }

        private void UpdatePingMarker(float dt)
        {
            if (_pingMarkerRoot == null || !_pingMarkerRoot.activeSelf) return;
            _pingMarkerTimer -= dt;
            if (_pingMarkerTimer <= 0f)
            {
                _frogPin = null;
                _pingMarkerRoot.SetActive(false);
                return;
            }

            FacePing();
        }

        private static Material CreateUrpLitMaterial(Color baseColor, float metallic, float smoothness, Color? emission = null)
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
