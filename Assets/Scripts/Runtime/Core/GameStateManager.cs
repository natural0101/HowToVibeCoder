using System;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Audio;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    public enum GameScreen
    {
        MainMenu,
        Eyecatch,
        IntroComic,
        Wardrobe,
        Playing,
        Shop,
        SlotMachine,
        SolderingMinigame,
        Pause,
        EscapeDossier,
        Contracts,
        Settings,
        Knockout,
        Victory,
        CoopLobby
    }

    public enum WeaponType
    {
        BareHands = 0,
        CaptureNet = 1,
        Belt = 2,
        SolderingIron = 3,
        MicroUzi = 4,
        SawedOff = 5
    }

    public enum Sidegrade
    {
        Salt = 0,
        Negotiator = 1,
        Tape = 2,
        Drum = 3,
        DirectorBelt = 4,
        Pager = 5,
        RosinNapalm = 6,
        CarbonNda = 7,
        AuthoritySignet = 8,
        PortableCo2 = 9,
        CarryHarness = 10,
        NetReinforced = 11,
        NetPro90s = 12
    }

    public enum OnboardingStep
    {
        TalkToVeronika = 0,
        CatchFrogs = 1,
        DepositFrogs = 2,
        BuyNet = 3,
        ActivateBait = 4,
        StunAndHeal = 5,
        HealAtCoffee = 6,
        CaptureFirstCoder = 7,
        SeatFirstGalley = 8,
        Done = 9
    }

    public enum AgentVerdict
    {
        Pending = 0,
        Contained = 1,
        Released = 2
    }

    public enum VibeCoderRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2,
        Legendary = 3,
        Uncommon = 4,
        Elite = 5
    }

    public enum CoderArchetype
    {
        JuniorPrompter = 0,
        TeamLeadMeeter = 1,
        CryptoBro = 2,
        SeniorArchitect = 3,
        ToxicPM = 4,
        SaasGuruMiniBoss = 5
    }

    [Serializable]
    public struct GearDef
    {
        public string TitleRu;
        public string DetailRu;
        public int Price;
        public bool FixedPrice;

        public GearDef(string titleRu, string detailRu, int price, bool fixedPrice = false)
        {
            TitleRu = titleRu;
            DetailRu = detailRu;
            Price = price;
            FixedPrice = fixedPrice;
        }
    }

    [Serializable]
    public struct ContractDef
    {
        public string TitleRu;
        public string ObjectiveRu;
        public int DurationSeconds;
        public int BaseReward;

        public ContractDef(string titleRu, string objectiveRu, int seconds, int baseReward)
        {
            TitleRu = titleRu;
            ObjectiveRu = objectiveRu;
            DurationSeconds = seconds;
            BaseReward = baseReward;
        }
    }

    [Serializable]
    public struct VibeCoderSpeciesDef
    {
        public string Id;
        public string NameRu;
        public VibeCoderRarity Rarity;
        public CoderArchetype Archetype;
        public Color32 PrimaryColor;
        public Color32 AccentColor;
        public int Bounty;
        public string ModelAsset;

        public VibeCoderSpeciesDef(string id, string nameRu, VibeCoderRarity rarity, CoderArchetype archetype,
            Color32 primary, Color32 accent, int bounty, string modelAsset)
        {
            Id = id;
            NameRu = nameRu;
            Rarity = rarity;
            Archetype = archetype;
            PrimaryColor = primary;
            AccentColor = accent;
            Bounty = bounty;
            ModelAsset = modelAsset;
        }
    }

    public interface IInteractable
    {
        string GetPromptText();
        bool CanInteract();
        void Interact(GameObject interactor);
    }

    [Serializable]
    public sealed class SlotRouletteState
    {
        public const int WinnerIndex = 35;
        public const float SpinDuration = 3.8f;

        public bool Active;
        public float Elapsed;
        public int Cashback;
        public int[] TicketWeaponRows = new int[40];
        public int[] TicketSkinIds = new int[40];

        public bool Revealed => Elapsed >= SpinDuration;
        public float RevealAge => Mathf.Max(0f, Elapsed - SpinDuration);

        public float Position => WinnerIndex * (1f - Mathf.Exp(-5f * Mathf.Clamp01(Elapsed / SpinDuration))) / (1f - Mathf.Exp(-5f));
        public int PrizeWeaponRow => TicketWeaponRows[WinnerIndex];
        public int PrizeSkinId => TicketSkinIds[WinnerIndex];

        public void StartRoll(GameStateManager gsm, VibeCoderRarity rarity)
        {
            for (int i = 0; i < 40; i++)
            {
                TicketWeaponRows[i] = UnityEngine.Random.Range(0, 5);
                TicketSkinIds[i] = UnityEngine.Random.Range(1, 13);
            }

            int roll = UnityEngine.Random.Range(0, 100);
            int tier = rarity switch
            {
                VibeCoderRarity.Legendary or VibeCoderRarity.Elite => roll < 32 ? 2 : 3,
                VibeCoderRarity.Epic => roll < 70 ? 2 : 3,
                VibeCoderRarity.Rare => roll < 58 ? 1 : (roll < 88 ? 2 : 3),
                _ => roll < 54 ? 0 : (roll < 84 ? 1 : (roll < 96 ? 2 : 3))
            };

            int row = UnityEngine.Random.Range(0, 5);
            int skin = 1 + 3 * tier + UnityEngine.Random.Range(0, 3);
            TicketWeaponRows[WinnerIndex] = row;
            TicketSkinIds[WinnerIndex] = skin;

            WeaponType wt = GameStateManager.WeaponOrder[row];
            if (gsm.HasWeaponSkin(wt, skin))
            {
                Cashback = UnityEngine.Random.Range(75, 401);
                gsm.AddCash(Cashback, LocalizationDB.T("Возврат за повтор", "Duplicate cashback"));
            }
            else
            {
                Cashback = 0;
                gsm.UnlockWeaponSkin(wt, skin);
            }

            Elapsed = 0f;
            Active = true;
        }
    }

    /// <summary>
    /// Central Floor 1 («ЭНТРОПИК») state machine: screen flow, economy, weapons, upgrades, skins,
    /// contracts, onboarding, and boss/elevator progression.
    /// </summary>
    public sealed class GameStateManager : MonoBehaviour
    {
        // Capture clocks advance by a fixed step even when wall-clock frames are shorter.
        public static float UnscaledStep => Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime;
        public static GameStateManager Instance { get; private set; }

        public static readonly WeaponType[] WeaponOrder =
        {
            WeaponType.CaptureNet,
            WeaponType.Belt,
            WeaponType.SolderingIron,
            WeaponType.MicroUzi,
            WeaponType.SawedOff
        };

        public static readonly string[] WeaponModelNames =
        {
            "weapon_net_90s",
            "weapon_belt_90s",
            "weapon_solder_90s",
            "weapon_uzi_90s",
            "weapon_shotgun_90s"
        };

        public static readonly GearDef[] WeaponCatalog =
        {
            new GearDef("Сачок-ловушка", "Урон 12. Ловит жирных жабычей ($15–$65) и стажёров", 15),
            new GearDef("Ремень 90-х", "Урон 24. Ломает выдержку вайб-кодеров под NDA", 0),
            new GearDef("Паяльник 90-х", "Урон 42. Пробивает броню и чинит щиток Северного лифта", 90, true),
            new GearDef("Микро-Узи 90-х", "Урон 18/выстр. Плавит щиты босса и рейды СБ", 280),
            new GearDef("Обрез 12-го калибра", "Урон 120. Дуплет по элите, Пятнице и ядру босса", 520)
        };

        public static readonly GearDef ElevatorKeycardDef = new GearDef(
            "Ключ-карта СБ (2-й этаж)",
            "Вероника перепрошьёт дубликат пропуска СБ для Северного лифта",
            1000,
            true);

        public static readonly Sidegrade[] UpgradeOrder =
        {
            Sidegrade.Salt,
            Sidegrade.Negotiator,
            Sidegrade.Tape,
            Sidegrade.Drum,
            Sidegrade.DirectorBelt,
            Sidegrade.Pager,
            Sidegrade.PortableCo2,
            Sidegrade.CarryHarness,
            Sidegrade.NetReinforced,
            Sidegrade.NetPro90s
        };

        public static readonly GearDef[] UpgradeCatalog =
        {
            new GearDef("Соль-дробь", "Срывает выдержку и оглушает. Урон по броне снижен на 55%.", 210),
            new GearDef("Картечь «Переговорщик»", "На 40% больше урона по тяжёлой броне. Смертельна для кадров.", 340),
            new GearDef("Синяя изолента MK2", "На 45% сильнее удар по эго. Жало быстрее греется и остывает.", 260),
            new GearDef("Барабан Узи", "50 патронов. Перезарядка на 30% дольше.", 320),
            new GearDef("Ремень «Директорский»", "Цепляет соседние цели. Шире окно отражения, короче оглушение.", 250),
            new GearDef("Пейджер Крыши", "Один вызов [P] отзывает рейд и снимает 35 внимания СБ.", 180),
            new GearDef("Карманный CO2-баллон", "[C] Крио-импульс CO2: охлаждает паяльник, отбрасывает врагов и снижает СБ (12 с).", 190),
            new GearDef("Плечевой ремень", "Быстрее несёшь кадра, можешь бежать и стрелять.", 175),
            new GearDef("Армированный сачок", "Титановый обод: ×2 урон и оглушение — вайбкодеры перестают убегать.", 45),
            new GearDef("Сетевой уловитель PRO", "Утяжелённый захват 90-х: ×3 урон сачком, нокдаун и бонус +35% к кассе.", 115)
        };

        public static readonly string[] WeaponSkinNamesRu =
        {
            "Заводской", "Офисный Камуфляж", "Кобальт 1995", "Терракота Митино",
            "Малиновый Пиджак", "Неон Токио-98", "Кислотный Баг", "Аметист Вероники",
            "Бензиновый Хром", "Кровавый Прод", "Золотой Олигарх 90-х",
            "Голографический Клодий", "Драконий Деплой"
        };

        public static readonly Color32[] WeaponSkinSwatches =
        {
            new Color32(106, 103, 98, 255), new Color32(99, 141, 129, 255), new Color32(50, 95, 197, 255),
            new Color32(189, 91, 46, 255), new Color32(184, 24, 56, 255), new Color32(246, 72, 198, 255),
            new Color32(62, 222, 109, 255), new Color32(173, 112, 220, 255), new Color32(52, 193, 204, 255),
            new Color32(212, 34, 47, 255), new Color32(245, 186, 62, 255), new Color32(146, 225, 225, 255),
            new Color32(154, 97, 36, 255)
        };

        public static readonly ContractDef[] Contracts =
        {
            new ContractDef("Срочный MVP до обеда", "Посадить двоих в Опенспейс и заработать $450", 150, 650),
            new ContractDef("Тихий хантинг Сеньора", "Доставить кадра Rare+ при СБ ниже 45", 120, 980),
            new ContractDef("Финтех-спринт без СБ", "Доставить Крипто-Бро или заработать $400", 100, 820),
            new ContractDef("Релиз в Пятницу", "Защищать Опенспейс 45 секунд", 110, 1200),
            new ContractDef("Техническая шахта", "Вернуть Северный лифт в строй в Технической части", 180, 1500)
        };

        public static readonly VibeCoderSpeciesDef[] VibeCoderSpecies =
        {
            new VibeCoderSpeciesDef("tab", "Вайб-Пират «Крюк-Tab»", VibeCoderRarity.Common, CoderArchetype.JuniorPrompter, new Color32(46,134,173,255), new Color32(117,235,192,255), 65, "vc_0"),
            new VibeCoderSpeciesDef("stack", "Корсар со Стека", VibeCoderRarity.Common, CoderArchetype.JuniorPrompter, new Color32(104,137,113,255), new Color32(254,174,93,255), 70, "vc_1"),
            new VibeCoderSpeciesDef("div", "Кофейный Зумер на Дивах", VibeCoderRarity.Common, CoderArchetype.JuniorPrompter, new Color32(156,101,96,255), new Color32(155,222,236,255), 75, "vc_2"),
            new VibeCoderSpeciesDef("prompt", "Чародей Промптов", VibeCoderRarity.Common, CoderArchetype.TeamLeadMeeter, new Color32(66,113,126,255), new Color32(227,177,143,255), 70, "vc_3"),
            new VibeCoderSpeciesDef("deadline", "Сонный Свидетель Дедлайна", VibeCoderRarity.Common, CoderArchetype.TeamLeadMeeter, new Color32(121,102,134,255), new Color32(147,204,196,255), 85, "vc_4"),
            new VibeCoderSpeciesDef("weekend", "Фольга-Стартапер", VibeCoderRarity.Common, CoderArchetype.CryptoBro, new Color32(148,106,70,255), new Color32(133,196,218,255), 80, "vc_5"),
            new VibeCoderSpeciesDef("leverage", "Крипто-Бро из Фольги", VibeCoderRarity.Rare, CoderArchetype.CryptoBro, new Color32(211,144,45,255), new Color32(66,233,242,255), 145, "vc_6"),
            new VibeCoderSpeciesDef("call", "Сонный Тимлид-Созвонщик", VibeCoderRarity.Rare, CoderArchetype.TeamLeadMeeter, new Color32(36,143,117,255), new Color32(247,133,166,255), 160, "vc_7"),
            new VibeCoderSpeciesDef("smoothie", "Смузи-Маньяк", VibeCoderRarity.Rare, CoderArchetype.JuniorPrompter, new Color32(164,131,213,255), new Color32(179,232,76,255), 135, "vc_8"),
            new VibeCoderSpeciesDef("refactor", "Киборг Рефакторинга", VibeCoderRarity.Rare, CoderArchetype.SeniorArchitect, new Color32(163,43,64,255), new Color32(251,177,66,255), 175, "vc_9"),
            new VibeCoderSpeciesDef("framework", "Маг 40 Фреймворков", VibeCoderRarity.Epic, CoderArchetype.CryptoBro, new Color32(42,88,204,255), new Color32(249,197,76,255), 260, "vc_10"),
            new VibeCoderSpeciesDef("no-commits", "Дзен-Сеньор Без Коммитов", VibeCoderRarity.Legendary, CoderArchetype.SeniorArchitect, new Color32(48,49,60,255), new Color32(247,173,65,255), 450, "vc_11")
        };

        [Header("Floor 1 Live State")]
        public GameScreen CurrentScreen = GameScreen.MainMenu;
        public GameScreen PreviousScreen = GameScreen.MainMenu;

        [Header("Economy & Meters")]
        public int Cash = 0;
        public float TechDebt = 12f;
        public float ProdStability = 100f;
        public float SecurityLevel = 0f;
        public float StylePoints { get; private set; }
        public float StyleMultiplier { get; private set; } = 1f;
        public string StyleRank => StylePoints>=290?"S+":StylePoints>=200?"S":StylePoints>=128?"A":StylePoints>=72?"B":StylePoints>=32?"C":"D";
        private float _comboFuse;
        private int _streak;
        private DamageKind _lastFinish;

        public void RegisterFinish(DamageKind weapon,bool bait)
        {
            float points=0, bonus=0;
            if(weapon==DamageKind.SolderingIron || weapon==DamageKind.Electric) {points+=44;bonus+=.60f;}
            if(bait) {points+=30;bonus+=.40f;}
            if(_comboFuse>0 && weapon!=_lastFinish) {points+=22;bonus+=.25f;}
            _streak=_comboFuse>0?_streak+1:1;
            if(_streak>=2)
            {
                points+=26+_streak*6;
                bonus+=Mathf.Min(.6f,.2f+.1f*(_streak-2));
            }
            StylePoints=Mathf.Clamp(StylePoints+points,12,420);
            StyleMultiplier=Mathf.Min(5,StyleMultiplier+bonus);
            _comboFuse=9.5f;
            _lastFinish=weapon;
        }


        [Header("Inventory & Equipment")]
        public int CoffeeCharges = 2;
        public int MaxCoffeeCharges = 3;
        public int BaitStock = 1;
        public int PocketFrogCount = 0;
        public int PocketFrogValue = 0;
        public bool HasElevatorKeycard = false;
        public bool ElevatorRepaired = false;

        public bool BossDefeated = false;
        public bool BossEscapedPursuit = false;
        public bool IsFloor2Unlocked = false;
        public AgentVerdict Verdict = AgentVerdict.Pending;
        public OnboardingStep Onboarding = OnboardingStep.TalkToVeronika;

        [Header("Weapons, Upgrades & Skins")]
        public int OwnedWeaponsMask = (1 << (int)WeaponType.BareHands) | (1 << (int)WeaponType.Belt);
        public int OwnedUpgradesMask = 0;
        public int[] WeaponSkinMasks = new int[7];
        public int[] EquippedWeaponSkins = new int[7];

        [Header("Counters & Active Systems")]
        public int TotalCodersSoldToHr = 0;
        public int SeatedCodersCount = 0;
        public int ShinyCodersCaught = 0;
        public int LastCashGainAmount = 0;
        public float LastCashGainTime = -99f;
        public int LastKnockoutFine = 0;
        public float ShiftTimer = 0f;
        public int CurrentFloor = 1;
        public int ActiveContractIndex = -1;
        public float ActiveContractTimer = 0f;
        public bool HasStartedShift = false;
        public bool FreeWifiBaitActive = false;
        public float FreeWifiBaitTimer = 0f;
        public Vector3 ActiveBaitPosition = new Vector3(-12.4f, 0f, 7.7f);
        public string LastTarotVerdict = string.Empty;
        public SlotRouletteState Slot = new SlotRouletteState();

        public float CashMultiplier => 1f + SeatedCodersCount * 0.10f;

        public MonoBehaviour CarriedCoder { get; set; }

        public event Action<GameScreen> OnScreenChanged;
        public event Action OnEconomyChanged;
        public event Action<int,int> OnContractPaid;
        public event Action<int,string> OnCashEarned;
        public event Action<string, float> OnBannerRequested;
        public event Action<string, float> OnBannerQueued;
        public int StoryBeatsMask { get; set; }

        public bool TryTriggerStoryBeat(int bitMask, string line, float duration = 4.2f, bool queue = true)
        {
            if ((StoryBeatsMask & bitMask) != 0) return false;
            StoryBeatsMask |= bitMask;
            if (queue) QueueBanner(line, duration);
            else RequestBanner(line, duration);
            return true;
        }

        public void QueueBanner(string text, float duration = 3.8f)
        {
            if (string.IsNullOrEmpty(text)) return;
            if (OnBannerQueued != null) OnBannerQueued.Invoke(text, duration);
            else OnBannerRequested?.Invoke(text, duration);
        }

        public void QueueDialogue(params (string text, float duration)[] lines)
        {
            if (lines == null || lines.Length == 0) return;
            RequestBanner(lines[0].text, lines[0].duration);
            for (int i = 1; i < lines.Length; i++)
            {
                QueueBanner(lines[i].text, lines[i].duration);
            }
        }
        public event Action<OnboardingStep> OnOnboardingChanged;
        public event Action<WeaponType> OnWeaponUnlocked;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LocalizationDB.EnsureInitialized();
            GameAppearance.LoadFromDisk();
        }

        private System.Collections.IEnumerator Start()
        {
            // All scene components finish Start before snapshots restore weapons, audio and actors.
            yield return null;
            if (GameSaveSystem.ApplyPendingLoad()) yield break;
            if (_newShiftAfterReload.HasValue)
            {
                bool skipIntro = _newShiftAfterReload.Value;
                _newShiftAfterReload = null;
                HasStartedShift = false;
                StartNewShift(skipIntro);
                yield break;
            }
            SetScreen(CurrentScreen, true);
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            if (CurrentScreen != GameScreen.Playing) return;

            float dt = Time.deltaTime;
            ShiftTimer += dt;

            if(_comboFuse>0 && (_comboFuse=Mathf.Max(0,_comboFuse-dt))==0)
            {
                StylePoints=0; StyleMultiplier=1; _streak=0;
            }
            // AFK passive income exploit disabled: Open-Space seating grants a one-time $75 bonus
            // plus a permanent +10% CashMultiplier on active bounties & contracts instead.
            ProdStability = 100f;
            TechDebt = Mathf.Max(0f, TechDebt - dt * 0.5f);

            if (FreeWifiBaitActive)
            {
                FreeWifiBaitTimer -= dt;
                if (FreeWifiBaitTimer <= 0f)
                {
                    FreeWifiBaitActive = false;
                    FreeWifiBaitTimer = 0f;
                }
            }

            if (ActiveContractIndex >= 0)
            {
                ActiveContractTimer -= dt;
                if(ActiveContractIndex==3 && InDefenseZone) DefenseElapsed+=dt;
                if (ActiveContractIndex == 3 && DefenseElapsed >= 45f)
                    CompleteContract();
                else if (ActiveContractTimer <= 0f)
                {
                    ActiveContractIndex = -1;
                    RequestBanner(LocalizationDB.T("Срок контракта истёк.", "Contract timer expired."), 3.2f);
                }
            }
        }

        public bool MetVeronika { get; set; }
        public int SlackingCount { get; set; }
        public int TotalEarned { get; private set; }
        public int CompletedContracts { get; private set; }
        public int CompletedMask { get; private set; }
        public bool InOutage => ProdStability < 35f;
        public bool WestUnlocked => MetVeronika && (HasWeapon(WeaponType.CaptureNet) || Onboarding >= OnboardingStep.ActivateBait);
        public bool EastUnlocked => Onboarding >= OnboardingStep.SeatFirstGalley || TotalCodersSoldToHr > 0 || SeatedCodersCount > 0;
        public bool NorthUnlocked => HasSolderingIron && HasElevatorKeycard;
        private int _earnedAtAcceptance;
        [Serializable]
        public sealed class ContractSaveState
        {
            public int TotalEarned, CompletedContracts, CompletedMask, EarnedAtAcceptance;
            public int ActiveIndex = -1;
            public float Remaining, DefenseElapsed;
        }

        public ContractSaveState CaptureContracts() => new ContractSaveState
        {
            TotalEarned = TotalEarned, CompletedContracts = CompletedContracts, CompletedMask = CompletedMask,
            EarnedAtAcceptance = _earnedAtAcceptance, ActiveIndex = ActiveContractIndex,
            Remaining = ActiveContractTimer, DefenseElapsed = DefenseElapsed
        };

        public void RestoreContracts(ContractSaveState saved)
        {
            TotalEarned = Mathf.Max(0, saved?.TotalEarned ?? Cash);
            CompletedMask = (saved?.CompletedMask ?? 0) & ((1 << Contracts.Length) - 1);
            CompletedContracts = Mathf.Clamp(saved?.CompletedContracts ?? 0, 0, Contracts.Length);
            _earnedAtAcceptance = Mathf.Clamp(saved?.EarnedAtAcceptance ?? TotalEarned, 0, TotalEarned);
            ActiveContractIndex = saved == null ? -1 : Mathf.Clamp(saved.ActiveIndex, -1, Contracts.Length - 1);
            if (ActiveContractIndex >= 0 && (CompletedMask & (1 << ActiveContractIndex)) != 0) ActiveContractIndex = -1;
            ActiveContractTimer = Mathf.Max(0f, saved?.Remaining ?? 0f);
            DefenseElapsed = Mathf.Clamp(saved?.DefenseElapsed ?? 0f, 0f, 45f);
        }
        public float DefenseElapsed { get; private set; }
        public bool InDefenseZone
        {
            get
            {
                var player=HowToVibeCoder.Player.PlayerFPSController.Instance;
                if (!player) return false;
                Vector3 p=player.transform.position;
                return p.x<-9.6f && p.x>-26 && p.z>-3 && p.z<16;
            }
        }

        // Shared read-only eligibility. Keep acceptance and board controls on one rule.
        public bool CanAcceptContract(int index)
        {
            return index >= 0 && index < Contracts.Length && ActiveContractIndex < 0 &&
                (CompletedMask & (1 << index)) == 0 && !(index == 4 && ElevatorRepaired);
        }

        public bool AcceptContract(int index)
        {
            if (!CanAcceptContract(index)) return false;
            ActiveContractIndex = index;
            if(index==3) DefenseElapsed=0;
            ActiveContractTimer = Contracts[index].DurationSeconds;
            _earnedAtAcceptance = TotalEarned;
            RequestBanner(LocalizationDB.FormatT("Контракт принят: {0}", "Contract accepted: {0}", LocalizationDB.Tr(Contracts[index].TitleRu)));
            CheckCashObjective();
            return true;
        }

        private void CheckCashObjective()
        {
            if ((ActiveContractIndex == 0 && SeatedCodersCount >= 2 && Cash >= 450) ||
                (ActiveContractIndex == 2 && TotalEarned - _earnedAtAcceptance >= 400)) CompleteContract();
        }

        public void OnCoderHandled(VibeCoderSpeciesDef species, bool sold)
        {
            FloorThreatDirector.Instance?.FieldWork();
            bool rare = species.Rarity != VibeCoderRarity.Common && species.Rarity != VibeCoderRarity.Uncommon;
            if ((ActiveContractIndex == 1 && rare && SecurityLevel < 45) ||
                (ActiveContractIndex == 2 && sold && species.Archetype == CoderArchetype.CryptoBro)) CompleteContract();
            if (sold) SecurityLevel = Mathf.Min(100, SecurityLevel + 12);
            CheckCashObjective();
        }

        public void OnElevatorRepair()
        {
            ElevatorRepaired = true;
            if (ActiveContractIndex == 4) CompleteContract();
        }

        public void FailDefense()
        {
            if (ActiveContractIndex != 3) return;
            ActiveContractIndex = -1;
            RequestBanner(LocalizationDB.T("Оборона сорвана. Контракт можно взять повторно.", "Defense failed. You can accept the contract again."));
        }

        private void CompleteContract()
        {
            int index = ActiveContractIndex;
            ActiveContractIndex = -1;
            CompletedMask |= 1 << index;
            CompletedContracts++;
            if (index == 3) SecurityLevel = Mathf.Min(100, SecurityLevel + 18);
            int reward = Mathf.RoundToInt(Contracts[index].BaseReward * CashMultiplier);
            AddCash(reward, LocalizationDB.FormatT("Контракт выполнен: {0}", "Contract completed: {0}", LocalizationDB.Tr(Contracts[index].TitleRu)));
            OnContractPaid?.Invoke(index, reward);
            StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 1);
        }

        public string ContractProgress()
        {
            if (ActiveContractIndex < 0) return "";
            string progress = ActiveContractIndex switch
            {
                0 => LocalizationDB.FormatT("Столы {0}/2   Касса ${1}/450", "Desks {0}/2   Cash ${1}/450", SeatedCodersCount, Cash),
                1 => LocalizationDB.FormatT("Кадр Rare+ при СБ <45   СБ {0:0}", "Rare+ coder at SEC <45   SEC {0:0}", SecurityLevel),
                2 => LocalizationDB.FormatT("Крипто-бро или доход ${0}/400", "Crypto-Bro or earn ${0}/400", TotalEarned - _earnedAtAcceptance),
                3 => InDefenseZone
                    ? LocalizationDB.FormatT("Оборона {0:0}/45 с", "Defense {0:0}/45s", DefenseElapsed)
                    : LocalizationDB.T("Иди к столам западного крыла", "Head to the West Wing desks"),
                _ => LocalizationDB.T("Перепаять северный щиток", "Solder the North Elevator panel")
            };
            return LocalizationDB.FormatT("{0}: {1}   {2} с", "{0}: {1}   {2}s",
                LocalizationDB.Tr(Contracts[ActiveContractIndex].TitleRu), progress, Mathf.CeilToInt(ActiveContractTimer));
        }

        public bool HasWeapon(WeaponType w) => (OwnedWeaponsMask & (1 << (int)w)) != 0;
        public bool HasSolderingIron => HasWeapon(WeaponType.SolderingIron);
        public bool HasUpgrade(Sidegrade s) => (OwnedUpgradesMask & (1 << (int)s)) != 0;
        public Sidegrade GetUpgradeSidegrade(int catalogIndex) =>
            catalogIndex >= 0 && catalogIndex < UpgradeOrder.Length ? UpgradeOrder[catalogIndex] : Sidegrade.Salt;
        public bool HasUpgradeAtIndex(int catalogIndex) =>
            catalogIndex >= 0 && catalogIndex < UpgradeOrder.Length && HasUpgrade(UpgradeOrder[catalogIndex]);
        public bool HasWeaponSkin(WeaponType w, int skinId) => skinId == 0 || (skinId >= 1 && skinId <= 12 && (WeaponSkinMasks[(int)w] & (1 << skinId)) != 0);

        public int GetEffectivePrice(GearDef gear)
        {
            return gear.Price;
        }

        public int ScreenChangedFrame { get; private set; } = -1;

        public void SetScreen(GameScreen next, bool force = false)
        {
            if (!force && CurrentScreen == next) return;
            PreviousScreen = CurrentScreen;
            CurrentScreen = next;
            ScreenChangedFrame = Time.frameCount;

            bool gameplayActive = next == GameScreen.Playing;
            Cursor.lockState = gameplayActive ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !gameplayActive;
            Time.timeScale = (next == GameScreen.Pause) ? 0f : 1f;

            OnScreenChanged?.Invoke(next);
        }

        private static bool? _newShiftAfterReload;

        public void StartNewShift(bool skipIntroComic = false)
        {
            if (HasStartedShift || CurrentFloor != 1)
            {
                GameSaveSystem.CancelPendingLoad();
                _newShiftAfterReload = skipIntroComic;
                Time.timeScale = 1f;
                UnityEngine.SceneManagement.SceneManager.LoadScene("Floor1_Entropic");
                return;
            }
            HasStartedShift = true;
            ShiftTimer = 0f;
            HowToVibeCoder.Player.PlayerFPSController.Instance?.TeleportToEntranceSpawn();
            SetScreen(skipIntroComic ? GameScreen.Playing : GameScreen.Eyecatch);
        }

        public void AddCash(int amount, string reason = null)
        {
            if (amount == 0) return;
            Cash = Mathf.Max(0, Cash + amount);
            TotalEarned += Mathf.Max(0, amount);
            if (amount > 0)
            {
                LastCashGainAmount = amount;
                LastCashGainTime = Time.unscaledTime;
                OnCashEarned?.Invoke(amount, reason);
            }
            CheckCashObjective();
            if (!string.IsNullOrEmpty(reason))
            {
                RequestBanner($"+${amount} — {reason}", 2.8f);
            }
            OnEconomyChanged?.Invoke();
        }

        public bool TrySpendCash(int amount)
        {
            if (Cash < amount) return false;
            Cash -= amount;
            OnEconomyChanged?.Invoke();
            return true;
        }

        public bool TryBuyWeapon(int catalogIndex)
        {
            if (catalogIndex < 0 || catalogIndex >= WeaponCatalog.Length) return false;
            WeaponType wt = WeaponOrder[catalogIndex];
            if (HasWeapon(wt)) return false;

            int price = GetEffectivePrice(WeaponCatalog[catalogIndex]);
            if (!TrySpendCash(price)) return false;

            OwnedWeaponsMask |= (1 << (int)wt);
            if (wt == WeaponType.CaptureNet)
            {
                BaitStock = Mathf.Max(BaitStock, 1);
                AdvanceOnboarding(OnboardingStep.ActivateBait);
            }
            OnWeaponUnlocked?.Invoke(wt);
            OnEconomyChanged?.Invoke();
            RequestBanner(LocalizationDB.FormatT("Куплено: {0}", "Purchased: {0}", LocalizationDB.Tr(WeaponCatalog[catalogIndex].TitleRu)), 2.6f);
            if (wt == WeaponType.SolderingIron)
            {
                TryTriggerStoryBeat(1 << 4, LocalizationDB.T(
                    "Герой: Паяльник в кармане! Старый добрый аргумент — и щиток лифта вскроет, и щит босса прожжёт.",
                    "Hero: Soldering iron secured! Good old argument — opens the lift panel and melts boss shields.",
                    "主角：电烙铁到手！老派硬道理——既能焊电梯面板，又能烧穿 Boss 护盾。"), 4.2f, queue: true);
                if (HasElevatorKeycard)
                {
                    TryTriggerStoryBeat(1 << 5, LocalizationDB.T(
                        "Вероника: Шлюз СБ щёлкнул — Техчасть на севере открыта! Дуй к лифту паять щиток, только осторожнее с ИИ-Агентом!",
                        "Veronika: Security airlock unlocked — North Tech Section is open! Solder the elevator panel, and watch out for the AI Agent!",
                        "维罗妮卡：安保气闸开了——北侧技术区已解锁！快去焊电梯面板，小心 AI 特工！"), 4.8f, queue: true);
                }
            }
            return true;
        }

        public bool TryBuyKeycard()
        {
            if (HasElevatorKeycard) return false;
            if (!TrySpendCash(ElevatorKeycardDef.Price)) return false;
            HasElevatorKeycard = true;
            OnEconomyChanged?.Invoke();
            if (HasSolderingIron)
            {
                TryTriggerStoryBeat(1 << 5, LocalizationDB.T(
                    "Вероника: Пропуск СБ прошит, шлюз Техчасти открыт! Беги к северному лифту паять щиток — там сидит тот, кто вырубил этаж!",
                    "Veronika: Security Pass flashed — Tech Section airlock is open! Sprint to the North Elevator and solder the panel!",
                    "维罗妮卡：门禁卡已刷好，技术区气闸已开！冲去北电梯焊控制箱吧！"), 4.8f, queue: false);
            }
            else
            {
                RequestBanner(LocalizationDB.T(
                    "Герой: Пропуск СБ в кармане! Осталось взять Паяльник за $90 — и вскрываем Техчасть.",
                    "Hero: Security Pass in pocket! Grab the $90 Soldering Iron and we're breaking into Tech Section."), 4.0f);
            }
            return true;
        }

        public bool TryBuyUpgrade(int index)
        {
            if (index < 0 || index >= UpgradeCatalog.Length || index >= UpgradeOrder.Length) return false;
            Sidegrade s = UpgradeOrder[index];
            if (HasUpgrade(s)) return false;
            int price = GetEffectivePrice(UpgradeCatalog[index]);
            if (!TrySpendCash(price)) return false;
            OwnedUpgradesMask |= (1 << (int)s);
            OnEconomyChanged?.Invoke();
            RequestBanner(LocalizationDB.FormatT("Установлен апгрейд: {0}", "Upgrade installed: {0}", LocalizationDB.Tr(UpgradeCatalog[index].TitleRu)), 3.0f);
            return true;
        }

        public void UnlockWeaponSkin(WeaponType w, int skinId)
        {
            if (skinId < 1 || skinId > 12) return;
            WeaponSkinMasks[(int)w] |= (1 << skinId);
            OnEconomyChanged?.Invoke();
        }

        public void EquipWeaponSkin(WeaponType w, int skinId)
        {
            if (!HasWeaponSkin(w, skinId)) return;
            EquippedWeaponSkins[(int)w] = skinId;
            OnEconomyChanged?.Invoke();
        }

        public void AddPocketFrog(int dollarValue)
        {
            PocketFrogCount++;
            PocketFrogValue += Mathf.Max(1, dollarValue);
            if (Onboarding == OnboardingStep.CatchFrogs) AdvanceOnboarding(OnboardingStep.DepositFrogs);
            TryTriggerStoryBeat(1 << 0, LocalizationDB.T(
                "Герой: Опа, жирный жабыч! Прыгает как баг в пятницу — сдам в Баг-трекер на ресепшене за кэш!",
                "Hero: Nice, caught a chunky bug-frog! Jumping like a Friday prod bug — turning it in at the Bug Tracker for cash!",
                "主角：哈，抓到一只肥蛤蟆！蹦得像周五生产环境的 Bug——拿到前台 Bug 追踪器换现金！"), 4.0f, queue: false);
            OnEconomyChanged?.Invoke();
        }

        public int PocketFrogPayout => PocketFrogValue + (PocketFrogCount >= 3 ? 45 : 0);

        public int DepositPocketFrogs()
        {
            if (PocketFrogCount <= 0) return 0;
            FloorThreatDirector.Instance?.FieldWork();
            int payout = PocketFrogPayout;
            int count = PocketFrogCount;
            PocketFrogCount = 0;
            PocketFrogValue = 0;
            AddCash(payout, LocalizationDB.FormatT("Сдано жабычей: {0}", "Bug-frogs deposited: {0}", count));
            TryTriggerStoryBeat(1 << 1, LocalizationDB.T(
                "Герой: Неплохой навар с жабычей! Хватаю Сачок за $15 — или сразу иду трясти вайб-кодеров в опенспейсе.",
                "Hero: Solid cash from those bug-frogs! Time to grab the $15 Net or hunt Vibe Coders in the open space."), 4.2f, queue: true);
            if (Onboarding <= OnboardingStep.DepositFrogs) AdvanceOnboarding(OnboardingStep.BuyNet);
            return payout;
        }

        public void AdvanceOnboarding(OnboardingStep step)
        {
            if (step <= Onboarding) return;
            Onboarding = step;
            OnOnboardingChanged?.Invoke(step);
        }

        public void ApplyBossVerdict(AgentVerdict verdict)
        {
            if (verdict == AgentVerdict.Pending) return;
            if (Verdict != AgentVerdict.Pending)
            {
                IsFloor2Unlocked = true;
                SetScreen(GameScreen.Victory);
                return;
            }
            if (!BossDefeated && !BossEscapedPursuit) return;
            Verdict = verdict;
            IsFloor2Unlocked = true;
            if (verdict == AgentVerdict.Contained)
            {
                AddCash(1500, LocalizationDB.T("Протокол контейнирования", "Containment protocol"));
                TryTriggerStoryBeat(1 << 7, LocalizationDB.T(
                    "Герой: В банку его, под замок! +$1500 премии — лифт наш, едем на 2-й этаж!",
                    "Hero: Sealed in the vault! +$1500 bonus — lift is ours, heading up to Floor 2!"), 4.6f, queue: false);
            }
            else if (verdict == AgentVerdict.Released)
            {
                SecurityLevel = 0f;
                AddCash(900, LocalizationDB.T("Тревога СБ сброшена", "Security alert wiped"));
                TryTriggerStoryBeat(1 << 7, LocalizationDB.T(
                    "Герой: Отпустил железного — зато СБ обнулил и +$900 накинул. Посмотрим, где всплывёт на 2-м этаже!",
                    "Hero: Let the tin can loose — wiped security alert and pocketed +$900. See you on Floor 2!"), 4.6f, queue: false);
            }
            SetScreen(GameScreen.Victory);
        }

        public void RequestBanner(string text, float duration = 3.2f)
        {
            if (!string.IsNullOrEmpty(text))
            {
                OnBannerRequested?.Invoke(text, duration);
            }
        }

        public string GetCurrentObjectiveText()
        {
            if (CurrentFloor > 1 && CampaignHud.Source != null) return CampaignHud.Source.ObjectiveText;
            if (IsFloor2Unlocked)
                return LocalizationDB.T("2-й этаж разблокирован — смена закрыта", "Floor 2 unlocked — shift complete", "2 楼已解锁——班次完成");
            if (BossDefeated)
                return LocalizationDB.T("Выбери вердикт для ИИ-Агента v0.1 у Северного лифта", "Choose a verdict for AI Agent v0.1 at North Elevator", "在北电梯为 AI 特工 v0.1 做出裁决");
            if (ActiveContractIndex >= 0) return ContractProgress();
            if (!MetVeronika)
                return LocalizationDB.T("Поднимись на 1-й этаж и поговори с Вероникой на ресепшене [E]", "Climb to Floor 1 & talk to Veronika at reception [E]", "上到 1 楼并在前台与维罗妮卡交谈 [E]");
            if (HasElevatorKeycard && HasSolderingIron && !ElevatorRepaired)
                return LocalizationDB.T("Зайди в Техчасть (Север) и спаяй щиток лифта [E]", "Enter Tech Section (North) & solder the elevator panel [E]", "进入北侧技术区并焊接电梯控制箱 [E]");
            if (!HasSolderingIron)
                return LocalizationDB.T("Лови жабычей и кодеров / бери контракты — купи Паяльник ($90) и Пропуск СБ ($1000)", "Catch bug-frogs & coders / run contracts — buy Soldering Iron ($90) & Security Pass ($1000)", "抓蛤蟆与程序员 / 接合约——购买电烙铁 ($90) 与安保门禁卡 ($1000)");
            if (!HasElevatorKeycard)
                return LocalizationDB.T("Сдай кодеров Веронике или закрой контракт — купи Пропуск СБ ($1000)", "Turn in coders to Veronika or finish a contract — buy Security Pass ($1000)", "将程序员交给维罗妮卡或完成合约——购买安保门禁卡 ($1000)");
            return LocalizationDB.T("Одолей ИИ-Агента v0.1 или прорвись в лифт на 2-й этаж!", "Defeat AI Agent v0.1 or break into the elevator to Floor 2!", "击败 AI 特工 v0.1 或冲进电梯前往 2 楼！");
        }
    }
}
