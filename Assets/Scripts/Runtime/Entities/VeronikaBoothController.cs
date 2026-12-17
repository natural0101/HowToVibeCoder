using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// HR Veronika at her Art-Deco Tarot Reception Booth (0, 0, 14.48).
    /// Integrates VeronikaAudioLipSync (language-agnostic real-time PCM visemes + blinking),
    /// glowing crystal ball & flickering candles, Vibe Coder bounty turn-in + Tarot verdict,
    /// 777 Slot Machine trigger, and Veronika's Arsenal Shop.
    /// </summary>
    public sealed class VeronikaBoothController : MonoBehaviour, IInteractable
    {
        public static VeronikaBoothController Instance { get; private set; }
        internal Vector3 CounterPerch => transform.TransformPoint(.55f, 1.098f, .193f);
        private bool _pointedOutFrog, _pointWest;

        [Header("References")]
        public VeronikaAudioLipSync LipSync;
        public Light CrystalBallLight;
        public Light LeftCandleLight;
        public Light RightCandleLight;

        private float _crystalPhase;
        private float _counterGlow;
        private float _readyGlow;
        private readonly StationPromptRing _promptRing = new();
        private float _readingPulse;
        private bool _welcomed;
        private bool _callingOver;
        // A final [E] (or a double tap) is still part of the introduction.
        // Reoffer the shop on the next visit to this target, not over the frog cue.
        private bool _yieldToCatch;
        private (string text, float duration)[] _briefing;
        private float _gesture, _gestureVelocity, _salute, _northCue, _replyElapsed;
        private float _westCue, _westSeconds;
        private GameStateManager _shift;
        private readonly System.Collections.Generic.List<(Transform joint, Quaternion open, bool right)> _fingers = new(30);
        private int BriefingLine
        {
            get
            {
                if (_briefing == null) return -1;
                var ui = UI.GameUIManager.Instance;
                var current = ui ? ui.VisibleBanner : null;
                if (current != null)
                    for (int i = 0; i < _briefing.Length; ++i)
                        if (_briefing[i].text == current) return i;
                return -1;
            }
        }
        internal bool ExplainingLift => BriefingLine >= 0;
        internal bool TryGetFacePoint(out Vector3 point)
        {
            point = default;
            if (!_head || !_head.gameObject.activeInHierarchy) return false;
            point = _head.position + transform.up * .08f;
            return true;
        }
        private const string ReadyIdleClip = "idle_loop|idle|stand|breath";
        private const float MaxGazeYaw = 44f;
        private Transform _receptionBody;
        private Animation _bodyAnimation;
        private Transform _keyboard, _lowerSpine, _head, _leftHand, _rightHand, _leftIndexTip, _rightIndexTip;
        private Transform _leftPinky, _rightPinky;
        private bool KeyboardAtCounter => _keyboard != null && _keyboard.parent == transform && _keyboard.gameObject.activeInHierarchy;
        private float _typingWeight;
        private float _gazeYaw, _gazePitch, _torsoYaw;
        private string _receptionClip;
        private bool _visitorAtCounter;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _receptionBody = transform.Find("Veronika_AAA_Body");
            if (_receptionBody != null)
            {
                _keyboard = transform.Find("f1_keyboard_75");
                _bodyAnimation = _receptionBody.GetComponentInChildren<Animation>(true);
                foreach (var bone in _receptionBody.GetComponentsInChildren<Transform>(true))
                {
                    switch (bone.name)
                    {
                        case "spine_01": _lowerSpine = bone; break;
                        case "Head": _head = bone; break;
                        case "hand_l": _leftHand = bone; break;
                        case "hand_r": _rightHand = bone; break;
                        case "index_04_leaf_l": _leftIndexTip = bone; break;
                        case "index_04_leaf_r": _rightIndexTip = bone; break;
                        case "pinky_01_l": _leftPinky = bone; break;
                        case "pinky_01_r": _rightPinky = bone; break;
                    }
                }
            }
            BindOpenHand(_leftHand, false);
            BindOpenHand(_rightHand, true);
            if (LipSync == null) LipSync = GetComponentInChildren<VeronikaAudioLipSync>();
            if (LevelDesignStageConfig.HideAllCharacters)
            {
                HideVeronikaCharacterMeshes();
                return;
            }
            RefineVeronikaMaterials();
            EnsureVeronikaIdleAnimation();
        }

        private void OnDestroy()
        {
            if (_shift) _shift.OnWeaponUnlocked -= OnPurchase;
            if (Instance == this) Instance = null;
        }

        private void OnDisable()
        {
            _promptRing.Hide();
            _readyGlow = 0f;
        }

        private void OnPurchase(WeaponType item)
        {
            if (item == WeaponType.CaptureNet && _shift.CurrentFloor == 1 && !_shift.EastUnlocked &&
                _shift.CurrentScreen == GameScreen.Shop)
                _westSeconds = 1.65f;
        }

        private void Start()
        {
            _shift = GameStateManager.Instance;
            if (_shift) _shift.OnWeaponUnlocked += OnPurchase;
            HowToVibeCoder.Narrative.FloorOneShiftNote.Bind(gameObject.scene);
            LobbyDirectory.Install(gameObject.scene);
            if (LevelDesignStageConfig.HideAllCharacters)
            {
                HideVeronikaCharacterMeshes();
                return;
            }
            EnsureVeronikaIdleAnimation();
        }

        private void HideVeronikaCharacterMeshes()
        {
            string[] charRoots = { "Veronika_AAA_Body", "Veronika_Body", "VeronikaArmPivot_L", "VeronikaArmPivot_R", "Veronika_HandsFallback", "VeronikaHeadPivot" };
            for (int i = 0; i < charRoots.Length; i++)
            {
                var t = transform.Find(charRoots[i]);
                if (t != null) t.gameObject.SetActive(false);
            }
        }

        public void EnsureVeronikaIdleAnimation()
        {
            GameObject target = GetVeronikaBodyRoot();
            if (target != null)
            {
                AaaGlbMeshFixer.EnsureAnimationPlaying(target, ReadyIdleClip, 0.35f);
                _receptionClip = ReadyIdleClip;
            }
        }

        public void SampleIdlePoseForShowcase(float sampleTime = 0.35f)
        {
            GameObject target = GetVeronikaBodyRoot();
            if (target != null)
            {
                AaaGlbMeshFixer.SampleAnimationForShowcase(target, ReadyIdleClip, sampleTime, regroundY: true);
            }
        }

        private GameObject GetVeronikaBodyRoot()
        {
            Transform aaaBody = transform.Find("Veronika_AAA_Body");
            if (aaaBody != null) return aaaBody.childCount > 0 ? aaaBody.GetChild(0).gameObject : aaaBody.gameObject;
            var anim = GetComponentInChildren<Animation>(true);
            return anim != null ? anim.gameObject : null;
        }

        public void RefineVeronikaMaterials()
        {
            foreach (var rend in GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null) continue;
                var mats = rend.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null) continue;
                    string n = m.name.ToLowerInvariant();
                    if (n.Contains("skin") || n.Contains("ivory"))
                    {
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.22f);
                        if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", 0.78f);
                        if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0f);
                    }
                    else if (n.Contains("oxblood") || n.Contains("wool") || n.Contains("twill") || n.Contains("satin"))
                    {
                        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
                        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", n.Contains("satin") ? 0.30f : 0.14f);
                        if (m.HasProperty("roughnessFactor")) m.SetFloat("roughnessFactor", n.Contains("satin") ? 0.70f : 0.86f);
                        if (m.HasProperty("metallicFactor")) m.SetFloat("metallicFactor", 0f);
                    }
                }
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            UpdateReceptionPose(dt);
            _crystalPhase += dt;
            _counterGlow = Mathf.MoveTowards(_counterGlow, _visitorAtCounter ? 1f : 0f, dt * 3f);
            if (LeftCandleLight != null)
            {
                LeftCandleLight.intensity = 0.19f + 0.045f * Mathf.PerlinNoise(1.7f, _crystalPhase * 9.2f);
            }
            if (RightCandleLight != null)
            {
                RightCandleLight.intensity = 0.19f + 0.045f * Mathf.PerlinNoise(8.3f, _crystalPhase * 8.7f);
            }
        }

        // A visible subtitle owns at most one take. Never stop a quest,
        // a cutscene or a later voice that has already claimed the channel.
        private bool _quotedNet, _trackerHeard, _passHeard;
        private string[] _replyIds;
        private int _nextReply;
        private string _priceCaption;
        private AudioClip _priceClip, _invitation;
        private AudioSource _counterVoice;

        private void VoiceCaption(string id, string caption, bool visible, bool petrovich = false)
        {
            var studio = StudioAudioSystem.Instance;
            if (!studio || string.IsNullOrEmpty(id)) return;
            float seconds = petrovich ? studio.PlayNarratorVo(id) : studio.PlayVeronikaVo(id);
            if (seconds <= 0f) return;
            _counterVoice = petrovich ? studio.NarrationVoiceSource : studio.VeronikaVoiceSource;
            _priceClip = _counterVoice.clip;
            _priceCaption = caption;
            if (!visible) GameStateManager.Instance.RequestBanner(caption, seconds + .2f);
        }

        private void CheckCounterSpeech(GameStateManager game, bool atDesk)
        {
            var studio = StudioAudioSystem.Instance;
            var ui = UI.GameUIManager.Instance;
            if (!game || !ui || !studio || game.CurrentFloor != 1) return;
            if (game.CurrentScreen == GameScreen.Pause || game.CurrentScreen == GameScreen.Settings) return;
            int line = BriefingLine;
            if (_invitation && game.MetVeronika)
            {
                var welcome = studio.VeronikaVoiceSource;
                if (welcome && welcome.isPlaying && welcome.clip == _invitation)
                {
                    if (atDesk && line == 0) return;
                    welcome.Stop();
                }
                _invitation = null;
            }
            if (!atDesk && _replyIds != null) _nextReply = _replyIds.Length;
            if (_priceClip)
            {
                if (_counterVoice && _counterVoice.clip == _priceClip && _counterVoice.isPlaying)
                {
                    if (atDesk && _priceCaption == ui.VisibleBanner) return;
                    _counterVoice.Stop();
                }
                _priceClip = null;
                _priceCaption = null;
                _counterVoice = null;
            }
            if (!atDesk || game.CurrentScreen != GameScreen.Playing || !game.MetVeronika || game.InOutage ||
                studio.IsVeronikaPlaying || studio.IsComicNarrationPlaying || CampaignLiftTransition.IsActive ||
                GameSaveSystem.IsLoadPending || game.CarriedCoder || (ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive))
                return;
            if (line >= 0 && _replyIds != null)
            {
                if (line >= _nextReply)
                {
                    _nextReply = line + 1;
                    VoiceCaption(_replyIds[line], _briefing[line].text, true, line == 0 || line == 2);
                }
                return;
            }

            // Optional counter remarks wait for a gap. Never displace a story
            // beat, a receipt, the first catch or a discounted/co-op quote.
            if (_yieldToCatch || !ui.CanUseRadio(null) || !game.WestUnlocked) return;
            if (!_passHeard && game.HasSolderingIron && !game.HasElevatorKeycard &&
                !game.HasGuruAccessChip && game.CurrentKeycardPrice == 1500)
            {
                _passHeard = true;
                VoiceCaption("vo_veronika_done", LocalizationDB.T(
                    "Вероника: Пропуск на второй этаж? $1500.\nС чипом Гуру вдвое дешевле.",
                    "Veronika: A pass to the second floor? $1500.\nHalf price with the Guru’s chip.",
                    "维罗妮卡：二楼通行证？1500 美元。\n有大师的芯片就打五折。"), false);
            }
            else if (!_trackerHeard && game.PocketFrogCount > 0 && game.PocketFrogPayout == game.PocketFrogCount)
            {
                _trackerHeard = true;
                VoiceCaption("vo_veronika_frogs", LocalizationDB.T(
                    "Вероника: За каждого жабыча трекер платит доллар.\nТолько не кладите их мне на стол!",
                    "Veronika: The tracker pays a dollar per frog.\nJust keep them off my desk!",
                    "维罗妮卡：每只漏洞蛙，追踪器付一美元。\n可别往我桌上放！"), false);
            }
        }

        private void UpdateReceptionPose(float dt)
        {
            var gsm = GameStateManager.Instance;
            var player = Player.PlayerFPSController.Instance;
            bool counterOpen = gsm != null && player != null && (gsm.CurrentScreen == GameScreen.Playing
                || gsm.CurrentScreen == GameScreen.Shop || gsm.CurrentScreen == GameScreen.SlotMachine);
            if (_yieldToCatch && !ExplainingLift && counterOpen && player.CurrentInteractable != this)
                _yieldToCatch = false;
            bool wasAtCounter = _visitorAtCounter;
            _visitorAtCounter = false;
            if (counterOpen)
            {
                Vector3 offset = player.transform.position - transform.position;
                float radius = wasAtCounter ? 5.25f : 4.5f;
                _visitorAtCounter = offset.sqrMagnitude < radius * radius && Vector3.Dot(transform.forward, offset) > 0f;
                if (!_welcomed && !gsm.MetVeronika && gsm.CurrentScreen == GameScreen.Playing &&
                    offset.z < -4f && offset.sqrMagnitude < 121f && player.transform.position.y > -.25f &&
                    player.PlayerCamera && !player.IsDowned)
                {
                    var eyes = player.PlayerCamera.transform.position;
                    var target = transform.position + Vector3.up * 1.65f;
                    var view = player.PlayerCamera.WorldToViewportPoint(target);
                    if (view.z > 0f && view.x > 0f && view.x < 1f && view.y > 0f && view.y < 1f &&
                        (!player.WorldRay(new Ray(eyes, target - eyes), Vector3.Distance(eyes, target),
                            out var obstacle, QueryTriggerInteraction.Ignore) || obstacle.transform.IsChildOf(transform)))
                    {
                        _welcomed = true;
                        _callingOver = true;
                        SpeakLine("vo_veronika_intro", LocalizationDB.T(
                            "Вероника: О, хозяин вернулся! Подойди ко мне на стойку — введу в курс дела за минуту.",
                            "Veronika: Oh, the boss is back! Come over to my reception desk — I'll get you up to speed in a minute.",
                            "维罗妮卡：老板回来了！来前台吧，我给你讲讲情况。"));
                    }
                }
                if (_visitorAtCounter && !wasAtCounter)
                    _readingPulse = Mathf.Max(_readingPulse, 0.14f);
            }

            CheckCounterSpeech(gsm, _visitorAtCounter && player && !player.IsDowned);
            if (_receptionBody == null || !_receptionBody.gameObject.activeInHierarchy) return;
            float yaw = 0f;
            float pitch = 0f;
            bool greeting = _callingOver && gsm && !gsm.MetVeronika && LipSync && LipSync.IsSpeaking;
            int line = BriefingLine;
            if ((line == 1 || line == 3) && LipSync && !_priceClip) LipSync.TriggerFallbackSpeech(.09f);
            // Keep the offer and the call-over independent. Dismissing a line must not
            // turn an outgoing wave into a downward reach in the very next frame.
            _salute = Mathf.MoveTowards(_salute, greeting ? 1f : 0f, dt * (greeting ? 1.9f : 1.4f));
            // The north lift is across the hall, past the visitor's shoulder.
            // One short sweep on "north", not a loop throughout her reply.
            _replyElapsed = line == 1 ? _replyElapsed + dt : 0f;
            bool indicateNorth = _replyElapsed >= 2.24f && _replyElapsed < 3.38f;
            _northCue = Mathf.MoveTowards(_northCue, indicateNorth ? 1f : 0f, dt * (indicateNorth ? 2.1f : 1.65f));
            // Wait for the shop to close before indicating the way past the coffee bar.
            if (_westSeconds > 0f && gsm && gsm.CurrentScreen != GameScreen.Shop)
                _westSeconds = gsm.CurrentScreen == GameScreen.Playing && _visitorAtCounter && line < 0
                    ? Mathf.Max(0f, _westSeconds - dt) : 0f;
            bool assignmentWest = line == 3 && _pointWest;
            // Direct the visitor to the tracker, not the keyboard. Leave the briefing alone.
            bool incident = gsm && gsm.InOutage && line < 0 && counterOpen;
            if (incident && Mathf.Repeat(Time.time, 3.7f) < 1.45f) assignmentWest = true;
            bool west = assignmentWest || (_westSeconds > 0f && gsm && gsm.CurrentScreen == GameScreen.Playing);
            _westCue = Mathf.MoveTowards(_westCue, west ? 1f : 0f, dt * (west ? 2.45f : 1.6f));
            _gesture = Mathf.SmoothDamp(_gesture, line == 3 && !assignmentWest ? 1f : 0f, ref _gestureVelocity,
                line == 3 ? .22f : .32f, Mathf.Infinity, dt);
            if (line != 3 && _gesture < .002f) _gesture = _gestureVelocity = 0f;
            if (_visitorAtCounter || (counterOpen && greeting))
            {
                var eyes = player.PlayerCamera != null ? player.PlayerCamera.transform : player.CameraPivot;
                Vector3 target = eyes != null ? eyes.position : player.transform.position;
                Vector3 origin = _head != null ? _head.position + transform.up * 0.08f : _receptionBody.position;
                Vector3 sight = transform.InverseTransformDirection(target - origin);
                yaw = Mathf.Clamp(Mathf.Atan2(sight.x, sight.z) * Mathf.Rad2Deg, -MaxGazeYaw, MaxGazeYaw);
                if (eyes != null && _head != null)
                {
                    float horizontal = new Vector2(sight.x, sight.z).magnitude;
                    pitch = Mathf.Clamp(-Mathf.Atan2(sight.y, horizontal) * Mathf.Rad2Deg, -16f, 20f);
                }
            }
            if (line == 3 || _gesture > 0f)
            {
                var frogs = BugFrogManager.Instance;
                bool showFrog = gsm && gsm.Onboarding == OnboardingStep.CatchFrogs && !gsm.InOutage
                    && gsm.PocketFrogCount == 0 && frogs && frogs.HasDeskFrog;
                if (line == 3 && !_pointedOutFrog && showFrog)
                {
                    frogs.DeskFrog.WindUp();
                    _pointedOutFrog = true;
                }
                yaw = Mathf.Lerp(yaw, 38f, _gesture);
                pitch = Mathf.Lerp(pitch, showFrog ? 23f : 12f, _gesture);
            }
            yaw = Mathf.Lerp(yaw, 49f, _westCue);
            pitch = Mathf.Lerp(pitch, -2f, _westCue);
            // Look up first; the shoulders follow without pivoting the feet behind the desk.
            float gazeBlend = 1f - Mathf.Exp(-8f * dt);
            _gazeYaw = Mathf.Lerp(_gazeYaw, yaw, gazeBlend);
            _gazePitch = Mathf.Lerp(_gazePitch, pitch, gazeBlend);
            _torsoYaw = Mathf.Lerp(_torsoYaw, yaw * 0.4f, 1f - Mathf.Exp(-3f * dt));
            bool speaking = LipSync != null && LipSync.IsSpeaking;
            // A short bout at the physical keyboard between longer waits at the counter.
            bool typing = counterOpen && !incident && !_visitorAtCounter && !speaking && line < 0 && _gesture == 0 && _salute == 0 && _westCue == 0 && KeyboardAtCounter
                && _leftHand != null && _rightHand != null && _leftIndexTip != null && _rightIndexTip != null
                && Mathf.Repeat(_crystalPhase, 13.7f) < 4.2f;
            _typingWeight = Mathf.MoveTowards(_typingWeight, typing ? 1f : 0f, dt * (typing ? 0.9f : 1.8f));
            if (!counterOpen) return;

            string clip = _visitorAtCounter || _typingWeight > 0f ? ReadyIdleClip : "idle_foldarms";
            // The authored talking clip alternates open hands and closed fists. Keep a
            // stable base under the offer, including its release after the voice stops.
            if (line >= 0 || _westSeconds > 0f || _westCue > 0f || _northCue > 0f || _gesture > 0f || _salute > 0f) clip = ReadyIdleClip;
            else if (speaking) clip = "idle_talking";
            if (_receptionClip == clip) return;

            // Crossfade the authored body clips only. The split-head rig owns its own gestures.
            AaaGlbMeshFixer.EnsureAnimationPlaying(_receptionBody.gameObject, clip);
            _receptionClip = clip;
        }

        private void LateUpdate()
        {
            bool focused = _promptRing.UpdateFor(this, new Color(1f, .82f, .54f));
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _readyGlow = Mathf.MoveTowards(_readyGlow, focused ? 1f : 0f, dt * (focused ? 6f : 3f));
            if (CrystalBallLight)
            {
                // The idle shimmer settles into a steady pool of light while E targets the counter.
                float shimmer = Mathf.Lerp(.055f, .012f, _readyGlow) * Mathf.Sin(_crystalPhase * 2.4f);
                float speech = LipSync != null ? LipSync.SpeechEnergy * .18f : 0f;
                CrystalBallLight.intensity = .26f + shimmer + .12f * _counterGlow + .10f * _readyGlow + _readingPulse + speech;
            }
            _readingPulse = Mathf.MoveTowards(_readingPulse, 0f, dt * .52f);

            // Legacy clips key these bones every frame. Layer only on that freshly sampled
            // pose; the alternate split-head rig keeps its own breathing and speech gestures.
            if (_bodyAnimation == null || !_bodyAnimation.isPlaying) return;
            float t = _crystalPhase;
            float breath = Mathf.Sin(t * 1.63f);
            float keyColumn = Mathf.Sin(t * 2.2f);
            // The keyboard now sits on the .967 m counter, not inside it.
            if (_lowerSpine != null)
            {
                float lean = breath * 0.85f + 23.5f * _typingWeight;
                _lowerSpine.rotation = Quaternion.AngleAxis(_torsoYaw, transform.up)
                    * Quaternion.AngleAxis(lean, transform.right) * _lowerSpine.rotation;
            }
            if (_head != null)
            {
                float glance = LipSync != null && LipSync.IsSpeaking ? 0f :
                    Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(Mathf.Repeat(t, 9.2f) - 6.4f) / 1.3f);
                float register = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(Mathf.Repeat(t, 13.7f) - 2.67f) / .86f);
                float deskYaw = Mathf.Lerp(8f * glance, 3f * keyColumn - 31f * register, _typingWeight);
                float yaw = _gazeYaw - (_lowerSpine != null ? _torsoYaw : 0f) + deskYaw * (1f - _counterGlow);
                float pitch = _gazePitch + (19f - 15f * register) * _typingWeight - breath * 0.5f;
                _head.rotation = Quaternion.AngleAxis(yaw, transform.up) * Quaternion.AngleAxis(pitch, transform.right) * _head.rotation;
            }
            float wave = Mathf.SmoothStep(0f, 1f, _salute);
            float north = Mathf.SmoothStep(0f, 1f, _northCue);
            float west = Mathf.SmoothStep(0f, 1f, _westCue);
            float total = _gesture + wave + north + west;
            float reach = Mathf.Clamp01(total) * (1f - _typingWeight);
            float relax = .54f * _counterGlow * (1f - _typingWeight);
            foreach (var finger in _fingers)
            {
                float open = Mathf.Max(.79f * _typingWeight, finger.right ? Mathf.Lerp(relax, 1f, reach) : relax);
                finger.joint.localRotation = Quaternion.Slerp(finger.joint.localRotation, finger.open, open);
            }
            if (reach > 0f && _rightHand && _rightIndexTip)
                PresentAtDesk(reach, wave / total, north / total, west / total, breath);
            if (_typingWeight <= 0f || !KeyboardAtCounter) return;
            ReachKeyboard(_leftHand, _leftIndexTip, keyColumn, Mathf.Max(0f, Mathf.Sin(t * 15f)));
            ReachKeyboard(_rightHand, _rightIndexTip, keyColumn, Mathf.Max(0f, Mathf.Sin(t * 17f + 1.6f)));
        }

        // f1_char_veronika: glTFast mirrors X. Finger flexion is local X; the four
        // knuckle bases face +/-90 about Y. Cache all 15 weighted phalanges per hand.
        private void BindOpenHand(Transform hand, bool right)
        {
            if (!hand) return;
            float mirror = right ? 1f : -1f;
            string suffix = right ? "_r" : "_l";
            void Finger(string name, Quaternion basePose, float middle, float tip)
            {
                var a = hand.Find(name + "_01" + suffix);
                var b = a ? a.Find(name + "_02" + suffix) : null;
                var c = b ? b.Find(name + "_03" + suffix) : null;
                if (!c) return;
                _fingers.Add((a, basePose, right));
                _fingers.Add((b, Quaternion.Euler(middle, 0f, 0f), right));
                _fingers.Add((c, Quaternion.Euler(tip, 0f, 0f), right));
            }
            Finger("index", Quaternion.Euler(3f, 90f * mirror, 4f * mirror), 6f, 4f);
            Finger("middle", Quaternion.Euler(6f, 90f * mirror, 0f), 12f, 7f);
            Finger("ring", Quaternion.Euler(10f, 90f * mirror, -5f * mirror), 18f, 10f);
            Finger("pinky", Quaternion.Euler(14f, 90f * mirror, -10f * mirror), 22f, 13f);
            Finger("thumb", Quaternion.Euler(-21f, 167.5f * mirror, 31.6f * mirror), 5f, 12f);
        }

        private void PresentAtDesk(float weight, float wave, float north, float west, float breath)
        {
            var elbow = _rightHand.parent;
            var shoulder = elbow.parent;
            Quaternion armPose = shoulder.localRotation, forearmPose = elbow.localRotation, handPose = _rightHand.localRotation;
            // Relative targets keep a soft elbow. Do not stretch to touch the toy a metre away.
            Vector3 offer = new Vector3(.27f, -.18f + .012f * breath, .31f);
            Vector3 hello = new Vector3(.24f + .035f * Mathf.Sin(_crystalPhase * 5f), .026f, .29f);
            Vector3 direct = new Vector3(.26f, .052f + .012f * breath, .366f);
            Vector3 Pose(Vector3 low, Vector3 raised, Vector3 across, Vector3 left) =>
                transform.TransformDirection(low + (raised - low) * wave + (across - low) * north + (left - low) * west);
            Vector3 wrist = shoulder.position + Pose(offer, hello, direct, new Vector3(.43f, -.06f + .012f * breath, .145f));
            if (!DeskReach.PlaceWrist(_rightHand, wrist, transform.right, 1f, 1f)) return;

            // Solve the whole pose first; blending a partially solved elbow can whip
            // the wrist back through the torso as the subtitle closes.
            Vector3 axis = (_rightHand.position - elbow.position).normalized;
            Vector3 point = Pose(new Vector3(.82f, -.24f, .55f), new Vector3(.30f, .82f, .22f),
                new Vector3(.24f, .29f, .93f), new Vector3(.95f, .1f, .23f));
            Vector3 fingers = Vector3.RotateTowards(axis, point.normalized, 28f * Mathf.Deg2Rad, 0f);
            Vector3 palm = Pose(Vector3.forward + Vector3.up, Vector3.forward, new Vector3(-.72f, .86f, .1f), Vector3.up + .45f * Vector3.forward);
            // Right hand: local +X faces out of the palm, +Y runs through the fingers.
            // Carry supination in the sleeve instead of twisting the wrist at its seam.
            float roll = Vector3.SignedAngle(Vector3.ProjectOnPlane(elbow.right, axis),
                Vector3.ProjectOnPlane(palm, axis), axis);
            elbow.rotation = Quaternion.AngleAxis(roll * .8f, axis) * elbow.rotation;
            _rightHand.rotation = Quaternion.LookRotation(Vector3.Cross(palm, fingers), fingers);
            shoulder.localRotation = Quaternion.Slerp(armPose, shoulder.localRotation, weight);
            elbow.localRotation = Quaternion.Slerp(forearmPose, elbow.localRotation, weight);
            _rightHand.localRotation = Quaternion.Slerp(handPose, _rightHand.localRotation, weight);
        }

        private void ReachKeyboard(Transform hand, Transform fingertip, float keyColumn, float keystroke)
        {
            if (hand == null || fingertip == null || hand.parent == null || hand.parent.parent == null) return;
            Transform shoulder = hand.parent.parent;
            float side = Mathf.Sign(Vector3.Dot(shoulder.position - _receptionBody.position, transform.right));
            Vector3 key = _keyboard.position + transform.right * (side * .058f + keyColumn * .011f)
                - transform.forward * 0.017f + transform.up * (0.045f - 0.012f * keystroke);
            DeskReach.Place(hand, fingertip, key, transform.forward, transform.right, side, _typingWeight,
                .385f, hand == _leftHand ? _leftPinky : _rightPinky);
        }

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            return isActiveAndEnabled && gsm != null && gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CarriedCoder is VibeCoderNPC hire)
            {
                if (Narrative.HireRelay.Guest(gsm)) return Narrative.HireRelay.Prompt(gsm, true);
                return string.Format(LocalizationDB.T("[E] Вайб-чек у Вероники: +${0}", "[E] Veronika’s vibe check: +${0}",
                    "[E] 维罗妮卡的风格鉴定：+${0}"), gsm.HrOffer(hire));
            }
            if (gsm != null && !gsm.MetVeronika)
                return LocalizationDB.T("[E] Поговорить с Вероникой", "[E] Talk to Veronika", "[E] 与维罗妮卡交谈");
            if (BriefingLine >= 0)
                return LocalizationDB.T("[E] Дальше", "[E] Next", "[E] 继续");
            if (_yieldToCatch) return string.Empty;
            // Only a shop visit pays. A hire, briefing or the desk frog owns E first.
            if (gsm && gsm.CurrentFloor == 1 && gsm.EligibleForMicroGrant)
                return string.Format(gsm.CanFundIronAtHr
                    ? LocalizationDB.T("[E] Забрать грант на паяльник: +${0}", "[E] Claim iron grant: +${0}", "[E] 领取电烙铁补贴：+${0}")
                    : LocalizationDB.T("[E] Открыть магазин и забрать грант +${0}", "[E] Open shop and claim +${0} grant", "[E] 打开商店，领取 +${0} 补贴"),
                    EconomyProgressionConfig.MicroGrantFloor1Amount);
            if (gsm && !gsm.WestUnlocked && !gsm.HasElevatorKeycard)
                return LocalizationDB.T("[E] Магазин Вероники", "[E] Veronika’s shop", "[E] 维罗妮卡的商店");
            if (gsm != null && gsm.HasGuruAccessChip && !gsm.HasElevatorKeycard)
            {
                return LocalizationDB.FormatT("[E] Арсенал Вероники (Ключ-карта со скидкой: ${0})", "[E] Veronika's Arsenal (Discounted Keycard: ${0})", gsm.CurrentKeycardPrice);
            }
            return LocalizationDB.T("[E] Арсенал и Таро Вероники", "[E] Veronika's Arsenal & Tarot");
        }

        public void Interact(GameObject interactor)
        {
            var gsm = GameStateManager.Instance;
            if (!CanInteract()) return;

            // A short answer from the crystal is visible even with voice muted or the split rig in use.
            _readingPulse = 0.26f;

            // Turn in carried Vibe Coder for bounty + Tarot reading + 777 Slot Machine roll!
            var carried = gsm.CarriedCoder as VibeCoderNPC;
            if (carried != null)
            {
                ProcessCoderTurnIn(gsm, carried);
                return;
            }

            int line = BriefingLine;
            if (line >= 0)
            {
                UI.GameUIManager.Instance.DismissBannerIfCurrent(_briefing[line].text);
                return;
            }
            if (!gsm.MetVeronika)
            {
                gsm.MetVeronika = true;
                gsm.BaitStock = Mathf.Max(gsm.BaitStock, 1);
                bool starter = gsm.IssueStarterNet();
                bool caught = gsm.PocketFrogCount > 0;
                bool atDesk = BugFrogManager.Instance && BugFrogManager.Instance.HasDeskFrog;
                if (!starter) gsm.AdvanceOnboarding(caught ? OnboardingStep.DepositFrogs : OnboardingStep.CatchFrogs);
                // Issue equipment immediately. If only the last few words
                // remain, give them a breath before the reply. E still skips.
                var studio = StudioAudioSystem.Instance;
                var welcome = studio ? studio.VeronikaVoiceSource : null;
                float tail = 0f;
                if (_callingOver && welcome && welcome.isPlaying &&
                    welcome.clip == studio.LoadVoClip("vo_veronika_intro", LocalizationDB.CurrentLanguage))
                {
                    float remaining = welcome.clip.length - welcome.time;
                    if (remaining > 0f && remaining <= 1.15f)
                    {
                        _invitation = welcome.clip;
                        tail = remaining;
                    }
                    else welcome.Stop();
                }
                _callingOver = false;
                bool frogs = false;
                _quotedNet = starter && gsm.GetEffectivePrice(GameStateManager.WeaponCatalog[0]) == 15;
                string assignment = _quotedNet
                    ? LocalizationDB.T("Вероника: Вот сачок за $15. Подарок от фирмы!\nВключите бесплатный Wi-Fi за кофейней и ловите первого!",
                        "Veronika: This $15 net is yours for free.\nSwitch on Wi-Fi past the coffee bar and catch the first one in!",
                        "维罗妮卡：这张捕网卖 15 美元，免费送您。\n去咖啡吧后面打开 Wi-Fi，抓住第一个跑来的人！")
                    : starter
                    ? LocalizationDB.T("Вероника: Держите сачок. За кофейней включите бесплатный Wi-Fi.\nКто первым прибежит, того и ловите.",
                        "Veronika: Take this net. Switch on free Wi-Fi past the coffee bar.\nCatch whoever comes running first.",
                        "维罗妮卡：拿好捕网。去咖啡吧后面打开免费 Wi-Fi。\n谁先跑来就抓谁。")
                    : FirstAssignment(gsm, atDesk, out frogs);
                _pointWest = starter;
                _replyIds = new[]
                {
                    gsm.TriedLobbyLift ? "vo_petrovich_lift" : "vo_petrovich_factory",
                    "vo_veronika_director",
                    frogs ? "vo_petrovich_staff" : "vo_petrovich_solder",
                    _quotedNet ? "vo_veronika_buynet" : null
                };
                _nextReply = 0;
                float Duration(int index, float minimum)
                {
                    var take = studio && _replyIds[index] != null ? studio.LoadVoClip(_replyIds[index], LocalizationDB.CurrentLanguage) : null;
                    return take ? Mathf.Max(minimum, take.length + .24f) : minimum;
                }
                _briefing = new (string text, float duration)[]
                {
                    (gsm.TriedLobbyLift
                        ? LocalizationDB.T("Петрович: Я к директору. У меня доля в заводе.\nЛифт даже не дёрнулся.",
                            "Petrovich: I need the director. It’s about my share. Lift’s dead.", "彼得罗维奇：我找总监要回我的股份。电梯动都没动。")
                        : LocalizationDB.T("Петрович: Я к директору. У меня доля в заводе. Как наверх?",
                            "Petrovich: I’m here for my share of the factory. How do I get up there?", "彼得罗维奇：我找总监要回我的股份。怎么上楼？"), Duration(0, 2.9f) + tail),
                    (LocalizationDB.T("Вероника: Директор теперь — искусственный интеллект.\nСократил все лифты. Северный ещё можно починить.",
                        "Veronika: Our director’s an AI now. Laid off all the lifts. We can still fix the north one.",
                        "维罗妮卡：现在总监是人工智能。把电梯全裁了。北边那台还能修。"), Duration(1, 4.2f)),
                    (frogs
                        ? LocalizationDB.T("Петрович: Лифт починю. А лягушек кто в штат взял?",
                            "Petrovich: I’ll fix it. Who put the frogs on payroll?",
                            "彼得罗维奇：电梯我来修。谁把青蛙招进公司的？")
                        : LocalizationDB.T("Петрович: Паяльник найдётся? С железом я договорюсь.",
                        "Petrovich: Got a soldering iron? I speak hardware.",
                        "彼得罗维奇：有烙铁吗？跟机器我聊得来。"), Duration(2, 3.2f)),
                    (assignment, frogs ? 5.8f : Duration(3, 4.8f))
                };
                _yieldToCatch = starter || (!gsm.HasUsedTracker && !gsm.WestUnlocked && gsm.Cash == 0);
                gsm.QueueDialogue(_briefing);
                return;
            }

            if (_yieldToCatch) return;
            if (gsm.BaitStock <= 0)
            {
                gsm.BaitStock = 1;
            }

            // Open Veronika's Arsenal & Upgrades Shop
            SpeakLine("vo_veronika_shop_open", null);
            gsm.SetScreen(GameScreen.Shop);
        }

        // A pocket lure lets a player bring a hire before saying hello. The
        // tutorial step can jump ahead without a single tracker deposit.
        private static string FirstAssignment(GameStateManager game, bool atDesk, out bool frogs)
        {
            frogs = false;
            if (game.InOutage && !game.NorthUnlocked)
                return LocalizationDB.T("Вероника: У нас авария P1. Сначала к баг-трекеру слева от стойки.",
                    "Veronika: We’ve got a P1. Bug Tracker first, left of my desk.",
                    "维罗妮卡：出了 P1 故障。先去柜台左边的漏洞追踪器处理一下。");
            if (game.NeedsTrackerVisit)
            {
                frogs = true;
                return LocalizationDB.T("Вероника: Вайбкодеры попросили ИИ: «Пусть баги сами прыгают в трекер».\nВаш прыгнул в карман. Отнесите в баг-трекер слева.",
                    "Veronika: The vibe coders told the AI, “Make bugs hop into the tracker.”\nYours hopped into your pocket. Bug Tracker’s on the left.",
                    "维罗妮卡：氛围程序员对 AI 说：“让漏洞自己跳进追踪器。”\n您这只跳进了口袋。请送到左边的漏洞追踪器。");
            }
            if (game.TotalCodersSoldToHr > 0)
                return LocalizationDB.T("Вероника: Обычно мне присылают резюме. А вы принесли прямо с человеком.",
                    "Veronika: People usually email me a résumé. Nobody’s ever delivered it with the applicant.",
                    "维罗妮卡：一般都是发简历。把应聘者一块儿送来的，您还是头一个。");
            if (game.SeatedCodersCount > 0)
                return LocalizationDB.T("Вероника: Вы уже посадили человека за стол? А я вам ещё даже вакансию не открыла.",
                    "Veronika: You’ve got someone at a desk already? I haven’t even posted the job.",
                    "维罗妮卡：人都已经坐下开工了？我还没发招聘启事呢。");
            if (game.HasUsedTracker && game.EligibleForMicroGrant)
                return LocalizationDB.T("Вероника: Грант за жабыча заберёте в магазине. Да, там тоже я.",
                    "Veronika: That bug-frog earned you a grant. See me at the shop. Yes, I work there too.",
                    "维罗妮卡：交了漏洞蛙还能领补贴。来商店找我。对，那边也是我值班。");
            if (game.Onboarding >= OnboardingStep.BuyNet)
                return LocalizationDB.T("Вероника: Паяльник продаю я. Приманка с Wi-Fi бесплатно.",
                    "Veronika: I sell soldering irons. I can throw in some Wi-Fi bait, too.",
                    "维罗妮卡：我店里有烙铁。还可以送您一份无线网诱饵。");
            frogs = true;
            return atDesk
                ? LocalizationDB.T("Вероника: Вайбкодеры попросили ИИ: «Пусть баги сами прыгают в трекер».\nЖабыч на стойке промахнулся. Ловите!",
                    "Veronika: The vibe coders told the AI, “Make bugs hop into the tracker.”\nThe frog on my counter missed. Catch it!",
                    "维罗妮卡：氛围程序员对 AI 说：“让漏洞自己跳进追踪器。”\n柜台上这只跳偏了。快抓住它！")
                : LocalizationDB.T("Вероника: Вайбкодеры попросили ИИ: «Пусть баги сами прыгают в трекер».\nВсе промахнулись. Поймайте жабыча в холле!",
                    "Veronika: The vibe coders told the AI, “Make bugs hop into the tracker.”\nThey all missed. Catch a bug-frog in the lobby!",
                    "维罗妮卡：氛围程序员对 AI 说：“让漏洞自己跳进追踪器。”\n全都跳偏了。去大厅抓一只漏洞蛙吧！");
        }

        public void SpeakLine(string voClipName, string bannerFallback)
        {
            var audio = StudioAudioSystem.Instance;
            float dur = audio != null && !string.IsNullOrEmpty(voClipName) ? audio.PlayVeronikaVo(voClipName) : 0f;
            if (dur <= 0.05f && LipSync != null)
            {
                LipSync.TriggerFallbackSpeech(3.0f);
            }
            var gsm = GameStateManager.Instance;
            if (gsm != null && !string.IsNullOrEmpty(bannerFallback))
            {
                gsm.RequestBanner(bannerFallback, Mathf.Max(3.2f, dur));
            }
        }

        private void ProcessCoderTurnIn(GameStateManager gsm, VibeCoderNPC coder)
        {
            if (Narrative.HireRelay.Guest(gsm))
            {
                // Leave the frog's side of the counter clear.
                Narrative.HireRelay.Mark(gsm, transform.TransformPoint(-.55f, 1.098f, .193f), true);
                return;
            }
            gsm.NotifyPlayerActivity();
            var spec = coder.Species;
            bool isShiny = coder.IsShiny;
            var rate = gsm.CurrentRate;
            int bounty = gsm.HrOffer(coder);
            if (isShiny) gsm.ShinyCodersCaught++;

            string tarotCard = spec.Archetype switch
            {
                CoderArchetype.SeniorArchitect => "XVI Башня",
                CoderArchetype.TeamLeadMeeter => "X Колесо Фортуны",
                CoderArchetype.CryptoBro => "XV Дьявол",
                _ => "0 Шут"
            };
            string mbti = spec.Archetype switch
            {
                CoderArchetype.SeniorArchitect => "INTJ",
                CoderArchetype.TeamLeadMeeter => "ENTJ",
                CoderArchetype.CryptoBro => "ENFP",
                _ => "INFP"
            };

            gsm.LastTarotVerdict = $"{LocalizationDB.Tr("Вайб-Чек")} — {LocalizationDB.Tr(tarotCard)} ({mbti})";
            gsm.TotalCodersSoldToHr++;
            gsm.OnCoderHandled(spec, true);
            gsm.CarriedCoder = null;
            Destroy(coder.gameObject);

            string cashTag = isShiny
                ? $"{LocalizationDB.Tr(spec.NameRu)} ×1.5 [{gsm.StyleRank}] ({gsm.LastTarotVerdict})"
                : $"{LocalizationDB.Tr(spec.NameRu)} [{gsm.StyleRank}] ({gsm.LastTarotVerdict})";
            gsm.PayStyled(bounty, cashTag, rate);

            // Trigger 777 HR-Roulette STRICTLY for Shiny (1-in-10 glowing) coders ONLY!
            // Regular coders (even Rare+) give crisp cash + Tarot verdict and never spin the slot machine.
            if (isShiny)
            {
                SpeakLine("vo_veronika_slot_spin", LocalizationDB.T(
                    "СИЯЮЩИЙ КАДР! ЗАКРУТИМ БАШКУ В HR-КРУТИЛКЕ!",
                    "SHINY CODER! SPINNING THE HR WHEEL!",
                    "闪光稀有程序员！启动 HR 幸运大转盘！"));

                VibeCoderRarity rollRarity = spec.Rarity < VibeCoderRarity.Rare
                    ? VibeCoderRarity.Rare
                    : spec.Rarity;
                gsm.Slot.StartRoll(gsm, rollRarity);
                if ((WeaponProgressionState.EnsureInstance().GetAggregatedPassiveStats().BadgeFlags & BadgeSpecialFlags.Lucky777DoubleChance) != 0)
                {
                    if (UnityEngine.Random.value < 0.25f)
                    {
                        gsm.Slot.CreditHireBonus(gsm, bounty);
                    }
                    else
                    {
                        StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 0.55f);
                    }
                }
                StudioAudioSystem.Instance?.PlayRewardSfx("shiny_sparkle", 0.95f);
                gsm.SetScreen(GameScreen.SlotMachine);
            }
            else
            {
                SpeakLine("vo_veronika_tarot_1", gsm.LastTarotVerdict);
                StudioAudioSystem.Instance?.PlayRewardSfx("slot_win_fanfare", 0.9f);
                gsm.TryTriggerStoryBeat(1 << 2, LocalizationDB.T(
                    "Герой: Погоди... ты реально оцениваешь прогеров по картам Таро и четырём буквам?! Ну и контора...",
                    "Hero: Wait... you seriously grade coders with Tarot cards and four MBTI letters?! What a company...",
                    "主角：等等……你真拿塔罗牌和四个字母给程序员定级？！什么奇葩公司……"), 4.2f, queue: true);
            }
        }
    }

    // One inlay on the actual E target, never on a neighbouring desk or through a wall.
    internal sealed class StationPromptRing
    {
        private static Material _material;
        private LineRenderer _rim;
        private Color _ink;

        internal bool UpdateFor<T>(T station, Color ink) where T : MonoBehaviour, IInteractable
        {
            var player = Player.PlayerFPSController.Instance;
            if (!player || !ReferenceEquals(player.CurrentInteractable, station) || !player.isActiveAndEnabled ||
                player.IsDowned || string.IsNullOrEmpty(player.CurrentPromptText) || !station.CanInteract() ||
                CampaignLiftTransition.IsActive || DeveloperConsoleController.IsOpen)
            {
                Hide();
                return false;
            }

            if (!_rim) Create(station.transform);
            if (!_rim.gameObject.activeSelf) _rim.gameObject.SetActive(true);
            if (_ink != ink)
            {
                _ink = ink;
                _rim.startColor = _rim.endColor = ink;
            }
            return true;
        }

        internal void Hide()
        {
            if (_rim && _rim.gameObject.activeSelf) _rim.gameObject.SetActive(false);
        }

        private void Create(Transform owner)
        {
            // Same depth-tested vertex colour as world signage; a dark keyline keeps pale stone readable.
            if (!_material)
            {
                var shader = Resources.Load<Shader>("Shaders/WorldFontDepth");
                _material = shader ? new Material(shader) : AttackWindupCue.Material;
            }
            var box = owner.GetComponent<BoxCollider>();
            var footprint = box ? new Bounds(box.center, box.size) : new Bounds(Vector3.up * .5f, Vector3.one);
            if (owner.TryGetComponent<VeronikaBoothController>(out _))
                foreach (var part in owner.GetComponents<BoxCollider>())
                    footprint.Encapsulate(new Bounds(part.center, part.size));
            float shortSide = Mathf.Min(footprint.size.x, footprint.size.z);
            float padding = Mathf.Clamp(shortSide * .15f, .025f, .15f);
            float width = Mathf.Clamp(shortSide * .05f, .012f, .042f);
            float x = footprint.extents.x + padding;
            float z = footprint.extents.z + padding;
            // A tangent bend on each quadrant follows the casework; the
            // keyline and light share one path even on a narrow control.
            float radius = Mathf.Min(x, z) * .42f;
            const int steps = 8;
            var corners = new Vector3[4 * (steps + 1)];
            for (int corner = 0; corner < 4; corner++)
            {
                float cx = (corner == 1 || corner == 2 ? -1 : 1) * (x - radius);
                float cy = (corner >= 2 ? -1 : 1) * (z - radius);
                for (int j = 0; j <= steps; j++)
                {
                    float angle = (corner + j / (float)steps) * Mathf.PI * .5f;
                    corners[corner * (steps + 1) + j] =
                        new Vector3(cx + radius * Mathf.Cos(angle), cy + radius * Mathf.Sin(angle), 0);
                }
            }
            _rim = MakeLine(owner, "Station prompt inlay", corners, width);
            var plane = _rim.transform;
            float lift = footprint.size.y < .35f ? .006f : .042f;
            plane.localPosition = new Vector3(footprint.center.x, footprint.min.y + lift, footprint.center.z);
            plane.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var border = MakeLine(plane, "Ink edge", corners, width * 1.65f);
            border.startColor = border.endColor = new Color(.075f, .065f, .055f, .85f);
            _rim.sortingOrder = 1;
        }

        private static LineRenderer MakeLine(Transform parent, string name, Vector3[] corners, float width)
        {
            var line = new GameObject(name).AddComponent<LineRenderer>();
            line.gameObject.layer = parent.gameObject.layer;
            line.transform.SetParent(parent, false);
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.loop = true;
            line.sharedMaterial = _material;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.startWidth = line.endWidth = width;
            line.positionCount = corners.Length;
            line.SetPositions(corners);
            return line;
        }
    }

    public enum StationKind
    {
        BugTerminal,
        CoffeeMachine,
        MacBookBaitDesk,
        WaterCooler,
        GalleyWorkstation,
        ArsenalCounter,
        ContractBoard,
        NorthElevatorPanel,
        NorthElevatorCabinEscape,
        ServerRack
    }



    public sealed class WaterPuddleHazard : MonoBehaviour, IElectrifiable
    {
        public InteractableStation OwnerStation;

        public void Electrify(float duration)
        {
            OwnerStation?.Electrify(duration);
        }

        private void OnTriggerEnter(Collider other)
        {
            var boss = other.GetComponentInParent<ElevatorBossController>();
            if (boss != null && boss.IsInCombat)
            {
                boss.NotifyEnteredWaterPuddle(OwnerStation != null && OwnerStation.ElectrifiedTimer > 0f);
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (OwnerStation != null && OwnerStation.ElectrifiedTimer > 0f)
            {
                var dmg = other.GetComponentInParent<IDamageable>();
                if (dmg != null && other.GetComponentInParent<Player.PlayerFPSController>() == null)
                {
                    dmg.ApplyDamage(new DamageInfo
                    {
                        Amount = 22f * Time.deltaTime,
                        EgoBreakMultiplier = 2.8f,
                        ArmorPiercing = 1f,
                        Kind = DamageKind.Electric,
                        HitPoint = other.transform.position,
                        HitDirection = Vector3.up
                    });
                }
            }
        }
    }
}
