using System;
using System.Collections;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Clean reusable interactive station component for Floor 1 landmarks:
    /// Bug-Tracker Terminal, Espresso Machine, Wi-Fi lure dock, Water Coolers (kick -> electrified puddle!),
    /// Open-Space Galley Desks (seat captured coders!), Arsenal Counter, Contract Board, and North Elevator.
    /// </summary>
    public sealed class InteractableStation : MonoBehaviour, IInteractable, IElectrifiable
    {
        public StationKind Kind;
        public bool IsOccupied;
        public bool IsEmpty;
        public float ElectrifiedTimer;

        private GameObject _puddleObj;
        private VolumetricLightningVFX _puddleLightning;
        private enum RackStatus { Nominal, NeedsService, Outage }
        private const float RackServiceThreshold = 20f;
        private const float RackRelief = 30f;
        private RackStatus _rackStatus;
        private List<(MeshRenderer renderer, int index)> _lamps;
        private MaterialPropertyBlock _lampBlock;
        private float _nextLamp;
        private GameObject[] _rackLegend;

        internal void BindRackLegend(GameObject nominal, GameObject service, GameObject outage)
        {
            _rackLegend = new[] { nominal, service, outage };
            ShowRackLegend();
        }

        private void ShowRackLegend()
        {
            if (_rackLegend == null) return;
            for (int i = 0; i < _rackLegend.Length; ++i)
                if (_rackLegend[i]) _rackLegend[i].SetActive(i == (int)_rackStatus);
        }

        private static readonly List<InteractableStation> Stations = new();
        private static InteractableStation _highlighted;
        private BoxCollider _footprint;
        private LineRenderer _proximityRing;

        private void OnEnable()
        {
            _footprint = GetComponent<BoxCollider>();
            Stations.Add(this);
        }

        private void OnDisable()
        {
            Stations.Remove(this);
            if (_proximityRing) _proximityRing.enabled = false;
            if (_highlighted == this) _highlighted = null;
        }

        private void OnDestroy()
        {
            if (_proximityRing) Destroy(_proximityRing.gameObject);
        }

        private bool? _signalActive;

        private void RefreshWifiSignal()
        {
            var game = GameStateManager.Instance;
            bool live = game && game.FreeWifiBaitActive && game.ActiveBaitOrigin == WifiBaitOrigin.Desk;
            if (_signalActive == live) return;
            _signalActive = live;
            // Keep the small radio legible before activation without a floating marker.
            var display = GetComponent<MeshRenderer>();
            if (!display) return;
            var materials = display.sharedMaterials;
            int signal = Array.FindIndex(materials, m => m && m.name.StartsWith("Signal", StringComparison.Ordinal));
            if (signal < 0) return;
            var block = new MaterialPropertyBlock();
            display.GetPropertyBlock(block, signal);
            var color = live ? new Color(.13f, 1f, .85f) : new Color(1f, .45f, .09f);
            block.SetColor("baseColorFactor", color);
            block.SetColor("emissiveFactor", color * (live ? 2.4f : .7f));
            display.SetPropertyBlock(block, signal);
        }

        private void LateUpdate()
        {
            if (Kind == StationKind.MacBookBaitDesk) RefreshWifiSignal();
            // Pick once after the player's interaction ray. Adjacent desks never stack their rings.
            if (Stations[0] != this) return;
            var player = Player.PlayerFPSController.Instance;
            var station = FindHighlight(player, out float strength);
            if (_highlighted != station)
            {
                if (_highlighted && _highlighted._proximityRing) _highlighted._proximityRing.enabled = false;
                _highlighted = station;
            }
            if (station && station.Kind != StationKind.MacBookBaitDesk) station.ShowRing(strength, ReferenceEquals(player.CurrentInteractable, station));
        }

        private static InteractableStation FindHighlight(Player.PlayerFPSController player, out float strength)
        {
            strength = 1f;
            var state = GameStateManager.Instance;
            if (!player || !player.isActiveAndEnabled || !player.PlayerCamera || player.IsDowned ||
                !state || state.CurrentScreen != GameScreen.Playing || CampaignLiftTransition.IsActive ||
                DeveloperConsoleController.IsOpen) return null;

            // An actual interaction target always wins, including non-stations (no competing cue).
            if (player.CurrentInteractable != null)
                return player.CurrentInteractable is InteractableStation aimed && aimed.CanInteract() ? aimed : null;

            Transform eye = player.PlayerCamera.transform;
            float range = player.InteractDistance;
            float closest = range;
            InteractableStation best = null;
            foreach (var station in Stations)
            {
                if (!station._footprint || !station._footprint.enabled || !station.CanInteract()) continue;
                Vector3 toEdge = station._footprint.ClosestPoint(eye.position) - eye.position;
                float distance = toEdge.magnitude;
                if (distance >= closest || Vector3.Dot(eye.forward, toEdge) <= .45f * distance) continue;
                if (player.WorldRay(new Ray(eye.position, toEdge), distance + .03f, out var hit, QueryTriggerInteraction.Ignore)
                    && !hit.transform.IsChildOf(station.transform)) continue;
                closest = distance;
                best = station;
            }
            strength = 1f - Mathf.InverseLerp(range * .45f, range, closest);
            return best;
        }

        private bool OnDispenserBase => Kind == StationKind.WaterCooler && gameObject.scene.name == "Floor1_Entropic";

        private void ShowRing(float strength, bool focused)
        {
            if (!_proximityRing) CreateRing();
            _proximityRing.enabled = true;
            // A quiet bronze inlay on approach, warm ivory only when the E prompt actually targets it.
            Color ink = focused ? new Color(1f, .85f, .58f, .88f) : new Color(.82f, .60f, .32f, .52f * strength);
            _proximityRing.startColor = _proximityRing.endColor = ink;
            _proximityRing.widthMultiplier = OnDispenserBase ? (focused ? .021f : .016f) : (focused ? .043f : .03f);
        }

        private void CreateRing()
        {
            var ring = new GameObject("Station proximity ring").AddComponent<LineRenderer>();
            ring.transform.SetParent(transform, false);
            Vector3 center = _footprint ? transform.TransformPoint(_footprint.center) : transform.position;
            // The lobby carpet tops out at .025 m; the cabin's raised stone and brass reach .123 m.
            bool insideCabin = Kind == StationKind.NorthElevatorCabinEscape;
            center.y = insideCabin ? .131f : .042f;
            Vector3 size = _footprint ? Vector3.Scale(_footprint.size, transform.lossyScale) : Vector3.one;
            float width = Mathf.Max(.48f, Mathf.Abs(size.x) * .5f + .18f);
            float depth = Mathf.Max(.48f, Mathf.Abs(size.z) * .5f + .18f);
            // The water station's rubber foot is only 416 by 404 mm. The
            // general interaction border used to light the neighbouring
            // returns as well, and disappeared behind the wall.
            if (OnDispenserBase)
            {
                width = .242f;
                depth = .267f;
                center.y = .011f;
            }
            if (Kind == StationKind.NorthElevatorPanel) center.z -= depth;
            if (insideCabin) center.z += depth + .64f;
            Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            ring.transform.SetPositionAndRotation(center, yaw * Quaternion.Euler(90f, 0f, 0f));
            ring.alignment = LineAlignment.TransformZ;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.sharedMaterial = AttackWindupCue.Material;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
            // Four rounded corners with straight runs between them; wide counters keep their footprint.
            const int cornerSteps = 8;
            ring.positionCount = 4 * (cornerSteps + 1);
            float radius = OnDispenserBase ? .067f : Mathf.Min(width, depth) * .70f;
            for (int corner = 0; corner < 4; corner++)
            {
                float x = corner == 0 || corner == 3 ? width - radius : radius - width;
                float z = corner < 2 ? depth - radius : radius - depth;
                for (int step = 0; step <= cornerSteps; step++)
                {
                    float angle = (corner + step / (float)cornerSteps) * (.5f * Mathf.PI);
                    Vector3 offset = new Vector3(x + radius * Mathf.Cos(angle), 0f, z + radius * Mathf.Sin(angle));
                    ring.SetPosition(corner * (cornerSteps + 1) + step, ring.transform.InverseTransformPoint(center + yaw * offset));
                }
            }
            _proximityRing = ring;
        }

        private void UpdateRackLights(GameStateManager state)
        {
            RackStatus status = state.InOutage ? RackStatus.Outage :
                state.TechDebt >= RackServiceThreshold ? RackStatus.NeedsService : RackStatus.Nominal;
            if (status == _rackStatus && (status != RackStatus.Outage || Time.time < _nextLamp)) return;
            if (status != _rackStatus)
            {
                _rackStatus = status;
                ShowRackLegend();
            }
            if (_lamps == null)
            {
                // Touch only the green status lamps, not the LCD, legend or traffic lights.
                _lamps = new List<(MeshRenderer, int)>();
                _lampBlock = new MaterialPropertyBlock();
                foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
                {
                    var materials = renderer.sharedMaterials;
                    for (int i = 0; i < materials.Length; i++)
                        if (materials[i] && materials[i].name.StartsWith("LedGreen", StringComparison.Ordinal))
                            _lamps.Add((renderer, i));
                }
            }
            _nextLamp = Time.time + .04f;
            var tint = status == RackStatus.Outage
                ? new Color(2.4f, .12f, .02f) * (1.45f + Mathf.Cos(Time.time * 4.1f))
                : new Color(1.6f, .72f, .06f);
            _lampBlock.SetColor("emissiveFactor", tint);
            _lampBlock.SetColor("_EmissionColor", tint);
            foreach (var lamp in _lamps)
                if (lamp.renderer) lamp.renderer.SetPropertyBlock(status == RackStatus.Nominal ? null : _lampBlock, lamp.index);
        }

        [Serializable]
        public sealed class SavedStation
        {
            public string Key;
            public bool Occupied, Empty;
            public float Electrified;
            public Vector3 Position, PuddlePosition;
            public Quaternion Rotation;
        }

        // Playable desks have their own fixed chair. +Z points from the keyboard to the screens.
        public const string WorkSeat = "WorkSeat";
        public const float SeatDepth = .74f;
        public Vector3 SeatPosition => transform.Find(WorkSeat) is Transform seat
            ? seat.position : transform.TransformPoint(Vector3.back * SeatDepth);

        internal static bool AtWifiDesk(Vector3 point)
        {
            foreach (var station in Stations)
            {
                if (!station || station.Kind != StationKind.MacBookBaitDesk) continue;
                var offset = station.transform.position - point;
                if (offset.x * offset.x + offset.z * offset.z < .0001f) return true;
            }
            return false;
        }

        internal static void ClearTeamSeats()
        {
            foreach (var station in Stations)
                if (station && station.Kind == StationKind.GalleyWorkstation)
                    station.IsOccupied = false;
        }

        private string _teamSeatKey;
        internal static void BindTeamSeat(VibeCoderNPC actor, Vector3 position)
        {
            // Use the packet position, not the interpolated guest transform.
            var desk = ResolveDesk(null, position);
            if (!desk || desk.IsOccupied) return;
            desk.IsOccupied = true;
            actor.DeskKey = desk._teamSeatKey ??= desk.SaveKey;
        }

        internal static bool HasVacantDesk
        {
            get
            {
                foreach (var station in Stations)
                    if (station && station.Kind == StationKind.GalleyWorkstation && !station.IsOccupied)
                        return true;
                return false;
            }
        }

        internal void SeatCoder(VibeCoderNPC coder, float remaining = 0f, bool distracted = false)
        {
            IsOccupied = true;
            coder.SeatAtWorkstation(SeatPosition, transform.rotation, remaining, distracted);
            coder.DeskKey = SaveKey;
        }

        internal static InteractableStation ResolveDesk(string key, Vector3 position)
        {
            foreach (var station in Stations)
            {
                if (!station || station.Kind != StationKind.GalleyWorkstation) continue;
                if (!string.IsNullOrEmpty(key))
                {
                    if (station.SaveKey == key) return station;
                    continue;
                }
                // Earlier versions stored only the world position, on the wrong side of the screens.
                var t = station.transform;
                var legacy = t.position + t.forward * 1.05f;
                if ((legacy - position).sqrMagnitude < .01f ||
                    (station.SeatPosition - position).sqrMagnitude < .01f) return station;
            }
            return null;
        }

        public string SaveKey
        {
            get
            {
                string key = "";
                for (Transform node = transform; node != null; node = node.parent)
                    key = node.name + "/" + key;
                return key;
            }
        }

        public SavedStation CaptureState() => new SavedStation { Key = SaveKey, Occupied = IsOccupied,
            Empty = IsEmpty, Electrified = ElectrifiedTimer, Position = transform.position,
            Rotation = transform.rotation, PuddlePosition = _puddleObj ? _puddleObj.transform.position : transform.position };

        public void RestoreState(SavedStation saved)
        {
            IsOccupied = saved.Occupied;
            IsEmpty = saved.Empty;
            // Layout belongs to the loaded scene, not an earlier version of the office.
            // Only a tipped cooler changes pose as part of gameplay.
            if (Kind == StationKind.WaterCooler && IsEmpty)
            {
                transform.SetPositionAndRotation(saved.Position, saved.Rotation);
                CreatePuddle(saved.PuddlePosition);
                ElectrifiedTimer = Mathf.Max(0f, saved.Electrified);
                if (ElectrifiedTimer > 0f && _puddleObj)
                    _puddleLightning = VolumetricLightningVFX.AttachContinuousArc(_puddleObj.transform,
                        new Vector3(-.28f, 0f, -.10f), new Vector3(.28f, 0f, -.10f), .10f, 3);
            }
        }

        private void Update()
        {
            if (Kind == StationKind.ServerRack && GameStateManager.Instance)
                UpdateRackLights(GameStateManager.Instance);
            if (ElectrifiedTimer > 0f)
            {
                ElectrifiedTimer -= Time.deltaTime;
                if (ElectrifiedTimer <= 0f && _puddleLightning != null)
                {
                    Destroy(_puddleLightning.gameObject);
                    _puddleLightning = null;
                }
            }
        }

        internal const int SeatingBonus = 75;

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            if (!isActiveAndEnabled || gsm == null || gsm.CurrentScreen != GameScreen.Playing) return false;
            if (Kind == StationKind.WaterCooler && IsEmpty) return false;
            // Do not invite a second E while teaching the retreat. A player who
            // used their portable stock can still refill it immediately.
            if (Kind == StationKind.MacBookBaitDesk && gsm.TeachingDeskCatch &&
                gsm.FreeWifiBaitTimer > 10f && gsm.BaitStock >= 2) return false;
            if (Kind == StationKind.GalleyWorkstation && IsOccupied) return false;
            if (Kind == StationKind.NorthElevatorCabinEscape)
            {
                var boss = ElevatorBossController.Instance;
                var player = Player.PlayerFPSController.Instance;
                if (GameSaveSystem.HostOwnsCheckpoint || CampaignLiftTransition.IsActive || GameSaveSystem.IsLoadPending)
                    return false;
                if (gsm.IsFloor2Unlocked && gsm.Verdict != AgentVerdict.Pending)
                    return player && InsideNorthCabin(player.transform.position);
                return gsm.Verdict == AgentVerdict.Pending && boss && player &&
                    (boss.IsDefeated || boss.CabinEscapeWindowOpen) && InsideNorthCabin(player.transform.position);
            }
            return (uint)Kind <= (uint)StationKind.ServerRack;
        }

        public static bool InsideNorthCabin(Vector3 position) =>
            position.z > -8.4f && position.z < -4f && Mathf.Abs(position.x) < 4.1f;

        public string GetPromptText()
        {
            if (!CanInteract()) return string.Empty;
            var gsm = GameStateManager.Instance;
            var director = FloorThreatDirector.Instance;
            if (gsm && !gsm.InOutage && director && director.CanCommission(this) && (Kind != StationKind.BugTerminal || gsm.PocketFrogCount == 0))
                return LocalizationDB.T("[E] Подтвердить контрольную сумму линии лифта", "[E] Confirm elevator line checksum");
            return Kind switch
            {
                StationKind.BugTerminal when gsm != null && gsm.InOutage => LocalizationDB.T("[E] P1: установить хотфикс", "[E] P1: deploy hotfix"),
                StationKind.ServerRack when gsm != null && gsm.InOutage => LocalizationDB.T("[E] Поставить хотфикс", "[E] Deploy hotfix", "[E] 部署热修复"),
                StationKind.ServerRack when gsm != null && gsm.TechDebt >= RackServiceThreshold => string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    LocalizationDB.T("[E] Снизить техдолг с {0}% до {1:0.#}%", "[E] Cut tech debt from {0}% to {1:0.#}%", "[E] 将技术债务从 {0}% 降至 {1:0.#}%"),
                    gsm.DebtReadout, GameStateManager.ReadDebt(gsm.TechDebt - RackRelief)),
                StationKind.ServerRack => LocalizationDB.T("[E] Серверная: всё в норме (проверить статус)", "[E] Server Room: all systems nominal (check status)"),
                StationKind.BugTerminal => TrackerPrompt(gsm),
                StationKind.CoffeeMachine => LocalizationDB.T("[E] Заварить эспрессо (полный запас)", "[E] Brew Espresso (full refill)"),
                StationKind.MacBookBaitDesk when gsm && gsm.FreeWifiBaitActive && gsm.ActiveBaitOrigin == WifiBaitOrigin.Desk =>
                    LocalizationDB.T("[E] Продлить Wi-Fi", "[E] Extend Wi-Fi", "[E] 延长 Wi-Fi 时间"),
                StationKind.MacBookBaitDesk => LocalizationDB.T("[E] Включить Wi-Fi и взять приманки", "[E] Enable Wi-Fi and collect bait", "[E] 开启 Wi-Fi 并领取诱饵"),
                StationKind.WaterCooler => LocalizationDB.T("[E] Опрокинуть кулер", "[E] Tip over the water cooler", "[E] 推倒饮水机"),
                StationKind.GalleyWorkstation when gsm.CarriedCoder is VibeCoderNPC && Narrative.HireRelay.Guest(gsm) =>
                    Narrative.HireRelay.Prompt(gsm, false),
                StationKind.GalleyWorkstation => (gsm.CarriedCoder as VibeCoderNPC) != null
                    ? string.Format(LocalizationDB.T("[E] Посадить за стол: +${0}, +10% к выплатам, растёт техдолг", "[E] Seat coder: +${0}, +10% payouts, tech debt rises", "[E] 安排就座：+${0}，报酬 +10%，技术债务增加"), SeatingBonus)
                    : LocalizationDB.T("[E] Свободное место в Опенспейсе (принеси кадра)", "[E] Empty Open-Space Desk (bring a coder)", "[E] 空闲工位（带程序员来）"),
                StationKind.ArsenalCounter => LocalizationDB.T("[E] Открыть Арсенал Вероники", "[E] Open Veronika's Arsenal"),
                StationKind.ContractBoard when gsm && gsm.UnclaimedTicket =>
                    string.Format(LocalizationDB.T("[E] Контракты и заявка 17. За сверку +${0}",
                        "[E] Contracts and ticket 17. +${0} for the audit", "[E] 合约和工单 17。核对报酬 +${0}"),
                        Narrative.TicketSeventeen.Fee),
                StationKind.ContractBoard => LocalizationDB.T("[E] Доска контрактов этажа", "[E] Floor Contract Board"),
                StationKind.NorthElevatorPanel => gsm != null && FloorFixtureState.IsLiftReady(gsm)
                    ? LocalizationDB.T("[E] Панель Северного лифта (исправна)", "[E] North Elevator Panel (repaired)")
                    : (gsm != null && !gsm.HasSolderingIron
                        ? LocalizationDB.T("[E] Щиток Северного лифта (нужен Паяльник 90-х)", "[E] North Elevator Panel (need 90s Soldering Iron)")
                        : (gsm != null && !gsm.HasElevatorKeycard
                            ? LocalizationDB.T("[E] Щиток Северного лифта (нужен Пропуск СБ)", "[E] North Elevator Panel (need Security Keycard)")
                            : Narrative.TicketSeventeen.Pending(gsm)
                                ? LocalizationDB.T("[E] Чинить щиток. $250 за заявку 17 — до починки",
                                    "[E] Fix the panel. Claim $250 for ticket 17 before repairs finish", "[E] 修配电板。修好前可交 17 号工单领取 $250")
                                : LocalizationDB.T("[E] Перепаять щиток Северного лифта", "[E] Solder North Elevator Panel"))),
                StationKind.NorthElevatorCabinEscape => gsm != null && gsm.Verdict != AgentVerdict.Pending
                    ? LocalizationDB.T("[E] Подняться на этаж 2", "[E] Ride to floor 2")
                    : LocalizationDB.T("[E] Захлопнуть двери — ПРОРЫВ НА 2-Й ЭТАЖ!", "[E] Slam Doors — BREAKOUT TO FLOOR 2!"),
                _ => string.Empty
            };
        }

        // The duty phone is local to this tracker. Don't take over Veronika's
        // subtitle queue, award a frog or introduce a new step in the tutorial.
        private float _phoneUntil;
        private int _calls;

        private static bool OnDuty(GameStateManager game, BugFrogManager frogs) =>
            game.CurrentFloor == 1 && !game.HasUsedTracker && game.Onboarding < OnboardingStep.BuyNet &&
            game.PocketFrogCount == 0 && frogs && frogs.HasDeskFrog;

        private static bool ListeningToHR(GameStateManager game) =>
            game.CurrentFloor == 1 && VeronikaBoothController.Instance && VeronikaBoothController.Instance.ExplainingLift;

        private bool TryDutyCall(GameStateManager game)
        {
            var frogs = BugFrogManager.Instance;
            if (!OnDuty(game, frogs)) return ListeningToHR(game);
            if (Time.time < _phoneUntil) return true;
            _calls = _calls == 1 ? 2 : 1;
            _phoneUntil = Time.time + 2.8f;
            StartCoroutine(AnswerFromCounter(frogs.DeskFrog, _calls));
            return true;
        }

        private IEnumerator AnswerFromCounter(BugFrogNPC frog, int hops)
        {
            // Give the player time to turn towards the counter. The senior
            // operator is the very same wind-up frog, just working twice as hard.
            for (int i = 0; i < hops; i++)
            {
                yield return new WaitForSeconds(i == 0 ? .50f : 1.08f);
                var game = GameStateManager.Instance;
                var frogs = BugFrogManager.Instance;
                if (!game || game.CurrentScreen != GameScreen.Playing || game.InOutage ||
                    !OnDuty(game, frogs) || !frog || !frog.isActiveAndEnabled || frogs.DeskFrog != frog) yield break;
                frog.WindUp();
            }
        }

        private string TrackerPrompt(GameStateManager game)
        {
            if (game.PocketFrogCount > 0)
                return string.Format(LocalizationDB.T("[E] Жабычи: {0}. Сдать за ${1}",
                    "[E] Bug-frogs: {0}. Turn in for ${1}", "[E] 提交 {0} 只漏洞蛙，领取 ${1}"),
                    game.PocketFrogCount, game.PocketFrogPayout);
            var frogs = BugFrogManager.Instance;
            if (OnDuty(game, frogs))
            {
                if (Time.time < _phoneUntil)
                    return _calls == 1
                        ? LocalizationDB.T("Петрович: Живой оператор есть?\nЖабыч на стойке Вероники: Ква.",
                            "Petrovich: Can I speak to a real person?\nFrog on the HR counter: Ribbit.",
                            "彼得罗维奇：有人工客服吗？\n前台的漏洞蛙：呱。")
                        : LocalizationDB.T("Петрович: А старшего можно?\nТот же жабыч: КВА-КВА!",
                            "Petrovich: Can I get your supervisor?\nSame frog: RIBBIT RIBBIT!",
                            "彼得罗维奇：能转接主管吗？\n还是那只蛙：呱呱！");
                return _calls == 1
                    ? LocalizationDB.T("[E] Попросить старшего", "[E] Ask for a supervisor", "[E] 转接主管")
                    : string.Format(LocalizationDB.T("[E] Вызвать дежурного. Жабычи на этаже: {0}",
                        "[E] Call support. Bug-frogs on this floor: {0}", "[E] 呼叫客服。本层剩余漏洞蛙：{0} 只"), frogs.UncaughtOnFloor);
            }
            if (ListeningToHR(game))
                return LocalizationDB.T("В кармане пусто. Вероника ещё на связи.",
                    "Pockets empty. Veronika’s still on the line.", "口袋空空。维罗妮卡还在线。");
            if (!frogs) return LocalizationDB.T("[E] Баг-трекер", "[E] Bug Tracker", "[E] 漏洞追踪器");
            if (game.Onboarding == OnboardingStep.BuyNet && !game.WestUnlocked)
                return LocalizationDB.T("[E] Улов сдан. Что дальше?", "[E] Catch deposited. What next?", "[E] 已提交。下一步？");
            int left = frogs.UncaughtOnFloor;
            return left == 0
                ? LocalizationDB.T("[E] Все жабычи сданы. Что дальше?", "[E] All bug-frogs turned in. What's next?", "[E] 漏洞蛙已全部提交。下一步？")
                : string.Format(LocalizationDB.T("[E] Жабычи на этаже: {0}", "[E] Bug-frogs on this floor: {0}",
                    "[E] 本层剩余漏洞蛙：{0} 只"), left);
        }

        internal bool CanService(GameStateManager game)
        {
            if (game.CurrentFloor != 1 || (Kind != StationKind.ServerRack && Kind != StationKind.BugTerminal)) return false;
            if (game.InOutage) return true;
            return Kind == StationKind.ServerRack && game.TechDebt >= RackServiceThreshold &&
                (!FloorThreatDirector.Instance || !FloorThreatDirector.Instance.CanCommission(this));
        }

        public void Interact(GameObject interactor)
        {
            var gsm = GameStateManager.Instance;
            if (!CanInteract()) return;
            if (CanService(gsm))
            {
                if (Coop.CoopWorldSync.MirrorsVitals)
                {
                    Coop.LanCoopSession.Instance.RequestService(this, gsm.InOutage, Coop.CoopWorldSync.Instance.ObservedWorld);
                    return;
                }
                Coop.CoopWorldSync.Instance?.MarkService();
            }

            switch (Kind)
            {
                case StationKind.BugTerminal:
                    if (gsm.InOutage) ApplyP1Hotfix(gsm);
                    else if (gsm.DepositPocketFrogs() > 0)
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.75f);
                    else if (FloorThreatDirector.Instance != null && FloorThreatDirector.Instance.CanCommission(this))
                        FloorThreatDirector.Instance.Commission(this);
                    else if (TryDutyCall(gsm)) break;
                    else if (gsm.Onboarding <= OnboardingStep.BuyNet ||
                        (BugFrogManager.Instance && BugFrogManager.Instance.UncaughtOnFloor == 0))
                        gsm.RequestBanner(gsm.GetCurrentObjectiveText(), 4f);
                    else
                        gsm.RequestBanner(LocalizationDB.T("Ищи жабычей у вентиляции возле ресепшена.",
                            "Look for bug-frogs by the vents near reception.", "在前台附近的通风口寻找漏洞蛙。"), 3f);
                    break;

                case StationKind.ServerRack:
                    if (gsm.InOutage)
                    {
                        ApplyP1Hotfix(gsm);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 12, new Color(0.28f, 0.92f, 1f));
                    }
                    else if (FloorThreatDirector.Instance != null && FloorThreatDirector.Instance.CanCommission(this))
                    {
                        FloorThreatDirector.Instance.Commission(this);
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.9f, 1.15f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 10, new Color(0.28f, 0.92f, 1f));
                    }
                    else if (gsm.TechDebt >= RackServiceThreshold)
                    {
                        gsm.NotifyPlayerActivity();
                        gsm.TechDebt = Mathf.Max(0f, gsm.TechDebt - RackRelief);
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.82f, 1.08f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 10, new Color(0.28f, 0.92f, 1f));
                        gsm.RequestBanner(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            LocalizationDB.T("После обслуживания техдолг: {0:0.#}%.",
                                "Tech debt after maintenance: {0:0.#}%.", "维护后的技术债务：{0:0.#}%。"),
                            gsm.DebtReadout), 2.6f);
                    }
                    else
                    {
                        gsm.NotifyPlayerActivity();
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.22f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 7, new Color(0.28f, 0.96f, 0.55f));
                        gsm.RequestBanner(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                            LocalizationDB.T("Серверная в норме. Стабильность: {0}%, техдолг: {1:0.#}%.",
                                "Systems nominal. Stability: {0}%, tech debt: {1:0.#}%.", "机房运行正常。稳定性：{0}%，技术债务：{1:0.#}%。"),
                            Mathf.RoundToInt(gsm.ProdStability), gsm.DebtReadout), 2.4f);
                    }
                    break;

                case StationKind.CoffeeMachine:
                    gsm.CoffeeCharges = gsm.MaxCoffeeCharges;
                    var player = Player.PlayerFPSController.Instance;
                    if (player != null) player.Health = player.MaxHealth;
                    StudioAudioSystem.Instance?.PlaySfx("coffee_sip", 0.9f);
                    gsm.RequestBanner(LocalizationDB.T("Двойной эспрессо готов! Здоровье и запас кофе восстановлены.", "Double espresso ready! Health & coffee refilled."), 2.6f);
                    if (gsm.Onboarding == OnboardingStep.HealAtCoffee) gsm.AdvanceOnboarding(OnboardingStep.CaptureFirstCoder);
                    break;

                case StationKind.MacBookBaitDesk:
                    gsm.ActiveBaitOrigin = WifiBaitOrigin.Desk;
                    gsm.ActiveBaitPosition = new Vector3(transform.position.x, 0f, transform.position.z);
                    gsm.FreeWifiBaitActive = true;
                    gsm.FreeWifiBaitTimer = 35f;
                    gsm.BaitStock = Mathf.Max(gsm.BaitStock, 2);
                    Narrative.HiringNotice.TryPost(gsm);
                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.2f);
                    if (gsm.Onboarding == OnboardingStep.ActivateBait) gsm.AdvanceOnboarding(OnboardingStep.StunAndHeal);
                    break;

                case StationKind.WaterCooler:
                    SpillCooler();
                    break;

                case StationKind.GalleyWorkstation:
                    var coder = gsm.CarriedCoder as VibeCoderNPC;
                    if (coder)
                    {
                        if (Narrative.HireRelay.Guest(gsm))
                        {
                            Narrative.HireRelay.Mark(gsm, SeatPosition + Vector3.up * .55f, false);
                            break;
                        }
                        gsm.CarriedCoder = null;
                        SeatCoder(coder);
                        gsm.SeatedCodersCount++;
                        gsm.OnCoderHandled(coder.Species, false);
                        gsm.AddCash(SeatingBonus, LocalizationDB.FormatT("Кадр в Опенспейсе (+10% к выплатам, всего +{0}%)", "Coder seated in Open-Space (+10% payouts, total +{0}%)", gsm.SeatedCodersCount * 10));
                        Narrative.HiringNotice.AtDesk(gsm, coder);
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.8f);
                        if (gsm.Onboarding == OnboardingStep.SeatFirstGalley) gsm.AdvanceOnboarding(OnboardingStep.Done);
                    }
                    else
                    {
                        gsm.RequestBanner(LocalizationDB.T("Поймай кодера сачком и принеси сюда.", "Catch a coder with the net and bring them here.", "用捕网抓住程序员，带到这里。"), 2.5f);
                    }
                    break;

                case StationKind.ArsenalCounter:
                    gsm.SetScreen(GameScreen.Shop);
                    break;

                case StationKind.ContractBoard:
                    gsm.SetScreen(GameScreen.Contracts);
                    break;

                case StationKind.NorthElevatorPanel:
                    if (FloorFixtureState.IsLiftReady(gsm))
                    {
                        gsm.RequestBanner(LocalizationDB.T("Щиток Северного лифта уже перепаян!", "North Elevator panel is already repaired!"), 2.4f);
                        return;
                    }
                    if (!gsm.HasSolderingIron)
                    {
                        gsm.RequestBanner(LocalizationDB.T("Нужен Паяльник 90-х ($90 у Вероники)!", "Need the 90s Soldering Iron ($90 at Veronika's)!"), 3.0f);
                        return;
                    }
                    if (!gsm.HasElevatorKeycard)
                    {
                        gsm.RequestBanner(LocalizationDB.FormatT(
                            "Нужна Ключ-карта СБ (${0} у Вероники; Чип Гуру даёт скидку 50%)!",
                            "Need the Security Keycard (${0} at Veronika's; Guru Chip gives 50% off)!",
                            gsm.CurrentKeycardPrice), 3.0f);
                        return;
                    }
                    gsm.SetScreen(GameScreen.SolderingMinigame);
                    break;

                case StationKind.NorthElevatorCabinEscape:
                    if (gsm.Verdict != AgentVerdict.Pending) CampaignLiftTransition.TryBegin(2);
                    else ElevatorBossController.Instance?.TriggerCleverElevatorEscape();
                    break;
            }
        }

        private Vector3 SpillDirection()
        {
            Vector3 spillDir = transform.forward;
            spillDir.y = 0f;
            if (spillDir.sqrMagnitude < 0.001f) spillDir = Vector3.forward;
            spillDir.Normalize();
            return spillDir;
        }

        private Vector3 SpillPoint(Vector3 direction) =>
            new Vector3(transform.position.x, 0f, transform.position.z) + direction * 1.15f;

        private (Vector3 position, Quaternion rotation) TippedPose(Vector3 direction) =>
            (new Vector3(transform.position.x + direction.x * .26f, .28f, transform.position.z + direction.z * .26f),
                transform.rotation * Quaternion.Euler(78f, 0f, 0f));

        internal void RestoreTeamSpill()
        {
            if (Kind != StationKind.WaterCooler || IsEmpty) return;
            var direction = SpillDirection();
            var point = SpillPoint(direction);
            var (position, rotation) = TippedPose(direction);
            IsEmpty = true;
            transform.SetPositionAndRotation(position, rotation);
            CreatePuddle(point);
        }

        private void SpillCooler()
        {
            if (IsEmpty) return;
            IsEmpty = true;
            Vector3 spillDir = SpillDirection();
            Vector3 floorPos = SpillPoint(spillDir);
            CreatePuddle(floorPos);
            CombatJuiceVFX.Instance?.SpawnWaterSplash(transform.position + Vector3.up * 0.72f + spillDir * 0.35f, spillDir);
            StartCoroutine(TipWaterCoolerCoroutine(spillDir));
            StudioAudioSystem.Instance?.PlaySfxAtPoint("water_splash", floorPos, 0.92f);
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.65f, 0.78f);
            var boss = ElevatorBossController.Instance;
            if (boss && boss.IsInCombat && !boss.ShowWaterHint && !boss.CabinEscapeWindowOpen)
                GameStateManager.Instance?.RequestBanner(LocalizationDB.T("Замани Агента в воду.",
                    "Lure the Agent into the water.", "把特工引到水洼里。"), 2f);
        }

        private IEnumerator TipWaterCoolerCoroutine(Vector3 spillDir)
        {
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            var (endPos, endRot) = TippedPose(spillDir);

            const float duration = 0.25f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                transform.position = Vector3.Lerp(startPos, endPos, ease);
                transform.rotation = Quaternion.Slerp(startRot, endRot, ease);
                yield return null;
            }
            transform.position = endPos;
            transform.rotation = endRot;
        }

        private void CreatePuddle(Vector3 position)
        {
            if (_puddleObj) Destroy(_puddleObj);
            _puddleObj = CombatJuiceVFX.Instance?.SpawnWaterPuddle(position, 2.25f);
            SynergyReactions.EnsureInstance().RegisterWaterCoolerPuddle(position, 2.6f, 0f);
            if (!_puddleObj) return;
            var body = _puddleObj.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            _puddleObj.AddComponent<WaterPuddleHazard>().OwnerStation = this;
        }

        private static void ApplyP1Hotfix(GameStateManager gsm)
        {
            if (gsm == null) return;
            gsm.NotifyPlayerActivity();
            if (FloorThreatDirector.Instance != null)
            {
                FloorThreatDirector.Instance.Hotfix();
            }
            else
            {
                gsm.TechDebt = Mathf.Max(0f, gsm.TechDebt - 35f);
                gsm.ProdStability = 100f;
                StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.75f);
                gsm.RequestBanner(LocalizationDB.T("Хотфикс P1 установлен! Прод восстановлен.", "P1 Hotfix deployed! Production restored."), 3.0f);
            }
        }

        public void Electrify(float duration)
        {
            var synergy = SynergyReactions.EnsureInstance();
            if (Kind == StationKind.CoffeeMachine)
            {
                synergy.ApplySolderDischarge(transform.position, 3.5f, false);
                StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.9f, 1.15f);
                return;
            }
            if (Kind == StationKind.NorthElevatorPanel)
            {
                synergy.TryWeldSecurityDoor(gameObject);
                StudioAudioSystem.Instance?.PlaySfx("solder_zap", 0.85f, 1.05f);
                return;
            }
            if (Kind != StationKind.WaterCooler || !IsEmpty || _puddleObj == null) return;
            ElectrifiedTimer = Mathf.Max(ElectrifiedTimer, duration);
            Vector3 puddlePos = _puddleObj.transform.position;
            VolumetricLightningVFX.SpawnElectrifiedPuddleBurst(puddlePos, 2.1f, 0.45f);
            synergy.ApplySolderDischarge(puddlePos, 3.0f, false);
            Collider[] nearby = Physics.OverlapSphere(puddlePos, 3.2f);
            for (int i = 0; i < nearby.Length; i++)
            {
                var coder = nearby[i].GetComponentInParent<VibeCoderNPC>();
                if (coder != null) synergy.MarkTargetShockedInPuddle(coder.gameObject, duration);
            }
            if (_puddleLightning == null)
            {
                _puddleLightning = VolumetricLightningVFX.AttachContinuousArc(
                    _puddleObj.transform,
                    new Vector3(-0.28f, 0f, -0.10f),
                    new Vector3(0.28f, 0f, -0.10f),
                    0.10f,
                    3);
            }
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", 1f, 1.1f);
        }
    }
}
