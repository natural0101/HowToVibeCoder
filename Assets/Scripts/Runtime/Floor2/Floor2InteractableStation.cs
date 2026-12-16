using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public enum Floor2StationKind { Briefing, Intake, Archive, Interview, Coffee, FoodBait, Microwave, Foosball, Blanket, RingLight, BossStart, VerdictContain, VerdictRelease, Exit, UpgradeTerminal, ArchivePrinter, ReviewBoard, Espresso, PromptTerminal }
    public sealed class Floor2InteractableStation : MonoBehaviour, IInteractable, IDamageable, IElectrifiable
    {
        public Floor2StationKind Kind;
        public string StationId;
        public Transform AimPivot;
        public Light Lamp;
        private float _cooldown, _flashRemaining, _lampRest;
        private Quaternion? _aimBeforeEncounter;
        private BoxCollider _detailCollider;
        internal BoxCollider DetailCollider => _detailCollider;
        private Renderer _scanner;
        private int _scannerSlot, _reviewCard = -1;
        private MaterialPropertyBlock _scannerBlock;
        private float _scannerPhase, _scannerActivity;
        private Transform _magnet;
        private LineRenderer[] _coffeeStreams;
        private ParticleSystem _steam;
        private Vector3 _magnetTarget;
        private Transform _promptProp;
        private Vector3 _promptRestPosition;
        private Quaternion _promptRestRotation;
        private const float JitterDuration = .38f;
        private float _jitterRemaining;

        internal static void BindOfficeDetails(UnityEngine.SceneManagement.Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != "Floor2_ArchitecturalOverhaul") continue;
                Bind(root.transform.Find("Zone_06_ArchivePrintServer/Archive_MFD"),
                    Floor2StationKind.ArchivePrinter, "ScannerGreenBar");
                Bind(root.transform.Find("Zone_03_ExecutiveMeetingRoom/Meeting_Whiteboard"),
                    Floor2StationKind.ReviewBoard, "AccentYellow");
                Bind(root.transform.Find("Zone_03_ExecutiveMeetingRoom/Meeting_Laptop1"),
                    Floor2StationKind.PromptTerminal, "Satin aluminium");
                Bind(root.transform.Find("Zone_01_KitchenCoffeePoint/Kitchen_EspressoAuto"),
                    Floor2StationKind.Espresso, "Auto_Coffee");
            }

            static void Bind(Transform model, Floor2StationKind kind, string materialName)
            {
                if (!model) return;
                var renderers = model.GetComponentsInChildren<MeshRenderer>();
                if (renderers.Length == 0) return;
                var bounds = renderers[0].bounds;
                foreach (var renderer in renderers) bounds.Encapsulate(renderer.bounds);

                // The authored whiteboard has a sibling collision proxy, not a child of its mesh.
                var sibling = model.parent ? model.parent.Find(model.name + "_Col") : null;
                var hit = sibling ? sibling.GetComponent<BoxCollider>() : null;
                if (hit && hit.GetComponent<Floor2InteractableStation>()) return;
                if (!hit && model.GetComponentInChildren<Floor2InteractableStation>()) return;
                foreach (var renderer in renderers)
                {
                    var materials = renderer.sharedMaterials;
                    int slot = System.Array.FindIndex(materials, m => m && m.name.StartsWith(materialName, System.StringComparison.Ordinal));
                    if (slot < 0) continue;
                    if (!hit)
                    {
                        // Keep the visual model and the original walkable geometry intact.
                        // Keep the laptop's hit area still while its mesh recoils.
                        bool terminal = kind == Floor2StationKind.PromptTerminal;
                        var proxy = new GameObject(model.name + (terminal ? "_Col" : "_Interaction"));
                        proxy.transform.position = bounds.center;
                        proxy.transform.SetParent(terminal ? model.parent : model, true);
                        hit = proxy.AddComponent<BoxCollider>();
                        hit.size = bounds.size;
                        hit.isTrigger = true;
                    }
                    var station = hit.gameObject.AddComponent<Floor2InteractableStation>();
                    station.Kind = kind;
                    station.StationId = model.name;
                    station._detailCollider = hit;
                    station.ConfigureDetail(renderer, slot, materials[slot]);
                    if (kind == Floor2StationKind.ArchivePrinter && Floor2Director.Instance &&
                        Floor2Director.Instance.gameObject.scene == station.gameObject.scene)
                        Floor2Director.Instance.DeedPrinter = station;
                    return;
                }
            }
        }

        private void ConfigureDetail(Renderer renderer, int slot, Material material)
        {
            if (Kind == Floor2StationKind.PromptTerminal)
            {
                _promptProp = renderer.transform;
                gameObject.AddComponent<VibeCodePromptSystem>();
            }
            else if (Kind == Floor2StationKind.ArchivePrinter)
            {
                _scanner = renderer;
                _scannerSlot = slot;
                _scannerBlock = new MaterialPropertyBlock();
            }
            else if (Kind == Floor2StationKind.ReviewBoard)
            {
                // A coloured review magnet rests on the marker tray between sessions.
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "Review magnet";
                var collider = marker.GetComponent<Collider>();
                collider.enabled = false;
                Destroy(collider);
                marker.GetComponent<MeshRenderer>().sharedMaterial = material;
                _magnet = marker.transform;
                _magnet.SetParent(renderer.transform, false);
                _magnet.localRotation = Quaternion.Euler(90f, 0f, 0f);
                _magnet.localScale = new Vector3(.075f, .008f, .075f);
                _magnet.localPosition = _magnetTarget = new Vector3(.55f, .927f, .0245f);
            }
            else
            {
                // Twin outlets and the porcelain demitasse are already part of the authored mesh.
                _coffeeStreams = new LineRenderer[2];
                for (int i = 0; i < _coffeeStreams.Length; i++)
                {
                    var pour = new GameObject("Espresso pour").AddComponent<LineRenderer>();
                    pour.transform.SetParent(renderer.transform, false);
                    pour.useWorldSpace = false;
                    pour.generateLightingData = true;
                    pour.sharedMaterial = material;
                    pour.positionCount = 2;
                    float side = i == 0 ? -1f : 1f;
                    pour.SetPosition(0, new Vector3(side * .031f, .207f, .186f));
                    pour.SetPosition(1, new Vector3(side * .024f, .131f, .186f));
                    pour.startWidth = .006f;
                    pour.endWidth = .003f;
                    pour.enabled = false;
                    _coffeeStreams[i] = pour;
                }
            }
        }

        internal Transform PromptSurface => _promptProp;

        private void PlayKitchenSteam()
        {
            if (!_steam)
            {
                bool espresso = Kind == Floor2StationKind.Espresso;
                var outlet = new GameObject("Kitchen steam").transform;
                outlet.SetParent(transform, false);
                if (espresso)
                {
                    var head = _coffeeStreams != null ? _coffeeStreams[0].transform : transform;
                    outlet.position = head.TransformPoint(new Vector3(0f, .14f, .21f));
                    outlet.rotation = Quaternion.LookRotation(Vector3.up + head.forward * .85f);
                }
                else
                {
                    // Use the vent on the oven casing, not the interaction volume.
                    const string kitchen = "Floor2_ArchitecturalOverhaul/Zone_01_KitchenCoffeePoint/";
                    var rebuiltOven = GameObject.Find(kitchen + "F2_KitchenVisuals/Island microwave");
                    var oven = rebuiltOven ? rebuiltOven.transform : transform.parent?.Find("f2_microwave");
                    Vector3 vent = rebuiltOven ? new Vector3(.33f, .24f, .046f) : new Vector3(.18f, .32f, .14f);
                    outlet.position = oven ? oven.TransformPoint(vent) : transform.position + Vector3.up * 1.4f;
                    outlet.rotation = Quaternion.LookRotation(Vector3.up + (oven ? oven.right : transform.right) * .75f);
                }

                _steam = outlet.gameObject.AddComponent<ParticleSystem>();
                _steam.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = _steam.main;
                main.playOnAwake = false;
                main.loop = false;
                main.duration = 1.15f;
                main.maxParticles = 24;
                main.scalingMode = ParticleSystemScalingMode.Shape;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.65f, .95f);
                main.startSpeed = espresso ? .23f : .45f;
                main.startSize = espresso ? .075f : .14f;
                main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
                main.startColor = espresso ? new Color(1f, .91f, .80f, .78f) : new Color(.90f, .97f, .92f, .82f);
                var cone = _steam.shape;
                cone.shapeType = ParticleSystemShapeType.Cone;
                cone.radius = espresso ? .009f : .022f;
                cone.angle = espresso ? 9f : 20f;
                var emission = _steam.emission;
                emission.rateOverTime = 0f;
                short count = (short)(espresso ? 3 : 6);
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, count, count, 3, espresso ? .45f : .22f) });
                var noise = _steam.noise;
                noise.enabled = true;
                noise.strength = .065f;
                noise.frequency = 1.3f;
                var size = _steam.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .55f, 1f, 2.2f));
                var fade = _steam.colorOverLifetime;
                fade.enabled = true;
                var gradient = new Gradient();
                gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(.3f, 0f), new GradientAlphaKey(1f, .18f), new GradientAlphaKey(0f, 1f) });
                fade.color = gradient;
                _steam.GetComponent<ParticleSystemRenderer>().sharedMaterial = BossOrdnance.Profile(0);
            }
            _steam.Play(false);
        }

        internal void PlayPromptJitter()
        {
            if (!_promptProp) return;
            if (_jitterRemaining <= 0f)
                _promptProp.GetLocalPositionAndRotation(out _promptRestPosition, out _promptRestRotation);
            _jitterRemaining = JitterDuration;
            TickPromptJitter(0f);
        }

        private void TickPromptJitter(float dt)
        {
            _jitterRemaining = Mathf.Max(0f, _jitterRemaining - dt);
            float envelope = _jitterRemaining / JitterDuration;
            float kick = envelope * envelope * Mathf.Cos((1f - envelope) * 5f * Mathf.PI);
            _promptProp.SetLocalPositionAndRotation(
                _promptRestPosition + _promptRestRotation * new Vector3(.032f * kick, .020f * Mathf.Abs(kick), 0f),
                _promptRestRotation * Quaternion.Euler(0f, 0f, -7f * kick));
        }

        private void OnDisable()
        {
            if (_steam) _steam.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_promptProp && _jitterRemaining > 0f)
                _promptProp.SetLocalPositionAndRotation(_promptRestPosition, _promptRestRotation);
            _jitterRemaining = 0f;
        }

        private void Awake() { if (Lamp) _lampRest = Lamp.intensity; }
        private void Update()
        {
            if (_aimBeforeEncounter.HasValue && Floor2Director.Instance && !Floor2Director.Instance.BossActive)
            {
                var pivot = AimPivot ? AimPivot : transform;
                pivot.localRotation = _aimBeforeEncounter.Value;
                _aimBeforeEncounter = null;
                _cooldown = _flashRemaining = 0f;
                if (Lamp) Lamp.intensity = _lampRest;
            }
            if (_detailCollider)
            {
                if (!GameStateManager.Instance || GameStateManager.Instance.CurrentScreen != GameScreen.Playing) return;
                _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);
                if (_jitterRemaining > 0f && _promptProp) TickPromptJitter(Time.deltaTime);
                if (_scanner)
                {
                    _scannerActivity = Mathf.MoveTowards(_scannerActivity, _cooldown > 0f ? 1f : 0f, 5f * Time.deltaTime);
                    _scannerPhase = Mathf.Repeat(_scannerPhase + Mathf.Lerp(1.6f, 12f, _scannerActivity) * Time.deltaTime, 2f * Mathf.PI);
                    float wave = .5f + .5f * Mathf.Sin(_scannerPhase);
                    var color = new Color(.14f, 1f, .5f) * Mathf.Lerp(.15f + .3f * wave, .8f + 2.4f * wave, _scannerActivity);
                    _scanner.GetPropertyBlock(_scannerBlock, _scannerSlot);
                    _scannerBlock.SetColor("emissiveFactor", color);
                    _scannerBlock.SetColor("_EmissionColor", color);
                    _scanner.SetPropertyBlock(_scannerBlock, _scannerSlot);
                }
                if (_magnet) _magnet.localPosition = Vector3.MoveTowards(_magnet.localPosition, _magnetTarget, 3f * Time.deltaTime);
                if (_coffeeStreams != null)
                    foreach (var stream in _coffeeStreams)
                        if (stream) stream.enabled = _cooldown > .22f;
                return;
            }
            if (_cooldown <= 0f) return;
            _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);
            if (Kind != Floor2StationKind.RingLight || !Lamp) return;
            _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.deltaTime);
            // The pool of light briefly dies back, then returns as the capacitor recharges.
            float recharge = Mathf.SmoothStep(.25f, 1f, 1f - _cooldown / 3f);
            Lamp.intensity = _lampRest * recharge + 20f * _flashRemaining / .2f;
        }
        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            var director = Floor2Director.Instance;
            if (!isActiveAndEnabled || !gsm || gsm.CurrentScreen != GameScreen.Playing || !director || _cooldown > 0f) return false;
            if (_detailCollider)
            {
                var player = PlayerFPSController.Instance;
                if (!player || !player.PlayerCamera) return false;
                var eye = player.PlayerCamera.transform.position;
                if ((_detailCollider.ClosestPoint(eye) - eye).sqrMagnitude > 2.5f * 2.5f) return false;
            }
            return Kind switch
            {
                Floor2StationKind.Intake => (director.CompletedNodes & 1) == 0 || gsm.PocketFrogCount > 0,
                Floor2StationKind.Archive => (director.CompletedNodes & 2) == 0,
                Floor2StationKind.Microwave => director.CanDistract(Floor2EmployeeRole.OfficeManager),
                Floor2StationKind.Foosball => director.CanDistract(Floor2EmployeeRole.FoosballChampion),
                Floor2StationKind.Interview => (director.CompletedNodes & 4) == 0,
                Floor2StationKind.BossStart => director.Boss && !director.Boss.Active && !director.Boss.Defeated && !(director.Arena && director.Arena.IsClosing),
                _ => (uint)Kind <= (uint)Floor2StationKind.PromptTerminal
            };
        }
        public string GetPromptText() => !CanInteract() ? string.Empty : Kind switch
        {
            Floor2StationKind.PromptTerminal => LocalizationDB.T("[E] Открыть ИИ-терминал", "[E] Open AI terminal", "[E] 打开 AI 终端"),
            Floor2StationKind.ArchivePrinter when FactoryShare.CanPrint(Floor2Director.Instance, GameStateManager.Instance) =>
                FactoryShare.PrinterPrompt,
            Floor2StationKind.ArchivePrinter => FactoryShare.RegisterPrompt(Floor2Director.Instance, GameStateManager.Instance),
            Floor2StationKind.ReviewBoard => LocalizationDB.T("[E] Отметить следующую карточку разбора", "[E] Mark the next review card", "[E] 标记下一张评审卡"),
            Floor2StationKind.Espresso => LocalizationDB.T("[E] Сварить эспрессо", "[E] Pull an espresso", "[E] 萃取一杯浓缩咖啡"),
            Floor2StationKind.UpgradeTerminal when Floor2Director.Instance.BossActive =>
                LocalizationDB.T("[E] Проверить доступ в арсенал", "[E] Check arsenal access", "[E] 查看军械库权限"),
            Floor2StationKind.UpgradeTerminal => LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
            Floor2StationKind.Briefing => LocalizationDB.T("[E] Спросить Алису о заводе и работе отдела",
                "[E] Ask Alice about the factory and her team", "[E] 向爱丽丝询问工厂和部门任务"),
            Floor2StationKind.Intake => LocalizationDB.T("[E] Сдать жабычей в лоток", "[E] Turn in bug-frogs at the tray", "[E] 把漏洞蛙交到托盘里"),
            Floor2StationKind.Archive when Floor2Director.Instance.RecordCount < 3 =>
                LocalizationDB.T("[E] Узнать, чьей подписи не хватает", "[E] Check missing signatures", "[E] 查看缺少的签名"),
            Floor2StationKind.Interview when !Floor2Director.Instance.InterviewVerified =>
                LocalizationDB.T("[E] Проверить статус собеседования", "[E] Check interview status", "[E] 查看面试状态"),
            Floor2StationKind.Interview when FrogInterview.Recorded(GameStateManager.Instance) =>
                LocalizationDB.T("[E] Подтвердить собеседование с жабычем", "[E] Confirm the bug-frog interview", "[E] 确认漏洞蛙的面试记录"),
            Floor2StationKind.Archive => LocalizationDB.T("[E] Вернуть три дела в архив", "[E] File three candidate records", "[E] 将三份档案归档"),
            Floor2StationKind.Interview => LocalizationDB.T("[E] Подтвердить собеседование", "[E] Confirm the interview", "[E] 确认面试"),
            Floor2StationKind.Coffee when Floor2Director.Instance.BossActive =>
                LocalizationDB.T("[E] Проверить запас станции", "[E] Check station supplies", "[E] 查看补给站库存"),
            Floor2StationKind.Coffee => LocalizationDB.T("[E] Матча: здоровье и запас кофе", "[E] Matcha: restore health and coffee"),
            Floor2StationKind.FoodBait => LocalizationDB.T("[E] Взять пиццу для приманки", "[E] Take pizza for bait", "[E] 取披萨作诱饵"),
            Floor2StationKind.Microwave => LocalizationDB.T("[E] Разогреть рыбу: отвлечь коуча", "[E] Reheat fish: distract the coach", "[E] 加热鱼，分散教练的注意力"),
            Floor2StationKind.Foosball => LocalizationDB.T("[E] Перебить серию чемпиона", "[E] Break the champion's streak", "[E] 终结冠军的连胜"),
            Floor2StationKind.Blanket => LocalizationDB.T("[E] Раздать пледы сотрудникам рядом", "[E] Offer blankets to nearby staff", "[E] 给附近的员工分发毯子"),
            Floor2StationKind.RingLight when FrogInterview.Open && Floor2Director.Instance.InterviewInReach(AimPivot ? AimPivot : transform) =>
                FrogInterview.LampPrompt,
            Floor2StationKind.RingLight => LocalizationDB.T("[E] Навести лампу и включить вспышку", "[E] Aim the light and flash", "[E] 瞄准并开启闪光灯"),
            Floor2StationKind.BossStart when !Floor2Director.Instance.ReadyForDirector =>
                LocalizationDB.T("[E] Проверить доступ к ретро", "[E] Check retro access", "[E] 查看复盘会权限"),
            Floor2StationKind.BossStart when Floor2Director.Instance.NeedsAgenda =>
                LocalizationDB.T("[E] Проверить повестку слева", "[E] Check the agenda on the left", "[E] 查看左边的议程"),
            Floor2StationKind.BossStart => LocalizationDB.T("[E] Начать обязательное ретро", "[E] Start mandatory retrospective", "[E] 启动强制复盘会"),
            Floor2StationKind.VerdictContain => Floor2Director.Instance.ReportPrompt(cancel: true),
            Floor2StationKind.VerdictRelease => Floor2Director.Instance.ReportPrompt(cancel: false),
            Floor2StationKind.Exit when GameSaveSystem.HostOwnsCheckpoint => MeetingMinutes.HostHint,
            Floor2StationKind.Exit when Floor2Director.Instance.Verdict == 0 =>
                LocalizationDB.T("[E] Проверить блокировку лифта", "[E] Check the lift lock", "[E] 检查电梯门锁"),
            Floor2StationKind.Exit when Floor2Director.Instance.ReturningForDeed =>
                LocalizationDB.T("[E] Уехать без выписки", "[E] Leave without the deed", "[E] 不取证明，直接上楼"),
            Floor2StationKind.Exit when FactoryShare.CanPrint(Floor2Director.Instance, GameStateManager.Instance) =>
                FactoryShare.LeavingWithoutCopy,
            Floor2StationKind.Exit => LocalizationDB.T("[E] Завершить этаж и вызвать лифт", "[E] Complete floor and call the lift", "[E] 完成本层并呼叫电梯"),
            _ => string.Empty
        };
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            var director = Floor2Director.Instance;
            var gsm = GameStateManager.Instance;
            switch (Kind)
            {
                case Floor2StationKind.PromptTerminal:
                    GetComponent<VibeCodePromptSystem>().SetMenuOpen(true);
                    break;
                case Floor2StationKind.ArchivePrinter:
                    string register = (director.CompletedNodes & 2) != 0
                        ? LocalizationDB.T("Архивная копия: все три дела приняты.", "Archive copy: all three records filed.", "归档副本：三份档案均已入库。")
                        : director.RecordCount < 3 ? director.MissingRecordHint()
                        : LocalizationDB.T("Готовы все три дела. Сдай их у архивных шкафов [E].",
                            "All three records are ready. File them at the cabinets [E].", "三份档案已齐。到档案柜前按 [E] 提交。");
                    if (FactoryShare.TryPrint(director, gsm))
                    {
                        // Do not queue instructions for a signature window that
                        // can expire while the player reads the deed.
                        if (director.Wayfinding != IntakeDirectory.Stop.Sign)
                            gsm.QueueBanner(register, 5f);
                    }
                    else if ((director.CompletedNodes & 2) != 0 || director.RecordCount == 3 || !director.PointToSigner())
                        gsm.RequestBanner(register, 5f);
                    _cooldown = 1.8f;
                    break;
                case Floor2StationKind.ReviewBoard:
                    _reviewCard = (_reviewCard + 1) % 3;
                    _magnetTarget = new Vector3(.55f * (1 - _reviewCard), 1.77f, .0245f);
                    gsm.RequestBanner(_reviewCard switch
                    {
                        0 => LocalizationDB.T("Записка коуча: «Кто опять поставил рыбу в микроволновку?»", "Coach’s note: “Who put fish in the microwave again?”", "教练便条：“谁又用微波炉热鱼了？”"),
                        1 => LocalizationDB.T("Чемпион оставил счёт на доске: «Обыграешь меня — вернусь на встречу».", "The champion left the score on the board: “Beat me and I’ll come back to the meeting.”", "冠军在板上留了比分：“赢了我，我就回来开会。”"),
                        _ => LocalizationDB.T("Записка лида: «Если разбор затянется, принесите плед».", "Design lead’s note: “If the review runs late, bring a blanket.”", "设计主管便条：“评审要是拖晚了，给我带条毯子。”")
                    }, 4f);
                    _cooldown = .65f;
                    break;
                case Floor2StationKind.Espresso:
                    _cooldown = 2.1f;
                    PlayKitchenSteam();
                    gsm.RequestBanner(LocalizationDB.T("Эспрессо для дежурного. Чашку оставь под носиком.", "Espresso for the person on duty. Leave the cup under the spout.", "这杯浓缩给值班的人。请把杯子留在出液口下方。"), 3f);
                    break;
                case Floor2StationKind.UpgradeTerminal:
                    if (director.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f); break; }
                    GameStateManager.Instance.SetScreen(GameScreen.Shop); break;
                case Floor2StationKind.Briefing: director.Briefing(); break;
                case Floor2StationKind.Intake: director.SubmitFrogs(); break;
                case Floor2StationKind.Archive: director.SubmitArchive(); break;
                case Floor2StationKind.Interview: director.SubmitInterview(); break;
                case Floor2StationKind.BossStart: director.BeginBoss(); break;
                case Floor2StationKind.VerdictContain: director.ChooseVerdict(1); break;
                case Floor2StationKind.VerdictRelease: director.ChooseVerdict(2); break;
                case Floor2StationKind.Exit:
                    if (GameSaveSystem.HostOwnsCheckpoint) { gsm.RequestBanner(MeetingMinutes.HostHint, 4f); break; }
                    director.CompleteFloor();
                    if (director.Finished) CampaignLiftTransition.TryBegin(3);
                    break;
                case Floor2StationKind.Coffee:

                    if (director.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }
                    if (PlayerFPSController.Instance) PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                    gsm.CoffeeCharges = gsm.MaxCoffeeCharges;
                    if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("coffee_sip", .8f);
                    _cooldown = 1f; break;
                case Floor2StationKind.FoodBait:
                    gsm.BaitStock = Mathf.Max(3, gsm.BaitStock);
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None)) actor.LureTo(transform.position, 12f);
                    _cooldown = 3f; break;
                case Floor2StationKind.Microwave:
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                        if (Vector3.Distance(actor.transform.position, transform.position) < 12f || actor.Role == Floor2EmployeeRole.OfficeManager)
                            actor.ApplyCounter(Floor2Counter.Fish, transform.position);
                    PlayKitchenSteam();
                    if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("water_splash", .6f);
                    _cooldown = 7f; break;
                case Floor2StationKind.Foosball:
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                        if (actor.Role == Floor2EmployeeRole.FoosballChampion && Vector3.Distance(actor.transform.position, transform.position) < 12f)
                            actor.ApplyCounter(Floor2Counter.Match, transform.position);
                    if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("galley_whack", .8f);
                    _cooldown = 5f; break;
                case Floor2StationKind.Blanket:
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                        if (Vector3.Distance(actor.transform.position, transform.position) < 4.5f) actor.ApplyCounter(Floor2Counter.Blanket, transform.position);
                    _cooldown = 5f; break;
                case Floor2StationKind.RingLight: Flash(); break;
            }
        }
        public void Flash()
        {
            if (_cooldown > 0f) return;
            Transform pivot = AimPivot ? AimPivot : transform;
            var boss = Floor2Director.Instance ? Floor2Director.Instance.Boss : null;
            if (boss && boss.Active) _aimBeforeEncounter ??= pivot.localRotation;
            Vector3 target = boss && boss.Active ? boss.transform.position + Vector3.up * 1.8f : pivot.position + pivot.forward * 7f;
            float closest = 16f;
            var employees = FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None);
            if (!boss || !boss.Active)
                foreach (var employee in employees)
                {
                    float distance = Vector3.Distance(employee.transform.position, pivot.position);
                    if (!employee.Resolved && distance < closest && employee.Role == Floor2EmployeeRole.CameraOffRemote
                        && employee.CanSeeLamp(pivot))
                    { closest = distance; target = employee.transform.position + Vector3.up * 1.3f; }
                }
            if ((target - pivot.position).sqrMagnitude > .01f) pivot.rotation = Quaternion.LookRotation(target - pivot.position);
            foreach (var employee in employees)
                if (InFlashCone(pivot, employee.transform.position + Vector3.up) && employee.CanSeeLamp(pivot))
                    employee.ApplyCounter(Floor2Counter.Light, pivot.position);
            if (boss && boss.Active && InFlashCone(pivot, boss.transform.position + Vector3.up * 1.8f)) boss.Flash(6f);
            _flashRemaining = .2f; _cooldown = 3f;
            if (Lamp) Lamp.intensity = _lampRest + 20f;
            if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("solder_zap", .55f, 1.5f);
        }
        private static bool InFlashCone(Transform pivot, Vector3 point) =>
            InFlashCone(point - pivot.position, pivot.forward);

        internal static bool InFlashCone(Vector3 delta, Vector3 forward) =>
            delta.sqrMagnitude < 256f && Vector3.Dot(forward, delta.normalized) > .5f;
        public bool ApplyDamage(DamageInfo info)
        {
            if (Kind != Floor2StationKind.RingLight) return false;
            Flash(); return true;
        }
        public void Electrify(float duration) { if (Kind == Floor2StationKind.RingLight) Flash(); }
    }
}
