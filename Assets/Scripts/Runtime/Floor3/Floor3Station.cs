using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public enum Floor3StationKind { Briefing, ExchangeFeed, GpuFuse, PowerPanel, CryoValve, Coffee, ToolSupply, BossStart, SettlementFixed, SettlementMarket, Exit, UpgradeTerminal, RackDiagnostics }
    public sealed class Floor3Station : MonoBehaviour, IInteractable, IDamageable, IElectrifiable
    {
        public Floor3StationKind Kind;
        public int Index;
        public Transform ValveHandle;
        private float _cooldown;
        private Quaternion _closedRotation;
        private float _handleAngle, _ventStroke;
        private bool _encounterVent;
        private bool _hiddenForFuse;
        private Renderer _wheelRenderer;
        private int _statusSlot;
        private MaterialPropertyBlock _wheelBlock;
        private Color _displayedSignal;
        private void Awake()
        {
            if (ValveHandle) _closedRotation = ValveHandle.localRotation;
        }
        private void Start()
        {
            if (Kind == Floor3StationKind.CryoValve && ValveHandle)
                BindValveSignal();
            RefreshConsumedState();
        }
        private void BindValveSignal()
        {
            foreach (var renderer in ValveHandle.GetComponentsInChildren<MeshRenderer>(true))
            {
                var materials = renderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    if (!materials[slot] || !materials[slot].name.StartsWith("Cryogenic status", System.StringComparison.Ordinal)) continue;
                    _wheelRenderer = renderer;
                    _statusSlot = slot;
                    _wheelBlock = new MaterialPropertyBlock();
                    return;
                }
            }
        }
        private void RefreshValveSignal(Floor3Director director, bool force = false)
        {
            if (!_wheelRenderer || (uint)Index >= 3u) return;
            Color signal = director.CircuitSignal(Index);
            // A valve still recharging must not look as bright as a usable vent.
            if (_encounterVent && _cooldown > 0f) signal *= .25f;
            if (!force && signal == _displayedSignal) return;
            Floor3Director.WriteCircuitSignal(_wheelBlock, _wheelRenderer, _statusSlot, signal);
            _displayedSignal = signal;
        }
        private void Update()
        {
            if (_encounterVent && Floor3Director.Instance && !Floor3Director.Instance.BossActive)
                RefreshConsumedState();
            _cooldown = Mathf.Max(0, _cooldown - Time.deltaTime);
            if (!ValveHandle || !Floor3Director.Instance) return;
            _ventStroke = Mathf.MoveTowards(_ventStroke, 0f, Time.deltaTime * 2.5f);
            float target = ValveOpenAngle() + 32f * Mathf.Sin(Mathf.PI * _ventStroke);
            float angle = Mathf.MoveTowards(_handleAngle, target, 350f * Time.deltaTime);
            if (angle != _handleAngle) SetHandleAngle(angle);
            RefreshValveSignal(Floor3Director.Instance);
        }
        private float ValveOpenAngle() => (Floor3Director.Instance.CoolingMask & (1 << Index)) != 0 ? 90f : 0f;
        private void SetHandleAngle(float angle)
        {
            _handleAngle = angle;
            ValveHandle.localRotation = _closedRotation * Quaternion.AngleAxis(angle, Vector3.forward);
        }
        public bool CanInteract()
        {
            var director = Floor3Director.Instance;
            var game = GameStateManager.Instance;
            if (!isActiveAndEnabled || !director || !game || game.CurrentScreen != GameScreen.Playing || _cooldown > 0) return false;
            return Kind switch
            {
                Floor3StationKind.GpuFuse => (uint)Index < 3u && (director.FuseMask & (1 << Index)) == 0,
                Floor3StationKind.CryoValve => (uint)Index < 3u,
                Floor3StationKind.BossStart => director.Boss && !director.Boss.Active && !director.Boss.Defeated && !(director.Arena && director.Arena.IsClosing),
                _ => (uint)Kind <= (uint)Floor3StationKind.RackDiagnostics
            };
        }
        public string GetPromptText() => !CanInteract() ? string.Empty : Kind switch
        {
            _ when DetachedTask => GameSaveSystem.DisconnectedHint,
            Floor3StationKind.SettlementFixed or Floor3StationKind.SettlementMarket or Floor3StationKind.Exit
                when GameSaveSystem.HostOwnsCheckpoint => Floor3Director.Instance.HostSettlementHint,
            Floor3StationKind.UpgradeTerminal => GameStateManager.Instance.GetArsenalPrompt(Floor3Director.Instance.BossActive),
            Floor3StationKind.Briefing => LocalizationDB.T("[E] Кристина: состояние GPU-фермы", "[E] Kristina: GPU farm status", "[E] 克里斯蒂娜：GPU 矿场状态"),
            Floor3StationKind.ExchangeFeed when Floor3Director.Instance.FeedOnline =>
                Floor3Director.Instance.FeedPrompt(),
            Floor3StationKind.ExchangeFeed when !Floor3Director.Instance.PlantOnline =>
                LocalizationDB.T("[E] Проверить связь с биржей", "[E] Check exchange connection", "[E] 检查行情连接"),
            Floor3StationKind.ExchangeFeed => LocalizationDB.T("[E] Подтвердить котировки", "[E] Confirm quotes", "[E] 确认行情"),
            Floor3StationKind.RackDiagnostics => LocalizationDB.T("[E] Снять показания стойки GPU", "[E] Read GPU rack telemetry", "[E] 读取 GPU 机架遥测数据"),
            Floor3StationKind.GpuFuse when BatchNotes.Available(Floor3Director.Instance) => BatchNotes.Cabinet(Index),
            Floor3StationKind.GpuFuse => LocalizationDB.T("[E] Забрать GPU-предохранитель", "[E] Take GPU fuse"),
            Floor3StationKind.PowerPanel when Floor3Director.Instance.PlantOnline =>
                LocalizationDB.T("[E] Проверить охлаждение", "[E] Check cooling", "[E] 查看冷却状态"),
            Floor3StationKind.PowerPanel when Floor3Director.Instance.PowerOnline => LocalizationDB.T("[E] Проверить порядок открытия клапанов", "[E] Check the valve sequence", "[E] 查看阀门开启顺序"),
            Floor3StationKind.PowerPanel when Floor3Director.Instance.FuseMask != 7 =>
                LocalizationDB.T("[E] Проверить предохранители", "[E] Check fuses", "[E] 检查保险丝"),
            Floor3StationKind.PowerPanel when BatchNotes.Local(Floor3Director.Instance) =>
                LocalizationDB.T("[E] Проверить щит. Чеки [N]", "[E] Check panel. Slips [N]", "[E] 查看配电箱。小票 [N]"),
            Floor3StationKind.PowerPanel => LocalizationDB.T("[E] Восстановить питание фермы", "[E] Restore farm power", "[E] 恢复矿场供电"),
            Floor3StationKind.CryoValve when Floor3Director.Instance.BossActive => string.Format(LocalizationDB.T("[E] Стравить тепло через клапан {0}", "[E] Vent heat through valve {0}", "[E] 通过阀门 {0} 散热"), Floor3Director.ValveMark(Index)),
            Floor3StationKind.CryoValve when !Floor3Director.Instance.PowerOnline =>
                LocalizationDB.T("[E] Клапан без питания. Что делать?", "[E] Valve has no power. What next?", "[E] 阀门没电。下一步怎么办？"),
            Floor3StationKind.CryoValve when Floor3Director.Instance.CoolingLatched(Index) =>
                string.Format(LocalizationDB.T("[E] Клапан {0} открыт. Где следующий?", "[E] Valve {0} is open. Where’s the next one?", "[E] 阀门 {0} 已开启。下一个在哪？"), Floor3Director.ValveMark(Index)),
            Floor3StationKind.CryoValve when Floor3Director.Instance.CoolingMask == 7 =>
                string.Format(LocalizationDB.T("[E] Проверить ход клапана {0}", "[E] Test valve {0}", "[E] 测试阀门 {0}"), Floor3Director.ValveMark(Index)),
            Floor3StationKind.CryoValve => string.Format(LocalizationDB.T("[E] Открыть криоклапан {0}", "[E] Open cryo valve {0}", "[E] 打开冷却阀 {0}"), Floor3Director.ValveMark(Index)),
            Floor3StationKind.Coffee when Floor3Director.Instance.BossActive => LocalizationDB.T("[E] Проверить запас станции", "[E] Check station supplies", "[E] 查看补给站库存"),
            Floor3StationKind.Coffee => LocalizationDB.T("[E] Выпить кофе и пополнить запас", "[E] Drink coffee and restock", "[E] 喝咖啡并补充库存"),
            Floor3StationKind.ToolSupply when GameStateManager.Instance.HasSolderingIron => LocalizationDB.T("[E] Проверить запас инструментов", "[E] Check tool supply", "[E] 查看工具库存"),
            Floor3StationKind.ToolSupply => LocalizationDB.T("[E] Взять сервисный паяльник", "[E] Take service soldering iron"),
            Floor3StationKind.BossStart when !Floor3Director.Instance.ReadyForBoss =>
                LocalizationDB.T("[E] Проверить блокировку запуска", "[E] Check startup lock", "[E] 检查启动锁定状态"),
            Floor3StationKind.BossStart => LocalizationDB.T("[E] Запустить ферму", "[E] Start the farm", "[E] 启动矿场"),
            Floor3StationKind.SettlementFixed or Floor3StationKind.SettlementMarket when Floor3Director.Instance.Verdict != 0 =>
                Floor3Director.Instance.SignedPrompt(),
            Floor3StationKind.SettlementFixed or Floor3StationKind.SettlementMarket
                when !Floor3Director.Instance.Boss || !Floor3Director.Instance.Boss.Defeated =>
                LocalizationDB.T("[E] Узнать, когда откроется расчёт", "[E] Check when payouts open", "[E] 查看何时可以结算"),
            Floor3StationKind.SettlementFixed => Floor3Director.Instance.SettlementPrompt(market: false),
            Floor3StationKind.SettlementMarket => Floor3Director.Instance.SettlementPrompt(market: true),
            Floor3StationKind.Exit when Floor3Director.Instance.Verdict == 0 =>
                LocalizationDB.T("[E] Проверить блокировку лифта", "[E] Check the lift lock", "[E] 检查电梯门锁"),
            Floor3StationKind.Exit => LocalizationDB.T("[E] Лифт в отдел кибербезопасности", "[E] Lift to Cybersecurity", "[E] 乘电梯前往网络安全部"),
            _ => string.Empty
        };
        internal static bool IsTeamTask(Floor3StationKind kind) => kind is Floor3StationKind.Briefing
            or Floor3StationKind.GpuFuse or Floor3StationKind.PowerPanel or Floor3StationKind.CryoValve
            or Floor3StationKind.ExchangeFeed;

        private bool DetachedTask => IsTeamTask(Kind) && GameSaveSystem.DetachedGuest &&
            !(Kind == Floor3StationKind.CryoValve && Floor3Director.Instance.BossActive);

        internal bool CanAdvance(Floor3Director director) => Kind switch
        {
            Floor3StationKind.Briefing => !director.Briefed,
            Floor3StationKind.GpuFuse => (director.FuseMask & (1 << Index)) == 0,
            Floor3StationKind.PowerPanel => director.FuseMask == 7 && !director.PowerOnline,
            Floor3StationKind.CryoValve => director.PowerOnline && director.CoolingMask != 7 &&
                !director.BossActive && !director.CoolingLatched(Index),
            Floor3StationKind.ExchangeFeed => director.PlantOnline && !director.FeedOnline,
            _ => false
        };

        private bool RequestTeamTask(Floor3Director director)
        {
            var room = LanCoopSession.Instance;
            if (!room || room.Role != CoopRole.Guest || !CanAdvance(director)) return false;
            room.RequestFarmTask(this, director.CircuitRevision);
            if (Kind == Floor3StationKind.Briefing) Floor3Director.ShowBriefing();
            return true;
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            if (DetachedTask)
            {
                GameStateManager.Instance.RequestBanner(GameSaveSystem.DisconnectedHint, 4f);
                return;
            }
            var d = Floor3Director.Instance;
            if (RequestTeamTask(d)) return;
            switch (Kind)
            {
                case Floor3StationKind.UpgradeTerminal:
                    GameStateManager.Instance.OpenArsenal(d.BossActive);
                    break;
                case Floor3StationKind.Briefing: d.Briefing(); break;
                case Floor3StationKind.ExchangeFeed:
                    if (!d.FeedOnline) d.ConfirmMarketFeed();
                    else
                    {
                        d.PreviewQuoteHistory();
                        if (d.CheckNotebook()) { _cooldown = .5f; break; }
                        float rate = d.TokenRate;
                        GameStateManager.Instance.RequestBanner(string.Format(LocalizationDB.T(
                            "Котировка ×{0:0.00}. К фиксированному курсу: {1:+0.0%;-0.0%;0%}. Сделка не заключена.",
                            "Live quote ×{0:0.00}. Against fixed: {1:+0.0%;-0.0%;0%}. No trade placed.",
                            "实时报价 ×{0:0.00}。与固定汇率相比：{1:+0.0%;-0.0%;0%}。未进行交易。"), rate, rate - 1f), 3f);
                        _cooldown = .5f;
                    }
                    break;
                case Floor3StationKind.RackDiagnostics:
                    GameStateManager.Instance.RequestBanner(RackReadout(d), 3f);
                    _cooldown = .5f;
                    break;
                case Floor3StationKind.GpuFuse: if (d.CollectFuse(Index)) RefreshConsumedState(); break;
                case Floor3StationKind.PowerPanel: d.RepairPower(); break;
                case Floor3StationKind.CryoValve: TryVent(d); break;
                case Floor3StationKind.Coffee: 
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }
                    if (PlayerFPSController.Instance) PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                    if (GameStateManager.Instance) GameStateManager.Instance.CoffeeCharges = GameStateManager.Instance.MaxCoffeeCharges;
                    if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("coffee_sip");
                    _cooldown = 1; break;
                case Floor3StationKind.ToolSupply:
                    if (GameStateManager.Instance.HasSolderingIron)
                        GameStateManager.Instance.RequestBanner(LocalizationDB.T("Паяльник уже в снаряжении.", "The soldering iron is already in your loadout.", "装备中已有电烙铁。"), 3f);
                    else GameStateManager.Instance.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron;
                    break;
                case Floor3StationKind.BossStart: d.BeginBoss(); break;
                case Floor3StationKind.SettlementFixed: d.Settle(1); break;
                case Floor3StationKind.SettlementMarket: d.Settle(2); break;
                case Floor3StationKind.Exit: d.CompleteFloor(); if (d.Finished) CampaignLiftTransition.TryBegin(4); break;
            }
        }
        private static string RackReadout(Floor3Director d)
        {
            if (d.FuseMask == 7 && BatchNotes.Available(d))
                return BatchNotes.Destination(d.Batch);
            if (!d.PowerOnline)
                return LocalizationDB.T("Дежурное питание. Вычислительные платы отключены до замены предохранителей.",
                    "Standby power. Compute boards offline until the fuses are replaced.", "待机供电。更换保险丝后计算板才能上线。");
            if (d.BossActive)
            {
                if (d.ThermalThrottle)
                    return LocalizationDB.T("Троттлинг GPU. Для сброса тепла открой криоклапан.",
                        "GPU clock throttled. Open a cryo valve to dump heat.", "GPU 已降频。打开冷却阀散热。");
                return string.Format(LocalizationDB.T("Нагрев фермы: {0:0}%. Порог троттлинга: 75%.",
                    "Farm heat: {0:0}%. Throttle threshold: 75%.", "矿场热量：{0:0}%。降频阈值：75%。"), d.Boss.Heat);
            }
            if (d.CoolingMask != 7)
                return string.Format(LocalizationDB.T("Питание есть, охлаждение не замкнуто. Следующий клапан: {0}.",
                    "Power online; cooling loop incomplete. Next valve: {0}.", "供电正常，冷却回路未闭合。下一阀门：{0}。"), Floor3Director.ValveMark(d.NextCoolingValve));
            return LocalizationDB.T("Питание штатное. Все три ветки охлаждения открыты.",
                "Power nominal. All three coolant branches are open.", "供电正常。三个冷却支路均已开启。");
        }
        private bool TryVent(Floor3Director director)
        {
            if (!director.BossActive && !director.RegisterCooling(Index)) return false;
            _encounterVent = director.BossActive;
            if (_encounterVent || director.CoolingMask == 7) _ventStroke = 1f;
            bool froze = director.Boss && director.Boss.VentCryo(transform.position);
            _cooldown = froze ? 8f : 2f;
            if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("water_splash", .75f, .8f);
            return true;
        }
        public bool ApplyDamage(DamageInfo info) =>
            Kind == Floor3StationKind.CryoValve && CanInteract() &&
            (RequestTeamTask(Floor3Director.Instance) || TryVent(Floor3Director.Instance));
        public void Electrify(float duration)
        {
            if (Kind == Floor3StationKind.PowerPanel && CanInteract() && !BatchNotes.Local(Floor3Director.Instance) &&
                !RequestTeamTask(Floor3Director.Instance))
                Floor3Director.Instance.RepairPower();
        }
        public void RefreshConsumedState()
        {
            var director = Floor3Director.Instance;
            if (!director) return;
            _encounterVent = false;
            _cooldown = 0f;
            if (ValveHandle)
            {
                _ventStroke = 0f;
                SetHandleAngle(ValveOpenAngle());
                RefreshValveSignal(director, true);
            }
            if (Kind != Floor3StationKind.GpuFuse || (uint)Index >= 3u) return;
            bool collected = (director.FuseMask & (1 << Index)) != 0;
            if (collected && gameObject.activeSelf)
            {
                _hiddenForFuse = true;
                gameObject.SetActive(false);
            }
            else if (!collected && _hiddenForFuse)
            {
                _hiddenForFuse = false;
                gameObject.SetActive(true);
            }
        }
    }
}
