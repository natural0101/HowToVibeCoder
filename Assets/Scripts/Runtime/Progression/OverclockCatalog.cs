using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using UnityEngine;

namespace HowToVibeCoder.Progression
{
    /// <summary>
    /// Overclock rarity/balance tier inspired by Deep Rock Galactic.
    /// </summary>
    public enum OverclockTier
    {
        Clean = 0,
        Balanced = 1,
        Unstable = 2
    }

    /// <summary>
    /// Weapon upgrade level milestones that unlock a binary mod fork.
    /// </summary>
    public enum WeaponModTier
    {
        Level4 = 4,
        Level8 = 8
    }

    /// <summary>
    /// Binary choice for each mod fork (0 = unselected, 1 = Branch A, 2 = Branch B).
    /// </summary>
    public enum ModBranchChoice
    {
        None = 0,
        BranchA = 1,
        BranchB = 2
    }

    /// <summary>
    /// Three distinct visual evolution stages directly on the first-person weapon model.
    /// </summary>
    public enum WeaponVisualTier
    {
        Tier1_Junk90s = 1,          // Levels 1-3: 90s household scrap
        Tier2_BlueTapePentium = 2,  // Levels 4-7: blue electrical tape & Pentium cooler
        Tier3_GoldNeonExec = 3      // Levels 8-10: top-management gold & neon
    }

    /// <summary>
    /// Special gameplay flags activated by Overclocks or mod branches.
    /// </summary>
    [Flags]
    public enum OverclockSpecialFlags
    {
        None = 0,
        KnockbackToFreeChair = 1 << 0,   // Versace Buckle: knocked coder flies toward free openspace chair
        BallLightningMode = 1 << 1,      // Short Circuit: shoots ball lightning hitting all puddles & disabling cameras 8s
        RecoilJumpImpulse = 1 << 2,      // Turbo-Caching: empties mag in 0.7s with rocket-jump recoil
        RicochetBadgeArmorRip = 1 << 3,  // Badge Buckshot: magnetic badges ricochet & strip SEC armor
        BolasThrowMode = 1 << 4,         // Nylon Net: 12m bolas throw with 2.5s manual cable rewind
        FaradayEmpCapture = 1 << 5,      // Faraday Cage: 2x net damage vs targets shocked in puddles
        ArcWhipShock = 1 << 6,           // Electric Whip: belt strike arcs across puddles
        FastPanelBreach = 1 << 7         // KPT-8 Paste: faster electrical panel & hotfix breach
    }

    /// <summary>
    /// Multiplicative and additive stat modifiers contributed by an overclock, mod, or level.
    /// Multipliers default to 1.0f; additive bonuses default to 0f.
    /// </summary>
    [Serializable]
    public struct WeaponStatModifiers
    {
        public float DamageMultiplier;
        public float FireRateMultiplier;
        public float RecoilMultiplier;
        public float RadiusOrRangeMultiplier;
        public float OverheatRateMultiplier;
        public float ReloadTimeMultiplier;
        public float ArmorDamageMultiplier;
        public float UnarmoredDamageMultiplier;
        public float MagazineMultiplier;
        public float ProjectileSpeedMultiplier;
        public float SpecialCooldownSeconds;
        public float SpecialRangeMeters;
        public OverclockSpecialFlags SpecialFlags;

        public static WeaponStatModifiers Identity => new WeaponStatModifiers
        {
            DamageMultiplier = 1f,
            FireRateMultiplier = 1f,
            RecoilMultiplier = 1f,
            RadiusOrRangeMultiplier = 1f,
            OverheatRateMultiplier = 1f,
            ReloadTimeMultiplier = 1f,
            ArmorDamageMultiplier = 1f,
            UnarmoredDamageMultiplier = 1f,
            MagazineMultiplier = 1f,
            ProjectileSpeedMultiplier = 1f,
            SpecialCooldownSeconds = 0f,
            SpecialRangeMeters = 0f,
            SpecialFlags = OverclockSpecialFlags.None
        };

        public WeaponStatModifiers Combine(in WeaponStatModifiers other)
        {
            return new WeaponStatModifiers
            {
                DamageMultiplier = CombineMultiplier(DamageMultiplier, other.DamageMultiplier),
                FireRateMultiplier = CombineMultiplier(FireRateMultiplier, other.FireRateMultiplier),
                RecoilMultiplier = CombineMultiplier(RecoilMultiplier, other.RecoilMultiplier),
                RadiusOrRangeMultiplier = CombineMultiplier(RadiusOrRangeMultiplier, other.RadiusOrRangeMultiplier),
                OverheatRateMultiplier = CombineMultiplier(OverheatRateMultiplier, other.OverheatRateMultiplier),
                ReloadTimeMultiplier = CombineMultiplier(ReloadTimeMultiplier, other.ReloadTimeMultiplier),
                ArmorDamageMultiplier = CombineMultiplier(ArmorDamageMultiplier, other.ArmorDamageMultiplier),
                UnarmoredDamageMultiplier = CombineMultiplier(UnarmoredDamageMultiplier, other.UnarmoredDamageMultiplier),
                MagazineMultiplier = CombineMultiplier(MagazineMultiplier, other.MagazineMultiplier),
                ProjectileSpeedMultiplier = CombineMultiplier(ProjectileSpeedMultiplier, other.ProjectileSpeedMultiplier),
                SpecialCooldownSeconds = Mathf.Min(float.MaxValue,
                    PositiveOr(SpecialCooldownSeconds, 0f) + PositiveOr(other.SpecialCooldownSeconds, 0f)),
                SpecialRangeMeters = Mathf.Max(PositiveOr(SpecialRangeMeters, 0f), PositiveOr(other.SpecialRangeMeters, 0f)),
                SpecialFlags = SpecialFlags | other.SpecialFlags
            };
        }

        private static float PositiveOr(float value, float fallback)
        {
            return value > 0f && !float.IsInfinity(value) ? value : fallback;
        }

        private static float CombineMultiplier(float current, float modifier)
        {
            current = PositiveOr(current, 1f);
            // Ignore an unusable modifier rather than zeroing or overflowing the accumulated stat.
            return PositiveOr(current * PositiveOr(modifier, 1f), current);
        }
    }

    /// <summary>
    /// Definition of one weapon Overclock (15 total: 3 per weapon).
    /// </summary>
    [Serializable]
    public sealed class OverclockDef
    {
        public string Id;
        public WeaponType Weapon;
        public OverclockTier Tier;
        public string NameRu;
        public string NameEn;
        public string UpsideRu;
        public string UpsideEn;
        public string UpsideZh;
        public string DownsideRu;
        public string DownsideEn;
        public string DownsideZh;
        public int UnlockCost;
        public WeaponStatModifiers Modifiers;

        public string LocalizedName => LocalizationDB.T(NameRu, NameEn);
        public string LocalizedUpside => LocalizationDB.T(UpsideRu, UpsideEn, UpsideZh);
        public string LocalizedDownside => string.IsNullOrEmpty(DownsideRu)
            ? string.Empty
            : LocalizationDB.T(DownsideRu, DownsideEn, DownsideZh);

        public string LocalizedTierLabel => Tier switch
        {
            OverclockTier.Clean => LocalizationDB.T("Чистый разгон", "Clean overclock", "纯净超频"),
            OverclockTier.Balanced => LocalizationDB.T("Сбалансированный разгон", "Balanced overclock", "均衡超频"),
            OverclockTier.Unstable => LocalizationDB.T("Нестабильный разгон", "Unstable overclock", "不稳定超频"),
            _ => Tier.ToString()
        };

        public Color32 TierBadgeColor => Tier switch
        {
            OverclockTier.Clean => new Color32(26, 107, 64, 255),
            OverclockTier.Balanced => new Color32(156, 90, 8, 255),
            OverclockTier.Unstable => new Color32(168, 35, 52, 255),
            _ => new Color32(83, 80, 82, 255)
        };
    }

    /// <summary>
    /// Definition of one binary mod fork choice at Level 4 or Level 8.
    /// </summary>
    [Serializable]
    public sealed class WeaponModDef
    {
        public string Id;
        public WeaponType Weapon;
        public WeaponModTier Tier;
        public ModBranchChoice Branch;
        public string NameRu;
        public string NameEn;
        public string DescriptionRu;
        public string DescriptionEn;
        public WeaponStatModifiers Modifiers;

        public string LocalizedName => LocalizationDB.T(NameRu, NameEn);
        public string LocalizedDescription => LocalizationDB.T(DescriptionRu, DescriptionEn);
    }

    /// <summary>
    /// Visual & audio presentation descriptor for each of the 3 weapon evolution tiers.
    /// </summary>
    [Serializable]
    public sealed class WeaponVisualStageDef
    {
        public WeaponVisualTier Tier;
        public int MinLevel;
        public int MaxLevel;
        public string NameRu;
        public string NameEn;
        public string StyleNotesRu;
        public string StyleNotesEn;
        public Color32 AccentColor;
        public float EmissionIntensity;
        public float MetallicHint;
        public string InstallSfxHint;

        public string LocalizedName => LocalizationDB.T(NameRu, NameEn);
        public string LocalizedStyleNotes => LocalizationDB.T(StyleNotesRu, StyleNotesEn);
    }

    /// <summary>
    /// Authoritative catalog of all 15 Overclocks, 20 binary weapon mods (Lv4 & Lv8 forks),
    /// and 3 visual evolution stages for How to Vibe Coder.
    /// </summary>
    public static class OverclockCatalog
    {
        public static readonly WeaponVisualStageDef[] VisualStages =
        {
            new WeaponVisualStageDef
            {
                Tier = WeaponVisualTier.Tier1_Junk90s,
                MinLevel = 1,
                MaxLevel = 3,
                NameRu = "Бытовой хлам 90-х",
                NameEn = "90s Household Scrap",
                StyleNotesRu = "Потёртый корпус, ржавая фурнитура, сборка на коленке",
                StyleNotesEn = "Scuffed casing, rusted hardware, DIY kitchen-table build",
                AccentColor = new Color32(142, 134, 122, 255),
                EmissionIntensity = 0f,
                MetallicHint = 0.25f,
                InstallSfxHint = "wrench_clank_90s"
            },
            new WeaponVisualStageDef
            {
                Tier = WeaponVisualTier.Tier2_BlueTapePentium,
                MinLevel = 4,
                MaxLevel = 7,
                NameRu = "Синяя изолента и кулер Pentium",
                NameEn = "Blue Tape & Pentium Cooler",
                StyleNotesRu = "Обмотка синей изолентой, радиатор Pentium, медная скрутка",
                StyleNotesEn = "Blue electrical tape wrap, Pentium heatsink fan, copper splice",
                AccentColor = new Color32(42, 126, 238, 255),
                EmissionIntensity = 0.65f,
                MetallicHint = 0.55f,
                InstallSfxHint = "floppy_drive_click"
            },
            new WeaponVisualStageDef
            {
                Tier = WeaponVisualTier.Tier3_GoldNeonExec,
                MinLevel = 8,
                MaxLevel = 10,
                NameRu = "Золото и неон топ-менеджмента",
                NameEn = "Executive Gold & Neon",
                StyleNotesRu = "Позолоченный кожух, неоновые трубки «Энтропик», лазерная гравировка",
                StyleNotesEn = "Gold-plated shroud, Entropic neon tubes, laser executive engraving",
                AccentColor = new Color32(248, 196, 62, 255),
                EmissionIntensity = 1.85f,
                MetallicHint = 0.90f,
                InstallSfxHint = "modem_handshake_chime"
            }
        };

        public static readonly OverclockDef[] Overclocks =
        {
            // ===================== 1. BELT (Ремень 90-х) =====================
            new OverclockDef
            {
                Id = "belt_versace_buckle",
                Weapon = WeaponType.Belt,
                Tier = OverclockTier.Clean,
                NameRu = "Пряжка от Версаче",
                NameEn = "Versace Buckle",
                UpsideRu = "+20% скорости и +15% дальности; сбитый кодер отлетает прямо к свободному креслу.",
                UpsideEn = "+20% swing speed and +15% reach. Knock subdued coders toward a free desk chair.",
                DownsideRu = "",
                DownsideEn = "",
                UnlockCost = 1100,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.05f,
                    FireRateMultiplier = 1.20f,
                    RecoilMultiplier = 1f,
                    RadiusOrRangeMultiplier = 1.15f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1f,
                    ArmorDamageMultiplier = 1f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.15f,
                    SpecialFlags = OverclockSpecialFlags.KnockbackToFreeChair
                }
            },
            new OverclockDef
            {
                Id = "belt_riveted_gost",
                Weapon = WeaponType.Belt,
                Tier = OverclockTier.Balanced,
                NameRu = "Клёпаный ГОСТ-93",
                NameEn = "Riveted GOST-93",
                UpsideRu = "+35% урона по броне и выдержке, +20% радиуса дуги.",
                UpsideEn = "+35% armor & poise damage, +20% arc radius.",
                DownsideRu = "−15% скорости замаха из-за тяжёлых заклёпок.",
                DownsideEn = "-15% swing speed from heavy steel rivets.",
                UnlockCost = 1200,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.20f,
                    FireRateMultiplier = 0.85f,
                    RecoilMultiplier = 1.15f,
                    RadiusOrRangeMultiplier = 1.20f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1f,
                    ArmorDamageMultiplier = 1.35f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "belt_taser_whip",
                Weapon = WeaponType.Belt,
                Tier = OverclockTier.Unstable,
                NameRu = "Электрический хлыст",
                NameEn = "Arc-Whip Belt",
                UpsideRu = "Щелчок пускает разряд по лужам и глушит толпу в радиусе +40%.",
                UpsideEn = "+40% reach. Whip water to electrify it, then switch to the net for a faster capture.",
                DownsideRu = "−20% прямого урона по одиночной цели, +25% пауза между замахами.",
                DownsideEn = "-20% direct single-target damage, +25% recovery between swings.",
                UnlockCost = 1350,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 0.80f,
                    FireRateMultiplier = 0.80f,
                    RecoilMultiplier = 1.25f,
                    RadiusOrRangeMultiplier = 1.40f,
                    OverheatRateMultiplier = 1.35f,
                    ReloadTimeMultiplier = 1f,
                    ArmorDamageMultiplier = 1.25f,
                    UnarmoredDamageMultiplier = 0.90f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1f,
                    SpecialFlags = OverclockSpecialFlags.ArcWhipShock
                }
            },

            // ===================== 2. SOLDERING IRON (Паяльник) =====================
            new OverclockDef
            {
                Id = "solder_copper_tip",
                Weapon = WeaponType.SolderingIron,
                Tier = OverclockTier.Clean,
                NameRu = "Медное жало 1994",
                NameEn = "1994 Copper Tip",
                UpsideRu = "+18% урона по щиткам и броне, на 15% медленнее перегрев.",
                UpsideEn = "+18% damage vs panels and armor, 15% slower overheat buildup.",
                DownsideRu = "",
                DownsideEn = "",
                UnlockCost = 1100,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.12f,
                    FireRateMultiplier = 1.05f,
                    RecoilMultiplier = 1f,
                    RadiusOrRangeMultiplier = 1.05f,
                    OverheatRateMultiplier = 0.85f,
                    ReloadTimeMultiplier = 0.92f,
                    ArmorDamageMultiplier = 1.18f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "solder_kpt8_paste",
                Weapon = WeaponType.SolderingIron,
                Tier = OverclockTier.Balanced,
                NameRu = "Термопаста КПТ-8",
                NameEn = "KPT-8 Thermal Paste",
                UpsideRu = "На 40% дольше без перегрева и быстрее вскрывает щитки.",
                UpsideEn = "-40% heat buildup and faster electrical panel breaches.",
                DownsideRu = "−30% радиуса электрической дуги по воде.",
                DownsideEn = "-30% electric arc radius across water puddles.",
                UnlockCost = 1200,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.10f,
                    FireRateMultiplier = 1.10f,
                    RecoilMultiplier = 0.90f,
                    RadiusOrRangeMultiplier = 0.70f,
                    OverheatRateMultiplier = 0.60f,
                    ReloadTimeMultiplier = 0.85f,
                    ArmorDamageMultiplier = 1.20f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1f,
                    SpecialFlags = OverclockSpecialFlags.FastPanelBreach
                }
            },
            new OverclockDef
            {
                Id = "solder_short_circuit",
                Weapon = WeaponType.SolderingIron,
                Tier = OverclockTier.Unstable,
                NameRu = "Короткое замыкание",
                NameEn = "Short Circuit",
                UpsideRu = "Вместо луча — шаровая молния: бьёт все лужи в комнате и гасит камеры СБ на 8 сек.",
                UpsideEn = "Ball lightning electrifies nearby puddles, turns coffee into steam and disables SEC electronics for 8s.",
                DownsideRu = "Тратит 50% заряда тепла на каждый залп, −35% скорострельности.",
                DownsideEn = "+50 heat per shot and -35% fire rate.",
                UnlockCost = 1400,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.45f,
                    FireRateMultiplier = 0.65f,
                    RecoilMultiplier = 1.40f,
                    RadiusOrRangeMultiplier = 1.85f,
                    OverheatRateMultiplier = 2.00f,
                    ReloadTimeMultiplier = 1.25f,
                    ArmorDamageMultiplier = 1.35f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.30f,
                    SpecialCooldownSeconds = 8f,
                    SpecialRangeMeters = 14f,
                    SpecialFlags = OverclockSpecialFlags.BallLightningMode
                }
            },

            // ===================== 3. MICRO UZI (Микро-Узи) =====================
            new OverclockDef
            {
                Id = "uzi_alarm_spring",
                Weapon = WeaponType.MicroUzi,
                Tier = OverclockTier.Clean,
                NameRu = "Пружина из будильника",
                NameEn = "Alarm Clock Spring",
                UpsideRu = "+15% скорострельности и −20% отдачи без штрафов.",
                UpsideEn = "+15% fire rate and -20% recoil with no downsides.",
                DownsideRu = "",
                DownsideEn = "",
                UnlockCost = 1150,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1f,
                    FireRateMultiplier = 1.15f,
                    RecoilMultiplier = 0.80f,
                    RadiusOrRangeMultiplier = 1.05f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 0.95f,
                    ArmorDamageMultiplier = 1f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.10f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "uzi_mitino_bolt",
                Weapon = WeaponType.MicroUzi,
                Tier = OverclockTier.Balanced,
                NameRu = "Затвор «Митино-Тюнинг»",
                NameEn = "Mitino-Tuned Bolt",
                UpsideRu = "+28% урона и +25% пробития щитов СБ.",
                UpsideEn = "+28% bullet damage and +25% SEC shield penetration.",
                DownsideRu = "−18% скорострельности и +15% отдачи.",
                DownsideEn = "-18% fire rate and +15% recoil.",
                UnlockCost = 1250,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.28f,
                    FireRateMultiplier = 0.82f,
                    RecoilMultiplier = 1.15f,
                    RadiusOrRangeMultiplier = 1.10f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1.05f,
                    ArmorDamageMultiplier = 1.25f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.15f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "uzi_turbo_cache",
                Weapon = WeaponType.MicroUzi,
                Tier = OverclockTier.Unstable,
                NameRu = "Турбо-кэширование",
                NameEn = "Turbo-Caching",
                UpsideRu = "Высаживает весь магазин за 0.7 сек с отдачей-прыжком (как Special Powder).",
                UpsideEn = "Dumps the entire magazine in 0.7s with rocket-jump recoil impulse.",
                UpsideZh = "只需 0.7 秒就能打空弹匣，还能借后坐力起跳。",
                DownsideRu = "Перезарядка на 60% дольше, +120% отдачи.",
                DownsideEn = "+60% reload time and +120% recoil.",
                UnlockCost = 1400,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.05f,
                    FireRateMultiplier = 3.20f,
                    RecoilMultiplier = 2.20f,
                    RadiusOrRangeMultiplier = 0.90f,
                    OverheatRateMultiplier = 1.50f,
                    ReloadTimeMultiplier = 1.60f,
                    ArmorDamageMultiplier = 1f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.20f,
                    SpecialFlags = OverclockSpecialFlags.RecoilJumpImpulse
                }
            },

            // ===================== 4. SAWED-OFF (Обрез) =====================
            new OverclockDef
            {
                Id = "shotgun_polished_choke",
                Weapon = WeaponType.SawedOff,
                Tier = OverclockTier.Clean,
                NameRu = "Полированный чок",
                NameEn = "Polished Choke",
                UpsideRu = "−25% разброса и +15% эффективной дальности.",
                UpsideEn = "-25% pellet spread and +15% effective range.",
                DownsideRu = "",
                DownsideEn = "",
                UnlockCost = 1150,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.08f,
                    FireRateMultiplier = 1f,
                    RecoilMultiplier = 0.88f,
                    RadiusOrRangeMultiplier = 1.15f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 0.95f,
                    ArmorDamageMultiplier = 1.05f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.15f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "shotgun_director_cut",
                Weapon = WeaponType.SawedOff,
                Tier = OverclockTier.Balanced,
                NameRu = "Обрез директора",
                NameEn = "Director's Cut",
                UpsideRu = "+30% урона в упор и +25% радиуса ударной волны.",
                UpsideEn = "+30% point-blank damage and +25% shockwave radius.",
                DownsideRu = "+35% отдачи и +18% времени перезарядки.",
                DownsideEn = "+35% recoil and +18% reload time.",
                UnlockCost = 1250,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.30f,
                    FireRateMultiplier = 0.95f,
                    RecoilMultiplier = 1.35f,
                    RadiusOrRangeMultiplier = 1.25f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1.18f,
                    ArmorDamageMultiplier = 1.15f,
                    UnarmoredDamageMultiplier = 1.10f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "shotgun_badge_buckshot",
                Weapon = WeaponType.SawedOff,
                Tier = OverclockTier.Unstable,
                NameRu = "Картечь из бейджей",
                NameEn = "Badge Buckshot",
                UpsideRu = "Магнитные пропуска рикошетят в Серверной и срывают броню СБ (+75% по броне).",
                UpsideEn = "Magnetic ID badges ricochet in Server Room and shred SEC armor (+75% vs armor).",
                DownsideRu = "−50% урона по незащищённым целям без брони.",
                DownsideEn = "-50% damage against unarmored targets.",
                UnlockCost = 1400,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1f,
                    FireRateMultiplier = 1.05f,
                    RecoilMultiplier = 1.10f,
                    RadiusOrRangeMultiplier = 1.30f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1.10f,
                    ArmorDamageMultiplier = 1.75f,
                    UnarmoredDamageMultiplier = 0.50f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.25f,
                    SpecialFlags = OverclockSpecialFlags.RicochetBadgeArmorRip
                }
            },

            // ===================== 5. CAPTURE NET (Сачок) =====================
            new OverclockDef
            {
                Id = "net_stealth_line",
                Weapon = WeaponType.CaptureNet,
                Tier = OverclockTier.Clean,
                NameRu = "Леска-невидимка",
                NameEn = "Invisible Fishing Line",
                UpsideRu = "+20% дальности броска и +15% скорости захвата.",
                UpsideEn = "+20% cast reach and +15% capture speed.",
                DownsideRu = "",
                DownsideEn = "",
                UnlockCost = 1050,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.10f,
                    FireRateMultiplier = 1.15f,
                    RecoilMultiplier = 1f,
                    RadiusOrRangeMultiplier = 1.20f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 0.90f,
                    ArmorDamageMultiplier = 1f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.15f,
                    SpecialFlags = OverclockSpecialFlags.None
                }
            },
            new OverclockDef
            {
                Id = "net_nylon_bolas",
                Weapon = WeaponType.CaptureNet,
                Tier = OverclockTier.Balanced,
                NameRu = "Капроновая сеть",
                NameEn = "Nylon Bolas Net",
                UpsideRu = "Метается на 12 м как болас для поимки редких и убегающих целей.",
                UpsideEn = "Thrown up to 12m as a bolas to snare rare and fleeing targets.",
                DownsideRu = "После броска нужно 2,5 с, чтобы смотать трос.",
                DownsideEn = "After each throw, rewinding the cable takes 2.5 seconds.",
                DownsideZh = "每次投掷后需要 2.5 秒收线。",
                UnlockCost = 1200,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.25f,
                    FireRateMultiplier = 0.75f,
                    RecoilMultiplier = 1f,
                    RadiusOrRangeMultiplier = 2.40f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1.45f,
                    ArmorDamageMultiplier = 1f,
                    UnarmoredDamageMultiplier = 1.20f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1.65f,
                    SpecialCooldownSeconds = 2.5f,
                    SpecialRangeMeters = 12f,
                    SpecialFlags = OverclockSpecialFlags.BolasThrowMode
                }
            },
            new OverclockDef
            {
                Id = "net_faraday_cage",
                Weapon = WeaponType.CaptureNet,
                Tier = OverclockTier.Unstable,
                NameRu = "Клетка Фарадея",
                NameEn = "Faraday Mesh",
                UpsideRu = "Глушит дронов СБ и наносит ×2 урон по мокрым целям в лужах.",
                UpsideEn = "Deal double net damage to targets shocked by electrified puddles.",
                DownsideRu = "−30% радиуса захвата и +40% отката взмаха.",
                DownsideEn = "-30% capture radius and -30% swing rate.",
                UnlockCost = 1350,
                Modifiers = new WeaponStatModifiers
                {
                    DamageMultiplier = 1.35f,
                    FireRateMultiplier = 0.70f,
                    RecoilMultiplier = 1.10f,
                    RadiusOrRangeMultiplier = 0.70f,
                    OverheatRateMultiplier = 1f,
                    ReloadTimeMultiplier = 1.40f,
                    ArmorDamageMultiplier = 1.50f,
                    UnarmoredDamageMultiplier = 1f,
                    MagazineMultiplier = 1f,
                    ProjectileSpeedMultiplier = 1f,
                    SpecialFlags = OverclockSpecialFlags.FaradayEmpCapture
                }
            }
        };

        /// <summary>
        /// 20 branching mod choices: 2 choices (A/B) at Level 4 and 2 choices (A/B) at Level 8 per weapon.
        /// </summary>
        public static readonly WeaponModDef[] WeaponMods =
        {
            // ---- CaptureNet ----
            new WeaponModDef
            {
                Id = "net_lv4_a", Weapon = WeaponType.CaptureNet, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchA,
                NameRu = "Широкий обод", NameEn = "Wide Rim",
                DescriptionRu = "+25% радиуса захвата Сачка.", DescriptionEn = "+25% Capture Net radius.",
                Modifiers = Mod(radius: 1.25f)
            },
            new WeaponModDef
            {
                Id = "net_lv4_b", Weapon = WeaponType.CaptureNet, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchB,
                NameRu = "Быстрый взмах", NameEn = "Quick Flick",
                DescriptionRu = "+22% скорости взмаха и отката.", DescriptionEn = "+22% swing & recovery speed.",
                Modifiers = Mod(fireRate: 1.22f, reload: 0.85f)
            },
            new WeaponModDef
            {
                Id = "net_lv8_a", Weapon = WeaponType.CaptureNet, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchA,
                NameRu = "Титановая ячея", NameEn = "Titanium Mesh",
                DescriptionRu = "+35% урона по выдержке и +20% против брони.", DescriptionEn = "+35% poise damage and +20% vs armor.",
                Modifiers = Mod(dmg: 1.35f, armor: 1.20f)
            },
            new WeaponModDef
            {
                Id = "net_lv8_b", Weapon = WeaponType.CaptureNet, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchB,
                NameRu = "Телескопическая ручка", NameEn = "Telescopic Pole",
                DescriptionRu = "+30% дальности и +25% скорости снаряда/броска.", DescriptionEn = "+30% reach and +25% throw velocity.",
                Modifiers = Mod(radius: 1.30f, projSpeed: 1.25f)
            },

            // ---- Belt ----
            new WeaponModDef
            {
                Id = "belt_lv4_a", Weapon = WeaponType.Belt, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchA,
                NameRu = "Утяжелённая пряжка", NameEn = "Weighted Buckle",
                DescriptionRu = "+25% урона и пробития выдержки.", DescriptionEn = "+25% damage and poise break.",
                Modifiers = Mod(dmg: 1.25f, armor: 1.15f)
            },
            new WeaponModDef
            {
                Id = "belt_lv4_b", Weapon = WeaponType.Belt, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchB,
                NameRu = "Гибкая кожа", NameEn = "Supple Leather",
                DescriptionRu = "+22% скорости замаха и −15% отдачи.", DescriptionEn = "+22% swing speed and -15% recovery kick.",
                Modifiers = Mod(fireRate: 1.22f, recoil: 0.85f)
            },
            new WeaponModDef
            {
                Id = "belt_lv8_a", Weapon = WeaponType.Belt, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchA,
                NameRu = "Размах начальника", NameEn = "Executive Reach",
                DescriptionRu = "+30% радиуса удара и +15% скорости отскока снарядов.", DescriptionEn = "+30% strike reach and +15% boost velocity.",
                Modifiers = Mod(radius: 1.30f, projSpeed: 1.15f)
            },
            new WeaponModDef
            {
                Id = "belt_lv8_b", Weapon = WeaponType.Belt, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchB,
                NameRu = "Двойной перехлёст", NameEn = "Double Snap",
                DescriptionRu = "+28% урона и +15% скорости замаха.", DescriptionEn = "+28% damage and +15% swing speed.",
                Modifiers = Mod(dmg: 1.28f, fireRate: 1.15f)
            },

            // ---- SolderingIron ----
            new WeaponModDef
            {
                Id = "solder_lv4_a", Weapon = WeaponType.SolderingIron, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchA,
                NameRu = "Радиатор от 486-го", NameEn = "486 Heatsink",
                DescriptionRu = "−25% скорости перегрева, быстрее остывание.", DescriptionEn = "-25% overheat rate, faster cooldown.",
                Modifiers = Mod(overheat: 0.75f, reload: 0.85f)
            },
            new WeaponModDef
            {
                Id = "solder_lv4_b", Weapon = WeaponType.SolderingIron, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchB,
                NameRu = "Форсаж 220В", NameEn = "220V Overdrive",
                DescriptionRu = "+24% урона и +20% по броне.", DescriptionEn = "+24% damage and +20% vs armor.",
                Modifiers = Mod(dmg: 1.24f, armor: 1.20f)
            },
            new WeaponModDef
            {
                Id = "solder_lv8_a", Weapon = WeaponType.SolderingIron, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchA,
                NameRu = "Длинная дуга", NameEn = "Extended Arc",
                DescriptionRu = "+35% радиуса дуги по лужам и щиткам.", DescriptionEn = "+35% arc reach across puddles and panels.",
                Modifiers = Mod(radius: 1.35f)
            },
            new WeaponModDef
            {
                Id = "solder_lv8_b", Weapon = WeaponType.SolderingIron, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchB,
                NameRu = "Сверхпроводимый флюс", NameEn = "Superconductive Flux",
                DescriptionRu = "+30% урона и −15% перегрева.", DescriptionEn = "+30% damage and -15% overheat buildup.",
                Modifiers = Mod(dmg: 1.30f, overheat: 0.85f)
            },

            // ---- MicroUzi ----
            new WeaponModDef
            {
                Id = "uzi_lv4_a", Weapon = WeaponType.MicroUzi, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchA,
                NameRu = "Спаренный магазин", NameEn = "Taped Twin Mag",
                DescriptionRu = "+25% ёмкости магазина и −15% времени перезарядки.", DescriptionEn = "+25% magazine capacity and -15% reload time.",
                Modifiers = Mod(mag: 1.25f, reload: 0.85f)
            },
            new WeaponModDef
            {
                Id = "uzi_lv4_b", Weapon = WeaponType.MicroUzi, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchB,
                NameRu = "Компенсатор отдачи", NameEn = "Muzzle Brake",
                DescriptionRu = "−30% отдачи и +15% точности/дальности.", DescriptionEn = "-30% recoil and +15% effective range.",
                Modifiers = Mod(recoil: 0.70f, radius: 1.15f)
            },
            new WeaponModDef
            {
                Id = "uzi_lv8_a", Weapon = WeaponType.MicroUzi, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchA,
                NameRu = "Бронебойная очередь", NameEn = "AP Burst",
                DescriptionRu = "+35% урона по броне СБ и щитам боссов.", DescriptionEn = "+35% damage vs SEC armor and boss shields.",
                Modifiers = Mod(dmg: 1.15f, armor: 1.35f)
            },
            new WeaponModDef
            {
                Id = "uzi_lv8_b", Weapon = WeaponType.MicroUzi, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchB,
                NameRu = "Циклон 90-х", NameEn = "90s Cyclone",
                DescriptionRu = "+28% скорострельности и −20% времени перезарядки.", DescriptionEn = "+28% fire rate and -20% reload time.",
                Modifiers = Mod(fireRate: 1.28f, reload: 0.80f)
            },

            // ---- SawedOff ----
            new WeaponModDef
            {
                Id = "shotgun_lv4_a", Weapon = WeaponType.SawedOff, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchA,
                NameRu = "Спидлоадер из изоленты", NameEn = "Blue-Tape Speedloader",
                DescriptionRu = "−28% времени перезарядки.", DescriptionEn = "-28% reload time.",
                Modifiers = Mod(reload: 0.72f)
            },
            new WeaponModDef
            {
                Id = "shotgun_lv4_b", Weapon = WeaponType.SawedOff, Tier = WeaponModTier.Level4, Branch = ModBranchChoice.BranchB,
                NameRu = "Усиленный заряд пороха", NameEn = "Hot Powder Load",
                DescriptionRu = "+24% урона и +15% радиуса взрывной волны.", DescriptionEn = "+24% damage and +15% blast radius.",
                Modifiers = Mod(dmg: 1.24f, radius: 1.15f)
            },
            new WeaponModDef
            {
                Id = "shotgun_lv8_a", Weapon = WeaponType.SawedOff, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchA,
                NameRu = "Вольфрамовая дробь", NameEn = "Tungsten Pellets",
                DescriptionRu = "+40% урона по элите и броне СБ.", DescriptionEn = "+40% damage vs elites and SEC armor.",
                Modifiers = Mod(dmg: 1.15f, armor: 1.40f)
            },
            new WeaponModDef
            {
                Id = "shotgun_lv8_b", Weapon = WeaponType.SawedOff, Tier = WeaponModTier.Level8, Branch = ModBranchChoice.BranchB,
                NameRu = "Дуплет-рефлекс", NameEn = "Double-Tap Reflex",
                DescriptionRu = "+25% скорострельности, −25% отдачи и +20% скорости дроби.", DescriptionEn = "+25% fire rate, -25% recoil, +20% pellet speed.",
                Modifiers = Mod(fireRate: 1.25f, recoil: 0.75f, projSpeed: 1.20f)
            }
        };

        private static readonly Dictionary<string, OverclockDef> OverclockById;
        private static readonly Dictionary<string, WeaponModDef> ModById;

        static OverclockCatalog()
        {
            OverclockById = new Dictionary<string, OverclockDef>(StringComparer.Ordinal);
            foreach (var oc in Overclocks)
                OverclockById[oc.Id] = oc;

            ModById = new Dictionary<string, WeaponModDef>(StringComparer.Ordinal);
            foreach (var mod in WeaponMods)
                ModById[mod.Id] = mod;
        }

        public static OverclockDef GetOverclockById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return OverclockById.TryGetValue(id, out var oc) ? oc : null;
        }

        public static List<OverclockDef> GetOverclocksForWeapon(WeaponType weapon)
        {
            var result = new List<OverclockDef>(3);
            foreach (var oc in Overclocks)
            {
                if (oc.Weapon == weapon) result.Add(oc);
            }
            return result;
        }

        public static WeaponModDef GetMod(WeaponType weapon, WeaponModTier tier, ModBranchChoice branch)
        {
            if (branch == ModBranchChoice.None) return null;
            foreach (var mod in WeaponMods)
            {
                if (mod.Weapon == weapon && mod.Tier == tier && mod.Branch == branch)
                    return mod;
            }
            return null;
        }

        public static WeaponModDef GetModById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            return ModById.TryGetValue(id, out var mod) ? mod : null;
        }

        public static WeaponVisualTier GetVisualTierForLevel(int level)
        {
            if (level >= 8) return WeaponVisualTier.Tier3_GoldNeonExec;
            if (level >= 4) return WeaponVisualTier.Tier2_BlueTapePentium;
            return WeaponVisualTier.Tier1_Junk90s;
        }

        public static WeaponVisualStageDef GetVisualStageDef(int level)
        {
            var tier = GetVisualTierForLevel(level);
            for (int i = 0; i < VisualStages.Length; i++)
            {
                if (VisualStages[i].Tier == tier) return VisualStages[i];
            }
            return VisualStages[0];
        }

        private static WeaponStatModifiers Mod(
            float dmg = 1f,
            float fireRate = 1f,
            float recoil = 1f,
            float radius = 1f,
            float overheat = 1f,
            float reload = 1f,
            float armor = 1f,
            float unarmored = 1f,
            float mag = 1f,
            float projSpeed = 1f)
        {
            return new WeaponStatModifiers
            {
                DamageMultiplier = dmg,
                FireRateMultiplier = fireRate,
                RecoilMultiplier = recoil,
                RadiusOrRangeMultiplier = radius,
                OverheatRateMultiplier = overheat,
                ReloadTimeMultiplier = reload,
                ArmorDamageMultiplier = armor,
                UnarmoredDamageMultiplier = unarmored,
                MagazineMultiplier = mag,
                ProjectileSpeedMultiplier = projSpeed,
                SpecialFlags = OverclockSpecialFlags.None
            };
        }
    }
}
