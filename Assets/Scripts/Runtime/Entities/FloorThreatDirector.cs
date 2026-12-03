using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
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
        private float _fieldSupport;
        [System.Serializable]
        public sealed class SavedThreats
        {
            public bool GuruDefeated;
            public int DefenseWaves;
            public float RaidCooldown, FieldSupport;
        }

        public SavedThreats CaptureState() => new SavedThreats { GuruDefeated = GuruDefeated,
            DefenseWaves = DefenseWaves, RaidCooldown = _raidCooldown, FieldSupport = _fieldSupport };

        public void RestoreState(SavedThreats saved)
        {
            _raid.Clear();
            Guru = null;
            GuruDefeated = saved?.GuruDefeated ?? false;
            DefenseWaves = Mathf.Clamp(saved?.DefenseWaves ?? 0, 0, 2);
            _raidCooldown = Mathf.Max(0f, saved?.RaidCooldown ?? 0f);
            _fieldSupport = Mathf.Max(0f, saved?.FieldSupport ?? 0f);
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
        private void OnDestroy() { if (Instance == this) Instance = null; }

        private void Update()
        {
            var state = GameStateManager.Instance;
            if (!state || state.CurrentScreen != GameScreen.Playing || state.IsFloor2Unlocked) return;
            float dt = Time.deltaTime;
            _fieldSupport = Mathf.Max(0f, _fieldSupport - dt);
            state.ProdStability = 100f;
            _raidCooldown = Mathf.Max(0, _raidCooldown - dt);
            if (state.SecurityLevel >= 45 && _raidCooldown == 0)
            {
                SpawnRaid(state.SecurityLevel >= 75 ? 3 : 2);
                _raidCooldown = 65;
            }
            if (state.ActiveContractIndex != 3) DefenseWaves = 0;
            else if (DefenseWaves == 0 || (DefenseWaves == 1 && state.DefenseElapsed >= 22))
            {
                SpawnRaid(2);
                DefenseWaves++;
            }
            if (state.EastUnlocked && !Guru && !GuruDefeated &&
                (state.CompletedContracts > 0 || state.TotalEarned >= 300))
            {
                Guru = Spawn("Гуру Табсора", 11, new Vector3(-15,0,7), true, false);
                state.RequestBanner(LocalizationDB.T(
                    "ГУРУ ТАБСОРА: Я СОБРАЛ СЕРВИС ЗА 2 ЧАСА НА ПРОМПТАХ! СЧЁТ ЗА ОБЛАКО — $50,000!",
                    "TABSOR GURU: I BUILT A SERVICE IN 2 HOURS WITH PROMPTS! MY CLOUD BILL IS $50,000!"), 6);
            }
        }

        private static VibeCoderNPC Spawn(string name, int species, Vector3 position, bool guru, bool security)
        {
            var npc = new GameObject(name).AddComponent<VibeCoderNPC>();
            npc.Initialize(species, position, guru, security);
            return npc;
        }

        private void SpawnRaid(int count)
        {
            for (int i=0;i<count;i++)
            {
                Transform door = i==0 && GameStateManager.Instance.WestUnlocked ? WestServiceDoor : ServiceDoor;
                Vector3 position=door.position+door.forward*1.3f+door.right*((i-.5f)*.65f);
                _raid.Add(Spawn("СБ: группа задержания",9,position,false,true));
            }
            GameStateManager.Instance.RequestBanner(LocalizationDB.T(
                "Служебный вход: рейд СБ! Отбейся или вызови Крышу [P].",
                "Service entrance: Security raid! Fight them off or call your Roof [P]."));
        }

        public void Defeated(VibeCoderNPC npc)
        {
            var state = GameStateManager.Instance;
            FieldWork();
            if (_raid.Remove(npc))
            {
                state.SecurityLevel = Mathf.Max(0, state.SecurityLevel - 20);
                state.AddCash(95, LocalizationDB.T("СБ обезврежен", "Security neutralized"));
            }
            else if (npc == Guru && !GuruDefeated)
            {
                GuruDefeated = true;
                state.HasElevatorKeycard = true;
                state.AddCash(450, LocalizationDB.T("Гуру повержен. Получен пропуск СБ!", "Guru defeated. Security keycard acquired!"));
            }
        }

        public void ClearRaid()
        {
            foreach (var guard in _raid)
                if (guard) { guard.gameObject.SetActive(false); Destroy(guard.gameObject); }
            _raid.Clear();
            _raidCooldown = 65;
        }

        public void Hotfix()
        {
            var state = GameStateManager.Instance;
            if (!state.InOutage) return;
            FieldWork();
            state.TechDebt = Mathf.Max(0, state.TechDebt - 35);
            state.ProdStability = Mathf.Min(100, state.ProdStability + 45);
            state.RequestBanner(LocalizationDB.T("Хотфикс установлен: −35 ТД, +45 ПРОД.", "Hotfix deployed: −35 TD, +45 PROD."));
            StudioAudioSystem.Instance?.PlaySfx("solder_zap");
        }
    }
}
