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
        private int _greetingIndex;
        private const string ReadyIdleClip = "idle_loop|idle|stand|breath";
        private const float MaxGazeYaw = 44f;
        private Transform _receptionBody;
        private Animation _bodyAnimation;
        private Transform _keyboard, _lowerSpine, _head, _leftHand, _rightHand, _leftIndexTip, _rightIndexTip;
        private bool KeyboardAtCounter => _keyboard != null && _keyboard.parent == transform && _keyboard.gameObject.activeInHierarchy;
        private float _typingWeight;
        private float _gazeYaw, _gazePitch, _torsoYaw;
        private string _receptionClip;
        private bool _visitorAtCounter;
        private static readonly string[] TarotGreetingsVo =
        {
            "vo_veronika_tarot_0",
            "vo_veronika_tarot_1",
            "vo_veronika_tarot_2"
        };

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
                    }
                }
            }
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
            if (Instance == this) Instance = null;
        }

        private void OnDisable()
        {
            _promptRing.Hide();
            _readyGlow = 0f;
        }

        private void Start()
        {
            HowToVibeCoder.Narrative.FloorOneShiftNote.Bind(gameObject.scene);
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

        private void UpdateReceptionPose(float dt)
        {
            var gsm = GameStateManager.Instance;
            var player = Player.PlayerFPSController.Instance;
            bool counterOpen = gsm != null && player != null && (gsm.CurrentScreen == GameScreen.Playing
                || gsm.CurrentScreen == GameScreen.Shop || gsm.CurrentScreen == GameScreen.SlotMachine);
            bool wasAtCounter = _visitorAtCounter;
            _visitorAtCounter = false;
            if (counterOpen)
            {
                Vector3 offset = player.transform.position - transform.position;
                float radius = wasAtCounter ? 4.5f : 3.5f;
                _visitorAtCounter = offset.sqrMagnitude < radius * radius && Vector3.Dot(transform.forward, offset) > 0f;
                if (_visitorAtCounter && !wasAtCounter)
                    _readingPulse = Mathf.Max(_readingPulse, 0.14f);
            }

            if (_receptionBody == null || !_receptionBody.gameObject.activeInHierarchy) return;
            float yaw = 0f;
            float pitch = 0f;
            if (_visitorAtCounter)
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
            // Look up first; the shoulders follow without pivoting the feet behind the desk.
            float gazeBlend = 1f - Mathf.Exp(-8f * dt);
            _gazeYaw = Mathf.Lerp(_gazeYaw, yaw, gazeBlend);
            _gazePitch = Mathf.Lerp(_gazePitch, pitch, gazeBlend);
            _torsoYaw = Mathf.Lerp(_torsoYaw, yaw * 0.4f, 1f - Mathf.Exp(-3f * dt));
            bool speaking = LipSync != null && LipSync.IsSpeaking;
            // A short bout at the physical keyboard between longer waits at the counter.
            bool typing = counterOpen && !_visitorAtCounter && !speaking && KeyboardAtCounter
                && _leftHand != null && _rightHand != null && _leftIndexTip != null && _rightIndexTip != null
                && Mathf.Repeat(_crystalPhase, 13.7f) < 4.2f;
            _typingWeight = Mathf.MoveTowards(_typingWeight, typing ? 1f : 0f, dt * (typing ? 0.9f : 1.8f));
            if (!counterOpen) return;

            string clip = _visitorAtCounter || _typingWeight > 0f ? ReadyIdleClip : "idle_foldarms";
            if (speaking) clip = "idle_talking";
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
            // The work shelf sits at 0.855 m: hinge at the waist to reach it, not by stretching the arms.
            if (_lowerSpine != null)
            {
                float lean = breath * 0.85f + 53f * _typingWeight;
                _lowerSpine.rotation = Quaternion.AngleAxis(_torsoYaw, transform.up)
                    * Quaternion.AngleAxis(lean, transform.right) * _lowerSpine.rotation;
            }
            if (_head != null)
            {
                float glance = LipSync != null && LipSync.IsSpeaking ? 0f :
                    Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(Mathf.Repeat(t, 9.2f) - 6.4f) / 1.3f);
                float deskYaw = Mathf.Lerp(8f * glance, 3f * keyColumn, _typingWeight);
                float yaw = _gazeYaw - (_lowerSpine != null ? _torsoYaw : 0f) + deskYaw * (1f - _counterGlow);
                float pitch = _gazePitch + 9f * _typingWeight - breath * 0.5f;
                _head.rotation = Quaternion.AngleAxis(yaw, transform.up) * Quaternion.AngleAxis(pitch, transform.right) * _head.rotation;
            }
            if (_typingWeight <= 0f || !KeyboardAtCounter) return;
            ReachKeyboard(_leftHand, _leftIndexTip, keyColumn, Mathf.Max(0f, Mathf.Sin(t * 15f)));
            ReachKeyboard(_rightHand, _rightIndexTip, keyColumn, Mathf.Max(0f, Mathf.Sin(t * 17f + 1.6f)));
        }

        private void ReachKeyboard(Transform hand, Transform fingertip, float keyColumn, float keystroke)
        {
            if (hand == null || fingertip == null || hand.parent == null || hand.parent.parent == null) return;
            Transform elbow = hand.parent;
            Transform shoulder = elbow.parent;
            float side = Mathf.Sign(Vector3.Dot(shoulder.position - _receptionBody.position, transform.right));
            Vector3 key = _keyboard.position + transform.right * (side * 0.085f + keyColumn * 0.018f)
                - transform.forward * 0.055f + transform.up * (0.05f - 0.012f * keystroke);
            Vector3 wrist = key - (transform.forward - transform.up).normalized * Vector3.Distance(hand.position, fingertip.position);
            Vector3 reach = wrist - shoulder.position;
            float upper = Vector3.Distance(shoulder.position, elbow.position);
            float lower = Vector3.Distance(elbow.position, hand.position);
            if (upper < 0.01f || lower < 0.01f || reach.sqrMagnitude < 0.0001f) return;

            // Keep a soft elbow when the far keys fall outside the arm span.
            float length = Mathf.Clamp(reach.magnitude, Mathf.Abs(upper - lower) + 0.001f, upper + lower - 0.008f);
            Vector3 axis = reach.normalized;
            float along = (upper * upper - lower * lower + length * length) / (2f * length);
            Vector3 bend = Vector3.ProjectOnPlane(-transform.up + transform.right * (side * 0.32f), axis).normalized;
            Vector3 toElbow = axis * along + bend * Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
            Quaternion shoulderTurn = Quaternion.FromToRotation(elbow.position - shoulder.position, toElbow);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, shoulderTurn, _typingWeight) * shoulder.rotation;
            Vector3 reachableWrist = shoulder.position + axis * length;
            Quaternion elbowTurn = Quaternion.FromToRotation(hand.position - elbow.position, reachableWrist - elbow.position);
            elbow.rotation = Quaternion.Slerp(Quaternion.identity, elbowTurn, _typingWeight) * elbow.rotation;
            Quaternion handTurn = Quaternion.FromToRotation(fingertip.position - hand.position, key - hand.position);
            hand.rotation = Quaternion.Slerp(Quaternion.identity, handTurn, _typingWeight) * hand.rotation;
        }

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            return isActiveAndEnabled && gsm != null && gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            var gsm = GameStateManager.Instance;
            if (gsm != null && gsm.CarriedCoder != null)
            {
                return LocalizationDB.T("[E] Сдать вайб-кодера Веронике на Вайб-Чек", "[E] Turn in Vibe Coder to Veronika for Vibe Check");
            }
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

            // First onboarding dialogue (4 crisp back-and-forth lines: 90s hero vs modern 2026 HR-tarot Veronika!)
            if (!gsm.MetVeronika)
            {
                gsm.MetVeronika = true;
                gsm.BaitStock = Mathf.Max(gsm.BaitStock, 1);
                gsm.AdvanceOnboarding(OnboardingStep.CatchFrogs);
                SpeakLine("vo_veronika_intro", null);
                gsm.QueueDialogue(
                    (LocalizationDB.T(
                        "Герой: Слышь, барышня, там у входа два рыжих квадрата бастуют, а лифт внизу вообще разнесли. Чё у вас тут творится?",
                        "Hero: Hey lady, two orange blocky guys are protesting outside and the lobby lift is wrecked. What the hell is going on?",
                        "主角：喂美女，门口两个橙色方块在闹事，楼下电梯也被砸烂了。这儿到底怎么回事？"), 3.9f),
                    (LocalizationDB.T(
                        "Вероника: Наш ИИ-Агент v0.1 захватил башню и вырубил лифты! Прогеры слетели с катушек на вайб-кодинге, а из багов попёрли жабычи.",
                        "Veronika: Our AI Agent v0.1 hijacked the tower and killed the lifts! Coders went feral on vibe-coding, and bug-frogs spilled out of prod.",
                        "维罗妮卡：我们的 AI 特工 v0.1 劫持了大楼还关了电梯！程序员写氛围代码写疯了，Bug 里还蹦出一堆蛤蟆。"), 4.4f),
                    (LocalizationDB.T(
                        "Герой: Понятно, дурдом на выезде... Как мне на второй этаж-то пробиться?",
                        "Hero: Got it, total madhouse... So how do I break through to Floor 2?",
                        "主角：懂了，大型疯人院……那我怎么冲上 2 楼？"), 3.2f),
                    (LocalizationDB.FormatT(
                        "Вероника: Через Техчасть на севере — но нужен Паяльник ($90) и Пропуск СБ (${0}). Лови кодеров и жабычей, тащи ко мне на Вайб-Чек — и закрутим башку в HR-крутилке!",
                        "Veronika: Through North Tech Section — grab a Soldering Iron ($90) and Security Pass (${0}). Catch coders & bug-frogs, bring them for a Vibe Check and spin my HR Wheel!",
                        gsm.CurrentKeycardPrice), 5.0f)
                );
                return;
            }

            if (gsm.BaitStock <= 0)
            {
                gsm.BaitStock = 1;
            }

            // Open Veronika's Arsenal & Upgrades Shop
            string vo = TarotGreetingsVo[_greetingIndex % TarotGreetingsVo.Length];
            _greetingIndex++;
            SpeakLine(vo, null);
            gsm.SetScreen(GameScreen.Shop);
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
            gsm.NotifyPlayerActivity();
            var spec = coder.Species;
            bool isShiny = coder.IsShiny;
            int bounty = spec.Bounty;
            if (isShiny)
            {
                bounty = Mathf.RoundToInt(bounty * EconomyProgressionConfig.ShinyBountyMultiplier);
                gsm.ShinyCodersCaught++;
            }
            if (gsm.HasUpgrade(Sidegrade.NetPro90s))
            {
                bounty = Mathf.RoundToInt(bounty * 1.35f);
            }
            var passiveStats = WeaponProgressionState.EnsureInstance().GetAggregatedPassiveStats();
            if (spec.Rarity == VibeCoderRarity.Common)
            {
                bounty = Mathf.Max(1, Mathf.RoundToInt(bounty * passiveStats.CommonCoderCashMultiplier));
            }
            // Applies StyleMultiplier (0.85x..1.60x) + additive OpenSpace cap + P1 outage floor
            bounty = gsm.ComputeActivePayout(bounty, includeOpenSpace: true);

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
            gsm.AddCash(bounty, cashTag);
            StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.9f);

            // Trigger 777 HR-Roulette STRICTLY for Shiny (1-in-10 glowing) coders ONLY!
            // Regular coders (even Rare+) give crisp cash + Tarot verdict and never spin the slot machine.
            if (isShiny)
            {
                StudioAudioSystem.Instance?.PlaySfx("shiny_sparkle", 0.95f);
                SpeakLine("vo_veronika_tarot_1", LocalizationDB.T(
                    "СИЯЮЩИЙ КАДР! ЗАКРУТИМ БАШКУ В HR-КРУТИЛКЕ!",
                    "SHINY CODER! SPINNING THE HR WHEEL!",
                    "闪光稀有程序员！启动 HR 幸运大转盘！"));

                VibeCoderRarity rollRarity = spec.Rarity < VibeCoderRarity.Rare
                    ? VibeCoderRarity.Rare
                    : spec.Rarity;
                gsm.Slot.StartRoll(gsm, rollRarity);
                if ((passiveStats.BadgeFlags & BadgeSpecialFlags.Lucky777DoubleChance) != 0)
                {
                    if (UnityEngine.Random.value < 0.25f)
                    {
                        int luckyBonus = gsm.Slot.Cashback > 0 ? gsm.Slot.Cashback : Mathf.Max(25, bounty);
                        gsm.AddCash(luckyBonus, LocalizationDB.T("Дискета 3.5\" на удачу: ×2 выигрыш 777!", "Lucky 3.5\" Floppy: 2x 777 payout!"));
                    }
                    else
                    {
                        StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.7f, 0.55f);
                    }
                }
                StudioAudioSystem.Instance?.StartSlotLoop();
                gsm.SetScreen(GameScreen.SlotMachine);
            }
            else
            {
                SpeakLine("vo_veronika_tarot_1", gsm.LastTarotVerdict);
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
            float shortSide = Mathf.Min(footprint.size.x, footprint.size.z);
            float padding = Mathf.Clamp(shortSide * .15f, .025f, .15f);
            float width = Mathf.Clamp(shortSide * .05f, .012f, .042f);
            float x = footprint.extents.x + padding;
            float z = footprint.extents.z + padding;
            float bevel = Mathf.Min(x, z) * .32f;
            // XY in the line's drawing plane. Chamfered corners stay off adjacent narrow F4 controls.
            Vector3[] corners =
            {
                new(-x + bevel, -z), new(x - bevel, -z), new(x, -z + bevel), new(x, z - bevel),
                new(x - bevel, z), new(-x + bevel, z), new(-x, z - bevel), new(-x, -z + bevel)
            };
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
