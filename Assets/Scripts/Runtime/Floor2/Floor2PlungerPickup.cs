using System;
using System.Collections.Generic;
using HowToVibeCoder.Audio;
using HowToVibeCoder.Core;
using HowToVibeCoder.Entities;
using HowToVibeCoder.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HowToVibeCoder.Floor2
{
    /// <summary>
    /// Interactive 3D plunger inside the Floor 2 Restroom.
    /// Picking it up mounts a 1P plunger view prop and unlocks the 3-pump Claude-Crab toilet encounter.
    /// </summary>
    public sealed class Floor2PlungerPickup : MonoBehaviour, IInteractable
    {
        public static bool PlayerHasPlunger { get; private set; }
        public static bool PlungerExpendedInToilet { get; set; }
        public static Floor2PlungerPickup Instance { get; private set; }

        private static readonly Vector3 DefaultPickupPos = new Vector3(-7.65f, 0.032f, -8.85f);

        private Transform _visualRoot;
        private Collider _collider;
        private GameObject _heldViewProp;
        private readonly List<Material> _heldMaterials = new List<Material>();
        private Vector3 _heldBaseLocalPos = new Vector3(-0.04f, -0.10f, 0.02f);
        private Quaternion _heldBaseLocalRot = Quaternion.identity;
        private readonly StationPromptRing _promptRing = new StationPromptRing();
        private bool _consumed;
        private float _bobTime;
        private float _dipTimer;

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
            PlungerExpendedInToilet = false;
            EnsureInFloor2Restroom();
        }

        public static void EnsureInFloor2Restroom()
        {
            var bowl = GameObject.Find("WC_ToiletBowl_1");
            if (bowl == null) return;

            if (bowl.GetComponent<Floor2ClaudeCrabToilet>() == null)
                bowl.AddComponent<Floor2ClaudeCrabToilet>();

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
            PlungerExpendedInToilet = false;
            if (Instance != null)
            {
                Instance.RestorePickup();
            }
            EnsureInFloor2Restroom();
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
            ClearHeldMaterials();
            PlayerHasPlunger = false;
            PlungerExpendedInToilet = false;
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
                var player = PlayerFPSController.Instance;
                bool showInRestroom = !PlungerExpendedInToilet && player != null && player.isActiveAndEnabled &&
                    player.transform.position.x < -5.2f && player.transform.position.z < -5.2f &&
                    Floor2ClaudeCrabToilet.ActiveBowlPlungerRig == false;
                if (_heldViewProp.activeSelf != showInRestroom)
                    _heldViewProp.SetActive(showInRestroom);

                if (showInRestroom)
                {
                    float t = Time.unscaledTime;
                    if (_dipTimer > 0f) _dipTimer = Mathf.Max(0f, _dipTimer - Time.deltaTime);
                    Vector3 bob = new Vector3(Mathf.Sin(t * 2.3f) * 0.008f, Mathf.Cos(t * 3.1f) * 0.009f, 0f);
                    _heldViewProp.transform.localPosition = _heldBaseLocalPos + bob;
                    _heldViewProp.transform.localRotation = _heldBaseLocalRot;
                }
            }
        }

        private void OnDisable() => _promptRing.Hide();

        public void SetTemporarilyHiddenDuringPlunge(bool hidden)
        {
            _dipTimer = hidden ? 0.5f : 0f;
            if (_heldViewProp != null && hidden)
                _heldViewProp.SetActive(false);
        }

        private void RestorePickup()
        {
            _consumed = false;
            if (_visualRoot != null) _visualRoot.gameObject.SetActive(true);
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
            if (_collider != null) _collider.enabled = false;
            _promptRing.Hide();

            MountHeldPlunger();
            StudioAudioSystem.Instance?.PlaySfx("ui_click", 0.72f, 0.92f);

            GameStateManager.Instance?.RequestBanner(
                LocalizationDB.T(
                    "Вантуз в руках. Теперь подойди к унитазу в открытой кабинке.",
                    "Plunger equipped. Try it on the open stall toilet.",
                    "已装备皮搋子。去试试敞开隔间里的马桶吧。"),
                3.2f);
        }

        private void MountHeldPlunger()
        {
            if (_heldViewProp != null) Destroy(_heldViewProp);
            var player = PlayerFPSController.Instance;
            if (player == null || player.PlayerCamera == null) return;

            _heldViewProp = new GameObject("FirstPersonPlunger");
            _heldViewProp.transform.SetParent(player.PlayerCamera.transform, false);
            _heldViewProp.transform.localPosition = _heldBaseLocalPos;
            _heldViewProp.transform.localRotation = _heldBaseLocalRot;

            // Mirror the real sculpted 5-finger closed-grip hand (`fps_hands_solder`) to the left hand
            // so the fingers tightly wrap the wooden shaft with zero air gap or watch clipping.
            ClearHeldMaterials();
            var handsObj = RuntimeModelLoader.TryInstantiateModel("Weapons", "fps_hands_solder", _heldViewProp.transform);
            if (handsObj != null)
            {
                handsObj.transform.localPosition = Vector3.zero;
                handsObj.transform.localRotation = Quaternion.identity;
                handsObj.transform.localScale = new Vector3(-1f, 1f, 1f);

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
                Vector3 mirroredPalm = new Vector3(-0.188f, -0.068f, 0.532f);
                Quaternion plungerRot = Quaternion.Euler(-15f, 24f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
                const float plungerScale = 0.76f;
                Vector3 gripHandleLocal = new Vector3(0f, 0.44f, 0f) * plungerScale;
                model.transform.localRotation = plungerRot;
                model.transform.localScale = Vector3.one * plungerScale;
                model.transform.localPosition = mirroredPalm - plungerRot * gripHandleLocal;
            }
        }
    }
}
