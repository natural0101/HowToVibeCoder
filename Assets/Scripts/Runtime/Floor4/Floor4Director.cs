using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using UnityEngine;

namespace HowToVibeCoder.Floor4
{
    public sealed class Floor4Director : MonoBehaviour, ICampaignHudSource, ICampaignProgress
    {
        public static Floor4Director Instance { get; private set; }
        public Transform EntryAnchor;
        public NDAWardenBoss Boss;
        public HowToVibeCoder.Floor2.DepartmentArenaLock Arena;
        public HowToVibeCoder.Narrative.LunEmergencyExitPresentation ExitPresentation;
        public bool Briefed, LeaksSealed, IdentityVerified, Finished;
        public int FrogsDelivered, KeyMask, LaserMask, Verdict;
        public event Action OnCompleted;
        public int AuditMask, EvidenceChoice;
        public const int TacticalPrepCost = 1200;
        private static readonly (ConsumableId id, int quantity)[] TacticalSupplies =
        {
            (ConsumableId.Coffee3In1, 2), (ConsumableId.AntiBugSpray, 1),
            (ConsumableId.BackupFloppy1998, 1), (ConsumableId.DeadlineBar, 1)
        };
        // BugFrogNPC roams a square extending 3.2 m on each axis. Keep the whole
        // patch on uninterrupted ground, not just its centre clear of a reader.
        private static readonly Vector3[] FrogNests =
        {
            new Vector3(-19f, 0f, 4f),
            new Vector3(16f, 0f, 18f),
            new Vector3(-19f, 0f, -17.5f)
        };
        private float _frogSpawnTimer;
        private int _frogSpawnIndex;
        private readonly List<BugFrogNPC> _frogs = new List<BugFrogNPC>();
        private bool _tacticalHintShown;
        private int _kitsIssued;
        private ArchiveDesk.Question _recheck;
        internal string IdentityPrompt => ArchiveDesk.Prompt(GameStateManager.Instance, _recheck);
        private readonly Floor4SecurityPanel _securityPanel = new Floor4SecurityPanel();
        private (string template, int first, int second) _objectiveKey;
        private string _objectiveText;
        private (string template, int phase) _phaseKey;
        private string _phaseText;
        public int AuditCount => (AuditMask & 1) + ((AuditMask >> 1) & 1) + ((AuditMask >> 2) & 1);
        public int FloorIndex => 4;
        public bool FloorFinished => Finished;
        public Vector3 RespawnPosition => EntryAnchor ? EntryAnchor.position + Vector3.up * .05f : new Vector3(0, .05f, 20);
        public bool ReadyForBoss => LeaksSealed && IdentityVerified && (LaserMask & 7) == 7;
        public string ObjectiveText => Finished ? LocalizationDB.T("Этаж 4 закрыт. Акт подписан.", "Floor 4 cleared. Report signed.", "第 4 层已通关。报告已签署。")
            : Boss && Boss.Defeated && GameSaveSystem.HostOwnsCheckpoint ? HostExitHint
            : Boss && Boss.Defeated ? (Verdict == 0 ? VerdictObjective : ArchiveDesk.Destination(GameStateManager.Instance, Verdict, false))
            : BossActive ? Boss.Hint
            : AuditFile.Enabled && (!LeaksSealed || !IdentityVerified) ? AuditFile.Objective(AuditFile.Guided(this))
            : !Briefed && !LeaksSealed ? LocalizationDB.T("От лифта сразу направо. Поговори с Викторией в бюро допуска.", "Turn right out of the lift. Talk to Viktoria at reception.", "出电梯后立即右转。到接待处找维多利亚。")
            : ReadyForBoss ? LocalizationDB.T("Вернись в главный коридор. Открой архив NDA на центральной стойке.", "Return to the main hall. Open the NDA archive at the centre stand.", "回到主走廊。在中央操作台打开保密档案室。")
            : !LeaksSealed ? AuditObjective()
            : IdentityVerified ? LaserObjective()
            : (KeyMask & 3) == 3 ? LocalizationDB.T("Оба биоключа у тебя. Пройди полиграф в стеклянной комнате за бюро.", "Both keys collected. Take the polygraph in the glass room past reception.", "两枚密钥已收集。到接待处后方的玻璃房做测谎测试。")
            : (KeyMask & 1) == 0 ? LocalizationDB.T("Забери биоключ 1 за стойками аудита в бюро допуска.", "Take key 1 behind the audit stands at reception.", "到接待处审计台后方拿取密钥 1。")
            : LocalizationDB.T("Биоключ 2 у журнала 3, рядом со шкафами архива.", "Key 2 is by log 3, near the archive cabinets.", "密钥 2 在日志 3 旁边，靠近档案柜。");

        private string AuditObjective()
        {
            string instruction = SecurityDirectory.NextLog(AuditMask) switch
            {
                SecurityDirectory.Stop.Log1 => LocalizationDB.T("Журналы {0}/3. №1 у дальней стены за полиграфом, со стороны бюро.",
                    "Logs {0}/3. No. 1 is by the far wall past the polygraph, on the reception side.", "日志 {0}/3。1 号在接待处这侧，测谎室后面的远墙边。"),
                SecurityDirectory.Stop.Log2 => LocalizationDB.T("Журналы {0}/3. №2 у рабочих мест на другой стороне коридора.",
                    "Logs {0}/3. No. 2 is by the desks across the main hall.", "日志 {0}/3。2 号在主走廊对面的办公桌旁。"),
                SecurityDirectory.Stop.Log3 => LocalizationDB.T("Журналы {0}/3. №3 у белых шкафов, рядом с лестницей.",
                    "Logs {0}/3. No. 3 is by the white cabinets near the stairs.", "日志 {0}/3。3 号在楼梯附近的白色档案柜旁。"),
                _ => LocalizationDB.T("Журналы {0}/3. Выбери причину утечки на одной из двух стоек у Виктории.",
                    "Logs {0}/3. Identify the leak at one of the two stands by Viktoria.", "日志 {0}/3。到维多利亚旁的两个审计台选择泄漏原因。")
            };
            return FormatObjective(instruction, AuditCount);
        }

        private int DisabledLaserCount => (LaserMask & 1) + ((LaserMask >> 1) & 1) + ((LaserMask >> 2) & 1);
        private string LaserObjective()
        {
            string template = SecurityDirectory.NextNode(LaserMask) switch
            {
                SecurityDirectory.Stop.Node1 => LocalizationDB.T("Лазеры {0}/3. Узел 1 в западной части коридора у входа в бюро.",
                    "Lasers {0}/3. Node 1 is on the west side by reception.", "激光节点 {0}/3。1 号在接待处外的走廊西侧。"),
                SecurityDirectory.Stop.Node2 => LocalizationDB.T("Лазеры {0}/3. Узел 2 в восточной части коридора, напротив бюро.",
                    "Lasers {0}/3. Node 2 is on the east side across from reception.", "激光节点 {0}/3。2 号在走廊东侧，接待处对面。"),
                _ => LocalizationDB.T("Лазеры {0}/3. Отключи узел 3 у стойки архива NDA.",
                    "Lasers {0}/3. Disable node 3 by the NDA archive stand.", "激光节点 {0}/3。关闭保密档案室操作台旁的 3 号节点。")
            };
            return FormatObjective(template, DisabledLaserCount);
        }
        private static string VerdictObjective => GameSaveSystem.HostOwnsCheckpoint ? HostExitHint : LocalizationDB.T("Подпиши акт на одной из двух стоек у аварийного выхода: опечатай архив NDA или передай его на аудит.",
            "Sign the report at either desk by the emergency exit: seal the NDA archive or release it for audit.",
            "到紧急出口旁的两张桌子中选择一张签署报告：封存 NDA 档案或将其移交审计。");
        private string FormatObjective(string template, int first, int second = -1)
        {
            var key = (template, first, second);
            if (key != _objectiveKey)
            {
                _objectiveText = second < 0 ? string.Format(template, first) : string.Format(template, first, second);
                _objectiveKey = key;
            }
            return _objectiveText;
        }
        public bool BossActive => Boss && Boss.Active;
        public string BossTitle => LocalizationDB.T("ХРАНИТЕЛЬ NDA", "NDA WARDEN");
        public float BossHp => Boss ? Boss.Health : 0;
        public float BossMaxHp => Boss ? Boss.MaxHealth : 1;
        public float BossShield => Boss ? Boss.RemainingDroneHealth : 0;
        public float BossMaxShield => Boss ? Boss.DroneMaxHealth * 4 : 1;
        public string BossPhaseText
        {
            get
            {
                if (!Boss) return string.Empty;
                const string ru = "ФАЗА {0}", en = "PHASE {0}";
                var key = (template: LocalizationDB.T(ru, en), phase: Boss.Phase);
                if (key != _phaseKey)
                {
                    _phaseText = LocalizationDB.FormatT(ru, en, key.phase);
                    _phaseKey = key;
                }
                return _phaseText;
            }
        }
        public string BossHint => Boss ? Boss.Hint : "";
        private void Awake() { Instance = this; CampaignHud.Source = this; CampaignProgress.Active = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; if (ReferenceEquals(CampaignHud.Source, this)) CampaignHud.Source = null; if (ReferenceEquals(CampaignProgress.Active, this)) CampaignProgress.Active = null; }
        private void Start()
        {
            if (!EntryAnchor)
            {
                var entry = GameObject.Find("F4_Entry");
                if (entry) EntryAnchor = entry.transform;
            }
            if (!Boss) Boss = FindFirstObjectByType<NDAWardenBoss>();
            _securityPanel.Bind(this);
            SecurityDirectory.Install(this);
            ViktoriaBriefingPose.Install(this);
            SecurityFixtures.Install(this);
            var g = GameStateManager.Instance;
            if (!g) return;
            g.CurrentFloor = 4; g.HasStartedShift = true;
            g.OwnedWeaponsMask |= (1 << (int)WeaponType.Belt) | (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.SolderingIron);
            if (g.CurrentScreen == GameScreen.MainMenu) g.SetScreen(GameScreen.Playing);
        }
        [Serializable]
        public struct TeamTasks
        {
            public bool present, briefed, leaks, verified, cleared;
            public int logs, keys, lasers, kitsIssued, verdict;

            internal bool Valid => kitsIssued >= 0 && (uint)verdict <= 2 && (verdict == 0 || cleared) &&
                ((!cleared && kitsIssued == 0) || (leaks && verified && lasers == 7)) &&
                (uint)logs <= 7 && (uint)keys <= 3 && (uint)lasers <= 7 &&
                (!leaks || logs == 7) && (!verified || keys == 3);
        }

        internal TeamTasks CaptureTeamTasks() => new TeamTasks
        {
            present = true, briefed = Briefed, leaks = LeaksSealed, verified = IdentityVerified,
            cleared = Boss && Boss.Defeated, verdict = Verdict,
            logs = AuditMask, keys = KeyMask, lasers = LaserMask, kitsIssued = _kitsIssued
        };

        internal void ApplyTeamTasks(TeamTasks tasks, bool firstSnapshot, bool ending = false)
        {
            if (Finished || HasHostReport) return;
            // Do not call interaction or reward methods on the replica. Moving a reader
            // between consumed and available also needs to handle a mid-shift join.
            bool updateReaders = KeyMask != tasks.keys;
            bool advanced = AuditMask != tasks.logs || updateReaders || LaserMask != tasks.lasers ||
                LeaksSealed != tasks.leaks || IdentityVerified != tasks.verified;
            Briefed = tasks.briefed;
            AuditMask = tasks.logs; KeyMask = tasks.keys; LaserMask = tasks.lasers;
            IdentityVerified = tasks.verified; LeaksSealed = tasks.leaks;
            if (!IdentityVerified) _recheck = ArchiveDesk.Question.None;
            EvidenceChoice = LeaksSealed ? 2 : 0;
            bool signed = Verdict != tasks.verdict;
            bool cleared = tasks.cleared && Boss && !Boss.Defeated;
            bool reopened = !tasks.cleared && Boss && (Boss.Defeated || (Boss.Active && !ReadyForBoss));
            Verdict = tasks.verdict;
            if (reopened)
            {
                Boss.RestoreState(null);
                if (Arena) Arena.RestoreAfterLoad();
            }
            else if (cleared)
            {
                Boss.RestoreState(new NDAWardenBoss.Snapshot { Defeated = true });
                if (Arena) Arena.RestoreAfterLoad();
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
            }
            if (signed && Verdict == 0 && ExitPresentation) ExitPresentation.ResetAfterLoad();
            if (updateReaders || signed) RefreshStations();
            // The first snapshot is a baseline, not a purchase. Reconnecting cannot refill supplies.
            bool issued = !firstSnapshot && tasks.kitsIssued > _kitsIssued;
            _kitsIssued = firstSnapshot ? tasks.kitsIssued : Math.Max(tasks.kitsIssued, _kitsIssued);
            if (issued) GiveTacticalKit(GameStateManager.Instance, PlayerFPSController.Instance, WeaponProgressionState.EnsureInstance());
            var game = GameStateManager.Instance;
            if (!game || ending || game.CurrentScreen != GameScreen.Playing) return;
            if (reopened) game.RequestBanner(ObjectiveText, 3f);
            else if (cleared || (signed && tasks.cleared)) game.RequestBanner(HostExitHint, 4f);
            else if (advanced) game.QueueBanner(ObjectiveText, 3f);
        }

        private SharedFinalReport _hostReport;
        internal bool HasHostReport => _hostReport.verdict != 0;
        private int _endingBalance;

        internal void ReceiveEnding(SharedFinalReport report, int balance)
        {
            if (Finished || HasHostReport) return;
            _hostReport = report;
            _endingBalance = balance;
        }

        private void ShowSharedEnding(GameStateManager game)
        {
            Verdict = _hostReport.verdict;
            Finished = true;
            if (Boss && !Boss.Defeated) Boss.RestoreState(new NDAWardenBoss.Snapshot { Defeated = true });
            if (Arena) Arena.RestoreAfterLoad();
            if (ExitPresentation) ExitPresentation.ResetAfterLoad();
            game.ApplySharedResult(_hostReport, _endingBalance);
            game.SetScreen(GameScreen.Victory);
            OnCompleted?.Invoke();
        }

        private void Update()
        {
            var g = GameStateManager.Instance;
            if (!g || g.CurrentScreen != GameScreen.Playing) return;
            // The room can resume traffic while the lift still owns the canvases.
            // Finish restores Playing, so present only after it releases the scene.
            if (HasHostReport && !Finished)
            {
                if (!GameSaveSystem.IsLoadPending && !CampaignLiftTransition.IsActive) ShowSharedEnding(g);
                return;
            }
            _securityPanel.Tick(Time.deltaTime, LaserMask);
            if (Finished) return;
            // Golden audit frogs can be turned in at the arsenal outside combat.
            _frogSpawnTimer -= Time.deltaTime;
            if (!BossActive && _frogSpawnTimer <= 0f) TrySpawnAuditFrog();
            if (ReadyForBoss && Boss && !Boss.Active && !Boss.Defeated)
            {
                if (!_tacticalHintShown)
                {
                    _tacticalHintShown = true;
                    if (GameSaveSystem.HostOwnsCheckpoint) ShowTeamKitHint();
                    else if (LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Host)
                        Banner("[K] Снабдить команду за $1200", "[K] Resupply team for $1200", "[K] 花费 $1200 为全队补给");
                    else Banner("[K] Здоровье и припасы за $1200", "[K] Health and supplies for $1200", "[K] 花费 $1200 恢复生命并补充物资");
                }
                if (GameInput.GetKeyDown(KeyCode.K) && !UI.GameUIManager.AuditCoversInput(g))
                {
                    TryBuyTacticalPrepPackage();
                }
            }
        }
        private void TrySpawnAuditFrog()
        {
            for (int i = _frogs.Count - 1; i >= 0; i--)
                if (!_frogs[i]) _frogs.RemoveAt(i);
            if (_frogs.Count >= EconomyProgressionConfig.GetMaxConcurrentFrogs()) return;

            _frogSpawnTimer = 6.5f;
            for (int i = 0; i < FrogNests.Length; i++)
            {
                var nest = FrogNests[_frogSpawnIndex];
                _frogSpawnIndex = (_frogSpawnIndex + 1) % FrogNests.Length;
                // Initialize and every landing use y=.01, so elevated props are
                // not valid ground. Also skip a nest occupied by another actor.
                if (!Physics.Raycast(nest + Vector3.up * .15f, Vector3.down, out var ground,
                        .20f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(ground.point.y - nest.y) > .02f)
                    continue;
                if (Physics.CheckBox(nest + Vector3.up * .80f, new Vector3(1.5f, .78f, 1.5f),
                        Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    continue;
                var frog = new GameObject("F4_AuditFrog").AddComponent<BugFrogNPC>();
                frog.Initialize(BugFrogTier.Hotfix8Dollar, nest);
                _frogs.Add(frog);
                break;
            }
        }
        private static bool CanRestock(WeaponProgressionState progress)
        {
            foreach (var item in TacticalSupplies)
            {
                var def = CorporateBadgeCatalog.GetConsumable(item.id);
                if (def != null && progress.GetConsumableCount(item.id) < def.MaxCarry) return true;
            }
            return false;
        }
        private static void ShowTeamKitHint() =>
            Banner("Припасы для команды покупает ведущий", "The host buys team supplies", "由房主为全队购买补给");

        public bool TryBuyTacticalPrepPackage()
        {
            if (!ReadyForBoss || BossActive || Finished || (Boss && Boss.Defeated)) return false;
            if (GameSaveSystem.HostOwnsCheckpoint) { ShowTeamKitHint(); return false; }
            var g = GameStateManager.Instance;
            if (!g) return false;
            var player = PlayerFPSController.Instance;
            var prog = WeaponProgressionState.EnsureInstance();
            bool needsRecovery = player && (player.Health < player.MaxHealth || player.Stamina < player.MaxStamina);
            if (!needsRecovery && g.TechDebt <= 0f && g.SecurityLevel <= 0f && g.ProdStability >= 100f && !CanRestock(prog))
            {
                Banner("Пополнять нечего. Деньги не списаны.", "Nothing to restore or restock. No charge.", "无需恢复或补充物资。未扣款。");
                return false;
            }
            if (!g.TrySpendCash(TacticalPrepCost))
            {
                Banner("Недостаточно кэша для тактического пакета СБ ($1200).", "Not enough cash for SEC Tactical Kit ($1200).", "资金不足，无法购买安保战术包（$1200）。");
                return false;
            }
            if (LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Host) _kitsIssued++;
            GiveTacticalKit(g, player, prog);
            return true;
        }

        private static void GiveTacticalKit(GameStateManager g, PlayerFPSController player, WeaponProgressionState prog)
        {
            if (player && !player.IsDowned)
            {
                player.Health = player.MaxHealth;
                player.Stamina = player.MaxStamina;
            }
            g.TechDebt = 0f;
            g.SecurityLevel = 0f;
            g.ProdStability = 100f;
            foreach (var item in TacticalSupplies) prog.AddConsumable(item.id, item.quantity);
            var audio = StudioAudioSystem.Instance;
            if (audio && AudioListener.volume > 0f) audio.PlaySfx("slot_win_fanfare", 0.9f);
            Banner("Припасы выданы. Техдолг списан.", "Resupplied. Tech debt cleared.", "已补充物资，技术债清零。");
        }
        public void Briefing()
        {
            Briefed = true;
            ShowBriefing();
        }

        internal static void ShowBriefing()
        {
            ViktoriaBriefingPose.Explain(Instance);
            if (AuditFile.Enabled)
            {
                var game = GameStateManager.Instance;
                if (game && Instance)
                    game.RequestBanner(Instance.LeaksSealed ? Instance.ObjectiveText : AuditFile.Brief, 5.5f);
                return;
            }
            Banner("Виктория: Сверь журналы трёх удалённых терминалов и выбери причину утечки на стойке аудита. Два биоключа откроют полиграф; три лазерных узла — путь к архиву. В бою сначала разбей камеры Хранителя.",
                "Viktoria: Compare logs from three remote terminals and identify the leak at the audit desk. Two biometric keys unlock the polygraph; three laser nodes clear the archive route. In combat, destroy the Warden's cameras first.",
                "维多利亚：核对三个远程终端的日志，在审计台判断泄漏原因。两枚生物密钥用于测谎仪，关闭三个激光节点可通往档案室。战斗时先摧毁守卫的摄像头。");
        }
        internal bool TestingCameraLine => _securityPanel.Testing;

        public void CallDutyDesk()
        {
            _securityPanel.CheckCameraLine();
            if (BossActive || (Arena && Arena.IsClosing))
                Banner("Дежурный: пост на связи. В архиве тревога, держись подальше от створок.", "Duty officer: line clear. Archive alarm is active. Stand clear of the gates.", "值班员：线路畅通。档案室已报警，请远离闸门。");
            else if (Verdict != 0)
            {
                var game = GameStateManager.Instance;
                if (game) game.RequestBanner(ArchiveDesk.Phone(game, Verdict), 5f);
            }
            else
                Banner("Дежурный: проверяю камеры. Зелёная вспышка у объектива — ответ посту.", "Duty officer: testing the cameras. A green flash at the lens means the camera answered.", "值班员：正在测试摄像头。镜头旁闪绿灯表示摄像头已响应。");
        }
        public void ReadAuditTerminal(int index)
        {
            if (index < 0 || index > 2) return;
            bool firstRead = (AuditMask & (1 << index)) == 0;
            if (firstRead && GameSaveSystem.HostOwnsCheckpoint) return;
            AuditMask |= 1 << index;
            if (firstRead) AwardCash(450, "Журнал аудита изучен", "Audit log analyzed", "已分析审计日志");
            ShowLog(index);
        }

        internal static void ShowLog(int index)
        {
            if (AuditFile.Enabled)
            {
                var game = GameStateManager.Instance;
                if (game && (uint)index < 3) game.RequestBanner(AuditFile.Glimpse(index), 5f);
                return;
            }
            switch (index)
            {
                case 0: Banner("Журнал 1/3: личные биоключи сотрудников не покидали сейф. Входы подписаны исправно.", "Log 1/3: employee biometric keys never left the safe. Personal sign-ins have valid signatures.", "日志 1/3：员工生物密钥从未离开保险柜。个人登录签名有效。"); break;
                case 1: Banner("Журнал 2/3: один сервисный токен запросил архив с двух узлов в одну секунду.", "Log 2/3: the same service token requested the archive from two nodes in the same second.", "日志 2/3：同一服务令牌在同一秒从两个节点请求访问档案。"); break;
                case 2: Banner("Журнал 3/3: повторный запрос принят без нового одноразового кода. Сервисный токен можно воспроизвести.", "Log 3/3: a repeated request was accepted without a new one-time code. The service token can be replayed.", "日志 3/3：重复请求未使用新的一次性验证码也被接受。服务令牌可被重放。"); break;
            }
        }
        // Preserve the legacy scene entry point while replacing the repeated frog objective.
        public void SubmitFrogs() => ChooseEvidence(1);
        public void ChooseEvidence(int choice)
        {
            if (LeaksSealed) { Banner("Причина установлена. Сервисный токен отозван, утечка закрыта.", "Cause confirmed. Service token revoked; leak sealed.", "原因已确认。服务令牌已撤销，泄漏已封堵。"); return; }
            var game = GameStateManager.Instance;
            if (!game) return;
            if (AuditMask != 7)
            {
                if (AuditFile.Enabled)
                    game.RequestBanner(AuditFile.Offered(this) ? AuditFile.Missing : ObjectiveText, 4f);
                else Banner("Сначала прочитай все три журнала удалённых терминалов.", "Read all three remote-terminal logs first.", "请先阅读三个远程终端的日志。");
                return;
            }
            if (choice != 2)
            {
                if (AuditFile.Enabled) game.RequestBanner(AuditFile.Finding(false), 5.8f);
                else Banner("Личные ключи не покидали сейф. Сравни время запросов и проверку одноразового кода.", "Personal keys never left the safe. Compare request times and the one-time-code check.", "个人密钥从未离开保险柜。请比较请求时间和一次性验证码检查。");
                return;
            }
            if (GameSaveSystem.HostOwnsCheckpoint) return;
            EvidenceChoice = 2;
            LeaksSealed = true;
            Reward();
            if (AuditFile.Enabled) { game.RequestBanner(AuditFile.Finding(true), 5.8f); return; }
            Banner("Верно: повтор сервисного токена. Токен отозван, для каждого запроса включён одноразовый код.", "Correct: service-token replay. The token is revoked and each request now requires a one-time code.", "正确：服务令牌重放。令牌已撤销，每次请求现在都需要一次性验证码。");
        }
        public bool CollectKey(int index)
        {
            if (GameSaveSystem.HostOwnsCheckpoint || index < 0 || index > 1 || (KeyMask & (1 << index)) != 0) return false;
            KeyMask |= 1 << index;
            var audio = StudioAudioSystem.Instance;
            if (audio && AudioListener.volume > 0f) audio.PlaySfx("case_tick");
            AwardCash(550, "Биоключ получен", "Biometric key acquired", "已获得生物密钥");
            return true;
        }
        public void VerifyIdentity()
        {
            var game = GameStateManager.Instance;
            if (!game) return;
            if (!IdentityVerified)
            {
                if ((KeyMask & 3) != 3) { game.RequestBanner(ArchiveDesk.MissingKey(KeyMask), 5f); return; }
                if (GameSaveSystem.HostOwnsCheckpoint) return;
                IdentityVerified = true;
                _recheck = ArchiveDesk.Question.None;
                Reward();
            }
            game.RequestBanner(ArchiveDesk.Verify(game, ref _recheck), 5.4f);
        }
        public void DisableLaser(int index)
        {
            if (index < 0 || index > 2) return;
            int before = LaserMask; LaserMask |= 1 << index;
            if (before != 7 && LaserMask == 7) Reward();
        }
        public void BeginBoss()
        {
            if (!ReadyForBoss) { Banner("Архив закрыт: заверши утечки, полиграф и лазерную сеть.", "Archive locked: finish the leaks, polygraph and laser network."); return; }
            if (Boss) { ApplyBossCoopScaling(); if (Arena) Arena.RequestStart(); else Boss.BeginEncounter(); }
        }
        public void BossCompleted()
        {
            var audio = StudioAudioSystem.Instance;
            if (audio) audio.PlayMusic(MusicTrack.Office90s);
            var game = GameStateManager.Instance;
            if (game) game.RequestBanner(VerdictObjective, 5f);
        }
        internal static string HostExitHint => GameSaveSystem.DetachedGuest ? GameSaveSystem.DisconnectedHint
            : Instance && Instance.Verdict != 0
                ? ArchiveDesk.Destination(GameStateManager.Instance, Instance.Verdict, true)
                : Instance && (!Instance.Boss || !Instance.Boss.Defeated)
                ? LocalizationDB.T("Ведущий подпишет акт после победы над Хранителем.",
                    "The host can sign after the Warden is defeated.", "击败守卫后由房主签署报告。")
                : LocalizationDB.T("Акт подписывает ведущий. Дождись его у выхода.",
                    "The host signs the report. Wait by the exit.", "由房主签署报告。请在出口等候。");

        private static bool WaitForHost()
        {
            // A change of host must not turn a queued receipt into a local signature.
            if (Instance && Instance.HasHostReport) return true;
            if (!GameSaveSystem.HostOwnsCheckpoint) return false;
            GameStateManager.Instance?.RequestBanner(HostExitHint, 4f);
            return true;
        }

        public void SignVerdict(int choice)
        {
            if (WaitForHost()) return;
            if (!Boss || !Boss.Defeated) { Banner("Сначала победи босса отдела, затем подпиши акт.", "Defeat the department boss before signing the report.", "先击败部门首领，再签署报告。"); return; }
            var game = GameStateManager.Instance;
            if (!game || Finished) return;
            if (Verdict != 0)
            {
                if (FactoryShare.HasCopy(game)) game.RequestBanner(FactoryShare.Signed(Verdict == 1), 5.2f);
                else if (Verdict == 1) Banner("Копия акта: архив опечатан. За ключи отвечает Виктория.", "File copy: archive sealed. Viktoria has custody of the keys.", "报告副本：档案室已封存，钥匙由维多利亚保管。");
                else Banner("Копия акта: материалы переданы внутреннему аудиту под расписку.", "File copy: internal audit signed for the evidence.", "报告副本：内审部门已签收证据。");
                return;
            }
            if (choice < 1 || choice > 2) return;
            Verdict = choice;
            int? capped = AwardCash(8100, "Акт отдела безопасности", "Security department report", "安保部报告");
            game.RequestBanner(ArchiveDesk.Signature(game, choice == 1, capped), capped.HasValue ? 6.5f : 5.2f);
        }
        public void CompleteFloor()
        {
            if (WaitForHost()) return;
            var g = GameStateManager.Instance;
            if (!g) return;
            if (!Boss || !Boss.Defeated)
            { Banner("Сначала победи босса отдела, затем подпиши акт.", "Defeat the department boss before signing the report.", "先击败部门首领，再签署报告。"); return; }
            if (Verdict == 0) { g.RequestBanner(VerdictObjective, 5f); return; }
            if (Finished) { g.SetScreen(GameScreen.Victory); return; }
            Finished = true;
            bool personal = !GameSaveSystem.PersonalSlotProtected;
            g.ReportNeedsSave = personal && g.HasStartedShift;
            bool saved = personal && GameSaveSystem.SaveNow();
            g.SetScreen(GameScreen.Victory);
            CoopWorldSync.Instance?.PublishEnding();
            if (!personal) Banner("Акт подписан. Личная смена не изменена.",
                "Report signed. Your own shift is unchanged.", "报告已签署。你的个人存档未更改。");
            else if (saved) Banner("Башня «ЭНТРОПИК» пройдена. Итоговый акт сохранён.",
                "ENTROPIC tower completed. Final report saved.", "熵能大厦已通关。最终报告已保存。");
            else Banner("Башня «ЭНТРОПИК» пройдена. Не удалось сохранить акт — проверь доступ к сохранениям.",
                "ENTROPIC tower completed. The report could not be saved — check save access.", "熵能大厦已通关。报告保存失败，请检查存档权限。");
            OnCompleted?.Invoke();
        }
        public void HandleKnockout() { if (Boss && Boss.Active) Boss.ResetEncounter(); }
        private void ApplyBossCoopScaling()
        {
            if (!Boss || Boss.Active || Boss.Defeated) return;
            float eliteMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().EliteHpMultiplier : 1f;
            float scaled = Mathf.Round(6600f * EconomyProgressionConfig.GetEnemyHpScale() * eliteMult);
            Boss.MaxHealth = scaled;
            Boss.Health = scaled;
        }
        // Preserve the earned amount and contract events. Only the wallet
        // popup and the receipt show what actually fit below the cap.
        private static int? AwardCash(int baseSoloAmount, string ru, string en, string zh = null)
        {
            var gsm = GameStateManager.Instance;
            if (!gsm) return null;
            float coopScale = EconomyProgressionConfig.GetCashFlowScale();
            float pactMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().RewardMultiplier : 1f;
            int scaled = Mathf.RoundToInt(baseSoloAmount * coopScale * pactMult);
            int amount = gsm.ComputeActivePayout(scaled, false);
            int credited = gsm.ReportCredit(amount);
            return gsm.PayReport(amount, LocalizationDB.T(ru, en, zh)) ? credited : null;
        }
        private static void Reward() => AwardCash(2450, "Контур защиты восстановлен", "Security circuit restored", "安全回路已恢复");
        private static void Banner(string ru, string en, string zh = null)
        {
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.RequestBanner(LocalizationDB.T(ru, en, zh), 5f);
        }
        [Serializable] private sealed class Save { public int FlowVersion, AuditMask, EvidenceChoice; public bool Briefed, LeaksSealed, IdentityVerified, Finished; public int FrogsDelivered, KeyMask, LaserMask, Verdict; public NDAWardenBoss.Snapshot Boss; }
        public string CaptureProgressJson() => JsonUtility.ToJson(new Save { FlowVersion = 2, AuditMask = AuditMask, EvidenceChoice = LeaksSealed ? 2 : 0, Briefed = Briefed, LeaksSealed = LeaksSealed, IdentityVerified = IdentityVerified, Finished = Finished,
            FrogsDelivered = FrogsDelivered, KeyMask = KeyMask, LaserMask = LaserMask, Verdict = Verdict, Boss = Boss ? Boss.CaptureState() : null });
        public void RestoreProgressJson(string json)
        {
            if (!this || string.IsNullOrWhiteSpace(json)) return;
            var data = JsonUtility.FromJson<Save>(json);
            if (data == null) return;
            _kitsIssued = 0;
            _recheck = ArchiveDesk.Question.None;
            Briefed = data.Briefed; LeaksSealed = data.LeaksSealed; IdentityVerified = data.IdentityVerified;
            FrogsDelivered = Mathf.Clamp(data.FrogsDelivered, 0, 3); KeyMask = data.KeyMask & 3; LaserMask = data.LaserMask & 7;
            Verdict = data.Verdict is 1 or 2 ? data.Verdict : 0;
            Finished = data.Finished && Verdict != 0;
            AuditMask = data.FlowVersion >= 2 ? data.AuditMask & 7 : LeaksSealed ? 7 : (1 << FrogsDelivered) - 1;
            // Legacy clearance was persisted separately from the receipts.
            // A confirmed step implies its inputs, never the reverse. Rebuild
            // only those inputs; replaying collection here would pay twice.
            if (data.Boss != null && data.Boss.Defeated)
            {
                IdentityVerified = true;
                LeaksSealed = true;
                LaserMask = 7;
            }
            if (IdentityVerified) KeyMask = 3;
            if (LeaksSealed) { AuditMask = 7; EvidenceChoice = 2; }
            else EvidenceChoice = 0;
            if (Boss) Boss.RestoreState(data.Boss);
            if (Arena) Arena.RestoreAfterLoad();
            if (ExitPresentation) ExitPresentation.ResetAfterLoad();
            RefreshStations();
            // The save system consumes the pending flag before restoring the floor.
            if (AuditFile.Enabled && TryGetComponent<SecurityDirectory>(out var signs))
                signs.RestoreCasePose();
        }

        private void RefreshStations()
        {
            foreach (var station in FindObjectsByType<Floor4Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (station && station.gameObject.scene == gameObject.scene && (station.isActiveAndEnabled || station.Kind == Floor4StationKind.BiometricKey))
                    station.RefreshConsumedState();
            }
        }
    }

    // Both emitters live on the encounter, not on the camera that disappears on impact.
    internal sealed class WardenDroneBreakup : MonoBehaviour
    {
        private const int Samples = 24;
        private const float FallSeconds = .58f;
        private ParticleSystem _smoke, _sparks;
        private int _activeTraces;

        internal static void Play(NDAWardenDrone drone)
        {
            var boss = drone.Owner;
            if (!boss.TryGetComponent(out WardenDroneBreakup effect))
                effect = boss.gameObject.AddComponent<WardenDroneBreakup>();
            effect.StartCoroutine(effect.SpinDown(drone.transform.position, drone.Index));
        }

        internal static void ClearFor(NDAWardenBoss boss)
        {
            if (boss && boss.TryGetComponent(out WardenDroneBreakup effect)) effect.ClearTraces();
        }

        private void Awake()
        {
            _smoke = CreatePlume(false);
            _sparks = CreatePlume(true);
        }

        private void OnDisable() => ClearTraces();

        private void ClearTraces()
        {
            StopAllCoroutines();
            _activeTraces = 0;
            if (_smoke) _smoke.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_sparks) _sparks.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private ParticleSystem CreatePlume(bool sparks)
        {
            var child = new GameObject(sparks ? "Rotor sparks" : "Rotor exhaust");
            child.transform.SetParent(transform, false);
            var plume = child.AddComponent<ParticleSystem>();
            plume.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = plume.main;
            main.playOnAwake = false;
            main.loop = true;
            main.maxParticles = Samples * 4;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            main.gravityModifier = sparks ? .75f : 0f;
            main.startSize = sparks ? new ParticleSystem.MinMaxCurve(.07f, .11f)
                                    : new ParticleSystem.MinMaxCurve(.34f, .47f);
            main.startLifetime = sparks ? new ParticleSystem.MinMaxCurve(.28f, .54f)
                                        : new ParticleSystem.MinMaxCurve(.8f, 1.05f);
            var emission = plume.emission;
            emission.enabled = false;
            var shape = plume.shape;
            shape.enabled = false;
            var color = plume.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            var hot = sparks ? new Color(1f, .86f, .47f) : new Color(.41f, .37f, .35f);
            var cold = sparks ? new Color(1f, .20f, .035f) : new Color(.52f, .58f, .64f);
            fade.SetKeys(new[] { new GradientColorKey(hot, 0), new GradientColorKey(cold, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(.84f, .35f), new GradientAlphaKey(0, 1) });
            color.color = fade;
            var size = plume.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, sparks ? .18f : 1.7f));
            var renderer = plume.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = BossOrdnance.Profile(sparks ? 1 : 0);
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (sparks)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = .06f;
                renderer.lengthScale = 2.2f;
            }
            return plume;
        }

        private System.Collections.IEnumerator SpinDown(Vector3 origin, int index)
        {
            if (_activeTraces++ == 0)
            {
                _smoke.Play(false);
                _sparks.Play(false);
            }
            float start = Time.time;
            float spin = (index & 1) == 0 ? 1f : -1f;
            for (int i = 0; i < Samples; i++)
            {
                float t = i / (Samples - 1f);
                while (Time.time - start < FallSeconds * t) yield return null;
                // Trace the falling rotor tip. Smoke lingers on the coil;
                // hot fragments peel off tangentially and drop under gravity.
                float angle = index * 1.4f + spin * t * Mathf.PI * 3.5f;
                var radial = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                var tangent = spin * new Vector3(-radial.z, 0f, radial.x);
                var tip = origin + radial * Mathf.Lerp(.53f, .23f, t) + Vector3.down * (1.55f * t * t);
                var puff = new ParticleSystem.EmitParams { position = tip, velocity = Vector3.up * .39f + radial * .13f };
                _smoke.Emit(puff, 1);
                puff.velocity = tangent * Mathf.Lerp(3.9f, 1.4f, t) + radial * .72f + Vector3.up * (.65f - t);
                _sparks.Emit(puff, 1);
            }
            if (--_activeTraces == 0)
            {
                _smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                _sparks.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }

    // The cameras already have separate optical glass and tally lenses. Drive the
    // lenses only; never recolour the cladding or duplicate the shared CAD materials.
    internal sealed class Floor4SecurityPanel
    {
        private readonly List<(MeshRenderer renderer, int slot, float brightness)> _cameras = new();
        private readonly List<(MeshRenderer renderer, int slot, int index)> _readers = new();
        private readonly List<(HowToVibeCoder.Floor2.DepartmentArenaGate gate, MeshRenderer lamp)> _gates = new();
        private MaterialPropertyBlock _ink;
        private int _baseColor, _baseColorFactor, _emissionColor, _emissiveFactor;
        private float _clock, _nextTick, _lineTestUntil;
        private bool _wasTesting;
        internal bool Testing => _wasTesting;

        internal void Bind(Floor4Director director)
        {
            _ink = new MaterialPropertyBlock();
            _baseColor = Shader.PropertyToID("_BaseColor");
            _baseColorFactor = Shader.PropertyToID("baseColorFactor");
            _emissionColor = Shader.PropertyToID("_EmissionColor");
            _emissiveFactor = Shader.PropertyToID("emissiveFactor");
            foreach (var root in director.gameObject.scene.GetRootGameObjects())
            {
                if (root.name == "Floor4_Props") BindLaserReaders(root.transform);
                if (root.name != "Floor4_Architecture") continue;
                var phone = root.transform.Find("SecurityWorkZones/CheckpointDeskPhone");
                if (phone && phone.GetComponent<BoxCollider>() && !phone.GetComponent<Floor4Station>())
                    phone.gameObject.AddComponent<Floor4Station>().Kind = Floor4StationKind.DutyPhone;

                foreach (Transform prop in root.transform)
                {
                    if (prop.name != "f4_security_camera") continue;
                    foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
                    {
                        int slot = Array.FindIndex(renderer.sharedMaterials,
                            m => m && m.name.StartsWith("Security interlock", StringComparison.Ordinal));
                        if (slot >= 0) _cameras.Add((renderer, slot, -1f));
                    }
                }
            }

            if (!director.Arena || director.Arena.Gates == null) return;
            foreach (var gate in director.Arena.Gates)
            {
                if (!gate || !gate.Leaf) continue;
                var band = gate.Leaf.Find("SafetyBand");
                var motor = gate.transform.Find("MotorHousing");
                if (!band || !motor || !band.TryGetComponent(out MeshFilter mesh) || !mesh.sharedMesh ||
                    !band.TryGetComponent(out MeshRenderer finish) || !finish.sharedMaterial) continue;
                // A flush lens on both faces of the fixed motor cover, not on the
                // moving leaf: an open gate's signal stays in view above the passage.
                var lens = new GameObject("GateStatusLens");
                lens.transform.SetParent(motor, false);
                lens.transform.localScale = new Vector3(.21f, .29f, 1.018f);
                lens.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
                var lamp = lens.AddComponent<MeshRenderer>();
                lamp.sharedMaterial = finish.sharedMaterial;
                lamp.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _gates.Add((gate, lamp));
            }
        }

        private void BindLaserReaders(Transform props)
        {
            foreach (var station in props.GetComponentsInChildren<Floor4Station>())
            {
                if (station.Kind != Floor4StationKind.LaserNode || station.Index < 0 || station.Index > 2) continue;
                foreach (Transform prop in props)
                {
                    // The station trigger is 30 cm in front of its reader. Ignore
                    // the biometric key pickups that use the exact same CAD model.
                    if (prop.name != "f4_biometric_reader" || (prop.position - station.transform.position).sqrMagnitude > .16f) continue;
                    foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
                    {
                        int slot = Array.FindIndex(renderer.sharedMaterials,
                            m => m && m.name.StartsWith("Cryogenic status", StringComparison.Ordinal));
                        if (slot >= 0) _readers.Add((renderer, slot, station.Index));
                    }
                    break;
                }
            }
        }

        internal void CheckCameraLine()
        {
            _lineTestUntil = _clock + 4f;
        }

        internal void Tick(float dt, int laserMask)
        {
            _clock += dt;
            bool testing = _clock < _lineTestUntil;
            var tally = testing ? new Color(.05f, .95f, .50f) : new Color(1f, .045f, .025f);
            for (int i = 0; i < _cameras.Count; i++)
            {
                var (renderer, slot, lastBrightness) = _cameras[i];
                if (!renderer) continue;
                float phase = Mathf.Repeat(_clock + i * .29f, testing ? .85f : 2.8f);
                float brightness = Mathf.SmoothStep(1f, .10f, Mathf.Abs(phase - .16f) / .16f);
                if (_wasTesting == testing && brightness == lastBrightness) continue;
                SetLamp(renderer, slot, tally * brightness);
                _cameras[i] = (renderer, slot, brightness);
            }
            _wasTesting = testing;
            if (_clock < _nextTick) return;
            _nextTick = _clock + .15f;
            foreach (var (gate, lamp) in _gates)
            {
                if (!gate || !lamp) continue;
                Color signal = gate.IsOpen ? new Color(.03f, .83f, .45f) :
                    gate.IsClosed ? new Color(.95f, .05f, .03f) : new Color(1f, .55f, .04f);
                SetLamp(lamp, 0, signal);
            }
            foreach (var (reader, slot, index) in _readers)
            {
                if (!reader) continue;
                bool isolated = (laserMask & (1 << index)) != 0;
                SetLamp(reader, slot, isolated ? new Color(.07f, .74f, .60f) : new Color(1f, .28f, .05f));
            }
        }

        private void SetLamp(MeshRenderer renderer, int slot, Color color)
        {
            color.a = 1f;
            renderer.GetPropertyBlock(_ink, slot);
            _ink.SetColor(_baseColor, color);
            _ink.SetColor(_baseColorFactor, color);
            _ink.SetColor(_emissionColor, color);
            _ink.SetColor(_emissiveFactor, color);
            renderer.SetPropertyBlock(_ink, slot);
        }
    }
}
