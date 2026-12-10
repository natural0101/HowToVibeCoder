using System;
using System.Collections;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Progression;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Entities
{
    /// <summary>
    /// Clean reusable interactive station component for Floor 1 landmarks:
    /// Bug-Tracker Terminal, Espresso Machine, MacBook Wi-Fi Bait Desk, Water Coolers (kick -> electrified puddle!),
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
        private RackStatus _rackStatus;

        private void UpdateRackLights(GameStateManager state)
        {
            RackStatus status = state.InOutage ? RackStatus.Outage :
                state.TechDebt >= RackServiceThreshold ? RackStatus.NeedsService : RackStatus.Nominal;
            if (status == _rackStatus) return;
            _rackStatus = status;

            MaterialPropertyBlock block = null;
            if (status != RackStatus.Nominal)
            {
                var tint = status == RackStatus.Outage
                    ? new Color(2.4f, .16f, .025f)
                    : new Color(1.6f, .72f, .06f);
                block = new MaterialPropertyBlock();
                block.SetColor("emissiveFactor", tint);
                block.SetColor("_EmissionColor", tint);
            }
            // Only the green status lamps change; the telemetry screen and traffic LEDs stay readable.
            foreach (var renderer in GetComponentsInChildren<MeshRenderer>())
            {
                var materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material || !material.name.StartsWith("LedGreen", StringComparison.Ordinal)) continue;
                    renderer.SetPropertyBlock(block, i);
                }
            }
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
            transform.SetPositionAndRotation(saved.Position, saved.Rotation);
            if (Kind == StationKind.WaterCooler && IsEmpty)
            {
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

        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            if (!isActiveAndEnabled || gsm == null || gsm.CurrentScreen != GameScreen.Playing) return false;
            if (Kind == StationKind.WaterCooler && IsEmpty) return false;
            if (Kind == StationKind.GalleyWorkstation && IsOccupied) return false;
            if (Kind == StationKind.NorthElevatorCabinEscape)
            {
                var boss = ElevatorBossController.Instance;
                var player = Player.PlayerFPSController.Instance;
                if (gsm.IsFloor2Unlocked && gsm.Verdict != AgentVerdict.Pending)
                    return player && InsideNorthCabin(player.transform.position) &&
                        !CampaignLiftTransition.IsActive && !GameSaveSystem.IsTravelPending;
                bool escapeReady = boss != null && (boss.IsDefeated ||
                    boss.State == ElevatorBossState.StunnedWallCrash ||
                    (boss.IsInCombat && boss.Hp <= boss.MaxHp * 0.35f));
                return gsm.Verdict == AgentVerdict.Pending && boss != null && player != null &&
                    InsideNorthCabin(player.transform.position) && escapeReady;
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
                StationKind.ServerRack when gsm != null && gsm.InOutage => LocalizationDB.T("[E] СЕРВЕРНАЯ: АВАРИЯ P1 — УСТАНОВИТЬ ХОТФИКС!", "[E] SERVER ROOM: P1 OUTAGE — DEPLOY HOTFIX!"),
                StationKind.ServerRack when gsm != null && gsm.TechDebt >= RackServiceThreshold => LocalizationDB.FormatT("[E] Серверная: сбросить Техдолг ({0}%)", "[E] Server Room: clear Tech Debt ({0}%)", Mathf.RoundToInt(gsm.TechDebt)),
                StationKind.ServerRack => LocalizationDB.T("[E] Серверная: всё в норме (проверить статус)", "[E] Server Room: all systems nominal (check status)"),
                StationKind.BugTerminal => gsm != null && gsm.PocketFrogCount > 0
                    ? LocalizationDB.FormatT("[E] Сдать Джаба-жаб ({0} шт. / +${1})", "[E] Deposit Jaba-frogs ({0} / +${1})", gsm.PocketFrogCount, gsm.PocketFrogPayout)
                    : LocalizationDB.T("[E] Баг-трекер (поймай Джаба-жаб)", "[E] Bug-Tracker (catch Jaba-frogs first)"),
                StationKind.CoffeeMachine => LocalizationDB.T("[E] Заварить эспрессо (полный запас)", "[E] Brew Espresso (full refill)"),
                StationKind.MacBookBaitDesk => LocalizationDB.T("[E] Включить бесплатный Wi-Fi на ЯблоБуке", "[E] Activate Free Wi-Fi Bait on MacBook"),
                StationKind.WaterCooler => LocalizationDB.T("[E] Опрокинуть кулер (лужа для перегрева/тока)", "[E] Kick Water Cooler (puddle for stun/shock)"),
                StationKind.GalleyWorkstation => (gsm.CarriedCoder as VibeCoderNPC) != null
                    ? LocalizationDB.T("[E] Посадить кадра в Опенспейс (+$75 и +10% к выплатам)", "[E] Seat Coder at Open-Space (+$75 & +10% payouts)", "[E] 安排进开放办公区（+$75 与 +10% 收益）")
                    : LocalizationDB.T("[E] Свободное место в Опенспейсе (принеси кадра)", "[E] Empty Open-Space Desk (bring a coder)", "[E] 空闲工位（带程序员来）"),
                StationKind.ArsenalCounter => LocalizationDB.T("[E] Открыть Арсенал Вероники", "[E] Open Veronika's Arsenal"),
                StationKind.ContractBoard => LocalizationDB.T("[E] Доска контрактов этажа", "[E] Floor Contract Board"),
                StationKind.NorthElevatorPanel => gsm != null && FloorFixtureState.IsLiftReady(gsm)
                    ? LocalizationDB.T("[E] Панель Северного лифта (исправна)", "[E] North Elevator Panel (repaired)")
                    : (gsm != null && !gsm.HasSolderingIron
                        ? LocalizationDB.T("[E] Щиток Северного лифта (нужен Паяльник 90-х)", "[E] North Elevator Panel (need 90s Soldering Iron)")
                        : (gsm != null && !gsm.HasElevatorKeycard
                            ? LocalizationDB.T("[E] Щиток Северного лифта (нужен Пропуск СБ)", "[E] North Elevator Panel (need Security Keycard)")
                            : LocalizationDB.T("[E] Перепаять щиток Северного лифта", "[E] Solder North Elevator Panel"))),
                StationKind.NorthElevatorCabinEscape => gsm != null && gsm.Verdict != AgentVerdict.Pending
                    ? LocalizationDB.T("[E] Подняться на этаж 2", "[E] Ride to floor 2")
                    : LocalizationDB.T("[E] Захлопнуть двери — ПРОРЫВ НА 2-Й ЭТАЖ!", "[E] Slam Doors — BREAKOUT TO FLOOR 2!"),
                _ => string.Empty
            };
        }

        public void Interact(GameObject interactor)
        {
            var gsm = GameStateManager.Instance;
            if (!CanInteract()) return;

            switch (Kind)
            {
                case StationKind.BugTerminal:
                    if (gsm.InOutage) ApplyP1Hotfix(gsm);
                    else if (gsm.DepositPocketFrogs() > 0)
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.75f);
                    else if (FloorThreatDirector.Instance != null && FloorThreatDirector.Instance.CanCommission(this))
                        FloorThreatDirector.Instance.Commission(this);
                    else
                        gsm.RequestBanner(LocalizationDB.T("В карманах пусто — поймай Джаба-жаб у ресепшена!", "No frogs in pockets — catch Jaba-frogs near reception!"), 2.4f);
                    break;

                case StationKind.ServerRack:
                    if (gsm.InOutage)
                    {
                        ApplyP1Hotfix(gsm);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 12, new Color(0.28f, 0.92f, 1f), spawnScorch: false);
                    }
                    else if (FloorThreatDirector.Instance != null && FloorThreatDirector.Instance.CanCommission(this))
                    {
                        FloorThreatDirector.Instance.Commission(this);
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.9f, 1.15f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 10, new Color(0.28f, 0.92f, 1f), spawnScorch: false);
                    }
                    else if (gsm.TechDebt >= RackServiceThreshold)
                    {
                        gsm.NotifyPlayerActivity();
                        gsm.TechDebt = Mathf.Max(0f, gsm.TechDebt - 30f);
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.82f, 1.08f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 10, new Color(0.28f, 0.92f, 1f), spawnScorch: false);
                        gsm.RequestBanner(LocalizationDB.FormatT(
                            "Серверная: Техдолг сброшен! Текущий Техдолг: {0}%.",
                            "Server Room: Tech Debt cleared! Current Tech Debt: {0}%.",
                            Mathf.RoundToInt(gsm.TechDebt)), 2.6f);
                    }
                    else
                    {
                        gsm.NotifyPlayerActivity();
                        StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.22f);
                        CombatJuiceVFX.Instance?.SpawnImpactSparks(transform.position + Vector3.up * 1.25f, Vector3.up, 7, new Color(0.28f, 0.96f, 0.55f), spawnScorch: false);
                        gsm.RequestBanner(LocalizationDB.FormatT(
                            "Серверная в норме: прод {0}%, Техдолг {1}%.",
                            "Server Room nominal: prod {0}%, Tech Debt {1}%.",
                            Mathf.RoundToInt(gsm.ProdStability), Mathf.RoundToInt(gsm.TechDebt)), 2.4f);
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
                    gsm.ActiveBaitPosition = new Vector3(transform.position.x, 0f, transform.position.z);
                    gsm.FreeWifiBaitActive = true;
                    gsm.FreeWifiBaitTimer = 35f;
                    gsm.BaitStock = Mathf.Max(gsm.BaitStock, 2);
                    StudioAudioSystem.Instance?.PlaySfx("case_tick", 0.85f, 1.2f);
                    gsm.RequestBanner(LocalizationDB.T("Бесплатный Wi-Fi включён и наживка [G] пополнена! Кадры идут к ЯблоБуку.", "Free Wi-Fi active & [G] bait refilled! Coders are converging on the MacBook.", "免费 Wi-Fi 已开启且 [G] 诱饵已补满！程序员正聚向笔记本。"), 3.0f);
                    if (gsm.Onboarding == OnboardingStep.ActivateBait) gsm.AdvanceOnboarding(OnboardingStep.StunAndHeal);
                    break;

                case StationKind.WaterCooler:
                    SpillCooler();
                    break;

                case StationKind.GalleyWorkstation:
                    var coder = gsm.CarriedCoder as VibeCoderNPC;
                    if (coder)
                    {
                        IsOccupied = true;
                        gsm.CarriedCoder = null;
                        coder.SeatAtWorkstation(transform.position + transform.forward * 1.05f, transform.rotation * Quaternion.Euler(0,180,0));
                        gsm.SeatedCodersCount++;
                        gsm.OnCoderHandled(coder.Species, false);
                        gsm.AddCash(75, LocalizationDB.FormatT("Кадр в Опенспейсе (+10% к выплатам, всего +{0}%)", "Coder seated in Open-Space (+10% payouts, total +{0}%)", gsm.SeatedCodersCount * 10));
                        StudioAudioSystem.Instance?.PlaySfx("slot_win_fanfare", 0.8f);
                        if (gsm.Onboarding == OnboardingStep.SeatFirstGalley) gsm.AdvanceOnboarding(OnboardingStep.Done);
                    }
                    else
                    {
                        gsm.RequestBanner(LocalizationDB.T("Оглуши вайб-кодера ремнём и принеси сюда по NDA.", "Subdue a Vibe Coder with your belt and bring them here."), 2.5f);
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

        private void SpillCooler()
        {
            if (IsEmpty) return;
            IsEmpty = true;
            Vector3 spillDir = transform.forward;
            spillDir.y = 0f;
            if (spillDir.sqrMagnitude < 0.001f) spillDir = Vector3.forward;
            spillDir.Normalize();

            Vector3 floorPos = new Vector3(transform.position.x, 0f, transform.position.z) + spillDir * 1.15f;
            CreatePuddle(floorPos);
            CombatJuiceVFX.Instance?.SpawnWaterSplash(transform.position + Vector3.up * 0.72f + spillDir * 0.35f, spillDir);
            StartCoroutine(TipWaterCoolerCoroutine(spillDir));
            StudioAudioSystem.Instance?.PlaySfxAtPoint("water_splash", floorPos, 0.92f);
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.65f, 0.78f);
            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.T("Кулер опрокинут! Замани босса или ткни Паяльником для электрошока!", "Water cooler spilled! Lure the boss in or zap with the Soldering Iron!"),
                3.2f);
        }

        private IEnumerator TipWaterCoolerCoroutine(Vector3 spillDir)
        {
            Vector3 startPos = transform.position;
            Quaternion startRot = transform.rotation;
            Vector3 endPos = new Vector3(startPos.x + spillDir.x * 0.26f, 0.28f, startPos.z + spillDir.z * 0.26f);
            Quaternion endRot = startRot * Quaternion.Euler(78f, 0f, 0f);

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
