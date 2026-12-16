using System;
using System.Collections.Generic;
using System.Linq;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public sealed class Floor2Director : MonoBehaviour, ICampaignHudSource
    {
        public static Floor2Director Instance { get; private set; }
        public Transform EntryAnchor;
        public HRDirectorBoss Boss;
        public HowToVibeCoder.Floor2.DepartmentArenaLock Arena;
        public bool Briefed, Finished;
        public int CompletedNodes, EmployeeRecords, FrogsDelivered, Verdict;
        public bool InterviewVerified, CatRecruited;
        public float Elapsed;
        public event Action OnCompleted;
        private float _frogSpawnTimer;
        private int _frogSpawnIndex;
        private readonly List<BugFrogNPC> _frogs = new();
        internal IReadOnlyList<BugFrogNPC> OfficeFrogs => _frogs;
        private static readonly Vector3[] FrogNests =
        {
            new Vector3(-10f, 0f, 9f), new Vector3(-15f, 0f, -1f), new Vector3(11f, 0f, -4f)
        };
        internal bool HasAgendaBoard { get; set; }
        internal Floor2InteractableStation DeedPrinter { get; set; }
        internal bool DeedRequested { get; private set; }
        internal void DeedCollected() => DeedRequested = false;
        // A local, reversible bookmark, never a fourth condition for the lift.
        // Timed signatures interrupt the trip without erasing the bookmark.
        private bool GuideToPrinter => UI.GameUIManager.WalkEnabled && DeedPrinter && DeedPrinter.isActiveAndEnabled &&
            DeedPrinter.DetailCollider && DeedPrinter.DetailCollider.enabled && FactoryShare.CanPrint(this, GameStateManager.Instance);
        internal bool DeedOffered => RetroNotes.Available(this) && GuideToPrinter && SignatureSeconds == 0;

        // Signing frees up Tab, not the agenda. A missing deed must never
        // intercept a verdict, reopen the magnets or block the lift button.
        // A failed ride can restore the signed floor with Finished already set.
        // CanPrint checks the actual floor and excludes loading and travel.
        internal bool ExitDeedOffered => Verdict != 0 && Boss && Boss.Defeated && !BossActive &&
            !(Arena && Arena.IsClosing) && !VibeCodePromptSystem.IsModalOpen && RetroNotes.Local(this) && GuideToPrinter;
        internal bool ReturningForDeed => DeedRequested && ExitDeedOffered;

        internal void ToggleExitDeed()
        {
            if (ExitDeedOffered) DeedRequested = !DeedRequested;
        }

        internal void ToggleDeed()
        {
            if (DeedOffered && RetroNotes.Reading(GameStateManager.Instance)) DeedRequested = !DeedRequested;
        }

        internal RetroPlan Agenda { get; private set; }
        internal int SignatureSeconds => ReadyForDirector ? 0 : PendingContact().seconds;
        internal bool NeedsAgenda => ReadyForDirector && RetroNotes.Local(this) && !Agenda.Filed;
        private float _magnetReady;
        private string _magnetConflict;
        internal bool BoardSettled => Time.time >= _magnetReady;

        // Only a new ride can change the notes, before the arrival autosave.
        // The life of a saved board never depends on preferences or a re-roll.
        internal void OnOfficeArrival(GameStateManager game)
        {
            if (!game || CompletedNodes != 0 || Agenda.Count != 0 || Agenda.Transcript ||
                !RetroNotes.CanReadMinutes(this) || !TicketSeventeen.Enabled ||
                TicketSeventeen.Step(game) != TicketSeventeen.Leg.Paid) return;
            Agenda = new RetroPlan(Agenda.Edition + 3);
        }

        private void ClearMagnetConflict()
        {
            if (string.IsNullOrEmpty(_magnetConflict)) return;
            // The language can change between placement and removal. Only
            // dismiss the actual line we issued, never the next speaker.
            UI.GameUIManager.Instance?.DismissBannerIfCurrent(_magnetConflict);
            _magnetConflict = null;
        }

        internal bool MoveMagnet(int topic)
        {
            var game = GameStateManager.Instance;
            var player = PlayerFPSController.Instance;
            if (!game || game.CurrentFloor != 2 || game.CurrentScreen != GameScreen.Playing ||
                !player || player.IsDowned || player.CarriedPartner || !BoardSettled ||
                !NeedsAgenda || !RetroNotes.Available(this) || RetroNotes.Reading(game)) return false;
            var next = Agenda.Toggle(topic);
            if (next.Code == Agenda.Code) return false;
            _magnetReady = Time.time + .25f;
            // Publish the final arrangement before any cash/notification callbacks.
            Agenda = next;
            ClearMagnetConflict();
            if (AudioListener.volume > 0f)
                StudioAudioSystem.Instance?.PlaySfx("ui_click", .75f, next.Slot(topic) < 0 ? .8f : 1f + .11f * next.Count);
            if (next.Filed)
            {
                game.PayReport(ScaleFloor2Payout(300), RetroNotes.Reward);
                game.QueueBanner(next.Transcript ? RetroNotes.Correction(next) : RetroNotes.Signed, 4.5f);
            }
            else if (next.Count == 3)
            {
                _magnetConflict = RetroNotes.Diagnosis(next);
                game.RequestBanner(_magnetConflict, 3f);
            }
            return true;
        }

        public bool ReadyForDirector => (CompletedNodes & 7) == 7;
        public Vector3 EntryPosition => EntryAnchor ? EntryAnchor.position + Vector3.up * .05f : new Vector3(0f, .05f, 20f);
        public string ObjectiveText => Objective;
        public bool BossActive => Boss && Boss.Active;
        public string BossTitleOverride;
        public string BossTitle => !string.IsNullOrEmpty(BossTitleOverride) ? BossTitleOverride : LocalizationDB.T("МАКС СПРИНТ-МАСТЕР", "MAX, THE SPRINT MASTER");
        public float BossHp => Boss ? Boss.Health : 0f;
        public float BossMaxHp => Boss ? Boss.MaxHealth : 1f;
        public float BossShield
        {
            get
            {
                if (!Boss || Boss.MonitorHealth == null) return 0f;
                double shield = 0;
                foreach (float health in Boss.MonitorHealth) shield += health;
                return (float)shield;
            }
        }
        public float BossMaxShield => HRDirectorBoss.MonitorMaxHealth * 3f;
        private (int monitors, string language) _bossTextKey;
        private string _bossHint, _bossPhaseText;
        public string BossPhaseText => GetBossText(phase: true);
        public string BossHint => GetBossText(phase: false);
        private string GetBossText(bool phase)
        {
            if (!Boss || Boss.MonitorHealth == null) return string.Empty;
            int remaining = 0;
            foreach (float health in Boss.MonitorHealth)
                if (health > 0f) remaining++;
            var key = (remaining, LocalizationDB.CurrentLanguage);
            if (_bossHint == null || _bossTextKey != key)
            {
                _bossTextKey = key;
                _bossHint = Boss.Hint;
                _bossPhaseText = LocalizationDB.FormatT("ФАЗА {0}", "PHASE {0}", Boss.Phase);
            }
            return phase ? _bossPhaseText : _bossHint;
        }
        // Keep only scene references. Opportunities and their clocks are owned (and saved) by the employees.
        private Floor2Employee[] _staff = Array.Empty<Floor2Employee>();
        internal bool InterviewInReach(Transform pivot)
        {
            // The arena has another ring light. A wall (including glass) or
            // distance can prevent its auto-aim from reaching the cubicle.
            foreach (var actor in _staff)
            {
                if (!actor || !actor.isActiveAndEnabled || actor.Role != Floor2EmployeeRole.CameraOffRemote ||
                    actor.Subdued || actor.Resolved || actor.Ego <= 0f) continue;
                var offset = actor.transform.position - pivot.position;
                var aim = offset + Vector3.up * 1.3f;
                if (offset.sqrMagnitude < 256f && Floor2InteractableStation.InFlashCone(
                        offset + Vector3.up, aim.sqrMagnitude > .01f ? aim.normalized : pivot.forward) &&
                    actor.CanSeeLamp(pivot)) return true;
            }
            return false;
        }
        private AlisaBriefingPose _alisa;
        private Transform _reception;

        // The aisle wraps around the rounded end of the counter. Here the visitor can
        // speak to Alice without a solid panel separating them from the coach.
        internal bool IsReceptionVisitor(PlayerFPSController visitor)
        {
            if (!_reception) return false;
            Vector3 offset = visitor.transform.position - _reception.position;
            offset.y = 0f;
            return Vector3.Dot(offset, _reception.forward) <= 0f &&
                   offset.sqrMagnitude <= visitor.InteractDistance * visitor.InteractDistance;
        }
        private (Floor2EmployeeRole? role, int seconds, int stop) PendingContact()
        {
            Floor2Employee target = null;
            foreach (var actor in _staff)
            {
                if (!actor || !actor.isActiveAndEnabled || actor.Resolved || (!actor.Subdued && !actor.CanSign)) continue;
                if (actor.Role == Floor2EmployeeRole.CatTeamLead) continue;
                if (actor.Role == Floor2EmployeeRole.CameraOffRemote
                    ? InterviewVerified || (CompletedNodes & 4) != 0
                    : (EmployeeRecords & (1 << (int)actor.Role)) != 0 || (CompletedNodes & 2) != 0) continue;

                // A short signature window takes priority over an employee who can wait.
                if (!target || actor.CanSign && (!target.CanSign || actor.SigningSeconds < target.SigningSeconds))
                    target = actor;
            }
            return target ? (target.Role, target.SigningSeconds, target.NearbyOfficeStop) : (null, 0, -1);
        }

        private (bool finished, bool defeated, bool briefed, int verdict, int nodes, int records, int frogs,
            bool interview, int pocket, (Floor2EmployeeRole? role, int seconds, int stop) contact, string language, int agenda, bool deed) _objectiveKey;
        private string _objectiveCache;
        public string Objective
        {
            get
            {
                if (BossActive) return BossHint;
                if ((Finished || Boss && Boss.Defeated) && GameSaveSystem.HostOwnsCheckpoint)
                    return MeetingMinutes.HostHint;
                var gsm = GameStateManager.Instance;
                int pocket = gsm ? gsm.PocketFrogCount : 0;
                var key = (Finished, Boss && Boss.Defeated, Briefed, Verdict, CompletedNodes, EmployeeRecords,
                    FrogsDelivered, InterviewVerified, pocket, PendingContact(), LocalizationDB.CurrentLanguage,
                    ReadyForDirector && RetroNotes.Local(this) ? Agenda.Code : 0, DeedRequested && (DeedOffered || ExitDeedOffered));
                if (_objectiveCache == null || _objectiveKey != key)
                {
                    _objectiveKey = key;
                    _objectiveCache = BuildObjective(out _destination);
                }
                return _objectiveCache;
            }
        }

        private static string ContactName(Floor2EmployeeRole role, int stop) => role switch
        {
            Floor2EmployeeRole.OfficeManager when stop == 1 => LocalizationDB.T(
                "Коуч в зелёном у матча-бара", "Coach in green at the matcha bar", "抹茶吧旁穿绿衣的教练"),
            Floor2EmployeeRole.OfficeManager when stop == 0 => LocalizationDB.T(
                "Коуч в зелёном за стойкой Алисы", "Coach in green behind Alice’s desk", "爱丽丝柜台后穿绿衣的教练"),
            Floor2EmployeeRole.OfficeManager => LocalizationDB.T(
                "Коуч в зелёном", "Coach in green", "穿绿衣的教练"),
            Floor2EmployeeRole.FoosballChampion when stop == 1 => LocalizationDB.T(
                "Чемпион у стойки на кухне", "Champion by the kitchen counter", "厨房吧台旁的冠军"),
            Floor2EmployeeRole.FoosballChampion => LocalizationDB.T(
                "Чемпион питчей", "Pitch champion", "路演冠军"),
            Floor2EmployeeRole.PajamaSenior => LocalizationDB.T(
                "Лид дизайн-системы", "Design system lead", "设计系统主管"),
            _ => LocalizationDB.T("Удалёнщик без камеры", "Camera-off remote worker", "没开摄像头的远程员工")
        };

        private static string ContactObjective(Floor2EmployeeRole role, int seconds, int stop)
        {
            string person = ContactName(role, stop);
            return person + "\n" + (seconds > 0
                ? string.Format(LocalizationDB.T("[E] Взять подпись за {0} с", "[E] Get signature within {0}s", "[E] 请对方签字，剩余 {0} 秒"), seconds)
                : LocalizationDB.T("[E] Оформить сотрудника", "[E] Process employee", "[E] 办理手续"));
        }

        internal Floor2Employee CurrentContact
        {
            get
            {
                if (_destination == IntakeDirectory.Stop.Sign && _objectiveKey.contact.role.HasValue)
                    foreach (var actor in _staff)
                        if (actor && actor.Role == _objectiveKey.contact.role.Value && actor.CanInteract()) return actor;
                return null;
            }
        }

        private IntakeDirectory.Stop _destination;
        internal IntakeDirectory.Stop Wayfinding
        {
            get
            {
                if (BossActive || (Finished || Boss && Boss.Defeated) && !ReturningForDeed) return IntakeDirectory.Stop.None;
                _ = Objective;
                return _destination;
            }
        }

        private string BuildObjective(out IntakeDirectory.Stop destination)
        {
            destination = IntakeDirectory.Stop.None;
            if (_objectiveKey.deed)
            {
                destination = IntakeDirectory.Stop.Printer;
                return LocalizationDB.T("В архиве на принтере спит жабыч.\nЗабери из-под него выписку [E].",
                    "Archive. Take the deed [E] from\nunder the frog on the printer.", "档案室。到打印机前按 [E]\n从漏洞蛙身下取出股权证明。");
            }
            if (Finished) return LocalizationDB.T("Этаж пройден. Лифт готов.", "Floor complete. The lift is ready.", "本层已完成。电梯已就绪。");
            if (Boss && Boss.Defeated) return Verdict == 0
                ? MeetingMinutes.Objective
                : Verdict == 1
                    ? LocalizationDB.T("Созвоны отменены. Вызови лифт [E].", "Calls cancelled. Call the lift [E].", "会议已取消。呼叫电梯 [E]。")
                    : MeetingMinutes.ReplayEnabled
                        ? LocalizationDB.T("Запись у совета. Вызови лифт [E]. На 3-м жабыч поможет с курсом.",
                            "Recording sent. Call the lift [E]. Your frog can save a rate on Floor 3.",
                            "已提交录音。呼叫电梯 [E]。漏洞蛙能在三楼帮你记下汇率。")
                        : LocalizationDB.T("Запись у совета. Вызови лифт [E].", "Recording sent. Call the lift [E].", "录音已发送。呼叫电梯 [E]。");
            if (ReadyForDirector)
            {
                destination = IntakeDirectory.Stop.Retro;
                if (_objectiveKey.agenda != 0) return RetroNotes.Objective(Agenda);
                return LocalizationDB.T(
                    "Иди в конец коридора к питч-арене.\nЗапусти ретро на стойке [E].",
                    "Pitch arena, end of the hall.\nStart the retro at the desk [E].",
                    "去走廊尽头的路演区。\n在柜台启动复盘会 [E]。");
            }

            var contact = _objectiveKey.contact;
            if (contact.role.HasValue)
            {
                destination = IntakeDirectory.Stop.Sign;
                return ContactObjective(contact.role.Value, contact.seconds, contact.stop);
            }

            // Finish a multi-step interaction where the player is, even if they skipped Alice.
            if (InterviewVerified && (CompletedNodes & 4) == 0)
            {
                destination = IntakeDirectory.Stop.Interview;
                return LocalizationDB.T(
                    "Подтверди собеседование [E].\nТерминал слева у входа в кабинку.",
                    "Confirm the interview [E] at the terminal\non the left as you enter the booth.",
                    "在面试间入口左侧的终端上\n确认面试 [E]。");
            }
            if (RecordCount == 3 && (CompletedNodes & 2) == 0)
            {
                destination = IntakeDirectory.Stop.Archive;
                return LocalizationDB.T(
                    "Дела: 3/3. Отнеси их в архив.\nСдай у архивных шкафов [E].",
                    "Records: 3/3. Go to the archive.\nFile at the cabinets [E].",
                    "档案：3/3。前往档案室。\n在档案柜前提交 [E]。");
            }

            if ((CompletedNodes & 1) == 0)
            {
                int pocket = _objectiveKey.pocket;
                bool enough = pocket >= 3 - FrogsDelivered;
                destination = enough ? IntakeDirectory.Stop.Tray : !Briefed ? IntakeDirectory.Stop.Reception
                    : IntakeDirectory.Stop.Frog;
                if (!Briefed && CompletedNodes == 0 && EmployeeRecords == 0 && FrogsDelivered == 0 && pocket == 0)
                    return LocalizationDB.T(
                        "Направо к Алисе [E].\nИди шагом с сачком [1].",
                        "Turn right for Alice [E].\nWalk with the net out [1].",
                        "右转找爱丽丝 [E]。\n拿出捕虫网 [1]，别跑。");

                string progress = string.Format(LocalizationDB.T(
                    "Жабычи: сдано {0}/3, в кармане {1}",
                    "Bug-frogs: {0}/3 turned in, {1} in pocket",
                    "漏洞蛙：已交 {0}/3，口袋中 {1} 只"), FrogsDelivered, pocket);
                string next;
                if (enough)
                    next = Briefed
                        ? LocalizationDB.T("Сдай в лоток у Алисы [E].", "Use the tray at Alice’s desk [E].", "交到爱丽丝柜台的托盘里 [E]。")
                        : LocalizationDB.T("Лоток у Алисы справа от лифта [E].", "Alice’s tray, right of the lift [E].", "去电梯右侧爱丽丝柜台的托盘提交 [E]。");
                else
                    next = Briefed
                        ? LocalizationDB.T("Лови жабычей [E]. Сдать можно по одному.", "Catch frogs [E]. Hand in one at a time.", "按 [E] 抓蛙，可以逐只交。")
                        : LocalizationDB.T("Спроси Алису справа от лифта [E].", "Ask Alice, right of the lift [E].", "询问电梯右侧的爱丽丝 [E]。");
                return progress + "\n" + next;
            }

            if ((CompletedNodes & 2) == 0)
            {
                string progress = string.Format(LocalizationDB.T("Дела: {0}/3. ", "Records: {0}/3. ", "档案：{0}/3。"), RecordCount);
                if ((EmployeeRecords & 1) == 0)
                {
                    destination = IntakeDirectory.Stop.Kitchen;
                    return progress + LocalizationDB.T(
                        "Коуч в зелёном.\nПопробуй микроволновку на кухне [E].",
                        "Coach in green.\nTry the kitchen microwave [E].",
                        "找穿绿衣的教练。\n先去厨房试试微波炉 [E]。");
                }
                bool match = (EmployeeRecords & 2) == 0;
                destination = match ? IntakeDirectory.Stop.Match : IntakeDirectory.Stop.Blanket;
                if (match) return progress + LocalizationDB.T(
                    "Чемпион питчей.\nСыграй в настольный футбол в лаунже [E].",
                    "Pitch champion.\nPlay foosball in the lounge [E].",
                    "找路演冠军。\n去休息区玩桌上足球 [E]。");
                return progress + LocalizationDB.T(
                    "Лид дизайн-системы.\nПредложи ему плед в лаунже [E].",
                    "Design system lead.\nOffer a blanket in the lounge [E].",
                    "找设计系统主管。\n在休息区给他盖上毯子 [E]。");
            }
            destination = IntakeDirectory.Stop.Light;
            return LocalizationDB.T(
                "Иди в зону собеседований.\nВключи кольцевую лампу у стола [E].",
                "Go to the interview booth.\nFlash the ring light by the desk [E].",
                "去面试间。\n开启桌旁的环形闪光灯 [E]。");
        }
        public int RecordCount => ((EmployeeRecords & 1) != 0 ? 1 : 0) + ((EmployeeRecords & 2) != 0 ? 1 : 0) + ((EmployeeRecords & 4) != 0 ? 1 : 0);

        private void Awake()
        {
            Instance = this;
            CampaignHud.Source = this;
            // Independent of the office RNG. Loading a checkpoint replaces this edition.
            Agenda = new RetroPlan(Guid.NewGuid().ToByteArray()[0] % 3);
        }
        private void OnDestroy() { if (Instance == this) Instance = null; if (ReferenceEquals(CampaignHud.Source, this)) CampaignHud.Source = null; }
        private void Start()
        {
            _staff = FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None);
            ConfigureScene();
            Floor2InteractableStation.BindOfficeDetails(gameObject.scene);
            if (Application.isPlaying && _staff.Length != 0) StartCoroutine(ReleasePatterns());
        }

        // All workers, including the two pitch LODs, fit their private
        // meshes in Start. Wait for the last fitting, then allow Unity to
        // release only unreferenced source data, once on entry to HR.
        private System.Collections.IEnumerator ReleasePatterns()
        {
            yield return null;
            if (Instance == this && gameObject.scene.isLoaded)
                yield return Resources.UnloadUnusedAssets();
        }

        public void ConfigureScene()
        {
            if (!EntryAnchor) EntryAnchor = GameObject.Find("F2_Entry")?.transform;
            _reception = EntryAnchor && EntryAnchor.parent ? EntryAnchor.parent.Find("F2_Intake") : null;
            IntakeDirectory.Install(this);
            _alisa = AlisaBriefingPose.Install(this);
            if (!Boss) Boss = FindFirstObjectByType<HRDirectorBoss>();
            // VibeCodePromptSystem popup removed per owner feedback; Q returns to weapon quick-toggle.
            var gsm = GameStateManager.Instance;
            if (!gsm) return;
            gsm.CurrentFloor = 2;
            gsm.HasStartedShift = true;
            // Every required verb has an unlimited, reachable source. Existing paid upgrades stay intact.
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.BareHands) | (1 << (int)WeaponType.Belt) | (1 << (int)WeaponType.CaptureNet);
            if (gsm.CurrentScreen == GameScreen.MainMenu) gsm.SetScreen(GameScreen.Playing);
        }
        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.Playing || Finished ||
                GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive) return;
            float dt = Time.deltaTime;
            Elapsed += dt;
            _frogSpawnTimer -= dt;
            if (_frogSpawnTimer <= 0f) TrySpawnFrog();
            KeepAislesClear();
        }

        // The large pickup sphere makes aiming forgiving. Two such volumes
        // can span the whole interview doorway. Ignore only the local walking
        // capsule, not the gaze ray, hop queries, scene or other actors.
        private void KeepAislesClear()
        {
            var player = PlayerFPSController.Instance;
            if (!player || player.gameObject.scene != gameObject.scene ||
                !player.TryGetComponent(out CharacterController feet) || !feet.enabled) return;
            bool stepOver = RetroNotes.Local(this);
            foreach (var frog in _frogs)
            {
                if (!frog || !frog.isActiveAndEnabled || !frog.TryGetComponent(out SphereCollider body) || !body.enabled)
                    continue;
                // A saved pose temporarily disables and re-enables the controller.
                if (Physics.GetIgnoreCollision(feet, body) != stepOver)
                    Physics.IgnoreCollision(feet, body, stepOver);
            }
        }

        // OverlapCapsule does not consult the pair filter. A hopping toy
        // overhead is not a low ceiling when standing up or loading a pose.
        internal static bool WalkableFrog(Collider hit) =>
            hit is SphereCollider && Instance && RetroNotes.Local(Instance) &&
            hit.TryGetComponent(out BugFrogNPC frog) && Instance._frogs.Contains(frog);

        private void TrySpawnFrog()
        {
            for (int i = _frogs.Count - 1; i >= 0; i--)
                if (!_frogs[i]) _frogs.RemoveAt(i);
            if (_frogs.Count >= EconomyProgressionConfig.GetMaxConcurrentFrogs()) return;

            var tier = _frogSpawnIndex == 2 ? BugFrogTier.Crash4Dollar : BugFrogTier.Syntax2Dollar;
            var frog = new GameObject("F2_JabaFrog").AddComponent<BugFrogNPC>();
            frog.Initialize(tier, FrogNests[_frogSpawnIndex]);
            _frogs.Add(frog);
            _frogSpawnIndex = (_frogSpawnIndex + 1) % FrogNests.Length;
            _frogSpawnTimer = 4f;
        }
        public void Briefing()
        {
            Briefed = true;
            if (_alisa) _alisa.IndicateTray();
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            gsm.BaitStock = Mathf.Max(2, gsm.BaitStock);
            FactoryShare.AskAlice(this, gsm);
        }
        public bool SubmitFrogs()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return false;
            bool cleared = (CompletedNodes & 1) != 0;
            if (gsm.PocketFrogCount <= 0)
            {
                if (cleared) Banner("Онбординг уже закрыт. Пойманных жабычей можно сдать здесь.", "Onboarding is complete. You can still turn in bug-frogs here.", "入职已完成。仍可在此提交漏洞蛙。");
                else Banner("Лови жабычей [E] и приноси в лоток. Можно по одному.", "Catch bug-frogs [E] and bring them to the tray, even one at a time.", "捕捉漏洞蛙 [E] 并交到托盘里。可以分次提交。");
                return false;
            }

            // Accept the onboarding quota first, leaving extras for the next hand-in.
            // A department completion bonus is a separate transaction, not a frog multiplier.
            int needed = Mathf.Max(0, 3 - FrogsDelivered);
            int take = cleared ? gsm.PocketFrogCount : Mathf.Min(needed, gsm.PocketFrogCount);
            int rare = Mathf.Min(take, gsm.PocketRareFrogs);
            gsm.PocketRareFrogs -= rare;
            gsm.PocketFrogCount -= take;
            int payout = take * EconomyProgressionConfig.FrogUnitValue;
            string reason = rare == take
                ? LocalizationDB.T("Редкий жабыч", "Rare bug-frog", "稀有漏洞蛙")
                : LocalizationDB.T("Сдача жабычей", "Bug-frogs turned in", "提交漏洞蛙");
            if (!cleared)
            {
                FrogsDelivered += take;
                if (FrogsDelivered >= 3) return CompleteNode(0, payout, reason);
            }
            // A second E at the tray replaces the cash receipt. Preserve
            // only the lines that were still waiting behind that receipt.
            var ui = UI.GameUIManager.Instance;
            bool follow = cleared && ui && !Finished && !BossActive && !(Boss && Boss.Defeated) && Verdict == 0;
            (string text, float seconds) unread = default;
            if (follow && !(Agenda.Filed && RetroNotes.Local(this)))
            {
                // A new department receipt supersedes the last one.
                for (int node = 0; node < 3; node++)
                {
                    if ((CompletedNodes & (1 << node)) == 0) continue;
                    var notice = NodeNotice(node);
                    if (!ui.BannerPending(notice.text)) continue;
                    unread = notice;
                    break;
                }
            }
            string deed = follow && FactoryShare.CanPrint(this, gsm) ? FactoryShare.WitnessReport(this) : null;
            bool waiting = follow && ui.BannerPending(deed);
            gsm.PayReport(payout, reason);
            if (unread.text != null) gsm.QueueBanner(unread.text, unread.seconds);
            if (waiting) gsm.QueueBanner(deed, 5.6f);
            return true;
        }
        public void RegisterEmployee(Floor2EmployeeRole role) => RegisterEmployee(role, false);

        internal void RegisterEmployee(Floor2EmployeeRole role, bool signed)
        {
            bool interview = signed && role == Floor2EmployeeRole.CameraOffRemote && FrogInterview.Open;
            if (!FileEmployee(role)) return;
            var gsm = GameStateManager.Instance;
            if (!gsm) return;
            int amount = ScaleFloor2Payout(180);
            string reason = LocalizationDB.T("Кандидат оформлен", "Candidate processed", "候选人手续已办妥");
            if (interview)
            {
                FrogInterview.Pay(gsm, amount, reason, FrogInterview.Answer(gsm, FrogsDelivered));
                return;
            }
            if (!gsm.PayReport(amount, reason))
                Banner("Кандидат оформлен. Дело сохранено в планшете.", "Candidate processed. Their record is saved on your tablet.", "候选人手续已办妥。档案已存入平板。");
        }

        // The floor has one record per role. One side of an older save may
        // remember the signature even if the other lost its actor or check mark.
        internal bool OnFile(Floor2EmployeeRole role) => role switch
        {
            Floor2EmployeeRole.OfficeManager or Floor2EmployeeRole.FoosballChampion or Floor2EmployeeRole.PajamaSenior =>
                (EmployeeRecords & (1 << (int)role)) != 0,
            Floor2EmployeeRole.CameraOffRemote => InterviewVerified,
            Floor2EmployeeRole.CatTeamLead => CatRecruited,
            _ => true
        };

        internal bool CanDistract(Floor2EmployeeRole role)
        {
            if (OnFile(role)) return false;
            foreach (var actor in _staff)
                if (actor && actor.Role == role && actor.Subdued && actor.CanInteract()) return false;
            return true;
        }

        private bool FileEmployee(Floor2EmployeeRole role)
        {
            if (OnFile(role)) return false;
            if (role == Floor2EmployeeRole.CameraOffRemote) InterviewVerified = true;
            else if (role == Floor2EmployeeRole.CatTeamLead) CatRecruited = true;
            else EmployeeRecords |= 1 << (int)role;
            return true;
        }

        // A terminal can be used from the very spot where a signature is due.
        // Match the live marker, including the shorter of two simultaneous windows.
        // Only the HUD owns the countdown: never put a frozen number in a subtitle.
        internal bool PointToSigner(bool atTerminal = false)
        {
            var route = Wayfinding;
            if (route != IntakeDirectory.Stop.Sign && route != IntakeDirectory.Stop.Printer) return false;
            // Keep a timed opportunity on top. With no clock, answer the
            // question asked here, not a different counter's or the bookmark's.
            if (_objectiveKey.contact.seconds == 0)
            {
                foreach (var actor in _staff)
                {
                    if (!actor || !actor.Subdued || !actor.CanInteract() || OnFile(actor.Role) ||
                        actor.Role == Floor2EmployeeRole.CatTeamLead ||
                        (actor.Role == Floor2EmployeeRole.CameraOffRemote) != atTerminal) continue;
                    string person = ContactName(actor.Role, actor.NearbyOfficeStop);
                    string task = route == IntakeDirectory.Stop.Printer
                        ? LocalizationDB.T("Подойди и оформи [E]. Метка у принтера.",
                            "Go to them [E]. The marker is on the printer.", "走近后按 [E] 办理手续。标记仍指向打印机。")
                        : LocalizationDB.T("Подойди и оформи [E].", "Go to them and press [E].", "走近后按 [E] 办理手续。");
                    GameStateManager.Instance?.RequestBanner(person + "\n" + task, 3.8f);
                    return true;
                }
                return false;
            }
            if (!CurrentContact) return false;
            var (role, seconds, stop) = _objectiveKey.contact;
            string line = atTerminal && role == Floor2EmployeeRole.CameraOffRemote
                ? LocalizationDB.T("Удалёнщик: У терминала ручки нет. У меня есть.\nПодойди за подписью ко мне [E].",
                    "Remote worker: The terminal has no pen. I do.\nCome to me for the signature [E].",
                    "远程员工：终端没笔，我有。\n到我这儿来签字 [E]。")
                : ContactName(role.Value, stop) + "\n" + LocalizationDB.T(
                    "Подойди за подписью [E].", "Get close for a signature [E].", "上前请对方签字 [E]。");
            GameStateManager.Instance?.RequestBanner(line, Math.Min(3, seconds));
            return true;
        }

        public bool SubmitArchive()
        {
            if (RecordCount < 3)
            {
                if (!PointToSigner()) GameStateManager.Instance?.RequestBanner(MissingRecordHint(), 5f);
                return false;
            }
            return CompleteNode(1);
        }
        public string MissingRecordHint()
        {
            if ((EmployeeRecords & 1) == 0)
                return LocalizationDB.T("Разогрей рыбу на кухне. Потом беги к коучу в зелёном за подписью [E]. Ищи у Алисы или у матча-бара.",
                    "Reheat the fish in the kitchen. Run to the coach in green near Alice or the matcha bar for a signature [E].",
                    "在厨房加热鱼，再跑去找穿绿衣的教练签字 [E]。去爱丽丝柜台旁或抹茶吧找他。");
            if ((EmployeeRecords & 2) == 0)
                return LocalizationDB.T("Нет подписи чемпиона. Прерви его серию в настольном футболе и подойди за подписью [E].",
                    "Champion’s signature missing. Break the foosball streak, then get close for a signature [E].",
                    "还缺冠军的签名。终结他的桌上足球连胜，再上前请他签字 [E]。");
            return LocalizationDB.T("Нет подписи лида. Когда он рядом, набрось на него плед и возьми подпись [E].",
                "Design lead’s signature missing. When the lead is close, use the blanket and get a signature [E].",
                "还缺设计主管的签名。等他靠近时给他盖上毯子，再请他签字 [E]。");
        }
        public bool SubmitInterview()
        {
            if (!InterviewVerified)
            {
                if (!PointToSigner(atTerminal: true))
                    Banner("Включи кольцевую лампу у стола. Подойди к удалёнщику за подписью [E].",
                        "Switch on the ring light by the desk. Get a signature from the remote worker [E].",
                        "打开桌旁的环形灯，再走到远程员工面前请他签字 [E]。");
                return false;
            }
            return CompleteNode(2);
        }
        public bool CompleteNode(int node) => CompleteNode(node, 0, null);

        private bool CompleteNode(int node, int frogPayout, string frogReason)
        {
            int bit = 1 << node;
            if (node < 0 || node > 2 || (CompletedNodes & bit) != 0) return false;
            CompletedNodes |= bit;
            var gsm = GameStateManager.Instance;
            if (gsm)
            {
                int bonus = ScaleFloor2Payout(650);
                if (frogPayout > 0)
                    gsm.AddCashWithBonus(frogPayout, frogReason, bonus,
                        LocalizationDB.T("Премия за онбординг 3/3", "Onboarding bonus 3/3", "入职奖励 3/3"));
                else
                {
                    string reason = LocalizationDB.T("Кадровый узел восстановлен", "Department system restored", "部门系统已恢复");
                    if (node == 2 && FrogInterview.Recorded(gsm))
                        FrogInterview.Pay(gsm, bonus, reason, FrogInterview.Minutes);
                    else gsm.PayReport(bonus, reason);
                }
            }
            var audio = StudioAudioSystem.Instance;
            if (AudioListener.volume > 0f && audio) audio.PlaySfx("slot_win_fanfare", .75f);
            QueueNodeNews(node, gsm);
            return true;
        }

        private (string text, float seconds) NodeNotice(int node)
        {
            if (RetroNotes.Local(this))
                return (RetroNotes.Collected(node, ReadyForDirector, Agenda.Transcript), 4.2f);
            if (!ReadyForDirector) return default;
            return (LocalizationDB.T(
                "Доступ к питч-арене открыт. Макс ждёт обязательное ретро.",
                "Pitch arena access granted. Max awaits the mandatory retrospective.", "路演区已开放。麦克斯在等你参加复盘会。"), 3.8f);
        }

        private void QueueNodeNews(int node, GameStateManager gsm)
        {
            var notice = NodeNotice(node);
            if (notice.text != null) gsm?.QueueBanner(notice.text, notice.seconds);
            if (node == 0 && FactoryShare.CanPrint(this, gsm))
                gsm.QueueBanner(FactoryShare.WitnessReport(this), 5.6f);
        }
        public bool BeginBoss()
        {
            if (!ReadyForDirector) { Banner("Сначала восстанови три кадровых узла.", "Restore the three department systems first.", "先恢复三个人事系统。"); return false; }
            if (!Boss || Boss.Defeated) return false;
            if (NeedsAgenda)
            {
                GameStateManager.Instance?.RequestBanner(RetroNotes.Objective(Agenda), 4f);
                return false;
            }
            ApplyBossCoopScaling();
            if (Arena) Arena.RequestStart(); else Boss.BeginEncounter(); return true;
        }
        public void BossCompleted()
        {
            var audio = StudioAudioSystem.Instance;
            if (audio) audio.PlayMusic(MusicTrack.Office90s);
            if (GameSaveSystem.HostOwnsCheckpoint)
            {
                GameStateManager.Instance?.RequestBanner(MeetingMinutes.HostHint, 4.5f);
                return;
            }
            Banner("Созвон окончен. Подпиши акт у северного лифта.", "Meeting ended. Sign the report by the north lift.", "会议结束。请在北侧电梯旁签署报告。");
        }
        // A wallet received on THIS floor cannot tell us whether Max already
        // paid. Let a promoted guest choose the outcome, not mint a second fee.
        internal bool SharedReport { get; set; }
        private static int ReportAmount(int choice) => ScaleFloor2Payout(choice == 1 ? 2400 : 1950);

        internal string ReportPrompt(bool cancel)
        {
            if (GameSaveSystem.HostOwnsCheckpoint) return MeetingMinutes.HostHint;
            if (Verdict != 0) return Verdict == 1
                ? LocalizationDB.T("[E] Отмена созвонов: прочитать ответ Макса", "[E] Cancelled calls: read Max’s reply", "[E] 会议已取消：查看麦克斯的回复")
                : LocalizationDB.T("[E] Прочитать расшифровку записи", "[E] Read the transcript", "[E] 查看录音文字稿");
            if (!Boss || !Boss.Defeated) return LocalizationDB.T("[E] Проверить статус акта", "[E] Check report status", "[E] 查看报告状态");
            var game = GameStateManager.Instance;
            if (SharedReport) return game.Offers.Describe(cancel ? DeskOffers.Action.Cancel : DeskOffers.Action.Record,
                MeetingMinutes.SharedOffer(cancel), 0);
            int immediate = ReportAmount(1), recording = ReportAmount(2);
            string label = MeetingMinutes.Offer(cancel, game.ReportCredit(immediate), game.ReportCredit(recording));
            return game.Offers.Describe(cancel ? DeskOffers.Action.Cancel : DeskOffers.Action.Record,
                label, cancel ? immediate : recording);
        }

        public bool ChooseVerdict(int choice)
        {
            var game = GameStateManager.Instance;
            if (!game || choice is not (1 or 2)) return false;
            if (GameSaveSystem.HostOwnsCheckpoint) { game.RequestBanner(MeetingMinutes.HostHint, 4f); return false; }
            if (Verdict != 0) { game.RequestBanner(MeetingMinutes.ReadBack(Verdict == 1), 5f); return false; }
            if (!Boss || !Boss.Defeated) { Banner("Сначала заверши бой с Максом, затем подпиши акт.", "Defeat Max before signing the report.", "先打败麦克斯，再签署报告。"); return false; }
            var action = choice == 1 ? DeskOffers.Action.Cancel : DeskOffers.Action.Record;
            if (!game.Offers.TryAccept(action, out var quote)) return false;
            int amount = quote?.Amount ?? ReportAmount(choice);
            Verdict = choice;
            MeetingMinutes.Remember(game, Verdict);
            bool capped = false;
            if (SharedReport)
            {
                // There is no cash event for a transferred report. Retire
                // the previous popup so it cannot look like a signature fee.
                game.LastCashGainAmount = 0;
                game.LastCashGainTime = Time.unscaledTime;
            }
            else capped = game.PayReport(amount, LocalizationDB.T("Акт продуктового отдела", "Product department report", "产品部报告"));
            MeetingMinutes.Signed(game, Verdict == 1, capped);
            return true;
        }
        public bool CompleteFloor()
        {
            // The host's lift boards guests via TryBegin, not a local signature.
            if (GameSaveSystem.HostOwnsCheckpoint) return false;
            if (Verdict == 0 && Boss && Boss.Defeated)
            {
                GameStateManager.Instance?.RequestBanner(MeetingMinutes.Objective, 4f);
                return false;
            }
            if (Verdict == 0) { Banner("Для лифта нужен подписанный акт. Заверши бой и выбери решение у арены.", "The lift requires a signed report. Finish the fight and choose an arena verdict.", "签署报告才能使用电梯。战斗结束后，在场地旁作出选择。"); return false; }
            if (Finished) return false;
            Finished = true;
            Banner("Этаж 2 пройден. Дизайн, продукт и кофейный коучинг — закрыто.", "Floor 2 complete. Design, product and coffee coaching — cleared.", "第 2 层已通过。设计、产品和咖啡辅导均已完成。");
            OnCompleted?.Invoke(); return true;
        }
        public void HandleKnockout() { if (Boss && Boss.Active) Boss.ResetEncounter(); }
        private void ApplyBossCoopScaling()
        {
            if (!Boss || Boss.Active || Boss.Defeated) return;
            float eliteMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().EliteHpMultiplier : 1f;
            float scaled = Mathf.Round(5400f * EconomyProgressionConfig.GetEnemyHpScale() * eliteMult);
            Boss.MaxHealth = scaled;
            Boss.Health = scaled;
        }
        private static int ScaleFloor2Payout(int baseSoloAmount)
        {
            var gsm = GameStateManager.Instance;
            float coopScale = EconomyProgressionConfig.GetCashFlowScale();
            float pactMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().RewardMultiplier : 1f;
            int scaled = Mathf.RoundToInt(baseSoloAmount * coopScale * pactMult);
            return gsm != null ? gsm.ComputeActivePayout(scaled, false) : scaled;
        }
        private static void Banner(string ru, string en, string zh = null)
        {
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.RequestBanner(LocalizationDB.T(ru, en, zh), 4.5f);
        }

        [Serializable] public sealed class Snapshot
        {
            // RestoreTravelDeparture keeps this object in memory, never on disk.
            [NonSerialized] internal bool SharedReport;
            public bool Briefed, Finished, InterviewVerified, CatRecruited;
            public bool HasPlunger, CrabDefeated;
            public int PlungeStage, LeftPlunges, RightPlunges;
            public int AgendaCode;
            public bool AgendaSigned;
            public bool DeedRequested;
            public float ClawPinchTime;
            public ClaudeCrabNPC.Snapshot Crab;
            public int CompletedNodes, EmployeeRecords, FrogsDelivered, Verdict;
            public float Elapsed;
            public HRDirectorBoss.Snapshot Boss;
            public Floor2Employee.Snapshot[] Employees;
        }
        public Snapshot CaptureState()
        {
            var bowl = Floor2ClaudeCrabToilet.Stall(1);
            return new Snapshot
            {
                Briefed = Briefed, Finished = Finished, SharedReport = SharedReport,
                InterviewVerified = InterviewVerified, CatRecruited = CatRecruited,
                HasPlunger = Floor2PlungerPickup.PlayerHasPlunger,
                CrabDefeated = bowl && bowl.IsEncounterCleared,
                PlungeStage = bowl ? bowl.PlungeStage : 0,
                ClawPinchTime = bowl ? bowl.ClawPinchTime : 0f,
                Crab = bowl && bowl.SpawnedCrab && !bowl.SpawnedCrab.IsDefeated
                    ? bowl.SpawnedCrab.CaptureState() : null,
                LeftPlunges = Floor2ClaudeCrabToilet.Stall(0)?.ClearPlungeCount ?? 0,
                RightPlunges = Floor2ClaudeCrabToilet.Stall(2)?.ClearPlungeCount ?? 0,
                CompletedNodes = CompletedNodes,
                AgendaCode = Agenda.Code,
                AgendaSigned = Agenda.Filed,
                DeedRequested = this.DeedRequested && !FactoryShare.HasCopy(GameStateManager.Instance),
                EmployeeRecords = EmployeeRecords, FrogsDelivered = FrogsDelivered, Verdict = Verdict, Elapsed = Elapsed,
                Boss = Boss ? Boss.CaptureState() : null,
                Employees = FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None).Select(employee => employee.CaptureState()).ToArray()
            };
        }
        public void RestoreState(Snapshot saved)
        {
            if (!this || saved == null) return;
            Briefed = saved.Briefed; Finished = saved.Finished; InterviewVerified = saved.InterviewVerified;
            CatRecruited = saved.CatRecruited; CompletedNodes = saved.CompletedNodes & 7;
            EmployeeRecords = saved.EmployeeRecords & 7; FrogsDelivered = Mathf.Clamp(saved.FrogsDelivered, 0, 3);
            Verdict = Mathf.Clamp(saved.Verdict, 0, 2); Elapsed = Mathf.Max(0f, saved.Elapsed);
            SharedReport = saved.SharedReport;
            bool pastDesk = saved.AgendaSigned || Verdict != 0 || Finished ||
                (saved.Boss != null && (saved.Boss.Active || saved.Boss.Defeated)) ||
                (saved.AgendaCode == 0 && ReadyForDirector);
            Agenda = RetroPlan.Restore(saved.AgendaCode, pastDesk, CompletedNodes);
            DeedRequested = saved.DeedRequested && (CompletedNodes & 1) != 0 && FrogsDelivered == 3;
            _magnetReady = 0f;
            ClearMagnetConflict();
            MeetingMinutes.Remember(GameStateManager.Instance, Verdict);
            Floor2PlungerPickup.RestoreSavedState(saved.HasPlunger);
            Floor2ClaudeCrabToilet.RestoreStalls(saved);
            if (!Boss) Boss = FindFirstObjectByType<HRDirectorBoss>();
            if (Boss) Boss.RestoreState(saved.Boss);
            if (Arena) Arena.RestoreAfterLoad();
            foreach (var employee in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
            {
                if (!employee) continue;
                var state = saved.Employees == null ? null : Array.Find(saved.Employees, e => e != null && e.Role == employee.Role);
                if (state != null) employee.RestoreState(state);
                if (state != null && state.Resolved) FileEmployee(employee.Role);
                else if (OnFile(employee.Role)) employee.Resolved = true;
            }
        }
    }
}
