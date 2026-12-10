using System;
using HowToVibeCoder.Coop;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Progression;
using UnityEngine;

namespace HowToVibeCoder.Core
{
    public enum StyleRankTier
    {
        D = 0,
        C = 1,
        B = 2,
        A = 3,
        S = 4,
        SPlus = 5
    }

    public enum WeaponFreshnessTier
    {
        Dull = 0,
        Stale = 1,
        Used = 2,
        Fresh = 3
    }

    [Serializable]
    public struct RarityEconomyDef
    {
        public VibeCoderRarity Rarity;
        public int BaseHrBounty;
        public float PaybackMinutes;
        public float OpenSpaceIncomePerMinute;
        public float TechDebtPerMinute;
        public float ShinyChance;

        public RarityEconomyDef(
            VibeCoderRarity rarity,
            int baseHrBounty,
            float paybackMinutes,
            float techDebtPerMinute,
            float shinyChance)
        {
            Rarity = rarity;
            BaseHrBounty = baseHrBounty;
            PaybackMinutes = paybackMinutes;
            OpenSpaceIncomePerMinute = paybackMinutes > 0.01f ? baseHrBounty / paybackMinutes : 0f;
            TechDebtPerMinute = techDebtPerMinute;
            ShinyChance = shinyChance;
        }
    }

    /// <summary>
    /// Single source of truth for P0 economy curves, 10-level weapon progression,
    /// Open-Space 3.16-3.57 min payback, Style/Freshness multipliers, and 1P/2P/3P co-op scaling.
    /// </summary>
    public static class EconomyProgressionConfig
    {
        // Weapons start at level 1; the first paid upgrade (to level 2) is $120, the last $2,270.
        public const int MaxWeaponLevel = WeaponProgressionState.MaxWeaponLevel;
        public const float WeaponUpgradeBaseCost = 80f;
        public const float WeaponUpgradeGrowth = 1.45f;

        // Floor 1..4 target solo gross cash budgets
        public static readonly int[] FloorTargetGrossCash = { 2500, 4900, 12000, 17900 };

        // Style & Freshness (active payouts only: HR, contracts, bosses)
        public const float StyleMinMultiplier = 0.85f;
        public const float StyleMaxMultiplier = 1.60f;
        public const float MaxOpenSpaceAdditiveBonus = 0.60f;
        public const float MaxActivePayoutMultiplier = 2.00f;
        public const float P1OutagePayoutFactor = 0.50f;
        public const float P1OutageMinMultiplier = 0.25f;

        // Shiny multiplier & chances
        public const float ShinyBountyMultiplier = 1.5f;

        // Co-op economy, wipe, knockout, anti-AFK, anti-softlock
        public const float PersonalQuotaShare = 0.25f;
        public const float SoftWipeRetainRatio = 0.70f;
        public const float KnockoutFineRate = 0.12f;
        public const int KnockoutFineMax = 300;
        public const float CoopDownedWindowSeconds = 20f;
        public const float CoopReviveHoldSeconds = 4f;
        public const float PagerCooldownSeconds = 90f;

        public const int MicroGrantThresholdCash = 50;
        public const int MicroGrantFloor1Amount = 150;
        public const int MicroGrantUpperFloorAmount = 350;
        public const float MicroGrantCooldownSeconds = 180f;
        public const float AntiAfkTimeoutSeconds = 45f;

        // Floor 1 progression gates & anti-farm caps
        public const int KeycardBasePrice = 1500;
        public const int KeycardDiscountedPrice = 750;
        public const int GuruSpawnContractsRequired = 2;
        public const int GuruSpawnBaseEarnedThreshold = 800;
        public const int GuruDefeatCashBonus = 250;
        public const int SecurityGuardBounty = 20;
        public const int SecurityGuardBountyCapPerFloor = 160;
        public const int FrogBatchBonusThreshold = 3;
        public const int FrogBatchBonus = 15;

        // 1P / 2P / 3P scaling tables
        private static readonly float[] SpawnScaleTable = { 1.00f, 1.55f, 2.10f };
        private static readonly float[] EnemyHpScaleTable = { 1.00f, 1.65f, 2.30f };
        private static readonly float[] TechDebtScaleTable = { 1.00f, 1.50f, 2.00f };
        private static readonly int[] ConcurrentFrogsTable = { 3, 4, 5 };
        private static readonly int[] ActiveCodersTable = { 6, 8, 10 };

        // 4 canonical rarities with Open-Space payback in [3.16, 3.57] minutes
        public static readonly RarityEconomyDef CommonEconomy =
            new RarityEconomyDef(VibeCoderRarity.Common, 70, 3.16f, 2.4f, 0.10f);
        public static readonly RarityEconomyDef RareEconomy =
            new RarityEconomyDef(VibeCoderRarity.Rare, 150, 3.30f, 3.6f, 0.15f);
        public static readonly RarityEconomyDef EpicEconomy =
            new RarityEconomyDef(VibeCoderRarity.Epic, 260, 3.45f, 5.0f, 0.20f);
        public static readonly RarityEconomyDef LegendaryEconomy =
            new RarityEconomyDef(VibeCoderRarity.Legendary, 450, 3.57f, 6.8f, 0.25f);

        public static int GetPlayerCount()
        {
            var coop = LanCoopSession.Instance;
            return Mathf.Clamp(coop != null ? coop.ConnectedPlayerCount : 1, 1, 3);
        }

        public static float GetSpawnScale(int playerCount = -1)
        {
            int idx = Mathf.Clamp((playerCount > 0 ? playerCount : GetPlayerCount()) - 1, 0, 2);
            return SpawnScaleTable[idx];
        }

        public static float GetEnemyHpScale(int playerCount = -1)
        {
            int idx = Mathf.Clamp((playerCount > 0 ? playerCount : GetPlayerCount()) - 1, 0, 2);
            return EnemyHpScaleTable[idx];
        }

        public static float GetTechDebtScale(int playerCount = -1)
        {
            int idx = Mathf.Clamp((playerCount > 0 ? playerCount : GetPlayerCount()) - 1, 0, 2);
            return TechDebtScaleTable[idx];
        }

        // Shared gates and department rewards grow at the same rate as available encounters.
        public static float GetCashFlowScale(int playerCount = -1) => GetSpawnScale(playerCount);

        // Credit whole dollars from total earnings, independent of how payouts were batched.
        public static int ComputePersonalQuota(int totalEarned) =>
            (int)(Math.Max(0, totalEarned) * (double)PersonalQuotaShare);

        public static float GetPersonalWeaponPriceScale(int playerCount = -1) => 1.00f;

        public static int GetMaxFrogsPerFloor(int playerCount = -1)
        {
            int p = Mathf.Clamp(playerCount > 0 ? playerCount : GetPlayerCount(), 1, 3);
            return 10 * p;
        }

        public static int GetMaxConcurrentFrogs(int playerCount = -1)
        {
            int idx = Mathf.Clamp((playerCount > 0 ? playerCount : GetPlayerCount()) - 1, 0, 2);
            return ConcurrentFrogsTable[idx];
        }

        public static int GetMaxActiveCoders(int playerCount = -1)
        {
            int idx = Mathf.Clamp((playerCount > 0 ? playerCount : GetPlayerCount()) - 1, 0, 2);
            return ActiveCodersTable[idx];
        }

        public static int GetFrogValue(BugFrogTier tier)
        {
            return tier switch
            {
                BugFrogTier.Syntax2Dollar => 25,
                BugFrogTier.Crash4Dollar => 40,
                BugFrogTier.Hotfix8Dollar => 65,
                _ => 15
            };
        }

        public static int GetWeaponUpgradeCost(int level) =>
            WeaponProgressionState.CalculateLevelUpgradeCost(level);

        public static RarityEconomyDef GetRarityEconomy(VibeCoderRarity rarity)
        {
            return rarity switch
            {
                VibeCoderRarity.Rare => RareEconomy,
                VibeCoderRarity.Epic => EpicEconomy,
                VibeCoderRarity.Legendary or VibeCoderRarity.Elite => LegendaryEconomy,
                _ => CommonEconomy
            };
        }

        public static float GetShinyChance(VibeCoderRarity rarity) => GetRarityEconomy(rarity).ShinyChance;

        public static float GetOpenSpaceIncomePerSecond(VibeCoderRarity rarity, int speciesBounty = 0)
        {
            var def = GetRarityEconomy(rarity);
            if (speciesBounty > 0 && def.PaybackMinutes > 0.01f)
            {
                return (speciesBounty / def.PaybackMinutes) / 60f;
            }
            return def.OpenSpaceIncomePerMinute / 60f;
        }

        public static float GetTechDebtPerSecond(VibeCoderRarity rarity, int playerCount = -1)
        {
            return (GetRarityEconomy(rarity).TechDebtPerMinute / 60f) * GetTechDebtScale(playerCount);
        }

        public static int GetKeycardPrice(bool hasGuruAccessChip, int playerCount = -1)
        {
            int fullPrice = Mathf.RoundToInt(KeycardBasePrice * GetCashFlowScale(playerCount) / 10f) * 10;
            return hasGuruAccessChip ? fullPrice * KeycardDiscountedPrice / KeycardBasePrice : fullPrice;
        }

        public static int GetGuruSpawnCashThreshold(int playerCount = -1)
        {
            return Mathf.RoundToInt(GuruSpawnBaseEarnedThreshold * GetCashFlowScale(playerCount));
        }

        public static StyleRankTier GetStyleRankTier(float stylePoints)
        {
            if (stylePoints >= 290f) return StyleRankTier.SPlus;
            if (stylePoints >= 200f) return StyleRankTier.S;
            if (stylePoints >= 128f) return StyleRankTier.A;
            if (stylePoints >= 72f) return StyleRankTier.B;
            if (stylePoints >= 32f) return StyleRankTier.C;
            return StyleRankTier.D;
        }

        public static float GetStyleMultiplier(float stylePoints)
        {
            return GetStyleRankTier(stylePoints) switch
            {
                StyleRankTier.SPlus => 1.60f,
                StyleRankTier.S => 1.45f,
                StyleRankTier.A => 1.30f,
                StyleRankTier.B => 1.15f,
                StyleRankTier.C => 1.00f,
                _ => 0.85f
            };
        }

        public static float GetFreshnessMultiplier(WeaponFreshnessTier tier)
        {
            return tier switch
            {
                WeaponFreshnessTier.Fresh => 1.5f,
                WeaponFreshnessTier.Used => 1.0f,
                WeaponFreshnessTier.Stale => 0.5f,
                _ => 0.0f
            };
        }

        /// <summary>
        /// Additive combination of Style (0.85x..1.60x) and Open-Space seating bonus,
        /// capped to prevent exponential inflation, then halved during P1 outage (floor 25% of base).
        /// </summary>
        public static float ComputeActivePayoutMultiplier(float styleMultiplier, int seatedCodersCount, bool inP1Outage)
        {
            // Combine percentage points before division: D + three desks and B alone both pay 115%.
            float stylePercent = Mathf.Clamp(styleMultiplier, StyleMinMultiplier, StyleMaxMultiplier) * 100f;
            float seatingPercent = Mathf.Clamp(seatedCodersCount * 10f, 0f, MaxOpenSpaceAdditiveBonus * 100f);
            float combined = Mathf.Min(stylePercent + seatingPercent, MaxActivePayoutMultiplier * 100f) / 100f;
            if (inP1Outage)
            {
                combined = Mathf.Max(P1OutageMinMultiplier, combined * P1OutagePayoutFactor);
            }
            return combined;
        }

        public static int ComputeKnockoutFine(int currentCash)
        {
            if (currentCash <= 0) return 0;
            int raw = Mathf.RoundToInt(currentCash * KnockoutFineRate);
            return Mathf.Clamp(raw, 0, Mathf.Min(currentCash, KnockoutFineMax));
        }

        public static int ComputeSoftWipeRemainingCash(int currentCash) =>
            ComputeSoftWipeRemainingCash(currentCash, SoftWipeRetainRatio);

        public static int ComputeSoftWipeRemainingCash(int currentCash, float retention)
        {
            if (currentCash <= 0 || float.IsNaN(retention) || retention <= 0f) return 0;
            if (retention >= 1f) return currentCash;
            return (int)Math.Round(currentCash * (decimal)retention, MidpointRounding.ToEven);
        }
    }
}
