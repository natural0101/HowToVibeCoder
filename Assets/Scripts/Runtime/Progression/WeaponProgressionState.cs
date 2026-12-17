using System;
using System.Collections.Generic;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using UnityEngine;

namespace HowToVibeCoder.Progression
{
    /// <summary>
    /// Serializable per-weapon progression entry.
    /// </summary>
    [Serializable]
    public sealed class WeaponProgressEntry
    {
        public WeaponType Weapon;
        public int Level = 1; // 1..10
        public ModBranchChoice Level4Mod = ModBranchChoice.None;
        public ModBranchChoice Level8Mod = ModBranchChoice.None;
        public string EquippedOverclockId = string.Empty;
        public List<string> UnlockedOverclockIds = new List<string>();
    }

    /// <summary>
    /// Serializable consumable inventory slot.
    /// </summary>
    [Serializable]
    public struct ConsumableStackDto
    {
        public ConsumableId Id;
        public int Count;
        // A spent last charge can still have an active effect and a cooldown.
        public float BuffRemaining;
        public float CooldownRemaining;
    }

    /// <summary>
    /// Full serializable DTO for save/load integration.
    /// </summary>
    [Serializable]
    public sealed class WeaponProgressionSnapshot
    {
        public int SchemaVersion = 2;
        public List<WeaponProgressEntry> Weapons = new List<WeaponProgressEntry>();
        public List<string> OwnedBadgeIds = new List<string>();
        public List<string> EquippedBadgeIds = new List<string>();
        public List<ConsumableStackDto> Consumables = new List<ConsumableStackDto>();
        public float CoffeeTremorRemaining;
        public List<KpiPactId> ActiveKpiPacts = new List<KpiPactId>();
        public int TotalBadgesShredded;
        public int TotalShredCashEarned;
    }

    /// <summary>
    /// Aggregated final stats for a single weapon consumed by WeaponSystem and Shop/HUD UI.
    /// </summary>
    [Serializable]
    public struct AggregatedWeaponStats
    {
        public WeaponType Weapon;
        public int Level;
        public WeaponVisualTier VisualTier;
        public float DamageMultiplier;
        public float FireRateMultiplier;
        public float RecoilMultiplier;
        public float RadiusOrRangeMultiplier;
        public float OverheatRateMultiplier;
        public float ReloadTimeMultiplier;
        public float ArmorDamageMultiplier;
        public float UnarmoredDamageMultiplier;
        public float BossAndSbDamageMultiplier;
        public float MagazineMultiplier;
        public float ProjectileSpeedMultiplier;
        public float MeleeCritChanceBonus;
        public float SpecialCooldownSeconds;
        public float SpecialRangeMeters;
        public OverclockSpecialFlags SpecialFlags;
        public bool FirstShotSwapBonusReady;
        public bool HasCaffeineTremor;
        public string EquippedOverclockId;
    }

    /// <summary>
    /// Aggregated global passive stats from badges, consumables, and KPI-Pact modifiers.
    /// </summary>
    [Serializable]
    public struct AggregatedPassiveStats
    {
        public float RewardMultiplier;
        public float SecurityMultiplier;
        public float TechDebtMultiplier;
        public float DeskIncomeMultiplier;
        public float ContractPayoutMultiplier;
        public float CommonCoderCashMultiplier;
        public float StylePointsMultiplier;
        public float SynergyDamageMultiplier;
        public float PanelRepairSpeedMultiplier;
        public float CarrySpeedMultiplier;
        public float StaminaMultiplier;
        public float ConsumablePriceMultiplier;
        public float ConsumableDurationMultiplier;
        public float TurretDamageTakenMultiplier;
        public float EliteHpMultiplier;
        public float PagerCooldownMultiplier;
        public float SoftWipeRetention;
        public int BonusMaxHp;
        public bool GoldenSkinsEligible;
        public BadgeSpecialFlags BadgeFlags;
    }

    /// <summary>
    /// Runtime progression state singleton managing weapon levels 1-10, Lv4/Lv8 mod forks,
    /// Overclocks, Corporate Badges (including shredder), Consumables + active buff timers,
    /// and endgame KPI-Pact modifiers.
    /// </summary>
    public sealed class WeaponProgressionState : MonoBehaviour
    {
        public const int MinWeaponLevel = 1;
        public const int MaxWeaponLevel = 10;
        public const int MaxEquippedBadges = 4;
        private const float CoffeeTremorSeconds = 4f;

        private static WeaponProgressionState _instance;
        public static WeaponProgressionState Instance => _instance;

        private readonly Dictionary<WeaponType, WeaponProgressEntry> _weapons = new Dictionary<WeaponType, WeaponProgressEntry>();
        private readonly List<string> _ownedBadges = new List<string>();
        private readonly List<string> _equippedBadges = new List<string>();
        private readonly Dictionary<ConsumableId, int> _consumables = new Dictionary<ConsumableId, int>();
        private readonly Dictionary<ConsumableId, float> _activeBuffTimers = new Dictionary<ConsumableId, float>();
        private readonly Dictionary<ConsumableId, float> _consumableCooldowns = new Dictionary<ConsumableId, float>();
        private readonly HashSet<KpiPactId> _activeKpiPacts = new HashSet<KpiPactId>();

        private float _coffeeTremorRemaining;
        private int _totalBadgesShredded;
        private int _totalShredCashEarned;

        public event Action OnProgressionChanged;
        public event Action<WeaponType, int, WeaponVisualTier> OnWeaponUpgraded;
        public event Action<WeaponType, OverclockDef> OnOverclockEquipped;
        public event Action<CorporateBadgeDef, int> OnBadgeShredded;
        public event Action<ConsumableDef> OnConsumableUsed;
        public event Action<int> OnEmergencyHotfixTriggered; // arg = TechDebt removed
        public event Action OnKpiPactChanged;

        public bool HasCaffeineTremor => _coffeeTremorRemaining > 0f;
        public IReadOnlyList<string> OwnedBadgeIds => _ownedBadges;
        public IReadOnlyList<string> EquippedBadgeIds => _equippedBadges;
        public int TotalBadgesShredded => _totalBadgesShredded;
        public int TotalShredCashEarned => _totalShredCashEarned;

        public static WeaponProgressionState EnsureInstance()
        {
            if (_instance != null) return _instance;
            var existing = FindFirstObjectByType<WeaponProgressionState>();
            if (existing != null)
            {
                _instance = existing;
                return _instance;
            }

            var go = new GameObject(nameof(WeaponProgressionState));
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<WeaponProgressionState>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            InitializeDefaults();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_coffeeTremorRemaining > 0f)
                _coffeeTremorRemaining = Mathf.Max(0f, _coffeeTremorRemaining - dt);

            TickTimerDict(_activeBuffTimers, dt);
            TickTimerDict(_consumableCooldowns, dt);
        }

        public void InitializeDefaults()
        {
            _weapons.Clear();
            foreach (var wt in GameStateManager.WeaponOrder)
            {
                _weapons[wt] = new WeaponProgressEntry
                {
                    Weapon = wt,
                    Level = MinWeaponLevel,
                    Level4Mod = ModBranchChoice.None,
                    Level8Mod = ModBranchChoice.None,
                    EquippedOverclockId = string.Empty
                };
            }

            _consumables.Clear();
            foreach (var def in CorporateBadgeCatalog.Consumables)
                _consumables[def.Id] = 0;

            _activeBuffTimers.Clear();
            _consumableCooldowns.Clear();
            _ownedBadges.Clear();
            _equippedBadges.Clear();
            _activeKpiPacts.Clear();
            _coffeeTremorRemaining = 0f;
            _totalBadgesShredded = 0;
            _totalShredCashEarned = 0;
        }

        // ==================== WEAPON LEVELS (1-10) ====================

        /// <summary>
        /// Blueprint upgrade curve: round(80 * 1.45^(n-1), -1).
        /// n=1 -> $80, n=2 -> $120, ..., n=10 -> $2270.
        /// </summary>
        public static int CalculateLevelUpgradeCost(int targetLevel)
        {
            int n = Mathf.Clamp(targetLevel, MinWeaponLevel, MaxWeaponLevel);
            float raw = 80f * Mathf.Pow(1.45f, n - 1);
            return Mathf.RoundToInt(raw / 10f) * 10;
        }

        public int GetWeaponLevel(WeaponType weapon)
        {
            return _weapons.TryGetValue(weapon, out var entry) ? entry.Level : MinWeaponLevel;
        }

        public WeaponVisualTier GetWeaponVisualTier(WeaponType weapon)
        {
            return OverclockCatalog.GetVisualTierForLevel(GetWeaponLevel(weapon));
        }

        public int GetNextUpgradeCost(WeaponType weapon)
        {
            if (!_weapons.TryGetValue(weapon, out var entry) || entry.Level >= MaxWeaponLevel) return 0;
            return CalculateLevelUpgradeCost(entry.Level + 1);
        }

        public bool TryUpgradeWeapon(WeaponType weapon, bool chargeGameStateCash = true)
        {
            if (!_weapons.TryGetValue(weapon, out var entry)) return false;
            if (entry.Level >= MaxWeaponLevel) return false;

            if (chargeGameStateCash)
            {
                var game = GameStateManager.Instance;
                int cost = CalculateLevelUpgradeCost(entry.Level + 1);
                if (game == null || !game.HasWeapon(weapon) || !game.TrySpendCash(cost)) return false;
            }

            entry.Level = Mathf.Clamp(entry.Level + 1, MinWeaponLevel, MaxWeaponLevel);
            var visualTier = OverclockCatalog.GetVisualTierForLevel(entry.Level);
            int handlingBonus = GetEvolutionBonusPercent(entry.Level);
            if (handlingBonus != GetEvolutionBonusPercent(entry.Level - 1))
                AnnounceEvolution(weapon, handlingBonus);
            OnWeaponUpgraded?.Invoke(weapon, entry.Level, visualTier);
            OnProgressionChanged?.Invoke();
            return true;
        }

        // A handling upgrade at each visual evolution, plus one final step at mastery.
        private static int GetEvolutionBonusPercent(int level)
        {
            int steps = (int)OverclockCatalog.GetVisualTierForLevel(level) - (int)WeaponVisualTier.Tier1_Junk90s;
            if (level == MaxWeaponLevel) steps++;
            return 8 * steps;
        }

        private static void AnnounceEvolution(WeaponType weapon, int bonusPercent)
        {
            string template = weapon switch
            {
                WeaponType.CaptureNet => LocalizationDB.T("Сачок: +{0}% к дальности взмаха.", "Net swing reach: +{0}%.", "捕网挥动距离：+{0}%。"),
                WeaponType.Belt => LocalizationDB.T("Ремень: +{0} п. п. к шансу критического удара.", "Belt crit chance: +{0} percentage points.", "皮带暴击率：提高 {0} 个百分点。"),
                WeaponType.SolderingIron => LocalizationDB.T("Паяльник: на {0}% меньше нагрева при контакте.", "Soldering iron: {0}% less heat buildup during contact.", "电烙铁接触时的热量积累减少 {0}%。"),
                WeaponType.MicroUzi => LocalizationDB.T("Микро-Узи: отдача снижена на {0}%.", "Micro Uzi recoil: −{0}%.", "微型乌兹后坐力降低 {0}%。"),
                WeaponType.SawedOff => LocalizationDB.T("Обрез: перезарядка на {0}% короче.", "Sawed-off reload time: −{0}%.", "短管霰弹枪装填时间缩短 {0}%。"),
                _ => null
            };
            if (template != null)
                GameStateManager.Instance?.QueueBanner(string.Format(template, bonusPercent));
        }

        // ==================== MOD FORKS (LV 4 & LV 8) ====================

        public ModBranchChoice GetModChoice(WeaponType weapon, WeaponModTier tier)
        {
            if (!_weapons.TryGetValue(weapon, out var entry)) return ModBranchChoice.None;
            return tier switch
            {
                WeaponModTier.Level4 => entry.Level4Mod,
                WeaponModTier.Level8 => entry.Level8Mod,
                _ => ModBranchChoice.None
            };
        }

        public bool CanSelectModTier(WeaponType weapon, WeaponModTier tier)
        {
            return (tier == WeaponModTier.Level4 || tier == WeaponModTier.Level8) &&
                   _weapons.TryGetValue(weapon, out var entry) && entry.Level >= (int)tier;
        }

        public bool SetModChoice(WeaponType weapon, WeaponModTier tier, ModBranchChoice branch)
        {
            if (!_weapons.TryGetValue(weapon, out var entry)) return false;
            if (!CanSelectModTier(weapon, tier)) return false;
            if (branch != ModBranchChoice.None && OverclockCatalog.GetMod(weapon, tier, branch) == null) return false;

            if (tier == WeaponModTier.Level4) entry.Level4Mod = branch;
            else entry.Level8Mod = branch;

            OnProgressionChanged?.Invoke();
            return true;
        }

        // ==================== OVERCLOCKS ====================

        public bool IsOverclockUnlocked(string overclockId)
        {
            var def = OverclockCatalog.GetOverclockById(overclockId);
            if (def == null || !_weapons.TryGetValue(def.Weapon, out var entry)) return false;
            return entry.UnlockedOverclockIds.Contains(overclockId);
        }

        public OverclockDef GetEquippedOverclock(WeaponType weapon)
        {
            if (!_weapons.TryGetValue(weapon, out var entry)) return null;
            return OverclockCatalog.GetOverclockById(entry.EquippedOverclockId);
        }

        public bool TryUnlockOverclock(string overclockId, bool chargeGameStateCash = true)
        {
            var def = OverclockCatalog.GetOverclockById(overclockId);
            if (def == null || !_weapons.TryGetValue(def.Weapon, out var entry)) return false;
            if (entry.UnlockedOverclockIds.Contains(overclockId)) return true;

            if (chargeGameStateCash && GameStateManager.Instance != null)
            {
                if (!GameStateManager.Instance.TrySpendCash(def.UnlockCost)) return false;
            }

            entry.UnlockedOverclockIds.Add(overclockId);
            if (string.IsNullOrEmpty(entry.EquippedOverclockId))
            {
                entry.EquippedOverclockId = overclockId;
                OnOverclockEquipped?.Invoke(def.Weapon, def);
            }

            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool EquipOverclock(WeaponType weapon, string overclockId)
        {
            if (!_weapons.TryGetValue(weapon, out var entry)) return false;

            if (string.IsNullOrEmpty(overclockId))
            {
                entry.EquippedOverclockId = string.Empty;
                OnOverclockEquipped?.Invoke(weapon, null);
                OnProgressionChanged?.Invoke();
                return true;
            }

            var def = OverclockCatalog.GetOverclockById(overclockId);
            if (def == null || def.Weapon != weapon) return false;
            if (!entry.UnlockedOverclockIds.Contains(overclockId)) return false;

            entry.EquippedOverclockId = overclockId;
            OnOverclockEquipped?.Invoke(weapon, def);
            OnProgressionChanged?.Invoke();
            return true;
        }

        // ==================== CORPORATE BADGES & SHREDDER ====================

        public bool HasBadge(string badgeId) => _ownedBadges.Contains(badgeId);
        public bool IsBadgeEquipped(string badgeId) => _equippedBadges.Contains(badgeId);

        public bool TryAcquireBadge(string badgeId, bool chargeGameStateCash = true)
        {
            var def = CorporateBadgeCatalog.GetBadgeById(badgeId);
            if (def == null || _ownedBadges.Contains(badgeId)) return false;

            if (chargeGameStateCash && GameStateManager.Instance != null)
            {
                if (!GameStateManager.Instance.TrySpendCash(def.ShopPrice)) return false;
            }

            _ownedBadges.Add(badgeId);
            if (_equippedBadges.Count < MaxEquippedBadges)
                _equippedBadges.Add(badgeId);

            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool EquipBadge(string badgeId)
        {
            if (!_ownedBadges.Contains(badgeId) || _equippedBadges.Contains(badgeId)) return false;
            if (_equippedBadges.Count >= MaxEquippedBadges) return false;

            _equippedBadges.Add(badgeId);
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool UnequipBadge(string badgeId)
        {
            if (!_equippedBadges.Remove(badgeId)) return false;
            OnProgressionChanged?.Invoke();
            return true;
        }

        internal int ShredValue(CorporateBadgeDef badge)
        {
            if (badge == null) return 0;
            bool stamped = !string.Equals(badge.Id, "director_rubber_stamp", StringComparison.Ordinal) &&
                HasEquippedBadgeFlag(BadgeSpecialFlags.ShredderCashBonus);
            return stamped ? Mathf.RoundToInt(badge.ShredCashValue * 1.25f) : badge.ShredCashValue;
        }

        public int ShredBadge(string badgeId, bool creditGameStateCash = true)
        {
            var def = CorporateBadgeCatalog.GetBadgeById(badgeId);
            if (def == null || !_ownedBadges.Contains(badgeId)) return 0;

            var game = creditGameStateCash ? GameStateManager.Instance : null;
            int value = ShredValue(def);
            int cashAwarded = game != null ? game.ReportCredit(value) : value;
            if (cashAwarded <= 0) return 0;

            _equippedBadges.Remove(badgeId);
            _ownedBadges.Remove(badgeId);
            _totalBadgesShredded = (int)Math.Min((long)_totalBadgesShredded + 1, int.MaxValue);
            _totalShredCashEarned = (int)Math.Min((long)_totalShredCashEarned + cashAwarded, int.MaxValue);

            if (game != null)
            {
                string reason = string.Format(
                    LocalizationDB.T("Возврат за бейдж: {0}", "Badge refund: {0}", "徽章退款：{0}"),
                    def.LocalizedName);
                game.CreditRefund(value, reason);
            }

            OnBadgeShredded?.Invoke(def, cashAwarded);
            OnProgressionChanged?.Invoke();
            return cashAwarded;
        }

        // ==================== CONSUMABLES ====================

        public int GetConsumableCount(ConsumableId id)
        {
            return _consumables.TryGetValue(id, out int count) ? count : 0;
        }

        public bool IsConsumableBuffActive(ConsumableId id)
        {
            return _activeBuffTimers.TryGetValue(id, out float remaining) && remaining > 0f;
        }

        public float GetConsumableBuffRemaining(ConsumableId id)
        {
            return _activeBuffTimers.TryGetValue(id, out float remaining) ? remaining : 0f;
        }

        public float GetConsumableCooldownRemaining(ConsumableId id)
        {
            return _consumableCooldowns.TryGetValue(id, out float remaining) ? remaining : 0f;
        }

        public int GetConsumablePrice(ConsumableId id)
        {
            var def = CorporateBadgeCatalog.GetConsumable(id);
            if (def == null) return 0;
            float mult = GetAggregatedPassiveStats().ConsumablePriceMultiplier;
            return Mathf.Max(10, Mathf.RoundToInt((def.ShopPrice * mult) / 5f) * 5);
        }

        public bool AddConsumable(ConsumableId id, int amount = 1)
        {
            var def = CorporateBadgeCatalog.GetConsumable(id);
            if (def == null || amount <= 0) return false;

            int current = GetConsumableCount(id);
            if (current >= def.MaxCarry) return false;

            _consumables[id] = current + Mathf.Min(amount, def.MaxCarry - current);
            OnProgressionChanged?.Invoke();
            return true;
        }

        public bool TryBuyConsumable(ConsumableId id, bool chargeGameStateCash = true)
        {
            var def = CorporateBadgeCatalog.GetConsumable(id);
            if (def == null) return false;
            if (GetConsumableCount(id) >= def.MaxCarry) return false;

            int price = GetConsumablePrice(id);
            if (chargeGameStateCash && GameStateManager.Instance != null)
            {
                if (!GameStateManager.Instance.TrySpendCash(price)) return false;
            }

            _consumables[id] = GetConsumableCount(id) + 1;
            OnProgressionChanged?.Invoke();
            return true;
        }

        // Spray creates a scene-local zone, not a buff that travels with the player.
        private static bool HasPersonalBuff(ConsumableDef def) =>
            !def.InstantEffect && def.Id != ConsumableId.AntiBugSpray && def.DurationSeconds > 0f;

        public bool UseConsumable(ConsumableId id, Vector3? worldOrigin = null)
        {
            var def = CorporateBadgeCatalog.GetConsumable(id);
            if (def == null) return false;
            if (GetConsumableCount(id) <= 0) return false;
            if (GetConsumableCooldownRemaining(id) > 0f) return false;

            // A guest cannot debit the team's ledger with a private
            // consumable. Never spend the disk for a one-frame local fix.
            if (id == ConsumableId.BackupFloppy1998 && Coop.CoopWorldSync.MirrorsVitals)
            {
                GameStateManager.Instance?.RequestBanner(LocalizationDB.T(
                    "Бэкап запускает ведущий. Дискета осталась у тебя.",
                    "Only the host can restore a backup. You kept the disk.",
                    "只有房主能恢复备份。软盘仍在你的背包中。"), 2.5f);
                return false;
            }
            _consumables[id] = GetConsumableCount(id) - 1;
            if (def.CooldownSeconds > 0f)
                _consumableCooldowns[id] = def.CooldownSeconds;

            float durationMult = GetAggregatedPassiveStats().ConsumableDurationMultiplier;
            float effectiveDuration = def.DurationSeconds * durationMult;

            if (HasPersonalBuff(def))
                _activeBuffTimers[id] = effectiveDuration;

            switch (id)
            {
                case ConsumableId.Coffee3In1:
                    _coffeeTremorRemaining = CoffeeTremorSeconds;
                    break;

                case ConsumableId.AntiBugSpray:
                    Vector3 pos = worldOrigin ?? (Camera.main != null ? Camera.main.transform.position + Camera.main.transform.forward * 2.5f : Vector3.zero);
                    SynergyReactions.EnsureInstance().SpawnAntiBugGasCloud(pos, effectiveDuration);
                    break;

                case ConsumableId.BackupFloppy1998:
                    if (GameStateManager.Instance != null)
                    {
                        var state = GameStateManager.Instance;
                        state.TechDebt = Mathf.Max(0f, state.TechDebt - 25f);
                        state.ProdStability = Mathf.Max(state.ProdStability, 100f - state.TechDebt * 0.65f);
                        GameStateManager.Instance.RequestBanner(
                            LocalizationDB.T("Бэкап 1998 применён: авария P1 закрыта, −25 Техдолга!",
                                             "1998 Backup applied: P1 outage resolved, -25 Tech Debt!",
                                             "已使用 1998 年备份软盘：P1 事故已解决，技术债减少 25 点！"),
                            3.5f);
                    }
                    OnEmergencyHotfixTriggered?.Invoke(25);
                    break;

                case ConsumableId.DeadlineBar:
                    if (PlayerFPSController.Instance != null)
                    {
                        var player = PlayerFPSController.Instance;
                        player.Health = Mathf.Min(player.MaxHealth, player.Health + 45f);
                    }
                    if (GameStateManager.Instance != null)
                    {
                        GameStateManager.Instance.RequestBanner(
                            LocalizationDB.T("Батончик «Дедлайн»: +45 HP и +20% скорости переноски!",
                                             "Deadline Bar: +45 HP & +20% carry speed!",
                                             "「死线」能量棒：恢复 45 点生命值，搬运速度提升 20%！"),
                            2.8f);
                    }
                    break;
            }

            OnConsumableUsed?.Invoke(def);
            OnProgressionChanged?.Invoke();
            return true;
        }

        // ==================== KPI-PACT ENDGAME MODIFIERS ====================

        public bool IsKpiPactActive(KpiPactId pactId) => _activeKpiPacts.Contains(pactId);

        public IReadOnlyCollection<KpiPactId> ActiveKpiPacts => _activeKpiPacts;

        public void SetKpiPactActive(KpiPactId pactId, bool active)
        {
            if (CorporateBadgeCatalog.GetKpiPact(pactId) == null) return;
            bool changed = active ? _activeKpiPacts.Add(pactId) : _activeKpiPacts.Remove(pactId);
            if (!changed) return;
            OnKpiPactChanged?.Invoke();
            OnProgressionChanged?.Invoke();
        }

        public bool ToggleKpiPact(KpiPactId pactId)
        {
            bool nowActive = !_activeKpiPacts.Contains(pactId);
            SetKpiPactActive(pactId, nowActive);
            return IsKpiPactActive(pactId);
        }

        public void ClearAllKpiPacts()
        {
            if (_activeKpiPacts.Count == 0) return;
            _activeKpiPacts.Clear();
            OnKpiPactChanged?.Invoke();
            OnProgressionChanged?.Invoke();
        }

        // ==================== STAT AGGREGATION ====================

        public AggregatedWeaponStats GetAggregatedWeaponStats(
            WeaponType weapon,
            bool hasTeammateOrDroneNearby = false,
            bool isHighStyleRank = false)
        {
            int level = GetWeaponLevel(weapon);
            // Smooth per-level progression: +8% damage & +3% fire rate per level above 1
            float levelDmgMult = 1f + (level - 1) * 0.08f;
            float levelRateMult = 1f + (level - 1) * 0.03f;

            var combined = WeaponStatModifiers.Identity;
            combined.DamageMultiplier = levelDmgMult;
            combined.FireRateMultiplier = levelRateMult;
            float evolutionBonus = GetEvolutionBonusPercent(level) * 0.01f;
            float meleeCritBonus = 0f;
            switch (weapon)
            {
                case WeaponType.CaptureNet:
                    combined.RadiusOrRangeMultiplier += evolutionBonus;
                    break;
                case WeaponType.Belt:
                    meleeCritBonus = evolutionBonus;
                    break;
                case WeaponType.SolderingIron:
                    combined.OverheatRateMultiplier -= evolutionBonus;
                    break;
                case WeaponType.MicroUzi:
                    combined.RecoilMultiplier -= evolutionBonus;
                    break;
                case WeaponType.SawedOff:
                    combined.ReloadTimeMultiplier -= evolutionBonus;
                    break;
            }

            string equippedOcId = string.Empty;
            if (_weapons.TryGetValue(weapon, out var entry))
            {
                var mod4 = OverclockCatalog.GetMod(weapon, WeaponModTier.Level4, entry.Level4Mod);
                if (mod4 != null) combined = combined.Combine(mod4.Modifiers);

                var mod8 = OverclockCatalog.GetMod(weapon, WeaponModTier.Level8, entry.Level8Mod);
                if (mod8 != null) combined = combined.Combine(mod8.Modifiers);

                var oc = OverclockCatalog.GetOverclockById(entry.EquippedOverclockId);
                if (oc != null)
                {
                    equippedOcId = oc.Id;
                    combined = combined.Combine(oc.Modifiers);
                }
            }

            // Apply badge & consumable bonuses relevant to weapon handling
            float reloadSpeedBonus = 0f;
            float bossSbDmgBonus = 0f;
            float solderOverheatDelta = 0f;
            bool firstShotSwapBonus = false;

            foreach (var badgeId in _equippedBadges)
            {
                var badge = CorporateBadgeCatalog.GetBadgeById(badgeId);
                if (badge == null) continue;
                var m = badge.Modifiers;

                if ((m.SpecialFlags & BadgeSpecialFlags.TeamProximityBonus) != 0)
                {
                    if (hasTeammateOrDroneNearby)
                        reloadSpeedBonus += m.ReloadSpeedBonus;
                }
                else
                {
                    reloadSpeedBonus += m.ReloadSpeedBonus;
                }

                bossSbDmgBonus += m.BossAndSbDamageBonus;
                meleeCritBonus += m.MeleeCritBonus;
                solderOverheatDelta += m.SolderOverheatDelta;

                if ((m.SpecialFlags & BadgeSpecialFlags.FirstShotSwapBonus) != 0)
                    firstShotSwapBonus = true;
            }

            if (IsConsumableBuffActive(ConsumableId.Coffee3In1))
                reloadSpeedBonus += 0.35f;

            if (weapon == WeaponType.SolderingIron && IsConsumableBuffActive(ConsumableId.RosinFlux))
            {
                combined.DamageMultiplier *= 1.35f;
                combined.OverheatRateMultiplier *= 0.50f;
            }

            if (weapon == WeaponType.SolderingIron)
                combined.OverheatRateMultiplier = Mathf.Max(0.25f, combined.OverheatRateMultiplier * (1f + solderOverheatDelta));

            float finalReloadTimeMult = combined.ReloadTimeMultiplier / Mathf.Max(0.35f, 1f + reloadSpeedBonus);

            return new AggregatedWeaponStats
            {
                Weapon = weapon,
                Level = level,
                VisualTier = OverclockCatalog.GetVisualTierForLevel(level),
                DamageMultiplier = combined.DamageMultiplier,
                FireRateMultiplier = combined.FireRateMultiplier,
                RecoilMultiplier = combined.RecoilMultiplier,
                RadiusOrRangeMultiplier = combined.RadiusOrRangeMultiplier,
                OverheatRateMultiplier = combined.OverheatRateMultiplier,
                ReloadTimeMultiplier = finalReloadTimeMult,
                ArmorDamageMultiplier = combined.ArmorDamageMultiplier,
                UnarmoredDamageMultiplier = combined.UnarmoredDamageMultiplier,
                BossAndSbDamageMultiplier = 1f + bossSbDmgBonus,
                MagazineMultiplier = combined.MagazineMultiplier,
                ProjectileSpeedMultiplier = combined.ProjectileSpeedMultiplier,
                MeleeCritChanceBonus = Mathf.Clamp01(meleeCritBonus),
                SpecialCooldownSeconds = combined.SpecialCooldownSeconds,
                SpecialRangeMeters = combined.SpecialRangeMeters,
                SpecialFlags = combined.SpecialFlags,
                FirstShotSwapBonusReady = firstShotSwapBonus,
                HasCaffeineTremor = HasCaffeineTremor,
                EquippedOverclockId = equippedOcId
            };
        }

        public AggregatedPassiveStats GetAggregatedPassiveStats(
            bool hasTeammateOrDroneNearby = false,
            bool isHighStyleRank = false,
            bool isFinalThreeMinutes = false)
        {
            float rewardMult = 1f;
            float securityMult = 1f;
            float techDebtMult = 1f;
            float deskIncomeMult = 1f;
            float contractPayoutMult = 1f;
            float commonCoderCashMult = 1f;
            float stylePointsMult = 1f;
            float synergyDamageMult = 1f;
            float panelRepairSpeedMult = 1f;
            float carrySpeedMult = 1f;
            float staminaMult = 1f;
            float consumablePriceMult = 1f;
            float consumableDurationMult = 1f;
            float turretDamageTakenMult = 1f;
            float eliteHpMult = 1f;
            float pagerCooldownMult = 1f;
            float softWipeRetention = 0.70f;
            int bonusMaxHp = 0;
            bool goldenSkinsEligible = false;
            BadgeSpecialFlags flags = BadgeSpecialFlags.None;

            foreach (var badgeId in _equippedBadges)
            {
                var badge = CorporateBadgeCatalog.GetBadgeById(badgeId);
                if (badge == null) continue;
                var m = badge.Modifiers;
                flags |= m.SpecialFlags;

                if ((m.SpecialFlags & BadgeSpecialFlags.TeamProximityBonus) != 0)
                {
                    if (hasTeammateOrDroneNearby)
                        deskIncomeMult += m.DeskIncomeBonus;
                }
                else
                {
                    deskIncomeMult += m.DeskIncomeBonus;
                }

                if ((m.SpecialFlags & BadgeSpecialFlags.HighStyleStaticDash) != 0)
                {
                    if (isHighStyleRank)
                        techDebtMult += m.TechDebtGrowthDelta;
                }
                else
                {
                    techDebtMult += m.TechDebtGrowthDelta;
                }

                if ((m.SpecialFlags & BadgeSpecialFlags.Last3MinPayoutBonus) != 0 && isFinalThreeMinutes)
                    rewardMult += 0.18f;

                commonCoderCashMult += m.CommonCoderCashDelta;
                securityMult += m.SecurityGainDelta;
                contractPayoutMult += m.ContractPayoutBonus;
                stylePointsMult += m.StylePointsBonus;
                synergyDamageMult += m.SynergyDamageBonus;
                panelRepairSpeedMult += m.PanelRepairSpeedBonus;
                carrySpeedMult += m.CarrySpeedBonus;
                turretDamageTakenMult += m.TurretDamageTakenDelta;
                consumableDurationMult += m.ConsumableDurationBonus;
                pagerCooldownMult += m.PagerCooldownDelta;
                bonusMaxHp += m.BonusMaxHp;
            }

            foreach (var pactId in _activeKpiPacts)
            {
                var pact = CorporateBadgeCatalog.GetKpiPact(pactId);
                if (pact == null) continue;

                rewardMult += pact.RewardMultiplierDelta;
                securityMult += pact.SecurityMultiplierDelta;
                techDebtMult += pact.TechDebtMultiplierDelta;
                consumablePriceMult += pact.ConsumablePriceDelta;
                eliteHpMult += pact.EliteHpMultiplierDelta;
                if (pact.SoftWipeRetentionOverride > 0f)
                    softWipeRetention = Mathf.Min(softWipeRetention, pact.SoftWipeRetentionOverride);
                if (pact.UnlocksGoldenSkins)
                    goldenSkinsEligible = true;
            }

            if (IsConsumableBuffActive(ConsumableId.Coffee3In1))
                staminaMult += 0.40f;
            if (IsConsumableBuffActive(ConsumableId.DeadlineBar))
                carrySpeedMult += 0.20f;

            return new AggregatedPassiveStats
            {
                RewardMultiplier = Mathf.Max(0.25f, rewardMult),
                SecurityMultiplier = Mathf.Max(0.25f, securityMult),
                TechDebtMultiplier = Mathf.Max(0.25f, techDebtMult),
                DeskIncomeMultiplier = Mathf.Max(0.50f, deskIncomeMult),
                ContractPayoutMultiplier = Mathf.Max(0.50f, contractPayoutMult),
                CommonCoderCashMultiplier = Mathf.Max(0.50f, commonCoderCashMult),
                StylePointsMultiplier = Mathf.Max(0.50f, stylePointsMult),
                SynergyDamageMultiplier = Mathf.Max(0.50f, synergyDamageMult),
                PanelRepairSpeedMultiplier = Mathf.Max(0.50f, panelRepairSpeedMult),
                CarrySpeedMultiplier = Mathf.Max(0.50f, carrySpeedMult),
                StaminaMultiplier = Mathf.Max(0.50f, staminaMult),
                ConsumablePriceMultiplier = Mathf.Max(0.50f, consumablePriceMult),
                ConsumableDurationMultiplier = Mathf.Max(0.50f, consumableDurationMult),
                TurretDamageTakenMultiplier = Mathf.Clamp(turretDamageTakenMult, 0.35f, 2f),
                EliteHpMultiplier = Mathf.Max(0.50f, eliteHpMult),
                PagerCooldownMultiplier = Mathf.Clamp(pagerCooldownMult, 0.40f, 2f),
                SoftWipeRetention = softWipeRetention,
                BonusMaxHp = bonusMaxHp,
                GoldenSkinsEligible = goldenSkinsEligible,
                BadgeFlags = flags
            };
        }

        public bool HasEquippedBadgeFlag(BadgeSpecialFlags flag)
        {
            foreach (var badgeId in _equippedBadges)
            {
                var def = CorporateBadgeCatalog.GetBadgeById(badgeId);
                if (def != null && (def.Modifiers.SpecialFlags & flag) != 0)
                    return true;
            }
            return false;
        }

        // ==================== SERIALIZATION (SAVE / LOAD) ====================

        public WeaponProgressionSnapshot ToSnapshot()
        {
            var snap = new WeaponProgressionSnapshot
            {
                CoffeeTremorRemaining = _coffeeTremorRemaining,
                TotalBadgesShredded = _totalBadgesShredded,
                TotalShredCashEarned = _totalShredCashEarned
            };

            foreach (var kv in _weapons)
            {
                var copy = new WeaponProgressEntry
                {
                    Weapon = kv.Value.Weapon,
                    Level = kv.Value.Level,
                    Level4Mod = kv.Value.Level4Mod,
                    Level8Mod = kv.Value.Level8Mod,
                    EquippedOverclockId = kv.Value.EquippedOverclockId,
                    UnlockedOverclockIds = new List<string>(kv.Value.UnlockedOverclockIds)
                };
                snap.Weapons.Add(copy);
            }

            snap.OwnedBadgeIds.AddRange(_ownedBadges);
            snap.EquippedBadgeIds.AddRange(_equippedBadges);

            foreach (var kv in _consumables)
            {
                snap.Consumables.Add(new ConsumableStackDto
                {
                    Id = kv.Key,
                    Count = kv.Value,
                    BuffRemaining = GetConsumableBuffRemaining(kv.Key),
                    CooldownRemaining = GetConsumableCooldownRemaining(kv.Key)
                });
            }

            foreach (var pact in _activeKpiPacts)
                snap.ActiveKpiPacts.Add(pact);

            return snap;
        }

        private static float RestoreSeconds(float seconds, float limit) =>
            float.IsNaN(seconds) || float.IsInfinity(seconds) ? 0f : Mathf.Clamp(seconds, 0f, limit);

        public void ApplySnapshot(WeaponProgressionSnapshot snap)
        {
            InitializeDefaults();
            if (snap == null) return;

            if (snap.Weapons != null)
            {
                foreach (var entry in snap.Weapons)
                {
                    if (entry == null || !_weapons.ContainsKey(entry.Weapon)) continue;
                    var restored = new WeaponProgressEntry
                    {
                        Weapon = entry.Weapon,
                        Level = Mathf.Clamp(entry.Level, MinWeaponLevel, MaxWeaponLevel)
                    };
                    if (restored.Level >= (int)WeaponModTier.Level4 &&
                        OverclockCatalog.GetMod(entry.Weapon, WeaponModTier.Level4, entry.Level4Mod) != null)
                        restored.Level4Mod = entry.Level4Mod;
                    if (restored.Level >= (int)WeaponModTier.Level8 &&
                        OverclockCatalog.GetMod(entry.Weapon, WeaponModTier.Level8, entry.Level8Mod) != null)
                        restored.Level8Mod = entry.Level8Mod;
                    if (entry.UnlockedOverclockIds != null)
                    {
                        foreach (var id in entry.UnlockedOverclockIds)
                            if (OverclockCatalog.GetOverclockById(id)?.Weapon == entry.Weapon && !restored.UnlockedOverclockIds.Contains(id))
                                restored.UnlockedOverclockIds.Add(id);
                    }

                    // Older saves can have an equipped overclock without an unlock list.
                    var equipped = OverclockCatalog.GetOverclockById(entry.EquippedOverclockId);
                    if (equipped != null && equipped.Weapon == entry.Weapon)
                    {
                        restored.EquippedOverclockId = equipped.Id;
                        if (!restored.UnlockedOverclockIds.Contains(equipped.Id))
                            restored.UnlockedOverclockIds.Add(equipped.Id);
                    }
                    _weapons[entry.Weapon] = restored;
                }
            }

            if (snap.OwnedBadgeIds != null)
            {
                foreach (var id in snap.OwnedBadgeIds)
                {
                    if (CorporateBadgeCatalog.GetBadgeById(id) != null && !_ownedBadges.Contains(id))
                        _ownedBadges.Add(id);
                }
            }

            if (snap.EquippedBadgeIds != null)
            {
                foreach (var id in snap.EquippedBadgeIds)
                {
                    if (_ownedBadges.Contains(id) && !_equippedBadges.Contains(id) && _equippedBadges.Count < MaxEquippedBadges)
                        _equippedBadges.Add(id);
                }
            }

            if (snap.Consumables != null)
            {
                // A duration badge can be removed between using the consumable and saving.
                float maxDurationMultiplier = 1f;
                foreach (var badge in CorporateBadgeCatalog.Badges)
                    maxDurationMultiplier += Mathf.Max(0f, badge.Modifiers.ConsumableDurationBonus);

                var restoredIds = new HashSet<ConsumableId>();
                foreach (var stack in snap.Consumables)
                {
                    var def = CorporateBadgeCatalog.GetConsumable(stack.Id);
                    if (def == null || !restoredIds.Add(stack.Id)) continue;
                    _consumables[stack.Id] = Mathf.Clamp(stack.Count, 0, def.MaxCarry);

                    // Version 1 has no timers: missing float fields deserialize as zero.
                    // Never replay use events, heals or other instant effects on load.
                    float cooldown = RestoreSeconds(stack.CooldownRemaining, def.CooldownSeconds);
                    if (cooldown > 0f) _consumableCooldowns[stack.Id] = cooldown;
                    if (!HasPersonalBuff(def)) continue;
                    float buff = RestoreSeconds(stack.BuffRemaining, def.DurationSeconds * maxDurationMultiplier);
                    if (buff > 0f) _activeBuffTimers[stack.Id] = buff;
                }
                _coffeeTremorRemaining = RestoreSeconds(snap.CoffeeTremorRemaining,
                    Mathf.Min(CoffeeTremorSeconds, GetConsumableBuffRemaining(ConsumableId.Coffee3In1)));
            }

            if (snap.ActiveKpiPacts != null)
            {
                foreach (var pact in snap.ActiveKpiPacts)
                    if (CorporateBadgeCatalog.GetKpiPact(pact) != null)
                        _activeKpiPacts.Add(pact);
            }

            _totalBadgesShredded = Mathf.Max(0, snap.TotalBadgesShredded);
            _totalShredCashEarned = Mathf.Max(0, snap.TotalShredCashEarned);
            OnProgressionChanged?.Invoke();
        }

        public string ToJson(bool prettyPrint = false) => JsonUtility.ToJson(ToSnapshot(), prettyPrint);

        public void FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            var snap = JsonUtility.FromJson<WeaponProgressionSnapshot>(json);
            ApplySnapshot(snap);
        }

        private static void TickTimerDict(Dictionary<ConsumableId, float> dict, float dt)
        {
            if (dict.Count == 0) return;
            var keys = new List<ConsumableId>(dict.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                float next = dict[k] - dt;
                if (next <= 0f) dict.Remove(k);
                else dict[k] = next;
            }
        }
    }
}
