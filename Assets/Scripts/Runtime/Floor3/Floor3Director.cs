using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class Floor3Director : MonoBehaviour, ICampaignHudSource, ICampaignProgress
    {
        public static Floor3Director Instance { get; private set; }
        public Transform EntryAnchor;
        public MinerLeviathanBoss Boss;
        public HowToVibeCoder.Floor2.DepartmentArenaLock Arena;
        public bool Briefed, FeedOnline, PowerOnline, Finished;
        public int CoolingMask, FuseMask, FrogsDelivered, Verdict;
        public float Elapsed;
        public event Action OnCompleted;
        // Existing field names remain readable by pre-depth campaign saves.
        private static readonly int[] CoolingOrder = { 1, 2, 0 };
        public int NextCoolingValve => CoolingOrder[Mathf.Clamp(Count(CoolingMask), 0, 2)];
        public int FloorIndex => 3;
        public bool FloorFinished => Finished;
        public Vector3 RespawnPosition => EntryAnchor ? EntryAnchor.position + Vector3.up * .05f : new Vector3(0, .05f, 20);
        public bool ReadyForBoss => FeedOnline && PowerOnline && (CoolingMask & 7) == 7;
        public float TokenRate => 1f + Mathf.Sin(Elapsed * .13f) * .32f;
        public string ObjectiveText => Finished ? LocalizationDB.T("Этаж 3 закрыт. Лифт готов.", "Floor 3 cleared. Lift ready.")
            : Boss && Boss.Defeated ? (Verdict == 0 ? LocalizationDB.T("Кристина ждёт расчёт и акт у северного лифта.", "Kristina awaits settlement and the report by the north lift.") : LocalizationDB.T("Акт подписан. Войди в северный лифт.", "Report signed. Enter the north lift."))
            : BossActive ? Boss.Hint
            : !Briefed ? LocalizationDB.T("Найди Кристину у биржевого терминала.", "Find Kristina by the exchange terminal.")
            : ReadyForBoss ? LocalizationDB.T("Питание, данные и охлаждение готовы. Запусти ферму.", "Power, data and cooling are ready. Start the farm.")
             : !PowerOnline ? string.Format(LocalizationDB.T("Собери предохранители {0}/3 и включи питание у сервисной панели.", "Collect fuses {0}/3 and restore power at the service panel.", "收集保险丝 {0}/3，然后在检修面板接通电源。"), Count(FuseMask))
            : CoolingMask != 7 ? string.Format(LocalizationDB.T("Охлаждение {0}/3. Порядок II → III → I. Следующий клапан: {1}.", "Cooling {0}/3. Order II → III → I. Next valve: {1}.", "冷却回路 {0}/3。顺序 II → III → I。下一个阀门：{1}。"), Count(CoolingMask), NextCoolingValve + 1)
            : LocalizationDB.T("Контуры синхронизированы. Подтверди биржевую линию у Кристины.", "Circuits synchronized. Confirm the exchange feed at Kristina's terminal.", "回路已同步。前往克里斯蒂娜的终端确认行情数据。" );
        private static int Count(int mask) => (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
        public bool BossActive => Boss && Boss.Active;
        public string BossTitle => LocalizationDB.T("МАЙНЕР-ЛЕВИАФАН", "MINER LEVIATHAN");
        public float BossHp => Boss ? Boss.Health : 0;
        public float BossMaxHp => Boss ? Boss.MaxHealth : 1;
        public float BossShield => Boss && !Boss.CoreExposed ? Boss.Heat : 0;
        public float BossMaxShield => 100f;
        public string BossPhaseText => Boss ? LocalizationDB.FormatT("ФАЗА {0}", "PHASE {0}", Boss.Phase) : "";
        public string BossHint => Boss ? Boss.Hint : "";
        private void Awake() { Instance = this; CampaignHud.Source = this; CampaignProgress.Active = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; if (ReferenceEquals(CampaignHud.Source, this)) CampaignHud.Source = null; if (ReferenceEquals(CampaignProgress.Active, this)) CampaignProgress.Active = null; }
        private void Start()
        {
            EntryAnchor ??= GameObject.Find("F3_Entry")?.transform;
            if (!Boss) Boss = FindFirstObjectByType<MinerLeviathanBoss>();
            var gsm = GameStateManager.Instance;
            if (!gsm) return;
            gsm.CurrentFloor = 3; gsm.HasStartedShift = true;
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.Belt) | (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.SolderingIron);
            if (gsm.CurrentScreen == GameScreen.MainMenu) gsm.SetScreen(GameScreen.Playing);
        }
        private void Update()
        {
            if (!GameStateManager.Instance || GameStateManager.Instance.CurrentScreen != GameScreen.Playing || Finished) return;
            Elapsed += Time.deltaTime;
        }
        public void Briefing()
        {
            Briefed = true;
            Banner("Кристина: Верни три GPU-предохранителя и подай питание. Затем открой охлаждение в порядке II, III, I: сначала обратка, потом насос, затем серверы. Подтверди синхронизацию у биржевого терминала. Курс живой — момент расчёта выбираешь сам.",
                "Kristina: Recover three GPU fuses and restore power. Open cooling in order II, III, I: return line, pump, then servers. Confirm synchronization at the exchange terminal. The token rate is live — you choose when to settle.",
                "克里斯蒂娜：找回三枚 GPU 保险丝并接通电源。按 II、III、I 的顺序开启冷却：回流、泵、服务器。然后在行情终端确认同步。汇率实时变化，结算时机由你决定。");
        }
        // Compatibility entry point for older scene bindings. No frog consumption.
        public void SubmitFrogs() => ConfirmMarketFeed();
        public void ConfirmMarketFeed()
        {
            if (FeedOnline) { Banner("Биржевая линия уже синхронизирована.", "The exchange feed is already synchronized.", "行情数据已同步。"); return; }
            if (!PowerOnline || CoolingMask != 7)
            { Banner("Сначала подай питание и открой охлаждение II → III → I. Иначе котировки теряются при перегреве.", "Restore power and open cooling II → III → I first. Overheating would otherwise drop the quotes.", "先接通电源，再按 II → III → I 开启冷却，否则过热会导致行情丢失。"); return; }
            FeedOnline = true; Reward();
            Banner("Котировки синхронизированы. Ферма готова к запуску.", "Quotes synchronized. The farm is ready to start.", "行情同步完成。矿场可以启动。");
        }
        public bool CollectFuse(int index)
        {
            if (index < 0 || index > 2 || (FuseMask & (1 << index)) != 0) return false;
            FuseMask |= 1 << index; StudioAudioSystem.Instance?.PlaySfx("case_tick", .8f);
            GameStateManager.Instance?.AddCash(ScaleFloor3Payout(350), LocalizationDB.T("GPU-предохранитель найден", "GPU fuse recovered", "已找到 GPU 保险丝"));
            return true;
        }
        public void RepairPower()
        {
            if (PowerOnline) { CoolingInstructions(); return; }
            if ((FuseMask & 7) != 7) { Banner("Не хватает GPU-предохранителей: ищи их у серверных клеток.", "GPU fuses are missing. Search the server cages."); return; }
            if (GameStateManager.Instance == null || !GameStateManager.Instance.HasSolderingIron) { Banner("Паяльник лежит у сервисной стойки.", "A soldering iron is available at the service counter."); return; }
            PowerOnline = true; Reward(); CoolingInstructions();
            HowToVibeCoder.Narrative.LunNarrative.AfterPowerRestored();
        }
        private void CoolingInstructions() => Banner("Питание есть. Открой клапаны II → III → I: обратка, насос, серверы. Ошибка сбросит только последовательность.",
            "Power restored. Open valves II → III → I: return, pump, servers. A wrong valve resets only the sequence.", "电源已接通。按 II → III → I 开阀：回流、泵、服务器。开错只会重置顺序。");
        public bool RegisterCooling(int index)
        {
            if (index < 0 || index > 2) return false;
            if (!PowerOnline) { Banner("Сначала восстанови питание сервисной панели.", "Restore power at the service panel first.", "先在检修面板接通电源。"); return false; }
            if (CoolingMask == 7) return true;
            if (index != NextCoolingValve)
            {
                CoolingMask = 0;
                Banner("Давление сброшено. Начни заново: II → III → I.", "Pressure released. Start again: II → III → I.", "压力已释放。请重新按 II → III → I 操作。"); return false;
            }
            CoolingMask |= 1 << index;
            if (CoolingMask == 7)
            {
                Reward(); Banner("Охлаждение синхронизировано. Подтверди котировки у биржевого терминала.", "Cooling synchronized. Confirm the quotes at the exchange terminal.", "冷却已同步。请在行情终端确认数据。");
            }
            else GameStateManager.Instance?.RequestBanner(string.Format(LocalizationDB.T("Контур принят. Следующий клапан: {0}.", "Circuit accepted. Next valve: {0}.", "回路已确认。下一个阀门：{0}。"), NextCoolingValve + 1), 4f);
            return true;
        }
        public void BeginBoss()
        {
            if (!ReadyForBoss) { Banner("Нужны питание, биржевая линия и три ветки охлаждения.", "Restore power, the exchange feed and all three cooling loops."); return; }
            if (Boss) { ApplyBossCoopScaling(); if (Arena) Arena.RequestStart(); else Boss.BeginEncounter(); }
        }
        public void BossCompleted() { StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s); Banner("Ферма остыла. Забери расчёт у Кристины и подпиши акт.", "Farm cooled down. Settle with Kristina and sign the report."); }
        public void Settle(int choice)
        {
            if (!Boss || !Boss.Defeated) { Banner("Сначала победи босса отдела, затем подпиши акт.", "Defeat the department boss before signing the report."); return; }
            if (Verdict != 0) { Banner("Акт уже подписан. Пройди к северному лифту.", "The report is already signed. Head to the north lift."); return; }
            if (choice < 1 || choice > 2) return;
            Verdict = choice;
            int baseAmount = choice == 1 ? 6000 : Mathf.RoundToInt(6000 * TokenRate);
            int amount = ScaleFloor3Payout(baseAmount);
            GameStateManager.Instance?.AddCash(amount, LocalizationDB.T("Расчёт финтех-отдела", "Fintech department settlement"));
        }
        public void CompleteFloor()
        {
            if (Verdict == 0) { Banner("Для лифта нужен подписанный расчёт. Победи Левиафана и вернись к расчётным стойкам.", "The lift requires a signed settlement. Defeat the Leviathan and return to the settlement desks."); return; }
            if (Finished) return;
            Finished = true; OnCompleted?.Invoke();
        }
        public void HandleKnockout() { if (Boss && Boss.Active) Boss.ResetEncounter(); }
        private void ApplyBossCoopScaling()
        {
            if (!Boss || Boss.Active || Boss.Defeated) return;
            float eliteMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().EliteHpMultiplier : 1f;
            float scaled = Mathf.Round(6000f * EconomyProgressionConfig.GetEnemyHpScale() * eliteMult);
            Boss.MaxHealth = scaled;
            Boss.Health = scaled;
        }
        private static int ScaleFloor3Payout(int baseSoloAmount)
        {
            var gsm = GameStateManager.Instance;
            float coopScale = EconomyProgressionConfig.GetCashFlowScale();
            float pactMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().RewardMultiplier : 1f;
            int scaled = Mathf.RoundToInt(baseSoloAmount * coopScale * pactMult);
            return gsm != null ? gsm.ComputeActivePayout(scaled, false) : scaled;
        }
        private static void Reward() => GameStateManager.Instance?.AddCash(ScaleFloor3Payout(1650), LocalizationDB.T("Контур фермы восстановлен", "Farm circuit restored"));
        private static void Banner(string ru, string en, string zh = null) => GameStateManager.Instance?.RequestBanner(zh == null ? LocalizationDB.T(ru, en) : LocalizationDB.T(ru, en, zh), 5f);
        [Serializable] private sealed class Save { public int FlowVersion; public bool Briefed, FeedOnline, PowerOnline, Finished; public int CoolingMask, FuseMask, FrogsDelivered, Verdict; public float Elapsed; public MinerLeviathanBoss.Snapshot Boss; }
        public string CaptureProgressJson() => JsonUtility.ToJson(new Save { FlowVersion = 2, Briefed = Briefed, FeedOnline = FeedOnline, PowerOnline = PowerOnline, Finished = Finished,
            CoolingMask = CoolingMask, FuseMask = FuseMask, FrogsDelivered = FrogsDelivered, Verdict = Verdict, Elapsed = Elapsed, Boss = Boss ? Boss.CaptureState() : null });
        public void RestoreProgressJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return; var data = JsonUtility.FromJson<Save>(json);
            Briefed = data.Briefed; FeedOnline = data.FeedOnline; PowerOnline = data.PowerOnline; Finished = data.Finished;
            CoolingMask = data.CoolingMask & 7; FuseMask = data.FuseMask & 7; FrogsDelivered = Mathf.Clamp(data.FrogsDelivered, 0, 3); Verdict = data.Verdict; Elapsed = data.Elapsed;
            if (data.FlowVersion < 2 && CoolingMask != 7)
            {
                // Preserve the number of legacy completed loops; align them with the new order.
                int completed = Count(CoolingMask); CoolingMask = 0;
                for (int i = 0; i < completed; i++) CoolingMask |= 1 << CoolingOrder[i];
            }
            if (Boss) Boss.RestoreState(data.Boss);
            if (Arena) Arena.RestoreAfterLoad();
            foreach (var station in FindObjectsByType<Floor3Station>(FindObjectsSortMode.None)) station.RefreshConsumedState();
        }
    }
}
