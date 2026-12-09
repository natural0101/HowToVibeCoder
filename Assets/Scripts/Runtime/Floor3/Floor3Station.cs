using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public enum Floor3StationKind { Briefing, ExchangeFeed, GpuFuse, PowerPanel, CryoValve, Coffee, ToolSupply, BossStart, SettlementFixed, SettlementMarket, Exit, UpgradeTerminal }
    public sealed class Floor3Station : MonoBehaviour, IInteractable, IDamageable, IElectrifiable
    {
        public Floor3StationKind Kind;
        public int Index;
        public Transform ValveHandle;
        private float _cooldown;
        private Quaternion _closedRotation;
        private float _handleAngle, _ventStroke;
        private void Awake()
        {
            if (ValveHandle) _closedRotation = ValveHandle.localRotation;
        }
        private void Start() => RefreshConsumedState();
        private void Update()
        {
            _cooldown = Mathf.Max(0, _cooldown - Time.deltaTime);
            if (!ValveHandle || !Floor3Director.Instance) return;
            _ventStroke = Mathf.MoveTowards(_ventStroke, 0f, Time.deltaTime * 2.5f);
            float target = ValveOpenAngle() + 32f * Mathf.Sin(Mathf.PI * _ventStroke);
            float angle = Mathf.MoveTowards(_handleAngle, target, 350f * Time.deltaTime);
            if (angle != _handleAngle) SetHandleAngle(angle);
        }
        private float ValveOpenAngle() => (Floor3Director.Instance.CoolingMask & (1 << Index)) != 0 ? 90f : 0f;
        private void SetHandleAngle(float angle)
        {
            _handleAngle = angle;
            ValveHandle.localRotation = _closedRotation * Quaternion.AngleAxis(angle, Vector3.forward);
        }
        public bool CanInteract() => Floor3Director.Instance && GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing && _cooldown <= 0;
        public string GetPromptText() => Kind switch
        {
            Floor3StationKind.UpgradeTerminal => LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
            Floor3StationKind.Briefing => LocalizationDB.T("[E] Кристина: состояние GPU-фермы", "[E] Kristina: GPU farm status"),
            Floor3StationKind.ExchangeFeed => LocalizationDB.T("[E] Подтвердить синхронизацию котировок", "[E] Confirm quote synchronization", "[E] 确认行情同步"),
            Floor3StationKind.GpuFuse => LocalizationDB.T("[E] Забрать GPU-предохранитель", "[E] Take GPU fuse"),
            Floor3StationKind.PowerPanel => LocalizationDB.T("[E] Восстановить питание фермы", "[E] Restore farm power"),
            Floor3StationKind.CryoValve => string.Format(LocalizationDB.T("[E] Открыть криоклапан {0}", "[E] Open cryo valve {0}", "[E] 打开冷却阀 {0}"), Index + 1),
            Floor3StationKind.Coffee => LocalizationDB.T("[E] Энергетик: здоровье и кофе", "[E] Energy drink: health and coffee"),
            Floor3StationKind.ToolSupply => LocalizationDB.T("[E] Взять сервисный паяльник", "[E] Take service soldering iron"),
            Floor3StationKind.BossStart => LocalizationDB.T("[E] Запустить ферму", "[E] Start the farm"),
            Floor3StationKind.SettlementFixed => LocalizationDB.T("[E] Зафиксировать расчёт: $6000", "[E] Settle at fixed rate: $6000", "[E] 按固定汇率结算：$6000"),
            Floor3StationKind.SettlementMarket => LocalizationDB.FormatT("[E] Рыночный расчёт: ×{0:0.00}", "[E] Market settlement: ×{0:0.00}", Floor3Director.Instance ? Floor3Director.Instance.TokenRate : 1f),
            _ => LocalizationDB.T("[E] Лифт в отдел кибербезопасности", "[E] Lift to Cybersecurity")
        };
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            var d = Floor3Director.Instance;
            switch (Kind)
            {
                case Floor3StationKind.UpgradeTerminal:
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f); break; }
                    GameStateManager.Instance.SetScreen(GameScreen.Shop); break;
                case Floor3StationKind.Briefing: d.Briefing(); break;
                case Floor3StationKind.ExchangeFeed: d.ConfirmMarketFeed(); break;
                case Floor3StationKind.GpuFuse: if (d.CollectFuse(Index)) gameObject.SetActive(false); break;
                case Floor3StationKind.PowerPanel: d.RepairPower(); break;
                case Floor3StationKind.CryoValve: Vent(); break;
                case Floor3StationKind.Coffee: 
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }
                    if (PlayerFPSController.Instance) PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                    if (GameStateManager.Instance) GameStateManager.Instance.CoffeeCharges = GameStateManager.Instance.MaxCoffeeCharges;
                    StudioAudioSystem.Instance?.PlaySfx("coffee_sip"); _cooldown = 1; break;
                case Floor3StationKind.ToolSupply: GameStateManager.Instance.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron; break;
                case Floor3StationKind.BossStart: d.BeginBoss(); break;
                case Floor3StationKind.SettlementFixed: d.Settle(1); break;
                case Floor3StationKind.SettlementMarket: d.Settle(2); break;
                case Floor3StationKind.Exit: d.CompleteFloor(); if (d.Finished) CampaignLiftTransition.TryBegin(4); break;
            }
        }
        private void Vent()
        {
            if (_cooldown > 0 || !Floor3Director.Instance) return;
            if (!Floor3Director.Instance.BossActive && !Floor3Director.Instance.RegisterCooling(Index)) return;
            if (Floor3Director.Instance.BossActive || Floor3Director.Instance.CoolingMask == 7) _ventStroke = 1f;
            bool froze = Floor3Director.Instance.Boss && Floor3Director.Instance.Boss.VentCryo(transform.position);
            _cooldown = froze ? 8f : 2f;
            StudioAudioSystem.Instance?.PlaySfx("water_splash", .75f, .8f);
        }
        public bool ApplyDamage(DamageInfo info) { if (Kind != Floor3StationKind.CryoValve) return false; Vent(); return true; }
        public void Electrify(float duration) { if (Kind == Floor3StationKind.PowerPanel) Floor3Director.Instance?.RepairPower(); }
        public void RefreshConsumedState()
        {
            if (ValveHandle && Floor3Director.Instance)
            {
                _ventStroke = 0f;
                SetHandleAngle(ValveOpenAngle());
            }
            if (Kind == Floor3StationKind.GpuFuse && Floor3Director.Instance && (Floor3Director.Instance.FuseMask & (1 << Index)) != 0) gameObject.SetActive(false);
        }
    }
}
