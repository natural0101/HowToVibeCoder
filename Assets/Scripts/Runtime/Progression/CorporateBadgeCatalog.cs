using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Progression
{
    public enum BadgeRarity
    {
        Common = 0,
        Rare = 1,
        Epic = 2
    }

    public enum ConsumableId
    {
        Coffee3In1 = 0,
        AntiBugSpray = 1,
        BackupFloppy1998 = 2,
        RosinFlux = 3,
        DeadlineBar = 4
    }

    public enum KpiPactId
    {
        CrunchWeek = 0,
        StrictAudit = 1,
        LegacyMonolith = 2,
        ZeroBudget = 3,
        FridayDeploy = 4,
        NoGoldenParachute = 5
    }

    [Flags]
    public enum BadgeSpecialFlags
    {
        None = 0,
        TeamProximityBonus = 1 << 0,     // Best Teamlead Mug: bonus near ally or solo drone
        Lucky777DoubleChance = 1 << 1,   // Lucky 3.5" Floppy: 25% chance of bonus cash on the 777
        CameraGrace10s = 1 << 2,         // Reserved NDA flag; the active bonus is SecurityGainDelta
        HighStyleStaticDash = 1 << 3,    // Cooler-Punk 90s: S/S+ dashes shock with static
        FirstShotSwapBonus = 1 << 4,     // Dialup Card: +25% first shot after weapon switch
        Last3MinPayoutBonus = 1 << 5,    // Overtime Voucher: +18% cash in final 3 minutes
        ShredderCashBonus = 1 << 6       // Director Rubber Stamp: +25% cash when shredding badges
    }

    /// <summary>
    /// Passive bonuses granted by a corporate badge. Additive deltas (0.12f = +12%).
    /// </summary>
    [Serializable]
    public struct BadgePassiveModifiers
    {
        public float ReloadSpeedBonus;
        public float DeskIncomeBonus;
        public float BossAndSbDamageBonus;
        public float CommonCoderCashDelta;
        public float TechDebtGrowthDelta;
        public float SecurityGainDelta;
        public float ContractPayoutBonus;
        public float StylePointsBonus;
        public float SolderOverheatDelta;
        public float SynergyDamageBonus;
        public float PanelRepairSpeedBonus;
        public float CarrySpeedBonus;
        public float TurretDamageTakenDelta;
        public float MeleeCritBonus;
        public float ConsumableDurationBonus;
        public int BonusMaxHp;
        public float PagerCooldownDelta;
        public BadgeSpecialFlags SpecialFlags;
    }

    /// <summary>
    /// Definition of one corporate passive badge (15 total), shreddable for cash.
    /// </summary>
    [Serializable]
    public sealed class CorporateBadgeDef
    {
        public string Id;
        public BadgeRarity Rarity;
        public string NameRu;
        public string NameEn;
        public string EffectRu;
        public string EffectEn;
        public string EffectZh;
        public int ShopPrice;
        public int ShredCashValue;
        public BadgePassiveModifiers Modifiers;

        public string LocalizedName => LocalizationDB.T(NameRu, NameEn);
        public string LocalizedEffect => LocalizationDB.T(EffectRu, EffectEn, EffectZh);
    }

    /// <summary>
    /// Definition of one active tactical consumable (5 total).
    /// </summary>
    [Serializable]
    public sealed class ConsumableDef
    {
        public ConsumableId Id;
        public string NameRu;
        public string NameEn;
        public string EffectRu;
        public string EffectEn;
        public string EffectZh;
        public int ShopPrice;
        public int MaxCarry;
        public float DurationSeconds;
        public float CooldownSeconds;
        public bool InstantEffect;

        public string LocalizedName => LocalizationDB.T(NameRu, NameEn);
        public string LocalizedEffect => LocalizationDB.T(EffectRu, EffectEn, EffectZh);
    }

    /// <summary>
    /// Definition of one endgame "KPI-Pact" challenge modifier (6 total).
    /// </summary>
    [Serializable]
    public sealed class KpiPactDef
    {
        public KpiPactId Id;
        public string NameRu;
        public string NameEn;
        public string DescriptionRu;
        public string DescriptionEn;
        public string DescriptionZh;
        public float RewardMultiplierDelta;     // e.g. +0.25f => +25% reward
        public float SecurityMultiplierDelta;   // e.g. +0.30f => +30% SEC pressure
        public float TechDebtMultiplierDelta;   // e.g. +0.30f => +30% TechDebt speed
        public float ConsumablePriceDelta;      // e.g. +0.35f => +35% consumable price
        public float EliteHpMultiplierDelta;    // e.g. +0.25f => +25% elite HP
        public float SoftWipeRetentionOverride; // 0 = default (0.70f), >0 overrides retention (e.g. 0.50f)
        public bool UnlocksGoldenSkins;

        public string LocalizedName => LocalizationDB.T(NameRu, NameEn);
        public string LocalizedDescription => LocalizationDB.T(DescriptionRu, DescriptionEn, DescriptionZh);
    }

    /// <summary>
    /// Authoritative catalog of 15 Corporate Badges, 5 Consumables, and 6 KPI-Pact modifiers.
    /// </summary>
    public static class CorporateBadgeCatalog
    {
        public static readonly CorporateBadgeDef[] Badges =
        {
            new CorporateBadgeDef
            {
                Id = "mug_best_teamlead",
                Rarity = BadgeRarity.Rare,
                NameRu = "Кружка «Лучший тимлид»",
                NameEn = "\"Best Team Lead\" Mug",
                EffectRu = "В кооперативе перезарядка на 12% быстрее. Столы приносят на 10% больше, если напарник или дрон-стажёр в пределах 10 м.",
                EffectEn = "Reload 12% faster in co-op. Desks earn 10% more with a teammate or Intern Drone within 10 m.",
                EffectZh = "联机合作时装填速度提高 12%。队友或实习无人机在 10 米内时，工位收入提高 10%。",
                ShopPrice = 340,
                ShredCashValue = 220,
                Modifiers = new BadgePassiveModifiers
                {
                    ReloadSpeedBonus = 0.12f,
                    DeskIncomeBonus = 0.10f,
                    SpecialFlags = BadgeSpecialFlags.TeamProximityBonus
                }
            },
            new CorporateBadgeDef
            {
                Id = "wrinkled_tie",
                Rarity = BadgeRarity.Rare,
                NameRu = "Помятый галстук",
                NameEn = "Wrinkled Necktie",
                EffectRu = "Боссы этажей 2–4 и их уязвимые узлы получают на 15% больше урона. За обычных кодеров платят на 5% меньше.",
                EffectEn = "Deal 15% more damage to bosses on floors 2–4 and their weak points. Common coders pay 5% less.",
                EffectZh = "对第 2 至 4 层的首领及其弱点造成的伤害提高 15%。普通程序员的赏金减少 5%。",
                ShopPrice = 360,
                ShredCashValue = 240,
                Modifiers = new BadgePassiveModifiers
                {
                    BossAndSbDamageBonus = 0.15f,
                    CommonCoderCashDelta = -0.05f
                }
            },
            new CorporateBadgeDef
            {
                Id = "lucky_floppy_35",
                Rarity = BadgeRarity.Rare,
                NameRu = "Дискета 3.5\" на удачу",
                NameEn = "Lucky 3.5\" Floppy",
                EffectRu = "Дубликат скина в 777: шанс 25% удвоить выплату. Прокрутка за сияющего кодера: отдельный шанс 25% на денежный бонус.",
                EffectEn = "Duplicate skin on the 777? 25% chance of double cash. A shiny coder’s spin has a separate 25% chance to pay bonus cash.",
                EffectZh = "777 转出重复皮肤时，有 25% 的概率获得双倍现金。交出闪光程序员获得的转奖机会另有 25% 的概率奖励现金。",
                ShopPrice = 390,
                ShredCashValue = 260,
                Modifiers = new BadgePassiveModifiers
                {
                    SpecialFlags = BadgeSpecialFlags.Lucky777DoubleChance
                }
            },
            new CorporateBadgeDef
            {
                Id = "expired_nda",
                Rarity = BadgeRarity.Epic,
                NameRu = "Просроченный NDA",
                NameEn = "Expired NDA",
                EffectRu = "Договор истёк, а прикрытие осталось: внимание СБ растёт на 10% медленнее.",
                EffectEn = "The paperwork expired. Your cover didn't: SEC heat builds 10% slower.",
                EffectZh = "协议过期了，掩护还在：安保警戒值的增长速度降低 10%。",
                ShopPrice = 440,
                ShredCashValue = 300,
                Modifiers = new BadgePassiveModifiers
                {
                    SecurityGainDelta = -0.10f,
                    SpecialFlags = BadgeSpecialFlags.CameraGrace10s
                }
            },
            new CorporateBadgeDef
            {
                Id = "cooler_punk_90s",
                Rarity = BadgeRarity.Epic,
                NameRu = "Кулер-панк 90-х",
                NameEn = "90s Cooler-Punk",
                EffectRu = "Урон синергий +12%. При Стиле S или S+ рывок бьёт током, а Техдолг растёт на 20% медленнее.",
                EffectEn = "+12% synergy damage. At Style rank S or S+, dashes release a static shock and Tech Debt grows 20% slower.",
                EffectZh = "连锁伤害提高 12%。风格评级为 S 或 S+ 时，冲刺释放静电，技术债积累速度降低 20%。",
                ShopPrice = 480,
                ShredCashValue = 320,
                Modifiers = new BadgePassiveModifiers
                {
                    TechDebtGrowthDelta = -0.20f,
                    SynergyDamageBonus = 0.12f,
                    SpecialFlags = BadgeSpecialFlags.HighStyleStaticDash
                }
            },
            new CorporateBadgeDef
            {
                Id = "golden_pager_96",
                Rarity = BadgeRarity.Common,
                NameRu = "Пейджер из 96-го",
                NameEn = "1996 Belt Pager",
                EffectRu = "−20% перезарядки Пейджера Крыши и +8% скорости переноски.",
                EffectEn = "-20% Roof Pager cooldown and +8% carry movement speed.",
                ShopPrice = 310,
                ShredCashValue = 210,
                Modifiers = new BadgePassiveModifiers
                {
                    PagerCooldownDelta = -0.20f,
                    CarrySpeedBonus = 0.08f
                }
            },
            new CorporateBadgeDef
            {
                Id = "canteen_coupon",
                Rarity = BadgeRarity.Common,
                NameRu = "Талон в столовую",
                NameEn = "Cafeteria Meal Ticket",
                EffectRu = "Максимум здоровья выше на 15 HP. Усиления от расходников и облако спрея держатся на 25% дольше.",
                EffectEn = "Gain 15 max HP. Timed consumable buffs and gas clouds last 25% longer.",
                EffectZh = "生命上限增加 15 点。消耗品的增益和毒雾持续时间延长 25%。",
                ShopPrice = 280,
                ShredCashValue = 180,
                Modifiers = new BadgePassiveModifiers
                {
                    BonusMaxHp = 15,
                    ConsumableDurationBonus = 0.25f
                }
            },
            new CorporateBadgeDef
            {
                Id = "sysadmin_comb",
                Rarity = BadgeRarity.Common,
                NameRu = "Расчёска сисадмина",
                NameEn = "Sysadmin Beard Comb",
                EffectRu = "Пайка щитков идёт на 25% быстрее, а Техдолг растёт на 8% медленнее.",
                EffectEn = "Solder panels 25% faster. Tech Debt builds 8% slower.",
                EffectZh = "配电箱焊接速度提高 25%，技术债积累速度降低 8%。",
                ShopPrice = 340,
                ShredCashValue = 230,
                Modifiers = new BadgePassiveModifiers
                {
                    PanelRepairSpeedBonus = 0.25f,
                    TechDebtGrowthDelta = -0.08f
                }
            },
            new CorporateBadgeDef
            {
                Id = "pentium_mmx_keychain",
                Rarity = BadgeRarity.Rare,
                NameRu = "Брелок из Pentium MMX",
                NameEn = "Pentium MMX Keychain",
                EffectRu = "−15% перегрева Паяльника и +15% урона элементальных синергий.",
                EffectEn = "-15% Soldering Iron heat buildup and +15% synergy damage, including electrified puddles.",
                ShopPrice = 370,
                ShredCashValue = 250,
                Modifiers = new BadgePassiveModifiers
                {
                    SolderOverheatDelta = -0.15f,
                    SynergyDamageBonus = 0.15f
                }
            },
            new CorporateBadgeDef
            {
                Id = "laminated_pass_98",
                Rarity = BadgeRarity.Common,
                NameRu = "Ламинированный пропуск 98",
                NameEn = "Laminated 1998 Badge",
                EffectRu = "−15% скорости набора внимания СБ и +10% скорости переноски кодеров.",
                EffectEn = "-15% SEC heat buildup and +10% coder carry speed.",
                ShopPrice = 330,
                ShredCashValue = 220,
                Modifiers = new BadgePassiveModifiers
                {
                    SecurityGainDelta = -0.15f,
                    CarrySpeedBonus = 0.10f
                }
            },
            new CorporateBadgeDef
            {
                Id = "cdr_coaster",
                Rarity = BadgeRarity.Common,
                NameRu = "Подставка из CD-R",
                NameEn = "CD-R Desk Coaster",
                EffectRu = "+12% выплат по контрактам и +10% прироста очков Стиля.",
                EffectEn = "+12% contract payouts and +10% Style point gain.",
                ShopPrice = 300,
                ShredCashValue = 200,
                Modifiers = new BadgePassiveModifiers
                {
                    ContractPayoutBonus = 0.12f,
                    StylePointsBonus = 0.10f
                }
            },
            new CorporateBadgeDef
            {
                Id = "crt_cactus_pin",
                Rarity = BadgeRarity.Rare,
                NameRu = "Значок «Кактус у ЭЛТ»",
                NameEn = "CRT Cactus Pin",
                EffectRu = "−15% урона от турелей и дронов СБ, +10 макс. HP.",
                EffectEn = "-15% damage taken from SEC turrets and drones, +10 max HP.",
                ShopPrice = 360,
                ShredCashValue = 240,
                Modifiers = new BadgePassiveModifiers
                {
                    TurretDamageTakenDelta = -0.15f,
                    BonusMaxHp = 10
                }
            },
            new CorporateBadgeDef
            {
                Id = "dialup_business_card",
                Rarity = BadgeRarity.Rare,
                NameRu = "Визитка диалапщика",
                NameEn = "Dial-Up Business Card",
                EffectRu = "Первая атака после смены оружия наносит на 25% больше урона. Очки Стиля +12%.",
                EffectEn = "Your first attack after switching weapons deals 25% more damage. Earn 12% more Style points.",
                EffectZh = "切换武器后的首次攻击伤害提高 25%。获得的风格分提高 12%。",
                ShopPrice = 400,
                ShredCashValue = 270,
                Modifiers = new BadgePassiveModifiers
                {
                    StylePointsBonus = 0.12f,
                    SpecialFlags = BadgeSpecialFlags.FirstShotSwapBonus
                }
            },
            new CorporateBadgeDef
            {
                Id = "overtime_voucher",
                Rarity = BadgeRarity.Epic,
                NameRu = "Талон на овертайм",
                NameEn = "Overtime Voucher",
                EffectRu = "Контракты +8%, рост Техдолга +10%. Выплаты +18% после 7 мин смены, в последние 3 мин контракта, после ремонта лифта или победы над боссом.",
                EffectEn = "Contracts pay 8% more; Tech Debt grows 10% faster. Payouts rise 18% after 7 min on shift, in a contract’s last 3 min, after lift repair or after a boss win.",
                EffectZh = "合同报酬提高 8%，技术债积累加快 10%。当班满 7 分钟、合同剩余不超过 3 分钟、修好电梯或击败首领后，报酬提高 18%。",
                ShopPrice = 420,
                ShredCashValue = 280,
                Modifiers = new BadgePassiveModifiers
                {
                    TechDebtGrowthDelta = 0.10f,
                    ContractPayoutBonus = 0.08f,
                    SpecialFlags = BadgeSpecialFlags.Last3MinPayoutBonus
                }
            },
            new CorporateBadgeDef
            {
                Id = "director_rubber_stamp",
                Rarity = BadgeRarity.Epic,
                NameRu = "Печать «УТВЕРЖДЕНО»",
                NameEn = "\"APPROVED\" Rubber Stamp",
                EffectRu = "Шредер платит на 25% больше за другие бейджи. Шанс крита ремнём выше на 12 п. п.",
                EffectEn = "Shred other badges for 25% more cash. Belt strikes gain 12 percentage points of crit chance.",
                EffectZh = "粉碎其他徽章多得 25% 现金。皮带攻击的暴击率提高 12 个百分点。",
                ShopPrice = 500,
                ShredCashValue = 350,
                Modifiers = new BadgePassiveModifiers
                {
                    MeleeCritBonus = 0.12f,
                    SpecialFlags = BadgeSpecialFlags.ShredderCashBonus
                }
            }
        };

        public static readonly ConsumableDef[] Consumables =
        {
            new ConsumableDef
            {
                Id = ConsumableId.Coffee3In1,
                NameRu = "Кофе 3-в-1",
                NameEn = "3-in-1 Instant Coffee",
                EffectRu = "+40% стамины и +35% скорости перезарядки на 12 сек; первые 4 сек лёгкий «кофеиновый тремор».",
                EffectEn = "+40% stamina and +35% reload speed for 12s; mild caffeine tremor for the first 4s.",
                ShopPrice = 65,
                MaxCarry = 4,
                DurationSeconds = 12f,
                CooldownSeconds = 15f,
                InstantEffect = false
            },
            new ConsumableDef
            {
                Id = ConsumableId.AntiBugSpray,
                NameRu = "Спрей «Анти-Баг»",
                NameEn = "\"Anti-Bug\" Gas Spray",
                EffectRu = "Газ держится 8 с и замедляет кодеров. Выстрел из Микро-Узи или обреза поджигает облако.",
                EffectEn = "The gas lingers for 8s and slows coders. Shoot into the cloud with the Micro-Uzi or Sawed-Off to ignite it.",
                EffectZh = "毒雾持续 8 秒，使程序员减速。用微型乌兹或短管霰弹枪向雾中射击即可引燃。",
                ShopPrice = 95,
                MaxCarry = 3,
                DurationSeconds = 8f,
                CooldownSeconds = 10f,
                InstantEffect = false
            },
            new ConsumableDef
            {
                Id = ConsumableId.BackupFloppy1998,
                NameRu = "Дискета с бэкапом 1998",
                NameEn = "1998 Backup Floppy",
                EffectRu = "Мгновенно закрывает аварию P1 без пайки и снимает 25 Техдолга (кап 2 шт.).",
                EffectEn = "Instantly resolves a P1 outage without soldering and removes 25 Tech Debt (cap 2).",
                ShopPrice = 140,
                MaxCarry = 2,
                DurationSeconds = 0f,
                CooldownSeconds = 5f,
                InstantEffect = true
            },
            new ConsumableDef
            {
                Id = ConsumableId.RosinFlux,
                NameRu = "Канифольный флюс",
                NameEn = "Rosin Soldering Flux",
                EffectRu = "На 18 сек +35% урона Паяльником, −50% перегрева и +50% к урону водных/кофейных синергий.",
                EffectEn = "For 18s: +35% Soldering Iron damage, -50% overheat, and +50% water/coffee synergy power.",
                ShopPrice = 85,
                MaxCarry = 3,
                DurationSeconds = 18f,
                CooldownSeconds = 20f,
                InstantEffect = false
            },
            new ConsumableDef
            {
                Id = ConsumableId.DeadlineBar,
                NameRu = "Батончик «Дедлайн»",
                NameEn = "\"Deadline\" Protein Bar",
                EffectRu = "Мгновенно восстанавливает 45 HP и даёт +20% скорости переноски кодеров на 15 сек.",
                EffectEn = "Instantly restores 45 HP and grants +20% coder carry speed for 15s.",
                ShopPrice = 75,
                MaxCarry = 4,
                DurationSeconds = 15f,
                CooldownSeconds = 12f,
                InstantEffect = false
            }
        };

        public static readonly KpiPactDef[] KpiPacts =
        {
            new KpiPactDef
            {
                Id = KpiPactId.CrunchWeek,
                NameRu = "Кранч-неделя",
                NameEn = "Crunch Week",
                DescriptionRu = "+25% к наградам. Техдолг растёт на 30% быстрее, внимание СБ +15%.",
                DescriptionEn = "+25% rewards. Tech Debt grows 30% faster, SEC heat +15%.",
                RewardMultiplierDelta = 0.25f,
                SecurityMultiplierDelta = 0.15f,
                TechDebtMultiplierDelta = 0.30f,
                ConsumablePriceDelta = 0f,
                EliteHpMultiplierDelta = 0f,
                SoftWipeRetentionOverride = 0f,
                UnlocksGoldenSkins = false
            },
            new KpiPactDef
            {
                Id = KpiPactId.StrictAudit,
                NameRu = "Внезапный аудит СБ",
                NameEn = "Surprise SEC Audit",
                DescriptionRu = "+35% к наградам. Патрули и тревога СБ +45%, Техдолг +10%.",
                DescriptionEn = "+35% rewards. SEC patrols and alarm +45%, Tech Debt +10%.",
                RewardMultiplierDelta = 0.35f,
                SecurityMultiplierDelta = 0.45f,
                TechDebtMultiplierDelta = 0.10f,
                ConsumablePriceDelta = 0f,
                EliteHpMultiplierDelta = 0.10f,
                SoftWipeRetentionOverride = 0f,
                UnlocksGoldenSkins = false
            },
            new KpiPactDef
            {
                Id = KpiPactId.LegacyMonolith,
                NameRu = "Легаси-монолит 1997",
                NameEn = "1997 Legacy Monolith",
                DescriptionRu = "+40% к наградам. Техдолг +55%, аварии P1 случаются чаще.",
                DescriptionEn = "+40% rewards. Tech Debt +55%, P1 outages trigger faster.",
                RewardMultiplierDelta = 0.40f,
                SecurityMultiplierDelta = 0.15f,
                TechDebtMultiplierDelta = 0.55f,
                ConsumablePriceDelta = 0f,
                EliteHpMultiplierDelta = 0f,
                SoftWipeRetentionOverride = 0f,
                UnlocksGoldenSkins = false
            },
            new KpiPactDef
            {
                Id = KpiPactId.ZeroBudget,
                NameRu = "Замороженный бюджет",
                NameEn = "Frozen Budget",
                DescriptionRu = "+45% к наградам и право на золотые скины. Расходники дороже на 35%, внимание СБ и Техдолг растут на 25% быстрее, здоровье элиты +10%.",
                DescriptionEn = "+45% rewards. Qualifies you for gold skins. Consumables cost 35% more, security heat and Tech Debt rise 25% faster, elite HP +10%.",
                DescriptionZh = "奖励 +45%，可解锁金色皮肤。消耗品价格 +35%，安保警戒与技术债的增长速度 +25%，精英生命值 +10%。",
                RewardMultiplierDelta = 0.45f,
                SecurityMultiplierDelta = 0.25f,
                TechDebtMultiplierDelta = 0.25f,
                ConsumablePriceDelta = 0.35f,
                EliteHpMultiplierDelta = 0.10f,
                SoftWipeRetentionOverride = 0f,
                UnlocksGoldenSkins = true
            },
            new KpiPactDef
            {
                Id = KpiPactId.FridayDeploy,
                NameRu = "Деплой в пятницу 18:59",
                NameEn = "Friday 18:59 Deploy",
                DescriptionRu = "+60% к наградам и золотые скины. Техдолг +60%, СБ +45%, HP элит +25%.",
                DescriptionEn = "+60% rewards & golden skins. Tech Debt +60%, SEC +45%, elite HP +25%.",
                RewardMultiplierDelta = 0.60f,
                SecurityMultiplierDelta = 0.45f,
                TechDebtMultiplierDelta = 0.60f,
                ConsumablePriceDelta = 0.15f,
                EliteHpMultiplierDelta = 0.25f,
                SoftWipeRetentionOverride = 0f,
                UnlocksGoldenSkins = true
            },
            new KpiPactDef
            {
                Id = KpiPactId.NoGoldenParachute,
                NameRu = "Без золотого парашюта",
                NameEn = "No Golden Parachute",
                DescriptionRu = "+75% к наградам и золотые скины. СБ +50%, Техдолг +50%, при вайпе сохраняется 50% кассы вместо 70%.",
                DescriptionEn = "+75% rewards & golden skins. SEC +50%, Tech Debt +50%, wipe keeps 50% cash instead of 70%.",
                RewardMultiplierDelta = 0.75f,
                SecurityMultiplierDelta = 0.50f,
                TechDebtMultiplierDelta = 0.50f,
                ConsumablePriceDelta = 0.20f,
                EliteHpMultiplierDelta = 0.30f,
                SoftWipeRetentionOverride = 0.50f,
                UnlocksGoldenSkins = true
            }
        };

        private static readonly Dictionary<string, CorporateBadgeDef> BadgeById;
        private static readonly Dictionary<ConsumableId, ConsumableDef> ConsumableById;
        private static readonly Dictionary<KpiPactId, KpiPactDef> PactById;

        static CorporateBadgeCatalog()
        {
            BadgeById = new Dictionary<string, CorporateBadgeDef>(StringComparer.Ordinal);
            foreach (var b in Badges) BadgeById[b.Id] = b;

            ConsumableById = new Dictionary<ConsumableId, ConsumableDef>();
            foreach (var c in Consumables) ConsumableById[c.Id] = c;

            PactById = new Dictionary<KpiPactId, KpiPactDef>();
            foreach (var p in KpiPacts) PactById[p.Id] = p;
        }

        public static CorporateBadgeDef GetBadgeById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return BadgeById.TryGetValue(id, out var badge) ? badge : null;
        }

        public static ConsumableDef GetConsumable(ConsumableId id)
        {
            return ConsumableById.TryGetValue(id, out var def) ? def : null;
        }

        public static KpiPactDef GetKpiPact(KpiPactId id)
        {
            return PactById.TryGetValue(id, out var def) ? def : null;
        }
    }
}
