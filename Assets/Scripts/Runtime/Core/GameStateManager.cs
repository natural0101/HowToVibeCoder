using System;
using System.Collections.Generic;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Progression;
using HowToVibeCoder.Soul;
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
        CoopLobby,
        Dispatch
    }

    internal enum WifiBaitOrigin { Unknown, Desk, Portable }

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
        public string ConsolationRewardLabel = string.Empty;

        // A coupon is a second chance, not another cash purchase. Snapshot
        // what was actually handed out, so a locale change cannot pay again.
        private enum Source { Hire, Purchase, Coupon }
        private enum ReceiptItem { None, Coffee, Bait, Full }
        private Source _source;
        private ReceiptItem _receiptItem;
        private bool _couponGranted, _lucky, _walletFull, _bonusPaid;
        private int _baseAward, _hrBonus;

        internal bool Duplicate => _receiptItem != ReceiptItem.None;
        internal string CurrentReceiptCaption
        {
            get
            {
                string text = _receiptItem switch
                {
                    ReceiptItem.Coffee => LocalizationDB.T("+1 кофе", "+1 coffee", "咖啡 +1"),
                    ReceiptItem.Bait => LocalizationDB.T("+1 приманка Wi-Fi", "+1 Wi-Fi bait", "Wi-Fi 诱饵 +1"),
                    ReceiptItem.Full => LocalizationDB.T("Запас полон", "Stock full", "库存已满"),
                    _ => string.Empty
                };
                if (_couponGranted) text = LocalizationDB.T("+1 купон, ", "+1 coupon, ", "兑换券 +1，") + text;
                if (_lucky) text += LocalizationDB.T("  Дискета: ×2", "  Floppy: ×2", "  软盘：×2");
                if (_hrBonus > 0) text += (Duplicate ? "  " : "") +
                    LocalizationDB.T("Бонус HR: +$", "HR bonus: +$", "人事奖励：+$") + _hrBonus;
                if (_walletFull) text += LocalizationDB.T("  Касса полна", "  Wallet full", "  钱包已满");
                return text.TrimStart();
            }
        }

        // Separate 25% chance from the shiny hire, whether or not its
        // design is new. The first draw may itself have doubled the award.
        internal void CreditHireBonus(GameStateManager game, int bounty)
        {
            if (_source != Source.Hire || !Active || _bonusPaid) return;
            _bonusPaid = true;
            int bonus = Duplicate ? _baseAward : Mathf.Max(25, bounty);
            _hrBonus = game.ReportCredit(bonus);
            _walletFull |= bonus > _hrBonus;
            ConsolationRewardLabel = CurrentReceiptCaption;
            game.PayReport(bonus, LocalizationDB.T("Дискета: премия HR", "Floppy: HR bonus", "软盘：人事奖励"));
        }

        public int[] TicketWeaponRows = new int[40];
        public int[] TicketSkinIds = new int[40];

        public bool Revealed => Elapsed >= SpinDuration;
        public float RevealAge => Mathf.Max(0f, Elapsed - SpinDuration);

        public float Position => WinnerIndex * (1f - Mathf.Exp(-5f * Mathf.Clamp01(Elapsed / SpinDuration))) / (1f - Mathf.Exp(-5f));
        public int PrizeWeaponRow => TicketWeaponRows[WinnerIndex];
        public int PrizeSkinId => TicketSkinIds[WinnerIndex];

        public void StartRoll(GameStateManager gsm, VibeCoderRarity rarity) => Draw(gsm, rarity, Source.Hire);

        internal void StartShopRoll(GameStateManager gsm, bool coupon) =>
            Draw(gsm, VibeCoderRarity.Rare, coupon ? Source.Coupon : Source.Purchase);

        private void Draw(GameStateManager gsm, VibeCoderRarity rarity, Source source)
        {
            _source = source;
            _receiptItem = ReceiptItem.None;
            _couponGranted = _lucky = _walletFull = _bonusPaid = false;
            _baseAward = _hrBonus = Cashback = 0;
            ConsolationRewardLabel = string.Empty;
            Elapsed = 0f;
            Active = true;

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
            if (gsm.HasWeaponSkin(wt, skin) &&
                HubDecorProgression.Instance != null &&
                HubDecorProgression.Instance.TryConsumeFreeSlotReroll())
            {
                // Free 777 reroll from "Entropic" Neon Sign: re-spin once for a fresh chance at an unowned skin.
                for (int attempt = 0; attempt < 6; attempt++)
                {
                    int reroll = UnityEngine.Random.Range(0, 100);
                    int reTier = rarity switch
                    {
                        VibeCoderRarity.Legendary or VibeCoderRarity.Elite => reroll < 32 ? 2 : 3,
                        VibeCoderRarity.Epic => reroll < 70 ? 2 : 3,
                        VibeCoderRarity.Rare => reroll < 58 ? 1 : (reroll < 88 ? 2 : 3),
                        _ => reroll < 54 ? 0 : (reroll < 84 ? 1 : (reroll < 96 ? 2 : 3))
                    };
                    int reRow = UnityEngine.Random.Range(0, 5);
                    int reSkin = 1 + 3 * reTier + UnityEngine.Random.Range(0, 3);
                    WeaponType reWt = GameStateManager.WeaponOrder[reRow];
                    row = reRow;
                    skin = reSkin;
                    wt = reWt;
                    if (!gsm.HasWeaponSkin(wt, skin)) break;
                }
                TicketWeaponRows[WinnerIndex] = row;
                TicketSkinIds[WinnerIndex] = skin;
            }

            if (!gsm.HasWeaponSkin(wt, skin))
            {
                gsm.UnlockWeaponSkin(wt, skin);
                return;
            }

            if (source != Source.Coupon)
            {
                _baseAward = UnityEngine.Random.Range(45, 111);
                if ((gsm.GetActivePassiveStats().BadgeFlags & BadgeSpecialFlags.Lucky777DoubleChance) != 0)
                {
                    _lucky = UnityEngine.Random.value < 0.25f;
                    if (_lucky)
                    {
                        _baseAward *= 2;
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.95f, 1.2f);
                    }
                    else StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.85f, 0.52f);
                }
                Cashback = gsm.ReportCredit(_baseAward);
                _walletFull = Cashback < _baseAward;
                _couponGranted = gsm.SlotCoupons < int.MaxValue;
                if (_couponGranted) gsm.SlotCoupons++;
            }

            if (gsm.CoffeeCharges < gsm.MaxCoffeeCharges)
            {
                gsm.CoffeeCharges++;
                _receiptItem = ReceiptItem.Coffee;
            }
            else if (gsm.BaitStock < int.MaxValue)
            {
                gsm.BaitStock++;
                _receiptItem = ReceiptItem.Bait;
            }
            else _receiptItem = ReceiptItem.Full;

            ConsolationRewardLabel = CurrentReceiptCaption;
            if (source == Source.Hire)
                gsm.PayReport(_baseAward, LocalizationDB.T("Бонус за сияющего", "Shiny bonus", "闪光程序员奖励"));
            else if (source == Source.Purchase)
                gsm.CreditRefund(_baseAward, LocalizationDB.T("За повторный скин", "Duplicate refund", "重复皮肤退款"));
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
            new GearDef("Сачок-ловушка", "Лови кодеров с близкого расстояния. Несколько взмахов оглушат стажёра.", 15),
            new GearDef("Ремень 90-х", "Урон 24. Ломает выдержку вайб-кодеров под NDA", 0),
            new GearDef("Паяльник 90-х", "Урон 42. Пробивает броню и чинит щиток Северного лифта", 90, true),
            new GearDef("Микро-Узи 90-х", "Урон 18/выстр. Плавит щиты босса и рейды СБ", 280),
            new GearDef("Обрез 12-го калибра", "Урон 120. Дуплет по элите, Пятнице и ядру босса", 520)
        };

        public static readonly GearDef ElevatorKeycardDef = new GearDef(
            "Ключ-карта СБ (2-й этаж)",
            "Вероника перепрошьёт дубликат пропуска СБ для Северного лифта (Чип Гуру даёт скидку 50%)",
            EconomyProgressionConfig.KeycardBasePrice,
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
            "Заводской", "Офисный Камуфляж", "Кобальт 1995", "Терракота 1995",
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
            new ContractDef("MVP до обеда", "Двое за столами и $450 заработка за смену", 150, 220),
            new ContractDef("Тихий найм", "При СБ ниже 45 сдай или посади кодера Rare+", 120, 300),
            new ContractDef("Финтех-спринт", "Сдай Крипто-Бро или заработай ещё $400", 100, 240),
            new ContractDef("Релиз в пятницу", "Набери 45 с у столов в западном крыле", 110, 360),
            new ContractDef("Ремонт лифта", "Перепаяй щиток Северного лифта", 180, 380)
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
        public int PersonalQuotaCash => EconomyProgressionConfig.ComputePersonalQuota(TotalEarned);
        public int SlotCoupons = 0;

        // Like cash, the floor allowance belongs to this shift, not the
        // open shop. A newly received room must not inherit personal spend.
        private int _floorSpinSpend;
        private bool _spentInTeam;
        internal int FloorSpinSpend
        {
            get => _spentInTeam == HasHostWorld ? _floorSpinSpend : 0;
            set
            {
                _spentInTeam = HasHostWorld;
                _floorSpinSpend = Mathf.Max(0, value);
            }
        }

        internal int CoopSpinAllowance =>
            Mathf.Max(0, (int)(((long)Cash + FloorSpinSpend) / 5L) - FloorSpinSpend);

        internal bool TrySpendForSpin(int cost)
        {
            if (cost <= 0 || Cash < cost) return false;
            // Publish the new limit together with the debit, including to
            // any listener that snapshots on the economy event.
            FloorSpinSpend = AddClamped(FloorSpinSpend, cost);
            return TrySpendCash(cost);
        }

        public float TechDebt = 12f;
        public float ProdStability = 100f;
        public float SecurityLevel = 0f;
        public float StylePoints { get; private set; }
        public float StyleMultiplier { get; private set; } = EconomyProgressionConfig.StyleMinMultiplier;
        public string StyleRank => StylePoints>=290?"S+":StylePoints>=200?"S":StylePoints>=128?"A":StylePoints>=72?"B":StylePoints>=32?"C":"D";
        public WeaponFreshnessTier CurrentWeaponFreshness { get; private set; } = WeaponFreshnessTier.Fresh;
        public float CurrentWeaponFreshnessMultiplier => EconomyProgressionConfig.GetFreshnessMultiplier(CurrentWeaponFreshness);
        public bool CodersAsleep => SeatedCodersCount > 0 && _afkTimer >= EconomyProgressionConfig.AntiAfkTimeoutSeconds;
        public float AfkTimer => _afkTimer;
        public int MicroGrantsIssued { get; private set; }
        public int CurrentShopGrant { get; private set; }

        private float _comboFuse;
        private int _streak;
        private DamageKind _lastFinish;
        private readonly Dictionary<DamageKind, int> _weaponFreshnessSteps = new Dictionary<DamageKind, int>();
        private float _afkTimer;
        private bool _afkBannerShown;
        private bool _p1OutageBannerShown;
        private string _outageNotice;
        private float _openSpaceIncomePerSec;
        private float _seatedTechDebtPerSec;
        private float _openSpaceCashBuffer;
        private float _microGrantCooldown;

        public AggregatedPassiveStats GetActivePassiveStats()
        {
            var prog = WeaponProgressionState.Instance;
            if (prog == null && Application.isPlaying)
                prog = WeaponProgressionState.EnsureInstance();

            if (prog == null)
            {
                return new AggregatedPassiveStats
                {
                    RewardMultiplier = 1f,
                    SecurityMultiplier = 1f,
                    TechDebtMultiplier = 1f,
                    DeskIncomeMultiplier = 1f,
                    ContractPayoutMultiplier = 1f,
                    CommonCoderCashMultiplier = 1f,
                    StylePointsMultiplier = 1f,
                    SynergyDamageMultiplier = 1f,
                    PanelRepairSpeedMultiplier = 1f,
                    CarrySpeedMultiplier = 1f,
                    StaminaMultiplier = 1f,
                    ConsumablePriceMultiplier = 1f,
                    ConsumableDurationMultiplier = 1f,
                    TurretDamageTakenMultiplier = 1f,
                    EliteHpMultiplier = 1f,
                    PagerCooldownMultiplier = 1f,
                    SoftWipeRetention = EconomyProgressionConfig.SoftWipeRetainRatio
                };
            }

            bool hasTeammateOrDroneNearby = false;
            var player = HowToVibeCoder.Player.PlayerFPSController.Instance;
            if (player != null)
            {
                Vector3 pPos = player.transform.position;
                if (InternDroneCompanion.Instance != null &&
                    Vector3.Distance(pPos, InternDroneCompanion.Instance.transform.position) <= 10f)
                {
                    hasTeammateOrDroneNearby = true;
                }
                else if (LanCoopSession.Instance != null && LanCoopSession.Instance.ConnectedPlayerCount > 1)
                {
                    var partners = FindObjectsByType<RemotePartnerAvatar>(FindObjectsSortMode.None);
                    for (int i = 0; i < partners.Length; i++)
                    {
                        if (partners[i] != null && Vector3.Distance(pPos, partners[i].transform.position) <= 10f)
                        {
                            hasTeammateOrDroneNearby = true;
                            break;
                        }
                    }
                }
            }

            bool isHighStyleRank = StylePoints >= 200f;
            bool isFinalThreeMinutes = ShiftTimer >= 420f
                || (ActiveContractIndex >= 0 && ActiveContractTimer <= 180f)
                || ElevatorRepaired
                || BossDefeated;

            return prog.GetAggregatedPassiveStats(hasTeammateOrDroneNearby, isHighStyleRank, isFinalThreeMinutes);
        }

        public WeaponFreshnessTier GetWeaponFreshness(DamageKind weapon)
        {
            if (!_weaponFreshnessSteps.TryGetValue(weapon, out int step))
            {
                return WeaponFreshnessTier.Fresh;
            }
            return (WeaponFreshnessTier)Mathf.Clamp(step, 0, (int)WeaponFreshnessTier.Fresh);
        }

        public float GetWeaponFreshnessMultiplier(DamageKind weapon) =>
            EconomyProgressionConfig.GetFreshnessMultiplier(GetWeaponFreshness(weapon));

        public void NotifyPlayerActivity()
        {
            _afkTimer = 0f;
            if (_afkBannerShown)
            {
                _afkBannerShown = false;
                RequestBanner(LocalizationDB.T("Кодеры в Опенспейсе проснулись и вернулись к задачам.", "Open-Space coders woke up and resumed work.", "开放办公区的程序员醒了，开始继续工作。"), 2.4f);
            }
        }

        // Quote the live HR payout without turning in a coder, advancing a contract
        // or rolling the shiny bonus. Keep the same rounding points at both ends.
        internal int HrOffer(VibeCoderNPC coder)
        {
            var spec = coder.Species;
            int bounty = spec.Bounty;
            if (coder.IsShiny)
                bounty = Mathf.RoundToInt(bounty * EconomyProgressionConfig.ShinyBountyMultiplier);
            if (HasUpgrade(Sidegrade.NetPro90s))
                bounty = Mathf.RoundToInt(bounty * 1.35f);
            if (spec.Rarity == VibeCoderRarity.Common)
            {
                var stats = WeaponProgressionState.EnsureInstance().GetAggregatedPassiveStats();
                bounty = Mathf.Max(1, Mathf.RoundToInt(bounty * stats.CommonCoderCashMultiplier));
            }
            return ComputeActivePayout(bounty, includeOpenSpace: true);
        }

        public int ComputeActivePayout(int baseAmount, bool includeOpenSpace = true, bool isCommonCoder = false)
        {
            if (baseAmount <= 0) return 0;
            // F2–F4 directors already include the unconditional pact bonus in their department payouts.
            var departmentProgress = CurrentFloor > 1 && !includeOpenSpace ? WeaponProgressionState.Instance : null;
            var passives = GetActivePassiveStats();
            float mult = EconomyProgressionConfig.ComputeActivePayoutMultiplier(
                StyleMultiplier,
                includeOpenSpace ? SeatedCodersCount : 0,
                InOutage);
            mult *= passives.RewardMultiplier;
            if (departmentProgress != null)
                mult /= departmentProgress.GetAggregatedPassiveStats().RewardMultiplier;
            if (isCommonCoder)
            {
                mult *= passives.CommonCoderCashMultiplier;
            }
            return RoundPositivePayout(baseAmount * mult);
        }

        private static int RoundPositivePayout(float amount) =>
            amount >= int.MaxValue ? int.MaxValue : Mathf.Max(1, Mathf.RoundToInt(amount));

        private float WipeRetention => Mathf.Clamp(GetActivePassiveStats().SoftWipeRetention, .25f, 1f);

        private int WipeLoss(float retention) => Mathf.Max(0,
            Cash - EconomyProgressionConfig.ComputeSoftWipeRemainingCash(Cash, retention));

        internal int KnockoutQuote() => WipeLoss(WipeRetention);

        public int ApplySoftWipe()
        {
            float retention = WipeRetention;
            int lost = WipeLoss(retention);
            int kept = Cash - lost;
            Cash = kept;
            TechDebt = 12f;
            ProdStability = 100f;
            SecurityLevel = 0f;
            _p1OutageBannerShown = false;
            _afkTimer = 0f;
            _afkBannerShown = false;
            OnEconomyChanged?.Invoke();
            if (CurrentFloor == 1) return lost; // Already itemized on the recovery clipboard.
            int pct = Mathf.RoundToInt(retention * 100f);
            RequestBanner(
                LocalizationDB.FormatT(
                    "Мягкий вайп этажа: сохранено {0}% кассы (${1}) и все апгрейды.",
                    "Soft floor wipe: kept {0}% cash (${1}) and all upgrades.",
                    pct, Cash),
                4.0f);
            return lost;
        }

        public void RegisterFinish(DamageKind weapon, bool bait)
        {
            NotifyPlayerActivity();

            WeaponFreshnessTier freshness = GetWeaponFreshness(weapon);
            CurrentWeaponFreshness = freshness;
            float freshMult = EconomyProgressionConfig.GetFreshnessMultiplier(freshness);

            float points = 20f;
            if (weapon == DamageKind.SolderingIron || weapon == DamageKind.Electric) points += 28f;
            if (bait) points += 22f;
            if (_comboFuse > 0f && weapon != _lastFinish) points += 24f;

            _streak = _comboFuse > 0f ? _streak + 1 : 1;
            if (_streak >= 2)
            {
                points += 16f + Mathf.Min(24f, _streak * 4f);
            }

            float gainedPoints = points * freshMult * GetActivePassiveStats().StylePointsMultiplier;
            StylePoints = Mathf.Clamp(StylePoints + gainedPoints, 0f, 360f);
            StyleMultiplier = EconomyProgressionConfig.GetStyleMultiplier(StylePoints);
            _comboFuse = 9.5f;
            _lastFinish = weapon;

            // Degrade used weapon freshness by 1 tier; restore other weapons by +1 tier (Ultrakill loop)
            int currentStep = (int)freshness;
            _weaponFreshnessSteps[weapon] = Mathf.Max(0, currentStep - 1);
            var keys = new List<DamageKind>(_weaponFreshnessSteps.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                DamageKind k = keys[i];
                if (k == weapon) continue;
                _weaponFreshnessSteps[k] = Mathf.Min((int)WeaponFreshnessTier.Fresh, _weaponFreshnessSteps[k] + 1);
            }
        }


        [Header("Inventory & Equipment")]
        public int CoffeeCharges = 2;
        public int MaxCoffeeCharges = 3;
        public int BaitStock = 1;
        public int PocketFrogCount = 0;
        public int PocketFrogValue => PocketFrogCount * EconomyProgressionConfig.FrogUnitValue;
        internal int PocketRareFrogs;
        public bool HasGuruAccessChip = false;
        public bool HasElevatorKeycard = false;
        public bool ElevatorRepaired = false;
        public int CurrentKeycardPrice => EconomyProgressionConfig.GetKeycardPrice(HasGuruAccessChip, EconomyProgressionConfig.GetPlayerCount());

        public bool BossDefeated = false;
        public bool BossEscapedPursuit = false;
        public bool IsFloor2Unlocked = false;
        public AgentVerdict Verdict = AgentVerdict.Pending;
        // null = unsigned or a legacy receipt without an itemized payment. Zero is a valid credit.
        public int? VerdictPayout { get; internal set; }
        // Transient: loading a signed receipt must never rotate a good backup.
        internal bool ReportNeedsSave { get; set; }
        internal readonly DeskOffers Offers = new();
        public OnboardingStep Onboarding = OnboardingStep.TalkToVeronika;

        [Header("Weapons, Upgrades & Skins")]
        public int OwnedWeaponsMask = (1 << (int)WeaponType.BareHands) | (1 << (int)WeaponType.Belt);
        public int OwnedUpgradesMask = 0;
        public int[] WeaponSkinMasks = new int[7];
        public int[] EquippedWeaponSkins = new int[7];

        [Header("Counters & Active Systems")]
        public int TotalCodersSoldToHr = 0;
        public int SeatedCodersCount = 0;
        // Only this floor's desks produce income. Earlier placements still belong on the shift receipt.
        internal int PriorDeskPlacements { get; set; }
        public int CodersCaughtThisShift => AddClamped(TotalCodersSoldToHr, AddClamped(PriorDeskPlacements, SeatedCodersCount));
        public int ShinyCodersCaught = 0;
        public int LastCashGainAmount = 0;
        public float LastCashGainTime = -99f;
        public int LastKnockoutFine = 0;
        public float ShiftTimer = 0f;
        public int CurrentFloor = 1;
        public int ActiveContractIndex = -1;
        public float ActiveContractTimer = 0f;
        public bool HasStartedShift = false;
        // Belongs to this scene's live shift, not the socket or a serialized checkpoint.
        internal bool HasHostWorld { get; set; }
        public bool FreeWifiBaitActive = false;
        public float FreeWifiBaitTimer = 0f;
        public Vector3 ActiveBaitPosition = new Vector3(-12.4f, 0f, 7.7f);
        internal WifiBaitOrigin ActiveBaitOrigin;
        internal float ActiveBaitYaw;

        internal void RestoreWifiBait(bool active, float seconds, Vector3 position, WifiBaitOrigin origin, float yaw)
        {
            FreeWifiBaitActive = active && seconds > 0f;
            FreeWifiBaitTimer = FreeWifiBaitActive ? seconds : 0f;
            // Older saves have only coordinates. Before overwriting the scene default,
            // distinguish the fixed F1 desk from laptops placed with G.
            if (origin == WifiBaitOrigin.Unknown)
                origin = CurrentFloor == 1 && position == ActiveBaitPosition
                    ? WifiBaitOrigin.Desk : WifiBaitOrigin.Portable;
            ActiveBaitOrigin = FreeWifiBaitActive ? origin : WifiBaitOrigin.Unknown;
            ActiveBaitPosition = position;
            ActiveBaitYaw = yaw;
        }
        internal void ReceiveOfficeWifi(bool active, Vector3 position)
        {
            // The wire carries no seconds, origin or yaw. Keep a known clock
            // and orientation for the same signal, not 35 seconds per packet.
            if (active && FreeWifiBaitActive && ActiveBaitPosition == position &&
                ActiveBaitOrigin != WifiBaitOrigin.Unknown && float.IsFinite(FreeWifiBaitTimer)) return;
            var origin = active && InteractableStation.AtWifiDesk(position)
                ? WifiBaitOrigin.Desk : WifiBaitOrigin.Portable;
            RestoreWifiBait(active, active ? 35f : 0f, position, origin, 0f);
        }

        public string LastTarotVerdict = string.Empty;
        public SlotRouletteState Slot = new SlotRouletteState();

        public float CashMultiplier => 1f + Mathf.Min(EconomyProgressionConfig.MaxOpenSpaceAdditiveBonus, SeatedCodersCount * 0.10f);

        public MonoBehaviour CarriedCoder { get; set; }

        public event Action<GameScreen> OnScreenChanged;
        public event Action OnEconomyChanged;
        public event Action<int,int> OnContractPaid;
        public event Action<int,string> OnCashEarned;

        // A receipt is not an earnings event. The latter is gross and feeds
        // contracts; the former is the net amount posted to the wallet.
        internal readonly struct StyleStamp
        {
            internal readonly string Rank;
            internal readonly float Multiplier;

            internal StyleStamp(GameStateManager game)
            {
                Rank = game.StyleRank;
                Multiplier = game.StyleMultiplier;
            }
        }

        internal StyleStamp CurrentRate => new(this);
        internal event Action<int, StyleStamp, bool> OnCreditPosted;
        public event Action<string, float> OnBannerRequested;
        public event Action<string, float> OnBannerQueued;
        public int StoryBeatsMask { get; set; }
        private const int FirstTrackerDeposit = 1 << 1;
        internal bool HasUsedTracker => (StoryBeatsMask & FirstTrackerDeposit) != 0;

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
            gameObject.AddComponent<GroundLiftRepairVisuals>();
            LocalizationDB.EnsureInitialized();
            GameAppearance.LoadFromDisk();
        }

        private System.Collections.IEnumerator Start()
        {
            // All scene components finish Start before snapshots restore weapons, audio and actors.
            yield return null;
            bool? newShift = _newShiftAfterReload;
            _newShiftAfterReload = null;
            var lobby = _lobbyAfterReload;
            _lobbyAfterReload = default;
            bool loading = GameSaveSystem.IsLoadPending;
            if (GameSaveSystem.ApplyPendingLoad()) yield break;
            if (newShift.HasValue)
            {
                BeginFreshShift(newShift.Value);
                yield break;
            }
            if (lobby.open && !loading && !HasStartedShift && CurrentScreen == GameScreen.MainMenu &&
                CurrentFloor == 1 && gameObject.scene.name == GameSaveSystem.SceneForFloor(1))
            {
                EnterLobby(lobby.joinIp);
                yield break;
            }
            SetScreen(CurrentScreen, true);
        }

        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            // Start waits a frame for scene actors before restoring a checkpoint.
            // Never run the economy against the destination's temporary empty wallet.
            if (CurrentFloor == 1 && (_withdrawLiftAct || CurrentScreen == GameScreen.EscapeDossier ||
                (HasHostWorld && CurrentScreen == GameScreen.Victory)))
                CheckLiftAuthority();
            if (CurrentScreen != GameScreen.Playing || GameSaveSystem.IsLoadPending) return;
            // The same guest may be promoted twice without another world packet.
            // Reopen a deferred signed receipt, never a second signature prompt.
            if (CurrentFloor == 1 && HasStartedShift && (HasHostWorld || _deferredLiftAct) &&
                (Verdict == AgentVerdict.Pending ? BossDefeated || BossEscapedPursuit : _deferredLiftAct && IsFloor2Unlocked) &&
                CheckLiftAuthority())
            {
                SetScreen(Verdict == AgentVerdict.Pending ? GameScreen.EscapeDossier : GameScreen.Victory);
                return;
            }

            float dt = Time.deltaTime;
            ShiftTimer += dt;
            TickContract(dt);

            if (_comboFuse > 0f)
            {
                _comboFuse = Mathf.Max(0f, _comboFuse - dt);
                if (_comboFuse <= 0f)
                {
                    _streak = 0;
                }
            }
            else if (StylePoints > 0f)
            {
                StylePoints = Mathf.Max(0f, StylePoints - dt * 14f);
            }
            StyleMultiplier = EconomyProgressionConfig.GetStyleMultiplier(StylePoints);

            // The guest must not reach P1 a frame early, cool an empty
            // office or accrue income on top of the host's cash snapshot.
            if (CoopWorldSync.MirrorsVitals)
            {
                if (InOutage) AnnounceOutage();
                else if (_p1OutageBannerShown)
                {
                    _p1OutageBannerShown = false;
                    var ui = UI.GameUIManager.Instance;
                    if (ui && ui.CanUseRadio(_outageNotice))
                        RequestBanner(LocalizationDB.T("Авария устранена. Столы снова приносят доход.",
                            "Outage resolved. Desks are earning again.", "故障已解决，工位恢复收入。"), 2.4f);
                    else if (ui) ui.DismissBannerIfCurrent(_outageNotice);
                    _outageNotice = null;
                }
            }
            else TickOffice(dt);

            // Anti-softlock HR Micro-Grant ($150 on Floor 1, $350 on Floors 2-4) when Cash < $50
            _microGrantCooldown = Mathf.Max(0f, _microGrantCooldown - dt);
            // On F1 emergency funds belong to the shop, never to the tracker receipt.
            if (CurrentFloor > 1) TryIssueMicroGrant();

            if (FreeWifiBaitActive)
            {
                if (CurrentFloor == 1 && ReceivedLiftWorld && FreeWifiBaitTimer <= 0f)
                    VibeCoderManager.AdoptOffice(this);
                FreeWifiBaitTimer -= dt;
                if (FreeWifiBaitTimer <= 0f)
                {
                    FreeWifiBaitActive = CurrentFloor == 1 && ReceivedLiftWorld &&
                        LanCoopSession.Instance && LanCoopSession.Instance.Role == CoopRole.Guest;
                    FreeWifiBaitTimer = 0f;
                }
            }
        }

        private void AnnounceOutage()
        {
            if (!_p1OutageBannerShown)
            {
                _p1OutageBannerShown = true;
                _outageNotice = LocalizationDB.T(
                    "Столы больше не приносят денег. Выплаты за поимку упали вдвое.\nНужен хотфикс на серверной стойке или в баг-трекере.",
                    "Desk income stopped. Capture payouts halved.\nDeploy a hotfix at a server rack or the bug tracker.",
                    "工位收入已中断，抓捕报酬减半。\n请在服务器机柜或漏洞追踪器部署热修复。");
                RequestBanner(_outageNotice, 4.6f);
            }
        }

        private void TickOffice(float dt)
        {
            // Anti-AFK 45s tracking
            var player = HowToVibeCoder.Player.PlayerFPSController.Instance;
            if (player != null && player.HorizontalSpeed > 0.12f)
            {
                _afkTimer = 0f;
                if (_afkBannerShown)
                {
                    _afkBannerShown = false;
                    RequestBanner(LocalizationDB.T("Кодеры в Опенспейсе проснулись.", "Open-Space coders woke up.", "开放办公区的程序员醒了。"), 2.0f);
                }
            }
            else
            {
                _afkTimer += dt;
            }

            // Live Open-Space income (3.16-3.57 min payback), TechDebt growth & P1 Outage
            if (SeatedCodersCount > 0)
            {
                bool asleep = _afkTimer >= EconomyProgressionConfig.AntiAfkTimeoutSeconds;
                if (asleep && !_afkBannerShown)
                {
                    _afkBannerShown = true;
                    RequestBanner(LocalizationDB.T(
                        "Анти-AFK: кодеры в Опенспейсе уснули (доход $0, Техдолг растёт)!",
                        "Anti-AFK: Open-Space coders fell asleep ($0 income, Tech Debt rising)!",
                        "挂机提醒：开放办公区的程序员睡着了（收入 $0，技术债正在增加）！"), 3.6f);
                }

                var passives = GetActivePassiveStats();
                float baseDebtPerSec = _seatedTechDebtPerSec > 0.001f
                    ? _seatedTechDebtPerSec
                    : SeatedCodersCount * (EconomyProgressionConfig.CommonEconomy.TechDebtPerMinute / 60f);
                double debtRate = (double)baseDebtPerSec * EconomyProgressionConfig.GetTechDebtScale() * DeskDebtMultiplier(passives.TechDebtMultiplier) * (asleep ? 1.25f : 1f);
                TechDebt = (float)Math.Min(100d, TechDebt + debtRate * dt);

                if (TechDebt >= 100f)
                {
                    ProdStability = 0f;
                    AnnounceOutage();
                }
                else if (!InOutage)
                {
                    _p1OutageBannerShown = false;
                    ProdStability = Mathf.Clamp(100f - TechDebt * 0.65f, 35f, 100f);
                }

                // A mirror already receives the team's wallet. Locally
                // earning the same desk ticks would also advance contracts.
                if (!asleep && !InOutage && (CurrentFloor != 1 || !GameSaveSystem.HostOwnsCheckpoint))
                {
                    double incomePerSec = (double)(_openSpaceIncomePerSec > 0.001f
                        ? _openSpaceIncomePerSec
                        : SeatedCodersCount * EconomyProgressionConfig.GetOpenSpaceIncomePerSecond(VibeCoderRarity.Common))
                        * passives.DeskIncomeMultiplier;
                    double payable = Math.Min(_openSpaceCashBuffer + incomePerSec * dt, int.MaxValue);
                    int whole = payable >= 5d ? (int)payable : 0;
                    _openSpaceCashBuffer = (float)(payable - whole);
                    if (whole > 0) ChangeCash(whole, null, earned: true, passive: true);
                }
            }
            else if (!InOutage)
            {
                _p1OutageBannerShown = false;
                TechDebt = Mathf.Max(0f, TechDebt - dt * 0.25f);
                ProdStability = Mathf.Clamp(100f - TechDebt * 0.65f, 35f, 100f);
            }
        }

        public bool MetVeronika { get; set; }
        public bool TriedLobbyLift { get; internal set; }
        // Save the press immediately. Do not reveal the result before the relay trips.
        internal LobbyLiftCall LobbyCall { get; set; }

        // The stairs work even if a returning player walks past the broken lift.
        // Position, not a mandatory trigger chain, also recovers old saves.
        public enum Arrival { Lobby, FindStairs, Climb, Reception, Finished }
        public Arrival ArrivalStage
        {
            get
            {
                if (CurrentFloor != 1 || MetVeronika || ElevatorRepaired || IsFloor2Unlocked)
                    return Arrival.Finished;
                var player = HowToVibeCoder.Player.PlayerFPSController.Instance;
                if (!player) return Arrival.Reception;
                var feet = player.transform.position;
                if (feet.y >= -.34f) return Arrival.Reception;
                if (Narrative.FoyerWalk.OnFlights(feet)) return Arrival.Climb;
                return TriedLobbyLift && !(LobbyCall && LobbyCall.AwaitingFirstResponse)
                    ? Arrival.FindStairs : Arrival.Lobby;
            }
        }
        public int SlackingCount { get; set; }
        public int TotalEarned { get; private set; }

        internal void ApplySharedResult(SharedFinalReport report, int balance)
        {
            // Copy receipt inputs, not a second local award or a guest's personal contract state.
            Cash = balance;
            TotalEarned = report.earned;
            TotalCodersSoldToHr = report.sold;
            PriorDeskPlacements = report.priorDesks;
            SeatedCodersCount = 0;
            ShinyCodersCaught = report.shiny;
            ShiftTimer = report.seconds;
        }

        public int CompletedContracts { get; private set; }
        public int CompletedMask { get; private set; }
        // Reduce the increment before testing the P1 threshold, not the
        // displayed total after the outage and its payout penalty already fired.
        internal static float DeskDebtMultiplier(float personal) =>
            personal * (HubDecorProgression.Instance?.TechDebtMultiplier ?? 1f);

        // Match the live threshold. A single worker takes another 12.5 s
        // to go from 99.5 to 100. Show the early desk ticks in tenths.
        internal float DebtReadout => ReadDebt(TechDebt);
        internal static float ReadDebt(float value) => value < 10f
            ? Mathf.Floor(Mathf.Max(0f, value) * 10f) * .1f
            : Mathf.Floor(Mathf.Min(100f, value));

        public bool InOutage => ProdStability < 35f || TechDebt >= 100f;
        public bool WestUnlocked => MetVeronika && (HasWeapon(WeaponType.CaptureNet) || Onboarding >= OnboardingStep.ActivateBait);
        public bool EastUnlocked => Onboarding >= OnboardingStep.SeatFirstGalley || TotalCodersSoldToHr > 0 || SeatedCodersCount > 0;
        public bool NorthUnlocked => HasSolderingIron && HasElevatorKeycard;
        // The player already owns a pocket beacon. Using G instead of the dock
        // must not skip the first net lesson and trigger panic outside net range.
        internal bool TeachingFirstCatch => CurrentFloor == 1 && MetVeronika && !EastUnlocked &&
            HasWeapon(WeaponType.CaptureNet) && FreeWifiBaitActive &&
            (ActiveBaitOrigin == WifiBaitOrigin.Desk || (ActiveBaitOrigin == WifiBaitOrigin.Portable &&
                (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive)));
        internal bool TeachingDeskCatch => TeachingFirstCatch && ActiveBaitOrigin == WifiBaitOrigin.Desk;

        // A stray net catch isn't a new mission. Keep the tracker prominent for
        // the first deposit, or when cashing in would actually unlock a purchase.
        internal bool NeedsTrackerVisit
        {
            get
            {
                if (CurrentFloor != 1 || NorthUnlocked || CarriedCoder || !MetVeronika) return false;
                if (InOutage) return true;
                if (PocketFrogCount <= 0) return false;
                if (Onboarding <= OnboardingStep.DepositFrogs) return true;
                bool covers(int price) => Cash < price && PocketFrogPayout >= price - Cash;
                if (!WestUnlocked)
                {
                    int netPrice = GetEffectivePrice(WeaponCatalog[0]);
                    return Cash < netPrice && (covers(netPrice) || _microGrantCooldown <= 0f);
                }
                if (SuggestedShopItem >= 0) return false;
                // A last frog prevents a grant. Point at the tracker only
                // if the resulting balance still qualifies at reception.
                if (HasElevatorKeycard && !HasSolderingIron &&
                    CanGrantWithEmptyPockets((long)Cash + PocketFrogPayout)) return true;
                if (!HasSolderingIron && (TotalCodersSoldToHr > 0 || SeatedCodersCount > 0 || HasElevatorKeycard)
                    && covers(GetEffectivePrice(WeaponCatalog[2]))) return true;
                return !HasElevatorKeycard && covers(CurrentKeycardPrice);
            }
        }

        // The shop and the objective must agree, including after a grant or a load.
        internal int SuggestedShopItem
        {
            get
            {
                if (CurrentFloor != 1 || !MetVeronika || NorthUnlocked) return -1;
                if (!HasElevatorKeycard && Cash >= CurrentKeycardPrice) return WeaponCatalog.Length;
                if (!HasSolderingIron && (TotalCodersSoldToHr > 0 || SeatedCodersCount > 0 || HasElevatorKeycard)
                    && Cash >= GetEffectivePrice(WeaponCatalog[2])) return 2;
                if (Onboarding >= OnboardingStep.BuyNet && !HasWeapon(WeaponType.CaptureNet) && !WestUnlocked) return 0;
                return -1;
            }
        }
        internal bool CanFundIronAtHr => CurrentFloor == 1 && HasElevatorKeycard && !HasSolderingIron &&
            EligibleForMicroGrant && Cash + EconomyProgressionConfig.MicroGrantFloor1Amount >= GetEffectivePrice(WeaponCatalog[2]);

        internal bool UnclaimedTicket => Narrative.TicketSeventeen.Step(this) == Narrative.TicketSeventeen.Leg.Idle &&
            Narrative.TicketSeventeen.Available(this);

        // The job board is optional. Only suggest it when already at HR, not
        // while walking back to the lure or after accepting a different job.
        internal bool CanSuggestBoard
        {
            get
            {
                if (CurrentFloor != 1 || !MetVeronika || CarriedCoder || ActiveContractIndex >= 0 ||
                    CompletedMask != 0 || NeedsTrackerVisit) return false;
                if (HasElevatorKeycard)
                {
                    if (HasSolderingIron || CanFundIronAtHr || Cash >= GetEffectivePrice(WeaponCatalog[2]) ||
                        !UnclaimedTicket) return false;
                }
                else if (!HasSolderingIron || Cash >= CurrentKeycardPrice) return false;
                var p = HowToVibeCoder.Player.PlayerFPSController.Instance;
                var hr = VeronikaBoothController.Instance;
                if (p && FreeWifiBaitActive && ActiveBaitOrigin == WifiBaitOrigin.Portable &&
                    VibeCoderManager.RetreatRemaining(p.transform.position, ActiveBaitPosition) > 0f) return false;
                return p && hr && (p.transform.position - hr.transform.position).sqrMagnitude <= 25f;
            }
        }

        private int _earningsSinceAcceptance;
        [Serializable]
        public sealed class ContractSaveState
        {
            public int TotalEarned, CompletedContracts, CompletedMask, EarnedAtAcceptance;
            public int ActiveIndex = -1;
            public float Remaining, DefenseElapsed, MicroGrantCooldown;
            public float OpenSpaceIncomePerSec, SeatedTechDebtPerSec, OpenSpaceCashBuffer, AfkTimer;
        }

        public ContractSaveState CaptureContracts() => new ContractSaveState
        {
            TotalEarned = TotalEarned, CompletedContracts = CompletedContracts, CompletedMask = CompletedMask,
            // Keep the existing save format even when lifetime income has hit its cap.
            EarnedAtAcceptance = TotalEarned - _earningsSinceAcceptance, ActiveIndex = ActiveContractIndex,
            Remaining = ActiveContractTimer, DefenseElapsed = DefenseElapsed, MicroGrantCooldown = _microGrantCooldown,
            OpenSpaceIncomePerSec = _openSpaceIncomePerSec, SeatedTechDebtPerSec = _seatedTechDebtPerSec,
            OpenSpaceCashBuffer = _openSpaceCashBuffer, AfkTimer = _afkTimer
        };

        // Never synthesize a hire or pay for a seat while mirroring a room.
        // Old hosts can send only the count, without any individual rates.
        internal void ReceiveOfficeRates(List<CoderSnapshotDto> roster)
        {
            int missing = SeatedCodersCount;
            _openSpaceIncomePerSec = _seatedTechDebtPerSec = _openSpaceCashBuffer = 0f;
            if (roster != null)
                foreach (var actor in roster)
                {
                    if (missing <= 0) break;
                    if (actor.state != (int)CoderAIState.SeatedAtDesk) continue;
                    var species = VibeCoderSpecies[actor.speciesIdx];
                    _openSpaceIncomePerSec += EconomyProgressionConfig.GetOpenSpaceIncomePerSecond(species.Rarity, species.Bounty);
                    _seatedTechDebtPerSec += EconomyProgressionConfig.GetRarityEconomy(species.Rarity).TechDebtPerMinute / 60f;
                    missing--;
                }
            if (missing <= 0) return;
            _openSpaceIncomePerSec += missing * EconomyProgressionConfig.GetOpenSpaceIncomePerSecond(VibeCoderRarity.Common);
            _seatedTechDebtPerSec += missing * EconomyProgressionConfig.CommonEconomy.TechDebtPerMinute / 60f;
        }

        public void RestoreContracts(ContractSaveState saved) => RestoreContracts(saved, false);

        internal void RestoreContracts(ContractSaveState saved, bool sharedDesks)
        {
            TotalEarned = Mathf.Max(0, saved?.TotalEarned ?? Cash);
            CompletedMask = (saved?.CompletedMask ?? 0) & ((1 << Contracts.Length) - 1);
            CompletedContracts = 0;
            for (int i = 0; i < Contracts.Length; i++)
                if ((CompletedMask & (1 << i)) != 0) CompletedContracts++;

            _microGrantCooldown = saved != null && saved.MicroGrantCooldown > 0f
                ? Mathf.Min(saved.MicroGrantCooldown, EconomyProgressionConfig.MicroGrantCooldownSeconds) : 0f;
            if (!sharedDesks)
            {
                // Older saves kept the desk count but not the workers' individual rates.
                _openSpaceIncomePerSec = saved != null && saved.OpenSpaceIncomePerSec > 0f && !float.IsInfinity(saved.OpenSpaceIncomePerSec)
                    ? saved.OpenSpaceIncomePerSec : SeatedCodersCount * EconomyProgressionConfig.GetOpenSpaceIncomePerSecond(VibeCoderRarity.Common);
                _seatedTechDebtPerSec = saved != null && saved.SeatedTechDebtPerSec > 0f && !float.IsInfinity(saved.SeatedTechDebtPerSec)
                    ? saved.SeatedTechDebtPerSec : SeatedCodersCount * EconomyProgressionConfig.CommonEconomy.TechDebtPerMinute / 60f;
                _openSpaceCashBuffer = saved != null && saved.OpenSpaceCashBuffer > 0f && saved.OpenSpaceCashBuffer < 5f
                    ? saved.OpenSpaceCashBuffer : 0f;
            }
            _afkTimer = saved != null && saved.AfkTimer > 0f
                ? Mathf.Min(saved.AfkTimer, EconomyProgressionConfig.AntiAfkTimeoutSeconds) : 0f;
            ClearActiveContract();
            if (saved == null || !CanAcceptContract(saved.ActiveIndex) ||
                !(saved.Remaining > 0f) || float.IsInfinity(saved.Remaining)) return;

            ActiveContractIndex = saved.ActiveIndex;
            ActiveContractTimer = Mathf.Min(saved.Remaining, Contracts[saved.ActiveIndex].DurationSeconds);
            _earningsSinceAcceptance = TotalEarned - Mathf.Clamp(saved.EarnedAtAcceptance, 0, TotalEarned);
            if (ActiveContractIndex == 3 && saved.DefenseElapsed > 0f && !float.IsInfinity(saved.DefenseElapsed))
                DefenseElapsed = Mathf.Min(saved.DefenseElapsed, DefenseSecondsRequired);
        }
        private const float DefenseSecondsRequired = 45f;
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
            return CurrentFloor == 1 && index >= 0 && index < Contracts.Length && ActiveContractIndex < 0 &&
                (CompletedMask & (1 << index)) == 0 && !(index == 4 && ElevatorRepaired);
        }

        public bool AcceptContract(int index)
        {
            if (!CanAcceptContract(index)) return false;
            ActiveContractIndex = index;
            ActiveContractTimer = Contracts[index].DurationSeconds;
            _earningsSinceAcceptance = 0;
            RequestBanner(LocalizationDB.FormatT("Контракт принят: {0}", "Contract accepted: {0}", LocalizationDB.Tr(Contracts[index].TitleRu)));
            CheckCashObjective();
            return true;
        }

        private void CheckCashObjective()
        {
            if ((ActiveContractIndex == 0 && SeatedCodersCount >= 2 && TotalEarned >= 450) ||
                (ActiveContractIndex == 2 && _earningsSinceAcceptance >= 400)) CompleteContract();
        }

        private void TickContract(float dt)
        {
            if (ActiveContractIndex < 0) return;
            float timeOnContract = Mathf.Min(dt, ActiveContractTimer);
            if (ActiveContractIndex == 3 && InDefenseZone)
            {
                DefenseElapsed += timeOnContract;
                if (DefenseElapsed >= DefenseSecondsRequired)
                {
                    CompleteContract();
                    return;
                }
            }
            ActiveContractTimer -= timeOnContract;
            if (ActiveContractTimer > 0f) return;
            ClearActiveContract();
            RequestBanner(LocalizationDB.T("Срок контракта истёк.", "Contract timer expired."), 3.2f);
        }

        private void ClearActiveContract()
        {
            ActiveContractIndex = -1;
            ActiveContractTimer = 0f;
            DefenseElapsed = 0f;
            _earningsSinceAcceptance = 0;
        }

        // Do not compare rarity ordinals: Uncommon sorts after Legendary.
        internal bool FulfillsHire(VibeCoderSpeciesDef species, bool sold) => ActiveContractIndex switch
        {
            1 => species.Rarity != VibeCoderRarity.Common && species.Rarity != VibeCoderRarity.Uncommon && SecurityLevel < 45f,
            2 => sold && species.Archetype == CoderArchetype.CryptoBro,
            _ => false
        };

        public void OnCoderHandled(VibeCoderSpeciesDef species, bool sold)
        {
            NotifyPlayerActivity();
            FloorThreatDirector.Instance?.FieldWork();
            if (!sold)
            {
                _openSpaceIncomePerSec += EconomyProgressionConfig.GetOpenSpaceIncomePerSecond(species.Rarity, species.Bounty);
                _seatedTechDebtPerSec += EconomyProgressionConfig.GetRarityEconomy(species.Rarity).TechDebtPerMinute / 60f;
            }
            var passives = GetActivePassiveStats();
            if (FulfillsHire(species, sold)) CompleteContract();
            if (sold)
            {
                SecurityLevel = Mathf.Min(100f, SecurityLevel + 12f * passives.SecurityMultiplier);
            }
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
            ClearActiveContract();
            RequestBanner(LocalizationDB.T("Оборона сорвана. Контракт можно взять повторно.", "Defense failed. You can accept the contract again."));
        }

        public int ContractRewardNow(int index) => RoundPositivePayout(
            ComputeActivePayout(Contracts[index].BaseReward, true) * GetActivePassiveStats().ContractPayoutMultiplier);

        private void CompleteContract()
        {
            int index = ActiveContractIndex;
            var passives = GetActivePassiveStats();
            int reward = ContractRewardNow(index);
            ClearActiveContract();
            CompletedMask |= 1 << index;
            CompletedContracts++;
            if (index == 3) SecurityLevel = Mathf.Min(100f, SecurityLevel + 18f * passives.SecurityMultiplier);
            PayStyled(reward, LocalizationDB.FormatT("Контракт выполнен: {0}", "Contract completed: {0}", LocalizationDB.Tr(Contracts[index].TitleRu)));
            OnContractPaid?.Invoke(index, reward);
            StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 1);
        }

        public string ContractProgress(bool compact = false, bool seatsInObjective = false)
        {
            if (ActiveContractIndex < 0) return "";
            string progress = ActiveContractIndex switch
            {
                0 when compact && seatsInObjective => TotalEarned >= 450
                    ? LocalizationDB.T("План по доходу выполнен", "Earnings target met", "已达到收入目标")
                    : string.Format(LocalizationDB.T("Осталось заработать ${0}", "Earn ${0} more", "还需赚取 ${0}"), 450 - TotalEarned),
                0 => LocalizationDB.FormatT("За столами {0}/2   За смену ${1}/450", "Seated {0}/2   Shift earnings ${1}/450", SeatedCodersCount, TotalEarned),
                1 when !WestUnlocked || !InteractableStation.HasVacantDesk =>
                    string.Format(LocalizationDB.T("Rare+ к Веронике   СБ {0:0} (нужно <45)",
                        "Rare+ to Veronika   SEC {0:0} (need <45)", "稀有+ 交给维罗妮卡   安保 {0:0}（需 <45）"),
                        Mathf.FloorToInt(SecurityLevel)),
                1 => LocalizationDB.FormatT("Сдай или посади Rare+   СБ {0:0} (нужно <45)", "Turn in or seat Rare+   SEC {0:0} (need <45)", Mathf.FloorToInt(SecurityLevel)),
                2 => LocalizationDB.FormatT("Сдай Крипто-Бро или заработай ${0}/400", "Turn in a Crypto Bro or earn ${0}/400", _earningsSinceAcceptance),
                3 when !WestUnlocked => LocalizationDB.T("Открой западное крыло", "Open the west wing", "打开西翼"),
                3 => InDefenseZone
                    ? LocalizationDB.FormatT("У столов {0:0}/45 с", "At the desks {0:0}/45s", Mathf.FloorToInt(DefenseElapsed))
                    : LocalizationDB.T("Иди к столам западного крыла", "Head to the West Wing desks"),
                _ when !NorthUnlocked => LocalizationDB.T("Нужны паяльник и пропуск", "Iron and pass required", "需要电烙铁和通行证"),
                _ => LocalizationDB.T("Перепаяй щиток Северного лифта", "Resolder the North Elevator panel")
            };
            if (compact)
            {
                int seconds = Mathf.Max(0, Mathf.CeilToInt(ActiveContractTimer));
                return $"{seconds / 60}:{seconds % 60:00}    {progress}";
            }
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
        private bool _inPauseMenu;

        internal bool EligibleForMicroGrant => PocketFrogCount == 0 && CanGrantWithEmptyPockets(Cash);

        private bool CanGrantWithEmptyPockets(long balance) =>
            (CurrentFloor > 1 || (MetVeronika && Onboarding >= OnboardingStep.BuyNet))
                && balance < EconomyProgressionConfig.MicroGrantThresholdCash
                && CarriedCoder == null
                && _microGrantCooldown <= 0f;

        private void TryIssueMicroGrant()
        {
            if (EligibleForMicroGrant)
            {
                _microGrantCooldown = EconomyProgressionConfig.MicroGrantCooldownSeconds;
                MicroGrantsIssued++;
                int grant = CurrentFloor <= 1
                    ? EconomyProgressionConfig.MicroGrantFloor1Amount
                    : EconomyProgressionConfig.MicroGrantUpperFloorAmount;
                if (CurrentFloor == 1) CurrentShopGrant = grant;
                ChangeCash(grant, LocalizationDB.T("Аварийный микро-грант HR", "HR Emergency Micro-Grant", "人事部应急小额补贴"), earned: false);
            }
        }

        public void SetScreen(GameScreen next, bool force = false)
        {
            // Legacy saves could unlock the lift before the player signed a verdict.
            if (next == GameScreen.Victory && CurrentFloor == 1 && Verdict == AgentVerdict.Pending &&
                (BossDefeated || BossEscapedPursuit))
                next = GameScreen.EscapeDossier;
            if (CurrentFloor == 1 && (next == GameScreen.EscapeDossier || (next == GameScreen.Victory && HasHostWorld)) &&
                GameSaveSystem.HostOwnsCheckpoint)
            {
                _deferredLiftAct = true;
                next = GameScreen.Playing;
            }
            if (next is GameScreen.Victory or GameScreen.EscapeDossier) _deferredLiftAct = false;
            if (!force && CurrentScreen == next) return;
            Offers.Clear();
            if (CurrentScreen != next) PreviousScreen = CurrentScreen;
            CurrentScreen = next;
            if (next != GameScreen.Shop) CurrentShopGrant = 0;
            else if (CurrentFloor == 1) TryIssueMicroGrant();
            ScreenChangedFrame = Time.frameCount;

            bool lockCursor = next == GameScreen.Playing && !DeveloperConsoleController.IsOpen;
            Cursor.lockState = lockCursor ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockCursor;
            _inPauseMenu = next == GameScreen.Pause || (_inPauseMenu &&
                (next is GameScreen.Settings or GameScreen.Wardrobe or GameScreen.CoopLobby));
            Time.timeScale = _inPauseMenu ? 0f : 1f;

            OnScreenChanged?.Invoke(next);
            if (DeveloperConsoleController.IsOpen)
                DeveloperConsoleController.Instance.SyncScreenUnderConsole(CurrentScreen);
        }

        private static bool? _newShiftAfterReload;
        private static (bool open, string joinIp) _lobbyAfterReload;

        // Going to the title screen from Pause does not save the world. Merely
        // inspecting a room, or failing to connect, must not discard that shift.
        internal bool CanResumeLobby => HasStartedShift &&
            !(CurrentFloor == 4 && CampaignProgress.Active?.FloorFinished == true);
        internal bool LobbyReturnsToPause => _inPauseMenu && CanResumeLobby;
        internal GameScreen LobbyResumeTarget => CurrentFloor == 1 &&
            (IsFloor2Unlocked || BossDefeated || BossEscapedPursuit) ? GameScreen.Victory : GameScreen.Playing;

        internal void OpenLobby(string joinIp = null)
        {
            if (CurrentScreen is not (GameScreen.Settings or GameScreen.MainMenu) ||
                GameSaveSystem.IsLoadPending || CampaignLiftTransition.IsActive ||
                _newShiftAfterReload.HasValue || _lobbyAfterReload.open) return;
            var room = LanCoopSession.Instance;
            if (!room || (joinIp != null && !room.CheckJoinAddress(joinIp, out _))) return;

            // The main menu may still be showing the previous floor. Starting a shift
            // there would destroy a just-created room, or resume a completed report.
            // Prepare a clean lobby first. A paused shift keeps its current room.
            if (!CanResumeLobby && (HasStartedShift || CurrentFloor != 1 ||
                GameSaveSystem.DetachedGuest || GameSaveSystem.BorrowedHost))
            {
                string scene = GameSaveSystem.SceneForFloor(1);
                if (!Application.CanStreamedLevelBeLoaded(scene)) return;
                _lobbyAfterReload = (true, joinIp);
                try { UnityEngine.SceneManagement.SceneManager.LoadScene(scene); }
                catch { _lobbyAfterReload = default; throw; }
                return;
            }
            EnterLobby(joinIp);
        }

        private void EnterLobby(string joinIp)
        {
            var room = LanCoopSession.Instance;
            if (!room) { SetScreen(GameScreen.MainMenu, true); return; }
            if (joinIp != null) room.JoinHost(joinIp);
            else if (room.Role != CoopRole.Guest && !room.AwaitingLanHost) room.StartCoopHost(true);
            SetScreen(GameScreen.CoopLobby);
        }

        public void StartNewShift(bool skipIntroComic = false)
        {
            GameSaveSystem.CancelPendingLoad();
            // The progression singleton lives across scenes. Clear it before a fresh
            // shift spawns actors, never during an elevator ride or Continue.
            WeaponProgressionState.EnsureInstance().InitializeDefaults();
            if (HasStartedShift || CurrentFloor != 1 || GameSaveSystem.DetachedGuest || GameSaveSystem.BorrowedHost)
            {
                _newShiftAfterReload = skipIntroComic;
                Time.timeScale = 1f;
                UnityEngine.SceneManagement.SceneManager.LoadScene("Floor1_Entropic");
                return;
            }
            BeginFreshShift(skipIntroComic);
        }

        private void BeginFreshShift(bool skipIntroComic)
        {
            HasStartedShift = true;
            ShiftTimer = 0f;
            FloorSpinSpend = 0;
            HubDecorProgression.Instance?.BeginNewCycle();
            HubDecorProgression.Instance?.ApplyCoffeeBar(this, pour: true);
            HowToVibeCoder.Player.PlayerFPSController.Instance?.TeleportToEntranceSpawn();
            SetScreen(skipIntroComic ? GameScreen.Playing : GameScreen.Eyecatch);
        }

        public void AddCash(int amount, string reason = null) => ChangeCash(amount, reason, earned: true);

        private static int AddClamped(int balance, int amount) =>
            (int)Math.Max(0L, Math.Min(int.MaxValue, (long)balance + amount));

        private void PostCredit(int amount, StyleStamp style = default, bool passive = false)
        {
            LastCashGainAmount = amount;
            LastCashGainTime = Time.unscaledTime;
            OnCreditPosted?.Invoke(amount, amount > 0 ? style : default, passive);
        }

        internal void ClearCredit() => PostCredit(0);

        // Only call for amounts calculated by ComputeActivePayout. Looking
        // at a desk does not post a credit, even when it quotes a new price.
        internal bool PayStyled(int amount, string reason, StyleStamp? quoted = null) =>
            PayReport(amount, reason, quoted ?? CurrentRate);

        // Preserve the two accounting events but show one itemized receipt in the HUD.
        internal void AddCashWithBonus(int amount, string reason, int bonus, string bonusReason, StyleStamp bonusRate)
        {
            int credited = ReportCredit(amount);
            ChangeCash(amount, reason, earned: true, announce: false);
            int bonusCredit = ReportCredit(bonus);
            ChangeCash(bonus, bonusReason, earned: true, announce: false);
            PostCredit(AddClamped(credited, bonusCredit), bonusCredit > 0 ? bonusRate : default);
            string limit = credited < amount || bonusCredit < bonus
                ? "\n" + LocalizationDB.T("Касса заполнена", "Wallet full", "钱包已满")
                : string.Empty;
            RequestBanner($"{reason}: +${credited}\n{bonusReason}: +${bonusCredit}{limit}", 3.8f);
        }

        internal int ReportCredit(int amount) => AddClamped(Cash, amount) - Cash;

        // A capped wallet changes the receipt, not the gross income event.
        internal bool PayReport(int amount, string reason, StyleStamp style = default)
        {
            int credit = ReportCredit(amount);
            ChangeCash(amount, reason, earned: true, displayedCredit: credit, style: style);
            return credit < amount;
        }

        // Returning part of a purchase is not new work. It changes the
        // wallet and its receipt, not the shift rank or earnings contracts.
        internal void CreditRefund(int amount, string reason)
        {
            if (amount > 0) ChangeCash(amount, reason, earned: false, displayedCredit: ReportCredit(amount));
        }

        private void ChangeCash(int amount, string reason, bool earned, bool announce = true,
            int? displayedCredit = null, StyleStamp style = default, bool passive = false)
        {
            if (amount == 0) return;
            int before = Cash;
            Cash = AddClamped(Cash, amount);
            if (amount > 0)
            {
                if (announce)
                {
                    displayedCredit ??= Cash - before;
                    PostCredit(displayedCredit.Value, style, passive);
                }
                if (earned)
                {
                    TotalEarned = AddClamped(TotalEarned, amount);
                    if (ActiveContractIndex >= 0)
                        _earningsSinceAcceptance = AddClamped(_earningsSinceAcceptance, amount);
                    OnCashEarned?.Invoke(amount, reason);
                    CheckCashObjective();
                }
            }
            if (announce && !string.IsNullOrEmpty(reason))
            {
                if (displayedCredit is int credited && credited < amount)
                    RequestBanner($"+${credited} — " + LocalizationDB.T("Касса заполнена", "Wallet full", "钱包已满"), 2.8f);
                else RequestBanner($"+${amount} — {reason}", 2.8f);
            }
            OnEconomyChanged?.Invoke();
        }

        public bool TrySpendCash(int amount, Action onPaid = null)
        {
            if (amount < 0 || Cash < amount) return false;
            Cash -= amount;
            onPaid?.Invoke();
            OnEconomyChanged?.Invoke();
            return true;
        }

        // A one-time issue at the counter, never a cash grant or a shop sale.
        // Leave older shifts and players already earning from hires alone.
        internal bool IssueStarterNet()
        {
            if (CurrentFloor != 1 || !MetVeronika || EastUnlocked || InOutage ||
                HasElevatorKeycard || HasWeapon(WeaponType.CaptureNet)) return false;
            UnlockEquipment(WeaponType.CaptureNet);
            return true;
        }

        private void UnlockEquipment(WeaponType wt)
        {
            OwnedWeaponsMask |= (1 << (int)wt);
            if (wt == WeaponType.CaptureNet)
            {
                BaitStock = Mathf.Max(BaitStock, 1);
                AdvanceOnboarding(OnboardingStep.ActivateBait);
            }
            OnWeaponUnlocked?.Invoke(wt);
            OnEconomyChanged?.Invoke();
        }

        public bool TryBuyWeapon(int catalogIndex)
        {
            if (catalogIndex < 0 || catalogIndex >= WeaponCatalog.Length) return false;
            WeaponType wt = WeaponOrder[catalogIndex];
            if (HasWeapon(wt)) return false;

            int price = GetEffectivePrice(WeaponCatalog[catalogIndex]);
            if (!TrySpendCash(price)) return false;

            UnlockEquipment(wt);
            if (CurrentFloor == 1 && wt == WeaponType.CaptureNet && !EastUnlocked)
                RequestBanner(LocalizationDB.T(
                    "Вероника: За пропуск придётся поработать. Мне нужны кодеры. Они на бесплатный Wi-Fi сбегаются.",
                    "Veronika: You’ll have to earn that pass. I need coders. Free Wi-Fi brings them running.",
                    "维罗妮卡：通行证得靠干活来挣。我缺程序员，免费 Wi-Fi 一开他们就来了。"), 5.2f);
            else
                RequestBanner(LocalizationDB.FormatT("Куплено: {0}", "Purchased: {0}", LocalizationDB.Tr(WeaponCatalog[catalogIndex].TitleRu)), 2.6f);
            if (wt == WeaponType.SolderingIron)
            {
                TryTriggerStoryBeat(1 << 4, LocalizationDB.T(
                    "Петрович: На ручке мои инициалы. Всю мастерскую по этажам растащили?",
                    "Petrovich: My initials on the handle. Did they split my whole workshop between floors?",
                    "彼得罗维奇：把手上还刻着我的名字。他们把我的车间拆散，分到各层了？"), 3.8f, queue: true);
                if (HasElevatorKeycard)
                {
                    TryTriggerStoryBeat(1 << 5, LocalizationDB.T(
                        "Вероника: Теперь вас пустят в техчасть. Щиток слева от северного лифта.",
                        "Veronika: You can get into Maintenance now. The panel’s left of the north lift.",
                        "维罗妮卡：现在可以进技术区了。控制箱在北边电梯的左侧。"), 4f, queue: true);
                }
            }
            return true;
        }

        public bool TryBuyKeycard()
        {
            if (HasElevatorKeycard) return false;
            if (!TrySpendCash(CurrentKeycardPrice)) return false;
            HasElevatorKeycard = true;
            OnEconomyChanged?.Invoke();
            if (HasSolderingIron)
            {
                TryTriggerStoryBeat(1 << 5, LocalizationDB.T(
                    "Вероника: Пропуск ваш. В техчасти найдите щиток слева от северного лифта.",
                    "Veronika: Here’s your pass. In Maintenance, look left of the north lift for the panel.",
                    "维罗妮卡：拿好通行证。去技术区，控制箱在北边电梯的左侧。"), 4f, queue: false);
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

        internal void AddRareFrog()
        {
            PocketRareFrogs = AddClamped(PocketRareFrogs, 1);
            AddPocketFrog();
        }

        public void AddPocketFrog()
        {
            PocketFrogCount = AddClamped(PocketFrogCount, 1);
            if (Onboarding == OnboardingStep.CatchFrogs) AdvanceOnboarding(OnboardingStep.DepositFrogs);
            if (CurrentFloor <= 1)
            {
                TryTriggerStoryBeat(1 << 0, LocalizationDB.T(
                    "Петрович: А ну-ка… Jabba-98. Моя пайка! Я ж им сам эти лапы приделал.",
                    "Petrovich: Hang on… Jabba-98. That’s my soldering! I put those legs on myself.",
                    "彼得罗维奇：等等……Jabba-98。这焊点是我的！这几条腿还是我亲手装的。"), 4.0f, queue: false);
            }
            OnEconomyChanged?.Invoke();
        }

        public int PocketFrogPayout => PocketFrogValue;

        internal string GetArsenalPrompt(bool bossActive)
        {
            if (bossActive)
                return LocalizationDB.T("[E] Проверить доступ в арсенал", "[E] Check arsenal access", "[E] 查看军械库权限");
            if (PocketFrogCount == 0)
                return LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级");
            return string.Format(LocalizationDB.T(
                "[E] Сдать жабычей за ${0} и открыть арсенал",
                "[E] Sell bug-frogs for ${0} and open the arsenal",
                "[E] 上交故障蛙领取 ${0} 并打开军械库"), PocketFrogPayout);
        }

        internal void OpenArsenal(bool bossActive)
        {
            if (bossActive)
            {
                RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f);
                return;
            }
            DepositPocketFrogs();
            SetScreen(GameScreen.Shop);
        }

        public int DepositPocketFrogs()
        {
            if (PocketFrogCount <= 0) return 0;
            if (CurrentFloor == 1) FloorThreatDirector.Instance?.FieldWork();
            int payout = PocketFrogPayout;
            int count = PocketFrogCount;
            PocketFrogCount = 0;
            PocketRareFrogs = 0;
            AddCash(payout, LocalizationDB.FormatT("Сдано жабычей: {0}", "Bug-frogs deposited: {0}", count));
            if (CurrentFloor != 1) return payout;
            TryTriggerStoryBeat(FirstTrackerDeposit, LocalizationDB.T(
                "Баг-трекер: Жабыч опознал Петровича.\nПетрович: Так. А кто кого сдал?",
                "Bug Tracker: Bug-frog identified Petrovich.\nPetrovich: Wait. Who turned whom in?",
                "漏洞追踪器：漏洞蛙认出了彼得罗维奇。\n彼得罗维奇：等会儿，到底谁把谁交上去了？"), 4.2f, queue: true);
            if (Onboarding <= OnboardingStep.DepositFrogs) AdvanceOnboarding(OnboardingStep.BuyNet);
            return payout;
        }

        public void AdvanceOnboarding(OnboardingStep step)
        {
            if (step <= Onboarding) return;
            Onboarding = step;
            OnOnboardingChanged?.Invoke(step);
        }

        // A world message carries the ending and wallet, but no signed decision
        // or receipt. Preserve the shared cash and let a successor choose the
        // outcome without paying a second time. No change to network or save DTOs.
        internal bool SharedLiftAct { get; set; }
        internal bool ReceivedLiftWorld { get; private set; }
        private bool _withdrawLiftAct, _deferredLiftAct;

        internal void ReceiveLiftAct(ElevatorBossState state)
        {
            if (CurrentFloor != 1) return;
            bool waiting = SharedLiftAct;
            ReceivedLiftWorld = true;
            BossDefeated = state == ElevatorBossState.Defeated;
            BossEscapedPursuit = state == ElevatorBossState.EscapedPursuit;
            SharedLiftAct = BossDefeated || BossEscapedPursuit;
            IsFloor2Unlocked = BossEscapedPursuit;
            Verdict = AgentVerdict.Pending;
            VerdictPayout = null;
            ReportNeedsSave = false;
            if (CurrentScreen is GameScreen.Victory or GameScreen.EscapeDossier) _withdrawLiftAct = true;
            if (!waiting && SharedLiftAct && CurrentScreen == GameScreen.Playing)
                QueueBanner(HostLiftHint, 4f);
        }

        private string HostLiftHint => GameSaveSystem.DetachedGuest
            ? GameSaveSystem.DisconnectedHint
            : Verdict != AgentVerdict.Pending
            ? LocalizationDB.T("Акт подписан. Дождись ведущего у лифта.",
                "Report signed. Wait for the host at the lift.", "报告已签署。请在电梯旁等房主。")
            : LocalizationDB.T("Акт подписывает ведущий. Поедете вместе.",
                "The host signs the report. You ride together.", "由房主签署报告。大家一起乘电梯。");

        internal bool CheckLiftAuthority()
        {
            if (CurrentFloor != 1 || CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending) return false;
            bool guest = GameSaveSystem.HostOwnsCheckpoint;
            if (!guest && !_withdrawLiftAct) return true;
            _withdrawLiftAct = false;
            if (CurrentScreen is GameScreen.EscapeDossier or GameScreen.Victory)
            {
                _deferredLiftAct = true;
                SetScreen(GameScreen.Playing);
                if (guest) RequestBanner(HostLiftHint, 4f);
            }
            return false;
        }

        // Flat premium on the single signed receipt. Neither opening the act
        // nor restoring a shared/paid act can mint a second cash event.
        internal const int AgentStopPremium = 500;
        internal bool HasAgentPremium => BossDefeated && !BossEscapedPursuit && !SharedLiftAct;

        // Both signatures include the premium, but the wallet can fill up.
        // Show the real credits on the act rather than promise money that won't fit.
        internal bool LiftPayoutCapped =>
            (long)Cash + ComputeActivePayout(1500, false) + AgentStopPremium > int.MaxValue;

        private (int reward, int credit) VerdictPayment(AgentVerdict verdict)
        {
            int basis = verdict == AgentVerdict.Contained ? 1500 : verdict == AgentVerdict.Released ? 900 : 0;
            int reward = ComputeActivePayout(basis, false);
            if (basis > 0 && HasAgentPremium) reward = AddClamped(reward, AgentStopPremium);
            return (reward, AddClamped(Cash, reward) - Cash);
        }

        public int QuoteBossVerdict(AgentVerdict verdict) =>
            SharedLiftAct || GameSaveSystem.HostOwnsCheckpoint ? 0 : VerdictPayment(verdict).credit;

        public void ApplyBossVerdict(AgentVerdict verdict)
        {
            if ((verdict != AgentVerdict.Contained && verdict != AgentVerdict.Released) || !CheckLiftAuthority()) return;
            if (Verdict != AgentVerdict.Pending)
            {
                IsFloor2Unlocked = true;
                if (CurrentScreen == GameScreen.EscapeDossier) SetScreen(GameScreen.Victory);
                return;
            }
            if (!BossDefeated && !BossEscapedPursuit) return;
            Verdict = verdict;
            IsFloor2Unlocked = true;
            bool contained = verdict == AgentVerdict.Contained;
            if (!contained) SecurityLevel = 0f;
            if (SharedLiftAct)
            {
                ClearCredit();
                VerdictPayout = null;
                ReportNeedsSave = false;
                SetScreen(GameScreen.Victory);
                return;
            }
            // AddCash can synchronously pay a contract too. Capture just this line before dispatch.
            var payment = VerdictPayment(verdict);
            VerdictPayout = payment.credit;
            ReportNeedsSave = HasStartedShift && !GameSaveSystem.PersonalSlotProtected;
            PayStyled(payment.reward, contained
                ? LocalizationDB.T("Протокол контейнирования", "Containment protocol", "收容协议")
                : LocalizationDB.T("Тревога СБ сброшена", "Security alert wiped", "安保警报已解除"));
            TryTriggerStoryBeat(1 << 7, LocalizationDB.T("Петрович: Подписал.", "Petrovich: Signed.", "彼得罗维奇：签好了。")
                + " +$" + payment.credit, 4.6f, queue: false);
            SetScreen(GameScreen.Victory);
        }

        public void RequestBanner(string text, float duration = 3.2f)
        {
            if (!string.IsNullOrEmpty(text))
            {
                OnBannerRequested?.Invoke(text, duration);
            }
        }

        private string GuruDirections(int price) => string.Format(LocalizationDB.T(
            "Пропуск: ${0} или ${1} с чипом.\nЧип у Гуру в западном крыле.",
            "Pass: ${0} or ${1} with a chip.\nThe Guru in the west wing has it.",
            "通行证原价 ${0}，有芯片只要 ${1}。\n芯片在西翼的大师手里。"), CurrentKeycardPrice, price);

        private string _briefingBaitFeedback;
        private float _briefingBaitUntil;

        // A failed G during Veronika's explanation must not clear the remaining
        // lines, or queue obsolete instructions behind a fifteen-second briefing.
        internal void BaitFeedback(string text, float duration)
        {
            if (CurrentFloor == 1 && VeronikaBoothController.Instance && VeronikaBoothController.Instance.ExplainingLift)
            {
                _briefingBaitFeedback = text;
                _briefingBaitUntil = Time.unscaledTime + duration;
                return;
            }
            RequestBanner(text, duration);
        }

        private static string NorthLiftDirections()
        {
            var player = HowToVibeCoder.Player.PlayerFPSController.Instance;
            if (player)
            {
                var pos = player.transform.position;
                if (pos.y < -.34f)
                    return LocalizationDB.T("Поднимись в холл. Ищи указатель «Северный лифт».",
                        "Go upstairs to the lobby. Look for the North Lift sign.", "上楼到大厅，寻找北侧电梯的指示牌。");
                if (pos.z > -7.5f)
                {
                    if (Mathf.Abs(pos.x) > 4f || pos.z < 0f)
                        return LocalizationDB.T("Пройди через зелёный шлюз к северному лифту.",
                            "Go through the green gate to the north lift.", "穿过绿色闸门前往北侧电梯。");
                    return LocalizationDB.T("Нужен северный лифт. Обойди шахту со стороны оранжевого KYC.",
                        "Find the north lift. Go around the shaft past the orange KYC desk.", "绕过橙色 KYC 机台，前往井道背面的北侧电梯。");
                }
                if (pos.z > -9.4f && Mathf.Abs(pos.x) > 4f)
                    return LocalizationDB.T("Пройди ещё немного за шлюз.\nОбогни шахту со стороны искр.",
                        "Walk past the gate. Round the shaft\non the side with the sparks.", "穿过闸门往前走，\n从冒火花的一侧绕过电梯井。");
                if (Mathf.Abs(pos.x) > 4f)
                    return LocalizationDB.T("Поверни к центру зала. Ищи искры у лифта.",
                        "Turn toward the middle of the hall. Look for sparks by the lift.", "转向大厅中央，寻找电梯旁的火花。");
            }
            return LocalizationDB.T("Открой щиток слева от дверей [E]. Припаяй четыре контакта.",
                "Open the panel left of the doors [E]. Solder all four pins.", "打开电梯门左侧的控制箱 [E]，焊好四个触点。");
        }

        internal enum ObjectiveStop { None, Reception, DeskFrog, Tracker, Jobs, Beacon, Panel, WestRack, Seat, HireChoice }

        public string GetCurrentObjectiveText() => ResolveObjective(out _);

        // Choose the instruction and its physical destination together.
        // Reading the objective for a banner must not overwrite HUD navigation.
        internal string ResolveObjective(out ObjectiveStop stop)
        {
            stop = ObjectiveStop.None;
            if (CurrentFloor > 1) return CampaignHud.Source?.ObjectiveText ?? string.Empty;
            if ((BossDefeated || BossEscapedPursuit) && GameSaveSystem.HostOwnsCheckpoint) return HostLiftHint;
            if (IsFloor2Unlocked && Verdict != AgentVerdict.Pending)
                return LocalizationDB.T("Садись в северный лифт. На втором этаже найди Алису.", "Take the north lift. Find Alice on Floor 2.", "乘北侧电梯上二楼，找到爱丽丝。");
            if (BossDefeated || BossEscapedPursuit)
                return LocalizationDB.T("Выбери вердикт для ИИ-Агента v0.1.", "Choose a verdict for AI Agent v0.1.", "为 AI 特工 v0.1 做出裁决。");
            if (ElevatorRepaired || (ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive))
                return LocalizationDB.T("Разберись с ИИ-Агентом у северного лифта.", "Face the AI Agent at the north lift.", "应对北侧电梯前的 AI 特工。");

            // Read the live facts, not just the tutorial ordinal: the player can use G
            // before meeting HR, drop a coder, load mid-lure or skip the net entirely.
            if (CarriedCoder)
            {
                if (Narrative.HireRelay.Guest(this)) return Narrative.HireRelay.Goal(this);
                bool seatOpen = WestUnlocked && InteractableStation.HasVacantDesk;
                stop = seatOpen ? ObjectiveStop.HireChoice : ObjectiveStop.Reception;
                if (CarriedCoder is VibeCoderNPC courier && FulfillsHire(courier.Species, true))
                {
                    if (ActiveContractIndex == 2)
                    {
                        stop = ObjectiveStop.Reception;
                        return LocalizationDB.T("Это Крипто-Бро.\nОтнеси его Веронике [E] за премией.",
                            "You caught a Crypto Bro.\nTake him to Veronika [E] for the bonus.", "这是加密货币玩家。\n送给维罗妮卡 [E]，领取合约奖金。");
                    }
                    return seatOpen
                        ? LocalizationDB.T("Редкий кодер подходит для контракта.\nК Веронике или за стол на западе [E].",
                            "This rare coder qualifies.\nUse HR or a west desk [E].", "这名稀有程序员符合合约要求。\n送到人事部或西翼空位 [E]。")
                        : LocalizationDB.T("Редкий кодер подходит для контракта.\nОтнеси его Веронике [E].",
                            "This rare coder qualifies.\nTake him to Veronika [E].", "这名稀有程序员符合合约要求。\n送给维罗妮卡 [E]。");
                }
                if (ActiveContractIndex == 0 && SeatedCodersCount < 2 && seatOpen)
                {
                    stop = ObjectiveStop.Seat;
                    return string.Format(LocalizationDB.T("MVP: за столами {0}/2.\nПосади кодера на западе [E].",
                        "MVP: {0}/2 seated.\nSeat the coder at a west desk [E].", "MVP：{0}/2 人已就座。\n把程序员安置在西翼空位 [E]。"), SeatedCodersCount);
                }
                var hire = CarriedCoder as VibeCoderNPC;
                if (hire && seatOpen && CodersCaughtThisShift == 0)
                {
                    var species = hire.Species;
                    float rate = EconomyProgressionConfig.GetOpenSpaceIncomePerSecond(species.Rarity, species.Bounty);
                    int perMinute = Mathf.RoundToInt(rate * 60f * GetActivePassiveStats().DeskIncomeMultiplier);
                    return string.Format(hire.IsShiny
                        ? LocalizationDB.T("HR: ${0} и крутилка. Стол: ${1},\nдалее ${2}/мин. Техдолг растёт.",
                            "HR: ${0} + spin. Desk: ${1},\nthen ${2}/min. Tech debt rises.",
                            "人事部：${0} 和转盘。工位：${1}，\n再赚 ${2}/分钟，技术债务持续增加。")
                        : LocalizationDB.T("HR: ${0} сразу. Стол: ${1} сейчас,\nпотом ${2}/мин. Техдолг растёт.",
                        "HR: ${0} now. Desk: ${1} now,\nthen ${2}/min. Tech debt rises.",
                        "人事部：立得 ${0}。工位：先拿 ${1}，\n再赚 ${2}/分钟，技术债务持续增加。"),
                        HrOffer(hire), InteractableStation.SeatingBonus, perMinute);
                }
                string hr = hire ? string.Format(hire.IsShiny
                    ? LocalizationDB.T("Вероника [E]: ${0} и крутилка.", "Veronika [E]: ${0} and a spin.", "维罗妮卡 [E]：${0} 和转盘机会。")
                    : LocalizationDB.T("Вероника [E]: сейчас ${0}.", "Veronika [E]: ${0} now.", "维罗妮卡 [E]：现在可得 ${0}。"), HrOffer(hire))
                    : LocalizationDB.T("К Веронике [E].", "Go to Veronika [E].", "找维罗妮卡 [E]。");
                if (!WestUnlocked)
                    return hr + "\n" + LocalizationDB.T("Столы пока за закрытым шлюзом.",
                        "The desks are behind a locked gate.", "工位还在关闭的闸门后面。");
                return hr + "\n" + (seatOpen
                    ? string.Format(LocalizationDB.T("Стол [E]: ${0}, доход и техдолг.", "Desk [E]: ${0}, income and tech debt.",
                        "西翼工位 [E]：${0}、持续收入和技术债务。"), InteractableStation.SeatingBonus)
                    : LocalizationDB.T("На западе все места заняты.", "All west desks are taken.", "西翼已无空位。"));
            }
            switch (ArrivalStage)
            {
                case Arrival.Lobby:
                    return LocalizationDB.T("Подойди к лифту и вызови его [E].",
                        "Walk up to the lift. Call it [E].", "走到电梯前，按 [E] 呼叫。");
                case Arrival.FindStairs:
                    if (Narrative.TicketSeventeen.CanReadCarbon(this))
                        return Narrative.TicketSeventeen.Marked(this)
                            ? LocalizationDB.T("Вернись к лестнице у входа.\n[N] Копия в кармане",
                                "Take the stairs by the entrance.\n[N] Pocketed copy", "回到入口旁的楼梯。\n[N] 查看随身副本")
                            : LocalizationDB.T("Вернись к лестнице у входа.\n[N] Прочитать заявку 17",
                                "Take the stairs by the entrance.\n[N] Read ticket 17", "回到入口旁的楼梯。\n[N] 阅读 17 号工单");
                    return LocalizationDB.T("Вернись к лестнице у входа.",
                        "Take the stairs by the entrance.", "回到入口旁的楼梯。");
                case Arrival.Climb:
                    return LocalizationDB.T("Поднимись в холл первого этажа.",
                        "Go up to the first-floor lobby.", "沿楼梯上到一楼大厅。");
                case Arrival.Reception when TotalCodersSoldToHr > 0:
                    stop = ObjectiveStop.Reception;
                    return LocalizationDB.T("Кодера приняли. Теперь спроси\nВеронику о лифте [E].",
                        "Hire accepted. Ask Veronika\nabout the lift [E].", "程序员已入职。\n找维罗妮卡打听电梯 [E]。");
                case Arrival.Reception:
                    stop = ObjectiveStop.Reception;
                    return LocalizationDB.T("Найди Веронику за стойкой отдела кадров.",
                        "Find Veronika at the HR desk.", "去人事部前台找维罗妮卡。");
            }
            if (VeronikaBoothController.Instance && VeronikaBoothController.Instance.ExplainingLift)
            {
                if (Time.unscaledTime < _briefingBaitUntil) return _briefingBaitFeedback;
                if (WestUnlocked && !EastUnlocked && !FreeWifiBaitActive && !InOutage)
                {
                    stop = ObjectiveStop.Beacon;
                    return LocalizationDB.T("Сачок у тебя. За кофейней слева\nвключи бесплатный Wi-Fi.",
                        "Net ready. Turn on free Wi-Fi\npast the coffee bar on the left.", "捕网到手。去左侧咖啡吧后面\n打开免费 Wi-Fi。");
                }
                return LocalizationDB.T("Узнай у Вероники, как попасть наверх.",
                    "Ask Veronika how to get upstairs.", "问问维罗妮卡怎么上楼。");
            }
            if (Narrative.TicketSeventeen.Running(this))
                return Narrative.TicketSeventeen.Directions(this);
            // Don't send the player away from the working repair prompt.
            if (InOutage && Player.PlayerFPSController.Instance &&
                Player.PlayerFPSController.Instance.CurrentInteractable is InteractableStation repair &&
                repair.Kind is StationKind.ServerRack or StationKind.BugTerminal && repair.CanInteract())
                return LocalizationDB.T("После ремонта столы снова\nначнут приносить доход.",
                    "After the repair your desks\nwill earn money again.", "修复后，工位将恢复收入。");
            if (Narrative.TicketSeventeen.Interrupted(this))
            {
                if (Narrative.TicketSeventeen.NearWestRack)
                {
                    stop = ObjectiveStop.WestRack;
                    return LocalizationDB.T("Устрани P1 на серверной стойке\nу ксерокса 17 [E].",
                        "Fix P1 at the server rack\nby copier 17 [E].", "到 17 号复印机旁的服务器机柜\n修复 P1 故障 [E]。");
                }
                stop = ObjectiveStop.Tracker;
                return LocalizationDB.T("Устрани P1 в баг-трекере [E].\nЗаявка 17 сохранена.",
                    "Fix P1 at the bug tracker [E].\nTicket 17 is on hold.", "在漏洞追踪器修复 P1 故障 [E]。\n工单 17 进度已保留。");
            }
            // The pass is not a repair. In the west office keep the
            // nearby P1 rack visible; at the lift leave the panel usable.
            if (NorthUnlocked && !(InOutage && Narrative.TicketSeventeen.NearWestRack))
            {
                stop = ObjectiveStop.Panel;
                return NorthLiftDirections();
            }
            if (InOutage)
            {
                if (Narrative.TicketSeventeen.NearWestRack)
                {
                    stop = ObjectiveStop.WestRack;
                    return LocalizationDB.T("Поставь хотфикс на стойке\nу ксерокса 17 [E].",
                        "Deploy a hotfix on the rack\nby copier 17 [E].", "在 17 号复印机旁的机柜\n部署热修复 [E]。");
                }
                stop = ObjectiveStop.Tracker;
                return LocalizationDB.T("Устрани аварию P1 в Баг-трекере у ресепшена [E].",
                    "Fix the P1 outage at the Bug Tracker by reception [E].", "在前台旁的漏洞追踪器修复 P1 故障 [E]。");
            }
            if (NeedsTrackerVisit)
            {
                stop = ObjectiveStop.Tracker;
                return LocalizationDB.T("Сдай улов [E] в баг-трекер слева от стойки, рядом с доской.",
                    "Deposit the catch [E] by the board to the left of the HR desk.", "在前台左侧白板旁的追踪器提交漏洞蛙 [E]。");
            }

            bool handled = TotalCodersSoldToHr > 0 || SeatedCodersCount > 0;
            int purchase = SuggestedShopItem;
            if (purchase == WeaponCatalog.Length)
            {
                stop = ObjectiveStop.Reception;
                return LocalizationDB.T("Купи пропуск СБ у Вероники [E].", "Buy a Security Pass from Veronika [E].",
                    "找维罗妮卡购买安保通行证 [E]。");
            }
            if (purchase == 2)
            {
                stop = ObjectiveStop.Reception;
                if (EastUnlocked && !HasElevatorKeycard && handled && ActiveContractIndex < 0)
                    return LocalizationDB.T("Купи паяльник у Вероники [E].\nЗа кулером открылось восточное крыло.",
                        "Buy the iron from Veronika [E].\nThe east wing past the cooler is open.", "找维罗妮卡买电烙铁 [E]。\n饮水机后面的东翼已开放。");
                return LocalizationDB.T("Купи паяльник у Вероники [E].", "Buy a soldering iron from Veronika [E].",
                    "找维罗妮卡购买电烙铁 [E]。");
            }

            if (CanFundIronAtHr)
            {
                stop = ObjectiveStop.Reception;
                return LocalizationDB.T("Пропуск есть. За грантом к Веронике [E].\nВ магазине хватит на паяльник.",
                    "Pass secured. Visit Veronika [E].\nHer grant covers the iron.", "已有通行证。找维罗妮卡领补贴 [E]。\n补贴够买烙铁。");
            }

            var coders = VibeCoderManager.Instance?.ActiveCoders;
            bool available = false;
            bool subdued = false, airborne = false;
            bool nearBeacon = false, approachingBeacon = false, catchInProgress = false;
            for (int i = 0; coders != null && i < coders.Count; i++)
            {
                var coder = coders[i];
                if (!coder || coder.State == CoderAIState.SeatedAtDesk || coder.State == CoderAIState.Carried) continue;
                if (coder.IsThrown && coder.LocalHirePose)
                {
                    airborne = true;
                    continue;
                }
                if (coder.State == CoderAIState.Subdued && !coder.IsThrown)
                {
                    if (FulfillsHire(coder.Species, true))
                        return string.Format(LocalizationDB.T("Для контракта: {0}.\nПодойди и возьми кодера [E].",
                            "Contract match: {0}.\nMove closer and pick up [E].", "符合合约：{0}。\n靠近并抱起程序员 [E]。"), LocalizationDB.Tr(coder.Species.NameRu));
                    subdued = true;
                }
                available = true;
                if (coder.State == CoderAIState.LuredAtBait)
                {
                    if ((coder.transform.position - ActiveBaitPosition).sqrMagnitude <= 9f) nearBeacon = true;
                    else approachingBeacon = true;
                }
                // A hit makes the first hire leave the lure. Another hire still
                // walking in must not turn a live catch back into a wait prompt.
                else if (coder.Ego < 100f && coder.LocalHirePose &&
                    (coder.State == CoderAIState.Fleeing || coder.State == CoderAIState.Combat))
                    catchInProgress = true;
            }
            if (subdued)
                return LocalizationDB.T("Подойди к оглушённому кодеру и возьми его [E].",
                    "Approach the stunned coder and pick them up [E].", "靠近被击晕的程序员，按 [E] 抱起。");
            if (airborne && !available)
                return LocalizationDB.T("Подбери кодера после приземления [E].",
                    "Pick up the coder after landing [E].", "等程序员落地后再抱起 [E]。");
            bool guru = handled && !HasElevatorKeycard && !HasGuruAccessChip &&
                FloorThreatDirector.Instance && FloorThreatDirector.Instance.Guru;
            int withChip = guru ? EconomyProgressionConfig.GetKeycardPrice(true,
                EconomyProgressionConfig.GetPlayerCount()) : 0;
            if (guru && Cash >= withChip && !FreeWifiBaitActive)
                return GuruDirections(withChip);
            if (CanSuggestBoard)
            {
                stop = ObjectiveStop.Jobs;
                if (HasElevatorKeycard)
                    return string.Format(LocalizationDB.T("На паяльник не хватает ${0}.\nДоска у HR [E]. Заявка 17: +${1}.",
                        "Need ${0} more for the iron.\nHR board [E]. Ticket 17: +${1}.",
                        "买烙铁还差 ${0}。\n去人事部旁的公告板 [E]。工单 17：+${1}。"),
                        GetEffectivePrice(WeaponCatalog[2]) - Cash, Narrative.TicketSeventeen.Fee);
                if (UnclaimedTicket)
                    return string.Format(LocalizationDB.T("До пропуска ещё ${0}. Доска у HR [E].\nЗаявка 17 с ПИН-кодом: +${1}.",
                        "Pass: ${0} more. Board by HR [E].\nTicket 17: PIN puzzle, +${1}.",
                        "通行证还差 ${0}。去人事部旁的公告板 [E]。\n工单 17：密码谜题，报酬 +${1}。"),
                        CurrentKeycardPrice - Cash, Narrative.TicketSeventeen.Fee);
                return string.Format(LocalizationDB.T("До пропуска не хватает ${0}.\nПодработка на доске слева от HR [E].",
                    "You need ${0} more for the pass.\nOptional jobs left of HR [E].", "通行证还差 ${0}。\n人事部左侧的公告板上有兼职 [E]。"), CurrentKeycardPrice - Cash);
            }
            if (TeachingFirstCatch && approachingBeacon && !nearBeacon && !catchInProgress)
                return LocalizationDB.T("Следи за маячком.\nДай кодеру подойти к нему.",
                    "Watch the beacon.\nLet the coder come to it.", "看着信标。\n等程序员走过去。");
            if (!available && FreeWifiBaitActive)
            {
                var player = HowToVibeCoder.Player.PlayerFPSController.Instance;
                float gap = player ? VibeCoderManager.RetreatRemaining(player.transform.position, ActiveBaitPosition) : 0f;
                if (gap > 0f)
                {
                    // Round up: the last step must never read "0 m" before the spawn.
                    int metres = Mathf.CeilToInt(gap);
                    if (TeachingDeskCatch && (!LanCoopSession.Instance || !LanCoopSession.Instance.IsCoopActive))
                        return string.Format(LocalizationDB.T("Wi-Fi включён. Отойди ещё на {0} м.\nСмотри на маячок из дверей.",
                            "Wi-Fi is on. Step back {0} m.\nWatch the beacon from the doorway.",
                            "Wi-Fi 已开启。再后退 {0} 米。\n从门口观察信标。"), metres);
                    return string.Format(ActiveBaitOrigin == WifiBaitOrigin.Desk
                        ? LocalizationDB.T("Wi-Fi включён. Отойди к кофе ещё на {0} м,\nчтобы кодер вышел к маячку.",
                            "Wi-Fi is on. Back up {0} m toward the coffee bar\nto draw a coder to the beacon.",
                            "Wi-Fi 已开启。朝咖啡机再退 {0} 米，\n程序员就会走向信标。")
                        : LocalizationDB.T("Отойди от приманки ещё на {0} м,\nчтобы вышел кодер.",
                            "Back away another {0} m from the bait\nto draw a coder out.", "离诱饵再远 {0} 米，程序员就会出来。"), metres);
                }
                return LocalizationDB.T("Дождись кодера у приманки. Не подходи, пока он не выйдет.",
                    "Watch the bait. Keep your distance until a coder comes out.", "盯住诱饵，等程序员出来再靠近。");
            }
            if (!available && !handled && !WestUnlocked && !HasElevatorKeycard)
            {
                if (Cash >= GetEffectivePrice(WeaponCatalog[0]))
                {
                    stop = ObjectiveStop.Reception;
                    return LocalizationDB.T("Купи сачок у Вероники за $15 [E]. Откроется западное крыло.",
                        "Buy the $15 net from Veronika [E] to open the west wing.", "找维罗妮卡花 $15 买捕网 [E]，打开西翼。");
                }
                if (Onboarding >= OnboardingStep.BuyNet && _microGrantCooldown <= 0f)
                {
                    stop = ObjectiveStop.Reception;
                    return LocalizationDB.T("Открой магазин у Вероники [E]. Гранта HR хватит на сачок.",
                        "Open Veronika’s shop [E]. The HR grant covers a net.", "打开维罗妮卡的商店 [E]。人事补贴足够买捕网。");
                }
                if (Onboarding >= OnboardingStep.BuyNet && _microGrantCooldown > 0f)
                {
                    if (BaitStock == 0) stop = ObjectiveStop.Reception;
                    return BaitStock > 0
                        ? LocalizationDB.T("Сачок подождёт. Поставь Wi-Fi в холле [G].",
                            "Skip the net for now. Set Wi-Fi bait in the lobby [G].", "先不用捕网。在大厅放置 Wi-Fi 诱饵 [G]。")
                        : LocalizationDB.T("Забери бесплатную приманку у Вероники [E].",
                            "Get free bait from Veronika [E].", "找维罗妮卡免费领取诱饵 [E]。");
                }
                if (BugFrogManager.Instance && BugFrogManager.Instance.HasDeskFrog)
                {
                    stop = ObjectiveStop.DeskFrog;
                    return LocalizationDB.T("Наведи прицел на жабыча на стойке и нажми [E].",
                        "Aim at the bug-frog on the HR counter and press [E].", "瞄准前台柜台上的漏洞蛙，按 [E] 抓住。");
                }
                if (!BugFrogManager.Instance || BugFrogManager.Instance.UncaughtOnFloor > 0)
                    return LocalizationDB.T("Поймай жабыча у ресепшена [E]. Сачок пока не нужен.",
                        "Catch a bug-frog near reception [E]. No net needed yet.", "在前台附近抓一只漏洞蛙 [E]，暂时不需要网。");
            }
            if (!available)
            {
                if (WestUnlocked)
                {
                    stop = ObjectiveStop.Beacon;
                    if (handled && !HasElevatorKeycard && ActiveContractIndex < 0)
                    {
                        int gap = (guru ? withChip : CurrentKeycardPrice) - Cash;
                        if (gap > 0) return string.Format(guru
                            ? LocalizationDB.T("До пропуска с чипом ещё ${0}.\nВключи маячок Wi-Fi [E].",
                                "Need ${0} more with the chip.\nTurn on the Wi-Fi beacon [E].", "用芯片买通行证还差 ${0}。\n按 [E] 开启无线信标。")
                            : LocalizationDB.T("До пропуска ещё ${0}.\nВключи маячок Wi-Fi [E].",
                                "Need ${0} more for the pass.\nTurn on the Wi-Fi beacon [E].", "通行证还差 ${0}。\n按 [E] 开启无线信标。"), gap);
                    }
                    var player = HowToVibeCoder.Player.PlayerFPSController.Instance;
                    if (player && player.transform.position.x < -9.6f)
                        return LocalizationDB.T("У западных столов включи Wi-Fi\nна оранжевом маячке [E].",
                            "At the west desks, turn on the\norange Wi-Fi beacon [E].", "在西翼工位区，按 [E] 开启\n橙色无线信标。");
                    return LocalizationDB.T("Мимо кофе в западное крыло.\nВключи Wi-Fi на маячке [E].",
                        "Past the coffee bar to the west wing.\nTurn on Wi-Fi at the beacon [E].", "经过咖啡机前往西翼。\n在信标上开启 Wi-Fi [E]。");
                }
                if (BaitStock == 0) stop = ObjectiveStop.Reception;
                return BaitStock > 0
                    ? LocalizationDB.T("Размести приманку с Wi-Fi [G] в холле на первом этаже.",
                        "Place Wi-Fi bait in the Floor 1 lobby [G].", "在一楼大厅放置 Wi-Fi 诱饵 [G]。")
                    : LocalizationDB.T("Пополни запас приманки у Вероники [E].",
                        "Restock bait at Veronika’s desk [E].", "找维罗妮卡补充诱饵 [E]。");
            }
            if (handled && !HasElevatorKeycard)
            {
                if (guru)
                    return Cash >= withChip ? GuruDirections(withChip) :
                        string.Format(LocalizationDB.T("С чипом Гуру пропуск стоит ${1}.\nНе хватает ${0}. Гуру на западе.",
                            "The Guru’s chip cuts the pass to ${1}.\nYou need ${0} more. Look west.",
                            "还需靠程序员赚 ${0}。\n拿到西翼大师的芯片后通行证只要 ${1}。"), withChip - Cash, withChip);
                return string.Format(LocalizationDB.T("До пропуска не хватает ${0}.\nПриводи кодеров к Веронике за деньги.",
                    "You need ${0} more for the pass.\nBring coders to Veronika for cash.", "通行证还差 ${0}。\n把程序员带给维罗妮卡换钱。"),
                    CurrentKeycardPrice - Cash);
            }
            if (HasWeapon(WeaponType.CaptureNet))
            {
                var gear = HowToVibeCoder.Player.WeaponSystem.Instance;
                if (!gear || gear.EquippedWeapon != WeaponType.CaptureNet)
                    return LocalizationDB.T("Достань сачок [1] и подойди к кодеру.",
                        "Equip your net [1] and approach a coder.", "装备捕网 [1]，靠近程序员。");
                if (TeachingFirstCatch && catchInProgress)
                    return LocalizationDB.T("Держись рядом с кодером.\nПродолжай ловить сачком [ЛКМ].",
                        "Stay close to the coder.\nKeep swinging the net [LMB].", "跟紧程序员。\n继续挥网 [左键]。");
                return TeachingFirstCatch && nearBeacon
                    ? LocalizationDB.T("Подойди к кодеру у маячка.\nВзмахни сачком несколько раз [ЛКМ].",
                        "Approach the coder by the beacon.\nSwing the net a few times [LMB].", "靠近信标旁的程序员。\n连续挥网几次 [左键]。")
                    : LocalizationDB.T("Подойди к кодеру вплотную.\nВзмахни сачком несколько раз [ЛКМ].",
                        "Get close to a coder.\nSwing the net a few times [LMB].", "靠近程序员。\n连续挥网几次 [左键]。");
            }
            return LocalizationDB.T("Подойди к кодеру. Бей ремнём [2] [ЛКМ],\nпока он не оглушён.",
                "Get close to a coder. Swing the belt [2] [LMB]\nuntil stunned.", "靠近程序员。挥动皮带 [2] [左键]，直到他被击晕。");
        }
    }
}
