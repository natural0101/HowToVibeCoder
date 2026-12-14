using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Iconic Floor 1 Main Office Entrance Claude («КУС НЕ ПРОЙДЕН») diorama reaction & inspection gag.
    /// - The hall opener and the first clear look at the barricade are separate, non-blocking beats.
    /// - Implements IInteractable so pressing [E] cycles through 3 sharp 90s-vs-2026 hero lines.
    /// - Auto-attaches at runtime if an existing scene loads without the component pre-baked.
    /// </summary>
    public sealed class EntranceClaudeReaction : MonoBehaviour, IInteractable
    {
        public const float AutoTriggerDelaySeconds = 0.5f;
        public const float AutoTriggerMaxDistance = 9.5f;
        private const float GroundHallBannerSeconds = 4.1f;
        private const float EntranceBannerSeconds = 2.5f;
        private const float ScanDuration = 0.5f;

        private bool _groundHallLineTriggered;
        private bool _autoTriggered;
        private float _playingElapsed;
        private float _nextAutoLineAt;
        private float _entranceVisibleTime;
        private int _inspectLineIndex;
        private readonly StationPromptRing _promptRing = new();
        private float _readyGlow;
        private readonly List<(Renderer renderer, int slot, int emission, Color color, bool red)> _leds = new();
        private MaterialPropertyBlock _ledBlock;
        private float _scanEndsAt;
        private float _lastCyan = -1f, _lastRed = -1f;
        private Transform _hologram;
        private Vector3 _hologramRest;
        private Quaternion _hologramFace;
        private bool _readingFromBehind;
        private readonly List<(Transform sign, Quaternion rest)> _placards = new();
        private bool _signsMoving;

        private void Start()
        {
            foreach (var part in GetComponentsInChildren<Transform>(true))
            {
                if (part.name == "Holo_SpeechBubble_KYC")
                {
                    _hologram = part;
                    _hologramRest = part.localPosition;
                    _hologramFace = part.localRotation;
                }
                else if (part.name.EndsWith("_Placard", StringComparison.Ordinal))
                    _placards.Add((part, part.localRotation));
            }
            // Both guards and the two barricade halves are multi-material meshes.
            int gltfEmission = Shader.PropertyToID("emissiveFactor");
            int urpEmission = Shader.PropertyToID("_EmissionColor");
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    var mat = slots[i];
                    if (!mat) continue;
                    bool red = mat.name.StartsWith("Mat_Beacon_Red", StringComparison.Ordinal);
                    if (!red && !mat.name.StartsWith("Mat_Cyan_LED", StringComparison.Ordinal)) continue;
                    int emission = mat.HasProperty(gltfEmission) ? gltfEmission : urpEmission;
                    if (mat.HasProperty(emission))
                        _leds.Add((renderer, i, emission, mat.GetColor(emission), red));
                }
            }
            _ledBlock = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            bool focused = _promptRing.UpdateFor(this, new Color(.39f, .86f, .94f));
            if (!CanInteract()) return;
            var player = PlayerFPSController.Instance;
            bool visitorPresent = player && player.isActiveAndEnabled && !player.IsDowned;
            _readyGlow = Mathf.MoveTowards(_readyGlow, focused ? 1f : 0f,
                GameStateManager.UnscaledStep * (focused ? 7f : 3.5f));
            float near = visitorPresent
                ? Mathf.InverseLerp(6f, 2f, Vector3.Distance(player.transform.position, transform.position)) : 0f;
            UpdateKioskVisuals(near, visitorPresent ? Mathf.Max(0f, _scanEndsAt - _playingElapsed) : 0f);
        }

        private void OnDisable()
        {
            _promptRing.Hide();
            _readyGlow = 0f;
            UpdateKioskVisuals(0f, 0f);
        }

        private void UpdateKioskVisuals(float near, float remaining)
        {
            // Two denial flashes dip the hologram in sync with the red beacons.
            float flash = Mathf.Max(Mathf.Clamp01((remaining - 0.31f) / 0.17f),
                Mathf.Clamp01(1f - Mathf.Abs(remaining - 0.18f) / 0.12f));
            if (_hologram)
            {
                float hover = Mathf.Sin(_playingElapsed * 2.2f) * 0.018f * near;
                Vector3 position = _hologramRest + Vector3.up * (hover - 0.024f * flash);
                if (_hologram.localPosition != position) _hologram.localPosition = position;
                // The projected lettering is a single transparent sheet. Change
                // its reading side when seen edge-on rather than rotating the
                // whole kiosk towards the viewer. Keep the menu composition.
                var player = PlayerFPSController.Instance;
                bool rear = false;
                if (player && player.PlayerCamera && CanInteract())
                {
                    Vector3 eye = _hologram.parent.InverseTransformPoint(player.PlayerCamera.transform.position);
                    float depth = Vector3.Dot(eye - position, _hologramFace * Vector3.forward);
                    rear = depth < (_readingFromBehind ? .006f : -.006f);
                }
                if (_readingFromBehind != rear)
                {
                    _readingFromBehind = rear;
                    _hologram.localRotation = rear ? _hologramFace * Quaternion.Euler(0, 180f, 0) : _hologramFace;
                }
            }
            if (remaining > 0f || _signsMoving)
            {
                // A short staggered recoil; yaw keeps each planted sign at its authored height.
                for (int i = 0; i < _placards.Count; i++)
                {
                    var (sign, rest) = _placards[i];
                    float phase = Mathf.Clamp01((ScanDuration - remaining - i * 0.035f) / 0.40f);
                    float recoil = Mathf.Sin(phase * 2f * Mathf.PI) * (1f - phase) * 4f;
                    if (sign) sign.localRotation = rest * Quaternion.Euler(0f, recoil, 0f);
                }
                _signsMoving = remaining > 0f;
            }
            if (_leds.Count == 0) return;
            // Proximity wakes the reader; its brighter cyan rim means the inspection prompt is live.
            float cyan = (0.50f + 0.45f * Mathf.SmoothStep(0f, 1f, near) + 0.40f * _readyGlow)
                * (1f - 0.65f * flash);
            float red = 0.40f + 2.4f * flash;
            if (Mathf.Abs(cyan - _lastCyan) < 0.015f && Mathf.Abs(red - _lastRed) < 0.015f) return;
            _lastCyan = cyan;
            _lastRed = red;
            foreach (var led in _leds)
            {
                if (!led.renderer) continue;
                led.renderer.GetPropertyBlock(_ledBlock, led.slot);
                _ledBlock.SetColor(led.emission, led.color * (led.red ? red : cyan));
                led.renderer.SetPropertyBlock(_ledBlock, led.slot);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterSceneHook()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsureAttachedInActiveScene();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            EnsureAttachedInActiveScene();
        }

        public static void EnsureAttachedInActiveScene()
        {
            var setpiece = GameObject.Find("KYC_Barricade_Setpiece");
            if (setpiece == null) return;

            foreach (var child in setpiece.GetComponentsInChildren<Transform>(true))
            {
                if (child != null && child.name.IndexOf("VoxelGuard", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    child.gameObject.SetActive(true);
                }
            }

            if (setpiece.GetComponent<EntranceClaudeReaction>() == null)
            {
                setpiece.AddComponent<EntranceClaudeReaction>();
            }

            if (setpiece.GetComponentInChildren<Collider>() == null)
            {
                var col = setpiece.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 1.15f, 0f);
                col.size = new Vector3(3.4f, 2.3f, 1.85f);
            }
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing || player == null || !player.isActiveAndEnabled || player.IsDowned)
            {
                _entranceVisibleTime = 0f;
                return;
            }

            float step = GameStateManager.UnscaledStep; // Same clock as the HUD banner.
            _playingElapsed += step;
            // These are directions to reception, not ambient remarks. A player
            // can first see the barricade on the way back, including after load.
            // Keep the kiosk clock and deliberate [E] inspections independent.
            if (gsm.MetVeronika || (_autoTriggered && _groundHallLineTriggered)) return;

            // Say why we are here. The lift only answers a real call.
            if (!_groundHallLineTriggered && !gsm.TriedLobbyLift && _playingElapsed >= .4f && _playingElapsed >= _nextAutoLineAt && gsm.ArrivalStage == GameStateManager.Arrival.Lobby)
            {
                _groundHallLineTriggered = true;
                _nextAutoLineAt = _playingElapsed + GroundHallBannerSeconds;
                _entranceVisibleTime = 0f;
                PlayGroundHallReaction(gsm);
                return;
            }

            // 2. Floor 1 office entrance reaction once player climbs up the tech stairs (Y > -0.6m) and spots both Claudes!
            if (_autoTriggered) return;
            if (!CanSeeEntrance(player))
            {
                _entranceVisibleTime = 0f;
                return;
            }

            _entranceVisibleTime += step;
            if (_entranceVisibleTime < AutoTriggerDelaySeconds || _playingElapsed < _nextAutoLineAt) return;

            _autoTriggered = true;
            _scanEndsAt = _playingElapsed + ScanDuration;
            _nextAutoLineAt = _playingElapsed + EntranceBannerSeconds;
            PlayEntranceReaction(gsm);
        }

        private bool CanSeeEntrance(PlayerFPSController player)
        {
            Camera camera = player.PlayerCamera;
            if (player.transform.position.y < -0.6f || camera == null) return false;

            Vector3 target = transform.position + Vector3.up * 1.15f;
            Vector3 origin = camera.transform.position;
            Vector3 sight = target - origin;
            if (sight.sqrMagnitude > AutoTriggerMaxDistance * AutoTriggerMaxDistance) return false;

            Vector3 view = camera.WorldToViewportPoint(target);
            if (view.z <= 0f || view.x < 0f || view.x > 1f || view.y < 0f || view.y > 1f) return false;

            return !player.WorldRay(new Ray(origin, sight), sight.magnitude, out RaycastHit hit, QueryTriggerInteraction.Ignore)
                || hit.collider.transform.IsChildOf(transform);
        }

        private static void PlayGroundHallReaction(GameStateManager gsm)
        {
            gsm.RequestBanner(
                LocalizationDB.T(
                    "Петрович: Завод снесли, башню поставили. А про мою долю директор забыл?",
                    "Petrovich: Factory gone, tower in its place. Did the director forget about my share?",
                    "彼得罗维奇：工厂拆了，盖了座大楼。总监是不是把我那份股份给忘了？"),
                GroundHallBannerSeconds);
        }

        private static void PlayEntranceReaction(GameStateManager gsm)
        {
            StudioAudioSystem.Instance?.PlaySfx("radio_chirp", 0.78f, 1.04f);
            gsm.RequestBanner(
                LocalizationDB.T(
                    "Петрович: Отдел кадров… Там и спрошу.",
                    "Petrovich: HR… They’ll know.",
                    "彼得罗维奇：人事部……去那儿问问。"),
                EntranceBannerSeconds);
        }

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            return isActiveAndEnabled && gsm != null && gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            return LocalizationDB.T(
                "[E] Осмотреть оранжевого «Клауда»",
                "[E] Inspect the orange \"Claude\"",
                "[E] 检查橙色方块「克劳德」");
        }

        public void Interact(GameObject interactor)
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !CanInteract()) return;

            _autoTriggered = true;
            _scanEndsAt = _playingElapsed + ScanDuration;
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.82f, 0.96f + 0.08f * (_inspectLineIndex % 3));

            string line = (_inspectLineIndex % 3) switch
            {
                0 => LocalizationDB.T(
                    "Герой: «КУС не пройден»... Какой ещё кус?! В девяносто восьмом у нас тут охрана в малиновых пиджаках стояла, а не оранжевые табуретки с ногами!",
                    "Hero: \"KYC failed\"... What the hell is KYC?! Back in '98 we had bouncers in crimson blazers, not orange walking footstools!",
                    "主角：「KYC 未通过」……什么鬼 KYC？！98年这儿站的可都是穿紫红西装的保镖，哪有长腿的橙色板凳！"),
                1 => LocalizationDB.T(
                    "Герой: Постучал по башке — пустая... А на табличке «токены кончились, дайте доступ». Двести баксов в месяц за рыжий кирпич — красиво живут!",
                    "Hero: Knocked on its head — hollow... And the sign says \"out of tokens, give access\". Two hundred bucks a month for an orange brick — wild times!",
                    "主角：敲了敲它脑袋——空心的……牌子上还写着「Token 用完了」。两百美元一个月买块橙色砖头——真会玩！"),
                _ => LocalizationDB.T(
                    "Герой: Говорят, этот рыжий кирпич за них теперь весь код пишет. Ну и дела... Ремня на них нет — ничего, щас исправим!",
                    "Hero: They say this orange brick writes all their code now. Unbelievable... Nobody ever took a belt to 'em — don't worry, I'll fix that!",
                    "主角：听说这橙色砖块现在替他们写全部代码。真离谱……欠皮带抽了——别急，马上给他们补一课！")
            };

            _inspectLineIndex = (_inspectLineIndex + 1) % 3;
            const float inspectBannerSeconds = 5.2f;
            _nextAutoLineAt = _playingElapsed + inspectBannerSeconds;
            gsm.RequestBanner(line, inspectBannerSeconds);
        }
    }
}
