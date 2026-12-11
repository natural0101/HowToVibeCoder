using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Handles the 3-pump toilet plunger surprise inside Floor 2 Stall 1:
    /// Pump 1: vigorous water plunge & foam rumble.
    /// Pump 2: plunger gets yanked while terracotta Claude-Crab claws snap above the rim!
    /// Pump 3: splash fountain erupts and spawns a live ClaudeCrabNPC onto the restroom floor.
    /// Leaves normal flush 100% intact whenever the player has NOT picked up the plunger.
    /// </summary>
    public sealed class Floor2ClaudeCrabToilet : MonoBehaviour
    {
        public static bool ActiveBowlPlungerRig { get; private set; }
        public event Action<string> OnEncounterEvent;

        public int PlungeStage { get; private set; }
        public ClaudeCrabNPC SpawnedCrab { get; private set; }

        private GameObject _bowlPlungerGo;
        private GameObject _peekClawsGo;
        private GameObject _peekBubble;
        private Transform _peekArmL, _peekArmR, _peekTopL, _peekBotL, _peekTopR, _peekBotR;
        private Quaternion _peekArmLRest, _peekArmRRest, _peekTopLRest, _peekBotLRest, _peekTopRRest, _peekBotRRest;

        private bool _animating;
        private float _animTime;
        private float _animDuration;
        private int _animStage;
        private bool _clawsVisible;
        private float _clawAnimTime;
        private Vector3 _bowlRestLocalPos;
        private Vector3 _waterWorldPos;

        public bool IsEncounterOwningToilet() =>
            Floor2PlungerPickup.PlayerHasPlunger && (PlungeStage < 3 || _animating || (SpawnedCrab != null && !SpawnedCrab.IsDefeated));

        public bool CanHandlePlunge() =>
            Floor2PlungerPickup.PlayerHasPlunger && PlungeStage < 3 && !_animating;

        public bool CanShowPlungePrompt() =>
            Floor2PlungerPickup.PlayerHasPlunger && PlungeStage < 3;

        public void ResetEncounter()
        {
            PlungeStage = 0;
            _animating = false;
            _clawsVisible = false;
            ActiveBowlPlungerRig = false;
            if (_bowlPlungerGo != null) Destroy(_bowlPlungerGo);
            if (_peekClawsGo != null) Destroy(_peekClawsGo);
            if (_peekBubble != null) { Destroy(_peekBubble); _peekBubble = null; }
            if (SpawnedCrab != null) Destroy(SpawnedCrab.gameObject);
            SpawnedCrab = null;
        }

        private void Awake()
        {
            _bowlRestLocalPos = transform.localPosition;
        }

        private void OnDestroy()
        {
            ActiveBowlPlungerRig = false;
            if (_bowlPlungerGo != null) Destroy(_bowlPlungerGo);
            if (_peekClawsGo != null) Destroy(_peekClawsGo);
            if (_peekBubble != null) { Destroy(_peekBubble); _peekBubble = null; }
        }

        public string GetPlungePrompt()
        {
            return PlungeStage switch
            {
                0 => LocalizationDB.T("[E] Прокачать засор вантузом", "[E] Plunge clog", "[E] 用皮搋子疏通"),
                1 => LocalizationDB.T("[E] Прокачать ещё глубже!", "[E] Plunge deeper!", "[E] 再用力通一下！"),
                _ => LocalizationDB.T("[E] ВЫДЕРНУТЬ ВАНТУЗ!", "[E] YANK IT OUT!", "[E] 猛力拔出来！"),
            };
        }

        public void TriggerNextPump(Transform waterDisc)
        {
            if (!CanHandlePlunge()) return;
            _waterWorldPos = waterDisc != null
                ? waterDisc.position + Vector3.up * 0.14f
                : transform.position + Vector3.up * 0.08f;

            PlungeStage++;
            _animStage = PlungeStage;
            _animating = true;
            _animTime = 0f;
            _animDuration = PlungeStage == 1 ? 0.62f : (PlungeStage == 2 ? 0.72f : 0.22f);

            Floor2PlungerPickup.PlungerExpendedInToilet = true;
            EnsureBowlPlungerRig();
            if (Floor2PlungerPickup.Instance != null)
                Floor2PlungerPickup.Instance.SetTemporarilyHiddenDuringPlunge(true);

            if (PlungeStage == 1)
            {
                CombatJuiceVFX.Instance?.SpawnWaterSplash(_waterWorldPos, Vector3.up);
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.86f, 0.94f);
                PlayerFPSController.Instance?.AddCameraShake(0.16f);
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T("Булькает... в трубе кто-то глухо скребётся!", "Something scrapes back from the pipe...", "管子里有东西在抓挠……"),
                    2.6f);
                OnEncounterEvent?.Invoke("pump_1");
            }
            else if (PlungeStage == 2)
            {
                EnsureClawPeekRig();
                _clawsVisible = true;
                _clawAnimTime = 0f;
                CombatJuiceVFX.Instance?.SpawnWaterSplash(_waterWorldPos, Vector3.up);
                CombatJuiceVFX.Instance?.SpawnImpactSparks(_waterWorldPos + Vector3.up * 0.22f, Vector3.up, 18, new Color(1f, 0.52f, 0.20f), spawnScorch: false);
                StudioAudioSystem.Instance?.PlaySfx("boss_impact", 0.75f, 1.15f);
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.78f, 1.04f);
                PlayerFPSController.Instance?.AddCameraShake(0.32f);
                _peekBubble = CombatJuiceVFX.Instance?.SpawnHologramBubble(
                    _waterWorldPos + new Vector3(0.55f, 0.96f, 0f),
                    LocalizationDB.T("НЕ СМЫВАЙ! Я ПОЧИНЮ ПРОД!", "DON'T FLUSH! I'LL FIX PROD!", "别冲我！我还能修线上！"),
                    2.4f,
                    0.33f);
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T("Из унитаза вылезли клешни и схватили вантуз! Жми E!", "Giant terracotta claws grabbed the plunger! Press E!", "红色巨钳抓住皮搋子了！快按 E 拔出！"),
                    3.0f);
                OnEncounterEvent?.Invoke("pump_2_claws");
            }
            else if (PlungeStage == 3)
            {
                _clawsVisible = false;
                if (_peekClawsGo != null) _peekClawsGo.SetActive(false);
                if (_peekBubble != null) { Destroy(_peekBubble); _peekBubble = null; }

                CombatJuiceVFX.Instance?.SpawnWaterSplash(_waterWorldPos, Vector3.up);
                CombatJuiceVFX.Instance?.SpawnWaterSplash(_waterWorldPos + new Vector3(0.14f, 0.08f, 0f), Vector3.up);
                CombatJuiceVFX.Instance?.SpawnImpactSparks(_waterWorldPos + Vector3.up * 0.25f, Vector3.up, 26, new Color(0.26f, 0.88f, 1f), spawnScorch: false);
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.88f, 1.02f);
                PlayerFPSController.Instance?.AddCameraShake(0.38f);

                SpawnedCrab = ClaudeCrabNPC.SpawnFromBowl(
                    _waterWorldPos + new Vector3(0.32f, 0.04f, 0f),
                    new Vector3(-8.55f, 0.01f, -12.55f));
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T(
                        "КРАБ ВЫРВАЛСЯ! Бей ремнём или паяльником (в присяде)!",
                        "CLAUDE-CRAB BROKE FREE! Hit with Belt or Soldering Iron (crouched)!",
                        "克劳德蟹冲出来了！用皮带或蹲下用电烙铁揍它！"),
                    2.4f);
                OnEncounterEvent?.Invoke("pump_3_erupt");
            }
        }

        private void EnsureBowlPlungerRig()
        {
            if (_bowlPlungerGo == null)
            {
                _bowlPlungerGo = new GameObject("BowlPlungerActionRig");
                _bowlPlungerGo.transform.position = _waterWorldPos;
                var model = RuntimeModelLoader.TryInstantiateModel("Floor2_CAD", "prop_plunger_90s", _bowlPlungerGo.transform);
                if (model != null)
                {
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = Vector3.one * 1.15f;
                }
            }
            _bowlPlungerGo.SetActive(true);
            ActiveBowlPlungerRig = true;
        }

        private void EnsureClawPeekRig()
        {
            if (_peekClawsGo == null)
            {
                _peekClawsGo = new GameObject("ClaudeCrabBowlClawsPeek");
                // Position forward of rear tank lid so eyes stay visible and claws clear porcelain
                _peekClawsGo.transform.position = _waterWorldPos + new Vector3(0.08f, -0.02f, 0.04f);
                _peekClawsGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);

                var model = RuntimeModelLoader.TryInstantiateModel("Characters", "char_claude_crab", _peekClawsGo.transform);
                if (model != null)
                {
                    model.transform.localPosition = Vector3.zero;
                    model.transform.localRotation = Quaternion.identity;
                    model.transform.localScale = Vector3.one * 1.32f;

                    // Hide lower legs, underbelly and rear Tail_Cable so nothing clips into the open white toilet lid
                    foreach (var t in model.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.StartsWith("Leg_", StringComparison.Ordinal) || t.name == "Body_Underbelly" || t.name == "Tail_Cable")
                            t.gameObject.SetActive(false);
                    }

                    _peekArmL = FindExact(model.transform, "ClawArm_L");
                    _peekArmR = FindExact(model.transform, "ClawArm_R");
                    _peekTopL = FindExact(model.transform, "ClawPincer_L_Top");
                    _peekBotL = FindExact(model.transform, "ClawPincer_L_Bot");
                    _peekTopR = FindExact(model.transform, "ClawPincer_R_Top");
                    _peekBotR = FindExact(model.transform, "ClawPincer_R_Bot");
                    if (_peekArmL) _peekArmLRest = _peekArmL.localRotation;
                    if (_peekArmR) _peekArmRRest = _peekArmR.localRotation;
                    if (_peekTopL) _peekTopLRest = _peekTopL.localRotation;
                    if (_peekBotL) _peekBotLRest = _peekBotL.localRotation;
                    if (_peekTopR) _peekTopRRest = _peekTopR.localRotation;
                    if (_peekBotR) _peekBotRRest = _peekBotR.localRotation;
                }
            }
            _peekClawsGo.SetActive(true);
        }

        private static Transform FindExact(Transform root, string n)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == n) return t;
            return null;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            if (_clawsVisible && _peekClawsGo != null)
            {
                _clawAnimTime += dt;
                float emerge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_clawAnimTime / 0.25f));
                _peekClawsGo.transform.position = _waterWorldPos + new Vector3(0.08f, Mathf.Lerp(-0.22f, 0.04f, emerge) + Mathf.Sin(_clawAnimTime * 9f) * 0.02f, 0.04f);
                float snap = Mathf.Max(0f, Mathf.Sin(_clawAnimTime * 10f));
                if (_peekArmL) _peekArmL.localRotation = _peekArmLRest * Quaternion.Euler(8f, -6f - 6f * snap, 0f);
                if (_peekArmR) _peekArmR.localRotation = _peekArmRRest * Quaternion.Euler(8f, 6f + 6f * snap, 0f);
                if (_peekTopL) _peekTopL.localRotation = _peekTopLRest * Quaternion.Euler(-18f * snap, 0f, 0f);
                if (_peekBotL) _peekBotL.localRotation = _peekBotLRest * Quaternion.Euler(16f * snap, 0f, 0f);
                if (_peekTopR) _peekTopR.localRotation = _peekTopRRest * Quaternion.Euler(-18f * snap, 0f, 0f);
                if (_peekBotR) _peekBotR.localRotation = _peekBotRRest * Quaternion.Euler(16f * snap, 0f, 0f);

                if (!_animating && _bowlPlungerGo != null)
                {
                    _bowlPlungerGo.transform.position = _waterWorldPos + new Vector3(0.11f, -0.06f, -0.18f);
                    _bowlPlungerGo.transform.rotation = Quaternion.Euler(-14f, 0f, -10f);
                }
            }

            if (!_animating) return;
            _animTime += dt;
            float u = Mathf.Clamp01(_animTime / _animDuration);

            if (_bowlPlungerGo != null)
            {
                if (_animStage == 1)
                {
                    float pump = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f));
                    _bowlPlungerGo.transform.position = _waterWorldPos + Vector3.up * (0.04f - 0.14f * pump);
                    _bowlPlungerGo.transform.rotation = Quaternion.Euler(Mathf.Sin(u * Mathf.PI * 4f) * 8f, 0f, -12f);
                    _bowlPlungerGo.transform.localScale = new Vector3(1f + 0.14f * pump, 1f - 0.12f * pump, 1f + 0.14f * pump);
                }
                else if (_animStage == 2)
                {
                    // Yanked downward-left inside bowl rim while left claw grips shaft below eye level
                    float yank = Mathf.Sin(u * Mathf.PI);
                    _bowlPlungerGo.transform.position = _waterWorldPos + new Vector3(0.11f + Mathf.Sin(u * 40f) * 0.012f, -0.06f - 0.05f * yank, -0.18f + Mathf.Cos(u * 34f) * 0.012f);
                    _bowlPlungerGo.transform.rotation = Quaternion.Euler(-14f + Mathf.Sin(u * 26f) * 8f, 0f, -10f + Mathf.Cos(u * 22f) * 8f);
                }
                else
                {
                    float pop = Mathf.SmoothStep(0f, 1f, u);
                    Vector3 tossStart = _waterWorldPos + new Vector3(0.11f, -0.06f, -0.18f);
                    Vector3 tossFloor = new Vector3(-9.35f, 0.05f, -12.25f);
                    _bowlPlungerGo.transform.position = Vector3.Lerp(tossStart, tossFloor, pop) + Vector3.up * (Mathf.Sin(pop * Mathf.PI) * 0.35f);
                    _bowlPlungerGo.transform.rotation = Quaternion.Slerp(Quaternion.Euler(-14f, 0f, -10f), Quaternion.Euler(78f, 35f, 0f), pop);
                }
            }

            // Subtle porcelain seat rattle
            transform.localPosition = _bowlRestLocalPos + new Vector3(0f, Mathf.Sin(_animTime * 42f) * (1f - u) * 0.008f, 0f);

            if (u >= 1f)
            {
                _animating = false;
                transform.localPosition = _bowlRestLocalPos;
                if (_animStage == 3)
                {
                    // Leave ejected plunger lying visibly on the restroom floor beside Stall 1
                    ActiveBowlPlungerRig = false;
                }
            }
        }
    }
}
