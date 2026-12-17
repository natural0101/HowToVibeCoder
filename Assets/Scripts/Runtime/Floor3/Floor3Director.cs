using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Narrative;
using HowToVibeCoder.Player;
using HowToVibeCoder.Progression;
using UnityEngine;

namespace HowToVibeCoder.Floor3
{
    public sealed class Floor3Director : MonoBehaviour, ICampaignHudSource, ICampaignProgress
    {
        public static Floor3Director Instance { get; private set; }
        public Transform EntryAnchor;
        public MinerLeviathanBoss Boss;
        public HowToVibeCoder.Floor2.DepartmentArenaLock Arena;
        public bool Briefed, FeedOnline, PowerOnline, Finished;
        public int CoolingMask, FuseMask, FrogsDelivered, Verdict;
        public float Elapsed;
        public event Action OnCompleted;
        // Existing field names remain readable by pre-depth campaign saves.
        private static readonly int[] CoolingOrder = { 1, 2, 0 };
        // A mask alone cannot distinguish the same valve order after a pressure reset.
        internal long CircuitRevision { get; private set; }

        // Scene-only. Neither an in-memory ride nor an old cash-only packet
        // proves this farm has received the host's tasks and settlement.
        private bool? _teamCleared;
        internal bool HasTeamTasks => _teamCleared.HasValue;

        [Serializable]
        public struct TeamTasks
        {
            public bool present, briefed, power, feed, cleared;
            public int fuses, cooling, settlement;
            public long revision;
            public float elapsed;

            internal bool Valid => revision >= 0 && float.IsFinite(elapsed) && elapsed >= 0 &&
                (uint)fuses <= 7 && (cooling is 0 or 2 or 6 or 7) && (!power || fuses == 7) &&
                (cooling == 0 || power) && (!feed || cooling == 7) && (!cleared || feed) &&
                (uint)settlement <= 2 && (settlement == 0 || cleared);
        }

        internal TeamTasks CaptureTeamTasks() => new TeamTasks
        {
            present = true, briefed = Briefed, power = PowerOnline, feed = FeedOnline,
            cleared = Boss && Boss.Defeated, settlement = Verdict,
            fuses = FuseMask, cooling = CoolingMask, revision = CircuitRevision, elapsed = Elapsed
        };

        internal void ApplyTeamTasks(TeamTasks tasks)
        {
            // The host's farm supersedes a finished personal shift. An
            // ongoing local encounter can continue while the feed is up.
            _teamCleared = tasks.cleared;
            // An inherited room has a one-press panel. Never include the
            // guest's personal dial positions in the new host's travel data.
            LegacyPanel = true;
            Finished = false;
            bool updateFuses = FuseMask != tasks.fuses || PowerOnline != tasks.power;
            bool reset = tasks.cooling == 0 && tasks.revision > CircuitRevision;
            // A live sync after cooling, not a late join into an already running farm.
            bool confirmed = PlantOnline && !FeedOnline && tasks.feed && !tasks.cleared;
            bool changed = updateFuses || CoolingMask != tasks.cooling || FeedOnline != tasks.feed;
            bool settled = Verdict != tasks.settlement;
            bool cleared = tasks.cleared && Boss && !Boss.Defeated;
            bool reopen = !tasks.cleared && Boss && (Boss.Defeated || (!tasks.feed && Boss.Active));
            Verdict = tasks.settlement;
            if (reopen) ReopenFarm();
            else if (cleared)
            {
                Boss.RestoreState(new MinerLeviathanBoss.Snapshot
                {
                    Defeated = true, Position = Boss.transform.position, Rotation = Boss.transform.rotation
                });
                if (Arena) Arena.RestoreAfterLoad();
                StudioAudioSystem.Instance?.PlayMusic(MusicTrack.Office90s);
            }
            Briefed = tasks.briefed;
            PowerOnline = tasks.power;
            FeedOnline = tasks.feed;
            FuseMask = tasks.fuses;
            CoolingMask = tasks.cooling;
            CircuitRevision = tasks.revision;
            Elapsed = tasks.elapsed;
            if (updateFuses) RefreshStations();
            var game = GameStateManager.Instance;
            if (!game || game.CurrentScreen != GameScreen.Playing) return;
            if (cleared || (settled && tasks.cleared)) game.RequestBanner(HostSettlementHint, 4f);
            else if (reset) ShowPressureReset();
            else if (changed || reopen)
            {
                game.RequestBanner(ObjectiveText, 3f);
                if (confirmed) FactoryShare.QuoteConfirmed(game);
            }
        }

        private void ReopenFarm()
        {
            if (Boss) Boss.RestoreState(null);
            if (Arena) Arena.RestoreAfterLoad();
        }

        public int NextCoolingValve => CoolingOrder[Mathf.Clamp(Count(CoolingMask), 0, 2)];
        public int FloorIndex => 3;
        public bool FloorFinished => Finished;
        public Vector3 RespawnPosition => EntryAnchor ? EntryAnchor.position + Vector3.up * .05f : new Vector3(0, .05f, 20);
        internal bool PlantOnline => PowerOnline && (CoolingMask & 7) == 7;
        public bool ReadyForBoss => FeedOnline && PlantOnline;
        internal static string ValveMark(int index) => index switch { 0 => "I", 1 => "II", 2 => "III", _ => "?" };
        public float TokenRate => MarketRateAt(Elapsed);
        private const float MarketSpeed = .13f;
        private static float MarketRateAt(float time) => 1f + Mathf.Sin(time * MarketSpeed) * .32f;
        private const float VentHeat = 75f;
        internal bool ThermalThrottle => BossActive && Boss.Heat >= VentHeat && !Boss.CoreExposed;
        public string ObjectiveText => Finished ? LocalizationDB.T("Этаж 3 закрыт. Вызови лифт [E].", "Floor 3 cleared. Call the lift [E].", "第 3 层已完成。呼叫电梯 [E]。")
            : Boss && Boss.Defeated && GameSaveSystem.HostOwnsCheckpoint ? HostSettlementHint
            : Boss && Boss.Defeated ? (Verdict == 0 ? SettlementObjective : LocalizationDB.T("Акт подписан. Вызови лифт [E].", "Report signed. Call the lift [E].", "已签署结算单。呼叫电梯 [E]。"))
            : BossActive ? BossHint
            : ReadyForBoss ? LocalizationDB.T("Войди в стеклянный зал «Ферма». Запусти ферму на центральном пульте.", "Enter the glass hall marked FARM. Start the farm at the central console.", "进入标有“矿场”的玻璃大厅，在中央控制台启动矿场。")
            : !PlantOnline ? ProgressObjective()
            : LocalizationDB.T("Иди по золотой линии к пульту «Котировки» и подтверди курс [E].", "Follow the gold line to the QUOTES desk. Confirm the feed [E].", "沿金线前往行情终端，确认行情 [E]。");
        internal string HostSettlementHint => GameSaveSystem.DetachedGuest ? GameSaveSystem.DisconnectedHint : Verdict == 0
            ? LocalizationDB.T("Расчёт выбирает ведущий. Встречайтесь у северного лифта.",
                "The host chooses the payout. Meet at the north lift.", "由房主选择结算方式。请在北侧电梯集合。")
            : Verdict == 1
                ? LocalizationDB.T("Фиксированная выплата получена. Лифт вызывает ведущий.",
                    "Fixed payout received. The host calls the lift.", "已收到固定结算款，由房主呼叫电梯。")
                : LocalizationDB.T("Расчёт по курсу получен. Лифт вызывает ведущий.",
                    "Market payout received. The host calls the lift.", "已收到市价结算款，由房主呼叫电梯。");

        private string SettlementObjective => GameSaveSystem.HostOwnsCheckpoint ? HostSettlementHint : LocalizationDB.T(
            "Подпиши акт на одной из двух стоек у северного лифта. Выбери фиксированную выплату или расчёт по курсу.",
            "Sign at either desk by the north lift. Choose a fixed payout or the market rate.",
            "在北侧电梯旁的两张柜台中选择一张签署报告。可选择固定金额或按市价结算。");
        private static int Count(int mask) => (mask & 1) + ((mask >> 1) & 1) + ((mask >> 2) & 1);
        public bool BossActive => Boss && Boss.Active;
        public string BossTitle => LocalizationDB.T("МАЙНЕР-ЛЕВИАФАН", "MINER LEVIATHAN");
        public float BossHp => Boss ? Boss.Health : 0;
        public float BossMaxHp => Boss ? Boss.MaxHealth : 1;
        public float BossShield => Boss && !Boss.CoreExposed ? Boss.Heat : 0;
        public float BossMaxShield => 100f;
        private (string language, bool cooling, int mask, string text) _progressObjective;
        private (string language, int value, string text) _bossPhase, _bossHint;

        private string ProgressObjective()
        {
            // The panel, quote terminal and unpowered valves can all be
            // reached before the exchange. Inspecting one is not a briefing.
            if (!Briefed && FuseMask == 0 && !PowerOnline)
                return LocalizationDB.T("По золотой линии на биржу.\nПоговори с Кристиной [E].",
                    "Gold line to the exchange.\nTalk to Kristina [E].", "沿金线前往交易区。\n与克里斯蒂娜交谈 [E]。");
            if (!PowerOnline && FuseMask == 7 && BatchNotes.Local(this))
            {
                if (_panelObjective.language != LocalizationDB.CurrentLanguage || _panelObjective.seated != Batch.Seated)
                    _panelObjective = (LocalizationDB.CurrentLanguage, Batch.Seated, BatchNotes.Destination(Batch));
                return _panelObjective.text;
            }
            string language = LocalizationDB.CurrentLanguage;
            int mask = PowerOnline ? CoolingMask : FuseMask;
            if (_progressObjective.language != language || _progressObjective.cooling != PowerOnline || _progressObjective.mask != mask)
            {
                string text = PowerOnline ? NextCoolingValve switch
                {
                    1 => LocalizationDB.T("Охлаждение 0/3. Войди в зал «Ферма». Клапан II слева от шахты [E].", "Cooling 0/3. Enter the FARM hall. Open valve II left of the shaft [E].", "冷却 0/3。进入矿场，打开竖井左侧的阀门 II [E]。"),
                    2 => LocalizationDB.T("Охлаждение 1/3. Клапан III за шахтой у северного лифта [E].", "Cooling 1/3. Valve III is past the shaft by the north lift [E].", "冷却 1/3。竖井后方靠近北侧电梯处，打开阀门 III [E]。"),
                    _ => LocalizationDB.T("Охлаждение 2/3. Клапан I со стороны биржи, у края шахты [E].", "Cooling 2/3. Valve I is on the exchange side of the shaft [E].", "冷却 2/3。竖井靠近交易区一侧，打开阀门 I [E]。")
                } : Floor3Wayfinding.FuseObjective(mask, Count(mask));
                _progressObjective = (language, PowerOnline, mask, text);
            }
            return _progressObjective.text;
        }

        public string BossPhaseText
        {
            get
            {
                if (!Boss) return string.Empty;
                string language = LocalizationDB.CurrentLanguage;
                int phase = Boss.Phase;
                if (_bossPhase.language != language || _bossPhase.value != phase)
                    _bossPhase = (language, phase, LocalizationDB.FormatT("ФАЗА {0}", "PHASE {0}", phase));
                return _bossPhase.text;
            }
        }

        public string BossHint
        {
            get
            {
                if (!Boss) return string.Empty;
                string language = LocalizationDB.CurrentLanguage;
                // Hint shows one of two warnings, or heat formatted to a whole percent.
                int state = Boss.CoreExposed ? -2 : Boss.Heat >= VentHeat ? -1 : Mathf.FloorToInt(Boss.Heat + .5f);
                if (_bossHint.language != language || _bossHint.value != state)
                    _bossHint = (language, state, Boss.Hint);
                return _bossHint.text;
            }
        }
        private KristinaBriefingPose _kristina;
        private void Awake()
        {
            Instance = this;
            CampaignHud.Source = this;
            CampaignProgress.Active = this;
            Batch = new NightBatch(BitConverter.ToUInt16(Guid.NewGuid().ToByteArray(), 0) % 120);
        }
        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ReferenceEquals(CampaignHud.Source, this)) CampaignHud.Source = null;
            if (ReferenceEquals(CampaignProgress.Active, this)) CampaignProgress.Active = null;
            SetChartDisplayed(false);
            if (_quoteChart) Destroy(_quoteChart);
        }
        private void Start()
        {
            if (!EntryAnchor) EntryAnchor = GameObject.Find("F3_Entry")?.transform;
            if (!Boss) Boss = FindFirstObjectByType<MinerLeviathanBoss>();
            BindTradingFloor();
            Floor3TradingStaff.Install(this);
            _kristina = KristinaBriefingPose.Install(this);
            Floor3Wayfinding.Install(this);
            Floor3QuoteTape.Install(this);
            TradingFixtures.Install(this);
            RefreshCircuitSignals(snap: true);
            var gsm = GameStateManager.Instance;
            if (!gsm) return;
            gsm.CurrentFloor = 3; gsm.HasStartedShift = true;
            gsm.OwnedWeaponsMask |= (1 << (int)WeaponType.Belt) | (1 << (int)WeaponType.CaptureNet) | (1 << (int)WeaponType.SolderingIron);
            if (gsm.CurrentScreen == GameScreen.MainMenu) gsm.SetScreen(GameScreen.Playing);
        }
        private void Update()
        {
            if (Boss && Boss.ShaftHatch)
                Boss.ShaftHatch.SetUnlocked(ReadyForBoss && !Boss.Active && !Boss.Defeated);
            var gsm = GameStateManager.Instance;
            if (!gsm || gsm.CurrentScreen != GameScreen.Playing) return;
            if (!Finished) Elapsed += Time.deltaTime;
            if (Time.time - _lastSignalRefresh >= 1f / 15f) RefreshCircuitSignals();
            RefreshQuotePreview();
        }

        // The middle LCD and the rack fan rings are separate material slots in the authored CAD.
        // Keep the side screens, localized textures, copper pipework and collision meshes intact.
        private readonly List<(Renderer renderer, int slot, int circuit)> _fanRings = new();
        private readonly Color[] _circuitSignals = new Color[3];
        private readonly List<(Renderer renderer, int slot, MaterialPropertyBlock original)> _marketScreens = new();
        private MaterialPropertyBlock _telemetryBlock;
        private static readonly int BaseColorFactor = Shader.PropertyToID("baseColorFactor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int EmissiveFactor = Shader.PropertyToID("emissiveFactor");
        private static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        private static readonly int BaseColorTexture = Shader.PropertyToID("baseColorTexture");
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int EmissiveTexture = Shader.PropertyToID("emissiveTexture");
        private static readonly int EmissionMap = Shader.PropertyToID("_EmissionMap");
        private Texture2D _quoteChart;
        private const int ChartWidth = 128, ChartHeight = 64;
        private Color32[] _chartPixels;
        private bool _chartDisplayed;
        private float _lastSignalRefresh, _nextChartRefresh, _quotePreviewUntil;

        private void BindTradingFloor()
        {
            var props = GameObject.Find("Floor3_Props");
            if (!props || props.scene != gameObject.scene) return;
            _telemetryBlock = new MaterialPropertyBlock();
            var stations = props.GetComponentsInChildren<Floor3Station>(true);
            BindTradingProps(props.transform, stations);
            var fitout = props.transform.Find("DepartmentFunctionalFitout");
            if (fitout) BindTradingProps(fitout, stations);
            if (_marketScreens.Count > 0)
            {
                _quoteChart = new Texture2D(ChartWidth, ChartHeight, TextureFormat.RGBA32, false)
                { name = "Exchange feed: rolling minute", wrapMode = TextureWrapMode.Clamp };
                _chartPixels = new Color32[ChartWidth * ChartHeight];
            }
        }

        // Fuse cabinets occupy different aisles. Match their depth along the floor
        // so the trading, cage and service rows each go dark with their own fuse.
        private static int RackCircuit(float rackZ, Floor3Station[] stations)
        {
            float nearest = float.PositiveInfinity;
            int circuit = 0;
            foreach (var station in stations)
            {
                if (station.Kind != Floor3StationKind.GpuFuse || (uint)station.Index >= 3u) continue;
                float distance = Mathf.Abs(rackZ - station.transform.position.z);
                if (distance >= nearest) continue;
                nearest = distance;
                circuit = station.Index;
            }
            return circuit;
        }

        private void BindTradingProps(Transform parent, Floor3Station[] stations)
        {
            foreach (Transform prop in parent)
            {
                bool rack = prop.name == "f3_gpu_rack";
                if (!rack && !prop.name.StartsWith("f3_trading_terminal_", StringComparison.Ordinal)) continue;
                int circuit = rack ? RackCircuit(prop.position.z, stations) : -1;
                foreach (var renderer in prop.GetComponentsInChildren<MeshRenderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int slot = 0; slot < materials.Length; slot++)
                    {
                        var material = materials[slot];
                        if (!material) continue;
                        if (rack && material.name.StartsWith("GPU heat", StringComparison.Ordinal))
                            _fanRings.Add((renderer, slot, circuit));
                        else if (!rack && (material.name.StartsWith("LCD market_1.png", StringComparison.Ordinal)
                            || material.name.StartsWith("LCD market_4.png", StringComparison.Ordinal)))
                        {
                            var original = new MaterialPropertyBlock();
                            renderer.GetPropertyBlock(original, slot);
                            _marketScreens.Add((renderer, slot, original.isEmpty ? null : original));
                        }
                    }
                }
                // The submerged shaft racks are scenery. Only actual walk-up racks have cabinet colliders.
                if (rack && prop.GetComponent<BoxCollider>() && !prop.GetComponent<Floor3Station>())
                    prop.gameObject.AddComponent<Floor3Station>().Kind = Floor3StationKind.RackDiagnostics;
            }
        }

        internal Color CircuitSignal(int circuit) => _circuitSignals[circuit];

        private Color TargetCircuitSignal(int circuit)
        {
            int bit = 1 << circuit;
            float pulse = .5f + .5f * Mathf.Sin(Time.time * 3f);
            if (!PowerOnline)
                return (FuseMask & bit) != 0 ? new Color(.018f, .045f, .055f)
                    : new Color(.85f + .4f * pulse, .24f, .025f);
            if (ThermalThrottle) return new Color(1.45f + 1.1f * pulse, .055f, .025f);
            if ((CoolingMask & bit) != 0) return new Color(.07f, 1.1f, 1.35f);
            if (circuit == NextCoolingValve) return new Color(1.15f + pulse, .56f + .4f * pulse, .065f);
            return new Color(.28f, .115f, .025f);
        }

        private void RefreshCircuitSignals(bool snap = false)
        {
            float blend = 1f - Mathf.Exp(-8f * (Time.time - _lastSignalRefresh));
            _lastSignalRefresh = Time.time;
            int changed = 0;
            for (int circuit = 0; circuit < _circuitSignals.Length; circuit++)
            {
                Color previous = _circuitSignals[circuit];
                Color target = TargetCircuitSignal(circuit);
                Color signal = snap ? target : Color.Lerp(previous, target, blend);
                if (!snap && signal == previous) continue;
                _circuitSignals[circuit] = signal;
                changed |= 1 << circuit;
            }
            if (changed == 0) return;
            foreach (var (renderer, slot, circuit) in _fanRings)
                if (renderer && (changed & (1 << circuit)) != 0)
                    WriteCircuitSignal(_telemetryBlock, renderer, slot, _circuitSignals[circuit]);
        }

        internal static void WriteCircuitSignal(MaterialPropertyBlock block, Renderer renderer, int slot, Color signal)
        {
            renderer.GetPropertyBlock(block, slot);
            signal.a = 1f;
            Color lens = new Color(Mathf.Clamp01(signal.r), Mathf.Clamp01(signal.g), Mathf.Clamp01(signal.b));
            block.SetColor(BaseColorFactor, lens);
            block.SetColor(BaseColor, lens);
            block.SetColor(EmissiveFactor, signal);
            block.SetColor(EmissionColor, signal);
            renderer.SetPropertyBlock(block, slot);
        }

        private void RefreshQuotePreview()
        {
            if (!FeedOnline || Time.time >= _quotePreviewUntil)
            {
                SetChartDisplayed(false);
                return;
            }
            if (Time.time < _nextChartRefresh) return;
            _nextChartRefresh = Time.time + .2f;
            if (!_quoteChart) return;
            for (int i = 0; i < _marketScreens.Count; i++)
            {
                var screen = _marketScreens[i].renderer;
                if (!screen || !screen.isVisible) continue;
                DrawQuoteChart();
                SetChartDisplayed(true);
                return;
            }
        }

        internal void PreviewQuoteHistory()
        {
            _quotePreviewUntil = Time.time + 8f;
            _nextChartRefresh = 0f;
        }

        private void SetChartDisplayed(bool visible)
        {
            if (_chartDisplayed == visible) return;
            _chartDisplayed = visible;
            foreach (var (renderer, slot, original) in _marketScreens)
            {
                if (!renderer) continue;
                if (visible)
                {
                    renderer.GetPropertyBlock(_telemetryBlock, slot);
                    _telemetryBlock.SetTexture(BaseColorTexture, _quoteChart);
                    _telemetryBlock.SetTexture(BaseMap, _quoteChart);
                    _telemetryBlock.SetTexture(EmissiveTexture, _quoteChart);
                    _telemetryBlock.SetTexture(EmissionMap, _quoteChart);
                    renderer.SetPropertyBlock(_telemetryBlock, slot);
                }
                else renderer.SetPropertyBlock(original, slot);
            }
        }

        private void DrawQuoteChart()
        {
            Color32 glass = new Color32(9, 26, 34, 255), grid = new Color32(22, 49, 56, 255);
            Color32 par = new Color32(137, 153, 143, 255), bid = new Color32(69, 224, 172, 255);
            Color32 ask = new Color32(251, 172, 86, 255);
            int previous = -1;
            for (int x = 0; x < ChartWidth; x++)
            {
                for (int y = 0; y < ChartHeight; y++)
                    _chartPixels[y * ChartWidth + x] = y == ChartHeight / 2 ? par : x % 16 == 0 || y % 16 == 0 ? grid : glass;
                float sampleTime = Elapsed - (ChartWidth - 1 - x) * (60f / (ChartWidth - 1));
                if (sampleTime < 0f) continue;
                float quote = MarketRateAt(sampleTime);
                int row = Mathf.RoundToInt(Mathf.InverseLerp(.6f, 1.4f, quote) * (ChartHeight - 1));
                if (previous < 0) previous = row;
                for (int y = Mathf.Min(previous, row); y <= Mathf.Max(previous, row) + 1; y++)
                    _chartPixels[Mathf.Min(y, ChartHeight - 1) * ChartWidth + x] = quote >= 1f ? bid : ask;
                previous = row;
            }
            _quoteChart.SetPixels32(_chartPixels);
            _quoteChart.Apply(false, false);
        }
        public void Briefing()
        {
            Briefed = true;
            ShowBriefing();
        }
        internal static void ShowBriefing()
        {
            if (Instance && Instance._kristina) Instance._kristina.Explain();
            if (BatchNotes.Local(Instance) && (Instance.FuseMask != 0 || Instance.PowerOnline))
            {
                GameStateManager.Instance?.RequestBanner(Instance.ObjectiveText, 4f);
                return;
            }
            if (BatchNotes.Available(Instance))
            {
                Banner("Кристина: В каждом шкафу предохранитель и чек. Чеки не мни, у меня на них ПИН от щита.",
                    "Kristina: Each cabinet has a fuse and a slip. Keep the slips flat. My panel PIN is on them.",
                    "克里斯蒂娜：每个柜子里有一枚保险丝和一张小票。别把小票揉了，配电箱的密码就在上面。");
                return;
            }
            Banner("Кристина: Два предохранителя здесь, у трейдеров. Третий в серверной. Когда вернёшь питание и охлаждение, подтверди котировки за моим столом.",
                "Kristina: Two fuses are here among the trading desks. The third is in the server room. Restore power and cooling, then confirm the quotes at my desk.",
                "克里斯蒂娜：交易区有两枚保险丝，机房里还有一枚。恢复供电和冷却后，回我的办公桌确认行情。");
        }
        // Compatibility entry point for older scene bindings. No frog consumption.
        public void SubmitFrogs() => ConfirmMarketFeed();
        public void ConfirmMarketFeed()
        {
            if (GameSaveSystem.DetachedGuest)
            {
                GameStateManager.Instance?.RequestBanner(GameSaveSystem.DisconnectedHint, 4f);
                return;
            }
            if (FeedOnline) { Banner("Биржевая линия уже синхронизирована.", "The exchange feed is already synchronized.", "行情数据已同步。"); return; }
            if (!PlantOnline) { GameStateManager.Instance?.RequestBanner(ProgressObjective(), 4f); return; }
            FeedOnline = true; Reward();
            PreviewQuoteHistory();
            if (CanRecord)
                Banner("Ферма готова. Ещё раз [E] — жабыч запишет пик за последние 3 с, если он выше ×1.",
                    "Farm ready. Press [E] again. Your bug-frog saves the last 3 seconds’ peak if it’s above ×1.",
                    "矿场就绪。再按 [E]，漏洞蛙只记近三秒高于 ×1 的峰值。");
            else Banner("Котировки синхронизированы. Ферма готова к запуску.", "Quotes synchronized. The farm is ready to start.", "行情同步完成。矿场可以启动。");
            FactoryShare.QuoteConfirmed(GameStateManager.Instance);
        }
        internal Action SyncMeter { get; set; }
        internal bool HasMeter => SyncMeter != null;
        internal bool LegacyPanel { get; private set; }
        internal NightBatch Batch { get; private set; }
        // Expose only what has actually been printed and collected. The UI
        // and the department regression both reconstruct the PIN from slips.
        public int ReadBuildSlip(int slot) => (uint)slot < 3 && BatchNotes.Local(this) &&
            (FuseMask & (1 << NightBatch.Circuit(slot))) != 0 ? Batch.Total(slot) : -1;
        private (string language, int seated, string text) _panelObjective;
        // E is edge-triggered. Deduplicate callbacks for the same frame, not
        // deliberate quick presses on the six-position dials.
        private int _pressFrame = -1;
        private string _panelConflict;

        private void ClearPanelConflict()
        {
            if (string.IsNullOrEmpty(_panelConflict)) return;
            // The last CHECK quotes the old digits. A new turn invalidates
            // that sum, not a later line of dialogue (or its queued reply).
            UI.GameUIManager.Instance?.DismissBannerIfCurrent(_panelConflict);
            _panelConflict = null;
        }

        internal bool PressPanel(int control)
        {
            var game = GameStateManager.Instance;
            var p = PlayerFPSController.Instance;
            if ((uint)control > 3 || Time.frameCount == _pressFrame || !game || game.CurrentFloor != 3 ||
                game.CurrentScreen != GameScreen.Playing || !p || p.IsDowned || p.CarriedPartner ||
                FuseMask != 7 || !BatchNotes.Available(this) || BatchNotes.Reading(game)) return false;
            var before = Batch;
            _pressFrame = Time.frameCount;
            if (!before.Ready)
            {
                var after = before.Insert(control, FuseMask);
                Batch = after;
                game.RequestBanner(BatchNotes.Next(after), 3f);
                if (before.Seated == after.Seated) return false;
            }
            else if (control < 3)
            {
                Batch = before.Turn(control);
                ClearPanelConflict();
            }
            else
            {
                // Finish any visible stroke before publishing a result, even if
                // the last digit was turned one frame before confirmation.
                SyncMeter();
                if (before.Mismatch >= 0)
                {
                    Batch = before.Retry();
                    _panelConflict = BatchNotes.Error(Batch);
                    game.RequestBanner(_panelConflict, 4f);
                    return false;
                }
                RestoreCircuit();
                return PowerOnline;
            }
            if (AudioListener.volume > 0f)
                StudioAudioSystem.Instance?.PlaySfx(before.Ready ? "ui_click" : "case_tick", .8f);
            return true;
        }

        public bool CollectFuse(int index)
        {
            if (index < 0 || index > 2 || PowerOnline || GameSaveSystem.DetachedGuest ||
                (FuseMask & (1 << index)) != 0) return false;
            FuseMask |= 1 << index;
            var audio = StudioAudioSystem.Instance;
            if (AudioListener.volume > 0f && audio) audio.PlaySfx("case_tick", .8f);
            var gsm = GameStateManager.Instance;
            if (gsm)
            {
                int credit = ScaleFloor3Payout(350);
                if (BatchNotes.Local(this)) gsm.PayStyled(credit, BatchNotes.Found(index));
                else gsm.PayStyled(credit, LocalizationDB.T("GPU-предохранитель найден", "GPU fuse recovered", "已找到 GPU 保险丝"));
            }
            return true;
        }
        public void RepairPower()
        {
            if (PowerOnline) { CoolingInstructions(); return; }
            if (GameSaveSystem.DetachedGuest)
            {
                GameStateManager.Instance?.RequestBanner(GameSaveSystem.DisconnectedHint, 4f);
                return;
            }
            // Remote electrical events and old station calls cannot turn the
            // drums or accept a correct but unconfirmed answer on this screen.
            if (BatchNotes.Local(this) && FuseMask == 7)
            {
                GameStateManager.Instance?.RequestBanner(ProgressObjective(), 3f);
                return;
            }
            RestoreCircuit();
        }
        private void RestoreCircuit()
        {
            if (PowerOnline) return;
            if ((FuseMask & 7) != 7) { GameStateManager.Instance?.RequestBanner(ProgressObjective(), 4f); return; }
            if (GameStateManager.Instance == null || !GameStateManager.Instance.HasSolderingIron) { Banner("Паяльник лежит у сервисной стойки.", "A soldering iron is available at the service counter."); return; }
            PowerOnline = true;
            Batch = NightBatch.Restore(Batch.SaveCode, 7, true);
            if (BatchNotes.Local(this)) GameStateManager.Instance.PayStyled(ScaleFloor3Payout(1650),
                LocalizationDB.T("Ночная сверка", "Overnight reconciliation", "夜间对账"));
            else Reward();
            CoolingInstructions();
            HowToVibeCoder.Narrative.LunNarrative.AfterPowerRestored();
        }
        private void CoolingInstructions()
        {
            if (PlantOnline)
                Banner("Все три клапана открыты. Охлаждение работает.",
                    "All three valves are open. Cooling is online.", "三个阀门都已开启，冷却系统运行正常。");
            else if (CoolingMask == 2)
                Banner("II уже открыт. Дальше III, у северного лифта.",
                    "II is open. Next up: III, by the north lift.", "阀门 II 已开启。接下来去北侧电梯旁开 III。");
            else if (CoolingMask == 6)
                Banner("II и III открыты. Остался I, со стороны биржи.",
                    "II and III are open. Only I remains, on the exchange side.", "阀门 II、III 已开启。只剩交易区那边的 I。");
            else
                Banner("Питание есть. Открой клапаны II → III → I: обратка, насос, серверы. Ошибка сбросит только последовательность.",
                    "Power restored. Open valves II → III → I: return, pump, servers. A wrong valve resets only the sequence.", "电源已接通。按 II → III → I 开阀：回流、泵、服务器。开错只会重置顺序。");
        }

        // A second use on a latched valve is a status check, not another turn.
        // Only valid prefixes qualify; a malformed save can still reset the loop.
        internal bool CoolingLatched(int index) => PowerOnline && (CoolingMask is 2 or 6) &&
            (uint)index < 3u && (CoolingMask & (1 << index)) != 0;

        public bool RegisterCooling(int index)
        {
            if (index < 0 || index > 2 || GameSaveSystem.DetachedGuest) return false;
            if (!PowerOnline) { GameStateManager.Instance?.RequestBanner(ProgressObjective(), 4f); return false; }
            if (CoolingMask == 7) return true;
            if (CoolingLatched(index)) { CoolingInstructions(); return false; }
            CircuitRevision++;
            if (index != NextCoolingValve)
            {
                CoolingMask = 0;
                ShowPressureReset();
                return false;
            }
            CoolingMask |= 1 << index;
            if (CoolingMask == 7)
            {
                Reward(); Banner("Охлаждение синхронизировано. Подтверди котировки у биржевого терминала.", "Cooling synchronized. Confirm the quotes at the exchange terminal.", "冷却已同步。请在行情终端确认数据。");
            }
            else
            {
                var gsm = GameStateManager.Instance;
                if (gsm) gsm.RequestBanner(string.Format(LocalizationDB.T("Контур принят. Следующий клапан: {0}.", "Circuit accepted. Next valve: {0}.", "回路已确认。下一个阀门：{0}。"), ValveMark(NextCoolingValve)), 4f);
            }
            return true;
        }
        private static void ShowPressureReset() =>
            Banner("Давление сброшено. Начни заново: II → III → I.", "Pressure released. Start again: II → III → I.", "压力已释放。请重新按 II → III → I 操作。");
        public void BeginBoss()
        {
            if (!ReadyForBoss) { GameStateManager.Instance?.RequestBanner(ObjectiveText, 4f); return; }
            if (Boss) { ApplyBossCoopScaling(); if (Arena) Arena.RequestStart(); else Boss.BeginEncounter(); }
        }
        public void BossCompleted()
        {
            // A guest can finish locally between packets, then inherit the
            // room before the next one. Don't publish or cash out that result.
            if (_teamCleared == false && GameSaveSystem.HostOwnsCheckpoint)
            {
                ReopenFarm();
                GameStateManager.Instance?.RequestBanner(GameSaveSystem.DetachedGuest
                    ? GameSaveSystem.DisconnectedHint
                    : LocalizationDB.T("У тебя ферма встала. Для общего расчёта её должен остановить ведущий.",
                        "Your farm stopped. The host needs to shut it down for the team payout.",
                        "你这边的矿场已停机。房主也要停机，才能为全队结算。"), 5f);
                return;
            }
            var audio = StudioAudioSystem.Instance;
            if (audio) audio.PlayMusic(MusicTrack.Office90s);
            GameStateManager.Instance?.RequestBanner(SettlementObjective, 5f);
        }
        // The clerk keeps a rate, never the player's payout modifiers. Base
        // units use the same rounding as the live desk, before co-op and style.
        private const int Par = 6000, High = 7920;
        private int _recordedBasis;
        private const int FixedSlip = 1, MarketSlip = 2, FrogSlip = 3;
        private int _receiptKind, _credited;
        internal void DiscardLocalQuote() => _recordedBasis = _receiptKind = _credited = 0;

        internal static bool ReceiptFits(int kind, int verdict) => kind switch
        {
            0 => true, // A legacy or shared settlement may have no personal copy.
            FixedSlip => verdict == 1,
            MarketSlip or FrogSlip => verdict == 2,
            _ => false
        };
        private int LiveBasis => Mathf.RoundToInt(Par * TokenRate);
        private bool ClerkOnDuty => FeedOnline && PlantOnline && Verdict == 0 && !Finished &&
            MeetingMinutes.HasClerk(GameStateManager.Instance);
        private bool CanRecord => ClerkOnDuty && _recordedBasis == 0 && !BossActive && !(Boss && Boss.Defeated);
        private int ProtectedBasis => ClerkOnDuty ? _recordedBasis : 0;

        // A three-second look-back, not a countdown or a reason to idle at
        // the desk. Shorter than half a wave: either an endpoint wins or the
        // slope crossed from positive to negative. Independent of frame rate.
        internal static int ReplayBasis(float now)
        {
            float start = Mathf.Max(0f, now - 3f);
            if (Mathf.Cos(start * MarketSpeed) >= 0f && Mathf.Cos(now * MarketSpeed) <= 0f) return High;
            return Mathf.RoundToInt(Par * Mathf.Max(MarketRateAt(start), MarketRateAt(now)));
        }

        internal string FeedPrompt()
        {
            if (CanRecord)
            {
                int best = ReplayBasis(Elapsed);
                string label = best <= Par ? LocalizationDB.T(
                    "[E] Сверить курс. Жабыч запишет только выше ×1",
                    "[E] Compare rates. The frog only records above ×1", "[E] 对比汇率。漏洞蛙只记录高于 ×1 的行情")
                    : string.Format(LocalizationDB.T(
                        "[E] Записать пик за 3 с: ×{0:0.00##}. Одна запись",
                        "[E] Save 3s peak: ×{0:0.00##}. One save only",
                        "[E] 记下近三秒峰值 ×{0:0.00##}。只能记录一次"), best / (float)Par);
                // Offer the comparison too: a move above par must never spend
                // the one recording when the player was shown "compare".
                return GameStateManager.Instance.Offers.Describe(DeskOffers.Action.Clip, label, best);
            }
            if (ProtectedBasis > 0) return string.Format(LocalizationDB.T(
                "[E] Сравнить с записью жабыча ×{0:0.00##}", "[E] Compare with your frog’s rate ×{0:0.00##}",
                "[E] 与漏洞蛙记录的汇率 ×{0:0.00##} 对比"), ProtectedBasis / (float)Par);
            return LocalizationDB.T("[E] Сверить котировку с фиксированным курсом",
                "[E] Compare the live quote with the fixed rate", "[E] 比较实时汇率与固定汇率");
        }

        private static void NotebookLine(string text, float seconds)
        {
            var game = GameStateManager.Instance;
            var ui = HowToVibeCoder.UI.GameUIManager.Instance;
            if (FactoryShare.HasCopy(game) && ui && ui.ShowBeforeQueuedLine(FactoryShare.QuoteReply, text, seconds)) return;
            game.RequestBanner(text, seconds);
        }

        internal bool CheckNotebook()
        {
            if (CanRecord)
            {
                if (!GameStateManager.Instance.Offers.TryAccept(DeskOffers.Action.Clip, out var quote)) return true;
                int best = quote?.Amount ?? ReplayBasis(Elapsed);
                if (best <= Par)
                {
                    NotebookLine(LocalizationDB.T(
                        "Кристина: За те три секунды курс не превысил ×1. Жабыч даже колпачок не снял.",
                        "Kristina: It never topped ×1 in those three seconds. He didn’t even uncap his pen.",
                        "克里斯蒂娜：刚才那三秒都没超过 ×1。它连笔帽都没拔。"), 4.5f);
                    return true;
                }
                _recordedBasis = best;
                NotebookLine(string.Format(LocalizationDB.T(
                    "Жабыч записал ×{0:0.00##}. Выберешь рынок — сравним с курсом в момент выплаты. Возьмём тот, что выше.",
                    "Your frog saved ×{0:0.00##}. Choose market later for the higher of the saved and live rates.",
                    "漏洞蛙记下了 ×{0:0.00##}。选择市价结算时，按记录和实时行情中较高的汇率支付。"), best / (float)Par), 5f);
                return true;
            }
            if (ProtectedBasis == 0) return false;
            NotebookLine(string.Format(LocalizationDB.T(
                "При сверке было ×{0:0.00##}. У жабыча ×{1:0.00##}. При выплате снова сравним и возьмём больший курс.",
                "Last check: ×{0:0.00##}. Frog’s note: ×{1:0.00##}. At payout we’ll compare again and use the higher rate.",
                "刚才核对时为 ×{0:0.00##}，漏洞蛙记下了 ×{1:0.00##}。市价结算时再比较，取较高值。"),
                LiveBasis / (float)Par, _recordedBasis / (float)Par), 4f);
            return true;
        }

        internal int SettlementPayout(bool market) =>
            ScaleFloor3Payout(market ? Mathf.Max(LiveBasis, ProtectedBasis) : Par);

        internal string SettlementPrompt(bool market)
        {
            var game = GameStateManager.Instance;
            int amount = SettlementPayout(market);
            int credit = game.ReportCredit(amount);
            int best = market ? ProtectedBasis : 0;
            int live = market ? LiveBasis : Par;
            string label;
            if (!market)
                label = string.Format(LocalizationDB.T(
                    "[E] Фиксированная выплата: ${0}", "[E] Fixed payout: ${0}", "[E] 固定结算：${0}"), credit);
            else if (best == 0)
                label = string.Format(LocalizationDB.T(
                    "[E] По курсу ×{0:0.00}: ${1}", "[E] Market ×{0:0.00}: ${1}", "[E] 按市价 ×{0:0.00} 结算：${1}"),
                    TokenRate, credit);
            else
                label = string.Format(best > live ? LocalizationDB.T(
                    "[E] По записи жабыча ×{0:0.00##}: ${1}", "[E] Frog’s rate ×{0:0.00##}: ${1}", "[E] 按漏洞蛙的记录 ×{0:0.00##} 结算：${1}")
                    : LocalizationDB.T("[E] Текущий курс ×{0:0.00##}: ${1}", "[E] Live rate ×{0:0.00##}: ${1}",
                        "[E] 按实时汇率 ×{0:0.00##} 结算：${1}"),
                    Mathf.Max(live, best) / (float)Par, credit);
            return game.Offers.Describe(market ? DeskOffers.Action.Market : DeskOffers.Action.Fixed,
                label, amount, best > live);
        }

        internal string SignedPrompt()
        {
            if (_receiptKind == 0)
                return LocalizationDB.T("[E] Проверить статус акта", "[E] Check report status", "[E] 查看报告状态");
            string label = _receiptKind switch
            {
                FixedSlip => LocalizationDB.T("[E] Чек: фикс", "[E] Receipt: fixed", "[E] 收据：固定金额"),
                FrogSlip => LocalizationDB.T("[E] Чек с отпечатком лапы", "[E] Receipt with a paw print", "[E] 盖着爪印的收据"),
                _ => LocalizationDB.T("[E] Чек: по курсу", "[E] Receipt: market", "[E] 收据：市价")
            };
            return label + "  +$" + _credited;
        }

        private static string FrogSignature => LocalizationDB.T(
                "Кристина: Тут подпись нужна.\nПетрович: Отойдите, он сейчас прыгнет.",
                "Kristina: Sign here, please.\nPetrovich: Stand back. He’s about to jump.",
                "克里斯蒂娜：请在这里签名。\n彼得罗维奇：让一让，它要跳了。");

        private void ReadSettlement()
        {
            var game = GameStateManager.Instance;
            if (!game) return;
            string line = _receiptKind switch
            {
                FixedSlip => LocalizationDB.T(
                    "Кристина: А если курс вырастет?\nПетрович: Я на эти деньги стул куплю. Посижу, посмотрю.",
                    "Kristina: What if the price goes up?\nPetrovich: I’ll buy a chair with this. Sit down and watch.",
                    "克里斯蒂娜：万一涨了呢？\n彼得罗维奇：我拿这钱买把椅子，坐着看它涨。"),
                FrogSlip => LocalizationDB.T(
                    "Кристина: А второй экземпляр?\nПетрович: У него на пузе. Не трогайте, смажется.",
                    "Kristina: Where’s the carbon copy?\nPetrovich: On his belly. Don’t touch, it’ll smudge.",
                    "克里斯蒂娜：还有一份呢？\n彼得罗维奇：在它肚皮上。别碰，墨还没干。"),
                MarketSlip => LocalizationDB.T(
                    "Кристина: А сигнал на вход какой был?\nПетрович: Лифт звякнул.",
                    "Kristina: What was your trading signal?\nPetrovich: The lift went ding.",
                    "克里斯蒂娜：是什么信号让你入场的？\n彼得罗维奇：电梯叮了一声。"),
                _ => LocalizationDB.T("Акт уже подписан. Пройди к северному лифту.",
                    "The report is signed. Take the north lift.", "报告已签署。请乘北侧电梯。")
            };
            var ui = HowToVibeCoder.UI.GameUIManager.Instance;
            if (_receiptKind == FrogSlip && ui && ui.QueueFollowUp(FrogSignature, line, 5f)) return;
            game.RequestBanner(line, 5f);
        }

        private bool WaitForHost()
        {
            if (!GameSaveSystem.HostOwnsCheckpoint) return false;
            GameStateManager.Instance?.RequestBanner(HostSettlementHint, 4f);
            return true;
        }

        public void Settle(int choice)
        {
            if (WaitForHost()) return;
            if (Verdict != 0) { ReadSettlement(); return; }
            if (!Boss || !Boss.Defeated) { Banner("Сначала победи босса отдела, затем подпиши акт.", "Defeat the department boss before signing the report.", "先击败部门首领，再签署报告。"); return; }
            if (choice < 1 || choice > 2) return;
            var gsm = GameStateManager.Instance;
            if (!gsm) return;
            bool market = choice == 2;
            var action = market ? DeskOffers.Action.Market : DeskOffers.Action.Fixed;
            if (!gsm.Offers.TryAccept(action, out var quote)) return;
            bool usedNote = quote?.FromNotebook ?? (market && ProtectedBasis > LiveBasis);
            int amount = quote?.Amount ?? SettlementPayout(market);
            Verdict = choice;
            _receiptKind = !market ? FixedSlip : usedNote ? FrogSlip : MarketSlip;
            _credited = gsm.ReportCredit(amount);
            gsm.PayStyled(amount, usedNote
                ? LocalizationDB.T("По записи жабыча", "Bug-frog’s saved rate", "按漏洞蛙记录的汇率")
                : LocalizationDB.T("Расчёт финтех-отдела", "Fintech department settlement", "金融科技部结算"), quote?.Rate);
            if (usedNote) gsm.QueueBanner(FrogSignature, 4f);
        }
        public void CompleteFloor()
        {
            if (WaitForHost()) return;
            if (Verdict == 0)
            {
                if (Boss && Boss.Defeated)
                    GameStateManager.Instance?.RequestBanner(SettlementObjective, 4f);
                else Banner("Победи Левиафана и подпиши акт у лифта.",
                    "Defeat the Leviathan and sign a report by the lift.", "击败利维坦，在电梯旁签署结算单。");
                return;
            }
            if (Finished) return;
            Finished = true; OnCompleted?.Invoke();
        }
        public void HandleKnockout() { if (Boss && Boss.Active) Boss.ResetEncounter(); }
        private void ApplyBossCoopScaling()
        {
            if (!Boss || Boss.Active || Boss.Defeated) return;
            float eliteMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().EliteHpMultiplier : 1f;
            float scaled = Mathf.Round(6000f * EconomyProgressionConfig.GetEnemyHpScale() * eliteMult);
            Boss.MaxHealth = scaled;
            Boss.Health = scaled;
        }
        private static int ScaleFloor3Payout(int baseSoloAmount)
        {
            var gsm = GameStateManager.Instance;
            float coopScale = EconomyProgressionConfig.GetCashFlowScale();
            float pactMult = WeaponProgressionState.Instance != null ? WeaponProgressionState.Instance.GetAggregatedPassiveStats().RewardMultiplier : 1f;
            int scaled = Mathf.RoundToInt(baseSoloAmount * coopScale * pactMult);
            return gsm != null ? gsm.ComputeActivePayout(scaled, false) : scaled;
        }
        private static void Reward()
        {
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.PayStyled(ScaleFloor3Payout(1650), LocalizationDB.T("Контур фермы восстановлен", "Farm circuit restored", "矿场回路已恢复"));
        }
        private static void Banner(string ru, string en, string zh = null)
        {
            var gsm = GameStateManager.Instance;
            if (gsm) gsm.RequestBanner(zh == null ? LocalizationDB.T(ru, en) : LocalizationDB.T(ru, en, zh), 5f);
        }
        [Serializable] private sealed class Save { public int FlowVersion, RecordedBasis, ReceiptKind, Credited, BatchState; public bool Briefed, FeedOnline, PowerOnline, Finished; public int CoolingMask, FuseMask, FrogsDelivered, Verdict; public float Elapsed; public MinerLeviathanBoss.Snapshot Boss; }
        public string CaptureProgressJson() => JsonUtility.ToJson(new Save { FlowVersion = 2, BatchState = LegacyPanel ? -1 : Batch.SaveCode, RecordedBasis = _recordedBasis, Briefed = Briefed, FeedOnline = FeedOnline, PowerOnline = PowerOnline, Finished = Finished,
            ReceiptKind = _receiptKind, Credited = _credited,
            CoolingMask = CoolingMask, FuseMask = FuseMask, FrogsDelivered = FrogsDelivered, Verdict = Verdict, Elapsed = Elapsed, Boss = Boss ? Boss.CaptureState() : null });
        public void RestoreProgressJson(string json)
        {
            if (!this || string.IsNullOrWhiteSpace(json)) return;
            var data = JsonUtility.FromJson<Save>(json);
            if (data == null) return;
            _quotePreviewUntil = 0f;
            SetChartDisplayed(false);
            Briefed = data.Briefed; FeedOnline = data.FeedOnline; PowerOnline = data.PowerOnline; Finished = data.Finished;
            CoolingMask = data.CoolingMask & 7; FuseMask = data.FuseMask & 7; FrogsDelivered = Mathf.Clamp(data.FrogsDelivered, 0, 3); Verdict = data.Verdict; Elapsed = data.Elapsed;
            if (PowerOnline) FuseMask = 7; // A paid circuit cannot give its fuses back.
            // v2 saves already holding all three fuses keep their original one-press start.
            LegacyPanel = data.BatchState == -1 || (data.BatchState == 0 && FuseMask == 7);
            Batch = NightBatch.Restore(data.BatchState, FuseMask, PowerOnline);
            _pressFrame = -1;
            ClearPanelConflict();
            _receiptKind = ReceiptFits(data.ReceiptKind, Verdict) && data.Credited >= 0 ? data.ReceiptKind : 0;
            _credited = _receiptKind == 0 ? 0 : data.Credited;
            _recordedBasis = FeedOnline && PlantOnline && data.RecordedBasis > Par && data.RecordedBasis <= High
                ? data.RecordedBasis : 0;
            if (data.FlowVersion < 2 && CoolingMask != 7)
            {
                // Preserve the number of legacy completed loops; align them with the new order.
                int completed = Count(CoolingMask); CoolingMask = 0;
                for (int i = 0; i < completed; i++) CoolingMask |= 1 << CoolingOrder[i];
            }
            if (Boss) Boss.RestoreState(data.Boss);
            RefreshCircuitSignals(snap: true);
            if (Arena) Arena.RestoreAfterLoad();
            CircuitRevision = 0;
            RefreshStations();
            SyncMeter?.Invoke();
        }
        private void RefreshStations()
        {
            foreach (var station in FindObjectsByType<Floor3Station>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (station && station.gameObject.scene == gameObject.scene && (station.isActiveAndEnabled || station.Kind == Floor3StationKind.GpuFuse))
                    station.RefreshConsumedState();
            }
        }
    }
}
