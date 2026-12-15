using System;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Handles plunging on all 3 Floor 2 Restroom stalls:
    /// Stalls 0 & 2: real LMB plunger splash feedback ("pipe clear; clog is in the middle stall").
    /// Stall 1 (middle stall, bubbling clog foam): 3 real 1P plunger hits (LMB or E) with Pump 2 claw peek/pinch
    /// and Pump 3 ClaudeCrabNPC eruption! Never steals the player's held 3D Plunger tool.
    /// </summary>
    public sealed class Floor2ClaudeCrabToilet : MonoBehaviour
    {
        public static bool ActiveBowlPlungerRig => false;
        public event Action<string> OnEncounterEvent;

        public bool IsCrabStall { get; private set; } = true;
        public int PlungeStage { get; private set; }
        public int ClearPlungeCount { get; private set; }
        public ClaudeCrabNPC SpawnedCrab { get; private set; }

        private GameObject _clogFoamGo;
        private Material _clogFoamMat;
        private GameObject _peekClawsGo;
        private GameObject _peekBubble;
        private Transform _peekArmL, _peekArmR, _peekTopL, _peekBotL, _peekTopR, _peekBotR;
        private Quaternion _peekArmLRest, _peekArmRRest, _peekTopLRest, _peekBotLRest, _peekTopRRest, _peekBotRRest;

        private bool _animating;
        private float _animTime;
        private float _animDuration;
        private bool _clawsVisible;
        private float _clawAnimTime;
        private float _peekPinchTimer;
        internal float ClawPinchTime => _peekPinchTimer;
        private Vector3 _bowlRestLocalPos;
        private Vector3 _waterWorldPos;

        public bool IsEncounterCleared { get; private set; }

        private void TrackCrab(ClaudeCrabNPC crab)
        {
            SpawnedCrab = crab;
            crab.OnDefeated += MarkCleared;
        }

        private void MarkCleared() => IsEncounterCleared = true;

        public bool IsEncounterOwningToilet() =>
            Floor2PlungerPickup.PlayerHasPlunger
            && (IsCrabStall
                ? (PlungeStage < 3 || _animating || (SpawnedCrab != null && !SpawnedCrab.IsDefeated))
                : (Floor2PlungerPickup.IsPlungerEquipped && (ClearPlungeCount == 0 || _animating)));

        public bool CanHandlePlunge() =>
            Floor2PlungerPickup.PlayerHasPlunger && !_animating
            && (IsCrabStall ? PlungeStage < 3 : (Floor2PlungerPickup.IsPlungerEquipped && ClearPlungeCount == 0));

        public bool CanShowPlungePrompt() =>
            Floor2PlungerPickup.PlayerHasPlunger
            && (IsCrabStall ? PlungeStage < 3 : (Floor2PlungerPickup.IsPlungerEquipped && ClearPlungeCount == 0));

        public void ConfigureStall(bool isCrabStall)
        {
            IsCrabStall = isCrabStall;
            UpdateClogFoam();
        }

        // Centre of the stall opening, on the clear side of the door swing.
        private static readonly Vector3 CrabLanding = new Vector3(-9.43f, .01f, -11.35f);
        private Vector3 CrabLaunch => _waterWorldPos + new Vector3(.32f, .04f, 0f);

        internal static Floor2ClaudeCrabToilet Stall(int index) =>
            GameObject.Find($"WC_ToiletBowl_{index}")?.GetComponent<Floor2ClaudeCrabToilet>();

        internal static void RestoreStalls(Floor2Director.Snapshot saved)
        {
            var left = Stall(0);
            var right = Stall(2);
            if (left) { left.ResetEncounter(); left.ClearPlungeCount = Mathf.Max(0, saved.LeftPlunges); }
            if (right) { right.ResetEncounter(); right.ClearPlungeCount = Mathf.Max(0, saved.RightPlunges); }

            var middle = Stall(1);
            if (!middle || !middle.IsCrabStall) return;
            middle.ResetEncounter();
            // The cleared flag also covers old saves and the final defeat animation.
            // Never replay the third stroke or defeat logic: both have one-shot effects.
            if (saved.CrabDefeated)
            {
                middle.PlungeStage = 3;
                middle.MarkCleared();
            }
            else if (saved.PlungeStage > 0)
            {
                middle._waterWorldPos = middle.WaterPosition();
                if (saved.PlungeStage == 3 && saved.Crab != null && saved.Crab.Health > 0)
                {
                    middle.PlungeStage = 3;
                    middle.TrackCrab(ClaudeCrabNPC.Resume(saved.Crab, middle.CrabLaunch, CrabLanding));
                }
                else
                {
                    middle.PlungeStage = Mathf.Min(2, saved.PlungeStage);
                    if (middle.PlungeStage == 2)
                    {
                        middle.EnsureClawPeekRig();
                        middle._clawsVisible = true;
                        middle._clawAnimTime = .25f;
                        middle._peekPinchTimer = Mathf.Max(0f, saved.ClawPinchTime);
                    }
                }
            }
            middle.UpdateClogFoam();
        }

        public void ResetEncounter()
        {
            transform.localPosition = _bowlRestLocalPos;
            IsEncounterCleared = false;
            PlungeStage = 0;
            ClearPlungeCount = 0;
            _animating = false;
            _clawsVisible = false;
            _peekPinchTimer = 0f;
            if (_peekClawsGo != null) { Destroy(_peekClawsGo); _peekClawsGo = null; }
            if (_peekBubble != null) { Destroy(_peekBubble); _peekBubble = null; }
            if (SpawnedCrab != null)
            {
                SpawnedCrab.OnDefeated -= MarkCleared;
                Destroy(SpawnedCrab.gameObject);
            }
            SpawnedCrab = null;
            UpdateClogFoam();
        }

        private void Awake()
        {
            _bowlRestLocalPos = transform.localPosition;
        }

        private void OnDestroy()
        {
            if (_clogFoamGo != null) Destroy(_clogFoamGo);
            if (_clogFoamMat != null) Destroy(_clogFoamMat);
            if (_peekClawsGo != null) Destroy(_peekClawsGo);
            if (_peekBubble != null) { Destroy(_peekBubble); _peekBubble = null; }
        }

        public string GetPlungePrompt()
        {
            if (!IsCrabStall)
            {
                return LocalizationDB.T(
                    "[E] Проверить трубу вантузом (или ЛКМ)",
                    "[E] Check pipe with plunger (or LMB)",
                    "[E] 用皮搋子检查管道（或左键）");
            }
            return PlungeStage switch
            {
                0 => LocalizationDB.T("[E] Прокачать засор (или ЛКМ)", "[E] Plunge clog (or LMB)", "[E] 疏通马桶（或左键）"),
                1 => LocalizationDB.T("[E] Прокачать глубже (или ЛКМ)!", "[E] Plunge deeper (or LMB)!", "[E] 继续用力疏通（或左键）！"),
                _ => LocalizationDB.T("[E] ВЫДЕРНУТЬ ВАНТУЗ (или ЛКМ)!", "[E] YANK IT OUT (or LMB)!", "[E] 猛力拔出皮搋子（或左键）！"),
            };
        }

        private Vector3 WaterPosition(bool findDisc = true)
        {
            var waterDisc = findDisc ? FindWaterDisc() : null;
            return waterDisc != null
                ? waterDisc.position + Vector3.up * 0.14f
                : transform.position + Vector3.up * 0.24f;
        }

        public void TriggerPlungeHit(Floor2ToiletFlush flush)
        {
            if (!Floor2PlungerPickup.PlayerHasPlunger) return;
            _waterWorldPos = WaterPosition(flush != null);

            if (!Floor2PlungerPickup.IsPlungerEquipped)
                Floor2PlungerPickup.SetPlungerEquipped(true);
            Floor2PlungerPickup.Instance?.PlayPlungeThrustAnim();

            if (!IsCrabStall)
            {
                if (_animating) return;
                ClearPlungeCount++;
                _animating = true;
                _animTime = 0f;
                _animDuration = 0.28f;
                CombatJuiceVFX.Instance?.SpawnBowlSpray(_waterWorldPos - Vector3.up * .09f, .8f);
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.72f, 1.06f);
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T(
                        "Труба чиста! Засор булькает в средней кабинке.",
                        "Pipe is clear! Something is scraping in the middle stall.",
                        "管道通畅！中间隔间里好像有什么在抓挠。"),
                    2.2f);
                return;
            }

            if (PlungeStage >= 3)
            {
                if (!_animating && (SpawnedCrab == null || SpawnedCrab.IsDefeated))
                {
                    _animating = true;
                    _animTime = 0f;
                    _animDuration = 0.26f;
                    CombatJuiceVFX.Instance?.SpawnBowlSpray(_waterWorldPos - Vector3.up * .09f, .7f);
                    StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.70f, 1.08f);
                    GameStateManager.Instance?.RequestBanner(
                        LocalizationDB.T(
                            "Труба прочищена — теперь смывается как новая!",
                            "Pipe cleared — flushes like new now!",
                            "管道已疏通 —— 现在冲水如新！"),
                        2.0f);
                }
                return;
            }

            if (_animating) return;
            PlungeStage++;
            _animating = true;
            _animTime = 0f;
            _animDuration = PlungeStage == 1 ? 0.42f : (PlungeStage == 2 ? 0.48f : 0.22f);
            UpdateClogFoam();

            if (PlungeStage == 1)
            {
                CombatJuiceVFX.Instance?.SpawnBowlSpray(_waterWorldPos - Vector3.up * .09f, 1f);
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.86f, 0.94f);
                PlayerFPSController.Instance?.AddCameraShake(0.16f);
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T("Булькает... в трубе кто-то глухо скребётся! Жми ЛКМ или E!", "Something scrapes back from the pipe! Strike LMB or press E!", "管子里有东西在抓挠！快按左键或 E！"),
                    2.6f);
                OnEncounterEvent?.Invoke("pump_1");
            }
            else if (PlungeStage == 2)
            {
                EnsureClawPeekRig();
                _clawsVisible = true;
                _clawAnimTime = 0f;
                _peekPinchTimer = 0f;
                Floor2PlungerPickup.Instance?.TriggerTugRattle(0.65f);
                CombatJuiceVFX.Instance?.SpawnBowlSpray(_waterWorldPos - Vector3.up * .09f, 1.15f);
                StudioAudioSystem.Instance?.PlaySfx("boss_impact", 0.75f, 1.15f);
                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.78f, 1.04f);
                PlayerFPSController.Instance?.AddCameraShake(0.32f);
                _peekBubble = CombatJuiceVFX.Instance?.SpawnHologramBubble(
                    _waterWorldPos + new Vector3(0.55f, 0.96f, 0f),
                    LocalizationDB.T("НЕ СМЫВАЙ! Я ПОЧИНЮ ПРОД!", "DON'T FLUSH! I'LL FIX PROD!", "别冲我！我还能修线上！"),
                    2.8f,
                    0.33f);
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T("Из унитаза вылезли клешни и рвут вантуз! Бей ЛКМ или жми E!", "Giant terracotta claws grabbed back! Strike LMB or press E!", "红色巨钳反抓皮搋子！快用左键或按 E 拔出！"),
                    3.0f);
                OnEncounterEvent?.Invoke("pump_2_claws");
            }
            else if (PlungeStage == 3)
            {
                _clawsVisible = false;
                if (_peekClawsGo != null) _peekClawsGo.SetActive(false);
                if (_peekBubble != null) { Destroy(_peekBubble); _peekBubble = null; }

                StudioAudioSystem.Instance?.PlaySfx("water_splash", 0.88f, 1.02f);
                PlayerFPSController.Instance?.AddCameraShake(0.38f);

                TrackCrab(ClaudeCrabNPC.SpawnFromBowl(CrabLaunch, CrabLanding));
                GameStateManager.Instance?.RequestBanner(
                    LocalizationDB.T(
                        "КРАБ ВЫРВАЛСЯ! Бей вантузом (ЛКМ) или оружием (1–5)!",
                        "CLAUDE-CRAB BROKE FREE! Bash with Plunger (LMB) or weapons (1–5)!",
                        "克劳德蟹冲出来了！用皮搋子（左键）或武器（1–5）揍它！"),
                    2.6f);
                OnEncounterEvent?.Invoke("pump_3_erupt");
            }
        }

        private Transform FindWaterDisc()
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("WC_ToiletWater_", StringComparison.Ordinal))
                    return t;
            }
            return null;
        }

        // A shallow, uneven crest rather than a solid cylinder hovering
        // above the bowl. The perimeter intersects the actual waterline.
        private static Mesh BuildClogCrest()
        {
            const int around = 48, rings = 10;
            var vertices = new Vector3[1 + around * rings];
            var indices = new int[around * (rings * 2 - 1) * 3];
            vertices[0] = Vector3.up * (.008f * 1.32f);
            int k = 0;
            for (int ring = 0; ring < rings; ++ring)
            {
                float u = (ring + 1f) / rings;
                for (int i = 0; i < around; ++i)
                {
                    float a = i * (2 * Mathf.PI / around);
                    float wave = .046f * Mathf.Cos(a * 3) + .038f * Mathf.Sin(a * 7);
                    float radius = .1f * u * (1 + wave);
                    float crest = Mathf.Sin(15 * u - 2 * a) + .55f * Mathf.Sin(9 * a + 8 * u);
                    float y = (1 - u * u) * (1.32f + .72f * u * crest) - .16f * u;
                    int at = 1 + ring * around + i;
                    int next = 1 + ring * around + (i + 1) % around;
                    vertices[at] = new Vector3(radius * Mathf.Cos(a), .008f * y, radius * Mathf.Sin(a));
                    indices[k++] = ring == 0 ? 0 : at - around;
                    indices[k++] = next;
                    indices[k++] = at;
                    if (ring == 0) continue;
                    indices[k++] = at - around;
                    indices[k++] = next - around;
                    indices[k++] = next;
                }
            }
            var mesh = new Mesh { name = "Aerated water crest", vertices = vertices, triangles = indices };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private void UpdateClogFoam()
        {
            bool show = IsCrabStall && PlungeStage < 3;
            if (!show)
            {
                if (_clogFoamGo != null) _clogFoamGo.SetActive(false);
                return;
            }
            if (_clogFoamGo == null)
            {
                Transform wd = FindWaterDisc();
                _clogFoamGo = new GameObject("WC_ClogBubbleFoam", typeof(MeshFilter), typeof(MeshRenderer));
                var foam = _clogFoamGo.AddComponent<ProfileResources>().Own(BuildClogCrest());
                _clogFoamGo.GetComponent<MeshFilter>().sharedMesh = foam;
                _clogFoamGo.transform.SetParent(transform, false);
                var origin = wd ? wd.position : transform.position - Vector3.up * .09f;
                if (wd && wd.TryGetComponent<Renderer>(out var water)) origin.y = water.bounds.max.y;
                _clogFoamGo.transform.position = origin;
                _clogFoamGo.transform.localScale = new Vector3(1.1f, 1, 1.1f);
                _clogFoamMat = RuntimeModelLoader.CreateUrpLitMaterial(new Color(0.76f, 0.96f, 1f), 0f, 0.3f, new Color(0.12f, 0.47f, .72f) * .87f);
                var mr = _clogFoamGo.GetComponent<MeshRenderer>();
                mr.sharedMaterial = _clogFoamMat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            _clogFoamGo.SetActive(true);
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

            if (_clogFoamGo != null && _clogFoamGo.activeSelf)
            {
                float s = 1f + .225f * Mathf.Sin(Time.time * 5.2f);
                _clogFoamGo.transform.localScale = new Vector3(s, 1, s);
            }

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

                // Active bowl threat if player lingers too close during Pump 2
                var player = PlayerFPSController.Instance;
                if (player != null && Vector3.Distance(player.transform.position, transform.position) < 2.1f)
                {
                    _peekPinchTimer += dt;
                    if (_peekPinchTimer >= 3.2f)
                    {
                        _peekPinchTimer = 0f;
                        Vector3 push = (player.transform.position - transform.position);
                        push.y = 0f;
                        if (push.sqrMagnitude < 0.01f) push = Vector3.right;
                        player.TakeDamage(5f, transform.position);
                        player.ApplyComedyKnockback(push.normalized * 2.8f + Vector3.up * 1.1f, null);
                        Floor2PlungerPickup.Instance?.TriggerTugRattle(0.35f);
                        StudioAudioSystem.Instance?.PlaySfx("boss_impact", 0.65f, 1.32f);
                    }
                }
            }

            if (!_animating) return;
            _animTime += dt;
            float u = Mathf.Clamp01(_animTime / _animDuration);

            // Subtle porcelain seat rattle
            transform.localPosition = _bowlRestLocalPos + new Vector3(0f, Mathf.Sin(_animTime * 42f) * (1f - u) * 0.008f, 0f);

            if (u >= 1f)
            {
                _animating = false;
                transform.localPosition = _bowlRestLocalPos;
            }
        }
    }
}
