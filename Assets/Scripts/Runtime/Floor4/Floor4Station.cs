using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public enum Floor4StationKind { Briefing, LeakIntake, BiometricKey, Polygraph, LaserNode, Coffee, ToolSupply, BossStart, VerdictSeal, VerdictPublish, Exit, UpgradeTerminal, AuditTerminal, EvidenceReplay }
    public sealed class Floor4Station : MonoBehaviour, IInteractable, IElectrifiable
    {
        public Floor4StationKind Kind;
        public int Index;
        public HowToVibeCoder.Narrative.LunEmergencyExitPresentation ExitPresentation;
        private void Start() => RefreshConsumedState();
        public bool CanInteract() => Floor4Director.Instance && GameStateManager.Instance && GameStateManager.Instance.CurrentScreen == GameScreen.Playing;
        public string GetPromptText() => Kind switch
        {
            Floor4StationKind.Exit when ExitPresentation && ExitPresentation.isActiveAndEnabled => ExitPresentation.Prompt,
            Floor4StationKind.UpgradeTerminal => LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
            Floor4StationKind.AuditTerminal => string.Format(LocalizationDB.T("[E] Прочитать журнал аудита {0}", "[E] Read audit log {0}", "[E] 阅读审计日志 {0}"), Index + 1),
            Floor4StationKind.EvidenceReplay => LocalizationDB.T("[E] Вывод: повтор сервисного токена", "[E] Conclusion: service-token replay", "[E] 结论：服务令牌重放"),
            Floor4StationKind.Briefing => LocalizationDB.T("[E] Виктория: допуск в архив NDA", "[E] Viktoria: NDA archive clearance"),
            Floor4StationKind.LeakIntake => LocalizationDB.T("[E] Вывод: украдены личные ключи", "[E] Conclusion: personal keys were stolen", "[E] 结论：个人密钥被盗"),
            Floor4StationKind.BiometricKey => LocalizationDB.T("[E] Забрать биометрический ключ", "[E] Take biometric key"),
            Floor4StationKind.Polygraph => LocalizationDB.T("[E] Пройти полиграф", "[E] Complete the polygraph"),
            Floor4StationKind.LaserNode => LocalizationDB.T("[E] Обесточить лазерный узел", "[E] Disconnect laser node"),
            Floor4StationKind.Coffee => LocalizationDB.T("[E] Медстанция: здоровье и кофе", "[E] Medical station: health and coffee"),
            Floor4StationKind.ToolSupply => LocalizationDB.T("[E] Взять сервисный паяльник", "[E] Take service soldering iron"),
            Floor4StationKind.BossStart => LocalizationDB.T("[E] Открыть архив NDA", "[E] Open NDA archive"),
            Floor4StationKind.VerdictSeal => LocalizationDB.T("[E] Опечатать архив и подписать акт", "[E] Seal the archive and sign the report"),
            Floor4StationKind.VerdictPublish => LocalizationDB.T("[E] Передать архив на внутренний аудит", "[E] Release archive for internal audit"),
            _ => LocalizationDB.T("[E] Забрать пропуск: завершить этаж 4", "[E] Collect pass: complete floor 4")
        };
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            var d = Floor4Director.Instance;
            switch (Kind)
            {
                case Floor4StationKind.UpgradeTerminal:
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f); break; }
                    GameStateManager.Instance.SetScreen(GameScreen.Shop); break;
                case Floor4StationKind.AuditTerminal: d.ReadAuditTerminal(Index); break;
                case Floor4StationKind.EvidenceReplay: d.ChooseEvidence(2); break;
                case Floor4StationKind.Briefing: d.Briefing(); break;
                case Floor4StationKind.LeakIntake: d.SubmitFrogs(); break;
                case Floor4StationKind.BiometricKey: if (d.CollectKey(Index)) gameObject.SetActive(false); break;
                case Floor4StationKind.Polygraph: d.VerifyIdentity(); break;
                case Floor4StationKind.LaserNode: d.DisableLaser(Index); break;
                case Floor4StationKind.Coffee: 
                    if (d.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }
                    if (PlayerFPSController.Instance) PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                    if (GameStateManager.Instance) GameStateManager.Instance.CoffeeCharges = GameStateManager.Instance.MaxCoffeeCharges;
                    StudioAudioSystem.Instance?.PlaySfx("coffee_sip"); break;
                case Floor4StationKind.ToolSupply: GameStateManager.Instance.OwnedWeaponsMask |= 1 << (int)WeaponType.SolderingIron; break;
                case Floor4StationKind.BossStart: d.BeginBoss(); break;
                case Floor4StationKind.VerdictSeal: d.SignVerdict(1); break;
                case Floor4StationKind.VerdictPublish: d.SignVerdict(2); break;
                case Floor4StationKind.Exit:
                    if (ExitPresentation && ExitPresentation.isActiveAndEnabled) ExitPresentation.RequestExit(d);
                    else d.CompleteFloor();
                    break;
            }
        }
        public void Electrify(float duration) { if (Kind == Floor4StationKind.LaserNode) Floor4Director.Instance?.DisableLaser(Index); }
        public void RefreshConsumedState()
        {
            if (Kind == Floor4StationKind.BiometricKey && Floor4Director.Instance && (Floor4Director.Instance.KeyMask & (1 << Index)) != 0) gameObject.SetActive(false);
        }
    }
}
