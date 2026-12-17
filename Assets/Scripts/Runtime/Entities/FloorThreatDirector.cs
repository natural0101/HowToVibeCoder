using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Progression;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    public sealed class FloorThreatDirector : MonoBehaviour
    {
        public static FloorThreatDirector Instance { get; private set; }
        public Transform ServiceDoor, WestServiceDoor;
        public VibeCoderNPC Guru { get; private set; }
        public int RaidCount => _raid.Count;
        public int DefenseWaves { get; private set; }
        public bool GuruDefeated { get; private set; }
        private readonly List<VibeCoderNPC> _raid = new();
        // Shared walkable-cell field: every officer follows the same player, so one
        // breadth-first search serves the entire squad rather than one search per NPC.
        private const int Span = 101, Mid = Span/2;
        private const float CellWidth = .75f;
        private readonly sbyte[] _clear = new sbyte[Span*Span];
        private readonly int[] _parent = new int[Span*Span];
        private readonly Queue<int> _frontier = new();
        private readonly Collider[] _overlap = new Collider[32];
        private QuarantineGateController[] _gates;
        private int _lastTarget=-1, _doorMask=-1;
        private static int Cell(Vector3 p) => Mathf.Clamp(Mid+Mathf.RoundToInt(p.x/CellWidth),0,Span-1) +
            Span*Mathf.Clamp(Mid+Mathf.RoundToInt(p.z/CellWidth),0,Span-1);
        private static Vector3 Center(int i) => new Vector3((i%Span-Mid)*CellWidth,0,(i/Span-Mid)*CellWidth);

        private bool ClearCell(int i)
        {
            if (_clear[i]!=0) return _clear[i]>0;
            Vector3 p=Center(i);
            int n=Physics.OverlapCapsuleNonAlloc(p+Vector3.up*.70f,p+Vector3.up*1.4f,.36f,_overlap,~0,QueryTriggerInteraction.Ignore);
            for(int j=0;j<n;j++)
            {
                var c=_overlap[j];
                if(c.GetComponentInParent<VibeCoderNPC>() || c.GetComponentInParent<Player.PlayerFPSController>() ||
                    c.GetComponentInParent<BugFrogNPC>() || c.GetComponentInParent<ElevatorBossController>()) continue;
                _clear[i]=-1;return false;
            }
            _clear[i]=1;return true;
        }

        public Vector3 NextHuntPoint(Vector3 position,Vector3 target)
        {
            // Unlocking starts the animation; the colliders disappear only when the gate is open.
            _gates ??= FindObjectsByType<QuarantineGateController>(FindObjectsSortMode.None);
            int doorMask = 0;
            foreach (var gate in _gates)
                if (gate && gate.IsOpen) doorMask |= 1 << (int)gate.Zone;
            if(doorMask!=_doorMask)
            {
                System.Array.Clear(_clear,0,_clear.Length);
                _lastTarget=-1;_doorMask=doorMask;
            }
            int end=Cell(target),start=Cell(position);
            if(end!=_lastTarget)
            {
                System.Array.Fill(_parent,-1);
                _frontier.Clear();_frontier.Enqueue(end);_parent[end]=end;_lastTarget=end;
            }
            // Search lazily only as far as the furthest guard.
            while(_parent[start]<0 && _frontier.Count>0)
            {
                int current=_frontier.Dequeue();
                Visit(current-1,current);Visit(current+1,current);Visit(current-Span,current);Visit(current+Span,current);
            }
            return _parent[start]>=0 && start!=end ? Center(_parent[start]) : target;
        }
        private void Visit(int cell,int from)
        {
            if(cell<0 || cell>=_parent.Length || Mathf.Abs(cell%Span-from%Span)>1 || _parent[cell]>=0 || !ClearCell(cell)) return;
            _parent[cell]=from;_frontier.Enqueue(cell);
        }

        private float _raidCooldown;
        private const float RaidCooldownSeconds = 65f;
        private const float FieldSupportSeconds = 45f;
        private const float PatrolWarningSeconds = 1.4f, EscalatedWarningSeconds = 2f;
        private const float BreachLockSeconds = .38f;
        private float _breachElapsed;
        private float _lastBreachBeat = -1f, _nextBreachAttempt;
        private bool _escalatedBreach;
        private int _breachEntrances = -1;
        private float _guruSpawnRetry;
        private readonly AttackWindupCue _serviceWarning = new();
        private readonly AttackWindupCue _westWarning = new();
        private float _fieldSupport;
        private int _securityCashPaidThisFloor;
        public int SecurityCashPaidThisFloor => _securityCashPaidThisFloor;

        [System.Serializable]
        public sealed class SavedThreats
        {
            public bool GuruDefeated;
            public int DefenseWaves;
            public float RaidCooldown, FieldSupport;
            public int SecurityCashPaid;
        }

        public SavedThreats CaptureState() => new SavedThreats { GuruDefeated = GuruDefeated,
            DefenseWaves = DefenseWaves, RaidCooldown = _raidCooldown, FieldSupport = _fieldSupport,
            SecurityCashPaid = _securityCashPaidThisFloor };

        public void RestoreState(SavedThreats saved)
        {
            DespawnFloorThreats();
            _doorMask = -1;
            _guruSpawnRetry = 0f;
            GuruDefeated = saved?.GuruDefeated ?? false;
            if (GameStateManager.Instance && GameStateManager.Instance.ActiveContractIndex == 3)
                DefenseWaves = Mathf.Clamp(saved?.DefenseWaves ?? 0, 0, 2);
            else
                DefenseWaves = 0;
            _raidCooldown = RestoreTimer(saved?.RaidCooldown ?? 0f, RaidCooldownSeconds);
            _fieldSupport = RestoreTimer(saved?.FieldSupport ?? 0f, FieldSupportSeconds);
            _securityCashPaidThisFloor = Mathf.Max(0, saved?.SecurityCashPaid ?? 0);
        }

        private static float RestoreTimer(float seconds, float maximum)
        {
            return float.IsNaN(seconds) ? 0f : Mathf.Clamp(seconds, 0f, maximum);
        }

        public void RegisterRestoredActor(VibeCoderNPC npc)
        {
            if (!npc) return;
            if (npc.IsGuru) Guru = npc;
            if (npc.IsEnforcer && !_raid.Contains(npc)) _raid.Add(npc);
        }
        public void FieldWork() => _fieldSupport = FieldSupportSeconds;
        public InteractableStation[] CommissionStations;
        public const float PacketSeconds = 90;
        public int VerifiedPackets => 9;
        public float PacketRemaining => 0f;
        public bool Commissioned => true;
        public InteractableStation NextStation => null;

        public string CommissionStatus() =>
            LocalizationDB.T("Линии лифта готовы", "Elevator lines ready", "电梯线路已就绪");

        public bool CanCommission(InteractableStation station) => false;

        public void Commission(InteractableStation station) { }

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                enabled = false;
                Destroy(this);
                return;
            }
            Instance = this;
        }
        private void OnDisable() => ResetBreachWarning();
        private void OnDestroy()
        {
            DespawnFloorThreats();
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            var state = GameStateManager.Instance;
            if (state && (state.IsFloor2Unlocked || state.CurrentFloor != 1))
            {
                if (Guru || _raid.Count > 0 || _breachEntrances != -1) DespawnFloorThreats();
                return;
            }
            if (!VibeCoderManager.CanPopulateFloor(state) || state.CurrentScreen != GameScreen.Playing || Time.deltaTime <= 0f)
            {
                if (_breachEntrances != -1) ResetBreachWarning();
                return;
            }
            float dt = Time.deltaTime;
            _fieldSupport = Mathf.Max(0f, _fieldSupport - dt);
            _raid.RemoveAll(guard => !guard);
            // A defense contract still owns its waves. Otherwise don't start a
            // second encounter or call the optional Guru during the lift duel.
            if (state.ActiveContractIndex != 3 && ElevatorBossController.Instance && ElevatorBossController.Instance.IsActive)
            {
                if (_breachEntrances != -1) ResetBreachWarning();
                return;
            }
            UpdateRaids(state, dt);
            _guruSpawnRetry = Mathf.Max(0f, _guruSpawnRetry - dt);
            int players = EconomyProgressionConfig.GetPlayerCount();
            int guruCashThreshold = EconomyProgressionConfig.GetGuruSpawnCashThreshold(players);
            if (_guruSpawnRetry == 0f && state.EastUnlocked && !Guru && !GuruDefeated &&
                (state.CompletedContracts >= EconomyProgressionConfig.GuruSpawnContractsRequired || state.TotalEarned >= guruCashThreshold))
            {
                if (!VibeCoderManager.TryFindSpawnPosition(new Vector3(-15,0,7), out var position))
                {
                    _guruSpawnRetry = 1f;
                    return;
                }
                Guru = Spawn("Гуру Табсора", 11, position, true, false);
                string notice = state.HasElevatorKeycard
                    ? LocalizationDB.T("В западное крыло пришёл Гуру Табсора.",
                        "The Tabsor Guru just entered the west wing.", "Tabsor 大师刚进入西翼。")
                    : LocalizationDB.T("Вероника: В западном крыле Гуру. С его чипом пропуск обойдётся вдвое дешевле.",
                        "Veronika: The Guru just arrived in the west wing. His chip halves the pass price.",
                        "维罗妮卡：大师刚到西翼。拿到他的芯片，通行证就能打五折。");
                var ui = UI.GameUIManager.Instance;
                if (!ui || !ui.WarnAtCopier(state, notice)) state.RequestBanner(notice, 5f);
            }
        }

        private static bool IsSealed(Transform door) =>
            door && SynergyReactions.Instance && SynergyReactions.Instance.IsDoorWelded(door.gameObject);

        private void UpdateRaids(GameStateManager state, float dt)
        {
            _raidCooldown = Mathf.Max(0f, _raidCooldown - dt);
            if (state.ActiveContractIndex != 3) DefenseWaves = 0;
            bool securityDue = state.SecurityLevel >= 45 && _raidCooldown == 0f;
            bool defenseDue = state.ActiveContractIndex == 3 &&
                (DefenseWaves == 0 || (DefenseWaves == 1 && state.DefenseElapsed >= 22));
            if (!securityDue && !defenseDue)
            {
                if (_breachEntrances != -1) ResetBreachWarning();
                return;
            }

            Transform west = state.WestUnlocked ? WestServiceDoor : null;
            bool westWelded = IsSealed(west), serviceWelded = IsSealed(ServiceDoor);
            Transform service = serviceWelded ? null : ServiceDoor;
            if (westWelded) west = null;
            int entrances = (service ? 1 : 0) | (west ? 2 : 0);
            int count = !defenseDue && state.SecurityLevel >= 75 ? 3 : 2;
            bool escalated = count > 2 || (defenseDue && DefenseWaves == 1);
            if (_breachEntrances != entrances || (entrances != 0 && _escalatedBreach != escalated))
            {
                // A newly available door must show its own full warning before anyone exits.
                ResetBreachWarning();
                _breachEntrances = entrances;
                _escalatedBreach = escalated;
                if (entrances == 0 && (westWelded || serviceWelded))
                    state.RequestBanner(LocalizationDB.T(
                        "Пайка шлюза: дверь СБ заварена — рейд задержан!",
                        "Airlock welded: SEC door sealed — raid delayed!"), 3.2f);
            }
            else if (entrances != 0)
            {
                _breachElapsed += dt;
            }
            if (entrances == 0) return;
            float duration = escalated ? EscalatedWarningSeconds : PatrolWarningSeconds;
            float lockTime = duration - BreachLockSeconds;
            bool locked = _breachElapsed >= lockTime;
            float beat = locked ? lockTime : 0f;
            if (!locked && escalated && _breachElapsed >= 1f) beat = 1f;
            bool newBeat = beat != _lastBreachBeat;
            _lastBreachBeat = beat;

            float progress = Mathf.Clamp01(_breachElapsed / lockTime);
            float intensity = locked ? 1f : .25f + .65f * Mathf.Clamp01(1f - (_breachElapsed - beat) / .32f);
            float pitch = Mathf.Lerp(.86f, 1.26f, progress);
            ShowBreachWarning(_serviceWarning, service, progress, intensity, newBeat, pitch);
            ShowBreachWarning(_westWarning, west, progress, intensity, newBeat, pitch);
            if (_breachElapsed < duration || _breachElapsed < _nextBreachAttempt) return;

            // Coincident triggers get separate warnings; a blocked doorway consumes neither trigger.
            if (!TrySpawnRaid(count, service, west, serviceWelded || westWelded))
            {
                // Keep the door lit while the landing is occupied, without replaying the alarm.
                _nextBreachAttempt = _breachElapsed + .8f;
                return;
            }
            ResetBreachWarning();
            if (defenseDue) DefenseWaves++;
            else _raidCooldown = RaidCooldownSeconds;
        }

        private void ShowBreachWarning(AttackWindupCue cue, Transform door, float progress,
            float intensity, bool newBeat, float pitch)
        {
            if (!door)
            {
                cue.Hide();
                return;
            }
            // The light closes across the signed face, on the side the squad actually exits.
            Vector3 center = door.position + Vector3.up * 2.3f + door.forward * .23f;
            Vector3 halfWidth = door.right * Mathf.Lerp(.95f, .18f, progress);
            cue.Aim(transform, center - halfWidth, center + halfWidth, intensity);
            if (newBeat) StudioAudioSystem.Instance?.PlaySfxAtPoint("radio_chirp", center, .56f, pitch);
        }

        private void ResetBreachWarning()
        {
            _breachElapsed = 0f;
            _lastBreachBeat = -1f;
            _nextBreachAttempt = 0f;
            _breachEntrances = -1;
            _serviceWarning.Hide();
            _westWarning.Hide();
        }

        private static VibeCoderNPC Spawn(string name, int species, Vector3 position, bool guru, bool security)
        {
            var npc = new GameObject(name).AddComponent<VibeCoderNPC>();
            npc.Initialize(species, position, guru, security);
            InitializeThreatHealth(npc);
            return npc;
        }

        internal static void InitializeThreatHealth(VibeCoderNPC npc)
        {
            if (!npc.IsGuru && !npc.IsEnforcer) return;
            npc.MaxHealth *= EconomyProgressionConfig.GetEnemyHpScale();
            npc.Health = npc.MaxHealth;
        }

        private static bool TryFindDoorExit(Transform door, float offset, out Vector3 position)
        {
            position = default;
            return door && VibeCoderManager.TryFindSpawnPosition(
                door.position + door.forward * 1.3f + door.right * offset, out position);
        }

        private bool TrySpawnRaid(int count, Transform service, Transform west, bool doorWelded)
        {
            int players = EconomyProgressionConfig.GetPlayerCount();
            int scaledCount = Mathf.Clamp(Mathf.RoundToInt(count * EconomyProgressionConfig.GetSpawnScale(players)), count, 6);
            int spawned = 0;
            for (int i = 0; i < scaledCount; i++)
            {
                float offset = (i - (scaledCount - 1) * .5f) * .65f;
                if (!TryFindDoorExit(i == 0 ? west : service, offset, out var position) &&
                    !TryFindDoorExit(i == 0 ? service : west, offset, out position)) continue;
                _raid.Add(Spawn("СБ: группа задержания", 9, position, false, true));
                spawned++;
            }

            if (spawned == 0) return false;
            var state = GameStateManager.Instance;
            var player = Player.PlayerFPSController.Instance;
            bool canRecall = player && state.HasUpgrade(Sidegrade.Pager) && player.PagerCooldownRemaining <= 0f;
            string warning = doorWelded && spawned < scaledCount
                ? LocalizationDB.T("Заваренная дверь задержала часть отряда СБ.", "The sealed door stopped part of the security team.", "焊死的门挡住了部分安保人员。")
                : LocalizationDB.T("Рейд СБ у служебного входа!", "Security raid at the service entrance!", "员工入口有安保突袭！");

            string action = canRecall
                ? LocalizationDB.T("Вызови Крышу [P] или отбейся.", "Call the Roof [P] or fight back.", "按 [P] 呼叫支援或反击。")
                : LocalizationDB.T("Держи оборону!", "Hold your ground!", "击退保安。");
            state.RequestBanner(warning + " " + action, 3.2f);
            return true;
        }

        public void Defeated(VibeCoderNPC npc)
        {
            var state = GameStateManager.Instance;
            FieldWork();
            if (_raid.Remove(npc))
            {
                state.SecurityLevel = Mathf.Max(0, state.SecurityLevel - 20);
                int cap = Mathf.RoundToInt(EconomyProgressionConfig.SecurityGuardBountyCapPerFloor * EconomyProgressionConfig.GetCashFlowScale());
                int remaining = Mathf.Max(0, cap - _securityCashPaidThisFloor);
                int reward = Mathf.Min(EconomyProgressionConfig.SecurityGuardBounty, remaining);
                if (reward > 0)
                {
                    _securityCashPaidThisFloor += reward;
                    state.AddCash(reward, LocalizationDB.T("СБ обезврежен", "Security neutralized"));
                }
                else
                {
                    state.RequestBanner(LocalizationDB.T("СБ обезврежен (лимит премий СБ на этаж исчерпан)", "Security neutralized (floor bounty cap reached)"), 2.4f);
                }
            }
            else if (npc == Guru && !GuruDefeated)
            {
                GuruDefeated = true;
                state.HasGuruAccessChip = true;
                int bonus = state.ComputeActivePayout(EconomyProgressionConfig.GuruDefeatCashBonus, false);
                state.PayStyled(bonus, state.HasElevatorKeycard
                    ? LocalizationDB.T("Гуру повержен", "Guru defeated", "已击败大师")
                    : string.Format(LocalizationDB.T("Чип Гуру: пропуск теперь стоит ${0}",
                        "Guru chip: pass price now ${0}", "大师芯片：通行证现价 ${0}"), state.CurrentKeycardPrice));
            }
        }

        public void ClearRaid()
        {
            ResetBreachWarning();
            // Knockout fails the contract before clearing the raid. A pager recall does not.
            if (!GameStateManager.Instance || GameStateManager.Instance.ActiveContractIndex != 3)
                DefenseWaves = 0;
            foreach (var guard in _raid)
                if (guard) { guard.gameObject.SetActive(false); Destroy(guard.gameObject); }
            _raid.Clear();
            _raidCooldown = RaidCooldownSeconds;
        }

        private void DespawnFloorThreats()
        {
            ClearRaid();
            if (Guru)
            {
                Guru.gameObject.SetActive(false);
                Destroy(Guru.gameObject);
                Guru = null;
            }
        }

        public void Hotfix()
        {
            var state = GameStateManager.Instance;
            if (state == null || (!state.InOutage && state.TechDebt < 20f)) return;
            FieldWork();
            state.NotifyPlayerActivity();
            if (state.InOutage)
            {
                state.TechDebt = Mathf.Max(0f, state.TechDebt - 45f);
                state.ProdStability = Mathf.Clamp(100f - state.TechDebt * 0.65f, 55f, 100f);
                state.RequestBanner(LocalizationDB.T(
                    "P1 закрыт. Прод в порядке. Снова платят по полной.",
                    "P1 resolved. Production is back up. Full payouts restored.",
                    "P1 故障已排除，生产环境已恢复。报酬已恢复全额。"), 3.2f);
            }
            else
            {
                state.TechDebt = Mathf.Max(0f, state.TechDebt - 25f);
                state.ProdStability = Mathf.Clamp(100f - state.TechDebt * 0.65f, 35f, 100f);
                state.RequestBanner(LocalizationDB.T(
                    "Профилактический хотфикс в Серверной: −25 Техдолга!",
                    "Preventive Server Room hotfix: −25 Tech Debt!"), 3.0f);
            }
            StudioAudioSystem.Instance?.PlaySfx("solder_zap");
        }
    }
}
