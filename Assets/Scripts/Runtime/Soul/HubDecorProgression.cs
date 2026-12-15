using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using PlayerPrefs = HowToVibeCoder.Core.GameProfile;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Soul
{
    public enum HubDecorId
    {
        WallCarpet = 0,
        CoffeeBar = 1,
        GoldenBugAquarium = 2,
        EntropicNeonSign = 3,
        MonitorCactus = 4
    }

    [Serializable]
    public struct HubDecorDef
    {
        public HubDecorId Id;
        public string TitleRu;
        public string TitleEn;
        public string TitleZh;
        public string BonusRu;
        public string BonusEn;
        public string BonusZh;
        public int Price;
        public float TechDebtReduction;
        public float RareLuckBonus;
        public int ExtraCoffeeCharges;
        public int FreeSlotRerolls;

        public string Title => LocalizationDB.T(TitleRu, TitleEn, TitleZh);
        public string Bonus => LocalizationDB.T(BonusRu, BonusEn, BonusZh);
    }

    /// <summary>
    /// Reception purchases work immediately. The permanent inventory follows the
    /// paid checkpoint; a second visit to the same shift never reloads a used sign.
    /// </summary>
    public sealed class HubDecorProgression : MonoBehaviour
    {
        public static HubDecorProgression Instance { get; private set; }

        private const string PrefOwnedMask = "HTVC_HubDecor_OwnedMask";
        private const string PrefCycleId = "HTVC_HubDecor_CycleId";
        private const string PrefLockedMask = "HTVC_HubDecor_LockedMask";
        private const string PrefRerollsUsed = "HTVC_HubDecor_RerollsUsed";
        private const string PrefIntegritySig = "HTVC_HubDecor_Integrity";

        public static readonly HubDecorDef[] Catalog =
        {
            new HubDecorDef
            {
                Id = HubDecorId.WallCarpet,
                TitleRu = "Ковёр «На созвоне»",
                TitleEn = "On a Call: Wall Rug",
                TitleZh = "通话中挂毯",
                BonusRu = "Техдолг от столов растёт на 5% медленнее. С кактусом — на 10%.",
                BonusEn = "Desk debt grows 5% slower. With the cactus: 10% slower.",
                BonusZh = "工位技术债增长减慢5%。搭配仙人掌共减慢10%。",
                Price = 180,
                TechDebtReduction = 0.05f
            },
            new HubDecorDef
            {
                Id = HubDecorId.CoffeeBar,
                TitleRu = "Кофе-бар «С собой»",
                TitleEn = "Coffee to Go",
                TitleZh = "外带咖啡吧",
                BonusRu = "Запас до 4 чашек. По чашке в подарок при покупке и в начале смены.",
                BonusEn = "Carry 4 cups. One extra now and at the start of each shift.",
                BonusZh = "最多携带4杯。购买时和每个班次开始时各加1杯。",
                Price = 260,
                ExtraCoffeeCharges = 1
            },
            new HubDecorDef
            {
                Id = HubDecorId.GoldenBugAquarium,
                TitleRu = "Аквариум с золотым багом",
                TitleEn = "Golden Bug Aquarium",
                TitleZh = "金色程序虫水族箱",
                BonusRu = "Вместо обычного кодера с шансом 5% придёт редкий или лучше. На сияние не влияет.",
                BonusEn = "5% chance to replace a Common hire with Rare or better. Shiny odds stay the same.",
                BonusZh = "普通程序员有5%概率换成稀有或更高等级。不影响闪耀概率。",
                Price = 320,
                RareLuckBonus = 0.05f
            },
            new HubDecorDef
            {
                Id = HubDecorId.EntropicNeonSign,
                TitleRu = "Неон «Энтропик 777»",
                TitleEn = "Entropic 777 Neon",
                TitleZh = "熵能 777 霓虹灯",
                BonusRu = "Первый дубль за смену автомат перекрутит сам. Бесплатно. Может снова выпасть дубль.",
                BonusEn = "The first duplicate each shift gets a free automatic retry. It can still be a duplicate.",
                BonusZh = "每班次首次重复时自动免费重转一次。仍有可能重复。",
                Price = 400,
                FreeSlotRerolls = 1
            },
            new HubDecorDef
            {
                Id = HubDecorId.MonitorCactus,
                TitleRu = "Кактус «Не трогай, работает»",
                TitleEn = "Do Not Touch: Cactus",
                TitleZh = "运行中，请勿碰触仙人掌",
                BonusRu = "Техдолг от столов растёт на 5% медленнее. С ковром — на 10%.",
                BonusEn = "Desk debt grows 5% slower. With the wall rug: 10% slower.",
                BonusZh = "工位技术债增长减慢5%。搭配挂毯共减慢10%。",
                Price = 150,
                TechDebtReduction = 0.05f
            }
        };

        public int CurrentCycleId { get; private set; }
        public int OwnedMask { get; private set; }
        public int LockedCycleBonusMask { get; private set; }
        public bool IsCycleLocked { get; private set; }

        public float TechDebtReduction
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < Catalog.Length; i++)
                {
                    if (IsActiveForCurrentCycle(Catalog[i].Id))
                        sum += Catalog[i].TechDebtReduction;
                }
                return Mathf.Clamp(sum, 0f, 0.25f);
            }
        }

        public float TechDebtMultiplier => 1f - TechDebtReduction;

        public float RareCoderLuckBonus
        {
            get
            {
                float sum = 0f;
                for (int i = 0; i < Catalog.Length; i++)
                {
                    if (IsActiveForCurrentCycle(Catalog[i].Id))
                        sum += Catalog[i].RareLuckBonus;
                }
                return Mathf.Clamp(sum, 0f, 0.20f);
            }
        }

        public int TotalFreeSlotRerollsPerCycle
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < Catalog.Length; i++)
                {
                    if (IsActiveForCurrentCycle(Catalog[i].Id))
                        sum += Catalog[i].FreeSlotRerolls;
                }
                return sum;
            }
        }

        public int FreeSlotRerollsRemaining => Mathf.Max(0, TotalFreeSlotRerollsPerCycle - _rerollsUsedInCycle);

        public event Action<HubDecorId> OnDecorPurchased;

        private int _rerollsUsedInCycle;
        private GameStateManager _coffeeBonusOwner;
        private (int owned, int locked, int cycle, int used) _profile;
        private bool _newCycle, _purchasing, _profileDirty;
        internal static readonly bool InstantDecor =
            Array.IndexOf(Environment.GetCommandLineArgs(), "-storyInstantDecor") >= 0;
        internal bool NeedsSave(HubDecorId id) => IsOwned(id) && (_profile.owned & (1 << (int)id)) == 0;
        private GameObject _hubPropsRoot;
        private Transform _goldenBugPivot;
        private static readonly Color RerollPink = new Color(1f, 0.24f, 0.76f);
        private Material _rerollGlass;
        private Light _neonLight;
        private readonly List<Material> _ownedMaterials = new List<Material>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var host = new GameObject("HubDecorProgression_Soul");
            DontDestroyOnLoad(host);
            host.AddComponent<HubDecorProgression>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            LoadPersistentState();
        }

        private void OnEnable()
        {
            if (Instance == this) SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            ClearHubProps();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Additive) return;
            ClearHubProps();
        }

        public bool IsOwned(HubDecorId id) => (OwnedMask & (1 << (int)id)) != 0;

        public bool IsActiveForCurrentCycle(HubDecorId id)
        {
            int bit = 1 << (int)id;
            return (LockedCycleBonusMask & bit) != 0;
        }

        // A guest can bring a coffee bar, but can't start a new personal prize
        // cycle. Starting an unsaved run must not reset Continue's neon either.
        public void BeginNewCycle()
        {
            RestoreProfile();
            if (GameSaveSystem.PersonalSlotProtected) return;
            CurrentCycleId = CurrentCycleId == int.MaxValue ? 1 : CurrentCycleId + 1;
            LockedCycleBonusMask = OwnedMask;
            _rerollsUsedInCycle = 0;
            IsCycleLocked = true;
            _newCycle = true;
            RefreshRerollLight();
        }

        // Called only after the shift and its debited wallet reached the disk.
        internal void ConfirmInventory(int capturedMask)
        {
            if (GameSaveSystem.PersonalSlotProtected || capturedMask != OwnedMask) return;
            if (!_profileDirty && !_newCycle && _profile.owned == OwnedMask) return;
            SavePersistentState();
        }

        public bool TryPurchaseDecor(HubDecorId id)
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !gsm.HasStartedShift || GameSaveSystem.IsLoadPending ||
                GameSaveSystem.PersonalSlotProtected || _purchasing) return false;

            int idx = (int)id;
            if (idx < 0 || idx >= Catalog.Length || IsOwned(id)) return false;
            HubDecorDef def = Catalog[idx];
            if (gsm.Cash < def.Price)
            {
                if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.65f, 0.72f);
                gsm.RequestBanner(LocalizationDB.FormatT(
                    "Не хватает кэша: нужно ${0}",
                    "Not enough cash: need ${0}", def.Price), 2.2f);
                return false;
            }

            // TrySpendCash notifies the shop synchronously. Its observers must
            // already see the paid item, all its cups and the final balance.
            _purchasing = true;
            try
            {
                if (!gsm.TrySpendCash(def.Price, () =>
                {
                    int bit = 1 << idx;
                    OwnedMask |= bit;
                    LockedCycleBonusMask |= bit;
                    IsCycleLocked = true;
                    if (id == HubDecorId.CoffeeBar) ApplyCoffeeBar(gsm, pour: true);
                    if (InstantDecor) ConfirmInventory(OwnedMask);
                })) return false;
                RebuildHubPropsIfReceptionPresent();
            }
            finally { _purchasing = false; }

            if (AudioListener.volume > 0f) StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.85f, 1.1f);
            gsm.RequestBanner(LocalizationDB.FormatT(
                "Декор хаба установлен: {0} ({1})",
                "Hub decor installed: {0} ({1})", def.Title, def.Bonus), 3.4f);

            OnDecorPurchased?.Invoke(id);
            return true;
        }

        public bool TryConsumeFreeSlotReroll()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null || !gsm.HasStartedShift || GameSaveSystem.PersonalSlotProtected ||
                GameSaveSystem.IsLoadPending || FreeSlotRerollsRemaining <= 0) return false;
            _rerollsUsedInCycle++;
            RefreshRerollLight();
            // The sign may already be permanent while another item is still
            // awaiting its first checkpoint. Don't write that purchase here.
            if (!_newCycle && !NeedsSave(HubDecorId.EntropicNeonSign))
                WriteProfile(_profile.owned, LockedCycleBonusMask & _profile.owned);
            GameStateManager.Instance?.RequestBanner(LocalizationDB.T(
                "Неон поймал дубль. Крутим ещё раз!",
                "Neon caught a duplicate. One more spin!",
                "霓虹灯发现重复，免费再转一次！"), 2.8f);
            return true;
        }

        private void Update()
        {
            var gsm = GameStateManager.Instance;
            if (gsm == null) return;

            if (gsm.HasStartedShift && gsm.CurrentScreen == GameScreen.Playing && !GameSaveSystem.IsLoadPending)
            {
                EnsureHubPropsSpawned();
            }

            AnimateHubProps();
        }

        // A lift or Continue carries the actual cups, not a new order. Restore
        // the bar before clamping the saved count, even if a report opens first.
        internal void RestoreForArrival(GameStateManager gsm, int savedMask)
        {
            RestoreProfile();
            int valid = GameSaveSystem.PersonalSlotProtected ? 0
                : Mathf.Max(0, savedMask) & ((1 << Catalog.Length) - 1);
            int owned = OwnedMask | valid;
            if (owned != OwnedMask || (owned != LockedCycleBonusMask && !GameSaveSystem.PersonalSlotProtected))
            {
                OwnedMask = LockedCycleBonusMask = owned;
                IsCycleLocked = owned != 0;
                SavePersistentState();
                RebuildHubPropsIfReceptionPresent();
            }
            ApplyCoffeeBar(gsm, pour: false);
        }

        internal void ApplyCoffeeBar(GameStateManager gsm, bool pour)
        {
            if (gsm == null || !IsOwned(HubDecorId.CoffeeBar)) return;
            gsm.MaxCoffeeCharges = Mathf.Max(gsm.MaxCoffeeCharges, 4);
            if (pour && _coffeeBonusOwner != gsm && gsm.CoffeeCharges < gsm.MaxCoffeeCharges)
                gsm.CoffeeCharges++;
            _coffeeBonusOwner = gsm;
        }

        private void EnsureHubPropsSpawned()
        {
            if (_hubPropsRoot != null || OwnedMask == 0) return;
            RebuildHubPropsIfReceptionPresent();
        }

        private void RebuildHubPropsIfReceptionPresent()
        {
            ClearHubProps();
            if (!isActiveAndEnabled || OwnedMask == 0) return;

            var veronika = VeronikaBoothController.Instance;
            if (veronika == null) return;

            _hubPropsRoot = new GameObject("HubDecorProps_Soul");
            Vector3 hubOrigin = veronika.transform.position;
            Quaternion hubRot = veronika.transform.rotation;
            _hubPropsRoot.transform.SetPositionAndRotation(hubOrigin, hubRot);

            if (IsOwned(HubDecorId.WallCarpet)) BuildWallCarpet(_hubPropsRoot.transform);
            if (IsOwned(HubDecorId.CoffeeBar)) BuildCoffeeBar(_hubPropsRoot.transform);
            if (IsOwned(HubDecorId.GoldenBugAquarium)) BuildGoldenBugAquarium(_hubPropsRoot.transform);
            if (IsOwned(HubDecorId.EntropicNeonSign)) BuildEntropicNeonSign(_hubPropsRoot.transform);
            if (IsOwned(HubDecorId.MonitorCactus)) BuildMonitorCactus(_hubPropsRoot.transform);
        }

        private void ClearHubProps()
        {
            if (_hubPropsRoot != null)
            {
                _hubPropsRoot.SetActive(false);
                Destroy(_hubPropsRoot);
                _hubPropsRoot = null;
            }
            _goldenBugPivot = null;
            _rerollGlass = null;
            _neonLight = null;
            foreach (Material material in _ownedMaterials)
                Destroy(material);
            _ownedMaterials.Clear();
        }

        private void AnimateHubProps()
        {
            if (_goldenBugPivot != null)
            {
                // Swim a shallow figure eight, facing the tangent rather than spinning on the spot.
                float phase = Time.time * 0.85f;
                _goldenBugPivot.localPosition = new Vector3(
                    0.24f * Mathf.Sin(phase), 0.24f + 0.035f * Mathf.Sin(phase + 0.4f), 0.055f * Mathf.Sin(2f * phase));
                var heading = new Vector3(
                    0.24f * Mathf.Cos(phase), 0.035f * Mathf.Cos(phase + 0.4f), 0.11f * Mathf.Cos(2f * phase));
                _goldenBugPivot.localRotation = Quaternion.LookRotation(heading, Vector3.up);
            }
        }

        private void RefreshRerollLight()
        {
            bool ready = FreeSlotRerollsRemaining > 0;
            if (_neonLight != null) _neonLight.enabled = ready;
            if (_rerollGlass == null) return;
            _rerollGlass.color = ready ? RerollPink : new Color(0.20f, 0.10f, 0.16f);
            if (_rerollGlass.HasProperty("_EmissionColor"))
                _rerollGlass.SetColor("_EmissionColor", ready ? RerollPink * 2.5f : Color.black);
        }

        private void BuildWallCarpet(Transform parent)
        {
            var root = new GameObject("Decor_WallCarpet");
            root.transform.SetParent(parent, false);
            // Hang the runner on the walnut pilaster below its sconce, facing the lobby.
            root.transform.localPosition = new Vector3(-1.95f, 1.64f, -1.24f);

            Material burgundy = CreateUrpLitMaterial(new Color(0.54f, 0.11f, 0.14f), 0.05f, 0.2f);
            Material gold = CreateUrpLitMaterial(new Color(0.84f, 0.65f, 0.24f), 0.1f, 0.25f);
            Material navy = CreateUrpLitMaterial(new Color(0.11f, 0.16f, 0.30f), 0.05f, 0.2f);

            CreatePart("CarpetBase", PrimitiveType.Cube, root.transform, Vector3.zero, new Vector3(0.76f, 1.12f, 0.04f), Quaternion.identity, burgundy);
            CreatePart("HangingRod", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.55f, 0f), new Vector3(0.035f, 0.42f, 0.035f), Quaternion.Euler(0f, 0f, 90f), gold);
            CreatePart("CarpetBorder", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.018f), new Vector3(0.66f, 1.00f, 0.02f), Quaternion.identity, gold);
            CreatePart("CarpetInner", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.026f), new Vector3(0.62f, 0.96f, 0.02f), Quaternion.identity, navy);
            Quaternion diamond = Quaternion.Euler(0f, 0f, 45f);
            CreatePart("CarpetMedallion", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.033f), new Vector3(0.39f, 0.39f, 0.02f), diamond, gold);
            CreatePart("CarpetInlay", PrimitiveType.Cube, root.transform, new Vector3(0f, 0f, 0.04f), new Vector3(0.33f, 0.33f, 0.02f), diamond, burgundy);
        }

        private void BuildCoffeeBar(Transform parent)
        {
            var root = new GameObject("Decor_CoffeeBar");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(2.75f, 0f, -1.25f);

            Material wood = CreateUrpLitMaterial(new Color(0.36f, 0.22f, 0.13f), 0.05f, 0.4f);
            Material chrome = CreateUrpLitMaterial(new Color(0.78f, 0.80f, 0.84f), 0.85f, 0.82f);
            Material espresso = CreateUrpLitMaterial(new Color(0.12f, 0.08f, 0.07f), 0.2f, 0.6f);

            CreatePart("Counter", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.45f, 0f), new Vector3(1.1f, 0.9f, 0.65f), Quaternion.identity, wood);
            CreatePart("Worktop", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.925f, 0f), new Vector3(1.14f, 0.05f, 0.69f), Quaternion.identity, espresso);
            CreatePart("MachineBody", PrimitiveType.Cube, root.transform, new Vector3(-0.14f, 1.16f, -0.07f), new Vector3(0.43f, 0.42f, 0.19f), Quaternion.identity, chrome);
            CreatePart("DripTray", PrimitiveType.Cube, root.transform, new Vector3(-0.14f, 0.97f, 0.05f), new Vector3(0.43f, 0.04f, 0.42f), Quaternion.identity, chrome);
            CreatePart("BrewHead", PrimitiveType.Cube, root.transform, new Vector3(-0.14f, 1.31f, 0.06f), new Vector3(0.45f, 0.12f, 0.40f), Quaternion.identity, espresso);
            CreatePart("GroupHead", PrimitiveType.Cylinder, root.transform, new Vector3(-0.14f, 1.23f, 0.15f), new Vector3(0.11f, 0.026f, 0.11f), Quaternion.identity, chrome);
            var cup = RuntimeModelLoader.TryInstantiateModel("Floor1_AAA", "porcelain_cup", root.transform);
            if (cup != null) cup.transform.localPosition = new Vector3(-0.14f, 0.99f, 0.15f);
        }

        private void BuildGoldenBugAquarium(Transform parent)
        {
            var root = new GameObject("Decor_GoldenBugAquarium");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(-2.45f, 0.95f, -0.45f);

            Material stand = CreateUrpLitMaterial(new Color(0.16f, 0.17f, 0.20f), 0.4f, 0.5f);
            Material goldBug = CreateUrpLitMaterial(new Color(0.96f, 0.67f, 0.18f), 0.65f, 0.78f, new Color(0.32f, 0.16f, 0.025f));
            Material enamel = CreateUrpLitMaterial(new Color(0.07f, 0.19f, 0.19f), 0.28f, 0.50f);

            CreatePart("AquariumStand", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.48f, 0f), new Vector3(0.92f, 0.94f, 0.46f), Quaternion.identity, stand);
            CreatePart("TankSill", PrimitiveType.Cube, root.transform, Vector3.zero, new Vector3(0.94f, 0.04f, 0.48f), Quaternion.identity, enamel);
            CreatePart("TankLiner", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.24f, -0.20f), new Vector3(0.86f, 0.46f, 0.02f), Quaternion.identity, enamel);
            if (RuntimeModelLoader.UrpParticleShader != null)
            {
                Material water = RuntimeModelLoader.CreateAdditiveHdrMaterial(new Color(0.09f, 0.35f, 0.40f, 0.22f));
                _ownedMaterials.Add(water);
                CreatePart("TankWater", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.22f, 0f), new Vector3(0.84f, 0.46f, 0.38f), Quaternion.identity, water);
            }
            CreatePart("TankHood", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.47f, 0f), new Vector3(0.88f, 0.04f, 0.42f), Quaternion.identity, stand);

            var bugPivot = new GameObject("GoldenBugPivot");
            bugPivot.transform.SetParent(root.transform, false);
            bugPivot.transform.localPosition = new Vector3(0f, 0.24f, 0f);
            _goldenBugPivot = bugPivot.transform;

            CreatePart("GoldenBugBody", PrimitiveType.Sphere, _goldenBugPivot, Vector3.zero, new Vector3(0.108f, 0.064f, 0.15f), Quaternion.identity, stand);
            CreatePart("GoldenBugHead", PrimitiveType.Sphere, _goldenBugPivot, new Vector3(0f, 0f, 0.078f), new Vector3(0.074f, 0.055f, 0.066f), Quaternion.identity, goldBug);
            for (int side = -1; side <= 1; side += 2)
            {
                CreatePart("WingCase", PrimitiveType.Sphere, _goldenBugPivot, new Vector3(side * 0.029f, 0.014f, -0.01f), new Vector3(0.054f, 0.058f, 0.145f), Quaternion.identity, goldBug);
                CreatePart("Feeler", PrimitiveType.Capsule, _goldenBugPivot, new Vector3(side * 0.034f, 0.012f, 0.112f), new Vector3(0.009f, 0.026f, 0.009f), Quaternion.Euler(67f, side * 30f, 0f), goldBug);
            }
        }

        private void BuildEntropicNeonSign(Transform parent)
        {
            var root = new GameObject("Decor_EntropicNeonSign");
            root.transform.SetParent(parent, false);
            // Mount on the walnut niche above the existing HR department plate.
            root.transform.localPosition = new Vector3(0f, 3.85f, -1.285f);

            Material backing = CreateUrpLitMaterial(new Color(0.08f, 0.09f, 0.12f), 0.5f, 0.6f);
            Material neonCyan = CreateUrpLitMaterial(new Color(0.15f, 0.95f, 1f), 0f, 0.9f, new Color(0.15f, 0.95f, 1f) * 2.5f);
            _rerollGlass = CreateUrpLitMaterial(RerollPink, 0f, 0.9f, RerollPink * 2.5f);

            CreatePart("SignBacking", PrimitiveType.Cube, root.transform, Vector3.zero, new Vector3(2.4f, 0.58f, 0.08f), Quaternion.identity, backing);
            CreatePart("NeonTubeTop", PrimitiveType.Cube, root.transform, new Vector3(0f, 0.24f, 0.06f), new Vector3(2.26f, 0.045f, 0.045f), Quaternion.identity, neonCyan);
            CreatePart("NeonTubeBottom", PrimitiveType.Cube, root.transform, new Vector3(0f, -0.24f, 0.06f), new Vector3(2.26f, 0.045f, 0.045f), Quaternion.identity, _rerollGlass);

            var textGo = new GameObject("NeonText");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, 0.08f);
            textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = "ENTROPIC 777";
            tm.characterSize = 0.065f;
            tm.fontSize = 48;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.25f, 0.96f, 1f);

            var lightGo = new GameObject("NeonLight");
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, -0.1f, 0.35f);
            _neonLight = lightGo.AddComponent<Light>();
            _neonLight.type = LightType.Point;
            _neonLight.range = 1.8f;
            _neonLight.intensity = 0.65f;
            _neonLight.color = RerollPink;
            _neonLight.shadows = LightShadows.None;
            RefreshRerollLight();
        }

        private void BuildMonitorCactus(Transform parent)
        {
            var root = new GameObject("Decor_MonitorCactus");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(1.10f, 0.942f, 0.12f);

            Material potMat = CreateUrpLitMaterial(new Color(0.68f, 0.32f, 0.18f), 0.05f, 0.3f);
            Material cactusMat = CreateUrpLitMaterial(new Color(0.18f, 0.56f, 0.24f), 0.05f, 0.35f);
            Material flowerMat = CreateUrpLitMaterial(new Color(1f, 0.38f, 0.62f), 0.05f, 0.5f, new Color(1f, 0.32f, 0.52f) * 0.6f);

            CreatePart("Pot", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(0.16f, 0.08f, 0.16f), Quaternion.identity, potMat);
            CreatePart("ClayLip", PrimitiveType.Cylinder, root.transform, new Vector3(0f, 0.147f, 0f), new Vector3(0.19f, 0.016f, 0.19f), Quaternion.identity, potMat);
            CreatePart("CactusTrunk", PrimitiveType.Capsule, root.transform, new Vector3(0f, 0.24f, 0f), new Vector3(0.10f, 0.14f, 0.10f), Quaternion.identity, cactusMat);
            CreatePart("CactusElbow", PrimitiveType.Capsule, root.transform, new Vector3(-0.057f, 0.22f, 0f), new Vector3(0.052f, 0.05f, 0.052f), Quaternion.Euler(0f, 0f, 68f), cactusMat);
            CreatePart("CactusArmL", PrimitiveType.Capsule, root.transform, new Vector3(-0.086f, 0.256f, 0f), new Vector3(0.052f, 0.056f, 0.052f), Quaternion.Euler(0f, 0f, 8f), cactusMat);
            CreatePart("CactusFlower", PrimitiveType.Sphere, root.transform, new Vector3(0f, 0.39f, 0f), new Vector3(0.05f, 0.04f, 0.05f), Quaternion.identity, flowerMat);
        }

        private void LoadPersistentState()
        {
            _newCycle = false;
            CurrentCycleId = Mathf.Max(1, PlayerPrefs.GetInt(PrefCycleId, 1));
            OwnedMask = Mathf.Max(0, PlayerPrefs.GetInt(PrefOwnedMask, 0)) & ((1 << Catalog.Length) - 1);
            LockedCycleBonusMask = Mathf.Max(0, PlayerPrefs.GetInt(PrefLockedMask, OwnedMask)) & OwnedMask;
            _rerollsUsedInCycle = Mathf.Clamp(PlayerPrefs.GetInt(PrefRerollsUsed, 0), 0, TotalFreeSlotRerollsPerCycle);

            int storedSig = PlayerPrefs.GetInt(PrefIntegritySig, 0);
            int expectedSig = ComputeIntegritySignature(CurrentCycleId, OwnedMask, LockedCycleBonusMask, _rerollsUsedInCycle);
            if (storedSig != 0 && storedSig != expectedSig)
            {
                // Anti-tamper fallback: keep owned items, lock rerolls as spent for this cycle.
                LockedCycleBonusMask = OwnedMask;
                _rerollsUsedInCycle = TotalFreeSlotRerollsPerCycle;
                if (!GameSaveSystem.PersonalSlotProtected) SavePersistentState();
            }
            _profile = (OwnedMask, LockedCycleBonusMask, CurrentCycleId, _rerollsUsedInCycle);
            IsCycleLocked = LockedCycleBonusMask != 0 || _rerollsUsedInCycle > 0;
        }

        private void RestoreProfile()
        {
            // Discard the unsaved run, never the older shift's spent charge.
            OwnedMask = _profile.owned;
            LockedCycleBonusMask = _profile.locked;
            CurrentCycleId = _profile.cycle;
            _rerollsUsedInCycle = _profile.used;
            IsCycleLocked = LockedCycleBonusMask != 0 || _rerollsUsedInCycle > 0;
            _newCycle = false;
        }

        private void SavePersistentState()
        {
            WriteProfile(OwnedMask, LockedCycleBonusMask);
            _newCycle = false;
        }

        private void WriteProfile(int owned, int locked)
        {
            _profile = (owned, locked, CurrentCycleId, _rerollsUsedInCycle);
            try
            {
                int sig = ComputeIntegritySignature(CurrentCycleId, owned, locked, _rerollsUsedInCycle);
                PlayerPrefs.SetInt(PrefCycleId, CurrentCycleId);
                PlayerPrefs.SetInt(PrefOwnedMask, owned);
                PlayerPrefs.SetInt(PrefLockedMask, locked);
                PlayerPrefs.SetInt(PrefRerollsUsed, _rerollsUsedInCycle);
                PlayerPrefs.SetInt(PrefIntegritySig, sig);
                PlayerPrefs.Save();
                _profileDirty = false;
            }
            catch (Exception ex)
            {
                // A failed preference write must not interrupt a paid draw or an
                // already written checkpoint. Retry on the next personal save.
                _profileDirty = true;
                Debug.LogWarning($"[HubDecor] Profile mirror: {ex.Message}");
            }
        }

        private static int ComputeIntegritySignature(int cycleId, int owned, int locked, int rerollsUsed)
        {
            unchecked
            {
                int h = 17;
                h = h * 31 + cycleId * 7919;
                h = h * 31 + owned * 3571;
                h = h * 31 + locked * 104729;
                h = h * 31 + rerollsUsed * 5381;
                return h == 0 ? 1 : h;
            }
        }

        private GameObject CreatePart(string partName, PrimitiveType type, Transform parent, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rend = go.GetComponent<Renderer>();
            if (rend != null && mat != null) rend.sharedMaterial = mat;
            return go;
        }

        private Material CreateUrpLitMaterial(Color baseColor, float metallic, float smoothness, Color? emission = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) return null;

            var mat = new Material(shader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            _ownedMaterials.Add(mat);
            return mat;
        }
    }
}
