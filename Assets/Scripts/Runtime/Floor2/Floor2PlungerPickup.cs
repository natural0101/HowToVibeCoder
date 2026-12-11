using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using HowToVibeCoder.VFX;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Playable first-person 3D Plunger tool picked up in the Floor 2 Restroom.
    /// Once picked up, sits permanently in the right-hand closed-fist grip (toggled via [B], [Q], or mouse wheel),
    /// drives real LMB plunger thrusts into any restroom toilet or Floor 2 enemy,
    /// and can be stowed/re-equipped anytime alongside weapons [1]–[5].
    /// </summary>
    public sealed class Floor2PlungerPickup : MonoBehaviour, IInteractable
    {
        public static bool PlayerHasPlunger { get; private set; }
        public static bool IsPlungerEquipped { get; private set; }
        public static Floor2PlungerPickup Instance { get; private set; }
        public bool IsHeldViewPropActive => _heldViewProp != null && _heldViewProp.activeInHierarchy;

        private static readonly Vector3 DefaultPickupPos = new Vector3(-9.05f, 0.032f, -8.45f);

        private Transform _visualRoot;
        private Collider _collider;
        private GameObject _heldViewProp;
        private GameObject _worldShadowGo;
        private Material _contactShadowMat;
        private readonly List<Material> _heldMaterials = new List<Material>();
        private Vector3 _heldBaseLocalPos = new Vector3(0f, -0.107f, -0.175f);
        private Quaternion _heldBaseLocalRot = Quaternion.identity;
        private readonly StationPromptRing _promptRing = new StationPromptRing();
        private bool _consumed;
        private float _bobTime;
        private float _thrustTimer;
        private float _thrustCooldown;
        private float _tugRattleTimer;
        private float _drawAnimT;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void RegisterHook()
        {
            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;
            EnsureInFloor2Restroom();
        }

        private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            PlayerHasPlunger = false;
            IsPlungerEquipped = false;
            EnsureInFloor2Restroom();
        }

        public static void EnsureInFloor2Restroom()
        {
            Floor2ClaudeCrabToilet primary = null;
            for (int s = 0; s < 3; s++)
            {
                var bowl = GameObject.Find($"WC_ToiletBowl_{s}");
                if (bowl == null) continue;
                var ct = bowl.GetComponent<Floor2ClaudeCrabToilet>();
                if (ct == null) ct = bowl.AddComponent<Floor2ClaudeCrabToilet>();
                ct.ConfigureStall(isCrabStall: s == 1);
                if (s == 1) primary = ct;
            }
            if (primary == null) return;

            if (GameObject.Find("WC_PlungerPickup") != null) return;

            var go = new GameObject("WC_PlungerPickup");
            go.transform.SetPositionAndRotation(DefaultPickupPos, Quaternion.Euler(0f, -125f, 0f));
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.34f, 0f);
            col.size = new Vector3(0.46f, 0.78f, 0.46f);
            go.AddComponent<Floor2PlungerPickup>();
        }

        public static void ResetForNewAttempt()
        {
            PlayerHasPlunger = false;
            IsPlungerEquipped = false;
            if (Instance != null)
            {
                Instance.RestorePickup();
            }
            EnsureInFloor2Restroom();
            WeaponSystem.Instance?.SyncPlungerVisibility();
        }

        public static void RestoreSavedState(bool hasPlunger, bool crabDefeated)
        {
            EnsureInFloor2Restroom();
            if (hasPlunger && Instance != null)
            {
                Instance._consumed = true;
                PlayerHasPlunger = true;
                IsPlungerEquipped = false;
                if (Instance._visualRoot != null) Instance._visualRoot.gameObject.SetActive(false);
                if (Instance._worldShadowGo != null) Instance._worldShadowGo.SetActive(false);
                if (Instance._collider != null) Instance._collider.enabled = false;
                Instance._promptRing.Hide();
                Instance.MountHeldPlunger();
                if (Instance._heldViewProp != null) Instance._heldViewProp.SetActive(false);
            }
            else if (!hasPlunger)
            {
                PlayerHasPlunger = false;
                IsPlungerEquipped = false;
                if (Instance != null) Instance.RestorePickup();
            }

            var bowl1 = GameObject.Find("WC_ToiletBowl_1");
            var ct1 = bowl1 != null ? bowl1.GetComponent<Floor2ClaudeCrabToilet>() : null;
            if (ct1 != null)
            {
                if (crabDefeated) ct1.ApplySavedClearedState(true);
                else ct1.ResetEncounter();
            }

            WeaponSystem.Instance?.SyncPlungerVisibility();
        }

        public static void SetPlungerEquipped(bool equipped)
        {
            if (equipped && !PlayerHasPlunger) return;
            if (IsPlungerEquipped == equipped) return;
            IsPlungerEquipped = equipped;
            if (Instance != null)
            {
                if (equipped)
                {
                    if (Instance._heldViewProp == null) Instance.MountHeldPlunger();
                    Instance._drawAnimT = 1f;
                }
                else
                {
                    Instance._thrustTimer = 0f;
                    Instance._tugRattleTimer = 0f;
                    if (Instance._heldViewProp != null) Instance._heldViewProp.SetActive(false);
                }
            }
            if (WeaponSystem.Instance != null)
            {
                if (equipped) WeaponSystem.Instance.CancelActiveContactPublic();
                WeaponSystem.Instance.SyncPlungerVisibility();
            }
        }

        private void Awake()
        {
            Instance = this;
            _collider = GetComponent<Collider>();
            BuildWorldVisual();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_heldViewProp != null) Destroy(_heldViewProp);
            if (_contactShadowMat != null) Destroy(_contactShadowMat);
            ClearHeldMaterials();
            PlayerHasPlunger = false;
            IsPlungerEquipped = false;
        }

        private void ClearHeldMaterials()
        {
            foreach (var m in _heldMaterials)
                if (m != null) Destroy(m);
            _heldMaterials.Clear();
        }

        private void BuildWorldVisual()
        {
            var vr = new GameObject("PlungerVisual");
            vr.transform.SetParent(transform, false);
            _visualRoot = vr.transform;

            _worldShadowGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            _worldShadowGo.name = "PlungerContactShadow";
            Destroy(_worldShadowGo.GetComponent<Collider>());
            _worldShadowGo.transform.SetParent(transform, false);
            _worldShadowGo.transform.localPosition = new Vector3(0f, 0.002f, 0f);
            _worldShadowGo.transform.localScale = new Vector3(0.26f, 0.001f, 0.26f);
            var shadowShader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");
            _contactShadowMat = shadowShader != null ? new Material(shadowShader) : RuntimeModelLoader.CreateUrpLitMaterial(new Color(0.14f, 0.15f, 0.17f), 0f, 0.1f);
            if (_contactShadowMat != null)
            {
                Color c = new Color(0.10f, 0.11f, 0.13f, 0.34f);
                if (_contactShadowMat.HasProperty("_Surface")) _contactShadowMat.SetFloat("_Surface", 1f);
                if (_contactShadowMat.HasProperty("_SrcBlend")) _contactShadowMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (_contactShadowMat.HasProperty("_DstBlend")) _contactShadowMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (_contactShadowMat.HasProperty("_ZWrite")) _contactShadowMat.SetFloat("_ZWrite", 0f);
                if (_contactShadowMat.HasProperty("_BaseColor")) _contactShadowMat.SetColor("_BaseColor", c);
                if (_contactShadowMat.HasProperty("_Color")) _contactShadowMat.SetColor("_Color", c);
                _contactShadowMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _contactShadowMat.renderQueue = 3000;
            }
            var shadowMr = _worldShadowGo.GetComponent<MeshRenderer>();
            shadowMr.sharedMaterial = _contactShadowMat;
            shadowMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowMr.receiveShadows = false;

            var model = RuntimeModelLoader.TryInstantiateModel("Floor2_CAD", "prop_plunger_90s", _visualRoot);
            if (model == null)
            {
                var cup = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                cup.transform.SetParent(_visualRoot, false);
                cup.transform.localPosition = new Vector3(0f, 0.08f, 0f);
                cup.transform.localScale = new Vector3(0.18f, 0.16f, 0.18f);
                Destroy(cup.GetComponent<Collider>());
                var stick = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stick.transform.SetParent(_visualRoot, false);
                stick.transform.localPosition = new Vector3(0f, 0.40f, 0f);
                stick.transform.localScale = new Vector3(0.035f, 0.25f, 0.035f);
                Destroy(stick.GetComponent<Collider>());
                return;
            }

            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * 1.15f;
        }

        private void Update()
        {
            if (!_consumed || !PlayerHasPlunger) return;
            float dt = Time.deltaTime;
            _thrustCooldown = Mathf.Max(0f, _thrustCooldown - dt);
            _thrustTimer = Mathf.Max(0f, _thrustTimer - dt);
            _tugRattleTimer = Mathf.Max(0f, _tugRattleTimer - dt);
            _drawAnimT = Mathf.MoveTowards(_drawAnimT, 0f, dt * 4.5f);

            var gsm = GameStateManager.Instance;
            if (gsm == null || gsm.CurrentScreen != GameScreen.Playing) return;
            if (DeveloperConsoleController.IsOpen || VibeCodePromptSystem.IsModalOpen) return;

            var player = PlayerFPSController.Instance;
            if (player == null || !player.isActiveAndEnabled || player.IsDowned || player.Health <= 0f || player.CarriedPartner != null)
            {
                if (IsPlungerEquipped) SetPlungerEquipped(false);
                return;
            }

            if (IsPlungerEquipped && GameInput.GetMouseButtonDown(0) && _thrustCooldown <= 0f)
            {
                PerformPlungerThrust(player);
            }
        }

        private void LateUpdate()
        {
            if (!_consumed)
            {
                _bobTime += Time.deltaTime;
                _promptRing.UpdateFor(this, new Color(0.88f, 0.44f, 0.28f));
                if (_visualRoot != null)
                {
                    _visualRoot.localRotation = Quaternion.Euler(0f, Mathf.Sin(_bobTime * 1.4f) * 6f, 8f);
                }
                return;
            }

            _promptRing.Hide();
            if (_heldViewProp != null)
            {
                var gsm = GameStateManager.Instance;
                var player = PlayerFPSController.Instance;
                bool visible = IsPlungerEquipped && gsm != null && gsm.CurrentScreen == GameScreen.Playing
                    && player != null && player.isActiveAndEnabled && !player.IsDowned;
                if (_heldViewProp.activeSelf != visible)
                    _heldViewProp.SetActive(visible);

                if (visible)
                {
                    float t = Time.unscaledTime;
                    Vector3 bob = new Vector3(Mathf.Sin(t * 2.1f) * 0.0045f, Mathf.Cos(t * 4.2f) * 0.0025f, 0f);
                    Vector3 thrustPos = Vector3.zero;
                    Quaternion thrustRot = Quaternion.identity;

                    if (_drawAnimT > 0f)
                    {
                        float d = _drawAnimT * _drawAnimT;
                        thrustPos += new Vector3(0.02f * d, -0.18f * d, -0.06f * d);
                        thrustRot *= Quaternion.Euler(14f * d, 0f, -6f * d);
                    }

                    if (_thrustTimer > 0f)
                    {
                        float u = 1f - (_thrustTimer / 0.34f);
                        float jab = u < 0.30f
                            ? Mathf.SmoothStep(0f, 1f, u / 0.30f)
                            : Mathf.SmoothStep(1f, 0f, (u - 0.30f) / 0.70f);
                        thrustPos += new Vector3(-0.04f * jab, -0.05f * jab, 0.28f * jab);
                        thrustRot *= Quaternion.Euler(16f * jab, -8f * jab, 0f);
                    }

                    if (_tugRattleTimer > 0f)
                    {
                        float f = _tugRattleTimer * 42f;
                        thrustPos += new Vector3(Mathf.Sin(f) * 0.018f, Mathf.Cos(f * 1.3f) * 0.015f, -0.04f);
                        thrustRot *= Quaternion.Euler(Mathf.Sin(f * 0.9f) * 6f, Mathf.Cos(f * 1.1f) * 7f, Mathf.Sin(f) * 8f);
                    }

                    _heldViewProp.transform.localPosition = _heldBaseLocalPos + bob + thrustPos;
                    _heldViewProp.transform.localRotation = _heldBaseLocalRot * thrustRot;
                }
            }
        }

        private void OnDisable() => _promptRing.Hide();

        public void PlayPlungeThrustAnim()
        {
            _thrustCooldown = 0.40f;
            _thrustTimer = 0.34f;
        }

        public void TriggerTugRattle(float duration)
        {
            _tugRattleTimer = Mathf.Max(_tugRattleTimer, duration);
        }

        private void PerformPlungerThrust(PlayerFPSController player)
        {
            PlayPlungeThrustAnim();
            Camera cam = player.PlayerCamera != null ? player.PlayerCamera : Camera.main;
            if (cam == null) return;

            Vector3 origin = cam.transform.position;
            Vector3 forward = cam.transform.forward;
            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.24f, forward, 2.75f, ~0, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            Floor2ClaudeCrabToilet bestToilet = null;
            Floor2ToiletFlush bestFlush = null;
            IDamageable bestDamageable = null;
            RaycastHit bestDamageHit = default;
            bool hasWorldHit = false;
            RaycastHit firstWorldHit = default;

            for (int i = 0; i < hits.Length; i++)
            {
                var col = hits[i].collider;
                if (col == null || col.transform.IsChildOf(player.transform)) continue;

                if (bestToilet == null)
                {
                    var crabToilet = col.GetComponentInParent<Floor2ClaudeCrabToilet>();
                    var flush = col.GetComponentInParent<Floor2ToiletFlush>();
                    if (crabToilet == null && flush != null) crabToilet = flush.GetComponent<Floor2ClaudeCrabToilet>();
                    if (crabToilet != null)
                    {
                        Vector3 aimPoint = hits[i].point.sqrMagnitude > 0.001f ? hits[i].point : col.bounds.center;
                        if (!IsThrustBlocked(origin, aimPoint, player.transform, crabToilet.transform, null))
                        {
                            bestToilet = crabToilet;
                            bestFlush = flush ?? crabToilet.GetComponent<Floor2ToiletFlush>();
                        }
                        continue;
                    }
                }

                if (col.isTrigger) continue;

                var dmg = col.GetComponentInParent<IDamageable>();
                if (dmg != null)
                {
                    if (bestDamageable == null)
                    {
                        Vector3 aimPoint = hits[i].point.sqrMagnitude > 0.001f ? hits[i].point : col.bounds.center;
                        Transform dmgRoot = (dmg as Component)?.transform;
                        if (!IsThrustBlocked(origin, aimPoint, player.transform, dmgRoot, dmg))
                        {
                            bestDamageable = dmg;
                            bestDamageHit = hits[i];
                        }
                    }
                    continue;
                }

                if (!hasWorldHit)
                {
                    hasWorldHit = true;
                    firstWorldHit = hits[i];
                }
            }

            if (bestToilet != null)
            {
                bestToilet.TriggerPlungeHit(bestFlush);
                player.AddRecoil(0.95f, 0f);
                return;
            }

            if (bestDamageable != null)
            {
                Vector3 hitPoint = bestDamageHit.point.sqrMagnitude > 0.001f
                    ? bestDamageHit.point
                    : bestDamageHit.collider.bounds.center;
                bool hitOk = bestDamageable.ApplyDamage(new DamageInfo
                {
                    Amount = 26f,
                    EgoBreakMultiplier = 1.6f,
                    ArmorPiercing = 0.5f,
                    Kind = DamageKind.Belt,
                    HitPoint = hitPoint,
                    HitDirection = forward,
                    Instigator = player.gameObject,
                });
                if (hitOk)
                {
                    WeaponSystem.Instance?.RegisterHitFeedbackPublic(false);
                    CombatJuiceVFX.Instance?.SpawnImpactSparks(
                        hitPoint, -forward, 16, new Color(1f, 0.56f, 0.22f), spawnScorch: false);
                }
                StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.90f, 1.18f);
                player.AddCameraShake(0.16f);
                player.AddRecoil(0.85f, -0.35f);
                return;
            }

            if (hasWorldHit)
            {
                CombatJuiceVFX.Instance?.SpawnBeltDustImpact(firstWorldHit.point, firstWorldHit.normal);
                StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.65f, 1.24f);
                player.AddRecoil(0.55f, 0f);
                return;
            }

            // Air whiff
            StudioAudioSystem.Instance?.PlaySfx("galley_whack", 0.52f, 1.32f);
            player.AddRecoil(0.40f, 0f);
        }

        private static bool IsThrustBlocked(Vector3 origin, Vector3 targetPoint, Transform playerRoot, Transform allowedRoot, IDamageable allowedDamageable)
        {
            Vector3 delta = targetPoint - origin;
            float dist = delta.magnitude;
            if (dist <= 0.06f) return false;

            RaycastHit[] blockers = Physics.RaycastAll(origin, delta / dist, Mathf.Max(0.01f, dist - 0.03f), ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < blockers.Length; i++)
            {
                var bCol = blockers[i].collider;
                if (bCol == null || bCol.transform.IsChildOf(playerRoot)) continue;
                if (allowedRoot != null && (bCol.transform.IsChildOf(allowedRoot) || allowedRoot.IsChildOf(bCol.transform))) continue;
                if (allowedDamageable != null && ReferenceEquals(bCol.GetComponentInParent<IDamageable>(), allowedDamageable)) continue;
                return true;
            }
            return false;
        }

        private void RestorePickup()
        {
            _consumed = false;
            _thrustTimer = 0f;
            _thrustCooldown = 0f;
            _tugRattleTimer = 0f;
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(true);
            if (_worldShadowGo != null) _worldShadowGo.SetActive(true);
            if (_collider != null) _collider.enabled = true;
            if (_heldViewProp != null)
            {
                Destroy(_heldViewProp);
                _heldViewProp = null;
            }
        }

        public bool CanInteract()
        {
            if (_consumed || !enabled || !gameObject.activeInHierarchy) return false;
            var gsm = GameStateManager.Instance;
            return gsm == null || gsm.CurrentScreen == GameScreen.Playing;
        }

        public string GetPromptText()
        {
            return LocalizationDB.T(
                "[E] Взять вантуз (проверить трубы)",
                "[E] Grab plunger (check pipes)",
                "[E] 拿起皮搋子（检查管道）");
        }

        public void Interact(GameObject interactor)
        {
            if (!CanInteract()) return;
            _consumed = true;
            PlayerHasPlunger = true;
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(false);
            if (_worldShadowGo != null) _worldShadowGo.SetActive(false);
            if (_collider != null) _collider.enabled = false;
            _promptRing.Hide();

            MountHeldPlunger();
            SetPlungerEquipped(true);
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.72f, 0.92f);

            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.T(
                    "Вантуз 90-х в руке! Бей засор на ЛКМ или E. Смена: B / Q / колесо / 1–5.",
                    "90s Plunger equipped! Plunge on LMB or E. Swap: B / Q / wheel / 1–5.",
                    "已装备90年代皮搋子！用左键或 E 疏通马桶。切换：B / Q / 滚轮 / 1–5。"),
                4.0f);
        }

        private void MountHeldPlunger()
        {
            if (_heldViewProp != null) Destroy(_heldViewProp);
            var player = PlayerFPSController.Instance;
            if (player == null || player.PlayerCamera == null) return;

            var ws = WeaponSystem.Instance;
            Transform anchorParent = (ws != null && ws.ViewmodelAnchor != null && ws.ViewmodelAnchor.parent != null)
                ? ws.ViewmodelAnchor.parent
                : player.PlayerCamera.transform;
            int vmLayer = LayerMask.NameToLayer(FirstPersonViewmodelCamera.LayerName);

            _heldViewProp = new GameObject("FirstPersonPlunger");
            _heldViewProp.transform.SetParent(anchorParent, false);
            _heldViewProp.transform.localPosition = _heldBaseLocalPos;
            _heldViewProp.transform.localRotation = _heldBaseLocalRot;

            // Real sculpted right-hand closed-fist model (`fps_hands_solder`) aligned cleanly in WeaponSystem palm space
            ClearHeldMaterials();
            var handsObj = RuntimeModelLoader.TryInstantiateModel("Weapons", "fps_hands_solder", _heldViewProp.transform);
            if (handsObj != null)
            {
                handsObj.transform.localPosition = Vector3.zero;
                handsObj.transform.localRotation = Quaternion.identity;
                handsObj.transform.localScale = Vector3.one;

                var skinShader = Resources.Load<Shader>("FpsSkin");
                if (skinShader != null)
                {
                    foreach (var renderer in handsObj.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = renderer.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            var src = mats[i];
                            if (src == null || !(src.name.Contains("skin") || src.name.Contains("nail"))) continue;
                            var skin = new Material(skinShader) { name = src.name };
                            if (src.HasProperty("baseColorTexture"))
                                skin.SetTexture("baseColorTexture", src.GetTexture("baseColorTexture"));
                            mats[i] = skin;
                            _heldMaterials.Add(skin);
                        }
                        renderer.sharedMaterials = mats;
                    }
                }
                GameAppearance.Current.ApplyMaterialsToFpsHands(handsObj);
                foreach (var c in handsObj.GetComponentsInChildren<Collider>(true))
                    Destroy(c);
            }

            var model = RuntimeModelLoader.TryInstantiateModel("Floor2_CAD", "prop_plunger_90s", _heldViewProp.transform);
            if (model != null)
            {
                Vector3 rightPalm = new Vector3(0.188f, -0.068f, 0.532f);
                Quaternion plungerRot = Quaternion.Euler(-15f, -24f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                const float plungerScale = 0.78f;
                Vector3 gripHandleLocal = new Vector3(0f, 0.44f, 0f) * plungerScale;
                model.transform.localRotation = plungerRot;
                model.transform.localScale = Vector3.one * plungerScale;
                model.transform.localPosition = rightPalm - plungerRot * gripHandleLocal;
            }

            if (vmLayer >= 0)
            {
                foreach (Transform t in _heldViewProp.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = vmLayer;
            }
        }
    }
}
