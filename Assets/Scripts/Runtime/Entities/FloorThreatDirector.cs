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
            int doorMask=(GameStateManager.Instance.WestUnlocked?1:0)+(GameStateManager.Instance.NorthUnlocked?2:0);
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
        private const float BreachWarningSeconds = .8f;
        private float _breachElapsed;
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
            ResetBreachWarning();
            _raid.Clear();
            Guru = null;
            GuruDefeated = saved?.GuruDefeated ?? false;
            DefenseWaves = Mathf.Clamp(saved?.DefenseWaves ?? 0, 0, 2);
            _raidCooldown = Mathf.Max(0f, saved?.RaidCooldown ?? 0f);
            _fieldSupport = Mathf.Max(0f, saved?.FieldSupport ?? 0f);
            _securityCashPaidThisFloor = Mathf.Max(0, saved?.SecurityCashPaid ?? 0);
        }

        public void RegisterRestoredActor(VibeCoderNPC npc)
        {
            if (npc.IsGuru) Guru = npc;
            if (npc.IsEnforcer) _raid.Add(npc);
        }
        public void FieldWork() => _fieldSupport = 45;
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

        private void Awake() => Instance = this;
        private void OnDisable() => ResetBreachWarning();
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            var state = GameStateManager.Instance;
            if (!state || state.CurrentScreen != GameScreen.Playing || state.IsFloor2Unlocked)
            {
                _serviceWarning.Hide();
                _westWarning.Hide();
                return;
            }
            float dt = Time.deltaTime;
            _fieldSupport = Mathf.Max(0f, _fieldSupport - dt);
            _raidCooldown = Mathf.Max(0, _raidCooldown - dt);
            if (state.ActiveContractIndex != 3) DefenseWaves = 0;
            bool securityDue = state.SecurityLevel >= 45 && _raidCooldown == 0;
            bool defenseDue = state.ActiveContractIndex == 3 &&
                (DefenseWaves == 0 || (DefenseWaves == 1 && state.DefenseElapsed >= 22));
            if (BreachReady(securityDue || defenseDue, state.WestUnlocked, dt))
            {
                if (securityDue)
                {
                    SpawnRaid(state.SecurityLevel >= 75 ? 3 : 2);
                    _raidCooldown = 65;
                }
                if (defenseDue)
                {
                    SpawnRaid(2);
                    DefenseWaves++;
                }
            }
            int players = EconomyProgressionConfig.GetPlayerCount();
            int guruCashThreshold = EconomyProgressionConfig.GetGuruSpawnCashThreshold(players);
            if (state.EastUnlocked && !Guru && !GuruDefeated &&
                (state.CompletedContracts >= EconomyProgressionConfig.GuruSpawnContractsRequired || state.TotalEarned >= guruCashThreshold))
            {
                Guru = Spawn("Гуру Табсора", 11, new Vector3(-15,0,7), true, false);
                state.RequestBanner(LocalizationDB.T(
                    "ГУРУ ТАБСОРА: Я СОБРАЛ СЕРВИС ЗА 2 ЧАСА НА ПРОМПТАХ! СЧЁТ ЗА ОБЛАКО — $50,000!",
                    "TABSOR GURU: I BUILT A SERVICE IN 2 HOURS WITH PROMPTS! MY CLOUD BILL IS $50,000!"), 6);
            }
        }

        private static bool IsSealed(Transform door) =>
            door && SynergyReactions.Instance && SynergyReactions.Instance.IsDoorWelded(door.gameObject);

        private bool BreachReady(bool raidDue, bool westUnlocked, float dt)
        {
            if (!raidDue)
            {
                if (_breachElapsed > 0f) ResetBreachWarning();
                return false;
            }
            if (dt <= 0f) return false;
            _breachElapsed += dt;
            if (_breachElapsed >= BreachWarningSeconds)
            {
                ResetBreachWarning();
                return true;
            }
            float progress = _breachElapsed / BreachWarningSeconds;
            ShowBreachWarning(_serviceWarning, ServiceDoor, progress);
            ShowBreachWarning(_westWarning, westUnlocked ? WestServiceDoor : null, progress);
            return false;
        }

        private void ShowBreachWarning(AttackWindupCue cue, Transform door, float progress)
        {
            if (!door || IsSealed(door))
            {
                cue.Hide();
                return;
            }
            // The light closes across the signed face, on the side the squad actually exits.
            Vector3 center = door.position + Vector3.up * 2.3f + door.forward * .23f;
            Vector3 halfWidth = door.right * Mathf.Lerp(.95f, .18f, progress);
            cue.Aim(transform, center - halfWidth, center + halfWidth, progress);
        }

        private void ResetBreachWarning()
        {
            _breachElapsed = 0f;
            _serviceWarning.Hide();
            _westWarning.Hide();
        }

        private static VibeCoderNPC Spawn(string name, int species, Vector3 position, bool guru, bool security)
        {
            var npc = new GameObject(name).AddComponent<VibeCoderNPC>();
            npc.Initialize(species, position, guru, security);
            if (guru || security)
            {
                float hpScale = EconomyProgressionConfig.GetEnemyHpScale();
                npc.MaxHealth *= hpScale;
                npc.Health = npc.MaxHealth;
            }
            return npc;
        }

        private void SpawnRaid(int count)
        {
            int players = EconomyProgressionConfig.GetPlayerCount();
            int scaledCount = Mathf.Clamp(Mathf.RoundToInt(count * EconomyProgressionConfig.GetSpawnScale(players)), count, 6);
            int spawned = 0;
            int blockedByWeld = 0;
            for (int i = 0; i < scaledCount; i++)
            {
                Transform door = i == 0 && GameStateManager.Instance.WestUnlocked ? WestServiceDoor : ServiceDoor;
                if (IsSealed(door))
                {
                    Transform altDoor = door == WestServiceDoor ? ServiceDoor : (GameStateManager.Instance.WestUnlocked ? WestServiceDoor : null);
                    if (altDoor != null && !IsSealed(altDoor))
                    {
                        door = altDoor;
                    }
                    else
                    {
                        blockedByWeld++;
                        continue;
                    }
                }
                if (door == null) continue;
                Vector3 position = door.position + door.forward * 1.3f + door.right * ((i - (scaledCount - 1) * 0.5f) * 0.65f);
                _raid.Add(Spawn("СБ: группа задержания", 9, position, false, true));
                spawned++;
            }

            if (spawned == 0 && blockedByWeld > 0)
            {
                _raidCooldown = Mathf.Max(_raidCooldown, 12f);
                GameStateManager.Instance.RequestBanner(LocalizationDB.T(
                    "Пайка шлюза: дверь СБ заварена — рейд задержан!",
                    "Airlock welded: SEC door sealed — raid delayed!"), 3.2f);
                return;
            }

            if (blockedByWeld > 0)
            {
                GameStateManager.Instance.RequestBanner(LocalizationDB.T(
                    "Пайка шлюза задержала часть рейда СБ! Отбейся или вызови Крышу [P].",
                    "Welded door blocked part of the SEC raid! Fight them off or call your Roof [P]."), 3.2f);
            }
            else if (spawned > 0)
            {
                GameStateManager.Instance.RequestBanner(LocalizationDB.T(
                    "Служебный вход: рейд СБ! Отбейся или вызови Крышу [P].",
                    "Service entrance: Security raid! Fight them off or call your Roof [P]."));
            }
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
                state.AddCash(bonus, LocalizationDB.FormatT(
                    "Гуру повержен! Чип доступа СБ: ключ-карта у Вероники теперь ${0}!",
                    "Guru defeated! Access Chip: Keycard at Veronika's is now ${0}!",
                    state.CurrentKeycardPrice));
            }
        }

        public void ClearRaid()
        {
            ResetBreachWarning();
            foreach (var guard in _raid)
                if (guard) { guard.gameObject.SetActive(false); Destroy(guard.gameObject); }
            _raid.Clear();
            _raidCooldown = 65;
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
                    "Хотфикс P1 установлен в Серверной: −45 Техдолга, прод восстановлен!",
                    "P1 Hotfix deployed in Server Room: −45 Tech Debt, prod restored!"), 3.2f);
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
