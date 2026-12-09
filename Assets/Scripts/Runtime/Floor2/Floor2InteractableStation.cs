using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    public enum Floor2StationKind { Briefing, Intake, Archive, Interview, Coffee, FoodBait, Microwave, Foosball, Blanket, RingLight, BossStart, VerdictContain, VerdictRelease, Exit, UpgradeTerminal }
    public sealed class Floor2InteractableStation : MonoBehaviour, IInteractable, IDamageable, IElectrifiable
    {
        public Floor2StationKind Kind;
        public string StationId;
        public Transform AimPivot;
        public Light Lamp;
        private float _cooldown, _flashRemaining, _lampRest;
        private void Awake() { if (Lamp) _lampRest = Lamp.intensity; }
        private void Update()
        {
            if (_cooldown <= 0f) return;
            _cooldown = Mathf.Max(0f, _cooldown - Time.deltaTime);
            if (Kind != Floor2StationKind.RingLight || !Lamp) return;
            _flashRemaining = Mathf.Max(0f, _flashRemaining - Time.deltaTime);
            // The pool of light briefly dies back, then returns as the capacitor recharges.
            float recharge = Mathf.SmoothStep(.25f, 1f, 1f - _cooldown / 3f);
            Lamp.intensity = _lampRest * recharge + 20f * _flashRemaining / .2f;
        }
        public bool CanInteract()
        {
            var gsm = GameStateManager.Instance;
            return gsm && gsm.CurrentScreen == GameScreen.Playing && Floor2Director.Instance && _cooldown <= 0f;
        }
        public string GetPromptText() => Kind switch
        {
            Floor2StationKind.UpgradeTerminal => LocalizationDB.T("[E] Арсенал: купить снаряжение и улучшения", "[E] Arsenal: buy equipment and upgrades", "[E] 军械库：购买装备和升级"),
            Floor2StationKind.Briefing => LocalizationDB.T("[E] Алиса: план отдела", "[E] Alice: department briefing"),
            Floor2StationKind.Intake => LocalizationDB.T("[E] Сдать жабычей онбординга", "[E] Submit onboarding bug-frogs"),
            Floor2StationKind.Archive => LocalizationDB.T("[E] Вернуть три дела в архив", "[E] Restore three candidate records"),
            Floor2StationKind.Interview => LocalizationDB.T("[E] Подтвердить собеседование", "[E] Confirm the interview"),
            Floor2StationKind.Coffee => LocalizationDB.T("[E] Матча: здоровье и запас кофе", "[E] Matcha: restore health and coffee"),
            Floor2StationKind.FoodBait => LocalizationDB.T("[E] Открыть еду и пополнить приманку", "[E] Open food and replenish bait"),
            Floor2StationKind.Microwave => LocalizationDB.T("[E] Разогреть рыбу: отвлечь коуча", "[E] Reheat fish: distract the coach"),
            Floor2StationKind.Foosball => LocalizationDB.T("[E] Перебить серию чемпиона", "[E] Break the champion's streak"),
            Floor2StationKind.Blanket => LocalizationDB.T("[E] Набросить плед на ближайшего", "[E] Wrap the nearest employee"),
            Floor2StationKind.RingLight => LocalizationDB.T("[E] Навести лампу и включить вспышку", "[E] Aim the light and flash"),
            Floor2StationKind.BossStart => LocalizationDB.T("[E] Начать обязательное ретро", "[E] Start mandatory retrospective"),
            Floor2StationKind.VerdictContain => LocalizationDB.T("[E] Акт: отменить бесконечные созвоны", "[E] Report: cancel endless calls"),
            Floor2StationKind.VerdictRelease => LocalizationDB.T("[E] Акт: сохранить запись для совета", "[E] Report: preserve recording for the board"),
            Floor2StationKind.Exit => LocalizationDB.T("[E] Завершить этаж и вызвать лифт", "[E] Complete floor and call the lift"),
            _ => "[E]"
        };
        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            var director = Floor2Director.Instance;
            var gsm = GameStateManager.Instance;
            switch (Kind)
            {
                case Floor2StationKind.UpgradeTerminal:
                    if (director.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Арсенал закрыт на время боя.", "The arsenal is locked during combat.", "战斗期间军械库关闭。"), 3f); break; }
                    GameStateManager.Instance.SetScreen(GameScreen.Shop); break;
                case Floor2StationKind.Briefing: director.Briefing(); break;
                case Floor2StationKind.Intake: director.SubmitFrogs(); break;
                case Floor2StationKind.Archive: director.SubmitArchive(); break;
                case Floor2StationKind.Interview: director.SubmitInterview(); break;
                case Floor2StationKind.BossStart: director.BeginBoss(); break;
                case Floor2StationKind.VerdictContain: director.ChooseVerdict(1); break;
                case Floor2StationKind.VerdictRelease: director.ChooseVerdict(2); break;
                case Floor2StationKind.Exit: director.CompleteFloor(); if (director.Finished) CampaignLiftTransition.TryBegin(3); break;
                case Floor2StationKind.Coffee:

                    if (director.BossActive) { GameStateManager.Instance.RequestBanner(LocalizationDB.T("Запас станции закрыт на время боя. Используй кофе, который уже взял.", "Station supplies are locked during combat. Use the coffee you already carry."), 3f); break; }
                    if (PlayerFPSController.Instance) PlayerFPSController.Instance.Health = PlayerFPSController.Instance.MaxHealth;
                    gsm.CoffeeCharges = gsm.MaxCoffeeCharges;
                    StudioAudioSystem.Instance?.PlaySfx("coffee_sip", .8f);
                    _cooldown = 1f; break;
                case Floor2StationKind.FoodBait:
                    gsm.BaitStock = Mathf.Max(3, gsm.BaitStock);
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None)) actor.LureTo(transform.position, 12f);
                    _cooldown = 3f; break;
                case Floor2StationKind.Microwave:
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                        if (Vector3.Distance(actor.transform.position, transform.position) < 12f || actor.Role == Floor2EmployeeRole.OfficeManager)
                            actor.ApplyCounter(Floor2Counter.Fish, transform.position);
                    CombatJuiceVFX.Instance?.SpawnWaterSplash(transform.position + Vector3.up, Vector3.up);
                    StudioAudioSystem.Instance?.PlaySfx("water_splash", .6f); _cooldown = 7f; break;
                case Floor2StationKind.Foosball:
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                        if (actor.Role == Floor2EmployeeRole.FoosballChampion && Vector3.Distance(actor.transform.position, transform.position) < 12f)
                            actor.ApplyCounter(Floor2Counter.Match, transform.position);
                    StudioAudioSystem.Instance?.PlaySfx("galley_whack", .8f); _cooldown = 5f; break;
                case Floor2StationKind.Blanket:
                    foreach (var actor in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                        if (Vector3.Distance(actor.transform.position, transform.position) < 4.5f) actor.ApplyCounter(Floor2Counter.Blanket, transform.position);
                    _cooldown = 5f; break;
                case Floor2StationKind.RingLight: Flash(); break;
            }
        }
        public void Flash()
        {
            if (_cooldown > 0f) return;
            Transform pivot = AimPivot ? AimPivot : transform;
            var boss = Floor2Director.Instance ? Floor2Director.Instance.Boss : null;
            Vector3 target = boss && boss.Active ? boss.transform.position + Vector3.up * 1.8f : pivot.position + pivot.forward * 7f;
            float closest = 16f;
            if (!boss || !boss.Active)
                foreach (var employee in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                {
                    float distance = Vector3.Distance(employee.transform.position, pivot.position);
                    if (!employee.Resolved && distance < closest && employee.Role == Floor2EmployeeRole.CameraOffRemote)
                    { closest = distance; target = employee.transform.position + Vector3.up * 1.3f; }
                }
            if ((target - pivot.position).sqrMagnitude > .01f) pivot.rotation = Quaternion.LookRotation(target - pivot.position);
            foreach (var employee in FindObjectsByType<Floor2Employee>(FindObjectsSortMode.None))
                if (InFlashCone(pivot, employee.transform.position + Vector3.up)) employee.ApplyCounter(Floor2Counter.Light, pivot.position);
            if (boss && boss.Active && InFlashCone(pivot, boss.transform.position + Vector3.up * 1.8f)) boss.Flash(6f);
            _flashRemaining = .2f; _cooldown = 3f;
            if (Lamp) Lamp.intensity = _lampRest + 20f;
            StudioAudioSystem.Instance?.PlaySfx("solder_zap", .55f, 1.5f);
        }
        private static bool InFlashCone(Transform pivot, Vector3 point)
        {
            Vector3 delta = point - pivot.position;
            return delta.sqrMagnitude < 256f && Vector3.Dot(pivot.forward, delta.normalized) > .5f;
        }
        public bool ApplyDamage(DamageInfo info)
        {
            if (Kind != Floor2StationKind.RingLight) return false;
            Flash(); return true;
        }
        public void Electrify(float duration) { if (Kind == Floor2StationKind.RingLight) Flash(); }
    }
}
