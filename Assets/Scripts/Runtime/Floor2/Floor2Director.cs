using System;
using System.Collections.Generic;
using System.Linq;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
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
        private (bool finished, bool defeated, bool briefed, int verdict, int nodes, int records, int frogs, bool interview, string language) _objectiveKey;
        private string _objectiveCache;
        public string Objective
        {
            get
            {
                if (BossActive) return BossHint;
                var key = (Finished, Boss && Boss.Defeated, Briefed, Verdict, CompletedNodes, EmployeeRecords, FrogsDelivered, InterviewVerified, LocalizationDB.CurrentLanguage);
                if (_objectiveCache == null || _objectiveKey != key) { _objectiveKey = key; _objectiveCache = BuildObjective(); }
                return _objectiveCache;
            }
        }
        private string BuildObjective()
        {
                if (Finished) return LocalizationDB.T("Этаж пройден. Лифт готов к следующему отделу.", "Floor complete. The lift is ready for the next department.");
                if (Boss && Boss.Defeated) return Verdict == 0
                    ? LocalizationDB.T("Подпиши акт у питч-арены: остановить созвоны или оставить запись.", "Sign the arena report: stop the calls or preserve the recording.")
                    : LocalizationDB.T("Акт подписан. Войди в северный лифт.", "Report signed. Enter the north lift.");
                if (ReadyForDirector) return LocalizationDB.T("Три узла восстановлены. Запусти ретро-созвон на питч-арене.", "Three systems restored. Start the retrospective in the pitch arena.");
                if (!Briefed && CompletedNodes == 0 && EmployeeRecords == 0 && !InterviewVerified && FrogsDelivered == 0)
                    return LocalizationDB.T("Поговори с Алисой у входа в отдел.", "Talk to Alice at the department entrance.", "去部门入口和爱丽丝交谈。");
                var tasks = new List<string>();
                if ((CompletedNodes & 1) == 0) tasks.Add(LocalizationDB.FormatT("Онбординг: жабычи {0}/3", "Onboarding: bug-frogs {0}/3", FrogsDelivered));
                if ((CompletedNodes & 2) == 0) tasks.Add(RecordCount == 3
                    ? LocalizationDB.T("Отнеси дела в архив", "File the records", "把档案送到档案室")
                    : LocalizationDB.FormatT("Архив: дела {0}/3", "Archive: records {0}/3", RecordCount));
                if ((CompletedNodes & 4) == 0) tasks.Add(InterviewVerified
                    ? LocalizationDB.T("Подтверди собеседование", "Confirm the interview")
                    : LocalizationDB.T("Раскрой удалёнщика кольцевой лампой", "Expose the remote worker with a ring light"));
                return string.Join("   ", tasks);
        }
        public int RecordCount => ((EmployeeRecords & 1) != 0 ? 1 : 0) + ((EmployeeRecords & 2) != 0 ? 1 : 0) + ((EmployeeRecords & 4) != 0 ? 1 : 0);

        private void Awake() { Instance = this; CampaignHud.Source = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; if (ReferenceEquals(CampaignHud.Source, this)) CampaignHud.Source = null; }
        private void Start()
        {
            ConfigureScene();
            Floor2InteractableStation.BindOfficeDetails(gameObject.scene);
        }
        public void ConfigureScene()
        {
            if (!EntryAnchor) EntryAnchor = GameObject.Find("F2_Entry")?.transform;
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
            if (!gsm || gsm.CurrentScreen != GameScreen.Playing || Finished) return;
            float dt = Time.deltaTime;
            Elapsed += dt;
            _frogSpawnTimer -= dt;
            if (_frogSpawnTimer <= 0f) TrySpawnFrog();
        }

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
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;
            gsm.BaitStock = Mathf.Max(2, gsm.BaitStock);
            gsm.RequestBanner(LocalizationDB.T(
                "Алиса: Макс запер лифт до конца ретро. Сдай жабычей, верни три дела и проведи собеседование. Хочешь без драки? Подсказки на доске в переговорной.",
                "Alice: Max locked the lift until the retro ends. Turn in the bug-frogs, file three records and finish the interview. Want to skip the fight? Check the meeting room board.",
                "爱丽丝：麦克斯锁了电梯，复盘会结束才开。交出漏洞蛙，归档三份档案，再完成面试。不想动手？去看会议室的白板。"), 8f);
        }
        public bool SubmitFrogs()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return false;
            bool cleared = (CompletedNodes & 1) != 0;
            if (gsm.PocketFrogCount <= 0)
            {
                if (cleared) Banner("Онбординг уже закрыт. Пойманных жабычей можно сдать здесь.", "Onboarding is complete. You can still turn in bug-frogs here.", "入职已完成。仍可在此提交漏洞蛙。");
                else Banner("Поймай жабычей сачком и принеси к стойке онбординга.", "Catch bug-frogs with the net and bring them to onboarding.");
                return false;
            }

            // Pay the actual pocket value after onboarding. Before 3/3, a rare
            // frog still counts towards the quota AND keeps its cash reward.
            int rare = gsm.PocketRareFrogs;
            int rareValue = rare * GameStateManager.RareFrogValue;
            int ordinary = gsm.PocketFrogCount - rare;
            int ordinaryValue = gsm.PocketFrogValue - rareValue;
            int needed = cleared ? 0 : Mathf.Max(0, 3 - FrogsDelivered);
            int used = cleared ? ordinary : Mathf.Min(ordinary, Mathf.Max(0, needed - rare));
            int take = Mathf.Min(needed, used + rare);
            int usedValue = used == ordinary ? ordinaryValue : (int)((long)ordinaryValue * used / ordinary);
            gsm.PocketFrogCount = ordinary - used;
            gsm.PocketFrogValue = ordinaryValue - usedValue;
            gsm.PocketRareFrogs = 0;
            int payout = rareValue + (cleared ? usedValue : 0);
            if (payout > 0)
            {
                bool rareOnly = rare > 0 && (!cleared || ordinary == 0);
                gsm.AddCash(ScaleFloor2Payout(payout), rareOnly
                    ? LocalizationDB.T("Редкий жабыч (онбординг)", "Rare bug-frog (onboarding)", "稀有漏洞蛙（入职）")
                    : LocalizationDB.T("Сдача жабычей", "Bug-frogs turned in", "提交漏洞蛙"));
            }
            if (cleared) return true;
            FrogsDelivered += take;
            if (FrogsDelivered >= 3) CompleteNode(0);
            else Banner("Партия принята. Нужно ещё жабычей.", "Batch accepted. Bring the remaining bug-frogs.");
            return true;
        }
        public void RegisterEmployee(Floor2EmployeeRole role)
        {
            int index = (int)role;
            if (index < 3) EmployeeRecords |= 1 << index;
            if (role == Floor2EmployeeRole.CameraOffRemote) InterviewVerified = true;
            if (role == Floor2EmployeeRole.CatTeamLead) CatRecruited = true;
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.AddCash(ScaleFloor2Payout(180), LocalizationDB.T("Кандидат оформлен", "Candidate processed", "候选人手续已办妥"));
            Banner("Кандидат оформлен. Дело сохранено в планшете.", "Candidate processed. Their record is saved on your tablet.");
        }
        public bool SubmitArchive()
        {
            if (RecordCount < 3)
            {
                GameStateManager.Instance?.RequestBanner(MissingRecordHint(), 5f);
                return false;
            }
            return CompleteNode(1);
        }
        public string MissingRecordHint()
        {
            if ((EmployeeRecords & 1) == 0)
                return LocalizationDB.T("Не хватает подписи коуча. Разогрей рыбу и беги за стойку онбординга [E].",
                    "Coach’s signature missing. Reheat the fish, then run past the onboarding desk [E].",
                    "还缺教练的签名。加热鱼后，跑到入职服务台后面找教练 [E]。");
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
            if (!InterviewVerified) { Banner("Включи кольцевую лампу, раскрой удалёнщика и заверши оформление.", "Use a ring light to reveal the remote worker, then process them."); return false; }
            return CompleteNode(2);
        }
        public bool CompleteNode(int node)
        {
            int bit = 1 << node;
            if (node < 0 || node > 2 || (CompletedNodes & bit) != 0) return false;
            CompletedNodes |= bit;
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.AddCash(ScaleFloor2Payout(650), LocalizationDB.T("Кадровый узел восстановлен", "Department system restored"));
            var audio = StudioAudioSystem.Instance;
            if (AudioListener.volume > 0f && audio) audio.PlaySfx("slot_win_fanfare", .75f);
            if (ReadyForDirector) Banner("Доступ к питч-арене открыт. Макс ждёт обязательное ретро.", "Pitch arena access granted. Max awaits the mandatory retrospective.");
            return true;
        }
        public bool BeginBoss()
        {
            if (!ReadyForDirector) { Banner("Сначала восстанови три кадровых узла.", "Restore the three department systems first."); return false; }
            if (!Boss || Boss.Defeated) return false;
            ApplyBossCoopScaling();
            if (Arena) Arena.RequestStart(); else Boss.BeginEncounter(); return true;
        }
        public void BossCompleted()
        {
            var audio = StudioAudioSystem.Instance;
            if (audio) audio.PlayMusic(MusicTrack.Office90s);
            Banner("Созвон окончен. Подпиши акт у северного лифта.", "Meeting ended. Sign the report by the north lift.");
        }
        public bool ChooseVerdict(int choice)
        {
            if (!Boss || !Boss.Defeated) { Banner("Сначала заверши бой с Максом, затем подпиши акт.", "Defeat Max before signing the report."); return false; }
            if (Verdict != 0) { Banner("Акт уже подписан. Северный лифт открыт.", "The report is already signed. The north lift is open."); return false; }
            if (choice != 1 && choice != 2) return false;
            Verdict = choice;
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.AddCash(ScaleFloor2Payout(choice == 1 ? 2400 : 1950),
                LocalizationDB.T("Акт продуктового отдела", "Product department report"));
            Banner("Акт подписан. Северный лифт разблокирован.", "Report signed. North lift unlocked.");
            return true;
        }
        public bool CompleteFloor()
        {
            if (Verdict == 0) { Banner("Для лифта нужен подписанный акт. Заверши бой и выбери решение у арены.", "The lift requires a signed report. Finish the fight and choose an arena verdict."); return false; }
            if (Finished) return false;
            Finished = true;
            Banner("Этаж 2 пройден. Дизайн, продукт и кофейный коучинг — закрыто.", "Floor 2 complete. Design, product and coffee coaching — cleared.");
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
            public bool Briefed, Finished, InterviewVerified, CatRecruited;
            public bool HasPlunger, CrabDefeated;
            public int CompletedNodes, EmployeeRecords, FrogsDelivered, Verdict;
            public float Elapsed;
            public HRDirectorBoss.Snapshot Boss;
            public Floor2Employee.Snapshot[] Employees;
        }
        public Snapshot CaptureState()
        {
            var bowl1 = GameObject.Find("WC_ToiletBowl_1");
            var ct1 = bowl1 ? bowl1.GetComponent<Floor2ClaudeCrabToilet>() : null;
            return new Snapshot
            {
                Briefed = Briefed, Finished = Finished,
                InterviewVerified = InterviewVerified, CatRecruited = CatRecruited,
                HasPlunger = Floor2PlungerPickup.PlayerHasPlunger,
                CrabDefeated = ct1 != null && ct1.IsEncounterCleared,
                CompletedNodes = CompletedNodes,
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
            Floor2PlungerPickup.RestoreSavedState(saved.HasPlunger, saved.CrabDefeated);
            if (!Boss) Boss = FindFirstObjectByType<HRDirectorBoss>();
            if (Boss) Boss.RestoreState(saved.Boss);
            if (Arena) Arena.RestoreAfterLoad();
            foreach (var employee in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
            {
                if (!employee) continue;
                var state = saved.Employees == null ? null : Array.Find(saved.Employees, e => e != null && e.Role == employee.Role);
                if (state != null) employee.RestoreState(state);
            }
        }
    }
}
